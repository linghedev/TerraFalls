using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Code-native procedural stained-glass Rose Window mandala &amp; colossal veiled porcelain visage
/// for the Velvet Nave sky. Pre-bakes upsampled 2x logical-pixel Texture2D layers once on the
/// client graphics device for economical drawing, crisp Terraria 2-4px pixel clusters, animated
/// shimmer, and safe main-thread disposal on mod unload.
/// Zero SpriteBatch.Begin/End; zero per-frame heap allocations; Main.dedServ safe.
/// </summary>
internal static class VelvetGlass
{
    private const int RoseLogicalSize = 172;
    private const int RoseHalf = RoseLogicalSize / 2;
    private const int RoseBakeScale = 2; // 344x344 physical px -> razor-sharp 2-4px clusters even under linear filtering

    private const int FaceLogicalW = 136;
    private const int FaceLogicalH = 156;
    private const int FaceBakeScale = 2; // 272x312 physical px

    private const int SealLogicalSize = 26;
    private const int SealBakeScale = 2; // 52x52 physical px

    // Cached GPU textures (client-only, disposed via Release() on Unload)
    private static Texture2D _visageTex;
    private static Texture2D _visageGlowTex;
    private static Texture2D _roseLeftTex;
    private static Texture2D _roseRightTex;
    private static Texture2D _roseGlowLeftTex;
    private static Texture2D _roseGlowRightTex;
    private static Texture2D _shimmerTex;
    private static Texture2D _sealIntactTex;
    private static Texture2D _sealBrokenTex;
    private static bool _ready;

    // Curated stained-glass & porcelain palette (strict 3-value clusters + silver/gold leading)
    private static readonly Color InkVoid = new(10, 7, 18);
    private static readonly Color LeadDark = new(18, 13, 30);
    private static readonly Color LeadMid = new(44, 36, 62);

    private static readonly Color SilverDark = new(90, 96, 124);
    private static readonly Color SilverMid = new(166, 174, 204);
    private static readonly Color SilverBright = new(230, 236, 250);

    private static readonly Color GoldDark = new(106, 72, 26);
    private static readonly Color GoldMid = new(190, 142, 56);
    private static readonly Color GoldBright = new(248, 214, 124);
    private static readonly Color GoldSpec = new(255, 246, 206);

    private static readonly Color VioletDeep = new(52, 20, 96);
    private static readonly Color VioletMid = new(118, 46, 194);
    private static readonly Color VioletLit = new(188, 114, 248);

    private static readonly Color RoseDeep = new(134, 22, 76);
    private static readonly Color RoseMid = new(214, 48, 132);
    private static readonly Color RoseLit = new(255, 118, 196);
    private static readonly Color RoseBlush = new(255, 202, 232);

    private static readonly Color CyanDeep = new(20, 76, 120);
    private static readonly Color CyanMid = new(48, 162, 214);
    private static readonly Color CyanLit = new(132, 234, 255);
    private static readonly Color CyanSpec = new(220, 250, 255);

    private static readonly Color PorcelainDark = new(106, 100, 136);
    private static readonly Color PorcelainMid = new(186, 180, 210);
    private static readonly Color PorcelainBright = new(238, 234, 248);
    private static readonly Color PorcelainSpec = new(255, 253, 255);

    private static readonly Color VeilDark = new(16, 11, 28);
    private static readonly Color VeilMid = new(36, 22, 62);
    private static readonly Color VeilLit = new(70, 44, 108);

    /// <summary>
    /// Thread-safe disposal of all cached GPU textures on mod unload.
    /// </summary>
    internal static void Release()
    {
        Texture2D t0 = _visageTex;
        Texture2D t1 = _visageGlowTex;
        Texture2D t2 = _roseLeftTex;
        Texture2D t3 = _roseRightTex;
        Texture2D t4 = _roseGlowLeftTex;
        Texture2D t5 = _roseGlowRightTex;
        Texture2D t6 = _shimmerTex;
        Texture2D t7 = _sealIntactTex;
        Texture2D t8 = _sealBrokenTex;

        _visageTex = _visageGlowTex = null;
        _roseLeftTex = _roseRightTex = null;
        _roseGlowLeftTex = _roseGlowRightTex = null;
        _shimmerTex = null;
        _sealIntactTex = _sealBrokenTex = null;
        _ready = false;

        if (Main.dedServ)
            return;

        if (t0 == null && t1 == null && t2 == null && t3 == null && t4 == null &&
            t5 == null && t6 == null && t7 == null && t8 == null)
            return;

        Main.QueueMainThreadAction(() =>
        {
            DisposeOne(t0);
            DisposeOne(t1);
            DisposeOne(t2);
            DisposeOne(t3);
            DisposeOne(t4);
            DisposeOne(t5);
            DisposeOne(t6);
            DisposeOne(t7);
            DisposeOne(t8);
        });
    }

    private static void DisposeOne(Texture2D tex)
    {
        if (tex != null && !tex.IsDisposed)
            tex.Dispose();
    }

    private static bool EnsureTextures()
    {
        if (Main.dedServ)
            return false;

        if (_ready &&
            _visageTex is { IsDisposed: false } &&
            _visageGlowTex is { IsDisposed: false } &&
            _roseLeftTex is { IsDisposed: false } &&
            _roseRightTex is { IsDisposed: false } &&
            _roseGlowLeftTex is { IsDisposed: false } &&
            _roseGlowRightTex is { IsDisposed: false } &&
            _shimmerTex is { IsDisposed: false } &&
            _sealIntactTex is { IsDisposed: false } &&
            _sealBrokenTex is { IsDisposed: false })
        {
            return true;
        }

        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed)
            return false;

        Release();
        BuildVisageTextures(gd);
        BuildRoseWindowTextures(gd);
        BuildSealTextures(gd);
        _ready = true;
        return true;
    }

    // =========================================================================
    // Public Sky Drawing Entrypoint (called from VelvetSky.Draw)
    // =========================================================================
    internal static void DrawRoseSky(
        SpriteBatch sb,
        VelvetSystem sys,
        Vector2 roseCenter,
        float maxR,
        float rot,
        float bloom,
        float k,
        float step,
        bool reduced,
        float flash,
        bool shattered,
        float splitGap)
    {
        if (Main.dedServ || sb == null || bloom <= 0.02f || k <= 0.005f)
            return;
        if (!EnsureTextures())
            return;

        float age = sys.TotalAge;
        float beatPhase = (age % VelvetConst.BeatPeriodTicks) / (float)VelvetConst.BeatPeriodTicks;
        float beat = 0.5f + 0.5f * MathF.Sin(beatPhase * MathHelper.TwoPi);
        float slowWave = 0.5f + 0.5f * MathF.Sin(age * 0.035f);

        // Compute scale so logical radius 82 maps cleanly to maxR (snapped to clean visual scale)
        float roseTexScale = maxR / (82f * RoseBakeScale);
        float faceTexScale = (maxR * 1.16f) / (76f * FaceBakeScale);

        // 1. Subtle cathedral stained-glass atmospheric backlight halo & vaulted light rays behind the Rose
        DrawCathedralHaloRays(sb, roseCenter, maxR, rot, age, k, step, reduced, flash, shattered);

        // 2. Reality-sundering jagged violet/rose/cyan sky fault-lines in Phase III/IV
        if (sys.SpaceStrain > 0.15f && !shattered)
        {
            int cracks = reduced ? 4 : 8;
            for (int i = 0; i < cracks; i++)
            {
                float ang = i * (MathHelper.TwoPi / cracks) - rot * 0.55f;
                Vector2 dir = ang.ToRotationVector2();
                Vector2 perp = new(-dir.Y, dir.X);
                Vector2 p0 = roseCenter + dir * (maxR * 0.94f);
                Vector2 pMid = roseCenter + dir * (maxR * 1.40f) + perp * (VelvetConst.HashSigned(i * 23 + (sys.TotalAge / 10)) * 12f);
                Vector2 p1 = roseCenter + dir * (maxR * 1.92f);
                Color crackCol = (i % 3) switch
                {
                    0 => RoseLit,
                    1 => CyanLit,
                    _ => VioletLit
                };
                float crackA = (0.48f * sys.SpaceStrain * k * flash);
                VelvetArt.ScreenLine(sb, p0, pMid, step * 2f, LeadDark * (0.62f * k));
                VelvetArt.ScreenLine(sb, p0, pMid, step, crackCol * crackA);
                VelvetArt.ScreenLine(sb, pMid, p1, step, crackCol * (crackA * 0.58f));
            }
        }

        // 3. Mysterious Giant Original Masked Face looming behind the Rose Window
        //    Subtle through the translucent panes when intact; emerges vividly as seals break or glass cleaves!
        float revealFactor = shattered
            ? MathHelper.Lerp(0.75f, 1f, VelvetConst.SmoothStep(0f, 55f, sys.GrandStrikeTick + (sys.Phase == VelvetPhase.Won ? 60 : 0)))
            : MathHelper.Clamp(0.46f + sys.SpaceStrain * 0.24f + sys.SealsBroken * 0.10f, 0.42f, 0.92f);

        float breatheY = MathF.Floor((MathF.Sin(age * 0.028f) * 4f + (beat - 0.5f) * 2f) / step) * step;
        Vector2 facePos = new(roseCenter.X, roseCenter.Y - maxR * 0.04f + breatheY);
        Vector2 faceOrigin = new(_visageTex.Width * 0.5f, _visageTex.Height * 0.5f);

        Color visageTint = Color.Lerp(new Color(172, 162, 206), Color.White, revealFactor) * (revealFactor * k * 0.94f);
        sb.Draw(_visageTex, facePos, null, visageTint, 0f, faceOrigin, faceTexScale, SpriteEffects.None, 0f);

        // Ethereal eye & crown filigree glow on the giant masked face (additive via A=0, preserving cyan eyes & rose tears)
        Color faceGlowTint = shattered
            ? Color.Lerp(GoldSpec, Color.White, 0.25f)
            : Color.Lerp(Color.White, Color.Lerp(CyanLit, RoseLit, beat), 0.24f);
        float faceGlowStrength = (reduced ? 0.36f : 0.76f) * (0.58f + 0.42f * beat) * revealFactor * k * flash;
        sb.Draw(_visageGlowTex, facePos, null, Additive(faceGlowTint, faceGlowStrength), 0f, faceOrigin, faceTexScale, SpriteEffects.None, 0f);

        // 4. Intricate Gothic Stained-Glass Rose Window Mandala (left & right cleavable halves)
        float sealDim = sys.Phase == VelvetPhase.Phase4 ? MathHelper.Clamp(1f - sys.SealsBroken * 0.11f, 0.62f, 1f) : 1f;
        float glassAlpha = (shattered ? 0.84f : 0.95f) * sealDim * k;

        // When shattered, stop spinning sharply and drift apart with a subtle tilted cleave angle
        float cleaveTilt = shattered ? MathHelper.Lerp(0f, 0.11f, splitGap / 38f) : 0f;
        float glassRot = shattered ? rot * 0.15f : rot;
        Vector2 roseOrigin = new(_roseLeftTex.Width * 0.5f, _roseLeftTex.Height * 0.5f);
        Vector2 leftPos = roseCenter + new Vector2(-splitGap, splitGap * 0.14f);
        Vector2 rightPos = roseCenter + new Vector2(splitGap, -splitGap * 0.10f);

        Color bodyTint = Color.White * glassAlpha;
        sb.Draw(_roseLeftTex, leftPos, null, bodyTint, glassRot - cleaveTilt, roseOrigin, roseTexScale, SpriteEffects.None, 0f);
        sb.Draw(_roseRightTex, rightPos, null, bodyTint, glassRot + cleaveTilt, roseOrigin, roseTexScale, SpriteEffects.None, 0f);

        // Luminous stained-glass backlighting pulse (preserves per-pane violet/rose/cyan jewel radiance, A=0 additive)
        Color glassGlowTint = shattered
            ? Color.Lerp(GoldBright, Color.White, 0.25f)
            : Color.Lerp(Color.White, Color.Lerp(RoseBlush, CyanSpec, slowWave), 0.22f);
        float glassGlowA = (reduced ? 0.22f : 0.48f) * (0.70f + 0.30f * beat) * sealDim * k * flash;
        sb.Draw(_roseGlowLeftTex, leftPos, null, Additive(glassGlowTint, glassGlowA), glassRot - cleaveTilt, roseOrigin, roseTexScale, SpriteEffects.None, 0f);
        sb.Draw(_roseGlowRightTex, rightPos, null, Additive(glassGlowTint, glassGlowA), glassRot + cleaveTilt, roseOrigin, roseTexScale, SpriteEffects.None, 0f);

        // 5. Animated Stained-Glass Shimmer Sweeps (twinkling pixel-cluster glints across panes)
        if (!reduced)
        {
            float shimmerA1 = (0.34f + 0.30f * MathF.Sin(age * 0.065f)) * k * flash * sealDim;
            float shimmerA2 = (0.28f + 0.26f * MathF.Cos(age * 0.048f + 1.4f)) * k * flash * sealDim;
            Color shimCol1 = Color.Lerp(CyanSpec, RoseBlush, slowWave);
            Color shimCol2 = Color.Lerp(GoldSpec, CyanLit, 1f - slowWave);
            if (!shattered)
            {
                sb.Draw(_shimmerTex, roseCenter, null, Additive(shimCol1, shimmerA1), glassRot, roseOrigin, roseTexScale, SpriteEffects.None, 0f);
                sb.Draw(_shimmerTex, roseCenter, null, Additive(shimCol2, shimmerA2), -glassRot * 0.5f + 0.39f, roseOrigin, roseTexScale * 0.94f, SpriteEffects.None, 0f);
            }
            else
            {
                // Golden fracture edge shimmer when cleaved
                sb.Draw(_shimmerTex, leftPos, null, Additive(GoldSpec, shimmerA1 * 0.7f), glassRot - cleaveTilt, roseOrigin, roseTexScale, SpriteEffects.None, 0f);
                sb.Draw(_shimmerTex, rightPos, null, Additive(GoldSpec, shimmerA1 * 0.7f), glassRot + cleaveTilt, roseOrigin, roseTexScale, SpriteEffects.None, 0f);
                DrawShatteredShards(sb, roseCenter, maxR, splitGap, age, k, step, flash);
            }
        }
        else if (!shattered)
        {
            // Calm, steady shimmer accent in Reduced Effects mode
            sb.Draw(_shimmerTex, roseCenter, null, Additive(CyanSpec, 0.20f * k * flash), glassRot, roseOrigin, roseTexScale, SpriteEffects.None, 0f);
        }

        // 6. Phase IV: Fractured Seal Sector Cracks + Converging Annihilation Astrolabe Ring + 3 Gothic Seal Medallions
        if (sys.Phase is VelvetPhase.ToPhase4 or VelvetPhase.Phase4 && !shattered)
        {
            DrawPhase4SealsAndCountdown(sb, sys, roseCenter, maxR, rot, k, step, beat, flash);
        }
    }

    private static void DrawCathedralHaloRays(
        SpriteBatch sb,
        Vector2 center,
        float maxR,
        float rot,
        float age,
        float k,
        float step,
        bool reduced,
        float flash,
        bool shattered)
    {
        int rays = reduced ? 6 : 12;
        float rayLen = maxR * 1.42f;
        float baseAlpha = (reduced ? 0.08f : 0.16f) * k * flash;
        for (int i = 0; i < rays; i++)
        {
            float a = rot * 0.25f + i * (MathHelper.TwoPi / rays);
            Vector2 dir = a.ToRotationVector2();
            float wave = 0.65f + 0.35f * MathF.Sin(age * 0.04f + i * 1.3f);
            Color col = shattered
                ? GoldBright
                : (i % 3) switch
                {
                    0 => VioletLit,
                    1 => RoseLit,
                    _ => CyanLit
                };
            Vector2 p0 = center + dir * (maxR * 0.85f);
            Vector2 p1 = center + dir * (rayLen * (0.92f + 0.10f * wave));
            VelvetArt.ScreenLine(sb, p0, p1, step * (reduced ? 3f : 5f), Additive(col, baseAlpha * wave));
        }
    }

    private static void DrawShatteredShards(
        SpriteBatch sb,
        Vector2 center,
        float maxR,
        float splitGap,
        float age,
        float k,
        float step,
        float flash)
    {
        const int shardCount = 10;
        for (int i = 0; i < shardCount; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            float h0 = VelvetConst.Hash01(i * 53 + 7);
            float h1 = VelvetConst.Hash01(i * 97 + 19);
            float dx = side * (splitGap * (0.6f + h0 * 1.2f) + MathF.Sin(age * 0.03f + i) * 6f);
            float dy = (h1 - 0.5f) * maxR * 1.45f + MathF.Cos(age * 0.025f + i * 2f) * 5f;
            Vector2 sp = center + new Vector2(dx, dy);
            float sz = step * (3f + (i % 3));
            Color c = (i % 3) switch
            {
                0 => RoseLit,
                1 => CyanLit,
                _ => GoldBright
            };
            VelvetArt.ScreenBox(sb, sp.X - sz * 0.5f - step, sp.Y - sz * 0.5f - step, sz + step * 2f, sz + step * 2f, LeadDark * (0.8f * k), step);
            VelvetArt.ScreenBox(sb, sp.X - sz * 0.5f, sp.Y - sz * 0.5f, sz, sz, c * (0.85f * k * flash), step);
        }
    }

    private static void DrawPhase4SealsAndCountdown(
        SpriteBatch sb,
        VelvetSystem sys,
        Vector2 roseCenter,
        float maxR,
        float rot,
        float k,
        float step,
        float beat,
        float flash)
    {
        // Converging Final Cadence astrolabe ring
        float ratio = MathHelper.Clamp(sys.CountdownTicks / (float)VelvetConst.AnnihilationMaxTicks, 0f, 1f);
        float convergeR = MathHelper.Lerp(maxR * 0.30f, maxR * 1.32f, ratio);
        Color warnCol = Color.Lerp(RoseLit, GoldBright, ratio);

        DrawSteppedRing(sb, roseCenter, convergeR, LeadDark * (0.82f * k), step * 3f, 32);
        DrawSteppedRing(sb, roseCenter, convergeR, warnCol * (0.90f * k * (0.75f + 0.25f * flash)), step * 1.5f, 32);

        // 4 cardinal astrolabe ticks on converging ring
        for (int i = 0; i < 4; i++)
        {
            float a = -rot * 1.2f + i * MathHelper.PiOver2;
            Vector2 d = a.ToRotationVector2();
            VelvetArt.ScreenLine(sb, roseCenter + d * (convergeR - step * 5f), roseCenter + d * (convergeR + step * 5f), step * 2f, GoldSpec * (0.9f * k));
        }

        // 3 Ornate Gothic Seal Medallions on the Rose perimeter
        float sealScale = MathHelper.Clamp(maxR / 155f, 0.72f, 1.35f) * (step / 2f) * 0.85f;
        Vector2 sealOrigin = new(_sealIntactTex.Width * 0.5f, _sealIntactTex.Height * 0.5f);

        for (int s = 0; s < VelvetConst.TotalSeals; s++)
        {
            float sa = -MathHelper.PiOver2 + s * (MathHelper.TwoPi / VelvetConst.TotalSeals);
            Vector2 sp = roseCenter + sa.ToRotationVector2() * (maxR * 0.76f);
            bool broken = s < sys.SealsBroken;

            if (broken)
            {
                // Fractured seal crack line radiating across its quadrant
                Vector2 dir = sa.ToRotationVector2();
                VelvetArt.ScreenLine(sb, roseCenter + dir * (maxR * 0.28f), roseCenter + dir * (maxR * 0.96f), step * 2f, LeadDark * (0.85f * k));
                VelvetArt.ScreenLine(sb, roseCenter + dir * (maxR * 0.28f), roseCenter + dir * (maxR * 0.96f), step, GoldBright * (0.55f * k));
                sb.Draw(_sealBrokenTex, sp, null, Color.White * (0.85f * k), sa * 0.2f, sealOrigin, sealScale, SpriteEffects.None, 0f);
            }
            else
            {
                float pulse = 1f + 0.06f * beat;
                sb.Draw(_sealIntactTex, sp, null, Color.White * (0.96f * k), 0f, sealOrigin, sealScale * pulse, SpriteEffects.None, 0f);
                // Crisp luminous highlight halo on active seal lock
                VelvetArt.ScreenBox(sb, sp.X - step * 2f, sp.Y - step * 2f, step * 4f, step * 4f,
                    Additive(RoseLit, 0.55f * (0.6f + 0.4f * beat) * k * flash), step);
            }
        }
    }

    private static void DrawSteppedRing(SpriteBatch sb, Vector2 center, float r, Color col, float thick, int edges)
    {
        Vector2 prev = center + new Vector2(r, 0f);
        for (int i = 1; i <= edges; i++)
        {
            float a = MathHelper.TwoPi * i / edges;
            Vector2 next = center + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
            VelvetArt.ScreenLine(sb, prev, next, thick, col);
            prev = next;
        }
    }

    // =========================================================================
    // Procedural Pixel-Art Baking — 1. Giant Original Veiled Porcelain Visage
    // =========================================================================
    private static void BuildVisageTextures(GraphicsDevice gd)
    {
        PixelGrid baseGrid = new(FaceLogicalW, FaceLogicalH);
        PixelGrid glowGrid = new(FaceLogicalW, FaceLogicalH);
        const float cx = FaceLogicalW * 0.5f;
        const float faceCy = 80f;

        // A. Flowing Cathedral Veil & Shadowy Hooded Mantle behind the mask
        for (int y = 8; y < FaceLogicalH; y++)
        {
            float ny = (y - 8f) / (FaceLogicalH - 8f); // 0 top .. 1 bottom
            // Soft gothic bell-shaped cathedral hood widening toward shoulders, tapering gently at bottom
            float hoodHalfW = ny < 0.22f
                ? 18f + MathF.Pow(ny / 0.22f, 0.65f) * 32f
                : 50f + MathF.Sin((ny - 0.22f) * MathHelper.Pi * 0.85f) * 16f;

            // Gentle bottom edge feather so the veil melts naturally into the twilight sky
            float bottomFade = ny > 0.72f ? 1f - VelvetConst.SmoothStep(0.72f, 0.99f, ny) : 1f;
            if (bottomFade <= 0.02f) continue;

            for (int x = 0; x < FaceLogicalW; x++)
            {
                float dx = x - cx;
                float adx = MathF.Abs(dx);
                if (adx > hoodHalfW) continue;

                float edgeDist = hoodHalfW - adx;
                float edgeFade = edgeDist < 6f ? edgeDist / 6f : 1f;
                float alpha = bottomFade * edgeFade * 0.88f;

                // Vertical pleated drapery folds (quantized pixel-cluster shading)
                float pleat = MathF.Sin(adx * 0.36f + ny * 3.2f);
                Color veilCol = adx > hoodHalfW - 3.5f ? LeadDark
                    : pleat > 0.45f ? VeilLit
                    : pleat > -0.25f ? VeilMid
                    : VeilDark;

                baseGrid.Set(x, y, Premul(veilCol, alpha));
            }
        }

        // B. Towering Gothic Miter / Silver-Gold Cathedral Crown rising above the brow
        // Central slender gothic spire finial + flanking sweeping crescent crown arches
        for (int y = 6; y <= 50; y++)
        {
            float t = (y - 6f) / 44f; // 0 apex .. 1 brow base
            int halfW = (int)(1.5f + MathF.Pow(t, 1.35f) * 24f);
            for (int x = (int)(cx - halfW); x <= (int)(cx + halfW); x++)
            {
                float adx = MathF.Abs(x - cx);
                bool onOuterRib = adx >= halfW - 2.2f;
                bool onCenterRib = adx <= 1.6f;
                bool onMidArch = MathF.Abs(adx - halfW * 0.52f) <= 1.2f && y >= 18;

                if (onOuterRib || onCenterRib || onMidArch)
                {
                    Color metal = onCenterRib
                        ? (y < 24 ? GoldSpec : GoldBright)
                        : (adx < halfW - 1f ? SilverBright : GoldMid);
                    baseGrid.Set(x, y, metal);
                    if (onCenterRib && (y % 4 == 0))
                        glowGrid.Set(x, y, CyanSpec);
                }
                else if (y > 16)
                {
                    // Dark cathedral filigree openwork recess behind crown ribs
                    Color glassFill = ((x + y) / 4) % 2 == 0 ? VioletDeep : VeilDark;
                    baseGrid.Set(x, y, Premul(glassFill, 0.85f));
                }
            }
        }

        // Flanking twin crescent crown horns framing the brow
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i <= 36; i++)
            {
                float u = i / 36f;
                float hx = cx + side * (16f + u * 28f - u * u * 6f);
                float hy = 52f - MathF.Sin(u * MathHelper.Pi * 0.82f) * 26f - u * 8f;
                float r = MathHelper.Lerp(3.2f, 1.0f, u);
                baseGrid.FillCircle(hx, hy, r + 1f, LeadDark);
                baseGrid.FillCircle(hx, hy, r, u > 0.65f ? SilverBright : GoldBright);
                if (i % 9 == 4)
                    glowGrid.FillCircle(hx, hy, 1.2f, RoseLit);
            }
        }

        // C. Monumental Sculpted Porcelain Mask (elongated, aristocratic, serene oval)
        const float maskRx = 29f;
        const float maskRy = 42f;
        for (int y = (int)(faceCy - maskRy - 2); y <= (int)(faceCy + maskRy + 2); y++)
        {
            float dy = (y - faceCy) / maskRy; // -1 top .. +1 chin
            // Sculpted narrower tapered jaw & graceful high cheekbones
            float jawTaper = dy > 0f ? 1f - dy * 0.34f : 1f - dy * dy * 0.08f;
            float rowHalfW = maskRx * MathF.Sqrt(MathF.Max(0f, 1f - dy * dy)) * jawTaper;
            if (rowHalfW < 1f) continue;

            for (int x = (int)(cx - rowHalfW - 2); x <= (int)(cx + rowHalfW + 2); x++)
            {
                float dx = x - cx;
                float adx = MathF.Abs(dx);
                if (adx > rowHalfW + 1.4f) continue;

                if (adx > rowHalfW - 0.6f)
                {
                    // Bold dark-iron porcelain rim
                    baseGrid.Set(x, y, LeadDark);
                    continue;
                }

                float nx = dx / MathF.Max(1f, rowHalfW); // -1..1 across face
                // Sculpted 3-value porcelain relief (upper-left key light + cool cheekbone shadows)
                float cheekHollow = (dy > 0.05f && dy < 0.55f && MathF.Abs(adx - rowHalfW * 0.62f) < 5f) ? -0.22f : 0f;
                float browRidge = (dy > -0.34f && dy < -0.20f && adx < rowHalfW * 0.78f) ? 0.18f : 0f;
                float noseBridge = (dy > -0.24f && dy < 0.32f && adx < 3.2f) ? (0.28f - adx * 0.07f) : 0f;
                float lightVal = 0.58f - nx * 0.24f - dy * 0.16f - nx * nx * 0.32f + cheekHollow + browRidge + noseBridge;

                Color c = lightVal > 0.72f ? PorcelainSpec
                    : lightVal > 0.48f ? PorcelainBright
                    : lightVal > 0.24f ? PorcelainMid
                    : PorcelainDark;

                baseGrid.Set(x, y, c);
            }
        }

        // D. Delicate Gilded Brow & Cheek Filigree Ornament on the Porcelain Mask
        // Central forehead tear-drop diamond jewel + silver filigree arch
        baseGrid.FillDiamond((int)cx, (int)(faceCy - 25f), 4, 7, LeadDark);
        baseGrid.FillDiamond((int)cx, (int)(faceCy - 25f), 3, 5, GoldBright);
        baseGrid.FillDiamond((int)cx, (int)(faceCy - 25f), 1, 3, CyanLit);
        glowGrid.FillDiamond((int)cx, (int)(faceCy - 25f), 2, 4, CyanSpec);

        for (int side = -1; side <= 1; side += 2)
        {
            // Sculpted silver-gold brow filigree sweep
            for (int i = 0; i <= 16; i++)
            {
                float u = i / 16f;
                int fx = (int)MathF.Round(cx + side * (5f + u * 18f));
                int fy = (int)MathF.Round(faceCy - 18f - MathF.Sin(u * MathHelper.Pi) * 5f + u * 3f);
                baseGrid.Set(fx, fy, u < 0.5f ? GoldBright : SilverBright);
                baseGrid.Set(fx, fy + 1, GoldDark);
            }

            // Deep Haunted Almond Eye Hollows (angled solemnly downward at outer corners)
            float ex = cx + side * 12.5f;
            float ey = faceCy - 7f;
            for (int py = -5; py <= 5; py++)
            {
                for (int px = -7; px <= 7; px++)
                {
                    // Tilt eye slightly outward
                    float rx = px * 0.94f + side * py * 0.24f;
                    float ry = py * 1.15f - side * px * 0.18f;
                    float almond = (rx * rx) / 42f + (ry * ry) / 13f;
                    if (almond <= 1.25f)
                    {
                        Color col = almond <= 0.75f ? InkVoid : (py < 0 ? LeadMid : PorcelainDark);
                        baseGrid.Set((int)(ex + px), (int)(ey + py), col);
                    }
                }
            }

            // Luminous astral weeping star-slit inside each shadowed eye hollow
            int pupilX = (int)MathF.Round(ex - side * 0.5f);
            int pupilY = (int)MathF.Round(ey);
            baseGrid.Set(pupilX, pupilY, CyanSpec);
            baseGrid.Set(pupilX, pupilY - 1, CyanLit);
            baseGrid.Set(pupilX, pupilY + 1, RoseLit);
            glowGrid.FillDiamond(pupilX, pupilY, 2, 3, CyanSpec);
            glowGrid.Set(pupilX - 3, pupilY, RoseLit);
            glowGrid.Set(pupilX + 3, pupilY, RoseLit);

            // Delicate weeping silver-rose tear trace descending from outer eye socket
            for (int ty = 4; ty <= 17; ty++)
            {
                int tx = (int)MathF.Round(ex + side * (1.5f + MathF.Sin(ty * 0.35f) * 1.2f));
                Color tc = (ty % 3 == 0) ? RoseLit : SilverMid;
                baseGrid.Set(tx, (int)ey + ty, tc);
                if (ty is 6 or 11 or 16)
                    glowGrid.Set(tx, (int)ey + ty, RoseBlush);
            }
        }

        // E. Sculpted Nose Shadow & Serene Parted Porcelain Lips
        int noseTipY = (int)(faceCy + 10f);
        baseGrid.Set((int)cx - 2, noseTipY, PorcelainDark);
        baseGrid.Set((int)cx - 1, noseTipY + 1, PorcelainDark);
        baseGrid.Set((int)cx + 1, noseTipY + 1, PorcelainDark);
        baseGrid.Set((int)cx + 2, noseTipY, PorcelainDark);
        baseGrid.Set((int)cx, noseTipY - 1, PorcelainSpec);

        int mouthY = (int)(faceCy + 22f);
        for (int mx = -8; mx <= 8; mx++)
        {
            float u = MathF.Abs(mx) / 8f;
            int curve = (int)MathF.Round(u * u * 1.6f);
            baseGrid.Set((int)cx + mx, mouthY + curve, u > 0.7f ? PorcelainDark : LeadDark);
            if (u < 0.72f)
            {
                baseGrid.Set((int)cx + mx, mouthY + curve - 1, PorcelainMid);
                baseGrid.Set((int)cx + mx, mouthY + curve + 1, PorcelainBright);
            }
        }

        // F. Hairline Porcelain Fracture Seam across right temple/cheek (adds haunting gothic fragility)
        int[] crackX = [17, 15, 16, 14, 13, 15, 14, 12, 11];
        int[] crackY = [-24, -20, -16, -12, -8, -4, 1, 5, 9];
        for (int i = 0; i < crackX.Length - 1; i++)
        {
            baseGrid.DrawLine((int)cx + crackX[i], (int)faceCy + crackY[i], (int)cx + crackX[i + 1], (int)faceCy + crackY[i + 1], LeadDark);
            glowGrid.DrawLine((int)cx + crackX[i], (int)faceCy + crackY[i], (int)cx + crackX[i + 1], (int)faceCy + crackY[i + 1], RoseLit);
        }

        // G. Sculpted High Collar / Neck Shadow beneath chin
        for (int y = (int)(faceCy + maskRy - 3); y < (int)(faceCy + maskRy + 22); y++)
        {
            float t = (y - (faceCy + maskRy - 3)) / 25f;
            int hw = (int)(12f + t * 22f);
            for (int x = (int)(cx - hw); x <= (int)(cx + hw); x++)
            {
                float adx = MathF.Abs(x - cx);
                if (adx > hw - 2f)
                    baseGrid.Set(x, y, Premul(GoldMid, 1f - t * 0.75f));
                else if (((int)adx % 5) == 0)
                    baseGrid.Set(x, y, Premul(SilverDark, 0.75f * (1f - t * 0.65f)));
            }
        }

        _visageTex = baseGrid.ToTextureUpsampled(gd, FaceBakeScale);
        _visageGlowTex = glowGrid.ToTextureUpsampled(gd, FaceBakeScale);
    }

    // =========================================================================
    // Procedural Pixel-Art Baking — 2. Luminous Gothic Stained-Glass Rose Window
    // =========================================================================
    private static void BuildRoseWindowTextures(GraphicsDevice gd)
    {
        PixelGrid full = new(RoseLogicalSize, RoseLogicalSize);
        PixelGrid glow = new(RoseLogicalSize, RoseLogicalSize);
        PixelGrid shimmer = new(RoseLogicalSize, RoseLogicalSize);

        const float cx = RoseHalf - 0.5f;
        const float cy = RoseHalf - 0.5f;
        const float outerR = 80f;
        const int bayCount = 16; // 16 lancets & 16 rose petals — rich cathedral geometry!

        for (int y = 0; y < RoseLogicalSize; y++)
        {
            float dy = y - cy;
            for (int x = 0; x < RoseLogicalSize; x++)
            {
                float dx = x - cx;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                if (r > outerR + 3.5f)
                    continue;

                float ang = MathF.Atan2(dy, dx);
                if (ang < 0f) ang += MathHelper.TwoPi;

                float sectorSpan = MathHelper.TwoPi / bayCount;
                float sectorFloat = ang / sectorSpan;
                int sectorIdx = ((int)MathF.Floor(sectorFloat)) % bayCount;
                float sectorU = sectorFloat - MathF.Floor(sectorFloat); // 0..1 across bay
                float centeredU = MathF.Abs(sectorU - 0.5f) * 2f;       // 0 at bay center .. 1 at mullion

                // 8-fold inner star symmetry for central oculus
                float innerSpan = MathHelper.TwoPi / 8f;
                float innerFloat = ang / innerSpan;
                int innerIdx = ((int)MathF.Floor(innerFloat)) % 8;
                float innerU = MathF.Abs((innerFloat - MathF.Floor(innerFloat)) - 0.5f) * 2f;

                // Crisp angular distance to nearest mullion in logical pixels
                float arcDistBay = (1f - centeredU) * 0.5f * sectorSpan * r;
                float arcDistInner = (1f - innerU) * 0.5f * innerSpan * r;

                // Bevel lighting cue for silver & gold leading
                float bevel = (-dx - dy) / MathF.Max(1f, r);

                // --- 0. External Carved Gothic Cusp Finials outside rim (r = 79.5..83.5) ---
                if (r > outerR - 0.2f)
                {
                    float cuspTip = outerR + (1f - centeredU) * 3.4f;
                    if (r <= cuspTip && centeredU < 0.42f)
                    {
                        bool edge = r > cuspTip - 1.1f || centeredU > 0.30f;
                        full.Set(x, y, edge ? LeadDark : (sectorIdx % 2 == 0 ? GoldBright : SilverBright));
                    }
                    continue;
                }

                // --- 1. Outer Stone/Iron Rim & Silver-Gold Beaded Perimeter (r = 74..80) ---
                if (r >= 74f)
                {
                    if (r >= 78.6f || r <= 74.8f)
                    {
                        full.Set(x, y, LeadDark);
                    }
                    else if (r >= 76.2f && r <= 77.6f)
                    {
                        // Alternating gilded & silver filigree beads around rim
                        float beadU = (ang / (MathHelper.TwoPi / 64f)) % 1f;
                        bool isBead = MathF.Abs(beadU - 0.5f) < 0.28f;
                        if (isBead)
                        {
                            Color beadCol = (sectorIdx % 2 == 0) ? GoldSpec : SilverBright;
                            full.Set(x, y, beadCol);
                            if (sectorIdx % 4 == 0) shimmer.Set(x, y, GoldSpec);
                        }
                        else
                        {
                            full.Set(x, y, bevel > 0.1f ? SilverMid : SilverDark);
                        }
                    }
                    else
                    {
                        full.Set(x, y, bevel > 0.2f ? GoldMid : GoldDark);
                    }
                    continue;
                }

                // --- 2. Outer Lancet Crown (r = 52..74): 16 Pointed Gothic Lancet Bays + Trefoil Spandrels ---
                if (r >= 52f)
                {
                    float radialU = (r - 52f) / 22f; // 0 inner .. 1 outer arch tip

                    // Pointed gothic lancet arch profile at top of each bay (r = 65..74)
                    float archCurve = 1f - MathF.Pow(centeredU, 1.35f) * 0.42f;
                    float archMaxR = 52f + 21.5f * archCurve;

                    // Radial mullion bars separating the 16 lancets
                    if (arcDistBay < 1.65f)
                    {
                        Color lead = arcDistBay < 0.65f
                            ? (bevel > 0f ? GoldBright : GoldMid)
                            : LeadDark;
                        full.Set(x, y, lead);
                        continue;
                    }

                    // Spandrel trefoil oculus jewel tucked between pointed arch heads
                    if (r > archMaxR)
                    {
                        if (r < archMaxR + 1.4f)
                        {
                            full.Set(x, y, LeadDark);
                        }
                        else if (r < archMaxR + 2.3f)
                        {
                            full.Set(x, y, bevel > 0f ? SilverBright : SilverMid);
                        }
                        else
                        {
                            // Tiny glowing spandrel eyelet jewel at bay corners
                            bool inEyelet = centeredU > 0.66f && r > 69.2f && r < 73.0f;
                            if (inEyelet)
                            {
                                Color eyeCol = (sectorIdx % 2 == 0) ? CyanLit : RoseLit;
                                full.Set(x, y, Premul(eyeCol, 0.90f));
                                glow.Set(x, y, eyeCol);
                                if (r > 70.6f && r < 71.8f) shimmer.Set(x, y, CyanSpec);
                            }
                            else
                            {
                                full.Set(x, y, Premul(VioletDeep, 0.78f));
                            }
                        }
                        continue;
                    }

                    // Fine diamond-quarry stained-glass leading grid inside each lancet!
                    float qA = (radialU * 5.0f + centeredU * 2.2f);
                    float qB = (radialU * 5.0f - centeredU * 2.2f + 8f);
                    float fracA = qA - MathF.Floor(qA);
                    float fracB = qB - MathF.Floor(qB);
                    bool quarryLead = fracA < 0.13f || fracB < 0.13f;

                    if (quarryLead)
                    {
                        // Slender leaded cames with occasional silver highlight
                        bool thinSpec = fracA < 0.05f && bevel > 0.25f;
                        full.Set(x, y, thinSpec ? SilverMid : LeadDark);
                        continue;
                    }

                    // Quantized pixel-cluster stained glass color (violet -> rose -> cyan radial progression)
                    int cellId = (int)MathF.Floor(qA) * 7 + (int)MathF.Floor(qB) * 13 + sectorIdx * 5;
                    bool warmBay = (sectorIdx % 2) == 0;
                    Color pane = PickLancetGlassCluster(radialU, centeredU, warmBay, cellId);
                    full.Set(x, y, Premul(pane, 0.86f));

                    // Luminous core panes feed the additive glow layer
                    if (radialU > 0.22f && radialU < 0.85f && centeredU < 0.58f)
                        glow.Set(x, y, Premul(pane, 0.65f));

                    // Curated pixel-cluster shimmer spots on selected facet centers
                    if (MathF.Abs(fracA - 0.52f) < 0.11f && MathF.Abs(fracB - 0.52f) < 0.11f && ((cellId & 3) == 0))
                        shimmer.Set(x, y, warmBay ? RoseBlush : CyanSpec);

                    continue;
                }

                // --- 3. Mid Astrolabe Silver-Gold Tracery Band (r = 47.5..52) ---
                if (r >= 47.5f)
                {
                    if (r >= 51.0f || r <= 48.3f)
                    {
                        full.Set(x, y, LeadDark);
                    }
                    else
                    {
                        // Cabochon jewel boss at each of the 16 bay centers
                        if (centeredU < 0.16f && r >= 48.9f && r <= 50.6f)
                        {
                            Color cab = (sectorIdx % 2 == 0) ? CyanLit : RoseLit;
                            full.Set(x, y, cab);
                            glow.Set(x, y, cab);
                            shimmer.Set(x, y, CyanSpec);
                        }
                        else
                        {
                            Color ringCol = r > 49.6f
                                ? (bevel > 0f ? GoldBright : GoldMid)
                                : (bevel > 0f ? SilverBright : SilverMid);
                            full.Set(x, y, ringCol);
                        }
                    }
                    continue;
                }

                // --- 4. Middle Petal Rosette (r = 25..47.5): 16 Sculpted Stained-Glass Rose Petals ---
                if (r >= 25f)
                {
                    float petalU = (r - 25f) / 22.5f; // 0 inner base .. 1 outer petal tip
                    // Vesica / pointed lotus petal width profile (widest around petalU = 0.58, tapering to pointed tip)
                    float petalWidth = MathF.Sin(MathF.Pow(petalU, 0.78f) * MathHelper.Pi);
                    float petalHalf = 0.22f + 0.74f * petalWidth;

                    // Outer dark lead & silver petal border
                    if (centeredU > petalHalf)
                    {
                        if (centeredU < petalHalf + 0.14f)
                        {
                            full.Set(x, y, LeadDark);
                        }
                        else if (centeredU < petalHalf + 0.22f)
                        {
                            full.Set(x, y, bevel > 0f ? SilverMid : LeadMid);
                        }
                        else
                        {
                            // Translucent deep twilight spandrel glass between petals (lets giant visage peek subtly!)
                            Color spandrel = petalU > 0.55f ? CyanDeep : VioletDeep;
                            full.Set(x, y, Premul(spandrel, 0.62f));
                        }
                        continue;
                    }

                    // Internal delicate petal rib & chevron leading
                    bool centerRib = centeredU < 0.09f && petalU > 0.15f && petalU < 0.88f;
                    bool crossRib = MathF.Abs(petalU - 0.50f - centeredU * 0.16f) < 0.045f;
                    if (centerRib || crossRib)
                    {
                        full.Set(x, y, centerRib ? (bevel > 0f ? GoldBright : GoldMid) : LeadDark);
                        continue;
                    }

                    // Vibrant quantized stained-glass petal cluster (alternating Rose-Violet & Cyan-Violet petals!)
                    bool rosePetal = (sectorIdx % 2) == 0;
                    Color petalCol = PickPetalGlassCluster(petalU, centeredU / MathF.Max(0.2f, petalHalf), rosePetal);
                    full.Set(x, y, Premul(petalCol, 0.84f));

                    if (petalU > 0.20f && petalU < 0.82f && centeredU < petalHalf * 0.65f)
                        glow.Set(x, y, Premul(petalCol, 0.72f));

                    if (MathF.Abs(petalU - 0.66f) < 0.05f && centeredU < 0.24f && (sectorIdx % 2 == 0))
                        shimmer.Set(x, y, RoseBlush);
                    else if (MathF.Abs(petalU - 0.36f) < 0.05f && centeredU < 0.24f && (sectorIdx % 2 == 1))
                        shimmer.Set(x, y, CyanSpec);

                    continue;
                }

                // --- 5. Inner Quatrefoil Collar (r = 21..25) ---
                if (r >= 21f)
                {
                    if (r >= 24.2f || r <= 21.6f)
                    {
                        full.Set(x, y, LeadDark);
                    }
                    else if (innerU < 0.20f && r >= 22.3f && r <= 23.6f)
                    {
                        full.Set(x, y, CyanSpec);
                        glow.Set(x, y, CyanLit);
                        shimmer.Set(x, y, CyanSpec);
                    }
                    else
                    {
                        full.Set(x, y, bevel > 0f ? GoldBright : SilverMid);
                    }
                    continue;
                }

                // --- 6. Central Translucent 8-Fold Gothic Star Oculus (r = 0..21) ---
                // Intentionally airy & semi-transparent so the Giant Veiled Porcelain Face behind shines through!
                if (r <= 4.5f)
                {
                    // Delicate tiny central gilded rose-bud finial (NOT a giant PAUSE block!)
                    if (r >= 3.6f)
                        full.Set(x, y, LeadDark);
                    else if (r >= 2.2f)
                        full.Set(x, y, GoldBright);
                    else
                    {
                        full.Set(x, y, CyanSpec);
                        glow.Set(x, y, CyanLit);
                    }
                    continue;
                }

                // 8 slender silver-gold radial star ribs + scalloped inner trefoil arc at r ~ 13..15
                float starArc = 13.5f + (1f - innerU) * 3.2f;
                bool onStarRib = arcDistInner < 1.15f;
                bool onStarArc = MathF.Abs(r - starArc) < 1.05f;

                if (onStarRib || onStarArc)
                {
                    full.Set(x, y, (arcDistInner < 0.55f || MathF.Abs(r - starArc) < 0.45f)
                        ? (bevel > 0f ? SilverBright : GoldMid)
                        : LeadDark);
                }
                else
                {
                    // Very delicate translucent jewel glass panes over the giant face!
                    Color tint = r < starArc
                        ? ((innerIdx % 2 == 0) ? VioletLit : CyanLit)
                        : ((innerIdx % 2 == 0) ? RoseMid : VioletMid);
                    float paneAlpha = r < starArc ? 0.24f : 0.42f;
                    full.Set(x, y, Premul(tint, paneAlpha));
                    if (r > starArc && innerU < 0.35f)
                        glow.Set(x, y, Premul(tint, 0.35f));
                }
            }
        }

        // Split seamlessly into Left & Right halves along a jagged gothic crystal fracture seam
        // so intact rendering has zero gap, while Grand Strike cleaves the window dramatically in two!
        PixelGrid leftBody = new(RoseLogicalSize, RoseLogicalSize);
        PixelGrid rightBody = new(RoseLogicalSize, RoseLogicalSize);
        PixelGrid leftGlow = new(RoseLogicalSize, RoseLogicalSize);
        PixelGrid rightGlow = new(RoseLogicalSize, RoseLogicalSize);

        for (int y = 0; y < RoseLogicalSize; y++)
        {
            // Jagged crystal fracture offset along the vertical centerline (-4..+4 logical px)
            int seamX = RoseHalf + (int)MathF.Round(
                MathF.Sin(y * 0.24f) * 2.5f +
                MathF.Cos(y * 0.58f) * 1.5f);

            for (int x = 0; x < RoseLogicalSize; x++)
            {
                Color c = full.Get(x, y);
                Color g = glow.Get(x, y);
                if (x < seamX)
                {
                    leftBody.Set(x, y, c);
                    leftGlow.Set(x, y, g);
                }
                else
                {
                    rightBody.Set(x, y, c);
                    rightGlow.Set(x, y, g);
                }
            }
        }

        _roseLeftTex = leftBody.ToTextureUpsampled(gd, RoseBakeScale);
        _roseRightTex = rightBody.ToTextureUpsampled(gd, RoseBakeScale);
        _roseGlowLeftTex = leftGlow.ToTextureUpsampled(gd, RoseBakeScale);
        _roseGlowRightTex = rightGlow.ToTextureUpsampled(gd, RoseBakeScale);
        _shimmerTex = shimmer.ToTextureUpsampled(gd, RoseBakeScale);
    }

    private static Color PickLancetGlassCluster(float radialU, float centeredU, bool warmBay, int cellId)
    {
        // Deliberate 3-value pixel clusters (no noisy per-pixel randoms):
        // Radial progression from deep cathedral violet -> luminous rose / moonlight cyan tips
        int facetVariant = ((cellId % 3) + 3) % 3;
        if (warmBay)
        {
            if (radialU < 0.28f)
                return centeredU > 0.65f ? VioletDeep : VioletMid;
            if (radialU < 0.62f)
                return centeredU < 0.35f ? RoseLit : (facetVariant == 0 ? RoseMid : VioletLit);
            if (radialU < 0.84f)
                return centeredU < 0.40f ? RoseBlush : RoseLit;
            return CyanLit; // Crisp cyan gothic arch-tip jewel
        }
        else
        {
            if (radialU < 0.28f)
                return centeredU > 0.65f ? VioletDeep : CyanDeep;
            if (radialU < 0.62f)
                return centeredU < 0.35f ? CyanLit : (facetVariant == 0 ? CyanMid : VioletMid);
            if (radialU < 0.84f)
                return centeredU < 0.42f ? CyanSpec : CyanLit;
            return RoseLit; // Warm rose arch-tip jewel counterweight
        }
    }

    private static Color PickPetalGlassCluster(float petalU, float acrossU, bool rosePetal)
    {
        if (rosePetal)
        {
            if (petalU < 0.26f) return VioletDeep;
            if (petalU < 0.50f) return acrossU < 0.48f ? RoseMid : RoseDeep;
            if (petalU < 0.78f) return acrossU < 0.42f ? RoseBlush : RoseLit;
            return VioletLit;
        }
        else
        {
            if (petalU < 0.26f) return VioletDeep;
            if (petalU < 0.50f) return acrossU < 0.48f ? VioletLit : VioletMid;
            if (petalU < 0.78f) return acrossU < 0.45f ? CyanSpec : CyanLit;
            return CyanMid;
        }
    }

    // =========================================================================
    // Procedural Pixel-Art Baking — 3. Phase IV Ornate Gothic Seal Medallions
    // =========================================================================
    private static void BuildSealTextures(GraphicsDevice gd)
    {
        PixelGrid intact = new(SealLogicalSize, SealLogicalSize);
        PixelGrid broken = new(SealLogicalSize, SealLogicalSize);
        const float c = SealLogicalSize * 0.5f - 0.5f;

        for (int y = 0; y < SealLogicalSize; y++)
        {
            float dy = y - c;
            for (int x = 0; x < SealLogicalSize; x++)
            {
                float dx = x - c;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                float oct = MathF.Max(MathF.Max(MathF.Abs(dx), MathF.Abs(dy)), (MathF.Abs(dx) + MathF.Abs(dy)) * 0.7071f);

                if (oct <= 11.2f)
                {
                    float bevel = (-dx - dy) / MathF.Max(1f, r);
                    if (oct >= 9.8f)
                    {
                        intact.Set(x, y, LeadDark);
                    }
                    else if (oct >= 8.0f)
                    {
                        intact.Set(x, y, bevel > 0f ? GoldBright : GoldMid);
                    }
                    else if (oct >= 7.0f)
                    {
                        intact.Set(x, y, LeadDark);
                    }
                    else
                    {
                        // Quatrefoil rose-cyan stained-glass lock core
                        bool cross = MathF.Abs(dx) < 1.2f || MathF.Abs(dy) < 1.2f;
                        if (r < 2.2f)
                            intact.Set(x, y, CyanSpec);
                        else if (cross && r > 3.2f)
                            intact.Set(x, y, SilverBright);
                        else
                            intact.Set(x, y, r < 4.8f ? RoseLit : RoseDeep);
                    }
                }

                // Broken seal: cracked dark-brass outer ring with hollow core & diagonal split
                bool inCrack = MathF.Abs(dx - dy * 0.7f) < 1.6f;
                if (!inCrack && oct <= 11.0f && oct >= 7.2f)
                {
                    Color col = oct >= 9.8f || oct <= 8.0f ? LeadDark : GoldDark;
                    broken.Set(x, y, Premul(col, 0.85f));
                }
            }
        }

        _sealIntactTex = intact.ToTextureUpsampled(gd, SealBakeScale);
        _sealBrokenTex = broken.ToTextureUpsampled(gd, SealBakeScale);
    }

    // =========================================================================
    // Helper Utilities
    // =========================================================================
    private static Color Premul(Color c, float alpha)
    {
        float a = MathHelper.Clamp(alpha, 0f, 1f);
        return new Color((byte)(c.R * a), (byte)(c.G * a), (byte)(c.B * a), (byte)(255f * a));
    }

    private static Color Additive(Color c, float strength)
    {
        float s = MathHelper.Clamp(strength, 0f, 1.5f);
        return new Color(
            (byte)Math.Clamp((int)(c.R * s), 0, 255),
            (byte)Math.Clamp((int)(c.G * s), 0, 255),
            (byte)Math.Clamp((int)(c.B * s), 0, 255),
            (byte)0);
    }

    private sealed class PixelGrid
    {
        public readonly int W;
        public readonly int H;
        private readonly Color[] _px;

        public PixelGrid(int w, int h)
        {
            W = w;
            H = h;
            _px = new Color[w * h];
        }

        public Color Get(int x, int y)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return Color.Transparent;
            return _px[y * W + x];
        }

        public void Set(int x, int y, Color c)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            _px[y * W + x] = c;
        }

        public void FillCircle(float cx, float cy, float r, Color c)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(cx - r));
            int x1 = Math.Min(W - 1, (int)MathF.Ceiling(cx + r));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - r));
            int y1 = Math.Min(H - 1, (int)MathF.Ceiling(cy + r));
            float r2 = r * r;
            for (int py = y0; py <= y1; py++)
            {
                float dy = py - cy;
                int row = py * W;
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px - cx;
                    if (dx * dx + dy * dy <= r2)
                        _px[row + px] = c;
                }
            }
        }

        public void FillDiamond(int cx, int cy, int rx, int ry, Color c)
        {
            for (int dy = -ry; dy <= ry; dy++)
            {
                float frac = 1f - MathF.Abs(dy) / MathF.Max(1f, ry + 0.5f);
                int span = (int)MathF.Floor(frac * rx);
                for (int dx = -span; dx <= span; dx++)
                    Set(cx + dx, cy + dy, c);
            }
        }

        public void DrawLine(int x0, int y0, int x1, int y1, Color c)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            while (true)
            {
                Set(x0, y0, c);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        public Texture2D ToTextureUpsampled(GraphicsDevice gd, int scale)
        {
            int sw = W * scale;
            int sh = H * scale;
            Color[] big = new Color[sw * sh];
            for (int y = 0; y < sh; y++)
            {
                int srcRow = (y / scale) * W;
                int dstRow = y * sw;
                for (int x = 0; x < sw; x++)
                    big[dstRow + x] = _px[srcRow + (x / scale)];
            }
            Texture2D tex = new(gd, sw, sh);
            tex.SetData(big);
            return tex;
        }
    }
}
