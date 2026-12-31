using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class BroodArt
{
    // =========================================================================
    // Sky-Space Rendering: Colossal Bio-Mothership, Escort Swarm, Spores & Retreat
    // =========================================================================

    private static void DrawSkyInternal(SpriteBatch b, in ChapterScene s)
    {
        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float fade = Clamp01(s.Fade);
        float presence = SkyPresence(in s);
        float time = s.Age;
        float threatFrac = Math.Clamp(s.Threat / 100f, 0f, 1f);

        bool hasBoss = TryGetBossScreen(in s, out Vector2 bossScreen, out float bossMargin);

        // --- Layer 1: Atmospheric Hive Sky Canopy (confined to upper 66% so ground stays bright & readable) ---
        DrawHiveAtmosphere(b, w, h, in s, presence, threatFrac, fade, flash);

        // --- Layer 2: Distant Escort Bio-Fleet Silhouettes (far parallax depth layer) ---
        if (presence > 0.04f)
            DrawEscortSwarm(b, w, h, time, presence, fade, reduced, hasBoss, bossScreen, bossMargin, farLayer: true);

        // --- Layer 3: Colossal Sky-Occluding Bio-Mothership (procedural multi-layered biological dreadnought) ---
        Vector2 core = default;
        if (presence > 0.02f)
            core = DrawBioMothership(b, w, h, in s, presence, threatFrac, reduced, flash);

        // --- Layer 4: Mid-ground Escort Cruisers flanking beneath the Mothership ---
        if (presence > 0.14f)
            DrawEscortSwarm(b, w, h, time, presence, fade, reduced, hasBoss, bossScreen, bossMargin, farLayer: false);

        // --- Layer 5: Descent Synapse Focus Pillar (connects mothership maw to s.Center on Descent 30..240) ---
        if (s.Phase == Act.Descent && s.Tick >= 24 && s.Tick <= 252)
            DrawDescentSkySynapse(b, core, in s, fade, reduced, flash);

        // --- Layer 6: Drifting Bioluminescent Spores (fades out before foreground player combat band) ---
        DrawSkySpores(b, w, h, in s, time, presence, threatFrac, fade, reduced, hasBoss, bossScreen, bossMargin);
    }

    private static void DrawHiveAtmosphere(
        SpriteBatch b, int w, int h, in ChapterScene s, float presence, float threatFrac, float fade, float flash)
    {
        float canopy = Clamp01(presence) * fade;
        if (canopy > 0.01f)
        {
            // Bruised abyssal-plum top transitioning to crimson-magenta spore haze above the horizon.
            Color topShade = Color.Lerp(new Color(34, 14, 54), new Color(46, 12, 42), threatFrac);
            Color midShade = Color.Lerp(new Color(86, 26, 68), new Color(118, 28, 72), threatFrac);
            float maxY = h * 0.64f;
            const int bands = 60;
            float bandH = SnapEven(maxY / bands);
            for (int i = 0; i < bands; i++)
            {
                float frac = i / (float)bands;
                float falloff = MathF.Pow(1f - frac, 1.35f);
                Color c = Color.Lerp(topShade, midShade, frac * 0.85f);
                float a = canopy * (0.62f + 0.14f * threatFrac) * falloff;
                RectScreen(b, 0f, i * bandH, w, bandH, c * a);
            }

            // Subtle horizon spore-mist band (never covers lower combat playfield).
            float mistY = h * 0.34f;
            float mistA = canopy * (0.16f + 0.10f * threatFrac);
            for (int j = -14; j <= 14; j++)
            {
                float u = MathF.Abs(j / 15f);
                RectScreen(b, 0, mistY + j * bandH, w, bandH, FleshMid * (mistA * (1 - u) * (1 - u)));
            }
        }

        // Victory dawn shafts breaking down as the Hive Fleet retreats (Act.Won).
        if (s.Phase == Act.Won)
        {
            float clearT = Smooth(Clamp01(s.Tick / 200f));
            float rayAlpha = clearT * (1f - Clamp01((s.Tick - 190f) / 50f)) * fade * (0.18f * flash);
            if (rayAlpha > 0.01f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float rx = w * (0.16f + i * 0.22f);
                    float rw = w * (0.045f + (i % 2) * 0.02f);
                    RectScreen(b, rx, 0f, rw, h * 0.52f, GoldBright * rayAlpha);
                    RectScreen(b, rx + rw * 0.25f, 0f, rw * 0.5f, h * 0.44f, GoldCore * (rayAlpha * 0.85f));
                }
            }
        }
    }

    private static void DrawEscortSwarm(
        SpriteBatch b, int w, int h, float time, float presence, float fade, bool reduced,
        bool hasBoss, Vector2 bossScreen, float bossMargin, bool farLayer)
    {
        if (!TryGetFieldTexture("Leviathan", out Texture2D ship))
            return;

        float scroll = Main.screenPosition.X * (farLayer ? 0.025f : 0.052f);
        float baseScale = Math.Clamp(w / 1280f, 0.78f, 1.45f);
        int count = farLayer ? (reduced ? 4 : 6) : (reduced ? 2 : 3);
        float approach = Clamp01(presence);

        for (int i = 0; i < count; i++)
        {
            float speed = farLayer ? (0.022f + i * 0.004f) : (0.040f + i * 0.009f);
            float seed = i * (farLayer ? 0.173f : 0.317f) + (farLayer ? 0.08f : 0.22f);
            float u = Frac(seed - (time * speed + scroll) / (w + 260f));
            float x = u * (w + 260f) - 130f;

            // Retreat lift during Won / entry descent during Omen.
            float lift = (1f - approach) * h * 0.26f;
            float baseY = farLayer
                ? h * (0.16f + (i % 3) * 0.068f)
                : h * (0.323f + (i % 2) * 0.061f);
            float y = baseY - lift + MathF.Sin(time * 0.022f + i * 2.1f) * (farLayer ? 5f : 9f);

            // Keep lower playfield unobstructed.
            if (y > h * 0.46f) y = h * 0.46f;

            float scale = baseScale * (farLayer ? (0.22f + (i % 3) * 0.06f) : (0.48f + (i % 2) * 0.14f));
            Vector2 pos = new(Snap2(x), Snap2(y));
            float vis = BossVisibility(pos, ship.Width * scale * 0.42f, hasBoss, bossScreen, bossMargin);
            float alpha = (farLayer ? 0.48f : 0.74f) * approach * fade * vis;
            if (alpha <= 0.02f) continue;

            // Far escorts recede into dark plum atmosphere; mid escorts keep sharp bone/chitin contrast.
            Color tint = farLayer
                ? Color.Lerp(ChitinMid, BoneMid, 0.32f)
                : Color.Lerp(Color.White, ChitinBright, 0.24f);

            b.Draw(ship, pos, null, tint * alpha, 0f, ship.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }
    }

    private static void DrawDescentSkySynapse(
        SpriteBatch b, Vector2 core, in ChapterScene s, float fade, bool reduced, float flash)
    {
        if (core == default) return;
        Vector2 target = WorldToScreen(s.Center - Vector2.UnitY * 12f);
        Vector2 shaft = target - core;
        float length = shaft.Length();
        if (length < 8f) return;

        // Build tension 24..216, then snap-pulse at 216 and dissolve 216..252.
        float intensity;
        if (s.Tick < 216)
        {
            float t = Clamp01((s.Tick - 24f) / 192f);
            intensity = t * t * 0.85f;
        }
        else
        {
            float decay = 1f - Clamp01((s.Tick - 216f) / 36f);
            intensity = decay * decay;
        }

        if (intensity <= 0.02f) return;
        float alpha = intensity * fade * (reduced ? 0.34f : 0.52f) * flash;
        float width = SnapEven(MathHelper.Lerp(10f, 46f, intensity));

        // Camera motion and hull sway affect opposite ends of the same beam.
        // Keep the breach fixed to the world even when the player flies away.
        var pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
        float angle = shaft.ToRotation();
        void Band(Vector2 center, float span, float thickness, Color color) =>
            b.Draw(pixel, center, new Rectangle(0,0,1,1), color, angle, new Vector2(.5f),
                new Vector2(span, thickness), SpriteEffects.None, 0f);
        Band(core + shaft * .5f, length, width, SporeHot * (alpha * .38f));
        Band(core + shaft * .5f, length, width * .5f, BioPulse * (alpha * .55f));
        Band(core + shaft * .5f, length, 4f, BioCore * (alpha * .78f));

        // Descending psychic pulse rings along the shaft.
        int rings = reduced ? 2 : 4;
        for (int i = 0; i < rings; i++)
        {
            float frac = Frac(s.Tick * 0.022f + i / (float)rings);
            Vector2 at = core + shaft * frac;
            float rw = SnapEven(width * (1.25f - 0.35f * frac));
            Band(at, 4f, rw, BioCore * (alpha * (1f - frac * 0.5f)));
        }
    }

    private static void DrawSkySpores(
        SpriteBatch b, int w, int h, in ChapterScene s, float time, float presence, float threatFrac,
        float fade, bool reduced, bool hasBoss, Vector2 bossScreen, float bossMargin)
    {
        if (presence <= 0.05f) return;
        // Spores begin falling noticeably as erosion spreads (Omen 180+).
        float sporeGate = s.Phase == Act.Omen ? Clamp01((s.Tick - 160f) / 140f) : Clamp01(presence);
        if (sporeGate <= 0.02f) return;

        int maxCount = reduced ? 14 : 30;
        int count = Math.Clamp((int)(maxCount * (0.45f + 0.55f * threatFrac)), 8, maxCount);
        float scrollX = Main.screenPosition.X * 0.09f;

        for (int i = 0; i < count; i++)
        {
            float u = Frac(i * 0.618034f + (MathF.Sin(time * 0.011f + i * 1.7f) * 18f - scrollX) / w);
            float v = Frac(i * 0.3719f + time / (420f + (i % 7) * 55f));
            float sx = Snap2(u * w);
            float sy = Snap2(v * h * 0.58f);

            // Fade cleanly near top edge and well above the ground combat lane.
            float verticalEnvelope = MathF.Sin(v * MathHelper.Pi);
            float vis = BossVisibility(new Vector2(sx, sy), 18f, hasBoss, bossScreen, bossMargin);
            float a = verticalEnvelope * sporeGate * fade * vis * 0.54f;
            if (a <= 0.03f) continue;

            float sz = (i % 5 == 0) ? 4f : 2f;
            Color col = (i % 3 == 0) ? BioPulse : ((i % 3 == 1) ? BoneBright : ChitinBright);
            RectScreen(b, sx, sy, sz, sz, col * a);
        }
    }
}
