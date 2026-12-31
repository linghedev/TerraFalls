using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Economical code-native Terraria 2x2 pixel-art texture baker and runtime cache
/// for the Orchard cursed gothic conservatory sky, canopy giant silhouette,
/// organic gargantuan avatar, and thorned heart pods.
///
/// Painted once lazily on the draw thread onto logical pixel canvases and upsampled
/// cleanly at 2x so outlines and 3-value clusters stay razor crisp even under
/// bilinear sky scaling. Strictly guarded for dedicated servers and safely disposed
/// via Main.QueueMainThreadAction on mod unload.
/// </summary>
internal static class OrchardPixelArt
{
    // Curated high-contrast Terraria pixel ramps (dark ink, 4-value oxidized iron,
    // 4-value gnarled bark, 4-value botanical leaves, translucent cursed glass, hot wound).
    internal static readonly Color Ink = new(14, 15, 22);

    internal static readonly Color IronDeep = new(24, 30, 34);
    internal static readonly Color IronDark = new(42, 54, 54);
    internal static readonly Color IronMid = new(70, 96, 88);
    internal static readonly Color IronLight = new(124, 160, 142);

    internal static readonly Color BarkDeep = new(28, 22, 26);
    internal static readonly Color BarkDark = new(52, 40, 38);
    internal static readonly Color BarkMid = new(86, 70, 54);
    internal static readonly Color BarkLight = new(138, 120, 92);

    internal static readonly Color LeafDeep = new(22, 40, 22);
    internal static readonly Color LeafDark = new(40, 70, 30);
    internal static readonly Color LeafMid = new(78, 118, 42);
    internal static readonly Color LeafBright = new(148, 192, 62);

    internal static readonly Color GlassDeep = new(18, 40, 40);
    internal static readonly Color GlassMid = new(40, 82, 74);
    internal static readonly Color GlassLight = new(86, 146, 128);
    internal static readonly Color GlassGlint = new(170, 222, 202);

    internal static readonly Color WoundDeep = new(96, 22, 24);
    internal static readonly Color WoundCrimson = new(186, 52, 38);
    internal static readonly Color WoundAmber = new(246, 164, 52);
    internal static readonly Color WoundCore = new(255, 236, 162);

    internal static readonly Color ShadowGiant = new(12, 18, 22);
    internal static readonly Color ShadowGiantMid = new(22, 34, 34);
    internal static readonly Color ShadowGiantRim = new(44, 68, 58);

    // Logical dimensions (all baked at BakeScale = 2 for native 2px Terraria chunks)
    internal const int BakeScale = 2;
    internal const int DomeW = 360, DomeH = 164;
    internal const int WingW = 116, WingH = 92;
    internal const int GiantW = 208, GiantH = 136;
    internal const int ClawW = 84, ClawH = 80;

    internal const int BossTorsoW = 92, BossTorsoH = 100;
    internal const int BossFlapW = 30, BossFlapH = 44;
    internal const int BossHeadW = 62, BossHeadH = 58;
    internal const int BossMandibleW = 26, BossMandibleH = 28;
    internal const int BossArmSegW = 34, BossArmSegH = 20;
    internal const int BossScytheW = 54, BossScytheH = 26;
    internal const int BossAntlerW = 44, BossAntlerH = 62;
    internal const int HeartPodW = 42, HeartPodH = 48;

    // Sky textures
    internal static Texture2D DomeSkin { get; private set; }
    internal static Texture2D DomeGlow { get; private set; }
    internal static Texture2D WingSkin { get; private set; }
    internal static Texture2D WingGlow { get; private set; }
    internal static Texture2D GiantSkin { get; private set; }
    internal static Texture2D GiantGlow { get; private set; }
    internal static Texture2D ClawSkin { get; private set; }
    internal static Texture2D ClawGlow { get; private set; }

    // Boss & Heart Pod textures
    internal static Texture2D BossTorsoSkin { get; private set; }
    internal static Texture2D BossTorsoGlow { get; private set; }
    internal static Texture2D BossFlapLSkin { get; private set; }
    internal static Texture2D BossFlapRSkin { get; private set; }
    internal static Texture2D BossHeadSkin { get; private set; }
    internal static Texture2D BossHeadGlow { get; private set; }
    internal static Texture2D BossMandibleSkin { get; private set; }
    internal static Texture2D BossMandibleGlow { get; private set; }
    internal static Texture2D BossArmSegSkin { get; private set; }
    internal static Texture2D BossScytheSkin { get; private set; }
    internal static Texture2D BossScytheGlow { get; private set; }
    internal static Texture2D BossAntlerSkin { get; private set; }
    internal static Texture2D BossAntlerGlow { get; private set; }
    internal static Texture2D HeartPodSkin { get; private set; }
    internal static Texture2D HeartPodGlow { get; private set; }

    internal static bool EnsureSkyReady()
    {
        if (Main.dedServ) return false;
        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed) return false;

        if (Valid(DomeSkin) && Valid(DomeGlow) && Valid(WingSkin) && Valid(WingGlow)
            && Valid(GiantSkin) && Valid(GiantGlow) && Valid(ClawSkin) && Valid(ClawGlow))
            return true;

        ReleaseSky();
        BuildDome(gd);
        BuildWing(gd);
        BuildGiant(gd);
        BuildClaw(gd);
        return Valid(DomeSkin);
    }

    internal static bool EnsureBossReady()
    {
        if (Main.dedServ) return false;
        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed) return false;

        if (Valid(BossTorsoSkin) && Valid(BossTorsoGlow) && Valid(BossFlapLSkin) && Valid(BossFlapRSkin)
            && Valid(BossHeadSkin) && Valid(BossHeadGlow) && Valid(BossMandibleSkin) && Valid(BossMandibleGlow)
            && Valid(BossArmSegSkin) && Valid(BossScytheSkin) && Valid(BossScytheGlow)
            && Valid(BossAntlerSkin) && Valid(BossAntlerGlow) && Valid(HeartPodSkin) && Valid(HeartPodGlow))
            return true;

        ReleaseBoss();
        BuildBossTorso(gd);
        BuildBossFlaps(gd);
        BuildBossHead(gd);
        BuildBossMandible(gd);
        BuildBossArmParts(gd);
        BuildBossAntler(gd);
        BuildHeartPod(gd);
        return Valid(BossTorsoSkin);
    }

    internal static void ReleaseAll()
    {
        ReleaseSky();
        ReleaseBoss();
    }

    private static bool Valid(Texture2D tex) => tex != null && !tex.IsDisposed;

    private static void DisposeAsync(params Texture2D[] list)
    {
        bool any = false;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] != null) { any = true; break; }
        }
        if (!any) return;

        Main.QueueMainThreadAction(() =>
        {
            for (int i = 0; i < list.Length; i++)
            {
                Texture2D t = list[i];
                if (t != null && !t.IsDisposed)
                    t.Dispose();
            }
        });
    }

    private static void ReleaseSky()
    {
        Texture2D[] old = { DomeSkin, DomeGlow, WingSkin, WingGlow, GiantSkin, GiantGlow, ClawSkin, ClawGlow };
        DomeSkin = DomeGlow = WingSkin = WingGlow = GiantSkin = GiantGlow = ClawSkin = ClawGlow = null;
        DisposeAsync(old);
    }

    private static void ReleaseBoss()
    {
        Texture2D[] old =
        {
            BossTorsoSkin, BossTorsoGlow, BossFlapLSkin, BossFlapRSkin,
            BossHeadSkin, BossHeadGlow, BossMandibleSkin, BossMandibleGlow,
            BossArmSegSkin, BossScytheSkin, BossScytheGlow,
            BossAntlerSkin, BossAntlerGlow, HeartPodSkin, HeartPodGlow
        };
        BossTorsoSkin = BossTorsoGlow = BossFlapLSkin = BossFlapRSkin = null;
        BossHeadSkin = BossHeadGlow = BossMandibleSkin = BossMandibleGlow = null;
        BossArmSegSkin = BossScytheSkin = BossScytheGlow = null;
        BossAntlerSkin = BossAntlerGlow = HeartPodSkin = HeartPodGlow = null;
        DisposeAsync(old);
    }

    // =========================================================================
    // Logical Pixel Canvas (scanline polygons, bezier curves, leaves, finials)
    // =========================================================================

    private sealed class PixelCanvas
    {
        private readonly int _w, _h;
        private readonly Color[] _skin;
        private readonly byte[] _glow;

        public PixelCanvas(int w, int h)
        {
            _w = w;
            _h = h;
            _skin = new Color[w * h];
            _glow = new byte[w * h];
        }

        public static Color Premul(Color c, float alpha)
        {
            float a = MathHelper.Clamp(alpha, 0f, 1f);
            return new Color((byte)(c.R * a), (byte)(c.G * a), (byte)(c.B * a), (byte)(255f * a));
        }

        public void Set(int x, int y, Color c)
        {
            if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return;
            _skin[y * _w + x] = c;
        }

        public void ClearPx(int x, int y)
        {
            if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return;
            int idx = y * _w + x;
            _skin[idx] = Color.Transparent;
            _glow[idx] = 0;
        }

        public bool IsOpaque(int x, int y)
        {
            if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return false;
            return _skin[y * _w + x].A > 20;
        }

        public void Blend(int x, int y, Color srcPremul)
        {
            if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return;
            int idx = y * _w + x;
            Color dst = _skin[idx];
            if (srcPremul.A == 255 || dst.A == 0)
            {
                _skin[idx] = srcPremul;
                return;
            }
            float inv = 1f - srcPremul.A / 255f;
            _skin[idx] = new Color(
                (byte)Math.Min(255, srcPremul.R + (int)(dst.R * inv)),
                (byte)Math.Min(255, srcPremul.G + (int)(dst.G * inv)),
                (byte)Math.Min(255, srcPremul.B + (int)(dst.B * inv)),
                (byte)Math.Min(255, srcPremul.A + (int)(dst.A * inv)));
        }

        public void Glow(int x, int y, byte strength)
        {
            if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return;
            int idx = y * _w + x;
            if (strength > _glow[idx]) _glow[idx] = strength;
        }

        public void Span(int x, int y, int width, Color c, bool blend = false)
        {
            if ((uint)y >= (uint)_h || width <= 0) return;
            int x0 = Math.Max(0, x);
            int x1 = Math.Min(_w, x + width);
            if (!blend)
            {
                int row = y * _w;
                for (int xx = x0; xx < x1; xx++) _skin[row + xx] = c;
            }
            else
            {
                for (int xx = x0; xx < x1; xx++) Blend(xx, y, c);
            }
        }

        public void Rect(int x, int y, int w, int h, Color c, bool blend = false)
        {
            int y0 = Math.Max(0, y);
            int y1 = Math.Min(_h, y + h);
            for (int yy = y0; yy < y1; yy++) Span(x, yy, w, c, blend);
        }

        public void Disc(int cx, int cy, float r, Color c, bool blend = false)
        {
            int ir = (int)MathF.Ceiling(r);
            float r2 = r * r;
            for (int dy = -ir; dy <= ir; dy++)
            {
                for (int dx = -ir; dx <= ir; dx++)
                {
                    if (dx * dx + dy * dy <= r2)
                    {
                        if (blend) Blend(cx + dx, cy + dy, c);
                        else Set(cx + dx, cy + dy, c);
                    }
                }
            }
        }

        public void GlowDisc(int cx, int cy, float r, byte strength)
        {
            int ir = (int)MathF.Ceiling(r);
            for (int dy = -ir; dy <= ir; dy++)
            {
                for (int dx = -ir; dx <= ir; dx++)
                {
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d <= r)
                    {
                        float f = 1f - (d / MathF.Max(0.5f, r)) * 0.55f;
                        Glow(cx + dx, cy + dy, (byte)(strength * f));
                    }
                }
            }
        }

        // Concave scanline polygon fill on logical grid
        public void Poly(Color c, bool blend, params int[] xy)
        {
            int n = xy.Length / 2;
            if (n < 3) return;
            int top = _h, bot = -1;
            for (int i = 1; i < xy.Length; i += 2)
            {
                if (xy[i] < top) top = xy[i];
                if (xy[i] > bot) bot = xy[i];
            }
            top = Math.Max(0, top);
            bot = Math.Min(_h, bot + 1);
            Span<float> hits = stackalloc float[n];
            for (int y = top; y < bot; y++)
            {
                int count = 0;
                for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                {
                    int ay = xy[i + 1], by = xy[j + 1];
                    if ((ay <= y) == (by <= y)) continue;
                    float x = xy[i] + (xy[j] - xy[i]) * ((y + 0.5f - ay) / (by - ay));
                    int at = count++;
                    while (at > 0 && hits[at - 1] > x) { hits[at] = hits[at - 1]; at--; }
                    hits[at] = x;
                }
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int x0 = (int)MathF.Round(hits[i]);
                    int x1 = (int)MathF.Round(hits[i + 1]);
                    if (x1 > x0) Span(x0, y, x1 - x0, c, blend);
                }
            }
        }

        public void Poly(Color c, params int[] xy) => Poly(c, false, xy);

        public void ClearPoly(params int[] xy)
        {
            int n = xy.Length / 2;
            if (n < 3) return;
            int top = _h, bot = -1;
            for (int i = 1; i < xy.Length; i += 2)
            {
                if (xy[i] < top) top = xy[i];
                if (xy[i] > bot) bot = xy[i];
            }
            top = Math.Max(0, top);
            bot = Math.Min(_h, bot + 1);
            Span<float> hits = stackalloc float[n];
            for (int y = top; y < bot; y++)
            {
                int count = 0;
                for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                {
                    int ay = xy[i + 1], by = xy[j + 1];
                    if ((ay <= y) == (by <= y)) continue;
                    float x = xy[i] + (xy[j] - xy[i]) * ((y + 0.5f - ay) / (by - ay));
                    int at = count++;
                    while (at > 0 && hits[at - 1] > x) { hits[at] = hits[at - 1]; at--; }
                    hits[at] = x;
                }
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int x0 = Math.Max(0, (int)MathF.Round(hits[i]));
                    int x1 = Math.Min(_w, (int)MathF.Round(hits[i + 1]));
                    for (int xx = x0; xx < x1; xx++) ClearPx(xx, y);
                }
            }
        }

        public void GlowPoly(byte strength, params int[] xy)
        {
            int n = xy.Length / 2;
            if (n < 3) return;
            int top = _h, bot = -1;
            for (int i = 1; i < xy.Length; i += 2)
            {
                if (xy[i] < top) top = xy[i];
                if (xy[i] > bot) bot = xy[i];
            }
            top = Math.Max(0, top);
            bot = Math.Min(_h, bot + 1);
            Span<float> hits = stackalloc float[n];
            for (int y = top; y < bot; y++)
            {
                int count = 0;
                for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                {
                    int ay = xy[i + 1], by = xy[j + 1];
                    if ((ay <= y) == (by <= y)) continue;
                    float x = xy[i] + (xy[j] - xy[i]) * ((y + 0.5f - ay) / (by - ay));
                    int at = count++;
                    while (at > 0 && hits[at - 1] > x) { hits[at] = hits[at - 1]; at--; }
                    hits[at] = x;
                }
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int x0 = Math.Max(0, (int)MathF.Round(hits[i]));
                    int x1 = Math.Min(_w, (int)MathF.Round(hits[i + 1]));
                    for (int xx = x0; xx < x1; xx++) Glow(xx, y, strength);
                }
            }
        }

        public void Line(float x0, float y0, float x1, float y1, float radius, Color c, bool blend = false)
        {
            float dx = x1 - x0, dy = y1 - y0;
            int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(dx), MathF.Abs(dy)) * 1.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int px = (int)MathF.Round(x0 + dx * t);
                int py = (int)MathF.Round(y0 + dy * t);
                if (radius <= 0.6f)
                {
                    if (blend) Blend(px, py, c);
                    else Set(px, py, c);
                }
                else
                {
                    Disc(px, py, radius, c, blend);
                }
            }
        }

        public void GlowLine(float x0, float y0, float x1, float y1, float radius, byte strength)
        {
            float dx = x1 - x0, dy = y1 - y0;
            int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(dx), MathF.Abs(dy)) * 1.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int px = (int)MathF.Round(x0 + dx * t);
                int py = (int)MathF.Round(y0 + dy * t);
                if (radius <= 0.6f) Glow(px, py, strength);
                else GlowDisc(px, py, radius, strength);
            }
        }

        public void QuadCurve(Vector2 p0, Vector2 p1, Vector2 p2, int steps, float radius, Color c, bool blend = false)
        {
            Vector2 prev = p0;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                Vector2 cur = u * u * p0 + 2f * u * t * p1 + t * t * p2;
                Line(prev.X, prev.Y, cur.X, cur.Y, radius, c, blend);
                prev = cur;
            }
        }

        public void GlowQuadCurve(Vector2 p0, Vector2 p1, Vector2 p2, int steps, float radius, byte strength)
        {
            Vector2 prev = p0;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                Vector2 cur = u * u * p0 + 2f * u * t * p1 + t * t * p2;
                GlowLine(prev.X, prev.Y, cur.X, cur.Y, radius, strength);
                prev = cur;
            }
        }

        // Crisp 3-value serrated Terraria botanical leaf with bold dark ink outline
        public void Leaf(float bx, float by, float angle, float len, float halfW, bool brightTip = false)
        {
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 b = new(bx, by);
            Vector2 tip = b + dir * len;
            Vector2 m1 = b + dir * (len * 0.34f) + perp * halfW;
            Vector2 m2 = b + dir * (len * 0.68f) + perp * (halfW * 0.62f);
            Vector2 n1 = b + dir * (len * 0.34f) - perp * halfW;
            Vector2 n2 = b + dir * (len * 0.68f) - perp * (halfW * 0.62f);

            // Outer dark ink silhouette
            Vector2 ob = b - dir * 1.2f;
            Vector2 ot = tip + dir * 1.6f;
            Poly(Ink,
                (int)ob.X, (int)ob.Y,
                (int)(m1.X + perp.X * 1.4f), (int)(m1.Y + perp.Y * 1.4f),
                (int)(m2.X + perp.X * 1.3f), (int)(m2.Y + perp.Y * 1.3f),
                (int)ot.X, (int)ot.Y,
                (int)(n2.X - perp.X * 1.3f), (int)(n2.Y - perp.Y * 1.3f),
                (int)(n1.X - perp.X * 1.4f), (int)(n1.Y - perp.Y * 1.4f));

            // Deep base fill
            Poly(LeafDeep,
                (int)b.X, (int)b.Y,
                (int)m1.X, (int)m1.Y,
                (int)m2.X, (int)m2.Y,
                (int)tip.X, (int)tip.Y,
                (int)n2.X, (int)n2.Y,
                (int)n1.X, (int)n1.Y);

            // Mid olive-blight upper blade
            Vector2 midL = b + dir * (len * 0.25f);
            Vector2 hiM = b + dir * (len * 0.42f) + perp * (halfW * 0.72f);
            Vector2 hiM2 = b + dir * (len * 0.72f) + perp * (halfW * 0.35f);
            Poly(LeafMid,
                (int)midL.X, (int)midL.Y,
                (int)hiM.X, (int)hiM.Y,
                (int)hiM2.X, (int)hiM2.Y,
                (int)tip.X, (int)tip.Y,
                (int)(b.X + dir.X * len * 0.55f), (int)(b.Y + dir.Y * len * 0.55f));

            // Lit ridge / sickly bright tip
            Line(b.X + dir.X * len * 0.35f + perp.X * 0.6f, b.Y + dir.Y * len * 0.35f + perp.Y * 0.6f,
                tip.X - dir.X * 1.2f, tip.Y - dir.Y * 1.2f, 0.5f, brightTip ? LeafBright : LeafMid);
            if (brightTip)
                Set((int)MathF.Round(tip.X - dir.X), (int)MathF.Round(tip.Y - dir.Y), LeafBright);
        }

        // Sharp oxidized gothic wrought-iron spire finial with needle tip & cross-florets
        public void Finial(int cx, int baseY, int height, int baseHalfW)
        {
            int tipY = baseY - height;
            // Ink outline spire body
            Poly(Ink,
                cx, tipY - 2,
                cx + baseHalfW + 2, baseY + 1,
                cx - baseHalfW - 2, baseY + 1);
            // Dark iron core
            Poly(IronDark,
                cx, tipY,
                cx + baseHalfW, baseY,
                cx - baseHalfW, baseY);
            // Left patina rim highlight
            Line(cx, tipY + 1, cx - Math.Max(1, baseHalfW - 1), baseY - 1, 0.5f, IronLight);
            Line(cx + 1, tipY + 4, cx + Math.Max(1, baseHalfW / 2), baseY - 1, 0.5f, IronMid);

            // Cross-floret barbs near upper third
            int barY1 = tipY + Math.Max(4, height / 3);
            int barW1 = Math.Max(3, baseHalfW + 2);
            Poly(Ink, cx - barW1 - 1, barY1, cx, barY1 - 2, cx + barW1 + 1, barY1, cx, barY1 + 2);
            Span(cx - barW1, barY1, barW1 * 2 + 1, IronMid);
            Set(cx - barW1 + 1, barY1 - 1, IronLight);
            Set(cx + barW1 - 1, barY1 - 1, IronLight);

            // Lower collar ring if tall
            if (height >= 18)
            {
                int barY2 = tipY + (height * 2) / 3;
                int barW2 = baseHalfW + 3;
                Rect(cx - barW2 - 1, barY2 - 1, barW2 * 2 + 3, 4, Ink);
                Span(cx - barW2, barY2, barW2 * 2 + 1, IronMid);
                Span(cx - barW2 + 1, barY2, Math.Max(1, barW2 - 1), IronLight);
            }
        }

        // Jagged pixel glass spiderweb crack
        public void GlassCrack(float x0, float y0, float x1, float y1, int seed, bool glowEdge)
        {
            const int segs = 5;
            float px = x0, py = y0;
            float dx = x1 - x0, dy = y1 - y0;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 2f) return;
            float nx = -dy / len, ny = dx / len;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                float j = (i == segs) ? 0f : (OrchardPx.Hash01(seed + i * 37) - 0.5f) * 6.5f;
                float cx = x0 + dx * t + nx * j;
                float cy = y0 + dy * t + ny * j;
                Line(px, py, cx, cy, 0.5f, Ink);
                Line(px + 1, py, cx + 1, cy, 0.4f, Premul(GlassGlint, 0.72f), true);
                if (glowEdge) GlowLine(px, py, cx, cy, 0.5f, 155);
                px = cx; py = cy;
            }
        }

        public (Texture2D skin, Texture2D glow) Bake(GraphicsDevice gd, int scale)
        {
            int bw = _w * scale;
            int bh = _h * scale;
            var skinBig = new Color[bw * bh];
            var glowBig = new Color[bw * bh];
            bool hasGlow = false;

            for (int y = 0; y < bh; y++)
            {
                int sy = (y / scale) * _w;
                int dy = y * bw;
                for (int x = 0; x < bw; x++)
                {
                    int src = sy + (x / scale);
                    skinBig[dy + x] = _skin[src];
                    byte g = _glow[src];
                    if (g > 0)
                    {
                        hasGlow = true;
                        glowBig[dy + x] = new Color(g, g, g, g);
                    }
                }
            }

            var skinTex = new Texture2D(gd, bw, bh);
            skinTex.SetData(skinBig);

            Texture2D glowTex = null;
            if (hasGlow)
            {
                glowTex = new Texture2D(gd, bw, bh);
                glowTex.SetData(glowBig);
            }
            return (skinTex, glowTex);
        }

        public Texture2D BakeSkinOnly(GraphicsDevice gd, int scale)
        {
            int bw = _w * scale;
            int bh = _h * scale;
            var skinBig = new Color[bw * bh];
            for (int y = 0; y < bh; y++)
            {
                int sy = (y / scale) * _w;
                int dy = y * bw;
                for (int x = 0; x < bw; x++)
                    skinBig[dy + x] = _skin[sy + (x / scale)];
            }
            var skinTex = new Texture2D(gd, bw, bh);
            skinTex.SetData(skinBig);
            return skinTex;
        }
    }

    // =========================================================================
    // 1. CURSED GOTHIC GLASS CONSERVATORY DOME (360 x 164 logical)
    // =========================================================================

    private static float DomeHalfWidth(float t)
    {
        // Pointed Gothic ogee profile: narrow crisp spire neck -> swelling curved vault -> broad eaves
        float s = MathHelper.Clamp(t, 0f, 1f);
        float arch = MathF.Pow(MathF.Sin(s * MathHelper.PiOver2), 0.76f);
        float ogeePinch = s < 0.22f ? (0.58f + 0.42f * (s / 0.22f)) : 1f;
        return 146f * arch * ogeePinch + 16f * (1f - s);
    }

    private static void BuildDome(GraphicsDevice gd)
    {
        var c = new PixelCanvas(DomeW, DomeH);
        const int cx = DomeW / 2; // 180
        const int vaultTop = 36;
        const int vaultBot = 126;
        const int vaultH = vaultBot - vaultTop;

        // 1. Translucent 3-value oxidized verdigris glass shell (allows Giant Silhouette to loom inside!)
        for (int y = vaultTop; y <= vaultBot; y++)
        {
            float t = (y - vaultTop) / (float)vaultH;
            int half = (int)MathF.Round(DomeHalfWidth(t));
            int x0 = cx - half;
            int x1 = cx + half;

            // Left-to-right directional lighting on glass panes (cool moonlight on left, ominous dark right)
            for (int x = x0; x <= x1; x++)
            {
                float u = (x - cx) / MathF.Max(1f, half); // -1..+1
                Color baseCol;
                float alpha;
                if (t < 0.24f)
                {
                    baseCol = GlassDeep;
                    alpha = 0.80f;
                }
                else if (u < -0.18f && t < 0.78f)
                {
                    baseCol = (u < -0.52f && t > 0.34f && t < 0.66f) ? GlassLight : GlassMid;
                    alpha = 0.62f;
                }
                else if (u > 0.36f)
                {
                    baseCol = GlassDeep;
                    alpha = 0.74f;
                }
                else
                {
                    baseCol = t > 0.72f ? GlassMid : GlassDeep;
                    alpha = 0.56f;
                }

                // Subtle clustered vertical pane variation
                int bay = (int)MathF.Floor((u + 1f) * 4.5f);
                if ((bay & 1) == 0 && t > 0.28f && t < 0.85f)
                    baseCol = Color.Lerp(baseCol, GlassLight, 0.22f);

                c.Set(x, y, PixelCanvas.Premul(baseCol, alpha));
            }
        }

        // Diagonal specular moonlight glints on intact glass bays
        for (int b = -3; b <= 2; b++)
        {
            if (b == 1) continue; // right breach area
            float gx = cx + b * 32f - 10f;
            float gy = vaultTop + 26f + MathF.Abs(b) * 7f;
            c.Line(gx, gy, gx - 10f, gy + 18f, 0.7f, PixelCanvas.Premul(GlassGlint, 0.44f), true);
            c.Line(gx + 5f, gy + 3f, gx - 3f, gy + 16f, 0.5f, PixelCanvas.Premul(GlassGlint, 0.28f), true);
        }

        // 2. Carve jagged SHATTERED BREACH VOIDS in the glass so night sky & reaching Giant burst through!
        // Primary upper-right breach (where the giant's right claw reaches out!)
        c.ClearPoly(
            218, 56, 240, 48, 262, 62, 276, 84, 270, 108,
            246, 118, 224, 112, 212, 92, 222, 74);
        // Secondary lower-left fracture (where giant left talon grips the eaves)
        c.ClearPoly(
            78, 86, 98, 78, 114, 92, 110, 116, 92, 124, 72, 110);
        // Small missing skylight cell near upper left
        c.ClearPoly(
            132, 48, 148, 44, 152, 60, 138, 66, 128, 58);

        // Glowing cracked edges & jagged glass daggers framing the breaches
        c.GlowPoly(150, 218, 56, 240, 48, 262, 62, 276, 84, 270, 108, 246, 118, 224, 112, 212, 92);
        c.ClearPoly(222, 60, 240, 53, 258, 65, 270, 84, 265, 104, 245, 113, 227, 108, 217, 91, 226, 75);
        c.GlowPoly(130, 78, 86, 98, 78, 114, 92, 110, 116, 92, 124, 72, 110);
        c.ClearPoly(82, 90, 97, 83, 109, 94, 106, 112, 92, 119, 77, 108);

        // Broken triangular glass shards pointing inward into the breaches
        int[][] shards =
        {
            new[] { 216, 58, 232, 68, 222, 76 },
            new[] { 244, 49, 250, 68, 259, 60 },
            new[] { 275, 84, 258, 92, 271, 104 },
            new[] { 228, 112, 236, 98, 244, 116 },
            new[] { 80, 88, 94, 96, 86, 104 },
            new[] { 112, 94, 100, 104, 108, 114 },
        };
        foreach (int[] s in shards)
        {
            c.Poly(Ink, s[0] - 1, s[1] - 1, s[2] + 1, s[3] + 1, s[4] - 1, s[5] + 1);
            c.Poly(PixelCanvas.Premul(GlassLight, 0.85f), true, s);
            c.Line(s[0], s[1], s[2], s[3], 0.5f, GlassGlint);
            c.GlowLine(s[0], s[1], s[2], s[3], 0.6f, 175);
        }

        // Spiderweb cracks spidering out from intact cells
        c.GlassCrack(196, 54, 220, 74, 11, true);
        c.GlassCrack(168, 66, 134, 88, 23, false);
        c.GlassCrack(114, 92, 146, 112, 37, true);
        c.GlassCrack(272, 96, 304, 114, 51, true);
        c.GlassCrack(54, 92, 78, 104, 67, false);
        c.GlassCrack(180, 78, 162, 106, 83, false);

        // 3. Arched Gothic Horizontal Transom Bands + Pointed Lancet Tracery Arcades
        float[] ringT = { 0.30f, 0.64f, 0.95f };
        for (int r = 0; r < ringT.Length; r++)
        {
            float rt = ringT[r];
            int ry = vaultTop + (int)(vaultH * rt);
            int rHalf = (int)MathF.Round(DomeHalfWidth(rt));
            int thick = r == 2 ? 4 : 2;
            // Draw transom with breach gap on right if r == 1
            for (int x = cx - rHalf - 2; x <= cx + rHalf + 2; x++)
            {
                if (r == 1 && x > 224 && x < 268) continue; // snapped rib across main breach!
                int sag = (int)MathF.Round(MathF.Cos((x - cx) / MathF.Max(1f, rHalf) * MathHelper.PiOver2) * 3f);
                int yy = ry + sag;
                c.Rect(x, yy - 1, 1, thick + 2, Ink);
                c.Rect(x, yy, 1, thick, IronDark);
                c.Set(x, yy, IronLight);
                if (r == 2)
                {
                    c.Set(x, yy + 1, IronMid);
                    c.Set(x, yy + 2, IronDeep);
                }
            }
        }

        // Pointed Gothic Lancet Arch Tracery along lower clerestory gallery (y = 98..126)
        const int bays = 12;
        for (int i = 0; i < bays; i++)
        {
            float u0 = -0.92f + (1.84f * i) / bays;
            float u1 = -0.92f + (1.84f * (i + 1)) / bays;
            float um = (u0 + u1) * 0.5f;
            float x0 = cx + u0 * 144f;
            float x1 = cx + u1 * 144f;
            float xm = cx + um * 144f;
            if (xm > 226 && xm < 266) continue; // broken gallery bay!
            float botY = vaultBot;
            float archTopY = vaultBot - 22f;
            c.QuadCurve(new Vector2(x0, botY), new Vector2(x0 + 2, archTopY + 5), new Vector2(xm, archTopY), 10, 1.1f, Ink);
            c.QuadCurve(new Vector2(x1, botY), new Vector2(x1 - 2, archTopY + 5), new Vector2(xm, archTopY), 10, 1.1f, Ink);
            c.QuadCurve(new Vector2(x0, botY), new Vector2(x0 + 2, archTopY + 5), new Vector2(xm, archTopY), 10, 0.5f, IronMid);
            c.QuadCurve(new Vector2(x1, botY), new Vector2(x1 - 2, archTopY + 5), new Vector2(xm, archTopY), 10, 0.5f, IronMid);
            // Tiny gothic trefoil eyelet inside each pointed arch apex
            c.Disc((int)xm, (int)archTopY + 6, 1.4f, Ink);
            c.Set((int)xm, (int)archTopY + 6, IronLight);
            c.Glow((int)xm, (int)archTopY + 6, 110);
        }

        // 4. Curved Oxidized Gothic Iron Ribs (following true pointed ogee arch!)
        const int ribCount = 11;
        for (int i = 0; i < ribCount; i++)
        {
            float u = -1f + 2f * (i / (float)(ribCount - 1));
            bool snappedRib = i is 7 or 8; // right-breach snapped iron ribs!
            Vector2 prev = new(cx + u * 16f, vaultTop);
            for (int s = 1; s <= 18; s++)
            {
                float t = s / 18f;
                float half = DomeHalfWidth(t);
                Vector2 cur = new(cx + u * half, vaultTop + t * vaultH);
                if (snappedRib && s >= (i == 7 ? 6 : 5) && s <= (i == 7 ? 13 : 14))
                {
                    if (s == (i == 7 ? 6 : 5))
                    {
                        // Snapped upper jagged rib stub curling outward
                        float curlX = i == 7 ? 10f : 7f;
                        c.Line(prev.X, prev.Y, prev.X + curlX, prev.Y + 8, 2.0f, Ink);
                        c.Line(prev.X, prev.Y, prev.X + curlX, prev.Y + 8, 1.0f, IronMid);
                    }
                    else if (s == (i == 7 ? 13 : 14))
                    {
                        // Lower twisted rib stub jutting upward
                        float curlX = i == 7 ? -6f : 5f;
                        c.Line(cur.X, cur.Y, cur.X + curlX, cur.Y - 11, 2.0f, Ink);
                        c.Line(cur.X, cur.Y, cur.X + curlX, cur.Y - 11, 1.0f, IronMid);
                    }
                    prev = cur;
                    continue;
                }
                float wRib = (i == 0 || i == ribCount - 1 || i == ribCount / 2) ? 2.2f : 1.5f;
                c.Line(prev.X, prev.Y, cur.X, cur.Y, wRib + 1.0f, Ink);
                c.Line(prev.X, prev.Y, cur.X, cur.Y, wRib, IronDark);
                c.Line(prev.X - 0.8f, prev.Y, cur.X - 0.8f, cur.Y, 0.5f, IronLight);
                // Luminous sap veins threading along alternating ribs
                if ((i % 2 == 0) && s >= 3)
                    c.GlowLine(prev.X, prev.Y, cur.X, cur.Y, 0.6f, (byte)(i == 5 ? 210 : 145));
                prev = cur;
            }
        }

        // 5. Central Pointed Gothic Lantern Cupola & Tall Oxidized Finial Spire (x = 180, y = 2..40)
        // Cupola base drum
        c.Poly(Ink, cx - 22, 41, cx - 18, 24, cx + 18, 24, cx + 22, 41);
        c.Poly(IronDark, cx - 20, 40, cx - 16, 25, cx + 16, 25, cx + 20, 40);
        c.Poly(IronMid, cx - 18, 39, cx - 14, 26, cx - 4, 26, cx - 6, 39);
        // Pointed cupola pitched cap
        c.Poly(Ink, cx - 20, 25, cx, 13, cx + 20, 25);
        c.Poly(IronDark, cx - 17, 24, cx, 15, cx + 17, 24);
        c.Poly(IronMid, cx - 15, 24, cx, 15, cx - 2, 24);
        c.Line(cx, 15, cx - 14, 24, 0.6f, IronLight);
        // Glowing arched lantern slits inside cupola
        for (int sl = -2; sl <= 2; sl++)
        {
            int sx = cx + sl * 6;
            c.Rect(sx - 1, 28, 3, 10, Ink);
            c.Rect(sx, 29, 1, 8, WoundAmber);
            c.GlowLine(sx, 29, sx, 37, 1.0f, 235);
        }
        // Central needle finial & flanking cupola pinnacles
        c.Finial(cx, 16, 15, 3);
        c.Finial(cx - 18, 27, 12, 2);
        c.Finial(cx + 18, 27, 12, 2);
        // Ornate spiked gothic ridge cresting along upper shoulders
        for (int s = -1; s <= 1; s += 2)
        {
            c.Finial(cx + s * 64, 52, 13, 2);
            c.Finial(cx + s * 108, 76, 12, 2);
        }

        // 6. Flanking Buttressed Gothic Corner Turrets (Asymmetrical: Left intact, Right cracked & leaning!)
        // Left intact turret (x = 20..44, y = 78..134)
        c.Poly(Ink, 18, 134, 21, 92, 46, 92, 49, 134);
        c.Poly(IronDark, 20, 132, 23, 94, 44, 94, 47, 132);
        c.Poly(IronMid, 22, 130, 25, 95, 33, 95, 32, 130);
        // Pointed turret spire roof
        c.Poly(Ink, 17, 95, 33, 72, 49, 95);
        c.Poly(IronDark, 20, 94, 33, 74, 46, 94);
        c.Poly(IronLight, 22, 93, 33, 75, 31, 93);
        c.Finial(33, 74, 18, 3);
        // Glowing lancet window in left turret
        c.Rect(30, 104, 6, 18, Ink);
        c.Rect(31, 106, 4, 15, GlassMid);
        c.GlowLine(33, 107, 33, 119, 1.1f, 165);

        // Right cracked & leaning turret (tilted outward by 6px for strong asymmetry!)
        c.Poly(Ink, 312, 134, 316, 92, 340, 94, 344, 134);
        c.Poly(IronDark, 314, 132, 318, 94, 338, 96, 342, 132);
        c.Poly(IronMid, 316, 130, 320, 96, 327, 96, 325, 130);
        // Leaning broken roof + crooked finial
        c.Poly(Ink, 312, 95, 332, 74, 346, 97);
        c.Poly(IronDark, 315, 94, 331, 76, 343, 96);
        c.Line(331, 76, 336, 56, 2.0f, Ink);
        c.Line(331, 76, 336, 56, 1.0f, IronLight);
        c.Line(330, 64, 339, 66, 0.8f, IronMid);
        c.Rect(325, 106, 6, 16, Ink);
        c.Rect(326, 108, 4, 13, WoundCrimson);
        c.GlowLine(328, 109, 328, 119, 1.1f, 185);

        // 7. Jagged Lower Eaves, Hanging Broken Glass Daggers & Wrought-Iron Fangs (y = 124..158)
        for (int i = 0; i < 24; i++)
        {
            float u = -0.94f + 1.88f * (i / 23f);
            int tx = cx + (int)(u * 150f);
            float hRand = OrchardPx.Hash01(i * 41 + 9);
            int drop = 8 + (int)(hRand * 22f) + ((i % 5 == 0) ? 8 : 0);
            int tipX = tx + (int)((OrchardPx.Hash01(i * 17 + 3) - 0.5f) * 6f);
            bool isGlass = (i % 3 != 0);
            c.Poly(Ink, tx - 3, vaultBot - 1, tx + 3, vaultBot - 1, tipX, vaultBot + drop + 2);
            c.Poly(isGlass ? GlassMid : IronDark, tx - 2, vaultBot, tx + 2, vaultBot, tipX, vaultBot + drop);
            c.Line(tx - 1, vaultBot, tipX, vaultBot + drop - 2, 0.5f, isGlass ? GlassGlint : IronLight);
            if (isGlass && i % 4 == 1)
                c.GlowLine(tx, vaultBot + 2, tipX, vaultBot + drop - 1, 0.5f, 140);
        }

        // 8. Heavy Botanical Overgrowth: Twisted Deadwood Vines & 3-Value Serrated Leaf Clusters
        // Vine 1: Coiling up left turret & across lower-left dome vault
        Vector2[] v1 = { new(24, 132), new(44, 106), new(78, 96), new(118, 76), new(158, 46), new(180, 36) };
        PaintOvergrowthVine(c, v1, 2.2f, 101);
        // Vine 2: Erupting wildly out of the right shattered breach & draping across right turret!
        Vector2[] v2 = { new(226, 76), new(252, 62), new(284, 78), new(314, 102), new(336, 130) };
        PaintOvergrowthVine(c, v2, 2.4f, 207);
        // Vine 3: Hanging central-left ragged garland under eaves
        Vector2[] v3 = { new(126, 122), new(148, 136), new(176, 128), new(202, 140), new(224, 122) };
        PaintOvergrowthVine(c, v3, 1.8f, 313);

        // Dense asymmetric leaf-cluster garlands crowning key joints
        c.Leaf(38, 94, -2.1f, 14, 4.5f, true);
        c.Leaf(42, 98, -1.4f, 12, 4f, false);
        c.Leaf(28, 102, 2.4f, 13, 4f, false);
        c.Leaf(158, 42, -2.5f, 15, 4.5f, true);
        c.Leaf(166, 38, -1.8f, 13, 4f, false);
        c.Leaf(248, 60, -0.7f, 16, 5f, true);
        c.Leaf(262, 66, -0.2f, 15, 4.5f, true);
        c.Leaf(238, 56, -1.2f, 13, 4f, false);
        c.Leaf(314, 98, -0.4f, 14, 4.5f, true);
        c.Leaf(322, 104, 0.3f, 13, 4f, false);

        (DomeSkin, DomeGlow) = c.Bake(gd, BakeScale);
    }

    private static void PaintOvergrowthVine(PixelCanvas c, Vector2[] pts, float thick, int seed)
    {
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector2 a = pts[i], b = pts[i + 1];
            Vector2 mid = (a + b) * 0.5f + new Vector2(0f, (i % 2 == 0 ? -5f : 6f));
            c.QuadCurve(a, mid, b, 12, thick + 1.0f, Ink);
            c.QuadCurve(a, mid, b, 12, thick, BarkDark);
            c.QuadCurve(a - Vector2.UnitY, mid - Vector2.UnitY, b - Vector2.UnitY, 12, MathF.Max(0.6f, thick * 0.55f), BarkMid);

            // Alternating crisp serrated leaf clusters along vine
            float ang = (b - a).ToRotation();
            float s1 = (i % 2 == 0) ? -0.95f : 0.95f;
            c.Leaf(mid.X, mid.Y, ang + s1, 10f + (i % 3) * 2f, 3.6f, (i + seed) % 3 == 0);
            Vector2 q3 = Vector2.Lerp(mid, b, 0.55f);
            c.Leaf(q3.X, q3.Y, ang - s1 * 0.85f, 9f, 3.2f, false);
        }
    }

    // =========================================================================
    // 2. DISTANT GOTHIC CONSERVATORY WING PAVILION (116 x 92 logical)
    // =========================================================================

    private static void BuildWing(GraphicsDevice gd)
    {
        var c = new PixelCanvas(WingW, WingH);
        const int cx = WingW / 2; // 58

        // Main gothic conservatory wing wall & pointed mansard glass roof
        c.Poly(Ink, 12, 88, 16, 46, 36, 24, 58, 16, 80, 24, 100, 46, 104, 88);
        c.Poly(PixelCanvas.Premul(GlassDeep, 0.72f), false, 15, 86, 19, 47, 37, 26, 58, 19, 79, 26, 97, 47, 101, 86);
        // Lighter moonlight left slope
        c.Poly(PixelCanvas.Premul(GlassMid, 0.55f), true, 19, 86, 22, 48, 38, 28, 56, 21, 56, 86);

        // Broken missing glass cell on upper right roof
        c.ClearPoly(68, 30, 84, 34, 88, 50, 72, 48);
        c.GlassCrack(68, 30, 56, 46, 91, true);

        // Flying buttress legs flanking the wing
        c.Poly(Ink, 4, 88, 14, 56, 20, 56, 14, 88);
        c.Poly(IronDark, 6, 87, 15, 58, 18, 58, 12, 87);
        c.Poly(Ink, 112, 88, 102, 56, 96, 56, 102, 88);
        c.Poly(IronDark, 110, 87, 101, 58, 98, 58, 104, 87);

        // Tall arched lancet windows & iron mullions
        for (int i = -2; i <= 2; i++)
        {
            int mx = cx + i * 16;
            int topY = 21 + Math.Abs(i) * 7;
            c.Line(mx, 87, mx, topY, 1.5f, Ink);
            c.Line(mx, 87, mx, topY, 0.7f, IronMid);
            if (i < 2)
            {
                int ax = mx + 8;
                c.QuadCurve(new Vector2(mx, 60), new Vector2(mx + 2, 46), new Vector2(ax, 42), 8, 1.0f, Ink);
                c.QuadCurve(new Vector2(mx + 16, 60), new Vector2(mx + 14, 46), new Vector2(ax, 42), 8, 1.0f, Ink);
                c.Line(ax, 48, ax, 80, 1.4f, PixelCanvas.Premul(GlassLight, 0.32f), true);
                if (i is -1 or 0)
                    c.GlowLine(ax, 52, ax, 74, 1.4f, 130);
            }
        }
        // Horizontal gothic cornice transoms
        c.Rect(16, 46, 84, 4, Ink);
        c.Rect(17, 47, 82, 2, IronMid);
        c.Rect(14, 68, 88, 3, Ink);
        c.Rect(15, 69, 86, 1, IronDark);

        // Pointed Gothic Finials along roof ridge
        c.Finial(cx, 19, 17, 3);
        c.Finial(36, 27, 12, 2);
        c.Finial(80, 27, 12, 2);

        // Climbing vine silhouette & jagged leaves on left buttress
        c.QuadCurve(new Vector2(10, 86), new Vector2(20, 62), new Vector2(36, 36), 12, 1.8f, Ink);
        c.QuadCurve(new Vector2(10, 86), new Vector2(20, 62), new Vector2(36, 36), 12, 1.0f, BarkDark);
        c.Leaf(22, 62, -2.2f, 10, 3.2f, false);
        c.Leaf(30, 48, -1.6f, 11, 3.4f, true);
        c.Leaf(76, 42, -0.5f, 10, 3.2f, false);

        (WingSkin, WingGlow) = c.Bake(gd, BakeScale);
    }

    // =========================================================================
    // 3. CANOPY GIANT SILHOUETTE (208 x 136 logical) & REACHING CLAW (84 x 80)
    // =========================================================================

    private static void BuildGiant(GraphicsDevice gd)
    {
        var c = new PixelCanvas(GiantW, GiantH);

        // Massive asymmetrical hunched shoulders & upper rib-torso looming behind the glass
        c.Poly(ShadowGiant,
            24, 132, 16, 94, 28, 62, 54, 46, 82, 42,
            122, 48, 158, 56, 186, 76, 192, 112, 178, 134,
            138, 134, 104, 128, 68, 134);
        // Backlit oxidized rim along hunched left shoulder & spine
        c.Poly(ShadowGiantMid,
            24, 116, 22, 92, 34, 65, 58, 50, 84, 46,
            118, 52, 152, 62, 176, 82, 174, 118, 140, 122, 98, 116, 56, 122);
        c.QuadCurve(new Vector2(26, 94), new Vector2(38, 58), new Vector2(78, 46), 14, 1.6f, ShadowGiantRim);
        c.QuadCurve(new Vector2(128, 52), new Vector2(162, 60), new Vector2(184, 82), 12, 1.2f, ShadowGiantRim);

        // Jagged thorny shoulder ridges & branch-spurs erupting from left hunch
        c.Poly(ShadowGiant, 28, 66, 12, 42, 36, 52);
        c.Poly(ShadowGiant, 46, 52, 36, 24, 60, 44);
        c.Poly(ShadowGiant, 154, 58, 176, 36, 170, 64);

        // Gargantuan Crowned Antlered Head (tilted ominously left, faceless with hollow crown)
        c.Poly(ShadowGiant,
            78, 54, 74, 30, 86, 16, 104, 14, 120, 22, 124, 44, 114, 58, 92, 60);
        c.Poly(ShadowGiantMid,
            82, 50, 79, 32, 89, 20, 103, 18, 114, 26, 116, 44, 106, 52);
        // Sweeping crooked branch-antlers reaching into cupola
        c.QuadCurve(new Vector2(84, 24), new Vector2(60, 14), new Vector2(46, 2), 12, 2.4f, ShadowGiant);
        c.Line(64, 14, 58, 4, 1.6f, ShadowGiant);
        c.QuadCurve(new Vector2(114, 24), new Vector2(138, 16), new Vector2(156, 6), 12, 2.2f, ShadowGiant);
        c.Line(134, 16, 144, 4, 1.5f, ShadowGiant);

        // Hollow burning crown slits & gaping mandible glow inside giant silhouette
        for (int s = -1; s <= 1; s++)
        {
            int sx = 98 + s * 7;
            c.Rect(sx - 1, 28, 3, 13, Ink);
            c.GlowLine(sx, 29, sx, 40, 1.2f, (byte)(s == 0 ? 255 : 210));
        }
        // Lower glowing jaw cleft
        c.GlowPoly(200, 88, 48, 100, 45, 112, 49, 106, 56, 94, 56);

        // Massive diagonal luminous rib-cavity pulsing deep inside chest
        c.Poly(Ink, 76, 70, 96, 66, 124, 80, 130, 108, 112, 122, 86, 114, 72, 92);
        c.GlowPoly(220, 82, 74, 98, 71, 119, 84, 123, 105, 110, 116, 90, 108, 78, 92);
        c.GlowPoly(255, 92, 82, 106, 82, 114, 98, 102, 106, 88, 96);

        // Dark silhouetted ribs crossing over the luminous chest cavity
        for (int r = 0; r < 4; r++)
        {
            int ry = 76 + r * 10;
            c.Line(72, ry - 2, 98, ry + 4, 2.0f, ShadowGiant);
            c.Line(132, ry - 3, 108, ry + 5, 2.0f, ShadowGiant);
        }

        // Massive arms sweeping outward toward the shattered dome breaches
        c.QuadCurve(new Vector2(32, 88), new Vector2(14, 106), new Vector2(6, 128), 12, 7.5f, ShadowGiant);
        c.QuadCurve(new Vector2(174, 86), new Vector2(194, 104), new Vector2(202, 128), 12, 7.5f, ShadowGiant);

        (GiantSkin, GiantGlow) = c.Bake(gd, BakeScale);
    }

    private static void BuildClaw(GraphicsDevice gd)
    {
        // Colossal gnarled botanical talon hand reaching OUT through the shattered dome panes
        var c = new PixelCanvas(ClawW, ClawH);

        // Heavy gnarled wrist & knotted palm emerging from upper-left of canvas
        c.Poly(Ink, 4, 4, 30, 2, 52, 22, 56, 40, 36, 48, 16, 36, 2, 18);
        c.Poly(BarkDeep, 7, 7, 28, 6, 48, 24, 52, 38, 36, 45, 18, 34, 6, 18);
        c.Poly(BarkDark, 10, 9, 27, 9, 44, 24, 44, 36, 28, 38, 14, 26);
        // Oxidized iron knuckle bands clamping the wrist
        c.Poly(Ink, 12, 10, 34, 18, 28, 28, 8, 18);
        c.Poly(IronDark, 14, 12, 31, 19, 26, 25, 11, 17);
        c.Line(14, 13, 29, 19, 0.7f, IronLight);

        // Four long crooked asymmetrical thorny fingers clawing downward/outward
        (Vector2 root, Vector2 mid, Vector2 tip, float thick)[] fingers =
        {
            (new(18, 34), new(10, 52), new(18, 72), 3.6f), // inner thumb-claw hooking right
            (new(30, 40), new(30, 58), new(26, 76), 4.0f), // index talon
            (new(42, 38), new(50, 56), new(46, 76), 4.2f), // longest middle talon
            (new(50, 30), new(66, 44), new(72, 64), 3.4f), // splayed outer pinky talon
        };

        for (int i = 0; i < fingers.Length; i++)
        {
            var f = fingers[i];
            c.QuadCurve(f.root, f.mid, f.tip, 12, f.thick + 1.2f, Ink);
            c.QuadCurve(f.root, f.mid, f.tip, 12, f.thick * 0.85f, BarkDeep);
            c.QuadCurve(f.root - Vector2.UnitX, f.mid - Vector2.UnitX, f.tip, 12, f.thick * 0.45f, BarkMid);
            // Razor thorn barb at knuckle
            Vector2 barb = f.mid + new Vector2(i == 0 ? -5 : 5, -3);
            c.Line(f.mid.X, f.mid.Y, barb.X, barb.Y, 1.4f, Ink);
            c.Line(f.mid.X, f.mid.Y, barb.X, barb.Y, 0.6f, BarkLight);
            // Glowing sap vein along finger tip
            c.GlowLine(f.mid.X, f.mid.Y, f.tip.X, f.tip.Y, 1.1f, (byte)(i == 2 ? 245 : 195));
            c.Set((int)f.tip.X, (int)f.tip.Y, WoundCore);
        }

        // Clinging serrated mossy leaves draped over wrist
        c.Leaf(22, 16, -0.5f, 14, 4.2f, true);
        c.Leaf(14, 24, 2.2f, 12, 3.8f, false);
        c.Leaf(38, 24, -0.2f, 13, 3.8f, true);

        (ClawSkin, ClawGlow) = c.Bake(gd, BakeScale);
    }

    // =========================================================================
    // 4. ORGANIC GARGANTUAN AVATAR (OrchardColossus) ARTICULATED SPRITES
    // =========================================================================

    private static void BuildBossTorso(GraphicsDevice gd)
    {
        // Strong asymmetrical jagged silhouette:
        // Left shoulder = towering hunched oxidized gothic iron pauldron + 3-tier leaf mantle + broken glass crest
        // Right shoulder = lower gnarled bark-rib hunch + jutting bone-wood clavicle spur
        // Center = diagonal torn luminous wound cavity
        // Bottom = tapered jagged bark keel + hanging serrated leaf skirt
        var c = new PixelCanvas(BossTorsoW, BossTorsoH);

        // 1. Back shadow leaf-frond fan framing left & upper-left silhouette
        c.Leaf(22, 24, -2.55f, 22, 6.2f, true);
        c.Leaf(28, 18, -2.05f, 20, 5.6f, false);
        c.Leaf(18, 36, -2.95f, 19, 5.4f, false);
        c.Leaf(66, 28, -0.45f, 16, 4.6f, false);
        c.Leaf(72, 38, 0.15f, 15, 4.4f, true);

        // 2. Massive asymmetrical deadwood-and-iron torso mass (NOT a rectangle!)
        c.Poly(Ink,
            16, 26, 32, 14, 54, 16, 70, 26, 78, 42,
            72, 64, 62, 82, 48, 94, 34, 86, 22, 70, 12, 48);
        c.Poly(BarkDeep,
            19, 28, 33, 17, 53, 19, 68, 28, 75, 43,
            69, 63, 60, 80, 48, 91, 36, 84, 25, 68, 15, 48);
        c.Poly(BarkDark,
            23, 30, 35, 20, 52, 22, 65, 31, 70, 44,
            65, 62, 56, 76, 46, 86, 37, 79, 27, 64, 19, 47);

        // 3. Towering Left Hunched Oxidized Gothic Iron Pauldron Armor Segments
        // Lower pauldron tier
        c.Poly(Ink, 8, 44, 14, 24, 34, 14, 44, 22, 40, 42, 20, 50);
        c.Poly(IronDark, 11, 43, 16, 26, 33, 17, 41, 23, 38, 40, 21, 47);
        c.Poly(IronMid, 13, 41, 18, 27, 33, 18, 38, 24, 34, 34, 20, 42);
        c.Line(17, 26, 33, 18, 1.0f, IronLight);
        c.Line(12, 41, 17, 26, 0.8f, IronLight);
        // Jagged gothic battlements / spiked ridge along pauldron rim
        c.Poly(Ink, 14, 25, 10, 14, 20, 19, 24, 8, 31, 15, 38, 11, 39, 20);
        c.Poly(IronMid, 15, 24, 12, 16, 20, 20, 24, 11, 30, 16, 36, 13, 37, 20);
        c.Line(24, 11, 24, 18, 0.6f, IronLight);
        // Wedged cracked verdigris stained-glass shard jutting from shoulder
        c.Poly(Ink, 18, 18, 28, 3, 36, 14);
        c.Poly(GlassMid, 20, 17, 28, 6, 34, 14);
        c.Line(21, 16, 28, 6, 0.7f, GlassGlint);
        c.GlowLine(24, 13, 28, 7, 0.7f, 150);

        // 4. Right Twisted Shoulder Bark-Rib Armor & Jutting Clavicle Spur
        c.Poly(Ink, 54, 20, 74, 22, 86, 32, 76, 44, 60, 38);
        c.Poly(BarkMid, 56, 22, 72, 24, 82, 32, 74, 41, 61, 36);
        c.Poly(BarkLight, 58, 23, 72, 25, 80, 31, 68, 30);
        // Jagged oxidized iron collar bracket on right shoulder
        c.Poly(Ink, 56, 24, 68, 28, 66, 38, 54, 34);
        c.Poly(IronDark, 58, 26, 66, 29, 64, 36, 56, 33);
        c.Line(58, 26, 66, 29, 0.6f, IronLight);

        // 5. Layered Mid-Chest Botanical Leaves overlapping shoulder seam
        c.Leaf(24, 42, 2.55f, 16, 4.8f, true);
        c.Leaf(30, 34, 2.15f, 14, 4.2f, false);
        c.Leaf(18, 50, 2.85f, 14, 4.0f, false);
        c.Leaf(66, 46, 0.45f, 13, 3.8f, true);

        // 6. THE LUMINOUS WOUND — Diagonal Jagged Torn Cleft across the Chest!
        // Dark torn flesh-bark margin
        c.Poly(Ink,
            30, 34, 42, 28, 56, 36, 64, 52, 62, 72,
            50, 82, 36, 74, 28, 56);
        // Deep crimson wound rim
        c.Poly(WoundDeep,
            33, 36, 43, 31, 54, 38, 61, 52, 59, 69,
            49, 78, 38, 71, 31, 55);
        // Glowing molten amber-crimson interior (plus full dynamic Glow mask for Exposed cyan flip!)
        c.Poly(WoundCrimson,
            35, 39, 44, 35, 52, 41, 58, 53, 55, 67,
            48, 73, 40, 67, 34, 54);
        c.Poly(WoundAmber,
            38, 42, 45, 39, 51, 45, 54, 55, 51, 65,
            46, 68, 41, 62, 37, 53);
        c.Poly(WoundCore,
            41, 47, 46, 44, 50, 50, 49, 60, 44, 61, 40, 54);

        // Emissive intensity mask on the luminous wound + radiating sap cracks
        c.GlowPoly(185, 33, 36, 43, 31, 54, 38, 61, 52, 59, 69, 49, 78, 38, 71, 31, 55);
        c.GlowPoly(255, 38, 42, 45, 39, 51, 45, 54, 55, 51, 65, 46, 68, 41, 62, 37, 53);
        // Radiating glowing fissures cracking into the bark armor
        c.GlowLine(34, 42, 22, 38, 0.7f, 165);
        c.GlowLine(58, 46, 70, 42, 0.7f, 165);
        c.GlowLine(54, 70, 64, 78, 0.7f, 155);
        c.GlowLine(38, 70, 28, 78, 0.7f, 155);

        // Jagged dark thorn-teeth biting into the edges of the wound cleft
        int[] teeth = { 34, 44, 40, 47, 35, 52,   55, 46, 49, 50, 56, 54,   37, 60, 42, 62, 39, 66,   54, 60, 48, 63, 52, 68 };
        for (int i = 0; i < teeth.Length; i += 6)
        {
            c.Poly(Ink, teeth[i], teeth[i + 1], teeth[i + 2], teeth[i + 3], teeth[i + 4], teeth[i + 5]);
            c.Set(teeth[i], teeth[i + 1] + 1, BarkLight);
        }

        // 7. Tapered Jagged Pelvic Keel & Layered Hanging Leaf-Skirt
        c.Poly(Ink, 34, 78, 58, 78, 52, 95, 44, 98, 38, 92);
        c.Poly(IronDark, 37, 80, 55, 80, 50, 93, 44, 95, 40, 90);
        c.Line(40, 81, 44, 94, 0.7f, IronLight);
        // Overlapping serrated leaves framing the pelvis asymmetrically
        c.Leaf(34, 76, 2.05f, 15, 4.4f, false);
        c.Leaf(26, 68, 2.35f, 14, 4.2f, true);
        c.Leaf(58, 76, 1.05f, 16, 4.4f, true);
        c.Leaf(64, 68, 0.75f, 14, 4.0f, false);

        (BossTorsoSkin, BossTorsoGlow) = c.Bake(gd, BakeScale);
    }

    private static void BuildBossFlaps(GraphicsDevice gd)
    {
        // Articulated Left & Right Armored Rib-Carapace Doors that pry open over the luminous wound!
        // Left Flap (heavier oxidized iron rib-plate + creeping leaf)
        var cl = new PixelCanvas(BossFlapW, BossFlapH);
        cl.Poly(Ink, 2, 4, 22, 2, 28, 10, 24, 22, 28, 34, 18, 42, 4, 36, 2, 18);
        cl.Poly(IronDark, 5, 7, 20, 5, 25, 11, 21, 22, 25, 33, 17, 39, 6, 34, 5, 18);
        // Three curved raised bark-iron ribs across the door
        for (int r = 0; r < 3; r++)
        {
            int ry = 10 + r * 11;
            cl.Line(6, ry, 23, ry + 3, 2.2f, Ink);
            cl.Line(6, ry, 22, ry + 3, 1.3f, r == 0 ? IronMid : BarkMid);
            cl.Line(7, ry - 1, 20, ry + 2, 0.5f, r == 0 ? IronLight : BarkLight);
        }
        cl.Leaf(8, 24, 2.4f, 10, 3.2f, true);
        BossFlapLSkin = cl.BakeSkinOnly(gd, BakeScale);

        // Right Flap (asymmetrical jagged gnarled bark-ribs with thorn hooks)
        var cr = new PixelCanvas(BossFlapW, BossFlapH);
        cr.Poly(Ink, 26, 6, 8, 4, 2, 14, 8, 24, 2, 34, 12, 42, 26, 36, 28, 18);
        cr.Poly(BarkDark, 24, 9, 10, 7, 5, 14, 11, 24, 6, 33, 13, 39, 23, 34, 25, 18);
        for (int r = 0; r < 3; r++)
        {
            int ry = 11 + r * 10;
            cr.Line(23, ry, 6, ry + 2, 2.1f, Ink);
            cr.Line(23, ry, 7, ry + 2, 1.2f, r == 1 ? IronMid : BarkMid);
            cr.Line(22, ry - 1, 9, ry + 1, 0.5f, BarkLight);
        }
        cr.Leaf(20, 14, -0.6f, 10, 3.2f, false);
        BossFlapRSkin = cr.BakeSkinOnly(gd, BakeScale);
    }

    private static void BuildBossHead(GraphicsDevice gd)
    {
        // Faceless Asymmetrical Crowned Botanical Reliquary Cowl + Leaf Calyx Collar
        var c = new PixelCanvas(BossHeadW, BossHeadH);

        // 1. Serrated Botanical Leaf Calyx Ruff fanning behind the neck
        c.Leaf(22, 38, -2.65f, 18, 5.2f, true);
        c.Leaf(24, 30, -2.25f, 17, 4.8f, false);
        c.Leaf(40, 36, -0.55f, 17, 4.8f, true);
        c.Leaf(42, 44, 0.05f, 15, 4.2f, false);
        c.Leaf(18, 46, 2.75f, 14, 4.0f, false);

        // 2. Crooked Swept-Back Oxidized Gothic Iron Helmet-Cowl & Finial Horn
        // Tall asymmetrical back-left spire horn
        c.Poly(Ink, 22, 26, 10, 4, 22, 10, 34, 18);
        c.Poly(IronDark, 22, 24, 13, 7, 22, 12, 32, 19);
        c.Line(13, 7, 21, 22, 0.7f, IronLight);
        // Shorter broken jagged horn on right
        c.Poly(Ink, 38, 22, 50, 10, 48, 26);
        c.Poly(BarkMid, 39, 22, 48, 13, 46, 24);
        c.Line(48, 13, 41, 21, 0.6f, BarkLight);

        // Main arched gothic hood dome
        c.Poly(Ink,
            16, 46, 14, 30, 22, 16, 36, 14, 46, 24, 48, 42, 38, 52, 24, 52);
        c.Poly(IronDark,
            19, 44, 17, 31, 24, 19, 35, 17, 43, 26, 45, 41, 37, 49, 25, 49);
        // 3-value metallic patina shading along hood crown
        c.Poly(IronMid,
            20, 36, 19, 29, 25, 19, 35, 18, 39, 24, 31, 28, 24, 35);
        c.Line(20, 29, 26, 19, 0.8f, IronLight);
        c.Line(26, 19, 35, 18, 0.7f, IronLight);

        // Finial crest ridge on top of cowl
        c.Finial(31, 18, 13, 2);

        // 3. Deep Recessed Faceless Hollow Maw & Pulsing Vertical Sap-Fissures (ZERO cartoon eyes!)
        c.Poly(Ink, 22, 46, 21, 32, 31, 27, 41, 32, 40, 46, 31, 50);
        c.Poly(WoundDeep, 24, 44, 24, 34, 31, 30, 38, 34, 38, 44, 31, 47);
        // Three narrow asymmetrical glowing lantern-fissures inside the hollow hood
        c.Rect(26, 34, 2, 10, WoundAmber);
        c.Rect(30, 31, 3, 14, WoundCore);
        c.Rect(35, 35, 2, 9, WoundAmber);
        c.GlowLine(27, 34, 27, 43, 0.9f, 200);
        c.GlowLine(31, 31, 31, 45, 1.3f, 255);
        c.GlowLine(36, 35, 36, 43, 0.9f, 200);

        // Overgrown moss-leaf draping diagonally across left temple of hood
        c.Leaf(22, 26, 2.35f, 11, 3.2f, true);

        (BossHeadSkin, BossHeadGlow) = c.Bake(gd, BakeScale);
    }

    private static void BuildBossMandible(GraphicsDevice gd)
    {
        // Curved serrated botanical thorn-mandible (pivots at upper-left (5, 5), curves down-right & hooks inward!)
        var c = new PixelCanvas(BossMandibleW, BossMandibleH);

        // Bold curved pincer-jaw silhouette
        c.Poly(Ink,
            2, 4, 12, 2, 21, 10, 24, 20, 17, 26, 8, 24,
            13, 19, 14, 13, 8, 10, 2, 10);
        c.Poly(BarkDark,
            4, 6, 11, 4, 19, 11, 21, 19, 16, 24, 10, 22,
            15, 18, 16, 12, 9, 8);
        // Outer carapace highlight ridge
        c.QuadCurve(new Vector2(10, 5), new Vector2(19, 11), new Vector2(18, 22), 10, 1.1f, BarkMid);
        c.QuadCurve(new Vector2(11, 5), new Vector2(20, 11), new Vector2(20, 19), 10, 0.5f, BarkLight);

        // Serrated botanical inner fangs biting inward
        c.Poly(Ink, 15, 13, 10, 15, 14, 17);
        c.Poly(BarkLight, 15, 14, 11, 15, 14, 16);
        c.Poly(Ink, 14, 19, 8, 20, 12, 23);
        c.Poly(WoundAmber, 14, 20, 9, 21, 12, 22);

        // Glowing venomous sap edge along inner jaw curve & hook tip
        c.GlowLine(14, 12, 12, 22, 0.9f, 210);
        c.GlowDisc(10, 22, 1.8f, 255);

        // Small serrated leaf bract guarding mandible hinge
        c.Leaf(8, 6, -0.6f, 8, 2.8f, true);

        (BossMandibleSkin, BossMandibleGlow) = c.Bake(gd, BakeScale);
    }

    private static void BuildBossArmParts(GraphicsDevice gd)
    {
        // A. Articulated Armor Segment (34 x 20, pivot at left (5, 10), extends right to (30, 10))
        var ca = new PixelCanvas(BossArmSegW, BossArmSegH);
        ca.Poly(Ink, 2, 8, 8, 3, 22, 2, 32, 6, 32, 14, 22, 18, 8, 17, 2, 12);
        ca.Poly(BarkDeep, 4, 9, 9, 5, 22, 4, 30, 7, 30, 13, 22, 16, 9, 15, 4, 11);
        // Overlapping oxidized iron armor plates
        ca.Poly(IronDark, 7, 6, 17, 5, 19, 14, 8, 14);
        ca.Poly(IronMid, 8, 6, 16, 5, 16, 10, 8, 11);
        ca.Line(8, 6, 16, 5, 0.6f, IronLight);
        ca.Poly(BarkMid, 19, 5, 29, 8, 29, 12, 20, 15);
        ca.Line(20, 6, 28, 8, 0.6f, BarkLight);
        // Jagged elbow leaf fin on top
        ca.Leaf(14, 6, -2.2f, 9, 3.0f, true);
        BossArmSegSkin = ca.BakeSkinOnly(gd, BakeScale);

        // B. Sweeping Curved Botanical Thorn-Scythe Blade (54 x 26, pivot at left (6, 11))
        var cs = new PixelCanvas(BossScytheW, BossScytheH);
        // Heavy curved organic scythe-claw profile
        cs.Poly(Ink,
            2, 9, 12, 4, 28, 3, 44, 7, 53, 16, 44, 15,
            34, 14, 26, 19, 16, 17, 10, 22, 4, 15);
        // Gnarled bark spine along top edge
        cs.Poly(BarkDark,
            5, 10, 13, 6, 28, 5, 42, 8, 49, 14, 36, 11, 22, 12, 9, 13);
        cs.QuadCurve(new Vector2(8, 8), new Vector2(26, 5), new Vector2(46, 11), 14, 1.0f, BarkMid);
        cs.QuadCurve(new Vector2(10, 7), new Vector2(26, 5), new Vector2(40, 8), 10, 0.5f, BarkLight);
        // Oxidized iron bolster collar at wrist
        cs.Poly(IronDark, 5, 9, 14, 6, 15, 16, 6, 14);
        cs.Line(6, 9, 14, 6, 0.6f, IronLight);
        // Serrated glowing inner venom cutting edge & curved thorn teeth
        cs.Poly(WoundCrimson, 14, 14, 26, 12, 38, 12, 49, 15, 42, 14, 32, 13, 25, 17, 17, 15);
        cs.Line(16, 15, 48, 15, 0.7f, WoundAmber);
        cs.GlowLine(14, 15, 50, 15, 1.3f, 235);
        cs.GlowLine(25, 16, 26, 18, 0.8f, 200);
        cs.GlowDisc(50, 15, 1.5f, 255);
        // Serrated leaf bract at bolster
        cs.Leaf(11, 7, -1.7f, 9, 3.0f, true);
        (BossScytheSkin, BossScytheGlow) = cs.Bake(gd, BakeScale);
    }

    private static void BuildBossAntler(GraphicsDevice gd)
    {
        // Phase III-IV Dorsal Shattered Gothic Glass-Spire Antler (root at bottom-left (8, 58))
        var c = new PixelCanvas(BossAntlerW, BossAntlerH);

        // Main curved oxidized gothic iron pinnacle sweeping up-right
        c.QuadCurve(new Vector2(8, 58), new Vector2(18, 34), new Vector2(36, 8), 16, 2.8f, Ink);
        c.QuadCurve(new Vector2(8, 58), new Vector2(18, 34), new Vector2(36, 8), 16, 1.7f, IronDark);
        c.QuadCurve(new Vector2(7, 57), new Vector2(17, 33), new Vector2(35, 8), 16, 0.6f, IronLight);
        // Secondary forked thorn-barbs
        c.Line(18, 36, 36, 26, 2.0f, Ink);
        c.Line(18, 36, 36, 26, 1.0f, IronMid);
        c.Line(25, 22, 22, 6, 1.8f, Ink);
        c.Line(25, 22, 22, 6, 0.9f, IronLight);
        // Cross-finial near tip
        c.Line(28, 13, 40, 17, 1.6f, Ink);
        c.Line(28, 13, 40, 17, 0.7f, IronLight);

        // Wedged cracked verdigris glass pane trapped between iron forks!
        c.Poly(Ink, 16, 42, 25, 22, 36, 26, 28, 42);
        c.Poly(PixelCanvas.Premul(GlassMid, 0.86f), false, 18, 40, 25, 24, 34, 27, 27, 40);
        c.Poly(PixelCanvas.Premul(GlassLight, 0.75f), true, 19, 38, 25, 25, 29, 27, 23, 38);
        c.Line(20, 36, 25, 26, 0.5f, GlassGlint);
        c.GlassCrack(21, 34, 32, 30, 77, true);

        // Glowing sap vein racing up to finial tip
        c.GlowQuadCurve(new Vector2(9, 56), new Vector2(18, 34), new Vector2(36, 8), 14, 0.8f, 215);
        c.GlowDisc(36, 8, 2.4f, 255);

        // Creeping leaf at base
        c.Leaf(12, 48, -2.4f, 11, 3.4f, true);

        (BossAntlerSkin, BossAntlerGlow) = c.Bake(gd, BakeScale);
    }

    // =========================================================================
    // 5. DESTRUCTIBLE THORNED PITCHER-CALYX HEART POD (42 x 48 logical)
    // =========================================================================

    private static void BuildHeartPod(GraphicsDevice gd)
    {
        var c = new PixelCanvas(HeartPodW, HeartPodH);
        const int cx = HeartPodW / 2; // 21

        // Gnarled root-cradle pedestal & hanging tiny thorn-roots at bottom
        c.Poly(Ink, 9, 38, 16, 33, 26, 33, 33, 38, 28, 45, 14, 45);
        c.Poly(BarkDark, 11, 38, 16, 35, 26, 35, 31, 38, 27, 43, 15, 43);
        c.Line(13, 38, 29, 38, 0.7f, BarkLight);
        c.Line(14, 43, 11, 47, 1.0f, Ink);
        c.Line(27, 43, 31, 47, 1.0f, Ink);

        // Outer curving botanical calyx leaves hugging the pod asymmetrically
        c.Leaf(12, 34, -2.15f, 18, 4.8f, true);
        c.Leaf(30, 34, -0.95f, 19, 4.8f, true);
        c.Leaf(10, 26, -2.55f, 12, 3.6f, false);
        c.Leaf(32, 24, -0.55f, 13, 3.6f, false);

        // Glowing faceted amber seed-heart nestling inside the calyx
        c.Poly(Ink, cx, 7, 31, 16, 30, 31, cx, 38, 12, 31, 11, 16);
        c.Poly(WoundDeep, cx, 9, 29, 17, 28, 30, cx, 36, 14, 30, 13, 17);
        c.Poly(WoundCrimson, cx, 11, 27, 18, 26, 29, cx, 34, 16, 29, 15, 18);
        c.Poly(WoundAmber, cx, 13, 25, 19, 24, 28, cx, 32, 18, 28, 17, 19);
        c.Poly(WoundCore, cx, 16, 23, 20, 22, 25, cx, 28, 19, 25, 19, 20);
        c.GlowPoly(205, cx, 9, 29, 17, 28, 30, cx, 36, 14, 30, 13, 17);
        c.GlowPoly(255, cx, 14, 24, 19, 23, 27, cx, 31, 18, 27, 17, 19);

        // Crooked oxidized iron gothic filigree clasps & tiny finial spire crowning pod
        c.QuadCurve(new Vector2(11, 34), new Vector2(8, 20), new Vector2(16, 10), 10, 1.5f, Ink);
        c.QuadCurve(new Vector2(11, 34), new Vector2(8, 20), new Vector2(16, 10), 10, 0.7f, IronLight);
        c.QuadCurve(new Vector2(31, 34), new Vector2(34, 20), new Vector2(26, 10), 10, 1.5f, Ink);
        c.QuadCurve(new Vector2(31, 34), new Vector2(34, 20), new Vector2(26, 10), 10, 0.7f, IronMid);
        c.Finial(cx, 10, 8, 2);

        (HeartPodSkin, HeartPodGlow) = c.Bake(gd, BakeScale);
    }
}
