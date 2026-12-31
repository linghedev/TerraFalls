using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Warhammer40kMod.Common.Doctrines;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Original 2x2 pixel-aligned heraldry crests for all 34 factions (delegating 0..23 to
/// DoctrineEmblems and rendering bespoke 10x10-cell emblems for 24..33) plus 5 architectural
/// landmark micro-icons and crisp directional pixel arrows. Zero external textures.
/// </summary>
internal static class VistasCrests
{
    /// <summary>
    /// Draws a 2px-aligned heraldic crest for any faction 0..33 inside <paramref name="bounds"/>.
    /// </summary>
    internal static void DrawFactionCrest(SpriteBatch sb, Rectangle bounds, int faction, bool dimmed, float alpha)
    {
        if (bounds.Width < 12 || bounds.Height < 12 || alpha <= 0.01f)
            return;

        if ((uint)faction < 24)
        {
            DoctrineEmblems.Draw(sb, bounds, (LegionId)faction, locked: dimmed, alpha: alpha);
            return;
        }

        if ((uint)faction >= Conquest.Factions)
            return;

        Texture2D px = TextureAssets.MagicPixel.Value;
        Color tint = Conquest.Tint(faction);
        Color ink = new(8, 10, 18);
        Color bg = dimmed ? new Color(22, 24, 32) : Color.Lerp(tint, new Color(10, 12, 20), 0.62f);
        Color frame = dimmed ? new Color(74, 78, 92) : new Color(204, 164, 76);
        Color main = dimmed ? new Color(102, 108, 122) : tint;
        Color hi = dimmed ? new Color(138, 144, 158) : Color.Lerp(tint, Color.White, 0.42f);
        Color metal = dimmed ? new Color(84, 88, 98) : new Color(226, 208, 156);

        sb.Draw(px, bounds, ink * alpha);
        Rectangle inner = new(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4);
        sb.Draw(px, inner, bg * alpha);

        sb.Draw(px, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), frame * (0.85f * alpha));
        sb.Draw(px, new Rectangle(bounds.X, bounds.Bottom - 2, bounds.Width, 2), frame * (0.65f * alpha));
        sb.Draw(px, new Rectangle(bounds.X, bounds.Y, 2, bounds.Height), frame * (0.75f * alpha));
        sb.Draw(px, new Rectangle(bounds.Right - 2, bounds.Y, 2, bounds.Height), frame * (0.75f * alpha));

        int cell = Math.Max(1, Math.Min(inner.Width, inner.Height) / 10);
        int ox = inner.X + (inner.Width - cell * 10) / 2;
        int oy = inner.Y + (inner.Height - cell * 10) / 2;

        void Px(int x, int y, int w, int h, Color c)
            => sb.Draw(px, new Rectangle(ox + x * cell, oy + y * cell, w * cell, h * cell), c * alpha);

        switch (faction)
        {
            case 24: // Guard — winged bastion chevron & twin laurels
                Px(1, 2, 3, 2, metal);
                Px(6, 2, 3, 2, metal);
                Px(2, 4, 2, 2, main);
                Px(6, 4, 2, 2, main);
                Px(4, 3, 2, 4, hi);
                Px(3, 7, 4, 2, metal);
                break;

            case 25: // Custodians — gilded guardian halberd & solar crown
                Px(4, 1, 2, 8, hi);
                Px(3, 2, 4, 2, main);
                Px(6, 2, 2, 3, metal);
                Px(2, 4, 6, 1, hi);
                Px(3, 8, 4, 1, main);
                break;

            case 26: // Sisters — sacred fleur & rising flame chalice
                Px(4, 1, 2, 3, hi);
                Px(2, 3, 2, 3, main);
                Px(6, 3, 2, 3, main);
                Px(3, 5, 4, 2, metal);
                Px(4, 7, 2, 2, metal);
                Px(2, 8, 6, 1, main);
                break;

            case 27: // Mechanists — split half-cogwheel & optic core
                Px(3, 1, 4, 1, metal);
                Px(3, 8, 4, 1, metal);
                Px(1, 3, 1, 4, metal);
                Px(8, 3, 1, 4, metal);
                Px(2, 2, 6, 6, main);
                Px(5, 2, 3, 6, new Color(28, 30, 36));
                Px(4, 4, 2, 2, hi);
                break;

            case 28: // Knights & Titans — crowned war-mask visor & crest
                Px(2, 1, 6, 2, hi);
                Px(1, 3, 8, 4, main);
                Px(2, 4, 2, 1, ink);
                Px(6, 4, 2, 1, ink);
                Px(3, 7, 4, 2, metal);
                Px(4, 5, 2, 3, hi);
                break;

            case 29: // Chaos — eight-pointed star & rift core
                Px(4, 1, 2, 8, main);
                Px(1, 4, 8, 2, main);
                Px(2, 2, 2, 2, hi);
                Px(6, 2, 2, 2, hi);
                Px(2, 6, 2, 2, hi);
                Px(6, 6, 2, 2, hi);
                Px(4, 4, 2, 2, ink);
                break;

            case 30: // Hive — tri-clawed chitin carapace & bio-node
                Px(2, 2, 6, 3, main);
                Px(1, 4, 2, 4, hi);
                Px(4, 5, 2, 4, hi);
                Px(7, 4, 2, 4, hi);
                Px(4, 3, 2, 2, Color.White);
                break;

            case 31: // Tomb — stepped emerald ankh-monolith
                Px(3, 1, 4, 3, main);
                Px(4, 2, 2, 1, ink);
                Px(2, 4, 6, 2, hi);
                Px(4, 6, 2, 3, main);
                Px(2, 8, 6, 1, main);
                break;

            case 32: // Scrap Clans — bolted iron jaw & fangs
                Px(1, 2, 8, 3, main);
                Px(2, 3, 1, 1, hi);
                Px(7, 3, 1, 1, hi);
                Px(2, 5, 1, 3, metal);
                Px(4, 5, 2, 3, hi);
                Px(7, 5, 1, 3, metal);
                Px(1, 7, 8, 2, main);
                break;

            case 33: // Azure Empire — split circular sept & pulse bars
                Px(3, 1, 4, 8, main);
                Px(1, 3, 8, 4, main);
                Px(3, 3, 4, 4, bg);
                Px(4, 4, 2, 2, hi);
                Px(4, 7, 2, 2, bg);
                break;
        }
    }

    /// <summary>
    /// Draws a 2px-snapped 10x10-cell architectural landmark icon for site 0..4.
    /// </summary>
    internal static void DrawSiteIcon(SpriteBatch sb, Rectangle bounds, int site, float alpha)
    {
        if (bounds.Width < 10 || bounds.Height < 10 || alpha <= 0.01f)
            return;

        ref readonly VistasTheme theme = ref VistasPalette.Get(site);
        Texture2D px = TextureAssets.MagicPixel.Value;

        sb.Draw(px, bounds, theme.Ink * (0.95f * alpha));
        Rectangle inner = new(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4);
        sb.Draw(px, inner, theme.Shadow * alpha);
        sb.Draw(px, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), theme.Accent * (0.85f * alpha));

        int cell = Math.Max(1, Math.Min(inner.Width, inner.Height) / 8);
        int ox = inner.X + (inner.Width - cell * 8) / 2;
        int oy = inner.Y + (inner.Height - cell * 8) / 2;

        void Px(int x, int y, int w, int h, Color c)
            => sb.Draw(px, new Rectangle(ox + x * cell, oy + y * cell, w * cell, h * cell), c * alpha);

        switch (site)
        {
            case 0: // Gothic City — stepped twin spires & lit lancet gate
                Px(1, 3, 2, 5, theme.Mid);
                Px(5, 2, 2, 6, theme.Mid);
                Px(3, 4, 2, 4, theme.Lit);
                Px(5, 0, 2, 2, theme.Lit);
                Px(1, 1, 1, 2, theme.Lit);
                Px(3, 5, 2, 2, theme.Accent);
                break;

            case 1: // Ornate Cathedral — rose window & soaring pinnacles
                Px(1, 2, 1, 6, theme.Lit);
                Px(6, 2, 1, 6, theme.Lit);
                Px(2, 1, 4, 7, theme.Mid);
                Px(3, 0, 2, 1, theme.Accent);
                Px(3, 2, 2, 2, theme.Accent);
                Px(3, 5, 2, 3, theme.Secondary);
                break;

            case 2: // Factory Works — overhead crane boom & glowing furnace vent
                Px(1, 1, 6, 1, theme.Lit);
                Px(2, 2, 1, 6, theme.Mid);
                Px(5, 2, 1, 3, theme.Secondary);
                Px(4, 5, 3, 3, theme.Mid);
                Px(5, 6, 1, 1, theme.Accent);
                Px(1, 6, 3, 2, theme.Accent);
                break;

            case 3: // Organic Underground Hive — chitin rib arch & spore node
                Px(1, 2, 1, 6, theme.Mid);
                Px(6, 2, 1, 6, theme.Mid);
                Px(2, 1, 4, 2, theme.Lit);
                Px(3, 3, 2, 3, theme.Accent);
                Px(2, 6, 1, 1, theme.Secondary);
                Px(5, 6, 1, 1, theme.Secondary);
                break;

            default: // Spatial Underground Tomb — beveled obsidian obelisk & emerald glyph
                Px(3, 0, 2, 2, theme.Lit);
                Px(2, 2, 4, 6, theme.Mid);
                Px(3, 3, 2, 3, theme.Accent);
                Px(1, 6, 6, 2, theme.Shadow);
                Px(3, 6, 2, 1, theme.Secondary);
                break;
        }
    }

    /// <summary>
    /// Draws a crisp 8-direction 2x2 pixel directional arrow (independent of font glyph support).
    /// </summary>
    internal static void DrawDirectionArrow(SpriteBatch sb, int cx, int cy, Vector2 delta, Color color)
    {
        if (color.A == 0 || delta.LengthSquared() < 1f)
            return;

        cx = VistasDraw.Snap2(cx);
        cy = VistasDraw.Snap2(cy);
        Texture2D px = TextureAssets.MagicPixel.Value;
        Color ink = new Color(10, 11, 16) * (color.A / 255f);

        void Dot(int dx, int dy)
        {
            sb.Draw(px, new Rectangle(cx + dx * 2 - 1, cy + dy * 2 - 1, 4, 4), ink * 0.7f);
            sb.Draw(px, new Rectangle(cx + dx * 2, cy + dy * 2, 2, 2), color);
        }

        float angle = MathF.Atan2(delta.Y, delta.X);
        int octant = ((int)MathF.Round(angle / (MathHelper.Pi / 4f)) + 8) & 7;
        // 0:E, 1:SE, 2:S, 3:SW, 4:W, 5:NW, 6:N, 7:NE
        switch (octant)
        {
            case 0: // Right
                Dot(-2, 0); Dot(-1, 0); Dot(0, 0); Dot(1, 0); Dot(2, 0);
                Dot(1, -1); Dot(1, 1); Dot(0, -2); Dot(0, 2);
                break;
            case 4: // Left
                Dot(2, 0); Dot(1, 0); Dot(0, 0); Dot(-1, 0); Dot(-2, 0);
                Dot(-1, -1); Dot(-1, 1); Dot(0, -2); Dot(0, 2);
                break;
            case 2: // Down
                Dot(0, -2); Dot(0, -1); Dot(0, 0); Dot(0, 1); Dot(0, 2);
                Dot(-1, 1); Dot(1, 1); Dot(-2, 0); Dot(2, 0);
                break;
            case 6: // Up
                Dot(0, 2); Dot(0, 1); Dot(0, 0); Dot(0, -1); Dot(0, -2);
                Dot(-1, -1); Dot(1, -1); Dot(-2, 0); Dot(2, 0);
                break;
            case 1: // Down-Right
                Dot(-1, -1); Dot(0, 0); Dot(1, 1); Dot(2, 2);
                Dot(2, 1); Dot(2, 0); Dot(1, 2); Dot(0, 2);
                break;
            case 3: // Down-Left
                Dot(1, -1); Dot(0, 0); Dot(-1, 1); Dot(-2, 2);
                Dot(-2, 1); Dot(-2, 0); Dot(-1, 2); Dot(0, 2);
                break;
            case 5: // Up-Left
                Dot(1, 1); Dot(0, 0); Dot(-1, -1); Dot(-2, -2);
                Dot(-2, -1); Dot(-2, 0); Dot(-1, -2); Dot(0, -2);
                break;
            default: // Up-Right (7)
                Dot(-1, 1); Dot(0, 0); Dot(1, -1); Dot(2, -2);
                Dot(2, -1); Dot(2, 0); Dot(1, -2); Dot(0, -2);
                break;
        }
    }
}
