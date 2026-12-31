using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public enum FusilladeShade : byte { Dark, Mid, Light, Trim, Accent }

public readonly struct FusilladePart
{
    public readonly float X;
    public readonly float Y;
    public readonly float W;
    public readonly float H;
    public readonly FusilladeShade Shade;
    public readonly byte DynamicTag; // 0 static, 1 slide/bolt, 2 rotary barrel, 3 capacitor/heat pip

    public FusilladePart(float x, float y, float w, float h, FusilladeShade shade, byte dynamicTag = 0)
    {
        X = x;
        Y = y;
        W = w;
        H = h;
        Shade = shade;
        DynamicTag = dynamicTag;
    }
}

public sealed class FusilladeModel
{
    public readonly Color Outline;
    public readonly Color Dark;
    public readonly Color Mid;
    public readonly Color Light;
    public readonly Color Trim;
    public readonly Color Accent;
    public readonly float MuzzleX;
    public readonly float MuzzleY;
    public readonly float InvScale;
    public readonly FusilladePart[] Parts;

    public FusilladeModel(
        Color outline,
        Color dark,
        Color mid,
        Color light,
        Color trim,
        Color accent,
        float muzzleX,
        float muzzleY,
        float invScale,
        FusilladePart[] parts)
    {
        Outline = outline;
        Dark = dark;
        Mid = mid;
        Light = light;
        Trim = trim;
        Accent = accent;
        MuzzleX = muzzleX;
        MuzzleY = muzzleY;
        InvScale = invScale;
        Parts = parts;
    }

    public Color Resolve(FusilladeShade shade) => shade switch
    {
        FusilladeShade.Dark => Dark,
        FusilladeShade.Mid => Mid,
        FusilladeShade.Light => Light,
        FusilladeShade.Trim => Trim,
        _ => Accent
    };
}

/// <summary>
/// Bespoke 2-screen-pixel-per-logical-pixel silhouette definitions and renderers for SealWeapon46..57.
/// Uses bold dark silhouettes, clean 3-value clusters, limited faction-grade palettes, and one hot accent per gun.
/// </summary>
internal static class FusilladeArt
{
    internal static readonly Color Ink = new(18, 16, 26);

    private static readonly FusilladeModel[] Models = BuildModels();

    internal static FusilladeModel GetModel(int gunId)
    {
        int idx = Math.Clamp(gunId - 46, 0, Models.Length - 1);
        return Models[idx];
    }

    // =========================================================================
    // 1. Inventory & World Icon Rendering (Exact 1:1 Silhouette Match)
    // =========================================================================

    internal static void DrawIcon(SpriteBatch sb, int gunId, Vector2 center, Color tint, float rotation, float scale)
    {
        ArmorySprites.Icon(sb, gunId, center, tint, rotation, scale);
    }

    // =========================================================================
    // 2. Held Weapon DrawData Emission (PlayerDrawLayer, Zero SpriteBatch Flush)
    // =========================================================================

    internal static void AppendHeldWeapon(
        List<DrawData> cache,
        int gunId,
        Vector2 anchorWorld,
        float aimAngle,
        int direction,
        float gravDir,
        Color lightColor,
        FusilladePlayer state)
    {
        if (Main.dedServ) return;
        var m = GetModel(gunId);
        var fwd = aimAngle.ToRotationVector2();
        float sign = direction * gravDir;
        var up = new Vector2(fwd.Y, -fwd.X) * sign;
        Vector2 muzzle = anchorWorld + fwd * m.MuzzleX + up * m.MuzzleY;
        float heat = gunId == 53 ? MathHelper.Clamp(state.RotaryHeat * .01f, 0f, 1f) : 0f;
        var lit = Color.Lerp(lightColor, m.Accent, heat * .24f);
        ArmorySprites.AtMuzzle(cache, gunId, muzzle, aimAngle, sign < 0, lit, m.MuzzleX + 11f);
        // Retain the gameplay markers on the moving receiver, independent of inventory art.
        int charges = gunId switch { 46 => state.SightStacks, 57 => state.RailBanks, 53 => (int)(state.RotaryHeat / 30), _ => 0 };
        for (int i = 0; i < Math.Min(charges, 4); ++i)
        {
            var point = anchorWorld + up * 5f + fwd * (i * 4f - 7f - state.SlideOffset * 4f);
            AddSeg(cache, point, point + up * 3f, Color.Lerp(m.Accent, Color.White, .28f * BattleEffects.Flash), 2f);
        }
    }

    internal static void AppendMuzzleFlash(List<DrawData> cache, FusilladePlayer state)
    {
        if (state.MuzzleTicks <= 0 || state.MuzzleMax <= 0 || state.MuzzleKind == FusilladeMuzzleKind.None)
            return;

        float prog = state.MuzzleTicks / (float)state.MuzzleMax;
        float flash = BattleEffects.Flash;
        float scale = state.MuzzleScale * (0.65f + 0.35f * prog);
        float alpha = prog * (0.62f + 0.38f * flash);

        Vector2 muzzle = ArsenalFx.Snap2(state.MuzzlePos);
        Vector2 fwd = state.MuzzleDir.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-fwd.Y, fwd.X);

        (Color outer, Color mid, Color core, float len, float wid, bool sideVents, bool wideFan) = state.MuzzleKind switch
        {
            FusilladeMuzzleKind.ShotgunBlast => (new Color(188, 46, 22), new Color(252, 162, 48), new Color(255, 246, 204), 26f, 12f, false, true),
            FusilladeMuzzleKind.FlamerJet => (new Color(196, 56, 18), new Color(255, 148, 34), new Color(255, 238, 166), 28f, 14f, false, true),
            FusilladeMuzzleKind.CrimsonLas => (new Color(172, 24, 42), new Color(255, 62, 82), new Color(255, 228, 232), 20f, 8f, false, false),
            FusilladeMuzzleKind.StormTwin => (new Color(204, 72, 22), new Color(252, 198, 72), new Color(255, 250, 214), 22f, 10f, true, false),
            FusilladeMuzzleKind.ToxinNeedle => (new Color(44, 118, 62), new Color(118, 238, 118), new Color(236, 255, 224), 16f, 6f, false, false),
            FusilladeMuzzleKind.CyanArc => (new Color(32, 118, 182), new Color(92, 234, 255), new Color(236, 254, 255), 22f, 8f, true, false),
            FusilladeMuzzleKind.RotaryGatling => (new Color(206, 84, 20), new Color(255, 192, 62), new Color(255, 250, 212), 26f, 10f, true, false),
            FusilladeMuzzleKind.ThermalCulverin => (new Color(184, 30, 22), new Color(255, 114, 42), new Color(255, 242, 198), 28f, 12f, false, true),
            FusilladeMuzzleKind.AzurePulse => (new Color(34, 96, 206), new Color(84, 208, 255), new Color(232, 252, 255), 20f, 8f, false, false),
            FusilladeMuzzleKind.VioletGrav => (new Color(88, 42, 178), new Color(174, 112, 255), new Color(236, 255, 244), 22f, 12f, true, false),
            FusilladeMuzzleKind.RailDischarge => (new Color(34, 134, 212), new Color(124, 244, 255), new Color(255, 252, 226), 34f, 12f, true, false),
            _ => (new Color(204, 88, 24), new Color(252, 184, 64), new Color(255, 246, 204), 18f, 8f, false, false)
        };

        AddSeg(cache, muzzle, muzzle + fwd * (len * scale), outer * alpha, wid * scale);
        AddSeg(cache, muzzle + fwd * 2f, muzzle + fwd * (len * 0.74f * scale), mid * alpha, wid * 0.6f * scale);
        AddSeg(cache, muzzle + fwd * 2f, muzzle + fwd * (len * 0.42f * scale), core * (prog * flash), MathF.Max(2f, wid * 0.35f * scale));

        if (sideVents)
        {
            Vector2 vent = muzzle + fwd * (4f * scale);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 vDir = (fwd * 0.32f + perp * (s * 0.94f)).SafeNormalize(perp * s);
                AddSeg(cache, vent, vent + vDir * (11f * scale), outer * (alpha * 0.85f), 4f * scale);
                AddSeg(cache, vent, vent + vDir * (6f * scale), core * (prog * flash * 0.9f), 2f * scale);
            }
        }
        else if (wideFan)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 fDir = fwd.RotatedBy(s * 0.36f);
                AddSeg(cache, muzzle, muzzle + fDir * (len * 0.68f * scale), outer * (alpha * 0.85f), 6f * scale);
                AddSeg(cache, muzzle, muzzle + fDir * (len * 0.45f * scale), mid * (prog * flash), 2f * scale);
            }
        }
    }

    // =========================================================================
    // 4. Shared World-Space 2x2 Pixel Trail & Burst Helpers
    // =========================================================================

    internal static void DrawTracerTrail(Projectile p, Color outer, Color core, float width, int maxSteps = 6)
    {
        if (Main.dedServ) return;
        float flash = BattleEffects.Flash;
        Vector2 tip = p.Center;
        int limit = Math.Min(maxSteps, p.oldPos.Length);
        for (int i = 0; i < limit; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            float f = 1f - i / (float)limit;
            Vector2 next = p.oldPos[i] + p.Size * 0.5f;
            ArsenalFx.PixelLine(tip, next, Ink * (f * 0.6f), width * f + 4f);
            ArsenalFx.PixelLine(tip, next, outer * (f * 0.88f), MathF.Max(2f, width * f));
            if (i < 3)
                ArsenalFx.PixelLine(tip, next, core * (f * 0.92f * flash), 2f);
            tip = next;
        }
    }

    internal static void DrawCrispBeam(Vector2 start, Vector2 end, Color outer, Color mid, Color core, float width, float fade, bool withRings = false, float ringSpacing = 96f)
    {
        if (Main.dedServ || fade <= 0.02f) return;
        Vector2 delta = end - start;
        float len = delta.Length();
        if (len < 2f) return;
        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);
        float flash = BattleEffects.Flash;
        float w = MathF.Max(2f, width * (0.45f + 0.55f * fade));

        if (!BattleEffects.Reduced)
            ArsenalFx.PixelLine(start, end, new Color(mid.R, mid.G, mid.B, 0) * (0.22f * fade * flash), w + 8f);

        ArsenalFx.PixelLine(start, end, Ink * (0.80f * fade), w + 4f);
        ArsenalFx.PixelLine(start, end, outer * (0.92f * fade), w + 2f);
        ArsenalFx.PixelLine(start, end, mid * (0.95f * fade * (0.72f + 0.28f * flash)), w);
        if (w >= 4f)
            ArsenalFx.PixelLine(start, end, core * (fade * (0.7f + 0.3f * flash)), MathF.Max(2f, w * 0.42f));

        if (withRings && len > 48f)
        {
            int count = Math.Clamp((int)(len / ringSpacing), 1, BattleEffects.Reduced ? 4 : 7);
            float half = (w + 10f) * (0.7f + 0.3f * fade);
            for (int i = 1; i <= count; i++)
            {
                Vector2 pt = Vector2.Lerp(start, end, i / (float)(count + 1));
                ArsenalFx.PixelLine(pt - perp * half, pt + perp * half, Ink * (0.85f * fade), 6f);
                ArsenalFx.PixelLine(pt - perp * (half - 2f), pt + perp * (half - 2f), core * (fade * flash), 2f);
            }
        }
    }

    internal static void DrawPixelBurst(Vector2 center, float radius, float progress, float fade, Color outer, Color mid, Color core, int rays, int seed)
    {
        if (Main.dedServ || fade <= 0.02f) return;
        float flash = BattleEffects.Flash;
        int n = BattleEffects.Reduced ? Math.Max(4, rays - 2) : rays;
        float rOuter = radius * (0.35f + 0.65f * progress);

        for (int i = 0; i < n; i++)
        {
            float ang = i * (MathHelper.TwoPi / n) + ArsenalFx.HashSigned(seed + i * 19) * 0.22f;
            Vector2 d = ang.ToRotationVector2();
            float r1 = rOuter * (0.82f + 0.22f * ((i & 1) == 0 ? 1f : 0.55f));
            float r0 = r1 * MathHelper.Lerp(0.15f, 0.68f, progress);
            float th = MathF.Max(2f, 8f * (1f - progress * 0.5f));
            ArsenalFx.PixelLine(center + d * r0, center + d * r1, Ink * (0.88f * fade), th + 4f);
            ArsenalFx.PixelLine(center + d * r0, center + d * r1, outer * (0.92f * fade), th + 2f);
            ArsenalFx.PixelLine(center + d * r0, center + d * r1, mid * (0.94f * fade * (0.72f + 0.28f * flash)), MathF.Max(2f, th - 2f));
        }

        ArsenalFx.ShockRing(center, rOuter * 0.92f, outer, mid, 2f, 18, fade * 0.85f);

        if (progress < 0.45f)
        {
            float cFade = 1f - progress / 0.45f;
            float sz = MathF.Max(6f, radius * 0.26f * cFade);
            ArsenalFx.PixelRect(center, sz + 4f, sz + 4f, MathHelper.PiOver4, Ink * cFade);
            ArsenalFx.PixelRect(center, sz, sz, MathHelper.PiOver4, core * (cFade * flash));
        }
    }

    internal static void AddSeg(List<DrawData> cache, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0f || color.A == 0) return;
        float thick = MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f);
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(from) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, thick),
            SpriteEffects.None,
            0
        ));
    }

    private static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255)
    );

    // =========================================================================
    // 5. All 12 Distinctive Gun Silhouettes (SealWeapon46 .. SealWeapon57)
    // Coordinates in logical 2px units: +X = forward toward muzzle, +Y = up
    // =========================================================================

    private static FusilladeModel[] BuildModels() =>
    [
        // 46: Trench Autogun — wood stock, iron receiver, curved box mag, underbarrel grenade tube, amber optic pips
        new FusilladeModel(
            Ink, new Color(84, 54, 34), new Color(86, 94, 108), new Color(164, 178, 194), new Color(142, 92, 54), new Color(255, 192, 68),
            muzzleX: 28f, muzzleY: 4f, invScale: 0.72f, parts: []),

        // 47: Breacher Combat Shotgun — chunky crimson-trimmed trench gun, perforated heat shield, pump forend, heavy breech
        new FusilladeModel(
            Ink, new Color(56, 48, 56), new Color(96, 94, 106), new Color(188, 194, 208), new Color(172, 42, 44), new Color(255, 128, 46),
            muzzleX: 26f, muzzleY: 4f, invScale: 0.76f, parts: []),

        // 48: Censer Pyre-Flamer — bronze/iron housing, slung pressurized promethium canister, flared brazier nozzle + pilot flame
        new FusilladeModel(
            Ink, new Color(68, 44, 30), new Color(122, 86, 48), new Color(204, 168, 96), new Color(164, 52, 34), new Color(255, 174, 48),
            muzzleX: 28f, muzzleY: 2f, invScale: 0.74f, parts: []),

        // 49: Vigil Long-Las Rifle — ultra-long slender barrel, high optic scope, olive-slate chassis, crimson focal lens
        new FusilladeModel(
            Ink, new Color(46, 56, 48), new Color(78, 94, 82), new Color(156, 174, 160), new Color(166, 134, 62), new Color(255, 58, 78),
            muzzleX: 34f, muzzleY: 2f, invScale: 0.64f, parts: []),

        // 50: Twin-Linked Storm Carbine — boxy double-wide iron/gold receiver, huge drum/box mag, twin staggered barrels
        new FusilladeModel(
            Ink, new Color(40, 44, 58), new Color(76, 86, 108), new Color(176, 194, 214), new Color(204, 152, 48), new Color(255, 206, 76),
            muzzleX: 26f, muzzleY: 2f, invScale: 0.76f, parts: []),

        // 51: Spire Needle Carbine — sleek organic-obsidian curved silhouette, dorsal venom spines, glowing emerald-violet toxin chamber
        new FusilladeModel(
            Ink, new Color(36, 26, 48), new Color(76, 52, 98), new Color(176, 162, 194), new Color(198, 182, 142), new Color(108, 248, 122),
            muzzleX: 30f, muzzleY: 4f, invScale: 0.68f, parts: []),

        // 52: Galvanic Arc Carbine — mahogany stock, iron receiver, stepped copper induction rings, bright electric cyan spark core
        new FusilladeModel(
            Ink, new Color(74, 38, 26), new Color(92, 96, 110), new Color(190, 202, 218), new Color(204, 126, 56), new Color(84, 238, 255),
            muzzleX: 30f, muzzleY: 4f, invScale: 0.68f, parts: []),

        // 53: Rotary Assault Cannon — heavy underslung gatling, top chainsaw carry handle, 3 oscillating rotary barrels, molten heat glow
        new FusilladeModel(
            Ink, new Color(42, 46, 54), new Color(82, 90, 104), new Color(172, 184, 198), new Color(214, 168, 44), new Color(255, 142, 38),
            muzzleX: 30f, muzzleY: -2f, invScale: 0.68f, parts: []),

        // 54: Thermal Ray Culverin — long ribbed cooling-fin barrel, burgundy-iron casing, incandescent scarlet-orange radiator coils
        new FusilladeModel(
            Ink, new Color(62, 24, 30), new Color(114, 46, 54), new Color(192, 168, 162), new Color(196, 148, 66), new Color(255, 86, 38),
            muzzleX: 32f, muzzleY: 2f, invScale: 0.66f, parts: []),

        // 55: Pulse Accelerator Carbine — crisp angular blue-white ceramic bullpup, twin forward-swept rails, azure holographic marker
        new FusilladeModel(
            Ink, new Color(46, 62, 84), new Color(148, 166, 184), new Color(224, 234, 244), new Color(56, 104, 166), new Color(72, 224, 255),
            muzzleX: 28f, muzzleY: 2f, invScale: 0.72f, parts: []),

        // 56: Graviton Flux Cannon — bulbous titanium housing, concentric gyroscopic ring emitter muzzle, luminous violet-emerald core
        new FusilladeModel(
            Ink, new Color(36, 40, 56), new Color(84, 92, 118), new Color(172, 184, 212), new Color(92, 184, 152), new Color(178, 102, 255),
            muzzleX: 28f, muzzleY: 2f, invScale: 0.72f, parts: []),

        // 57: Twin-Rail Siege Marksman — colossal twin parallel electromagnetic rails, heavy dark-steel spine, 3 glowing capacitor banks
        new FusilladeModel(
            Ink, new Color(28, 34, 46), new Color(64, 76, 98), new Color(176, 196, 220), new Color(214, 178, 76), new Color(102, 242, 255),
            muzzleX: 36f, muzzleY: 2f, invScale: 0.60f, parts: []),
    ];
}
