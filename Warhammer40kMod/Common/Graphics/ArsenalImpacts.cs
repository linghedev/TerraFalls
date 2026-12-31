using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Graphics;

/// <summary>
/// Client-only 2x2 coarse-pixel impact renderers for Bolter MassDetonation and Thunder Hammer ThunderImpact.
/// Uses strict 2x2 grid snapping, dark outer silhouettes, 3-tier shading, zero per-frame heap allocations,
/// and BattleEffects.Reduced compliance.
/// </summary>
internal static class ArsenalImpacts
{
    // --- Bolter / Kraken Palette (3-tier fire + dark ink + ash + sheared steel) ---
    private static readonly Color FireOutline = new(24, 14, 18);
    private static readonly Color StdDark = new(148, 42, 18);
    private static readonly Color StdMid = new(228, 114, 32);
    private static readonly Color StdHot = new(255, 224, 138);

    private static readonly Color KrakenDark = new(156, 36, 20);
    private static readonly Color KrakenMid = new(240, 126, 34);
    private static readonly Color KrakenHot = new(255, 240, 174);
    private static readonly Color KrakenCore = new(255, 252, 230);

    private static readonly Color SmokeOutline = new(22, 18, 24);
    private static readonly Color SmokeDark = new(48, 42, 48);
    private static readonly Color SmokeMid = new(84, 76, 82);

    private static readonly Color SteelDark = new(38, 42, 54);
    private static readonly Color SteelBright = new(216, 228, 240);
    private static readonly Color SteelHot = new(255, 224, 116);

    // --- Thunder Hammer Palette (3-tier cyan-white thunder + cold stone rubble + dark navy ink) ---
    private static readonly Color ThunderOutline = new(14, 22, 50);
    private static readonly Color ThunderDark = new(28, 78, 176);
    private static readonly Color ThunderMid = new(64, 188, 252);
    private static readonly Color ThunderCore = new(226, 252, 255);
    private static readonly Color ThunderGold = new(255, 238, 172);

    private static readonly Color StoneOutline = new(24, 20, 26);
    private static readonly Color StoneDark = new(70, 68, 80);
    private static readonly Color StoneMid = new(122, 124, 138);
    private static readonly Color StoneRimLit = new(188, 232, 248);
    private static readonly Color StoneRimCool = new(166, 166, 176);
    private static readonly Color DustOutline = new(32, 28, 34);
    private static readonly Color DustMid = new(86, 80, 78);

    // Asymmetric Kraken torn-petal layout (angle offset from entry axis, length scale, base width, bend)
    private readonly struct PetalSpec
    {
        public readonly float AngleOffset;
        public readonly float LengthScale;
        public readonly float BaseWidth;
        public readonly float Bend;

        public PetalSpec(float angleOffset, float lengthScale, float baseWidth, float bend)
        {
            AngleOffset = angleOffset;
            LengthScale = lengthScale;
            BaseWidth = baseWidth;
            Bend = bend;
        }
    }

    // Intentionally asymmetric: heavier exit blowthrough along impact axis + jagged flank tears + short rear vent
    private static readonly PetalSpec[] KrakenPetals =
    {
        new(-0.24f, 1.04f, 14f, -6f),
        new(0.36f,  0.96f, 12f,  7f),
        new(1.26f,  0.80f, 10f,  5f),
        new(-1.38f, 0.86f, 12f, -5f),
        new(2.42f,  0.68f, 10f, -4f),
        new(-2.58f, 0.62f,  8f,  4f),
    };

    // Compact punchy 5-ray copper-orange starburst for standard bolts
    private static readonly PetalSpec[] StandardRays =
    {
        new(0.08f,  1.02f, 8f, -2f),
        new(-0.95f, 0.78f, 6f,  2f),
        new(1.18f,  0.84f, 6f, -2f),
        new(2.68f,  0.72f, 6f,  2f),
        new(-2.12f, 0.58f, 4f, -2f),
    };

    // =========================================================================
    // 1. Bolter MassDetonation (Standard Bolt Starburst & Kraken Implosion)
    // =========================================================================
    internal static void DrawBoltDetonation(
        Vector2 center,
        Vector2 axis,
        int timeLeft,
        float blastRadius,
        bool isKraken,
        int whoAmI)
    {
        if (Main.dedServ || timeLeft <= 0) return;

        bool reduced = BattleEffects.Reduced;
        Vector2 dir = axis.SafeNormalize(Vector2.UnitX);
        float baseAngle = dir.ToRotation();
        int seed = whoAmI * 73 + (isKraken ? 31 : 11);

        if (timeLeft > 6)
        {
            if (isKraken)
                DrawKrakenConvergence(center, baseAngle, timeLeft, seed, reduced);
            else
                DrawStandardFusePin(center, baseAngle, timeLeft, reduced);
            return;
        }

        if (isKraken)
            DrawKrakenImplosionBurst(center, baseAngle, timeLeft, blastRadius, seed, reduced);
        else
            DrawStandardStarburst(center, baseAngle, timeLeft, blastRadius, seed, reduced);
    }

    private static void DrawStandardFusePin(Vector2 center, float baseAngle, int timeLeft, bool reduced)
    {
        // Minimal crisp embedded copper-orange pin (zero wireframe rings during rapid full-auto fire)
        bool armed = timeLeft <= 8;
        float size = armed ? 6f : 4f;
        Color core = armed ? (reduced ? StdMid : StdHot) : StdMid;

        Box(center.X, center.Y, size + 4f, size + 4f, FireOutline);
        Box(center.X, center.Y, size, size, StdDark);
        Box(center.X, center.Y, armed ? 4f : 2f, armed ? 4f : 2f, core);

        if (timeLeft <= 9)
        {
            float pinch = timeLeft == 9 ? 10f : timeLeft == 8 ? 8f : 6f;
            Vector2 v = baseAngle.ToRotationVector2();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 p = center + v * (s * pinch);
                Box(p.X, p.Y, 6f, 6f, FireOutline * 0.85f);
                Box(p.X, p.Y, 2f, 2f, StdMid);
            }
        }
    }

    private static void DrawStandardStarburst(
        Vector2 center,
        float baseAngle,
        int timeLeft,
        float blastRadius,
        int seed,
        bool reduced)
    {
        // timeLeft: 6 (ignition snap) -> 5 (peak starburst) -> 4..3 (detach + soot) -> 2..1 (cooling embers)
        float maxReach = MathF.Min(44f, blastRadius * 0.72f);
        float alpha = timeLeft >= 3 ? 1f : timeLeft * 0.45f;
        float angleJitter = HashSigned(seed) * 0.28f;

        Color outlineCol = FireOutline * alpha;
        Color darkCol = StdDark * alpha;
        Color midCol = StdMid * alpha;
        Color hotCol = (reduced ? Color.Lerp(StdMid, StdHot, 0.45f) : StdHot) * alpha;

        if (timeLeft <= 2)
        {
            // Residual soot & cooling copper embers
            for (int i = 0; i < 3; i++)
            {
                float ang = baseAngle + angleJitter + i * 2.15f + HashSigned(seed + i * 17) * 0.35f;
                float dist = (14f + i * 9f) + (3 - timeLeft) * 4f;
                Vector2 p = center + ang.ToRotationVector2() * dist + new Vector2(0f, -(3 - timeLeft) * 2f);
                float sz = timeLeft == 2 ? 4f : 2f;
                Box(p.X, p.Y, sz + 4f, sz + 4f, SmokeOutline * (alpha * 0.85f));
                Box(p.X, p.Y, sz, sz, i == 0 ? StdDark * alpha : SmokeDark * alpha);
            }
            return;
        }

        // Progress across ticks 6, 5, 4, 3
        float expand = timeLeft == 6 ? 0.58f : timeLeft == 5 ? 0.96f : timeLeft == 4 ? 1.06f : 1.12f;
        float innerFrac = timeLeft >= 5 ? 0.14f : timeLeft == 4 ? 0.48f : 0.68f;
        float widthMul = timeLeft == 6 ? 0.92f : timeLeft == 5 ? 1.0f : timeLeft == 4 ? 0.72f : 0.50f;

        // Pass 1: Unified dark silhouette outline
        if (timeLeft >= 5)
        {
            float cSize = timeLeft == 6 ? 12f : 10f;
            Box(center.X, center.Y, cSize + 4f, cSize + 4f, outlineCol);
        }
        else
        {
            // Small dark soot puffs in the hollowed core
            DrawSootCluster(center, seed + 5, 1.0f - (timeLeft - 3) * 0.35f, 0.68f, alpha, pass: 0);
        }

        for (int i = 0; i < StandardRays.Length; i++)
        {
            ref readonly PetalSpec ray = ref StandardRays[i];
            float ang = baseAngle + angleJitter + ray.AngleOffset + HashSigned(seed + i * 19) * 0.16f;
            float r1 = maxReach * ray.LengthScale * expand;
            float r0 = r1 * innerFrac;
            DrawPetalPass(center, ang, r0, r1, ray.BaseWidth * widthMul, ray.Bend, 4f, outlineCol, pass: 0);
        }

        // Pass 2: Soot body + Tier 1 deep rust-bronze base
        if (timeLeft <= 4)
            DrawSootCluster(center, seed + 5, 1.0f - (timeLeft - 3) * 0.35f, 0.68f, alpha, pass: 1);

        if (timeLeft >= 5)
        {
            float cSize = timeLeft == 6 ? 12f : 10f;
            Box(center.X, center.Y, cSize, cSize, darkCol);
        }

        for (int i = 0; i < StandardRays.Length; i++)
        {
            ref readonly PetalSpec ray = ref StandardRays[i];
            float ang = baseAngle + angleJitter + ray.AngleOffset + HashSigned(seed + i * 19) * 0.16f;
            float r1 = maxReach * ray.LengthScale * expand;
            float r0 = r1 * innerFrac;
            DrawPetalPass(center, ang, r0, r1, ray.BaseWidth * widthMul, ray.Bend, 0f, darkCol, pass: 1);
        }

        // Pass 3: Tier 2 rich copper-orange volume
        if (timeLeft >= 5)
        {
            float cSize = timeLeft == 6 ? 8f : 6f;
            Box(center.X, center.Y, cSize, cSize, midCol);
        }
        for (int i = 0; i < StandardRays.Length; i++)
        {
            ref readonly PetalSpec ray = ref StandardRays[i];
            float ang = baseAngle + angleJitter + ray.AngleOffset + HashSigned(seed + i * 19) * 0.16f;
            float r1 = maxReach * ray.LengthScale * expand;
            float r0 = r1 * innerFrac;
            DrawPetalPass(center, ang, r0, r1, ray.BaseWidth * widthMul, ray.Bend, 0f, midCol, pass: 2);
        }

        // Pass 4: Tier 3 warm gold-ivory core on peak ignition ticks + crisp flying sparks
        if (timeLeft >= 5)
        {
            float hotCore = timeLeft == 6 ? 6f : 4f;
            Box(center.X, center.Y, hotCore, hotCore, hotCol);
        }

        int sparkCount = 4;
        for (int i = 0; i < sparkCount; i++)
        {
            float ang = baseAngle + angleJitter + i * 1.55f + HashSigned(seed + i * 29) * 0.38f;
            float sDist = maxReach * (0.68f + (6 - timeLeft) * 0.16f + Hash01(seed + i * 41) * 0.22f);
            Vector2 sp = center + ang.ToRotationVector2() * sDist;
            Box(sp.X, sp.Y, 6f, 6f, outlineCol * 0.85f);
            Box(sp.X, sp.Y, 2f, 2f, i % 2 == 0 ? hotCol : midCol);
        }
    }

    private static void DrawKrakenConvergence(Vector2 center, float baseAngle, int timeLeft, int seed, bool reduced)
    {
        // Stage 1 (timeLeft 13..7): Physical inward implosion pinch — NO empty wireframe ring!
        float p = Math.Clamp((13 - timeLeft) / 6f, 0f, 1f); // 0 -> 1
        float easeIn = p * p;
        float outerR = MathHelper.Lerp(30f, 9f, easeIn);
        float innerR = MathHelper.Lerp(17f, 4f, easeIn);

        Color outlineCol = FireOutline * (0.72f + 0.28f * p);
        Color tailCol = KrakenDark * (0.75f + 0.25f * p);
        Color bodyCol = KrakenMid * (0.82f + 0.18f * p);
        Color tipCol = (reduced ? KrakenMid : KrakenHot) * (0.85f + 0.15f * p);

        // 4 asymmetric converging pull-streaks snapping into the embedded core
        Span<float> angles = stackalloc float[4];
        angles[0] = baseAngle - 0.35f + HashSigned(seed + 3) * 0.18f;
        angles[1] = baseAngle + 1.18f + HashSigned(seed + 7) * 0.20f;
        angles[2] = baseAngle + 2.72f + HashSigned(seed + 11) * 0.20f;
        angles[3] = baseAngle - 1.75f + HashSigned(seed + 15) * 0.18f;

        // Pass 1: Dark outline of inward shards + central armor-breach knot
        float knotSize = timeLeft <= 8 ? 8f : 6f;
        Box(center.X, center.Y, knotSize + 4f, knotSize + 4f, FireOutline);
        for (int i = 0; i < 4; i++)
        {
            Vector2 v = angles[i].ToRotationVector2();
            float rScale = 0.88f + 0.24f * Hash01(seed + i * 23);
            Vector2 pTip = center + v * (innerR * rScale);
            Vector2 pMid = center + v * ((innerR + outerR) * 0.5f * rScale);
            Vector2 pTail = center + v * (outerR * rScale);
            Box(pTail.X, pTail.Y, 6f, 6f, outlineCol * 0.75f);
            Box(pMid.X, pMid.Y, 8f, 8f, outlineCol);
            Box(pTip.X, pTip.Y, 8f, 8f, outlineCol);
        }

        // Pass 2 & 3: Inward shaded fill (darker outer tail -> bright hot inner tip showing inward suction)
        Box(center.X, center.Y, knotSize, knotSize, KrakenDark);
        for (int i = 0; i < 4; i++)
        {
            Vector2 v = angles[i].ToRotationVector2();
            float rScale = 0.88f + 0.24f * Hash01(seed + i * 23);
            Vector2 pTip = center + v * (innerR * rScale);
            Vector2 pMid = center + v * ((innerR + outerR) * 0.5f * rScale);
            Vector2 pTail = center + v * (outerR * rScale);
            Box(pTail.X, pTail.Y, 2f, 2f, tailCol);
            Box(pMid.X, pMid.Y, 4f, 4f, bodyCol);
            Box(pTip.X, pTip.Y, 4f, 4f, tipCol);
        }

        // Armed pinprick core brightening right before detonation
        if (timeLeft <= 8)
        {
            Box(center.X, center.Y, 4f, 4f, reduced ? KrakenHot : KrakenCore);
        }
        else
        {
            Box(center.X, center.Y, 2f, 2f, KrakenMid);
        }
    }

    private static void DrawKrakenImplosionBurst(
        Vector2 center,
        float baseAngle,
        int timeLeft,
        float blastRadius,
        int seed,
        bool reduced)
    {
        // Stage 2 (timeLeft 6): Ultra-brief gold-white hot core + initial outward tear
        // Stage 3 (timeLeft 5..3): Asymmetric torn fire petals + sheared steel shrapnel + dark soot/ash puffs
        // Stage 4 (timeLeft 2..1): Rising dark ash clouds & cooling cinders
        float maxReach = MathF.Min(68f, blastRadius * 0.90f);
        float angleJitter = HashSigned(seed + 2) * 0.22f;

        if (timeLeft <= 2)
        {
            DrawKrakenResidualAsh(center, baseAngle + angleJitter, timeLeft, maxReach, seed, reduced);
            return;
        }

        float fireAlpha = timeLeft >= 4 ? 1f : 0.90f;
        Color outlineCol = FireOutline * fireAlpha;
        Color darkCol = KrakenDark * fireAlpha;
        Color midCol = KrakenMid * fireAlpha;
        Color hotCol = (reduced ? Color.Lerp(KrakenMid, KrakenHot, 0.50f) : KrakenHot) * fireAlpha;
        Color coreCol = (reduced ? Color.Lerp(KrakenMid, KrakenHot, 0.68f) : KrakenCore) * fireAlpha;

        // Expansion & hollowing choreography across ticks 6, 5, 4, 3
        float expand = timeLeft == 6 ? 0.50f : timeLeft == 5 ? 0.84f : timeLeft == 4 ? 1.00f : 1.08f;
        float innerFrac = timeLeft == 6 ? 0.10f : timeLeft == 5 ? 0.24f : timeLeft == 4 ? 0.44f : 0.62f;
        float widthMul = timeLeft == 6 ? 0.90f : timeLeft == 5 ? 1.05f : timeLeft == 4 ? 0.88f : 0.64f;
        float smokeProg = (6 - timeLeft) / 3f; // 0 at tick 6 -> 1 at tick 3

        // --- PASS 1: Unified dark outer silhouette for smoke, core, and all torn fire petals ---
        if (timeLeft <= 5)
            DrawSootCluster(center, seed + 13, smokeProg, 1.0f, 0.96f, pass: 0);

        if (timeLeft >= 5)
        {
            float cW = timeLeft == 6 ? (reduced ? 14f : 18f) : (reduced ? 10f : 12f);
            float cH = cW - 2f;
            Box(center.X, center.Y, cW + 4f, cH + 4f, outlineCol);
            Box(center.X, center.Y, cH + 4f, cW + 4f, outlineCol);
        }

        for (int i = 0; i < KrakenPetals.Length; i++)
        {
            ref readonly PetalSpec petal = ref KrakenPetals[i];
            float ang = baseAngle + angleJitter + petal.AngleOffset + HashSigned(seed + i * 17) * 0.14f;
            float r1 = maxReach * petal.LengthScale * expand;
            float r0 = r1 * innerFrac;
            DrawPetalPass(center, ang, r0, r1, petal.BaseWidth * widthMul, petal.Bend, 4f, outlineCol, pass: 0);
        }

        // --- PASS 2: Dark ash smoke volume + Tier 1 deep crimson-bronze petal shadows ---
        if (timeLeft <= 5)
            DrawSootCluster(center, seed + 13, smokeProg, 1.0f, 0.96f, pass: 1);

        if (timeLeft >= 5)
        {
            float cW = timeLeft == 6 ? (reduced ? 14f : 18f) : (reduced ? 10f : 12f);
            float cH = cW - 2f;
            Box(center.X, center.Y, cW, cH, darkCol);
            Box(center.X, center.Y, cH, cW, darkCol);
        }

        for (int i = 0; i < KrakenPetals.Length; i++)
        {
            ref readonly PetalSpec petal = ref KrakenPetals[i];
            float ang = baseAngle + angleJitter + petal.AngleOffset + HashSigned(seed + i * 17) * 0.14f;
            float r1 = maxReach * petal.LengthScale * expand;
            float r0 = r1 * innerFrac;
            DrawPetalPass(center, ang, r0, r1, petal.BaseWidth * widthMul, petal.Bend, 0f, darkCol, pass: 1);
        }

        // --- PASS 3: Tier 2 molten copper-orange main flame petals ---
        if (timeLeft >= 5)
        {
            float cW = timeLeft == 6 ? (reduced ? 10f : 14f) : 8f;
            Box(center.X, center.Y, cW, cW - 2f, midCol);
            Box(center.X, center.Y, cW - 2f, cW, midCol);
        }

        for (int i = 0; i < KrakenPetals.Length; i++)
        {
            ref readonly PetalSpec petal = ref KrakenPetals[i];
            float ang = baseAngle + angleJitter + petal.AngleOffset + HashSigned(seed + i * 17) * 0.14f;
            float r1 = maxReach * petal.LengthScale * expand;
            float r0 = r1 * innerFrac;
            DrawPetalPass(center, ang, r0, r1, petal.BaseWidth * widthMul, petal.Bend, 0f, midCol, pass: 2);
        }

        // --- PASS 4: Tier 3 brief gold-white hot core & inner torn-petal throats ---
        if (timeLeft == 6)
        {
            float coreSz = reduced ? 6f : 10f;
            Box(center.X, center.Y, coreSz, MathF.Max(4f, coreSz - 2f), coreCol);
            Box(center.X, center.Y, MathF.Max(4f, coreSz - 2f), coreSz, coreCol);
        }
        else if (timeLeft == 5)
        {
            float coreSz = reduced ? 4f : 6f;
            Box(center.X, center.Y, coreSz, coreSz, coreCol);
        }

        if (timeLeft >= 4)
        {
            for (int i = 0; i < KrakenPetals.Length; i++)
            {
                ref readonly PetalSpec petal = ref KrakenPetals[i];
                float ang = baseAngle + angleJitter + petal.AngleOffset + HashSigned(seed + i * 17) * 0.14f;
                float r1 = maxReach * petal.LengthScale * expand;
                float r0 = r1 * innerFrac;
                DrawPetalPass(center, ang, r0, r1, petal.BaseWidth * widthMul, petal.Bend, 0f, hotCol, pass: 3);
            }
        }

        // --- PASS 5: Sheared steel shrapnel & sparks tearing past the flame petals ---
        DrawKrakenShrapnel(center, baseAngle + angleJitter, timeLeft, maxReach, seed, reduced);
    }

    private static void DrawKrakenShrapnel(
        Vector2 center,
        float baseAngle,
        int timeLeft,
        float maxReach,
        int seed,
        bool reduced)
    {
        int count = 7;
        float progress = (6 - timeLeft) / 4f; // 0 at tick 6 -> 0.75 at tick 3
        for (int i = 0; i < count; i++)
        {
            float ang = baseAngle + (i * 0.89f) + HashSigned(seed + i * 37) * 0.34f;
            Vector2 dir = ang.ToRotationVector2();
            float speedScale = 0.78f + 0.42f * Hash01(seed + i * 43);
            float dist = MathHelper.Lerp(16f, maxReach * 1.12f * speedScale, MathF.Pow(Math.Clamp(progress + 0.18f, 0f, 1f), 0.75f));
            Vector2 pos = center + dir * dist;

            // Sheared steel chip (horizontal or vertical 4x2 / 2x4 sliver + trailing 2x2 ember)
            bool wide = MathF.Abs(dir.X) >= MathF.Abs(dir.Y);
            float w = wide ? 4f : 2f;
            float h = wide ? 2f : 4f;
            Box(pos.X, pos.Y, w + 4f, h + 4f, SteelDark);
            Box(pos.X, pos.Y, w, h, (i % 2 == 0 && !reduced) ? SteelHot : SteelBright);

            // Trailing hot spark dot behind larger shards
            if (i < 4 && timeLeft >= 4)
            {
                Vector2 tail = pos - dir * 6f;
                Box(tail.X, tail.Y, 2f, 2f, KrakenMid);
            }
        }
    }

    private static void DrawKrakenResidualAsh(
        Vector2 center,
        float baseAngle,
        int timeLeft,
        float maxReach,
        int seed,
        bool reduced)
    {
        float alpha = timeLeft == 2 ? 0.88f : 0.52f;
        float rise = timeLeft == 2 ? -4f : -8f;
        Vector2 driftCenter = center + new Vector2(0f, rise);

        // Rising dark-outlined soot/ash clouds
        DrawSootCluster(driftCenter, seed + 13, 1.15f + (2 - timeLeft) * 0.25f, 0.92f, alpha, pass: 0);
        DrawSootCluster(driftCenter, seed + 13, 1.15f + (2 - timeLeft) * 0.25f, 0.92f, alpha, pass: 1);

        // Cooling burnt-crimson cinders & dying steel sparks at outer perimeter
        for (int i = 0; i < 5; i++)
        {
            float ang = baseAngle + i * 1.24f + HashSigned(seed + i * 29) * 0.35f;
            float dist = maxReach * (0.76f + 0.28f * Hash01(seed + i * 53)) + (3 - timeLeft) * 5f;
            Vector2 p = center + ang.ToRotationVector2() * dist + new Vector2(0f, rise * 0.5f);
            float sz = (timeLeft == 2 && i < 2) ? 4f : 2f;
            Box(p.X, p.Y, sz + 4f, sz + 4f, FireOutline * (alpha * 0.85f));
            Color col = i % 2 == 0 ? KrakenDark : (reduced ? SteelDark : StdMid);
            Box(p.X, p.Y, sz, sz, col * alpha);
        }
    }

    // Draws one torn flame petal as 3-4 stepped 2x2 pixel clusters with organic bend & ragged tip.
    // pass: 0 = dark outline (+pad), 1 = Tier 1 deep base, 2 = Tier 2 mid body, 3 = Tier 3 hot inner edge
    private static void DrawPetalPass(
        Vector2 center,
        float angle,
        float r0,
        float r1,
        float baseWidth,
        float bend,
        float pad,
        Color color,
        int pass)
    {
        if (r1 <= r0 + 2f || baseWidth < 2f || color.A == 0) return;

        Vector2 dir = angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float len = r1 - r0;

        // 4 stepped cluster positions along the curved torn tongue
        Vector2 p0 = center + dir * (r0 + len * 0.14f) + perp * (bend * 0.15f);
        Vector2 p1 = center + dir * (r0 + len * 0.46f) + perp * (bend * 0.55f);
        Vector2 p2 = center + dir * (r0 + len * 0.76f) + perp * (bend * 0.90f);
        Vector2 p3 = center + dir * (r1 + 2f) + perp * (bend * 1.15f);

        bool horiz = MathF.Abs(dir.X) >= MathF.Abs(dir.Y);
        float w0 = MathF.Max(4f, SnapEven(baseWidth));
        float h0 = MathF.Max(4f, SnapEven(baseWidth * 0.84f));
        float w1 = MathF.Max(4f, SnapEven(baseWidth * 0.76f));
        float h1 = MathF.Max(4f, SnapEven(baseWidth * 0.68f));
        float w2 = MathF.Max(4f, SnapEven(baseWidth * 0.52f));
        float h2 = MathF.Max(2f, SnapEven(baseWidth * 0.44f));

        if (!horiz)
        {
            (w0, h0) = (h0, w0);
            (w1, h1) = (h1, w1);
            (w2, h2) = (h2, w2);
        }

        if (pass == 0)
        {
            Box(p0.X, p0.Y, w0 + pad, h0 + pad, color);
            Box(p1.X, p1.Y, w1 + pad, h1 + pad, color);
            Box(p2.X, p2.Y, w2 + pad, h2 + pad, color);
            if (baseWidth >= 6f)
                Box(p3.X, p3.Y, (horiz ? 4f : 2f) + pad, (horiz ? 2f : 4f) + pad, color);
            return;
        }

        if (pass == 1)
        {
            Box(p0.X, p0.Y, w0, h0, color);
            Box(p1.X, p1.Y, w1, h1, color);
            Box(p2.X, p2.Y, w2, h2, color);
            if (baseWidth >= 6f)
                Box(p3.X, p3.Y, horiz ? 4f : 2f, horiz ? 2f : 4f, color);
            return;
        }

        if (pass == 2)
        {
            // Slightly shifted toward inner hot side so Tier 1 shadow peeks along the outer torn edge
            Vector2 shift = -dir * 2f;
            Box(p0.X + shift.X, p0.Y + shift.Y, MathF.Max(2f, w0 - 2f), MathF.Max(2f, h0 - 2f), color);
            Box(p1.X + shift.X, p1.Y + shift.Y, MathF.Max(2f, w1 - 2f), MathF.Max(2f, h1 - 2f), color);
            if (w2 >= 4f && h2 >= 4f)
                Box(p2.X, p2.Y, MathF.Max(2f, w2 - 2f), MathF.Max(2f, h2 - 2f), color);
            return;
        }

        // pass == 3: Hot bright inner throat on clusters 0 and 1
        if (baseWidth >= 8f)
        {
            Vector2 shift = -dir * 2f;
            Box(p0.X + shift.X, p0.Y + shift.Y, MathF.Max(2f, w0 - 6f), MathF.Max(2f, h0 - 6f), color);
            if (w1 >= 6f && h1 >= 6f)
                Box(p1.X + shift.X, p1.Y + shift.Y, MathF.Max(2f, w1 - 4f), MathF.Max(2f, h1 - 4f), color);
        }
    }

    // Draws 3-4 compact, dark-outlined Terraria charcoal smoke/ash puffs around the blown-out center.
    private static void DrawSootCluster(Vector2 center, int seed, float spread, float scale, float alpha, int pass)
    {
        int puffs = scale >= 0.9f ? 4 : 2;
        for (int i = 0; i < puffs; i++)
        {
            float ang = i * (MathHelper.TwoPi / puffs) + 0.55f + HashSigned(seed + i * 23) * 0.45f;
            float dist = (10f + 18f * spread) * (0.75f + 0.45f * Hash01(seed + i * 31)) * scale;
            Vector2 p = center + ang.ToRotationVector2() * dist + new Vector2(0f, -spread * 4f);
            float w = SnapEven((10f - i) * scale * (1.05f - 0.18f * spread));
            float h = SnapEven((8f - (i % 2) * 2f) * scale * (1.05f - 0.18f * spread));
            w = MathF.Max(4f, w);
            h = MathF.Max(4f, h);

            if (pass == 0)
            {
                Box(p.X, p.Y, w + 4f, h + 4f, SmokeOutline * (alpha * 0.92f));
            }
            else
            {
                Box(p.X, p.Y, w, h, SmokeDark * alpha);
                if (w >= 6f && h >= 6f)
                    Box(p.X - 2f, p.Y - 2f, w - 4f, h - 4f, SmokeMid * (alpha * 0.92f));
            }
        }
    }

    // =========================================================================
    // 2. Thunder Hammer ThunderImpact (Bilateral Splitting Lightning + Rubble)
    // =========================================================================
    internal static void DrawThunderImpact(
        Vector2 center,
        int timeLeft,
        float charge,
        bool grounded,
        int whoAmI)
    {
        if (Main.dedServ || timeLeft <= 0) return;

        bool reduced = BattleEffects.Reduced;
        float clampedCharge = Math.Clamp(charge, 0f, 1f);
        float maxSpan = MathHelper.Lerp(56f, 118f, clampedCharge);
        float reachFrac = Math.Clamp(MathF.Pow(MathF.Min(1f, (14 - timeLeft) / 3.2f), 0.55f), 0.42f, 1f);
        float currentSpan = maxSpan * reachFrac;

        // At most 1 discrete lightning re-step over the 13-tick life (0 under ReduceFlashes) -> zero strobing
        int stepPhase = (!reduced && timeLeft <= 7) ? 1 : 0;
        int seed = whoAmI * 47 + stepPhase * 31;

        // 1. Ground-hugging fissure seam & dust tufts (anchors impact on grass line, never plunges into dirt)
        if (grounded)
            DrawGroundFissure(center, currentSpan * 0.84f, timeLeft, clampedCharge, seed, reduced);

        // 2. Compact horizontal-biased hammer contact anvil flash (first 4 frames only; well below orbital scale)
        if (timeLeft >= 10)
            DrawHammerContactWedge(center, timeLeft, clampedCharge, grounded, reduced);

        // 3. Bilateral cyan-white lightning forks splitting left & right from the hammer head
        DrawBilateralLightningForks(center, currentSpan, timeLeft, clampedCharge, grounded, seed, reduced);

        // 4. Low ballistic ground-hugging stone rubble chunks kicking outward on both sides
        if (grounded)
            DrawGroundRubble(center, timeLeft, clampedCharge, whoAmI * 61);
    }

    private static void DrawGroundFissure(
        Vector2 center,
        float halfSpan,
        int timeLeft,
        float charge,
        int seed,
        bool reduced)
    {
        if (timeLeft <= 2) return;

        float fade = Math.Clamp(timeLeft / 8f, 0f, 1f);
        float yGround = Snap2(center.Y);
        int segsPerSide = charge >= 0.45f ? 3 : 2;

        // Low-profile ground dust puffs beside the fissure (subdued slate-earth, doesn't obscure characters)
        if (timeLeft is >= 4 and <= 12)
        {
            float dustProg = (13 - timeLeft) / 9f;
            float dustAlpha = MathF.Sin(Math.Clamp(dustProg, 0f, 1f) * MathHelper.Pi) * 0.82f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 2; i++)
                {
                    float dx = side * (16f + i * 20f + dustProg * (14f + 12f * charge));
                    float dy = -(4f + dustProg * (4f + i * 3f));
                    float w = i == 0 ? 8f : 6f;
                    float h = 4f;
                    Box(center.X + dx, yGround + dy, w + 4f, h + 4f, DustOutline * dustAlpha);
                    Box(center.X + dx, yGround + dy, w, h, DustMid * dustAlpha);
                }
            }
        }

        // Pass 1: Dark obsidian/navy crack silhouette right on the grass line
        Box(center.X, yGround, MathF.Min(halfSpan * 1.4f, 44f + 26f * charge), 6f, ThunderOutline * (fade * 0.92f));
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < segsPerSide; i++)
            {
                float f0 = i / (float)segsPerSide;
                float f1 = (i + 1) / (float)segsPerSide;
                float x0 = center.X + side * (halfSpan * f0);
                float x1 = center.X + side * (halfSpan * f1);
                float yOff = HashSigned(seed + side * 13 + i * 7) > 0f ? -2f : 0f;
                OrthoBar(x0, yGround + yOff, x1, yGround + yOff, i == 0 ? 4f : 2f, 2f, ThunderOutline * (fade * 0.88f));
            }
        }

        // Pass 2: Deep cobalt fracture bed
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < segsPerSide; i++)
            {
                float f0 = i / (float)segsPerSide;
                float f1 = (i + 1) / (float)segsPerSide;
                float x0 = center.X + side * (halfSpan * f0);
                float x1 = center.X + side * (halfSpan * f1);
                float yOff = HashSigned(seed + side * 13 + i * 7) > 0f ? -2f : 0f;
                OrthoBar(x0, yGround + yOff, x1, yGround + yOff, i == 0 ? 4f : 2f, 0f, ThunderDark * (fade * 0.92f));
            }
        }

        // Pass 3: Glowing inner electric seam during peak impact ticks
        if (timeLeft >= 6)
        {
            float coreFade = Math.Clamp((timeLeft - 5) / 6f, 0f, 1f);
            Color seamCol = (reduced ? ThunderMid : ThunderCore) * coreFade;
            float seamSpan = halfSpan * 0.72f;
            OrthoBar(center.X - seamSpan, yGround - 2f, center.X + seamSpan, yGround - 2f, 2f, 0f, seamCol);
        }
    }

    private static void DrawHammerContactWedge(
        Vector2 center,
        int timeLeft,
        float charge,
        bool grounded,
        bool reduced)
    {
        float f = (timeLeft - 9) / 4f; // 1.0 at tick 13 -> 0.25 at tick 10
        float cy = Snap2(center.Y - (grounded ? 6f : 0f));
        float w = SnapEven((20f + 16f * charge) * (0.65f + 0.35f * f));
        float h = SnapEven((10f + 6f * charge) * (0.60f + 0.40f * f));
        float crownW = MathF.Max(6f, SnapEven(w * 0.56f));
        float crownH = MathF.Max(4f, SnapEven(h * 0.55f));

        Color outCol = ThunderOutline * MathF.Min(1f, f * 1.15f);
        Color midCol = ThunderMid * f;
        Color hotCol = (reduced ? Color.Lerp(ThunderMid, ThunderCore, 0.45f) : (charge >= 0.90f && timeLeft >= 12 ? ThunderGold : ThunderCore)) * f;

        // Pass 1: Dark navy anvil silhouette
        Box(center.X, cy, w + 4f, h + 4f, outCol);
        Box(center.X, cy - h * 0.5f, crownW + 4f, crownH + 4f, outCol);

        // Pass 2: Electric cyan body
        Box(center.X, cy, w, h, ThunderDark * f);
        Box(center.X, cy, MathF.Max(4f, w - 4f), MathF.Max(4f, h - 2f), midCol);
        Box(center.X, cy - h * 0.5f, crownW, crownH, midCol);

        // Pass 3: Crisp core highlight
        if (w >= 8f)
            Box(center.X, cy, MathF.Max(4f, w - 10f), MathF.Max(2f, h - 6f), hotCol);

        // Brief full-charge V-fangs kicking out at ±45° from hammer head on first 2 ticks (still compact!)
        if (charge >= 0.90f && timeLeft >= 12)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 a = new(center.X + side * 6f, cy - 4f);
                Vector2 b = new(center.X + side * 18f, cy - 18f);
                DrawSteppedSegment(a.X, a.Y, b.X, b.Y, 2f, 2f, outCol);
                DrawSteppedSegment(a.X, a.Y, b.X, b.Y, 2f, 0f, hotCol);
            }
        }
    }

    private static void DrawBilateralLightningForks(
        Vector2 center,
        float currentSpan,
        int timeLeft,
        float charge,
        bool grounded,
        int seed,
        bool reduced)
    {
        float fade = Math.Clamp(timeLeft / 7f, 0f, 1f);
        if (fade <= 0.04f) return;

        bool dissipating = timeLeft <= 4;
        float mainThick = timeLeft >= 9 ? (charge >= 0.45f ? 4f : 4f) : 2f;
        float branchThick = 2f;

        Color outCol = ThunderOutline * (fade * 0.95f);
        Color darkCol = ThunderDark * (fade * 0.95f);
        Color midCol = ThunderMid * fade;
        Color coreCol = (reduced ? Color.Lerp(ThunderMid, ThunderCore, 0.48f) : ThunderCore) * fade;

        Vector2 origin = new(Snap2(center.X), Snap2(center.Y - (grounded ? 6f : 0f)));
        float maxArchH = grounded ? (20f + 22f * charge) : (16f + 16f * charge);

        Span<Vector2> mainPts = stackalloc Vector2[5];
        Span<Vector2> subPts = stackalloc Vector2[3];
        Span<Vector2> lowPts = stackalloc Vector2[3];

        for (int side = -1; side <= 1; side += 2)
        {
            int sSeed = seed + (side > 0 ? 19 : 7);

            // Build deterministic 5-point main lightning fork splitting outward from the hammer head
            mainPts[0] = new Vector2(Snap2(origin.X + side * 4f), Snap2(origin.Y - 2f));
            mainPts[1] = new Vector2(
                Snap2(origin.X + side * (currentSpan * 0.25f)),
                Snap2(origin.Y - maxArchH * 0.52f + HashSigned(sSeed + 1) * 5f));
            mainPts[2] = new Vector2(
                Snap2(origin.X + side * (currentSpan * 0.54f)),
                Snap2(origin.Y - maxArchH * 0.95f + HashSigned(sSeed + 2) * 6f));
            mainPts[3] = new Vector2(
                Snap2(origin.X + side * (currentSpan * 0.80f)),
                Snap2(origin.Y - maxArchH * 0.58f + HashSigned(sSeed + 3) * 6f));
            mainPts[4] = new Vector2(
                Snap2(origin.X + side * currentSpan),
                Snap2(grounded
                    ? origin.Y - (4f + 6f * Hash01(sSeed + 4))
                    : origin.Y + HashSigned(sSeed + 4) * (10f + 8f * charge)));

            // Secondary upper Y-branch fork on charged slams (stays capped well below Orbital Strike!)
            bool hasUpperBranch = charge >= 0.40f && timeLeft >= 5;
            if (hasUpperBranch)
            {
                subPts[0] = mainPts[1];
                subPts[1] = new Vector2(
                    Snap2(mainPts[1].X + side * (currentSpan * 0.22f)),
                    Snap2(mainPts[1].Y - (12f + 10f * charge) + HashSigned(sSeed + 9) * 4f));
                subPts[2] = new Vector2(
                    Snap2(subPts[1].X + side * (currentSpan * 0.20f)),
                    Snap2(subPts[1].Y - (6f + 6f * charge) + HashSigned(sSeed + 13) * 4f));
            }

            // Low ground-skimming secondary arc on heavy/full charge grounded slams
            bool hasLowBranch = grounded && charge >= 0.72f && timeLeft >= 6;
            if (hasLowBranch)
            {
                lowPts[0] = new Vector2(Snap2(origin.X + side * 6f), Snap2(center.Y - 2f));
                lowPts[1] = new Vector2(
                    Snap2(origin.X + side * (currentSpan * 0.38f)),
                    Snap2(center.Y - (8f + 4f * Hash01(sSeed + 17))));
                lowPts[2] = new Vector2(
                    Snap2(origin.X + side * (currentSpan * 0.68f)),
                    Snap2(center.Y - 4f));
            }

            // Painter's order (Outline -> Tier 1/2 Cobalt & Cyan -> Tier 3 Core) for one clean exterior silhouette
            for (int pass = 0; pass < 3; pass++)
            {
                float pad = pass == 0 ? 2f : 0f;

                for (int i = 0; i < 4; i++)
                {
                    // On late ticks, break into crisp crackling outer dashes
                    if (dissipating && (i == 0 || i == 2)) continue;
                    // Taper thickness from thick root near hammer head (6px on charged peak) to sharp 2px tip
                    float rootThick = (i == 0 && timeLeft >= 9 && charge >= 0.45f) ? 6f : (i == 3 ? 2f : mainThick);
                    if (pass == 0)
                    {
                        DrawSteppedSegment(mainPts[i].X, mainPts[i].Y, mainPts[i + 1].X, mainPts[i + 1].Y, rootThick, pad, outCol);
                    }
                    else if (pass == 1)
                    {
                        if (rootThick >= 6f)
                        {
                            DrawSteppedSegment(mainPts[i].X, mainPts[i].Y, mainPts[i + 1].X, mainPts[i + 1].Y, 6f, 0f, darkCol);
                            DrawSteppedSegment(mainPts[i].X, mainPts[i].Y, mainPts[i + 1].X, mainPts[i + 1].Y, 4f, 0f, midCol);
                        }
                        else if (rootThick >= 4f)
                        {
                            DrawSteppedSegment(mainPts[i].X, mainPts[i].Y, mainPts[i + 1].X, mainPts[i + 1].Y, 4f, 0f, midCol);
                        }
                        else
                        {
                            DrawSteppedSegment(mainPts[i].X, mainPts[i].Y, mainPts[i + 1].X, mainPts[i + 1].Y, 2f, 0f, i == 3 ? midCol : darkCol);
                        }
                    }
                    else
                    {
                        if (i == 3 && timeLeft <= 7) continue;
                        DrawSteppedSegment(mainPts[i].X, mainPts[i].Y, mainPts[i + 1].X, mainPts[i + 1].Y, 2f, 0f, coreCol);
                    }
                }

                if (hasUpperBranch)
                {
                    Color bCol = pass == 0 ? outCol : pass == 1 ? midCol : coreCol;
                    if (pass < 2 || timeLeft >= 9)
                    {
                        for (int i = 0; i < 2; i++)
                            DrawSteppedSegment(subPts[i].X, subPts[i].Y, subPts[i + 1].X, subPts[i + 1].Y, branchThick, pad, bCol);
                    }
                }

                if (hasLowBranch)
                {
                    Color lCol = pass == 0 ? outCol : pass == 1 ? darkCol : midCol;
                    for (int i = 0; i < 2; i++)
                        DrawSteppedSegment(lowPts[i].X, lowPts[i].Y, lowPts[i + 1].X, lowPts[i + 1].Y, branchThick, pad, lCol);
                }
            }

            // Crisp 2x2 crackle sparks dancing off the outer fork tip
            if (timeLeft >= 3)
            {
                Vector2 tip = mainPts[4] + new Vector2(side * 6f, HashSigned(sSeed + 23) * 6f);
                Box(tip.X, tip.Y, 6f, 6f, outCol * 0.8f);
                Box(tip.X, tip.Y, 2f, 2f, coreCol);
            }
        }
    }

    private static void DrawGroundRubble(Vector2 center, int timeLeft, float charge, int seed)
    {
        float u = (14 - timeLeft) / 13f; // ~0.077 -> 1.0
        float fade = timeLeft >= 4 ? 1f : timeLeft / 4f;
        int perSide = charge >= 0.85f ? 4 : charge >= 0.40f ? 3 : 2;
        bool litByFlash = timeLeft >= 8;
        Color rimCol = (litByFlash ? StoneRimLit : StoneRimCool) * fade;
        float groundY = Snap2(center.Y);

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < perSide; i++)
            {
                int cSeed = seed + (side > 0 ? 101 : 37) + i * 29;
                float h1 = HashSigned(cSeed);
                float h2 = Hash01(cSeed + 13);

                // Deterministic low ballistic arc with a single crisp ground-skimming bounce
                float x0 = side * (10f + i * 7f);
                float travelX = side * (30f + i * 19f + charge * 26f + h1 * 8f);
                float vy = 36f + (perSide - 1 - i) * 14f + charge * 18f + h2 * 10f;
                float g = 132f + i * 22f;

                float tHit = 2f * vy / g;
                float lift;
                if (u <= tHit)
                {
                    lift = MathF.Max(0f, vy * u - 0.5f * g * u * u);
                }
                else
                {
                    float u2 = u - tHit;
                    float vy2 = vy * 0.36f;
                    lift = MathF.Max(0f, vy2 * u2 - 0.5f * g * u2 * u2);
                }

                float px = center.X + x0 + travelX * MathF.Pow(u, 0.76f);
                float py = groundY - 2f - lift;

                // Varied chunky 2x2 Terraria rock silhouettes (slab / boulder / shard / chip)
                float w = i == 0 ? 8f : i == 1 ? 6f : i == 2 ? 8f : 4f;
                float h = i == 0 ? 6f : i == 1 ? 6f : i == 2 ? 4f : 4f;
                if (timeLeft <= 2 && w > 4f)
                    w -= 2f;

                // 3-tier stone shading + solid dark outline
                Box(px, py, w + 4f, h + 4f, StoneOutline * fade);
                Box(px, py, w, h, StoneDark * fade);

                // Mid stone face shifted slightly upward & toward the center light
                float faceX = px - side * (w >= 6f ? 1f : 0f);
                float faceY = py - (h >= 6f ? 1f : 0f);
                if (w >= 6f && h >= 6f)
                    Box(faceX, faceY, w - 2f, h - 2f, StoneMid * fade);
                else if (w >= 6f)
                    Box(faceX, py, w - 2f, 2f, StoneMid * fade);

                // Top/inner rim pixel catching the cyan thunder discharge
                float rimX = px - side * (w >= 8f ? 2f : 0f);
                float rimY = py - (h >= 6f ? 2f : 0f);
                Box(rimX, rimY, w >= 8f ? 4f : 2f, 2f, rimCol);
            }
        }
    }

    // =========================================================================
    // Low-Level Strict 2x2 Grid Primitives (Zero Allocation, Zero Rotation)
    // =========================================================================
    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    private static void Box(float cx, float cy, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0) return;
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
            SpriteEffects.None
        );
    }

    private static void OrthoBar(float ax, float ay, float bx, float by, float thick, float pad, Color color)
    {
        if (color.A == 0 || thick <= 0f) return;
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
            SpriteEffects.None
        );
    }

    // Draws an axis-aligned 2x2 stepped staircase connecting two snapped points (2-3 rects, no pixel loops).
    private static void DrawSteppedSegment(float ax, float ay, float bx, float by, float thick, float pad, Color color)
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

    private static float HashSigned(int x) => ArsenalFx.HashSigned(x);

    private static float Hash01(int x) => (ArsenalFx.HashSigned(x) + 1f) * 0.5f;
}
