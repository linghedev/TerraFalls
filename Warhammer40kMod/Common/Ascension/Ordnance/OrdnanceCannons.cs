using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// SEALWEAPON85: Predator Twin Lascannon Beam & Converging Focus Controller
// =============================================================================

/// <summary>
/// Instant twin-parallel lascannon beam (ai[1] == 0) or wide overcharged converging ruby lance (ai[1] >= 1).
/// ai[0] = clamped line-of-sight beam length; velocity = unit heading vector.
/// </summary>
public sealed class OrdnanceLascannonProj : ModProjectile
{
    private const int BaseLife = 16;
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    private float BeamLength => Math.Clamp(Projectile.ai[0], 24f, 960f);
    private bool Overcharged => Projectile.ai[1] >= 1f;
    private Vector2 Heading => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 EndPoint => Projectile.Center + Heading * BeamLength;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1050;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = BaseLife;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 38;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft >= BaseLife - 2 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Targeting.Hits(targetHitbox, Projectile.Center, EndPoint, Overcharged ? 30f : 18f);

    public override void AI()
    {
        if (++Projectile.localAI[0] == 1)
        {
            if (Overcharged)
            {
                Projectile.ArmorPenetration = 58;
                Projectile.timeLeft = 20;
            }
            if (!Main.dedServ)
            {
                Vector2 end = EndPoint;
                BattleEffects.Sparks(end, DustID.Torch, Overcharged ? 14 : 7, Overcharged ? 6.5f : 4.2f, 1.3f, -Heading * 2.4f);
                EngineEffects.SpawnScorch(end + Vector2.UnitY * 4f, Overcharged ? 42f : 22f, OrdnanceArt.HotCrimson, 150);
                if (Overcharged)
                {
                    OrdnanceUtil.EmitStaggeredDebris(end, 10, 3.0f, 8.2f, OrdnanceArt.InkCrimson, OrdnanceArt.SolarMid, -4.5f);
                    EngineEffects.SpawnShockwave(end, 10f, 78f, OrdnanceArt.HotCrimson, OrdnanceArt.SolarHot, 14, grounded: false);
                }
            }
        }
        if (!Main.dedServ)
        {
            float fade = Projectile.timeLeft / (float)(Overcharged ? 20 : BaseLife) * BattleEffects.Flash;
            Lighting.AddLight(EndPoint, 1.1f * fade, 0.32f * fade, 0.20f * fade);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, Overcharged ? 300 : 180);
        if (Overcharged) target.AddBuff(BuffID.BrokenArmor, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        int max = Overcharged ? 20 : BaseLife;
        float fade = Math.Clamp(Projectile.timeLeft / (float)max, 0f, 1f);
        if (fade <= 0.03f) return false;

        Vector2 start = Projectile.Center;
        Vector2 end = EndPoint;
        Vector2 perp = new(-Heading.Y, Heading.X);
        float flash = BattleEffects.Flash;

        if (Overcharged)
        {
            float w = MathF.Max(4f, 22f * fade);
            if (!BattleEffects.Reduced)
                ArsenalFx.PixelLine(start, end, new Color(255, 62, 54, 0) * (0.28f * fade * flash), w + 12f);
            ArsenalFx.PixelLine(start, end, OrdnanceArt.InkCrimson * (0.88f * fade), w + 6f);
            ArsenalFx.PixelLine(start, end, OrdnanceArt.HotCrimson * (0.95f * fade), w);
            ArsenalFx.PixelLine(start, end, OrdnanceArt.HazardOrange * (0.95f * fade * flash), MathF.Max(2f, w * 0.62f));
            ArsenalFx.PixelLine(start, end, OrdnanceArt.SolarHot * (fade * flash), MathF.Max(2f, w * 0.30f));

            // Crisp focal choke nodes along overcharged lance
            int nodes = Math.Clamp((int)(BeamLength / 110f), 1, 6);
            for (int i = 1; i <= nodes; i++)
            {
                Vector2 pt = Vector2.Lerp(start, end, i / (float)(nodes + 1));
                ArsenalFx.PixelLine(pt - perp * (w * 0.7f), pt + perp * (w * 0.7f), OrdnanceArt.BrassBright * fade, 2f);
            }
            return false;
        }

        // Twin parallel crimson-gold beams with subtle dark ink silhouette
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 off = perp * (s * 4.5f);
            float w = MathF.Max(2f, 6f * fade);
            ArsenalFx.PixelLine(start + off, end + off, OrdnanceArt.InkCrimson * (0.85f * fade), w + 4f);
            ArsenalFx.PixelLine(start + off, end + off, OrdnanceArt.HotCrimson * (0.92f * fade), w);
            ArsenalFx.PixelLine(start + off, end + off, OrdnanceArt.SolarHot * (fade * flash), 2f);
        }
        return false;
    }
}

/// <summary>
/// SealWeapon85 RMB focus controller: draws converging warning sightlines (18..42 ticks),
/// then fires an overcharged piercing ruby lance + molten slag burst at the endpoint.
/// </summary>
public sealed class OrdnanceLascannonFocusProj : ModProjectile
{
    private const int MinFocusTicks = 18;
    private const int MaxFocusTicks = 42;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = MaxFocusTicks + 12;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem?.ModItem is not SealWeapon85)
        {
            Projectile.Kill();
            return;
        }

        Projectile.ai[0]++;
        int age = (int)Projectile.ai[0];
        float ratio = Math.Clamp(age / (float)MaxFocusTicks, 0f, 1f);

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 dir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.velocity = dir;
            owner.ChangeDir(dir.X >= 0f ? 1 : -1);
            owner.itemRotation = (float)Math.Atan2(dir.Y * owner.direction, dir.X * owner.direction);
            owner.itemTime = 2;
            owner.itemAnimation = 2;
            Projectile.Center = OrdnanceUtil.SafeMuzzle(owner, dir, 40f, -2f);

            var op = owner.GetModPlayer<OrdnancePlayer>();
            op.ActiveChargeKind = 85;
            op.ActiveChargeRatio = ratio;

            if (age == MinFocusTicks)
                BattleEffects.Play("Ready", Projectile.Center, 0.44f, 0.18f, 2);

            bool release = (age >= MinFocusTicks && !Main.mouseRight) || age >= MaxFocusTicks;
            if (release)
            {
                FireOverchargedLance(owner, dir, ratio);
                Projectile.Kill();
                return;
            }
            if (age % 4 == 0) Projectile.netUpdate = true;
        }
        else
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.Center = OrdnanceUtil.SafeMuzzle(owner, dir, 40f, -2f);
        }
    }

    private void FireOverchargedLance(Player owner, Vector2 dir, float ratio)
    {
        var op = owner.GetModPlayer<OrdnancePlayer>();
        op.LascannonFocusCooldown = 100;

        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(owner, dir, 40f, -2f);
        Vector2 end = Targeting.End(muzzle, dir, 880f);
        float len = MathF.Max(24f, muzzle.Distance(end));
        float dmgMult = MathHelper.Lerp(1.65f, 2.35f, ratio);
        int finalDmg = Math.Max(1, (int)(Projectile.damage * dmgMult));

        Projectile.NewProjectile(Projectile.GetSource_FromThis(), muzzle, dir,
            ModContent.ProjectileType<OrdnanceLascannonProj>(), finalDmg, Projectile.knockBack * 1.4f,
            owner.whoAmI, len, 1f);

        // Molten slag burst at impact point
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), end, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(), Math.Max(1, (int)(finalDmg * 0.42f)),
            Projectile.knockBack, owner.whoAmI, (float)OrdnanceBlastKind.Krak, 88f);

        op.RegisterShot(85, muzzle, dir, 1.3f, OrdnanceArt.HotCrimson, OrdnanceArt.SolarHot, 1.45f, 9);
        OrdnanceUtil.ApplyPhysicalRecoil(owner, dir, 3.2f);
        BattleEffects.Play("Las", muzzle, 0.92f, -0.34f, 2);
        BattleEffects.Play("Overload", muzzle, 0.52f, 0.14f, 2);
        BattleEffects.Kick(muzzle, 5.8f, 980f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        float ratio = Math.Clamp(Projectile.ai[0] / MaxFocusTicks, 0f, 1f);
        Vector2 end = Targeting.End(Projectile.Center, dir, 860f);

        // Twin warning laser lines converging into one tight ruby sightline
        float spread = MathHelper.Lerp(18f, 1f, ratio * ratio);
        Color col = Color.Lerp(OrdnanceArt.HazardOrange, OrdnanceArt.SolarHot, ratio) * (0.45f + 0.45f * ratio);
        BattleEffects.Line(Projectile.Center + perp * spread, end, col, 2f);
        BattleEffects.Line(Projectile.Center - perp * spread, end, col, 2f);
        BattleEffects.Ring(end, MathHelper.Lerp(26f, 8f, ratio), col, 2f, 12);
        return false;
    }
}

// =============================================================================
// SHARED HOLD-TO-CHARGE CONTROLLER FOR SEALWEAPON88 (RAIL) & SEALWEAPON90 (PLASMA)
// =============================================================================

public sealed class OrdnanceChargeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private int WeaponKind => (int)Projectile.ai[0]; // 88 or 90

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 110;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        bool validWeapon = (WeaponKind == 88 && owner.HeldItem?.ModItem is SealWeapon88)
                        || (WeaponKind == 90 && owner.HeldItem?.ModItem is SealWeapon90);
        if (!owner.active || owner.dead || owner.CCed || !validWeapon)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        int age = (int)Projectile.localAI[0];
        int maxCharge = WeaponKind == 88 ? 60 : 54;
        float ratio = Math.Clamp(age / (float)maxCharge, 0f, 1f);
        Projectile.ai[1] = ratio;

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 dir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.velocity = dir;
            owner.ChangeDir(dir.X >= 0f ? 1 : -1);
            owner.itemRotation = (float)Math.Atan2(dir.Y * owner.direction, dir.X * owner.direction);
            owner.itemTime = 2;
            owner.itemAnimation = 2;
            Projectile.Center = OrdnanceUtil.SafeMuzzle(owner, dir, 40f, -3f);

            var op = owner.GetModPlayer<OrdnancePlayer>();
            op.ActiveChargeKind = WeaponKind;
            op.ActiveChargeRatio = ratio;
            int stage = ratio >= 0.98f ? 3 : ratio >= 0.58f ? 2 : ratio >= 0.25f ? 1 : 0;
            if (stage > op.ActiveChargeStage)
            {
                BattleEffects.Play("Ready", Projectile.Center, 0.36f + stage * 0.08f, -0.10f + stage * 0.14f, 3);
            }
            op.ActiveChargeStage = stage;

            // Fire on button release (after 6 ticks) or automatically after brief full-charge hold
            bool release = (age >= 6 && !Main.mouseLeft) || age >= maxCharge + 20;
            if (release)
            {
                if (WeaponKind == 88) FireRailSabot(owner, dir, ratio, stage);
                else FirePlasmaSiege(owner, dir, ratio);
                Projectile.Kill();
                return;
            }
            if (age % 4 == 0) Projectile.netUpdate = true;
        }
        else
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.Center = OrdnanceUtil.SafeMuzzle(owner, dir, 40f, -3f);
        }

        if (!Main.dedServ && age % (BattleEffects.Reduced ? 6 : 3) == 0)
        {
            int dust = WeaponKind == 88 ? DustID.Electric : DustID.IceTorch;
            ArsenalFx.DirectionalSparks(Projectile.Center + Projectile.velocity * 6f, -Projectile.velocity, dust, 2, 2.4f, 0.9f, 0.9f);
        }
    }

    private void FireRailSabot(Player owner, Vector2 dir, float ratio, int stage)
    {
        var op = owner.GetModPlayer<OrdnancePlayer>();
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(owner, dir, 40f, -2f);
        float mult = MathHelper.Lerp(0.85f, 2.60f, ratio);
        int dmg = Math.Max(1, (int)(Projectile.damage * mult));
        float speed = MathHelper.Lerp(20f, 28f, ratio);

        Projectile.NewProjectile(Projectile.GetSource_FromThis(), muzzle, dir * speed,
            ModContent.ProjectileType<OrdnanceRailSlugProj>(), dmg, Projectile.knockBack * (1f + ratio * 0.7f),
            owner.whoAmI, stage, ratio);

        op.RegisterShot(88, muzzle, dir, 0.9f + ratio * 0.45f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 1.0f + ratio * 0.6f, 8);
        OrdnanceUtil.ApplyPhysicalRecoil(owner, dir, 2.0f + ratio * 3.8f);
        BattleEffects.Play("Gauss", muzzle, 0.80f + ratio * 0.16f, -0.26f - ratio * 0.12f, 2);
        if (stage >= 2) BattleEffects.Play("Hammer", muzzle, 0.56f, -0.18f, 2);
        BattleEffects.Kick(muzzle, 3.6f + ratio * 4.4f, 1100f);
    }

    private void FirePlasmaSiege(Player owner, Vector2 dir, float ratio)
    {
        var op = owner.GetModPlayer<OrdnancePlayer>();
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(owner, dir, 38f, -4f);
        float mult = MathHelper.Lerp(0.90f, 2.25f, ratio);
        int dmg = Math.Max(1, (int)(Projectile.damage * mult));
        Vector2 lob = dir * MathHelper.Lerp(12.5f, 16.8f, ratio) + new Vector2(0f, -1.6f * owner.gravDir);

        Projectile.NewProjectile(Projectile.GetSource_FromThis(), muzzle, lob,
            ModContent.ProjectileType<OrdnancePlasmaSiegeProj>(), dmg, Projectile.knockBack * (1f + ratio * 0.5f),
            owner.whoAmI, ratio, 0f);

        op.AddSiegeHeat(20f + ratio * 28f);
        op.RegisterShot(90, muzzle, dir, 0.95f + ratio * 0.4f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 1.1f + ratio * 0.5f, 8);
        OrdnanceUtil.ApplyPhysicalRecoil(owner, dir, 2.2f + ratio * 3.2f);
        BattleEffects.Play("Melta", muzzle, 0.84f, -0.22f - ratio * 0.10f, 2);
        BattleEffects.Kick(muzzle, 4.0f + ratio * 3.8f, 1050f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float ratio = Projectile.ai[1];
        float flash = BattleEffects.Flash;

        if (WeaponKind == 88)
        {
            // Crisp cobalt-cyan rail sightline + tightening induction brackets
            Vector2 end = Targeting.End(Projectile.Center, dir, MathHelper.Lerp(320f, 920f, ratio));
            Color col = Color.Lerp(OrdnanceArt.CyanDeep, OrdnanceArt.CyanHot, ratio) * (0.35f + 0.50f * ratio);
            BattleEffects.Line(Projectile.Center, end, col, ratio >= 0.95f ? 3f : 2f);
            float ringR = MathHelper.Lerp(22f, 8f, ratio);
            BattleEffects.Ring(Projectile.Center + dir * 10f, ringR, OrdnanceArt.CyanHot * (0.75f * flash), 2f, 10);
        }
        else
        {
            // Pulsing solar-plasma containment orb building at muzzle
            float sz = MathHelper.Lerp(8f, 22f, ratio);
            Vector2 orb = Projectile.Center + dir * 8f;
            ArsenalFx.PixelRect(orb, sz + 4f, sz + 4f, MathHelper.PiOver4, OrdnanceArt.InkNavy);
            ArsenalFx.PixelRect(orb, sz, sz, MathHelper.PiOver4, OrdnanceArt.CyanMid * (0.85f + 0.15f * flash));
            ArsenalFx.PixelRect(orb, MathF.Max(4f, sz * 0.45f), MathF.Max(4f, sz * 0.45f), 0f, OrdnanceArt.CyanHot * flash);
        }
        return false;
    }
}

// =============================================================================
// SEALWEAPON88: Hypersonic Piercing Rail Sabot
// =============================================================================

public sealed class OrdnanceRailSlugProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";
    private int Stage => (int)Projectile.ai[0];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 14);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 110;
        Projectile.extraUpdates = 3;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 52;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            Projectile.penetrate = Stage >= 3 ? 10 : Stage == 2 ? 7 : Stage == 1 ? 4 : 2;
            Projectile.ArmorPenetration = 42 + Stage * 10;
        }
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ && Stage >= 1 && Projectile.localAI[0] % (BattleEffects.Reduced ? 9 : 6) == 0)
        {
            EngineEffects.SpawnShockwave(Projectile.Center, 4f, 16f + Stage * 5f, OrdnanceArt.CyanMid * 0.78f, OrdnanceArt.CyanHot, 7, grounded: false);
        }
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.35f, 0.82f, 1.15f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 240);
        target.AddBuff(BuffID.BrokenArmor, 180);
        if (!Main.dedServ)
        {
            OrdnanceUtil.EmitStaggeredDebris(target.Center, 5 + Stage * 2, 3.0f, 8.2f, OrdnanceArt.SteelDark, OrdnanceArt.CyanHot, -2.5f);
            EngineEffects.SpawnShockwave(target.Center, 8f, 34f + Stage * 10f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 9, grounded: false);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer && Stage >= 2)
        {
            Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<OrdnanceBlastProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.45f)), Projectile.knockBack * 0.8f,
                Projectile.owner, (float)OrdnanceBlastKind.MagneticVent, 94f);
        }
        else if (!Main.dedServ)
        {
            OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 6, 2.5f, 6.5f, OrdnanceArt.SteelMid, OrdnanceArt.CyanMid, -3.0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float len = 24f + Stage * 10f;
        float w = 6f + Stage * 2f;
        ArsenalFx.PixelLine(Projectile.Center - dir * len, Projectile.Center + dir * 10f, OrdnanceArt.InkNavy, w + 4f);
        ArsenalFx.PixelLine(Projectile.Center - dir * (len - 2f), Projectile.Center + dir * 10f, OrdnanceArt.CyanDeep, w);
        ArsenalFx.PixelLine(Projectile.Center - dir * (len * 0.65f), Projectile.Center + dir * 10f, OrdnanceArt.CyanHot, MathF.Max(2f, w * 0.45f));
        return false;
    }
}

// =============================================================================
// SEALWEAPON89: Singularity Graviton Well
// =============================================================================

public sealed class OrdnanceGravWellProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private bool EarlyCollapsed => Projectile.ai[1] > 0.5f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 450;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 72;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
        Projectile.ArmorPenetration = 42;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        // Anchor gently when contacting terrain instead of vanishing early
        Projectile.velocity *= 0.15f;
        return false;
    }

    public override void AI()
    {
        Projectile.velocity *= 0.945f;
        Projectile.localAI[1]++;

        // Gently pull nearby non-boss hostiles toward the graviton well (strictly skips town NPCs & critters)
        const float pullRadius = 210f;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!OrdnanceUtil.CanAutoTarget(npc))
                continue;
            Vector2 delta = Projectile.Center - npc.Center;
            float distSq = delta.LengthSquared();
            if (distSq > pullRadius * pullRadius || distSq < 16f * 16f)
                continue;
            if (!Collision.CanHitLine(Projectile.Center, 2, 2, npc.position, npc.width, npc.height))
                continue;

            npc.AddBuff(ModContent.BuffType<OrdnanceGravCrushBuff>(), 45);
            if (!npc.boss && npc.knockBackResist > 0f)
            {
                float dist = MathF.Sqrt(distSq);
                float strength = (1f - dist / pullRadius) * 0.65f * npc.knockBackResist;
                Vector2 pull = (delta / dist) * strength;
                npc.velocity = Vector2.Clamp(npc.velocity + pull, new Vector2(-7.5f, -7.5f), new Vector2(7.5f, 7.5f));
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.58f, 0.25f, 0.88f);
            if ((int)Projectile.localAI[1] % (BattleEffects.Reduced ? 8 : 4) == 0)
            {
                Vector2 rim = Projectile.Center + Main.rand.NextVector2CircularEdge(56f, 56f);
                Vector2 inward = (Projectile.Center - rim).SafeNormalize(Vector2.Zero) * 3.8f;
                BattleEffects.Sparks(rim, DustID.PurpleTorch, 1, 0.8f, 1.0f, inward);
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= 0.32f; // Tick damage during pull; main payload is the implosion!

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        float dmgMult = EarlyCollapsed ? 1.38f : 1.15f;
        float radius = EarlyCollapsed ? 168f : 142f;
        Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Math.Max(1, (int)(Projectile.damage * dmgMult)), Projectile.knockBack * 1.4f,
            Projectile.owner, (float)OrdnanceBlastKind.GravImplosion, radius, EarlyCollapsed ? 1f : 0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float prog = 1f - Math.Clamp(Projectile.timeLeft / 72f, 0f, 1f);
        float flash = BattleEffects.Flash;
        Vector2 c = OrdnanceArt.Snap2(Projectile.Center);

        // Contracting warning gravity rings
        float outerR = MathHelper.Lerp(78f, 24f, prog);
        BattleEffects.Ring(c, outerR, OrdnanceArt.VioletMid * (0.55f * flash), 2f, 16, prog * 3.2f);
        BattleEffects.Ring(c, outerR * 0.58f, OrdnanceArt.VioletHot * (0.72f * flash), 2f, 12, -prog * 4.5f);

        // Dark singularity core with crisp amethyst rim
        float sz = 16f + MathF.Sin(Main.GameUpdateCount * 0.35f) * 2f;
        ArsenalFx.PixelRect(c, sz + 6f, sz + 6f, MathHelper.PiOver4, OrdnanceArt.VioletMid * 0.88f);
        ArsenalFx.PixelRect(c, sz, sz, 0f, OrdnanceArt.InkViolet);
        ArsenalFx.PixelRect(c, 4f, 4f, 0f, OrdnanceArt.VioletHot * flash);
        return false;
    }
}

// =============================================================================
// SEALWEAPON90: Sunfury Plasma Siege Mortar, Safe Thermal Pool & Vent Arc
// =============================================================================

public sealed class OrdnancePlasmaSiegeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private float ChargeRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetStaticDefaults() => BattleEffects.History(Type, 10);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 140;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 46;
    }

    public override void AI()
    {
        Projectile.velocity.Y = MathF.Min(15f, Projectile.velocity.Y + 0.24f);
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.35f, 0.88f, 1.15f);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 5 : 2))
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.IceTorch, 1, 2.2f, 0.6f, 1.0f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        var src = Projectile.GetSource_Death();
        float radius = MathHelper.Lerp(118f, 178f, ChargeRatio);

        Projectile.NewProjectile(src, Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner,
            (float)OrdnanceBlastKind.PlasmaSiege, radius);

        // Lingering 2.5s safe plasma ember ground pool (damages hostiles only, never breaks tiles)
        Vector2 pad = OrdnanceUtil.SnapToGround(Projectile.Center, 12, 4);
        Projectile.NewProjectile(src, pad, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceThermalPoolProj>(),
            Math.Max(1, (int)(Projectile.damage * 0.24f)), 1.5f, Projectile.owner, radius * 0.58f, 0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float sz = MathHelper.Lerp(14f, 22f, ChargeRatio);
        Vector2 c = OrdnanceArt.Snap2(Projectile.Center);
        ArsenalFx.PixelRect(c, sz + 6f, sz + 6f, MathHelper.PiOver4, OrdnanceArt.InkNavy);
        ArsenalFx.PixelRect(c, sz, sz, MathHelper.PiOver4, OrdnanceArt.CyanDeep);
        ArsenalFx.PixelRect(c, sz * 0.65f, sz * 0.65f, 0f, OrdnanceArt.CyanMid);
        ArsenalFx.PixelRect(c, MathF.Max(4f, sz * 0.30f), MathF.Max(4f, sz * 0.30f), 0f, OrdnanceArt.CyanHot);
        return false;
    }
}

public sealed class OrdnanceThermalPoolProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private float HalfWidth => Math.Clamp(Projectile.ai[0], 40f, 120f);

    public override void SetDefaults()
    {
        Projectile.width = 160;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 150; // 2.5 seconds
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 22;
        Projectile.ArmorPenetration = 36;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Rectangle zone = new((int)(Projectile.Center.X - HalfWidth), (int)(Projectile.Center.Y - 38f), (int)(HalfWidth * 2f), 46);
        return zone.Intersects(targetHitbox);
    }

    public override void AI()
    {
        if (!Main.dedServ)
        {
            float fade = Math.Clamp(Projectile.timeLeft / 35f, 0f, 1f) * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center - Vector2.UnitY * 8f, 0.25f * fade, 0.72f * fade, 0.95f * fade);
            if (Projectile.timeLeft % (BattleEffects.Reduced ? 9 : 4) == 0)
            {
                Vector2 pt = Projectile.Center + new Vector2(Main.rand.NextFloat(-HalfWidth * 0.85f, HalfWidth * 0.85f), -4f);
                BattleEffects.Sparks(pt, DustID.IceTorch, 1, 1.2f, 0.9f, -Vector2.UnitY * 2.2f);
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        target.AddBuff(BuffID.Electrified, 120);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Math.Clamp(Projectile.timeLeft / 30f, 0f, 1f);
        float w = HalfWidth * 2f * (0.78f + 0.22f * fade);
        OrdnanceArt.RectWorld(Projectile.Center.X, Projectile.Center.Y - 6f, w + 6f, 6f, OrdnanceArt.InkNavy * (0.72f * fade));
        OrdnanceArt.RectWorld(Projectile.Center.X, Projectile.Center.Y - 4f, w, 4f, OrdnanceArt.CyanMid * (0.82f * fade * BattleEffects.Flash));
        OrdnanceArt.RectWorld(Projectile.Center.X, Projectile.Center.Y - 3f, w * 0.55f, 2f, OrdnanceArt.CyanHot * (0.88f * fade));
        return false;
    }
}

public sealed class OrdnanceVentArcProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private float VentRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 30;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 22;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 40;
    }

    public override void AI()
    {
        Projectile.velocity *= 0.93f;
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 180);
        target.AddBuff(BuffID.Electrified, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Projectile.timeLeft / 22f;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        float span = MathHelper.Lerp(16f, 34f, 1f - fade) * (0.85f + 0.35f * VentRatio);
        Vector2 a = Projectile.Center - perp * span;
        Vector2 b = Projectile.Center + perp * span;
        Color outer = Color.Lerp(OrdnanceArt.CyanMid, OrdnanceArt.HazardOrange, VentRatio);
        ArsenalFx.PixelLine(a, b, OrdnanceArt.InkNavy * (0.85f * fade), 10f);
        ArsenalFx.PixelLine(a, b, outer * (0.92f * fade), 6f);
        ArsenalFx.PixelLine(a, b, OrdnanceArt.CyanHot * (fade * BattleEffects.Flash), 2f);
        return false;
    }
}
