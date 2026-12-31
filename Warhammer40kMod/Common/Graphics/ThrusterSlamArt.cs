using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Graphics;

/// <summary>
/// Client-only 2x2 coarse-pixel procedural renderer for Dive-Slam projectiles
/// (<see cref="Content.Projectiles.ThrusterSlamWave"/> and <see cref="Content.Projectiles.ThrusterGroundRipple"/>).
/// Designed for strong frames 2-8 readability in front of enemy packs without obscuring
/// the protagonist/enemies, with strict 2px grid snapping, unified dark ink outlines,
/// 3-tier stepped shading, zero per-frame allocations, and BattleEffects.Reduced/Flash compliance.
/// </summary>
internal static class ThrusterSlamArt
{
    private readonly struct SlamPalette
    {
        public readonly Color Ink;
        public readonly Color Dark;
        public readonly Color Mid;
        public readonly Color Bright;
        public readonly Color Core;
        public readonly Color RubbleRim;

        public SlamPalette(Color ink, Color dark, Color mid, Color bright, Color core, Color rubbleRim)
        {
            Ink = ink;
            Dark = dark;
            Mid = mid;
            Bright = bright;
            Core = core;
            RubbleRim = rubbleRim;
        }
    }

    // Standard Astartes: high-contrast thermal orange-gold with dark gothic ink.
    private static readonly SlamPalette AstartesPalette = new(
        ink: new Color(19, 15, 29),
        dark: new Color(172, 52, 20),
        mid: new Color(242, 128, 36),
        bright: new Color(255, 212, 92),
        core: new Color(255, 246, 208),
        rubbleRim: new Color(244, 196, 126));

    // Heavy Terminator: high-contrast glacial ice-cyan ion with deep cold indigo ink.
    private static readonly SlamPalette TerminatorPalette = new(
        ink: new Color(16, 20, 38),
        dark: new Color(24, 92, 182),
        mid: new Color(44, 186, 242),
        bright: new Color(148, 244, 255),
        core: new Color(236, 254, 255),
        rubbleRim: new Color(178, 236, 252));

    // Shattered turf / stone rubble & ground ash tones.
    private static readonly Color RubbleOutline = new(22, 18, 26);
    private static readonly Color RubbleDark = new(70, 62, 60);
    private static readonly Color RubbleMid = new(122, 112, 98);
    private static readonly Color RubbleCool = new(166, 156, 144);
    private static readonly Color DustOutline = new(28, 24, 30);
    private static readonly Color DustMid = new(88, 80, 76);

    // 8-slice curling breaking-wave profile (inner trailing tail -> towering crest -> forward-hooked beak).
    private static readonly float[] WaveTopProfile = { 0.24f, 0.44f, 0.66f, 0.88f, 1.00f, 0.96f, 0.78f, 0.48f };
    private static readonly float[] WaveBotLift = { 0f, 0f, 0f, 0f, 0f, 2f, 4f, 8f };

    // 6-slice ground-ripple plowing crest profile (trailing skid -> mid ridge -> forward-leaning hooked fin).
    private static readonly float[] RippleTopProfile = { 0.20f, 0.38f, 0.62f, 0.86f, 1.00f, 0.74f };
    private static readonly float[] RippleBotLift = { 0f, 0f, 0f, 0f, 2f, 6f };

    // =========================================================================
    // 1. ThrusterSlamWave (Main Radial Dive-Slam Touchdown Blast)
    // =========================================================================
    internal static void DrawSlamWave(
        Vector2 center,
        int timeLeft,
        float maxRadius,
        bool heavy,
        float fallRatio,
        int whoAmI)
    {
        if (Main.dedServ || timeLeft <= 0)
            return;

        int age = Math.Clamp(16 - timeLeft, 0, 15);
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();

        ref readonly SlamPalette pal = ref (heavy ? ref TerminatorPalette : ref AstartesPalette);

        // ThrusterSlamWave spawns at ground - Vector2.UnitY * 10f.
        float groundY = Snap2(center.Y + 10f);
        float centerX = Snap2(center.X);
        int seed = whoAmI * 53 + (heavy ? 29 : 13);

        float outlineAlpha = MathHelper.Lerp(0.96f, 0.84f, night);
        float bodyMul = MathHelper.Lerp(0.84f, 1f, flash) * MathHelper.Lerp(1f, 0.90f, night);
        Color coreCol = reduced ? Color.Lerp(pal.Bright, pal.Core, 0.35f) : pal.Core;
        float coreMul = MathHelper.Lerp(0.55f, 1f, flash) * MathHelper.Lerp(1f, 0.86f, night);

        // 1. Ground-hugging shattered crater seam & low earth dust (anchors impact on grass line).
        if (age <= 13)
            DrawGroundCraterSeam(centerX, groundY, age, maxRadius, heavy, in pal, coreCol, outlineAlpha, bodyMul, coreMul, seed, reduced);

        // 2. Angled diagonal thruster exhaust jets shooting up-and-out past enemy silhouettes.
        if (age <= 11)
            DrawAngledExhaustJets(centerX, groundY, age, maxRadius, heavy, fallRatio, in pal, coreCol, outlineAlpha, bodyMul, coreMul, seed, reduced);

        // 3. Thick bilateral sweeping flame / ice-arc waves curling outward from underfoot (hollow center!).
        if (age <= 12)
            DrawBilateralSweepingWave(centerX, groundY, age, maxRadius, heavy, fallRatio, in pal, coreCol, outlineAlpha, bodyMul, coreMul, seed, reduced);

        // 4. Deterministic ballistic shattered ground debris chunks flying & bouncing outward.
        if (age <= 14)
            DrawShatterDebris(centerX, groundY, age, maxRadius, heavy, fallRatio, in pal, outlineAlpha, seed, reduced);
    }

    private static void DrawGroundCraterSeam(
        float centerX,
        float groundY,
        int age,
        float maxRadius,
        bool heavy,
        in SlamPalette pal,
        Color coreCol,
        float outlineAlpha,
        float bodyMul,
        float coreMul,
        int seed,
        bool reduced)
    {
        float expand = 1f - MathF.Pow(1f - Math.Clamp(age / 7f, 0f, 1f), 2f);
        float fade = age <= 7 ? 1f : MathHelper.Clamp((14f - age) / 7f, 0f, 1f);
        if (fade <= 0.04f)
            return;

        float halfSpan = MathF.Min(maxRadius * 0.80f, maxRadius * (0.34f + 0.46f * expand));
        int segsPerSide = heavy ? 4 : 3;

        // Low-profile turf dust puffs hugging the grass line on flanks (never obscures characters).
        if (age is >= 2 and <= 11)
        {
            float dp = (age - 2f) / 9f;
            float dAlpha = MathF.Sin(Math.Clamp(dp, 0f, 1f) * MathHelper.Pi) * 0.80f;
            int tufts = reduced ? 1 : 2;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < tufts; i++)
                {
                    float dx = side * (22f + i * 24f + dp * (heavy ? 24f : 18f));
                    float dy = -(4f + dp * (4f + i * 2f));
                    float w = i == 0 ? 10f : 6f;
                    float h = 4f;
                    Box(centerX + dx, groundY + dy, w + 4f, h + 4f, DustOutline * (dAlpha * outlineAlpha));
                    Box(centerX + dx, groundY + dy, w, h, DustMid * dAlpha);
                }
            }
        }

        Color outCol = pal.Ink * (fade * outlineAlpha);
        Color darkCol = pal.Dark * (fade * bodyMul);
        Color midCol = pal.Mid * (fade * bodyMul);
        float centerNotchW = SnapEven((heavy ? 36f : 28f) * (age <= 5 ? 1f : 0.72f));

        // Pass 0: Unified dark ink fracture silhouette right on the grass line.
        Box(centerX, groundY - 2f, centerNotchW + 4f, 8f, outCol);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < segsPerSide; i++)
            {
                float f0 = i / (float)segsPerSide;
                float f1 = (i + 1) / (float)segsPerSide;
                float x0 = centerX + side * (halfSpan * f0);
                float x1 = centerX + side * (halfSpan * f1);
                float yOff = (i & 1) == 0 ? -2f : 0f;
                float thick = i == 0 ? 4f : 2f;
                OrthoBar(x0, groundY + yOff, x1, groundY + yOff, thick, 2f, outCol);
            }
        }

        // Pass 1: Deep ember/cobalt fractured bed.
        Box(centerX, groundY - 2f, centerNotchW, 4f, darkCol);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < segsPerSide; i++)
            {
                float f0 = i / (float)segsPerSide;
                float f1 = (i + 1) / (float)segsPerSide;
                float x0 = centerX + side * (halfSpan * f0);
                float x1 = centerX + side * (halfSpan * f1);
                float yOff = (i & 1) == 0 ? -2f : 0f;
                float thick = i == 0 ? 4f : 2f;
                OrthoBar(x0, groundY + yOff, x1, groundY + yOff, thick, 0f, darkCol);
            }
        }

        // Pass 2: Saturated glowing fissure vein (frames 1-8) + compact 2px boot-line spark core (frames 1-5).
        if (age <= 8)
        {
            float hotFade = MathHelper.Clamp((9f - age) / 7f, 0f, 1f);
            float hotSpan = halfSpan * 0.74f;
            OrthoBar(centerX - hotSpan, groundY - 2f, centerX + hotSpan, groundY - 2f, 2f, 0f, midCol * hotFade);
            if (age <= 5)
            {
                float cFade = MathHelper.Clamp((6f - age) / 5f, 0f, 1f) * coreMul;
                float cSpan = MathF.Min(halfSpan * 0.42f, heavy ? 42f : 32f);
                OrthoBar(centerX - cSpan, groundY - 2f, centerX + cSpan, groundY - 2f, 2f, 0f, coreCol * cFade);
            }
        }

        // Tiny crisp scorch crack tick downward into top turf pixel (strictly 2px deep, never a circle).
        if (age <= 9)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float tx = centerX + side * (halfSpan * (0.35f + 0.12f * Hash01(seed + side * 7)));
                Box(tx, groundY + 2f, 6f, 4f, outCol * 0.85f);
                Box(tx, groundY + 2f, 2f, 2f, darkCol);
            }
        }
    }

    private static void DrawBilateralSweepingWave(
        float centerX,
        float groundY,
        int age,
        float maxRadius,
        bool heavy,
        float fallRatio,
        in SlamPalette pal,
        Color coreCol,
        float outlineAlpha,
        float bodyMul,
        float coreMul,
        int seed,
        bool reduced)
    {
        float prog = Math.Clamp(age / 11f, 0f, 1f);
        float easeOut = 1f - MathF.Pow(1f - prog, 2.25f);
        float waveAlpha = age <= 7 ? 1f : MathHelper.Clamp((13f - age) / 6f, 0f, 1f);
        if (waveAlpha <= 0.04f)
            return;

        // Outer crest sweeps swiftly to ~94% of MaxRadius (never exceeds damage radius!).
        float outerSpan = maxRadius * MathHelper.Lerp(0.38f, 0.94f, easeOut);

        // Inner edge hollows out swiftly from underfoot so the hero and center enemies stay readable!
        float innerStart = heavy ? 16f : 12f;
        float innerEnd = maxRadius * 0.62f;
        float innerSpan = MathHelper.Lerp(innerStart, innerEnd, prog * prog * 0.72f + prog * 0.28f);
        float spanW = MathF.Max(14f, outerSpan - innerSpan);

        // Height rises boldly in frames 1-6 (clearly readable beside/behind enemy packs, well below Orbital Strike).
        float heightCurve = age <= 2
            ? MathHelper.Lerp(0.74f, 1.0f, age / 2f)
            : age <= 6
                ? 1.0f - (age - 2f) * 0.03f
                : MathHelper.Lerp(0.88f, 0.36f, (age - 6f) / 6f);
        float basePeakH = (heavy ? 36f : 28f) + fallRatio * (heavy ? 8f : 6f);
        float peakH = MathF.Max(8f, basePeakH * heightCurve);

        Color outCol = pal.Ink * (waveAlpha * outlineAlpha);
        Color darkCol = pal.Dark * (waveAlpha * bodyMul);
        Color midCol = pal.Mid * (waveAlpha * bodyMul);
        Color brightCol = pal.Bright * (waveAlpha * bodyMul);
        Color rimCol = age <= 5
            ? Color.Lerp(pal.Bright, coreCol, (6f - age) / 6f) * (waveAlpha * coreMul)
            : pal.Bright * (waveAlpha * bodyMul);

        // On dissipating late frames (age >= 9), drop trailing inner slices so the wave breaks cleanly.
        int startSlice = age >= 11 ? 4 : age >= 9 ? 2 : 0;
        const int sliceCount = 8;

        Span<float> sxLeft = stackalloc float[sliceCount];
        Span<float> sxW = stackalloc float[sliceCount];
        Span<float> syTop = stackalloc float[sliceCount];
        Span<float> syH = stackalloc float[sliceCount];

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = startSlice; i < sliceCount; i++)
            {
                float f0 = i / (float)sliceCount;
                float f1 = (i + 1) / (float)sliceCount;
                float xA = centerX + side * (innerSpan + spanW * f0);
                float xB = centerX + side * (innerSpan + spanW * f1);
                float xMin = Snap2(MathF.Min(xA, xB));
                float xMax = Snap2(MathF.Max(xA, xB));
                // Ensure slices overlap by 2px horizontally so unified outline has zero vertical seams.
                float w = MathF.Max(4f, (xMax - xMin) + 2f);
                if (side < 0)
                    xMin -= 2f;

                float topH = SnapEven(peakH * WaveTopProfile[i]);
                float lift = MathF.Min(topH - 4f, WaveBotLift[i] * (age <= 8 ? 1f : 0.5f));
                if (lift < 0f) lift = 0f;
                float h = MathF.Max(4f, SnapEven(topH - lift));
                float topY = groundY - Snap2(topH);

                sxLeft[i] = xMin;
                sxW[i] = w;
                syTop[i] = topY;
                syH[i] = h;
            }

            // Pass 0: Unified 2px dark ink outer silhouette around entire breaking wave.
            for (int i = startSlice; i < sliceCount; i++)
                RectWorld(sxLeft[i] - 2f, syTop[i] - 2f, sxW[i] + 4f, syH[i] + 4f, outCol);

            // Pass 1: Tier 1 deep base fill.
            for (int i = startSlice; i < sliceCount; i++)
                RectWorld(sxLeft[i], syTop[i], sxW[i], syH[i], darkCol);

            // Pass 2: Tier 2 saturated orange / ice-cyan main body (sculpted 3-tier bevel:
            // deeper dark base on the trailing tail, fuller bright volume toward the leading crest).
            for (int i = startSlice; i < sliceCount; i++)
            {
                float darkInset = i == 0 ? MathF.Max(2f, syH[i] - 2f) : (i <= 2 && syH[i] >= 8f) ? 4f : 2f;
                float hMid = syH[i] > darkInset ? syH[i] - darkInset : 2f;
                RectWorld(sxLeft[i], syTop[i], sxW[i], hMid, midCol);
            }

            // Pass 3: Tier 3 bright upper crest + crisp 2px stepped highlight along leading breaking edge.
            for (int i = startSlice; i < sliceCount; i++)
            {
                if (i >= 3)
                {
                    float crestH = (i >= 4 && i <= 6 && syH[i] >= 10f) ? 4f : 2f;
                    RectWorld(sxLeft[i], syTop[i], sxW[i], crestH, brightCol);
                }

                // Crisp 2px stepped highlight hugging the forward curling face & lip.
                if (i >= 5 && age <= 9)
                {
                    float leadX = side > 0 ? (sxLeft[i] + sxW[i] - 2f) : sxLeft[i];
                    float leadH = MathF.Min(syH[i], i == 7 ? syH[i] : 6f);
                    RectWorld(leadX, syTop[i], 2f, leadH, rimCol);
                    if (i <= 6)
                        RectWorld(sxLeft[i], syTop[i], sxW[i], 2f, rimCol);
                }
            }

            // Pass 4: Tier-distinct crest ornaments (Astartes serrated flame licks vs Terminator ice-cyan arc spurs).
            if (age is >= 1 and <= 9)
            {
                int ornamentCount = reduced ? 1 : 2;
                for (int k = 0; k < ornamentCount; k++)
                {
                    int idx = k == 0 ? 5 : 3;
                    if (idx < startSlice) continue;
                    float ox = sxLeft[idx] + sxW[idx] * 0.5f;
                    float oy = syTop[idx];

                    if (heavy)
                    {
                        // Terminator: jagged forward-leaning stepped cryo-arc spur crackling off the crest.
                        float jx1 = ox + side * (6f + k * 4f);
                        float jy1 = oy - (6f + (1 - k) * 4f);
                        float jx2 = jx1 + side * (6f + Hash01(seed + side * 11 + k * 7) * 4f);
                        float jy2 = jy1 - (4f + k * 2f);
                        DrawSteppedStair(ox, oy, jx1, jy1, 2f, 2f, outCol);
                        DrawSteppedStair(jx1, jy1, jx2, jy2, 2f, 2f, outCol);
                        DrawSteppedStair(ox, oy, jx1, jy1, 2f, 0f, brightCol);
                        DrawSteppedStair(jx1, jy1, jx2, jy2, 2f, 0f, age <= 6 ? rimCol : midCol);
                    }
                    else
                    {
                        // Astartes: swept-back stepped flame lick curling off the breaking shoulder.
                        float fx1 = ox - side * (4f + k * 2f);
                        float fy1 = oy - (4f + (1 - k) * 2f);
                        float fx2 = fx1 - side * 6f;
                        float fy2 = fy1 - 2f;
                        Box(fx1, fy1, 8f, 6f, outCol);
                        Box(fx2, fy2, 6f, 4f, outCol);
                        Box(fx1, fy1, 4f, 4f, midCol);
                        Box(fx1, fy1 - 1f, 2f, 2f, brightCol);
                        Box(fx2, fy2, 2f, 2f, age <= 5 ? rimCol : brightCol);
                    }
                }
            }
        }
    }

    private static void DrawAngledExhaustJets(
        float centerX,
        float groundY,
        int age,
        float maxRadius,
        bool heavy,
        float fallRatio,
        in SlamPalette pal,
        Color coreCol,
        float outlineAlpha,
        float bodyMul,
        float coreMul,
        int seed,
        bool reduced)
    {
        float jetAlpha = age <= 6 ? 1f : MathHelper.Clamp((12f - age) / 6f, 0f, 1f);
        if (jetAlpha <= 0.04f)
            return;

        float t = Math.Clamp(age / 10f, 0f, 1f);
        float grow = MathF.Sin(Math.Clamp(t * 1.65f, 0f, 1f) * MathHelper.PiOver2);
        float shrink = age <= 5 ? 1f : MathHelper.Clamp(1f - (age - 5f) / 7f, 0.25f, 1f);

        Color outCol = pal.Ink * (jetAlpha * outlineAlpha);
        Color darkCol = pal.Dark * (jetAlpha * bodyMul);
        Color midCol = pal.Mid * (jetAlpha * bodyMul);
        Color brightCol = pal.Bright * (jetAlpha * bodyMul);
        Color spineCol = (age <= 5 ? coreCol : pal.Bright) * (jetAlpha * coreMul);

        int pairs = reduced ? 1 : 2;

        for (int p = 0; p < pairs; p++)
        {
            if (p == 1 && age > 8)
                continue;

            // Pair 0: Bold wide-sweeping ~30 deg diagonal thruster blast (clears crowd flanks).
            // Pair 1: Higher ~52 deg upper vent plume (peeks above enemy heads, well below Orbital Strike).
            float dirX = p == 0 ? 0.866f : 0.615f;
            float dirY = p == 0 ? -0.500f : -0.788f;

            float baseLen = p == 0
                ? (heavy ? 76f : 58f) + fallRatio * (heavy ? 14f : 10f)
                : (heavy ? 54f : 42f) + fallRatio * (heavy ? 10f : 6f);
            float maxHoriz = maxRadius * (p == 0 ? 0.86f : 0.64f);
            float rootOffsetX = (heavy ? 18f : 14f) + age * (p == 0 ? 2.6f : 1.6f);
            float len = MathF.Min(baseLen * (0.50f + 0.50f * grow) * shrink, MathF.Max(16f, (maxHoriz - rootOffsetX) / dirX));

            // Keep step spacing <= 4.5px so adjacent 2px-snapped blocks fuse into one continuous stepped plume.
            int steps = Math.Clamp((int)MathF.Ceiling(len / 4.5f) + 1, p == 0 ? 5 : 4, p == 0 ? 15 : 11);
            float rootThick = p == 0 ? (heavy ? 10f : 8f) : (heavy ? 8f : 6f);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 root = new(
                    centerX + side * rootOffsetX,
                    groundY - (p == 0 ? 6f : 12f) - age * (p == 0 ? 0.8f : 1.2f));
                Vector2 v = new(side * dirX, dirY);

                // Pass 0: Continuous dark ink stepped contour.
                for (int s = 0; s < steps; s++)
                {
                    float frac = s / (float)Math.Max(1, steps - 1);
                    Vector2 pt = root + v * (len * frac);
                    float bw = SnapEven(MathHelper.Lerp(rootThick, 4f, frac));
                    float bh = SnapEven(MathHelper.Lerp(rootThick - 2f, 4f, frac));
                    if (s == steps - 1) { bw = 4f; bh = 2f; }
                    Box(pt.X, pt.Y, bw + 4f, bh + 4f, outCol);
                }

                // Pass 1: Deep tier body.
                for (int s = 0; s < steps; s++)
                {
                    float frac = s / (float)Math.Max(1, steps - 1);
                    Vector2 pt = root + v * (len * frac);
                    float bw = SnapEven(MathHelper.Lerp(rootThick, 4f, frac));
                    float bh = SnapEven(MathHelper.Lerp(rootThick - 2f, 4f, frac));
                    if (s == steps - 1) { bw = 4f; bh = 2f; }
                    Box(pt.X, pt.Y, bw, bh, darkCol);
                }

                // Pass 2: Saturated mid tier shifted slightly toward upper/leading edge.
                for (int s = 0; s < steps; s++)
                {
                    float frac = s / (float)Math.Max(1, steps - 1);
                    Vector2 pt = root + v * (len * frac);
                    float bw = MathF.Max(2f, SnapEven(MathHelper.Lerp(rootThick - 2f, 2f, frac)));
                    float bh = MathF.Max(2f, SnapEven(MathHelper.Lerp(rootThick - 4f, 2f, frac)));
                    Box(pt.X, pt.Y - 1f, bw, bh, s < steps - 2 ? midCol : brightCol);
                }

                // Pass 3: Crisp 2px stepped core highlight along inner jet spine (frames 1-7).
                if (age <= 7)
                {
                    int coreSteps = Math.Max(2, steps - 2);
                    for (int s = 0; s < coreSteps; s++)
                    {
                        float frac = s / (float)Math.Max(1, steps - 1);
                        Vector2 pt = root + v * (len * frac);
                        bool hot = s * 2 < coreSteps;
                        Box(pt.X, pt.Y - 1f, s <= 1 ? 4f : 2f, 2f, hot ? spineCol : brightCol);
                    }
                }

                // Crisp detaching ember / ion fleck flying ahead of the plume tip.
                if (age >= 2 && (p == 0 || age <= 7))
                {
                    float leadDist = len + (p == 0 ? 6f : 4f) + age * (p == 0 ? 2.2f : 1.4f) + Hash01(seed + side * 17 + p * 11) * 5f;
                    Vector2 spark = root + v * leadDist;
                    float sparkFade = MathHelper.Clamp((12f - age) / 8f, 0f, 1f);
                    Box(spark.X, spark.Y, 6f, 6f, outCol * (sparkFade * 0.9f));
                    Box(spark.X, spark.Y, 2f, 2f, (age <= 6 ? spineCol : brightCol) * sparkFade);
                }
            }
        }
    }

    private static void DrawShatterDebris(
        float centerX,
        float groundY,
        int age,
        float maxRadius,
        bool heavy,
        float fallRatio,
        in SlamPalette pal,
        float outlineAlpha,
        int seed,
        bool reduced)
    {
        float u = age / 14f;
        float fade = age <= 9 ? 1f : MathHelper.Clamp((15f - age) / 6f, 0f, 1f);
        if (fade <= 0.04f)
            return;

        int perSide = reduced ? (heavy ? 3 : 2) : (heavy ? 5 : 4);
        bool blastLit = age <= 6;
        Color rimCol = (blastLit ? pal.RubbleRim : RubbleCool) * fade;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < perSide; i++)
            {
                int cSeed = seed + (side > 0 ? 97 : 41) + i * 29;
                float h1 = HashSigned(cSeed);
                float h2 = Hash01(cSeed + 13);

                float x0 = side * (12f + i * 7f);
                float maxTravel = MathF.Min(maxRadius * 0.95f - MathF.Abs(x0), (34f + i * 18f + fallRatio * 20f) * (heavy ? 1.18f : 1f));
                float travelX = side * MathF.Max(18f, maxTravel + h1 * 8f);
                float vy = (48f + (perSide - 1 - i) * 16f + fallRatio * 14f + h2 * 10f) * (heavy ? 1.12f : 1f);
                float g = 156f + i * 22f;

                // Crisp ballistic arc with a single low bounce on the grass line.
                float tHit = 2f * vy / g;
                float lift;
                if (u <= tHit)
                {
                    lift = MathF.Max(0f, vy * u - 0.5f * g * u * u);
                }
                else
                {
                    float u2 = u - tHit;
                    float vy2 = vy * 0.34f;
                    lift = MathF.Max(0f, vy2 * u2 - 0.5f * g * u2 * u2);
                }

                float px = centerX + x0 + travelX * MathF.Pow(u, 0.78f);
                float py = groundY - 2f - lift;

                // Irregular chunky 2x2 Terraria stone silhouettes (L-slab / angular boulder / shard / chip).
                float w = i == 0 ? 8f : i == 1 ? 6f : i == 2 ? 8f : 4f;
                float h = i == 0 ? 6f : i == 1 ? 6f : i == 2 ? 4f : 4f;
                if (age >= 12 && w > 4f)
                    w -= 2f;

                // Pass 0: Solid dark stone outline.
                Box(px, py, w + 4f, h + 4f, RubbleOutline * (fade * outlineAlpha));
                if (i == 0 && age <= 10)
                    Box(px - side * 2f, py - 4f, 8f, 6f, RubbleOutline * (fade * outlineAlpha));

                // Pass 1: Dark stone base.
                Box(px, py, w, h, RubbleDark * fade);
                if (i == 0 && age <= 10)
                    Box(px - side * 2f, py - 4f, 4f, 2f, RubbleMid * fade);

                // Pass 2: Shifted mid stone face.
                if (w >= 6f && h >= 6f)
                    Box(px - side * 1f, py - 1f, w - 2f, h - 2f, RubbleMid * fade);
                else if (w >= 6f)
                    Box(px - side * 1f, py, w - 2f, 2f, RubbleMid * fade);

                // Pass 3: 2px rim catch-light reflecting the orange-gold or ice-cyan slam flash.
                Box(px - side * (w >= 8f ? 2f : 0f), py - (h >= 6f ? 2f : 0f), w >= 8f ? 4f : 2f, 2f, rimCol);
            }
        }
    }

    // =========================================================================
    // 2. ThrusterGroundRipple (Twin Outward Ground-Hugging Plowing Shock Waves)
    // =========================================================================
    internal static void DrawGroundRipple(
        Vector2 bottom,
        int dir,
        int timeLeft,
        bool heavy,
        float fallRatio,
        int whoAmI)
    {
        if (Main.dedServ || timeLeft <= 0)
            return;

        int maxLife = heavy ? 22 : 18;
        int age = Math.Clamp(maxLife - timeLeft, 0, maxLife);
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();

        ref readonly SlamPalette pal = ref (heavy ? ref TerminatorPalette : ref AstartesPalette);

        float groundY = Snap2(bottom.Y);
        float anchorX = Snap2(bottom.X);
        int seed = whoAmI * 43 + (dir > 0 ? 17 : 7);

        float alpha = timeLeft <= 6 ? MathHelper.Clamp(timeLeft / 6f, 0f, 1f) : 1f;
        float outlineAlpha = MathHelper.Lerp(0.96f, 0.84f, night);
        float bodyMul = MathHelper.Lerp(0.84f, 1f, flash) * MathHelper.Lerp(1f, 0.90f, night);
        Color coreCol = reduced ? Color.Lerp(pal.Bright, pal.Core, 0.35f) : pal.Core;
        float coreMul = MathHelper.Lerp(0.55f, 1f, flash) * MathHelper.Lerp(1f, 0.86f, night);

        // Smooth rise on frames 0-2, strong plowing wave through mid-life, clean taper on last 7 ticks.
        // Scale trailing tail length by early travel age so it never leaks backward across the impact center.
        float rise = age <= 1 ? 0.78f : age == 2 ? 0.94f : 1f;
        float travelGrow = MathHelper.Clamp(age / 3.5f, 0.34f, 1f);
        float tailScale = timeLeft <= 7 ? (0.38f + 0.62f * MathF.Sqrt(timeLeft / 7f)) : 1f;
        // Strictly within collision height (34f Astartes / 46f Terminator).
        float peakH = MathF.Max(6f, (heavy ? 38f : 28f) * (0.92f + 0.10f * fallRatio) * rise * tailScale);
        float trailLen = (heavy ? 32f : 26f) * travelGrow * (0.55f + 0.45f * tailScale);
        float leadReach = (heavy ? 10f : 8f) * (0.60f + 0.40f * tailScale);

        Color outCol = pal.Ink * (alpha * outlineAlpha);
        Color darkCol = pal.Dark * (alpha * bodyMul);
        Color midCol = pal.Mid * (alpha * bodyMul);
        Color brightCol = pal.Bright * (alpha * bodyMul);
        Color rimCol = (timeLeft > 7 ? coreCol : pal.Bright) * (alpha * coreMul);

        // 1. Ground-hugging scorch / frost rail right on turf line beneath the plowing fin.
        float railBackX = anchorX - dir * (trailLen + 2f);
        float railFrontX = anchorX + dir * (leadReach - 2f);
        OrthoBar(railBackX, groundY - 2f, railFrontX, groundY - 2f, 2f, 2f, outCol * 0.90f);
        OrthoBar(railBackX, groundY - 2f, railFrontX, groundY - 2f, 2f, 0f, darkCol);
        if (timeLeft > 5)
            OrthoBar(anchorX - dir * (trailLen * 0.55f), groundY - 2f, railFrontX, groundY - 2f, 2f, 0f, midCol);

        // 2. Sculpted 6-slice forward-leaning plowing shockwave fin (unified 4-pass Painter's order).
        const int sliceCount = 6;
        int startSlice = timeLeft <= 3 ? 3 : timeLeft <= 5 ? 1 : 0;

        Span<float> sxLeft = stackalloc float[sliceCount];
        Span<float> sxW = stackalloc float[sliceCount];
        Span<float> syTop = stackalloc float[sliceCount];
        Span<float> syH = stackalloc float[sliceCount];

        for (int i = startSlice; i < sliceCount; i++)
        {
            float f0 = i / (float)sliceCount;
            float f1 = (i + 1) / (float)sliceCount;
            float xA = anchorX + dir * MathHelper.Lerp(-trailLen, leadReach, f0);
            float xB = anchorX + dir * MathHelper.Lerp(-trailLen, leadReach, f1);
            float xMin = Snap2(MathF.Min(xA, xB));
            float xMax = Snap2(MathF.Max(xA, xB));
            float w = MathF.Max(4f, (xMax - xMin) + 2f);
            if (dir < 0)
                xMin -= 2f;

            // Subtle 2px organic crest flicker (disabled in Reduced mode).
            float waveJit = (!reduced && i == 4 && ((age / 2) & 1) == 1) ? 2f : 0f;
            float topH = SnapEven(peakH * RippleTopProfile[i] + waveJit);
            float lift = MathF.Min(topH - 4f, RippleBotLift[i] * tailScale);
            if (lift < 0f) lift = 0f;
            float h = MathF.Max(4f, SnapEven(topH - lift));
            float topY = groundY - Snap2(topH);

            sxLeft[i] = xMin;
            sxW[i] = w;
            syTop[i] = topY;
            syH[i] = h;
        }

        // Pass 0: Continuous dark ink outer contour.
        for (int i = startSlice; i < sliceCount; i++)
            RectWorld(sxLeft[i] - 2f, syTop[i] - 2f, sxW[i] + 4f, syH[i] + 4f, outCol);

        // Pass 1: Tier 1 deep base fill.
        for (int i = startSlice; i < sliceCount; i++)
            RectWorld(sxLeft[i], syTop[i], sxW[i], syH[i], darkCol);

        // Pass 2: Tier 2 saturated body (deeper dark base toward trailing skid, fuller volume at leading crest).
        for (int i = startSlice; i < sliceCount; i++)
        {
            float darkInset = i == 0 ? MathF.Max(2f, syH[i] - 2f) : (i <= 2 && syH[i] >= 8f) ? 4f : 2f;
            float hMid = syH[i] > darkInset ? syH[i] - darkInset : 2f;
            RectWorld(sxLeft[i], syTop[i], sxW[i], hMid, midCol);
        }

        // Pass 3: Tier 3 bright upper ridge + crisp 2px stepped highlight along leading breaking edge.
        for (int i = startSlice; i < sliceCount; i++)
        {
            if (i >= 3)
            {
                float crestH = (i == 4 && syH[i] >= 10f) ? 4f : 2f;
                RectWorld(sxLeft[i], syTop[i], sxW[i], crestH, brightCol);
            }
            if (i >= 4)
            {
                float leadX = dir > 0 ? (sxLeft[i] + sxW[i] - 2f) : sxLeft[i];
                RectWorld(leadX, syTop[i], 2f, MathF.Min(syH[i], 8f), rimCol);
                RectWorld(sxLeft[i], syTop[i], sxW[i], 2f, rimCol);
            }
        }

        // 3. Tier-distinct crest accent (Terminator forward ice-arc fang vs Astartes trailing flame curl).
        if (timeLeft > 5)
        {
            float crestX = sxLeft[4] + sxW[4] * 0.5f;
            float crestY = syTop[4];

            if (heavy)
            {
                float ax1 = crestX + dir * 6f;
                float ay1 = crestY - 6f;
                float ax2 = ax1 + dir * 6f;
                float ay2 = ay1 - 2f;
                DrawSteppedStair(crestX, crestY, ax1, ay1, 2f, 2f, outCol);
                DrawSteppedStair(ax1, ay1, ax2, ay2, 2f, 2f, outCol);
                DrawSteppedStair(crestX, crestY, ax1, ay1, 2f, 0f, brightCol);
                DrawSteppedStair(ax1, ay1, ax2, ay2, 2f, 0f, rimCol);
            }
            else
            {
                float fx = crestX - dir * 6f;
                float fy = crestY - 4f;
                Box(fx, fy, 8f, 6f, outCol);
                Box(fx, fy, 4f, 2f, midCol);
                Box(fx + dir * 1f, fy, 2f, 2f, brightCol);
            }
        }

        // 4. Kicked-up ground rubble chips tumbling off the plowing wave heel (zero extra Dust).
        int chips = reduced ? 1 : 2;
        for (int c = 0; c < chips; c++)
        {
            float cycle = ((age + c * 4) % 8) / 8f;
            float chipAlpha = MathF.Sin(cycle * MathHelper.Pi) * alpha;
            if (chipAlpha <= 0.12f)
                continue;

            float cx = anchorX - dir * (6f + c * 8f + cycle * 16f);
            float cy = groundY - 4f - MathF.Sin(cycle * MathHelper.Pi) * (10f + c * 4f + Hash01(seed + c * 11) * 4f);
            float cw = c == 0 ? 4f : 2f;
            float ch = c == 0 ? 4f : 2f;
            Box(cx, cy, cw + 4f, ch + 4f, RubbleOutline * (chipAlpha * outlineAlpha));
            Box(cx, cy, cw, ch, c == 0 ? RubbleMid * chipAlpha : pal.RubbleRim * chipAlpha);
        }
    }

    // =========================================================================
    // Low-Level Strict 2x2 World-Grid Primitives (Zero Allocation)
    // =========================================================================
    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    private static float ComputeNightFactor()
    {
        Color sky = Main.ColorOfTheSkies;
        float luma = (sky.R * 0.299f + sky.G * 0.587f + sky.B * 0.114f) / 255f;
        return MathHelper.Clamp((0.56f - luma) / 0.44f, 0f, 1f);
    }

    private static void RectWorld(float leftX, float topY, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0)
            return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        float x = Snap2(leftX) - Main.screenPosition.X;
        float y = Snap2(topY) - Main.screenPosition.Y;
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            new Vector2(x, y),
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            Vector2.Zero,
            new Vector2(sw, sh),
            SpriteEffects.None);
    }

    private static void Box(float cx, float cy, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0)
            return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        float x = Snap2(cx - sw * 0.5f) - Main.screenPosition.X;
        float y = Snap2(cy - sh * 0.5f) - Main.screenPosition.Y;
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            new Vector2(x, y),
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            Vector2.Zero,
            new Vector2(sw, sh),
            SpriteEffects.None);
    }

    private static void OrthoBar(float ax, float ay, float bx, float by, float thick, float pad, Color color)
    {
        if (color.A == 0 || thick <= 0f)
            return;
        float x0 = Snap2(MathF.Min(ax, bx));
        float x1 = Snap2(MathF.Max(ax, bx));
        float y0 = Snap2(MathF.Min(ay, by));
        float y1 = Snap2(MathF.Max(ay, by));
        float t = SnapEven(thick);
        float half = MathF.Floor((t * 0.5f) * 0.5f) * 2f;
        float left = x0 - half - pad;
        float top = y0 - half - pad;
        float w = (x1 - x0) + t + pad * 2f;
        float h = (y1 - y0) + t + pad * 2f;
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            new Vector2(left - Main.screenPosition.X, top - Main.screenPosition.Y),
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            Vector2.Zero,
            new Vector2(w, h),
            SpriteEffects.None);
    }

    private static void DrawSteppedStair(float ax, float ay, float bx, float by, float thick, float pad, Color color)
    {
        float sx0 = Snap2(ax);
        float sy0 = Snap2(ay);
        float sx1 = Snap2(bx);
        float sy1 = Snap2(by);
        float dx = MathF.Abs(sx1 - sx0);
        float dy = MathF.Abs(sy1 - sy0);

        if (dx < 2f || dy < 2f)
        {
            OrthoBar(sx0, sy0, sx1, sy1, thick, pad, color);
            return;
        }

        if (dx >= dy)
        {
            float midX = Snap2((sx0 + sx1) * 0.5f);
            OrthoBar(sx0, sy0, midX, sy0, thick, pad, color);
            OrthoBar(midX, sy0, midX, sy1, thick, pad, color);
            OrthoBar(midX, sy1, sx1, sy1, thick, pad, color);
        }
        else
        {
            float midY = Snap2((sy0 + sy1) * 0.5f);
            OrthoBar(sx0, sy0, sx0, midY, thick, pad, color);
            OrthoBar(sx0, midY, sx1, midY, thick, pad, color);
            OrthoBar(sx1, midY, sx1, sy1, thick, pad, color);
        }
    }

    private static float Hash01(int seed)
    {
        unchecked
        {
            uint x = (uint)seed * 747796405u + 2891336453u;
            x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0xFFFFu) / 65535f;
        }
    }

    private static float HashSigned(int seed) => Hash01(seed) * 2f - 1f;
}
