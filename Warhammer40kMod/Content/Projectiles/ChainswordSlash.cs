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

/// <summary>
/// Driven 3-hit melee combo & Overrev Ripper Finisher for the Astartes Chainsword.
/// Uses the animated 4-frame ChainswordSawProjectile teeth sheet plus layered directional pixel ribbons.
/// </summary>
public sealed class ChainswordSlash : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/ChainswordSawProjectile";

    private int Step => (int)Projectile.ai[0];        // 0 = downward, 1 = rising rip, 2 = heavy finisher, 3 = ripper finisher
    private int HeatTier => (int)Projectile.ai[1];    // 0 = cold, 1 = hot, 2 = redline
    private float Duration => Math.Max(10f, Projectile.ai[2]);

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;
    private float Reach => Step >= 2 ? 75f : 67f;
    private bool IsReverse => Step == 1;
    private bool IsFinisher => Step >= 2;
    private bool IsRipper => Step == 3;

    private int _heatHits;

    public override void SetStaticDefaults() => Main.projFrames[Type] = 4;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 5;
    }

    public override bool ShouldUpdatePosition() => false;

    private float Progress => Math.Clamp(Projectile.localAI[0] / Duration, 0f, 1f);

    private float SweepEase(float t)
    {
        // 4-phase curve: brief windup -> explosive cleave -> crisp follow-through
        float windupEnd = IsFinisher ? 0.22f : 0.14f;
        float strikeEnd = 0.78f;

        if (t < windupEnd)
        {
            float w = t / windupEnd;
            return -0.09f * MathF.Sin(w * MathF.PI * 0.5f);
        }
        if (t < strikeEnd)
        {
            float s = (t - windupEnd) / (strikeEnd - windupEnd);
            // Fast mid-swing snap
            float eased = 1f - MathF.Pow(1f - s, 2.4f);
            return MathHelper.Lerp(-0.09f, 1.0f, eased);
        }
        float f = (t - strikeEnd) / (1f - strikeEnd);
        return 1.0f + 0.06f * MathF.Sin(f * MathF.PI * 0.5f);
    }

    private float AngleAt(float progress)
    {
        float baseAngle = Projectile.velocity.ToRotation();
        float dirSign = Facing * Pilot.gravDir;
        float e = SweepEase(Math.Clamp(progress, 0f, 1f));

        float startOff, endOff;
        if (IsReverse)
        {
            startOff = 1.38f;
            endOff = -1.62f;
        }
        else if (IsFinisher)
        {
            startOff = -2.28f;
            endOff = 1.48f;
        }
        else
        {
            startOff = -1.82f;
            endOff = 1.18f;
        }

        return baseAngle + dirSign * MathHelper.Lerp(startOff, endOff, e);
    }

    private float CurrentAngle => AngleAt(Progress);

    public override bool? CanDamage()
    {
        float p = Progress;
        float windupEnd = IsFinisher ? 0.20f : 0.12f;
        return p >= windupEnd && p <= 0.80f ? null : false;
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed || p.HeldItem.type != ModContent.ItemType<Chainsword>())
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        float prog = Progress;

        // Trigger directional audio & spark ignition at start of active swing
        if (Projectile.localAI[1] == 0f && prog >= (IsFinisher ? 0.18f : 0.10f))
        {
            Projectile.localAI[1] = 1f;
            float pitch = IsRipper ? 0.16f : IsFinisher ? -0.10f : IsReverse ? 0.14f : 0.02f;
            BattleEffects.Play(IsFinisher ? "Cleave" : "Saw", Arm, IsFinisher ? 0.66f : 0.44f, pitch, 3);
            if (IsRipper)
            {
                BattleEffects.Play("Saw", Arm, 0.52f, 0.25f, 2);
                BattleEffects.Kick(Arm, 3.0f);
                ArsenalFx.DirectionalSparks(Arm + Projectile.velocity * 24f, Projectile.velocity, DustID.Torch, 10, 6.2f, 0.7f, 1.25f);
            }
            else if (IsFinisher)
            {
                BattleEffects.Kick(Arm, 2.0f);
            }
        }

        if (Projectile.localAI[0] > Duration)
        {
            Projectile.Kill();
            return;
        }

        float angle = CurrentAngle;
        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);

        Vector2 bladeDir = angle.ToRotationVector2();
        Projectile.Center = Arm + bladeDir * (Reach * 0.56f);
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        // Faster teeth RPM at higher engine heat
        uint frameStep = HeatTier == 2 || IsRipper ? 1u : HeatTier == 1 ? 2u : 3u;
        Projectile.frame = (int)((Main.GameUpdateCount / frameStep) % 4);

        // Directional sparks from blade tip & motor exhaust during active cleave
        if (!Main.dedServ && prog is >= 0.16f and <= 0.78f)
        {
            Vector2 tip = Arm + bladeDir * Reach;
            Vector2 tangent = bladeDir.RotatedBy(Facing * Pilot.gravDir * (IsReverse ? -MathHelper.PiOver2 : MathHelper.PiOver2));
            if (HeatTier >= 1 || IsFinisher || Main.rand.NextBool(2))
            {
                int dustType = IsRipper || HeatTier == 2 ? DustID.Torch : DustID.Iron;
                ArsenalFx.DirectionalSparks(tip, tangent, dustType, IsFinisher ? 2 : 1, 3.8f, 0.45f, IsFinisher ? 1.1f : 0.9f);
            }
            if (HeatTier >= 1 || IsRipper)
            {
                float flash = BattleEffects.Flash;
                Lighting.AddLight(tip, (IsRipper ? 0.95f : 0.65f) * flash, 0.34f * flash, 0.06f * flash);
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float prog = Progress;
        float aNow = AngleAt(prog);
        Vector2 dNow = aNow.ToRotationVector2();
        float width = IsFinisher ? 24f : 18f;
        if (Targeting.Hits(targetHitbox, Arm + dNow * 14f, Arm + dNow * Reach, width))
            return true;

        // Midpoint interpolation prevents tunneling past small enemies on fast slashes
        float aMid = AngleAt(Math.Max(0f, prog - 0.07f));
        Vector2 dMid = aMid.ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dMid * 14f, Arm + dMid * Reach, width);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsFinisher || HeatTier >= 2)
            modifiers.ArmorPenetration += IsRipper ? 7 : 4;
        modifiers.HitDirectionOverride = Facing;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), IsFinisher ? 300 : 240);

        if (_heatHits < 2)
        {
            _heatHits++;
            Pilot.GetModPlayer<ArsenalState>().AddChainRev(IsRipper ? 8f : IsFinisher ? 12f : 14f, 48);
        }

        Vector2 impact = target.Hitbox.ClosestPointInRect(Projectile.Center);
        Vector2 bladeDir = CurrentAngle.ToRotationVector2();
        Vector2 tangent = bladeDir.RotatedBy(Facing * Pilot.gravDir * (IsReverse ? -MathHelper.PiOver2 : MathHelper.PiOver2));

        ArsenalFx.DirectionalSparks(impact, tangent, DustID.Blood, IsFinisher ? 8 : 5, 5.4f, 0.65f, 1.15f, true);
        ArsenalFx.DirectionalSparks(impact, -bladeDir + tangent * 0.5f, DustID.Torch, IsFinisher || HeatTier >= 1 ? 6 : 3, 4.8f, 0.55f, 1.05f);
        BattleEffects.Kick(impact, IsRipper ? 2.6f : IsFinisher ? 2.1f : 1.1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float prog = Progress;
        float windupEnd = IsFinisher ? 0.20f : 0.12f;

        // Layered directional slash ribbon (visible during cleave and crisp fade on follow-through)
        if (prog >= windupEnd)
        {
            float fade = prog <= 0.72f ? 1f : Math.Clamp(1f - (prog - 0.72f) / 0.28f, 0f, 1f);
            float trailSpan = IsFinisher ? 0.34f : 0.26f;
            float tailProg = Math.Max(windupEnd, prog - trailSpan);
            float headAngle = AngleAt(Math.Min(0.84f, prog));
            float tailAngle = AngleAt(tailProg);

            Color outer, mid, core;
            if (IsRipper || HeatTier == 2)
            {
                outer = new Color(168, 34, 18);
                mid = new Color(242, 118, 28);
                core = new Color(255, 246, 184);
            }
            else if (HeatTier == 1)
            {
                outer = new Color(118, 56, 22);
                mid = new Color(224, 152, 48);
                core = new Color(255, 232, 156);
            }
            else
            {
                outer = new Color(30, 48, 92);
                mid = new Color(138, 178, 218);
                core = new Color(236, 248, 255);
            }

            float ribbonRadius = Reach - 10f;
            float ribbonThickness = IsRipper ? 14f : IsFinisher ? 11f : 8f;
            ArsenalFx.SlashRibbon(Arm, ribbonRadius, ribbonThickness, tailAngle, headAngle, outer, mid, core, 10, fade * 0.92f, serrated: true);
        }

        // Draw spinning chainsword sprite
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Rectangle src = tex.Frame(1, 4, 0, Projectile.frame);
        float angle = CurrentAngle;
        Vector2 bladeDir = angle.ToRotationVector2();
        bool flipTeeth = (Facing < 0) ^ IsReverse;
        SpriteEffects fx = flipTeeth ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Color bladeTint = Color.Lerp(lightColor, HeatTier == 2 || IsRipper ? new Color(255, 212, 168) : Color.White, 0.22f);
        Vector2 gripPos = Arm + bladeDir * 10f;
        Main.EntitySpriteDraw(
            tex,
            gripPos - Main.screenPosition,
            src,
            bladeTint,
            angle,
            new Vector2(10f, src.Height * 0.5f),
            IsFinisher ? 1.08f : 1.0f,
            fx
        );

        // Hot teeth trim line when overrevved
        if (HeatTier >= 2 || IsRipper)
        {
            Vector2 perp = new(-bladeDir.Y, bladeDir.X);
            float toothSide = flipTeeth ? -1f : 1f;
            Vector2 edgeStart = gripPos + bladeDir * 12f + perp * (6f * toothSide);
            Vector2 edgeEnd = gripPos + bladeDir * (Reach - 14f) + perp * (6f * toothSide);
            ArsenalFx.PixelLine(edgeStart, edgeEnd, new Color(255, 162, 48) * (0.75f * BattleEffects.Flash), 2f);
        }

        // Compact engine heat gauge for the local player when warm
        if (Projectile.owner == Main.myPlayer)
        {
            var arsenal = Pilot.GetModPlayer<ArsenalState>();
            if (arsenal.ChainRev >= 10f)
            {
                Vector2 barPos = Arm + Vector2.UnitY * (Pilot.gravDir * 34f);
                ArsenalFx.PixelBar(barPos, arsenal.ChainRev / ArsenalState.MaxChainRev,
                    new Color(230, 146, 40), new Color(255, 86, 36), arsenal.ChainHeatTier == 2, 16f);
            }
        }

        return false;
    }
}
