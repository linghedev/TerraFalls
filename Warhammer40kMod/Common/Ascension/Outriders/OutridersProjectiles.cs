using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Unified hostile ordnance for all 9 Outriders faction units.
/// ai[0]: 0 Scrap Flak, 1 Incendiary Canister, 2 Azure Pulse, 3 Azure Rail Lance,
///        4 Azure Micro-Missile, 5 Machine Voltaic Bolt, 6 Machine Siege Mortar.
/// Strictly non-destructive to tiles.
/// </summary>
public sealed class OutridersEnemyShotProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int Kind => (int)Projectile.ai[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 6;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int kind = Kind;

        if (kind == 1) // Incendiary canister arc
            Projectile.velocity.Y = MathF.Min(13f, Projectile.velocity.Y + 0.24f);
        else if (kind == 6) // Machine Siege Mortar high arc
            Projectile.velocity.Y = MathF.Min(15f, Projectile.velocity.Y + 0.2f);
        else if (kind == 4 && Projectile.localAI[0] < 48f) // Gentle homing micro-missile
        {
            Player target = FindNearestPlayer(Projectile.Center, 680f);
            if (target != null)
            {
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 10.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.06f);
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            Color tint = ShotColor(kind);
            Lighting.AddLight(Projectile.Center, tint.ToVector3() * 0.4f);
        }
    }

    private static Player FindNearestPlayer(Vector2 pos, float maxRange)
    {
        Player best = null;
        float bestSq = maxRange * maxRange;
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost) continue;
            float d = p.DistanceSQ(pos);
            if (d < bestSq) { bestSq = d; best = p; }
        }
        return best;
    }

    private static Color ShotColor(int kind) => kind switch
    {
        0 or 1 => OutridersArt.ScrapHot,
        2 or 3 => OutridersArt.AzureHot,
        4 => OutridersArt.AzureAmber,
        _ => OutridersArt.ForgeHot
    };

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Kind is 1 or 6) target.AddBuff(BuffID.OnFire, 150);
        else if (Kind == 5) target.AddBuff(BuffID.Electrified, 60);
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ) return;
        Color c = ShotColor(Kind);
        BattleEffects.Burst(Projectile.Center, c, Kind == 6 ? 10 : 5, Kind == 6 ? 4.8f : 2.8f);
        if (Kind == 6)
            BattleEffects.Play("Burst", Projectile.Center, 0.48f, -0.25f, 3);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        Vector2 sp = Main.screenPosition;
        Color c = ShotColor(Kind);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);

        if (Kind == 3) // Crisp Azure Rail Lance
        {
            OutridersArt.Line(sb, sp, Projectile.Center - dir * 24f, Projectile.Center + dir * 10f, OutridersArt.Ink, 8f);
            OutridersArt.Line(sb, sp, Projectile.Center - dir * 22f, Projectile.Center + dir * 8f, OutridersArt.AzureHot, 4f);
            OutridersArt.Line(sb, sp, Projectile.Center - dir * 12f, Projectile.Center + dir * 8f, Color.White, 2f);
        }
        else if (Kind == 6) // Heavy Brass Siege Mortar Shell
        {
            OutridersArt.OutlinedBox(sb, sp, Projectile.Center, 16f, 10f, Projectile.rotation, OutridersArt.ForgeBrassHi, OutridersArt.Ink);
            OutridersArt.Box(sb, sp, Projectile.Center + dir * 5f, 6f, 6f, Projectile.rotation, OutridersArt.ForgeCore);
        }
        else
        {
            OutridersArt.Line(sb, sp, Projectile.Center - dir * 12f, Projectile.Center + dir * 6f, OutridersArt.Ink, 8f);
            OutridersArt.Line(sb, sp, Projectile.Center - dir * 10f, Projectile.Center + dir * 5f, c, 4f);
            OutridersArt.Box(sb, sp, Projectile.Center + dir * 3f, 4f, 4f, 0f, Color.White);
        }
        return false;
    }
}

/// <summary>
/// Friendly Scrap Ram-Truck roof flak round. Fast punchy burst shell with fiery impact.
/// </summary>
public sealed class OutridersRigFlakProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 75;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 10;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity.Y += 0.06f;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.72f, 0.36f, 0.12f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire, 180);
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ) return;
        BattleEffects.Burst(Projectile.Center, OutridersArt.ScrapHot, 6, 3.6f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        OutridersArt.Line(Main.spriteBatch, Main.screenPosition, Projectile.Center - dir * 14f, Projectile.Center + dir * 6f, OutridersArt.Ink, 8f);
        OutridersArt.Line(Main.spriteBatch, Main.screenPosition, Projectile.Center - dir * 12f, Projectile.Center + dir * 4f, OutridersArt.ScrapHot, 4f);
        OutridersArt.Box(Main.spriteBatch, Main.screenPosition, Projectile.Center + dir * 4f, 4f, 4f, 0f, OutridersArt.ScrapCore);
        return false;
    }
}

/// <summary>
/// Friendly Scrap Ram-Truck spiked plow ramming hitbox & Turbo Ram Surge shockwave.
/// ai[0] == 1f -> empowered Turbo Ram Surge burst.
/// </summary>
public sealed class OutridersRigRamProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";
    private bool Empowered => Projectile.ai[0] > 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 54;
        Projectile.height = 46;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 10;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 14;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead) { Projectile.Kill(); return; }
        int dir = owner.direction >= 0 ? 1 : -1;
        Projectile.Center = owner.Bottom + new Vector2(dir * 38f, -20f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Empowered) target.AddBuff(BuffID.OnFire, 240);
        if (!Main.dedServ)
        {
            BattleEffects.Play("Hammer", target.Center, 0.46f, -0.1f, 2);
            BattleEffects.Burst(target.Center, OutridersArt.ScrapHot, 8, 4.4f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !Empowered) return false;
        float t = Projectile.timeLeft / 10f;
        OutridersArt.Ring(Main.spriteBatch, Main.screenPosition, Projectile.Center, 22f + (1f - t) * 32f, OutridersArt.ScrapHot * (t * BattleEffects.Flash), 4f, 10);
        return false;
    }
}

/// <summary>
/// Friendly Azure Jet Combat Suit twin pulse-rail bolt. High velocity, pierces 2 foes.
/// </summary>
public sealed class OutridersSuitRailProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 70;
        Projectile.tileCollide = true;
        Projectile.extraUpdates = 1;
        Projectile.ArmorPenetration = 16;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.22f, 0.72f, 0.88f);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
            BattleEffects.Burst(Projectile.Center, OutridersArt.AzureHot, 5, 3.2f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        OutridersArt.Line(Main.spriteBatch, Main.screenPosition, Projectile.Center - dir * 24f, Projectile.Center + dir * 10f, OutridersArt.Ink, 8f);
        OutridersArt.Line(Main.spriteBatch, Main.screenPosition, Projectile.Center - dir * 22f, Projectile.Center + dir * 8f, OutridersArt.AzureHot, 4f);
        OutridersArt.Line(Main.spriteBatch, Main.screenPosition, Projectile.Center - dir * 10f, Projectile.Center + dir * 8f, Color.White, 2f);
        return false;
    }
}

/// <summary>
/// Friendly Azure Jet Combat Suit homing micro-missile. Prioritizes Drone-marked targets.
/// </summary>
public sealed class OutridersSuitMissileProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 110;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 14;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Projectile.localAI[0] > 8f)
        {
            NPC target = FindMissileTarget(Projectile.Center, 660f);
            if (target != null)
            {
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 14.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.11f);
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.78f, 0.58f, 0.16f);
    }

    private static NPC FindMissileTarget(Vector2 from, float maxRange)
    {
        NPC best = null;
        float bestScore = maxRange * maxRange;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            float dSq = n.DistanceSQ(from);
            if (dSq > maxRange * maxRange) continue;
            bool marked = n.GetGlobalNPC<OutridersNpcTag>().MarkedTicks > 0;
            float score = marked ? dSq * 0.35f : dSq;
            if (score < bestScore) { bestScore = score; best = n; }
        }
        return best;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ) return;
        BattleEffects.Play("Burst", Projectile.Center, 0.38f, 0.25f, 3);
        BattleEffects.Burst(Projectile.Center, OutridersArt.AzureAmber, 7, 3.8f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        OutridersArt.Line(Main.spriteBatch, Main.screenPosition, Projectile.Center - dir * 14f, Projectile.Center + dir * 4f, OutridersArt.Ink, 8f);
        OutridersArt.Line(Main.spriteBatch, Main.screenPosition, Projectile.Center - dir * 12f, Projectile.Center + dir * 2f, OutridersArt.AzureAmber, 4f);
        OutridersArt.Box(Main.spriteBatch, Main.screenPosition, Projectile.Center + dir * 4f, 4f, 4f, 0f, Color.White);
        return false;
    }
}

/// <summary>
/// Friendly Orbiting Tactical Linked Drone maintained by the Azure Jet Combat Suit.
/// Auto-marks enemies with a visible Markerlink beam and fires synchronized convergent bursts
/// whenever the pilot fires the Suit Railgun, plus passive cover fire.
/// </summary>
public sealed class OutridersAllyDroneProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int Slot => (int)Projectile.ai[0];
    private int MarkedNpc => (int)Projectile.ai[1] - 1;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 60;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || !owner.GetModPlayer<OutridersMachinePlayer>().InJetSuit)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 30;

        float angle = Main.GameUpdateCount * 0.055f + Slot * MathHelper.Pi;
        Vector2 desired = owner.Center + new Vector2(MathF.Cos(angle) * 66f, -38f + MathF.Sin(angle * 1.3f) * 20f);
        Projectile.Center = Vector2.Lerp(Projectile.Center, desired, 0.16f);

        // Acquire nearest enemy to mark & provide support fire
        NPC target = FindBestTarget(Projectile.Center, 540f);
        Projectile.ai[1] = target != null ? target.whoAmI + 1 : 0;

        if (target != null)
        {
            target.GetGlobalNPC<OutridersNpcTag>().MarkedTicks = 90;
            if (Projectile.owner == Main.myPlayer && ++Projectile.localAI[0] >= 52)
            {
                Projectile.localAI[0] = 0;
                Vector2 aim = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX * owner.direction);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    aim * 15f,
                    ModContent.ProjectileType<OutridersSuitRailProj>(),
                    Math.Max(1, Projectile.damage),
                    2f,
                    Projectile.owner);
                if (!Main.dedServ) BattleEffects.Play("Las", Projectile.Center, 0.28f, 0.3f, 2);
            }
        }
    }

    internal void FireSynchronizedShot(Vector2 aimWorld, int damage)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Vector2 targetPos = aimWorld;
        int m = MarkedNpc;
        if ((uint)m < Main.maxNPCs && Main.npc[m].active && Main.npc[m].life > 0 && Main.npc[m].DistanceSQ(aimWorld) < 280f * 280f)
            targetPos = Main.npc[m].Center;

        Vector2 dir = (targetPos - Projectile.Center).SafeNormalize(Vector2.UnitX);
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            Projectile.Center,
            dir * 17.5f,
            ModContent.ProjectileType<OutridersSuitRailProj>(),
            Math.Max(1, damage),
            2.5f,
            Projectile.owner);
    }

    private static NPC FindBestTarget(Vector2 from, float range)
    {
        NPC best = null;
        float bestSq = range * range;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            float d = n.DistanceSQ(from);
            if (d < bestSq && Collision.CanHitLine(from, 2, 2, n.position, n.width, n.height))
            {
                bestSq = d;
                best = n;
            }
        }
        return best;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        Vector2 sp = Main.screenPosition;
        Player owner = Main.player[Projectile.owner];
        float flash = BattleEffects.Flash;

        // Visible cyan data-link tether to Jet Suit pilot
        if (owner is { active: true })
            OutridersArt.Line(sb, sp, Projectile.Center, owner.Center + new Vector2(0f, -14f), OutridersArt.AzureHot * (0.34f * flash), 2f);

        // Visible Markerlink laser onto locked target
        int m = MarkedNpc;
        if ((uint)m < Main.maxNPCs && Main.npc[m].active && Main.npc[m].life > 0)
        {
            OutridersArt.Line(sb, sp, Projectile.Center, Main.npc[m].Center, OutridersArt.AzureAmber * (0.42f * flash), 2f);
            OutridersArt.Ring(sb, sp, Main.npc[m].Center, 16f, OutridersArt.AzureAmber * (0.65f * flash), 2f, 8);
        }

        // Crisp 2x2 saucer drone sprite
        OutridersArt.OutlinedBox(sb, sp, Projectile.Center, 22f, 8f, 0f, OutridersArt.AzureMid, OutridersArt.Ink);
        OutridersArt.Box(sb, sp, Projectile.Center + new Vector2(0f, -2f), 14f, 2f, 0f, OutridersArt.AzureTrim);
        OutridersArt.Box(sb, sp, Projectile.Center + new Vector2(owner.direction * 4f, 0f), 4f, 4f, 0f, OutridersArt.AzureHot * flash);
        return false;
    }
}

/// <summary>
/// Friendly Deployable Siege Artillery Battery (Obtainable Machine #3).
/// Snaps cleanly onto solid ground without editing tiles, fires arcing armor-piercing siege shells
/// autonomously, executes 3-shell Fire-for-Effect barrages on Right-Click, and maintains 2 point-defense servos.
/// </summary>
public sealed class OutridersAllyArtilleryProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private float AimAngle { get => Projectile.ai[0]; set => Projectile.ai[0] = value; }
    private int RecoilTicks { get => (int)Projectile.ai[1]; set => Projectile.ai[1] = value; }
    private int FireCooldown { get => (int)Projectile.ai[2]; set => Projectile.ai[2] = value; }

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 5 * 60 * 60; // 5 minutes
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 2200f * 2200f)
        {
            Projectile.Kill();
            return;
        }

        owner.AddBuff(ModContent.BuffType<OutridersArtilleryBuff>(), 10);

        if (RecoilTicks > 0) RecoilTicks--;
        if (FireCooldown > 0) FireCooldown--;

        // Maintain 2 tiny point-defense micro-servos around this artillery battery
        if (Projectile.owner == Main.myPlayer && Main.GameUpdateCount % 30 == 0)
            EnsureDefenseServos(owner);

        // Autonomous target acquisition & arcing shell fire
        if (Projectile.owner == Main.myPlayer && FireCooldown <= 0)
        {
            NPC target = FindArtilleryTarget(Projectile.Center, 920f);
            if (target != null)
            {
                FireShellAt(target.Center, overcharged: false);
                FireCooldown = 76;
            }
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.62f, 0.42f, 0.14f);
    }

    private void EnsureDefenseServos(Player owner)
    {
        int servoType = ModContent.ProjectileType<OutridersAllyServoProj>();
        bool has0 = false, has1 = false;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != owner.whoAmI || p.type != servoType) continue;
            if ((int)p.ai[1] == 0) has0 = true;
            else has1 = true;
        }
        if (!has0)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + new Vector2(-28f, -24f), Vector2.Zero, servoType, Math.Max(1, Projectile.damage / 3), 2f, owner.whoAmI, 0f, 0f);
        if (!has1)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + new Vector2(28f, -24f), Vector2.Zero, servoType, Math.Max(1, Projectile.damage / 3), 2f, owner.whoAmI, 0f, 1f);
    }

    internal void FireDesignatedBarrage(Vector2 targetPos)
    {
        if (Projectile.owner != Main.myPlayer) return;
        for (int i = 0; i < 3; i++)
        {
            Vector2 spreadSpot = targetPos + new Vector2((i - 1) * 58f, 0f);
            FireShellAt(spreadSpot, overcharged: true, extraFlight: i * 6);
        }
        FireCooldown = Math.Max(FireCooldown, 65);
    }

    private void FireShellAt(Vector2 targetPos, bool overcharged, int extraFlight = 0)
    {
        Vector2 muzzle = Projectile.Bottom + new Vector2(0f, -34f);
        Vector2 delta = targetPos - muzzle;
        AimAngle = Math.Clamp(MathF.Atan2(Math.Min(-70f, delta.Y - 120f), delta.X), -MathHelper.Pi + 0.35f, -0.35f);
        RecoilTicks = 12;

        Vector2 vel = OutridersSystem.SolveBallisticArc(muzzle, targetPos, gravity: 0.24f, flightTicks: 42 + extraFlight);
        int dmg = overcharged ? (int)(Projectile.damage * 1.25f) : Projectile.damage;
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            muzzle + AimAngle.ToRotationVector2() * 24f,
            vel,
            ModContent.ProjectileType<OutridersArtilleryShellProj>(),
            Math.Max(1, dmg),
            6.5f,
            Projectile.owner,
            ai0: overcharged ? 1f : 0f);
        Projectile.netUpdate = true;

        if (!Main.dedServ)
        {
            BattleEffects.Play("Burst", muzzle, overcharged ? 0.68f : 0.52f, -0.28f, 3);
            BattleEffects.Kick(muzzle, overcharged ? 3.2f : 1.6f, 700f);
        }
    }

    private static NPC FindArtilleryTarget(Vector2 from, float maxRange)
    {
        NPC best = null;
        float bestSq = maxRange * maxRange;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            float d = n.DistanceSQ(from);
            if (d < bestSq) { bestSq = d; best = n; }
        }
        return best;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        OutridersArt.DrawAllyArtillery(Main.spriteBatch, Main.screenPosition, Projectile.Bottom, AimAngle, RecoilTicks, Projectile.timeLeft, lightColor);
        return false;
    }
}

/// <summary>
/// High-arc friendly Siege Artillery shell shared by Event 2 Assembly Rig and Deployable Artillery Battery.
/// Spawns a non-destructive shockwave blast on impact.
/// </summary>
public sealed class OutridersArtilleryShellProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";
    private bool Overcharged => Projectile.ai[0] > 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 20;
    }

    public override void AI()
    {
        Projectile.velocity.Y = MathF.Min(17f, Projectile.velocity.Y + 0.24f);
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.9f, 0.55f, 0.16f);
            if (Main.GameUpdateCount % (BattleEffects.Reduced ? 4 : 2) == 0)
                BattleEffects.Sparks(Projectile.Center, DustID.Torch, 1, 1.2f, 0.9f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                Projectile.Center,
                Vector2.Zero,
                ModContent.ProjectileType<OutridersArtilleryBlastProj>(),
                Projectile.damage,
                Projectile.knockBack,
                Projectile.owner,
                ai0: Overcharged ? 1f : 0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        OutridersArt.OutlinedBox(Main.spriteBatch, Main.screenPosition, Projectile.Center, 18f, 10f, Projectile.rotation, OutridersArt.ForgeBrassHi, OutridersArt.Ink);
        OutridersArt.Box(Main.spriteBatch, Main.screenPosition, Projectile.Center + dir * 5f, 6f, 6f, Projectile.rotation, Overcharged ? OutridersArt.ForgeCore : OutridersArt.ForgeHot);
        return false;
    }
}

/// <summary>
/// Single-tick non-destructive explosive shockwave from Siege Artillery shells.
/// </summary>
public sealed class OutridersArtilleryBlastProj : ModProjectile
{
    private const int TotalTicks = 14;
    public override string Texture => "Terraria/Images/MagicPixel";
    private bool Overcharged => Projectile.ai[0] > 0.5f;
    private float Radius => Overcharged ? 138f : 108f;

    public override void SetDefaults()
    {
        Projectile.width = 276;
        Projectile.height = 276;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalTicks;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 24;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft == TotalTicks - 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = Radius;
        return Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= r * r;
    }

    public override void AI()
    {
        if (Projectile.timeLeft == TotalTicks && !Main.dedServ)
        {
            BattleEffects.Play("Overload", Projectile.Center, Overcharged ? 0.72f : 0.55f, -0.22f, 3);
            BattleEffects.Kick(Projectile.Center, Overcharged ? 4.4f : 2.8f, 800f);
            BattleEffects.Burst(Projectile.Center, OutridersArt.ForgeHot, Overcharged ? 14 : 9, 5.8f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire, 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float t = 1f - Projectile.timeLeft / (float)TotalTicks;
        float fade = (1f - t) * BattleEffects.Flash;
        float r = MathHelper.Lerp(18f, Radius, t);
        OutridersArt.Ring(Main.spriteBatch, Main.screenPosition, Projectile.Center, r, OutridersArt.ForgeHot * fade, 6f, 14);
        OutridersArt.Ring(Main.spriteBatch, Main.screenPosition, Projectile.Center, r * 0.65f, OutridersArt.ForgeCore * fade, 4f, 12);
        return false;
    }
}

/// <summary>
/// Tiny brass point-defense servo orbiting the player's deployed Siege Artillery Battery.
/// Zaps close-range enemies attempting to swarm the gun.
/// </summary>
public sealed class OutridersAllyServoProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int Slot => (int)Projectile.ai[1];

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 40;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile parent = FindOwnerBattery();
        if (parent == null)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 30;

        float angle = Main.GameUpdateCount * 0.08f + Slot * MathHelper.Pi;
        Vector2 anchor = parent.Center + new Vector2(MathF.Cos(angle) * 44f, -24f + MathF.Sin(angle) * 14f);
        Projectile.Center = Vector2.Lerp(Projectile.Center, anchor, 0.2f);

        if (Projectile.localAI[1] > 0f) Projectile.localAI[1]--;

        if (Projectile.owner == Main.myPlayer && ++Projectile.localAI[0] >= 36)
        {
            NPC threat = null;
            float best = 240f * 240f;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
                float d = n.DistanceSQ(Projectile.Center);
                if (d < best) { best = d; threat = n; }
            }
            if (threat != null)
            {
                Projectile.localAI[0] = 0;
                Projectile.localAI[1] = 8;
                Vector2 aim = (threat.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    aim * 14f,
                    ModContent.ProjectileType<OutridersRigFlakProj>(),
                    Math.Max(1, Projectile.damage),
                    1.5f,
                    Projectile.owner);
                if (!Main.dedServ) BattleEffects.Play("Servo", Projectile.Center, 0.25f, 0.3f, 2);
            }
        }
    }

    private Projectile FindOwnerBattery()
    {
        int type = ModContent.ProjectileType<OutridersAllyArtilleryProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == Projectile.owner && p.type == type)
                return p;
        }
        return null;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        OutridersArt.OutlinedBox(Main.spriteBatch, Main.screenPosition, Projectile.Center, 12f, 10f, 0f, OutridersArt.ForgeBrassMid, OutridersArt.Ink);
        OutridersArt.Box(Main.spriteBatch, Main.screenPosition, Projectile.Center, 4f, 4f, 0f, (Projectile.localAI[1] > 0f ? OutridersArt.ForgeCore : OutridersArt.ForgeHot) * BattleEffects.Flash);
        return false;
    }
}
