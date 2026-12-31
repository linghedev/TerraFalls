using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

internal sealed class SurvivalFightTelemetry
{
    public string BossKey = "";
    public int Channel;
    public int StartTick;
    public int EndTick;
    public int StartHp;
    public int StartMaxHp;
    public int MinHp = int.MaxValue;
    public int MinHpTick = -1;
    public string MinHpPhase = "none";
    public int MaxHpObserved;
    public int EndHp;

    public int HurtCount;
    public int TotalIncomingDamage;
    public int TotalSourceDamage;
    public int MaxSingleIncomingDamage;
    public readonly Dictionary<string, int> IncomingDamageBySource = new(StringComparer.Ordinal);
    public readonly Dictionary<string, int> IncomingHitsBySource = new(StringComparer.Ordinal);
    public readonly List<object> HurtSamples = new();

    public int QuickHealCount;
    public int TotalPotionHealing;
    public readonly List<object> QuickHealSamples = new();

    public float MaxOrchardRot;
    public readonly HashSet<string> ObservedDebuffs = new(StringComparer.Ordinal);

    public bool Died;
    public int DeathTick = -1;
    public string DeathPhase = "none";
    public double DeathDamage;
    public string DeathSource = "";
    public string DeathReason = "";

    public void BeginFight(string bossKey, int channel, int startTick, int startHp, int startMaxHp)
    {
        BossKey = bossKey;
        Channel = channel;
        StartTick = startTick;
        EndTick = startTick;
        StartHp = startHp;
        StartMaxHp = startMaxHp;
        MinHp = startHp;
        MinHpTick = startTick;
        MinHpPhase = "Intro";
        MaxHpObserved = startMaxHp;
        EndHp = startHp;

        HurtCount = 0;
        TotalIncomingDamage = 0;
        TotalSourceDamage = 0;
        MaxSingleIncomingDamage = 0;
        IncomingDamageBySource.Clear();
        IncomingHitsBySource.Clear();
        HurtSamples.Clear();

        QuickHealCount = 0;
        TotalPotionHealing = 0;
        QuickHealSamples.Clear();

        MaxOrchardRot = 0f;
        ObservedDebuffs.Clear();

        Died = false;
        DeathTick = -1;
        DeathPhase = "none";
        DeathDamage = 0;
        DeathSource = "";
        DeathReason = "";
    }

    public void SampleVitals(int hp, int maxHp, int tick, string phase)
    {
        if (maxHp > MaxHpObserved)
            MaxHpObserved = maxHp;

        int clampedHp = Math.Max(0, hp);
        if (clampedHp < MinHp)
        {
            MinHp = clampedHp;
            MinHpTick = tick;
            MinHpPhase = phase;
        }
    }
}

/// <summary>
/// Strictly opt-in observation &amp; telemetry state for Check.TestLoadout() when Mode == "Survival".
/// Inactive for Mode == "Loadout" and all sibling AtlasCheck suites.
/// Contains ZERO healing, damage mitigation, immunity, debuff-clearing, or resurrection cheats.
/// </summary>
internal static class SurvivalRuntime
{
    public static bool Active;
    public static bool InFight;
    public static bool AnyDeath;
    public static bool AbortedOnDeath;
    public static string AbortReason = "";

    public static int TotalIncomingDamageAllFights;
    public static int TotalHurtCountAllFights;
    public static int TotalPotionsUsedAllFights;
    public static int GlobalMinHp = int.MaxValue;
    public static string GlobalMinHpBoss = "none";

    public static readonly SurvivalFightTelemetry Fight = new();
    public static readonly List<object> PerFightSummaries = new();

    // Cached public ModProjectile type IDs for zero-allocation hazard scanning
    public static int ProjBrassDeflectable;
    public static int ProjBrassChain;
    public static int ProjBrassSkySword;
    public static int ProjBrassSlag;
    public static int ProjOrchardHazard;
    public static int ProjRefractionFoldedLance;
    public static int ProjRefractionSkyLance;
    public static int ProjRefractionMirrorSlash;
    public static int ProjRefractionNegSweep;
    public static int ProjVelvetTrace;
    public static int ProjVelvetPulseWave;
    public static int ProjVelvetOrganPipe;
    public static int ProjVelvetSunder;
    public static int ProjVelvetRoseBeam;
    public static int ProjVelvetCrescent;

    public static void BeginSession()
    {
        Active = true;
        InFight = false;
        AnyDeath = false;
        AbortedOnDeath = false;
        AbortReason = "";
        TotalIncomingDamageAllFights = 0;
        TotalHurtCountAllFights = 0;
        TotalPotionsUsedAllFights = 0;
        GlobalMinHp = int.MaxValue;
        GlobalMinHpBoss = "none";
        PerFightSummaries.Clear();
        CacheProjectileTypes();
    }

    public static void EndSession()
    {
        Active = false;
        InFight = false;
    }

    private static void CacheProjectileTypes()
    {
        ProjBrassDeflectable = ModContent.ProjectileType<BrassDeflectableProj>();
        ProjBrassChain = ModContent.ProjectileType<BrassChainProj>();
        ProjBrassSkySword = ModContent.ProjectileType<BrassSkySwordProj>();
        ProjBrassSlag = ModContent.ProjectileType<BrassSlagProj>();
        ProjOrchardHazard = ModContent.ProjectileType<OrchardHazardProj>();
        ProjRefractionFoldedLance = ModContent.ProjectileType<RefractionFoldedLanceProj>();
        ProjRefractionSkyLance = ModContent.ProjectileType<RefractionSkyLanceProj>();
        ProjRefractionMirrorSlash = ModContent.ProjectileType<RefractionMirrorSlashProj>();
        ProjRefractionNegSweep = ModContent.ProjectileType<RefractionNegSweepProj>();
        ProjVelvetTrace = ModContent.ProjectileType<VelvetTraceProj>();
        ProjVelvetPulseWave = ModContent.ProjectileType<VelvetPulseWaveProj>();
        ProjVelvetOrganPipe = ModContent.ProjectileType<VelvetOrganPipeProj>();
        ProjVelvetSunder = ModContent.ProjectileType<VelvetSunderProj>();
        ProjVelvetRoseBeam = ModContent.ProjectileType<VelvetRoseBeamProj>();
        ProjVelvetCrescent = ModContent.ProjectileType<VelvetCrescentProj>();
    }

    public static string DescribeDamageSource(PlayerDeathReason src)
    {
        if (src == null) return "Unknown";

        int projType = src.SourceProjectileType;
        if (projType > 0)
        {
            var mp = ModContent.GetModProjectile(projType);
            if (mp != null) return "Proj:" + mp.Name;
            if (projType < ProjectileID.Count) return "Proj:" + ProjectileID.Search.GetName(projType);
            return "Proj:" + projType;
        }

        int npcIdx = src.SourceNPCIndex;
        if ((uint)npcIdx < Main.maxNPCs && Main.npc[npcIdx] is { } npc && npc.type > 0)
            return "NPC:" + LoadoutLabRuntime.DescribeNpc(npc);

        if (src.CustomReason != null) return "Custom";

        if (src.SourceOtherIndex >= 0)
            return "Other:" + src.SourceOtherIndex;

        return "Unknown";
    }
}

/// <summary>
/// Strictly observation-only ModPlayer hooks for Mode == "Survival".
/// Never modifies damage, HP, mana, buffs, immunity, or PreKill!
/// </summary>
public sealed class SurvivalLabPlayerHooks : ModPlayer
{
    public override void OnHurt(Player.HurtInfo info)
    {
        if (!SurvivalRuntime.Active || !SurvivalRuntime.InFight || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            var sf = SurvivalRuntime.Fight;
            int dmg = Math.Max(0, info.Damage);
            int srcDmg = Math.Max(0, info.SourceDamage);
            string phase = LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? "none";
            string source = SurvivalRuntime.DescribeDamageSource(info.DamageSource);

            sf.HurtCount++;
            sf.TotalIncomingDamage += dmg;
            sf.TotalSourceDamage += srcDmg;
            if (dmg > sf.MaxSingleIncomingDamage)
                sf.MaxSingleIncomingDamage = dmg;

            sf.IncomingDamageBySource[source] = sf.IncomingDamageBySource.GetValueOrDefault(source) + dmg;
            sf.IncomingHitsBySource[source] = sf.IncomingHitsBySource.GetValueOrDefault(source) + 1;
            // Sample actual remaining life in PostHurt/Kill. Do not infer it from raw damage.

            if (sf.HurtSamples.Count < 48)
            {
                sf.HurtSamples.Add(new
                {
                    tick = LoadoutLabRuntime.CurrentTick,
                    phase,
                    damage = dmg,
                    sourceDamage = srcDmg,
                    hpAtHurt = Player.statLife,
                    source,
                    dodgeable = info.Dodgeable
                });
            }
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("SurvivalOnHurt", ex);
        }
    }

    public override void PostHurt(Player.HurtInfo info)
    {
        if (!SurvivalRuntime.Active || !SurvivalRuntime.InFight || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            string phase = LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? "none";
            SurvivalRuntime.Fight.SampleVitals(Player.statLife, Player.statLifeMax2, LoadoutLabRuntime.CurrentTick, phase);
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("SurvivalPostHurt", ex);
        }
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        if (!SurvivalRuntime.Active || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            var sf = SurvivalRuntime.Fight;
            string phase = LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? "none";
            sf.Died = true;
            sf.DeathTick = LoadoutLabRuntime.CurrentTick;
            sf.DeathPhase = phase;
            sf.DeathDamage = damage;
            sf.DeathSource = SurvivalRuntime.DescribeDamageSource(damageSource);
            sf.DeathReason = damageSource?.GetDeathText(Player.name)?.ToString() ?? "Unknown death reason";
            sf.SampleVitals(0, Player.statLifeMax2, LoadoutLabRuntime.CurrentTick, phase);

            SurvivalRuntime.AnyDeath = true;
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("SurvivalKill", ex);
        }
    }

    public override void PostUpdate()
    {
        if (!SurvivalRuntime.Active || !SurvivalRuntime.InFight || Player.whoAmI != Main.myPlayer)
            return;

        try
        {
            var sf = SurvivalRuntime.Fight;
            string phase = LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? "none";
            sf.SampleVitals(Player.dead ? 0 : Player.statLife, Player.statLifeMax2, LoadoutLabRuntime.CurrentTick, phase);

            // Purely observational debuff and Orchard Rot tracking (never clears any debuff)
            for (int i = 0; i < Player.MaxBuffs; i++)
            {
                int bt = Player.buffType[i];
                if (bt > 0 && Player.buffTime[i] > 0 && Main.debuff[bt])
                {
                    string name = Lang.GetBuffName(bt);
                    if (!string.IsNullOrEmpty(name))
                        sf.ObservedDebuffs.Add(name);
                }
            }

            if (sf.BossKey == "orchard")
            {
                float rot = Player.GetModPlayer<OrchardPlayer>().Rot;
                if (rot > sf.MaxOrchardRot)
                    sf.MaxOrchardRot = rot;
            }
        }
        catch (Exception ex)
        {
            LoadoutLabRuntime.RecordHookException("SurvivalPostUpdate", ex);
        }
    }
}

public sealed partial class Check : ModSystem
{
    // Legal vanilla pre-avatar endgame Ranged/Survival 5-accessory loadout (zero bonus non-weapon projectiles):
    // - ReconScope (+10% ranged dmg, +10% crit)
    // - SniperScope (+10% ranged dmg, +10% crit)
    // - CelestialShell (+4 def, +10% dmg, +2% crit, +1 HP/s life regen)
    // - FrozenShield (+6 def, knockback immunity, Ice Barrier 25% DR below 50% HP)
    // - CrossNecklace (extended post-hit immunity frames after real hits)
    private static readonly int[] SurvivalAccessoryIds =
    [
        ItemID.ReconScope,
        ItemID.SniperScope,
        ItemID.CelestialShell,
        ItemID.FrozenShield,
        ItemID.CrossNecklace
    ];

    // Conventional vanilla pre-fight combat potions & food consumed via normal Player.QuickBuff()
    private static readonly int[] SurvivalBuffPotionIds =
    [
        ItemID.IronskinPotion,
        ItemID.RegenerationPotion,
        ItemID.EndurancePotion,
        ItemID.LifeforcePotion,
        ItemID.SwiftnessPotion,
        ItemID.WrathPotion,
        ItemID.RagePotion,
        ItemID.AmmoReservationPotion,
        ItemID.SeafoodDinner
    ];

    private const int SurvivalHealPotionItemType = ItemID.SuperHealingPotion; // Post-Lunar vanilla healing potion (200 HP, 60s Potion Sickness)
    private const float SurvivalHealThresholdRatio = 0.62f; // Trigger QuickHeal when HP <= 62% max HP (~386/624)
    private const float SurvivalMaxStepX = 11.5f; // Bounded scripted horizontal speed (normal endgame boots/swiftness/WellFed3 speed)
    private const float SurvivalMaxStepY = 9.5f;  // Bounded scripted vertical speed (normal Deathwatch Jump Jets speed)
    private const int SurvivalMaxInitialRestTicks = 900;  // <= 15s natural regen top-off after Lifeforce Potion
    private const int SurvivalMaxBetweenFightRestTicks = 3600; // <= 60s bounded natural regen + Potion Sickness cooldown between fights

    private bool IsSurvivalMode => string.Equals(Mode, "Survival", StringComparison.Ordinal);

    private string LoadoutStillName(string suffix) => (IsSurvivalMode ? "survival_" : "loadout_") + suffix;

    private static string SurvivalBossKeyForIndex(int idx) => idx switch
    {
        0 => "brass",
        1 => "orchard",
        2 => "refraction",
        3 => "velvet",
        _ => "unknown"
    };

    private static string[] SurvivalAidsDisclosure =>
    [
        "Isolated flat OpenField() arena in disposable SP save (natural hostile spawns disabled)",
        "Seeded legal prior-tier gear (Deathwatch armor, SealWeapon55/57, Luminite Bullets, 5 vanilla accessories) and conventional vanilla potions",
        "Disclosed prerequisite gate flags via DivineEnsurePrereqBit / DivineEnsureChapterA",
        "Bounded scripted movement/dodging (<=11.5 px/t horizontal, <=9.5 px/t vertical; no combat teleports)",
        "Pre-fight conventional buff consumption via Player.QuickBuff() and in-combat normal healing via Player.QuickHeal() at <=62% max HP",
        "Bounded natural rest/regeneration between fights (logged via survival_between_fights_rest; no direct HP/MP/debuff writes)",
        "ZERO per-tick HP/MP restoration, ZERO PreKill death guard, ZERO artificial damage reduction, ZERO debuff clearing, ZERO forced immunity, ZERO resurrection, ZERO internal damage cheats"
    ];

    private void SurvivalStockConsumables()
    {
        Gear(40, SurvivalHealPotionItemType, 30);
        for (int i = 0; i < SurvivalBuffPotionIds.Length; i++)
            Gear(30 + i, SurvivalBuffPotionIds[i], 20);
    }

    private int SurvivalCountItem(int itemType)
    {
        int total = 0;
        for (int i = 0; i < P.inventory.Length; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == itemType)
                total += it.stack;
        }
        return total;
    }

    private string[] SurvivalGetActiveBuffNames()
    {
        var list = new List<string>();
        for (int i = 0; i < Player.MaxBuffs; i++)
        {
            int bt = P.buffType[i];
            if (bt > 0 && P.buffTime[i] > 0)
            {
                string name = Lang.GetBuffName(bt);
                list.Add(string.IsNullOrEmpty(name) ? $"Buff{bt}" : name);
            }
        }
        return list.ToArray();
    }

    private void SurvivalLogStart(Vector2 field, int startIdx, int endIdx)
    {
        Log("survival_start", new
        {
            mode = Mode,
            startIdx,
            endIdx,
            initialHp = P.statLife,
            initialMaxHp = P.statLifeMax2,
            initialMana = P.statMana,
            initialMaxMana = P.statManaMax2,
            healPotion = Lang.GetItemNameValue(SurvivalHealPotionItemType),
            healThresholdRatio = SurvivalHealThresholdRatio,
            maxStepX = SurvivalMaxStepX,
            maxStepY = SurvivalMaxStepY,
            maxBetweenFightRestSec = SurvivalMaxBetweenFightRestTicks / 60,
            fieldX = MathF.Round(field.X, 1),
            fieldY = MathF.Round(field.Y, 1),
            aids = SurvivalAidsDisclosure
        });
    }

    private IEnumerable<int> SurvivalPrepareInitial(Vector2 field)
    {
        LoadoutLabRuntime.SetNeutral();
        Move(field);
        for (int i = 0; i < 4; i++) yield return 1;

        int hpBeforeBuff = P.statLife;
        int maxHpBeforeBuff = P.statLifeMax2;
        P.QuickBuff();
        for (int i = 0; i < 4; i++) yield return 1;

        // Allow natural standing life regeneration (bounded <= 15s) to top off after Lifeforce Potion raises max HP (500 -> ~624).
        int restTicks = 0;
        int hpAfterBuff = P.statLife;
        while (restTicks < SurvivalMaxInitialRestTicks && !P.dead && P.statLife < P.statLifeMax2)
        {
            restTicks++;
            yield return 1;
        }

        string[] buffs = SurvivalGetActiveBuffNames();
        int healPotions = SurvivalCountItem(SurvivalHealPotionItemType);
        bool runtimeClean = !P.dead && P.statLife > 0 && P.statLifeMax2 >= 500
            && healPotions >= 10 && buffs.Length >= 5 && Conquest.Clean(P);

        Checkpoint("survival_runtime_clean", runtimeClean,
            $"hp={P.statLife}/{P.statLifeMax2} mana={P.statMana}/{P.statManaMax2} potions={healPotions} buffs={buffs.Length} initialRegenTicks={restTicks}");

        Log("survival_prefight_prep", new
        {
            bossKey = "initial",
            hpBeforeBuff,
            maxHpBeforeBuff,
            hpAfterBuff,
            hpReady = P.statLife,
            maxHpReady = P.statLifeMax2,
            manaReady = P.statMana,
            maxManaReady = P.statManaMax2,
            defense = P.statDefense,
            endurance = MathF.Round(P.endurance, 3),
            healPotions,
            potionDelay = P.potionDelay,
            restTicks,
            activeBuffs = buffs
        });
    }

    private IEnumerable<int> SurvivalPreparePreFight(Vector2 field, string bossKey)
    {
        LoadoutLabRuntime.SetNeutral();
        SurvivalStockConsumables();
        for (int i = 0; i < 2; i++) yield return 1;

        int hpBefore = P.statLife;
        P.QuickBuff();
        for (int i = 0; i < 3; i++) yield return 1;

        Log("survival_prefight_prep", new
        {
            bossKey,
            hpBefore,
            hpReady = P.statLife,
            maxHpReady = P.statLifeMax2,
            manaReady = P.statMana,
            maxManaReady = P.statManaMax2,
            defense = P.statDefense,
            endurance = MathF.Round(P.endurance, 3),
            healPotions = SurvivalCountItem(SurvivalHealPotionItemType),
            potionDelay = P.potionDelay,
            activeBuffs = SurvivalGetActiveBuffNames()
        });
    }

    /// <summary>
    /// Bounded natural between-fight recovery (standing still on OpenField so normal life regen
    /// and Potion Sickness tick down naturally without ever writing HP/MP/debuff state directly).
    /// Clearly logged as survival_between_fights_rest.
    /// </summary>
    private IEnumerable<int> SurvivalRestBetweenFights(Vector2 field, string afterBoss, string beforeBoss)
    {
        LoadoutLabRuntime.SetNeutral();
        Move(field);
        ClearFoes();

        int hpBefore = P.statLife;
        int delayBefore = P.potionDelay;
        int restTicks = 0;
        int quickHealsUsed = 0;

        while (restTicks < SurvivalMaxBetweenFightRestTicks && !P.dead
            && (P.statLife < P.statLifeMax2 || P.potionDelay > 0))
        {
            // Only use normal QuickHeal during rest if HP is below 50% and Potion Sickness is already 0,
            // otherwise let natural regen + Potion Sickness finish cleanly.
            if (P.potionDelay == 0 && P.statLife < (int)(P.statLifeMax2 * 0.50f) && restTicks < SurvivalMaxBetweenFightRestTicks - 600)
            {
                int before = P.statLife;
                P.QuickHeal();
                if (P.statLife > before)
                    quickHealsUsed++;
            }

            restTicks++;
            yield return 1;
        }

        Log("survival_between_fights_rest", new
        {
            afterBoss,
            beforeBoss,
            restTicks,
            restSec = MathF.Round(restTicks / 60f, 2),
            hpBefore,
            hpAfter = P.statLife,
            maxHp = P.statLifeMax2,
            potionDelayBefore = delayBefore,
            potionDelayAfter = P.potionDelay,
            quickHealsUsed,
            method = "Natural standing life regeneration & Potion Sickness decay (no direct HP/MP/buff edits)"
        });
    }

    private void SurvivalBeginFight(string bossKey, int channel)
    {
        SurvivalRuntime.Fight.BeginFight(bossKey, channel, Tick, P.statLife, P.statLifeMax2);
        SurvivalRuntime.InFight = true;
    }

    private void SurvivalTickObserve(string bossKey)
    {
        string phase = LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? "none";
        SurvivalRuntime.Fight.SampleVitals(P.dead ? 0 : P.statLife, P.statLifeMax2, Tick, phase);
    }

    private bool SurvivalCheckDeath(string bossKey, int channel, NPC boss, string stageLabel)
    {
        var sf = SurvivalRuntime.Fight;
        if (!P.dead && !sf.Died)
            return false;

        if (!sf.Died)
        {
            sf.Died = true;
            sf.DeathTick = Tick;
            sf.DeathPhase = LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? stageLabel;
            sf.DeathSource = "ObservedPlayerDead";
            sf.DeathReason = "Player entered dead state";
            sf.SampleVitals(0, P.statLifeMax2, Tick, sf.DeathPhase);
            SurvivalRuntime.AnyDeath = true;
        }

        return true;
    }

    private void SurvivalTryQuickHeal(string bossKey)
    {
        if (P.dead || P.potionDelay > 0 || P.statLife <= 0)
            return;

        int threshold = (int)(P.statLifeMax2 * SurvivalHealThresholdRatio);
        if (P.statLife > threshold)
            return;

        int potionsBefore = SurvivalCountItem(SurvivalHealPotionItemType);
        if (potionsBefore <= 0)
            return;

        int hpBefore = P.statLife;
        P.QuickHeal();
        int potionsAfter = SurvivalCountItem(SurvivalHealPotionItemType);
        int hpAfter = P.statLife;

        if (potionsAfter < potionsBefore || hpAfter > hpBefore)
        {
            var sf = SurvivalRuntime.Fight;
            int restored = Math.Max(0, hpAfter - hpBefore);
            string phase = LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? "none";
            string potionName = Lang.GetItemNameValue(SurvivalHealPotionItemType);

            sf.QuickHealCount++;
            sf.TotalPotionHealing += restored;
            var sample = new
            {
                tick = Tick,
                phase,
                hpBefore,
                hpAfter,
                restored,
                potionName,
                potionsLeft = potionsAfter,
                potionDelay = P.potionDelay
            };
            sf.QuickHealSamples.Add(sample);
            Log("survival_quick_heal", new
            {
                bossKey,
                tick = Tick,
                phase,
                hpBefore,
                hpAfter,
                restored,
                potionName,
                potionsLeft = potionsAfter,
                potionDelay = P.potionDelay
            });
        }
    }

    private void SurvivalFinishFight(string bossKey, bool timedOut, bool wonNow, bool hasRelic)
    {
        SurvivalRuntime.InFight = false;
        var sf = SurvivalRuntime.Fight;
        sf.EndTick = Tick;
        sf.EndHp = P.dead ? 0 : P.statLife;
        sf.SampleVitals(sf.EndHp, P.statLifeMax2, Tick, LoadoutLabRuntime.Fight.CurrentPhase?.Name ?? "End");

        bool survived = !sf.Died && !P.dead;
        SurvivalRuntime.TotalIncomingDamageAllFights += sf.TotalIncomingDamage;
        SurvivalRuntime.TotalHurtCountAllFights += sf.HurtCount;
        SurvivalRuntime.TotalPotionsUsedAllFights += sf.QuickHealCount;
        if (sf.MinHp < SurvivalRuntime.GlobalMinHp)
        {
            SurvivalRuntime.GlobalMinHp = sf.MinHp;
            SurvivalRuntime.GlobalMinHpBoss = bossKey;
        }

        string detail = survived
            ? $"survived=True minHp={sf.MinHp}/{sf.MaxHpObserved} (phase={sf.MinHpPhase}) endHp={sf.EndHp} " +
              $"hits={sf.HurtCount} incomingDmg={sf.TotalIncomingDamage} maxHit={sf.MaxSingleIncomingDamage} " +
              $"potions={sf.QuickHealCount} (heal={sf.TotalPotionHealing})" +
              (bossKey == "orchard" ? $" maxRot={sf.MaxOrchardRot:0.0}" : "")
            : $"DIED in {sf.DeathPhase} at tick {sf.DeathTick}: damage={sf.DeathDamage:0} source={sf.DeathSource} reason=\"{sf.DeathReason}\" " +
              $"hits={sf.HurtCount} incomingDmg={sf.TotalIncomingDamage} potions={sf.QuickHealCount}";

        Checkpoint($"survival_{bossKey}_survived", survived, detail);

        var summary = new
        {
            bossKey,
            channel = sf.Channel,
            survived,
            timedOut,
            wonNow,
            hasRelic,
            startHp = sf.StartHp,
            startMaxHp = sf.StartMaxHp,
            minHp = sf.MinHp,
            minHpPct = sf.MaxHpObserved > 0 ? MathF.Round(100f * sf.MinHp / sf.MaxHpObserved, 1) : 0f,
            minHpTick = sf.MinHpTick,
            minHpPhase = sf.MinHpPhase,
            maxHpObserved = sf.MaxHpObserved,
            endHp = sf.EndHp,
            hurtCount = sf.HurtCount,
            totalIncomingDamage = sf.TotalIncomingDamage,
            totalSourceDamage = sf.TotalSourceDamage,
            maxSingleIncomingDamage = sf.MaxSingleIncomingDamage,
            incomingDamageBySource = sf.IncomingDamageBySource.ToDictionary(kv => kv.Key, kv => kv.Value),
            incomingHitsBySource = sf.IncomingHitsBySource.ToDictionary(kv => kv.Key, kv => kv.Value),
            hurtSamples = sf.HurtSamples.ToArray(),
            quickHealCount = sf.QuickHealCount,
            totalPotionHealing = sf.TotalPotionHealing,
            quickHealSamples = sf.QuickHealSamples.ToArray(),
            potionsRemaining = SurvivalCountItem(SurvivalHealPotionItemType),
            maxOrchardRot = MathF.Round(sf.MaxOrchardRot, 1),
            observedDebuffs = sf.ObservedDebuffs.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
            death = sf.Died
                ? new
                {
                    tick = sf.DeathTick,
                    phase = sf.DeathPhase,
                    damage = sf.DeathDamage,
                    source = sf.DeathSource,
                    reason = sf.DeathReason
                }
                : null
        };

        SurvivalRuntime.PerFightSummaries.Add(summary);
        Log($"survival_{bossKey}_summary", summary);
    }

    private void SurvivalHandleDeathAbort(string bossKey, int channel, NPC boss, int ammoSpent)
    {
        LoadoutLabRuntime.SetNeutral();
        var sf = SurvivalRuntime.Fight;
        var f = LoadoutLabRuntime.Fight;
        f.CloseCurrentPhase(Tick, boss?.life ?? 0);

        SurvivalRuntime.AnyDeath = true;
        SurvivalRuntime.AbortedOnDeath = true;
        SurvivalRuntime.AbortReason =
            $"Player died vs {bossKey} in {sf.DeathPhase} (tick {sf.DeathTick}): dmg={sf.DeathDamage:0} source={sf.DeathSource} reason=\"{sf.DeathReason}\" " +
            $"bossHp={boss?.life ?? -1}/{boss?.lifeMax ?? f.BossLifeMax}";

        Still($"survival_{bossKey}_death");
        Log("survival_death", new
        {
            bossKey,
            channel,
            tick = sf.DeathTick,
            phase = sf.DeathPhase,
            deathDamage = sf.DeathDamage,
            deathSource = sf.DeathSource,
            deathReason = sf.DeathReason,
            bossHp = boss?.life ?? -1,
            bossHpMax = boss?.lifeMax ?? f.BossLifeMax,
            bossHpPct = boss != null && boss.lifeMax > 0 ? MathF.Round(100f * boss.life / boss.lifeMax, 1) : -1f,
            hurtCount = sf.HurtCount,
            totalIncomingDamage = sf.TotalIncomingDamage,
            potionsUsed = sf.QuickHealCount,
            potionsRemaining = SurvivalCountItem(SurvivalHealPotionItemType),
            potionDelay = P.potionDelay,
            maxOrchardRot = MathF.Round(sf.MaxOrchardRot, 1),
            observedDebuffs = sf.ObservedDebuffs.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
            recentHurts = sf.HurtSamples.TakeLast(8).ToArray(),
            status = Conquest.Status(channel, P)
        });

        LoadoutLogFightSummary(bossKey, timedOut: false, wonNow: false, hasRelic: false, ammoSpent, leftovers: -1);
        SurvivalFinishFight(bossKey, timedOut: false, wonNow: false, hasRelic: false);
    }

    private void SurvivalLogSuiteComplete()
    {
        bool allSurvived = !SurvivalRuntime.AnyDeath && !SurvivalRuntime.AbortedOnDeath && !P.dead;
        string detail = allSurvived
            ? $"allSurvived=True fights={SurvivalRuntime.PerFightSummaries.Count} globalMinHp={SurvivalRuntime.GlobalMinHp} ({SurvivalRuntime.GlobalMinHpBoss}) " +
              $"totalIncomingDmg={SurvivalRuntime.TotalIncomingDamageAllFights} totalHits={SurvivalRuntime.TotalHurtCountAllFights} totalPotions={SurvivalRuntime.TotalPotionsUsedAllFights}"
            : SurvivalRuntime.AbortReason;

        Checkpoint("survival_all_survived", allSurvived, detail);
        Log("survival_complete", new
        {
            tick = Tick,
            allSurvived,
            abortedOnDeath = SurvivalRuntime.AbortedOnDeath,
            abortReason = SurvivalRuntime.AbortReason,
            fightsRecorded = SurvivalRuntime.PerFightSummaries.Count,
            globalMinHp = SurvivalRuntime.GlobalMinHp == int.MaxValue ? P.statLife : SurvivalRuntime.GlobalMinHp,
            globalMinHpBoss = SurvivalRuntime.GlobalMinHpBoss,
            totalIncomingDamage = SurvivalRuntime.TotalIncomingDamageAllFights,
            totalHurtCount = SurvivalRuntime.TotalHurtCountAllFights,
            totalPotionsUsed = SurvivalRuntime.TotalPotionsUsedAllFights,
            wonBrass = Conquest.Won(8),
            wonOrchard = Conquest.Won(9),
            wonRefraction = Conquest.Won(10),
            wonVelvet = Conquest.Won(11),
            perFight = SurvivalRuntime.PerFightSummaries.ToArray()
        });
    }

    // =========================================================================
    // Bounded Scripted Movement & Hazard Evasion Engine (Zero Teleports)
    // =========================================================================

    private void SurvivalStepToward(Vector2 targetFeet, Vector2 arenaCenter, float floorY)
    {
        float clampedX = MathHelper.Clamp(targetFeet.X, arenaCenter.X - 740f, arenaCenter.X + 740f);
        float clampedY = MathHelper.Clamp(targetFeet.Y, floorY - 210f, floorY);
        Vector2 clampedTarget = new(clampedX, clampedY);

        Vector2 cur = P.Bottom;
        Vector2 delta = clampedTarget - cur;
        float stepX = MathHelper.Clamp(delta.X, -SurvivalMaxStepX, SurvivalMaxStepX);
        float stepY = MathHelper.Clamp(delta.Y, -SurvivalMaxStepY, SurvivalMaxStepY);

        Vector2 nextFeet = new(
            MathHelper.Clamp(cur.X + stepX, arenaCenter.X - 760f, arenaCenter.X + 760f),
            MathHelper.Clamp(cur.Y + stepY, floorY - 215f, floorY));

        P.Bottom = nextFeet;
        P.velocity = Vector2.Zero;
        P.fallStart = (int)(P.position.Y / 16f);
    }

    private void SurvivalDodgeAndStep(
        Vector2 anchorFeet,
        Vector2 arenaCenter,
        float floorY,
        NPC boss,
        float clampRadiusFromAnchor = 0f,
        float clampXHalfWidth = 0f,
        bool inNegativeSpace = false,
        bool inVelvetAlcove = false)
    {
        float xSpan = clampXHalfWidth > 0f ? clampXHalfWidth : clampRadiusFromAnchor > 0f ? clampRadiusFromAnchor : 220f;
        float step1 = MathF.Min(64f, xSpan * 0.48f);
        float step2 = MathF.Min(128f, xSpan * 0.85f);
        float step3 = MathF.Min(196f, xSpan);

        ReadOnlySpan<float> dxOptions = [0f, -step1, step1, -step2, step2, -step3, step3];
        ReadOnlySpan<float> dyOptions = [0f, -86f, -152f];

        Vector2 bestFeet = SurvivalConstrainCandidate(anchorFeet, anchorFeet, arenaCenter, floorY, clampRadiusFromAnchor, clampXHalfWidth);
        float bestScore = SurvivalEvaluateDanger(bestFeet, anchorFeet, floorY, boss, inNegativeSpace, inVelvetAlcove);

        // Also consider holding current position to prevent unnecessary jitter
        Vector2 curCand = SurvivalConstrainCandidate(P.Bottom, anchorFeet, arenaCenter, floorY, clampRadiusFromAnchor, clampXHalfWidth);
        float curScore = SurvivalEvaluateDanger(curCand, anchorFeet, floorY, boss, inNegativeSpace, inVelvetAlcove);
        if (curScore < bestScore)
        {
            bestScore = curScore;
            bestFeet = curCand;
        }

        // Evaluate candidate grid around anchor
        for (int iy = 0; iy < dyOptions.Length; iy++)
        {
            float baseY = anchorFeet.Y + dyOptions[iy];
            for (int ix = 0; ix < dxOptions.Length; ix++)
            {
                Vector2 raw = new(anchorFeet.X + dxOptions[ix], baseY);
                Vector2 cand = SurvivalConstrainCandidate(raw, anchorFeet, arenaCenter, floorY, clampRadiusFromAnchor, clampXHalfWidth);
                float score = SurvivalEvaluateDanger(cand, anchorFeet, floorY, boss, inNegativeSpace, inVelvetAlcove);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestFeet = cand;
                }
            }
        }

        // Explicit safe-gap steering candidates for active VelvetPulseWaveProj rings
        if (!inVelvetAlcove)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.type != SurvivalRuntime.ProjVelvetPulseWave || p.ai[2] >= 5f)
                    continue;
                float curR = p.localAI[0];
                float maxR = MathF.Max(180f, p.ai[0]);
                float dist = Vector2.Distance(P.Center, p.Center);
                if (dist < curR - 20f || dist > curR + 210f || curR > maxR)
                    continue;

                float targetR = MathHelper.Clamp(dist, MathF.Max(70f, curR + 28f), maxR + 30f);
                for (int side = 0; side < 2; side++)
                {
                    float gapAng = p.ai[1] + side * MathHelper.Pi;
                    Vector2 gapCenter = p.Center + gapAng.ToRotationVector2() * targetR;
                    Vector2 raw = new(gapCenter.X, gapCenter.Y + P.height * 0.5f);
                    Vector2 cand = SurvivalConstrainCandidate(raw, anchorFeet, arenaCenter, floorY, clampRadiusFromAnchor, clampXHalfWidth);
                    float score = SurvivalEvaluateDanger(cand, anchorFeet, floorY, boss, inNegativeSpace, inVelvetAlcove);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestFeet = cand;
                    }
                }
            }
        }

        SurvivalStepToward(bestFeet, arenaCenter, floorY);
    }

    private Vector2 SurvivalConstrainCandidate(
        Vector2 candFeet,
        Vector2 anchorFeet,
        Vector2 arenaCenter,
        float floorY,
        float clampRadiusFromAnchor,
        float clampXHalfWidth)
    {
        float x = candFeet.X;
        float y = MathHelper.Clamp(candFeet.Y, floorY - 200f, floorY);

        if (clampXHalfWidth > 0f)
            x = MathHelper.Clamp(x, anchorFeet.X - clampXHalfWidth, anchorFeet.X + clampXHalfWidth);

        if (clampRadiusFromAnchor > 0f)
        {
            Vector2 d = new Vector2(x, y) - anchorFeet;
            float lenSq = d.LengthSquared();
            if (lenSq > clampRadiusFromAnchor * clampRadiusFromAnchor)
            {
                d *= clampRadiusFromAnchor / MathF.Sqrt(lenSq);
                x = anchorFeet.X + d.X;
                y = MathHelper.Clamp(anchorFeet.Y + d.Y, floorY - 200f, floorY);
            }
        }

        x = MathHelper.Clamp(x, arenaCenter.X - 720f, arenaCenter.X + 720f);
        return new Vector2(x, y);
    }

    private float SurvivalEvaluateDanger(
        Vector2 candFeet,
        Vector2 anchorFeet,
        float floorY,
        NPC boss,
        bool inNegativeSpace,
        bool inVelvetAlcove)
    {
        Vector2 candCenter = new(candFeet.X, candFeet.Y - P.height * 0.5f);

        // Mild tie-breaker preference for staying near tactical anchor and on ground when safe
        float danger = Vector2.Distance(candFeet, anchorFeet) * 0.005f
            + Vector2.Distance(candFeet, P.Bottom) * 0.002f
            + MathF.Max(0f, floorY - candFeet.Y) * 0.0015f;

        // 1. Boss contact & dash path avoidance
        if (boss != null && boss.active && !boss.dontTakeDamage)
        {
            float bossDist = Vector2.Distance(candCenter, boss.Center);
            if (bossDist < 130f)
                danger += (130f - bossDist) * 7f;

            float spdSq = boss.velocity.LengthSquared();
            if (spdSq > 36f)
            {
                float minDashDist = SurvivalPointToSegmentDistance(candCenter, boss.Center, boss.Center + boss.velocity * 14f);
                if (minDashDist < 96f)
                    danger += (96f - minDashDist) * 20f;
            }
        }

        // 2. Hostile projectile & telegraphed hazard avoidance (strictly public Projectile properties)
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (!p.hostile || p.friendly || p.damage <= 0)
                continue;

            int pt = p.type;
            if (pt == SurvivalRuntime.ProjBrassSkySword)
            {
                int age = (int)p.localAI[0];
                if (age <= 135)
                {
                    float dx = MathF.Abs(candCenter.X - p.Center.X);
                    if (dx < 100f)
                        danger += (100f - dx) * 42f;
                }
            }
            else if (pt == SurvivalRuntime.ProjBrassChain)
            {
                int age = (int)p.localAI[0];
                if (age is >= 4 and <= 60)
                {
                    float dx = MathF.Abs(candCenter.X - p.Center.X);
                    if (dx < 68f)
                        danger += (68f - dx) * 32f;
                }
            }
            else if (pt == SurvivalRuntime.ProjVelvetOrganPipe)
            {
                int localAge = (int)p.localAI[0] - Math.Clamp((int)p.ai[1], 0, 80);
                if (localAge is >= 8 and <= 88)
                {
                    float dx = MathF.Abs(candCenter.X - p.Center.X);
                    if (dx < 72f)
                        danger += (72f - dx) * 38f;
                    if (!inVelvetAlcove && localAge >= 52 && dx < 122f && candCenter.Y > floorY - 68f)
                        danger += 950f;
                }
            }
            else if (pt == SurvivalRuntime.ProjVelvetRoseBeam)
            {
                int localAge = (int)p.localAI[0] - Math.Clamp((int)p.ai[1], 0, 80);
                if (localAge is >= 6 and <= 84)
                {
                    float dx = MathF.Abs(candCenter.X - p.Center.X);
                    if (dx < 68f)
                        danger += (68f - dx) * 38f;
                }
            }
            else if (pt == SurvivalRuntime.ProjVelvetTrace)
            {
                int snapDelay = Math.Clamp((int)p.ai[2], 14, 70);
                int age = (int)p.localAI[0];
                if (age <= snapDelay + 14)
                {
                    Vector2 endPt = new(p.ai[0], p.ai[1]);
                    float d = SurvivalPointToSegmentDistance(candCenter, p.Center, endPt);
                    if (d < 56f)
                        danger += (56f - d) * 36f;
                }
            }
            else if (pt == SurvivalRuntime.ProjVelvetSunder)
            {
                int age = (int)p.localAI[0];
                if (age <= 90)
                {
                    Vector2 dir = p.ai[0].ToRotationVector2();
                    float halfLen = MathF.Max(200f, p.ai[1] * 0.5f);
                    float d = SurvivalPointToSegmentDistance(candCenter, p.Center - dir * halfLen, p.Center + dir * halfLen);
                    if (d < 62f)
                        danger += (62f - d) * 38f;
                }
            }
            else if (pt == SurvivalRuntime.ProjVelvetPulseWave)
            {
                if (p.ai[2] >= 5f || inVelvetAlcove)
                    continue;
                float curR = p.localAI[0];
                float maxR = MathF.Max(180f, p.ai[0]);
                float dist = Vector2.Distance(candCenter, p.Center);
                if (dist >= curR - 22f && dist <= curR + 185f && dist <= maxR + 24f)
                {
                    float ang = (candCenter - p.Center).ToRotation();
                    float gapHalf = Math.Clamp(p.ai[2], 0.28f, 0.95f);
                    if (!SurvivalIsInsideSafeGap(ang, p.ai[1], gapHalf * 0.78f))
                        danger += MathF.Abs(dist - curR) < 72f ? 2200f : 850f;
                }
            }
            else if (pt == SurvivalRuntime.ProjRefractionSkyLance)
            {
                Vector2 dir = p.velocity.SafeNormalize(Vector2.UnitY);
                float d = SurvivalPointToSegmentDistance(candCenter, p.Center - dir * 160f, p.Center + dir * 1100f);
                if (d < 58f)
                    danger += (58f - d) * 34f;
            }
            else if (pt == SurvivalRuntime.ProjRefractionNegSweep)
            {
                if (!inNegativeSpace && !RefractionSystem.Current.State.IsInsideNegativeSpace(candCenter))
                {
                    float dx = MathF.Abs(candCenter.X - p.Center.X);
                    if (dx < 58f)
                        danger += (58f - dx) * 30f;
                }
            }
            else if (pt == SurvivalRuntime.ProjOrchardHazard && (int)p.ai[0] == (int)OrchardHazardKind.MirePool)
            {
                if (MathF.Abs(candCenter.X - p.Center.X) < 58f && candFeet.Y > floorY - 34f)
                    danger += 1500f;
            }
            else if (pt == SurvivalRuntime.ProjBrassDeflectable)
            {
                if (p.ai[2] < 1f)
                {
                    float d = SurvivalPointToSegmentDistance(candCenter, p.Center, p.Center + p.velocity * 24f);
                    if (d < 58f)
                        danger += (58f - d) * 26f;
                }
            }
            else
            {
                // Standard moving hostile projectiles (BrassSlag, Orchard Stinger/GlassShard/Spore/Sap,
                // RefractionFoldedLance, RefractionMirrorSlash, VelvetCrescent, etc.)
                float d = SurvivalPointToSegmentDistance(candCenter, p.Center, p.Center + p.velocity * 24f);
                if (d < 54f)
                    danger += (54f - d) * 26f;

                if (pt == SurvivalRuntime.ProjRefractionFoldedLance)
                {
                    int age = (int)p.localAI[0];
                    int foldTick = Math.Max(12, (int)p.ai[1]);
                    if (age < foldTick + 11 && p.velocity.LengthSquared() > 1f)
                    {
                        float rem = MathF.Max(0f, foldTick - age);
                        Vector2 vertex = p.Center + p.velocity * rem;
                        Vector2 exitDir = p.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(p.ai[2]);
                        float dFold = SurvivalPointToSegmentDistance(candCenter, vertex, vertex + exitDir * 380f);
                        if (dFold < 50f)
                            danger += (50f - dFold) * 18f;
                    }
                }
            }
        }

        return danger;
    }

    private static float SurvivalPointToSegmentDistance(Vector2 pt, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 0.0001f)
            return Vector2.Distance(pt, a);
        float t = MathHelper.Clamp(Vector2.Dot(pt - a, ab) / lenSq, 0f, 1f);
        return Vector2.Distance(pt, a + ab * t);
    }

    private static float SurvivalAngleDiff(float a, float b)
    {
        float d = MathHelper.WrapAngle(a - b);
        return MathF.Abs(d);
    }

    private static bool SurvivalIsInsideSafeGap(float angle, float gapCenter, float gapHalfWidth) =>
        SurvivalAngleDiff(angle, gapCenter) <= gapHalfWidth
        || SurvivalAngleDiff(angle, gapCenter + MathHelper.Pi) <= gapHalfWidth;

    private static bool SurvivalHasProjectileNearX(int projType, float x, float halfWidth, int maxLocalAge = int.MaxValue)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.type == projType && (int)p.localAI[0] <= maxLocalAge && MathF.Abs(p.Center.X - x) <= halfWidth)
                return true;
        }
        return false;
    }

    // =========================================================================
    // Boss-Specific Survival Steering & Counterplay Adaptation
    // =========================================================================

    private void SurvivalSteerBrass(
        int stage, int stageTick, Vector2 center, NPC boss, float floorY,
        ref bool focusTriggered, ref int focusCd)
    {
        const int ch = DivineChannelBrass;

        // Reactive Action 1 Iron Clash Focus against approaching Golden-Sign Deflectable strikes
        if (stage is 1 or 2 or 3 or 4)
        {
            var bp = P.GetModPlayer<BrassPlayer>();
            bool deflectableNear = false;
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.type == SurvivalRuntime.ProjBrassDeflectable && p.ai[2] < 1f
                    && p.Center.DistanceSQ(P.Center) <= 108f * 108f)
                {
                    deflectableNear = true;
                    break;
                }
            }

            bool wantInitialFocus = stage == 1 && !focusTriggered && stageTick >= 100;
            bool wantP3Focus = stage == 3 && !focusTriggered && stageTick >= 240;
            if ((deflectableNear || wantInitialFocus || wantP3Focus) && focusCd == 0 && bp.ClashFocusCooldown == 0)
            {
                Conquest.Send(ch, 1);
                focusCd = 45;
                if (bp.IsClashFocusActive)
                    focusTriggered = true;
            }
        }

        switch (stage)
        {
            case 0: // Intro
                SurvivalStepToward(center, center, floorY);
                break;

            case 1: // Phase I Duel: keep ~270px kiting distance and dodge slashes/chains/slag
            {
                float duelX = MathHelper.Clamp(
                    boss.Center.X + (boss.Center.X >= center.X ? -270f : 270f),
                    center.X - 440f, center.X + 440f);
                SurvivalDodgeAndStep(new Vector2(duelX, center.Y), center, floorY, boss);
                break;
            }

            case 12: // Transition -> P2: move toward left Refuge Ward
                SurvivalStepToward(new Vector2(center.X - 310f, center.Y), center, floorY);
                break;

            case 2: // Phase II Shatter: shelter inside Refuge Ward (±84px around center.X ± 310)
            {
                float leftX = center.X - 310f;
                float rightX = center.X + 310f;
                bool leftThreat = SurvivalHasProjectileNearX(SurvivalRuntime.ProjBrassChain, leftX, 75f);
                float refugeX = leftThreat && !SurvivalHasProjectileNearX(SurvivalRuntime.ProjBrassChain, rightX, 75f)
                    ? rightX : leftX;
                SurvivalDodgeAndStep(new Vector2(refugeX, center.Y), center, floorY, boss,
                    clampXHalfWidth: BrassExpedition.RefugeHalfWidth - 16f);
                break;
            }

            case 23: // Transition -> P3
                SurvivalStepToward(new Vector2(center.X - 310f, center.Y), center, floorY);
                break;

            case 3: // Phase III Sky Engine: alternate between Refuge Wards to dodge Giant Sky Sword & Slag Tide
            {
                float leftX = center.X - 310f;
                float rightX = center.X + 310f;
                bool swordNearLeft = SurvivalHasProjectileNearX(SurvivalRuntime.ProjBrassSkySword, leftX, 130f, maxLocalAge: 135);
                bool swordNearRight = SurvivalHasProjectileNearX(SurvivalRuntime.ProjBrassSkySword, rightX, 130f, maxLocalAge: 135);
                float chosenX = swordNearLeft && !swordNearRight ? rightX
                    : swordNearRight && !swordNearLeft ? leftX
                    : MathF.Abs(P.Center.X - rightX) < MathF.Abs(P.Center.X - leftX) ? rightX : leftX;

                // If sky sword directly overlaps chosen refuge, allow stepping clear; otherwise stay inside refuge
                float clampX = (chosenX == leftX ? swordNearLeft : swordNearRight) ? 0f : BrassExpedition.RefugeHalfWidth - 16f;
                SurvivalDodgeAndStep(new Vector2(chosenX, center.Y), center, floorY, boss, clampXHalfWidth: clampX);
                break;
            }

            case 34: // Transition -> P4: stage at Left Allied Banner flank
                SurvivalStepToward(new Vector2(center.X - BrassExpedition.GunlineFlankOffset, center.Y), center, floorY);
                break;

            case 4: // Phase IV Final Stand: rally inside Allied Banner zone (±104px around center.X ± 376)
            {
                float leftFlank = center.X - BrassExpedition.GunlineFlankOffset;
                float rightFlank = center.X + BrassExpedition.GunlineFlankOffset;
                bool swordLeft = SurvivalHasProjectileNearX(SurvivalRuntime.ProjBrassSkySword, leftFlank, 130f, maxLocalAge: 135);
                float flankX = swordLeft && !SurvivalHasProjectileNearX(SurvivalRuntime.ProjBrassSkySword, rightFlank, 130f, maxLocalAge: 135)
                    ? rightFlank : leftFlank;
                SurvivalDodgeAndStep(new Vector2(flankX, center.Y), center, floorY, boss, clampXHalfWidth: 92f);
                break;
            }
        }
    }

    private void SurvivalSteerOrchard(OrchardSystem sys, NPC boss, NPC pod, float floorY, ref bool purgedManual)
    {
        const int ch = DivineChannelOrchard;
        var op = P.GetModPlayer<OrchardPlayer>();

        if (sys.Stage == OrchardStage.Intro || sys.Stage == OrchardStage.Transition)
        {
            SurvivalStepToward(sys.Center, sys.Center, floorY);
            return;
        }

        if (sys.Stage != OrchardStage.Combat)
            return;

        switch (sys.Phase)
        {
            case 1:
            {
                float kiteX = boss != null
                    ? MathHelper.Clamp(boss.Center.X + (boss.Center.X >= sys.Center.X ? -260f : 260f), sys.Center.X - 360f, sys.Center.X + 360f)
                    : sys.Center.X;
                SurvivalDodgeAndStep(new Vector2(kiteX, sys.Center.Y), sys.Center, floorY, boss);
                break;
            }

            case 2:
            {
                Vector2 litBrazier = sys.RightBrazierLit ? sys.RightBrazier : sys.LeftBrazier;
                // Gentle oscillation strictly inside BrazierCleanseRadius (118px: 48 + 56 = 104 < 118)
                // avoids predictive root spikes while continuously cleansing Rot & healing
                float sway = MathF.Sin(sys.Tick * 0.055f) * 48f;
                Vector2 anchor = new(litBrazier.X + sway, litBrazier.Y);
                SurvivalDodgeAndStep(anchor, sys.Center, floorY, boss, clampRadiusFromAnchor: 56f);

                bool wantPurge = sys.PurgeCooldown == 0 && P.Distance(litBrazier - Vector2.UnitY * 24f) <= 155f
                    && (op.Rot >= 22f || P.statLife < (int)(P.statLifeMax2 * 0.80f) || (!purgedManual && sys.Tick >= 120));
                if (wantPurge)
                {
                    Conquest.Send(ch, 1);
                    purgedManual = true;
                }
                break;
            }

            case 3:
            {
                Vector2 litBrazier = sys.LeftBrazierLit ? sys.LeftBrazier : sys.RightBrazier;
                // Strictly inside BrazierCleanseRadius (118px: 48 + 56 = 104 < 118)
                float sway = MathF.Sin(sys.Tick * 0.06f) * 48f;
                Vector2 anchor = new(litBrazier.X + sway, litBrazier.Y);
                SurvivalDodgeAndStep(anchor, sys.Center, floorY, boss, clampRadiusFromAnchor: 56f);

                bool wantPurge = sys.PurgeCooldown == 0 && P.Distance(litBrazier - Vector2.UnitY * 24f) <= 155f
                    && (op.Rot >= 20f || P.statLife < (int)(P.statLifeMax2 * 0.82f));
                if (wantPurge)
                {
                    Conquest.Send(ch, 1);
                    purgedManual = true;
                }
                break;
            }

            default: // Phase 4: Stay near Center / Apothecary Medic sanctuary (MedicCleanseRadius = 148px)
            {
                float sway = MathF.Sin(sys.Tick * 0.06f) * 58f;
                Vector2 anchor = new(sys.Center.X + sway, sys.Center.Y);
                SurvivalDodgeAndStep(anchor, sys.Center, floorY, boss, clampRadiusFromAnchor: 76f);

                bool wantPurge = sys.PurgeCooldown == 0 && P.Distance(sys.Center) <= 200f
                    && (op.Rot >= 18f || P.statLife < (int)(P.statLifeMax2 * 0.85f) || sys.Tick >= 90);
                if (wantPurge)
                {
                    Conquest.Send(ch, 1);
                    purgedManual = true;
                }
                break;
            }
        }
    }

    private void SurvivalSteerRefraction(
        RefractionSnapshot s, NPC boss, float floorY, ref bool sawNegSpace, ref int focusCd)
    {
        const int ch = DivineChannelRefraction;

        if (s.Stage == RefractionStage.Intro || s.TransitionTick > 0)
        {
            SurvivalStepToward(s.Anchor, s.Anchor, floorY);
            return;
        }

        switch (s.Stage)
        {
            case RefractionStage.Phase1:
                SurvivalDodgeAndStep(s.Anchor, s.Anchor, floorY, boss);
                break;

            case RefractionStage.Phase2:
            {
                if (!s.PuzzleInverted && s.KeystonePos != Vector2.Zero)
                {
                    Vector2 safeFeet = DivineCenterToFeet(s.KeystonePos);
                    float safeClamp = MathF.Max(36f, s.SafeRadius - 24f);
                    bool insideNow = s.IsInsideNegativeSpace(P.Center);
                    if (insideNow)
                        sawNegSpace = true;

                    // Once inside Negative Space, micro-dodge within the safe cutout; while en route, step briskly inside
                    if (insideNow)
                        SurvivalDodgeAndStep(safeFeet, s.Anchor, floorY, boss, clampRadiusFromAnchor: safeClamp, inNegativeSpace: true);
                    else
                        SurvivalStepToward(safeFeet, s.Anchor, floorY);

                    if (s.IsInsideNegativeSpace(P.Center))
                        sawNegSpace = true;
                }
                else
                {
                    SurvivalDodgeAndStep(s.Anchor, s.Anchor, floorY, boss);
                }
                break;
            }

            case RefractionStage.Phase3:
            {
                Vector2 prismTarget = s.PrismAnchorA != Vector2.Zero ? s.PrismAnchorA : s.Anchor + new Vector2(-280f, -155f);
                if (s.PrismAnchorB != Vector2.Zero
                    && SurvivalHasProjectileNearX(SurvivalRuntime.ProjRefractionSkyLance, prismTarget.X, 90f)
                    && !SurvivalHasProjectileNearX(SurvivalRuntime.ProjRefractionSkyLance, s.PrismAnchorB.X, 90f))
                {
                    prismTarget = s.PrismAnchorB;
                }

                Vector2 prismFeet = DivineCenterToFeet(prismTarget);
                SurvivalDodgeAndStep(prismFeet, s.Anchor, floorY, boss, clampRadiusFromAnchor: 145f);

                if (s.SkyBeamTick is >= 85 and <= 118 && focusCd == 0 && P.Center.Distance(prismTarget) <= 250f)
                {
                    Conquest.Send(ch, 1);
                    focusCd = 90;
                }
                break;
            }

            case RefractionStage.Phase4:
            {
                if (s.CounterFireTick == 0 && s.AnnihilationTicks > 0 && s.ChargedRelayCount < 3)
                {
                    int targetSlot = s.RelayCharge0 < 100f ? 0 : s.RelayCharge1 < 100f ? 1 : 2;
                    Vector2 pylon = s.GetRelayPos(targetSlot);
                    Vector2 pylonFeet = DivineCenterToFeet(pylon);
                    // Stay inside the 136px pylon charging zone while micro-dodging lances
                    if (P.Center.Distance(pylon) <= 130f)
                        SurvivalDodgeAndStep(pylonFeet, s.Anchor, floorY, boss, clampRadiusFromAnchor: 112f);
                    else
                        SurvivalStepToward(pylonFeet, s.Anchor, floorY);

                    if (focusCd == 0 && P.Center.Distance(pylon) <= 245f)
                    {
                        Conquest.Send(ch, 1);
                        focusCd = 185;
                    }
                }
                else
                {
                    SurvivalDodgeAndStep(s.Anchor, s.Anchor, floorY, boss);
                }
                break;
            }
        }
    }

    private void SurvivalSteerVelvet(
        VelvetSystem sys, NPC boss, int resType, float floorY,
        ref bool alcoveProtected, ref int focusCd)
    {
        const int ch = DivineChannelVelvet;

        switch (sys.Phase)
        {
            case VelvetPhase.Intro:
            case VelvetPhase.ToPhase3:
            case VelvetPhase.ToPhase4:
                SurvivalStepToward(sys.ArenaCenter, sys.ArenaCenter, floorY);
                break;

            case VelvetPhase.ToPhase2:
                SurvivalStepToward(sys.LeftAlcove, sys.ArenaCenter, floorY);
                break;

            case VelvetPhase.Phase1:
                SurvivalDodgeAndStep(sys.ArenaCenter, sys.ArenaCenter, floorY, boss);
                break;

            case VelvetPhase.Phase2:
            {
                bool inAlcove = sys.IsProtectedByAlcove(P.Center);
                if (inAlcove)
                    alcoveProtected = true;

                NPC res = DivineFindByIndexOrType(sys.ResonatorNpcIndex, resType);
                bool surgeThreat = sys.ChoirSurgeCharge >= 200 || SurvivalHasActiveNonTeachingPulseWave();

                if (res != null && !surgeThreat)
                {
                    // Pick the alcove on the resonator's side (within ~250px so Action 1 focus cracks it!)
                    Vector2 nearAlcove = MathF.Abs(res.Center.X - sys.LeftAlcove.X) <= MathF.Abs(res.Center.X - sys.RightAlcove.X)
                        ? sys.LeftAlcove : sys.RightAlcove;
                    Vector2 focusSpot = new(MathHelper.Lerp(nearAlcove.X, res.Center.X, 0.35f), sys.ArenaCenter.Y);
                    SurvivalDodgeAndStep(focusSpot, sys.ArenaCenter, floorY, boss, inVelvetAlcove: inAlcove);

                    if (focusCd == 0 && P.Distance(res.Center) <= 290f)
                    {
                        Conquest.Send(ch, 1);
                        focusCd = 245;
                    }
                }
                else
                {
                    Vector2 alcove = P.Center.DistanceSQ(sys.RightAlcove) < P.Center.DistanceSQ(sys.LeftAlcove)
                        ? sys.RightAlcove : sys.LeftAlcove;
                    if (sys.IsProtectedByAlcove(P.Center))
                        SurvivalDodgeAndStep(alcove, sys.ArenaCenter, floorY, boss, clampXHalfWidth: 52f, inVelvetAlcove: true);
                    else
                        SurvivalStepToward(alcove, sys.ArenaCenter, floorY);
                }

                if (sys.IsProtectedByAlcove(P.Center))
                    alcoveProtected = true;
                break;
            }

            case VelvetPhase.Phase3:
                SurvivalDodgeAndStep(sys.ArenaCenter, sys.ArenaCenter, floorY, boss);
                break;

            case VelvetPhase.Phase4:
            {
                if (sys.AegisActive && sys.BeaconActive)
                {
                    Vector2 beaconFeet = new(sys.BeaconPos.X, sys.ArenaCenter.Y);
                    bool directBeamOnBeacon = SurvivalHasProjectileNearX(SurvivalRuntime.ProjVelvetRoseBeam, sys.BeaconPos.X, 55f);
                    // Stay inside beacon charge circle (112px) unless a vertical rose beam directly strikes center
                    SurvivalDodgeAndStep(beaconFeet, sys.ArenaCenter, floorY, boss,
                        clampRadiusFromAnchor: directBeamOnBeacon ? 165f : 96f);

                    if (focusCd == 0 && P.Distance(sys.BeaconPos) <= 290f)
                    {
                        Conquest.Send(ch, 1);
                        focusCd = 245;
                    }
                }
                else
                {
                    SurvivalDodgeAndStep(sys.ArenaCenter, sys.ArenaCenter, floorY, boss);
                }
                break;
            }
        }
    }

    private static bool SurvivalHasActiveNonTeachingPulseWave()
    {
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.type == SurvivalRuntime.ProjVelvetPulseWave && p.ai[2] < 5f)
                return true;
        }
        return false;
    }
}
