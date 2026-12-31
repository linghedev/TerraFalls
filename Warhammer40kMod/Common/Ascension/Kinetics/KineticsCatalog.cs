using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using Warhammer40kMod.Content.NPCs.Bosses;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Necrons;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace Warhammer40kMod.Common.Ascension;

public enum KineticsUnit : byte
{
    None = 0,

    // 17 Regular enemies
    ChaosSpaceMarine,
    KhorneBloodletter,
    NurglePlaguebearer,
    SlaaneshDaemonette,
    TzeentchBlueHorror,
    TzeentchPinkHorror,
    Berserker,
    PlagueMarine,
    RubricMarine,
    NoiseMarine,
    Nurgling,
    FlayedOne,
    Scarab,
    Termagant,
    TyranidWarrior,
    NecronWarrior,
    TyranidHormagaunt,

    // 6 Commanders
    Bloodthirster,
    GreatUncleanOne,
    LordOfChange,
    KeeperOfSecrets,
    NecronOverlord,
    HiveTyrant
}

public enum KineticsSpecies : byte
{
    Marine = 0,
    DaemonBlood = 1,
    DaemonPlague = 2,
    DaemonSecrets = 3,
    DaemonChange = 4,
    Tyranid = 5,
    Necron = 6
}

internal readonly record struct KineticsPalette(
    Color Ink,
    Color Shadow,
    Color Mid,
    Color Highlight,
    Color Accent,
    Color AccentHot,
    Color Trim,
    Color Ichor);

internal readonly record struct KineticsSpec(
    KineticsUnit Unit,
    KineticsSpecies Species,
    KineticsPalette Palette,
    bool IsBoss,
    bool HeavyArmor,
    bool GroundedTreads,
    float BodyWidth,
    float BodyHeight,
    Vector2 ShoulderAnchor,
    Vector2 BackAnchor,
    Vector2 WeaponAnchor,
    Vector2 HeadAnchor);

internal static class KineticsCatalog
{
    // Palettes follow the 3-value cluster + bold dark silhouette + single hot accent discipline.
    private static readonly KineticsPalette PalChaosMarine = new(
        Ink: new(20, 14, 18), Shadow: new(76, 30, 34), Mid: new(126, 46, 48), Highlight: new(176, 76, 70),
        Accent: new(146, 232, 68), AccentHot: new(232, 255, 166), Trim: new(196, 152, 68), Ichor: new(142, 34, 34));

    private static readonly KineticsPalette PalBerserker = new(
        Ink: new(22, 12, 14), Shadow: new(92, 24, 24), Mid: new(152, 38, 34), Highlight: new(204, 74, 58),
        Accent: new(255, 92, 42), AccentHot: new(255, 224, 138), Trim: new(212, 158, 60), Ichor: new(172, 26, 26));

    private static readonly KineticsPalette PalPlagueMarine = new(
        Ink: new(18, 22, 14), Shadow: new(56, 64, 36), Mid: new(94, 102, 54), Highlight: new(142, 148, 84),
        Accent: new(182, 236, 62), AccentHot: new(236, 255, 168), Trim: new(154, 114, 62), Ichor: new(134, 186, 48));

    private static readonly KineticsPalette PalRubricMarine = new(
        Ink: new(14, 16, 30), Shadow: new(34, 56, 108), Mid: new(56, 94, 166), Highlight: new(104, 150, 214),
        Accent: new(88, 206, 255), AccentHot: new(214, 246, 255), Trim: new(224, 182, 74), Ichor: new(92, 188, 255));

    private static readonly KineticsPalette PalNoiseMarine = new(
        Ink: new(22, 12, 24), Shadow: new(74, 28, 72), Mid: new(138, 46, 126), Highlight: new(204, 96, 178),
        Accent: new(255, 112, 204), AccentHot: new(255, 222, 246), Trim: new(220, 178, 84), Ichor: new(212, 82, 174));

    private static readonly KineticsPalette PalBloodletter = new(
        Ink: new(24, 10, 14), Shadow: new(98, 22, 28), Mid: new(166, 36, 42), Highlight: new(222, 82, 72),
        Accent: new(255, 98, 48), AccentHot: new(255, 228, 154), Trim: new(54, 42, 48), Ichor: new(184, 28, 34));

    private static readonly KineticsPalette PalPlaguebearer = new(
        Ink: new(18, 22, 14), Shadow: new(64, 72, 36), Mid: new(108, 118, 56), Highlight: new(156, 168, 92),
        Accent: new(186, 238, 66), AccentHot: new(242, 255, 182), Trim: new(126, 84, 58), Ichor: new(148, 198, 52));

    private static readonly KineticsPalette PalDaemonette = new(
        Ink: new(22, 12, 28), Shadow: new(76, 36, 94), Mid: new(134, 74, 156), Highlight: new(196, 134, 212),
        Accent: new(255, 116, 206), AccentHot: new(255, 228, 248), Trim: new(188, 182, 204), Ichor: new(204, 78, 168));

    private static readonly KineticsPalette PalPinkHorror = new(
        Ink: new(26, 12, 24), Shadow: new(118, 34, 74), Mid: new(192, 62, 126), Highlight: new(242, 126, 178),
        Accent: new(255, 138, 224), AccentHot: new(255, 232, 252), Trim: new(106, 206, 255), Ichor: new(224, 88, 176));

    private static readonly KineticsPalette PalBlueHorror = new(
        Ink: new(14, 18, 34), Shadow: new(38, 58, 122), Mid: new(66, 108, 194), Highlight: new(126, 172, 238),
        Accent: new(92, 206, 255), AccentHot: new(218, 248, 255), Trim: new(156, 120, 226), Ichor: new(84, 164, 248));

    private static readonly KineticsPalette PalNurgling = new(
        Ink: new(18, 22, 14), Shadow: new(68, 76, 42), Mid: new(116, 126, 68), Highlight: new(166, 174, 108),
        Accent: new(184, 238, 72), AccentHot: new(238, 255, 186), Trim: new(134, 96, 64), Ichor: new(146, 204, 56));

    private static readonly KineticsPalette PalTyranid = new(
        Ink: new(22, 14, 28), Shadow: new(78, 42, 82), Mid: new(132, 74, 122), Highlight: new(206, 174, 152),
        Accent: new(248, 154, 88), AccentHot: new(255, 232, 176), Trim: new(226, 208, 184), Ichor: new(224, 118, 62));

    private static readonly KineticsPalette PalNecron = new(
        Ink: new(12, 18, 18), Shadow: new(48, 58, 62), Mid: new(92, 104, 110), Highlight: new(154, 168, 174),
        Accent: new(124, 246, 78), AccentHot: new(218, 255, 184), Trim: new(196, 172, 88), Ichor: new(102, 238, 76));

    private static readonly KineticsPalette PalFlayedOne = new(
        Ink: new(16, 14, 18), Shadow: new(64, 54, 60), Mid: new(114, 86, 90), Highlight: new(172, 134, 132),
        Accent: new(238, 72, 64), AccentHot: new(255, 198, 176), Trim: new(146, 158, 162), Ichor: new(176, 38, 42));

    private static readonly KineticsPalette PalBloodthirster = new(
        Ink: new(24, 10, 12), Shadow: new(98, 22, 26), Mid: new(162, 38, 36), Highlight: new(218, 86, 68),
        Accent: new(255, 78, 44), AccentHot: new(255, 228, 146), Trim: new(218, 164, 62), Ichor: new(194, 34, 28));

    private static readonly KineticsPalette PalGreatUnclean = new(
        Ink: new(18, 22, 14), Shadow: new(62, 70, 38), Mid: new(106, 116, 62), Highlight: new(158, 166, 102),
        Accent: new(189, 235, 66), AccentHot: new(244, 255, 186), Trim: new(162, 116, 66), Ichor: new(152, 208, 46));

    private static readonly KineticsPalette PalLordOfChange = new(
        Ink: new(14, 16, 32), Shadow: new(40, 56, 112), Mid: new(72, 108, 186), Highlight: new(134, 178, 238),
        Accent: new(87, 181, 255), AccentHot: new(226, 248, 255), Trim: new(232, 188, 78), Ichor: new(106, 206, 255));

    private static readonly KineticsPalette PalKeeperOfSecrets = new(
        Ink: new(24, 12, 28), Shadow: new(84, 36, 98), Mid: new(144, 72, 162), Highlight: new(212, 146, 222),
        Accent: new(255, 113, 201), AccentHot: new(255, 232, 248), Trim: new(214, 208, 226), Ichor: new(236, 96, 192));

    private static readonly KineticsPalette PalNecronOverlord = new(
        Ink: new(12, 18, 18), Shadow: new(46, 58, 62), Mid: new(90, 106, 112), Highlight: new(162, 178, 182),
        Accent: new(144, 247, 73), AccentHot: new(226, 255, 186), Trim: new(224, 188, 82), Ichor: new(122, 244, 76));

    private static readonly KineticsPalette PalHiveTyrant = new(
        Ink: new(22, 14, 28), Shadow: new(82, 42, 86), Mid: new(138, 76, 128), Highlight: new(214, 184, 164),
        Accent: new(247, 150, 97), AccentHot: new(255, 236, 182), Trim: new(232, 214, 188), Ichor: new(234, 126, 68));

    // Anchors are relative to sprite bottom-center: X = forward (+facing), Y = pixels UP from feet.
    private static readonly KineticsSpec[] Specs =
    [
        default, // None

        // 17 Regular enemies
        new(KineticsUnit.ChaosSpaceMarine, KineticsSpecies.Marine, PalChaosMarine,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 34, BodyHeight: 50,
            ShoulderAnchor: new(-4, 38), BackAnchor: new(-12, 36), WeaponAnchor: new(14, 30), HeadAnchor: new(2, 48)),

        new(KineticsUnit.KhorneBloodletter, KineticsSpecies.DaemonBlood, PalBloodletter,
            IsBoss: false, HeavyArmor: false, GroundedTreads: true, BodyWidth: 30, BodyHeight: 48,
            ShoulderAnchor: new(-2, 34), BackAnchor: new(-10, 32), WeaponAnchor: new(14, 28), HeadAnchor: new(2, 44)),

        new(KineticsUnit.NurglePlaguebearer, KineticsSpecies.DaemonPlague, PalPlaguebearer,
            IsBoss: false, HeavyArmor: false, GroundedTreads: true, BodyWidth: 32, BodyHeight: 48,
            ShoulderAnchor: new(-2, 34), BackAnchor: new(-10, 30), WeaponAnchor: new(13, 24), HeadAnchor: new(2, 42)),

        new(KineticsUnit.SlaaneshDaemonette, KineticsSpecies.DaemonSecrets, PalDaemonette,
            IsBoss: false, HeavyArmor: false, GroundedTreads: true, BodyWidth: 28, BodyHeight: 46,
            ShoulderAnchor: new(-2, 34), BackAnchor: new(-9, 36), WeaponAnchor: new(14, 26), HeadAnchor: new(2, 42)),

        new(KineticsUnit.TzeentchBlueHorror, KineticsSpecies.DaemonChange, PalBlueHorror,
            IsBoss: false, HeavyArmor: false, GroundedTreads: false, BodyWidth: 24, BodyHeight: 32,
            ShoulderAnchor: new(0, 22), BackAnchor: new(-8, 22), WeaponAnchor: new(11, 20), HeadAnchor: new(0, 28)),

        new(KineticsUnit.TzeentchPinkHorror, KineticsSpecies.DaemonChange, PalPinkHorror,
            IsBoss: false, HeavyArmor: false, GroundedTreads: false, BodyWidth: 30, BodyHeight: 42,
            ShoulderAnchor: new(0, 28), BackAnchor: new(-10, 28), WeaponAnchor: new(13, 26), HeadAnchor: new(0, 36)),

        new(KineticsUnit.Berserker, KineticsSpecies.Marine, PalBerserker,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 39, BodyHeight: 50,
            ShoulderAnchor: new(-4, 40), BackAnchor: new(-14, 38), WeaponAnchor: new(18, 32), HeadAnchor: new(2, 50)),

        new(KineticsUnit.PlagueMarine, KineticsSpecies.Marine, PalPlagueMarine,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 42, BodyHeight: 51,
            ShoulderAnchor: new(-4, 40), BackAnchor: new(-15, 38), WeaponAnchor: new(18, 28), HeadAnchor: new(2, 50)),

        new(KineticsUnit.RubricMarine, KineticsSpecies.Marine, PalRubricMarine,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 38, BodyHeight: 54,
            ShoulderAnchor: new(-4, 42), BackAnchor: new(-13, 40), WeaponAnchor: new(17, 32), HeadAnchor: new(2, 56)),

        new(KineticsUnit.NoiseMarine, KineticsSpecies.Marine, PalNoiseMarine,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 40, BodyHeight: 47,
            ShoulderAnchor: new(-4, 38), BackAnchor: new(-14, 38), WeaponAnchor: new(19, 28), HeadAnchor: new(2, 48)),

        new(KineticsUnit.Nurgling, KineticsSpecies.DaemonPlague, PalNurgling,
            IsBoss: false, HeavyArmor: false, GroundedTreads: false, BodyWidth: 27, BodyHeight: 29,
            ShoulderAnchor: new(0, 20), BackAnchor: new(-8, 18), WeaponAnchor: new(10, 16), HeadAnchor: new(0, 26)),

        new(KineticsUnit.FlayedOne, KineticsSpecies.Necron, PalFlayedOne,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 32, BodyHeight: 48,
            ShoulderAnchor: new(-2, 38), BackAnchor: new(-11, 34), WeaponAnchor: new(17, 28), HeadAnchor: new(3, 46)),

        new(KineticsUnit.Scarab, KineticsSpecies.Necron, PalNecron,
            IsBoss: false, HeavyArmor: false, GroundedTreads: false, BodyWidth: 29, BodyHeight: 22,
            ShoulderAnchor: new(0, 14), BackAnchor: new(-12, 14), WeaponAnchor: new(13, 12), HeadAnchor: new(6, 16)),

        new(KineticsUnit.Termagant, KineticsSpecies.Tyranid, PalTyranid,
            IsBoss: false, HeavyArmor: false, GroundedTreads: true, BodyWidth: 37, BodyHeight: 32,
            ShoulderAnchor: new(-2, 24), BackAnchor: new(-15, 22), WeaponAnchor: new(16, 18), HeadAnchor: new(8, 28)),

        new(KineticsUnit.TyranidWarrior, KineticsSpecies.Tyranid, PalTyranid,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 37, BodyHeight: 58,
            ShoulderAnchor: new(-4, 46), BackAnchor: new(-14, 44), WeaponAnchor: new(20, 34), HeadAnchor: new(4, 58)),

        new(KineticsUnit.NecronWarrior, KineticsSpecies.Necron, PalNecron,
            IsBoss: false, HeavyArmor: true, GroundedTreads: true, BodyWidth: 30, BodyHeight: 48,
            ShoulderAnchor: new(-3, 36), BackAnchor: new(-11, 36), WeaponAnchor: new(15, 28), HeadAnchor: new(2, 46)),

        new(KineticsUnit.TyranidHormagaunt, KineticsSpecies.Tyranid, PalTyranid,
            IsBoss: false, HeavyArmor: false, GroundedTreads: true, BodyWidth: 40, BodyHeight: 34,
            ShoulderAnchor: new(-2, 24), BackAnchor: new(-16, 20), WeaponAnchor: new(16, 20), HeadAnchor: new(10, 28)),

        // 6 Commanders
        new(KineticsUnit.Bloodthirster, KineticsSpecies.DaemonBlood, PalBloodthirster,
            IsBoss: true, HeavyArmor: true, GroundedTreads: false, BodyWidth: 81, BodyHeight: 111,
            ShoulderAnchor: new(-10, 86), BackAnchor: new(-22, 84), WeaponAnchor: new(36, 70), HeadAnchor: new(4, 106)),

        new(KineticsUnit.GreatUncleanOne, KineticsSpecies.DaemonPlague, PalGreatUnclean,
            IsBoss: true, HeavyArmor: true, GroundedTreads: true, BodyWidth: 104, BodyHeight: 108,
            ShoulderAnchor: new(-14, 82), BackAnchor: new(-26, 78), WeaponAnchor: new(40, 66), HeadAnchor: new(4, 102)),

        new(KineticsUnit.LordOfChange, KineticsSpecies.DaemonChange, PalLordOfChange,
            IsBoss: true, HeavyArmor: true, GroundedTreads: false, BodyWidth: 73, BodyHeight: 106,
            ShoulderAnchor: new(-8, 84), BackAnchor: new(-20, 82), WeaponAnchor: new(34, 72), HeadAnchor: new(4, 106)),

        new(KineticsUnit.KeeperOfSecrets, KineticsSpecies.DaemonSecrets, PalKeeperOfSecrets,
            IsBoss: true, HeavyArmor: true, GroundedTreads: false, BodyWidth: 68, BodyHeight: 105,
            ShoulderAnchor: new(-8, 82), BackAnchor: new(-18, 78), WeaponAnchor: new(32, 68), HeadAnchor: new(4, 104)),

        new(KineticsUnit.NecronOverlord, KineticsSpecies.Necron, PalNecronOverlord,
            IsBoss: true, HeavyArmor: true, GroundedTreads: false, BodyWidth: 74, BodyHeight: 99,
            ShoulderAnchor: new(-10, 80), BackAnchor: new(-18, 76), WeaponAnchor: new(32, 64), HeadAnchor: new(2, 98)),

        new(KineticsUnit.HiveTyrant, KineticsSpecies.Tyranid, PalHiveTyrant,
            IsBoss: true, HeavyArmor: true, GroundedTreads: false, BodyWidth: 97, BodyHeight: 122,
            ShoulderAnchor: new(-12, 94), BackAnchor: new(-24, 92), WeaponAnchor: new(40, 72), HeadAnchor: new(8, 118))
    ];

    internal static KineticsUnit Resolve(ModNPC modNpc) => modNpc switch
    {
        ChaosSpaceMarine => KineticsUnit.ChaosSpaceMarine,
        KhorneBloodletter => KineticsUnit.KhorneBloodletter,
        NurglePlaguebearer => KineticsUnit.NurglePlaguebearer,
        SlaaneshDaemonette => KineticsUnit.SlaaneshDaemonette,
        TzeentchBlueHorror => KineticsUnit.TzeentchBlueHorror,
        TzeentchPinkHorror => KineticsUnit.TzeentchPinkHorror,
        Berserker => KineticsUnit.Berserker,
        PlagueMarine => KineticsUnit.PlagueMarine,
        RubricMarine => KineticsUnit.RubricMarine,
        NoiseMarine => KineticsUnit.NoiseMarine,
        Nurgling => KineticsUnit.Nurgling,
        FlayedOne => KineticsUnit.FlayedOne,
        Scarab => KineticsUnit.Scarab,
        Termagant => KineticsUnit.Termagant,
        TyranidWarrior => KineticsUnit.TyranidWarrior,
        NecronWarrior => KineticsUnit.NecronWarrior,
        TyranidHormagaunt => KineticsUnit.TyranidHormagaunt,
        Bloodthirster => KineticsUnit.Bloodthirster,
        GreatUncleanOne => KineticsUnit.GreatUncleanOne,
        LordOfChange => KineticsUnit.LordOfChange,
        KeeperOfSecrets => KineticsUnit.KeeperOfSecrets,
        NecronOverlord => KineticsUnit.NecronOverlord,
        HiveTyrant => KineticsUnit.HiveTyrant,
        _ => KineticsUnit.None
    };

    internal static ref readonly KineticsSpec Get(KineticsUnit unit) => ref Specs[(int)unit];
}
