using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Transient per-player state for Module Cohort (SealWeapon70..81).
/// Tracks per-weapon alt-order cooldowns, local cast feedback, and FIFO minion spawn serials.
/// Never writes persistent save data; cleanly resets on death, respawn, and world entry.
/// </summary>
public sealed class CohortPlayer : ModPlayer
{
    public const int WeaponCount = 12;

    internal readonly int[] OrderCooldown = new int[WeaponCount];
    internal readonly int[] OrderMaxCooldown = new int[WeaponCount];
    internal int CastFlashTicks;
    internal int CastWeaponIndex = -1;
    internal int NeedSlotNoticeCooldown;
    internal int SpawnSerial;

    internal bool IsOrderReady(int index) =>
        (uint)index < WeaponCount && OrderCooldown[index] <= 0;

    internal void StartOrderCooldown(int index, int ticks)
    {
        if ((uint)index >= WeaponCount) return;
        OrderCooldown[index] = ticks;
        OrderMaxCooldown[index] = Math.Max(1, ticks);
        CastFlashTicks = 12;
        CastWeaponIndex = index;
    }

    internal void TriggerCastFlash(int index)
    {
        CastFlashTicks = 10;
        CastWeaponIndex = index;
    }

    internal void NotifyNeedSlots(float required)
    {
        if (Player.whoAmI != Main.myPlayer || NeedSlotNoticeCooldown > 0) return;
        NeedSlotNoticeCooldown = 45;
        Words.Tell(Player, "Ascension.Cohort.NeedSlots", new Color(250, 186, 86), (int)MathF.Ceiling(required));
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        for (int i = 0; i < WeaponCount; i++)
        {
            if (OrderCooldown[i] > 0)
                OrderCooldown[i]--;
        }

        if (CastFlashTicks > 0) CastFlashTicks--;
        if (NeedSlotNoticeCooldown > 0) NeedSlotNoticeCooldown--;
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        Array.Clear(OrderCooldown, 0, OrderCooldown.Length);
        Array.Clear(OrderMaxCooldown, 0, OrderMaxCooldown.Length);
        CastFlashTicks = 0;
        CastWeaponIndex = -1;
        NeedSlotNoticeCooldown = 0;
    }
}

/// <summary>
/// Shared targeting, terrain snapping, and slot utility helpers for Cohort minions, drones, and sentries.
/// Respects Terraria whip/minion attack targeting and Proving Ground practice filters.
/// </summary>
internal static class CohortTargeting
{
    internal static bool IsValidEnemy(NPC npc, Projectile attacker = null)
    {
        if (npc == null || !npc.active || npc.life <= 0)
            return false;
        if (npc.friendly || npc.townNPC || npc.immortal || npc.dontTakeDamage)
            return false;
        if (!npc.CanBeChasedBy(attacker))
            return false;
        if (DoctrineTargetFilter.IsProvingGroundNpc(npc))
            return false;
        return true;
    }

    /// <summary>
    /// Selects the best enemy for a summon unit.
    /// Honors owner.MinionAttackTargetNPC first, then picks nearest valid enemy within range.
    /// </summary>
    internal static int FindTarget(Player owner, Projectile unit, float maxRange, bool requireLineOfSight)
    {
        float rangeSq = maxRange * maxRange;

        if (owner != null && owner.HasMinionAttackTargetNPC)
        {
            int forcedIdx = owner.MinionAttackTargetNPC;
            if ((uint)forcedIdx < Main.maxNPCs)
            {
                NPC forced = Main.npc[forcedIdx];
                if (IsValidEnemy(forced, unit)
                    && Vector2.DistanceSquared(unit.Center, forced.Center) <= rangeSq * 1.44f
                    && (!requireLineOfSight || Collision.CanHitLine(unit.Center, 4, 4, forced.position, forced.width, forced.height)))
                {
                    return forcedIdx;
                }
            }
        }

        int best = -1;
        float bestDistSq = rangeSq;
        Vector2 origin = unit.Center;
        Vector2 ownerCenter = owner != null ? owner.Center : origin;
        float leashSq = (maxRange + 540f) * (maxRange + 540f);

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsValidEnemy(npc, unit))
                continue;

            float dSq = Vector2.DistanceSquared(origin, npc.Center);
            if (dSq >= bestDistSq)
                continue;
            if (Vector2.DistanceSquared(ownerCenter, npc.Center) > leashSq)
                continue;
            if (requireLineOfSight && !Collision.CanHitLine(origin, 4, 4, npc.position, npc.width, npc.height))
                continue;

            bestDistSq = dSq;
            best = npc.whoAmI;
        }

        return best;
    }

    internal static int FindHoveredEnemy(Vector2 cursor, float radius = 140f)
    {
        int best = -1;
        float bestDistSq = radius * radius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsValidEnemy(npc))
                continue;
            float dSq = Vector2.DistanceSquared(cursor, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc.whoAmI;
            }
        }
        return best;
    }

    internal static Vector2 ClampPoint(Player owner, Vector2 raw, float maxRange)
    {
        if (!float.IsFinite(raw.X) || !float.IsFinite(raw.Y))
            return owner.Center + Vector2.UnitX * owner.direction * 140f;

        Vector2 delta = raw - owner.Center;
        float lenSq = delta.LengthSquared();
        if (!float.IsFinite(lenSq) || lenSq < 1f)
            return owner.Center + Vector2.UnitX * owner.direction * 64f;

        if (lenSq > maxRange * maxRange)
            return owner.Center + Vector2.Normalize(delta) * maxRange;

        return raw;
    }

    /// <summary>
    /// Resolves a grounded deployment spot for ground sentries by probing downward from the clamped cursor.
    /// Falls back cleanly to a clear point near the player's feet if no floor is found.
    /// </summary>
    internal static Vector2 ResolveGroundSpot(Player owner, Vector2 rawCursor, float maxRange, int halfWidth, int halfHeight)
    {
        Vector2 desired = ClampPoint(owner, rawCursor, maxRange);
        if (!Collision.CanHitLine(owner.Center, 4, 4, desired, 4, 4))
            desired = owner.Center + (desired - owner.Center).SafeNormalize(Vector2.UnitX * owner.direction) * 72f;

        // If cursor is inside solid tiles, nudge upward slightly to exit the ceiling/floor.
        Vector2 probe = desired;
        for (int up = 0; up < 6; up++)
        {
            if (!Collision.SolidCollision(probe - new Vector2(halfWidth, halfHeight), halfWidth * 2, halfHeight * 2))
                break;
            probe.Y -= 16f;
        }

        // Drop down in 8px increments until resting on solid ground or platform.
        for (int step = 0; step < 36; step++)
        {
            Vector2 feet = probe + new Vector2(0f, halfHeight + 4f);
            int tx = Math.Clamp((int)(feet.X / 16f), 1, Main.maxTilesX - 2);
            int ty = Math.Clamp((int)(feet.Y / 16f), 1, Main.maxTilesY - 2);
            Tile tile = Framing.GetTileSafely(tx, ty);
            if (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
            {
                return new Vector2(probe.X, ty * 16f - halfHeight);
            }
            probe.Y += 8f;
        }

        return new Vector2(owner.Center.X + owner.direction * 32f, owner.Bottom.Y - halfHeight);
    }

    /// <summary>
    /// Resolves an open-air deployment spot for floating minions or aerial sentries.
    /// </summary>
    internal static Vector2 ResolveAirSpot(Player owner, Vector2 rawCursor, float maxRange)
    {
        Vector2 desired = ClampPoint(owner, rawCursor, maxRange);
        if (Collision.SolidCollision(desired - new Vector2(12f, 12f), 24, 24))
            return owner.MountedCenter - Vector2.UnitY * 36f;
        return desired;
    }

    internal static int CountOwnedUnits(Player owner, int projectileType)
    {
        if (owner == null || !owner.active) return 0;
        return owner.ownedProjectileCounts[projectileType];
    }

    internal static void GetUnitOrdinal(Projectile self, out int index, out int total)
    {
        index = 0;
        total = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != self.owner || p.type != self.type)
                continue;
            if (p.whoAmI < self.whoAmI)
                index++;
            total++;
        }
        if (total < 1) total = 1;
    }

    /// <summary>
    /// Enforces Terraria's player.maxMinions cap strictly on left-click summons without letting
    /// right-click active orders sacrifice existing minions.
    /// </summary>
    internal static bool EnsureMinionSlotSpace(Player owner, float neededSlots)
    {
        if (owner.maxMinions + 0.001f < neededSlots)
            return false;

        float used = 0f;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == owner.whoAmI && p.minion && p.minionSlots > 0f)
                used += p.minionSlots;
        }

        int safety = 0;
        while (used + neededSlots > owner.maxMinions + 0.001f && safety++ < 32)
        {
            Projectile victim = null;
            int bestPriority = int.MaxValue;

            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != owner.whoAmI || !p.minion || p.minionSlots <= 0f)
                    continue;
                if (!ProjectileID.Sets.MinionSacrificable[p.type])
                    continue;

                // Prefer oldest Cohort unit by monotonic serial, else oldest projectile slot.
                int prio = p.ModProjectile is CohortUnitBase cu && cu.SpawnSerial > 0
                    ? cu.SpawnSerial
                    : 1_000_000 + p.whoAmI;
                if (prio < bestPriority)
                {
                    bestPriority = prio;
                    victim = p;
                }
            }

            if (victim == null)
                return false;

            used -= victim.minionSlots;
            victim.Kill();
        }

        return used + neededSlots <= owner.maxMinions + 0.001f;
    }
}

/// <summary>
/// Renders a distinct held command relay/staff silhouette while using SealWeapon70..81,
/// plus a compact local-only unit-count & alt-order readiness indicator above the player.
/// </summary>
public sealed class CohortHeldLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.frozen || p.stoned) return false;
        return p.HeldItem?.ModItem is CohortWeapon;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not CohortWeapon weapon)
            return;

        int idx = weapon.WeaponIndex;
        var state = p.GetModPlayer<CohortPlayer>();
        Color accent = CohortArt.AccentFor(idx);
        Color body = CohortArt.PrimaryFor(idx);

        // 1. Local-only compact tactical readout above player head when units are active
        if (p.whoAmI == Main.myPlayer)
        {
            int activeCount = p.ownedProjectileCounts[weapon.UnitProjectileType];
            if (activeCount > 0)
            {
                int cd = state.OrderCooldown[idx];
                int maxCd = Math.Max(1, state.OrderMaxCooldown[idx]);
                Vector2 anchor = ArsenalFx.Snap2(p.MountedCenter - Vector2.UnitY * (p.gravDir * 36f));

                int shown = Math.Min(activeCount, 6);
                float span = (shown - 1) * 8f;
                for (int i = 0; i < shown; i++)
                {
                    Vector2 pip = anchor + new Vector2(-span * 0.5f + i * 8f, -6f * p.gravDir);
                    AddBox(drawInfo.DrawDataCache, pip, 6f, 6f, CohortArt.Ink);
                    AddBox(drawInfo.DrawDataCache, pip, 2f, 2f, cd <= 0 ? accent : body);
                }

                // Compact order readiness bar
                float ratio = cd <= 0 ? 1f : 1f - cd / (float)maxCd;
                float halfW = 14f;
                AddSeg(drawInfo.DrawDataCache, anchor - Vector2.UnitX * (halfW + 2f), anchor + Vector2.UnitX * (halfW + 2f), CohortArt.Ink, 6f);
                AddSeg(drawInfo.DrawDataCache, anchor - Vector2.UnitX * halfW, anchor + Vector2.UnitX * halfW, new Color(30, 32, 42), 2f);
                float fill = halfW * 2f * Math.Clamp(ratio, 0f, 1f);
                if (fill >= 2f)
                {
                    Color barCol = cd <= 0 ? accent : Color.Lerp(body, accent, 0.35f);
                    AddSeg(drawInfo.DrawDataCache, anchor - Vector2.UnitX * halfW, anchor - Vector2.UnitX * halfW + Vector2.UnitX * fill, barCol, 2f);
                }
            }
        }

        // 2. Held command baton / relay visual during cast animation
        if (p.itemAnimation <= 0 && state.CastFlashTicks <= 0)
            return;

        Vector2 hand = p.RotatedRelativePoint(p.MountedCenter);
        float aim = p.itemAnimation > 0
            ? p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f)
            : (p.direction >= 0 ? -0.45f : MathHelper.Pi + 0.45f);
        Vector2 dir = aim.ToRotationVector2();
        Vector2 tipPt = hand + dir * 32f;
        Vector2 hold = hand + dir * 19f;
        Color lit = Lighting.GetColor(hold.ToTileCoordinates());
        ArmorySprites.AtCenter(drawInfo.DrawDataCache, idx + 70, hold, 0f, false,
            Color.Lerp(lit, Color.White, .2f), .61f);
        if (state.CastFlashTicks > 0 && state.CastWeaponIndex == idx)
        {
            float pulse = state.CastFlashTicks / 12f;
            float sz = 12f + (1f - pulse) * 14f;
            AddBox(drawInfo.DrawDataCache, tipPt, sz, 2f, accent * (pulse * BattleEffects.Flash));
            AddBox(drawInfo.DrawDataCache, tipPt, 2f, sz, accent * (pulse * BattleEffects.Flash));
        }
    }

    private static void AddBox(List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color)
    {
        if (color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, MathF.Round(w * 0.5f) * 2f), MathF.Max(2f, MathF.Round(h * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }

    private static void AddSeg(List<DrawData> cache, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0f || color.A == 0) return;
        cache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            ArsenalFx.Snap2(from) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f)),
            SpriteEffects.None,
            0
        ));
    }
}
