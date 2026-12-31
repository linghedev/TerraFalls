using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Content.Projectiles;

/// <summary>
/// Two-handed Thunder Hammer overhead charge, release smash, and right-click Thunder Leap-Slam.
/// ai[0]: 0 = normal / charge swing, 1 = right-click Thunder Leap-Slam (or mounted Disruption Smash)
/// ai[1]: charge ticks (0..MaxCharge)
/// ai[2]: < 0 = leap phase (-1..-26), 0 = charging, > 0 = smash & follow-through timer (1..SwingTicks)
/// </summary>
public sealed class ThunderHammerSwing : ModProjectile
{
    public const float MaxCharge = 48f;
    private const int SwingTicks = 24;
    private const int ImpactTick = 8;
    private const float Reach = 72f;

    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/ThunderHammer";

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;
    private bool IsSurgeMode => Projectile.ai[0] > 0.5f;
    private float Charge => Math.Clamp(Projectile.ai[1] / MaxCharge, 0f, 1f);
    private bool IsLeaping => Projectile.ai[2] < 0f;
    private bool IsCharging => Projectile.ai[2] == 0f;
    private bool IsSmashing => Projectile.ai[2] > 0f;
    private float SwingProgress => IsSmashing ? Math.Clamp(Projectile.ai[2] / SwingTicks, 0f, 1f) : 0f;

    private bool _leapLaunched;
    private bool _impactTriggered;
    private bool _midChimePlayed;
    private int _arcsRemaining = -1;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 10;
    }

    public override bool ShouldUpdatePosition() => false;

    private float HammerAngle(float swingProg)
    {
        float baseAim = Facing >= 0 ? 0f : MathHelper.Pi;
        float dirSign = Facing * Pilot.gravDir;

        if (!IsSmashing)
        {
            // Raise hammer high behind shoulder as charge climbs (蓄势)
            float raise = IsLeaping ? 1f : Charge;
            return baseAim + dirSign * MathHelper.Lerp(-1.95f, -2.52f, raise);
        }

        // Fast brutal overhead slam -> heavy ground settle
        float start = MathHelper.Lerp(-1.95f, -2.52f, Charge);
        float impactEnd = 0.88f;
        if (swingProg <= 0.42f)
        {
            float s = swingProg / 0.42f;
            float eased = s * s * (2.2f - 1.2f * s);
            return baseAim + dirSign * MathHelper.Lerp(start, impactEnd, Math.Clamp(eased, 0f, 1f));
        }

        // Brief weight recoil & cool-down follow-through (余烬)
        float f = (swingProg - 0.42f) / 0.58f;
        float settle = impactEnd - 0.14f * MathF.Sin(f * MathF.PI * 0.5f);
        return baseAim + dirSign * settle;
    }

    public override bool? CanDamage() => IsSmashing && Projectile.ai[2] is >= 2f and <= 13f ? null : false;

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed || p.HeldItem.type != ModContent.ItemType<ThunderHammer>())
        {
            Projectile.Kill();
            return;
        }

        // Phase 0: Initialize Surge mode (Leap-Slam vs Mounted Disruption Smash)
        if (IsSurgeMode && !_leapLaunched && Projectile.ai[2] == 0f)
        {
            _leapLaunched = true;
            Projectile.ai[1] = MaxCharge;

            bool canLeap = !p.mount.Active && p.grappling[0] == -1 && p.gravDir == 1;
            if (canLeap)
            {
                if (Projectile.owner == Main.myPlayer)
                {
                    p.GetModPlayer<ArsenalState>().HammerSlamGrace = 48;
                    bool grounded = Collision.SolidCollision(p.BottomLeft, p.width, 6, acceptTopSurfaces: true);
                    p.velocity.X = Facing * 7.2f;
                    p.velocity.Y = grounded ? -7.2f : Math.Max(p.velocity.Y, 9.2f);
                    BattleEffects.Play("Rush", p.Center, 0.58f, -0.12f, 2);
                }
                Projectile.ai[2] = -1f;
                Projectile.netUpdate = true;
            }
            else
            {
                // Mounted / grappling: clean in-place full-charge disruption slam
                Projectile.ai[2] = 1f;
                Projectile.netUpdate = true;
            }
        }

        // Phase A: Leaping (right-click unmounted)
        if (IsLeaping)
        {
            Projectile.ai[2] -= 1f;
            int leapTicks = (int)(-Projectile.ai[2]);

            if (Projectile.owner == Main.myPlayer)
            {
                bool landed = leapTicks >= 6 && p.velocity.Y >= -0.2f &&
                    Collision.SolidCollision(p.BottomLeft, p.width, 8, acceptTopSurfaces: true);
                if (landed || leapTicks >= 24)
                {
                    Projectile.ai[2] = 1f;
                    Projectile.netUpdate = true;
                }
            }

            if (!Main.dedServ && leapTicks % 2 == 0)
            {
                Vector2 headPos = Arm + HammerAngle(0f).ToRotationVector2() * (Reach - 10f);
                ArsenalFx.DirectionalSparks(headPos, -p.velocity, DustID.Electric, 2, 3.2f, 0.7f, 0.95f);
            }
        }
        // Phase B: Charging (left-click hold)
        else if (IsCharging)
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
            {
                Projectile.ai[1]++;
                if (!_midChimePlayed && Projectile.ai[1] >= MaxCharge * 0.5f)
                {
                    _midChimePlayed = true;
                    BattleEffects.Play("Split", Arm, 0.36f, 0.28f, 2);
                }
                if (Projectile.ai[1] >= MaxCharge)
                {
                    BattleEffects.Play("Ready", Arm, 0.65f, -0.05f, 2);
                    Vector2 headPos = Arm + HammerAngle(0f).ToRotationVector2() * (Reach - 10f);
                    BattleEffects.Burst(headPos, new Color(110, 224, 255), 12, 4.5f);
                }
            }

            if (Projectile.owner == Main.myPlayer && !p.controlUseItem)
            {
                Projectile.ai[2] = 1f;
                Projectile.netUpdate = true;
            }
        }
        // Phase C: Downward Smash & Impact
        else if (IsSmashing)
        {
            Projectile.ai[2]++;
            int tick = (int)Projectile.ai[2];

            if (tick == 2)
            {
                BattleEffects.Play("Rush", Arm, 0.52f + 0.2f * Charge, -0.22f - 0.1f * Charge, 2);
            }

            if (!_impactTriggered && tick >= ImpactTick)
            {
                _impactTriggered = true;
                TriggerSmashImpact(p);
            }

            if (tick > SwingTicks)
            {
                Projectile.Kill();
                return;
            }
        }

        // Update owner pose & held projectile geometry
        float angle = HammerAngle(SwingProgress);
        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);
        p.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, angle - MathHelper.PiOver2);

        Vector2 dir = angle.ToRotationVector2();
        Projectile.Center = Arm + dir * (Reach * 0.62f);
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        if (!Main.dedServ)
        {
            Vector2 head = Arm + dir * (Reach - 8f);
            float light = (0.35f + 0.55f * Charge) * BattleEffects.Flash;
            Lighting.AddLight(head, 0.22f * light, 0.62f * light, 1.0f * light);
            if ((Charge >= 0.5f || IsSmashing) && Main.rand.NextBool(BattleEffects.Reduced ? 5 : 3))
                ArsenalFx.DirectionalSparks(head, -dir, DustID.Electric, 1, 2.8f, 1.1f, 0.9f);
        }
    }

    private void TriggerSmashImpact(Player p)
    {
        float charge = Charge;
        Vector2 headPos = Arm + HammerAngle(ImpactTick / (float)SwingTicks).ToRotationVector2() * (Reach - 6f);
        Vector2 probeBase = new(Arm.X + Facing * 52f, Math.Max(headPos.Y, p.Center.Y));

        // Probe downward up to 7 tiles for solid terrain or arena platforms
        bool foundGround = false;
        Vector2 slamPoint = headPos;
        for (int dy = -16; dy <= 112; dy += 4)
        {
            Vector2 test = probeBase + Vector2.UnitY * dy;
            if (Collision.SolidCollision(test - new Vector2(6f, 0f), 12, 8, acceptTopSurfaces: true))
            {
                slamPoint = new Vector2(probeBase.X, test.Y);
                foundGround = true;
                break;
            }
        }

        // Layered thunderous impact audio & controlled screen kick
        BattleEffects.Play("Hammer", slamPoint, 0.68f + 0.22f * charge, -0.05f - 0.12f * charge, 3);
        if (foundGround && charge >= 0.45f)
            BattleEffects.Play("Landing", slamPoint, 0.56f, -0.08f, 2);
        if (charge >= 0.9f)
            BattleEffects.Play("Overload", slamPoint, 0.46f, 0.14f, 2);

        BattleEffects.Kick(slamPoint, 3.2f + charge * 4.4f);

        if (Projectile.owner != Main.myPlayer) return;

        var src = Projectile.GetSource_FromThis();

        // 1. Radial Disruption Shockwave (ThunderImpact)
        int impactDamage = Math.Max(1, (int)(Projectile.damage * (0.62f + 0.78f * charge)));
        Projectile.NewProjectile(
            src,
            slamPoint,
            Vector2.Zero,
            ModContent.ProjectileType<ThunderImpact>(),
            impactDamage,
            Projectile.knockBack * (0.75f + 0.5f * charge),
            Projectile.owner,
            charge,
            foundGround ? 1f : 0f
        );

        // 2. Ground-crawling SeismicWave(s)
        Vector2 waveOrigin = foundGround ? slamPoint - Vector2.UnitY * 10f : p.Bottom - Vector2.UnitY * 10f;
        int waveDamage = Math.Max(1, (int)(Projectile.damage * (0.84f + 0.48f * charge)));
        float waveSpeed = 9f + 2.2f * charge;
        Projectile.NewProjectile(
            src,
            waveOrigin,
            Vector2.UnitX * (Facing * waveSpeed),
            ModContent.ProjectileType<SeismicWave>(),
            waveDamage,
            Projectile.knockBack * 0.85f,
            Projectile.owner,
            charge
        );

        // Full charge or Surge Leap-Slam sends a secondary backwash seismic wave
        if (charge >= 0.95f)
        {
            Projectile.NewProjectile(
                src,
                waveOrigin,
                Vector2.UnitX * (-Facing * 8.2f),
                ModContent.ProjectileType<SeismicWave>(),
                Math.Max(1, (int)(waveDamage * 0.65f)),
                Projectile.knockBack * 0.65f,
                Projectile.owner,
                charge * 0.75f
            );
        }

        // 3. Chain lightning arcs on charged release (>= 50% charge)
        int chainCount = charge >= 0.95f ? 3 : charge >= 0.5f ? 2 : 0;
        if (chainCount > 0)
            SpawnChainArcs(slamPoint - Vector2.UnitY * 16f, -1, chainCount, 0.52f + 0.16f * charge);
    }

    private void SpawnChainArcs(Vector2 origin, int excludeNpc, int maxTargets, float damageMult)
    {
        if (Projectile.owner != Main.myPlayer || maxTargets <= 0) return;

        float range = 250f + 90f * Charge;
        List<(int whoAmI, float distSq)> candidates = new();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.whoAmI == excludeNpc || !n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            float dSq = origin.DistanceSQ(n.Center);
            if (dSq > range * range) continue;
            if (!Collision.CanHitLine(origin, 2, 2, n.position, n.width, n.height)) continue;
            candidates.Add((n.whoAmI, dSq));
        }

        candidates.Sort((a, b) => a.distSq.CompareTo(b.distSq));
        int count = Math.Min(maxTargets, candidates.Count);
        int arcDmg = Math.Max(1, (int)(Projectile.damage * damageMult));
        var src = Projectile.GetSource_FromThis();

        Vector2 prev = origin;
        for (int i = 0; i < count; i++)
        {
            NPC target = Main.npc[candidates[i].whoAmI];
            Projectile.NewProjectile(
                src,
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<ThunderArc>(),
                arcDmg,
                3f,
                Projectile.owner,
                prev.X,
                prev.Y,
                target.whoAmI + 1
            );
            prev = target.Center;
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1f + Charge * 1.15f;
        modifiers.Knockback *= 1f + Charge * 0.5f;
        modifiers.ArmorPenetration += (int)(Charge * 14f);
        modifiers.HitDirectionOverride = Facing;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 210 + (int)(120 * Charge));

        Vector2 at = target.Hitbox.ClosestPointInRect(Projectile.Center);
        Vector2 swingDir = HammerAngle(SwingProgress).ToRotationVector2();
        Vector2 tangent = swingDir.RotatedBy(Facing * Pilot.gravDir * MathHelper.PiOver2);
        ArsenalFx.DirectionalSparks(at, tangent, DustID.Electric, Charge >= 0.5f ? 10 : 6, 5.8f, 0.7f, 1.15f);
        BattleEffects.Burst(at, new Color(128, 226, 255), 8, 5.5f);
        BattleEffects.Kick(at, 2.5f + Charge * 2.5f);

        // Throttled direct-hit disruption arcs so hitting crowds feels electric without lag
        if (_arcsRemaining < 0)
            _arcsRemaining = Charge >= 0.95f ? 3 : Charge >= 0.5f ? 2 : 1;

        if (_arcsRemaining > 0 && Projectile.owner == Main.myPlayer)
        {
            int toSpawn = Math.Min(_arcsRemaining, Charge >= 0.5f ? 2 : 1);
            _arcsRemaining -= toSpawn;
            SpawnChainArcs(target.Center, target.whoAmI, toSpawn, 0.45f + 0.15f * Charge);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float prog = SwingProgress;
        Vector2 dNow = HammerAngle(prog).ToRotationVector2();
        if (Targeting.Hits(targetHitbox, Arm + dNow * 20f, Arm + dNow * Reach, 32f))
            return true;

        Vector2 dPrev = HammerAngle(Math.Max(0f, prog - 0.08f)).ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dPrev * 20f, Arm + dPrev * Reach, 32f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float prog = SwingProgress;
        float angle = HammerAngle(prog);
        Vector2 dir = angle.ToRotationVector2();
        Vector2 headPos = Arm + dir * (Reach - 12f);

        // 1. Overhead charge bar & crackling head lightning (蓄势 -> 点亮)
        if (IsCharging || IsLeaping)
        {
            if (IsCharging && Projectile.owner == Main.myPlayer)
            {
                Vector2 barPos = Arm - Vector2.UnitY * (Pilot.gravDir * 38f);
                ArsenalFx.PixelBar(barPos, Charge, new Color(56, 168, 242), new Color(252, 232, 132), Charge >= 1f, 20f);
            }

            if (Charge >= 0.25f || IsLeaping)
            {
                // Stepped 15Hz lightning crackle around the hammer head (no 60Hz flicker)
                int seed = (int)(Main.GameUpdateCount / 4) * 97 + Projectile.whoAmI * 13;
                int bolts = Charge >= 0.95f || IsLeaping ? 3 : 2;
                float arcRadius = 18f + 12f * Charge;
                for (int i = 0; i < bolts; i++)
                {
                    float a0 = angle + (i * 2.1f) + ArsenalFx.HashSigned(seed + i * 7) * 0.8f;
                    float a1 = a0 + 1.4f;
                    Vector2 p0 = headPos + a0.ToRotationVector2() * (arcRadius * 0.55f);
                    Vector2 p1 = headPos + a1.ToRotationVector2() * arcRadius;
                    ArsenalFx.JaggedBolt(p0, p1, new Color(46, 152, 248), Color.LightCyan, 2f, 5f, seed + i * 19, 4, 0.85f);
                }

                if (Charge >= 1f || IsLeaping)
                {
                    float pulse = 0.7f + 0.25f * MathF.Sin(Main.GameUpdateCount * 0.25f);
                    ArsenalFx.ShockRing(headPos, 17f, new Color(52, 164, 250), ArsenalFx.BrightGold, 2f, 12, pulse);
                }
            }
        }
        // 2. Massive 3-layer directional lightning smash ribbon (冲击 -> 余烬)
        else if (IsSmashing)
        {
            float fade = prog <= 0.56f ? 1f : Math.Clamp(1f - (prog - 0.56f) / 0.44f, 0f, 1f);
            float headProg = Math.Min(0.46f, prog);
            float tailProg = Math.Max(0f, headProg - 0.34f);

            Color outer = Charge >= 0.95f ? new Color(26, 62, 168) : new Color(30, 56, 132);
            Color mid = Charge >= 0.95f ? new Color(74, 206, 255) : new Color(64, 176, 244);
            Color core = Charge >= 0.95f ? new Color(255, 250, 214) : Color.LightCyan;

            ArsenalFx.SlashRibbon(Arm, Reach - 10f, 12f + 10f * Charge,
                HammerAngle(tailProg), HammerAngle(headProg), outer, mid, core, 12, fade * 0.95f, serrated: false);
        }

        // 3. Draw existing 62x62 diagonal ThunderHammer pixel sprite aligned to exact grip pivot
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        SpriteEffects fx = Facing >= 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        Vector2 origin = Facing >= 0 ? new Vector2(10f, 52f) : new Vector2(52f, 52f);
        float drawRot = Facing >= 0 ? angle + MathHelper.PiOver4 : angle + MathHelper.PiOver4 * 3f;
        Color tint = Color.Lerp(lightColor, new Color(180, 232, 255), 0.16f + 0.24f * Charge);

        Main.EntitySpriteDraw(
            tex,
            Arm - Main.screenPosition,
            null,
            tint,
            drawRot,
            origin,
            1.0f + 0.08f * Charge,
            fx
        );

        return false;
    }
}

/// <summary>
/// Radial disruption field impact wave spawned when the Thunder Hammer smashes ground or air.
/// ai[0]: charge (0..1), ai[1]: 1 = ground slam, 0 = air burst
/// </summary>
public sealed class ThunderImpact : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/ThunderHammer";

    private float Charge => Math.Clamp(Projectile.ai[0], 0f, 1f);
    private bool Grounded => Projectile.ai[1] > 0.5f;
    private float MaxRadius => 76f + 56f * Charge;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 264;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 14;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 16;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.timeLeft == 13 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = MaxRadius;
        if (Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) > r * r)
            return false;
        return Collision.CanHitLine(Projectile.Center - Vector2.UnitY * 8f, 2, 2,
            targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        if (Projectile.timeLeft == 14 && !Main.dedServ)
        {
            int sparkCount = (int)(8 + 10 * Charge);
            ArsenalFx.DirectionalSparks(Projectile.Center, -Vector2.UnitY, DustID.Electric, sparkCount, 6.2f + 2.5f * Charge, 1.25f, 1.15f);
            if (Grounded)
            {
                ArsenalFx.DirectionalSparks(Projectile.Center, -Vector2.UnitY, DustID.Stone, (int)(6 + 8 * Charge), 5.4f, 1.05f, 1.1f, gravity: true);
            }
        }

        if (!Main.dedServ)
        {
            float fade = Projectile.timeLeft / 14f;
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.25f * fade * flash, 0.68f * fade * flash, 1.05f * fade * flash);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 210 + (int)(90 * Charge));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        ArsenalImpacts.DrawThunderImpact(
            Projectile.Center,
            Projectile.timeLeft,
            Charge,
            Grounded,
            Projectile.whoAmI);
        return false;
    }
}

/// <summary>
/// Single-hit chain lightning arc connecting origin (ai[0], ai[1]) to target NPC (ai[2] - 1).
/// Uses native Terraria projectile damage on tick 1 for clean crits, knockback, and multiplayer sync.
/// </summary>
public sealed class ThunderArc : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/ThunderHammer";

    private Vector2 Origin => new(Projectile.ai[0], Projectile.ai[1]);
    private int TargetIndex => (int)Projectile.ai[2] - 1;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 28;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 10;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 14;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanHitNPC(NPC target)
    {
        if (Projectile.timeLeft != 9) return false;
        return target.whoAmI == TargetIndex ? null : false;
    }

    public override void AI()
    {
        int idx = TargetIndex;
        if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active)
            Projectile.Center = Main.npc[idx].Center;

        if (Projectile.timeLeft == 10)
        {
            BattleEffects.Play("Split", Projectile.Center, 0.34f, 0.2f, 3);
            if (!Main.dedServ)
                ArsenalFx.DirectionalSparks(Projectile.Center, Projectile.Center - Origin, DustID.Electric, 5, 4.2f, 1.0f, 0.95f);
        }

        if (!Main.dedServ)
        {
            float fade = Projectile.timeLeft / 10f * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.22f * fade, 0.62f * fade, 0.95f * fade);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Math.Clamp(Projectile.timeLeft / 8f, 0f, 1f);
        int seed = Projectile.whoAmI * 47 + (Projectile.timeLeft / 3) * 23;
        ArsenalFx.JaggedBolt(Origin, Projectile.Center, new Color(46, 152, 248), Color.LightCyan, 4f, 10f, seed, 6, fade);
        if (Projectile.timeLeft >= 7)
            ArsenalFx.ShockRing(Projectile.Center, 12f + (10 - Projectile.timeLeft) * 3f, new Color(64, 186, 255), Color.White, 2f, 10, fade);
        return false;
    }
}
