using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Content.Projectiles;

public enum Payload { Spine, Acid, Rune, Echo, Blood, Gauss, Prism, Feather, Scythe, Mire }

public sealed class HostileVolley : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    private Payload Mode => (Payload)(int)Projectile.ai[0];
    private float Age => Projectile.localAI[0];

    internal static Color Tint(Payload payload) => payload switch
    {
        Payload.Spine => new Color(255, 189, 115),
        Payload.Acid or Payload.Mire => new Color(180, 229, 61),
        Payload.Blood => new Color(255, 65, 51),
        Payload.Rune => new Color(115, 189, 255),
        Payload.Gauss => new Color(72, 255, 118),
        Payload.Echo => new Color(249, 131, 215),
        Payload.Feather => new Color(86, 204, 255),
        Payload.Scythe => new Color(255, 156, 91),
        _ => new Color(199, 118, 254)
    };

    internal static void Fire(NPC origin, Vector2 muzzle, Vector2 velocity, Payload kind, int damage,
        int count = 1, float separation = .13f, float curve = 0, float gravity = 0)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        for (int i = 0; i < count; i++)
        {
            Vector2 v = velocity.RotatedBy((i - (count-1)*.5f) * separation);
            Projectile.NewProjectile(origin.GetSource_FromAI(), muzzle, v, ModContent.ProjectileType<HostileVolley>(),
                damage, 1, Main.myPlayer, (int)kind, curve, gravity);
        }
    }

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 170;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            switch (Mode)
            {
                case Payload.Mire:
                    Projectile.tileCollide = false;
                    Projectile.penetrate = -1;
                    Projectile.timeLeft = 167;
                    break;
                case Payload.Echo:
                    Projectile.timeLeft = 92;
                    break;
                case Payload.Scythe:
                    Projectile.timeLeft = 128;
                    break;
            }
        }
        if (Projectile.ai[1] != 0 && Age < 62)
            Projectile.velocity = Projectile.velocity.RotatedBy(Projectile.ai[1]);
        if (Projectile.ai[2] != 0) Projectile.velocity.Y = Math.Min(14, Projectile.velocity.Y + Projectile.ai[2]);
        if (Mode == Payload.Feather && Age < 44) Projectile.velocity *= 1.022f;

        Projectile.rotation = Mode is Payload.Rune or Payload.Prism or Payload.Scythe
            ? Projectile.rotation + .22f : Projectile.velocity.ToRotation();
        if (Main.dedServ) return;
        Color tint = Tint(Mode);
        Lighting.AddLight(Projectile.Center, tint.ToVector3() * .46f);
        if (Mode == Payload.Mire && Age % 7 == 0)
            BattleEffects.Sparks(Projectile.Center + new Vector2(Main.rand.Next(-25,26),0), DustID.CursedTorch,
                2, 1.3f, .85f, -Vector2.UnitY * .78f);
    }

    public override bool? CanDamage() => Mode == Payload.Mire && (Age < 19 || Projectile.timeLeft < 16) ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Mode == Payload.Mire)
            return targetHitbox.Intersects(new Rectangle((int)Projectile.Center.X - 30, (int)Projectile.Center.Y - 5, 60, 10));
        if (Mode == Payload.Echo)
        {
            Vector2 axis = new Vector2(-Projectile.velocity.Y, Projectile.velocity.X).SafeNormalize(Vector2.UnitY) * WaveSize;
            return Targeting.Hits(targetHitbox, Projectile.Center - axis, Projectile.Center + axis, 11)
                && Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
        }
        return null;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Mode != Payload.Acid || oldVelocity.Y <= 0 || Projectile.velocity.Y == oldVelocity.Y) return true;
        Projectile.ai[0] = (int)Payload.Mire;
        Projectile.ai[1] = Projectile.ai[2] = 0;
        Projectile.localAI[0] = 0;
        Projectile.velocity = Vector2.Zero;
        Projectile.netUpdate = true;
        return false;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        int status = Mode switch
        {
            Payload.Acid or Payload.Mire => BuffID.Poisoned,
            Payload.Blood or Payload.Scythe => BuffID.Bleeding,
            Payload.Gauss => BuffID.BrokenArmor,
            Payload.Spine => BuffID.Venom,
            Payload.Echo => BuffID.Slow,
            Payload.Feather or Payload.Prism => BuffID.ShadowFlame,
            _ => BuffID.OnFire
        };
        target.AddBuff(status, Mode is Payload.Echo or Payload.Spine or Payload.Gauss ? 66 : 135);
    }

    private float WaveSize => 11 + Math.Min(26, Age * .44f);

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 p = Projectile.Center;
        float angle = Projectile.rotation;
        Vector2 dir = angle.ToRotationVector2();
        Color c = Tint(Mode);
        if (Mode == Payload.Mire)
        {
            float opacity = Math.Min(1, Math.Min(Age, Projectile.timeLeft) / 19);
            BattleEffects.Beam(p - new Vector2(30, 0), p + new Vector2(30, 0), c, 7, opacity);
            return false;
        }
        if (Mode == Payload.Echo)
        {
            BattleEffects.Ring(p - dir * WaveSize, WaveSize, c, 4, 14, angle-.98f, 1.96f);
            BattleEffects.Ring(p - dir * (WaveSize + 7), WaveSize, Color.White * .69f, 2, 14, angle-.98f, 1.96f);
            return false;
        }
        BattleEffects.Trail(Projectile, c, Mode == Payload.Gauss ? 4 : 6);
        switch (Mode)
        {
            case Payload.Rune:
            case Payload.Prism:
                BattleEffects.Ring(p, 9, c, 3, Mode == Payload.Rune ? 3 : 4, angle);
                BattleEffects.Ring(p, 4, Color.White, 3, 4, -angle);
                break;
            case Payload.Scythe:
                BattleEffects.Ring(p, 12, c, 5, 14, angle, 3.2f);
                BattleEffects.Line(p-dir*10,p+dir*10,Color.White,2);
                break;
            case Payload.Spine:
            case Payload.Feather:
                BattleEffects.Beam(p-dir*11,p+dir*10,c,5);
                BattleEffects.Line(p-dir.RotatedBy(.52f)*10,p,c,3);
                BattleEffects.Line(p-dir.RotatedBy(-.52f)*10,p,c,3);
                break;
            default:
                BattleEffects.Beam(p-dir*6,p+dir*5,c,Mode==Payload.Gauss?6:11);
                break;
        }
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Mode != Payload.Mire && !Main.dedServ)
            BattleEffects.Burst(Projectile.Center, Tint(Mode), 7, 3);
    }
}
