using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Mounts;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Oaths;

internal enum OathGoalKind : byte
{
    PlasmaOrArtKill = 0,       // Dark Angels
    HighSpeedOrDashKill = 1,   // White Scars
    CloseFrostBleedKill = 2,   // Space Wolves
    ShieldIntercept = 3,       // Imperial Fists
    AirborneOrDiveKill = 4,    // Blood Angels
    ToughHealthyKill = 5,      // Iron Hands
    FrontDefenseVictory = 6,   // Ultramarines
    BurningFoeKill = 7,        // Salamanders
    CritOrBlitzKill = 8,       // Raven Guard
    UnscathedStreak = 9,       // Emperor's Children
    SiegeOrIchorKill = 10,     // Iron Warriors
    NightOrTerrorKill = 11,    // Night Lords
    BerserkMeleeKill = 12,     // World Eaters
    ToxicBlightKill = 13,      // Death Guard
    MagicOrKinesisKill = 14,   // Thousand Sons
    SpeartipPoints = 15,       // Sons of Horus
    LitanyOrCurseKill = 16,    // Word Bearers
    LongRangeOrDecoyKill = 17, // Alpha Legion
    CrusaderMeleeKill = 18,    // Black Templars
    ChaosDaemonBanish = 19,    // Grey Knights
    XenosPurge = 20,           // Deathwatch
    WarbandTriumph = 21,       // Black Legion
    PrescienceOrCritKill = 22, // Blood Ravens
    WoundedExecutionKill = 23  // Carcharodons
}

[Flags]
internal enum OathHitFlags : ushort
{
    None = 0,
    Melee = 1 << 0,
    Ranged = 1 << 1,
    Magic = 1 << 2,
    PlasmaWeapon = 1 << 3,
    ImperialMelee = 1 << 4,
    SiegeWeapon = 1 << 5,
    ThrusterAttack = 1 << 6,
    DiveAttack = 1 << 7,
    DoctrineArt = 1 << 8,
    Crit = 1 << 9,
    TargetWounded = 1 << 10,
    PlayerAirborne = 1 << 11,
    PlayerFast = 1 << 12,
    PlayerLowHp = 1 << 13,
    PlayerHighHp = 1 << 14
}

internal sealed class OathDefinition
{
    public LegionId Legion { get; }
    public string Key { get; }
    public OathGoalKind Kind { get; }
    public int Target { get; }
    public bool ResetsOnHurt { get; }

    internal OathDefinition(LegionId legion, string key, OathGoalKind kind, int target, bool resetsOnHurt = false)
    {
        Legion = legion;
        Key = key;
        Kind = kind;
        Target = target;
        ResetsOnHurt = resetsOnHurt;
    }
}

internal static class OathCatalog
{
    internal const int Count = LegionCatalog.Count;

    internal static readonly OathDefinition[] All =
    [
        new(LegionId.DarkAngels, "DarkAngels", OathGoalKind.PlasmaOrArtKill, 12),
        new(LegionId.WhiteScars, "WhiteScars", OathGoalKind.HighSpeedOrDashKill, 14),
        new(LegionId.SpaceWolves, "SpaceWolves", OathGoalKind.CloseFrostBleedKill, 14),
        new(LegionId.ImperialFists, "ImperialFists", OathGoalKind.ShieldIntercept, 15),
        new(LegionId.BloodAngels, "BloodAngels", OathGoalKind.AirborneOrDiveKill, 12),
        new(LegionId.IronHands, "IronHands", OathGoalKind.ToughHealthyKill, 10),
        new(LegionId.Ultramarines, "Ultramarines", OathGoalKind.FrontDefenseVictory, 1),
        new(LegionId.Salamanders, "Salamanders", OathGoalKind.BurningFoeKill, 16),
        new(LegionId.RavenGuard, "RavenGuard", OathGoalKind.CritOrBlitzKill, 14),
        new(LegionId.EmperorsChildren, "EmperorsChildren", OathGoalKind.UnscathedStreak, 10, resetsOnHurt: true),
        new(LegionId.IronWarriors, "IronWarriors", OathGoalKind.SiegeOrIchorKill, 14),
        new(LegionId.NightLords, "NightLords", OathGoalKind.NightOrTerrorKill, 14),
        new(LegionId.WorldEaters, "WorldEaters", OathGoalKind.BerserkMeleeKill, 14),
        new(LegionId.DeathGuard, "DeathGuard", OathGoalKind.ToxicBlightKill, 16),
        new(LegionId.ThousandSons, "ThousandSons", OathGoalKind.MagicOrKinesisKill, 16),
        new(LegionId.SonsOfHorus, "SonsOfHorus", OathGoalKind.SpeartipPoints, 8),
        new(LegionId.WordBearers, "WordBearers", OathGoalKind.LitanyOrCurseKill, 12),
        new(LegionId.AlphaLegion, "AlphaLegion", OathGoalKind.LongRangeOrDecoyKill, 14),
        new(LegionId.BlackTemplars, "BlackTemplars", OathGoalKind.CrusaderMeleeKill, 14),
        new(LegionId.GreyKnights, "GreyKnights", OathGoalKind.ChaosDaemonBanish, 15),
        new(LegionId.Deathwatch, "Deathwatch", OathGoalKind.XenosPurge, 15),
        new(LegionId.BlackLegion, "BlackLegion", OathGoalKind.WarbandTriumph, 2),
        new(LegionId.BloodRavens, "BloodRavens", OathGoalKind.PrescienceOrCritKill, 12),
        new(LegionId.Carcharodons, "Carcharodons", OathGoalKind.WoundedExecutionKill, 14)
    ];

    internal static OathDefinition Get(LegionId id)
    {
        int idx = (int)id;
        return (uint)idx < (uint)All.Length ? All[idx] : All[(int)LegionId.Ultramarines];
    }

    internal static bool IsValid(LegionId id) => (uint)id < (uint)All.Length;
}

internal static class OathValidator
{
    internal static bool IsDebugFlightActive(Player player)
        => Main.netMode == NetmodeID.SinglePlayer && player is { active: true }
            && player.GetModPlayer<DebugProtection>().TestFlight;

    internal static bool IsDebugOrTrialBlocked(Player player)
    {
        if (player == null || !player.active)
            return true;

        var dp = player.GetModPlayer<DoctrinePlayer>();
        if (dp.DebugUnlockAll)
            return true;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (player.GetModPlayer<DebugProtection>().Active)
                return true;
            if (DoctrineTargetFilter.IsProvingGroundActive())
                return true;
            if (Crusade.World != null && Crusade.World.Sandbox)
                return true;
            if (ChapterWorld.World is { Active: true, Scene.Practice: true })
                return true;
            if (player.GetModPlayer<WalkerPilot>() is { Model: not Order.None, Practice: true })
                return true;
            if (IsDebugFlightActive(player))
                return true;
            if (ModContent.GetInstance<DebugPanelSystem>()?.TimeLocked == true)
                return true;
            if (player.GetModPlayer<OathPlayer>().IsDebugAssistBlocked)
                return true;
        }

        return false;
    }

    internal static bool HasActiveArmorForOath(Player player, bool allowDead = false, bool allowRealWalker = false)
    {
        if (player == null || !player.active || player.ghost)
            return false;
        if (!allowDead && player.dead)
            return false;

        var pilot = player.GetModPlayer<WalkerPilot>();
        if (pilot.Model != Order.None)
        {
            if (!allowRealWalker || pilot.Practice)
                return false;
        }
        else if (player.mount.Active && (player.mount.Type == ModContent.MountType<Dreadnought>()
            || player.mount.Type == ModContent.MountType<ImperialKnight>()))
        {
            return false;
        }

        return DoctrineTargetFilter.DetectEquippedSuit(player) != PowerSuit.None;
    }

    internal static bool CanAdvanceOath(Player player, LegionId legion, bool allowDead = false, bool allowRealWalker = false)
    {
        if (!OathCatalog.IsValid(legion))
            return false;
        if (!HasActiveArmorForOath(player, allowDead, allowRealWalker))
            return false;
        if (IsDebugOrTrialBlocked(player))
            return false;

        var dp = player.GetModPlayer<DoctrinePlayer>();
        if (dp.SelectedLegion != legion)
            return false;
        if (!dp.IsPermanentlyUnlocked(legion))
            return false;

        var op = player.GetModPlayer<OathPlayer>();
        return !op.Honored(legion);
    }

    internal static bool CanCountNpc(NPC npc, bool allowDead = true)
    {
        if (npc == null)
            return false;
        if (Main.netMode == NetmodeID.SinglePlayer && ChapterWorld.World is { Active: true, Scene.Practice: true })
            return false;
        if (ArmoryOaths.IsNonCountableMechanicNpc(npc))
            return false;
        if (!DoctrineTargetFilter.CanGrantMastery(npc))
            return false;
        if (!allowDead && (!npc.active || npc.life <= 0))
            return false;

        // Boss-summoned reinforcements/vessels are hazards, not an unlimited farm.
        if (npc.TryGetGlobalNPC<BattleOrigin>(out var origin))
        {
            if (origin.Test || origin.Trial != 0)
                return false;
            if (origin.Master != 0 && !npc.boss)
                return false;
        }

        return true;
    }

    internal static bool HasNearbyValidCombatNpc(Vector2 origin, float radius)
    {
        float rSq = radius * radius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!CanCountNpc(npc, allowDead: false))
                continue;
            if (Vector2.DistanceSquared(origin, npc.Center) <= rSq)
                return true;
        }
        return false;
    }

    internal static bool IsTrapOrTestProjectile(Projectile p)
    {
        if (p == null)
            return true;
        if (p.trap)
            return true;
        if (p.TryGetGlobalProjectile<ShotOrigin>(out var shot) && (shot.Test || shot.Trial != 0))
            return true;

        return p.type is ProjectileID.PoisonDartTrap
            or ProjectileID.VenomDartTrap
            or ProjectileID.SpearTrap
            or ProjectileID.FlamethrowerTrap
            or ProjectileID.FlamesTrap
            or ProjectileID.SpikyBallTrap
            or ProjectileID.GeyserTrap
            or ProjectileID.GasTrap
            or ProjectileID.Boulder
            or ProjectileID.BouncyBoulder
            or ProjectileID.LifeCrystalBoulder
            or ProjectileID.MiniBoulder
            or ProjectileID.RollingCactus
            or ProjectileID.RollingCactusSpike
            or ProjectileID.Explosives;
    }

    internal static bool HasNearbyTestNpc(Vector2 origin, float radius)
    {
        float rSq = radius * radius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.TryGetGlobalNPC<BattleOrigin>(out var tag))
                continue;
            if (!tag.Test && tag.Trial == 0)
                continue;
            if (Vector2.DistanceSquared(origin, npc.Center) <= rSq)
                return true;
        }
        return false;
    }

    internal static bool IsPlayerGrounded(Player player)
    {
        if (player == null || !player.active)
            return false;
        float vy = player.velocity.Y * player.gravDir;
        if (vy < -0.1f || vy > 0.85f)
            return false;

        int leftTile = Math.Clamp((int)((player.position.X + 2f) / 16f), 0, Main.maxTilesX - 1);
        int rightTile = Math.Clamp((int)((player.position.X + player.width - 2f) / 16f), 0, Main.maxTilesX - 1);
        int footTile = Math.Clamp((int)(((player.gravDir > 0f ? player.Bottom.Y : player.Top.Y) + 2f * player.gravDir) / 16f), 0, Main.maxTilesY - 1);

        for (int tx = leftTile; tx <= rightTile; tx++)
        {
            Tile t = Framing.GetTileSafely(tx, footTile);
            if (!t.HasUnactuatedTile)
                continue;
            if (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType])
                return true;
        }
        return false;
    }
}

internal static class OathTargets
{
    internal static bool IsChaosOrDaemon(NPC npc)
    {
        if (npc == null)
            return false;
        if (ArmoryOaths.IsAscensionChaosOrDaemonNpc(npc))
            return true;

        string name = npc.ModNPC?.Name;
        if (!string.IsNullOrEmpty(name))
        {
            return name.Contains("Chaos", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Khorne", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Blood", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Nurgle", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Nurgling", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Plague", StringComparison.OrdinalIgnoreCase)
                || name.Contains("GreatUnclean", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Tzeentch", StringComparison.OrdinalIgnoreCase)
                || name.Contains("LordOfChange", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Slaanesh", StringComparison.OrdinalIgnoreCase)
                || name.Contains("KeeperOfSecrets", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Berserker", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Rubric", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Noise", StringComparison.OrdinalIgnoreCase);
        }

        return npc.type is NPCID.Demon or NPCID.VoodooDemon or NPCID.RedDevil
            or NPCID.FireImp or NPCID.WallofFlesh or NPCID.WallofFleshEye
            or NPCID.DarkMummy or NPCID.ShadowFlameApparition
            or NPCID.GoblinSummoner or NPCID.CultistBoss;
    }

    internal static bool IsXenos(NPC npc)
    {
        if (npc == null)
            return false;
        if (ArmoryOaths.IsAscensionXenosNpc(npc))
            return true;

        string name = npc.ModNPC?.Name;
        if (!string.IsNullOrEmpty(name))
        {
            return name.Contains("Tyranid", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Termagant", StringComparison.OrdinalIgnoreCase)
                || name.Contains("HiveTyrant", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Necron", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Scarab", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Flayed", StringComparison.OrdinalIgnoreCase);
        }

        return npc.type is NPCID.MartianProbe or NPCID.MartianOfficer or NPCID.MartianDrone
            or NPCID.MartianEngineer or NPCID.MartianWalker or NPCID.MartianSaucerCore
            or NPCID.GigaZapper or NPCID.ScutlixRider or NPCID.BrainScrambler
            or NPCID.RayGunner or NPCID.GrayGrunt
            or NPCID.VortexRifleman or NPCID.VortexHornet or NPCID.VortexHornetQueen
            or NPCID.VortexLarva or NPCID.VortexSoldier
            or NPCID.StardustWormHead or NPCID.StardustCellBig or NPCID.StardustJellyfishBig
            or NPCID.StardustSpiderBig or NPCID.StardustSoldier
            or NPCID.NebulaBrain or NPCID.NebulaHeadcrab or NPCID.NebulaBeast or NPCID.NebulaSoldier
            or NPCID.SolarCrawltipedeHead or NPCID.SolarDrakomire or NPCID.SolarDrakomireRider
            or NPCID.SolarSroller or NPCID.SolarCorite or NPCID.SolarSolenian;
    }

    internal static bool IsNecron(NPC npc)
    {
        string name = npc?.ModNPC?.Name;
        if (string.IsNullOrEmpty(name))
            return false;
        return name.Contains("Necron", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Scarab", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Flayed", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsToughOrArmored(NPC npc)
        => npc != null && (npc.boss || npc.lifeMax >= 180 || npc.defense >= 14 || IsNecron(npc));

    internal static bool IsBurningOrOiled(NPC npc)
        => npc != null && (npc.HasBuff(BuffID.OnFire) || npc.HasBuff(BuffID.OnFire3)
            || npc.HasBuff(BuffID.CursedInferno) || npc.HasBuff(BuffID.ShadowFlame)
            || npc.HasBuff(BuffID.Oiled) || npc.HasBuff(BuffID.Frostburn) || npc.HasBuff(BuffID.Frostburn2)
            || ArmoryOaths.HasAscensionBurnDebuff(npc));

    internal static bool IsFrostOrBleeding(NPC npc)
        => npc != null && (npc.HasBuff(BuffID.Frostburn) || npc.HasBuff(BuffID.Frostburn2)
            || npc.HasBuff(ModContent.BuffType<ChainsawBleed>()));

    internal static bool IsToxicOrBlighted(NPC npc)
        => npc != null && (npc.HasBuff(BuffID.Poisoned) || npc.HasBuff(BuffID.Venom)
            || npc.HasBuff(BuffID.Ichor) || npc.HasBuff(BuffID.CursedInferno));

    internal static bool IsCursedOrLitany(NPC npc)
    {
        if (npc == null)
            return false;
        if (npc.HasBuff(BuffID.ShadowFlame) || npc.HasBuff(BuffID.CursedInferno)
            || ArmoryOaths.HasAscensionLitanyDebuff(npc))
        {
            return true;
        }
        return npc.TryGetGlobalNPC<DoctrineCombatNpc>(out var d) && d.LitanyTicks > 0;
    }

    internal static bool HasTerrorMark(NPC npc)
        => ArmoryOaths.HasAscensionTerrorMark(npc);

    internal static bool HasPrescienceMark(NPC npc)
        => ArmoryOaths.HasAscensionPrescienceMark(npc);

    internal static bool HasAnyCombatDebuff(NPC npc)
    {
        if (npc == null)
            return false;
        if (IsBurningOrOiled(npc) || IsFrostOrBleeding(npc) || IsToxicOrBlighted(npc)
            || npc.HasBuff(BuffID.Confused) || npc.HasBuff(BuffID.Electrified)
            || ArmoryOaths.HasAscensionCombatDebuff(npc))
        {
            return true;
        }
        if (npc.TryGetGlobalNPC<DoctrineCombatNpc>(out var d)
            && (d.PrescienceTicks > 0 || d.TerrorTicks > 0 || d.LitanyTicks > 0))
        {
            return true;
        }
        return false;
    }

    internal static bool IsPlasmaProjectile(Projectile p)
        => ArmoryOaths.IsValidFriendlyPlayerProjectile(p)
            && IsPlasmaProjectile(p.type, ArmoryOaths.GetProjectileSubKind(p));

    internal static bool IsPlasmaProjectile(int projType, int subKind)
        => projType == ModContent.ProjectileType<PlasmaBoltProjectile>()
            || ArmoryOaths.IsPlasmaProjectile(projType, subKind);

    internal static bool IsPlasmaItem(Item item)
        => item != null && !item.IsAir
            && (item.type == ModContent.ItemType<PlasmaGun>()
                || ArmoryOaths.IsPlasmaItem(item));

    internal static bool IsImperialMeleeProjectile(Projectile p)
        => ArmoryOaths.IsValidFriendlyPlayerProjectile(p)
            && IsImperialMeleeProjectile(p.type, ArmoryOaths.GetProjectileSubKind(p));

    internal static bool IsImperialMeleeProjectile(int projType, int subKind)
    {
        if (projType == ModContent.ProjectileType<ChainswordSlash>()
            || projType == ModContent.ProjectileType<ChainswordSawProjectile>()
            || projType == ModContent.ProjectileType<GreatCleave>()
            || projType == ModContent.ProjectileType<PowerArc>()
            || projType == ModContent.ProjectileType<ThunderHammerSwing>()
            || projType == ModContent.ProjectileType<ThunderImpact>()
            || projType == ModContent.ProjectileType<ThunderArc>()
            || projType == ModContent.ProjectileType<SeismicWave>())
        {
            return true;
        }

        return ArmoryOaths.IsImperialMeleeProjectile(projType, subKind);
    }

    internal static bool IsImperialMeleeItem(Item item)
    {
        if (item == null || item.IsAir)
            return false;
        return item.type == ModContent.ItemType<Chainsword>()
            || item.type == ModContent.ItemType<Eviscerator>()
            || item.type == ModContent.ItemType<PowerSword>()
            || item.type == ModContent.ItemType<ThunderHammer>()
            || ArmoryOaths.IsImperialMeleeItem(item);
    }

    internal static bool IsSiegeProjectile(Projectile p)
    {
        if (!ArmoryOaths.IsValidFriendlyPlayerProjectile(p))
            return false;
        int subKind = p.type == ModContent.ProjectileType<FieldRay>()
            ? (int)p.ai[0]
            : ArmoryOaths.GetProjectileSubKind(p);
        return IsSiegeProjectile(p.type, subKind);
    }

    internal static bool IsSiegeProjectile(int projType, int subKind)
    {
        if (projType == ModContent.ProjectileType<BoltProjectile>()
            || projType == ModContent.ProjectileType<MassDetonation>()
            || (projType == ModContent.ProjectileType<FieldRay>() && subKind == (int)RayKind.Gauss)
            || projType == ModContent.ProjectileType<ThunderHammerSwing>()
            || projType == ModContent.ProjectileType<ThunderImpact>()
            || projType == ModContent.ProjectileType<SeismicWave>())
        {
            return true;
        }

        return ArmoryOaths.IsSiegeProjectile(projType, subKind);
    }

    internal static bool IsSiegeItem(Item item)
    {
        if (item == null || item.IsAir)
            return false;
        return item.type == ModContent.ItemType<Bolter>()
            || item.type == ModContent.ItemType<GaussFlayer>()
            || item.type == ModContent.ItemType<ThunderHammer>()
            || ArmoryOaths.IsSiegeItem(item);
    }

    internal static bool IsThrusterProjectile(Projectile p)
        => ArmoryOaths.IsValidFriendlyPlayerProjectile(p) && IsThrusterProjectile(p.type);

    internal static bool IsThrusterProjectile(int projType)
        => projType == ModContent.ProjectileType<ThrusterDashWake>()
            || projType == ModContent.ProjectileType<ThrusterSlamWave>()
            || projType == ModContent.ProjectileType<ThrusterGroundRipple>();

    internal static bool IsDiveProjectile(Projectile p)
        => ArmoryOaths.IsValidFriendlyPlayerProjectile(p)
            && IsDiveProjectile(p.type, ArmoryOaths.GetProjectileSubKind(p));

    internal static bool IsDiveProjectile(int projType, int subKind)
        => projType == ModContent.ProjectileType<ThrusterSlamWave>()
            || projType == ModContent.ProjectileType<ThrusterGroundRipple>()
            || ArmoryOaths.IsDiveProjectile(projType, subKind);
}

internal static class OathText
{
    private const string SubPrefix = "Oaths.";

    internal static bool IsChinese => Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;

    internal static string Get(string subKey, params object[] args)
    {
        string key = SubPrefix + subKey;
        string full = Words.Root + key;
        if (Language.Exists(full))
            return Words.Text(key, args);

        string fallback = Fallback(subKey);
        if (args is { Length: > 0 })
        {
            try { return string.Format(fallback, args); }
            catch (FormatException) { return fallback; }
        }
        return fallback;
    }

    internal static string ObjectiveText(LegionId id, int current, int target)
    {
        string key = OathCatalog.Get(id).Key;
        return Get($"Objective.{key}", Math.Clamp(current, 0, target), target);
    }

    internal static string RewardText(LegionId id)
        => Get($"Reward.{OathCatalog.Get(id).Key}");

    internal static string TraitName(LegionId id)
        => Get($"Trait.{OathCatalog.Get(id).Key}");

    // Bilingual fallback keeps all UI strings and feedback readable even before Oaths.json is merged into HJSON.
    private static string Fallback(string subKey)
    {
        bool zh = IsChinese;
        return subKey switch
        {
            "Msg.Completed" => zh
                ? "[军团誓约] 已达成 {0} 荣誉！解锁专属特长：{1}（穿甲选中该军团时生效）"
                : "[Legion Oath] {0} Honored! Unlocked trait: {1} (active while armored & selected)",
            "Msg.Popup" => zh
                ? "{0} · 誓约达成"
                : "{0} · Oath Fulfilled",
            "Msg.Activated" => zh
                ? "[军团誓约] 已启用 {0} 专属特长：{1}"
                : "[Legion Oath] Active trait for {0}: {1}",
            "Msg.Tracking" => zh
                ? "[军团誓约] 正在追踪 {0}：{1}"
                : "[Legion Oath] Tracking {0}: {1}",
            "Msg.StreakReset" => zh
                ? "[军团誓约] 帝皇之子无伤连杀中断，当前进度已归零。"
                : "[Legion Oath] Emperor's Children unscathed streak broken; progress reset.",

            // Objectives ({0} = current, {1} = target)
            "Objective.DarkAngels" => zh
                ? "使用等离子枪或暗黑天使战技击杀敌人 ({0}/{1})"
                : "Slay foes with Plasma Gun or Dark Angels Art ({0}/{1})",
            "Objective.WhiteScars" => zh
                ? "高速移动、喷射冲刺或疾风战技期间击杀敌人 ({0}/{1})"
                : "Slay foes at high speed, Thruster Dash, or Gale Rush ({0}/{1})",
            "Objective.SpaceWolves" => zh
                ? "在 11 格内击杀受霜火、流血或本军团战技影响的敌人 ({0}/{1})"
                : "Within 11 tiles, slay foes hit by Frostburn, bleed or your Legion art ({0}/{1})",
            "Objective.ImperialFists" => zh
                ? "使用方阵壁垒护盾墙拦截敌方弹幕 ({0}/{1})"
                : "Intercept hostile projectiles with Phalanx Bastion ({0}/{1})",
            "Objective.BloodAngels" => zh
                ? "空中滞空、俯冲震击或圣血俯冲期间击杀敌人 ({0}/{1})"
                : "Slay foes while airborne, with Dive-Slam, or Sanguinary Descent ({0}/{1})",
            "Objective.IronHands" => zh
                ? "血量不低于50%或伺服护盾下击杀重甲/死灵/高血目标 ({0}/{1})"
                : "Slay tough/armored/Necron foes at >=50% HP or under Servo-Aegis ({0}/{1})",
            "Objective.Ultramarines" => zh
                ? "穿甲坚守并赢得 1 场正式防线防御战 ({0}/{1})"
                : "Win 1 real Front Defense battle while armored ({0}/{1})",
            "Objective.Salamanders" => zh
                ? "击杀处于燃烧或浸油状态的敌人 ({0}/{1})"
                : "Slay burning or oiled foes ({0}/{1})",
            "Objective.RavenGuard" => zh
                ? "暴击斩杀或在暗影闪袭战技期间击杀敌人 ({0}/{1})"
                : "Score critical kills or kills during Shadowstep Blitz ({0}/{1})",
            "Objective.EmperorsChildren" => zh
                ? "不受任何伤害连续击杀敌人（受伤重置） ({0}/{1})"
                : "Slay foes in a row without taking damage (resets on hit) ({0}/{1})",
            "Objective.IronWarriors" => zh
                ? "击杀破甲(灵液)目标或用攻城炮火/爆弹枪/雷霆战锤击杀 ({0}/{1})"
                : "Slay Ichor-broken foes or with Siege Barrage/Bolter/Thunder Hammer ({0}/{1})",
            "Objective.NightLords" => zh
                ? "在夜间或对受恐惧印记影响的敌人完成击杀 ({0}/{1})"
                : "Slay foes at night or afflicted by Night Lords Terror ({0}/{1})",
            "Objective.WorldEaters" => zh
                ? "低于75%生命或屠夫之钉狂暴下用近战/战技击杀 ({0}/{1})"
                : "Slay foes with Melee/Art while below 75% HP or Rampaging ({0}/{1})",
            "Objective.DeathGuard" => zh
                ? "击杀中毒、酸毒、灵液或咒火缠身的敌人 ({0}/{1})"
                : "Slay poisoned, venomed, ichor, or cursed-flame foes ({0}/{1})",
            "Objective.ThousandSons" => zh
                ? "使用魔法武器或灵能幻刃战技击杀敌人 ({0}/{1})"
                : "Slay foes with Magic weapons or Kinesis Phantom Blades ({0}/{1})",
            "Objective.SonsOfHorus" => zh
                ? "斩首积分：300+血精英+1，正式首领+4 ({0}/{1})"
                : "Speartip points: 300+ HP elite +1, real Boss +4 ({0}/{1})",
            "Objective.WordBearers" => zh
                ? "击杀受黑暗连祷、暗影焰或咒火影响的敌人 ({0}/{1})"
                : "Slay foes under Dark Litany, Shadowflame, or Cursed Inferno ({0}/{1})",
            "Objective.AlphaLegion" => zh
                ? "在 22 格外远距狙杀或由九头蛇诱饵击杀敌人 ({0}/{1})"
                : "Slay foes from 22+ tiles away or with Hydra Decoys ({0}/{1})",
            "Objective.BlackTemplars" => zh
                ? "用帝国近战武器或在远征誓言战技期间近战击杀 ({0}/{1})"
                : "Slay foes with Imperial melee weapons or during Crusader's Vow ({0}/{1})",
            "Objective.GreyKnights" => zh
                ? "驱逐混沌战士、战帮或恶魔敌人 ({0}/{1})"
                : "Banish Chaos Marines, Warbands, or Daemon foes ({0}/{1})",
            "Objective.Deathwatch" => zh
                ? "清除泰伦虫族、太空死灵或异形入侵者 ({0}/{1})"
                : "Purge Tyranid, Necron, or Xenos foes ({0}/{1})",
            "Objective.BlackLegion" => zh
                ? "达成战帅凯旋：击杀正式首领或赢得正式防线战 ({0}/{1})"
                : "Claim triumphs: slay a real Boss or win a real Front Defense ({0}/{1})",
            "Objective.BloodRavens" => zh
                ? "击杀预视标记目标或以魔法/远程暴击斩杀 ({0}/{1})"
                : "Slay Prescience-marked foes or score Magic/Ranged crit kills ({0}/{1})",
            "Objective.Carcharodons" => zh
                ? "用近战或虚空鲨袭处决流血或半血以下目标 ({0}/{1})"
                : "Execute bleeding or <=50% HP foes with Melee or Void Shark Ambush ({0}/{1})",

            // Trait short names
            "Trait.DarkAngels" => zh ? "等离子圣化" : "Plasma Consecration",
            "Trait.WhiteScars" => zh ? "巧高里斯疾风" : "Chogorian Gale",
            "Trait.SpaceWolves" => zh ? "芬里斯狼心" : "Heart of Fenris",
            "Trait.ImperialFists" => zh ? "泰拉禁卫壁垒" : "Praetorian Bastion",
            "Trait.BloodAngels" => zh ? "圣血迅捷" : "Sanguinary Alacrity",
            "Trait.IronHands" => zh ? "义体演算" : "Bionic Calculus",
            "Trait.Ultramarines" => zh ? "阿斯塔特圣典精通" : "Codex Astartes Mastery",
            "Trait.Salamanders" => zh ? "普罗米修斯淬火" : "Promethean Tempering",
            "Trait.RavenGuard" => zh ? "幽影突袭" : "Wraith-Slip Precision",
            "Trait.EmperorsChildren" => zh ? "完美交响" : "Symphony of Perfection",
            "Trait.IronWarriors" => zh ? "攻城消耗战" : "Siegecraft Attrition",
            "Trait.NightLords" => zh ? "披戴午夜" : "In Midnight Clad",
            "Trait.WorldEaters" => zh ? "猩红狂热" : "Crimson Fervor",
            "Trait.DeathGuard" => zh ? "坚韧不腐" : "Disgustingly Resilient",
            "Trait.ThousandSons" => zh ? "鸦灵奥术" : "Corvidae Arcana",
            "Trait.SonsOfHorus" => zh ? "矛尖斩首" : "Speartip Command",
            "Trait.WordBearers" => zh ? "毁灭圣约" : "Covenant of Ruin",
            "Trait.AlphaLegion" => zh ? "幽灵协议" : "Ghost Protocol",
            "Trait.BlackTemplars" => zh ? "迎战万难" : "Accept Any Challenge",
            "Trait.GreyKnights" => zh ? "泰坦灵能圣盾" : "Aegis of Titan",
            "Trait.Deathwatch" => zh ? "特种弹药精通" : "Special-Issue Mastery",
            "Trait.BlackLegion" => zh ? "掠夺者印记" : "Mark of the Despoiler",
            "Trait.BloodRavens" => zh ? "先知洞察" : "Foreknowledge",
            "Trait.Carcharodons" => zh ? "虚空掠食者" : "Void Apex Predator",

            // Rewards (concise gameplay description, active when armored & selected)
            "Reward.DarkAngels" => zh
                ? "等离子圣化：等离子蓄热-20%、散热+35%，远程+8穿甲与+8%暴击"
                : "Plasma Consecration: -20% plasma heat, +35% cooling, +8 ranged pen & +8% crit",
            "Reward.WhiteScars" => zh
                ? "巧高里斯疾风：移速+14%、加速更敏锐，高速移动时伤害+10%"
                : "Chogorian Gale: +14% move speed, sharper acceleration, +10% damage at high speed",
            "Reward.SpaceWolves" => zh
                ? "芬里斯狼心：近战攻速+12%、近战附带霜火，近距击杀回血4点"
                : "Heart of Fenris: +12% melee speed, melee inflicts Frostburn, close kills heal 4 HP",
            "Reward.ImperialFists" => zh
                ? "泰拉禁卫壁垒：防御+10、减伤+6%、免疫击退，立足地面时伤害+10%"
                : "Praetorian Bastion: +10 defense, +6% endurance, no knockback, +10% grounded damage",
            "Reward.BloodAngels" => zh
                ? "圣血迅捷：近战伤害+12%、跃升增强，空中近战+8%暴击，近战击杀短暂回血"
                : "Sanguinary Alacrity: +12% melee dmg, stronger leap, +8% air melee crit, melee kill regen",
            "Reward.IronHands" => zh
                ? "义体演算：防御+8、减伤+6%，生命>=60%时伤害+10%且穿甲+12"
                : "Bionic Calculus: +8 defense, +6% endurance, +10% damage & +12 armor pen at >=60% HP",
            "Reward.Ultramarines" => zh
                ? "阿斯塔特圣典精通：全伤害+7%、暴击+6%、移速+8%，军团战技冷却-8%"
                : "Codex Astartes Mastery: +7% damage, +6% crit, +8% speed, -8% Legion Art cooldown",
            "Reward.Salamanders" => zh
                ? "普罗米修斯淬火：防御+6、免疫灼烧，攻击点燃目标并对燃烧/浸油敌伤害+10%"
                : "Promethean Tempering: +6 defense, burn immune, attacks ignite & +10% dmg vs burning",
            "Reward.RavenGuard" => zh
                ? "幽影突袭：仇恨-350、暴击+10%、移速+10%，穿甲+12且暴击伤害+8%"
                : "Wraith-Slip Precision: -350 aggro, +10% crit, +10% speed, +12 pen & +8% crit damage",
            "Reward.EmperorsChildren" => zh
                ? "完美交响：攻速+12%、移速+8%，生命>=90%时伤害+12%与暴击+6%"
                : "Symphony of Perfection: +12% attack speed, +8% speed, +12% dmg & +6% crit at >=90% HP",
            "Reward.IronWarriors" => zh
                ? "攻城消耗战：穿甲+14、远程伤害+10%、防御+6%，对首领与高防敌伤害+12%"
                : "Siegecraft Attrition: +14 armor pen, +10% ranged dmg, +6 def, +12% vs bosses/heavy armor",
            "Reward.NightLords" => zh
                ? "披戴午夜：夜间或地下伤害+10%/暴击+8%，对恐惧/混乱/流血目标伤害+12%"
                : "In Midnight Clad: +10% dmg & +8% crit at night/underground, +12% vs Terror/bleed/confused",
            "Reward.WorldEaters" => zh
                ? "猩红狂热：近战攻速+10%、近战伤害+10%且随失血最高再+14%，近战击杀回血3点"
                : "Crimson Fervor: +10% melee speed, +10-24% melee dmg as HP drops, melee kills heal 3 HP",
            "Reward.DeathGuard" => zh
                ? "坚韧不腐：免疫中毒与酸毒、减伤+8%、生命恢复+3，对中毒/破甲敌伤害+10%"
                : "Disgustingly Resilient: poison/venom immune, +8% endurance, +3 regen, +10% vs blighted",
            "Reward.ThousandSons" => zh
                ? "鸦灵奥术：魔法伤害+12%、魔力上限+40、魔耗-12%、魔力恢复提升"
                : "Corvidae Arcana: +12% magic damage, +40 max mana, -12% mana cost, faster mana regen",
            "Reward.SonsOfHorus" => zh
                ? "矛尖斩首：穿甲+12、暴击+8%，对首领及300+血精英目标伤害+12%"
                : "Speartip Command: +12 armor pen, +8% crit, +12% damage vs bosses & 300+ HP elites",
            "Reward.WordBearers" => zh
                ? "毁灭圣约：魔法伤害+10%、全伤害+5%，击杀减益敌人后3秒暴击+8%/移速+12%"
                : "Covenant of Ruin: +10% magic & +5% all dmg; killing debuffed foes grants +8% crit & +12% speed",
            "Reward.AlphaLegion" => zh
                ? "幽灵协议：仇恨-400、远程伤害+8%/暴击+8%，对20格外目标伤害+12%"
                : "Ghost Protocol: -400 aggro, +8% ranged dmg/crit, +12% damage at 20+ tiles",
            "Reward.BlackTemplars" => zh
                ? "迎战万难：近战伤害+12%/攻速+8%、免疫击退混乱，持近战武器时防御+8"
                : "Accept Any Challenge: +12% melee dmg, +8% speed, no KB/confused, +8 def holding melee",
            "Reward.GreyKnights" => zh
                ? "泰坦灵能圣盾：减伤+8%、免疫混乱/咒火/暗影焰，对混沌恶魔与首领伤害+12%"
                : "Aegis of Titan: +8% endurance, immune to chaos debuffs, +12% dmg vs Chaos/Daemons/Bosses",
            "Reward.Deathwatch" => zh
                ? "特种弹药精通：穿甲+10、远程暴击+8%，对泰伦/死灵等异形与首领伤害+14%"
                : "Special-Issue Mastery: +10 armor pen, +8% ranged crit, +14% dmg vs Xenos & Bosses",
            "Reward.BlackLegion" => zh
                ? "掠夺者印记：全伤害+10%、穿甲+12、暴击+6%、减伤+5%"
                : "Mark of the Despoiler: +10% all damage, +12 armor pen, +6% crit, +5% endurance",
            "Reward.BloodRavens" => zh
                ? "先知洞察：全暴击+10%、魔法与远程伤害+8%，对标记或减益目标伤害+10%"
                : "Foreknowledge: +10% crit, +8% magic/ranged dmg, +10% damage vs marked or debuffed foes",
            "Reward.Carcharodons" => zh
                ? "虚空掠食者：穿甲+10、近战施加链锯流血，对生命<=50%敌人伤害+15%"
                : "Void Apex Predator: +10 armor pen, melee inflicts Chainsaw Bleed, +15% dmg vs <=50% HP foes",

            _ => subKey
        };
    }
}
