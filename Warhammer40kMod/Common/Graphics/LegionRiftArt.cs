using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Graphics;

/// <summary>
/// Client-only 2x2 coarse-pixel renderer for the Black Legion doctrine art:
/// Despoiler Rift Cleave (Warp Rift zone, converging Obsidian Daemon Talons, and Abyssal Collapse Burst).
/// Uses strict axis-aligned 2x2 pixel snapping, heavy dark outlines, 3-tier cold-obsidian / chaos-gold / warp-violet
/// shading, zero per-frame heap allocations, deterministic motion (no 60Hz jitter), and full ReduceFlashes / dedServ compliance.
/// </summary>
internal static class LegionRiftArt
{
    // --- Palette: Heavy Ink + 3-Tier Obsidian + 3-Tier Chaos Gold + 3-Tier Warp Amethyst ---
    private static readonly Color VoidOutline = new(12, 8, 18);
    private static readonly Color VoidAbyss = new(16, 10, 26);
    private static readonly Color ObsidianDark = new(34, 24, 48);
    private static readonly Color ObsidianMid = new(68, 52, 92);

    private static readonly Color GoldShadow = new(140, 94, 24);
    private static readonly Color GoldMid = new(218, 168, 56);
    private static readonly Color GoldBright = new(255, 234, 142);

    private static readonly Color WarpDeep = new(94, 34, 152);
    private static readonly Color WarpMid = new(172, 78, 242);
    private static readonly Color WarpBright = new(228, 168, 255);
    private static readonly Color WarpCore = new(252, 236, 255);

    private const int RiftDuration = 38;
    private const int RiftStations = 15; // odd count -> exact center station at index 7

    // =========================================================================
    // 1. DoctrineZoneProj (BlackLegion): Diagonal Serrated Warp Rift (38 ticks)
    //    Phase 1 (age 1..10):  Rift tears open violently along diagonal cleave axis
    //    Phase 2 (age 11..28): Wide jagged black-gold jaws, translucent dark cavity
    //                          with twisting purple warp shear, inward-sucked shards
    //    Phase 3 (age 29..38): Violent inward pinch & gravity clamps into collapse
    // =========================================================================
    internal static void DrawWarpRift(Projectile proj, int rank)
    {
        if (Main.dedServ || proj == null || !proj.active) return;

        int age = Math.Clamp((int)proj.localAI[0], 1, RiftDuration);
        int timeLeft = Math.Clamp(proj.timeLeft, 1, RiftDuration);
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float rankScale = rank >= 3 ? 1.12f : 1.0f;
        int seed = proj.identity * 97 + 17;

        Vector2 center = proj.Center;
        float ang = proj.ai[2] + MathHelper.PiOver4;
        Vector2 axis = ang.ToRotationVector2();
        Vector2 perp = new(-axis.Y, axis.X);

        // Compute clean 3-beat dynamic envelope
        float lengthScale;
        float widthScale;
        float pinchT = 0f;
        float impactFlare = 0f;

        if (age <= 10)
        {
            // Beat 1: Violent tear-open
            float openT = (age - 1f) / 9f;
            float inv = 1f - openT;
            lengthScale = MathHelper.Lerp(0.42f, 1.0f, 1f - inv * inv * inv);
            widthScale = MathHelper.Lerp(0.22f, 1.0f, MathF.Pow(openT, 0.74f));
            // Talons converge through the open maw right around age 8..10
            if (age >= 7)
                impactFlare = MathF.Sin(((age - 7f) / 5f) * MathHelper.Pi);
        }
        else if (age <= 28)
        {
            // Beat 2: Full yawning rift with smooth deterministic warp respiration (no 60Hz jitter)
            float wave = MathF.Sin(age * 0.42f);
            lengthScale = 1.0f + 0.03f * wave;
            widthScale = 1.0f + 0.065f * MathF.Sin(age * 0.54f);
            if (age <= 13)
                impactFlare = MathHelper.Clamp(1f - (age - 10f) / 3.5f, 0f, 1f);
        }
        else
        {
            // Beat 3: Collapse pinch tightening into singularity
            pinchT = MathHelper.Clamp((age - 28f) / 10f, 0f, 1f);
            float ease = pinchT * pinchT;
            lengthScale = MathHelper.Lerp(1.0f, 0.36f, ease);
            widthScale = MathHelper.Lerp(1.0f, 0.16f, ease);
        }

        float halfLen = 92f * rankScale * lengthScale;
        float maxBelly = (28f + 3.5f * impactFlare) * rankScale * widthScale;

        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;
        Color warpHot = reduced ? WarpBright : WarpCore;

        // Precompute spine and jaw geometry onto the stack (zero heap allocations)
        Span<Vector2> spine = stackalloc Vector2[RiftStations];
        Span<Vector2> leftLip = stackalloc Vector2[RiftStations];
        Span<Vector2> rightLip = stackalloc Vector2[RiftStations];
        Span<float> halfWidths = stackalloc float[RiftStations];

        float bendPhase = age * 0.22f;
        for (int i = 0; i < RiftStations; i++)
        {
            float s = (i / (float)(RiftStations - 1)) * 2f - 1f; // -1 .. +1
            float env = MathF.Pow(MathF.Max(0f, 1f - s * s), 0.72f);
            float jagL = HashSigned(seed + i * 13) * 3.5f * env;
            float jagR = HashSigned(seed + i * 29 + 5) * 3.5f * env;
            float bend = MathF.Sin(s * MathHelper.Pi + bendPhase) * (3.5f * env * (1f - pinchT * 0.6f));

            float hw = maxBelly * env;
            halfWidths[i] = hw;
            Vector2 sp = center + axis * (s * halfLen) + perp * bend;
            spine[i] = sp;
            leftLip[i] = sp - perp * (hw + MathF.Max(0f, jagL));
            rightLip[i] = sp + perp * (hw + MathF.Max(0f, jagR));
        }

        // Layer 1: Broken stepped warp-field crescent arcs & Beat-3 gravity clamps
        DrawRiftOuterField(center, ang, age, pinchT, rankScale, seed, reduced, flash, goldHot);

        // Layer 2: Non-overlapping 2x2 horizontal scanline dark void cavity
        // (Zero double-alpha overlap seams; darker rim walls framing a clear translucent center window!)
        DrawRiftVoidCavityScanlines(leftLip, rightLip, pinchT);

        // Layer 3: Continuous twisting inner amethyst-violet warp ribbons & stepped cross-shear bars
        DrawRiftWarpDistortion(spine, perp, halfWidths, age, pinchT, seed, reduced, flash, warpHot);

        // Layer 4: Heavy black-gold serrated jaw frames, chaos fangs, and hooked horn tips (unified 4-pass painter's order)
        DrawRiftSerratedJaws(spine, leftLip, rightLip, halfWidths, axis, perp, pinchT, impactFlare, seed, goldHot, warpHot);

        // Layer 5: Inward-sucked obsidian/gold/warp debris shards accelerating into the rift mouth
        DrawRiftInwardShards(center, axis, halfLen, age, pinchT, rankScale, seed, reduced, goldHot, warpHot);

        // Layer 6: Beat-3 final singularity pinch knot (timeLeft 4..1) bridging directly into the explosion
        if (timeLeft <= 4)
        {
            float knotT = (5 - timeLeft) / 4f; // 0.25 -> 1.0
            float knotSz = SnapEven(MathHelper.Lerp(10f, 18f, knotT));
            Box(center.X, center.Y, knotSz + 6f, knotSz + 6f, VoidOutline);
            Box(center.X, center.Y, knotSz + 2f, knotSz + 2f, GoldMid);
            Box(center.X, center.Y, MathF.Max(6f, knotSz - 2f), MathF.Max(6f, knotSz - 2f), VoidAbyss);
            Box(center.X, center.Y, MathF.Max(4f, knotSz * 0.45f), MathF.Max(4f, knotSz * 0.45f), warpHot);

            // Compact cross-fissure ignition rays (tight local silhouette, zero fullscreen flash)
            float rayLen = MathHelper.Lerp(26f, 14f, knotT);
            Vector2 rA = axis * rayLen;
            Vector2 rP = perp * (rayLen * 0.72f);
            PlotSteppedBar(center - rA, center + rA, 4f, 2f, VoidOutline);
            PlotSteppedBar(center - rP, center + rP, 4f, 2f, VoidOutline);
            PlotSteppedBar(center - rA, center + rA, 2f, 0f, goldHot);
            PlotSteppedBar(center - rP, center + rP, 2f, 0f, warpHot);
        }
    }

    private static void DrawRiftOuterField(
        Vector2 center, float riftAngle, int age, float pinchT, float rankScale,
        int seed, bool reduced, float flash, Color goldHot)
    {
        // Broken stepped warp-shear crescent arcs orbiting the rift (continuous 2x2 stepped strokes, NO smooth rings!)
        float baseR = MathHelper.Lerp(66f, 26f, pinchT * pinchT) * rankScale;
        float rot = age * 0.055f;
        int arcCount = reduced ? 2 : 4;
        float alpha = (0.76f - 0.14f * pinchT) * (0.68f + 0.32f * flash);

        Span<Vector2> pts = stackalloc Vector2[5];
        for (int a = 0; a < arcCount; a++)
        {
            float startAng = riftAngle + rot + a * (MathHelper.TwoPi / arcCount) + HashSigned(seed + a * 17) * 0.22f;
            float r = baseR + ((a & 1) == 0 ? 8f : -6f) * (1f - pinchT);
            float span = 0.56f;

            for (int k = 0; k < 5; k++)
            {
                float th = startAng + (k / 4f) * span;
                pts[k] = center + th.ToRotationVector2() * r;
            }

            // Pass 1: Continuous dark outline
            for (int k = 0; k < 4; k++)
            {
                float w = (k == 1 || k == 2) ? 4f : 2f;
                PlotSteppedBar(pts[k], pts[k + 1], w, 2f, VoidOutline * (alpha * 0.80f));
            }
            // Pass 2: Deep-to-bright violet fill + crisp gold leading spark
            for (int k = 0; k < 4; k++)
            {
                float w = (k == 1 || k == 2) ? 4f : 2f;
                Color c = k == 0 ? WarpDeep : (k == 2 ? WarpBright : WarpMid);
                PlotSteppedBar(pts[k], pts[k + 1], w, 0f, c * alpha);
            }
            Box(pts[4].X, pts[4].Y, 2f, 2f, goldHot * alpha);
        }

        // Beat 3: 4 chunky black-gold gravity clamp chevrons snapping inward to telegraph collapse detonation
        if (pinchT > 0.02f)
        {
            float clampR = MathHelper.Lerp(88f, 22f, pinchT * pinchT) * rankScale;
            float cAlpha = MathHelper.Clamp(pinchT * 1.4f, 0f, 1f);
            for (int i = 0; i < 4; i++)
            {
                float th = riftAngle + MathHelper.PiOver4 + i * MathHelper.PiOver2;
                Vector2 radial = th.ToRotationVector2();
                Vector2 tan = new(-radial.Y, radial.X);
                Vector2 tip = center + radial * clampR;
                Vector2 wL = tip + radial * 10f + tan * 10f;
                Vector2 wR = tip + radial * 10f - tan * 10f;

                PlotSteppedBar(wL, tip, 4f, 2f, VoidOutline * cAlpha);
                PlotSteppedBar(wR, tip, 4f, 2f, VoidOutline * cAlpha);
                PlotSteppedBar(wL, tip, 4f, 0f, ObsidianDark * cAlpha);
                PlotSteppedBar(wR, tip, 4f, 0f, ObsidianDark * cAlpha);
                PlotSteppedBar(wL, tip, 2f, 0f, GoldMid * cAlpha);
                PlotSteppedBar(wR, tip, 2f, 0f, GoldMid * cAlpha);
                Box(tip.X, tip.Y, 4f, 4f, goldHot * cAlpha);
            }
        }
    }

    private static void DrawRiftVoidCavityScanlines(
        ReadOnlySpan<Vector2> leftLip,
        ReadOnlySpan<Vector2> rightLip,
        float pinchT)
    {
        // Build closed polygon loop on the stack: leftLip[0..N-1] followed by rightLip[N-1..0]
        const int polyCount = RiftStations * 2;
        Span<Vector2> poly = stackalloc Vector2[polyCount];
        float minY = float.MaxValue;
        float maxY = float.MinValue;

        for (int i = 0; i < RiftStations; i++)
        {
            Vector2 pL = leftLip[i];
            Vector2 pR = rightLip[RiftStations - 1 - i];
            poly[i] = pL;
            poly[RiftStations + i] = pR;
            if (pL.Y < minY) minY = pL.Y;
            if (pL.Y > maxY) maxY = pL.Y;
            if (pR.Y < minY) minY = pR.Y;
            if (pR.Y > maxY) maxY = pR.Y;
        }

        // Non-overlapping 4px horizontal 2x2-snapped scanlines:
        // every pixel inside the void cavity is drawn ONCE (zero ugly translucent overlap squares!)
        const float stepY = 4f;
        float yStart = MathF.Floor(minY / stepY) * stepY;
        float yEnd = MathF.Ceiling(maxY / stepY) * stepY;
        float wallAlpha = Math.Min(0.88f, 0.72f + pinchT * 0.14f);
        float centerAlpha = Math.Min(0.62f, 0.34f + pinchT * 0.18f);

        int guard = 0;
        for (float y = yStart; y < yEnd && guard < 68; y += stepY, guard++)
        {
            float sampleY = y + stepY * 0.5f;
            float xMin = float.MaxValue;
            float xMax = float.MinValue;

            for (int i = 0; i < polyCount; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % polyCount];
                if ((a.Y <= sampleY && b.Y > sampleY) || (b.Y <= sampleY && a.Y > sampleY))
                {
                    float t = (sampleY - a.Y) / (b.Y - a.Y);
                    float ix = a.X + (b.X - a.X) * t;
                    if (ix < xMin) xMin = ix;
                    if (ix > xMax) xMax = ix;
                }
            }

            if (xMax <= xMin) continue;

            float sx0 = Snap2(xMin);
            float sx1 = Snap2(xMax + 1f);
            float span = sx1 - sx0;
            if (span < 2f) continue;

            if (span <= 16f)
            {
                // Narrow horn throats: solid rich dark void
                RawRectWorld(sx0, y, span, stepY, VoidAbyss * wallAlpha);
            }
            else
            {
                // Wide belly: deep dark shadow walls framing a translucent center window so enemies stay crisp!
                float rimW = SnapEven(Math.Min(10f, span * 0.24f));
                float midW = span - rimW * 2f;
                RawRectWorld(sx0, y, rimW, stepY, VoidAbyss * wallAlpha);
                if (midW >= 2f)
                    RawRectWorld(sx0 + rimW, y, midW, stepY, VoidAbyss * centerAlpha);
                RawRectWorld(sx1 - rimW, y, rimW, stepY, VoidAbyss * wallAlpha);
            }
        }
    }

    private static void DrawRiftWarpDistortion(
        ReadOnlySpan<Vector2> spine,
        Vector2 perp,
        ReadOnlySpan<float> halfWidths,
        int age,
        float pinchT,
        int seed,
        bool reduced,
        float flash,
        Color warpHot)
    {
        // 2 continuous intertwined purple warp ribbons scrolling lengthwise inside the dark cavity
        int strands = reduced ? 1 : 2;
        float scroll = age * 0.36f;
        float energyAlpha = (0.80f + 0.16f * pinchT) * (0.68f + 0.32f * flash);
        Span<Vector2> ribbonPts = stackalloc Vector2[RiftStations];

        for (int st = 0; st < strands; st++)
        {
            float phaseOff = st * MathHelper.Pi;
            int validCount = 0;
            for (int i = 1; i < RiftStations - 1; i++)
            {
                float hw = halfWidths[i];
                if (hw < 3f) continue;
                float s = (i / (float)(RiftStations - 1)) * 2f - 1f;
                float lat = MathF.Sin(s * 5.2f - scroll + phaseOff) * (hw * 0.56f);
                ribbonPts[validCount++] = spine[i] + perp * lat;
            }
            if (validCount < 2) continue;

            // Pass 1: Continuous stepped deep-violet distortion body (6px -> 4px near ends)
            for (int i = 0; i < validCount - 1; i++)
            {
                float tW = (i == 0 || i == validCount - 2) ? 4f : 6f;
                PlotSteppedBar(ribbonPts[i], ribbonPts[i + 1], tW, 0f, WarpDeep * (energyAlpha * 0.80f));
            }
            // Pass 2: Continuous stepped amethyst core + bright inflection sparks
            for (int i = 0; i < validCount - 1; i++)
            {
                Color c = (i == validCount / 2 || (i & 3) == 1) ? WarpBright : WarpMid;
                PlotSteppedBar(ribbonPts[i], ribbonPts[i + 1], 2f, 0f, c * energyAlpha);
            }
            // Bright focal glint at center twist crossing
            Vector2 midP = ribbonPts[validCount / 2];
            Box(midP.X, midP.Y, 2f, 2f, warpHot * Math.Min(1f, energyAlpha + 0.14f));
        }

        // Crisp 2px stepped horizontal warp-shear bars slicing across the inner cavity
        // Quantized every 2 ticks so distortion shifts cleanly without 60Hz seizure flicker
        int qTick = age / 2;
        int shearCount = reduced ? 3 : 6;
        for (int k = 0; k < shearCount; k++)
        {
            int idx = 2 + ((k * 3 + qTick) % (RiftStations - 4));
            float hw = halfWidths[idx];
            if (hw < 7f) continue;

            float dirSign = (k & 1) == 0 ? 1f : -1f;
            float shift = HashSigned(seed + k * 41 + qTick * 7) * (hw * 0.32f);
            Vector2 p = spine[idx] + perp * shift;
            float barW = SnapEven(MathHelper.Clamp(hw * 0.95f, 8f, 24f));
            Box(p.X + dirSign * 2f, p.Y, barW, 2f, WarpBright * (0.70f * energyAlpha));
        }
    }

    private static void DrawRiftSerratedJaws(
        ReadOnlySpan<Vector2> spine,
        ReadOnlySpan<Vector2> leftLip,
        ReadOnlySpan<Vector2> rightLip,
        ReadOnlySpan<float> halfWidths,
        Vector2 axis,
        Vector2 perp,
        float pinchT,
        float impactFlare,
        int seed,
        Color goldHot,
        Color warpHot)
    {
        // Hooked obsidian-gold chaos horn tips extending beyond the cavity ends
        Vector2 topHornBase = spine[0];
        Vector2 topHornTip = topHornBase - axis * (18f * (1f - pinchT * 0.42f)) + perp * 7f;
        Vector2 botHornBase = spine[RiftStations - 1];
        Vector2 botHornTip = botHornBase + axis * (18f * (1f - pinchT * 0.42f)) - perp * 7f;

        // Unified 4-pass painter's order across BOTH jaws, fangs & horns -> one continuous crisp outline!
        for (int pass = 0; pass < 4; pass++)
        {
            DrawHornPass(topHornBase, topHornTip, pass, goldHot, warpHot);
            DrawHornPass(botHornBase, botHornTip, pass, goldHot, warpHot);

            for (int side = -1; side <= 1; side += 2)
            {
                ReadOnlySpan<Vector2> lip = side < 0 ? leftLip : rightLip;
                Vector2 outDir = perp * side;

                for (int i = 0; i < RiftStations - 1; i++)
                {
                    Vector2 a = lip[i];
                    Vector2 b = lip[i + 1];
                    float sMid = MathF.Abs(((i + 0.5f) / (RiftStations - 1)) * 2f - 1f);
                    float lipThick = sMid < 0.56f ? 8f : (sMid < 0.82f ? 6f : 4f);

                    if (pass == 0)
                    {
                        PlotSteppedBar(a, b, lipThick, 2f, VoidOutline);
                    }
                    else if (pass == 1)
                    {
                        PlotSteppedBar(a, b, lipThick, 0f, ObsidianDark);
                        if (lipThick >= 6f)
                            PlotSteppedBar(a - outDir * 1f, b - outDir * 1f, 2f, 0f, ObsidianMid);
                    }
                    else if (pass == 2)
                    {
                        Vector2 gA = a + outDir * 2f;
                        Vector2 gB = b + outDir * 2f;
                        PlotSteppedBar(gA, gB, lipThick >= 8f ? 4f : 2f, 0f, GoldShadow);
                        PlotSteppedBar(gA + outDir * 1f, gB + outDir * 1f, 2f, 0f, GoldMid);
                    }
                    else
                    {
                        if ((i & 1) == 0 || impactFlare > 0.25f)
                        {
                            Vector2 glint = Vector2.Lerp(a, b, 0.5f) + outDir * 3f;
                            Box(glint.X, glint.Y, 2f, 2f, goldHot);
                        }
                        if (halfWidths[i] >= 6f)
                        {
                            Vector2 inner = Vector2.Lerp(a, b, 0.5f) - outDir * 3f;
                            Box(inner.X, inner.Y, 2f, 2f, warpHot * (0.80f + 0.20f * impactFlare));
                        }
                    }

                    // Asymmetric serrated chaos fangs sprouting along the jaws (continuous stepped tapers!)
                    bool isTooth = side < 0
                        ? (i == 2 || i == 4 || i == 6 || i == 8 || i == 10 || i == 12)
                        : (i == 1 || i == 3 || i == 5 || i == 7 || i == 9 || i == 11);

                    if (isTooth)
                    {
                        float env = MathF.Max(0.35f, 1f - sMid * sMid);
                        float toothLen = (9f + 6f * env + Hash01(seed + i * 31 + side * 7) * 4f) * (1f - pinchT * 0.45f);
                        float tilt = (i < 7 ? -0.42f : 0.42f);
                        Vector2 toothRoot = Vector2.Lerp(a, b, 0.5f);
                        Vector2 toothTip = toothRoot + outDir * toothLen + axis * (tilt * toothLen);
                        Vector2 toothMid = Vector2.Lerp(toothRoot, toothTip, 0.54f);

                        // Inward maw bite-tooth on the wide belly for menacing jagged depth
                        bool hasInnerBarb = i >= 4 && i <= 10 && halfWidths[i] >= 10f;
                        Vector2 innerTip = toothRoot - outDir * (6f + 2f * env);

                        if (pass == 0)
                        {
                            PlotSteppedBar(toothRoot, toothMid, 6f, 2f, VoidOutline);
                            PlotSteppedBar(toothMid, toothTip, 4f, 2f, VoidOutline);
                            if (hasInnerBarb)
                                PlotSteppedBar(toothRoot, innerTip, 4f, 2f, VoidOutline);
                        }
                        else if (pass == 1)
                        {
                            PlotSteppedBar(toothRoot, toothMid, 6f, 0f, ObsidianDark);
                            PlotSteppedBar(toothMid, toothTip, 4f, 0f, ObsidianMid);
                            if (hasInnerBarb)
                                PlotSteppedBar(toothRoot, innerTip, 4f, 0f, ObsidianDark);
                        }
                        else if (pass == 2)
                        {
                            PlotSteppedBar(toothRoot + outDir * 1f, toothMid + outDir * 1f, 4f, 0f, GoldShadow);
                            PlotSteppedBar(toothMid, toothTip, 2f, 0f, GoldMid);
                            if (hasInnerBarb)
                                PlotSteppedBar(toothRoot, innerTip, 2f, 0f, GoldMid);
                        }
                        else
                        {
                            Box(toothTip.X, toothTip.Y, 2f, 2f, goldHot);
                            if (hasInnerBarb)
                                Box(innerTip.X, innerTip.Y, 2f, 2f, goldHot);
                        }
                    }
                }
            }
        }
    }

    private static void DrawHornPass(Vector2 root, Vector2 tip, int pass, Color goldHot, Color warpHot)
    {
        Vector2 mid = Vector2.Lerp(root, tip, 0.52f);
        if (pass == 0)
        {
            PlotSteppedBar(root, mid, 6f, 2f, VoidOutline);
            PlotSteppedBar(mid, tip, 4f, 2f, VoidOutline);
        }
        else if (pass == 1)
        {
            PlotSteppedBar(root, mid, 6f, 0f, ObsidianDark);
            PlotSteppedBar(mid, tip, 4f, 0f, ObsidianMid);
        }
        else if (pass == 2)
        {
            PlotSteppedBar(root, mid, 4f, 0f, GoldShadow);
            PlotSteppedBar(mid, tip, 2f, 0f, GoldMid);
        }
        else
        {
            Box(tip.X, tip.Y, 2f, 2f, goldHot);
            Vector2 wisp = tip + (tip - root).SafeNormalize(Vector2.UnitY) * 6f;
            Box(wisp.X, wisp.Y, 6f, 6f, VoidOutline * 0.70f);
            Box(wisp.X, wisp.Y, 2f, 2f, warpHot * 0.88f);
        }
    }

    private static void DrawRiftInwardShards(
        Vector2 center, Vector2 axis, float halfLen, int age, float pinchT, float rankScale,
        int seed, bool reduced, Color goldHot, Color warpHot)
    {
        int count = reduced ? 7 : 12;
        float speed = 0.048f + pinchT * 0.025f;

        for (int i = 0; i < count; i++)
        {
            int sSeed = seed + i * 37;
            float cycle = (age * speed + Hash01(sSeed)) % 1f;
            float eased = MathF.Pow(cycle, 1.55f); // accelerates violently into the rift!

            float alpha = cycle < 0.14f
                ? cycle / 0.14f
                : (cycle > 0.88f ? (1f - cycle) / 0.12f : 1f);
            if (alpha <= 0.04f) continue;

            float outerR = (146f + Hash01(sSeed + 11) * 32f) * rankScale * (1f - pinchT * 0.35f);
            float r = MathHelper.Lerp(outerR, 14f, eased);
            float baseAng = MathHelper.TwoPi * i / count + HashSigned(sSeed + 19) * 0.32f;
            float swirl = eased * ((i & 1) == 0 ? 0.56f : -0.56f);
            Vector2 offset = (baseAng + swirl).ToRotationVector2() * r;

            // Pull shards into distributed points along the entire rift throat
            Vector2 target = center + axis * (HashSigned(sSeed + 23) * halfLen * 0.46f);
            Vector2 pos = target + offset;
            Vector2 pullDir = (target - pos).SafeNormalize(Vector2.UnitX);

            // Chunky 2x2 suction trail behind shard (makes inward gravity readable even in still screenshots!)
            Vector2 tail1 = pos - pullDir * 7f;
            Vector2 tail2 = pos - pullDir * 14f;
            Box(tail2.X, tail2.Y, 4f, 4f, VoidOutline * (0.58f * alpha));
            Box(tail2.X, tail2.Y, 2f, 2f, WarpDeep * (0.82f * alpha));
            Box(tail1.X, tail1.Y, 6f, 6f, VoidOutline * (0.76f * alpha));
            Box(tail1.X, tail1.Y, 2f, 2f, WarpMid * (0.90f * alpha));

            // Shard body: mix of obsidian armor chips, gold fangs, and violet warp splinters
            int kind = i % 3;
            float w = kind == 0 ? 6f : 4f;
            float h = kind == 2 ? 6f : 4f;
            Box(pos.X, pos.Y, w + 4f, h + 4f, VoidOutline * alpha);

            if (kind == 0)
            {
                Box(pos.X, pos.Y, w, h, ObsidianDark * alpha);
                Box(pos.X + pullDir.X * 1.5f, pos.Y + pullDir.Y * 1.5f, 2f, 2f, GoldMid * alpha);
            }
            else if (kind == 1)
            {
                Box(pos.X, pos.Y, w, h, GoldShadow * alpha);
                Box(pos.X + pullDir.X * 1f, pos.Y + pullDir.Y * 1f, 2f, 2f, goldHot * alpha);
            }
            else
            {
                Box(pos.X, pos.Y, w, h, WarpMid * alpha);
                Box(pos.X + pullDir.X * 1f, pos.Y + pullDir.Y * 1f, 2f, 2f, warpHot * alpha);
            }
        }
    }

    // =========================================================================
    // 2. DoctrineBladeProj (BlackLegion): Converging Obsidian Daemon Talons
    //    Age 1..12:  Fierce inward claw clamp converging onto the rift mouth
    //    Age 13..26: Tearing through the rift with jagged amethyst-gold claw wakes
    //    Age 27..42: Fracturing into cooling obsidian-gold embers
    // =========================================================================
    internal static void DrawObsidianTalon(Projectile proj, int rank, int slot)
    {
        if (Main.dedServ || proj == null || !proj.active) return;

        int age = Math.Max(1, (int)proj.localAI[0]);
        int timeLeft = Math.Clamp(proj.timeLeft, 1, 42);
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        Vector2 center = proj.Center;
        Vector2 dir = proj.velocity.SafeNormalize(proj.rotation.ToRotationVector2());
        Vector2 perp = new(-dir.Y, dir.X);
        float curveSign = (slot & 1) == 0 ? 1f : -1f;

        float appear = MathHelper.Clamp(age / 3f, 0.45f, 1f);
        float fade = timeLeft < 14 ? MathHelper.Clamp(timeLeft / 14f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        bool converging = age <= 12;
        float sizeMul = (rank >= 3 ? 1.08f : 1.0f) * appear * MathHelper.Lerp(0.60f, 1f, fade);

        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;
        Color warpHot = reduced ? WarpBright : WarpCore;

        // 1. Curved stepped claw-rend wake (replaces straight blurred laser lines!)
        DrawTalonWake(proj, dir, perp, curveSign, converging, fade, reduced, flash, goldHot, warpHot);

        // 2. Sculpted 6-point curved obsidian-gold daemon claw silhouette (continuous stepped bars, zero gaps!)
        Span<Vector2> spine = stackalloc Vector2[6];
        Span<float> segThick = stackalloc float[5];

        spine[0] = center - dir * (18f * sizeMul) - perp * (curveSign * 5f * sizeMul); // armored knuckle heel
        spine[1] = center - dir * (9f * sizeMul) + perp * (curveSign * 2f * sizeMul);  // thick claw belly
        spine[2] = center + dir * (1f * sizeMul) + perp * (curveSign * 6f * sizeMul);  // arched mid-talon
        spine[3] = center + dir * (11f * sizeMul) + perp * (curveSign * 5f * sizeMul); // upper hook
        spine[4] = center + dir * (19f * sizeMul) + perp * (curveSign * 1f * sizeMul); // tapering fang
        spine[5] = center + dir * (25f * sizeMul) - perp * (curveSign * 5f * sizeMul); // hooked razor claw tip

        segThick[0] = SnapEven(10f * sizeMul);
        segThick[1] = SnapEven(8f * sizeMul);
        segThick[2] = SnapEven(6f * sizeMul);
        segThick[3] = SnapEven(4f * sizeMul);
        segThick[4] = 2f;

        // Two dorsal chaos serration spurs on the outer convex curve
        Vector2 barb1Tip = spine[1] + perp * (curveSign * 8f * sizeMul) - dir * (4f * sizeMul);
        Vector2 barb2Tip = spine[2] + perp * (curveSign * 7f * sizeMul) - dir * (3f * sizeMul);

        // Painter's order: 0 = Outline, 1 = Obsidian body, 2 = Burnished Gold trim, 3 = Hot edge & concave warp glint
        for (int pass = 0; pass < 4; pass++)
        {
            if (pass == 0)
            {
                for (int i = 0; i < 5; i++)
                    PlotSteppedBar(spine[i], spine[i + 1], segThick[i], 2f, VoidOutline * fade);
                PlotSteppedBar(spine[1], barb1Tip, 4f, 2f, VoidOutline * fade);
                PlotSteppedBar(spine[2], barb2Tip, 2f, 2f, VoidOutline * fade);
            }
            else if (pass == 1)
            {
                for (int i = 0; i < 5; i++)
                    PlotSteppedBar(spine[i], spine[i + 1], segThick[i], 0f, (i <= 2 ? ObsidianDark : ObsidianMid) * fade);
                PlotSteppedBar(spine[1], barb1Tip, 4f, 0f, ObsidianDark * fade);
                PlotSteppedBar(spine[2], barb2Tip, 2f, 0f, ObsidianMid * fade);
            }
            else if (pass == 2)
            {
                // Gilded chaos collar at knuckle + gold serrated dorsal ridge + razor claw blade
                Box(spine[0].X, spine[0].Y, MathF.Max(4f, segThick[0] - 2f), MathF.Max(4f, segThick[0] - 2f), GoldShadow * fade);
                Box(spine[0].X + dir.X * 2f, spine[0].Y + dir.Y * 2f, 4f, 4f, GoldMid * fade);

                Vector2 dorsalShift = perp * (curveSign * 2f);
                for (int i = 1; i < 5; i++)
                {
                    float gThick = i <= 2 ? 4f : 2f;
                    PlotSteppedBar(spine[i] + dorsalShift, spine[i + 1] + (i < 4 ? dorsalShift : Vector2.Zero),
                        gThick, 0f, (i == 1 ? GoldShadow : GoldMid) * fade);
                }
                PlotSteppedBar(spine[1], barb1Tip, 2f, 0f, GoldMid * fade);
                Box(barb2Tip.X, barb2Tip.Y, 2f, 2f, goldHot * fade);
            }
            else
            {
                // Razor bright gold tip + violet warp cutting edge along the inner concave face
                PlotSteppedBar(spine[4], spine[5], 2f, 0f, goldHot * fade);
                Color edgeCol = (converging ? warpHot : WarpBright) * (fade * (0.74f + 0.26f * flash));
                Vector2 innerShift = -perp * (curveSign * 3f);
                PlotSteppedBar(spine[1] + innerShift, spine[3] + innerShift, 2f, 0f, edgeCol);
            }
        }

        // Crisp trailing spark chip off the talon heel (deterministic)
        if (!reduced && fade > 0.35f)
        {
            float drift = (age % 5) * 3f;
            Vector2 sp = spine[0] - dir * (6f + drift) + perp * (curveSign * 4f);
            Box(sp.X, sp.Y, 6f, 6f, VoidOutline * (0.75f * fade));
            Box(sp.X, sp.Y, 2f, 2f, (age & 1) == 0 ? goldHot * fade : WarpBright * fade);
        }
    }

    private static void DrawTalonWake(
        Projectile proj, Vector2 dir, Vector2 perp, float curveSign,
        bool converging, float fade, bool reduced, float flash, Color goldHot, Color warpHot)
    {
        int maxHist = Math.Min(proj.oldPos.Length, reduced ? 5 : 8);
        Span<Vector2> pts = stackalloc Vector2[9];
        int count = 0;
        pts[count++] = proj.Center - dir * 8f;

        for (int i = 0; i < maxHist; i++)
        {
            if (proj.oldPos[i] == Vector2.Zero) break;
            float frac = (i + 1) / (float)(maxHist + 1);
            // Subtle claw-sweep arc so the wake reads as a violent curved rend, not a laser!
            float arcOff = curveSign * MathF.Sin(frac * MathHelper.Pi) * 7f;
            pts[count++] = proj.oldPos[i] + proj.Size * 0.5f + perp * arcOff;
        }
        if (count < 2) return;

        float wakeIntensity = (converging ? 0.96f : 0.84f) * fade;

        // Pass 1: Unified dark ink wake silhouette
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            if (i >= count - 3 && (i & 1) == 1) continue; // break tail into crisp slash strokes
            float thick = MathF.Max(2f, SnapEven(8f * frac));
            PlotSteppedBar(pts[i], pts[i + 1], thick, 2f, VoidOutline * (wakeIntensity * 0.82f));
        }

        // Pass 2: Stepped deep-to-bright amethyst warp slash ribbon
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            if (i >= count - 3 && (i & 1) == 1) continue;
            float thick = MathF.Max(2f, SnapEven(8f * frac));
            Color bodyCol = i < 2 ? WarpMid : WarpDeep;
            PlotSteppedBar(pts[i], pts[i + 1], thick, 0f, bodyCol * (wakeIntensity * (0.72f + 0.28f * flash)));
        }

        // Pass 3: Razor gold/violet inner slash thread along leading half
        int leadSegs = Math.Min(count - 1, converging ? 4 : 3);
        for (int i = 0; i < leadSegs; i++)
        {
            float frac = 1f - i / (float)Math.Max(1, leadSegs);
            Color coreCol = i == 0 ? goldHot : warpHot;
            PlotSteppedBar(pts[i], pts[i + 1], 2f, 0f, coreCol * (wakeIntensity * frac));
        }
    }

    // =========================================================================
    // 3. DoctrineShockwaveProj (BlackLegion): Abyssal Collapse Burst (22 ticks)
    //    Beat A (age 1..4):   Compact high-contrast singularity flash & chaos star ignition
    //    Beat B (age 5..14):  Broken serrated black-gold rupture plates + 8-pointed chaos
    //                         fangs + hollow center (monsters remain fully visible!)
    //    Beat C (age 15..22): Fractured tooth-chips, flying obsidian shards & sealing scar
    // =========================================================================
    internal static void DrawCollapseBurst(Projectile proj, float currentRadius, float maxRadius, int duration, int rank)
    {
        if (Main.dedServ || proj == null || !proj.active) return;

        int age = Math.Max(1, (int)proj.localAI[0]);
        float progress = MathHelper.Clamp(age / Math.Max(1f, (float)duration), 0f, 1f);
        float fade = MathHelper.Clamp(1f - MathF.Pow(progress, 1.48f), 0f, 1f);
        if (fade <= 0.03f) return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        int seed = proj.identity * 67 + 29;
        Vector2 center = proj.Center;
        float baseRot = MathHelper.PiOver4 * 0.5f + HashSigned(seed) * 0.16f;

        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;
        Color warpHot = reduced ? WarpBright : WarpCore;

        // 1. Central residual sealing diagonal scar (age 5..18) — thin & translucent so enemy stays clear
        if (age >= 5 && age <= 18)
        {
            float scarFade = 1f - (age - 5f) / 14f;
            Vector2 sAxis = MathHelper.PiOver4.ToRotationVector2() * MathHelper.Lerp(34f, 10f, 1f - scarFade);
            PlotSteppedBar(center - sAxis, center + sAxis, 4f, 2f, VoidOutline * (0.52f * scarFade));
            PlotSteppedBar(center - sAxis, center + sAxis, 2f, 0f, WarpMid * (0.72f * scarFade * flash));
        }

        // 2. 8-Pointed Chaos Star Rending Spikes (continuous stepped blades, hollow center!)
        if (age <= 16)
        {
            DrawChaosStarSpikes(center, currentRadius, progress, baseRot, seed, reduced, flash, goldHot, warpHot);
        }

        // 3. Broken Serrated Black-Gold Abyssal Rupture Plates along exact CurrentRadius
        if (age >= 2)
        {
            DrawSerratedRupturePlates(center, currentRadius, progress, fade, baseRot, seed, flash, goldHot, warpHot);
        }

        // 4. Compact Singularity Ignition Knot (age 1..4 only — punchy snap, zero fullscreen flash)
        if (age <= 4)
        {
            float kFade = 1f - (age - 1f) / 4f;
            float sz = SnapEven(MathHelper.Lerp(22f, 10f, (age - 1f) / 3f));
            Box(center.X, center.Y, sz + 6f, sz + 6f, VoidOutline * kFade);
            Box(center.X, center.Y, sz + 2f, sz + 2f, GoldMid * kFade);
            Box(center.X, center.Y, MathF.Max(6f, sz - 4f), MathF.Max(6f, sz - 4f), VoidAbyss * kFade);
            Box(center.X, center.Y, MathF.Max(4f, sz * 0.42f), MathF.Max(4f, sz * 0.42f), warpHot * kFade);
        }

        // 5. Outward-flung obsidian/gold debris shards & perimeter warp cracks
        DrawBurstDebrisAndCracks(center, currentRadius, maxRadius, age, progress, fade, baseRot, seed, reduced, flash, goldHot, warpHot);
    }

    private static void DrawChaosStarSpikes(
        Vector2 center, float r, float progress, float baseRot,
        int seed, bool reduced, float flash, Color goldHot, Color warpHot)
    {
        float spikeAlpha = MathHelper.Clamp(1f - progress * 1.25f, 0f, 1f);
        if (spikeAlpha <= 0.04f) return;

        // Hollow out center fast so monsters standing at center remain completely crisp
        float innerFrac = MathHelper.Lerp(0.18f, 0.72f, MathF.Pow(progress, 0.78f));

        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 0; i < 8; i++)
            {
                bool primary = (i & 1) == 0;
                if (reduced && !primary && progress > 0.45f) continue;

                float ang = baseRot + i * MathHelper.PiOver4 + HashSigned(seed + i * 19) * 0.08f;
                Vector2 dir = ang.ToRotationVector2();
                float r0 = r * innerFrac;
                float r1 = r * (primary ? 0.96f : 0.78f);
                if (r1 - r0 < 8f) continue;

                Vector2 p0 = center + dir * r0;
                Vector2 pMid = center + dir * MathHelper.Lerp(r0, r1, 0.56f);
                Vector2 pTip = center + dir * r1;

                float wRoot = SnapEven((primary ? 10f : 6f) * (1f - progress * 0.35f));
                float wMid = SnapEven((primary ? 6f : 4f) * (1f - progress * 0.35f));

                if (pass == 0)
                {
                    PlotSteppedBar(p0, pMid, wRoot, 2f, VoidOutline * spikeAlpha);
                    PlotSteppedBar(pMid, pTip, wMid, 2f, VoidOutline * spikeAlpha);
                }
                else if (pass == 1)
                {
                    Color body = primary ? ObsidianDark : WarpDeep;
                    PlotSteppedBar(p0, pMid, wRoot, 0f, body * spikeAlpha);
                    PlotSteppedBar(pMid, pTip, wMid, 0f, (primary ? ObsidianMid : WarpMid) * spikeAlpha);
                }
                else
                {
                    float trimAlpha = spikeAlpha * (primary ? 1f : (0.72f + 0.28f * flash));
                    PlotSteppedBar(p0, pMid, MathF.Max(2f, wRoot - 4f), 0f, (primary ? GoldMid : WarpMid) * trimAlpha);
                    PlotSteppedBar(pMid, pTip, 2f, 0f, (primary ? goldHot : warpHot) * trimAlpha);
                }
            }
        }
    }

    private static void DrawSerratedRupturePlates(
        Vector2 center, float r, float progress, float fade, float baseRot,
        int seed, float flash, Color goldHot, Color warpHot)
    {
        // 8 fractured, jagged black-gold blast plates orbiting the exact shockwave radius (NEVER a smooth circle!)
        const int plateCount = 8;
        float arcSpan = MathHelper.Lerp(0.56f, 0.26f, progress);
        float baseThick = MathHelper.Lerp(10f, 4f, progress);
        Span<Vector2> pts = stackalloc Vector2[5];

        for (int pIdx = 0; pIdx < plateCount; pIdx++)
        {
            if (progress > 0.72f && (pIdx & 1) == 1) continue; // shatter into fewer outer fragments late
            int pSeed = seed + pIdx * 43;
            float midAng = baseRot + pIdx * (MathHelper.TwoPi / plateCount) + HashSigned(pSeed) * 0.10f;
            float rOff = HashSigned(pSeed + 7) * 5f;
            float plateR = MathF.Max(14f, r + rOff);

            for (int k = 0; k < 5; k++)
            {
                float u = (k / 4f) - 0.5f; // -0.5 .. +0.5
                float th = midAng + u * arcSpan;
                pts[k] = center + th.ToRotationVector2() * plateR;
            }

            // Two outward jagged blast teeth welded cleanly to each armor-plate arc
            Vector2 fangDir1 = (midAng - arcSpan * 0.22f).ToRotationVector2();
            Vector2 fangDir2 = (midAng + arcSpan * 0.22f).ToRotationVector2();
            float fangLen = MathHelper.Lerp(14f, 6f, progress);
            Vector2 fangRoot1 = center + fangDir1 * plateR;
            Vector2 fangTip1 = center + fangDir1 * (plateR + fangLen);
            Vector2 fangRoot2 = center + fangDir2 * plateR;
            Vector2 fangTip2 = center + fangDir2 * (plateR + fangLen * 0.85f);

            // Inner purple warp plasma lip trailing just inside the obsidian-gold shell
            Vector2 innerA = center + (midAng - arcSpan * 0.36f).ToRotationVector2() * MathF.Max(8f, plateR - 8f);
            Vector2 innerB = center + (midAng + arcSpan * 0.36f).ToRotationVector2() * MathF.Max(8f, plateR - 8f);

            // Pass 1: Heavy dark outline
            for (int k = 0; k < 4; k++)
            {
                float tW = (k == 0 || k == 3) ? MathF.Max(4f, baseThick - 2f) : baseThick;
                PlotSteppedBar(pts[k], pts[k + 1], tW, 2f, VoidOutline * fade);
            }
            PlotSteppedBar(fangRoot1, fangTip1, 4f, 2f, VoidOutline * fade);
            PlotSteppedBar(fangRoot2, fangTip2, 4f, 2f, VoidOutline * fade);

            // Pass 2: Inner amethyst plasma lip + armored obsidian blast plate
            PlotSteppedBar(innerA, innerB, 4f, 0f, WarpDeep * (fade * 0.78f * flash));
            PlotSteppedBar(innerA, innerB, 2f, 0f, (progress < 0.45f ? warpHot : WarpMid) * (fade * 0.85f * flash));

            for (int k = 0; k < 4; k++)
            {
                float tW = (k == 0 || k == 3) ? MathF.Max(4f, baseThick - 2f) : baseThick;
                PlotSteppedBar(pts[k], pts[k + 1], tW, 0f, ObsidianDark * fade);
            }
            PlotSteppedBar(fangRoot1, fangTip1, 4f, 0f, ObsidianMid * fade);
            PlotSteppedBar(fangRoot2, fangTip2, 4f, 0f, ObsidianDark * fade);

            // Pass 3: Burnished Chaos-Gold serrated outer crest + razor tooth tips
            for (int k = 0; k < 4; k++)
            {
                Vector2 outN = ((pts[k] + pts[k + 1]) * 0.5f - center).SafeNormalize(Vector2.UnitX);
                PlotSteppedBar(pts[k] + outN * 2f, pts[k + 1] + outN * 2f, MathF.Max(2f, baseThick * 0.42f), 0f, GoldMid * fade);
            }
            PlotSteppedBar(fangRoot1, fangTip1, 2f, 0f, GoldMid * fade);
            Box(fangTip1.X, fangTip1.Y, 2f, 2f, goldHot * fade);
            PlotSteppedBar(fangRoot2, fangTip2, 2f, 0f, GoldMid * fade);
            Box(fangTip2.X, fangTip2.Y, 2f, 2f, goldHot * fade);
        }
    }

    private static void DrawBurstDebrisAndCracks(
        Vector2 center, float r, float maxRadius, int age, float progress, float fade,
        float baseRot, int seed, bool reduced, float flash, Color goldHot, Color warpHot)
    {
        // Outward-blasting obsidian armor chips, gold tooth splinters & violet warp sparks
        int debrisCount = reduced ? 8 : 14;
        for (int i = 0; i < debrisCount; i++)
        {
            int dSeed = seed + i * 53 + 11;
            float ang = MathHelper.TwoPi * i / debrisCount + HashSigned(dSeed) * 0.28f;
            float dist = r * (0.76f + Hash01(dSeed + 9) * 0.30f) + progress * 14f;
            if (dist > maxRadius * 1.12f) continue;

            Vector2 dir = ang.ToRotationVector2();
            Vector2 p = center + dir * dist;
            int kind = i % 3;
            float sz = progress > 0.72f ? 2f : (kind == 0 ? 6f : 4f);

            Box(p.X, p.Y, sz + 4f, sz + 4f, VoidOutline * fade);
            if (kind == 0)
            {
                Box(p.X, p.Y, sz, sz, ObsidianDark * fade);
                Box(p.X - dir.X * 1f, p.Y - dir.Y * 1f, 2f, 2f, GoldMid * fade);
            }
            else if (kind == 1)
            {
                Box(p.X, p.Y, sz, sz, GoldMid * fade);
                Box(p.X, p.Y, 2f, 2f, goldHot * fade);
            }
            else
            {
                Box(p.X, p.Y, sz, sz, WarpMid * (fade * (0.70f + 0.30f * flash)));
                Box(p.X, p.Y, 2f, 2f, warpHot * (fade * flash));
            }
        }

        // Crisp stepped violet warp-cracks snapping along the blast perimeter during peak rupture (age 4..13)
        if (age >= 4 && age <= 13)
        {
            float crackAlpha = MathHelper.Clamp(1f - (age - 4f) / 10f, 0f, 1f) * (0.65f + 0.35f * flash);
            int cracks = reduced ? 2 : 4;
            int qStep = age / 3;

            for (int c = 0; c < cracks; c++)
            {
                float a0 = baseRot + c * (MathHelper.TwoPi / cracks) + 0.32f;
                float a1 = a0 + 0.44f;
                Vector2 p0 = center + a0.ToRotationVector2() * (r * 0.86f);
                Vector2 p2 = center + a1.ToRotationVector2() * (r * 0.86f);
                Vector2 midDir = ((a0 + a1) * 0.5f).ToRotationVector2();
                float zig = HashSigned(seed + c * 29 + qStep * 13) * 14f;
                Vector2 p1 = center + midDir * (r * 0.86f + zig);

                PlotSteppedBar(p0, p1, 2f, 2f, VoidOutline * (crackAlpha * 0.8f));
                PlotSteppedBar(p1, p2, 2f, 2f, VoidOutline * (crackAlpha * 0.8f));
                PlotSteppedBar(p0, p1, 2f, 0f, warpHot * crackAlpha);
                PlotSteppedBar(p1, p2, 2f, 0f, WarpBright * crackAlpha);
            }
        }
    }

    // =========================================================================
    // Low-Level Strict 2x2 Grid Primitives (Zero Rotation, Zero Heap Allocation)
    // =========================================================================
    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    private static void RawRectWorld(float leftX, float topY, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0) return;
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            new Vector2(leftX - Main.screenPosition.X, topY - Main.screenPosition.Y),
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            Vector2.Zero,
            new Vector2(w, h),
            SpriteEffects.None
        );
    }

    private static void Box(float cx, float cy, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0) return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        float x = Snap2(cx - sw * 0.5f);
        float y = Snap2(cy - sh * 0.5f);
        RawRectWorld(x, y, sw, sh, color);
    }

    // Draws a true 2x2 stair-stepped coarse-pixel stroke between two world points (no rotated rects!)
    private static void PlotSteppedBar(Vector2 a, Vector2 b, float thick, float pad, Color color)
    {
        if (color.A == 0 || thick <= 0f) return;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float size = SnapEven(thick) + pad * 2f;

        if (dist < 2f)
        {
            Box(a.X, a.Y, size, size, color);
            return;
        }

        // Step at ~half the brush thickness (min 3px) so adjacent 2x2 blocks overlap cleanly with crisp stair-steps
        float stepLen = MathF.Max(3f, SnapEven(thick) * 0.60f);
        int steps = Math.Clamp((int)MathF.Ceiling(dist / stepLen), 1, 20);

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Box(a.X + dx * t, a.Y + dy * t, size, size, color);
        }
    }

    private static float HashSigned(int x)
    {
        unchecked
        {
            uint h = (uint)x;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return ((h & 0xFFFFu) / 32767.5f) - 1f;
        }
    }

    private static float Hash01(int x) => (HashSigned(x) + 1f) * 0.5f;
}
