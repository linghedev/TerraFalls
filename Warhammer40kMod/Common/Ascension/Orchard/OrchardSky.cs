using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Scene effect binding the colossal cursed gothic conservatory sky during the Orchard encounter.
/// Respects BattleEffects.Options.ShowBattleSky and cleanly releases cached pixel textures on unload.
/// </summary>
public sealed class OrchardScene : ModSceneEffect
{
    internal const string SkyKey = "Warhammer40kMod:OrchardSky";
    private int _musicSlot;

    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;
    public override int Music => _musicSlot;

    public override void Load()
    {
        if (Main.dedServ) return;
        SkyManager.Instance[SkyKey] = new OrchardSky();
        _musicSlot = MusicLoader.GetMusicSlot(Mod, "Assets/Music/LastLight");
    }

    public override void Unload()
    {
        if (Main.dedServ) return;
        if (SkyManager.Instance[SkyKey] is OrchardSky sky)
            sky.Reset();
        OrchardPixelArt.ReleaseAll();
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || Main.gameMenu) return false;
        return OrchardSystem.Instance.LocalInRange;
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer) return;
        if (SkyManager.Instance[SkyKey] is not OrchardSky sky) return;
        bool want = isActive && BattleEffects.Options.ShowBattleSky;
        if (want == sky.Requested) return;
        if (want) SkyManager.Instance.Activate(SkyKey, player.Center);
        else SkyManager.Instance.Deactivate(SkyKey);
    }
}

/// <summary>
/// Sky-sized animated cursed gothic glass conservatory & canopy giant silhouette.
/// Renders baked 2x2 Terraria pixel-art gothic wings, a looming giant reaching through
/// shattered cracked glass cells, oxidized iron finials and overgrowth, ominous light shafts,
/// swaying thorn tendrils, Phase IV closing briar-iron jaws, and Victory golden dawn rays.
/// </summary>
internal sealed class OrchardSky : CustomSky
{
    private bool _active;
    private float _intensity;
    internal bool Requested => _active;

    public override void Activate(Vector2 position, params object[] args) => _active = true;
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; _intensity = 0f; }
    public override bool IsActive() => _active || _intensity > 0.004f;
    public override float GetCloudAlpha() => 1f - 0.72f * _intensity;

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu || !OrchardSystem.Instance.Active)
        {
            _active = false;
            _intensity = MathF.Max(0f, _intensity - 0.025f);
            return;
        }
        _intensity = MathHelper.Clamp(_intensity + (_active ? 0.018f : -0.02f), 0f, 1f);
    }

    public override Color OnTileColor(Color input)
    {
        var sys = OrchardSystem.Instance;
        if (_intensity <= 0.01f || !sys.Active) return input;
        Color tint = sys.Stage == OrchardStage.Victory
            ? new Color(245, 224, 178)
            : Color.Lerp(OrchardPalette.GlassDark, OrchardPalette.BlightMid, 0.32f);
        return Color.Lerp(input, Color.Lerp(input, tint, 0.45f), _intensity * 0.28f * sys.Fade);
    }

    public override void Draw(SpriteBatch sb, float minDepth, float maxDepth)
    {
        var sys = OrchardSystem.Instance;
        if (Main.dedServ || Main.gameMenu || _intensity <= 0.005f || !sys.Active) return;

        // Draw behind terrain/NPCs yet in front of far clouds (matching Vigil's depth band)
        const float targetDepth = 0.22f;
        if (minDepth > targetDepth || maxDepth <= targetDepth) return;

        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 120 || h < 120) return;

        if (!OrchardPixelArt.EnsureSkyReady()) return;

        float grid = h >= 1300 ? 4f : 2f;
        float k = _intensity * sys.Fade;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        // Horizontal parallax anchored around arena center
        float camOffset = (Main.screenPosition.X + w * 0.5f) - sys.Center.X;
        float px = MathHelper.Clamp(-camOffset * 0.032f, -w * 0.07f, w * 0.07f);
        float cx = w * 0.5f + px;

        // Escalating presence of the cursed conservatory across Intro -> P1..P4 -> Victory
        float loom = sys.Stage switch
        {
            OrchardStage.Intro => OrchardPx.SmoothStep(90f, OrchardSystem.IntroLength, sys.Tick) * 0.52f,
            OrchardStage.Victory => 1f - OrchardPx.SmoothStep(20f, 210f, sys.Tick) * 0.68f,
            _ => sys.Phase switch { 1 => 0.52f, 2 => 0.72f, 3 => 0.94f, _ => 1.0f }
        };

        // 1. Stepped atmospheric greenhouse sky haze (keeps lower arena clean & readable)
        DrawSkyVeil(sb, sys, w, h, k, loom);

        // 2. Distant parallax oxidized gothic conservatory wing pavilions
        DrawDistantWings(sb, sys, w, h, cx, px, k, loom, flash);

        // 3. Cursed Gothic Conservatory Dome + Canopy Giant Silhouette Reaching Through + Ominous Light
        DrawCursedConservatory(sb, sys, w, h, cx, k, loom, grid, reduced, flash);

        // 4. Drifting pollen, glass motes & Victory embers
        DrawSkySpores(sb, sys, w, h, k, loom, grid, reduced);
    }

    private static void DrawSkyVeil(SpriteBatch sb, OrchardSystem sys, int w, int h, float k, float loom)
    {
        bool win = sys.Stage == OrchardStage.Victory;
        bool exhaling = sys.BreathState == OrchardBreath.Exhale && sys.Phase >= 3;
        Color top = win
            ? new Color(64, 52, 34)
            : exhaling
                ? Color.Lerp(new Color(22, 16, 20), new Color(34, 22, 22), loom)
                : Color.Lerp(new Color(10, 20, 22), new Color(14, 28, 24), loom);
        Color mid = win
            ? new Color(192, 152, 88)
            : Color.Lerp(OrchardPixelArt.GlassDeep, OrchardPalette.BlightDark, loom * 0.58f);

        const int bands = 28;
        float maxY = h * 0.72f;
        float bandH = maxY / bands;
        float str = MathHelper.Lerp(0.46f, 0.78f, loom) * k;
        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float a = str * MathF.Pow(1f - v, 1.38f);
            if (a <= 0.01f) continue;
            Color c = Color.Lerp(top, mid, v * 0.78f) * a;
            sb.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle(0, (int)(i * bandH), w, (int)MathF.Ceiling(bandH) + 1), c);
        }
    }

    private static void DrawDistantWings(
        SpriteBatch sb, OrchardSystem sys, int w, int h, float cx, float px, float k, float loom, float flash)
    {
        Texture2D wingSkin = OrchardPixelArt.WingSkin;
        Texture2D wingGlow = OrchardPixelArt.WingGlow;
        if (wingSkin == null) return;

        bool win = sys.Stage == OrchardStage.Victory;
        bool ruptured = sys.BreathState == OrchardBreath.Ruptured;
        float unit = Math.Clamp(MathF.Min(w * 0.24f / OrchardPixelArt.WingW, h * 0.28f / OrchardPixelArt.WingH), 1.3f, 3.6f);
        unit *= MathHelper.Lerp(0.76f, 1.06f, loom);

        int dw = (int)MathF.Round(OrchardPixelArt.WingW * unit);
        int dh = (int)MathF.Round(OrchardPixelArt.WingH * unit);
        float baseY = h * MathHelper.Lerp(0.54f, 0.44f, loom);
        float pulse = 0.42f + 0.28f * MathF.Sin(sys.BreathPhase * 1.4f);

        Color tint = win
            ? new Color(186, 168, 134) * (0.64f * k)
            : Color.Lerp(new Color(138, 162, 152), new Color(172, 188, 168), loom) * (0.68f * k);
        Color glowCol = win ? OrchardPalette.FlameCore
            : ruptured ? OrchardPalette.MedicCyan
            : sys.BreathState == OrchardBreath.Exhale ? OrchardPalette.DangerCrimson
            : OrchardPalette.BlightBright;

        // Left distant gothic pavilion (slightly lower, deeper parallax)
        float lx = OrchardPx.Snap2(cx - w * 0.36f - px * 0.38f - dw * 0.5f);
        float ly = OrchardPx.Snap2(baseY - dh + h * 0.02f);
        var lRect = new Rectangle((int)lx, (int)ly, dw, dh);
        sb.Draw(wingSkin, lRect, null, tint, 0f, Vector2.Zero, SpriteEffects.None, 0f);
        if (wingGlow != null)
            sb.Draw(wingGlow, lRect, null, OrchardPx.Additive(glowCol, 0.34f * pulse * k * flash), 0f, Vector2.Zero, SpriteEffects.None, 0f);

        // Right distant gothic pavilion (mirrored & perched slightly higher for asymmetric ruined skyline)
        float rx = OrchardPx.Snap2(cx + w * 0.37f - px * 0.38f - dw * 0.5f);
        float ry = OrchardPx.Snap2(baseY - dh - h * 0.015f);
        var rRect = new Rectangle((int)rx, (int)ry, dw, dh);
        sb.Draw(wingSkin, rRect, null, tint * 0.94f, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally, 0f);
        if (wingGlow != null)
            sb.Draw(wingGlow, rRect, null, OrchardPx.Additive(glowCol, 0.38f * pulse * k * flash), 0f, Vector2.Zero, SpriteEffects.FlipHorizontally, 0f);
    }

    private static void DrawCursedConservatory(
        SpriteBatch sb, OrchardSystem sys, int w, int h, float cx, float k, float loom, float grid, bool reduced, float flash)
    {
        bool win = sys.Stage == OrchardStage.Victory;
        bool ruptured = sys.BreathState == OrchardBreath.Ruptured;
        bool exhaling = sys.BreathState == OrchardBreath.Exhale;
        bool inhaling = sys.BreathState == OrchardBreath.Inhale;

        // Organic breathing expansion/contraction driven by sys.BreathPhase & BreathState
        float breathAmp = sys.Phase >= 3 ? 1f : 0.42f;
        float stateBias = inhaling ? 0.085f : exhaling ? -0.055f : 0f;
        float breath = (MathF.Sin(sys.BreathPhase) * 0.048f + stateBias) * breathAmp;

        // Size conservatory generously across upper sky while keeping finial visible & arena floor clear
        float maxUnit = Math.Clamp(MathF.Min(w * 0.76f / OrchardPixelArt.DomeW, h * 0.45f / OrchardPixelArt.DomeH), 1.45f, 4.4f);
        float scaleFactor = MathHelper.Lerp(0.68f, 1.04f, loom) * (1f + breath);
        float unit = maxUnit * scaleFactor;

        int domeW = (int)MathF.Round(OrchardPixelArt.DomeW * unit);
        int domeH = (int)MathF.Round(OrchardPixelArt.DomeH * unit);
        float domeX = OrchardPx.Snap2(cx - domeW * 0.5f);
        float domeY = OrchardPx.Snap2(MathHelper.Lerp(h * 0.085f, h * 0.012f, loom) - breath * h * 0.025f);
        var domeRect = new Rectangle((int)domeX, (int)domeY, domeW, domeH);

        // Determine animated pulse accent color for ominous light, veins & giant core
        Color accentCol = win ? OrchardPalette.FlameCore
            : ruptured ? OrchardPalette.MedicCyan
            : exhaling ? OrchardPalette.DangerCrimson
            : inhaling ? OrchardPalette.BlightBright
            : OrchardPalette.DangerAmber;
        Color secondaryCol = win ? OrchardPalette.FlameMid
            : ruptured ? OrchardPalette.MedicCore
            : exhaling ? OrchardPalette.DangerAmber
            : OrchardPalette.BlightMid;

        float heartPulse = 0.55f + 0.45f * MathF.Sin(sys.BreathPhase * 2.1f);
        float glowStrength = (0.35f + 0.65f * flash) * k;

        // ---------------------------------------------------------------------
        // LAYER 1: Ominous Diagonal Light Shafts & Backlit Canopy Heart-Glow
        // ---------------------------------------------------------------------
        DrawOminousLightShafts(sb, sys, domeRect, accentCol, secondaryCol, k, loom, grid, reduced, flash);

        // Soft pulsing backlit core inside the dome behind the frosted glass
        float backGlowW = domeW * (0.44f + 0.08f * heartPulse);
        float backGlowH = domeH * (0.56f + 0.06f * heartPulse);
        float backY = domeY + domeH * 0.24f;
        int haloBands = reduced ? 4 : 7;
        for (int i = 0; i < haloBands; i++)
        {
            float frac = 1f - i / (float)haloBands;
            float bw = backGlowW * frac;
            float bh = backGlowH * frac;
            float a = (0.045f + 0.045f * loom) * (0.55f + 0.45f * heartPulse) * glowStrength;
            OrchardPx.ScreenRect(sb, cx - bw * 0.5f, backY + (backGlowH - bh) * 0.5f, bw, bh,
                OrchardPx.Additive(accentCol, a), grid * 2f);
        }

        // ---------------------------------------------------------------------
        // LAYER 2: GIANT SILHOUETTE LOOMING INSIDE THE CANOPY (behind the glass!)
        // ---------------------------------------------------------------------
        Texture2D giantSkin = OrchardPixelArt.GiantSkin;
        Texture2D giantGlow = OrchardPixelArt.GiantGlow;
        if (giantSkin != null)
        {
            float giantVis = win
                ? MathHelper.Clamp(1f - OrchardPx.SmoothStep(15f, 150f, sys.Tick), 0f, 1f)
                : MathHelper.Lerp(0.45f, 0.96f, loom);
            if (giantVis > 0.02f)
            {
                float heaveY = MathF.Sin(sys.BreathPhase - 0.5f) * unit * 4.5f
                    + (exhaling ? unit * 5.5f : inhaling ? -unit * 4f : 0f)
                    + (ruptured ? -unit * 7f : 0f);
                float swayX = MathF.Sin(sys.BreathPhase * 0.5f) * unit * 3.5f;
                float gScale = unit * MathHelper.Lerp(0.86f, 1.06f, loom);
                int gw = (int)MathF.Round(OrchardPixelArt.GiantW * gScale);
                int gh = (int)MathF.Round(OrchardPixelArt.GiantH * gScale);
                float gx = OrchardPx.Snap2(cx - gw * 0.5f + swayX - unit * 4f);
                float gy = OrchardPx.Snap2(domeY + domeH * 0.17f + heaveY);
                var gRect = new Rectangle((int)gx, (int)gy, gw, gh);

                sb.Draw(giantSkin, gRect, Color.White * (giantVis * k));
                if (giantGlow != null)
                {
                    float gPulse = (0.48f + 0.52f * heartPulse) * (exhaling ? 1.25f : 1f);
                    sb.Draw(giantGlow, gRect, OrchardPx.Additive(accentCol, MathHelper.Clamp(0.68f * gPulse * giantVis * glowStrength, 0f, 1f)));
                }
            }
        }

        // ---------------------------------------------------------------------
        // LAYER 3: OXIDIZED GOTHIC GLASS CONSERVATORY DOME (Semi-transparent panes + Crisp Iron)
        // ---------------------------------------------------------------------
        Color domeTint = win
            ? Color.Lerp(Color.White, new Color(255, 224, 162), OrchardPx.SmoothStep(0f, 120f, sys.Tick) * 0.55f)
            : Color.White;
        sb.Draw(OrchardPixelArt.DomeSkin, domeRect, domeTint * k);

        if (OrchardPixelArt.DomeGlow != null)
        {
            float veinAlpha = MathHelper.Lerp(0.32f, 0.88f, loom) * (0.58f + 0.42f * heartPulse) * glowStrength;
            if (ruptured) veinAlpha = MathF.Min(1f, veinAlpha * 1.35f);
            sb.Draw(OrchardPixelArt.DomeGlow, domeRect, OrchardPx.Additive(accentCol, veinAlpha));
        }

        // ---------------------------------------------------------------------
        // LAYER 4: GIANT CLAWS REACHING THROUGH THE SHATTERED CANOPY BREACHES!
        // ---------------------------------------------------------------------
        Texture2D clawSkin = OrchardPixelArt.ClawSkin;
        Texture2D clawGlow = OrchardPixelArt.ClawGlow;
        float clawReach = win
            ? MathHelper.Clamp(1f - OrchardPx.SmoothStep(10f, 110f, sys.Tick), 0f, 1f)
            : sys.Stage == OrchardStage.Intro
                ? OrchardPx.SmoothStep(340f, OrchardSystem.IntroLength, sys.Tick) * 0.35f
                : sys.Phase switch { 1 => 0.38f, 2 => 0.72f, 3 => 0.96f, _ => 1.08f };

        if (clawSkin != null && clawReach > 0.05f)
        {
            float flex = MathF.Sin(sys.BreathPhase * 1.15f) * 0.08f + (exhaling ? 0.14f : ruptured ? -0.18f : 0f);
            float reachDrop = (exhaling ? 10f : inhaling ? -5f : 0f) * unit * 0.5f;
            float clawAlpha = MathHelper.Clamp(clawReach * 1.2f, 0f, 1f) * k;

            // Right colossal claw bursting OUT through the Main Right Shattered Breach (x ≈ 64%, y ≈ 46%)
            Vector2 rAnchor = new(
                OrchardPx.Snap2(domeX + domeW * 0.625f),
                OrchardPx.Snap2(domeY + domeH * 0.455f + reachDrop));
            float rScale = (unit / OrchardPixelArt.BakeScale) * MathHelper.Lerp(0.74f, 1.06f, MathHelper.Clamp(clawReach, 0f, 1f));
            Vector2 rOrigin = new(14f * OrchardPixelArt.BakeScale, 12f * OrchardPixelArt.BakeScale);
            float rRot = -0.06f + flex;
            sb.Draw(clawSkin, rAnchor, null, Color.White * clawAlpha, rRot, rOrigin, rScale, SpriteEffects.None, 0f);
            if (clawGlow != null)
                sb.Draw(clawGlow, rAnchor, null, OrchardPx.Additive(accentCol, 0.78f * heartPulse * clawAlpha * (0.45f + 0.55f * flash)),
                    rRot, rOrigin, rScale, SpriteEffects.None, 0f);

            // Left colossal claw gripping the broken Left-Low Breach / Eaves (mirrored, smaller stagger)
            if (sys.Phase >= 2 || sys.Stage == OrchardStage.Victory)
            {
                Vector2 lAnchor = new(
                    OrchardPx.Snap2(domeX + domeW * 0.285f),
                    OrchardPx.Snap2(domeY + domeH * 0.565f + reachDrop * 0.7f));
                float lScale = rScale * 0.88f;
                Vector2 lOrigin = new((OrchardPixelArt.ClawW - 14f) * OrchardPixelArt.BakeScale, 12f * OrchardPixelArt.BakeScale);
                float lRot = 0.08f - flex * 0.85f;
                sb.Draw(clawSkin, lAnchor, null, Color.White * (clawAlpha * 0.95f), lRot, lOrigin, lScale, SpriteEffects.FlipHorizontally, 0f);
                if (clawGlow != null)
                    sb.Draw(clawGlow, lAnchor, null, OrchardPx.Additive(accentCol, 0.68f * heartPulse * clawAlpha * (0.45f + 0.55f * flash)),
                        lRot, lOrigin, lScale, SpriteEffects.FlipHorizontally, 0f);
            }
        }

        // ---------------------------------------------------------------------
        // LAYER 5: Animated Hanging Thorn-Tendrils & Draped Vine Curtains
        // ---------------------------------------------------------------------
        DrawHangingTendrils(sb, sys, domeRect, accentCol, k, loom, grid, reduced, flash);

        // ---------------------------------------------------------------------
        // LAYER 6: Phase IV Annihilation Jaws — Articulated Gothic Iron & Briar Pincer Arches
        // ---------------------------------------------------------------------
        if (sys.Phase >= 4 && sys.Stage == OrchardStage.Combat && sys.AnnihilationMax > 0)
            DrawAnnihilationJaws(sb, sys, w, h, domeY, k, grid, reduced, flash);

        // ---------------------------------------------------------------------
        // LAYER 7: Inhale Upward Suction Filaments (clear Phase III-IV breath read!)
        // ---------------------------------------------------------------------
        if (inhaling && sys.Phase >= 3 && !reduced)
        {
            float rimY = domeY + domeH * 0.76f;
            for (int i = 0; i < 10; i++)
            {
                float u = -0.68f + 1.36f * (i / 9f);
                float rise = ((Main.GameUpdateCount * 3.4f + i * 27f) % 136f) / 136f;
                float x = cx + u * domeW * 0.36f * (1f - rise * 0.52f);
                float y = rimY + (1f - rise) * h * 0.24f;
                float a = MathF.Sin(rise * MathHelper.Pi) * 0.62f * k * (0.5f + 0.5f * flash);
                OrchardPx.ScreenRect(sb, x, y, grid, grid * 7f, OrchardPx.Additive(OrchardPalette.BlightBright, a), grid);
            }
        }
    }

    private static void DrawOminousLightShafts(
        SpriteBatch sb, OrchardSystem sys, Rectangle domeRect, Color accent, Color secondary,
        float k, float loom, float grid, bool reduced, float flash)
    {
        bool win = sys.Stage == OrchardStage.Victory;
        int shafts = win ? (reduced ? 3 : 6) : (reduced ? 2 : 4);
        float dawn = win ? OrchardPx.SmoothStep(0f, 110f, sys.Tick) : 0f;
        float sway = MathF.Sin(sys.BreathPhase * 0.7f) * 14f;

        for (int i = 0; i < shafts; i++)
        {
            // Anchor shafts at the cupola lantern and shattered glass breaches
            float srcU = win
                ? 0.22f + 0.56f * (i / MathF.Max(1f, shafts - 1f))
                : i switch { 0 => 0.50f, 1 => 0.68f, 2 => 0.29f, _ => 0.41f };
            float srcV = i == 0 ? 0.20f : (i == 1 ? 0.46f : 0.62f);

            Vector2 p0 = new(domeRect.X + domeRect.Width * srcU, domeRect.Y + domeRect.Height * srcV);
            float slant = (srcU - 0.5f) * domeRect.Width * 0.48f + sway * (i % 2 == 0 ? 1f : -0.7f);
            float reach = win ? domeRect.Height * 1.85f : domeRect.Height * MathHelper.Lerp(0.75f, 1.35f, loom);
            Vector2 p1 = new(p0.X + slant, p0.Y + reach);

            float pulse = 0.65f + 0.35f * MathF.Sin(sys.BreathPhase * 1.6f + i * 1.7f);
            float alpha = win
                ? (0.14f + 0.16f * dawn) * k * (0.45f + 0.55f * flash)
                : (0.06f + 0.08f * loom) * pulse * k * (0.45f + 0.55f * flash);

            Color c = (i % 2 == 0) ? accent : secondary;
            float width = (win ? 26f : 18f) * (grid * 0.5f);
            OrchardPx.ScreenSegment(sb, p0, p1, width, OrchardPx.Additive(c, alpha), grid);
            OrchardPx.ScreenSegment(sb, p0, Vector2.Lerp(p0, p1, 0.72f), width * 0.42f,
                OrchardPx.Additive(c, alpha * 1.25f), grid);
        }
    }

    private static void DrawHangingTendrils(
        SpriteBatch sb, OrchardSystem sys, Rectangle domeRect, Color accent,
        float k, float loom, float grid, bool reduced, float flash)
    {
        // Anchored organically along broken eaves and shattered breaches (kept above arena floor!)
        float[] anchorU = reduced
            ? new[] { 0.18f, 0.34f, 0.66f, 0.82f }
            : new[] { 0.13f, 0.24f, 0.35f, 0.56f, 0.68f, 0.78f, 0.88f };
        int segs = reduced ? 6 : 9;
        float t = Main.GameUpdateCount * 0.036f;

        for (int i = 0; i < anchorU.Length; i++)
        {
            float u = anchorU[i];
            float rootX = domeRect.X + domeRect.Width * u;
            float rootY = domeRect.Y + domeRect.Height * (u > 0.6f && u < 0.76f ? 0.64f : 0.76f);
            float len = domeRect.Height * (0.20f + OrchardPx.Hash01(i * 53 + 7) * 0.22f) * MathHelper.Lerp(0.6f, 1.05f, loom);
            float phase = t + i * 1.45f;

            Vector2 prev = new(rootX, rootY);
            for (int s = 1; s <= segs; s++)
            {
                float q = s / (float)segs;
                float curve = MathF.Sin(phase - q * 4.4f) * (6f + 12f * q);
                float drift = (u - 0.5f) * 14f * q * q;
                Vector2 cur = new(rootX + curve + drift, rootY + len * q);
                float thick = MathF.Max(grid, grid * (2.6f - 1.7f * q));

                OrchardPx.ScreenSegment(sb, prev, cur, thick + grid * 1.5f, OrchardPixelArt.Ink * (0.88f * k), grid);
                Color segCol = (s % 3 == 0) ? OrchardPixelArt.LeafDark : OrchardPixelArt.BarkDark;
                OrchardPx.ScreenSegment(sb, prev, cur, thick, segCol * (0.92f * k), grid);

                // Jagged pixel thorn barb every 3rd joint
                if (s % 3 == 1 && s < segs)
                {
                    float side = ((i + s) % 2 == 0) ? 1f : -1f;
                    Vector2 barb = cur + new Vector2(side * grid * 4.5f, grid * 2f);
                    OrchardPx.ScreenSegment(sb, cur, barb, grid * 2f, OrchardPixelArt.Ink * (0.85f * k), grid);
                    OrchardPx.ScreenSegment(sb, cur, barb, grid, OrchardPixelArt.LeafMid * (0.88f * k), grid);
                }

                if (s == segs)
                {
                    // Pulsing glowing sap-droplet tip
                    float p = 0.55f + 0.45f * MathF.Sin(sys.BreathPhase * 2f + i);
                    OrchardPx.ScreenRect(sb, cur.X - grid, cur.Y - grid, grid * 2f, grid * 2f,
                        OrchardPx.Additive(accent, 0.78f * p * k * (0.45f + 0.55f * flash)), grid);
                }
                prev = cur;
            }
        }
    }

    private static void DrawAnnihilationJaws(
        SpriteBatch sb, OrchardSystem sys, int w, int h, float domeY, float k, float grid, bool reduced, float flash)
    {
        float urgency = 1f - MathHelper.Clamp(sys.AnnihilationTicks / (float)sys.AnnihilationMax, 0f, 1f);
        float jawReach = MathHelper.Lerp(w * 0.05f, w * 0.22f, urgency);
        float jawBotY = domeY + h * MathHelper.Lerp(0.32f, 0.58f, urgency);
        float pulse = 0.6f + 0.4f * MathF.Sin(Main.GameUpdateCount * (0.12f + urgency * 0.16f));
        Color veinCol = Color.Lerp(OrchardPalette.DangerAmber, OrchardPalette.DangerCrimson, urgency);

        int segs = reduced ? 5 : 8;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 p0 = new(side < 0 ? -grid * 4f : w + grid * 4f, domeY + h * 0.06f);
            Vector2 p1 = new(side < 0 ? jawReach * 0.82f : w - jawReach * 0.82f, domeY + (jawBotY - domeY) * 0.42f);
            Vector2 p2 = new(side < 0 ? jawReach * 1.38f : w - jawReach * 1.38f, jawBotY);

            Vector2 prev = p0;
            for (int s = 1; s <= segs; s++)
            {
                float t = s / (float)segs;
                float u = 1f - t;
                Vector2 cur = u * u * p0 + 2f * u * t * p1 + t * t * p2;
                float thick = grid * MathHelper.Lerp(8.5f, 3.2f, t);

                OrchardPx.ScreenSegment(sb, prev, cur, thick + grid * 3f, OrchardPixelArt.Ink * (0.92f * k), grid);
                OrchardPx.ScreenSegment(sb, prev, cur, thick, OrchardPixelArt.IronDark * (0.94f * k), grid);
                OrchardPx.ScreenSegment(sb, prev, cur, thick * 0.45f, OrchardPixelArt.BarkMid * (0.85f * k), grid);
                OrchardPx.ScreenSegment(sb, prev, cur, grid * 1.5f,
                    OrchardPx.Additive(veinCol, (0.45f + 0.50f * urgency) * pulse * k * (0.45f + 0.55f * flash)), grid);

                // Inward-facing jagged gothic wrought-iron teeth biting toward center!
                if (s >= 2 && s < segs)
                {
                    Vector2 tooth = cur + new Vector2(-side * grid * (6f + (s % 2) * 3.5f), grid * 3.5f);
                    OrchardPx.ScreenSegment(sb, cur, tooth, grid * 3.5f, OrchardPixelArt.Ink * (0.92f * k), grid);
                    OrchardPx.ScreenSegment(sb, cur, tooth, grid * 1.6f, OrchardPixelArt.IronLight * (0.88f * k), grid);
                    OrchardPx.ScreenRect(sb, tooth.X - grid, tooth.Y - grid, grid * 2f, grid * 2f,
                        OrchardPx.Additive(veinCol, 0.8f * pulse * k * flash), grid);
                }
                prev = cur;
            }
        }
    }

    private static void DrawSkySpores(
        SpriteBatch sb, OrchardSystem sys, int w, int h, float k, float loom, float grid, bool reduced)
    {
        int count = reduced ? 14 : 34;
        float t = Main.GameUpdateCount;
        bool win = sys.Stage == OrchardStage.Victory;
        for (int i = 0; i < count; i++)
        {
            float hx = OrchardPx.Hash01(i * 73 + 11);
            float hy = OrchardPx.Hash01(i * 131 + 29);
            float dirY = sys.BreathState == OrchardBreath.Inhale ? -1.35f : 0.85f;
            float x = (hx * w + MathF.Sin(t * 0.015f + i) * 18f + w) % w;
            float yFrac = (hy + dirY * t / (520f + (i % 7) * 45f) + 10f) % 1f;
            float y = yFrac * h * 0.66f;
            float alpha = MathF.Sin(yFrac * MathHelper.Pi) * (0.35f + 0.35f * loom) * k;
            Color col = win ? OrchardPalette.FlameCore
                : (i % 5 == 0 ? OrchardPalette.DangerAmber
                    : i % 5 == 1 ? OrchardPixelArt.GlassGlint
                    : OrchardPalette.BlightBright);
            float sz = (i % 6 == 0) ? grid * 2f : grid;
            OrchardPx.ScreenRect(sb, x, y, sz, sz, col * alpha, grid);
        }
    }
}
