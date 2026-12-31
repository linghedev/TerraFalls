using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// Unit 76: Scrap Deff-Kopter (Circling Aerial Gunship Minion, 1.0 slot)
// =============================================================================
public sealed class CohortUnit76 : CohortUnitBase
{
    protected override int WeaponIndex => 6;
    protected override int BuffType => ModContent.BuffType<CohortBuff76>();
    protected override int DefaultOrderDuration => 44;

    private int _salvoCount;

    protected override void OnOrderStarted()
    {
        // Position slightly behind & above the bombing run approach vector
        float side = (OrderIndex % 2 == 0) ? -1f : 1f;
        Vector2 startRun = OrderTarget + new Vector2(side * (230f + OrderIndex * 28f), -125f - (OrderIndex % 3) * 18f);
        if (Vector2.DistanceSquared(Projectile.Center, startRun) > 540f * 540f)
            Projectile.Center = startRun;
    }

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 680f, requireLineOfSight: false);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            float orbitX = MathF.Sin(Age * 0.055f + idx * 1.7f) * 170f;
            Vector2 hover = target.Center + new Vector2(orbitX, -135f - (idx % 3) * 22f);
            HoverToward(hover, 13.5f, 11f);

            Vector2 toTarget = target.Center - Projectile.Center;
            AimAngle = toTarget.ToRotation();

            if (FireTimer <= 0)
            {
                FireTimer = 24;
                _salvoCount++;
                Recoil = 0.7f;
                Vector2 dir = toTarget.SafeNormalize(Vector2.UnitY).RotatedBy(Main.rand.NextFloat(-0.07f, 0.07f));
                SpawnBolt(Projectile.Center + dir * 12f, dir * 14f, CohortBoltStyle.ScrapSlug, 0.88f);
                BattleEffects.Play("Bolt", Projectile.Center, 0.28f, 0.22f, 3);

                // Every 4th burst drops a crooked under-belly scrap bomb
                if (_salvoCount % 4 == 0)
                {
                    SpawnBolt(Projectile.Center + Vector2.UnitY * 10f, new Vector2(Projectile.velocity.X * 0.6f, 2.5f), CohortBoltStyle.ScrapBomb, 1.15f);
                }
            }
        }
        else
        {
            float spread = (idx - (total - 1) * 0.5f) * 44f;
            Vector2 patrol = owner.MountedCenter + new Vector2(spread, -92f + MathF.Sin(Age * 0.08f + idx) * 10f);
            HoverToward(patrol, 13f, 10f);
            AimAngle = owner.direction >= 0 ? 0f : MathHelper.Pi;
        }

        ApplySeparation(38f, 0.08f);
    }

    protected override void RunOrderAI(Player owner)
    {
        // Dive-Bombing Run: scream straight across the cursor altitude, carpeting bouncing scrap-bombs!
        float passDir = OrderIndex % 2 == 0 ? 1f : -1f;
        Vector2 flyTarget = OrderTarget + new Vector2(passDir * 240f, -110f);
        HoverToward(flyTarget, 19f, 7f);
        AimAngle = Projectile.velocity.LengthSquared() > 1f ? Projectile.velocity.ToRotation() : 0f;

        if (OrderTimer is 34 or 22 or 10)
        {
            Vector2 dropVel = new(Projectile.velocity.X * 0.45f, 3.2f);
            SpawnBolt(Projectile.Center + Vector2.UnitY * 10f, dropVel, CohortBoltStyle.ScrapBomb, 1.25f);
            BattleEffects.Play("Burst", Projectile.Center, 0.32f, 0.28f, 3);
        }
    }
}

// =============================================================================
// Unit 77: Vox-Wing Interceptor (Banking Markerlight Drone, 1.0 slot)
// =============================================================================
public sealed class CohortUnit77 : CohortUnitBase
{
    protected override int WeaponIndex => 7;
    protected override int BuffType => ModContent.BuffType<CohortBuff77>();
    protected override int DefaultOrderDuration => 32;

    private int _markedNpc = -1;

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 760f, requireLineOfSight: false);
        _markedNpc = targetIdx;

        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            float bankAng = Age * 0.075f + idx * (MathHelper.TwoPi / Math.Max(1, total));
            Vector2 flightSlot = target.Center + new Vector2(MathF.Cos(bankAng) * 210f, MathF.Sin(bankAng) * 115f - 65f);
            HoverToward(flightSlot, 16.5f, 9f);

            Vector2 toTarget = target.Center - Projectile.Center;
            AimAngle = toTarget.ToRotation();

            if (FireTimer <= 0)
            {
                FireTimer = 22;
                Recoil = 0.6f;
                Vector2 dir = toTarget.SafeNormalize(Vector2.UnitX);
                Vector2 perp = new(-dir.Y, dir.X);
                SpawnBolt(Projectile.Center + dir * 14f + perp * 4f, dir * 17.5f, CohortBoltStyle.IonBolt, 0.65f);
                SpawnBolt(Projectile.Center + dir * 14f - perp * 4f, dir * 17.5f, CohortBoltStyle.IonBolt, 0.65f);
                BattleEffects.Play("Las", Projectile.Center, 0.28f, 0.32f, 3);
            }
        }
        else
        {
            float wingX = (idx - (total - 1) * 0.5f) * 42f;
            Vector2 formation = owner.MountedCenter + new Vector2(-owner.direction * 46f + wingX, -66f - MathF.Abs(wingX) * 0.25f);
            HoverToward(formation, 15f, 8f);
            AimAngle = Projectile.velocity.LengthSquared() > 4f ? Projectile.velocity.ToRotation() : (owner.direction >= 0 ? 0f : MathHelper.Pi);
        }

        ApplySeparation(36f, 0.08f);
    }

    protected override void RunOrderAI(Player owner)
    {
        // Guided Seeker Salvo: bank sharply and fire twin curving homing seeker micro-missiles!
        Vector2 delta = OrderTarget - Projectile.Center;
        AimAngle = delta.ToRotation();
        Vector2 perp = new(-MathF.Sin(AimAngle), MathF.Cos(AimAngle));
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, perp * ((OrderIndex % 2 == 0 ? 1f : -1f) * 9f), 0.15f);

        if (OrderTimer is 24 or 14)
        {
            float side = OrderTimer == 24 ? 1f : -1f;
            Vector2 launchDir = delta.SafeNormalize(Vector2.UnitX).RotatedBy(side * 0.55f);
            SpawnBolt(Projectile.Center + launchDir * 10f, launchDir * 12.5f, CohortBoltStyle.SeekerMissile, 1.18f, OrderNpc);
            BattleEffects.Play("Missile", Projectile.Center, 0.42f, 0.12f, 4);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // Subtle crimson markerlight laser line when locking onto a target or during seeker salvo
        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            if (OrderTimer > 0)
            {
                ArsenalFx.PixelLine(Projectile.Center, OrderTarget, CohortArt.AccentFor(7) * (0.55f * flash), 2f);
            }
            else if ((uint)_markedNpc < Main.maxNPCs && Main.npc[_markedNpc].active && !BattleEffects.Reduced)
            {
                ArsenalFx.PixelLine(Projectile.Center, Main.npc[_markedNpc].Center, CohortArt.AccentFor(7) * (0.28f * flash), 2f);
            }
        }
        return base.PreDraw(ref lightColor);
    }
}

// =============================================================================
// Unit 78: Arc-Coil Tesla Spire (Ground Chain-Lightning Sentry)
// =============================================================================
public sealed class CohortUnit78 : CohortUnitBase
{
    protected override int WeaponIndex => 8;
    protected override int BuffType => ModContent.BuffType<CohortBuff78>();
    protected override bool IsSentry => true;
    protected override int DefaultOrderDuration => 28;

    private const float TetherRange = 520f;

    protected override void ConfigureUnit()
    {
        Projectile.width = 26;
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
        Vector2 crown = Projectile.Center - Vector2.UnitY * 16f;
        int first = CohortTargeting.FindTarget(owner, Projectile, 560f, requireLineOfSight: false);
        if (first >= 0 && FireTimer <= 0)
        {
            FireTimer = 34;
            NPC n1 = Main.npc[first];
            SpawnBeam(crown, n1.Center, CohortBeamStyle.ChainLightning, 1.0f);
            BattleEffects.Play("Overload", crown, 0.34f, 0.34f, 3);

            // Chain arc up to 2 additional nearby foes!
            int second = FindChainJump(n1.Center, first, -1, 240f);
            if (second >= 0)
            {
                NPC n2 = Main.npc[second];
                SpawnBeam(n1.Center, n2.Center, CohortBeamStyle.ChainLightning, 0.78f);

                int third = FindChainJump(n2.Center, first, second, 220f);
                if (third >= 0)
                    SpawnBeam(n2.Center, Main.npc[third].Center, CohortBeamStyle.ChainLightning, 0.62f);
            }
        }
    }

    protected override void RunOrderAI(Player owner)
    {
        // Supercharge Chain Discharge: blast cursor zone + energize every sibling spire-to-spire tether!
        SettleOnGround();
        Vector2 crown = Projectile.Center - Vector2.UnitY * 16f;

        if (OrderTimer == 18)
        {
            if (Vector2.DistanceSquared(crown, OrderTarget) <= 780f * 780f)
            {
                SpawnBeam(crown, OrderTarget, CohortBeamStyle.ChainLightning, 1.48f);
            }

            // Ignite every sibling spire tether (whoAmI < sibling.whoAmI so each link fires once)
            foreach (Projectile other in Main.ActiveProjectiles)
            {
                if (other.owner != Projectile.owner || other.type != Projectile.type || other.whoAmI <= Projectile.whoAmI)
                    continue;
                Vector2 otherCrown = other.Center - Vector2.UnitY * 16f;
                if (Vector2.DistanceSquared(crown, otherCrown) <= TetherRange * TetherRange)
                {
                    SpawnBeam(crown, otherCrown, CohortBeamStyle.ChainLightning, 1.35f);
                }
            }
        }
    }

    private int FindChainJump(Vector2 from, int ex1, int ex2, float range)
    {
        int best = -1;
        float bestSq = range * range;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == ex1 || npc.whoAmI == ex2 || !CohortTargeting.IsValidEnemy(npc, Projectile))
                continue;
            float dSq = Vector2.DistanceSquared(from, npc.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = npc.whoAmI;
            }
        }
        return best;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // Crackling voltaic tether line between nearby sibling Tesla Spires
        if (!Main.dedServ)
        {
            Vector2 crown = Projectile.Center - Vector2.UnitY * 16f;
            float flash = BattleEffects.Flash;
            foreach (Projectile other in Main.ActiveProjectiles)
            {
                if (other.owner != Projectile.owner || other.type != Projectile.type || other.whoAmI <= Projectile.whoAmI)
                    continue;
                Vector2 otherCrown = other.Center - Vector2.UnitY * 16f;
                if (Vector2.DistanceSquared(crown, otherCrown) <= TetherRange * TetherRange)
                {
                    int seed = (int)(Main.GameUpdateCount / 5) + Projectile.whoAmI * 13 + other.whoAmI * 7;
                    ArsenalFx.JaggedBolt(crown, otherCrown, CohortArt.AccentFor(8), Color.White, OrderTimer > 0 ? 4f : 2f, 7f, seed, BattleEffects.Reduced ? 3 : 6, (OrderTimer > 0 ? 0.9f : 0.42f) * flash);
                }
            }
        }
        return base.PreDraw(ref lightColor);
    }
}

// =============================================================================
// Unit 79: Warp-Glass Familiar (Teleporting Prism Minion, 1.0 slot)
// =============================================================================
public sealed class CohortUnit79 : CohortUnitBase
{
    protected override int WeaponIndex => 9;
    protected override int BuffType => ModContent.BuffType<CohortBuff79>();
    protected override int DefaultOrderDuration => 28;

    private int _blinkTimer;

    protected override void OnOrderStarted()
    {
        // Kaleidoscope Blink: teleport instantaneously into a symmetrical prism halo around OrderTarget!
        float ang = OrderIndex * (MathHelper.TwoPi / Math.Max(1, OrderTotal));
        Vector2 haloSpot = OrderTarget + ang.ToRotationVector2() * 175f;
        if (!Main.dedServ)
            BattleEffects.Burst(Projectile.Center, CohortArt.PrimaryFor(9), 6, 3.2f);
        Projectile.Center = haloSpot;
        Projectile.velocity = Vector2.Zero;
        AimAngle = (OrderTarget - Projectile.Center).ToRotation();
        if (!Main.dedServ)
            BattleEffects.Burst(Projectile.Center, CohortArt.AccentFor(9), 8, 3.8f);
    }

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);
        if (_blinkTimer > 0) _blinkTimer--;

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 740f, requireLineOfSight: false);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 toTarget = target.Center - Projectile.Center;
            AimAngle = toTarget.ToRotation();

            // Crisp geometric short-hop teleport around target every ~1.2s
            if (_blinkTimer <= 0)
            {
                _blinkTimer = 72;
                float hopAng = (Age * 0.13f + idx * 2.1f) % MathHelper.TwoPi;
                Vector2 nextPos = target.Center + hopAng.ToRotationVector2() * 185f;
                if (!Main.dedServ)
                    BattleEffects.Burst(Projectile.Center, CohortArt.PrimaryFor(9), 5, 2.6f);
                Projectile.Center = nextPos;
                Projectile.velocity = Vector2.Zero;
                BattleEffects.Play("Blink", nextPos, 0.26f, 0.2f, 3);
            }
            else
            {
                Projectile.velocity *= 0.9f;
            }

            if (FireTimer <= 0)
            {
                FireTimer = 34;
                Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                for (int k = -1; k <= 1; k++)
                {
                    SpawnBolt(Projectile.Center + dir * 10f, dir.RotatedBy(k * 0.16f) * 13.5f, CohortBoltStyle.WarpShard, 0.56f, targetIdx);
                }
                BattleEffects.Play("Warp", Projectile.Center, 0.34f, 0.24f, 3);
            }
        }
        else
        {
            float ang = Age * 0.06f + idx * (MathHelper.TwoPi / Math.Max(1, total));
            Vector2 orbit = owner.MountedCenter + new Vector2(MathF.Cos(ang) * 66f, MathF.Sin(ang) * 44f - 24f);
            HoverToward(orbit, 14f, 9f);
        }

        ApplySeparation(30f, 0.08f);
    }

    protected override void RunOrderAI(Player owner)
    {
        // Kaleidoscope Crossfire Blink: hold prism halo, then fire intersecting cyan-violet refraction beams through center!
        Projectile.velocity *= 0.8f;
        Vector2 delta = OrderTarget - Projectile.Center;
        AimAngle = delta.ToRotation();

        if (OrderTimer == 14)
        {
            Vector2 dir = delta.SafeNormalize(Vector2.UnitX);
            Vector2 farSide = OrderTarget + dir * 175f;
            SpawnBeam(Projectile.Center, farSide, CohortBeamStyle.WarpPrismBeam, 1.52f);
            BattleEffects.Play("Rift", Projectile.Center, 0.44f, 0.14f, 3);
        }
    }
}

// =============================================================================
// Unit 80: Automaton Siege-Strider (Heavy 2.0-Slot Walking War-Automaton)
// =============================================================================
public sealed class CohortUnit80 : CohortUnitBase
{
    protected override int WeaponIndex => 10;
    protected override int BuffType => ModContent.BuffType<CohortBuff80>();
    protected override float SlotCost => 2f;
    protected override bool UsesContactDamage => true;
    protected override int DefaultOrderDuration => 40;

    private bool _jetMode;

    protected override void ConfigureUnit()
    {
        Projectile.width = 34;
        Projectile.height = 44;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 18;
        Projectile.localNPCHitCooldown = 18;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        // Step smoothly up 1-2 tile ledges while striding
        if (MathF.Abs(oldVelocity.X) > 0.5f && Projectile.velocity.Y >= -0.5f)
            Projectile.velocity.Y = -6.8f;
        return false;
    }

    protected override void RunNormalAI(Player owner)
    {
        TeleportIfStranded(owner, 1360f);
        CohortTargeting.GetUnitOrdinal(Projectile, out int idx, out int total);

        float distToOwner = Vector2.Distance(Projectile.Center, owner.Center);
        if (distToOwner > 480f) _jetMode = true;
        else if (distToOwner < 170f && !Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height)) _jetMode = false;

        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 760f, requireLineOfSight: false);

        if (_jetMode)
        {
            Projectile.tileCollide = false;
            Vector2 catchUp = owner.MountedCenter + new Vector2(-owner.direction * (56f + idx * 38f), -34f);
            HoverToward(catchUp, 15.5f, 8f);
            AimAngle = Projectile.velocity.X >= 0f ? 0f : MathHelper.Pi;
            return;
        }

        Projectile.tileCollide = true;
        Projectile.velocity.Y = MathF.Min(12f, Projectile.velocity.Y + 0.42f);

        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 delta = target.Center - Projectile.Center;
            AimAngle = delta.ToRotation();

            // Stride aggressively to ideal heavy-support range (~160px)
            float desiredDirX = MathF.Abs(delta.X) > 150f ? MathF.Sign(delta.X) : 0f;
            Projectile.velocity.X = MathHelper.Lerp(Projectile.velocity.X, desiredDirX * 5.6f, 0.14f);

            // Jet-hop if target is significantly above strider
            if (delta.Y < -110f && Projectile.velocity.Y == 0f)
                Projectile.velocity.Y = -9.5f;

            if (FireTimer <= 0)
            {
                FireTimer = 14;
                Recoil = 1f;
                Vector2 dir = delta.SafeNormalize(Vector2.UnitX).RotatedBy(Main.rand.NextFloat(-0.04f, 0.04f));
                Vector2 muzzle = Projectile.Center + dir * 24f;
                SpawnBolt(muzzle, dir * 17.5f, CohortBoltStyle.RotaryRound, 0.68f);
                BattleEffects.Play("Bolt", muzzle, 0.36f, -0.16f, 3);
            }
        }
        else
        {
            float slotX = -owner.direction * (58f + idx * 44f);
            float dx = (owner.Center.X + slotX) - Projectile.Center.X;
            if (MathF.Abs(dx) > 22f)
                Projectile.velocity.X = MathHelper.Lerp(Projectile.velocity.X, Math.Clamp(dx * 0.08f, -6.2f, 6.2f), 0.16f);
            else
                Projectile.velocity.X *= 0.8f;

            AimAngle = owner.direction >= 0 ? 0f : MathHelper.Pi;
        }
    }

    protected override void RunOrderAI(Player owner)
    {
        // Siege Barrage Protocol: brace chassis, unleash dual shoulder siege-rockets + blazing rotary overdrive beam!
        Projectile.tileCollide = !Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height);
        Projectile.velocity.X *= 0.65f;
        if (Projectile.tileCollide)
            Projectile.velocity.Y = MathF.Min(12f, Projectile.velocity.Y + 0.42f);
        else
            Projectile.velocity.Y *= 0.8f;

        Vector2 delta = OrderTarget - Projectile.Center;
        Vector2 dir = delta.SafeNormalize(Vector2.UnitX);
        AimAngle = dir.ToRotation();

        if (OrderTimer is 32 or 24)
        {
            // Shoulder-mounted armor-piercing siege rockets
            Vector2 rack = Projectile.Center + new Vector2(-MathF.Sign(dir.X) * 8f, -18f);
            Vector2 launch = new Vector2(dir.X * 6f, -9.5f);
            SpawnBolt(rack, launch, CohortBoltStyle.SiegeRocket, 1.15f, OrderNpc);
            BattleEffects.Play("Missile", rack, 0.48f, -0.14f, 4);
        }

        if (OrderTimer is 20 or 10)
        {
            Recoil = 1f;
            Vector2 muzzle = Projectile.Center + dir * 24f;
            Vector2 end = Targeting.End(muzzle, dir, Math.Clamp(delta.Length() + 180f, 360f, 740f));
            SpawnBeam(muzzle, end, CohortBeamStyle.SiegeOverdriveBeam, 1.12f);
            BattleEffects.Play("Overload", muzzle, 0.44f, -0.12f, 3);
        }
    }
}

// =============================================================================
// Unit 81: Aurelian Relay Monolith (Endgame Aerial Hovering Sentry)
// =============================================================================
public sealed class CohortUnit81 : CohortUnitBase
{
    protected override int WeaponIndex => 11;
    protected override int BuffType => ModContent.BuffType<CohortBuff81>();
    protected override bool IsSentry => true;
    protected override int DefaultOrderDuration => 36;

    protected override void ConfigureUnit()
    {
        Projectile.width = 28;
        Projectile.height = 44;
        Projectile.tileCollide = false;
    }

    protected override void RunNormalAI(Player owner)
    {
        Projectile.velocity *= 0.85f;
        Vector2 apex = Projectile.Center - Vector2.UnitY * 18f;
        int targetIdx = CohortTargeting.FindTarget(owner, Projectile, 860f, requireLineOfSight: false);
        if (targetIdx >= 0)
        {
            NPC target = Main.npc[targetIdx];
            Vector2 delta = target.Center - apex;
            AimAngle = delta.ToRotation();

            if (FireTimer <= 0)
            {
                FireTimer = 32;
                Recoil = 0.8f;
                Vector2 dir = delta.SafeNormalize(Vector2.UnitX);
                Vector2 end = target.Center + dir * 95f;
                SpawnBeam(apex, end, CohortBeamStyle.SolarLance, 1.1f);
                BattleEffects.Play("Strike", apex, 0.36f, 0.16f, 3);
            }
        }
    }

    protected override void RunOrderAI(Player owner)
    {
        // Orbital Triangulation Lance: project convergent gilded triangulation beam toward the strike zone
        // while the sky-lance locks and detonates (spawned centrally by SealWeapon81.OnOrderExecuted).
        Projectile.velocity *= 0.8f;
        Vector2 apex = Projectile.Center - Vector2.UnitY * 18f;
        AimAngle = (OrderTarget - apex).ToRotation();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!Main.dedServ && OrderTimer > 0)
        {
            Vector2 apex = Projectile.Center - Vector2.UnitY * 18f;
            float flash = BattleEffects.Flash;
            float fade = Math.Clamp(OrderTimer / 18f, 0.25f, 1f);
            ArsenalFx.PixelLine(apex, OrderTarget, CohortArt.PrimaryFor(11) * (0.7f * fade * flash), 4f);
            ArsenalFx.PixelLine(apex, OrderTarget, CohortArt.AccentFor(11) * (0.85f * fade * flash), 2f);
        }
        return base.PreDraw(ref lightColor);
    }
}
