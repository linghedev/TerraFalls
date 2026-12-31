using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Buffs;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// SealWeapon34 (Vanguard Trench Dirk): Piercing throwing knife flung during Feint Backstep.
/// Applies EdgeExposedBuff so the next LMB lunge stab executes a guaranteed critical burst.
/// </summary>
public sealed class EdgeThrownDirkProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 42;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.ArmorPenetration = 6;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Projectile.timeLeft < 30)
            Projectile.velocity.Y += 0.22f;

        if (!Main.dedServ && Main.rand.NextBool(3))
            ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.GoldFlame, 1, 2.0f, 0.4f, 0.75f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(ModContent.BuffType<EdgeExposedBuff>(), 300);
        if (!Main.dedServ)
        {
            BattleEffects.Play("Lock", target.Center, 0.44f, 0.36f, 2);
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.GoldFlame, 7, 4.4f, 0.5f, 1.0f);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Step", Projectile.Center, 0.36f, 0.25f, 2);
            ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.Iron, 5, 3.2f, 0.8f, 0.85f);
        }
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        BattleEffects.Trail(Projectile, EdgeArt.AccentAmber, 4f);
        EdgeArt.DrawWeaponWorld(EdgeWeaponId.TrenchDirk, Projectile.Center - Projectile.rotation.ToRotationVector2() * 14f,
            Projectile.rotation, Projectile.velocity.X < 0f ? -1 : 1, lightColor, 0.92f, empowered: true);
        return false;
    }
}

/// <summary>
/// SealWeapon38 (Serrated Hook-Cleaver): Tethered iron grappling hook.
/// Latches onto an enemy: pulls light enemies swiftly toward you, or zips you toward heavy/boss foes,
/// priming HookLatchTicks so your next LMB executes Butcher's Execution Cleave.
/// ai[0]: 0 = casting out, 1 = latched & reeling, 2 = returning empty
/// ai[1]: latched NPC whoAmI + 1 (0 if none)
/// </summary>
public sealed class EdgeHookProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private int Phase => (int)Projectile.ai[0];
    private int LatchedNpc => (int)Projectile.ai[1] - 1;
    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
        Projectile.ArmorPenetration = 10;
    }

    public override bool? CanDamage() => Phase == 0 ? null : false;

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Phase == 0)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                Projectile.ai[0] = 2f;
                Projectile.tileCollide = false;
                Projectile.netUpdate = true;
            }
            if (!Main.dedServ)
            {
                BattleEffects.Play("Strike", Projectile.Center, 0.46f, -0.10f, 2);
                ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.Iron, 6, 4.0f, 0.8f, 0.95f);
            }
        }
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Phase != 0 || !EdgeUtil.IsValidCombatTarget(target))
            return;

        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 300);
        target.GetGlobalNPC<EdgeGlobalNPC>().HookMarkTicks = 120;

        EdgePlayer ep = Pilot.GetModPlayer<EdgePlayer>();
        ep.HookLatchTicks = 105;
        ep.HookLatchNpc = target.whoAmI;

        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.ai[0] = 1f;
            Projectile.ai[1] = target.whoAmI + 1;
            Projectile.localAI[1] = 0f;
            Projectile.tileCollide = false;
            Projectile.netUpdate = true;

            bool heavyOrBoss = target.boss || target.knockBackResist <= 0.15f || target.width * target.height > 3200;
            if (heavyOrBoss)
            {
                // Zip player toward the heavy target safely via Collision.TileCollision!
                Vector2 pullDir = (target.Center - Arm).SafeNormalize(Vector2.UnitX * Pilot.direction);
                ep.BeginStep(pullDir * 14.5f, 10, fallThrough: pullDir.Y > 0.35f, fallGrace: 36);
            }
            else if (Main.netMode == NetmodeID.SinglePlayer)
            {
                // Pull lighter foe smoothly toward player
                Vector2 toPlayer = (Arm - target.Center).SafeNormalize(Vector2.UnitX);
                target.velocity = toPlayer * 12.5f + new Vector2(0f, -2.5f);
            }
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Lock", target.Center, 0.64f, -0.12f, 2);
            BattleEffects.Kick(target.Center, 2.6f);
            ArsenalFx.DirectionalSparks(target.Center, Arm - target.Center, DustID.Torch, 9, 4.8f, 0.6f, 1.1f);
        }
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || Arm.DistanceSQ(Projectile.Center) > 900f * 900f)
        {
            Projectile.Kill();
            return;
        }

        if (Phase == 0)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (Projectile.owner == Main.myPlayer && (Arm.Distance(Projectile.Center) >= 340f || Projectile.timeLeft <= 64))
            {
                Projectile.ai[0] = 2f;
                Projectile.tileCollide = false;
                Projectile.netUpdate = true;
            }
        }
        else if (Phase == 1)
        {
            // Latched brief taut reel animation (12 ticks)
            Projectile.localAI[1]++;
            int idx = LatchedNpc;
            if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active)
            {
                NPC npc = Main.npc[idx];
                Projectile.Center = npc.Center;
                Projectile.rotation = (npc.Center - Arm).ToRotation();
                if (Main.netMode == NetmodeID.Server && !npc.boss && npc.knockBackResist > 0.15f && Projectile.localAI[1] == 1f)
                {
                    Vector2 toP = (Arm - npc.Center).SafeNormalize(Vector2.UnitX);
                    npc.velocity = toP * 12.0f + new Vector2(0f, -2.2f);
                    npc.netUpdate = true;
                }
            }
            if (Projectile.localAI[1] >= 12f || Arm.Distance(Projectile.Center) <= 44f)
            {
                if (Projectile.owner == Main.myPlayer)
                    Projectile.Kill();
                return;
            }
        }
        else
        {
            // Fast empty chain return
            Vector2 back = Arm - Projectile.Center;
            float dist = back.Length();
            if (dist <= 28f)
            {
                if (Projectile.owner == Main.myPlayer)
                    Projectile.Kill();
                return;
            }
            Projectile.velocity = (back / dist) * 24f;
            Projectile.rotation = (-back).ToRotation();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        Vector2 delta = Projectile.Center - Arm;
        float dist = delta.Length();
        if (dist > 8f)
        {
            float rot = delta.ToRotation();
            int links = Math.Clamp((int)(dist / 12f), 2, 28);
            for (int i = 1; i < links; i++)
            {
                Vector2 pt = Vector2.Lerp(Arm, Projectile.Center, i / (float)links);
                ArsenalFx.PixelRect(pt, 10f, 6f, rot, EdgeArt.InkDark);
                ArsenalFx.PixelRect(pt, 6f, 2f, rot, Phase == 1 ? EdgeArt.AccentCinder : EdgeArt.SteelMid);
            }
        }

        // Hook barb head
        float r = Projectile.rotation;
        Vector2 d = r.ToRotationVector2();
        Vector2 p = new(-d.Y, d.X);
        ArsenalFx.PixelLine(Projectile.Center - d * 8f, Projectile.Center + d * 10f, EdgeArt.InkDark, 10f);
        ArsenalFx.PixelLine(Projectile.Center - d * 6f, Projectile.Center + d * 8f, EdgeArt.AccentCinder, 6f);
        ArsenalFx.PixelLine(Projectile.Center + d * 6f, Projectile.Center - d * 2f + p * 10f, EdgeArt.InkDark, 8f);
        ArsenalFx.PixelLine(Projectile.Center + d * 6f, Projectile.Center - d * 2f + p * 10f, new Color(255, 224, 172), 4f);
        return false;
    }
}

/// <summary>
/// SealWeapon39 (Valkyrie Wing-Glaives): Midair twin scissor wind-blade crescents.
/// ai[0]: side (+1 or -1) for converging scissor curve
/// </summary>
public sealed class EdgeGaleBladeProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private float Side => Projectile.ai[0] < 0f ? -1f : 1f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 34;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.ArmorPenetration = 10;
    }

    public override void AI()
    {
        // Gentle scissor curve inward toward centerline
        Projectile.velocity = Projectile.velocity.RotatedBy(-Side * 0.024f);
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash * 0.55f;
            Lighting.AddLight(Projectile.Center, 0.25f * f, 0.90f * f, 0.80f * f);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.IceTorch, 1, 2.6f, 0.6f, 0.85f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), target.Center, Projectile.velocity,
            0, 0f, Projectile.owner, EdgeImpactStyle.GaleScissor, 0.78f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float ang = Projectile.rotation;
        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        ArsenalFx.SlashRibbon(Projectile.Center - ang.ToRotationVector2() * 14f, 24f, 9f,
            ang - 0.85f, ang + 0.85f, EdgeArt.InkDark, EdgeArt.AccentTeal, new Color(236, 255, 250), 8, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon41 (Phase-Scythe Reaver):
/// ai[0] == 0: Delayed Phase Echo slash (telegraphs 12 ticks, snaps across arc for 7 ticks)
/// ai[0] == 1: Phase-Step Reaping Ring (hovers spinning 18 ticks, then snaps back to owner cutting foes)
/// </summary>
public sealed class EdgePhaseRingProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private bool IsRing => Projectile.ai[0] > 0.5f;
    private float Facing => Projectile.ai[1] < 0f ? -1f : 1f;
    private float Reach => Math.Max(78f, Projectile.ai[2]);
    private Player Pilot => Main.player[Projectile.owner];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 110;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.ArmorPenetration = 18;
    }

    public override bool ShouldUpdatePosition() => IsRing;

    public override bool? CanDamage()
    {
        if (IsRing) return null;
        return Projectile.localAI[0] is >= 12f and <= 18f ? null : false;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;

        if (!IsRing)
        {
            // Delayed Phase Echo Slash anchored in world space where the scythe swept
            if (Projectile.localAI[0] == 12f && !Main.dedServ)
                BattleEffects.Play("Gauss", Projectile.Center, 0.54f, 0.30f, 2);

            if (Projectile.localAI[0] >= 20f)
                Projectile.Kill();
            return;
        }

        // Reaping Ring: hover spin -> high-speed boomerang return to owner
        Player p = Pilot;
        if (!p.active || p.dead || p.DistanceSQ(Projectile.Center) > 1600f * 1600f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.rotation += 0.46f * Facing;
        if (Projectile.localAI[0] <= 18f)
        {
            Projectile.velocity *= 0.86f;
        }
        else
        {
            Vector2 toOwner = p.MountedCenter - Projectile.Center;
            float dist = toOwner.Length();
            if (dist <= 34f)
            {
                if (Projectile.owner == Main.myPlayer)
                    Projectile.Kill();
                return;
            }
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (toOwner / dist) * 24f, 0.28f);
        }

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash * 0.65f;
            Lighting.AddLight(Projectile.Center, 0.16f * f, 0.95f * f, 0.45f * f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (IsRing)
            return base.Colliding(projHitbox, targetHitbox);

        float aim = Projectile.velocity.ToRotation();
        float t = Math.Clamp((Projectile.localAI[0] - 12f) / 6f, 0f, 1f);
        float ang = aim + Facing * MathHelper.Lerp(-2.25f, 1.55f, t);
        Vector2 d = ang.ToRotationVector2();
        return Targeting.Hits(targetHitbox, Projectile.Center + d * 18f, Projectile.Center + d * Reach, 30f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), target.Center, Projectile.velocity,
            0, 0f, Projectile.owner, EdgeImpactStyle.PhaseShear, 0.92f);
        if (!Main.dedServ)
            BattleEffects.Play("Split", target.Center, 0.42f, 0.26f, 2);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float flash = BattleEffects.Flash;

        if (!IsRing)
        {
            float aim = Projectile.velocity.ToRotation();
            float a0 = aim + Facing * -2.25f;
            float a1 = aim + Facing * 1.55f;

            if (Projectile.localAI[0] < 12f)
            {
                // Crisp telegraphed emerald ghost arc before echo snap!
                float pulse = 0.35f + 0.45f * (Projectile.localAI[0] / 12f);
                ArsenalFx.SlashRibbon(Projectile.Center, Reach - 10f, 4f, a0, a1,
                    EdgeArt.InkDark, EdgeArt.AccentEmerald, EdgeArt.AccentEmerald, 10, pulse * 0.65f);
            }
            else
            {
                float fade = Math.Clamp(1f - (Projectile.localAI[0] - 12f) / 8f, 0f, 1f);
                ArsenalFx.SlashRibbon(Projectile.Center, Reach - 10f, 14f, a0, a1,
                    EdgeArt.InkDark, EdgeArt.AccentEmerald, new Color(224, 255, 238), 10, fade);
            }
            return false;
        }

        // Spinning emerald Reaping Ring with twin scythe crescents
        BattleEffects.Trail(Projectile, EdgeArt.AccentEmerald, 7f);
        for (int i = 0; i < 2; i++)
        {
            float a = Projectile.rotation + i * MathHelper.Pi;
            ArsenalFx.SlashRibbon(Projectile.Center, 24f, 8f, a - 1.05f, a + 0.65f,
                EdgeArt.InkDark, EdgeArt.AccentEmerald, new Color(224, 255, 238), 6, 0.92f * flash);
        }
        ArsenalFx.PixelRect(Projectile.Center, 10f, 10f, Projectile.rotation, EdgeArt.InkDark);
        ArsenalFx.PixelRect(Projectile.Center, 6f, 6f, Projectile.rotation, EdgeArt.AccentEmerald);
        return false;
    }
}

/// <summary>
/// SealWeapon43 (Tempest Naginata):
/// ai[0] == 0: Beat-4 Forked Lightning Piercer projectile
/// ai[0] == 1: Standard Iai Tempest Cut (20-tile stepped lightning seam)
/// ai[0] == 2: Perfect-Timing / Counter Zero-Delay Storm Sever (26-tile seam + 3 thunder bursts)
/// </summary>
public sealed class EdgeTempestBoltProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private int Mode => (int)Projectile.ai[0];
    private bool IsSeam => Mode >= 1;
    private float SeamLength => Mode == 2 ? 416f : 320f;
    private Vector2 SeamEnd;
    private bool _seamComputed;
    private bool _burstsSpawned;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 24;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 20;
    }

    public override bool ShouldUpdatePosition() => !IsSeam;

    public override bool? CanDamage()
    {
        if (!IsSeam) return null;
        return Projectile.localAI[0] is >= 3f and <= 7f ? null : false;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;

        if (!IsSeam)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (Projectile.localAI[0] == 1f)
                Projectile.timeLeft = 32;
            if (!Main.dedServ && Main.rand.NextBool(2))
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.PurpleTorch, 1, 3.0f, 0.6f, 1.0f);
            return;
        }

        if (!_seamComputed)
        {
            _seamComputed = true;
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            SeamEnd = Targeting.End(Projectile.Center, dir, SeamLength);
            Projectile.timeLeft = Mode == 2 ? 18 : 14;
        }

        if (Mode == 2 && !_burstsSpawned && Projectile.localAI[0] >= 4f)
        {
            _burstsSpawned = true;
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                for (int i = 1; i <= 3; i++)
                {
                    Vector2 pt = Vector2.Lerp(Projectile.Center, SeamEnd, i / 3.5f);
                    EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), pt, dir,
                        (int)(Projectile.damage * 0.45f), Projectile.knockBack * 0.6f,
                        Projectile.owner, EdgeImpactStyle.TempestSever, 1.15f);
                }
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsSeam)
            return base.Colliding(projHitbox, targetHitbox);
        return Targeting.Hits(targetHitbox, Projectile.Center, SeamEnd, Mode == 2 ? 32f : 24f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 240);
        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.PurpleTorch, 7, 5.2f, 0.7f, 1.1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Color outer = new(76, 36, 164);
        Color core = new(246, 238, 255);

        if (!IsSeam)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            int seed = Projectile.whoAmI * 31 + (int)(Main.GameUpdateCount / 3) * 19;
            ArsenalFx.JaggedBolt(Projectile.Center - dir * 34f, Projectile.Center + dir * 16f,
                outer, EdgeArt.AccentVolt, 6f, 6f, seed, 4, 0.95f);
            ArsenalFx.JaggedBolt(Projectile.Center - dir * 24f, Projectile.Center + dir * 16f,
                EdgeArt.AccentVolt, core, 2f, 4f, seed + 7, 4, 0.95f);
            return false;
        }

        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        int sSeed = Projectile.whoAmI * 53 + (BattleEffects.Reduced ? 0 : (Projectile.timeLeft / 4) * 13);
        if (Projectile.localAI[0] < 3f)
        {
            // Crisp 2-tick iai line telegraph!
            ArsenalFx.PixelLine(Projectile.Center, SeamEnd, EdgeArt.AccentVolt * 0.72f, 2f);
        }
        else
        {
            ArsenalFx.JaggedBolt(Projectile.Center, SeamEnd, outer, EdgeArt.AccentVolt, Mode == 2 ? 10f : 6f, 11f, sSeed, 9, fade);
            ArsenalFx.JaggedBolt(Projectile.Center, SeamEnd, EdgeArt.AccentVolt, core, Mode == 2 ? 4f : 2f, 6f, sSeed + 11, 9, fade);
        }
        return false;
    }
}

/// <summary>
/// SealWeapon45 (Void-Crowned Executioner):
/// ai[0] == 0: Ranged Sovereign Rift Crescent wave
/// ai[0] == 1: Void Tether Execution Lance (triggers VoidVerdict cross-fissure on hit!)
/// </summary>
public sealed class EdgeVoidRiftProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private bool IsLance => Projectile.ai[0] > 0.5f;
    private bool Empowered => Projectile.ai[1] > 0.5f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 40;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.ArmorPenetration = 26;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (IsLance && Projectile.localAI[0] == 0f)
        {
            Projectile.penetrate = 1;
            Projectile.timeLeft = 28;
        }
        Projectile.localAI[0]++;

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash * 0.72f;
            Lighting.AddLight(Projectile.Center, 0.90f * f, 0.22f * f, 0.86f * f);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Shadowflame, 1, 3.0f, 0.6f, 1.0f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        bool alreadyDoomed = target.HasBuff(ModContent.BuffType<EdgeDoomBuff>());
        target.AddBuff(ModContent.BuffType<EdgeDoomBuff>(), 300);

        if (IsLance || alreadyDoomed || Empowered)
        {
            float dmgMult = IsLance ? (alreadyDoomed || target.life < target.lifeMax * 0.5f ? 1.15f : 0.75f) : 0.58f;
            EdgeUtil.SpawnImpact(Projectile.GetSource_FromThis(), target.Center, Projectile.velocity,
                (int)(Projectile.damage * dmgMult), Projectile.knockBack, Projectile.owner,
                EdgeImpactStyle.VoidVerdict, IsLance ? 1.30f : 1.05f);
            BattleEffects.Play("Rift", target.Center, 0.64f, 0.16f, 2);
            BattleEffects.Kick(target.Center, 3.4f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float ang = Projectile.rotation;
        Vector2 dir = ang.ToRotationVector2();
        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);

        if (IsLance)
        {
            BattleEffects.Trail(Projectile, EdgeArt.AccentVoid, 8f);
            ArsenalFx.PixelLine(Projectile.Center - dir * 32f, Projectile.Center + dir * 22f, EdgeArt.InkDark * fade, 14f);
            ArsenalFx.PixelLine(Projectile.Center - dir * 28f, Projectile.Center + dir * 20f, EdgeArt.AccentVoid * fade, 8f);
            ArsenalFx.PixelLine(Projectile.Center - dir * 18f, Projectile.Center + dir * 22f, new Color(255, 234, 254) * (fade * BattleEffects.Flash), 4f);
            return false;
        }

        // Twin-prong Sovereign Rift Crescent
        ArsenalFx.SlashRibbon(Projectile.Center - dir * 22f, 44f, 14f, ang - 1.15f, ang + 1.15f,
            EdgeArt.InkDark, EdgeArt.AccentVoid, new Color(255, 234, 254), 10, fade);
        ArsenalFx.SlashRibbon(Projectile.Center - dir * 14f, 34f, 6f, ang - 0.90f, ang + 0.90f,
            new Color(74, 18, 98), new Color(255, 234, 254), Color.White, 8, fade * 0.85f);
        return false;
    }
}

/// <summary>
/// Unified bespoke hit & impact burst projectile rendering all 12 EdgeImpactStyle animations.
/// ai[0]: EdgeImpactStyle (0..11), ai[1]: power scale (0.5..2.0), ai[2]: extra flag
/// </summary>
public sealed class EdgeImpactProj : ModProjectile
{
    public override string Texture => EdgeUtil.FallbackWeaponTex;

    private EdgeImpactStyle Style => (EdgeImpactStyle)Math.Clamp((int)Projectile.ai[0], 0, 11);
    private float Power => Math.Clamp(Projectile.ai[1] <= 0f ? 1f : Projectile.ai[1], 0.45f, 2.0f);

    private int TotalLife => Style switch
    {
        EdgeImpactStyle.SolarGeyser or EdgeImpactStyle.VoidVerdict => 18,
        EdgeImpactStyle.FurnaceSlag or EdgeImpactStyle.PlungeShock or EdgeImpactStyle.BreacherCrater => 16,
        _ => 13
    };

    private float HitRadius => Style switch
    {
        EdgeImpactStyle.SolarGeyser => 92f * Power,
        EdgeImpactStyle.VoidVerdict => 96f * Power,
        EdgeImpactStyle.FurnaceSlag => 94f * Power,
        EdgeImpactStyle.PlungeShock => 88f * Power,
        EdgeImpactStyle.AegisCone => 84f * Power,
        EdgeImpactStyle.BreacherCrater => 76f * Power,
        EdgeImpactStyle.HookRupture => 74f * Power,
        EdgeImpactStyle.TempestSever => 76f * Power,
        _ => 58f * Power
    };

    public override void SetDefaults()
    {
        Projectile.width = 240;
        Projectile.height = 240;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 18;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 14;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (Projectile.damage <= 0) return false;
        return Projectile.localAI[0] == 2f ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Style == EdgeImpactStyle.SolarGeyser)
        {
            // Tall vertical solar column + ground crater
            float halfW = 46f * Power;
            float height = 148f * Power;
            Rectangle col = new((int)(Projectile.Center.X - halfW), (int)(Projectile.Center.Y - height),
                (int)(halfW * 2f), (int)(height + 24f));
            return col.Intersects(targetHitbox);
        }

        float r = HitRadius;
        return Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= r * r;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.timeLeft = TotalLife;
            if (!Main.dedServ)
                SpawnBurstDust();
        }
        Projectile.localAI[0]++;

        if (!Main.dedServ)
        {
            float fade = Projectile.timeLeft / (float)Math.Max(1, TotalLife) * BattleEffects.Flash;
            Color light = Style switch
            {
                EdgeImpactStyle.ExposedSlash => EdgeArt.AccentAmber,
                EdgeImpactStyle.BreacherCrater => EdgeArt.AccentOrange,
                EdgeImpactStyle.RiposteCross => EdgeArt.AccentCyan,
                EdgeImpactStyle.PlungeShock => EdgeArt.AccentCrimson,
                EdgeImpactStyle.HookRupture => EdgeArt.AccentCinder,
                EdgeImpactStyle.GaleScissor => EdgeArt.AccentTeal,
                EdgeImpactStyle.AegisCone => EdgeArt.AccentGold,
                EdgeImpactStyle.PhaseShear => EdgeArt.AccentEmerald,
                EdgeImpactStyle.FurnaceSlag => EdgeArt.AccentMagma,
                EdgeImpactStyle.TempestSever => EdgeArt.AccentVolt,
                EdgeImpactStyle.SolarGeyser => EdgeArt.AccentSolar,
                EdgeImpactStyle.VoidVerdict => EdgeArt.AccentVoid,
                _ => Color.White
            };
            Lighting.AddLight(Projectile.Center, light.R / 255f * fade, light.G / 255f * fade, light.B / 255f * fade);
        }
    }

    private void SpawnBurstDust()
    {
        int dust = Style switch
        {
            EdgeImpactStyle.ExposedSlash => DustID.GoldFlame,
            EdgeImpactStyle.BreacherCrater => DustID.Stone,
            EdgeImpactStyle.RiposteCross => DustID.Electric,
            EdgeImpactStyle.PlungeShock => DustID.Blood,
            EdgeImpactStyle.HookRupture => DustID.Torch,
            EdgeImpactStyle.GaleScissor => DustID.IceTorch,
            EdgeImpactStyle.AegisCone => DustID.GoldFlame,
            EdgeImpactStyle.PhaseShear => DustID.CursedTorch,
            EdgeImpactStyle.FurnaceSlag => DustID.Torch,
            EdgeImpactStyle.TempestSever => DustID.PurpleTorch,
            EdgeImpactStyle.SolarGeyser => DustID.GoldFlame,
            EdgeImpactStyle.VoidVerdict => DustID.Shadowflame,
            _ => DustID.Iron
        };
        int count = Math.Clamp((int)(8 * Power), 4, 14);
        ArsenalFx.DirectionalSparks(Projectile.Center, Projectile.velocity, dust, count, 5.2f * Power, 1.2f, 1.05f,
            gravity: Style is EdgeImpactStyle.BreacherCrater or EdgeImpactStyle.PlungeShock);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        switch (Style)
        {
            case EdgeImpactStyle.BreacherCrater:
            case EdgeImpactStyle.FurnaceSlag:
            case EdgeImpactStyle.SolarGeyser:
                target.AddBuff(ModContent.BuffType<EdgeSunderBuff>(), 240);
                break;
            case EdgeImpactStyle.HookRupture:
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 300);
                break;
            case EdgeImpactStyle.TempestSever:
                target.AddBuff(BuffID.Electrified, 240);
                break;
            case EdgeImpactStyle.VoidVerdict:
                target.AddBuff(ModContent.BuffType<EdgeDoomBuff>(), 300);
                break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        EdgeArt.DrawImpact(Style, Projectile.Center, Projectile.velocity,
            Projectile.timeLeft, TotalLife, Power, Projectile.whoAmI * 47 + (int)Style * 19);
        return false;
    }
}
