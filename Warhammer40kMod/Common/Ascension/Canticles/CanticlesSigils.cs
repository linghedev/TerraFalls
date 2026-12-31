using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// Canticles Lingering Sigils, Anchors, Wards, Pylons, Weft Pins, and Bursts
// =============================================================================

/// <summary>
/// SealWeapon58 lingering sigil — Omen Reticle Mark (sticks to NPC ai[1] if valid, else floats in place).
/// </summary>
public sealed class CanticlesOmenMarkProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 420;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1350f * 1350f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        int npcIdx = (int)Projectile.ai[1];
        if (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active && !Main.npc[npcIdx].friendly)
            Projectile.Center = Main.npc[npcIdx].Center;
        else
            Projectile.ai[1] = -1f;

        Projectile.velocity = Vector2.Zero;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float rot = Projectile.localAI[0] * 0.04f;
        CanticlesArt.DrawPolygonSigil(Projectile.Center, 18f, 4, rot, CanticlesArt.OmenDark, CanticlesArt.OmenMid, 2f, fade);
        CanticlesArt.DrawCardinalBrackets(Projectile.Center, 22f, -rot, CanticlesArt.OmenGold, CanticlesArt.OmenCore, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon59 lingering sigil — Ashen Brazier Hearth that scorches nearby foes until detonated by RMB Backdraft.
/// </summary>
public sealed class CanticlesBrazierProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 480;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 28;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1350f * 1350f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        Projectile.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.72f * f, 0.34f * f, 0.12f * f);
            if (Projectile.localAI[0] % (BattleEffects.Reduced ? 16 : 9) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center, -Vector2.UnitY, DustID.Torch, 1, 2.2f, 0.45f, 0.95f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => target.AddBuff(BuffID.OnFire, 180);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float pulse = MathF.Sin(Projectile.localAI[0] * 0.12f) * 2.5f;
        CanticlesArt.DrawPolygonSigil(Projectile.Center, 28f + pulse, 8, Projectile.localAI[0] * 0.025f,
            CanticlesArt.IgnisDark, CanticlesArt.IgnisMid, 2f, fade);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 10f, CanticlesArt.IgnisMid, CanticlesArt.IgnisCore, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon61 lingering sigil — Hovering Vitality Bio-Font granting CanticlesVitalityBuff to nearby allies.
/// </summary>
public sealed class CanticlesBioFontProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 36;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 720;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1350f * 1350f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        if (Projectile.ai[1] > 0f) Projectile.ai[1] = MathF.Max(0f, Projectile.ai[1] - 1f);
        Projectile.velocity = Vector2.Zero;

        if (!Main.dedServ && Projectile.localAI[0] % 20 == 0)
        {
            Player local = Main.LocalPlayer;
            if (local.active && !local.dead && (!local.hostile || local.team == owner.team)
                && local.DistanceSQ(Projectile.Center) <= 220f * 220f)
                local.AddBuff(ModContent.BuffType<CanticlesVitalityBuff>(), 90);
        }

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.25f * f, 0.65f * f, 0.30f * f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float flare = Math.Clamp(Projectile.ai[1] / 18f, 0f, 1f);
        float age = Projectile.localAI[0];
        Vector2 pos = Projectile.Center + new Vector2(0f, MathF.Sin(age * 0.08f) * 3f);

        CanticlesArt.DrawPolygonSigil(pos, 26f + flare * 8f, 6, age * 0.03f, CanticlesArt.BioDark, CanticlesArt.BioGreen, 2f, fade);
        CanticlesArt.DrawOutlinedDiamond(pos, 10f + flare * 4f, CanticlesArt.BioGreen, CanticlesArt.BioCore, fade);

        // Orbiting Vitality Charge pips visible to owning player
        if (Projectile.owner == Main.myPlayer)
        {
            int charges = Main.player[Projectile.owner].GetModPlayer<CanticlesPlayer>().BioCharges;
            for (int i = 0; i < charges; i++)
            {
                float a = age * 0.05f + i * (MathHelper.TwoPi / Math.Max(1, charges));
                Vector2 pip = pos + a.ToRotationVector2() * 34f;
                CanticlesArt.DrawOutlinedDiamond(pip, 6f, CanticlesArt.BioGreen, CanticlesArt.BioCore, fade);
            }
        }
        return false;
    }
}

/// <summary>
/// SealWeapon62 lingering sigil — Telepathic Toll-Echo Ring waiting for Cathedral Knell resonance.
/// </summary>
public sealed class CanticlesTollEchoProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 450;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1350f * 1350f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        Projectile.velocity = Vector2.Zero;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        bool paean = Projectile.ai[1] > 0.5f;
        float age = Projectile.localAI[0];
        float r = 20f + MathF.Sin(age * 0.12f) * 3f;
        CanticlesArt.DrawPolygonSigil(Projectile.Center, r, 8, age * 0.03f,
            CanticlesArt.BellDark, paean ? CanticlesArt.BellViolet : CanticlesArt.BellBronze, 2f, fade);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 8f, CanticlesArt.BellViolet, CanticlesArt.BellCore, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon63 lingering sigil — Floating Hex Rune-Page (ai[1]: 0=Fang, 1=Chain, 2=Crown; ai[2]: 1=collapsing flight to cursor).
/// </summary>
public sealed class CanticlesHexPageProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/ChaosBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 480;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override bool? CanDamage() => Projectile.ai[2] > 0.5f ? null : false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1350f * 1350f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        if (Projectile.ai[2] <= 0.5f)
            Projectile.velocity = Vector2.Zero;
        else
            Projectile.rotation += 0.30f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        int rune = (int)Projectile.ai[1];
        Color col = CanticlesHexBoltProj.RuneColor(rune);
        float bob = Projectile.ai[2] > 0.5f ? 0f : MathF.Sin(Projectile.localAI[0] * 0.09f) * 3f;
        Vector2 p = Projectile.Center + new Vector2(0f, bob);

        // Stepped parchment page + distinct geometric rune mark (Triangle/Diamond/Cross)
        ArsenalFx.PixelRect(p, 20f, 24f, Projectile.rotation, CanticlesArt.Ink * fade);
        ArsenalFx.PixelRect(p, 16f, 20f, Projectile.rotation, CanticlesArt.HexDark * fade);
        ArsenalFx.PixelRect(p, 12f, 16f, Projectile.rotation, CanticlesArt.NullIvory * (0.90f * fade));
        CanticlesArt.DrawOutlinedDiamond(p, rune == 2 ? 10f : 7f, col, CanticlesArt.HexCore, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon64 lingering anchor — Temporal Hourglass Anchor marking player's rewind point.
/// </summary>
public sealed class CanticlesChronoAnchorProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 30;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 480; // 8 seconds
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1200f * 1200f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        Projectile.velocity = Vector2.Zero;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float ratio = Math.Clamp(Projectile.timeLeft / 480f, 0f, 1f);
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        Vector2 p = Projectile.Center;

        // Crisp 2x2 hourglass outline + ticking sand bar
        ArsenalFx.PixelRect(p - new Vector2(0f, 16f), 22f, 6f, 0f, CanticlesArt.Ink * fade);
        ArsenalFx.PixelRect(p + new Vector2(0f, 16f), 22f, 6f, 0f, CanticlesArt.Ink * fade);
        ArsenalFx.PixelRect(p - new Vector2(0f, 16f), 18f, 2f, 0f, CanticlesArt.ChronoGold * fade);
        ArsenalFx.PixelRect(p + new Vector2(0f, 16f), 18f, 2f, 0f, CanticlesArt.ChronoGold * fade);
        CanticlesArt.DrawPolygonSigil(p, 16f, 4, MathHelper.PiOver4, CanticlesArt.ChronoDark, CanticlesArt.ChronoTeal, 2f, fade);
        ArsenalFx.PixelBar(p - new Vector2(0f, 28f), ratio, CanticlesArt.ChronoTeal, CanticlesArt.ChronoGold, ratio > 0.7f, 14f);
        return false;
    }
}

/// <summary>
/// SealWeapon64 lingering echo — Frozen Second-Echo diamond replayed on RMB.
/// </summary>
public sealed class CanticlesSecondEchoProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 420;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1350f * 1350f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        Projectile.velocity = Vector2.Zero;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 10f, CanticlesArt.ChronoTeal, CanticlesArt.ChronoCore, fade);
        CanticlesArt.DrawCardinalBrackets(Projectile.Center, 12f, Projectile.localAI[0] * 0.04f, CanticlesArt.ChronoGold, CanticlesArt.ChronoCore, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon65 lingering dome — Abjuration Null-Ward (radius 86px). Grants CanticlesAegisBuff inside,
/// gently dampens non-boss hostile projectiles passing through, and upgrades owner's Null-Bolts into Purge Lances!
/// </summary>
public sealed class CanticlesNullWardProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1350f * 1350f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        if (Projectile.ai[1] > 0f) Projectile.ai[1] = MathF.Max(0f, Projectile.ai[1] - 1f);
        Projectile.velocity = Vector2.Zero;

        const float wardRadiusSq = 92f * 92f;
        if (!Main.dedServ && Projectile.localAI[0] % 15 == 0)
        {
            Player local = Main.LocalPlayer;
            if (local.active && !local.dead && (!local.hostile || local.team == owner.team)
                && local.DistanceSQ(Projectile.Center) <= wardRadiusSq)
                local.AddBuff(ModContent.BuffType<CanticlesAegisBuff>(), 60);
        }

        // Smooth air-drag damping on standard moving hostile projectiles inside the Null-Ward (every 3rd tick)
        if (Projectile.localAI[0] % 3 == 0)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (!p.hostile || p.friendly || p.width > 48 || p.height > 48) continue;
                if (p.Center.DistanceSQ(Projectile.Center) > wardRadiusSq) continue;
                if (p.velocity.LengthSquared() > 28f)
                    p.velocity *= 0.90f;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float flare = Math.Clamp(Projectile.ai[1] / 16f, 0f, 1f);
        float rot = Projectile.localAI[0] * 0.015f;

        CanticlesArt.DrawPolygonSigil(Projectile.Center, 86f + flare * 6f, 6, rot,
            CanticlesArt.NullDark, flare > 0.2f ? CanticlesArt.NullCore : CanticlesArt.NullSilver, 2f, fade * 0.92f);
        CanticlesArt.DrawPolygonSigil(Projectile.Center, 22f, 6, -rot * 2f, CanticlesArt.NullDark, CanticlesArt.NullIvory, 2f, fade);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 8f, CanticlesArt.NullIvory, CanticlesArt.NullCore, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon66 lingering spire — Conductive Storm Pylon (max 3). Draws faint voltage preview lines between pylons.
/// </summary>
public sealed class CanticlesStormPylonProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 36;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 720;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1400f * 1400f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        if (Projectile.ai[1] > 0f) Projectile.ai[1] = MathF.Max(0f, Projectile.ai[1] - 1f);
        Projectile.velocity = Vector2.Zero;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float flare = Math.Clamp(Projectile.ai[1] / 16f, 0f, 1f);
        Vector2 p = Projectile.Center + new Vector2(0f, MathF.Sin(Projectile.localAI[0] * 0.09f) * 2.5f);

        // Subtle conductor preview wire to next higher-serial pylon owned by same player
        Projectile next = FindNextPylon();
        if (next != null && p.Distance(next.Center) <= 680f)
            ArsenalFx.PixelLine(p, next.Center, CanticlesArt.StormBlue * (0.28f * fade), 2f);

        // Copper-and-cobalt pylon spire silhouette
        ArsenalFx.PixelLine(p + new Vector2(0f, 14f), p - new Vector2(0f, 14f), CanticlesArt.Ink * fade, 10f);
        ArsenalFx.PixelLine(p + new Vector2(0f, 12f), p - new Vector2(0f, 12f), CanticlesArt.StormCopper * fade, 4f);
        CanticlesArt.DrawOutlinedDiamond(p - new Vector2(0f, 12f), 10f + flare * 4f, CanticlesArt.StormBlue, CanticlesArt.StormCore, fade);
        CanticlesArt.DrawCardinalBrackets(p, 20f + flare * 6f, Projectile.localAI[0] * 0.05f, CanticlesArt.StormBlue, CanticlesArt.StormCore, fade);
        return false;
    }

    private Projectile FindNextPylon()
    {
        Projectile best = null;
        float bestSerial = float.MaxValue;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.type != Type || p.whoAmI == Projectile.whoAmI) continue;
            if (p.ai[0] > Projectile.ai[0] && p.ai[0] < bestSerial)
            {
                bestSerial = p.ai[0];
                best = p;
            }
        }
        return best;
    }
}

/// <summary>
/// SealWeapon67 lingering pin — Astral Weft Pin that automatically weaves a live cutting silk thread
/// to the immediately preceding Pin owned by the same player!
/// </summary>
public sealed class CanticlesAstralPinProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 22;
    }

    private Projectile FindPreviousPin()
    {
        Projectile prev = null;
        float bestSerial = float.MinValue;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.type != Type || p.whoAmI == Projectile.whoAmI) continue;
            if (p.ai[0] < Projectile.ai[0] && p.ai[0] > bestSerial)
            {
                bestSerial = p.ai[0];
                prev = p;
            }
        }
        return prev;
    }

    public override bool? CanDamage()
    {
        Projectile prev = FindPreviousPin();
        return prev != null && prev.Center.DistanceSQ(Projectile.Center) <= 680f * 680f ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Projectile prev = FindPreviousPin();
        if (prev == null || prev.Center.DistanceSQ(Projectile.Center) > 680f * 680f)
            return false;
        return Targeting.Hits(targetHitbox, prev.Center, Projectile.Center, 10f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1400f * 1400f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        Projectile.velocity = Vector2.Zero;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        Projectile prev = FindPreviousPin();
        if (prev != null && prev.Center.Distance(Projectile.Center) <= 680f)
        {
            ArsenalFx.PixelLine(prev.Center, Projectile.Center, CanticlesArt.Ink * (0.75f * fade), 6f);
            ArsenalFx.PixelLine(prev.Center, Projectile.Center, CanticlesArt.LoomRose * (0.85f * fade), 4f);
            ArsenalFx.PixelLine(prev.Center, Projectile.Center, CanticlesArt.LoomCyan * (fade * BattleEffects.Flash), 2f);
        }

        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 12f, CanticlesArt.LoomCyan, CanticlesArt.LoomCore, fade);
        CanticlesArt.DrawCardinalBrackets(Projectile.Center, 14f, Projectile.localAI[0] * 0.04f, CanticlesArt.LoomRose, CanticlesArt.LoomCore, fade);
        return false;
    }
}

/// <summary>
/// SealWeapon69 lingering monument — Empyrean Choir-Halo (ai[1]: Movement 0/1/2; ai[2]: resonance flare timer).
/// Amplifies & transforms primary Empyrean spells passing through it!
/// </summary>
public sealed class CanticlesChoirHaloProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 54;
        Projectile.height = 54;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 720;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1400f * 1400f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        if (Projectile.ai[2] > 0f) Projectile.ai[2] = MathF.Max(0f, Projectile.ai[2] - 1f);
        Projectile.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.68f * f, 0.56f * f, 0.36f * f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float flare = Math.Clamp(Projectile.ai[2] / 18f, 0f, 1f);
        float age = Projectile.localAI[0];
        int move = (int)Projectile.ai[1];
        Color accent = move == 1 ? CanticlesArt.EmpCyan : (move == 2 ? CanticlesArt.EmpCrimson : CanticlesArt.EmpGold);

        CanticlesArt.DrawPolygonSigil(Projectile.Center, 44f + flare * 8f, 8, age * 0.025f,
            CanticlesArt.EmpViolet, CanticlesArt.EmpGold, 2f, fade);
        CanticlesArt.DrawPolygonSigil(Projectile.Center, 28f + flare * 4f, 4, -age * 0.045f,
            CanticlesArt.EmpViolet, accent, 2f, fade);
        CanticlesArt.DrawCardinalBrackets(Projectile.Center, 52f + flare * 10f, age * 0.02f, accent, CanticlesArt.EmpCore, fade);
        CanticlesArt.DrawOutlinedDiamond(Projectile.Center, 12f + flare * 4f, accent, CanticlesArt.EmpCore, fade);
        return false;
    }
}

/// <summary>
/// Shared MP-safe single-hit high-impact pixel-sigil detonation burst for all 12 Canticles weapons.
/// ai[0]: visual style (0..11 matching SealWeapon58..69)
/// ai[1]: blast radius in world pixels
/// ai[2]: ignition delay ticks (0..16)
/// </summary>
public sealed class CanticlesSigilBurstProj : ModProjectile
{
    private const int VisualLife = 15;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private int Style => Math.Clamp((int)Projectile.ai[0], 0, 11);
    private float Radius => Math.Clamp(Projectile.ai[1], 36f, 150f);
    private int DelayTicks => Math.Clamp((int)Projectile.ai[2], 0, 20);
    private int Age => (int)Projectile.localAI[0];

    // Owner-local anti-stacking budget metadata
    internal int ShotId;
    internal float HitMult = 1f;
    internal float ShotCap = 2.0f;
    private float _pendingAppliedMult;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 40;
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

        if (Style == 1) target.AddBuff(BuffID.OnFire, 240);
        else if (Style == 5) target.AddBuff(BuffID.ShadowFlame, 240);
        else if (Style == 10) target.AddBuff(BuffID.Ichor, 180);
        else if (Style == 11) target.AddBuff(BuffID.Daybreak, 180);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age != DelayTicks + 1) return false;
        Vector2 closest = new(
            Math.Clamp(Projectile.Center.X, targetHitbox.Left, targetHitbox.Right),
            Math.Clamp(Projectile.Center.Y, targetHitbox.Top, targetHitbox.Bottom)
        );
        return closest.DistanceSQ(Projectile.Center) <= Radius * Radius;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int fireTick = DelayTicks + 1;

        if (Age == fireTick)
        {
            Projectile.timeLeft = VisualLife;
            if (!Main.dedServ)
            {
                Color tint = Style switch
                {
                    0 => CanticlesArt.OmenMid,
                    1 => CanticlesArt.IgnisMid,
                    2 => CanticlesArt.GravCyan,
                    3 => CanticlesArt.BioGreen,
                    4 => CanticlesArt.BellViolet,
                    5 => CanticlesArt.HexMagenta,
                    6 => CanticlesArt.ChronoTeal,
                    7 => CanticlesArt.NullIvory,
                    8 => CanticlesArt.StormBlue,
                    9 => CanticlesArt.LoomRose,
                    10 => CanticlesArt.SangRed,
                    _ => CanticlesArt.EmpGold
                };
                BattleEffects.Burst(Projectile.Center, tint, 8, 4.4f);
            }
        }

        if (!Main.dedServ && Age >= fireTick && Age <= fireTick + 4)
        {
            float f = BattleEffects.Flash * 0.65f;
            Lighting.AddLight(Projectile.Center, f, f, f);
        }

        if (Age > DelayTicks + VisualLife)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Age <= DelayTicks) return false;
        int activeAge = Age - DelayTicks;
        float prog = Math.Clamp(activeAge / (float)VisualLife, 0f, 1f);
        float fade = Math.Clamp(Projectile.timeLeft / (float)VisualLife, 0f, 1f);
        CanticlesArt.DrawSigilBurst(Projectile.Center, Radius, Style, prog, fade, Projectile.whoAmI * 37);
        return false;
    }
}
