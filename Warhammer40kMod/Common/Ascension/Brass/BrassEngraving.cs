using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Runtime-baked, Terraria-native logical-pixel sprite library for the Brass Domain:
/// - Towering Winged Bronze War-Engine (sky colossus behind the eclipsed red sun):
///   asymmetrical jagged bronze wings, huge layered segmented crown, hornlike oxidized
///   verdigris bell spires, fluted pauldrons &amp; ornate gold-edged chest grille, articulated
///   arms/gauntlets, and tapered mighty executioner sword.
/// - Foreground BrassAvatar boss ("Crucible of Brass"):
///   crested bronze war-helm, dorsal furnace wing-pack, fluted cuirass &amp; rib-grille torso,
///   armored legs &amp; battle-tasset, articulated armored limbs, bearded war-cleaver, and flanged
///   crucible war-maul.
///
/// Built once on the client draw thread on first use, upsampled via nearest-neighbor so pixels
/// stay crisp even under bilinear sky passes, with zero per-frame allocations, zero external
/// files, strict Main.dedServ safety, and guaranteed disposal via <see cref="Release"/>.
/// </summary>
internal static class BrassEngraving
{
    internal readonly struct SpritePair
    {
        public readonly Texture2D Albedo;
        public readonly Texture2D Glow;
        public readonly int LogicalW;
        public readonly int LogicalH;
        public readonly int BakeScale;

        public SpritePair(Texture2D albedo, Texture2D glow, int w, int h, int scale)
        {
            Albedo = albedo;
            Glow = glow;
            LogicalW = w;
            LogicalH = h;
            BakeScale = scale;
        }

        public bool Valid => Albedo != null && !Albedo.IsDisposed && Glow != null && !Glow.IsDisposed;
        public Vector2 Pivot(float lx, float ly) => new(lx * BakeScale, ly * BakeScale);
    }

    // Tight 3-4 tone Terraria-native palette ramps + oxidized verdigris patina & hot molten accent
    internal static readonly Color Ink = new(15, 9, 14);
    internal static readonly Color Void = new(8, 4, 9);

    internal static readonly Color IronDeep = new(34, 24, 30);
    internal static readonly Color IronMid = new(64, 50, 58);
    internal static readonly Color IronLight = new(104, 88, 98);
    internal static readonly Color IronRim = new(148, 134, 144);

    internal static readonly Color BronzeDeep = new(74, 40, 18);
    internal static readonly Color BronzeMid = new(138, 80, 30);
    internal static readonly Color BronzeLight = new(200, 136, 52);
    internal static readonly Color GoldTrim = new(244, 200, 94);

    internal static readonly Color PatinaDeep = new(30, 68, 62);
    internal static readonly Color PatinaMid = new(56, 118, 104);
    internal static readonly Color PatinaLight = new(106, 178, 156);

    internal static readonly Color CrimsonDeep = new(72, 12, 18);
    internal static readonly Color CrimsonMid = new(148, 22, 28);
    internal static readonly Color CrimsonHot = new(220, 48, 36);

    internal static readonly Color EmberOrange = new(248, 124, 32);
    internal static readonly Color MoltenGold = new(255, 218, 98);
    internal static readonly Color WhiteHot = new(255, 250, 224);

    // Sky War-Engine cached sprites (baked at 2x nearest-neighbor)
    internal static SpritePair SkyWingLeft;
    internal static SpritePair SkyWingRight;
    internal static SpritePair SkyCrown;
    internal static SpritePair SkySpireLeft;
    internal static SpritePair SkySpireRight;
    internal static SpritePair SkyTorso;
    internal static SpritePair SkyUpperArm;
    internal static SpritePair SkyElbow;
    internal static SpritePair SkyGauntlet;
    internal static SpritePair SkySword;

    // Foreground BrassAvatar cached sprites (baked at 2x -> exact 2 screen px per logical texel at 1x zoom)
    internal static SpritePair AvatarBackPack;
    internal static SpritePair AvatarTorso;
    internal static SpritePair AvatarHelm;
    internal static SpritePair AvatarLeg;
    internal static SpritePair AvatarTasset;
    internal static SpritePair AvatarUpperArm;
    internal static SpritePair AvatarForearm;
    internal static SpritePair AvatarCleaver;
    internal static SpritePair AvatarMaul;

    private static bool _loaded;

    internal static bool EnsureLoaded()
    {
        if (Main.dedServ) return false;
        if (_loaded && SkyTorso.Valid && AvatarTorso.Valid && SkySword.Valid && AvatarCleaver.Valid)
            return true;

        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed) return false;

        Release();

        SkyWingLeft = BuildSkyWing(gd, isRight: false);
        SkyWingRight = BuildSkyWing(gd, isRight: true);
        SkyCrown = BuildSkyCrown(gd);
        SkySpireLeft = BuildSkyBellSpire(gd, isRight: false);
        SkySpireRight = BuildSkyBellSpire(gd, isRight: true);
        SkyTorso = BuildSkyTorso(gd);
        SkyUpperArm = BuildSkyUpperArm(gd);
        SkyElbow = BuildSkyElbow(gd);
        SkyGauntlet = BuildSkyGauntlet(gd);
        SkySword = BuildSkySword(gd);

        AvatarBackPack = BuildAvatarBackPack(gd);
        AvatarTorso = BuildAvatarTorso(gd);
        AvatarHelm = BuildAvatarHelm(gd);
        AvatarLeg = BuildAvatarLeg(gd);
        AvatarTasset = BuildAvatarTasset(gd);
        AvatarUpperArm = BuildAvatarUpperArm(gd);
        AvatarForearm = BuildAvatarForearm(gd);
        AvatarCleaver = BuildAvatarCleaver(gd);
        AvatarMaul = BuildAvatarMaul(gd);

        _loaded = true;
        return true;
    }

    internal static void Release()
    {
        _loaded = false;
        var pairs = new[]
        {
            SkyWingLeft, SkyWingRight, SkyCrown, SkySpireLeft, SkySpireRight,
            SkyTorso, SkyUpperArm, SkyElbow, SkyGauntlet, SkySword,
            AvatarBackPack, AvatarTorso, AvatarHelm, AvatarLeg, AvatarTasset,
            AvatarUpperArm, AvatarForearm, AvatarCleaver, AvatarMaul
        };

        SkyWingLeft = SkyWingRight = SkyCrown = SkySpireLeft = SkySpireRight = default;
        SkyTorso = SkyUpperArm = SkyElbow = SkyGauntlet = SkySword = default;
        AvatarBackPack = AvatarTorso = AvatarHelm = AvatarLeg = AvatarTasset = default;
        AvatarUpperArm = AvatarForearm = AvatarCleaver = AvatarMaul = default;

        if (Main.dedServ) return;

        bool any = false;
        for (int i = 0; i < pairs.Length; i++)
        {
            if (pairs[i].Albedo != null || pairs[i].Glow != null)
            {
                any = true;
                break;
            }
        }
        if (!any) return;

        Main.QueueMainThreadAction(() =>
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                if (pairs[i].Albedo is { IsDisposed: false } a) a.Dispose();
                if (pairs[i].Glow is { IsDisposed: false } g) g.Dispose();
            }
        });
    }

    // =========================================================================
    // Compact Logical-Pixel Canvas (Scanline Polygons, Spans, Glow, Keyline)
    // =========================================================================
    private sealed class PixelCanvas
    {
        public readonly int W;
        public readonly int H;
        private readonly Color[] _albedo;
        private readonly Color[] _glow;

        public PixelCanvas(int w, int h)
        {
            W = w;
            H = h;
            _albedo = new Color[w * h];
            _glow = new Color[w * h];
        }

        public void Px(int x, int y, Color c)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            int idx = y * W + x;
            _albedo[idx] = c;
            _glow[idx] = Color.Transparent;
        }

        public void Erase(int x, int y)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            int idx = y * W + x;
            _albedo[idx] = Color.Transparent;
            _glow[idx] = Color.Transparent;
        }

        public void GlowPx(int x, int y, Color baseCol, Color glowCol)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            int idx = y * W + x;
            _albedo[idx] = baseCol;
            _glow[idx] = glowCol;
        }

        public void Span(int x, int y, int width, Color c)
        {
            if ((uint)y >= (uint)H || width <= 0) return;
            int x0 = Math.Max(0, x);
            int x1 = Math.Min(W, x + width);
            int row = y * W;
            for (int xx = x0; xx < x1; xx++)
            {
                _albedo[row + xx] = c;
                _glow[row + xx] = Color.Transparent;
            }
        }

        public void GlowSpan(int x, int y, int width, Color baseCol, Color glowCol)
        {
            if ((uint)y >= (uint)H || width <= 0) return;
            int x0 = Math.Max(0, x);
            int x1 = Math.Min(W, x + width);
            int row = y * W;
            for (int xx = x0; xx < x1; xx++)
            {
                _albedo[row + xx] = baseCol;
                _glow[row + xx] = glowCol;
            }
        }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            int y0 = Math.Max(0, y);
            int y1 = Math.Min(H, y + h);
            for (int yy = y0; yy < y1; yy++)
                Span(x, yy, w, c);
        }

        public void GlowRect(int x, int y, int w, int h, Color baseCol, Color glowCol)
        {
            int y0 = Math.Max(0, y);
            int y1 = Math.Min(H, y + h);
            for (int yy = y0; yy < y1; yy++)
                GlowSpan(x, yy, w, baseCol, glowCol);
        }

        public void EraseRect(int x, int y, int w, int h)
        {
            int y0 = Math.Max(0, y);
            int y1 = Math.Min(H, y + h);
            int x0 = Math.Max(0, x);
            int x1 = Math.Min(W, x + w);
            for (int yy = y0; yy < y1; yy++)
            {
                int row = yy * W;
                for (int xx = x0; xx < x1; xx++)
                {
                    _albedo[row + xx] = Color.Transparent;
                    _glow[row + xx] = Color.Transparent;
                }
            }
        }

        public void Poly(Color c, params int[] xy)
        {
            FillPoly(c, Color.Transparent, isGlow: false, xy);
        }

        public void GlowPoly(Color baseCol, Color glowCol, params int[] xy)
        {
            FillPoly(baseCol, glowCol, isGlow: true, xy);
        }

        public void PolyMirrorX(Color c, int axis2, params int[] xy)
        {
            Poly(c, xy);
            int[] mir = new int[xy.Length];
            for (int i = 0; i < xy.Length; i += 2)
            {
                mir[i] = axis2 - xy[i];
                mir[i + 1] = xy[i + 1];
            }
            Poly(c, mir);
        }

        private void FillPoly(Color c, Color glow, bool isGlow, int[] xy)
        {
            int n = xy.Length / 2;
            if (n < 3) return;
            int top = H, bot = -1;
            for (int i = 1; i < xy.Length; i += 2)
            {
                if (xy[i] < top) top = xy[i];
                if (xy[i] > bot) bot = xy[i];
            }
            top = Math.Max(0, top);
            bot = Math.Min(H, bot);

            Span<float> hits = n <= 64 ? stackalloc float[n] : new float[n];
            for (int y = top; y < bot; y++)
            {
                int count = 0;
                float sy = y + 0.5f;
                for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                {
                    int ay = xy[i + 1], by = xy[j + 1];
                    if ((ay <= y) == (by <= y)) continue;
                    float x = xy[i] + (xy[j] - xy[i]) * ((sy - ay) / (by - ay));
                    int at = count++;
                    while (at > 0 && hits[at - 1] > x)
                    {
                        hits[at] = hits[at - 1];
                        at--;
                    }
                    hits[at] = x;
                }
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int x0 = (int)MathF.Round(hits[i]);
                    int x1 = (int)MathF.Round(hits[i + 1]);
                    if (isGlow) GlowSpan(x0, y, x1 - x0, c, glow);
                    else Span(x0, y, x1 - x0, c);
                }
            }
        }

        public void Line(int x0, int y0, int x1, int y1, int thick, Color c)
        {
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            if (steps == 0)
            {
                Rect(x0 - thick / 2, y0 - thick / 2, thick, thick, c);
                return;
            }
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(MathHelper.Lerp(x0, x1, t));
                int y = (int)MathF.Round(MathHelper.Lerp(y0, y1, t));
                Rect(x - thick / 2, y - thick / 2, thick, thick, c);
            }
        }

        public void GlowLine(int x0, int y0, int x1, int y1, int thick, Color baseCol, Color glowCol)
        {
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            if (steps == 0)
            {
                GlowRect(x0 - thick / 2, y0 - thick / 2, thick, thick, baseCol, glowCol);
                return;
            }
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(MathHelper.Lerp(x0, x1, t));
                int y = (int)MathF.Round(MathHelper.Lerp(y0, y1, t));
                GlowRect(x - thick / 2, y - thick / 2, thick, thick, baseCol, glowCol);
            }
        }

        public void Disc(int cx, int cy, int rx, int ry, Color c)
        {
            if (rx <= 0 || ry <= 0) return;
            for (int dy = -ry; dy <= ry; dy++)
            {
                float ny = dy / (float)ry;
                float rem = 1f - ny * ny;
                if (rem < 0f) continue;
                int hw = (int)MathF.Round(rx * MathF.Sqrt(rem));
                Span(cx - hw, cy + dy, hw * 2 + 1, c);
            }
        }

        /// <summary>
        /// Adds a crisp 1-logical-pixel obsidian keyline around every opaque cluster
        /// so the silhouette reads cleanly against crimson eclipses, night skies, and daytime terrain.
        /// </summary>
        public void ApplyKeyline(Color ink)
        {
            bool[] solid = new bool[W * H];
            for (int i = 0; i < solid.Length; i++)
                solid[i] = _albedo[i].A > 0;

            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                for (int x = 0; x < W; x++)
                {
                    if (solid[row + x]) continue;
                    bool adj =
                        (x > 0 && solid[row + x - 1]) ||
                        (x + 1 < W && solid[row + x + 1]) ||
                        (y > 0 && solid[row - W + x]) ||
                        (y + 1 < H && solid[row + W + x]);
                    if (adj)
                        _albedo[row + x] = ink;
                }
            }
        }

        public void FlipHorizontal()
        {
            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                for (int x = 0; x < W / 2; x++)
                {
                    int opp = W - 1 - x;
                    (_albedo[row + x], _albedo[row + opp]) = (_albedo[row + opp], _albedo[row + x]);
                    (_glow[row + x], _glow[row + opp]) = (_glow[row + opp], _glow[row + x]);
                }
            }
        }

        public SpritePair Bake(GraphicsDevice gd, int scale)
        {
            Texture2D albedoTex = Upload(gd, _albedo, scale);
            Texture2D glowTex = Upload(gd, _glow, scale);
            return new SpritePair(albedoTex, glowTex, W, H, scale);
        }

        private Texture2D Upload(GraphicsDevice gd, Color[] src, int scale)
        {
            int bw = W * scale;
            int bh = H * scale;
            var big = new Color[bw * bh];
            for (int y = 0; y < bh; y++)
            {
                int sy = (y / scale) * W;
                int dy = y * bw;
                for (int x = 0; x < bw; x++)
                    big[dy + x] = src[sy + (x / scale)];
            }
            var tex = new Texture2D(gd, bw, bh);
            tex.SetData(big);
            return tex;
        }
    }

    // =========================================================================
    // I. SKY WAR-ENGINE SPRITES (Behind the Eclipsed Red Sun)
    // =========================================================================

    /// <summary>
    /// Sweeping, asymmetrical jagged stepped bronze-and-iron mechanical war-pinion.
    /// Built with root on the right (for Left Wing) and mirrored + bespoke asymmetrical
    /// battle-notches, cracked vanes &amp; hanging spurs for Right Wing.
    /// </summary>
    private static SpritePair BuildSkyWing(GraphicsDevice gd, bool isRight)
    {
        const int W = 152, H = 96;
        var c = new PixelCanvas(W, H);

        // 1. Lower dark-iron secondary pinion feathers (stepped jagged fan)
        for (int i = 0; i < 6; i++)
        {
            int rx = 128 - i * 16;
            int ry = 44 + i * 2;
            int tipX = Math.Max(4, rx - 34 - (i % 2) * 8);
            int tipY = 88 - i * 7 + (i == 2 ? 4 : 0);
            c.Poly(Ink, rx + 2, ry - 4, tipX - 1, tipY + 2, tipX + 7, tipY - 3, rx + 6, ry + 7);
            c.Poly(IronDeep, rx + 1, ry - 2, tipX + 1, tipY, tipX + 7, tipY - 4, rx + 5, ry + 5);
            c.Poly(IronMid, rx, ry - 2, tipX + 4, tipY - 3, tipX + 7, tipY - 5, rx + 3, ry + 1);
            // Glowing furnace slit nestled between inner pinion vanes
            if (i is 1 or 2 or 3)
                c.GlowLine(rx - 4, ry + 3, tipX + 14, tipY - 12, 1, CrimsonHot, EmberOrange);
        }

        // 2. Mid-tier overlapping cast-bronze blade-feathers (bold 3-tone metallic clusters)
        int[] midTipsX = { 6, 16, 30, 48, 68, 90, 110 };
        int[] midTipsY = { 24, 38, 52, 62, 70, 74, 72 };
        for (int i = 0; i < midTipsX.Length; i++)
        {
            int rootX = 136 - i * 11;
            int rootY = 26 + i * 4;
            int tx = midTipsX[i];
            int ty = midTipsY[i];
            c.Poly(Ink, rootX + 4, rootY - 5, tx - 2, ty, tx + 6, ty + 6, rootX + 6, rootY + 9);
            c.Poly(BronzeDeep, rootX + 3, rootY - 3, tx, ty + 1, tx + 7, ty + 4, rootX + 5, rootY + 7);
            c.Poly(BronzeMid, rootX + 2, rootY - 3, tx + 2, ty, tx + 9, ty + 1, rootX + 3, rootY + 3);
            c.Poly(BronzeLight, rootX + 1, rootY - 3, tx + 5, ty - 1, tx + 11, ty, rootX + 2, rootY);
            // Clustered gold rivet/edge accent on major lead feathers only
            if (i is 0 or 2 or 4)
            {
                c.Line(rootX - 6, rootY - 1, tx + 12, ty + 1, 1, GoldTrim);
            }
        }

        // 3. Sweeping upper gothic wing-spar & jagged stepped crest-arch
        c.Poly(BronzeDeep,
            146, 34, 132, 16, 108, 9, 76, 7, 42, 10, 14, 17, 4, 24,
            16, 26, 46, 22, 82, 23, 114, 29, 138, 44, 146, 46);
        c.Poly(BronzeMid,
            144, 33, 130, 17, 106, 11, 74, 9, 42, 12, 16, 18, 9, 22,
            24, 21, 52, 18, 86, 19, 116, 25, 136, 38);
        c.Poly(BronzeLight,
            142, 31, 128, 17, 104, 11, 72, 10, 44, 12, 20, 17,
            34, 16, 68, 13, 102, 15, 126, 21, 139, 32);
        // Sharp top bevel catchlight
        c.Line(126, 16, 102, 11, 1, GoldTrim);
        c.Line(100, 11, 68, 10, 1, GoldTrim);
        c.Line(66, 10, 38, 13, 1, GoldTrim);

        // 4. Stepped cathedral spire-spurs jutting up from the upper wing knuckle
        c.Poly(IronDeep, 126, 16, 132, 3, 137, 16);
        c.Poly(IronLight, 129, 15, 132, 5, 134, 14);
        c.Poly(BronzeDeep, 98, 11, 104, 2, 109, 11);
        c.Poly(GoldTrim, 102, 10, 104, 4, 106, 10);
        c.Poly(BronzeDeep, 68, 9, 72, 3, 76, 10);
        c.Poly(BronzeLight, 71, 9, 72, 5, 74, 9);

        // 5. Oxidized verdigris patina crusting the wing-root housing & recessed joint sockets
        c.Poly(PatinaDeep, 116, 24, 136, 22, 146, 34, 138, 48, 118, 44, 110, 32);
        c.Poly(PatinaMid, 120, 26, 135, 25, 142, 34, 134, 43, 120, 39);
        c.Poly(PatinaLight, 124, 27, 134, 27, 138, 32, 128, 32);
        // Dark seam rings + clustered gold boss around wing hinge
        c.Disc(134, 36, 7, 7, Ink);
        c.Disc(134, 36, 5, 5, BronzeMid);
        c.Disc(134, 36, 3, 3, GoldTrim);
        c.GlowRect(133, 35, 3, 3, EmberOrange, MoltenGold);

        // 6. Hot furnace exhaust vents tucked along the underside of the wing-spar
        for (int v = 0; v < 4; v++)
        {
            int vx = 104 - v * 20;
            int vy = 22 + (v < 2 ? 0 : 2);
            c.Rect(vx - 1, vy - 1, 9, 5, Ink);
            c.GlowRect(vx, vy, 7, 3, CrimsonHot, EmberOrange);
            c.GlowSpan(vx + 1, vy + 1, 5, EmberOrange, MoltenGold);
        }

        // 7. Bespoke asymmetry: battle-chipped notch on left wing vs extended jagged talon-vane + hanging chains on right wing
        if (!isRight)
        {
            // Carved battle-notch in lead feather + broken inner vane
            c.EraseRect(18, 14, 7, 6);
            c.EraseRect(52, 56, 6, 7);
            // Hanging iron censer chain under mid-wing
            for (int k = 0; k < 5; k++)
            {
                c.Rect(86, 64 + k * 5, 3, 4, k % 2 == 0 ? IronMid : BronzeMid);
            }
            c.Poly(BronzeLight, 84, 88, 88, 86, 91, 90, 87, 93);
        }
        else
        {
            // Flip first, then apply right-wing-only bespoke asymmetrical silhouette flourishes!
            c.FlipHorizontal();
            // Extra jagged upper horn-fin on right wing knuckle
            c.Poly(BronzeDeep, 40, 12, 52, 2, 56, 13);
            c.Poly(BronzeLight, 44, 12, 52, 4, 53, 12);
            c.Px(51, 5, GoldTrim);
            // Cracked hot vent split across outer right pinion
            c.GlowLine(112, 24, 126, 32, 1, EmberOrange, WhiteHot);
            c.EraseRect(128, 36, 5, 5);
        }

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Huge layered segmented cathedral crown framing &amp; overarching the eclipsed red sun.
    /// Three concentric stepped tiers of bronze, charred iron, crimson enamel, oxidized patina,
    /// clustered brow ornament, and asymmetrical spire peaks.
    /// </summary>
    private static SpritePair BuildSkyCrown(GraphicsDevice gd)
    {
        const int W = 152, H = 104;
        var c = new PixelCanvas(W, H);
        int cx = W / 2; // 76

        // 1. Backmost outer segmented sunburst spire-ring (jagged asymmetrical cathedral points)
        int[] spireAngles = { -74, -56, -38, -20, -4, 14, 32, 50, 70 };
        int[] spireLens = { 26, 34, 41, 48, 56, 49, 39, 32, 26 };
        for (int i = 0; i < spireAngles.Length; i++)
        {
            float rad = MathHelper.ToRadians(spireAngles[i] - 90f);
            Vector2 dir = new(MathF.Cos(rad), MathF.Sin(rad));
            Vector2 perp = new(-dir.Y, dir.X);
            int len = spireLens[i];
            Vector2 b0 = new(cx, 82);
            Vector2 pL = b0 + dir * 24f - perp * (i == 4 ? 6.5f : 4.5f);
            Vector2 pR = b0 + dir * 24f + perp * (i == 4 ? 6.5f : 4.5f);
            Vector2 tip = b0 + dir * (24f + len);
            Vector2 midL = b0 + dir * (24f + len * 0.55f) - perp * 2.5f;
            Vector2 midR = b0 + dir * (24f + len * 0.55f) + perp * 2.5f;

            c.Poly(IronDeep,
                (int)pL.X, (int)pL.Y, (int)midL.X, (int)midL.Y, (int)tip.X, (int)tip.Y,
                (int)midR.X, (int)midR.Y, (int)pR.X, (int)pR.Y);
            c.Poly(i % 2 == 0 ? BronzeMid : IronMid,
                (int)(pL.X + perp.X), (int)(pL.Y + perp.Y), (int)tip.X, (int)tip.Y,
                (int)(pR.X - perp.X), (int)(pR.Y - perp.Y));
            // Catchlight ridge along left-top bevel
            c.Line((int)pL.X, (int)pL.Y, (int)tip.X, (int)tip.Y, 1, i == 4 ? GoldTrim : BronzeLight);
            // Notch one spire asymmetrically (index 2)
            if (i == 2)
                c.EraseRect((int)midL.X - 2, (int)midL.Y - 2, 4, 4);
        }

        // 2. Middle segmented gothic arch-halo (hollow center so the Eclipsed Red Sun shines cleanly inside!)
        const int archCy = 86;
        for (int seg = -5; seg <= 5; seg++)
        {
            float a0 = MathHelper.ToRadians(-168f + (seg + 5) * 14.2f);
            float a1 = a0 + MathHelper.ToRadians(12.2f);
            float rIn = 46f + (Math.Abs(seg) % 2) * 2f;
            float rOut = 60f + (seg == 0 ? 5f : Math.Abs(seg) % 2 == 0 ? 3f : 0f);

            int x0 = (int)(cx + MathF.Cos(a0) * rIn);
            int y0 = (int)(archCy + MathF.Sin(a0) * rIn);
            int x1 = (int)(cx + MathF.Cos(a0) * rOut);
            int y1 = (int)(archCy + MathF.Sin(a0) * rOut);
            int x2 = (int)(cx + MathF.Cos(a1) * rOut);
            int y2 = (int)(archCy + MathF.Sin(a1) * rOut);
            int x3 = (int)(cx + MathF.Cos(a1) * rIn);
            int y3 = (int)(archCy + MathF.Sin(a1) * rIn);

            c.Poly(Ink, x0, y0, x1, y1, x2, y2, x3, y3);
            float rM0 = rIn + 2f, rM1 = rOut - 2f;
            int mx0 = (int)(cx + MathF.Cos(a0 + 0.02f) * rM0);
            int my0 = (int)(archCy + MathF.Sin(a0 + 0.02f) * rM0);
            int mx1 = (int)(cx + MathF.Cos(a0 + 0.02f) * rM1);
            int my1 = (int)(archCy + MathF.Sin(a0 + 0.02f) * rM1);
            int mx2 = (int)(cx + MathF.Cos(a1 - 0.02f) * rM1);
            int my2 = (int)(archCy + MathF.Sin(a1 - 0.02f) * rM1);
            int mx3 = (int)(cx + MathF.Cos(a1 - 0.02f) * rM0);
            int my3 = (int)(archCy + MathF.Sin(a1 - 0.02f) * rM0);

            Color fill = Math.Abs(seg) <= 1 ? BronzeMid : (seg % 2 == 0 ? BronzeDeep : IronMid);
            c.Poly(fill, mx0, my0, mx1, my1, mx2, my2, mx3, my3);
            c.Line(mx1, my1, mx2, my2, 1, Math.Abs(seg) <= 2 ? GoldTrim : BronzeLight);

            // Recessed crimson enamel / molten crown-vents on alternating segments
            float am = (a0 + a1) * 0.5f;
            int vx = (int)(cx + MathF.Cos(am) * ((rIn + rOut) * 0.5f));
            int vy = (int)(archCy + MathF.Sin(am) * ((rIn + rOut) * 0.5f));
            if (Math.Abs(seg) % 2 == 0)
                c.GlowRect(vx - 1, vy - 1, 3, 3, CrimsonHot, EmberOrange);
            else
                c.Rect(vx - 1, vy - 1, 3, 2, PatinaMid);
        }

        // 3. Lower ornate bronze brow-diadem / reliquary crest (sits just under the eclipsed sun's lower arc)
        c.Poly(BronzeDeep,
            cx - 46, 96, cx - 38, 80, cx - 22, 76, cx - 10, 72, cx, 64,
            cx + 10, 72, cx + 22, 76, cx + 38, 80, cx + 46, 96,
            cx + 30, 98, cx + 14, 92, cx, 96, cx - 14, 92, cx - 30, 98);
        c.Poly(BronzeMid,
            cx - 41, 94, cx - 34, 82, cx - 20, 78, cx - 8, 74, cx, 67,
            cx + 8, 74, cx + 20, 78, cx + 34, 82, cx + 41, 94,
            cx + 26, 95, cx + 12, 89, cx, 92, cx - 12, 89, cx - 26, 95);
        c.Poly(BronzeLight,
            cx - 34, 83, cx - 18, 79, cx - 6, 75, cx, 68, cx + 6, 75, cx + 18, 79, cx + 34, 83,
            cx + 22, 83, cx + 8, 80, cx, 75, cx - 8, 80, cx - 22, 83);
        // Clustered gold filigree crest at exact brow center
        c.Poly(GoldTrim, cx - 7, 78, cx, 66, cx + 7, 78, cx, 85);
        c.Poly(Ink, cx - 4, 77, cx, 71, cx + 4, 77, cx, 82);
        c.GlowPoly(EmberOrange, WhiteHot, cx - 2, 77, cx, 73, cx + 2, 77, cx, 80);
        // Verdigris brow inlays flanking center
        c.Poly(PatinaMid, cx - 24, 83, cx - 14, 81, cx - 12, 86, cx - 22, 88);
        c.Poly(PatinaLight, cx - 22, 84, cx - 15, 82, cx - 15, 85);
        c.Poly(PatinaMid, cx + 24, 83, cx + 14, 81, cx + 12, 86, cx + 22, 88);
        c.Poly(PatinaLight, cx + 22, 84, cx + 15, 82, cx + 15, 85);

        // Stepped iron brow-teeth along inner rim
        for (int t = -3; t <= 3; t++)
        {
            if (t == 0) continue;
            int tx = cx + t * 9;
            int ty = 88 + Math.Abs(t);
            c.Rect(tx - 1, ty, 3, 5, IronDeep);
            c.Px(tx, ty + 1, GoldTrim);
        }

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Hornlike oxidized verdigris bell spire rising from behind the fluted pauldrons.
    /// Sweeping curved bronze belfry-horn with crusty verdigris patina, cast ribs,
    /// stepped clapper chains, and glowing furnace grate inside the bell mouth.
    /// </summary>
    private static SpritePair BuildSkyBellSpire(GraphicsDevice gd, bool isRight)
    {
        const int W = 56, H = 90;
        var c = new PixelCanvas(W, H);

        // 1. Curved hornlike tower body (curves outward to the left; mirrored for right)
        c.Poly(BronzeDeep,
            46, 86, 22, 86, 18, 66, 14, 46, 9, 26, 6, 14, 16, 8,
            26, 16, 30, 32, 36, 52, 44, 68);
        c.Poly(BronzeMid,
            42, 84, 24, 84, 20, 65, 16, 46, 12, 27, 10, 16, 17, 11,
            24, 18, 28, 34, 34, 53, 40, 68);

        // 2. Oxidized verdigris patina sweeping down the curved bell lip & upper flutes!
        c.Poly(PatinaDeep,
            4, 16, 14, 6, 28, 12, 32, 28, 28, 42, 16, 38, 10, 26);
        c.Poly(PatinaMid,
            7, 16, 15, 8, 25, 14, 28, 26, 23, 37, 15, 34, 11, 24);
        c.Poly(PatinaLight,
            9, 15, 15, 10, 21, 14, 20, 24, 14, 24);

        // 3. Flared hornlike oxidized bell mouth + dark interior throat + pulsing furnace grate
        c.Poly(Ink, 3, 18, 13, 5, 29, 10, 24, 22, 11, 24);
        c.Poly(PatinaLight, 4, 17, 13, 6, 27, 10, 24, 13, 14, 10, 8, 18);
        c.Poly(Void, 8, 18, 14, 10, 24, 13, 21, 20, 12, 21);
        c.GlowPoly(CrimsonHot, EmberOrange, 11, 18, 15, 12, 22, 14, 19, 19);
        c.GlowSpan(14, 15, 5, EmberOrange, MoltenGold);
        // Dark bell-mouth iron grate bars
        c.Line(15, 11, 14, 20, 1, Ink);
        c.Line(19, 12, 18, 20, 1, Ink);

        // 4. Stepped horizontal bronze bands & heavy vertical fluting ribs down the horn
        for (int b = 0; b < 3; b++)
        {
            int by = 36 + b * 17;
            int bx = 13 + b * 4;
            c.Poly(Ink, bx - 2, by, bx + 22, by - 3, bx + 24, by + 4, bx, by + 7);
            c.Poly(BronzeMid, bx - 1, by + 1, bx + 21, by - 2, bx + 22, by + 3, bx + 1, by + 5);
            c.Line(bx, by + 1, bx + 20, by - 2, 1, GoldTrim);
        }
        // Vertical bronze catchlight rib
        c.Line(16, 26, 26, 82, 2, BronzeLight);
        c.Line(23, 24, 34, 82, 1, IronDeep);

        // 5. Recessed vent-slit along mid-spire + hanging clapper spur
        c.Rect(21, 56, 7, 12, Ink);
        c.GlowRect(22, 57, 5, 10, CrimsonMid, EmberOrange);
        c.Span(22, 60, 5, Ink);
        c.Span(22, 64, 5, Ink);

        // Jagged finial horn-spike curving off the bell crown
        c.Poly(BronzeDeep, 14, 8, 22, 2, 28, 4, 24, 11);
        c.Poly(GoldTrim, 17, 7, 22, 3, 25, 5, 22, 8);

        if (isRight)
        {
            c.FlipHorizontal();
            // Bespoke asymmetry on right bell spire: taller jagged upper finial + chipped lower band
            c.Poly(BronzeDeep, 26, 8, 18, 1, 24, 11);
            c.Poly(PatinaLight, 24, 7, 20, 3, 23, 9);
            c.Rect(34, 22, 3, 14, IronMid);
            c.Poly(BronzeLight, 33, 35, 37, 35, 36, 40, 34, 40);
        }
        else
        {
            // Bespoke left bell spire: cracked lip notch & iron bracing bracket
            c.EraseRect(5, 14, 3, 3);
            c.Poly(IronMid, 12, 48, 5, 54, 14, 58);
            c.Px(8, 54, GoldTrim);
        }

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Monumental war-engine torso: sweeping fluted bronze pauldrons, stepped iron gorget,
    /// ornate gold-edged vaulted chest grille with animated molten furnace interior,
    /// collar vents, and tapered gothic buttress waist-skirt. Zero flat rectangle boxiness!
    /// </summary>
    private static SpritePair BuildSkyTorso(GraphicsDevice gd)
    {
        const int W = 160, H = 112;
        var c = new PixelCanvas(W, H);
        int cx = W / 2; // 80

        // 1. Dark armored lower cathedral buttress skirt & waist taper (stepped inverted trapezoid)
        c.Poly(IronDeep,
            cx - 44, 54, cx + 44, 54, cx + 38, 86, cx + 48, 106,
            cx + 22, 108, cx + 14, 96, cx, 109, cx - 14, 96, cx - 22, 108, cx - 48, 106, cx - 38, 86);
        c.Poly(IronMid,
            cx - 38, 58, cx + 38, 58, cx + 33, 84, cx + 41, 102,
            cx + 22, 103, cx + 14, 92, cx, 104, cx - 14, 92, cx - 22, 103, cx - 41, 102, cx - 33, 84);
        // Stepped bronze groin-tabard & buttress ribs
        c.Poly(BronzeDeep, cx - 12, 76, cx + 12, 76, cx + 15, 98, cx, 107, cx - 15, 98);
        c.Poly(BronzeMid, cx - 9, 78, cx + 9, 78, cx + 11, 96, cx, 103, cx - 11, 96);
        c.Poly(CrimsonDeep, cx - 5, 81, cx + 5, 81, cx + 6, 95, cx, 100, cx - 6, 95);
        c.Line(cx - 10, 79, cx - 12, 97, 1, GoldTrim);
        c.Line(cx + 10, 79, cx + 12, 97, 1, GoldTrim);
        // Side buttress bronze trim
        for (int side = -1; side <= 1; side += 2)
        {
            c.Line(cx + side * 35, 84, cx + side * 43, 103, 2, BronzeMid);
            c.Line(cx + side * 34, 84, cx + side * 41, 102, 1, BronzeLight);
            // Flank furnace louver vents
            for (int v = 0; v < 2; v++)
            {
                int vy = 66 + v * 9;
                int vx = cx + side * 31 - (side > 0 ? 4 : 4);
                c.Rect(vx - 1, vy - 1, 9, 5, Ink);
                c.GlowRect(vx, vy, 7, 3, CrimsonHot, EmberOrange);
            }
        }

        // 2. Main broad beveled bronze-and-iron chest chassis
        c.Poly(IronDeep,
            cx - 56, 20, cx - 28, 12, cx + 28, 12, cx + 56, 20,
            cx + 50, 62, cx + 32, 78, cx - 32, 78, cx - 50, 62);
        c.Poly(BronzeDeep,
            cx - 50, 22, cx - 26, 15, cx + 26, 15, cx + 50, 22,
            cx + 44, 58, cx + 28, 74, cx - 28, 74, cx - 44, 58);
        c.Poly(BronzeMid,
            cx - 44, 24, cx - 24, 18, cx + 24, 18, cx + 44, 24,
            cx + 39, 54, cx + 24, 68, cx - 24, 68, cx - 39, 54);

        // 3. Recessed gothic gorget & stepped neck-collar (cradles the Eclipsed Red Sun above!)
        c.Poly(Ink, cx - 26, 12, cx - 18, 6, cx + 18, 6, cx + 26, 12, cx + 20, 24, cx - 20, 24);
        c.Poly(IronMid, cx - 22, 12, cx - 15, 8, cx + 15, 8, cx + 22, 12, cx + 16, 21, cx - 16, 21);
        c.Poly(BronzeLight, cx - 20, 12, cx - 14, 9, cx + 14, 9, cx + 20, 12, cx + 16, 14, cx - 16, 14);
        // Collar exhaust slits
        c.GlowRect(cx - 13, 15, 7, 3, CrimsonHot, EmberOrange);
        c.GlowRect(cx + 6, 15, 7, 3, CrimsonHot, EmberOrange);

        // 4. Sweeping FLUTED PAULDRONS (Left & Right, multi-tiered stepped bronze ridges + gold rims)
        for (int side = -1; side <= 1; side += 2)
        {
            int sx = cx + side * 48;
            // Outer dark pauldron silhouette (jagged stepped cathedral shoulder-shield)
            c.Poly(Ink,
                sx - side * 14, 16,
                sx + side * 10, 8,
                sx + side * 26, 16,
                sx + side * 30, 38,
                sx + side * 24, 58,
                sx + side * 6, 62,
                sx - side * 10, 48);
            // Primary cast-bronze pauldron shell
            c.Poly(BronzeDeep,
                sx - side * 12, 18,
                sx + side * 10, 10,
                sx + side * 24, 18,
                sx + side * 28, 38,
                sx + side * 22, 55,
                sx + side * 6, 59,
                sx - side * 8, 46);
            // Upper lit plane
            c.Poly(BronzeMid,
                sx - side * 10, 18,
                sx + side * 9, 12,
                sx + side * 22, 19,
                sx + side * 24, 34,
                sx + side * 8, 42,
                sx - side * 6, 36);
            // Fluted vertical bronze ridges (4 distinct stepped flutes!)
            for (int f = 0; f < 4; f++)
            {
                int fxTop = sx + side * (-5 + f * 7);
                int fxBot = sx + side * (-2 + f * 7);
                int yTop = 14 + Math.Abs(f - 1) * 2;
                int yBot = 50 + (f == 2 ? 4 : 0);
                c.Line(fxTop, yTop, fxBot, yBot, 2, Ink);
                c.Line(fxTop + side * 2, yTop + 1, fxBot + side * 2, yBot - 2, 2, BronzeLight);
                if (f is 1 or 2)
                    c.Line(fxTop + side * 2, yTop + 1, fxBot + side * 2, yTop + 14, 1, GoldTrim);
            }
            // Clustered ornate gold shoulder trim along outer rim & upper crest
            c.Line(sx - side * 11, 17, sx + side * 10, 10, 2, GoldTrim);
            c.Line(sx + side * 10, 10, sx + side * 24, 18, 2, GoldTrim);
            c.Line(sx + side * 24, 18, sx + side * 27, 38, 1, BronzeLight);
            // Oxidized patina accent in recessed pauldron flange
            c.Poly(PatinaMid,
                sx + side * 4, 48, sx + side * 18, 46, sx + side * 20, 54, sx + side * 6, 56);
            c.Line(sx + side * 6, 48, sx + side * 16, 47, 1, PatinaLight);
        }

        // Bespoke pauldron asymmetry: left pauldron notched rim + extra spike; right pauldron riveted boss
        c.EraseRect(cx - 76, 42, 4, 5);
        c.Poly(BronzeLight, cx - 64, 10, cx - 70, 2, cx - 58, 9);
        c.Disc(cx + 58, 26, 4, 4, Ink);
        c.Disc(cx + 58, 26, 2, 2, GoldTrim);

        // 5. ORNATE GOLD-EDGED CHEST GRILLE (Vaulted Gothic Furnace Cage centerpiece!)
        // Outer obsidian frame & stepped burnished gold border
        c.Poly(Ink,
            cx - 26, 34, cx - 18, 22, cx, 18, cx + 18, 22, cx + 26, 34,
            cx + 22, 66, cx, 74, cx - 22, 66);
        c.Poly(GoldTrim,
            cx - 24, 35, cx - 16, 24, cx, 20, cx + 16, 24, cx + 24, 35,
            cx + 20, 64, cx, 71, cx - 20, 64);
        c.Poly(BronzeMid,
            cx - 21, 36, cx - 14, 26, cx, 23, cx + 14, 26, cx + 21, 36,
            cx + 17, 62, cx, 68, cx - 17, 62);
        // Deep shadowed kiln interior
        c.Poly(Void,
            cx - 18, 37, cx - 12, 29, cx, 26, cx + 12, 29, cx + 18, 37,
            cx + 14, 59, cx, 65, cx - 14, 59);
        // Blazing molten furnace core behind the grille bars (emissive glow layer!)
        c.GlowPoly(CrimsonHot, CrimsonHot,
            cx - 15, 38, cx - 10, 31, cx, 28, cx + 10, 31, cx + 15, 38,
            cx + 12, 57, cx, 63, cx - 12, 57);
        c.GlowPoly(EmberOrange, EmberOrange,
            cx - 10, 39, cx - 6, 33, cx, 31, cx + 6, 33, cx + 10, 39,
            cx + 8, 55, cx, 59, cx - 8, 55);
        c.GlowPoly(MoltenGold, WhiteHot,
            cx - 4, 41, cx, 35, cx + 4, 41, cx + 3, 53, cx, 56, cx - 3, 53);

        // Ornate stepped vertical & gothic-arch bronze grille bars OVER the molten core
        int[] barX = { cx - 11, cx - 5, cx, cx + 5, cx + 11 };
        for (int i = 0; i < barX.Length; i++)
        {
            int bx = barX[i];
            int y0 = 28 + Math.Abs(i - 2) * 3;
            int y1 = 63 - Math.Abs(i - 2) * 3;
            c.Rect(bx - 1, y0, 3, y1 - y0, Ink);
            c.Rect(bx, y0, 1, y1 - y0, i == 2 ? GoldTrim : BronzeLight);
        }
        // Horizontal cross-ribs + gothic chevron arch inside the grille
        c.Rect(cx - 17, 43, 34, 3, Ink);
        c.Span(cx - 16, 44, 32, BronzeLight);
        c.Rect(cx - 14, 53, 28, 3, Ink);
        c.Span(cx - 13, 54, 26, BronzeMid);
        // Clustered gold finial ornaments at top & bottom apex of chest grille
        c.Poly(GoldTrim, cx - 5, 22, cx, 16, cx + 5, 22, cx, 26);
        c.Poly(GoldTrim, cx - 4, 70, cx, 67, cx + 4, 70, cx, 76);
        c.Px(cx, 20, WhiteHot);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Articulated upper arm segment for the Sky War-Engine (pivots at shoulder -> elbow).
    /// Heavy iron hydraulic piston housing wrapped in bronze bands.
    /// </summary>
    private static SpritePair BuildSkyUpperArm(GraphicsDevice gd)
    {
        const int W = 44, H = 26;
        var c = new PixelCanvas(W, H);
        // Oriented horizontally from left (shoulder x=6) to right (elbow x=38)
        c.Poly(IronDeep, 5, 6, 38, 5, 41, 13, 38, 21, 5, 20, 3, 13);
        c.Poly(IronMid, 7, 7, 36, 7, 38, 12, 36, 17, 7, 17);
        c.Line(8, 8, 35, 8, 2, IronLight);
        // Stepped bronze armor cuff bands
        for (int bx = 11; bx <= 29; bx += 9)
        {
            c.Rect(bx - 1, 5, 6, 16, Ink);
            c.Rect(bx, 6, 4, 14, BronzeDeep);
            c.Rect(bx, 6, 4, 7, BronzeMid);
            c.Rect(bx, 6, 4, 2, GoldTrim);
        }
        // Glowing joint piston slot
        c.GlowRect(16, 11, 12, 4, CrimsonHot, EmberOrange);
        c.GlowSpan(18, 12, 8, EmberOrange, MoltenGold);
        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Stepped bronze elbow joint coupling with oxidized patina ring &amp; hot vent core.
    /// </summary>
    private static SpritePair BuildSkyElbow(GraphicsDevice gd)
    {
        const int W = 24, H = 24;
        var c = new PixelCanvas(W, H);
        c.Disc(12, 12, 9, 9, BronzeDeep);
        c.Disc(12, 12, 7, 7, BronzeMid);
        c.Disc(12, 11, 5, 5, PatinaMid);
        c.Disc(12, 12, 3, 3, Ink);
        c.GlowRect(11, 11, 3, 3, EmberOrange, MoltenGold);
        // Sharp elbow spur
        c.Poly(BronzeLight, 4, 12, 1, 16, 8, 17);
        c.Span(9, 4, 6, GoldTrim);
        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Fluted bronze vambrace &amp; linked armored war-gauntlet (oriented left-elbow -> right-fingers).
    /// Articulated segmented finger plates &amp; knuckle spurs that visibly grip the mighty sword!
    /// </summary>
    private static SpritePair BuildSkyGauntlet(GraphicsDevice gd)
    {
        const int W = 58, H = 32;
        var c = new PixelCanvas(W, H);
        // Fluted vambrace forearm (x = 4..36)
        c.Poly(BronzeDeep, 4, 8, 20, 5, 36, 6, 38, 16, 36, 26, 20, 27, 4, 24);
        c.Poly(BronzeMid, 6, 9, 20, 7, 34, 8, 35, 15, 20, 19, 6, 18);
        c.Poly(BronzeLight, 8, 9, 20, 7, 33, 8, 33, 11, 20, 11, 8, 12);
        // Fluted lengthwise ridges + gold wrist cuff
        c.Line(8, 14, 33, 14, 1, Ink);
        c.Line(8, 19, 33, 20, 1, Ink);
        c.Rect(32, 5, 5, 22, Ink);
        c.Rect(33, 6, 3, 20, BronzeMid);
        c.Rect(33, 6, 3, 7, GoldTrim);
        // Forearm exhaust slit
        c.Rect(14, 14, 12, 5, Ink);
        c.GlowRect(15, 15, 10, 3, CrimsonHot, EmberOrange);

        // Linked armored hand & 4 stepped articulated finger plates (x = 37..55)
        c.Poly(IronDeep, 37, 7, 46, 6, 54, 10, 55, 22, 46, 26, 37, 25);
        for (int f = 0; f < 4; f++)
        {
            int fy = 7 + f * 5;
            c.Rect(38, fy, 15, 4, Ink);
            c.Rect(39, fy + 1, 6, 2, BronzeMid);
            c.Rect(46, fy + 1, 6, 2, BronzeLight);
            c.Px(45, fy + 1, GoldTrim); // knuckle rivet!
            c.Px(52, fy + 1, IronRim);  // armored fingertip claw
        }
        // Heavy armored thumb guard gripping inward
        c.Poly(BronzeDeep, 38, 22, 44, 26, 51, 25, 48, 30, 39, 29);
        c.Line(40, 24, 48, 26, 1, GoldTrim);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Tapered mighty gothic greatsword (pommel top, ornate winged crossguard, wide beveled
    /// double-edged blade tapering cleanly to a stepped diamond point, glowing central fuller).
    /// Used for both Phase III Sky-Sword and Phase IV Descending Annihilation Blade.
    /// </summary>
    private static SpritePair BuildSkySword(GraphicsDevice gd)
    {
        const int W = 56, H = 168;
        var c = new PixelCanvas(W, H);
        int cx = W / 2; // 28

        // 1. Stepped bronze crown-pommel & ribbed iron grip (y = 3..29)
        c.Poly(BronzeDeep, cx - 7, 9, cx, 3, cx + 7, 9, cx + 5, 16, cx - 5, 16);
        c.Poly(BronzeLight, cx - 5, 9, cx, 4, cx + 4, 9, cx, 13);
        c.Px(cx, 6, GoldTrim);
        c.Rect(cx - 3, 15, 7, 15, IronDeep);
        for (int gy = 17; gy <= 27; gy += 3)
            c.Span(cx - 3, gy, 7, gy % 2 == 0 ? BronzeMid : IronLight);

        // 2. Ornate winged & notched bronze crossguard (y = 26..44)
        c.Poly(BronzeDeep,
            cx - 24, 30, cx - 14, 26, cx, 29, cx + 14, 26, cx + 24, 30,
            cx + 21, 38, cx + 11, 39, cx + 7, 45, cx - 7, 45, cx - 11, 39, cx - 21, 38);
        c.Poly(BronzeMid,
            cx - 21, 31, cx - 13, 28, cx, 30, cx + 13, 28, cx + 21, 31,
            cx + 18, 36, cx + 9, 37, cx + 5, 42, cx - 5, 42, cx - 9, 37, cx - 18, 36);
        // Clustered gold edge trim & filigree on crossguard wings
        c.Line(cx - 22, 30, cx - 13, 27, 1, GoldTrim);
        c.Line(cx + 22, 30, cx + 13, 27, 1, GoldTrim);
        c.Line(cx - 13, 28, cx, 30, 1, BronzeLight);
        c.Line(cx + 13, 28, cx, 30, 1, BronzeLight);
        // Oxidized patina inlays on crossguard shoulders
        c.Rect(cx - 17, 32, 5, 3, PatinaMid);
        c.Rect(cx + 13, 32, 5, 3, PatinaMid);
        // Center crossguard furnace-jewel
        c.Poly(Ink, cx - 5, 35, cx, 30, cx + 5, 35, cx, 41);
        c.GlowPoly(EmberOrange, WhiteHot, cx - 3, 35, cx, 32, cx + 3, 35, cx, 39);

        // 3. Wide tapered gothic executioner blade (y = 43..165) — dramatic taper to needle diamond tip!
        // Dark-steel beveled core
        c.Poly(IronDeep,
            cx - 12, 43, cx + 12, 43,
            cx + 11, 66, cx + 9, 104, cx + 6, 138, cx, 165,
            cx - 6, 138, cx - 9, 104, cx - 11, 66);
        // Left lit metallic bevel plane (strong directional light!)
        c.Poly(IronLight,
            cx - 11, 44, cx, 44, cx, 163, cx - 5, 138, cx - 8, 104, cx - 10, 66);
        c.Poly(IronRim,
            cx - 11, 44, cx - 8, 44, cx - 7, 104, cx - 4, 138, cx, 162, cx - 5, 138, cx - 9, 104);
        // Right shaded bevel plane
        c.Poly(IronMid,
            cx + 1, 44, cx + 10, 44, cx + 9, 66, cx + 7, 104, cx + 4, 138, cx + 1, 160);

        // Serrated ricasso fuller-notches near hilt (bespoke asymmetrical gothic bite!)
        c.EraseRect(cx - 13, 52, 4, 4);
        c.EraseRect(cx + 10, 52, 4, 4);
        c.EraseRect(cx - 12, 62, 3, 3);
        c.EraseRect(cx + 10, 62, 3, 3);

        // Bronze spine collar clamping upper blade
        c.Poly(BronzeMid, cx - 9, 43, cx + 9, 43, cx + 7, 56, cx, 61, cx - 7, 56);
        c.Line(cx - 8, 44, cx + 8, 44, 1, GoldTrim);

        // 4. Molten central fuller channel running down the blade (emissive glow!)
        c.Poly(Ink, cx - 4, 48, cx + 4, 48, cx + 3, 132, cx, 152, cx - 3, 132);
        c.GlowPoly(CrimsonHot, EmberOrange, cx - 3, 50, cx + 3, 50, cx + 2, 130, cx, 149, cx - 2, 130);
        c.GlowPoly(EmberOrange, MoltenGold, cx - 2, 54, cx + 2, 54, cx + 1, 126, cx, 144, cx - 1, 126);
        c.GlowLine(cx, 58, cx, 138, 1, MoltenGold, WhiteHot);

        // Stepped molten cutting-edge rim flare along lower taper
        c.GlowLine(cx - 9, 102, cx - 5, 138, 1, BronzeLight, EmberOrange);
        c.GlowLine(cx - 5, 138, cx, 163, 1, MoltenGold, WhiteHot);
        c.GlowLine(cx + 9, 102, cx + 5, 138, 1, BronzeMid, CrimsonHot);
        c.GlowLine(cx + 5, 138, cx, 163, 1, EmberOrange, MoltenGold);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    // =========================================================================
    // II. FOREGROUND BOSS SPRITES (BrassAvatar — Exact 2x2 Logical Texels)
    // =========================================================================

    /// <summary>
    /// Twin asymmetrical venting furnace stacks with oxidized verdigris caps + short swept
    /// bronze wing-vanes echoing the Sky War-Engine's silhouette behind the avatar's shoulders.
    /// </summary>
    private static SpritePair BuildAvatarBackPack(GraphicsDevice gd)
    {
        const int W = 58, H = 40;
        var c = new PixelCanvas(W, H);
        int cx = W / 2; // 29

        // Swept short bronze dorsal wing-vanes flanking the exhaust stacks
        for (int side = -1; side <= 1; side += 2)
        {
            c.Poly(BronzeDeep,
                cx + side * 12, 22, cx + side * 26, 8, cx + side * 27, 15,
                cx + side * 23, 25, cx + side * 13, 30);
            c.Poly(BronzeMid,
                cx + side * 13, 22, cx + side * 25, 10, cx + side * 24, 17, cx + side * 14, 26);
            c.Line(cx + side * 14, 20, cx + side * 25, 10, 1, GoldTrim);
            // Lower short blade-feather
            c.Poly(IronMid,
                cx + side * 14, 27, cx + side * 24, 24, cx + side * 21, 33, cx + side * 13, 33);
        }

        // Twin angled furnace chimney stacks
        for (int side = -1; side <= 1; side += 2)
        {
            int bx = cx + side * 12;
            int tx = cx + side * 17;
            c.Poly(IronDeep, bx - 4, 32, bx + 4, 32, tx + 4, 10, tx - 4, 10);
            c.Poly(IronMid, bx - 3, 31, bx + 2, 31, tx + 2, 11, tx - 3, 11);
            c.Line(bx - 2, 30, tx - 2, 12, 1, IronLight);
            // Oxidized verdigris flared bell-cap on each exhaust chimney!
            c.Poly(PatinaDeep, tx - 6, 11, tx - 5, 5, tx + 5, 5, tx + 6, 11);
            c.Poly(PatinaMid, tx - 5, 10, tx - 4, 6, tx + 4, 6, tx + 5, 10);
            c.Span(tx - 4, 6, 7, PatinaLight);
            // Glowing exhaust grate
            c.GlowSpan(tx - 3, 4, 6, EmberOrange, MoltenGold);
            // Bronze collar ring
            c.Rect(tx - 4, 15, 8, 3, BronzeMid);
            c.Span(tx - 4, 15, 8, GoldTrim);
        }

        // Center reactor housing bridge
        c.Rect(cx - 10, 18, 20, 16, IronDeep);
        c.Rect(cx - 8, 20, 16, 12, IronMid);
        c.GlowRect(cx - 4, 23, 8, 5, CrimsonHot, EmberOrange);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Foreground boss torso: tapered cast-bronze cuirass, broad asymmetrical fluted pauldrons,
    /// stepped gorget, and vaulted gold-edged furnace chest grille.
    /// Sized to 48x38 logical px (96x76 screen px) matching NPC.width = 96 cleanly!
    /// </summary>
    private static SpritePair BuildAvatarTorso(GraphicsDevice gd)
    {
        const int W = 50, H = 42;
        var c = new PixelCanvas(W, H);
        int cx = W / 2; // 25

        // 1. Armored tapered lower abdomen & waist belt
        c.Poly(IronDeep, cx - 14, 22, cx + 14, 22, cx + 11, 38, cx - 11, 38);
        c.Poly(IronMid, cx - 12, 23, cx + 10, 23, cx + 8, 36, cx - 10, 36);
        // Heavy bronze belt + clustered gold buckle
        c.Rect(cx - 12, 32, 24, 6, Ink);
        c.Rect(cx - 11, 33, 22, 4, BronzeDeep);
        c.Span(cx - 10, 33, 20, BronzeMid);
        c.Rect(cx - 4, 32, 8, 6, GoldTrim);
        c.Rect(cx - 2, 34, 4, 2, CrimsonHot);

        // 2. Sculpted armored chest cuirass
        c.Poly(BronzeDeep, cx - 18, 8, cx + 18, 8, cx + 15, 29, cx, 33, cx - 15, 29);
        c.Poly(BronzeMid, cx - 16, 9, cx + 15, 9, cx + 13, 27, cx, 31, cx - 13, 27);
        c.Poly(BronzeLight, cx - 15, 9, cx + 12, 9, cx + 10, 14, cx - 13, 14);

        // Stepped iron gorget collar
        c.Poly(IronDeep, cx - 10, 5, cx + 10, 5, cx + 12, 11, cx - 12, 11);
        c.Span(cx - 9, 6, 18, IronLight);
        c.Span(cx - 7, 8, 14, GoldTrim);

        // 3. Broad fluted asymmetrical pauldrons (frame the silhouette unmistakably!)
        // Left pauldron (forward/lit side — notched crest + oxidized verdigris trim)
        c.Poly(Ink, 2, 13, 7, 5, 16, 6, 17, 21, 9, 25, 2, 21);
        c.Poly(BronzeDeep, 3, 13, 8, 6, 15, 7, 16, 20, 9, 24, 3, 20);
        c.Poly(BronzeMid, 4, 12, 8, 7, 14, 8, 14, 17, 7, 19, 4, 17);
        c.Line(4, 12, 8, 7, 1, GoldTrim);
        c.Line(8, 7, 15, 8, 1, GoldTrim);
        // Fluted ribs on left pauldron
        c.Line(7, 9, 6, 21, 1, Ink);
        c.Line(11, 9, 11, 21, 1, Ink);
        c.Line(8, 9, 7, 19, 1, BronzeLight);
        c.Line(12, 9, 12, 19, 1, BronzeLight);
        c.Span(5, 21, 8, PatinaMid);
        c.Span(6, 21, 4, PatinaLight);

        // Right pauldron (back/armored ridge side — taller jagged bronze horn-crest!)
        c.Poly(Ink, 48, 13, 43, 4, 34, 6, 33, 21, 41, 25, 48, 21);
        c.Poly(BronzeDeep, 47, 13, 42, 5, 35, 7, 34, 20, 41, 24, 47, 20);
        c.Poly(BronzeMid, 46, 12, 42, 7, 36, 8, 36, 17, 43, 19, 46, 17);
        c.Poly(BronzeLight, 43, 6, 45, 2, 41, 6);
        c.Line(46, 12, 42, 6, 1, GoldTrim);
        c.Line(42, 6, 35, 8, 1, BronzeLight);
        c.Line(43, 9, 44, 21, 1, Ink);
        c.Line(39, 9, 39, 21, 1, Ink);
        c.Line(42, 9, 43, 19, 1, BronzeLight);
        c.Line(38, 9, 38, 19, 1, BronzeLight);
        c.Span(37, 21, 7, PatinaDeep);

        // 4. Ornate gold-edged furnace chest grille (focal point of torso)
        c.Poly(Ink, cx - 10, 15, cx - 6, 11, cx + 6, 11, cx + 10, 15, cx + 8, 28, cx, 31, cx - 8, 28);
        c.Poly(GoldTrim, cx - 9, 15, cx - 5, 12, cx + 5, 12, cx + 9, 15, cx + 7, 27, cx, 29, cx - 7, 27);
        c.Poly(Void, cx - 7, 16, cx - 4, 14, cx + 4, 14, cx + 7, 16, cx + 5, 25, cx, 27, cx - 5, 25);
        // Glowing molten furnace core inside chest grille
        c.GlowPoly(CrimsonHot, EmberOrange, cx - 6, 17, cx - 3, 15, cx + 3, 15, cx + 6, 17, cx + 4, 24, cx, 26, cx - 4, 24);
        c.GlowRect(cx - 2, 16, 4, 9, EmberOrange, MoltenGold);
        // Dark iron horizontal kiln-ribs across chest core
        c.Span(cx - 6, 18, 12, Ink);
        c.Span(cx - 5, 22, 10, Ink);
        c.Rect(cx - 1, 15, 2, 11, Ink);
        c.Px(cx, 13, WhiteHot);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Iconic crested bronze war-helm facing right (flipped horizontally when facing left).
    /// Swept asymmetrical serrated horns, oxidized verdigris brow-strip, riveted faceplate,
    /// stepped jaw-grille, and fierce glowing molten visor slit.
    /// </summary>
    private static SpritePair BuildAvatarHelm(GraphicsDevice gd)
    {
        const int W = 30, H = 30;
        var c = new PixelCanvas(W, H);

        // 1. Rear sweeping asymmetrical serrated crest-horns (echoing the Sky Engine's bell-horns!)
        c.Poly(BronzeDeep, 10, 13, 4, 4, 9, 2, 14, 9);
        c.Poly(BronzeLight, 10, 12, 6, 5, 9, 4, 12, 9);
        c.Px(8, 3, GoldTrim);
        // Front taller jagged horn-crest sweeping up-forward
        c.Poly(BronzeDeep, 16, 11, 22, 2, 26, 4, 21, 12);
        c.Poly(BronzeMid, 17, 10, 22, 4, 24, 5, 20, 11);
        c.Line(18, 9, 22, 3, 1, GoldTrim);

        // 2. Sculpted dome & angular knight-juggernaut faceplate (facing right!)
        c.Poly(IronDeep, 8, 14, 11, 8, 19, 8, 23, 13, 24, 22, 19, 26, 11, 26, 8, 22);
        c.Poly(BronzeDeep, 9, 14, 12, 9, 19, 9, 22, 13, 23, 21, 19, 25, 12, 25, 9, 21);
        c.Poly(BronzeMid, 10, 14, 13, 10, 19, 10, 21, 13, 21, 20, 18, 23, 12, 23);
        c.Poly(BronzeLight, 12, 10, 18, 10, 20, 12, 14, 13);

        // Oxidized verdigris brow-band & gold forehead crest
        c.Span(11, 12, 10, PatinaMid);
        c.Span(13, 12, 5, PatinaLight);
        c.Rect(16, 9, 3, 5, GoldTrim);

        // 3. Recessed dark visor housing & blazing slanted molten eye-slit!
        c.Poly(Ink, 12, 15, 23, 15, 23, 20, 13, 19);
        c.GlowSpan(15, 16, 7, CrimsonHot, EmberOrange);
        c.GlowSpan(17, 17, 6, EmberOrange, WhiteHot);
        c.Px(21, 17, WhiteHot);

        // 4. Stepped armored cheek-guard & vertical jaw-grille vents
        c.Poly(IronMid, 12, 20, 22, 20, 20, 25, 13, 25);
        c.Span(14, 21, 7, BronzeLight);
        c.Px(15, 22, Ink);
        c.Px(17, 22, Ink);
        c.Px(19, 22, Ink);
        c.Px(15, 23, Ink);
        c.Px(17, 23, Ink);
        c.Px(19, 23, Ink);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Articulated armored leg: thigh plate, stepped bronze knee-cop with gold trim,
    /// flared iron/bronze greave, armored sabaton boot, and hot ankle vent.
    /// Pivot at hip (10, 4).
    /// </summary>
    private static SpritePair BuildAvatarLeg(GraphicsDevice gd)
    {
        const int W = 22, H = 30;
        var c = new PixelCanvas(W, H);

        // Thigh armor
        c.Poly(IronDeep, 6, 3, 14, 3, 15, 12, 6, 12);
        c.Poly(IronMid, 7, 4, 13, 4, 13, 11, 7, 11);
        c.Line(8, 4, 8, 10, 1, IronLight);

        // Stepped bronze knee-cop (protruding forward to the right)
        c.Poly(Ink, 6, 10, 16, 10, 17, 15, 13, 17, 6, 15);
        c.Poly(BronzeMid, 7, 11, 15, 11, 16, 14, 13, 16, 7, 14);
        c.Span(8, 11, 7, GoldTrim);

        // Flared heavy bronze/iron greave shin-guard
        c.Poly(BronzeDeep, 5, 15, 15, 15, 17, 24, 4, 24);
        c.Poly(BronzeMid, 6, 16, 14, 16, 15, 23, 6, 23);
        c.Line(8, 16, 9, 22, 2, BronzeLight);
        c.Px(14, 19, PatinaMid);
        // Ankle thruster-vent slit
        c.GlowRect(5, 20, 3, 2, CrimsonHot, EmberOrange);

        // Heavy armored sabaton foot (facing right)
        c.Poly(IronDeep, 3, 23, 18, 23, 20, 27, 3, 27);
        c.Poly(IronMid, 5, 24, 17, 24, 18, 26, 5, 26);
        c.Span(11, 24, 6, GoldTrim);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Crimson-and-gold stepped armored battle-tabard flanked by hinged bronze hip-faulds.
    /// Pivot at waist (12, 2).
    /// </summary>
    private static SpritePair BuildAvatarTasset(GraphicsDevice gd)
    {
        const int W = 24, H = 24;
        var c = new PixelCanvas(W, H);
        int cx = 12;

        // Flanking bronze hip-fauld plates
        for (int side = -1; side <= 1; side += 2)
        {
            c.Poly(BronzeDeep, cx + side * 4, 2, cx + side * 10, 3, cx + side * 11, 14, cx + side * 5, 13);
            c.Poly(BronzeMid, cx + side * 5, 3, cx + side * 9, 4, cx + side * 10, 12, cx + side * 5, 11);
            c.Line(cx + side * 5, 3, cx + side * 9, 4, 1, GoldTrim);
        }

        // Central tattered crimson banner-tabard with gold edge trim
        c.Poly(CrimsonDeep, cx - 5, 2, cx + 5, 2, cx + 6, 18, cx + 3, 21, cx, 18, cx - 3, 22, cx - 6, 17);
        c.Poly(CrimsonMid, cx - 4, 3, cx + 4, 3, cx + 4, 17, cx, 16, cx - 4, 18);
        c.Line(cx - 4, 3, cx - 4, 16, 1, GoldTrim);
        c.Line(cx + 4, 3, cx + 4, 16, 1, GoldTrim);
        // Center bronze seal-cross
        c.Rect(cx - 1, 7, 2, 6, GoldTrim);
        c.Span(cx - 2, 9, 5, GoldTrim);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Articulated upper arm segment for BrassAvatar (oriented left-shoulder -> right-elbow).
    /// </summary>
    private static SpritePair BuildAvatarUpperArm(GraphicsDevice gd)
    {
        const int W = 18, H = 12;
        var c = new PixelCanvas(W, H);
        c.Poly(IronDeep, 2, 3, 15, 2, 16, 6, 15, 10, 2, 9);
        c.Poly(IronMid, 3, 4, 14, 3, 14, 8, 3, 8);
        c.Span(4, 4, 9, IronLight);
        // Bronze arm-band & elbow boss
        c.Rect(7, 3, 3, 6, BronzeMid);
        c.Span(7, 3, 3, GoldTrim);
        c.GlowSpan(11, 5, 3, CrimsonHot, EmberOrange);
        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Fluted bronze vambrace &amp; armored gauntlet for BrassAvatar (oriented left-elbow -> right-hand).
    /// </summary>
    private static SpritePair BuildAvatarForearm(GraphicsDevice gd)
    {
        const int W = 20, H = 14;
        var c = new PixelCanvas(W, H);
        // Vambrace
        c.Poly(BronzeDeep, 2, 3, 13, 2, 14, 7, 13, 12, 2, 11);
        c.Poly(BronzeMid, 3, 4, 12, 3, 12, 9, 3, 9);
        c.Span(4, 4, 8, BronzeLight);
        c.Span(11, 3, 2, GoldTrim);
        // Armored fist / gauntlet
        c.Rect(13, 3, 5, 8, IronDeep);
        c.Rect(14, 4, 3, 6, BronzeMid);
        c.Px(16, 5, GoldTrim);
        c.Px(16, 8, GoldTrim);
        c.GlowSpan(6, 6, 4, CrimsonHot, EmberOrange);
        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Brutal bearded bronze war-cleaver / executioner falchion for BrassAvatar's primary hand.
    /// Oriented left-pommel -> right-tip, cutting edge along bottom (+Y). Grip pivot at (14, 13).
    /// </summary>
    private static SpritePair BuildAvatarCleaver(GraphicsDevice gd)
    {
        const int W = 64, H = 28;
        var c = new PixelCanvas(W, H);

        // 1. Spiked pommel & banded iron haft (x = 2..22)
        c.Poly(BronzeMid, 2, 13, 6, 9, 9, 13, 6, 17);
        c.Px(5, 11, GoldTrim);
        c.Rect(8, 11, 15, 5, IronDeep);
        for (int hx = 10; hx <= 20; hx += 3)
            c.Rect(hx, 11, 2, 5, BronzeMid);

        // 2. Asymmetrical notched bronze handguard (x = 20..27)
        c.Poly(BronzeDeep, 21, 6, 26, 8, 27, 21, 22, 22, 20, 15);
        c.Poly(BronzeLight, 22, 7, 25, 9, 25, 17, 22, 16);
        c.Px(23, 9, GoldTrim);

        // 3. Broad sweeping bearded cleaver-falchion blade (x = 25..62)
        // Heavy dark-iron spine along top
        c.Poly(IronDeep,
            25, 9, 46, 7, 56, 9, 62, 15,
            56, 23, 42, 25, 28, 22, 25, 17);
        // Sculpted metallic body bevel
        c.Poly(IronMid,
            26, 10, 46, 8, 55, 10, 59, 15,
            54, 20, 42, 22, 29, 19, 26, 16);
        c.Line(27, 10, 46, 8, 2, IronLight);
        // Stepped bronze spine-clamps & oxidized inlay
        c.Poly(BronzeMid, 26, 9, 36, 8, 34, 15, 26, 15);
        c.Line(27, 9, 35, 8, 1, GoldTrim);
        c.Rect(30, 11, 4, 2, PatinaMid);
        // Spine notch teeth
        c.EraseRect(42, 6, 3, 2);
        c.EraseRect(50, 7, 3, 2);

        // 4. Sweeping molten-hot cutting edge along bottom belly + fuller slit (Glow layer!)
        c.GlowPoly(BronzeLight, EmberOrange,
            28, 20, 42, 22, 54, 20, 61, 15,
            56, 23, 42, 25, 28, 22);
        c.GlowLine(30, 22, 42, 24, 1, MoltenGold, WhiteHot);
        c.GlowLine(42, 24, 55, 22, 1, MoltenGold, WhiteHot);
        c.GlowLine(55, 22, 61, 15, 1, WhiteHot, WhiteHot);
        // Glowing central fuller vent
        c.GlowLine(37, 14, 52, 14, 2, CrimsonHot, EmberOrange);
        c.GlowLine(39, 14, 50, 14, 1, EmberOrange, MoltenGold);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }

    /// <summary>
    /// Flanged gothic crucible war-maul for BrassAvatar's off-hand.
    /// Oriented left-pommel -> right-head. Grip pivot at (10, 14).
    /// </summary>
    private static SpritePair BuildAvatarMaul(GraphicsDevice gd)
    {
        const int W = 54, H = 30;
        var c = new PixelCanvas(W, H);

        // 1. Spiked pommel & long banded haft (x = 2..38)
        c.Poly(BronzeDeep, 2, 14, 6, 11, 8, 14, 6, 17);
        c.Px(5, 13, GoldTrim);
        c.Rect(7, 12, 30, 5, IronDeep);
        c.Span(8, 13, 28, IronMid);
        for (int hx = 12; hx <= 32; hx += 6)
        {
            c.Rect(hx, 11, 3, 7, BronzeMid);
            c.Span(hx, 11, 3, GoldTrim);
        }

        // 2. Massive flanged crucible hammerhead (x = 34..51, y = 3..26)
        c.Poly(BronzeDeep,
            36, 5, 48, 3, 51, 8, 51, 21, 48, 26, 36, 24, 34, 19, 34, 10);
        c.Poly(BronzeMid,
            37, 6, 47, 5, 49, 9, 49, 20, 47, 24, 37, 22, 36, 18, 36, 11);
        // Strong top bevel highlight & gold hammer-face flanges
        c.Poly(BronzeLight, 37, 6, 47, 5, 48, 9, 37, 10);
        c.Rect(47, 4, 3, 21, IronLight);
        c.Rect(48, 6, 2, 17, GoldTrim);
        // Rear stepped anvil beak-spike
        c.Poly(IronMid, 35, 11, 29, 14, 35, 18);
        c.Line(30, 14, 34, 12, 1, IronRim);
        // Patina collar accent
        c.Rect(37, 19, 4, 3, PatinaMid);

        // 3. Blazing vertical furnace-core slit inside the hammerhead (Glow layer!)
        c.Rect(40, 8, 5, 13, Ink);
        c.GlowRect(41, 9, 3, 11, CrimsonHot, EmberOrange);
        c.GlowRect(42, 11, 1, 7, MoltenGold, WhiteHot);

        c.ApplyKeyline(Ink);
        return c.Bake(gd, scale: 2);
    }
}
