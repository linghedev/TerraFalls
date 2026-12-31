using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// 46: Trench Autogun Projectiles (Tracer, Underbarrel Frag Grenade, Shrapnel)
// =============================================================================

public sealed class FusilladeTracerProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.extraUpdates = 1;
        Projectile.ArmorPenetration = 2;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.45f * BattleEffects.Flash, 0.30f * BattleEffects.Flash, 0.08f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner == Main.myPlayer && FusilladeUtil.CanTargetNpc(target, allowDummy: true))
            Main.player[Projectile.owner].GetModPlayer<FusilladePlayer>().AddSightStack();

        ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Torch, 4, 3.6f, 0.65f, 0.85f, true);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.Stone, 4, 2.8f, 0.8f, 0.8f, true);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(218, 122, 34), new Color(255, 240, 174), 4f, 6);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 5f, Projectile.Center + dir * 4f, FusilladeArt.Ink, 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 4f, Projectile.Center + dir * 3f, new Color(255, 224, 122), 2f);
        return false;
    }
}

public sealed class FusilladeFragGrenadeProj : ModProjectile
{
    private const int BlastLife = 12;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    private int Stacks => Math.Clamp((int)Projectile.ai[0], 0, FusilladePlayer.MaxSightStacks);
    private bool Exploded => Projectile.ai[1] > 0.5f;
    private float Radius => 76f + Stacks * 18f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 75;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 6;
    }

    public override bool ShouldUpdatePosition() => !Exploded;

    public override bool? CanDamage()
    {
        if (!Exploded) return null;
        return Projectile.timeLeft == BlastLife - 1 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Exploded) return null;
        float r = Radius;
        if (Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) > r * r)
            return false;
        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    private void TriggerBlast()
    {
        if (Exploded) return;
        Projectile.ai[1] = 1f;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = BlastLife;
        Projectile.netUpdate = true;

        BattleEffects.Play("Burst", Projectile.Center, 0.64f, -0.06f, 3);
        BattleEffects.Kick(Projectile.Center, 3.0f + Stacks * 0.4f);
        BattleEffects.Sparks(Projectile.Center, DustID.Torch, 10 + Stacks * 2, 5.8f, 1.15f);
        BattleEffects.Sparks(Projectile.Center, DustID.Smoke, 6, 3.4f, 1.2f);

        if (Projectile.owner == Main.myPlayer)
        {
            int splinters = 4 + Stacks * 2;
            int shrapDmg = Math.Max(1, (int)(Projectile.damage * 0.34f));
            var src = Projectile.GetSource_FromThis();
            for (int i = 0; i < splinters; i++)
            {
                float ang = i * (MathHelper.TwoPi / splinters) + Main.rand.NextFloat(-0.22f, 0.22f);
                Vector2 v = ang.ToRotationVector2() * Main.rand.NextFloat(7.5f, 11.5f);
                Projectile.NewProjectile(src, Projectile.Center, v, ModContent.ProjectileType<FusilladeShrapnelProj>(),
                    shrapDmg, 2f, Projectile.owner);
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Exploded)
            TriggerBlast();
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Exploded) return false;
        if (Projectile.localAI[0] < 1f)
        {
            Projectile.localAI[0] = 1f;
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.1f) Projectile.velocity.X = -oldVelocity.X * 0.45f;
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.1f) Projectile.velocity.Y = -oldVelocity.Y * 0.42f;
            BattleEffects.Play("Step", Projectile.Center, 0.35f, 0.2f, 2);
            return false;
        }
        TriggerBlast();
        return false;
    }

    public override void AI()
    {
        if (!Exploded)
        {
            Projectile.velocity.Y = MathF.Min(14f, Projectile.velocity.Y + 0.28f);
            Projectile.rotation += Projectile.velocity.X * 0.08f;
            if (!Main.dedServ && Projectile.timeLeft % (BattleEffects.Reduced ? 5 : 3) == 0)
            {
                var d = Dust.NewDustPerfect(Projectile.Center, DustID.Smoke, -Projectile.velocity * 0.2f, 100, default, 0.8f);
                d.noGravity = true;
            }
            if (Projectile.timeLeft <= 2)
                TriggerBlast();
        }
        else if (!Main.dedServ)
        {
            float fade = Projectile.timeLeft / (float)BlastLife * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.9f * fade, 0.52f * fade, 0.14f * fade);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        if (Exploded)
        {
            float prog = 1f - Projectile.timeLeft / (float)BlastLife;
            float fade = Projectile.timeLeft >= 4 ? 1f : Projectile.timeLeft / 4f;
            FusilladeArt.DrawPixelBurst(Projectile.Center, Radius, prog, fade,
                new Color(188, 62, 22), new Color(252, 174, 48), new Color(255, 248, 212), 7 + Stacks, Projectile.whoAmI * 29);
            return false;
        }

        FusilladeArt.DrawTracerTrail(Projectile, new Color(164, 118, 56), new Color(255, 212, 112), 2f, 5);
        ArsenalFx.PixelRect(Projectile.Center, 12f, 10f, Projectile.rotation, FusilladeArt.Ink);
        ArsenalFx.PixelRect(Projectile.Center, 8f, 6f, Projectile.rotation, new Color(96, 110, 88));
        ArsenalFx.PixelRect(Projectile.Center, 4f, 4f, Projectile.rotation, Stacks > 0 ? new Color(255, 206, 78) : new Color(214, 118, 42));
        return false;
    }
}

public sealed class FusilladeShrapnelProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 4);

    public override void SetDefaults()
    {
        Projectile.width = 6;
        Projectile.height = 6;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 24;
        Projectile.ArmorPenetration = 4;
    }

    public override void AI()
    {
        Projectile.velocity.Y += 0.18f;
        Projectile.velocity *= 0.97f;
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(168, 92, 34), new Color(255, 228, 148), 2f, 4);
        ArsenalFx.PixelRect(Projectile.Center, 6f, 4f, Projectile.rotation, FusilladeArt.Ink);
        ArsenalFx.PixelRect(Projectile.Center, 4f, 2f, Projectile.rotation, new Color(236, 214, 152));
        return false;
    }
}

// =============================================================================
// 47: Breacher Combat Shotgun Projectiles (Flechette Buckshot & Breacher Slug)
// =============================================================================

public sealed class FusilladeBuckshotProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 5);

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 42;
        Projectile.extraUpdates = 1;
        Projectile.ArmorPenetration = 4;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Projectile.localAI[0] > 18f)
            Projectile.velocity *= 0.965f;
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Close-quarters breacher bonus within ~190px
        if (Projectile.localAI[0] <= 15f)
            modifiers.SourceDamage *= 1.25f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.GetGlobalNPC<FusilladeNpc>().ApplyBuckshotShred(210);
        ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Torch, 3, 3.8f, 0.7f, 0.85f, true);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(204, 72, 34), new Color(255, 222, 136), 3f, 4);
        ArsenalFx.PixelRect(Projectile.Center, 8f, 4f, Projectile.rotation, FusilladeArt.Ink);
        ArsenalFx.PixelRect(Projectile.Center, 4f, 2f, Projectile.rotation, new Color(255, 194, 92));
        return false;
    }
}

public sealed class FusilladeBreacherSlugProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 80;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 14;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.75f * BattleEffects.Flash, 0.36f * BattleEffects.Flash, 0.12f);
            if (Projectile.timeLeft % (BattleEffects.Reduced ? 5 : 3) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Torch, 1, 1.8f, 0.3f, 0.85f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        var fn = target.GetGlobalNPC<FusilladeNpc>();
        if (fn.BuckshotShredTimer > 0)
        {
            modifiers.SourceDamage *= 1.45f;
            modifiers.ArmorPenetration += 10;
            modifiers.SetCrit();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        var fn = target.GetGlobalNPC<FusilladeNpc>();
        bool shattered = fn.BuckshotShredTimer > 0;
        if (shattered)
        {
            fn.BuckshotShredTimer = 0;
            target.AddBuff(BuffID.BrokenArmor, 240);
            BattleEffects.Play("Strike", target.Center, 0.56f, 0.24f, 3);
            BattleEffects.Kick(target.Center, 3.0f);
            BattleEffects.Burst(target.Center, new Color(255, 138, 52), 10, 5.4f);
        }
        ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.Torch, shattered ? 9 : 5, 5.6f, 0.72f, 1.05f, true);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.Stone, 7, 4.2f, 0.85f, 1.0f, true);
        BattleEffects.Play("Step", Projectile.Center, 0.45f, -0.2f, 2);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(216, 62, 34), new Color(255, 238, 168), 6f, 8);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 8f, Projectile.Center + dir * 7f, FusilladeArt.Ink, 10f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 6f, Projectile.Center + dir * 5f, new Color(224, 96, 46), 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 3f, Projectile.Center + dir * 4f, new Color(255, 244, 198), 2f);
        return false;
    }
}

// =============================================================================
// 48: Censer Pyre-Flamer Projectiles (Flame Jet, Ignition Flare, Flash Blast)
// =============================================================================

public sealed class FusilladeFlameJetProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 26;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.ArmorPenetration = 6;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.velocity *= 0.955f;
        Projectile.velocity.Y -= 0.04f;
        Projectile.rotation += 0.14f * (Projectile.whoAmI % 2 == 0 ? 1 : -1);

        if (!Main.dedServ)
        {
            float fade = Projectile.timeLeft / 26f * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.85f * fade, 0.44f * fade, 0.10f * fade);
            if (Projectile.timeLeft % (BattleEffects.Reduced ? 6 : 3) == 0)
            {
                var d = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                    DustID.Torch, Projectile.velocity * 0.3f, 60, default, 1.0f);
                d.noGravity = true;
                d.noLight = BattleEffects.Reduced;
            }
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity *= 0.35f;
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire, 240);
        target.GetGlobalNPC<FusilladeNpc>().ApplyFuelSoak(270);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float life = 1f - Projectile.timeLeft / 26f;
        float fade = Projectile.timeLeft >= 8 ? 1f : Projectile.timeLeft / 8f;
        float size = MathHelper.Lerp(10f, 22f, life);
        float flash = BattleEffects.Flash;

        Color outer = new Color(172, 42, 18) * (0.85f * fade);
        Color mid = new Color(246, 138, 32) * (0.92f * fade);
        Color core = new Color(255, 242, 174) * (fade * flash);

        ArsenalFx.PixelRect(Projectile.Center, size + 4f, size + 4f, Projectile.rotation, FusilladeArt.Ink * (0.75f * fade));
        ArsenalFx.PixelRect(Projectile.Center, size, size, Projectile.rotation, outer);
        ArsenalFx.PixelRect(Projectile.Center, MathF.Max(4f, size * 0.65f), MathF.Max(4f, size * 0.65f), Projectile.rotation + 0.5f, mid);
        if (life < 0.65f)
            ArsenalFx.PixelRect(Projectile.Center, MathF.Max(2f, size * 0.32f), MathF.Max(2f, size * 0.32f), 0f, core);
        return false;
    }
}

public sealed class FusilladeFlareCanisterProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 65;
        Projectile.ArmorPenetration = 8;
    }

    public override void AI()
    {
        Projectile.velocity.Y = MathF.Min(13f, Projectile.velocity.Y + 0.22f);
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 1.0f * BattleEffects.Flash, 0.72f * BattleEffects.Flash, 0.25f);
            if (Projectile.timeLeft % (BattleEffects.Reduced ? 4 : 2) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.GoldFlame, 1, 2.2f, 0.4f, 0.95f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        BattleEffects.Play("Burst", Projectile.Center, 0.62f, 0.14f, 3);
        BattleEffects.Kick(Projectile.Center, 2.8f);
        BattleEffects.Burst(Projectile.Center, new Color(255, 198, 72), 10, 5.2f);

        if (Projectile.owner != Main.myPlayer) return;

        // Flash-detonate all Fuel-Soaked enemies within 180px (respecting LOS & practice trial)
        int trial = FusilladeUtil.ActiveTrial;
        int ignited = 0;
        var src = Projectile.GetSource_Death();
        int blastType = ModContent.ProjectileType<FusilladeFlashBlastProj>();
        int blastDmg = Math.Max(1, (int)(Projectile.damage * 1.45f));

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (ignited >= 6) break;
            if (!FusilladeUtil.CanTargetNpc(npc, trial, allowDummy: true)) continue;
            if (npc.Center.DistanceSQ(Projectile.Center) > 180f * 180f) continue;
            var fn = npc.GetGlobalNPC<FusilladeNpc>();
            if (fn.FuelSoakTimer <= 0) continue;
            if (!Collision.CanHitLine(Projectile.Center, 2, 2, npc.position, npc.width, npc.height)) continue;

            fn.FuelSoakTimer = 0;
            ignited++;
            Projectile.NewProjectile(src, npc.Center, Vector2.Zero, blastType, blastDmg, 5f, Projectile.owner, ignited);
        }

        // Always spawn a local ignition flash at the flare impact point if no soaked target was nearby
        if (ignited == 0)
            Projectile.NewProjectile(src, Projectile.Center, Vector2.Zero, blastType, Math.Max(1, (int)(Projectile.damage * 0.85f)), 4f, Projectile.owner, 0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(242, 134, 34), new Color(255, 248, 206), 6f, 7);
        ArsenalFx.PixelRect(Projectile.Center, 12f, 8f, Projectile.rotation, FusilladeArt.Ink);
        ArsenalFx.PixelRect(Projectile.Center, 8f, 4f, Projectile.rotation, new Color(255, 232, 138));
        return false;
    }
}

public sealed class FusilladeFlashBlastProj : ModProjectile
{
    private const int TotalLife = 14;
    private const float BlastRadius = 92f;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 184;
        Projectile.height = 184;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalLife;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 12;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft == TotalLife - 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) > BlastRadius * BlastRadius)
            return false;
        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        if (Projectile.timeLeft == TotalLife)
        {
            BattleEffects.Play("Overload", Projectile.Center, 0.44f, 0.24f, 3);
            BattleEffects.Sparks(Projectile.Center, DustID.Torch, 10, 6.2f, 1.25f);
        }
        if (!Main.dedServ)
        {
            float f = Projectile.timeLeft / (float)TotalLife * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 1.0f * f, 0.56f * f, 0.14f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 210);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float prog = 1f - Projectile.timeLeft / (float)TotalLife;
        float fade = Projectile.timeLeft >= 5 ? 1f : Projectile.timeLeft / 5f;
        FusilladeArt.DrawPixelBurst(Projectile.Center, BlastRadius, prog, fade,
            new Color(196, 46, 18), new Color(255, 162, 42), new Color(255, 250, 210), 8, Projectile.whoAmI * 37);
        return false;
    }
}

// =============================================================================
// 49: Vigil Long-Las Rifle Beam (Precision Lock & Overload Capacitor Lance)
// =============================================================================

public sealed class FusilladeLongLasBeamProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private bool IsOverload => Projectile.ai[0] > 0.5f;
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * Projectile.localAI[1];
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1300;

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 14;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 10;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age <= 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float width = IsOverload ? 14f : 6f;
        return Targeting.Hits(targetHitbox, Projectile.Center, End, width);
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            Projectile.timeLeft = IsOverload ? 14 : 8;
            Projectile.ArmorPenetration = IsOverload ? 20 : 10;
            float maxLen = IsOverload ? 1120f : 980f;
            Projectile.localAI[1] = Projectile.Distance(Targeting.End(Projectile.Center, Aim, maxLen));
            BattleEffects.Sparks(End, DustID.RedTorch, IsOverload ? 10 : 5, 4.2f, 1.0f);
        }

        if (!Main.dedServ && Age <= 3)
        {
            float f = BattleEffects.Flash * (IsOverload ? 0.9f : 0.55f);
            for (float d = 0f; d < Projectile.localAI[1]; d += 64f)
                Lighting.AddLight(Projectile.Center + Aim * d, 0.95f * f, 0.18f * f, 0.24f * f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsOverload && target.GetGlobalNPC<FusilladeNpc>().OpticLockTimer > 0)
        {
            modifiers.SourceDamage *= 1.60f;
            modifiers.ArmorPenetration += 12;
            modifiers.SetCrit();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        var fn = target.GetGlobalNPC<FusilladeNpc>();
        if (IsOverload)
        {
            if (fn.OpticLockTimer > 0)
            {
                fn.OpticLockTimer = 0;
                BattleEffects.Play("Strike", target.Center, 0.52f, 0.28f, 3);
                BattleEffects.Burst(target.Center, new Color(255, 76, 98), 10, 5.2f);
            }
            target.AddBuff(BuffID.OnFire, 180);
        }
        else
        {
            fn.ApplyOpticLock(240);
        }
        ArsenalFx.DirectionalSparks(target.Center, -Aim, DustID.RedTorch, 5, 4.0f, 0.65f, 0.95f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float maxT = IsOverload ? 14f : 8f;
        float fade = Math.Clamp(Projectile.timeLeft / maxT, 0f, 1f);
        FusilladeArt.DrawCrispBeam(
            Projectile.Center,
            End,
            new Color(148, 18, 36),
            new Color(255, 56, 78),
            new Color(255, 232, 236),
            IsOverload ? 10f : 4f,
            fade,
            withRings: IsOverload,
            ringSpacing: 112f);
        return false;
    }
}
