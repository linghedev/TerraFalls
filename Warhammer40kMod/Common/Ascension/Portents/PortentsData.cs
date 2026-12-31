using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.ID;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public enum PortentsKind : byte
{
    BloodMoon = 0,
    DungeonRuin = 1,
    JungleHive = 2,
    BossEscalation = 3
}

public enum PortentsPhase : byte
{
    Idle = 0,
    Omen = 1,
    Active = 2,
    Closing = 3
}

internal enum PortentsPacketOp : byte
{
    FullState = 1,
    ClearHazards = 2,
    Cue = 3
}

internal enum PortentsCueKind : byte
{
    OmenStart = 1,
    BattleStart = 2,
    NodeBreak = 3,
    WaveAdvance = 4,
    Victory = 5,
    Retreat = 6,
    HazardWarn = 7,
    HazardStrike = 8
}

internal readonly record struct PortentsTheme(Color Ink, Color Shadow, Color Mid, Color Accent);

internal static class PortentsPalette
{
    internal static readonly PortentsTheme BloodMoon = new(
        new Color(24, 10, 14),
        new Color(128, 22, 36),
        new Color(196, 138, 56),
        new Color(255, 76, 66));

    internal static readonly PortentsTheme DungeonRuin = new(
        new Color(14, 18, 24),
        new Color(52, 70, 88),
        new Color(56, 206, 132),
        new Color(146, 255, 214));

    internal static readonly PortentsTheme JungleHive = new(
        new Color(22, 12, 26),
        new Color(102, 42, 126),
        new Color(214, 194, 148),
        new Color(190, 255, 74));

    internal static readonly PortentsTheme BossEscalation = new(
        new Color(18, 22, 32),
        new Color(88, 96, 114),
        new Color(212, 134, 52),
        new Color(255, 228, 112));

    internal static PortentsTheme For(PortentsKind kind) => kind switch
    {
        PortentsKind.BloodMoon => BloodMoon,
        PortentsKind.DungeonRuin => DungeonRuin,
        PortentsKind.JungleHive => JungleHive,
        _ => BossEscalation
    };

    internal static PortentsTheme For(int kind) => For((PortentsKind)Math.Clamp(kind, 0, 3));
}

internal static class PortentsRules
{
    internal const int Count = 4;
    internal const int FirstWinBit = 12;
    internal const float ArenaRadius = 1650f;
    internal const float HudRadius = 2200f;
    internal const int AbandonTicks = 420; // 7 seconds outside arena

    internal static int WinBit(PortentsKind kind) => FirstWinBit + (int)kind;

    internal static string KeyName(PortentsKind kind) => kind switch
    {
        PortentsKind.BloodMoon => "BloodMoon",
        PortentsKind.DungeonRuin => "DungeonRuin",
        PortentsKind.JungleHive => "JungleHive",
        _ => "BossEscalation"
    };

    internal static int WorldTier()
    {
        if (NPC.downedGolemBoss || NPC.downedMoonlord) return 3;
        if (NPC.downedPlantBoss || (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)) return 2;
        if (Main.hardMode) return 1;
        return 0;
    }

    internal static int EscalationTier(int worldTier, int escalationLevel)
    {
        int combined = Math.Max(worldTier + 1, escalationLevel);
        return Math.Clamp(combined, 1, 4);
    }

    internal static bool ProgressionMet(PortentsKind kind, out string reqKey)
    {
        switch (kind)
        {
            case PortentsKind.BloodMoon:
                if (NPC.downedBoss1 || NPC.downedBoss2 || NPC.downedSlimeKing || Main.hardMode)
                {
                    reqKey = null;
                    return true;
                }
                reqKey = "Ascension.Portents.ReqBloodMoon";
                return false;

            case PortentsKind.DungeonRuin:
                if (NPC.downedBoss3)
                {
                    reqKey = null;
                    return true;
                }
                reqKey = "Ascension.Portents.ReqDungeonRuin";
                return false;

            case PortentsKind.JungleHive:
                if (NPC.downedQueenBee || NPC.downedBoss2 || Main.hardMode)
                {
                    reqKey = null;
                    return true;
                }
                reqKey = "Ascension.Portents.ReqJungleHive";
                return false;

            default:
                if (NPC.downedBoss1 || NPC.downedBoss2 || NPC.downedBoss3 || NPC.downedQueenBee || Main.hardMode)
                {
                    reqKey = null;
                    return true;
                }
                reqKey = "Ascension.Portents.ReqBossEscalation";
                return false;
        }
    }

    internal static bool EnvironmentMet(Player p, PortentsKind kind, out string reqKey)
    {
        reqKey = null;
        if (p == null || !p.active || !InSafeWorldBounds(p.Center))
        {
            reqKey = "Ascension.Portents.InvalidLocation";
            return false;
        }

        switch (kind)
        {
            case PortentsKind.BloodMoon:
                if (!Main.bloodMoon || Main.dayTime)
                {
                    reqKey = "Ascension.Portents.NeedBloodMoon";
                    return false;
                }
                if (!p.ZoneOverworldHeight)
                {
                    reqKey = "Ascension.Portents.NeedSurface";
                    return false;
                }
                return true;

            case PortentsKind.DungeonRuin:
                if (!p.ZoneDungeon)
                {
                    reqKey = "Ascension.Portents.NeedDungeon";
                    return false;
                }
                return true;

            case PortentsKind.JungleHive:
                if (!p.ZoneJungle)
                {
                    reqKey = "Ascension.Portents.NeedJungle";
                    return false;
                }
                return true;

            default:
                if (!p.ZoneOverworldHeight)
                {
                    reqKey = "Ascension.Portents.NeedSurface";
                    return false;
                }
                return true;
        }
    }

    internal static bool OtherVanillaEventOrBoss()
    {
        if (Main.invasionType > 0 || Main.pumpkinMoon || Main.snowMoon || Main.eclipse || DD2Event.Ongoing)
            return true;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.boss) return true;
        }
        return false;
    }

    internal static bool WorldBusy => Conquest.Busy || OtherVanillaEventOrBoss();

    internal static bool InSafeWorldBounds(Vector2 worldPos) =>
        float.IsFinite(worldPos.X) && float.IsFinite(worldPos.Y)
        && WorldGen.InWorld((int)(worldPos.X / 16f), (int)(worldPos.Y / 16f), 42);

    /// <summary>
    /// Bounded, non-destructive anchor finder. Never mutates tiles or scans unbounded regions.
    /// Surface encounters look for solid ground underneath; Dungeon/Jungle encounters accept
    /// open air pockets near the player so enclosed rooms stay playable.
    /// </summary>
    internal static bool FindAnchor(Player p, PortentsKind kind, out Vector2 anchor)
    {
        anchor = Vector2.Zero;
        if (p == null || !InSafeWorldBounds(p.Center)) return false;

        if (kind is PortentsKind.BloodMoon or PortentsKind.BossEscalation)
        {
            if (Crusade.Ground(p.Bottom, out Vector2 floor, 40, 68, 10, 28) && InSafeWorldBounds(floor))
            {
                anchor = floor - new Vector2(0f, 118f);
                return true;
            }
            return false;
        }

        // Dungeon & Jungle: pick a reachable open-air spot near/above the player.
        Vector2[] offsets =
        [
            new(0f, -104f),
            new(96f, -84f),
            new(-96f, -84f),
            new(0f, -56f),
            new(140f, -48f),
            new(-140f, -48f),
            new(0f, -24f)
        ];

        foreach (Vector2 off in offsets)
        {
            Vector2 candidate = p.Center + off;
            if (!InSafeWorldBounds(candidate)) continue;
            if (IsOpenAir(candidate, 42, 42))
            {
                anchor = candidate;
                return true;
            }
        }

        // Fallback right above player's head if in a tight corridor.
        anchor = p.Center - new Vector2(0f, 44f);
        return InSafeWorldBounds(anchor);
    }

    internal static bool FindOpenSpotNear(Vector2 center, float minDist, float maxDist, int width, int height, out Vector2 spot)
    {
        spot = center;
        for (int i = 0; i < 16; i++)
        {
            float angle = MathHelper.TwoPi * (i / 16f) + Main.rand.NextFloat(-0.18f, 0.18f);
            float dist = MathHelper.Lerp(minDist, maxDist, Main.rand.NextFloat());
            Vector2 candidate = center + angle.ToRotationVector2() * dist;
            if (!InSafeWorldBounds(candidate)) continue;
            if (IsOpenAir(candidate, width, height))
            {
                spot = candidate;
                return true;
            }
        }

        Vector2 fallback = center + new Vector2(Main.rand.NextBool() ? minDist : -minDist, -48f);
        if (InSafeWorldBounds(fallback))
        {
            spot = fallback;
            return true;
        }
        return false;
    }

    internal static bool IsOpenAir(Vector2 center, int width, int height)
    {
        Vector2 topLeft = center - new Vector2(width * 0.5f, height * 0.5f);
        return !Collision.SolidCollision(topLeft, width, height)
            && !Collision.LavaCollision(topLeft, width, height);
    }

    internal static int ScaleHp(int baseHp, int tier, int partyCount)
    {
        float tierMult = tier switch
        {
            0 => 1.0f,
            1 => 2.15f,
            2 => 3.55f,
            _ => 4.85f
        };
        float partyMult = 1f + 0.35f * Math.Clamp(partyCount - 1, 0, 4);
        return Math.Max(80, (int)(baseHp * tierMult * partyMult));
    }

    internal static int ScaleDamage(int baseDamage, int tier)
    {
        float tierMult = tier switch
        {
            0 => 1.0f,
            1 => 1.45f,
            2 => 1.90f,
            _ => 2.35f
        };
        return Math.Max(12, (int)(baseDamage * tierMult));
    }

    /// <summary>
    /// Identifies authentic vanilla Terraria boss defeats (excluding mod bosses,
    /// subparts, and unfinished multi-boss pairs like the Twins or Eater of Worlds).
    /// </summary>
    internal static bool IsVanillaRealBoss(NPC npc)
    {
        if (npc == null || npc.ModNPC != null || npc.friendly || !npc.boss)
            return false;

        int t = npc.type;
        if (t is NPCID.WallofFleshEye or NPCID.SkeletronHand or NPCID.PrimeCannon or NPCID.PrimeLaser
            or NPCID.PrimeSaw or NPCID.PrimeVice or NPCID.GolemFistLeft or NPCID.GolemFistRight
            or NPCID.GolemHead or NPCID.MoonLordHand or NPCID.MoonLordHead
            or NPCID.MartianSaucerCannon or NPCID.MartianSaucerTurret)
            return false;

        if (t == NPCID.Retinazer && NPC.AnyNPCs(NPCID.Spazmatism))
            return false;
        if (t == NPCID.Spazmatism && NPC.AnyNPCs(NPCID.Retinazer))
            return false;

        if (t is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail)
        {
            int others = 0;
            foreach (NPC other in Main.ActiveNPCs)
            {
                if (other.whoAmI != npc.whoAmI && other.type is NPCID.EaterofWorldsHead
                    or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail)
                {
                    others++;
                    break;
                }
            }
            if (others > 0) return false;
        }

        return true;
    }
}
