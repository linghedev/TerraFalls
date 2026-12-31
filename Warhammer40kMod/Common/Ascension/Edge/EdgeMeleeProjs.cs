using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Buffs;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Primary authored melee swing / thrust / whirl / delayed-snap / overhead controller for SealWeapon34..45.
/// ai[0] = weaponId (34..45) + motion (0..7) * 100 + (empowered ? 10000 : 0)
/// ai[1] = duration in ticks
/// ai[2] = combo beat or bonus parameter
/// </summary>
public sealed class EdgeSwingProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private int Packed => (int)Projectile.ai[0];
    private EdgeWeaponId WeaponId => (EdgeWeaponId)(Packed % 100);
    private EdgeSwingMotion Motion => (EdgeSwingMotion)((Packed / 100) % 100);
    private bool Empowered => Packed >= 10000;
    private float Duration => Math.Max(9f, Projectile.ai[1]);
    private int Beat => (int)Projectile.ai[2];

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;
    private float Progress => Math.Clamp(Projectile.localAI[0] / Duration, 0f, 1f);

    private bool _midTriggered;
    private bool _airHoverTriggered;

    private float Reach => WeaponId switch
    {
        EdgeWeaponId.TrenchDirk => Motion == EdgeSwingMotion.Thrust ? 62f : 48f,
        EdgeWeaponId.BreacherMaul => 76f,
        EdgeWeaponId.SabreBuckler => Empowered ? 94f : 74f,
        EdgeWeaponId.PikeHalberd => Motion == EdgeSwingMotion.Thrust ? 124f : 108f,
        EdgeWeaponId.HookCleaver => Empowered ? 90f : 78f,
        EdgeWeaponId.WingGlaives => !EdgeUtil.IsGrounded(Pilot) ? 88f : 74f,
        EdgeWeaponId.AegisLance => Empowered ? 122f : 102f,
        EdgeWeaponId.PhaseScythe => 108f,
        EdgeWeaponId.TempestNaginata => 112f,
        EdgeWeaponId.SunAnvil => 122f,
        EdgeWeaponId.VoidExecutioner => 126f,
        _ => 76f
    };

    public static float PackAi0(EdgeWeaponId id, EdgeSwingMotion motion, bool empowered) =>
        (int)id + (int)motion * 100 + (empowered ? 10000 : 0);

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

    private float EaseCurve(float t)
    {
        switch (Motion)
        {
            case EdgeSwingMotion.DelayedSnap:
                // Telegraphed slow scythe windup -> sudden razor-fast phase snap -> crisp settle
                if (t < 0.36f) return -0.14f * MathF.Sin(t / 0.36f * MathHelper.PiOver2);
                if (t < 0.70f)
                {
                    float s = (t - 0.36f) / 0.34f;
                    return MathHelper.Lerp(-0.14f, 1.0f, 1f - MathF.Pow(1f - s, 3.2f));
                }
                return 1f + 0.05f * MathF.Sin((t - 0.70f) / 0.30f * MathHelper.PiOver2);

            case EdgeSwingMotion.HeavyOverhead:
                // Deliberate zenith hold telegraph -> brutal crushing drop
                if (t < 0.30f) return -0.12f * MathF.Sin(t / 0.30f * MathHelper.PiOver2);
                if (t < 0.74f)
                {
                    float s = (t - 0.30f) / 0.44f;
                    float accel = s * s * (2.4f - 1.4f * s);
                    return MathHelper.Lerp(-0.12f, 1.0f, Math.Clamp(accel, 0f, 1f));
                }
                return 1f - 0.06f * MathF.Sin((t - 0.74f) / 0.26f * MathHelper.PiOver2);

            case EdgeSwingMotion.TwinWhirl:
                return Math.Clamp(t * 1.06f, 0f, 1f);

            default:
                float windup = Motion is EdgeSwingMotion.WideCleave or EdgeSwingMotion.CrossFang ? 0.18f : 0.13f;
                float strike = 0.78f;
                if (t < windup) return -0.09f * MathF.Sin(t / windup * MathHelper.PiOver2);
                if (t < strike)
                {
                    float s = (t - windup) / (strike - windup);
                    return MathHelper.Lerp(-0.09f, 1f, 1f - MathF.Pow(1f - s, 2.5f));
                }
                return 1f + 0.05f * MathF.Sin((t - strike) / (1f - strike) * MathHelper.PiOver2);
        }
    }

    private float SwingAngleAt(float p)
    {
        float aim = Projectile.velocity.ToRotation();
        if (Motion == EdgeSwingMotion.Thrust)
            return aim;

        float dirSign = Facing * Pilot.gravDir;
        float e = EaseCurve(Math.Clamp(p, 0f, 1f));

        (float startOff, float endOff) = Motion switch
        {
            EdgeSwingMotion.UpSlash => (1.52f, -1.78f),
            EdgeSwingMotion.HeavyOverhead => (-2.42f, 1.18f),
            EdgeSwingMotion.WideCleave => (-2.28f, 1.68f),
            EdgeSwingMotion.TwinWhirl => (Beat % 2 == 0 ? -2.95f : 2.95f, Beat % 2 == 0 ? 2.95f : -2.95f),
            EdgeSwingMotion.DelayedSnap => (-2.36f, 1.62f),
            EdgeSwingMotion.CrossFang => (Beat % 2 == 0 ? -2.35f : 1.95f, Beat % 2 == 0 ? 1.78f : -2.05f),
            _ => (-1.88f, 1.32f)
        };

        return aim + dirSign * MathHelper.Lerp(startOff, endOff, e);
    }

    private float ThrustExtendAt(float p)
    {
        float maxExt = WeaponId == EdgeWeaponId.TrenchDirk ? 24f : 44f;
        if (p < 0.16f) return MathHelper.Lerp(0f, -12f, p / 0.16f);
        if (p < 0.56f)
        {
            float s = (p - 0.16f) / 0.40f;
            return MathHelper.Lerp(-12f, maxExt, 1f - MathF.Pow(1f - s, 2.7f));
        }
        float r = (p - 0.56f) / 0.44f;
        return MathHelper.Lerp(maxExt, 0f, r * r);
    }

    public override bool? CanDamage()
    {
        float p = Progress;
        return Motion switch
        {
            EdgeSwingMotion.DelayedSnap => p is >= 0.36f and <= 0.78f ? null : false,
            EdgeSwingMotion.HeavyOverhead => p is >= 0.30f and <= 0.80f ? null : false,
            EdgeSwingMotion.Thrust => p is >= 0.18f and <= 0.72f ? null : false,
            _ => p is >= 0.14f and <= 0.80f ? null : false
        };
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed ||
            p.HeldItem?.ModItem is not EdgeWeaponBase held || held.WeaponId != WeaponId)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        float prog = Progress;
        float activeStart = Motion == EdgeSwingMotion.DelayedSnap ? 0.36f : Motion == EdgeSwingMotion.HeavyOverhead ? 0.28f : 0.14f;

        // Telegraphed zenith glint before delayed/heavy strike
        if (!Main.dedServ && (Motion == EdgeSwingMotion.DelayedSnap || Motion == EdgeSwingMotion.HeavyOverhead) &&
            Projectile.localAI[0] == MathF.Round(Duration * (activeStart * 0.65f)))
        {
            BattleEffects.Play("Lock", Arm, 0.36f, 0.32f, 2);
        }

        // Main swing audio cue
        if (Projectile.localAI[1] == 0f && prog >= activeStart)
        {
            Projectile.localAI[1] = 1f;
            PlaySwingAudio();
        }

        // Mid-swing signature technique triggers
        if (!_midTriggered && prog >= (Motion == EdgeSwingMotion.HeavyOverhead ? 0.58f : 0.46f))
        {
            _midTriggered = true;
            TriggerMidSwingEvent(p);
        }

        if (Projectile.localAI[0] > Duration)
        {
            Projectile.Kill();
            return;
        }

        float angle = SwingAngleAt(prog);
        Vector2 dir = angle.ToRotationVector2();
        float ext = Motion == EdgeSwingMotion.Thrust ? ThrustExtendAt(prog) : 0f;

        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);
        if (WeaponId is EdgeWeaponId.BreacherMaul or EdgeWeaponId.SunAnvil or EdgeWeaponId.VoidExecutioner or EdgeWeaponId.PikeHalberd)
            p.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, angle - MathHelper.PiOver2);

        Projectile.Center = Arm + dir * (Reach * 0.52f + ext * 0.5f);
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        if (!Main.dedServ && prog >= activeStart && prog <= 0.80f)
        {
            Vector2 tip = Arm + dir * (Motion == EdgeSwingMotion.Thrust ? Reach - 22f + ext : Reach);
            Color acc = EdgeArt.WeaponAccent(WeaponId);
            float f = BattleEffects.Flash * 0.65f;
            Lighting.AddLight(tip, acc.R / 255f * f, acc.G / 255f * f, acc.B / 255f * f);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 5 : 2))
                ArsenalFx.DirectionalSparks(tip, dir, GetWeaponDust(), 1, 3.2f, 0.55f, Empowered ? 1.05f : 0.85f);
        }
    }

    private void PlaySwingAudio()
    {
        if (Main.dedServ) return;
        switch (WeaponId)
        {
            case EdgeWeaponId.TrenchDirk:
                BattleEffects.Play("Rush", Arm, 0.44f, 0.34f, 3);
                break;
            case EdgeWeaponId.BreacherMaul:
                BattleEffects.Play("Hammer", Arm, 0.56f, -0.14f, 2);
                break;
            case EdgeWeaponId.SabreBuckler:
                BattleEffects.Play("Cleave", Arm, Empowered ? 0.68f : 0.48f, Empowered ? 0.28f : 0.16f, 3);
                break;
            case EdgeWeaponId.PikeHalberd:
                BattleEffects.Play(Motion == EdgeSwingMotion.Thrust ? "Rush" : "Cleave", Arm, 0.54f, -0.02f, 3);
                break;
            case EdgeWeaponId.HookCleaver:
                BattleEffects.Play("Saw", Arm, Empowered ? 0.66f : 0.48f, -0.08f, 3);
                break;
            case EdgeWeaponId.WingGlaives:
                BattleEffects.Play("Wave", Arm, 0.50f, 0.24f, 3);
                break;
            case EdgeWeaponId.AegisLance:
                BattleEffects.Play("Rush", Arm, Empowered ? 0.68f : 0.52f, -0.10f, 3);
                break;
            case EdgeWeaponId.PhaseScythe:
                BattleEffects.Play("Gauss", Arm, 0.54f, 0.18f, 3);
                break;
            case EdgeWeaponId.TempestNaginata:
                BattleEffects.Play(Beat == 3 ? "Split" : "Cleave", Arm, 0.58f, 0.14f, 3);
                break;
            case EdgeWeaponId.SunAnvil:
                BattleEffects.Play(Motion == EdgeSwingMotion.HeavyOverhead ? "Hammer" : "Cleave", Arm, 0.72f, -0.22f, 3);
                break;
            case EdgeWeaponId.VoidExecutioner:
                BattleEffects.Play(Empowered || Beat == 2 ? "Rift" : "Cleave", Arm, 0.70f, -0.06f, 3);
                break;
        }
    }

    private void TriggerMidSwingEvent(Player p)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        Vector2 aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
        var src = Projectile.GetSource_FromThis();

        if (WeaponId == EdgeWeaponId.PhaseScythe && Motion == EdgeSwingMotion.DelayedSnap)
        {
            // Spawn delayed emerald Phase Echo slash 14 ticks later along the same arc
            Projectile.NewProjectile(src, Arm, aimDir, ModContent.ProjectileType<EdgePhaseRingProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.62f)), Projectile.knockBack * 0.5f, Projectile.owner, 0f, Facing, Reach);
        }
        else if (WeaponId == EdgeWeaponId.TempestNaginata && Beat == 3)
        {
            // Beat-4 Lightning Piercer bolt
            Projectile.NewProjectile(src, Arm + aimDir * 52f, aimDir * 19f, ModContent.ProjectileType<EdgeTempestBoltProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.85f)), Projectile.knockBack * 0.6f, Projectile.owner, 0f, 0f);
        }
        else if (WeaponId == EdgeWeaponId.SunAnvil && Motion == EdgeSwingMotion.HeavyOverhead)
        {
            // Overhead Anvil Splitter erupts a Solar Geyser on ground impact
            Vector2 slamTarget = EdgeUtil.FindGroundPoint(Arm + aimDir * 88f, 120);
            EdgeUtil.SpawnImpact(src, slamTarget, -Vector2.UnitY,
                (int)(Projectile.damage * (Empowered ? 1.05f : 0.78f)), Projectile.knockBack * 1.1f,
                Projectile.owner, EdgeImpactStyle.SolarGeyser, Empowered ? 1.35f : 1.05f);
            BattleEffects.Play("Hammer", slamTarget, 0.78f, -0.18f, 2);
            BattleEffects.Kick(slamTarget, Empowered ? 5.2f : 3.8f);
        }
        else if (WeaponId == EdgeWeaponId.VoidExecutioner && (Beat == 2 || Empowered))
        {
            // Sovereign Cleave launches a piercing Void Rift Crescent wave
            Projectile.NewProjectile(src, Arm + aimDir * 54f, aimDir * 16.5f, ModContent.ProjectileType<EdgeVoidRiftProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.82f)), Projectile.knockBack * 0.75f, Projectile.owner, 0f, Empowered ? 1f : 0f);
        }
        else if (WeaponId == EdgeWeaponId.AegisLance && Empowered)
        {
            // Supercharged Aegis Counter-Charge shock-cone
            EdgeUtil.SpawnImpact(src, Arm + aimDir * 68f, aimDir,
                (int)(Projectile.damage * 0.85f), Projectile.knockBack * 1.25f,
                Projectile.owner, EdgeImpactStyle.AegisCone, 1.35f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float prog = Progress;
        if (Motion == EdgeSwingMotion.Thrust)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
            float ext = ThrustExtendAt(prog);
            float width = WeaponId == EdgeWeaponId.TrenchDirk ? 20f : 28f;
            return Targeting.Hits(targetHitbox, Arm + dir * 12f, Arm + dir * (Reach - 22f + ext), width);
        }

        float w = WeaponId is EdgeWeaponId.SunAnvil or EdgeWeaponId.VoidExecutioner ? 34f
            : WeaponId is EdgeWeaponId.TrenchDirk ? 18f : 26f;

        Vector2 dNow = SwingAngleAt(prog).ToRotationVector2();
        if (Targeting.Hits(targetHitbox, Arm + dNow * 14f, Arm + dNow * Reach, w))
            return true;

        Vector2 dPrev = SwingAngleAt(Math.Max(0f, prog - 0.08f)).ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dPrev * 14f, Arm + dPrev * Reach, w);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.HitDirectionOverride = Facing;

        switch (WeaponId)
        {
            case EdgeWeaponId.TrenchDirk:
                if (Motion == EdgeSwingMotion.Thrust && target.HasBuff(ModContent.BuffType<EdgeExposedBuff>()))
                {
                    modifiers.SourceDamage *= 1.60f;
                    modifiers.SetCrit();
                    modifiers.ArmorPenetration += 10;
                }
                break;

            case EdgeWeaponId.SabreBuckler:
                if (Empowered)
                {
                    modifiers.SourceDamage *= 1.65f;
                    modifiers.ArmorPenetration += 15;
                    modifiers.SetCrit();
                }
                break;

            case EdgeWeaponId.PikeHalberd:
                float dist = Arm.Distance(target.Center);
                if (dist >= Reach * 0.62f)
                {
                    // Outer Tip Sweetspot!
                    modifiers.SourceDamage *= 1.45f;
                    modifiers.ArmorPenetration += 10;
                }
                break;

            case EdgeWeaponId.HookCleaver:
                if (Empowered)
                {
                    modifiers.SourceDamage *= 1.48f;
                    modifiers.ArmorPenetration += 12;
                }
                break;

            case EdgeWeaponId.WingGlaives:
                if (!EdgeUtil.IsGrounded(Pilot))
                    modifiers.SourceDamage *= 1.18f;
                break;

            case EdgeWeaponId.AegisLance:
                float fwdSpeed = Math.Max(0f, Vector2.Dot(Pilot.velocity, Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing)));
                modifiers.SourceDamage *= 1f + Math.Min(0.35f, fwdSpeed * 0.035f);
                if (Empowered) modifiers.ArmorPenetration += 16;
                break;

            case EdgeWeaponId.SunAnvil:
                if (Motion == EdgeSwingMotion.HeavyOverhead)
                    modifiers.ArmorPenetration += 16;
                break;

            case EdgeWeaponId.VoidExecutioner:
                if (Empowered || target.HasBuff(ModContent.BuffType<EdgeDoomBuff>()))
                    modifiers.ArmorPenetration += 24;
                break;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Vector2 at = target.Hitbox.ClosestPointInRect(Projectile.Center);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
        EdgePlayer ep = Pilot.GetModPlayer<EdgePlayer>();
        var src = Projectile.GetSource_FromThis();

        switch (WeaponId)
        {
            case EdgeWeaponId.TrenchDirk:
                if (Motion == EdgeSwingMotion.Thrust && target.HasBuff(ModContent.BuffType<EdgeExposedBuff>()))
                {
                    int buffIdx = target.FindBuffIndex(ModContent.BuffType<EdgeExposedBuff>());
                    if (buffIdx >= 0) target.DelBuff(buffIdx);
                    EdgeUtil.SpawnImpact(src, at, dir, (int)(Projectile.damage * 0.65f), 4f, Projectile.owner, EdgeImpactStyle.ExposedSlash, 1.1f);
                    BattleEffects.Play("Strike", at, 0.56f, 0.34f, 2);
                    BattleEffects.Kick(at, 2.2f);
                }
                break;

            case EdgeWeaponId.SabreBuckler:
                if (Empowered)
                {
                    EdgeUtil.SpawnImpact(src, at, dir, (int)(Projectile.damage * 0.45f), 5f, Projectile.owner, EdgeImpactStyle.RiposteCross, 1.15f);
                    BattleEffects.Kick(at, 2.8f);
                }
                break;

            case EdgeWeaponId.PikeHalberd:
                if (Arm.Distance(target.Center) >= Reach * 0.62f && EdgeUtil.IsValidCombatTarget(target))
                {
                    ep.AddPikeMomentum(1);
                    if (!Main.dedServ)
                    {
                        BattleEffects.Play("Strike", at, 0.48f, 0.22f, 2);
                        ArsenalFx.DirectionalSparks(at, dir, DustID.Blood, 8, 5.2f, 0.5f, 1.1f);
                    }
                }
                break;

            case EdgeWeaponId.HookCleaver:
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 300);
                if (Empowered)
                {
                    EdgeUtil.SpawnImpact(src, at, dir, (int)(Projectile.damage * 0.72f), 6.5f, Projectile.owner, EdgeImpactStyle.HookRupture, 1.18f);
                    BattleEffects.Play("Cleave", at, 0.66f, -0.14f, 2);
                    BattleEffects.Kick(at, 3.2f);
                }
                break;

            case EdgeWeaponId.WingGlaives:
                if (!_airHoverTriggered && !EdgeUtil.IsGrounded(Pilot) && ep.AirHoverUsed < 3 && EdgeUtil.IsValidCombatTarget(target))
                {
                    _airHoverTriggered = true;
                    ep.AirHoverUsed++;
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Pilot.velocity.Y = Math.Min(Pilot.velocity.Y, -5.6f);
                        ep.PlungeGraceTicks = Math.Max(ep.PlungeGraceTicks, 30);
                    }
                    if (!Main.dedServ)
                        ArsenalFx.DirectionalSparks(Pilot.Bottom, Vector2.UnitY, DustID.IceTorch, 6, 3.4f, 0.9f, 0.95f);
                }
                break;

            case EdgeWeaponId.SunAnvil:
                target.AddBuff(ModContent.BuffType<EdgeSunderBuff>(), 240);
                target.AddBuff(BuffID.OnFire3, 240);
                if (Beat == 0 && !target.boss && target.knockBackResist > 0f)
                    target.velocity.Y = Math.Min(target.velocity.Y, -4.5f * target.knockBackResist);
                break;

            case EdgeWeaponId.VoidExecutioner:
                bool wasDoomed = target.HasBuff(ModContent.BuffType<EdgeDoomBuff>());
                target.AddBuff(ModContent.BuffType<EdgeDoomBuff>(), 300);
                if (wasDoomed && (Beat == 2 || Empowered))
                {
                    EdgeUtil.SpawnImpact(src, at, dir, (int)(Projectile.damage * 0.75f), 6f, Projectile.owner, EdgeImpactStyle.VoidVerdict, 1.25f);
                    BattleEffects.Kick(at, 3.8f);
                }
                break;
        }

        if (!Main.dedServ)
        {
            ArsenalFx.DirectionalSparks(at, dir, GetWeaponDust(), Empowered ? 9 : 5, 4.8f, 0.65f, 1.05f);
            BattleEffects.Kick(at, Empowered ? 2.4f : 1.2f);
        }
    }

    private int GetWeaponDust() => WeaponId switch
    {
        EdgeWeaponId.TrenchDirk => DustID.GoldFlame,
        EdgeWeaponId.BreacherMaul => DustID.Torch,
        EdgeWeaponId.SabreBuckler => DustID.Electric,
        EdgeWeaponId.PikeHalberd => DustID.Blood,
        EdgeWeaponId.HookCleaver => DustID.Torch,
        EdgeWeaponId.WingGlaives => DustID.IceTorch,
        EdgeWeaponId.AegisLance => DustID.GoldFlame,
        EdgeWeaponId.PhaseScythe => DustID.CursedTorch,
        EdgeWeaponId.TempestNaginata => DustID.PurpleTorch,
        EdgeWeaponId.SunAnvil => DustID.GoldFlame,
        EdgeWeaponId.VoidExecutioner => DustID.Shadowflame,
        _ => DustID.Iron
    };

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        float prog = Progress;
        float angle = SwingAngleAt(prog);
        Vector2 dir = angle.ToRotationVector2();
        float ext = Motion == EdgeSwingMotion.Thrust ? ThrustExtendAt(prog) : 0f;
        EdgeArt.Palette pal = EdgeArt.GetPalette(WeaponId);

        // 1. Telegraphed windup gleam for DelayedSnap / HeavyOverhead
        float activeStart = Motion == EdgeSwingMotion.DelayedSnap ? 0.36f : Motion == EdgeSwingMotion.HeavyOverhead ? 0.28f : 0.14f;
        if ((Motion == EdgeSwingMotion.DelayedSnap || Motion == EdgeSwingMotion.HeavyOverhead) && prog < activeStart)
        {
            float charge = prog / activeStart;
            Vector2 glint = Arm + dir * (Reach * 0.85f);
            float sz = 10f + 12f * charge;
            ArsenalFx.PixelRect(glint, sz, 4f, angle, pal.Core * (0.85f * BattleEffects.Flash));
            ArsenalFx.PixelRect(glint, 4f, sz, angle, pal.Accent * (0.90f * BattleEffects.Flash));
        }

        // 2. Believable 3-tier directional slash ribbon or thrust spear-cone
        if (Motion == EdgeSwingMotion.Thrust)
        {
            if (prog is >= 0.18f and <= 0.74f)
            {
                float alpha = MathF.Sin(Math.Clamp((prog - 0.18f) / 0.56f, 0f, 1f) * MathHelper.Pi);
                Vector2 p0 = Arm + dir * (24f + ext * 0.35f);
                Vector2 p1 = Arm + dir * (Reach - 14f + ext);
                ArsenalFx.PixelLine(p0, p1, EdgeArt.InkDark * (0.85f * alpha), 14f);
                ArsenalFx.PixelLine(p0, p1, pal.Dark * (0.9f * alpha), 10f);
                ArsenalFx.PixelLine(p0 + dir * 10f, p1, pal.Accent * (alpha * (0.75f + 0.25f * BattleEffects.Flash)), 6f);
                ArsenalFx.PixelLine(p0 + dir * 18f, p1 + dir * 4f, pal.Core * (alpha * BattleEffects.Flash), 2f);
            }
        }
        else if (prog >= activeStart)
        {
            float fade = prog <= 0.74f ? 1f : Math.Clamp(1f - (prog - 0.74f) / 0.26f, 0f, 1f);
            float span = Motion == EdgeSwingMotion.TwinWhirl ? 0.42f : Empowered ? 0.36f : 0.28f;
            float tailProg = Math.Max(activeStart, prog - span);
            float thick = WeaponId is EdgeWeaponId.SunAnvil or EdgeWeaponId.VoidExecutioner ? 16f
                : WeaponId == EdgeWeaponId.TrenchDirk ? 8f : Empowered ? 14f : 11f;

            ArsenalFx.SlashRibbon(Arm, Reach - 10f, thick,
                SwingAngleAt(tailProg), SwingAngleAt(Math.Min(0.84f, prog)),
                EdgeArt.InkDark, pal.Accent, pal.Core, 10, fade * 0.94f,
                serrated: WeaponId is EdgeWeaponId.HookCleaver or EdgeWeaponId.TrenchDirk);
        }

        // 3. Draw bespoke 2x2 weapon silhouette at exact grip & swing angle
        Vector2 grip = Arm + dir * (8f + ext);
        float scale = Empowered ? 1.10f : 1.0f;
        EdgeArt.DrawWeaponWorld(WeaponId, grip, angle, Facing, lightColor, scale, Empowered);

        // Twin off-hand mirror wing-blade for Valkyrie Wing-Glaives during TwinWhirl
        if (WeaponId == EdgeWeaponId.WingGlaives && Motion == EdgeSwingMotion.TwinWhirl)
            EdgeArt.DrawWeaponWorld(WeaponId, Arm - dir * 8f, angle + MathHelper.Pi, -Facing, lightColor, 0.92f, Empowered, 0.88f);

        return false;
    }
}

/// <summary>
/// Hold-to-charge overhead smash (SealWeapon35 Breacher Maul) and Hold-to-Iai Stance (SealWeapon43 Tempest Naginata).
/// ai[0]: weaponId (35 or 43)
/// ai[1]: charge ticks
/// ai[2]: 0 = charging/holding, > 0 = releasing/smashing timer
/// </summary>
public sealed class EdgeChargeProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private EdgeWeaponId WeaponId => (EdgeWeaponId)(int)Projectile.ai[0];
    private bool IsMaul => WeaponId == EdgeWeaponId.BreacherMaul;
    private float MaxCharge => IsMaul ? 42f : 34f;
    private float Charge => Math.Clamp(Projectile.ai[1] / MaxCharge, 0f, 1f);
    private bool IsReleasing => Projectile.ai[2] > 0f;
    private float ReleaseProg => IsReleasing ? Math.Clamp(Projectile.ai[2] / (IsMaul ? 20f : 14f), 0f, 1f) : 0f;

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;

    private bool _impactFired;
    private bool _chimePlayed;
    private bool _perfectIai;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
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

    private float CurrentAngle()
    {
        float baseAim = Facing >= 0 ? 0f : MathHelper.Pi;
        float dirSign = Facing * Pilot.gravDir;

        if (IsMaul)
        {
            if (!IsReleasing)
                return baseAim + dirSign * MathHelper.Lerp(-1.85f, -2.48f, Charge);

            float p = ReleaseProg;
            float start = MathHelper.Lerp(-1.85f, -2.48f, Charge);
            if (p <= 0.45f)
            {
                float s = p / 0.45f;
                return baseAim + dirSign * MathHelper.Lerp(start, 0.92f, s * s);
            }
            return baseAim + dirSign * (0.92f - 0.12f * MathF.Sin((p - 0.45f) / 0.55f * MathHelper.PiOver2));
        }

        // Naginata Iai crouch-draw -> horizontal flash slash
        if (!IsReleasing)
            return baseAim + dirSign * MathHelper.Lerp(1.65f, 2.05f, Charge);
        return baseAim + dirSign * MathHelper.Lerp(2.05f, -1.65f, 1f - MathF.Pow(1f - ReleaseProg, 3f));
    }

    public override bool? CanDamage() => IsMaul && IsReleasing && Projectile.ai[2] is >= 2f and <= 12f ? null : false;

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed ||
            p.HeldItem?.ModItem is not EdgeWeaponBase w || w.WeaponId != WeaponId)
        {
            Projectile.Kill();
            return;
        }

        EdgePlayer ep = p.GetModPlayer<EdgePlayer>();

        // Instant full-charge slam for Breacher Maul if Kinetic Guard Counter is primed!
        if (IsMaul && Projectile.localAI[0] == 0f && ep.HasKineticReady)
        {
            ep.KineticChargeTicks = 0;
            Projectile.ai[1] = MaxCharge;
            Projectile.ai[2] = 1f;
            Projectile.netUpdate = true;
        }
        Projectile.localAI[0]++;

        if (!IsReleasing)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                int aimDir = Main.MouseWorld.X >= Arm.X ? 1 : -1;
                if (aimDir != Facing)
                {
                    Projectile.velocity = Vector2.UnitX * aimDir;
                    Projectile.netUpdate = true;
                }
            }

            if (Projectile.ai[1] < MaxCharge)
                Projectile.ai[1]++;

            // Naginata Iai Stance opens precision Tempest Iai parry window & chimes at ticks 14..24
            if (!IsMaul)
            {
                if (Projectile.ai[1] == 4f && ep.GuardCooldown == 0)
                    ep.StartGuard(EdgeGuardKind.TempestIai, 20, Facing);

                if (Projectile.ai[1] >= 14f && Projectile.ai[1] <= 24f)
                {
                    ep.IaiChimeTicks = 2;
                    if (!_chimePlayed)
                    {
                        _chimePlayed = true;
                        BattleEffects.Play("Ready", Arm, 0.56f, 0.28f, 2);
                        if (!Main.dedServ)
                            ImpactRipples.Emit(Arm, 24f, EdgeArt.InkDark, EdgeArt.AccentVolt, 2f, 12, 0.9f);
                    }
                }
                // If TempestIai parried a hit during stance, end charge cleanly (FreeDodge already fired the counter!)
                if (Projectile.ai[1] > 5f && !ep.IsGuarding && ep.GuardCooldown > 0 && Projectile.ai[1] < 24f)
                {
                    Projectile.Kill();
                    return;
                }
            }
            else if (!_chimePlayed && Projectile.ai[1] >= MaxCharge)
            {
                _chimePlayed = true;
                BattleEffects.Play("Ready", Arm, 0.62f, -0.06f, 2);
                BattleEffects.Burst(Arm + CurrentAngle().ToRotationVector2() * 58f, EdgeArt.AccentOrange, 10, 4.2f);
            }

            bool heldInput = IsMaul ? p.controlUseItem : (Main.mouseRight || p.controlUseTile);
            if (Projectile.owner == Main.myPlayer && (!heldInput || (!IsMaul && Projectile.ai[1] >= MaxCharge)))
            {
                _perfectIai = !IsMaul && Projectile.ai[1] is >= 14f and <= 24f;
                if (!IsMaul && ep.GuardKind == EdgeGuardKind.TempestIai)
                    ep.ClearGuard(cooldownTicks: 34, whiffTicks: 0);
                Projectile.ai[2] = 1f;
                Projectile.netUpdate = true;
            }
        }
        else
        {
            Projectile.ai[2]++;
            int tick = (int)Projectile.ai[2];

            if (!_impactFired && tick >= (IsMaul ? 7 : 3))
            {
                _impactFired = true;
                FireReleaseEffect(p);
            }

            if (tick > (IsMaul ? 20 : 14))
            {
                Projectile.Kill();
                return;
            }
        }

        float angle = CurrentAngle();
        Vector2 dir = angle.ToRotationVector2();
        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);
        p.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, angle - MathHelper.PiOver2);

        Projectile.Center = Arm + dir * 44f;
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;
    }

    private void FireReleaseEffect(Player p)
    {
        if (IsMaul)
        {
            Vector2 probe = new(Arm.X + Facing * 54f, Arm.Y + 8f);
            Vector2 slam = EdgeUtil.FindGroundPoint(probe, 110);
            BattleEffects.Play("Hammer", slam, 0.68f + 0.20f * Charge, -0.10f - 0.10f * Charge, 2);
            BattleEffects.Kick(slam, 3.0f + 3.4f * Charge);

            if (Projectile.owner == Main.myPlayer)
            {
                int dmg = Math.Max(1, (int)(Projectile.damage * (0.65f + 0.95f * Charge)));
                EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), slam, Vector2.UnitX * Facing,
                    dmg, Projectile.knockBack * (0.9f + 0.5f * Charge), Projectile.owner,
                    EdgeImpactStyle.BreacherCrater, 0.85f + 0.55f * Charge);
            }
        }
        else
        {
            // Tempest Naginata Iai Flash-Draw release!
            Vector2 aimDir = Projectile.owner == Main.myPlayer
                ? (Main.MouseWorld - Arm).SafeNormalize(Vector2.UnitX * Facing)
                : Vector2.UnitX * Facing;

            BattleEffects.Play(_perfectIai ? "Split" : "Cleave", Arm, 0.72f, _perfectIai ? 0.22f : 0.08f, 2);
            BattleEffects.Kick(Arm, _perfectIai ? 4.0f : 2.4f);

            if (Projectile.owner == Main.myPlayer)
            {
                float mult = _perfectIai ? 1.75f : 1.10f;
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Arm,
                    aimDir * 16f,
                    ModContent.ProjectileType<EdgeTempestBoltProj>(),
                    Math.Max(1, (int)(Projectile.damage * mult)),
                    Projectile.knockBack * 0.9f,
                    Projectile.owner,
                    _perfectIai ? 2f : 1f,
                    0f
                );
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 dir = CurrentAngle().ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dir * 16f, Arm + dir * 78f, 30f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1f + Charge * 1.15f;
        modifiers.ArmorPenetration += (int)(12f * Charge);
        modifiers.HitDirectionOverride = Facing;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsMaul && Charge >= 0.75f)
            target.AddBuff(ModContent.BuffType<EdgeSunderBuff>(), 210);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float angle = CurrentAngle();
        Vector2 dir = angle.ToRotationVector2();
        EdgeArt.Palette pal = EdgeArt.GetPalette(WeaponId);

        if (!IsReleasing && Projectile.owner == Main.myPlayer)
        {
            Vector2 barPos = Arm - Vector2.UnitY * (Pilot.gravDir * 38f);
            bool sweet = IsMaul ? Charge >= 0.98f : Projectile.ai[1] is >= 14f and <= 24f;
            ArsenalFx.PixelBar(barPos, Charge, pal.Accent, pal.Core, sweet, 20f);
        }

        if (!IsReleasing && !IsMaul && Projectile.ai[1] is >= 14f and <= 24f)
        {
            // Bright violet conductor ring chime telegraph!
            Vector2 ringPos = Arm + dir * 46f;
            ArsenalFx.ShockRing(ringPos, 18f, EdgeArt.InkDark, pal.Core, 2f, 10, 0.95f);
        }

        if (IsReleasing)
        {
            float fade = 1f - ReleaseProg * 0.85f;
            ArsenalFx.SlashRibbon(Arm, IsMaul ? 68f : 96f, IsMaul ? 14f + 8f * Charge : 12f,
                angle - Facing * 1.15f, angle, EdgeArt.InkDark, pal.Accent, pal.Core, 10, fade);
        }

        EdgeArt.DrawWeaponWorld(WeaponId, Arm + dir * 6f, angle, Facing, lightColor, 1f + 0.08f * Charge,
            IsMaul ? Charge >= 0.95f : Projectile.ai[1] is >= 14f and <= 24f);
        return false;
    }
}

/// <summary>
/// Visible held Guard / Parry / Bulwark / Void Mirror stance projectile.
/// ai[0]: weaponId, ai[1]: EdgeGuardKind, ai[2]: holdMode (0 = fixed precision parry, 1 = hold RMB bulwark)
/// </summary>
public sealed class EdgeGuardProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private EdgeWeaponId WeaponId => (EdgeWeaponId)(int)Projectile.ai[0];
    private EdgeGuardKind Kind => (EdgeGuardKind)(int)Projectile.ai[1];
    private bool IsHoldGuard => Projectile.ai[2] > 0.5f;

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;

    private int MaxDuration => Kind switch
    {
        EdgeGuardKind.BucklerParry => 16,
        EdgeGuardKind.VoidMirror => 18,
        EdgeGuardKind.BreacherBrace => 48,
        EdgeGuardKind.SolarGuard => 45,
        EdgeGuardKind.AegisBulwark => 180,
        _ => 24
    };

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed ||
            p.HeldItem?.ModItem is not EdgeWeaponBase w || w.WeaponId != WeaponId)
        {
            Projectile.Kill();
            return;
        }

        EdgePlayer ep = p.GetModPlayer<EdgePlayer>();
        if (Projectile.localAI[0] == 0f)
        {
            ep.StartGuard(Kind, MaxDuration, Facing);
            if (!Main.dedServ)
                BattleEffects.Play("Lock", Arm, 0.50f, Kind == EdgeGuardKind.VoidMirror ? 0.24f : -0.06f, 2);
        }

        Projectile.localAI[0]++;

        // If FreeDodge or ModifyHurt consumed the guard, end cleanly!
        if (ep.GuardKind != Kind || ep.GuardTicks <= 0)
        {
            Projectile.Kill();
            return;
        }

        // Hold-guards can steer facing slightly and release on RMB up (or LMB Counter-Charge for Aegis!)
        if (IsHoldGuard && Projectile.owner == Main.myPlayer)
        {
            int aimDir = Main.MouseWorld.X >= Arm.X ? 1 : -1;
            if (aimDir != Facing)
            {
                Projectile.velocity = Vector2.UnitX * aimDir;
                ep.GuardFacing = aimDir;
                Projectile.netUpdate = true;
            }

            // Aegis Tower-Lance: pressing LMB while raising the shield immediately fires Aegis Counter-Charge!
            if (Kind == EdgeGuardKind.AegisBulwark && p.controlUseItem)
            {
                bool super = ep.HasAegisSupercharge;
                ep.AegisSuperchargeTicks = 0;
                ep.ClearGuard(cooldownTicks: 24);

                Vector2 dir = (Main.MouseWorld - Arm).SafeNormalize(Vector2.UnitX * Facing);
                ep.BeginStep(dir * (super ? 14.5f : 11.5f), super ? 8 : 6, fallThrough: false, fallGrace: 24);

                int dmg = Math.Max(1, (int)(EdgeUtil.MeleeDamage(p, 78) * (super ? 1.55f : 1.15f)));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Arm,
                    dir,
                    ModContent.ProjectileType<EdgeSwingProj>(),
                    dmg,
                    EdgeUtil.MeleeKnockback(p, 7.8f) * (super ? 1.45f : 1.15f),
                    Projectile.owner,
                    EdgeSwingProj.PackAi0(EdgeWeaponId.AegisLance, EdgeSwingMotion.Thrust, super),
                    16f,
                    0f
                );
                Projectile.Kill();
                return;
            }

            if (!(Main.mouseRight || p.controlUseTile) || Projectile.localAI[0] >= MaxDuration)
            {
                // Breacher Brace release delivers a crisp Breacher Ram shove!
                if (Kind == EdgeGuardKind.BreacherBrace && Projectile.localAI[0] >= 6f)
                {
                    int dmg = Math.Max(1, (int)(EdgeUtil.MeleeDamage(p, 32) * 0.72f));
                    EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), Arm + Vector2.UnitX * (Facing * 34f),
                        Vector2.UnitX * Facing, dmg, 9.5f, Projectile.owner, EdgeImpactStyle.BreacherCrater, 0.85f);
                    BattleEffects.Play("Hammer", Arm, 0.56f, 0.14f, 2);
                }
                ep.ClearGuard(cooldownTicks: 20);
                Projectile.Kill();
                return;
            }
        }
        else if (Projectile.localAI[0] >= MaxDuration)
        {
            Projectile.Kill();
            return;
        }

        // Deflect small hostile projectiles in front during Buckler Parry, Aegis Bulwark, and Void Mirror
        if (Kind is EdgeGuardKind.BucklerParry or EdgeGuardKind.AegisBulwark or EdgeGuardKind.VoidMirror)
        {
            EdgeUtil.DeflectHostileProjectiles(p, Arm + Vector2.UnitX * (Facing * 18f), Vector2.UnitX * Facing,
                Kind == EdgeGuardKind.AegisBulwark ? 54f : 48f, 0.15f, EdgeUtil.MeleeDamage(p, 36));
        }

        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        float guardAngle = Facing >= 0 ? -0.35f : MathHelper.Pi + 0.35f;
        if (Kind == EdgeGuardKind.SolarGuard)
            guardAngle = Facing >= 0 ? 1.32f : MathHelper.Pi - 1.32f;
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, guardAngle - MathHelper.PiOver2);

        Projectile.Center = Arm + Vector2.UnitX * (Facing * 20f);
        Projectile.rotation = guardAngle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        EdgeArt.Palette pal = EdgeArt.GetPalette(WeaponId);
        float flash = BattleEffects.Flash;
        Vector2 shieldPos = Arm + new Vector2(Facing * 24f, 0f);

        // Draw weapon in braced guard pose
        float poseAngle = Kind switch
        {
            EdgeGuardKind.SolarGuard => Facing >= 0 ? 1.38f : MathHelper.Pi - 1.38f,
            EdgeGuardKind.AegisBulwark => Facing >= 0 ? 0f : MathHelper.Pi,
            _ => Facing >= 0 ? -0.95f : MathHelper.Pi + 0.95f
        };
        EdgeArt.DrawWeaponWorld(WeaponId, Arm + Vector2.UnitX * (Facing * 6f), poseAngle, Facing, lightColor, 1.04f, empowered: true);

        // Crisp 2x2 pixel telegraphed guard arc / ward barrier
        float baseAng = Facing >= 0 ? 0f : MathHelper.Pi;
        float arcRadius = Kind == EdgeGuardKind.AegisBulwark ? 34f : 28f;
        ArsenalFx.SlashRibbon(Arm, arcRadius, Kind == EdgeGuardKind.AegisBulwark ? 10f : 6f,
            baseAng - 0.95f, baseAng + 0.95f, EdgeArt.InkDark, pal.Accent, pal.Core, 6, 0.88f * flash);

        if (Kind == EdgeGuardKind.AegisBulwark)
        {
            // Sanctified gold tower cross glyph in front of shield
            ArsenalFx.PixelRect(shieldPos, 6f, 24f, 0f, EdgeArt.InkDark);
            ArsenalFx.PixelRect(shieldPos, 16f, 6f, 0f, EdgeArt.InkDark);
            ArsenalFx.PixelRect(shieldPos, 2f, 20f, 0f, pal.Core * flash);
            ArsenalFx.PixelRect(shieldPos, 12f, 2f, 0f, pal.Accent * flash);
        }
        else if (Kind == EdgeGuardKind.VoidMirror)
        {
            ArsenalFx.ShockRing(shieldPos, 16f, EdgeArt.InkDark, pal.Accent, 2f, 8, 0.90f * flash);
        }

        return false;
    }
}

/// <summary>
/// Aerial diving plunge attack for SealWeapon37 (Pike-Halberd) and SealWeapon44 (Sun-Anvil Meteor Drop).
/// ai[0]: weaponId (37 or 44), ai[1]: empowerment / momentum (0..3)
/// </summary>
public sealed class EdgePlungeProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private EdgeWeaponId WeaponId => (EdgeWeaponId)(int)Projectile.ai[0];
    private float PowerBonus => Projectile.ai[1];
    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;

    private bool _landed;

    public override void SetDefaults()
    {
        Projectile.width = 46;
        Projectile.height = 46;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed ||
            p.HeldItem?.ModItem is not EdgeWeaponBase w || w.WeaponId != WeaponId)
        {
            Projectile.Kill();
            return;
        }

        EdgePlayer ep = p.GetModPlayer<EdgePlayer>();
        ep.PlungeGraceTicks = Math.Max(ep.PlungeGraceTicks, 24);
        Projectile.localAI[0]++;

        Vector2 diveDir = Projectile.velocity.SafeNormalize(new Vector2(Facing * 0.45f, 0.89f));
        if (diveDir.Y < 0.45f)
            diveDir = new Vector2(Facing * 0.55f, 0.84f).SafeNormalize(Vector2.UnitY);

        if (Projectile.owner == Main.myPlayer && !_landed)
        {
            float diveSpeed = WeaponId == EdgeWeaponId.SunAnvil ? 15.0f : 14.2f;
            Vector2 safe = EdgeUtil.SafeVelocity(p, diveDir * diveSpeed, fallThrough: false);
            p.velocity = safe;
            p.fallStart = (int)(p.position.Y / 16f);

            bool touchedGround = Projectile.localAI[0] >= 5f && (EdgeUtil.IsGrounded(p, 8) || safe.Y < diveSpeed * 0.25f);
            if (touchedGround || Projectile.localAI[0] >= 34f)
            {
                _landed = true;
                TriggerPlungeImpact(p, diveDir);
                Projectile.Kill();
                return;
            }
        }

        float angle = diveDir.ToRotation();
        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);

        Projectile.Center = Arm + diveDir * 44f;
        Projectile.rotation = angle;
        Projectile.timeLeft = 2;

        if (!Main.dedServ && Projectile.localAI[0] % 2 == 0)
        {
            int dust = WeaponId == EdgeWeaponId.SunAnvil ? DustID.GoldFlame : DustID.Blood;
            ArsenalFx.DirectionalSparks(Arm + diveDir * 64f, -diveDir, dust, 2, 3.6f, 0.5f, 1.05f);
        }
    }

    private void TriggerPlungeImpact(Player p, Vector2 diveDir)
    {
        Vector2 ground = EdgeUtil.FindGroundPoint(p.Bottom + Vector2.UnitX * (Facing * 18f), 48);
        var src = Projectile.GetSource_FromThis();

        if (WeaponId == EdgeWeaponId.PikeHalberd)
        {
            float pwr = 1.0f + PowerBonus * 0.28f;
            int dmg = Math.Max(1, (int)(Projectile.damage * (1.15f + PowerBonus * 0.25f)));
            EdgeUtil.SpawnImpact(src, ground, Vector2.UnitX * Facing, dmg, Projectile.knockBack * 1.25f,
                Projectile.owner, EdgeImpactStyle.PlungeShock, pwr);
            BattleEffects.Play("Landing", ground, 0.72f, -0.05f, 2);
            BattleEffects.Kick(ground, 3.2f + PowerBonus * 0.9f);
        }
        else
        {
            // Sun-Anvil Meteor Anvil Drop!
            int dmg = Math.Max(1, (int)(Projectile.damage * 1.65f));
            EdgeUtil.SpawnImpact(src, ground, -Vector2.UnitY, dmg, Projectile.knockBack * 1.45f,
                Projectile.owner, EdgeImpactStyle.SolarGeyser, 1.50f);
            BattleEffects.Play("Hammer", ground, 0.82f, -0.18f, 2);
            BattleEffects.Play("Overload", ground, 0.58f, 0.08f, 2);
            BattleEffects.Kick(ground, 5.4f);
        }

        // Controlled athletic bounce-back on plunge touchdown
        p.velocity = new Vector2(-Facing * 2.8f, -3.6f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.rotation.ToRotationVector2();
        EdgeArt.Palette pal = EdgeArt.GetPalette(WeaponId);

        // Downward meteor dive streak
        ArsenalFx.PixelLine(Arm - dir * 16f, Arm + dir * 84f, EdgeArt.InkDark * 0.82f, 16f);
        ArsenalFx.PixelLine(Arm - dir * 10f, Arm + dir * 82f, pal.Accent * 0.90f, 10f);
        ArsenalFx.PixelLine(Arm, Arm + dir * 86f, pal.Core * BattleEffects.Flash, 4f);

        EdgeArt.DrawWeaponWorld(WeaponId, Arm + dir * 10f, Projectile.rotation, Facing, lightColor, 1.08f, empowered: true);
        return false;
    }
}

/// <summary>
/// Physics-driven orbital spin -> Meteor Whip-Slam -> RMB Thermic Vent Flail for SealWeapon42 (Furnace Chain-Flail).
/// ai[0]: 0 = orbital spin (hold LMB), 1 = outbound Meteor Whip-Slam, 2 = return, 3 = vented snap-return
/// ai[1]: spin angle / phase timer
/// ai[2]: heat snapshot (0..100)
/// </summary>
public sealed class EdgeFlailProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private int Phase => (int)Projectile.ai[0];
    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private float HeatRatio => Math.Clamp(Projectile.ai[2] / 100f, 0f, 1f);

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.ArmorPenetration = 16;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Phase != 1) return false;
        TriggerSlagBounce(Projectile.Center, -oldVelocity);
        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.ai[0] = 2f;
            Projectile.ai[1] = 0f;
            Projectile.tileCollide = false;
            Projectile.netUpdate = true;
        }
        return false;
    }

    public void TriggerThermicVent()
    {
        if (Phase == 3) return;
        float heat = Math.Max(Projectile.ai[2], Pilot.GetModPlayer<EdgePlayer>().FlailHeat);
        float power = 0.85f + (heat / 100f) * 0.95f;

        if (Projectile.owner == Main.myPlayer)
        {
            Pilot.GetModPlayer<EdgePlayer>().FlailHeat = 0f;
            int dmg = Math.Max(1, (int)(Projectile.damage * (0.95f + 0.95f * (heat / 100f))));
            EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), Projectile.Center, -Vector2.UnitY,
                dmg, Projectile.knockBack * 1.35f, Projectile.owner, EdgeImpactStyle.FurnaceSlag, power);

            Projectile.ai[0] = 3f;
            Projectile.ai[1] = 0f;
            Projectile.tileCollide = false;
            Projectile.netUpdate = true;
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Overload", Projectile.Center, 0.74f, -0.06f, 2);
            BattleEffects.Play("Hammer", Projectile.Center, 0.66f, 0.08f, 2);
            BattleEffects.Kick(Projectile.Center, 4.2f);
        }
    }

    private void TriggerSlagBounce(Vector2 at, Vector2 normal)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Hammer", at, 0.62f, 0.04f, 2);
            ArsenalFx.DirectionalSparks(at, normal, DustID.Torch, 10, 5.4f, 0.9f, 1.15f);
            BattleEffects.Kick(at, 2.8f + 2.0f * HeatRatio);
        }
        if (Projectile.owner == Main.myPlayer && HeatRatio >= 0.40f)
        {
            int dmg = Math.Max(1, (int)(Projectile.damage * (0.55f + 0.65f * HeatRatio)));
            EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), at, normal, dmg,
                Projectile.knockBack, Projectile.owner, EdgeImpactStyle.FurnaceSlag, 0.75f + 0.65f * HeatRatio);
        }
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed || p.DistanceSQ(Projectile.Center) > 1400f * 1400f ||
            p.HeldItem?.ModItem is not EdgeWeaponBase w || w.WeaponId != EdgeWeaponId.FurnaceFlail)
        {
            Projectile.Kill();
            return;
        }

        EdgePlayer ep = p.GetModPlayer<EdgePlayer>();
        Projectile.timeLeft = 10;
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);

        if (Phase == 0)
        {
            // Orbital spin around player, building furnace heat
            Projectile.tileCollide = false;
            ep.AddFlailHeat(1.45f, 48);
            Projectile.ai[2] = ep.FlailHeat;

            float rpm = 0.24f + 0.16f * HeatRatio;
            Projectile.ai[1] += rpm * p.direction;
            float orbitR = 54f + 10f * HeatRatio;
            Vector2 targetPos = Arm + Projectile.ai[1].ToRotationVector2() * orbitR;
            Projectile.velocity = targetPos - Projectile.Center;
            Projectile.Center = targetPos;
            Projectile.rotation += 0.34f * p.direction;

            if (!Main.dedServ && Main.GameUpdateCount % 12 == 0)
                BattleEffects.Play("Rush", Projectile.Center, 0.32f, -0.10f + 0.25f * HeatRatio, 2);

            if (Projectile.owner == Main.myPlayer && !p.controlUseItem)
            {
                // Launch Meteor Whip-Slam!
                Vector2 aim = (Main.MouseWorld - Arm).SafeNormalize(Vector2.UnitX * p.direction);
                p.ChangeDir(aim.X >= 0f ? 1 : -1);
                float launchSpeed = 20f + 6.5f * HeatRatio;
                Projectile.velocity = aim * launchSpeed;
                Projectile.ai[0] = 1f;
                Projectile.ai[1] = 0f;
                Projectile.tileCollide = true;
                Projectile.netUpdate = true;
                BattleEffects.Play("Cleave", Arm, 0.66f, -0.14f, 2);
            }
        }
        else if (Phase == 1)
        {
            // Outbound Meteor Whip-Slam
            Projectile.tileCollide = true;
            Projectile.ai[1]++;
            Projectile.rotation += 0.42f;
            Projectile.velocity.Y += 0.22f; // Believable heavy steel arc

            float maxReach = 340f + 110f * HeatRatio;
            if (Projectile.owner == Main.myPlayer && (Arm.Distance(Projectile.Center) >= maxReach || Projectile.ai[1] >= 22f))
            {
                if (HeatRatio >= 0.78f)
                    TriggerSlagBounce(Projectile.Center, Projectile.velocity);
                Projectile.ai[0] = 2f;
                Projectile.ai[1] = 0f;
                Projectile.tileCollide = false;
                Projectile.netUpdate = true;
            }
        }
        else
        {
            // Return (2) or Thermic-Vented Snap Return (3)
            Projectile.tileCollide = false;
            Projectile.rotation += Phase == 3 ? 0.62f : 0.42f;
            Vector2 toArm = Arm - Projectile.Center;
            float dist = toArm.Length();
            if (dist <= 32f)
            {
                if (Projectile.owner == Main.myPlayer)
                    Projectile.Kill();
                return;
            }
            float speed = Phase == 3 ? 28f : 22f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (toArm / dist) * speed, 0.34f);
        }

        Vector2 toHead = Projectile.Center - Arm;
        if (toHead.LengthSquared() > 4f)
            p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, toHead.ToRotation() - MathHelper.PiOver2);

        if (!Main.dedServ)
        {
            float f = (0.35f + 0.65f * HeatRatio) * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 1.0f * f, 0.45f * f, 0.12f * f);
            if (HeatRatio >= 0.35f && Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Torch, 1, 2.8f, 0.9f, 1.0f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = Phase switch
        {
            0 => 0.72f + 0.22f * HeatRatio,
            1 => 1.25f + 0.55f * HeatRatio,
            3 => 1.35f,
            _ => 1.05f
        };
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += (int)(14f * HeatRatio);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 210);
        if (HeatRatio >= 0.65f)
            target.AddBuff(ModContent.BuffType<EdgeSunderBuff>(), 240);

        if (Phase == 0)
            Pilot.GetModPlayer<EdgePlayer>().AddFlailHeat(8f, 54);
        else if (Phase == 1)
            TriggerSlagBounce(target.Center, Projectile.velocity);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        // Draw segmented heavy iron chain links from Arm to Flail Head
        Vector2 start = Arm;
        Vector2 end = Projectile.Center;
        Vector2 delta = end - start;
        float dist = delta.Length();
        if (dist > 8f)
        {
            Vector2 dir = delta / dist;
            float rot = dir.ToRotation();
            int links = Math.Clamp((int)(dist / 12f), 2, 36);
            Color linkCol = Color.Lerp(EdgeArt.SteelMid, EdgeArt.AccentMagma, HeatRatio * 0.55f);
            for (int i = 1; i < links; i++)
            {
                Vector2 pt = Vector2.Lerp(start, end, i / (float)links);
                float w = (i % 2 == 0) ? 8f : 6f;
                float h = (i % 2 == 0) ? 4f : 6f;
                ArsenalFx.PixelRect(pt, w + 4f, h + 4f, rot, EdgeArt.InkDark);
                ArsenalFx.PixelRect(pt, w, h, rot, linkCol);
            }
        }

        if (Phase >= 1)
            BattleEffects.Trail(Projectile, Color.Lerp(EdgeArt.AccentMagma, new Color(255, 240, 172), HeatRatio), 8f);

        EdgeArt.DrawFlailHead(Projectile.Center, Projectile.rotation, HeatRatio, lightColor, Phase == 1 ? 1.12f : 1.0f);
        return false;
    }
}
