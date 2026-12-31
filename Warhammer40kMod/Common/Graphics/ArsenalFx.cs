using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace Warhammer40kMod.Common.Graphics;

/// <summary>
/// Procedural 2x2 pixel-snapped geometric VFX primitives for the B-chapter arsenal.
/// Follows cold-iron / dark-gold gothic styling with 3-tier shading and strict ReduceFlashes / dedServ compliance.
/// </summary>
internal static class ArsenalFx
{
    internal static readonly Color InkDark = new(18, 16, 28);
    internal static readonly Color IronMid = new(74, 84, 102);
    internal static readonly Color SteelBright = new(196, 214, 232);
    internal static readonly Color DarkGold = new(186, 134, 40);
    internal static readonly Color BrightGold = new(246, 214, 102);

    internal static Vector2 Snap2(Vector2 worldPos) =>
        new(MathF.Round(worldPos.X * 0.5f) * 2f, MathF.Round(worldPos.Y * 0.5f) * 2f);

    internal static void PixelRect(Vector2 center, float width, float height, float rotation, Color color)
    {
        if (Main.dedServ || width <= 0f || height <= 0f || color.A == 0) return;
        Vector2 pos = Snap2(center) - Main.screenPosition;
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            pos,
            new Rectangle(0, 0, 1, 1),
            color,
            rotation,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, MathF.Round(width * 0.5f) * 2f), MathF.Max(2f, MathF.Round(height * 0.5f) * 2f)),
            SpriteEffects.None
        );
    }

    internal static void PixelLine(Vector2 from, Vector2 to, Color color, float thickness)
    {
        if (Main.dedServ || thickness <= 0f) return;
        Vector2 a = Snap2(from);
        Vector2 b = Snap2(to);
        Vector2 delta = b - a;
        float length = delta.Length();
        if (length < 0.5f) return;
        float snappedThick = MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f);
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            a - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(length, snappedThick),
            SpriteEffects.None
        );
    }

    /// <summary>
    /// Draws a 3-tier tapered directional slash ribbon along an angular arc.
    /// Outer dark/saturated trim -> mid body -> hot leading core.
    /// </summary>
    internal static void SlashRibbon(
        Vector2 pivot,
        float radius,
        float thickness,
        float tailAngle,
        float headAngle,
        Color outer,
        Color mid,
        Color core,
        int segments = 10,
        float opacity = 1f,
        bool serrated = false)
    {
        if (Main.dedServ || opacity <= 0.02f || segments < 2) return;
        float flash = BattleEffects.Flash;
        float alpha = Math.Clamp(opacity, 0f, 1f);

        for (int i = 0; i < segments; i++)
        {
            float t0 = i / (float)segments;
            float t1 = (i + 1) / (float)segments;
            float a0 = MathHelper.Lerp(tailAngle, headAngle, t0);
            float a1 = MathHelper.Lerp(tailAngle, headAngle, t1);

            // Taper from sharp tail to thick leading strike edge
            float taper = MathF.Pow(t1, 0.85f);
            float jag = serrated && (i % 2 == 1) ? 3f : 0f;
            float r0 = radius + (serrated && (i % 2 == 0) ? 0f : 2f);
            float r1 = radius + jag;

            Vector2 p0 = pivot + a0.ToRotationVector2() * r0;
            Vector2 p1 = pivot + a1.ToRotationVector2() * r1;
            float segThick = MathF.Max(2f, thickness * taper);

            // Layer 1: Dark/outer silhouette stroke for Terraria pixel readability
            PixelLine(p0, p1, outer * (alpha * 0.85f), segThick + 4f);
            // Layer 2: Mid saturated body
            PixelLine(p0, p1, mid * (alpha * (0.65f + 0.35f * flash)), segThick);
            // Layer 3: Bright leading core near the strike tip
            if (t1 > 0.32f && segThick >= 4f)
            {
                Vector2 c0 = pivot + a0.ToRotationVector2() * (r0 + segThick * 0.18f);
                Vector2 c1 = pivot + a1.ToRotationVector2() * (r1 + segThick * 0.18f);
                PixelLine(c0, c1, core * (alpha * flash), MathF.Max(2f, segThick * 0.42f));
            }
        }
    }

    /// <summary>
    /// Draws a deterministic jagged pixel lightning bolt between two world points.
    /// Uses a discrete frame seed to avoid 60Hz seizure strobing.
    /// </summary>
    internal static void JaggedBolt(
        Vector2 from,
        Vector2 to,
        Color outer,
        Color core,
        float width,
        float jitter,
        int seed,
        int segments = 6,
        float opacity = 1f)
    {
        if (Main.dedServ || opacity <= 0.02f) return;
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist < 4f) return;

        Vector2 dir = delta / dist;
        Vector2 perp = new(-dir.Y, dir.X);
        float flash = BattleEffects.Flash;
        float scaledJitter = jitter * (BattleEffects.Reduced ? 0.65f : 1f);
        int segs = Math.Clamp(segments, 3, 12);

        Vector2 prev = from;
        for (int i = 1; i <= segs; i++)
        {
            float t = i / (float)segs;
            Vector2 next = Vector2.Lerp(from, to, t);
            if (i < segs)
            {
                float h = HashSigned(seed + i * 31);
                next += perp * (h * scaledJitter);
            }

            if (!BattleEffects.Reduced)
            {
                PixelLine(prev, next, new Color(outer.R, outer.G, outer.B, 0) * (0.28f * opacity * flash), width + 6f);
            }
            PixelLine(prev, next, outer * (opacity * 0.92f), width + 2f);
            PixelLine(prev, next, core * (opacity * flash), MathF.Max(2f, width * 0.5f));
            prev = next;
        }
    }

    /// <summary>
    /// Crisp 3-layer directional muzzle flash wedge + side compensator vents for the Bolter.
    /// </summary>
    internal static void MuzzleCone(Vector2 muzzle, Vector2 dir, float scale, Color outer, Color mid, Color core, float opacity = 1f)
    {
        if (Main.dedServ || opacity <= 0.02f) return;
        Vector2 forward = dir.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-forward.Y, forward.X);
        float flash = BattleEffects.Flash;
        float a = opacity * (0.55f + 0.45f * flash);

        // Main forward flame spear (outer -> mid -> white-hot core)
        PixelLine(muzzle, muzzle + forward * (22f * scale), outer * a, 10f * scale);
        PixelLine(muzzle + forward * (2f * scale), muzzle + forward * (18f * scale), mid * a, 6f * scale);
        PixelLine(muzzle + forward * (2f * scale), muzzle + forward * (11f * scale), core * (opacity * flash), 4f * scale);

        // Iconic Bolter side compensator exhaust plumes
        Vector2 ventBase = muzzle + forward * (4f * scale);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 ventDir = (forward * 0.35f + perp * (s * 0.92f)).SafeNormalize(perp * s);
            PixelLine(ventBase, ventBase + ventDir * (11f * scale), outer * (a * 0.85f), 4f * scale);
            PixelLine(ventBase, ventBase + ventDir * (7f * scale), core * (opacity * flash * 0.9f), 2f * scale);
        }
    }

    /// <summary>
    /// Double-layered crisp shock ring with dark/outer rim and bright inner lip.
    /// </summary>
    internal static void ShockRing(Vector2 center, float radius, Color outer, Color core, float thickness, int edges, float opacity = 1f)
    {
        if (Main.dedServ || radius <= 2f || opacity <= 0.02f) return;
        float flash = BattleEffects.Flash;
        BattleEffects.Ring(center, radius, outer * (opacity * 0.9f), thickness + 2f, edges);
        if (thickness >= 2f)
            BattleEffects.Ring(center, MathF.Max(2f, radius - thickness * 0.45f), core * (opacity * flash), MathF.Max(2f, thickness * 0.55f), edges);
    }

    /// <summary>
    /// Compact 2px-outlined world-space gauge (for engine heat or hammer charge).
    /// </summary>
    internal static void PixelBar(Vector2 center, float ratio, Color fill, Color fullFill, bool isFull, float halfWidth = 18f)
    {
        if (Main.dedServ) return;
        float clamped = Math.Clamp(ratio, 0f, 1f);
        Vector2 c = Snap2(center);
        PixelLine(c - Vector2.UnitX * (halfWidth + 2f), c + Vector2.UnitX * (halfWidth + 2f), InkDark, 8f);
        PixelLine(c - Vector2.UnitX * halfWidth, c + Vector2.UnitX * halfWidth, new Color(34, 34, 46), 4f);
        float fillLen = halfWidth * 2f * clamped;
        if (fillLen >= 2f)
        {
            Color col = isFull ? fullFill : fill;
            PixelLine(c - Vector2.UnitX * halfWidth, c - Vector2.UnitX * halfWidth + Vector2.UnitX * fillLen, col, 4f);
        }
    }

    /// <summary>
    /// Directional spark cone rather than unfocused omni-directional dust spam.
    /// </summary>
    internal static void DirectionalSparks(
        Vector2 point,
        Vector2 direction,
        int dustType,
        int count,
        float speed,
        float spreadRadians,
        float scale = 1f,
        bool gravity = false,
        Color tint = default)
    {
        if (Main.dedServ || Main.LocalPlayer.DistanceSQ(point) > 2000f * 2000f) return;
        int n = BattleEffects.Reduced ? Math.Max(1, count / 2) : count;
        Vector2 baseDir = direction.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < n; i++)
        {
            float angle = Main.rand.NextFloat(-spreadRadians, spreadRadians);
            float spd = speed * Main.rand.NextFloat(0.55f, 1.25f);
            Vector2 vel = baseDir.RotatedBy(angle) * spd;
            var d = Dust.NewDustPerfect(point, dustType, vel, 45, tint, scale * Main.rand.NextFloat(0.7f, 1.15f));
            d.noGravity = !gravity;
            d.noLight = BattleEffects.Reduced;
        }
    }

    internal static float HashSigned(int x)
    {
        uint u = (uint)x;
        u ^= u >> 16;
        u *= 0x7feb352du;
        u ^= u >> 15;
        u *= 0x846ca68bu;
        u ^= u >> 16;
        return ((u & 0xFFFF) / 32767.5f) - 1f;
    }
}
