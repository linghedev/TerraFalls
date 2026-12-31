using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public enum OrchardStage : byte
{
    Idle = 0,
    Intro = 1,
    Combat = 2,
    Transition = 3,
    Victory = 4,
    Withdrawal = 5
}

public enum OrchardBreath : byte
{
    Calm = 0,
    Inhale = 1,
    Exhale = 2,
    Ruptured = 3
}

public enum OrchardHazardKind : byte
{
    Stinger = 0,
    RootThorn = 1,
    SporeOrb = 2,
    GlassShard = 3,
    SapGlob = 4,
    MirePool = 5
}

internal enum OrchardPacketKind : byte
{
    Snapshot = 0,
    Cue = 1,
    RotSync = 2,
    DamageCue = 3
}

internal enum OrchardDamageKind : byte
{
    Annihilation = 0,
    RootSpike = 1
}

internal enum OrchardCueKind : byte
{
    PhaseShift = 0,
    PodCleanse = 1,
    BrazierPurge = 2,
    SkyRoar = 3,
    AlliesDrop = 4,
    FlamerOverload = 5,
    CollapseBurst = 6,
    VictoryFanfare = 7,
    AnnihilationSnap = 8
}

/// <summary>
/// Curated decaying conservatory palette:
/// Bold dark ink silhouette, 3-value bark/glass/blight clusters,
/// hot amber-crimson danger accent, and warm promethium/sterile cyan allied counterplay accents.
/// </summary>
internal static class OrchardPalette
{
    // Bold dark outline ink
    internal static readonly Color Ink = new(20, 18, 26);

    // Rusted iron / decaying bark (3-value cluster)
    internal static readonly Color BarkDark = new(42, 34, 32);
    internal static readonly Color BarkMid = new(74, 66, 52);
    internal static readonly Color BarkLight = new(122, 114, 88);

    // Blight sap & mutating flora (3-value cluster)
    internal static readonly Color BlightDark = new(46, 68, 30);
    internal static readonly Color BlightMid = new(104, 140, 52);
    internal static readonly Color BlightBright = new(184, 219, 76);

    // Corrupted conservatory glass & iron verdigris (3-value cluster)
    internal static readonly Color GlassDark = new(26, 52, 48);
    internal static readonly Color GlassMid = new(62, 110, 100);
    internal static readonly Color GlassLight = new(134, 184, 168);

    // Hot danger accent (stingers, heart pods, sky maw lock-on)
    internal static readonly Color DangerCore = new(255, 224, 124);
    internal static readonly Color DangerAmber = new(245, 184, 61);
    internal static readonly Color DangerCrimson = new(232, 84, 50);

    // Allied counterplay accents (Promethium flamethrowers & Apothecary triage)
    internal static readonly Color FlameCore = new(255, 242, 184);
    internal static readonly Color FlameMid = new(255, 158, 59);
    internal static readonly Color FlameDeep = new(196, 74, 34);
    internal static readonly Color MedicCore = new(226, 255, 250);
    internal static readonly Color MedicCyan = new(118, 240, 220);
    internal static readonly Color MedicDeep = new(36, 134, 138);

    // Imperial steel for allied reinforcements
    internal static readonly Color AllyIron = new(54, 62, 78);
    internal static readonly Color AllyPlate = new(116, 128, 148);
    internal static readonly Color AllyGold = new(224, 182, 86);
}

internal struct OrchardRootSpike
{
    public bool Active;
    public Vector2 Base;
    public short Age;
    public short MaxAge;
    public byte Variant; // 0 = single thorn spire, 1 = twin curved root arch

    public const int TelegraphTicks = 54;
    public const int EruptTicks = 28;
    public const float HalfWidth = 26f;
    public const float MaxHeight = 148f;

    public readonly bool IsErupting => Active && Age >= TelegraphTicks && Age < TelegraphTicks + EruptTicks;
    public readonly float TelegraphProgress => MathHelper.Clamp(Age / (float)TelegraphTicks, 0f, 1f);
    public readonly float EruptHeightFactor
    {
        get
        {
            if (!Active || Age < TelegraphTicks) return 0f;
            int e = Age - TelegraphTicks;
            if (e < 6) return e / 6f;
            if (e < EruptTicks) return 1f;
            int tail = Math.Max(1, MaxAge - (TelegraphTicks + EruptTicks));
            return MathHelper.Clamp(1f - (e - EruptTicks) / (float)tail, 0f, 1f);
        }
    }
}

internal struct OrchardSkyColumn
{
    public bool Active;
    public float WorldX;
    public short Age;
    public short MaxAge;
    public byte ShardsFired;

    public const int TelegraphTicks = 68;
    public const int StrikeTicks = 52;
    public const float HalfWidth = 96f;

    public readonly bool IsStriking => Active && Age >= TelegraphTicks && Age < TelegraphTicks + StrikeTicks;
    public readonly float TelegraphProgress => MathHelper.Clamp(Age / (float)TelegraphTicks, 0f, 1f);
}

internal struct OrchardAllyUnit
{
    public bool Active;
    public byte Role; // 0 = Flamethrower Left, 1 = Flamethrower Right, 2 = Apothecary Medic
    public Vector2 Pos;
    public Vector2 Aim;
    public sbyte Dir;
    public byte State; // 0 = dropping, 1 = ready/idle, 2 = firing/channeling, 3 = overload surge
    public short Tick;
}

/// <summary>
/// Zero-allocation 2x2 coarse-pixel drawing utilities (both world-space and screen-space).
/// Strictly avoids SpriteBatch.Begin/End so every caller safely uses the active batch.
/// </summary>
internal static class OrchardPx
{
    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    internal static Vector2 Snap2(Vector2 v) => new(Snap2(v.X), Snap2(v.Y));

    internal static Color Additive(Color c, float alpha)
    {
        float a = MathHelper.Clamp(alpha, 0f, 1f);
        return new Color((byte)(c.R * a), (byte)(c.G * a), (byte)(c.B * a), (byte)0);
    }

    internal static void WorldBox(SpriteBatch sb, Vector2 worldCenter, float w, float h, Color color, float rot = 0f)
    {
        if (Main.dedServ || w <= 0f || h <= 0f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0)) return;
        float sw = MathF.Max(2f, MathF.Round(w * 0.5f) * 2f);
        float sh = MathF.Max(2f, MathF.Round(h * 0.5f) * 2f);
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            Snap2(worldCenter) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(sw, sh),
            SpriteEffects.None,
            0f);
    }

    internal static void WorldOutlinedBox(SpriteBatch sb, Vector2 worldCenter, float w, float h, Color fill, Color outline, float rot = 0f, float border = 4f)
    {
        WorldBox(sb, worldCenter, w + border, h + border, outline, rot);
        WorldBox(sb, worldCenter, w, h, fill, rot);
    }

    internal static void WorldLine(SpriteBatch sb, Vector2 from, Vector2 to, Color color, float thickness)
    {
        if (Main.dedServ || thickness <= 0f) return;
        Vector2 a = Snap2(from);
        Vector2 b = Snap2(to);
        Vector2 delta = b - a;
        float len = delta.Length();
        if (len < 0.5f) return;
        float t = MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f);
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            a - Main.screenPosition,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, t),
            SpriteEffects.None,
            0f);
    }

    internal static void WorldOutlinedLine(SpriteBatch sb, Vector2 from, Vector2 to, Color fill, Color outline, float thickness, float border = 4f)
    {
        WorldLine(sb, from, to, outline, thickness + border);
        WorldLine(sb, from, to, fill, thickness);
    }

    internal static void ScreenRect(SpriteBatch sb, float x, float y, float w, float h, Color color, float grid = 2f)
    {
        if (w <= 0f || h <= 0f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0)) return;
        int sx = (int)(MathF.Floor(x / grid) * grid);
        int sy = (int)(MathF.Floor(y / grid) * grid);
        int sw = Math.Max((int)grid, (int)(MathF.Round(w / grid) * grid));
        int sh = Math.Max((int)grid, (int)(MathF.Round(h / grid) * grid));
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(sx, sy, sw, sh), color);
    }

    internal static void ScreenSegment(SpriteBatch sb, Vector2 from, Vector2 to, float thickness, Color color, float grid = 2f)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 1f || thickness <= 0f) return;
        float t = MathF.Max(grid, MathF.Round(thickness / grid) * grid);
        Vector2 p = new(MathF.Floor(from.X / grid) * grid, MathF.Floor(from.Y / grid) * grid);
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            p,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, t),
            SpriteEffects.None,
            0f);
    }

    internal static void WorldVine(SpriteBatch sb, Vector2 from, Vector2 to, float sag, Color dark, Color mid, float thickness, int segments, float swayPhase)
    {
        Vector2 prev = from;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float arch = MathF.Sin(t * MathHelper.Pi);
            float wobble = MathF.Sin(swayPhase + t * 5.2f) * 4f * arch;
            Vector2 next = Vector2.Lerp(from, to, t) + new Vector2(wobble, sag * arch);
            WorldLine(sb, prev, next, OrchardPalette.Ink, thickness + 4f);
            WorldLine(sb, prev, next, dark, thickness + 2f);
            WorldLine(sb, prev, next, mid, MathF.Max(2f, thickness - 2f));
            prev = next;
        }
    }

    internal static float Hash01(int seed)
    {
        uint u = (uint)seed;
        u ^= u >> 16;
        u *= 0x7feb352du;
        u ^= u >> 15;
        u *= 0x846ca68bu;
        u ^= u >> 16;
        return (u & 0xFFFF) / 65535f;
    }

    internal static float SmoothStep(float a, float b, float x)
    {
        float t = MathHelper.Clamp((x - a) / MathF.Max(0.0001f, b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
