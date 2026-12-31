using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class VigilArt
{
    // =========================================================================
    // Extended Gothic Town Craft Palette (3-tier stone, brick, timber, shingles,
    // hearth firelight, ivory dial, soot smoke, and Imperial crimson cloth)
    // =========================================================================
    private static readonly Color TownFarShadow = new(16, 19, 34);
    private static readonly Color TownFarBody = new(24, 29, 49);
    private static readonly Color TownFarLit = new(37, 44, 70);
    private static readonly Color TownFarRoof = new(22, 20, 36);
    private static readonly Color TownFarFireRim = new(138, 62, 46);

    private static readonly Color MidStoneDark = new(26, 30, 46);
    private static readonly Color MidStoneBody = new(42, 48, 68);
    private static readonly Color MidStoneLight = new(66, 74, 98);
    private static readonly Color MidRoofDark = new(32, 22, 32);
    private static readonly Color MidRoofBody = new(50, 33, 44);
    private static readonly Color MidRoofLight = new(74, 48, 58);

    private static readonly Color MortarDark = new(22, 25, 38);
    private static readonly Color StoneHighlight = new(118, 126, 152);
    private static readonly Color BrickDark = new(58, 30, 32);
    private static readonly Color BrickMid = new(94, 46, 44);
    private static readonly Color BrickLight = new(134, 72, 62);

    private static readonly Color TimberDark = new(34, 22, 18);
    private static readonly Color TimberMid = new(64, 42, 30);
    private static readonly Color TimberLight = new(102, 70, 48);

    private static readonly Color ClothDark = new(72, 20, 28);
    private static readonly Color ClothMid = new(134, 34, 42);
    private static readonly Color ClothLight = new(184, 58, 56);

    private static readonly Color DialIvoryShadow = new(168, 162, 152);
    private static readonly Color DialIvoryBody = new(222, 214, 196);
    private static readonly Color DialIvoryWarm = new(248, 238, 210);

    private static readonly Color SmokeDark = new(24, 22, 36);
    private static readonly Color SmokeMid = new(48, 48, 68);
    private static readonly Color SmokeLight = new(82, 84, 108);

    // =========================================================================
    // Terrain-Aware Surface Sampler (Read-Only on Main.tile — Zero Allocation)
    // =========================================================================
    private static float InterpolateBaselineY(ChapterScene s, float worldX)
    {
        float lx = s.Left.X;
        float cx = s.Center.X;
        float rx = s.Right.X;

        if (worldX <= lx)
        {
            // Gently flatten outside s.Left so distant wings never plunge wildly
            float t = MathHelper.Clamp((lx - worldX) / 240f, 0f, 1f);
            return MathHelper.Lerp(s.Left.Y, (s.Left.Y + s.Center.Y) * 0.5f, t * 0.25f);
        }
        if (worldX <= cx)
        {
            float span = Math.Max(1f, cx - lx);
            return MathHelper.Lerp(s.Left.Y, s.Center.Y, (worldX - lx) / span);
        }
        if (worldX <= rx)
        {
            float span = Math.Max(1f, rx - cx);
            return MathHelper.Lerp(s.Center.Y, s.Right.Y, (worldX - cx) / span);
        }
        else
        {
            float t = MathHelper.Clamp((worldX - rx) / 240f, 0f, 1f);
            return MathHelper.Lerp(s.Right.Y, (s.Right.Y + s.Center.Y) * 0.5f, t * 0.25f);
        }
    }

    /// <summary>
    /// Samples the vanilla terrain surface Y at <paramref name="worldX"/> near the chapter stage
    /// elevation so stepped walls, lamps, buildings, and resting rubble follow hills naturally
    /// without floating or covering up ground tiles below the surface.
    /// </summary>
    private static float SampleGroundY(ChapterScene s, float worldX, bool snapToTile = true)
    {
        float baseY = InterpolateBaselineY(s, worldX);
        if (!snapToTile) return Snap2(baseY);

        int tx = (int)MathF.Floor(worldX / 16f);
        int baseTy = (int)MathF.Floor((baseY + 2f) / 16f);
        if (!WorldGen.InWorld(tx, baseTy, 10))
            return Snap2(baseY);

        // Search outward from baseTy within ±4 tiles for an open-topped solid/platform surface
        for (int d = 0; d <= 4; d++)
        {
            for (int side = 0; side < (d == 0 ? 1 : 2); side++)
            {
                int ty = baseTy + (side == 0 ? d : -d);
                if (!WorldGen.InWorld(tx, ty, 6) || !WorldGen.InWorld(tx, ty - 1, 6)) continue;

                Tile tile = Main.tile[tx, ty];
                if (!tile.HasUnactuatedTile) continue;
                bool solid = Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType];
                if (!solid) continue;

                Tile above = Main.tile[tx, ty - 1];
                bool blockedAbove = above.HasUnactuatedTile && Main.tileSolid[above.TileType] && !Main.tileSolidTop[above.TileType];
                if (blockedAbove) continue;

                float surfY = ty * 16f;
                if (MathF.Abs(surfY - baseY) <= 58f)
                    return surfY;
            }
        }
        return Snap2(baseY);
    }

    // =========================================================================
    // Crisp 2x2 Pixel-Art Primitives (Zero Flat Rectangular Glare Halos!)
    // =========================================================================

    /// <summary>
    /// Stepped 2x2 octagonal/diamond pixel-art warm light pool (never a harsh square box).
    /// </summary>
    private static void DrawPixelGlowOctagon(
        SpriteBatch b, float cx, float cy, float radius, Color outerCol, Color innerCol, float alpha)
    {
        if (alpha <= 0.008f || radius < 4f) return;
        float r = Snap2(radius);
        float rMid = Math.Max(4f, Snap2(r * 0.62f));
        float rCore = Math.Max(2f, Snap2(r * 0.34f));

        // Outer stepped octagon (3 crossed bars forming a true chamfered pixel octagon)
        Color outA = AdditiveColor(outerCol, alpha * 0.42f);
        BoxWorld(b, cx, cy, r * 2f, rMid * 2f, outA);
        BoxWorld(b, cx, cy, rMid * 2f, r * 2f, outA);

        // Mid stepped diamond glow
        Color midA = AdditiveColor(innerCol, alpha * 0.56f);
        BoxWorld(b, cx, cy, rMid * 2f, rCore * 2f, midA);
        BoxWorld(b, cx, cy, rCore * 2f, rMid * 2f, midA);
    }

    /// <summary>
    /// Single organic 3-row stepped 2x2 pixel smoke/dust puff (underside shadow, body, lit crest).
    /// </summary>
    private static void DrawPixelSmokePuff(
        SpriteBatch b, float cx, float cy, float radius, Color darkCol, Color midCol, Color rimCol, float alpha)
    {
        if (alpha <= 0.02f || radius < 3f) return;
        float r = Math.Max(4f, Snap2(radius));
        float wMid = r * 2f;
        float wCap = Math.Max(4f, Snap2(r * 1.25f));
        float hRow = Math.Max(2f, Snap2(r * 0.55f));

        // Top rounded crest
        BoxWorld(b, cx - 2f, cy - hRow, wCap, hRow, rimCol * (alpha * 0.85f));
        // Main irregular body
        BoxWorld(b, cx, cy, wMid, hRow + 2f, midCol * alpha);
        // Bottom cool/soot shadow lobe
        BoxWorld(b, cx + 2f, cy + hRow, wCap, hRow, darkCol * (alpha * 0.92f));
    }

    /// <summary>
    /// Rising multi-puff chimney or ruin smoke plume (warm grey-blue in calm -> dark soot with ember underglow in chaos).
    /// </summary>
    private static void DrawPixelSmokePlume(
        SpriteBatch b, float baseX, float baseY, float riseHeight, float windX,
        float time, int puffCount, int seed, float chaos, float k)
    {
        Color dark = Color.Lerp(SmokeDark, VoidBlack, chaos * 0.55f);
        Color mid = Color.Lerp(SmokeMid, SmokeDark, chaos * 0.6f);
        Color rim = Color.Lerp(SmokeLight, Color.Lerp(WarpDeep, EmberHot, 0.42f), chaos * 0.72f);

        for (int i = 0; i < puffCount; i++)
        {
            float cyc = (time * 0.011f + i / (float)puffCount + Hash01(seed + i * 19) * 0.12f) % 1f;
            float fade = MathF.Sin(cyc * MathHelper.Pi) * (0.48f + 0.16f * chaos) * k;
            if (fade <= 0.03f) continue;

            float sway = MathF.Sin(cyc * 5.2f + seed + i * 1.7f) * (5f + cyc * 7f);
            float px = baseX + windX * cyc + sway;
            float py = baseY - cyc * riseHeight;
            float r = Snap2(4f + cyc * 9f);
            // Lower puffs catch warm hearth/firelight underglow during chaos
            Color puffDark = (chaos > 0.35f && cyc < 0.35f)
                ? Color.Lerp(dark, EmberRed, (1f - cyc / 0.35f) * 0.45f * chaos)
                : dark;
            DrawPixelSmokePuff(b, px, py, r, puffDark, mid, rim, fade);
        }
    }

    /// <summary>
    /// Compact stepped 2x2 pixel fire tongue with bright core & rising spark pips (zero glare blocks).
    /// </summary>
    private static void DrawPixelFireTongue(
        SpriteBatch b, float cx, float baseY, float width, float height,
        float time, int seed, float intensity, float k)
    {
        float a = intensity * k;
        if (a <= 0.04f) return;

        float flick = 0.82f + 0.18f * MathF.Sin(time * 0.24f + seed * 1.7f);
        float sway = Snap2(MathF.Sin(time * 0.17f + seed * 2.3f) * 3f);
        float w = Math.Max(6f, Snap2(width));
        float h = Math.Max(8f, Snap2(height * flick));

        // Base deep crimson ember body
        RectWorld(b, cx - w * 0.5f, baseY - h * 0.55f, w, h * 0.55f, EmberRed * (0.90f * a));
        // Mid leaping orange tongue
        float wMid = Math.Max(4f, Snap2(w * 0.66f));
        RectWorld(b, cx - wMid * 0.5f + sway * 0.5f, baseY - h * 0.85f, wMid, h * 0.65f, EmberHot * (0.94f * a));
        // Tapered flickering tip
        RectWorld(b, cx - 2f + sway, baseY - h, 4f, Math.Max(4f, h * 0.35f), EmberHot * (0.85f * a));
        // Hot yellow-white hearth core
        RectWorld(b, cx - Math.Max(2f, w * 0.22f), baseY - Math.Max(4f, h * 0.38f),
            Math.Max(4f, Snap2(w * 0.44f)), Math.Max(4f, Snap2(h * 0.32f)), LampAmberHot * (0.95f * a));

        // Single detached rising spark pixel
        float spCyc = (time * 0.045f + Hash01(seed * 31 + 7)) % 1f;
        float spFade = MathF.Sin(spCyc * MathHelper.Pi) * a;
        if (spFade > 0.08f)
        {
            float sx = cx + sway + MathF.Sin(spCyc * 7f + seed) * 5f;
            float sy = baseY - h - spCyc * 18f;
            BoxWorld(b, sx, sy, 2f, 2f, LampAmberHot * spFade);
        }
    }

    /// <summary>
    /// Alternating 2x2 stone corner quoins (砖角) along a building's vertical edge.
    /// </summary>
    private static void DrawQuoinEdge(
        SpriteBatch b, float edgeX, float topY, float height, bool isRightEdge,
        Color darkCol, Color midCol, Color lightCol)
    {
        int row = 0;
        for (float y = topY; y < topY + height - 4f; y += 8f, row++)
        {
            float qw = (row & 1) == 0 ? 8f : 4f;
            float qx = isRightEdge ? edgeX - qw : edgeX;
            Color c = (row & 1) == 0 ? lightCol : midCol;
            RectWorld(b, qx, y, qw, 6f, c);
            RectWorld(b, qx, y + 6f, qw, 2f, darkCol);
        }
    }

    /// <summary>
    /// Horizontal ashlar stone mortar seams + subtle staggered masonry block tonal accents.
    /// </summary>
    private static void DrawAshlarCourses(
        SpriteBatch b, float leftX, float topY, float width, float height,
        float rowStep, int seed, Color mortarCol, Color blockLightCol, Color blockDarkCol)
    {
        if (width < 12f || height < 12f) return;
        int row = 0;
        for (float y = topY + rowStep; y < topY + height - 4f; y += rowStep, row++)
        {
            // Subtle mortar groove across the stone course
            RectWorld(b, leftX, y, width, 2f, mortarCol);

            // 1-2 staggered masonry stone bricks per course for organic stonework texture
            float h1 = Hash01(seed + row * 37 + 11);
            float bx = leftX + Snap2(h1 * Math.Max(4f, width - 14f));
            float bw = (row % 3 == 0) ? 12f : 8f;
            if (bx + bw <= leftX + width)
                RectWorld(b, bx, y - rowStep + 2f, bw, Math.Max(2f, rowStep - 2f),
                    (row % 2 == 0) ? blockLightCol : blockDarkCol);

            // Vertical mortar joint tick
            float jx = leftX + Snap2((((row & 1) * 0.35f + 0.25f + h1 * 0.3f) % 0.85f) * width);
            if (jx > leftX + 2f && jx < leftX + width - 4f)
                RectWorld(b, jx, y - rowStep + 2f, 2f, Math.Max(2f, rowStep - 2f), mortarCol);
        }
    }

    /// <summary>
    /// Stepped pitched gothic shingle roof (屋瓦) with tile-course teeth, eave shadow, and ridge trim.
    /// </summary>
    private static void DrawShingledRoof(
        SpriteBatch b, float cx, float eaveY, float baseW, float topW,
        int tiers, float tierH, Color ink, Color rDark, Color rMid, Color rLight,
        Color trimCol, float leftNotch = 0f, bool drawRidgeCrest = true)
    {
        for (int i = 0; i < tiers; i++)
        {
            float frac = tiers > 1 ? i / (float)(tiers - 1) : 0f;
            float w = Snap2(MathHelper.Lerp(baseW, topW, frac));
            float notch = (leftNotch > 0.5f && i >= 1 && i <= tiers - 2) ? Snap2(leftNotch) : 0f;
            float ty = eaveY - (i + 1) * tierH;
            float lx = cx - w * 0.5f + notch;
            float curW = Math.Max(6f, w - notch);

            // Outer silhouette + shadow base + mid shingle body + right-slope highlight
            RectWorld(b, lx - 2f, ty, curW + 4f, tierH, ink);
            RectWorld(b, lx, ty, curW, tierH, rDark);
            RectWorld(b, lx + 2f, ty, Math.Max(4f, curW * 0.68f), Math.Max(2f, tierH - 2f), rMid);
            RectWorld(b, lx + curW * 0.62f, ty, Math.Max(2f, curW * 0.34f), Math.Max(2f, tierH - 2f), rLight);

            // Staggered roof tile vertical seam ticks (屋瓦层次)
            if (curW >= 18f)
            {
                float stepTile = curW > 64f ? 14f : 10f;
                float phase = (i & 1) * (stepTile * 0.5f);
                for (float tx = lx + 6f + phase; tx < lx + curW - 6f; tx += stepTile)
                    RectWorld(b, tx, ty + Math.Max(2f, tierH - 4f), 2f, Math.Min(4f, tierH), rDark);
            }
        }

        // Eave overhang shadow strip right underneath bottom roof course
        RectWorld(b, cx - baseW * 0.5f + 2f, eaveY, Math.Max(6f, baseW - 4f), 2f, ink * 0.78f);

        // Ornamental metal ridge cap & cresting along roof peak
        if (drawRidgeCrest && topW >= 8f)
        {
            float peakY = eaveY - tiers * tierH - 2f;
            RectWorld(b, cx - topW * 0.5f, peakY, topW, 2f, trimCol);
            if (topW >= 24f)
            {
                RectWorld(b, cx - topW * 0.42f, peakY - 4f, 2f, 4f, trimCol);
                RectWorld(b, cx + topW * 0.42f - 2f, peakY - 4f, 2f, 4f, trimCol);
            }
        }
    }

    /// <summary>
    /// True pointed Gothic Arched Window (拱窗灯影) — stepped lancet arch, stone sill, leaded
    /// iron muntins, warm interior gradient, and subtle pixel bounce (never a flat square halo!).
    /// </summary>
    private static void DrawGothicArchedWindow(
        SpriteBatch b, float cx, float sillY, float w, float h, float lit,
        float time, int seed, Color ink, Color sillCol, float chaos, float k,
        bool allowSilhouette = false, bool subtleFar = false)
    {
        float ww = Math.Max(6f, Snap2(w));
        float hh = Math.Max(10f, Snap2(h));
        float archH = Math.Min(hh * 0.36f, Math.Max(4f, Snap2(ww * 0.45f)));
        float bodyH = hh - archH;
        float bodyTop = sillY - bodyH;

        // Carved stone frame & pointed gothic arch apex
        if (!subtleFar)
        {
            RectWorld(b, cx - ww * 0.5f - 2f, bodyTop, ww + 4f, bodyH, ink);
            RectWorld(b, cx - ww * 0.5f, bodyTop - archH * 0.55f, ww, archH * 0.6f, ink);
            RectWorld(b, cx - Math.Max(4f, ww * 0.28f), bodyTop - archH - 2f, Math.Max(4f, ww * 0.56f), archH * 0.65f + 2f, ink);
        }

        if (lit > 0.04f)
        {
            float flick = 0.93f + 0.07f * MathF.Sin(time * 0.14f + seed * 1.9f);
            float lum = lit * flick * k;

            // Gentle stepped octagonal warm light spill (small & shaped, NEVER a giant rectangle!)
            if (!subtleFar)
            {
                DrawPixelGlowOctagon(b, cx, sillY - hh * 0.48f, Math.Max(ww * 0.95f, 12f),
                    LampAmberDeep, LampAmberMid, 0.16f * lum);
            }

            // Warm hearth pane body + pointed arch apex
            Color deep = Color.Lerp(LampAmberDeep, EmberRed, chaos * 0.25f) * lum;
            Color mid = LampAmberMid * lum;
            Color hot = LampAmberHot * lum;

            RectWorld(b, cx - ww * 0.5f, bodyTop, ww, bodyH, deep);
            RectWorld(b, cx - Math.Max(2f, ww * 0.36f), bodyTop - archH * 0.5f, Math.Max(4f, ww * 0.72f), archH * 0.55f, deep);
            RectWorld(b, cx - 2f, bodyTop - archH, 4f, Math.Max(2f, archH * 0.55f), mid);

            // Inner bright warm core biased toward lower-center hearth
            float inW = Math.Max(2f, ww - 4f);
            float inH = Math.Max(4f, bodyH - 4f);
            RectWorld(b, cx - inW * 0.5f, bodyTop + 2f, inW, inH, mid);
            if (inW >= 8f && inH >= 8f)
                RectWorld(b, cx - inW * 0.32f, bodyTop + inH * 0.25f, Math.Max(4f, inW * 0.64f), Math.Max(4f, inH * 0.58f), hot);
            else
                RectWorld(b, cx - 1f, bodyTop + Math.Max(2f, bodyH * 0.3f), 2f, Math.Max(2f, bodyH * 0.4f), hot);

            // Optional warm passing silhouette inside large sanctuary/townhouse window during calm Omen
            if (allowSilhouette && ww >= 16f && bodyH >= 14f)
            {
                float walkX = cx - 4f + MathF.Sin(time * 0.036f + seed) * (ww * 0.22f);
                RectWorld(b, walkX, sillY - 14f, 6f, 14f, RoofDark * (0.58f * lum));
                BoxWorld(b, walkX + 3f, sillY - 16f, 4f, 4f, RoofDark * (0.58f * lum));
            }
        }
        else
        {
            // Dark recessed gothic lancet glass (faint violet moonlight glint in chaos)
            Color darkGlass = Color.Lerp(VoidBlack, InkDark, 0.35f) * (subtleFar ? 0.72f * k : k);
            RectWorld(b, cx - ww * 0.5f, bodyTop, ww, bodyH, darkGlass);
            RectWorld(b, cx - Math.Max(2f, ww * 0.36f), bodyTop - archH * 0.5f, Math.Max(4f, ww * 0.72f), archH * 0.55f, darkGlass);
            if (!subtleFar && chaos > 0.35f && ww >= 10f)
                RectWorld(b, cx + ww * 0.22f, bodyTop + 2f, 2f, Math.Max(4f, bodyH * 0.5f),
                    WarpBright * (0.18f * chaos * k));
        }

        // Leaded iron gothic muntin crossbars + projecting stone sill with warm light bounce
        if (!subtleFar)
        {
            if (ww >= 12f)
            {
                RectWorld(b, cx - 1f, bodyTop - archH * 0.5f, 2f, bodyH + archH * 0.5f, ink);
                RectWorld(b, cx - ww * 0.5f, bodyTop + bodyH * 0.42f, ww, 2f, ink);
            }
            if (ww >= 22f)
            {
                RectWorld(b, cx - ww * 0.24f, bodyTop + 2f, 2f, bodyH - 2f, ink * 0.85f);
                RectWorld(b, cx + ww * 0.24f - 2f, bodyTop + 2f, 2f, bodyH - 2f, ink * 0.85f);
            }

            // Stone sill catching warm amber bounce light when window is lit!
            Color sillFinal = lit > 0.05f ? Color.Lerp(sillCol, LampAmberMid * k, 0.42f * lit) : sillCol;
            RectWorld(b, cx - ww * 0.5f - 4f, sillY, ww + 8f, 4f, ink);
            RectWorld(b, cx - ww * 0.5f - 2f, sillY, ww + 4f, 2f, sillFinal);
        }
    }

    /// <summary>
    /// Handcrafted 2x2 pixel Gothic Cathedral Clock Face — replaces the muddy tiny yellow ring
    /// with a sharp gilded octagonal bezel, pale ivory dial, 12/3/6/9 ticks, and crisp iron hands!
    /// </summary>
    private static void DrawGothicClockFace(
        SpriteBatch b, Vector2 center, float radius, float minuteAngle, float hourAngle,
        float lit, bool cracked, float k)
    {
        float cx = Snap2(center.X);
        float cy = Snap2(center.Y);
        float r = Math.Max(12f, Snap2(radius));

        Color ink = InkDark * k;
        Color bDark = BrassDark * k;
        Color bMid = BrassMid * k;
        Color bLight = BrassLight * k;
        Color faceShadow = Color.Lerp(DialIvoryShadow, StoneMid, cracked ? 0.42f : 0.08f) * k;
        Color faceMain = Color.Lerp(DialIvoryBody, DialIvoryWarm, lit * 0.72f) * k;
        Color faceHot = DialIvoryWarm * k;

        // 1. Subtle warm octagonal backlighting when intact & lit (no square glare!)
        if (!cracked && lit > 0.08f)
            DrawPixelGlowOctagon(b, cx, cy, r + 6f, LampAmberDeep, LampAmberMid, 0.14f * lit * k);

        // 2. Stepped circular/octagonal clock disc via 2px horizontal scanlines (dark ink -> gilded bezel -> ivory dial)
        float outerR = r + 2f;
        float bezelInR = r - 4f;
        for (float dy = -outerR; dy <= outerR; dy += 2f)
        {
            float outSq = outerR * outerR - dy * dy;
            if (outSq <= 0f) continue;
            float outDx = Snap2(MathF.Sqrt(outSq) + 0.8f);
            if (outDx < 2f) continue;

            // Dark iron silhouette ring
            SpanWorld(b, cx - outDx, cx + outDx, cy + dy, 2f, ink);

            // Gilded brass ring (3-tier shading: dark bottom-left, mid body, bright top-right highlight!)
            float brSq = r * r - dy * dy;
            if (brSq > 0f)
            {
                float brDx = Snap2(MathF.Sqrt(brSq));
                if (brDx >= 2f)
                {
                    SpanWorld(b, cx - brDx, cx + brDx, cy + dy, 2f, dy > 2f ? bDark : bMid);
                    if (dy < 2f)
                        SpanWorld(b, cx, cx + brDx, cy + dy, 2f, bLight);
                }
            }

            // Inner pale ivory/parchment dial face
            float inSq = bezelInR * bezelInR - dy * dy;
            if (inSq > 0f)
            {
                float inDx = Snap2(MathF.Sqrt(inSq));
                if (inDx >= 2f)
                {
                    // Subtle top-rim recess shadow under the brass bezel
                    bool topRimShadow = dy <= -bezelInR + 2f;
                    SpanWorld(b, cx - inDx, cx + inDx, cy + dy, 2f, topRimShadow ? faceShadow : faceMain);
                    if (!topRimShadow && !cracked && MathF.Abs(dy) < bezelInR * 0.62f && inDx > 4f)
                        SpanWorld(b, cx - inDx + 2f, cx + inDx - 2f, cy + dy, 2f, faceHot);
                }
            }
        }

        // 3. Four cardinal gold finial studs on the brass bezel (N, S, E, W)
        BoxWorld(b, cx, cy - r, 4f, 4f, bLight);
        BoxWorld(b, cx, cy + r, 4f, 4f, bMid);
        BoxWorld(b, cx - r, cy, 4f, 4f, bMid);
        BoxWorld(b, cx + r, cy, 4f, 4f, bLight);

        // 4. Crisp dark-iron Roman chapter marks at 12, 3, 6, 9 + diagonal hour pips
        float tickR = bezelInR - 2f;
        RectWorld(b, cx - 1f, cy - tickR, 2f, 4f, ink);               // 12 o'clock
        RectWorld(b, cx - 1f, cy + tickR - 4f, 2f, 4f, ink);          // 6 o'clock
        RectWorld(b, cx + tickR - 4f, cy - 1f, 4f, 2f, ink);          // 3 o'clock
        RectWorld(b, cx - tickR, cy - 1f, 4f, 2f, ink);               // 9 o'clock
        float diag = Snap2(tickR * 0.68f);
        BoxWorld(b, cx - diag, cy - diag, 2f, 2f, ink * 0.85f);
        BoxWorld(b, cx + diag, cy - diag, 2f, 2f, ink * 0.85f);
        BoxWorld(b, cx - diag, cy + diag, 2f, 2f, ink * 0.85f);
        BoxWorld(b, cx + diag, cy + diag, 2f, 2f, ink * 0.85f);

        // 5. Crisp dark-iron gothic clock hands (minute hand longer, hour hand shorter)
        Vector2 minTip = new Vector2(cx, cy) + new Vector2(MathF.Sin(minuteAngle), -MathF.Cos(minuteAngle)) * (bezelInR - 3f);
        Vector2 hrTip = new Vector2(cx, cy) + new Vector2(MathF.Sin(hourAngle), -MathF.Cos(hourAngle)) * (bezelInR * 0.58f);
        SteppedBarWorld(b, new Vector2(cx, cy), hrTip, 2f, ink, 6);
        SteppedBarWorld(b, new Vector2(cx, cy), minTip, 2f, ink, 8);

        // Center brass boss rivet
        BoxWorld(b, cx, cy, 4f, 4f, bLight);

        // 6. When cracked (fallen clock chamber), carve a jagged missing glass wedge & dark fracture!
        if (cracked)
        {
            SteppedBarWorld(b, new Vector2(cx - r * 0.7f, cy - r * 0.5f), new Vector2(cx + r * 0.6f, cy + r * 0.7f), 2f, ink, 7);
            SteppedBarWorld(b, new Vector2(cx + 2f, cy - 2f), new Vector2(cx + r * 0.75f, cy - r * 0.25f), 2f, ink, 5);
            RectWorld(b, cx + 2f, cy + 2f, 6f, 6f, VoidBlack * (0.85f * k));
        }
    }

    // =========================================================================
    // Layer 1.5 (Mid-Far): Cohesive Gothic Frontier Town Streetscape
    // Bridges Left Bell Tower, Center Stone Bridge, and Right Forge Workshop!
    // =========================================================================
    private static void DrawMidTownStreetscape(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        float k = tl.Fade;
        bool reduced = BattleEffects.Reduced;

        // Slightly muted mid-background stone & shingle palette (keeps hero landmarks & player crisp!)
        Color ink = InkDark * (0.82f * k);
        Color mDark = Color.Lerp(MidStoneDark, new Color(24, 18, 36), tl.Chaos * 0.45f) * (0.94f * k);
        Color mBody = Color.Lerp(MidStoneBody, new Color(40, 30, 56), tl.Chaos * 0.42f) * (0.94f * k);
        Color mLight = Color.Lerp(MidStoneLight, Color.Lerp(WarpBright, TownFarFireRim, 0.35f), tl.Chaos * 0.42f) * (0.86f * k);
        Color rDark = MidRoofDark * (0.94f * k);
        Color rBody = MidRoofBody * (0.94f * k);
        Color rLight = Color.Lerp(MidRoofLight, FarWarpEdge, tl.Chaos * 0.40f) * (0.86f * k);

        // ---------------------------------------------------------------------
        // A. Left Guildhall / Apothecary Wing (s.Left - 148 .. s.Left - 42)
        //    Connected to the Bell Tower by an elevated stone-and-iron catwalk!
        // ---------------------------------------------------------------------
        float leftHouseX = s.Left.X - 96f;
        float leftHouseY = SampleGroundY(s, leftHouseX);
        float lhW = 86f;
        float lhH = 84f;

        // Stone-and-timber facade
        RectWorld(b, leftHouseX - lhW * 0.5f - 2f, leftHouseY - lhH, lhW + 4f, lhH, ink);
        RectWorld(b, leftHouseX - lhW * 0.5f, leftHouseY - lhH, lhW, lhH, mDark);
        RectWorld(b, leftHouseX - lhW * 0.44f, leftHouseY - lhH + 4f, lhW * 0.72f, lhH - 4f, mBody);
        DrawQuoinEdge(b, leftHouseX - lhW * 0.5f, leftHouseY - lhH + 4f, lhH - 6f, false, mDark, mBody, mLight);
        DrawQuoinEdge(b, leftHouseX + lhW * 0.5f, leftHouseY - lhH + 4f, lhH - 6f, true, mDark, mBody, mLight);

        // Timber cross-beam framing across upper story
        RectWorld(b, leftHouseX - lhW * 0.5f, leftHouseY - 46f, lhW, 4f, TimberDark * (0.9f * k));
        RectWorld(b, leftHouseX - 2f, leftHouseY - lhH, 4f, 40f, TimberDark * (0.85f * k));

        // Steep shingled gable roof + chimney + cozy woodsmoke
        DrawShingledRoof(b, leftHouseX, leftHouseY - lhH, lhW + 10f, 18f, 6, 6f,
            ink, rDark, rBody, rLight, IronMid * (0.8f * k), leftNotch: 0f, drawRidgeCrest: true);

        // Left chimney stack
        float lChimX = leftHouseX - 28f;
        float lChimTop = leftHouseY - lhH - 44f;
        RectWorld(b, lChimX - 6f, lChimTop, 12f, 26f, ink);
        RectWorld(b, lChimX - 4f, lChimTop + 2f, 8f, 24f, BrickDark * (0.92f * k));
        RectWorld(b, lChimX - 8f, lChimTop - 2f, 16f, 4f, mLight);
        if (!reduced)
            DrawPixelSmokePlume(b, lChimX, lChimTop - 4f, 38f, -12f, tl.Time, 3, 19, tl.Chaos, k * 0.78f);

        // Two arched gothic windows on the left guildhall (extinguish early in wave)
        float lWin1 = EvaluateLampLight(in tl, 0.14f, 61);
        float lWin2 = EvaluateLampLight(in tl, 0.22f, 67);
        DrawGothicArchedWindow(b, leftHouseX - 18f, leftHouseY - 54f, 12f, 18f, lWin1, tl.Time, 61, ink, mLight, tl.Chaos, k);
        DrawGothicArchedWindow(b, leftHouseX + 16f, leftHouseY - 54f, 12f, 18f, lWin2, tl.Time, 67, ink, mLight, tl.Chaos, k);
        // Arched wooden storefront door & tiny crimson cloth awning
        RectWorld(b, leftHouseX - 10f, leftHouseY - 28f, 20f, 28f, ink);
        RectWorld(b, leftHouseX - 8f, leftHouseY - 26f, 16f, 26f, TimberDark * (0.9f * k));
        RectWorld(b, leftHouseX - 16f, leftHouseY - 34f, 32f, 6f, ClothDark * (0.92f * k));
        RectWorld(b, leftHouseX - 14f, leftHouseY - 34f, 28f, 2f, ClothMid * (0.92f * k));

        // Elevated Stone-and-Iron Catwalk Bridge (连桥) linking Left Guildhall -> Bell Tower waist!
        float catL = leftHouseX + lhW * 0.5f - 2f;
        float catR = s.Left.X - 30f;
        float catY = Math.Min(leftHouseY - 66f, s.Left.Y - 74f);
        if (catR > catL + 8f)
        {
            if (tl.TowerBreak <= 0.06f)
            {
                // Intact arched gothic skywalk bridge with iron railing
                RectWorld(b, catL, catY, catR - catL, 8f, ink);
                RectWorld(b, catL, catY + 2f, catR - catL, 4f, mBody);
                RectWorld(b, catL, catY + 2f, catR - catL, 2f, mLight);
                // Iron parapet balusters
                RectWorld(b, catL, catY - 8f, catR - catL, 2f, IronMid * (0.85f * k));
                for (float rx = catL + 4f; rx < catR - 2f; rx += 8f)
                    RectWorld(b, rx, catY - 8f, 2f, 8f, IronDark * (0.85f * k));
                // Under-arch corbels
                RectWorld(b, catL, catY + 8f, 6f, 8f, mDark);
                RectWorld(b, catR - 6f, catY + 8f, 6f, 8f, mDark);
            }
            else
            {
                // Sheared catwalk stub dangling downward after bell tower fracture!
                float drop = MathHelper.Clamp(tl.TowerBreak * 18f, 0f, 18f);
                float midX = MathHelper.Lerp(catL, catR, 0.52f);
                SteppedBarWorld(b, new Vector2(catL, catY + 4f), new Vector2(midX, catY + 4f + drop), 6f, ink, 7);
                SteppedBarWorld(b, new Vector2(catL, catY + 4f), new Vector2(midX, catY + 4f + drop), 4f, mBody, 7);
                SteppedBarWorld(b, new Vector2(midX, catY + 4f + drop), new Vector2(midX + 6f, catY + 12f + drop), 2f, IronMid * k, 4);
            }
        }

        // ---------------------------------------------------------------------
        // B. Center Recessed Waterfront Townhouses & Merchant Arcades (behind bridge)
        //    Deliberately lower contrast so player & enemy silhouettes stay crystal clear!
        // ---------------------------------------------------------------------
        ReadOnlySpan<float> cOff = stackalloc float[] { -88f, -14f, 68f };
        ReadOnlySpan<float> cW = stackalloc float[] { 66f, 76f, 70f };
        ReadOnlySpan<float> cH = stackalloc float[] { 58f, 48f, 64f };

        Color softBody = Color.Lerp(TownFarBody, MidStoneDark, 0.55f) * (0.88f * k);
        Color softMid = Color.Lerp(TownFarLit, MidStoneBody, 0.45f) * (0.84f * k);
        Color softRim = Color.Lerp(MidStoneLight, FarWarpEdge, tl.Chaos * 0.55f) * (0.68f * k);
        Color softRoof = Color.Lerp(TownFarRoof, MidRoofDark, 0.6f) * (0.90f * k);
        Color softRoofLit = Color.Lerp(MidRoofBody, FarWarpEdge, tl.Chaos * 0.45f) * (0.76f * k);

        for (int i = 0; i < cOff.Length; i++)
        {
            float bx = s.Center.X + cOff[i];
            float by = SampleGroundY(s, bx);
            float bw = cW[i];
            float bh = cH[i];

            // Soft-outlined gothic merchant hall behind the bridge
            RectWorld(b, bx - bw * 0.5f, by - bh, bw, bh, softBody);
            RectWorld(b, bx - bw * 0.42f, by - bh + 4f, bw * 0.62f, bh - 4f, softMid);
            // Subtle cornice line
            RectWorld(b, bx - bw * 0.5f - 2f, by - bh, bw + 4f, 2f, softRim);

            // Stepped pitched roof or crow-stepped Flemish gable
            int roofTiers = i == 1 ? 4 : 5;
            for (int t = 0; t < roofTiers; t++)
            {
                float frac = t / (float)Math.Max(1, roofTiers - 1);
                float rw = Snap2(MathHelper.Lerp(bw + 6f, 14f, frac));
                float ry = by - bh - (t + 1) * 5f;
                RectWorld(b, bx - rw * 0.5f, ry, rw, 5f, softRoof);
                RectWorld(b, bx + rw * 0.14f, ry, Math.Max(4f, rw * 0.34f), 3f, softRoofLit);
            }

            // Small chimney + wisp of smoke on outer center townhouses
            if (i != 1)
            {
                float chX = bx + (i == 0 ? -18f : 20f);
                float chTop = by - bh - roofTiers * 5f - 10f;
                RectWorld(b, chX - 4f, chTop, 8f, 16f, softBody);
                RectWorld(b, chX - 5f, chTop, 10f, 2f, softRim);
                if (!reduced)
                    DrawPixelSmokePlume(b, chX, chTop - 2f, 28f, -10f, tl.Time, 2, 80 + i * 13, tl.Chaos, k * 0.62f);
            }

            // Arched recessed windows with warm amber interior glow (extinguish cleanly in Omen 260..415)
            float order = 0.42f + i * 0.14f;
            for (int wIdx = -1; wIdx <= 1; wIdx += 2)
            {
                float wx = bx + wIdx * (bw * 0.22f);
                float wy = by - bh + 22f;
                float lit = EvaluateLampLight(in tl, order + (wIdx > 0 ? 0.05f : 0f), 110 + i * 17 + wIdx * 5);
                DrawGothicArchedWindow(b, wx, wy, 8f, 14f, lit, tl.Time, 110 + i * 17 + wIdx,
                    InkDark * (0.72f * k), softRim, tl.Chaos, k * 0.90f, subtleFar: true);
            }

            // Recessed crimson/ochre market awning tucked just above the bridge parapet during calm Omen
            if (tl.BridgeBreak < 0.7f)
            {
                float awAlpha = (1f - tl.BridgeBreak * 0.65f) * 0.78f * k;
                Color awCol = (i == 1 ? ClothDark : TimberMid) * awAlpha;
                RectWorld(b, bx - bw * 0.34f, by - 26f, bw * 0.68f, 6f, awCol);
            }

            // Subtle flickering ruin fireglow behind broken center eaves during Chaos!
            if (tl.Chaos > 0.58f && tl.BridgeBreak > 0.5f && i != 1)
            {
                float fireStr = SmoothStep(0.58f, 0.92f, tl.Chaos) * 0.72f;
                DrawPixelFireTongue(b, bx + (i == 0 ? 12f : -14f), by - bh + 2f, 12f, 14f,
                    tl.Time, 150 + i * 29, fireStr, k);
            }
        }

        // ---------------------------------------------------------------------
        // C. Right Foundry Annex & Elevated Iron Flue Skybridge (s.Right + 62 .. +178)
        // ---------------------------------------------------------------------
        float annexX = s.Right.X + 118f;
        float annexY = SampleGroundY(s, annexX);
        float axW = 92f;
        float axH = 74f;

        // Brick-and-stone foundry annex body
        RectWorld(b, annexX - axW * 0.5f - 2f, annexY - axH, axW + 4f, axH, ink);
        RectWorld(b, annexX - axW * 0.5f, annexY - axH, axW, axH, mDark);
        RectWorld(b, annexX - axW * 0.44f, annexY - axH + 4f, axW * 0.74f, axH - 4f, mBody);
        DrawQuoinEdge(b, annexX - axW * 0.5f, annexY - axH + 4f, axH - 6f, false, mDark, mBody, mLight);
        DrawQuoinEdge(b, annexX + axW * 0.5f, annexY - axH + 4f, axH - 6f, true, mDark, mBody, mLight);

        // Tall iron-banded annex smokestack
        float stackX = annexX + 24f;
        float stackTop = annexY - 144f;
        RectWorld(b, stackX - 10f, stackTop, 20f, 76f, ink);
        RectWorld(b, stackX - 8f, stackTop + 2f, 16f, 72f, BrickDark * (0.94f * k));
        RectWorld(b, stackX - 4f, stackTop + 2f, 8f, 72f, BrickMid * (0.90f * k));
        for (float ry = stackTop + 14f; ry < annexY - 78f; ry += 18f)
            RectWorld(b, stackX - 10f, ry, 20f, 2f, IronMid * (0.9f * k));
        RectWorld(b, stackX - 12f, stackTop - 2f, 24f, 4f, IronLight * (0.85f * k));
        DrawPixelSmokePlume(b, stackX, stackTop - 4f, 52f, -18f, tl.Time, reduced ? 3 : 5, 211, tl.Chaos, k * 0.85f);

        // Pitched slate annex roof
        DrawShingledRoof(b, annexX - 4f, annexY - axH, axW + 6f, 22f, 5, 6f,
            ink, rDark, rBody, rLight, IronMid * (0.82f * k), drawRidgeCrest: true);

        // Glowing arched foundry kiln vent at base of annex
        float kilnLit = Math.Max(tl.SanctuaryLamp * 0.82f, tl.Chaos * 0.45f * (tl.IsLost ? 0f : 1f));
        DrawGothicArchedWindow(b, annexX - 16f, annexY - 12f, 16f, 22f, kilnLit, tl.Time, 223, ink, mLight, tl.Chaos, k);
        // Upper narrow arched clerestory window
        float annexWin = EvaluateLampLight(in tl, 0.86f, 229);
        DrawGothicArchedWindow(b, annexX + 18f, annexY - 46f, 10f, 16f, annexWin, tl.Time, 229, ink, mLight, tl.Chaos, k);

        // Elevated Riveted Iron Flue-Pipe & Inspection Catwalk Bridge (烟囱连桥)
        // spans from Forge Workshop chimney (s.Right.X + 46) across to Annex stack (stackX - 10)!
        float pipeL = s.Right.X + 46f;
        float pipeR = stackX - 8f;
        float pipeY = Math.Min(s.Right.Y - 104f, annexY - 96f);
        if (pipeR > pipeL + 8f)
        {
            // Upper riveted steam flue conduit
            RectWorld(b, pipeL, pipeY - 10f, pipeR - pipeL, 8f, ink);
            RectWorld(b, pipeL, pipeY - 8f, pipeR - pipeL, 4f, IronMid * (0.9f * k));
            RectWorld(b, pipeL, pipeY - 8f, pipeR - pipeL, 2f, IronLight * (0.78f * k));
            // Lower iron lattice catwalk with vertical struts
            RectWorld(b, pipeL, pipeY + 4f, pipeR - pipeL, 4f, ink);
            RectWorld(b, pipeL, pipeY + 4f, pipeR - pipeL, 2f, IronMid * (0.85f * k));
            for (float px = pipeL + 8f; px < pipeR - 4f; px += 14f)
                RectWorld(b, px, pipeY - 4f, 2f, 8f, IronDark * (0.9f * k));
        }
    }

    // =========================================================================
    // Layer 3 (Near-Mid Framing & Lively Frontier Town Details)
    // Ornate Gothic Streetlamps (zero square glare!), Pennant Bunting, Crates,
    // Barrels, Noticeboard, Bollards & Localized Ruin Fire Tongues
    // =========================================================================
    private static void DrawLivelyTownProps(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        float k = tl.Fade;
        bool reduced = BattleEffects.Reduced;
        Color ink = InkDark * k;
        Color iDark = IronDark * k;
        Color iMid = IronMid * k;
        Color iLight = Color.Lerp(IronLight, WarpBright, tl.Chaos * 0.38f) * k;
        if (tl.BreachFlinch > 0.05f) iLight = Color.Lerp(iLight, BreachCyan * k, tl.BreachFlinch * 0.65f);

        // ---------------------------------------------------------------------
        // A. Festive Frontier Town Pennant Bunting (strung gently between poles)
        //    Warm crimson-and-gold flags in calm Omen; snaps & chars after strike!
        // ---------------------------------------------------------------------
        DrawPennantLine(b,
            new Vector2(s.Left.X + 34f, s.Left.Y - 68f),
            new Vector2(s.Center.X - 146f, SampleGroundY(s, s.Center.X - 146f) - 70f),
            tl.TowerBreak, tl.Time, 31, k);
        DrawPennantLine(b,
            new Vector2(s.Center.X + 146f, SampleGroundY(s, s.Center.X + 146f) - 70f),
            new Vector2(s.Right.X - 66f, s.Right.Y - 62f),
            tl.BridgeBreak * 0.65f, tl.Time, 47, k);

        // ---------------------------------------------------------------------
        // B. 5 Ornate Gothic Streetlamps (Terrain-Anchored, Crisp Pixel Light Pools!)
        // ---------------------------------------------------------------------
        Span<Vector2> posts = stackalloc Vector2[5];
        float lp0X = s.Left.X - 82f;
        float lp1X = s.Left.X + 74f;
        float lp2X = s.Center.X - 146f;
        float lp3X = s.Center.X + 146f;
        float lp4X = s.Right.X - 84f;

        posts[0] = new Vector2(lp0X, SampleGroundY(s, lp0X));
        posts[1] = new Vector2(lp1X, SampleGroundY(s, lp1X));
        posts[2] = new Vector2(lp2X, SampleGroundY(s, lp2X) - 42f); // atop left bridge pier
        posts[3] = new Vector2(lp3X, SampleGroundY(s, lp3X) - 42f); // atop right bridge pier
        posts[4] = new Vector2(lp4X, SampleGroundY(s, lp4X));

        ReadOnlySpan<float> orders = stackalloc float[] { 0.04f, 0.26f, 0.48f, 0.70f, 0.92f };
        ReadOnlySpan<float> poleHeights = stackalloc float[] { 60f, 60f, 36f, 36f, 60f };

        for (int i = 0; i < posts.Length; i++)
        {
            Vector2 p = posts[i];
            float h = poleHeights[i];
            float lit = EvaluateLampLight(in tl, orders[i], i * 31 + 7);
            float groundY = (i == 2 || i == 3) ? p.Y + 42f : p.Y;

            // Courtyard lamp 1 tilts sharply after the bell tower breaks
            float lean = (i == 1 && tl.TowerBreak > 0.30f) ? 10f * tl.TowerBreak : 0f;
            Vector2 top = new(p.X + lean, p.Y - h);

            // Molded cast-iron plinth & tapered post
            if (i != 2 && i != 3)
            {
                RectWorld(b, p.X - 6f, p.Y - 4f, 12f, 4f, ink);
                RectWorld(b, p.X - 4f, p.Y - 10f, 8f, 8f, ink);
                RectWorld(b, p.X - 2f, p.Y - 8f, 4f, 6f, iMid);
            }
            SteppedBarWorld(b, p - new Vector2(0f, 6f), top, 4f, ink, 10);
            SteppedBarWorld(b, p - new Vector2(0f, 6f), top, 2f, iDark, 10);
            // Mid decorative collar ring
            Vector2 midCollar = Vector2.Lerp(p, top, 0.58f);
            BoxWorld(b, midCollar.X, midCollar.Y, 6f, 2f, iLight);

            // Curved scrolled iron bracket arm
            float armDir = (i < 2) ? 1f : -1f;
            Vector2 head = top + new Vector2(armDir * 12f, 4f);
            RectWorld(b, Math.Min(top.X, head.X), top.Y - 2f, 14f, 4f, ink);
            RectWorld(b, Math.Min(top.X, head.X) + 1f, top.Y - 1f, 12f, 2f, iMid);
            // Tiny scroll strut under bracket
            BoxWorld(b, top.X + armDir * 4f, top.Y + 4f, 4f, 4f, iDark);

            // Gabled gothic lantern cage + finial spike
            RectWorld(b, head.X - 2f, head.Y - 8f, 4f, 4f, ink);
            RectWorld(b, head.X - 1f, head.Y - 7f, 2f, 2f, iLight);
            RectWorld(b, head.X - 7f, head.Y - 4f, 14f, 4f, ink);
            RectWorld(b, head.X - 5f, head.Y - 2f, 10f, 2f, iMid);
            RectWorld(b, head.X - 5f, head.Y, 10f, 10f, ink);
            RectWorld(b, head.X - 3f, head.Y + 10f, 6f, 2f, iDark);

            if (lit > 0.04f)
            {
                float flick = 0.92f + 0.08f * MathF.Sin(tl.Time * 0.21f + i * 2.7f);
                float lum = lit * flick * k;

                // Stepped octagonal pixel-art warm lantern halo (ZERO harsh translucent square!)
                DrawPixelGlowOctagon(b, head.X, head.Y + 4f, 16f, LampAmberDeep, LampAmberMid, 0.28f * lum);

                // Warm lantern glass + glowing flame filament
                RectWorld(b, head.X - 3f, head.Y, 6f, 8f, Color.Lerp(LampAmberDeep, LampAmberMid, lit) * lum);
                RectWorld(b, head.X - 1f, head.Y + 2f, 2f, 4f, LampAmberHot * lum);

                // Delicate warm pixel-art light flecks along the stone cobble seam underneath
                RectWorld(b, head.X - 12f, groundY - 2f, 24f, 2f, AdditiveColor(LampAmberMid, 0.22f * lum));
                RectWorld(b, head.X - 6f, groundY - 2f, 12f, 2f, AdditiveColor(LampAmberHot, 0.18f * lum));

                // Tiny fluttering pixel moth / warm dust mote orbiting lit lanterns during calm Omen!
                if (!reduced && tl.Chaos < 0.35f)
                {
                    float ang = tl.Time * 0.09f + i * 2.1f;
                    float mx = head.X + MathF.Cos(ang) * 9f;
                    float my = head.Y + 4f + MathF.Sin(ang * 1.6f) * 6f;
                    BoxWorld(b, mx, my, 2f, 2f, LampAmberHot * (0.78f * lum));
                }
            }
            else
            {
                // Dark extinguished lantern glass with cool iron glint
                RectWorld(b, head.X - 3f, head.Y, 6f, 8f, StoneDark * (0.72f * k));
                BoxWorld(b, head.X + 1f, head.Y + 2f, 2f, 2f, StoneLight * (0.35f * k));
            }
        }

        // ---------------------------------------------------------------------
        // C. Grounded Frontier Town Props (Crates, Barrels, Noticeboard, Bollards)
        //    Placed cleanly at outer wings so the center combat lane stays wide open!
        // ---------------------------------------------------------------------
        // Left guildhall stacked barrel & crate cluster
        DrawCrateAndBarrelCluster(b, s.Left.X - 58f, SampleGroundY(s, s.Left.X - 58f), tl.TowerBreak * 0.5f, k);

        // Wooden Town Noticeboard / Imperial Proclamation Post near left bridge approach
        float boardX = s.Center.X - 178f;
        float boardY = SampleGroundY(s, boardX);
        DrawTownNoticeboard(b, boardX, boardY, tl.BridgeBreak, tl.Time, k);

        // Right forge wing stacked supply crates & iron-banded water barrel
        DrawCrateAndBarrelCluster(b, s.Right.X - 102f, SampleGroundY(s, s.Right.X - 102f), tl.BridgeBreak * 0.25f, k);

        // 4 Grounded Imperial Iron Road Bollards flanking the outer wings
        ReadOnlySpan<float> bollardXs = stackalloc float[]
        {
            s.Left.X - 118f,
            s.Center.X - 196f,
            s.Center.X + 186f,
            s.Right.X + 74f
        };
        for (int i = 0; i < bollardXs.Length; i++)
        {
            float bx = bollardXs[i];
            float by = SampleGroundY(s, bx);
            RectWorld(b, bx - 5f, by - 16f, 10f, 16f, ink);
            RectWorld(b, bx - 3f, by - 14f, 6f, 14f, iDark);
            RectWorld(b, bx - 5f, by - 18f, 10f, 4f, ink);
            RectWorld(b, bx - 3f, by - 16f, 6f, 2f, iLight);
            BoxWorld(b, bx, by - 10f, 4f, 2f, BrassDark * (0.85f * k));
        }

        // ---------------------------------------------------------------------
        // D. Brief Grazing Impact Debris Streaks (Outer Flanks Only, Never Over Player)
        // ---------------------------------------------------------------------
        bool impactActive = (!reduced) && (
            tl.FirstStrike > 0.22f ||
            (tl.BellFlight >= 0.99f && tl.BellImpactAge < 24f && !tl.IsRewinding) ||
            tl.CombatBeam > 0.35f ||
            tl.BreachFlinch > 0.35f);
        if (!impactActive) return;

        for (int i = 0; i < 4; i++)
        {
            float side = (i & 1) == 0 ? -1f : 1f;
            float cyc = (tl.Time * 0.12f + i * 0.27f) % 1f;
            float fx = s.Center.X + side * (170f + cyc * 140f);
            float fy = s.Center.Y - 42f - (i / 2) * 58f + cyc * 30f;
            float a = MathF.Sin(cyc * MathHelper.Pi) * 0.72f * k;
            Color c = tl.BreachFlinch > 0.35f ? BreachCyan : (i % 2 == 0 ? StoneLight : EmberHot);
            RectWorld(b, fx, fy, 10f, 4f, InkDark * (0.65f * a));
            RectWorld(b, fx + 2f, fy + 1f, 6f, 2f, c * a);
        }
    }

    private static void DrawPennantLine(
        SpriteBatch b, Vector2 a, Vector2 c, float breakProgress, float time, int seed, float k)
    {
        float span = Vector2.Distance(a, c);
        if (span < 32f) return;

        Color cord = IronDark * (0.85f * k);
        Color flagA = Color.Lerp(ClothMid, SmokeDark, breakProgress * 0.75f) * (0.92f * k);
        Color flagB = Color.Lerp(BrassMid, EmberRed, breakProgress * 0.65f) * (0.90f * k);

        const int segs = 7;
        for (int i = 0; i < segs; i++)
        {
            // When broken, middle pennants snap away leaving tattered drooping ends!
            if (breakProgress > 0.35f && i >= 2 && i <= segs - 3) continue;

            float u0 = i / (float)segs;
            float u1 = (i + 1) / (float)segs;
            float droop0 = MathF.Sin(u0 * MathHelper.Pi) * 14f + (breakProgress > 0.35f ? u0 * 14f * breakProgress : 0f);
            float droop1 = MathF.Sin(u1 * MathHelper.Pi) * 14f + (breakProgress > 0.35f ? u1 * 14f * breakProgress : 0f);
            float breeze = MathF.Sin(time * 0.08f + seed + i * 0.9f) * 2.5f;

            Vector2 p0 = Vector2.Lerp(a, c, u0) + new Vector2(0f, droop0 + breeze * 0.5f);
            Vector2 p1 = Vector2.Lerp(a, c, u1) + new Vector2(0f, droop1 + breeze * 0.5f);
            SteppedBarWorld(b, p0, p1, 2f, cord, 5);

            // Hanging triangular pixel pennant flag
            Vector2 mid = (p0 + p1) * 0.5f;
            float flutter = Snap2(MathF.Sin(time * 0.13f + seed + i * 1.4f) * 2f);
            Color fc = (i & 1) == 0 ? flagA : flagB;
            RectWorld(b, mid.X - 3f, mid.Y + 2f, 6f, 4f, fc);
            RectWorld(b, mid.X - 1f + flutter * 0.5f, mid.Y + 6f, 2f, 4f, fc);
        }
    }

    private static void DrawCrateAndBarrelCluster(SpriteBatch b, float x, float groundY, float damage, float k)
    {
        Color ink = InkDark * k;
        Color tDark = TimberDark * k;
        Color tMid = TimberMid * k;
        Color tLight = TimberLight * k;
        Color iron = IronMid * k;

        // Wooden supply crate (16x14)
        RectWorld(b, x - 16f, groundY - 14f, 16f, 14f, ink);
        RectWorld(b, x - 14f, groundY - 12f, 12f, 10f, tMid);
        RectWorld(b, x - 14f, groundY - 12f, 12f, 2f, tLight);
        SteppedBarWorld(b, new Vector2(x - 14f, groundY - 12f), new Vector2(x - 4f, groundY - 4f), 2f, tDark, 5);

        // Iron-banded oak barrel next to crate (12x16, tips slightly when damaged!)
        float tiltX = damage > 0.2f ? 4f * damage : 0f;
        RectWorld(b, x + 2f + tiltX, groundY - 16f, 12f, 16f, ink);
        RectWorld(b, x + 4f + tiltX, groundY - 14f, 8f, 12f, tDark);
        RectWorld(b, x + 6f + tiltX, groundY - 14f, 4f, 12f, tMid);
        RectWorld(b, x + 4f + tiltX, groundY - 12f, 8f, 2f, iron);
        RectWorld(b, x + 4f + tiltX, groundY - 6f, 8f, 2f, iron);
    }

    private static void DrawTownNoticeboard(SpriteBatch b, float x, float groundY, float damage, float time, float k)
    {
        Color ink = InkDark * k;
        Color tDark = TimberDark * k;
        Color tMid = TimberMid * k;
        float lean = damage > 0.4f ? 4f * damage : 0f;

        // Twin wooden posts + small pitched roof hood
        RectWorld(b, x - 12f, groundY - 30f, 4f, 30f, ink);
        RectWorld(b, x + 8f + lean * 0.5f, groundY - 30f, 4f, 30f, ink);
        RectWorld(b, x - 10f, groundY - 28f, 20f, 14f, ink);
        RectWorld(b, x - 8f, groundY - 26f, 16f, 10f, tDark);
        // Tiny gabled timber hood
        RectWorld(b, x - 14f + lean * 0.3f, groundY - 32f, 28f, 4f, ink);
        RectWorld(b, x - 12f + lean * 0.3f, groundY - 32f, 24f, 2f, tMid);

        // Tiny pinned ivory parchment notices fluttering softly (charred in chaos)
        if (damage < 0.8f)
        {
            float flut = MathF.Sin(time * 0.14f) > 0.4f ? 2f : 0f;
            Color paper = Color.Lerp(DialIvoryBody, SmokeMid, damage) * (0.92f * k);
            RectWorld(b, x - 6f, groundY - 24f, 4f, 6f, paper);
            RectWorld(b, x + 2f, groundY - 24f + flut * 0.5f, 4f, 4f, paper);
        }
    }
}
