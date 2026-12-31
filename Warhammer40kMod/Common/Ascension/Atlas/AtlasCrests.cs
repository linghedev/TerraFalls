using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Warhammer40kMod.Common.Doctrines;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Illuminated Gothic Reliquary Medallions and 2px-grid pixel heraldry for all 34 factions
/// (0..23 reusing DoctrineEmblems inside a gilded reliquary bezel, 24..33 bespoke faction crests)
/// plus 7 ceremonial War-Table seals when Badge == -1.
/// </summary>
internal static class AtlasCrests
{
    internal static void DrawMedallion(
        SpriteBatch sb,
        Rectangle bounds,
        int badge,
        int tab,
        Color accent,
        bool completed,
        float pulse)
    {
        if (bounds.Width < 20 || bounds.Height < 20)
            return;

        Color glowAccent = completed ? AtlasChrome.Emerald : AtlasChrome.ReadableAccent(accent);
        Color rimBright = completed
            ? Color.Lerp(AtlasChrome.GoldBright, AtlasChrome.Emerald, 0.32f + pulse * 0.14f)
            : Color.Lerp(AtlasChrome.GoldBright, glowAccent, 0.22f + pulse * 0.12f);

        // Octagonal stepped Gothic reliquary silhouette (clipped 4px corners)
        int x = bounds.X;
        int y = bounds.Y;
        int w = bounds.Width;
        int h = bounds.Height;

        AtlasChrome.Fill(sb, x + 4, y, w - 8, h, AtlasChrome.Ink);
        AtlasChrome.Fill(sb, x + 2, y + 2, w - 4, h - 4, AtlasChrome.Ink);
        AtlasChrome.Fill(sb, x, y + 4, w, h - 8, AtlasChrome.Ink);

        // Engraved gold reliquary bezel (3-value cluster)
        AtlasChrome.Fill(sb, x + 4, y + 2, w - 8, h - 4, AtlasChrome.GoldShadow);
        AtlasChrome.Fill(sb, x + 2, y + 4, w - 4, h - 8, AtlasChrome.GoldMid);
        AtlasChrome.Fill(sb, x + 4, y + 2, w - 8, 2, rimBright);
        AtlasChrome.Fill(sb, x + 2, y + 4, 2, h - 8, rimBright * 0.85f);

        // Illuminated enamel halo groove inside bezel
        Rectangle enamel = new(x + 4, y + 4, w - 8, h - 8);
        AtlasChrome.Fill(sb, enamel, AtlasChrome.Ink);
        Rectangle halo = new(enamel.X + 2, enamel.Y + 2, Math.Max(4, enamel.Width - 4), Math.Max(4, enamel.Height - 4));
        AtlasChrome.Fill(sb, halo, Color.Lerp(AtlasChrome.NavyVoid, glowAccent, 0.26f + pulse * 0.08f));

        // Inner crest canvas
        Rectangle crestRect = new(halo.X + 2, halo.Y + 2, Math.Max(8, halo.Width - 4), Math.Max(8, halo.Height - 4));

        if (badge is >= 0 and < LegionCatalog.Count)
        {
            DoctrineEmblems.Draw(sb, crestRect, (LegionId)badge, locked: false, alpha: 1f);
        }
        else if (badge is >= LegionCatalog.Count and < Conquest.Factions)
        {
            DrawExtendedFactionCrest(sb, crestRect, badge, glowAccent);
        }
        else
        {
            DrawTabSeal(sb, crestRect, tab, glowAccent);
        }

        // Cardinal brass clasp rivets at N/S/E/W
        int cx = (x + w / 2) & ~1;
        int cy = (y + h / 2) & ~1;
        AtlasChrome.Fill(sb, cx - 2, y, 4, 4, AtlasChrome.Ink);
        AtlasChrome.Fill(sb, cx - 1, y + 1, 2, 2, rimBright);
        AtlasChrome.Fill(sb, cx - 2, y + h - 4, 4, 4, AtlasChrome.Ink);
        AtlasChrome.Fill(sb, cx - 1, y + h - 3, 2, 2, AtlasChrome.GoldMid);
        AtlasChrome.Fill(sb, x, cy - 2, 4, 4, AtlasChrome.Ink);
        AtlasChrome.Fill(sb, x + 1, cy - 1, 2, 2, AtlasChrome.GoldMid);
        AtlasChrome.Fill(sb, x + w - 4, cy - 2, 4, 4, AtlasChrome.Ink);
        AtlasChrome.Fill(sb, x + w - 3, cy - 1, 2, 2, AtlasChrome.GoldMid);

        // Consecrated crimson purity wax seal + twin parchment ribbons when completed
        if (completed)
        {
            int sx = bounds.Right - 10;
            int sy = bounds.Bottom - 10;
            // Twin trailing parchment ribbons
            AtlasChrome.Fill(sb, sx + 1, sy + 7, 3, 7, AtlasChrome.Ink);
            AtlasChrome.Fill(sb, sx + 2, sy + 7, 2, 6, AtlasChrome.Ivory * 0.9f);
            AtlasChrome.Fill(sb, sx + 5, sy + 7, 3, 6, AtlasChrome.Ink);
            AtlasChrome.Fill(sb, sx + 6, sy + 7, 2, 5, AtlasChrome.GoldText * 0.85f);
            // Wax disc
            AtlasChrome.Fill(sb, sx - 1, sy - 1, 10, 10, AtlasChrome.Ink);
            AtlasChrome.Fill(sb, sx, sy, 8, 8, AtlasChrome.Crimson);
            AtlasChrome.Fill(sb, sx + 2, sy + 2, 4, 4, Color.Lerp(AtlasChrome.Crimson, AtlasChrome.GoldBright, 0.5f));
            AtlasChrome.Fill(sb, sx + 2, sy + 2, 2, 2, AtlasChrome.GoldBright);
        }
    }

    /// <summary>
    /// Procedural 10x10 logical-grid heraldry for factions 24..33.
    /// </summary>
    private static void DrawExtendedFactionCrest(SpriteBatch sb, Rectangle bounds, int faction, Color accent)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color factionTint = Conquest.Tint(faction);
        Color bg = Color.Lerp(factionTint, AtlasChrome.Ink, 0.62f);

        sb.Draw(pixel, bounds, AtlasChrome.Ink);
        Rectangle inner = new(bounds.X + 2, bounds.Y + 2, Math.Max(4, bounds.Width - 4), Math.Max(4, bounds.Height - 4));
        sb.Draw(pixel, inner, bg);

        int cell = Math.Max(1, Math.Min(inner.Width, inner.Height) / 10);
        int ox = inner.X + (inner.Width - cell * 10) / 2;
        int oy = inner.Y + (inner.Height - cell * 10) / 2;

        void Px(int x, int y, int w, int h, Color c) =>
            sb.Draw(pixel, new Rectangle(ox + x * cell, oy + y * cell, w * cell, h * cell), c);

        Color main = AtlasChrome.Ivory;
        Color gold = AtlasChrome.GoldBright;
        Color hi = accent;

        switch (faction)
        {
            case 24: // Imperial Guard: armored turret shield & twin chevrons
                Px(1, 2, 8, 5, new Color(118, 138, 88));
                Px(2, 7, 6, 2, new Color(86, 102, 64));
                Px(2, 3, 6, 1, gold);
                Px(3, 5, 4, 1, main);
                Px(4, 1, 2, 2, gold);
                Px(4, 6, 2, 2, hi);
                break;

            case 25: // Golden Guardians: radiant auric halberd-glaive & crimson plume
                Px(4, 1, 2, 8, gold);
                Px(3, 2, 4, 2, Color.White);
                Px(2, 3, 2, 2, gold);
                Px(6, 3, 2, 2, gold);
                Px(1, 1, 2, 2, AtlasChrome.Crimson);
                Px(7, 1, 2, 2, AtlasChrome.Crimson);
                Px(3, 7, 4, 1, hi);
                break;

            case 26: // Sisters of Faith & Flame: fleur-de-lis & sacred flame
                Px(4, 1, 2, 3, new Color(255, 162, 68));
                Px(3, 2, 1, 2, gold);
                Px(6, 2, 1, 2, gold);
                Px(4, 4, 2, 5, main);
                Px(2, 5, 2, 2, main);
                Px(6, 5, 2, 2, main);
                Px(2, 7, 6, 1, gold);
                Px(4, 3, 2, 1, Color.White);
                break;

            case 27: // Mechanists: 8-tooth forge cogwheel with glowing optic core
                Px(3, 2, 4, 6, new Color(188, 198, 212));
                Px(2, 3, 6, 4, new Color(188, 198, 212));
                Px(4, 1, 2, 1, gold);
                Px(4, 8, 2, 1, gold);
                Px(1, 4, 1, 2, gold);
                Px(8, 4, 1, 2, gold);
                Px(3, 3, 4, 4, AtlasChrome.Crimson);
                Px(4, 4, 2, 2, new Color(110, 236, 255));
                break;

            case 28: // Titans: horned citadel crown, twin shoulder cannons & furnace visor
                Px(1, 2, 2, 3, new Color(164, 174, 188));
                Px(7, 2, 2, 3, new Color(164, 174, 188));
                Px(3, 1, 4, 2, gold);
                Px(2, 3, 6, 5, AtlasChrome.GoldMid);
                Px(3, 4, 4, 2, new Color(255, 174, 66));
                Px(4, 4, 2, 1, Color.White);
                Px(3, 7, 1, 2, gold);
                Px(6, 7, 1, 2, gold);
                break;

            case 29: // Chaos: jagged eight-pointed warp star & blazing eye
                Px(4, 0, 2, 10, gold);
                Px(0, 4, 10, 2, gold);
                Px(2, 2, 2, 2, hi);
                Px(6, 2, 2, 2, hi);
                Px(2, 6, 2, 2, hi);
                Px(6, 6, 2, 2, hi);
                Px(3, 3, 4, 4, new Color(148, 36, 152));
                Px(4, 4, 2, 2, Color.White);
                break;

            case 30: // Hive: serrated bio-carapace & six splayed talons
                Px(3, 2, 4, 6, new Color(166, 76, 198));
                Px(1, 2, 2, 1, main);
                Px(7, 2, 2, 1, main);
                Px(0, 4, 2, 2, main);
                Px(8, 4, 2, 2, main);
                Px(1, 7, 2, 2, main);
                Px(7, 7, 2, 2, main);
                Px(4, 3, 2, 3, hi);
                Px(4, 4, 2, 1, Color.White);
                break;

            case 31: // Tomb Dynasty: obsidian stepped monolith & emerald ankh beam
                Px(2, 1, 6, 8, new Color(36, 44, 48));
                Px(3, 2, 4, 2, new Color(114, 255, 161));
                Px(4, 4, 2, 5, new Color(114, 255, 161));
                Px(2, 5, 6, 1, new Color(64, 196, 128));
                Px(4, 2, 2, 2, Color.White);
                break;

            case 32: // Orc Scrap: bolted iron jaw-plate, dual tusks & hazard scar
                Px(2, 2, 6, 5, new Color(116, 152, 68));
                Px(1, 6, 8, 2, new Color(160, 168, 178));
                Px(2, 7, 2, 2, main);
                Px(6, 7, 2, 2, main);
                Px(3, 3, 1, 2, AtlasChrome.Crimson);
                Px(6, 3, 1, 2, AtlasChrome.Crimson);
                Px(4, 1, 2, 2, gold);
                break;

            case 33: // Azure Cadre: clean circular sept-aperture & rail chevrons
                Px(2, 2, 6, 6, new Color(48, 146, 212));
                Px(3, 3, 4, 4, main);
                Px(4, 4, 2, 2, new Color(102, 224, 252));
                Px(4, 1, 2, 1, main);
                Px(4, 8, 2, 1, main);
                Px(1, 4, 1, 2, hi);
                Px(8, 4, 1, 2, hi);
                break;
        }
    }

    /// <summary>
    /// Ceremonial War-Table Tab Seals drawn when AtlasCard.Badge == -1.
    /// </summary>
    internal static void DrawTabSeal(SpriteBatch sb, Rectangle bounds, int tab, Color accent)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(pixel, bounds, AtlasChrome.Ink);
        Rectangle inner = new(bounds.X + 2, bounds.Y + 2, Math.Max(4, bounds.Width - 4), Math.Max(4, bounds.Height - 4));
        sb.Draw(pixel, inner, AtlasChrome.NavyDeep);

        int cell = Math.Max(1, Math.Min(inner.Width, inner.Height) / 10);
        int ox = inner.X + (inner.Width - cell * 10) / 2;
        int oy = inner.Y + (inner.Height - cell * 10) / 2;

        void Px(int x, int y, int w, int h, Color c) =>
            sb.Draw(pixel, new Rectangle(ox + x * cell, oy + y * cell, w * cell, h * cell), c);

        Color gold = AtlasChrome.GoldBright;
        Color mid = AtlasChrome.GoldMid;
        Color hi = AtlasChrome.ReadableAccent(accent);
        Color ivory = AtlasChrome.Ivory;

        switch (tab)
        {
            case 0: // Overview: Imperial Strategium Compass Rose
                Px(4, 1, 2, 8, gold);
                Px(1, 4, 8, 2, gold);
                Px(2, 2, 2, 2, mid);
                Px(6, 2, 2, 2, mid);
                Px(2, 6, 2, 2, mid);
                Px(6, 6, 2, 2, mid);
                Px(4, 4, 2, 2, Color.White);
                break;

            case 1: // Sites: Pointed Gothic Cathedral Arch & Spire
                Px(4, 1, 2, 2, gold);
                Px(3, 3, 4, 1, gold);
                Px(2, 4, 2, 5, mid);
                Px(6, 4, 2, 5, mid);
                Px(1, 8, 8, 1, gold);
                Px(4, 5, 2, 3, hi);
                break;

            case 2: // Factions: Quartered Heraldic Kite Shield
                Px(2, 1, 6, 5, gold);
                Px(3, 6, 4, 2, mid);
                Px(4, 8, 2, 1, mid);
                Px(3, 2, 2, 2, AtlasChrome.Crimson);
                Px(5, 2, 2, 2, AtlasChrome.NavyPlate);
                Px(3, 4, 2, 2, AtlasChrome.NavyPlate);
                Px(5, 4, 2, 2, hi);
                break;

            case 3: // Warfronts: Crossed Blades & Signal Flame
                Px(2, 2, 2, 2, ivory);
                Px(6, 2, 2, 2, ivory);
                Px(3, 4, 4, 2, gold);
                Px(2, 6, 2, 2, ivory);
                Px(6, 6, 2, 2, ivory);
                Px(4, 1, 2, 2, hi);
                Px(4, 7, 2, 2, AtlasChrome.Crimson);
                break;

            case 4: // Growth: Ascending Gene-Helix & Forge Spark
                Px(2, 1, 2, 2, hi);
                Px(6, 1, 2, 2, gold);
                Px(3, 3, 4, 1, ivory);
                Px(4, 4, 2, 2, gold);
                Px(3, 6, 4, 1, ivory);
                Px(2, 7, 2, 2, gold);
                Px(6, 7, 2, 2, hi);
                break;

            case 5: // Endgame: Crowned Rift Eclipse Star
                Px(2, 1, 1, 2, gold);
                Px(4, 0, 2, 3, gold);
                Px(7, 1, 1, 2, gold);
                Px(2, 3, 6, 5, new Color(96, 38, 134));
                Px(3, 4, 4, 3, hi);
                Px(4, 5, 2, 1, Color.White);
                Px(1, 5, 1, 2, gold);
                Px(8, 5, 1, 2, gold);
                break;

            default: // Weapon Compendium: Forged Blade over Imperial Anvil
                Px(4, 1, 2, 5, ivory);
                Px(2, 4, 6, 1, gold);
                Px(4, 6, 2, 2, mid);
                Px(1, 7, 8, 2, AtlasChrome.Steel);
                Px(2, 7, 6, 1, hi);
                break;
        }
    }
}
