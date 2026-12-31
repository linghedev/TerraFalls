using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// High-speed Executioner Trace corridor left behind by the Cantor's dash.
/// Holds a razor visual wire for snapDelay ticks, then snap-detonates cleanly along the line.
/// ai[0] = endX, ai[1] = endY, ai[2] = snapDelayTicks
/// </summary>
public sealed class VelvetTraceProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private Vector2 EndPoint => new(Projectile.ai[0], Projectile.ai[1]);
    private int SnapDelay => Math.Clamp((int)Projectile.ai[2], 14, 70);
    private int Age => (int)Projectile.localAI[0];
    private const int ActiveTicks = 12;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 100;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool CanHitPlayer(Player target) => Age >= SnapDelay && Age <= SnapDelay + ActiveTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < SnapDelay || Age > SnapDelay + ActiveTicks) return false;
        return Targeting.Hits(targetHitbox, Projectile.Center, EndPoint, 22f);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age == SnapDelay && !Main.dedServ)
            BattleEffects.Kick(Vector2.Lerp(Projectile.Center, EndPoint, 0.5f), 2.5f, 1100f);

        if (Age > SnapDelay + ActiveTicks + 10)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        int delay = SnapDelay;
        bool snapped = Age >= delay;
        float ratio = snapped
            ? MathHelper.Clamp(1f - (Age - delay) / (float)(ActiveTicks + 10), 0f, 1f)
            : MathHelper.Clamp(Age / (float)delay, 0f, 1f);
        VelvetArt.DrawExecutionerTrace(Projectile.Center, EndPoint, ratio, snapped, VelvetSystem.Instance.AcousticSightTicks > 0);
        return false;
    }
}

/// <summary>
/// Visual Pulse Wave with explicit high-contrast Safe Gaps.
/// Teaches and executes a purely visual spatial rhythm (100% playable without sound).
/// ai[0] = maxRadius, ai[1] = gapCenterAngle, ai[2] = gapHalfWidth (+10 if non-lethal teaching wave)
/// </summary>
public sealed class VelvetPulseWaveProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private float MaxRadius => MathF.Max(180f, Projectile.ai[0]);
    private float GapAngle => Projectile.ai[1];
    private bool TeachingOnly => Projectile.ai[2] >= 5f;
    private float GapHalfWidth => Math.Clamp(TeachingOnly ? Projectile.ai[2] - 10f : Projectile.ai[2], 0.28f, 0.95f);
    private float CurrentRadius => Projectile.localAI[0];
    private bool _localGapAwarded;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool CanHitPlayer(Player target)
    {
        if (TeachingOnly || CurrentRadius < 42f) return false;
        if (VelvetSystem.Instance.IsProtectedByAlcove(target.Center)) return false;
        return true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (TeachingOnly || CurrentRadius < 42f) return false;
        Vector2 c = targetHitbox.Center.ToVector2();
        float dist = Vector2.Distance(c, Projectile.Center);
        float halfBand = 15f;
        if (MathF.Abs(dist - CurrentRadius) > halfBand) return false;

        float angle = (c - Projectile.Center).ToRotation();
        if (VelvetConst.IsInsideSafeGap(angle, GapAngle, GapHalfWidth, dualOpposite: true))
            return false;

        return true;
    }

    public override void AI()
    {
        float speed = TeachingOnly ? 4.4f : (Main.expertMode ? 6.6f : 5.7f);
        Projectile.localAI[0] += speed;

        // Reward local player visually & mechanically for weaving cleanly through a Safe Gap!
        if (!Main.dedServ && !_localGapAwarded && Main.LocalPlayer is { active: true, dead: false } lp)
        {
            float dist = Vector2.Distance(lp.Center, Projectile.Center);
            if (MathF.Abs(dist - CurrentRadius) <= 24f)
            {
                float ang = (lp.Center - Projectile.Center).ToRotation();
                if (VelvetConst.IsInsideSafeGap(ang, GapAngle, GapHalfWidth, dualOpposite: true))
                {
                    _localGapAwarded = true;
                    lp.GetModPlayer<VelvetPlayer>().NotifySafeGapPass();
                }
            }
        }

        if (CurrentRadius >= MaxRadius)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || CurrentRadius < 10f) return false;
        float fade = MathHelper.Clamp(1f - MathF.Pow(CurrentRadius / MaxRadius, 3f), 0f, 1f);
        VelvetArt.DrawPulseWaveRing(
            Projectile.Center,
            CurrentRadius,
            GapAngle,
            GapHalfWidth,
            TeachingOnly,
            fade,
            VelvetSystem.Instance.AcousticSightTicks > 0
        );
        return false;
    }
}

/// <summary>
/// Phase II Collapsing Organ Pipe column.
/// Trembles overhead with a vertical lane warning, then slams down onto floorY.
/// ai[0] = floorY, ai[1] = staggerDelayTicks
/// </summary>
public sealed class VelvetOrganPipeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private float FloorY => Projectile.ai[0];
    private int StaggerDelay => Math.Clamp((int)Projectile.ai[1], 0, 80);
    private int Age => (int)Projectile.localAI[0];
    private const int WindupTicks = 64;
    private const int FallTicks = 14;
    private const int LingerTicks = 26;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 52;
        Projectile.height = 52;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 220;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;

    private float ImpactProgress()
    {
        int t = Age - StaggerDelay - WindupTicks;
        if (t <= 0) return 0f;
        return MathHelper.Clamp(t / (float)FallTicks, 0f, 1f);
    }

    public override bool CanHitPlayer(Player target)
    {
        int t = Age - StaggerDelay - WindupTicks;
        return t is >= 2 and <= FallTicks + 6;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int t = Age - StaggerDelay - WindupTicks;
        if (t < 2 || t > FallTicks + 6) return false;
        float prog = ImpactProgress();
        float bottomY = MathHelper.Lerp(Projectile.Center.Y + 40f, FloorY, prog * prog);
        Rectangle pipeBox = new((int)(Projectile.Center.X - 24f), (int)(bottomY - 220f), 48, 220);
        if (pipeBox.Intersects(targetHitbox))
            return true;

        // Brief ground impact ripple along floor (blocked inside Acoustic Alcoves!)
        if (t >= FallTicks && t <= FallTicks + 6)
        {
            Vector2 c = targetHitbox.Center.ToVector2();
            if (!VelvetSystem.Instance.IsProtectedByAlcove(c)
                && MathF.Abs(c.Y - (FloorY - 20f)) < 36f
                && MathF.Abs(c.X - Projectile.Center.X) < 110f)
                return true;
        }
        return false;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int t = Age - StaggerDelay - WindupTicks;
        if (t == FallTicks && !Main.dedServ)
            BattleEffects.Kick(new Vector2(Projectile.Center.X, FloorY), 3.4f, 1200f);

        if (t > FallTicks + LingerTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Age < StaggerDelay) return false;
        int local = Age - StaggerDelay;
        float windup = MathHelper.Clamp(local / (float)WindupTicks, 0f, 1f);
        float fall = ImpactProgress();
        float fade = local > WindupTicks + FallTicks
            ? MathHelper.Clamp(1f - (local - WindupTicks - FallTicks) / (float)LingerTicks, 0f, 1f)
            : 1f;
        VelvetArt.DrawCollapsingOrganPipe(Projectile.Center.X, Projectile.Center.Y, FloorY, windup, fall, fade);
        return false;
    }
}

/// <summary>
/// Phase III/IV Reality Sunder Fault-Line projected by the sky-sized Living Rose Window.
/// Forms crisp geometric safe polygons between intersecting stained-glass rifts.
/// ai[0] = angleRadians, ai[1] = totalLength
/// </summary>
public sealed class VelvetSunderProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private float Angle => Projectile.ai[0];
    private float HalfLen => MathF.Max(200f, Projectile.ai[1] * 0.5f);
    private int Age => (int)Projectile.localAI[0];
    private const int WindupTicks = 64;
    private const int CleaveTicks = 24;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 140;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;

    private (Vector2 a, Vector2 b) Endpoints()
    {
        Vector2 dir = Angle.ToRotationVector2();
        return (Projectile.Center - dir * HalfLen, Projectile.Center + dir * HalfLen);
    }

    public override bool CanHitPlayer(Player target) => Age >= WindupTicks && Age <= WindupTicks + CleaveTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < WindupTicks || Age > WindupTicks + CleaveTicks) return false;
        var (a, b) = Endpoints();
        return Targeting.Hits(targetHitbox, a, b, 24f);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age == WindupTicks && !Main.dedServ)
            BattleEffects.Kick(Projectile.Center, 3f, 1300f);
        if (Age > WindupTicks + CleaveTicks + 12)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var (a, b) = Endpoints();
        bool active = Age >= WindupTicks;
        float progress = active
            ? MathHelper.Clamp(1f - (Age - WindupTicks) / (float)(CleaveTicks + 12), 0f, 1f)
            : MathHelper.Clamp(Age / (float)WindupTicks, 0f, 1f);
        VelvetArt.DrawRealitySunder(a, b, progress, active, Projectile.whoAmI);
        return false;
    }
}

/// <summary>
/// Sky-to-ground stained-glass beam descending from the Living Rose Window's petals.
/// ai[0] = bottomY, ai[1] = delayTicks
/// </summary>
public sealed class VelvetRoseBeamProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private float BottomY => Projectile.ai[0];
    private int Delay => Math.Clamp((int)Projectile.ai[1], 0, 80);
    private int Age => (int)Projectile.localAI[0];
    private const int WindupTicks = 56;
    private const int BeamTicks = 22;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool CanHitPlayer(Player target)
    {
        int t = Age - Delay;
        return t >= WindupTicks && t <= WindupTicks + BeamTicks;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int t = Age - Delay;
        if (t < WindupTicks || t > WindupTicks + BeamTicks) return false;
        Vector2 top = Projectile.Center;
        Vector2 bot = new(Projectile.Center.X, BottomY);
        return Targeting.Hits(targetHitbox, top, bot, 32f);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int t = Age - Delay;
        if (t == WindupTicks && !Main.dedServ)
            BattleEffects.Kick(new Vector2(Projectile.Center.X, BottomY - 60f), 2.8f, 1250f);
        if (t > WindupTicks + BeamTicks + 10)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Age < Delay) return false;
        int t = Age - Delay;
        bool firing = t >= WindupTicks;
        float ratio = firing
            ? MathHelper.Clamp(1f - (t - WindupTicks) / (float)(BeamTicks + 10), 0f, 1f)
            : MathHelper.Clamp(t / (float)WindupTicks, 0f, 1f);
        VelvetArt.DrawRoseBeam(Projectile.Center, new Vector2(Projectile.Center.X, BottomY), ratio, firing);
        return false;
    }
}

/// <summary>
/// Paired horizontal harmonic blade-wave swept along visual stave lanes.
/// </summary>
public sealed class VelvetCrescentProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 30;
        Projectile.height = 38;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 135;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity *= 1.008f;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.55f, 0.20f, 0.72f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        VelvetArt.DrawHarmonicCrescent(Projectile.Center, Projectile.rotation, MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f));
        return false;
    }
}

/// <summary>
/// Purely allied Silencer Lance sky-piercing beam fired upward into the Living Rose Window
/// when players complete a Silencer Beacon or trigger the Grand Silencer Strike!
/// ai[0] = targetX, ai[1] = targetY, ai[2] = 1f for Grand Strike
/// </summary>
public sealed class VelvetLanceSpearProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private Vector2 TargetPos => new(Projectile.ai[0], Projectile.ai[1]);
    private bool IsGrand => Projectile.ai[2] >= 0.5f;
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 75;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age == 1 && !Main.dedServ)
            BattleEffects.Kick(Projectile.Center, IsGrand ? 7f : 4.2f, 2000f);
        if (Age > (IsGrand ? 64 : 38))
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        int max = IsGrand ? 64 : 38;
        float fade = MathHelper.Clamp(1f - Age / (float)max, 0f, 1f);
        VelvetArt.DrawAlliedLanceBeam(Projectile.Center, TargetPos, fade, IsGrand);
        return false;
    }
}

/// <summary>
/// Friendly Executioner Trace spawned by the victory-gated Silencer's Velvet Diapason accessory.
/// Brief crisp 10-tick visual wire -> clean piercing snap-slash behind the struck target.
/// ai[0] = endX, ai[1] = endY
/// </summary>
public sealed class VelvetRelicTraceProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private Vector2 EndPoint => new(Projectile.ai[0], Projectile.ai[1]);
    private int Age => (int)Projectile.localAI[0];
    private const int SnapTick = 10;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 26;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age is >= SnapTick and <= SnapTick + 4 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < SnapTick || Age > SnapTick + 4) return false;
        return Targeting.Hits(targetHitbox, Projectile.Center, EndPoint, 20f);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age > SnapTick + 12)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        bool snapped = Age >= SnapTick;
        float ratio = snapped
            ? MathHelper.Clamp(1f - (Age - SnapTick) / 12f, 0f, 1f)
            : MathHelper.Clamp(Age / (float)SnapTick, 0f, 1f);
        VelvetArt.DrawFriendlyRelicTrace(Projectile.Center, EndPoint, ratio, snapped);
        return false;
    }
}

/// <summary>
/// Retaliatory homing white-gold Silencer Shard launched by Null-Grace Ward on the Diapason accessory.
/// </summary>
public sealed class VelvetRelicShardProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 6;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        // Gentle homing onto nearest chaseable enemy within 420px
        NPC best = null;
        float bestDistSq = 420f * 420f;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            float d = Projectile.Center.DistanceSQ(n.Center);
            if (d < bestDistSq)
            {
                bestDistSq = d;
                best = n;
            }
        }
        if (best != null)
        {
            Vector2 desired = (best.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 15f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.11f);
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        VelvetArt.DrawSilencerShard(Projectile.Center, Projectile.rotation, Projectile.oldPos);
        return false;
    }
}
