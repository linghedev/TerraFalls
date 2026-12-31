using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace Warhammer40kMod.Common.Ascension;

internal readonly record struct BastionPlacementResult(
    int SiteId,
    bool SkyVariant,
    Rectangle Bounds,
    Vector2 SiteFeet,
    Vector2[] PostFeet,
    List<Rectangle> DirtySyncRects);

/// <summary>
/// Safe placement finder and validator for both initial WorldGen (Small..Large worlds)
/// and old-world opt-in retrofit. Never overwrites player structures, liquids, containers,
/// mechanisms, world spawn, or other mods' content.
/// </summary>
internal static class BastionPlacement
{
    private const int SafetyMargin = 6;
    private const int OceanMargin = 300;
    private const int SkyCeilingY = 54;
    private const int HellFloorMargin = 225;
    private const int SpawnHalfX = 140;
    private const int SpawnHalfY = 90;
    private const int SpawnSkyHalfX = 110;

    // =========================================================================
    // WORLDGEN PLACEMENT (Deterministic with WorldGen.genRand, bounded attempts)
    // =========================================================================

    public static bool TryPlaceForWorldGen(int siteId, UnifiedRandom rng, out BastionPlacementResult result)
    {
        result = default;
        BastionBlueprints.SiteSpec coreSpec = BastionBlueprints.GetSpec(siteId, skyVariant: false);

        if (coreSpec.UndergroundPreferred)
        {
            // Underground sites (3 Hive, 4 Tomb): strongly prefer genuinely below in the Cavern layer.
            if (TryFindWorldGenUnderground(siteId, coreSpec, rng, preferredSide: true, out int ux, out int uy)
                || TryFindWorldGenUnderground(siteId, coreSpec, rng, preferredSide: false, out ux, out uy))
            {
                result = ExecuteBuild(siteId, ux, uy, coreSpec, skyVariant: false, worldGen: true);
                GenVars.structures?.AddProtectedStructure(result.Bounds, 8);
                return true;
            }
        }
        else
        {
            // Surface sites (0 City, 1 Cathedral, 2 Factory): prefer natural grounded surface terrain.
            if (TryFindWorldGenSurface(siteId, coreSpec, rng, maxSlope: 26, preferredBandOnly: true, out int sx, out int sy)
                || TryFindWorldGenSurface(siteId, coreSpec, rng, maxSlope: 36, preferredBandOnly: false, out sx, out sy))
            {
                result = ExecuteBuild(siteId, sx, sy, coreSpec, skyVariant: false, worldGen: true);
                GenVars.structures?.AddProtectedStructure(result.Bounds, 8);
                return true;
            }
        }

        // Guaranteed WorldGen fallback: empty-space sky-vault covered-earth variant.
        BastionBlueprints.SiteSpec skySpec = BastionBlueprints.GetSpec(siteId, skyVariant: true);
        if (TryFindSafeEmptySky(siteId, skySpec, out int vx, out int vy))
        {
            result = ExecuteBuild(siteId, vx, vy, skySpec, skyVariant: true, worldGen: true);
            GenVars.structures?.AddProtectedStructure(result.Bounds, 8);
            return true;
        }

        return false;
    }

    // =========================================================================
    // OLD-WORLD OPT-IN RETROFIT (Zero-damage validated placement)
    // =========================================================================

    public static bool TryRetrofitOldWorld(int siteId, out BastionPlacementResult result, out string failReasonKey)
    {
        result = default;
        failReasonKey = "Ascension.Bastions.NoSafeSpace";

        BastionBlueprints.SiteSpec coreSpec = BastionBlueprints.GetSpec(siteId, skyVariant: false);

        // For underground sites (3 Hive, 4 Tomb), attempt a 100% pristine untouched underground rock pocket first.
        if (coreSpec.UndergroundPreferred && TryFindPristineUndergroundRetrofit(siteId, coreSpec, out int ux, out int uy))
        {
            result = ExecuteBuild(siteId, ux, uy, coreSpec, skyVariant: false, worldGen: false);
            return true;
        }

        // Safe empty-space sky-vault covered-earth variant (never touches any player structure, liquid,
        // container, mechanism, or modded tile).
        BastionBlueprints.SiteSpec skySpec = BastionBlueprints.GetSpec(siteId, skyVariant: true);
        if (TryFindSafeEmptySky(siteId, skySpec, out int sx, out int sy))
        {
            result = ExecuteBuild(siteId, sx, sy, skySpec, skyVariant: true, worldGen: false);
            return true;
        }

        return false;
    }

    // =========================================================================
    // BUILD EXECUTION & POST-BUILD ARRIVAL VERIFICATION
    // =========================================================================

    private static BastionPlacementResult ExecuteBuild(int siteId, int boxX, int boxY, BastionBlueprints.SiteSpec spec, bool skyVariant, bool worldGen)
    {
        // Underground sky-vault variants wrap the core in a 6-tile covered-earth crust on all sides,
        // so offset the inner blueprint origin by (+6, +6) to remain strictly inside [boxX..boxX+W, boxY..boxY+H].
        int innerOffsetX = skyVariant && spec.UndergroundPreferred ? 6 : 0;
        int innerOffsetY = skyVariant && spec.UndergroundPreferred ? 6 : 0;

        BastionCanvas canvas = new(
            boxX + innerOffsetX,
            boxY + innerOffsetY,
            trackChanges: !worldGen,
            allowClearLiquid: worldGen);

        Vector2[] postFeet = new Vector2[BastionMap.PostCount];
        BastionBlueprints.BuildSite(canvas, siteId, skyVariant, worldGen, out Vector2 siteFeet, postFeet);

        // Sanitize and verify every arrival point has solid floor & zero initial solid collision.
        SanitizeArrival(canvas, siteFeet);
        int[] factions = BastionMap.SiteFactions[siteId];
        Vector2[] priorityPoints = new Vector2[factions.Length + 1];
        priorityPoints[0] = siteFeet;
        for (int i = 0; i < factions.Length; i++)
        {
            Vector2 pf = postFeet[factions[i]];
            SanitizeArrival(canvas, pf);
            priorityPoints[i + 1] = pf;
        }

        canvas.FrameChangedArea();

        Rectangle bounds = canvas.HasChanges
            ? canvas.ChangedBounds
            : new Rectangle(boxX, boxY, spec.Width, spec.Height);

        List<Rectangle> dirtyRects = worldGen
            ? []
            : canvas.ExtractDirtyRects(priorityPoints);

        return new BastionPlacementResult(siteId, skyVariant, bounds, siteFeet, postFeet, dirtyRects);
    }

    /// <summary>
    /// Final hard check ensuring no arrival point has initial solid collision or missing floor.
    /// </summary>
    private static void SanitizeArrival(BastionCanvas c, Vector2 feet)
    {
        if (!BastionMap.ValidFeet(feet))
            return;

        int tx = (int)(feet.X / 16f);
        int floorY = (int)(feet.Y / 16f);
        int dx = tx - c.OriginX;
        int floorDy = floorY - c.OriginY;

        for (int ox = -3; ox <= 3; ox++)
        {
            int x = tx + ox;
            if (!WorldGen.InWorld(x, floorY, 8))
                continue;
            if (!Main.tile[x, floorY].HasUnactuatedTile || !Main.tileSolid[Main.tile[x, floorY].TileType])
                c.SetTile(dx + ox, floorDy, TileID.StoneSlab);

            for (int oy = 1; oy <= 6; oy++)
            {
                int y = floorY - oy;
                if (!WorldGen.InWorld(x, y, 8)) continue;
                Tile t = Main.tile[x, y];
                if (t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]))
                    c.ClearTile(dx + ox, floorDy - oy);
            }
        }
    }

    // =========================================================================
    // WORLDGEN CANDIDATE SEARCHES
    // =========================================================================

    private static bool TryFindWorldGenSurface(int siteId, BastionBlueprints.SiteSpec spec, UnifiedRandom rng, int maxSlope, bool preferredBandOnly, out int bestX, out int bestY)
    {
        bestX = bestY = 0;
        int minX = OceanMargin;
        int maxX = Main.maxTilesX - OceanMargin - spec.Width;
        if (minX >= maxX)
            return false;

        int bandMin = minX;
        int bandMax = maxX;
        if (preferredBandOnly)
        {
            int spawn = Main.spawnTileX;
            switch (siteId)
            {
                case 0: // Gothic City near heartland (just outside spawn protection)
                    bandMin = Math.Clamp(spawn - 520, minX, maxX);
                    bandMax = Math.Clamp(spawn + 520 - spec.Width, minX, maxX);
                    break;
                case 1: // Cathedral on Western half
                    bandMin = Math.Clamp(minX + 60, minX, maxX);
                    bandMax = Math.Clamp(spawn - SpawnHalfX - spec.Width - 60, minX, maxX);
                    break;
                case 2: // Factory on Eastern half
                    bandMin = Math.Clamp(spawn + SpawnHalfX + 60, minX, maxX);
                    bandMax = Math.Clamp(maxX - 60, minX, maxX);
                    break;
            }
            if (bandMin >= bandMax)
            {
                bandMin = minX;
                bandMax = maxX;
            }
        }

        int attempts = preferredBandOnly ? 70 : 110;
        int span = Math.Max(1, bandMax - bandMin);
        for (int i = 0; i < attempts; i++)
        {
            int x = bandMin + (int)((long)i * span / attempts) + rng.Next(-18, 19);
            x = Math.Clamp(x, bandMin, bandMax);

            if (!TrySampleNaturalSurfaceY(x, spec.Width, maxSlope, out int surfaceY))
                continue;

            int y = surfaceY - spec.GroundFloorDy;
            if (y < SkyCeilingY + 8 || y + spec.Height > Main.rockLayer + 40)
                continue;

            Rectangle candidate = new(x, y, spec.Width, spec.Height);
            if (!IsWorldGenAreaValid(candidate, isUnderground: false))
                continue;

            bestX = x;
            bestY = y;
            return true;
        }

        return false;
    }

    private static bool TryFindWorldGenUnderground(int siteId, BastionBlueprints.SiteSpec spec, UnifiedRandom rng, bool preferredSide, out int bestX, out int bestY)
    {
        bestX = bestY = 0;
        int minX = OceanMargin;
        int maxX = Main.maxTilesX - OceanMargin - spec.Width;
        int minY = Math.Max((int)Main.rockLayer + 28, (int)Main.worldSurface + 95);
        int maxY = Main.maxTilesY - HellFloorMargin - spec.Height;
        if (minX >= maxX || minY >= maxY)
            return false;

        // Site 3 (Hive) prefers West underground; Site 4 (Tomb) prefers East underground.
        int prefMinX = siteId == 3 ? minX : Math.Clamp(Main.spawnTileX + 80, minX, maxX);
        int prefMaxX = siteId == 3 ? Math.Clamp(Main.spawnTileX - 80 - spec.Width, minX, maxX) : maxX;
        if (!preferredSide || prefMinX >= prefMaxX)
        {
            prefMinX = minX;
            prefMaxX = maxX;
        }

        int attempts = preferredSide ? 140 : 240;
        for (int i = 0; i < attempts; i++)
        {
            int x = rng.Next(prefMinX, Math.Max(prefMinX + 1, prefMaxX));
            int y = rng.Next(minY, Math.Max(minY + 1, maxY));

            Rectangle candidate = new(x, y, spec.Width, spec.Height);
            if (!IsWorldGenAreaValid(candidate, isUnderground: true))
                continue;

            bestX = x;
            bestY = y;
            return true;
        }

        return false;
    }

    private static bool TrySampleNaturalSurfaceY(int leftX, int width, int maxSlope, out int medianY)
    {
        medianY = 0;
        Span<int> samples = stackalloc int[5];
        int minY = int.MaxValue;
        int maxY = int.MinValue;

        for (int s = 0; s < 5; s++)
        {
            int x = leftX + 12 + (width - 24) * s / 4;
            int found = FindNaturalGroundY(x);
            if (found < 0)
                return false;
            samples[s] = found;
            if (found < minY) minY = found;
            if (found > maxY) maxY = found;
        }

        if (maxY - minY > maxSlope)
            return false;

        // Sort 5 elements inline for median.
        for (int i = 1; i < 5; i++)
        {
            int key = samples[i];
            int j = i - 1;
            while (j >= 0 && samples[j] > key)
            {
                samples[j + 1] = samples[j];
                j--;
            }
            samples[j + 1] = key;
        }

        medianY = samples[2];
        return true;
    }

    private static int FindNaturalGroundY(int x)
    {
        if (!WorldGen.InWorld(x, 60, 20))
            return -1;

        int maxScan = Math.Min((int)Main.rockLayer, Main.maxTilesY - 260);
        for (int y = 60; y < maxScan; y++)
        {
            Tile t = Main.tile[x, y];
            if (!t.HasTile)
                continue;

            ushort type = t.TileType;
            // Skip clouds, floating islands, living trees, and foliage so we anchor on actual ground.
            if (type is TileID.Cloud or TileID.RainCloud or TileID.SnowCloud or TileID.Sunplate
                or TileID.Trees or TileID.PalmTree or TileID.LivingWood or TileID.LeafBlock
                or TileID.LivingMahogany or TileID.LivingMahoganyLeaves)
                continue;

            if (Main.tileSolid[type] && !Main.tileSolidTop[type])
                return y;
        }
        return -1;
    }

    private static bool IsWorldGenAreaValid(Rectangle box, bool isUnderground)
    {
        if (box.X < OceanMargin || box.Right > Main.maxTilesX - OceanMargin
            || box.Y < SkyCeilingY || box.Bottom > Main.maxTilesY - HellFloorMargin)
            return false;

        if (OverlapsSpawn(box, skyMode: false))
            return false;

        if (BastionMap.OverlapsAnyPlaced(box, 26))
            return false;

        if (GenVars.structures != null && !GenVars.structures.CanPlace(box, 8))
            return false;

        // Respect Dungeon horizontal vicinity on surface/underground.
        if (GenVars.dungeonX > 0 && Math.Abs((box.X + box.Width / 2) - GenVars.dungeonX) < 130
            && box.Bottom > GenVars.dungeonY - 60)
            return false;

        if (HasAnyChestInExpanded(box, 8))
            return false;

        int x0 = Math.Max(10, box.X - 6);
        int x1 = Math.Min(Main.maxTilesX - 11, box.Right + 6);
        int y0 = Math.Max(10, box.Y - 6);
        int y1 = Math.Min(Main.maxTilesY - 11, box.Bottom + 6);

        int liquidTiles = 0;
        
        int livingWoodTiles = 0;

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                Tile t = Main.tile[x, y];

                if (t.LiquidAmount > 0)
                {
                    if (t.LiquidType == LiquidID.Shimmer)
                        return false;
                    if (t.LiquidType == LiquidID.Lava)
                        return false;
                    if (!isUnderground && ++liquidTiles > 160)
                        return false;
                }

                if (t.WallType != WallID.None)
                {
                    if (t.WallType >= WallID.Count)
                        return false;
                    if (Main.wallDungeon[t.WallType] || t.WallType == WallID.LihzahrdBrickUnsafe
                        || t.WallType == WallID.LihzahrdBrick || t.WallType == WallID.HiveUnsafe)
                        return false;
                }

                if (!t.HasTile)
                    continue;

                ushort type = t.TileType;
                if (type >= TileID.Count)
                    return false;
                if (Main.tileDungeon[type] || Main.tileContainer[type]
                    || type is TileID.LihzahrdBrick or TileID.LihzahrdAltar or TileID.ShimmerBlock
                        or TileID.Cloud or TileID.RainCloud or TileID.Sunplate
                        or TileID.Larva or TileID.PlanteraBulb or TileID.DemonAltar or TileID.ShadowOrbs)
                    return false;

                if (!isUnderground && type is TileID.LivingWood or TileID.LivingMahogany)
                {
                    livingWoodTiles++;
                    if (livingWoodTiles > 24)
                        return false;
                }
            }
        }

        return true;
    }

    // =========================================================================
    // OLD-WORLD SAFE EMPTY-SPACE & PRISTINE UNDERGROUND VALIDATORS
    // =========================================================================

    private static bool TryFindPristineUndergroundRetrofit(int siteId, BastionBlueprints.SiteSpec spec, out int bestX, out int bestY)
    {
        bestX = bestY = 0;
        int minX = OceanMargin;
        int maxX = Main.maxTilesX - OceanMargin - spec.Width;
        int minY = Math.Max((int)Main.rockLayer + 34, (int)Main.worldSurface + 100);
        int maxY = Main.maxTilesY - HellFloorMargin - spec.Height;
        if (minX >= maxX || minY >= maxY)
            return false;

        // Deterministic stride scan with site-offset so Site 3 and Site 4 spread across opposite halves.
        int cols = 18;
        int rows = 6;
        int startCol = siteId == 3 ? 0 : cols / 2;

        for (int cStep = 0; cStep < cols; cStep++)
        {
            int col = (startCol + cStep) % cols;
            int x = minX + (int)((long)col * (maxX - minX) / Math.Max(1, cols - 1));
            for (int r = 0; r < rows; r++)
            {
                int y = minY + (int)((long)r * (maxY - minY) / Math.Max(1, rows - 1));
                Rectangle candidate = new(x, y, spec.Width, spec.Height);
                if (IsPristineUndergroundSafe(candidate))
                {
                    bestX = x;
                    bestY = y;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryFindSafeEmptySky(int siteId, BastionBlueprints.SiteSpec spec, out int bestX, out int bestY)
    {
        bestX = bestY = 0;
        int minX = OceanMargin;
        int maxX = Main.maxTilesX - OceanMargin - spec.Width;
        if (minX >= maxX)
            return false;

        // Preferred horizontal anchor order per site so retrofitted sky-vaults spread cleanly across the map.
        float[] prefFractions = siteId switch
        {
            0 => [0.36f, 0.64f, 0.24f, 0.76f, 0.14f, 0.86f],
            1 => [0.22f, 0.34f, 0.78f, 0.14f, 0.66f, 0.86f],
            2 => [0.78f, 0.66f, 0.22f, 0.86f, 0.34f, 0.14f],
            3 => [0.28f, 0.16f, 0.72f, 0.84f, 0.40f, 0.60f],
            _ => [0.72f, 0.84f, 0.28f, 0.16f, 0.60f, 0.40f]
        };

        // Pass 1: Preferred distributed zones across multiple sky altitudes.
        for (int p = 0; p < prefFractions.Length; p++)
        {
            int anchorX = Math.Clamp((int)(Main.maxTilesX * prefFractions[p]) - spec.Width / 2, minX, maxX);
            if (TrySkyColumnCluster(anchorX, minX, maxX, spec, out bestX, out bestY))
                return true;
        }

        // Pass 2: Systematic full-world horizontal sweep (step = 44 tiles) for guaranteed empty-sky discovery.
        for (int x = minX; x <= maxX; x += 44)
        {
            if (TrySkyAtX(x, spec, out bestX, out bestY))
                return true;
        }

        return false;
    }

    private static bool TrySkyColumnCluster(int centerX, int minX, int maxX, BastionBlueprints.SiteSpec spec, out int bestX, out int bestY)
    {
        bestX = bestY = 0;
        ReadOnlySpan<int> offsets = [0, -48, 48, -96, 96, -150, 150];
        for (int i = 0; i < offsets.Length; i++)
        {
            int x = Math.Clamp(centerX + offsets[i], minX, maxX);
            if (TrySkyAtX(x, spec, out bestX, out bestY))
                return true;
        }
        return false;
    }

    private static bool TrySkyAtX(int x, BastionBlueprints.SiteSpec spec, out int bestX, out int bestY)
    {
        bestX = bestY = 0;
        int minTop = SkyCeilingY;
        int surfaceLimit = Math.Min((int)Main.worldSurface - 16, Main.maxTilesY - HellFloorMargin);
        int maxTop = surfaceLimit - spec.Height;
        if (maxTop < minTop)
            return false;

        // Test high-to-mid sky altitudes so floating islands or tall player towers are cleanly skipped.
        int step = Math.Max(12, (maxTop - minTop) / 5);
        for (int y = minTop + 4; y <= maxTop; y += step)
        {
            Rectangle candidate = new(x, y, spec.Width, spec.Height);
            if (IsEmptySkySafe(candidate))
            {
                bestX = x;
                bestY = y;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Strict empty-space validator for sky-vault placement:
    /// EVERY tile inside the candidate + safety margin must be 100% pure air (no tiles, no walls,
    /// no liquids, no wires, no actuators, no chests, no players, no NPCs) and clear of spawn & bastions.
    /// </summary>
    private static bool IsEmptySkySafe(Rectangle box)
    {
        if (box.X < OceanMargin || box.Right > Main.maxTilesX - OceanMargin
            || box.Y < SkyCeilingY || box.Bottom > Main.maxTilesY - HellFloorMargin)
            return false;

        if (OverlapsSpawn(box, skyMode: true))
            return false;

        if (BastionMap.OverlapsAnyPlaced(box, 24))
            return false;

        if (HasAnyPlayerOrNpcInExpanded(box, 12))
            return false;

        if (HasAnyChestInExpanded(box, SafetyMargin + 2))
            return false;

        int x0 = box.X - SafetyMargin;
        int x1 = box.Right + SafetyMargin;
        int y0 = box.Y - SafetyMargin;
        int y1 = box.Bottom + SafetyMargin;

        if (!WorldGen.InWorld(x0, y0, 10) || !WorldGen.InWorld(x1, y1, 10))
            return false;

        // Fast coarse pre-check on a 12-tile grid before full scan.
        for (int y = y0; y <= y1; y += 12)
        {
            for (int x = x0; x <= x1; x += 12)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile || t.WallType != WallID.None || t.LiquidAmount > 0
                    || t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.HasActuator)
                    return false;
            }
        }

        // Full exhaustive tile-by-tile verification: zero tolerance for ANY tile, wall, liquid, or wire.
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile || t.WallType != WallID.None || t.LiquidAmount > 0
                    || t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire
                    || t.HasActuator || t.IsActuated)
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Strict untouched-underground validator for old-world underground retrofits:
    /// Rejects ANY liquid, ANY wire/actuator/mechanism, ANY container/chest, ANY player-placed tile/wall,
    /// ANY painted tile/wall, ANY modded tile/wall, ANY special biome/dungeon/temple/progression object,
    /// or ANY player/NPC presence inside the expanded box.
    /// </summary>
    private static bool IsPristineUndergroundSafe(Rectangle box)
    {
        if (box.X < OceanMargin || box.Right > Main.maxTilesX - OceanMargin
            || box.Y < (int)Main.rockLayer + 24 || box.Bottom > Main.maxTilesY - HellFloorMargin)
            return false;

        if (OverlapsSpawn(box, skyMode: false))
            return false;

        if (BastionMap.OverlapsAnyPlaced(box, 24))
            return false;

        if (HasAnyPlayerOrNpcInExpanded(box, 12))
            return false;

        if (HasAnyChestInExpanded(box, SafetyMargin + 4))
            return false;

        int x0 = box.X - SafetyMargin;
        int x1 = box.Right + SafetyMargin;
        int y0 = box.Y - SafetyMargin;
        int y1 = box.Bottom + SafetyMargin;

        if (!WorldGen.InWorld(x0, y0, 10) || !WorldGen.InWorld(x1, y1, 10))
            return false;

        // Coarse pre-check first for speed.
        for (int y = y0; y <= y1; y += 10)
        {
            for (int x = x0; x <= x1; x += 10)
            {
                if (!IsTilePristineNaturalUnderground(Main.tile[x, y]))
                    return false;
            }
        }

        // Full tile-by-tile verification.
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (!IsTilePristineNaturalUnderground(Main.tile[x, y]))
                    return false;
            }
        }

        return true;
    }

    private static bool IsTilePristineNaturalUnderground(Tile t)
    {
        // Zero liquids, zero wires/actuators, zero player paint.
        if (t.LiquidAmount > 0 || t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire
            || t.HasActuator || t.IsActuated || t.TileColor != PaintID.None || t.WallColor != PaintID.None)
            return false;

        // Zero modded walls, zero player/house walls, zero dungeon/temple/hive walls.
        ushort wall = t.WallType;
        if (wall != WallID.None)
        {
            if (wall >= WallID.Count || Main.wallHouse[wall] || Main.wallDungeon[wall])
                return false;
            if (wall is WallID.LihzahrdBrickUnsafe or WallID.LihzahrdBrick or WallID.HiveUnsafe or WallID.Hive)
                return false;
        }

        if (!t.HasTile)
            return true;

        ushort type = t.TileType;
        // Reject modded tiles, containers, furniture, torches, rails, traps, progression objects, and all crafted blocks.
        if (type >= TileID.Count || Main.tileContainer[type] || Main.tileDungeon[type] || Main.tileFrameImportant[type])
            return false;

        // Strict whitelist of pure untouched natural underground rock/earth/ores.
        return type is TileID.Dirt or TileID.Stone or TileID.ClayBlock or TileID.Mud
            or TileID.Silt or TileID.Slush or TileID.SnowBlock or TileID.IceBlock
            or TileID.Sandstone or TileID.HardenedSand or TileID.Granite or TileID.Marble
            or TileID.Cobweb or TileID.Copper or TileID.Tin or TileID.Iron or TileID.Lead
            or TileID.Silver or TileID.Tungsten or TileID.Gold or TileID.Platinum
            or TileID.Cobalt or TileID.Palladium or TileID.Mythril or TileID.Orichalcum
            or TileID.Adamantite or TileID.Titanium;
    }

    // =========================================================================
    // SHARED PROTECTION CHECKS
    // =========================================================================

    private static bool OverlapsSpawn(Rectangle box, bool skyMode)
    {
        if (skyMode)
        {
            // Keep sky directly above world spawn open and unobstructed.
            return box.Right >= Main.spawnTileX - SpawnSkyHalfX
                && box.X <= Main.spawnTileX + SpawnSkyHalfX;
        }

        Rectangle spawnBox = new(
            Main.spawnTileX - SpawnHalfX,
            Main.spawnTileY - SpawnHalfY,
            SpawnHalfX * 2,
            SpawnHalfY * 2);
        return box.Intersects(spawnBox);
    }

    private static bool HasAnyChestInExpanded(Rectangle box, int margin)
    {
        if (Main.chest == null)
            return false;

        int x0 = box.X - margin;
        int x1 = box.Right + margin;
        int y0 = box.Y - margin;
        int y1 = box.Bottom + margin;

        for (int i = 0; i < Main.maxChests; i++)
        {
            Chest ch = Main.chest[i];
            if (ch == null)
                continue;
            if (ch.x >= x0 && ch.x <= x1 && ch.y >= y0 && ch.y <= y1)
                return true;
        }
        return false;
    }

    private static bool HasAnyPlayerOrNpcInExpanded(Rectangle box, int margin)
    {
        int x0 = (box.X - margin) * 16;
        int x1 = (box.Right + margin) * 16;
        int y0 = (box.Y - margin) * 16;
        int y1 = (box.Bottom + margin) * 16;

        foreach (Player p in Main.ActivePlayers)
        {
            if (p.Center.X >= x0 && p.Center.X <= x1 && p.Center.Y >= y0 && p.Center.Y <= y1)
                return true;
        }

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.Center.X >= x0 && n.Center.X <= x1 && n.Center.Y >= y0 && n.Center.Y <= y1)
                return true;
        }

        return false;
    }
}
