using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// 54: Thermal Ray Culverin Projectiles (Deflagration Ray, Collapse Pulse, Nova)
// =============================================================================

public sealed class FusilladeThermalRayProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * Projectile.localAI[1];
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 10;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 22;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age <= 1 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Targeting.Hits(targetHitbox, Projectile.Center, End, 10f);

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            Projectile.localAI[1] = Projectile.Distance(Targeting.End(Projectile.Center, Aim, 740f));
            BattleEffects.Sparks(End, DustID.Flare, 7, 4.4f, 1.05f);
        }

        if (!Main.dedServ && Age <= 3)
        {
            float f = BattleEffects.Flash * 0.78f;
            for (float d = 0f; d < Projectile.localAI[1]; d += 60f)
                Lighting.AddLight(Projectile.Center + Aim * d, 0.98f * f, 0.34f * f, 0.14f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 300);
        target.GetGlobalNPC<FusilladeNpc>().AddThermalStack();
        ArsenalFx.DirectionalSparks(target.Center, -Aim, DustID.Flare, 5, 4.4f, 0.7f, 1.0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft / 10f;
        FusilladeArt.DrawCrispBeam(Projectile.Center, End,
            new Color(168, 26, 22), new Color(255, 104, 38), new Color(255, 244, 198),
            8f, fade, withRings: false);
        return false;
    }
}

public sealed class FusilladeCollapsePulseProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 75;
        Projectile.extraUpdates = 1;
        Projectile.ArmorPenetration = 28;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.95f * BattleEffects.Flash, 0.42f * BattleEffects.Flash, 0.14f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        int stacks = target.GetGlobalNPC<FusilladeNpc>().ConsumeThermalStacks();
        target.AddBuff(BuffID.OnFire3, 360);

        if (Projectile.owner == Main.myPlayer)
        {
            float mult = stacks > 0 ? 1.10f + stacks * 0.36f : 0.75f;
            int novaDmg = Math.Max(1, (int)(Projectile.damage * mult));
            Projectile.NewProjectile(
                Projectile.GetSource_OnHit(target),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<FusilladeThermalNovaProj>(),
                novaDmg,
                6f,
                Projectile.owner,
                stacks,
                target.whoAmI + 1);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(204, 48, 24), new Color(255, 242, 182), 6f, 7);
        ArsenalFx.ShockRing(Projectile.Center, 12f, new Color(188, 34, 24), new Color(255, 196, 86), 2f, 10, 0.95f);
        ArsenalFx.PixelRect(Projectile.Center, 8f, 8f, MathHelper.PiOver4, new Color(255, 246, 206));
        return false;
    }
}

public sealed class FusilladeThermalNovaProj : ModProjectile
{
    private const int TotalLife = 16;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private int Stacks => Math.Clamp((int)Projectile.ai[0], 0, FusilladeNpc.MaxThermalStacks);
    private int OriginNpc => (int)Projectile.ai[1] - 1;
    private float Radius => 96f + Stacks * 18f;

    public override void SetDefaults()
    {
        Projectile.width = 410;
        Projectile.height = 410;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalLife;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 30;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft == TotalLife - 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = Radius;
        if (Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) > r * r)
            return false;
        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        if (Projectile.timeLeft == TotalLife)
        {
            BattleEffects.Play("Overload", Projectile.Center, 0.62f, -0.10f + Stacks * 0.04f, 3);
            BattleEffects.Play("Burst", Projectile.Center, 0.56f, -0.16f, 3);
            BattleEffects.Kick(Projectile.Center, 2.8f + Stacks * 0.45f);
            BattleEffects.Burst(Projectile.Center, new Color(255, 132, 48), 12 + Stacks * 2, 6.4f);
        }
        if (!Main.dedServ)
        {
            float f = Projectile.timeLeft / (float)TotalLife * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 1.0f * f, 0.48f * f, 0.14f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 300);
        // Chain-spread +2 Thermal Instability to neighboring foes
        if (Stacks > 0 && target.whoAmI != OriginNpc)
        {
            var fn = target.GetGlobalNPC<FusilladeNpc>();
            fn.AddThermalStack();
            fn.AddThermalStack();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float prog = 1f - Projectile.timeLeft / (float)TotalLife;
        float fade = Projectile.timeLeft >= 5 ? 1f : Projectile.timeLeft / 5f;
        FusilladeArt.DrawPixelBurst(Projectile.Center, Radius, prog, fade,
            new Color(176, 28, 22), new Color(255, 118, 38), new Color(255, 248, 206), 8 + Stacks / 2, Projectile.whoAmI * 53);
        return false;
    }
}

// =============================================================================
// 55: Pulse Accelerator Carbine Projectiles (Pulse Bolt, Marker Beam, Seeker)
// =============================================================================

public sealed class FusilladePulseBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 110;
        Projectile.extraUpdates = 2;
        Projectile.ArmorPenetration = 18;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        // Curve cleanly toward any enemy painted with owner's Markerlight Lock
        if (Projectile.localAI[0] > 4f && Projectile.localAI[0] % 2 == 0)
        {
            int trial = FusilladeUtil.ActiveTrial;
            int locked = -1;
            float bestDistSq = 460f * 460f;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!FusilladeUtil.CanTargetNpc(n, trial, allowDummy: true)) continue;
                var fn = n.GetGlobalNPC<FusilladeNpc>();
                if (fn.MarkerlightTimer <= 0 || fn.MarkerlightOwner != Projectile.owner) continue;
                float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
                if (dSq < bestDistSq && Collision.CanHitLine(Projectile.Center, 2, 2, n.position, n.width, n.height))
                {
                    bestDistSq = dSq;
                    locked = n.whoAmI;
                }
            }
            if (locked >= 0)
            {
                float spd = MathF.Max(16f, Projectile.velocity.Length());
                Vector2 desired = Projectile.DirectionTo(Main.npc[locked].Center) * spd;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.24f);
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.22f * BattleEffects.Flash, 0.72f * BattleEffects.Flash, 0.96f * BattleEffects.Flash);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        var fn = target.GetGlobalNPC<FusilladeNpc>();
        if (fn.MarkerlightTimer > 0 && fn.MarkerlightOwner == Projectile.owner)
        {
            modifiers.SourceDamage *= 1.25f;
            modifiers.ArmorPenetration += 12;
            if (Main.rand.NextFloat() < 0.25f)
                modifiers.SetCrit();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        var fn = target.GetGlobalNPC<FusilladeNpc>();
        bool wasMarked = fn.MarkerlightTimer > 0 && fn.MarkerlightOwner == Projectile.owner;
        ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Electric, 5, 4.0f, 0.6f, 0.9f);

        // If a Markerlight-Locked foe is eliminated, unleash twin micro-seekers to chain the assault
        if (wasMarked && target.life <= 0 && Projectile.owner == Main.myPlayer)
        {
            var src = Projectile.GetSource_OnHit(target);
            int seekerDmg = Math.Max(1, (int)(Projectile.damage * 0.72f));
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 v = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(s * 0.85f) * 12f;
                Projectile.NewProjectile(src, target.Center, v, ModContent.ProjectileType<FusilladeMicroSeekerProj>(),
                    seekerDmg, 2f, Projectile.owner, target.whoAmI + 1);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(42, 128, 224), new Color(214, 248, 255), 5f, 7);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 7f, Projectile.Center + dir * 7f, FusilladeArt.Ink, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 5f, Projectile.Center + dir * 5f, new Color(86, 224, 255), 4f);
        return false;
    }
}

public sealed class FusilladeMarkerBeamProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * Projectile.localAI[1];
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 12;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 20;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age <= 1 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Targeting.Hits(targetHitbox, Projectile.Center, End, 14f);

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            Projectile.localAI[1] = Projectile.Distance(Targeting.End(Projectile.Center, Aim, 1020f));
            BattleEffects.Sparks(End, DustID.Electric, 6, 3.6f, 0.9f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.GetGlobalNPC<FusilladeNpc>().ApplyMarkerlight(Projectile.owner, 360);
        BattleEffects.Play("Lock", target.Center, 0.50f, 0.22f, 3);
        BattleEffects.Burst(target.Center, new Color(82, 226, 255), 8, 4.2f);

        if (Projectile.owner == Main.myPlayer && Projectile.localAI[2] < 2f)
        {
            Projectile.localAI[2]++;
            Vector2 perp = new(-Aim.Y, Aim.X);
            float side = Projectile.localAI[2] == 1f ? 1f : -1f;
            Vector2 v = (Aim * 0.6f + perp * (side * 0.8f)).SafeNormalize(Aim) * 12f;
            Projectile.NewProjectile(Projectile.GetSource_OnHit(target), Projectile.Center, v,
                ModContent.ProjectileType<FusilladeMicroSeekerProj>(), Math.Max(1, (int)(Projectile.damage * 0.95f)), 2.5f, Projectile.owner);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft / 12f;
        FusilladeArt.DrawCrispBeam(Projectile.Center, End,
            new Color(32, 92, 198), new Color(76, 220, 255), new Color(236, 254, 255),
            6f, fade, withRings: true, ringSpacing: 120f);
        return false;
    }
}

public sealed class FusilladeMicroSeekerProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    private int IgnoredNpc => (int)Projectile.ai[0] - 1;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 90;
        Projectile.ArmorPenetration = 24;
    }

    public override bool? CanHitNPC(NPC target) =>
        Projectile.timeLeft > 80 && IgnoredNpc >= 0 && target.whoAmI == IgnoredNpc ? false : null;

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Projectile.localAI[0] > 6f && Projectile.localAI[0] % 2 == 0)
        {
            int idx = FusilladeUtil.FindNearestNpc(Projectile.Center, 540f, excludeNpc: IgnoredNpc, requireLos: true,
                preferMarkedByOwner: true, ownerWhoAmI: Projectile.owner);
            if (idx >= 0)
            {
                Vector2 desired = Projectile.DirectionTo(Main.npc[idx].Center) * 16.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.22f);
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArsenalFx.DirectionalSparks(target.Center, -Projectile.velocity, DustID.Electric, 6, 4.5f, 0.8f, 0.95f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(46, 134, 232), new Color(216, 250, 255), 4f, 6);
        ArsenalFx.PixelRect(Projectile.Center, 8f, 6f, Projectile.rotation, FusilladeArt.Ink);
        ArsenalFx.PixelRect(Projectile.Center, 4f, 2f, Projectile.rotation, new Color(118, 240, 255));
        return false;
    }
}

// =============================================================================
// 56: Graviton Flux Cannon Projectiles (Graviton Wave & Singularity Anchor Orb)
// =============================================================================

public sealed class FusilladeGravitonWaveProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private bool Supercharged => Projectile.ai[0] > 0.5f;
    private float RingSpan => Supercharged ? 44f : 24f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 26;
        Projectile.height = 26;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 65;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 26;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        return Targeting.Hits(targetHitbox, Projectile.Center - perp * RingSpan, Projectile.Center + perp * RingSpan, Supercharged ? 22f : 14f);
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();

        // Check interaction with owner's Singularity Anchor orb to supercharge this wave!
        if (!Supercharged)
        {
            int orbType = ModContent.ProjectileType<FusilladeSingularityOrbProj>();
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != Projectile.owner || p.type != orbType) continue;
                if (p.Center.DistanceSQ(Projectile.Center) <= 58f * 58f)
                {
                    Projectile.ai[0] = 1f;
                    Projectile.damage = Math.Max(1, (int)(Projectile.damage * 1.45f));
                    Projectile.penetrate = Math.Max(Projectile.penetrate, 6);
                    Projectile.timeLeft = Math.Max(Projectile.timeLeft, 50);
                    Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * 16.5f;
                    Projectile.netUpdate = true;

                    BattleEffects.Play("Overload", p.Center, 0.54f, 0.16f, 2);
                    BattleEffects.Burst(p.Center, new Color(188, 124, 255), 10, 5.4f);
                    break;
                }
            }
        }

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.58f * f, 0.34f * f, 0.92f * f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Graviton Armor-Crush: heavier armored targets take crushed bonus flat damage (capped at +95)
        float crush = MathF.Min(95f, MathF.Max(0f, target.defense) * (Supercharged ? 1.45f : 1.15f));
        modifiers.FlatBonusDamage += crush;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.GetGlobalNPC<FusilladeNpc>().ApplyGravWeight(Supercharged ? 240 : 180);
        ArsenalFx.DirectionalSparks(target.Center, -Projectile.velocity, DustID.PurpleTorch, Supercharged ? 8 : 5, 4.6f, 0.85f, 1.0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Color outer = Supercharged ? new Color(118, 46, 214) : new Color(82, 42, 168);
        Color mid = Supercharged ? new Color(196, 134, 255) : new Color(156, 98, 242);
        Color core = Supercharged ? new Color(198, 255, 224) : new Color(148, 232, 198);

        // Layered crescent graviton wave rings
        float r = RingSpan;
        float rot = dir.ToRotation();
        BattleEffects.Ring(Projectile.Center - dir * (r * 0.55f), r, FusilladeArt.Ink * 0.85f, Supercharged ? 10f : 8f, 12, rot - 0.95f, 1.90f);
        BattleEffects.Ring(Projectile.Center - dir * (r * 0.55f), r, outer * 0.92f, Supercharged ? 6f : 4f, 12, rot - 0.95f, 1.90f);
        BattleEffects.Ring(Projectile.Center - dir * (r * 0.55f), r, mid * 0.95f, Supercharged ? 4f : 2f, 12, rot - 0.88f, 1.76f);
        BattleEffects.Ring(Projectile.Center - dir * (r * 0.55f + 6f), r * 0.72f, core * (0.85f * BattleEffects.Flash), 2f, 10, rot - 0.8f, 1.6f);
        return false;
    }
}

public sealed class FusilladeSingularityOrbProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 360;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 24;
        Projectile.ArmorPenetration = 24;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity = Vector2.Zero;
        return false;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1900f * 1900f)
        {
            Projectile.Kill();
            return;
        }

        // Decelerate to hover cleanly in space
        Projectile.velocity *= 0.92f;
        if (Projectile.velocity.LengthSquared() < 0.08f)
            Projectile.velocity = Vector2.Zero;

        Projectile.rotation += 0.09f;

        // Gentle tactical gravity pull on non-boss enemies within 230px (every 3 ticks, bounded, LOS-checked)
        if (Projectile.timeLeft % 3 == 0)
        {
            int trial = FusilladeUtil.ActiveTrial;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!FusilladeUtil.CanTargetNpc(npc, trial)) continue;
                float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
                if (distSq > 230f * 230f || distSq < 20f * 20f) continue;
                if (!Collision.CanHitLine(Projectile.Center, 2, 2, npc.position, npc.width, npc.height)) continue;

                npc.GetGlobalNPC<FusilladeNpc>().ApplyGravWeight(60);
                if (!npc.boss && npc.knockBackResist > 0f)
                {
                    Vector2 pull = (Projectile.Center - npc.Center).SafeNormalize(Vector2.Zero) * (0.85f * npc.knockBackResist);
                    npc.velocity = Vector2.Lerp(npc.velocity, npc.velocity + pull, 0.55f);
                }
            }
        }

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.62f * f, 0.36f * f, 0.95f * f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 c = ArsenalFx.Snap2(Projectile.Center);
        float fade = Projectile.timeLeft >= 30 ? 1f : Projectile.timeLeft / 30f;
        float pulse = MathF.Sin(Main.GameUpdateCount * 0.14f + Projectile.whoAmI);
        float flash = BattleEffects.Flash;

        // Outer pull field indicator ring
        ArsenalFx.ShockRing(c, 42f + pulse * 4f, new Color(76, 42, 148), new Color(128, 224, 186), 2f, 20, 0.52f * fade * flash);
        // Inner spinning gyro ring
        BattleEffects.Ring(c, 20f, new Color(178, 108, 255) * (0.85f * fade), 2f, 12, Projectile.rotation, MathHelper.Pi * 1.3f);
        // Singularity core
        ArsenalFx.PixelRect(c, 16f, 16f, Projectile.rotation, FusilladeArt.Ink * fade);
        ArsenalFx.PixelRect(c, 10f, 10f, Projectile.rotation, new Color(124, 62, 214) * fade);
        ArsenalFx.PixelRect(c, 4f, 4f, 0f, new Color(214, 255, 236) * (fade * flash));
        return false;
    }
}

// =============================================================================
// 57: Twin-Rail Siege Marksman Projectiles (Hyper Rail Slug & Siege Lance)
// =============================================================================

public sealed class FusilladeRailSlugProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 12);

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 90;
        Projectile.extraUpdates = 3;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 36;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.35f * f, 0.85f * f, 1.0f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        // Charge +1 Capacitor Bank once per rail slug on valid hit
        if (Projectile.owner == Main.myPlayer && Projectile.localAI[0] == 0f && FusilladeUtil.CanTargetNpc(target, allowDummy: true))
        {
            Projectile.localAI[0] = 1f;
            Main.player[Projectile.owner].GetModPlayer<FusilladePlayer>().AddRailBank();
        }
        target.AddBuff(BuffID.BrokenArmor, 300);
        BattleEffects.Burst(target.Center, new Color(118, 244, 255), 8, 5.4f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        BattleEffects.Play("Strike", Projectile.Center, 0.48f, 0.24f, 2);
        ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.Electric, 8, 5.8f, 0.8f, 1.05f);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(46, 152, 224), new Color(255, 252, 218), 6f, 12);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);

        // Crisp Mach shock-ring trailing the dart
        Vector2 ringPos = Projectile.Center - dir * 14f;
        ArsenalFx.PixelLine(ringPos - perp * 10f, ringPos + perp * 10f, FusilladeArt.Ink, 6f);
        ArsenalFx.PixelLine(ringPos - perp * 8f, ringPos + perp * 8f, new Color(118, 244, 255), 2f);

        // Tungsten needle body
        ArsenalFx.PixelLine(Projectile.Center - dir * 10f, Projectile.Center + dir * 10f, FusilladeArt.Ink, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 8f, Projectile.Center + dir * 8f, new Color(255, 248, 206), 4f);
        return false;
    }
}

public sealed class FusilladeSiegeLanceProj : ModProjectile
{
    private const int TotalLife = 20;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private int Banks => Math.Clamp((int)Projectile.ai[0], 0, FusilladePlayer.MaxRailCapacitor);
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * Projectile.localAI[1];
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1500;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalLife;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 45;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age <= 2 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float width = 14f + Banks * 6f;
        return Targeting.Hits(targetHitbox, Projectile.Center, End, width);
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            Projectile.ArmorPenetration = 40 + Banks * 14;
            float maxLen = 1280f + Banks * 120f;
            Projectile.localAI[1] = Projectile.Distance(Targeting.End(Projectile.Center, Aim, maxLen));
            BattleEffects.Burst(End, new Color(118, 244, 255), 12 + Banks * 3, 6.8f);
            BattleEffects.Kick(End, 3.0f + Banks * 0.6f);
        }

        if (!Main.dedServ && Age <= 5)
        {
            float f = BattleEffects.Flash * (1f - Age / 6f);
            for (float d = 0f; d < Projectile.localAI[1]; d += 72f)
                Lighting.AddLight(Projectile.Center + Aim * d, 0.45f * f, 0.90f * f, 1.0f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.BrokenArmor, 360);
        target.AddBuff(BuffID.Ichor, 240);
        BattleEffects.Burst(target.Center, Banks >= 3 ? new Color(255, 242, 148) : new Color(118, 244, 255), 10, 6.0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft / (float)TotalLife;
        Color outer = Banks >= 3 ? new Color(188, 134, 34) : new Color(34, 108, 198);
        Color mid = Banks >= 3 ? new Color(255, 224, 96) : new Color(96, 234, 255);
        Color core = new Color(255, 252, 232);
        float width = 10f + Banks * 4f;

        FusilladeArt.DrawCrispBeam(Projectile.Center, End, outer, mid, core, width, fade, withRings: true, ringSpacing: 92f);

        // Twin ionized side rail wakes for unmistakable Siege Overdrive silhouette
        if (fade > 0.35f)
        {
            Vector2 perp = new(-Aim.Y, Aim.X);
            float spread = (width * 0.55f + 6f) * (1.2f - 0.3f * fade);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 offset = perp * (s * spread);
                ArsenalFx.PixelLine(Projectile.Center + offset, End + offset, mid * (fade * 0.65f), 2f);
            }
        }
        return false;
    }
}
