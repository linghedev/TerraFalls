using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Original code-native pixel-mask sky spectacle for the Refraction Domain:
/// - Impossibly orbiting fractured ivory/sapphire/brass celestial telescope rings
/// - Stepped mechanical ticking runic escapement dial &amp; parallax observatory meridian ticks
/// - Articulated aperture shutter petals opening/folding through every phase to reveal
///   a huge ominous downward-gazing fractal eye
/// - Animated iridescent folding silhouette wings &amp; layered refracted broken crystal shards
/// - Pixel-sculpted Phase IV Allied Orbital Prism Relay vessel &amp; Counter-Convergence beam
/// Zero external files, zero SpriteBatch.Begin/End calls, dedicated-server safe, clean GPU cache disposal.
/// </summary>
internal static class RefractionOrrery
{
    private const int PixelScale = 2;

    // Extended Celestial Observatory Palette (harmonized with RefractionPalette)
    private static readonly Color Ink = RefractionPalette.Ink;
    private static readonly Color VoidDeep = new(8, 11, 26);
    private static readonly Color VoidMid = new(16, 24, 52);

    private static readonly Color IvoryShade = new(132, 144, 174);
    private static readonly Color IvoryMid = new(194, 202, 222);
    private static readonly Color IvoryLit = new(240, 238, 228);

    private static readonly Color BlueDeep = new(22, 36, 78);
    private static readonly Color BlueMid = new(48, 92, 168);
    private static readonly Color BlueLit = new(108, 194, 248);

    private static readonly Color BrassDark = new(112, 74, 28);
    private static readonly Color BrassMid = new(192, 142, 54);
    private static readonly Color BrassLit = new(246, 212, 116);

    private static readonly Color PrismViolet = new(176, 128, 250);
    private static readonly Color PrismMint = RefractionPalette.NegMint;
    private static readonly Color PrismCyan = RefractionPalette.CrystalBright;

    // Cached upsampled pixel-art masks (built lazily on client draw thread, disposed on Unload)
    private static Texture2D _outerRingTex;
    private static Texture2D _gimbalRingTex;
    private static Texture2D _runeWheelTex;
    private static Texture2D _shutterBladeTex;
    private static Texture2D _shutterGlowTex;
    private static Texture2D _eyeCoreTex;
    private static Texture2D _eyeGlowTex;
    private static Texture2D _wingTex;
    private static Texture2D _wingRimTex;
    private static Texture2D _shardSheetTex;
    private static Texture2D _relayShipTex;
    private static Texture2D _relayGlowTex;

    internal static void Release()
    {
        if (Main.dedServ) return;

        Texture2D t0 = _outerRingTex;
        Texture2D t1 = _gimbalRingTex;
        Texture2D t2 = _runeWheelTex;
        Texture2D t3 = _shutterBladeTex;
        Texture2D t4 = _shutterGlowTex;
        Texture2D t5 = _eyeCoreTex;
        Texture2D t6 = _eyeGlowTex;
        Texture2D t7 = _wingTex;
        Texture2D t8 = _wingRimTex;
        Texture2D t9 = _shardSheetTex;
        Texture2D t10 = _relayShipTex;
        Texture2D t11 = _relayGlowTex;

        _outerRingTex = null;
        _gimbalRingTex = null;
        _runeWheelTex = null;
        _shutterBladeTex = null;
        _shutterGlowTex = null;
        _eyeCoreTex = null;
        _eyeGlowTex = null;
        _wingTex = null;
        _wingRimTex = null;
        _shardSheetTex = null;
        _relayShipTex = null;
        _relayGlowTex = null;

        if (t0 != null || t1 != null || t2 != null || t3 != null || t4 != null || t5 != null
            || t6 != null || t7 != null || t8 != null || t9 != null || t10 != null || t11 != null)
        {
            Main.QueueMainThreadAction(() =>
            {
                t0?.Dispose();
                t1?.Dispose();
                t2?.Dispose();
                t3?.Dispose();
                t4?.Dispose();
                t5?.Dispose();
                t6?.Dispose();
                t7?.Dispose();
                t8?.Dispose();
                t9?.Dispose();
                t10?.Dispose();
                t11?.Dispose();
            });
        }
    }

    private static bool EnsureAssets()
    {
        if (Main.dedServ) return false;
        if (_outerRingTex != null && !_outerRingTex.IsDisposed
            && _gimbalRingTex != null && !_gimbalRingTex.IsDisposed
            && _runeWheelTex != null && !_runeWheelTex.IsDisposed
            && _shutterBladeTex != null && !_shutterBladeTex.IsDisposed
            && _shutterGlowTex != null && !_shutterGlowTex.IsDisposed
            && _eyeCoreTex != null && !_eyeCoreTex.IsDisposed
            && _eyeGlowTex != null && !_eyeGlowTex.IsDisposed
            && _wingTex != null && !_wingTex.IsDisposed
            && _wingRimTex != null && !_wingRimTex.IsDisposed
            && _shardSheetTex != null && !_shardSheetTex.IsDisposed
            && _relayShipTex != null && !_relayShipTex.IsDisposed
            && _relayGlowTex != null && !_relayGlowTex.IsDisposed)
        {
            return true;
        }

        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed) return false;

        Release();
        _outerRingTex = BuildOuterArmillary(gd);
        _gimbalRingTex = BuildGimbalRing(gd);
        _runeWheelTex = BuildRuneWheel(gd);
        BuildShutterPair(gd, out _shutterBladeTex, out _shutterGlowTex);
        BuildFractalEyePair(gd, out _eyeCoreTex, out _eyeGlowTex);
        BuildIridescentWingPair(gd, out _wingTex, out _wingRimTex);
        _shardSheetTex = BuildCrystalShardSheet(gd);
        BuildAlliedRelayPair(gd, out _relayShipTex, out _relayGlowTex);
        return true;
    }

    // =========================================================================
    // Main Sky Entry Point (Called strictly inside Terraria's CustomSky pass)
    // =========================================================================

    internal static void DrawSky(SpriteBatch sb, int w, int h, float step, float k, in RefractionSnapshot s)
    {
        if (Main.dedServ || k <= 0.01f) return;
        if (!EnsureAssets()) return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float camScroll = (Main.screenPosition.X + w * 0.5f) - s.Anchor.X;
        float parallax = MathHelper.Clamp(-camScroll * 0.032f, -w * 0.08f, w * 0.08f);

        // Compute distinct stage choreography metrics (scale, eye opening, wing unfolding, refraction shear)
        StageProfile profile = ComputeStageProfile(s);

        // 1. Stepped Celestial Observatory Sky Veil & Crisp Starfield
        DrawSkyDome(sb, w, h, step, k, camScroll, s, profile);

        // 2. Intricate Runic Parallax Horizon Arcs & Mechanical Ticking Verniers
        DrawParallaxRunicDome(sb, w, h, step, k, parallax, s, profile, reduced);

        // 3. Far-Depth Refracted Broken Crystal Shards & Faceted Sky Faults
        DrawLayeredCrystalShards(sb, w, h, step, k, parallax, s, profile, farLayer: true, reduced);

        // 4. Centerpiece: Colossal Eldritch Celestial Telescope-Orrery & Ominous Fractal Eye
        Vector2 orreryCenter = ComputeOrreryCenter(w, h, step, parallax, s, reduced);
        DrawCelestialOrrery(sb, w, h, step, k, orreryCenter, s, profile, reduced, flash);

        // 5. Mid-Depth Flanking Broken Crystal Shards (upper 60% of sky, preserving gameplay clarity)
        DrawLayeredCrystalShards(sb, w, h, step, k, parallax, s, profile, farLayer: false, reduced);

        // 6. Phase IV & OutroWon: Pixel-Sculpted Allied Orbital Prism Relay Vessel & Counter-Convergence
        if (s.Stage is RefractionStage.Phase4 or RefractionStage.OutroWon)
            DrawAlliedOrbitalRelay(sb, w, h, step, k, orreryCenter, s, reduced, flash);
    }

    private readonly struct StageProfile
    {
        public readonly float Presence;
        public readonly float Scale;
        public readonly float EyeOpen;
        public readonly float WingUnfold;
        public readonly float ShearOffset;
        public readonly float Iridescence;
        public readonly float HazardUrgency;
        public readonly float TickRate;
        public readonly bool ShowObliqueRing;

        public StageProfile(float presence, float scale, float eyeOpen, float wingUnfold,
            float shearOffset, float iridescence, float hazardUrgency, float tickRate, bool showObliqueRing)
        {
            Presence = presence;
            Scale = scale;
            EyeOpen = eyeOpen;
            WingUnfold = wingUnfold;
            ShearOffset = shearOffset;
            Iridescence = iridescence;
            HazardUrgency = hazardUrgency;
            TickRate = tickRate;
            ShowObliqueRing = showObliqueRing;
        }
    }

    private static StageProfile ComputeStageProfile(in RefractionSnapshot s)
    {
        float transEase = s.TransitionTick > 0
            ? 1f - MathHelper.Clamp(s.TransitionTick / 70f, 0f, 1f)
            : 1f;

        switch (s.Stage)
        {
            case RefractionStage.Intro:
            {
                float rise = RefractionDraw.SmoothStep(24f, 360f, s.StageTick);
                float slit = RefractionDraw.SmoothStep(160f, 430f, s.StageTick);
                return new StageProfile(
                    presence: 0.25f + 0.50f * rise,
                    scale: MathHelper.Lerp(0.54f, 0.66f, rise),
                    eyeOpen: 0.06f + 0.20f * slit,
                    wingUnfold: 0.10f + 0.24f * slit,
                    shearOffset: 0f,
                    iridescence: 0.28f,
                    hazardUrgency: 0f,
                    tickRate: 0.55f,
                    showObliqueRing: false);
            }
            case RefractionStage.Phase1:
                return new StageProfile(
                    presence: 0.78f,
                    scale: 0.72f,
                    eyeOpen: 0.42f,
                    wingUnfold: 0.44f,
                    shearOffset: 0f,
                    iridescence: 0.48f,
                    hazardUrgency: 0f,
                    tickRate: 0.75f,
                    showObliqueRing: false);

            case RefractionStage.Phase2:
            {
                float shear = s.PuzzleInverted ? 0f : 14f * transEase;
                return new StageProfile(
                    presence: 0.88f,
                    scale: MathHelper.Lerp(0.74f, 0.82f, transEase),
                    eyeOpen: s.PuzzleInverted ? 0.34f : 0.64f,
                    wingUnfold: s.PuzzleInverted ? 0.50f : 0.72f,
                    shearOffset: shear,
                    iridescence: 0.74f,
                    hazardUrgency: s.PuzzleTick is >= 20 and < 110 ? 0.35f : 0f,
                    tickRate: 1.0f,
                    showObliqueRing: false);
            }
            case RefractionStage.Phase3:
            {
                float lockUrgency = s.SkyBeamTick >= 121
                    ? 1f
                    : s.SkyBeamTick >= 79
                        ? 0.65f + 0.35f * ((s.SkyBeamTick - 79f) / 42f)
                        : s.SkyBeamTick > 0 ? 0.28f : 0.08f;
                return new StageProfile(
                    presence: 0.98f,
                    scale: MathHelper.Lerp(0.84f, 1.02f, transEase),
                    eyeOpen: s.AstrolabeStagger > 0 ? 0.52f : 0.92f,
                    wingUnfold: s.AstrolabeStagger > 0 ? 0.74f : 0.94f,
                    shearOffset: s.AstrolabeStagger > 0 ? 10f : 0f,
                    iridescence: 0.90f,
                    hazardUrgency: s.AstrolabeStagger > 0 ? 0f : lockUrgency,
                    tickRate: 1.35f,
                    showObliqueRing: true);
            }
            case RefractionStage.Phase4:
            {
                float countdownRatio = s.AnnihilationMax > 0
                    ? 1f - MathHelper.Clamp(s.AnnihilationTicks / (float)s.AnnihilationMax, 0f, 1f)
                    : 0.5f;
                float urgency = s.CounterFireTick > 0
                    ? 0f
                    : MathHelper.Clamp(0.32f + countdownRatio * 0.68f, 0f, 1f);
                return new StageProfile(
                    presence: 1f,
                    scale: 1.08f,
                    eyeOpen: s.CounterFireTick > 0 ? 0.45f : 1f,
                    wingUnfold: s.CounterFireTick > 0 ? 0.80f : 1.06f,
                    shearOffset: s.CounterFireTick > 0 ? 16f : 4f * countdownRatio,
                    iridescence: 1f,
                    hazardUrgency: urgency,
                    tickRate: 1.75f,
                    showObliqueRing: true);
            }
            case RefractionStage.OutroWon:
            {
                float dissolve = 1f - MathHelper.Clamp(s.StageTick / 165f, 0f, 1f);
                return new StageProfile(
                    presence: dissolve,
                    scale: MathHelper.Lerp(0.62f, 1.04f, dissolve),
                    eyeOpen: 0.12f * dissolve,
                    wingUnfold: 0.18f * dissolve,
                    shearOffset: (1f - dissolve) * 28f,
                    iridescence: 0.45f * dissolve,
                    hazardUrgency: 0f,
                    tickRate: 0.3f,
                    showObliqueRing: dissolve > 0.35f);
            }
            default:
                return new StageProfile(0.45f, 0.70f, 0.25f, 0.30f, 0f, 0.3f, 0f, 0.4f, false);
        }
    }

    private static Vector2 ComputeOrreryCenter(int w, int h, float step, float parallax, in RefractionSnapshot s, bool reduced)
    {
        float cx = w * 0.5f + s.AstrolabeOrbit * (w * 0.15f) + parallax * 0.85f;
        float cy = MathHelper.Clamp(h * 0.255f + MathF.Sin(s.AstrolabeAngle * 0.7f) * 12f, h * 0.19f, h * 0.31f);

        if (!reduced && (s.AstrolabeStagger > 0 || s.CounterFireTick > 0))
        {
            int q = s.TotalTick / 3;
            float mag = s.CounterFireTick > 0 ? 11f : 8f;
            cx += (RefractionDraw.Hash01(q * 31 + 7) - 0.5f) * mag;
            cy += (RefractionDraw.Hash01(q * 59 + 13) - 0.5f) * (mag * 0.65f);
        }

        return new Vector2(RefractionDraw.SnapGrid(cx, step), RefractionDraw.SnapGrid(cy, step));
    }

    // =========================================================================
    // 1. Stepped Celestial Observatory Sky Dome & Starfield
    // =========================================================================

    private static void DrawSkyDome(SpriteBatch sb, int w, int h, float step, float k, float camScroll,
        in RefractionSnapshot s, in StageProfile profile)
    {
        const int bands = 28;
        float maxY = h * 0.70f;
        float bandH = maxY / bands;

        Color top;
        Color mid;
        switch (s.Stage)
        {
            case RefractionStage.Phase2:
                top = new Color(6, 14, 28);
                mid = new Color(16, 38, 62);
                break;
            case RefractionStage.Phase3:
                top = new Color(7, 9, 26);
                mid = new Color(20, 32, 74);
                break;
            case RefractionStage.Phase4:
                top = Color.Lerp(new Color(8, 10, 28), new Color(24, 10, 28), profile.HazardUrgency * 0.55f);
                mid = Color.Lerp(new Color(22, 34, 74), new Color(46, 22, 56), profile.HazardUrgency * 0.45f);
                break;
            case RefractionStage.OutroWon:
                top = new Color(10, 18, 38);
                mid = new Color(34, 48, 80);
                break;
            default:
                top = VoidDeep;
                mid = VoidMid;
                break;
        }

        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float alpha = k * 0.74f * MathF.Pow(1f - v, 1.22f);
            if (alpha <= 0.01f) continue;
            Color c = Color.Lerp(top, mid, v * 0.85f) * alpha;
            int y0 = (int)(i * bandH);
            int y1 = (int)((i + 1) * bandH) + 1;
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, y0, w, Math.Max(1, y1 - y0)), c);
        }

        // Crisp 2x2 / 4x4 geometric observatory stars with parallax twinkle
        int stars = BattleEffects.Reduced ? 18 : 38;
        float starScroll = camScroll * 0.024f;
        for (int i = 0; i < stars; i++)
        {
            float sx = ((RefractionDraw.Hash01(i * 73 + 5) * w - starScroll) % w + w) % w;
            float sy = (0.03f + RefractionDraw.Hash01(i * 131 + 11) * 0.48f) * h;
            float tw = 0.52f + 0.48f * MathF.Sin(s.TotalTick * 0.035f + i * 2.1f);
            Color col = (i % 5 == 0) ? BrassLit : (i % 3 == 0) ? IvoryLit : PrismCyan;
            float a = k * 0.76f * tw;
            if (i % 7 == 0)
            {
                // Crisp 4-point pixel star
                RefractionDraw.ScreenRect(sb, sx - step, sy, step * 3f, step, col * a, step);
                RefractionDraw.ScreenRect(sb, sx, sy - step, step, step * 3f, col * a, step);
            }
            else
            {
                RefractionDraw.ScreenRect(sb, sx, sy, step, step, col * a, step);
            }
        }
    }

    // =========================================================================
    // 2. Intricate Runic Parallax Horizon Arcs & Mechanical Ticking Verniers
    // =========================================================================

    private static void DrawParallaxRunicDome(SpriteBatch sb, int w, int h, float step, float k,
        float parallax, in RefractionSnapshot s, in StageProfile profile, bool reduced)
    {
        float alpha = k * profile.Presence * 0.52f;
        if (alpha <= 0.02f) return;

        // Sweeping far-sky celestial zenith arc with stepped ticking degree marks (low contrast so foreground pops)
        Vector2 domePivot = new(w * 0.5f + parallax * 0.25f, h * 0.94f);
        float domeRx = w * 0.56f;
        float domeRy = h * 0.84f;

        Color arcInk = Ink * (alpha * 0.75f);
        Color arcBrass = Color.Lerp(BlueMid, BrassMid, s.Stage >= RefractionStage.Phase3 ? 0.55f : 0.25f) * (alpha * 0.72f);
        Color tickCol = Color.Lerp(IvoryMid, BrassLit, profile.Iridescence * 0.5f) * (alpha * 0.88f);

        // Two concentric stepped astrolabe meridian arcs sweeping across upper sky
        RefractionDraw.ScreenArc(sb, domePivot, domeRx, domeRy, -2.52f, 1.90f, arcInk, step * 2f, 20, step);
        RefractionDraw.ScreenArc(sb, domePivot, domeRx, domeRy, -2.52f, 1.90f, arcBrass, step, 20, step);

        if (!reduced)
        {
            RefractionDraw.ScreenArc(sb, domePivot, domeRx * 0.84f, domeRy * 0.84f, -2.44f, 1.74f,
                BlueMid * (alpha * 0.45f), step, 18, step);
        }

        // Mechanical stepped ticking vernier indices gliding along the upper celestial arc
        float steppedTick = SteppedClockAngle(s.TotalTick, periodTicks: 24f, stepRadians: 0.055f) * profile.TickRate;
        int tickCount = reduced ? 10 : 18;
        for (int i = 0; i < tickCount; i++)
        {
            float baseA = -2.46f + (i / (float)(tickCount - 1)) * 1.78f;
            float a = baseA + MathF.Sin(steppedTick) * 0.045f;
            bool major = (i % 3 == 0);
            Vector2 pInner = domePivot + new Vector2(MathF.Cos(a) * (domeRx * (major ? 0.94f : 0.97f)),
                MathF.Sin(a) * (domeRy * (major ? 0.94f : 0.97f)));
            Vector2 pOuter = domePivot + new Vector2(MathF.Cos(a) * (domeRx * (major ? 1.03f : 1.015f)),
                MathF.Sin(a) * (domeRy * (major ? 1.03f : 1.015f)));
            if (pOuter.Y > h * 0.56f) continue;

            RefractionDraw.ScreenLine(sb, pInner, pOuter, major ? tickCol : arcBrass, step, step);
            if (major && !reduced)
            {
                // Tiny 2x2 runic pip floating beside major vernier ticks
                Vector2 pip = domePivot + new Vector2(MathF.Cos(a) * (domeRx * 0.91f), MathF.Sin(a) * (domeRy * 0.91f));
                RefractionDraw.ScreenBox(sb, pip, step * 2f, step * 2f, Ink * (alpha * 0.9f), step);
                RefractionDraw.ScreenBox(sb, pip, step, step, (i % 2 == 0 ? BrassLit : PrismCyan) * alpha, step);
            }
        }

        // Flanking vertical parallax vernier ruler columns on left & right sky margins (Phase II+)
        if (s.Stage >= RefractionStage.Phase2)
        {
            float rulerAlpha = alpha * (s.Stage == RefractionStage.Phase2 ? 0.78f : 0.92f);
            float scrollTicks = (SteppedClockAngle(s.TotalTick, 20f, 1f) * 8f) % 24f;
            for (int side = -1; side <= 1; side += 2)
            {
                float rx = RefractionDraw.SnapGrid(w * (side < 0 ? 0.075f : 0.925f) + parallax * 0.45f, step);
                float topY = h * 0.07f;
                float botY = h * 0.50f;
                RefractionDraw.ScreenLine(sb, new Vector2(rx, topY), new Vector2(rx, botY),
                    BlueMid * (rulerAlpha * 0.55f), step, step);

                int marks = reduced ? 5 : 9;
                for (int m = 0; m < marks; m++)
                {
                    float my = topY + ((m * 26f + scrollTicks) % (botY - topY));
                    float len = (m % 3 == 0) ? step * 5f : step * 2.5f;
                    Color mc = (m % 3 == 0) ? (s.Stage == RefractionStage.Phase2 ? PrismMint : BrassLit) : IvoryShade;
                    RefractionDraw.ScreenLine(sb, new Vector2(rx, my), new Vector2(rx - side * len, my),
                        mc * rulerAlpha, step, step);
                }
            }
        }
    }

    // =========================================================================
    // 3. Layered Refracted Broken Crystal Shards & Faceted Sky Faults
    // =========================================================================

    private static void DrawLayeredCrystalShards(SpriteBatch sb, int w, int h, float step, float k,
        float parallax, in RefractionSnapshot s, in StageProfile profile, bool farLayer, bool reduced)
    {
        float alpha = k * profile.Presence;
        if (alpha <= 0.02f) return;

        // Faceted sky fracture slivers (far layer only) — crisp stepped shards instead of thin zigzag wires
        if (farLayer)
        {
            int cracks = reduced ? 3 : 6;
            Color faultRim = s.Stage == RefractionStage.Phase2
                ? PrismMint
                : s.Stage == RefractionStage.Phase4 && profile.HazardUrgency > 0.55f
                    ? RefractionPalette.HazardBright
                    : PrismCyan;

            for (int i = 0; i < cracks; i++)
            {
                float xNorm = 0.11f + (i / (float)Math.Max(1, cracks - 1)) * 0.78f;
                float x0 = w * xNorm + parallax * (0.28f + (i % 2) * 0.18f);
                float y0 = h * (0.02f + (i % 3) * 0.025f);
                float dirX = xNorm < 0.5f ? 1f : -1f;
                Vector2 p = new(x0, y0);

                for (int seg = 0; seg < 3; seg++)
                {
                    float dx = dirX * (w * 0.018f) + (RefractionDraw.Hash01(i * 37 + seg * 19) - 0.5f) * (w * 0.045f);
                    float dy = h * (0.055f + seg * 0.028f);
                    Vector2 next = p + new Vector2(dx, dy);
                    float thick = Math.Max(step, (3 - seg) * step);
                    RefractionDraw.ScreenLine(sb, p, next, Ink * (0.58f * alpha), thick + step * 2f, step);
                    RefractionDraw.ScreenLine(sb, p, next, BlueDeep * (0.62f * alpha), thick, step);
                    RefractionDraw.ScreenLine(sb, p, next, faultRim * (0.36f * alpha), step, step);
                    p = next;
                }
            }
        }

        // Layered drifting broken crystal shard sprites (3 distinct pixel-sculpted variants)
        int count = farLayer
            ? (reduced ? 4 : 8)
            : (s.Stage >= RefractionStage.Phase2 ? (reduced ? 4 : 8) : (reduced ? 2 : 4));

        int frameW = _shardSheetTex.Width / 3;
        int frameH = _shardSheetTex.Height;
        Vector2 origin = new(frameW * 0.5f, frameH * 0.5f);

        for (int i = 0; i < count; i++)
        {
            int seed = (farLayer ? 101 : 313) + i * 47;
            // Distribute shards to left/right flanks so center stays legible and lower arena stays clear
            bool leftSide = (i % 2 == 0);
            float lane = RefractionDraw.Hash01(seed + 3);
            float xFrac = leftSide
                ? MathHelper.Lerp(0.06f, 0.34f, lane)
                : MathHelper.Lerp(0.66f, 0.94f, lane);
            float yFrac = MathHelper.Lerp(farLayer ? 0.11f : 0.14f, farLayer ? 0.44f : 0.50f, RefractionDraw.Hash01(seed + 11));

            float depthPar = farLayer ? 0.32f : 0.72f;
            float bob = MathF.Sin(s.TotalTick * (0.016f + (i % 3) * 0.005f) + i * 1.7f) * (farLayer ? 6f : 11f);
            float shearX = s.Stage == RefractionStage.Phase2 && !s.PuzzleInverted
                ? (leftSide ? -profile.ShearOffset * 0.8f : profile.ShearOffset * 0.8f)
                : 0f;

            Vector2 pos = new(
                RefractionDraw.SnapGrid(w * xFrac + parallax * depthPar + shearX, step),
                RefractionDraw.SnapGrid(h * yFrac + bob, step));

            int variant = i % 3;
            Rectangle src = new(variant * frameW, 0, frameW, frameH);
            float baseScale = (farLayer ? 0.38f : 0.58f) * (0.82f + 0.34f * RefractionDraw.Hash01(seed + 23))
                * (step * 0.5f) * MathHelper.Lerp(0.85f, 1.08f, profile.Scale - 0.5f);
            float tilt = (RefractionDraw.Hash01(seed + 31) - 0.5f) * 0.65f
                + MathF.Sin(s.TotalTick * 0.012f + i) * 0.08f;

            // Far layer stays atmospheric dark sapphire; mid layer catches iridescent rim tint
            Color tint = farLayer
                ? Color.Lerp(new Color(88, 124, 186), IvoryShade, 0.25f) * (0.48f * alpha)
                : Color.Lerp(Color.White, IridescentColor(s.TotalTick * 0.02f + i * 0.9f, profile.HazardUrgency), 0.22f)
                    * (0.82f * alpha);

            sb.Draw(_shardSheetTex, pos, src, tint, tilt, origin, new Vector2(baseScale, baseScale),
                leftSide ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
        }
    }

    // =========================================================================
    // 4. Colossal Eldritch Celestial Telescope-Orrery & Ominous Fractal Eye
    // =========================================================================

    private static void DrawCelestialOrrery(SpriteBatch sb, int w, int h, float step, float k,
        Vector2 center, in RefractionSnapshot s, in StageProfile profile, bool reduced, float flash)
    {
        float alpha = k * profile.Presence;
        if (alpha <= 0.02f) return;

        // Responsive sizing tuned so the colossal orrery dominates the upper sky without crowding the floor
        float targetDiameter = MathHelper.Clamp(MathF.Min(w * 0.42f, h * 0.58f), 220f, 440f) * profile.Scale;
        float texScale = targetDiameter / _outerRingTex.Width;
        float ang = s.AstrolabeAngle;
        bool staggered = s.AstrolabeStagger > 0 || s.CounterFireTick > 0;
        bool danger = profile.HazardUrgency >= 0.45f;

        Color iridA = IridescentColor(s.TotalTick * 0.026f, profile.HazardUrgency);
        Color iridB = IridescentColor(s.TotalTick * 0.026f + 2.1f, profile.HazardUrgency);

        // Stepped mechanical clockwork rotation for ticking runic dial
        float runeTickAngle = SteppedClockAngle(s.TotalTick, periodTicks: 18f, stepRadians: MathHelper.TwoPi / 24f)
            * profile.TickRate;

        // Split shear vectors for Phase II Negative Space visual identity
        Vector2 upperShift = new(-profile.ShearOffset, -profile.ShearOffset * 0.22f);
        Vector2 lowerShift = new(profile.ShearOffset, profile.ShearOffset * 0.22f);

        // --- Layer 4a: Animated Iridescent Folding Silhouette Wings (behind rings) ---
        DrawFoldingSilhouetteWings(sb, center, texScale, alpha, s, profile, upperShift, lowerShift, iridA, iridB, reduced, flash);

        // --- Layer 4b: Back Impossibly Orbiting Outer Armillary Ring ---
        Vector2 outerOrigin = new(_outerRingTex.Width * 0.5f, _outerRingTex.Height * 0.5f);
        float outerTilt = MathF.Sin(ang * 0.36f) * 0.24f;
        float outerFlatten = 0.62f + 0.08f * MathF.Cos(ang * 0.48f);
        Color outerTint = staggered
            ? Color.Lerp(Color.White, PrismCyan, 0.38f) * alpha
            : danger
                ? Color.Lerp(Color.White, RefractionPalette.HazardBright, 0.24f) * alpha
                : Color.White * alpha;

        // Draw subtle dark-ink depth shadow behind outer ring for crisp silhouette punch
        sb.Draw(_outerRingTex, center + upperShift * 0.45f + new Vector2(0f, step * 2f), null,
            Ink * (0.45f * alpha), outerTilt + ang * 0.22f, outerOrigin,
            new Vector2(texScale * 1.02f, texScale * outerFlatten * 1.02f), SpriteEffects.None, 0f);
        sb.Draw(_outerRingTex, center + upperShift * 0.45f, null,
            outerTint, outerTilt + ang * 0.22f, outerOrigin,
            new Vector2(texScale, texScale * outerFlatten), SpriteEffects.None, 0f);

        // --- Layer 4c: Phase III-IV Oblique Equatorial Prism Gimbal (3rd impossible axis!) ---
        if (profile.ShowObliqueRing)
        {
            Vector2 gimOrigin = new(_gimbalRingTex.Width * 0.5f, _gimbalRingTex.Height * 0.5f);
            float obScale = texScale * 1.18f;
            float obTilt = -0.58f + MathF.Sin(ang * 0.42f) * 0.14f;
            sb.Draw(_gimbalRingTex, center, null,
                Color.Lerp(IvoryMid, iridB, 0.35f) * (0.86f * alpha),
                obTilt - ang * 0.46f, gimOrigin,
                new Vector2(obScale * 1.14f, obScale * 0.34f), SpriteEffects.None, 0f);
        }

        // --- Layer 4d: Stepped Mechanical Ticking Runic Escapement Wheel ---
        Vector2 runeOrigin = new(_runeWheelTex.Width * 0.5f, _runeWheelTex.Height * 0.5f);
        float runeScale = texScale * 0.94f;
        Color runeTint = staggered
            ? RefractionPalette.GoldBright * alpha
            : Color.Lerp(Color.White, BrassLit, profile.HazardUrgency * 0.25f) * (0.94f * alpha);
        sb.Draw(_runeWheelTex, center, null, runeTint, runeTickAngle, runeOrigin,
            new Vector2(runeScale, runeScale * 0.92f), SpriteEffects.None, 0f);

        // --- Layer 4e: Ominous Downward-Gazing Fractal Eye Core ---
        DrawOminousFractalEye(sb, w, h, step, center, texScale, alpha, s, profile, iridA, staggered, danger, reduced, flash);

        // --- Layer 4f: Articulated Telescope Aperture Shutter Petals (open/fold through phases!) ---
        DrawApertureShutters(sb, center, texScale, alpha, s, profile, iridA, iridB, staggered, reduced, flash);

        // --- Layer 4g: Front Counter-Rotating Impossible Vertical Gimbal Ring (interlocks in front!) ---
        Vector2 frontGimOrigin = new(_gimbalRingTex.Width * 0.5f, _gimbalRingTex.Height * 0.5f);
        float frontScale = texScale * 0.96f;
        float frontTilt = 0.22f + MathF.Cos(ang * 0.52f) * 0.18f;
        Color frontTint = staggered
            ? PrismCyan * alpha
            : Color.Lerp(Color.White, BlueLit, 0.15f) * (0.95f * alpha);
        sb.Draw(_gimbalRingTex, center + lowerShift * 0.45f, null, frontTint,
            frontTilt - ang * 0.65f, frontGimOrigin,
            new Vector2(frontScale * 0.58f, frontScale * 0.98f), SpriteEffects.None, 0f);

        // Orbiting faceted brass/prism vernier satellites riding the outer armillary ellipse
        int nodes = reduced ? 4 : 6;
        float orbitRx = targetDiameter * 0.49f;
        float orbitRy = orbitRx * outerFlatten;
        for (int i = 0; i < nodes; i++)
        {
            float na = ang * 0.85f + i * (MathHelper.TwoPi / nodes);
            Vector2 local = new(MathF.Cos(na) * orbitRx, MathF.Sin(na) * orbitRy);
            Vector2 rotated = local.RotatedBy(outerTilt);
            Vector2 satPos = center + rotated;
            float depthScale = 0.72f + 0.28f * MathF.Sin(na);
            Color satFill = (i % 2 == 0) ? BrassMid : BlueLit;
            Color satHot = danger ? RefractionPalette.HazardBright : (i % 2 == 0 ? BrassLit : PrismCyan);
            RefractionDraw.ScreenDiamond(sb, satPos, step * 2.6f * depthScale, step * 3.8f * depthScale,
                Ink * alpha, satFill * alpha, satHot * alpha, step);
        }

        // --- Layer 4h: Phase III Focused Sky-Space Telescope Lance Throat ---
        if (s.SkyBeamTick > 0)
        {
            Vector2 targetSky = RefractionDraw.WorldToSky(s.SkyBeamTarget);
            float charge = MathHelper.Clamp(s.SkyBeamTick / 120f, 0f, 1f);
            bool firing = s.SkyBeamTick >= 121;
            Color beamCol = firing
                ? RefractionPalette.HazardBright
                : (s.SkyBeamTick >= 79 ? RefractionPalette.GoldBright : PrismCyan);
            float thick = firing ? step * 8f : step * (1.5f + charge * 2.5f);
            Vector2 beamEnd = Vector2.Lerp(center, targetSky, firing ? 1f : 0.78f);

            // Dark ink border + bright beam + hot core
            RefractionDraw.ScreenLine(sb, center, beamEnd, Ink * ((firing ? 0.82f : 0.45f) * alpha), thick + step * 3f, step);
            RefractionDraw.ScreenLine(sb, center, beamEnd, beamCol * ((firing ? 0.95f : 0.48f + 0.4f * charge) * alpha), thick, step);
            if (firing)
                RefractionDraw.ScreenLine(sb, center, beamEnd, RefractionPalette.GoldHot * alpha, Math.Max(step, thick * 0.42f), step);

            // Focusing brass aperture reticle rings descending along the lance throat
            Vector2 dir = (beamEnd - center);
            float dist = dir.Length();
            if (dist > 32f)
            {
                dir /= dist;
                for (int r = 1; r <= 2; r++)
                {
                    Vector2 ringPos = center + dir * (targetDiameter * (0.20f + r * 0.14f));
                    float rr = step * (firing ? 11f - r * 2f : 8f - r * 1.5f);
                    RefractionDraw.ScreenArc(sb, ringPos, rr, rr * 0.46f, 0f, MathHelper.TwoPi,
                        Ink * (0.85f * alpha), step * 2f, 12, step);
                    RefractionDraw.ScreenArc(sb, ringPos, rr, rr * 0.46f, 0f, MathHelper.TwoPi,
                        beamCol * (0.92f * alpha), step, 12, step);
                }
            }
        }
    }

    private static void DrawFoldingSilhouetteWings(SpriteBatch sb, Vector2 center, float texScale, float alpha,
        in RefractionSnapshot s, in StageProfile profile, Vector2 upperShift, Vector2 lowerShift,
        Color iridA, Color iridB, bool reduced, float flash)
    {
        float unfold = profile.WingUnfold;
        if (unfold <= 0.04f) return;

        // Hinge near inner root of _wingTex (logical x=10, y=44 -> pixel x=20, y=88)
        Vector2 originL = new(10 * PixelScale, 44 * PixelScale);
        Vector2 originR = new(_wingTex.Width - 10 * PixelScale, 44 * PixelScale);
        float breath = MathF.Sin(s.TotalTick * 0.032f) * 0.06f;

        // 2 mirrored tiers (upper grand fan + lower secondary crystal pinion)
        for (int tier = 0; tier < 2; tier++)
        {
            if (tier == 1 && unfold < 0.35f) continue;

            float tierUnfold = tier == 0 ? unfold : MathHelper.Clamp((unfold - 0.30f) / 0.70f, 0f, 1f);
            float wScale = texScale * (tier == 0 ? 1.05f : 0.78f) * MathHelper.Lerp(0.55f, 1.06f, tierUnfold);
            float foldAngle = tier == 0
                ? MathHelper.Lerp(-1.12f, -0.22f, tierUnfold) + breath
                : MathHelper.Lerp(1.05f, 0.34f, tierUnfold) - breath * 0.8f;

            Vector2 tierShift = tier == 0 ? upperShift : lowerShift;
            float offsetX = texScale * _outerRingTex.Width * (tier == 0 ? 0.24f : 0.19f) * MathHelper.Lerp(0.45f, 1f, tierUnfold);
            float offsetY = texScale * _outerRingTex.Height * (tier == 0 ? -0.05f : 0.08f);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 hinge = center + tierShift + new Vector2(side * offsetX, offsetY);
                float rot = side > 0 ? foldAngle : -foldAngle;
                SpriteEffects fx = side > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
                Vector2 orig = side > 0 ? originL : originR;

                // Phase IV subtle iridescent chromatic refraction echo (disabled in Reduced mode)
                if (!reduced && profile.Iridescence >= 0.85f)
                {
                    Vector2 echoPos = hinge + new Vector2(side * 10f, -4f);
                    Color echoCol = (tier == 0 ? iridB : iridA) * (0.24f * alpha * flash);
                    sb.Draw(_wingRimTex, echoPos, null, echoCol, rot + side * 0.06f, orig,
                        new Vector2(wScale * 1.05f, wScale * 1.05f), fx, 0f);
                }

                Color baseTint = Color.Lerp(new Color(188, 204, 232), Color.White, tierUnfold) * (0.90f * alpha);
                sb.Draw(_wingTex, hinge, null, baseTint, rot, orig, new Vector2(wScale, wScale), fx, 0f);

                Color rimCol = (tier == 0 ? iridA : iridB) * (alpha * (0.58f + 0.36f * profile.Iridescence) * (0.65f + 0.35f * flash));
                sb.Draw(_wingRimTex, hinge, null, rimCol, rot, orig, new Vector2(wScale, wScale), fx, 0f);
            }
        }
    }

    private static void DrawOminousFractalEye(SpriteBatch sb, int w, int h, float step, Vector2 center,
        float texScale, float alpha, in RefractionSnapshot s, in StageProfile profile,
        Color iridA, bool staggered, bool danger, bool reduced, float flash)
    {
        float open = profile.EyeOpen;
        if (open <= 0.03f) return;

        Vector2 eyeOrigin = new(_eyeCoreTex.Width * 0.5f, _eyeCoreTex.Height * 0.5f);
        float eyeScaleX = texScale * MathHelper.Lerp(0.62f, 1.06f, open);
        float eyeScaleY = texScale * MathHelper.Lerp(0.18f, 1.04f, open);
        float slowSpin = s.AstrolabeAngle * 0.35f;

        // 1. Sculpted dark-inked sclera & faceted fractal iris base
        sb.Draw(_eyeCoreTex, center, null, Color.White * alpha, slowSpin, eyeOrigin,
            new Vector2(eyeScaleX, eyeScaleY), SpriteEffects.None, 0f);

        // 2. Counter-rotating fractal iris glow veins (shifts sapphire -> mint -> gold -> rose-crimson!)
        Color glowTint = staggered
            ? RefractionPalette.GoldBright
            : danger
                ? Color.Lerp(RefractionPalette.HazardMid, RefractionPalette.GoldBright, 0.25f)
                : s.Stage == RefractionStage.Phase2
                    ? PrismMint
                    : Color.Lerp(PrismCyan, iridA, profile.Iridescence * 0.55f);

        sb.Draw(_eyeGlowTex, center, null, glowTint * (alpha * (0.72f + 0.28f * flash)), -slowSpin * 1.4f, eyeOrigin,
            new Vector2(eyeScaleX, eyeScaleY), SpriteEffects.None, 0f);

        // 3. Living downward-gazing fractal pupil (tracks SkyBeamTarget or LocalPlayer below!)
        Vector2 gazeTarget = s.SkyBeamTick > 0
            ? RefractionDraw.WorldToSky(s.SkyBeamTarget)
            : (Main.LocalPlayer != null && Main.LocalPlayer.active
                ? RefractionDraw.WorldToSky(Main.LocalPlayer.Center)
                : new Vector2(w * 0.5f, h * 0.72f));

        Vector2 toTarget = gazeTarget - center;
        float dist = toTarget.Length();
        Vector2 gazeDir = dist > 8f ? toTarget / dist : Vector2.UnitY;
        // Bias subtly downward so the eye always feels ominously peering down at the arena
        gazeDir = Vector2.Normalize(gazeDir + new Vector2(0f, 0.35f));

        float maxShift = _eyeCoreTex.Width * 0.14f * eyeScaleX;
        Vector2 pupilPos = new(
            RefractionDraw.SnapGrid(center.X + gazeDir.X * maxShift, step),
            RefractionDraw.SnapGrid(center.Y + gazeDir.Y * maxShift * MathHelper.Clamp(open, 0.25f, 1f), step));

        // Constrict pupil into a razor-sharp targeting slit during beam lock or Phase IV urgency
        float constrict = (s.SkyBeamTick >= 79 || (s.Stage == RefractionStage.Phase4 && profile.HazardUrgency > 0.6f))
            ? 0.62f
            : 1f;
        float slitH = Math.Max(step * 4f, _eyeCoreTex.Height * 0.27f * eyeScaleY);
        float slitW = Math.Max(step * 2f, _eyeCoreTex.Width * 0.14f * eyeScaleX * constrict);

        // Recursive fractal nested diamonds forming the ominous pupil
        Color outerIris = danger ? RefractionPalette.HazardDark : BlueDeep;
        Color midIris = staggered ? RefractionPalette.GoldBright : (danger ? RefractionPalette.HazardBright : PrismCyan);
        Color coreSpark = danger ? RefractionPalette.GoldHot : RefractionPalette.CrystalCore;

        RefractionDraw.ScreenDiamond(sb, pupilPos, slitW * 1.45f, slitH * 1.18f,
            Ink * alpha, outerIris * alpha, midIris * alpha, step);
        RefractionDraw.ScreenDiamond(sb, pupilPos, slitW * 0.68f, slitH * 0.88f,
            Ink * alpha, Ink * alpha, coreSpark * (alpha * (0.8f + 0.2f * flash)), step);

        // Pinpoint luminous horizontal/vertical optical reticle slit inside the void pupil
        RefractionDraw.ScreenBox(sb, pupilPos, step, Math.Max(step * 3f, slitH * 0.72f), coreSpark * alpha, step);
        if (!reduced && open > 0.55f)
        {
            RefractionDraw.ScreenBox(sb, pupilPos, Math.Max(step * 3f, slitW * 0.9f), step,
                (danger ? RefractionPalette.HazardBright : BrassLit) * (0.85f * alpha), step);
        }
    }

    private static void DrawApertureShutters(SpriteBatch sb, Vector2 center, float texScale, float alpha,
        in RefractionSnapshot s, in StageProfile profile, Color iridA, Color iridB, bool staggered,
        bool reduced, float flash)
    {
        int bladeCount = 8;
        Vector2 bladeOrigin = new(_shutterBladeTex.Width * 0.5f, _shutterBladeTex.Height - 10 * PixelScale);
        float bScale = texScale * 0.72f;

        // Shutter petals fold tightly shut in Intro and bloom progressively outward across phases like a mechanical iris
        float open = profile.EyeOpen;
        // Inward optical focus clamp during Phase III beam lock (79..120)
        if (s.SkyBeamTick is >= 79 and <= 120)
            open = MathHelper.Lerp(open, 0.72f, (s.SkyBeamTick - 79f) / 41f);

        float ringRadius = _eyeCoreTex.Width * texScale * MathHelper.Lerp(0.42f, 0.56f, open);
        float tiltOffset = MathHelper.Lerp(2.86f, 0.24f, open);
        float baseRot = s.AstrolabeAngle * 0.28f;

        for (int i = 0; i < bladeCount; i++)
        {
            float a = baseRot + i * (MathHelper.TwoPi / bladeCount);
            float rattle = staggered ? MathF.Sin(s.TotalTick * 0.9f + i * 2f) * 0.12f : 0f;
            Vector2 pivot = center + a.ToRotationVector2() * ringRadius;
            // Point petal tangentially inward when closed, radially outward as aperture blooms open
            float rot = a + MathHelper.PiOver2 + tiltOffset + rattle;

            Color bodyTint = (i % 2 == 0 ? Color.White : new Color(218, 226, 244)) * alpha;
            sb.Draw(_shutterBladeTex, pivot, null, bodyTint, rot, bladeOrigin,
                new Vector2(bScale, bScale), SpriteEffects.None, 0f);

            if (!reduced || i % 2 == 0)
            {
                Color edgeTint = (i % 2 == 0 ? iridA : iridB) * (alpha * (0.55f + 0.35f * open) * (0.65f + 0.35f * flash));
                sb.Draw(_shutterGlowTex, pivot, null, edgeTint, rot, bladeOrigin,
                    new Vector2(bScale, bScale), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // 6. Phase IV Pixel-Sculpted Allied Orbital Prism Relay & Counter-Convergence
    // =========================================================================

    private static void DrawAlliedOrbitalRelay(SpriteBatch sb, int w, int h, float step, float k,
        Vector2 orreryCenter, in RefractionSnapshot s, bool reduced, float flash)
    {
        float enter = s.Stage == RefractionStage.Phase4
            ? RefractionDraw.SmoothStep(0f, 110f, s.StageTick)
            : 1f - RefractionDraw.SmoothStep(40f, 200f, s.StageTick);
        if (enter <= 0.02f) return;

        float alpha = enter * k;
        Vector2 shipPos = new(
            RefractionDraw.SnapGrid(w * 0.21f, step),
            RefractionDraw.SnapGrid(MathHelper.Lerp(-64f, h * 0.16f, enter) + MathF.Sin(s.TotalTick * 0.035f) * 4f, step));

        float shipScale = MathHelper.Clamp(w * 0.17f / _relayShipTex.Width, 0.55f, 1.12f);
        Vector2 origin = new(_relayShipTex.Width * 0.5f, _relayShipTex.Height * 0.5f);

        // 1. Pixel-sculpted armored Allied Orbital Prism Relay hull
        sb.Draw(_relayShipTex, shipPos, null, Color.White * alpha, 0f, origin,
            new Vector2(shipScale, shipScale), SpriteEffects.None, 0f);

        // 2. Emissive thrusters, deck beacons & focusing dish glow
        float chargeFrac = s.ChargedRelayCount / 3f;
        float thrusterPulse = 0.76f + 0.24f * MathF.Sin(s.TotalTick * 0.22f);
        Color glowCol = Color.Lerp(PrismCyan, RefractionPalette.GoldBright, chargeFrac)
            * (alpha * thrusterPulse * (0.70f + 0.30f * flash));
        sb.Draw(_relayGlowTex, shipPos, null, glowCol, 0f, origin,
            new Vector2(shipScale, shipScale), SpriteEffects.None, 0f);

        // Underslung Orbital Prism Focusing Array emitter point (aligned with painted cradle dish tip)
        Vector2 emitter = shipPos + new Vector2(_relayShipTex.Width * 0.22f * shipScale, _relayShipTex.Height * 0.39f * shipScale);
        RefractionDraw.ScreenDiamond(sb, emitter, step * (3.5f + chargeFrac * 2.5f), step * (4.2f + chargeFrac * 2.8f),
            Ink * alpha, BrassMid * alpha, RefractionPalette.GoldHot * alpha, step);

        // Golden orbital uplink conduits down toward each charged world pylon
        for (int i = 0; i < 3; i++)
        {
            if (s.GetRelayCharge(i) < 100f) continue;
            Vector2 pylonSky = RefractionDraw.WorldToSky(s.GetRelayPos(i));
            Vector2 linkEnd = Vector2.Lerp(emitter, pylonSky, 0.74f);
            RefractionDraw.ScreenLine(sb, emitter, linkEnd, Ink * (0.45f * alpha), step * 4f, step);
            RefractionDraw.ScreenLine(sb, emitter, linkEnd, RefractionPalette.GoldBright * (0.68f * alpha), step * 2f, step);
        }

        // Massive Counter-Convergence Beam cutting straight from Allied Relay into the Orrery's Fractal Eye!
        if (s.CounterFireTick > 0)
        {
            float power = MathHelper.Clamp(s.CounterFireTick / 140f, 0f, 1f);
            float beamW = step * (4f + 12f * power);
            if (!reduced)
            {
                RefractionDraw.ScreenLine(sb, emitter, orreryCenter,
                    RefractionDraw.Additive(RefractionPalette.GoldMid, 0.36f * power), beamW * 2.1f, step);
            }
            RefractionDraw.ScreenLine(sb, emitter, orreryCenter, Ink * (0.80f * power), beamW + step * 4f, step);
            RefractionDraw.ScreenLine(sb, emitter, orreryCenter, RefractionPalette.GoldBright * (0.96f * power), beamW, step);
            RefractionDraw.ScreenLine(sb, emitter, orreryCenter, RefractionPalette.GoldHot * power,
                Math.Max(step, beamW * 0.42f), step);
        }
    }

    // =========================================================================
    // Mechanical & Iridescent Helpers
    // =========================================================================

    private static float SteppedClockAngle(int tick, float periodTicks, float stepRadians)
    {
        float raw = tick / periodTicks;
        float whole = MathF.Floor(raw);
        float frac = raw - whole;
        // Snappy mechanical escapement click during first 22% of each detent, then crisp hold!
        float ease = frac < 0.22f ? RefractionDraw.SmoothStep(0f, 0.22f, frac) : 1f;
        return (whole + ease) * stepRadians;
    }

    private static Color IridescentColor(float phase, float hazardUrgency)
    {
        float p = ((phase % MathHelper.TwoPi) + MathHelper.TwoPi) % MathHelper.TwoPi;
        float t = p / MathHelper.TwoPi;
        Color baseIrid;
        if (t < 0.333f)
            baseIrid = Color.Lerp(PrismCyan, PrismMint, t * 3f);
        else if (t < 0.666f)
            baseIrid = Color.Lerp(PrismMint, PrismViolet, (t - 0.333f) * 3f);
        else
            baseIrid = Color.Lerp(PrismViolet, BrassLit, (t - 0.666f) * 3f);

        if (hazardUrgency > 0.02f)
            baseIrid = Color.Lerp(baseIrid, RefractionPalette.HazardBright, hazardUrgency * 0.62f);

        return baseIrid;
    }

    // =========================================================================
    // Code-Native Pixel-Art Mask Builders (Painted Once, Upsampled 2x Crisp)
    // =========================================================================

    private static Texture2D BuildOuterArmillary(GraphicsDevice gd)
    {
        const int size = 208;
        const float c = size * 0.5f;
        var cv = new PixelCanvas(size, size);

        // 4 colossal fractured ivory/sapphire/brass quadrants with jagged break ends
        for (int q = 0; q < 4; q++)
        {
            float a0 = q * MathHelper.PiOver2 + 0.14f;
            float span = 1.24f;
            float midA = a0 + span * 0.5f;

            // Thick dark-ink silhouette base
            cv.Arc(c, c, 94f, 77f, a0 - 0.02f, span + 0.04f, Ink);
            // Deep sapphire recessed ring channel
            cv.Arc(c, c, 92f, 79f, a0, span, BlueDeep);
            cv.Arc(c, c, 89f, 82f, a0 + 0.03f, span - 0.06f, BlueMid);
            // Porcelain ivory outer & inner structural flanges (directional light from top-left)
            cv.Arc(c, c, 92f, 89f, a0 + 0.01f, span - 0.02f, q is 1 or 2 ? IvoryShade : IvoryMid);
            cv.Arc(c, c, 92f, 90.5f, a0 + 0.04f, span - 0.08f, q is 0 or 3 ? IvoryLit : IvoryMid);
            cv.Arc(c, c, 81.5f, 79f, a0 + 0.02f, span - 0.04f, BrassMid);
            cv.Arc(c, c, 80f, 79f, a0 + 0.05f, span - 0.10f, BrassLit);

            // Exposed bright cyan crystal shear facets at both fractured ends of each quadrant
            for (int end = 0; end < 2; end++)
            {
                float ea = end == 0 ? a0 : a0 + span;
                Vector2 dir = ea.ToRotationVector2();
                Vector2 pIn = new Vector2(c, c) + dir * 80f;
                Vector2 pOut = new Vector2(c, c) + dir * 91f;
                cv.Line((int)pIn.X, (int)pIn.Y, (int)pOut.X, (int)pOut.Y, PrismCyan, 2);
            }

            // Tarnished brass coupling bands & rivets along the arc
            for (int r = 1; r <= 4; r++)
            {
                float ra = a0 + span * (r / 5f);
                Vector2 dir = ra.ToRotationVector2();
                Vector2 p0 = new Vector2(c, c) + dir * 79f;
                Vector2 p1 = new Vector2(c, c) + dir * 92f;
                cv.Line((int)p0.X, (int)p0.Y, (int)p1.X, (int)p1.Y, Ink, 3);
                cv.Line((int)p0.X, (int)p0.Y, (int)p1.X, (int)p1.Y, BrassDark, 2);
                Vector2 mid = new Vector2(c, c) + dir * 85.5f;
                cv.Rect((int)mid.X - 1, (int)mid.Y - 1, 2, 2, BrassLit);
            }

            // Protruding brass-and-ivory celestial vernier sighting prong at quadrant apex
            Vector2 md = midA.ToRotationVector2();
            Vector2 perp = new(-md.Y, md.X);
            Vector2 basePt = new Vector2(c, c) + md * 90f;
            Vector2 tipPt = new Vector2(c, c) + md * 102f;
            cv.Poly(Ink,
                (int)(basePt.X - perp.X * 6f), (int)(basePt.Y - perp.Y * 6f),
                (int)(tipPt.X - perp.X * 2f), (int)(tipPt.Y - perp.Y * 2f),
                (int)(tipPt.X + perp.X * 2f), (int)(tipPt.Y + perp.Y * 2f),
                (int)(basePt.X + perp.X * 6f), (int)(basePt.Y + perp.Y * 6f));
            cv.Poly(BrassMid,
                (int)(basePt.X - perp.X * 4f), (int)(basePt.Y - perp.Y * 4f),
                (int)(tipPt.X - perp.X * 1f), (int)(tipPt.Y - perp.Y * 1f),
                (int)(tipPt.X + perp.X * 1f), (int)(tipPt.Y + perp.Y * 1f),
                (int)(basePt.X + perp.X * 4f), (int)(basePt.Y + perp.Y * 4f));
            Vector2 jewel = new Vector2(c, c) + md * 95f;
            cv.Rect((int)jewel.X - 1, (int)jewel.Y - 1, 3, 3, PrismCyan);
            cv.Plot((int)jewel.X, (int)jewel.Y, IvoryLit);
        }

        cv.Outline(Ink);
        return cv.ToTexture(gd, PixelScale);
    }

    private static Texture2D BuildGimbalRing(GraphicsDevice gd)
    {
        const int size = 176;
        const float c = size * 0.5f;
        var cv = new PixelCanvas(size, size);

        // Two primary fractured sapphire/brass meridian arcs + two detached crystal slivers
        float[] starts = { 0.12f, 2.74f, 3.26f, 5.88f };
        float[] spans = { 2.38f, 0.34f, 2.38f, 0.34f };

        for (int i = 0; i < starts.Length; i++)
        {
            float a0 = starts[i];
            float sp = spans[i];
            bool sliver = (i % 2 == 1);

            cv.Arc(c, c, sliver ? 81f : 79f, sliver ? 71f : 69f, a0, sp, BlueDeep);
            cv.Arc(c, c, sliver ? 79f : 77f, sliver ? 73f : 71f, a0 + 0.02f, sp - 0.04f, sliver ? BlueLit : BlueMid);
            cv.Arc(c, c, 71.5f, 69.5f, a0 + 0.02f, sp - 0.04f, BrassMid);
            cv.Arc(c, c, 79f, 77.5f, a0 + 0.03f, sp - 0.06f, IvoryMid);

            // Stepped degree notches along major meridian arcs
            if (!sliver)
            {
                for (int n = 1; n <= 9; n++)
                {
                    float na = a0 + sp * (n / 10f);
                    Vector2 d = na.ToRotationVector2();
                    Vector2 p0 = new Vector2(c, c) + d * 78f;
                    Vector2 p1 = new Vector2(c, c) + d * (n % 3 == 0 ? 84f : 81f);
                    cv.Line((int)p0.X, (int)p0.Y, (int)p1.X, (int)p1.Y, n % 3 == 0 ? BrassLit : IvoryShade, 2);
                }
            }
        }

        // 4 inward-pointing gilded brass sighting needles
        for (int k = 0; k < 4; k++)
        {
            float a = k * MathHelper.PiOver2 + MathHelper.PiOver4;
            Vector2 d = a.ToRotationVector2();
            Vector2 p0 = new Vector2(c, c) + d * 69f;
            Vector2 p1 = new Vector2(c, c) + d * 60f;
            cv.Line((int)p0.X, (int)p0.Y, (int)p1.X, (int)p1.Y, BrassMid, 2);
            cv.Plot((int)p1.X, (int)p1.Y, BrassLit);
        }

        cv.Outline(Ink);
        return cv.ToTexture(gd, PixelScale);
    }

    private static Texture2D BuildRuneWheel(GraphicsDevice gd)
    {
        const int size = 156;
        const float c = size * 0.5f;
        var cv = new PixelCanvas(size, size);

        // 24 crisp brass escapement gear teeth around outer perimeter
        for (int i = 0; i < 24; i++)
        {
            float a = i * (MathHelper.TwoPi / 24f);
            float w = (i % 2 == 0) ? 0.11f : 0.07f;
            float rOut = (i % 2 == 0) ? 74f : 72f;
            cv.Arc(c, c, rOut, 67f, a - w * 0.5f, w, i % 2 == 0 ? BrassMid : BrassDark);
            cv.Arc(c, c, rOut, rOut - 1.5f, a - w * 0.35f, w * 0.7f, BrassLit);
        }

        // Recessed dark observatory dial track with ivory-brass borders
        cv.Arc(c, c, 69f, 52f, 0f, MathHelper.TwoPi, VoidDeep);
        cv.Arc(c, c, 67f, 54f, 0f, MathHelper.TwoPi, BlueDeep);
        cv.Arc(c, c, 69f, 67f, 0f, MathHelper.TwoPi, BrassMid);
        cv.Arc(c, c, 54f, 52f, 0f, MathHelper.TwoPi, IvoryMid);
        cv.Arc(c, c, 53f, 52f, 0f, MathHelper.TwoPi, IvoryLit);

        // 12 original geometric celestial runic glyphs stamped cleanly around the dial
        for (int i = 0; i < 12; i++)
        {
            float a = i * (MathHelper.TwoPi / 12f);
            Vector2 gp = new Vector2(c, c) + a.ToRotationVector2() * 60.5f;
            cv.StampRune((int)MathF.Round(gp.X), (int)MathF.Round(gp.Y), i % 8, i % 3 == 0 ? BrassLit : IvoryLit);

            // Recessed sapphire sub-tick between each rune
            float midA = a + MathHelper.TwoPi / 24f;
            Vector2 tp = new Vector2(c, c) + midA.ToRotationVector2() * 60.5f;
            cv.Rect((int)tp.X - 1, (int)tp.Y - 1, 2, 2, BlueLit);
        }

        // 4 narrow brass-and-ivory inner mounting struts
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathHelper.PiOver2;
            Vector2 d = a.ToRotationVector2();
            Vector2 p0 = new Vector2(c, c) + d * 53f;
            Vector2 p1 = new Vector2(c, c) + d * 42f;
            cv.Line((int)p0.X, (int)p0.Y, (int)p1.X, (int)p1.Y, BrassDark, 3);
            cv.Line((int)p0.X, (int)p0.Y, (int)p1.X, (int)p1.Y, BrassLit, 1);
        }

        cv.Outline(Ink);
        return cv.ToTexture(gd, PixelScale);
    }

    private static void BuildShutterPair(GraphicsDevice gd, out Texture2D bodyTex, out Texture2D glowTex)
    {
        const int w = 56, h = 84;
        var body = new PixelCanvas(w, h);
        var glow = new PixelCanvas(w, h);

        // Sculpted curved ivory-and-sapphire telescope aperture iris petal (hinge at (28, 74))
        body.Poly(IvoryShade, 22, 76, 15, 58, 13, 36, 18, 16, 28, 4, 38, 18, 42, 42, 38, 66, 33, 76);
        body.Poly(IvoryMid, 23, 72, 17, 56, 15, 36, 20, 17, 28, 6, 33, 18, 34, 42, 31, 66);
        body.Poly(IvoryLit, 21, 52, 17, 36, 21, 18, 28, 7, 29, 20, 25, 42);

        // Recessed sapphire crystal facet on the blade's right-inner concave face
        body.Poly(BlueDeep, 28, 68, 26, 42, 28, 16, 36, 22, 39, 44, 35, 65);
        body.Poly(BlueMid, 29, 62, 28, 42, 30, 20, 35, 26, 36, 44, 33, 60);
        body.Poly(BlueLit, 30, 44, 31, 24, 34, 28, 34, 42);

        // Brass mechanical hinge pin & mid-blade filigree clasp
        body.Disc(28f, 72f, 6f, 5f, BrassDark);
        body.Disc(28f, 71f, 4f, 3.5f, BrassMid);
        body.Rect(27, 70, 2, 2, BrassLit);

        body.Poly(BrassDark, 15, 47, 27, 41, 40, 46, 39, 51, 27, 46, 16, 51);
        body.Poly(BrassMid, 17, 47, 27, 43, 38, 47, 27, 45);
        body.Rect(26, 43, 3, 2, BrassLit);

        // Emissive iridescent inner edge & prism chevron pips
        glow.Poly(Color.White, 28, 6, 36, 19, 39, 42, 36, 56, 34, 42, 32, 22, 27, 11);
        glow.Rect(25, 22, 2, 6, Color.White);
        glow.Rect(24, 32, 2, 4, Color.White);

        body.Outline(Ink);
        bodyTex = body.ToTexture(gd, PixelScale);
        glowTex = glow.ToTexture(gd, PixelScale);
    }

    private static void BuildFractalEyePair(GraphicsDevice gd, out Texture2D coreTex, out Texture2D glowTex)
    {
        const int size = 104;
        const float c = size * 0.5f;
        var body = new PixelCanvas(size, size);
        var glow = new PixelCanvas(size, size);

        // Outer octagonal brass optical lens bezel
        body.Disc(c, c, 48f, 48f, BrassDark);
        body.Disc(c, c, 46f, 46f, BrassMid);
        body.Disc(c, c, 44f, 44f, VoidDeep);

        // 8 brass calibration rivets on lens housing
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathHelper.PiOver4;
            Vector2 p = new Vector2(c, c) + a.ToRotationVector2() * 45.5f;
            body.Rect((int)p.X - 1, (int)p.Y - 1, 2, 2, BrassLit);
        }

        // Deep obsidian-sapphire faceted sclera & multi-tiered fractal iris
        body.Disc(c, c, 41f, 41f, BlueDeep);
        body.Arc(c, c, 39f, 34f, 0f, MathHelper.TwoPi, BlueMid);
        body.Disc(c, c, 31f, 31f, VoidDeep);
        body.Arc(c, c, 29f, 22f, 0f, MathHelper.TwoPi, BlueDeep);

        // 8-fold fractal crystal spokes & recursive diamond sub-eyes
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathHelper.PiOver4;
            Vector2 d = a.ToRotationVector2();
            Vector2 pIn = new Vector2(c, c) + d * 14f;
            Vector2 pOut = new Vector2(c, c) + d * 41f;
            body.Line((int)pIn.X, (int)pIn.Y, (int)pOut.X, (int)pOut.Y, Ink, 2);

            // Luminous fractal iris spoke & nested sub-diamond
            Vector2 mid = new Vector2(c, c) + d * 27f;
            Vector2 perp = new(-d.Y, d.X);
            body.Poly(i % 2 == 0 ? BlueLit : IvoryMid,
                (int)(mid.X + d.X * 8f), (int)(mid.Y + d.Y * 8f),
                (int)(mid.X + perp.X * 4f), (int)(mid.Y + perp.Y * 4f),
                (int)(mid.X - d.X * 8f), (int)(mid.Y - d.Y * 8f),
                (int)(mid.X - perp.X * 4f), (int)(mid.Y - perp.Y * 4f));

            glow.Poly(Color.White,
                (int)(mid.X + d.X * 6f), (int)(mid.Y + d.Y * 6f),
                (int)(mid.X + perp.X * 2f), (int)(mid.Y + perp.Y * 2f),
                (int)(mid.X - d.X * 6f), (int)(mid.Y - d.Y * 6f),
                (int)(mid.X - perp.X * 2f), (int)(mid.Y - perp.Y * 2f));
        }

        // Inner optical brass crosshair ring
        body.Arc(c, c, 21f, 19f, 0f, MathHelper.TwoPi, BrassMid);
        glow.Arc(c, c, 37f, 35.5f, 0f, MathHelper.TwoPi, Color.White * 0.75f);
        glow.Arc(c, c, 20.5f, 19.5f, 0f, MathHelper.TwoPi, Color.White);

        // Central dark abyssal pupil cavity (live gazing slit pupil renders dynamically over this!)
        body.Disc(c, c, 15f, 15f, Ink);

        body.Outline(Ink);
        coreTex = body.ToTexture(gd, PixelScale);
        glowTex = glow.ToTexture(gd, PixelScale);
    }

    private static void BuildIridescentWingPair(GraphicsDevice gd, out Texture2D wingTex, out Texture2D rimTex)
    {
        const int w = 112, h = 88;
        var body = new PixelCanvas(w, h);
        var rim = new PixelCanvas(w, h);

        // 3 staggered architectural stained-crystal telescope baffle vanes (hollow cutouts between them!)
        // Upper sweeping vane
        body.Poly(BlueDeep, 10, 42, 34, 24, 72, 12, 106, 6, 94, 22, 66, 30, 32, 42);
        body.Poly(BlueMid, 16, 40, 38, 25, 72, 15, 98, 10, 88, 20, 62, 28, 32, 39);
        // Ivory & brass dorsal spar
        body.Poly(IvoryMid, 8, 43, 32, 22, 72, 10, 108, 4, 102, 10, 70, 16, 34, 28, 12, 46);
        body.Poly(IvoryLit, 12, 40, 34, 22, 72, 11, 104, 5, 72, 13, 35, 25);
        rim.Poly(Color.White, 36, 28, 72, 17, 102, 10, 94, 18, 68, 26, 38, 34);

        // Middle fractured prism vane (floating slightly detached with crisp negative space!)
        body.Poly(BlueDeep, 18, 49, 48, 38, 86, 30, 102, 34, 82, 46, 46, 52, 22, 54);
        body.Poly(BlueMid, 24, 49, 50, 40, 84, 33, 94, 36, 78, 44, 46, 49);
        body.Line(20, 50, 88, 34, BrassMid, 2);
        rim.Poly(Color.White, 46, 41, 86, 32, 98, 35, 80, 42, 50, 47);

        // Lower cantilevered brass-and-crystal spur
        body.Poly(BlueDeep, 14, 56, 44, 58, 78, 64, 90, 74, 68, 76, 38, 68, 14, 62);
        body.Poly(BlueMid, 20, 58, 46, 60, 74, 66, 82, 72, 64, 72, 40, 66);
        body.Poly(BrassDark, 10, 54, 44, 57, 78, 64, 74, 68, 42, 61, 10, 58);
        body.Line(12, 55, 76, 65, BrassLit, 1);
        rim.Poly(Color.White, 42, 62, 76, 67, 86, 73, 68, 73, 44, 66);

        // Hinge collar & runic medallion at wing root (10, 44)
        body.Disc(12f, 46f, 8f, 10f, BrassDark);
        body.Disc(12f, 46f, 6f, 8f, BrassMid);
        body.Disc(12f, 45f, 3.5f, 5f, IvoryLit);
        rim.Rect(11, 43, 2, 5, Color.White);

        body.Outline(Ink);
        wingTex = body.ToTexture(gd, PixelScale);
        rimTex = rim.ToTexture(gd, PixelScale);
    }

    private static Texture2D BuildCrystalShardSheet(GraphicsDevice gd)
    {
        const int cellW = 56, cellH = 64;
        var cv = new PixelCanvas(cellW * 3, cellH);

        // Variant 0: Tall Fractured Sapphire Monolith Shard with Brass Collar
        cv.Poly(BlueDeep, 28, 3, 39, 18, 42, 40, 32, 60, 21, 56, 15, 34, 19, 14);
        cv.Poly(BlueMid, 28, 5, 36, 18, 38, 38, 30, 56, 23, 52, 18, 34, 21, 16);
        cv.Poly(BlueLit, 28, 6, 31, 18, 29, 44, 23, 48, 20, 32, 22, 16);
        cv.Poly(IvoryLit, 27, 8, 29, 16, 26, 30, 23, 28, 24, 16);
        // Brass band & diagonal crystal fracture slash
        cv.Poly(BrassDark, 15, 35, 42, 31, 42, 37, 16, 41);
        cv.Line(17, 37, 40, 33, BrassLit, 1);
        cv.Line(22, 22, 35, 46, Ink, 2);
        cv.Line(23, 22, 36, 46, PrismCyan, 1);

        // Variant 1: Twin-Split Sheared Prism Fragment (2 offset floating crystal halves!)
        int ox = cellW;
        // Left-upper sheared half
        cv.Poly(BlueDeep, ox + 24, 6, ox + 34, 16, ox + 29, 40, ox + 17, 46, ox + 12, 28);
        cv.Poly(BlueMid, ox + 24, 8, ox + 31, 17, ox + 27, 38, ox + 18, 42, ox + 15, 28);
        cv.Poly(PrismCyan, ox + 24, 9, ox + 26, 20, ox + 21, 36, ox + 17, 28);
        // Right-lower sheared half
        cv.Poly(BlueDeep, ox + 36, 20, ox + 45, 32, ox + 41, 54, ox + 28, 58, ox + 26, 42);
        cv.Poly(BlueMid, ox + 36, 23, ox + 42, 33, ox + 39, 51, ox + 30, 54, ox + 29, 42);
        cv.Poly(IvoryLit, ox + 35, 24, ox + 38, 34, ox + 33, 46, ox + 31, 40);
        // Glowing shear link
        cv.Line(ox + 26, 38, ox + 33, 28, PrismMint, 1);

        // Variant 2: Faceted Brass-Bezelled Diamond Relic Fragment
        int ox2 = cellW * 2;
        cv.Poly(BlueDeep, ox2 + 28, 8, ox2 + 44, 30, ox2 + 28, 56, ox2 + 12, 30);
        cv.Poly(BlueMid, ox2 + 28, 11, ox2 + 40, 30, ox2 + 28, 52, ox2 + 16, 30);
        cv.Poly(BlueLit, ox2 + 28, 12, ox2 + 30, 30, ox2 + 28, 48, ox2 + 18, 30);
        cv.Poly(IvoryLit, ox2 + 28, 14, ox2 + 29, 28, ox2 + 21, 29);
        // Ornate brass corner clasps
        cv.Poly(BrassMid, ox2 + 25, 6, ox2 + 31, 6, ox2 + 33, 14, ox2 + 23, 14);
        cv.Poly(BrassMid, ox2 + 25, 50, ox2 + 31, 50, ox2 + 30, 58, ox2 + 26, 58);
        cv.Rect(ox2 + 27, 8, 2, 3, BrassLit);
        cv.Rect(ox2 + 27, 52, 2, 3, BrassLit);

        cv.Outline(Ink);
        return cv.ToTexture(gd, PixelScale);
    }

    private static void BuildAlliedRelayPair(GraphicsDevice gd, out Texture2D hullTex, out Texture2D glowTex)
    {
        const int w = 128, h = 52;
        var hull = new PixelCanvas(w, h);
        var glow = new PixelCanvas(w, h);

        // Armored Gothic-Imperial Orbital Prism Relay Vessel (pointing right)
        // Main hull chassis (stepped steel-sapphire armor)
        hull.Poly(BlueDeep, 14, 22, 36, 16, 94, 16, 118, 24, 124, 28, 112, 34, 86, 38, 28, 38, 14, 34);
        hull.Poly(BlueMid, 18, 23, 38, 18, 92, 18, 114, 25, 108, 31, 84, 34, 30, 34, 18, 31);
        hull.Poly(IvoryShade, 24, 21, 90, 20, 112, 25, 92, 24, 24, 25);

        // Gilded brass prow ram & armored spine ribs
        hull.Poly(BrassDark, 96, 17, 120, 24, 125, 28, 114, 34, 96, 36, 102, 28);
        hull.Poly(BrassMid, 100, 19, 118, 25, 121, 28, 112, 32, 102, 33, 106, 28);
        hull.Line(102, 21, 120, 27, BrassLit, 1);

        // Vertical hull armor ribs along broadside
        for (int rx = 34; rx <= 88; rx += 12)
        {
            hull.Line(rx, 18, rx, 36, Ink, 1);
            hull.Line(rx + 1, 19, rx + 1, 35, BrassMid, 1);
            // Illuminated broadside porthole windows
            glow.Rect(rx + 4, 26, 3, 2, Color.White);
        }

        // Raised Gothic Cathedral-Observatory Bridge Spire & Sensor Masts
        hull.Poly(BlueDeep, 40, 17, 44, 7, 54, 4, 66, 7, 72, 17);
        hull.Poly(BlueMid, 43, 17, 46, 9, 54, 6, 63, 9, 68, 17);
        hull.Poly(BrassMid, 52, 4, 56, 4, 58, 17, 50, 17);
        hull.Rect(53, 6, 2, 10, BrassLit);
        // Twin antenna spires
        hull.Line(48, 8, 48, 2, IvoryMid, 1);
        hull.Line(60, 8, 60, 3, IvoryMid, 1);
        glow.Rect(53, 8, 2, 3, Color.White);

        // Triple Armored Stern Thruster Nacelles (left edge)
        for (int ty = 20; ty <= 32; ty += 6)
        {
            hull.Rect(8, ty - 2, 10, 5, BrassDark);
            hull.Rect(10, ty - 1, 7, 3, BlueDeep);
            glow.Rect(4, ty - 1, 6, 3, Color.White);
            glow.Rect(2, ty, 3, 1, Color.White);
        }

        // Underslung Orbital Prism Focusing Array Cradle (aligned with emitter at x=92, y=42)
        hull.Poly(BrassDark, 78, 36, 106, 36, 102, 44, 82, 44);
        hull.Poly(BrassMid, 82, 37, 102, 37, 99, 42, 85, 42);
        hull.Poly(BlueLit, 87, 41, 97, 41, 92, 48);
        glow.Poly(Color.White, 88, 41, 96, 41, 92, 48);

        hull.Outline(Ink);
        hullTex = hull.ToTexture(gd, PixelScale);
        glowTex = glow.ToTexture(gd, PixelScale);
    }

    // =========================================================================
    // Lightweight Zero-External-Dependency Logical Pixel Rasterizer
    // =========================================================================

    private sealed class PixelCanvas
    {
        private readonly int _w;
        private readonly int _h;
        private readonly Color[] _buf;

        public PixelCanvas(int w, int h)
        {
            _w = w;
            _h = h;
            _buf = new Color[w * h];
        }

        public void Plot(int x, int y, Color c)
        {
            if ((uint)x < (uint)_w && (uint)y < (uint)_h)
                _buf[y * _w + x] = c;
        }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(_w, x + w);
            int y1 = Math.Min(_h, y + h);
            for (int yy = y0; yy < y1; yy++)
            {
                int row = yy * _w;
                for (int xx = x0; xx < x1; xx++)
                    _buf[row + xx] = c;
            }
        }

        public void Disc(float cx, float cy, float rx, float ry, Color c)
        {
            if (rx <= 0.2f || ry <= 0.2f) return;
            int x0 = Math.Max(0, (int)MathF.Floor(cx - rx - 1f));
            int x1 = Math.Min(_w - 1, (int)MathF.Ceiling(cx + rx + 1f));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - ry - 1f));
            int y1 = Math.Min(_h - 1, (int)MathF.Ceiling(cy + ry + 1f));
            float invRx = 1f / rx;
            float invRy = 1f / ry;

            for (int y = y0; y <= y1; y++)
            {
                float dy = (y + 0.5f - cy) * invRy;
                float dy2 = dy * dy;
                if (dy2 > 1f) continue;
                int row = y * _w;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx) * invRx;
                    if (dx * dx + dy2 <= 1f)
                        _buf[row + x] = c;
                }
            }
        }

        public void Arc(float cx, float cy, float rOut, float rIn, float startAngle, float spanAngle, Color c)
        {
            if (rOut <= rIn || spanAngle <= 0.001f) return;
            bool full = spanAngle >= MathHelper.TwoPi - 0.005f;
            int x0 = Math.Max(0, (int)MathF.Floor(cx - rOut - 1f));
            int x1 = Math.Min(_w - 1, (int)MathF.Ceiling(cx + rOut + 1f));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - rOut - 1f));
            int y1 = Math.Min(_h - 1, (int)MathF.Ceiling(cy + rOut + 1f));
            float rOutSq = rOut * rOut;
            float rInSq = rIn * rIn;

            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - cy;
                float dy2 = dy * dy;
                if (dy2 > rOutSq) continue;
                int row = y * _w;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float d2 = dx * dx + dy2;
                    if (d2 > rOutSq || d2 < rInSq) continue;

                    if (!full)
                    {
                        float a = MathF.Atan2(dy, dx) - startAngle;
                        a %= MathHelper.TwoPi;
                        if (a < 0f) a += MathHelper.TwoPi;
                        if (a > spanAngle) continue;
                    }
                    _buf[row + x] = c;
                }
            }
        }

        public void Poly(Color color, params int[] xy)
        {
            if (xy.Length < 6) return;
            int top = _h;
            int bot = -1;
            for (int i = 1; i < xy.Length; i += 2)
            {
                top = Math.Min(top, xy[i]);
                bot = Math.Max(bot, xy[i]);
            }
            top = Math.Max(0, top);
            bot = Math.Min(_h, bot);
            if (top >= bot) return;

            Span<float> hits = stackalloc float[xy.Length / 2];
            for (int y = top; y < bot; y++)
            {
                int count = 0;
                for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                {
                    int a = xy[i + 1];
                    int z = xy[j + 1];
                    if ((a <= y) == (z <= y)) continue;
                    float x = xy[i] + (xy[j] - xy[i]) * ((y + 0.5f - a) / (z - a));
                    int at = count++;
                    while (at > 0 && hits[at - 1] > x)
                    {
                        hits[at] = hits[at - 1];
                        at--;
                    }
                    hits[at] = x;
                }
                int row = y * _w;
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int xStart = Math.Max(0, (int)MathF.Round(hits[i]));
                    int xEnd = Math.Min(_w, (int)MathF.Round(hits[i + 1]));
                    for (int xx = xStart; xx < xEnd; xx++)
                        _buf[row + xx] = color;
                }
            }
        }

        public void Line(int x0, int y0, int x1, int y1, Color c, int thick = 1)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;
            int rad = Math.Max(0, (thick - 1) / 2);

            while (true)
            {
                if (thick <= 1)
                    Plot(x0, y0, c);
                else
                    Rect(x0 - rad, y0 - rad, thick, thick, c);

                if (x0 == x1 && y0 == y1) break;
                int e2 = err * 2;
                if (e2 > -dy) { err -= dy; x0 += sx; }
                if (e2 < dx) { err += dx; y0 += sy; }
            }
        }

        /// <summary>
        /// Stamps 8 original geometric observatory runic glyphs (5x5 pixel patterns) onto the astrolabe dial.
        /// </summary>
        public void StampRune(int cx, int cy, int id, Color c)
        {
            // 5x5 bitmasks (5 rows of 5 bits each)
            uint mask = (id & 7) switch
            {
                0 => 0b00100_01010_10101_01010_00100u, // Prism diamond + core dot
                1 => 0b10001_01010_00100_01010_10001u, // Folded X meridian
                2 => 0b11111_00100_01110_00100_11111u, // Celestial caliper
                3 => 0b01110_10001_10101_00100_01110u, // Open lens eye
                4 => 0b00100_01110_10101_00100_01110u, // Observatory sextant spire
                5 => 0b11011_10001_00100_10001_11011u, // Refracted twin brackets
                6 => 0b01110_00100_11111_00100_01010u, // Vernier transit cross
                _ => 0b10101_01010_10101_00100_01110u  // Triple prism wave
            };

            for (int ry = 0; ry < 5; ry++)
            {
                int shift = (4 - ry) * 5;
                for (int rx = 0; rx < 5; rx++)
                {
                    if (((mask >> (shift + (4 - rx))) & 1u) != 0)
                        Plot(cx - 2 + rx, cy - 2 + ry, c);
                }
            }
        }

        /// <summary>
        /// Adds a crisp 1-logical-pixel dark ink outline around every opaque silhouette cluster.
        /// </summary>
        public void Outline(Color ink)
        {
            var copy = new Color[_buf.Length];
            Array.Copy(_buf, copy, _buf.Length);

            for (int y = 0; y < _h; y++)
            {
                int row = y * _w;
                for (int x = 0; x < _w; x++)
                {
                    if (copy[row + x].A != 0) continue;
                    bool touch = (x > 0 && copy[row + x - 1].A != 0)
                        || (x + 1 < _w && copy[row + x + 1].A != 0)
                        || (y > 0 && copy[row - _w + x].A != 0)
                        || (y + 1 < _h && copy[row + _w + x].A != 0);
                    if (touch)
                        _buf[row + x] = ink;
                }
            }
        }

        public Texture2D ToTexture(GraphicsDevice gd, int scale)
        {
            int tw = _w * scale;
            int th = _h * scale;
            var tex = new Texture2D(gd, tw, th);
            var pixels = new Color[tw * th];
            for (int y = 0; y < th; y++)
            {
                int sy = (y / scale) * _w;
                int dy = y * tw;
                for (int x = 0; x < tw; x++)
                    pixels[dy + x] = _buf[sy + (x / scale)];
            }
            tex.SetData(pixels);
            return tex;
        }
    }
}
