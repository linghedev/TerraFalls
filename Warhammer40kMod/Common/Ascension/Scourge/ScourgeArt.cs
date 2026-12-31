using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Zero-allocation 2x2 coarse-pixel renderer for Module Scourge:
/// - Blood Arena: Collapsing Furnace Bridges, foundry sky, Cryo-Steam Quench Valves, Bloodthirster defeat.
/// - Decay Arena: Diseased Breathing Towers, belfry mist sky, Sanctified Purge Braziers, GreatUncleanOne defeat.
/// - Reward weapon custom icons &amp; combat VFX.
/// Strictly respects Main.dedServ, BattleEffects.Options.ShowBattleSky, and BattleEffects.Reduced.
/// </summary>
internal static class ScourgeArt
{
    // Shared outline
    internal static readonly Color InkDark = new(14, 12, 18);
    internal static readonly Color VoidBlack = new(6, 5, 9);

    // Blood Arena Palette: Foundry Charcoal-Iron, Scorched Brass, Molten Slag Hot Accent, Cryo-Steam Counter
    internal static readonly Color IronDark = new(34, 30, 38);
    internal static readonly Color IronMid = new(62, 56, 68);
    internal static readonly Color IronLight = new(106, 98, 114);
    internal static readonly Color BrassDark = new(112, 68, 22);
    internal static readonly Color BrassMid = new(186, 126, 44);
    internal static readonly Color BrassLight = new(244, 198, 96);
    internal static readonly Color SlagDeep = new(176, 36, 24);
    internal static readonly Color SlagMid = new(255, 86, 42);
    internal static readonly Color SlagHot = new(255, 206, 108);
    internal static readonly Color SteamTeal = new(102, 232, 255);
    internal static readonly Color SteamWhite = new(234, 252, 255);

    // Decay Arena Palette: Corroded Moss-Iron, Aged Bone, Blight Chartreuse Hot Accent, Promethium Gold Counter
    internal static readonly Color RustDark = new(28, 36, 26);
    internal static readonly Color RustMid = new(54, 68, 48);
    internal static readonly Color RustLight = new(96, 110, 82);
    internal static readonly Color BoneMid = new(166, 154, 116);
    internal static readonly Color BoneLight = new(216, 206, 168);
    internal static readonly Color LungDark = new(74, 108, 36);
    internal static readonly Color LungMid = new(142, 198, 52);
    internal static readonly Color LungBright = new(206, 248, 96);
    internal static readonly Color PurgeAmber = new(255, 178, 52);
    internal static readonly Color PurgeCore = new(255, 244, 196);

    // =========================================================================
    // 1. Sky Backdrop (depth 0.15f, Screen Space, Zero Allocations)
    // =========================================================================

    internal static void DrawSky(SpriteBatch b, in ScourgeState s, float intensity)
    {
        if (Main.dedServ || Main.gameMenu || b == null || intensity <= 0.002f) return;
        int w = Main.screenWidth, h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        float step = h >= 1350 ? 4f : 2f;
        float k = intensity * MathHelper.Clamp(s.Fade, 0f, 1f);
        if (k <= 0.002f) return;

        bool blood = s.Arena == ScourgeArena.Blood;
        bool defeat = s.Phase == ScourgePhase.Defeat;
        float dawn = defeat ? SmoothStep(40f, 210f, s.Tick) : 0f;
        float stageHot = s.Phase == ScourgePhase.Duel ? (s.Stage - 1) * 0.5f : 0f;

        // Upper atmospheric sky veil (leaves lower ground playfield clean for silhouette contrast)
        const int bands = 48;
        float veilH = h * 0.74f;
        float bandH = veilH / bands;
        Color topCol = blood
            ? Color.Lerp(new Color(22, 9, 12), new Color(46, 14, 14), stageHot * 0.65f)
            : Color.Lerp(new Color(14, 22, 14), new Color(28, 38, 18), stageHot * 0.65f);
        Color lowCol = blood
            ? Color.Lerp(new Color(74, 24, 18), new Color(128, 42, 22), stageHot * 0.75f)
            : Color.Lerp(new Color(44, 62, 30), new Color(76, 98, 38), stageHot * 0.75f);

        if (defeat)
        {
            topCol = Color.Lerp(topCol, new Color(42, 54, 78), dawn * 0.75f);
            lowCol = Color.Lerp(lowCol, new Color(188, 152, 94), dawn * 0.72f);
        }

        float veilAlpha = MathHelper.Lerp(0.58f, 0.78f, stageHot) * k * (1f - dawn * 0.35f);
        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float a = veilAlpha * MathF.Pow(1f - v, 1.18f);
            if (a <= 0.01f) continue;
            Color c = Color.Lerp(topCol, lowCol, v * 0.8f) * a;
            int y0 = (int)(i * bandH);
            int y1 = (int)((i + 1) * bandH);
            b.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, y0, w, Math.Max(1, y1 - y0)), c);
        }

        float parallax = MathHelper.Clamp(-((Main.screenPosition.X + w * 0.5f) - s.Center.X) * 0.035f, -w * 0.12f, w * 0.12f);

        if (blood)
            DrawBloodSkyHorizon(b, s, w, h, step, k, parallax, stageHot, dawn);
        else
            DrawDecaySkyHorizon(b, s, w, h, step, k, parallax, stageHot, dawn);
    }

    private static void DrawBloodSkyHorizon(
        SpriteBatch b, in ScourgeState s, int w, int h, float step, float k, float parallax, float stageHot, float dawn)
    {
        float horizonY = h * 0.56f;
        float glowMul = (1f - dawn) * k;

        // Distant industrial foundry viaduct arches & twin towering smokestacks on far horizon
        Color silDark = new Color(18, 12, 16) * (0.72f * k);
        Color silRim = Color.Lerp(SlagDeep, SlagMid, 0.35f + stageHot * 0.5f) * (0.52f * glowMul * BattleEffects.Flash);

        // Far viaduct deck bar across horizon
        RectScreen(b, 0f, horizonY - step * 2f, w, step * 5f, silDark, step);
        if (glowMul > 0.04f)
            RectScreen(b, 0f, horizonY - step * 3f, w, step, silRim, step);

        int archCount = 7;
        float spanW = w / (float)archCount;
        for (int i = -1; i <= archCount; i++)
        {
            float px = i * spanW + parallax * 0.7f;
            float pierW = step * 8f;
            float pierH = h * 0.24f;
            RectScreen(b, px, horizonY, pierW, pierH, silDark, step);
            // Glowing foundry vent slit in each distant pier
            if (glowMul > 0.05f)
            {
                float flicker = 0.72f + 0.28f * MathF.Sin(s.Age * 0.09f + i * 2.3f);
                RectScreen(b, px + step * 3f, horizonY + step * 4f, step * 2f, step * 9f,
                    SlagMid * (0.55f * flicker * glowMul), step);
            }
        }

        // Four distant cathedral-foundry smokestacks belching dark ash plumes
        for (int i = 0; i < 4; i++)
        {
            float frac = 0.14f + i * 0.24f;
            float sx = w * frac + parallax * 1.1f;
            float sh = h * (0.20f + (i % 2) * 0.07f);
            float sw = step * (7f + (i % 2) * 2f);
            float topY = horizonY - sh;

            RectScreen(b, sx - sw * 0.5f, topY, sw, sh, silDark, step);
            RectScreen(b, sx - sw * 0.65f, topY, sw * 1.3f, step * 3f, silDark, step);
            if (glowMul > 0.04f)
            {
                RectScreen(b, sx - sw * 0.35f, topY - step * 2f, sw * 0.7f, step * 2f,
                    SlagHot * (0.48f * glowMul * BattleEffects.Flash), step);
            }

            // Rising coal-ash puffs (deterministic, zero alloc)
            int puffs = BattleEffects.Reduced ? 2 : 4;
            for (int p = 0; p < puffs; p++)
            {
                float cyc = ((s.Age * 0.008f + i * 0.27f + p / (float)puffs) % 1f);
                float cx = sx + cyc * w * 0.07f + MathF.Sin(s.Age * 0.02f + p + i) * 8f;
                float cy = topY - cyc * h * 0.22f;
                float sz = step * (6f + cyc * 14f);
                float a = MathF.Sin(cyc * MathHelper.Pi) * 0.30f * k * (1f - dawn * 0.7f);
                RectScreen(b, cx - sz * 0.5f, cy - sz * 0.3f, sz, sz * 0.55f, new Color(24, 16, 20) * a, step);
            }
        }

        // Drifting upward foundry cinders across upper sky
        int cinders = BattleEffects.Reduced ? 14 : 28;
        for (int i = 0; i < cinders; i++)
        {
            float cyc = ((s.Age * (0.005f + (i % 4) * 0.002f) + Hash01(i * 37 + 5)) % 1f);
            float cx = Hash01(i * 91 + 11) * w + MathF.Sin(s.Age * 0.03f + i) * 18f;
            float cy = horizonY - cyc * h * 0.52f;
            float a = MathF.Sin(cyc * MathHelper.Pi) * (0.65f + 0.3f * stageHot) * glowMul;
            Color col = (i % 3 == 0) ? SlagHot : SlagMid;
            RectScreen(b, cx, cy, step, step, col * a, step);
        }

        // Defeat dawn shafts breaking vertically through clearing furnace sky
        if (dawn > 0.05f)
        {
            int shafts = BattleEffects.Reduced ? 3 : 5;
            for (int i = 0; i < shafts; i++)
            {
                float sx = w * (0.20f + i * 0.15f);
                float sw = step * (8f + (i % 2) * 5f);
                RectScreen(b, sx, 0f, sw, h * 0.68f, AdditiveColor(BrassLight, 0.14f * dawn * k), step);
            }
        }
    }

    private static void DrawDecaySkyHorizon(
        SpriteBatch b, in ScourgeState s, int w, int h, float step, float k, float parallax, float stageHot, float dawn)
    {
        float horizonY = h * 0.58f;
        float blightMul = (1f - dawn) * k;
        float breathRate = s.Stage >= 3 ? 0.075f : s.Stage == 2 ? 0.052f : 0.036f;
        float globalBreath = 0.5f + 0.5f * MathF.Sin(s.Age * breathRate);

        Color silDark = new Color(18, 26, 18) * (0.70f * k);
        Color sporeRim = Color.Lerp(LungDark, LungMid, 0.35f + 0.45f * globalBreath) * (0.44f * blightMul);

        // Distant crooked plague-spire skyline
        for (int i = 0; i < 6; i++)
        {
            float sx = w * (0.08f + i * 0.17f) + parallax * (0.8f + (i % 2) * 0.3f);
            float sh = h * (0.16f + (i % 3) * 0.06f);
            float sw = step * (7f + (i % 2) * 3f);
            float topY = horizonY - sh;

            // Tapered gothic belfry tower silhouette
            RectScreen(b, sx - sw * 0.55f, topY + sh * 0.35f, sw * 1.1f, sh * 0.65f, silDark, step);
            RectScreen(b, sx - sw * 0.35f, topY + sh * 0.12f, sw * 0.7f, sh * 0.28f, silDark, step);
            RectScreen(b, sx - step * 2f, topY, step * 4f, sh * 0.16f, silDark, step);

            // Pulsing diseased belfry window
            if (blightMul > 0.04f)
            {
                float pulse = 0.5f + 0.5f * MathF.Sin(s.Age * breathRate + i * 1.4f);
                RectScreen(b, sx - step * 1.5f, topY + sh * 0.24f, step * 3f, step * 5f,
                    Color.Lerp(LungMid, LungBright, pulse) * (0.58f * blightMul), step);
            }
        }

        // Low rolling miasma bank along horizon
        int mistBands = BattleEffects.Reduced ? 3 : 6;
        for (int i = 0; i < mistBands; i++)
        {
            float mx = ((i * w * 0.24f + s.Age * (0.35f + i * 0.08f) + parallax) % (w + 260f)) - 130f;
            float my = horizonY - step * (3f + (i % 3) * 4f);
            float mw = w * 0.26f;
            float mh = step * (5f + (i % 2) * 3f);
            RectScreen(b, mx, my, mw, mh, sporeRim * 0.55f, step);
        }

        // Drifting luminous spore motes
        int motes = BattleEffects.Reduced ? 14 : 26;
        for (int i = 0; i < motes; i++)
        {
            float cyc = ((s.Age * (0.003f + (i % 4) * 0.0012f) + Hash01(i * 53 + 7)) % 1f);
            float cx = ((Hash01(i * 83 + 19) * w + MathF.Sin(s.Age * 0.025f + i * 1.7f) * 26f) % w + w) % w;
            float cy = horizonY - cyc * h * 0.48f;
            float a = MathF.Sin(cyc * MathHelper.Pi) * (0.55f + 0.3f * stageHot) * blightMul;
            Color col = (i % 4 == 0) ? BoneLight : LungBright;
            RectScreen(b, cx, cy, step, step, col * a, step);
        }

        // Defeat cleansing golden-teal wind currents
        if (dawn > 0.05f)
        {
            int streams = BattleEffects.Reduced ? 3 : 6;
            for (int i = 0; i < streams; i++)
            {
                float sy = h * (0.14f + i * 0.085f);
                float sx = ((s.Age * 5f + i * 240f) % (w + 300f)) - 150f;
                RectScreen(b, sx, sy, w * 0.22f, step * 2f, AdditiveColor(PurgeCore, 0.22f * dawn * k), step);
            }
        }
    }

    // =========================================================================
    // 2. World-Space War Scenery (PostDrawTiles, Zero Allocations)
    // =========================================================================

    internal static void DrawFieldScenery(SpriteBatch b, ScourgeSystem sys, in ScourgeState s)
    {
        if (s.Fade <= 0.005f) return;

        if (s.Arena == ScourgeArena.Blood)
            DrawBloodFurnaceBridges(b, sys, in s);
        else
            DrawDecayBreathingTowers(b, sys, in s);

        if (s.Phase == ScourgePhase.Defeat)
            DrawAnimatedDefeat(b, in s);
    }

    // -------------------------------------------------------------------------
    // BLOOD ARENA: Collapsing Furnace Bridges + Cryo-Steam Quench Valves
    // -------------------------------------------------------------------------

    private static void DrawBloodFurnaceBridges(SpriteBatch b, ScourgeSystem sys, in ScourgeState s)
    {
        float k = s.Fade;
        bool defeat = s.Phase == ScourgePhase.Defeat;
        float coolDown = defeat ? SmoothStep(20f, 190f, s.Tick) : 0f;
        float furnaceHeat = MathHelper.Clamp(
            (s.Phase == ScourgePhase.Intro ? SmoothStep(40f, 340f, s.Tick) : 1f) * (1f - coolDown),
            0f, 1f);

        // Bridge elevation spans comfortably above ground combat (~200px above rally center)
        float deckY = Math.Min(s.Left.Y, s.Right.Y) - 204f;
        float leftX = s.Left.X;
        float rightX = s.Right.X;
        float spanTotal = Math.Max(220f, rightX - leftX);
        float segW = spanTotal / 3f;

        // Collapse fractions per span:
        // Left span breaks during Intro (ticks 360..440), Center span in Stage 2, Right span in Stage 3!
        float leftDrop = s.Phase == ScourgePhase.Intro
            ? EaseOutCubic(SmoothStep(360f, 445f, s.Tick))
            : 1f;
        float centerDrop = s.Phase == ScourgePhase.Duel && s.Stage >= 2 || defeat ? 1f : 0f;
        float rightDrop = s.Phase == ScourgePhase.Duel && s.Stage >= 3 || defeat ? 1f : 0f;

        // 1. Flanking Iron Foundry Viaduct Piers (anchored visually at Left & Right ground, zero tile edits)
        DrawFoundryPier(b, s.Left, deckY, -1, furnaceHeat, k, s.Age);
        DrawFoundryPier(b, s.Right, deckY, 1, furnaceHeat, k, s.Age);

        // 2. Three-Span Collapsing Furnace Bridge Deck
        DrawBridgeSpan(b, leftX, leftX + segW, deckY, leftDrop, furnaceHeat, k, s.Age, 0);
        DrawBridgeSpan(b, leftX + segW, leftX + segW * 2f, deckY, centerDrop, furnaceHeat, k, s.Age, 1);
        DrawBridgeSpan(b, leftX + segW * 2f, rightX, deckY, rightDrop, furnaceHeat, k, s.Age, 2);

        // 3. Hanging Slag Cauldrons pouring molten threads during Intro/Duel
        if (furnaceHeat > 0.15f)
        {
            for (int i = 0; i < 2; i++)
            {
                float cx = MathHelper.Lerp(leftX, rightX, i == 0 ? 0.30f : 0.70f);
                float cy = deckY + 28f + MathF.Sin(s.Age * 0.04f + i * 2f) * 3f;
                // Chain & cauldron bowl
                SteppedBarWorld(b, new Vector2(cx, deckY), new Vector2(cx, cy - 8f), 4f, IronDark * k, 6);
                BoxWorld(b, cx, cy, 26f, 16f, InkDark * k);
                BoxWorld(b, cx, cy, 22f, 12f, IronMid * k);
                BoxWorld(b, cx, cy - 4f, 18f, 4f, SlagMid * (furnaceHeat * k));
                // Thin decorative molten pour stream (fades out well above players so it never confuses hitboxes)
                float streamLen = 48f + 16f * MathF.Sin(s.Age * 0.08f + i);
                RectWorld(b, cx - 2f, cy + 8f, 4f, streamLen, SlagDeep * (0.55f * furnaceHeat * k));
                RectWorld(b, cx - 1f, cy + 8f, 2f, streamLen * 0.7f, SlagHot * (0.60f * furnaceHeat * k * BattleEffects.Flash));
            }
        }

        // 4. Resting Cryo-Steam Quench Valves on the flanks (active one is drawn by ScourgeCounterNode!)
        bool leftNodeActive = s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph && s.CounterSide < 0;
        bool rightNodeActive = s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph && s.CounterSide > 0;
        if (!leftNodeActive)
            DrawCounterStation(b, s.Left - new Vector2(0f, 34f), isDecay: false, active: false, 1f, 0f, s.Age);
        if (!rightNodeActive)
            DrawCounterStation(b, s.Right - new Vector2(0f, 34f), isDecay: false, active: false, 1f, 0f, s.Age);

        // 5. Intro center forge eruption before Bloodthirster descends
        if (s.Phase == ScourgePhase.Intro && s.Tick >= 440)
        {
            float charge = SmoothStep(440f, 595f, s.Tick);
            Vector2 vortex = s.Center - new Vector2(0f, 140f);
            EngineEffects.GroundEllipse(s.Center - new Vector2(0f, 4f), 32f + charge * 84f, 12f + charge * 18f,
                SlagMid * (0.72f * charge * k), 3f, 24);
            BattleEffects.Ring(vortex, 92f - charge * 46f, SlagHot * (0.75f * charge * k), 3f, 20);
        }

        // 6. Ultimate Telegraph: blazing forge-chains from bridge -> Bloodthirster + cryo conduit from active Quench Valve!
        if (s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph)
        {
            float ratio = Math.Clamp(s.UltTick / (float)sys.UltTelegraphDuration, 0f, 1f);
            Vector2 bossPos = sys.Boss?.Center ?? (s.Center - new Vector2(0f, 218f));
            Vector2 lAnchor = new(leftX + 36f, deckY + 8f);
            Vector2 rAnchor = new(rightX - 36f, deckY + 8f);

            // Blazing forge-chains feeding boss
            SteppedBarWorld(b, lAnchor, bossPos, 6f, InkDark * 0.85f, 18);
            SteppedBarWorld(b, lAnchor, bossPos, 4f, Color.Lerp(SlagMid, SlagHot, ratio) * 0.90f, 18);
            SteppedBarWorld(b, rAnchor, bossPos, 6f, InkDark * 0.85f, 18);
            SteppedBarWorld(b, rAnchor, bossPos, 4f, Color.Lerp(SlagMid, SlagHot, ratio) * 0.90f, 18);

            // Ground blast preview line so players see the molten sweep coming
            EngineEffects.GroundBrackets(s.Center - new Vector2(0f, 4f), 140f + ratio * 180f, 26f,
                Color.Lerp(SlagMid, SlagHot, ratio) * (0.45f + 0.45f * ratio), 3f);

            // Crisp Cryo-Steam Counter Conduit from active Quench Valve pointing right up at the boss!
            Vector2 valvePos = sys.CounterPosition;
            float pulse = 0.62f + 0.38f * MathF.Sin(s.Age * 0.24f);
            EngineEffects.PixelBeam(valvePos - new Vector2(0f, 20f), bossPos, SteamTeal, SteamWhite, 4f * pulse, 0.55f);
            BattleEffects.Sight(valvePos, 46f - pulse * 8f, SteamTeal, s.Age * 0.06f);
        }
    }

    private static void DrawFoundryPier(SpriteBatch b, Vector2 foot, float deckY, int side, float heat, float k, int age)
    {
        float height = Math.Max(140f, foot.Y - deckY);
        float w = 52f;
        float topY = deckY - 36f;

        // Bold dark outline & 3-value iron column
        RectWorld(b, foot.X - w * 0.5f - 2f, topY - 2f, w + 4f, height + 40f, InkDark * (0.92f * k));
        RectWorld(b, foot.X - w * 0.5f, topY, w, height + 36f, IronDark * (0.92f * k));
        RectWorld(b, foot.X - w * 0.5f + 6f, topY + 4f, w - 12f, height + 28f, IronMid * (0.90f * k));
        RectWorld(b, foot.X + (side < 0 ? w * 0.25f : -w * 0.35f), topY + 6f, 6f, height + 24f, IronLight * (0.55f * k));

        // Riveted brass collar bands every 48px
        for (float y = topY + 24f; y < foot.Y - 24f; y += 48f)
        {
            RectWorld(b, foot.X - w * 0.5f - 4f, y, w + 8f, 10f, InkDark * (0.90f * k));
            RectWorld(b, foot.X - w * 0.5f - 2f, y + 2f, w + 4f, 6f, BrassDark * (0.92f * k));
            RectWorld(b, foot.X - w * 0.5f, y + 2f, w, 2f, BrassMid * (0.88f * k));
        }

        // Upper furnace grate window glowing with forge fire
        float grateY = deckY + 26f;
        RectWorld(b, foot.X - 14f, grateY, 28f, 44f, InkDark * k);
        if (heat > 0.04f)
        {
            float flick = 0.78f + 0.22f * MathF.Sin(age * 0.14f + side * 2f);
            RectWorld(b, foot.X - 10f, grateY + 4f, 20f, 36f, SlagDeep * (heat * k));
            RectWorld(b, foot.X - 6f, grateY + 10f, 12f, 24f, SlagMid * (heat * flick * k));
            RectWorld(b, foot.X - 4f, grateY + 16f, 8f, 12f, SlagHot * (heat * flick * k * BattleEffects.Flash));
        }
        // Iron grate bars over furnace mouth
        for (int bar = -1; bar <= 1; bar++)
            RectWorld(b, foot.X + bar * 6f - 1f, grateY + 2f, 2f, 40f, InkDark * (0.85f * k));

        // Gothic crenellated pier crown
        RectWorld(b, foot.X - w * 0.65f, topY - 14f, w * 1.3f, 16f, InkDark * k);
        RectWorld(b, foot.X - w * 0.60f, topY - 12f, w * 1.2f, 12f, IronMid * k);
        RectWorld(b, foot.X - w * 0.55f, topY - 12f, w * 1.1f, 4f, BrassMid * (0.82f * k));
    }

    private static void DrawBridgeSpan(
        SpriteBatch b, float x0, float x1, float deckY, float collapse, float heat, float k, int age, int spanIdx)
    {
        float midX = (x0 + x1) * 0.5f;
        if (collapse <= 0.02f)
        {
            // Intact riveted iron bridge deck + gothic under-arch trusses
            SpanWorld(b, x0, x1, deckY - 12f, 22f, InkDark * (0.94f * k));
            SpanWorld(b, x0 + 2f, x1 - 2f, deckY - 10f, 18f, IronDark * (0.94f * k));
            SpanWorld(b, x0 + 4f, x1 - 4f, deckY - 8f, 6f, IronMid * (0.90f * k));
            SpanWorld(b, x0 + 4f, x1 - 4f, deckY - 10f, 2f, BrassMid * (0.85f * k));

            // Glowing molten slag runner along bridge trough
            if (heat > 0.05f)
            {
                float pulse = 0.76f + 0.24f * MathF.Sin(age * 0.11f + spanIdx * 1.9f);
                SpanWorld(b, x0 + 10f, x1 - 10f, deckY, 4f, SlagMid * (0.85f * heat * pulse * k));
                SpanWorld(b, x0 + 16f, x1 - 16f, deckY, 2f, SlagHot * (0.72f * heat * pulse * k * BattleEffects.Flash));
            }

            // Stepped iron truss ribs underneath
            for (int r = 0; r < 3; r++)
            {
                float rx = MathHelper.Lerp(x0 + 24f, x1 - 24f, r / 2f);
                SteppedBarWorld(b, new Vector2(rx, deckY + 8f), new Vector2(rx + (r == 1 ? 0f : (r == 0 ? 22f : -22f)), deckY + 34f),
                    4f, IronDark * (0.9f * k), 6);
            }
            return;
        }

        // Collapsing / Broken Span: two jagged canted girder halves sagging down into a molten fissure!
        float drop = collapse * 56f;
        float gap = collapse * 28f;
        Vector2 leftStart = new(x0, deckY);
        Vector2 leftTip = new(midX - gap, deckY + drop);
        Vector2 rightStart = new(x1, deckY);
        Vector2 rightTip = new(midX + gap, deckY + drop * 0.85f);

        // Left broken girder jaw
        SteppedBarWorld(b, leftStart, leftTip, 18f, InkDark * (0.94f * k), 14);
        SteppedBarWorld(b, leftStart, leftTip, 14f, IronDark * (0.94f * k), 14);
        SteppedBarWorld(b, leftStart - new Vector2(0f, 4f), leftTip - new Vector2(0f, 4f), 4f, IronLight * (0.65f * k), 12);
        // Right broken girder jaw
        SteppedBarWorld(b, rightStart, rightTip, 18f, InkDark * (0.94f * k), 14);
        SteppedBarWorld(b, rightStart, rightTip, 14f, IronDark * (0.94f * k), 14);
        SteppedBarWorld(b, rightStart - new Vector2(0f, 4f), rightTip - new Vector2(0f, 4f), 4f, IronLight * (0.65f * k), 12);

        // White-hot sheared metal ends & swaying snapped chains
        if (heat > 0.04f)
        {
            BoxWorld(b, leftTip.X, leftTip.Y, 12f, 12f, SlagMid * (heat * k));
            BoxWorld(b, leftTip.X, leftTip.Y, 6f, 6f, SlagHot * (heat * k * BattleEffects.Flash));
            BoxWorld(b, rightTip.X, rightTip.Y, 12f, 12f, SlagMid * (heat * k));
            BoxWorld(b, rightTip.X, rightTip.Y, 6f, 6f, SlagHot * (heat * k * BattleEffects.Flash));
        }

        float sway = MathF.Sin(age * 0.055f + spanIdx * 2.1f) * 10f;
        SteppedBarWorld(b, leftTip, leftTip + new Vector2(sway, 42f), 4f, BrassDark * (0.85f * k), 7);
        SteppedBarWorld(b, rightTip, rightTip + new Vector2(-sway * 0.8f, 36f), 4f, BrassDark * (0.85f * k), 7);
    }

    // -------------------------------------------------------------------------
    // DECAY ARENA: Diseased Breathing Towers + Sanctified Purge Braziers
    // -------------------------------------------------------------------------

    private static void DrawDecayBreathingTowers(SpriteBatch b, ScourgeSystem sys, in ScourgeState s)
    {
        float k = s.Fade;
        bool defeat = s.Phase == ScourgePhase.Defeat;
        float deflate = defeat ? SmoothStep(10f, 185f, s.Tick) : 0f;
        float rise = s.Phase == ScourgePhase.Intro ? EaseOutCubic(SmoothStep(0f, 180f, s.Tick)) : 1f;

        float breathFreq = s.Stage >= 3 ? 0.095f : s.Stage == 2 ? 0.068f : 0.045f;
        float ultInhale = s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph
            ? Math.Clamp(s.UltTick / (float)sys.UltTelegraphDuration, 0f, 1f)
            : 0f;
        float ultExhale = s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Execute
            ? Math.Clamp(1f - s.UltTick / (float)sys.UltExecuteDuration, 0f, 1f)
            : 0f;

        DrawSingleBreathingTower(b, s.Left, -1, s.Age, breathFreq, rise, deflate, ultInhale, ultExhale, s.Stage, k);
        DrawSingleBreathingTower(b, s.Right, 1, s.Age + 45, breathFreq, rise, deflate, ultInhale, ultExhale, s.Stage, k);

        // Resting Sanctified Purge Braziers on flanks (active one is drawn by ScourgeCounterNode)
        bool leftNodeActive = s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph && s.CounterSide < 0;
        bool rightNodeActive = s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph && s.CounterSide > 0;
        if (!leftNodeActive)
            DrawCounterStation(b, s.Left - new Vector2(0f, 34f), isDecay: true, active: false, 1f, 0f, s.Age);
        if (!rightNodeActive)
            DrawCounterStation(b, s.Right - new Vector2(0f, 34f), isDecay: true, active: false, 1f, 0f, s.Age);

        // Intro subterranean blight pustule heave before GreatUncleanOne rises
        if (s.Phase == ScourgePhase.Intro && s.Tick >= 380)
        {
            float swell = SmoothStep(380f, 610f, s.Tick);
            float rX = 36f + swell * 74f;
            float rY = 14f + swell * 28f;
            EngineEffects.GroundEllipse(s.Center - new Vector2(0f, 6f), rX, rY * 0.5f, LungMid * (0.78f * swell * k), 3f, 24);
            BoxWorld(b, s.Center.X, s.Center.Y - rY * 0.45f, rX * 1.1f, rY, LungDark * (0.75f * swell * k));
            BoxWorld(b, s.Center.X, s.Center.Y - rY * 0.55f, rX * 0.65f, rY * 0.55f, LungBright * (0.68f * swell * k));
        }

        // Ultimate Telegraph: sickly green inhalation suction into both breathing towers + golden Purge Flue path!
        if (s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph)
        {
            Vector2 bossPos = sys.Boss?.Center ?? (s.Center - new Vector2(0f, 60f));
            Vector2 lBelfry = s.Left - new Vector2(0f, 210f);
            Vector2 rBelfry = s.Right - new Vector2(0f, 210f);

            // Inhaling spore-suction filaments pulling from boss & arena up into both towers
            int strands = BattleEffects.Reduced ? 3 : 6;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 belfry = side < 0 ? lBelfry : rBelfry;
                EngineEffects.PixelBeam(bossPos, belfry, LungDark, LungBright, 3f + ultInhale * 4f, 0.52f);
                for (int i = 0; i < strands; i++)
                {
                    float cyc = (s.Age * 0.045f + i / (float)strands) % 1f;
                    Vector2 start = belfry + new Vector2(-side * (160f - cyc * 140f), 90f - cyc * 90f + MathF.Sin(i * 2.1f) * 32f);
                    Vector2 end = Vector2.Lerp(start, belfry, 0.34f);
                    BattleEffects.Line(start, end, LungBright * (0.65f * MathF.Sin(cyc * MathHelper.Pi)), 2f);
                }
            }

            // Crisp Golden Promethium Flue Path showing how igniting the Purge Brazier blasts up the inhaling tower!
            Vector2 brazierPos = sys.CounterPosition;
            Vector2 targetBelfry = s.CounterSide < 0 ? lBelfry : rBelfry;
            float pulse = 0.62f + 0.38f * MathF.Sin(s.Age * 0.24f);
            EngineEffects.PixelBeam(brazierPos - new Vector2(0f, 22f), targetBelfry, PurgeAmber, PurgeCore, 4f * pulse, 0.60f);
            BattleEffects.Sight(brazierPos, 46f - pulse * 8f, PurgeAmber, s.Age * 0.06f);
        }
    }

    private static void DrawSingleBreathingTower(
        SpriteBatch b, Vector2 foot, int side, int age, float freq, float rise, float deflate,
        float ultInhale, float ultExhale, byte stage, float k)
    {
        float height = Math.Max(40f, 256f * rise * (1f - deflate * 0.58f));
        float topY = foot.Y - height;

        // Organic breathing expansion of the middle lung-bellows ribs!
        float sine = 0.5f + 0.5f * MathF.Sin(age * freq);
        float swell = MathHelper.Clamp(
            (sine * (0.75f + stage * 0.14f) + ultInhale * 0.72f - ultExhale * 0.45f) * (1f - deflate),
            0f, 1.45f);

        float baseW = 62f;
        float lungHalfW = 24f + swell * 18f;
        float lungMidY = topY + height * 0.48f;
        float lungHalfH = height * 0.24f;

        // 1. Central corroded gothic masonry shaft (3-tier iron/moss/bone)
        RectWorld(b, foot.X - baseW * 0.5f - 2f, topY + 24f, baseW + 4f, height - 20f, InkDark * (0.94f * k));
        RectWorld(b, foot.X - baseW * 0.5f, topY + 26f, baseW, height - 24f, RustDark * (0.94f * k));
        RectWorld(b, foot.X - baseW * 0.36f, topY + 30f, baseW * 0.72f, height - 30f, RustMid * (0.90f * k));

        // 2. Bulging organic breathing lung-sacs protruding on both sides of the tower ribs!
        if (height > 90f && deflate < 0.85f)
        {
            const int slices = 9;
            float sliceH = (lungHalfH * 2f) / slices;
            Color sacOuter = Color.Lerp(LungDark, LungMid, MathHelper.Clamp(swell * 0.65f, 0f, 1f));
            Color sacInner = Color.Lerp(LungMid, LungBright, MathHelper.Clamp(swell * 0.85f, 0f, 1f));

            for (int i = 0; i < slices; i++)
            {
                float u = ((i + 0.5f) / slices) * 2f - 1f; // -1..1
                float bulge = MathF.Sqrt(Math.Max(0.05f, 1f - u * u));
                float wSlice = (baseW * 0.48f + lungHalfW * bulge) * 2f;
                float sy = lungMidY + u * lungHalfH - sliceH * 0.5f;

                RectWorld(b, foot.X - wSlice * 0.5f - 2f, sy, wSlice + 4f, sliceH + 2f, InkDark * (0.92f * k));
                RectWorld(b, foot.X - wSlice * 0.5f, sy, wSlice, sliceH, sacOuter * (0.90f * k));
                if (wSlice > 20f)
                {
                    RectWorld(b, foot.X - wSlice * 0.36f, sy + 2f, wSlice * 0.72f, Math.Max(2f, sliceH - 2f),
                        sacInner * (0.78f * k * (0.55f + 0.45f * BattleEffects.Flash)));
                }
            }

            // Corroded iron rib cages strapped tightly over the breathing lungs
            for (int r = -1; r <= 1; r++)
            {
                float ry = lungMidY + r * (lungHalfH * 0.58f);
                float ribW = baseW + lungHalfW * (r == 0 ? 1.85f : 1.35f);
                RectWorld(b, foot.X - ribW * 0.5f, ry - 4f, ribW, 8f, InkDark * (0.94f * k));
                RectWorld(b, foot.X - ribW * 0.5f + 2f, ry - 2f, ribW - 4f, 4f, BoneMid * (0.84f * k));
            }

            // Glowing pustule blisters opening in Stage 2 & 3
            if (stage >= 2)
            {
                for (int bIdx = -1; bIdx <= 1; bIdx += 2)
                {
                    float bx = foot.X + bIdx * (baseW * 0.45f + lungHalfW * 0.55f);
                    float by = lungMidY + bIdx * 14f;
                    BoxWorld(b, bx, by, 12f, 12f, InkDark * k);
                    BoxWorld(b, bx, by, 8f, 8f, LungBright * (0.92f * k));
                }
            }
        }

        // 3. Upper gothic plague-belfry arch & swaying rusted plague bell
        float belfryY = topY + 26f;
        RectWorld(b, foot.X - 36f, belfryY - 8f, 72f, 12f, InkDark * k);
        RectWorld(b, foot.X - 34f, belfryY - 6f, 68f, 8f, RustLight * (0.85f * k));
        // Pointed spire roof
        for (int stepY = 0; stepY < 6; stepY++)
        {
            float rw = Math.Max(8f, 64f - stepY * 10f);
            RectWorld(b, foot.X - rw * 0.5f, belfryY - 12f - stepY * 6f, rw, 6f,
                (stepY % 2 == 0 ? InkDark : RustDark) * (0.94f * k));
        }
        // Open belfry cavity + swaying brass plague bell
        RectWorld(b, foot.X - 18f, belfryY + 4f, 36f, 38f, VoidBlack * (0.92f * k));
        float bellSwing = MathF.Sin(age * (0.06f + ultInhale * 0.14f) + side) * (5f + ultInhale * 8f);
        Vector2 bellCenter = new(foot.X + bellSwing, belfryY + 24f);
        BoxWorld(b, bellCenter.X, bellCenter.Y, 16f, 18f, InkDark * k);
        BoxWorld(b, bellCenter.X, bellCenter.Y, 12f, 14f, BrassDark * (0.94f * k));
        BoxWorld(b, bellCenter.X, bellCenter.Y + 4f, 14f, 4f, BrassMid * (0.90f * k));
        if (deflate < 0.5f)
            BoxWorld(b, bellCenter.X, bellCenter.Y + 8f, 4f, 4f, LungBright * (0.85f * k));
    }

    // =========================================================================
    // 3. Playable Counter Stations & Discharge Beams
    // =========================================================================

    internal static void DrawCounterStation(
        SpriteBatch b, Vector2 center, bool isDecay, bool active, float hpRatio, float holdRatio, float age)
    {
        float pulse = active ? 0.65f + 0.35f * MathF.Sin(age * 0.22f) : 0.3f;
        Color accent = isDecay ? PurgeAmber : SteamTeal;
        Color core = isDecay ? PurgeCore : SteamWhite;
        float alpha = active ? 1f : 0.55f;

        if (!isDecay)
        {
            // Blood Arena: Pressurized Cryo-Steam Quench Valve pedestal & iron handwheel
            BoxWorld(b, center.X, center.Y + 12f, 36f, 32f, InkDark * alpha);
            BoxWorld(b, center.X, center.Y + 12f, 32f, 28f, IronDark * alpha);
            BoxWorld(b, center.X, center.Y + 10f, 24f, 20f, IronMid * alpha);
            // Pressurized cryo-coolant core window
            BoxWorld(b, center.X, center.Y + 8f, 12f, 14f, (active ? accent : IronLight) * (0.85f * pulse * alpha));
            if (active)
                BoxWorld(b, center.X, center.Y + 8f, 6f, 10f, core * (0.92f * pulse));
            // Top brass valve wheel
            BoxWorld(b, center.X, center.Y - 12f, 28f, 8f, InkDark * alpha);
            BoxWorld(b, center.X, center.Y - 12f, 24f, 4f, (active ? BrassLight : BrassDark) * alpha);
        }
        else
        {
            // Decay Arena: Sanctified Promethium Purge Brazier pedestal & flame bowl
            BoxWorld(b, center.X, center.Y + 14f, 34f, 28f, InkDark * alpha);
            BoxWorld(b, center.X, center.Y + 14f, 30f, 24f, RustDark * alpha);
            BoxWorld(b, center.X, center.Y - 2f, 40f, 12f, InkDark * alpha);
            BoxWorld(b, center.X, center.Y - 2f, 36f, 8f, BrassDark * alpha);
            BoxWorld(b, center.X, center.Y - 4f, 32f, 4f, (active ? BrassLight : BrassMid) * alpha);
            if (active)
            {
                float flameH = 14f + pulse * 10f;
                BoxWorld(b, center.X, center.Y - 10f - flameH * 0.35f, 16f, flameH, accent * 0.90f);
                BoxWorld(b, center.X, center.Y - 8f - flameH * 0.25f, 8f, flameH * 0.65f, core * (0.95f * BattleEffects.Flash));
            }
        }

        if (!active) return;

        // Rotating 2x2 tactical targeting brackets + floating downward chevron arrow
        float bob = MathF.Sin(age * 0.16f) * 5f;
        Vector2 arrowTip = center - new Vector2(0f, 38f - bob);
        BoxWorld(b, arrowTip.X, arrowTip.Y, 14f, 6f, InkDark);
        BoxWorld(b, arrowTip.X, arrowTip.Y, 10f, 2f, core);
        BoxWorld(b, arrowTip.X, arrowTip.Y + 4f, 6f, 4f, accent);

        BattleEffects.Ring(center, 34f + pulse * 6f, accent * 0.85f, 3f, 20, age * 0.04f, MathHelper.TwoPi);

        // Progress gauge: shows either remaining hits to shatter OR proximity manual release progress
        Vector2 screen = center - Main.screenPosition;
        if (holdRatio > 0.02f)
            PanelInk.Bar(b, new Rectangle((int)screen.X - 24, (int)screen.Y - 56, 48, 6), holdRatio, core);
        else
            PanelInk.Bar(b, new Rectangle((int)screen.X - 24, (int)screen.Y - 56, 48, 6), hpRatio, accent);
    }

    internal static void DrawCounterDischarge(SpriteBatch b, Vector2 from, Vector2 to, bool isDecay, float k, int age)
    {
        float flash = BattleEffects.Flash;
        Color outer = isDecay ? PurgeAmber : SteamTeal;
        Color core = isDecay ? PurgeCore : SteamWhite;

        if (!isDecay)
        {
            // Cryo-Steam high-pressure jet blasting from Quench Valve straight into Bloodthirster
            EngineEffects.PixelBeam(from, to, outer, core, 26f * k + 4f, k * (0.65f + 0.35f * flash));
            BattleEffects.Ring(to, 26f + (1f - k) * 140f, outer * k, 4f, 24);
        }
        else
        {
            // Promethium Backdraft: vertical column up the tower flue + roaring fireball arc onto GreatUncleanOne!
            Vector2 belfry = from - new Vector2(0f, 185f);
            EngineEffects.PixelBeam(from, belfry, outer, core, 28f * k + 4f, k * (0.65f + 0.35f * flash));
            EngineEffects.PixelBeam(belfry, to, outer, core, 22f * k + 4f, k * (0.65f + 0.35f * flash));
            BattleEffects.Ring(belfry, 30f + (1f - k) * 155f, outer * k, 4f, 24);
        }
    }

    // =========================================================================
    // 4. Dramatic Animated Boss Defeat (Uses actual Commander sprite + 2x2 shatter)
    // =========================================================================

    private static void DrawAnimatedDefeat(SpriteBatch b, in ScourgeState s)
    {
        int t = s.Tick;
        if (t < 0 || t >= ScourgeSystem.DefeatTicks) return;

        bool blood = s.Arena == ScourgeArena.Blood;
        int npcType = blood ? ModContent.NPCType<Bloodthirster>() : ModContent.NPCType<GreatUncleanOne>();
        if ((uint)npcType >= TextureAssets.Npc.Length) return;
        Main.instance.LoadNPC(npcType);
        Texture2D tex = TextureAssets.Npc[npcType].Value;
        if (tex == null || tex.IsDisposed) return;

        int frames = Math.Max(1, Main.npcFrameCount[npcType]);
        int frameH = tex.Height / frames;
        Rectangle srcFrame = new(0, frameH * (frames - 1), tex.Width, frameH);
        SpriteEffects fx = s.DeathFacing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        Vector2 pos = s.DeathPos;
        Color accent = blood ? SlagHot : LungBright;
        Color holy = Color.Gold;

        if (t < 116)
        {
            // Phase 1 of defeat (0..1.9s): convulsing boss silhouette fractured by radiant 2x2 fissure rays!
            float p = t / 116f;
            int q = t / 3;
            Vector2 shake = new(HashSigned(q * 31 + 7) * (3f + p * 7f), HashSigned(q * 47 + 13) * (3f + p * 5f));
            Vector2 drawPos = Snap2(pos + shake) - Main.screenPosition;

            Color tint = Color.Lerp(Color.White, blood ? SlagMid : PurgeAmber, p * 0.72f);
            b.Draw(tex, drawPos, srcFrame, tint, MathF.Sin(t * 0.25f) * 0.08f * p,
                new Vector2(srcFrame.Width * 0.5f, srcFrame.Height * 0.5f), 1f + p * 0.12f, fx, 0f);

            // Radiant fracture beams bursting outward from the boss's core
            int rays = BattleEffects.Reduced ? 4 : 8;
            for (int i = 0; i < rays; i++)
            {
                float ang = i * (MathHelper.TwoPi / rays) + p * 0.8f;
                float len = (24f + p * 118f) * (0.75f + 0.25f * Hash01(i * 19 + 3));
                Vector2 end = pos + ang.ToRotationVector2() * len;
                EngineEffects.PixelBeam(pos, end, accent, Color.White, 2f + p * 6f, (0.55f + 0.45f * p) * BattleEffects.Flash);
            }
        }
        else
        {
            // Phase 2 of defeat (1.9..4.0s): boss dissolves into ascending stepped ash strips & golden dawn pillar!
            float p = Math.Clamp((t - 116f) / 110f, 0f, 1f);
            float inv = 1f - p;
            const int strips = 10;
            int stripH = Math.Max(2, frameH / strips);
            for (int i = 0; i < strips; i++)
            {
                Rectangle slice = new(0, srcFrame.Y + i * stripH, tex.Width, stripH);
                float driftX = HashSigned(i * 53 + 17) * p * 78f;
                float driftY = -p * (48f + i * 14f);
                Vector2 stripPos = Snap2(pos + new Vector2(driftX, -frameH * 0.5f + i * stripH + driftY)) - Main.screenPosition;
                Color c = Color.Lerp(holy, accent, 0.35f) * (inv * inv);
                b.Draw(tex, stripPos, slice, c, 0f, new Vector2(tex.Width * 0.5f, 0f), 1f, fx, 0f);
            }

            // Vertical victory light pillar over the rally point
            float pillarW = Math.Max(4f, (1f - p) * 56f);
            RectWorld(b, pos.X - pillarW * 0.5f, pos.Y - 460f, pillarW, 520f,
                AdditiveColor(holy, 0.32f * inv * BattleEffects.Flash));
            BattleEffects.Ring(pos, 32f + p * 220f, holy * inv, 4f, 32);
        }
    }

    // =========================================================================
    // 5. Encounter Hazard Projectile Art
    // =========================================================================

    internal static void DrawHazardProjectile(Projectile proj, ScourgeHazardKind kind, int age, int stage)
    {
        Vector2 p = Snap2(proj.Center);
        float flash = BattleEffects.Flash;

        switch (kind)
        {
            case ScourgeHazardKind.SlagWave:
            {
                float h = 38f + stage * 6f;
                BoxWorld(Main.spriteBatch, p.X, p.Y, 38f, h + 4f, InkDark * 0.92f);
                BoxWorld(Main.spriteBatch, p.X, p.Y, 32f, h, SlagDeep * 0.94f);
                BoxWorld(Main.spriteBatch, p.X, p.Y - 4f, 22f, h * 0.72f, SlagMid * 0.95f);
                BoxWorld(Main.spriteBatch, p.X, p.Y - 8f, 10f, h * 0.45f, SlagHot * (0.92f * flash));
                break;
            }
            case ScourgeHazardKind.MoltenCinder:
            {
                if (age < 28)
                {
                    // Vertical drop plumb-line telegraph before cinder falls!
                    float t = age / 28f;
                    BattleEffects.Line(p, p + new Vector2(0f, 340f), SlagMid * (0.35f + 0.35f * t), 2f);
                    BattleEffects.Sight(p, 22f - t * 8f, SlagHot, age * 0.1f);
                }
                BattleEffects.Trail(proj, SlagMid, 8f);
                BoxWorld(Main.spriteBatch, p.X, p.Y, 18f, 18f, InkDark);
                BoxWorld(Main.spriteBatch, p.X, p.Y, 14f, 14f, SlagMid);
                BoxWorld(Main.spriteBatch, p.X, p.Y, 6f, 6f, SlagHot * flash);
                break;
            }
            case ScourgeHazardKind.SporeBillow:
            {
                float pulse = 0.88f + 0.12f * MathF.Sin(age * 0.2f);
                float r = 24f * pulse;
                BoxWorld(Main.spriteBatch, p.X, p.Y, r * 2.1f, r * 1.8f, InkDark * 0.78f);
                BoxWorld(Main.spriteBatch, p.X, p.Y, r * 1.8f, r * 1.5f, LungDark * 0.88f);
                BoxWorld(Main.spriteBatch, p.X, p.Y - 4f, r * 1.2f, r, LungMid * 0.90f);
                BoxWorld(Main.spriteBatch, p.X - 4f, p.Y - 6f, 8f, 8f, LungBright * (0.85f * flash));
                break;
            }
            case ScourgeHazardKind.BileDrop:
            {
                BattleEffects.Trail(proj, LungMid, 6f);
                BoxWorld(Main.spriteBatch, p.X, p.Y, 16f, 16f, InkDark);
                BoxWorld(Main.spriteBatch, p.X, p.Y, 12f, 12f, LungMid);
                BoxWorld(Main.spriteBatch, p.X, p.Y, 6f, 6f, LungBright * flash);
                break;
            }
        }
    }

    // =========================================================================
    // 6. Custom 2x2 Pixel-Art Reward Weapon Icons (Inventory & World)
    // =========================================================================

    internal static Vector2 InventoryCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale) =>
        position + (frame.Size() * 0.5f - origin) * scale;

    internal static void DrawCleaverIcon(SpriteBatch sb, Vector2 center, Color tint, float rotation, float scale)
    {
        if (Main.dedServ) return;
        int itemType = ModContent.ItemType<ScourgeFurnaceCleaver>();
        if ((uint)itemType >= TextureAssets.Item.Length) return;
        Texture2D axe = TextureAssets.Item[itemType].Value;
        if (axe == null || axe.IsDisposed) return;

        float s = MathF.Max(0.5f, scale);
        sb.Draw(axe, center, null, MultiplyColor(tint, new Color(255, 206, 176)),
            rotation, axe.Size() * 0.5f, scale * 0.96f, SpriteEffects.None, 0f);

        // Molten furnace blade edge + brass collar + cryo-steam rivet accent
        Vector2 edge = center + new Vector2(10f, -10f).RotatedBy(rotation) * scale;
        UiBox(sb, edge, 12f * s, 6f * s, rotation + 0.78f, MultiplyColor(tint, InkDark));
        UiBox(sb, edge, 8f * s, 4f * s, rotation + 0.78f, MultiplyColor(tint, SlagMid));
        UiBox(sb, edge, 4f * s, 2f * s, rotation + 0.78f, MultiplyColor(tint, SlagHot));

        Vector2 vent = center + new Vector2(-4f, 4f).RotatedBy(rotation) * scale;
        UiBox(sb, vent, 8f * s, 8f * s, rotation, MultiplyColor(tint, InkDark));
        UiBox(sb, vent, 4f * s, 4f * s, rotation, MultiplyColor(tint, SteamTeal));
    }

    internal static void DrawCenserIcon(SpriteBatch sb, Vector2 center, Color tint, float rotation, float scale)
    {
        if (Main.dedServ) return;
        int itemType = ModContent.ItemType<ScourgeBlightCenser>();
        if ((uint)itemType >= TextureAssets.Item.Length) return;
        Texture2D censer = TextureAssets.Item[itemType].Value;
        if (censer == null || censer.IsDisposed) return;

        float s = MathF.Max(0.5f, scale);
        sb.Draw(censer, center, null, MultiplyColor(tint, new Color(224, 246, 188)),
            rotation, censer.Size() * 0.5f, scale * 1.04f, SpriteEffects.None, 0f);

        // Gothic purge cage core + twin promethium pilot sparks
        UiBox(sb, center, 10f * s, 10f * s, rotation + MathHelper.PiOver4, MultiplyColor(tint, InkDark));
        UiBox(sb, center, 6f * s, 6f * s, rotation + MathHelper.PiOver4, MultiplyColor(tint, LungBright));

        Vector2 flameA = center + new Vector2(-9f, -9f).RotatedBy(rotation) * scale;
        Vector2 flameB = center + new Vector2(9f, -9f).RotatedBy(rotation) * scale;
        UiBox(sb, flameA, 6f * s, 6f * s, rotation, MultiplyColor(tint, InkDark));
        UiBox(sb, flameA, 2f * s, 2f * s, rotation, MultiplyColor(tint, PurgeAmber));
        UiBox(sb, flameB, 6f * s, 6f * s, rotation, MultiplyColor(tint, InkDark));
        UiBox(sb, flameB, 2f * s, 2f * s, rotation, MultiplyColor(tint, PurgeCore));
    }

    // =========================================================================
    // 7. Zero-Allocation Coarse-Pixel Primitives
    // =========================================================================

    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;
    internal static Vector2 Snap2(Vector2 p) => new(Snap2(p.X), Snap2(p.Y));
    private static float SnapGrid(float v, float step) => MathF.Floor(v / step) * step;

    private static float SmoothStep(float e0, float e1, float x)
    {
        if (e1 <= e0) return x >= e1 ? 1f : 0f;
        float t = MathHelper.Clamp((x - e0) / (e1 - e0), 0f, 1f);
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

    private static Color MultiplyColor(Color a, Color b) =>
        new((a.R * b.R) / 255, (a.G * b.G) / 255, (a.B * b.B) / 255, (a.A * b.A) / 255);

    private static void UiBox(SpriteBatch sb, Vector2 center, float w, float h, float rot, Color col)
    {
        if (w <= 0.5f || h <= 0.5f || col.A == 0) return;
        sb.Draw(TextureAssets.MagicPixel.Value, center, new Rectangle(0, 0, 1, 1), col, rot,
            new Vector2(0.5f, 0.5f), new Vector2(w, h), SpriteEffects.None, 0f);
    }

    private static void RectScreen(SpriteBatch b, float x, float y, float w, float h, Color color, float step = 2f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0)) return;
        int sx = (int)SnapGrid(x, step);
        int sy = (int)SnapGrid(y, step);
        int sw = Math.Max((int)step, (int)SnapGrid(w + step * 0.5f, step));
        int sh = Math.Max((int)step, (int)SnapGrid(h + step * 0.5f, step));
        b.Draw(TextureAssets.MagicPixel.Value, new Rectangle(sx, sy, sw, sh), color);
    }

    private static void RectWorld(SpriteBatch b, float worldX, float worldY, float w, float h, Color color)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0)) return;
        float sw = Math.Max(2f, Snap2(w + 1f));
        float sh = Math.Max(2f, Snap2(h + 1f));
        float sx = Snap2(worldX) - Main.screenPosition.X;
        float sy = Snap2(worldY) - Main.screenPosition.Y;
        b.Draw(TextureAssets.MagicPixel.Value, new Vector2(sx, sy), new Rectangle(0, 0, 1, 1), color, 0f,
            Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    private static void BoxWorld(SpriteBatch b, float cx, float cy, float w, float h, Color color) =>
        RectWorld(b, cx - w * 0.5f, cy - h * 0.5f, w, h, color);

    private static void SpanWorld(SpriteBatch b, float x0, float x1, float topY, float h, Color color)
    {
        if (x1 > x0) RectWorld(b, x0, topY, x1 - x0, h, color);
    }

    private static void SteppedBarWorld(SpriteBatch b, Vector2 a, Vector2 c, float thick, Color color, int maxSteps = 18)
    {
        Vector2 d = c - a;
        float len = d.Length();
        if (len < 1f || thick <= 0.5f) return;
        float t = Math.Max(2f, Snap2(thick + 1f));
        int steps = Math.Clamp((int)MathF.Ceiling(len / Math.Max(4f, t * 0.85f)), 2, maxSteps);
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(a, c, i / (float)steps);
            BoxWorld(b, p.X, p.Y, t, t, color);
        }
    }
}
