using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Content.Projectiles;

// Directional thruster dash assault wake: travels with the dashing Astartes / Terminator,
// hits each enemy at most once, grants brief contact grace on hit, and renders a crisp 2x2 shock chevron.
public sealed class ThrusterDashWake : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/Thruster";
    private bool Heavy => Projectile.ai[0] > 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 48;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 14;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 10;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            int dur = (int)Projectile.ai[1];
            if (dur > 0 && dur <= 24)
                Projectile.timeLeft = dur;
            if (Heavy)
            {
                Projectile.width = 56;
                Projectile.height = 56;
                Projectile.ArmorPenetration = 22;
            }
        }

        if (Projectile.owner < 0 || Projectile.owner >= Main.maxPlayers)
        {
            Projectile.Kill();
            return;
        }

        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.ghost || owner.mount.Active || owner.GetModPlayer<WalkerPilot>().Model != Order.None)
        {
            Projectile.Kill();
            return;
        }

        // Only the owning peer enforces early dash-end termination (avoids MP server race where
        // SyncProjectile arrives ahead of ArmorNetOp.Dash or server DashTimer finishes 1 tick early).
        var armor = owner.GetModPlayer<PowerArmor>();
        if (Projectile.owner == Main.myPlayer && !armor.IsDashing && Projectile.timeLeft > 2)
        {
            Projectile.Kill();
            return;
        }

        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
        Projectile.Center = owner.Center + dir * (Heavy ? 12f : 10f);
        Projectile.rotation = dir.ToRotation();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!projHitbox.Intersects(targetHitbox))
            return false;
        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(Heavy ? BuffID.Electrified : BuffID.OnFire3, Heavy ? 180 : 120);
        if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
            Main.player[Projectile.owner].GetModPlayer<PowerArmor>().GrantDashContactGrace();

        if (!Main.dedServ)
        {
            BattleEffects.Sparks(target.Center, Heavy ? DustID.Electric : DustID.Torch, 8, 4.2f, 1.2f);
            BattleEffects.Kick(target.Center, Heavy ? 3.2f : 2f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = MathHelper.Clamp(Projectile.timeLeft / 8f, 0f, 1f) * BattleEffects.Flash;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 nose = Projectile.Center + dir * (Heavy ? 18f : 14f);

        Color outline = Heavy ? new Color(24, 19, 30) : new Color(17, 19, 39);
        Color mid = Heavy ? new Color(35, 172, 232) : new Color(255, 168, 72);
        Color core = Heavy ? new Color(143, 255, 252) : new Color(255, 232, 168);

        // Crisp 2x2 stepped shock chevron at the leading edge of the dash.
        int wingSteps = Heavy ? 6 : 5;
        for (int s = 0; s < wingSteps; s++)
        {
            float distBack = s * 4f;
            float spread = 4f + s * 4f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 pt = nose - dir * distBack + perp * (side * spread);
                DrawPixelBlock(pt, 6, 6, outline * (fade * 0.72f));
                DrawPixelBlock(pt, 4, 4, (s < 2 ? core : mid) * (fade * (1f - s * 0.12f)));
            }
        }
        DrawPixelBlock(nose, 6, 6, core * fade);

        return false;
    }

    private static void DrawPixelBlock(Vector2 worldCenter, int w, int h, Color color)
    {
        Vector2 screen = worldCenter - Main.screenPosition;
        float x = MathF.Floor((screen.X - w * 0.5f) * 0.5f) * 2f;
        float y = MathF.Floor((screen.Y - h * 0.5f) * 0.5f) * 2f;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, new Vector2(x, y),
            new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None);
    }
}

// Radial dive-slam touchdown blast: scales radius & visuals with dive height and Astartes/Terminator armor tier.
public sealed class ThrusterSlamWave : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/Thruster";
    private bool Heavy => Projectile.ai[0] > 0.5f;
    private float FallRatio => MathHelper.Clamp(Projectile.ai[1], 0f, 1f);
    private float MaxRadius => (Heavy ? 142f : 104f) + FallRatio * (Heavy ? 38f : 32f);

    public override void SetDefaults()
    {
        Projectile.width = 240;
        Projectile.height = 180;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 16;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 14;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            if (Heavy)
                Projectile.ArmorPenetration = 28;
        }
        if (!Main.dedServ)
        {
            float glow = Projectile.timeLeft / 16f;
            Lighting.AddLight(Projectile.Center, Heavy
                ? new Vector3(0.32f, 0.76f, 0.96f) * glow
                : new Vector3(0.95f, 0.58f, 0.24f) * glow);
        }
    }

    public override bool? CanDamage() => Projectile.timeLeft >= 11 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = MaxRadius;
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        if (Projectile.Center.DistanceSQ(closest) > r * r)
            return false;
        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(Heavy ? BuffID.Electrified : BuffID.OnFire3, Heavy ? 240 : 180);
        if (!Main.dedServ)
            BattleEffects.Sparks(target.Center, Heavy ? DustID.Electric : DustID.Torch, 6, 3.8f, 1.2f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        ThrusterSlamArt.DrawSlamWave(
            Projectile.Center,
            Projectile.timeLeft,
            MaxRadius,
            Heavy,
            FallRatio,
            Projectile.whoAmI);
        return false;
    }
}

// Twin outward ground-hugging thermal/seismic shock ripples emitted on Dive-Slam landing.
public sealed class ThrusterGroundRipple : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/Thruster";
    private bool Heavy => Projectile.ai[0] > 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 24;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 18;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 14;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            if (Heavy)
            {
                Projectile.timeLeft = 22;
                Projectile.ArmorPenetration = 24;
            }
        }

        // Follow gentle slopes / 1-tile steps and stop cleanly against solid walls.
        Vector2 next = Projectile.position + new Vector2(Projectile.velocity.X, 0f);
        int climb = 0;
        while (Collision.SolidCollision(next, Projectile.width, Projectile.height) && climb++ < 18)
            next.Y -= 1f;
        if (climb > 18)
        {
            Projectile.Kill();
            return;
        }
        for (int i = 0; i < 16 && !Collision.SolidCollision(next + Vector2.UnitY, Projectile.width, Projectile.height, acceptTopSurfaces: true); i++)
            next.Y += 1f;

        Projectile.position = next;

        if (!Main.dedServ && Projectile.timeLeft % 3 == 0)
        {
            BattleEffects.Sparks(Projectile.Bottom, Heavy ? DustID.Electric : DustID.Torch, 2, 2.2f, 1.0f, -Vector2.UnitY * 2.8f);
            Lighting.AddLight(Projectile.Center, Heavy ? new Vector3(0.24f, 0.62f, 0.85f) : new Vector3(0.85f, 0.48f, 0.18f));
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float height = Heavy ? 46f : 34f;
        return Targeting.Hits(targetHitbox, Projectile.Bottom, Targeting.End(Projectile.Bottom, -Vector2.UnitY, height), 18f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(Heavy ? BuffID.Electrified : BuffID.OnFire3, Heavy ? 180 : 120);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        int dir = Projectile.velocity.X >= 0f ? 1 : -1;
        float fallRatio = MathHelper.Clamp(Projectile.ai[1], 0f, 1f);
        ThrusterSlamArt.DrawGroundRipple(
            Projectile.Bottom,
            dir,
            Projectile.timeLeft,
            Heavy,
            fallRatio,
            Projectile.whoAmI);
        return false;
    }
}
