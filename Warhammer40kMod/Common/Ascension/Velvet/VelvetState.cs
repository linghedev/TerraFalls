using System;
using Microsoft.Xna.Framework;
using Terraria;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public enum VelvetPhase : byte
{
    Idle = 0,
    Intro = 1,
    Phase1 = 2,
    ToPhase2 = 3,
    Phase2 = 4,
    ToPhase3 = 5,
    Phase3 = 6,
    ToPhase4 = 7,
    Phase4 = 8,
    Won = 9,
    Lost = 10
}

public enum VelvetCantorPose : byte
{
    Hover = 0,
    Windup = 1,
    Dash = 2,
    Toll = 3,
    Transition = 4,
    Staggered = 5
}

public enum VelvetOrganState : byte
{
    Hidden = 0,
    Intact = 1,
    Cracking = 2,
    Falling = 3,
    Ruined = 4
}

internal struct VelvetOrganLandmark
{
    public float OffsetX;
    public float Height;
    public VelvetOrganState State;
    public float CollapseProgress;
}

internal static class VelvetPalette
{
    // Bold dark outline & void base
    internal static readonly Color InkDark = new(14, 10, 24);
    internal static readonly Color VoidBase = new(8, 6, 16);

    // Velvet cathedral 3-value violet cluster
    internal static readonly Color VelvetDark = new(48, 22, 82);
    internal static readonly Color VelvetMid = new(116, 48, 178);
    internal static readonly Color VelvetBright = new(198, 128, 248);

    // Cathedral brass 3-value cluster
    internal static readonly Color BrassDark = new(96, 68, 28);
    internal static readonly Color BrassMid = new(176, 132, 54);
    internal static readonly Color BrassLight = new(242, 208, 118);

    // Faceless alabaster mask & Allied Silencer Lance 3-value cluster
    internal static readonly Color IvoryDark = new(134, 132, 158);
    internal static readonly Color IvoryMid = new(214, 210, 232);
    internal static readonly Color IvoryBright = new(252, 248, 244);

    // Single hot danger accent (magenta-rose harmonic cleave)
    internal static readonly Color RoseHot = new(255, 78, 168);
    internal static readonly Color RoseDeep = new(172, 28, 102);

    // Distinct high-contrast safe-gap & allied silencer cue (mint-gold)
    internal static readonly Color SafeMint = new(134, 246, 206);
    internal static readonly Color SafeGold = new(255, 234, 146);
    internal static readonly Color LanceGold = new(255, 222, 124);
    internal static readonly Color LanceCore = new(255, 252, 236);
}

internal static class VelvetConst
{
    internal const int ChannelId = 17;
    internal const int GateBit = 4;
    internal const int WinBit = 11;

    internal const float ArenaRadius = 1760f;
    internal const float ArenaHalfSpanX = 560f;
    internal const int WithdrawalLimit = 420; // 7 seconds grace outside arena

    internal const int IntroDuration = 600;       // 10 seconds staged playable entrance
    internal const int Transition2Duration = 160; // ~2.7s landmark split
    internal const int Transition3Duration = 180; // 3.0s Living Rose bloom
    internal const int Transition4Duration = 180; // 3.0s Final Cadence & Silencer arrival
    internal const int WonDuration = 240;         // 4.0s staged defeat & restoration
    internal const int LostDuration = 180;        // 3.0s clean withdrawal fade

    internal const int AnnihilationMaxTicks = 2280; // 38 seconds real countdown
    internal const int SealBonusTicks = 300;        // +5s breathing room per seal shattered
    internal const int TotalSeals = 3;

    internal const float Phase2Threshold = 0.72f;
    internal const float Phase3Threshold = 0.46f;
    internal const float Phase4Threshold = 0.22f;
    internal const float SealedFloorRatio = 0.06f;

    internal const float AlcoveRadius = 74f;
    internal const float BeaconRadius = 112f;

    internal const int Action1FocusCooldown = 240; // 4s
    internal const int BeatPeriodTicks = 60;       // 1.0s visual rhythm beat

    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;
    internal static Vector2 Snap2(Vector2 v) => new(Snap2(v.X), Snap2(v.Y));

    internal static float SmoothStep(float edge0, float edge1, float x)
    {
        if (edge1 <= edge0) return x >= edge1 ? 1f : 0f;
        float t = MathHelper.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static float Hash01(int seed)
    {
        uint x = (uint)seed;
        x ^= x >> 16;
        x *= 0x7feb352du;
        x ^= x >> 15;
        x *= 0x846ca68bu;
        x ^= x >> 16;
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    internal static float HashSigned(int seed) => Hash01(seed) * 2f - 1f;

    internal static float AngleDiff(float a, float b)
    {
        float d = (a - b) % MathHelper.TwoPi;
        if (d > MathHelper.Pi) d -= MathHelper.TwoPi;
        else if (d < -MathHelper.Pi) d += MathHelper.TwoPi;
        return MathF.Abs(d);
    }

    internal static bool IsInsideSafeGap(float angle, float gapCenter, float gapHalfWidth, bool dualOpposite)
    {
        if (AngleDiff(angle, gapCenter) <= gapHalfWidth)
            return true;
        if (dualOpposite && AngleDiff(angle, gapCenter + MathHelper.Pi) <= gapHalfWidth)
            return true;
        return false;
    }

    internal static bool TryFindOpenGround(Vector2 near, out Vector2 floor)
    {
        if (Crusade.Ground(near, out floor, 44, 72, 12, 30))
            return true;
        for (int dx = 64; dx <= 256; dx += 64)
        {
            if (Crusade.Ground(near + new Vector2(dx, 0f), out floor, 44, 72, 14, 30))
                return true;
            if (Crusade.Ground(near + new Vector2(-dx, 0f), out floor, 44, 72, 14, 30))
                return true;
        }
        floor = near;
        return false;
    }
}
