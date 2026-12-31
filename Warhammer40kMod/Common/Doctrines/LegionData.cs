using System;
using System.Numerics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Doctrines;

public enum LegionId : byte
{
    DarkAngels = 0,
    WhiteScars = 1,
    SpaceWolves = 2,
    ImperialFists = 3,
    BloodAngels = 4,
    IronHands = 5,
    Ultramarines = 6,
    Salamanders = 7,
    RavenGuard = 8,
    EmperorsChildren = 9,
    IronWarriors = 10,
    NightLords = 11,
    WorldEaters = 12,
    DeathGuard = 13,
    ThousandSons = 14,
    SonsOfHorus = 15,
    WordBearers = 16,
    AlphaLegion = 17,
    BlackTemplars = 18,
    GreyKnights = 19,
    Deathwatch = 20,
    BlackLegion = 21,
    BloodRavens = 22,
    Carcharodons = 23
}

public enum LegionAllegiance : byte
{
    Loyalist = 0,
    Traitor = 1,
    Chapter = 2
}

public enum DoctrineArchetype : byte
{
    Mobility = 0,
    AreaDenial = 1,
    Bastion = 2,
    Psychic = 3,
    Precision = 4,
    Ferocity = 5,
    Disruption = 6,
    Vanguard = 7
}

public enum DoctrineDamageKind : byte
{
    Generic = 0,
    Melee = 1,
    Ranged = 2,
    Magic = 3
}

public enum UnlockRule : byte
{
    Starter = 0,
    AnyFrontOrSkeletron = 1,
    AnyFrontOrEarlyBoss = 2,
    DynastyOrMech = 3,
    HiveOrEvilBoss = 4,
    AnyFrontOrHardmode = 5,
    HiveOrQueenBee = 6,
    BloodOrRift = 7,
    PlagueOrRift = 8,
    ChangeOrRift = 9,
    SecretsOrRift = 10,
    DynastyOrRiftOrMech = 11,
    RiftOrSkeletron = 12,
    RiftOrTwoBosses = 13,
    TwoFrontsOrTwoBosses = 14,
    ThreeBossesOrAllFronts = 15,
    FourBossesOrComplete = 16,
    AnyDaemonBossOrHardmodeFronts = 17,
    XenosBoss = 18
}

public sealed class LegionProfile
{
    public LegionId Id { get; }
    public string Key { get; }
    public LegionAllegiance Allegiance { get; }
    public DoctrineArchetype Archetype { get; }
    public UnlockRule Unlock { get; }
    public Color Primary { get; }
    public Color Secondary { get; }
    public Color Accent { get; }
    public int CooldownTicks { get; }
    public int BaseDamage { get; }
    public int DurationTicks { get; }
    public float Range { get; }
    public float Knockback { get; }
    public int ArmorPenetration { get; }
    public DoctrineDamageKind DamageKind { get; }
    public string CastSound { get; }
    public string ImpactSound { get; }
    public float Pitch { get; }

    internal LegionProfile(
        LegionId id,
        string key,
        LegionAllegiance allegiance,
        DoctrineArchetype archetype,
        UnlockRule unlock,
        Color primary,
        Color secondary,
        Color accent,
        int cooldownTicks,
        int baseDamage,
        int durationTicks,
        float range,
        float knockback,
        int armorPenetration,
        DoctrineDamageKind damageKind,
        string castSound,
        string impactSound,
        float pitch = 0f)
    {
        Id = id;
        Key = key;
        Allegiance = allegiance;
        Archetype = archetype;
        Unlock = unlock;
        Primary = primary;
        Secondary = secondary;
        Accent = accent;
        CooldownTicks = cooldownTicks;
        BaseDamage = baseDamage;
        DurationTicks = durationTicks;
        Range = range;
        Knockback = knockback;
        ArmorPenetration = armorPenetration;
        DamageKind = damageKind;
        CastSound = castSound;
        ImpactSound = impactSound;
        Pitch = pitch;
    }

    public DamageClass ResolvedDamageClass => DamageKind switch
    {
        DoctrineDamageKind.Melee => DamageClass.Melee,
        DoctrineDamageKind.Ranged => DamageClass.Ranged,
        DoctrineDamageKind.Magic => DamageClass.Magic,
        _ => DamageClass.Generic
    };
}

public static class LegionCatalog
{
    public const int Count = 24;
    public const int MaxRank = 3;
    public const int Rank2Xp = 120;
    public const int Rank3Xp = 360;
    public const uint AllMask = (1u << Count) - 1u;

    public static readonly LegionProfile[] All =
    [
        // 0: Dark Angels - Plasma Annihilator Beam + delayed unstable plasma orbs
        new(LegionId.DarkAngels, "DarkAngels", LegionAllegiance.Loyalist, DoctrineArchetype.Precision,
            UnlockRule.AnyFrontOrSkeletron,
            new Color(22, 74, 48), new Color(216, 204, 168), new Color(76, 245, 168),
            cooldownTicks: 660, baseDamage: 74, durationTicks: 120, range: 760f, knockback: 5.5f,
            armorPenetration: 46, DoctrineDamageKind.Ranged, "Overload", "Burst", 0.05f),

        // 1: White Scars - Stormseer Gale Rush + trailing lightning pillars
        new(LegionId.WhiteScars, "WhiteScars", LegionAllegiance.Loyalist, DoctrineArchetype.Mobility,
            UnlockRule.AnyFrontOrEarlyBoss,
            new Color(220, 224, 228), new Color(188, 36, 40), new Color(110, 232, 255),
            cooldownTicks: 540, baseDamage: 56, durationTicks: 240, range: 520f, knockback: 4.5f,
            armorPenetration: 20, DoctrineDamageKind.Melee, "Boost", "Hammer", 0.16f),

        // 2: Space Wolves - Fenrisian Frost Hunt + 3 bounding spectral wolf fangs
        new(LegionId.SpaceWolves, "SpaceWolves", LegionAllegiance.Loyalist, DoctrineArchetype.Ferocity,
            UnlockRule.Starter,
            new Color(102, 134, 160), new Color(222, 184, 72), new Color(135, 228, 255),
            cooldownTicks: 540, baseDamage: 54, durationTicks: 270, range: 580f, knockback: 5f,
            armorPenetration: 18, DoctrineDamageKind.Melee, "Roar", "Cleave", 0.08f),

        // 3: Imperial Fists - Phalanx Bastion (projectile intercept wall + repulsor)
        new(LegionId.ImperialFists, "ImperialFists", LegionAllegiance.Loyalist, DoctrineArchetype.Bastion,
            UnlockRule.Starter,
            new Color(216, 166, 36), new Color(34, 34, 40), new Color(255, 224, 118),
            cooldownTicks: 720, baseDamage: 62, durationTicks: 270, range: 320f, knockback: 8.5f,
            armorPenetration: 22, DoctrineDamageKind.Generic, "Shield", "Hammer", -0.1f),

        // 4: Blood Angels - Sanguinary Descent (winged leap + dive meteor slam)
        new(LegionId.BloodAngels, "BloodAngels", LegionAllegiance.Loyalist, DoctrineArchetype.Mobility,
            UnlockRule.Starter,
            new Color(182, 28, 36), new Color(230, 186, 74), new Color(255, 118, 66),
            cooldownTicks: 600, baseDamage: 72, durationTicks: 210, range: 620f, knockback: 7.5f,
            armorPenetration: 24, DoctrineDamageKind.Melee, "Boost", "Landing", 0.02f),

        // 5: Iron Hands - Gorgon Servo-Aegis (bionic overclock + 2 orbiting turrets)
        new(LegionId.IronHands, "IronHands", LegionAllegiance.Loyalist, DoctrineArchetype.Bastion,
            UnlockRule.DynastyOrMech,
            new Color(52, 58, 68), new Color(178, 190, 204), new Color(102, 206, 255),
            cooldownTicks: 720, baseDamage: 38, durationTicks: 270, range: 600f, knockback: 3f,
            armorPenetration: 26, DoctrineDamageKind.Ranged, "Servo", "Bolt", -0.08f),

        // 6: Ultramarines - Codex Tactical Volley (doctrine buff + 3-wave crossfire)
        new(LegionId.Ultramarines, "Ultramarines", LegionAllegiance.Loyalist, DoctrineArchetype.Precision,
            UnlockRule.Starter,
            new Color(34, 82, 166), new Color(226, 182, 74), new Color(116, 196, 255),
            cooldownTicks: 540, baseDamage: 48, durationTicks: 300, range: 720f, knockback: 4f,
            armorPenetration: 22, DoctrineDamageKind.Ranged, "Lock", "Bolt", 0.04f),

        // 7: Salamanders - Nocturne Magma Wall (5 terrain flame geysers + fire armor)
        new(LegionId.Salamanders, "Salamanders", LegionAllegiance.Loyalist, DoctrineArchetype.AreaDenial,
            UnlockRule.Starter,
            new Color(34, 124, 58), new Color(224, 148, 38), new Color(255, 134, 42),
            cooldownTicks: 660, baseDamage: 42, durationTicks: 270, range: 540f, knockback: 4.5f,
            armorPenetration: 24, DoctrineDamageKind.Generic, "Melta", "Burst", -0.06f),

        // 8: Raven Guard - Shadowstep Blitz (shadow blink + lightning claw corridor)
        new(LegionId.RavenGuard, "RavenGuard", LegionAllegiance.Loyalist, DoctrineArchetype.Mobility,
            UnlockRule.Starter,
            new Color(38, 42, 56), new Color(188, 196, 212), new Color(142, 134, 245),
            cooldownTicks: 510, baseDamage: 68, durationTicks: 180, range: 440f, knockback: 3.5f,
            armorPenetration: 36, DoctrineDamageKind.Melee, "Blink", "Cleave", 0.14f),

        // 9: Emperor's Children - Cacophony Crescendo (3-phase harmonic sonic fan)
        new(LegionId.EmperorsChildren, "EmperorsChildren", LegionAllegiance.Traitor, DoctrineArchetype.Disruption,
            UnlockRule.SecretsOrRift,
            new Color(138, 44, 152), new Color(230, 188, 76), new Color(255, 112, 214),
            cooldownTicks: 570, baseDamage: 52, durationTicks: 270, range: 640f, knockback: 5f,
            armorPenetration: 22, DoctrineDamageKind.Magic, "Sonic", "Wave", 0.1f),

        // 10: Iron Warriors - Siege Breaker Barrage (6 parabolic artillery shells)
        new(LegionId.IronWarriors, "IronWarriors", LegionAllegiance.Traitor, DoctrineArchetype.AreaDenial,
            UnlockRule.DynastyOrRiftOrMech,
            new Color(96, 102, 112), new Color(224, 178, 36), new Color(255, 156, 56),
            cooldownTicks: 720, baseDamage: 58, durationTicks: 180, range: 760f, knockback: 7f,
            armorPenetration: 32, DoctrineDamageKind.Ranged, "Missile", "Burst", -0.14f),

        // 11: Night Lords - Nostraman Terror Ambush (midnight blink + fear shriek + chain lightning)
        new(LegionId.NightLords, "NightLords", LegionAllegiance.Traitor, DoctrineArchetype.Disruption,
            UnlockRule.RiftOrSkeletron,
            new Color(28, 42, 98), new Color(166, 36, 48), new Color(112, 176, 255),
            cooldownTicks: 600, baseDamage: 60, durationTicks: 300, range: 520f, knockback: 5.5f,
            armorPenetration: 26, DoctrineDamageKind.Melee, "Blink", "Strike", -0.12f),

        // 12: World Eaters - Butcher's Nails Rampage (low-HP frenzy + 3-stage chain cleave)
        new(LegionId.WorldEaters, "WorldEaters", LegionAllegiance.Traitor, DoctrineArchetype.Ferocity,
            UnlockRule.BloodOrRift,
            new Color(156, 22, 28), new Color(196, 144, 54), new Color(255, 68, 52),
            cooldownTicks: 570, baseDamage: 66, durationTicks: 300, range: 300f, knockback: 6.5f,
            armorPenetration: 28, DoctrineDamageKind.Melee, "Roar", "Saw", -0.05f),

        // 13: Death Guard - Plague Miasma Trench (3 toxic clouds + resilience inside)
        new(LegionId.DeathGuard, "DeathGuard", LegionAllegiance.Traitor, DoctrineArchetype.AreaDenial,
            UnlockRule.PlagueOrRift,
            new Color(102, 122, 68), new Color(162, 134, 66), new Color(142, 228, 86),
            cooldownTicks: 690, baseDamage: 36, durationTicks: 330, range: 480f, knockback: 2.5f,
            armorPenetration: 20, DoctrineDamageKind.Generic, "Spit", "Wave", -0.18f),

        // 14: Thousand Sons - Kinesis Phantom Blades (6-8 hovering homing khopesh blades)
        new(LegionId.ThousandSons, "ThousandSons", LegionAllegiance.Traitor, DoctrineArchetype.Psychic,
            UnlockRule.ChangeOrRift,
            new Color(26, 118, 148), new Color(224, 184, 72), new Color(94, 242, 255),
            cooldownTicks: 600, baseDamage: 46, durationTicks: 180, range: 720f, knockback: 3.5f,
            armorPenetration: 30, DoctrineDamageKind.Magic, "Warp", "Split", 0.12f),

        // 15: Sons of Horus - Speartip Decapitation (piercing wedge thrust + boss execute)
        new(LegionId.SonsOfHorus, "SonsOfHorus", LegionAllegiance.Traitor, DoctrineArchetype.Vanguard,
            UnlockRule.ThreeBossesOrAllFronts,
            new Color(52, 126, 112), new Color(224, 182, 74), new Color(120, 244, 206),
            cooldownTicks: 630, baseDamage: 84, durationTicks: 270, range: 640f, knockback: 7f,
            armorPenetration: 38, DoctrineDamageKind.Melee, "Rush", "Hammer", -0.04f),

        // 16: Word Bearers - Dark Litany Rite (ritual circle + dark pact explosions)
        new(LegionId.WordBearers, "WordBearers", LegionAllegiance.Traitor, DoctrineArchetype.Disruption,
            UnlockRule.RiftOrTwoBosses,
            new Color(124, 24, 38), new Color(76, 78, 88), new Color(238, 72, 124),
            cooldownTicks: 690, baseDamage: 48, durationTicks: 270, range: 600f, knockback: 4f,
            armorPenetration: 28, DoctrineDamageKind.Magic, "Toll", "Rift", -0.12f),

        // 17: Alpha Legion - Hydra Mirror Gambit (sidestep + 2 sniper decoys + EMP)
        new(LegionId.AlphaLegion, "AlphaLegion", LegionAllegiance.Traitor, DoctrineArchetype.Vanguard,
            UnlockRule.TwoFrontsOrTwoBosses,
            new Color(28, 124, 134), new Color(176, 198, 208), new Color(96, 246, 212),
            cooldownTicks: 600, baseDamage: 46, durationTicks: 270, range: 700f, knockback: 3f,
            armorPenetration: 34, DoctrineDamageKind.Ranged, "Blink", "Las", 0.18f),

        // 18: Black Templars - Crusader's Vow (banner zeal + consecrated broadsword arcs)
        new(LegionId.BlackTemplars, "BlackTemplars", LegionAllegiance.Chapter, DoctrineArchetype.Bastion,
            UnlockRule.HiveOrEvilBoss,
            new Color(32, 34, 42), new Color(230, 232, 238), new Color(255, 214, 102),
            cooldownTicks: 600, baseDamage: 62, durationTicks: 300, range: 380f, knockback: 6.5f,
            armorPenetration: 26, DoctrineDamageKind.Melee, "Honours", "Cleave", 0.04f),

        // 19: Grey Knights - Purifying Aegis Nova (cleanse + double sanctic nova + anti-daemon)
        new(LegionId.GreyKnights, "GreyKnights", LegionAllegiance.Chapter, DoctrineArchetype.Psychic,
            UnlockRule.AnyDaemonBossOrHardmodeFronts,
            new Color(158, 174, 194), new Color(224, 186, 86), new Color(128, 224, 255),
            cooldownTicks: 660, baseDamage: 70, durationTicks: 240, range: 420f, knockback: 7f,
            armorPenetration: 36, DoctrineDamageKind.Magic, "Shield", "Strike", 0.15f),

        // 20: Deathwatch - Special Issue Kill-Team (4 adaptive munition rounds + anti-xenos)
        new(LegionId.Deathwatch, "Deathwatch", LegionAllegiance.Chapter, DoctrineArchetype.Precision,
            UnlockRule.XenosBoss,
            new Color(34, 38, 46), new Color(198, 206, 218), new Color(238, 72, 68),
            cooldownTicks: 540, baseDamage: 56, durationTicks: 210, range: 760f, knockback: 4.5f,
            armorPenetration: 42, DoctrineDamageKind.Ranged, "Lock", "Gauss", 0.06f),

        // 21: Black Legion - Despoiler Rift Cleave (diagonal warp rift + talon blades + implosion)
        new(LegionId.BlackLegion, "BlackLegion", LegionAllegiance.Chapter, DoctrineArchetype.Vanguard,
            UnlockRule.FourBossesOrComplete,
            new Color(26, 24, 34), new Color(216, 172, 62), new Color(204, 112, 255),
            cooldownTicks: 720, baseDamage: 80, durationTicks: 210, range: 660f, knockback: 7.5f,
            armorPenetration: 44, DoctrineDamageKind.Generic, "Rift", "Strike", -0.15f),

        // 22: Blood Ravens - Librarius Forewarning (psychic scry mark + 3 precision relic beams)
        new(LegionId.BloodRavens, "BloodRavens", LegionAllegiance.Chapter, DoctrineArchetype.Psychic,
            UnlockRule.AnyFrontOrHardmode,
            new Color(136, 30, 38), new Color(218, 204, 166), new Color(255, 188, 92),
            cooldownTicks: 600, baseDamage: 64, durationTicks: 360, range: 720f, knockback: 4f,
            armorPenetration: 32, DoctrineDamageKind.Magic, "Split", "Las", 0.09f),

        // 23: Carcharodons - Void Shark Ambush (silent submerge + crushing execution jaws)
        new(LegionId.Carcharodons, "Carcharodons", LegionAllegiance.Chapter, DoctrineArchetype.Ferocity,
            UnlockRule.HiveOrQueenBee,
            new Color(98, 108, 118), new Color(214, 218, 224), new Color(114, 226, 224),
            cooldownTicks: 570, baseDamage: 74, durationTicks: 180, range: 480f, knockback: 6f,
            armorPenetration: 34, DoctrineDamageKind.Melee, "Rush", "Saw", -0.09f)
    ];

    public static uint StarterMask { get; } = ComputeStarterMask();

    private static uint ComputeStarterMask()
    {
        uint mask = 0;
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].Unlock == UnlockRule.Starter)
                mask |= 1u << i;
        }
        return mask;
    }

    public static LegionProfile Get(LegionId id)
    {
        int idx = (int)id;
        return (uint)idx < (uint)All.Length ? All[idx] : All[(int)LegionId.Ultramarines];
    }

    public static bool TryParse(string raw, out LegionId id)
    {
        id = LegionId.Ultramarines;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string trimmed = raw.Trim();
        if (int.TryParse(trimmed, out int num) && num >= 0 && num < Count)
        {
            id = (LegionId)num;
            return true;
        }
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].Key.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                id = All[i].Id;
                return true;
            }
        }
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].Key.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                id = All[i].Id;
                return true;
            }
        }
        return false;
    }

    public static int RankForXp(int xp) => xp >= Rank3Xp ? 3 : xp >= Rank2Xp ? 2 : 1;

    public static int XpForNextRank(int xp) => xp >= Rank3Xp ? Rank3Xp : xp >= Rank2Xp ? Rank3Xp : Rank2Xp;

    public static int XpFloorForRank(int rank) => rank switch
    {
        >= 3 => Rank3Xp,
        2 => Rank2Xp,
        _ => 0
    };

    public static bool IsProgressUnlocked(LegionId id)
    {
        var profile = Get(id);
        Crusade world = ModContent.GetInstance<Crusade>();
        int frontsWon = world != null ? BitOperations.PopCount((uint)world.Defended) : 0;
        int bossesWon = world != null ? BitOperations.PopCount((uint)world.Defeated) : 0;
        bool hasHive = world != null && world.HasWon(Front.Hive);
        bool hasDynasty = world != null && world.HasWon(Front.Dynasty);
        bool hasRift = world != null && world.HasWon(Front.Rift);
        bool hasDaemon = world != null && (
            world.HasWon(Order.Blood) || world.HasWon(Order.Plague) ||
            world.HasWon(Order.Change) || world.HasWon(Order.Secrets));

        return profile.Unlock switch
        {
            UnlockRule.Starter => true,
            UnlockRule.AnyFrontOrSkeletron => frontsWon >= 1 || NPC.downedBoss3,
            UnlockRule.AnyFrontOrEarlyBoss => frontsWon >= 1 || NPC.downedBoss1 || NPC.downedBoss2,
            UnlockRule.DynastyOrMech => hasDynasty || NPC.downedBoss3 || NPC.downedMechBossAny,
            UnlockRule.HiveOrEvilBoss => hasHive || NPC.downedBoss2,
            UnlockRule.AnyFrontOrHardmode => frontsWon >= 1 || Main.hardMode,
            UnlockRule.HiveOrQueenBee => hasHive || NPC.downedQueenBee || Main.hardMode,
            UnlockRule.BloodOrRift => (world != null && world.HasWon(Order.Blood)) || hasRift,
            UnlockRule.PlagueOrRift => (world != null && world.HasWon(Order.Plague)) || hasRift,
            UnlockRule.ChangeOrRift => (world != null && world.HasWon(Order.Change)) || hasRift,
            UnlockRule.SecretsOrRift => (world != null && world.HasWon(Order.Secrets)) || hasRift,
            UnlockRule.DynastyOrRiftOrMech => hasDynasty || hasRift || NPC.downedMechBossAny,
            UnlockRule.RiftOrSkeletron => hasRift || (NPC.downedBoss1 && NPC.downedBoss3),
            UnlockRule.RiftOrTwoBosses => hasRift || bossesWon >= 2,
            UnlockRule.TwoFrontsOrTwoBosses => frontsWon >= 2 || bossesWon >= 2,
            UnlockRule.ThreeBossesOrAllFronts => bossesWon >= 3 || frontsWon >= 3,
            UnlockRule.FourBossesOrComplete => bossesWon >= 4 || (world != null && world.Complete),
            UnlockRule.AnyDaemonBossOrHardmodeFronts => hasDaemon || (Main.hardMode && frontsWon >= 2),
            UnlockRule.XenosBoss => world != null && (world.HasWon(Order.Tyrant) || world.HasWon(Order.Overlord)),
            _ => false
        };
    }

    public static uint EvaluateWorldUnlockedMask()
    {
        uint mask = StarterMask;
        for (int i = 0; i < Count; i++)
        {
            if (IsProgressUnlocked((LegionId)i))
                mask |= 1u << i;
        }
        return mask;
    }
}
