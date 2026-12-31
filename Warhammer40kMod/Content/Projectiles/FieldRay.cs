using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Content.Projectiles;

public enum RayKind { Las, Gauss, Melta, Sonic, Warp, Ember }

public sealed class FieldRay : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private RayKind Kind => (RayKind)(int)Projectile.ai[0];
    private bool Ray => Kind <= RayKind.Melta;
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * Projectile.localAI[1];
    private int Age => (int)Projectile.localAI[0];
    private Color Tint => Kind switch
    {
        RayKind.Las => new Color(251, 57, 75),
        RayKind.Gauss => new Color(140, 241, 46),
        RayKind.Melta => new Color(255, 125, 36),
        RayKind.Sonic => new Color(255, 100, 191),
        RayKind.Warp => new Color(158, 90, 255),
        _ => new Color(61, 226, 255)
    };

    internal static int DustFor(RayKind kind) => kind switch
    {
        RayKind.Las => DustID.RedTorch,
        RayKind.Gauss => DustID.GreenTorch,
        RayKind.Melta => DustID.Torch,
        RayKind.Sonic => DustID.PinkTorch,
        RayKind.Warp => DustID.PurpleTorch,
        _ => DustID.IceTorch
    };

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 8);
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1250;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 80;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => !Ray;

    public override bool? CanDamage() => Ray && Age > 2 ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Ray)
        {
            if (Kind != RayKind.Melta)
                return Targeting.Hits(targetHitbox, Projectile.Center, End, Kind == RayKind.Las ? 5 : 9);
            // The melta cone fans out. Sample independently clipped rays, even
            // at tile edges, so its wide end cannot reach through walls.
            for (int i = -4; i <= 4; i++)
            {
                Vector2 endpoint = Targeting.End(Projectile.Center, Aim.RotatedBy(i * .052f), 225);
                if (Targeting.Hits(targetHitbox, Projectile.Center, endpoint, 14)) return true;
            }
            return false;
        }

        if (Kind == RayKind.Sonic)
        {
            float radius = 13 + Age * 1.05f;
            Vector2 tangent = new Vector2(-Aim.Y, Aim.X) * radius;
            return Targeting.Hits(targetHitbox, Projectile.Center - tangent, Projectile.Center + tangent, 18)
                && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
        }
        return null;
    }

    private void Ignite()
    {
        if (Ray)
        {
            Projectile.timeLeft = Kind == RayKind.Melta ? 11 : 7;
            Projectile.ArmorPenetration = Kind switch { RayKind.Gauss => 40, RayKind.Melta => 23, _ => 2 };
            Projectile.localAI[1] = Projectile.Distance(Targeting.End(Projectile.Center, Aim,
                Kind switch { RayKind.Las => 870, RayKind.Gauss => 1100, _ => 225 }));
            BattleEffects.Sparks(End, DustFor(Kind), 7, 3.7f);
        }
        else
        {
            Projectile.DamageType = DamageClass.Magic;
            Projectile.tileCollide = true;
            Projectile.timeLeft = Kind switch { RayKind.Sonic => 47, RayKind.Warp => 36, _ => 32 };
            if (Kind is RayKind.Warp or RayKind.Ember) Projectile.penetrate = 1;
        }
        if (Kind != RayKind.Ember)
            BattleEffects.Play(Kind.ToString(), Projectile.Center, .59f);
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0) Ignite();
        Projectile.rotation = Aim.ToRotation();
        if (Kind == RayKind.Ember && Age > 6 && Age % 3 == 0)
        {
            var (index, _) = Targeting.Pair(Projectile.Center, Aim, 350);
            if (index >= 0)
            {
                Vector2 desired = Projectile.DirectionTo(Main.npc[index].Center) * 13f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, .42f);
            }
        }

        if (Main.dedServ) return;
        if (Ray && Age < 3)
            for (float d = 0; d < Projectile.localAI[1]; d += 40)
                Lighting.AddLight(Projectile.Center + Aim * d, Tint.ToVector3() * (.66f * BattleEffects.Flash));
        if (!Ray || Kind == RayKind.Melta)
        {
            Lighting.AddLight(Projectile.Center, Tint.ToVector3() * .65f);
            if (Age % 2 == 0) BattleEffects.Sparks(Projectile.Center, DustFor(Kind), 2, 2);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float distance = Projectile.Distance(target.Center);
        if (Kind == RayKind.Melta && distance < 123) modifiers.SourceDamage *= 1.68f;
        if (Kind == RayKind.Gauss && target.HasBuff(BuffID.Ichor)) modifiers.SourceDamage *= 1.18f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        switch (Kind)
        {
            case RayKind.Gauss: target.AddBuff(BuffID.Ichor, 180); break;
            case RayKind.Melta: target.AddBuff(BuffID.OnFire3, 280); break;
            case RayKind.Warp:
            case RayKind.Ember: target.AddBuff(BuffID.ShadowFlame, 240); break;
            case RayKind.Sonic: target.AddBuff(BuffID.Confused, 90); break;
        }
        BattleEffects.Sparks(target.Center, DustFor(Kind), 6, 4);
    }

    public override void OnKill(int timeLeft)
    {
        if (Kind != RayKind.Warp) return;
        BattleEffects.Burst(Projectile.Center, Tint);
        if (Projectile.owner != Main.myPlayer) return;
        for (int i = -1; i <= 1; i++)
            Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center - Aim * 4, Aim.RotatedBy(i * .97f) * 9,
                Type, (int)(Projectile.damage * .61f), 2, Projectile.owner, (int)RayKind.Ember);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 start = Projectile.Center;
        if (Ray)
        {
            float alpha = Math.Min(1, Projectile.timeLeft / 7f);
            if (Kind == RayKind.Melta)
            {
                for (int i = -4; i <= 4; i++)
                {
                    Vector2 tip = Targeting.End(start, Aim.RotatedBy(i * .052f), 225);
                    BattleEffects.Beam(start, tip, Tint, (11 - Math.Abs(i) * 1.3f) * alpha, .6f * alpha);
                }
            }
            else
            {
                if (Kind == RayKind.Gauss)
                {
                    Vector2 side = new(-Aim.Y, Aim.X);
                    for (int i = 18; i < Projectile.localAI[1] - 18; i += 32)
                    {
                        Vector2 c = start + Aim * i;
                        float s = 7 * MathF.Sin(Age + i);
                        BattleEffects.Line(c - side * s, c + Aim * 16 + side * s, Tint * alpha, 2);
                    }
                }
                BattleEffects.Beam(start, End, Tint, (Kind == RayKind.Las ? 4 : 7) * alpha, alpha);
            }
            return false;
        }

        if (Kind == RayKind.Sonic)
        {
            for (int i = 0; i < 3; i++)
            {
                float r = 18 + Age * 1.23f - i * 4;
                BattleEffects.Ring(start - Aim * (r + i * 13), r, Color.Lerp(Tint, Color.White, i * .24f) * (1 - i * .23f),
                    4-i, 14, Projectile.rotation - 1.03f, 2.06f);
            }
        }
        else
        {
            BattleEffects.Trail(Projectile, Tint, Kind == RayKind.Warp ? 11 : 5);
            BattleEffects.Ring(start, Kind == RayKind.Warp ? 10 : 5, Tint, 3, 9, Age * .09f);
            BattleEffects.Line(start - Aim * 4, start + Aim * 4, Color.White, 5);
        }
        return false;
    }
}
