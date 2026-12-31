using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Projectiles;

public class ChaosBoltProjectile : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.aiStyle = -1;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.7f, 0.15f, 0.35f);

        int d = Dust.NewDust(Projectile.Center, 4, 4, DustID.CrimsonTorch, -Projectile.velocity.X * 0.12f, -Projectile.velocity.Y * 0.12f, 80, default, 1.15f);
        Main.dust[d].noGravity = true;
    }

    public override void OnKill(int timeLeft)
    {
        SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.45f, Pitch = 0.2f }, Projectile.Center);
        for (int i = 0; i < 10; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(3.2f, 3.2f);
            int d = Dust.NewDust(Projectile.Center, 6, 6, i % 2 == 0 ? DustID.CrimsonTorch : DustID.Shadowflame, vel.X, vel.Y, 80, default, 1.2f);
            Main.dust[d].noGravity = true;
        }
    }
}
