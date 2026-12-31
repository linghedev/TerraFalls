using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Chapters;

namespace AtlasCheck;

internal enum LoadoutFireMode : byte
{
    Neutral = 0,
    HoldLeft = 1,
    TriggerRight = 2
}

internal sealed class LoadoutPhaseRecord
{
    public string Name = "";
    public int StartTick;
    public int EndTick;
    public int BossHpStart;
    public int BossHpEnd;
    public int WeaponShots;
    public int WeaponBossHits;
    public int WeaponBossDamage;
    public int WeaponAddHits;
    public int WeaponAddDamage;

    public int DurationTicks => Math.Max(0, EndTick - StartTick);
    public float DurationSec => DurationTicks / 60f;
    public float BossDps => DurationTicks > 0 ? WeaponBossDamage / (DurationTicks / 60f) : 0f;
}

internal sealed class LoadoutFightMetrics
{
    public string BossKey = "";
    public int Channel;
    public int BossNpcType;
    public int BossLifeMax;
    public int PrimaryWeaponIndex;
    public string PrimaryWeaponName = "";
    public int SecondaryWeaponIndex;
    public string SecondaryWeaponName = "";
    public int StartTick;
    public int AmmoStart;

    public int LmbUseTicks;
    public int RmbUseTicks;
    public int WeaponShotsSpawned;
    public int FirstShotTick = -1;
    public int LastShotTick = -1;
    public readonly Dictionary<string, int> ShotTypeCounts = new(StringComparer.Ordinal);
    public readonly Dictionary<string, int> ShotSourceCounts = new(StringComparer.Ordinal);
    public readonly List<object> TimedShotSamples = new();

    public int WeaponBossHits;
    public int WeaponBossCrits;
    public int WeaponBossDamage;
    public int MaxSingleBossHit;
    public int FirstBossHitTick = -1;
    public int LastBossHitTick = -1;
    public readonly Dictionary<string, int> BossHitSourceDamage = new(StringComparer.Ordinal);

    public int WeaponAddHits;
    public int WeaponAddDamage;
    public readonly Dictionary<string, int> AddHitCounts = new(StringComparer.Ordinal);

    public int AllyBossHits;
    public int AllyBossDamage;

    public readonly List<LoadoutPhaseRecord> Phases = new();
    public LoadoutPhaseRecord CurrentPhase;

    public void BeginFight(
        string bossKey, int channel, int bossNpcType, int bossLifeMax,
        int primaryWeaponIndex, string primaryWeaponName,
        int secondaryWeaponIndex, string secondaryWeaponName,
        int startTick, int ammoStart)
    {
        BossKey = bossKey;
        Channel = channel;
        BossNpcType = bossNpcType;
        BossLifeMax = bossLifeMax;
        PrimaryWeaponIndex = primaryWeaponIndex;
        PrimaryWeaponName = primaryWeaponName;
        SecondaryWeaponIndex = secondaryWeaponIndex;
        SecondaryWeaponName = secondaryWeaponName;
        StartTick = startTick;
        AmmoStart = ammoStart;

        LmbUseTicks = 0;
        RmbUseTicks = 0;
        WeaponShotsSpawned = 0;
        FirstShotTick = -1;
        LastShotTick = -1;
        ShotTypeCounts.Clear();
        ShotSourceCounts.Clear();
        TimedShotSamples.Clear();

        WeaponBossHits = 0;
        WeaponBossCrits = 0;
        WeaponBossDamage = 0;
        MaxSingleBossHit = 0;
        FirstBossHitTick = -1;
        LastBossHitTick = -1;
        BossHitSourceDamage.Clear();

        WeaponAddHits = 0;
        WeaponAddDamage = 0;
        AddHitCounts.Clear();

        AllyBossHits = 0;
        AllyBossDamage = 0;

        Phases.Clear();
        CurrentPhase = null;
    }

    public void EnterPhase(string phaseName, int tick, int bossHp)
    {
        if (CurrentPhase != null && CurrentPhase.Name == phaseName)
            return;

        if (CurrentPhase != null)
        {
            CurrentPhase.EndTick = tick;
            CurrentPhase.BossHpEnd = bossHp;
        }

        var next = new LoadoutPhaseRecord
        {
            Name = phaseName,
            StartTick = tick,
            EndTick = tick,
            BossHpStart = bossHp,
            BossHpEnd = bossHp
        };
        Phases.Add(next);
        CurrentPhase = next;
    }

    public void CloseCurrentPhase(int tick, int bossHp)
    {
        if (CurrentPhase == null) return;
        CurrentPhase.EndTick = tick;
        CurrentPhase.BossHpEnd = bossHp;
    }

    public object[] BuildPhaseReport() => Phases.Select(p => (object)new
    {
        phase = p.Name,
        ticks = p.DurationTicks,
        sec = MathF.Round(p.DurationSec, 2),
        hpStart = p.BossHpStart,
        hpEnd = p.BossHpEnd,
        shots = p.WeaponShots,
        bossHits = p.WeaponBossHits,
        bossDamage = p.WeaponBossDamage,
        bossDps = MathF.Round(p.BossDps, 1),
        addHits = p.WeaponAddHits,
        addDamage = p.WeaponAddDamage
    }).ToArray();
}

/// <summary>
/// Strictly opt-in runtime bridge for Check.TestLoadout() (Mode=Loadout).
/// Inactive unless Active == true so all sibling AtlasCheck suites are untouched.
/// Drives real local player aim &amp; weapon inputs and records legal shot/hit telemetry.
/// </summary>
internal static class LoadoutLabRuntime
{
    public static bool Active;
    public static LoadoutFireMode FireMode = LoadoutFireMode.Neutral;
    public static Vector2 AimWorld;
    public static bool LeftEdgeTick;
    public static bool RightEdgeTick;
    public static bool RightConsumed;
    public static int RightWaitTicks;
    public static int CurrentTick;

    public static readonly LoadoutFightMetrics Fight = new();
    public static readonly List<string> HookExceptions = new();

    public static void BeginSession()
    {
        Active = true;
        FireMode = LoadoutFireMode.Neutral;
        AimWorld = Vector2.Zero;
        LeftEdgeTick = false;
        RightEdgeTick = false;
        RightConsumed = false;
        RightWaitTicks = 0;
        CurrentTick = 0;
        HookExceptions.Clear();
    }

    public static void EndSession()
    {
        Active = false;
        FireMode = LoadoutFireMode.Neutral;
        AimWorld = Vector2.Zero;
        LeftEdgeTick = false;
        RightEdgeTick = false;
        RightConsumed = false;
        RightWaitTicks = 0;
    }

    public static void SetNeutral()
    {
        FireMode = LoadoutFireMode.Neutral;
        LeftEdgeTick = false;
        RightEdgeTick = false;
        RightConsumed = false;
        RightWaitTicks = 0;
    }

    public static void SetHoldLeft(Vector2 aimWorld)
    {
        bool wasLeft = FireMode == LoadoutFireMode.HoldLeft;
        FireMode = LoadoutFireMode.HoldLeft;
        AimWorld = aimWorld;
        LeftEdgeTick = !wasLeft;
        RightEdgeTick = false;
        RightConsumed = false;
        RightWaitTicks = 0;
    }

    public static void SetTriggerRight(Vector2 aimWorld)
    {
        bool wasRight = FireMode == LoadoutFireMode.TriggerRight;
        FireMode = LoadoutFireMode.TriggerRight;
        AimWorld = aimWorld;
        LeftEdgeTick = false;
        if (!wasRight)
        {
            RightEdgeTick = true;
            RightConsumed = false;
            RightWaitTicks = 0;
        }
    }

    public static void RecordHookException(string where, Exception ex)
    {
        if (HookExceptions.Count < 64)
            HookExceptions.Add($"{where}:{ex.GetType().Name}:{ex.Message}");
    }

    public static string DescribeProjectile(Projectile p)
    {
        if (p == null) return "null";
        if (p.ModProjectile != null) return p.ModProjectile.Name;
        if (p.type > 0 && p.type < ProjectileID.Count)
            return ProjectileID.Search.GetName(p.type);
        return "Proj" + p.type;
    }

    public static string DescribeNpc(NPC n)
    {
        if (n == null) return "null";
        if (n.ModNPC != null) return n.ModNPC.Name;
        if (n.type > 0 && n.type < NPCID.Count)
            return NPCID.Search.GetName(n.type);
        return "Npc" + n.type;
    }

    public static bool IsEncounterAllyProjectile(Projectile p)
    {
        string name = p?.ModProjectile?.Name;
        if (string.IsNullOrEmpty(name)) return false;
        return name.StartsWith("Brass", StringComparison.Ordinal)
            || name.StartsWith("Orchard", StringComparison.Ordinal)
            || name.StartsWith("Refraction", StringComparison.Ordinal)
            || name.StartsWith("Velvet", StringComparison.Ordinal);
    }
}

public sealed class LoadoutLabPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        if (!LoadoutLabRuntime.Active || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            // Keep mouse cursor strictly on the exact world ray from player toward AimWorld inside valid screen bounds.
            int sw = Math.Max(64, Main.screenWidth);
            int sh = Math.Max(64, Main.screenHeight);
            const float margin = 20f;
            float minX = margin, maxX = sw - margin - 1f;
            float minY = margin, maxY = sh - margin - 1f;

            Vector2 targetScreen = LoadoutLabRuntime.AimWorld - Main.screenPosition;
            Vector2 cursorScreen = targetScreen;
            if (cursorScreen.X < minX || cursorScreen.X > maxX || cursorScreen.Y < minY || cursorScreen.Y > maxY)
            {
                Vector2 originScreen = new(
                    Math.Clamp(Player.MountedCenter.X - Main.screenPosition.X, minX, maxX),
                    Math.Clamp(Player.MountedCenter.Y - Main.screenPosition.Y, minY, maxY));
                Vector2 delta = targetScreen - originScreen;
                float t = 1f;
                if (delta.X > 0.01f) t = MathF.Min(t, (maxX - originScreen.X) / delta.X);
                else if (delta.X < -0.01f) t = MathF.Min(t, (minX - originScreen.X) / delta.X);
                if (delta.Y > 0.01f) t = MathF.Min(t, (maxY - originScreen.Y) / delta.Y);
                else if (delta.Y < -0.01f) t = MathF.Min(t, (minY - originScreen.Y) / delta.Y);
                cursorScreen = originScreen + delta * MathHelper.Clamp(t, 0f, 1f);
            }

            int mx = Math.Clamp((int)MathF.Round(cursorScreen.X), (int)minX, (int)maxX);
            int my = Math.Clamp((int)MathF.Round(cursorScreen.Y), (int)minY, (int)maxY);
            Main.mouseX = mx;
            Main.mouseY = my;
            PlayerInput.MouseX = mx;
            PlayerInput.MouseY = my;

            Player.controlLeft = false;
            Player.controlRight = false;
            Player.controlUp = false;
            Player.controlDown = false;
            Player.controlJump = false;
            Player.controlThrow = false;
            Player.controlMount = false;
            Player.controlHook = false;

            switch (LoadoutLabRuntime.FireMode)
            {
                case LoadoutFireMode.HoldLeft:
                {
                    bool edge = LoadoutLabRuntime.LeftEdgeTick || (Player.itemAnimation == 0 && Player.itemTime == 0);
                    Main.mouseLeft = true;
                    Main.mouseRight = false;
                    Main.mouseLeftRelease = edge;
                    Main.mouseRightRelease = true;
                    Player.controlUseItem = true;
                    Player.controlUseTile = false;
                    if (edge)
                        Player.releaseUseItem = true;
                    Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = false;
                    LoadoutLabRuntime.LeftEdgeTick = false;
                    break;
                }

                case LoadoutFireMode.TriggerRight:
                {
                    LoadoutLabRuntime.RightWaitTicks++;
                    bool triggerNow = false;
                    Item held = Player.HeldItem;
                    if (!LoadoutLabRuntime.RightConsumed
                        && held != null && !held.IsAir
                        && Player.itemAnimation == 0 && Player.itemTime == 0
                        && ItemLoader.AltFunctionUse(held, Player))
                    {
                        Player.altFunctionUse = 1;
                        triggerNow = true;
                    }

                    Main.mouseLeft = false;
                    Main.mouseLeftRelease = true;
                    Main.mouseRight = true;
                    Main.mouseRightRelease = LoadoutLabRuntime.RightEdgeTick;
                    Player.controlUseTile = true;
                    Player.controlUseItem = triggerNow;
                    if (triggerNow)
                        Player.releaseUseItem = true;
                    if (LoadoutLabRuntime.RightEdgeTick)
                        Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = false;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = true;
                    LoadoutLabRuntime.RightEdgeTick = false;
                    break;
                }

                default:
                    Main.mouseLeft = false;
                    Main.mouseRight = false;
                    Main.mouseLeftRelease = true;
                    Main.mouseRightRelease = true;
                    Player.controlUseItem = false;
                    Player.controlUseTile = false;
                    Player.releaseUseItem = true;
                    Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = false;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = false;
                    break;
            }
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("SetControls", ex);
        }
    }

    public override void PostUpdate()
    {
        if (!LoadoutLabRuntime.Active || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            if (Player.itemAnimation > 0)
            {
                if (Player.altFunctionUse == 2)
                {
                    LoadoutLabRuntime.Fight.RmbUseTicks++;
                    LoadoutLabRuntime.RightConsumed = true;
                }
                else
                {
                    LoadoutLabRuntime.Fight.LmbUseTicks++;
                }
            }
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("PostUpdate", ex);
        }
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!LoadoutLabRuntime.Active || Player.whoAmI != Main.myPlayer || damageDone <= 0 || target == null)
            return;

        try
        {
            var f = LoadoutLabRuntime.Fight;
            if (f.BossNpcType <= 0)
                return;

            bool isAllyProj = LoadoutLabRuntime.IsEncounterAllyProjectile(proj);
            if (target.type == f.BossNpcType)
            {
                if (isAllyProj)
                {
                    f.AllyBossHits++;
                    f.AllyBossDamage += damageDone;
                    return;
                }

                f.WeaponBossHits++;
                if (hit.Crit) f.WeaponBossCrits++;
                f.WeaponBossDamage += damageDone;
                if (damageDone > f.MaxSingleBossHit) f.MaxSingleBossHit = damageDone;
                if (f.FirstBossHitTick < 0) f.FirstBossHitTick = LoadoutLabRuntime.CurrentTick;
                f.LastBossHitTick = LoadoutLabRuntime.CurrentTick;

                string srcName = LoadoutLabRuntime.DescribeProjectile(proj);
                f.BossHitSourceDamage[srcName] = f.BossHitSourceDamage.GetValueOrDefault(srcName) + damageDone;

                if (f.CurrentPhase != null)
                {
                    f.CurrentPhase.WeaponBossHits++;
                    f.CurrentPhase.WeaponBossDamage += damageDone;
                }
            }
            else if (!isAllyProj && !target.friendly && !target.townNPC)
            {
                f.WeaponAddHits++;
                f.WeaponAddDamage += damageDone;
                string addName = LoadoutLabRuntime.DescribeNpc(target);
                f.AddHitCounts[addName] = f.AddHitCounts.GetValueOrDefault(addName) + 1;

                if (f.CurrentPhase != null)
                {
                    f.CurrentPhase.WeaponAddHits++;
                    f.CurrentPhase.WeaponAddDamage += damageDone;
                }
            }
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("OnHitNPCWithProj", ex);
        }
    }
}

public sealed class LoadoutLabProjectileHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!LoadoutLabRuntime.Active || projectile == null)
            return;

        try
        {
            if (projectile.owner != Main.myPlayer || !projectile.friendly || projectile.hostile)
                return;
            if (LoadoutLabRuntime.IsEncounterAllyProjectile(projectile))
                return;
            if (source is EntitySource_WorldEvent)
                return;

            var f = LoadoutLabRuntime.Fight;
            if (f.BossNpcType <= 0)
                return;

            string projName = LoadoutLabRuntime.DescribeProjectile(projectile);
            string srcName = source?.GetType().Name ?? "Unknown";

            f.WeaponShotsSpawned++;
            if (f.FirstShotTick < 0) f.FirstShotTick = LoadoutLabRuntime.CurrentTick;
            f.LastShotTick = LoadoutLabRuntime.CurrentTick;
            f.ShotTypeCounts[projName] = f.ShotTypeCounts.GetValueOrDefault(projName) + 1;
            f.ShotSourceCounts[srcName] = f.ShotSourceCounts.GetValueOrDefault(srcName) + 1;

            if (f.CurrentPhase != null)
                f.CurrentPhase.WeaponShots++;

            if (f.TimedShotSamples.Count < 16 || (f.TimedShotSamples.Count < 32 && f.WeaponShotsSpawned % 40 == 0))
            {
                f.TimedShotSamples.Add(new
                {
                    tick = LoadoutLabRuntime.CurrentTick,
                    proj = projName,
                    source = srcName,
                    damage = projectile.damage,
                    phase = f.CurrentPhase?.Name ?? "none"
                });
            }
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("ProjOnSpawn", ex);
        }
    }
}

public sealed partial class Check : ModSystem
{
    // Legal pre-avatar endgame Ranged SealWeapon pair (both AmmoID.Bullet, zero post-avatar gate):
    // - SealWeapon55 (Pulse Accelerator Carbine): Markerlight RMB + fast homing bolts (excels vs agile/teleporting bosses & adds)
    // - SealWeapon57 (Twin-Rail Siege Marksman): hypersonic piercing rail slugs + 3-bank instant hitscan Siege Overdrive Lance (excels vs heavy titans)
    private const int LoadoutWeaponPulse = 55;
    private const int LoadoutWeaponRail = 57;
    private const int LoadoutArmorFaction = 20; // Deathwatch (Ordo Xenos Kill-Team Plate: +28% Ranged dmg, +26% crit, +24 AP, +20% boss SourceDamage)
    private const int LoadoutAmmoItemType = ItemID.MoonlordBullet; // Post-Lunar vanilla endgame bullet matching SealWeapon57 tier
    private const int LoadoutMaxFightTicks = 12600; // 3.5 minutes (210s) progress deadline per fight
    private const int LoadoutStallWindowTicks = 1200; // 20s no-progress stall tell threshold

    private static readonly int[] LoadoutAccessoryIds =
    [
        ItemID.ReconScope,
        ItemID.SniperScope,
        ItemID.DestroyerEmblem,
        ItemID.RangerEmblem,
        ItemID.AvengerEmblem
    ];

    private IEnumerable<int> TestLoadout()
    {
        bool survival = IsSurvivalMode;
        LoadoutLabRuntime.BeginSession();
        if (survival)
            SurvivalRuntime.BeginSession();
        Main.playerInventory = false;

        try
        {
            Vector2 field = OpenField();
            int startIdx = Offset > 0 ? Offset : 0;
            int endIdx = Limit > 0 ? Math.Min(4, startIdx + Limit) : 4;

            Log("loadout_start", new
            {
                mode = Mode,
                offset = Offset,
                limit = Limit,
                startIdx,
                endIdx,
                clean = Conquest.Clean(P),
                fieldX = MathF.Round(field.X, 1),
                fieldY = MathF.Round(field.Y, 1),
                maxFightSec = LoadoutMaxFightTicks / 60,
                aids = survival
                    ? SurvivalAidsDisclosure
                    : new[]
                    {
                        "Isolated flat OpenField() arena in disposable SP save",
                        "Parent Check harness HP/mana restoration & death prevention",
                        "Teleport movement via Move() for dodging/sheltering/pylon positioning",
                        "Disclosed prerequisite gate flags via DivineEnsurePrereqBit / DivineEnsureChapterA",
                        "Real player weapon item use via LoadoutLabPlayerHooks.SetControls() (zero Strike/ApplyDamageToNPC/life edits/injected projectiles)"
                    }
            });
            if (survival)
                SurvivalLogStart(field, startIdx, endIdx);

            bool envOk = field != Vector2.Zero && Conquest.Clean(P);
            Checkpoint("loadout_env_ready", envOk,
                envOk ? $"field=({field.X:0},{field.Y:0})" : $"field={field} clean={Conquest.Clean(P)}");
            if (!envOk)
                yield break;

            // Equip legal pre-avatar endgame Ranged loadout (Deathwatch armor + 5 vanilla endgame accessories + SealWeapon55 & SealWeapon57 + Luminite Bullets)
            int[] activeAccessories = survival ? SurvivalAccessoryIds : LoadoutAccessoryIds;
            LoadoutEquipEndgameGear(activeAccessories);
            if (survival)
                SurvivalStockConsumables();
            Move(field);
            ClearFoes();
            for (int i = 0; i < 6; i++) yield return 1;

            int pulseType = Conquest.Weapon(LoadoutWeaponPulse);
            int railType = Conquest.Weapon(LoadoutWeaponRail);
            int bulletsStocked = LoadoutCountAmmo(AmmoID.Bullet);
            bool gearOk = Conquest.Suit(P) == LoadoutArmorFaction
                && P.inventory[0].type == pulseType
                && P.inventory[1].type == railType
                && activeAccessories.Select((id, i) => P.armor[3 + i].type == id).All(ok => ok)
                && bulletsStocked >= 2000
                && Conquest.Clean(P);

            Checkpoint("loadout_gear_equipped", gearOk,
                $"armor={Conquest.Faction(LoadoutArmorFaction)}(suit={Conquest.Suit(P)}), w0={Lang.GetItemNameValue(pulseType)}, w1={Lang.GetItemNameValue(railType)}, acc=5, bullets={bulletsStocked}, clean={Conquest.Clean(P)}");
            Log("loadout_gear_snapshot", new
            {
                armorFaction = LoadoutArmorFaction,
                armorName = Conquest.Faction(LoadoutArmorFaction),
                defense = P.statDefense,
                rangedDamageMult = MathF.Round(P.GetTotalDamage(DamageClass.Ranged).ApplyTo(1f), 3),
                rangedArmorPen = MathF.Round(P.GetTotalArmorPenetration(DamageClass.Ranged), 1),
                slot0 = new { idx = LoadoutWeaponPulse, name = Lang.GetItemNameValue(pulseType), baseDamage = P.inventory[0].damage, effectiveDamage = P.GetWeaponDamage(P.inventory[0]), effectiveCrit = P.GetWeaponCrit(P.inventory[0]), useTime = P.inventory[0].useTime },
                slot1 = new { idx = LoadoutWeaponRail, name = Lang.GetItemNameValue(railType), baseDamage = P.inventory[1].damage, effectiveDamage = P.GetWeaponDamage(P.inventory[1]), effectiveCrit = P.GetWeaponCrit(P.inventory[1]), useTime = P.inventory[1].useTime },
                accessories = activeAccessories.Select(Lang.GetItemNameValue).ToArray(),
                ammo = new { name = Lang.GetItemNameValue(LoadoutAmmoItemType), count = bulletsStocked }
            });
            if (!gearOk)
                yield break;

            if (survival)
            {
                foreach (int w in SurvivalPrepareInitial(field))
                    yield return w;
                if (P.dead)
                {
                    SurvivalRuntime.AnyDeath = true;
                    SurvivalRuntime.AbortedOnDeath = true;
                    if (string.IsNullOrEmpty(SurvivalRuntime.AbortReason))
                        SurvivalRuntime.AbortReason = "Player died during initial survival preparation";
                }
            }

            for (int idx = startIdx; idx < endIdx; idx++)
            {
                if (survival && (SurvivalRuntime.AbortedOnDeath || P.dead))
                    break;

                LoadoutLabRuntime.SetNeutral();
                foreach (int w in DivineWaitIdle(field, 240))
                    yield return w;

                if (survival && idx > startIdx)
                {
                    foreach (int w in SurvivalRestBetweenFights(field, SurvivalBossKeyForIndex(idx - 1), SurvivalBossKeyForIndex(idx)))
                        yield return w;
                    if (P.dead)
                    {
                        SurvivalRuntime.AnyDeath = true;
                        SurvivalRuntime.AbortedOnDeath = true;
                        if (string.IsNullOrEmpty(SurvivalRuntime.AbortReason))
                            SurvivalRuntime.AbortReason = $"Player died during rest between {SurvivalBossKeyForIndex(idx - 1)} and {SurvivalBossKeyForIndex(idx)}";
                        break;
                    }
                }

                if (survival)
                {
                    foreach (int w in SurvivalPreparePreFight(field, SurvivalBossKeyForIndex(idx)))
                        yield return w;
                }

                LoadoutReplenishAmmo();
                LoadoutClearPlayerProjectiles();
                Move(field);
                ClearFoes();
                for (int i = 0; i < 4; i++) yield return 1;

                IEnumerable<int> run = idx switch
                {
                    0 => LoadoutRunBrass(field),
                    1 => LoadoutRunOrchard(field),
                    2 => LoadoutRunRefraction(field),
                    3 => LoadoutRunVelvet(field),
                    _ => Array.Empty<int>()
                };

                foreach (int w in run)
                    yield return w;

                if (survival && (SurvivalRuntime.AbortedOnDeath || P.dead))
                    break;
            }

            LoadoutLabRuntime.SetNeutral();
            if (!survival || !SurvivalRuntime.AbortedOnDeath)
            {
                foreach (int w in DivineWaitIdle(field, 240))
                    yield return w;
            }

            Checkpoint("loadout_no_hook_exceptions", LoadoutLabRuntime.HookExceptions.Count == 0,
                LoadoutLabRuntime.HookExceptions.Count == 0
                    ? "0 hook exceptions"
                    : string.Join(" | ", LoadoutLabRuntime.HookExceptions.Take(6)));

            if (!survival || !SurvivalRuntime.AbortedOnDeath)
            {
                Checkpoint("loadout_suite_clean_exit", !Conquest.Busy && !Conquest.NewBattle,
                    $"busy={Conquest.Busy} newBattle={Conquest.NewBattle}");
            }

            if (survival)
                SurvivalLogSuiteComplete();

            Log("loadout_complete", new
            {
                tick = Tick,
                wonBrass = Conquest.Won(8),
                wonOrchard = Conquest.Won(9),
                wonRefraction = Conquest.Won(10),
                wonVelvet = Conquest.Won(11),
                busy = Conquest.Busy,
                hookExceptions = LoadoutLabRuntime.HookExceptions.Count
            });
        }
        finally
        {
            if (survival)
                SurvivalRuntime.EndSession();
            LoadoutLabRuntime.EndSession();
            LoadoutClearPlayerProjectiles();
            ClearFoes();
        }
    }

    // =========================================================================
    // 0: Channel 14 - Brass (Crucible of Brass, Win Bit 8, Gate Bit 2)
    // Primary Weapon: SealWeapon57 (Twin-Rail Siege Marksman)
    // =========================================================================
    private IEnumerable<int> LoadoutRunBrass(Vector2 field)
    {
        const int ch = DivineChannelBrass;
        const int winBit = BrassExpedition.WinBit;
        const int gateBit = BrassExpedition.GateBit;

        Expedition mod = Conquest.Module(ch);
        if (mod == null)
        {
            Checkpoint("loadout_brass_module_present", false, "Conquest.Module(14) is null");
            yield break;
        }

        DivineEnsurePrereqBit(ch, gateBit, field);
        bool wonBefore = Conquest.Won(winBit);
        LoadoutForceSelectSlot(1); // SealWeapon57 (Twin-Rail Siege Marksman)
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        for (int attempt = 0; attempt < 3 && !mod.IsBattle; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !mod.IsBattle; w++) yield return 1;
        }

        int bossType = ModContent.NPCType<BrassAvatar>();
        NPC boss = null;
        for (int w = 0; w < 40 && boss == null; w++)
        {
            boss = DivineFindNpc(bossType);
            yield return 1;
        }

        bool started = mod.IsBattle && boss != null;
        Checkpoint("loadout_brass_started", started,
            $"isBattle={mod.IsBattle} bossFound={boss != null} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        var f = LoadoutLabRuntime.Fight;
        f.BeginFight("brass", ch, bossType, boss.lifeMax,
            LoadoutWeaponRail, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponRail)),
            LoadoutWeaponPulse, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponPulse)),
            Tick, LoadoutCountAmmo(AmmoID.Bullet));
        f.EnterPhase("Intro", Tick, boss.life);

        bool survival = IsSurvivalMode;
        bool diedInSurvival = false;
        if (survival)
            SurvivalBeginFight("brass", ch);

        Vector2 center = field;
        int stage = 0;
        int stageTick = 0;
        bool shotP1 = false, shotP2 = false, shotP3 = false, shotP4 = false, shotDefeat = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool focusTriggered = false, sawSkySword = false, broadsideSent = false, sawBroadsideProj = false;
        int focusCd = 0, broadsideCd = 0;

        int lastProgressTick = Tick;
        int lastProgressHp = boss.life;
        int lastStallLogTick = -9999;

        for (int t = 0; t < LoadoutMaxFightTicks && mod.IsBattle; t++)
        {
            LoadoutLabRuntime.CurrentTick = Tick;
            stageTick++;
            if (focusCd > 0) focusCd--;
            if (broadsideCd > 0) broadsideCd--;

            if (boss == null || !boss.active || boss.type != bossType)
                boss = DivineFindNpc(bossType);

            if (survival)
            {
                SurvivalTickObserve("brass");
                if (SurvivalCheckDeath("brass", ch, boss, stage.ToString()))
                {
                    diedInSurvival = true;
                    break;
                }
                SurvivalTryQuickHeal("brass");
            }

            if (boss == null)
            {
                if (stage != 5)
                {
                    stage = 5;
                    f.EnterPhase("Restoring", Tick, 0);
                }
                LoadoutLabRuntime.SetNeutral();
                yield return 1;
                continue;
            }

            float hp = boss.life / (float)Math.Max(1, boss.lifeMax);

            // Detect stage transitions from public boss state
            if (stage == 0 && !boss.dontTakeDamage)
            {
                stage = 1; stageTick = 0; sawP1 = true;
                f.EnterPhase("P1", Tick, boss.life);
                lastProgressTick = Tick; lastProgressHp = boss.life;
                Log("loadout_brass_phase", new { stage = "P1", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 1 && boss.dontTakeDamage && hp <= 0.74f)
            {
                stage = 12; stageTick = 0;
                f.EnterPhase("T2", Tick, boss.life);
                Log("loadout_brass_phase", new { stage = "T2", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 12 && !boss.dontTakeDamage)
            {
                stage = 2; stageTick = 0; sawP2 = true;
                f.EnterPhase("P2", Tick, boss.life);
                lastProgressTick = Tick; lastProgressHp = boss.life;
                Log("loadout_brass_phase", new { stage = "P2", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 2 && boss.dontTakeDamage && hp <= 0.47f)
            {
                stage = 23; stageTick = 0;
                f.EnterPhase("T3", Tick, boss.life);
                Log("loadout_brass_phase", new { stage = "T3", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 23 && !boss.dontTakeDamage)
            {
                stage = 3; stageTick = 0; sawP3 = true;
                f.EnterPhase("P3", Tick, boss.life);
                lastProgressTick = Tick; lastProgressHp = boss.life;
                Log("loadout_brass_phase", new { stage = "P3", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 3 && boss.dontTakeDamage && hp <= 0.22f)
            {
                stage = 34; stageTick = 0;
                f.EnterPhase("T4", Tick, boss.life);
                Log("loadout_brass_phase", new { stage = "T4", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 34 && !boss.dontTakeDamage)
            {
                stage = 4; stageTick = 0; sawP4 = true;
                f.EnterPhase("P4", Tick, boss.life);
                lastProgressTick = Tick; lastProgressHp = boss.life;
                Log("loadout_brass_phase", new { stage = "P4", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }
            else if (stage == 4 && boss.dontTakeDamage && boss.life <= 1)
            {
                stage = 5; stageTick = 0;
                f.EnterPhase("Defeat", Tick, boss.life);
                Log("loadout_brass_phase", new { stage = "Defeat", hp = MathF.Round(hp, 3), status = Conquest.Status(ch, P) });
            }

            if (stage is 1 or 2 or 3 or 4)
                LoadoutTrackStall("brass", ch, boss, ref lastProgressTick, ref lastProgressHp, ref lastStallLogTick);

            switch (stage)
            {
                case 0: // Intro
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    else if (stageTick == 1)
                        Move(center);
                    break;

                case 1: // Phase I Duel
                    if (survival)
                    {
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    }
                    else
                    {
                        if (stageTick % 24 == 1)
                        {
                            float duelX = MathHelper.Clamp(boss.Center.X + (boss.Center.X >= center.X ? -220f : 220f),
                                center.X - 340f, center.X + 340f);
                            LoadoutMoveIfFar(new Vector2(duelX, center.Y), 14f);
                        }
                        if (!focusTriggered && stageTick >= 100 && focusCd == 0)
                        {
                            Conquest.Send(ch, 1);
                            focusCd = 110;
                            if (P.GetModPlayer<BrassPlayer>().IsClashFocusActive)
                                focusTriggered = true;
                        }
                    }
                    LoadoutFireWeaponAt(boss, boss, preferredSlot: 1, field.Y);
                    if (!shotP1 && f.WeaponBossHits >= 3 && stageTick >= 70)
                    {
                        shotP1 = true;
                        Still(LoadoutStillName("14_brass_p1"));
                    }
                    break;

                case 12: // Transition -> P2
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    break;

                case 2: // Phase II Shatter + Refuge Ward
                    if (survival)
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    else if (stageTick == 1 || stageTick % 40 == 0)
                        LoadoutMoveIfFar(new Vector2(center.X - 310f, center.Y), 10f);
                    LoadoutFireWeaponAt(boss, boss, preferredSlot: 1, field.Y);
                    if (!shotP2 && stageTick >= 140)
                    {
                        shotP2 = true;
                        Still(LoadoutStillName("14_brass_p2"));
                    }
                    break;

                case 23: // Transition -> P3
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    else if (stageTick == 1)
                        Move(center);
                    break;

                case 3: // Phase III Sky Engine
                    if (!sawSkySword && DivineHasModProjectile("BrassSkySwordProj"))
                        sawSkySword = true;
                    if (survival)
                    {
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    }
                    else
                    {
                        if (stageTick % 30 == 1)
                        {
                            float rx = (stageTick / 60) % 2 == 0 ? center.X + 260f : center.X - 260f;
                            LoadoutMoveIfFar(new Vector2(rx, center.Y), 14f);
                        }
                        if (stageTick >= 240 && focusCd == 0)
                        {
                            Conquest.Send(ch, 1);
                            focusCd = 120;
                            if (P.GetModPlayer<BrassPlayer>().IsClashFocusActive)
                                focusTriggered = true;
                        }
                    }
                    LoadoutFireWeaponAt(boss, boss, preferredSlot: 1, field.Y);
                    if (!shotP3 && (sawSkySword || stageTick >= 220))
                    {
                        shotP3 = true;
                        Still(LoadoutStillName("14_brass_p3"));
                    }
                    break;

                case 34: // Transition -> P4
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    else if (stageTick == 1)
                        Move(new Vector2(center.X - BrassExpedition.GunlineFlankOffset, center.Y));
                    break;

                case 4: // Phase IV Final Stand + Allied Gunline Broadside
                    if (survival)
                        SurvivalSteerBrass(stage, stageTick, center, boss, field.Y, ref focusTriggered, ref focusCd);
                    else if (stageTick == 1 || stageTick % 25 == 0)
                        LoadoutMoveIfFar(new Vector2(center.X - BrassExpedition.GunlineFlankOffset, center.Y), 10f);

                    if (stageTick >= 75 && broadsideCd == 0)
                    {
                        Conquest.Send(ch, 2);
                        broadsideSent = true;
                        broadsideCd = 150;
                    }
                    if (broadsideSent && DivineHasModProjectile("BrassGunlineSalvoProj", broadside: true))
                        sawBroadsideProj = true;

                    // Brief rally window so Allied Broadside fires & breaks guard, then full weapon DPS to finish
                    if (sawBroadsideProj || stageTick >= 150)
                        LoadoutFireWeaponAt(boss, boss, preferredSlot: 1, field.Y);
                    else
                        LoadoutLabRuntime.SetNeutral();

                    if (!shotP4 && (sawBroadsideProj || stageTick >= 140))
                    {
                        shotP4 = true;
                        Still(LoadoutStillName("14_brass_p4"));
                    }
                    break;

                case 5: // Staged Defeat
                    LoadoutLabRuntime.SetNeutral();
                    if (!shotDefeat && stageTick >= 65)
                    {
                        shotDefeat = true;
                        Still(LoadoutStillName("14_brass_defeat"));
                    }
                    break;
            }

            yield return 1;
        }

        LoadoutLabRuntime.SetNeutral();
        if (survival && diedInSurvival)
        {
            int deadAmmoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
            SurvivalHandleDeathAbort("brass", ch, boss, deadAmmoSpent);
            yield break;
        }

        bool timedOut = mod.IsBattle;
        f.CloseCurrentPhase(Tick, boss?.life ?? 0);

        if (timedOut)
        {
            Log("loadout_brass_timeout", LoadoutBuildTimeoutDetail("brass", ch, boss, stage.ToString(), stageTick));
            Still(LoadoutStillName("14_brass_timeout"));
            Conquest.Send(ch, 3);
            for (int w = 0; w < 220 && mod.IsBattle; w++) yield return 1;
            if (mod.IsBattle)
            {
                Move(new Vector2(MathHelper.Clamp(center.X + 2400f, 1600f, Main.maxTilesX * 16f - 1600f), center.Y));
                for (int w = 0; w < 650 && mod.IsBattle; w++) yield return 1;
                Move(center);
            }
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(center);
        for (int i = 0; i < 4; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Brass");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("BrassAnvilHeart");
        int ammoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
        bool realCombatOk = LoadoutEvaluateRealCombat(f, ammoSpent, minRealDamageFraction: 0.60f, out string combatDetail);

        Checkpoint("loadout_brass_real_combat", realCombatOk, combatDetail);
        Checkpoint("loadout_brass_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4} focus={focusTriggered} skySword={sawSkySword}");
        Checkpoint("loadout_brass_mechanics", broadsideSent && sawBroadsideProj,
            $"broadsideSent={broadsideSent} salvoSeen={sawBroadsideProj}");
        Checkpoint("loadout_brass_won", !timedOut && wonNow && hasRelic,
            $"timedOut={timedOut} wonNow={wonNow} BrassAnvilHeart={hasRelic}");
        Checkpoint("loadout_brass_cleanup", !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"isBattle={mod.IsBattle} busy={Conquest.Busy} leftovers={leftovers}");
        LoadoutLogFightSummary("brass", timedOut, wonNow, hasRelic, ammoSpent, leftovers);
        if (survival)
            SurvivalFinishFight("brass", timedOut, wonNow, hasRelic);
    }

    // =========================================================================
    // 1: Channel 15 - Orchard (OrchardColossus, Win Bit 9, Gate Bit 3)
    // Primary Weapon: SealWeapon57 (Twin-Rail Siege Marksman)
    // =========================================================================
    private IEnumerable<int> LoadoutRunOrchard(Vector2 field)
    {
        const int ch = DivineChannelOrchard;
        const int winBit = OrchardSystem.WinBit;
        const int gateBit = OrchardSystem.RequiredGateBit;

        Expedition mod = Conquest.Module(ch);
        OrchardSystem sys = OrchardSystem.Instance;
        if (mod == null || sys == null)
        {
            Checkpoint("loadout_orchard_module_present", false, "OrchardSystem unavailable");
            yield break;
        }

        DivineEnsurePrereqBit(ch, gateBit, field);
        bool wonBefore = Conquest.Won(winBit);
        LoadoutForceSelectSlot(1); // SealWeapon57 (Twin-Rail Siege Marksman)
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        for (int attempt = 0; attempt < 3 && !sys.Active; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !sys.Active; w++) yield return 1;
        }

        bool started = sys.Active && mod.IsBattle;
        Checkpoint("loadout_orchard_started", started,
            $"active={sys.Active} stage={sys.Stage} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        int bossType = ModContent.NPCType<OrchardColossus>();
        int podType = ModContent.NPCType<OrchardHeartPod>();
        var f = LoadoutLabRuntime.Fight;
        f.BeginFight("orchard", ch, bossType, 78000,
            LoadoutWeaponRail, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponRail)),
            LoadoutWeaponPulse, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponPulse)),
            Tick, LoadoutCountAmmo(AmmoID.Bullet));
        f.EnterPhase("Intro", Tick, 78000);

        bool survival = IsSurvivalMode;
        bool diedInSurvival = false;
        if (survival)
            SurvivalBeginFight("orchard", ch);

        bool shotP1 = false, shotP2 = false, shotP3 = false, shotP4 = false, shotVictory = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool purgedManual = false, brokePod = false, sawExposed = false, sawSkyBreath = false;
        bool hadPodPrev = false;
        byte lastPhase = 0;
        OrchardStage lastStage = OrchardStage.Idle;

        int lastProgressTick = Tick;
        int lastProgressHp = 78000;
        int lastStallLogTick = -9999;

        for (int t = 0; t < LoadoutMaxFightTicks && sys.Active; t++)
        {
            LoadoutLabRuntime.CurrentTick = Tick;

            NPC boss = DivineFindNpc(bossType);
            NPC pod = DivineFindNpc(podType);
            if (boss != null && boss.lifeMax > 0)
                f.BossLifeMax = boss.lifeMax;

            if (survival)
            {
                SurvivalTickObserve("orchard");
                if (SurvivalCheckDeath("orchard", ch, boss, $"{sys.Stage}/P{sys.Phase}"))
                {
                    diedInSurvival = true;
                    break;
                }
                SurvivalTryQuickHeal("orchard");
            }

            if (hadPodPrev && pod == null && sys.Stage == OrchardStage.Combat)
                brokePod = true;
            hadPodPrev = pod != null;

            if (sys.Stage != lastStage || sys.Phase != lastPhase)
            {
                lastStage = sys.Stage;
                lastPhase = sys.Phase;
                string pLabel = sys.Stage == OrchardStage.Combat ? $"P{sys.Phase}"
                    : sys.Stage == OrchardStage.Transition ? $"T{sys.Phase + 1}"
                    : sys.Stage.ToString();
                f.EnterPhase(pLabel, Tick, boss?.life ?? 0);
                lastProgressTick = Tick;
                lastProgressHp = boss?.life ?? 0;
                Log("loadout_orchard_state", new
                {
                    stage = sys.Stage.ToString(),
                    phase = (int)sys.Phase,
                    annih = sys.AnnihilationTicks,
                    status = Conquest.Status(ch, P)
                });
            }

            if (sys.ExposedTicks > 0) sawExposed = true;
            if (sys.Phase >= 3 && sys.BreathState is OrchardBreath.Inhale or OrchardBreath.Exhale)
                sawSkyBreath = true;

            if (sys.Stage == OrchardStage.Combat && boss != null)
                LoadoutTrackStall("orchard", ch, boss, ref lastProgressTick, ref lastProgressHp, ref lastStallLogTick);

            if (sys.Stage == OrchardStage.Intro)
            {
                LoadoutLabRuntime.SetNeutral();
                if (survival)
                    SurvivalSteerOrchard(sys, boss, pod, field.Y, ref purgedManual);
                else if (sys.Tick == 1)
                    Move(sys.Center);
            }
            else if (sys.Stage == OrchardStage.Transition)
            {
                LoadoutLabRuntime.SetNeutral();
                if (survival)
                    SurvivalSteerOrchard(sys, boss, pod, field.Y, ref purgedManual);
                else
                    LoadoutMoveIfFar(sys.Center, 16f);
            }
            else if (sys.Stage == OrchardStage.Combat)
            {
                NPC target = pod ?? boss;
                if (survival)
                    SurvivalSteerOrchard(sys, boss, pod, field.Y, ref purgedManual);

                switch (sys.Phase)
                {
                    case 1:
                        sawP1 = true;
                        if (!survival && sys.Tick % 30 == 1) LoadoutMoveIfFar(sys.Center, 14f);
                        LoadoutFireWeaponAt(target, boss, preferredSlot: 1, field.Y);
                        if (!shotP1 && f.WeaponBossHits >= 3 && sys.Tick >= 70)
                        {
                            shotP1 = true;
                            Still(LoadoutStillName("15_orchard_p1"));
                        }
                        break;

                    case 2:
                        sawP2 = true;
                        if (!survival)
                        {
                            Vector2 safeBrazier = sys.RightBrazierLit ? sys.RightBrazier : sys.LeftBrazier;
                            if (sys.Tick == 1 || sys.Tick % 35 == 0)
                                LoadoutMoveIfFar(safeBrazier, 12f);
                            if (!purgedManual && sys.PurgeCooldown == 0 && sys.Tick >= 120)
                            {
                                Move(safeBrazier);
                                Conquest.Send(ch, 1);
                                purgedManual = true;
                            }
                        }
                        LoadoutFireWeaponAt(target, boss, preferredSlot: 1, field.Y);
                        if (!shotP2 && sys.Tick >= 110)
                        {
                            shotP2 = true;
                            Still(LoadoutStillName("15_orchard_p2"));
                        }
                        break;

                    case 3:
                        sawP3 = true;
                        if (!survival)
                        {
                            Vector2 litP3 = sys.LeftBrazierLit ? sys.LeftBrazier : sys.RightBrazier;
                            if (sys.Tick % 30 == 1) LoadoutMoveIfFar(litP3, 12f);
                        }
                        LoadoutFireWeaponAt(target, boss, preferredSlot: 1, field.Y);
                        if (!shotP3 && (sawSkyBreath || sys.Tick >= 175))
                        {
                            shotP3 = true;
                            Still(LoadoutStillName("15_orchard_p3"));
                        }
                        break;

                    default: // Phase 4: Allies + Medic + Flamer Overload + Annihilation Timer
                        sawP4 = true;
                        if (!survival)
                        {
                            if (sys.Tick == 1 || sys.Tick % 28 == 0)
                                LoadoutMoveIfFar(sys.Center, 12f);
                            if (sys.PurgeCooldown == 0 && sys.Tick >= 90)
                            {
                                Move(sys.Center);
                                Conquest.Send(ch, 1);
                                purgedManual = true;
                            }
                        }
                        LoadoutFireWeaponAt(target, boss, preferredSlot: 1, field.Y);
                        if (!shotP4 && (sys.ExposedTicks > 0 || sys.Tick >= 120))
                        {
                            shotP4 = true;
                            Still(LoadoutStillName("15_orchard_p4"));
                        }
                        break;
                }
            }
            else if (sys.Stage == OrchardStage.Victory)
            {
                LoadoutLabRuntime.SetNeutral();
                if (!shotVictory && sys.Tick >= 55)
                {
                    shotVictory = true;
                    Still(LoadoutStillName("15_orchard_victory"));
                }
            }

            yield return 1;
        }

        LoadoutLabRuntime.SetNeutral();
        if (survival && diedInSurvival)
        {
            int deadAmmoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
            SurvivalHandleDeathAbort("orchard", ch, DivineFindNpc(bossType), deadAmmoSpent);
            yield break;
        }

        bool timedOut = sys.Active;
        f.CloseCurrentPhase(Tick, DivineFindNpc(bossType)?.life ?? 0);

        if (timedOut)
        {
            Log("loadout_orchard_timeout", LoadoutBuildTimeoutDetail("orchard", ch, DivineFindNpc(bossType), $"{sys.Stage}/P{sys.Phase}", sys.Tick));
            Still(LoadoutStillName("15_orchard_timeout"));
            Conquest.Send(ch, 2);
            for (int w = 0; w < 240 && sys.Active; w++) yield return 1;
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(field);
        for (int i = 0; i < 4; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Orchard");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("OrchardCenserRelic");
        int ammoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
        bool realCombatOk = LoadoutEvaluateRealCombat(f, ammoSpent, minRealDamageFraction: 0.60f, out string combatDetail);

        Checkpoint("loadout_orchard_real_combat", realCombatOk, combatDetail);
        Checkpoint("loadout_orchard_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4} skyBreath={sawSkyBreath}");
        Checkpoint("loadout_orchard_mechanics", brokePod || purgedManual || sawExposed,
            $"pod={brokePod} purge={purgedManual} exposed={sawExposed}");
        Checkpoint("loadout_orchard_won", !timedOut && wonNow && hasRelic,
            $"timedOut={timedOut} wonNow={wonNow} OrchardCenserRelic={hasRelic}");
        Checkpoint("loadout_orchard_cleanup", !sys.Active && !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"active={sys.Active} busy={Conquest.Busy} leftovers={leftovers}");
        LoadoutLogFightSummary("orchard", timedOut, wonNow, hasRelic, ammoSpent, leftovers);
        if (survival)
            SurvivalFinishFight("orchard", timedOut, wonNow, hasRelic);
    }

    // =========================================================================
    // 2: Channel 16 - Refraction (RefractionAvatar, Win Bit 10, Gate Chapter A)
    // Primary Weapon: SealWeapon55 (Pulse Accelerator Carbine, Markerlight Homing)
    // =========================================================================
    private IEnumerable<int> LoadoutRunRefraction(Vector2 field)
    {
        const int ch = DivineChannelRefraction;
        const int winBit = RefractionSystem.WinBit;

        Expedition mod = Conquest.Module(ch);
        RefractionSystem sys = RefractionSystem.Current;
        if (mod == null || sys == null)
        {
            Checkpoint("loadout_refraction_module_present", false, "RefractionSystem unavailable");
            yield break;
        }

        DivineEnsureChapterA(ch);
        Checkpoint("loadout_refraction_prereq_unlocked", RefractionSystem.Unlocked,
            $"chapterVictories=0x{ChapterWorld.World.Victories:X2}");
        if (!RefractionSystem.Unlocked)
            yield break;

        bool wonBefore = Conquest.Won(winBit);
        LoadoutForceSelectSlot(0); // SealWeapon55 (Pulse Accelerator Carbine)
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        for (int attempt = 0; attempt < 3 && !sys.State.Active; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !sys.State.Active; w++) yield return 1;
        }

        bool started = sys.State.Active && mod.IsBattle;
        Checkpoint("loadout_refraction_started", started,
            $"active={sys.State.Active} stage={sys.State.Stage} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        int bossType = ModContent.NPCType<RefractionAvatar>();
        var f = LoadoutLabRuntime.Fight;
        f.BeginFight("refraction", ch, bossType, 64000,
            LoadoutWeaponPulse, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponPulse)),
            LoadoutWeaponRail, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponRail)),
            Tick, LoadoutCountAmmo(AmmoID.Bullet));
        f.EnterPhase("Intro", Tick, 64000);

        bool survival = IsSurvivalMode;
        bool diedInSurvival = false;
        if (survival)
            SurvivalBeginFight("refraction", ch);

        bool shotP1 = false, shotP2 = false, shotP3 = false, shotP4 = false, shotVictory = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool sawNegSpace = false, sawInverted = false, sawReflect = false, sawCounterFire = false;
        RefractionStage lastStage = RefractionStage.Idle;
        bool lastInTransition = false;
        int focusCd = 0;
        int dyingTicks = 0;

        int lastProgressTick = Tick;
        int lastProgressHp = 64000;
        int lastStallLogTick = -9999;

        for (int t = 0; t < LoadoutMaxFightTicks && sys.State.Active; t++)
        {
            LoadoutLabRuntime.CurrentTick = Tick;
            if (focusCd > 0) focusCd--;

            RefractionSnapshot s = sys.State;
            NPC boss = DivineFindNpc(bossType);
            if (boss != null && boss.lifeMax > 0)
                f.BossLifeMax = boss.lifeMax;

            if (survival)
            {
                SurvivalTickObserve("refraction");
                if (SurvivalCheckDeath("refraction", ch, boss, s.Stage.ToString()))
                {
                    diedInSurvival = true;
                    break;
                }
                SurvivalTryQuickHeal("refraction");
            }

            bool inTransition = s.TransitionTick > 0;
            if (s.Stage != lastStage || inTransition != lastInTransition)
            {
                lastStage = s.Stage;
                lastInTransition = inTransition;
                string phaseLabel = inTransition
                    ? s.Stage switch
                    {
                        RefractionStage.Phase2 => "T2",
                        RefractionStage.Phase3 => "T3",
                        RefractionStage.Phase4 => "T4",
                        _ => s.Stage.ToString()
                    }
                    : s.Stage.ToString();
                f.EnterPhase(phaseLabel, Tick, boss?.life ?? 0);
                lastProgressTick = Tick;
                lastProgressHp = boss?.life ?? 0;
                Log("loadout_refraction_stage", new
                {
                    stage = phaseLabel,
                    stageTick = s.StageTick,
                    status = Conquest.Status(ch, P)
                });
            }

            if (s.Stage is RefractionStage.Phase1 or RefractionStage.Phase2 or RefractionStage.Phase3 or RefractionStage.Phase4
                && s.TransitionTick == 0 && boss != null && !boss.dontTakeDamage)
            {
                LoadoutTrackStall("refraction", ch, boss, ref lastProgressTick, ref lastProgressHp, ref lastStallLogTick);
            }

            switch (s.Stage)
            {
                case RefractionStage.Intro:
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);
                    else if (s.StageTick == 1)
                        Move(s.Anchor);
                    break;

                case RefractionStage.Phase1:
                {
                    sawP1 = true;
                    if (survival)
                        SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);
                    else if (s.StageTick % 30 == 1)
                        LoadoutMoveIfFar(s.Anchor, 14f);
                    NPC fold = DivineFindRefractionNode(s.Serial, RefractionNodeKind.FoldNode);
                    NPC target = fold ?? boss;
                    LoadoutFireWeaponAt(target, boss, preferredSlot: 0, field.Y);
                    if (!shotP1 && f.WeaponBossHits >= 5 && s.StageTick >= 80)
                    {
                        shotP1 = true;
                        Still(LoadoutStillName("16_refraction_p1"));
                    }
                    break;
                }

                case RefractionStage.Phase2:
                {
                    sawP2 = true;
                    if (s.TransitionTick > 0)
                    {
                        LoadoutLabRuntime.SetNeutral();
                        if (survival)
                            SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);
                        break;
                    }

                    if (survival)
                        SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);

                    if (!s.PuzzleInverted && s.KeystonePos != Vector2.Zero)
                    {
                        if (!survival)
                        {
                            LoadoutMoveIfFar(DivineCenterToFeet(s.KeystonePos), 12f);
                            if (s.IsInsideNegativeSpace(P.Center))
                                sawNegSpace = true;
                        }

                        NPC ks = DivineFindRefractionNode(s.Serial, RefractionNodeKind.Keystone);
                        if (ks != null)
                        {
                            LoadoutFireWeaponAt(ks, boss, preferredSlot: 0, field.Y);
                        }
                        else if (boss != null)
                        {
                            float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
                            // Wait briefly for Keystone to materialize if boss is already near Phase 3 gate
                            if (hp > 0.52f || s.StageTick >= 360)
                                LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                            else
                                LoadoutLabRuntime.SetNeutral();
                        }
                    }
                    else
                    {
                        if (s.PuzzleInverted) sawInverted = true;
                        LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                    }

                    if (!shotP2 && (sawInverted || s.PuzzleTick >= 110))
                    {
                        shotP2 = true;
                        Still(LoadoutStillName("16_refraction_p2"));
                    }
                    break;
                }

                case RefractionStage.Phase3:
                {
                    sawP3 = true;
                    if (s.TransitionTick > 0)
                    {
                        LoadoutLabRuntime.SetNeutral();
                        if (survival)
                            SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);
                        break;
                    }

                    if (survival)
                    {
                        SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);
                    }
                    else
                    {
                        if (s.PrismAnchorA != Vector2.Zero)
                            LoadoutMoveIfFar(DivineCenterToFeet(s.PrismAnchorA), 12f);

                        if (s.SkyBeamTick is >= 92 and <= 116 && focusCd == 0)
                        {
                            Conquest.Send(ch, 1);
                            focusCd = 90;
                        }
                    }
                    if (s.AstrolabeStagger > 0)
                        sawReflect = true;

                    float hp = boss != null ? boss.life / (float)Math.Max(1, boss.lifeMax) : 1f;
                    // Allow Astrolabe reflection mechanic to complete before crossing Phase 4 gate
                    if (boss != null && (sawReflect || hp > 0.27f || s.StageTick >= 380))
                        LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                    else
                        LoadoutLabRuntime.SetNeutral();

                    if (!shotP3 && (sawReflect || s.SkyBeamTick >= 90 || s.StageTick >= 280))
                    {
                        shotP3 = true;
                        Still(LoadoutStillName("16_refraction_p3"));
                    }
                    break;
                }

                case RefractionStage.Phase4:
                {
                    sawP4 = true;
                    if (s.TransitionTick > 0)
                    {
                        LoadoutLabRuntime.SetNeutral();
                        if (survival)
                            SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);
                        break;
                    }

                    // Relay shock and a last projectile can both land in one update.
                    // Observe the actual three-tower discharge before the dying branch
                    // stops weapon input. A win by itself is never proof of counterfire.
                    if (s.CounterFireTick > 0 && !shotP4)
                    {
                        shotP4 = true;
                        sawCounterFire = s.RelayCyclesCleared > 0 && s.ChargedRelayCount == 3 && s.AnnihilationTicks == 0;
                        Log("loadout_refraction_discharge", new
                        {
                            s.CounterFireTick, s.RelayCyclesCleared, s.ChargedRelayCount, s.AnnihilationTicks,
                            life = boss?.life, dying = boss != null && boss.life <= 1 && boss.dontTakeDamage
                        });
                        Still(LoadoutStillName("16_refraction_p4"));
                    }

                    if (boss != null && boss.life <= 1 && boss.dontTakeDamage)
                    {
                        LoadoutLabRuntime.SetNeutral();
                        dyingTicks++;
                        if (!shotVictory && dyingTicks >= 55)
                        {
                            shotVictory = true;
                            Still(LoadoutStillName("16_refraction_victory"));
                        }
                        break;
                    }

                    if (survival)
                        SurvivalSteerRefraction(s, boss, field.Y, ref sawNegSpace, ref focusCd);

                    if (s.CounterFireTick > 0)
                    {
                        if (!survival)
                            LoadoutMoveIfFar(s.Anchor, 14f);
                        LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                    }
                    else if (s.AnnihilationTicks > 0 && s.ChargedRelayCount < 3)
                    {
                        if (!survival)
                        {
                            int targetSlot = s.RelayCharge0 < 100f ? 0 : s.RelayCharge1 < 100f ? 1 : 2;
                            Vector2 pylon = s.GetRelayPos(targetSlot);
                            LoadoutMoveIfFar(DivineCenterToFeet(pylon), 12f);

                            if (focusCd == 0)
                            {
                                Conquest.Send(ch, 1);
                                focusCd = 190;
                            }
                        }

                        NPC disruptor = DivineFindRefractionNode(s.Serial, RefractionNodeKind.Disruptor);
                        if (disruptor != null)
                            LoadoutFireWeaponAt(disruptor, boss, preferredSlot: 0, field.Y);
                        else if (boss != null)
                            LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                        else
                            LoadoutLabRuntime.SetNeutral();
                    }
                    else
                    {
                        LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                    }
                    break;
                }

                case RefractionStage.OutroWon:
                    LoadoutLabRuntime.SetNeutral();
                    if (!shotVictory && s.StageTick >= 40)
                    {
                        shotVictory = true;
                        Still(LoadoutStillName("16_refraction_victory"));
                    }
                    break;
            }

            yield return 1;
        }

        LoadoutLabRuntime.SetNeutral();
        if (survival && diedInSurvival)
        {
            int deadAmmoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
            SurvivalHandleDeathAbort("refraction", ch, DivineFindNpc(bossType), deadAmmoSpent);
            yield break;
        }

        bool timedOut = sys.State.Active;
        f.CloseCurrentPhase(Tick, DivineFindNpc(bossType)?.life ?? 0);

        if (timedOut)
        {
            Log("loadout_refraction_timeout", LoadoutBuildTimeoutDetail("refraction", ch, DivineFindNpc(bossType), sys.State.Stage.ToString(), sys.State.StageTick));
            Still(LoadoutStillName("16_refraction_timeout"));
            Conquest.Send(ch, 2);
            for (int w = 0; w < 260 && sys.State.Active; w++) yield return 1;
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(field);
        for (int i = 0; i < 4; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Refraction");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("RefractionLens");
        int ammoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
        bool realCombatOk = LoadoutEvaluateRealCombat(f, ammoSpent, minRealDamageFraction: 0.60f, out string combatDetail);

        Checkpoint("loadout_refraction_real_combat", realCombatOk, combatDetail);
        Checkpoint("loadout_refraction_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4}");
        Checkpoint("loadout_refraction_mechanics", sawNegSpace && sawInverted && sawReflect && sawCounterFire,
            $"negSpace={sawNegSpace} inverted={sawInverted} reflect={sawReflect} counterFire={sawCounterFire}");
        Checkpoint("loadout_refraction_won", !timedOut && wonNow && hasRelic,
            $"timedOut={timedOut} wonNow={wonNow} RefractionLens={hasRelic}");
        Checkpoint("loadout_refraction_cleanup", !sys.State.Active && !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"active={sys.State.Active} busy={Conquest.Busy} leftovers={leftovers}");
        LoadoutLogFightSummary("refraction", timedOut, wonNow, hasRelic, ammoSpent, leftovers);
        if (survival)
            SurvivalFinishFight("refraction", timedOut, wonNow, hasRelic);
    }

    // =========================================================================
    // 3: Channel 17 - Velvet (VelvetCantorNpc, Win Bit 11, Gate Bit 4)
    // Primary Weapon: SealWeapon55 (Pulse Accelerator Carbine, Markerlight Homing)
    // =========================================================================
    private IEnumerable<int> LoadoutRunVelvet(Vector2 field)
    {
        const int ch = DivineChannelVelvet;
        const int winBit = 11;
        const int gateBit = 4;

        Expedition mod = Conquest.Module(ch);
        VelvetSystem sys = VelvetSystem.Instance;
        if (mod == null || sys == null)
        {
            Checkpoint("loadout_velvet_module_present", false, "VelvetSystem unavailable");
            yield break;
        }

        DivineEnsurePrereqBit(ch, gateBit, field);
        bool wonBefore = Conquest.Won(winBit);
        LoadoutForceSelectSlot(0); // SealWeapon55 (Pulse Accelerator Carbine)
        Move(field);
        ClearFoes();
        for (int i = 0; i < 4; i++) yield return 1;

        for (int attempt = 0; attempt < 3 && !sys.Active; attempt++)
        {
            Conquest.Send(ch, 0);
            for (int w = 0; w < 10 && !sys.Active; w++) yield return 1;
        }

        bool started = sys.Active && mod.IsBattle;
        Checkpoint("loadout_velvet_started", started,
            $"active={sys.Active} phase={sys.Phase} wonBefore={wonBefore} status={Conquest.Status(ch, P)}");
        if (!started)
            yield break;

        int bossType = ModContent.NPCType<VelvetCantorNpc>();
        int resType = ModContent.NPCType<VelvetResonatorNpc>();
        int shackleType = ModContent.NPCType<VelvetShackleNpc>();

        var f = LoadoutLabRuntime.Fight;
        f.BeginFight("velvet", ch, bossType, 96000,
            LoadoutWeaponPulse, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponPulse)),
            LoadoutWeaponRail, Lang.GetItemNameValue(Conquest.Weapon(LoadoutWeaponRail)),
            Tick, LoadoutCountAmmo(AmmoID.Bullet));
        f.EnterPhase("Intro", Tick, 96000);

        bool survival = IsSurvivalMode;
        bool diedInSurvival = false;
        if (survival)
            SurvivalBeginFight("velvet", ch);

        bool shotP1 = false, shotP2 = false, shotP3 = false, shotP4 = false, shotVictory = false;
        bool sawP1 = false, sawP2 = false, sawP3 = false, sawP4 = false;
        bool alcoveProtected = false, brokeResonator = false, sawGrandStrike = false;
        bool hadResPrev = false;
        VelvetPhase lastPhase = VelvetPhase.Idle;
        int focusCd = 0;

        int lastProgressTick = Tick;
        int lastProgressHp = 96000;
        int lastStallLogTick = -9999;

        for (int t = 0; t < LoadoutMaxFightTicks && sys.Active; t++)
        {
            LoadoutLabRuntime.CurrentTick = Tick;
            if (focusCd > 0) focusCd--;

            NPC boss = sys.Boss;
            if (boss != null && boss.lifeMax > 0)
                f.BossLifeMax = boss.lifeMax;

            if (survival)
            {
                SurvivalTickObserve("velvet");
                if (SurvivalCheckDeath("velvet", ch, boss, sys.Phase.ToString()))
                {
                    diedInSurvival = true;
                    break;
                }
                SurvivalTryQuickHeal("velvet");
            }

            if (sys.Phase != lastPhase)
            {
                lastPhase = sys.Phase;
                f.EnterPhase(sys.Phase.ToString(), Tick, boss?.life ?? 0);
                lastProgressTick = Tick;
                lastProgressHp = boss?.life ?? 0;
                Log("loadout_velvet_phase", new
                {
                    phase = sys.Phase.ToString(),
                    seals = (int)sys.SealsBroken,
                    countdown = sys.CountdownTicks,
                    status = Conquest.Status(ch, P)
                });
            }

            if (sys.Phase is VelvetPhase.Phase1 or VelvetPhase.Phase2 or VelvetPhase.Phase3 or VelvetPhase.Phase4
                && boss != null && !boss.dontTakeDamage && !sys.AegisActive)
            {
                LoadoutTrackStall("velvet", ch, boss, ref lastProgressTick, ref lastProgressHp, ref lastStallLogTick);
            }

            switch (sys.Phase)
            {
                case VelvetPhase.Intro:
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);
                    else if (sys.PhaseTick == 1)
                        Move(sys.ArenaCenter);
                    break;

                case VelvetPhase.Phase1:
                    sawP1 = true;
                    if (survival)
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);
                    else if (sys.PhaseTick % 30 == 1)
                        LoadoutMoveIfFar(sys.ArenaCenter, 14f);
                    LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                    if (!shotP1 && f.WeaponBossHits >= 5 && sys.PhaseTick >= 80)
                    {
                        shotP1 = true;
                        Still(LoadoutStillName("17_velvet_p1"));
                    }
                    break;

                case VelvetPhase.ToPhase2:
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);
                    else if (sys.PhaseTick == 1)
                        Move(sys.LeftAlcove);
                    break;

                case VelvetPhase.Phase2:
                {
                    sawP2 = true;
                    if (sys.IsProtectedByAlcove(P.Center)) alcoveProtected = true;

                    NPC res = DivineFindByIndexOrType(sys.ResonatorNpcIndex, resType);
                    if (hadResPrev && res == null)
                        brokeResonator = true;
                    hadResPrev = res != null;

                    if (survival)
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);

                    if (res != null)
                    {
                        if (!survival)
                        {
                            LoadoutMoveIfFar(new Vector2(res.Center.X, sys.ArenaCenter.Y), 16f);
                            if (focusCd == 0)
                            {
                                Conquest.Send(ch, 1);
                                focusCd = 250;
                            }
                        }
                        LoadoutFireWeaponAt(res, boss, preferredSlot: 0, field.Y);
                    }
                    else
                    {
                        if (!survival && (sys.PhaseTick == 1 || sys.PhaseTick % 35 == 0))
                            LoadoutMoveIfFar(sys.LeftAlcove, 12f);

                        float hp = boss != null ? boss.life / (float)Math.Max(1, boss.lifeMax) : 1f;
                        // Hold briefly near Phase 3 threshold so Resonator spawn (~360t) is countered naturally
                        if (boss != null && (brokeResonator || sys.PhaseTick >= 420 || hp > 0.49f))
                            LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                        else
                            LoadoutLabRuntime.SetNeutral();
                    }

                    if (!shotP2 && (res != null || sys.PhaseTick >= 120))
                    {
                        shotP2 = true;
                        Still(LoadoutStillName("17_velvet_p2"));
                    }
                    break;
                }

                case VelvetPhase.ToPhase3:
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);
                    else if (sys.PhaseTick == 1)
                        Move(sys.ArenaCenter);
                    break;

                case VelvetPhase.Phase3:
                    sawP3 = true;
                    if (survival)
                    {
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);
                    }
                    else if (sys.PhaseTick % 35 == 1)
                    {
                        float rx = (sys.PhaseTick / 70) % 2 == 0 ? sys.ArenaCenter.X - 180f : sys.ArenaCenter.X + 180f;
                        LoadoutMoveIfFar(new Vector2(rx, sys.ArenaCenter.Y), 14f);
                    }
                    LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                    if (!shotP3 && sys.PhaseTick >= 145)
                    {
                        shotP3 = true;
                        Still(LoadoutStillName("17_velvet_p3"));
                    }
                    break;

                case VelvetPhase.ToPhase4:
                    LoadoutLabRuntime.SetNeutral();
                    if (survival)
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);
                    else if (sys.PhaseTick == 1)
                        Move(sys.ArenaCenter);
                    break;

                case VelvetPhase.Phase4:
                    sawP4 = true;
                    if (survival)
                        SurvivalSteerVelvet(sys, boss, resType, field.Y, ref alcoveProtected, ref focusCd);

                    if (sys.AegisActive)
                    {
                        if (sys.BeaconActive)
                        {
                            if (!survival)
                            {
                                LoadoutMoveIfFar(new Vector2(sys.BeaconPos.X, sys.ArenaCenter.Y), 12f);
                                if (focusCd == 0)
                                {
                                    Conquest.Send(ch, 1);
                                    focusCd = 245;
                                }
                            }
                            NPC shackle = DivineFindByIndexOrType(sys.ShackleNpcIndex, shackleType);
                            LoadoutFireWeaponAt(shackle ?? boss, boss, preferredSlot: 0, field.Y);
                        }
                        else
                        {
                            LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                        }
                    }
                    else
                    {
                        if (sys.GrandStrikeFired)
                            sawGrandStrike = true;
                        if (!survival && sys.GrandStrikeTick == 15)
                            Move(sys.ArenaCenter);
                        LoadoutFireWeaponAt(boss, boss, preferredSlot: 0, field.Y);
                        if (!shotP4 && sys.GrandStrikeTick >= 15)
                        {
                            shotP4 = true;
                            Still(LoadoutStillName("17_velvet_p4"));
                        }
                    }
                    break;

                case VelvetPhase.Won:
                    LoadoutLabRuntime.SetNeutral();
                    if (!shotVictory && sys.PhaseTick >= 45)
                    {
                        shotVictory = true;
                        Still(LoadoutStillName("17_velvet_victory"));
                    }
                    break;
            }

            yield return 1;
        }

        LoadoutLabRuntime.SetNeutral();
        if (survival && diedInSurvival)
        {
            int deadAmmoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
            SurvivalHandleDeathAbort("velvet", ch, sys.Boss, deadAmmoSpent);
            yield break;
        }

        bool timedOut = sys.Active;
        f.CloseCurrentPhase(Tick, sys.Boss?.life ?? 0);

        if (timedOut)
        {
            Log("loadout_velvet_timeout", LoadoutBuildTimeoutDetail("velvet", ch, sys.Boss, sys.Phase.ToString(), sys.PhaseTick));
            Still(LoadoutStillName("17_velvet_timeout"));
            Conquest.Send(ch, 2);
            for (int w = 0; w < 240 && sys.Active; w++) yield return 1;
        }

        for (int i = 0; i < 6; i++) yield return 1;
        Move(field);
        for (int i = 0; i < 4; i++) yield return 1;

        int leftovers = DivineCountLeftovers("Velvet");
        bool wonNow = Conquest.Won(winBit);
        bool hasRelic = DivineHasItem("VelvetSilencerDiapason");
        int ammoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet));
        bool realCombatOk = LoadoutEvaluateRealCombat(f, ammoSpent, minRealDamageFraction: 0.60f, out string combatDetail);

        Checkpoint("loadout_velvet_real_combat", realCombatOk, combatDetail);
        Checkpoint("loadout_velvet_all_phases", sawP1 && sawP2 && sawP3 && sawP4,
            $"p1={sawP1} p2={sawP2} p3={sawP3} p4={sawP4} alcove={alcoveProtected}");
        Checkpoint("loadout_velvet_mechanics", (brokeResonator || alcoveProtected) && sawGrandStrike,
            $"resonatorBroken={brokeResonator} alcove={alcoveProtected} grandStrike={sawGrandStrike}");
        Checkpoint("loadout_velvet_won", !timedOut && wonNow && hasRelic,
            $"timedOut={timedOut} wonNow={wonNow} VelvetSilencerDiapason={hasRelic}");
        Checkpoint("loadout_velvet_cleanup", !sys.Active && !mod.IsBattle && !Conquest.Busy && leftovers == 0,
            $"active={sys.Active} busy={Conquest.Busy} leftovers={leftovers}");
        LoadoutLogFightSummary("velvet", timedOut, wonNow, hasRelic, ammoSpent, leftovers);
        if (survival)
            SurvivalFinishFight("velvet", timedOut, wonNow, hasRelic);
    }

    // =========================================================================
    // Legal Endgame Gear, Weapon Aiming & Combat Telemetry Helpers
    // =========================================================================

    private void LoadoutEquipEndgameGear(int[] accessoryIds = null)
    {
        int[] accessories = accessoryIds ?? LoadoutAccessoryIds;
        Equip(LoadoutArmorFaction);
        for (int i = 0; i < accessories.Length; i++)
            P.armor[3 + i] = new Item(accessories[i]);

        Gear(0, Conquest.Weapon(LoadoutWeaponPulse), 1);
        Gear(1, Conquest.Weapon(LoadoutWeaponRail), 1);
        P.selectedItem = 0;

        // Clear native ammo slots 54..57 so Player.ChooseAmmo deterministically selects our stocked endgame bullets.
        for (int s = 54; s < Math.Min(58, P.inventory.Length); s++)
            P.inventory[s].TurnToAir();

        LoadoutReplenishAmmo();
    }

    private void LoadoutReplenishAmmo()
    {
        Gear(44, LoadoutAmmoItemType, 999);
        Gear(45, LoadoutAmmoItemType, 999);
        Gear(46, LoadoutAmmoItemType, 999);
    }

    private int LoadoutCountAmmo(int ammoId)
    {
        int total = 0;
        for (int i = 0; i < P.inventory.Length; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.ammo == ammoId)
                total += it.stack;
        }
        return total;
    }

    private void LoadoutForceSelectSlot(int slot)
    {
        LoadoutLabRuntime.SetNeutral();
        P.selectedItem = slot;
    }

    private void LoadoutMoveIfFar(Vector2 feet, float tolerance)
    {
        if (Vector2.DistanceSquared(P.Bottom, feet) > tolerance * tolerance)
            Move(feet);
    }

    /// <summary>
    /// Aims and fires the legal equipped SealWeapon at target via public player input hooks.
    /// Supports both SealWeapon55 (slot 0: Markerlight RMB + homing pulse LMB) and
    /// SealWeapon57 (slot 1: hypersonic rail LMB + 3-bank Siege Overdrive Lance RMB).
    /// </summary>
    private void LoadoutFireWeaponAt(NPC target, NPC boss, int preferredSlot, float floorY)
    {
        if (target == null || !target.active || target.life <= 0 || target.dontTakeDamage || target.immortal)
        {
            LoadoutLabRuntime.SetNeutral();
            return;
        }

        var fp = P.GetModPlayer<FusilladePlayer>();
        int desiredSlot = preferredSlot;

        // If focusing a non-boss add with SealWeapon55 while the boss is already Markerlight-locked and RMB is cooling,
        // swap cleanly to SealWeapon57 (straight-line hypersonic rail) so bolts never curve away toward the marked boss.
        if (preferredSlot == 0 && boss != null && target.whoAmI != boss.whoAmI)
        {
            var addFn = target.GetGlobalNPC<FusilladeNpc>();
            var bossFn = boss.GetGlobalNPC<FusilladeNpc>();
            bool addMarked = addFn.MarkerlightOwner == P.whoAmI && addFn.MarkerlightTimer > 15;
            bool bossMarked = bossFn.MarkerlightOwner == P.whoAmI && bossFn.MarkerlightTimer > 0;
            if (!addMarked && bossMarked && !fp.AltReady)
                desiredSlot = 1;
        }

        if (P.selectedItem != desiredSlot)
        {
            if (P.itemAnimation == 0 && P.itemTime == 0)
            {
                P.selectedItem = desiredSlot;
            }
            else
            {
                LoadoutLabRuntime.SetNeutral();
                return;
            }
        }

        float dist = Vector2.Distance(P.MountedCenter, target.Center);
        bool wantAlt = false;
        float projSpeedPerTick = 54f;

        if (P.selectedItem == 0) // SealWeapon55: Pulse Accelerator Carbine
        {
            var fn = target.GetGlobalNPC<FusilladeNpc>();
            bool needsMark = fn.MarkerlightOwner != P.whoAmI || fn.MarkerlightTimer <= 45;
            wantAlt = needsMark && fp.AltReady && dist <= 980f;
            projSpeedPerTick = 54f; // 18f * (1 + 2 extraUpdates)
        }
        else // SealWeapon57: Twin-Rail Siege Marksman
        {
            wantAlt = fp.AltReady && fp.RailBanks >= FusilladePlayer.MaxRailCapacitor && dist <= 1240f;
            projSpeedPerTick = 96f; // 24f * (1 + 3 extraUpdates)
        }

        // Instant hitscan RMB aims straight at center; projectile LMB uses bounded linear target lead.
        Vector2 aim = wantAlt
            ? target.Center
            : target.Center + target.velocity * MathHelper.Clamp(dist / projSpeedPerTick, 0f, 5f);

        // Keep aim above the flat arena floor so low-hovering shots never clip terrain tiles.
        if (aim.Y > floorY - 14f)
            aim.Y = floorY - 14f;

        // Safety fallback: never stall in TriggerRight if an alt cast fails to trigger within 45 ticks.
        if (wantAlt && LoadoutLabRuntime.FireMode == LoadoutFireMode.TriggerRight && LoadoutLabRuntime.RightWaitTicks > 45)
            wantAlt = false;

        if (wantAlt)
            LoadoutLabRuntime.SetTriggerRight(aim);
        else
            LoadoutLabRuntime.SetHoldLeft(aim);
    }

    private void LoadoutTrackStall(
        string bossKey, int channel, NPC boss,
        ref int lastProgressTick, ref int lastProgressHp, ref int lastStallLogTick)
    {
        if (boss == null || !boss.active) return;
        int minDelta = Math.Max(150, boss.lifeMax / 100);
        if (lastProgressHp - boss.life >= minDelta)
        {
            lastProgressHp = boss.life;
            lastProgressTick = Tick;
            return;
        }

        if (Tick - lastProgressTick >= LoadoutStallWindowTicks && Tick - lastStallLogTick >= 600)
        {
            lastStallLogTick = Tick;
            var f = LoadoutLabRuntime.Fight;
            Log($"loadout_{bossKey}_stall_tell", new
            {
                phase = f.CurrentPhase?.Name ?? "unknown",
                stalledSec = MathF.Round((Tick - lastProgressTick) / 60f, 1),
                bossHp = boss.life,
                bossHpMax = boss.lifeMax,
                dontTakeDamage = boss.dontTakeDamage,
                distance = MathF.Round(Vector2.Distance(P.Center, boss.Center), 1),
                ui = new { P.mouseInterface, Main.blockInput, Main.hasFocus, Main.ingameOptionsWindow, Main.drawingPlayerChat },
                input = new { P.noItems, P.CCed, P.itemAnimation, P.itemTime, P.controlUseItem, P.releaseUseItem, mode=LoadoutLabRuntime.FireMode.ToString() },
                selectedSlot = P.selectedItem,
                heldWeapon = P.HeldItem?.Name ?? "none",
                ammoLeft = LoadoutCountAmmo(AmmoID.Bullet),
                shotsTotal = f.WeaponShotsSpawned,
                bossHitsTotal = f.WeaponBossHits,
                bossDmgTotal = f.WeaponBossDamage,
                status = Conquest.Status(channel, P)
            });
        }
    }

    private object LoadoutBuildTimeoutDetail(string bossKey, int channel, NPC boss, string phaseLabel, int phaseTick)
    {
        var f = LoadoutLabRuntime.Fight;
        return new
        {
            bossKey,
            phase = phaseLabel,
            phaseTick,
            elapsedSec = MathF.Round((Tick - f.StartTick) / 60f, 1),
            bossHp = boss?.life ?? -1,
            bossHpMax = boss?.lifeMax ?? f.BossLifeMax,
            bossHpPct = boss != null && boss.lifeMax > 0 ? MathF.Round(100f * boss.life / boss.lifeMax, 1) : -1f,
            dontTakeDamage = boss?.dontTakeDamage ?? false,
            weaponShots = f.WeaponShotsSpawned,
            weaponBossHits = f.WeaponBossHits,
            weaponBossDamage = f.WeaponBossDamage,
            ammoSpent = Math.Max(0, f.AmmoStart - LoadoutCountAmmo(AmmoID.Bullet)),
            status = Conquest.Status(channel, P),
            phases = f.BuildPhaseReport()
        };
    }

    private static bool LoadoutEvaluateRealCombat(
        LoadoutFightMetrics f, int ammoSpent, float minRealDamageFraction, out string detail)
    {
        int requiredDmg = Math.Max(1000, (int)(f.BossLifeMax * minRealDamageFraction));
        bool shotsOk = f.WeaponShotsSpawned >= 10 && f.FirstShotTick >= 0 && f.LastShotTick >= f.FirstShotTick;
        bool hitsOk = f.WeaponBossHits >= 10 && f.WeaponBossDamage >= requiredDmg;
        bool useOk = f.LmbUseTicks > 0 && ammoSpent > 0;
        bool pass = shotsOk && hitsOk && useOk;

        int combatTicks = f.Phases
            .Where(p => p.Name.StartsWith("P", StringComparison.Ordinal))
            .Sum(p => p.DurationTicks);
        float combatDps = combatTicks > 0 ? f.WeaponBossDamage / (combatTicks / 60f) : 0f;

        detail = $"weapon={f.PrimaryWeaponName} shots={f.WeaponShotsSpawned} bossHits={f.WeaponBossHits} " +
            $"bossDmg={f.WeaponBossDamage}/{f.BossLifeMax} (req>={requiredDmg}) combatDps={combatDps:0.0} " +
            $"allyDmg={f.AllyBossDamage} addDmg={f.WeaponAddDamage} ammoSpent={ammoSpent} rmbTicks={f.RmbUseTicks}";
        return pass;
    }

    private void LoadoutLogFightSummary(
        string bossKey, bool timedOut, bool wonNow, bool hasRelic, int ammoSpent, int leftovers)
    {
        var f = LoadoutLabRuntime.Fight;
        int totalTicks = Math.Max(1, Tick - f.StartTick);
        int combatTicks = f.Phases
            .Where(p => p.Name.StartsWith("P", StringComparison.Ordinal))
            .Sum(p => p.DurationTicks);
        float combatDps = combatTicks > 0 ? f.WeaponBossDamage / (combatTicks / 60f) : 0f;

        Log($"loadout_{bossKey}_summary", new
        {
            bossKey,
            channel = f.Channel,
            primaryWeapon = new { index = f.PrimaryWeaponIndex, name = f.PrimaryWeaponName },
            secondaryWeapon = new { index = f.SecondaryWeaponIndex, name = f.SecondaryWeaponName },
            timedOut,
            wonNow,
            hasRelic,
            leftovers,
            totalSec = MathF.Round(totalTicks / 60f, 2),
            combatSec = MathF.Round(combatTicks / 60f, 2),
            effectiveBossDps = MathF.Round(combatDps, 1),
            committedShots = new
            {
                total = f.WeaponShotsSpawned,
                firstTick = f.FirstShotTick,
                lastTick = f.LastShotTick,
                lmbUseTicks = f.LmbUseTicks,
                rmbUseTicks = f.RmbUseTicks,
                ammoSpent,
                byProjectile = f.ShotTypeCounts,
                bySource = f.ShotSourceCounts,
                timedSamples = f.TimedShotSamples
            },
            realDamage = new
            {
                bossLifeMax = f.BossLifeMax,
                bossHits = f.WeaponBossHits,
                bossCrits = f.WeaponBossCrits,
                bossDamage = f.WeaponBossDamage,
                maxSingleHit = f.MaxSingleBossHit,
                firstHitTick = f.FirstBossHitTick,
                lastHitTick = f.LastBossHitTick,
                bySource = f.BossHitSourceDamage,
                addHits = f.WeaponAddHits,
                addDamage = f.WeaponAddDamage,
                addsHit = f.AddHitCounts,
                allyBossHits = f.AllyBossHits,
                allyBossDamage = f.AllyBossDamage
            },
            phases = f.BuildPhaseReport()
        });
    }

    private void LoadoutClearPlayerProjectiles()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (proj.active && proj.owner == P.whoAmI && proj.friendly && !proj.hostile)
                proj.Kill();
        }
    }
}
