using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Renders bespoke held 2x2-pixel silhouettes, recoil/climb motion, directional muzzle flashes,
/// laser sights, and compact local-only tactical pips for SealWeapon46..57.
/// </summary>
public sealed class FusilladeDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.frozen || p.stoned) return false;
        return p.HeldItem?.ModItem is FusilladeGun;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not FusilladeGun gun) return;

        var state = p.GetModPlayer<FusilladePlayer>();
        var cache = drawInfo.DrawDataCache;

        // Compact local tactical gauge / pip indicators above the player
        if (p.whoAmI == Main.myPlayer)
            DrawTacticalHud(cache, p, gun.GunId, state);

        // Draw held weapon while actively firing or during immediate recoil/muzzle follow-through
        bool activeHold = p.itemAnimation > 0 || state.RecoilKick > 0.05f || state.MuzzleTicks > 0;
        if (!activeHold)
            return;

        float aimAngle = p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f);
        if (state.RecoilClimb > 0.002f)
            aimAngle -= p.direction * p.gravDir * state.RecoilClimb;

        Vector2 dir = aimAngle.ToRotationVector2();
        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
        float kickPx = state.RecoilKick * 8f;
        Vector2 anchor = hand + dir * (10f - kickPx) - Vector2.UnitY * (2f * p.gravDir);

        Color lit = Lighting.GetColor((int)(anchor.X / 16f), (int)(anchor.Y / 16f));

        // Optional thin sniper/marker laser sight during firing hold on 49 & 55
        if (!BattleEffects.Reduced && (gun.GunId == 49 || gun.GunId == 55) && p.itemAnimation > 0)
        {
            FusilladeModel m = FusilladeArt.GetModel(gun.GunId);
            Vector2 muzzle = anchor + dir * m.MuzzleX;
            Vector2 end = Targeting.End(muzzle, dir, gun.GunId == 49 ? 360f : 260f);
            Color beamCol = (gun.GunId == 49 ? new Color(255, 58, 78) : new Color(72, 224, 255)) * (0.28f * BattleEffects.Flash);
            FusilladeArt.AddSeg(cache, muzzle, end, beamCol, 2f);
        }

        FusilladeArt.AppendHeldWeapon(cache, gun.GunId, anchor, aimAngle, p.direction, p.gravDir, lit, state);
        FusilladeArt.AppendMuzzleFlash(cache, state);
    }

    private static void DrawTacticalHud(List<DrawData> cache, Player p, int gunId, FusilladePlayer state)
    {
        Vector2 basePos = p.MountedCenter - Vector2.UnitY * (p.gravDir * 36f);

        // 46: Suppressive Sight pips (1..3 amber diamonds)
        if (gunId == 46 && state.SightStacks > 0)
        {
            DrawPips(cache, basePos, state.SightStacks, FusilladePlayer.MaxSightStacks,
                new Color(255, 192, 68), new Color(68, 54, 42));
            basePos.Y -= p.gravDir * 10f;
        }
        // 53: Rotary Heat bar
        else if (gunId == 53 && state.RotaryHeat > 2f)
        {
            float ratio = state.RotaryHeat / FusilladePlayer.MaxRotaryHeat;
            Color fill = ratio >= 0.75f ? new Color(255, 222, 92) : new Color(255, 118, 38);
            DrawBar(cache, basePos, ratio, fill);
            basePos.Y -= p.gravDir * 10f;
        }
        // 57: Rail Capacitor banks (1..3 cyan-gold pips)
        else if (gunId == 57 && state.RailBanks > 0)
        {
            DrawPips(cache, basePos, state.RailBanks, FusilladePlayer.MaxRailCapacitor,
                new Color(102, 242, 255), new Color(36, 52, 68));
            basePos.Y -= p.gravDir * 10f;
        }

        // Compact alt-fire cooldown bar while cooling down
        if (state.AltCooldown > 0 && state.AltCooldownMax > 0)
        {
            float readyRatio = 1f - Math.Clamp(state.AltCooldown / (float)state.AltCooldownMax, 0f, 1f);
            FusilladeModel m = FusilladeArt.GetModel(gunId);
            DrawBar(cache, basePos, readyRatio, m.Accent * 0.85f);
        }
    }

    private static void DrawPips(List<DrawData> cache, Vector2 center, int filled, int total, Color onCol, Color offCol)
    {
        float span = (total - 1) * 10f;
        for (int i = 0; i < total; i++)
        {
            Vector2 pos = center + new Vector2(-span * 0.5f + i * 10f, 0f);
            AddBox(cache, pos, 8f, 8f, FusilladeArt.Ink);
            AddBox(cache, pos, 4f, 4f, i < filled ? onCol : offCol);
        }
    }

    private static void DrawBar(List<DrawData> cache, Vector2 center, float ratio, Color fill)
    {
        float halfW = 16f;
        Vector2 c = ArsenalFx.Snap2(center);
        AddBox(cache, c, halfW * 2f + 4f, 8f, FusilladeArt.Ink);
        AddBox(cache, c, halfW * 2f, 4f, new Color(34, 34, 46));
        float fillW = MathF.Round(halfW * 2f * Math.Clamp(ratio, 0f, 1f) * 0.5f) * 2f;
        if (fillW >= 2f)
        {
            Vector2 left = new(c.X - halfW + fillW * 0.5f, c.Y);
            AddBox(cache, left, fillW, 4f, fill);
        }
    }

    private static void AddBox(List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color)
    {
        if (color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, w), MathF.Max(2f, h)),
            SpriteEffects.None,
            0
        ));
    }
}
