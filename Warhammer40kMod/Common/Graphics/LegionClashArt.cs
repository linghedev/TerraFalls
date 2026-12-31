using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Doctrines;

namespace Warhammer40kMod.Common.Graphics;

/// <summary>
/// Client-only 2x2 coarse-pixel procedural renderer for non-BlackLegion
/// <see cref="Content.Doctrines.DoctrineShockwaveProj"/> impacts and melee cleaves.
/// Uses strict axis-aligned 2x2 grid snapping, unified dark ink outlines, 3-tier value shading,
/// hollow center framing for character/enemy readability, zero per-frame heap allocations,
/// and full Main.dedServ / BattleEffects.Reduced / BattleEffects.Flash compliance.
/// </summary>
internal static class LegionClashArt
{
    private readonly struct PixelPalette
    {
        public readonly Color Ink;
        public readonly Color Dark;
        public readonly Color Mid;
        public readonly Color Bright;
        public readonly Color Core;

        public PixelPalette(Color ink, Color dark, Color mid, Color bright, Color core)
        {
            Ink = ink;
            Dark = dark;
            Mid = mid;
            Bright = bright;
            Core = core;
        }
    }

    // --- Curated Gothic 3-Tier Palettes ---
    private static readonly PixelPalette WorldEatersRed = new(
        new Color(22, 9, 12), new Color(118, 16, 22), new Color(204, 34, 38), new Color(255, 86, 62), new Color(255, 220, 178));
    private static readonly PixelPalette WorldEatersBrass = new(
        new Color(22, 9, 12), new Color(122, 76, 24), new Color(198, 144, 54), new Color(246, 208, 114), new Color(255, 244, 204));

    private static readonly PixelPalette TemplarBlade = new(
        new Color(14, 15, 24), new Color(42, 46, 62), new Color(196, 204, 218), new Color(244, 246, 252), new Color(255, 250, 222));
    private static readonly PixelPalette TemplarGold = new(
        new Color(16, 14, 22), new Color(156, 106, 24), new Color(238, 186, 56), new Color(255, 228, 118), new Color(255, 250, 216));

    private static readonly PixelPalette BloodAngelCrimson = new(
        new Color(26, 9, 14), new Color(132, 18, 28), new Color(212, 38, 48), new Color(255, 118, 66), new Color(255, 232, 176));
    private static readonly PixelPalette BloodAngelGold = new(
        new Color(26, 9, 14), new Color(146, 94, 20), new Color(228, 176, 64), new Color(255, 226, 122), new Color(255, 248, 208));

    private static readonly PixelPalette SharkSlate = new(
        new Color(16, 22, 28), new Color(54, 64, 76), new Color(108, 120, 134), new Color(196, 208, 218), new Color(242, 250, 252));
    private static readonly PixelPalette SharkTeal = new(
        new Color(14, 22, 28), new Color(36, 114, 122), new Color(92, 208, 212), new Color(172, 248, 244), new Color(236, 255, 254));

    private static readonly PixelPalette GreyKnightSteel = new(
        new Color(14, 20, 34), new Color(78, 96, 122), new Color(158, 178, 202), new Color(224, 236, 248), new Color(248, 254, 255));
    private static readonly PixelPalette GreyKnightSanctic = new(
        new Color(14, 20, 34), new Color(40, 124, 206), new Color(114, 216, 255), new Color(196, 246, 255), new Color(244, 254, 255));

    private static readonly PixelPalette ImperialFistGold = new(
        new Color(20, 18, 24), new Color(144, 102, 18), new Color(218, 168, 36), new Color(255, 222, 108), new Color(255, 246, 198));
    private static readonly PixelPalette ImperialFistIron = new(
        new Color(18, 18, 24), new Color(40, 42, 52), new Color(78, 82, 96), new Color(144, 150, 166), new Color(214, 218, 228));

    private static readonly PixelPalette IronHandsSteel = new(
        new Color(14, 18, 26), new Color(48, 56, 68), new Color(112, 124, 140), new Color(186, 198, 212), new Color(232, 244, 255));
    private static readonly PixelPalette IronHandsArc = new(
        new Color(14, 18, 26), new Color(34, 116, 184), new Color(96, 206, 255), new Color(184, 242, 255), new Color(240, 254, 255));

    private static readonly PixelPalette RavenShadow = new(
        new Color(14, 12, 24), new Color(42, 42, 64), new Color(114, 108, 186), new Color(176, 174, 248), new Color(238, 240, 255));
    private static readonly PixelPalette NightLordTerror = new(
        new Color(12, 14, 30), new Color(32, 48, 112), new Color(172, 34, 48), new Color(116, 182, 255), new Color(230, 244, 255));
    private static readonly PixelPalette BloodRavenScry = new(
        new Color(22, 10, 16), new Color(126, 28, 38), new Color(218, 196, 146), new Color(255, 192, 94), new Color(255, 240, 196));
    private static readonly PixelPalette WordBearerRite = new(
        new Color(22, 8, 16), new Color(114, 22, 40), new Color(204, 54, 102), new Color(252, 118, 168), new Color(255, 220, 236));
    private static readonly PixelPalette IronWarriorSiege = new(
        new Color(18, 18, 22), new Color(72, 76, 86), new Color(218, 172, 34), new Color(255, 152, 54), new Color(255, 236, 174));
    private static readonly PixelPalette DarkAngelPlasma = new(
        new Color(10, 24, 18), new Color(24, 92, 60), new Color(64, 226, 148), new Color(168, 255, 214), new Color(236, 255, 246));
    private static readonly PixelPalette AlphaHydra = new(
        new Color(10, 22, 26), new Color(28, 112, 122), new Color(84, 214, 198), new Color(168, 252, 232), new Color(234, 255, 250));
    private static readonly PixelPalette DeathwatchOrdnance = new(
        new Color(16, 18, 24), new Color(46, 52, 64), new Color(196, 206, 220), new Color(244, 84, 64), new Color(255, 224, 158));

    private static readonly Color RubbleInk = new(22, 18, 24);
    private static readonly Color RubbleDark = new(76, 66, 62);
    private static readonly Color RubbleMid = new(132, 118, 104);

    // =========================================================================
    // Single Entry Point (called from DoctrineShockwaveProj.PreDraw)
    // =========================================================================
    internal static void Draw(Projectile p, LegionProfile profile, int rank, int variant, float progress, float radius)
    {
        if (Main.dedServ || p == null || !p.active || profile == null)
            return;

        if (profile.Id == LegionId.BlackLegion)
            return;

        float prog = MathHelper.Clamp(progress, 0f, 1f);
        if (prog >= 0.995f)
            return;

        float r = MathF.Max(14f, radius);
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();
        float aimAngle = float.IsFinite(p.ai[2]) ? p.ai[2] : 0f;
        int seed = p.identity * 73 + (int)profile.Id * 19 + variant * 31;

        switch (profile.Id)
        {
            case LegionId.WorldEaters:
                DrawWorldEatersChainWhirl(p.Center, aimAngle, rank, variant, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.BlackTemplars:
                DrawBlackTemplarsVowCleave(p.Center, aimAngle, rank, variant, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.BloodAngels:
                DrawBloodAngelsDiveBurst(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.Carcharodons:
                DrawCarcharodonsVoidJaws(p.Center, aimAngle, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.GreyKnights:
                DrawGreyKnightsAegisNova(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.ImperialFists:
                DrawImperialFistsBastionRepulsor(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.IronHands:
                DrawIronHandsCogPulse(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.RavenGuard:
                DrawRavenGuardTalonRupture(p.Center, aimAngle, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.NightLords:
                DrawNightLordsTerrorShriek(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.BloodRavens:
                DrawBloodRavensScryWave(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.WordBearers:
                DrawWordBearersLitanyDetonation(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.IronWarriors:
                DrawIronWarriorsSiegeBlast(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.DarkAngels:
                DrawDarkAngelsPlasmaBurst(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.AlphaLegion:
                DrawAlphaLegionHydraEmp(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            case LegionId.Deathwatch:
                DrawDeathwatchOrdnanceSplash(p.Center, rank, prog, r, seed, reduced, flash, night);
                break;

            default:
                DrawGenericGothicClash(p.Center, profile, rank, prog, r, seed, reduced, flash, night);
                break;
        }
    }

    // =========================================================================
    // 1. World Eaters: Big-Toothed Chain-Axe Whirling Slash (3-stage frenzy)
    // =========================================================================
    private static void DrawWorldEatersChainWhirl(
        Vector2 center, float aimAngle, int rank, int variant, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        int stage = Math.Clamp(variant, 0, 2);
        float spinDir = (stage & 1) == 0 ? 1f : -1f;
        float fade = ComputeImpactFade(prog, 0.70f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);

        // Sweeping angular advance locked to the 16-tick cleave duration
        float totalSpan = (stage == 2 ? 3.25f : 2.75f) * MathHelper.Lerp(0.72f, 1.0f, MathF.Min(1f, prog * 2.4f));
        float sweepAdvance = spinDir * (MathF.Pow(prog, 0.72f) * 2.95f - 0.55f);
        float headAngle = aimAngle + sweepAdvance + spinDir * (totalSpan * 0.42f);
        float tailAngle = headAngle - spinDir * totalSpan;

        const int segs = 10;
        Span<Vector2> outerPts = stackalloc Vector2[segs + 1];
        Span<Vector2> innerPts = stackalloc Vector2[segs + 1];

        // Blade thickness swells heavily toward the biting front head, hollow center stays clear
        float maxBladeThick = (stage == 2 ? 18f : 14f) * (rank >= 3 ? 1.12f : 1f) * MathHelper.Lerp(1.05f, 0.56f, prog);
        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs; // 0 = tail, 1 = leading head
            float a = MathHelper.Lerp(tailAngle, headAngle, u);
            Vector2 dir = a.ToRotationVector2();
            float taper = MathF.Sin(MathF.Pow(u, 0.75f) * MathHelper.Pi * 0.92f);
            float thick = MathF.Max(4f, maxBladeThick * (0.28f + 0.72f * taper));
            float outerR = r * MathHelper.Lerp(0.84f, 1.0f, MathF.Pow(u, 0.55f));
            outerPts[i] = center + dir * outerR;
            innerPts[i] = center + dir * MathF.Max(14f, outerR - thick);
        }

        // Precompute aggressive forward-raked chain-saw teeth welded to the outer blade spine
        int toothCount = reduced ? 6 : (stage == 2 ? 9 : 8);
        Span<Vector2> tBaseA = stackalloc Vector2[toothCount];
        Span<Vector2> tBaseB = stackalloc Vector2[toothCount];
        Span<Vector2> tTip = stackalloc Vector2[toothCount];
        float toothLen = MathHelper.Lerp(16f, 8f, prog) * (stage == 2 ? 1.18f : 1f);

        for (int i = 0; i < toothCount; i++)
        {
            float u = MathHelper.Lerp(0.18f, 0.96f, i / (float)Math.Max(1, toothCount - 1));
            float a = MathHelper.Lerp(tailAngle, headAngle, u);
            float halfBase = 0.075f;
            float baseR = r * MathHelper.Lerp(0.85f, 0.99f, MathF.Pow(u, 0.55f)) - 2f;
            float tipR = baseR + toothLen * (0.65f + 0.35f * u);
            float tipAngle = a + spinDir * 0.13f; // aggressive forward hook in spin direction

            tBaseA[i] = center + (a - spinDir * halfBase).ToRotationVector2() * baseR;
            tBaseB[i] = center + (a + spinDir * halfBase).ToRotationVector2() * baseR;
            tTip[i] = center + tipAngle.ToRotationVector2() * tipR;
        }

        Color inkCol = WorldEatersRed.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color darkRed = WorldEatersRed.Dark * bodyMul;
        Color midRed = WorldEatersRed.Mid * bodyMul;
        Color hotRed = WorldEatersRed.Bright * coreMul;
        Color brassDark = WorldEatersBrass.Dark * bodyMul;
        Color brassMid = WorldEatersBrass.Mid * bodyMul;
        Color brassHot = (reduced ? WorldEatersBrass.Bright : WorldEatersBrass.Core) * coreMul;

        // Pass 0: Unified dark blood-iron ink outline across blade body + all saw teeth
        for (int i = 0; i < segs; i++)
        {
            Vector2 m0 = (outerPts[i] + innerPts[i]) * 0.5f;
            Vector2 m1 = (outerPts[i + 1] + innerPts[i + 1]) * 0.5f;
            float w = Vector2.Distance(outerPts[i], innerPts[i]);
            PlotSteppedBar(m0, m1, w, 2f, inkCol);
        }
        for (int i = 0; i < toothCount; i++)
            FillTriOutlined2x2(tBaseA[i], tBaseB[i], tTip[i], 2.2f, inkCol);

        // Pass 1: Deep arterial crimson blade wake + dark brass tooth sockets
        for (int i = 0; i < segs; i++)
        {
            Vector2 m0 = (outerPts[i] + innerPts[i]) * 0.5f;
            Vector2 m1 = (outerPts[i + 1] + innerPts[i + 1]) * 0.5f;
            float w = Vector2.Distance(outerPts[i], innerPts[i]);
            PlotSteppedBar(m0, m1, w, 0f, darkRed);
        }
        for (int i = 0; i < toothCount; i++)
            FillTri2x2(tBaseA[i], tBaseB[i], tTip[i], brassDark);

        // Pass 2: Vivid mid-crimson sweep + riveted brass chain-track spine + steel-brass tooth faces
        for (int i = 1; i < segs; i++)
        {
            Vector2 mid0 = Vector2.Lerp(innerPts[i], outerPts[i], 0.62f);
            Vector2 mid1 = Vector2.Lerp(innerPts[i + 1], outerPts[i + 1], 0.62f);
            float w = MathF.Max(4f, Vector2.Distance(outerPts[i], innerPts[i]) * 0.52f);
            PlotSteppedBar(mid0, mid1, w, 0f, midRed);
        }
        for (int i = 2; i < segs; i++)
        {
            Vector2 track0 = Vector2.Lerp(innerPts[i], outerPts[i], 0.84f);
            Vector2 track1 = Vector2.Lerp(innerPts[i + 1], outerPts[i + 1], 0.84f);
            PlotSteppedBar(track0, track1, 4f, 0f, brassMid);
        }
        for (int i = 0; i < toothCount; i++)
        {
            Vector2 litBase = Vector2.Lerp(tBaseA[i], tBaseB[i], 0.58f);
            FillTri2x2(litBase, tBaseB[i], tTip[i], brassMid);
            Box(tTip[i].X, tTip[i].Y, 2f, 2f, brassHot);
        }

        // Pass 3: Searing molten-red leading cutting edge on the front 45% of the cleave
        for (int i = segs / 2; i < segs; i++)
        {
            PlotSteppedBar(outerPts[i], outerPts[i + 1], 2f, 0f, hotRed);
        }
        Box(outerPts[segs].X, outerPts[segs].Y, 4f, 4f, brassHot);

        // Secondary broken inner blood-rake crescent (counter-accent, keeps center hollow!)
        if (prog < 0.78f)
        {
            float innerFade = ComputeImpactFade(prog, 0.55f);
            float rIn = r * 0.62f;
            float a0 = headAngle - spinDir * 1.15f;
            float a1 = headAngle - spinDir * 0.15f;
            Vector2 p0 = center + a0.ToRotationVector2() * rIn;
            Vector2 p1 = center + ((a0 + a1) * 0.5f).ToRotationVector2() * (rIn + 4f);
            Vector2 p2 = center + a1.ToRotationVector2() * rIn;
            PlotSteppedBar(p0, p1, 4f, 2f, inkCol * innerFade);
            PlotSteppedBar(p1, p2, 4f, 2f, inkCol * innerFade);
            PlotSteppedBar(p0, p1, 4f, 0f, midRed * innerFade);
            PlotSteppedBar(p1, p2, 2f, 0f, hotRed * innerFade);
        }

        // Tangential flung blood droplets & brass chain-sparks shearing off the outer rim
        int sparkCount = reduced ? 4 : 8;
        for (int i = 0; i < sparkCount; i++)
        {
            int s = seed + i * 37;
            float u = Hash01(s);
            float a = MathHelper.Lerp(tailAngle, headAngle, u);
            Vector2 rad = a.ToRotationVector2();
            Vector2 tan = new Vector2(-rad.Y, rad.X) * spinDir;
            float fling = (8f + 22f * prog) * (0.55f + 0.55f * Hash01(s + 9));
            Vector2 pos = center + rad * (r * 0.94f + fling * 0.45f) + tan * (fling * 0.65f);
            float sz = prog > 0.72f ? 2f : ((i & 1) == 0 ? 4f : 2f);
            Box(pos.X, pos.Y, sz + 4f, sz + 4f, inkCol * 0.85f);
            Box(pos.X, pos.Y, sz, sz, (i % 3 == 0 ? brassHot : midRed));
        }
    }

    // =========================================================================
    // 2. Black Templars: Golden Maltese Cross Vow Cleave (Consecrated Broadsword)
    // =========================================================================
    private static void DrawBlackTemplarsVowCleave(
        Vector2 center, float aimAngle, int rank, int variant, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        bool isZealWave = variant > 0;
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = TemplarBlade.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color ironDark = TemplarBlade.Dark * bodyMul;
        Color ivoryMid = TemplarBlade.Mid * bodyMul;
        Color ivoryBright = TemplarBlade.Bright * coreMul;
        Color goldDark = TemplarGold.Dark * bodyMul;
        Color goldMid = TemplarGold.Mid * bodyMul;
        Color goldBright = (reduced ? TemplarGold.Bright : TemplarGold.Core) * coreMul;

        // Heavy consecrated broadsword arc cutting through aimAngle
        float span = (isZealWave ? 1.85f : 2.25f) * MathHelper.Lerp(0.76f, 1.0f, MathF.Min(1f, prog * 2.5f));
        float sweepShift = (isZealWave ? -1f : 1f) * MathHelper.Lerp(-0.26f, 0.22f, prog);
        float midAng = aimAngle + sweepShift;
        float startAng = midAng - span * 0.5f;
        float endAng = midAng + span * 0.5f;

        const int segs = 10;
        Span<Vector2> outerPts = stackalloc Vector2[segs + 1];
        Span<Vector2> innerPts = stackalloc Vector2[segs + 1];
        float maxW = (isZealWave ? 14f : 18f) * (rank >= 3 ? 1.12f : 1f) * MathHelper.Lerp(1.06f, 0.48f, prog);

        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float a = MathHelper.Lerp(startAng, endAng, u);
            Vector2 d = a.ToRotationVector2();
            float arch = MathF.Sin(u * MathHelper.Pi);
            float thick = MathF.Max(4f, maxW * (0.20f + 0.80f * arch));
            // Slight forward lunge peak right at aim apex
            float apexBoost = 1f + 0.06f * arch;
            outerPts[i] = center + d * (r * apexBoost);
            innerPts[i] = center + d * MathF.Max(14f, r * apexBoost - thick);
        }

        // Pass 0: Unified obsidian-black outline
        for (int i = 0; i < segs; i++)
        {
            Vector2 m0 = (outerPts[i] + innerPts[i]) * 0.5f;
            Vector2 m1 = (outerPts[i + 1] + innerPts[i + 1]) * 0.5f;
            float w = Vector2.Distance(outerPts[i], innerPts[i]);
            PlotSteppedBar(m0, m1, w, 2f, inkCol);
        }

        // Pass 1: Obsidian-iron templars blade body
        for (int i = 0; i < segs; i++)
        {
            Vector2 m0 = (outerPts[i] + innerPts[i]) * 0.5f;
            Vector2 m1 = (outerPts[i + 1] + innerPts[i + 1]) * 0.5f;
            float w = Vector2.Distance(outerPts[i], innerPts[i]);
            PlotSteppedBar(m0, m1, w, 0f, ironDark);
        }

        // Pass 2: Consecrated ivory-steel fuller band + burnished gold outer bevel
        for (int i = 1; i < segs; i++)
        {
            Vector2 f0 = Vector2.Lerp(innerPts[i], outerPts[i], 0.56f);
            Vector2 f1 = Vector2.Lerp(innerPts[i + 1], outerPts[i + 1], 0.56f);
            float w = MathF.Max(4f, Vector2.Distance(outerPts[i], innerPts[i]) * 0.48f);
            PlotSteppedBar(f0, f1, w, 0f, ivoryMid);
        }
        for (int i = 1; i < segs; i++)
        {
            Vector2 g0 = Vector2.Lerp(innerPts[i], outerPts[i], 0.86f);
            Vector2 g1 = Vector2.Lerp(innerPts[i + 1], outerPts[i + 1], 0.86f);
            PlotSteppedBar(g0, g1, 4f, 0f, goldMid);
        }

        // Pass 3: Searing gold-white consecrated cutting edge & gothic fuller cross-notches
        for (int i = 2; i < segs - 1; i++)
        {
            PlotSteppedBar(outerPts[i], outerPts[i + 1], 2f, 0f, goldBright);
        }
        for (int i = 2; i <= segs - 2; i += 2)
        {
            Vector2 notch = Vector2.Lerp(innerPts[i], outerPts[i], 0.22f);
            Box(notch.X, notch.Y, 4f, 4f, goldDark);
            Box(notch.X, notch.Y, 2f, 2f, goldBright);
        }

        // Signature Stamp: Notched 8-Pointed Golden-Ivory Maltese Cross Vow Crest riding inside the blade sweep!
        if (prog <= 0.84f)
        {
            float crossFade = ComputeImpactFade(prog, 0.58f);
            Vector2 fwd = aimAngle.ToRotationVector2();
            Vector2 crossPos = center + fwd * (r * MathHelper.Lerp(0.38f, 0.56f, prog));
            float armLen = (isZealWave ? 16f : 22f) * MathHelper.Lerp(0.84f, 1.08f, MathF.Min(1f, prog * 2.2f));
            DrawMalteseCross2x2(crossPos, aimAngle, armLen,
                inkCol * crossFade, goldDark * crossFade, ivoryBright * crossFade, goldMid * crossFade, goldBright * crossFade);
        }

        // Holy gold sparks & ivory ash flaking from blade wake
        int sparks = reduced ? 4 : 7;
        for (int i = 0; i < sparks; i++)
        {
            int s = seed + i * 41;
            float a = MathHelper.Lerp(startAng, endAng, Hash01(s));
            Vector2 dir = a.ToRotationVector2();
            float dist = r * (0.76f + 0.30f * Hash01(s + 5)) + prog * 12f;
            Vector2 pt = center + dir * dist;
            Box(pt.X, pt.Y, 6f, 6f, inkCol * 0.8f);
            Box(pt.X, pt.Y, 2f, 2f, (i & 1) == 0 ? goldBright : ivoryBright);
        }
    }

    // True flared, notched 4-arm Maltese Cross (8 outer points) in strict 2x2 pixels
    private static void DrawMalteseCross2x2(
        Vector2 center, float angle, float armLen,
        Color ink, Color rimGold, Color ivoryFill, Color goldCore, Color sparkCore)
    {
        float halfFlare = armLen * 0.44f;
        float notchDepth = armLen * 0.74f;

        // Pass 0: Unified ink silhouette across all 4 arms
        for (int i = 0; i < 4; i++)
        {
            float a = angle + i * MathHelper.PiOver2;
            Vector2 dir = a.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 tipL = center + dir * armLen + perp * halfFlare;
            Vector2 tipR = center + dir * armLen - perp * halfFlare;
            Vector2 notch = center + dir * notchDepth;
            FillTriOutlined2x2(center, tipL, notch, 2.2f, ink);
            FillTriOutlined2x2(center, tipR, notch, 2.2f, ink);
        }
        Box(center.X, center.Y, 10f, 10f, ink);

        // Pass 1: Golden outer beveled rim
        for (int i = 0; i < 4; i++)
        {
            float a = angle + i * MathHelper.PiOver2;
            Vector2 dir = a.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 tipL = center + dir * armLen + perp * halfFlare;
            Vector2 tipR = center + dir * armLen - perp * halfFlare;
            Vector2 notch = center + dir * notchDepth;
            FillTri2x2(center, tipL, notch, rimGold);
            FillTri2x2(center, tipR, notch, rimGold);
        }

        // Pass 2: Crisp consecrated ivory-white inner arm wedges
        float inLen = armLen * 0.84f;
        float inFlare = halfFlare * 0.68f;
        float inNotch = notchDepth * 0.82f;
        for (int i = 0; i < 4; i++)
        {
            float a = angle + i * MathHelper.PiOver2;
            Vector2 dir = a.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 tipL = center + dir * inLen + perp * inFlare;
            Vector2 tipR = center + dir * inLen - perp * inFlare;
            Vector2 notch = center + dir * inNotch;
            FillTri2x2(center, tipL, notch, ivoryFill);
            FillTri2x2(center, tipR, notch, ivoryFill);
        }

        // Pass 3: Central gilded vow relic boss
        Box(center.X, center.Y, 6f, 6f, goldCore);
        Box(center.X, center.Y, 2f, 2f, sparkCore);
    }

    // =========================================================================
    // 3. Blood Angels: Crimson-Gold Sanguinary Dive-Slam Wing Burst
    // =========================================================================
    private static void DrawBloodAngelsDiveBurst(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        float groundY = Snap2(center.Y + 10f);
        float cx = Snap2(center.X);

        Color inkCol = BloodAngelCrimson.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color crimDark = BloodAngelCrimson.Dark * bodyMul;
        Color crimMid = BloodAngelCrimson.Mid * bodyMul;
        Color crimHot = BloodAngelCrimson.Bright * coreMul;
        Color goldDark = BloodAngelGold.Dark * bodyMul;
        Color goldMid = BloodAngelGold.Mid * bodyMul;
        Color goldHot = (reduced ? BloodAngelGold.Bright : BloodAngelGold.Core) * coreMul;

        // Layer 1: Ground-anchored crater fissure seam (anchors dive slam firmly to terrain!)
        float seamSpan = r * 0.88f;
        float seamFade = ComputeImpactFade(prog, 0.68f);
        if (seamFade > 0.04f)
        {
            Color sInk = inkCol * seamFade;
            Color sDark = crimDark * seamFade;
            Color sGold = goldMid * seamFade;
            Color sCore = goldHot * seamFade;

            PlotSteppedBar(new Vector2(cx - seamSpan, groundY - 2f), new Vector2(cx + seamSpan, groundY - 2f), 6f, 2f, sInk);
            PlotSteppedBar(new Vector2(cx - seamSpan, groundY - 2f), new Vector2(cx + seamSpan, groundY - 2f), 6f, 0f, sDark);
            PlotSteppedBar(new Vector2(cx - seamSpan * 0.78f, groundY - 2f), new Vector2(cx + seamSpan * 0.78f, groundY - 2f), 2f, 0f, sGold);
            if (prog < 0.45f)
            {
                float cSpan = seamSpan * 0.44f;
                PlotSteppedBar(new Vector2(cx - cSpan, groundY - 2f), new Vector2(cx + cSpan, groundY - 2f), 2f, 0f, sCore);
            }
        }

        // Layer 2: Bilateral Sweeping Sanguinary Wing-Shockwaves (5 sculpted armored feather-blades per side!)
        // Hollow center corridor opens quickly so the landing Blood Angel stands heroically framed!
        float innerX = MathHelper.Lerp(16f, r * 0.34f, MathF.Pow(prog, 0.85f));
        float wingSpan = MathF.Max(22f, r * 0.96f - innerX);
        float liftMul = MathHelper.Lerp(0.76f, 1.06f, MathF.Sin(MathF.Min(1f, prog * 1.4f) * MathHelper.PiOver2));
        int featherCount = reduced ? 4 : 5;

        // Each wing fills every entry before drawing, so both can use the same scratch space.
        Span<Vector2> fRoot = stackalloc Vector2[featherCount];
        Span<Vector2> fMid = stackalloc Vector2[featherCount];
        Span<Vector2> fTip = stackalloc Vector2[featherCount];
        Span<float> fThick = stackalloc float[featherCount];
        for (int side = -1; side <= 1; side += 2)
        {
            for (int f = 0; f < featherCount; f++)
            {
                float frac = f / (float)Math.Max(1, featherCount - 1); // 0 = towering upper pinion, 1 = sweeping lower ground-vane
                float reach = wingSpan * MathHelper.Lerp(1.00f, 0.66f, frac);
                float tipRise = MathHelper.Lerp(r * 0.62f, 12f, frac) * liftMul;
                float midRise = tipRise * 0.56f + MathHelper.Lerp(16f, 4f, frac);

                fRoot[f] = new Vector2(cx + side * (innerX + frac * 10f), groundY - 6f - (1f - frac) * 14f);
                fMid[f] = new Vector2(cx + side * (innerX + reach * 0.54f), groundY - midRise);
                fTip[f] = new Vector2(cx + side * (innerX + reach), groundY - tipRise);
                fThick[f] = MathF.Max(4f, (10f - f * 1.2f) * MathHelper.Lerp(1.08f, 0.52f, prog));
            }

            // Pass 0: Unified dark ink wing contour
            for (int f = 0; f < featherCount; f++)
            {
                PlotTaperedStroke(fRoot[f], fMid[f], fThick[f], fThick[f] * 0.85f, 2f, inkCol);
                PlotTaperedStroke(fMid[f], fTip[f], fThick[f] * 0.85f, 2f, 2f, inkCol);
            }

            // Pass 1: Deep Sanguinary crimson armored vane body
            for (int f = 0; f < featherCount; f++)
            {
                Color baseC = f == 0 ? goldDark : crimDark;
                PlotTaperedStroke(fRoot[f], fMid[f], fThick[f], fThick[f] * 0.85f, 0f, baseC);
                PlotTaperedStroke(fMid[f], fTip[f], fThick[f] * 0.85f, 2f, 0f, crimDark);
            }

            // Pass 2: Rich arterial scarlet mid-plume + gilded top leading pinion
            for (int f = 0; f < featherCount; f++)
            {
                Color midC = f <= 1 ? goldMid : crimMid;
                float w = MathF.Max(2f, fThick[f] - 4f);
                Vector2 shift = new(0f, -2f);
                PlotTaperedStroke(fRoot[f] + shift, fMid[f] + shift, w, MathF.Max(2f, w * 0.8f), 0f, midC);
                PlotTaperedStroke(fMid[f] + shift, fTip[f], MathF.Max(2f, w * 0.8f), 2f, 0f, f == 0 ? goldMid : crimHot);
            }

            // Pass 3: Burnished gold specular wing-tips & upper quill ridge
            for (int f = 0; f < featherCount; f++)
            {
                Box(fTip[f].X, fTip[f].Y, 4f, 4f, f <= 2 ? goldHot : crimHot);
            }
            PlotSteppedBar(fRoot[0] + new Vector2(0f, -2f), fMid[0] + new Vector2(0f, -2f), 2f, 0f, goldHot);
        }

        // Layer 3: Shattered ground stone chunks & soaring golden feather-sparks
        int debrisCount = reduced ? 6 : 10;
        for (int i = 0; i < debrisCount; i++)
        {
            int s = seed + i * 47;
            float side = (i & 1) == 0 ? 1f : -1f;
            bool isFeatherSpark = i >= debrisCount / 2;

            if (!isFeatherSpark)
            {
                // Ballistic shattered turf-stone chunks
                float vx = side * (36f + Hash01(s) * (r * 0.72f));
                float vy = -(28f + Hash01(s + 7) * 44f);
                float px = cx + vx * prog;
                float py = groundY - 4f + vy * prog + 76f * prog * prog;
                if (py > groundY + 4f) py = groundY + 2f;
                float sz = prog > 0.78f ? 2f : 4f;
                Box(px, py, sz + 4f, sz + 4f, RubbleInk * fade);
                Box(px, py, sz, sz, (i % 3 == 0 ? RubbleMid : RubbleDark) * fade);
            }
            else
            {
                // Rising golden feather-ember slivers drifting above the wing tips
                float spreadX = side * MathHelper.Lerp(26f, r * 0.94f, Hash01(s + 3) * 0.65f + prog * 0.35f);
                float riseY = 22f + Hash01(s + 11) * (r * 0.56f) + prog * 28f;
                Vector2 pt = new(cx + spreadX, groundY - riseY);
                Box(pt.X, pt.Y, 6f, 4f, inkCol * 0.85f);
                Box(pt.X, pt.Y, 4f, 2f, (i & 2) == 0 ? goldHot : crimHot);
            }
        }
    }

    // =========================================================================
    // 4. Carcharodons: Crushing Armored Void-Shark Jaws (Interlocking Teeth!)
    // =========================================================================
    private static void DrawCarcharodonsVoidJaws(
        Vector2 center, float aimAngle, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.74f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = SharkSlate.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color slateDark = SharkSlate.Dark * bodyMul;
        Color slateMid = SharkSlate.Mid * bodyMul;
        Color boneBright = SharkSlate.Bright * bodyMul;
        Color enamelCore = SharkSlate.Core * coreMul;
        Color tealMid = SharkTeal.Mid * bodyMul;
        Color tealHot = (reduced ? SharkTeal.Bright : SharkTeal.Core) * coreMul;

        // 3-beat bite timing: wide flare (0..0.16) -> violent clamp shut (0.16..0.42) -> locked crunch (0.42..1.0)
        float jawOpen;
        float biteCrunch = 0f;
        if (prog < 0.16f)
        {
            float t = prog / 0.16f;
            jawOpen = MathHelper.Lerp(0.72f, 0.86f, t);
        }
        else if (prog < 0.42f)
        {
            float t = (prog - 0.16f) / 0.26f;
            jawOpen = MathHelper.Lerp(0.86f, 0.12f, t * t * t);
            if (t > 0.75f)
                biteCrunch = (t - 0.75f) / 0.25f;
        }
        else
        {
            float t = (prog - 0.42f) / 0.58f;
            jawOpen = MathHelper.Lerp(0.12f, 0.16f, t);
            biteCrunch = MathHelper.Clamp(1f - t * 2.2f, 0f, 1f);
        }

        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 sidePerp = new(-fwd.Y, fwd.X);
        // Rear jaw hinge anchors back behind center so the jaws lunge & clamp across the target!
        float jawLen = r * 1.18f * (rank >= 3 ? 1.06f : 1f);
        Vector2 hinge = center - fwd * (r * 0.36f);

        const int jawNodes = 5;
        const int teethPerJaw = 5;
        Span<Vector2> jPts = stackalloc Vector2[jawNodes];
        Span<Vector2> tA = stackalloc Vector2[teethPerJaw];
        Span<Vector2> tB = stackalloc Vector2[teethPerJaw];
        Span<Vector2> tTip = stackalloc Vector2[teethPerJaw];

        // Draw Upper (-1) and Lower (+1) Armored Shark Jaws
        for (int jawSide = -1; jawSide <= 1; jawSide += 2)
        {
            float jawAng = aimAngle + jawSide * jawOpen;
            Vector2 jDir = jawAng.ToRotationVector2();
            Vector2 jOut = new Vector2(-jDir.Y, jDir.X) * jawSide; // outward away from mouth
            Vector2 jIn = -jOut;                                   // inward toward bite seam

            // Curved armored jawbone profile: heavy muscular rear -> arching snout -> hooked predator tip
            for (int i = 0; i < jawNodes; i++)
            {
                float u = i / (float)(jawNodes - 1);
                float archOut = MathF.Sin(u * MathHelper.Pi) * (r * 0.22f) - (u * u * r * 0.08f);
                jPts[i] = hinge + jDir * (jawLen * u) + jOut * archOut;
            }

            // Compute 5 interlocking serrated shark teeth along the inner gumline (staggered between upper/lower!)
            float stagger = jawSide < 0 ? 0.0f : 0.06f;
            for (int t = 0; t < teethPerJaw; t++)
            {
                float u = MathHelper.Clamp(0.22f + t * 0.17f + stagger, 0.16f, 0.92f);
                float segF = u * (jawNodes - 1);
                int idx = Math.Clamp((int)segF, 0, jawNodes - 2);
                float frac = segF - idx;
                Vector2 root = Vector2.Lerp(jPts[idx], jPts[idx + 1], frac);
                Vector2 segTan = (jPts[idx + 1] - jPts[idx]).SafeNormalize(jDir);

                float toothW = MathHelper.Lerp(6f, 4.5f, t / (float)(teethPerJaw - 1));
                float toothH = MathHelper.Lerp(16f, 22f, MathF.Sin(u * MathHelper.Pi)) * MathHelper.Lerp(1.0f, 0.72f, prog);
                // Shark teeth hook slightly backward toward the throat!
                tA[t] = root - segTan * toothW;
                tB[t] = root + segTan * toothW;
                tTip[t] = root + jIn * toothH - segTan * (toothW * 0.35f);
            }

            // Pass 0: Unified dark ink outline across teeth + armored jawbone
            for (int t = 0; t < teethPerJaw; t++)
                FillTriOutlined2x2(tA[t], tB[t], tTip[t], 2.2f, inkCol);
            for (int i = 0; i < jawNodes - 1; i++)
            {
                float w0 = MathHelper.Lerp(14f, 6f, i / (float)(jawNodes - 1));
                float w1 = MathHelper.Lerp(14f, 6f, (i + 1) / (float)(jawNodes - 1));
                PlotTaperedStroke(jPts[i], jPts[i + 1], w0, w1, 2f, inkCol);
            }

            // Pass 1: Cool slate tooth roots + deep shark-slate jawbone
            for (int t = 0; t < teethPerJaw; t++)
                FillTri2x2(tA[t], tB[t], tTip[t], slateMid);
            for (int i = 0; i < jawNodes - 1; i++)
            {
                float w0 = MathHelper.Lerp(14f, 6f, i / (float)(jawNodes - 1));
                float w1 = MathHelper.Lerp(14f, 6f, (i + 1) / (float)(jawNodes - 1));
                PlotTaperedStroke(jPts[i], jPts[i + 1], w0, w1, 0f, slateDark);
            }

            // Pass 2: Bone-white serrated enamel tooth blades + mid-grey jaw armor + exile-teal war-markings
            for (int t = 0; t < teethPerJaw; t++)
            {
                Vector2 midRoot = Vector2.Lerp(tA[t], tB[t], 0.45f);
                FillTri2x2(midRoot, tB[t], tTip[t], boneBright);
                Box(tTip[t].X, tTip[t].Y, 2f, 2f, enamelCore);
            }
            for (int i = 0; i < jawNodes - 1; i++)
            {
                float w0 = MathHelper.Lerp(8f, 4f, i / (float)(jawNodes - 1));
                float w1 = MathHelper.Lerp(8f, 4f, (i + 1) / (float)(jawNodes - 1));
                PlotTaperedStroke(jPts[i] + jOut * 2f, jPts[i + 1] + jOut * 2f, w0, w1, 0f, slateMid);
            }
            // Pale bone ridge + Carcharodons exile-teal notch markings along outer snout
            for (int i = 1; i < jawNodes - 1; i++)
            {
                Vector2 mark = jPts[i] + jOut * 3f;
                Box(mark.X, mark.Y, 4f, 4f, tealMid);
                Box(mark.X, mark.Y, 2f, 2f, tealHot);
            }
            Box(jPts[jawNodes - 1].X, jPts[jawNodes - 1].Y, 4f, 4f, boneBright);
        }

        // Bite-Clamp Impact Seam & Lateral Void-Spray Fins when jaws snap shut!
        if (biteCrunch > 0.04f)
        {
            Vector2 seamStart = center - fwd * (r * 0.14f);
            Vector2 seamEnd = center + fwd * (r * 0.88f);
            PlotSteppedBar(seamStart, seamEnd, 4f, 2f, inkCol * biteCrunch);
            PlotSteppedBar(seamStart, seamEnd, 4f, 0f, tealMid * biteCrunch);
            PlotSteppedBar(seamStart + fwd * 8f, seamEnd, 2f, 0f, tealHot * biteCrunch);

            // Lateral crushing spray chevrons erupting outward perpendicular to bite axis
            float sprayDist = MathHelper.Lerp(22f, r * 0.72f, MathF.Min(1f, (prog - 0.34f) * 2.5f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 sRoot = center + fwd * (r * 0.32f) + sidePerp * (side * 12f);
                Vector2 sTip = center + fwd * (r * 0.42f) + sidePerp * (side * sprayDist);
                PlotTaperedStroke(sRoot, sTip, 6f, 2f, 2f, inkCol * biteCrunch);
                PlotTaperedStroke(sRoot, sTip, 4f, 2f, 0f, tealHot * biteCrunch);
            }
        }

        // Cold void-foam droplets spraying off the bite perimeter
        int drops = reduced ? 4 : 7;
        for (int i = 0; i < drops; i++)
        {
            int s = seed + i * 29;
            float spread = HashSigned(s) * 1.15f;
            Vector2 d = (aimAngle + spread).ToRotationVector2();
            float dist = r * (0.68f + 0.34f * Hash01(s + 5)) + prog * 14f;
            Vector2 pt = center + d * dist;
            Box(pt.X, pt.Y, 6f, 6f, inkCol * 0.75f);
            Box(pt.X, pt.Y, 2f, 2f, (i & 1) == 0 ? tealHot : boneBright);
        }
    }

    // =========================================================================
    // 5. Grey Knights: Purifying Aegis Bastion Nova & Cardinal Nemesis Halberds
    // =========================================================================
    private static void DrawGreyKnightsAegisNova(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.75f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = GreyKnightSteel.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color steelDark = GreyKnightSteel.Dark * bodyMul;
        Color steelMid = GreyKnightSteel.Mid * bodyMul;
        Color steelBright = GreyKnightSteel.Bright * bodyMul;
        Color goldDark = TemplarGold.Dark * bodyMul;
        Color goldMid = TemplarGold.Mid * bodyMul;
        Color goldHot = (reduced ? TemplarGold.Bright : TemplarGold.Core) * coreMul;
        Color psyDark = GreyKnightSanctic.Dark * bodyMul;
        Color psyMid = GreyKnightSanctic.Mid * coreMul;
        Color psyHot = (reduced ? GreyKnightSanctic.Bright : GreyKnightSanctic.Core) * coreMul;

        // 1. Four Cardinal Sanctified Nemesis Halberd-Spires (N/S/E/W — interleaving cleanly with 45° force lances!)
        // Hollow inner radius keeps the Grey Knight crystal clear in the center!
        float spireFade = ComputeImpactFade(prog, 0.62f);
        if (spireFade > 0.04f)
        {
            float innerR = MathF.Max(22f, r * MathHelper.Lerp(0.24f, 0.68f, MathF.Pow(prog, 0.82f)));
            float outerR = r * 0.99f;
            if (outerR - innerR > 12f)
            {
                float guardR = MathHelper.Lerp(innerR, outerR, 0.34f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * MathHelper.PiOver2;
                    Vector2 dir = a.ToRotationVector2();
                    Vector2 perp = new(-dir.Y, dir.X);

                    Vector2 pBase = center + dir * innerR;
                    Vector2 pGuard = center + dir * guardR;
                    Vector2 pTip = center + dir * outerR;
                    float bladeW = MathHelper.Lerp(10f, 5f, prog);
                    Vector2 shL = pGuard + perp * bladeW;
                    Vector2 shR = pGuard - perp * bladeW;
                    Vector2 gL = pGuard + perp * (bladeW + 6f);
                    Vector2 gR = pGuard - perp * (bladeW + 6f);

                    // Unified ink outline
                    FillTriOutlined2x2(pBase, shL, pTip, 2.2f, inkCol * spireFade);
                    FillTriOutlined2x2(pBase, shR, pTip, 2.2f, inkCol * spireFade);
                    PlotSteppedBar(gL, gR, 4f, 2f, inkCol * spireFade);

                    // Steel shadow + psychic azure fuller + bright Nemesis edge
                    FillTri2x2(pBase, shL, pTip, steelDark * spireFade);
                    FillTri2x2(pBase, shR, pTip, steelMid * spireFade);
                    PlotSteppedBar(pBase, pTip, 4f, 0f, psyMid * spireFade);
                    PlotSteppedBar(pGuard, pTip, 2f, 0f, psyHot * spireFade);

                    // Sanctified gold halberd crossguard
                    PlotSteppedBar(gL, gR, 4f, 0f, goldDark * spireFade);
                    PlotSteppedBar(gL, gR, 2f, 0f, goldMid * spireFade);
                    Box(pGuard.X, pGuard.Y, 4f, 4f, goldHot * spireFade);
                }
            }
        }

        // 2. Eight Sculpted Armored Aegis Bastion Shield-Plates along exact CurrentRadius (NEVER wireframe circles!)
        const int plateCount = 8;
        float arcSpan = MathHelper.Lerp(0.46f, 0.24f, prog);
        float plateThick = MathHelper.Lerp(10f, 4f, prog) * (rank >= 3 ? 1.1f : 1f);
        Span<Vector2> pts = stackalloc Vector2[5];

        for (int pIdx = 0; pIdx < plateCount; pIdx++)
        {
            if (prog > 0.78f && (pIdx & 1) == 1) continue;
            float midAng = MathHelper.PiOver4 * 0.5f + pIdx * (MathHelper.TwoPi / plateCount);
            float plateR = r * ((pIdx & 1) == 0 ? 0.96f : 0.88f);

            for (int k = 0; k < 5; k++)
            {
                float u = (k / 4f) - 0.5f;
                float th = midAng + u * arcSpan;
                pts[k] = center + th.ToRotationVector2() * plateR;
            }

            Vector2 midDir = midAng.ToRotationVector2();
            Vector2 crestTip = center + midDir * (plateR + MathHelper.Lerp(10f, 4f, prog));
            Vector2 innerFlameA = center + (midAng - arcSpan * 0.34f).ToRotationVector2() * MathF.Max(14f, plateR - 8f);
            Vector2 innerFlameB = center + (midAng + arcSpan * 0.34f).ToRotationVector2() * MathF.Max(14f, plateR - 8f);

            // Pass 0: Ink outline
            for (int k = 0; k < 4; k++)
                PlotSteppedBar(pts[k], pts[k + 1], plateThick, 2f, inkCol);
            PlotSteppedBar(pts[2], crestTip, 4f, 2f, inkCol);

            // Pass 1: Inner purifying sapphire flame lip + Nemesis steel plate body
            PlotSteppedBar(innerFlameA, innerFlameB, 4f, 0f, psyDark * 0.85f);
            PlotSteppedBar(innerFlameA, innerFlameB, 2f, 0f, psyHot * 0.9f);
            for (int k = 0; k < 4; k++)
                PlotSteppedBar(pts[k], pts[k + 1], plateThick, 0f, steelDark);
            PlotSteppedBar(pts[2], crestTip, 4f, 0f, steelMid);

            // Pass 2: Bright Nemesis silver outer face & gold Inquisition shield trim
            for (int k = 0; k < 4; k++)
            {
                Vector2 n = ((pts[k] + pts[k + 1]) * 0.5f - center).SafeNormalize(midDir);
                PlotSteppedBar(pts[k] + n * 2f, pts[k + 1] + n * 2f, MathF.Max(2f, plateThick * 0.45f), 0f, (pIdx & 1) == 0 ? steelBright : goldMid);
            }
            Box(crestTip.X, crestTip.Y, 2f, 2f, (pIdx & 1) == 0 ? psyHot : goldHot);
        }

        // 3. Ascending silver-azure purifying ward motes
        int motes = reduced ? 4 : 8;
        for (int i = 0; i < motes; i++)
        {
            int s = seed + i * 53;
            float a = MathHelper.TwoPi * i / motes + HashSigned(s) * 0.25f;
            float dist = r * (0.70f + 0.28f * Hash01(s + 7)) + prog * 10f;
            Vector2 pt = center + a.ToRotationVector2() * dist - new Vector2(0f, prog * 12f);
            Box(pt.X, pt.Y, 6f, 6f, inkCol * 0.8f);
            Box(pt.X, pt.Y, 2f, 2f, (i & 1) == 0 ? psyHot : goldHot);
        }
    }

    // =========================================================================
    // 6. Imperial Fists: Castellated Gold-and-Iron Phalanx Battlement Repulsor
    // =========================================================================
    private static void DrawImperialFistsBastionRepulsor(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.74f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = ImperialFistGold.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color ironDark = ImperialFistIron.Dark * bodyMul;
        Color ironMid = ImperialFistIron.Mid * bodyMul;
        Color goldDark = ImperialFistGold.Dark * bodyMul;
        Color goldMid = ImperialFistGold.Mid * bodyMul;
        Color goldHot = (reduced ? ImperialFistGold.Bright : ImperialFistGold.Core) * coreMul;

        // 8 heavy castellated siege-wall battlement slabs expanding in an octagonal fortress ring
        const int blocks = 8;
        float thick = MathHelper.Lerp(12f, 6f, prog) * (rank >= 3 ? 1.1f : 1f);
        float halfSpan = MathHelper.Lerp(0.24f, 0.16f, prog);

        for (int i = 0; i < blocks; i++)
        {
            float a = i * MathHelper.PiOver4;
            Vector2 dir = a.ToRotationVector2();
            Vector2 p0 = center + (a - halfSpan).ToRotationVector2() * r;
            Vector2 p1 = center + (a + halfSpan).ToRotationVector2() * r;
            Vector2 mid = center + dir * r;
            // Raised rectangular fortress merlon crenellation tooth on each wall slab
            Vector2 merlon = mid + dir * MathHelper.Lerp(10f, 4f, prog);

            // Ink outline
            PlotSteppedBar(p0, p1, thick, 2f, inkCol);
            PlotSteppedBar(mid, merlon, 8f, 2f, inkCol);

            // Ebony-iron structural base
            PlotSteppedBar(p0, p1, thick, 0f, ironDark);
            PlotSteppedBar(mid, merlon, 8f, 0f, goldDark);

            // Imperial Gold armored front face + bright bevel
            PlotSteppedBar(p0 + dir * 2f, p1 + dir * 2f, MathF.Max(4f, thick - 4f), 0f, goldMid);
            PlotSteppedBar(mid, merlon, 4f, 0f, goldMid);
            Box(merlon.X, merlon.Y, 4f, 2f, goldHot);
            Box(p0.X, p0.Y, 2f, 2f, ironMid);
            Box(p1.X, p1.Y, 2f, 2f, ironMid);
        }
    }

    // =========================================================================
    // 7. Iron Hands: Mechanicus Cog-Teeth & Arc-Capacitor Discharge
    // =========================================================================
    private static void DrawIronHandsCogPulse(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = IronHandsSteel.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color steelDark = IronHandsSteel.Dark * bodyMul;
        Color steelMid = IronHandsSteel.Mid * bodyMul;
        Color steelBright = IronHandsSteel.Bright * bodyMul;
        Color arcMid = IronHandsArc.Mid * coreMul;
        Color arcHot = (reduced ? IronHandsArc.Bright : IronHandsArc.Core) * coreMul;

        // 6 heavy Mechanicus industrial cog-segments rotating deterministically with electric-cyan arcs bridging gaps!
        const int cogs = 6;
        float rot = prog * 0.42f;
        float cogSpan = MathHelper.Lerp(0.42f, 0.26f, prog);
        float thick = MathHelper.Lerp(10f, 4f, prog);

        for (int i = 0; i < cogs; i++)
        {
            float a = rot + i * (MathHelper.TwoPi / cogs);
            Vector2 dir = a.ToRotationVector2();
            Vector2 p0 = center + (a - cogSpan * 0.5f).ToRotationVector2() * r;
            Vector2 p1 = center + (a + cogSpan * 0.5f).ToRotationVector2() * r;
            Vector2 toothBase = center + dir * r;
            Vector2 toothEnd = center + dir * (r + MathHelper.Lerp(10f, 4f, prog));

            // Ink -> dark iron -> brushed steel flange + squared cog tooth
            PlotSteppedBar(p0, p1, thick, 2f, inkCol);
            PlotSteppedBar(toothBase, toothEnd, 8f, 2f, inkCol);
            PlotSteppedBar(p0, p1, thick, 0f, steelDark);
            PlotSteppedBar(toothBase, toothEnd, 8f, 0f, steelMid);
            PlotSteppedBar(p0 + dir * 2f, p1 + dir * 2f, MathF.Max(2f, thick - 6f), 0f, steelBright);
            Box(toothEnd.X, toothEnd.Y, 4f, 4f, arcHot);

            // Jagged bionic cyan arc-bolt bridging to the next cog segment
            if (!reduced || (i & 1) == 0)
            {
                float nextA = rot + ((i + 1) % cogs) * (MathHelper.TwoPi / cogs) - cogSpan * 0.5f;
                Vector2 arcEnd = center + nextA.ToRotationVector2() * r;
                float midGapA = (a + cogSpan * 0.5f + nextA) * 0.5f;
                float zig = HashSigned(seed + i * 19 + (int)(prog * 5f)) * 10f;
                Vector2 arcMidPt = center + midGapA.ToRotationVector2() * (r + zig);

                PlotSteppedBar(p1, arcMidPt, 2f, 2f, inkCol * 0.8f);
                PlotSteppedBar(arcMidPt, arcEnd, 2f, 2f, inkCol * 0.8f);
                PlotSteppedBar(p1, arcMidPt, 2f, 0f, arcMid);
                PlotSteppedBar(arcMidPt, arcEnd, 2f, 0f, arcHot);
            }
        }
    }

    // =========================================================================
    // 8. Raven Guard: Crossing Triple Lightning-Claw Shadow Talons & Feathers
    // =========================================================================
    private static void DrawRavenGuardTalonRupture(
        Vector2 center, float aimAngle, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = RavenShadow.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color darkIndigo = RavenShadow.Dark * bodyMul;
        Color violetMid = RavenShadow.Mid * bodyMul;
        Color silverBright = RavenShadow.Bright * coreMul;
        Color glintCore = (reduced ? RavenShadow.Bright : RavenShadow.Core) * coreMul;

        // Three curved parallel lightning-claw slash arcs tearing diagonally across the corridor midpoint
        float slashAng = aimAngle + 0.52f;
        Vector2 dir = slashAng.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float halfLen = r * 0.94f;

        for (int claw = -1; claw <= 1; claw++)
        {
            float lat = claw * MathHelper.Lerp(14f, 24f, prog);
            float bow = (claw == 0 ? 12f : 8f) * (1f - prog * 0.35f);
            Vector2 p0 = center - dir * (halfLen * 0.92f) + perp * lat;
            Vector2 p1 = center + perp * (lat + bow);
            Vector2 p2 = center + dir * halfLen + perp * (lat - 4f);
            float w = claw == 0 ? MathHelper.Lerp(8f, 4f, prog) : MathHelper.Lerp(6f, 2f, prog);

            PlotTaperedStroke(p0, p1, 2f, w, 2f, inkCol);
            PlotTaperedStroke(p1, p2, w, 2f, 2f, inkCol);
            PlotTaperedStroke(p0, p1, 2f, w, 0f, darkIndigo);
            PlotTaperedStroke(p1, p2, w, 2f, 0f, violetMid);
            PlotSteppedBar(p1, p2, 2f, 0f, claw == 0 ? glintCore : silverBright);
        }

        // Bursts of obsidian crow-feather blades flaring outward at the perimeter
        int feathers = reduced ? 4 : 6;
        for (int i = 0; i < feathers; i++)
        {
            int s = seed + i * 31;
            float a = MathHelper.TwoPi * i / feathers + HashSigned(s) * 0.25f;
            Vector2 d = a.ToRotationVector2();
            Vector2 f0 = center + d * (r * 0.58f);
            Vector2 f1 = center + d * (r * 0.98f);
            PlotTaperedStroke(f0, f1, 6f, 2f, 2f, inkCol);
            PlotTaperedStroke(f0, f1, 4f, 2f, 0f, darkIndigo);
            Box(f1.X, f1.Y, 2f, 2f, silverBright);
        }
    }

    // =========================================================================
    // 9. Night Lords: Bat-Winged Midnight Terror Screech & Jagged Lightning
    // =========================================================================
    private static void DrawNightLordsTerrorShriek(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = NightLordTerror.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color midNight = NightLordTerror.Dark * bodyMul;
        Color flayedRed = NightLordTerror.Mid * bodyMul;
        Color voltBlue = NightLordTerror.Bright * coreMul;
        Color voltCore = (reduced ? NightLordTerror.Bright : NightLordTerror.Core) * coreMul;

        // Bilateral jagged bat-wing terror shock-crests framing the ambush (hollow center!)
        float innerR = MathHelper.Lerp(18f, r * 0.42f, prog);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 wingRoot = center + new Vector2(side * innerR, -6f);
            Vector2 wingPeak = center + new Vector2(side * (r * 0.76f), -r * 0.48f);
            Vector2 wingTip = center + new Vector2(side * (r * 0.98f), -r * 0.14f);
            Vector2 wingLow = center + new Vector2(side * (r * 0.72f), r * 0.32f);

            // Pass 0: Heavy midnight ink frame
            PlotTaperedStroke(wingRoot, wingPeak, 8f, 6f, 2f, inkCol);
            PlotTaperedStroke(wingPeak, wingTip, 6f, 2f, 2f, inkCol);
            PlotTaperedStroke(wingPeak, wingLow, 4f, 2f, 2f, inkCol);

            // Pass 1: Midnight blue bat-wing ribs + flayed crimson inner hooks
            PlotTaperedStroke(wingRoot, wingPeak, 8f, 6f, 0f, midNight);
            PlotTaperedStroke(wingPeak, wingTip, 6f, 2f, 0f, flayedRed);
            PlotTaperedStroke(wingPeak, wingLow, 4f, 2f, 0f, flayedRed);

            // Pass 2: Jagged terror-lightning highlight crawling along the upper rib
            PlotSteppedBar(wingRoot, wingPeak, 2f, 0f, voltBlue);
            Box(wingPeak.X, wingPeak.Y, 4f, 4f, voltCore);
            Box(wingTip.X, wingTip.Y, 2f, 2f, voltCore);
        }

        // Cracked sapphire Nostraman fear-lightning arcs around the outer perimeter
        int bolts = reduced ? 3 : 5;
        int qTick = (int)(prog * 6f);
        for (int i = 0; i < bolts; i++)
        {
            float a0 = i * (MathHelper.TwoPi / bolts) + 0.35f;
            float a1 = a0 + 0.56f;
            Vector2 p0 = center + a0.ToRotationVector2() * (r * 0.86f);
            Vector2 p2 = center + a1.ToRotationVector2() * (r * 0.86f);
            float zig = HashSigned(seed + i * 37 + qTick * 11) * 14f;
            Vector2 p1 = center + ((a0 + a1) * 0.5f).ToRotationVector2() * (r * 0.86f + zig);

            PlotSteppedBar(p0, p1, 4f, 2f, inkCol * 0.85f);
            PlotSteppedBar(p1, p2, 4f, 2f, inkCol * 0.85f);
            PlotSteppedBar(p0, p1, 2f, 0f, voltBlue);
            PlotSteppedBar(p1, p2, 2f, 0f, voltCore);
        }
    }

    // =========================================================================
    // 10. Blood Ravens: Librarius Psychic Astrolabe Scry-Brackets (Wide 235px)
    // =========================================================================
    private static void DrawBloodRavensScryWave(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.74f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = BloodRavenScry.Ink * (fade * MathHelper.Lerp(0.94f, 0.80f, night));
        Color crimDark = BloodRavenScry.Dark * bodyMul;
        Color parchMid = BloodRavenScry.Mid * bodyMul;
        Color amberBright = BloodRavenScry.Bright * coreMul;
        Color amberCore = (reduced ? BloodRavenScry.Bright : BloodRavenScry.Core) * coreMul;

        // 6 gothic astrolabe caliper-brackets expanding crisply without visually flooding the wide 235px span
        const int brackets = 6;
        float rot = prog * 0.30f;
        float span = MathHelper.Lerp(0.30f, 0.16f, prog);

        for (int i = 0; i < brackets; i++)
        {
            float a = rot + i * (MathHelper.TwoPi / brackets);
            Vector2 dir = a.ToRotationVector2();
            Vector2 p0 = center + (a - span).ToRotationVector2() * r;
            Vector2 pMid = center + dir * (r + 4f);
            Vector2 p1 = center + (a + span).ToRotationVector2() * r;
            Vector2 tickIn = center + dir * MathF.Max(20f, r - 14f);

            // Unified ink
            PlotSteppedBar(p0, pMid, 6f, 2f, inkCol);
            PlotSteppedBar(pMid, p1, 6f, 2f, inkCol);
            PlotSteppedBar(tickIn, pMid, 4f, 2f, inkCol);

            // Crimson-parchment caliper body + amber psychic rune core
            PlotSteppedBar(p0, pMid, 6f, 0f, crimDark);
            PlotSteppedBar(pMid, p1, 6f, 0f, crimDark);
            PlotSteppedBar(p0, pMid, 2f, 0f, parchMid);
            PlotSteppedBar(pMid, p1, 2f, 0f, parchMid);
            PlotSteppedBar(tickIn, pMid, 2f, 0f, amberBright);
            Box(pMid.X, pMid.Y, 4f, 4f, amberCore);
        }
    }

    // =========================================================================
    // 11. Word Bearers: Eight-Pointed Chaos Runic Detonation
    // =========================================================================
    private static void DrawWordBearersLitanyDetonation(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = WordBearerRite.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color darkCol = WordBearerRite.Dark * bodyMul;
        Color midCol = WordBearerRite.Mid * bodyMul;
        Color hotCol = WordBearerRite.Bright * coreMul;
        Color coreCol = (reduced ? WordBearerRite.Bright : WordBearerRite.Core) * coreMul;

        // 8 radial Chaos-Star barbed spikes expanding from a hollow inner rim
        float innerR = MathF.Max(16f, r * MathHelper.Lerp(0.22f, 0.66f, prog));
        for (int i = 0; i < 8; i++)
        {
            bool major = (i & 1) == 0;
            if (reduced && !major && prog > 0.55f) continue;

            float a = i * MathHelper.PiOver4 + prog * 0.24f;
            Vector2 dir = a.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            float tipR = r * (major ? 1.0f : 0.82f);
            if (tipR - innerR < 8f) continue;

            Vector2 p0 = center + dir * innerR;
            Vector2 pTip = center + dir * tipR;
            Vector2 barbRoot = center + dir * (tipR - 12f);
            Vector2 barbL = barbRoot + perp * (major ? 8f : 5f);
            Vector2 barbR = barbRoot - perp * (major ? 8f : 5f);

            PlotTaperedStroke(p0, pTip, major ? 8f : 6f, 2f, 2f, inkCol);
            PlotSteppedBar(barbL, pTip, 2f, 2f, inkCol);
            PlotSteppedBar(barbR, pTip, 2f, 2f, inkCol);

            PlotTaperedStroke(p0, pTip, major ? 8f : 6f, 2f, 0f, darkCol);
            PlotSteppedBar(barbL, pTip, 2f, 0f, midCol);
            PlotSteppedBar(barbR, pTip, 2f, 0f, midCol);
            PlotSteppedBar(Vector2.Lerp(p0, pTip, 0.35f), pTip, 2f, 0f, major ? coreCol : hotCol);
        }
    }

    // =========================================================================
    // 12. Iron Warriors: Hazard-Striped Siege Shell Shrapnel & Concussion Blast
    // =========================================================================
    private static void DrawIronWarriorsSiegeBlast(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = IronWarriorSiege.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color ironDark = IronWarriorSiege.Dark * bodyMul;
        Color hazardYellow = IronWarriorSiege.Mid * bodyMul;
        Color fireBright = IronWarriorSiege.Bright * coreMul;
        Color fireCore = (reduced ? IronWarriorSiege.Bright : IronWarriorSiege.Core) * coreMul;

        // 6 heavy industrial shrapnel blast-fins + hazard-chevron plates blasting outward
        const int fins = 6;
        for (int i = 0; i < fins; i++)
        {
            int s = seed + i * 29;
            float a = i * (MathHelper.TwoPi / fins) + HashSigned(s) * 0.16f;
            Vector2 dir = a.ToRotationVector2();
            float r0 = r * MathHelper.Lerp(0.24f, 0.68f, prog);
            float r1 = r * (0.86f + 0.14f * Hash01(s + 5));
            Vector2 p0 = center + dir * r0;
            Vector2 p1 = center + dir * r1;

            PlotTaperedStroke(p0, p1, 10f, 4f, 2f, inkCol);
            PlotTaperedStroke(p0, p1, 10f, 4f, 0f, (i & 1) == 0 ? ironDark : hazardYellow);
            PlotSteppedBar(p0, Vector2.Lerp(p0, p1, 0.68f), 4f, 0f, fireBright);
            Box(p0.X, p0.Y, 4f, 4f, fireCore);
        }

        // Flying dark-iron artillery shrapnel chips & concussive smoke puffs
        int chips = reduced ? 5 : 9;
        for (int i = 0; i < chips; i++)
        {
            int s = seed + i * 43;
            float a = MathHelper.TwoPi * i / chips + HashSigned(s) * 0.25f;
            float dist = r * (0.64f + 0.36f * Hash01(s + 7)) + prog * 14f;
            Vector2 pt = center + a.ToRotationVector2() * dist;
            float sz = prog > 0.72f ? 2f : 4f;
            Box(pt.X, pt.Y, sz + 4f, sz + 4f, inkCol);
            Box(pt.X, pt.Y, sz, sz, (i % 3 == 0 ? hazardYellow : ironDark));
        }
    }

    // =========================================================================
    // 13. Dark Angels: Unstable Emerald Plasma Vent Corona & Bone Shards
    // =========================================================================
    private static void DrawDarkAngelsPlasmaBurst(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = DarkAngelPlasma.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color calibanDark = DarkAngelPlasma.Dark * bodyMul;
        Color plasmaMid = DarkAngelPlasma.Mid * bodyMul;
        Color plasmaBright = DarkAngelPlasma.Bright * coreMul;
        Color plasmaCore = (reduced ? DarkAngelPlasma.Bright : DarkAngelPlasma.Core) * coreMul;
        Color boneTrim = new Color(216, 204, 168) * bodyMul;

        // 6 jagged emerald plasma-vent flares + alternating Deathwing bone-ivory chevron plates
        const int flares = 6;
        for (int i = 0; i < flares; i++)
        {
            float a = i * (MathHelper.TwoPi / flares) + MathHelper.PiOver4 * 0.5f;
            Vector2 dir = a.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            float innerR = r * MathHelper.Lerp(0.28f, 0.68f, prog);
            Vector2 p0 = center + dir * innerR;
            Vector2 pTip = center + dir * r;
            Vector2 wL = center + dir * (r * 0.78f) + perp * 10f;
            Vector2 wR = center + dir * (r * 0.78f) - perp * 10f;

            FillTriOutlined2x2(wL, wR, pTip, 2.2f, inkCol);
            PlotSteppedBar(p0, pTip, 6f, 2f, inkCol);

            FillTri2x2(wL, wR, pTip, (i & 1) == 0 ? calibanDark : boneTrim);
            PlotSteppedBar(p0, pTip, 4f, 0f, plasmaMid);
            PlotSteppedBar(Vector2.Lerp(p0, pTip, 0.4f), pTip, 2f, 0f, plasmaCore);
            Box(pTip.X, pTip.Y, 4f, 4f, plasmaBright);
        }
    }

    // =========================================================================
    // 14. Alpha Legion: Shattering Hex-Scale Hydra EMP Mirage Shards
    // =========================================================================
    private static void DrawAlphaLegionHydraEmp(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = AlphaHydra.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color hydraDark = AlphaHydra.Dark * bodyMul;
        Color hydraMid = AlphaHydra.Mid * bodyMul;
        Color empHot = (reduced ? AlphaHydra.Bright : AlphaHydra.Core) * coreMul;

        // 6 diamond hydra-scale mirage plates shattering outward with horizontal digital EMP shear bars
        const int scales = 6;
        for (int i = 0; i < scales; i++)
        {
            float a = i * (MathHelper.TwoPi / scales) + prog * 0.25f;
            Vector2 dir = a.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 sc = center + dir * (r * 0.86f);
            float sz = MathHelper.Lerp(12f, 6f, prog);

            Vector2 vOut = sc + dir * sz;
            Vector2 vIn = sc - dir * (sz * 0.75f);
            Vector2 vL = sc + perp * (sz * 0.85f);
            Vector2 vR = sc - perp * (sz * 0.85f);

            FillTriOutlined2x2(vOut, vL, vR, 2.2f, inkCol);
            FillTriOutlined2x2(vIn, vL, vR, 2.2f, inkCol);
            FillTri2x2(vOut, vL, vR, hydraMid);
            FillTri2x2(vIn, vL, vR, hydraDark);
            Box(vOut.X, vOut.Y, 2f, 2f, empHot);

            // Crisp horizontal EMP glitch-shear tick beside every second scale
            if (!reduced || (i & 1) == 0)
            {
                float glitchX = sc.X + HashSigned(seed + i * 17 + (int)(prog * 4f)) * 6f;
                Box(glitchX, sc.Y, 12f, 2f, empHot * 0.85f);
            }
        }
    }

    // =========================================================================
    // 15. Deathwatch: Inquisition Silver-Black Ordnance Splash
    // =========================================================================
    private static void DrawDeathwatchOrdnanceSplash(
        Vector2 center, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = DeathwatchOrdnance.Ink * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color ceramite = DeathwatchOrdnance.Dark * bodyMul;
        Color silver = DeathwatchOrdnance.Mid * bodyMul;
        Color incendiary = DeathwatchOrdnance.Bright * coreMul;
        Color hotCore = (reduced ? DeathwatchOrdnance.Bright : DeathwatchOrdnance.Core) * coreMul;

        // 4 cruciform silver-ceramite tactical blast chevrons + incendiary diagonal shrapnel darts
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathHelper.PiOver2 + MathHelper.PiOver4;
            Vector2 dir = a.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 tip = center + dir * r;
            Vector2 wL = center + dir * (r * 0.74f) + perp * 14f;
            Vector2 wR = center + dir * (r * 0.74f) - perp * 14f;

            PlotSteppedBar(wL, tip, 6f, 2f, inkCol);
            PlotSteppedBar(wR, tip, 6f, 2f, inkCol);
            PlotSteppedBar(wL, tip, 6f, 0f, ceramite);
            PlotSteppedBar(wR, tip, 6f, 0f, silver);
            PlotSteppedBar(Vector2.Lerp(wL, tip, 0.4f), tip, 2f, 0f, incendiary);
            Box(tip.X, tip.Y, 4f, 4f, hotCore);
        }
    }

    // =========================================================================
    // 16. Fallback: Sculpted Gothic Armored Shock-Plates (Zero Concentric Rings)
    // =========================================================================
    private static void DrawGenericGothicClash(
        Vector2 center, LegionProfile profile, int rank, float prog, float r,
        int seed, bool reduced, float flash, float night)
    {
        float fade = ComputeImpactFade(prog, 0.72f);
        if (fade <= 0.03f) return;

        float bodyMul = BodyAlpha(fade, night);
        float coreMul = CoreAlpha(fade, flash, night);
        Color inkCol = new Color(16, 14, 24) * (fade * MathHelper.Lerp(0.96f, 0.84f, night));
        Color darkCol = Color.Lerp(profile.Primary, Color.Black, 0.28f) * bodyMul;
        Color midCol = profile.Secondary * bodyMul;
        Color hotCol = (reduced ? profile.Accent : Color.Lerp(profile.Accent, Color.White, 0.35f)) * coreMul;

        const int plates = 6;
        float span = MathHelper.Lerp(0.42f, 0.22f, prog);
        float thick = MathHelper.Lerp(10f, 4f, prog);

        for (int i = 0; i < plates; i++)
        {
            float a = i * (MathHelper.TwoPi / plates) + prog * 0.2f;
            Vector2 dir = a.ToRotationVector2();
            Vector2 p0 = center + (a - span * 0.5f).ToRotationVector2() * r;
            Vector2 p1 = center + (a + span * 0.5f).ToRotationVector2() * r;
            Vector2 crest = center + dir * (r + 8f * (1f - prog * 0.5f));

            PlotSteppedBar(p0, p1, thick, 2f, inkCol);
            PlotSteppedBar(center + dir * r, crest, 4f, 2f, inkCol);
            PlotSteppedBar(p0, p1, thick, 0f, darkCol);
            PlotSteppedBar(p0 + dir * 2f, p1 + dir * 2f, MathF.Max(2f, thick - 6f), 0f, midCol);
            PlotSteppedBar(center + dir * r, crest, 2f, 0f, hotCol);
        }
    }

    // =========================================================================
    // Low-Level Strict 2x2 Grid Primitives (Zero Rotation, Zero Heap Allocation)
    // =========================================================================
    private static float ComputeImpactFade(float prog, float holdPoint)
    {
        if (prog <= holdPoint) return 1f;
        float t = (prog - holdPoint) / MathF.Max(0.05f, 1f - holdPoint);
        return MathHelper.Clamp(1f - t * t, 0f, 1f);
    }

    private static float ComputeNightFactor()
    {
        Color sky = Main.ColorOfTheSkies;
        float luma = (sky.R * 0.299f + sky.G * 0.587f + sky.B * 0.114f) / 255f;
        return MathHelper.Clamp((0.56f - luma) / 0.44f, 0f, 1f);
    }

    private static float BodyAlpha(float fade, float night)
        => fade * MathHelper.Lerp(1f, 0.90f, night);

    private static float CoreAlpha(float fade, float flash, float night)
        => fade * MathHelper.Lerp(0.58f, 1f, flash) * MathHelper.Lerp(1f, 0.86f, night);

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

        float stepLen = MathF.Max(3f, SnapEven(thick) * 0.62f);
        int steps = Math.Clamp((int)MathF.Ceiling(dist / stepLen), 1, 16);

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Box(a.X + dx * t, a.Y + dy * t, size, size, color);
        }
    }

    private static void PlotTaperedStroke(Vector2 a, Vector2 b, float thickA, float thickB, float pad, Color color)
    {
        if (color.A == 0) return;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float minT = MathF.Max(2f, MathF.Min(thickA, thickB));

        if (dist < 2f)
        {
            float sz = SnapEven(MathF.Max(thickA, thickB)) + pad * 2f;
            Box(a.X, a.Y, sz, sz, color);
            return;
        }

        float stepLen = MathF.Max(3f, minT * 0.65f);
        int steps = Math.Clamp((int)MathF.Ceiling(dist / stepLen), 1, 16);

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float sz = SnapEven(MathHelper.Lerp(thickA, thickB, t)) + pad * 2f;
            Box(a.X + dx * t, a.Y + dy * t, sz, sz, color);
        }
    }

    // Expands triangle vertices outward from centroid by expandPx for a crisp unified 2x2 ink outline
    private static void FillTriOutlined2x2(Vector2 a, Vector2 b, Vector2 c, float expandPx, Color color)
    {
        if (color.A == 0) return;
        Vector2 g = (a + b + c) * (1f / 3f);
        Vector2 ea = a + (a - g).SafeNormalize(Vector2.UnitY) * expandPx;
        Vector2 eb = b + (b - g).SafeNormalize(Vector2.UnitX) * expandPx;
        Vector2 ec = c + (c - g).SafeNormalize(-Vector2.UnitX) * expandPx;
        FillTri2x2(ea, eb, ec, color);
    }

    // Exact non-overlapping 2x2 horizontal scanline triangle rasterizer (zero heap allocations, row-capped)
    private static void FillTri2x2(Vector2 v0, Vector2 v1, Vector2 v2, Color color)
    {
        if (color.A == 0) return;
        float minY = MathF.Min(v0.Y, MathF.Min(v1.Y, v2.Y));
        float maxY = MathF.Max(v0.Y, MathF.Max(v1.Y, v2.Y));
        float yStart = Snap2(minY);
        float yEnd = Snap2(maxY) + 2f;
        float spanY = yEnd - yStart;
        if (spanY < 2f) return;

        float stepY = spanY > 140f ? 6f : (spanY > 64f ? 4f : 2f);
        int guard = 0;

        for (float y = yStart; y < yEnd && guard < 40; y += stepY, guard++)
        {
            float sy = y + stepY * 0.5f;
            float xMin = float.MaxValue;
            float xMax = float.MinValue;

            SampleEdge(v0, v1, sy, ref xMin, ref xMax);
            SampleEdge(v1, v2, sy, ref xMin, ref xMax);
            SampleEdge(v2, v0, sy, ref xMin, ref xMax);

            if (xMax < xMin) continue;
            float sx0 = Snap2(xMin);
            float sx1 = Snap2(xMax + 1.5f);
            float w = MathF.Max(2f, sx1 - sx0);
            RawRectWorld(sx0, y, w, stepY, color);
        }
    }

    private static void SampleEdge(Vector2 a, Vector2 b, float sy, ref float xMin, ref float xMax)
    {
        if ((a.Y <= sy && b.Y > sy) || (b.Y <= sy && a.Y > sy))
        {
            float t = (sy - a.Y) / (b.Y - a.Y);
            float ix = a.X + (b.X - a.X) * t;
            if (ix < xMin) xMin = ix;
            if (ix > xMax) xMax = ix;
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
