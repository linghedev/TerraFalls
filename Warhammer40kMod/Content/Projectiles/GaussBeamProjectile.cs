using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Projectiles;

public class GaussBeamProjectile : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 8;
        Projectile.aiStyle = -1;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.12f, 0.95f, 0.35f);

        int d = Dust.NewDust(Projectile.Center, 4, 4, DustID.CursedTorch, -Projectile.velocity.X * 0.08f, -Projectile.velocity.Y * 0.08f, 60, Color.LimeGreen, 1.0f);
        Main.dust[d].noGravity = true;
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 10; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(3.5f, 3.5f);
            int d = Dust.NewDust(Projectile.Center, 4, 4, DustID.CursedTorch, vel.X, vel.Y, 50, Color.LimeGreen, 1.25f);
            Main.dust[d].noGravity = true;
        }
    }
}
