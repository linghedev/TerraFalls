using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

internal enum OrdnanceBlastKind
{
    Krak = 0,
    Frag = 1,
    Flak = 2,
    Tremor = 3,
    Cluster = 4,
    MagneticVent = 5,
    GravImplosion = 6,
    PlasmaSiege = 7,
    OrbitalMacro = 8,
    CyclonicPillar = 9
}

/// <summary>
/// Shared authoritative safe ordnance explosion pulse (zero tile edits, zero town NPC damage).
/// Emits staggered debris, layered smoke, ground scorch scars, and crisp shock rings under ReduceFlashes caps.
/// ai[0] = (int)OrdnanceBlastKind, ai[1] = radius px, ai[2] = extra (e.g. tremor aftershocks or grav crush flag)
/// </summary>
public sealed class OrdnanceBlastProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    private OrdnanceBlastKind Kind => (OrdnanceBlastKind)(int)Projectile.ai[0];
    private float Radius => Math.Clamp(Projectile.ai[1] > 10f ? Projectile.ai[1] : 96f, 44f, 240f);
    private int TotalLife => Kind switch
    {
        OrdnanceBlastKind.Tremor => 32,
        OrdnanceBlastKind.OrbitalMacro => 20,
        OrdnanceBlastKind.CyclonicPillar => 22,
        OrdnanceBlastKind.GravImplosion => 18,
        OrdnanceBlastKind.PlasmaSiege => 18,
        _ => 14
    };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 500;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 240;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 32;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int age = (int)++Projectile.localAI[0];
        if (age == 1)
        {
            Projectile.timeLeft = TotalLife;
            if (Kind is OrdnanceBlastKind.GravImplosion or OrdnanceBlastKind.PlasmaSiege or OrdnanceBlastKind.CyclonicPillar)
                Projectile.DamageType = DamageClass.Magic;

            Projectile.ArmorPenetration = Kind switch
            {
                OrdnanceBlastKind.Krak => 34,
                OrdnanceBlastKind.GravImplosion => 55,
                OrdnanceBlastKind.PlasmaSiege => 46,
                OrdnanceBlastKind.OrbitalMacro => 54,
                OrdnanceBlastKind.CyclonicPillar => 75,
                _ => 22
            };

            if (Kind == OrdnanceBlastKind.Tremor)
                Projectile.localNPCHitCooldown = 10;

            if (!Main.dedServ)
                EmitInitialFx();
        }
        else if (age == 5 && !Main.dedServ)
        {
            // Staggered secondary debris kick so shrapnel settles across frames rather than one flat pop
            GetPalette(out _, out Color mid, out _);
            int secCount = Kind is OrdnanceBlastKind.OrbitalMacro or OrdnanceBlastKind.CyclonicPillar ? 9 : 5;
            OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, secCount, 2.2f, 6.8f, OrdnanceArt.SteelDark, mid, -3.6f);
        }
        else if (Kind == OrdnanceBlastKind.Tremor && (age == 12 || age == 23))
        {
            // Two staggered ground aftershock pulses for SealWeapon84 Siege Mortar
            if (!Main.dedServ)
            {
                float scale = age == 12 ? 0.92f : 0.78f;
                BattleEffects.Play("Burst", Projectile.Center, 0.50f * scale, -0.24f, 3);
                BattleEffects.Kick(Projectile.Center, 3.2f * scale, 760f);
                EngineEffects.SpawnShockwave(Projectile.Center, 14f, Radius * scale, OrdnanceArt.HazardOrange, OrdnanceArt.SolarHot, 12, grounded: true);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 6, 2.2f, 6.4f, OrdnanceArt.SteelDark, OrdnanceArt.HazardYellow, -4.0f);
            }
        }
    }

    private void EmitInitialFx()
    {
        GetPalette(out Color outer, out Color mid, out Color core);
        float r = Radius;

        switch (Kind)
        {
            case OrdnanceBlastKind.Krak:
                BattleEffects.Play("Burst", Projectile.Center, 0.72f, -0.14f, 3);
                BattleEffects.Kick(Projectile.Center, 4.0f, 820f);
                EngineEffects.SpawnShockwave(Projectile.Center, 10f, r, outer, core, 13, grounded: false);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 10, 3.0f, 8.2f, OrdnanceArt.SteelDark, mid, -4.4f);
                EngineEffects.SpawnSmoke(Projectile.Center, 5, r * 0.28f, 1.5f, new Color(36, 38, 44), mid, 9f, 32);
                EngineEffects.SpawnScorch(Projectile.Center + Vector2.UnitY * 8f, r * 0.42f, mid, 160);
                break;

            case OrdnanceBlastKind.Frag:
            case OrdnanceBlastKind.Flak:
                BattleEffects.Play("Burst", Projectile.Center, 0.62f, 0.14f, 4);
                BattleEffects.Kick(Projectile.Center, 2.8f, 700f);
                EngineEffects.SpawnShockwave(Projectile.Center, 10f, r, outer, core, 11, grounded: false);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 8, 3.4f, 8.8f, OrdnanceArt.SteelMid, mid, -2.2f);
                EngineEffects.SpawnSmoke(Projectile.Center, 6, r * 0.36f, 1.0f, new Color(46, 48, 54), OrdnanceArt.HazardYellow, 10f, 34);
                break;

            case OrdnanceBlastKind.Tremor:
                BattleEffects.Play("Hammer", Projectile.Center, 0.84f, -0.26f, 3);
                BattleEffects.Kick(Projectile.Center, 6.2f, 1020f);
                EngineEffects.SpawnShockwave(Projectile.Center, 16f, r, outer, core, 16, grounded: true);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 14, 3.5f, 9.2f, OrdnanceArt.SteelDark, mid, -5.4f);
                EngineEffects.SpawnSmoke(Projectile.Center, 8, r * 0.35f, 1.8f, new Color(38, 38, 44), mid, 11f, 40);
                EngineEffects.SpawnScorch(Projectile.Center + Vector2.UnitY * 10f, r * 0.55f, mid, 210);
                break;

            case OrdnanceBlastKind.Cluster:
                BattleEffects.Play("Burst", Projectile.Center, 0.52f, 0.08f, 4);
                BattleEffects.Kick(Projectile.Center, 2.4f, 680f);
                EngineEffects.SpawnShockwave(Projectile.Center, 8f, r, outer, core, 10, grounded: false);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 6, 2.6f, 6.8f, OrdnanceArt.SteelDark, mid, -3.8f);
                EngineEffects.SpawnSmoke(Projectile.Center, 3, r * 0.24f, 1.3f, new Color(38, 40, 46), mid, 8f, 26);
                break;

            case OrdnanceBlastKind.MagneticVent:
                BattleEffects.Kick(Projectile.Center, 3.2f, 700f);
                EngineEffects.SpawnShockwave(Projectile.Center, 12f, r, outer, core, 11, grounded: false);
                BattleEffects.Sparks(Projectile.Center, DustID.Electric, 10, 5.5f, 1.2f);
                break;

            case OrdnanceBlastKind.GravImplosion:
                BattleEffects.Play("Rift", Projectile.Center, 0.76f, -0.18f, 3);
                BattleEffects.Kick(Projectile.Center, 5.6f, 980f);
                EngineEffects.SpawnShockwave(Projectile.Center, r * 0.95f, 14f, outer, core, 12, grounded: false);
                EngineEffects.SpawnShockwave(Projectile.Center, 12f, r, mid, core, 16, grounded: false);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 12, 2.5f, 7.8f, OrdnanceArt.InkViolet, mid, -2.0f);
                EngineEffects.PulseAmbient(Projectile.Center, new Color(116, 62, 198), 0.10f, 1100f, 3, 0.88f);
                break;

            case OrdnanceBlastKind.PlasmaSiege:
                BattleEffects.Play("Melta", Projectile.Center, 0.82f, -0.16f, 3);
                BattleEffects.Play("Burst", Projectile.Center, 0.68f, -0.22f, 2);
                BattleEffects.Kick(Projectile.Center, 6.4f, 1120f);
                EngineEffects.SpawnShockwave(Projectile.Center, 16f, r, outer, core, 16, grounded: false);
                EngineEffects.SpawnShockwave(Projectile.Center + Vector2.UnitY * 6f, 14f, r * 0.92f, mid, core, 16, grounded: true);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 14, 3.4f, 9.5f, OrdnanceArt.InkNavy, mid, -5.0f);
                EngineEffects.SpawnSmoke(Projectile.Center, 7, r * 0.32f, 1.8f, new Color(26, 36, 54), mid, 11f, 38);
                EngineEffects.SpawnScorch(Projectile.Center + Vector2.UnitY * 8f, r * 0.56f, mid, 220);
                EngineEffects.PulseAmbient(Projectile.Center, new Color(92, 206, 255), 0.14f, 1300f, 4, 0.88f);
                break;

            case OrdnanceBlastKind.OrbitalMacro:
                BattleEffects.Play("Hammer", Projectile.Center, 0.88f, -0.32f, 3);
                BattleEffects.Play("Burst", Projectile.Center, 0.80f, -0.24f, 3);
                BattleEffects.Kick(Projectile.Center, 7.6f, 1420f);
                EngineEffects.SpawnShockwave(Projectile.Center, 18f, r, outer, core, 18, grounded: true);
                EngineEffects.SpawnShockwave(Projectile.Center - Vector2.UnitY * 8f, 14f, r * 0.82f, mid, core, 14, grounded: false);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 18, 4.0f, 11.0f, OrdnanceArt.SteelDark, mid, -5.8f);
                EngineEffects.SpawnSmoke(Projectile.Center - Vector2.UnitY * 6f, 10, r * 0.36f, 2.2f, new Color(30, 32, 40), mid, 12f, 46);
                EngineEffects.SpawnScorch(Projectile.Center + Vector2.UnitY * 8f, r * 0.58f, mid, 240);
                EngineEffects.PulseAmbient(Projectile.Center, new Color(255, 164, 78), 0.14f, 1500f, 4, 0.88f);
                break;

            case OrdnanceBlastKind.CyclonicPillar:
                BattleEffects.Play("Hammer", Projectile.Center, 0.92f, -0.36f, 2);
                BattleEffects.Play("Burst", Projectile.Center, 0.86f, -0.28f, 2);
                BattleEffects.Kick(Projectile.Center, 8.8f, 1600f);
                EngineEffects.SpawnShockwave(Projectile.Center, 22f, r, outer, core, 20, grounded: true);
                EngineEffects.SpawnShockwave(Projectile.Center - Vector2.UnitY * 12f, 16f, r * 0.78f, mid, core, 16, grounded: false);
                OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 20, 4.2f, 11.8f, OrdnanceArt.InkCrimson, mid, -6.2f);
                EngineEffects.SpawnSmoke(Projectile.Center - Vector2.UnitY * 8f, 10, r * 0.40f, 2.4f, new Color(34, 24, 26), mid, 13f, 52);
                EngineEffects.SpawnScorch(Projectile.Center + Vector2.UnitY * 6f, r * 0.62f, mid, 280);
                EngineEffects.PulseAmbient(Projectile.Center, new Color(255, 198, 104), 0.18f, 1750f, 5, 0.89f);
                break;
        }
    }

    private void GetPalette(out Color outer, out Color mid, out Color core)
    {
        switch (Kind)
        {
            case OrdnanceBlastKind.MagneticVent:
            case OrdnanceBlastKind.PlasmaSiege:
                outer = OrdnanceArt.CyanDeep; mid = OrdnanceArt.CyanMid; core = OrdnanceArt.CyanHot;
                break;
            case OrdnanceBlastKind.GravImplosion:
                outer = OrdnanceArt.VioletDeep; mid = OrdnanceArt.VioletMid; core = OrdnanceArt.VioletHot;
                break;
            case OrdnanceBlastKind.CyclonicPillar:
                outer = OrdnanceArt.SolarDeep; mid = OrdnanceArt.SolarMid; core = OrdnanceArt.SolarHot;
                break;
            default:
                outer = OrdnanceArt.HotCrimson; mid = OrdnanceArt.HazardOrange; core = OrdnanceArt.SolarHot;
                break;
        }
    }

    public override bool? CanDamage()
    {
        int age = (int)Projectile.localAI[0];
        if (Kind == OrdnanceBlastKind.Tremor)
            return age is 2 or 12 or 23 ? null : false;
        return age == 2 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = Radius;
        if (Kind == OrdnanceBlastKind.Tremor && Projectile.localAI[0] >= 12)
            r *= Projectile.localAI[0] >= 23 ? 0.80f : 0.92f;
        return Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Kind == OrdnanceBlastKind.Tremor && Projectile.localAI[0] >= 12)
            modifiers.SourceDamage *= Projectile.localAI[0] >= 23 ? 0.42f : 0.56f;
        else if (Kind == OrdnanceBlastKind.GravImplosion && Projectile.ai[2] > 0.5f)
        {
            // Bonus armor-crush damage on RMB Singularity Collapse (capped safely for bosses)
            int bonus = Math.Clamp(target.lifeMax / 45, 0, target.boss ? 260 : 180);
            modifiers.FlatBonusDamage += bonus;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        switch (Kind)
        {
            case OrdnanceBlastKind.Krak:
            case OrdnanceBlastKind.OrbitalMacro:
                target.AddBuff(BuffID.OnFire3, 240);
                target.AddBuff(BuffID.BrokenArmor, 180);
                break;
            case OrdnanceBlastKind.GravImplosion:
                target.AddBuff(ModContent.BuffType<OrdnanceGravCrushBuff>(), 240);
                target.AddBuff(BuffID.Ichor, 180);
                break;
            case OrdnanceBlastKind.PlasmaSiege:
                target.AddBuff(BuffID.Electrified, 240);
                target.AddBuff(BuffID.OnFire3, 240);
                break;
            case OrdnanceBlastKind.CyclonicPillar:
                target.AddBuff(BuffID.OnFire3, 300);
                target.AddBuff(BuffID.Ichor, 240);
                target.AddBuff(BuffID.Electrified, 240);
                break;
            case OrdnanceBlastKind.MagneticVent:
                target.AddBuff(BuffID.Electrified, 150);
                if (!target.boss && target.knockBackResist > 0f)
                {
                    Vector2 away = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                    target.velocity += away * (7.5f * target.knockBackResist);
                }
                break;
            default:
                target.AddBuff(BuffID.OnFire3, 180);
                break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        int age = (int)Projectile.localAI[0];
        if (age < 1 || age > 6) return false;

        GetPalette(out Color outer, out Color mid, out Color core);
        float fade = (1f - (age - 1) / 6f) * BattleEffects.Flash;
        float coreSz = MathF.Min(42f, Radius * 0.34f) * (0.65f + 0.35f * fade);
        ArsenalFx.PixelRect(Projectile.Center, coreSz + 4f, coreSz + 4f, MathHelper.PiOver4, OrdnanceArt.InkDark * fade);
        ArsenalFx.PixelRect(Projectile.Center, coreSz, coreSz, MathHelper.PiOver4, mid * fade);
        ArsenalFx.PixelRect(Projectile.Center, MathF.Max(4f, coreSz * 0.5f), MathF.Max(4f, coreSz * 0.5f), 0f, core * fade);
        return false;
    }
}

// =============================================================================
// SEALWEAPON82: Shoulder Krak/Frag Rocket & Shrapnel
// =============================================================================

public sealed class OrdnanceRocketProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";
    private bool IsFrag => Projectile.ai[0] > 0.5f;
    private float AirburstDist => Projectile.ai[1];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 9);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 140;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 24;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        float speed = Projectile.velocity.Length();
        if (!IsFrag)
        {
            // Krak accelerates hard on a flat anti-armor trajectory
            if (speed < 21f)
                Projectile.velocity *= 1.032f;
        }
        else
        {
            Projectile.localAI[1] += speed;
            // Airburst cleanly near cursor distance
            if (AirburstDist > 40f && Projectile.localAI[1] >= AirburstDist)
            {
                Projectile.Kill();
                return;
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Vector2 tail = Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 10f;
            if (Projectile.localAI[0] % (BattleEffects.Reduced ? 4 : 2) == 0)
            {
                EngineEffects.SpawnSmoke(tail, 1, 2f, 0.5f, new Color(56, 58, 66),
                    IsFrag ? OrdnanceArt.HazardYellow : OrdnanceArt.HazardOrange, 6f, 18);
            }
            Lighting.AddLight(Projectile.Center, 0.85f, 0.45f, 0.16f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        var src = Projectile.GetSource_Death();
        if (!IsFrag)
        {
            Projectile.NewProjectile(src, Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<OrdnanceBlastProj>(),
                (int)(Projectile.damage * 0.92f), Projectile.knockBack, Projectile.owner,
                (float)OrdnanceBlastKind.Krak, 92f);
            return;
        }

        // Frag airburst + 5 staggered cone shrapnel sub-munitions
        Projectile.NewProjectile(src, Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            (int)(Projectile.damage * 0.72f), Projectile.knockBack * 0.8f, Projectile.owner,
            (float)OrdnanceBlastKind.Frag, 108f);

        Vector2 fwd = Projectile.oldVelocity.SafeNormalize(Vector2.UnitX);
        for (int i = -2; i <= 2; i++)
        {
            Vector2 sv = fwd.RotatedBy(i * 0.24f + Main.rand.NextFloat(-0.04f, 0.04f)) * Main.rand.NextFloat(10.5f, 13.8f);
            Projectile.NewProjectile(src, Projectile.Center, sv,
                ModContent.ProjectileType<OrdnanceShrapnelProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.34f)), 3.2f, Projectile.owner, i + 2);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Color accent = IsFrag ? OrdnanceArt.HazardYellow : OrdnanceArt.HotCrimson;
        Vector2 back = Projectile.Center - dir * 12f;
        Vector2 tip = Projectile.Center + dir * 10f;

        ArsenalFx.PixelLine(back, tip, OrdnanceArt.InkDark, 10f);
        ArsenalFx.PixelLine(back, tip, OrdnanceArt.OliveMid, 6f);
        ArsenalFx.PixelLine(Projectile.Center + dir * 2f, tip, accent, 6f);
        ArsenalFx.PixelLine(back - dir * 6f, back, OrdnanceArt.SolarMid, 4f);
        ArsenalFx.PixelRect(back - dir * 2f, 4f, 4f, 0f, OrdnanceArt.SolarHot);
        return false;
    }
}

public sealed class OrdnanceShrapnelProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 28;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 14;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        Projectile.velocity.Y += 0.22f;
        Projectile.velocity.X *= 0.985f;
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        // Ricochet once safely without tile damage
        if (Projectile.localAI[0] < 1f)
        {
            Projectile.localAI[0] = 1f;
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.01f) Projectile.velocity.X = -oldVelocity.X * 0.6f;
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.01f) Projectile.velocity.Y = -oldVelocity.Y * 0.6f;
            return false;
        }
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 8f, Projectile.Center + dir * 4f, OrdnanceArt.InkDark, 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 6f, Projectile.Center + dir * 4f, OrdnanceArt.HazardOrange, 2f);
        ArsenalFx.PixelRect(Projectile.Center + dir * 2f, 2f, 2f, 0f, OrdnanceArt.SolarHot);
        return false;
    }
}

// =============================================================================
// SEALWEAPON83: Heavy Autocannon Shell (0=Standard, 1=HE Tracer, 2=Flak Burst)
// =============================================================================

public sealed class OrdnanceAutocannonProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";
    private int Mode => (int)Projectile.ai[0];
    private float FlakDist => Projectile.ai[1];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 95;
        Projectile.extraUpdates = 1;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 18;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            if (Mode == 1) Projectile.ArmorPenetration = 28;
            else if (Mode == 2) Projectile.penetrate = 1;
        }
        Projectile.localAI[0]++;

        if (Mode == 2 && FlakDist > 40f)
        {
            Projectile.localAI[1] += Projectile.velocity.Length();
            if (Projectile.localAI[1] >= FlakDist)
            {
                Projectile.Kill();
                return;
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ && Mode >= 1)
            Lighting.AddLight(Projectile.Center, 0.85f, 0.42f, 0.14f);
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        if (Mode == 1)
        {
            Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<OrdnanceBlastProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.65f)), 4.5f, Projectile.owner,
                (float)OrdnanceBlastKind.Cluster, 68f);
        }
        else if (Mode == 2)
        {
            Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<OrdnanceBlastProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.90f)), 5.5f, Projectile.owner,
                (float)OrdnanceBlastKind.Flak, 96f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float len = Mode == 1 ? 18f : Mode == 2 ? 14f : 12f;
        Color mid = Mode == 1 ? OrdnanceArt.HotCrimson : Mode == 2 ? OrdnanceArt.HazardYellow : OrdnanceArt.HazardOrange;
        ArsenalFx.PixelLine(Projectile.Center - dir * len, Projectile.Center + dir * 4f, OrdnanceArt.InkDark, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * (len - 2f), Projectile.Center + dir * 4f, mid, 4f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 4f, Projectile.Center + dir * 4f, OrdnanceArt.SolarHot, 2f);
        return false;
    }
}

// =============================================================================
// SEALWEAPON84: Earthshaker Siege Mortar Shell & Rolling Barrage Flare
// =============================================================================

public sealed class OrdnanceMortarProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";
    private bool FromBarrage => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 9);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 26;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.velocity.Y = MathF.Min(18f, Projectile.velocity.Y + (FromBarrage ? 0.34f : 0.30f));
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ && Projectile.localAI[0] % (BattleEffects.Reduced ? 4 : 2) == 0)
        {
            EngineEffects.SpawnSmoke(Projectile.Center - Projectile.velocity * 0.5f, 1, 3f, 0.7f,
                new Color(44, 44, 52), OrdnanceArt.HazardOrange, 7f, 22);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner,
            (float)OrdnanceBlastKind.Tremor, FromBarrage ? 118f : 132f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 back = Projectile.Center - dir * 10f;
        Vector2 front = Projectile.Center + dir * 10f;
        ArsenalFx.PixelLine(back, front, OrdnanceArt.InkDark, 14f);
        ArsenalFx.PixelLine(back, front, OrdnanceArt.SteelDark, 10f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 3f, Projectile.Center + dir * 3f, OrdnanceArt.HazardYellow, 10f);
        ArsenalFx.PixelRect(front, 6f, 6f, 0f, OrdnanceArt.HotCrimson);
        ArsenalFx.PixelRect(front, 2f, 2f, 0f, OrdnanceArt.SolarHot);
        return false;
    }
}

public sealed class OrdnanceMortarFlareProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/DropFlare";
    private float SweepDir => Projectile.ai[0] >= 0f ? 1f : -1f;
    private int Age => (int)Projectile.ai[1];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 700;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 115;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.ai[1]++;
        if (Age == 12 || Age == 28)
            BattleEffects.Play("Alarm", Projectile.Center, 0.45f, Age == 28 ? 0.14f : 0f, 2);

        // Staggered 3-shell rolling mortar bombardment along the marked corridor
        if (Projectile.owner == Main.myPlayer && (Age == 38 || Age == 52 || Age == 66))
        {
            int idx = (Age - 38) / 14; // 0, 1, 2
            Vector2 lane = Projectile.Center + new Vector2(SweepDir * (idx - 1) * 96f, 0f);
            Vector2 skyOrigin = lane + new Vector2(-SweepDir * 110f, -540f);
            Vector2 vel = new(SweepDir * 3.8f, 11.5f);

            Projectile.NewProjectile(Projectile.GetSource_FromThis(), skyOrigin, vel,
                ModContent.ProjectileType<OrdnanceMortarProj>(),
                Projectile.damage, Projectile.knockBack, Projectile.owner, 1f, 0f);
            BattleEffects.Play("Missile", skyOrigin, 0.56f, -0.26f + idx * 0.06f, 3);
        }

        if (!Main.dedServ && Age < 72 && Age % 4 == 0)
        {
            EngineEffects.SpawnSmoke(Projectile.Center - Vector2.UnitY * 6f, 1, 6f, 2.0f,
                new Color(74, 42, 34), OrdnanceArt.HazardOrange, 8f, 30);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Projectile.timeLeft < 24 ? Projectile.timeLeft / 24f : 1f;
        Vector2 pad = Projectile.Center - Vector2.UnitY * 2f;
        EngineEffects.GroundBrackets(pad, 148f, 20f, OrdnanceArt.HazardYellow * (0.85f * fade), 2f);
        BattleEffects.Line(pad - Vector2.UnitX * 140f, pad + Vector2.UnitX * 140f, OrdnanceArt.HazardOrange * (0.72f * fade), 3f);

        for (int i = 0; i < 3; i++)
        {
            Vector2 lp = pad + new Vector2(SweepDir * (i - 1) * 96f, 0f);
            bool active = Age >= 24 + i * 14 && Age < 52 + i * 14;
            Color c = (active ? OrdnanceArt.SolarHot : OrdnanceArt.HazardOrange) * (0.85f * fade);
            BattleEffects.Line(lp - Vector2.UnitY * 14f, lp + Vector2.UnitY * 2f, c, active ? 3f : 2f);
            if (active)
                BattleEffects.Ring(lp - Vector2.UnitY * 4f, 16f, c, 2f, 12);
        }
        return false;
    }
}

// =============================================================================
// SEALWEAPON86: Cluster Carrier, Staggered Bomblets & Guided Micro-Missiles
// =============================================================================

public sealed class OrdnanceClusterCarrierProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";
    private float SplitDist => Projectile.ai[0];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 9);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 120;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 24;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.velocity.Y += 0.14f;
        Projectile.localAI[1] += Projectile.velocity.Length();
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ && Projectile.localAI[0] % (BattleEffects.Reduced ? 4 : 2) == 0)
        {
            EngineEffects.SpawnSmoke(Projectile.Center - Projectile.velocity * 0.6f, 1, 3f, 0.6f,
                new Color(48, 50, 58), OrdnanceArt.HazardYellow, 7f, 20);
        }

        if (SplitDist > 60f && Projectile.localAI[1] >= SplitDist)
            Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Split", Projectile.Center, 0.72f, -0.06f, 3);
            EngineEffects.SpawnShockwave(Projectile.Center, 8f, 44f, OrdnanceArt.HazardYellow, OrdnanceArt.SolarHot, 10, grounded: false);
        }

        if (Projectile.owner != Main.myPlayer) return;
        var src = Projectile.GetSource_Death();
        Vector2 baseVel = Projectile.oldVelocity * 0.42f;
        for (int i = 0; i < 6; i++)
        {
            float spread = (i - 2.5f) * 2.1f;
            Vector2 v = new(baseVel.X + spread, MathF.Min(baseVel.Y - 1.2f, -0.8f) - MathF.Abs(i - 2.5f) * 0.45f);
            Projectile.NewProjectile(src, Projectile.Center, v,
                ModContent.ProjectileType<OrdnanceClusterBombletProj>(),
                Math.Max(1, (int)(Projectile.damage * 0.44f)), Projectile.knockBack * 0.7f,
                Projectile.owner, i * 3f); // Stagger fuse delay per bomblet
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 12f, Projectile.Center + dir * 10f, OrdnanceArt.InkDark, 14f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 10f, Projectile.Center + dir * 8f, OrdnanceArt.SteelMid, 10f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 2f, Projectile.Center + dir * 6f, OrdnanceArt.HazardYellow, 10f);
        ArsenalFx.PixelRect(Projectile.Center + dir * 9f, 4f, 4f, 0f, OrdnanceArt.SolarHot);
        return false;
    }
}

public sealed class OrdnanceClusterBombletProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 65;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 24;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
            Projectile.timeLeft = 46 + (int)Projectile.ai[0];
        Projectile.velocity.Y = MathF.Min(15f, Projectile.velocity.Y + 0.34f);
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner,
            (float)OrdnanceBlastKind.Cluster, 76f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        ArsenalFx.PixelRect(Projectile.Center, 10f, 10f, MathHelper.PiOver4, OrdnanceArt.InkDark);
        ArsenalFx.PixelRect(Projectile.Center, 6f, 6f, MathHelper.PiOver4, OrdnanceArt.HazardOrange);
        ArsenalFx.PixelRect(Projectile.Center, 2f, 2f, 0f, OrdnanceArt.SolarHot);
        return false;
    }
}

public sealed class OrdnanceMicroMissileProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 105;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 24;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        // Gentle homing after brief launch clearance (strictly skips town NPCs & critters)
        if (Projectile.localAI[0] > 8)
        {
            int targetIdx = OrdnanceUtil.FindNearestHostile(Projectile.Center, 420f, requireLineOfSight: true);
            if (targetIdx >= 0)
            {
                Vector2 desired = (Main.npc[targetIdx].Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 16.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.12f);
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner,
            (float)OrdnanceBlastKind.Cluster, 64f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.PixelLine(Projectile.Center - dir * 10f, Projectile.Center + dir * 6f, OrdnanceArt.InkDark, 8f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 8f, Projectile.Center + dir * 6f, OrdnanceArt.HazardYellow, 4f);
        ArsenalFx.PixelRect(Projectile.Center - dir * 8f, 4f, 4f, 0f, OrdnanceArt.HotCrimson);
        return false;
    }
}

// =============================================================================
// SEALWEAPON87: Deployed Tarantula Heavy Gun-Emplacement
// =============================================================================

public sealed class OrdnanceSentryProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/DropFlare";

    // ai[0], ai[1] = RMB focus world position; ai[2] = overdrive salvo countdown ticks
    // localAI[0] = FIFO serial; localAI[1] = fire cadence timer; localAI[2] = current barrel aim angle
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 500;

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 1800; // 30s active deployment
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1950f * 1950f)
        {
            Projectile.Kill();
            return;
        }

        // Handle RMB Fire-Control Overdrive Salvo (3 staggered micro-rockets toward focus point)
        if (Projectile.ai[2] > 0f)
        {
            Projectile.ai[2]--;
            Vector2 focus = new(Projectile.ai[0], Projectile.ai[1]);
            Vector2 toFocus = focus - Projectile.Center;
            if (toFocus.LengthSquared() > 16f)
                Projectile.localAI[2] = toFocus.ToRotation();

            int rem = (int)Projectile.ai[2];
            if (Projectile.owner == Main.myPlayer && (rem == 24 || rem == 14 || rem == 4))
            {
                Vector2 dir = Projectile.localAI[2].ToRotationVector2();
                Vector2 muzzle = Projectile.Center + dir * 20f - Vector2.UnitY * 4f;
                Vector2 v = dir.RotatedBy(Main.rand.NextFloat(-0.07f, 0.07f)) * 16.5f;
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), muzzle, v,
                    ModContent.ProjectileType<OrdnanceMicroMissileProj>(),
                    Math.Max(1, (int)(Projectile.damage * 0.92f)), Projectile.knockBack, Projectile.owner);
                BattleEffects.Play("Missile", muzzle, 0.54f, 0.12f, 4);
                if (!Main.dedServ)
                    EngineEffects.SpawnSmoke(muzzle, 2, 4f, 0.8f, new Color(46, 50, 58), OrdnanceArt.HazardOrange, 6f, 18);
            }
            return;
        }

        // Standard autonomous hostile tracking & twin-autocannon fire
        if (Projectile.localAI[1] > 0f)
            Projectile.localAI[1]--;

        int targetIdx = OrdnanceUtil.FindNearestHostile(Projectile.Center, 580f, requireLineOfSight: true);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 to = target.Center - (Projectile.Center - Vector2.UnitY * 4f);
            float desiredAngle = to.ToRotation();
            Projectile.localAI[2] = Projectile.localAI[2].AngleLerp(desiredAngle, 0.24f);

            if (Projectile.localAI[1] <= 0f)
            {
                Projectile.localAI[1] = 20f;
                if (Projectile.owner == Main.myPlayer)
                {
                    Vector2 dir = Projectile.localAI[2].ToRotationVector2();
                    Vector2 perp = new(-dir.Y, dir.X);
                    Vector2 baseMuzzle = Projectile.Center - Vector2.UnitY * 4f + dir * 20f;
                    for (int b = -1; b <= 1; b += 2)
                    {
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(),
                            baseMuzzle + perp * (b * 3f), dir * 18.5f,
                            ModContent.ProjectileType<OrdnanceAutocannonProj>(),
                            Math.Max(1, (int)(Projectile.damage * 0.52f)), 3.8f, Projectile.owner, 0f, 0f);
                    }
                }
                BattleEffects.Play("Bolt", Projectile.Center, 0.42f, 0.12f, 4);
            }
        }
        else
        {
            // Gentle patrol sweep when idle
            float idleSweep = MathF.Sin(Main.GameUpdateCount * 0.04f + Projectile.whoAmI) * 0.35f;
            Projectile.localAI[2] = Projectile.localAI[2].AngleLerp(idleSweep, 0.06f);
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center - Vector2.UnitY * 6f, 0.24f, 0.62f, 0.78f);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Servo", Projectile.Center, 0.48f, -0.24f, 2);
            OrdnanceUtil.EmitStaggeredDebris(Projectile.Center, 6, 2.0f, 5.2f, OrdnanceArt.SteelMid, OrdnanceArt.CyanMid, -3.0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 c = OrdnanceArt.Snap2(Projectile.Center);
        bool overdrive = Projectile.ai[2] > 0f;

        // Grounded armored tripod legs
        ArsenalFx.PixelLine(c + new Vector2(-16f, 14f), c + new Vector2(0f, 2f), OrdnanceArt.InkDark, 8f);
        ArsenalFx.PixelLine(c + new Vector2(16f, 14f), c + new Vector2(0f, 2f), OrdnanceArt.InkDark, 8f);
        ArsenalFx.PixelLine(c + new Vector2(-14f, 14f), c + new Vector2(0f, 2f), OrdnanceArt.BrassMid, 4f);
        ArsenalFx.PixelLine(c + new Vector2(14f, 14f), c + new Vector2(0f, 2f), OrdnanceArt.BrassMid, 4f);

        // Armored turret pedestal & housing
        ArsenalFx.PixelRect(c - Vector2.UnitY * 2f, 24f, 16f, 0f, OrdnanceArt.InkDark);
        ArsenalFx.PixelRect(c - Vector2.UnitY * 2f, 20f, 12f, 0f, OrdnanceArt.SteelDark);
        ArsenalFx.PixelRect(c - Vector2.UnitY * 5f, 16f, 4f, 0f, OrdnanceArt.SteelMid);
        ArsenalFx.PixelRect(c + new Vector2(0f, 2f), 14f, 4f, 0f, OrdnanceArt.HazardYellow);

        // Swiveling twin barrels
        Vector2 dir = Projectile.localAI[2].ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 pivot = c - Vector2.UnitY * 4f;
        for (int b = -1; b <= 1; b += 2)
        {
            Vector2 p0 = pivot + perp * (b * 3f);
            Vector2 p1 = p0 + dir * 20f;
            ArsenalFx.PixelLine(p0, p1, OrdnanceArt.InkDark, 6f);
            ArsenalFx.PixelLine(p0, p1, OrdnanceArt.SteelBright, 2f);
        }

        // Sensor optic eye + thin laser sightline during overdrive
        Color eye = overdrive ? OrdnanceArt.HazardOrange : OrdnanceArt.CyanMid;
        ArsenalFx.PixelRect(pivot, 8f, 8f, 0f, OrdnanceArt.InkDark);
        ArsenalFx.PixelRect(pivot, 4f, 4f, 0f, eye);
        if (overdrive)
        {
            Vector2 focus = new(Projectile.ai[0], Projectile.ai[1]);
            BattleEffects.Line(pivot + dir * 18f, focus, OrdnanceArt.HazardOrange * (0.45f * BattleEffects.Flash), 2f);
        }

        return false;
    }
}
