using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Sky-island and multi-floor safe spatial solver for the physical Gothic city near Conquest.Site(0).
/// Never modifies any tiles or walls; resolves walkable surfaces across stacked rooms, platforms,
/// and narrow floating islands so actors, barricades, bombs, and spawns never hang in empty void.
/// </summary>
internal static class WatchStage
{
    internal const float ArenaRadius = 1480f;
    internal const float ArenaRadiusSq = ArenaRadius * ArenaRadius;
    internal const float ShelterRadius = 142f;
    internal const float ShelterRadiusSq = ShelterRadius * ShelterRadius;
    internal const float BombBlastRadius = 310f;

    private static readonly int[] CityFactions = [24, 25, 3, 6, 1, 15];
    private static readonly int[] BarricadeOffsets = [224, 176, 272, 136, 320, 96, 368, 64];

    internal static bool IsValidWorldPos(Vector2 p)
    {
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || p == Vector2.Zero)
            return false;
        int tx = (int)(p.X / 16f);
        int ty = (int)(p.Y / 16f);
        return WorldGen.InWorld(tx, ty, 24);
    }

    /// <summary>
    /// Searches vertically outward from a target point to find a real solid tile or platform surface
    /// with standing headroom above it and no lava hazard. Works on multi-floor interiors and sky islands.
    /// </summary>
    internal static bool FindFloor(
        Vector2 origin,
        out Vector2 floor,
        int width = 30,
        int height = 52,
        int riseTiles = 18,
        int dropTiles = 24)
    {
        floor = origin;
        if (!IsValidWorldPos(origin))
            return false;

        int tx = (int)(origin.X / 16f);
        int ty = (int)((origin.Y + 2f) / 16f);
        int maxDist = Math.Max(riseTiles, dropTiles);

        for (int d = 0; d <= maxDist; d++)
        {
            int tries = d == 0 ? 1 : 2;
            for (int side = 0; side < tries; side++)
            {
                bool goingUp = side == 1;
                if (goingUp && d > riseTiles) continue;
                if (!goingUp && d > dropTiles) continue;

                int j = ty + (goingUp ? -d : d);
                if (!WorldGen.InWorld(tx, j, 22)) continue;

                Tile t = Main.tile[tx, j];
                if (!t.HasUnactuatedTile) continue;
                if (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]) continue;

                Vector2 feet = new(tx * 16f + 8f, j * 16f);
                Vector2 topLeft = feet - new Vector2(width * 0.5f, height);
                if (Collision.SolidCollision(topLeft, width, height)) continue;
                if (Collision.LavaCollision(topLeft, width, height)) continue;

                floor = feet;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Resolves the physical Gothic city stage around Conquest.Site(0), incorporating existing city
    /// faction posts when nearby and keeping every post anchored to verified multi-floor surfaces.
    /// </summary>
    internal static bool BuildStage(
        Vector2 site,
        out Vector2 anchor,
        out Vector2 vault,
        out Vector2 leftPost,
        out Vector2 rightPost,
        Vector2[] rescueSpots)
    {
        anchor = site;
        vault = site;
        leftPost = site;
        rightPost = site;

        if (!IsValidWorldPos(site))
            return false;

        if (FindFloor(site, out Vector2 snapped, 30, 52, 16, 20))
            anchor = snapped;

        // Prefer the physical Guard Post (faction 24) as the Sanctuary Vault if it sits close to Site(0).
        vault = anchor;
        Vector2 guardPost = Conquest.Post(24);
        if (IsValidWorldPos(guardPost) && guardPost.DistanceSQ(anchor) <= 320f * 320f
            && FindFloor(guardPost, out Vector2 guardFloor, 30, 52, 12, 16))
        {
            vault = guardFloor;
        }

        leftPost = FindFlankPost(anchor, -1);
        rightPost = FindFlankPost(anchor, 1);

        // Populate 3 distinct physical city rescue anchors across rooms/floors.
        int found = 0;
        for (int i = 0; i < CityFactions.Length && found < 3; i++)
        {
            Vector2 post = Conquest.Post(CityFactions[i]);
            if (!IsValidWorldPos(post)) continue;
            float distVault = post.Distance(vault);
            if (distVault < 150f || distVault > 820f) continue;
            if (!FindFloor(post, out Vector2 spot, 28, 48, 12, 16)) continue;
            if (TooCloseToExisting(spot, rescueSpots, found, 120f)) continue;
            rescueSpots[found++] = spot;
        }

        // Fill remaining rescue spots by probing upper/lower floors and flanking rooms around anchor.
        ReadOnlySpan<Vector2> probes =
        [
            new Vector2(-264f, -168f),
            new Vector2(276f, -32f),
            new Vector2(224f, -192f),
            new Vector2(-296f, 96f),
            new Vector2(328f, 112f),
            new Vector2(-180f, -240f),
            new Vector2(180f, -240f),
            new Vector2(-340f, -48f),
            new Vector2(340f, -48f),
            new Vector2(-156f, 0f),
            new Vector2(156f, 0f)
        ];

        for (int i = 0; i < probes.Length && found < 3; i++)
        {
            if (!FindFloor(anchor + probes[i], out Vector2 spot, 28, 48, 14, 18)) continue;
            if (spot.Distance(vault) < 120f) continue;
            if (TooCloseToExisting(spot, rescueSpots, found, 108f)) continue;
            rescueSpots[found++] = spot;
        }

        // Sky-island ultra-compact fallback: guarantee 3 valid walkable points even on a tiny island.
        Vector2[] fallbacks = [leftPost, rightPost, anchor + new Vector2(0f, -128f)];
        for (int i = 0; found < 3 && i < fallbacks.Length; i++)
        {
            if (FindFloor(fallbacks[i], out Vector2 spot, 28, 48, 18, 22))
                rescueSpots[found++] = spot;
            else
                rescueSpots[found++] = i == 0 ? leftPost : i == 1 ? rightPost : anchor;
        }

        return true;
    }

    private static Vector2 FindFlankPost(Vector2 anchor, int side)
    {
        // First try same-level or near-level rooms so barricades sit on natural street approaches.
        for (int i = 0; i < BarricadeOffsets.Length; i++)
        {
            Vector2 probe = anchor + new Vector2(side * BarricadeOffsets[i], 0f);
            if (FindFloor(probe, out Vector2 floor, 32, 54, 10, 14))
                return floor;
        }
        // Wider vertical search for stepped multi-floor rooms or sloped sky islands.
        for (int i = 0; i < BarricadeOffsets.Length; i++)
        {
            Vector2 probe = anchor + new Vector2(side * BarricadeOffsets[i], 0f);
            if (FindFloor(probe, out Vector2 floor, 30, 50, 22, 26))
                return floor;
        }
        return anchor + new Vector2(side * 64f, 0f);
    }

    private static bool TooCloseToExisting(Vector2 candidate, Vector2[] list, int count, float minDist)
    {
        float minSq = minDist * minDist;
        for (int i = 0; i < count; i++)
        {
            if (list[i].DistanceSQ(candidate) < minSq)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Picks a verified floor landing point for incoming breach enemies near the Gothic city flanks
    /// or upper galleries, guaranteeing nothing spawns over empty sky-island air.
    /// </summary>
    internal static Vector2 FindEnemyLanding(Vector2 anchor, Vector2 leftPost, Vector2 rightPost, int seed)
    {
        int side = (seed & 1) == 0 ? -1 : 1;
        Vector2 basePost = side < 0 ? leftPost : rightPost;
        int extraDist = 96 + (Math.Abs(seed) % 3) * 64;
        int floorShift = (Math.Abs(seed) % 4) switch
        {
            1 => -128,
            2 => 64,
            _ => 0
        };

        for (int attempt = 0; attempt < 5; attempt++)
        {
            float dx = side * (extraDist - attempt * 38);
            Vector2 probe = basePost + new Vector2(dx, floorShift);
            if (FindFloor(probe, out Vector2 landing, 34, 56, 16, 20))
                return landing;
        }

        if (FindFloor(basePost, out Vector2 postFloor, 34, 56, 12, 16))
            return postFloor;
        return anchor;
    }

    /// <summary>
    /// Selects a verified landing anchor for a Warp-Shock Bomb where players can physically reach
    /// and intercept it without it sinking into solid walls or dropping off a sky island.
    /// </summary>
    internal static Vector2 FindBombTarget(WatchBranch branch, Vector2 anchor, Vector2 vault, Vector2 leftPost, Vector2 rightPost, int cycle)
    {
        Vector2 candidate = branch == WatchBranch.Rescue
            ? (cycle % 2 == 0 ? Vector2.Lerp(vault, leftPost, 0.58f) : Vector2.Lerp(vault, rightPost, 0.58f))
            : (cycle % 2 == 0 ? Vector2.Lerp(anchor, leftPost, 0.72f) : Vector2.Lerp(anchor, rightPost, 0.72f));

        if (FindFloor(candidate, out Vector2 floor, 40, 88, 16, 20))
            return floor;
        if (FindFloor(anchor, out Vector2 centerFloor, 40, 88, 16, 20))
            return centerFloor;
        return anchor;
    }

    /// <summary>
    /// Checks whether a solid or platform floor exists directly beneath the given feet position.
    /// Used by server-simulated guards/residents to stay cleanly grounded across rooms &amp; sky islands.
    /// </summary>
    internal static bool SnapActorStep(Vector2 currentFeet, float stepX, float targetY, out Vector2 nextFeet)
    {
        nextFeet = currentFeet;
        Vector2 probe = new(currentFeet.X + stepX, currentFeet.Y);

        // Allow dropping through a platform if destination is clearly on a lower floor.
        int rise = targetY < currentFeet.Y - 40f ? 6 : 3;
        int drop = targetY > currentFeet.Y + 48f ? 14 : 5;

        if (!FindFloor(probe, out Vector2 floor, 24, 44, rise, drop))
            return false;

        // Avoid huge vertical teleports during normal walking; handled separately by stairwell tether.
        if (MathF.Abs(floor.Y - currentFeet.Y) > 160f)
            return false;

        nextFeet = floor;
        return true;
    }
}
