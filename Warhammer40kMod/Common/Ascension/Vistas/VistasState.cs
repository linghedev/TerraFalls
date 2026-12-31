using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Ascension;

internal readonly record struct VistasTheme(
    Color Ink,
    Color Shadow,
    Color Mid,
    Color Lit,
    Color Accent,
    Color Secondary,
    Color SkyTop,
    Color SkyMid,
    Color SkyHorizon,
    Color TileTint,
    Color BgTint);

internal enum VistasParticleKind : byte
{
    CityRain = 0,
    CityEmber = 1,
    CathedralMote = 2,
    WorksSteam = 3,
    WorksSpark = 4,
    HiveSpore = 5,
    TombGlyph = 6
}

internal struct VistasParticle
{
    public bool Active;
    public byte Site;
    public VistasParticleKind Kind;
    public Vector2 Pos;
    public Vector2 Vel;
    public float Life;
    public float MaxLife;
    public float Size;
    public float Phase;
    public byte Variant;
}

internal struct VistasWayfinderSnapshot
{
    public bool HasData;
    public bool InsideLandmark;
    public int Site;
    public int TargetFaction;
    public Vector2 TargetPos;
    public int ClearedInSite;
    public int TotalInSite;
    public bool AtPost;
    public int ActivePostFaction;
    public bool AllSiteCleared;
    public int TotalClearedAll;
    public int PlacedSites;
}

/// <summary>
/// Curated 3-value + hot-accent palettes for the 5 real landmarks following the
/// 2 screen pixels per logical pixel silhouette discipline, plus runtime state and capped particle pool.
/// </summary>
internal static class VistasPalette
{
    internal static readonly VistasTheme[] Themes =
    [
        // 0: Gothic City — storm basalt & wet slate, hot ember amber accent
        new VistasTheme(
            Ink: new Color(10, 11, 18),
            Shadow: new Color(24, 30, 46),
            Mid: new Color(52, 64, 88),
            Lit: new Color(114, 130, 158),
            Accent: new Color(246, 166, 62),
            Secondary: new Color(148, 184, 224),
            SkyTop: new Color(16, 20, 36),
            SkyMid: new Color(30, 38, 60),
            SkyHorizon: new Color(52, 62, 86),
            TileTint: new Color(128, 144, 178),
            BgTint: new Color(34, 42, 68)),

        // 1: Ornate Cathedral — deep sanctum plum & warm stone, sunlit gold accent
        new VistasTheme(
            Ink: new Color(16, 11, 20),
            Shadow: new Color(42, 31, 48),
            Mid: new Color(92, 74, 84),
            Lit: new Color(188, 160, 120),
            Accent: new Color(250, 220, 128),
            Secondary: new Color(230, 108, 126),
            SkyTop: new Color(24, 18, 34),
            SkyMid: new Color(56, 40, 58),
            SkyHorizon: new Color(116, 86, 76),
            TileTint: new Color(214, 192, 148),
            BgTint: new Color(68, 50, 62)),

        // 2: Factory Works — soot iron & weathered steel, molten forge orange accent
        new VistasTheme(
            Ink: new Color(14, 13, 15),
            Shadow: new Color(38, 34, 38),
            Mid: new Color(78, 70, 66),
            Lit: new Color(144, 128, 110),
            Accent: new Color(244, 122, 46),
            Secondary: new Color(204, 212, 216),
            SkyTop: new Color(22, 20, 24),
            SkyMid: new Color(48, 42, 40),
            SkyHorizon: new Color(96, 66, 46),
            TileTint: new Color(186, 152, 120),
            BgTint: new Color(54, 44, 38)),

        // 3: Organic Underground Hive — abyssal carmine chitin, bioluminescent spore magenta accent
        new VistasTheme(
            Ink: new Color(14, 9, 18),
            Shadow: new Color(44, 20, 42),
            Mid: new Color(96, 42, 78),
            Lit: new Color(160, 86, 122),
            Accent: new Color(218, 100, 244),
            Secondary: new Color(146, 224, 92),
            SkyTop: new Color(22, 10, 26),
            SkyMid: new Color(58, 22, 50),
            SkyHorizon: new Color(102, 40, 74),
            TileTint: new Color(162, 98, 142),
            BgTint: new Color(48, 20, 46)),

        // 4: Spatial Underground Tomb — obsidian basalt & verdigris, gauss emerald accent
        new VistasTheme(
            Ink: new Color(7, 14, 14),
            Shadow: new Color(17, 34, 36),
            Mid: new Color(34, 68, 66),
            Lit: new Color(78, 126, 116),
            Accent: new Color(78, 246, 162),
            Secondary: new Color(44, 188, 174),
            SkyTop: new Color(8, 18, 22),
            SkyMid: new Color(16, 40, 44),
            SkyHorizon: new Color(28, 76, 72),
            TileTint: new Color(108, 188, 158),
            BgTint: new Color(16, 44, 46))
    ];

    internal static ref readonly VistasTheme Get(int site)
        => ref Themes[(uint)site < Themes.Length ? site : 0];
}

internal static class VistasDraw
{
    internal static int Snap2(int v) => v & ~1;
    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    internal static float Hash(int seed)
    {
        uint x = (uint)seed;
        x ^= x >> 16;
        x *= 0x7feb352du;
        x ^= x >> 15;
        x *= 0x846ca68bu;
        x ^= x >> 16;
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    internal static float Frac(float v) => v - MathF.Floor(v);

    internal static Color Additive(Color c, float alpha)
    {
        if (alpha <= 0.002f) return default;
        return new Color(c.R, c.G, c.B, 0) * alpha;
    }

    internal static void ScreenRect(SpriteBatch sb, int x, int y, int w, int h, Color color)
    {
        if (w <= 0 || h <= 0 || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(Snap2(x), Snap2(y), Math.Max(2, Snap2(w)), Math.Max(2, Snap2(h))), color);
    }

    internal static void WorldRect(SpriteBatch sb, float wx, float wy, float w, float h, Color color)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float sx = Snap2(wx) - Main.screenPosition.X;
        float sy = Snap2(wy) - Main.screenPosition.Y;
        float sw = MathF.Max(2f, Snap2(w + 1f));
        float sh = MathF.Max(2f, Snap2(h + 1f));
        sb.Draw(TextureAssets.MagicPixel.Value, new Vector2(sx, sy), new Rectangle(0, 0, 1, 1),
            color, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    internal static void WorldBox(SpriteBatch sb, Vector2 center, float w, float h, Color color)
        => WorldRect(sb, center.X - w * 0.5f, center.Y - h * 0.5f, w, h, color);

    internal static void WorldLine(SpriteBatch sb, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 a = new(Snap2(from.X), Snap2(from.Y));
        Vector2 b = new(Snap2(to.X), Snap2(to.Y));
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.5f || thickness <= 0.2f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float t = MathF.Max(2f, Snap2(thickness + 1f));
        sb.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1),
            color, d.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, t), SpriteEffects.None, 0f);
    }

    internal static void ScreenLine(SpriteBatch sb, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 a = new(Snap2(from.X), Snap2(from.Y));
        Vector2 b = new(Snap2(to.X), Snap2(to.Y));
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.5f || thickness <= 0.2f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float t = MathF.Max(2f, Snap2(thickness + 1f));
        sb.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1),
            color, d.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, t), SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Per-world client runtime state for Module Vistas. Cleared cleanly on world load/unload and menu return.
/// </summary>
internal sealed class VistasRuntime
{
    internal const int MaxParticles = 136;
    internal const float InnerRadius = 920f;
    internal const float OuterRadius = 1720f;
    internal const float DiscoveryRadius = 1180f;
    internal const float ApproachRadius = 2650f;
    internal const int ToastDurationFirst = 240;   // 4.0s calm first discovery
    internal const int ToastDurationReturn = 155;  // 2.6s brief return whisper
    internal const int ReturnToastCooldown = 2700; // 45s away before a return whisper can re-trigger

    internal readonly float[] SiteWeights = new float[Conquest.Sites];
    internal readonly int[] LastLeftTick = new int[Conquest.Sites];
    internal readonly VistasParticle[] Particles = new VistasParticle[MaxParticles];
    internal readonly int[][] SiteFactions = new int[Conquest.Sites][];

    internal float ActiveWeight;
    internal int DominantSite = -1;
    internal int InsideSite = -1;
    internal bool BattleActive;
    internal float BattleCalm = 1f;
    internal float SkyPresence;
    internal int AnimTick;
    internal int WorldEnterGraceTicks;

    internal byte DiscoveredMask;
    internal int ToastSite = -1;
    internal int ToastTick;
    internal int ToastDuration;
    internal bool ToastIsFirst;

    internal float WayfinderAlpha;
    internal VistasWayfinderSnapshot Wayfinder;

    private bool _factionsIndexed;

    internal VistasRuntime()
    {
        for (int s = 0; s < Conquest.Sites; s++)
            SiteFactions[s] = Array.Empty<int>();
    }

    internal void EnsureFactionsIndexed()
    {
        if (_factionsIndexed) return;
        var buckets = new List<int>[Conquest.Sites];
        for (int s = 0; s < Conquest.Sites; s++)
            buckets[s] = new List<int>(8);

        for (int f = 0; f < Conquest.Factions; f++)
        {
            int home = Conquest.Home(f);
            if ((uint)home < Conquest.Sites)
                buckets[home].Add(f);
        }

        for (int s = 0; s < Conquest.Sites; s++)
            SiteFactions[s] = buckets[s].ToArray();

        _factionsIndexed = true;
    }

    internal void Reset(bool enteredWorld = false)
    {
        Array.Clear(SiteWeights);
        Array.Clear(LastLeftTick);
        Array.Clear(Particles);
        ActiveWeight = 0f;
        DominantSite = -1;
        InsideSite = -1;
        BattleActive = false;
        BattleCalm = 1f;
        SkyPresence = 0f;
        AnimTick = 0;
        WorldEnterGraceTicks = enteredWorld ? 340 : 0;
        DiscoveredMask = 0;
        ToastSite = -1;
        ToastTick = 0;
        ToastDuration = 0;
        ToastIsFirst = false;
        WayfinderAlpha = 0f;
        Wayfinder = default;
        for (int s = 0; s < Conquest.Sites; s++)
            LastLeftTick[s] = -ReturnToastCooldown;
    }

    internal bool HasActiveToast => ToastSite >= 0 && ToastTick > 0 && ToastTick < ToastDuration;

    internal float ToastAlpha
    {
        get
        {
            if (!HasActiveToast) return 0f;
            float fadeIn = MathHelper.Clamp(ToastTick / 22f, 0f, 1f);
            float fadeOut = MathHelper.Clamp((ToastDuration - ToastTick) / 34f, 0f, 1f);
            return Math.Min(fadeIn, fadeOut);
        }
    }

    internal int ActiveParticleBudget
    {
        get
        {
            int baseCap = VistasOptions.LowEffects ? 42 : MaxParticles;
            float scale = MathHelper.Clamp(VistasOptions.IntensityScale * BattleCalm, 0.18f, 1f);
            return Math.Max(12, (int)MathF.Round(baseCap * scale));
        }
    }
}
