using System;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Architectural blueprints for all 5 monumental, enterable, playable landmarks:
/// 0: Gothic City with Evacuation Streets (6 faction chambers)
/// 1: Ornate Cathedral with Rose Window Nave (7 faction chambers)
/// 2: Industrial Factory with Assembly Line & Titan Gantry (7 faction chambers)
/// 3: Organic Underground Hive with Bio-Artery Loop (7 faction chambers)
/// 4: Spatial Underground Tomb with Monolith Nexus (7 faction chambers)
/// </summary>
internal static class BastionBlueprints
{
    public readonly record struct SiteSpec(int Width, int Height, int GroundFloorDy, bool UndergroundPreferred);

    public static SiteSpec GetSpec(int siteId, bool skyVariant)
    {
        SiteSpec core = siteId switch
        {
            0 => new SiteSpec(168, 64, 46, false),
            1 => new SiteSpec(172, 68, 50, false),
            2 => new SiteSpec(174, 66, 48, false),
            3 => new SiteSpec(168, 64, 46, true),
            4 => new SiteSpec(170, 66, 48, true),
            _ => new SiteSpec(168, 64, 46, false)
        };

        // Sky-vault covered-earth variants need extra vertical room for sculpted keel or vault crust.
        if (!skyVariant)
            return core;

        return core.UndergroundPreferred
            ? core with { Width = core.Width + 12, Height = core.Height + 14 }
            : core with { Height = core.Height + 14 };
    }

    public static void BuildSite(
        BastionCanvas c,
        int siteId,
        bool skyVariant,
        bool worldGen,
        out Vector2 siteFeet,
        Vector2[] postFeet)
    {
        siteFeet = Vector2.Zero;
        switch (siteId)
        {
            case 0:
                BuildGothicCity(c, skyVariant, worldGen, out siteFeet, postFeet);
                break;
            case 1:
                BuildOrnateCathedral(c, skyVariant, worldGen, out siteFeet, postFeet);
                break;
            case 2:
                BuildIndustrialFactory(c, skyVariant, worldGen, out siteFeet, postFeet);
                break;
            case 3:
                BuildOrganicHive(c, skyVariant, worldGen, out siteFeet, postFeet);
                break;
            case 4:
                BuildSpatialTomb(c, skyVariant, worldGen, out siteFeet, postFeet);
                break;
        }
    }

    // =========================================================================
    // SITE 0: GOTHIC CITY WITH EVACUATION STREETS (168 x 64)
    // Factions: 1 White Scars, 3 Imperial Fists, 6 Ultramarines,
    //           15 Sons of Horus, 24 Guard, 25 Golden Guardians
    // =========================================================================
    private static void BuildGothicCity(BastionCanvas c, bool skyVariant, bool worldGen, out Vector2 siteFeet, Vector2[] postFeet)
    {
        const int W = 168;
        const int StreetY = 46;
        const int SubFloorY = 58;
        const int Floor2Y = 34;
        const int Floor3Y = 22;

        // Clear sky space above the street silhouette during WorldGen so hills never bury the city.
        if (worldGen)
            c.ClearTileRect(0, 0, W, StreetY);

        // 1. Sub-street Evacuation Shelter Tunnel spanning beneath both quarters & central plaza.
        c.FillTileRect(16, StreetY, W - 32, SubFloorY - StreetY + 3, TileID.GrayBrick);
        c.CarveRoom(20, StreetY + 2, W - 40, SubFloorY - StreetY - 2, WallID.StoneSlab, PaintID.GrayPaint);
        for (int x = 26; x < W - 26; x += 12)
        {
            c.SetWall(x, StreetY + 2, WallID.GrayBrick);
            c.PlaceTorch(x, StreetY + 4, 0);
        }

        // 2. Continuous Evacuation Avenue roadbed from West Gate (0) to East Gate (167).
        c.FillTileRect(0, StreetY, W, 2, TileID.StoneSlab);
        for (int x = 2; x < W - 2; x++)
        {
            // Evacuation chevron stripe markings along street deck.
            if (x % 6 is 0 or 1)
                c.SetTile(x, StreetY + 1, TileID.StoneSlab, PaintID.DeepYellowPaint);
        }

        // 3. West & East Gothic Gatehouses (tall open 7-tile portals so players walk straight in!).
        BuildGatehouse(c, 0, StreetY, facingRight: true);
        BuildGatehouse(c, W - 16, StreetY, facingRight: false);

        // Open evacuation street fence & lamps along West & East boulevards.
        for (int x = 16; x <= 25; x++)
            c.SetWall(x, StreetY - 1, WallID.WroughtIronFence);
        for (int x = 143; x <= 151; x++)
            c.SetWall(x, StreetY - 1, WallID.WroughtIronFence);
        c.PlaceObject(20, StreetY - 1, TileID.Lampposts);
        c.PlaceObject(147, StreetY - 1, TileID.Lampposts);

        // 4. Central Evacuation Battle Plaza (dx = 58..110, width 52) + Towering Gothic Clock Belfry!
        // Background low gothic arcade + open sky combat sightline.
        for (int x = 58; x <= 110; x++)
        {
            c.SetWall(x, StreetY - 1, WallID.WroughtIronFence);
            c.SetWall(x, StreetY - 2, WallID.WroughtIronFence);
        }

        // Belfry clock tower backdrop rising in center (background walls & elevated archways — zero ground blockage!).
        c.FillWallRect(76, 12, 17, StreetY - 12, WallID.StoneSlab);
        c.FillWallRect(79, 16, 11, 10, WallID.YellowStainedGlass);
        c.FillTileRect(75, 11, 19, 2, TileID.GoldBrick);
        // Pointed gothic needle spire rising to dy = 3.
        for (int step = 0; step < 8; step++)
        {
            int sx = 77 + step;
            int sw = 15 - step * 2;
            if (sw > 0)
                c.FillTileRect(sx, 10 - step, sw, 1, step >= 6 ? TileID.GoldBrick : TileID.ObsidianBrick);
        }

        // Twin combat overpass bridges across the Central Plaza (clear headroom above StreetY!).
        c.PlacePlatformRow(60, StreetY - 7, 18, 19, PaintID.GrayPaint);
        c.PlacePlatformRow(90, StreetY - 7, 18, 19, PaintID.GrayPaint);
        c.PlacePlatformRow(68, StreetY - 14, 32, 19, PaintID.GrayPaint);

        // Plaza streetlamps flanking arrival pad (kept clear of centerDx +/- 5!).
        c.PlaceObject(64, StreetY - 1, TileID.Lampposts);
        c.PlaceObject(104, StreetY - 1, TileID.Lampposts);
        c.PlaceTorch(76, StreetY - 5, 0);
        c.PlaceTorch(92, StreetY - 5, 0);

        // 5. West & East Grand Stairwells linking Underpass -> Street -> 2nd -> 3rd Stories!
        c.FillTileRect(49, 10, 9, StreetY - 10, TileID.GrayBrick);
        c.FillTileRect(110, 10, 9, StreetY - 10, TileID.GrayBrick);
        c.BuildStairShaft(49, Floor3Y, SubFloorY, 8, WallID.StoneSlab, PaintID.None, 19, PaintID.GrayPaint, TileID.GrayBrick);
        c.BuildStairShaft(111, Floor3Y, SubFloorY, 8, WallID.StoneSlab, PaintID.None, 19, PaintID.GrayPaint, TileID.GrayBrick);

        // Open stair portals onto Central Plaza & upper plaza bridges.
        c.CarveArchway(57, StreetY, 2, 7, WallID.StoneSlab, PaintID.None, TileID.GoldBrick);
        c.CarveArchway(109, StreetY, 2, 7, WallID.StoneSlab, PaintID.None, TileID.GoldBrick);
        c.CarveArchway(57, Floor2Y, 2, 6, WallID.StoneSlab, PaintID.None, TileID.GoldBrick);
        c.CarveArchway(109, Floor2Y, 2, 6, WallID.StoneSlab, PaintID.None, TileID.GoldBrick);
        c.CarveArchway(57, Floor3Y, 2, 6, WallID.StoneSlab, PaintID.None, TileID.GoldBrick);
        c.CarveArchway(109, Floor3Y, 2, 6, WallID.StoneSlab, PaintID.None, TileID.GoldBrick);
        // Connect upper 3rd stories directly across the Belfry via a high skybridge!
        c.PlacePlatformRow(58, Floor3Y, 52, 19, PaintID.YellowPaint);

        // Open stairwell entry into Underpass Shelter.
        c.CarveArchway(57, SubFloorY, 2, 6, WallID.StoneSlab, PaintID.GrayPaint, TileID.GrayBrick);
        c.CarveArchway(109, SubFloorY, 2, 6, WallID.StoneSlab, PaintID.GrayPaint, TileID.GrayBrick);

        // 6. Six Individualized Faction Chambers (West Quarter + East Quarter, 3 stories each).
        // West Quarter (dx = 26..48):
        postFeet[3] = BastionChambers.BuildChamber(c, 3, 26, 48, Floor2Y, StreetY, openWest: true, openEast: true);
        postFeet[6] = BastionChambers.BuildChamber(c, 6, 26, 48, Floor3Y, Floor2Y, openWest: false, openEast: true);
        postFeet[1] = BastionChambers.BuildChamber(c, 1, 26, 48, 10, Floor3Y, openWest: false, openEast: true);

        // East Quarter (dx = 119..141):
        postFeet[15] = BastionChambers.BuildChamber(c, 15, 119, 141, Floor2Y, StreetY, openWest: true, openEast: true);
        postFeet[24] = BastionChambers.BuildChamber(c, 24, 119, 141, Floor3Y, Floor2Y, openWest: true, openEast: false);
        postFeet[25] = BastionChambers.BuildChamber(c, 25, 119, 141, 10, Floor3Y, openWest: true, openEast: false);

        // Gothic rooftops / gabled pinnacles crowning both Quarters.
        BuildGothicRoof(c, 26, 10, 23, TileID.ObsidianBrick, TileID.GoldBrick);
        BuildGothicRoof(c, 119, 10, 23, TileID.ObsidianBrick, TileID.GoldBrick);
        BuildCrenellations(c, 49, 10, 9, TileID.StoneSlab);
        BuildCrenellations(c, 110, 10, 9, TileID.StoneSlab);

        // 7. Foundation blending (WorldGen) OR Sculpted Covered-Earth Keel (Sky-Vault Variant).
        if (skyVariant)
            c.BuildCoveredEarthKeel(W, SubFloorY + 2, 11, TileID.Dirt, TileID.Stone, TileID.StoneSlab, PaintID.GrayPaint);
        else if (worldGen)
        {
            c.AnchorToSurfaceTerrain(W, SubFloorY + 2, 18, TileID.StoneSlab, PaintID.None, TileID.Stone);
            c.CarveExteriorApproach(0, StreetY, -1, 12, TileID.StoneSlab, PaintID.None);
            c.CarveExteriorApproach(W - 1, StreetY, 1, 12, TileID.StoneSlab, PaintID.None);
        }

        // 8. Guaranteed safe arrival pad for Site 0 (Central Evacuation Plaza).
        siteFeet = c.EnsureArrivalPad(84, StreetY, TileID.StoneSlab, PaintID.None, WallID.StoneSlab, PaintID.None, halfWidth: 5, clearance: 7);
    }

    // =========================================================================
    // SITE 1: ORNATE CATHEDRAL WITH ROSE WINDOW NAVE (172 x 68)
    // Factions: 0 Dark Angels, 4 Blood Angels, 9 Emperor's Children,
    //           16 Word Bearers, 18 Black Templars, 19 Grey Knights, 26 Sisters
    // =========================================================================
    private static void BuildOrnateCathedral(BastionCanvas c, bool skyVariant, bool worldGen, out Vector2 siteFeet, Vector2[] postFeet)
    {
        const int W = 172;
        const int NaveY = 50;
        const int CryptY = 62;
        const int GalleryY = 38;
        const int BelfryFloorY = 22;

        if (worldGen)
            c.ClearTileRect(0, 0, W, NaveY);

        // 1. Massive Marble & Gold Basilica Base + Crypt Cloister Loop.
        c.FillTileRect(14, NaveY, W - 28, CryptY - NaveY + 3, TileID.StoneSlab);
        c.CarveRoom(50, NaveY + 2, W - 100, CryptY - NaveY - 2, WallID.MarbleBlock, PaintID.GrayPaint);
        for (int x = 56; x <= W - 56; x += 10)
            c.PlaceTorch(x, NaveY + 4, 0);

        // 2. Twin Exterior Porticos (West dx = 0..25, East dx = 147..171) with flying buttresses.
        c.FillTileRect(0, NaveY, 26, 2, TileID.MarbleBlock);
        c.FillTileRect(146, NaveY, 26, 2, TileID.MarbleBlock);
        BuildCathedralPortico(c, 0, NaveY, facingRight: true);
        BuildCathedralPortico(c, W - 16, NaveY, facingRight: false);

        // 3. Grand Central Vaulted Nave (dx = 58..114, width 56, height 26!) + Giant Stained Glass Rose Window!
        c.FillTileRect(56, 22, 60, 2, TileID.MarbleBlock);
        c.FillTileRect(56, NaveY, 60, 2, TileID.MarbleBlock);
        c.CarveRoom(58, 24, 56, NaveY - 24, WallID.MarbleBlock);

        // Architectural marble rib pillars & glowing stained glass lancets across the Nave.
        for (int x = 62; x <= 110; x += 8)
        {
            for (int y = 24; y < NaveY; y++)
                c.SetWall(x, y, WallID.GoldBrick);
        }

        // Giant Rose Window centered at (86, 36), radius 9 in background stained glass!
        for (int dy = -9; dy <= 9; dy++)
        {
            for (int dx = -9; dx <= 9; dx++)
            {
                int d2 = dx * dx + dy * dy;
                if (d2 > 86) continue;
                ushort glass = d2 switch
                {
                    <= 12 => WallID.YellowStainedGlass,
                    <= 34 => WallID.RedStainedGlass,
                    <= 58 => WallID.BlueStainedGlass,
                    _ => WallID.PurpleStainedGlass
                };
                c.SetWall(86 + dx, 36 + dy, glass);
            }
        }

        // 3 tiers of gilded combat choir balconies across the Grand Nave.
        c.PlacePlatformRow(60, NaveY - 7, 18, 29, PaintID.YellowPaint);
        c.PlacePlatformRow(94, NaveY - 7, 18, 29, PaintID.YellowPaint);
        c.PlacePlatformRow(66, NaveY - 14, 40, 29, PaintID.YellowPaint);
        c.PlacePlatformRow(58, NaveY - 21, 56, 29, PaintID.YellowPaint);

        // Gilded chandeliers & braziers flanking the sanctuary (clear of arrival pad).
        c.PlaceObject(66, NaveY - 1, TileID.Candelabras);
        c.PlaceObject(106, NaveY - 1, TileID.Candelabras);
        c.PlaceTorch(72, NaveY - 5, 0);
        c.PlaceTorch(100, NaveY - 5, 0);

        // 4. West & East Cathedral Stairwells linking Crypt (62) -> Nave (50) -> Gallery (38) -> Upper Belfry (22).
        c.FillTileRect(50, 18, 8, CryptY - 18, TileID.MarbleBlock);
        c.FillTileRect(114, 18, 8, CryptY - 18, TileID.MarbleBlock);
        c.BuildStairShaft(50, BelfryFloorY, CryptY, 7, WallID.MarbleBlock, PaintID.None, 29, PaintID.YellowPaint, TileID.MarbleBlock);
        c.BuildStairShaft(115, BelfryFloorY, CryptY, 7, WallID.MarbleBlock, PaintID.None, 29, PaintID.YellowPaint, TileID.MarbleBlock);

        // Open arches connecting stairwells into Crypt, Nave, Gallery, and Upper Belfry catwalks.
        int[] floors = [CryptY, NaveY, GalleryY, BelfryFloorY];
        foreach (int fy in floors)
        {
            c.CarveArchway(57, fy, 2, 6, WallID.MarbleBlock, PaintID.None, TileID.GoldBrick);
            c.CarveArchway(113, fy, 2, 6, WallID.MarbleBlock, PaintID.None, TileID.GoldBrick);
        }
        // Upper sky-galleries bridging both stairwells directly to the central Grey Knights Belfry Sanctum!
        c.PlacePlatformRow(57, BelfryFloorY, 17, 29, PaintID.None);
        c.PlacePlatformRow(99, BelfryFloorY, 16, 29, PaintID.None);

        // 5. Seven Individualized Faction Chambers:
        // West Transept & Lower Crypt (dx = 26..49):
        postFeet[0] = BastionChambers.BuildChamber(c, 0, 26, 49, NaveY, CryptY, openWest: false, openEast: true);
        postFeet[18] = BastionChambers.BuildChamber(c, 18, 26, 49, GalleryY, NaveY, openWest: true, openEast: true);
        postFeet[4] = BastionChambers.BuildChamber(c, 4, 26, 49, 26, GalleryY, openWest: false, openEast: true);

        // East Transept & Lower Crypt (dx = 122..145):
        postFeet[16] = BastionChambers.BuildChamber(c, 16, 122, 145, NaveY, CryptY, openWest: true, openEast: false);
        postFeet[26] = BastionChambers.BuildChamber(c, 26, 122, 145, GalleryY, NaveY, openWest: true, openEast: true);
        postFeet[9] = BastionChambers.BuildChamber(c, 9, 122, 145, 26, GalleryY, openWest: true, openEast: false);

        // Upper Central Silver Sanctum (Grey Knights, dx = 74..98, floor = BelfryFloorY = 22):
        postFeet[19] = BastionChambers.BuildChamber(c, 19, 74, 98, 10, BelfryFloorY, openWest: true, openEast: true);

        // 6. Soaring Cathedral Spires & Flying Buttresses!
        BuildGothicRoof(c, 26, 26, 24, TileID.MarbleBlock, TileID.GoldBrick);
        BuildGothicRoof(c, 122, 26, 24, TileID.MarbleBlock, TileID.GoldBrick);
        // Central needle spire rising above Grey Knights Sanctum from dy = 10 up to dy = 1.
        for (int step = 0; step < 10; step++)
        {
            int sx = 76 + step;
            int sw = 21 - step * 2;
            if (sw > 0)
                c.FillTileRect(sx, 9 - step, sw, 1, step >= 7 ? TileID.GoldBrick : TileID.PlatinumBrick);
        }
        // Twin bell-tower finials above stairwells.
        BuildGothicRoof(c, 50, 14, 8, TileID.GoldBrick, TileID.Sunplate);
        BuildGothicRoof(c, 114, 14, 8, TileID.GoldBrick, TileID.Sunplate);

        // 7. Foundation / Sky-Vault Keel.
        if (skyVariant)
            c.BuildCoveredEarthKeel(W, CryptY + 2, 11, TileID.Dirt, TileID.Stone, TileID.MarbleBlock, PaintID.None);
        else if (worldGen)
        {
            c.AnchorToSurfaceTerrain(W, CryptY + 2, 18, TileID.MarbleBlock, PaintID.None, TileID.Stone);
            c.CarveExteriorApproach(0, NaveY, -1, 12, TileID.MarbleBlock, PaintID.None);
            c.CarveExteriorApproach(W - 1, NaveY, 1, 12, TileID.MarbleBlock, PaintID.None);
        }

        // 8. Guaranteed safe arrival pad for Site 1 (Grand Cathedral Nave).
        siteFeet = c.EnsureArrivalPad(86, NaveY, TileID.MarbleBlock, PaintID.None, WallID.MarbleBlock, PaintID.None, halfWidth: 5, clearance: 7);
    }

    // =========================================================================
    // SITE 2: INDUSTRIAL FACTORY WITH ASSEMBLY LINE & TITAN GANTRY (174 x 66)
    // Factions: 5 Iron Hands, 7 Salamanders, 10 Iron Warriors, 21 Black Legion,
    //           27 Mechanists, 28 Titans, 32 Orc Scrap
    // =========================================================================
    private static void BuildIndustrialFactory(BastionCanvas c, bool skyVariant, bool worldGen, out Vector2 siteFeet, Vector2[] postFeet)
    {
        const int W = 174;
        const int AssemblyY = 48;
        const int ConduitY = 60;
        const int UpperWingY = 36;
        const int GantryY = 24;

        if (worldGen)
            c.ClearTileRect(0, 0, W, AssemblyY);

        // 1. Lower Maintenance Conduit Tunnel spanning beneath the assembly line.
        c.FillTileRect(16, AssemblyY, W - 32, ConduitY - AssemblyY + 3, TileID.IronBrick);
        c.CarveRoom(50, AssemblyY + 2, W - 100, ConduitY - AssemblyY - 2, WallID.CopperPipeWallpaper, PaintID.GrayPaint);
        for (int x = 58; x <= W - 58; x += 12)
            c.PlaceTorch(x, AssemblyY + 4, 6);

        // 2. West & East Loading Docks (open industrial portals).
        c.FillTileRect(0, AssemblyY, 26, 2, TileID.TinPlating);
        c.FillTileRect(148, AssemblyY, 26, 2, TileID.TinPlating);
        BuildIndustrialPortal(c, 0, AssemblyY, facingRight: true);
        BuildIndustrialPortal(c, W - 14, AssemblyY, facingRight: false);

        // 3. Central Assembly Line & Gantry Hall (dx = 58..116, width 58, height 22!).
        c.FillTileRect(56, GantryY, 62, 2, TileID.TinPlating);
        c.FillTileRect(56, AssemblyY, 62, 2, TileID.IronBrick);
        c.CarveRoom(58, GantryY + 2, 58, AssemblyY - GantryY - 2, WallID.TinPlating, PaintID.GrayPaint);

        // Assembly line roller-cog inlaid under-floor track & industrial backdrop ribs.
        for (int x = 58; x <= 115; x++)
        {
            if ((x & 1) == 0)
                c.SetTile(x, AssemblyY + 1, TileID.Cog);
            if (x % 9 == 0)
            {
                for (int y = GantryY + 2; y < AssemblyY; y++)
                    c.SetWall(x, y, WallID.CogWall);
            }
        }

        // 3 Overhead Assembly Gantry Stations (hanging iron chains + safe LivingFire furnace glow high on back wall).
        int[] stations = [68, 87, 106];
        foreach (int sx in stations)
        {
            c.PlaceChainColumn(sx - 2, GantryY + 2, GantryY + 7, PaintID.GrayPaint);
            c.PlaceChainColumn(sx + 2, GantryY + 2, GantryY + 7, PaintID.GrayPaint);
            for (int fx = sx - 1; fx <= sx + 1; fx++)
                c.SetWall(fx, GantryY + 4, WallID.CopperPlating, PaintID.DeepRedPaint);
        }

        // Safe molten furnace niches along left & right edges of assembly floor (clear of arrival pad).
        c.SetTile(62, AssemblyY - 7, TileID.LivingFire);
        c.SetTile(63, AssemblyY - 7, TileID.LivingFire);
        c.SetTile(111, AssemblyY - 7, TileID.LivingFire);
        c.SetTile(112, AssemblyY - 7, TileID.LivingFire);

        int forgeType = ModContent.TileType<ImperialForge>();
        if (forgeType > 0)
        {
            c.PlaceObject(65, AssemblyY - 1, forgeType);
            c.PlaceObject(109, AssemblyY - 1, forgeType);
        }

        // Multi-tier steel combat catwalks spanning the Assembly Hall.
        c.PlacePlatformRow(60, AssemblyY - 7, 18, 25, PaintID.GrayPaint);
        c.PlacePlatformRow(96, AssemblyY - 7, 18, 25, PaintID.GrayPaint);
        c.PlacePlatformRow(66, AssemblyY - 14, 42, 25, PaintID.GrayPaint);
        c.PlaceTorch(74, AssemblyY - 5, 6);
        c.PlaceTorch(100, AssemblyY - 5, 6);

        // 4. Twin Industrial Lift Shafts (dx = 50..56 and dx = 117..123).
        c.FillTileRect(50, 20, 8, ConduitY - 20, TileID.IronBrick);
        c.FillTileRect(116, 20, 8, ConduitY - 20, TileID.IronBrick);
        c.BuildStairShaft(50, GantryY, ConduitY, 7, WallID.CogWall, PaintID.GrayPaint, 25, PaintID.GrayPaint, TileID.IronBrick);
        c.BuildStairShaft(117, GantryY, ConduitY, 7, WallID.CogWall, PaintID.GrayPaint, 25, PaintID.GrayPaint, TileID.IronBrick);

        int[] floors = [ConduitY, AssemblyY, UpperWingY, GantryY];
        foreach (int fy in floors)
        {
            c.CarveArchway(57, fy, 2, 6, WallID.TinPlating, PaintID.GrayPaint, TileID.Cog);
            c.CarveArchway(115, fy, 2, 6, WallID.TinPlating, PaintID.GrayPaint, TileID.Cog);
        }

        // High catwalks connecting lift shafts straight into the central Titan Gantry Bay!
        c.PlacePlatformRow(57, GantryY, 16, 25, PaintID.YellowPaint);
        c.PlacePlatformRow(102, GantryY, 15, 25, PaintID.YellowPaint);

        // 5. Seven Individualized Faction Chambers:
        // West Forge Wing (dx = 26..49):
        postFeet[5] = BastionChambers.BuildChamber(c, 5, 26, 49, AssemblyY, ConduitY, openWest: false, openEast: true);
        postFeet[7] = BastionChambers.BuildChamber(c, 7, 26, 49, UpperWingY, AssemblyY, openWest: true, openEast: true);
        postFeet[10] = BastionChambers.BuildChamber(c, 10, 26, 49, 24, UpperWingY, openWest: false, openEast: true);

        // East Forge Wing (dx = 124..147):
        postFeet[21] = BastionChambers.BuildChamber(c, 21, 124, 147, AssemblyY, ConduitY, openWest: true, openEast: false);
        postFeet[27] = BastionChambers.BuildChamber(c, 27, 124, 147, UpperWingY, AssemblyY, openWest: true, openEast: true);
        postFeet[32] = BastionChambers.BuildChamber(c, 32, 124, 147, 24, UpperWingY, openWest: true, openEast: false);

        // Upper Central Titan Gantry Bay (Faction 28, massive 28 wide x 15 tall berth at dx = 73..101, floor = 24):
        postFeet[28] = BastionChambers.BuildChamber(c, 28, 73, 101, 9, GantryY, openWest: true, openEast: true);

        // 6. Twin Towering Smokestacks & Sawtooth Factory Roofline!
        BuildSmokestack(c, 52, 2, 18);
        BuildSmokestack(c, 118, 2, 18);
        BuildSawtoothRoof(c, 26, 24, 24);
        BuildSawtoothRoof(c, 124, 24, 24);
        // Heavy crane gantry truss above Titan Bay.
        c.FillTileRect(72, 7, 30, 2, TileID.GoldBrick, PaintID.YellowPaint);

        // 7. Foundation / Sky-Vault Keel.
        if (skyVariant)
            c.BuildCoveredEarthKeel(W, ConduitY + 2, 11, TileID.Dirt, TileID.Stone, TileID.IronBrick, PaintID.GrayPaint);
        else if (worldGen)
        {
            c.AnchorToSurfaceTerrain(W, ConduitY + 2, 18, TileID.IronBrick, PaintID.None, TileID.Stone);
            c.CarveExteriorApproach(0, AssemblyY, -1, 12, TileID.TinPlating, PaintID.None);
            c.CarveExteriorApproach(W - 1, AssemblyY, 1, 12, TileID.TinPlating, PaintID.None);
        }

        // 8. Guaranteed safe arrival pad for Site 2 (Central Assembly Floor).
        siteFeet = c.EnsureArrivalPad(87, AssemblyY, TileID.IronBrick, PaintID.None, WallID.TinPlating, PaintID.GrayPaint, halfWidth: 5, clearance: 7);
    }

    // =========================================================================
    // SITE 3: ORGANIC UNDERGROUND HIVE (168 x 64)
    // Factions: 2 Space Wolves, 12 World Eaters, 13 Death Guard,
    //           20 Deathwatch, 23 Carcharodons, 29 Chaos, 30 Hive
    // =========================================================================
    private static void BuildOrganicHive(BastionCanvas c, bool skyVariant, bool worldGen, out Vector2 siteFeet, Vector2[] postFeet)
    {
        const int W = 168;
        const int H = 64;
        const int ArenaY = 46;
        const int LowerY = 58;
        const int UpperY = 34;
        const int ApexY = 22;

        // 1. Sculpted Organic Outer Bio-Carapace Shell (ellipsoidal living chitin & mudstone hull).
        float cx = W * 0.5f;
        float cy = H * 0.52f;
        float rx = W * 0.5f;
        float ry = H * 0.5f;
        for (int dy = 0; dy < H; dy++)
        {
            for (int dx = 0; dx < W; dx++)
            {
                float nx = (dx - cx) / rx;
                float ny = (dy - cy) / ry;
                float organic = 0.04f * MathF.Sin(dx * 0.22f) + 0.03f * MathF.Cos(dy * 0.25f);
                if (nx * nx + ny * ny + organic <= 1.02f)
                {
                    ushort shell = ((dx + dy) % 7 == 0) ? TileID.BoneBlock : TileID.FleshBlock;
                    byte paint = shell == TileID.BoneBlock ? PaintID.BrownPaint : PaintID.DeepPurplePaint;
                    c.SetTile(dx, dy, shell, paint);
                    c.SetWall(dx, dy, WallID.Flesh, PaintID.DeepPurplePaint);
                }
            }
        }

        // 2. Covered-Earth Mountain Vault Shell if placed in Sky-Vault mode!
        if (skyVariant)
            c.BuildCoveredEarthVaultShell(W, H, TileID.Dirt, TileID.Stone, WallID.Stone, ArenaY, ArenaY);

        // 3. Lower Bio-Artery Tunnel connecting West & East lower brood pockets.
        c.CarveRoom(48, ArenaY + 2, W - 96, LowerY - ArenaY - 2, WallID.Flesh, PaintID.DeepRedPaint);
        for (int x = 52; x <= W - 52; x += 9)
        {
            c.SetWall(x, ArenaY + 2, WallID.Bone);
            c.PlaceTorch(x, ArenaY + 4, 3);
        }

        // 4. Central Gestation Cavern & Brood Battle Arena (dx = 56..112, width 56, curved rib-vaulted!).
        c.CarveRoom(56, 25, 56, ArenaY - 25, WallID.Flesh, PaintID.DeepPurplePaint);
        c.FillTileRect(54, ArenaY, 60, 2, TileID.BoneBlock, PaintID.BrownPaint);

        // Organic domed bone-rib ceiling arches & bioluminescent nodules high above arena.
        for (int x = 58; x <= 110; x += 6)
        {
            for (int y = 25; y < ArenaY; y++)
                c.SetWall(x, y, WallID.Bone, PaintID.PurplePaint);
            if (x is >= 64 and <= 104)
                c.SetTile(x, 25, TileID.LivingCursedFire);
        }
        // Sculpted curved dome corners at ceiling (well above player jump arc).
        for (int i = 0; i < 6; i++)
        {
            c.FillTileRect(56, 25 + i, 6 - i, 1, TileID.FleshBlock, PaintID.DeepPurplePaint);
            c.FillTileRect(112 - (6 - i), 25 + i, 6 - i, 1, TileID.FleshBlock, PaintID.DeepPurplePaint);
        }

        // Organic tendril combat ledges inside the Gestation Arena.
        c.PlacePlatformRow(58, ArenaY - 7, 17, 10, PaintID.DeepPurplePaint);
        c.PlacePlatformRow(93, ArenaY - 7, 17, 10, PaintID.DeepPurplePaint);
        c.PlacePlatformRow(66, ArenaY - 14, 36, 10, PaintID.DeepRedPaint);
        c.PlaceTorch(70, ArenaY - 5, 3);
        c.PlaceTorch(98, ArenaY - 5, 3);

        // 5. Twin Organic Bio-Shafts (dx = 48..54 and dx = 113..119) linking all 4 levels.
        c.BuildStairShaft(48, ApexY, LowerY, 7, WallID.Flesh, PaintID.DeepRedPaint, 10, PaintID.BrownPaint, TileID.BoneBlock, PaintID.BrownPaint);
        c.BuildStairShaft(113, ApexY, LowerY, 7, WallID.Flesh, PaintID.DeepRedPaint, 10, PaintID.BrownPaint, TileID.BoneBlock, PaintID.BrownPaint);

        // Side Burrow Entrances on West (dx = 0..23) & East (dx = 144..167) at ArenaY.
        c.CarveRoom(0, ArenaY - 6, 24, 6, WallID.Flesh, PaintID.DeepPurplePaint);
        c.FillTileRect(0, ArenaY, 24, 2, TileID.BoneBlock, PaintID.BrownPaint);
        c.CarveRoom(144, ArenaY - 6, 24, 6, WallID.Flesh, PaintID.DeepPurplePaint);
        c.FillTileRect(144, ArenaY, 24, 2, TileID.BoneBlock, PaintID.BrownPaint);
        // Allow players through but keep cave liquids out of the lower galleries.
        // The outer carapace tapers, so set the membrane inside its solid shoulder.
        c.FillTileRect(12, ArenaY - 6, 1, 6, TileID.Bubble, PaintID.DeepPurplePaint);
        c.FillTileRect(W - 13, ArenaY - 6, 1, 6, TileID.Bubble, PaintID.DeepPurplePaint);

        // Upper tendril bridges into the central Deathwatch Watch-Station.
        c.CarveRoom(55, ApexY - 6, 17, 6, WallID.Flesh, PaintID.DeepPurplePaint);
        c.CarveRoom(97, ApexY - 6, 16, 6, WallID.Flesh, PaintID.DeepPurplePaint);
        c.PlacePlatformRow(55, ApexY, 17, 19, PaintID.BlackPaint);
        c.PlacePlatformRow(97, ApexY, 16, 19, PaintID.BlackPaint);

        // 6. Seven Individualized Faction Chambers:
        // West Warren (dx = 24..47):
        postFeet[12] = BastionChambers.BuildChamber(c, 12, 24, 47, ArenaY, LowerY, openWest: false, openEast: true);
        postFeet[13] = BastionChambers.BuildChamber(c, 13, 24, 47, UpperY, ArenaY, openWest: true, openEast: true);
        postFeet[2] = BastionChambers.BuildChamber(c, 2, 24, 47, 22, UpperY, openWest: false, openEast: true);

        // East Warren (dx = 120..143):
        postFeet[29] = BastionChambers.BuildChamber(c, 29, 120, 143, ArenaY, LowerY, openWest: true, openEast: false);
        postFeet[30] = BastionChambers.BuildChamber(c, 30, 120, 143, UpperY, ArenaY, openWest: true, openEast: true);
        postFeet[23] = BastionChambers.BuildChamber(c, 23, 120, 143, 22, UpperY, openWest: true, openEast: false);

        // Upper Central Quarantine Watch-Station (Deathwatch, dx = 72..96, floor = ApexY = 22):
        postFeet[20] = BastionChambers.BuildChamber(c, 20, 72, 96, 10, ApexY, openWest: true, openEast: true);

        // Open arches connecting shafts to central Arena & Lower Artery.
        c.CarveArchway(55, ArenaY, 2, 6, WallID.Flesh, PaintID.DeepPurplePaint, TileID.BoneBlock);
        c.CarveArchway(111, ArenaY, 2, 6, WallID.Flesh, PaintID.DeepPurplePaint, TileID.BoneBlock);
        c.CarveArchway(55, LowerY, 2, 6, WallID.Flesh, PaintID.DeepRedPaint, TileID.BoneBlock);
        c.CarveArchway(111, LowerY, 2, 6, WallID.Flesh, PaintID.DeepRedPaint, TileID.BoneBlock);

        // 7. Guaranteed safe arrival pad for Site 3 (Central Gestation Arena).
        siteFeet = c.EnsureArrivalPad(84, ArenaY, TileID.BoneBlock, PaintID.BrownPaint, WallID.Flesh, PaintID.DeepPurplePaint, halfWidth: 5, clearance: 7);
    }

    // =========================================================================
    // SITE 4: SPATIAL UNDERGROUND TOMB (170 x 66)
    // Factions: 8 Raven Guard, 11 Night Lords, 14 Thousand Sons,
    //           17 Alpha Legion, 22 Blood Ravens, 31 Tomb, 33 Azure
    // =========================================================================
    private static void BuildSpatialTomb(BastionCanvas c, bool skyVariant, bool worldGen, out Vector2 siteFeet, Vector2[] postFeet)
    {
        const int W = 170;
        const int H = 66;
        const int NexusY = 48;
        const int CryptAxisY = 60;
        const int UpperAxisY = 36;
        const int ApexY = 24;

        // 1. Stepped Geometric Monolith Outer Vault (obsidian & dark granite pyramid silhouette).
        for (int dy = 0; dy < H; dy++)
        {
            int inset = dy < 16 ? (16 - dy) * 2 : dy > H - 8 ? (dy - (H - 8)) * 2 : 0;
            int x0 = Math.Clamp(inset, 0, W / 2 - 10);
            int x1 = Math.Clamp(W - 1 - inset, W / 2 + 10, W - 1);
            for (int dx = x0; dx <= x1; dx++)
            {
                bool energyBand = dy % 12 == 0 || dx == x0 + 2 || dx == x1 - 2;
                ushort tile = energyBand ? TileID.MartianConduitPlating : ((dx + dy) % 6 == 0 ? TileID.ObsidianBrick : TileID.GraniteBlock);
                byte paint = energyBand ? PaintID.DeepGreenPaint : PaintID.BlackPaint;
                c.SetTile(dx, dy, tile, paint);
                c.SetWall(dx, dy, WallID.GraniteBlock, PaintID.BlackPaint);
            }
        }

        // 2. Covered-Earth Mountain Vault Shell if placed in Sky-Vault mode!
        if (skyVariant)
            c.BuildCoveredEarthVaultShell(W, H, TileID.Dirt, TileID.Stone, WallID.Stone, NexusY, NexusY);

        // 3. Lower Crypt Axis connecting West & East lower vaults.
        c.CarveRoom(48, NexusY + 2, W - 96, CryptAxisY - NexusY - 2, WallID.GraniteBlock, PaintID.BlackPaint);
        for (int x = 52; x <= W - 52; x += 8)
        {
            c.SetWall(x, NexusY + 2, WallID.EmeraldGemspark);
            c.PlaceTorch(x, NexusY + 4, 5);
        }

        // 4. Central Spatial Nexus & Monolith Arena (dx = 56..114, width 58, height 22!).
        c.CarveRoom(56, 25, 58, NexusY - 25, WallID.GraniteBlock, PaintID.BlackPaint);
        c.FillTileRect(54, NexusY, 62, 2, TileID.ObsidianBrick, PaintID.BlackPaint);
        for (int x = 58; x <= 112; x += 4)
            c.SetTile(x, NexusY + 1, TileID.EmeraldGemspark);

        // Towering background Emerald & Obsidian Obelisk in center of the Nexus (walls only — zero collision!).
        for (int y = 26; y < NexusY; y++)
        {
            int halfW = Math.Clamp((y - 24) / 3, 1, 6);
            for (int dx = -halfW; dx <= halfW; dx++)
            {
                bool edge = Math.Abs(dx) == halfW || dx == 0;
                c.SetWall(85 + dx, y, edge ? WallID.EmeraldGemspark : WallID.ObsidianBrick);
            }
        }
        // Horizontal geometric energy lines framing the spatial void.
        for (int x = 56; x <= 113; x++)
        {
            c.SetWall(x, 26, WallID.EmeraldGemspark);
            c.SetWall(x, 37, WallID.MartianConduit, PaintID.DeepGreenPaint);
        }

        // Symmetric floating phase-platforms for multi-tier spatial combat.
        c.PlacePlatformRow(60, NexusY - 7, 16, 36, PaintID.GreenPaint);
        c.PlacePlatformRow(94, NexusY - 7, 16, 36, PaintID.GreenPaint);
        c.PlacePlatformRow(70, NexusY - 14, 30, 36, PaintID.CyanPaint);
        c.PlaceTorch(70, NexusY - 5, 5);
        c.PlaceTorch(100, NexusY - 5, 5);

        // 5. Twin Luminous Vertical Phase Shafts (dx = 48..54 and dx = 115..121).
        c.BuildStairShaft(48, ApexY, CryptAxisY, 7, WallID.MartianConduit, PaintID.DeepGreenPaint, 36, PaintID.GreenPaint, TileID.ObsidianBrick, PaintID.BlackPaint);
        c.BuildStairShaft(115, ApexY, CryptAxisY, 7, WallID.MartianConduit, PaintID.DeepGreenPaint, 36, PaintID.GreenPaint, TileID.ObsidianBrick, PaintID.BlackPaint);
        for (int y = ApexY - 6; y < CryptAxisY; y++)
        {
            c.SetWall(51, y, WallID.EmeraldGemspark);
            c.SetWall(118, y, WallID.EmeraldGemspark);
        }

        // Side Tomb Portals on West (dx = 0..23) & East (dx = 146..169) at NexusY.
        c.CarveRoom(0, NexusY - 6, 24, 6, WallID.GraniteBlock, PaintID.BlackPaint);
        c.FillTileRect(0, NexusY, 24, 2, TileID.ObsidianBrick, PaintID.BlackPaint);
        c.CarveRoom(146, NexusY - 6, 24, 6, WallID.GraniteBlock, PaintID.BlackPaint);
        c.FillTileRect(146, NexusY, 24, 2, TileID.ObsidianBrick, PaintID.BlackPaint);
        // Allow players through but keep cave liquids out of the lower galleries.
        // The outer carapace tapers, so set the membrane inside its solid shoulder.
        c.FillTileRect(12, NexusY - 6, 1, 6, TileID.Bubble, PaintID.DeepGreenPaint);
        c.FillTileRect(W - 13, NexusY - 6, 1, 6, TileID.Bubble, PaintID.DeepGreenPaint);

        // Upper phase-corridors linking shafts symmetrically into the Apex Cipher Chamber!
        c.CarveRoom(55, ApexY - 6, 18, 6, WallID.GraniteBlock, PaintID.BlackPaint);
        c.CarveRoom(98, ApexY - 6, 17, 6, WallID.GraniteBlock, PaintID.BlackPaint);
        c.PlacePlatformRow(55, ApexY, 18, 36, PaintID.CyanPaint);
        c.PlacePlatformRow(98, ApexY, 17, 36, PaintID.CyanPaint);

        // 6. Seven Individualized Faction Chambers:
        // West Geometric Wing (dx = 24..47):
        postFeet[11] = BastionChambers.BuildChamber(c, 11, 24, 47, NexusY, CryptAxisY, openWest: false, openEast: true);
        postFeet[14] = BastionChambers.BuildChamber(c, 14, 24, 47, UpperAxisY, NexusY, openWest: true, openEast: true);
        postFeet[8] = BastionChambers.BuildChamber(c, 8, 24, 47, 24, UpperAxisY, openWest: false, openEast: true);

        // East Geometric Wing (dx = 122..145):
        postFeet[33] = BastionChambers.BuildChamber(c, 33, 122, 145, NexusY, CryptAxisY, openWest: true, openEast: false);
        postFeet[31] = BastionChambers.BuildChamber(c, 31, 122, 145, UpperAxisY, NexusY, openWest: true, openEast: true);
        postFeet[22] = BastionChambers.BuildChamber(c, 22, 122, 145, 24, UpperAxisY, openWest: true, openEast: false);

        // Upper Central Hydra Cipher Chamber (Alpha Legion, dx = 73..97, floor = ApexY = 24):
        postFeet[17] = BastionChambers.BuildChamber(c, 17, 73, 97, 12, ApexY, openWest: true, openEast: true);

        // Open arches connecting phase shafts to Nexus & Crypt Axis.
        c.CarveArchway(55, NexusY, 2, 6, WallID.GraniteBlock, PaintID.BlackPaint, TileID.EmeraldGemspark);
        c.CarveArchway(113, NexusY, 2, 6, WallID.GraniteBlock, PaintID.BlackPaint, TileID.EmeraldGemspark);
        c.CarveArchway(55, CryptAxisY, 2, 6, WallID.GraniteBlock, PaintID.BlackPaint, TileID.EmeraldGemspark);
        c.CarveArchway(113, CryptAxisY, 2, 6, WallID.GraniteBlock, PaintID.BlackPaint, TileID.EmeraldGemspark);

        // 7. Guaranteed safe arrival pad for Site 4 (Central Spatial Nexus).
        siteFeet = c.EnsureArrivalPad(85, NexusY, TileID.ObsidianBrick, PaintID.BlackPaint, WallID.GraniteBlock, PaintID.BlackPaint, halfWidth: 5, clearance: 7);
    }

    // =========================================================================
    // Architectural Detail Helpers
    // =========================================================================

    private static void BuildGatehouse(BastionCanvas c, int leftDx, int streetY, bool facingRight)
    {
        c.FillTileRect(leftDx, streetY - 16, 16, 16, TileID.StoneSlab);
        c.CarveArchway(leftDx, streetY, 16, 7, WallID.StoneSlab, PaintID.GrayPaint, TileID.GoldBrick);
        c.CarveRoom(leftDx + 2, streetY - 14, 12, 5, WallID.GrayBrick);
        c.SetWall(leftDx + 6, streetY - 13, WallID.YellowStainedGlass);
        c.SetWall(leftDx + 9, streetY - 13, WallID.YellowStainedGlass);
        BuildCrenellations(c, leftDx, streetY - 16, 16, TileID.StoneSlab);
        c.PlaceTorch(facingRight ? leftDx + 13 : leftDx + 2, streetY - 5, 0);
    }

    private static void BuildCathedralPortico(BastionCanvas c, int leftDx, int naveY, bool facingRight)
    {
        c.FillTileRect(leftDx, naveY - 14, 16, 14, TileID.MarbleBlock);
        c.CarveArchway(leftDx, naveY, 16, 7, WallID.MarbleBlock, PaintID.None, TileID.GoldBrick);
        for (int i = 0; i < 6; i++)
            c.FillTileRect(leftDx + i, naveY - 15 - i, 16 - i * 2, 1, i >= 4 ? TileID.GoldBrick : TileID.MarbleBlock);
        c.PlaceTorch(facingRight ? leftDx + 13 : leftDx + 2, naveY - 5, 0);
    }

    private static void BuildIndustrialPortal(BastionCanvas c, int leftDx, int floorY, bool facingRight)
    {
        c.FillTileRect(leftDx, floorY - 12, 14, 12, TileID.TinPlating, PaintID.GrayPaint);
        c.CarveArchway(leftDx, floorY, 14, 7, WallID.TinPlating, PaintID.GrayPaint, TileID.Cog);
        for (int x = leftDx; x < leftDx + 14; x++)
            c.SetTile(x, floorY - 8, TileID.IronBrick, (x & 1) == 0 ? PaintID.YellowPaint : PaintID.BlackPaint);
        c.PlaceTorch(facingRight ? leftDx + 11 : leftDx + 2, floorY - 5, 6);
    }

    private static void BuildGothicRoof(BastionCanvas c, int leftDx, int baseY, int width, ushort tile, ushort trim)
    {
        int peak = Math.Min(8, width / 2);
        for (int step = 0; step < peak; step++)
        {
            int sx = leftDx + step;
            int sw = width - step * 2;
            if (sw <= 0) break;
            c.FillTileRect(sx, baseY - 1 - step, sw, 1, step == peak - 1 ? trim : tile);
        }
    }

    private static void BuildCrenellations(BastionCanvas c, int leftDx, int topY, int width, ushort tile)
    {
        for (int x = leftDx; x < leftDx + width; x += 2)
            c.SetTile(x, topY - 1, tile);
    }

    private static void BuildSmokestack(BastionCanvas c, int leftDx, int topY, int bottomY)
    {
        c.FillTileRect(leftDx, topY, 5, bottomY - topY + 1, TileID.IronBrick, PaintID.GrayPaint);
        c.FillWallRect(leftDx + 1, topY, 3, bottomY - topY, WallID.ObsidianBrick);
        c.ClearTileRect(leftDx + 1, topY, 3, 2);
        c.FillTileRect(leftDx - 1, topY + 2, 7, 1, TileID.GoldBrick, PaintID.YellowPaint);
        c.FillTileRect(leftDx - 1, topY + 8, 7, 1, TileID.GoldBrick, PaintID.YellowPaint);
    }

    private static void BuildSawtoothRoof(BastionCanvas c, int leftDx, int baseY, int width)
    {
        for (int x = 0; x < width; x++)
        {
            int toothH = 4 - (x % 6) / 2;
            for (int h = 1; h <= toothH; h++)
                c.SetTile(leftDx + x, baseY - h, h == toothH ? TileID.TinPlating : TileID.IronBrick, PaintID.GrayPaint);
        }
    }
}
