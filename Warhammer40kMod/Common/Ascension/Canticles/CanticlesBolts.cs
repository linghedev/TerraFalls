using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// Canticles Active Spell Projectiles (12 Distinct Primary Spells + Hitscan Ray)
// =============================================================================

/// <summary>
/// SealWeapon58 primary — Omen Dart (ai[0]: 0=Narrow piercing, 1=Tri-Arc fan, 2=Prescience flank; ai[1]: 1=can plant Omen Mark).
/// </summary>
public sealed class CanticlesDartProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 64;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        int mode = (int)Projectile.ai[0];
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.penetrate = mode == 0 ? 3 : 1;
            Projectile.extraUpdates = mode == 0 ? 1 : 0;
        }
        Projectile.localAI[0]++;

        // Gentle divination homing (stronger on Prescience flank darts)
        if (Projectile.localAI[0] >= 5f)
        {
            int target = CanticlesHelpers.FindBestEnemy(Projectile.Center, mode == 2 ? 380f : 240f, requireLoS: true);
            if (target >= 0)
            {
                float spd = Projectile.velocity.Length();
                Vector2 desired = (Main.npc[target].Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * spd;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, mode == 2 ? 0.14f : 0.06f);
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.22f * f, 0.50f * f, 0.72f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.myPlayer == Projectile.owner && Projectile.ai[1] > 0.5f && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            PlantOmenMark(target.Center, target.whoAmI);
        }

        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.IceTorch, 4, 3.6f, 0.6f, 0.9f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Main.myPlayer == Projectile.owner && Projectile.ai[1] > 0.5f && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            PlantOmenMark(Projectile.Center, -1);
        }
        return true;
    }

    private void PlantOmenMark(Vector2 pos, int stickNpc)
    {
        Player owner = Main.player[Projectile.owner];
        int markType = ModContent.ProjectileType<CanticlesOmenMarkProj>();
        CanticlesHelpers.EnforceCap(owner, markType, 2);
        var st = owner.GetModPlayer<CanticlesPlayer>();
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), pos, Vector2.Zero, markType,
            0, 0f, Projectile.owner, st.NextSerial(), stickNpc);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Color mid = Projectile.ai[0] == 2f ? CanticlesArt.OmenGold : CanticlesArt.OmenMid;
        Vector2 tail = Projectile.Center - dir * 18f;
        ArsenalFx.PixelLine(tail, Projectile.Center + dir * 6f, CanticlesArt.Ink, 8f);
        ArsenalFx.PixelLine(tail, Projectile.Center + dir * 6f, mid, 4f);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center + dir * 4f, 6f, mid, CanticlesArt.OmenCore);
        return false;
    }
}

/// <summary>
/// SealWeapon59 primary — Lobbed Cinder Glob that ignites a lingering Ashen Brazier sigil on impact.
/// </summary>
public sealed class CanticlesCinderProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 75;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 15;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.velocity.Y = MathF.Min(14f, Projectile.velocity.Y + 0.34f);
        Projectile.rotation += 0.18f * (Projectile.velocity.X >= 0f ? 1f : -1f);

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.78f * f, 0.38f * f, 0.14f * f);
            if (Projectile.localAI[0] % (BattleEffects.Reduced ? 5 : 3) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Torch, 1, 2.2f, 0.5f, 1.0f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => target.AddBuff(BuffID.OnFire, 240);

    public override void OnKill(int timeLeft)
    {
        if (Main.myPlayer == Projectile.owner)
        {
            Player owner = Main.player[Projectile.owner];
            int brazierType = ModContent.ProjectileType<CanticlesBrazierProj>();
            CanticlesHelpers.EnforceCap(owner, brazierType, 2);
            var st = owner.GetModPlayer<CanticlesPlayer>();
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero, brazierType,
                Math.Max(1, (int)(Projectile.damage * 0.38f)), 1.2f, Projectile.owner, st.NextSerial());
        }

        if (!Main.dedServ)
        {
            BattleEffects.Burst(Projectile.Center, CanticlesArt.IgnisMid, 8, 3.6f);
            BattleEffects.Play("Burst", Projectile.Center, 0.42f, 0.10f, 3);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 tail = Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 14f;
        ArsenalFx.PixelLine(tail, Projectile.Center, CanticlesArt.Ink, 10f);
        ArsenalFx.PixelLine(tail, Projectile.Center, CanticlesArt.IgnisDark, 6f);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 12f, CanticlesArt.IgnisMid, CanticlesArt.IgnisCore);
        return false;
    }
}

/// <summary>
/// SealWeapon60 primary — Kinetic Concussion Wave (ai[0]: 0=Repulse wall-shatter wave, 1=Vortex piercing pull-snare).
/// </summary>
public sealed class CanticlesWaveProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 40;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        bool vortex = Projectile.ai[0] > 0.5f;
        if (Projectile.localAI[0] == 0f)
            Projectile.penetrate = vortex ? 5 : 2;
        Projectile.localAI[0]++;

        Projectile.velocity *= vortex ? 0.96f : 0.985f;
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Color c = vortex ? CanticlesArt.GravAmber : CanticlesArt.GravCyan;
            Lighting.AddLight(Projectile.Center, c.R / 420f * f, c.G / 420f * f, c.B / 420f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        bool vortex = Projectile.ai[0] > 0.5f;
        if (!target.boss && target.knockBackResist > 0.05f)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            if (vortex)
            {
                // Pull target inward toward the wave path
                Vector2 pull = (Projectile.Center - target.Center).SafeNormalize(-dir) * 5.2f * target.knockBackResist;
                target.velocity = Vector2.Lerp(target.velocity, pull, 0.65f);
            }
            else if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
            {
                // Repulse: if enemy is backed against a solid wall, trigger a crisp Kinetic Wall-Shatter!
                Vector2 wallProbe = target.Center + dir * (target.width * 0.6f + 22f);
                if (Collision.SolidCollision(wallProbe - new Vector2(8f, 8f), 16, 16))
                {
                    Projectile.localAI[1] = 1f;
                    CanticlesHelpers.SpawnBurst(Projectile.GetSource_FromThis(), Main.player[Projectile.owner],
                        target.Center, (int)(Projectile.damage * 0.85f), 5f, style: 2, radius: 64f);
                }
            }
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Projectile.ai[0] <= 0.5f && Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            CanticlesHelpers.SpawnBurst(Projectile.GetSource_FromThis(), Main.player[Projectile.owner],
                Projectile.Center, (int)(Projectile.damage * 0.72f), 4f, style: 2, radius: 58f);
        }
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        bool vortex = Projectile.ai[0] > 0.5f;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 14f, 0f, 1f);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        Color mid = vortex ? CanticlesArt.GravAmber : CanticlesArt.GravCyan;

        // Twin stepped kinetic chevron: >> for Repulse, << for Vortex
        float sign = vortex ? -1f : 1f;
        Vector2 apex = Projectile.Center + dir * (sign * 10f);
        Vector2 wingA = Projectile.Center - dir * (sign * 8f) + perp * 18f;
        Vector2 wingB = Projectile.Center - dir * (sign * 8f) - perp * 18f;
        ArsenalFx.PixelLine(wingA, apex, CanticlesArt.Ink * fade, 10f);
        ArsenalFx.PixelLine(wingB, apex, CanticlesArt.Ink * fade, 10f);
        ArsenalFx.PixelLine(wingA, apex, mid * fade, 6f);
        ArsenalFx.PixelLine(wingB, apex, mid * fade, 6f);
        ArsenalFx.PixelLine(wingA, apex, CanticlesArt.GravCore * (fade * BattleEffects.Flash), 2f);
        ArsenalFx.PixelLine(wingB, apex, CanticlesArt.GravCore * (fade * BattleEffects.Flash), 2f);
        return false;
    }
}

/// <summary>
/// SealWeapon61 primary — Sanguine Leech-Ribbon that weaves organically and builds Vitality Charges on real hits.
/// </summary>
public sealed class CanticlesLeechProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 9);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 68;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        float wave = MathF.Sin(Projectile.localAI[0] * 0.36f) * 0.45f;
        Projectile.velocity = (dir + perp * wave * 0.14f).SafeNormalize(dir) * Projectile.velocity.Length();
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.25f * f, 0.65f * f, 0.32f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(Main.hardMode ? BuffID.Venom : BuffID.Poisoned, 240);

        if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Player owner = Main.player[Projectile.owner];
            if (CanticlesHelpers.CanGrantResource(target, owner))
            {
                Projectile.localAI[1] = 1f;
                owner.GetModPlayer<CanticlesPlayer>().AddBioCharge(1);
            }
        }

        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, -Projectile.velocity, DustID.GreenFairy, 4, 3.2f, 0.7f, 0.9f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 prev = Projectile.Center;
        for (int i = 0; i < Math.Min(6, Projectile.oldPos.Length); i++)
        {
            if (Projectile.oldPos[i] == Vector2.Zero) break;
            Vector2 p = Projectile.oldPos[i] + Projectile.Size * 0.5f;
            float frac = 1f - i / 6f;
            ArsenalFx.PixelLine(prev, p, CanticlesArt.Ink * frac, 6f * frac + 2f);
            ArsenalFx.PixelLine(prev, p, (i < 2 ? CanticlesArt.BioGreen : CanticlesArt.BioDark) * frac, 4f * frac);
            prev = p;
        }
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 8f, CanticlesArt.BioGreen, CanticlesArt.BioCore);
        return false;
    }
}

/// <summary>
/// SealWeapon62 primary — Wall-passing Psychic Chime Wave (ai[0]: 0=Dirge slow/wide, 1=Paean fast/piercing).
/// Leaves a lingering Toll-Echo Ring when expiring or on first hit!
/// </summary>
public sealed class CanticlesChimeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 36;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 34;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        bool paean = Projectile.ai[0] > 0.5f;
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.penetrate = paean ? 5 : 3;
            Projectile.timeLeft = paean ? 30 : 38;
        }
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity *= 0.975f;

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.50f * f, 0.30f * f, 0.72f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[0] <= 0.5f && !target.boss)
            target.AddBuff(BuffID.Confused, 120);

        if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            SpawnEcho(target.Center);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            SpawnEcho(Projectile.Center);
        }
    }

    private void SpawnEcho(Vector2 pos)
    {
        Player owner = Main.player[Projectile.owner];
        int echoType = ModContent.ProjectileType<CanticlesTollEchoProj>();
        CanticlesHelpers.EnforceCap(owner, echoType, 2);
        var st = owner.GetModPlayer<CanticlesPlayer>();
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), pos, Vector2.Zero, echoType,
            0, 0f, Projectile.owner, st.NextSerial(), Projectile.ai[0]);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        bool paean = Projectile.ai[0] > 0.5f;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        float radius = (paean ? 14f : 20f) + Projectile.localAI[0] * 0.4f;
        Color outer = paean ? CanticlesArt.BellViolet : CanticlesArt.BellBronze;
        ArsenalFx.SlashRibbon(
            Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 10f,
            radius,
            paean ? 6f : 8f,
            Projectile.rotation - 0.85f,
            Projectile.rotation + 0.85f,
            CanticlesArt.Ink,
            outer,
            CanticlesArt.BellCore,
            segments: 7,
            opacity: fade
        );
        return false;
    }
}

/// <summary>
/// SealWeapon63 primary — Hex-Page Bolt carrying Rune Seal (ai[0]: 0=Fang, 1=Chain, 2=Crown).
/// Leaves a hovering Rune-Page sigil on hit or expiry!
/// </summary>
public sealed class CanticlesHexBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/ChaosBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 48;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int rune = (int)Projectile.ai[0];
        if (Projectile.localAI[0] == 1f)
            Projectile.penetrate = rune == 0 ? 3 : 1;

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Color c = RuneColor(rune);
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, c.R / 380f * f, c.G / 380f * f, c.B / 380f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        int rune = (int)Projectile.ai[0];
        if (rune == 1)
            target.AddBuff(BuffID.ShadowFlame, 240);

        if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            SpawnPage(target.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 12f, rune);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            SpawnPage(Projectile.Center, (int)Projectile.ai[0]);
        }
    }

    private void SpawnPage(Vector2 pos, int rune)
    {
        Player owner = Main.player[Projectile.owner];
        int pageType = ModContent.ProjectileType<CanticlesHexPageProj>();
        CanticlesHelpers.EnforceCap(owner, pageType, 2);
        var st = owner.GetModPlayer<CanticlesPlayer>();
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), pos, Vector2.Zero, pageType,
            0, 0f, Projectile.owner, st.NextSerial(), rune, 0f);
    }

    internal static Color RuneColor(int rune) => rune switch
    {
        1 => CanticlesArt.HexIndigo,
        2 => CanticlesArt.OmenGold,
        _ => CanticlesArt.HexMagenta
    };

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Color col = RuneColor((int)Projectile.ai[0]);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 18f, Projectile.Center, CanticlesArt.Ink, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 18f, Projectile.Center, col, 4f);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 10f, col, CanticlesArt.HexCore);
        return false;
    }
}

/// <summary>
/// SealWeapon64 primary — Chrono-Needle (ai[0]: 0=normal, 1=replayed golden echo shard, 2=drops frozen Second-Echo mid-flight).
/// </summary>
public sealed class CanticlesChronoNeedleProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 56;
        Projectile.tileCollide = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();

        // Drop a frozen Second-Echo diamond along the trajectory on tick 14
        if (Main.myPlayer == Projectile.owner && Projectile.ai[0] == 2f && Projectile.localAI[0] == 14f)
        {
            Player owner = Main.player[Projectile.owner];
            int echoType = ModContent.ProjectileType<CanticlesSecondEchoProj>();
            CanticlesHelpers.EnforceCap(owner, echoType, 3);
            var st = owner.GetModPlayer<CanticlesPlayer>();
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero, echoType,
                0, 0f, Projectile.owner, st.NextSerial(), Projectile.rotation);
        }

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.20f * f, 0.68f * f, 0.62f * f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        bool replay = Projectile.ai[0] == 1f;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Color mid = replay ? CanticlesArt.ChronoGold : CanticlesArt.ChronoTeal;
        ArsenalFx.PixelLine(Projectile.Center - dir * 20f, Projectile.Center + dir * 6f, CanticlesArt.Ink, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 20f, Projectile.Center + dir * 6f, mid, 4f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 10f, Projectile.Center + dir * 6f, CanticlesArt.ChronoCore, 2f);
        return false;
    }
}

/// <summary>
/// SealWeapon65 primary — Sanctic Null-Bolt (+25% bonus vs Chaos Daemons/Bosses).
/// Passing through your own Abjuration Ward upgrades ai[0]=1 into a wide Purge Lance!
/// </summary>
public sealed class CanticlesNullBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 60;
        Projectile.tileCollide = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();

        // Check if passing through owner's Abjuration Ward Dome -> upgrade into Purge Lance!
        if (Main.myPlayer == Projectile.owner && Projectile.ai[0] < 0.5f)
        {
            int wardType = ModContent.ProjectileType<CanticlesNullWardProj>();
            Projectile ward = CanticlesHelpers.FindClosestOwned(Main.player[Projectile.owner], wardType, Projectile.Center, 88f);
            if (ward != null)
            {
                Projectile.ai[0] = 1f;
                Projectile.damage = (int)(Projectile.damage * 1.35f);
                Projectile.ArmorPenetration += 12;
                Projectile.penetrate += 2;
                Projectile.velocity *= 1.25f;
                Projectile.netUpdate = true;
                ward.ai[1] = 16f;
                ward.netUpdate = true;
                BattleEffects.Play("Split", Projectile.Center, 0.52f, 0.20f, 3);
            }
        }

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.65f * f, 0.62f * f, 0.55f * f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (DoctrineTargetFilter.IsChaosDaemonOrBoss(target))
            modifiers.SourceDamage *= 1.25f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[0] > 0.5f && Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            CanticlesHelpers.SpawnBurst(Projectile.GetSource_FromThis(), Main.player[Projectile.owner],
                target.Center, (int)(Projectile.damage * 0.65f), 4f, style: 7, radius: 62f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        bool purged = Projectile.ai[0] > 0.5f;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float len = purged ? 28f : 18f;
        float w = purged ? 8f : 4f;
        ArsenalFx.PixelLine(Projectile.Center - dir * len, Projectile.Center + dir * 6f, CanticlesArt.Ink, w + 4f);
        ArsenalFx.PixelLine(Projectile.Center - dir * len, Projectile.Center + dir * 6f,
            purged ? CanticlesArt.NullIvory : CanticlesArt.NullSilver, w);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center + dir * 4f, purged ? 10f : 6f, CanticlesArt.NullIvory, CanticlesArt.NullCore);
        return false;
    }
}

/// <summary>
/// Shared MP-safe single-tick authoritative hitscan/lightning/thread-shear ray projectile.
/// ai[0]: exact ray length (terrain-clipped on owner)
/// ai[1]: visual style (0=Omen, 1=Fulmination Arc, 2=Overcharge Rail, 3=Loom-Shear, 4=Sanguine Ray, 5=Empyrean Lance, 6=Knell Arc)
/// ai[2]: ignition delay ticks (0..10)
/// </summary>
public sealed class CanticlesArcBeamProj : ModProjectile
{
    private const int ActiveVisualTicks = 12;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private float RayLen => MathF.Max(12f, Projectile.ai[0]);
    private int Style => (int)Projectile.ai[1];
    private int DelayTicks => Math.Clamp((int)Projectile.ai[2], 0, 12);
    private int Age => (int)Projectile.localAI[0];
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * RayLen;

    // Owner-local anti-stacking budget metadata
    internal int ShotId;
    internal float HitMult = 1f;
    internal float ShotCap = 2.0f;
    private float _pendingAppliedMult;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 28;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age == DelayTicks + 1 ? null : false;

    public override bool? CanHitNPC(NPC target)
    {
        if (Projectile.owner != Main.myPlayer || ShotId <= 0 || HitMult <= 0f)
            return null;
        float rem = Main.player[Projectile.owner].GetModPlayer<CanticlesPlayer>().GetShotRemaining(ShotId, target.whoAmI, ShotCap);
        return rem >= 0.12f ? null : false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        _pendingAppliedMult = HitMult;
        if (Projectile.owner != Main.myPlayer || ShotId <= 0 || HitMult <= 0f)
            return;

        float rem = Main.player[Projectile.owner].GetModPlayer<CanticlesPlayer>().GetShotRemaining(ShotId, target.whoAmI, ShotCap);
        if (rem < HitMult)
        {
            modifiers.SourceDamage *= Math.Clamp(rem / HitMult, 0.01f, 1f);
            _pendingAppliedMult = rem;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner == Main.myPlayer && ShotId > 0 && _pendingAppliedMult > 0f)
            Main.player[Projectile.owner].GetModPlayer<CanticlesPlayer>().RecordShotUsage(ShotId, target.whoAmI, _pendingAppliedMult);

        if (Style == 4) target.AddBuff(BuffID.Ichor, 120);
        else if (Style == 5) target.AddBuff(BuffID.Daybreak, 120);
        else if (Style is 1 or 2) target.AddBuff(BuffID.Electrified, 120);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age != DelayTicks + 1) return false;
        float width = Style is 2 or 5 ? 18f : 14f;
        return Targeting.Hits(targetHitbox, Projectile.Center, End, width);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int fireTick = DelayTicks + 1;
        if (Age == fireTick)
        {
            Projectile.timeLeft = ActiveVisualTicks;
            if (!Main.dedServ)
            {
                int dust = Style is 1 or 2 ? DustID.Electric : Style == 4 ? DustID.Blood : Style == 5 ? DustID.GoldFlame : DustID.IceTorch;
                ArsenalFx.DirectionalSparks(End, -Aim, dust, 5, 4.2f, 0.8f, 1.0f);
            }
        }

        if (!Main.dedServ && Age >= fireTick && Age <= fireTick + 3)
        {
            float f = BattleEffects.Flash * 0.45f;
            for (float d = 0f; d <= RayLen; d += 96f)
                Lighting.AddLight(Projectile.Center + Aim * d, f, f, f);
        }

        if (Age > DelayTicks + ActiveVisualTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Age <= DelayTicks) return false;
        float fade = Math.Clamp(Projectile.timeLeft / (float)ActiveVisualTicks, 0f, 1f);
        CanticlesArt.DrawPsykerRay(Projectile.Center, End, Style, fade, Projectile.whoAmI * 29 + (Age / 2) * 7);
        return false;
    }
}

/// <summary>
/// SealWeapon67 primary — Aether-Loom Shuttle Needle that embeds an Astral Pin on hit or terrain collision.
/// </summary>
public sealed class CanticlesShuttleProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 44;
        Projectile.tileCollide = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.45f * f, 0.55f * f, 0.85f * f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.myPlayer == Projectile.owner)
        {
            Player owner = Main.player[Projectile.owner];
            int pinType = ModContent.ProjectileType<CanticlesAstralPinProj>();
            CanticlesHelpers.EnforceCap(owner, pinType, 3); // keep up to 4
            var st = owner.GetModPlayer<CanticlesPlayer>();
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero, pinType,
                Math.Max(1, (int)(Projectile.damage * 0.52f)), 1.5f, Projectile.owner, st.NextSerial());
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 20f, Projectile.Center + dir * 6f, CanticlesArt.Ink, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 20f, Projectile.Center + dir * 6f, CanticlesArt.LoomRose, 4f);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 8f, CanticlesArt.LoomCyan, CanticlesArt.LoomCore);
        return false;
    }
}

/// <summary>
/// SealWeapon68 primary — Sanguine Psi-Crescent (ai[0]: 0=Frenzy fast tight, 1=Reaper wide high-pen).
/// Builds orbiting Verse Sigils on real hits!
/// </summary>
public sealed class CanticlesCrescentProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 28;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        bool reaper = Projectile.ai[0] > 0.5f;
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.penetrate = reaper ? 5 : 3;
            Projectile.timeLeft = reaper ? 32 : 24;
            if (reaper) Projectile.ArmorPenetration += 10;
        }
        Projectile.localAI[0]++;
        Projectile.velocity *= 0.96f;
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.78f * f, 0.16f * f, 0.25f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Ichor, 120);

        if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] == 0f)
        {
            Player owner = Main.player[Projectile.owner];
            if (CanticlesHelpers.CanGrantResource(target, owner))
            {
                Projectile.localAI[1] = 1f;
                owner.GetModPlayer<CanticlesPlayer>().AddSanguineVerse();
            }
        }

        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.Blood, 5, 4.4f, 0.65f, 1.1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        bool reaper = Projectile.ai[0] > 0.5f;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        float radius = reaper ? 26f : 18f;
        ArsenalFx.SlashRibbon(
            Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 10f,
            radius,
            reaper ? 10f : 7f,
            Projectile.rotation - 0.95f,
            Projectile.rotation + 0.95f,
            CanticlesArt.Ink,
            reaper ? CanticlesArt.SangGold : CanticlesArt.SangRed,
            CanticlesArt.SangCore,
            segments: 8,
            opacity: fade
        );
        return false;
    }
}

/// <summary>
/// SealWeapon69 primary — Movement II Tempest Spiral Bolt (ai[0]=1) and Movement III Requiem Psalm Orb (ai[0]=2).
/// Passing through an active Choir-Halo amplifies & transforms each spell!
/// </summary>
public sealed class CanticlesEmpyreanShotProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 72;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        bool requiem = Projectile.ai[0] > 1.5f;
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.penetrate = requiem ? 4 : 2;
            Projectile.tileCollide = !requiem;
            Projectile.timeLeft = requiem ? 64 : 58;
        }
        Projectile.localAI[0]++;

        // Tempest spirals smoothly toward enemies; Requiem glides and pulses
        if (!requiem)
        {
            int target = CanticlesHelpers.FindBestEnemy(Projectile.Center, 460f, requireLoS: true);
            if (target >= 0)
            {
                float spd = Projectile.velocity.Length();
                Vector2 desired = (Main.npc[target].Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * spd;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.09f);
            }
        }
        else
        {
            Projectile.velocity *= 0.985f;
            if (Main.myPlayer == Projectile.owner && (Projectile.localAI[0] == 20f || Projectile.localAI[0] == 44f))
            {
                bool boosted = Projectile.localAI[1] > 0.5f;
                CanticlesHelpers.SpawnBurst(Projectile.GetSource_FromThis(), Main.player[Projectile.owner],
                    Projectile.Center, (int)(Projectile.damage * (boosted ? 0.85f : 0.58f)), 3f,
                    style: 11, radius: boosted ? 104f : 72f);
            }
        }

        // Check amplification through owner's Choir-Halo
        if (Main.myPlayer == Projectile.owner && Projectile.localAI[1] < 0.5f)
        {
            int haloType = ModContent.ProjectileType<CanticlesChoirHaloProj>();
            Projectile halo = CanticlesHelpers.FindClosestOwned(Main.player[Projectile.owner], haloType, Projectile.Center, 68f);
            if (halo != null)
            {
                Projectile.localAI[1] = 1f;
                Projectile.damage = (int)(Projectile.damage * 1.32f);
                Projectile.netUpdate = true;
                halo.ai[2] = 18f;
                halo.netUpdate = true;
                BattleEffects.Play("Ready", Projectile.Center, 0.52f, 0.18f, 3);
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Color c = requiem ? CanticlesArt.EmpCrimson : CanticlesArt.EmpCyan;
            Lighting.AddLight(Projectile.Center, c.R / 340f * f, c.G / 340f * f, c.B / 340f * f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[0] <= 1.5f && Projectile.localAI[1] > 0.5f && Main.myPlayer == Projectile.owner)
        {
            CanticlesHelpers.SpawnBurst(Projectile.GetSource_FromThis(), Main.player[Projectile.owner],
                target.Center, (int)(Projectile.damage * 0.72f), 3.5f, style: 11, radius: 70f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        bool requiem = Projectile.ai[0] > 1.5f;
        bool boosted = Projectile.localAI[1] > 0.5f;
        Color body = requiem ? CanticlesArt.EmpCrimson : CanticlesArt.EmpCyan;

        if (requiem)
        {
            float r = boosted ? 22f : 16f;
            CanticlesArt.DrawPolygonSigil(Projectile.Center, r, 6, Projectile.localAI[0] * 0.08f, CanticlesArt.EmpViolet, body, 2f);
            CanticlesArt.DrawOutlinedDiamond(Projectile.Center, boosted ? 12f : 8f, CanticlesArt.EmpGold, CanticlesArt.EmpCore);
        }
        else
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            ArsenalFx.PixelLine(Projectile.Center - dir * 20f, Projectile.Center, CanticlesArt.Ink, boosted ? 10f : 8f);
            ArsenalFx.PixelLine(Projectile.Center - dir * 20f, Projectile.Center, body, boosted ? 6f : 4f);
            CanticlesArt.DrawOutlinedDiamond(Projectile.Center, boosted ? 10f : 8f, CanticlesArt.EmpViolet, CanticlesArt.EmpCore);
        }
        return false;
    }
}
