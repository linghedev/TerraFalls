using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

internal enum CohortBoltStyle
{
    LasPulse = 0,
    AutocannonSlug = 1,
    PulseCarbine = 2,
    FlameArc = 3,
    ScrapSlug = 4,
    ScrapBomb = 5,
    IonBolt = 6,
    SeekerMissile = 7,
    WarpShard = 8,
    RotaryRound = 9,
    SiegeRocket = 10
}

internal enum CohortBeamStyle
{
    SearchlightPiercer = 0,
    GaussLance = 1,
    ChainLightning = 2,
    WarpPrismBeam = 3,
    SolarLance = 4,
    SiegeOverdriveBeam = 5
}

internal enum CohortBlastStyle
{
    BarrierShockwall = 0,
    SanctumPillar = 1,
    ScrapBombBlast = 2,
    SiegeRocketBlast = 3,
    OrbitalTriangulationStrike = 4
}

/// <summary>
/// Multi-style summon-class bolt/missile/bomb projectile fired by Cohort units.
/// ai[0] = CohortBoltStyle, ai[1] = optional locked target NPC index + 1.
/// </summary>
public sealed class CohortBoltProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private CohortBoltStyle Style => (CohortBoltStyle)(int)Projectile.ai[0];
    private int LockedNpc => (int)Projectile.ai[1] - 1;
    private bool _initialized;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.MinionShot[Type] = true;
        ProjectileID.Sets.TrailCacheLength[Type] = 6;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    private void InitByStyle()
    {
        _initialized = true;
        switch (Style)
        {
            case CohortBoltStyle.LasPulse:
                Projectile.timeLeft = 65;
                Projectile.extraUpdates = 1;
                break;
            case CohortBoltStyle.AutocannonSlug:
                Projectile.timeLeft = 75;
                Projectile.extraUpdates = 1;
                Projectile.ArmorPenetration = 4;
                break;
            case CohortBoltStyle.PulseCarbine:
                Projectile.timeLeft = 70;
                Projectile.extraUpdates = 1;
                Projectile.ArmorPenetration = 6;
                break;
            case CohortBoltStyle.FlameArc:
                Projectile.width = 20;
                Projectile.height = 20;
                Projectile.penetrate = 2;
                Projectile.timeLeft = 42;
                Projectile.tileCollide = false;
                Projectile.ArmorPenetration = 8;
                break;
            case CohortBoltStyle.ScrapSlug:
                Projectile.timeLeft = 60;
                Projectile.extraUpdates = 1;
                Projectile.ArmorPenetration = 8;
                break;
            case CohortBoltStyle.ScrapBomb:
                Projectile.width = 16;
                Projectile.height = 16;
                Projectile.timeLeft = 95;
                Projectile.ArmorPenetration = 10;
                break;
            case CohortBoltStyle.IonBolt:
                Projectile.timeLeft = 75;
                Projectile.extraUpdates = 1;
                Projectile.ArmorPenetration = 12;
                break;
            case CohortBoltStyle.SeekerMissile:
                Projectile.width = 14;
                Projectile.height = 14;
                Projectile.timeLeft = 115;
                Projectile.tileCollide = false;
                Projectile.ArmorPenetration = 16;
                break;
            case CohortBoltStyle.WarpShard:
                Projectile.penetrate = 2;
                Projectile.timeLeft = 78;
                Projectile.tileCollide = false;
                Projectile.ArmorPenetration = 14;
                break;
            case CohortBoltStyle.RotaryRound:
                Projectile.timeLeft = 70;
                Projectile.extraUpdates = 1;
                Projectile.ArmorPenetration = 18;
                break;
            case CohortBoltStyle.SiegeRocket:
                Projectile.width = 18;
                Projectile.height = 18;
                Projectile.timeLeft = 110;
                Projectile.tileCollide = false;
                Projectile.ArmorPenetration = 22;
                break;
        }
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (DoctrineTargetFilter.IsProvingGroundNpc(target))
            return false;
        return null;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Style == CohortBoltStyle.ScrapBomb)
        {
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.01f)
                Projectile.velocity.X = -oldVelocity.X * 0.55f;
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.01f)
                Projectile.velocity.Y = -oldVelocity.Y * 0.48f;
            Projectile.localAI[0]++;
            if (Projectile.localAI[0] >= 2)
                return true;
            return false;
        }
        return true;
    }

    public override void AI()
    {
        if (!_initialized)
            InitByStyle();

        switch (Style)
        {
            case CohortBoltStyle.FlameArc:
                Projectile.velocity *= 0.965f;
                if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
                    ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Torch, 1, 1.8f, 0.7f, 1.0f);
                break;

            case CohortBoltStyle.ScrapBomb:
                Projectile.velocity.Y = MathF.Min(13.5f, Projectile.velocity.Y + 0.34f);
                Projectile.rotation += Projectile.velocity.X * 0.08f;
                if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 5 : 3))
                    ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.Smoke, 1, 1.2f, 0.4f, 0.85f);
                return;

            case CohortBoltStyle.SeekerMissile:
            case CohortBoltStyle.SiegeRocket:
                HomeTowardsTarget(Style == CohortBoltStyle.SiegeRocket ? 15.5f : 17.5f, 0.14f);
                if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
                {
                    int dust = Style == CohortBoltStyle.SiegeRocket ? DustID.Torch : DustID.CrimsonTorch;
                    ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, dust, 1, 2.0f, 0.35f, 0.9f);
                }
                break;

            case CohortBoltStyle.WarpShard:
                HomeTowardsTarget(14f, 0.06f);
                break;
        }

        if (Projectile.velocity.LengthSquared() > 0.04f)
            Projectile.rotation = Projectile.velocity.ToRotation();
    }

    private void HomeTowardsTarget(float desiredSpeed, float turnRate)
    {
        NPC target = null;
        int locked = LockedNpc;
        if ((uint)locked < Main.maxNPCs && CohortTargeting.IsValidEnemy(Main.npc[locked], Projectile))
        {
            target = Main.npc[locked];
        }
        else if (Projectile.timeLeft % 6 == 0 || locked < 0)
        {
            Player owner = Main.player[Projectile.owner];
            int found = CohortTargeting.FindTarget(owner, Projectile, 680f, false);
            if (found >= 0)
            {
                Projectile.ai[1] = found + 1;
                target = Main.npc[found];
            }
        }

        if (target != null)
        {
            Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * desiredSpeed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, turnRate);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        switch (Style)
        {
            case CohortBoltStyle.FlameArc:
                target.AddBuff(BuffID.OnFire3, 180);
                break;
            case CohortBoltStyle.WarpShard:
                target.AddBuff(BuffID.ShadowFlame, 180);
                break;
            case CohortBoltStyle.SiegeRocket:
                target.AddBuff(BuffID.OnFire3, 150);
                break;
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer)
        {
            if (Style == CohortBoltStyle.ScrapBomb)
            {
                Projectile.NewProjectile(
                    Projectile.GetSource_Death(),
                    Projectile.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<CohortBlastProj>(),
                    Math.Max(1, (int)(Projectile.damage * 1.15f)),
                    Projectile.knockBack,
                    Projectile.owner,
                    (int)CohortBlastStyle.ScrapBombBlast
                );
            }
            else if (Style == CohortBoltStyle.SiegeRocket)
            {
                Projectile.NewProjectile(
                    Projectile.GetSource_Death(),
                    Projectile.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<CohortBlastProj>(),
                    Math.Max(1, (int)(Projectile.damage * 1.1f)),
                    Projectile.knockBack * 1.2f,
                    Projectile.owner,
                    (int)CohortBlastStyle.SiegeRocketBlast
                );
            }
        }

        if (!Main.dedServ && Style is not (CohortBoltStyle.ScrapBomb or CohortBoltStyle.SiegeRocket))
        {
            (Color _, Color accent, int dustId) = VisualStyle();
            ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, dustId, 3, 3.0f, 0.9f, 0.85f);
            Lighting.AddLight(Projectile.Center, accent.R / 700f, accent.G / 700f, accent.B / 700f);
        }
    }

    private (Color body, Color core, int dustId) VisualStyle() => Style switch
    {
        CohortBoltStyle.LasPulse => (new Color(238, 148, 36), new Color(255, 240, 178), DustID.GoldFlame),
        CohortBoltStyle.AutocannonSlug => (new Color(214, 154, 62), new Color(255, 224, 142), DustID.Torch),
        CohortBoltStyle.PulseCarbine => (new Color(52, 182, 242), new Color(214, 250, 255), DustID.IceTorch),
        CohortBoltStyle.FlameArc => (new Color(238, 92, 34), new Color(255, 232, 134), DustID.Torch),
        CohortBoltStyle.ScrapSlug => (new Color(224, 128, 38), new Color(255, 228, 122), DustID.Torch),
        CohortBoltStyle.ScrapBomb => (new Color(172, 62, 42), new Color(255, 176, 56), DustID.Smoke),
        CohortBoltStyle.IonBolt => (new Color(78, 198, 255), new Color(230, 252, 255), DustID.Electric),
        CohortBoltStyle.SeekerMissile => (new Color(238, 68, 86), new Color(255, 226, 178), DustID.CrimsonTorch),
        CohortBoltStyle.WarpShard => (new Color(142, 74, 228), new Color(138, 248, 255), DustID.Shadowflame),
        CohortBoltStyle.RotaryRound => (new Color(236, 132, 52), new Color(255, 244, 194), DustID.Torch),
        _ => (new Color(238, 88, 52), new Color(255, 234, 168), DustID.Torch),
    };

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        (Color body, Color core, _) = VisualStyle();
        float flash = BattleEffects.Flash;
        Vector2 p = ArsenalFx.Snap2(Projectile.Center);

        if (Style == CohortBoltStyle.ScrapBomb)
        {
            ArsenalFx.PixelRect(p, 14f, 14f, Projectile.rotation, CohortArt.Ink);
            ArsenalFx.PixelRect(p, 10f, 10f, Projectile.rotation, body);
            ArsenalFx.PixelRect(p, 4f, 4f, 0f, core * flash);
            return false;
        }

        if (Style == CohortBoltStyle.FlameArc)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 perp = new(-dir.Y, dir.X);
            ArsenalFx.PixelLine(p - perp * 12f, p + perp * 12f, CohortArt.Ink, 10f);
            ArsenalFx.PixelLine(p - perp * 10f, p + perp * 10f, body, 6f);
            ArsenalFx.PixelLine(p - perp * 6f, p + perp * 6f, core * flash, 2f);
            return false;
        }

        Vector2 vDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float len = Style is CohortBoltStyle.SeekerMissile or CohortBoltStyle.SiegeRocket ? 16f : 12f;
        float thick = Style is CohortBoltStyle.SiegeRocket or CohortBoltStyle.RotaryRound ? 6f : 4f;
        Vector2 tail = p - vDir * len;

        ArsenalFx.PixelLine(tail, p, CohortArt.Ink, thick + 4f);
        ArsenalFx.PixelLine(tail, p, body, thick);
        ArsenalFx.PixelLine(p - vDir * (len * 0.55f), p, core * flash, 2f);
        return false;
    }
}

/// <summary>
/// Crisp multi-tier summon beam projectile (Searchlight, Gauss, Chain Lightning, Warp Prism, Solar Lance, Siege Overdrive).
/// Position = beam start; ai[0] = CohortBeamStyle; ai[1] = endX; ai[2] = endY.
/// </summary>
public sealed class CohortBeamProj : ModProjectile
{
    private const int TotalLife = 12;

    public override string Texture => "Terraria/Images/MagicPixel";

    private CohortBeamStyle Style => (CohortBeamStyle)(int)Projectile.ai[0];
    private Vector2 EndPoint => new(Projectile.ai[1], Projectile.ai[2]);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.MinionShot[Type] = true;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalLife;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.timeLeft == TotalLife - 1 ? null : false;

    public override bool? CanHitNPC(NPC target)
    {
        if (DoctrineTargetFilter.IsProvingGroundNpc(target))
            return false;
        return null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float width = Style switch
        {
            CohortBeamStyle.SolarLance => 22f,
            CohortBeamStyle.GaussLance => 18f,
            CohortBeamStyle.SiegeOverdriveBeam => 18f,
            CohortBeamStyle.WarpPrismBeam => 16f,
            _ => 14f
        };
        return Targeting.Hits(targetHitbox, Projectile.Center, EndPoint, width);
    }

    public override void AI()
    {
        if (Projectile.timeLeft == TotalLife)
        {
            Projectile.ArmorPenetration = Style switch
            {
                CohortBeamStyle.SolarLance => 24,
                CohortBeamStyle.GaussLance => 20,
                CohortBeamStyle.SiegeOverdriveBeam => 20,
                CohortBeamStyle.WarpPrismBeam => 16,
                CohortBeamStyle.ChainLightning => 14,
                _ => 6
            };

            if (!Main.dedServ)
            {
                int dust = Style switch
                {
                    CohortBeamStyle.GaussLance => DustID.GreenTorch,
                    CohortBeamStyle.ChainLightning => DustID.Electric,
                    CohortBeamStyle.WarpPrismBeam => DustID.Shadowflame,
                    CohortBeamStyle.SolarLance => DustID.GoldFlame,
                    CohortBeamStyle.SiegeOverdriveBeam => DustID.Torch,
                    _ => DustID.GoldFlame
                };
                Vector2 dir = (EndPoint - Projectile.Center).SafeNormalize(Vector2.UnitX);
                ArsenalFx.DirectionalSparks(EndPoint, -dir, dust, 5, 3.6f, 0.9f, 0.95f);
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        switch (Style)
        {
            case CohortBeamStyle.GaussLance:
                target.AddBuff(BuffID.Ichor, 180);
                break;
            case CohortBeamStyle.ChainLightning:
                target.AddBuff(BuffID.Electrified, 180);
                break;
            case CohortBeamStyle.WarpPrismBeam:
                target.AddBuff(BuffID.ShadowFlame, 210);
                break;
            case CohortBeamStyle.SolarLance:
                target.AddBuff(BuffID.OnFire3, 210);
                break;
            case CohortBeamStyle.SiegeOverdriveBeam:
                target.AddBuff(BuffID.OnFire3, 180);
                break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Projectile.timeLeft / (float)TotalLife;
        CohortArt.DrawCohortBeam(Projectile.Center, EndPoint, (int)Style, fade, Projectile.whoAmI * 31 + Projectile.timeLeft / 2);
        return false;
    }
}

/// <summary>
/// Authoritative localized summon area-effect projectile (Barrier Shockwall, Sanctum Pillar,
/// Scrap/Siege Rocket Blast, Orbital Triangulation Lance). Zero destructive tile edits.
/// ai[0] = CohortBlastStyle; ai[1] = optional power/relay scale (1..4).
/// </summary>
public sealed class CohortBlastProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private CohortBlastStyle Style => (CohortBlastStyle)(int)Projectile.ai[0];
    private int RelayCount => Math.Clamp((int)Projectile.ai[1], 1, 4);
    private bool _initialized;
    private int _totalLife = 16;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.MinionShot[Type] = true;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 240;
        Projectile.height = 240;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 16;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    private void InitByStyle()
    {
        _initialized = true;
        _totalLife = Style switch
        {
            CohortBlastStyle.OrbitalTriangulationStrike => 36, // 20 ticks telegraph + 16 ticks orbital lance
            CohortBlastStyle.SanctumPillar => 22,
            CohortBlastStyle.BarrierShockwall => 18,
            _ => 16
        };
        Projectile.timeLeft = _totalLife;
        Projectile.ArmorPenetration = Style switch
        {
            CohortBlastStyle.OrbitalTriangulationStrike => 30,
            CohortBlastStyle.SiegeRocketBlast => 22,
            CohortBlastStyle.SanctumPillar => 12,
            _ => 10
        };
    }

    public override bool? CanDamage()
    {
        if (!_initialized) return false;
        if (Style == CohortBlastStyle.OrbitalTriangulationStrike)
            return Projectile.timeLeft == 15 ? null : false;
        return Projectile.timeLeft == _totalLife - 1 ? null : false;
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (DoctrineTargetFilter.IsProvingGroundNpc(target))
            return false;
        return null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Style == CohortBlastStyle.SanctumPillar)
        {
            Rectangle col = new((int)(Projectile.Center.X - 36f), (int)(Projectile.Center.Y - 190f), 72, 230);
            return col.Intersects(targetHitbox);
        }

        if (Style == CohortBlastStyle.OrbitalTriangulationStrike)
        {
            float halfW = 36f + RelayCount * 10f;
            Rectangle col = new((int)(Projectile.Center.X - halfW), (int)(Projectile.Center.Y - 640f), (int)(halfW * 2f), 760);
            return col.Intersects(targetHitbox);
        }

        float r = Style switch
        {
            CohortBlastStyle.BarrierShockwall => 112f,
            CohortBlastStyle.SiegeRocketBlast => 108f,
            _ => 84f
        };
        return Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= r * r;
    }

    public override void AI()
    {
        if (!_initialized)
            InitByStyle();

        if (Style == CohortBlastStyle.OrbitalTriangulationStrike)
        {
            if (Projectile.timeLeft == 16)
            {
                BattleEffects.Play("Strike", Projectile.Center, 0.72f, -0.14f, 3);
                BattleEffects.Play("Overload", Projectile.Center, 0.48f, -0.18f, 2);
                BattleEffects.Kick(Projectile.Center, 4.5f);
                if (!Main.dedServ)
                    BattleEffects.Burst(Projectile.Center, CohortArt.AccentFor(11), 16, 6.2f);
            }
            return;
        }

        if (Projectile.timeLeft == _totalLife)
        {
            switch (Style)
            {
                case CohortBlastStyle.BarrierShockwall:
                    BattleEffects.Play("Shield", Projectile.Center, 0.56f, 0.08f, 3);
                    BattleEffects.Kick(Projectile.Center, 2.0f);
                    break;
                case CohortBlastStyle.SanctumPillar:
                    BattleEffects.Play("Melta", Projectile.Center, 0.54f, 0.04f, 3);
                    BattleEffects.Kick(Projectile.Center, 2.5f);
                    break;
                case CohortBlastStyle.SiegeRocketBlast:
                    BattleEffects.Play("Burst", Projectile.Center, 0.62f, -0.18f, 4);
                    BattleEffects.Kick(Projectile.Center, 3.2f);
                    if (!Main.dedServ)
                        BattleEffects.Burst(Projectile.Center, CohortArt.AccentFor(10), 12, 5.4f);
                    break;
                default:
                    BattleEffects.Play("Burst", Projectile.Center, 0.52f, 0.02f, 4);
                    BattleEffects.Kick(Projectile.Center, 2.4f);
                    if (!Main.dedServ)
                        BattleEffects.Burst(Projectile.Center, CohortArt.AccentFor(6), 10, 4.6f);
                    break;
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        switch (Style)
        {
            case CohortBlastStyle.SanctumPillar:
                target.AddBuff(BuffID.OnFire3, 240);
                break;
            case CohortBlastStyle.OrbitalTriangulationStrike:
                target.AddBuff(BuffID.OnFire3, 240);
                target.AddBuff(BuffID.Ichor, 210);
                break;
            case CohortBlastStyle.SiegeRocketBlast:
                target.AddBuff(BuffID.OnFire3, 180);
                break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_initialized) return false;

        float flash = BattleEffects.Flash;
        bool reduced = BattleEffects.Reduced;
        Vector2 c = ArsenalFx.Snap2(Projectile.Center);

        if (Style == CohortBlastStyle.OrbitalTriangulationStrike)
        {
            float halfW = 36f + RelayCount * 10f;
            if (Projectile.timeLeft > 16)
            {
                // Crisp 20-tick orbital targeting telegraph (readable even at low effects)
                float lockProg = 1f - (Projectile.timeLeft - 16) / 20f;
                float r = MathHelper.Lerp(halfW * 1.35f, halfW * 0.45f, lockProg);
                ArsenalFx.ShockRing(c, r, CohortArt.PrimaryFor(11), CohortArt.AccentFor(11), 2f, reduced ? 12 : 18, 0.85f * flash);
                ArsenalFx.PixelLine(c - Vector2.UnitY * 560f, c + Vector2.UnitY * 24f, CohortArt.PrimaryFor(11) * (0.45f * flash), 4f);
                ArsenalFx.PixelRect(c, 10f, 10f, MathHelper.PiOver4, CohortArt.AccentFor(11) * flash);
            }
            else
            {
                // Towering golden orbital lance strike
                float fade = Projectile.timeLeft / 16f;
                float w = (halfW * 1.4f) * (0.4f + 0.6f * fade);
                Vector2 sky = c - Vector2.UnitY * 620f;
                Vector2 ground = c + Vector2.UnitY * 42f;
                ArsenalFx.PixelLine(sky, ground, CohortArt.Ink * (0.8f * fade), w + 8f);
                ArsenalFx.PixelLine(sky, ground, CohortArt.PrimaryFor(11) * (0.94f * fade), w + 2f);
                ArsenalFx.PixelLine(sky, ground, CohortArt.LightFor(11) * (0.95f * fade * flash), MathF.Max(4f, w * 0.65f));
                ArsenalFx.PixelLine(sky, ground, CohortArt.AccentFor(11) * (fade * flash), MathF.Max(2f, w * 0.28f));
                ArsenalFx.ShockRing(c, halfW * (1.25f - 0.3f * fade), CohortArt.PrimaryFor(11), CohortArt.AccentFor(11), 4f, reduced ? 12 : 20, fade * flash);
            }
            return false;
        }

        float prog = 1f - Projectile.timeLeft / (float)_totalLife;
        float alpha = Projectile.timeLeft >= 5 ? 1f : Projectile.timeLeft / 5f;

        if (Style == CohortBlastStyle.SanctumPillar)
        {
            float w = 44f * (0.45f + 0.55f * (1f - prog * 0.6f));
            Vector2 top = c - Vector2.UnitY * (160f * Math.Clamp(prog * 2.2f, 0.35f, 1f));
            Vector2 bot = c + Vector2.UnitY * 22f;
            ArsenalFx.PixelLine(bot, top, CohortArt.Ink * (0.85f * alpha), w + 6f);
            ArsenalFx.PixelLine(bot, top, new Color(188, 52, 32) * (0.92f * alpha), w);
            ArsenalFx.PixelLine(bot, top, CohortArt.AccentFor(4) * (0.94f * alpha * flash), MathF.Max(4f, w * 0.55f));
            ArsenalFx.PixelLine(bot, top, CohortArt.LightFor(4) * (alpha * flash), MathF.Max(2f, w * 0.22f));
            ArsenalFx.ShockRing(c, 34f + prog * 30f, CohortArt.PrimaryFor(4), CohortArt.AccentFor(4), 2f, reduced ? 10 : 16, alpha * 0.8f);
            return false;
        }

        if (Style == CohortBlastStyle.BarrierShockwall)
        {
            float rad = 28f + prog * 86f;
            ArsenalFx.ShockRing(c, rad, CohortArt.PrimaryFor(3), CohortArt.AccentFor(3), 4f, reduced ? 12 : 20, alpha * 0.9f);
            ArsenalFx.ShockRing(c, rad * 0.65f, CohortArt.DarkFor(3), CohortArt.LightFor(3), 2f, reduced ? 10 : 14, alpha * 0.7f);
            return false;
        }

        // ScrapBombBlast / SiegeRocketBlast
        bool siege = Style == CohortBlastStyle.SiegeRocketBlast;
        float maxR = siege ? 108f : 84f;
        float radius = maxR * (0.35f + 0.65f * prog);
        Color outer = siege ? new Color(152, 42, 30) : CohortArt.DarkFor(6);
        Color mid = siege ? CohortArt.AccentFor(10) : CohortArt.AccentFor(6);
        Color core = siege ? new Color(255, 244, 194) : CohortArt.LightFor(6);

        ArsenalFx.ShockRing(c, radius, outer, mid, siege ? 4f : 2f, reduced ? 10 : 18, alpha * 0.9f);
        if (prog < 0.45f)
        {
            float cSz = (siege ? 28f : 22f) * (1f - prog);
            ArsenalFx.PixelRect(c, cSz + 4f, cSz + 4f, MathHelper.PiOver4, CohortArt.Ink * alpha);
            ArsenalFx.PixelRect(c, cSz, cSz, MathHelper.PiOver4, mid * alpha);
            ArsenalFx.PixelRect(c, MathF.Max(4f, cSz - 8f), MathF.Max(4f, cSz - 8f), 0f, core * (alpha * flash));
        }
        return false;
    }
}
