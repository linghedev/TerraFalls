using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Doctrines;

/// <summary>
/// Procedural 2px-aligned 12x12 pixel heraldry emblems for all 24 Legions.
/// Pure integer-grid geometric blocks matching Terraria's chunky gothic pixel aesthetic.
/// </summary>
internal static class DoctrineEmblems
{
    internal static void Draw(SpriteBatch sb, Rectangle bounds, LegionId id, bool locked = false, float alpha = 1f)
    {
        if (bounds.Width < 12 || bounds.Height < 12) return;

        LegionProfile p = LegionCatalog.Get(id);
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        Color bg = locked ? new Color(22, 24, 32) : Color.Lerp(p.Primary, new Color(10, 12, 20), 0.55f);
        Color frame = locked ? new Color(72, 76, 88) : new Color(204, 164, 76);
        Color main = locked ? new Color(96, 102, 114) : p.Secondary;
        Color hi = locked ? new Color(128, 134, 146) : p.Accent;

        sb.Draw(pixel, bounds, new Color(8, 10, 18) * alpha);
        Rectangle inner = new(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4);
        sb.Draw(pixel, inner, bg * alpha);

        // Gothic stepped border
        sb.Draw(pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), frame * (0.85f * alpha));
        sb.Draw(pixel, new Rectangle(bounds.X, bounds.Bottom - 2, bounds.Width, 2), frame * (0.65f * alpha));
        sb.Draw(pixel, new Rectangle(bounds.X, bounds.Y, 2, bounds.Height), frame * (0.75f * alpha));
        sb.Draw(pixel, new Rectangle(bounds.Right - 2, bounds.Y, 2, bounds.Height), frame * (0.75f * alpha));

        int cell = Math.Max(1, Math.Min(inner.Width, inner.Height) / 10);
        int ox = inner.X + (inner.Width - cell * 10) / 2;
        int oy = inner.Y + (inner.Height - cell * 10) / 2;

        void Px(int x, int y, int w, int h, Color c)
        {
            sb.Draw(pixel, new Rectangle(ox + x * cell, oy + y * cell, w * cell, h * cell), c * alpha);
        }

        switch (id)
        {
            case LegionId.DarkAngels: // Winged sword
                Px(4, 1, 2, 7, main);
                Px(2, 6, 6, 1, hi);
                Px(4, 8, 2, 1, hi);
                Px(1, 2, 2, 3, main);
                Px(7, 2, 2, 3, main);
                Px(2, 4, 1, 2, hi);
                Px(7, 4, 1, 2, hi);
                break;

            case LegionId.WhiteScars: // Jagged red/cyan lightning bolt
                Px(5, 1, 3, 2, main);
                Px(3, 3, 4, 2, hi);
                Px(4, 5, 4, 2, main);
                Px(2, 7, 4, 2, hi);
                break;

            case LegionId.SpaceWolves: // Wolf head & fangs
                Px(2, 2, 6, 4, main);
                Px(2, 1, 2, 2, main);
                Px(6, 1, 2, 2, main);
                Px(3, 3, 1, 1, hi);
                Px(6, 3, 1, 1, hi);
                Px(3, 6, 1, 3, Color.White);
                Px(6, 6, 1, 3, Color.White);
                break;

            case LegionId.ImperialFists: // Clenched iron-gold gauntlet
                Px(2, 2, 6, 4, main);
                Px(3, 2, 1, 2, hi);
                Px(5, 2, 1, 2, hi);
                Px(7, 2, 1, 2, hi);
                Px(2, 6, 5, 3, hi);
                Px(1, 4, 1, 3, main);
                break;

            case LegionId.BloodAngels: // Winged blood drop
                Px(4, 2, 2, 2, hi);
                Px(3, 4, 4, 3, p.Primary);
                Px(4, 7, 2, 2, p.Primary);
                Px(1, 3, 2, 3, main);
                Px(7, 3, 2, 3, main);
                break;

            case LegionId.IronHands: // Iron hand + cog core
                Px(2, 1, 1, 4, main);
                Px(4, 1, 1, 4, main);
                Px(6, 1, 1, 4, main);
                Px(8, 2, 1, 3, main);
                Px(2, 5, 7, 4, main);
                Px(4, 6, 2, 2, hi);
                break;

            case LegionId.Ultramarines: // Inverted Omega (U)
                Px(2, 2, 2, 5, main);
                Px(6, 2, 2, 5, main);
                Px(3, 7, 4, 2, main);
                Px(1, 2, 2, 1, hi);
                Px(7, 2, 2, 1, hi);
                break;

            case LegionId.Salamanders: // Drake flame crest
                Px(4, 1, 2, 2, hi);
                Px(3, 3, 4, 2, hi);
                Px(2, 5, 6, 2, main);
                Px(3, 7, 4, 2, main);
                Px(4, 5, 2, 2, Color.White);
                break;

            case LegionId.RavenGuard: // Spread raven wings
                Px(4, 2, 2, 6, main);
                Px(1, 3, 3, 2, main);
                Px(6, 3, 3, 2, main);
                Px(0, 4, 2, 2, hi);
                Px(8, 4, 2, 2, hi);
                Px(3, 8, 4, 1, hi);
                break;

            case LegionId.EmperorsChildren: // Golden Aquila wing & sonic gem
                Px(1, 2, 3, 2, main);
                Px(2, 4, 4, 2, main);
                Px(4, 6, 4, 2, main);
                Px(6, 2, 3, 2, hi);
                Px(4, 3, 2, 2, hi);
                break;

            case LegionId.IronWarriors: // Hazard chevrons & iron skull
                Px(1, 7, 2, 2, main);
                Px(5, 7, 2, 2, main);
                Px(3, 7, 2, 2, new Color(18, 18, 22));
                Px(7, 7, 2, 2, new Color(18, 18, 22));
                Px(3, 2, 4, 4, Color.LightGray);
                Px(4, 3, 1, 1, hi);
                Px(6, 3, 1, 1, hi);
                break;

            case LegionId.NightLords: // Crimson bat wings & lightning skull
                Px(1, 2, 2, 4, main);
                Px(7, 2, 2, 4, main);
                Px(3, 3, 4, 4, Color.LightGray);
                Px(4, 4, 1, 1, hi);
                Px(6, 4, 1, 1, hi);
                Px(4, 7, 2, 2, hi);
                break;

            case LegionId.WorldEaters: // Twin serrated jaws around crimson world
                Px(3, 3, 4, 4, hi);
                Px(1, 2, 8, 1, main);
                Px(1, 7, 8, 1, main);
                Px(2, 1, 1, 2, main);
                Px(7, 1, 1, 2, main);
                Px(2, 7, 1, 2, main);
                Px(7, 7, 1, 2, main);
                break;

            case LegionId.DeathGuard: // Triad Nurgle plague rings
                Px(4, 1, 2, 3, hi);
                Px(2, 5, 2, 3, hi);
                Px(6, 5, 2, 3, hi);
                Px(4, 4, 2, 2, main);
                break;

            case LegionId.ThousandSons: // Blazing arcane sun-star
                Px(4, 1, 2, 8, main);
                Px(1, 4, 8, 2, main);
                Px(2, 2, 2, 2, hi);
                Px(6, 2, 2, 2, hi);
                Px(2, 6, 2, 2, hi);
                Px(6, 6, 2, 2, hi);
                Px(4, 4, 2, 2, Color.White);
                break;

            case LegionId.SonsOfHorus: // Eye of Horus
                Px(1, 4, 8, 2, main);
                Px(3, 3, 4, 4, hi);
                Px(4, 4, 2, 2, new Color(12, 16, 20));
                Px(4, 1, 2, 2, main);
                Px(4, 7, 2, 2, main);
                break;

            case LegionId.WordBearers: // Flaming dark book & star
                Px(2, 4, 6, 5, main);
                Px(4, 1, 2, 3, hi);
                Px(3, 3, 4, 2, hi);
                Px(4, 5, 2, 3, new Color(28, 12, 20));
                break;

            case LegionId.AlphaLegion: // Triple Hydra heads
                Px(4, 5, 2, 4, main);
                Px(1, 2, 2, 3, hi);
                Px(4, 1, 2, 4, hi);
                Px(7, 2, 2, 3, hi);
                Px(2, 5, 6, 1, main);
                break;

            case LegionId.BlackTemplars: // Crisp Maltese Cross
                Px(3, 1, 4, 2, main);
                Px(3, 7, 4, 2, main);
                Px(1, 3, 2, 4, main);
                Px(7, 3, 2, 4, main);
                Px(4, 3, 2, 4, main);
                Px(3, 4, 4, 2, main);
                Px(4, 4, 2, 2, hi);
                break;

            case LegionId.GreyKnights: // Sword piercing silver book/shield
                Px(2, 3, 6, 5, main);
                Px(4, 1, 2, 8, hi);
                Px(3, 2, 4, 1, Color.White);
                break;

            case LegionId.Deathwatch: // Inquisitorial 'I' with bars
                Px(2, 1, 6, 2, main);
                Px(4, 3, 2, 4, main);
                Px(2, 7, 6, 2, main);
                Px(3, 4, 4, 2, hi);
                break;

            case LegionId.BlackLegion: // Eight-pointed Eye of Chaos
                Px(4, 1, 2, 8, main);
                Px(1, 4, 8, 2, main);
                Px(2, 2, 1, 1, main);
                Px(7, 2, 1, 1, main);
                Px(2, 7, 1, 1, main);
                Px(7, 7, 1, 1, main);
                Px(3, 3, 4, 4, hi);
                Px(4, 4, 2, 2, Color.Black);
                break;

            case LegionId.BloodRavens: // Crimson raven + blood drop
                Px(1, 2, 3, 2, main);
                Px(6, 2, 3, 2, main);
                Px(3, 3, 4, 3, p.Primary);
                Px(4, 6, 2, 3, hi);
                break;

            case LegionId.Carcharodons: // Abyssal void shark fin & teeth
                Px(4, 1, 2, 2, main);
                Px(3, 3, 4, 2, main);
                Px(2, 5, 6, 2, main);
                Px(2, 7, 1, 2, hi);
                Px(4, 7, 2, 2, Color.White);
                Px(7, 7, 1, 2, hi);
                break;
        }
    }
}
