using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Drifting underground spore-mine released during Broodheart Matriarch lunges and incubator barrages.
/// Pulses cleanly for 72 ticks with a readable ring before bursting into 4 short-range acid darts.
/// </summary>
public sealed class BroodheartSporeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/SporeNest";
    private const int FuseTicks = 72;

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = FuseTicks;
    }

    public override void AI()
    {
        Projectile.velocity *= 0.94f;
        Projectile.localAI[0]++;

        // If Broodheart assault ends or withdraws, silently vanish without detonating
        if (!BroodheartSystem.Instance.Active)
        {
            Projectile.localAI[1] = 1f;
            Projectile.Kill();
            return;
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.42f * flash, 0.72f * flash, 0.22f * flash);
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(ModContent.BuffType<BroodheartInfectionDebuff>(), 240);
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.localAI[1] > 0.5f) return;
        if (Projectile.TryGetGlobalProjectile<ShotOrigin>(out var origin) && origin.Canceled) return;

        if (!Main.dedServ)
        {
            BattleEffects.Play("Spit", Projectile.Center, 0.46f, -0.18f, 3);
            BattleEffects.Burst(Projectile.Center, BroodheartArt.AcidHot, 8, 4.2f);
        }

        if (Main.netMode == NetmodeID.MultiplayerClient || !BroodheartSystem.Instance.Active) return;

        // Split into 4 readable cardinal/diagonal acid darts with clear dodge gaps
        float baseAngle = (Projectile.identity % 2 == 0) ? 0f : MathHelper.PiOver4;
        int dmg = Math.Max(14, (int)(Projectile.damage * 0.85f));
        for (int i = 0; i < 4; i++)
        {
            Vector2 vel = (baseAngle + i * MathHelper.PiOver2).ToRotationVector2() * 6.4f;
            int id = Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, vel,
                ModContent.ProjectileType<BroodheartLashProj>(), dmg, 1f, Main.myPlayer, 1f);
            if ((uint)id < Main.maxProjectiles)
                BroodheartSystem.Instance.TagProjectile(Main.projectile[id]);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float frac = BroodheartArt.Clamp01(Projectile.localAI[0] / FuseTicks);
        float throb = MathF.Sin(Projectile.localAI[0] * (0.22f + frac * 0.35f));
        float sz = BroodheartArt.SnapEven(16f + frac * 6f + throb * 2f);
        Vector2 c = Projectile.Center;

        BroodheartArt.SteppedRing(Main.spriteBatch, Main.screenPosition, c, 24f + (1f - frac) * 14f, 2f,
            (frac > 0.72f ? BroodheartArt.WarnRed : BroodheartArt.AcidHot) * 0.85f, 14);
        BroodheartArt.OutlinedCluster(Main.spriteBatch, Main.screenPosition, c.X, c.Y, sz, sz,
            BroodheartArt.FleshDark, frac > 0.72f ? BroodheartArt.WarnRed : BroodheartArt.SporeHot, BroodheartArt.AcidHot);
        BroodheartArt.BoxWorld(Main.spriteBatch, Main.screenPosition, c.X, c.Y, 4f, 4f, BroodheartArt.CoreWhite);
        return false;
    }
}

/// <summary>
/// Crisp barbed chitin-acid lash projectile fired along telegraphed lanes and spore splits.
/// ai[0] == 0: heavy corridor lash (collides with tiles after brief clearance so enclosed walls shield players).
/// ai[0] == 1: lighter spore dart.
/// </summary>
public sealed class BroodheartLashProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    private bool IsDart => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 110;
    }

    public override void AI()
    {
        if (!BroodheartSystem.Instance.Active)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        // Allow heavy lashes 10 ticks to clear boss/incubator rock rim, then respect solid cavern walls
        Projectile.tileCollide = IsDart || Projectile.localAI[0] > 10f;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Color c = IsDart ? BroodheartArt.AcidMid : BroodheartArt.SporeHot;
            Lighting.AddLight(Projectile.Center, c.ToVector3() * 0.45f * BattleEffects.Flash);
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(IsDart ? BuffID.Venom : ModContent.BuffType<BroodheartInfectionDebuff>(), IsDart ? 120 : 210);
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.TryGetGlobalProjectile<ShotOrigin>(out var origin) && origin.Canceled) return;
        if (!Main.dedServ)
            BattleEffects.Burst(Projectile.Center, IsDart ? BroodheartArt.AcidHot : BroodheartArt.SporeHot, 5, 2.8f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 p = Projectile.Center;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Color outer = IsDart ? BroodheartArt.AcidDark : BroodheartArt.ChitinDark;
        Color mid = IsDart ? BroodheartArt.AcidHot : BroodheartArt.SporeHot;
        float len = IsDart ? 14f : 22f;

        BattleEffects.Line(p - dir * len, p + dir * 6f, BroodheartArt.Ink, IsDart ? 8f : 10f);
        BattleEffects.Line(p - dir * (len - 2f), p + dir * 4f, outer, IsDart ? 4f : 6f);
        BattleEffects.Line(p - dir * (len * 0.55f), p + dir * 4f, mid, 4f);
        BroodheartArt.BoxWorld(Main.spriteBatch, Main.screenPosition, p.X, p.Y, 4f, 4f, BroodheartArt.CoreWhite);
        return false;
    }
}

/// <summary>
/// Interactive ground bio-infection pool spawned by hatching incubators or high hive infection.
/// Inflicts BroodheartInfectionDebuff to players standing inside, and can be purged immediately by Action 1 Cauterize!
/// </summary>
public sealed class BroodheartAcidPoolProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    private const int PoolLife = 300;
    private const float HalfWidth = 44f;

    public override void SetDefaults()
    {
        Projectile.width = 88;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = PoolLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        // 24-tick warning fade-in before dealing contact damage
        if (Projectile.localAI[0] < 24f || Projectile.timeLeft < 20) return false;
        return null;
    }

    public override void AI()
    {
        if (!BroodheartSystem.Instance.Active)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        if (!Main.dedServ)
        {
            float fade = MathF.Min(1f, MathF.Min(Projectile.localAI[0] / 24f, Projectile.timeLeft / 24f));
            Lighting.AddLight(Projectile.Center, 0.30f * fade, 0.62f * fade, 0.16f * fade);
            if (Projectile.localAI[0] % (BattleEffects.Reduced ? 18 : 10) == 0 && Main.LocalPlayer.DistanceSQ(Projectile.Center) < 1600f * 1600f)
            {
                Vector2 pt = Projectile.Center + new Vector2(Main.rand.NextFloat(-HalfWidth + 6f, HalfWidth - 6f), -4f);
                BattleEffects.Sparks(pt, DustID.CursedTorch, 1, 1.2f, 0.8f, -Vector2.UnitY * 0.9f);
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(ModContent.BuffType<BroodheartInfectionDebuff>(), 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float age = Projectile.localAI[0];
        float fade = MathF.Min(1f, MathF.Min(age / 24f, Projectile.timeLeft / 24f));
        bool armed = age >= 24f;
        float pulse = 0.78f + 0.22f * MathF.Sin(age * 0.18f + Projectile.whoAmI);
        Vector2 c = Projectile.Center;

        BroodheartArt.BoxWorld(Main.spriteBatch, Main.screenPosition, c.X, c.Y + 2f, HalfWidth * 2f + 4f, 12f, BroodheartArt.Ink * (fade * 0.85f));
        BroodheartArt.BoxWorld(Main.spriteBatch, Main.screenPosition, c.X, c.Y + 2f, HalfWidth * 2f, 8f,
            (armed ? BroodheartArt.AcidDark : BroodheartArt.FleshDark) * (fade * 0.9f));
        BroodheartArt.BoxWorld(Main.spriteBatch, Main.screenPosition, c.X, c.Y, HalfWidth * 1.6f, 4f,
            (armed ? BroodheartArt.AcidMid : BroodheartArt.SporeHot) * (fade * pulse));
        if (armed)
        {
            float bx = MathF.Sin(age * 0.09f + Projectile.whoAmI * 2.1f) * (HalfWidth * 0.6f);
            BroodheartArt.BoxWorld(Main.spriteBatch, Main.screenPosition, c.X + bx, c.Y - 2f, 6f, 4f, BroodheartArt.AcidHot * fade);
        }
        return false;
    }
}

/// <summary>
/// Friendly homing synaptic bio-spine released by the player's equipped BroodheartGland drop.
/// Seeks hostile targets cleanly with line-of-sight respect and inflicts Venom + Ichor.
/// </summary>
public sealed class BroodheartSymbioteBolt : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 105;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 16;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Projectile.localAI[0] > 7f)
        {
            NPC target = FindTarget(540f);
            if (target != null)
            {
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 14.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.36f * BattleEffects.Flash, 0.72f * BattleEffects.Flash, 0.20f * BattleEffects.Flash);
    }

    private NPC FindTarget(float maxDist)
    {
        NPC best = null;
        float bestSq = maxDist * maxDist;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy(Projectile) || n.friendly) continue;
            float dSq = Projectile.Center.DistanceSQ(n.Center);
            if (dSq >= bestSq) continue;
            if (!Collision.CanHitLine(Projectile.Center, 2, 2, n.Center, 2, 2)) continue;
            bestSq = dSq;
            best = n;
        }
        return best;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Venom, 180);
        target.AddBuff(BuffID.Ichor, 180);
        if (!Main.dedServ)
            BattleEffects.Burst(target.Center, BroodheartArt.AcidHot, 6, 3.6f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 p = Projectile.Center;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        BattleEffects.Line(p - dir * 14f, p + dir * 6f, BroodheartArt.Ink, 8f);
        BattleEffects.Line(p - dir * 12f, p + dir * 4f, BroodheartArt.ChitinLight, 4f);
        BattleEffects.Line(p - dir * 6f, p + dir * 4f, BroodheartArt.AcidHot, 2f);
        BroodheartArt.BoxWorld(Main.spriteBatch, Main.screenPosition, p.X, p.Y, 4f, 4f, BroodheartArt.CoreWhite);
        return false;
    }
}
