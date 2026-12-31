using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Common.Graphics;

public sealed class GunEffects : GlobalItem
{
    public override bool AppliesToEntity(Item entity, bool lateInstantiation) => entity.ModItem is Bolter or PlasmaGun or FieldGun;

    public override void UseStyle(Item item, Player player, Rectangle heldItemFrame)
    {
        if (item.ModItem is Bolter)
        {
            var state = player.GetModPlayer<ArsenalState>();
            if (state.BolterKick > 0.01f)
            {
                Vector2 aim = player.itemRotation.ToRotationVector2() * player.direction;
                player.itemLocation -= aim * (state.BolterKick * 8.5f);
            }
            if (state.BolterClimb > 0.002f)
            {
                player.itemRotation -= player.direction * player.gravDir * state.BolterClimb;
            }
            return;
        }

        int age = player.itemAnimationMax - player.itemAnimation;
        if (age < 0 || age > 8) return;
        float displacement = MathF.Sin(MathF.Sqrt(age / 8f) * MathF.PI);
        player.itemLocation -= player.itemRotation.ToRotationVector2() * player.direction * (displacement * 5f);
    }

    internal static void Recoil(Player p, Vector2 muzzle, Vector2 velocity, int dust, float force, bool shell = false)
    {
        if (Main.dedServ) return;
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * p.direction);
        BattleEffects.Kick(muzzle, force);
        BattleEffects.Sparks(muzzle, dust, 7, 2.15f, 1.16f, dir * 3f);
        if (shell)
            EjectShell(p, muzzle, dir, false);
    }

    internal static void BolterShot(Player p, Vector2 muzzle, Vector2 velocity, bool heavyKraken, int burstStep)
    {
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * p.direction);
        var state = p.GetModPlayer<ArsenalState>();
        state.RegisterBolterShot(muzzle, dir, heavyKraken, burstStep);

        if (Main.dedServ) return;

        float kickForce = heavyKraken ? 3.5f : burstStep > 0 ? 2.1f : 2.7f;
        BattleEffects.Kick(muzzle, kickForce);

        // Directional muzzle flame & side-port smoke instead of an unfocused cloud
        ArsenalFx.DirectionalSparks(muzzle, dir, DustID.Torch, heavyKraken ? 8 : 5, heavyKraken ? 5.6f : 4.2f, 0.34f, heavyKraken ? 1.25f : 1.0f);
        Vector2 perp = new(-dir.Y, dir.X);
        ArsenalFx.DirectionalSparks(muzzle + dir * 2f, perp * p.direction, DustID.Smoke, 2, 2.4f, 0.45f, 0.9f);
        ArsenalFx.DirectionalSparks(muzzle + dir * 2f, -perp * p.direction, DustID.Smoke, 2, 2.4f, 0.45f, 0.9f);

        EjectShell(p, muzzle, dir, heavyKraken);
    }

    private static void EjectShell(Player p, Vector2 muzzle, Vector2 dir, bool heavy)
    {
        Vector2 breech = muzzle - dir * 18f - Vector2.UnitY * (3f * p.gravDir);
        Vector2 ejection = new(
            -p.direction * Main.rand.NextFloat(1.6f, heavy ? 3.8f : 3.1f),
            Main.rand.NextFloat(heavy ? -5.8f : -5.0f, -3.4f) * p.gravDir
        );
        var d = Dust.NewDustPerfect(breech, ModContent.DustType<Brass>(), ejection);
        d.customData = heavy ? 1 : 0;
    }
}

public sealed class ArsenalGunFlashLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead) return false;
        return p.GetModPlayer<ArsenalState>().MuzzleFlashTicks > 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var state = p.GetModPlayer<ArsenalState>();
        if (state.MuzzleFlashTicks <= 0 || state.MuzzleFlashMax <= 0) return;

        float progress = state.MuzzleFlashTicks / (float)state.MuzzleFlashMax;
        float flash = BattleEffects.Flash;
        float scale = (state.MuzzleFlashHeavy ? 1.32f : 1.0f) * (0.72f + 0.35f * progress);
        float alpha = progress * (0.6f + 0.4f * flash);

        Vector2 muzzle = ArsenalFx.Snap2(state.MuzzleFlashPos);
        Vector2 forward = state.MuzzleFlashDir.SafeNormalize(Vector2.UnitX * p.direction);
        Vector2 perp = new(-forward.Y, forward.X);

        Color outer = state.MuzzleFlashHeavy ? new Color(214, 72, 24) : new Color(218, 96, 26);
        Color mid = state.MuzzleFlashHeavy ? new Color(252, 206, 86) : new Color(248, 178, 56);
        Color core = state.MuzzleFlashHeavy ? new Color(255, 250, 218) : Color.LemonChiffon;

        var cache = drawInfo.DrawDataCache;

        // 3-tier stepped forward flame spear
        AddSegment(cache, muzzle, muzzle + forward * (22f * scale), outer * alpha, 10f * scale);
        AddSegment(cache, muzzle + forward * 2f, muzzle + forward * (17f * scale), mid * alpha, 6f * scale);
        AddSegment(cache, muzzle + forward * 2f, muzzle + forward * (10f * scale), core * (progress * flash), 4f * scale);

        // Compensator side vent jets
        Vector2 vent = muzzle + forward * (4f * scale);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 vDir = (forward * 0.32f + perp * (s * 0.94f)).SafeNormalize(perp * s);
            AddSegment(cache, vent, vent + vDir * (11f * scale), outer * (alpha * 0.85f), 4f * scale);
            AddSegment(cache, vent, vent + vDir * (6f * scale), core * (progress * flash * 0.9f), 2f * scale);
        }
    }

    private static void AddSegment(System.Collections.Generic.List<DrawData> cache, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0f) return;
        float thick = MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f);
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(from) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, thick),
            SpriteEffects.None,
            0
        ));
    }
}

public sealed class Brass : ModDust
{
    public override void OnSpawn(Dust dust)
    {
        dust.frame = new Rectangle(0, 0, 8, 6);
        dust.fadeIn = 0;
        dust.scale = 1f;
        dust.noLight = true;
        dust.rotation = Main.rand.NextFloat(MathHelper.TwoPi);
    }

    public override bool Update(Dust dust)
    {
        dust.velocity.Y += 0.25f;
        dust.rotation += dust.velocity.X * 0.19f;
        if (dust.velocity.Y > 0f && Collision.SolidCollision(dust.position + dust.velocity, 5, 3))
        {
            if (dust.fadeIn >= 2f)
            {
                dust.active = false;
                return false;
            }
            dust.fadeIn += 1f;
            dust.velocity *= new Vector2(0.62f, -0.44f);
            if (dust.fadeIn == 1f && dust.customData is int heavy && heavy > 0 && !BattleEffects.Reduced)
            {
                var glint = Dust.NewDustPerfect(dust.position, DustID.GoldCoin, -Vector2.UnitY * 1.1f, 80, default, 0.55f);
                glint.noGravity = true;
                glint.noLight = true;
            }
        }
        dust.position += dust.velocity;
        dust.alpha += 4;
        if (dust.alpha >= 236)
            dust.active = false;
        return false;
    }
}
