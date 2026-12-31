using System;
using Microsoft.Xna.Framework;
using Warhammer40kMod.Common.Doctrines;

namespace Warhammer40kMod.Common.Ascension;

public enum TrialsMode : byte
{
    PrecisionConduit = 0,
    RelayChase = 1,
    PackHunt = 2,
    BastionDefend = 3,
    AerialCrucible = 4,
    TacticalHold = 5,
    HazardGauntlet = 6,
    ShadowCipher = 7,
    BloodArena = 8,
    MovingEscort = 9,
    PurgeInterrupt = 10
}

public enum TrialsTwist : byte
{
    LinkedWindow = 0,
    LightningTrail = 1,
    HowlerEnrage = 2,
    SiegeMortar = 3,
    SolarDive = 4,
    DualRelayRepair = 5,
    CodexOrders = 6,
    MagmaSafePocket = 7,
    GlintAmbush = 8,
    SonicRings = 9,
    SpotterBarrage = 10,
    BlackoutFlare = 11,
    ShrinkingRing = 12,
    RisingMiasma = 13,
    PrismCipher = 14,
    SpeartipOfficer = 15,
    RitualRace = 16,
    HydraDecoy = 17,
    CrusadeBanner = 18,
    WarpTears = 19,
    AdaptiveAspect = 20,
    RiftCleave = 21,
    RelicSkull = 22,
    AbyssalLunge = 23,
    TrenchTank = 24,
    BladeStance = 25,
    SacredBraziers = 26,
    OrderedCircuit = 27,
    VoidCapacitors = 28,
    FourfoldShift = 29,
    SynapseSever = 30,
    ReanimationLock = 31,
    ScrapStampede = 32,
    MarkerlightLock = 33
}

public enum TrialsFoeArchetype : byte
{
    Vanguard = 0,
    Marksman = 1,
    Aerodiver = 2,
    Juggernaut = 3,
    Stalker = 4,
    Psychic = 5,
    Drone = 6,
    ScrapRig = 7,
    Duelist = 8,
    TitanProxy = 9
}

public enum TrialsObjKind : byte
{
    Conduit = 0,
    Totem = 1,
    ServoNode = 2,
    ForgeVent = 3,
    Resonator = 4,
    Spotter = 5,
    Cyst = 6,
    RuneSeal = 7,
    Obelisk = 8,
    RiftAnchor = 9,
    Synapse = 10,
    ReanimCore = 11,
    Capacitor = 12,
    WarpTear = 13
}

public enum TrialsHazardKind : byte
{
    Bolt = 0,
    Lance = 1,
    ShockRing = 2,
    MortarZone = 3,
    RiftSlash = 4,
    MagmaGeyser = 5,
    MirePool = 6,
    JawLunge = 7,
    BladeOrbit = 8
}

[Flags]
public enum TrialsFoeFlags : byte
{
    None = 0,
    Champion = 1 << 0,
    Priority = 1 << 1,
    Shielded = 1 << 2,
    Decoy = 1 << 3,
    TrueCipher = 1 << 4,
    Reanimates = 1 << 5,
    CoreHunter = 1 << 6
}

public readonly struct TrialsPalette
{
    public readonly Color Ink;
    public readonly Color Dark;
    public readonly Color Mid;
    public readonly Color Bright;
    public readonly Color Accent;

    public TrialsPalette(Color primary, Color secondary, Color accent)
    {
        Ink = new Color(
            Math.Max(10, primary.R / 6),
            Math.Max(10, primary.G / 6),
            Math.Max(14, primary.B / 6));
        Dark = Color.Lerp(primary, Ink, 0.42f);
        Mid = primary;
        Bright = Color.Lerp(secondary, Color.White, 0.14f);
        Accent = accent;
    }
}

public readonly struct TrialsProfile
{
    public readonly int Faction;
    public readonly string Key;
    public readonly TrialsMode Mode;
    public readonly TrialsTwist Twist;
    public readonly TrialsFoeArchetype MainFoe;
    public readonly TrialsFoeArchetype SupportFoe;
    public readonly TrialsFoeArchetype BossFoe;
    public readonly TrialsObjKind ObjKind;
    public readonly TrialsHazardKind Hazard;
    public readonly TrialsPalette Palette;
    public readonly string CastCue;
    public readonly string ImpactCue;
    public readonly int TimeLimitTicks;
    public readonly int HazardPeriod;

    public TrialsProfile(
        int faction,
        string key,
        TrialsMode mode,
        TrialsTwist twist,
        TrialsFoeArchetype mainFoe,
        TrialsFoeArchetype supportFoe,
        TrialsFoeArchetype bossFoe,
        TrialsObjKind objKind,
        TrialsHazardKind hazard,
        Color primary,
        Color secondary,
        Color accent,
        string castCue,
        string impactCue,
        int timeLimitSeconds = 150,
        int hazardPeriod = 150)
    {
        Faction = faction;
        Key = key;
        Mode = mode;
        Twist = twist;
        MainFoe = mainFoe;
        SupportFoe = supportFoe;
        BossFoe = bossFoe;
        ObjKind = objKind;
        Hazard = hazard;
        Palette = new TrialsPalette(primary, secondary, accent);
        CastCue = castCue;
        ImpactCue = impactCue;
        TimeLimitTicks = timeLimitSeconds * 60;
        HazardPeriod = hazardPeriod;
    }
}

internal static class TrialsCatalog
{
    internal const int Count = 34;

    private static readonly TrialsProfile[] Profiles = BuildProfiles();

    internal static TrialsProfile Get(int faction)
        => (uint)faction < Count ? Profiles[faction] : Profiles[0];

    private static TrialsProfile FromLegion(
        int f,
        TrialsMode mode,
        TrialsTwist twist,
        TrialsFoeArchetype mainFoe,
        TrialsFoeArchetype supportFoe,
        TrialsFoeArchetype bossFoe,
        TrialsObjKind objKind,
        TrialsHazardKind hazard,
        int timeLimitSec = 150,
        int hazardPeriod = 150)
    {
        LegionProfile lp = LegionCatalog.All[f];
        return new TrialsProfile(
            f, lp.Key, mode, twist, mainFoe, supportFoe, bossFoe, objKind, hazard,
            lp.Primary, lp.Secondary, lp.Accent, lp.CastSound, lp.ImpactSound,
            timeLimitSec, hazardPeriod);
    }

    private static TrialsProfile[] BuildProfiles() =>
    [
        // 00: Dark Angels - Linked unstable plasma conduits + rotating plasma lances
        FromLegion(0, TrialsMode.PrecisionConduit, TrialsTwist.LinkedWindow,
            TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Conduit, TrialsHazardKind.Lance, 145, 138),

        // 01: White Scars - High-speed waypoint chase + trailing lightning pillars
        FromLegion(1, TrialsMode.RelayChase, TrialsTwist.LightningTrail,
            TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Spotter, TrialsHazardKind.Lance, 135, 124),

        // 02: Space Wolves - Frost pack hunt + Howler totems stopping enrage
        FromLegion(2, TrialsMode.PackHunt, TrialsTwist.HowlerEnrage,
            TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Totem, TrialsHazardKind.ShockRing, 145, 146),

        // 03: Imperial Fists - Golden Aegis Bastion core defense vs sappers & siege mortars
        FromLegion(3, TrialsMode.BastionDefend, TrialsTwist.SiegeMortar,
            TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Juggernaut, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.ServoNode, TrialsHazardKind.MortarZone, 150, 142),

        // 04: Blood Angels - Winged aerial descent crucible + solar meteor dive zones
        FromLegion(4, TrialsMode.AerialCrucible, TrialsTwist.SolarDive,
            TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Resonator, TrialsHazardKind.MortarZone, 145, 128),

        // 05: Iron Hands - Dual servo-relay defense & proximity repair vs orbiting gun-pods
        FromLegion(5, TrialsMode.BastionDefend, TrialsTwist.DualRelayRepair,
            TrialsFoeArchetype.Drone, TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.ServoNode, TrialsHazardKind.Lance, 155, 140),

        // 06: Ultramarines - Codex combined-arms rotating tactical box + priority officer
        FromLegion(6, TrialsMode.TacticalHold, TrialsTwist.CodexOrders,
            TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Spotter, TrialsHazardKind.Bolt, 150, 136),

        // 07: Salamanders - Nocturne forge magma safe-pockets + quench 3 Forge Vents
        FromLegion(7, TrialsMode.HazardGauntlet, TrialsTwist.MagmaSafePocket,
            TrialsFoeArchetype.Juggernaut, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.ForgeVent, TrialsHazardKind.MagmaGeyser, 150, 118),

        // 08: Raven Guard - Shadow-step glint ambush counter + exploding mirage decoys
        FromLegion(8, TrialsMode.ShadowCipher, TrialsTwist.GlintAmbush,
            TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Spotter, TrialsHazardKind.RiftSlash, 145, 134),

        // 09: Emperor's Children - Harmonic sonic pulse rings + shatter Resonator Crystals
        FromLegion(9, TrialsMode.HazardGauntlet, TrialsTwist.SonicRings,
            TrialsFoeArchetype.Psychic, TrialsFoeArchetype.Duelist, TrialsFoeArchetype.Psychic,
            TrialsObjKind.Resonator, TrialsHazardKind.ShockRing, 145, 114),

        // 10: Iron Warriors - Calibrated siege artillery gauntlet + Spotter Beacons
        FromLegion(10, TrialsMode.HazardGauntlet, TrialsTwist.SpotterBarrage,
            TrialsFoeArchetype.Juggernaut, TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.Spotter, TrialsHazardKind.MortarZone, 150, 108),

        // 11: Night Lords - Blackout vigilance flare + Terror Totems & raptor ambushes
        FromLegion(11, TrialsMode.ShadowCipher, TrialsTwist.BlackoutFlare,
            TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Stalker,
            TrialsObjKind.Totem, TrialsHazardKind.RiftSlash, 150, 132),

        // 12: World Eaters - Shrinking brass blood-ring + furious 3-beat chain-axe duel
        FromLegion(12, TrialsMode.BloodArena, TrialsTwist.ShrinkingRing,
            TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Duelist, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Totem, TrialsHazardKind.ShockRing, 140, 128),

        // 13: Death Guard - Rising toxic miasma on lower tiers + pop Blight Cysts
        FromLegion(13, TrialsMode.PurgeInterrupt, TrialsTwist.RisingMiasma,
            TrialsFoeArchetype.Juggernaut, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.Cyst, TrialsHazardKind.MirePool, 155, 116),

        // 14: Thousand Sons - Hovering khopesh arrays + shatter True Rune-Seal to break ward
        FromLegion(14, TrialsMode.PrecisionConduit, TrialsTwist.PrismCipher,
            TrialsFoeArchetype.Psychic, TrialsFoeArchetype.Drone, TrialsFoeArchetype.Psychic,
            TrialsObjKind.RuneSeal, TrialsHazardKind.BladeOrbit, 150, 126),

        // 15: Sons of Horus - Speartip decapitation of marked Command Captain under timer
        FromLegion(15, TrialsMode.BloodArena, TrialsTwist.SpeartipOfficer,
            TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Spotter, TrialsHazardKind.Lance, 140, 136),

        // 16: Word Bearers - Interrupt 3 channeling Dark Obelisks before ritual completes
        FromLegion(16, TrialsMode.PurgeInterrupt, TrialsTwist.RitualRace,
            TrialsFoeArchetype.Psychic, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Psychic,
            TrialsObjKind.Obelisk, TrialsHazardKind.RiftSlash, 145, 124),

        // 17: Alpha Legion - Hydra Cipher: identify true counter-phase operative amid snipers
        FromLegion(17, TrialsMode.ShadowCipher, TrialsTwist.HydraDecoy,
            TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Marksman,
            TrialsObjKind.RuneSeal, TrialsHazardKind.Lance, 150, 134),

        // 18: Black Templars - Escort floating Consecrated Standard across 3 crusade checkpoints
        FromLegion(18, TrialsMode.MovingEscort, TrialsTwist.CrusadeBanner,
            TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Duelist, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Totem, TrialsHazardKind.ShockRing, 155, 144),

        // 19: Grey Knights - Protect Silver Aegis Ward while banishing upper/lower Warp Tears
        FromLegion(19, TrialsMode.BastionDefend, TrialsTwist.WarpTears,
            TrialsFoeArchetype.Psychic, TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Duelist,
            TrialsObjKind.WarpTear, TrialsHazardKind.RiftSlash, 155, 130),

        // 20: Deathwatch - Adaptive Kill-Team hunt: cycle through 3 counter-window aspects
        FromLegion(20, TrialsMode.BloodArena, TrialsTwist.AdaptiveAspect,
            TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.Spotter, TrialsHazardKind.Lance, 150, 132),

        // 21: Black Legion - Diagonal warp-rift cleaves + shatter Rift Anchors & Talon duel
        FromLegion(21, TrialsMode.HazardGauntlet, TrialsTwist.RiftCleave,
            TrialsFoeArchetype.Duelist, TrialsFoeArchetype.Psychic, TrialsFoeArchetype.Duelist,
            TrialsObjKind.RiftAnchor, TrialsHazardKind.RiftSlash, 150, 118),

        // 22: Blood Ravens - Escort Relic Servo-Skull across 3 archive waypoints vs scry beams
        FromLegion(22, TrialsMode.MovingEscort, TrialsTwist.RelicSkull,
            TrialsFoeArchetype.Psychic, TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Psychic,
            TrialsObjKind.RuneSeal, TrialsHazardKind.Lance, 155, 136),

        // 23: Carcharodons - Abyssal ripple stalkers + vertical jaw-lunge punish duel
        FromLegion(23, TrialsMode.PackHunt, TrialsTwist.AbyssalLunge,
            TrialsFoeArchetype.Stalker, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Stalker,
            TrialsObjKind.Totem, TrialsHazardKind.JawLunge, 145, 122),

        // 24: Imperial Guard - Hold firing trench vs infantry & heavy Tank Construct main cannon
        new(24, "Guard", TrialsMode.BastionDefend, TrialsTwist.TrenchTank,
            TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.Spotter, TrialsHazardKind.MortarZone,
            new Color(88, 102, 74), new Color(196, 184, 148), new Color(255, 194, 78),
            "Bolt", "Burst", 155, 130),

        // 25: Golden Guardians - Hall of Blades: high-speed 3-stance glaive precision duels
        new(25, "Guardians", TrialsMode.AerialCrucible, TrialsTwist.BladeStance,
            TrialsFoeArchetype.Duelist, TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Resonator, TrialsHazardKind.BladeOrbit,
            new Color(214, 168, 52), new Color(188, 38, 46), new Color(255, 244, 176),
            "Honours", "Cleave", 145, 126),

        // 26: Sisters of Faith - Consecrate 3 tiered Sacred Braziers amidst sweeping flame arcs
        new(26, "Sisters", TrialsMode.TacticalHold, TrialsTwist.SacredBraziers,
            TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Aerodiver,
            TrialsObjKind.ForgeVent, TrialsHazardKind.MagmaGeyser,
            new Color(218, 212, 202), new Color(172, 32, 42), new Color(255, 174, 62),
            "Melta", "Burst", 155, 128),

        // 27: Mechanists - Ordered Cog-Circuit (1 -> 2 -> 3) while vaulting live arc-tethers
        new(27, "Mechanists", TrialsMode.PrecisionConduit, TrialsTwist.OrderedCircuit,
            TrialsFoeArchetype.Drone, TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.ServoNode, TrialsHazardKind.Lance,
            new Color(148, 42, 38), new Color(188, 152, 76), new Color(96, 226, 255),
            "Servo", "Gauss", 150, 126),

        // 28: Titan Forge - Crack miniature Titan-Proxy void-shield via Capacitor Pylons
        new(28, "Titans", TrialsMode.PurgeInterrupt, TrialsTwist.VoidCapacitors,
            TrialsFoeArchetype.Drone, TrialsFoeArchetype.Juggernaut, TrialsFoeArchetype.TitanProxy,
            TrialsObjKind.Capacitor, TrialsHazardKind.Lance,
            new Color(74, 82, 96), new Color(224, 178, 52), new Color(102, 236, 255),
            "Overload", "Hammer", 160, 122),

        // 29: Chaos Undivided - Fourfold Warp Shift cycling Brass/Rot/Glass/Violet rules
        new(29, "Chaos", TrialsMode.TacticalHold, TrialsTwist.FourfoldShift,
            TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Psychic, TrialsFoeArchetype.Duelist,
            TrialsObjKind.Obelisk, TrialsHazardKind.RiftSlash,
            new Color(88, 32, 78), new Color(184, 146, 62), new Color(238, 66, 122),
            "Warp", "Rift", 155, 118),

        // 30: Tyranid Hive - Sever glowing Synapse Brood-Nodes to shock swarming broods
        new(30, "Hive", TrialsMode.PackHunt, TrialsTwist.SynapseSever,
            TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Juggernaut,
            TrialsObjKind.Synapse, TrialsHazardKind.MirePool,
            new Color(128, 72, 138), new Color(216, 204, 172), new Color(166, 242, 78),
            "Chitin", "Spit", 150, 124),

        // 31: Tomb Dynasty - Shatter 5s Reanimation Cores & Crypt Anchors to stop revival
        new(31, "Tomb", TrialsMode.PurgeInterrupt, TrialsTwist.ReanimationLock,
            TrialsFoeArchetype.Marksman, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.Psychic,
            TrialsObjKind.ReanimCore, TrialsHazardKind.Lance,
            new Color(44, 68, 56), new Color(156, 132, 78), new Color(84, 255, 134),
            "Gauss", "Split", 155, 128),

        // 32: Orc Scrap - Spiked Scrap-Buggies tear across lanes & stall for engine smash
        new(32, "Orc", TrialsMode.RelayChase, TrialsTwist.ScrapStampede,
            TrialsFoeArchetype.ScrapRig, TrialsFoeArchetype.Vanguard, TrialsFoeArchetype.ScrapRig,
            TrialsObjKind.Spotter, TrialsHazardKind.MortarZone,
            new Color(74, 126, 48), new Color(172, 86, 44), new Color(255, 198, 56),
            "Roar", "Saw", 145, 120),

        // 33: Azure Cadre - Shoot down Marker-Drones to cancel Battlesuit railgun locks
        new(33, "Azure", TrialsMode.AerialCrucible, TrialsTwist.MarkerlightLock,
            TrialsFoeArchetype.Drone, TrialsFoeArchetype.Aerodiver, TrialsFoeArchetype.Aerodiver,
            TrialsObjKind.Spotter, TrialsHazardKind.Lance,
            new Color(48, 126, 198), new Color(224, 232, 240), new Color(96, 246, 255),
            "Lock", "Las", 150, 122)
    ];
}
