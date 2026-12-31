using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Graphics;

// Pure client-side pixel-geometry renderer for the Orbital Lance Strike.
// Preserves exact ±SupportPulse.OrbitalHalfWidth (±76px) damage boundaries,
// 2x2 Terraria pixel snapping, day/night sky contrast, ReduceFlashes safety,
// and zero per-frame heap allocations.
internal static class OrbitalLanceRenderer
{
    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static void RectWorld(float worldCenterX, float worldTopY, float width, float height, Color color)
    {
        if (width <= 0.5f || height <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float w = Math.Max(2f, Snap2(width + 1f));
        float h = Math.Max(2f, Snap2(height + 1f));
        float x = Snap2(worldCenterX - w * 0.5f) - Main.screenPosition.X;
        float y = Snap2(worldTopY) - Main.screenPosition.Y;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, new Vector2(x, y),
            new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None);
    }

    private static void RectWorldEdges(float leftX, float rightX, float topY, float height, Color color)
    {
        float w = rightX - leftX;
        if (w <= 0.5f || height <= 0.5f) return;
        RectWorld((leftX + rightX) * 0.5f, topY, w, height, color);
    }

    private static float ComputeNightFactor()
    {
        Color sky = Main.ColorOfTheSkies;
        float luma = (sky.R * 0.299f + sky.G * 0.587f + sky.B * 0.114f) / 255f;
        return MathHelper.Clamp((0.56f - luma) / 0.44f, 0f, 1f);
    }

    private static void ComputeVerticalBounds(Vector2 pad, out float viewTopY, out float deckY)
    {
        float zoomY = Math.Max(0.5f, Main.GameViewMatrix.Zoom.Y);
        float halfH = Main.screenHeight * 0.5f / zoomY;
        float centerY = Main.screenPosition.Y + Main.screenHeight * 0.5f;
        viewTopY = centerY - halfH;
        float minSkyY = pad.Y - SupportPulse.OrbitalSkyHeight + 64f;
        float maxDeckY = pad.Y - 176f;
        deckY = MathHelper.Clamp(viewTopY + 62f, minSkyY, Math.Max(minSkyY, maxDeckY));
    }

    internal static void Draw(Vector2 site, int age)
    {
        if (age < 1) return;

        Vector2 pad = site - Vector2.UnitY * 3f;
        float half = SupportPulse.OrbitalHalfWidth;
        Vector2 sky = pad - Vector2.UnitY * SupportPulse.OrbitalSkyHeight;
        ComputeVerticalBounds(pad, out float viewTopY, out float deckY);
        float night = ComputeNightFactor();

        if (age < 120)
        {
            DrawDesignationAndCharge(pad, sky, half, viewTopY, deckY, age, night);
            return;
        }

        if (age < 170)
        {
            DrawMainStrike(pad, half, viewTopY, deckY, age, night);
            return;
        }

        DrawAfterglowCollapse(pad, half, viewTopY, deckY, age, night);
    }

    // -------------------------------------------------------------------------
    // Beat 1 (Age 1..84): Exact ±76px hazard corridor
    // Beat 2 (Age 85..119): Cloud-base glow awakening, sky rift parting,
    //                       stepped inward plasma tendrils & pinch telegraph
    // -------------------------------------------------------------------------
    private static void DrawDesignationAndCharge(
        Vector2 pad, Vector2 sky, float half, float viewTopY, float deckY, int age, float night)
    {
        float t = age / 120f;
        bool charging = age >= 85;
        float chargeT = charging ? (age - 85f) / 35f : 0f;
        float reducedMul = BattleEffects.Reduced ? 0.62f : 1f;
        float flash = BattleEffects.Flash;

        // 1. Exact ±76px hazard rails (1:1 with SupportPulse.Column(Site)).
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 border = Vector2.UnitX * (side * half);
            Color railCol = charging
                ? Color.Lerp(Color.OrangeRed, new Color(92, 224, 255), chargeT * 0.62f)
                : Color.OrangeRed;
            BattleEffects.Line(pad + border, sky + border, railCol * (0.44f + 0.42f * t), charging ? 2f : 2f);

            int speed = charging ? 4 : 2;
            float railSpan = Math.Min(640f, pad.Y - viewTopY + 40f);
            int ticks = (int)(railSpan / 44f) + 1;
            for (int i = 0; i < ticks; i++)
            {
                Vector2 p = pad + border - Vector2.UnitY * (i * 44f + (age * speed) % 44f);
                BattleEffects.Line(p, p + new Vector2(-side * 8f, 10f), railCol * 0.86f, 2f);
            }
        }

        EngineEffects.GroundBrackets(pad, half, 30f, Color.Gold * 0.94f, 3f);
        BattleEffects.Line(pad - Vector2.UnitX * half, pad + Vector2.UnitX * half, Color.Orange * 0.92f, 4f);
        BattleEffects.Sight(pad - Vector2.UnitY * 38f, 74f - 40f * t,
            charging ? new Color(170, 244, 255) : Color.Gold, age * 0.055f);

        // 2. Cloud-base pre-glow & tearing sky rift during Beat 2 (Age 85..119).
        if (charging)
        {
            float open = MathF.Pow(chargeT, 0.78f);
            DrawCloudDeckBack(pad.X, viewTopY, deckY, half, open * 0.82f, 0.35f + 0.65f * open, age, night, charging: true);
        }

        // 3. Central lock-on laser & stepped cobalt-rimmed charge shaft.
        float shaftTop = charging ? deckY + 2f : viewTopY - 8f;
        if (!charging)
        {
            RectWorld(pad.X, shaftTop, 4f, pad.Y - shaftTop, new Color(24, 145, 240, 0) * (0.35f * flash));
            RectWorld(pad.X, shaftTop, 2f, pad.Y - shaftTop, new Color(130, 232, 255) * (0.45f + 0.35f * t));
            return;
        }

        float shaftW = MathHelper.Lerp(4f, 18f, chargeT * chargeT);
        // Dark cobalt rim so the tightening lance reads crisply in daylight.
        RectWorld(pad.X, shaftTop, shaftW + 6f, pad.Y - shaftTop,
            new Color(14, 42, 96) * ((0.52f - 0.24f * night) * (0.45f + 0.55f * chargeT)));
        RectWorld(pad.X, shaftTop, shaftW * 2.1f, pad.Y - shaftTop,
            new Color(38, 175, 255, 0) * (0.34f * chargeT * flash));
        RectWorld(pad.X, shaftTop, shaftW, pad.Y - shaftTop,
            Color.Lerp(new Color(44, 194, 255), new Color(175, 248, 255), chargeT) * (0.78f + 0.18f * chargeT));
        RectWorld(pad.X, shaftTop, Math.Max(2f, shaftW * 0.36f), pad.Y - shaftTop,
            Color.White * (0.68f + 0.26f * chargeT) * reducedMul);

        // Front breach collar & cloud lightning sit in front of the descending charge shaft.
        {
            float open = MathF.Pow(chargeT, 0.78f);
            DrawCloudDeckFront(pad.X, deckY, half, open * 0.82f, 0.35f + 0.65f * open, age, night, charging: true);
        }

        // 4. Stepped pixel plasma tendrils pulling inward from exact ±76px borders (no rigid straight sticks).
        int tendrilCount = BattleEffects.Reduced ? 2 : 4;
        float spanY = Math.Max(140f, pad.Y - deckY - 36f);
        for (int i = 0; i < tendrilCount; i++)
        {
            int side = (i & 1) == 0 ? 1 : -1;
            float cycle = ((age * 9f + i * 117f) % spanY);
            float baseY = pad.Y - 28f - cycle;
            float outerX = pad.X + side * (half - 4f);
            float innerX = pad.X + side * (shaftW * 0.5f + 2f);
            DrawSteppedTendril(outerX, baseY, innerX, baseY - 22f, age + i * 19,
                new Color(112, 236, 255) * (0.72f * chargeT * reducedMul),
                new Color(20, 66, 138) * (0.55f * chargeT));
        }

        // 5. Final 7-tick "Pinch & Ignition" compression ring dropping from rift to ground.
        if (age >= 113)
        {
            float dropT = (age - 113f) / 7f;
            float ringY = MathHelper.Lerp(deckY + 12f, pad.Y - 12f, dropT * dropT);
            float ringR = MathHelper.Lerp(half * 0.92f, half * 0.56f, dropT);
            EngineEffects.GroundEllipse(new Vector2(pad.X, ringY), ringR, ringR * 0.24f,
                new Color(150, 246, 255) * (0.90f * reducedMul), 3f, 20);
            EngineEffects.GroundEllipse(new Vector2(pad.X, ringY), ringR * 0.62f, ringR * 0.15f,
                Color.White * (0.85f * reducedMul), 2f, 16);
        }
    }

    // -------------------------------------------------------------------------
    // Beat 3 (Age 120..170): Full Orbital Lance Strike
    // -------------------------------------------------------------------------
    private static void DrawMainStrike(
        Vector2 pad, float half, float viewTopY, float deckY, int age, float night)
    {
        // Fast 3-tick hammer-drop from rift to ground on Age 120..122 for visceral downward arrival.
        float strikeAge = age - 120f;
        float descentRatio = MathHelper.Clamp((strikeAge + 1.4f) / 3.2f, 0.45f, 1f);
        float beamTopY = deckY + 2f;
        float beamBottomY = MathHelper.Lerp(deckY + 48f, pad.Y, descentRatio);
        float onsetIntensity = MathHelper.Clamp(0.76f + strikeAge * 0.08f, 0.76f, 1f);

        // 1. Back Cloud-Base Glow & Readable Sky Rift (parted clouds behind the erupting lance).
        DrawCloudDeckBack(pad.X, viewTopY, deckY, half, 1f, onsetIntensity, age, night, charging: false);

        // 2. Irregular-Contour Main Beam Column emerging out of the cloud rift (NO flat parallel bars).
        DrawIrregularBeamColumn(pad.X, beamTopY, deckY, beamBottomY, half, 1f, onsetIntensity, age, night);

        // 3. Intermittent High-Speed Downward Light Streams & Mach Collars.
        DrawVerticalLightStreams(pad.X, deckY + 8f, beamBottomY - 6f, half, 1f, onsetIntensity, age);

        // 4. Front Cloud-Breach Collar & Lateral Cloud Lightning (wraps around beam throat for true cloud-piercing depth).
        DrawCloudDeckFront(pad.X, deckY, half, 1f, onsetIntensity, age, night, charging: false);

        // 5. Crisp Ground Impact Splash & Exact ±76px Footprint Ticks.
        if (descentRatio >= 0.94f)
            DrawGroundImpactSplash(pad, half, age, night);
    }

    // -------------------------------------------------------------------------
    // Beat 4 (Age 170..224): Rapid Beam Collapse, Sealing Rift & Thermal Afterglow
    // -------------------------------------------------------------------------
    private static void DrawAfterglowCollapse(
        Vector2 pad, float half, float viewTopY, float deckY, int age, float night)
    {
        float coolT = MathHelper.Clamp((age - 170f) / 52f, 0f, 1f);
        float riftFade = MathHelper.Clamp(1f - (age - 170f) / 46f, 0f, 1f);
        float beamFade = MathHelper.Clamp(1f - (age - 170f) / 22f, 0f, 1f);
        float reducedMul = BattleEffects.Reduced ? 0.65f : 1f;
        float flash = BattleEffects.Flash;

        // 1. Sealing sky rift & fading cloud underside glow (back layer).
        if (riftFade > 0.02f)
        {
            DrawCloudDeckBack(pad.X, viewTopY, deckY, half,
                MathHelper.Lerp(0.18f, 0.95f, riftFade), riftFade * 0.85f, age, night, charging: false);
        }

        // 2. Collapsing irregular beam pinching inward rapidly over Age 170..192.
        if (beamFade > 0.03f)
        {
            float widthScale = beamFade * beamFade;
            DrawIrregularBeamColumn(pad.X, deckY + 2f, deckY, pad.Y, half, widthScale, beamFade, age, night);
            if (beamFade > 0.25f)
                DrawVerticalLightStreams(pad.X, deckY + 8f, pad.Y - 8f, half, widthScale, beamFade * 0.8f, age);
        }
        else if (age < 214)
        {
            // Lingering dark-rimmed ionized after-thread snapping upward from ground.
            float threadFade = MathHelper.Clamp((214f - age) / 22f, 0f, 1f);
            float topY = MathHelper.Lerp(deckY + 24f, pad.Y - 28f, 1f - threadFade);
            const float stepH = 18f;
            for (float y = topY; y < pad.Y - 4f; y += stepH)
            {
                float wave = MathF.Sin(y * 0.07f + age * 0.42f) * 6f;
                float cx = pad.X + Snap2(wave);
                float segH = Math.Min(stepH, pad.Y - y);
                RectWorld(cx, y, 6f, segH, new Color(22, 86, 152, 0) * (0.32f * threadFade * flash));
                RectWorld(cx, y, 2f, segH, new Color(138, 232, 255) * (0.55f * threadFade * reducedMul));
            }
        }

        // Front breach collar sealing over the collapsing throat.
        if (riftFade > 0.08f)
        {
            DrawCloudDeckFront(pad.X, deckY, half,
                MathHelper.Lerp(0.18f, 0.95f, riftFade), riftFade * 0.72f, age, night, charging: false);
        }

        // 3. Lingering ground thermal bed & rising heat shimmer ribbons along exact ±76px footprint.
        float groundGlow = MathHelper.Clamp(1f - coolT * 0.92f, 0f, 1f);
        if (groundGlow > 0.03f)
        {
            float bedW = half * 2f * (0.72f + 0.28f * groundGlow);
            // Dark scorched thermal trough + cooling cyan-amber core fissures.
            RectWorld(pad.X, pad.Y - 4f, bedW + 8f, 6f, new Color(16, 22, 34) * (0.68f * groundGlow));
            Color emberTint = Color.Lerp(new Color(90, 226, 255), new Color(255, 168, 72), coolT * 0.65f);
            RectWorld(pad.X, pad.Y - 6f, bedW * 0.94f, 8f,
                new Color(emberTint.R, emberTint.G, emberTint.B, 0) * (0.34f * groundGlow * flash));
            RectWorld(pad.X, pad.Y - 3f, bedW * 0.72f, 2f, emberTint * (0.82f * groundGlow * reducedMul));

            // Stepped cooling ember cracks + gentle rising heat shimmer threads.
            int wisps = BattleEffects.Reduced ? 3 : 6;
            for (int i = 0; i < wisps; i++)
            {
                float frac = (i + 0.5f) / wisps - 0.5f;
                float wx = pad.X + frac * (half * 1.65f) + MathF.Sin(age * 0.14f + i * 2.1f) * 4f;
                float rise = ((age * 2.2f + i * 29f) % 66f);
                float wispAlpha = MathF.Sin((rise / 66f) * MathHelper.Pi) * groundGlow * 0.52f * reducedMul;
                if (wispAlpha > 0.03f)
                    RectWorld(wx, pad.Y - 12f - rise, 2f, 12f, emberTint * wispAlpha);
            }
        }
    }

    // -------------------------------------------------------------------------
    // Pillar 1: Layered Cloud-Base Glow & Readable Sky Rift (Back + Front Depth)
    // -------------------------------------------------------------------------
    private static void DrawCloudDeckBack(
        float centerX, float viewTopY, float deckY, float half,
        float openScale, float intensity, int age, float night, bool charging)
    {
        if (intensity <= 0.02f || openScale <= 0.02f) return;

        float flash = BattleEffects.Flash;
        float reducedMul = BattleEffects.Reduced ? 0.62f : 1f;
        float pulse = BattleEffects.Reduced ? 1f : (0.92f + 0.08f * MathF.Sin(age * 0.45f));
        float riftHalf = Math.Max(14f, (half * 1.18f) * openScale);

        // A. Stepped dark storm-cloud pressure shelves (strong daylight silhouette contrast, softer at night).
        float darkAlphaBase = MathHelper.Lerp(0.54f, 0.22f, night) * intensity;
        Color cloudDark = new(14, 26, 52);
        Color cloudMid = new(28, 62, 114);

        ReadOnlySpan<float> shelfY = stackalloc float[] { -44f, -32f, -20f, -8f, 2f };
        ReadOnlySpan<float> shelfW = stackalloc float[] { 2.85f, 2.52f, 2.12f, 1.72f, 1.32f };
        ReadOnlySpan<float> shelfH = stackalloc float[] { 14f, 14f, 12f, 10f, 8f };

        for (int i = 0; i < shelfY.Length; i++)
        {
            float jitter = Snap2(MathF.Sin(i * 2.3f + age * 0.08f) * 6f);
            float w = riftHalf * 2f * shelfW[i];
            float y = deckY + shelfY[i];
            float layerFade = 1f - i * 0.11f;
            RectWorld(centerX + jitter, y, w, shelfH[i], cloudDark * (darkAlphaBase * layerFade));
            if (i >= 1)
            {
                float rimW = w * 0.88f;
                RectWorld(centerX - jitter * 0.5f, y + shelfH[i] - 2f, rimW, 2f,
                    cloudMid * (darkAlphaBase * 0.92f));
            }
        }

        // B. 3-tier layered cloud-base bounce glow (cold-blue scatter -> cyan ion rim -> pale breach lip).
        float glowBoost = MathHelper.Lerp(1.0f, 0.86f, night) * intensity * flash * pulse;
        Color outerScatter = new(28, 122, 232, 0);
        Color midBounce = new(68, 214, 255, 0);
        Color innerLip = charging ? new Color(255, 214, 130, 0) : new Color(210, 250, 255, 0);

        RectWorld(centerX, deckY - 26f, riftHalf * 5.1f, 46f, outerScatter * (0.24f * glowBoost));
        RectWorld(centerX, deckY - 14f, riftHalf * 3.9f, 32f, outerScatter * (0.28f * glowBoost));
        RectWorld(centerX, deckY - 4f, riftHalf * 2.9f, 18f, midBounce * (0.34f * glowBoost));
        RectWorld(centerX, deckY + 4f, riftHalf * 2.15f, 10f, innerLip * (0.38f * glowBoost));

        // C. Readable jagged Sky Rift opening (obsidian-indigo fissure bordered by serrated cyan/white teeth,
        // with a high-altitude orbital descent shaft visibly punching from upper atmosphere into the rift).
        float riftTop = Math.Min(viewTopY - 8f, deckY - 52f);
        float riftBot = deckY + 14f;
        const float riftStep = 8f;
        int sliceIdx = 0;
        for (float y = riftTop; y < riftBot; y += riftStep, sliceIdx++)
        {
            float v = MathHelper.Clamp((y - riftTop) / Math.Max(1f, riftBot - riftTop), 0f, 1f);
            // Hourglass-to-funnel atmospheric tear: narrows higher in the cloud deck, widens at breach mouth.
            float funnel = MathHelper.Lerp(0.58f, 1.04f, MathF.Sqrt(v));
            float jagL = Snap2((MathF.Sin(sliceIdx * 1.9f + age * 0.28f) + 0.5f * MathF.Cos(sliceIdx * 3.1f)) * 9f);
            float jagR = Snap2((MathF.Cos(sliceIdx * 2.1f - age * 0.31f) + 0.5f * MathF.Sin(sliceIdx * 2.7f)) * 9f);

            float lx = centerX - riftHalf * funnel + jagL;
            float rx = centerX + riftHalf * funnel + jagR;

            // Dark-indigo rift border teeth (2x2 pixel stepped frame).
            RectWorldEdges(lx - 6f, rx + 6f, y, riftStep, new Color(10, 22, 50) * (0.68f * intensity * (1f - 0.35f * night)));
            // Serrated cyan plasma tear lip.
            RectWorldEdges(lx - 2f, rx + 2f, y, riftStep, new Color(46, 188, 255) * (0.72f * intensity * reducedMul));
            // Incandescent rift interior (brighter near breach mouth).
            Color interior = charging
                ? Color.Lerp(new Color(88, 214, 255), new Color(255, 236, 175), v * 0.45f)
                : Color.Lerp(new Color(128, 236, 255), Color.White, 0.25f + 0.55f * v);
            RectWorldEdges(lx + 8f, rx - 8f, y, riftStep, interior * (0.78f * intensity * reducedMul));
        }
    }

    private static void DrawCloudDeckFront(
        float centerX, float deckY, float half,
        float openScale, float intensity, int age, float night, bool charging)
    {
        if (intensity <= 0.02f || openScale <= 0.02f) return;

        float flash = BattleEffects.Flash;
        float reducedMul = BattleEffects.Reduced ? 0.62f : 1f;
        float riftHalf = Math.Max(14f, (half * 1.18f) * openScale);

        // D. Foreground cloud-parting lip brackets & foreshortened breach throat collar (overlaps beam top!).
        float throatR = Math.Min(half * 1.16f, riftHalf * 0.96f);
        Vector2 throatCenter = new(centerX, deckY + 10f);

        // Parted storm-cloud rim curls flanking left and right of the emerging beam throat.
        float curlAlpha = MathHelper.Lerp(0.62f, 0.28f, night) * intensity;
        for (int side = -1; side <= 1; side += 2)
        {
            float cx = centerX + side * (throatR + 18f);
            RectWorld(cx, deckY - 2f, 44f, 10f, new Color(16, 30, 60) * curlAlpha);
            RectWorld(cx - side * 12f, deckY + 6f, 28f, 6f, new Color(26, 62, 118) * (curlAlpha * 0.95f));
            RectWorld(cx - side * 16f, deckY + 10f, 18f, 2f, new Color(110, 236, 255) * (0.78f * intensity * reducedMul));
        }

        EngineEffects.GroundEllipse(throatCenter, throatR + 6f, throatR * 0.24f,
            new Color(14, 42, 98) * (0.72f * intensity * (1f - 0.3f * night)), 4f, 20);
        EngineEffects.GroundEllipse(throatCenter, throatR, throatR * 0.20f,
            new Color(110, 238, 255) * (0.88f * intensity * reducedMul), 3f, 20);
        EngineEffects.GroundEllipse(throatCenter, throatR * 0.64f, throatR * 0.13f,
            Color.White * (0.78f * intensity * reducedMul), 2f, 16);

        // E. Short lateral stepped cloud-lightning veins crackling outward along the cloud underside.
        if (!BattleEffects.Reduced && intensity > 0.45f)
        {
            int forks = charging ? 2 : 4;
            int seedTick = age / 3;
            for (int f = 0; f < forks; f++)
            {
                int side = (f & 1) == 0 ? 1 : -1;
                float startX = centerX + side * (riftHalf * 0.82f);
                float startY = deckY - 4f + (f / 2) * 14f;
                float len = (36f + ((seedTick * 29 + f * 43) % 52)) * openScale;
                DrawHorizontalCloudFork(startX, startY, side, len, seedTick + f * 17,
                    new Color(165, 245, 255) * (0.78f * intensity),
                    new Color(22, 92, 196, 0) * (0.38f * intensity * flash));
            }
        }
    }

    // -------------------------------------------------------------------------
    // Pillar 3: Irregular-Contour Main Beam Column (NO solid rectangular blocks)
    // -------------------------------------------------------------------------
    private static void DrawIrregularBeamColumn(
        float centerX, float topY, float deckY, float bottomY, float half,
        float widthScale, float intensity, int age, float night)
    {
        if (widthScale <= 0.02f || intensity <= 0.02f || bottomY <= topY + 4f) return;

        float flash = BattleEffects.Flash;
        float reducedMul = BattleEffects.Reduced ? 0.72f : 1f;
        float maxSolidHalf = (half - 2f) * widthScale; // Strictly inside ±76px damage box!
        const float stepH = 14f;

        Color sheathAdditive = new(24, 138, 255, 0);
        Color darkRim = new(14, 44, 104);
        Color outerCerulean = new(28, 162, 244);
        Color innerCyan = new(96, 232, 255);
        Color hotSpine = new(230, 252, 255);

        float darkRimAlpha = MathHelper.Lerp(0.76f, 0.42f, night) * intensity;
        float bodyAlpha = intensity * (BattleEffects.Reduced ? 0.72f : 0.90f);
        float spineAlpha = intensity * (BattleEffects.Reduced ? 0.72f : 0.92f);

        // Downward-racing Mach pressure wave phases (speed = 26 px/tick downward).
        float machScroll = age * 26f;

        for (float y = topY; y < bottomY; y += stepH)
        {
            float segH = Math.Min(stepH, bottomY - y);
            float yMid = y + segH * 0.5f;

            // Directional mass envelope: throat flare at deckY, taut pressurized waist, ground impact flare.
            // Keeps mean width around 0.72..0.84 of ±76px so ±10px irregular edges never flat-clip into straight walls.
            float deckProx = MathHelper.Clamp(1f - MathF.Abs(yMid - (deckY + 10f)) / 74f, 0f, 1f);
            float groundProx = MathHelper.Clamp(1f - (bottomY - yMid) / 62f, 0f, 1f);
            float profile = 0.70f + 0.14f * deckProx * deckProx + 0.14f * groundProx * groundProx;

            // Downward-traveling Mach compression bulges (creates unmistakable downward kinetic mass).
            float machWave = 0.5f + 0.5f * MathF.Sin((yMid - machScroll) * 0.036f);
            float machPulse = MathF.Pow(machWave, 3f);
            profile += 0.09f * machPulse;

            // Independent irregular 2px-stepped contour on left & right edges (fast downward boil).
            float phase = yMid * 0.044f - age * 0.62f;
            float leftNoise = MathF.Sin(phase) * 7.5f
                + MathF.Cos(yMid * 0.105f - age * 0.95f) * 5.0f
                + MathF.Sin(yMid * 0.19f + age * 0.41f) * 3.0f;
            float rightNoise = MathF.Cos(phase * 1.07f + 1.3f) * 7.5f
                + MathF.Sin(yMid * 0.112f - age * 0.88f + 0.7f) * 5.0f
                + MathF.Cos(yMid * 0.18f + age * 0.37f) * 3.0f;

            float jitterScale = (BattleEffects.Reduced ? 0.65f : 1f) * widthScale;
            float leftHalf = MathHelper.Clamp(half * profile * widthScale + Snap2(leftNoise * jitterScale), 4f * widthScale, maxSolidHalf);
            float rightHalf = MathHelper.Clamp(half * profile * widthScale + Snap2(rightNoise * jitterScale), 4f * widthScale, maxSolidHalf);

            float lx = centerX - leftHalf;
            float rx = centerX + rightHalf;

            // Layer A: Soft irregular additive atmospheric sheath (breathes gently around ±76..86px).
            float haloPad = (10f + 6f * machPulse) * widthScale;
            RectWorldEdges(lx - haloPad, rx + haloPad, y, segH,
                sheathAdditive * ((0.22f + 0.08f * machPulse) * intensity * flash));

            // Layer B: Jagged dark-cobalt pixel silhouette rim (2-4px outside solid body for crisp daylight contrast).
            RectWorldEdges(lx - 4f, rx + 4f, y, segH, darkRim * darkRimAlpha);

            // Layer C1: Outer stepped cerulean plasma shell.
            RectWorldEdges(lx, rx, y, segH, outerCerulean * bodyAlpha);

            // Layer C2: Inner turbulent electric-cyan plasma (offset slightly per slice so silhouette feels alive).
            float innerDrift = Snap2((leftNoise - rightNoise) * 0.25f);
            float innerHalfL = Math.Max(2f, leftHalf * 0.64f - 2f);
            float innerHalfR = Math.Max(2f, rightHalf * 0.64f - 2f);
            RectWorldEdges(centerX - innerHalfL + innerDrift, centerX + innerHalfR + innerDrift, y, segH,
                innerCyan * (bodyAlpha * 0.96f));

            // Layer D: Narrower undulating incandescent spine (pinches between Mach nodes, widens at pressure nodes).
            float spineHalf = Math.Max(2f, (leftHalf + rightHalf) * (0.14f + 0.09f * machPulse));
            float spineShift = Snap2(MathF.Sin(yMid * 0.06f - age * 0.75f) * 4f * widthScale);
            RectWorld(centerX + spineShift, y, spineHalf * 2f, segH, hotSpine * spineAlpha);

            // Peak pressure highlight pixel core strictly at Mach wave crests (never a flat full-height white wall).
            if (machPulse > 0.58f && widthScale > 0.35f)
            {
                float peakW = Math.Max(2f, spineHalf * 1.15f);
                RectWorld(centerX + spineShift, y, peakW, segH, Color.White * ((machPulse - 0.5f) * 1.6f * spineAlpha * reducedMul));
            }
        }
    }

    // -------------------------------------------------------------------------
    // Pillar 4: Intermittent High-Speed Downward Light Streams & Mach Collars
    // -------------------------------------------------------------------------
    private static void DrawVerticalLightStreams(
        float centerX, float topY, float bottomY, float half, float widthScale, float intensity, int age)
    {
        float span = bottomY - topY;
        if (span < 32f || widthScale <= 0.12f || intensity <= 0.05f) return;

        float reducedMul = BattleEffects.Reduced ? 0.68f : 1f;
        float flash = BattleEffects.Flash;

        // 1. Discontinuous high-speed downward streaks with bright leading droplet tips (readable even in a still frame!).
        int lanes = BattleEffects.Reduced ? 5 : 10;
        for (int i = 0; i < lanes; i++)
        {
            // Deterministic lane placement across [-0.90, +0.90] of exact ±76px corridor.
            float laneFrac = ((i * 0.381966f + 0.13f) % 1f) * 2f - 1f;
            float sway = MathF.Sin(age * 0.16f + i * 1.73f) * 5f;
            float x = centerX + Snap2((laneFrac * (half - 8f) + sway) * widthScale);

            float speed = 28f + (i % 4) * 7f;
            float cycleSpan = span + 180f + (i % 3) * 55f;
            float headOffset = (age * speed + i * 131f) % cycleSpan;
            float headY = topY + headOffset;
            float segLen = 28f + (i % 4) * 16f;
            float tailY = headY - segLen;

            if (headY < topY || tailY > bottomY) continue;
            float clampedTop = Math.Max(topY, tailY);
            float clampedBot = Math.Min(bottomY, headY);
            float drawH = clampedBot - clampedTop;
            if (drawH < 4f) continue;

            bool outerLane = MathF.Abs(laneFrac) > 0.66f;
            float streakW = outerLane ? 2f : (i % 3 == 0 ? 4f : 2f);

            Color tailCol = outerLane
                ? new Color(56, 204, 255) * (0.72f * intensity * reducedMul)
                : new Color(185, 248, 255) * (0.86f * intensity * reducedMul);

            // Subtle additive glow behind inner streaks.
            if (!outerLane)
                RectWorld(x, clampedTop, streakW + 4f, drawH, new Color(80, 224, 255, 0) * (0.28f * intensity * flash));

            // Broken trailing body.
            RectWorld(x, clampedTop, streakW, drawH, tailCol);

            // Bright leading head droplet at the bottom end of the streak (clear downward directional cue!).
            if (clampedBot >= headY - 2f && clampedBot <= bottomY)
            {
                float tipH = Math.Min(8f, drawH);
                RectWorld(x, clampedBot - tipH, streakW + 2f, tipH, Color.White * (0.92f * intensity * reducedMul));
            }
        }

        // 2. Downward-racing foreshortened Mach shock collars (convey massive vertical momentum).
        int collars = BattleEffects.Reduced ? 2 : 3;
        for (int c = 0; c < collars; c++)
        {
            float progress = ((age * 24f + c * (span / collars)) % span) / span;
            float cy = topY + progress * span;
            float edgeFade = MathF.Sin(progress * MathHelper.Pi);
            if (edgeFade < 0.12f) continue;

            float rx = (half * (0.74f + 0.18f * MathF.Sin(progress * 6f))) * widthScale;
            float ry = Math.Max(4f, rx * 0.18f);
            EngineEffects.GroundEllipse(new Vector2(centerX, cy), rx, ry,
                new Color(145, 244, 255) * (0.64f * edgeFade * intensity * reducedMul), 2f, 18);
        }
    }

    // -------------------------------------------------------------------------
    // Pillar 5: Crisp Ground Impact Splash & Unambiguous ±76px Footprint
    // -------------------------------------------------------------------------
    private static void DrawGroundImpactSplash(Vector2 pad, float half, int age, float night)
    {
        float strikeAge = age - 120f;
        float flash = BattleEffects.Flash;
        float reducedMul = BattleEffects.Reduced ? 0.68f : 1f;

        // 1. Crisp grounded cobalt-obsidian contact trough spanning exact ±76px.
        RectWorld(pad.X, pad.Y - 6f, half * 2f + 8f, 8f,
            new Color(14, 34, 72) * (MathHelper.Lerp(0.76f, 0.45f, night)));
        RectWorld(pad.X, pad.Y - 12f, half * 2.35f, 16f,
            new Color(48, 198, 255, 0) * (0.36f * flash));

        // 2. Short, punchy angular plasma/ejecta splash fins whipping outward & upward from impact shoulders.
        int fins = BattleEffects.Reduced ? 6 : 10;
        for (int i = 0; i < fins; i++)
        {
            int side = (i & 1) == 0 ? 1 : -1;
            int rank = i / 2;
            // Rapid short-lived cycles (6-9 ticks per fin) for sharp, crisp splash snap.
            int cycleLen = 6 + (rank % 3) * 2;
            float life = ((age + rank * 3 + (side > 0 ? 2 : 0)) % cycleLen) / (float)cycleLen;
            float vis = MathF.Sin(life * MathHelper.Pi);
            if (vis < 0.12f) continue;

            float baseOffset = 20f + rank * 14f + life * 16f;
            float startX = pad.X + side * Math.Min(half + 6f, baseOffset);
            float startY = pad.Y - 4f;

            float reachX = (14f + rank * 8f) * (0.55f + 0.75f * life);
            float reachY = (18f + (4 - rank) * 6f) * (0.45f + 0.85f * life);
            float endX = startX + side * reachX;
            float endY = startY - reachY;

            // 3-step chunky pixel splash fin (dark rim -> electric cyan -> hot white root).
            DrawSteppedSplashFin(startX, startY, endX, endY, vis * reducedMul, night);
        }

        // 3. Initial 10-tick hyper-crisp low-profile horizontal ground deflection collar (Age 120..129).
        if (strikeAge < 10f)
        {
            float blastT = strikeAge / 10f;
            float ease = 1f - MathF.Pow(1f - blastT, 2.4f);
            float fade = (1f - blastT) * reducedMul;
            float rx = MathHelper.Lerp(half * 0.9f, SupportPulse.OrbitalShockRadius * 0.95f, ease);
            float ry = MathHelper.Lerp(16f, 24f, ease);

            EngineEffects.GroundEllipse(pad - Vector2.UnitY * 4f, rx, ry,
                new Color(145, 245, 255) * (0.92f * fade), MathHelper.Lerp(5f, 2f, blastT), 24);
            EngineEffects.GroundEllipse(pad - Vector2.UnitY * 4f, rx * 0.74f, ry * 0.68f,
                Color.White * (0.85f * fade), 2f, 20);
        }

        // 4. Compact pressurized Mach contact crown right on the grass line (keeps center enemies readable!).
        float crownPulse = BattleEffects.Reduced ? 1f : (0.93f + 0.07f * MathF.Sin(age * 0.65f));
        EngineEffects.GroundEllipse(pad - Vector2.UnitY * 3f, half * 1.18f * crownPulse, 13f,
            new Color(18, 62, 132) * 0.68f, 4f, 22);
        EngineEffects.GroundEllipse(pad - Vector2.UnitY * 3f, half * 1.06f * crownPulse, 11f,
            new Color(92, 236, 255) * (0.90f * reducedMul), 3f, 22);
        EngineEffects.GroundEllipse(pad - Vector2.UnitY * 3f, half * 0.56f * crownPulse, 6f,
            Color.White * (0.82f * reducedMul), 2f, 16);

        // 5. Subtle exact ±76px ground boundary ticks (unambiguous damage edge without visual noise).
        for (int side = -1; side <= 1; side += 2)
        {
            float bx = pad.X + side * half;
            RectWorld(bx, pad.Y - 12f, 2f, 14f, new Color(242, 202, 108) * 0.78f);
            RectWorld(bx - side * 4f, pad.Y - 2f, 10f, 2f, new Color(242, 202, 108) * 0.78f);
        }
    }

    // -------------------------------------------------------------------------
    // Pixel-Geometry Helpers (strict 2x2 Terraria stepping)
    // -------------------------------------------------------------------------
    private static void DrawSteppedTendril(
        float x0, float y0, float x1, float y1, int seed, Color coreCol, Color rimCol)
    {
        const int segs = 4;
        float prevX = Snap2(x0);
        float prevY = Snap2(y0);
        for (int s = 1; s <= segs; s++)
        {
            float u = s / (float)segs;
            float nx = MathHelper.Lerp(x0, x1, u);
            float ny = MathHelper.Lerp(y0, y1, u);
            if (s < segs)
            {
                float jag = MathF.Sin(seed * 1.7f + s * 2.9f) * 10f;
                ny += jag;
            }
            nx = Snap2(nx);
            ny = Snap2(ny);

            // Horizontal then vertical pixel step (authentic stepped pixel bolt).
            float midX = nx;
            RectWorldEdges(Math.Min(prevX, midX), Math.Max(prevX, midX) + 2f, prevY - 1f, 4f, rimCol);
            RectWorldEdges(Math.Min(prevX, midX), Math.Max(prevX, midX) + 2f, prevY, 2f, coreCol);

            float vTop = Math.Min(prevY, ny);
            float vH = MathF.Abs(ny - prevY) + 2f;
            RectWorld(midX, vTop, 4f, vH, rimCol);
            RectWorld(midX, vTop, 2f, vH, coreCol);

            prevX = nx;
            prevY = ny;
        }
    }

    private static void DrawHorizontalCloudFork(
        float startX, float startY, int dirX, float totalLen, int seed, Color coreCol, Color glowCol)
    {
        const int steps = 4;
        float x = Snap2(startX);
        float y = Snap2(startY);
        float stepLen = totalLen / steps;
        for (int i = 0; i < steps; i++)
        {
            float nextX = Snap2(x + dirX * stepLen);
            float dy = Snap2(MathF.Sin(seed * 2.3f + i * 3.1f) * 8f);
            float nextY = y + dy;
            float fade = 1f - i * 0.22f;

            float lx = Math.Min(x, nextX);
            float rx = Math.Max(x, nextX) + 2f;
            RectWorldEdges(lx, rx, y - 2f, 6f, glowCol * fade);
            RectWorldEdges(lx, rx, y, 2f, coreCol * fade);

            if (MathF.Abs(dy) >= 2f)
            {
                float top = Math.Min(y, nextY);
                RectWorld(nextX, top, 2f, MathF.Abs(dy) + 2f, coreCol * (fade * 0.9f));
            }
            x = nextX;
            y = nextY;
        }
    }

    private static void DrawSteppedSplashFin(
        float x0, float y0, float x1, float y1, float alpha, float night)
    {
        Color rim = new Color(18, 56, 122) * (MathHelper.Lerp(0.74f, 0.42f, night) * alpha);
        Color mid = new Color(76, 224, 255) * (0.90f * alpha);
        Color hot = Color.White * (0.92f * alpha);

        const int steps = 4;
        for (int s = 0; s < steps; s++)
        {
            float u = s / (float)steps;
            float px = Snap2(MathHelper.Lerp(x0, x1, u));
            float py = Snap2(MathHelper.Lerp(y0, y1, u * (1.22f - 0.22f * u)));
            int sz = s == 0 ? 6 : (s <= 2 ? 4 : 2);

            RectWorld(px, py - sz * 0.5f - 1f, sz + 2, sz + 2, rim);
            RectWorld(px, py - sz * 0.5f, sz, sz, s == 0 ? hot : mid);
            if (s == 1)
                RectWorld(px, py - 1f, 2, 2, hot);
        }
    }
}
