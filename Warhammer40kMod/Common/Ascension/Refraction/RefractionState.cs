using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public enum RefractionStage : byte
{
    Idle = 0,
    Intro = 1,
    Phase1 = 2,
    Phase2 = 3,
    Phase3 = 4,
    Phase4 = 5,
    OutroWon = 6,
    OutroLost = 7
}

public enum RefractionNodeKind : byte
{
    FoldNode = 0,      // Phase I: mirror-angle node; striking or refracting cracks Avatar ward
    Keystone = 1,      // Phase II: sits inside Negative Space cutout; breaking inverts lattice
    PrismAnchor = 2,   // Phase III: lures Astrolabe sky beam to bend back into boss
    Disruptor = 3      // Phase IV: hostile crystal jamming an Allied Orbital Prism Pylon
}

/// <summary>
/// Full authoritative encounter snapshot synced across server, clients, and late joiners.
/// </summary>
public struct RefractionSnapshot
{
    public ushort Serial;
    public RefractionStage Stage;
    public int StageTick;
    public int TotalTick;
    public Vector2 Anchor;
    public Vector2 LeftPillar;
    public Vector2 RightPillar;
    public int BossIndex;
    public int TransitionTick;
    public int BreachTick;
    public int AwayTicks;

    // Phase II: Negative Space Puzzle
    public byte PuzzlePattern;
    public int PuzzleTick;
    public bool PuzzleInverted;
    public Vector2 SafeZoneA;
    public Vector2 SafeZoneB;
    public float SafeRadius;
    public Vector2 KeystonePos;
    public bool KeystoneAlive;

    // Phase III: Giant Moving Fractured Cosmic Astrolabe
    public float AstrolabeAngle;
    public float AstrolabeOrbit; // -1..1 horizontal drift
    public int SkyBeamTick;      // 0 = idle, 1..78 = tracking, 79..120 = locked, 121..152 = firing
    public Vector2 SkyBeamTarget;
    public int SkyBeamPlayer;
    public Vector2 PrismAnchorA;
    public Vector2 PrismAnchorB;
    public int AstrolabeStagger;
    public Vector2 ReflectOrigin;

    // Phase IV: Allied Orbital Prism Relay & Annihilation Countdown
    public int AnnihilationTicks;
    public int AnnihilationMax;
    public float RelayCharge0;
    public float RelayCharge1;
    public float RelayCharge2;
    public Vector2 RelayPos0;
    public Vector2 RelayPos1;
    public Vector2 RelayPos2;
    public int CounterFireTick;
    public byte RelayCyclesCleared;

    // Presentation
    public float Fade;

    public readonly bool Active => Stage != RefractionStage.Idle;
    public readonly bool Ending => Stage is RefractionStage.OutroWon or RefractionStage.OutroLost;
    public readonly bool InCombat => Stage is RefractionStage.Phase1 or RefractionStage.Phase2
        or RefractionStage.Phase3 or RefractionStage.Phase4;

    public readonly int ChargedRelayCount =>
        (RelayCharge0 >= 100f ? 1 : 0) + (RelayCharge1 >= 100f ? 1 : 0) + (RelayCharge2 >= 100f ? 1 : 0);

    public readonly Vector2 GetRelayPos(int index) => index switch
    {
        0 => RelayPos0,
        1 => RelayPos1,
        _ => RelayPos2
    };

    public readonly float GetRelayCharge(int index) => index switch
    {
        0 => RelayCharge0,
        1 => RelayCharge1,
        _ => RelayCharge2
    };

    public void SetRelayCharge(int index, float value)
    {
        float clamped = MathHelper.Clamp(value, 0f, 100f);
        if (index == 0) RelayCharge0 = clamped;
        else if (index == 1) RelayCharge1 = clamped;
        else RelayCharge2 = clamped;
    }

    /// <summary>
    /// Returns true if a world point lies inside an active Phase II Negative Space refuge cutout.
    /// </summary>
    public readonly bool IsInsideNegativeSpace(Vector2 worldPos)
    {
        if (Stage != RefractionStage.Phase2 || PuzzleInverted || SafeRadius <= 8f)
            return false;
        float rSq = SafeRadius * SafeRadius;
        return worldPos.DistanceSQ(SafeZoneA) <= rSq || worldPos.DistanceSQ(SafeZoneB) <= rSq;
    }

    public readonly void Write(BinaryWriter w)
    {
        w.Write(Serial);
        w.Write((byte)Stage);
        if (Stage == RefractionStage.Idle) return;

        w.Write(StageTick);
        w.Write(TotalTick);
        WriteVec(w, Anchor);
        WriteVec(w, LeftPillar);
        WriteVec(w, RightPillar);
        w.Write((short)BossIndex);
        w.Write((ushort)Math.Clamp(TransitionTick, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(BreachTick, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(AwayTicks, 0, ushort.MaxValue));

        w.Write(PuzzlePattern);
        w.Write((ushort)Math.Clamp(PuzzleTick, 0, ushort.MaxValue));
        w.Write(PuzzleInverted);
        WriteVec(w, SafeZoneA);
        WriteVec(w, SafeZoneB);
        w.Write(SafeRadius);
        WriteVec(w, KeystonePos);
        w.Write(KeystoneAlive);

        w.Write(AstrolabeAngle);
        w.Write(AstrolabeOrbit);
        w.Write((ushort)Math.Clamp(SkyBeamTick, 0, ushort.MaxValue));
        WriteVec(w, SkyBeamTarget);
        w.Write((short)SkyBeamPlayer);
        WriteVec(w, PrismAnchorA);
        WriteVec(w, PrismAnchorB);
        w.Write((ushort)Math.Clamp(AstrolabeStagger, 0, ushort.MaxValue));
        WriteVec(w, ReflectOrigin);

        w.Write((ushort)Math.Clamp(AnnihilationTicks, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(AnnihilationMax, 0, ushort.MaxValue));
        w.Write(RelayCharge0);
        w.Write(RelayCharge1);
        w.Write(RelayCharge2);
        WriteVec(w, RelayPos0);
        WriteVec(w, RelayPos1);
        WriteVec(w, RelayPos2);
        w.Write((ushort)Math.Clamp(CounterFireTick, 0, ushort.MaxValue));
        w.Write(RelayCyclesCleared);
        w.Write(Fade);
    }

    public static RefractionSnapshot Read(BinaryReader r)
    {
        RefractionSnapshot s = default;
        s.Serial = r.ReadUInt16();
        s.Stage = (RefractionStage)r.ReadByte();
        if (s.Stage == RefractionStage.Idle)
        {
            s.BossIndex = -1;
            s.SkyBeamPlayer = -1;
            return s;
        }

        s.StageTick = r.ReadInt32();
        s.TotalTick = r.ReadInt32();
        s.Anchor = ReadVec(r);
        s.LeftPillar = ReadVec(r);
        s.RightPillar = ReadVec(r);
        s.BossIndex = r.ReadInt16();
        s.TransitionTick = r.ReadUInt16();
        s.BreachTick = r.ReadUInt16();
        s.AwayTicks = r.ReadUInt16();

        s.PuzzlePattern = r.ReadByte();
        s.PuzzleTick = r.ReadUInt16();
        s.PuzzleInverted = r.ReadBoolean();
        s.SafeZoneA = ReadVec(r);
        s.SafeZoneB = ReadVec(r);
        s.SafeRadius = r.ReadSingle();
        s.KeystonePos = ReadVec(r);
        s.KeystoneAlive = r.ReadBoolean();

        s.AstrolabeAngle = r.ReadSingle();
        s.AstrolabeOrbit = r.ReadSingle();
        s.SkyBeamTick = r.ReadUInt16();
        s.SkyBeamTarget = ReadVec(r);
        s.SkyBeamPlayer = r.ReadInt16();
        s.PrismAnchorA = ReadVec(r);
        s.PrismAnchorB = ReadVec(r);
        s.AstrolabeStagger = r.ReadUInt16();
        s.ReflectOrigin = ReadVec(r);

        s.AnnihilationTicks = r.ReadUInt16();
        s.AnnihilationMax = r.ReadUInt16();
        s.RelayCharge0 = r.ReadSingle();
        s.RelayCharge1 = r.ReadSingle();
        s.RelayCharge2 = r.ReadSingle();
        s.RelayPos0 = ReadVec(r);
        s.RelayPos1 = ReadVec(r);
        s.RelayPos2 = ReadVec(r);
        s.CounterFireTick = r.ReadUInt16();
        s.RelayCyclesCleared = r.ReadByte();
        s.Fade = r.ReadSingle();
        return s;
    }

    private static void WriteVec(BinaryWriter w, Vector2 v)
    {
        w.Write(v.X);
        w.Write(v.Y);
    }

    private static Vector2 ReadVec(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
}

/// <summary>
/// Deliberate 3-value palette + one hot astral-gold accent + distinct hazard crimson
/// for crisp readability across both full VFX and ReduceFlashes/SkyOff accessibility modes.
/// </summary>
internal static class RefractionPalette
{
    // Silhouettes & void glass
    internal static readonly Color Ink = new(11, 10, 24);
    internal static readonly Color VoidGlass = new(16, 13, 36);
    internal static readonly Color SkyDeep = new(9, 14, 34);
    internal static readonly Color SkyMid = new(20, 32, 68);
    internal static readonly Color SkyHorizon = new(34, 56, 104);

    // 3-value Crystal Sapphire / Cyan
    internal static readonly Color CrystalDark = new(27, 42, 86);
    internal static readonly Color CrystalMid = new(56, 108, 184);
    internal static readonly Color CrystalBright = new(124, 214, 255);
    internal static readonly Color CrystalCore = new(236, 250, 255);

    // Negative Space Cutout (high-contrast sanctuary border)
    internal static readonly Color NegFill = new(8, 22, 34);
    internal static readonly Color NegMint = new(118, 248, 216);
    internal static readonly Color NegChalk = new(226, 252, 248);

    // Hot Accent: Astral Gold / Allied Orbital Prism Relay
    internal static readonly Color GoldDark = new(134, 88, 26);
    internal static readonly Color GoldMid = new(218, 164, 56);
    internal static readonly Color GoldBright = new(255, 224, 118);
    internal static readonly Color GoldHot = new(255, 248, 214);

    // Hostile Warning Accent: Prismatic Rose-Crimson
    internal static readonly Color HazardDark = new(138, 26, 62);
    internal static readonly Color HazardMid = new(232, 68, 112);
    internal static readonly Color HazardBright = new(255, 142, 174);
}

/// <summary>
/// Zero-allocation 2x2 logical pixel drawing primitives.
/// Never calls SpriteBatch.Begin or SpriteBatch.End; relies exclusively on the active engine batch.
/// </summary>
internal static class RefractionDraw
{
    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;
    internal static float SnapGrid(float v, float step) => MathF.Floor(v / step) * step;

    internal static float SmoothStep(float e0, float e1, float x)
    {
        if (e1 <= e0) return x >= e1 ? 1f : 0f;
        float t = MathHelper.Clamp((x - e0) / (e1 - e0), 0f, 1f);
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

    internal static Color Additive(Color c, float alpha)
    {
        if (alpha <= 0.002f) return default;
        return new Color(c.R, c.G, c.B, 0) * (alpha * BattleEffects.Flash);
    }

    // --- Screen-space primitives (CustomSky / UI layers) ---

    internal static void ScreenRect(SpriteBatch sb, float x, float y, float w, float h, Color color, float step = 2f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0)) return;
        int sx = (int)SnapGrid(x, step);
        int sy = (int)SnapGrid(y, step);
        int sw = Math.Max((int)step, (int)SnapGrid(w + step * 0.5f, step));
        int sh = Math.Max((int)step, (int)SnapGrid(h + step * 0.5f, step));
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(sx, sy, sw, sh), color);
    }

    internal static void ScreenBox(SpriteBatch sb, Vector2 center, float w, float h, Color color, float step = 2f)
    {
        ScreenRect(sb, center.X - w * 0.5f, center.Y - h * 0.5f, w, h, color, step);
    }

    internal static void ScreenLine(SpriteBatch sb, Vector2 from, Vector2 to, Color color, float thickness, float step = 2f)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0.2f) return;
        float t = Math.Max(step, SnapGrid(thickness + step * 0.5f, step));
        sb.Draw(TextureAssets.MagicPixel.Value,
            new Vector2(SnapGrid(from.X, step), SnapGrid(from.Y, step)),
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, t),
            SpriteEffects.None,
            0f);
    }

    internal static void ScreenArc(SpriteBatch sb, Vector2 center, float rx, float ry,
        float startAngle, float spanAngle, Color color, float thickness, int segments, float step = 2f)
    {
        if (segments < 2 || rx <= 1f || ry <= 1f) return;
        Vector2 prev = center + new Vector2(MathF.Cos(startAngle) * rx, MathF.Sin(startAngle) * ry);
        for (int i = 1; i <= segments; i++)
        {
            float a = startAngle + spanAngle * (i / (float)segments);
            Vector2 next = center + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
            ScreenLine(sb, prev, next, color, thickness, step);
            prev = next;
        }
    }

    internal static void ScreenDiamond(SpriteBatch sb, Vector2 center, float halfW, float halfH,
        Color outline, Color fill, Color highlight, float step = 2f)
    {
        int rows = Math.Max(2, (int)MathF.Ceiling(halfH / step));
        for (int i = -rows; i <= rows; i++)
        {
            float frac = 1f - MathF.Abs(i) / (float)rows;
            float w = MathF.Max(step, SnapGrid(halfW * 2f * frac, step));
            float y = center.Y + i * step;
            ScreenRect(sb, center.X - w * 0.5f - step, y, w + step * 2f, step, outline, step);
            ScreenRect(sb, center.X - w * 0.5f, y, w, step, fill, step);
            if (i < 0 && w >= step * 2f)
                ScreenRect(sb, center.X - w * 0.35f, y, Math.Max(step, w * 0.38f), step, highlight, step);
        }
    }

    // --- World-space primitives (ModNPC / ModProjectile / InterfaceScaleType.Game) ---

    internal static void WorldBox(SpriteBatch sb, Vector2 worldCenter, float w, float h, Color color, float rotation = 0f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0)) return;
        float sw = MathF.Max(2f, Snap2(w + 1f));
        float sh = MathF.Max(2f, Snap2(h + 1f));
        Vector2 p = new Vector2(Snap2(worldCenter.X), Snap2(worldCenter.Y)) - Main.screenPosition;
        sb.Draw(TextureAssets.MagicPixel.Value, p, new Rectangle(0, 0, 1, 1), color, rotation,
            new Vector2(0.5f, 0.5f), new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    internal static void WorldLine(SpriteBatch sb, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 a = new(Snap2(from.X), Snap2(from.Y));
        Vector2 b = new(Snap2(to.X), Snap2(to.Y));
        Vector2 delta = b - a;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0.2f) return;
        float t = MathF.Max(2f, Snap2(thickness + 1f));
        sb.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1),
            color, delta.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, t), SpriteEffects.None, 0f);
    }

    internal static void WorldBeam(SpriteBatch sb, Vector2 from, Vector2 to, Color outer, Color mid, Color core,
        float width, float opacity = 1f)
    {
        if (opacity <= 0.01f || width <= 0.5f) return;
        float flash = BattleEffects.Flash;
        if (!BattleEffects.Reduced)
            WorldLine(sb, from, to, Additive(outer, 0.26f * opacity), width * 2.1f);
        WorldLine(sb, from, to, RefractionPalette.Ink * (0.75f * opacity), width + 4f);
        WorldLine(sb, from, to, mid * opacity, width);
        if (width >= 4f)
            WorldLine(sb, from, to, core * (opacity * (0.65f + 0.35f * flash)), MathF.Max(2f, width * 0.42f));
    }

    internal static void WorldDashedLine(SpriteBatch sb, Vector2 from, Vector2 to, Color color,
        float thickness, float dashLen = 14f, float gapLen = 10f, float phaseOffset = 0f)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist < 4f) return;
        Vector2 dir = delta / dist;
        float cycle = dashLen + gapLen;
        float offset = ((phaseOffset % cycle) + cycle) % cycle;
        for (float d = -offset; d < dist; d += cycle)
        {
            float s0 = MathF.Max(0f, d);
            float s1 = MathF.Min(dist, d + dashLen);
            if (s1 - s0 >= 3f)
                WorldLine(sb, from + dir * s0, from + dir * s1, color, thickness);
        }
    }

    internal static void WorldRing(SpriteBatch sb, Vector2 center, float radius, Color color,
        float thickness = 2f, int edges = 24, float start = 0f, float span = MathHelper.TwoPi)
    {
        if (radius <= 2f || edges < 3) return;
        Vector2 prev = center + start.ToRotationVector2() * radius;
        for (int i = 1; i <= edges; i++)
        {
            Vector2 next = center + (start + span * (i / (float)edges)).ToRotationVector2() * radius;
            WorldLine(sb, prev, next, color, thickness);
            prev = next;
        }
    }

    internal static void WorldDiamond(SpriteBatch sb, Vector2 center, float rx, float ry,
        Color ink, Color mid, Color bright, float rotation = 0f)
    {
        Vector2 up = new Vector2(0f, -ry).RotatedBy(rotation);
        Vector2 right = new Vector2(rx, 0f).RotatedBy(rotation);
        Vector2 p0 = center + up;
        Vector2 p1 = center + right;
        Vector2 p2 = center - up;
        Vector2 p3 = center - right;

        // Filled 2-step cross body + sharp diamond silhouette
        WorldBox(sb, center, rx * 1.32f, ry * 1.32f, ink, rotation + MathHelper.PiOver4);
        WorldBox(sb, center, MathF.Max(4f, rx * 1.04f), MathF.Max(4f, ry * 1.04f), mid, rotation + MathHelper.PiOver4);
        WorldBox(sb, center + up * 0.16f - right * 0.12f,
            MathF.Max(2f, rx * 0.48f), MathF.Max(2f, ry * 0.48f), bright, rotation + MathHelper.PiOver4);

        WorldLine(sb, p0, p1, ink, 4f);
        WorldLine(sb, p1, p2, ink, 4f);
        WorldLine(sb, p2, p3, ink, 4f);
        WorldLine(sb, p3, p0, ink, 4f);
        WorldLine(sb, p0, p1, bright, 2f);
        WorldLine(sb, p3, p0, bright, 2f);
    }

    internal static void WorldBracket(SpriteBatch sb, Vector2 center, float radius, Color color, float rot = 0f, float thickness = 2f)
    {
        for (int i = 0; i < 4; i++)
        {
            float a = rot + i * MathHelper.PiOver2;
            WorldRing(sb, center, radius, color, thickness, 5, a - 0.35f, 0.70f);
        }
    }

    internal static Vector2 WorldToSky(Vector2 worldPos) =>
        Vector2.Transform(worldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);

    /// <summary>
    /// Computes the world-space origin of the giant moving Fractured Astrolabe in the sky
    /// so sky-space lances and world-space lances align naturally.
    /// </summary>
    internal static Vector2 AstrolabeWorldOrigin(in RefractionSnapshot s)
    {
        float x = s.Anchor.X + s.AstrolabeOrbit * 420f;
        float y = s.Anchor.Y - 620f + MathF.Sin(s.AstrolabeAngle * 0.7f) * 34f;
        return new Vector2(x, y);
    }
}
