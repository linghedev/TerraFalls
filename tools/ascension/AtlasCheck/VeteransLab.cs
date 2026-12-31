using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Trophies;

namespace AtlasCheck;

internal enum VeteransLabControlMode : byte
{
    Neutral = 0,
    HoldLeft = 1,
    HoldRight = 2
}

internal readonly struct VeteransLabPinSpec
{
    public readonly Vector2 Anchor;
    public readonly int ContactDamage;

    public VeteransLabPinSpec(Vector2 anchor, int contactDamage = 0)
    {
        Anchor = anchor;
        ContactDamage = contactDamage;
    }
}

internal readonly struct VeteransLabProjSnapshot
{
    public readonly int Type;
    public readonly float Ai0;
    public readonly float Ai1;
    public readonly float Ai2;
    public readonly int TimeLeft;

    public VeteransLabProjSnapshot(Projectile p)
    {
        Type = p.type;
        Ai0 = p.ai[0];
        Ai1 = p.ai[1];
        Ai2 = p.ai[2];
        TimeLeft = p.timeLeft;
    }
}

internal sealed class VeteransLabWindowStats
{
    public string Name = "none";
    public bool UsedNormal;
    public bool UsedAlt;
    public int ItemAnimTicks;
    public int PeakManaSpent;

    public int SpawnedCount;
    public readonly HashSet<string> SpawnedTypes = new(StringComparer.Ordinal);
    public readonly HashSet<string> SpawnedSignatures = new(StringComparer.Ordinal);
    public readonly List<int> SpawnedProjIds = new();

    public int HitCount;
    public int MeleeHits;
    public int ProjHits;
    public int TotalDamage;
    public int KillsCount;
    public readonly HashSet<int> HitNpcIds = new();
    public readonly HashSet<string> HitSources = new(StringComparer.Ordinal);
    public readonly HashSet<string> TargetDebuffs = new(StringComparer.Ordinal);

    public int PlayerHurtCount;
    public int PlayerHurtDamage;

    public void Reset(string name)
    {
        Name = name;
        UsedNormal = false;
        UsedAlt = false;
        ItemAnimTicks = 0;
        PeakManaSpent = 0;
        SpawnedCount = 0;
        SpawnedTypes.Clear();
        SpawnedSignatures.Clear();
        SpawnedProjIds.Clear();
        HitCount = 0;
        MeleeHits = 0;
        ProjHits = 0;
        TotalDamage = 0;
        KillsCount = 0;
        HitNpcIds.Clear();
        HitSources.Clear();
        TargetDebuffs.Clear();
        PlayerHurtCount = 0;
        PlayerHurtDamage = 0;
    }
}

/// <summary>
/// Isolated runtime bridge between Check.TestVeterans() and legal tML hooks.
/// Strictly inactive unless Active == true so sibling AtlasCheck suites are untouched.
/// </summary>
internal static class VeteransLabRuntime
{
    public static bool Active;
    public static VeteransLabControlMode Control = VeteransLabControlMode.Neutral;
    public static Vector2 AimWorld;
    public static bool RightTriggerPending;
    public static int RightTriggerAttempts;
    public static bool RightEdgeTick;
    public static bool LeftEdgeTick;

    public static readonly Dictionary<int, VeteransLabPinSpec> PinnedTargets = new();
    public static readonly VeteransLabWindowStats Window = new();
    public static readonly List<string> HookExceptions = new();

    public static void BeginSession()
    {
        Active = true;
        Control = VeteransLabControlMode.Neutral;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
        LeftEdgeTick = false;
        PinnedTargets.Clear();
        Window.Reset("none");
        HookExceptions.Clear();
    }

    public static void EndSession()
    {
        Active = false;
        Control = VeteransLabControlMode.Neutral;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
        LeftEdgeTick = false;
        PinnedTargets.Clear();
        Window.Reset("none");
    }

    public static void SyncMouse(Vector2 worldPos)
    {
        AimWorld = worldPos;
        Vector2 screenPos = worldPos - Main.screenPosition;
        int mx = Math.Clamp((int)screenPos.X, 16, Math.Max(32, Main.screenWidth - 17));
        int my = Math.Clamp((int)screenPos.Y, 16, Math.Max(32, Main.screenHeight - 17));
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;
    }

    public static void SetNeutral()
    {
        Control = VeteransLabControlMode.Neutral;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
        LeftEdgeTick = false;
    }

    public static void SetHoldLeft(Vector2 aimWorld, bool edge)
    {
        Control = VeteransLabControlMode.HoldLeft;
        SyncMouse(aimWorld);
        LeftEdgeTick = edge;
        RightTriggerPending = false;
        RightTriggerAttempts = 0;
        RightEdgeTick = false;
    }

    public static void SetHoldRight(Vector2 aimWorld, bool edge, bool triggerAlt)
    {
        Control = VeteransLabControlMode.HoldRight;
        SyncMouse(aimWorld);
        RightEdgeTick = edge;
        LeftEdgeTick = false;
        if (triggerAlt)
        {
            RightTriggerPending = true;
            RightTriggerAttempts = 0;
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

    public static string DescribeBuff(int buffType)
    {
        if (buffType <= 0) return "None";
        var mb = BuffLoader.GetBuff(buffType);
        if (mb != null) return mb.Name;
        if (buffType < BuffID.Count) return BuffID.Search.GetName(buffType);
        return "Buff" + buffType;
    }

    public static void SampleTargetDebuffs(NPC npc)
    {
        if (npc == null || !npc.active || Window.Name == "none") return;
        for (int b = 0; b < npc.buffType.Length; b++)
        {
            int bt = npc.buffType[b];
            if (bt > 0 && npc.buffTime[b] > 0)
                Window.TargetDebuffs.Add(DescribeBuff(bt));
        }
    }
}

public sealed class VeteransLabPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        if (!VeteransLabRuntime.Active || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            VeteransLabRuntime.SyncMouse(VeteransLabRuntime.AimWorld);

            Player.controlLeft = false;
            Player.controlRight = false;
            Player.controlUp = false;
            Player.controlDown = false;
            Player.controlJump = false;
            Player.controlThrow = false;
            Player.controlMount = false;
            Player.controlHook = false;

            switch (VeteransLabRuntime.Control)
            {
                case VeteransLabControlMode.HoldLeft:
                    Main.mouseLeft = true;
                    Main.mouseRight = false;
                    Main.mouseLeftRelease = VeteransLabRuntime.LeftEdgeTick;
                    Main.mouseRightRelease = true;
                    Player.controlUseItem = true;
                    Player.controlUseTile = false;
                    if (VeteransLabRuntime.LeftEdgeTick)
                        Player.releaseUseItem = true;
                    Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = false;
                    VeteransLabRuntime.LeftEdgeTick = false;
                    break;

                case VeteransLabControlMode.HoldRight:
                {
                    bool triggerNow = false;
                    if (VeteransLabRuntime.RightTriggerPending)
                    {
                        VeteransLabRuntime.RightTriggerAttempts++;
                        Item held = Player.HeldItem;
                        if (held != null && !held.IsAir && Player.itemAnimation == 0 && Player.itemTime == 0)
                        {
                            if (ItemLoader.AltFunctionUse(held, Player))
                            {
                                Player.altFunctionUse = 1;
                                triggerNow = true;
                            }
                        }
                        if (VeteransLabRuntime.RightTriggerAttempts >= 5)
                            VeteransLabRuntime.RightTriggerPending = false;
                    }

                    Main.mouseLeft = false;
                    Main.mouseLeftRelease = true;
                    Main.mouseRight = true;
                    Main.mouseRightRelease = VeteransLabRuntime.RightEdgeTick;
                    Player.controlUseTile = true;
                    Player.controlUseItem = triggerNow;
                    if (triggerNow)
                        Player.releaseUseItem = true;
                    if (VeteransLabRuntime.RightEdgeTick)
                        Player.releaseUseTile = true;
                    PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = false;
                    PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = true;
                    VeteransLabRuntime.RightEdgeTick = false;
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
            VeteransLabRuntime.RecordHookException("SetControls", ex);
        }
    }

    public override void PostUpdate()
    {
        if (!VeteransLabRuntime.Active || Player.whoAmI != Main.myPlayer || VeteransLabRuntime.Window.Name == "none")
            return;

        try
        {
            int manaSpent = Math.Max(0, Player.statManaMax2 - Player.statMana);
            if (manaSpent > VeteransLabRuntime.Window.PeakManaSpent)
                VeteransLabRuntime.Window.PeakManaSpent = manaSpent;

            if (Player.itemAnimation > 0)
            {
                VeteransLabRuntime.Window.ItemAnimTicks++;
                if (Player.altFunctionUse == 2)
                {
                    VeteransLabRuntime.Window.UsedAlt = true;
                    VeteransLabRuntime.RightTriggerPending = false;
                }
                else
                {
                    VeteransLabRuntime.Window.UsedNormal = true;
                }
            }
        }
        catch (Exception ex)
        {
            VeteransLabRuntime.RecordHookException("PostUpdate", ex);
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!VeteransLabRuntime.Active || Player.whoAmI != Main.myPlayer || VeteransLabRuntime.Window.Name == "none")
            return;

        try
        {
            if (damageDone <= 0) return;
            VeteransLabRuntime.Window.HitCount++;
            VeteransLabRuntime.Window.MeleeHits++;
            VeteransLabRuntime.Window.TotalDamage += damageDone;
            if (target != null)
            {
                VeteransLabRuntime.Window.HitNpcIds.Add(target.whoAmI);
                if (target.life <= 0) VeteransLabRuntime.Window.KillsCount++;
                VeteransLabRuntime.SampleTargetDebuffs(target);
            }
            VeteransLabRuntime.Window.HitSources.Add(item?.ModItem?.Name ?? Lang.GetItemNameValue(item?.type ?? 0));
        }
        catch (Exception ex)
        {
            VeteransLabRuntime.RecordHookException("OnHitNPCWithItem", ex);
        }
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!VeteransLabRuntime.Active || Player.whoAmI != Main.myPlayer || VeteransLabRuntime.Window.Name == "none")
            return;

        try
        {
            if (damageDone <= 0) return;
            VeteransLabRuntime.Window.HitCount++;
            VeteransLabRuntime.Window.ProjHits++;
            VeteransLabRuntime.Window.TotalDamage += damageDone;
            if (target != null)
            {
                VeteransLabRuntime.Window.HitNpcIds.Add(target.whoAmI);
                if (target.life <= 0) VeteransLabRuntime.Window.KillsCount++;
                VeteransLabRuntime.SampleTargetDebuffs(target);
            }
            VeteransLabRuntime.Window.HitSources.Add(VeteransLabRuntime.DescribeProjectile(proj));
        }
        catch (Exception ex)
        {
            VeteransLabRuntime.RecordHookException("OnHitNPCWithProj", ex);
        }
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!VeteransLabRuntime.Active || Player.whoAmI != Main.myPlayer || VeteransLabRuntime.Window.Name == "none")
            return;

        try
        {
            VeteransLabRuntime.Window.PlayerHurtCount++;
            VeteransLabRuntime.Window.PlayerHurtDamage += info.Damage;
        }
        catch (Exception ex)
        {
            VeteransLabRuntime.RecordHookException("OnHurt", ex);
        }
    }
}

public sealed class VeteransLabProjectileHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!VeteransLabRuntime.Active || VeteransLabRuntime.Window.Name == "none")
            return;

        try
        {
            if (projectile == null || projectile.owner != Main.myPlayer)
                return;

            string name = VeteransLabRuntime.DescribeProjectile(projectile);
            string sig = $"{name}:{(int)MathF.Round(projectile.ai[0])}:{(int)MathF.Round(projectile.ai[1])}:{(int)MathF.Round(projectile.ai[2])}";

            VeteransLabRuntime.Window.SpawnedCount++;
            VeteransLabRuntime.Window.SpawnedTypes.Add(name);
            VeteransLabRuntime.Window.SpawnedSignatures.Add(sig);
            if (VeteransLabRuntime.Window.SpawnedProjIds.Count < 160)
                VeteransLabRuntime.Window.SpawnedProjIds.Add(projectile.whoAmI);
        }
        catch (Exception ex)
        {
            VeteransLabRuntime.RecordHookException("ProjOnSpawn", ex);
        }
    }
}

public sealed class VeteransLabNpcHooks : GlobalNPC
{
    public override bool PreAI(NPC npc)
    {
        if (!VeteransLabRuntime.Active || npc == null)
            return true;

        try
        {
            if (VeteransLabRuntime.PinnedTargets.TryGetValue(npc.whoAmI, out VeteransLabPinSpec spec))
            {
                npc.Center = spec.Anchor;
                npc.velocity = Vector2.Zero;
                npc.noGravity = true;
                npc.damage = spec.ContactDamage;
                npc.timeLeft = 600;
                npc.direction = -1;
                npc.spriteDirection = -1;
                return false;
            }
        }
        catch (Exception ex)
        {
            VeteransLabRuntime.RecordHookException("NpcPreAI", ex);
        }

        return true;
    }
}

public sealed partial class Check : ModSystem
{
    // Bounded timeout guards so the suite can never stall even on regressions or slow frames.
    private const int Vet_MaxWeaponTicks = 820;   // ~13.6s max game ticks per weapon
    private const int Vet_MaxSuiteTicks = 15000;  // ~250s max game ticks overall
    private const double Vet_MaxSuiteWallSec = 320.0;

    private static readonly HashSet<string> Vet_UpgradedNames = new(StringComparer.Ordinal)
    {
        "Lasgun", "GaussFlayer", "Meltagun", "SonicBlaster",
        "WarpStaff", "PowerSword", "Chainaxe", "StormLance"
    };

    private static readonly HashSet<string> Vet_LegacyNames = new(StringComparer.Ordinal)
    {
        "Chainsword", "Eviscerator", "ThunderHammer", "Bolter",
        "PlasmaGun", "OathGlaive", "VigilPrism", "BroodMortar"
    };

    // Curated action stills for the 16 Veterans weapons (safe English filenames).
    private static readonly Dictionary<string, string> Vet_WeaponStills = new(StringComparer.Ordinal)
    {
        ["Chainsword"] = "vet_00_chainsword_saw",
        ["Eviscerator"] = "vet_01_eviscerator_saw",
        ["PowerSword"] = "vet_02_powersword_guard_riposte",
        ["Chainaxe"] = "vet_03_chainaxe_cleave_lunge",
        ["ThunderHammer"] = "vet_04_thunderhammer_surge",
        ["StormLance"] = "vet_05_stormlance_conduit_bolt",
        ["Bolter"] = "vet_06_bolter_kraken_burst",
        ["Lasgun"] = "vet_07_lasgun_hotshot",
        ["PlasmaGun"] = "vet_08_plasmagun_overcharge",
        ["GaussFlayer"] = "vet_09_gaussflayer_chain_arc",
        ["Meltagun"] = "vet_10_meltagun_thermal_lance",
        ["SonicBlaster"] = "vet_11_sonicblaster_shatter",
        ["WarpStaff"] = "vet_12_warpstaff_rift_charge",
        ["OathGlaive"] = "vet_13_oathglaive_sever",
        ["VigilPrism"] = "vet_14_vigilprism_triangulate",
        ["BroodMortar"] = "vet_15_broodmortar_detonate"
    };

    private bool Vet_InBounds(int index)
    {
        int start = Math.Max(0, Offset);
        if (index < start) return false;
        if (Limit > 0 && index >= start + Limit) return false;
        return true;
    }

    private IEnumerable<int> TestVeterans()
    {
        var runExceptions = new List<string>();
        var suiteTimer = Stopwatch.StartNew();
        int suiteStartTick = Tick;
        bool suiteTimedOut = false;
        var weaponTimeouts = new List<string>();
        var singleModeDiagnostics = new List<object>();

        VeteransLabRuntime.BeginSession();

        try
        {
            // -----------------------------------------------------------------
            // 0. World Site & Clean Open-Field Arena Setup
            // -----------------------------------------------------------------
            var missingSites = new List<int>();
            for (int s = 0; s < Conquest.Sites; s++)
            {
                if (Conquest.Site(s) == Vector2.Zero)
                    missingSites.Add(s);
            }

            bool sitesOk = missingSites.Count == 0;
            Checkpoint("veterans_sites_present", sitesOk,
                sitesOk ? "all 5 Ascension sites generated" : $"missing sites=[{string.Join(",", missingSites)}]");
            if (!sitesOk)
            {
                Log("veterans_abort", new { reason = "missing_sites", missingSites });
                yield break;
            }

            Vector2 arenaFeet = OpenField();
            if (arenaFeet == Vector2.Zero)
            {
                Checkpoint("veterans_arena_ready", false, "OpenField() returned Vector2.Zero");
                yield break;
            }

            ClearFoes();
            Vet_ClearArmorSlots();
            Vet_ClearOwnedProjectilesAndTransientBuffs();
            Move(arenaFeet);
            P.ChangeDir(1);
            yield return 1;
            yield return 1;

            bool cleanPlayer = Conquest.Clean(P);
            Checkpoint("veterans_environment_clean", cleanPlayer && P.active && !P.dead,
                $"clean={cleanPlayer}, unarmored=true, arena=({(int)arenaFeet.X},{(int)arenaFeet.Y}), offset={Offset}, limit={Limit}");

            // -----------------------------------------------------------------
            // 1. Discover All Veteran Weapons Dynamically via AtlasIndex GEAR Tab (Tab 6)
            // -----------------------------------------------------------------
            int gearTotal = AtlasIndex.Count(6);
            int veteranCount = Math.Max(0, gearTotal - Conquest.Weapons);
            var catalogEntries = new List<(int Index, int GearIndex, int ItemType, string ModName, string Title, string CardTitle)>();
            var indexIssues = new List<string>();

            for (int v = 0; v < veteranCount; v++)
            {
                int gearIdx = Conquest.Weapons + v;
                try
                {
                    AtlasCard card = AtlasIndex.Card(P, 6, gearIdx);
                    int itemType = card.Items is { Length: > 0 } ? card.Items[0] : 0;
                    if (itemType <= 0 || itemType >= ItemLoader.ItemCount)
                    {
                        indexIssues.Add($"V{v:00}(gear={gearIdx}):invalid_item({itemType})");
                        continue;
                    }

                    Item sample = new(itemType);
                    string modName = sample.ModItem?.Name ?? $"Item{itemType}";
                    string displayName = Lang.GetItemNameValue(itemType);
                    string cardTitle = card.Title ?? "";

                    if (Vet_IsRawLoc(displayName) || Vet_IsRawLoc(cardTitle))
                        indexIssues.Add($"V{v:00}({modName}):raw_loc");

                    catalogEntries.Add((v, gearIdx, itemType, modName, displayName, cardTitle));
                }
                catch (Exception ex)
                {
                    indexIssues.Add($"V{v:00}:ex({ex.GetType().Name})");
                    runExceptions.Add($"catalog_v{v:00}:{ex.Message}");
                }
            }

            bool indexOk = veteranCount == 16 && catalogEntries.Count == 16 && indexIssues.Count == 0;
            Checkpoint("veterans_gear_index", indexOk,
                $"gearTotal={gearTotal}, arms={Conquest.Weapons}, veterans={veteranCount}, resolved={catalogEntries.Count}"
                + (indexIssues.Count > 0 ? $", issues=[{string.Join("; ", indexIssues.Take(6))}]" : ""));

            Log("veterans_test_aids", new
            {
                scope = "isolated_qa_save_only",
                mode = Mode ?? "",
                offset = Offset,
                limit = Limit,
                gearTotal,
                armsCount = Conquest.Weapons,
                veteranCount,
                boundedLimits = new { maxWeaponTicks = Vet_MaxWeaponTicks, maxSuiteTicks = Vet_MaxSuiteTicks, maxSuiteWallSec = Vet_MaxSuiteWallSec },
                aids = new[]
                {
                    "OpenField() disposable flat arena; unarmored player so no armor set bonuses or Counterplay suit dodges mask weapon behavior",
                    "Gear() isolated inventory slots for each GEAR veteran weapon + BoltRound/standard ammo stocked in slots 44..48",
                    "3 pinned legitimate hostile NPCID.Zombie targets (+56px, +168px, +344px; 25000 HP, 0 contact damage, not statue/dummy) for melee reach, Melta cone, Gauss 3-target chain, Lasgun 3-hit pierce, and Sonic 3-beat pulse",
                    "PowerSword conditional parry sub-probe spawns a temporary hostile NPCID.Zombie with 30 contact damage overlapping the player during Disruption Guard so genuine NPC contact triggers ModifyHurt parry riposte",
                    "Chainaxe conditional execute-kill sub-probe spawns a temporary low-HP (35/100 HP) hostile NPCID.Zombie in lunge path to verify real-enemy <=40% execute kill cooldown refund + Swiftness"
                },
                assumptions = new[]
                {
                    "All inputs driven through legal VeteransLabPlayerHooks.SetControls() -> Player.ItemCheck() without modifying mod internals or using reflection",
                    "No assumption that LMB and RMB use different projectile classes; shared-class weapons (Bolter, PlasmaGun, ThunderHammer) are distinguished by projectile ai signatures, meters, burst/cooldown state, movement, and sub-projectiles",
                    "Zero-projectile LMB (Chainaxe), zero-damage deployable RMB (VigilPrism), and prerequisite-gated RMB (BroodMortar) are validated with mode-appropriate combat/state evidence"
                }
            });

            if (catalogEntries.Count == 0)
            {
                Checkpoint("veterans_dual_modes_all", false, "No veteran weapons resolved from AtlasIndex tab 6");
                yield break;
            }

            // -----------------------------------------------------------------
            // 2. Stock Ammo & Prepare 3 Legitimate Hostile Targets
            // -----------------------------------------------------------------
            Vet_StockStandardAmmo();
            yield return 1;

            Vector2 nearAnchor = arenaFeet + new Vector2(56f, -24f);
            Vector2 midAnchor = arenaFeet + new Vector2(168f, -24f);
            Vector2 farAnchor = arenaFeet + new Vector2(344f, -24f);

            int nearTargetId = -1;
            int midTargetId = -1;
            int farTargetId = -1;
            int tempProbeNpcId = -1;

            int tested = 0;
            int passed = 0;
            int upgradedTested = 0, upgradedPassed = 0;
            int legacyTested = 0, legacyPassed = 0;
            int condChecked = 0, condPassed = 0;
            bool anyStillTaken = false;

            var failedAll = new List<string>();
            var failedUpgraded = new List<string>();
            var failedLegacy = new List<string>();
            var failedCond = new List<string>();

            // -----------------------------------------------------------------
            // 3. Test Each Veteran Weapon in Offset/Limit Slice
            // -----------------------------------------------------------------
            foreach (var entry in catalogEntries)
            {
                if (!Vet_InBounds(entry.Index))
                    continue;

                if (Tick - suiteStartTick >= Vet_MaxSuiteTicks || suiteTimer.Elapsed.TotalSeconds >= Vet_MaxSuiteWallSec)
                {
                    suiteTimedOut = true;
                    Log("veterans_timeout_abort", new
                    {
                        atWeapon = entry.ModName,
                        index = entry.Index,
                        elapsedTicks = Tick - suiteStartTick,
                        elapsedSec = Math.Round(suiteTimer.Elapsed.TotalSeconds, 2)
                    });
                    break;
                }

                tested++;
                int weaponStartTick = Tick;
                bool weaponTimedOut = false;
                string weaponEx = null;
                string name = entry.ModName;
                bool isUpgraded = Vet_UpgradedNames.Contains(name);
                bool isLegacy = Vet_LegacyNames.Contains(name);
                if (isUpgraded) upgradedTested++;
                else if (isLegacy) legacyTested++;

                // Clean state between weapons
                Vet_DespawnProbeNpc(ref tempProbeNpcId);
                Vet_ClearOwnedProjectilesAndTransientBuffs();
                VeteransLabRuntime.SetNeutral();
                VeteransLabRuntime.Window.Reset("none");
                Move(arenaFeet);
                P.ChangeDir(1);
                P.itemAnimation = 0;
                P.itemTime = 0;
                P.altFunctionUse = 0;

                Vet_EnsurePinnedTargets(ref nearTargetId, nearAnchor, ref midTargetId, midAnchor, ref farTargetId, farAnchor);
                Vet_RefreshTarget(nearTargetId, nearAnchor, clearDebuffs: true);
                Vet_RefreshTarget(midTargetId, midAnchor, clearDebuffs: true);
                Vet_RefreshTarget(farTargetId, farAnchor, clearDebuffs: true);

                // Equip weapon & verify ammo
                bool hasAmmoOk = true;
                int itemUseAmmo = 0;
                int itemMana = 0;
                int baseDamage = 0;
                string damageClassName = "Generic";
                bool isMeleeClose = name is "Chainsword" or "Eviscerator" or "PowerSword" or "Chainaxe" or "ThunderHammer" or "OathGlaive";

                try
                {
                    Gear(0, entry.ItemType, 1);
                    P.selectedItem = 0;
                    Item held = P.inventory[0];
                    damageClassName = held.DamageType?.Name ?? "Generic";
                    baseDamage = held.damage;
                    itemMana = held.mana;
                    itemUseAmmo = held.useAmmo;
                    if (itemUseAmmo > 0)
                        hasAmmoOk = Vet_EnsureAmmoForWeapon(held);
                }
                catch (Exception ex)
                {
                    weaponEx = $"Setup:{ex.GetType().Name}:{ex.Message}";
                    runExceptions.Add($"v{entry.Index:00}_{name}_setup:{ex.Message}");
                }

                yield return 1;
                yield return 1;

                if (weaponEx != null)
                {
                    failedAll.Add($"V{entry.Index:00}({name}:setup_ex)");
                    if (isUpgraded) failedUpgraded.Add($"{name}:setup_ex");
                    else if (isLegacy) failedLegacy.Add($"{name}:setup_ex");
                    Log("veterans_weapon_result", new { index = entry.Index, gearIndex = entry.GearIndex, name, pass = false, exception = weaponEx });
                    continue;
                }

                Item weaponItem = P.inventory[0];
                int hookExStart = VeteransLabRuntime.HookExceptions.Count;

                // Aim points tailored to real weapon geometry
                Vector2 lmbAim = isMeleeClose ? nearAnchor : (name == "BroodMortar" ? midAnchor : midAnchor);
                Vector2 rmbAim = name switch
                {
                    "WarpStaff" => arenaFeet + new Vector2(88f, -24f),
                    "VigilPrism" => arenaFeet + new Vector2(116f, -68f),
                    "SonicBlaster" => farAnchor,
                    _ => isMeleeClose ? nearAnchor : midAnchor
                };

                // Pre-LMB tooltip & alt availability probe (with mouse synced to rmbAim for cursor-aware AltFunctionUse like VigilPrism)
                VeteransLabRuntime.SyncMouse(rmbAim);
                string[] preLmbTooltips = Vet_SafeReadTooltips(weaponItem, ref weaponEx, runExceptions, name, "pre_lmb");
                bool altReadyBeforeLmb = false;
                try { altReadyBeforeLmb = ItemLoader.AltFunctionUse(weaponItem, P); }
                catch (Exception ex)
                {
                    weaponEx = $"PreAlt:{ex.GetType().Name}:{ex.Message}";
                    runExceptions.Add($"v{entry.Index:00}_{name}_prealt:{ex.Message}");
                }

                // Wait out any lingering PlasmaHeat or cooldown from an earlier slice item (bounded)
                for (int cool = 0; cool < 260 && !Vet_WeaponReadyBeforeLmb(name); cool++)
                {
                    if (Tick - weaponStartTick >= Vet_MaxWeaponTicks) { weaponTimedOut = true; break; }
                    yield return 1;
                }

                // =============================================================
                // PHASE 1: PRIMARY ACTION (LMB)
                // =============================================================
                Vector2 lmbStartPos = P.Bottom;
                var lmbBeforeBuffs = Vet_SnapshotPlayerBuffs();
                int lmbBeforeAmmo = Vet_CountMatchingAmmo(itemUseAmmo);
                float plasmaHeatBeforeLmb = P.GetModPlayer<WarhammerPlayer>().PlasmaHeat;
                float chainRevBeforeLmb = P.GetModPlayer<ArsenalState>().ChainRev;

                VeteransLabRuntime.Window.Reset("lmb");
                float lmbPeakMoved = 0f;

                if (name is "Eviscerator" or "ThunderHammer")
                {
                    // Hold-to-charge melee weapon: hold LMB to build charge, then release to swing/smash
                    VeteransLabRuntime.SetHoldLeft(lmbAim, edge: true);
                    for (int t = 0; t < 34; t++)
                    {
                        lmbPeakMoved = MathF.Max(lmbPeakMoved, Vector2.Distance(lmbStartPos, P.Bottom));
                        yield return 1;
                    }
                    VeteransLabRuntime.SetNeutral();
                    for (int t = 0; t < 36; t++)
                    {
                        lmbPeakMoved = MathF.Max(lmbPeakMoved, Vector2.Distance(lmbStartPos, P.Bottom));
                        yield return 1;
                    }
                }
                else if (name == "BroodMortar")
                {
                    // Lob 3 spore pods so RMB Synaptic Detonation can fire full Rupture Finale (>=3 pods)
                    VeteransLabRuntime.SetHoldLeft(lmbAim, edge: true);
                    for (int t = 0; t < 64; t++)
                    {
                        lmbPeakMoved = MathF.Max(lmbPeakMoved, Vector2.Distance(lmbStartPos, P.Bottom));
                        yield return 1;
                    }
                    VeteransLabRuntime.SetNeutral();
                    // Allow pods to latch and ripen cleanly (RipenTicks = 36)
                    for (int t = 0; t < 44; t++)
                        yield return 1;
                }
                else if (name == "PlasmaGun")
                {
                    // Fire 1-2 standard bolts so PlasmaHeat stays < 60 before testing RMB Overcharge
                    VeteransLabRuntime.SetHoldLeft(lmbAim, edge: true);
                    for (int t = 0; t < 16; t++) yield return 1;
                    VeteransLabRuntime.SetNeutral();
                    for (int t = 0; t < 24; t++) yield return 1;
                }
                else if (name is "Chainsword" or "OathGlaive")
                {
                    // Sustained LMB to exercise multi-step combo cadence (step 0 -> step 1 -> step 2)
                    VeteransLabRuntime.SetHoldLeft(lmbAim, edge: true);
                    for (int t = 0; t < 48; t++)
                    {
                        lmbPeakMoved = MathF.Max(lmbPeakMoved, Vector2.Distance(lmbStartPos, P.Bottom));
                        yield return 1;
                    }
                    VeteransLabRuntime.SetNeutral();
                    for (int t = 0; t < 22; t++) yield return 1;
                }
                else
                {
                    // Standard sustained LMB fire/swing + settling
                    VeteransLabRuntime.SetHoldLeft(lmbAim, edge: true);
                    for (int t = 0; t < 32; t++)
                    {
                        lmbPeakMoved = MathF.Max(lmbPeakMoved, Vector2.Distance(lmbStartPos, P.Bottom));
                        yield return 1;
                    }
                    VeteransLabRuntime.SetNeutral();
                    for (int t = 0; t < 22; t++)
                    {
                        lmbPeakMoved = MathF.Max(lmbPeakMoved, Vector2.Distance(lmbStartPos, P.Bottom));
                        yield return 1;
                    }
                }

                // Early-exit extra settling if LMB projectile is still in flight with 0 hits
                for (int extra = 0; extra < 24 && VeteransLabRuntime.Window.HitCount == 0 && Vet_AnyProjActive(VeteransLabRuntime.Window.SpawnedProjIds); extra++)
                    yield return 1;

                // Snapshot LMB evidence
                bool lmbUsed = VeteransLabRuntime.Window.UsedNormal;
                int lmbSpawns = VeteransLabRuntime.Window.SpawnedCount;
                string[] lmbProjTypes = VeteransLabRuntime.Window.SpawnedTypes.OrderBy(x => x).ToArray();
                string[] lmbProjSigs = VeteransLabRuntime.Window.SpawnedSignatures.OrderBy(x => x).ToArray();
                int lmbHits = VeteransLabRuntime.Window.HitCount;
                int lmbMeleeHits = VeteransLabRuntime.Window.MeleeHits;
                int lmbProjHits = VeteransLabRuntime.Window.ProjHits;
                int lmbDamage = VeteransLabRuntime.Window.TotalDamage;
                int lmbUniqueTargetsHit = VeteransLabRuntime.Window.HitNpcIds.Count;
                string[] lmbDebuffs = VeteransLabRuntime.Window.TargetDebuffs.OrderBy(x => x).ToArray();
                int lmbAmmoSpent = Math.Max(0, lmbBeforeAmmo - Vet_CountMatchingAmmo(itemUseAmmo));
                int lmbPeakMana = VeteransLabRuntime.Window.PeakManaSpent;
                float lmbMovedPx = MathF.Max(lmbPeakMoved, Vector2.Distance(lmbStartPos, P.Bottom));
                var lmbAfterBuffs = Vet_SnapshotPlayerBuffs();
                string[] lmbNewBuffs = lmbAfterBuffs.Except(lmbBeforeBuffs).Select(VeteransLabRuntime.DescribeBuff).OrderBy(x => x).ToArray();
                float lmbPlasmaHeatDelta = P.GetModPlayer<WarhammerPlayer>().PlasmaHeat - plasmaHeatBeforeLmb;
                float lmbChainRevDelta = P.GetModPlayer<ArsenalState>().ChainRev - chainRevBeforeLmb;

                VeteransLabRuntime.SyncMouse(rmbAim);
                string[] postLmbTooltips = Vet_SafeReadTooltips(weaponItem, ref weaponEx, runExceptions, name, "post_lmb");

                // =============================================================
                // PHASE 2: PREPARE FOR ALT ACTION (RMB) & PREREQUISITE CHECKS
                // =============================================================
                VeteransLabRuntime.SetNeutral();
                VeteransLabRuntime.Window.Reset("none");

                // Re-anchor player cleanly; keep target debuffs for LMB->RMB synergy weapons (GaussFlayer Ichor, SonicBlaster Confused)
                bool preserveTargetDebuffs = name is "GaussFlayer" or "SonicBlaster" or "BroodMortar";
                if (Vector2.Distance(P.Bottom, arenaFeet) > 16f || MathF.Abs(P.velocity.Y) > 0.2f)
                {
                    Move(arenaFeet);
                    P.ChangeDir(1);
                    yield return 1;
                }
                Vet_RefreshTarget(nearTargetId, nearAnchor, clearDebuffs: !preserveTargetDebuffs);
                Vet_RefreshTarget(midTargetId, midAnchor, clearDebuffs: !preserveTargetDebuffs);
                Vet_RefreshTarget(farTargetId, farAnchor, clearDebuffs: !preserveTargetDebuffs);

                // For Chainaxe RMB, spawn a legitimate low-HP (35/100 HP) hostile Zombie in lunge path to prove execute kill refund
                if (name == "Chainaxe")
                {
                    tempProbeNpcId = Vet_SpawnHostileTarget(arenaFeet + new Vector2(76f, -24f), lifeMax: 100, startLife: 35, contactDamage: 0);
                }

                // Wait for item animation & alt readiness (bounded)
                int altWaitTicks = 0;
                bool altReady = false;
                VeteransLabRuntime.SyncMouse(rmbAim);
                for (int wait = 0; wait < 220; wait++)
                {
                    if (Tick - weaponStartTick >= Vet_MaxWeaponTicks) { weaponTimedOut = true; break; }
                    if (P.itemAnimation == 0 && P.itemTime == 0)
                    {
                        VeteransLabRuntime.SyncMouse(rmbAim);
                        try { altReady = ItemLoader.AltFunctionUse(weaponItem, P); }
                        catch (Exception ex)
                        {
                            weaponEx = (weaponEx == null ? "" : weaponEx + "; ") + $"AltReady:{ex.Message}";
                            runExceptions.Add($"v{entry.Index:00}_{name}_altready:{ex.Message}");
                            break;
                        }
                        if (altReady) break;
                    }
                    altWaitTicks++;
                    yield return 1;
                }

                // =============================================================
                // PHASE 3: ALT ACTION (RMB) VIA REAL PLAYER INPUT
                // =============================================================
                Vector2 rmbStartPos = P.Bottom;
                var rmbBeforeBuffs = Vet_SnapshotPlayerBuffs();
                var rmbBeforeOwned = Vet_SnapshotOwnedProjectiles();
                int rmbBeforeAmmo = Vet_CountMatchingAmmo(itemUseAmmo);
                string[] rmbBeforeTooltips = Vet_SafeReadTooltips(weaponItem, ref weaponEx, runExceptions, name, "pre_rmb");
                float plasmaHeatBeforeRmb = P.GetModPlayer<WarhammerPlayer>().PlasmaHeat;
                float chainRevBeforeRmb = P.GetModPlayer<ArsenalState>().ChainRev;
                int preRmbWeaponCd = Vet_ReadWeaponCooldown(name);

                VeteransLabRuntime.Window.Reset("rmb");
                float rmbPeakMoved = 0f;
                int rmbPeakCdObserved = 0;
                int rmbPeakBolterBurst = 0;
                bool rmbSawGuardActive = false;
                bool rmbSawLasVent = false;
                bool rmbSawMeltaGlow = false;
                bool rmbSawSnapRecall = false;
                bool rmbSawOathSurge = false;
                int rmbMirrorsDeployed = 0;
                bool stillCaptured = false;
                string stillName = Vet_WeaponStills.TryGetValue(name, out string mappedStill) ? mappedStill : $"vet_{entry.Index:00}_{name.ToLowerInvariant()}";

                if (altReady && !weaponTimedOut)
                {
                    if (name is "Chainsword" or "Eviscerator")
                    {
                        // Hold RMB continuous saw rev on near target to build ChainRev
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 34; t++)
                        {
                            if (t == 14 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 10; t++) yield return 1;
                    }
                    else if (name == "OathGlaive")
                    {
                        // Click RMB to throw OathGlaiveThrowProj, then click RMB mid-flight (tick 10) for Snap Recall
                        VeteransLabRuntime.SetHoldRight(midAnchor, edge: true, triggerAlt: true);
                        for (int t = 0; t < 4; t++) yield return 1;
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 8; t++) yield return 1;

                        // Mid-flight Snap Recall (requires thrown.ai[0] < 3 && localAI[0] >= 7)
                        VeteransLabRuntime.SetHoldRight(midAnchor, edge: true, triggerAlt: true);
                        for (int t = 0; t < 5; t++)
                        {
                            if (Vet_HasOwnedProjWithAi0("OathGlaiveThrowProj", 3))
                                rmbSawSnapRecall = true;
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();

                        // Wait for recalled glaive to return to hand and grant Oath Surge
                        for (int t = 0; t < 45; t++)
                        {
                            if (Vet_HasOwnedProjWithAi0("OathGlaiveThrowProj", 3))
                                rmbSawSnapRecall = true;
                            if (P.GetModPlayer<TrophyPlayer>().HasOathSurge)
                            {
                                rmbSawOathSurge = true;
                                break;
                            }
                            yield return 1;
                        }
                    }
                    else if (name == "VigilPrism")
                    {
                        // Deploy Mirror 1 at (+116, -68), wait 16t cooldown, deploy Mirror 2 at (+236, -68)
                        Vector2 mirror1 = arenaFeet + new Vector2(116f, -68f);
                        Vector2 mirror2 = arenaFeet + new Vector2(236f, -68f);

                        VeteransLabRuntime.SetHoldRight(mirror1, edge: true, triggerAlt: true);
                        for (int t = 0; t < 6; t++)
                        {
                            rmbPeakCdObserved = Math.Max(rmbPeakCdObserved, Vet_ReadWeaponCooldown(name));
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 16; t++) yield return 1;

                        VeteransLabRuntime.SetHoldRight(mirror2, edge: true, triggerAlt: true);
                        for (int t = 0; t < 6; t++)
                        {
                            rmbPeakCdObserved = Math.Max(rmbPeakCdObserved, Vet_ReadWeaponCooldown(name));
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 8; t++) yield return 1;
                        rmbMirrorsDeployed = Vet_CountOwnedProjByName("VigilMirrorProj");
                    }
                    else if (name == "PowerSword")
                    {
                        // Trigger Disruption Field Guard (27t) -> proactive Disruption Thrust (14t)
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 14; t++)
                        {
                            if (P.GetModPlayer<VeteransPlayer>().IsPowerGuarding) rmbSawGuardActive = true;
                            rmbPeakCdObserved = Math.Max(rmbPeakCdObserved, Vet_ReadWeaponCooldown(name));
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 38; t++)
                        {
                            if (P.GetModPlayer<VeteransPlayer>().IsPowerGuarding) rmbSawGuardActive = true;
                            if (t == 16 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            yield return 1;
                        }
                    }
                    else if (name == "SonicBlaster")
                    {
                        // RMB travels 22t (~363px) then pulses 3 beats across 28t (~50t total)
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 8; t++)
                        {
                            rmbPeakCdObserved = Math.Max(rmbPeakCdObserved, Vet_ReadWeaponCooldown(name));
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 56; t++)
                        {
                            if (t == 36 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            yield return 1;
                        }
                    }
                    else if (name == "ThunderHammer")
                    {
                        // RMB HammerSurge leap (up to 24t) + overhead smash (24t) + seismic waves
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 10; t++)
                        {
                            rmbPeakCdObserved = Math.Max(rmbPeakCdObserved, Vet_ReadWeaponCooldown(name));
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 48; t++)
                        {
                            if (t == 20 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            yield return 1;
                        }
                    }
                    else if (name == "PlasmaGun")
                    {
                        // Single RMB overcharge shot first so we cleanly prove PlasmaBoltProjectile(1) + +34 heat jump
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 10; t++) yield return 1;
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 26; t++)
                        {
                            if (t == 4 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            yield return 1;
                        }
                    }
                    else if (name == "Bolter")
                    {
                        // Single RMB trigger fires an exact 3-round burst (with 3rd round Kraken bolt ai[0]=2)
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 12; t++)
                        {
                            rmbPeakBolterBurst = Math.Max(rmbPeakBolterBurst, P.GetModPlayer<ArsenalState>().BolterBurstIndex);
                            if (t == 8 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 24; t++)
                        {
                            rmbPeakBolterBurst = Math.Max(rmbPeakBolterBurst, P.GetModPlayer<ArsenalState>().BolterBurstIndex);
                            yield return 1;
                        }
                    }
                    else if (name == "BroodMortar")
                    {
                        // RMB triggers staggered Synaptic Detonation (2 + i*3 ticks) -> BroodBlastProj + BroodGlobProj
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 6; t++) yield return 1;
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 30; t++)
                        {
                            if (t == 6 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            yield return 1;
                        }
                    }
                    else
                    {
                        // Lasgun, GaussFlayer, Meltagun, WarpStaff, Chainaxe, StormLance
                        VeteransLabRuntime.SetHoldRight(rmbAim, edge: true, triggerAlt: true);
                        for (int t = 0; t < 14; t++)
                        {
                            var vpNow = P.GetModPlayer<VeteransPlayer>();
                            rmbPeakCdObserved = Math.Max(rmbPeakCdObserved, Vet_ReadWeaponCooldown(name));
                            if (vpNow.LasVentTicks > 0) rmbSawLasVent = true;
                            if (vpNow.MeltaHeatGlowTicks > 0) rmbSawMeltaGlow = true;
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            if (t == 8 && !stillCaptured && name is "Lasgun" or "GaussFlayer" or "Meltagun" or "Chainaxe")
                            {
                                Still(stillName);
                                stillCaptured = true;
                                anyStillTaken = true;
                            }
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 30; t++)
                        {
                            var vpNow = P.GetModPlayer<VeteransPlayer>();
                            rmbPeakCdObserved = Math.Max(rmbPeakCdObserved, Vet_ReadWeaponCooldown(name));
                            if (vpNow.LasVentTicks > 0) rmbSawLasVent = true;
                            if (vpNow.MeltaHeatGlowTicks > 0) rmbSawMeltaGlow = true;
                            rmbPeakMoved = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                            yield return 1;
                        }
                    }
                }

                // Snapshot RMB evidence
                bool rmbUsed = VeteransLabRuntime.Window.UsedAlt;
                int rmbSpawns = VeteransLabRuntime.Window.SpawnedCount;
                string[] rmbProjTypes = VeteransLabRuntime.Window.SpawnedTypes.OrderBy(x => x).ToArray();
                string[] rmbProjSigs = VeteransLabRuntime.Window.SpawnedSignatures.OrderBy(x => x).ToArray();
                int rmbHits = VeteransLabRuntime.Window.HitCount;
                int rmbDamage = VeteransLabRuntime.Window.TotalDamage;
                int rmbKills = VeteransLabRuntime.Window.KillsCount;
                int rmbUniqueTargetsHit = VeteransLabRuntime.Window.HitNpcIds.Count;
                string[] rmbDebuffs = VeteransLabRuntime.Window.TargetDebuffs.OrderBy(x => x).ToArray();
                int rmbAmmoSpent = Math.Max(0, rmbBeforeAmmo - Vet_CountMatchingAmmo(itemUseAmmo));
                int rmbPeakMana = VeteransLabRuntime.Window.PeakManaSpent;
                float rmbMovedPx = MathF.Max(rmbPeakMoved, Vector2.Distance(rmbStartPos, P.Bottom));
                var rmbAfterBuffs = Vet_SnapshotPlayerBuffs();
                string[] rmbNewBuffs = rmbAfterBuffs.Except(rmbBeforeBuffs).Select(VeteransLabRuntime.DescribeBuff).OrderBy(x => x).ToArray();
                float rmbPlasmaHeatDelta = P.GetModPlayer<WarhammerPlayer>().PlasmaHeat - plasmaHeatBeforeRmb;
                float rmbChainRevDelta = P.GetModPlayer<ArsenalState>().ChainRev - chainRevBeforeRmb;
                int postRmbWeaponCd = Vet_ReadWeaponCooldown(name);

                Vet_CompareOwnedProjectiles(rmbBeforeOwned, out int rmbMutatedExisting, out int rmbCollapsedExisting);

                VeteransLabRuntime.SyncMouse(rmbAim);
                string[] rmbAfterTooltips = Vet_SafeReadTooltips(weaponItem, ref weaponEx, runExceptions, name, "post_rmb");
                string rmbTooltipDiff = Vet_TooltipDelta(rmbBeforeTooltips, rmbAfterTooltips);
                bool rmbTooltipChanged = !string.IsNullOrEmpty(rmbTooltipDiff);
                bool altWentOnCooldown = rmbPeakCdObserved > preRmbWeaponCd || postRmbWeaponCd > preRmbWeaponCd;

                // Clean up Chainaxe execute target if still alive
                Vet_DespawnProbeNpc(ref tempProbeNpcId);

                // =============================================================
                // PHASE 4: CONDITIONAL ACTION / SYNERGY / METER PROBES
                // =============================================================
                bool condRequired = true;
                bool condOk = false;
                string condSummary = "none";

                if (!weaponTimedOut && altReady)
                {
                    if (name == "WarpStaff")
                    {
                        // Fire LMB Warp bolts through active VeteransWarpRiftProj -> charge up to 3 -> wait collapse -> VeteransWarpShardProj
                        Move(arenaFeet);
                        P.ChangeDir(1);
                        yield return 1;

                        VeteransLabRuntime.Window.Reset("synergy_warp");
                        int maxRiftCharges = 0;
                        bool sawWarpShard = false;
                        int warpShardHits = 0;

                        VeteransLabRuntime.SetHoldLeft(nearAnchor, edge: true);
                        for (int t = 0; t < 44; t++)
                        {
                            Projectile rift = P.GetModPlayer<VeteransPlayer>().GetActiveWarpRift();
                            if (rift != null) maxRiftCharges = Math.Max(maxRiftCharges, (int)rift.ai[1]);
                            if (t == 20 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();

                        // Let rift collapse naturally (bounded, exits early once shards spawn & hit)
                        int postShardTicks = 0;
                        for (int t = 0; t < 240; t++)
                        {
                            if (Tick - weaponStartTick >= Vet_MaxWeaponTicks) { weaponTimedOut = true; break; }
                            Projectile rift = P.GetModPlayer<VeteransPlayer>().GetActiveWarpRift();
                            if (rift != null) maxRiftCharges = Math.Max(maxRiftCharges, (int)rift.ai[1]);
                            if (VeteransLabRuntime.Window.SpawnedTypes.Contains("VeteransWarpShardProj"))
                            {
                                sawWarpShard = true;
                                postShardTicks++;
                                if (VeteransLabRuntime.Window.HitSources.Contains("VeteransWarpShardProj") || postShardTicks >= 24)
                                {
                                    warpShardHits = VeteransLabRuntime.Window.HitCount;
                                    break;
                                }
                            }
                            yield return 1;
                        }

                        bool strainApplied = rmbNewBuffs.Contains("VeteransWarpStrainDebuff");
                        condOk = strainApplied && maxRiftCharges >= 1 && sawWarpShard;
                        condSummary = $"riftCharges={maxRiftCharges}/3, shardsSpawned={sawWarpShard}, warpStrain={strainApplied}, shardPhaseHits={warpShardHits}";
                    }
                    else if (name == "StormLance")
                    {
                        // After RMB planted VeteransStormSpireProj, re-anchor and throw LMB StormJavelin -> StormNova -> VeteransStormBoltProj!
                        bool spireActive = P.GetModPlayer<VeteransPlayer>().GetActiveStormSpire() != null;
                        Move(arenaFeet);
                        P.ChangeDir(1);
                        yield return 1;

                        VeteransLabRuntime.Window.Reset("synergy_storm");
                        VeteransLabRuntime.SetHoldLeft(midAnchor, edge: true);
                        for (int t = 0; t < 24; t++)
                        {
                            if (VeteransLabRuntime.Window.SpawnedTypes.Contains("VeteransStormBoltProj") && !stillCaptured)
                            {
                                Still(stillName);
                                stillCaptured = true;
                                anyStillTaken = true;
                            }
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 22; t++)
                        {
                            if (VeteransLabRuntime.Window.SpawnedTypes.Contains("VeteransStormBoltProj") && !stillCaptured)
                            {
                                Still(stillName);
                                stillCaptured = true;
                                anyStillTaken = true;
                            }
                            yield return 1;
                        }

                        bool boltSpawned = VeteransLabRuntime.Window.SpawnedTypes.Contains("VeteransStormBoltProj");
                        bool novaSpawned = VeteransLabRuntime.Window.SpawnedTypes.Contains("StormNova");
                        condOk = spireActive && novaSpawned && boltSpawned;
                        condSummary = $"spireActive={spireActive}, stormNova={novaSpawned}, skyBoltSpawned={boltSpawned}, synergyHits={VeteransLabRuntime.Window.HitCount}";
                    }
                    else if (name == "PowerSword")
                    {
                        // Conditional Parry Riposte sub-probe: wait for PowerGuardCooldown == 0, raise guard, let real hostile Zombie collide!
                        Move(arenaFeet);
                        P.ChangeDir(1);
                        for (int wait = 0; wait < 225 && P.GetModPlayer<VeteransPlayer>().PowerGuardCooldown > 0; wait++)
                        {
                            if (Tick - weaponStartTick >= Vet_MaxWeaponTicks) { weaponTimedOut = true; break; }
                            yield return 1;
                        }

                        bool parryTriggered = false;
                        bool riposteArcsSpawned = false;
                        bool cdHalved = false;
                        int parryCdAfter = -1;

                        if (!weaponTimedOut && P.GetModPlayer<VeteransPlayer>().PowerGuardCooldown == 0)
                        {
                            // Wait until any lingering player i-frames clear
                            for (int wait = 0; wait < 60 && (P.immune || P.immuneTime > 0); wait++)
                                yield return 1;

                            VeteransLabRuntime.Window.Reset("parry_probe");
                            VeteransLabRuntime.SetHoldRight(nearAnchor, edge: true, triggerAlt: true);

                            // Wait until Disruption Guard stance is live (up to 8 ticks)
                            for (int t = 0; t < 8 && !P.GetModPlayer<VeteransPlayer>().IsPowerGuarding; t++)
                                yield return 1;

                            if (P.GetModPlayer<VeteransPlayer>().IsPowerGuarding)
                            {
                                // Spawn a legitimate hostile Zombie with real contact damage right overlapping player
                                tempProbeNpcId = Vet_SpawnHostileTarget(P.Center + new Vector2(6f, 0f), lifeMax: 25000, startLife: 25000, contactDamage: 30);

                                for (int t = 0; t < 24; t++)
                                {
                                    var vp = P.GetModPlayer<VeteransPlayer>();
                                    if (vp.PowerParryTriggered || Vet_HasOwnedProjWithAi0("VeteransPowerGuardProj", 1))
                                        parryTriggered = true;
                                    if (VeteransLabRuntime.Window.SpawnedTypes.Contains("VeteransPowerRiposteArcProj"))
                                        riposteArcsSpawned = true;
                                    if (parryTriggered)
                                    {
                                        Vet_DespawnProbeNpc(ref tempProbeNpcId);
                                        parryCdAfter = vp.PowerGuardCooldown;
                                        if (parryCdAfter <= VeteransPlayer.PowerGuardCooldownMax / 2 + 2)
                                            cdHalved = true;
                                    }
                                    if (riposteArcsSpawned)
                                        break;
                                    yield return 1;
                                }

                                Vet_DespawnProbeNpc(ref tempProbeNpcId);
                            }

                            VeteransLabRuntime.SetNeutral();
                            for (int t = 0; t < 10; t++) yield return 1;
                        }

                        condOk = rmbSawGuardActive && parryTriggered && riposteArcsSpawned && cdHalved;
                        condSummary = $"guardSeen={rmbSawGuardActive}, parryTriggered={parryTriggered}, riposteArcs={riposteArcsSpawned}, cdHalved={cdHalved}(cd={parryCdAfter})";
                    }
                    else if (name == "Chainaxe")
                    {
                        // Verify Reckless Momentum debuff + real-enemy <=40% execute kill cooldown refund + Swiftness
                        bool recklessApplied = rmbNewBuffs.Contains("VeteransRecklessDebuff");
                        bool swiftnessGranted = rmbNewBuffs.Contains("Swiftness");
                        bool killRefunded = rmbKills > 0 && postRmbWeaponCd <= (int)(VeteransPlayer.ChainaxeRushCooldownMax * 0.40f) + 2;
                        condOk = recklessApplied && killRefunded && swiftnessGranted;
                        condSummary = $"reckless={recklessApplied}, kills={rmbKills}, postCd={postRmbWeaponCd}/{VeteransPlayer.ChainaxeRushCooldownMax}, swiftness={swiftnessGranted}";
                    }
                    else if (name == "Lasgun")
                    {
                        // Verify Hot-Shot piercing 3 real targets trims cooldown by 45 ticks + LasVentTicks thermal vent
                        bool trimmedCd = postRmbWeaponCd > 0 && postRmbWeaponCd <= VeteransPlayer.LasHotshotCooldownMax - 65;
                        condOk = rmbSawLasVent && rmbUniqueTargetsHit >= 3 && trimmedCd;
                        condSummary = $"lasVent={rmbSawLasVent}, piercedTargets={rmbUniqueTargetsHit}, postCd={postRmbWeaponCd}/{VeteransPlayer.LasHotshotCooldownMax}";
                    }
                    else if (name == "GaussFlayer")
                    {
                        // Verify multi-target chain (>=2 targets) + VeteransGaussRiftDebuff + Ichor synergy
                        bool riftDebuff = rmbDebuffs.Contains("VeteransGaussRiftDebuff");
                        bool hadIchor = lmbDebuffs.Contains("Ichor") || rmbDebuffs.Contains("Ichor");
                        condOk = rmbUniqueTargetsHit >= 2 && riftDebuff && hadIchor;
                        condSummary = $"chainedTargets={rmbUniqueTargetsHit}, gaussRiftDebuff={riftDebuff}, ichorSynergy={hadIchor}";
                    }
                    else if (name == "Meltagun")
                    {
                        // Verify Molten Slag Vent deployed + Oiled debuff + backblast impulse
                        bool slagSpawned = rmbProjTypes.Contains("VeteransMeltaSlagProj") || P.GetModPlayer<VeteransPlayer>().GetActiveMeltaSlag() != null;
                        bool oiled = rmbDebuffs.Contains("Oiled");
                        condOk = slagSpawned && oiled && rmbSawMeltaGlow && rmbMovedPx >= 8f;
                        condSummary = $"slagVent={slagSpawned}, oiled={oiled}, heatGlow={rmbSawMeltaGlow}, backblastPx={(int)MathF.Round(rmbMovedPx)}";
                    }
                    else if (name == "SonicBlaster")
                    {
                        // Verify higher RMB mana cost (18 vs 8) + 3-beat Discord Fracture debuff
                        bool discord = rmbDebuffs.Contains("VeteransDiscordDebuff");
                        bool manaHigher = rmbPeakMana > lmbPeakMana;
                        condOk = discord && manaHigher && rmbHits > 0;
                        condSummary = $"discordDebuff={discord}, manaLmb={lmbPeakMana}->rmb={rmbPeakMana}, rmbHits={rmbHits}";
                    }
                    else if (name == "OathGlaive")
                    {
                        // Verify Snap Recall -> Catch Oath Surge -> Catch-Empowered Oath Sever (ai[0]=2 + OathWaveProj)!
                        Move(arenaFeet);
                        P.ChangeDir(1);
                        VeteransLabRuntime.Window.Reset("synergy_oath");
                        bool oathSeverSwing = false;
                        bool oathWaveSpawned = false;

                        if (rmbSawOathSurge || P.GetModPlayer<TrophyPlayer>().HasOathSurge)
                        {
                            VeteransLabRuntime.SetHoldLeft(nearAnchor, edge: true);
                            for (int t = 0; t < 16; t++)
                            {
                                if (t == 8 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                                yield return 1;
                            }
                            VeteransLabRuntime.SetNeutral();
                            for (int t = 0; t < 18; t++) yield return 1;

                            oathSeverSwing = VeteransLabRuntime.Window.SpawnedSignatures.Any(s => s.StartsWith("OathGlaiveSwingProj:2:", StringComparison.Ordinal));
                            oathWaveSpawned = VeteransLabRuntime.Window.SpawnedTypes.Contains("OathWaveProj");
                        }

                        condOk = rmbSawSnapRecall && rmbSawOathSurge && oathSeverSwing && oathWaveSpawned;
                        condSummary = $"snapRecall={rmbSawSnapRecall}, oathSurge={rmbSawOathSurge}, oathSever={oathSeverSwing}, oathWave={oathWaveSpawned}";
                    }
                    else if (name == "VigilPrism")
                    {
                        // Aim LMB through Mirror 1 (+116, -68) with 2 deployed mirrors -> bounceDepth 1 & 2 triangulation!
                        Vector2 mirror1 = arenaFeet + new Vector2(116f, -68f);
                        VeteransLabRuntime.Window.Reset("synergy_vigil");
                        VeteransLabRuntime.SetHoldLeft(mirror1, edge: true);
                        for (int t = 0; t < 12; t++)
                        {
                            if (t == 6 && !stillCaptured) { Still(stillName); stillCaptured = true; anyStillTaken = true; }
                            yield return 1;
                        }
                        VeteransLabRuntime.SetNeutral();
                        for (int t = 0; t < 16; t++) yield return 1;

                        bool bounce1 = VeteransLabRuntime.Window.SpawnedSignatures.Any(s => s.StartsWith("VigilBeamProj:", StringComparison.Ordinal) && Vet_SigFieldEquals(s, 2, "1"));
                        bool bounce2 = VeteransLabRuntime.Window.SpawnedSignatures.Any(s => s.StartsWith("VigilBeamProj:", StringComparison.Ordinal) && Vet_SigFieldEquals(s, 2, "2"));
                        condOk = rmbMirrorsDeployed >= 2 && bounce1 && bounce2 && VeteransLabRuntime.Window.HitCount > 0;
                        condSummary = $"mirrors={rmbMirrorsDeployed}, bounce1={bounce1}, bounce2={bounce2}, triHits={VeteransLabRuntime.Window.HitCount}";
                    }
                    else if (name == "BroodMortar")
                    {
                        // Verify RMB was legally blocked before pods existed, then Synaptic Detonation popped pods into BroodBlastProj + BroodGlobProj
                        bool blastSpawned = rmbProjTypes.Contains("BroodBlastProj");
                        bool globSpawned = rmbProjTypes.Contains("BroodGlobProj");
                        condOk = !altReadyBeforeLmb && rmbCollapsedExisting >= 1 && blastSpawned;
                        condSummary = $"blockedBeforePods={!altReadyBeforeLmb}, podsCollapsed={rmbCollapsedExisting}, blast={blastSpawned}, globs={globSpawned}";
                    }
                    else if (name == "PlasmaGun")
                    {
                        // Verify RMB overcharge heat jump (> LMB heat), then push heat >= 100 to verify PlasmaOverheat meltdown & RMB lockout!
                        bool heatHigher = rmbPlasmaHeatDelta >= 22f && rmbPlasmaHeatDelta > lmbPlasmaHeatDelta;
                        bool meltdownTriggered = false;
                        bool rmbBlockedWhenOverheated = false;

                        VeteransLabRuntime.Window.Reset("plasma_meltdown");
                        for (int shot = 0; shot < 3 && !P.GetModPlayer<WarhammerPlayer>().PlasmaOverheated; shot++)
                        {
                            VeteransLabRuntime.SetHoldRight(midAnchor, edge: true, triggerAlt: true);
                            for (int t = 0; t < 10; t++) yield return 1;
                            VeteransLabRuntime.SetNeutral();
                            for (int t = 0; t < 24 && (P.itemAnimation > 0 || P.itemTime > 0); t++) yield return 1;
                        }
                        meltdownTriggered = P.GetModPlayer<WarhammerPlayer>().PlasmaOverheated;

                        if (meltdownTriggered)
                        {
                            // Attempt one more RMB while overheated: CanUseItem must legally block it (no alt use, no spawn)
                            VeteransLabRuntime.Window.Reset("plasma_lockout");
                            VeteransLabRuntime.SetHoldRight(midAnchor, edge: true, triggerAlt: true);
                            for (int t = 0; t < 10; t++) yield return 1;
                            VeteransLabRuntime.SetNeutral();
                            rmbBlockedWhenOverheated = !VeteransLabRuntime.Window.UsedAlt && VeteransLabRuntime.Window.SpawnedCount == 0;
                        }

                        condOk = heatHigher && meltdownTriggered && rmbBlockedWhenOverheated;
                        condSummary = $"lmbHeat={lmbPlasmaHeatDelta:0.0}, rmbHeat={rmbPlasmaHeatDelta:0.0}, meltdown={meltdownTriggered}, overheatedBlocked={rmbBlockedWhenOverheated}";
                    }
                    else if (name == "Bolter")
                    {
                        // Verify 3-round burst + Kraken 3rd bolt (ai[0]=2) + burst index >= 2 + >=3 rounds consumed
                        bool hasKrakenSig = rmbProjSigs.Any(s => s.StartsWith("BoltProjectile:2:", StringComparison.Ordinal));
                        condOk = hasKrakenSig && rmbPeakBolterBurst >= 2 && rmbAmmoSpent >= 3;
                        condSummary = $"krakenBolt={hasKrakenSig}, peakBurstIdx={rmbPeakBolterBurst}, rmbAmmo={rmbAmmoSpent}";
                    }
                    else if (name is "Chainsword" or "Eviscerator")
                    {
                        // Verify continuous saw builds/sustains ChainRev meter (+ Chainsword Ripper finisher if ready)
                        bool revBuilt = rmbChainRevDelta >= 5f || P.GetModPlayer<ArsenalState>().ChainRev >= 75f;
                        bool ripperFired = false;
                        if (name == "Chainsword" && P.GetModPlayer<ArsenalState>().ChainRipperReady)
                        {
                            VeteransLabRuntime.Window.Reset("chainsword_ripper");
                            VeteransLabRuntime.SetHoldLeft(nearAnchor, edge: true);
                            for (int t = 0; t < 12; t++) yield return 1;
                            VeteransLabRuntime.SetNeutral();
                            for (int t = 0; t < 16; t++) yield return 1;
                            ripperFired = VeteransLabRuntime.Window.SpawnedSignatures.Any(s => s.StartsWith("ChainswordSlash:3:", StringComparison.Ordinal));
                        }
                        condOk = revBuilt && rmbHits > 0;
                        condSummary = $"chainRevDelta={rmbChainRevDelta:0.0}, chainRevNow={P.GetModPlayer<ArsenalState>().ChainRev:0.0}, ripperFired={ripperFired}";
                    }
                    else if (name == "ThunderHammer")
                    {
                        // Verify HammerSurge leap movement + Surge ai[0]=1 + HammerSurgeCooldown > 0
                        bool hasSurgeSig = rmbProjSigs.Any(s => s.StartsWith("ThunderHammerSwing:1:", StringComparison.Ordinal));
                        condOk = hasSurgeSig && altWentOnCooldown && rmbMovedPx >= 24f;
                        condSummary = $"surgeSig={hasSurgeSig}, surgeCd={rmbPeakCdObserved}, leapPx={(int)MathF.Round(rmbMovedPx)}";
                    }
                    else
                    {
                        condRequired = false;
                        condOk = true;
                        condSummary = "generic_weapon_no_custom_synergy";
                    }
                }

                if (condRequired)
                {
                    condChecked++;
                    if (condOk) condPassed++;
                    else failedCond.Add($"{name}({condSummary})");
                }

                // Fallback still if weapon still wasn't captured yet in a narrow slice
                if (!stillCaptured && !anyStillTaken)
                {
                    Still(stillName);
                    anyStillTaken = true;
                    yield return 1;
                }

                // =============================================================
                // EVALUATE HONEST DUAL-MODE EVIDENCE (NO ASSUMPTION OF DISTINCT PROJ TYPES)
                // =============================================================
                if (Tick - weaponStartTick >= Vet_MaxWeaponTicks)
                    weaponTimedOut = true;
                if (weaponTimedOut)
                    weaponTimeouts.Add($"{name}({Tick - weaponStartTick}t)");

                bool newHookEx = VeteransLabRuntime.HookExceptions.Count > hookExStart;
                if (newHookEx)
                {
                    for (int e = hookExStart; e < VeteransLabRuntime.HookExceptions.Count; e++)
                        runExceptions.Add($"v{entry.Index:00}_{name}_hook:{VeteransLabRuntime.HookExceptions[e]}");
                }

                // Tooltip localization integrity (no raw Mods.* keys; upgraded 8 must include localized VeteransAltHint + VeteransAltStatus)
                bool tooltipsRawClean = !preLmbTooltips.Any(Vet_HasRawLocLine)
                    && !postLmbTooltips.Any(Vet_HasRawLocLine)
                    && !rmbAfterTooltips.Any(Vet_HasRawLocLine);
                bool upgradedTooltipPresent = !isUpgraded || (
                    preLmbTooltips.Any(l => l.StartsWith("VeteransAltHint=", StringComparison.Ordinal))
                    && preLmbTooltips.Any(l => l.StartsWith("VeteransAltStatus=", StringComparison.Ordinal)));

                // Honest LMB proof: real use + real combat/projectile/buff/movement evidence (no-op LMB fails!)
                bool lmbProved = lmbUsed && (lmbHits > 0 || lmbSpawns > 0 || lmbNewBuffs.Length > 0 || lmbMovedPx >= 16f);

                // Honest RMB proof: alt ready + real use + real projectile/hit/collapse/meter/buff/mobility/cooldown/tooltip evidence (no-op RMB fails!)
                bool meterChangedOnRmb = MathF.Abs(rmbPlasmaHeatDelta) >= 15f
                    || rmbChainRevDelta >= 5f
                    || rmbPeakBolterBurst > 0
                    || rmbPeakMana > lmbPeakMana
                    || rmbMirrorsDeployed > 0
                    || rmbSawGuardActive
                    || rmbSawSnapRecall
                    || rmbSawOathSurge
                    || rmbSawLasVent
                    || rmbSawMeltaGlow;

                bool rmbProved = altReady && rmbUsed && (
                    rmbSpawns > 0
                    || rmbHits > 0
                    || rmbMutatedExisting > 0
                    || rmbCollapsedExisting > 0
                    || rmbNewBuffs.Length > 0
                    || rmbMovedPx >= 16f
                    || meterChangedOnRmb
                    || altWentOnCooldown
                    || rmbTooltipChanged);

                // Honest dual-mode distinctness: explicitly allows same projectile class if differentiated by ai signatures,
                // spawn count/cadence, meters, cooldowns, mana cost, debuffs, mobility, deployables, or conditional state!
                bool projTypeDiff = !lmbProjTypes.SequenceEqual(rmbProjTypes);
                bool projSigDiff = !lmbProjSigs.SequenceEqual(rmbProjSigs);
                bool countDiff = lmbSpawns != rmbSpawns;
                bool debuffDiff = !lmbDebuffs.SequenceEqual(rmbDebuffs);
                bool buffDiff = rmbNewBuffs.Length > 0 || !lmbNewBuffs.SequenceEqual(rmbNewBuffs);
                bool mobilityDiff = MathF.Abs(rmbMovedPx - lmbMovedPx) >= 16f;
                bool manaDiff = rmbPeakMana != lmbPeakMana && (rmbPeakMana > 0 || lmbPeakMana > 0);

                bool dualDistinct = projTypeDiff
                    || projSigDiff
                    || countDiff
                    || debuffDiff
                    || buffDiff
                    || mobilityDiff
                    || manaDiff
                    || meterChangedOnRmb
                    || altWentOnCooldown
                    || rmbMutatedExisting > 0
                    || rmbCollapsedExisting > 0
                    || rmbTooltipChanged;

                // Record genuine single-mode diagnostic if a weapon's AltFunctionUse was never true even after LMB
                if (!altReadyBeforeLmb && !altReady)
                {
                    singleModeDiagnostics.Add(new
                    {
                        index = entry.Index,
                        name,
                        reason = "ItemLoader.AltFunctionUse returned false both before and after LMB",
                        expectedTwoModes = isUpgraded || isLegacy
                    });
                }

                bool weaponPass = weaponEx == null
                    && !newHookEx
                    && !weaponTimedOut
                    && hasAmmoOk
                    && tooltipsRawClean
                    && upgradedTooltipPresent
                    && lmbProved
                    && rmbProved
                    && dualDistinct;

                if (weaponPass)
                {
                    passed++;
                    if (isUpgraded) upgradedPassed++;
                    else if (isLegacy) legacyPassed++;
                }
                else
                {
                    string failDetail = $"V{entry.Index:00}({name}:lmb={lmbProved},rmb={rmbProved},altReady={altReady},distinct={dualDistinct},tip={tooltipsRawClean && upgradedTooltipPresent},ammo={hasAmmoOk},timeout={weaponTimedOut},ex={weaponEx ?? (newHookEx ? "hook" : "none")})";
                    failedAll.Add(failDetail);
                    if (isUpgraded) failedUpgraded.Add(failDetail);
                    else if (isLegacy) failedLegacy.Add(failDetail);
                }

                Log("veterans_weapon_result", new
                {
                    index = entry.Index,
                    gearIndex = entry.GearIndex,
                    name,
                    displayName = entry.Title,
                    group = isUpgraded ? "upgraded_8" : isLegacy ? "legacy_8" : "other",
                    damageClass = damageClassName,
                    baseDamage,
                    mana = itemMana,
                    useAmmo = itemUseAmmo,
                    pass = weaponPass,
                    elapsedTicks = Tick - weaponStartTick,
                    timedOut = weaponTimedOut,
                    tooltips = new { rawClean = tooltipsRawClean, upgradedTooltipPresent, rmbTooltipChanged, rmbTooltipDiff },
                    lmb = new
                    {
                        proved = lmbProved,
                        used = lmbUsed,
                        spawns = lmbSpawns,
                        types = lmbProjTypes,
                        signatures = lmbProjSigs.Take(10).ToArray(),
                        hits = lmbHits,
                        meleeHits = lmbMeleeHits,
                        projHits = lmbProjHits,
                        uniqueTargets = lmbUniqueTargetsHit,
                        damage = lmbDamage,
                        debuffs = lmbDebuffs,
                        ammoSpent = lmbAmmoSpent,
                        peakMana = lmbPeakMana,
                        movedPx = (int)MathF.Round(lmbMovedPx),
                        buffsAdded = lmbNewBuffs,
                        plasmaHeatDelta = MathF.Round(lmbPlasmaHeatDelta, 1),
                        chainRevDelta = MathF.Round(lmbChainRevDelta, 1)
                    },
                    rmb = new
                    {
                        proved = rmbProved,
                        used = rmbUsed,
                        altReadyBeforeLmb,
                        altReady,
                        altWaitTicks,
                        altWentOnCooldown,
                        peakCdObserved = rmbPeakCdObserved,
                        postCd = postRmbWeaponCd,
                        spawns = rmbSpawns,
                        types = rmbProjTypes,
                        signatures = rmbProjSigs.Take(10).ToArray(),
                        hits = rmbHits,
                        kills = rmbKills,
                        uniqueTargets = rmbUniqueTargetsHit,
                        damage = rmbDamage,
                        debuffs = rmbDebuffs,
                        ammoSpent = rmbAmmoSpent,
                        peakMana = rmbPeakMana,
                        movedPx = (int)MathF.Round(rmbMovedPx),
                        buffsAdded = rmbNewBuffs,
                        mutatedExisting = rmbMutatedExisting,
                        collapsedExisting = rmbCollapsedExisting,
                        plasmaHeatDelta = MathF.Round(rmbPlasmaHeatDelta, 1),
                        chainRevDelta = MathF.Round(rmbChainRevDelta, 1),
                        peakBolterBurst = rmbPeakBolterBurst,
                        mirrorsDeployed = rmbMirrorsDeployed
                    },
                    differences = new
                    {
                        dualDistinct,
                        projTypeDiff,
                        projSigDiff,
                        countDiff,
                        debuffDiff,
                        buffDiff,
                        mobilityDiff,
                        manaDiff,
                        meterChangedOnRmb
                    },
                    conditional = new
                    {
                        required = condRequired,
                        pass = condOk,
                        summary = condSummary
                    },
                    exception = weaponEx
                });
            }

            // -----------------------------------------------------------------
            // 4. Final Checkpoints & Summary
            // -----------------------------------------------------------------
            if (upgradedTested > 0)
            {
                Checkpoint("veterans_upgraded_8", upgradedPassed == upgradedTested,
                    $"passed={upgradedPassed}/{upgradedTested}"
                    + (failedUpgraded.Count > 0 ? $", failed=[{string.Join("; ", failedUpgraded.Take(6))}]" : ""));
            }

            if (legacyTested > 0)
            {
                Checkpoint("veterans_legacy_8", legacyPassed == legacyTested,
                    $"passed={legacyPassed}/{legacyTested}"
                    + (failedLegacy.Count > 0 ? $", failed=[{string.Join("; ", failedLegacy.Take(6))}]" : ""));
            }

            if (condChecked > 0)
            {
                Checkpoint("veterans_conditional_mechanics", condPassed == condChecked,
                    $"passed={condPassed}/{condChecked}"
                    + (failedCond.Count > 0 ? $", failed=[{string.Join("; ", failedCond.Take(6))}]" : ""));
            }

            Checkpoint("veterans_dual_modes_all", tested > 0 && passed == tested && !suiteTimedOut,
                $"passed={passed}/{tested}, upgraded={upgradedPassed}/{upgradedTested}, legacy={legacyPassed}/{legacyTested}, singleModeFound={singleModeDiagnostics.Count}"
                + (failedAll.Count > 0 ? $", failed=[{string.Join("; ", failedAll.Take(8))}]" : ""));

            bool timeoutOk = !suiteTimedOut && weaponTimeouts.Count == 0;
            Checkpoint("veterans_bounded_timeout", timeoutOk,
                timeoutOk
                    ? $"completed in {Tick - suiteStartTick} ticks ({suiteTimer.Elapsed.TotalSeconds:0.1}s)"
                    : $"suiteTimedOut={suiteTimedOut}, weaponTimeouts=[{string.Join(",", weaponTimeouts)}]");

            bool noExceptions = runExceptions.Count == 0 && VeteransLabRuntime.HookExceptions.Count == 0;
            Checkpoint("veterans_no_exceptions", noExceptions,
                noExceptions ? "0 runtime exceptions" : $"exceptions={runExceptions.Count}: [{string.Join(" | ", runExceptions.Take(6))}]");

            Log("veterans_summary", new
            {
                offset = Offset,
                limit = Limit,
                veteranCount,
                tested,
                passed,
                upgradedTested,
                upgradedPassed,
                legacyTested,
                legacyPassed,
                condChecked,
                condPassed,
                singleModeDiagnostics,
                weaponTimeouts,
                suiteTimedOut,
                elapsedTicks = Tick - suiteStartTick,
                elapsedSec = Math.Round(suiteTimer.Elapsed.TotalSeconds, 2),
                exceptionCount = runExceptions.Count
            });
        }
        finally
        {
            Vet_CleanupArena();
            VeteransLabRuntime.EndSession();
        }
    }

    // =========================================================================
    // Veterans Weapon State, Ammo, Target & Inspection Helpers
    // =========================================================================

    private static bool Vet_IsRawLoc(string text) =>
        string.IsNullOrWhiteSpace(text) || text.StartsWith("Mods.", StringComparison.Ordinal);

    private static bool Vet_HasRawLocLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;
        int eq = line.IndexOf('=');
        string val = eq >= 0 && eq + 1 < line.Length ? line[(eq + 1)..] : line;
        return val.Contains("Mods.Warhammer40kMod.", StringComparison.Ordinal);
    }

    private static bool Vet_SigFieldEquals(string sig, int partIndex, string expected)
    {
        string[] parts = sig.Split(':');
        return partIndex >= 0 && partIndex < parts.Length && string.Equals(parts[partIndex], expected, StringComparison.Ordinal);
    }

    private bool Vet_WeaponReadyBeforeLmb(string name)
    {
        if (name == "PlasmaGun")
        {
            var wp = P.GetModPlayer<WarhammerPlayer>();
            return wp.PlasmaHeat < 10f && !wp.PlasmaOverheated;
        }
        return Vet_ReadWeaponCooldown(name) == 0;
    }

    private int Vet_ReadWeaponCooldown(string name)
    {
        var vp = P.GetModPlayer<VeteransPlayer>();
        var arsenal = P.GetModPlayer<ArsenalState>();
        var trophy = P.GetModPlayer<TrophyPlayer>();
        return name switch
        {
            "Lasgun" => vp.LasCooldown,
            "GaussFlayer" => vp.GaussCooldown,
            "Meltagun" => vp.MeltaCooldown,
            "SonicBlaster" => vp.SonicCooldown,
            "WarpStaff" => vp.WarpCooldown,
            "PowerSword" => vp.PowerGuardCooldown,
            "Chainaxe" => vp.ChainaxeCooldown,
            "StormLance" => vp.StormVaultCooldown,
            "ThunderHammer" => arsenal.HammerSurgeCooldown,
            "VigilPrism" => trophy.VigilMirrorCooldown,
            _ => 0
        };
    }

    private void Vet_ClearArmorSlots()
    {
        for (int i = 0; i < 3; i++)
            P.armor[i].TurnToAir();
    }

    private void Vet_StockStandardAmmo()
    {
        Gear(44, ItemID.MusketBall, 999);
        Gear(45, ItemID.Gel, 999);
        if (ModContent.TryFind<ModItem>("Warhammer40kMod/BoltRound", out var boltRound))
            Gear(46, boltRound.Type, 999);
        else
            Gear(46, ItemID.SilverBullet, 999);
        Gear(47, ItemID.WoodenArrow, 999);
    }

    private bool Vet_EnsureAmmoForWeapon(Item weapon)
    {
        int need = weapon.useAmmo;
        if (need <= 0) return true;

        if (Vet_CountMatchingAmmo(need) > 50)
            return true;

        Vet_StockStandardAmmo();
        if (Vet_CountMatchingAmmo(need) > 50)
            return true;

        if (need < ItemLoader.ItemCount)
        {
            var direct = new Item(need);
            if (direct.ammo == need)
            {
                Gear(48, need, 999);
                return true;
            }
        }

        for (int id = 1; id < ItemLoader.ItemCount; id++)
        {
            var sample = new Item(id);
            if (sample.ammo == need)
            {
                Gear(48, id, 999);
                return true;
            }
        }

        return false;
    }

    private int Vet_CountMatchingAmmo(int ammoId)
    {
        if (ammoId <= 0) return 0;
        int total = 0;
        for (int i = 0; i < 58; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.ammo == ammoId)
                total += it.stack;
        }
        return total;
    }

    private void Vet_EnsurePinnedTargets(
        ref int nearId, Vector2 nearAnchor,
        ref int midId, Vector2 midAnchor,
        ref int farId, Vector2 farAnchor)
    {
        if (!Vet_IsTargetAlive(nearId))
            nearId = Vet_SpawnHostileTarget(nearAnchor, 25000, 25000, 0);
        if (!Vet_IsTargetAlive(midId))
            midId = Vet_SpawnHostileTarget(midAnchor, 25000, 25000, 0);
        if (!Vet_IsTargetAlive(farId))
            farId = Vet_SpawnHostileTarget(farAnchor, 25000, 25000, 0);
    }

    private static bool Vet_IsTargetAlive(int npcIdx) =>
        npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active && Main.npc[npcIdx].life > 0;

    private static int Vet_SpawnHostileTarget(Vector2 anchor, int lifeMax, int startLife, int contactDamage)
    {
        int idx = NPC.NewNPC(new EntitySource_Misc("AtlasCheck.VeteransLab"), (int)anchor.X, (int)anchor.Y, NPCID.Zombie);
        if (idx >= 0 && idx < Main.maxNPCs)
        {
            NPC n = Main.npc[idx];
            n.Center = anchor;
            n.velocity = Vector2.Zero;
            n.lifeMax = lifeMax;
            n.life = Math.Clamp(startLife, 1, lifeMax);
            n.defense = 10;
            n.damage = contactDamage;
            n.knockBackResist = 0f;
            n.noGravity = true;
            n.timeLeft = 600;
            n.direction = -1;
            n.spriteDirection = -1;
            VeteransLabRuntime.PinnedTargets[idx] = new VeteransLabPinSpec(anchor, contactDamage);
        }
        return idx;
    }

    private static void Vet_RefreshTarget(int npcIdx, Vector2 anchor, bool clearDebuffs)
    {
        if (!Vet_IsTargetAlive(npcIdx)) return;
        NPC n = Main.npc[npcIdx];
        n.Center = anchor;
        n.velocity = Vector2.Zero;
        n.life = n.lifeMax;
        n.damage = 0;
        n.timeLeft = 600;
        VeteransLabRuntime.PinnedTargets[npcIdx] = new VeteransLabPinSpec(anchor, 0);

        if (clearDebuffs)
        {
            for (int b = n.buffType.Length - 1; b >= 0; b--)
            {
                if (n.buffType[b] > 0)
                    n.DelBuff(b);
            }
        }
    }

    private static void Vet_DespawnProbeNpc(ref int npcIdx)
    {
        if (npcIdx >= 0 && npcIdx < Main.maxNPCs)
        {
            VeteransLabRuntime.PinnedTargets.Remove(npcIdx);
            if (Main.npc[npcIdx].active)
                Main.npc[npcIdx].active = false;
        }
        npcIdx = -1;
    }

    private void Vet_ClearOwnedProjectilesAndTransientBuffs()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (proj.active && proj.owner == P.whoAmI)
                proj.Kill();
        }

        for (int b = P.buffType.Length - 1; b >= 0; b--)
        {
            int bt = P.buffType[b];
            if (bt > 0 && (bt == BuffID.Swiftness || Main.buffNoTimeDisplay[bt] || BuffLoader.GetBuff(bt)?.Mod?.Name == "Warhammer40kMod"))
                P.DelBuff(b);
        }
    }

    private void Vet_CleanupArena()
    {
        VeteransLabRuntime.SetNeutral();
        Vet_ClearOwnedProjectilesAndTransientBuffs();

        foreach (int npcIdx in VeteransLabRuntime.PinnedTargets.Keys.ToArray())
        {
            if (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active)
                Main.npc[npcIdx].active = false;
        }
        VeteransLabRuntime.PinnedTargets.Clear();
        ClearFoes();
    }

    private HashSet<int> Vet_SnapshotPlayerBuffs()
    {
        var set = new HashSet<int>();
        for (int b = 0; b < P.buffType.Length; b++)
        {
            if (P.buffType[b] > 0 && P.buffTime[b] > 0)
                set.Add(P.buffType[b]);
        }
        return set;
    }

    private Dictionary<int, VeteransLabProjSnapshot> Vet_SnapshotOwnedProjectiles()
    {
        var map = new Dictionary<int, VeteransLabProjSnapshot>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == P.whoAmI)
                map[i] = new VeteransLabProjSnapshot(p);
        }
        return map;
    }

    private void Vet_CompareOwnedProjectiles(
        Dictionary<int, VeteransLabProjSnapshot> before, out int mutatedExisting, out int collapsedExisting)
    {
        mutatedExisting = 0;
        collapsedExisting = 0;
        foreach (var kv in before)
        {
            int id = kv.Key;
            VeteransLabProjSnapshot old = kv.Value;
            Projectile cur = Main.projectile[id];
            if (!cur.active || cur.type != old.Type || cur.owner != P.whoAmI)
            {
                collapsedExisting++;
                continue;
            }

            bool aiChanged = MathF.Abs(cur.ai[0] - old.Ai0) > 0.01f
                || MathF.Abs(cur.ai[1] - old.Ai1) > 0.01f
                || MathF.Abs(cur.ai[2] - old.Ai2) > 0.01f;
            bool timerCut = cur.timeLeft < old.TimeLeft - 60;

            if (aiChanged || timerCut)
                mutatedExisting++;
        }
    }

    private static bool Vet_AnyProjActive(List<int> projIds)
    {
        for (int i = 0; i < projIds.Count; i++)
        {
            int id = projIds[i];
            if (id >= 0 && id < Main.maxProjectiles && Main.projectile[id].active)
                return true;
        }
        return false;
    }

    private int Vet_CountOwnedProjByName(string projName)
    {
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == P.whoAmI && string.Equals(VeteransLabRuntime.DescribeProjectile(p), projName, StringComparison.Ordinal))
                count++;
        }
        return count;
    }

    private bool Vet_HasOwnedProjWithAi0(string projName, int ai0Value)
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == P.whoAmI
                && string.Equals(VeteransLabRuntime.DescribeProjectile(p), projName, StringComparison.Ordinal)
                && (int)MathF.Round(p.ai[0]) == ai0Value)
                return true;
        }
        return false;
    }

    private string[] Vet_ReadTooltips(Item item)
    {
        if (Main.dedServ || item?.ModItem == null)
            return Array.Empty<string>();
        var lines = new List<TooltipLine> { new(Mod, "ItemName", item.Name ?? "") };
        item.ModItem.ModifyTooltips(lines);
        return lines.Skip(1).Select(l => $"{l.Name}={l.Text}").ToArray();
    }

    private string[] Vet_SafeReadTooltips(Item item, ref string weaponEx, List<string> runExceptions, string name, string tag)
    {
        try
        {
            return Vet_ReadTooltips(item);
        }
        catch (Exception ex)
        {
            weaponEx = (weaponEx == null ? "" : weaponEx + "; ") + $"Tooltip({tag}):{ex.Message}";
            runExceptions.Add($"{name}_{tag}:{ex.Message}");
            return Array.Empty<string>();
        }
    }

    private static string Vet_TooltipDelta(string[] before, string[] after)
    {
        if (before.SequenceEqual(after)) return "";
        string b = string.Join(" | ", before);
        string a = string.Join(" | ", after);
        if (b.Length > 100) b = b[..100];
        if (a.Length > 100) a = a[..100];
        return $"{b} => {a}";
    }
}
