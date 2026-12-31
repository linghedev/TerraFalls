using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only 2x2 coarse-pixel silhouette & custom impact renderer for Module Edge (SealWeapon34..45).
/// Zero runtime Texture2D allocations, zero SpriteBatch Begin/End calls, bold InkDark silhouettes,
/// 3-value metallic clusters, one hot accent per weapon, strict Main.dedServ & ReduceFlashes compliance.
/// </summary>
internal static class EdgeArt
{
    internal static readonly Color InkDark = new(18, 16, 28);
    internal static readonly Color SteelDark = new(50, 58, 74);
    internal static readonly Color SteelMid = new(118, 130, 150);
    internal static readonly Color SteelBright = new(208, 222, 238);

    // Signature hot accents (1 per weapon)
    internal static readonly Color AccentAmber = new(246, 184, 58);      // 34 Trench Dirk
    internal static readonly Color AccentOrange = new(248, 118, 36);     // 35 Breacher Maul
    internal static readonly Color AccentCyan = new(74, 228, 255);       // 36 Sabre-Buckler
    internal static readonly Color AccentCrimson = new(226, 48, 66);     // 37 Pike-Halberd
    internal static readonly Color AccentCinder = new(238, 72, 40);      // 38 Hook-Cleaver
    internal static readonly Color AccentTeal = new(96, 242, 214);       // 39 Valkyrie Wing-Glaives
    internal static readonly Color AccentGold = new(252, 212, 86);       // 40 Aegis Tower-Lance
    internal static readonly Color AccentEmerald = new(66, 244, 138);    // 41 Phase-Scythe Reaver
    internal static readonly Color AccentMagma = new(255, 138, 34);      // 42 Furnace Chain-Flail
    internal static readonly Color AccentVolt = new(176, 114, 255);      // 43 Tempest Naginata
    internal static readonly Color AccentSolar = new(255, 206, 68);      // 44 Sun-Anvil Greatsword
    internal static readonly Color AccentVoid = new(234, 68, 218);       // 45 Void-Crowned Executioner

    internal readonly struct Palette
    {
        public readonly Color Dark;
        public readonly Color Mid;
        public readonly Color Light;
        public readonly Color Accent;
        public readonly Color Core;

        public Palette(Color dark, Color mid, Color light, Color accent, Color core)
        {
            Dark = dark;
            Mid = mid;
            Light = light;
            Accent = accent;
            Core = core;
        }
    }

    internal static Palette GetPalette(EdgeWeaponId id) => id switch
    {
        EdgeWeaponId.TrenchDirk => new(new(54, 48, 44), new(118, 114, 108), new(202, 206, 214), AccentAmber, new(255, 242, 192)),
        EdgeWeaponId.BreacherMaul => new(new(46, 50, 62), new(98, 106, 122), new(174, 184, 198), AccentOrange, new(255, 232, 168)),
        EdgeWeaponId.SabreBuckler => new(new(34, 48, 78), new(114, 134, 164), new(216, 230, 244), AccentCyan, new(234, 252, 255)),
        EdgeWeaponId.PikeHalberd => new(new(56, 52, 42), new(106, 110, 116), new(194, 202, 210), AccentCrimson, new(255, 218, 214)),
        EdgeWeaponId.HookCleaver => new(new(58, 38, 36), new(116, 98, 92), new(198, 186, 174), AccentCinder, new(255, 224, 172)),
        EdgeWeaponId.WingGlaives => new(new(48, 62, 74), new(146, 168, 184), new(232, 242, 248), AccentTeal, new(236, 255, 248)),
        EdgeWeaponId.AegisLance => new(new(48, 52, 66), new(134, 140, 152), new(224, 224, 216), AccentGold, new(255, 250, 216)),
        EdgeWeaponId.PhaseScythe => new(new(28, 36, 38), new(68, 84, 86), new(144, 176, 168), AccentEmerald, new(222, 255, 236)),
        EdgeWeaponId.FurnaceFlail => new(new(44, 34, 32), new(98, 76, 64), new(172, 142, 108), AccentMagma, new(255, 244, 182)),
        EdgeWeaponId.TempestNaginata => new(new(36, 38, 58), new(106, 112, 142), new(218, 222, 238), AccentVolt, new(244, 234, 255)),
        EdgeWeaponId.SunAnvil => new(new(68, 46, 26), new(156, 112, 52), new(234, 206, 134), AccentSolar, new(255, 252, 214)),
        EdgeWeaponId.VoidExecutioner => new(new(30, 24, 46), new(98, 92, 124), new(214, 218, 236), AccentVoid, new(255, 228, 252)),
        _ => new(SteelDark, SteelMid, SteelBright, AccentGold, Color.White)
    };

    internal static Color WeaponAccent(EdgeWeaponId id) => GetPalette(id).Accent;

    // -------------------------------------------------------------------------
    // 1. Inventory & World Icon Renderer
    // -------------------------------------------------------------------------
    internal static void DrawWeaponIcon(
        SpriteBatch sb, EdgeWeaponId id, Vector2 screenCenter, Color tint, float rotation, float scale)
    {
        ArmorySprites.Icon(sb, (int)id, screenCenter, tint, rotation, scale);
    }

    // -------------------------------------------------------------------------
    // 2. PlayerDrawLayer Idle Held Weapon Appender
    // -------------------------------------------------------------------------
    internal static void AppendWeaponToDrawCache(
        List<DrawData> cache, EdgeWeaponId id, Vector2 gripWorld, float angle, int facing, Color lightColor, float scale, bool empowered)
    {
        ArmorySprites.InHand(cache, (int)id, gripWorld, angle, facing < 0, lightColor, scale, empowered ? 1f : 0f);
    }

    // -------------------------------------------------------------------------
    // 3. Active Combat World-Space Weapon Silhouette Renderer
    // -------------------------------------------------------------------------
    internal static void DrawWeaponWorld(
        EdgeWeaponId id, Vector2 gripWorld, float angle, int facing, Color lightColor, float scale = 1f, bool empowered = false, float opacity = 1f)
    {
        if (opacity <= .02f) return;
        var tint = empowered ? Color.Lerp(lightColor, Color.White, .22f * BattleEffects.Flash) : lightColor;
        ArmorySprites.Strike((int)id, gripWorld, angle, facing < 0, tint * opacity, scale);
    }

    // Special flail head only (for FurnaceFlail physics projectile)
    internal static void DrawFlailHead(Vector2 center, float rotation, float heatRatio, Color lightColor, float scale = 1f)
    {
        if (Main.dedServ) return;
        Palette pal = GetPalette(EdgeWeaponId.FurnaceFlail);
        bool redline = heatRatio >= 0.78f;
        Color shellDark = Mul(pal.Dark, lightColor);
        Color shellMid = Mul(pal.Mid, lightColor);
        Color coreCol = Color.Lerp(pal.Accent, pal.Core, Math.Clamp(heatRatio, 0f, 1f) * BattleEffects.Flash);

        // 4 spikes outline + body
        for (int i = 0; i < 4; i++)
        {
            float a = rotation + i * MathHelper.PiOver2;
            Vector2 sp = center + a.ToRotationVector2() * (14f * scale);
            ArsenalFx.PixelRect(sp, 10f * scale, 8f * scale, a, InkDark);
        }
        ArsenalFx.PixelRect(center, 26f * scale, 26f * scale, rotation, InkDark);
        ArsenalFx.PixelRect(center, 22f * scale, 22f * scale, rotation + MathHelper.PiOver4, InkDark);

        for (int i = 0; i < 4; i++)
        {
            float a = rotation + i * MathHelper.PiOver2;
            Vector2 sp = center + a.ToRotationVector2() * (14f * scale);
            ArsenalFx.PixelRect(sp, 6f * scale, 4f * scale, a, redline ? pal.Accent : Mul(pal.Light, lightColor));
        }

        ArsenalFx.PixelRect(center, 20f * scale, 20f * scale, rotation, shellDark);
        ArsenalFx.PixelRect(center, 16f * scale, 16f * scale, rotation + MathHelper.PiOver4, shellMid);
        ArsenalFx.PixelRect(center, 10f * scale, 10f * scale, rotation, coreCol);
        if (heatRatio >= 0.35f)
            ArsenalFx.PixelRect(center, 6f * scale, 6f * scale, rotation + MathHelper.PiOver4, pal.Core * BattleEffects.Flash);
    }

    internal static void DrawUiDiamond(SpriteBatch sb, Vector2 screenPos, float size, Color outline, Color fill)
    {
        if (Main.dedServ) return;
        Texture2D px = TextureAssets.MagicPixel.Value;
        Vector2 p = new(MathF.Round(screenPos.X * 0.5f) * 2f, MathF.Round(screenPos.Y * 0.5f) * 2f);
        sb.Draw(px, p, new Rectangle(0, 0, 1, 1), outline, MathHelper.PiOver4,
            new Vector2(0.5f, 0.5f), new Vector2(size + 4f, size + 4f), SpriteEffects.None, 0f);
        sb.Draw(px, p, new Rectangle(0, 0, 1, 1), fill, MathHelper.PiOver4,
            new Vector2(0.5f, 0.5f), new Vector2(size, size), SpriteEffects.None, 0f);
    }

    // -------------------------------------------------------------------------
    // 4. 12 Bespoke Telegraphed Hit & Impact Animations (2x2 Coarse Pixel)
    // -------------------------------------------------------------------------
    internal static void DrawImpact(
        EdgeImpactStyle style, Vector2 center, Vector2 axis, int timeLeft, int totalLife, float power, int seed)
    {
        if (Main.dedServ || timeLeft <= 0) return;
        float prog = Math.Clamp(1f - timeLeft / (float)Math.Max(1, totalLife), 0f, 1f);
        float fade = timeLeft >= 5 ? 1f : timeLeft / 5f;
        Vector2 dir = axis.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        float flash = BattleEffects.Flash;
        bool reduced = BattleEffects.Reduced;

        switch (style)
        {
            case EdgeImpactStyle.ExposedSlash:
                // Amber surgical X-cross incision + trailing needle sparks
                DrawCrossSlash(center, dir, 36f * power, 8f, prog, fade, new(142, 74, 16), AccentAmber, new(255, 246, 204));
                break;

            case EdgeImpactStyle.BreacherCrater:
                // Heavy molten ground anvil + horizontal rock fissures + flying chips
                DrawAnvilCrater(center, 66f * power, prog, fade, new(146, 44, 16), AccentOrange, new(255, 236, 174), seed, reduced);
                break;

            case EdgeImpactStyle.RiposteCross:
                // Crisp electric-cyan duelist X-parry & riposte starflash
                DrawCrossSlash(center, dir, 52f * power, 10f, prog, fade, new(22, 86, 148), AccentCyan, new(236, 254, 255));
                ArsenalFx.ShockRing(center, (16f + 34f * prog) * power, new(22, 86, 148), AccentCyan, 2f, 12, fade * 0.85f);
                break;

            case EdgeImpactStyle.PlungeShock:
                // Polearm plunge crater + twin angled crimson shock spears kicking outward
                DrawAnvilCrater(center, 82f * power, prog, fade, new(134, 20, 34), AccentCrimson, new(255, 224, 214), seed, reduced);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 tip = center + new Vector2(s * (26f + 46f * prog) * power, -(18f + 24f * (1f - prog)) * power);
                    ArsenalFx.PixelLine(center, tip, InkDark * fade, 10f);
                    ArsenalFx.PixelLine(center, tip, AccentCrimson * fade, 6f);
                    ArsenalFx.PixelLine(center, tip, new Color(255, 228, 220) * (fade * flash), 2f);
                }
                break;

            case EdgeImpactStyle.HookRupture:
                // Serrated cinder-red bleed rupture petals tearing along the pull axis
                DrawPetalBurst(center, dir, 64f * power, 6, prog, fade, new(136, 24, 20), AccentCinder, new(255, 224, 168), seed, reduced);
                break;

            case EdgeImpactStyle.GaleScissor:
                // Twin crisscrossing sky-teal wind crescents
                float span = 0.95f + 0.35f * prog;
                float ang = dir.ToRotation();
                ArsenalFx.SlashRibbon(center - dir * 16f, 44f * power, 10f, ang - span, ang + span * 0.4f,
                    new(22, 104, 108), AccentTeal, new(236, 255, 250), 8, fade);
                ArsenalFx.SlashRibbon(center - dir * 16f, 36f * power, 8f, ang + span, ang - span * 0.4f,
                    new(22, 104, 108), AccentTeal, new(236, 255, 250), 8, fade * 0.88f);
                break;

            case EdgeImpactStyle.AegisCone:
                // Sanctified gold fortress shock-cone with crisp chevron ribs
                for (int i = -1; i <= 1; i++)
                {
                    float a = dir.ToRotation() + i * 0.38f;
                    Vector2 v = a.ToRotationVector2();
                    Vector2 p0 = center + v * (10f * prog * power);
                    Vector2 p1 = center + v * ((32f + 56f * prog) * power);
                    ArsenalFx.PixelLine(p0, p1, InkDark * fade, 12f);
                    ArsenalFx.PixelLine(p0, p1, new Color(168, 114, 24) * fade, 8f);
                    ArsenalFx.PixelLine(p0, p1, AccentGold * (fade * (0.7f + 0.3f * flash)), 4f);
                }
                ArsenalFx.PixelRect(center + dir * (22f * prog * power), 14f, 34f * power, dir.ToRotation(), AccentGold * (fade * 0.72f));
                break;

            case EdgeImpactStyle.PhaseShear:
                // Gauss emerald spatial rift cuts + staggered pixel phase blocks
                DrawCrossSlash(center, dir, 68f * power, 10f, prog, fade, new(16, 102, 58), AccentEmerald, new(226, 255, 238));
                int blocks = reduced ? 3 : 5;
                for (int i = 0; i < blocks; i++)
                {
                    float h = ArsenalFx.HashSigned(seed + i * 19);
                    Vector2 bp = center + dir * (h * 46f * power) + perp * (ArsenalFx.HashSigned(seed + i * 31) * 24f * power);
                    ArsenalFx.PixelRect(bp, 12f, 6f, dir.ToRotation(), InkDark * fade);
                    ArsenalFx.PixelRect(bp, 8f, 2f, dir.ToRotation(), AccentEmerald * (fade * flash));
                }
                break;

            case EdgeImpactStyle.FurnaceSlag:
                // Heavy molten slag eruption petals + dark soot puffs
                DrawPetalBurst(center, -Vector2.UnitY, 84f * power, reduced ? 5 : 7, prog, fade, new(148, 42, 16), AccentMagma, new(255, 248, 194), seed, reduced);
                ArsenalFx.ShockRing(center, (20f + 58f * prog) * power, new(148, 42, 16), AccentMagma, 4f, 16, fade * 0.85f);
                break;

            case EdgeImpactStyle.TempestSever:
                // Stepped volt-violet horizontal lightning seam + conductor ring flash
                Vector2 a0 = center - dir * (58f * power);
                Vector2 a1 = center + dir * (58f * power);
                int stepSeed = seed + (reduced ? 0 : (timeLeft / 4) * 17);
                ArsenalFx.JaggedBolt(a0, a1, new(74, 34, 158), AccentVolt, 6f, 10f, stepSeed, 6, fade);
                ArsenalFx.JaggedBolt(a0, a1, AccentVolt, new(246, 238, 255), 2f, 6f, stepSeed + 9, 6, fade);
                ArsenalFx.ShockRing(center, (18f + 34f * prog) * power, new(74, 34, 158), AccentVolt, 2f, 12, fade);
                break;

            case EdgeImpactStyle.SolarGeyser:
                // Rising Sun-Anvil golden column + scorched horizontal ground seam
                float hCol = (46f + 104f * MathF.Pow(prog, 0.55f)) * power;
                float wCol = (26f * (1f - prog * 0.45f)) * power;
                Vector2 top = center - Vector2.UnitY * hCol;
                ArsenalFx.PixelLine(center, top, InkDark * fade, wCol + 8f);
                ArsenalFx.PixelLine(center, top, new Color(176, 86, 18) * fade, wCol + 4f);
                ArsenalFx.PixelLine(center, top, AccentSolar * (fade * (0.72f + 0.28f * flash)), MathF.Max(4f, wCol));
                ArsenalFx.PixelLine(center, top + Vector2.UnitY * 8f, new Color(255, 252, 224) * (fade * flash), MathF.Max(2f, wCol * 0.42f));
                DrawAnvilCrater(center, 74f * power, prog, fade, new(168, 72, 16), AccentSolar, new(255, 252, 220), seed, reduced);
                break;

            case EdgeImpactStyle.VoidVerdict:
                // Abyssal magenta-ivory twin-prong cross fissure + floating void crown ring
                DrawCrossSlash(center, dir, 92f * power, 12f, prog, fade, new(74, 18, 98), AccentVoid, new(255, 234, 254));
                ArsenalFx.ShockRing(center, (24f + 54f * prog) * power, InkDark, AccentVoid, 4f, 16, fade * 0.92f);
                ArsenalFx.PixelRect(center, 18f * (1f - prog * 0.4f), 18f * (1f - prog * 0.4f), MathHelper.PiOver4, InkDark * fade);
                ArsenalFx.PixelRect(center, 10f * (1f - prog * 0.4f), 10f * (1f - prog * 0.4f), MathHelper.PiOver4, new Color(255, 234, 254) * (fade * flash));
                break;
        }
    }

    private static void DrawCrossSlash(
        Vector2 center, Vector2 dir, float reach, float thickness, float prog, float fade,
        Color dark, Color mid, Color core)
    {
        float expand = 0.45f + 0.65f * MathF.Pow(prog, 0.55f);
        float len = reach * expand;
        float thick = MathF.Max(2f, thickness * (1f - prog * 0.55f));
        float flash = BattleEffects.Flash;

        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 v = dir.RotatedBy(i * 0.58f);
            Vector2 p0 = center - v * (len * 0.65f);
            Vector2 p1 = center + v * len;
            ArsenalFx.PixelLine(p0, p1, InkDark * fade, thick + 6f);
            ArsenalFx.PixelLine(p0, p1, dark * fade, thick + 2f);
            ArsenalFx.PixelLine(p0, p1, mid * (fade * (0.72f + 0.28f * flash)), thick);
            ArsenalFx.PixelLine(center - v * (len * 0.35f), center + v * (len * 0.65f), core * (fade * flash), MathF.Max(2f, thick * 0.42f));
        }
    }

    private static void DrawAnvilCrater(
        Vector2 center, float span, float prog, float fade, Color dark, Color mid, Color core, int seed, bool reduced)
    {
        float curSpan = span * (0.42f + 0.65f * MathF.Pow(prog, 0.5f));
        float flash = BattleEffects.Flash;

        // Ground seam
        ArsenalFx.PixelLine(center - Vector2.UnitX * curSpan, center + Vector2.UnitX * curSpan, InkDark * fade, 10f);
        ArsenalFx.PixelLine(center - Vector2.UnitX * curSpan, center + Vector2.UnitX * curSpan, dark * fade, 6f);
        ArsenalFx.PixelLine(center - Vector2.UnitX * (curSpan * 0.72f), center + Vector2.UnitX * (curSpan * 0.72f),
            core * (fade * flash), 2f);

        // Ballistic rubble chips kicking outward
        int chunks = reduced ? 4 : 6;
        for (int i = 0; i < chunks; i++)
        {
            float side = (i % 2 == 0) ? 1f : -1f;
            float frac = 0.35f + 0.65f * ((i / 2) / (float)Math.Max(1, chunks / 2));
            float dx = side * curSpan * frac;
            float dy = -MathF.Sin(prog * MathHelper.Pi) * (18f + 16f * frac) - 4f;
            Vector2 p = center + new Vector2(dx, dy);
            ArsenalFx.PixelRect(p, 8f, 8f, prog * side * 2f, InkDark * fade);
            ArsenalFx.PixelRect(p, 4f, 4f, prog * side * 2f, (i < 2 ? mid : SteelMid) * fade);
        }
    }

    private static void DrawPetalBurst(
        Vector2 center, Vector2 dir, float maxReach, int petals, float prog, float fade,
        Color dark, Color mid, Color core, int seed, bool reduced)
    {
        float expand = 0.42f + 0.66f * MathF.Pow(prog, 0.55f);
        float innerFrac = MathHelper.Lerp(0.12f, 0.62f, prog);
        float baseAngle = dir.ToRotation();
        float flash = BattleEffects.Flash;

        for (int i = 0; i < petals; i++)
        {
            float a = baseAngle + i * (MathHelper.TwoPi / petals) + ArsenalFx.HashSigned(seed + i * 17) * 0.24f;
            float r1 = maxReach * expand * (0.82f + 0.28f * ((i & 1) == 0 ? 1f : 0.6f));
            float r0 = r1 * innerFrac;
            Vector2 v = a.ToRotationVector2();
            Vector2 p0 = center + v * r0;
            Vector2 p1 = center + v * r1;
            float thick = MathF.Max(2f, 10f * (1f - prog * 0.55f));

            ArsenalFx.PixelLine(p0, p1, InkDark * fade, thick + 6f);
            ArsenalFx.PixelLine(p0, p1, dark * fade, thick + 2f);
            ArsenalFx.PixelLine(p0, p1, mid * (fade * (0.72f + 0.28f * flash)), thick);
            if (!reduced && prog < 0.6f)
                ArsenalFx.PixelLine(p0, Vector2.Lerp(p0, p1, 0.55f), core * (fade * flash), MathF.Max(2f, thick * 0.4f));
        }
    }

    private static float Snap2Min(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    private static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255)
    );
}
