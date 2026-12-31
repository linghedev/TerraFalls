using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

/// <summary>
/// Client-only coarse 2x2 pixel-art renderer for Chapter C ("Brood Descent" / 《虫巢降临》).
/// Strictly read-only over <see cref="ChapterScene"/>; never alters SpriteBatch state, tiles,
/// NPCs, or combat logic, and performs zero per-frame heap allocations.
/// </summary>
internal static partial class BroodArt
{
    // =========================================================================
    // Unified Palettes (Matched 1:1 with Leviathan, SporeNest, Relay, Standard, HiveTyrant)
    // =========================================================================

    // Shared deep gothic ink outline across both factions
    private static readonly Color Ink = new(22, 15, 36);

    // Tyranid / Hive Fleet Leviathan 3-tier chitin, bone carapace, and bioluminescent flesh
    private static readonly Color HiveAbyss = new(28, 12, 46);
    private static readonly Color ChitinDeep = new(48, 21, 77);
    private static readonly Color ChitinMid = new(93, 38, 120);
    private static readonly Color ChitinBright = new(151, 68, 189);

    private static readonly Color FleshDark = new(82, 29, 64);
    private static readonly Color FleshMid = new(149, 28, 90);
    private static readonly Color SporeHot = new(207, 50, 120);
    private static readonly Color BioPulse = new(243, 98, 171);
    private static readonly Color BioCore = new(255, 198, 224);

    private static readonly Color BoneShadow = new(150, 130, 117);
    private static readonly Color BoneMid = new(204, 174, 132);
    private static readonly Color BoneBright = new(241, 223, 182);
    private static readonly Color BoneSpec = new(255, 244, 220);

    private static readonly Color WitherDark = new(56, 48, 66);
    private static readonly Color WitherMid = new(92, 82, 102);

    // Imperial Bastion & Garrison: Cold Iron, Fortified Ferrocrete, Dark Gold, Crimson & Cobalt
    private static readonly Color IronDeep = new(48, 34, 58);
    private static readonly Color IronDark = new(67, 56, 88);
    private static readonly Color IronMid = new(100, 97, 123);
    private static readonly Color IronRim = new(153, 153, 174);

    private static readonly Color StoneDark = new(74, 62, 66);
    private static readonly Color StoneMid = new(118, 102, 98);
    private static readonly Color StoneLight = new(168, 148, 132);

    private static readonly Color GoldDark = new(164, 97, 44);
    private static readonly Color GoldMid = new(218, 145, 54);
    private static readonly Color GoldBright = new(250, 201, 85);
    private static readonly Color GoldCore = new(255, 237, 156);

    private static readonly Color BannerDark = new(143, 32, 55);
    private static readonly Color BannerBright = new(207, 46, 56);

    private static readonly Color MarineDark = new(34, 54, 110);
    private static readonly Color MarineMid = new(58, 94, 176);
    private static readonly Color MarineBright = new(118, 162, 232);

    private static readonly Color OpticReady = new(96, 232, 178);
    private static readonly Color OpticWarn = new(248, 168, 56);
    private static readonly Color OpticCrit = new(238, 66, 66);

    // Earth / Rubble strata for seismic fractures & eruptions
    private static readonly Color EarthDark = new(42, 30, 38);
    private static readonly Color EarthMid = new(88, 64, 58);
    private static readonly Color EarthLight = new(136, 106, 88);
    private static readonly Color SmokeDark = new(36, 32, 44);
    private static readonly Color SmokeMid = new(76, 70, 86);

    // =========================================================================
    // Public Contract Entry Points
    // =========================================================================

    internal static void DrawSky(SpriteBatch b, ChapterScene s)
    {
        if (Main.dedServ || b == null || s.Story != Chapter.Brood || s.Phase == Act.Idle || s.Fade <= 0.001f)
            return;
        if (TextureAssets.MagicPixel?.Value == null)
            return;

        DrawSkyInternal(b, in s);
    }

    internal static void DrawField(SpriteBatch b, ChapterScene s)
    {
        if (Main.dedServ || b == null || s.Story != Chapter.Brood || s.Phase == Act.Idle || s.Fade <= 0.001f)
            return;
        if (TextureAssets.MagicPixel?.Value == null)
            return;

        DrawFieldInternal(b, in s);
    }

    // =========================================================================
    // Phase Envelope & Battlefield Geometry Helpers
    // =========================================================================

    // Sky mothership approach (0..1): slides in Omen 0..200, recedes Won 0..240, looms heavier in Lost.
    private static float SkyPresence(in ChapterScene s)
    {
        return s.Phase switch
        {
            Act.Omen => Smooth(Clamp01(s.Tick / 200f)),
            Act.Siege or Act.Descent or Act.Duel => 1f,
            Act.Won => 1f - Smooth(Clamp01(s.Tick / 225f)),
            Act.Lost => 1f + 0.14f * Smooth(Clamp01(s.Tick / 180f)),
            _ => 0f
        };
    }

    // Ground bio-creep spread (0..1): dormant Omen 0..200, spreads 200..400, scales with Threat in combat, ebbs in Won.
    private static float CreepLevel(in ChapterScene s)
    {
        float threatFrac = Math.Clamp(s.Threat / 100f, 0f, 1f);
        return s.Phase switch
        {
            Act.Omen => s.Tick < 195 ? 0f : Smooth(Clamp01((s.Tick - 195f) / 205f)) * 0.62f,
            Act.Siege => 0.42f + 0.58f * threatFrac,
            Act.Descent => MathF.Max(0.72f, 0.50f + 0.50f * threatFrac),
            Act.Duel => 0.54f + 0.46f * threatFrac,
            Act.Won => (0.65f + 0.35f * threatFrac) * (1f - Smooth(Clamp01(s.Tick / 210f))),
            Act.Lost => MathHelper.Lerp(0.70f, 1f, Smooth(Clamp01(s.Tick / 160f))),
            _ => 0f
        };
    }

    // Flanking turret elevation progress (0..1): underground Omen 0..400, rises 400..600, deployed thereafter.
    private static float TurretDeploy(in ChapterScene s)
    {
        if (s.Phase != Act.Omen)
            return 1f;
        if (s.Tick <= 400)
            return 0f;
        return Clamp01((s.Tick - 400f) / 200f);
    }

    // Linearly interpolate ground Y across Left -> Center -> Right so props hug uneven terrain.
    private static float SurfaceY(in ChapterScene s, float worldX)
    {
        if (worldX <= s.Center.X)
        {
            float span = s.Center.X - s.Left.X;
            if (MathF.Abs(span) < 4f) return s.Center.Y;
            float t = Math.Clamp((worldX - s.Left.X) / span, -0.35f, 1f);
            float clamped = Math.Clamp(t, 0f, 1f);
            return MathHelper.Lerp(s.Left.Y, s.Center.Y, clamped);
        }
        else
        {
            float span = s.Right.X - s.Center.X;
            if (MathF.Abs(span) < 4f) return s.Center.Y;
            float t = Math.Clamp((worldX - s.Center.X) / span, 0f, 1.35f);
            float clamped = Math.Clamp(t, 0f, 1f);
            return MathHelper.Lerp(s.Center.Y, s.Right.Y, clamped);
        }
    }

    // Project a world coordinate into screen space matching DrawSky's coordinate frame.
    private static Vector2 WorldToScreen(Vector2 worldPos)
    {
        return Vector2.Transform(worldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
    }

    // Returns boss screen position and visual clearance margin if a live boss is tracked by ChapterScene.
    private static bool TryGetBossScreen(in ChapterScene s, out Vector2 bossScreen, out float margin)
    {
        bossScreen = default;
        margin = 0f;
        if ((uint)s.BossIndex < Main.maxNPCs && Main.npc[s.BossIndex] is { active: true } boss)
        {
            bossScreen = WorldToScreen(boss.Center);
            margin = MathF.Max(boss.width, boss.height) * 0.68f * MathF.Max(0.75f, Main.GameViewMatrix.Zoom.X);
            return true;
        }
        return false;
    }

    private static float BossVisibility(Vector2 screenPt, float radius, bool hasBoss, Vector2 bossScreen, float margin)
    {
        if (!hasBoss || margin <= 0f) return 1f;
        float dist = Vector2.Distance(screenPt, bossScreen);
        float t = Clamp01((dist - margin - radius) / 120f);
        return MathHelper.SmoothStep(0.18f, 1f, t);
    }

    // Soft world lighting multiplier so field art integrates naturally day & night while staying legible.
    private static Color Lit(Vector2 worldPos, Color baseColor, float minLift = 0.46f)
    {
        Point tile = worldPos.ToTileCoordinates();
        Color tileLight = Lighting.GetColor(tile.X, tile.Y);
        Color effective = Color.Lerp(tileLight, Color.White, minLift);
        return new Color(
            (byte)((baseColor.R * effective.R) / 255),
            (byte)((baseColor.G * effective.G) / 255),
            (byte)((baseColor.B * effective.B) / 255),
            baseColor.A);
    }

    private static bool TryGetFieldTexture(string key, out Texture2D tex)
    {
        try
        {
            tex = FieldArt.Get(key);
            return tex != null && !tex.IsDisposed;
        }
        catch
        {
            tex = null;
            return false;
        }
    }

    // =========================================================================
    // Strict 2x2 Coarse-Pixel Grid Drawing Primitives (Zero Rotation, Zero Alloc)
    // =========================================================================

    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    private static float Clamp01(float v) => v <= 0f ? 0f : (v >= 1f ? 1f : v);

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float Frac(float v) => v - MathF.Floor(v);

    private static void RectScreen(SpriteBatch b, float x, float y, float w, float h, Color c)
    {
        if (w < 2f || h < 2f || c.A == 0) return;
        float sx = Snap2(x);
        float sy = Snap2(y);
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        b.Draw(TextureAssets.MagicPixel.Value, new Vector2(sx, sy), new Rectangle(0, 0, 1, 1),
            c, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    private static void BoxScreen(SpriteBatch b, float cx, float cy, float w, float h, Color c)
    {
        if (w < 2f || h < 2f || c.A == 0) return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        RectScreen(b, cx - sw * 0.5f, cy - sh * 0.5f, sw, sh, c);
    }

    private static void RectWorld(SpriteBatch b, float x, float y, float w, float h, Color c)
    {
        if (w < 2f || h < 2f || c.A == 0) return;
        float sx = Snap2(x);
        float sy = Snap2(y);
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        b.Draw(TextureAssets.MagicPixel.Value,
            new Vector2(sx - Main.screenPosition.X, sy - Main.screenPosition.Y),
            new Rectangle(0, 0, 1, 1), c, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    private static void BoxWorld(SpriteBatch b, float cx, float cy, float w, float h, Color c)
    {
        if (w < 2f || h < 2f || c.A == 0) return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        RectWorld(b, cx - sw * 0.5f, cy - sh * 0.5f, sw, sh, c);
    }

    // Coarse 2x2 stair-stepped line segment in screen space (zero diagonal subpixel blur).
    private static void SteppedBarScreen(SpriteBatch b, Vector2 p0, Vector2 p1, float thick, Color c, int maxSteps = 14)
    {
        if (c.A == 0 || thick < 2f) return;
        float dx = p1.X - p0.X;
        float dy = p1.Y - p0.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float size = SnapEven(thick);
        if (dist < 2f)
        {
            BoxScreen(b, p0.X, p0.Y, size, size, c);
            return;
        }
        int steps = Math.Clamp((int)MathF.Ceiling(dist / MathF.Max(4f, size * 0.72f)), 1, maxSteps);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            BoxScreen(b, p0.X + dx * t, p0.Y + dy * t, size, size, c);
        }
    }

    // Coarse 2x2 stair-stepped line segment in world space.
    private static void SteppedBarWorld(SpriteBatch b, Vector2 p0, Vector2 p1, float thick, Color c, int maxSteps = 14)
    {
        if (c.A == 0 || thick < 2f) return;
        float dx = p1.X - p0.X;
        float dy = p1.Y - p0.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float size = SnapEven(thick);
        if (dist < 2f)
        {
            BoxWorld(b, p0.X, p0.Y, size, size, c);
            return;
        }
        int steps = Math.Clamp((int)MathF.Ceiling(dist / MathF.Max(3f, size * 0.68f)), 1, maxSteps);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            BoxWorld(b, p0.X + dx * t, p0.Y + dy * t, size, size, c);
        }
    }

    // Draws a 3-tier shaded coarse-pixel armored block with dark ink outline in world space.
    private static void OutlinedPlateWorld(SpriteBatch b, float x, float y, float w, float h,
        Color shadow, Color mid, Color rim, float alpha)
    {
        if (w < 6f || h < 6f || alpha <= 0.01f) return;
        float sx = Snap2(x);
        float sy = Snap2(y);
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        RectWorld(b, sx - 2f, sy - 2f, sw + 4f, sh + 4f, Ink * alpha);
        RectWorld(b, sx, sy, sw, sh, shadow * alpha);
        if (sh >= 6f && sw >= 6f)
            RectWorld(b, sx, sy, sw - 2f, sh - 2f, mid * alpha);
        RectWorld(b, sx, sy, sw - 2f, 2f, rim * alpha);
    }

    // Deterministic integer hash helpers (zero RNG state mutation, network/frame consistent).
    private static float HashSigned(int x)
    {
        unchecked
        {
            uint h = (uint)x;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return ((h & 0xFFFFu) / 32767.5f) - 1f;
        }
    }

    private static float Hash01(int x) => (HashSigned(x) + 1f) * 0.5f;
}
