using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

internal static class InsigniaArt
{
    internal static readonly Color InkDark = new(18, 16, 28);
    internal static readonly Color CoreWhite = new(246, 250, 255);

    internal static Vector2 InventoryCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale) =>
        position + (frame.Size() * 0.5f - origin) * scale;

    internal static void DrawWeaponIcon(
        SpriteBatch sb, int factionId, Vector2 center, Color light, float rotation, float scale, bool inventory)
    {
        var spec = InsigniaCatalog.Get(factionId);
        bool longHandle = spec.IsMeleeOwnedSwing || spec.HoldKind == InsigniaHoldKind.MagicStaff;
        float angle = inventory ? (longHandle ? -MathHelper.PiOver4 : -0.18f) : 0f;
        ArmorySprites.Icon(sb, factionId, center, light, rotation + angle, inventory ? scale : scale * .74f);
    }

    /// <summary>
    /// Selects the grip or the centre of the actual item according to its use style.
    /// </summary>
    internal static void AddHeldSilhouette(
        List<DrawData> cache, int factionId, Vector2 worldCenter, float rotation, float scale, bool flipY, Color light, float pulse)
    {
        var spec = InsigniaCatalog.Get(factionId);
        if (spec.IsMeleeOwnedSwing || spec.HoldKind == InsigniaHoldKind.MagicStaff)
            ArmorySprites.InHand(cache, factionId, worldCenter, rotation, flipY, light, scale * .86f, pulse);
        else
            ArmorySprites.AtCenter(cache, factionId, worldCenter, rotation, flipY,
                Color.Lerp(light, Color.White, .08f + .18f * pulse * BattleEffects.Flash), scale * .82f);
    }

    /// <summary>
    /// Draws a weapon silhouette directly in world space (used by melee swings & thrown weapons).
    /// </summary>
    internal static void DrawWorldSilhouette(
        int factionId, Vector2 worldCenter, float rotation, float scale, bool flipY, Color light, float pulse = 0.25f)
    {
        ArmorySprites.Strike(factionId, worldCenter, rotation, flipY, light, scale, center: true);
    }

    internal static void DrawDiamond(Vector2 center, float size, Color outer, Color mid, Color core, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.02f || size <= 0f) return;
        float flash = BattleEffects.Flash;
        ArsenalFx.PixelRect(center, size + 4f, size + 4f, MathHelper.PiOver4, InkDark * (0.9f * alpha));
        ArsenalFx.PixelRect(center, size + 2f, size + 2f, MathHelper.PiOver4, outer * (0.95f * alpha));
        ArsenalFx.PixelRect(center, size * 0.72f, size * 0.72f, MathHelper.PiOver4, mid * (alpha * (0.72f + 0.28f * flash)));
        if (size >= 6f)
            ArsenalFx.PixelRect(center, MathF.Max(2f, size * 0.36f), MathF.Max(2f, size * 0.36f), MathHelper.PiOver4, core * (alpha * flash));
    }

    internal static void DrawStarburst(Vector2 center, float radius, Color outer, Color core, int rays, float rotOffset, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.02f || radius <= 2f) return;
        float flash = BattleEffects.Flash;
        int n = BattleEffects.Reduced ? Math.Max(3, rays / 2) : rays;
        for (int i = 0; i < n; i++)
        {
            float a = rotOffset + i * (MathHelper.TwoPi / n);
            Vector2 d = a.ToRotationVector2();
            ArsenalFx.PixelLine(center + d * (radius * 0.25f), center + d * radius, InkDark * (0.85f * alpha), 6f);
            ArsenalFx.PixelLine(center + d * (radius * 0.25f), center + d * radius, outer * (0.95f * alpha), 4f);
            ArsenalFx.PixelLine(center + d * (radius * 0.35f), center + d * (radius * 0.85f), core * (alpha * flash), 2f);
        }
    }

    internal static void DrawTriBeam(Vector2 start, Vector2 end, Color outer, Color mid, Color core, float width, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.02f) return;
        float flash = BattleEffects.Flash;
        if (!BattleEffects.Reduced)
            ArsenalFx.PixelLine(start, end, new Color(mid.R, mid.G, mid.B, 0) * (0.24f * alpha * flash), width + 8f);
        ArsenalFx.PixelLine(start, end, InkDark * (0.82f * alpha), width + 4f);
        ArsenalFx.PixelLine(start, end, outer * (0.92f * alpha), width + 2f);
        ArsenalFx.PixelLine(start, end, mid * (0.95f * alpha * (0.72f + 0.28f * flash)), width);
        if (width >= 4f)
            ArsenalFx.PixelLine(start, end, core * (alpha * flash), MathF.Max(2f, width * 0.42f));
    }

    internal static void DrawUiBox(SpriteBatch sb, Vector2 center, float w, float h, float rot, Color color)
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
}
