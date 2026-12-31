using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Combat;

/// <summary>
/// Physical terrain for the six commanders (including their chapter and enhanced
/// variants), the matriarch and the four domain bosses. No projectile, minion,
/// vanilla NPC or other mod is affected. Distances are world pixels.
/// </summary>
public sealed class BossTerrain : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) =>
        entity.ModNPC is Commander or BroodheartMatriarch or BrassAvatar or
            OrchardColossus or RefractionAvatar or VelvetCantorNpc;

    // The movement envelope includes the armour and head. The damage rectangle
    // remains unchanged. In a passage that only fits the hitbox, keep that hard
    // minimum rather than relocating the actor for a purely decorative overlap.
    private readonly record struct Hull(Vector2 Offset, int Width, int Height)
    {
        internal bool Clear(Vector2 position)
        {
            Vector2 p = position + Offset;
            return p.X >= 16 && p.Y >= 16 && p.X + Width <= (Main.maxTilesX - 1) * 16 &&
                p.Y + Height <= (Main.maxTilesY - 1) * 16 &&
                !Collision.SolidCollision(p, Width, Height);
        }
    }

    private static Hull Body(NPC n) => new(Vector2.Zero, n.width, n.height);

    private static Hull Armour(NPC n)
    {
        // Horizontal radius, crown height and distance to feet relative to centre.
        // ChapterGaze enlarges the tyrant after spawning. Read the current scale.
        (int side, int top, int bottom) = n.ModNPC switch
        {
            Bloodthirster => (80, 72, 60),
            GreatUncleanOne => (74, 66, 56),
            LordOfChange => (82, 72, 57),
            KeeperOfSecrets => (66, 67, 57),
            NecronOverlord => (62, 65, 54),
            HiveTyrant => (88, 86, 67),
            BroodheartMatriarch => (82, 86, 80),
            BrassAvatar => (69, 98, 78),
            OrchardColossus => (96, 146, 100),
            RefractionAvatar => (76, 79, 73),
            VelvetCantorNpc => (80, 87, 78),
            _ => (0, 0, 0)
        };
        side = Math.Max((n.width + 1) / 2, (int)MathF.Ceiling(side * n.scale));
        top = Math.Max((n.height + 1) / 2, (int)MathF.Ceiling(top * n.scale));
        bottom = Math.Max((n.height + 1) / 2, (int)MathF.Ceiling(bottom * n.scale));
        return new(n.Size * 0.5f - new Vector2(side, top), side * 2, top + bottom);
    }

    public override void OnSpawn(NPC npc, IEntitySource source) => Recover(npc);

    // Spawn points are relative to players, not guaranteed empty. A player may
    // also place a block inside an existing boss. Only recover a genuinely
    // embedded hitbox. Normal movement can never invoke a search through a wall.
    private static void Recover(NPC n)
    {
        Hull body = Body(n);
        if (body.Clear(n.position)) return;
        Hull armour = Armour(n);
        Vector2 start = n.position;
        bool Try(int x, int y, Hull hull)
        {
            Vector2 dest = start + new Vector2(x, y) * 16f;
            if (!hull.Clear(dest)) return false;
            n.position = dest;
            n.velocity = Vector2.Zero;
            if (Main.netMode == NetmodeID.Server) n.netUpdate = true;
            return true;
        }

        // Nearest rings, preferring room overhead on a failed ground spawn.
        for (int radius = 1; radius <= 24; radius++)
        {
            if (Try(0, -radius, armour)) return;
            for (int x = -radius; x <= radius; x++)
                if (Try(x, -radius, body) || Try(x, radius, body)) return;
            for (int y = 1 - radius; y < radius; y++)
                if (Try(-radius, y, body) || Try(radius, y, body)) return;
        }
        n.velocity = Vector2.Zero;
    }

    // Both the authoritative simulation and client prediction use the same
    // sweep. No dependence on camera position, graphics mode or a flat arena.
    public override void PostAI(NPC npc)
    {
        if (!npc.active) return;
        Recover(npc);
        npc.velocity = Travel(npc, npc.velocity);
    }

    // Flying actors can descend through a row of platforms to follow someone
    // below. A platform supporting their target still catches downward attacks.
    public override bool? CanFallThroughPlatforms(NPC npc) =>
        npc.HasValidTarget && Main.player[npc.target].Bottom.Y > npc.Bottom.Y + 48f;

    // Used by position-based actions (blinks, transition lerps and drops) that
    // skip Terraria's normal velocity collision. Recheck even a telegraphed spot
    // at execution, since the player can build in the intervening frames.
    internal static Vector2 Reachable(NPC n, Vector2 desiredCenter) =>
        n.Center + Travel(n, desiredCenter - n.Center);

    internal static Vector2 Travel(NPC n, Vector2 delta)
    {
        if (delta == Vector2.Zero) return delta;
        Hull hull = Armour(n);
        if (!hull.Clear(n.position)) hull = Body(n);
        return Sweep(hull, n.position, delta);
    }

    // Each step is shorter than a tile. Resolve axes independently so a charge
    // slides across a floor or along a wall, without skipping a one-tile barrier.
    private static Vector2 Sweep(Hull hull, Vector2 start, Vector2 delta)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) / 8f));
        Vector2 here = start;
        bool stopX = delta.X == 0, stopY = delta.Y == 0;
        for (int i = 1; i <= steps && !(stopX && stopY); i++)
        {
            Vector2 end = start + delta * ((float)i / steps);
            if (!stopX) stopX = Advance(hull, ref here, new Vector2(end.X, here.Y));
            if (!stopY) stopY = Advance(hull, ref here, new Vector2(here.X, end.Y));
        }
        // Preserve subpixel acceleration on unobstructed axes at large world X.
        return new Vector2(stopX ? here.X - start.X : delta.X, stopY ? here.Y - start.Y : delta.Y);
    }

    private static bool Advance(Hull hull, ref Vector2 here, Vector2 end)
    {
        if (hull.Clear(end))
        {
            here = end;
            return false;
        }

        // Resolve the final fraction without an eight-pixel hover or jitter.
        for (int i = 0; i < 7; i++)
        {
            Vector2 mid = (here + end) * 0.5f;
            if (hull.Clear(mid)) here = mid;
            else end = mid;
        }
        return true;
    }
}
