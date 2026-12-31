using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Localization helper for the War-Table UI. Resolves merged Words keys first
/// and falls back cleanly to bilingual literals before localization merge.
/// </summary>
internal static class AtlasText
{
    internal static bool IsChinese =>
        Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;

    internal static string Get(string subKey, string zh, string en, params object[] args)
    {
        string key = "Ascension.Atlas." + subKey;
        if (Language.Exists(Words.Root + key))
            return Words.Text(key, args);

        string template = IsChinese ? zh : en;
        if (args is { Length: > 0 })
        {
            try { return string.Format(template, args); }
            catch (FormatException) { return template; }
        }
        return template;
    }
}

/// <summary>
/// 2px-grid muted dark navy and engraved gothic gold rendering primitives for WarAtlas.
/// Never opens or closes SpriteBatch; draws strictly on Terraria's active UI batch using MagicPixel.
/// </summary>
internal static class AtlasChrome
{
    // Core obsidian & muted dark navy 3-value slate cluster
    internal static readonly Color Ink = new(8, 10, 16);
    internal static readonly Color NavyVoid = new(12, 16, 28);
    internal static readonly Color NavyDeep = new(16, 22, 38);
    internal static readonly Color NavyPlate = new(22, 30, 50);
    internal static readonly Color NavyLift = new(34, 46, 72);
    internal static readonly Color NavyHover = new(44, 58, 90);

    // Engraved gothic gold 3-value metallic cluster
    internal static readonly Color GoldShadow = new(86, 62, 24);
    internal static readonly Color GoldMid = new(166, 126, 48);
    internal static readonly Color GoldBright = new(236, 198, 104);
    internal static readonly Color GoldText = new(248, 224, 152);

    // Crisp typography inks
    internal static readonly Color Ivory = new(236, 232, 220);
    internal static readonly Color Steel = new(176, 194, 218);
    internal static readonly Color Muted = new(118, 130, 152);

    // Semantic accents
    internal static readonly Color Emerald = new(132, 238, 166);
    internal static readonly Color EmeraldDeep = new(18, 46, 42);
    internal static readonly Color EmeraldMid = new(48, 126, 98);
    internal static readonly Color Crimson = new(176, 44, 54);
    internal static readonly Color CrimsonDeep = new(74, 24, 32);
    internal static readonly Color Amber = new(244, 178, 86);
    internal static readonly Color DisabledFace = new(20, 24, 34);
    internal static readonly Color DisabledRim = new(56, 64, 82);

    internal static void Fill(SpriteBatch sb, Rectangle r, Color c)
    {
        if (r.Width > 0 && r.Height > 0)
            sb.Draw(TextureAssets.MagicPixel.Value, r, c);
    }

    internal static void Fill(SpriteBatch sb, int x, int y, int w, int h, Color c)
    {
        if (w > 0 && h > 0)
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), c);
    }

    /// <summary>
    /// Guarantees card accents remain legible against dark navy plates while preserving hue.
    /// </summary>
    internal static Color ReadableAccent(Color c)
    {
        if (c.A == 0 || (c.R == 0 && c.G == 0 && c.B == 0))
            return GoldBright;

        float lum = (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;
        if (lum >= 0.42f)
            return c;

        float boost = MathHelper.Clamp((0.52f - lum) * 1.45f, 0.22f, 0.68f);
        Color lifted = Color.Lerp(c, GoldText, boost * 0.45f);
        return Color.Lerp(lifted, Color.White, boost * 0.55f);
    }

    internal static Color RarityColor(int rare) => rare switch
    {
        ItemRarityID.Gray => new Color(150, 150, 150),
        ItemRarityID.Blue => new Color(150, 170, 255),
        ItemRarityID.Green => new Color(150, 255, 150),
        ItemRarityID.Orange => new Color(255, 200, 140),
        ItemRarityID.LightRed => new Color(255, 150, 150),
        ItemRarityID.Pink => new Color(255, 150, 255),
        ItemRarityID.LightPurple => new Color(210, 160, 255),
        ItemRarityID.Lime => new Color(165, 255, 95),
        ItemRarityID.Yellow => new Color(255, 245, 120),
        ItemRarityID.Cyan => new Color(100, 230, 255),
        ItemRarityID.Red => new Color(255, 110, 120),
        ItemRarityID.Purple => new Color(205, 120, 255),
        ItemRarityID.Expert => new Color(255, 195, 110),
        ItemRarityID.Master => new Color(255, 130, 90),
        ItemRarityID.Quest => new Color(255, 210, 100),
        _ => Ivory
    };

    /// <summary>
    /// Draws the outer Imperial Strategium War-Table frame with 2px obsidian contour,
    /// 3-tier engraved gothic gold trim, stepped corner buttresses, and top pointed-arch crown.
    /// </summary>
    internal static void DrawWarTableFrame(SpriteBatch sb, Rectangle r, Color accent, float pulse)
    {
        if (r.Width < 32 || r.Height < 32) return;

        // Grounded drop shadow
        Fill(sb, r.X + 6, r.Y + 6, r.Width, r.Height, new Color(3, 4, 10, 156));
        Fill(sb, r.X + 2, r.Y + 2, r.Width + 2, r.Height + 2, new Color(4, 6, 12, 92));

        // 2px solid dark ink silhouette
        Fill(sb, r, Ink);

        // Outer 2px engraved metallic gold rim
        Rectangle rim = new(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        Fill(sb, rim, GoldShadow);
        Fill(sb, rim.X, rim.Y, rim.Width, 2, GoldMid);
        Fill(sb, rim.X, rim.Y, 2, rim.Height, GoldMid);
        if (rim.Width > 48)
            Fill(sb, rim.X + 16, rim.Y, rim.Width - 32, 2, Color.Lerp(GoldMid, GoldBright, 0.72f + pulse * 0.14f));

        // Recessed 2px ink channel
        Rectangle groove = new(rim.X + 2, rim.Y + 2, rim.Width - 4, rim.Height - 4);
        Fill(sb, groove, Ink);

        // Main muted dark navy plate body
        Rectangle plate = new(groove.X + 2, groove.Y + 2, groove.Width - 4, groove.Height - 4);
        Fill(sb, plate, NavyDeep);

        // Subtle inner slate bevel + architectural hairline framing
        Fill(sb, plate.X, plate.Y, plate.Width, 2, NavyLift * 0.65f);
        Fill(sb, plate.X, plate.Y, 2, plate.Height, NavyLift * 0.45f);
        Fill(sb, plate.X, plate.Bottom - 2, plate.Width, 2, Ink * 0.8f);
        Fill(sb, plate.Right - 2, plate.Y, 2, plate.Height, Ink * 0.6f);

        // Subtle engraved vertical blueprint grid seams in background (pure atmospheric depth, low contrast)
        int step = 48;
        for (int gx = plate.X + step; gx < plate.Right - 12; gx += step)
            Fill(sb, gx, plate.Y + 4, 2, plate.Height - 8, new Color(28, 38, 60, 42));

        // Stepped gothic corner buttresses
        DrawCornerButtress(sb, r.X, r.Y, 1, 1);
        DrawCornerButtress(sb, r.Right - 2, r.Y, -1, 1);
        DrawCornerButtress(sb, r.X, r.Bottom - 2, 1, -1);
        DrawCornerButtress(sb, r.Right - 2, r.Bottom - 2, -1, -1);

        // Top centered gothic pointed keystone & twin filigree wings
        int cx = (r.X + r.Width / 2) & ~1;
        Fill(sb, cx - 28, r.Y - 2, 56, 6, Ink);
        Fill(sb, cx - 24, r.Y, 48, 2, GoldShadow);
        Fill(sb, cx - 18, r.Y, 36, 4, GoldMid);
        Fill(sb, cx - 10, r.Y - 2, 20, 6, GoldMid);
        Fill(sb, cx - 6, r.Y, 12, 4, GoldBright);
        Fill(sb, cx - 2, r.Y, 4, 2, Color.Lerp(GoldBright, accent, 0.45f));

        // Bottom centered plinth clasp
        Fill(sb, cx - 18, r.Bottom - 4, 36, 4, Ink);
        Fill(sb, cx - 14, r.Bottom - 4, 28, 2, GoldMid);
        Fill(sb, cx - 6, r.Bottom - 4, 12, 4, GoldBright * 0.85f);
    }

    private static void DrawCornerButtress(SpriteBatch sb, int x, int y, int dx, int dy)
    {
        void Px(int ox, int oy, Color c) =>
            Fill(sb, x + ox * dx * 2, y + oy * dy * 2, 2, 2, c);

        Px(0, 0, Ink);
        Px(1, 0, GoldBright); Px(2, 0, GoldBright); Px(3, 0, GoldMid); Px(4, 0, GoldMid); Px(5, 0, GoldShadow);
        Px(0, 1, GoldBright); Px(0, 2, GoldBright); Px(0, 3, GoldMid); Px(0, 4, GoldMid); Px(0, 5, GoldShadow);
        Px(1, 1, GoldMid); Px(2, 1, GoldShadow); Px(1, 2, GoldShadow);
        Px(2, 2, Ink);
        Px(3, 3, GoldMid);
        Px(4, 4, GoldShadow);
    }

    /// <summary>
    /// Draws a horizontal engraved gothic brass rule with diamond end-studs.
    /// </summary>
    internal static void DrawEngravedRule(SpriteBatch sb, int x, int y, int width, Color? centerTint = null)
    {
        if (width < 12) return;
        Fill(sb, x, y, width, 2, Ink);
        Fill(sb, x + 2, y + 2, width - 4, 2, GoldShadow * 0.92f);
        if (width > 40)
        {
            Color mid = centerTint ?? GoldMid;
            Fill(sb, x + width / 5, y + 2, width - (width / 5) * 2, 2, mid * 0.88f);
        }
        Fill(sb, x + 2, y + 1, 4, 4, GoldMid);
        Fill(sb, x + width - 6, y + 1, 4, 4, GoldMid);
    }

    /// <summary>
    /// Draws a vertical fluted Gothic pilaster column (used to flank and divide the Index Rail from the Dossier).
    /// </summary>
    internal static void DrawGothicColumn(SpriteBatch sb, int x, int y, int height, int width = 10)
    {
        if (height < 24 || width < 6) return;
        int w = width & ~1;
        // Capital (top)
        Fill(sb, x - 2, y, w + 4, 4, Ink);
        Fill(sb, x, y, w, 2, GoldBright);
        Fill(sb, x - 2, y + 2, w + 4, 2, GoldMid);
        Fill(sb, x, y + 4, w, 2, GoldShadow);

        // Shaft with fluted navy-and-brass grooves
        int shaftTop = y + 6;
        int shaftH = Math.Max(4, height - 12);
        Fill(sb, x, shaftTop, w, shaftH, Ink);
        Fill(sb, x + 2, shaftTop, Math.Max(2, w - 4), shaftH, NavyPlate);
        if (w >= 8)
        {
            Fill(sb, x + 2, shaftTop, 2, shaftH, GoldShadow * 0.85f);
            Fill(sb, x + w - 4, shaftTop, 2, shaftH, Ink * 0.85f);
            int mid = x + (w / 2) - 1;
            Fill(sb, mid, shaftTop, 2, shaftH, NavyLift * 0.8f);
        }

        // Mid-column engraved brass collar ring
        if (shaftH > 80)
        {
            int cy = shaftTop + shaftH / 2 - 3;
            Fill(sb, x - 2, cy, w + 4, 6, Ink);
            Fill(sb, x, cy + 2, w, 2, GoldMid);
            Fill(sb, x + 2, cy + 2, Math.Max(2, w - 4), 2, GoldBright);
        }

        // Plinth (bottom)
        int bot = y + height - 6;
        Fill(sb, x, bot, w, 2, GoldShadow);
        Fill(sb, x - 2, bot + 2, w + 4, 2, GoldMid);
        Fill(sb, x - 2, bot + 4, w + 4, 2, Ink);
    }

    /// <summary>
    /// Draws a Gothic Pointed-Arch Tab plate. Active tabs rise with a stepped gold arch crown
    /// and seamless bridge into the war-table surface below.
    /// </summary>
    internal static void DrawArchTab(
        SpriteBatch sb, Rectangle r, string label, bool active, bool hovered, bool focused, Color accent, float fontScale)
    {
        if (r.Width < 16 || r.Height < 16) return;

        int insetTop = active ? 0 : 4;
        Rectangle body = new(r.X, r.Y + insetTop, r.Width, r.Height - insetTop);

        // Outer silhouette with stepped gothic shoulders (2px clipped top corners)
        Fill(sb, body.X + 4, body.Y, body.Width - 8, 2, Ink);
        Fill(sb, body.X + 2, body.Y + 2, body.Width - 4, 2, Ink);
        Fill(sb, body.X, body.Y + 4, body.Width, body.Height - 4, Ink);

        Color rimTop = active ? GoldBright : hovered || focused ? GoldMid : GoldShadow;
        Color rimSide = active ? GoldMid : hovered || focused ? GoldShadow : NavyLift;
        Color face = active ? NavyPlate : hovered ? NavyLift : NavyDeep;

        // Stepped inner gothic arch rim
        Fill(sb, body.X + 4, body.Y + 2, body.Width - 8, 2, rimTop);
        Fill(sb, body.X + 2, body.Y + 4, body.Width - 4, Math.Max(2, body.Height - 4), rimSide);

        Rectangle inner = new(body.X + 4, body.Y + 4, body.Width - 8, Math.Max(2, body.Height - (active ? 4 : 6)));
        Fill(sb, inner, face);

        if (active)
        {
            // Pointed arch apex highlight + illuminated accent line + seamless bottom bridge
            int cx = (body.X + body.Width / 2) & ~1;
            Fill(sb, cx - 6, body.Y, 12, 2, GoldBright);
            Fill(sb, cx - 2, body.Y - 2, 4, 2, GoldBright);
            Fill(sb, inner.X + 2, inner.Y, Math.Max(2, inner.Width - 4), 2, Color.Lerp(GoldBright, accent, 0.35f));
            Fill(sb, inner.X, body.Bottom - 2, inner.Width, 4, NavyPlate);
        }
        else
        {
            // Subtle bottom seam separating inactive tab from war-table body
            Fill(sb, body.X + 2, body.Bottom - 2, body.Width - 4, 2, GoldShadow * 0.85f);
            if (hovered || focused)
                Fill(sb, inner.X + 2, inner.Y, Math.Max(2, inner.Width - 4), 2, GoldBright * 0.72f);
        }

        Color ink = active ? GoldText : hovered || focused ? Ivory : Steel;
        Rectangle textRect = new(inner.X + 2, inner.Y + 2, Math.Max(8, inner.Width - 4), Math.Max(8, inner.Height - 4));
        DrawCenteredFitted(sb, label, textRect, ink, fontScale, 0.50f);
    }

    /// <summary>
    /// Draws a recessed navy slate chamber with engraved gold top-arch highlight and corner ticks.
    /// </summary>
    internal static void DrawRecessedWell(SpriteBatch sb, Rectangle r, Color? accentTrim = null, bool archCrown = false)
    {
        if (r.Width < 10 || r.Height < 10) return;

        Fill(sb, r, Ink);
        Rectangle inner = new(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        Fill(sb, inner, NavyVoid);

        // Recessed top/left shadow and faint bottom catchlight
        Fill(sb, inner.X, inner.Y, inner.Width, 2, Ink * 0.85f);
        Fill(sb, inner.X, inner.Y, 2, inner.Height, Ink * 0.55f);
        Fill(sb, inner.X, inner.Bottom - 2, inner.Width, 2, GoldShadow * 0.52f);

        if (accentTrim.HasValue)
        {
            Color trim = accentTrim.Value;
            Fill(sb, inner.X, inner.Y, inner.Width, 2, trim * 0.55f);
            Fill(sb, inner.X, inner.Y, 4, 4, trim * 0.85f);
            Fill(sb, inner.Right - 4, inner.Y, 4, 4, trim * 0.85f);
        }

        if (archCrown && r.Width >= 60)
        {
            int cx = (r.X + r.Width / 2) & ~1;
            Fill(sb, cx - 22, r.Y, 44, 2, GoldShadow);
            Fill(sb, cx - 12, r.Y, 24, 2, GoldMid);
            Fill(sb, cx - 4, r.Y, 8, 2, GoldBright);
        }
    }

    /// <summary>
    /// Draws a 3-tier metallic Gothic action plate with hover, focus, primary-gilded, and disabled states.
    /// </summary>
    internal static void DrawActionPlate(
        SpriteBatch sb,
        Rectangle r,
        string label,
        bool enabled,
        bool hovered,
        bool focused,
        bool primary,
        Color accent,
        float fontScale)
    {
        if (r.Width < 12 || r.Height < 12) return;

        Fill(sb, r, Ink);
        Rectangle inner = new(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);

        if (!enabled)
        {
            Color face = hovered ? Color.Lerp(DisabledFace, NavyPlate, 0.35f) : DisabledFace;
            Fill(sb, inner, face);
            Fill(sb, inner.X, inner.Y, inner.Width, 2, DisabledRim * 0.55f);
            Fill(sb, inner.X, inner.Bottom - 2, inner.Width, 2, Ink * 0.85f);

            // Small locked iron pip on left
            int pipY = r.Y + (r.Height - 6) / 2;
            Fill(sb, inner.X + 6, pipY, 6, 6, Ink);
            Fill(sb, inner.X + 8, pipY + 2, 2, 2, Muted * 0.85f);

            Rectangle lockedText = new(inner.X + 14, inner.Y + 2, Math.Max(8, inner.Width - 18), Math.Max(8, inner.Height - 4));
            DrawCenteredFitted(sb, label, lockedText, Muted, fontScale, 0.50f);
            return;
        }

        bool lit = hovered || focused;
        Color baseFace = primary
            ? Color.Lerp(new Color(74, 52, 22), GoldMid, lit ? 0.36f : 0.14f)
            : Color.Lerp(NavyPlate, NavyHover, lit ? 0.85f : 0.15f);

        Color rimTop = primary
            ? (lit ? Color.White : GoldBright)
            : (lit ? GoldBright : Color.Lerp(GoldMid, accent, 0.35f));
        Color rimSide = primary ? GoldMid : (lit ? GoldMid : GoldShadow);
        Color rimBot = primary ? GoldShadow : Ink;

        // 2px metallic trim around core
        Fill(sb, inner, rimBot);
        Fill(sb, inner.X, inner.Y, inner.Width, 2, rimTop);
        Fill(sb, inner.X, inner.Y, 2, inner.Height, rimSide);
        Fill(sb, inner.Right - 2, inner.Y, 2, inner.Height, rimSide * 0.7f);

        Rectangle core = new(inner.X + 2, inner.Y + 2, Math.Max(2, inner.Width - 4), Math.Max(2, inner.Height - 4));
        Fill(sb, core, baseFace);
        Fill(sb, core.X, core.Y, core.Width, 2, Color.Lerp(baseFace, rimTop, 0.32f));
        Fill(sb, core.X, core.Bottom - 2, core.Width, 2, Color.Lerp(baseFace, Ink, 0.55f));

        // Gothic brass rivets on corners for primary / lit plates
        if ((primary || lit) && core.Width >= 48 && core.Height >= 18)
        {
            Color rivet = lit ? GoldBright : GoldMid;
            Fill(sb, core.X + 3, core.Y + 3, 2, 2, rivet);
            Fill(sb, core.Right - 5, core.Y + 3, 2, 2, rivet);
            Fill(sb, core.X + 3, core.Bottom - 5, 2, 2, GoldShadow);
            Fill(sb, core.Right - 5, core.Bottom - 5, 2, 2, GoldShadow);
        }

        // Focused keyboard/controller gold corner indicator
        if (focused)
        {
            Fill(sb, r.X, r.Y, 6, 2, GoldBright);
            Fill(sb, r.X, r.Y, 2, 6, GoldBright);
            Fill(sb, r.Right - 6, r.Bottom - 2, 6, 2, GoldBright);
            Fill(sb, r.Right - 2, r.Bottom - 6, 2, 6, GoldBright);
        }

        Color ink = primary ? (lit ? Color.White : GoldText) : (lit ? GoldText : Ivory);
        Rectangle textBox = new(core.X + 6, core.Y + 1, Math.Max(8, core.Width - 12), Math.Max(8, core.Height - 2));
        DrawCenteredFitted(sb, label, textBox, ink, fontScale, 0.50f);
    }

    /// <summary>
    /// Draws a small utility button (Close, Page Prev/Next, Rail Filter pills).
    /// </summary>
    internal static void DrawUtilityButton(
        SpriteBatch sb, Rectangle r, string label, Color baseFill, Color textColor, bool hovered, bool active, bool disabled, float fontScale)
    {
        if (r.Width < 8 || r.Height < 8) return;

        Fill(sb, r, Ink);
        Rectangle inner = new(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        Color face = disabled ? DisabledFace
            : active ? Color.Lerp(baseFill, GoldMid, 0.28f)
            : hovered ? Color.Lerp(baseFill, GoldBright, 0.18f)
            : baseFill;
        Color topRim = disabled ? DisabledRim * 0.5f
            : active ? GoldBright
            : hovered ? GoldMid
            : Color.Lerp(baseFill, Color.White, 0.22f);

        Fill(sb, inner, face);
        Fill(sb, inner.X, inner.Y, inner.Width, 2, topRim);
        Fill(sb, inner.X, inner.Bottom - 2, inner.Width, 2, Ink * 0.72f);

        Color ink = disabled ? Muted : (active ? GoldText : hovered ? Color.White : textColor);
        DrawCenteredFitted(sb, label, inner, ink, fontScale, 0.46f);
    }

    /// <summary>
    /// Draws a consecrated completion wax/brass status stamp.
    /// </summary>
    internal static void DrawStatusStamp(SpriteBatch sb, Rectangle r, bool completed, string label, Color accent, float fontScale)
    {
        if (r.Width < 16 || r.Height < 14) return;

        Color border = completed ? Emerald : Color.Lerp(GoldMid, accent, 0.35f);
        Color fill = completed ? EmeraldDeep : new Color(26, 32, 48, 245);
        Color ink = completed ? Emerald : GoldText;

        Fill(sb, r, Ink);
        Rectangle inner = new(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        Fill(sb, inner, fill);
        Fill(sb, inner.X, inner.Y, inner.Width, 2, border * 0.9f);
        Fill(sb, inner.X, inner.Bottom - 2, inner.Width, 2, border * 0.45f);

        // 6x6 pixel status diamond/seal on left
        int pipX = inner.X + 5;
        int pipY = inner.Y + (inner.Height - 6) / 2;
        Fill(sb, pipX, pipY, 6, 6, Ink);
        Fill(sb, pipX + 1, pipY + 1, 4, 4, border);
        if (completed)
            Fill(sb, pipX + 2, pipY + 2, 2, 2, Color.White);

        Rectangle textBox = new(pipX + 8, inner.Y + 1, Math.Max(8, inner.Right - (pipX + 10)), Math.Max(8, inner.Height - 2));
        DrawCenteredFitted(sb, label, textBox, ink, fontScale, 0.48f);
    }

    /// <summary>
    /// Draws a recessed beveled Gothic progress bar.
    /// </summary>
    internal static void DrawProgressBar(SpriteBatch sb, Rectangle r, float ratio, Color fill)
    {
        if (r.Width < 8 || r.Height < 4) return;

        Fill(sb, r, Ink);
        Rectangle inner = new(r.X + 2, r.Y + 2, Math.Max(0, r.Width - 4), Math.Max(0, r.Height - 4));
        Fill(sb, inner, NavyVoid);

        int filledW = (int)MathF.Round(inner.Width * Math.Clamp(ratio, 0f, 1f));
        if (filledW > 0)
        {
            Fill(sb, inner.X, inner.Y, filledW, inner.Height, fill);
            if (inner.Height >= 4)
                Fill(sb, inner.X, inner.Y, filledW, 2, Color.Lerp(fill, Color.White, 0.36f));
        }
    }

    /// <summary>
    /// Draws a floating Gothic parchment-navy tooltip clamped safely within the UI viewport.
    /// </summary>
    internal static void DrawTooltip(
        SpriteBatch sb,
        Vector2 anchor,
        float viewW,
        float viewH,
        string header,
        Color headerColor,
        string subheader,
        Color subheaderColor,
        IReadOnlyList<string> lines,
        Color bodyColor,
        float scale)
    {
        if (string.IsNullOrWhiteSpace(header) && (lines == null || lines.Count == 0))
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float hScale = 0.78f * scale;
        float sScale = 0.66f * scale;
        float bScale = 0.68f * scale;

        float maxBoxW = Math.Clamp(viewW * 0.42f, 220f, 360f);
        float padX = 12f;
        float padY = 9f;
        float contentMaxW = maxBoxW - padX * 2f;

        var wrappedLines = new List<(string Text, Color Color, float Scale, float Height)>(12);
        float maxUsedW = 0f;

        void AddWrapped(string raw, Color col, float textScale, float lineH, int maxLineCount)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            List<string> split = WrapText(font, raw, contentMaxW / Math.Max(0.1f, textScale), maxLineCount, out _);
            for (int i = 0; i < split.Count; i++)
            {
                float w = font.MeasureString(split[i]).X * textScale;
                if (w > maxUsedW) maxUsedW = w;
                wrappedLines.Add((split[i], col, textScale, lineH));
            }
        }

        AddWrapped(header, headerColor, hScale, MathF.Round(20f * scale), 2);
        if (!string.IsNullOrWhiteSpace(subheader))
            AddWrapped(subheader, subheaderColor, sScale, MathF.Round(17f * scale), 2);

        bool hasDivider = wrappedLines.Count > 0 && lines != null && lines.Count > 0;
        int dividerAfter = wrappedLines.Count;

        if (lines != null)
        {
            for (int i = 0; i < lines.Count && wrappedLines.Count < 14; i++)
                AddWrapped(lines[i], bodyColor, bScale, MathF.Round(17f * scale), 4);
        }

        if (wrappedLines.Count == 0) return;

        int boxW = (int)MathF.Ceiling(Math.Clamp(maxUsedW + padX * 2f + 4f, 140f, maxBoxW));
        float totalTextH = 0f;
        for (int i = 0; i < wrappedLines.Count; i++)
            totalTextH += wrappedLines[i].Height;
        if (hasDivider) totalTextH += 7f;
        int boxH = (int)MathF.Ceiling(totalTextH + padY * 2f);

        int bx = (int)MathF.Round(anchor.X + 16f);
        int by = (int)MathF.Round(anchor.Y + 18f);
        if (bx + boxW > viewW - 8f)
            bx = (int)MathF.Round(anchor.X - boxW - 12f);
        if (by + boxH > viewH - 8f)
            by = (int)MathF.Round(viewH - boxH - 8f);
        bx = Math.Clamp(bx, 8, Math.Max(8, (int)viewW - boxW - 8));
        by = Math.Clamp(by, 8, Math.Max(8, (int)viewH - boxH - 8));

        Rectangle box = new(bx, by, boxW, boxH);
        Fill(sb, box.X + 4, box.Y + 4, box.Width, box.Height, new Color(3, 4, 10, 165));
        Fill(sb, box, Ink);
        Rectangle inner = new(box.X + 2, box.Y + 2, box.Width - 4, box.Height - 4);
        Fill(sb, inner, new Color(14, 19, 32, 250));
        Fill(sb, inner.X, inner.Y, inner.Width, 2, GoldBright * 0.9f);
        Fill(sb, inner.X, inner.Bottom - 2, inner.Width, 2, GoldShadow * 0.85f);
        Fill(sb, inner.X, inner.Y, 2, inner.Height, GoldMid * 0.7f);
        Fill(sb, inner.Right - 2, inner.Y, 2, inner.Height, GoldMid * 0.7f);

        float cy = box.Y + padY;
        for (int i = 0; i < wrappedLines.Count; i++)
        {
            if (hasDivider && i == dividerAfter)
            {
                Fill(sb, box.X + 10, (int)MathF.Round(cy + 1f), box.Width - 20, 2, GoldShadow * 0.75f);
                cy += 7f;
            }
            var entry = wrappedLines[i];
            Utils.DrawBorderString(sb, entry.Text, new Vector2(box.X + padX, cy), entry.Color, entry.Scale, 0f, 0f);
            cy += entry.Height;
        }
    }

    internal static void DrawCenteredFitted(
        SpriteBatch sb, string text, Rectangle bounds, Color color, float maxScale, float minScale)
    {
        if (string.IsNullOrEmpty(text) || bounds.Width <= 6 || bounds.Height <= 6)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 size = font.MeasureString(text);
        float availW = Math.Max(8f, bounds.Width - 4f);
        float availH = Math.Max(8f, bounds.Height - 2f);

        float scale = Math.Min(maxScale, availH / Math.Max(1f, size.Y));
        if (size.X * scale > availW)
        {
            float needed = availW / Math.Max(1f, size.X);
            if (needed >= minScale)
            {
                scale = needed;
            }
            else
            {
                scale = Math.Min(scale, minScale);
                text = Truncate(font, text, availW / Math.Max(0.1f, scale));
            }
        }

        float cx = MathF.Round(bounds.X + bounds.Width * 0.5f);
        float cy = MathF.Round(bounds.Y + bounds.Height * 0.5f + Words.CenterOffset(text) * scale);
        Utils.DrawBorderString(sb, text, new Vector2(cx, cy), color, scale, 0.5f, 0.5f);
    }

    internal static void DrawSingleLine(
        SpriteBatch sb,
        string text,
        Vector2 anchor,
        Color color,
        float maxWidth,
        float maxScale,
        float minScale,
        float originX = 0f,
        float originY = 0.5f)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8f)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float width = font.MeasureString(text).X;
        float scale = maxScale;

        if (width * scale > maxWidth)
        {
            float needed = maxWidth / Math.Max(1f, width);
            if (needed >= minScale)
            {
                scale = needed;
            }
            else
            {
                scale = minScale;
                text = Truncate(font, text, maxWidth / Math.Max(0.1f, scale));
            }
        }

        Vector2 pos = new(MathF.Round(anchor.X), MathF.Round(anchor.Y + (originY == 0.5f ? Words.CenterOffset(text) : 4f) * scale));
        Utils.DrawBorderString(sb, text, pos, color, scale, originX, originY);
    }

    internal static int DrawWrappedBlock(
        SpriteBatch sb,
        string text,
        Vector2 topLeft,
        Color color,
        float maxWidth,
        int maxLines,
        float lineHeight,
        float scale,
        out bool wasTruncated)
    {
        wasTruncated = false;
        if (string.IsNullOrEmpty(text) || maxLines <= 0 || maxWidth <= 16f)
            return 0;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        List<string> lines = WrapText(font, text, maxWidth / Math.Max(0.1f, scale), maxLines, out wasTruncated);
        for (int i = 0; i < lines.Count; i++)
        {
            Vector2 pos = new(MathF.Round(topLeft.X), MathF.Round(topLeft.Y + i * lineHeight));
            Utils.DrawBorderString(sb, lines[i], pos, color, scale, 0f, 0f);
        }
        return lines.Count;
    }

    internal static string Truncate(DynamicSpriteFont font, string text, float maxUnscaledWidth)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;
        if (font.MeasureString(text).X <= maxUnscaledWidth)
            return text;

        const string ellipsis = "…";
        float ellW = font.MeasureString(ellipsis).X;
        float limit = Math.Max(4f, maxUnscaledWidth - ellW);

        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (font.MeasureString(text[..mid]).X <= limit)
                lo = mid;
            else
                hi = mid - 1;
        }
        return lo <= 0 ? ellipsis : text[..lo].TrimEnd() + ellipsis;
    }

    internal static List<string> WrapText(
        DynamicSpriteFont font, string text, float maxUnscaledWidth, int maxLines, out bool truncated)
    {
        truncated = false;
        var result = new List<string>(maxLines);
        if (string.IsNullOrEmpty(text) || maxLines <= 0)
            return result;

        string[] paragraphs = text.Replace("\r", "").Split('\n');
        for (int p = 0; p < paragraphs.Length; p++)
        {
            string para = paragraphs[p];
            if (result.Count >= maxLines)
            {
                truncated = true;
                break;
            }
            if (string.IsNullOrEmpty(para))
            {
                result.Add(string.Empty);
                continue;
            }

            int idx = 0;
            while (idx < para.Length && result.Count < maxLines)
            {
                bool lastLine = result.Count == maxLines - 1;
                string remainder = para[idx..].TrimStart();
                if (remainder.Length == 0) break;

                if (font.MeasureString(remainder).X <= maxUnscaledWidth)
                {
                    result.Add(remainder);
                    idx = para.Length;
                    break;
                }

                if (lastLine)
                {
                    result.Add(Truncate(font, remainder, maxUnscaledWidth));
                    truncated = true;
                    idx = para.Length;
                    break;
                }

                int lo = 1;
                int hi = remainder.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (font.MeasureString(remainder[..mid]).X <= maxUnscaledWidth)
                        lo = mid;
                    else
                        hi = mid - 1;
                }

                int split = lo;
                if (split < remainder.Length && IsAsciiWord(remainder[split - 1]) && IsAsciiWord(remainder[split]))
                {
                    int space = remainder.LastIndexOf(' ', split - 1);
                    if (space > 0 && space >= split / 2)
                        split = space;
                }

                while (split > 1 && split < remainder.Length &&
                       ("，。、：！？；）》】…".Contains(remainder[split]) ||
                        "（《【".Contains(remainder[split - 1]) ||
                        char.IsLowSurrogate(remainder[split])))
                {
                    split--;
                }

                result.Add(remainder[..split].TrimEnd());
                idx = (para.Length - remainder.Length) + split;
                while (idx < para.Length && para[idx] == ' ')
                    idx++;
            }

            if (idx < para.Length)
                truncated = true;
        }
        return result;
    }

    private static bool IsAsciiWord(char c) =>
        (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '\'';
}
