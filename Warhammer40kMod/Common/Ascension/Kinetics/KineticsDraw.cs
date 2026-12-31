using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Purely visual 2px pixel-grid drawing helpers for Module Kinetics.
/// Uses Terraria's MagicPixel on the active SpriteBatch with zero Begin/End calls.
/// Enforces 2 screen pixels per logical pixel at 1x, dark silhouettes, 3-value clusters,
/// world-lit materials, and a single hot accent scaled by ReduceFlashes.
/// </summary>
internal static class KineticsDraw
{
    private static readonly Rectangle UnitRect = new(0, 0, 1, 1);

    internal static float Snap2(float v) => MathF.Round(v * 0.5f) * 2f;

    internal static Vector2 Snap2(Vector2 worldPos) =>
        new(MathF.Round(worldPos.X * 0.5f) * 2f, MathF.Round(worldPos.Y * 0.5f) * 2f);

    internal static float Step2(float size, float scale) =>
        MathF.Max(2f, MathF.Round((size * scale) * 0.5f) * 2f);

    /// <summary>
    /// Multiplies a structural material color by Terraria's tile lighting &amp; NPC alpha
    /// while preserving readable contrast in dim caves.
    /// </summary>
    internal static Color Lit(Color mat, Color worldLight, float opacity = 1f)
    {
        float lr = Math.Max(0.18f, worldLight.R / 255f);
        float lg = Math.Max(0.18f, worldLight.G / 255f);
        float lb = Math.Max(0.18f, worldLight.B / 255f);
        float a = (mat.A / 255f) * (worldLight.A / 255f) * Math.Clamp(opacity, 0f, 1f);
        return new Color(
            (byte)Math.Clamp((int)(mat.R * lr * a), 0, 255),
            (byte)Math.Clamp((int)(mat.G * lg * a), 0, 255),
            (byte)Math.Clamp((int)(mat.B * lb * a), 0, 255),
            (byte)Math.Clamp((int)(255f * a), 0, 255));
    }

    /// <summary>
    /// Emissive accent color modulated by ReduceFlashes and NPC alpha/visibility.
    /// </summary>
    internal static Color Emissive(Color accent, float alpha = 1f, bool softSheath = false)
    {
        float flash = BattleEffects.Flash;
        float k = Math.Clamp(alpha, 0f, 1f) * (softSheath ? 0.28f * flash : 0.65f + 0.35f * flash);
        if (softSheath)
            return new Color(accent.R, accent.G, accent.B, 0) * k;
        return accent * k;
    }

    internal static void Box(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 worldCenter,
        float width,
        float height,
        Color color,
        float rotation = 0f)
    {
        if (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0) return;
        float w = MathF.Max(2f, Snap2(width));
        float h = MathF.Max(2f, Snap2(height));
        Vector2 pos = Snap2(worldCenter) - screenPos;
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            pos,
            UnitRect,
            color,
            rotation,
            new Vector2(0.5f, 0.5f),
            new Vector2(w, h),
            SpriteEffects.None,
            0f);
    }

    /// <summary>
    /// Draws a 3-value shaded pixel cluster with a bold 2px dark silhouette border.
    /// </summary>
    internal static void Cluster(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 worldCenter,
        float logicalW,
        float logicalH,
        in KineticsPalette pal,
        Color worldLight,
        int facing,
        float scale = 1f,
        float opacity = 1f,
        bool useTrim = false,
        float rotation = 0f)
    {
        float w = Step2(logicalW, scale);
        float h = Step2(logicalH, scale);
        float border = Step2(2f, scale);

        // 1. Bold dark silhouette backing
        Box(sb, screenPos, worldCenter, w + border * 2f, h + border * 2f, Lit(pal.Ink, worldLight, opacity), rotation);

        // 2. Shadow & midtone core
        Color baseShadow = useTrim ? Color.Lerp(pal.Shadow, pal.Trim, 0.45f) : pal.Shadow;
        Color baseMid = useTrim ? pal.Trim : pal.Mid;
        Color baseHi = useTrim ? Color.Lerp(pal.Trim, Color.White, 0.35f) : pal.Highlight;

        Box(sb, screenPos, worldCenter, w, h, Lit(baseShadow, worldLight, opacity), rotation);

        if (w >= 4f && h >= 4f)
        {
            Vector2 dir = rotation == 0f ? new Vector2(facing, -1f) : new Vector2(MathF.Cos(rotation), MathF.Sin(rotation));
            Vector2 midOff = new Vector2(-dir.X * 0.5f, -0.5f) * border * 0.5f;
            Box(sb, screenPos, worldCenter + midOff, MathF.Max(2f, w - border), MathF.Max(2f, h - border),
                Lit(baseMid, worldLight, opacity), rotation);

            // 3. Top-front highlight pixel step
            if (w >= 6f || h >= 6f)
            {
                Vector2 hiOff = new Vector2(facing * MathF.Max(0f, w * 0.16f), -MathF.Max(1f, h * 0.24f));
                if (rotation != 0f) hiOff = hiOff.RotatedBy(rotation);
                Box(sb, screenPos, worldCenter + hiOff, MathF.Max(2f, w * 0.45f), border,
                    Lit(baseHi, worldLight, opacity), rotation);
            }
        }
    }

    /// <summary>
    /// Draws a stepped pixel segment between two world points using 2px blocks (no blurry sub-pixel lines).
    /// </summary>
    internal static void PixelSegment(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 from,
        Vector2 to,
        float thickness,
        Color color)
    {
        Vector2 a = Snap2(from);
        Vector2 b = Snap2(to);
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 1f || thickness <= 0f) return;
        float thick = MathF.Max(2f, Snap2(thickness));
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            a - screenPos,
            UnitRect,
            color,
            d.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, thick),
            SpriteEffects.None,
            0f);
    }

    /// <summary>
    /// Draws a dark-outlined pixel-art blade, horn, claw, or weapon barrel between two anchors.
    /// </summary>
    internal static void OutlinedLimb(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 from,
        Vector2 to,
        float thickness,
        Color ink,
        Color core,
        Color edge,
        float scale = 1f)
    {
        float t = Step2(thickness, scale);
        float border = Step2(2f, scale);
        PixelSegment(sb, screenPos, from, to, t + border * 2f, ink);
        PixelSegment(sb, screenPos, from, to, t, core);

        Vector2 d = to - from;
        float len = d.Length();
        if (len >= 6f && t >= 4f)
        {
            Vector2 perp = new Vector2(-d.Y, d.X) / len;
            PixelSegment(sb, screenPos, from + perp * (t * 0.22f), to + perp * (t * 0.22f), border, edge);
        }
    }

    /// <summary>
    /// Draws an articulated multi-joint tendril, ribbon, chain, or tail using discrete 2px pixel blocks.
    /// </summary>
    internal static void ArticulatedTendril(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 root,
        Vector2 baseDir,
        int segments,
        float segLen,
        float baseWidth,
        float wavePhase,
        float waveAmp,
        in KineticsPalette pal,
        Color worldLight,
        float scale = 1f,
        float opacity = 1f,
        bool emissiveTip = false)
    {
        if (segments < 2) return;
        Vector2 dir = baseDir.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 prev = root;
        Color ink = Lit(pal.Ink, worldLight, opacity);

        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float sway = MathF.Sin(wavePhase - i * 0.85f) * waveAmp * t * scale;
            Vector2 next = prev + dir * (segLen * scale) + perp * sway;
            float w = MathF.Max(2f, Step2(MathHelper.Lerp(baseWidth, 2f, t * 0.8f), scale));

            Color body = t > 0.72f && emissiveTip
                ? Emissive(pal.Accent, opacity * 0.92f)
                : Lit(t < 0.4f ? pal.Shadow : pal.Mid, worldLight, opacity);

            PixelSegment(sb, screenPos, prev, next, w + Step2(2f, scale), ink);
            PixelSegment(sb, screenPos, prev, next, w, body);
            prev = next;
        }
    }

    /// <summary>
    /// Draws a compact crescent pixel-art slash or lunge smear (zero noisy gradients).
    /// </summary>
    internal static void CrescentSmear(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 pivot,
        float radius,
        float startAngle,
        float endAngle,
        float thickness,
        Color outer,
        Color hotCore,
        int steps = 6,
        float opacity = 1f)
    {
        if (opacity <= 0.04f || steps < 2) return;
        float flash = BattleEffects.Flash;
        for (int i = 0; i < steps; i++)
        {
            float t0 = i / (float)steps;
            float t1 = (i + 1) / (float)steps;
            float a0 = MathHelper.Lerp(startAngle, endAngle, t0);
            float a1 = MathHelper.Lerp(startAngle, endAngle, t1);
            Vector2 p0 = pivot + a0.ToRotationVector2() * radius;
            Vector2 p1 = pivot + a1.ToRotationVector2() * radius;
            float taper = MathF.Sin(t1 * MathHelper.Pi * 0.88f + 0.12f);
            float w = MathF.Max(2f, Snap2(thickness * taper));
            PixelSegment(sb, screenPos, p0, p1, w + 2f, outer * (opacity * 0.82f));
            if (t1 > 0.35f)
                PixelSegment(sb, screenPos, p0, p1, MathF.Max(2f, w * 0.5f), hotCore * (opacity * (0.6f + 0.4f * flash)));
        }
    }

    /// <summary>
    /// Draws a crisp pixel glint cross (weapon charge, visor flash, or parry spark).
    /// Readable at low effects without blinding blooms.
    /// </summary>
    internal static void GlintCross(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 worldPos,
        float armLen,
        Color accent,
        Color core,
        float opacity = 1f,
        float scale = 1f)
    {
        if (opacity <= 0.05f) return;
        float len = Step2(armLen, scale);
        float px = Step2(2f, scale);
        if (!BattleEffects.Reduced)
            Box(sb, screenPos, worldPos, len + px, len + px, Emissive(accent, opacity * 0.6f, softSheath: true));
        Box(sb, screenPos, worldPos, len * 2f, px, Emissive(accent, opacity));
        Box(sb, screenPos, worldPos, px, len * 2f, Emissive(accent, opacity));
        Box(sb, screenPos, worldPos, px, px, Emissive(core, opacity));
    }
}
