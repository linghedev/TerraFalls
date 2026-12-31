using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Pure 2x2 pixel-snapped runtime graphics for Module Velvet.
/// Never calls SpriteBatch.Begin/End; zero per-frame heap allocations;
/// strictly honors BattleEffects.Reduced, BattleEffects.Flash, and ShowBattleSky.
/// </summary>
internal static class VelvetArt
{
    private static Texture2D Pixel => TextureAssets.MagicPixel.Value;

    // =========================================================================
    // Low-Level 2x2 Pixel Primitives (World Space via EntitySpriteDraw or Active SB)
    // =========================================================================
    internal static void WorldBox(SpriteBatch sb, Vector2 worldCenter, float w, float h, Color color, float rot = 0f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float sw = MathF.Max(2f, VelvetConst.Snap2(w + 1f));
        float sh = MathF.Max(2f, VelvetConst.Snap2(h + 1f));
        Vector2 pos = VelvetConst.Snap2(worldCenter) - Main.screenPosition;
        sb.Draw(Pixel, pos, new Rectangle(0, 0, 1, 1), color, rot, new Vector2(0.5f, 0.5f), new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    internal static void WorldOutlinedBox(SpriteBatch sb, Vector2 worldCenter, float w, float h, Color fill, Color outline, float rot = 0f)
    {
        WorldBox(sb, worldCenter, w + 4f, h + 4f, outline, rot);
        WorldBox(sb, worldCenter, w, h, fill, rot);
    }

    internal static void WorldLine(SpriteBatch sb, Vector2 a, Vector2 b, float thick, Color color)
    {
        if (thick <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        Vector2 p = VelvetConst.Snap2(a);
        Vector2 q = VelvetConst.Snap2(b);
        Vector2 d = q - p;
        float len = d.Length();
        if (len < 1f) return;
        float t = MathF.Max(2f, VelvetConst.Snap2(thick + 1f));
        sb.Draw(Pixel, p - Main.screenPosition, new Rectangle(0, 0, 1, 1), color, d.ToRotation(),
            new Vector2(0f, 0.5f), new Vector2(len, t), SpriteEffects.None, 0f);
    }

    internal static void EntityBox(Vector2 worldCenter, float w, float h, Color color, float rot = 0f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float sw = MathF.Max(2f, VelvetConst.Snap2(w + 1f));
        float sh = MathF.Max(2f, VelvetConst.Snap2(h + 1f));
        Vector2 pos = VelvetConst.Snap2(worldCenter) - Main.screenPosition;
        Main.EntitySpriteDraw(Pixel, pos, new Rectangle(0, 0, 1, 1), color, rot, new Vector2(0.5f, 0.5f), new Vector2(sw, sh), SpriteEffects.None);
    }

    internal static void EntityLine(Vector2 a, Vector2 b, float thick, Color color)
    {
        if (thick <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        Vector2 p = VelvetConst.Snap2(a);
        Vector2 q = VelvetConst.Snap2(b);
        Vector2 d = q - p;
        float len = d.Length();
        if (len < 1f) return;
        float t = MathF.Max(2f, VelvetConst.Snap2(thick + 1f));
        Main.EntitySpriteDraw(Pixel, p - Main.screenPosition, new Rectangle(0, 0, 1, 1), color, d.ToRotation(),
            new Vector2(0f, 0.5f), new Vector2(len, t), SpriteEffects.None);
    }

    internal static void ScreenBox(SpriteBatch sb, float x, float y, float w, float h, Color color, float step = 2f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        int sx = (int)(MathF.Floor(x / step) * step);
        int sy = (int)(MathF.Floor(y / step) * step);
        int sw = Math.Max((int)step, (int)(MathF.Floor((w + step * 0.5f) / step) * step));
        int sh = Math.Max((int)step, (int)(MathF.Floor((h + step * 0.5f) / step) * step));
        sb.Draw(Pixel, new Rectangle(sx, sy, sw, sh), color);
    }

    internal static void ScreenLine(SpriteBatch sb, Vector2 a, Vector2 b, float thick, Color color)
    {
        if (thick <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 1f) return;
        float t = MathF.Max(2f, VelvetConst.Snap2(thick + 1f));
        sb.Draw(Pixel, VelvetConst.Snap2(a), new Rectangle(0, 0, 1, 1), color, d.ToRotation(),
            new Vector2(0f, 0.5f), new Vector2(len, t), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // Faceless Cantor of the Velvet Nave (Boss Avatar)
    // =========================================================================
    internal static void DrawCantor(
        SpriteBatch sb, NPC actor, Vector2 screenPos, Color light,
        Vector2 center,
        int dir,
        VelvetCantorPose pose,
        float windup,
        float age,
        bool aegisActive,
        bool staggered,
        Vector2[] oldPos,
        Vector2 aimStart,
        Vector2 aimEnd,
        bool showTraceSightline)
    {
        float flash = BattleEffects.Flash;
        // 1. High-contrast Executioner Trace sightline telegraph before dash!
        if (showTraceSightline && aimStart != aimEnd)
        {
            float locked = windup > 0.65f ? 1f : 0f;
            Color wireCol = Color.Lerp(VelvetPalette.VelvetBright, VelvetPalette.RoseHot, locked * 0.8f);
            WorldLine(sb, aimStart, aimEnd, 6f + locked * 4f, VelvetPalette.InkDark * 0.65f);
            WorldLine(sb, aimStart, aimEnd, 2f + locked * 2f, wireCol * (0.55f + 0.45f * windup));
            if (locked > 0f)
                WorldLine(sb, aimStart, aimEnd, 2f, VelvetPalette.IvoryBright * (.65f * flash));
            // Endpoint diamond lock reticle
            float retR = MathHelper.Lerp(26f, 10f, windup);
            DrawWorldDiamond(sb, aimEnd, retR, wireCol * 0.92f, 2f);
        }

        // 2. Visual pulse-toll contracting metronome ring around the Cantor
        if (pose == VelvetCantorPose.Toll && windup > 0.02f)
        {
            float r = MathHelper.Lerp(118f, 34f, windup);
            DrawWorldRing(sb, center, r, VelvetPalette.InkDark * 0.82f, 6f, 20);
            DrawWorldRing(sb, center, r, Color.Lerp(VelvetPalette.VelvetBright, VelvetPalette.SafeGold, windup) * 0.92f, 2f, 20);
        }

        // 3. Crisp silhouette dash afterimages
        if (pose == VelvetCantorPose.Dash && oldPos != null)
        {
            for (int i = oldPos.Length - 1; i >= 1; i -= 2)
            {
                if (oldPos[i] == Vector2.Zero) continue;
                Vector2 ghost = oldPos[i] + new Vector2(32f, 52f);
                float a = (1f - i / (float)oldPos.Length) * 0.42f * flash;
                EncounterSprites.Draw(sb, actor, ghost - screenPos, dir,
                    VelvetPalette.VelvetBright, a, echo: true);
            }
        }

        float bob = pose == VelvetCantorPose.Dash ? 0f : MathF.Sin(age * .065f) * 4f;
        Vector2 origin = center + new Vector2(0f, bob);
        Color cloth = Color.Lerp(light, Color.White, .73f);
        float charge = pose switch
        {
            VelvetCantorPose.Dash => .82f,
            VelvetCantorPose.Toll or VelvetCantorPose.Windup => .30f + .66f * windup,
            VelvetCantorPose.Transition => .48f,
            _ => .12f + .06f * MathF.Sin(age * .075f)
        };
        EncounterSprites.Draw(sb, actor, origin - screenPos, dir, cloth, charge: charge,
            flare: staggered ? VelvetPalette.SafeGold : VelvetPalette.RoseHot);

        // 4. Phase IV Harmonic Aegis barrier (signals seals must be broken by Allied Silencer Lance)
        if (aegisActive)
        {
            float r = 68f + MathF.Sin(age * 0.08f) * 3f;
            DrawWorldRing(sb, origin, r, VelvetPalette.InkDark * 0.8f, 6f, 18);
            DrawWorldRing(sb, origin, r, VelvetPalette.RoseHot * (0.72f * flash + 0.2f), 2f, 18);
        }

        // 5. Stagger vulnerability brackets
        if (staggered)
        {
            float pulse = 0.65f + 0.35f * MathF.Sin(age * 0.25f);
            DrawWorldDiamond(sb, origin, 56f, VelvetPalette.SafeGold * pulse, 4f);
        }
    }

    // =========================================================================
    // Phase II Resonator Core & Phase IV Harmonic Shackle
    // =========================================================================
    internal static void DrawResonatorCore(SpriteBatch sb, Vector2 center, float hpRatio, float surgeRatio, float age, Vector2? bossPos)
    {
        if (bossPos.HasValue)
        {
            WorldLine(sb, center, bossPos.Value, 6f, VelvetPalette.InkDark * 0.55f);
            WorldLine(sb, center, bossPos.Value, 2f, Color.Lerp(VelvetPalette.VelvetBright, VelvetPalette.RoseHot, surgeRatio) * 0.8f);
        }

        // Fluted organ resonator silhouette
        WorldOutlinedBox(sb, center, 28f, 68f, VelvetPalette.BrassDark, VelvetPalette.InkDark);
        WorldBox(sb, center, 18f, 58f, VelvetPalette.BrassMid);
        WorldBox(sb, center + new Vector2(-4f, 0f), 6f, 52f, VelvetPalette.BrassLight);
        // Pulsing magenta crystal core inside pipe mouth
        float glow = 12f + surgeRatio * 14f;
        WorldOutlinedBox(sb, center, glow, 24f, Color.Lerp(VelvetPalette.VelvetBright, VelvetPalette.RoseHot, surgeRatio), VelvetPalette.InkDark);
        WorldBox(sb, center, MathF.Max(4f, glow * 0.45f), 14f, VelvetPalette.IvoryBright);

        // Surge charge ring around resonator
        if (surgeRatio > 0.05f)
            DrawWorldRing(sb, center, 36f + (1f - surgeRatio) * 28f, VelvetPalette.RoseHot * 0.85f, 2f, 16);

        // Crisp 2x2 micro HP bar overhead
        DrawWorldMiniBar(sb, center - Vector2.UnitY * 50f, 44f, hpRatio, VelvetPalette.SafeMint);
    }

    internal static void DrawShacklePrism(SpriteBatch sb, Vector2 center, float hpRatio, float age, Vector2 beaconPos)
    {
        WorldLine(sb, center, beaconPos, 4f, VelvetPalette.InkDark * 0.65f);
        WorldLine(sb, center, beaconPos, 2f, VelvetPalette.RoseHot * 0.8f);

        float rot = age * 0.06f;
        WorldOutlinedBox(sb, center, 24f, 24f, VelvetPalette.VelvetMid, VelvetPalette.InkDark, rot);
        WorldOutlinedBox(sb, center, 14f, 14f, VelvetPalette.RoseHot, VelvetPalette.InkDark, -rot);
        WorldBox(sb, center, 6f, 6f, VelvetPalette.SafeGold, rot);
        DrawWorldMiniBar(sb, center - Vector2.UnitY * 30f, 34f, hpRatio, VelvetPalette.SafeGold);
    }

    // =========================================================================
    // Projectiles (EntitySpriteDraw — Zero Begin/End)
    // =========================================================================
    internal static void DrawExecutionerTrace(Vector2 a, Vector2 b, float ratio, bool snapped, bool sightBoost)
    {
        float flash = BattleEffects.Flash;
        if (!snapped)
        {
            // Razor windup thread with pulsing center node
            float w = 2f + ratio * 4f + (sightBoost ? 2f : 0f);
            EntityLine(a, b, w + 4f, VelvetPalette.InkDark * 0.82f);
            Color wire = Color.Lerp(VelvetPalette.VelvetBright, VelvetPalette.RoseHot, ratio);
            EntityLine(a, b, w, wire * (0.65f + 0.35f * ratio));
            Vector2 mid = Vector2.Lerp(a, b, 0.5f);
            EntityBox(mid, 14f * (1f - ratio) + 6f, 14f * (1f - ratio) + 6f, VelvetPalette.IvoryBright * 0.88f, MathHelper.PiOver4);
        }
        else
        {
            // Snap-cleave detonation corridor!
            float w = MathF.Max(2f, 22f * ratio);
            EntityLine(a, b, w + 6f, VelvetPalette.InkDark * (0.9f * ratio));
            EntityLine(a, b, w, VelvetPalette.RoseHot * (0.94f * ratio * (0.65f + 0.35f * flash)));
            EntityLine(a, b, MathF.Max(2f, w * 0.42f), VelvetPalette.IvoryBright * (ratio * flash));
        }
    }

    internal static void DrawPulseWaveRing(Vector2 origin, float radius, float gapAngle, float gapHalf, bool teaching, float fade, bool sightBoost)
    {
        if (fade <= 0.02f) return;
        float flash = BattleEffects.Flash;
        int segs = BattleEffects.Reduced ? 36 : 56;
        float step = MathHelper.TwoPi / segs;

        for (int i = 0; i < segs; i++)
        {
            float a0 = i * step;
            float a1 = (i + 1) * step;
            float mid = (a0 + a1) * 0.5f;
            Vector2 p0 = origin + a0.ToRotationVector2() * radius;
            Vector2 p1 = origin + a1.ToRotationVector2() * radius;

            bool safe = VelvetConst.IsInsideSafeGap(mid, gapAngle, gapHalf, dualOpposite: true);
            if (safe)
            {
                // Explicit luminous mint-gold SAFE GAP arc!
                float thick = sightBoost || teaching ? 6f : 4f;
                EntityLine(p0, p1, thick + 4f, VelvetPalette.InkDark * (0.68f * fade));
                EntityLine(p0, p1, thick, Color.Lerp(VelvetPalette.SafeMint, VelvetPalette.SafeGold, 0.4f) * (0.92f * fade));
            }
            else
            {
                // Danger sonic wave wall (high-contrast obsidian-outlined violet/rose)
                float thick = teaching ? 6f : 10f;
                Color body = teaching ? VelvetPalette.VelvetMid * 0.72f : VelvetPalette.RoseHot * (0.90f * (0.7f + 0.3f * flash));
                EntityLine(p0, p1, thick + 4f, VelvetPalette.InkDark * (0.92f * fade));
                EntityLine(p0, p1, thick, body * fade);
                EntityLine(p0, p1, 2f, VelvetPalette.VelvetBright * (0.85f * fade));
            }
        }

        // Crisp radial bracket caps framing both sides of both Safe Gaps so gaps read instantly at low VFX
        for (int g = 0; g < 2; g++)
        {
            float gc = gapAngle + g * MathHelper.Pi;
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = gc + side * gapHalf;
                Vector2 dir = edge.ToRotationVector2();
                EntityLine(origin + dir * (radius - 14f), origin + dir * (radius + 14f), 6f, VelvetPalette.InkDark * fade);
                EntityLine(origin + dir * (radius - 12f), origin + dir * (radius + 12f), 2f, VelvetPalette.SafeGold * fade);
            }
        }
    }

    internal static void DrawCollapsingOrganPipe(float x, float topY, float floorY, float windup, float fall, float fade)
    {
        float flash = BattleEffects.Flash;
        // Drop-lane vertical warning brackets
        if (fall < 0.95f)
        {
            float warnA = (0.22f + 0.42f * windup) * fade;
            EntityLine(new Vector2(x, topY), new Vector2(x, floorY), 46f, VelvetPalette.VelvetDark * (warnA * 0.45f));
            EntityLine(new Vector2(x - 24f, topY), new Vector2(x - 24f, floorY), 2f, VelvetPalette.RoseHot * warnA);
            EntityLine(new Vector2(x + 24f, topY), new Vector2(x + 24f, floorY), 2f, VelvetPalette.RoseHot * warnA);
            // Floor landing marker
            EntityBox(new Vector2(x, floorY - 4f), 54f, 6f, VelvetPalette.InkDark * warnA);
            EntityBox(new Vector2(x, floorY - 4f), 46f * windup, 2f, VelvetPalette.RoseHot * (0.85f * fade));
        }

        // Trembling brass & obsidian organ shaft slamming down
        float jitter = fall <= 0.01f ? MathF.Sin(windup * 44f) * (3f * windup) : 0f;
        float bottomY = MathHelper.Lerp(topY + 40f, floorY, fall * fall);
        Vector2 pipeCenter = new(x + jitter, bottomY - 110f);

        EntityBox(pipeCenter, 48f, 224f, VelvetPalette.InkDark * fade);
        EntityBox(pipeCenter, 40f, 216f, VelvetPalette.BrassDark * fade);
        EntityBox(pipeCenter + new Vector2(-6f, 0f), 14f, 210f, VelvetPalette.BrassMid * fade);
        EntityBox(pipeCenter + new Vector2(-10f, 0f), 4f, 204f, VelvetPalette.BrassLight * fade);
        // Gothic pipe mouth slit
        EntityBox(new Vector2(x + jitter, bottomY - 42f), 26f, 16f, VelvetPalette.InkDark * fade);
        EntityBox(new Vector2(x + jitter, bottomY - 42f), 18f, 8f, VelvetPalette.RoseHot * (fade * (0.7f + 0.3f * flash)));

        // Floor impact shock collar when slammed
        if (fall >= 0.98f)
        {
            float spread = (1f - fade) * 110f + 28f;
            EntityLine(new Vector2(x - spread, floorY - 6f), new Vector2(x + spread, floorY - 6f), 8f * fade, VelvetPalette.InkDark * fade);
            EntityLine(new Vector2(x - spread, floorY - 6f), new Vector2(x + spread, floorY - 6f), 4f * fade, VelvetPalette.VelvetBright * fade);
        }
    }

    internal static void DrawRealitySunder(Vector2 a, Vector2 b, float progress, bool active, int seed)
    {
        float flash = BattleEffects.Flash;
        if (!active)
        {
            // Stained-glass fracture seam preview
            float thick = 2f + progress * 4f;
            EntityLine(a, b, thick + 4f, VelvetPalette.InkDark * 0.8f);
            EntityLine(a, b, thick, Color.Lerp(VelvetPalette.VelvetBright, VelvetPalette.RoseHot, progress) * (0.55f + 0.45f * progress));
            // Ticking convergence diamond markers along the line
            for (int i = 1; i <= 3; i++)
            {
                Vector2 pt = Vector2.Lerp(a, b, i * 0.25f);
                float sz = MathHelper.Lerp(16f, 6f, progress);
                EntityBox(pt, sz, sz, VelvetPalette.BrassLight * 0.85f, MathHelper.PiOver4);
            }
            return;
        }

        // Sundered reality jagged stained-glass tear!
        int segs = BattleEffects.Reduced ? 8 : 14;
        Vector2 delta = b - a;
        Vector2 perp = delta.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
        Vector2 prev = a;
        float w = MathF.Max(2f, 24f * progress);
        for (int i = 1; i <= segs; i++)
        {
            float t = i / (float)segs;
            Vector2 next = Vector2.Lerp(a, b, t);
            if (i < segs)
                next += perp * VelvetConst.HashSigned(seed * 41 + i * 17) * (10f * progress);
            EntityLine(prev, next, w + 6f, VelvetPalette.InkDark * (0.95f * progress));
            EntityLine(prev, next, w, VelvetPalette.VelvetMid * (0.92f * progress));
            EntityLine(prev, next, MathF.Max(2f, w * 0.55f), VelvetPalette.RoseHot * (0.95f * progress * (0.65f + 0.35f * flash)));
            EntityLine(prev, next, MathF.Max(2f, w * 0.22f), VelvetPalette.IvoryBright * (progress * flash));
            prev = next;
        }
    }

    internal static void DrawRoseBeam(Vector2 top, Vector2 bot, float ratio, bool firing)
    {
        float flash = BattleEffects.Flash;
        if (!firing)
        {
            EntityLine(top, bot, 30f, VelvetPalette.VelvetDark * (0.18f + 0.22f * ratio));
            EntityLine(top, bot, 4f, VelvetPalette.InkDark * 0.8f);
            EntityLine(top, bot, 2f, Color.Lerp(VelvetPalette.VelvetBright, VelvetPalette.RoseHot, ratio) * (0.65f + 0.35f * ratio));
            EntityBox(new Vector2(bot.X, bot.Y - 12f), 40f * ratio + 8f, 6f, VelvetPalette.RoseHot * 0.9f);
            return;
        }

        float w = MathF.Max(4f, 34f * ratio);
        EntityLine(top, bot, w + 8f, VelvetPalette.InkDark * (0.92f * ratio));
        EntityLine(top, bot, w, VelvetPalette.VelvetMid * (0.92f * ratio));
        EntityLine(top, bot, w * 0.55f, VelvetPalette.RoseHot * (0.95f * ratio * (0.65f + 0.35f * flash)));
        EntityLine(top, bot, MathF.Max(2f, w * 0.25f), VelvetPalette.IvoryBright * (ratio * flash));
    }

    internal static void DrawHarmonicCrescent(Vector2 center, float rot, float fade)
    {
        Vector2 forward = rot.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);
        Vector2 a = center - forward * 10f - perp * 18f;
        Vector2 mid = center + forward * 10f;
        Vector2 b = center - forward * 10f + perp * 18f;

        EntityLine(a, mid, 10f, VelvetPalette.InkDark * fade);
        EntityLine(mid, b, 10f, VelvetPalette.InkDark * fade);
        EntityLine(a, mid, 6f, VelvetPalette.RoseHot * fade);
        EntityLine(mid, b, 6f, VelvetPalette.RoseHot * fade);
        EntityLine(a, mid, 2f, VelvetPalette.IvoryBright * fade);
        EntityLine(mid, b, 2f, VelvetPalette.IvoryBright * fade);
    }

    internal static void DrawAlliedLanceBeam(Vector2 from, Vector2 to, float fade, bool isGrand)
    {
        float flash = BattleEffects.Flash;
        float baseW = isGrand ? 46f : 22f;
        float w = MathF.Max(4f, baseW * fade);
        EntityLine(from, to, w + 8f, VelvetPalette.InkDark * (0.9f * fade));
        EntityLine(from, to, w, VelvetPalette.LanceGold * (0.95f * fade * (0.7f + 0.3f * flash)));
        EntityLine(from, to, MathF.Max(2f, w * 0.45f), VelvetPalette.LanceCore * (fade * flash));
    }

    internal static void DrawFriendlyRelicTrace(Vector2 a, Vector2 b, float ratio, bool snapped)
    {
        float flash = BattleEffects.Flash;
        if (!snapped)
        {
            EntityLine(a, b, 6f, VelvetPalette.InkDark * 0.72f);
            EntityLine(a, b, 2f, VelvetPalette.SafeGold * (0.65f + 0.35f * ratio));
            return;
        }
        float w = MathF.Max(2f, 14f * ratio);
        EntityLine(a, b, w + 4f, VelvetPalette.InkDark * (0.85f * ratio));
        EntityLine(a, b, w, VelvetPalette.VelvetBright * (0.92f * ratio));
        EntityLine(a, b, MathF.Max(2f, w * 0.45f), VelvetPalette.LanceCore * (ratio * flash));
    }

    internal static void DrawSilencerShard(Vector2 center, float rot, Vector2[] oldPos)
    {
        if (oldPos != null)
        {
            for (int i = oldPos.Length - 1; i >= 1; i--)
            {
                if (oldPos[i] == Vector2.Zero) continue;
                float f = 1f - i / (float)oldPos.Length;
                EntityBox(oldPos[i] + new Vector2(7f, 7f), 6f * f, 6f * f, VelvetPalette.LanceGold * (f * 0.55f), rot);
            }
        }
        EntityBox(center, 18f, 8f, VelvetPalette.InkDark, rot);
        EntityBox(center, 14f, 4f, VelvetPalette.LanceGold, rot);
        EntityBox(center, 8f, 2f, VelvetPalette.LanceCore, rot);
    }

    // =========================================================================
    // World-Space Tactical Overlay (InterfaceScaleType.Game — Zero Begin/End!)
    // =========================================================================
    internal static void DrawWorldOverlay(SpriteBatch sb, VelvetSystem sys)
    {
        if (!sys.Active || !sys.IsInLocalRenderRange()) return;
        float fade = sys.VisualFade;
        if (fade <= 0.01f) return;

        // 1. Visual Acoustic Stave Lines across the open arena (purely visual rhythm stage)
        float staveFade = VelvetConst.SmoothStep(10f, 150f, sys.TotalAge) * fade;
        if (staveFade > 0.02f)
        {
            float beatPulse = 0.5f + 0.5f * MathF.Sin((sys.TotalAge % VelvetConst.BeatPeriodTicks) / (float)VelvetConst.BeatPeriodTicks * MathHelper.TwoPi);
            float halfW = VelvetConst.ArenaHalfSpanX;
            Color lineCol = VelvetPalette.VelvetMid * (0.20f * staveFade + 0.08f * beatPulse * staveFade);
            for (int i = 0; i < 5; i++)
            {
                float y = sys.ArenaCenter.Y - 40f - i * 48f;
                WorldLine(sb, new Vector2(sys.ArenaCenter.X - halfW, y), new Vector2(sys.ArenaCenter.X + halfW, y), 2f, lineCol);
            }
        }

        // 2. Virtual Organ Pipe Architecture (non-destructive background columns)
        for (int i = 0; i < sys.OrganPipes.Length; i++)
        {
            ref readonly var pipe = ref sys.OrganPipes[i];
            if (pipe.State == VelvetOrganState.Hidden) continue;
            DrawBackdropOrganColumn(sb, sys.ArenaCenter + new Vector2(pipe.OffsetX, 0f), pipe.Height, pipe.State, pipe.CollapseProgress, fade);
        }

        // 3. Phase II Acoustic Refuge Alcoves (clear safe-haven arches!)
        if (sys.Phase is VelvetPhase.Phase2 or VelvetPhase.ToPhase3)
        {
            DrawAcousticAlcove(sb, sys.LeftAlcove, sys.TotalAge, fade);
            DrawAcousticAlcove(sb, sys.RightAlcove, sys.TotalAge, fade);
        }

        // 4. Sky-Off Fallback Living Rose Canopy (guarantees 100% visual readability even when ShowBattleSky == false)
        if (!BattleEffects.Options.ShowBattleSky && sys.RoseBloom > 0.08f)
        {
            Vector2 canopy = sys.ArenaCenter - Vector2.UnitY * 470f;
            float r = 90f * sys.RoseBloom;
            DrawWorldRing(sb, canopy, r, VelvetPalette.InkDark * (0.85f * fade), 6f, 20);
            DrawWorldRing(sb, canopy, r, VelvetPalette.RoseHot * (0.82f * fade), 2f, 20);
            DrawWorldDiamond(sb, canopy, r * 0.55f, VelvetPalette.BrassLight * (0.85f * fade), 2f);
        }

        // 5. Phase IV Allied Silencer Lance Vanguard & Active Silencer Beacon
        if (sys.LanceArrived && sys.Phase is VelvetPhase.ToPhase4 or VelvetPhase.Phase4 or VelvetPhase.Won)
        {
            DrawSilencerLanceCraft(sb, sys.LancePos, sys.TotalAge, sys.GrandStrikeFired, fade);
            if (sys.BeaconActive)
            {
                // Stabilizing white-gold tether from Silencer Lance down to Beacon
                WorldLine(sb, sys.LancePos + Vector2.UnitY * 18f, sys.BeaconPos, 6f, VelvetPalette.InkDark * 0.5f);
                WorldLine(sb, sys.LancePos + Vector2.UnitY * 18f, sys.BeaconPos, 2f, VelvetPalette.LanceGold * 0.78f);
                DrawSilencerBeacon(sb, sys.BeaconPos, sys.BeaconCharge / 100f, sys.TotalAge, fade);
            }
        }
    }

    private static void DrawBackdropOrganColumn(SpriteBatch sb, Vector2 basePos, float height, VelvetOrganState state, float collapse, float fade)
    {
        float alpha = (state == VelvetOrganState.Ruined ? 0.36f : 0.55f) * fade;
        float h = height * (state == VelvetOrganState.Ruined ? 0.38f : 1f - collapse * 0.62f);
        Vector2 colCenter = basePos - Vector2.UnitY * (h * 0.5f);

        // 3 clustered cathedral organ tubes
        for (int t = -1; t <= 1; t++)
        {
            float th = h * (t == 0 ? 1f : 0.82f);
            Vector2 tc = new(basePos.X + t * 14f, basePos.Y - th * 0.5f);
            WorldBox(sb, tc, 14f, th + 4f, VelvetPalette.InkDark * alpha);
            WorldBox(sb, tc, 10f, th, (t == 0 ? VelvetPalette.BrassMid : VelvetPalette.BrassDark) * alpha);
            if (t == 0)
                WorldBox(sb, tc + new Vector2(-2f, 0f), 2f, th - 6f, VelvetPalette.BrassLight * alpha);
        }

        // Fracture crack lines during Phase II split theatre
        if (state is VelvetOrganState.Cracking or VelvetOrganState.Falling)
        {
            Vector2 crack = colCenter + new Vector2(0f, -h * 0.1f);
            WorldLine(sb, crack + new Vector2(-22f, -10f), crack + new Vector2(22f, 12f), 4f, VelvetPalette.RoseHot * (0.9f * fade));
            WorldLine(sb, crack + new Vector2(-18f, 10f), crack + new Vector2(18f, -12f), 2f, VelvetPalette.IvoryBright * (0.9f * fade));
        }
    }

    private static void DrawAcousticAlcove(SpriteBatch sb, Vector2 groundPos, float age, float fade)
    {
        Vector2 center = groundPos - Vector2.UnitY * 32f;
        float pulse = 0.72f + 0.28f * MathF.Sin(age * 0.08f);
        // Shattered hollow pipe arch framing the safe zone
        WorldOutlinedBox(sb, groundPos + new Vector2(-46f, -34f), 12f, 68f, VelvetPalette.BrassMid * fade, VelvetPalette.InkDark * fade);
        WorldOutlinedBox(sb, groundPos + new Vector2(46f, -34f), 12f, 68f, VelvetPalette.BrassMid * fade, VelvetPalette.InkDark * fade);
        WorldOutlinedBox(sb, groundPos + new Vector2(0f, -68f), 104f, 12f, VelvetPalette.BrassLight * fade, VelvetPalette.InkDark * fade);

        // Luminous Safe-Refuge boundary ring
        DrawWorldRing(sb, center, VelvetConst.AlcoveRadius, VelvetPalette.InkDark * (0.65f * fade), 4f, 20);
        DrawWorldRing(sb, center, VelvetConst.AlcoveRadius, VelvetPalette.SafeMint * (0.85f * pulse * fade), 2f, 20);
    }

    private static void DrawSilencerLanceCraft(SpriteBatch sb, Vector2 center, float age, bool grandFired, float fade)
    {
        float bob = MathF.Sin(age * 0.07f) * 4f;
        Vector2 p = center + new Vector2(0f, bob);

        // Swept alabaster & cold-iron cathedral wings
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 wingRoot = p + new Vector2(side * 16f, -4f);
            Vector2 wingTip = p + new Vector2(side * 66f, -24f);
            WorldLine(sb, wingRoot, wingTip, 14f, VelvetPalette.InkDark * fade);
            WorldLine(sb, wingRoot, wingTip, 10f, VelvetPalette.IvoryMid * fade);
            WorldLine(sb, wingRoot, wingTip, 4f, VelvetPalette.LanceGold * fade);
            // Secondary lower stabilizer feather
            Vector2 lowTip = p + new Vector2(side * 46f, 10f);
            WorldLine(sb, p + new Vector2(side * 10f, 4f), lowTip, 8f, VelvetPalette.InkDark * fade);
            WorldLine(sb, p + new Vector2(side * 10f, 4f), lowTip, 4f, VelvetPalette.IvoryBright * fade);
        }

        // Central vertical null-spear fuselage pointing skyward toward the Rose Window
        WorldOutlinedBox(sb, p, 18f, 64f, VelvetPalette.IvoryMid * fade, VelvetPalette.InkDark * fade);
        WorldBox(sb, p + new Vector2(0f, -8f), 8f, 52f, VelvetPalette.IvoryBright * fade);
        WorldOutlinedBox(sb, p + new Vector2(0f, -38f), 10f, 22f, VelvetPalette.LanceGold * fade, VelvetPalette.InkDark * fade);
        // Null-resonance halo around craft core
        float r = grandFired ? 36f : 26f + MathF.Sin(age * 0.14f) * 4f;
        DrawWorldRing(sb, p, r, VelvetPalette.LanceGold * (0.88f * fade), 2f, 14);
    }

    private static void DrawSilencerBeacon(SpriteBatch sb, Vector2 center, float charge01, float age, float fade)
    {
        float pulse = 0.75f + 0.25f * MathF.Sin(age * 0.14f);
        // Outer golden Null-Zone ring (players stand inside to charge!)
        DrawWorldRing(sb, center, VelvetConst.BeaconRadius, VelvetPalette.InkDark * (0.78f * fade), 6f, 28);
        DrawWorldRing(sb, center, VelvetConst.BeaconRadius,
            Color.Lerp(VelvetPalette.LanceGold, VelvetPalette.SafeMint, charge01) * (0.92f * pulse * fade), 2f, 28);

        // Inner filling charge ring proportional to charge01
        if (charge01 > 0.02f)
            DrawWorldRing(sb, center, VelvetConst.BeaconRadius * charge01, VelvetPalette.LanceCore * (0.65f * fade), 2f, 22);

        // Vertical golden Silencer Spire core
        WorldOutlinedBox(sb, center, 14f, 46f, VelvetPalette.IvoryMid * fade, VelvetPalette.InkDark * fade);
        WorldBox(sb, center, 6f, 38f, VelvetPalette.LanceGold * fade);
        WorldBox(sb, center - Vector2.UnitY * 14f, 10f, 10f, VelvetPalette.LanceCore * fade, MathHelper.PiOver4);

        // Crisp progress gauge right above Beacon
        DrawWorldMiniBar(sb, center - Vector2.UnitY * 42f, 56f, charge01, VelvetPalette.LanceGold);
    }

    // =========================================================================
    // Victory Reward Accessory 2x2 Custom Icon (Silencer's Velvet Diapason)
    // =========================================================================
    internal static void DrawRelicIcon(SpriteBatch sb, Vector2 screenCenter, Color lightColor, float rotation, float scale)
    {
        float s = MathF.Max(1f, scale);
        Color tint = Color.Lerp(Color.White, lightColor, 0.25f);
        void Rect(float ox, float oy, float w, float h, Color c)
        {
            Vector2 offset = new Vector2(ox, oy).RotatedBy(rotation) * s;
            sb.Draw(Pixel, screenCenter + offset, new Rectangle(0, 0, 1, 1),
                new Color((byte)(c.R * tint.R / 255), (byte)(c.G * tint.G / 255), (byte)(c.B * tint.B / 255), c.A),
                rotation, new Vector2(0.5f, 0.5f), new Vector2(MathF.Max(2f, w * s), MathF.Max(2f, h * s)), SpriteEffects.None, 0f);
        }

        // Dark-ink silhouette backing
        Rect(0f, 8f, 8f, 14f, VelvetPalette.InkDark);
        Rect(-7f, -4f, 8f, 18f, VelvetPalette.InkDark);
        Rect(7f, -4f, 8f, 18f, VelvetPalette.InkDark);
        Rect(0f, 3f, 20f, 8f, VelvetPalette.InkDark);

        // Gilded tuning-fork diapason prongs & stem
        Rect(0f, 8f, 4f, 10f, VelvetPalette.BrassMid);
        Rect(0f, 3f, 16f, 4f, VelvetPalette.BrassMid);
        Rect(-7f, -4f, 4f, 14f, VelvetPalette.BrassLight);
        Rect(7f, -4f, 4f, 14f, VelvetPalette.BrassLight);

        // Cradled violet-rose resonance crystal + white-gold silencer halo
        Rect(0f, -5f, 10f, 10f, VelvetPalette.InkDark);
        Rect(0f, -5f, 6f, 6f, VelvetPalette.RoseHot);
        Rect(0f, -6f, 2f, 2f, VelvetPalette.LanceCore);
        Rect(0f, -13f, 12f, 2f, VelvetPalette.SafeMint);
    }

    // =========================================================================
    // Helper Shapes
    // =========================================================================
    private static void DrawWorldRing(SpriteBatch sb, Vector2 center, float r, Color color, float thick, int edges)
    {
        if (r < 4f) return;
        Vector2 prev = center + new Vector2(r, 0f);
        for (int i = 1; i <= edges; i++)
        {
            float a = MathHelper.TwoPi * i / edges;
            Vector2 next = center + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
            WorldLine(sb, prev, next, thick, color);
            prev = next;
        }
    }

    private static void DrawWorldDiamond(SpriteBatch sb, Vector2 center, float r, Color color, float thick)
    {
        Vector2 top = center - Vector2.UnitY * r;
        Vector2 right = center + Vector2.UnitX * r;
        Vector2 bot = center + Vector2.UnitY * r;
        Vector2 left = center - Vector2.UnitX * r;
        WorldLine(sb, top, right, thick, color);
        WorldLine(sb, right, bot, thick, color);
        WorldLine(sb, bot, left, thick, color);
        WorldLine(sb, left, top, thick, color);
    }

    private static void DrawWorldMiniBar(SpriteBatch sb, Vector2 center, float width, float ratio, Color fill)
    {
        float clamped = MathHelper.Clamp(ratio, 0f, 1f);
        WorldBox(sb, center, width + 4f, 8f, VelvetPalette.InkDark);
        WorldBox(sb, center, width, 4f, VelvetPalette.VoidBase);
        float fw = width * clamped;
        if (fw >= 2f)
            WorldBox(sb, center + new Vector2((fw - width) * 0.5f, 0f), fw, 4f, fill);
    }
}
