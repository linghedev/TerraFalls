using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only 2x2 coarse-pixel silhouette icon, world sigil, and high-impact VFX library for Canticles (SealWeapon58..69).
/// Uses TextureAssets.MagicPixel exclusively (zero runtime Texture2D creation, zero external assets, zero heap allocations),
/// following bold dark silhouettes, 3-value clusters, limited palettes + one hot accent, and strict ReduceFlashes / dedServ compliance.
/// </summary>
internal static class CanticlesArt
{
    internal static readonly Color Ink = new(18, 16, 28);

    // Per-weapon curated 3-value + hot-accent palettes (58..69)
    internal static readonly Color OmenDark = new(34, 62, 114);
    internal static readonly Color OmenMid = new(76, 178, 244);
    internal static readonly Color OmenGold = new(246, 202, 88);
    internal static readonly Color OmenCore = new(236, 252, 255);

    internal static readonly Color IgnisDark = new(96, 28, 22);
    internal static readonly Color IgnisMid = new(236, 108, 36);
    internal static readonly Color IgnisIron = new(68, 58, 66);
    internal static readonly Color IgnisCore = new(255, 232, 134);

    internal static readonly Color GravDark = new(44, 64, 86);
    internal static readonly Color GravCyan = new(72, 218, 214);
    internal static readonly Color GravAmber = new(244, 174, 72);
    internal static readonly Color GravCore = new(232, 255, 254);

    internal static readonly Color BioDark = new(118, 24, 52);
    internal static readonly Color BioBone = new(220, 206, 178);
    internal static readonly Color BioGreen = new(102, 226, 106);
    internal static readonly Color BioCore = new(238, 255, 200);

    internal static readonly Color BellDark = new(94, 66, 34);
    internal static readonly Color BellBronze = new(196, 152, 84);
    internal static readonly Color BellViolet = new(176, 98, 246);
    internal static readonly Color BellCore = new(255, 234, 174);

    internal static readonly Color HexDark = new(66, 22, 98);
    internal static readonly Color HexMagenta = new(226, 76, 238);
    internal static readonly Color HexIndigo = new(104, 102, 246);
    internal static readonly Color HexCore = new(254, 222, 255);

    internal static readonly Color ChronoDark = new(38, 66, 74);
    internal static readonly Color ChronoGold = new(216, 168, 72);
    internal static readonly Color ChronoTeal = new(62, 228, 202);
    internal static readonly Color ChronoCore = new(252, 246, 212);

    internal static readonly Color NullDark = new(52, 58, 72);
    internal static readonly Color NullSilver = new(164, 178, 196);
    internal static readonly Color NullIvory = new(238, 226, 190);
    internal static readonly Color NullCore = new(255, 255, 255);

    internal static readonly Color StormDark = new(32, 60, 124);
    internal static readonly Color StormCopper = new(198, 112, 58);
    internal static readonly Color StormBlue = new(82, 166, 255);
    internal static readonly Color StormCore = new(230, 248, 255);

    internal static readonly Color LoomDark = new(48, 42, 126);
    internal static readonly Color LoomCyan = new(124, 232, 255);
    internal static readonly Color LoomRose = new(250, 124, 208);
    internal static readonly Color LoomCore = new(250, 246, 255);

    internal static readonly Color SangDark = new(114, 16, 36);
    internal static readonly Color SangRed = new(238, 52, 78);
    internal static readonly Color SangGold = new(244, 198, 92);
    internal static readonly Color SangCore = new(255, 230, 214);

    internal static readonly Color EmpViolet = new(126, 66, 218);
    internal static readonly Color EmpGold = new(246, 202, 78);
    internal static readonly Color EmpCyan = new(88, 224, 248);
    internal static readonly Color EmpCrimson = new(234, 66, 86);
    internal static readonly Color EmpCore = new(255, 252, 232);

    internal static Vector2 InventoryCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale) =>
        position + (frame.Size() * 0.5f - origin) * scale;

    internal static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255)
    );

    // =========================================================================
    // 1. UI / World Icon Primitives (Crisp 2x2 Pixel-Crafted Shapes)
    // =========================================================================

    internal static void DrawWeaponIcon(SpriteBatch sb, int weaponIndex, Vector2 center, Color tint, float rot, float scale)
    {
        ArmorySprites.Icon(sb, weaponIndex, center, tint, rot, scale);
    }

    // =========================================================================
    // 2. World-Space 2x2 Pixel Sigil & High-Impact VFX Helpers
    // =========================================================================

    internal static void DrawOutlinedDiamond(Vector2 center, float size, Color fill, Color core, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.02f) return;
        float s = MathF.Max(4f, MathF.Round(size * 0.5f) * 2f);
        ArsenalFx.PixelRect(center, s + 4f, s + 4f, MathHelper.PiOver4, Ink * (0.88f * alpha));
        ArsenalFx.PixelRect(center, s, s, MathHelper.PiOver4, fill * alpha);
        if (s >= 6f)
            ArsenalFx.PixelRect(center, MathF.Max(2f, s - 4f), MathF.Max(2f, s - 4f), 0f, core * (alpha * (0.68f + 0.32f * BattleEffects.Flash)));
    }

    internal static void DrawPolygonSigil(Vector2 center, float radius, int sides, float rot, Color outer, Color inner, float thick = 2f, float alpha = 1f)
    {
        if (Main.dedServ || radius <= 2f || sides < 3 || alpha <= 0.02f) return;
        float step = MathHelper.TwoPi / sides;
        float flash = BattleEffects.Flash;
        for (int i = 0; i < sides; i++)
        {
            Vector2 p0 = center + (rot + i * step).ToRotationVector2() * radius;
            Vector2 p1 = center + (rot + (i + 1) * step).ToRotationVector2() * radius;
            ArsenalFx.PixelLine(p0, p1, Ink * (0.82f * alpha), thick + 4f);
            ArsenalFx.PixelLine(p0, p1, outer * (0.94f * alpha), thick + 2f);
            ArsenalFx.PixelLine(p0, p1, inner * (alpha * (0.68f + 0.32f * flash)), thick);
        }
    }

    internal static void DrawCardinalBrackets(Vector2 center, float radius, float rot, Color accent, Color core, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.02f) return;
        float flash = BattleEffects.Flash;
        for (int i = 0; i < 4; i++)
        {
            float a = rot + i * MathHelper.PiOver2;
            Vector2 dir = a.ToRotationVector2();
            Vector2 p = center + dir * radius;
            ArsenalFx.PixelRect(p, 8f, 8f, a, Ink * (0.85f * alpha));
            ArsenalFx.PixelRect(p, 4f, 4f, a, accent * alpha);
            ArsenalFx.PixelRect(p + dir * 1f, 2f, 2f, a, core * (alpha * flash));
        }
    }

    /// <summary>
    /// Draws a crisp 3-tier pixel energy beam (non-jagged) or jagged lightning arc with low-effect readability.
    /// </summary>
    internal static void DrawPsykerRay(Vector2 start, Vector2 end, int style, float fade, int seed)
    {
        if (Main.dedServ || fade <= 0.02f) return;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        // Style codes:
        // 0 = Omen Cross-Cut (Azure/Gold)
        // 1 = Fulmination Jagged Arc (Cobalt/White)
        // 2 = Fulmination Overcharge Rail (Copper/Cobalt/White)
        // 3 = Loom-Shear Silk Snap (Cyan/Rose)
        // 4 = Sanguine Guillotine Ray (Crimson/Gold)
        // 5 = Empyrean Radiance Lance (Gold/Violet/White)
        // 6 = Telepathic Knell Arc (Violet/Bronze)
        (Color outer, Color mid, Color core, float width, bool jagged) = style switch
        {
            0 => (OmenDark, OmenMid, OmenGold, 6f, false),
            1 => (StormDark, StormBlue, StormCore, 5f, true),
            2 => (StormCopper, StormBlue, StormCore, 8f, true),
            3 => (LoomDark, LoomRose, LoomCyan, 6f, false),
            4 => (SangDark, SangRed, SangGold, 8f, false),
            5 => (EmpViolet, EmpGold, EmpCore, 10f, false),
            _ => (BellDark, BellViolet, BellCore, 6f, true),
        };

        float w = MathF.Max(2f, width * (0.45f + 0.55f * fade));
        if (jagged)
        {
            int segs = Math.Clamp((int)(start.Distance(end) / 56f), 3, reduced ? 6 : 10);
            ArsenalFx.JaggedBolt(start, end, mid, reduced ? mid : core, w, style == 2 ? 12f : 9f, seed, segs, fade);
            DrawOutlinedDiamond(end, 8f * fade, mid, core, fade);
            return;
        }

        if (!reduced)
            ArsenalFx.PixelLine(start, end, new Color(mid.R, mid.G, mid.B, 0) * (0.24f * fade * flash), w + 8f);

        ArsenalFx.PixelLine(start, end, Ink * (0.85f * fade), w + 4f);
        ArsenalFx.PixelLine(start, end, outer * (0.94f * fade), w + 2f);
        ArsenalFx.PixelLine(start, end, mid * (0.96f * fade), w);
        ArsenalFx.PixelLine(start, end, (reduced ? mid : core) * (fade * (0.7f + 0.3f * flash)), MathF.Max(2f, w * 0.42f));

        // Rhythmic sigil diamonds along ray
        float len = start.Distance(end);
        int nodes = Math.Clamp((int)(len / 110f), 1, reduced ? 3 : 5);
        for (int i = 1; i <= nodes; i++)
        {
            Vector2 pt = Vector2.Lerp(start, end, i / (float)(nodes + 1));
            DrawOutlinedDiamond(pt, 6f * fade, mid, core, fade);
        }
    }

    /// <summary>
    /// Draws bespoke sigil burst detonations for all 12 weapons — crisp hollow center, dark ink framing,
    /// directional geometry, zero full-screen whiteout even at full effects.
    /// </summary>
    internal static void DrawSigilBurst(Vector2 center, float maxRadius, int style, float progress, float fade, int seed)
    {
        if (Main.dedServ || fade <= 0.02f) return;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float expand = 1f - MathF.Pow(1f - Math.Clamp(progress * 1.4f, 0f, 1f), 2.3f);
        float r = MathF.Max(10f, maxRadius * (0.28f + 0.72f * expand));

        (Color dark, Color mid, Color hot, int spokes, int polySides) = style switch
        {
            0 => (OmenDark, OmenMid, OmenGold, 4, 8),       // 58 Omen Star Cross-Cut
            1 => (IgnisDark, IgnisMid, IgnisCore, 8, 8),    // 59 Ignis Backdraft Pyre
            2 => (GravDark, GravCyan, GravCore, 6, 6),      // 60 Grav Kinetic Shatter
            3 => (BioDark, BioGreen, BioCore, 6, 6),        // 61 Bio-Rupture Shockwave
            4 => (BellDark, BellViolet, BellCore, 8, 10),   // 62 Cathedral Knell Ring
            5 => (HexDark, HexMagenta, HexCore, 6, 6),      // 63 Grimoire Hexagram Collapse
            6 => (ChronoDark, ChronoTeal, ChronoGold, 4, 8),// 64 Chrono Shatter
            7 => (NullDark, NullSilver, NullCore, 6, 6),    // 65 Abjuration Nova
            8 => (StormDark, StormBlue, StormCore, 8, 6),   // 66 Tempest Thunderclap
            9 => (LoomDark, LoomRose, LoomCyan, 6, 8),      // 67 Aether Loom-Shear
            10 => (SangDark, SangRed, SangGold, 8, 8),      // 68 Crimson Rose-Seal Rupture
            _ => (EmpViolet, EmpGold, EmpCore, 8, 8)        // 69 Empyrean Crescendo Judgement
        };

        // 1. Crisp geometric perimeter sigil polygon
        float rot = progress * 0.45f + (seed % 11) * 0.12f;
        DrawPolygonSigil(center, r, polySides, rot, dark, mid, 2f, fade);

        // 2. Hollow radial spoke blades (keeps center monster silhouette readable!)
        int actualSpokes = reduced ? Math.Max(4, spokes / 2) : spokes;
        float innerR = r * MathHelper.Lerp(0.18f, 0.72f, progress);
        for (int i = 0; i < actualSpokes; i++)
        {
            float ang = rot + i * (MathHelper.TwoPi / actualSpokes);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 p0 = center + dir * innerR;
            Vector2 p1 = center + dir * (r * (i % 2 == 0 ? 1.12f : 0.92f));
            float thick = MathF.Max(2f, 6f * fade);
            ArsenalFx.PixelLine(p0, p1, Ink * (0.85f * fade), thick + 4f);
            ArsenalFx.PixelLine(p0, p1, mid * (0.94f * fade), thick);
            ArsenalFx.PixelLine(p0, p1, (reduced ? mid : hot) * (fade * (0.7f + 0.3f * flash)), 2f);
        }

        // 3. Special vertical flame/judgement pillar accent for Ignis (1) and Empyrean (11)
        if (style == 1 || style == 11)
        {
            float pillarH = r * (style == 11 ? 1.85f : 1.35f) * (1f - progress * 0.35f);
            float pillarW = MathF.Max(4f, (style == 11 ? 16f : 12f) * fade);
            Vector2 top = center - Vector2.UnitY * pillarH;
            Vector2 bot = center + Vector2.UnitY * (r * 0.35f);
            ArsenalFx.PixelLine(bot, top, Ink * (0.8f * fade), pillarW + 4f);
            ArsenalFx.PixelLine(bot, top, dark * (0.9f * fade), pillarW + 2f);
            ArsenalFx.PixelLine(bot, top, mid * (0.95f * fade), pillarW * 0.75f);
            ArsenalFx.PixelLine(bot, top, (reduced ? mid : hot) * (fade * flash), MathF.Max(2f, pillarW * 0.35f));
        }

        // 4. Compact central ignition knot on first 4 ticks only
        if (progress < 0.35f)
        {
            float kFade = 1f - progress / 0.35f;
            DrawOutlinedDiamond(center, 14f * kFade, mid, reduced ? mid : hot, kFade);
        }
    }
}

/// <summary>
/// Renders bespoke held psyker silhouettes and compact tactical mode/charge/verse indicators above the player.
/// </summary>
public sealed class CanticlesDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.frozen || p.stoned) return false;
        return p.HeldItem?.ModItem is CanticlesWeapon;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not CanticlesWeapon weapon)
            return;

        var st = p.GetModPlayer<CanticlesPlayer>();
        int idx = weapon.WeaponIndex;

        // 1. Compact tactical mode / charge / stack indicator for local player
        if (p.whoAmI == Main.myPlayer)
            DrawStatusPips(ref drawInfo, p, st, idx);

        // 2. Orbiting Sanguine Verse mini-blades around player for SealWeapon68
        if (idx == 68 && st.SanguineVerses > 0)
            DrawSanguineVerses(ref drawInfo, p, st.SanguineVerses);

        // 3. Held/casting weapon focal aura & crisp pixel-art implement when actively casting or hovering
        bool casting = p.itemAnimation > 0;
        float aimAngle = casting
            ? p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f)
            : (p.direction >= 0 ? -0.35f : MathHelper.Pi + 0.35f);

        Vector2 dir = aimAngle.ToRotationVector2();
        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
        float castKick = st.CastFlashTicks > 0 ? st.CastFlashTicks / 8f : 0f;
        Vector2 holdPos = hand + dir * (casting ? (20f + castKick * 4f) : 14f);

        Color primary = weapon.AccentColor(st);
        Color lit = Lighting.GetColor((int)(holdPos.X / 16f), (int)(holdPos.Y / 16f));
        Color body = Color.Lerp(lit, primary, casting ? 0.55f : 0.30f);

        // Draw crisp weapon focal silhouette in hand via DrawDataCache (no SpriteBatch Begin/End)
        AddHeldImplement(drawInfo.DrawDataCache, idx, holdPos, dir, lit, primary, casting, castKick);
    }

    private static void DrawStatusPips(ref PlayerDrawSet drawInfo, Player p, CanticlesPlayer st, int idx)
    {
        Vector2 basePos = p.MountedCenter - Vector2.UnitY * (p.gravDir * 38f);
        switch (idx)
        {
            case 58: // Astrolabe: cyan=Narrow, gold=Tri-Arc + extra bright pip for Prescience
                AddPip(drawInfo.DrawDataCache, basePos, st.AstrolabeMode == 0 ? CanticlesArt.OmenMid : CanticlesArt.OmenGold, 6f);
                for (int i = 0; i < st.AstrolabePrescienceShots; i++)
                    AddPip(drawInfo.DrawDataCache, basePos + new Vector2((i - 1) * 8f, -10f), CanticlesArt.OmenCore, 4f);
                break;

            case 60: // Grav-Fork: Cyan=Repulse (<< >>), Amber=Vortex (>> <<)
                Color gCol = st.GravPolarity == 0 ? CanticlesArt.GravCyan : CanticlesArt.GravAmber;
                AddPip(drawInfo.DrawDataCache, basePos + new Vector2(-6f, 0f), gCol, 4f);
                AddPip(drawInfo.DrawDataCache, basePos + new Vector2(6f, 0f), gCol, 4f);
                break;

            case 61: // Vena-Chalice: 0..6 Bio-Charges
                if (st.BioCharges > 0)
                {
                    float w = (st.BioCharges - 1) * 8f;
                    for (int i = 0; i < st.BioCharges; i++)
                        AddPip(drawInfo.DrawDataCache, basePos + new Vector2(-w * 0.5f + i * 8f, 0f),
                            st.BioCharges >= 4 ? CanticlesArt.BioCore : CanticlesArt.BioGreen, 4f);
                }
                break;

            case 62: // Choir-Bell: Bronze=Dirge, Violet=Paean
                AddPip(drawInfo.DrawDataCache, basePos, st.BellHarmonic == 0 ? CanticlesArt.BellBronze : CanticlesArt.BellViolet, 6f);
                break;

            case 63: // Hex-Grimoire: 3 Rune pips (active one enlarged + gold rim if locked)
                for (int i = 0; i < 3; i++)
                {
                    Color rc = i == 0 ? CanticlesArt.HexMagenta : (i == 1 ? CanticlesArt.HexIndigo : CanticlesArt.OmenGold);
                    bool active = i == st.GrimoireRune;
                    AddPip(drawInfo.DrawDataCache, basePos + new Vector2((i - 1) * 10f, 0f),
                        active ? rc : rc * 0.45f, active ? (st.GrimoireLocked ? 8f : 6f) : 4f);
                }
                break;

            case 68: // Sanguine Athame: Frenzy (red) vs Reaper (gold)
                AddPip(drawInfo.DrawDataCache, basePos, st.SanguineStance == 0 ? CanticlesArt.SangRed : CanticlesArt.SangGold, 6f);
                break;

            case 69: // Empyrean Choir: 3 Movement pips (Gold / Cyan / Crimson)
                for (int i = 0; i < 3; i++)
                {
                    Color mc = i == 0 ? CanticlesArt.EmpGold : (i == 1 ? CanticlesArt.EmpCyan : CanticlesArt.EmpCrimson);
                    bool active = i == st.EmpyreanMovement;
                    AddPip(drawInfo.DrawDataCache, basePos + new Vector2((i - 1) * 10f, 0f),
                        active ? mc : mc * 0.4f, active ? 6f : 4f);
                }
                break;
        }
    }

    private static void DrawSanguineVerses(ref PlayerDrawSet drawInfo, Player p, int count)
    {
        float spin = Main.GameUpdateCount * 0.06f;
        for (int i = 0; i < count; i++)
        {
            float a = spin + i * (MathHelper.TwoPi / Math.Max(1, count));
            Vector2 pos = p.MountedCenter + new Vector2(MathF.Cos(a) * 34f, MathF.Sin(a) * 20f);
            AddBox(drawInfo.DrawDataCache, pos, 8f, 8f, a, CanticlesArt.Ink);
            AddBox(drawInfo.DrawDataCache, pos, 4f, 4f, a, count >= 4 ? CanticlesArt.SangGold : CanticlesArt.SangRed);
            AddBox(drawInfo.DrawDataCache, pos, 2f, 2f, a, CanticlesArt.SangCore);
        }
    }

    private static void AddHeldImplement(
        List<DrawData> cache, int idx, Vector2 pos, Vector2 dir, Color body, Color accent, bool casting, float castKick)
    {
        float rot = dir.ToRotation();
        Vector2 perp = new(-dir.Y, dir.X);
        float flash = BattleEffects.Flash;

        bool staff = idx is 60 or 65 or 66 or 67 or 68;
        bool left = dir.X < 0f;
        ArmorySprites.AtCenter(cache, idx, pos, staff ? rot : 0f, staff && left,
            Color.Lerp(body, Color.White, .10f + .18f * castKick * flash), staff ? .73f : .62f);

        // Crisp cast flash focus cross on muzzle
        if (casting && castKick > 0.15f)
        {
            Vector2 tip = pos + dir * 16f;
            Color glint = body * (0.85f * flash);
            AddBox(cache, tip, 10f, 2f, rot, glint);
            AddBox(cache, tip, 2f, 10f, rot, glint);
        }
    }

    private static void AddPip(List<DrawData> cache, Vector2 worldPos, Color col, float size)
    {
        AddBox(cache, worldPos, size + 4f, size + 4f, 0f, CanticlesArt.Ink * 0.9f);
        AddBox(cache, worldPos, size, size, 0f, col);
    }

    private static void AddBox(List<DrawData> cache, Vector2 worldCenter, float w, float h, float rot, Color color)
    {
        if (color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, MathF.Round(w * 0.5f) * 2f), MathF.Max(2f, MathF.Round(h * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }

    private static void AddSeg(List<DrawData> cache, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0f || color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(from) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }
}
