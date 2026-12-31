using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Common.Graphics;

// Pure client-side 2x2 Terraria pixel-geometry renderer for Power Armor thrusters,
// directional dash momentum wakes, dive dynamic pressure cones, and landing impacts.
// Zero per-frame heap allocations, strict 2px grid snapping, full gravDir/direction
// handling, day/night contrast calibration, and BattleEffects.Reduced/Flash compliance.
internal static class SuitThrusterArt
{
    // --- Cold-iron / dark-gold & armor palettes (matched to existing armor PNGs) ---
    internal static readonly Color InkAstartes = new(17, 19, 39);
    internal static readonly Color InkTerminator = new(24, 19, 30);

    internal static readonly Color IronDark = new(40, 46, 70);
    internal static readonly Color IronMid = new(74, 84, 114);
    internal static readonly Color IronLight = new(144, 158, 188);

    internal static readonly Color GoldDark = new(178, 126, 36);
    internal static readonly Color GoldBright = new(255, 212, 119);

    internal static readonly Color BoneShadow = new(181, 154, 116);
    internal static readonly Color BoneMid = new(228, 206, 152);
    internal static readonly Color BoneLight = new(246, 232, 194);

    // Normal Power Armor (Astartes): high-contrast orange-gold jet
    internal static readonly Color JetEmber = new(208, 72, 24);
    internal static readonly Color JetOrange = new(246, 134, 40);
    internal static readonly Color JetGold = new(255, 212, 96);
    internal static readonly Color JetCore = new(255, 248, 216);

    // Heavy Armor (Terminator): piercing cyan-white ion
    internal static readonly Color IonDeep = new(26, 114, 196);
    internal static readonly Color IonMid = new(38, 178, 236);
    internal static readonly Color IonBright = new(142, 244, 255);
    internal static readonly Color IonCore = new(238, 255, 255);

    // Ground rubble / shattered turf-stone chunks
    internal static readonly Color RubbleOutline = new(22, 19, 28);
    internal static readonly Color RubbleDark = new(78, 68, 62);
    internal static readonly Color RubbleMid = new(124, 110, 94);
    internal static readonly Color RubbleLight = new(168, 152, 132);

    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    internal static Vector2 Snap2(Vector2 screenPos) =>
        new(MathF.Floor(screenPos.X * 0.5f) * 2f, MathF.Floor(screenPos.Y * 0.5f) * 2f);

    internal static int Even(float v) => Math.Max(2, (int)(MathF.Round(v * 0.5f) * 2f));

    internal static float ComputeNightFactor()
    {
        Color sky = Main.ColorOfTheSkies;
        float luma = (sky.R * 0.299f + sky.G * 0.587f + sky.B * 0.114f) / 255f;
        return MathHelper.Clamp((0.56f - luma) / 0.44f, 0f, 1f);
    }

    internal static Vector2 GroundScreenPos(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        float groundY = p.gravDir > 0f
            ? d.Position.Y - Main.screenPosition.Y + p.height
            : d.Position.Y - Main.screenPosition.Y;
        return new Vector2(d.Position.X - Main.screenPosition.X + p.width * 0.5f, groundY);
    }

    internal static Vector2 BodyCenterScreen(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        return new Vector2(
            d.Position.X - Main.screenPosition.X + p.width * 0.5f,
            d.Position.Y - Main.screenPosition.Y + p.height * 0.5f);
    }

    internal static void Rect(ref PlayerDrawSet d, Vector2 screenCenter, int w, int h, Color color, float rot = 0f, int shader = 0)
    {
        if (color.A == 0 || w <= 0 || h <= 0)
            return;
        Vector2 pos = Snap2(screenCenter);
        var data = new DrawData(
            TextureAssets.MagicPixel.Value,
            pos,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(w, h),
            SpriteEffects.None,
            0)
        {
            shader = shader
        };
        d.DrawDataCache.Add(data);
    }

    internal static void OutlinedRect(ref PlayerDrawSet d, Vector2 screenCenter, int w, int h, Color fill, Color outline, float rot = 0f)
    {
        Rect(ref d, screenCenter, w + 4, h + 4, outline, rot);
        Rect(ref d, screenCenter, w, h, fill, rot);
    }

    internal static void OrientedBar(ref PlayerDrawSet d, Vector2 screenStart, Vector2 dir, float length, int thickness, Color color)
    {
        if (color.A == 0 || length < 1.5f || thickness <= 0)
            return;
        float snappedLen = MathF.Max(2f, MathF.Round(length * 0.5f) * 2f);
        int snappedThick = Even(thickness);
        var data = new DrawData(
            TextureAssets.MagicPixel.Value,
            Snap2(screenStart),
            new Rectangle(0, 0, 1, 1),
            color,
            dir.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(snappedLen, snappedThick),
            SpriteEffects.None,
            0);
        d.DrawDataCache.Add(data);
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

    // -------------------------------------------------------------------------
    // 1. Heavy Terminator Dorsal Carapace (zero persistent glow when idle)
    // -------------------------------------------------------------------------
    internal static void DrawTerminatorDorsalPack(ref PlayerDrawSet d, PowerArmor armor, Vector2 packPos, Color tint, int dir, float grav)
    {
        Color outline = SuitPixel.TintColor(InkTerminator, tint);
        Color boneShadow = SuitPixel.TintColor(BoneShadow, tint);
        Color boneMid = SuitPixel.TintColor(BoneMid, tint);
        Color boneLight = SuitPixel.TintColor(BoneLight, tint);
        Color goldDark = SuitPixel.TintColor(GoldDark, tint);
        Color goldBright = SuitPixel.TintColor(GoldBright, tint);
        Color ironDark = SuitPixel.TintColor(IronDark, tint);
        Color ironMid = SuitPixel.TintColor(IronMid, tint);

        float pitch = MathHelper.Clamp(armor.PackPitch * 0.58f, -0.32f, 0.32f);
        Vector2 At(float lx, float ly) => packPos + new Vector2(lx * dir, ly * grav).RotatedBy(pitch);

        // Heavy outer silhouette: raised dorsal hood + broad reactor block + lower ion housing.
        Rect(ref d, At(-1f, -10f), 16, 10, outline, pitch);
        Rect(ref d, At(0f, 0f), 20, 22, outline, pitch);
        Rect(ref d, At(-3f, 10f), 16, 8, outline, pitch);

        // Raised upper dorsal cowl hood (gives unmistakable heavy Terminator profile).
        Rect(ref d, At(-1f, -10f), 12, 6, boneMid, pitch);
        Rect(ref d, At(1f, -11f), 8, 2, boneLight, pitch);

        // Main armored carapace core + cold-iron rear buttress.
        Rect(ref d, At(0f, 0f), 16, 18, boneShadow, pitch);
        Rect(ref d, At(2f, -3f), 10, 8, boneMid, pitch);
        Rect(ref d, At(-5f, 1f), 6, 12, ironDark, pitch);

        // Gothic dark-gold dorsal trim band & riveted ridge.
        Rect(ref d, At(0f, -4f), 16, 2, goldDark, pitch);
        Rect(ref d, At(2f, -4f), 8, 2, goldBright, pitch);

        // Upper angled vent stack + lower heavy twin ion thruster bells.
        Rect(ref d, At(-6f, -9f), 6, 4, ironMid, pitch);
        Rect(ref d, At(-3f, 10f), 12, 4, ironMid, pitch);
        Rect(ref d, At(-5f, 11f), 4, 2, ironDark, pitch);
        Rect(ref d, At(1f, 11f), 4, 2, ironDark, pitch);

        // Reactor louver vents: dark cold-iron at rest (NO persistent glow);
        // ignite cyan-white ion only during active thrust or cryo-venting.
        bool thrustHot = armor.IsThrusterActive || armor.PackThrust > 0.28f;
        if (thrustHot || armor.VentTimer > 0)
        {
            float night = ComputeNightFactor();
            float flash = BattleEffects.Flash;
            float ionAlpha = MathHelper.Lerp(0.72f, 1f, flash) * MathHelper.Lerp(1f, 0.84f, night);
            Color mid = thrustHot ? IonMid : IonBright;
            Rect(ref d, At(-3f, 3f), 6, 4, mid * ionAlpha, pitch);
            if (thrustHot)
                Rect(ref d, At(-3f, 3f), 2, 2, IonCore * (flash * MathHelper.Lerp(1f, 0.82f, night)), pitch);
        }
        else
        {
            Rect(ref d, At(-3f, 3f), 6, 4, outline, pitch);
            Rect(ref d, At(-3f, 3f), 4, 2, ironMid, pitch);
        }

        // Physical dark-outlined Iron Halo relic crest when shield is ready (no ambient bloom).
        if (armor.ShieldReady && !armor.IsDonning)
        {
            Vector2 haloBase = At(5f, -15f);
            Rect(ref d, haloBase, 14, 6, outline, pitch);
            Rect(ref d, haloBase + new Vector2(-6f * dir, 3f * grav).RotatedBy(pitch), 6, 6, outline, pitch);
            Rect(ref d, haloBase + new Vector2(6f * dir, 3f * grav).RotatedBy(pitch), 6, 6, outline, pitch);

            Rect(ref d, haloBase, 10, 2, goldBright, pitch);
            Rect(ref d, haloBase + new Vector2(-6f * dir, 3f * grav).RotatedBy(pitch), 2, 4, goldDark, pitch);
            Rect(ref d, haloBase + new Vector2(6f * dir, 3f * grav).RotatedBy(pitch), 2, 4, goldDark, pitch);
            // Crisp solid 2x2 relic center stone (non-blooming).
            Rect(ref d, haloBase + new Vector2(0f, -1f * grav).RotatedBy(pitch), 2, 2, IonBright * 0.9f, pitch);
        }
    }

    // -------------------------------------------------------------------------
    // 2. Unified Two-Pass Stepped Thruster Plumes & Sparse Sparks
    // -------------------------------------------------------------------------
    internal static void DrawThrusterPlumes(ref PlayerDrawSet d, Player p, PowerArmor armor, Vector2 packPos, bool heavy, int dir, float grav)
    {
        bool isDash = armor.IsDashing;
        bool isDive = armor.DiveStage is SuitDiveStage.Telegraph or SuitDiveStage.Descending;
        bool isTelegraph = armor.DiveStage == SuitDiveStage.Telegraph;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();

        Vector2 exhaustDir;
        if (isDash)
        {
            exhaustDir = -armor.DashDirection.SafeNormalize(Vector2.UnitX * dir);
        }
        else if (isDive)
        {
            exhaustDir = new Vector2(-dir * 0.16f, -1f * grav).SafeNormalize(new Vector2(0f, -grav));
        }
        else
        {
            exhaustDir = new Vector2(
                -dir * 0.22f - MathHelper.Clamp(p.velocity.X * 0.036f, -0.34f, 0.34f),
                1f * grav).SafeNormalize(new Vector2(0f, grav));
        }

        Vector2 perp = new(-exhaustDir.Y, exhaustDir.X);
        float rot = exhaustDir.ToRotation();

        // Discrete 30Hz mechanical pulse (calm in Reduced mode, never 60Hz strobe).
        float flicker = reduced
            ? 0.96f
            : ((Main.GameUpdateCount / 2) % 3) switch { 0 => 1.08f, 1 => 0.94f, _ => 1.01f };

        float thrust = MathHelper.Clamp(armor.PackThrust, 0.35f, 1.35f);
        if (isDash) thrust = Math.Max(thrust, 1.18f);
        if (isDive && !isTelegraph) thrust = Math.Max(thrust, 1.28f);
        float thrustScale = MathHelper.Clamp(0.84f + thrust * 0.16f, 0.86f, 1.06f);

        int steps;
        float stepDist;
        int baseWidth;
        if (isTelegraph)
        {
            steps = reduced ? 2 : 3;
            stepDist = 4.6f;
            baseWidth = heavy ? 10 : 8;
        }
        else if (isDash)
        {
            steps = reduced ? 4 : 6;
            stepDist = (heavy ? 6.4f : 6.0f) * flicker * thrustScale;
            baseWidth = heavy ? 12 : 10;
        }
        else if (isDive)
        {
            steps = reduced ? 4 : 6;
            stepDist = (heavy ? 6.6f : 6.0f) * flicker * thrustScale;
            baseWidth = heavy ? 12 : 10;
        }
        else
        {
            // Jump-Jet Boost
            steps = reduced ? 4 : 5;
            stepDist = 5.4f * flicker * thrustScale;
            baseWidth = 8;
        }

        Color ink = heavy ? InkTerminator : InkAstartes;
        Color tailCol = heavy ? IonDeep : JetEmber;
        Color midCol = heavy ? IonMid : JetOrange;
        Color hotCol = heavy ? IonBright : JetGold;
        Color coreCol = heavy ? IonCore : JetCore;

        float outlineAlpha = MathHelper.Lerp(0.95f, 0.84f, night);
        float bodyAlpha = MathHelper.Lerp(0.98f, 0.90f, night) * MathHelper.Lerp(0.76f, 1f, flash);
        float coreAlpha = MathHelper.Lerp(0.68f, 1f, flash) * MathHelper.Lerp(1f, 0.84f, night);

        float nozzleOffset = heavy ? 5f : 6f;
        float anchorDist = isDash ? (heavy ? 9f : 10f) : (heavy ? 10f : 11f);
        Vector2 nozzleAnchor = packPos + exhaustDir * anchorDist;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 start = nozzleAnchor + perp * (side * nozzleOffset);

            // Solid dark-outlined iron nozzle bell collar anchoring flame to pack hardware.
            Rect(ref d, start - exhaustDir * 2f, 8, baseWidth + 4, ink * outlineAlpha, rot);
            Rect(ref d, start - exhaustDir * 2f, 4, Math.Max(4, baseWidth - 2), IronDark, rot);

            // PASS 1: Unified outer dark outline silhouette (prevents internal seam bars).
            for (int i = 0; i < steps; i++)
            {
                float frac = i / (float)Math.Max(1, steps - 1);
                Vector2 pt = start + exhaustDir * (2f + i * stepDist);
                int w = Even(MathHelper.Lerp(baseWidth, 2f, frac));
                int len = Even(stepDist + 2f);
                float a = outlineAlpha * (1f - frac * 0.22f);
                Rect(ref d, pt, len + 4, w + 4, ink * a, rot);
            }

            // PASS 2: Saturated stepped flame / ion body.
            for (int i = 0; i < steps; i++)
            {
                float frac = i / (float)Math.Max(1, steps - 1);
                Vector2 pt = start + exhaustDir * (2f + i * stepDist);
                int w = Even(MathHelper.Lerp(baseWidth, 2f, frac));
                int len = Even(stepDist + 2f);
                Color body = i >= steps - 1 ? tailCol : (i == 0 ? hotCol : midCol);
                float a = bodyAlpha * (1f - frac * 0.14f);
                Rect(ref d, pt, len, w, body * a, rot);
            }

            // PASS 3: Crisp bright inner core at nozzle throat & mid spine.
            int coreSteps = Math.Max(1, (steps + 1) / 2);
            for (int i = 0; i < coreSteps; i++)
            {
                float frac = i / (float)Math.Max(1, coreSteps);
                Vector2 pt = start + exhaustDir * (2f + i * (stepDist * 0.88f));
                int w = Even(MathHelper.Lerp(Math.Max(4, baseWidth - 4), 2f, frac));
                int len = Even(stepDist);
                Color c = i == 0 ? coreCol : hotCol;
                Rect(ref d, pt, len, w, c * coreAlpha, rot);
            }
        }

        // Sparse sharp pixel sparks peeling back off the thruster jet.
        if (!isTelegraph)
            DrawPlumeSparks(ref d, p, nozzleAnchor, exhaustDir, perp, heavy, isDash || isDive, reduced, flash, night);
    }

    private static void DrawPlumeSparks(
        ref PlayerDrawSet d,
        Player p,
        Vector2 anchor,
        Vector2 exhaustDir,
        Vector2 perp,
        bool heavy,
        bool highThrust,
        bool reduced,
        float flash,
        float night)
    {
        int count = highThrust ? (reduced ? 2 : 5) : (reduced ? 2 : 3);
        int tickBucket = (int)(Main.GameUpdateCount / 2);
        Color ink = heavy ? InkTerminator : InkAstartes;
        Color sparkOuter = heavy ? IonBright : JetGold;
        Color sparkCore = heavy ? IonCore : JetCore;
        float rot = exhaustDir.ToRotation();
        float alpha = MathHelper.Lerp(0.75f, 1f, flash) * MathHelper.Lerp(1f, 0.86f, night);

        for (int i = 0; i < count; i++)
        {
            int seed = tickBucket * 19 + i * 73 + p.whoAmI * 13;
            float phase = (Hash01(seed) + ((Main.GameUpdateCount % 6) * 0.08f)) % 1f;
            float dist = (highThrust ? 18f : 14f) + phase * (highThrust ? 34f : 22f);
            float lateral = (Hash01(seed + 7) * 2f - 1f) * (heavy ? 11f : 9f);
            Vector2 pt = anchor + exhaustDir * dist + perp * lateral;
            int len = phase < 0.55f ? 4 : 2;
            float fade = (1f - phase * 0.65f) * alpha;

            Rect(ref d, pt, len + 4, 6, ink * (fade * 0.72f), rot);
            Rect(ref d, pt, len, 2, (i % 2 == 0 ? sparkCore : sparkOuter) * fade, rot);
        }
    }

    // -------------------------------------------------------------------------
    // 3. Directional Dash Momentum Wake (replaces faint boxes with crisp streaks)
    // -------------------------------------------------------------------------
    internal static void DrawDashMomentumWake(ref PlayerDrawSet d, Player p, PowerArmor armor, bool heavy, int dir, float grav)
    {
        float peakAfter = 0f;
        for (int i = 0; i < armor.DashAfterAlpha.Length; i++)
            if (armor.DashAfterAlpha[i] > peakAfter)
                peakAfter = armor.DashAfterAlpha[i];

        if (!armor.IsDashing && peakAfter <= 0.08f)
            return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();

        Vector2 dashDir = armor.DashDirection.SafeNormalize(Vector2.UnitX * dir);
        Vector2 backDir = -dashDir;
        Vector2 perp = new(-dashDir.Y, dashDir.X);
        Vector2 center = BodyCenterScreen(in d);

        float dashIntensity = armor.IsDashing
            ? MathHelper.Clamp(0.45f + (armor.DashTimer / (float)Math.Max(1, armor.DashDuration)) * 0.65f, 0.45f, 1f)
            : MathHelper.Clamp(peakAfter * 1.15f, 0f, 0.85f);

        Color ink = heavy ? InkTerminator : InkAstartes;
        Color streakOuter = heavy ? IonMid : JetOrange;
        Color streakCore = heavy ? IonCore : JetGold;
        Color armorEdge = heavy ? BoneMid : new Color(72, 118, 214);
        Color armorTrim = heavy ? IonBright : GoldBright;

        float bodyAlpha = dashIntensity * MathHelper.Lerp(0.76f, 1f, flash) * MathHelper.Lerp(1f, 0.88f, night);

        // A. Compact dark-outlined armor silhouette echo chevrons (1-2 crisp edges, not muddy boxes).
        int maxEchoes = reduced ? 1 : 2;
        for (int i = Math.Min(maxEchoes - 1, armor.DashAfterPos.Length - 1); i >= 0; i--)
        {
            float a = armor.DashAfterAlpha[i];
            if (a <= 0.1f) continue;

            Vector2 echoCenter = armor.DashAfterPos[i] + new Vector2(p.width * 0.5f, p.height * 0.5f) - Main.screenPosition;
            if (Vector2.DistanceSquared(echoCenter, center) > 76f * 76f)
                continue;

            float ef = MathHelper.Clamp(a * 1.05f, 0f, 0.82f) * MathHelper.Lerp(0.72f, 1f, flash);
            int echoH = heavy ? 24 : 20;
            Vector2 spine = echoCenter + backDir * (heavy ? 6f : 4f);
            // Dark outer edge + armor silhouette bar + bright shoulder-crest accent.
            Rect(ref d, spine, 6, echoH + 4, ink * (ef * 0.78f));
            Rect(ref d, spine, 2, echoH, armorEdge * ef);
            Rect(ref d, echoCenter + new Vector2(dir * 2f, -8f * grav), heavy ? 10 : 8, 6, ink * (ef * 0.68f));
            Rect(ref d, echoCenter + new Vector2(dir * 2f, -8f * grav), heavy ? 6 : 4, 2, armorTrim * (ef * 0.95f));
        }

        // B. Short, punchy directional momentum slipstream ribbons trailing along -DashDirection.
        int lanes = reduced ? 2 : 3;
        float baseLen = (heavy ? 48f : 42f) * dashIntensity;
        for (int l = 0; l < lanes; l++)
        {
            float laneOff = lanes == 2
                ? (l == 0 ? -10f : 10f)
                : (l == 0 ? -13f : l == 1 ? 0f : 13f);
            if (heavy) laneOff *= 1.15f;

            float stagger = (l == 1 ? 10f : 6f) + ((Main.GameUpdateCount + l * 3) % 4) * 2f;
            float segLen = Math.Max(10f, baseLen * (l == 1 ? 1.05f : 0.76f) - stagger * 0.35f);
            int thick = (l == 1 && heavy) ? 4 : 2;
            Vector2 start = center + backDir * stagger + perp * (laneOff * grav);

            // Solid dark edge + saturated directional streak + hot leading tip.
            OrientedBar(ref d, start - backDir * 2f, backDir, segLen + 4f, thick + 4, ink * (bodyAlpha * 0.72f));
            OrientedBar(ref d, start, backDir, segLen, thick, streakOuter * (bodyAlpha * 0.92f));
            OrientedBar(ref d, start, backDir, segLen * 0.42f, 2, streakCore * bodyAlpha);
        }
    }

    // Subtle wind-shear compression glints on the leading silhouette top/bottom during dash.
    internal static void DrawDashFrontShear(ref PlayerDrawSet d, Player p, PowerArmor armor, bool heavy, int dir, float grav)
    {
        if (!armor.IsDashing)
            return;

        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();
        Vector2 dashDir = armor.DashDirection.SafeNormalize(Vector2.UnitX * dir);
        Vector2 backDir = -dashDir;
        Vector2 perp = new(-dashDir.Y, dashDir.X);
        Vector2 center = BodyCenterScreen(in d);

        Color ink = heavy ? InkTerminator : InkAstartes;
        Color edge = heavy ? IonCore : JetGold;
        float a = MathHelper.Lerp(0.70f, 0.96f, flash) * MathHelper.Lerp(1f, 0.86f, night);
        float len = heavy ? 14f : 12f;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 anchor = center + dashDir * (heavy ? 10f : 8f) + perp * (side * (heavy ? 16f : 14f) * grav);
            OrientedBar(ref d, anchor - backDir * 2f, backDir, len + 4f, 6, ink * (a * 0.72f));
            OrientedBar(ref d, anchor, backDir, len, 2, edge * a);
        }
    }

    // -------------------------------------------------------------------------
    // 4. Dive-Slam Dynamic Pressure Cone & Vertical Slipstream
    // -------------------------------------------------------------------------
    internal static void DrawDiveBackSlipstream(ref PlayerDrawSet d, Player p, PowerArmor armor, bool heavy, float grav)
    {
        if (armor.DiveStage != SuitDiveStage.Descending)
            return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();
        Vector2 center = BodyCenterScreen(in d);
        Vector2 upDir = new(0f, -grav);

        Color ink = heavy ? InkTerminator : InkAstartes;
        Color railOuter = heavy ? IonMid : JetOrange;
        Color railCore = heavy ? IonCore : JetGold;
        float a = MathHelper.Lerp(0.75f, 0.95f, flash) * MathHelper.Lerp(1f, 0.88f, night);

        int pairs = reduced ? 1 : 2;
        for (int pIdx = 0; pIdx < pairs; pIdx++)
        {
            float xSpan = (heavy ? 18f : 14f) + pIdx * 6f;
            float scroll = ((Main.GameUpdateCount * 4 + pIdx * 11) % 14);
            float len = (pIdx == 0 ? 38f : 26f) + (heavy ? 6f : 0f);
            float startOffY = (10f - scroll * 0.5f) * grav;

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 start = center + new Vector2(side * xSpan, startOffY);
                OrientedBar(ref d, start, upDir, len + 4f, 6, ink * (a * 0.74f));
                OrientedBar(ref d, start + upDir * 2f, upDir, len, 2, (pIdx == 0 ? railOuter : railCore) * a);
            }
        }
    }

    internal static void DrawDivePressureCone(ref PlayerDrawSet d, Player p, PowerArmor armor, bool heavy)
    {
        float grav = p.gravDir;
        Vector2 boot = GroundScreenPos(in d) + new Vector2(0f, 2f * grav);

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();

        Color ink = heavy ? InkTerminator : InkAstartes;
        Color outer = heavy ? IonMid : JetOrange;
        Color mid = heavy ? IonBright : JetGold;
        Color core = heavy ? IonCore : JetCore;

        float outlineAlpha = MathHelper.Lerp(0.95f, 0.84f, night);
        float bodyAlpha = MathHelper.Lerp(0.96f, 0.88f, night) * MathHelper.Lerp(0.76f, 1f, flash);
        float coreAlpha = MathHelper.Lerp(0.68f, 1f, flash) * MathHelper.Lerp(1f, 0.84f, night);

        // Telegraph beat: crisp inward-contracting lock chevron under boots ("蓄势 → 点亮").
        if (armor.DiveStage == SuitDiveStage.Telegraph)
        {
            float frac = MathHelper.Clamp(armor.DiveTicks / (float)PowerArmor.DiveTelegraphTicks, 0f, 1f);
            int halfSpan = Even(MathHelper.Lerp(heavy ? 18f : 14f, heavy ? 8f : 6f, frac));
            Vector2 apex = boot + new Vector2(0f, 2f * grav);

            // Solid dark-outlined horizontal lock bar + twin closing brackets.
            OutlinedRect(ref d, apex, halfSpan * 2, 2, mid * bodyAlpha, ink * outlineAlpha);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 cheek = apex + new Vector2(side * halfSpan, -4f * grav);
                OutlinedRect(ref d, cheek, 2, 6, outer * bodyAlpha, ink * outlineAlpha);
            }
            if (frac > 0.5f)
                Rect(ref d, apex, heavy ? 8 : 6, 2, core * coreAlpha);
            return;
        }

        // Descending beat: unified two-pass 2x2 stepped dynamic pressure V-cone hugging the boots.
        int wingSteps = heavy ? (reduced ? 4 : 5) : (reduced ? 3 : 4);
        int apexW = heavy ? 14 : 10;

        // PASS 1: Continuous dark outer V-contour (razor-sharp daytime readability).
        Rect(ref d, boot, apexW + 4, 8, ink * outlineAlpha);
        for (int i = 1; i <= wingSteps; i++)
        {
            float spread = (heavy ? 5f : 4f) + i * 4f;
            float rise = i * 4f * grav;
            int bw = i == 1 ? 6 : 4;
            int bh = i <= 2 ? 6 : 4;
            float a = outlineAlpha * (1f - i * 0.08f);
            for (int side = -1; side <= 1; side += 2)
                Rect(ref d, boot + new Vector2(side * spread, -rise), bw + 4, bh + 4, ink * a);
        }

        // PASS 2: Saturated ram-air pressure lip (orange-gold for Astartes, cyan-white for Terminator).
        Rect(ref d, boot, apexW, 4, mid * bodyAlpha);
        for (int i = 1; i <= wingSteps; i++)
        {
            float spread = (heavy ? 5f : 4f) + i * 4f;
            float rise = i * 4f * grav;
            int bw = i == 1 ? 6 : 4;
            int bh = i <= 2 ? 6 : 4;
            Color c = i <= 1 ? mid : outer;
            float a = bodyAlpha * (1f - i * 0.1f);
            for (int side = -1; side <= 1; side += 2)
                Rect(ref d, boot + new Vector2(side * spread, -rise), bw, bh, c * a);
        }

        // PASS 3: Compact white-hot Mach stagnation core at boot apex + bright inner bevel.
        Rect(ref d, boot, heavy ? 10 : 6, 2, core * coreAlpha);
        for (int side = -1; side <= 1; side += 2)
            Rect(ref d, boot + new Vector2(side * (heavy ? 7f : 6f), -2f * grav), 4, 2, core * (coreAlpha * 0.85f));

        // Sparse upward-peeling compression sparks off cone wingtips.
        int sparkCount = reduced ? 1 : 2;
        int phase = (int)((Main.GameUpdateCount / 2) % 4);
        for (int s = 0; s < sparkCount; s++)
        {
            float rise = (10f + ((phase + s * 2) % 4) * 6f) * grav;
            float spread = (heavy ? 22f : 18f) + s * 4f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 pt = boot + new Vector2(side * spread, -rise);
                Rect(ref d, pt, 6, 8, ink * (outlineAlpha * 0.65f));
                Rect(ref d, pt, 2, 4, (s == 0 ? core : mid) * coreAlpha);
            }
        }
    }

    // -------------------------------------------------------------------------
    // 5. Dive-Slam Landing Impact (Back Forked Plumes + Ring + Rubble; Front Core)
    // -------------------------------------------------------------------------
    internal static void DrawSlamImpactBack(ref PlayerDrawSet d, Player p, PowerArmor armor, bool heavy)
    {
        if (armor.SlamImpactFlash <= 0)
            return;

        float grav = p.gravDir;
        Vector2 ground = GroundScreenPos(in d);
        int age = Math.Clamp(14 - armor.SlamImpactFlash, 0, 13);

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();

        Color ink = heavy ? InkTerminator : InkAstartes;
        Color outer = heavy ? IonMid : JetOrange;
        Color mid = heavy ? IonBright : JetGold;
        Color core = heavy ? IonCore : JetCore;

        float outlineAlpha = MathHelper.Lerp(0.92f, 0.80f, night);
        float bodyAlpha = MathHelper.Lerp(0.96f, 0.88f, night) * MathHelper.Lerp(0.74f, 1f, flash);

        // A. Ground impact ring — back half (perspective-flattened 2x2 stepped arc, ages 0..10).
        if (age <= 10)
        {
            float ringT = age / 10f;
            float ringEase = 1f - (1f - ringT) * (1f - ringT);
            float ringFade = MathHelper.Clamp(1f - ringT * 0.92f, 0f, 1f);
            float rx = MathHelper.Lerp(heavy ? 20f : 16f, heavy ? 70f : 54f, ringEase);
            float ry = MathHelper.Lerp(3f, heavy ? 9f : 7f, ringEase);
            int arcSteps = reduced ? 6 : 8;

            // Outline pass then bright rim pass.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i <= arcSteps; i++)
                {
                    float ang = MathHelper.Pi + MathHelper.Pi * i / arcSteps;
                    Vector2 pt = ground + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry * grav);
                    if (pass == 0)
                        Rect(ref d, pt, 8, 6, ink * (ringFade * outlineAlpha * 0.85f));
                    else
                        Rect(ref d, pt, 4, 2, (age < 4 ? mid : outer) * (ringFade * bodyAlpha));
                }
            }
        }

        // B. Twin forked upward-and-outward shockwave plumes (两侧向上叉开的余波, ages 0..10).
        if (age <= 10)
        {
            float forkT = age / 10f;
            float forkGrow = MathF.Sin(MathHelper.Clamp(forkT * 1.35f, 0f, 1f) * MathHelper.PiOver2);
            float forkFade = MathHelper.Clamp(1f - MathF.Pow(forkT, 1.35f), 0f, 1f);
            int segs = reduced ? 3 : 4;
            float maxSpan = (heavy ? 54f : 42f) * (0.42f + 0.58f * forkGrow);
            float stepLen = maxSpan / segs;

            for (int side = -1; side <= 1; side += 2)
            {
                // Upward-forked diagonal plume vector (~38° above ground, leaning away from player).
                Vector2 forkDir = Vector2.Normalize(new Vector2(side * 0.78f, -0.62f * grav));
                float forkRot = forkDir.ToRotation();
                Vector2 root = ground + new Vector2(side * (heavy ? 12f : 10f), -2f * grav);

                // PASS 1: Solid dark ink contour.
                for (int i = 0; i < segs; i++)
                {
                    float frac = i / (float)Math.Max(1, segs - 1);
                    Vector2 pt = root + forkDir * (i * stepLen + forkT * 8f);
                    int w = Even(MathHelper.Lerp(heavy ? 10f : 8f, 2f, frac));
                    int len = Even(stepLen + 2f);
                    Rect(ref d, pt, len + 4, w + 4, ink * (forkFade * outlineAlpha * 0.9f), forkRot);
                }

                // PASS 2: Saturated forked shock body + hot inner rib on early ticks.
                for (int i = 0; i < segs; i++)
                {
                    float frac = i / (float)Math.Max(1, segs - 1);
                    Vector2 pt = root + forkDir * (i * stepLen + forkT * 8f);
                    int w = Even(MathHelper.Lerp(heavy ? 10f : 8f, 2f, frac));
                    int len = Even(stepLen + 2f);
                    Color segCol = i == 0 ? mid : outer;
                    Rect(ref d, pt, len, w, segCol * (forkFade * bodyAlpha), forkRot);
                    if (age <= 5 && i < 2)
                        Rect(ref d, pt, Math.Max(2, len - 2), Math.Max(2, w - 4), core * (forkFade * flash * 0.9f), forkRot);
                }
            }
        }

        // C. Side-flung ground rubble / stone chunks (地面碎石侧抛, ages 0..13).
        int pairs = reduced ? 2 : 3;
        float rubbleFade = age <= 9 ? 1f : MathHelper.Clamp((14 - age) / 5f, 0f, 1f);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int r = 0; r < pairs; r++)
            {
                float vx = side * ((heavy ? 3.4f : 2.7f) + r * (heavy ? 1.35f : 1.15f));
                float vy0 = -((heavy ? 4.4f : 3.6f) + (pairs - 1 - r) * 1.1f) * grav;
                float gAcc = 0.48f * grav;

                float dx = side * (10f + r * 4f) + vx * age;
                float dy = vy0 * age + 0.5f * gAcc * age * age;
                // Keep rubble above/at the turf line.
                if (grav > 0f && dy > 2f) dy = 2f;
                if (grav < 0f && dy < -2f) dy = -2f;

                Vector2 pos = ground + new Vector2(dx, dy - 2f * grav);
                int sz = (r == 0 && heavy) || (r == 1) ? 4 : 2;
                Color stone = r == 0 ? RubbleDark : r == 1 ? RubbleMid : RubbleLight;

                Rect(ref d, pos, sz + 4, sz + 4, RubbleOutline * (rubbleFade * outlineAlpha));
                Rect(ref d, pos, sz, sz, stone * rubbleFade);
                // Brief kinetic catch-light glint on early impact ticks.
                if (age <= 3 && r == 0)
                    Rect(ref d, pos + new Vector2(0f, -2f * grav), 2, 2, mid * (rubbleFade * flash * 0.85f));
            }
        }
    }

    internal static void DrawSlamImpactFront(ref PlayerDrawSet d, Player p, PowerArmor armor, bool heavy)
    {
        if (armor.SlamImpactFlash <= 0)
            return;

        float grav = p.gravDir;
        Vector2 ground = GroundScreenPos(in d);
        int age = Math.Clamp(14 - armor.SlamImpactFlash, 0, 13);

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = ComputeNightFactor();

        Color ink = heavy ? InkTerminator : InkAstartes;
        Color outer = heavy ? IonMid : JetOrange;
        Color mid = heavy ? IonBright : JetGold;
        Color core = heavy ? IonCore : JetCore;

        float outlineAlpha = MathHelper.Lerp(0.94f, 0.82f, night);
        float bodyAlpha = MathHelper.Lerp(0.96f, 0.88f, night) * MathHelper.Lerp(0.75f, 1f, flash);
        float coreAlpha = MathHelper.Lerp(0.65f, 1f, flash) * MathHelper.Lerp(1f, 0.84f, night);

        // A. Short-lived contact white-hot core right at the boot-ground point (ages 0..5).
        if (age <= 5)
        {
            float cFade = 1f - age / 6f;
            int wOuter = Even(MathHelper.Lerp(heavy ? 40f : 30f, heavy ? 22f : 16f, age / 5f));
            int hOuter = age <= 2 ? 8 : 6;
            int wCore = Even(MathHelper.Lerp(heavy ? 24f : 16f, 8f, age / 5f));
            Vector2 contact = ground + new Vector2(0f, -2f * grav);

            // Solid dark-outlined contact kernel, never covering chest/helmet.
            Rect(ref d, contact, wOuter + 4, hOuter + 4, ink * (cFade * outlineAlpha));
            Rect(ref d, contact, wOuter, hOuter, outer * (cFade * bodyAlpha));
            Rect(ref d, contact, Math.Max(4, wOuter - 4), Math.Max(2, hOuter - 2), mid * (cFade * bodyAlpha));
            Rect(ref d, contact, wCore, age <= 2 ? 4 : 2, core * (cFade * coreAlpha));
        }

        // B. Front ground-hugging lip of the impact ring (ages 0..9, strictly low on the turf).
        if (age <= 9)
        {
            float ringT = age / 9f;
            float ringEase = 1f - (1f - ringT) * (1f - ringT);
            float ringFade = MathHelper.Clamp(1f - ringT * 0.9f, 0f, 1f);
            float rx = MathHelper.Lerp(heavy ? 20f : 16f, heavy ? 70f : 54f, ringEase);
            float ry = MathHelper.Lerp(2f, heavy ? 6f : 5f, ringEase);
            int lipSteps = reduced ? 4 : 6;

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 1; i < lipSteps; i++)
                {
                    float ang = MathHelper.Pi * i / lipSteps;
                    Vector2 pt = ground + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry * grav);
                    if (pass == 0)
                        Rect(ref d, pt, 8, 6, ink * (ringFade * outlineAlpha * 0.8f));
                    else
                        Rect(ref d, pt, 4, 2, (age < 4 ? mid : outer) * (ringFade * bodyAlpha));
                }
            }
        }
    }

    // -------------------------------------------------------------------------
    // 6. Tapered 2x2 Pressurized Cryo-Vent Plumes (replaces flat translucent boxes)
    // -------------------------------------------------------------------------
    internal static void DrawCryoVentPlumes(ref PlayerDrawSet d, PowerArmor armor, Vector2 packPos, bool heavy, int dir, float grav)
    {
        float life = MathHelper.Clamp(armor.VentTimer / 22f, 0f, 1f);
        float progress = 1f - life;
        Color mistCore = heavy ? new Color(196, 246, 255) : new Color(220, 238, 255);
        Color mistMid = heavy ? new Color(118, 186, 218) : new Color(136, 162, 198);
        Color mistInk = heavy ? InkTerminator : InkAstartes;

        int streams = BattleEffects.Reduced ? 2 : 3;
        for (int i = 0; i < streams; i++)
        {
            float phase = (progress * 1.15f + i * 0.29f) % 1f;
            float alpha = MathF.Sin(phase * MathF.PI) * life * 0.9f;
            if (alpha <= 0.08f) continue;

            float spreadY = (i == 0 ? -4f : i == 1 ? 4f : 0f) * grav + (i % 2 == 0 ? -1f : 1f) * phase * 5f * grav;
            Vector2 pt = packPos + new Vector2(-dir * (8f + phase * 18f), spreadY - 2f * grav);
            int w = phase < 0.35f ? 6 : phase < 0.72f ? 4 : 2;
            int h = phase < 0.55f ? 4 : 2;

            Rect(ref d, pt, w + 4, h + 4, mistInk * (alpha * 0.48f));
            Rect(ref d, pt, w, h, mistMid * (alpha * 0.85f));
            if (w >= 4)
                Rect(ref d, pt + new Vector2(dir * 2f, 0f), Math.Max(2, w - 2), Math.Max(2, h - 2), mistCore * alpha);
        }
    }
}
