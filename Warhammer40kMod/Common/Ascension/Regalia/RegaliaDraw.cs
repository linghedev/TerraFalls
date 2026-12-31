using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

internal readonly record struct RegaliaLegPose(
    float BackKneeX, float BackKneeY, float BackBootX, float BackBootY,
    float FrontKneeX, float FrontKneeY, float FrontBootX, float FrontBootY);

/// <summary>
/// Zero-allocation client-side 2px-aligned coordinate transforms and lighting for Regalia PlayerDrawLayers.
/// </summary>
internal static class RegaliaDraw
{
    // Exact 20-frame leg pose table aligned to AstartesGreaves_Legs.png (40x56 right-facing upright cells).
    private static readonly RegaliaLegPose[] LegPoses =
    [
        new(12, 40, 10, 46, 26, 40, 26, 46), // 00: idle
        new(12, 40, 10, 46, 26, 40, 26, 46), // 01
        new(12, 40, 10, 46, 26, 40, 26, 46), // 02
        new(12, 40, 10, 46, 26, 40, 26, 46), // 03
        new(12, 40, 10, 46, 26, 40, 26, 46), // 04
        new( 6, 40,  4, 46, 24, 38, 26, 42), // 05: jump / airborne
        new(12, 40, 10, 46, 26, 40, 26, 46), // 06: walk start
        new(16, 40, 12, 46, 22, 40, 24, 46), // 07
        new(16, 40, 12, 46, 24, 40, 24, 46), // 08
        new(14, 40, 14, 46, 20, 40, 20, 46), // 09
        new(12, 40, 16, 46, 20, 40, 22, 46), // 10
        new(10, 40, 18, 46, 22, 40, 26, 46), // 11
        new( 8, 40,  6, 46, 24, 40, 26, 46), // 12: wide stride
        new( 6, 40,  4, 46, 26, 40, 28, 46), // 13: max stride
        new( 6, 40,  4, 46, 26, 40, 28, 46), // 14: max stride
        new( 8, 40,  6, 46, 24, 40, 26, 46), // 15
        new(12, 40, 10, 46, 22, 40, 20, 46), // 16
        new(14, 40, 12, 46, 20, 40, 18, 46), // 17
        new(14, 40, 14, 46, 18, 40, 20, 46), // 18
        new(14, 40, 12, 46, 22, 40, 24, 46)  // 19
    ];

    internal static RegaliaLegPose GetLegPose(Player p)
    {
        int idx = Math.Clamp(p.legFrame.Y / Math.Max(1, p.legFrame.Height), 0, 19);
        return LegPoses[idx];
    }

    internal static float GetWalkBobCellY(Player p)
    {
        if (p.mount.Active || p.sitting.isSitting || p.sleeping.isSleeping)
            return 0f;
        int idx = Math.Clamp(p.legFrame.Y / Math.Max(1, p.legFrame.Height), 0, 19);
        return (idx is 7 or 8 or 9 or 14 or 15 or 16) ? -2f : 0f;
    }

    internal static float GetSway(Player p, float speedScale = 1f)
    {
        if (BattleEffects.Reduced)
            return MathHelper.Clamp(-p.velocity.X * p.direction * 0.45f, -4f, 4f);
        float velTrail = MathHelper.Clamp(-p.velocity.X * p.direction * 0.7f * speedScale, -6f, 6f);
        float idleWave = MathF.Sin(Main.GameUpdateCount * 0.08f + p.whoAmI * 1.7f) * 1.2f;
        return velTrail + idleWave;
    }

    internal static bool ShouldDrawBase(in PlayerDrawSet d)
    {
        if (Main.dedServ || d.headOnlyRender || d.shadow != 0f)
            return false;
        Player p = d.drawPlayer;
        if (p == null || p.invis || p.dead || p.ghost)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Model != Order.None)
            return false;
        return true;
    }

    internal static Vector2 Snap2(Vector2 pos) =>
        new(MathF.Floor(pos.X * 0.5f) * 2f, MathF.Floor(pos.Y * 0.5f) * 2f);

    internal static Vector2 HeadAnchor(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        Vector2 raw = new Vector2(
            (int)(d.Position.X - Main.screenPosition.X - p.bodyFrame.Width / 2f + p.width / 2f),
            (int)(d.Position.Y - Main.screenPosition.Y + p.height - p.bodyFrame.Height + 4f))
            + p.headPosition + d.headVect + d.helmetOffset;
        return Snap2(raw);
    }

    internal static Vector2 BodyAnchor(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        Vector2 raw = new Vector2(
            (int)(d.Position.X - Main.screenPosition.X - p.bodyFrame.Width / 2f + p.width / 2f),
            (int)(d.Position.Y - Main.screenPosition.Y + p.height - p.bodyFrame.Height + 4f))
            + p.bodyPosition + d.bodyVect;
        return Snap2(raw);
    }

    internal static Vector2 LegsAnchor(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        Vector2 raw = new Vector2(
            (int)(d.Position.X - Main.screenPosition.X - p.legFrame.Width / 2f + p.width / 2f),
            (int)(d.Position.Y - Main.screenPosition.Y + p.height - p.legFrame.Height + 4f))
            + p.legPosition + d.legVect;
        return Snap2(raw);
    }

    internal static Color Lit(Color baseColor, Color lightColor) => new(
        (byte)(baseColor.R * lightColor.R / 255),
        (byte)(baseColor.G * lightColor.G / 255),
        (byte)(baseColor.B * lightColor.B / 255),
        (byte)(baseColor.A * lightColor.A / 255));

    internal static Color Emissive(Color accent, Color lightColor, float glowMix = 0.76f)
    {
        float alpha = lightColor.A / 255f;
        Color lit = Lit(accent, lightColor);
        Color unlit = new(
            (byte)(accent.R * alpha),
            (byte)(accent.G * alpha),
            (byte)(accent.B * alpha),
            (byte)(accent.A * alpha));
        float mix = BattleEffects.Reduced ? glowMix * 0.65f : glowMix;
        return Color.Lerp(lit, unlit, mix);
    }
}
