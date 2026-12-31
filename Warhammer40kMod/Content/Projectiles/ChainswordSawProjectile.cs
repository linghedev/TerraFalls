using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Content.Projectiles;

// Horizontal grips use separate teeth animation. Position and collision share the
// same pivot, including when the owner turns, jumps or rides a minecart.
public abstract class HeldChain : ModProjectile
{
    protected abstract bool Heavy { get; }
    protected abstract float Angle { get; }
    protected virtual int HeatTier => Pilot.GetModPlayer<ArsenalState>().ChainHeatTier;
    protected Player Pilot => Main.player[Projectile.owner];
    protected float Reach => Heavy ? 83f : 65f;
    protected Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    protected Vector2 Tip => Arm + Angle.ToRotationVector2() * Reach;
    protected int Facing => Projectile.velocity.X < 0f ? -1 : 1;

    protected int BiteTicks;

    public override void SetStaticDefaults() => Main.projFrames[Type] = 4;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 5;
        Projectile.ArmorPenetration = 8;
    }

    public override bool ShouldUpdatePosition() => false;

    protected bool Follow(bool aiming)
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed ||
            p.HeldItem.type != (Heavy ? ModContent.ItemType<Eviscerator>() : ModContent.ItemType<Chainsword>()))
        {
            Projectile.Kill();
            return false;
        }

        if (aiming && Projectile.owner == Main.myPlayer)
        {
            var dir = (Main.MouseWorld - Arm).SafeNormalize(Vector2.UnitX * p.direction);
            if (Vector2.DistanceSquared(dir, Projectile.velocity) > .0025f && Main.GameUpdateCount % 3 == 0)
            {
                Projectile.velocity = dir;
                Projectile.netUpdate = true;
            }
        }

        if (BiteTicks > 0) BiteTicks--;

        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(Angle + (Facing < 0 ? MathHelper.Pi : 0));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, Angle - MathHelper.PiOver2);
        if (Heavy) p.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, Angle - MathHelper.PiOver2);
        Projectile.Center = Arm + Angle.ToRotationVector2() * (Reach * .56f);
        Projectile.rotation = Angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        // Teeth spin noticeably faster as the motor heats up
        int tier = HeatTier;
        uint framePeriod = tier >= 2 ? 1u : tier == 1 ? 2u : 3u;
        Projectile.frame = (int)((Main.GameUpdateCount / framePeriod) % 4);

        if (Projectile.soundDelay <= 0)
        {
            var arsenal = p.GetModPlayer<ArsenalState>();
            float revRatio = arsenal.ChainRev / ArsenalState.MaxChainRev;
            Projectile.soundDelay = tier >= 2 ? 11 : 14;
            float basePitch = Heavy ? -0.18f : 0.02f;
            BattleEffects.Play("Saw", Projectile.Center, Heavy ? 0.48f : 0.43f, basePitch + revRatio * 0.22f, 2);
        }

        // Exhaust port puffs from engine housing when running hot
        if (!Main.dedServ && tier >= 1 && Main.GameUpdateCount % (tier >= 2 ? 3 : 6) == 0)
        {
            Vector2 dir = Angle.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 vent = Arm + dir * (Heavy ? 22f : 18f) - perp * (Facing * 7f);
            Vector2 ventVel = -dir * 1.4f - perp * (Facing * 1.8f);
            ArsenalFx.DirectionalSparks(vent, ventVel, tier >= 2 ? DustID.Torch : DustID.Smoke, 1, 2.2f, 0.4f, tier >= 2 ? 0.9f : 0.8f);
        }

        return true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        => Targeting.Hits(targetHitbox, Arm + Angle.ToRotationVector2() * 15f, Tip, Heavy ? 24f : 17f);

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = Heavy
            ? FieldArt.Get("HeavySaw")
            : TextureAssets.Projectile[Type].Value;
        Rectangle src = texture.Frame(1, 4, 0, Projectile.frame);
        Vector2 dir = Angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        // Subtle tactile blade chatter when teeth bite into armor/flesh
        float chatter = BiteTicks > 0 ? ((Main.GameUpdateCount % 2 == 0) ? 1.5f : -1.5f) : 0f;
        Vector2 drawOrigin = Arm + dir * 12f + perp * chatter;

        int tier = HeatTier;
        Color tint = Color.Lerp(lightColor, tier >= 2 ? new Color(255, 206, 152) : Color.White, tier >= 2 ? 0.28f : 0.17f);
        Main.EntitySpriteDraw(texture, drawOrigin - Main.screenPosition,
            src, tint, Angle, new Vector2(10f, src.Height * .5f),
            1f, Facing == 1 ? SpriteEffects.None : SpriteEffects.FlipVertically);

        // Molten glowing teeth edge line at Redline heat
        if (tier >= 2)
        {
            float toothSide = Facing == 1 ? 1f : -1f;
            float offset = Heavy ? 9f : 7f;
            ArsenalFx.PixelLine(
                drawOrigin + dir * 14f + perp * (offset * toothSide),
                drawOrigin + dir * (Reach - 14f) + perp * (offset * toothSide),
                new Color(255, 148, 38) * (0.8f * BattleEffects.Flash),
                2f
            );
        }

        // Compact world-space engine rev gauge while active on local player
        if (Projectile.owner == Main.myPlayer)
        {
            var arsenal = Pilot.GetModPlayer<ArsenalState>();
            if (arsenal.ChainRev >= 10f)
            {
                Vector2 barPos = Arm + Vector2.UnitY * (Pilot.gravDir * 34f);
                ArsenalFx.PixelBar(barPos, arsenal.ChainRev / ArsenalState.MaxChainRev,
                    new Color(230, 146, 40), new Color(255, 86, 36), tier >= 2, 16f);
            }
        }

        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), Heavy ? 360 : 240);
        BiteTicks = 6;

        var arsenal = Pilot.GetModPlayer<ArsenalState>();
        arsenal.AddChainRev(Heavy ? 8.5f : 6.5f, 52);
        if (arsenal.ChainRev >= 60f)
            arsenal.ChainRipperReady = true;

        Vector2 at = target.Hitbox.ClosestPointInRect(Projectile.Center);
        Vector2 dir = Angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        // Kick sparks & blood back tangentially off the spinning teeth
        Vector2 sprayDir = (-dir * 0.85f + perp * (Facing * 0.52f)).SafeNormalize(-dir);

        ArsenalFx.DirectionalSparks(at, sprayDir, DustID.Blood, Heavy ? 6 : 4, 5.2f, 0.55f, 1.05f, true);
        ArsenalFx.DirectionalSparks(at, sprayDir, DustID.Torch, HeatTier >= 2 ? 6 : 3, 5.8f, 0.45f, HeatTier >= 2 ? 1.15f : 0.95f);
        BattleEffects.Kick(at, Heavy ? 1.7f : 1.0f);
    }
}

public sealed class ChainswordSawProjectile : HeldChain
{
    protected override bool Heavy => Projectile.ai[0] > 0;
    protected override float Angle => Projectile.velocity.ToRotation();

    public override void AI()
    {
        if (!Follow(true)) return;
        if (Main.myPlayer == Projectile.owner && !Main.mouseRight && !Pilot.controlUseTile)
        {
            Projectile.Kill();
            return;
        }

        var arsenal = Pilot.GetModPlayer<ArsenalState>();
        // Running the saw in open air warms the engine up to 45; biting enemies pushes it to Redline (100)
        arsenal.AddChainRev(Heavy ? 0.65f : 0.55f, 34, 45f);
        Projectile.localNPCHitCooldown = HeatTier >= 2 ? 4 : 5;

        if (!Main.dedServ)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 toothSpray = (-dir * 0.8f + perp * (Facing * 0.6f)).SafeNormalize(-dir);
            if (HeatTier >= 2 || Main.rand.NextBool(2))
                ArsenalFx.DirectionalSparks(Tip, toothSpray, DustID.Torch, HeatTier >= 2 ? 2 : 1, 3.6f, 0.45f, HeatTier >= 2 ? 1.1f : 0.9f);
            if (HeatTier >= 1)
                Lighting.AddLight(Tip, new Vector3(0.82f, 0.36f, 0.06f) * (0.4f + 0.3f * HeatTier) * BattleEffects.Flash);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (HeatTier >= 2)
        {
            modifiers.SourceDamage *= 1.14f;
            modifiers.ArmorPenetration += 4;
        }
    }
}

public sealed class GreatCleave : HeldChain
{
    private const float MaxCharge = 54f;
    public override string Texture => "Warhammer40kMod/Content/Projectiles/HeavySaw";
    protected override bool Heavy => true;
    protected override int HeatTier => Math.Max((int)Projectile.ai[2], base.HeatTier);

    private float Charge => Math.Clamp(Projectile.ai[0] / MaxCharge, 0f, 1f);
    private float Swing => Math.Clamp(Projectile.ai[1] / 21f, 0f, 1f);
    private float Sweep(float t) => Projectile.velocity.ToRotation() +
        Facing * Pilot.gravDir * MathHelper.Lerp(-1.95f - .6f * Charge, 1.32f, MathHelper.SmoothStep(0f, 1f, t));
    protected override float Angle => Sweep(Swing);

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 12;
    }

    public override bool? CanDamage() => Swing is > .09f and < .9f ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1f + Charge * 2.35f;
        modifiers.Knockback *= 1f + Charge;
        if (HeatTier >= 2)
            modifiers.ArmorPenetration += 5;
        modifiers.HitDirectionOverride = Facing;
    }

    public override void AI()
    {
        if (Projectile.ai[1] == 0f)
        {
            // Hot engine speeds up Eviscerator charge by up to 25% without breaking max multiplier cap
            float chargeRate = HeatTier >= 2 ? 1.25f : HeatTier == 1 ? 1.12f : 1.0f;
            if (Projectile.ai[0] < MaxCharge)
            {
                float prev = Projectile.ai[0];
                Projectile.ai[0] = Math.Min(MaxCharge, Projectile.ai[0] + chargeRate);
                if (prev < MaxCharge && Projectile.ai[0] >= MaxCharge)
                {
                    BattleEffects.Play("Ready", Arm, .7f);
                    BattleEffects.Burst(Arm, Color.Gold, 14, 4.2f);
                }
            }
            if (Main.myPlayer == Projectile.owner && !Pilot.controlUseItem)
            {
                Projectile.ai[1] = 1f;
                Projectile.netUpdate = true;
            }
        }
        else if (++Projectile.ai[1] > 21f)
        {
            Projectile.Kill();
            return;
        }

        if (!Follow(Projectile.ai[1] == 0f)) return;

        if (Projectile.ai[1] == 5f)
        {
            BattleEffects.Kick(Arm, 2.2f + Charge * 4.8f);
            BattleEffects.Play("Cleave", Arm, 0.82f, Charge >= 1f ? -0.1f : 0f);
        }

        if (!Main.dedServ)
        {
            if (Charge >= 1f || Swing > 0f)
            {
                Vector2 dir = Angle.ToRotationVector2();
                Vector2 tangent = dir.RotatedBy(Facing * Pilot.gravDir * MathHelper.PiOver2);
                ArsenalFx.DirectionalSparks(Tip, Swing > 0f ? tangent : -dir, DustID.Torch, Charge >= 1f ? 2 : 1, 4.2f, 0.5f, 1.2f);
            }
            Lighting.AddLight(Tip, new Vector3(.92f, .41f, .06f) * Charge * BattleEffects.Flash);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        base.OnHitNPC(target, hit, damageDone);
        Pilot.GetModPlayer<ArsenalState>().AddChainRev(14f, 54);
        if (Charge >= 0.9f)
        {
            Vector2 at = target.Hitbox.ClosestPointInRect(Projectile.Center);
            BattleEffects.Kick(at, 3.2f);
            ArsenalFx.DirectionalSparks(at, Projectile.velocity, DustID.GoldFlame, 6, 5.5f, 0.7f, 1.15f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (base.Colliding(projHitbox, targetHitbox) == true) return true;
        // Midpoint interpolation keeps small targets inside a fast swing.
        var dir = Sweep(Math.Max(0f, Swing - 1f / 42f)).ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dir * 16f, Arm + dir * Reach, 24f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Swing == 0f)
        {
            Vector2 c = Arm - Vector2.UnitY * (Pilot.gravDir * 36f);
            ArsenalFx.PixelBar(c, Charge, new Color(224, 92, 26), Color.LemonChiffon, Charge >= 1f, 20f);
        }
        else
        {
            float tail = Math.Max(0.03f, Swing - 0.30f);
            float fade = Swing <= 0.76f ? 1f : Math.Clamp(1f - (Swing - 0.76f) / 0.24f, 0f, 1f);
            Color outer = Charge >= 1f ? new Color(156, 22, 18) : new Color(132, 34, 24);
            Color mid = Charge >= 1f ? new Color(246, 128, 28) : new Color(216, 86, 28);
            Color core = Charge >= 1f ? new Color(255, 248, 192) : new Color(255, 204, 122);

            ArsenalFx.SlashRibbon(Arm, Reach - 8f, 10f + 8f * Charge, Sweep(tail), Sweep(Swing), outer, mid, core, 12, fade * 0.95f, serrated: true);
        }
        return base.PreDraw(ref lightColor);
    }
}
