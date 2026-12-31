using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Shared lifecycle, Terraria slot/buff/death enforcement, MP ExtraAI sync, and targeting base
/// for all 12 individualized Cohort minions, drones, and sentries (CohortUnit70..81).
/// </summary>
public abstract class CohortUnitBase : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    protected abstract int WeaponIndex { get; }
    protected abstract int BuffType { get; }
    protected virtual bool IsSentry => false;
    protected virtual float SlotCost => 1f;
    protected virtual bool UsesContactDamage => false;
    protected virtual int DefaultOrderDuration => 30;

    internal int SpawnSerial;
    protected int Age;
    protected int FireTimer;
    protected int OrderTimer;
    protected int OrderIndex;
    protected int OrderTotal = 1;
    protected int OrderNpc = -1;
    protected Vector2 OrderTarget;
    protected float AimAngle;
    protected float Recoil;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        if (!IsSentry)
        {
            Main.projPet[Type] = true;
            ProjectileID.Sets.MinionSacrificable[Type] = true;
        }
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;

        if (IsSentry)
        {
            Projectile.sentry = true;
            Projectile.minion = false;
            Projectile.minionSlots = 0f;
            Projectile.timeLeft = Projectile.SentryLifeTime;
        }
        else
        {
            Projectile.minion = true;
            Projectile.sentry = false;
            Projectile.minionSlots = SlotCost;
            Projectile.timeLeft = 18000;
        }

        ConfigureUnit();
    }

    protected virtual void ConfigureUnit() { }

    public override bool MinionContactDamage() => UsesContactDamage;

    public override bool? CanDamage() => UsesContactDamage ? null : false;

    public override bool? CanHitNPC(NPC target)
    {
        if (DoctrineTargetFilter.IsProvingGroundNpc(target))
            return false;
        return null;
    }

    internal virtual void IssueOrder(Vector2 targetPoint, int index, int total, int hoveredNpc)
    {
        OrderTarget = targetPoint;
        OrderIndex = index;
        OrderTotal = Math.Max(1, total);
        OrderNpc = hoveredNpc;
        OrderTimer = DefaultOrderDuration;
        OnOrderStarted();
    }

    protected virtual void OnOrderStarted() { }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(OrderTimer);
        writer.Write(OrderTarget.X);
        writer.Write(OrderTarget.Y);
        writer.Write((byte)Math.Clamp(OrderIndex, 0, 255));
        writer.Write((byte)Math.Clamp(OrderTotal, 1, 255));
        writer.Write((short)OrderNpc);
        writer.Write(AimAngle);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        OrderTimer = reader.ReadInt32();
        float ox = reader.ReadSingle();
        float oy = reader.ReadSingle();
        OrderTarget = new Vector2(ox, oy);
        OrderIndex = reader.ReadByte();
        OrderTotal = Math.Max(1, (int)reader.ReadByte());
        OrderNpc = reader.ReadInt16();
        AimAngle = reader.ReadSingle();
    }

    protected bool CheckActive(Player owner)
    {
        Age++;
        if (owner == null || !owner.active || owner.dead)
        {
            owner?.ClearBuff(BuffType);
            Projectile.Kill();
            return false;
        }

        if (owner.HasBuff(BuffType))
        {
            if (!IsSentry)
                Projectile.timeLeft = 2;
            return true;
        }

        if (Projectile.owner == Main.myPlayer || Age > 20)
        {
            Projectile.Kill();
            return false;
        }

        return true;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!CheckActive(owner))
            return;

        if (Recoil > 0.01f) Recoil *= 0.82f;
        else Recoil = 0f;

        if (FireTimer > 0) FireTimer--;

        if (OrderTimer > 0)
        {
            RunOrderAI(owner);
            OrderTimer--;
        }
        else
        {
            RunNormalAI(owner);
        }

        if (!Main.dedServ)
        {
            Color ac = CohortArt.AccentFor(WeaponIndex);
            float scale = OrderTimer > 0 ? 0.52f : 0.25f;
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, ac.R / 255f * scale * flash, ac.G / 255f * scale * flash, ac.B / 255f * scale * flash);
        }
    }

    protected abstract void RunNormalAI(Player owner);
    protected abstract void RunOrderAI(Player owner);

    protected void HoverToward(Vector2 dest, float maxSpeed, float inertia)
    {
        Vector2 delta = dest - Projectile.Center;
        float dist = delta.Length();
        if (dist > 6f)
        {
            Vector2 desired = delta / dist * MathF.Min(maxSpeed, dist * 0.22f + 1.5f);
            Projectile.velocity = (Projectile.velocity * (inertia - 1f) + desired) / inertia;
        }
        else
        {
            Projectile.velocity *= 0.88f;
        }
    }

    protected void ApplySeparation(float radius = 34f, float push = 0.08f)
    {
        float rSq = radius * radius;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.whoAmI == Projectile.whoAmI || p.owner != Projectile.owner || p.type != Projectile.type)
                continue;
            Vector2 diff = Projectile.Center - p.Center;
            float dSq = diff.LengthSquared();
            if (dSq > 0.01f && dSq < rSq)
            {
                Projectile.velocity += diff / MathF.Sqrt(dSq) * push;
            }
        }
    }

    protected void TeleportIfStranded(Player owner, float maxDist = 1280f)
    {
        if (Projectile.owner != Main.myPlayer) return;
        if (Vector2.DistanceSquared(Projectile.Center, owner.Center) > maxDist * maxDist)
        {
            Projectile.Center = owner.MountedCenter + new Vector2(-owner.direction * 36f, -32f);
            Projectile.velocity = Vector2.Zero;
            Projectile.netUpdate = true;
        }
    }

    protected void SettleOnGround()
    {
        Projectile.velocity.X *= 0.6f;
        Projectile.velocity.Y = MathF.Min(12f, Projectile.velocity.Y + 0.4f);
    }

    private protected void SpawnBolt(Vector2 origin, Vector2 velocity, CohortBoltStyle style, float dmgMult = 1f, int lockedNpc = -1)
    {
        if (Projectile.owner != Main.myPlayer) return;
        int dmg = Math.Max(1, (int)(Projectile.damage * dmgMult));
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            origin,
            velocity,
            ModContent.ProjectileType<CohortBoltProj>(),
            dmg,
            Projectile.knockBack,
            Projectile.owner,
            (int)style,
            lockedNpc >= 0 ? lockedNpc + 1 : 0
        );
    }

    private protected void SpawnBeam(Vector2 start, Vector2 end, CohortBeamStyle style, float dmgMult = 1f)
    {
        if (Projectile.owner != Main.myPlayer) return;
        int dmg = Math.Max(1, (int)(Projectile.damage * dmgMult));
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            start,
            Vector2.Zero,
            ModContent.ProjectileType<CohortBeamProj>(),
            dmg,
            Projectile.knockBack,
            Projectile.owner,
            (int)style,
            end.X,
            end.Y
        );
    }

    private protected void SpawnBlast(Vector2 at, CohortBlastStyle style, float dmgMult = 1f, float scaleArg = 1f)
    {
        if (Projectile.owner != Main.myPlayer) return;
        int dmg = Math.Max(1, (int)(Projectile.damage * dmgMult));
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            at,
            Vector2.Zero,
            ModContent.ProjectileType<CohortBlastProj>(),
            dmg,
            Projectile.knockBack,
            Projectile.owner,
            (int)style,
            scaleArg
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        CohortArt.DrawUnit(WeaponIndex, Projectile, lightColor, AimAngle, Recoil, OrderTimer > 0, OrderTimer);
        return false;
    }
}

// =============================================================================
// Unit 70: Iron Servitor-Skull (Minion, 1.0 slot)
// =============================================================================
public sealed class CohortUnit70 : CohortUnitBase
{
    protected override int WeaponIndex => 0;
    protected override int BuffType => ModContent.BuffType<CohortBuff70>();
    protected override int DefaultOrderDuration => 22;

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 560f, requireLineOfSight: true);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 toTarget = target.Center - Projectile.Center;
            AimAngle = toTarget.ToRotation();

            float angleOffset = (idx - (total - 1) * 0.5f) * 0.42f;
            Vector2 desiredPos = target.Center + (Projectile.Center - target.Center).SafeNormalize(-Vector2.UnitY).RotatedBy(angleOffset) * 165f;
            desiredPos.Y = MathF.Min(desiredPos.Y, target.Center.Y - 32f);
            HoverToward(desiredPos, 11f, 12f);

            if (FireTimer <= 0 && toTarget.LengthSquared() < 460f * 460f)
            {
                FireTimer = 34;
                Recoil = 1f;
                Vector2 dir = toTarget.SafeNormalize(Vector2.UnitX);
                SpawnBolt(Projectile.Center + dir * 10f, dir * 13.5f, CohortBoltStyle.LasPulse, 1f);
                BattleEffects.Play("Las", Projectile.Center, 0.34f, 0.24f, 3);
            }
        }
        else
        {
            float fan = (idx - (total - 1) * 0.5f) * 34f;
            Vector2 home = owner.MountedCenter + new Vector2(-owner.direction * (42f + idx * 14f), -44f + MathF.Sin(Age * 0.08f + idx) * 8f + fan * 0.15f);
            HoverToward(home, 12f, 10f);
            AimAngle = owner.direction >= 0 ? 0f : MathHelper.Pi;
        }

        ApplySeparation(30f, 0.09f);
    }

    protected override void RunOrderAI(Player owner)
    {
        // Searchlight Sweep: snap toward cursor, project lock-line for 12 ticks, then fire synchronized piercing amber beam!
        Vector2 delta = OrderTarget - Projectile.Center;
        AimAngle = delta.ToRotation();
        Projectile.velocity *= 0.84f;

        if (OrderTimer == 10)
        {
            Vector2 dir = delta.SafeNormalize(Vector2.UnitX);
            Vector2 end = Targeting.End(Projectile.Center, dir, Math.Clamp(delta.Length() + 180f, 320f, 640f));
            Recoil = 1f;
            SpawnBeam(Projectile.Center + dir * 8f, end, CohortBeamStyle.SearchlightPiercer, 1.38f);
            BattleEffects.Play("Las", Projectile.Center, 0.5f, -0.14f, 3);
        }
    }
}

// =============================================================================
// Unit 71: Brass Tarantula Tripod (Ground Sentry)
// =============================================================================
public sealed class CohortUnit71 : CohortUnitBase
{
    protected override int WeaponIndex => 1;
    protected override int BuffType => ModContent.BuffType<CohortBuff71>();
    protected override bool IsSentry => true;
    protected override int DefaultOrderDuration => 28;

    protected override void ConfigureUnit()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.tileCollide = true;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity = Vector2.Zero;
        return false;
    }

    protected override void RunNormalAI(Player owner)
    {
        SettleOnGround();
        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 620f, requireLineOfSight: true);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 toTarget = target.Center - Projectile.Center;
            AimAngle = toTarget.ToRotation();

            if (FireTimer <= 0)
            {
                FireTimer = 26;
                Recoil = 1f;
                Vector2 dir = toTarget.SafeNormalize(Vector2.UnitX);
                Vector2 perp = new(-dir.Y, dir.X);
                SpawnBolt(Projectile.Center + dir * 18f + perp * 3f, dir * 14.5f, CohortBoltStyle.AutocannonSlug, 0.72f);
                SpawnBolt(Projectile.Center + dir * 18f - perp * 3f, dir.RotatedBy(0.03f) * 14.5f, CohortBoltStyle.AutocannonSlug, 0.72f);
                BattleEffects.Play("Bolt", Projectile.Center, 0.34f, 0.14f, 3);
            }
        }
    }

    protected override void RunOrderAI(Player owner)
    {
        // Suppressor Fan: rapid 5-round high-knockback fan burst aimed straight at cursor!
        SettleOnGround();
        Vector2 dir = (OrderTarget - Projectile.Center).SafeNormalize(Vector2.UnitX);
        AimAngle = dir.ToRotation();

        if (OrderTimer is 24 or 19 or 14 or 9 or 4)
        {
            int shotIdx = (24 - OrderTimer) / 5; // 0..4
            float spread = (shotIdx - 2) * 0.11f;
            Vector2 shotDir = dir.RotatedBy(spread);
            AimAngle = shotDir.ToRotation();
            Recoil = 1f;
            SpawnBolt(Projectile.Center + shotDir * 20f, shotDir * 16f, CohortBoltStyle.AutocannonSlug, 1.05f);
            BattleEffects.Play("Bolt", Projectile.Center, 0.42f, 0.04f * shotIdx, 4);
        }
    }
}

// =============================================================================
// Unit 72: Chitin Ripper-Mite (0.5-slot Leaping Swarm Minion)
// =============================================================================
public sealed class CohortUnit72 : CohortUnitBase
{
    protected override int WeaponIndex => 2;
    protected override int BuffType => ModContent.BuffType<CohortBuff72>();
    protected override float SlotCost => 0.5f;
    protected override bool UsesContactDamage => true;
    protected override int DefaultOrderDuration => 28;

    protected override void ConfigureUnit()
    {
        Projectile.width = 20;
        Projectile.height = 18;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (OrderTimer > 0)
            modifiers.SourceDamage *= 1.45f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(OrderTimer > 0 ? BuffID.Venom : BuffID.Poisoned, 180);
        if (OrderTimer <= 0)
        {
            // Spring back after bite for lively pack-hunter bounce
            Projectile.velocity = new Vector2(-MathF.Sign(Projectile.velocity.X) * 4.5f, -5.2f);
        }
    }

    protected override void OnOrderStarted()
    {
        Vector2 delta = OrderTarget - Projectile.Center;
        float dist = MathF.Max(40f, delta.Length());
        Vector2 dir = delta / dist;
        Projectile.velocity = dir * Math.Clamp(dist * 0.065f, 13f, 22f) + new Vector2(0f, -2.5f);
        AimAngle = dir.ToRotation();
    }

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 540f, requireLineOfSight: false);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 delta = target.Center - Projectile.Center;
            AimAngle = delta.ToRotation();

            if (FireTimer <= 0 && delta.LengthSquared() < 210f * 210f)
            {
                // Aggressive bio-leap lunge!
                FireTimer = 28;
                Vector2 lunge = delta.SafeNormalize(Vector2.UnitX) * 13.5f;
                lunge.Y -= 2.4f;
                Projectile.velocity = lunge;
                BattleEffects.Play("Chitin", Projectile.Center, 0.28f, 0.28f, 3);
            }
            else
            {
                HoverToward(target.Center + new Vector2(MathF.Sin(Age * 0.14f + idx) * 48f, -12f), 10.5f, 10f);
            }
        }
        else
        {
            float spacing = (idx - (total - 1) * 0.5f) * 26f;
            Vector2 heel = owner.Bottom + new Vector2(-owner.direction * (36f + idx * 14f) + spacing * 0.4f, -18f - (idx % 2) * 10f);
            HoverToward(heel, 13f, 9f);
            AimAngle = owner.direction >= 0 ? 0f : MathHelper.Pi;
        }

        ApplySeparation(24f, 0.12f);
    }

    protected override void RunOrderAI(Player owner)
    {
        // Pheromone Frenzy Leap: high-velocity converging pounce through marked cursor zone!
        Vector2 toMark = OrderTarget - Projectile.Center;
        if (toMark.LengthSquared() > 48f * 48f && OrderTimer > 12)
        {
            Vector2 desired = toMark.SafeNormalize(Vector2.UnitX) * 18.5f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.22f);
        }
        else
        {
            Projectile.velocity *= 0.94f;
        }
        AimAngle = Projectile.velocity.ToRotation();

        if (!Main.dedServ && OrderTimer % 3 == 0)
            ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.CursedTorch, 1, 2.2f, 0.5f, 0.85f);
    }
}

// =============================================================================
// Unit 73: Azure Shield-Drone (Escort Drone, 1.0 slot)
// =============================================================================
public sealed class CohortUnit73 : CohortUnitBase
{
    protected override int WeaponIndex => 3;
    protected override int BuffType => ModContent.BuffType<CohortBuff73>();
    protected override int DefaultOrderDuration => 42;

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);

        // Orbit player defensively on a crisp escort arc
        float arcAngle = -MathHelper.PiOver2 + (idx - (total - 1) * 0.5f) * 0.55f + MathF.Sin(Age * 0.05f) * 0.15f;
        Vector2 guardSpot = owner.MountedCenter + arcAngle.ToRotationVector2() * 76f;
        HoverToward(guardSpot, 13f, 9f);

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 620f, requireLineOfSight: true);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 toTarget = target.Center - Projectile.Center;
            AimAngle = toTarget.ToRotation();

            if (FireTimer <= 0)
            {
                FireTimer = 26;
                Recoil = 0.8f;
                Vector2 dir = toTarget.SafeNormalize(Vector2.UnitX);
                SpawnBolt(Projectile.Center + dir * 12f, dir * 15f, CohortBoltStyle.PulseCarbine, 1f);
                BattleEffects.Play("Las", Projectile.Center, 0.30f, 0.42f, 3);
            }
        }
        else
        {
            AimAngle = owner.direction >= 0 ? 0f : MathHelper.Pi;
        }

        ApplySeparation(32f, 0.08f);
    }

    protected override void RunOrderAI(Player owner)
    {
        // Interlocking Barrier Pulse: snap into a tight shield arc between player & cursor, emit hardlight shockwall!
        Vector2 faceDir = (OrderTarget - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
        float baseAng = faceDir.ToRotation();
        float fan = (OrderIndex - (OrderTotal - 1) * 0.5f) * 0.38f;
        Vector2 shieldSlot = owner.MountedCenter + (baseAng + fan).ToRotationVector2() * 74f;
        HoverToward(shieldSlot, 18f, 6f);
        AimAngle = baseAng + fan;

        if (OrderTimer == 34)
        {
            SpawnBlast(Projectile.Center + AimAngle.ToRotationVector2() * 14f, CohortBlastStyle.BarrierShockwall, 1.15f);
        }
    }
}

// =============================================================================
// Unit 74: Sanctum Brazier Pylon (Ground Flame Sentry)
// =============================================================================
public sealed class CohortUnit74 : CohortUnitBase
{
    protected override int WeaponIndex => 4;
    protected override int BuffType => ModContent.BuffType<CohortBuff74>();
    protected override bool IsSentry => true;
    protected override int DefaultOrderDuration => 32;

    protected override void ConfigureUnit()
    {
        Projectile.width = 24;
        Projectile.height = 38;
        Projectile.tileCollide = true;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity = Vector2.Zero;
        return false;
    }

    protected override void RunNormalAI(Player owner)
    {
        SettleOnGround();
        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 480f, requireLineOfSight: false);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 crown = Projectile.Center - Vector2.UnitY * 14f;
            Vector2 toTarget = target.Center - crown;
            AimAngle = toTarget.ToRotation();

            if (FireTimer <= 0)
            {
                FireTimer = 38;
                Recoil = 0.8f;
                Vector2 dir = toTarget.SafeNormalize(Vector2.UnitX);
                SpawnBolt(crown, dir * 10.5f, CohortBoltStyle.FlameArc, 1.05f);
                BattleEffects.Play("Melta", crown, 0.34f, 0.16f, 3);
            }
        }
    }

    protected override void RunOrderAI(Player owner)
    {
        // Consecrated Pillar Eruption: erupts a tall sacred flame pillar at each brazier + one at cursor from ordinal 0!
        SettleOnGround();
        if (OrderTimer == 24)
        {
            SpawnBlast(Projectile.Center, CohortBlastStyle.SanctumPillar, 1.35f);
            if (OrderIndex == 0)
                SpawnBlast(OrderTarget, CohortBlastStyle.SanctumPillar, 1.45f);
        }
    }
}

// =============================================================================
// Unit 75: Emerald Scarab Construct (Phase Minion, 1.0 slot)
// =============================================================================
public sealed class CohortUnit75 : CohortUnitBase
{
    protected override int WeaponIndex => 5;
    protected override int BuffType => ModContent.BuffType<CohortBuff75>();
    protected override bool UsesContactDamage => true;
    protected override int DefaultOrderDuration => 30;

    protected override void ConfigureUnit()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.ArmorPenetration = 14;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Age % 3 == 0)
            target.AddBuff(BuffID.Ichor, 120);
    }

    protected override void OnOrderStarted()
    {
        // Phase-Shift into a crisp geometric polygon ring around OrderTarget
        float ang = OrderIndex * (MathHelper.TwoPi / Math.Max(1, OrderTotal)) + MathHelper.PiOver4;
        Vector2 ringPos = OrderTarget + ang.ToRotationVector2() * 145f;
        if (!Main.dedServ)
            BattleEffects.Burst(Projectile.Center, CohortArt.AccentFor(5), 6, 3.0f);
        Projectile.Center = ringPos;
        Projectile.velocity = Vector2.Zero;
        AimAngle = (OrderTarget - Projectile.Center).ToRotation();
        if (!Main.dedServ)
            BattleEffects.Burst(Projectile.Center, CohortArt.AccentFor(5), 8, 3.4f);
    }

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 660f, requireLineOfSight: false);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 delta = target.Center - Projectile.Center;
            float dist = delta.Length();

            if (FireTimer <= 0 && dist < 240f)
            {
                // Sharp angular gauss-ram dart!
                FireTimer = 26;
                Vector2 dart = delta.SafeNormalize(Vector2.UnitX) * 17f;
                Projectile.velocity = dart;
                AimAngle = dart.ToRotation();
                BattleEffects.Play("Gauss", Projectile.Center, 0.28f, 0.25f, 3);
            }
            else if (FireTimer < 16)
            {
                float zig = MathF.Sin(Age * 0.2f + idx * 1.9f) * 0.65f;
                Vector2 approach = delta.SafeNormalize(Vector2.UnitX).RotatedBy(zig) * 13.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, approach, 0.14f);
                AimAngle = Projectile.velocity.ToRotation();
            }
        }
        else
        {
            float ang = Age * 0.07f + idx * (MathHelper.TwoPi / Math.Max(1, total));
            Vector2 orbit = owner.MountedCenter + new Vector2(MathF.Cos(ang) * 58f, MathF.Sin(ang) * 34f - 28f);
            HoverToward(orbit, 14f, 8f);
            AimAngle = Projectile.velocity.LengthSquared() > 1f ? Projectile.velocity.ToRotation() : 0f;
        }

        ApplySeparation(26f, 0.1f);
    }

    protected override void RunOrderAI(Player owner)
    {
        // Phase-Shift Gauss Convergence: pause 14 ticks aiming inward, then fire converging piercing gauss lances!
        Projectile.velocity *= 0.8f;
        Vector2 delta = OrderTarget - Projectile.Center;
        AimAngle = delta.ToRotation();

        if (OrderTimer == 14)
        {
            Vector2 dir = delta.SafeNormalize(Vector2.UnitX);
            Vector2 end = OrderTarget + dir * 130f;
            Recoil = 1f;
            SpawnBeam(Projectile.Center + dir * 10f, end, CohortBeamStyle.GaussLance, 1.55f);
            BattleEffects.Play("Gauss", Projectile.Center, 0.48f, -0.06f, 3);
        }
    }
}
