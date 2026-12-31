using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

using Warhammer40kMod.Common.Ascension;

namespace Warhammer40kMod.Content.Trophies;

/// <summary>
/// Client-only 2x2 coarse-pixel layered renderers for the Three Fronts signature weapons.
/// Combines existing transparent project textures with crisp geometric pixel overlays to form
/// unmistakable icons (inventory & world drop) and combat silhouettes without new PNGs or runtime textures.
/// </summary>
internal static class TrophyArt
{
    // Shared Gothic Ink & Metallic Trim
    internal static readonly Color InkDark = new(18, 16, 28);

    // Chapter A (VigilPrism): Warp Violet + Prism Turquoise + Sanctified Gold
    internal static readonly Color VigilVioletDark = new(62, 26, 118);
    internal static readonly Color VigilVioletMid = new(134, 72, 218);
    internal static readonly Color VigilCyan = new(74, 224, 255);
    internal static readonly Color VigilGold = new(242, 198, 84);
    internal static readonly Color VigilCore = new(236, 252, 255);

    // Chapter C (BroodMortar): Tyranid Chitin Purple + Bone Carapace + Crimson/Chartreuse Acid
    internal static readonly Color BroodInk = new(22, 12, 26);
    internal static readonly Color BroodChitin = new(96, 44, 118);
    internal static readonly Color BroodBone = new(224, 206, 166);
    internal static readonly Color BroodCrimson = new(198, 42, 74);
    internal static readonly Color BroodAcidMid = new(134, 204, 58);
    internal static readonly Color BroodAcidBright = new(206, 248, 108);
    internal static readonly Color BroodCore = new(246, 255, 204);

    // Chapter B (OathGlaive): Cold Imperial Iron + Dark/Bright Gold + Purity Crimson Seal
    internal static readonly Color OathIronDark = new(44, 52, 68);
    internal static readonly Color OathSteel = new(194, 214, 234);
    internal static readonly Color OathGoldDark = new(168, 114, 28);
    internal static readonly Color OathGoldBright = new(250, 214, 96);
    internal static readonly Color OathSealRed = new(206, 46, 54);
    internal static readonly Color OathCore = new(255, 250, 220);

    // =========================================================================
    // 1. Layered Weapon Icons (Inventory & World Drop)
    // =========================================================================

    internal static Vector2 InventoryCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale) =>
        position + (frame.Size() * 0.5f - origin) * scale;

    internal static void DrawVigilPrismIcon(
        SpriteBatch sb, Vector2 center, Color tint, float rotation, float scale)
    {
        ArmorySprites.Icon(sb, 108, center, tint, rotation - MathHelper.PiOver4, scale);
    }

    internal static void DrawBroodMortarIcon(
        SpriteBatch sb, Vector2 center, Color tint, float rotation, float scale)
    {
        ArmorySprites.Icon(sb, 109, center, tint, rotation, scale);
    }

    internal static void DrawOathGlaiveIcon(
        SpriteBatch sb, Vector2 center, Color tint, float rotation, float scale)
    {
        ArmorySprites.Icon(sb, 107, center, tint, rotation - MathHelper.PiOver4, scale);
    }

    // =========================================================================
    // 2. World-Space 2x2 Pixel Helpers (Zero Allocations, dedServ Safe)
    // =========================================================================

    internal static void DrawVigilBeam(
        Vector2 start, Vector2 end, int bounceDepth, float progress, float fade, int seed)
    {
        if (Main.dedServ || fade <= 0.02f) return;

        Vector2 delta = end - start;
        float length = delta.Length();
        if (length < 4f) return;

        Vector2 dir = delta / length;
        Vector2 perp = new(-dir.Y, dir.X);
        float flash = BattleEffects.Flash;
        bool reduced = BattleEffects.Reduced;

        // Tiered beam palette: Direct (Violet-Cyan) -> Refracted (Cyan-Gold) -> Convergent Crossfire (Gold-White)
        Color outer = bounceDepth switch
        {
            2 => new Color(168, 108, 22),
            1 => new Color(26, 98, 168),
            _ => VigilVioletDark
        };
        Color mid = bounceDepth switch
        {
            2 => VigilGold,
            1 => VigilCyan,
            _ => VigilVioletMid
        };
        Color core = bounceDepth switch
        {
            2 => reduced ? VigilGold : OathCore,
            1 => reduced ? VigilCyan : VigilCore,
            _ => reduced ? VigilVioletMid : VigilCyan
        };

        float baseWidth = bounceDepth switch { 2 => 10f, 1 => 8f, _ => 6f };
        float width = MathF.Max(2f, baseWidth * (0.45f + 0.55f * fade));

        // Subtle additive glow skipped under ReduceFlashes
        if (!reduced)
        {
            ArsenalFx.PixelLine(start, end, new Color(mid.R, mid.G, mid.B, 0) * (0.24f * fade * flash), width + 8f);
        }

        // 3-tier crisp beam body (dark ink silhouette -> saturated mid -> hot inner core)
        ArsenalFx.PixelLine(start, end, InkDark * (0.78f * fade), width + 4f);
        ArsenalFx.PixelLine(start, end, outer * (0.92f * fade), width + 2f);
        ArsenalFx.PixelLine(start, end, mid * (0.95f * fade * (0.72f + 0.28f * flash)), width);
        if (width >= 4f)
        {
            ArsenalFx.PixelLine(start, end, core * (fade * (0.65f + 0.35f * flash)), MathF.Max(2f, width * 0.42f));
        }

        // Harmonic crystal prism diamonds spaced rhythmically along the beam
        int nodes = Math.Clamp((int)(length / 92f), 1, reduced ? 4 : 6);
        for (int i = 1; i <= nodes; i++)
        {
            float t = (i / (float)(nodes + 1)) + progress * 0.08f;
            if (t > 0.96f) continue;
            Vector2 p = Vector2.Lerp(start, end, t);
            float sz = (bounceDepth >= 1 ? 8f : 6f) * (0.55f + 0.45f * fade);
            ArsenalFx.PixelRect(p, sz + 4f, sz + 4f, MathHelper.PiOver4, InkDark * (0.8f * fade));
            ArsenalFx.PixelRect(p, sz, sz, MathHelper.PiOver4, mid * fade);
            ArsenalFx.PixelRect(p, MathF.Max(2f, sz - 4f), MathF.Max(2f, sz - 4f), MathHelper.PiOver4, core * (fade * flash));
        }

        // Crisp refraction starburst at impact/endpoint on early ticks
        if (fade > 0.45f)
        {
            float r = (10f + 8f * bounceDepth) * (1.25f - 0.35f * fade);
            for (int i = 0; i < 4; i++)
            {
                float a = MathHelper.PiOver4 + i * MathHelper.PiOver2 + (seed % 7) * 0.08f;
                Vector2 v = a.ToRotationVector2();
                ArsenalFx.PixelLine(end - v * r, end + v * r, mid * (fade * 0.85f), 2f);
            }
            ArsenalFx.PixelRect(end, 8f, 8f, 0f, core * (fade * flash));
        }
    }

    internal static void DrawBroodBlast(
        Vector2 center, float maxRadius, int timeLeft, int totalLife, bool overripe, int detonationMode, int seed)
    {
        if (Main.dedServ || timeLeft <= 0) return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float prog = 1f - timeLeft / (float)totalLife; // 0 -> 1
        float expand = 1f - MathF.Pow(1f - Math.Clamp(prog * 1.45f, 0f, 1f), 2.5f);
        float radius = maxRadius * (0.34f + 0.66f * expand);
        float fade = timeLeft >= 6 ? 1f : timeLeft / 6f;

        Color ringOuter = detonationMode >= 2 ? BroodCrimson : BroodChitin;
        Color ringMid = overripe ? BroodAcidBright : BroodAcidMid;
        Color coreCol = reduced ? BroodAcidBright : BroodCore;

        // 1. Segmented organic bio-shockwave ring (avoids flat single-color circle)
        int petals = reduced ? 6 : 8;
        for (int i = 0; i < petals; i++)
        {
            float ang = i * (MathHelper.TwoPi / petals) + ArsenalFx.HashSigned(seed + i * 17) * 0.16f;
            float rScale = 0.86f + 0.20f * ((i & 1) == 0 ? 1f : 0.45f);
            float r1 = radius * rScale;
            float r0 = r1 * MathHelper.Lerp(0.18f, 0.72f, prog);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 p0 = center + dir * r0;
            Vector2 p1 = center + dir * r1;
            float thick = MathF.Max(2f, (overripe ? 10f : 8f) * (1f - prog * 0.55f));

            ArsenalFx.PixelLine(p0, p1, BroodInk * (0.9f * fade), thick + 4f);
            ArsenalFx.PixelLine(p0, p1, ringOuter * (0.92f * fade), thick + 2f);
            ArsenalFx.PixelLine(p0, p1, ringMid * (0.94f * fade * (0.72f + 0.28f * flash)), MathF.Max(2f, thick - 2f));
        }

        // 2. Crisp perimeter chitin-acid ring on active blast ticks
        if (timeLeft >= 5)
        {
            ArsenalFx.ShockRing(center, radius * 0.94f, ringOuter, ringMid, overripe ? 4f : 2f, 20, fade * 0.85f);
        }

        // 3. Brief central rupture core (first 5 ticks only, zero full-screen washout)
        if (timeLeft >= totalLife - 5)
        {
            float cFade = (timeLeft - (totalLife - 5)) / 5f;
            float cSz = (overripe ? 24f : 18f) * (0.65f + 0.35f * cFade);
            ArsenalFx.PixelRect(center, cSz + 4f, cSz + 4f, MathHelper.PiOver4, BroodInk * cFade);
            ArsenalFx.PixelRect(center, cSz, cSz, MathHelper.PiOver4, BroodCrimson * cFade);
            ArsenalFx.PixelRect(center, MathF.Max(4f, cSz - 8f), MathF.Max(4f, cSz - 8f), 0f, coreCol * (cFade * flash));
        }

        // 4. Flying bone-carapace barbs & acid droplets
        int shards = reduced ? 4 : 6;
        for (int i = 0; i < shards; i++)
        {
            float ang = i * (MathHelper.TwoPi / shards) + 0.42f + ArsenalFx.HashSigned(seed + i * 29) * 0.25f;
            float dist = radius * (0.72f + 0.36f * prog);
            Vector2 sp = center + ang.ToRotationVector2() * dist;
            ArsenalFx.PixelRect(sp, 8f, 6f, ang, BroodInk * (0.85f * fade));
            ArsenalFx.PixelRect(sp, 4f, 2f, ang, (i % 2 == 0 ? BroodBone : BroodAcidBright) * fade);
        }
    }

    private static void UiBox(SpriteBatch sb, Vector2 center, float w, float h, float rot, Color color)
    {
        if (color.A == 0 || w <= 0f || h <= 0f) return;
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            center,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(1f, w), MathF.Max(1f, h)),
            SpriteEffects.None,
            0f
        );
    }

    private static Color MultiplyColor(Color a, Color b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255)
    );
}
