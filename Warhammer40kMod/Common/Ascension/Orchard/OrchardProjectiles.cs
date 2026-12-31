using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Scoped hostile projectile for all Orchard encounter attacks.
/// Every variant has a distinct 2x2 coarse-pixel silhouette and applies Orchard Rot on hit.
/// </summary>
public sealed class OrchardHazardProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    private OrchardHazardKind Kind => (OrchardHazardKind)(int)Projectile.ai[0];
    private int Age => (int)Projectile.localAI[0];

    internal static void Fire(NPC origin, Vector2 from, Vector2 velocity, OrchardHazardKind kind, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        Projectile.NewProjectile(
            origin.GetSource_FromAI("wh40k_orchard"),
            from,
            velocity,
            ModContent.ProjectileType<OrchardHazardProj>(),
            damage,
            1f,
            Main.myPlayer,
            (int)kind);
    }

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 190;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            switch (Kind)
            {
                case OrchardHazardKind.Stinger:
                    Projectile.tileCollide = false;
                    Projectile.timeLeft = 140;
                    break;
                case OrchardHazardKind.SporeOrb:
                    Projectile.tileCollide = false;
                    Projectile.timeLeft = 175;
                    break;
                case OrchardHazardKind.GlassShard:
                    Projectile.tileCollide = true;
                    Projectile.timeLeft = 165;
                    break;
                case OrchardHazardKind.SapGlob:
                    Projectile.tileCollide = true;
                    Projectile.timeLeft = 180;
                    break;
                case OrchardHazardKind.MirePool:
                    Projectile.tileCollide = false;
                    Projectile.penetrate = -1;
                    Projectile.timeLeft = 160;
                    break;
            }
        }

        switch (Kind)
        {
            case OrchardHazardKind.Stinger:
                if (Age < 30) Projectile.velocity *= 1.022f;
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            case OrchardHazardKind.RootThorn:
                Projectile.velocity.Y = MathF.Min(11f, Projectile.velocity.Y + 0.22f);
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            case OrchardHazardKind.SporeOrb:
                Projectile.rotation += 0.08f;
                break;
            case OrchardHazardKind.GlassShard:
                Projectile.velocity.Y = MathF.Min(14f, Projectile.velocity.Y + 0.14f);
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            case OrchardHazardKind.SapGlob:
                Projectile.velocity.Y = MathF.Min(12f, Projectile.velocity.Y + 0.24f);
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            case OrchardHazardKind.MirePool:
                Projectile.velocity = Vector2.Zero;
                break;
        }

        if (!Main.dedServ)
        {
            Color light = Kind switch
            {
                OrchardHazardKind.Stinger => OrchardPalette.DangerAmber,
                OrchardHazardKind.GlassShard => OrchardPalette.GlassLight,
                _ => OrchardPalette.BlightBright
            };
            Lighting.AddLight(Projectile.Center, light.ToVector3() * 0.42f);
        }
    }

    public override bool? CanDamage()
    {
        if (Kind == OrchardHazardKind.MirePool && (Age < 18 || Projectile.timeLeft < 18))
            return false;
        return null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Kind == OrchardHazardKind.MirePool)
        {
            Rectangle pool = new((int)Projectile.Center.X - 36, (int)Projectile.Center.Y - 8, 72, 14);
            return targetHitbox.Intersects(pool);
        }
        return null;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Kind == OrchardHazardKind.SapGlob && oldVelocity.Y > 0f)
        {
            Projectile.ai[0] = (int)OrchardHazardKind.MirePool;
            Projectile.localAI[0] = 0;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 160;
            Projectile.netUpdate = true;
            return false;
        }
        return true;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        float rot = Kind switch
        {
            OrchardHazardKind.Stinger => 14f,
            OrchardHazardKind.GlassShard => 12f,
            OrchardHazardKind.MirePool => 8f,
            _ => 11f
        };
        OrchardSystem.Instance.AddPlayerRot(target, rot);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        Vector2 c = Projectile.Center;
        float rot = Projectile.rotation;
        Vector2 dir = rot.ToRotationVector2();
        float flash = BattleEffects.Flash;

        switch (Kind)
        {
            case OrchardHazardKind.Stinger:
                // Sharp glowing amber-crimson stinger lance with dark silhouette & trail
                BattleEffects.Trail(Projectile, OrchardPalette.DangerAmber, 5f);
                OrchardPx.WorldOutlinedLine(sb, c - dir * 16f, c + dir * 14f, OrchardPalette.DangerCrimson, OrchardPalette.Ink, 6f);
                OrchardPx.WorldLine(sb, c - dir * 8f, c + dir * 12f, OrchardPalette.DangerCore * flash, 2f);
                break;

            case OrchardHazardKind.RootThorn:
                OrchardPx.WorldOutlinedLine(sb, c - dir * 10f, c + dir * 10f, OrchardPalette.BarkLight, OrchardPalette.Ink, 6f);
                OrchardPx.WorldBox(sb, c + dir * 6f, 6f, 6f, OrchardPalette.BlightBright);
                break;

            case OrchardHazardKind.SporeOrb:
                OrchardPx.WorldOutlinedBox(sb, c, 14f, 14f, OrchardPalette.BlightDark, OrchardPalette.Ink, rot);
                OrchardPx.WorldBox(sb, c, 10f, 10f, OrchardPalette.BlightBright, rot);
                OrchardPx.WorldBox(sb, c, 4f, 4f, OrchardPalette.DangerCore * flash);
                break;

            case OrchardHazardKind.GlassShard:
                // Jagged falling corrupted greenhouse pane
                BattleEffects.Trail(Projectile, OrchardPalette.GlassMid, 4f);
                OrchardPx.WorldOutlinedLine(sb, c - dir * 14f, c + dir * 14f, OrchardPalette.GlassMid, OrchardPalette.Ink, 8f);
                OrchardPx.WorldLine(sb, c - dir * 10f, c + dir * 12f, OrchardPalette.GlassLight, 4f);
                OrchardPx.WorldBox(sb, c + dir * 10f, 4f, 4f, OrchardPalette.DangerCore * flash);
                break;

            case OrchardHazardKind.SapGlob:
                OrchardPx.WorldOutlinedBox(sb, c, 12f, 12f, OrchardPalette.BlightMid, OrchardPalette.Ink);
                OrchardPx.WorldBox(sb, c, 6f, 6f, OrchardPalette.DangerAmber);
                break;

            case OrchardHazardKind.MirePool:
                float alpha = MathHelper.Clamp(Math.Min(Age, Projectile.timeLeft) / 18f, 0f, 1f);
                OrchardPx.WorldBox(sb, c, 76f, 10f, OrchardPalette.Ink * (0.85f * alpha));
                OrchardPx.WorldBox(sb, c, 70f, 6f, OrchardPalette.BlightMid * alpha);
                OrchardPx.WorldBox(sb, c - Vector2.UnitY * 2f, 46f, 2f, OrchardPalette.BlightBright * alpha);
                break;
        }
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || Kind == OrchardHazardKind.MirePool) return;
        Color burst = Kind == OrchardHazardKind.GlassShard ? OrchardPalette.GlassLight : OrchardPalette.BlightBright;
        BattleEffects.Burst(Projectile.Center, burst, 6, 3.2f);
    }
}

/// <summary>
/// Promethium flame jet fired by Phase IV Allied Flamethrower Vanguard.
/// Visibly scorches Heart Pods and burns back the decaying garden without friendly fire.
/// </summary>
public sealed class OrchardAllyFlameProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 42;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override bool? CanHitNPC(NPC target)
    {
        // Allied flamers specifically assist against Orchard Heart Pods and lightly singe the Colossus
        return target.ModNPC is OrchardHeartPod or OrchardColossus ? null : false;
    }

    public override void AI()
    {
        Projectile.velocity *= 0.96f;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, OrchardPalette.FlameMid.ToVector3() * 0.65f);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 5 : 2))
                ArsenalFx.DirectionalSparks(Projectile.Center, Projectile.velocity, DustID.Torch, 1, 2.2f, 0.4f, 1.15f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float size = MathHelper.Lerp(20f, 10f, fade);
        SpriteBatch sb = Main.spriteBatch;
        OrchardPx.WorldBox(sb, Projectile.Center, size + 6f, size + 6f, OrchardPalette.FlameDeep * (0.72f * fade), Projectile.rotation);
        OrchardPx.WorldBox(sb, Projectile.Center, size, size, OrchardPalette.FlameMid * (0.92f * fade), Projectile.rotation);
        OrchardPx.WorldBox(sb, Projectile.Center, MathF.Max(4f, size * 0.45f), MathF.Max(4f, size * 0.45f),
            OrchardPalette.FlameCore * (fade * BattleEffects.Flash));
        return false;
    }
}

/// <summary>
/// Friendly homing purging flame-spore bolt launched by the OrchardCenserRelic.
/// Marks hit enemies with Scorched Sap (+8% incoming damage for 4s).
/// </summary>
public sealed class OrchardRelicBolt : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 110;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        // Homing after brief 8-tick graceful bloom arc
        if (Projectile.localAI[0] > 8f)
        {
            NPC best = null;
            float bestDistSq = 680f * 680f;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
                float dSq = Projectile.Center.DistanceSQ(n.Center);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = n;
                }
            }

            if (best != null)
            {
                Vector2 desired = (best.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 14.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, OrchardPalette.MedicCyan.ToVector3() * 0.55f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 180);
        target.GetGlobalNPC<OrchardGlobalNPC>().ScorchedSapTicks = 240; // +8% damage taken for 4s
        if (!Main.dedServ)
            BattleEffects.Burst(target.Center, OrchardPalette.MedicCyan, 10, 4.8f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        BattleEffects.Trail(Projectile, OrchardPalette.MedicCyan, 4f);
        OrchardPx.WorldOutlinedBox(sb, Projectile.Center, 10f, 10f, OrchardPalette.FlameMid, OrchardPalette.Ink, MathHelper.PiOver4);
        OrchardPx.WorldBox(sb, Projectile.Center, 4f, 4f, OrchardPalette.MedicCore * BattleEffects.Flash);
        return false;
    }
}
