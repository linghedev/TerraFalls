using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public sealed class EpitaphSceneEffect : ModSceneEffect
{
    internal const string SkyKey = "Warhammer40kMod:EpitaphSky";
    private int _vigilMusic, _sepulchreMusic, _duelMusic;

    // Higher priority than TheatreScene (Event) so Epitaph arenas own their distinct sky & music.
    public override SceneEffectPriority Priority => SceneEffectPriority.BossMedium;

    public override int Music
    {
        get
        {
            var s = EpitaphSystem.Instance.Scene;
            if (s.Phase == EpitaphPhase.Duel) return _duelMusic;
            return s.IsTomb ? _sepulchreMusic : _vigilMusic;
        }
    }

    public override void Load()
    {
        if (Main.dedServ) return;
        SkyManager.Instance[SkyKey] = new EpitaphSky();
        _vigilMusic = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Vigil");
        _sepulchreMusic = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Sepulchre");
        _duelMusic = MusicLoader.GetMusicSlot(Mod, "Assets/Music/LastLight");
    }

    public override void Unload()
    {
        if (Main.dedServ) return;
        if (SkyManager.Instance[SkyKey] is EpitaphSky sky)
            sky.Reset();
    }

    public override bool IsSceneEffectActive(Player player)
        => !Main.dedServ && !Main.gameMenu && player.whoAmI == Main.myPlayer && EpitaphEffects.InRange;

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || SkyManager.Instance[SkyKey] is not EpitaphSky sky)
            return;

        bool wanted = isActive && BattleEffects.Options.ShowBattleSky;
        if (wanted == sky.Requested) return;
        if (wanted) SkyManager.Instance.Activate(SkyKey, player.Center);
        else SkyManager.Instance.Deactivate(SkyKey);
    }
}

/// <summary>
/// Distinct 2x2 coarse-pixel CustomSky for the two Epitaph arenas (Sonic Temple Rose-Window Astrolabe
/// vs Necropolis Tomb Floating Monolith &amp; Gauss Aurora). Draws at depth 0.15f in front of TheatreSky
/// and behind world tiles, NPCs, and players. Zero per-frame heap allocation; respects ReduceFlashes
/// and ShowBattleSky.
/// </summary>
internal sealed class EpitaphSky : CustomSky
{
    private bool _active;
    private float _intensity;
    private EpitaphArena _lastArena;

    internal bool Requested => _active;

    public override void Activate(Vector2 position, params object[] args) => _active = true;
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; _intensity = 0f; _lastArena = EpitaphArena.None; }
    public override bool IsActive() => _active || _intensity > 0.002f;
    public override float GetCloudAlpha() => 1f - 0.72f * _intensity;

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu) { Reset(); return; }
        var s = EpitaphSystem.Instance.Scene;
        if (s.Active) _lastArena = s.Arena;

        _intensity = MathHelper.Clamp(_intensity + (_active ? 0.025f : -0.022f), 0f, 1f);
        if (!_active && _intensity <= 0.002f) Reset();
    }

    public override Color OnTileColor(Color input)
    {
        if (_intensity <= 0.01f) return input;
        Color tint = _lastArena == EpitaphArena.Tomb ? new Color(110, 210, 155) : new Color(210, 130, 195);
        return Color.Lerp(input, Color.Lerp(input, tint, 0.36f), _intensity * 0.22f);
    }

    public override void Draw(SpriteBatch b, float minDepth, float maxDepth)
    {
        if (Main.dedServ || Main.gameMenu || _intensity <= 0.004f) return;
        // Same shallow sky layer as Chapters A/C: in front of TheatreSky (6.6f), behind all tiles & NPCs.
        const float depth = 0.15f;
        if (minDepth > depth || maxDepth <= depth) return;

        var s = EpitaphSystem.Instance.Scene;
        if (!s.Active) return;

        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        float step = h >= 1350 ? 4f : 2f;
        float k = _intensity * MathHelper.Clamp(s.Fade, 0f, 1f);
        if (k <= 0.005f) return;

        if (s.IsSonic) DrawSonicTempleSky(b, in s, w, h, step, k);
        else DrawTombSky(b, in s, w, h, step, k);
    }

    // =========================================================================
    // Arena A: Sonic Temple — Velvet-Plum Twilight & Celestial Rose-Window
    // =========================================================================

    private static void DrawSonicTempleSky(SpriteBatch b, in EpitaphScene s, int w, int h, float step, float k)
    {
        float time = s.Age;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        // 1. Velvet-plum twilight sky gradient veil (leaves lower ground band crisp)
        Color skyTop = new(14, 7, 24);
        Color skyMid = new(44, 16, 54);
        Color skyLow = new(86, 30, 74);
        if (s.Phase == EpitaphPhase.Victory)
        {
            float heal = Math.Clamp(s.Tick / 180f, 0f, 1f);
            skyMid = Color.Lerp(skyMid, new Color(76, 46, 86), heal);
            skyLow = Color.Lerp(skyLow, new Color(168, 118, 92), heal * 0.65f);
        }

        const int bands = 48;
        float maxY = h * 0.78f;
        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float alpha = MathHelper.Lerp(0.84f, 0.08f, MathF.Pow(v, 1.35f)) * k;
            Color c = v < 0.55f ? Color.Lerp(skyTop, skyMid, v / 0.55f) : Color.Lerp(skyMid, skyLow, (v - 0.55f) / 0.45f);
            int y0 = (int)(i * maxY / bands);
            int y1 = (int)((i + 1) * maxY / bands);
            b.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, y0, w, Math.Max(1, y1 - y0)), c * alpha);
        }

        // 2. Distant silhouetted gothic nave buttresses & slender spires (subtle parallax)
        float camOff = (Main.screenPosition.X + w * 0.5f) - s.Center.X;
        float para = MathHelper.Clamp(-camOff * 0.04f, -w * 0.08f, w * 0.08f);
        Color farInk = new(18, 10, 28);
        Color farRim = new(96, 46, 98);
        float horizonY = h * 0.68f;
        for (int i = -3; i <= 3; i++)
        {
            if (i == 0) continue;
            float sx = w * 0.5f + para + i * (w * 0.145f);
            float spireH = h * (Math.Abs(i) == 1 ? 0.34f : Math.Abs(i) == 2 ? 0.25f : 0.19f);
            float spireW = step * (Math.Abs(i) == 1 ? 14f : 10f);
            float collapseDrop = s.Stage >= 2 ? Math.Clamp(s.CollapseTick / 90f, 0f, 1f) * (i % 2 == 0 ? 18f : 8f) : 0f;
            RectScreen(b, sx - spireW * 0.5f, horizonY - spireH + collapseDrop, spireW, spireH, farInk * (0.68f * k), step);
            RectScreen(b, sx - spireW * 0.2f, horizonY - spireH - step * 8f + collapseDrop, spireW * 0.4f, step * 8f, farInk * (0.62f * k), step);
            RectScreen(b, sx - spireW * 0.5f, horizonY - spireH + collapseDrop, step, spireH * 0.8f, farRim * (0.40f * k), step);
        }

        // 3. Colossal Celestial Rose-Window / Harmonic Astrolabe in upper sky
        float introUnfurl = s.Phase == EpitaphPhase.Intro ? Math.Clamp(s.Tick / 220f, 0.1f, 1f) : 1f;
        float collapseFrac = s.Stage >= 2 ? Math.Clamp(s.CollapseTick / (float)EpitaphScene.CollapseDuration, 0f, 1f) : 0f;
        float healFrac = s.Phase == EpitaphPhase.Victory ? Math.Clamp(s.Tick / 160f, 0f, 1f) : 0f;
        float crack = collapseFrac * (1f - healFrac);

        Vector2 center = new(
            SnapGrid(w * 0.5f + para * 0.6f, step),
            SnapGrid(MathHelper.Clamp(h * 0.26f, 92f, h * 0.32f), step));
        float radius = MathHelper.Clamp(Math.Min(w * 0.16f, h * 0.21f), 74f, 155f) * introUnfurl;
        float clear = BossSkyClearance(in s, center, radius * 0.7f);
        float alphaWin = k * MathHelper.Lerp(0.68f, 1f, clear);

        // Harmonic standing wave arcs radiating behind the Rose-Window
        int waveRings = reduced ? 2 : 4;
        float ultBoost = s.UltState == EpitaphUltState.Active ? 1f : 0.45f;
        for (int i = 0; i < waveRings; i++)
        {
            float phase = ((time * (0.012f + 0.008f * ultBoost) + i / (float)waveRings) % 1f);
            float rWave = radius * (1.05f + phase * 1.15f);
            float wAlpha = MathF.Sin(phase * MathHelper.Pi) * 0.42f * ultBoost * alphaWin;
            Color wCol = s.BreachTick > 0 ? new Color(110, 242, 255) : EpitaphSystem.SonicMagenta;
            RingScreen(b, center, rWave, wCol * wAlpha, step, reduced ? 20 : 32);
        }

        // 4 quadrant sections (physically drift apart when Stage 2 Collapse cracks the window!)
        Color ink = new(14, 8, 22);
        Color brassDark = new(118, 74, 42);
        Color brassMid = new(196, 138, 76);
        Color brassHi = new(246, 212, 128);
        Color glassDeep = new(94, 24, 96);
        Color glassHot = s.BreachTick > 0 ? new Color(110, 242, 255) : EpitaphSystem.SonicMagenta;

        float spin = time * (s.Stage >= 3 ? 0.016f : 0.008f);
        int petals = reduced ? 8 : 12;
        for (int i = 0; i < petals; i++)
        {
            float a = spin + i * (MathHelper.TwoPi / petals);
            Vector2 dir = a.ToRotationVector2();
            // Shift fractured petals outward along quadrant vectors during Stage 2+ collapse
            float qx = Math.Sign(dir.X);
            float qy = Math.Sign(dir.Y);
            Vector2 crackOff = new Vector2(qx * 16f, qy * 10f) * crack;

            Vector2 pInner = center + crackOff + dir * (radius * 0.24f);
            Vector2 pMid = center + crackOff + dir * (radius * 0.68f);
            Vector2 pOuter = center + crackOff + dir * (radius * 0.96f);

            // Stained glass spoke: ink -> glass -> brass tracery
            SteppedLineScreen(b, pInner, pOuter, step * 5f, ink * (0.86f * alphaWin), step, 14);
            SteppedLineScreen(b, pInner, pMid, step * 3f, glassDeep * (0.90f * alphaWin), step, 12);
            SteppedLineScreen(b, pMid, pOuter, step * 2f, ((i % 2 == 0) ? glassHot : brassMid) * (0.86f * alphaWin), step, 8);
            RectScreen(b, pOuter.X - step * 2f, pOuter.Y - step * 2f, step * 4f, step * 4f, brassHi * (0.90f * alphaWin), step);
        }

        // Outer & inner concentric tarnished brass astrolabe rims
        RingScreen(b, center, radius + step * 2f, ink * (0.92f * alphaWin), step * 3f, 32);
        RingScreen(b, center, radius, brassDark * (0.92f * alphaWin), step * 2f, 32);
        RingScreen(b, center, radius - step * 2f, brassMid * (0.86f * alphaWin), step, 32);
        RingScreen(b, center, radius * 0.62f, brassMid * (0.78f * alphaWin), step * 2f, 24);
        RingScreen(b, center, radius * 0.28f, brassHi * (0.92f * alphaWin), step * 2f, 18);

        // Central glowing acoustic oculus (pulses brightly during Sonic counter-window)
        bool inWindow = s.UltState == EpitaphUltState.Active && s.UltTick >= EpitaphSystem.SonicWindowStart;
        Color eyeCol = s.BreachTick > 0 || inWindow ? new Color(120, 248, 255) : glassHot;
        float coreSz = radius * 0.24f * (inWindow ? 1.22f : 1f);
        RectScreen(b, center.X - coreSz * 0.5f - step, center.Y - coreSz * 0.5f - step, coreSz + step * 2f, coreSz + step * 2f, ink * (0.95f * alphaWin), step);
        RectScreen(b, center.X - coreSz * 0.5f, center.Y - coreSz * 0.5f, coreSz, coreSz, eyeCol * (0.94f * alphaWin * flash), step);
        RectScreen(b, center.X - step * 2f, center.Y - step * 2f, step * 4f, step * 4f, Color.White * (0.90f * alphaWin * flash), step);

        // Stage 3 vertical crimson-magenta harmonic curtains descending from the fractured arch
        if (s.Stage >= 3 && s.Phase == EpitaphPhase.Duel)
        {
            int drapes = reduced ? 4 : 7;
            float s3 = Math.Clamp(s.Stage3Tick / 45f, 0f, 1f);
            for (int i = 0; i < drapes; i++)
            {
                float frac = (i / (float)(drapes - 1)) * 2f - 1f;
                float x = center.X + frac * w * 0.34f;
                float len = h * (0.20f + 0.08f * MathF.Sin(time * 0.05f + i * 1.4f)) * s3;
                RectScreen(b, x, 0f, step * 2f, len, EpitaphSystem.SonicMagenta * (0.28f * alphaWin * flash), step);
            }
        }
    }

    // =========================================================================
    // Arena B: Necropolis Tomb — Gauss Aurora & Colossal Floating Tomb Monolith
    // =========================================================================

    private static void DrawTombSky(SpriteBatch b, in EpitaphScene s, int w, int h, float step, float k)
    {
        float time = s.Age;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        // 1. Deep nocturnal void-teal tomb gradient
        Color skyTop = new(5, 11, 15);
        Color skyMid = new(11, 28, 34);
        Color skyLow = new(18, 52, 46);
        const int bands = 48;
        float maxY = h * 0.78f;
        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float alpha = MathHelper.Lerp(0.86f, 0.08f, MathF.Pow(v, 1.35f)) * k;
            Color c = v < 0.55f ? Color.Lerp(skyTop, skyMid, v / 0.55f) : Color.Lerp(skyMid, skyLow, (v - 0.55f) / 0.45f);
            int y0 = (int)(i * maxY / bands);
            int y1 = (int)((i + 1) * maxY / bands);
            b.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, y0, w, Math.Max(1, y1 - y0)), c * alpha);
        }

        // 2. Stepped Gauss Emerald Aurora ribbons
        int cols = reduced ? 28 : 54;
        float colW = Math.Max(step * 2f, w / (float)cols);
        for (int i = 0; i < cols; i++)
        {
            float x = i * colW;
            float wave = x * 0.008f + time * 0.012f;
            float y = h * (0.14f + 0.045f * MathF.Sin(wave) + 0.025f * MathF.Cos(wave * 1.9f));
            float ribH = h * (0.09f + 0.04f * MathF.Sin(wave * 2.4f));
            Color col = Color.Lerp(new Color(24, 186, 148), EpitaphSystem.TombEmerald, 0.5f + 0.5f * MathF.Cos(wave * 1.5f));
            float a = (0.14f + 0.10f * flash) * k;
            RectScreen(b, x, y - ribH, colW, ribH, col * a, step);
            RectScreen(b, x, y, colW, step * 2f, col * (a * 2.1f), step);
        }

        // 3. Far Necropolis stepped pyramids & muted Crescent ships
        float camOff = (Main.screenPosition.X + w * 0.5f) - s.Center.X;
        float para = MathHelper.Clamp(-camOff * 0.04f, -w * 0.08f, w * 0.08f);
        float horizonY = h * 0.69f;
        Color pyrDark = new(11, 18, 22);
        Color pyrEdge = new(44, 128, 78);
        for (int side = -1; side <= 1; side += 2)
        {
            float px = w * 0.5f + para + side * w * 0.29f;
            float baseW = w * 0.18f;
            float totalH = h * 0.17f;
            for (int tier = 0; tier < 5; tier++)
            {
                float frac = tier / 5f;
                float tw = baseW * (1f - frac * 0.72f);
                float th = totalH / 5f;
                float ty = horizonY - (tier + 1) * th;
                RectScreen(b, px - tw * 0.5f, ty, tw, th, pyrDark * (0.76f * k), step);
                RectScreen(b, px - tw * 0.5f, ty, tw, step, pyrEdge * (0.34f * k), step);
            }
        }

        // Distant muted Crescent silhouettes using existing author-owned asset
        Texture2D crescent = null;
        try { crescent = FieldArt.Get("Crescent"); } catch { crescent = null; }
        if (crescent != null && !crescent.IsDisposed)
        {
            float cScale = MathHelper.Clamp(w / 2200f, 0.34f, 0.66f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float drift = MathF.Sin(time * 0.005f + i * 2.1f) * w * 0.03f;
                Vector2 pos = new(w * 0.5f + para + side * w * 0.32f + drift, h * (i == 0 ? 0.18f : 0.24f));
                float vis = BossSkyClearance(in s, pos, 68f * cScale) * 0.36f * k;
                b.Draw(crescent, pos, null, new Color(110, 210, 140) * vis, 0f, crescent.Size() * 0.5f, cScale,
                    i == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }

        // 4. Colossal Floating Tomb Monolith / Dimensional Tesseract in upper sky
        float rise = s.Phase == EpitaphPhase.Intro ? Math.Clamp(s.Tick / 200f, 0.1f, 1f) : 1f;
        float collapseFrac = s.Stage >= 2 ? Math.Clamp(s.CollapseTick / (float)EpitaphScene.CollapseDuration, 0f, 1f) : 0f;
        float sealFrac = s.Phase == EpitaphPhase.Victory ? Math.Clamp((s.Tick - 60f) / 140f, 0f, 1f) : 0f;
        float split = collapseFrac * (1f - sealFrac);

        float bob = MathF.Sin(time * 0.025f) * 6f;
        Vector2 center = new(
            SnapGrid(w * 0.5f + para * 0.55f, step),
            SnapGrid(MathHelper.Clamp(h * 0.27f, 94f, h * 0.33f) + bob + (1f - rise) * 40f, step));
        float monoW = MathHelper.Clamp(w * 0.125f, 92f, 176f);
        float monoH = MathHelper.Clamp(h * 0.25f, 112f, 206f);
        float clear = BossSkyClearance(in s, center, monoW * 0.75f);
        float alphaM = k * MathHelper.Lerp(0.70f, 1f, clear);

        Color ink = new(8, 12, 16);
        Color basaltDark = new(22, 34, 40);
        Color basaltMid = new(44, 66, 72);
        Color basaltHi = new(88, 122, 116);
        Color gauss = s.BreachTick > 0 ? EpitaphSystem.TombGold : EpitaphSystem.TombEmerald;
        Color core = new(226, 255, 208);

        // Inner exposed dimensional core (visible when Monolith splits in Stage 2+ or channels Spatial Gates)
        float corePulse = 0.75f + 0.25f * MathF.Sin(time * 0.14f);
        float coreSize = monoW * (0.28f + 0.22f * split + (s.UltState == EpitaphUltState.Active ? 0.12f : 0f));
        RectScreen(b, center.X - coreSize * 0.5f, center.Y - coreSize * 0.65f, coreSize, coreSize * 1.3f,
            gauss * (0.68f * corePulse * alphaM * flash), step);
        RectScreen(b, center.X - coreSize * 0.24f, center.Y - coreSize * 0.45f, coreSize * 0.48f, coreSize * 0.9f,
            core * (0.90f * alphaM * flash), step);

        // 4 Stepped Basalt Monolith Quadrants (physically open outward during Stage 2 Tomb Fracture!)
        for (int qx = -1; qx <= 1; qx += 2)
        {
            for (int qy = -1; qy <= 1; qy += 2)
            {
                float offX = qx * (monoW * 0.24f + split * monoW * 0.22f);
                float offY = qy * (monoH * 0.24f + split * monoH * 0.14f);
                float qw = monoW * (qy < 0 ? 0.36f : 0.46f);
                float qh = monoH * 0.44f;
                float rx = center.X + offX - qw * 0.5f;
                float ry = center.Y + offY - qh * 0.5f;

                RectScreen(b, rx - step, ry - step, qw + step * 2f, qh + step * 2f, ink * (0.95f * alphaM), step);
                RectScreen(b, rx, ry, qw, qh, basaltDark * (0.94f * alphaM), step);
                RectScreen(b, rx + step, ry + step, qw - step * 2f, step * 2f, basaltHi * (0.82f * alphaM), step);
                RectScreen(b, rx + (qx < 0 ? step : qw - step * 3f), ry + step * 2f, step * 2f, qh - step * 4f, basaltMid * (0.88f * alphaM), step);

                // Etched emerald gauss circuit conduit on each quadrant
                float cx = center.X + offX;
                float cy = center.Y + offY;
                RectScreen(b, cx - step, ry + step * 3f, step * 2f, qh - step * 6f, gauss * (0.80f * alphaM * (1f - sealFrac)), step);
                RectScreen(b, rx + step * 3f, cy - step, qw - step * 6f, step * 2f, gauss * (0.68f * alphaM * (1f - sealFrac)), step);
            }
        }

        // Spatial Gate convergence beams streaming downward from Monolith during active Tomb Ultimate
        if (s.UltState == EpitaphUltState.Active && s.Phase == EpitaphPhase.Duel)
        {
            float charge = Math.Clamp(s.UltTick / (float)EpitaphSystem.TombChannelTicks, 0f, 1f);
            Vector2 leftSky = Vector2.Transform(s.Left - Vector2.UnitY * 96f - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            Vector2 rightSky = Vector2.Transform(s.Right - Vector2.UnitY * 96f - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            SteppedLineScreen(b, center, Vector2.Lerp(center, leftSky, 0.55f), step * 2f, gauss * (0.35f + 0.40f * charge) * alphaM, step, 18);
            if (s.UltBeatMax >= 2)
                SteppedLineScreen(b, center, Vector2.Lerp(center, rightSky, 0.55f), step * 2f, gauss * (0.35f + 0.40f * charge) * alphaM, step, 18);
        }

        // Stage 3 rotating outer dimensional ring around the Tesseract
        if (s.Stage >= 3 && s.Phase == EpitaphPhase.Duel)
        {
            float s3 = Math.Clamp(s.Stage3Tick / 45f, 0f, 1f);
            RingScreen(b, center, monoW * 0.92f, gauss * (0.55f * s3 * alphaM), step * 2f, 20);
        }
    }

    // =========================================================================
    // Screen-Space Coarse Pixel Helpers (Zero Allocation)
    // =========================================================================

    private static float SnapGrid(float v, float step) => MathF.Floor(v / step) * step;

    private static void RectScreen(SpriteBatch b, float x, float y, float w, float h, Color color, float step)
    {
        if (w <= 0.5f || h <= 0.5f || color.A == 0) return;
        int sx = (int)SnapGrid(x, step);
        int sy = (int)SnapGrid(y, step);
        int sw = Math.Max((int)step, (int)SnapGrid(w + step * 0.5f, step));
        int sh = Math.Max((int)step, (int)SnapGrid(h + step * 0.5f, step));
        b.Draw(TextureAssets.MagicPixel.Value, new Rectangle(sx, sy, sw, sh), color);
    }

    private static void SteppedLineScreen(SpriteBatch b, Vector2 a, Vector2 c, float thick, Color color, float step, int maxSteps)
    {
        Vector2 d = c - a;
        float span = Math.Max(Math.Abs(d.X), Math.Abs(d.Y));
        if (span < 1f || thick <= 0.5f || color.A == 0) return;
        float t = Math.Max(step, SnapGrid(thick + step * 0.5f, step));
        int steps = Math.Clamp((int)MathF.Ceiling(span / Math.Max(step, t)), 2, maxSteps * 2);
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(a, c, i / (float)steps);
            RectScreen(b, p.X - t * 0.5f, p.Y - t * 0.5f, t, t, color, step);
        }
    }

    private static void RingScreen(SpriteBatch b, Vector2 center, float radius, Color color, float thick, int edges)
    {
        if (radius < 4f || color.A == 0) return;
        float step = Math.Max(2f, thick);
        Vector2 prev = center + new Vector2(radius, 0f);
        for (int i = 1; i <= edges; i++)
        {
            float a = MathHelper.TwoPi * i / edges;
            Vector2 next = center + new Vector2(MathF.Cos(a) * radius, MathF.Sin(a) * radius);
            SteppedLineScreen(b, prev, next, thick, color, step, 6);
            prev = next;
        }
    }

    private static float BossSkyClearance(in EpitaphScene s, Vector2 skyPoint, float radius)
    {
        if ((uint)s.BossIndex >= Main.maxNPCs) return 1f;
        NPC boss = Main.npc[s.BossIndex];
        if (!boss.active) return 1f;
        Vector2 bossSky = Vector2.Transform(boss.Center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        float margin = Math.Max(boss.width, boss.height) * 0.65f * Main.GameViewMatrix.Zoom.X;
        float t = MathHelper.Clamp((Vector2.Distance(skyPoint, bossSky) - margin - radius) / 110f, 0f, 1f);
        return MathHelper.SmoothStep(0.35f, 1f, t);
    }
}
