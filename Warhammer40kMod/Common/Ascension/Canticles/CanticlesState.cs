using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// Canticles Module — Buffs, Transient Player State, and Shared MP-Safe Helpers
// =============================================================================

public sealed class CanticlesVitalityBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = false;
        Main.debuff[Type] = false;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.lifeRegen += 4;
        player.manaRegenBonus += 8;
    }
}

public sealed class CanticlesAegisBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = false;
        Main.debuff[Type] = false;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense += 8;
        player.manaRegenBonus += 12;
        player.endurance += 0.05f;
    }
}

public sealed class CanticlesChoirBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = false;
        Main.debuff[Type] = false;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetDamage(DamageClass.Magic) += 0.12f;
        player.moveSpeed += 0.18f;
        player.manaRegenBonus += 14;
    }
}

/// <summary>
/// Transient per-player tuning, cadence, cooldown, and anti-stacking budget state for SealWeapon58..69.
/// Never writes to player save data; resets cleanly on death, respawn, and world entry.
/// </summary>
public sealed class CanticlesPlayer : ModPlayer
{
    // Global monotonic serial counters for deterministic FIFO anchor/sigil caps
    internal int NodeSerial;
    internal int ShotSerial;

    // Visual cast flash & held-item pulse
    internal int CastFlashTicks;
    internal int AltCooldown;

    // 58: Astrolabe of Omen — Bearing mode (0 = Narrow Lance, 1 = Tri-Arc Fan) + Prescience empowered shots
    internal int AstrolabeMode;
    internal int AstrolabePrescienceShots;

    // 59: Ember-Censer of Ignis — Thermal updraft cooldown
    internal int ThermalVaultCooldown;

    // 60: Grav-Fork of Telekinesis — Polarity (0 = Repulse, 1 = Vortex)
    internal int GravPolarity;

    // 61: Vena-Chalice of Biomancy — Bio charges (0..6) & balanced heal siphon cooldown
    internal int BioCharges;
    internal int BioSiphonCooldown;

    // 62: Choir-Bell of Telepathy — Harmonic (0 = Dirge, 1 = Paean)
    internal int BellHarmonic;

    // 63: Hex-Grimoire of the Rift — Active Rune (0 = Fang, 1 = Chain, 2 = Crown) + Lock flag
    internal int GrimoireRune;
    internal bool GrimoireLocked;

    // 64: Sandglass of Echoed Seconds — Shot parity counter + Rewind cooldown
    internal int ChronoShotParity;
    internal int ChronoRewindCooldown;

    // 65: Abjuration Crook of Null — Ward deploy cooldown
    internal int WardCooldown;

    // 66: Fulmination Rod of Tempest — Grid overcharge cooldown
    internal int PylonOverchargeCooldown;

    // 67: Aether-Loom Spindle — Loom-step zip cooldown
    internal int LoomZipCooldown;

    // 68: Sanguine Canticle Athame — Stance (0 = Frenzy, 1 = Reaper), orbiting Verse stacks (0..4)
    internal int SanguineStance;
    internal int SanguineVerses;
    internal int SanguineVerseDecay;

    // 69: Empyrean Choir-Reliquary — Movement (0 = Radiance, 1 = Tempest, 2 = Requiem)
    internal int EmpyreanMovement;

    // Owner-local per-shot anti-stacking damage budget (mirrors VigilPrism MP-safe pattern)
    private readonly int[] _shotStamp = new int[Main.maxNPCs + 1];
    private readonly float[] _shotUsed = new float[Main.maxNPCs + 1];

    internal int NextSerial() => ++NodeSerial;
    internal int NextShotId() => ++ShotSerial;

    internal void AddBioCharge(int amount = 1)
    {
        BioCharges = Math.Clamp(BioCharges + amount, 0, 6);
    }

    internal void AddSanguineVerse()
    {
        SanguineVerses = Math.Clamp(SanguineVerses + 1, 0, 4);
        SanguineVerseDecay = 360;
    }

    internal float GetShotRemaining(int shotId, int npcIndex, float cap)
    {
        if (shotId <= 0 || npcIndex < 0 || npcIndex >= _shotStamp.Length)
            return cap;
        float used = _shotStamp[npcIndex] == shotId ? _shotUsed[npcIndex] : 0f;
        return MathF.Max(0f, cap - used);
    }

    internal void RecordShotUsage(int shotId, int npcIndex, float amount)
    {
        if (shotId <= 0 || amount <= 0f || npcIndex < 0 || npcIndex >= _shotStamp.Length)
            return;
        if (_shotStamp[npcIndex] != shotId)
        {
            _shotStamp[npcIndex] = shotId;
            _shotUsed[npcIndex] = amount;
        }
        else
        {
            _shotUsed[npcIndex] += amount;
        }
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        if (CastFlashTicks > 0) CastFlashTicks--;
        if (AltCooldown > 0) AltCooldown--;
        if (ThermalVaultCooldown > 0) ThermalVaultCooldown--;
        if (BioSiphonCooldown > 0) BioSiphonCooldown--;
        if (ChronoRewindCooldown > 0) ChronoRewindCooldown--;
        if (WardCooldown > 0) WardCooldown--;
        if (PylonOverchargeCooldown > 0) PylonOverchargeCooldown--;
        if (LoomZipCooldown > 0) LoomZipCooldown--;

        if (SanguineVerses > 0)
        {
            if (Player.HeldItem?.ModItem is not SealWeapon68)
            {
                if (SanguineVerseDecay > 90) SanguineVerseDecay = 90;
            }

            if (SanguineVerseDecay > 0)
                SanguineVerseDecay--;
            else
            {
                SanguineVerses--;
                SanguineVerseDecay = SanguineVerses > 0 ? 180 : 0;
            }
        }
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        CastFlashTicks = 0;
        AltCooldown = 0;
        AstrolabePrescienceShots = 0;
        ThermalVaultCooldown = 0;
        BioCharges = 0;
        BioSiphonCooldown = 0;
        ChronoRewindCooldown = 0;
        WardCooldown = 0;
        PylonOverchargeCooldown = 0;
        LoomZipCooldown = 0;
        SanguineVerses = 0;
        SanguineVerseDecay = 0;
        Array.Clear(_shotStamp, 0, _shotStamp.Length);
        Array.Clear(_shotUsed, 0, _shotUsed.Length);
    }
}

/// <summary>
/// Shared targeting, anchor placement, FIFO cap, safe repositioning, and practice-filter helpers.
/// </summary>
internal static class CanticlesHelpers
{
    /// <summary>
    /// True if an NPC is a legitimate combat target for healing, mana-refund, or charge generation
    /// (excludes Target Dummies, statues, critters, town NPCs, and Proving Ground trial dummies).
    /// </summary>
    internal static bool CanGrantResource(NPC target, Player owner)
    {
        if (target == null || target.SpawnedFromStatue) return false;
        return DoctrineTargetFilter.CanAffectNpc(target, owner, allowDead: true);
    }

    /// <summary>
    /// Resolves an unobstructed open-air anchor spot along player -> cursor, pulled slightly off solid walls.
    /// </summary>
    internal static bool TryResolveOpenSpot(Player player, Vector2 cursor, float minRange, float maxRange, out Vector2 spot)
    {
        Vector2 origin = player.MountedCenter;
        if (!float.IsFinite(cursor.X) || !float.IsFinite(cursor.Y))
        {
            spot = origin;
            return false;
        }

        Vector2 delta = cursor - origin;
        float dist = delta.Length();
        if (dist < minRange)
        {
            spot = origin;
            return false;
        }

        Vector2 dir = delta / dist;
        float clamped = MathF.Min(dist, maxRange);
        Vector2 clipped = Targeting.End(origin, dir, clamped);
        if (origin.Distance(clipped) < minRange * 0.75f)
        {
            spot = origin;
            return false;
        }

        spot = clipped;
        if (Collision.SolidCollision(spot - new Vector2(8f, 8f), 16, 16))
            spot -= dir * 14f;

        if (origin.Distance(spot) < minRange * 0.6f || Collision.SolidCollision(spot - new Vector2(6f, 6f), 12, 12))
            return false;

        return true;
    }

    /// <summary>
    /// Validates that a player center coordinate is inside world bounds and free of solid tiles/lava.
    /// </summary>
    internal static bool IsSafePlayerCenter(Player player, Vector2 center)
    {
        if (player == null || !float.IsFinite(center.X) || !float.IsFinite(center.Y))
            return false;

        Vector2 topLeft = center - player.Size * 0.5f;
        int tx0 = (int)(topLeft.X / 16f);
        int ty0 = (int)(topLeft.Y / 16f);
        int tx1 = (int)((topLeft.X + player.width) / 16f);
        int ty1 = (int)((topLeft.Y + player.height) / 16f);
        if (!WorldGen.InWorld(tx0, ty0, 12) || !WorldGen.InWorld(tx1, ty1, 12))
            return false;
        if (Collision.SolidCollision(topLeft, player.width, player.height))
            return false;
        if (!player.lavaImmune && Collision.LavaCollision(topLeft, player.width, player.height))
            return false;
        return true;
    }

    /// <summary>
    /// Searches a small vertical/radial neighborhood around a desired destination for a safe open player box.
    /// </summary>
    internal static bool TryFindSafePlayerCenter(Player player, Vector2 desired, out Vector2 safeCenter)
    {
        if (IsSafePlayerCenter(player, desired))
        {
            safeCenter = desired;
            return true;
        }

        // Probe slightly upward/sideways so pins embedded on floors or walls still give clean zip landing spots
        ReadOnlySpan<Vector2> offsets =
        [
            new(0f, -24f), new(0f, -44f), new(-24f, -20f), new(24f, -20f),
            new(-32f, 0f), new(32f, 0f), new(0f, 24f)
        ];

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 probe = desired + offsets[i];
            if (IsSafePlayerCenter(player, probe))
            {
                safeCenter = probe;
                return true;
            }
        }

        safeCenter = player.Center;
        return false;
    }

    /// <summary>
    /// MP-safe local player blink/reposition with fall-damage reset and brief evade grace.
    /// Must only be invoked on the owning player (player.whoAmI == Main.myPlayer).
    /// </summary>
    internal static bool SafeTeleportPlayer(Player player, Vector2 destinationCenter, int immuneTicks, Vector2 exitVelocity)
    {
        if (player == null || player.whoAmI != Main.myPlayer)
            return false;
        if (!TryFindSafePlayerCenter(player, destinationCenter, out Vector2 safe))
            return false;

        player.Teleport(safe - player.Size * 0.5f, TeleportationStyleID.DebugTeleport);
        player.velocity = exitVelocity;
        player.fallStart = (int)(player.position.Y / 16f);
        if (immuneTicks > 0)
            player.SetImmuneTimeForAllTypes(immuneTicks);

        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);

        return true;
    }

    /// <summary>
    /// MP-safe local directional kinetic/thermal impulse launch.
    /// </summary>
    internal static void ApplyVaultImpulse(Player player, Vector2 velocity, int immuneTicks = 0)
    {
        if (player == null || player.whoAmI != Main.myPlayer)
            return;

        player.velocity = velocity;
        player.fallStart = (int)(player.position.Y / 16f);
        if (immuneTicks > 0)
            player.SetImmuneTimeForAllTypes(immuneTicks);

        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
    }

    internal static int CountOwned(Player player, int projType)
    {
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == projType)
                count++;
        }
        return count;
    }

    internal static List<Projectile> CollectOwnedSorted(Player player, int projType, int serialAiIndex = 0)
    {
        List<Projectile> list = new(8);
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == projType)
                list.Add(p);
        }
        list.Sort((a, b) => a.ai[serialAiIndex].CompareTo(b.ai[serialAiIndex]));
        return list;
    }

    internal static void EnforceCap(Player player, int projType, int maxRemaining, int serialAiIndex = 0)
    {
        List<Projectile> list = CollectOwnedSorted(player, projType, serialAiIndex);
        while (list.Count > maxRemaining)
        {
            Projectile oldest = list[0];
            list.RemoveAt(0);
            oldest.Kill();
        }
    }

    internal static Projectile FindClosestOwned(Player player, int projType, Vector2 point, float maxRadius)
    {
        Projectile best = null;
        float bestSq = maxRadius * maxRadius;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != projType) continue;
            float dSq = p.Center.DistanceSQ(point);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = p;
            }
        }
        return best;
    }

    internal static int FindBestEnemy(Vector2 origin, float maxRange, bool requireLoS = true, int excludeNpc = -1)
    {
        int bestNpc = -1;
        float bestDistSq = maxRange * maxRange;
        int bestDummy = -1;
        float bestDummySq = maxRange * maxRange;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.whoAmI == excludeNpc) continue;
            bool isDummy = n.type == NPCID.TargetDummy && !n.friendly;
            if (!isDummy && (!n.CanBeChasedBy() || n.friendly || n.immortal)) continue;

            float dSq = origin.DistanceSQ(n.Center);
            if (dSq >= (isDummy ? bestDummySq : bestDistSq) || dSq < 64f) continue;
            if (requireLoS && !Collision.CanHitLine(origin, 2, 2, n.position, n.width, n.height)) continue;

            if (isDummy)
            {
                bestDummySq = dSq;
                bestDummy = n.whoAmI;
            }
            else
            {
                bestDistSq = dSq;
                bestNpc = n.whoAmI;
            }
        }

        return bestNpc >= 0 ? bestNpc : bestDummy;
    }

    internal static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.001f) return point.Distance(a);
        float t = Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
        return point.Distance(a + ab * t);
    }

    internal static Vector2 SafeMuzzle(Player player, Vector2 aimDir, float offset = 34f)
    {
        Vector2 muzzle = player.MountedCenter + aimDir * offset;
        if (!Collision.CanHitLine(player.MountedCenter, 2, 2, muzzle, 2, 2))
            muzzle = player.MountedCenter + aimDir * 10f;
        return muzzle;
    }

    /// <summary>
    /// Spawns a friendly CanticlesSigilBurstProj with optional anti-stacking budget metadata.
    /// Owner-only guard ensures strict MP damage semantics.
    /// </summary>
    internal static int SpawnBurst(
        IEntitySource source, Player owner, Vector2 center, int damage, float knockback,
        int style, float radius, int delayTicks = 0, int shotId = 0, float mult = 1f, float cap = 2.0f)
    {
        if (owner == null || owner.whoAmI != Main.myPlayer)
            return -1;

        int idx = Projectile.NewProjectile(
            source,
            center,
            Vector2.Zero,
            ModContent.ProjectileType<CanticlesSigilBurstProj>(),
            Math.Max(1, damage),
            knockback,
            owner.whoAmI,
            style,
            radius,
            delayTicks
        );

        if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is CanticlesSigilBurstProj burst)
        {
            burst.ShotId = shotId;
            burst.HitMult = mult;
            burst.ShotCap = cap;
        }
        return idx;
    }

    /// <summary>
    /// Spawns a friendly hitscan/ray CanticlesArcBeamProj synced via standard Projectile.ai[0..2].
    /// </summary>
    internal static int SpawnRay(
        IEntitySource source, Player owner, Vector2 start, Vector2 end, int damage, float knockback,
        int style, int delayTicks = 0, int shotId = 0, float mult = 1f, float cap = 2.0f)
    {
        if (owner == null || owner.whoAmI != Main.myPlayer)
            return -1;

        Vector2 delta = end - start;
        float len = MathF.Max(12f, delta.Length());
        Vector2 dir = delta / len;

        int idx = Projectile.NewProjectile(
            source,
            start,
            dir,
            ModContent.ProjectileType<CanticlesArcBeamProj>(),
            Math.Max(1, damage),
            knockback,
            owner.whoAmI,
            len,
            style,
            delayTicks
        );

        if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is CanticlesArcBeamProj ray)
        {
            ray.ShotId = shotId;
            ray.HitMult = mult;
            ray.ShotCap = cap;
        }
        return idx;
    }
}
