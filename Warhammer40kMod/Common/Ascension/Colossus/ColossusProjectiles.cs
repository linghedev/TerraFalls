using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// Primary Fire Mode: Twin Plasma-Rail Destructor superheavy round.
// ai[0] = 1f when Overclocked (heat >= 60), 2f when Sentry Overwatch shot.
public sealed class ColossusPlasmaShell : ModProjectile
{
    private Vector2 _muzzleOrigin;
    private bool _hasMuzzleOrigin;
    private bool Overclocked => Projectile.ai[0] >= 0.5f && Projectile.ai[0] < 1.5f;
    private bool Sentry => Projectile.ai[0] >= 1.5f;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 16);
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 320;
    }

    public override void SetDefaults()
    {
        _muzzleOrigin = Vector2.Zero;
        _hasMuzzleOrigin = false;
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 5;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
        Projectile.timeLeft = 175;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.ArmorPenetration = 52;
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (!DoctrineTargetFilter.CanAffectNpc(target))
            return false;
        return null;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            _muzzleOrigin = Projectile.Center;
            _hasMuzzleOrigin = true;

            if (Sentry)
            {
                Projectile.penetrate = 2;
                Projectile.ArmorPenetration = 36;
                Projectile.timeLeft = 130;
            }
            else if (Overclocked)
            {
                Projectile.penetrate = 7;
                Projectile.ArmorPenetration = 70;
                Projectile.timeLeft = 195;
            }

            if (!Main.dedServ)
            {
                if (!Sentry)
                    ColossusSystem.Instance?.NotifyClientArmRecoil(Projectile.owner);
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                BattleEffects.Play(Sentry ? "Las" : "Hammer", Projectile.Center,
                    Sentry ? 0.56f : (Overclocked ? 0.92f : 0.80f),
                    Sentry ? -0.18f : (Overclocked ? -0.32f : -0.24f));
                if (!Sentry)
                    BattleEffects.Kick(Projectile.Center, Overclocked ? 6.4f : 4.8f, 1100f);
                BattleEffects.Sparks(Projectile.Center, Overclocked ? DustID.Torch : DustID.Electric,
                    Sentry ? 7 : 12, Sentry ? 4f : 5.6f, 1.35f, dir * 5f);
            }
        }

        if (!Main.dedServ && !EngineEffects.LegacyEffects && Projectile.localAI[0] % (Sentry ? 10 : 6) == 0)
        {
            Color ringCol = Overclocked ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan;
            EngineEffects.SpawnShockwave(Projectile.Center, 4f, Sentry ? 14f : (Overclocked ? 26f : 20f),
                ringCol * 0.72f, Color.White, 7, grounded: false);
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Vector3 light = Overclocked ? new Vector3(1.25f, 0.82f, 0.34f) : new Vector3(0.36f, 0.88f, 1.22f);
            Lighting.AddLight(Projectile.Center, Sentry ? light * 0.7f : light);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, Overclocked ? 300 : 210);
        target.AddBuff(BuffID.BrokenArmor, Overclocked ? 300 : 180);
        if (Overclocked)
            target.AddBuff(BuffID.OnFire3, 240);

        if (Main.netMode != NetmodeID.MultiplayerClient && target.boss && !Sentry)
            ColossusSystem.Instance?.NotifyBossHit(Projectile.owner, 18);

        if (!Main.dedServ)
        {
            Color accent = Overclocked ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan;
            BattleEffects.Burst(target.Center, accent, Sentry ? 10 : 18, Sentry ? 5.5f : 8.2f);
            BattleEffects.Kick(target.Center, Sentry ? 1.8f : 3.6f, 820f);
            EngineEffects.SpawnShockwave(target.Center, 8f, Sentry ? 32f : 52f, accent * 0.88f, Color.White, 10, grounded: false);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            Color accent = Overclocked ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan;
            BattleEffects.Sparks(Projectile.Center, Overclocked ? DustID.Torch : DustID.Electric,
                Sentry ? 8 : 14, Sentry ? 4f : 5.6f);
            EngineEffects.SpawnShockwave(Projectile.Center, 10f, Sentry ? 42f : (Overclocked ? 82f : 64f),
                accent, Color.White, 12, grounded: false);
            EngineEffects.SpawnDebris(Projectile.Center, Sentry ? 4 : 9, 2.5f, 7.5f,
                ColossusData.SteelDark, accent, -3.2f);
            EngineEffects.SpawnSmoke(Projectile.Center, Sentry ? 2 : 5, 16f, 1.4f,
                ColossusData.SteelDark, accent, 9f, 28);
        }

        if (Projectile.owner == Main.myPlayer && !Sentry)
        {
            int splash = (int)(Projectile.damage * (Overclocked ? 0.65f : 0.48f));
            Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<ColossusShockwave>(), splash, 7f, Projectile.owner,
                0f, Overclocked ? 1f : 0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Color outer = Overclocked ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan;
        Color core = Overclocked ? ColossusData.SiegeCore : ColossusData.PlasmaCore;
        float width = Sentry ? 8f : (Overclocked ? 16f : 13f);
        float len = Sentry ? 24f : (Overclocked ? 44f : 36f);

        if (Projectile.localAI[0] <= 9)
        {
            float flash = Projectile.localAI[0] <= 1
                ? 1f
                : MathHelper.Clamp(1f - (Projectile.localAI[0] - 1f) / 8f, 0f, 1f);
            Vector2 muzzle = _hasMuzzleOrigin ? _muzzleOrigin : Projectile.Center;
            EngineEffects.MuzzleFlash(muzzle, dir, outer, core,
                Sentry ? 32f : (Overclocked ? 66f : 52f), Sentry ? 10f : 16f, flash);
        }

        BattleEffects.Trail(Projectile, outer, width);
        EngineEffects.PixelBeam(Projectile.Center - dir * len, Projectile.Center + dir * 12f, outer, core, width, 1f);
        if (Overclocked)
            BattleEffects.Ring(Projectile.Center, 12f, ColossusData.GoldBright * 0.78f, 2f, 12);
        return false;
    }
}

// Secondary Fire Mode: Dramatic Quake-Lance Siege Strike superheavy beam.
// ai[0] = target X, ai[1] = target Y. Fires from shoulder emitter along a devastating piercing corridor.
public sealed class ColossusSiegeBeam : ModProjectile
{
    private const int BeamLife = 28;
    private const float MaxBeamLength = 1280f;
    private const float BeamHitWidth = 68f;

    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1500;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = BeamLife;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 7;
        Projectile.ArmorPenetration = 90;
    }

    private Vector2 GetAimDir()
    {
        Vector2 target = new(Projectile.ai[0], Projectile.ai[1]);
        Vector2 delta = target - Projectile.Center;
        if (!float.IsFinite(delta.LengthSquared()) || delta.LengthSquared() < 16f)
            return Projectile.velocity.SafeNormalize(Vector2.UnitX);
        return Vector2.Normalize(delta);
    }

    private Vector2 ComputeEndPoint(out Vector2 dir)
    {
        dir = GetAimDir();
        float desired = MathHelper.Clamp(Vector2.Distance(Projectile.Center, new Vector2(Projectile.ai[0], Projectile.ai[1])), 260f, MaxBeamLength);
        return Targeting.End(Projectile.Center, dir, Math.Max(desired, 720f));
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (!DoctrineTargetFilter.CanAffectNpc(target))
            return false;
        return Projectile.timeLeft > 4 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 end = ComputeEndPoint(out _);
        return Targeting.Hits(targetHitbox, Projectile.Center, end, BeamHitWidth);
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Vector2 end = ComputeEndPoint(out Vector2 dir);
        Projectile.rotation = dir.ToRotation();
        Projectile.direction = dir.X >= 0f ? 1 : -1;
        Projectile.spriteDirection = Projectile.direction;

        if (Projectile.localAI[0]++ == 0)
        {
            if (!Main.dedServ)
            {
                BattleEffects.Play("Overload", Projectile.Center, 0.98f, -0.34f);
                BattleEffects.Play("Hammer", end, 0.95f, -0.32f);
                BattleEffects.Kick(Projectile.Center, 10f, 1800f);
                BattleEffects.Kick(end, 10f, 1600f);
                EngineEffects.PulseAmbient(Projectile.Center, new Color(255, 198, 120), 0.22f, 1800f, 8, 0.88f);
                EngineEffects.SpawnShockwave(Projectile.Center, 16f, 92f, ColossusData.SiegeAmber, ColossusData.SiegeCore, 16, grounded: false);
                EngineEffects.SpawnShockwave(end, 22f, 195f, ColossusData.SiegeAmber, ColossusData.SiegeCore, 22, grounded: true);
                EngineEffects.SpawnScorch(end + Vector2.UnitY * 6f, 118f, ColossusData.SiegeAmber, 260);
                EngineEffects.SpawnDebris(end, 22, 4f, 11.5f, ColossusData.SteelDark, ColossusData.SiegeAmber, -6.2f);
                EngineEffects.SpawnSmoke(end - Vector2.UnitY * 8f, 12, 64f, 2.2f,
                    new Color(34, 34, 42), ColossusData.SiegeAmber, 14f, 52);
            }

            if (Projectile.owner == Main.myPlayer)
            {
                // Authoritative Siege Crater impact detonation + twin seismic ripples at impact site.
                int impactDmg = ColossusData.SiegeImpactDamage();
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), end, Vector2.Zero,
                    ModContent.ProjectileType<ColossusShockwave>(), impactDmg, 13f, Projectile.owner, 1f, 0f);
            }
        }

        if (!Main.dedServ)
        {
            float fade = MathHelper.Clamp(Projectile.timeLeft / (float)BeamLife, 0f, 1f);
            Lighting.AddLight(Projectile.Center, new Vector3(1.35f, 0.92f, 0.42f) * fade);
            Lighting.AddLight(end, new Vector3(1.4f, 0.86f, 0.38f) * fade);

            if (Projectile.timeLeft % (BattleEffects.Reduced ? 5 : 2) == 0)
            {
                float t = Main.rand.NextFloat(0.08f, 0.96f);
                Vector2 sample = Vector2.Lerp(Projectile.Center, end, t);
                BattleEffects.Sparks(sample, DustID.Torch, 2, 4.5f, 1.4f, dir * 3f);
                BattleEffects.Sparks(end, DustID.Electric, 2, 6f, 1.35f, -Vector2.UnitY * 3.5f);
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Ichor, 300);
        target.AddBuff(BuffID.Electrified, 360);
        target.AddBuff(BuffID.OnFire3, 360);
        if (Main.netMode != NetmodeID.MultiplayerClient && target.boss)
            ColossusSystem.Instance?.NotifyBossHit(Projectile.owner, 28);
        if (!Main.dedServ)
        {
            BattleEffects.Burst(target.Center, ColossusData.SiegeAmber, 16, 9f);
            EngineEffects.SpawnShockwave(target.Center, 12f, 68f, ColossusData.SiegeAmber, Color.White, 12, grounded: false);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 end = ComputeEndPoint(out Vector2 dir);
        float age = BeamLife - Projectile.timeLeft;
        float env = age < 3f
            ? MathHelper.Lerp(0.55f, 1.15f, age / 3f)
            : MathHelper.Clamp(Projectile.timeLeft / (float)(BeamLife - 3), 0f, 1f);

        float pulse = 0.88f + 0.12f * MathF.Sin(Main.GameUpdateCount * 1.4f);
        float mainW = 44f * env * pulse;
        float midW = 24f * env;
        float coreW = 10f * env;

        // Multi-tiered 2x2 pixel-snapped Quake-Lance beam: crimson outer corona -> siege amber body -> hot white-gold core.
        EngineEffects.PixelBeam(Projectile.Center, end, ColossusData.CrimsonLight * 0.9f, ColossusData.SiegeAmber, mainW, env * 0.82f);
        EngineEffects.PixelBeam(Projectile.Center, end, ColossusData.SiegeAmber, ColossusData.SiegeCore, midW, env);
        EngineEffects.PixelBeam(Projectile.Center, end, ColossusData.SiegeCore, Color.White, coreW, env);

        float flash = MathHelper.Clamp(1f - age / 10f, 0f, 1f);
        if (flash > 0.02f)
            EngineEffects.MuzzleFlash(Projectile.Center, dir, ColossusData.SiegeAmber, ColossusData.SiegeCore, 96f, 28f, flash);

        // Stepped compression collars marching down the lance barrel to the impact crater.
        float dist = Vector2.Distance(Projectile.Center, end);
        int collars = Math.Clamp((int)(dist / 130f), 2, 8);
        Vector2 perp = new(-dir.Y, dir.X);
        float drift = (Main.GameUpdateCount * 14f) % 130f;
        for (int i = 0; i < collars; i++)
        {
            float d = i * 130f + drift;
            if (d >= dist - 24f) continue;
            Vector2 p = Projectile.Center + dir * d;
            float half = (28f + (i % 2) * 8f) * env;
            BattleEffects.Line(p - perp * half, p + perp * half, ColossusData.PlasmaCore * (env * 0.78f), 4f);
        }

        // Impact flare box & concentric siege rings at endpoint.
        int flareSz = Math.Max(10, ((int)(54f * env) / 2) * 2);
        EngineEffects.PixelBox(end, flareSz, flareSz, ColossusData.SiegeCore * (env * BattleEffects.Flash));
        BattleEffects.Ring(end, 76f * (1.25f - env * 0.35f), ColossusData.SiegeAmber * env, 4f, 22);
        return false;
    }
}

// Reusable authoritative shockwave / crater / vent / touchdown detonation (zero tile destruction).
// ai[0]: 0 = Plasma splash, 1 = Siege Crater detonation, 2 = Touchdown slam, 3 = Thermal Overheat Vent pulse.
// ai[1]: 1f = Overclocked flag for mode 0.
public sealed class ColossusShockwave : ModProjectile
{
    private int Mode => (int)Projectile.ai[0];
    private bool Overclocked => Projectile.ai[1] >= 0.5f;

    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;

    public override void SetDefaults()
    {
        Projectile.width = 280;
        Projectile.height = 280;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 26;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.ArmorPenetration = 55;
    }

    private float Radius() => Mode switch
    {
        1 => 228f,
        2 => 185f,
        3 => 156f,
        _ => Overclocked ? 98f : 74f
    };

    private int Duration() => Mode switch
    {
        1 => 26,
        2 => 16,
        3 => 18,
        _ => 12
    };

    public override bool? CanHitNPC(NPC target)
    {
        if (!DoctrineTargetFilter.CanAffectNpc(target))
            return false;
        return null;
    }

    public override bool? CanDamage()
    {
        if (Mode == 1)
            return Projectile.timeLeft >= 18 || (Projectile.timeLeft is <= 11 and >= 8) ? null : false;
        return Projectile.timeLeft >= Duration() - 5 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = Radius();
        return Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= r * r;
    }

    public override void AI()
    {
        if (++Projectile.localAI[0] == 1)
        {
            Projectile.timeLeft = Duration();
            Projectile.localNPCHitCooldown = Mode == 1 ? 10 : -1;
            Projectile.ArmorPenetration = Mode == 1 ? 85 : (Mode == 3 ? 45 : 40);

            if (!Main.dedServ)
            {
                float r = Radius();
                if (Mode == 1)
                {
                    BattleEffects.Play("Burst", Projectile.Center, 0.96f, -0.32f);
                    BattleEffects.Burst(Projectile.Center, ColossusData.SiegeAmber, 34, 12f);
                    EngineEffects.SpawnShockwave(Projectile.Center, 24f, r, ColossusData.SiegeAmber, ColossusData.SiegeCore, 22, grounded: true);
                    EngineEffects.SpawnShockwave(Projectile.Center, 18f, r * 0.85f, ColossusData.CrimsonLight, Color.White, 18, grounded: false);
                }
                else if (Mode == 2)
                {
                    BattleEffects.Burst(Projectile.Center, ColossusData.GoldBright, 30, 11f);
                    EngineEffects.SpawnShockwave(Projectile.Center, 20f, r, ColossusData.GoldBright, ColossusData.PlasmaCore, 18, grounded: true);
                }
                else if (Mode == 3)
                {
                    BattleEffects.Play("Servo", Projectile.Center, 0.82f, -0.35f);
                    BattleEffects.Burst(Projectile.Center, ColossusData.PlasmaCyan, 24, 9f);
                    EngineEffects.SpawnShockwave(Projectile.Center, 14f, r, ColossusData.PlasmaCyan, ColossusData.PlasmaCore, 16, grounded: false);
                }
                else
                {
                    Color col = Overclocked ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan;
                    EngineEffects.SpawnShockwave(Projectile.Center, 8f, r, col, Color.White, 10, grounded: false);
                }
            }
        }
        else if (Mode == 1 && Projectile.timeLeft == 11 && !Main.dedServ)
        {
            BattleEffects.Play("Hammer", Projectile.Center, 0.72f, -0.36f);
            BattleEffects.Kick(Projectile.Center, 6.2f, 1200f);
            EngineEffects.SpawnShockwave(Projectile.Center, 36f, Radius() * 1.08f, ColossusData.GoldBright, Color.White, 14, grounded: true);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Mode == 1)
        {
            target.AddBuff(BuffID.Ichor, 240);
            target.AddBuff(BuffID.OnFire3, 300);
        }
        else if (Mode == 3)
        {
            target.AddBuff(BuffID.Electrified, 210);
            if (!target.boss && target.knockBackResist > 0f)
            {
                Vector2 push = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 9.5f * target.knockBackResist;
                target.velocity += push;
            }
        }
        else
        {
            target.AddBuff(BuffID.Electrified, 180);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        int max = Duration();
        int elapsed = max - Projectile.timeLeft;
        if (elapsed < 0) return false;

        float ratio = MathHelper.Clamp(elapsed / (float)max, 0f, 1f);
        float r = MathHelper.Lerp(14f, Radius(), 1f - MathF.Pow(1f - ratio, 2.1f));
        float fade = 1f - ratio;
        Color outer = Mode == 1 ? ColossusData.SiegeAmber
            : Mode == 2 ? ColossusData.GoldBright
            : Mode == 3 ? ColossusData.PlasmaCyan
            : (Overclocked ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan);

        BattleEffects.Ring(Projectile.Center, r, outer * fade, Mode == 1 ? 6f : 4f, 24);
        BattleEffects.Ring(Projectile.Center, r * 0.65f, Color.White * (fade * 0.85f), 2f, 20);
        return false;
    }
}
