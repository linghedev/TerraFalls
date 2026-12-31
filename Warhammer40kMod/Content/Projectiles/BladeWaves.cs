using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Content.Projectiles;

public sealed class PowerArc : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/PowerSword";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 28;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        float flash = BattleEffects.Flash;
        Lighting.AddLight(Projectile.Center, .1f * flash, .48f * flash, .72f * flash);
        if (Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
            ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.IceTorch, 1, 2.2f, 0.6f, 0.9f);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        var v = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * 23;
        return Targeting.Hits(targetHitbox, Projectile.Center - v, Projectile.Center + v, 13)
            && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float flash = BattleEffects.Flash;
        for (int i = 0; i < 4; i++)
        {
            float a = .96f - i * .09f;
            var at = Projectile.Center - dir * (30 + i * 3);
            Color col = i == 0 ? Color.White * flash : Color.DeepSkyBlue * ((1f - i * .22f) * (0.65f + 0.35f * flash));
            BattleEffects.Ring(at, 30, col, i == 0 ? 3 : 2, 16, dir.ToRotation() - a, a * 2);
        }
        return false;
    }
}

public sealed class SeismicWave : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/ThunderHammer";

    // ai[0]: charge ratio 0..1 (0 for Dreadnought stomp & quick ThunderHammer tap)
    private float Charge => Math.Clamp(Projectile.ai[0], 0f, 1f);
    private float CrestHeight => 57f + 18f * Charge;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 12);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 18;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 48;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 18;
        Projectile.tileCollide = false;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            if (Charge > 0f)
                Projectile.timeLeft += (int)(16f * Charge);
            BattleEffects.Play("Hammer", Projectile.Center, .64f, -.04f * Charge);
            BattleEffects.Kick(Projectile.Center, 4.2f + 1.4f * Charge);
        }
        Projectile.localAI[0]++;

        // Track slopes and single-tile steps without phasing through a full wall.
        Vector2 next = Projectile.position + Vector2.UnitX * Projectile.velocity.X;
        int climb = 0;
        while (Collision.SolidCollision(next, 14, 18) && climb++ < 18) next.Y -= 1;
        if (climb > 18) { Projectile.Kill(); return; }
        for (int i = 0; i < 16 && !Collision.SolidCollision(next + Vector2.UnitY, 14, 18, true); i++) next.Y++;
        Projectile.position = next;

        if (!Main.dedServ)
        {
            int sparkInterval = BattleEffects.Reduced ? 5 : 3;
            if (Projectile.timeLeft % sparkInterval == 0)
            {
                Vector2 travel = new(MathF.Sign(Projectile.velocity.X) * 0.45f, -1f);
                ArsenalFx.DirectionalSparks(Projectile.Bottom, travel, DustID.Electric, Charge >= 0.5f ? 4 : 3, 4.2f, 0.55f, 1.1f);
                if (Charge >= 0.5f)
                    ArsenalFx.DirectionalSparks(Projectile.Bottom, -Vector2.UnitY, DustID.Stone, 2, 3.2f, 0.8f, 0.95f, gravity: true);
            }
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, (.26f + .1f * Charge) * flash, (.48f + .18f * Charge) * flash, (.82f + .2f * Charge) * flash);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Targeting.Hits(targetHitbox, Projectile.Bottom, Targeting.End(Projectile.Center, -Vector2.UnitY, CrestHeight), 24f + 6f * Charge);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        BattleEffects.Burst(target.Center, Color.LightBlue, Charge >= 0.5f ? 12 : 9, 5.8f);
        target.AddBuff(BuffID.Electrified, 210 + (int)(60f * Charge));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        float flash = BattleEffects.Flash;
        float dir = Projectile.velocity.X >= 0f ? 1f : -1f;
        Vector2 foot = Projectile.Bottom;

        // Ground fissure wake along oldPos
        Vector2 wakePrev = foot;
        for (int i = 0; i < Projectile.oldPos.Length; i++)
        {
            if (Projectile.oldPos[i] == Vector2.Zero) break;
            float f = (1f - i / (float)Projectile.oldPos.Length) * fade;
            Vector2 wakeNext = Projectile.oldPos[i] + new Vector2(Projectile.width * 0.5f, Projectile.height);
            ArsenalFx.PixelLine(wakePrev, wakeNext, new Color(24, 52, 128) * (f * 0.85f), 8f * f);
            ArsenalFx.PixelLine(wakePrev - Vector2.UnitY * 2f, wakeNext - Vector2.UnitY * 2f,
                new Color(74, 192, 255) * (f * 0.9f * flash), 4f * f);
            wakePrev = wakeNext;
        }

        // Forward-leaning jagged seismic spire (15Hz discrete jitter, 3-tier shading)
        Vector2 crestTop = foot + new Vector2(dir * (10f + 6f * Charge), -CrestHeight * (0.78f + 0.22f * fade));
        int seed = Projectile.whoAmI * 29 + (Projectile.timeLeft / 3) * 19;
        ArsenalFx.JaggedBolt(foot, crestTop, new Color(36, 132, 242), Color.LightCyan, 4f + 2f * Charge, 7f, seed, 6, fade);

        // Trailing secondary arc on charged waves
        if (Charge >= 0.45f)
        {
            Vector2 subFoot = foot - Vector2.UnitX * (dir * 14f);
            Vector2 subTop = subFoot + new Vector2(dir * 4f, -CrestHeight * 0.55f);
            ArsenalFx.JaggedBolt(subFoot, subTop, new Color(46, 152, 248), Color.White, 2f, 5f, seed + 7, 4, fade * 0.8f);
        }

        return false;
    }
}

public sealed class StormJavelin : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/StormLance";
    public override void SetStaticDefaults() => BattleEffects.History(Type, 10);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 80;
        Projectile.ArmorPenetration = 28;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
        float flash = BattleEffects.Flash;
        Lighting.AddLight(Projectile.Center, .32f * flash, .47f * flash, .91f * flash);
        if (Main.rand.NextBool(BattleEffects.Reduced ? 3 : 2))
            BattleEffects.Sparks(Projectile.Center, DustID.PurpleTorch, 2, 2.2f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        BattleEffects.Trail(Projectile, Color.MediumPurple, 9);
        lightColor = Color.White;
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.myPlayer != Projectile.owner) return;
        var origin = Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 4;
        Projectile.NewProjectile(Projectile.GetSource_Death(), origin, Vector2.Zero, ModContent.ProjectileType<StormNova>(),
            (int)(Projectile.damage * .72f), 6, Projectile.owner);
    }
}

public sealed class StormNova : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/StormLance";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 310;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 18;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ArmorPenetration = 24;
    }

    private float Radius => Math.Min(150, 8 + (18 - Projectile.timeLeft) * 12);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= Radius * Radius &&
        Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);

    public override void AI()
    {
        if (Projectile.timeLeft == 18)
        {
            BattleEffects.Play("Hammer", Projectile.Center, .6f, .18f);
            BattleEffects.Burst(Projectile.Center, Color.Cyan, 20, 10);
            BattleEffects.Kick(Projectile.Center, 4.2f);
        }
        float flash = BattleEffects.Flash;
        Lighting.AddLight(Projectile.Center, .59f * flash, .34f * flash, .95f * flash);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Math.Min(1, Projectile.timeLeft / 8f);
        float flash = BattleEffects.Flash;
        BattleEffects.Ring(Projectile.Center, Radius, Color.MediumPurple * fade, 5, 32);
        BattleEffects.Ring(Projectile.Center, Radius * .9f, Color.LightCyan * (fade * flash), 2, 32);
        for (int i = 0; i < 6; i++)
        {
            Vector2 v = (i * MathHelper.TwoPi / 6 + .016f * Radius).ToRotationVector2();
            Vector2 p = Projectile.Center + v * Radius;
            BattleEffects.Beam(p, p - v.RotatedBy(i % 2 == 0 ? .53f : -.53f) * 26, Color.DeepSkyBlue, 5, fade);
        }
        return false;
    }
}
