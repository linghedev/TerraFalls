using System;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

internal enum BastionRoomMotif : byte
{
    GothicArch = 0,
    StainedLancet = 1,
    HazardWorkshop = 2,
    ForgeHearth = 3,
    BioRibs = 4,
    GemsparkConduit = 5,
    LibraryArchive = 6,
    MirroredCipher = 7,
    ScrapMekshop = 8,
    GildedColonnade = 9,
    TitanGantry = 10,
    QuarantineBunker = 11
}

internal readonly record struct BastionChamberTheme(
    ushort ShellTile,
    byte ShellPaint,
    ushort FloorTile,
    byte FloorPaint,
    ushort TrimTile,
    byte TrimPaint,
    ushort BackWall,
    byte BackWallPaint,
    ushort AccentWall,
    byte AccentWallPaint,
    int TorchStyle,
    int TableStyle,
    int ChairStyle,
    int BookcaseStyle,
    int LampStyle,
    int BannerStyle,
    BastionRoomMotif Motif,
    bool HasForge,
    bool HasChains);

/// <summary>
/// Builds all 34 individualized faction chambers (0..33), each with distinct architectural materials,
/// motifs, furnishings, lighting, open walkable archways, and guaranteed collision-free arrival pads
/// (>= 6 tiles wide floor, >= 5 tiles vertical clearance; chambers provide 20-26 wide x 9-14 tall).
/// </summary>
internal static class BastionChambers
{
    private static readonly BastionChamberTheme[] Themes =
    [
        // 0: Dark Angels (Cathedral) — Monastic deep-green & bone cloister
        new(TileID.StoneSlab, PaintID.DeepGreenPaint, TileID.MarbleBlock, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.StoneSlab, PaintID.DeepGreenPaint, WallID.GreenStainedGlass, PaintID.None,
            2, 0, 0, 0, 0, 0, BastionRoomMotif.StainedLancet, false, false),

        // 1: White Scars (City) — Wind-spire ivory & crimson pavilion
        new(TileID.MarbleBlock, PaintID.WhitePaint, TileID.DynastyWood, PaintID.WhitePaint, TileID.GoldBrick, PaintID.RedPaint,
            WallID.WhiteDynasty, PaintID.None, WallID.RedStainedGlass, PaintID.None,
            5, 25, 29, 0, 0, 2, BastionRoomMotif.GildedColonnade, false, false),

        // 2: Space Wolves (Hive) — Fenrisian frost-stone hunter lodge
        new(TileID.IceBrick, PaintID.None, TileID.BorealWood, PaintID.None, TileID.StoneSlab, PaintID.None,
            WallID.BorealWood, PaintID.None, WallID.IceBrick, PaintID.None,
            9, 28, 30, 0, 0, 1, BastionRoomMotif.ForgeHearth, false, true),

        // 3: Imperial Fists (City) — Fortified gold-and-slate bastion bunker
        new(TileID.StoneSlab, PaintID.YellowPaint, TileID.StoneSlab, PaintID.GrayPaint, TileID.GoldBrick, PaintID.None,
            WallID.StoneSlab, PaintID.DeepYellowPaint, WallID.IronFence, PaintID.BlackPaint,
            4, 0, 0, 0, 0, 0, BastionRoomMotif.HazardWorkshop, true, false),

        // 4: Blood Angels (Cathedral) — Sanguinary crimson & gold chapel
        new(TileID.MarbleBlock, PaintID.DeepRedPaint, TileID.GoldBrick, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.MarbleBlock, PaintID.DeepRedPaint, WallID.RedStainedGlass, PaintID.None,
            1, 34, 35, 0, 0, 3, BastionRoomMotif.StainedLancet, false, false),

        // 5: Iron Hands (Factory) — Steel bionic forge bay
        new(TileID.TinPlating, PaintID.GrayPaint, TileID.IronBrick, PaintID.None, TileID.Cog, PaintID.None,
            WallID.TinPlating, PaintID.GrayPaint, WallID.CogWall, PaintID.None,
            0, 0, 0, 0, 0, 0, BastionRoomMotif.QuarantineBunker, true, true),

        // 6: Ultramarines (City) — Cobalt & marble tactical strategium
        new(TileID.MarbleBlock, PaintID.DeepBluePaint, TileID.MarbleBlock, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.MarbleBlock, PaintID.BluePaint, WallID.BlueStainedGlass, PaintID.None,
            0, 34, 35, 0, 0, 4, BastionRoomMotif.GildedColonnade, false, false),

        // 7: Salamanders (Factory) — Nocturne magma hearth foundry
        new(TileID.ObsidianBrick, PaintID.DeepGreenPaint, TileID.StoneSlab, PaintID.BlackPaint, TileID.GoldBrick, PaintID.OrangePaint,
            WallID.StoneSlab, PaintID.DeepGreenPaint, WallID.OrangeStainedGlass, PaintID.None,
            15, 0, 0, 0, 0, 0, BastionRoomMotif.ForgeHearth, true, false),

        // 8: Raven Guard (Tomb) — Matte-obsidian shadow recon vault
        new(TileID.GraniteBlock, PaintID.ShadowPaint, TileID.ObsidianBrick, PaintID.BlackPaint, TileID.SilverBrick, PaintID.GrayPaint,
            WallID.GraniteBlock, PaintID.BlackPaint, WallID.Glass, PaintID.ShadowPaint,
            5, 33, 34, 0, 0, 0, BastionRoomMotif.MirroredCipher, false, false),

        // 9: Emperor's Children (Cathedral) — Gilded royal-purple sonic choir
        new(TileID.MarbleBlock, PaintID.PurplePaint, TileID.GoldBrick, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.MarbleBlock, PaintID.DeepPurplePaint, WallID.PurpleStainedGlass, PaintID.None,
            3, 34, 35, 0, 0, 5, BastionRoomMotif.StainedLancet, false, false),

        // 10: Iron Warriors (Factory) — Hazard-striped siege ordnance bay
        new(TileID.IronBrick, PaintID.GrayPaint, TileID.IronBrick, PaintID.BlackPaint, TileID.GoldBrick, PaintID.YellowPaint,
            WallID.IronBrick, PaintID.GrayPaint, WallID.CopperPlating, PaintID.YellowPaint,
            4, 0, 0, 0, 0, 0, BastionRoomMotif.HazardWorkshop, true, true),

        // 11: Night Lords (Tomb) — Midnight-blue & crimson terror alcove
        new(TileID.GraniteBlock, PaintID.DeepBluePaint, TileID.ObsidianBrick, PaintID.DeepBluePaint, TileID.RubyGemspark, PaintID.None,
            WallID.GraniteBlock, PaintID.DeepBluePaint, WallID.RubyGemspark, PaintID.None,
            1, 33, 34, 0, 0, 0, BastionRoomMotif.GemsparkConduit, false, true),

        // 12: World Eaters (Hive) — Crimson-brass blood fighting pit
        new(TileID.FleshBlock, PaintID.DeepRedPaint, TileID.ObsidianBrick, PaintID.RedPaint, TileID.GoldBrick, PaintID.None,
            WallID.Flesh, PaintID.DeepRedPaint, WallID.ObsidianBrick, PaintID.RedPaint,
            1, 13, 13, 0, 0, 0, BastionRoomMotif.BioRibs, false, true),

        // 13: Death Guard (Hive) — Mossy blight trench & toxic alcove
        new(TileID.Mudstone, PaintID.DeepGreenPaint, TileID.GrayBrick, PaintID.GreenPaint, TileID.BoneBlock, PaintID.GreenPaint,
            WallID.MudstoneBrick, PaintID.DeepGreenPaint, WallID.GreenStainedGlass, PaintID.None,
            8, 0, 0, 0, 0, 0, BastionRoomMotif.BioRibs, false, true),

        // 14: Thousand Sons (Tomb) — Lapis & gold arcane librarium
        new(TileID.MartianConduitPlating, PaintID.DeepBluePaint, TileID.GoldBrick, PaintID.None, TileID.SapphireGemspark, PaintID.None,
            WallID.MartianConduit, PaintID.DeepBluePaint, WallID.SapphireGemspark, PaintID.None,
            0, 34, 35, 0, 0, 0, BastionRoomMotif.LibraryArchive, false, false),

        // 15: Sons of Horus (City) — Sea-green & gold speartip war room
        new(TileID.StoneSlab, PaintID.DeepTealPaint, TileID.ObsidianBrick, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.StoneSlab, PaintID.TealPaint, WallID.ObsidianBrick, PaintID.None,
            2, 13, 13, 0, 0, 0, BastionRoomMotif.GothicArch, false, true),

        // 16: Word Bearers (Cathedral) — Dark crimson scriptorium & litany hall
        new(TileID.ObsidianBrick, PaintID.DeepRedPaint, TileID.ObsidianBrick, PaintID.BlackPaint, TileID.GrayBrick, PaintID.RedPaint,
            WallID.ObsidianBrick, PaintID.DeepRedPaint, WallID.RedStainedGlass, PaintID.None,
            7, 13, 13, 0, 0, 0, BastionRoomMotif.LibraryArchive, false, true),

        // 17: Alpha Legion (Tomb) — Mirrored teal-silver hydra cipher chamber
        new(TileID.MartianConduitPlating, PaintID.TealPaint, TileID.SilverBrick, PaintID.TealPaint, TileID.EmeraldGemspark, PaintID.CyanPaint,
            WallID.MartianConduit, PaintID.DeepTealPaint, WallID.DiamondGemspark, PaintID.TealPaint,
            9, 32, 33, 0, 0, 0, BastionRoomMotif.MirroredCipher, false, false),

        // 18: Black Templars (Cathedral) — Stark black-and-white crusade nave
        new(TileID.StoneSlab, PaintID.ShadowPaint, TileID.MarbleBlock, PaintID.WhitePaint, TileID.IronBrick, PaintID.BlackPaint,
            WallID.StoneSlab, PaintID.BlackPaint, WallID.WhiteDynasty, PaintID.None,
            4, 0, 0, 0, 0, 0, BastionRoomMotif.GothicArch, false, true),

        // 19: Grey Knights (Cathedral) — Silver-and-azure sanctum belfry
        new(TileID.PlatinumBrick, PaintID.None, TileID.SilverBrick, PaintID.None, TileID.SapphireGemspark, PaintID.None,
            WallID.PlatinumBrick, PaintID.None, WallID.BlueStainedGlass, PaintID.None,
            9, 34, 35, 0, 0, 0, BastionRoomMotif.StainedLancet, false, false),

        // 20: Deathwatch (Hive) — Fortified black-steel quarantine station
        new(TileID.IronBrick, PaintID.BlackPaint, TileID.TinPlating, PaintID.BlackPaint, TileID.SilverBrick, PaintID.RedPaint,
            WallID.IronBrick, PaintID.BlackPaint, WallID.TinPlating, PaintID.RedPaint,
            5, 32, 33, 0, 0, 0, BastionRoomMotif.QuarantineBunker, true, false),

        // 21: Black Legion (Factory) — Obsidian & gold despoiler warforge
        new(TileID.ObsidianBrick, PaintID.ShadowPaint, TileID.ObsidianBrick, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.ObsidianBrick, PaintID.BlackPaint, WallID.PurpleStainedGlass, PaintID.None,
            7, 13, 13, 0, 0, 0, BastionRoomMotif.ForgeHearth, true, true),

        // 22: Blood Ravens (Tomb) — Crimson & parchment reliquary archive
        new(TileID.StoneSlab, PaintID.DeepRedPaint, TileID.MarbleBlock, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.StoneSlab, PaintID.RedPaint, WallID.WhiteDynasty, PaintID.None,
            4, 34, 35, 0, 0, 0, BastionRoomMotif.LibraryArchive, false, false),

        // 23: Carcharodons (Hive) — Pale shark-grey & bone-tooth abyssal grotto
        new(TileID.StoneSlab, PaintID.GrayPaint, TileID.SmoothSandstone, PaintID.GrayPaint, TileID.BoneBlock, PaintID.WhitePaint,
            WallID.StoneSlab, PaintID.GrayPaint, WallID.Bone, PaintID.GrayPaint,
            9, 0, 0, 0, 0, 0, BastionRoomMotif.BioRibs, false, true),

        // 24: Imperial Guard (City) — Khaki bunker & garrison command post
        new(TileID.GrayBrick, PaintID.BrownPaint, TileID.StoneSlab, PaintID.GrayPaint, TileID.SandstoneBrick, PaintID.BrownPaint,
            WallID.Planked, PaintID.BrownPaint, WallID.GrayBrick, PaintID.BrownPaint,
            4, 0, 0, 0, 0, 0, BastionRoomMotif.HazardWorkshop, false, false),

        // 25: Golden Guardians (City) — Auramite & crimson palace colonnade
        new(TileID.GoldBrick, PaintID.None, TileID.MarbleBlock, PaintID.DeepRedPaint, TileID.Sunplate, PaintID.None,
            WallID.GoldBrick, PaintID.None, WallID.YellowStainedGlass, PaintID.None,
            4, 34, 35, 0, 0, 0, BastionRoomMotif.GildedColonnade, false, false),

        // 26: Sisters of Battle (Cathedral) — Sanctuary of faith & sacred flame
        new(TileID.MarbleBlock, PaintID.WhitePaint, TileID.MarbleBlock, PaintID.DeepRedPaint, TileID.GoldBrick, PaintID.None,
            WallID.MarbleBlock, PaintID.None, WallID.RedStainedGlass, PaintID.None,
            15, 34, 35, 0, 0, 0, BastionRoomMotif.ForgeHearth, false, false),

        // 27: Mechanists (Factory) — Crimson-brass cogitator & augmetic shrine
        new(TileID.CopperPlating, PaintID.DeepRedPaint, TileID.CopperPlating, PaintID.None, TileID.Cog, PaintID.None,
            WallID.CopperPipeWallpaper, PaintID.DeepRedPaint, WallID.CogWall, PaintID.None,
            15, 0, 0, 0, 0, 0, BastionRoomMotif.HazardWorkshop, true, true),

        // 28: Titans (Factory) — Cathedral-scale mechanical gantry bay
        new(TileID.TinPlating, PaintID.GrayPaint, TileID.IronBrick, PaintID.None, TileID.GoldBrick, PaintID.None,
            WallID.TinPlating, PaintID.GrayPaint, WallID.CogWall, PaintID.YellowPaint,
            4, 0, 0, 0, 0, 0, BastionRoomMotif.TitanGantry, true, true),

        // 29: Chaos (Hive) — Warp-scarred obsidian & amethyst rift shrine
        new(TileID.ObsidianBrick, PaintID.DeepPurplePaint, TileID.ObsidianBrick, PaintID.PurplePaint, TileID.CrystalBlock, PaintID.PurplePaint,
            WallID.ObsidianBrick, PaintID.DeepPurplePaint, WallID.AmethystGemspark, PaintID.None,
            7, 13, 13, 0, 0, 0, BastionRoomMotif.GemsparkConduit, false, true),

        // 30: Hive / Tyranids (Hive) — Prime chitin gestation chamber
        new(TileID.FleshBlock, PaintID.DeepPurplePaint, TileID.BoneBlock, PaintID.BrownPaint, TileID.BoneBlock, PaintID.None,
            WallID.Flesh, PaintID.DeepPurplePaint, WallID.Bone, PaintID.PurplePaint,
            15, 0, 0, 0, 0, 0, BastionRoomMotif.BioRibs, false, false),

        // 31: Tomb / Necrons (Tomb) — Dynastic black-and-emerald stasis crypt
        new(TileID.ObsidianBrick, PaintID.BlackPaint, TileID.GraniteBlock, PaintID.BlackPaint, TileID.EmeraldGemspark, PaintID.None,
            WallID.GraniteBlock, PaintID.BlackPaint, WallID.EmeraldGemspark, PaintID.None,
            2, 33, 34, 0, 0, 0, BastionRoomMotif.GemsparkConduit, false, false),

        // 32: Orc Scrap (Factory) — Cobbled scrapyard iron & wood mekshop
        new(TileID.CopperPlating, PaintID.OrangePaint, TileID.BorealWood, PaintID.BrownPaint, TileID.Cog, PaintID.RedPaint,
            WallID.Planked, PaintID.RedPaint, WallID.CogWall, PaintID.OrangePaint,
            15, 0, 0, 0, 0, 0, BastionRoomMotif.ScrapMekshop, true, true),

        // 33: Azure Suits & Drones (Tomb) — Clean high-tech white & azure bay
        new(TileID.MartianConduitPlating, PaintID.WhitePaint, TileID.MartianConduitPlating, PaintID.DeepSkyBluePaint, TileID.SapphireGemspark, PaintID.None,
            WallID.MartianConduit, PaintID.WhitePaint, WallID.SapphireGemspark, PaintID.None,
            5, 32, 33, 0, 0, 0, BastionRoomMotif.MirroredCipher, false, false)
    ];

    /// <summary>
    /// Constructs an individualized chamber for faction <paramref name="factionId"/> inside the
    /// rectangle [<paramref name="leftDx"/>..<paramref name="rightDx"/>] with solid floor at
    /// <paramref name="floorDy"/> and solid ceiling at <paramref name="ceilingDy"/>.
    /// Guarantees open entry archways (never closed doors), distinctive faction identity, and
    /// a collision-free arrival pad at the room center returning exact feet pixels.
    /// </summary>
    public static Vector2 BuildChamber(
        BastionCanvas c,
        int factionId,
        int leftDx,
        int rightDx,
        int ceilingDy,
        int floorDy,
        bool openWest,
        bool openEast)
    {
        BastionChamberTheme theme = Themes[Math.Clamp(factionId, 0, Themes.Length - 1)];
        int width = rightDx - leftDx + 1;
        int height = floorDy - ceilingDy + 1;
        int innerLeft = leftDx + 2;
        int innerRight = rightDx - 2;
        int innerTop = ceilingDy + 2;
        int innerFloor = floorDy;
        int centerDx = (innerLeft + innerRight) / 2;

        // 1. Thick outer shell (2-tile masonry border so rooms feel monumental and isolated).
        c.FillTileRect(leftDx, ceilingDy, width, 2, theme.ShellTile, theme.ShellPaint);
        c.FillTileRect(leftDx, floorDy, width, 2, theme.FloorTile, theme.FloorPaint);
        c.FillTileRect(leftDx, ceilingDy, 2, height, theme.ShellTile, theme.ShellPaint);
        c.FillTileRect(rightDx - 1, ceilingDy, 2, height, theme.ShellTile, theme.ShellPaint);

        // Trim band embedded cleanly into floor underside and ceiling edge.
        for (int x = leftDx + 1; x <= rightDx - 1; x++)
        {
            c.SetTile(x, ceilingDy + 1, (x - leftDx) % 3 == 0 ? theme.TrimTile : theme.ShellTile,
                (x - leftDx) % 3 == 0 ? theme.TrimPaint : theme.ShellPaint);
            c.SetTile(x, floorDy + 1, (x - leftDx) % 4 == 0 ? theme.TrimTile : theme.FloorTile,
                (x - leftDx) % 4 == 0 ? theme.TrimPaint : theme.FloorPaint);
        }

        // 2. Carve spacious interior and apply faction wall backdrop.
        int innerW = innerRight - innerLeft + 1;
        int innerH = innerFloor - innerTop;
        c.CarveRoom(innerLeft, innerTop, innerW, innerH, theme.BackWall, theme.BackWallPaint);

        // 3. Apply individualized architectural motif inside background walls & upper ceiling.
        ApplyMotif(c, theme, innerLeft, innerRight, innerTop, innerFloor, centerDx);

        // 4. Open archways on requested side(s): at least 5 tiles tall, never obstructed.
        int archHeight = Math.Min(6, innerH - 1);
        if (openWest)
            c.CarveArchway(leftDx, floorDy, 2, archHeight, theme.BackWall, theme.BackWallPaint, theme.TrimTile, theme.TrimPaint);
        if (openEast)
            c.CarveArchway(rightDx - 1, floorDy, 2, archHeight, theme.BackWall, theme.BackWallPaint, theme.TrimTile, theme.TrimPaint);

        // 5. Place non-blocking faction furnishings in left & right side bays (keeping center arrival pad clear!).
        PlaceFurnishings(c, theme, innerLeft, innerRight, innerTop, innerFloor, centerDx);

        // 6. Wall torches for crisp visibility at all lighting levels (never collide with players).
        int torchY = Math.Max(innerTop + 2, innerFloor - 5);
        c.PlaceTorch(innerLeft + 1, torchY, theme.TorchStyle);
        c.PlaceTorch(innerRight - 1, torchY, theme.TorchStyle);
        c.PlaceTorch(centerDx - 4, innerTop + 2, theme.TorchStyle);
        c.PlaceTorch(centerDx + 4, innerTop + 2, theme.TorchStyle);

        // 7. Guarantee solid floor (>= 7 tiles wide) & 6-tile clear arrival box at center.
        return c.EnsureArrivalPad(centerDx, innerFloor, theme.FloorTile, theme.FloorPaint,
            theme.BackWall, theme.BackWallPaint, halfWidth: 4, clearance: 6);
    }

    private static void ApplyMotif(
        BastionCanvas c,
        BastionChamberTheme theme,
        int innerLeft,
        int innerRight,
        int innerTop,
        int innerFloor,
        int centerDx)
    {
        int innerH = innerFloor - innerTop;

        // Sloped ceiling haunches in upper corners (strictly above 5-tile player clearance).
        if (innerH >= 8)
        {
            c.SetTile(innerLeft, innerTop, theme.TrimTile, theme.TrimPaint, SlopeType.SlopeUpLeft);
            c.SetTile(innerRight, innerTop, theme.TrimTile, theme.TrimPaint, SlopeType.SlopeUpRight);
        }

        switch (theme.Motif)
        {
            case BastionRoomMotif.StainedLancet:
                // Tall gothic lancet stained-glass windows flanking the center.
                for (int wy = innerTop + 1; wy <= innerFloor - 3; wy++)
                {
                    c.SetWall(centerDx - 5, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(centerDx - 4, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(centerDx + 4, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(centerDx + 5, wy, theme.AccentWall, theme.AccentWallPaint);
                    if (wy <= innerFloor - 4)
                    {
                        c.SetWall(centerDx - 1, wy, theme.AccentWall, theme.AccentWallPaint);
                        c.SetWall(centerDx, wy, theme.AccentWall, theme.AccentWallPaint);
                        c.SetWall(centerDx + 1, wy, theme.AccentWall, theme.AccentWallPaint);
                    }
                }
                break;

            case BastionRoomMotif.HazardWorkshop:
                // Industrial dado stripe + machinery accent backing.
                for (int x = innerLeft; x <= innerRight; x++)
                {
                    byte stripe = (x & 1) == 0 ? PaintID.YellowPaint : PaintID.BlackPaint;
                    c.SetWall(x, innerFloor - 1, WallID.IronBrick, stripe);
                    c.SetWall(x, innerFloor - 2, WallID.IronBrick, stripe);
                    if (x >= centerDx - 4 && x <= centerDx + 4)
                        c.SetWall(x, innerTop + 1, theme.AccentWall, theme.AccentWallPaint);
                }
                break;

            case BastionRoomMotif.ForgeHearth:
                // Warm non-damaging LivingFire recessed high in ceiling hearth alcove (well above player head!).
                for (int x = centerDx - 2; x <= centerDx + 2; x++)
                {
                    c.SetWall(x, innerTop, WallID.ObsidianBrick, PaintID.None);
                    c.SetWall(x, innerTop + 1, theme.AccentWall, theme.AccentWallPaint);
                    if (innerH >= 8 && Math.Abs(x - centerDx) <= 1)
                        c.SetTile(x, innerTop, TileID.LivingFire);
                }
                for (int wy = innerTop + 2; wy <= innerFloor - 2; wy++)
                {
                    c.SetWall(centerDx - 4, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(centerDx + 4, wy, theme.AccentWall, theme.AccentWallPaint);
                }
                break;

            case BastionRoomMotif.BioRibs:
                // Curved organic exoskeleton ribs along background wall + ceiling bone teeth (high above clearance).
                for (int x = innerLeft + 2; x <= innerRight - 2; x += 4)
                {
                    for (int wy = innerTop; wy < innerFloor; wy++)
                        c.SetWall(x, wy, theme.AccentWall, theme.AccentWallPaint);
                    if (innerH >= 8)
                        c.SetTile(x, innerTop, TileID.BoneBlock, theme.TrimPaint, SlopeType.Solid);
                }
                break;

            case BastionRoomMotif.GemsparkConduit:
                // Luminous geometric circuit bands running across ceiling & vertical monolith stripes.
                for (int x = innerLeft + 1; x <= innerRight - 1; x++)
                    c.SetWall(x, innerTop + 1, theme.AccentWall, theme.AccentWallPaint);
                for (int wy = innerTop + 1; wy < innerFloor; wy++)
                {
                    c.SetWall(centerDx - 5, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(centerDx + 5, wy, theme.AccentWall, theme.AccentWallPaint);
                }
                break;

            case BastionRoomMotif.LibraryArchive:
                // Vaulted archive alcove with ornate center tapestry backdrop.
                for (int wy = innerTop + 1; wy <= innerFloor - 2; wy++)
                {
                    for (int x = centerDx - 3; x <= centerDx + 3; x++)
                        c.SetWall(x, wy, theme.AccentWall, theme.AccentWallPaint);
                }
                break;

            case BastionRoomMotif.MirroredCipher:
                // Crisp symmetric mirror panels left & right with subtle glowing center axis.
                for (int wy = innerTop + 1; wy <= innerFloor - 2; wy++)
                {
                    c.SetWall(centerDx, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(innerLeft + 3, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(innerRight - 3, wy, theme.AccentWall, theme.AccentWallPaint);
                }
                break;

            case BastionRoomMotif.ScrapMekshop:
                // Cobbled asymmetric scrap plating patchwork in background walls.
                for (int wy = innerTop; wy < innerFloor; wy++)
                {
                    for (int x = innerLeft; x <= innerRight; x++)
                    {
                        if (((x * 3 + wy * 5) & 7) < 2)
                            c.SetWall(x, wy, theme.AccentWall, theme.AccentWallPaint);
                    }
                }
                break;

            case BastionRoomMotif.GildedColonnade:
                // Twin royal marble/gold wall pilasters with tall stained-glass window center.
                for (int wy = innerTop; wy < innerFloor; wy++)
                {
                    c.SetWall(innerLeft + 2, wy, WallID.GoldBrick, PaintID.None);
                    c.SetWall(innerRight - 2, wy, WallID.GoldBrick, PaintID.None);
                    if (wy >= innerTop + 1 && wy <= innerFloor - 3)
                    {
                        c.SetWall(centerDx - 2, wy, theme.AccentWall, theme.AccentWallPaint);
                        c.SetWall(centerDx + 2, wy, theme.AccentWall, theme.AccentWallPaint);
                    }
                }
                break;

            case BastionRoomMotif.TitanGantry:
                // Massive industrial scaffolding bay with upper maintenance catwalk platforms.
                for (int x = innerLeft + 1; x <= innerRight - 1; x += 5)
                {
                    for (int wy = innerTop; wy < innerFloor; wy++)
                        c.SetWall(x, wy, theme.AccentWall, theme.AccentWallPaint);
                }
                if (innerH >= 11)
                {
                    c.PlacePlatformRow(innerLeft, innerFloor - 6, 5, 19, PaintID.GrayPaint);
                    c.PlacePlatformRow(innerRight - 4, innerFloor - 6, 5, 19, PaintID.GrayPaint);
                }
                break;

            case BastionRoomMotif.QuarantineBunker:
                // Heavy bolted steel ribs & red warning band across upper bulkhead.
                for (int x = innerLeft; x <= innerRight; x++)
                {
                    c.SetWall(x, innerTop + 2, theme.AccentWall, theme.AccentWallPaint);
                    if ((x - innerLeft) % 4 == 0)
                    {
                        for (int wy = innerTop; wy < innerFloor; wy++)
                            c.SetWall(x, wy, WallID.TinPlating, PaintID.BlackPaint);
                    }
                }
                break;

            default:
                // GothicArch: ribbed stone wall buttresses & arched niche.
                for (int wy = innerTop; wy < innerFloor; wy++)
                {
                    c.SetWall(innerLeft + 3, wy, theme.AccentWall, theme.AccentWallPaint);
                    c.SetWall(innerRight - 3, wy, theme.AccentWall, theme.AccentWallPaint);
                }
                break;
        }

        // Optional decorative iron chains hung near corners (strictly outside center arrival box!).
        if (theme.HasChains && innerH >= 8)
        {
            c.PlaceChainColumn(innerLeft + 1, innerTop, innerTop + 3, PaintID.GrayPaint);
            c.PlaceChainColumn(innerRight - 1, innerTop, innerTop + 3, PaintID.GrayPaint);
        }
    }

    private static void PlaceFurnishings(
        BastionCanvas c,
        BastionChamberTheme theme,
        int innerLeft,
        int innerRight,
        int innerTop,
        int innerFloor,
        int centerDx)
    {
        int leftBay = innerLeft + 3;
        int rightBay = innerRight - 3;

        // Only place side furnishings if cleanly outside the center arrival zone (centerDx +/- 4).
        bool wideEnough = leftBay + 2 < centerDx - 3 && rightBay - 2 > centerDx + 3;

        if (wideEnough)
        {
            // Left bay: Forge / Bookcase / Tactical Table
            if (theme.HasForge)
            {
                int forgeType = ModContent.TileType<ImperialForge>();
                if (forgeType > 0)
                    c.PlaceObject(leftBay, innerFloor - 1, forgeType);
                else
                    c.PlaceObject(leftBay, innerFloor - 1, TileID.Anvils);
            }
            else if (theme.Motif == BastionRoomMotif.LibraryArchive)
            {
                c.PlaceObject(leftBay, innerFloor - 1, TileID.Bookcases, theme.BookcaseStyle);
            }
            else
            {
                c.PlaceObject(leftBay, innerFloor - 1, TileID.Tables, theme.TableStyle);
                c.PlaceObject(leftBay - 2, innerFloor - 1, TileID.Chairs, theme.ChairStyle, dir: 1);
            }

            // Right bay: Bookcase / WorkBench / Candelabra + Chair
            if (theme.Motif == BastionRoomMotif.LibraryArchive)
            {
                c.PlaceObject(rightBay, innerFloor - 1, TileID.Bookcases, theme.BookcaseStyle);
            }
            else if (theme.Motif is BastionRoomMotif.HazardWorkshop or BastionRoomMotif.ScrapMekshop or BastionRoomMotif.TitanGantry)
            {
                c.PlaceObject(rightBay, innerFloor - 1, TileID.Anvils);
                c.PlaceObject(rightBay - 2, innerFloor - 1, TileID.WorkBenches);
            }
            else
            {
                c.PlaceObject(rightBay, innerFloor - 1, TileID.WorkBenches);
                c.PlaceObject(rightBay - 2, innerFloor - 1, TileID.Candelabras);
            }
        }

        // Ceiling banners hung near edges (non-solid, high above arrival pad).
        if (innerFloor - innerTop >= 9)
        {
            c.PlaceObject(innerLeft + 2, innerTop, TileID.Banners, theme.BannerStyle);
            c.PlaceObject(innerRight - 2, innerTop, TileID.Banners, theme.BannerStyle);
        }
    }
}
