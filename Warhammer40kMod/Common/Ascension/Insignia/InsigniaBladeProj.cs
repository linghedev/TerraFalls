using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Buffs;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Unified SP/MP melee action projectile for all Insignia blade, polearm, hammer, claw, whip, and lunge attacks.
/// ai[0] = factionId * 10 + variant (0: cleave, 1: counter/thrust, 2: finisher, 3: alt dash/slam/lunge)
/// ai[1] = duration in ticks
/// ai[2] = stack/power/aspect scalar
/// </summary>
public sealed class InsigniaBladeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/PowerSword";

    private int FactionId => (int)Projectile.ai[0] / 10;
    private int Variant => (int)Projectile.ai[0] % 10;
    private float Duration => Math.Max(9f, Projectile.ai[1]);
    private InsigniaSpec Spec => InsigniaCatalog.Get(FactionId);

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;
    private float Progress => Math.Clamp(Projectile.localAI[0] / Duration, 0f, 1f);

    private bool IsWhip => FactionId == 30;
    private bool IsThrust => (FactionId == 15 && Variant is 0 or 3) || (FactionId == 25 && Variant == 1) || (FactionId == 32 && Variant == 3);
    private bool IsSpinCyclone => FactionId == 12 && Variant == 3;
    private bool IsSharkBite => FactionId == 23 && Variant == 3;
    private bool IsShadowCorridor => FactionId == 8 && Variant == 3;

    private float Reach => FactionId switch
    {
        30 => 168f, // Bio-whip extended reach
        1 or 11 or 19 or 25 or 31 => 116f, // Polearms / glaives / halberds / scythe
        18 or 21 or 29 => 110f, // Greatswords
        3 or 7 or 2 or 23 => 102f, // Heavy hammers / axes
        8 or 12 or 15 => 88f, // Claws / dual axes / talon
        _ => 98f
    };

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (IsShadowCorridor)
            return Progress is >= 0.05f and <= 0.85f ? null : false;
        if (IsSpinCyclone)
            return null;
        return Progress is >= 0.14f and <= 0.82f ? null : false;
    }

    private float SwingAngleAt(float p)
    {
        float aim = Projectile.velocity.ToRotation();
        if (IsThrust || IsWhip || IsSharkBite || IsShadowCorridor)
            return aim;
        if (IsSpinCyclone)
            return aim + Facing * Pilot.gravDir * (p * MathHelper.TwoPi * 1.65f);

        float sign = Facing * Pilot.gravDir;
        bool reverse = Variant == 1;
        float startOff = reverse ? 1.65f : -1.95f;
        float endOff = reverse ? -1.55f : 1.45f;
        float eased = p < 0.14f
            ? -0.06f * MathF.Sin(p / 0.14f * MathHelper.PiOver2)
            : 1f - MathF.Pow(1f - Math.Clamp((p - 0.14f) / 0.68f, 0f, 1f), 2.5f);
        return aim + sign * MathHelper.Lerp(startOff, endOff, eased);
    }

    private float ThrustOffsetAt(float p)
    {
        if (p < 0.16f) return MathHelper.Lerp(0f, -12f, p / 0.16f);
        if (p < 0.56f)
        {
            float s = (p - 0.16f) / 0.40f;
            return MathHelper.Lerp(-12f, 42f, 1f - MathF.Pow(1f - s, 2.5f));
        }
        float r = (p - 0.56f) / 0.44f;
        return MathHelper.Lerp(42f, 0f, r * r);
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.localAI[0] == 0f)
        {
            var s = Spec;
            Projectile.DamageType = s.DamageClass;
            Projectile.ArmorPenetration = s.ArmorPen;
            if (IsSpinCyclone)
                Projectile.localNPCHitCooldown = 7;
            if (IsShadowCorridor)
                Projectile.ownerHitCheck = false;
        }

        Projectile.localAI[0]++;
        float prog = Progress;

        if (Projectile.localAI[1] == 0f && prog >= 0.12f)
        {
            Projectile.localAI[1] = 1f;
            var s = Spec;
            BattleEffects.Play(Variant == 3 ? s.AltSound : s.CastSound, Arm, 0.56f, s.Pitch + (Variant == 1 ? 0.08f : 0f), 3);

            // Salamanders LMB splashes molten slag embers mid-swing
            if (FactionId == 7 && Variant < 3 && Projectile.owner == Main.myPlayer)
            {
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
                int boltType = ModContent.ProjectileType<InsigniaBoltProj>();
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector2 v = dir.RotatedBy(i * 0.24f) * 10.5f + new Vector2(0f, -2.5f);
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Arm + dir * 40f, v, boltType,
                        Math.Max(1, (int)(Projectile.damage * 0.34f)), 2f, Projectile.owner, 70, 0f, 0f);
                }
            }
        }

        // Blood Angels Dive Meteor Shockwave at impact/completion
        if (FactionId == 4 && Variant == 3 && Projectile.localAI[1] == 1f && prog >= 0.72f)
        {
            Projectile.localAI[1] = 2f;
            BattleEffects.Play("Landing", p.Center, 0.68f, -0.05f, 2);
            BattleEffects.Kick(p.Center, 3.4f);
            if (!Main.dedServ)
                BattleEffects.Burst(p.Center, Spec.Accent, 14, 5.5f);
        }

        if (Projectile.localAI[0] > Duration)
        {
            Projectile.Kill();
            return;
        }

        float angle = SwingAngleAt(prog);
        Vector2 dirVec = angle.ToRotationVector2();
        float ext = IsThrust ? ThrustOffsetAt(prog) : 0f;

        if (!IsShadowCorridor)
        {
            p.ChangeDir(Facing);
            p.heldProj = Projectile.whoAmI;
            p.SetDummyItemTime(2);
            p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
            p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);
            Projectile.Center = Arm + dirVec * (Reach * 0.5f + ext * 0.45f);
        }

        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        if (!Main.dedServ && prog is >= 0.16f and <= 0.78f && Main.rand.NextBool(BattleEffects.Reduced ? 5 : 2))
        {
            var s = Spec;
            Vector2 tip = IsShadowCorridor ? Projectile.Center : Arm + dirVec * (Reach + ext * 0.5f);
            Lighting.AddLight(tip, s.Accent.R / 255f * 0.65f, s.Accent.G / 255f * 0.65f, s.Accent.B / 255f * 0.65f);
            ArsenalFx.DirectionalSparks(tip, dirVec, s.AccentDust, 1, 3.4f, 0.6f, 0.95f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float prog = Progress;

        if (IsShadowCorridor)
        {
            Vector2 d = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            return Targeting.Hits(targetHitbox, Projectile.Center - d * 115f, Projectile.Center + d * 115f, 44f);
        }

        if (IsSpinCyclone || (FactionId == 4 && Variant == 3 && prog >= 0.65f))
        {
            float rad = IsSpinCyclone ? 94f : 124f;
            return targetHitbox.ClosestPointInRect(Arm).DistanceSQ(Arm) <= rad * rad;
        }

        if (IsWhip)
        {
            Vector2 d = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
            float whipLen = Reach * MathF.Sin(prog * MathHelper.Pi);
            return Targeting.Hits(targetHitbox, Arm + d * 14f, Arm + d * whipLen, 26f);
        }

        if (IsThrust || IsSharkBite)
        {
            Vector2 d = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
            float ext = IsThrust ? ThrustOffsetAt(prog) : MathF.Sin(prog * MathHelper.Pi) * 32f;
            return Targeting.Hits(targetHitbox, Arm + d * 14f, Arm + d * (Reach + ext), IsSharkBite ? 42f : 28f);
        }

        float aNow = SwingAngleAt(prog);
        Vector2 dNow = aNow.ToRotationVector2();
        float width = FactionId is 3 or 7 or 18 or 21 or 29 ? 28f : 22f;
        if (Targeting.Hits(targetHitbox, Arm + dNow * 16f, Arm + dNow * Reach, width))
            return true;

        float aPrev = SwingAngleAt(Math.Max(0f, prog - 0.09f));
        Vector2 dPrev = aPrev.ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dPrev * 16f, Arm + dPrev * Reach, width);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.HitDirectionOverride = Facing;
        var g = target.GetGlobalNPC<InsigniaGlobalNpc>();

        switch (FactionId)
        {
            case 7: // Salamanders anvil shatter vs Magma Branded targets
                if (g.MagmaBrandTicks > 0)
                {
                    modifiers.SourceDamage *= 1.35f;
                    g.MagmaBrandTicks = 0;
                }
                break;

            case 8: // Raven Guard backstab guaranteed crit after Shadowstep
                if (Projectile.ai[2] > 0f && Variant < 3)
                    modifiers.SetCrit();
                break;

            case 15: // Sons of Horus Speartip execution vs <40% HP
                if (Variant == 3 && target.life <= target.lifeMax * 0.4f)
                    modifiers.SourceDamage *= 1.38f;
                break;

            case 19: // Grey Knights anti-Chaos/Daemon/Boss
                if (DoctrineTargetFilter.IsChaosDaemonOrBoss(target))
                    modifiers.SourceDamage *= 1.25f;
                break;

            case 23: // Carcharodons shark-jaw execute below 35% HP
                if (Variant == 3 && target.life <= target.lifeMax * 0.35f)
                    modifiers.SourceDamage *= 1.42f;
                break;

            case 31: // Tomb Dynasty hyperphase armor ignore
                modifiers.ArmorPenetration += 24;
                break;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player p = Pilot;
        var st = p.GetModPlayer<InsigniaPlayer>();
        var g = target.GetGlobalNPC<InsigniaGlobalNpc>();
        var s = Spec;

        switch (FactionId)
        {
            case 2: // Space Wolves: build Hunt Howl stacks & Frostburn2
                target.AddBuff(BuffID.Frostburn2, 240);
                if (Projectile.owner == Main.myPlayer)
                    st.AddStack(1, 3, 360);
                break;

            case 4: // Blood Angels: aerial hang-time on midair strike
                if (Projectile.owner == Main.myPlayer && MathF.Abs(p.velocity.Y) > 0.1f && p.velocity.Y > -4f)
                    p.velocity.Y = -4.2f * p.gravDir;
                target.AddBuff(BuffID.OnFire3, 180);
                break;

            case 7: // Salamanders Hellfire
                target.AddBuff(BuffID.OnFire3, 240);
                break;

            case 8: // Raven Guard bleed
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 180);
                break;

            case 11: // Night Lords: Terror Bleed + chain blue lightning across up to 3 nearby foes if Terror-marked!
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 180);
                if (g.TerrorMarkTicks > 0 && Projectile.owner == Main.myPlayer)
                {
                    g.TerrorMarkTicks = 0;
                    ChainTerrorLightning(target, Math.Max(1, (int)(Projectile.damage * 0.52f)));
                }
                break;

            case 12: // World Eaters: Blood Frenzy stacks (faster when wounded)
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 210);
                if (Projectile.owner == Main.myPlayer && Variant < 3)
                {
                    int gain = p.statLife <= p.statLifeMax2 * 0.6f ? 2 : 1;
                    st.AddStack(gain, 5, 300);
                }
                break;

            case 18: // Black Templars holy fire
                target.AddBuff(BuffID.OnFire3, 180);
                break;

            case 21: // Black Legion warp burn
                target.AddBuff(BuffID.ShadowFlame, 240);
                break;

            case 23: // Carcharodons bleed + Ambush execute cooldown refund
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 240);
                if (Variant == 3 && Projectile.owner == Main.myPlayer && target.life <= target.lifeMax * 0.35f)
                    st.DashCooldown = Math.Min(st.DashCooldown, 55);
                break;

            case 29: // Chaos Four-Aspect debuff
            {
                int aspect = (int)Projectile.ai[2] % 4;
                if (aspect == 0) target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 200);
                else if (aspect == 1) target.AddBuff(BuffID.CursedInferno, 200);
                else if (aspect == 2) target.AddBuff(BuffID.ShadowFlame, 200);
                else target.AddBuff(BuffID.Ichor, 200);
                break;
            }

            case 30: // Hive Synapse Prey tag + Venom
                g.SynapseTagTicks = 240;
                target.AddBuff(BuffID.Venom, 180);
                p.MinionAttackTargetNPC = target.whoAmI;
                break;
        }

        if (!Main.dedServ)
        {
            Vector2 at = target.Hitbox.ClosestPointInRect(Projectile.Center);
            ArsenalFx.DirectionalSparks(at, Projectile.velocity, s.AccentDust, Variant == 3 ? 10 : 6, 5.2f, 0.7f, 1.1f);
            BattleEffects.Kick(at, Variant == 3 ? 2.8f : 1.5f);
        }
    }

    private void ChainTerrorLightning(NPC sourceNpc, int arcDamage)
    {
        int beamType = ModContent.ProjectileType<InsigniaBeamProj>();
        int chained = 0;
        Vector2 origin = sourceNpc.Center;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == sourceNpc.whoAmI || !InsigniaTarget.CanTarget(npc)) continue;
            float dist = origin.Distance(npc.Center);
            if (dist > 340f || dist < 8f) continue;
            Vector2 d = (npc.Center - origin) / dist;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), origin, d, beamType, arcDamage, 2f, Projectile.owner, 110, dist, 0f);
            chained++;
            if (chained >= 3) break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        var s = Spec;
        float prog = Progress;
        float angle = SwingAngleAt(prog);
        Vector2 dir = angle.ToRotationVector2();
        float flash = BattleEffects.Flash;

        // 1. Specialized action VFX per silhouette / action type
        if (IsShadowCorridor)
        {
            float alpha = MathF.Sin(prog * MathHelper.Pi);
            Vector2 d = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 perp = new(-d.Y, d.X);
            for (int k = -1; k <= 1; k++)
            {
                Vector2 off = perp * (k * 14f);
                InsigniaArt.DrawTriBeam(Projectile.Center - d * 110f + off, Projectile.Center + d * 110f + off,
                    s.Shadow, s.Accent, InsigniaArt.CoreWhite, k == 0 ? 6f : 4f, alpha * 0.92f);
            }
            return false;
        }

        if (IsWhip)
        {
            Vector2 d = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
            Vector2 perp = new(-d.Y, d.X);
            float extend = MathF.Sin(prog * MathHelper.Pi);
            int segs = 10;
            Vector2 prev = Arm + d * 12f;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                float wave = MathF.Sin(t * MathHelper.Pi * 2f - prog * 9f) * 14f * (1f - t * 0.4f) * extend;
                Vector2 next = Arm + d * (12f + (Reach - 12f) * extend * t) + perp * (wave * Facing);
                ArsenalFx.PixelLine(prev, next, InsigniaArt.InkDark, 8f);
                ArsenalFx.PixelLine(prev, next, (i % 2 == 0 ? s.Primary : s.Secondary), 4f);
                if (i >= segs - 2)
                    ArsenalFx.PixelLine(prev, next, s.Accent * flash, 2f);
                prev = next;
            }
            InsigniaArt.DrawDiamond(prev, 10f * extend, s.Primary, s.Accent, InsigniaArt.CoreWhite, extend);
            return false;
        }

        if (IsSharkBite)
        {
            float alpha = MathF.Sin(prog * MathHelper.Pi);
            Vector2 d = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
            Vector2 perp = new(-d.Y, d.X);
            float clamp = MathHelper.Lerp(26f, 4f, prog);
            Vector2 jawCenter = Arm + d * 64f;
            for (int jaw = -1; jaw <= 1; jaw += 2)
            {
                Vector2 a = jawCenter - d * 28f + perp * (jaw * (clamp + 12f));
                Vector2 b = jawCenter + d * 36f + perp * (jaw * clamp);
                ArsenalFx.PixelLine(a, b, InsigniaArt.InkDark * alpha, 12f);
                ArsenalFx.PixelLine(a, b, s.Secondary * alpha, 8f);
                ArsenalFx.PixelLine(a, b, s.Accent * (alpha * flash), 4f);
            }
        }
        else if (IsThrust)
        {
            if (prog is >= 0.16f and <= 0.78f)
            {
                float alpha = MathF.Sin(Math.Clamp((prog - 0.16f) / 0.62f, 0f, 1f) * MathHelper.Pi);
                float ext = ThrustOffsetAt(prog);
                Vector2 basePt = Arm + dir * (28f + ext * 0.4f);
                Vector2 tip = Arm + dir * (Reach + ext);
                InsigniaArt.DrawTriBeam(basePt, tip, s.Primary, s.Accent, InsigniaArt.CoreWhite, 8f, alpha * 0.92f);
            }
        }
        else if (prog >= 0.12f)
        {
            float fade = prog <= 0.72f ? 1f : Math.Clamp(1f - (prog - 0.72f) / 0.28f, 0f, 1f);
            float tailP = Math.Max(0.12f, prog - (IsSpinCyclone ? 0.22f : 0.30f));
            bool serrated = FactionId is 11 or 12 or 23 or 32;
            Color mid = FactionId == 29 ? ChaosAspectColor((int)Projectile.ai[2]) : s.Accent;
            ArsenalFx.SlashRibbon(Arm, Reach - 10f, Variant >= 2 ? 15f : 11f,
                SwingAngleAt(tailP), SwingAngleAt(Math.Min(0.86f, prog)),
                s.Shadow, mid, InsigniaArt.CoreWhite, 10, fade * 0.94f, serrated);
        }

        // Blood Angels meteor slam ring
        if (FactionId == 4 && Variant == 3 && prog >= 0.65f)
        {
            float rProg = (prog - 0.65f) / 0.35f;
            ArsenalFx.ShockRing(Arm, 36f + rProg * 96f, s.Primary, s.Accent, 6f * (1f - rProg * 0.5f), 18, 1f - rProg * 0.7f);
        }

        // 2. Crisp 2x2 pixel weapon silhouette moving with the swing!
        float extDraw = IsThrust ? ThrustOffsetAt(prog) : 0f;
        Vector2 weaponPos = Arm + dir * (34f + extDraw * 0.85f);
        InsigniaArt.DrawWorldSilhouette(FactionId, weaponPos, angle, 1.06f, Facing < 0, lightColor, 0.55f);
        return false;
    }

    internal static Color ChaosAspectColor(int aspect) => (aspect % 4) switch
    {
        0 => new Color(255, 68, 62),   // Blood
        1 => new Color(148, 234, 88),  // Plague
        2 => new Color(96, 238, 255),  // Change
        _ => new Color(255, 114, 218)  // Excess
    };
}
