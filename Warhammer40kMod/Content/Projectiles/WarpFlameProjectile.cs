using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Projectiles;

public class WarpFlameProjectile : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.aiStyle = -1;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.rotation += 0.25f;
        Lighting.AddLight(Projectile.Center, 0.75f, 0.15f, 0.85f);

        int d = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.Shadowflame, -Projectile.velocity.X * 0.1f, -Projectile.velocity.Y * 0.1f, 60, default, 1.25f);
        Main.dust[d].noGravity = true;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.ShadowFlame, 150);
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(2.8f, 2.8f);
            int d = Dust.NewDust(Projectile.Center, 4, 4, DustID.Shadowflame, vel.X, vel.Y, 60, default, 1.2f);
            Main.dust[d].noGravity = true;
        }
    }
}
