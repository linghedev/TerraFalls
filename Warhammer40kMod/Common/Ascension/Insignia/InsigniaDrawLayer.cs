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
/// Renders bespoke 2x2 pixel-art held weapons and compact tactical status pips for SealWeapon00..33.
/// </summary>
public sealed class InsigniaDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.frozen || p.stoned) return false;
        return p.HeldItem?.ModItem is InsigniaWeaponBase;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not InsigniaWeaponBase weapon) return;

        var spec = weapon.Spec;
        var st = p.GetModPlayer<InsigniaPlayer>();

        // 1. Compact tactical micro-pips for the local player when weapon has active stacks/modes
        if (p.whoAmI == Main.myPlayer)
            DrawLocalTacticalPips(drawInfo.DrawDataCache, p, spec, st);

        // 2. Hide static held weapon whenever an active melee swing projectile renders the weapon in motion
        if (p.ownedProjectileCounts[ModContent.ProjectileType<InsigniaBladeProj>()] > 0)
            return;

        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
        bool firing = p.itemAnimation > 0;
        float aimAngle;
        Vector2 anchor;
        bool flipY;

        if (firing)
        {
            aimAngle = p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f);
            Vector2 dir = aimAngle.ToRotationVector2();
            float kick = st.Recoil * 7.5f;
            float forward = spec.HoldKind == InsigniaHoldKind.MagicStaff ? 18f : 14f;
            anchor = hand + dir * (forward - kick);
            flipY = p.direction < 0;
        }
        else
        {
            // Clean readable idle hold pose
            if (spec.IsMeleeOwnedSwing || spec.HoldKind == InsigniaHoldKind.MagicStaff)
            {
                aimAngle = p.direction >= 0 ? -0.62f : MathHelper.Pi + 0.62f;
                if (p.gravDir < 0f) aimAngle = -aimAngle;
                anchor = hand + aimAngle.ToRotationVector2() * 11f;
                flipY = p.direction < 0;
            }
            else
            {
                aimAngle = p.direction >= 0 ? 0.12f : MathHelper.Pi - 0.12f;
                if (p.gravDir < 0f) aimAngle = -aimAngle;
                anchor = hand + new Vector2(p.direction * 9f, 2f * p.gravDir);
                flipY = p.direction < 0;
            }
        }

        Color lit = Lighting.GetColor((int)(anchor.X / 16f), (int)(anchor.Y / 16f));
        float pulse = st.FlashTicks > 0 ? st.FlashTicks / 6f : (st.Stacks > 0 ? 0.45f : 0.15f);
        float drawScale = spec.HoldKind is InsigniaHoldKind.RangedHeavy or InsigniaHoldKind.MeleePolearm ? 1.04f : 0.96f;

        InsigniaArt.AddHeldSilhouette(drawInfo.DrawDataCache, spec.FactionId, anchor, aimAngle, drawScale, flipY, lit, pulse);

        // 3. Crisp directional muzzle flash for ranged / magic / summon weapons
        if (st.FlashTicks > 0 && !spec.IsMeleeOwnedSwing)
        {
            float prog = st.FlashTicks / 5f;
            float flash = BattleEffects.Flash;
            Vector2 m = st.FlashPos;
            Vector2 d = st.FlashDir;
            AddPixelSegment(drawInfo.DrawDataCache, m, m + d * (18f * prog + 6f), st.FlashAccent * (0.88f * prog * flash), 8f * prog + 2f);
            AddPixelSegment(drawInfo.DrawDataCache, m, m + d * (12f * prog + 4f), InsigniaArt.CoreWhite * (prog * flash), 4f * prog);
        }
    }

    private static void DrawLocalTacticalPips(List<DrawData> cache, Player p, InsigniaSpec spec, InsigniaPlayer st)
    {
        Vector2 basePos = p.MountedCenter - Vector2.UnitY * (p.gravDir * 38f);

        // Deathwatch 4-color Special-Issue Ammo indicator
        if (spec.FactionId == 20)
        {
            Color modeCol = st.DeathwatchMode switch
            {
                0 => new Color(255, 118, 48),   // Hellfire
                1 => new Color(102, 224, 255),  // Kraken
                2 => new Color(242, 74, 128),   // Vengeance
                _ => new Color(172, 248, 92)    // Dragonfire
            };
            for (int i = 0; i < 4; i++)
            {
                Vector2 pip = basePos + new Vector2(-15f + i * 10f, 0f);
                bool active = i == st.DeathwatchMode;
                AddPixelBox(cache, pip, active ? 10f : 6f, active ? 10f : 6f, InsigniaArt.InkDark);
                AddPixelBox(cache, pip, active ? 6f : 2f, active ? 6f : 2f, active ? modeCol : new Color(90, 96, 110));
            }
            return;
        }

        // Iron Warriors Siege Brace indicator
        if (spec.FactionId == 10 && st.IsBraced)
        {
            AddPixelBox(cache, basePos, 24f, 8f, InsigniaArt.InkDark);
            AddPixelBox(cache, basePos, 20f, 4f, spec.Secondary);
            return;
        }

        // Stack-based weapons (00 Plasma cap, 02 Hunt Howl, 03 Bastion charge, 12 Frenzy, 21 Rift, 26 Faith)
        int maxStacks = spec.FactionId switch
        {
            0 => 4,
            2 => 3,
            3 => 3,
            12 => 5,
            21 => 3,
            26 => 4,
            _ => 0
        };

        if (maxStacks > 0 && st.Stacks > 0)
        {
            float totalW = (maxStacks - 1) * 10f;
            for (int i = 0; i < maxStacks; i++)
            {
                Vector2 pip = basePos + new Vector2(-totalW * 0.5f + i * 10f, 0f);
                bool filled = i < st.Stacks;
                AddPixelBox(cache, pip, 8f, 8f, InsigniaArt.InkDark);
                AddPixelBox(cache, pip, 4f, 4f, filled ? spec.Accent : new Color(46, 50, 62));
            }
        }
    }

    private static void AddPixelBox(List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color)
    {
        if (color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, MathF.Round(w * 0.5f) * 2f), MathF.Max(2f, MathF.Round(h * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }

    private static void AddPixelSegment(List<DrawData> cache, Vector2 from, Vector2 to, Color color, float thickness)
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
