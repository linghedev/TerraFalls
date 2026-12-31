using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Warhammer40kMod.Common.Ascension;

public enum ReliquarySite : byte
{
    City = 0,
    Cathedral = 1,
    Works = 2,
    Hive = 3,
    Tomb = 4
}

public enum ReliquaryPhase : byte
{
    Idle = 0,
    Active = 1,
    CacheReady = 2,
    Cleared = 3
}

public enum ReliquaryNodeKind : byte
{
    None = 0,
    Clue = 1,
    CityBell = 2,
    CathedralBrazier = 3,
    CathedralCenser = 4,
    WorksDynamo = 5,
    WorksBreaker = 6,
    WorksStabilizer = 7,
    HiveClutch = 8,
    TombGate = 9,
    TombPhasePrism = 10,
    TombPylon = 11,
    Cache = 12
}

public enum ReliquaryCue : byte
{
    None = 0,
    Start = 1,
    Clue = 2,
    BellToll = 3,
    BellWrong = 4,
    FlameDraw = 5,
    CenserLit = 6,
    FaithDrain = 7,
    BreakerSwitch = 8,
    GridFault = 9,
    GridArc = 10,
    EggHit = 11,
    EggPurged = 12,
    EggHatch = 13,
    GateFold = 14,
    GateUnlock = 15,
    ReanimStart = 16,
    ReanimCountered = 17,
    ReanimComplete = 18,
    PylonHit = 19,
    PylonShattered = 20,
    CacheUnlocked = 21,
    CacheOpened = 22,
    Withdraw = 23
}

public struct ReliquaryNode
{
    public ReliquaryNodeKind Kind;
    public Vector2 Position;
    public sbyte FactionId;
    public byte State;
    public byte Param;
    public sbyte LinkIndex;
    public short Hp;
    public short MaxHp;
    public short Timer;

    public readonly bool IsDestructible =>
        (Kind == ReliquaryNodeKind.HiveClutch && State < 3 && Hp > 0) ||
        (Kind == ReliquaryNodeKind.TombPylon && State == 0 && Hp > 0) ||
        (Kind == ReliquaryNodeKind.WorksBreaker && State == 2);
}

public struct ReliquaryReanimFlux
{
    public bool Active;
    public Vector2 Position;
    public short NpcType;
    public sbyte SourcePylonNode;
    public short TicksLeft;
    public short MaxTicks;
    public short Hp;
    public short MaxHp;
}

public struct ReliquaryHazard
{
    public bool Active;
    public byte Kind; // 1 = Cathedral Warp Cinder Pool, 2 = Works Conduit Arc
    public Vector2 Start;
    public Vector2 End;
    public short TicksLeft;
    public short MaxTicks;
}

internal static class ReliquaryData
{
    public const int ChannelId = 9;
    public const int SiteCount = 5;
    public const int MaxNodes = 14;
    public const int MaxFluxes = 6;
    public const int MaxHazards = 6;

    // Action contract for Conquest.Send(9, action, value) and /tf 9 <action> <value>
    public const int ActionStart = 0;      // value = site 0..4
    public const int ActionInteract = 1;   // value = 0 (auto nearest) or 1..MaxNodes (specific node)
    public const int ActionPulse = 2;      // value = 0 (clue bearing / fold nearest Tomb gate)
    public const int ActionWithdraw = 3;   // value = 0 (abort active exploration cleanly)

    public const float StartRange = 1900f;
    public const float InteractRange = 188f;
    public const float LeaveSiteRange = 2650f;
    public const float LeaveNodeRange = 1650f;
    public const int WithdrawalTicks = 480;   // 8 seconds outside landmark
    public const int MaxRunTicks = 36000;     // 10-minute fail-safe
    public const int CelebrateTicks = 420;    // 7 seconds cache celebration after opening

    // Palette constants (dark ink silhouette, limited site palette + hot accent)
    public static readonly Color InkDark = new(14, 13, 22);
    public static readonly Color IronDark = new(34, 38, 52);
    public static readonly Color IronMid = new(66, 74, 94);
    public static readonly Color IronBright = new(132, 144, 168);

    public static Color SiteAccent(int site) => site switch
    {
        0 => new Color(246, 202, 92),  // City: Burnished Watch-Gold
        1 => new Color(255, 168, 72),  // Cathedral: Sacred Amber Flame
        2 => new Color(86, 224, 246),  // Works: Voltaic Forge-Cyan
        3 => new Color(188, 244, 88),  // Hive: Synaptic Chartreuse
        4 => new Color(86, 248, 154),  // Tomb: Gauss Folding Emerald
        _ => Color.Goldenrod
    };

    public static Color SiteSecondary(int site) => site switch
    {
        0 => new Color(168, 118, 44),
        1 => new Color(214, 86, 52),
        2 => new Color(212, 132, 48),
        3 => new Color(122, 54, 138),
        4 => new Color(36, 128, 114),
        _ => IronMid
    };

    public static string SiteKey(int site) => site switch
    {
        0 => "Site0",
        1 => "Site1",
        2 => "Site2",
        3 => "Site3",
        4 => "Site4",
        _ => "Site0"
    };

    public static bool ValidWorldPos(Vector2 point) =>
        point != Vector2.Zero && float.IsFinite(point.X) && float.IsFinite(point.Y) &&
        WorldGen.InWorld((int)(point.X / 16f), (int)(point.Y / 16f), 20);

    /// <summary>
    /// Read-only floor probe near a target world point. Never mutates tiles.
    /// </summary>
    public static bool TryFindFloor(Vector2 origin, out Vector2 floor, int maxRise = 8, int maxDrop = 18)
    {
        floor = origin;
        if (!ValidWorldPos(origin)) return false;

        int tx = (int)(origin.X / 16f);
        int ty = (int)((origin.Y + 2f) / 16f);
        int maxScan = Math.Max(maxRise, maxDrop);

        for (int d = 0; d <= maxScan; d++)
        {
            for (int side = 0; side < (d == 0 ? 1 : 2); side++)
            {
                if (side == 1 && d > maxRise) continue;
                if (side == 0 && d > maxDrop) continue;

                int j = ty + (side == 1 ? -d : d);
                if (!WorldGen.InWorld(tx, j, 20)) continue;

                Tile t = Main.tile[tx, j];
                if (!t.HasUnactuatedTile) continue;
                if (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]) continue;

                Vector2 feet = new(tx * 16f + 8f, j * 16f);
                Vector2 topLeft = feet - new Vector2(14f, 44f);
                if (Collision.SolidCollision(topLeft, 28, 42) || Collision.LavaCollision(topLeft, 28, 42))
                    continue;

                floor = feet;
                return true;
            }
        }

        return false;
    }

    public static bool HasSafeStandSpace(Vector2 feet)
    {
        if (!ValidWorldPos(feet)) return false;
        Vector2 topLeft = feet - new Vector2(12f, 44f);
        return !Collision.SolidCollision(topLeft, 24, 42) && !Collision.LavaCollision(topLeft, 24, 42);
    }

    /// <summary>
    /// Discovers physically distinct Conquest.Post(f) rooms belonging to a landmark via Conquest.Home(f).
    /// Sorted left-to-right for deterministic spatial traversal across the real landmark.
    /// </summary>
    public static int CollectSitePosts(int site, Vector2 sitePos, Span<(Vector2 pos, int faction)> dest)
    {
        int count = 0;
        for (int f = 0; f < Conquest.Factions && count < dest.Length; f++)
        {
            if (Conquest.Home(f) != site) continue;
            Vector2 raw = Conquest.Post(f);
            if (!ValidWorldPos(raw)) continue;
            if (Vector2.DistanceSquared(raw, sitePos) > 4600f * 4600f) continue;

            Vector2 snapped = TryFindFloor(raw, out Vector2 floor, 4, 8) ? floor : raw;

            bool tooClose = false;
            for (int k = 0; k < count; k++)
            {
                if (Vector2.DistanceSquared(dest[k].pos, snapped) < 76f * 76f)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            dest[count++] = (snapped, f);
        }

        // Deterministic spatial ordering by X then Y so routes sweep naturally across rooms
        for (int i = 1; i < count; i++)
        {
            var cur = dest[i];
            int j = i - 1;
            while (j >= 0 && (dest[j].pos.X > cur.pos.X ||
                (MathF.Abs(dest[j].pos.X - cur.pos.X) < 1f && dest[j].pos.Y > cur.pos.Y)))
            {
                dest[j + 1] = dest[j];
                j--;
            }
            dest[j + 1] = cur;
        }

        return count;
    }

    /// <summary>
    /// Fallback placement near Site(s) only when fewer Post(f) coordinates are available than required stations.
    /// Strictly read-only, never modifies tiles.
    /// </summary>
    public static Vector2 FallbackStation(Vector2 sitePos, int slotIndex)
    {
        int[] offsets = [-340, 340, -560, 560, -190, 190, -720, 720];
        int baseIdx = Math.Abs(slotIndex) % offsets.Length;
        for (int attempt = 0; attempt < offsets.Length; attempt++)
        {
            int ox = offsets[(baseIdx + attempt) % offsets.Length];
            Vector2 probe = sitePos + new Vector2(ox, -16f);
            if (TryFindFloor(probe, out Vector2 floor, 14, 24))
                return floor;
        }
        return sitePos + new Vector2((slotIndex % 2 == 0 ? -1 : 1) * (120 + slotIndex * 40), 0f);
    }

    public static int ScaledNodeHp(int preHardmodeBase, int hardmodeBase)
    {
        int hp = Main.hardMode ? hardmodeBase : preHardmodeBase;
        if (NPC.downedPlantBoss) hp = (int)(hp * 1.25f);
        else if (NPC.downedMechBossAny) hp = (int)(hp * 1.12f);
        return Math.Max(40, hp);
    }
}
