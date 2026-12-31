using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// 50: Twin-Linked Storm Carbine Projectiles (Storm Bolt & Staggered Kraken Blast)
// =============================================================================

public sealed class FusilladeStormBoltProj : ModProjectile
{
    private int _embedded = -1;
    private Vector2 _impactDir = Vector2.UnitX;

    private bool IsSweepKraken => Projectile.ai[0] > 0.5f;
    private int SalvoIndex => (int)Projectile.ai[1];

    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.extraUpdates = 1;
        Projectile.ArmorPenetration = 12;
    }

    public override void AI()
    {
        float maxSpdSq = IsSweepKraken ? 460f : 380f;
        if (Projectile.velocity.LengthSquared() < maxSpdSq)
            Projectile.velocity *= 1.018f;

        if (Projectile.velocity.LengthSquared() > 0.01f)
            _impactDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, (IsSweepKraken ? 0.9f : 0.65f) * f, 0.52f * f, 0.14f);
            if (Projectile.timeLeft % (BattleEffects.Reduced ? 6 : 3) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center - _impactDir * 6f, -_impactDir,
                    IsSweepKraken ? DustID.GoldFlame : DustID.Torch, 1, 1.8f, 0.25f, 0.85f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        _embedded = target.whoAmI;
        target.AddBuff(BuffID.BrokenArmor, IsSweepKraken ? 240 : 120);
        ArsenalFx.DirectionalSparks(Projectile.Center, -_impactDir, DustID.Torch, 5, 4.4f, 0.7f, 0.95f, true);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        _impactDir = oldVelocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.DirectionalSparks(Projectile.Center, -_impactDir, DustID.Stone, 4, 3.2f, 0.8f, 0.85f, true);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        float ratio = IsSweepKraken ? 0.82f : 0.45f;
        int blastDmg = Math.Max(1, (int)(Projectile.damage * ratio));
        int delay = IsSweepKraken ? 8 + SalvoIndex * 3 : 6;
        Projectile.NewProjectile(
            Projectile.GetSource_Death(),
            Projectile.Center,
            _impactDir * 0.01f,
            ModContent.ProjectileType<FusilladeStormBlastProj>(),
            blastDmg,
            IsSweepKraken ? 4.4f : 2.8f,
            Projectile.owner,
            _embedded + 1,
            IsSweepKraken ? 1f : 0f,
            delay);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Color outer = IsSweepKraken ? new Color(214, 142, 28) : new Color(196, 68, 22);
        Color core = IsSweepKraken ? new Color(255, 248, 198) : new Color(255, 218, 134);
        FusilladeArt.DrawTracerTrail(Projectile, outer, core, IsSweepKraken ? 6f : 4f, 7);
        Vector2 dir = _impactDir;
        ArsenalFx.PixelLine(Projectile.Center - dir * 6f, Projectile.Center + dir * 5f, FusilladeArt.Ink, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 5f, Projectile.Center + dir * 4f, core, 4f);
        return false;
    }
}

public sealed class FusilladeStormBlastProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    private int EmbeddedIdx => (int)Projectile.ai[0] - 1;
    private bool IsKraken => Projectile.ai[1] > 0.5f;
    private float Radius => IsKraken ? 78f : 56f;

    public override void SetDefaults()
    {
        Projectile.width = 160;
        Projectile.height = 160;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 24;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 16;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft == 6 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = Radius;
        if (Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) > r * r)
            return false;
        int emb = EmbeddedIdx;
        if (emb >= 0 && emb < Main.maxNPCs && Main.npc[emb].active && Main.npc[emb].Hitbox == targetHitbox)
            return true;
        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            int fuse = Math.Clamp((int)Projectile.ai[2], 6, 22);
            Projectile.timeLeft = fuse + 6;
        }

        int emb = EmbeddedIdx;
        if (emb >= 0 && emb < Main.maxNPCs && Projectile.timeLeft > 6)
        {
            NPC n = Main.npc[emb];
            if (n.active && n.life > 0)
                Projectile.Center = n.Center;
            else
                Projectile.ai[0] = 0f;
        }

        if (Projectile.timeLeft == 6)
        {
            BattleEffects.Play("Burst", Projectile.Center, IsKraken ? 0.58f : 0.42f, IsKraken ? -0.14f : 0.04f, 4);
            BattleEffects.Kick(Projectile.Center, IsKraken ? 2.6f : 1.5f);
            BattleEffects.Sparks(Projectile.Center, IsKraken ? DustID.GoldFlame : DustID.Torch, IsKraken ? 10 : 6, 5.6f, 1.15f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        if (Projectile.timeLeft > 6)
        {
            // Crisp embedded charge pin
            ArsenalFx.PixelRect(Projectile.Center, 8f, 8f, MathHelper.PiOver4, FusilladeArt.Ink);
            ArsenalFx.PixelRect(Projectile.Center, 4f, 4f, MathHelper.PiOver4, IsKraken ? new Color(255, 224, 96) : new Color(242, 134, 42));
            return false;
        }
        float prog = 1f - Projectile.timeLeft / 6f;
        float fade = Projectile.timeLeft >= 3 ? 1f : Projectile.timeLeft / 3f;
        FusilladeArt.DrawPixelBurst(Projectile.Center, Radius, prog, fade,
            IsKraken ? new Color(196, 86, 22) : new Color(172, 52, 20),
            IsKraken ? new Color(255, 198, 62) : new Color(242, 128, 36),
            new Color(255, 250, 216), IsKraken ? 7 : 5, Projectile.whoAmI * 43);
        return false;
    }
}

// =============================================================================
// 51: Spire Needle Carbine Projectiles (Toxin Needle, Catalyst Dart, Splinter)
// =============================================================================

public sealed class FusilladeNeedleProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 110;
        Projectile.extraUpdates = 2;
        Projectile.ArmorPenetration = 14;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Venom, 240);
        target.GetGlobalNPC<FusilladeNpc>().AddNeedleStack();
        ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.CursedTorch, 4, 3.4f, 0.7f, 0.85f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(68, 186, 88), new Color(216, 255, 198), 2f, 5);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 6f, Projectile.Center + dir * 6f, FusilladeArt.Ink, 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 5f, Projectile.Center + dir * 5f, new Color(118, 248, 126), 2f);
        return false;
    }
}

public sealed class FusilladeCatalystDartProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 120;
        Projectile.extraUpdates = 2;
        Projectile.ArmorPenetration = 24;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.45f * BattleEffects.Flash, 0.88f * BattleEffects.Flash, 0.36f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        int stacks = target.GetGlobalNPC<FusilladeNpc>().ToxinNeedles;
        if (stacks > 0)
        {
            modifiers.SourceDamage *= 1f + stacks * 0.45f;
            modifiers.ArmorPenetration += stacks * 5;
            if (stacks >= 4)
                modifiers.SetCrit();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        int stacks = target.GetGlobalNPC<FusilladeNpc>().ConsumeNeedleStacks();
        target.AddBuff(BuffID.Venom, 360);
        target.AddBuff(BuffID.Ichor, 180);

        if (stacks > 0)
        {
            BattleEffects.Play("Split", target.Center, 0.62f, 0.14f, 3);
            BattleEffects.Play("Chitin", target.Center, 0.50f, -0.10f, 2);
            BattleEffects.Kick(target.Center, 2.4f + stacks * 0.35f);
            BattleEffects.Burst(target.Center, new Color(128, 250, 122), 10 + stacks * 2, 5.8f);

            if (Projectile.owner == Main.myPlayer)
            {
                int count = 3 + stacks / 2;
                int splintDmg = Math.Max(1, (int)(Projectile.damage * (0.34f + stacks * 0.06f)));
                var src = Projectile.GetSource_OnHit(target);
                for (int i = 0; i < count; i++)
                {
                    float ang = i * (MathHelper.TwoPi / count) + Main.rand.NextFloat(-0.25f, 0.25f);
                    Vector2 vel = ang.ToRotationVector2() * 11f;
                    Projectile.NewProjectile(src, target.Center, vel, ModContent.ProjectileType<FusilladeBioSplinterProj>(),
                        splintDmg, 2f, Projectile.owner, target.whoAmI + 1);
                }
            }
        }
        else
        {
            ArsenalFx.DirectionalSparks(target.Center, -Projectile.velocity, DustID.CursedTorch, 6, 4.2f, 0.8f, 1.0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(138, 66, 198), new Color(138, 255, 146), 6f, 8);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 8f, Projectile.Center + dir * 7f, FusilladeArt.Ink, 10f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 6f, Projectile.Center + dir * 6f, new Color(162, 82, 224), 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 3f, Projectile.Center + dir * 5f, new Color(188, 255, 168), 2f);
        return false;
    }
}

public sealed class FusilladeBioSplinterProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    private int IgnoredNpc => (int)Projectile.ai[0] - 1;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 5);

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 50;
        Projectile.ArmorPenetration = 18;
    }

    public override bool? CanHitNPC(NPC target) =>
        Projectile.timeLeft > 42 && IgnoredNpc >= 0 && target.whoAmI == IgnoredNpc ? false : null;

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Projectile.localAI[0] > 7f && Projectile.localAI[0] % 3 == 0)
        {
            int idx = FusilladeUtil.FindNearestNpc(Projectile.Center, 360f, excludeNpc: IgnoredNpc, requireLos: true);
            if (idx >= 0)
            {
                Vector2 desired = Projectile.DirectionTo(Main.npc[idx].Center) * 14f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.34f);
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Venom, 180);
        target.GetGlobalNPC<FusilladeNpc>().AddNeedleStack();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(122, 72, 186), new Color(138, 255, 146), 3f, 5);
        ArsenalFx.PixelRect(Projectile.Center, 6f, 6f, MathHelper.PiOver4, FusilladeArt.Ink);
        ArsenalFx.PixelRect(Projectile.Center, 2f, 2f, MathHelper.PiOver4, new Color(148, 255, 148));
        return false;
    }
}

// =============================================================================
// 52: Galvanic Arc Carbine Projectiles (Arc Bolt, Ground-Rod Pylon, Lightning Link)
// =============================================================================

public sealed class FusilladeArcBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 100;
        Projectile.extraUpdates = 1;
        Projectile.ArmorPenetration = 16;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.25f * BattleEffects.Flash, 0.78f * BattleEffects.Flash, 0.96f * BattleEffects.Flash);

        // If passing close to an active owner Ground-Rod Pylon, trigger a conductive relay pulse once
        if (Projectile.owner == Main.myPlayer && Projectile.localAI[0] == 0f)
        {
            int pylonType = ModContent.ProjectileType<FusilladeArcPylonProj>();
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != Projectile.owner || p.type != pylonType) continue;
                if (p.Center.DistanceSQ(Projectile.Center) <= 56f * 56f)
                {
                    Projectile.localAI[0] = 1f;
                    FusilladeArcPylonProj.DischargeNetwork(Projectile.GetSource_FromThis(), Projectile.owner, p, Projectile.damage);
                    break;
                }
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.GetGlobalNPC<FusilladeNpc>().ApplyArcCharge(240);
        ArsenalFx.DirectionalSparks(target.Center, -Projectile.velocity, DustID.Electric, 6, 4.6f, 0.85f, 0.95f);

        if (Projectile.owner != Main.myPlayer) return;

        // Chain 1 jagged lightning bolt to nearest valid neighbor within 260px
        int next = FusilladeUtil.FindNearestNpc(target.Center, 260f, excludeNpc: target.whoAmI, requireLos: true);
        if (next >= 0)
        {
            int arcDmg = Math.Max(1, (int)(Projectile.damage * 0.68f));
            FusilladeArcLinkProj.Spawn(Projectile.GetSource_OnHit(target), Projectile.owner, target.Center, Main.npc[next].Center, arcDmg, 2f);
            Main.npc[next].GetGlobalNPC<FusilladeNpc>().ApplyArcCharge(180);
        }

        // Also trigger any Pylon within 280px of the struck target
        int pylonType = ModContent.ProjectileType<FusilladeArcPylonProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.type != pylonType) continue;
            if (p.Center.DistanceSQ(target.Center) <= 280f * 280f && Collision.CanHitLine(target.Center, 2, 2, p.Center, 2, 2))
            {
                FusilladeArcLinkProj.Spawn(Projectile.GetSource_OnHit(target), Projectile.owner, target.Center, p.Center, Math.Max(1, (int)(Projectile.damage * 0.72f)), 2f);
                FusilladeArcPylonProj.DischargeNetwork(Projectile.GetSource_OnHit(target), Projectile.owner, p, Projectile.damage);
                break;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FusilladeArt.DrawTracerTrail(Projectile, new Color(46, 152, 224), new Color(216, 252, 255), 5f, 7);
        ArsenalFx.PixelRect(Projectile.Center, 10f, 10f, MathHelper.PiOver4, FusilladeArt.Ink);
        ArsenalFx.PixelRect(Projectile.Center, 6f, 6f, MathHelper.PiOver4, new Color(92, 238, 255));
        ArsenalFx.PixelRect(Projectile.Center, 2f, 2f, 0f, Color.White);
        return false;
    }
}

public sealed class FusilladeArcPylonProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    private int Phase => (int)Projectile.ai[0]; // 0 flying, 1 tile anchored, 2 latched on NPC
    private int HostIdx => (int)Projectile.ai[1] - 1;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 480;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 16;
    }

    public override bool? CanDamage() => Phase == 0 ? null : false;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Phase != 0) return;
        target.GetGlobalNPC<FusilladeNpc>().ApplyArcCharge(240);
        Projectile.ai[0] = 2f;
        Projectile.ai[1] = target.whoAmI + 1;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.netUpdate = true;
        BattleEffects.Play("Lock", target.Center, 0.45f, 0.2f, 2);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Phase != 0) return false;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.ai[0] = 1f;
            Projectile.netUpdate = true;
            BattleEffects.Play("Step", Projectile.Center, 0.50f, 0.12f, 2);
        }
        return false;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1800f * 1800f)
        {
            Projectile.Kill();
            return;
        }

        if (Phase == 0)
        {
            Projectile.velocity.Y = MathF.Min(14f, Projectile.velocity.Y + 0.24f);
            Projectile.rotation = Projectile.velocity.ToRotation();
        }
        else if (Phase == 2)
        {
            int idx = HostIdx;
            if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active && Main.npc[idx].life > 0)
                Projectile.Center = Main.npc[idx].Center;
            else
                Projectile.ai[0] = 1f;
        }

        if (Projectile.localAI[1] > 0f)
            Projectile.localAI[1]--;

        if (!Main.dedServ)
        {
            float pulse = 0.45f + 0.2f * MathF.Sin(Main.GameUpdateCount * 0.16f + Projectile.whoAmI);
            Lighting.AddLight(Projectile.Center, 0.2f * pulse, 0.72f * pulse, 0.92f * pulse);
        }
    }

    internal static void DischargeNetwork(Terraria.DataStructures.IEntitySource src, int owner, Projectile originPylon, int baseDamage)
    {
        if (originPylon.localAI[1] > 0f) return;
        originPylon.localAI[1] = 10f; // Brief anti-loop cooldown

        int pylonType = ModContent.ProjectileType<FusilladeArcPylonProj>();
        int arcDmg = Math.Max(1, (int)(baseDamage * 0.85f));

        // 1. Arc between twin pylons if another pylon is within 520px
        foreach (Projectile other in Main.ActiveProjectiles)
        {
            if (other.whoAmI == originPylon.whoAmI || other.owner != owner || other.type != pylonType) continue;
            if (other.Center.DistanceSQ(originPylon.Center) <= 520f * 520f && Collision.CanHitLine(originPylon.Center, 2, 2, other.Center, 2, 2))
            {
                FusilladeArcLinkProj.Spawn(src, owner, originPylon.Center, other.Center, arcDmg, 3f);
                other.localAI[1] = 10f;
            }
        }

        // 2. Shock up to 2 valid enemies within 260px of the pylon
        int trial = FusilladeUtil.ActiveTrial;
        int shocked = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (shocked >= 2) break;
            if (!FusilladeUtil.CanTargetNpc(npc, trial, allowDummy: true)) continue;
            if (npc.Center.DistanceSQ(originPylon.Center) > 260f * 260f) continue;
            if (!Collision.CanHitLine(originPylon.Center, 2, 2, npc.position, npc.width, npc.height)) continue;

            shocked++;
            FusilladeArcLinkProj.Spawn(src, owner, originPylon.Center, npc.Center, arcDmg, 2f);
            npc.GetGlobalNPC<FusilladeNpc>().ApplyArcCharge(180);
        }

        BattleEffects.Play("Gauss", originPylon.Center, 0.48f, 0.36f, 3);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 p = ArsenalFx.Snap2(Projectile.Center);
        float throb = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 0.2f + Projectile.whoAmI);
        Color cyan = new Color(92, 238, 255);

        if (Phase >= 1)
            ArsenalFx.ShockRing(p, 16f + throb * 3f, new Color(46, 134, 198), cyan, 2f, 12, 0.55f * BattleEffects.Flash);

        // Copper-coil grounding spike silhouette
        ArsenalFx.PixelRect(p, 10f, 18f, 0f, FusilladeArt.Ink);
        ArsenalFx.PixelRect(p, 6f, 14f, 0f, new Color(204, 126, 56));
        ArsenalFx.PixelRect(p - Vector2.UnitY * 4f, 10f, 4f, 0f, new Color(172, 196, 214));
        ArsenalFx.PixelRect(p - Vector2.UnitY * 8f, 6f, 6f, MathHelper.PiOver4, cyan);
        return false;
    }
}

public sealed class FusilladeArcLinkProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private Vector2 EndPoint => new(Projectile.ai[0], Projectile.ai[1]);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 700;

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 10;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 20;
    }

    internal static void Spawn(Terraria.DataStructures.IEntitySource src, int owner, Vector2 from, Vector2 to, int damage, float kb)
    {
        Projectile.NewProjectile(src, from, Vector2.Zero, ModContent.ProjectileType<FusilladeArcLinkProj>(),
            damage, kb, owner, to.X, to.Y);
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft == 9 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Targeting.Hits(targetHitbox, Projectile.Center, EndPoint, 16f);

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft / 10f;
        ArsenalFx.JaggedBolt(Projectile.Center, EndPoint, new Color(42, 152, 232), new Color(224, 252, 255),
            4f, 12f, Projectile.whoAmI * 23 + Projectile.timeLeft / 2, 7, fade);
        return false;
    }
}

// =============================================================================
// 53: Rotary Assault Cannon Projectiles (Rotary Round & Depleted-Core Burst)
// =============================================================================

public sealed class FusilladeRotaryRoundProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    private bool IsTracer => Projectile.ai[0] > 0.5f;
    private float HeatFrac => Math.Clamp(Projectile.ai[1], 0f, 1f);

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 120;
        Projectile.extraUpdates = 2;
        Projectile.ArmorPenetration = 14;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.ArmorPenetration = 14 + (IsTracer ? 8 : 0) + (int)(HeatFrac * 10f);
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsTracer)
            modifiers.SourceDamage *= 1.15f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (HeatFrac >= 0.7f)
            target.AddBuff(BuffID.OnFire, 120);
        ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, IsTracer ? DustID.GoldFlame : DustID.Torch, 4, 4.2f, 0.7f, 0.9f, true);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Color outer = IsTracer ? new Color(242, 134, 24) : new Color(188, 96, 38);
        Color core = IsTracer ? new Color(255, 250, 198) : new Color(255, 214, 134);
        FusilladeArt.DrawTracerTrail(Projectile, outer, core, IsTracer ? 5f : 3f, IsTracer ? 6 : 4);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 6f, Projectile.Center + dir * 5f, FusilladeArt.Ink, 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 5f, Projectile.Center + dir * 4f, core, 2f);
        return false;
    }
}

public sealed class FusilladeDepletedCoreProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    private float HeatRatio => Math.Clamp(Projectile.ai[0], 0.2f, 1f);

    public override void SetStaticDefaults() => BattleEffects.History(Type, 10);

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 5;
        Projectile.timeLeft = 75;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 28;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.ArmorPenetration = 24 + (int)(HeatRatio * 18f);
        }
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 1.0f * f, 0.62f * f, 0.16f * f);
            if (Projectile.timeLeft % (BattleEffects.Reduced ? 4 : 2) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.GoldFlame, 2, 2.8f, 0.45f, 1.05f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 240);
        target.AddBuff(BuffID.BrokenArmor, 300);
        BattleEffects.Play("Strike", target.Center, 0.50f, -0.14f, 3);
        BattleEffects.Burst(target.Center, new Color(255, 186, 56), 8, 5.2f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        BattleEffects.Play("Burst", Projectile.Center, 0.56f, -0.18f, 2);
        BattleEffects.Kick(Projectile.Center, 2.6f);
        ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.Torch, 10, 5.8f, 0.9f, 1.15f, true);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float w = MathHelper.Lerp(6f, 12f, HeatRatio);
        FusilladeArt.DrawTracerTrail(Projectile, new Color(224, 92, 22), new Color(255, 248, 198), w, 10);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 10f, Projectile.Center + dir * 9f, FusilladeArt.Ink, w + 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 8f, Projectile.Center + dir * 7f, new Color(255, 168, 42), w);
        ArsenalFx.PixelLine(Projectile.Center - dir * 5f, Projectile.Center + dir * 6f, new Color(255, 252, 218), MathF.Max(2f, w * 0.4f));
        return false;
    }
}
