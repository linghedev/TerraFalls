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
/// Client-only 2x2 coarse-pixel renderer for Module Ordnance (SealWeapon82..93).
/// Draws 12 distinct silhouettes for inventory/world icons and held combat rigs,
/// plus hazard corridors, stepped orbital sky rifts, and eruption columns.
/// Zero runtime Texture2D allocations, zero SpriteBatch.Begin/End, strict dedServ & ReduceFlashes compliance.
/// </summary>
internal static class OrdnanceArt
{
    // Shared 3-value palette & dark ink silhouettes
    internal static readonly Color InkDark = new(14, 15, 24);
    internal static readonly Color InkCrimson = new(34, 10, 16);
    internal static readonly Color InkNavy = new(12, 20, 40);
    internal static readonly Color InkViolet = new(24, 10, 42);

    internal static readonly Color SteelDark = new(44, 50, 62);
    internal static readonly Color SteelMid = new(96, 108, 124);
    internal static readonly Color SteelBright = new(182, 198, 214);

    internal static readonly Color OliveDark = new(42, 58, 44);
    internal static readonly Color OliveMid = new(82, 106, 76);
    internal static readonly Color OliveBright = new(138, 166, 120);

    internal static readonly Color BrassDark = new(126, 86, 26);
    internal static readonly Color BrassMid = new(198, 148, 48);
    internal static readonly Color BrassBright = new(248, 214, 104);

    internal static readonly Color HazardYellow = new(238, 190, 42);
    internal static readonly Color HazardOrange = new(244, 126, 36);
    internal static readonly Color HotCrimson = new(226, 52, 58);
    internal static readonly Color HotRuby = new(255, 118, 96);

    internal static readonly Color CyanDeep = new(24, 124, 214);
    internal static readonly Color CyanMid = new(78, 218, 255);
    internal static readonly Color CyanHot = new(228, 252, 255);

    internal static readonly Color VioletDeep = new(86, 36, 148);
    internal static readonly Color VioletMid = new(168, 86, 242);
    internal static readonly Color VioletHot = new(238, 198, 255);

    internal static readonly Color SolarDeep = new(206, 72, 24);
    internal static readonly Color SolarMid = new(255, 174, 54);
    internal static readonly Color SolarHot = new(255, 244, 196);

    internal static readonly Color IvoryDark = new(156, 146, 122);
    internal static readonly Color IvoryMid = new(226, 218, 192);

    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    internal static Vector2 Snap2(Vector2 v) => new(Snap2(v.X), Snap2(v.Y));

    internal static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255)
    );

    internal static Vector2 InventoryCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale) =>
        position + (frame.Size() * 0.5f - origin) * scale;

    // =========================================================================
    // Original item and shoulder-mounted renderers
    internal static void DrawWeaponIcon(SpriteBatch sb, int weaponIndex, Vector2 center, Color tint, float rotation, float scale)
    {
        ArmorySprites.Icon(sb, weaponIndex, center, tint, rotation, scale);
    }

    internal static void DrawHeldWeapon(
        List<DrawData> cache, int weaponIndex, Vector2 worldCenter, float rotation, bool flipY, Color lightColor, float glowBoost)
    {
        ArmorySprites.AtCenter(cache, weaponIndex, worldCenter, rotation, flipY,
            Color.Lerp(lightColor, Color.White, glowBoost * .22f * BattleEffects.Flash), 1f);
    }

    // =========================================================================
    // 2. Shared World-Space 2x2 Pixel VFX Helpers (Orbital, Hazard, Stepped Beams)
    // =========================================================================

    internal static void RectWorld(float worldCenterX, float worldTopY, float width, float height, Color color)
    {
        if (Main.dedServ || width <= 0.5f || height <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float w = MathF.Max(2f, Snap2(width + 1f));
        float h = MathF.Max(2f, Snap2(height + 1f));
        float x = Snap2(worldCenterX - w * 0.5f) - Main.screenPosition.X;
        float y = Snap2(worldTopY) - Main.screenPosition.Y;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, new Vector2(x, y),
            new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None);
    }

    internal static void RectWorldEdges(float leftX, float rightX, float topY, float height, Color color)
    {
        float w = rightX - leftX;
        if (w <= 0.5f || height <= 0.5f) return;
        RectWorld((leftX + rightX) * 0.5f, topY, w, height, color);
    }

    internal static void DrawHazardCorridor(Vector2 pad, float halfWidth, float skyTopY, float progress, Color railCol, Color bracketCol, int age)
    {
        if (Main.dedServ) return;
        float alpha = 0.45f + 0.48f * Math.Clamp(progress, 0f, 1f);
        float railSpan = MathF.Min(640f, MathF.Max(140f, pad.Y - skyTopY + 32f));

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 border = new(side * halfWidth, 0f);
            BattleEffects.Line(pad + border, pad + border - Vector2.UnitY * railSpan, railCol * alpha, 2f);

            int ticks = (int)(railSpan / 48f) + 1;
            int speed = progress > 0.65f ? 4 : 2;
            for (int i = 0; i < ticks; i++)
            {
                Vector2 p = pad + border - Vector2.UnitY * (i * 48f + (age * speed) % 48f);
                BattleEffects.Line(p, p + new Vector2(-side * 8f, 10f), railCol * 0.85f, 2f);
            }
        }

        EngineEffects.GroundBrackets(pad, halfWidth, 26f, bracketCol * 0.92f, 3f);
        BattleEffects.Line(pad - Vector2.UnitX * halfWidth, pad + Vector2.UnitX * halfWidth, bracketCol * 0.85f, 4f);
        BattleEffects.Sight(pad - Vector2.UnitY * 32f, MathHelper.Lerp(halfWidth * 0.85f, 26f, progress), bracketCol, age * 0.06f);
    }

    /// <summary>
    /// Draws a readable stepped sky-rift opening at deckY (strict 2x2 pixel stepping, ReduceFlashes safe).
    /// </summary>
    internal static void DrawSkyRift(float centerX, float deckY, float halfWidth, float openScale, float intensity, int age, Color rimCol, Color coreCol)
    {
        if (Main.dedServ || intensity <= 0.03f || openScale <= 0.03f) return;
        float flash = BattleEffects.Flash;
        float reducedMul = BattleEffects.Reduced ? 0.62f : 1f;
        float riftHalf = MathF.Max(12f, halfWidth * 1.15f * openScale);

        // Dark cloud pressure shelves for daylight readability
        RectWorld(centerX, deckY - 30f, riftHalf * 4.4f, 12f, InkNavy * (0.46f * intensity));
        RectWorld(centerX, deckY - 18f, riftHalf * 3.4f, 12f, InkNavy * (0.52f * intensity));
        RectWorld(centerX, deckY - 6f, riftHalf * 2.4f, 10f, InkNavy * (0.48f * intensity));

        // Soft cloud-base bounce glow
        Color glow = new(rimCol.R, rimCol.G, rimCol.B, 0);
        RectWorld(centerX, deckY - 16f, riftHalf * 3.8f, 28f, glow * (0.24f * intensity * flash));
        RectWorld(centerX, deckY - 4f, riftHalf * 2.5f, 14f, glow * (0.30f * intensity * flash));

        // Stepped jagged rift opening
        float riftTop = deckY - 40f;
        float riftBot = deckY + 12f;
        const float step = 8f;
        int idx = 0;
        for (float y = riftTop; y < riftBot; y += step, idx++)
        {
            float v = MathHelper.Clamp((y - riftTop) / (riftBot - riftTop), 0f, 1f);
            float funnel = MathHelper.Lerp(0.55f, 1.02f, MathF.Sqrt(v));
            float jagL = Snap2(MathF.Sin(idx * 1.9f + age * 0.25f) * 7f);
            float jagR = Snap2(MathF.Cos(idx * 2.2f - age * 0.28f) * 7f);
            float lx = centerX - riftHalf * funnel + jagL;
            float rx = centerX + riftHalf * funnel + jagR;

            RectWorldEdges(lx - 6f, rx + 6f, y, step, InkDark * (0.72f * intensity));
            RectWorldEdges(lx - 2f, rx + 2f, y, step, rimCol * (0.78f * intensity * reducedMul));
            RectWorldEdges(lx + 6f, rx - 6f, y, step, Color.Lerp(rimCol, coreCol, 0.35f + 0.55f * v) * (0.84f * intensity * reducedMul));
        }

        // Foreground breach throat ellipse
        EngineEffects.GroundEllipse(new Vector2(centerX, deckY + 10f), riftHalf * 0.94f, riftHalf * 0.20f,
            rimCol * (0.85f * intensity * reducedMul), 3f, 20);
        EngineEffects.GroundEllipse(new Vector2(centerX, deckY + 10f), riftHalf * 0.56f, riftHalf * 0.12f,
            coreCol * (0.78f * intensity * reducedMul), 2f, 16);
    }

    /// <summary>
    /// Draws a stepped irregular vertical plasma/solar column (no flat walls, keeps enemies legible).
    /// </summary>
    internal static void DrawSteppedVerticalColumn(
        float centerX, float topY, float bottomY, float halfWidth, float widthScale, float intensity, int age,
        Color darkRim, Color outerCol, Color midCol, Color coreCol, bool downwardFlow = true)
    {
        if (Main.dedServ || widthScale <= 0.04f || intensity <= 0.04f || bottomY <= topY + 6f) return;

        float flash = BattleEffects.Flash;
        float reducedMul = BattleEffects.Reduced ? 0.68f : 1f;
        float maxSolid = MathF.Max(4f, (halfWidth - 2f) * widthScale);
        const float stepH = 14f;
        float dirSign = downwardFlow ? 1f : -1f;
        float scroll = age * 24f * dirSign;

        for (float y = topY; y < bottomY; y += stepH)
        {
            float segH = MathF.Min(stepH, bottomY - y);
            float yMid = y + segH * 0.5f;
            float groundProx = MathHelper.Clamp(1f - (bottomY - yMid) / 56f, 0f, 1f);
            float topProx = MathHelper.Clamp(1f - (yMid - topY) / 56f, 0f, 1f);
            float profile = 0.72f + 0.14f * groundProx * groundProx + 0.10f * topProx * topProx;

            float mach = 0.5f + 0.5f * MathF.Sin((yMid - scroll) * 0.04f);
            float machPulse = mach * mach * mach;
            profile += 0.08f * machPulse;

            float phase = yMid * 0.045f - age * 0.55f * dirSign;
            float nL = MathF.Sin(phase) * 6.5f + MathF.Cos(yMid * 0.11f - age * 0.8f * dirSign) * 4.5f;
            float nR = MathF.Cos(phase * 1.05f + 1.1f) * 6.5f + MathF.Sin(yMid * 0.10f - age * 0.75f * dirSign) * 4.5f;
            float jit = (BattleEffects.Reduced ? 0.6f : 1f) * widthScale;

            float lH = MathHelper.Clamp(halfWidth * profile * widthScale + Snap2(nL * jit), 4f * widthScale, maxSolid);
            float rH = MathHelper.Clamp(halfWidth * profile * widthScale + Snap2(nR * jit), 4f * widthScale, maxSolid);
            float lx = centerX - lH;
            float rx = centerX + rH;

            if (!BattleEffects.Reduced)
            {
                Color sheath = new(outerCol.R, outerCol.G, outerCol.B, 0);
                RectWorldEdges(lx - 8f * widthScale, rx + 8f * widthScale, y, segH, sheath * (0.20f * intensity * flash));
            }
            RectWorldEdges(lx - 4f, rx + 4f, y, segH, darkRim * (0.76f * intensity));
            RectWorldEdges(lx, rx, y, segH, outerCol * (0.88f * intensity * reducedMul));

            float innerL = MathF.Max(2f, lH * 0.62f - 2f);
            float innerR = MathF.Max(2f, rH * 0.62f - 2f);
            RectWorldEdges(centerX - innerL, centerX + innerR, y, segH, midCol * (0.92f * intensity * reducedMul));

            float spineH = MathF.Max(2f, (lH + rH) * (0.14f + 0.08f * machPulse));
            float shift = Snap2(MathF.Sin(yMid * 0.06f - age * 0.65f * dirSign) * 3.5f * widthScale);
            RectWorld(centerX + shift, y, spineH * 2f, segH, coreCol * (0.90f * intensity * reducedMul));
        }

        // High-speed directional streaks inside the column
        int lanes = BattleEffects.Reduced ? 3 : 6;
        float span = bottomY - topY;
        for (int i = 0; i < lanes; i++)
        {
            float frac = ((i * 0.381966f + 0.17f) % 1f) * 2f - 1f;
            float x = centerX + Snap2(frac * (halfWidth - 8f) * widthScale);
            float speed = 26f + (i % 3) * 8f;
            float cycle = span + 140f;
            float offset = (age * speed + i * 113f) % cycle;
            float headY = downwardFlow ? (topY + offset) : (bottomY - offset);
            float tailY = downwardFlow ? (headY - 36f) : (headY + 36f);
            float cTop = MathF.Max(topY, MathF.Min(headY, tailY));
            float cBot = MathF.Min(bottomY, MathF.Max(headY, tailY));
            if (cBot - cTop >= 6f)
                RectWorld(x, cTop, 2f, cBot - cTop, coreCol * (0.82f * intensity * reducedMul));
        }
    }
}

/// <summary>
/// Renders the active SealWeapon82..93 held heavy weapon silhouette with kickback recoil,
/// muzzle flashes, and compact diegetic readiness/charge/heat indicators.
/// </summary>
public sealed class OrdnanceWeaponLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.frozen || p.stoned) return false;
        return p.HeldItem?.ModItem is OrdnanceWeapon;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not OrdnanceWeapon weapon) return;
        var state = p.GetModPlayer<OrdnancePlayer>();
        int idx = weapon.WeaponIndex;

        bool usingItem = p.itemAnimation > 0 || state.ActiveChargeKind == idx;
        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);

        float aimAngle;
        if (usingItem)
        {
            aimAngle = p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f);
        }
        else
        {
            // Ready heavy shoulder/hip carry pose when idle
            float idleTilt = idx is 82 or 86 or 91 or 92 ? -0.10f : 0.14f;
            aimAngle = p.direction >= 0 ? idleTilt : MathHelper.Pi - idleTilt;
            if (p.gravDir < 0f) aimAngle = -aimAngle;
        }

        Vector2 dir = aimAngle.ToRotationVector2();
        float kick = state.LastWeaponIndex == idx ? state.WeaponKick * 9.5f : 0f;
        float shoulderLift = idx is 82 or 86 or 93 ? -6f : -2f;
        float forwardOffset = usingItem ? 15f : 9f;
        Vector2 weaponPos = hand + dir * (forwardOffset - kick) + new Vector2(0f, shoulderLift * p.gravDir);

        Color lit = Lighting.GetColor((int)(weaponPos.X / 16f), (int)(weaponPos.Y / 16f));
        bool flipY = p.direction < 0;
        float glowBoost = state.ActiveChargeKind == idx
            ? state.ActiveChargeRatio
            : idx == 90 ? state.SiegeHeat / 100f
            : idx == 83 ? state.AutocannonSpin : 0f;

        OrdnanceArt.DrawHeldWeapon(drawInfo.DrawDataCache, idx, weaponPos, aimAngle, flipY, lit, glowBoost);

        // Muzzle flash overlay
        if (state.FlashTicks > 0 && state.LastWeaponIndex == idx)
        {
            float prog = state.FlashTicks / (float)Math.Max(1, state.FlashMaxTicks);
            float flash = BattleEffects.Flash;
            float sc = state.FlashScale * (0.65f + 0.45f * prog);
            Vector2 muzzle = state.FlashPos;
            Vector2 mDir = state.FlashDir;
            Vector2 perp = new(-mDir.Y, mDir.X);

            AddSeg(drawInfo.DrawDataCache, muzzle, muzzle + mDir * (24f * sc), state.FlashOuter * (0.88f * prog * flash), 10f * sc);
            AddSeg(drawInfo.DrawDataCache, muzzle, muzzle + mDir * (14f * sc), state.FlashCore * (prog * flash), 4f * sc);
            // Compensator side vents
            AddSeg(drawInfo.DrawDataCache, muzzle + mDir * 3f - perp * (9f * sc), muzzle + mDir * 3f + perp * (9f * sc),
                state.FlashCore * (0.80f * prog * flash), 2f * sc);
        }

        // Armored Brace ground brackets for SealWeapon83
        if (p.HasBuff<OrdnanceBraceBuff>())
        {
            Vector2 feet = p.Bottom - Vector2.UnitY * 2f;
            AddBox(drawInfo.DrawDataCache, feet + new Vector2(-18f, -6f), 4f, 12f, OrdnanceArt.HazardYellow * 0.85f);
            AddBox(drawInfo.DrawDataCache, feet + new Vector2(18f, -6f), 4f, 12f, OrdnanceArt.HazardYellow * 0.85f);
            AddBox(drawInfo.DrawDataCache, feet, 40f, 4f, OrdnanceArt.BrassMid * 0.72f);
        }

        // Local-only compact diegetic gauge above player
        if (p.whoAmI != Main.myPlayer) return;

        Vector2 barPos = p.MountedCenter - Vector2.UnitY * (p.gravDir * 38f);
        if (state.ActiveChargeKind == idx && state.ActiveChargeRatio > 0.02f)
        {
            Color fill = idx == 85 ? OrdnanceArt.HotCrimson : idx == 88 ? OrdnanceArt.CyanMid : OrdnanceArt.SolarMid;
            Color full = idx == 85 ? OrdnanceArt.SolarHot : OrdnanceArt.CyanHot;
            DrawBar(drawInfo.DrawDataCache, barPos, state.ActiveChargeRatio, fill, full, state.ActiveChargeRatio >= 0.95f);
        }
        else if (idx == 90 && (state.SiegeHeat > 2f || state.SiegeOverheatTicks > 0))
        {
            bool hot = state.SiegeOverheatTicks > 0 || state.SiegeHeat >= 75f;
            DrawBar(drawInfo.DrawDataCache, barPos, state.SiegeHeat / 100f, OrdnanceArt.CyanMid, OrdnanceArt.HotCrimson, hot);
        }
        else if (idx == 87)
        {
            int count = SealWeapon87.CountSentries(p);
            if (count > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    Vector2 pip = barPos + new Vector2((i - (count - 1) * 0.5f) * 12f, 0f);
                    AddBox(drawInfo.DrawDataCache, pip, 8f, 8f, OrdnanceArt.InkDark);
                    AddBox(drawInfo.DrawDataCache, pip, 4f, 4f,
                        state.SentryOrderCooldown > 0 ? OrdnanceArt.HazardOrange : OrdnanceArt.CyanMid);
                }
            }
        }
        else if (idx == 89)
        {
            int wells = SealWeapon89.CountGravWells(p);
            if (wells > 0)
            {
                for (int i = 0; i < wells; i++)
                {
                    Vector2 pip = barPos + new Vector2((i - (wells - 1) * 0.5f) * 12f, 0f);
                    AddBox(drawInfo.DrawDataCache, pip, 8f, 8f, OrdnanceArt.InkViolet);
                    AddBox(drawInfo.DrawDataCache, pip, 4f, 4f, OrdnanceArt.VioletMid);
                }
            }
        }
        else if (idx is 91 or 92 or 93)
        {
            int cd = idx == 91 ? state.BarrageCooldown : idx == 92 ? state.LanceCooldown : state.SuperweaponCooldown;
            int maxCd = idx == 91 ? 110 : idx == 92 ? 150 : 330;
            if (cd > 0)
            {
                float ready = 1f - Math.Clamp(cd / (float)maxCd, 0f, 1f);
                Color col = idx == 91 ? OrdnanceArt.HazardOrange : idx == 92 ? OrdnanceArt.CyanMid : OrdnanceArt.SolarMid;
                DrawBar(drawInfo.DrawDataCache, barPos, ready, col, OrdnanceArt.BrassBright, false);
            }
        }
    }

    private static void DrawBar(List<DrawData> cache, Vector2 center, float ratio, Color fill, Color fullFill, bool isFull)
    {
        float clamped = Math.Clamp(ratio, 0f, 1f);
        AddBox(cache, center, 40f, 8f, OrdnanceArt.InkDark);
        AddBox(cache, center, 36f, 4f, new Color(30, 32, 44));
        float w = 36f * clamped;
        if (w >= 2f)
        {
            Vector2 left = center + new Vector2(-18f + w * 0.5f, 0f);
            AddBox(cache, left, w, 4f, isFull ? fullFill : fill);
        }
    }

    private static void AddBox(List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color)
    {
        if (color.A == 0 || w <= 0f || h <= 0f) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            OrdnanceArt.Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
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
            OrdnanceArt.Snap2(from) - Main.screenPosition,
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
