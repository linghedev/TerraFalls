using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Ascension;

public enum RegaliaHelmStyle : byte
{
    HoodedWing = 0,       // 00 Dark Angels
    PlumeTopknot = 1,     // 01 White Scars
    WolfSnout = 2,        // 02 Space Wolves
    BastionCrest = 3,     // 03 Imperial Fists
    HaloMask = 4,         // 04 Blood Angels
    BionicOptic = 5,      // 05 Iron Hands
    CenturionCrest = 6,   // 06 Ultramarines
    DrakeBrazier = 7,     // 07 Salamanders
    CorvusBeak = 8,       // 08 Raven Guard
    AristocratPlume = 9,  // 09 Emperor's Children
    IronGrate = 10,       // 10 Iron Warriors
    BatTerror = 11,       // 11 Night Lords
    ButcherEars = 12,     // 12 World Eaters
    PlagueHorn = 13,      // 13 Death Guard
    NemesCrown = 14,      // 14 Thousand Sons
    WarmasterTopknot = 15,// 15 Sons of Horus
    HornedScript = 16,    // 16 Word Bearers
    HydraCrest = 17,      // 17 Alpha Legion
    CrusaderGreathelm = 18,// 18 Black Templars
    AegisHood = 19,       // 19 Grey Knights
    TargeterOptic = 20,   // 20 Deathwatch
    TuskDespoiler = 21,   // 21 Black Legion
    LibrariusHood = 22,   // 22 Blood Ravens
    SharkFin = 23,        // 23 Carcharodons
    GuardGoggles = 24,    // 24 Imperial Guard
    CustodesCone = 25,    // 25 Golden Guardians (Custodes)
    SisterFleur = 26,     // 26 Sisters of Battle
    SkitariiHood = 27,    // 27 Mechanicus
    TitanBattlement = 28, // 28 Titan Legion
    ChaosHorns = 29,      // 29 Chaos Undivided
    HiveMandible = 30,    // 30 Tyranid Hive
    TombDeathmask = 31,   // 31 Necron Tomb
    OrkIronJaw = 32,      // 32 Ork Scrap
    TauBattlesuit = 33    // 33 Azure Battlesuit (Tau)
}

public enum RegaliaBackStyle : byte
{
    MonasticCloak = 0,
    SpeedSash = 1,
    WolfPelt = 2,
    BastionPack = 3,
    FeatheredWings = 4,
    ServoStruts = 5,
    CommandCape = 6,
    FlameBraziers = 7,
    ShadowCloak = 8,
    VioletCape = 9,
    SiegeAmmoPack = 10,
    TerrorCloak = 11,
    TrophyChainRack = 12,
    CenserTank = 13,
    PsychicHaloDisc = 14,
    SpikedMantle = 15,
    ScriptRibbons = 16,
    ScaleCloak = 17,
    CrusadeCapeHalo = 18,
    AegisBookRack = 19,
    SensorAntenna = 20,
    SpikedTrophyCape = 21,
    RelicScrollMantle = 22,
    DorsalFinSpine = 23,
    VoxRadioPack = 24,
    PraetorianCape = 25,
    FleurHaloMantle = 26,
    Mechadendrites = 27,
    TitanCarapace = 28,
    ChaosStarMantle = 29,
    HiveBioChimneys = 30,
    TombPhaseRibs = 31,
    OrkExhaustBosspole = 32,
    TauJetFinsDrone = 33
}

public enum RegaliaChestStyle : byte
{
    AquilaStandard = 0,
    TabardRobe = 1,
    HazardSiege = 2,
    RunicOrnate = 3,
    RibbedBionic = 4,
    SpikedChaos = 5,
    FlakTactical = 6,
    CorsetFleur = 7,
    ReactorFortress = 8,
    BioChitin = 9,
    TombCartouche = 10,
    ScrapChecker = 11,
    SeptBattlesuit = 12
}

public enum RegaliaShoulderStyle : byte
{
    ClassicTrim = 0,
    WingedCrest = 1,
    FurCollared = 2,
    BlockBastion = 3,
    BoltedIron = 4,
    ScaledDrake = 5,
    SpikedBarbed = 6,
    HazardSpiked = 7,
    AsymmetricSilver = 8,
    TallAuramite = 9,
    CompactFlak = 10,
    BioCarapace = 11,
    AngularNecro = 12,
    ScrapMismatched = 13,
    WideSeptShield = 14
}

public enum RegaliaLegStyle : byte
{
    ClassicGreaves = 0,
    TabardGreaves = 1,
    HeavySabatons = 2,
    AgileStride = 3,
    BionicPistons = 4,
    ClawedTreads = 5,
    FlakBoots = 6,
    BioDigitigrade = 7,
    SkeletalMetal = 8,
    ScrapStompas = 9,
    BattlesuitReverse = 10
}

public enum RegaliaSetTrait : byte
{
    DarkAngelsPlasma = 0,
    WhiteScarsVelocity = 1,
    SpaceWolvesFrostHunt = 2,
    ImperialFistsBastion = 3,
    BloodAngelsAerial = 4,
    IronHandsBionic = 5,
    UltramarinesCodex = 6,
    SalamandersFlame = 7,
    RavenGuardShadow = 8,
    EmperorsChildrenPerfection = 9,
    IronWarriorsSiege = 10,
    NightLordsTerror = 11,
    WorldEatersBloodlust = 12,
    DeathGuardBlight = 13,
    ThousandSonsArcana = 14,
    SonsOfHorusSpeartip = 15,
    WordBearersLitany = 16,
    AlphaLegionMirage = 17,
    BlackTemplarsCrusade = 18,
    GreyKnightsSanctic = 19,
    DeathwatchXenosBane = 20,
    BlackLegionDespoiler = 21,
    BloodRavensReliquary = 22,
    CarcharodonsApex = 23,
    ImperialGuardVolley = 24,
    CustodesGoldenSurge = 25,
    SistersFaithAegis = 26,
    MechanicusArcRetaliate = 27,
    TitanShatterEngine = 28,
    ChaosRuinousSiphon = 29,
    TyranidBioSwarm = 30,
    NecronLivingMetal = 31,
    OrkWaaaghFrenzy = 32,
    TauLongRangeLock = 33
}

public enum RegaliaDamageFocus : byte
{
    Generic = 0,
    Melee = 1,
    Ranged = 2,
    Magic = 3,
    Summon = 4
}

public sealed class RegaliaSpec
{
    public int Id { get; }
    public string Key { get; }

    // 6-color disciplined pixel-art palette: bold dark ink + 3-value ramp + trim + 1 hot accent
    public Color Outline { get; }
    public Color Shade { get; }
    public Color Mid { get; }
    public Color Light { get; }
    public Color Trim { get; }
    public Color Accent { get; }

    // Silhouette geometry selectors
    public RegaliaHelmStyle HelmStyle { get; }
    public RegaliaBackStyle BackStyle { get; }
    public RegaliaChestStyle ChestStyle { get; }
    public RegaliaShoulderStyle ShoulderStyle { get; }
    public RegaliaLegStyle LegStyle { get; }

    // Suit integration & mobility
    public bool HeavySuit { get; }
    public bool GrantJumpJets { get; }
    public int WingTimeBonus { get; }
    public int Rarity { get; }

    // Defense per piece
    public int HelmDef { get; }
    public int BodyDef { get; }
    public int LegsDef { get; }

    // Damage classes
    public RegaliaDamageFocus PrimaryFocus { get; }
    public RegaliaDamageFocus SecondaryFocus { get; }

    // Piece stats
    public float HelmCrit { get; }
    public int HelmPen { get; }
    public int HelmMana { get; }
    public int HelmMinions { get; }
    public bool HelmNightVision { get; }
    public bool HelmDetectCreature { get; }

    public float BodyDmg { get; }
    public int BodyLife { get; }
    public float BodyEndurance { get; }
    public int BodyMinions { get; }

    public float LegsMoveSpeed { get; }
    public float LegsJumpBoost { get; }
    public float LegsAttackSpeed { get; }
    public float LegsCrit { get; }

    // Set stats & immunities
    public float SetPrimaryDmg { get; }
    public float SetSecondaryDmg { get; }
    public int SetDef { get; }
    public float SetEndurance { get; }
    public int SetPen { get; }
    public float SetCrit { get; }
    public float SetMoveSpeed { get; }
    public float SetAttackSpeed { get; }
    public int SetLifeRegen { get; }
    public int SetManaBonus { get; }
    public float SetManaCostReduce { get; }
    public int SetMinions { get; }
    public int SetSentries { get; }
    public int SetAggro { get; }
    public bool SetAmmoSave { get; }
    public bool SetFireImmune { get; }
    public bool SetPoisonImmune { get; }
    public bool SetChaosImmune { get; }
    public bool SetWaterFreedom { get; }
    public RegaliaSetTrait Trait { get; }

    internal RegaliaSpec(
        int id, string key,
        Color primary, Color trim, Color accent,
        RegaliaHelmStyle helmStyle, RegaliaBackStyle backStyle,
        RegaliaChestStyle chestStyle, RegaliaShoulderStyle shoulderStyle, RegaliaLegStyle legStyle,
        bool heavySuit, bool grantJumpJets, int wingTimeBonus, int rarity,
        int helmDef, int bodyDef, int legsDef,
        RegaliaDamageFocus primaryFocus, RegaliaDamageFocus secondaryFocus,
        float helmCrit, int helmPen, int helmMana, int helmMinions, bool nightVision, bool detectCreature,
        float bodyDmg, int bodyLife, float bodyEndurance, int bodyMinions,
        float legsMoveSpeed, float legsJumpBoost, float legsAttackSpeed, float legsCrit,
        float setPrimaryDmg, float setSecondaryDmg, int setDef, float setEndurance, int setPen,
        float setCrit, float setMoveSpeed, float setAttackSpeed, int setLifeRegen,
        int setManaBonus, float setManaCostReduce, int setMinions, int setSentries, int setAggro,
        bool ammoSave, bool fireImmune, bool poisonImmune, bool chaosImmune, bool waterFreedom,
        RegaliaSetTrait trait,
        Color? customOutline = null)
    {
        Id = id;
        Key = key;

        // Build clean 3-value ramp + bold dark ink outline from primary color
        Outline = customOutline ?? new Color(
            (byte)Math.Clamp((int)(primary.R * 0.22f) + 8, 12, 34),
            (byte)Math.Clamp((int)(primary.G * 0.22f) + 8, 12, 34),
            (byte)Math.Clamp((int)(primary.B * 0.24f) + 12, 16, 40));
        Shade = Color.Lerp(primary, Outline, 0.42f);
        Mid = primary;
        Light = Color.Lerp(primary, Color.White, 0.30f);
        Trim = trim;
        Accent = accent;

        HelmStyle = helmStyle;
        BackStyle = backStyle;
        ChestStyle = chestStyle;
        ShoulderStyle = shoulderStyle;
        LegStyle = legStyle;

        HeavySuit = heavySuit;
        GrantJumpJets = grantJumpJets;
        WingTimeBonus = wingTimeBonus;
        Rarity = rarity;

        HelmDef = helmDef;
        BodyDef = bodyDef;
        LegsDef = legsDef;

        PrimaryFocus = primaryFocus;
        SecondaryFocus = secondaryFocus;

        HelmCrit = helmCrit;
        HelmPen = helmPen;
        HelmMana = helmMana;
        HelmMinions = helmMinions;
        HelmNightVision = nightVision;
        HelmDetectCreature = detectCreature;

        BodyDmg = bodyDmg;
        BodyLife = bodyLife;
        BodyEndurance = bodyEndurance;
        BodyMinions = bodyMinions;

        LegsMoveSpeed = legsMoveSpeed;
        LegsJumpBoost = legsJumpBoost;
        LegsAttackSpeed = legsAttackSpeed;
        LegsCrit = legsCrit;

        SetPrimaryDmg = setPrimaryDmg;
        SetSecondaryDmg = setSecondaryDmg;
        SetDef = setDef;
        SetEndurance = setEndurance;
        SetPen = setPen;
        SetCrit = setCrit;
        SetMoveSpeed = setMoveSpeed;
        SetAttackSpeed = setAttackSpeed;
        SetLifeRegen = setLifeRegen;
        SetManaBonus = setManaBonus;
        SetManaCostReduce = setManaCostReduce;
        SetMinions = setMinions;
        SetSentries = setSentries;
        SetAggro = setAggro;
        SetAmmoSave = ammoSave;
        SetFireImmune = fireImmune;
        SetPoisonImmune = poisonImmune;
        SetChaosImmune = chaosImmune;
        SetWaterFreedom = waterFreedom;
        Trait = trait;
    }

    public DamageClass ResolvedPrimaryClass => ResolveClass(PrimaryFocus);
    public DamageClass ResolvedSecondaryClass => ResolveClass(SecondaryFocus);

    internal static DamageClass ResolveClass(RegaliaDamageFocus focus) => focus switch
    {
        RegaliaDamageFocus.Melee => DamageClass.Melee,
        RegaliaDamageFocus.Ranged => DamageClass.Ranged,
        RegaliaDamageFocus.Magic => DamageClass.Magic,
        RegaliaDamageFocus.Summon => DamageClass.Summon,
        _ => DamageClass.Generic
    };
}

public static class RegaliaCatalog
{
    public const int FactionCount = 34;

    private static readonly int[,] _itemTypes = new int[FactionCount, 3];
    private static readonly Dictionary<int, (int Faction, int Slot)> _reverse = new(FactionCount * 3);

    public static readonly RegaliaSpec[] All =
    [
        // 00: Dark Angels — Plasma Precision & Hooded Winged Regalia
        new(0, "DarkAngels",
            new Color(24, 82, 52), new Color(218, 206, 168), new Color(76, 248, 168),
            RegaliaHelmStyle.HoodedWing, RegaliaBackStyle.MonasticCloak,
            RegaliaChestStyle.TabardRobe, RegaliaShoulderStyle.WingedCrest, RegaliaLegStyle.TabardGreaves,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 45, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 19, legsDef: 15,
            RegaliaDamageFocus.Ranged, RegaliaDamageFocus.Generic,
            helmCrit: 8f, helmPen: 6, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: false,
            bodyDmg: 0.10f, bodyLife: 20, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.14f, legsJumpBoost: 0.8f, legsAttackSpeed: 0.04f, legsCrit: 5f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0f, setDef: 8, setEndurance: 0.08f, setPen: 10,
            setCrit: 6f, setMoveSpeed: 0.06f, setAttackSpeed: 0f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: true, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.DarkAngelsPlasma),

        // 01: White Scars — High-Velocity Storm Raider
        new(1, "WhiteScars",
            new Color(216, 222, 228), new Color(192, 36, 42), new Color(110, 234, 255),
            RegaliaHelmStyle.PlumeTopknot, RegaliaBackStyle.SpeedSash,
            RegaliaChestStyle.AquilaStandard, RegaliaShoulderStyle.ClassicTrim, RegaliaLegStyle.AgileStride,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 75, rarity: ItemRarityID.Yellow,
            helmDef: 13, bodyDef: 17, legsDef: 15,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Ranged,
            helmCrit: 7f, helmPen: 4, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.09f, bodyLife: 0, bodyEndurance: 0.03f, bodyMinions: 0,
            legsMoveSpeed: 0.22f, legsJumpBoost: 1.8f, legsAttackSpeed: 0.08f, legsCrit: 5f,
            setPrimaryDmg: 0.14f, setSecondaryDmg: 0.10f, setDef: 6, setEndurance: 0.06f, setPen: 6,
            setCrit: 5f, setMoveSpeed: 0.14f, setAttackSpeed: 0.10f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.WhiteScarsVelocity, new Color(30, 32, 42)),

        // 02: Space Wolves — Fenrisian Frost-Hunt Berserker
        new(2, "SpaceWolves",
            new Color(102, 134, 162), new Color(224, 184, 72), new Color(135, 228, 255),
            RegaliaHelmStyle.WolfSnout, RegaliaBackStyle.WolfPelt,
            RegaliaChestStyle.RunicOrnate, RegaliaShoulderStyle.FurCollared, RegaliaLegStyle.ClawedTreads,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 45, rarity: ItemRarityID.Yellow,
            helmDef: 15, bodyDef: 19, legsDef: 15,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Generic,
            helmCrit: 7f, helmPen: 5, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 20, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.16f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.08f, legsCrit: 4f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 8, setEndurance: 0.08f, setPen: 8,
            setCrit: 6f, setMoveSpeed: 0.08f, setAttackSpeed: 0.12f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 100,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.SpaceWolvesFrostHunt),

        // 03: Imperial Fists — Unyielding Praetorian Fortress (Terminator-tier)
        new(3, "ImperialFists",
            new Color(216, 166, 36), new Color(36, 36, 44), new Color(255, 224, 118),
            RegaliaHelmStyle.BastionCrest, RegaliaBackStyle.BastionPack,
            RegaliaChestStyle.ReactorFortress, RegaliaShoulderStyle.BlockBastion, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: false, wingTimeBonus: 25, rarity: ItemRarityID.Yellow,
            helmDef: 20, bodyDef: 28, legsDef: 21,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Ranged,
            helmCrit: 6f, helmPen: 6, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 60, bodyEndurance: 0.06f, bodyMinions: 0,
            legsMoveSpeed: 0.06f, legsJumpBoost: 0.4f, legsAttackSpeed: 0f, legsCrit: 4f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0f, setDef: 12, setEndurance: 0.12f, setPen: 10,
            setCrit: 5f, setMoveSpeed: 0f, setAttackSpeed: 0f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 1, setAggro: 300,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.ImperialFistsBastion, new Color(28, 22, 16)),

        // 04: Blood Angels — Winged Sanguinary Assault
        new(4, "BloodAngels",
            new Color(182, 28, 36), new Color(234, 188, 74), new Color(255, 118, 66),
            RegaliaHelmStyle.HaloMask, RegaliaBackStyle.FeatheredWings,
            RegaliaChestStyle.RunicOrnate, RegaliaShoulderStyle.WingedCrest, RegaliaLegStyle.AgileStride,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 90, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 19, legsDef: 15,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Generic,
            helmCrit: 8f, helmPen: 5, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.11f, bodyLife: 20, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.16f, legsJumpBoost: 2.0f, legsAttackSpeed: 0.08f, legsCrit: 5f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 8, setEndurance: 0.08f, setPen: 8,
            setCrit: 6f, setMoveSpeed: 0.10f, setAttackSpeed: 0.08f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.BloodAngelsAerial),

        // 05: Iron Hands — Bionic Servo-Aegis (Terminator-tier)
        new(5, "IronHands",
            new Color(54, 60, 72), new Color(182, 194, 208), new Color(102, 206, 255),
            RegaliaHelmStyle.BionicOptic, RegaliaBackStyle.ServoStruts,
            RegaliaChestStyle.RibbedBionic, RegaliaShoulderStyle.BoltedIron, RegaliaLegStyle.BionicPistons,
            heavySuit: true, grantJumpJets: false, wingTimeBonus: 30, rarity: ItemRarityID.Yellow,
            helmDef: 19, bodyDef: 27, legsDef: 20,
            RegaliaDamageFocus.Ranged, RegaliaDamageFocus.Generic,
            helmCrit: 7f, helmPen: 8, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 50, bodyEndurance: 0.06f, bodyMinions: 0,
            legsMoveSpeed: 0.08f, legsJumpBoost: 0.5f, legsAttackSpeed: 0.04f, legsCrit: 4f,
            setPrimaryDmg: 0.14f, setSecondaryDmg: 0.06f, setDef: 10, setEndurance: 0.12f, setPen: 12,
            setCrit: 5f, setMoveSpeed: 0f, setAttackSpeed: 0f, setLifeRegen: 3,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 1, setAggro: 200,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.IronHandsBionic),

        // 06: Ultramarines — Codex Tactical Exemplar
        new(6, "Ultramarines",
            new Color(34, 84, 170), new Color(230, 186, 74), new Color(116, 198, 255),
            RegaliaHelmStyle.CenturionCrest, RegaliaBackStyle.CommandCape,
            RegaliaChestStyle.AquilaStandard, RegaliaShoulderStyle.ClassicTrim, RegaliaLegStyle.TabardGreaves,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 50, rarity: ItemRarityID.Yellow,
            helmDef: 15, bodyDef: 20, legsDef: 16,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Ranged,
            helmCrit: 8f, helmPen: 6, helmMana: 20, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 25, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.15f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.06f, legsCrit: 5f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0f, setDef: 9, setEndurance: 0.09f, setPen: 10,
            setCrit: 8f, setMoveSpeed: 0.08f, setAttackSpeed: 0.06f, setLifeRegen: 2,
            setManaBonus: 20, setManaCostReduce: 0.12f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: true, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.UltramarinesCodex),

        // 07: Salamanders — Promethean Drake-Forge Plate (Terminator-tier)
        new(7, "Salamanders",
            new Color(34, 126, 58), new Color(226, 150, 40), new Color(255, 134, 42),
            RegaliaHelmStyle.DrakeBrazier, RegaliaBackStyle.FlameBraziers,
            RegaliaChestStyle.RunicOrnate, RegaliaShoulderStyle.ScaledDrake, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: true, wingTimeBonus: 35, rarity: ItemRarityID.Yellow,
            helmDef: 19, bodyDef: 26, legsDef: 20,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Melee,
            helmCrit: 7f, helmPen: 6, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.10f, bodyLife: 50, bodyEndurance: 0.05f, bodyMinions: 0,
            legsMoveSpeed: 0.10f, legsJumpBoost: 0.6f, legsAttackSpeed: 0.04f, legsCrit: 4f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0f, setDef: 10, setEndurance: 0.11f, setPen: 10,
            setCrit: 5f, setMoveSpeed: 0.04f, setAttackSpeed: 0f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 160,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.SalamandersFlame),

        // 08: Raven Guard — Corvus Shadow-Wraith Recon
        new(8, "RavenGuard",
            new Color(40, 44, 58), new Color(192, 200, 216), new Color(142, 134, 245),
            RegaliaHelmStyle.CorvusBeak, RegaliaBackStyle.ShadowCloak,
            RegaliaChestStyle.FlakTactical, RegaliaShoulderStyle.ClassicTrim, RegaliaLegStyle.AgileStride,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 80, rarity: ItemRarityID.Yellow,
            helmDef: 13, bodyDef: 17, legsDef: 14,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Ranged,
            helmCrit: 10f, helmPen: 8, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 0, bodyEndurance: 0.03f, bodyMinions: 0,
            legsMoveSpeed: 0.20f, legsJumpBoost: 1.6f, legsAttackSpeed: 0.08f, legsCrit: 7f,
            setPrimaryDmg: 0.14f, setSecondaryDmg: 0.10f, setDef: 6, setEndurance: 0.06f, setPen: 14,
            setCrit: 10f, setMoveSpeed: 0.12f, setAttackSpeed: 0.06f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: -500,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.RavenGuardShadow),

        // 09: Emperor's Children — Cacophony Duelist Plate
        new(9, "EmperorsChildren",
            new Color(140, 44, 154), new Color(234, 190, 76), new Color(255, 112, 214),
            RegaliaHelmStyle.AristocratPlume, RegaliaBackStyle.VioletCape,
            RegaliaChestStyle.RunicOrnate, RegaliaShoulderStyle.WingedCrest, RegaliaLegStyle.AgileStride,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 65, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 15,
            RegaliaDamageFocus.Magic, RegaliaDamageFocus.Melee,
            helmCrit: 9f, helmPen: 5, helmMana: 30, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.10f, bodyLife: 0, bodyEndurance: 0.03f, bodyMinions: 0,
            legsMoveSpeed: 0.18f, legsJumpBoost: 1.2f, legsAttackSpeed: 0.10f, legsCrit: 6f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0.12f, setDef: 6, setEndurance: 0.06f, setPen: 8,
            setCrit: 8f, setMoveSpeed: 0.10f, setAttackSpeed: 0.12f, setLifeRegen: 1,
            setManaBonus: 40, setManaCostReduce: 0.12f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.EmperorsChildrenPerfection),

        // 10: Iron Warriors — Siege Breaker Hazard Plate (Terminator-tier)
        new(10, "IronWarriors",
            new Color(98, 104, 114), new Color(228, 180, 36), new Color(255, 156, 56),
            RegaliaHelmStyle.IronGrate, RegaliaBackStyle.SiegeAmmoPack,
            RegaliaChestStyle.HazardSiege, RegaliaShoulderStyle.HazardSpiked, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: false, wingTimeBonus: 25, rarity: ItemRarityID.Yellow,
            helmDef: 19, bodyDef: 27, legsDef: 20,
            RegaliaDamageFocus.Ranged, RegaliaDamageFocus.Generic,
            helmCrit: 7f, helmPen: 10, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.11f, bodyLife: 45, bodyEndurance: 0.05f, bodyMinions: 0,
            legsMoveSpeed: 0.08f, legsJumpBoost: 0.4f, legsAttackSpeed: 0.04f, legsCrit: 4f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 10, setEndurance: 0.10f, setPen: 16,
            setCrit: 6f, setMoveSpeed: 0f, setAttackSpeed: 0.04f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 1, setAggro: 220,
            ammoSave: true, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.IronWarriorsSiege),

        // 11: Night Lords — Nostraman Midnight Terror Plate
        new(11, "NightLords",
            new Color(30, 44, 102), new Color(172, 36, 48), new Color(112, 178, 255),
            RegaliaHelmStyle.BatTerror, RegaliaBackStyle.TerrorCloak,
            RegaliaChestStyle.SpikedChaos, RegaliaShoulderStyle.SpikedBarbed, RegaliaLegStyle.ClawedTreads,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 75, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 15,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Generic,
            helmCrit: 9f, helmPen: 6, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 10, bodyEndurance: 0.03f, bodyMinions: 0,
            legsMoveSpeed: 0.18f, legsJumpBoost: 1.5f, legsAttackSpeed: 0.08f, legsCrit: 6f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0f, setDef: 7, setEndurance: 0.07f, setPen: 10,
            setCrit: 8f, setMoveSpeed: 0.10f, setAttackSpeed: 0.08f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: -250,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.NightLordsTerror),

        // 12: World Eaters — Butcher's Nails Bloodplate
        new(12, "WorldEaters",
            new Color(158, 24, 30), new Color(200, 146, 54), new Color(255, 68, 52),
            RegaliaHelmStyle.ButcherEars, RegaliaBackStyle.TrophyChainRack,
            RegaliaChestStyle.SpikedChaos, RegaliaShoulderStyle.SpikedBarbed, RegaliaLegStyle.ClawedTreads,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 45, rarity: ItemRarityID.Yellow,
            helmDef: 15, bodyDef: 19, legsDef: 15,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Generic,
            helmCrit: 8f, helmPen: 8, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.12f, bodyLife: 30, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.16f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.12f, legsCrit: 5f,
            setPrimaryDmg: 0.20f, setSecondaryDmg: 0f, setDef: 6, setEndurance: 0.08f, setPen: 10,
            setCrit: 6f, setMoveSpeed: 0.10f, setAttackSpeed: 0.14f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 220,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.WorldEatersBloodlust),

        // 13: Death Guard — Disgustingly Resilient Plagueplate (Terminator-tier)
        new(13, "DeathGuard",
            new Color(102, 124, 68), new Color(166, 136, 66), new Color(142, 232, 86),
            RegaliaHelmStyle.PlagueHorn, RegaliaBackStyle.CenserTank,
            RegaliaChestStyle.RibbedBionic, RegaliaShoulderStyle.SpikedBarbed, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: false, wingTimeBonus: 20, rarity: ItemRarityID.Yellow,
            helmDef: 20, bodyDef: 28, legsDef: 21,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Magic,
            helmCrit: 5f, helmPen: 6, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.09f, bodyLife: 70, bodyEndurance: 0.07f, bodyMinions: 0,
            legsMoveSpeed: 0.05f, legsJumpBoost: 0.3f, legsAttackSpeed: 0f, legsCrit: 4f,
            setPrimaryDmg: 0.14f, setSecondaryDmg: 0f, setDef: 12, setEndurance: 0.14f, setPen: 8,
            setCrit: 4f, setMoveSpeed: 0f, setAttackSpeed: 0f, setLifeRegen: 5,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 250,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.DeathGuardBlight),

        // 14: Thousand Sons — Rubric Arcana Regalia
        new(14, "ThousandSons",
            new Color(26, 120, 152), new Color(228, 186, 72), new Color(94, 244, 255),
            RegaliaHelmStyle.NemesCrown, RegaliaBackStyle.PsychicHaloDisc,
            RegaliaChestStyle.TabardRobe, RegaliaShoulderStyle.WingedCrest, RegaliaLegStyle.TabardGreaves,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 65, rarity: ItemRarityID.Yellow,
            helmDef: 13, bodyDef: 17, legsDef: 14,
            RegaliaDamageFocus.Magic, RegaliaDamageFocus.Generic,
            helmCrit: 9f, helmPen: 6, helmMana: 60, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.11f, bodyLife: 0, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.14f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.06f, legsCrit: 6f,
            setPrimaryDmg: 0.22f, setSecondaryDmg: 0f, setDef: 7, setEndurance: 0.08f, setPen: 12,
            setCrit: 10f, setMoveSpeed: 0.06f, setAttackSpeed: 0f, setLifeRegen: 1,
            setManaBonus: 80, setManaCostReduce: 0.20f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.ThousandSonsArcana),

        // 15: Sons of Horus — Warmaster Speartip Plate (Terminator-tier)
        new(15, "SonsOfHorus",
            new Color(52, 128, 114), new Color(228, 184, 74), new Color(120, 246, 208),
            RegaliaHelmStyle.WarmasterTopknot, RegaliaBackStyle.SpikedMantle,
            RegaliaChestStyle.SpikedChaos, RegaliaShoulderStyle.SpikedBarbed, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: true, wingTimeBonus: 45, rarity: ItemRarityID.Cyan,
            helmDef: 19, bodyDef: 26, legsDef: 20,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Melee,
            helmCrit: 9f, helmPen: 10, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.11f, bodyLife: 50, bodyEndurance: 0.05f, bodyMinions: 0,
            legsMoveSpeed: 0.12f, legsJumpBoost: 0.8f, legsAttackSpeed: 0.06f, legsCrit: 6f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 10, setEndurance: 0.11f, setPen: 14,
            setCrit: 8f, setMoveSpeed: 0.06f, setAttackSpeed: 0.06f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 180,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.SonsOfHorusSpeartip),

        // 16: Word Bearers — Dark Litany Covenant Plate
        new(16, "WordBearers",
            new Color(126, 24, 40), new Color(84, 86, 98), new Color(242, 74, 128),
            RegaliaHelmStyle.HornedScript, RegaliaBackStyle.ScriptRibbons,
            RegaliaChestStyle.TabardRobe, RegaliaShoulderStyle.SpikedBarbed, RegaliaLegStyle.TabardGreaves,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 55, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 15,
            RegaliaDamageFocus.Magic, RegaliaDamageFocus.Summon,
            helmCrit: 8f, helmPen: 6, helmMana: 40, helmMinions: 1, nightVision: false, detectCreature: false,
            bodyDmg: 0.10f, bodyLife: 10, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.14f, legsJumpBoost: 0.9f, legsAttackSpeed: 0.05f, legsCrit: 5f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0.14f, setDef: 7, setEndurance: 0.08f, setPen: 10,
            setCrit: 6f, setMoveSpeed: 0.06f, setAttackSpeed: 0f, setLifeRegen: 1,
            setManaBonus: 60, setManaCostReduce: 0.15f, setMinions: 1, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.WordBearersLitany),

        // 17: Alpha Legion — Hydra Ghost-Scale Plate
        new(17, "AlphaLegion",
            new Color(28, 126, 136), new Color(178, 202, 212), new Color(96, 248, 214),
            RegaliaHelmStyle.HydraCrest, RegaliaBackStyle.ScaleCloak,
            RegaliaChestStyle.FlakTactical, RegaliaShoulderStyle.ScaledDrake, RegaliaLegStyle.AgileStride,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 65, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 15,
            RegaliaDamageFocus.Ranged, RegaliaDamageFocus.Generic,
            helmCrit: 10f, helmPen: 8, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 10, bodyEndurance: 0.03f, bodyMinions: 0,
            legsMoveSpeed: 0.18f, legsJumpBoost: 1.3f, legsAttackSpeed: 0.06f, legsCrit: 7f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0f, setDef: 7, setEndurance: 0.07f, setPen: 14,
            setCrit: 8f, setMoveSpeed: 0.10f, setAttackSpeed: 0.05f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: -450,
            ammoSave: true, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.AlphaLegionMirage),

        // 18: Black Templars — Eternal Crusader Greatplate
        new(18, "BlackTemplars",
            new Color(34, 36, 46), new Color(232, 234, 240), new Color(255, 216, 102),
            RegaliaHelmStyle.CrusaderGreathelm, RegaliaBackStyle.CrusadeCapeHalo,
            RegaliaChestStyle.TabardRobe, RegaliaShoulderStyle.ClassicTrim, RegaliaLegStyle.TabardGreaves,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 45, rarity: ItemRarityID.Yellow,
            helmDef: 16, bodyDef: 21, legsDef: 16,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Generic,
            helmCrit: 7f, helmPen: 6, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.11f, bodyLife: 35, bodyEndurance: 0.05f, bodyMinions: 0,
            legsMoveSpeed: 0.15f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.09f, legsCrit: 5f,
            setPrimaryDmg: 0.20f, setSecondaryDmg: 0f, setDef: 10, setEndurance: 0.10f, setPen: 10,
            setCrit: 6f, setMoveSpeed: 0.08f, setAttackSpeed: 0.10f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 200,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.BlackTemplarsCrusade),

        // 19: Grey Knights — Sanctic Aegis Terminator Plate (Terminator-tier)
        new(19, "GreyKnights",
            new Color(160, 176, 198), new Color(228, 188, 86), new Color(128, 228, 255),
            RegaliaHelmStyle.AegisHood, RegaliaBackStyle.AegisBookRack,
            RegaliaChestStyle.RunicOrnate, RegaliaShoulderStyle.TallAuramite, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: true, wingTimeBonus: 55, rarity: ItemRarityID.Cyan,
            helmDef: 19, bodyDef: 27, legsDef: 20,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Magic,
            helmCrit: 8f, helmPen: 8, helmMana: 40, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 50, bodyEndurance: 0.06f, bodyMinions: 0,
            legsMoveSpeed: 0.12f, legsJumpBoost: 0.9f, legsAttackSpeed: 0.06f, legsCrit: 5f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0.16f, setDef: 10, setEndurance: 0.12f, setPen: 12,
            setCrit: 6f, setMoveSpeed: 0.06f, setAttackSpeed: 0.06f, setLifeRegen: 2,
            setManaBonus: 60, setManaCostReduce: 0.15f, setMinions: 0, setSentries: 0, setAggro: 160,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.GreyKnightsSanctic, new Color(24, 28, 38)),

        // 20: Deathwatch — Ordo Xenos Kill-Team Plate
        new(20, "Deathwatch",
            new Color(34, 38, 48), new Color(202, 210, 222), new Color(242, 72, 68),
            RegaliaHelmStyle.TargeterOptic, RegaliaBackStyle.SensorAntenna,
            RegaliaChestStyle.FlakTactical, RegaliaShoulderStyle.AsymmetricSilver, RegaliaLegStyle.FlakBoots,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 55, rarity: ItemRarityID.Yellow,
            helmDef: 15, bodyDef: 19, legsDef: 15,
            RegaliaDamageFocus.Ranged, RegaliaDamageFocus.Generic,
            helmCrit: 10f, helmPen: 10, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 20, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.16f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.06f, legsCrit: 6f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 8, setEndurance: 0.08f, setPen: 14,
            setCrit: 10f, setMoveSpeed: 0.08f, setAttackSpeed: 0.06f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: true, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.DeathwatchXenosBane),

        // 21: Black Legion — Despoiler Warmaster Plate (Terminator-tier)
        new(21, "BlackLegion",
            new Color(30, 28, 38), new Color(220, 174, 62), new Color(206, 112, 255),
            RegaliaHelmStyle.TuskDespoiler, RegaliaBackStyle.SpikedTrophyCape,
            RegaliaChestStyle.SpikedChaos, RegaliaShoulderStyle.SpikedBarbed, RegaliaLegStyle.ClawedTreads,
            heavySuit: true, grantJumpJets: true, wingTimeBonus: 50, rarity: ItemRarityID.Cyan,
            helmDef: 20, bodyDef: 27, legsDef: 20,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Melee,
            helmCrit: 9f, helmPen: 10, helmMana: 20, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.12f, bodyLife: 50, bodyEndurance: 0.05f, bodyMinions: 0,
            legsMoveSpeed: 0.12f, legsJumpBoost: 0.8f, legsAttackSpeed: 0.06f, legsCrit: 6f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 10, setEndurance: 0.10f, setPen: 14,
            setCrit: 8f, setMoveSpeed: 0.06f, setAttackSpeed: 0.06f, setLifeRegen: 2,
            setManaBonus: 40, setManaCostReduce: 0.10f, setMinions: 0, setSentries: 0, setAggro: 180,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.BlackLegionDespoiler),

        // 22: Blood Ravens — Librarius Reliquary Plate
        new(22, "BloodRavens",
            new Color(138, 30, 38), new Color(222, 208, 170), new Color(255, 190, 92),
            RegaliaHelmStyle.LibrariusHood, RegaliaBackStyle.RelicScrollMantle,
            RegaliaChestStyle.TabardRobe, RegaliaShoulderStyle.ClassicTrim, RegaliaLegStyle.TabardGreaves,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 55, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 15,
            RegaliaDamageFocus.Magic, RegaliaDamageFocus.Ranged,
            helmCrit: 10f, helmPen: 6, helmMana: 40, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 15, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.15f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.05f, legsCrit: 7f,
            setPrimaryDmg: 0.16f, setSecondaryDmg: 0.14f, setDef: 7, setEndurance: 0.07f, setPen: 10,
            setCrit: 10f, setMoveSpeed: 0.06f, setAttackSpeed: 0.04f, setLifeRegen: 1,
            setManaBonus: 60, setManaCostReduce: 0.15f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.BloodRavensReliquary),

        // 23: Carcharodons — Void Apex Hunter Plate
        new(23, "Carcharodons",
            new Color(98, 110, 120), new Color(216, 220, 226), new Color(114, 230, 228),
            RegaliaHelmStyle.SharkFin, RegaliaBackStyle.DorsalFinSpine,
            RegaliaChestStyle.AquilaStandard, RegaliaShoulderStyle.BoltedIron, RegaliaLegStyle.ClawedTreads,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 55, rarity: ItemRarityID.Yellow,
            helmDef: 15, bodyDef: 19, legsDef: 15,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Generic,
            helmCrit: 8f, helmPen: 8, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.11f, bodyLife: 20, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.18f, legsJumpBoost: 1.2f, legsAttackSpeed: 0.10f, legsCrit: 5f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 7, setEndurance: 0.08f, setPen: 14,
            setCrit: 6f, setMoveSpeed: 0.10f, setAttackSpeed: 0.10f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: -200,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: true,
            RegaliaSetTrait.CarcharodonsApex),

        // 24: Imperial Guard — Shock Trooper Command Carapace
        new(24, "ImperialGuard",
            new Color(74, 96, 62), new Color(198, 180, 132), new Color(255, 84, 68),
            RegaliaHelmStyle.GuardGoggles, RegaliaBackStyle.VoxRadioPack,
            RegaliaChestStyle.FlakTactical, RegaliaShoulderStyle.CompactFlak, RegaliaLegStyle.FlakBoots,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 40, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 14,
            RegaliaDamageFocus.Ranged, RegaliaDamageFocus.Summon,
            helmCrit: 9f, helmPen: 6, helmMana: 0, helmMinions: 1, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 25, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.16f, legsJumpBoost: 0.9f, legsAttackSpeed: 0.06f, legsCrit: 6f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0.12f, setDef: 8, setEndurance: 0.08f, setPen: 10,
            setCrit: 8f, setMoveSpeed: 0.06f, setAttackSpeed: 0.06f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 1, setSentries: 1, setAggro: 0,
            ammoSave: true, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.ImperialGuardVolley),

        // 25: Golden Guardians (Custodes) — Radiant Auramite Glaive-Plate (Terminator-tier)
        new(25, "Custodes",
            new Color(228, 182, 56), new Color(184, 34, 42), new Color(126, 234, 255),
            RegaliaHelmStyle.CustodesCone, RegaliaBackStyle.PraetorianCape,
            RegaliaChestStyle.RunicOrnate, RegaliaShoulderStyle.TallAuramite, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: true, wingTimeBonus: 75, rarity: ItemRarityID.Cyan,
            helmDef: 21, bodyDef: 28, legsDef: 21,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Generic,
            helmCrit: 10f, helmPen: 10, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: true,
            bodyDmg: 0.12f, bodyLife: 60, bodyEndurance: 0.06f, bodyMinions: 0,
            legsMoveSpeed: 0.18f, legsJumpBoost: 1.5f, legsAttackSpeed: 0.10f, legsCrit: 6f,
            setPrimaryDmg: 0.22f, setSecondaryDmg: 0f, setDef: 10, setEndurance: 0.12f, setPen: 14,
            setCrit: 8f, setMoveSpeed: 0.12f, setAttackSpeed: 0.12f, setLifeRegen: 3,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 180,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.CustodesGoldenSurge, new Color(34, 24, 14)),

        // 26: Sisters of Battle — Sacred Flame Sororitas Plate
        new(26, "SistersOfBattle",
            new Color(42, 34, 46), new Color(232, 224, 202), new Color(255, 148, 54),
            RegaliaHelmStyle.SisterFleur, RegaliaBackStyle.FleurHaloMantle,
            RegaliaChestStyle.CorsetFleur, RegaliaShoulderStyle.ClassicTrim, RegaliaLegStyle.TabardGreaves,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 70, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 15,
            RegaliaDamageFocus.Magic, RegaliaDamageFocus.Ranged,
            helmCrit: 8f, helmPen: 6, helmMana: 40, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.10f, bodyLife: 20, bodyEndurance: 0.05f, bodyMinions: 0,
            legsMoveSpeed: 0.16f, legsJumpBoost: 1.3f, legsAttackSpeed: 0.06f, legsCrit: 6f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0.14f, setDef: 8, setEndurance: 0.10f, setPen: 10,
            setCrit: 8f, setMoveSpeed: 0.08f, setAttackSpeed: 0.06f, setLifeRegen: 3,
            setManaBonus: 60, setManaCostReduce: 0.15f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.SistersFaithAegis),

        // 27: Mechanicus — Forge-Priests Augmetic Rig
        new(27, "Mechanicus",
            new Color(168, 36, 40), new Color(202, 160, 74), new Color(92, 242, 202),
            RegaliaHelmStyle.SkitariiHood, RegaliaBackStyle.Mechadendrites,
            RegaliaChestStyle.RibbedBionic, RegaliaShoulderStyle.BoltedIron, RegaliaLegStyle.BionicPistons,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 55, rarity: ItemRarityID.Yellow,
            helmDef: 14, bodyDef: 18, legsDef: 14,
            RegaliaDamageFocus.Summon, RegaliaDamageFocus.Ranged,
            helmCrit: 6f, helmPen: 8, helmMana: 20, helmMinions: 1, nightVision: true, detectCreature: true,
            bodyDmg: 0.11f, bodyLife: 20, bodyEndurance: 0.04f, bodyMinions: 1,
            legsMoveSpeed: 0.15f, legsJumpBoost: 1.0f, legsAttackSpeed: 0.06f, legsCrit: 5f,
            setPrimaryDmg: 0.22f, setSecondaryDmg: 0.16f, setDef: 8, setEndurance: 0.08f, setPen: 12,
            setCrit: 6f, setMoveSpeed: 0.06f, setAttackSpeed: 0.04f, setLifeRegen: 2,
            setManaBonus: 40, setManaCostReduce: 0.10f, setMinions: 1, setSentries: 2, setAggro: 0,
            ammoSave: true, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.MechanicusArcRetaliate),

        // 28: Titan Legion — Princeps God-Engine Carapace (Terminator-tier)
        new(28, "TitanLegion",
            new Color(52, 72, 102), new Color(224, 180, 68), new Color(88, 218, 255),
            RegaliaHelmStyle.TitanBattlement, RegaliaBackStyle.TitanCarapace,
            RegaliaChestStyle.ReactorFortress, RegaliaShoulderStyle.BlockBastion, RegaliaLegStyle.HeavySabatons,
            heavySuit: true, grantJumpJets: true, wingTimeBonus: 45, rarity: ItemRarityID.Cyan,
            helmDef: 22, bodyDef: 30, legsDef: 22,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Ranged,
            helmCrit: 8f, helmPen: 12, helmMana: 0, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.12f, bodyLife: 80, bodyEndurance: 0.07f, bodyMinions: 0,
            legsMoveSpeed: 0.06f, legsJumpBoost: 0.5f, legsAttackSpeed: 0.04f, legsCrit: 5f,
            setPrimaryDmg: 0.20f, setSecondaryDmg: 0f, setDef: 14, setEndurance: 0.15f, setPen: 16,
            setCrit: 6f, setMoveSpeed: 0f, setAttackSpeed: 0f, setLifeRegen: 3,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 1, setAggro: 350,
            ammoSave: true, fireImmune: true, poisonImmune: true, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.TitanShatterEngine),

        // 29: Chaos Undivided — Ruinous Warhost Plate
        new(29, "ChaosUndivided",
            new Color(44, 30, 56), new Color(200, 148, 56), new Color(218, 92, 255),
            RegaliaHelmStyle.ChaosHorns, RegaliaBackStyle.ChaosStarMantle,
            RegaliaChestStyle.SpikedChaos, RegaliaShoulderStyle.SpikedBarbed, RegaliaLegStyle.ClawedTreads,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 65, rarity: ItemRarityID.Cyan,
            helmDef: 15, bodyDef: 20, legsDef: 16,
            RegaliaDamageFocus.Generic, RegaliaDamageFocus.Magic,
            helmCrit: 9f, helmPen: 8, helmMana: 40, helmMinions: 1, nightVision: false, detectCreature: false,
            bodyDmg: 0.12f, bodyLife: 25, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.16f, legsJumpBoost: 1.2f, legsAttackSpeed: 0.08f, legsCrit: 6f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0f, setDef: 8, setEndurance: 0.09f, setPen: 12,
            setCrit: 8f, setMoveSpeed: 0.08f, setAttackSpeed: 0.08f, setLifeRegen: 2,
            setManaBonus: 40, setManaCostReduce: 0.12f, setMinions: 1, setSentries: 0, setAggro: 120,
            ammoSave: false, fireImmune: true, poisonImmune: false, chaosImmune: true, waterFreedom: false,
            RegaliaSetTrait.ChaosRuinousSiphon),

        // 30: Tyranid Hive — Bio-Synapse Chitin Carapace
        new(30, "TyranidHive",
            new Color(96, 42, 122), new Color(224, 210, 174), new Color(168, 244, 68),
            RegaliaHelmStyle.HiveMandible, RegaliaBackStyle.HiveBioChimneys,
            RegaliaChestStyle.BioChitin, RegaliaShoulderStyle.BioCarapace, RegaliaLegStyle.BioDigitigrade,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 70, rarity: ItemRarityID.Yellow,
            helmDef: 15, bodyDef: 19, legsDef: 15,
            RegaliaDamageFocus.Summon, RegaliaDamageFocus.Melee,
            helmCrit: 7f, helmPen: 6, helmMana: 0, helmMinions: 1, nightVision: true, detectCreature: true,
            bodyDmg: 0.11f, bodyLife: 35, bodyEndurance: 0.04f, bodyMinions: 1,
            legsMoveSpeed: 0.18f, legsJumpBoost: 1.5f, legsAttackSpeed: 0.09f, legsCrit: 5f,
            setPrimaryDmg: 0.20f, setSecondaryDmg: 0.16f, setDef: 8, setEndurance: 0.08f, setPen: 10,
            setCrit: 6f, setMoveSpeed: 0.10f, setAttackSpeed: 0.08f, setLifeRegen: 4,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 1, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: false, poisonImmune: true, chaosImmune: false, waterFreedom: true,
            RegaliaSetTrait.TyranidBioSwarm),

        // 31: Necron Tomb — Phaeronic Living-Metal Regalia (Terminator-tier)
        new(31, "NecronTomb",
            new Color(44, 56, 56), new Color(210, 170, 72), new Color(56, 255, 122),
            RegaliaHelmStyle.TombDeathmask, RegaliaBackStyle.TombPhaseRibs,
            RegaliaChestStyle.TombCartouche, RegaliaShoulderStyle.AngularNecro, RegaliaLegStyle.SkeletalMetal,
            heavySuit: true, grantJumpJets: true, wingTimeBonus: 55, rarity: ItemRarityID.Cyan,
            helmDef: 19, bodyDef: 26, legsDef: 20,
            RegaliaDamageFocus.Magic, RegaliaDamageFocus.Ranged,
            helmCrit: 8f, helmPen: 10, helmMana: 40, helmMinions: 0, nightVision: true, detectCreature: true,
            bodyDmg: 0.10f, bodyLife: 50, bodyEndurance: 0.06f, bodyMinions: 0,
            legsMoveSpeed: 0.10f, legsJumpBoost: 0.7f, legsAttackSpeed: 0.05f, legsCrit: 5f,
            setPrimaryDmg: 0.18f, setSecondaryDmg: 0.16f, setDef: 10, setEndurance: 0.12f, setPen: 16,
            setCrit: 8f, setMoveSpeed: 0.04f, setAttackSpeed: 0f, setLifeRegen: 5,
            setManaBonus: 60, setManaCostReduce: 0.15f, setMinions: 0, setSentries: 0, setAggro: 0,
            ammoSave: false, fireImmune: true, poisonImmune: true, chaosImmune: true, waterFreedom: true,
            RegaliaSetTrait.NecronLivingMetal),

        // 32: Ork Scrap — Mek-Boss Iron-Jaw Mega-Scrap
        new(32, "OrkWaaagh",
            new Color(94, 86, 74), new Color(78, 142, 54), new Color(255, 124, 40),
            RegaliaHelmStyle.OrkIronJaw, RegaliaBackStyle.OrkExhaustBosspole,
            RegaliaChestStyle.ScrapChecker, RegaliaShoulderStyle.ScrapMismatched, RegaliaLegStyle.ScrapStompas,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 45, rarity: ItemRarityID.Yellow,
            helmDef: 16, bodyDef: 21, legsDef: 16,
            RegaliaDamageFocus.Melee, RegaliaDamageFocus.Ranged,
            helmCrit: 8f, helmPen: 6, helmMana: 0, helmMinions: 0, nightVision: false, detectCreature: false,
            bodyDmg: 0.12f, bodyLife: 50, bodyEndurance: 0.05f, bodyMinions: 0,
            legsMoveSpeed: 0.15f, legsJumpBoost: 1.1f, legsAttackSpeed: 0.10f, legsCrit: 5f,
            setPrimaryDmg: 0.20f, setSecondaryDmg: 0.18f, setDef: 8, setEndurance: 0.08f, setPen: 10,
            setCrit: 6f, setMoveSpeed: 0.08f, setAttackSpeed: 0.12f, setLifeRegen: 2,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 0, setSentries: 0, setAggro: 240,
            ammoSave: true, fireImmune: true, poisonImmune: true, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.OrkWaaaghFrenzy),

        // 33: Azure Battlesuit (Tau) — Long-Range Flight & Drone Rig
        new(33, "TauEmpire",
            new Color(44, 114, 172), new Color(230, 238, 244), new Color(72, 242, 255),
            RegaliaHelmStyle.TauBattlesuit, RegaliaBackStyle.TauJetFinsDrone,
            RegaliaChestStyle.SeptBattlesuit, RegaliaShoulderStyle.WideSeptShield, RegaliaLegStyle.BattlesuitReverse,
            heavySuit: false, grantJumpJets: true, wingTimeBonus: 100, rarity: ItemRarityID.Cyan,
            helmDef: 14, bodyDef: 18, legsDef: 15,
            RegaliaDamageFocus.Ranged, RegaliaDamageFocus.Summon,
            helmCrit: 10f, helmPen: 10, helmMana: 0, helmMinions: 1, nightVision: true, detectCreature: true,
            bodyDmg: 0.11f, bodyLife: 20, bodyEndurance: 0.04f, bodyMinions: 0,
            legsMoveSpeed: 0.18f, legsJumpBoost: 1.8f, legsAttackSpeed: 0.06f, legsCrit: 6f,
            setPrimaryDmg: 0.20f, setSecondaryDmg: 0.14f, setDef: 7, setEndurance: 0.08f, setPen: 14,
            setCrit: 10f, setMoveSpeed: 0.12f, setAttackSpeed: 0.06f, setLifeRegen: 1,
            setManaBonus: 0, setManaCostReduce: 0f, setMinions: 1, setSentries: 1, setAggro: -250,
            ammoSave: true, fireImmune: true, poisonImmune: false, chaosImmune: false, waterFreedom: false,
            RegaliaSetTrait.TauLongRangeLock)
    ];

    public static RegaliaSpec Get(int faction)
        => (uint)faction < FactionCount ? All[faction] : All[0];

    internal static void RegisterItemType(int faction, int slot, int itemType)
    {
        if ((uint)faction >= FactionCount || (uint)slot >= 3 || itemType <= 0)
            return;
        _itemTypes[faction, slot] = itemType;
        _reverse[itemType] = (faction, slot);
    }

    internal static void ClearRegistry()
    {
        Array.Clear(_itemTypes);
        _reverse.Clear();
    }

    /// <summary>Returns ModItem type for SealHelmXX (slot 0), SealBodyXX (slot 1), SealLegsXX (slot 2).</summary>
    public static int GetArmorItemType(int faction, int slot)
        => (uint)faction < FactionCount && (uint)slot < 3 ? _itemTypes[faction, slot] : 0;

    /// <summary>O(1) lookup from any Item.type to its Regalia faction (0..33) and slot (0..2).</summary>
    public static bool TryGetFaction(int itemType, out int faction, out int slot)
    {
        if (itemType > 0 && _reverse.TryGetValue(itemType, out var entry))
        {
            faction = entry.Faction;
            slot = entry.Slot;
            return true;
        }
        faction = -1;
        slot = -1;
        return false;
    }

    public static bool IsRegaliaPiece(int itemType) => itemType > 0 && _reverse.ContainsKey(itemType);

    public static bool IsHeavySuit(int faction) => (uint)faction < FactionCount && All[faction].HeavySuit;

    /// <summary>Returns matched faction id (0..33) if player wears a complete Regalia set in armor[0..2], else -1.</summary>
    public static int GetEquippedSetFaction(Player player)
    {
        if (player == null || player.armor == null || player.armor.Length < 3)
            return -1;
        if (!TryGetFaction(player.armor[0].type, out int f0, out int s0) || s0 != 0)
            return -1;
        if (!TryGetFaction(player.armor[1].type, out int f1, out int s1) || s1 != 1 || f1 != f0)
            return -1;
        if (!TryGetFaction(player.armor[2].type, out int f2, out int s2) || s2 != 2 || f2 != f0)
            return -1;
        return f0;
    }

    /// <summary>Counts equipped Regalia pieces in armor[0..2] (for PowerArmor integration).</summary>
    public static int CountEquippedPieces(Player player)
    {
        if (player == null || player.armor == null || player.armor.Length < 3)
            return 0;
        int count = 0;
        for (int i = 0; i < 3; i++)
        {
            if (IsRegaliaPiece(player.armor[i].type))
                count++;
        }
        return count;
    }

    /// <summary>
    /// Resolves the visible Regalia faction for a given armor slot (0=head, 1=body, 2=legs),
    /// honoring vanity slots armor[10..12] first and returning -1 if non-Regalia vanity overrides it.
    /// </summary>
    public static int GetVisiblePieceFaction(Player player, int slot)
    {
        if (player == null || player.armor == null || (uint)slot >= 3)
            return -1;

        if (player.armor.Length > 10 + slot)
        {
            Item vanity = player.armor[10 + slot];
            if (vanity != null && !vanity.IsAir && HasMatchingEquipSlot(vanity, slot))
            {
                return TryGetFaction(vanity.type, out int vf, out int vs) && vs == slot ? vf : -1;
            }
        }

        if (player.armor.Length > slot)
        {
            Item equip = player.armor[slot];
            if (equip != null && !equip.IsAir && TryGetFaction(equip.type, out int ef, out int es) && es == slot)
                return ef;
        }

        return -1;
    }

    private static bool HasMatchingEquipSlot(Item item, int slot) => slot switch
    {
        0 => item.headSlot >= 0,
        1 => item.bodySlot >= 0,
        2 => item.legSlot >= 0,
        _ => false
    };
}
