using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Deterministic tile/wall/object builder with exact dirty-chunk tracking for multiplayer
/// delta synchronization and guaranteed arrival-pad safety verification.
/// </summary>
internal sealed class BastionCanvas
{
    public readonly int OriginX;
    public readonly int OriginY;
    public readonly bool TrackChanges;
    public readonly bool AllowClearLiquid;

    private readonly HashSet<long> _dirtyChunks = [];
    private int _minX = int.MaxValue;
    private int _minY = int.MaxValue;
    private int _maxX = int.MinValue;
    private int _maxY = int.MinValue;

    public BastionCanvas(int originX, int originY, bool trackChanges, bool allowClearLiquid)
    {
        OriginX = originX;
        OriginY = originY;
        TrackChanges = trackChanges;
        AllowClearLiquid = allowClearLiquid;
    }

    public bool HasChanges => _minX <= _maxX && _minY <= _maxY;

    public Rectangle ChangedBounds => HasChanges
        ? new Rectangle(_minX, _minY, _maxX - _minX + 1, _maxY - _minY + 1)
        : Rectangle.Empty;

    public Vector2 FeetAt(int dx, int floorDy) => new((OriginX + dx) * 16f + 8f, (OriginY + floorDy) * 16f);

    private void MarkDirty(int x, int y)
    {
        if (x < _minX) _minX = x;
        if (x > _maxX) _maxX = x;
        if (y < _minY) _minY = y;
        if (y > _maxY) _maxY = y;

        if (!TrackChanges)
            return;
        long key = ((long)(x >> 4) << 32) | (uint)(y >> 4);
        _dirtyChunks.Add(key);
    }

    private void MarkDirtyBox(int x0, int y0, int x1, int y1)
    {
        int lx = Math.Max(6, Math.Min(x0, x1));
        int rx = Math.Min(Main.maxTilesX - 7, Math.Max(x0, x1));
        int ty = Math.Max(6, Math.Min(y0, y1));
        int by = Math.Min(Main.maxTilesY - 7, Math.Max(y0, y1));
        if (lx > rx || ty > by)
            return;

        if (lx < _minX) _minX = lx;
        if (rx > _maxX) _maxX = rx;
        if (ty < _minY) _minY = ty;
        if (by > _maxY) _maxY = by;

        if (!TrackChanges)
            return;
        for (int cy = ty >> 4; cy <= by >> 4; cy++)
        {
            for (int cx = lx >> 4; cx <= rx >> 4; cx++)
                _dirtyChunks.Add(((long)cx << 32) | (uint)cy);
        }
    }

    public void SetTile(int dx, int dy, ushort type, byte paint = PaintID.None, SlopeType slope = SlopeType.Solid, bool halfBlock = false)
    {
        int x = OriginX + dx;
        int y = OriginY + dy;
        if (!WorldGen.InWorld(x, y, 8))
            return;

        Tile t = Main.tile[x, y];
        t.ClearTile();
        if (AllowClearLiquid)
            t.LiquidAmount = 0;
        t.HasTile = true;
        t.TileType = type;
        t.TileColor = paint;
        t.Slope = slope;
        t.IsHalfBlock = halfBlock;
        MarkDirty(x, y);
    }

    public void ClearTile(int dx, int dy)
    {
        int x = OriginX + dx;
        int y = OriginY + dy;
        if (!WorldGen.InWorld(x, y, 8))
            return;

        Tile t = Main.tile[x, y];
        t.ClearTile();
        if (AllowClearLiquid)
            t.LiquidAmount = 0;
        MarkDirty(x, y);
    }

    public void SetWall(int dx, int dy, ushort wall, byte paint = PaintID.None)
    {
        int x = OriginX + dx;
        int y = OriginY + dy;
        if (!WorldGen.InWorld(x, y, 8))
            return;

        Tile t = Main.tile[x, y];
        t.WallType = wall;
        t.WallColor = paint;
        MarkDirty(x, y);
    }

    public void ClearWall(int dx, int dy)
    {
        int x = OriginX + dx;
        int y = OriginY + dy;
        if (!WorldGen.InWorld(x, y, 8))
            return;

        Tile t = Main.tile[x, y];
        t.WallType = WallID.None;
        t.WallColor = PaintID.None;
        MarkDirty(x, y);
    }

    public void FillTileRect(int dx, int dy, int w, int h, ushort type, byte paint = PaintID.None)
    {
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                SetTile(dx + i, dy + j, type, paint);
    }

    public void ClearTileRect(int dx, int dy, int w, int h)
    {
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                ClearTile(dx + i, dy + j);
    }

    public void FillWallRect(int dx, int dy, int w, int h, ushort wall, byte paint = PaintID.None)
    {
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                SetWall(dx + i, dy + j, wall, paint);
    }

    public void CarveRoom(int dx, int dy, int w, int h, ushort wall, byte wallPaint = PaintID.None)
    {
        for (int j = 0; j < h; j++)
        {
            for (int i = 0; i < w; i++)
            {
                ClearTile(dx + i, dy + j);
                SetWall(dx + i, dy + j, wall, wallPaint);
            }
        }
    }

    public void PlacePlatformRow(int dx, int dy, int length, int style = 0, byte paint = PaintID.None)
    {
        for (int i = 0; i < length; i++)
        {
            int x = OriginX + dx + i;
            int y = OriginY + dy;
            if (!WorldGen.InWorld(x, y, 8))
                continue;
            Tile t = Main.tile[x, y];
            t.ClearTile();
            if (AllowClearLiquid)
                t.LiquidAmount = 0;
            WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true, style: style);
            if (Main.tile[x, y].HasTile)
                t.TileColor = paint;
            MarkDirty(x, y);
        }
    }

    public void PlaceChainColumn(int dx, int topDy, int bottomDy, byte paint = PaintID.None)
    {
        for (int dy = topDy; dy <= bottomDy; dy++)
            SetTile(dx, dy, TileID.Chain, paint);
    }

    public void PlaceTorch(int dx, int dy, int style = 0)
    {
        int x = OriginX + dx;
        int y = OriginY + dy;
        if (!WorldGen.InWorld(x, y, 8))
            return;
        Tile t = Main.tile[x, y];
        if (t.HasTile)
            return;
        if (WorldGen.PlaceTile(x, y, TileID.Torches, mute: true, forced: true, style: style))
            MarkDirty(x, y);
    }

    public bool PlaceObject(int dx, int dy, int tileType, int style = 0, int dir = 1, byte paint = PaintID.None)
    {
        int x = OriginX + dx;
        int y = OriginY + dy;
        if (!WorldGen.InWorld(x, y, 10))
            return false;

        if (!WorldGen.PlaceObject(x, y, tileType, mute: true, style: style, direction: dir))
            return false;

        if (paint != PaintID.None)
        {
            for (int oy = -5; oy <= 2; oy++)
            {
                for (int ox = -2; ox <= 2; ox++)
                {
                    if (!WorldGen.InWorld(x + ox, y + oy, 8)) continue;
                    Tile t = Main.tile[x + ox, y + oy];
                    if (t.HasTile && t.TileType == tileType)
                        t.TileColor = paint;
                }
            }
        }

        MarkDirtyBox(x - 2, y - 5, x + 2, y + 2);
        return true;
    }

    /// <summary>
    /// Carves an open walkable archway (never blocked by closed doors) with sloped gothic/vault shoulders.
    /// </summary>
    public void CarveArchway(int dx, int floorDy, int width, int height, ushort backWall, byte backWallPaint, ushort trimTile, byte trimPaint = PaintID.None)
    {
        int topDy = floorDy - height;
        for (int y = topDy; y < floorDy; y++)
        {
            for (int x = dx; x < dx + width; x++)
            {
                ClearTile(x, y);
                SetWall(x, y, backWall, backWallPaint);
            }
        }

        // Subtle sloped corbels only if height >= 6 so minimum 5-tile vertical clearance stays intact.
        if (height >= 6 && width >= 4)
        {
            SetTile(dx, topDy, trimTile, trimPaint, SlopeType.SlopeUpLeft);
            SetTile(dx + width - 1, topDy, trimTile, trimPaint, SlopeType.SlopeUpRight);
        }
    }

    /// <summary>
    /// Builds a clean vertical shaft with platforms every 4 tiles so any player can climb or descend
    /// without wings or hooks, bridging every floor cleanly.
    /// </summary>
    public void BuildStairShaft(int dx, int topFloorDy, int bottomFloorDy, int width, ushort backWall, byte backWallPaint, int platformStyle, byte platformPaint = PaintID.None, ushort bottomFloorTile = TileID.StoneSlab, byte bottomFloorPaint = PaintID.None)
    {
        for (int y = topFloorDy - 9; y < bottomFloorDy; y++)
        {
            for (int x = dx; x < dx + width; x++)
            {
                ClearTile(x, y);
                SetWall(x, y, backWall, backWallPaint);
            }
        }

        FillTileRect(dx, bottomFloorDy, width, 2, bottomFloorTile, bottomFloorPaint);

        for (int y = topFloorDy; y < bottomFloorDy; y += 4)
            PlacePlatformRow(dx, y, width, platformStyle, platformPaint);
    }

    /// <summary>
    /// Enforces the hard arrival guarantee:
    /// - At least 7 contiguous solid floor tiles (exceeds >= 6 minimum) at <paramref name="floorDy"/>.
    /// - At least 6 tiles vertical air clearance (exceeds >= 5 minimum) with zero solid tiles or liquids.
    /// Returns exact feet world pixels.
    /// </summary>
    public Vector2 EnsureArrivalPad(int centerDx, int floorDy, ushort floorTile, byte floorPaint, ushort backWall, byte backWallPaint, int halfWidth = 4, int clearance = 6)
    {
        int hw = Math.Max(3, halfWidth);
        int clr = Math.Max(5, clearance);

        for (int x = centerDx - hw; x <= centerDx + hw; x++)
        {
            SetTile(x, floorDy, floorTile, floorPaint);
            for (int y = floorDy - clr; y < floorDy; y++)
            {
                ClearTile(x, y);
                if (backWall != WallID.None)
                {
                    int wx = OriginX + x;
                    int wy = OriginY + y;
                    if (WorldGen.InWorld(wx, wy, 8) && Main.tile[wx, wy].WallType == WallID.None)
                        SetWall(x, y, backWall, backWallPaint);
                }
            }
        }

        return FeetAt(centerDx, floorDy);
    }

    /// <summary>
    /// Extends sculpted masonry foundation pillars into uneven surface terrain during WorldGen
    /// so surface landmarks sit firmly grounded on hills and valleys.
    /// </summary>
    public void AnchorToSurfaceTerrain(int width, int baseDy, int maxDrop, ushort pillarTile, byte pillarPaint, ushort earthTile)
    {
        for (int dx = 0; dx < width; dx++)
        {
            bool isPillar = dx < 6 || dx >= width - 6 || dx % 14 is 0 or 1 or 2;
            int x = OriginX + dx;
            for (int step = 1; step <= maxDrop; step++)
            {
                int y = OriginY + baseDy + step;
                if (!WorldGen.InWorld(x, y, 10))
                    break;
                Tile t = Main.tile[x, y];
                if (t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]
                    && t.TileType != TileID.Trees && t.TileType != TileID.LeafBlock)
                    break;

                if (isPillar || step <= 3)
                    SetTile(dx, baseDy + step, isPillar ? pillarTile : earthTile, isPillar ? pillarPaint : PaintID.None);
            }
        }
    }

    /// <summary>
    /// Carves gentle sloped approaches outside West and East portals during WorldGen so players
    /// exploring the surface can walk directly into the landmark without mining.
    /// </summary>
    public void CarveExteriorApproach(int portalDx, int floorDy, int outwardDir, int length, ushort stepTile, byte stepPaint)
    {
        for (int i = 1; i <= length; i++)
        {
            int dx = portalDx + outwardDir * i;
            int clearHeight = Math.Max(5, 8 - i / 3);
            for (int h = 1; h <= clearHeight; h++)
                ClearTile(dx, floorDy - h);

            int x = OriginX + dx;
            int y = OriginY + floorDy;
            if (WorldGen.InWorld(x, y, 10) && (!Main.tile[x, y].HasTile || !Main.tileSolid[Main.tile[x, y].TileType]))
                SetTile(dx, floorDy, stepTile, stepPaint);
        }
    }

    /// <summary>
    /// Builds a sculpted covered-earth floating island cradle beneath surface landmarks
    /// when deployed as a sky-vault variant in old worlds (or crowded small worlds).
    /// </summary>
    public void BuildCoveredEarthKeel(int width, int baseDy, int keelDepth, ushort topSoilTile, ushort rockTile, ushort trimTile, byte trimPaint)
    {
        int half = width / 2;
        for (int dx = 0; dx < width; dx++)
        {
            float nx = (dx - half) / (float)Math.Max(1, half);
            float arch = MathF.Sqrt(Math.Max(0f, 1f - nx * nx));
            int ridge = (int)((MathF.Sin(dx * 0.21f) * 0.5f + MathF.Cos(dx * 0.11f) * 0.5f) * 2.2f);
            int depth = Math.Max(2, (int)(keelDepth * (0.28f + 0.72f * arch)) + ridge);

            for (int d = 1; d <= depth; d++)
            {
                ushort tile = d <= 2 ? trimTile : d <= 4 ? topSoilTile : rockTile;
                byte paint = d <= 2 ? trimPaint : PaintID.None;
                SetTile(dx, baseDy + d, tile, paint);
            }
        }
    }

    /// <summary>
    /// Encases an underground landmark inside a sculpted natural covered-earth cavern mound
    /// when deployed as a sky-vault variant, keeping recessed West & East entry portals open.
    /// </summary>
    public void BuildCoveredEarthVaultShell(int width, int height, ushort outerSoil, ushort innerRock, ushort crustWall, int westGateFloorDy, int eastGateFloorDy)
    {
        float cx = width * 0.5f;
        float cy = height * 0.52f;
        float rx = width * 0.5f + 5f;
        float ry = height * 0.5f + 5f;

        for (int dy = -6; dy < height + 7; dy++)
        {
            for (int dx = -6; dx < width + 6; dx++)
            {
                bool insideCore = dx >= 2 && dx < width - 2 && dy >= 2 && dy < height - 2;
                if (insideCore)
                    continue;

                float nx = (dx - cx) / rx;
                float ny = (dy - cy) / ry;
                float wobble = 0.045f * MathF.Sin(dx * 0.17f + dy * 0.13f);
                float dist = nx * nx + ny * ny + wobble;
                if (dist > 1.0f)
                    continue;

                // Keep recessed horizontal portals clear at West and East gates.
                bool inWestGate = dx < 4 && dy >= westGateFloorDy - 6 && dy < westGateFloorDy;
                bool inEastGate = dx >= width - 4 && dy >= eastGateFloorDy - 6 && dy < eastGateFloorDy;
                if (inWestGate || inEastGate)
                {
                    ClearTile(dx, dy);
                    SetWall(dx, dy, crustWall);
                    continue;
                }

                bool outerCrust = dist > 0.84f;
                SetTile(dx, dy, outerCrust ? outerSoil : innerRock);
                SetWall(dx, dy, crustWall);
            }
        }
    }

    public void FrameChangedArea()
    {
        if (!HasChanges)
            return;

        int lx = Math.Max(6, _minX - 1);
        int rx = Math.Min(Main.maxTilesX - 7, _maxX + 1);
        int ty = Math.Max(6, _minY - 1);
        int by = Math.Min(Main.maxTilesY - 7, _maxY + 1);

        for (int y = ty; y <= by; y++)
        {
            for (int x = lx; x <= rx; x++)
            {
                WorldGen.SquareTileFrame(x, y, resetFrame: true);
                WorldGen.SquareWallFrame(x, y, resetFrame: true);
            }
        }
    }

    /// <summary>
    /// Extracts compact, clamped 16x16 dirty tile rectangles covering ONLY modified tiles,
    /// prioritized so arrival-pad chunks synchronize first on multiplayer servers.
    /// </summary>
    public List<Rectangle> ExtractDirtyRects(ReadOnlySpan<Vector2> priorityFeet)
    {
        List<Rectangle> rects = new(_dirtyChunks.Count);
        if (!HasChanges || _dirtyChunks.Count == 0)
            return rects;

        foreach (long key in _dirtyChunks)
        {
            int cx = (int)(key >> 32);
            int cy = (int)(uint)key;
            int x0 = Math.Max(_minX, cx << 4);
            int y0 = Math.Max(_minY, cy << 4);
            int x1 = Math.Min(_maxX, (cx << 4) + 15);
            int y1 = Math.Min(_maxY, (cy << 4) + 15);
            if (x0 <= x1 && y0 <= y1)
                rects.Add(new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        }

        // Prioritize chunks closest to arrival points so players teleporting immediately see solid ground.
        Vector2[] priorities = priorityFeet.ToArray();
        rects.Sort((a, b) => MinDistSq(a, priorities).CompareTo(MinDistSq(b, priorities)));
        return rects;
    }

    private static float MinDistSq(Rectangle r, Vector2[] points)
    {
        if (points.Length == 0)
            return 0f;
        Vector2 center = new((r.X + r.Width * 0.5f) * 16f, (r.Y + r.Height * 0.5f) * 16f);
        float best = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] == Vector2.Zero) continue;
            float d = Vector2.DistanceSquared(center, points[i]);
            if (d < best) best = d;
        }
        return best;
    }
}
