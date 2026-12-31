using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class BroodArt
{
    // =========================================================================
    // World-Space Field Orchestration, Bio-Creep & Underground Eruptions:
    //   1. Fortified Imperial Bastion, Garrison & Tracking Turrets (BroodArtFort.cs)
    //   2. Organic Bio-Creep Carpet: Peristaltic Veins, Pulsing Chitin Tendrils,
    //      Swelling Surface Pustules/Blisters (地表疱疹), & Grounded SporeNests
    //   3. Persistent Descent Chasm Scar (BroodArtDescent.cs)
    //   4. 360-Frame HiveTyrant Emergence Showcase (BroodArtDescent.cs)
    //   5. Burrowing Eruption (EruptionTick 1..100): Splintering Soil, Bubbling
    //      Ichor, Continuous Mud Splatter & Mandible Breach (never clashes with
    //      controller's golden Sight reticle or red ground line!)
    // =========================================================================

    private static void DrawFieldInternal(SpriteBatch b, in ChapterScene s)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float fade = Clamp01(s.Fade);
        float creep = CreepLevel(in s);
        float deploy = TurretDeploy(in s);

        // 1. Background Gothic Imperial Bastion & Animated Garrison Squad (BroodArtFort.cs)
        DrawImperialBastion(b, in s, fade, reduced, flash);

        // 2. Organic Spreading Bio-Creep, Pulsing Tendrils, Surface Pustules & Outer SporeNests
        if (creep > 0.01f)
            DrawGroundCreep(b, in s, creep, fade, reduced, flash);

        // 3. Persistent Descent Chasm Scar (drawn beneath characters during Duel / Won / Lost)
        if (s.Phase is Act.Duel or Act.Won or Act.Lost)
            DrawDescentAftermathScar(b, in s, fade);

        // 4. Twin Sloped-Armor Tracking Wing Turrets at s.Left & s.Right (pivot strictly at -44px)
        DrawWingTurret(b, in s, s.Left, s.LeftLife, facingSign: -1, deploy, fade, reduced, flash);
        DrawWingTurret(b, in s, s.Right, s.RightLife, facingSign: 1, deploy, fade, reduced, flash);

        // 5. 360-Frame HiveTyrant Ground-Shattering Emergence at s.Center (BroodArtDescent.cs)
        if (s.Phase == Act.Descent)
            DrawDescentEmergence(b, in s, fade, reduced, flash);

        // 6. Underground Burrowing Eruption Telegraph & Mud/Mandible Breach (EruptionTick 1..100)
        if (s.EruptionTick > 0)
            DrawEruptionSequence(b, in s, fade, reduced, flash);
    }

    // Shared lighting helpers used across BroodArtField, BroodArtFort & BroodArtDescent
    private static Color SampleTint(Vector2 worldPos, float minLift, Color blendTarget, float blendAmount)
    {
        Point tile = worldPos.ToTileCoordinates();
        Color tileLight = Lighting.GetColor(tile.X, tile.Y);
        Color effective = Color.Lerp(tileLight, Color.White, minLift);
        return blendAmount > 0.001f ? Color.Lerp(effective, blendTarget, blendAmount) : effective;
    }

    private static Color ApplyTint(Color baseColor, Color lightTint)
    {
        return new Color(
            (byte)((baseColor.R * lightTint.R) / 255),
            (byte)((baseColor.G * lightTint.G) / 255),
            (byte)((baseColor.B * lightTint.B) / 255),
            baseColor.A);
    }

    // =========================================================================
    // 2. Organic Ground Bio-Creep: Travelling Veins, Pulsing Tendrils & Pustules
    // =========================================================================

    private static void DrawGroundCreep(
        SpriteBatch b, in ChapterScene s, float creep, float fade, bool reduced, float flash)
    {
        float time = s.Age;
        bool won = s.Phase == Act.Won;
        float wither = won ? Smooth(Clamp01(s.Tick / 180f)) : 0f;

        float leftEdge = MathF.Min(s.Left.X, s.Center.X - 240f) - 180f;
        float rightEdge = MathF.Max(s.Right.X, s.Center.X + 240f) + 180f;
        float totalSpan = rightEdge - leftEdge;
        if (totalSpan < 64f) return;

        int segments = reduced ? 18 : 28;
        float segW = SnapEven(totalSpan / segments + 6f);

        Color baseDark = Color.Lerp(ChitinDeep, WitherDark, wither);
        Color baseMid = Color.Lerp(ChitinMid, WitherMid, wither);
        Color baseRim = Color.Lerp(ChitinBright, WitherMid, wither);
        Color sacDark = Color.Lerp(FleshDark, WitherDark, wither);
        Color sacMid = Color.Lerp(FleshMid, WitherMid, wither);

        for (int i = 0; i < segments; i++)
        {
            float u = (i + 0.5f) / segments;
            float wx = leftEdge + u * totalSpan;

            float screenX = wx - Main.screenPosition.X;
            if (screenX < -segW - 48f || screenX > Main.screenWidth + segW + 48f)
                continue;

            // Creep encroaches from outer flanks inward; stays slightly lower right under player lane at s.Center
            float distFromCenter = MathF.Abs(wx - s.Center.X);
            float distNorm = distFromCenter / MathF.Max(180f, totalSpan * 0.5f);
            float localGrow = Clamp01((creep * 1.38f) - (1f - distNorm) * 0.44f);
            if (localGrow <= 0.04f) continue;

            float gy = Snap2(SurfaceY(in s, wx));
            float hNoise = Hash01(i * 41 + 17);
            float alpha = fade * MathHelper.Lerp(0.45f, 0.92f, localGrow) * (1f - wither * 0.45f);

            // Travelling peristaltic pulse wave flowing inward from the outer hive tendrils
            float waveArg = distFromCenter * 0.032f - time * 0.11f;
            float veinPulse = 0.5f + 0.5f * MathF.Sin(waveArg);
            float throb = MathF.Pow(veinPulse, 2.2f);

            // Organic stepped multi-lobe biomass mat (never a flat uniform strip!)
            float matH = SnapEven(MathHelper.Lerp(4f, 8f + hNoise * 6f, localGrow) + throb * 2f * (1f - wither));
            float matW = SnapEven(segW * MathHelper.Lerp(0.58f, 1.10f, localGrow));
            float topY = gy - matH + 4f;

            Color sampleLight = SampleTint(new Vector2(wx, gy), 0.46f, Color.Transparent, 0f);
            Color litDark = ApplyTint(baseDark, sampleLight);
            Color litMid = ApplyTint(baseMid, sampleLight);
            Color litRim = ApplyTint(baseRim, sampleLight);

            // Rooted dark outline + asymmetric stepped mycelium crust
            RectWorld(b, wx - matW * 0.5f - 2f, topY - 2f, matW + 4f, matH + 4f, Ink * (alpha * 0.90f));
            RectWorld(b, wx - matW * 0.5f, topY, matW, matH, litDark * alpha);
            // Asymmetric mid-lobe & creeping root toe extending onto the tiles
            float lobeShift = HashSigned(i * 23 + 5) * 4f;
            float midW = SnapEven(MathF.Max(6f, matW * 0.74f));
            RectWorld(b, wx - midW * 0.5f + lobeShift, topY, midW, MathF.Max(2f, matH - 2f), litMid * alpha);
            RectWorld(b, wx - midW * 0.36f + lobeShift, topY, MathF.Max(4f, midW * 0.62f), 2f, litRim * (alpha * 0.88f));

            // Creeping downward capillary rootlets gripping the stone tiles below gy
            if (localGrow > 0.32f && (i & 1) == 0)
            {
                float rootH = SnapEven(4f + hNoise * 6f * localGrow);
                RectWorld(b, wx + lobeShift - 4f, gy + 2f, 8f, rootH + 2f, Ink * (alpha * 0.72f));
                RectWorld(b, wx + lobeShift - 2f, gy + 2f, 4f, rootH, litDark * (alpha * 0.85f));
            }

            // Travelling bioluminescent crimson-magenta vein pulse inside the creep mat
            if (localGrow > 0.28f && wither < 0.76f)
            {
                float va = alpha * (1f - wither) * (0.38f + 0.62f * throb) * flash;
                float veinW = SnapEven(MathF.Max(4f, matW * (0.30f + 0.22f * throb)));
                Color veinCol = Color.Lerp(FleshMid, BioPulse, throb * 0.85f);
                RectWorld(b, wx - veinW * 0.5f, topY + 2f, veinW, 2f, veinCol * va);
                if (throb > 0.65f && !reduced)
                    RectWorld(b, wx - MathF.Max(2f, veinW * 0.3f), topY + 2f, MathF.Max(4f, veinW * 0.6f), 2f, BioCore * (va * 0.75f));
            }

            bool clearOfTurrets = MathF.Abs(wx - s.Left.X) > 54f && MathF.Abs(wx - s.Right.X) > 54f;
            bool clearOfCenter = distFromCenter > 74f;

            // --- Surface Pustules / Spore Blisters (地表疱疹) ---
            // Swelling organic domes hugging the creep surface (kept low: 8..16px tall)
            if (localGrow > 0.38f && wither < 0.72f && clearOfTurrets && ((i % 3 == 1) || (distNorm > 0.55f && i % 2 == 0)))
            {
                float pCycle = Frac(time * 0.022f + Hash01(i * 73 + 9));
                float swell = 0.78f + 0.32f * MathF.Sin(pCycle * MathHelper.TwoPi);
                float pustuleX = Snap2(wx + HashSigned(i * 31 + 3) * 8f);
                float pw = SnapEven((distFromCenter < 90f ? 10f : 14f) * swell * MathF.Min(1f, localGrow * 1.25f));
                float ph = SnapEven((distFromCenter < 90f ? 6f : 10f) * swell * MathF.Min(1f, localGrow * 1.25f));

                DrawCreepPustule(b, pustuleX, topY + 2f, pw, ph, throb, alpha * (1f - wither * 0.6f),
                    ApplyTint(sacDark, sampleLight), ApplyTint(sacMid, sampleLight), flash);

                // Occasional tiny rising bio-spore mote popping from a taut blister
                if (!reduced && pCycle > 0.80f && clearOfCenter)
                {
                    float popT = (pCycle - 0.80f) / 0.20f;
                    float popA = (1f - popT) * alpha * (1f - wither) * flash;
                    float mx = pustuleX + HashSigned(i * 19) * popT * 10f;
                    float my = topY - ph - popT * 18f;
                    BoxWorld(b, mx, my, 4f, 4f, BioPulse * popA);
                    BoxWorld(b, mx, my, 2f, 2f, BioCore * (popA * 0.9f));
                }
            }

            // --- Pulsing Articulated Mycelial Tendrils (脉冲触须) ---
            // Multi-jointed swaying chitin-and-ichor tendrils curling out of the flanks
            if (!reduced && localGrow > 0.42f && wither < 0.70f && clearOfTurrets && clearOfCenter && (i % 3 == 0))
            {
                float tendrilH = SnapEven(MathHelper.Lerp(14f, 28f + hNoise * 14f, localGrow));
                float phase = time * 0.068f + i * 1.65f;
                float sway1 = MathF.Sin(phase) * 7f;
                float sway2 = MathF.Sin(phase - 0.95f) * 14f + (wx < s.Center.X ? 4f : -4f);

                Vector2 r0 = new(wx, topY + 2f);
                Vector2 r1 = new(wx + sway1, topY - tendrilH * 0.52f);
                Vector2 r2 = new(wx + sway2, topY - tendrilH);

                // Tapered articulated segments with dark ink + chitin + glowing bio-node tip
                SteppedBarWorld(b, r0, r1, 8f, Ink * (alpha * 0.90f), 5);
                SteppedBarWorld(b, r1, r2, 6f, Ink * (alpha * 0.90f), 5);
                SteppedBarWorld(b, r0, r1, 4f, litMid * alpha, 5);
                SteppedBarWorld(b, r1, r2, 2f, Color.Lerp(litRim, BioPulse, throb * 0.75f) * alpha, 5);

                // Glowing pulsing spore bulb at tendril tip
                float tipA = alpha * (1f - wither) * (0.65f + 0.35f * throb) * flash;
                BoxWorld(b, r2.X, r2.Y, 6f, 6f, Ink * (alpha * 0.85f));
                BoxWorld(b, r2.X, r2.Y, 4f, 4f, Color.Lerp(SporeHot, BioPulse, throb) * tipA);
                if (throb > 0.5f)
                    BoxWorld(b, r2.X, r2.Y, 2f, 2f, BioCore * (tipA * 0.9f));
            }
        }

        // --- Existing Transparent SporeNest Sprites Emerging on Outer Flanks ---
        if (creep > 0.22f && TryGetFieldTexture("SporeNest", out Texture2D nest))
        {
            float nestGrow = Smooth(Clamp01((creep - 0.18f) / 0.55f)) * (1f - wither * 0.85f);
            if (nestGrow > 0.05f)
            {
                float nestScaleBase = 0.78f + 0.26f * nestGrow;
                ReadOnlySpan<float> nestOffsets = stackalloc float[] { -126f, -72f, 72f, 126f };
                for (int i = 0; i < nestOffsets.Length; i++)
                {
                    Vector2 anchor = i < 2 ? s.Left : s.Right;
                    float wx = anchor.X + nestOffsets[i];
                    if (MathF.Abs(wx - s.Center.X) < 160f) continue;

                    float screenX = wx - Main.screenPosition.X;
                    if (screenX < -96f || screenX > Main.screenWidth + 96f) continue;

                    float gy = SurfaceY(in s, wx);
                    float breathe = 1f + 0.05f * MathF.Sin(time * 0.08f + i * 1.7f) * (1f - wither);
                    float sx = nestScaleBase * (i is 0 or 3 ? 1.06f : 0.84f);
                    float sy = sx * nestGrow * breathe;
                    Color tint = Color.Lerp(Lit(new Vector2(wx, gy - 16f), Color.White, 0.45f), WitherDark, wither * 0.65f);

                    b.Draw(nest, (new Vector2(wx, gy + 4f) - Main.screenPosition).Floor(), null,
                        tint * (fade * MathF.Min(1f, nestGrow * 1.4f)), 0f,
                        new Vector2(nest.Width * 0.5f, nest.Height),
                        new Vector2(sx, MathF.Max(0.06f, sy)),
                        i >= 2 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
                }
            }
        }
    }

    private static void DrawCreepPustule(
        SpriteBatch b, float cx, float baseY, float w, float h, float pulse, float alpha,
        Color sacDark, Color sacMid, float flash)
    {
        if (w < 6f || h < 4f || alpha <= 0.02f)
            return;

        float topW = SnapEven(MathF.Max(4f, w - 4f));
        float midH = SnapEven(MathF.Max(2f, h - 2f));
        // Rounded stepped 2-tier organic blister dome
        RectWorld(b, cx - w * 0.5f - 2f, baseY - midH, w + 4f, midH + 2f, Ink * (alpha * 0.92f));
        RectWorld(b, cx - topW * 0.5f - 2f, baseY - h - 2f, topW + 4f, 4f, Ink * (alpha * 0.92f));

        // Lower fleshy base & pulsing taut upper membrane
        RectWorld(b, cx - w * 0.5f, baseY - midH, w, midH, sacDark * alpha);
        Color domeCol = Color.Lerp(sacMid, SporeHot, 0.35f + 0.55f * pulse);
        RectWorld(b, cx - topW * 0.5f, baseY - h, topW, MathF.Max(2f, h - 2f), domeCol * alpha);
        // Glossy bio-specular highlight fleck on upper-left crest
        RectWorld(b, cx - topW * 0.5f + 2f, baseY - h, MathF.Max(2f, topW * 0.40f), 2f,
            Color.Lerp(BioPulse, BoneBright, 0.35f + 0.45f * pulse) * (alpha * flash));
    }

    // =========================================================================
    // 5. Underground Burrowing Eruption (EruptionTick 1..100 at s.Eruption)
    //    1..72 : Splintering earth mound, oozing ichor, bubbling blisters &
    //            continuous mud/dirt clod spray (NO artificial UI brackets so
    //            ChapterEffects' golden Sight reticle remains 100% clean!)
    //    73..100: Violent mud & rock geyser, curved chitin/bone mandibles &
    //             expanding radial shockwave dust collar
    // =========================================================================

    private static void DrawEruptionSequence(
        SpriteBatch b, in ChapterScene s, float fade, bool reduced, float flash)
    {
        int t = s.EruptionTick;
        if (t <= 0 || t > 100) return;

        Vector2 at = s.Eruption;
        float sx = at.X - Main.screenPosition.X;
        if (sx < -180f || sx > Main.screenWidth + 180f)
            return;

        float cx = Snap2(at.X);
        float gy = Snap2(at.Y);
        int seed = ((int)at.X * 31) ^ ((int)at.Y * 17);
        Color earthLightT = SampleTint(at, 0.48f, Color.Transparent, 0f);
        Color eDark = ApplyTint(EarthDark, earthLightT);
        Color eMid = ApplyTint(EarthMid, earthLightT);
        Color eLight = ApplyTint(EarthLight, earthLightT);

        // --- Beat 1: Subterranean Churning Telegraph (Ticks 1..72) ---
        if (t <= 72)
        {
            float prog = t / 72f;
            float smooth = Smooth(prog);
            float urgent = Clamp01((t - 42f) / 30f);
            float jitter = (reduced ? 1f : 2.5f) * MathF.Sin(t * 1.55f) * (0.35f + 0.65f * prog);

            // Asymmetric jagged heaving dirt mound (2 stepped lobes, organic silhouette!)
            float moundW = SnapEven(MathHelper.Lerp(34f, 82f, smooth));
            float moundH = SnapEven(MathHelper.Lerp(6f, 16f, smooth));
            SlopedPlinthWorld(b, cx + jitter, gy + 2f, moundW, SnapEven(moundW * 0.56f), moundH,
                eDark, eMid, eLight, fade);

            // Splintered side soil slabs tilting outward as underground pressure builds
            for (int side = -1; side <= 1; side += 2)
            {
                float slabX = cx + side * (moundW * 0.46f + 4f) + jitter * 0.6f;
                float slabH = SnapEven(4f + 8f * smooth);
                RectWorld(b, slabX - 8f, gy - slabH - 2f, 16f, slabH + 4f, Ink * (fade * 0.90f));
                RectWorld(b, slabX - 6f, gy - slabH, 12f, slabH, eDark * fade);
                RectWorld(b, slabX - 4f, gy - slabH, 8f, 2f, eLight * fade);
            }

            // Oozing pressurized magenta-crimson ichor fissure splitting across the mound base
            float crackW = SnapEven(MathHelper.Lerp(12f, 60f, prog * prog));
            float glowPulse = 0.62f + 0.38f * MathF.Sin(t * (0.28f + urgent * 0.36f));
            Color crackCol = Color.Lerp(SporeHot, BioPulse, urgent);
            RectWorld(b, cx - crackW * 0.5f, gy - 4f, crackW, 4f, crackCol * (fade * glowPulse * flash));
            if (urgent > 0.1f)
                RectWorld(b, cx - crackW * 0.25f, gy - 4f, MathF.Max(4f, crackW * 0.5f), 2f, BioCore * (fade * urgent * flash));

            // Continuously kicked-up splashing mud & dirt clods (飞溅泥土) arcing outward!
            int clods = reduced ? 4 : 8;
            for (int i = 0; i < clods; i++)
            {
                float speed = 0.048f + (i % 3) * 0.015f;
                float cyc = Frac(t * speed + i * 0.17f);
                float spread = HashSigned(seed + i * 29);
                float dx = spread * (16f + cyc * (28f + 36f * prog));
                float hopY = MathF.Sin(cyc * MathHelper.Pi) * (16f + 34f * prog + (i % 2) * 10f);
                float sz = (i % 3 == 0) ? 6f : 4f;
                float ca = MathF.Sin(cyc * MathHelper.Pi) * fade;
                if (ca <= 0.08f) continue;

                BoxWorld(b, cx + dx, gy - moundH * 0.6f - hopY, sz + 4f, sz + 4f, Ink * (ca * 0.85f));
                BoxWorld(b, cx + dx, gy - moundH * 0.6f - hopY, sz, sz, (i % 4 == 0 ? FleshMid : (i % 2 == 0 ? eMid : eLight)) * ca);
            }
            return;
        }

        // --- Beat 2 & 3: Violent Mud/Rock Geyser & Mandible Breach (Tick 73..100) ---
        int post = t - 73; // 0..27
        float surge = post <= 5
            ? Smooth(Clamp01((post + 1f) / 5f))
            : 1f - Smooth(Clamp01((post - 8f) / 18f));
        float burstFade = 1f - Clamp01(post / 27f);

        // Shattered jagged crater rim & abyssal throat
        float pitW = SnapEven(MathHelper.Lerp(88f, 56f, 1f - burstFade));
        RectWorld(b, cx - pitW * 0.5f - 2f, gy - 6f, pitW + 4f, 12f, Ink * (fade * burstFade));
        RectWorld(b, cx - pitW * 0.5f, gy - 4f, pitW, 8f, HiveAbyss * (fade * burstFade));
        RectWorld(b, cx - pitW * 0.34f, gy - 2f, SnapEven(pitW * 0.68f), 4f, SporeHot * (fade * burstFade * flash));

        // Upheaved jagged mud lips flanking crater
        for (int side = -1; side <= 1; side += 2)
        {
            float lx = cx + side * (pitW * 0.48f);
            SlopedPlinthWorld(b, lx, gy + 2f, 22f, 10f, 10f * burstFade, eDark, eMid, eLight, fade * burstFade);
        }

        // Erupting organic curved chitin-and-bone burrowing mandibles
        if (surge > 0.04f)
        {
            float mainH = SnapEven(86f * surge);
            float sideH = SnapEven(56f * surge);
            float spikeA = fade * MathF.Min(1f, surge * 1.4f);

            DrawChitinSpikeWorld(b, cx, gy - 2f, 20f, mainH, 0f, spikeA);
            DrawChitinSpikeWorld(b, cx - 22f, gy, 14f, sideH, -12f * surge, spikeA);
            DrawChitinSpikeWorld(b, cx + 22f, gy, 14f, sideH, 12f * surge, spikeA);
        }

        // Expanding ground shockwave & dust collar (ticks 73..86)
        if (post <= 13)
        {
            float st = post / 13f;
            float ringW = SnapEven(MathHelper.Lerp(48f, 168f, Smooth(st)));
            float ringA = (1f - st) * fade * flash;
            RectWorld(b, cx - ringW * 0.5f, gy - 6f, ringW, 4f, BioPulse * (ringA * 0.80f));
            RectWorld(b, cx - ringW * 0.34f, gy - 4f, SnapEven(ringW * 0.68f), 2f, BioCore * ringA);
            for (int side = -1; side <= 1; side += 2)
                BoxWorld(b, cx + side * ringW * 0.5f, gy - 10f * (1f - st * 0.4f), 10f, 14f * (1f - st * 0.35f), eLight * (ringA * 0.85f));
        }

        // High-energy ballistic mud splatter, dirt slabs & ichor droplets arcing outward with gravity
        int debrisCount = reduced ? 7 : 14;
        float dt = post / 27f;
        for (int i = 0; i < debrisCount; i++)
        {
            float spread = HashSigned(seed + i * 53);
            float speedX = spread * (64f + Hash01(seed + i * 19) * 86f);
            float launchY = 82f + Hash01(seed + i * 37) * 96f;
            float px = cx + speedX * dt;
            float py = gy - 6f - (launchY * dt - 168f * dt * dt);
            if (py > gy + 4f) py = gy + 4f;

            float sz = i % 4 == 0 ? 10f : (i % 2 == 0 ? 6f : 4f);
            float da = Clamp01((1f - dt) * 1.45f) * fade;
            BoxWorld(b, px, py, sz + 4f, sz + 4f, Ink * (da * 0.88f));
            Color chunkCol = (i % 5 == 0) ? SporeHot : (i % 2 == 0 ? eDark : eMid);
            BoxWorld(b, px, py, sz, sz, chunkCol * da);
            if (sz >= 6f)
                BoxWorld(b, px - 2f, py - 2f, MathF.Max(2f, sz - 4f), 2f, (i % 5 == 0 ? BioPulse : eLight) * (da * 0.90f));
        }
    }

    private static void DrawChitinSpikeWorld(
        SpriteBatch b, float baseX, float baseY, float baseW, float height, float leanX, float alpha)
    {
        if (height < 6f || alpha <= 0.02f) return;
        const int tiers = 5;
        float tierH = SnapEven(MathF.Max(4f, height / tiers));
        for (int i = 0; i < tiers; i++)
        {
            float frac = i / (float)tiers;
            float curve = frac * frac; // organic curved talon bend
            float tw = SnapEven(MathF.Max(4f, baseW * (1f - frac * 0.82f)));
            float tx = Snap2(baseX + leanX * curve - tw * 0.5f);
            float ty = Snap2(baseY - (i + 1) * tierH);

            RectWorld(b, tx - 2f, ty - 2f, tw + 4f, tierH + 4f, Ink * alpha);
            Color fill = i < 2 ? ChitinMid : BoneMid;
            Color rim = i < 2 ? ChitinBright : BoneBright;
            RectWorld(b, tx, ty, tw, tierH, fill * alpha);
            RectWorld(b, tx, ty, MathF.Max(2f, tw - 4f), MathF.Max(2f, tierH - 2f), rim * alpha);
            if (i == tiers - 1)
                RectWorld(b, tx, ty, MathF.Max(2f, tw * 0.5f), 2f, BoneSpec * alpha);
        }
    }
}
