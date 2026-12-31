using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only 2x2 coarse-pixel renderer for the Broodheart underground hive assault.
/// Strictly read-only, zero per-frame heap allocations, zero SpriteBatch Begin/End calls,
/// bold dark ink silhouettes, 3-value clusters, and high-contrast low-effects telegraphs.
/// </summary>
internal static class BroodheartArt
{
    // Unified Hive Interior Palette (matches Chapter C chitin/bone + hot acid-chartreuse accent)
    internal static readonly Color Ink = new(22, 15, 36);
    internal static readonly Color Abyss = new(30, 12, 44);
    internal static readonly Color ChitinDark = new(48, 21, 77);
    internal static readonly Color ChitinMid = new(93, 38, 120);
    internal static readonly Color ChitinLight = new(151, 68, 189);

    internal static readonly Color FleshDark = new(82, 24, 58);
    internal static readonly Color FleshMid = new(152, 30, 86);
    internal static readonly Color SporeHot = new(218, 56, 126);

    internal static readonly Color BoneShadow = new(146, 124, 110);
    internal static readonly Color BoneMid = new(204, 174, 132);
    internal static readonly Color BoneBright = new(242, 224, 184);

    // Hot Acid-Chartreuse Accent & Cauterize Gold Contrast
    internal static readonly Color AcidDark = new(74, 134, 34);
    internal static readonly Color AcidMid = new(134, 204, 58);
    internal static readonly Color AcidHot = new(206, 248, 108);
    internal static readonly Color CoreWhite = new(246, 255, 214);

    internal static readonly Color CauterizeDark = new(168, 92, 28);
    internal static readonly Color CauterizeGold = new(248, 182, 68);
    internal static readonly Color CauterizeCore = new(255, 244, 194);
    internal static readonly Color WarnRed = new(244, 78, 66);

    // =========================================================================
    // Strict 2x2 Grid Primitives (World & UI Space, Zero Begin/End)
    // =========================================================================

    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;
    internal static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);
    internal static float Clamp01(float v) => v <= 0f ? 0f : (v >= 1f ? 1f : v);
    internal static float Smooth(float t) => t * t * (3f - 2f * t);

    internal static Color LitTint(Color baseColor, Color lightColor, float lift = 0.52f)
    {
        Color eff = Color.Lerp(lightColor, Color.White, lift);
        return new Color(
            (byte)((baseColor.R * eff.R) / 255),
            (byte)((baseColor.G * eff.G) / 255),
            (byte)((baseColor.B * eff.B) / 255),
            baseColor.A);
    }

    internal static void RectWorld(SpriteBatch sb, Vector2 screenPos, float x, float y, float w, float h, Color color)
    {
        if (Main.dedServ || w < 2f || h < 2f || color.A == 0) return;
        Texture2D px = TextureAssets.MagicPixel?.Value;
        if (px == null) return;
        float sx = Snap2(x);
        float sy = Snap2(y);
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        sb.Draw(px, new Vector2(sx - screenPos.X, sy - screenPos.Y), new Rectangle(0, 0, 1, 1),
            color, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    internal static void BoxWorld(SpriteBatch sb, Vector2 screenPos, float cx, float cy, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0) return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        RectWorld(sb, screenPos, cx - sw * 0.5f, cy - sh * 0.5f, sw, sh, color);
    }

    internal static void OutlinedCluster(
        SpriteBatch sb, Vector2 screenPos, float cx, float cy, float w, float h,
        Color dark, Color mid, Color light, float alpha = 1f)
    {
        if (w < 4f || h < 4f || alpha <= 0.01f) return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        float sx = Snap2(cx - sw * 0.5f);
        float sy = Snap2(cy - sh * 0.5f);
        RectWorld(sb, screenPos, sx - 2f, sy - 2f, sw + 4f, sh + 4f, Ink * alpha);
        RectWorld(sb, screenPos, sx, sy, sw, sh, dark * alpha);
        if (sw >= 6f && sh >= 6f)
            RectWorld(sb, screenPos, sx, sy, sw - 2f, sh - 2f, mid * alpha);
        if (sw >= 8f && sh >= 6f)
            RectWorld(sb, screenPos, sx + 2f, sy, sw - 6f, 2f, light * alpha);
    }

    internal static void SteppedLimb(
        SpriteBatch sb, Vector2 screenPos, Vector2 a, Vector2 b, float thick,
        Color dark, Color mid, Color rim, float alpha = 1f, int maxSteps = 14)
    {
        if (Main.dedServ || alpha <= 0.01f || thick < 2f) return;
        Vector2 d = b - a;
        float dist = d.Length();
        float sz = SnapEven(thick);
        int steps = dist < 2f ? 1 : Math.Clamp((int)MathF.Ceiling(dist / MathF.Max(4f, sz * 0.65f)), 1, maxSteps);
        // Pass 1: Bold dark silhouette outline
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            BoxWorld(sb, screenPos, a.X + d.X * t, a.Y + d.Y * t, sz + 4f, sz + 4f, Ink * alpha);
        }
        // Pass 2: Dark + Mid 3-value fill
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float px = a.X + d.X * t;
            float py = a.Y + d.Y * t;
            BoxWorld(sb, screenPos, px, py, sz, sz, dark * alpha);
            if (sz >= 6f)
                BoxWorld(sb, screenPos, px - 1f, py - 1f, sz - 2f, sz - 2f, mid * alpha);
            if (sz >= 6f && i % 2 == 0)
                BoxWorld(sb, screenPos, px - 1f, py - 2f, MathF.Max(2f, sz - 4f), 2f, rim * alpha);
        }
    }

    internal static void SteppedRing(
        SpriteBatch sb, Vector2 screenPos, Vector2 center, float radius, float thickness,
        Color color, int segments, float startAngle = 0f, float arcSpan = MathHelper.TwoPi)
    {
        if (Main.dedServ || radius < 4f || color.A == 0 || segments < 4) return;
        float sz = SnapEven(thickness);
        for (int i = 0; i <= segments; i++)
        {
            float a = startAngle + arcSpan * (i / (float)segments);
            BoxWorld(sb, screenPos, center.X + MathF.Cos(a) * radius, center.Y + MathF.Sin(a) * radius, sz, sz, color);
        }
    }

    internal static void DrawTelegraphLane(
        SpriteBatch sb, Vector2 screenPos, Vector2 from, Vector2 to, float halfWidth, float progress, bool dangerLock)
    {
        if (Main.dedServ || !BattleEffects.Options.ShowBossCues) return;
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 8f) return;
        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);
        float p = Clamp01(progress);
        float flash = BattleEffects.Flash;
        Color edge = dangerLock ? WarnRed : Color.Lerp(CauterizeGold, SporeHot, p);
        Color fill = dangerLock ? WarnRed * (0.20f * flash) : SporeHot * ((0.10f + 0.12f * p) * flash);

        // Soft center fill bar + crisp 2px bounding rails (readable even at ReduceFlashes)
        BattleEffects.Line(from, to, fill, halfWidth * 2f);
        BattleEffects.Line(from + perp * halfWidth, to + perp * halfWidth, edge * 0.90f, dangerLock ? 4f : 2f);
        BattleEffects.Line(from - perp * halfWidth, to - perp * halfWidth, edge * 0.90f, dangerLock ? 4f : 2f);

        // Stepped chevron progress arrows racing down the corridor
        int chevrons = Math.Clamp((int)(len / 90f), 2, 5);
        for (int i = 0; i < chevrons; i++)
        {
            float t = (i + p) / chevrons;
            if (t > 1f) t -= 1f;
            Vector2 tip = Vector2.Lerp(from, to, t);
            Vector2 wingA = tip - dir * 12f + perp * MathF.Min(16f, halfWidth * 0.72f);
            Vector2 wingB = tip - dir * 12f - perp * MathF.Min(16f, halfWidth * 0.72f);
            BattleEffects.Line(tip, wingA, (dangerLock ? CoreWhite : edge) * 0.85f, 2f);
            BattleEffects.Line(tip, wingB, (dangerLock ? CoreWhite : edge) * 0.85f, 2f);
        }
    }

    internal static void DrawSynapseTether(
        SpriteBatch sb, Vector2 screenPos, Vector2 from, Vector2 to, Color outer, Color core, float pulseT, bool siphoning)
    {
        if (Main.dedServ) return;
        float flash = BattleEffects.Flash;
        float thick = siphoning ? 6f : 4f;
        BattleEffects.Line(from, to, Ink * 0.85f, thick + 4f);
        BattleEffects.Line(from, to, outer * (0.72f + 0.28f * flash), thick);
        BattleEffects.Line(from, to, core * (0.80f * flash), 2f);

        // Traveling synaptic energy pulses along the tether
        int nodes = siphoning ? 4 : 2;
        for (int i = 0; i < nodes; i++)
        {
            float t = (pulseT + i / (float)nodes) % 1f;
            if (t < 0f) t += 1f;
            Vector2 pt = Vector2.Lerp(from, to, t);
            float sz = siphoning ? 8f : 6f;
            BoxWorld(sb, screenPos, pt.X, pt.Y, sz + 4f, sz + 4f, Ink);
            BoxWorld(sb, screenPos, pt.X, pt.Y, sz, sz, siphoning ? AcidHot : core);
        }
    }

    // =========================================================================
    // 1. Interactive Brood Incubator Renderer (2x2 Coarse Pixel Art)
    // =========================================================================

    internal static void DrawIncubator(
        SpriteBatch sb, Vector2 screenPos, NPC npc, Color lightColor,
        float incubation01, int role, bool siphoned, int cauterizeFlash, Vector2? tetherTo)
    {
        if (Main.dedServ) return;
        float time = Main.GameUpdateCount * 0.08f + npc.whoAmI * 1.7f;
        float inc = Clamp01(incubation01);
        float flash = BattleEffects.Flash;
        float throbRate = 1f + inc * 2.4f + (siphoned ? 1.8f : 0f);
        float throb = MathF.Sin(time * throbRate);
        float swell = 1f + inc * 0.16f + throb * (0.04f + inc * 0.04f);

        Vector2 c = new(Snap2(npc.Center.X), Snap2(npc.Center.Y));
        Vector2 basePt = new(c.X, Snap2(npc.Bottom.Y));

        // Tether beam back to Boss (if BossNode / SiphonNode)
        if (tetherTo.HasValue)
        {
            float pulse = (Main.GameUpdateCount * (siphoned ? 0.036f : 0.018f)) % 1f;
            DrawSynapseTether(sb, screenPos, c, tetherTo.Value,
                siphoned ? CauterizeGold : SporeHot,
                siphoned ? AcidHot : CoreWhite,
                pulse, siphoned);
        }

        Color cDark = LitTint(ChitinDark, lightColor, 0.45f);
        Color cMid = LitTint(ChitinMid, lightColor, 0.50f);
        Color cLight = LitTint(ChitinLight, lightColor, 0.56f);
        Color bShadow = LitTint(BoneShadow, lightColor, 0.52f);
        Color bMid = LitTint(BoneMid, lightColor, 0.58f);
        Color bBright = LitTint(BoneBright, lightColor, 0.65f);

        // Chitinous anchor roots gripping the cavern rock beneath/around the sac
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 rootMid = basePt + new Vector2(side * 16f, -10f);
            Vector2 rootTip = basePt + new Vector2(side * 28f, 4f);
            SteppedLimb(sb, screenPos, c + new Vector2(side * 10f, 8f), rootMid, 6f, cDark, cMid, cLight, 1f, 6);
            SteppedLimb(sb, screenPos, rootMid, rootTip, 4f, cDark, cMid, bMid, 1f, 6);
        }

        // Outer chitin pedestal cradle
        OutlinedCluster(sb, screenPos, basePt.X, basePt.Y - 6f, 44f, 12f, cDark, cMid, cLight);

        // Translucent pulsing brood sac body (swells as incubation rises toward hatch!)
        float sacW = SnapEven(34f * swell);
        float sacH = SnapEven(42f * swell);
        Color sacDark = siphoned ? Color.Lerp(FleshDark, AcidDark, 0.45f) : Color.Lerp(FleshDark, SporeHot, inc * 0.45f);
        Color sacMid = siphoned ? AcidMid : Color.Lerp(FleshMid, SporeHot, inc * 0.72f);
        Color sacHi = siphoned ? AcidHot : Color.Lerp(SporeHot, AcidHot, inc * 0.82f);
        if (cauterizeFlash > 0)
        {
            sacMid = CauterizeGold;
            sacHi = CauterizeCore;
        }

        OutlinedCluster(sb, screenPos, c.X, c.Y - 2f, sacW, sacH, sacDark, sacMid, sacHi);

        // Internal growing brood embryo silhouette inside sac (grows sharper near 100% hatch)
        float embH = SnapEven(10f + inc * 14f);
        float embW = SnapEven(10f + inc * 8f);
        BoxWorld(sb, screenPos, c.X, c.Y + 2f, embW + 4f, embH + 4f, Abyss * 0.85f);
        BoxWorld(sb, screenPos, c.X, c.Y + 2f, embW, embH, (inc > 0.75f ? AcidHot : AcidMid) * (0.75f + 0.25f * throb));
        BoxWorld(sb, screenPos, c.X - 2f, c.Y - 2f, 4f, 4f, CoreWhite * flash);

        // Ribbed bone calyx jaws clasping the left/right of the brood sac
        for (int side = -1; side <= 1; side += 2)
        {
            float jawSpread = 15f + inc * 5f + (siphoned ? 3f : 0f);
            Vector2 jawBase = basePt + new Vector2(side * 12f, -12f);
            Vector2 jawTip = c + new Vector2(side * jawSpread, -18f - inc * 4f);
            SteppedLimb(sb, screenPos, jawBase, jawTip, 6f, bShadow, bMid, bBright, 1f, 7);
        }

        // Top bio-vent chimney crest
        OutlinedCluster(sb, screenPos, c.X, c.Y - sacH * 0.5f - 4f, 16f, 8f, cDark, cMid, bMid);
        if (inc > 0.68f || siphoned)
        {
            Color ventGlow = siphoned ? AcidHot : (inc > 0.85f ? WarnRed : AcidMid);
            BoxWorld(sb, screenPos, c.X, c.Y - sacH * 0.5f - 6f, 8f, 4f, ventGlow * (0.7f + 0.3f * throb));
        }

        // Readable world-space Incubation Arc Ring + HP Strip
        float ringR = 32f + (siphoned ? 5f : 0f);
        Color ringCol = siphoned ? CauterizeGold : (inc >= 0.78f ? WarnRed : AcidHot);
        SteppedRing(sb, screenPos, c, ringR, 2f, Ink * 0.7f, 18);
        if (inc > 0.02f)
            SteppedRing(sb, screenPos, c, ringR, 4f, ringCol, Math.Max(4, (int)(18 * inc)), -MathHelper.PiOver2, MathHelper.TwoPi * inc);

        // High-contrast Counterplay Target Reticle when Boss is siphoning this Incubator!
        if (siphoned)
        {
            float lockR = 44f + MathF.Sin(Main.GameUpdateCount * 0.22f) * 4f;
            BattleEffects.Sight(c, lockR, CauterizeGold, Main.GameUpdateCount * 0.04f);
            BattleEffects.Ring(c, lockR + 6f, AcidHot * (0.65f * flash), 2f, 16);
        }
        else if (role == 0 && inc >= 0.80f)
        {
            // Imminent hatch warning brackets
            BattleEffects.Sight(c, 38f, WarnRed, Main.GameUpdateCount * 0.06f);
        }
    }

    // =========================================================================
    // 2. Original Underground Hive Boss: Broodheart Matriarch Silhouette
    // =========================================================================

    internal static void DrawMatriarch(
        SpriteBatch sb, Vector2 screenPos, NPC npc, Color lightColor,
        int step, int tick, int phase, int move, bool exposed, int exposedTicks,
        float introProgress, float deathProgress, Vector2 aimPoint, Vector2 launchPoint, int windup)
    {
        if (Main.dedServ) return;

        float time = Main.GameUpdateCount * 0.075f;
        float flash = BattleEffects.Flash;
        bool reduced = BattleEffects.Reduced;
        int dir = npc.direction == 0 ? 1 : npc.direction;

        // Intro emergence clipping & tremor offsets
        float emerge = step == BroodheartMatriarch.StepIntro ? Clamp01(introProgress) : 1f;
        float death = step == BroodheartMatriarch.StepDying ? Clamp01(deathProgress) : 0f;

        float tremorX = 0f, tremorY = 0f;
        if (step == BroodheartMatriarch.StepIntro && emerge < 0.85f)
            tremorX = MathF.Sin(tick * 1.4f) * (reduced ? 1.5f : 3.5f);
        else if (step == BroodheartMatriarch.StepDying)
        {
            float amp = (reduced ? 2.5f : 6.5f) * (0.4f + 0.6f * death);
            tremorX = MathF.Sin(tick * 1.9f) * amp;
            tremorY = MathF.Cos(tick * 2.3f) * (amp * 0.6f);
        }
        else if (step == BroodheartMatriarch.StepTelegraph)
            tremorX = MathF.Sin(tick * 1.1f) * 2f;

        float sinkOffset = (1f - Smooth(Clamp01((emerge - 0.25f) / 0.65f))) * 74f;
        float breath = MathF.Sin(time * (phase >= 2 ? 1.8f : 1.15f)) * 4f;
        Vector2 c = new(Snap2(npc.Center.X + tremorX), Snap2(npc.Center.Y + tremorY + breath + sinkOffset));

        // ---------------------------------------------------------------------
        // Staged Intro Subterranean Fissure & Rising Bio-Plume
        // ---------------------------------------------------------------------
        if (step == BroodheartMatriarch.StepIntro)
        {
            if (BroodheartSystem.Instance.NearestPlayer(npc.Center) is Player player)
                dir = player.Center.X < npc.Center.X ? -1 : 1;
            Vector2 pit = new(Snap2(npc.Center.X), Snap2(npc.Bottom.Y + 8f));
            float crackT = Smooth(Clamp01(emerge * 1.45f));
            float pitW = SnapEven(MathHelper.Lerp(32f, 188f, crackT));
            RectWorld(sb, screenPos, pit.X - pitW * 0.5f - 2f, pit.Y - 4f, pitW + 4f, 14f, Ink * 0.92f);
            RectWorld(sb, screenPos, pit.X - pitW * 0.5f, pit.Y - 2f, pitW, 10f, Abyss);
            RectWorld(sb, screenPos, pit.X - pitW * 0.36f, pit.Y, SnapEven(pitW * 0.72f), 4f, SporeHot * (0.75f + 0.25f * flash));
            RectWorld(sb, screenPos, pit.X - pitW * 0.20f, pit.Y, SnapEven(pitW * 0.40f), 2f, AcidHot * flash);

            if (emerge < 0.28f)
            {
                // Beat 1: Subterranean seismic build-up before crown erupts
                float ringR = 26f + (emerge / 0.28f) * 62f;
                SteppedRing(sb, screenPos, pit, ringR, 4f, SporeHot * 0.8f, 20);
                return;
            }
        }

        // ---------------------------------------------------------------------
        // Pre-Body Combat Telegraphs (drawn cleanly underneath boss body)
        // ---------------------------------------------------------------------
        if (step == BroodheartMatriarch.StepTelegraph && windup > 0)
        {
            float frac = Clamp01(tick / (float)windup);
            bool locked = frac >= 0.72f;
            if (move == 2) // Burrow-Lunge lane
            {
                Vector2 dirLunge = (aimPoint - launchPoint).SafeNormalize(Vector2.UnitX * dir);
                Vector2 end = launchPoint + dirLunge * 440f;
                DrawTelegraphLane(sb, screenPos, launchPoint, end, 44f, frac, locked);
                BattleEffects.Sight(aimPoint, 24f + (1f - frac) * 20f, locked ? WarnRed : CauterizeGold, frac * 3f);
            }
            else if (move == 1) // Bio-Tether Cross-Lash lanes
            {
                Vector2 aimDir = (aimPoint - c).SafeNormalize(Vector2.UnitX * dir);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 laneDir = aimDir.RotatedBy(s * 0.34f);
                    DrawTelegraphLane(sb, screenPos, c + laneDir * 44f, c + laneDir * 420f, 18f, frac, locked);
                }
            }
            else if (move == 0) // Spore Barrage charge ring
            {
                float r = 92f - frac * 34f;
                SteppedRing(sb, screenPos, c, r, 4f, locked ? AcidHot : SporeHot, 24);
                BattleEffects.Sight(c, 52f, AcidHot, frac * 2.2f);
            }
        }
        else if (step == BroodheartMatriarch.StepSiphon)
        {
            // Synaptic Overgrowth charge halo around boss
            float pulse = 0.5f + 0.5f * MathF.Sin(tick * 0.28f);
            float frac = Clamp01(tick / 240f);
            SteppedRing(sb, screenPos, c, 84f + pulse * 8f, 4f, CauterizeGold * 0.85f, 24);
            SteppedRing(sb, screenPos, c, 74f, 4f, AcidHot, Math.Max(6, (int)(24 * frac)), -MathHelper.PiOver2, MathHelper.TwoPi * frac);
        }

        // Exposed Stagger Punish Aura
        if (exposed)
        {
            float expFrac = Clamp01(exposedTicks / 300f);
            SteppedRing(sb, screenPos, c, 88f, 4f, AcidHot * 0.90f, Math.Max(6, (int)(24 * expFrac)), -MathHelper.PiOver2, MathHelper.TwoPi * expFrac);
        }

        // Phase Transition Roar Ring
        if (step == BroodheartMatriarch.StepTransition)
        {
            float t = Clamp01(tick / 45f);
            SteppedRing(sb, screenPos, c, 46f + t * 140f, 4f, Color.Lerp(SporeHot, AcidHot, t) * (1f - t), 26);
        }

        // Draw the same painted anatomy throughout emergence, strikes and collapse.
        float alpha = step == BroodheartMatriarch.StepDying ? Clamp01(1f - MathF.Pow(death, 2.4f)) : 1f;
        float wind = step == BroodheartMatriarch.StepTelegraph ? Clamp01(tick / (float)Math.Max(1, windup)) : 0f;
        float pulseStrength = .22f + .12f * MathF.Sin(time * (phase >= 2 ? 2.8f : 1.6f));
        Color tint = Color.Lerp(lightColor, Color.White, .62f);
        Color vein = exposed ? CauterizeGold : step == BroodheartMatriarch.StepSiphon ? AcidHot : SporeHot;
        float power = exposed || step == BroodheartMatriarch.StepSiphon ? .92f : MathF.Max(pulseStrength, wind);
        if (step == BroodheartMatriarch.StepIntro) alpha *= Smooth(Clamp01((emerge - .28f) * 5f));
        float? horizon = step == BroodheartMatriarch.StepIntro && emerge < .88f
            ? Snap2(npc.Bottom.Y + 8f) - screenPos.Y + 36f * Smooth(Clamp01((emerge - .68f) * 5f))
            : null;
        EncounterSprites.Draw(sb, npc, c - screenPos, dir, tint, alpha, MathF.Max(power, death), vein, pitY: horizon);

        // ---------------------------------------------------------------------
        // Layer 5: Death Collapse Core Overload Rings
        // ---------------------------------------------------------------------
        if (step == BroodheartMatriarch.StepDying)
        {
            float pulse = MathF.Abs(MathF.Sin(tick * 0.24f));
            float r = 22f + death * 98f;
            SteppedRing(sb, screenPos, c, r, 4f, Color.Lerp(SporeHot, AcidHot, death) * (0.65f + 0.35f * pulse), 24);
            BoxWorld(sb, screenPos, c.X, c.Y, SnapEven(16f + death * 36f), SnapEven(16f + death * 36f),
                CoreWhite * (death * 0.85f * flash));
        }
    }

    // =========================================================================
    // 3. Attractive New Functional Drop Icon: Broodheart Symbiote Gland
    // =========================================================================

    internal static void DrawGlandIcon(SpriteBatch sb, Vector2 center, Color tint, float scale)
    {
        if (Main.dedServ) return;
        Texture2D px = TextureAssets.MagicPixel?.Value;
        if (px == null) return;
        float s = MathF.Max(0.55f, scale);
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GameUpdateCount * 0.12f);

        void UiBox(float ox, float oy, float w, float h, Color c)
        {
            float sw = MathF.Max(2f, MathF.Round(w * s * 0.5f) * 2f);
            float sh = MathF.Max(2f, MathF.Round(h * s * 0.5f) * 2f);
            Color m = new(
                (byte)((c.R * tint.R) / 255),
                (byte)((c.G * tint.G) / 255),
                (byte)((c.B * tint.B) / 255),
                (byte)((c.A * tint.A) / 255));
            sb.Draw(px, center + new Vector2(ox * s, oy * s), new Rectangle(0, 0, 1, 1),
                m, 0f, new Vector2(0.5f, 0.5f), new Vector2(sw, sh), SpriteEffects.None, 0f);
        }

        // Bold dark silhouette outline
        UiBox(0f, 0f, 26f, 28f, Ink);
        UiBox(0f, -12f, 18f, 8f, Ink);
        UiBox(-12f, 4f, 8f, 14f, Ink);
        UiBox(12f, 4f, 8f, 14f, Ink);

        // 3-value purple chitin shell
        UiBox(0f, 0f, 22f, 24f, ChitinDark);
        UiBox(-1f, -2f, 18f, 18f, ChitinMid);
        UiBox(-2f, -8f, 12f, 4f, ChitinLight);

        // Twin curved ivory bone clasp horns framing the symbiote heart
        UiBox(-10f, 2f, 6f, 12f, BoneMid);
        UiBox(-10f, -4f, 4f, 6f, BoneBright);
        UiBox(10f, 2f, 6f, 12f, BoneMid);
        UiBox(10f, -4f, 4f, 6f, BoneBright);

        // Pulsing chartreuse-acid & magenta symbiote heart core
        UiBox(0f, 2f, 12f, 14f, FleshMid);
        UiBox(0f, 2f, 8f, 10f, Color.Lerp(AcidMid, AcidHot, pulse));
        UiBox(0f, 0f, 4f, 4f, CoreWhite);
        // Crown neural node
        UiBox(0f, -12f, 6f, 4f, AcidHot);
    }
}
