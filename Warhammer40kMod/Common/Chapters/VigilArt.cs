using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

/// <summary>
/// Client-only 2x2 coarse-pixel scenic &amp; sky renderer for Chapter A: Vigil ("The Warp Descends").
/// Strictly read-only on <see cref="ChapterScene"/>; never mutates SpriteBatch state, world tiles,
/// audio, HUD, or game logic; zero per-frame heap allocations; full dedServ / ReduceFlashes /
/// ShowBattleSky / multi-resolution compliance.
/// </summary>
internal static partial class VigilArt
{
    // =========================================================================
    // Shared Palette: Midnight Sky, Warm Frontier Town, Gothic Stone, Cold Iron,
    // Dark Brass/Bronze, and Eldritch Warp Amethyst / Gold / Breach Cyan.
    // =========================================================================
    private static readonly Color InkDark = new(12, 10, 22);
    private static readonly Color VoidBlack = new(6, 4, 12);

    // Sky & atmospheric haze
    private static readonly Color SkyMidnight = new(8, 11, 26);
    private static readonly Color SkyIndigo = new(20, 22, 48);
    private static readonly Color SkyWarpDeep = new(32, 12, 54);
    private static readonly Color SkyWarpMist = new(68, 28, 108);
    private static readonly Color CloudShadow = new(14, 14, 30);
    private static readonly Color CloudMid = new(28, 26, 52);
    private static readonly Color CloudRimCalm = new(74, 82, 116);
    private static readonly Color CloudRimWarp = new(128, 64, 186);

    // Moon & warm frontier glow
    private static readonly Color MoonRim = new(176, 192, 224);
    private static readonly Color MoonBody = new(232, 240, 252);
    private static readonly Color MoonCore = new(252, 254, 255);
    private static readonly Color LampAmberDeep = new(196, 112, 34);
    private static readonly Color LampAmberMid = new(246, 184, 72);
    private static readonly Color LampAmberHot = new(255, 236, 168);

    // Far skyline (deliberately lower contrast for clean player silhouette separation)
    private static readonly Color FarDark = new(17, 20, 36);
    private static readonly Color FarMid = new(27, 32, 52);
    private static readonly Color FarLight = new(42, 48, 72);
    private static readonly Color FarWarpEdge = new(96, 52, 142);

    // Midground gothic stone (3-tier) & terracotta roof
    private static readonly Color StoneDark = new(34, 38, 56);
    private static readonly Color StoneMid = new(58, 64, 86);
    private static readonly Color StoneLight = new(92, 100, 126);
    private static readonly Color RoofDark = new(38, 24, 34);
    private static readonly Color RoofMid = new(64, 38, 46);
    private static readonly Color RoofLight = new(96, 58, 62);

    // Imperial cold iron & bronze/brass (3-tier)
    private static readonly Color IronDark = new(24, 28, 40);
    private static readonly Color IronMid = new(50, 58, 76);
    private static readonly Color IronLight = new(102, 114, 138);
    private static readonly Color BrassDark = new(116, 76, 26);
    private static readonly Color BrassMid = new(186, 134, 48);
    private static readonly Color BrassLight = new(244, 206, 104);

    // Eldritch Warp Eye & Gaze Lance (3-tier amethyst + predatory gold + breach cyan)
    private static readonly Color LidDark = new(20, 10, 34);
    private static readonly Color LidMid = new(46, 22, 72);
    private static readonly Color LidLight = new(88, 44, 128);
    private static readonly Color ScleraEdge = new(18, 10, 34);
    private static readonly Color ScleraMid = new(44, 24, 74);
    private static readonly Color ScleraInner = new(82, 52, 118);

    private static readonly Color WarpDeep = new(86, 26, 152);
    private static readonly Color WarpMid = new(168, 62, 236);
    private static readonly Color WarpBright = new(226, 154, 255);
    private static readonly Color WarpCore = new(252, 236, 255);

    private static readonly Color BreachCyan = new(92, 228, 255);
    private static readonly Color BreachGold = new(255, 224, 124);
    private static readonly Color EmberHot = new(255, 162, 64);
    private static readonly Color EmberRed = new(212, 68, 48);

    // =========================================================================
    // Public Assembly Entry Points (Contract from production/ThreeFronts/BRIEF.md)
    // =========================================================================
    internal static void DrawSky(SpriteBatch b, ChapterScene s)
    {
        if (Main.dedServ || Main.gameMenu || b == null) return;
        if (s.Story != Chapter.Vigil || s.Phase == Act.Idle || s.Fade <= 0.001f) return;
        if (!BattleEffects.Options.ShowBattleSky) return;

        VigilTimeline tl = EvaluateTimeline(s);
        DrawSkyCore(b, s, in tl);
    }

    internal static void DrawField(SpriteBatch b, ChapterScene s)
    {
        if (Main.dedServ || Main.gameMenu || b == null) return;
        if (s.Story != Chapter.Vigil || s.Phase == Act.Idle || s.Fade <= 0.001f) return;

        VigilTimeline tl = EvaluateTimeline(s);
        DrawFieldCore(b, s, in tl);
    }

    // =========================================================================
    // Deterministic Read-Only Timeline Evaluation
    // =========================================================================
    private readonly struct VigilTimeline
    {
        public readonly float Fade;
        public readonly float Time;           // continuous frames (s.Age)
        public readonly float EyeOpen;        // 0 = closed/hidden, 1 = fully open
        public readonly float SlitCut;        // 0..1 moon vertical slit cut
        public readonly float CloudPart;      // 0..1 parting of midnight clouds
        public readonly float Constrict;      // 0 = relaxed oval slit, 1 = razor needle lock
        public readonly float Chaos;          // 0 = calm midnight, 1 = full warp storm
        public readonly float TowerStrain;    // 0..1 pre-fracture uplift/cracks (Omen 415..435)
        public readonly float TowerBreak;     // 0 = intact, 1 = fractured & fallen
        public readonly float BellFlight;     // 0 = hanging, 0..1 falling arc, 1 = embedded in bridge
        public readonly float BridgeBreak;    // 0 = intact, 1 = smashed into broken walls
        public readonly float FirstStrike;    // 0..1 first beam intensity (Omen 435..468)
        public readonly float FirstStrikeAge; // frames since tick 435 (negative before)
        public readonly float FirstLock;      // 0..1 pre-strike tower convergence (Omen 360..435)
        public readonly float CombatCharge;   // 0..1 GazeTick 1..120
        public readonly float CombatLock;     // 0..1 GazeTick 73..120 (locked tightening)
        public readonly float CombatBeam;     // 0..1 GazeTick 121..145
        public readonly float CombatBeamAge;  // 0..24
        public readonly float DescentVortex;  // 0..1 Act.Descent
        public readonly float BreachFlinch;   // 0..1 s.Breach > 0 mirror-shatter stagger
        public readonly float Rewind;         // 0..1 Act.Won time-rewind restoration glow
        public readonly float RewindProgress; // 0..1 Act.Won normalized progress
        public readonly float RuinPhysicsAge; // effective frames elapsed since break (rewinds in Won!)
        public readonly float BellImpactAge;  // effective frames elapsed since bell hit bridge
        public readonly float LampWave;       // 0 = all lit, 1 = all out except sanctuary
        public readonly float SanctuaryLamp;  // 0..1 right-side workshop window life
        public readonly bool IsRewinding;
        public readonly bool IsLost;

        public VigilTimeline(
            float fade, float time, float eyeOpen, float slitCut, float cloudPart,
            float constrict, float chaos, float towerStrain, float towerBreak,
            float bellFlight, float bridgeBreak, float firstStrike, float firstStrikeAge,
            float firstLock, float combatCharge, float combatLock, float combatBeam,
            float combatBeamAge, float descentVortex, float breachFlinch,
            float rewind, float rewindProgress, float ruinPhysicsAge, float bellImpactAge,
            float lampWave, float sanctuaryLamp, bool isRewinding, bool isLost)
        {
            Fade = fade;
            Time = time;
            EyeOpen = eyeOpen;
            SlitCut = slitCut;
            CloudPart = cloudPart;
            Constrict = constrict;
            Chaos = chaos;
            TowerStrain = towerStrain;
            TowerBreak = towerBreak;
            BellFlight = bellFlight;
            BridgeBreak = bridgeBreak;
            FirstStrike = firstStrike;
            FirstStrikeAge = firstStrikeAge;
            FirstLock = firstLock;
            CombatCharge = combatCharge;
            CombatLock = combatLock;
            CombatBeam = combatBeam;
            CombatBeamAge = combatBeamAge;
            DescentVortex = descentVortex;
            BreachFlinch = breachFlinch;
            Rewind = rewind;
            RewindProgress = rewindProgress;
            RuinPhysicsAge = ruinPhysicsAge;
            BellImpactAge = bellImpactAge;
            LampWave = lampWave;
            SanctuaryLamp = sanctuaryLamp;
            IsRewinding = isRewinding;
            IsLost = isLost;
        }
    }

    private static VigilTimeline EvaluateTimeline(ChapterScene s)
    {
        float fade = MathHelper.Clamp(s.Fade, 0f, 1f);
        float time = s.Age;
        int tick = s.Tick;
        float threat01 = MathHelper.Clamp(s.Threat / 100f, 0f, 1f);
        float breachFlinch = s.Breach > 0 ? MathHelper.Clamp(s.Breach / 45f, 0.25f, 1f) : 0f;

        // Combat gaze evaluation (shared across Siege, Descent, Duel)
        float combatCharge = 0f;
        float combatLock = 0f;
        float combatBeam = 0f;
        float combatBeamAge = 0f;
        if (s.GazeTick > 0)
        {
            if (s.GazeTick <= 72)
            {
                combatCharge = s.GazeTick / 120f;
            }
            else if (s.GazeTick <= 120)
            {
                combatCharge = s.GazeTick / 120f;
                combatLock = (s.GazeTick - 72f) / 48f;
            }
            else if (s.GazeTick <= 145)
            {
                combatBeamAge = s.GazeTick - 121f;
                combatBeam = combatBeamAge <= 8f
                    ? 1f
                    : MathHelper.Clamp(1f - (combatBeamAge - 8f) / 16f, 0f, 1f);
            }
        }

        float eyeOpen = 0f;
        float slitCut = 0f;
        float cloudPart = 0f;
        float constrict = 0f;
        float chaos = 0f;
        float towerStrain = 0f;
        float towerBreak = 0f;
        float bellFlight = 0f;
        float bridgeBreak = 0f;
        float firstStrike = 0f;
        float firstStrikeAge = -1f;
        float firstLock = 0f;
        float descentVortex = 0f;
        float rewind = 0f;
        float rewindProgress = 0f;
        float ruinPhysicsAge = 0f;
        float bellImpactAge = 0f;
        float lampWave = 0f;
        float sanctuaryLamp = 1f;
        bool isRewinding = false;
        bool isLost = false;

        switch (s.Phase)
        {
            case Act.Omen:
            {
                // 0..99: Quiet warm midnight frontier town
                // 100..259: Vertical slit cuts moon, clouds part, giant eye opens
                slitCut = SmoothStep(100f, 136f, tick);
                cloudPart = SmoothStep(112f, 220f, tick);
                eyeOpen = SmoothStep(124f, 255f, tick);
                chaos = SmoothStep(125f, 340f, tick) * 0.55f + SmoothStep(435f, 680f, tick) * 0.45f;

                // 260..354: Eye tracks player; streetlamps & far windows extinguish in a wave
                lampWave = SmoothStep(260f, 415f, tick);
                if (tick >= 260 && tick < 355)
                    constrict = SmoothStep(260f, 330f, tick) * 0.28f;

                // 355..434: Eye locks onto left bell tower top s.Left - (0, 190) and constricts pupil
                if (tick >= 355)
                {
                    firstLock = tick < 435
                        ? SmoothStep(355f, 434f, tick)
                        : MathHelper.Clamp(1f - (tick - 435f) / 12f, 0f, 1f);
                    constrict = tick < 435
                        ? MathHelper.Lerp(0.28f, 1f, SmoothStep(355f, 428f, tick))
                        : MathHelper.Lerp(1f, 0.22f, SmoothStep(452f, 520f, tick));
                    towerStrain = tick < 435
                        ? SmoothStep(412f, 434f, tick)
                        : MathHelper.Clamp(1f - (tick - 435f) / 10f, 0f, 1f);
                }

                // 435..468: First strike beam hits bell tower
                if (tick >= 435)
                {
                    firstStrikeAge = tick - 435f;
                    if (tick <= 468)
                    {
                        firstStrike = firstStrikeAge <= 10f
                            ? 1f
                            : MathHelper.Clamp(1f - (firstStrikeAge - 10f) / 23f, 0f, 1f);
                    }
                }

                // 436..570: Bell tower breaks at mid-waist, bell drops (442..488) and smashes bridge (488+)
                if (tick >= 436)
                {
                    ruinPhysicsAge = tick - 436f;
                    towerBreak = MathHelper.Clamp(ruinPhysicsAge / 64f, 0f, 1f);
                }
                if (tick >= 442)
                {
                    bellFlight = MathHelper.Clamp((tick - 442f) / 46f, 0f, 1f);
                }
                if (tick >= 488)
                {
                    bellImpactAge = tick - 488f;
                    bridgeBreak = MathHelper.Clamp(bellImpactAge / 34f, 0f, 1f);
                }

                // Right workshop lamp flickers at impact, remains lit as stubborn hearth
                sanctuaryLamp = tick >= 488 && tick < 516
                    ? 0.55f + 0.45f * MathF.Sin((tick - 488f) * 0.9f)
                    : 0.92f;
                break;
            }

            case Act.Siege:
            {
                slitCut = 1f;
                cloudPart = 1f;
                eyeOpen = 1f;
                chaos = MathHelper.Lerp(0.76f, 0.94f, threat01);
                towerBreak = 1f;
                bellFlight = 1f;
                bridgeBreak = 1f;
                ruinPhysicsAge = 240f;
                bellImpactAge = 200f;
                lampWave = 1f;
                sanctuaryLamp = s.RightLife > 0 ? MathHelper.Lerp(0.45f, 0.95f, MathHelper.Clamp(s.RightLife / 100f, 0f, 1f)) : 0.78f;
                constrict = 0.22f + threat01 * 0.14f;
                break;
            }

            case Act.Descent:
            {
                slitCut = 1f;
                cloudPart = 1f;
                eyeOpen = 1f;
                chaos = 0.94f + 0.06f * SmoothStep(0f, 180f, tick);
                towerBreak = 1f;
                bellFlight = 1f;
                bridgeBreak = 1f;
                ruinPhysicsAge = 240f;
                bellImpactAge = 200f;
                lampWave = 1f;
                sanctuaryLamp = 0.76f;
                descentVortex = SmoothStep(0f, 90f, tick) * (1f - 0.35f * SmoothStep(270f, 360f, tick));
                constrict = 0.34f + 0.26f * MathF.Sin(SmoothStep(0f, 360f, tick) * MathHelper.Pi);
                break;
            }

            case Act.Duel:
            {
                slitCut = 1f;
                cloudPart = 1f;
                eyeOpen = 1f;
                chaos = 1f;
                towerBreak = 1f;
                bellFlight = 1f;
                bridgeBreak = 1f;
                ruinPhysicsAge = 240f;
                bellImpactAge = 200f;
                lampWave = 1f;
                sanctuaryLamp = 0.74f + 0.18f * breachFlinch;
                constrict = 0.30f + threat01 * 0.16f;
                break;
            }

            case Act.Won:
            {
                // 240 frames: Eye shatters & closes (0..90), time rewinds ruins back whole (36..196),
                // streetlamps & warm town windows relight (148..228).
                isRewinding = true;
                rewindProgress = MathHelper.Clamp(tick / 240f, 0f, 1f);
                eyeOpen = 1f - SmoothStep(12f, 88f, tick);
                slitCut = 1f - SmoothStep(64f, 128f, tick);
                cloudPart = 1f - SmoothStep(72f, 185f, tick);
                chaos = 1f - SmoothStep(18f, 170f, tick);
                constrict = MathHelper.Lerp(0.18f, 0.85f, SmoothStep(0f, 40f, tick));

                // Rewind curve: 1 -> 0 smoothly
                float restoreBridge = 1f - SmoothStep(36f, 122f, tick);
                float restoreBell = 1f - SmoothStep(54f, 160f, tick);
                float restoreTower = 1f - SmoothStep(76f, 194f, tick);

                bridgeBreak = restoreBridge;
                bellFlight = restoreBell;
                towerBreak = restoreTower;
                bellImpactAge = restoreBridge * 42f;
                ruinPhysicsAge = restoreTower * 68f;

                rewind = MathF.Sin(SmoothStep(24f, 206f, tick) * MathHelper.Pi);
                lampWave = 1f - SmoothStep(142f, 224f, tick);
                sanctuaryLamp = MathHelper.Lerp(0.80f, 1f, SmoothStep(80f, 170f, tick));
                break;
            }

            case Act.Lost:
            {
                isLost = true;
                slitCut = 1f;
                cloudPart = MathHelper.Lerp(1f, 0.55f, SmoothStep(90f, 235f, tick));
                eyeOpen = MathHelper.Lerp(1f, 0.25f, SmoothStep(110f, 238f, tick));
                chaos = MathHelper.Lerp(1f, 0.65f, SmoothStep(100f, 238f, tick));
                towerBreak = 1f;
                bellFlight = 1f;
                bridgeBreak = 1f;
                ruinPhysicsAge = 240f;
                bellImpactAge = 200f;
                lampWave = 1f;
                sanctuaryLamp = 1f - SmoothStep(18f, 76f, tick);
                constrict = 0.16f;
                break;
            }
        }

        // Combat gaze overrides pupil constriction smoothly
        if (combatBeam > 0f)
            constrict = Math.Max(constrict, MathHelper.Lerp(0.42f, 1f, combatBeam));
        else if (combatLock > 0f)
            constrict = Math.Max(constrict, MathHelper.Lerp(0.62f, 1f, combatLock));
        else if (combatCharge > 0f)
            constrict = Math.Max(constrict, MathHelper.Lerp(0.25f, 0.62f, combatCharge / 0.6f));

        // Mirror-breach recoil dilates/destabilizes the pupil!
        if (breachFlinch > 0f)
            constrict *= (1f - 0.58f * breachFlinch);

        return new VigilTimeline(
            fade, time, eyeOpen, slitCut, cloudPart, constrict, chaos,
            towerStrain, towerBreak, bellFlight, bridgeBreak,
            firstStrike, firstStrikeAge, firstLock,
            combatCharge, combatLock, combatBeam, combatBeamAge,
            descentVortex, breachFlinch, rewind, rewindProgress,
            ruinPhysicsAge, bellImpactAge, lampWave, sanctuaryLamp,
            isRewinding, isLost);
    }

    /// <summary>
    /// Computes individual lamp/window illumination (0..1) given its normalized distance order
    /// (0 = farthest outskirts, extinguished first; 1 = closest to sanctuary, extinguished last).
    /// </summary>
    private static float EvaluateLampLight(in VigilTimeline tl, float order01, int seed)
    {
        if (tl.IsLost) return 0f;
        float threshold = 0.06f + order01 * 0.82f;
        float dist = tl.LampWave - threshold;
        if (dist <= -0.08f) return 1f;
        if (dist >= 0.08f) return 0f;

        float u = (dist + 0.08f) / 0.16f; // 0 -> 1 as lamp dies (or 1 -> 0 on rewind)
        float flicker = 0.5f + 0.5f * MathF.Sin((tl.Time * 0.72f + seed * 3.1f));
        return MathHelper.Clamp((1f - u) * (0.55f + 0.45f * flicker), 0f, 1f);
    }

    // =========================================================================
    // Shared 2x2 Coarse-Pixel Geometry & Safe Asset Helpers (Zero Allocation)
    // =========================================================================
    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static float SnapGrid(float v, float step) => MathF.Floor(v / step) * step;

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        if (edge1 <= edge0) return x >= edge1 ? 1f : 0f;
        float t = MathHelper.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOutCubic(float t)
    {
        float inv = 1f - MathHelper.Clamp(t, 0f, 1f);
        return 1f - inv * inv * inv;
    }

    private static float Hash01(int seed)
    {
        uint x = (uint)seed;
        x ^= x >> 16;
        x *= 0x7feb352du;
        x ^= x >> 15;
        x *= 0x846ca68bu;
        x ^= x >> 16;
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    private static float HashSigned(int seed) => Hash01(seed) * 2f - 1f;

    private static Color AdditiveColor(Color c, float alpha)
    {
        if (alpha <= 0.002f) return default;
        return new Color(c.R, c.G, c.B, 0) * (alpha * BattleEffects.Flash);
    }

    private static bool TryGetAsset(string key, out Texture2D tex)
    {
        tex = null;
        try
        {
            tex = FieldArt.Get(key);
            return tex != null && !tex.IsDisposed;
        }
        catch
        {
            tex = null;
            return false;
        }
    }

    /// <summary>Screen-space coarse pixel rectangle (used inside DrawSky).</summary>
    private static void RectScreen(SpriteBatch b, float x, float y, float w, float h, Color color, float step = 2f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        int sx = (int)SnapGrid(x, step);
        int sy = (int)SnapGrid(y, step);
        int sw = Math.Max((int)step, (int)SnapGrid(w + step * 0.5f, step));
        int sh = Math.Max((int)step, (int)SnapGrid(h + step * 0.5f, step));
        b.Draw(TextureAssets.MagicPixel.Value, new Rectangle(sx, sy, sw, sh), color);
    }

    /// <summary>World-space coarse 2x2 pixel rectangle given top-left world position (used inside DrawField).</summary>
    private static void RectWorld(SpriteBatch b, float worldX, float worldY, float w, float h, Color color)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float sw = Math.Max(2f, Snap2(w + 1f));
        float sh = Math.Max(2f, Snap2(h + 1f));
        float sx = Snap2(worldX) - Main.screenPosition.X;
        float sy = Snap2(worldY) - Main.screenPosition.Y;
        b.Draw(TextureAssets.MagicPixel.Value, new Vector2(sx, sy),
            new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    /// <summary>World-space coarse 2x2 pixel rectangle centered at (cx, cy).</summary>
    private static void BoxWorld(SpriteBatch b, float cx, float cy, float w, float h, Color color)
    {
        RectWorld(b, cx - w * 0.5f, cy - h * 0.5f, w, h, color);
    }

    /// <summary>World-space horizontal span between leftX and rightX at topY.</summary>
    private static void SpanWorld(SpriteBatch b, float leftX, float rightX, float topY, float h, Color color)
    {
        float w = rightX - leftX;
        if (w <= 0.5f || h <= 0.5f) return;
        RectWorld(b, leftX, topY, w, h, color);
    }

    /// <summary>2x2 stepped world-space line segment (zero rotated blurry rects).</summary>
    private static void SteppedBarWorld(SpriteBatch b, Vector2 a, Vector2 c, float thick, Color color, int maxSteps = 22)
    {
        Vector2 d = c - a;
        float len = d.Length();
        if (len < 1f || thick <= 0.5f) return;
        float t = Math.Max(2f, Snap2(thick + 1f));
        int steps = Math.Clamp((int)MathF.Ceiling(len / Math.Max(4f, t * 1.15f)), 2, maxSteps);
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            Vector2 p = Vector2.Lerp(a, c, u);
            BoxWorld(b, p.X, p.Y, t, t, color);
        }
    }

    /// <summary>Screen-space stepped coarse-pixel line segment (used inside DrawSky).</summary>
    private static void SteppedBarScreen(SpriteBatch b, Vector2 a, Vector2 c, float thick, Color color, float step = 2f, int maxSteps = 20)
    {
        Vector2 d = c - a;
        float len = d.Length();
        if (len < 1f || thick <= 0.5f) return;
        float t = Math.Max(step, SnapGrid(thick + step * 0.5f, step));
        // Adjacent snapped squares must touch, including at steep angles.
        float span = Math.Max(Math.Abs(d.X), Math.Abs(d.Y));
        int steps = Math.Clamp((int)MathF.Ceiling(span / Math.Max(step, t - step)), 2,
            maxSteps >= 18 ? 512 : maxSteps * 4);
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            Vector2 p = Vector2.Lerp(a, c, u);
            RectScreen(b, p.X - t * 0.5f, p.Y - t * 0.5f, t, t, color, step);
        }
    }

    /// <summary>Projects a world coordinate into DrawSky screen space per BRIEF.md contract.</summary>
    private static Vector2 ProjectWorldToSky(Vector2 worldPos)
    {
        return Vector2.Transform(worldPos - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
    }

    /// <summary>Returns approximate visibility attenuation near an active boss so silhouettes stay crisp.</summary>
    private static float BossSkyClearance(ChapterScene s, Vector2 skyPoint, float radius)
    {
        if ((uint)s.BossIndex >= Main.maxNPCs) return 1f;
        NPC boss = Main.npc[s.BossIndex];
        if (!boss.active) return 1f;
        Vector2 bossSky = ProjectWorldToSky(boss.Center);
        float margin = Math.Max(boss.width, boss.height) * 0.65f * Main.GameViewMatrix.Zoom.X;
        float t = MathHelper.Clamp((Vector2.Distance(skyPoint, bossSky) - margin - radius) / 110f, 0f, 1f);
        return MathHelper.SmoothStep(0.32f, 1f, t);
    }
}
