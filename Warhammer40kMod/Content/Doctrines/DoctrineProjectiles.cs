using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;

namespace Warhammer40kMod.Content.Doctrines;

internal static class DoctrineProjUtil
{
    internal static LegionId GetLegion(Projectile p)
    {
        int raw = (int)MathF.Round(p.ai[0]);
        return (uint)raw < LegionCatalog.Count ? (LegionId)raw : LegionId.Ultramarines;
    }

    internal static int GetRank(Projectile p) => Math.Clamp((int)MathF.Round(p.ai[1]) % 10, 1, LegionCatalog.MaxRank);
    internal static int GetVariant(Projectile p) => Math.Max(0, (int)MathF.Round(p.ai[1]) / 10);

    internal static Player OwnerOrNull(Projectile p)
        => (uint)p.owner < Main.maxPlayers && Main.player[p.owner].active ? Main.player[p.owner] : null;

    internal static void TrackOnServer(Projectile p)
    {
        if (Main.netMode != NetmodeID.Server || p == null) return;
        OwnerOrNull(p)?.GetModPlayer<DoctrinePlayer>().RecordServerProjectile(p);
    }

    internal static void ApplyStandardModifiers(Projectile p, NPC target, ref NPC.HitModifiers modifiers)
    {
        LegionId id = GetLegion(p);
        int rank = GetRank(p);
        LegionProfile profile = LegionCatalog.Get(id);
        modifiers.ArmorPenetration += profile.ArmorPenetration + (rank >= 3 ? 8 : 0);

        switch (id)
        {
            case LegionId.GreyKnights when DoctrineTargetFilter.IsChaosDaemonOrBoss(target):
                modifiers.SourceDamage *= 1.40f;
                break;

            case LegionId.Deathwatch when DoctrineTargetFilter.IsXenosOrBoss(target):
                modifiers.SourceDamage *= 1.30f;
                break;

            case LegionId.SonsOfHorus when target.boss || target.lifeMax >= 500:
                modifiers.SourceDamage *= 1.35f;
                break;

            case LegionId.Carcharodons when target.life <= target.lifeMax * 0.45f:
                modifiers.SourceDamage *= 1.50f;
                modifiers.SetCrit();
                break;

            case LegionId.RavenGuard:
                modifiers.SetCrit();
                break;
        }

        Player owner = OwnerOrNull(p);
        if (owner == null) return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            // Stamp before StrikeNPC so one-shot kills properly award kill mastery,
            // World Eaters blood-frenzy heal, and Word Bearers ritual-circle detonation.
            var tracker = target.GetGlobalNPC<DoctrineCombatNpc>();
            tracker.MarkHitByArt(owner, id);
            if (id == LegionId.WordBearers && p.type == ModContent.ProjectileType<DoctrineZoneProj>())
                tracker.ApplyLitany(270, owner.whoAmI, Math.Max(30, p.damage), rank);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && p.owner == Main.myPlayer)
        {
            // Send lightweight HitReport before vanilla SendStrikeNPC (FIFO TCP) so server
            // validates live projectile/cast, stamps LastArtStampTicks for one-shot kills,
            // and settles mastery, healing, and synced NPC marks authoritatively.
            FieldOrders.SendHitReport(target.whoAmI, p.identity);
        }
    }

    internal static void ApplyStandardOnHit(Projectile p, NPC target, int damageDone)
    {
        LegionId id = GetLegion(p);
        int rank = GetRank(p);
        int variant = GetVariant(p);
        Player owner = OwnerOrNull(p);
        var tracker = target.GetGlobalNPC<DoctrineCombatNpc>();

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            tracker.MarkHitByArt(owner, id);
            if (owner != null && DoctrineTargetFilter.CanGrantMastery(target))
                owner.GetModPlayer<DoctrinePlayer>().AwardMasteryServer(id, target.boss ? 5 : 2);
        }

        switch (id)
        {
            case LegionId.BloodAngels:
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 180);
                if (owner != null && Main.netMode == NetmodeID.SinglePlayer)
                    owner.GetModPlayer<DoctrinePlayer>().HealFromArt(6);
                break;

            case LegionId.RavenGuard:
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 210);
                break;

            case LegionId.WhiteScars:
                target.AddBuff(BuffID.Electrified, 180);
                break;

            case LegionId.SpaceWolves:
                target.AddBuff(BuffID.Frostburn2, 240);
                break;

            case LegionId.Salamanders:
                target.AddBuff(BuffID.OnFire3, 270);
                target.AddBuff(BuffID.Oiled, 210);
                break;

            case LegionId.DeathGuard:
                target.AddBuff(BuffID.Venom, 240);
                break;

            case LegionId.IronWarriors:
                target.AddBuff(BuffID.Ichor, 240);
                break;

            case LegionId.ThousandSons:
                target.AddBuff(BuffID.ShadowFlame, 240);
                break;

            case LegionId.WorldEaters:
            case LegionId.Carcharodons:
                target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 240);
                break;

            case LegionId.NightLords:
                if (!target.boss) target.AddBuff(BuffID.Confused, 120);
                if (Main.netMode == NetmodeID.SinglePlayer)
                    tracker.ApplyTerror(300);
                break;

            case LegionId.EmperorsChildren:
                if (!target.boss) target.AddBuff(BuffID.Confused, 90);
                target.AddBuff(BuffID.Ichor, 150);
                break;

            case LegionId.WordBearers:
                target.AddBuff(BuffID.ShadowFlame, 210);
                target.AddBuff(BuffID.CursedInferno, 210);
                if (owner != null && Main.netMode == NetmodeID.SinglePlayer
                    && p.type == ModContent.ProjectileType<DoctrineZoneProj>())
                    tracker.ApplyLitany(270, owner.whoAmI, Math.Max(30, p.damage), rank);
                break;

            case LegionId.BloodRavens:
                if (Main.netMode == NetmodeID.SinglePlayer)
                    tracker.ApplyPrescience(360);
                break;

            case LegionId.BlackLegion:
                target.AddBuff(BuffID.Ichor, 210);
                target.AddBuff(BuffID.ShadowFlame, 240);
                break;

            case LegionId.GreyKnights:
                target.AddBuff(BuffID.Frostburn2, 210);
                target.AddBuff(BuffID.OnFire3, 210);
                break;

            case LegionId.Deathwatch:
                if (variant == 0) target.AddBuff(BuffID.Venom, 240);
                else if (variant == 1) target.AddBuff(BuffID.Ichor, 240);
                else if (variant == 2) target.AddBuff(BuffID.OnFire3, 240);
                else target.AddBuff(BuffID.Electrified, 210);
                break;
        }

        if (!Main.dedServ)
        {
            var profile = LegionCatalog.Get(id);
            BattleEffects.Burst(target.Center, profile.Accent, 7, 4.2f);
        }
    }
}

/// <summary>
/// Expanding shockwaves, wing slams, serrated void-jaws, purifications, fear shrieks, and broadsword cleaves.
/// </summary>
public sealed class DoctrineShockwaveProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private LegionId Legion => DoctrineProjUtil.GetLegion(Projectile);
    private int Rank => DoctrineProjUtil.GetRank(Projectile);
    private int Variant => DoctrineProjUtil.GetVariant(Projectile);

    private int Duration => Legion switch
    {
        LegionId.BloodAngels => 22,
        LegionId.GreyKnights => 24,
        LegionId.BlackLegion => 22,
        LegionId.Carcharodons => 18,
        LegionId.BlackTemplars => 18,
        LegionId.WorldEaters => 16,
        _ => 18
    };

    private float MaxRadius => (Legion switch
    {
        LegionId.BloodAngels => 176f,
        LegionId.GreyKnights => 195f,
        LegionId.BlackLegion => 185f,
        LegionId.NightLords => 165f,
        LegionId.BloodRavens => 235f,
        LegionId.ImperialFists => 150f,
        LegionId.Carcharodons => 126f,
        LegionId.BlackTemplars => 124f,
        LegionId.WorldEaters => 116f,
        LegionId.WordBearers => 145f,
        _ => 118f
    }) * (Rank >= 3 ? 1.16f : 1f);

    private float CurrentRadius
    {
        get
        {
            float progress = MathHelper.Clamp(Projectile.localAI[0] / Math.Max(1f, Duration), 0f, 1f);
            return MathHelper.Lerp(18f, MaxRadius, MathF.Sqrt(progress));
        }
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 24;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanHitNPC(NPC target)
        => DoctrineTargetFilter.CanAffectNpc(target, DoctrineProjUtil.OwnerOrNull(Projectile)) ? null : false;

    public override bool? CanDamage() => Projectile.localAI[0] <= Duration - 4 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = CurrentRadius;
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        if (Projectile.Center.DistanceSQ(closest) > r * r)
            return false;
        if (Legion == LegionId.BloodRavens)
            return true;
        return Collision.CanHitLine(Projectile.Center, 2, 2, closest, 2, 2);
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.timeLeft = Duration;
            var profile = LegionCatalog.Get(Legion);
            Projectile.DamageType = profile.ResolvedDamageClass;
            if (!Main.dedServ)
            {
                BattleEffects.Play(profile.ImpactSound, Projectile.Center, 0.72f, profile.Pitch);
                BattleEffects.Burst(Projectile.Center, profile.Accent, Rank >= 3 ? 20 : 14, 7.5f);
                BattleEffects.Kick(Projectile.Center, Legion is LegionId.BloodAngels or LegionId.BlackLegion or LegionId.GreyKnights ? 6.5f : 4.2f, 900f);
            }
        }
        Projectile.localAI[0]++;
        Projectile.velocity *= 0.88f;
        DoctrineProjUtil.TrackOnServer(Projectile);

        if (!Main.dedServ)
        {
            var profile = LegionCatalog.Get(Legion);
            Lighting.AddLight(Projectile.Center, profile.Accent.ToVector3() * (0.85f * BattleEffects.Flash));
        }
    }

    public override void OnKill(int timeLeft)
        => DoctrineProjUtil.TrackOnServer(Projectile);

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        => DoctrineProjUtil.ApplyStandardModifiers(Projectile, target, ref modifiers);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => DoctrineProjUtil.ApplyStandardOnHit(Projectile, target, damageDone);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float radius = CurrentRadius;
        if (Legion == LegionId.BlackLegion)
            LegionRiftArt.DrawCollapseBurst(Projectile, radius, MaxRadius, Duration, Rank);
        else
        {
            float progress = MathHelper.Clamp(Projectile.localAI[0] / Math.Max(1f, Duration), 0f, 1f);
            LegionClashArt.Draw(Projectile, LegionCatalog.Get(Legion), Rank, Variant, progress, radius);
        }
        return false;
    }
}

/// <summary>
/// Beams, shadow corridor slashes, converging Codex volleys, Special-Issue Deathwatch rounds,
/// harmonic sonic fans, speartip wedges, sky lightning pillars, and orbital scry beams.
/// </summary>
public sealed class DoctrineLanceProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private LegionId Legion => DoctrineProjUtil.GetLegion(Projectile);
    private int Rank => DoctrineProjUtil.GetRank(Projectile);
    private int Variant => DoctrineProjUtil.GetVariant(Projectile);
    private bool IsInstantBeam => Legion is LegionId.DarkAngels or LegionId.RavenGuard or LegionId.NightLords
        or LegionId.WhiteScars or LegionId.BloodRavens or LegionId.AlphaLegion;
    private Vector2 Heading => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 BeamEnd => Projectile.Center + Heading * Projectile.localAI[1];

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 10);
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 50;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => !IsInstantBeam;

    public override bool? CanHitNPC(NPC target)
        => DoctrineTargetFilter.CanAffectNpc(target, DoctrineProjUtil.OwnerOrNull(Projectile)) ? null : false;

    public override bool? CanDamage()
    {
        if (IsInstantBeam)
            return Projectile.localAI[0] <= 3f ? null : false;
        return null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (IsInstantBeam)
        {
            float width = Legion switch
            {
                LegionId.DarkAngels => 26f,
                LegionId.RavenGuard => 34f,
                LegionId.BloodRavens => 26f,
                LegionId.WhiteScars => 28f,
                _ => 18f
            };
            return Targeting.Hits(targetHitbox, Projectile.Center, BeamEnd, width);
        }

        if (Legion == LegionId.EmperorsChildren)
        {
            float span = 22f + Projectile.localAI[0] * 2.2f + Variant * 10f;
            Vector2 side = new Vector2(-Heading.Y, Heading.X) * span;
            return Targeting.Hits(targetHitbox, Projectile.Center - side, Projectile.Center + side, 20f)
                && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
        }

        if (Legion == LegionId.SonsOfHorus)
        {
            Vector2 side = new Vector2(-Heading.Y, Heading.X) * 28f;
            return Targeting.Hits(targetHitbox, Projectile.Center - side, Projectile.Center + side, 28f);
        }

        return null;
    }

    private void Initialize()
    {
        var profile = LegionCatalog.Get(Legion);
        Projectile.DamageType = profile.ResolvedDamageClass;

        if (IsInstantBeam)
        {
            Projectile.timeLeft = Legion == LegionId.DarkAngels ? 16 : 13;
            float desiredLen = Projectile.ai[2] > 16f ? Projectile.ai[2] : Legion switch
            {
                LegionId.DarkAngels => 760f,
                LegionId.AlphaLegion => 680f,
                LegionId.BloodRavens => 400f,
                LegionId.WhiteScars => 320f,
                _ => 420f
            };
            if (Legion is LegionId.WhiteScars or LegionId.BloodRavens or LegionId.RavenGuard)
                Projectile.localAI[1] = desiredLen;
            else
                Projectile.localAI[1] = Projectile.Distance(Targeting.End(Projectile.Center, Heading, desiredLen));

            if (!Main.dedServ)
            {
                BattleEffects.Play(profile.ImpactSound, Projectile.Center, 0.62f, profile.Pitch);
                BattleEffects.Burst(BeamEnd, profile.Accent, 10, 5f);
            }
        }
        else
        {
            Projectile.tileCollide = Legion is LegionId.Ultramarines or LegionId.IronHands or LegionId.Deathwatch;
            Projectile.penetrate = Legion switch
            {
                LegionId.SonsOfHorus => -1,
                LegionId.EmperorsChildren => -1,
                LegionId.GreyKnights => 5,
                LegionId.Deathwatch => Variant == 1 ? 5 : 2,
                LegionId.Ultramarines => Variant == 0 ? 4 : 2,
                _ => 2
            };
            Projectile.timeLeft = Legion switch
            {
                LegionId.EmperorsChildren => 38,
                LegionId.SonsOfHorus => 36,
                _ => 56
            };
        }
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f)
            Initialize();

        Projectile.rotation = Heading.ToRotation();
        DoctrineProjUtil.TrackOnServer(Projectile);
        if (Main.dedServ) return;

        var profile = LegionCatalog.Get(Legion);
        if (IsInstantBeam && Projectile.localAI[0] <= 3f)
        {
            for (float d = 0f; d < Projectile.localAI[1]; d += 56f)
                Lighting.AddLight(Projectile.Center + Heading * d, profile.Accent.ToVector3() * (0.65f * BattleEffects.Flash));
        }
        else if (!IsInstantBeam)
        {
            Lighting.AddLight(Projectile.Center, profile.Accent.ToVector3() * 0.6f);
            if ((int)Projectile.localAI[0] % 3 == 0)
                BattleEffects.Sparks(Projectile.Center, DustID.TintableDustLighted, 1, 1.8f, 0.9f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        => DoctrineProjUtil.ApplyStandardModifiers(Projectile, target, ref modifiers);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        DoctrineProjUtil.ApplyStandardOnHit(Projectile, target, damageDone);

        // Deathwatch Dragonfire (2) & Vengeance (3) splash burst on hit.
        if (Legion == LegionId.Deathwatch && Variant >= 2 && Projectile.owner == Main.myPlayer && Projectile.localAI[2] == 0f)
        {
            Projectile.localAI[2] = 1f;
            Projectile.NewProjectile(
                Projectile.GetSource_OnHit(target),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<DoctrineShockwaveProj>(),
                (int)(Projectile.damage * 0.58f),
                5f,
                Projectile.owner,
                (int)LegionId.Deathwatch,
                Rank,
                0f);
        }
    }

    public override void OnKill(int timeLeft)
        => DoctrineProjUtil.TrackOnServer(Projectile);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var profile = LegionCatalog.Get(Legion);
        bool beam = IsInstantBeam;
        LegionOrdnanceArt.DrawLance(Projectile, profile, Rank, Variant, Heading, beam,
            beam ? BeamEnd : Projectile.Center, GetEffectiveColor(profile));
        return false;
    }

    private Color GetEffectiveColor(LegionProfile profile)
    {
        if (Legion != LegionId.Deathwatch)
            return profile.Accent;
        return Variant switch
        {
            0 => new Color(118, 240, 92),  // Hellfire acid
            1 => new Color(96, 224, 255),  // Kraken penetrator
            2 => new Color(255, 136, 48),  // Dragonfire
            _ => new Color(255, 214, 92)   // Vengeance
        };
    }
}

/// <summary>
/// Curved homing Thousand Sons phantom khopesh blades, bounding Space Wolves frost-fangs,
/// converging Black Legion obsidian talons, and parabolic Iron Warriors artillery shells.
/// </summary>
public sealed class DoctrineBladeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private LegionId Legion => DoctrineProjUtil.GetLegion(Projectile);
    private int Rank => DoctrineProjUtil.GetRank(Projectile);
    private int Slot => DoctrineProjUtil.GetVariant(Projectile);

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 10);
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.penetrate = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 110;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (Legion == LegionId.ThousandSons && Projectile.localAI[0] < 20f)
            return false; // Windup phase while blades form star ring
        return DoctrineTargetFilter.CanAffectNpc(target, DoctrineProjUtil.OwnerOrNull(Projectile)) ? null : false;
    }

    public override void AI()
    {
        int age = (int)Projectile.localAI[0]++;
        if (age == 0)
        {
            var profile = LegionCatalog.Get(Legion);
            Projectile.DamageType = profile.ResolvedDamageClass;
            if (Legion == LegionId.IronWarriors)
            {
                Projectile.penetrate = 1;
                Projectile.tileCollide = true;
                Projectile.timeLeft = 90;
            }
            else if (Legion == LegionId.SpaceWolves)
            {
                Projectile.penetrate = 3;
                Projectile.tileCollide = true;
                Projectile.timeLeft = 85;
            }
            else if (Legion == LegionId.BlackLegion)
            {
                Projectile.penetrate = 3;
                Projectile.timeLeft = 42;
            }
        }

        switch (Legion)
        {
            case LegionId.ThousandSons:
            {
                Player owner = DoctrineProjUtil.OwnerOrNull(Projectile);
                int launchTick = 18 + Slot * 3;
                if (age < launchTick && owner != null)
                {
                    float orbitAngle = Projectile.ai[2] + age * 0.09f;
                    Vector2 targetPos = owner.Center + orbitAngle.ToRotationVector2() * 48f;
                    Projectile.Center = Vector2.Lerp(Projectile.Center, targetPos, 0.35f);
                    Projectile.rotation = orbitAngle + MathHelper.PiOver2;
                }
                else
                {
                    if (age == launchTick)
                    {
                        if (!Main.dedServ)
                            BattleEffects.Play("Split", Projectile.Center, 0.42f, 0.25f, 4);
                        if (Projectile.owner == Main.myPlayer)
                            Projectile.netUpdate = true;
                    }

                    int targetId = DoctrineTargetFilter.FindNearestValidNpc(Projectile.Center, 560f, owner, false);
                    if (targetId >= 0)
                    {
                        Vector2 desired = Projectile.DirectionTo(Main.npc[targetId].Center) * 18.5f;
                        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
                    }
                    Projectile.rotation = Projectile.velocity.ToRotation();
                }
                break;
            }

            case LegionId.SpaceWolves:
            {
                Projectile.velocity.Y += 0.32f;
                int targetId = DoctrineTargetFilter.FindNearestValidNpc(Projectile.Center, 420f, DoctrineProjUtil.OwnerOrNull(Projectile), true);
                if (targetId >= 0 && age > 8)
                {
                    Vector2 to = Main.npc[targetId].Center - Projectile.Center;
                    Projectile.velocity.X = MathHelper.Lerp(Projectile.velocity.X, MathF.Sign(to.X) * 14f, 0.08f);
                }
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            }

            case LegionId.IronWarriors:
            {
                Projectile.velocity.Y += 0.38f;
                Projectile.rotation = Projectile.velocity.ToRotation();
                if (!Main.dedServ && age % 2 == 0)
                    BattleEffects.Sparks(Projectile.Center, DustID.Smoke, 1, 1.2f, 1.1f);
                break;
            }

            case LegionId.BlackLegion:
            {
                Projectile.velocity *= 1.03f;
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            }
        }

        DoctrineProjUtil.TrackOnServer(Projectile);

        if (!Main.dedServ)
        {
            var profile = LegionCatalog.Get(Legion);
            Lighting.AddLight(Projectile.Center, profile.Accent.ToVector3() * 0.55f);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Legion == LegionId.SpaceWolves)
        {
            // Spectral frost wolves bound off the floor!
            if (Math.Abs(Projectile.velocity.Y - oldVelocity.Y) > float.Epsilon)
                Projectile.velocity.Y = -Math.Clamp(Math.Abs(oldVelocity.Y) * 0.78f, 5.5f, 11f);
            if (Math.Abs(Projectile.velocity.X - oldVelocity.X) > float.Epsilon)
                Projectile.velocity.X = -oldVelocity.X * 0.8f;
            return false;
        }
        return true;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        => DoctrineProjUtil.ApplyStandardModifiers(Projectile, target, ref modifiers);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => DoctrineProjUtil.ApplyStandardOnHit(Projectile, target, damageDone);

    public override void OnKill(int timeLeft)
    {
        DoctrineProjUtil.TrackOnServer(Projectile);
        if (Legion == LegionId.IronWarriors && Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                Projectile.Center,
                Vector2.Zero,
                ModContent.ProjectileType<DoctrineShockwaveProj>(),
                (int)(Projectile.damage * 0.92f),
                6.5f,
                Projectile.owner,
                (int)LegionId.IronWarriors,
                Rank,
                0f);
        }
        else if (!Main.dedServ)
        {
            var profile = LegionCatalog.Get(Legion);
            BattleEffects.Burst(Projectile.Center, profile.Accent, 7, 4f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        if (Legion == LegionId.BlackLegion)
            LegionRiftArt.DrawObsidianTalon(Projectile, Rank, Slot);
        else
            LegionOrdnanceArt.DrawBlade(Projectile, LegionCatalog.Get(Legion), Rank, Slot);
        return false;
    }
}

/// <summary>
/// Persistent tactical constructs: Salamanders Magma Geysers, Death Guard Plague Miasma,
/// Imperial Fists Phalanx Aegis Shield Wall (blocks hostile projectiles), Word Bearers Chaos-Star Ritual,
/// Alpha Legion Holographic Sniper Decoys, Dark Angels Delayed Plasma Orbs, Black Legion Warp Rift.
/// </summary>
public sealed class DoctrineZoneProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private LegionId Legion => DoctrineProjUtil.GetLegion(Projectile);
    private int Rank => DoctrineProjUtil.GetRank(Projectile);
    private int Variant => DoctrineProjUtil.GetVariant(Projectile);

    // Server/SP-authoritative interception count for Imperial Fists finale scaling.
    internal int InterceptCount;
    private int _clientPredictedBlocks;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 520;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 240;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanHitNPC(NPC target)
    {
        if (Legion is LegionId.ImperialFists or LegionId.AlphaLegion or LegionId.DarkAngels)
            return false; // These act via projectile interception, sniper bursts, or delayed detonation
        if (Legion == LegionId.Salamanders && Projectile.localAI[0] < Projectile.ai[2])
            return false;
        return DoctrineTargetFilter.CanAffectNpc(target, DoctrineProjUtil.OwnerOrNull(Projectile)) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float radius = Legion switch
        {
            LegionId.Salamanders => 42f,
            LegionId.DeathGuard => 78f + (Rank >= 3 ? 16f : 0f),
            LegionId.WordBearers => 104f + (Rank >= 3 ? 18f : 0f),
            LegionId.BlackLegion => 112f,
            _ => 56f
        };
        if (Legion == LegionId.Salamanders)
        {
            Rectangle column = new((int)Projectile.Center.X - 28, (int)Projectile.Center.Y - 118, 56, 134);
            return column.Intersects(targetHitbox);
        }
        return Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= radius * radius;
    }

    private void InitZone()
    {
        var profile = LegionCatalog.Get(Legion);
        Projectile.DamageType = profile.ResolvedDamageClass;

        Projectile.timeLeft = Legion switch
        {
            LegionId.DarkAngels => Math.Max(18, (int)Projectile.ai[2]),
            LegionId.Salamanders => 230 + (int)Projectile.ai[2],
            LegionId.DeathGuard => 300,
            LegionId.ImperialFists => 270,
            LegionId.WordBearers => 270,
            LegionId.AlphaLegion => 250,
            LegionId.BlackLegion => 38,
            _ => 180
        };
        Projectile.localNPCHitCooldown = Legion switch
        {
            LegionId.Salamanders => 22,
            LegionId.DeathGuard => 26,
            LegionId.WordBearers => 34,
            LegionId.BlackLegion => 18,
            _ => 24
        };
    }

    public override void AI()
    {
        int age = (int)Projectile.localAI[0]++;
        if (age == 0) InitZone();

        Player owner = DoctrineProjUtil.OwnerOrNull(Projectile);

        switch (Legion)
        {
            case LegionId.ImperialFists:
            {
                // Anchor shield slightly ahead of armored living player; silently dissolve on armor removal or death.
                if (owner == null || !owner.active || owner.dead || owner.ghost
                    || !owner.GetModPlayer<DoctrinePlayer>().HasPowerArmor)
                {
                    Projectile.damage = 0;
                    Projectile.active = false;
                    Projectile.timeLeft = 0;
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.SyncProjectile, number: Projectile.whoAmI);
                    return;
                }

                Vector2 offset = Projectile.ai[2].ToRotationVector2() * 54f;
                Projectile.Center = Vector2.Lerp(Projectile.Center, owner.Center + offset, 0.25f);
                InterceptHostileProjectiles();
                break;
            }

            case LegionId.AlphaLegion:
            {
                // Holographic operative fires synchronized silenced snipe beams every 52 ticks (42 at Rank III).
                int cadence = Rank >= 3 ? 42 : 52;
                if (age > 14 && age % cadence == 0 && Projectile.owner == Main.myPlayer
                    && owner != null && owner.active && !owner.dead && !owner.ghost)
                {
                    int targetId = DoctrineTargetFilter.FindNearestValidNpc(Projectile.Center, 660f, owner, true);
                    Vector2 aimDir = targetId >= 0
                        ? (Main.npc[targetId].Center - Projectile.Center).SafeNormalize(Vector2.UnitX)
                        : Projectile.ai[2].ToRotationVector2();
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        Projectile.Center,
                        aimDir * 24f,
                        ModContent.ProjectileType<DoctrineLanceProj>(),
                        (int)(Projectile.damage * 0.72f),
                        3f,
                        Projectile.owner,
                        (int)LegionId.AlphaLegion,
                        Rank,
                        660f);
                }
                break;
            }

            case LegionId.BlackLegion:
            {
                // Gently pull nearby valid non-boss enemies inward toward the collapsing warp rift!
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    foreach (var npc in Main.ActiveNPCs)
                    {
                        if (!DoctrineTargetFilter.CanAffectNpc(npc, owner) || npc.boss || npc.knockBackResist <= 0f)
                            continue;
                        Vector2 toCenter = Projectile.Center - npc.Center;
                        float dist = toCenter.Length();
                        if (dist > 18f && dist < 190f)
                        {
                            npc.velocity = Vector2.Lerp(npc.velocity, toCenter / dist * 7.5f, 0.14f);
                        }
                    }
                }
                break;
            }

            case LegionId.Salamanders:
            {
                if (!Main.dedServ && age >= Projectile.ai[2] && age % 5 == 0)
                    BattleEffects.Sparks(Projectile.Center - new Vector2(0f, Main.rand.NextFloat(8f, 95f)),
                        DustID.Torch, 2, 2.2f, 1.35f, new Vector2(0f, -2.8f));
                break;
            }

            case LegionId.DeathGuard:
            {
                if (!Main.dedServ && age % 7 == 0 && !BattleEffects.Reduced)
                    BattleEffects.Sparks(Projectile.Center + Main.rand.NextVector2Circular(62f, 34f),
                        DustID.GreenTorch, 1, 1.4f, 1.1f, new Vector2(0f, -0.7f));
                break;
            }
        }

        DoctrineProjUtil.TrackOnServer(Projectile);

        if (!Main.dedServ)
        {
            var profile = LegionCatalog.Get(Legion);
            Lighting.AddLight(Projectile.Center, profile.Accent.ToVector3() * 0.55f);
        }
    }

    private bool IsInterceptableHostile(Projectile p)
    {
        if (!p.active || p.whoAmI == Projectile.whoAmI || !p.hostile || p.friendly || p.damage <= 0)
            return false;
        if (p.width > 64 || p.height > 64)
            return false; // Keep massive scripted boss beams intact
        if (p.type is ProjectileID.PhantasmalDeathray or ProjectileID.SaucerDeathray or ProjectileID.CultistBossLightningOrbArc)
            return false;
        return true;
    }

    private void InterceptHostileProjectiles()
    {
        float shieldRadius = Rank >= 3 ? 76f : 64f;
        float rSq = shieldRadius * shieldRadius;
        int cap = Rank >= 3 ? 16 : 12;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (InterceptCount >= cap) return;

            foreach (var p in Main.ActiveProjectiles)
            {
                if (!IsInterceptableHostile(p)) continue;
                if (Vector2.DistanceSquared(Projectile.Center, p.Center) > rSq) continue;

                // Neutralize hostile shot silently without calling p.Kill() so explosive
                // enemy ordnance never detonates in the player's face at shield distance.
                if (p.TryGetGlobalProjectile<ShotOrigin>(out var origin))
                    origin.Canceled = true;
                Vector2 hitPos = p.Center;
                p.hostile = false;
                p.damage = 0;
                p.active = false;
                p.timeLeft = 0;
                InterceptCount++;

                if (Main.netMode == NetmodeID.Server)
                {
                    NetMessage.SendData(MessageID.SyncProjectile, number: p.whoAmI);
                    FieldOrders.BroadcastShieldIntercept(Projectile.identity, Projectile.owner, InterceptCount, hitPos);
                }
                else if (!Main.dedServ)
                {
                    BattleEffects.Play("Shield", hitPos, 0.5f, 0.15f, 3);
                    BattleEffects.Burst(hitPos, new Color(255, 224, 118), 8, 4.5f);
                }

                if (InterceptCount >= cap) break;
            }
            return;
        }

        // Multiplayer client: never increment authoritative InterceptCount or spam SFX locally.
        // Only suppress incoming hostile shots locally on the owning client for lag-free protection
        // while awaiting the server's authoritative SyncProjectile + ShieldIntercept.
        if (Projectile.owner != Main.myPlayer || _clientPredictedBlocks >= cap)
            return;

        foreach (var p in Main.ActiveProjectiles)
        {
            if (!IsInterceptableHostile(p)) continue;
            if (Vector2.DistanceSquared(Projectile.Center, p.Center) > rSq) continue;

            p.hostile = false;
            p.damage = 0;
            p.active = false;
            p.timeLeft = 0;
            _clientPredictedBlocks++;
            if (_clientPredictedBlocks >= cap) break;
        }
    }

    internal static void ClientReceiveShieldIntercept(short projIdentity, byte ownerWhoAmI, byte count, Vector2 hitPos)
    {
        if (Main.dedServ) return;
        int zoneType = ModContent.ProjectileType<DoctrineZoneProj>();
        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.type == zoneType && p.owner == ownerWhoAmI && p.identity == projIdentity
                && p.ModProjectile is DoctrineZoneProj zone && zone.Legion == LegionId.ImperialFists)
            {
                int cap = zone.Rank >= 3 ? 16 : 12;
                zone.InterceptCount = Math.Clamp((int)count, 0, cap);
                break;
            }
        }
        BattleEffects.Play("Shield", hitPos, 0.5f, 0.15f, 3);
        BattleEffects.Burst(hitPos, new Color(255, 224, 118), 8, 4.5f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        => DoctrineProjUtil.ApplyStandardModifiers(Projectile, target, ref modifiers);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => DoctrineProjUtil.ApplyStandardOnHit(Projectile, target, damageDone);

    public override void OnKill(int timeLeft)
    {
        DoctrineProjUtil.TrackOnServer(Projectile);
        if (Projectile.owner != Main.myPlayer) return;

        // Finale detonations on zone expiry
        if (Legion is LegionId.DarkAngels or LegionId.ImperialFists or LegionId.BlackLegion or LegionId.AlphaLegion)
        {
            int blocked = Math.Clamp(InterceptCount, 0, Rank >= 3 ? 16 : 12);
            float mult = Legion switch
            {
                LegionId.BlackLegion => 1.35f,
                LegionId.DarkAngels => 1.0f,
                LegionId.ImperialFists => 0.9f + blocked * 0.08f,
                _ => 0.72f
            };
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                Projectile.Center,
                Vector2.Zero,
                ModContent.ProjectileType<DoctrineShockwaveProj>(),
                (int)(Projectile.damage * mult),
                6.5f,
                Projectile.owner,
                (int)Legion,
                Rank,
                0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        if (Legion == LegionId.BlackLegion)
            LegionRiftArt.DrawWarpRift(Projectile, Rank);
        else
            LegionFieldArt.Draw(Projectile, LegionCatalog.Get(Legion), Rank, Variant);
        return false;
    }
}
