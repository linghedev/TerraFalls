using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Activates the Velvet Nave custom sky while the encounter is active nearby.
/// Introduces zero custom audio or music; respects BattleEffects.Options.ShowBattleSky.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class VelvetScene : ModSceneEffect
{
    internal const string SkyKey = "Warhammer40kMod:VelvetSky";

    public override SceneEffectPriority Priority => SceneEffectPriority.BossMedium;

    public override void Load()
    {
        if (Main.dedServ) return;
        SkyManager.Instance[SkyKey] = new VelvetSky();
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            VelvetGlass.Release();
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || Main.gameMenu || player.whoAmI != Main.myPlayer)
            return false;
        return VelvetSystem.Instance.IsInLocalRenderRange();
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || SkyManager.Instance[SkyKey] is not VelvetSky sky)
            return;
        bool want = isActive && BattleEffects.Options.ShowBattleSky;
        if (want == sky.Requested) return;
        if (want) SkyManager.Instance.Activate(SkyKey, player.Center);
        else SkyManager.Instance.Deactivate(SkyKey);
    }
}

/// <summary>
/// Sky-sized Living Rose Window & obsidian sonic cathedral parallax sky.
/// Pure runtime 2x2 pixel blocks & lines; zero Begin/End; zero heap allocation.
/// </summary>
internal sealed class VelvetSky : CustomSky
{
    private bool _active;
    private float _intensity;
    internal bool Requested => _active;

    public override void Activate(Vector2 position, params object[] args) => _active = true;
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; _intensity = 0f; }
    public override bool IsActive() => _active || _intensity > 0.005f;
    public override float GetCloudAlpha() => 1f - 0.72f * _intensity;

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu || !VelvetSystem.Instance.Active)
        {
            _active = false;
        }
        _intensity = MathHelper.Clamp(_intensity + (_active ? 0.025f : -0.025f), 0f, 1f);
        if (!_active && _intensity <= 0.005f) Reset();
    }

    public override Color OnTileColor(Color input)
    {
        float k = 0.22f * _intensity;
        return Color.Lerp(input, Color.Lerp(input, VelvetPalette.VelvetMid, 0.45f), k);
    }

    public override void Draw(SpriteBatch sb, float minDepth, float maxDepth)
    {
        if (_intensity <= 0.005f || Main.gameMenu) return;
        const float targetDepth = 0.14f;
        if (minDepth > targetDepth || maxDepth <= targetDepth) return;

        var sys = VelvetSystem.Instance;
        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        float k = _intensity * MathHelper.Clamp(sys.VisualFade, 0.05f, 1f);
        float step = h >= 1350 ? 4f : 2f;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        // 1. Stepped obsidian-indigo cathedral twilight veil (rich depth, clean foreground contrast)
        const int bands = 32;
        float veilH = h * 0.78f;
        float bandH = veilH / bands;
        Color topTint = new(10, 8, 22);
        Color lowTint = new(44, 22, 74);
        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float a = (0.74f - 0.16f * sys.SpaceStrain * 0.2f) * MathF.Pow(1f - v, 1.12f) * k;
            Color c = Color.Lerp(topTint, lowTint, v * 0.88f) * a;
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, (int)(i * bandH), w, (int)bandH + 1), c);
        }

        // 2. Distant gothic nave buttress & twin-lancet spire parallax silhouettes along lower skyline
        float parallax = MathHelper.Clamp(((Main.screenPosition.X + w * 0.5f) - sys.ArenaCenter.X) * -0.04f, -w * 0.1f, w * 0.1f);
        int spires = reduced ? 6 : 10;
        float baseY = h * 0.78f;
        for (int i = 0; i < spires; i++)
        {
            float sx = ((i + 0.5f) / spires) * w + parallax * (i % 2 == 0 ? 0.55f : 1.05f);
            float sh = h * (0.17f + (i % 3) * 0.065f);
            float sw = step * (10f + (i % 2) * 5f);
            Color sil = VelvetPalette.InkDark * (0.62f * k);
            Color rim = VelvetPalette.VelvetDark * (0.56f * k);

            // Main cathedral pier & stepped gothic pinnacle
            VelvetArt.ScreenBox(sb, sx - sw * 0.5f, baseY - sh, sw, sh, sil, step);
            VelvetArt.ScreenBox(sb, sx - sw * 0.32f, baseY - sh - step * 6f, sw * 0.64f, step * 6f, rim, step);
            VelvetArt.ScreenBox(sb, sx - sw * 0.16f, baseY - sh - step * 13f, sw * 0.32f, step * 7f, rim, step);
            VelvetArt.ScreenBox(sb, sx - step * 0.5f, baseY - sh - step * 18f, step, step * 5f, VelvetPalette.BrassDark * (0.50f * k), step);

            // Muted tall gothic lancet window slit inside wider piers
            if (i % 2 == 1)
            {
                Color winCol = (i % 4 == 1 ? new Color(110, 210, 240) : VelvetPalette.RoseDeep) * (0.34f * k * flash);
                VelvetArt.ScreenBox(sb, sx - step, baseY - sh * 0.72f, step * 2f, sh * 0.30f, winCol, step);
            }
        }

        // 3. Sky-Sized Living Stained-Glass Rose Window & Colossal Veiled Visage (Phase II hint -> III & IV bloom)
        float bloom = sys.RoseBloom;
        if (bloom <= 0.02f) return;

        Vector2 roseCenter = new(
            MathF.Floor((w * 0.50f + parallax * 0.45f) / step) * step,
            MathF.Floor(MathHelper.Clamp(h * 0.30f, 118f, h * 0.36f) / step) * step);
        float maxR = MathHelper.Clamp(Math.Min(w * 0.24f, h * 0.34f), 96f, 256f) * bloom;
        float rot = sys.RoseRotation;
        bool shattered = sys.GrandStrikeFired || sys.Phase == VelvetPhase.Won;
        float splitGap = shattered
            ? MathHelper.Lerp(0f, 38f, VelvetConst.SmoothStep(0f, 50f, sys.GrandStrikeTick + (sys.Phase == VelvetPhase.Won ? 60 : 0)))
            : 0f;

        VelvetGlass.DrawRoseSky(sb, sys, roseCenter, maxR, rot, bloom, k, step, reduced, flash, shattered, splitGap);
    }
}

/// <summary>
/// Client-only interface & lighting coordinator for Module Velvet.
/// Draws world-space tactical overlays in InterfaceScaleType.Game and thematic HUD /
/// Phase III-IV space-distortion frame in InterfaceScaleType.UI — zero Begin/End!
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class VelvetHud : ModSystem
{
    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        var sys = VelvetSystem.Instance;
        if (!sys.IsInLocalRenderRange() || !BattleEffects.Options.ShowBattleSky)
            return;

        float k = sys.VisualFade * 0.62f;
        tileColor = Color.Lerp(tileColor, new Color(138, 114, 166), k);
        backgroundColor = Color.Lerp(backgroundColor, new Color(34, 18, 56), k);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int healthIdx = layers.FindIndex(l => l.Name == "Vanilla: Entity Health Bars");
        if (healthIdx < 0) healthIdx = 0;
        layers.Insert(healthIdx, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Velvet Field",
            DrawWorldLayer,
            InterfaceScaleType.Game));

        int mouseIdx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (mouseIdx < 0) mouseIdx = layers.Count;
        layers.Insert(mouseIdx, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Velvet HUD",
            DrawUiLayer,
            InterfaceScaleType.UI));
    }

    private static bool DrawWorldLayer()
    {
        var sys = VelvetSystem.Instance;
        if (!sys.Active || Main.gameMenu) return true;
        VelvetArt.DrawWorldOverlay(Main.spriteBatch, sys);
        return true;
    }

    private static bool DrawUiLayer()
    {
        var sys = VelvetSystem.Instance;
        if (!sys.Active || Main.gameMenu || Main.hideUI || Main.mapFullscreen || Main.ingameOptionsWindow)
            return true;
        if (!sys.IsInLocalRenderRange())
            return true;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw < 420 || sh < 300) return true;

        SpriteBatch sb = Main.spriteBatch;

        // 1. Subtle Phase III/IV thematic space-distortion frame brackets (no input or permanent UI change!)
        if (sys.SpaceStrain > 0.06f)
            DrawSpaceDistortionFrame(sb, sw, sh, sys.SpaceStrain * sys.VisualFade, sys.TotalAge);

        // Suppress status card while player has inventory or chat open so we never obstruct UI
        if (Main.playerInventory || Main.drawingPlayerChat)
            return true;

        Player lp = Main.LocalPlayer;
        bool outside = !sys.IsPlayerNearby(lp) && !sys.Ending;

        // 2. Compact Velvet Encounter HUD (anchored bottom-left above chat margin, clear of boss bar)
        int cardW = Math.Clamp(sw / 4, 266, 344);
        int cardH = sys.Phase is VelvetPhase.Phase4 or VelvetPhase.ToPhase4 ? 86 : 68;
        int x = 18;
        int y = BattleControls.Top(sh);

        Color accent = outside ? VelvetPalette.RoseHot
            : sys.GrandStrikeFired ? VelvetPalette.LanceGold
            : sys.Phase is VelvetPhase.Phase4 or VelvetPhase.ToPhase4 ? VelvetPalette.RoseHot
            : sys.Phase is VelvetPhase.Phase3 or VelvetPhase.ToPhase3 ? VelvetPalette.VelvetBright
            : VelvetPalette.BrassLight;

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, cardW, cardH), accent, MathHelper.Clamp(sys.VisualFade + 0.25f, 0f, 1f));

        int left = x + 12;
        int inner = cardW - 24;

        // Header line: Encounter Title + Phase Pips (I II III IV) or Phase IV Countdown!
        string title = Words.Text("Ascension.Velvet.Title");
        TacticalChrome.FittedText(sb, title, new Vector2(left, y + 15), TacticalChrome.GoldText, inner - 76, 16, 0.80f);

        if (sys.Phase is VelvetPhase.ToPhase4 or VelvetPhase.Phase4 && !sys.GrandStrikeFired)
        {
            int sec = Math.Max(0, (sys.CountdownTicks + 59) / 60);
            Color tCol = sec <= 10 ? VelvetPalette.RoseHot : VelvetPalette.SafeGold;
            TacticalChrome.FittedText(sb, $"{sec / 60}:{sec % 60:00}", new Vector2(x + cardW - 12, y + 15), tCol, 64, 17, 0.86f, 0.5f, 1f);
        }
        else
        {
            DrawPhasePips(sb, x + cardW - 12, y + 11, sys.Phase);
        }

        // Objective / tip line
        string tip;
        if (outside)
        {
            string arrow = lp.Center.X < sys.ArenaCenter.X ? ">" : "<";
            int distTiles = (int)MathF.Ceiling(lp.Distance(sys.ArenaCenter) / 16f);
            int graceSec = Math.Max(0, (VelvetConst.WithdrawalLimit - sys.AwayTicks + 59) / 60);
            tip = Words.Text("Ascension.Velvet.HudReturn", arrow, distTiles, graceSec);
        }
        else
        {
            tip = sys.Status(lp, 0);
        }
        TacticalChrome.FittedText(sb, tip, new Vector2(left, y + 34), accent, inner, 15, 0.74f, 0.48f);

        // Visual Rhythm Metronome / Phase Gauge bar
        if (sys.Phase is VelvetPhase.ToPhase4 or VelvetPhase.Phase4 && !sys.GrandStrikeFired)
        {
            // Countdown bar + 3 Seal notches
            float countRatio = sys.CountdownTicks / (float)VelvetConst.AnnihilationMaxTicks;
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 48, inner, 8), countRatio,
                countRatio < 0.25f ? VelvetPalette.RoseHot : VelvetPalette.VelvetBright);

            // Silencer Beacon charge bar + seal status text
            float beaconRatio = sys.BeaconActive ? sys.BeaconCharge / 100f : 0f;
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 60, inner, 8), beaconRatio, VelvetPalette.LanceGold);

            string sealLabel = Words.Text("Ascension.Velvet.HudSeals", sys.SealsBroken, VelvetConst.TotalSeals);
            TacticalChrome.FittedText(sb, sealLabel, new Vector2(left, y + 74), VelvetPalette.LanceCore, inner, 13, 0.66f, 0.45f);
        }
        else
        {
            // Visual spatial rhythm beat bar (100% playable without sound!)
            float beatFrac = (sys.TotalAge % VelvetConst.BeatPeriodTicks) / (float)VelvetConst.BeatPeriodTicks;
            float barVal = sys.Phase == VelvetPhase.Intro ? sys.PhaseTick / (float)VelvetConst.IntroDuration
                : sys.Phase == VelvetPhase.Phase2 && sys.ChoirSurgeCharge > 0 ? sys.ChoirSurgeCharge / 240f
                : beatFrac;
            Color barCol = sys.Phase == VelvetPhase.Phase2 && sys.ChoirSurgeCharge > 0 ? VelvetPalette.RoseHot
                : sys.GrandStrikeFired ? VelvetPalette.LanceGold
                : VelvetPalette.SafeMint;
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 50, inner, 8), barVal, barCol);
        }

        return true;
    }

    private static void DrawPhasePips(SpriteBatch sb, int rightX, int y, VelvetPhase phase)
    {
        int current = phase switch
        {
            VelvetPhase.Phase1 => 1,
            VelvetPhase.ToPhase2 or VelvetPhase.Phase2 => 2,
            VelvetPhase.ToPhase3 or VelvetPhase.Phase3 => 3,
            VelvetPhase.ToPhase4 or VelvetPhase.Phase4 or VelvetPhase.Won => 4,
            _ => 0
        };
        for (int i = 0; i < 4; i++)
        {
            int px = rightX - (4 - i) * 14;
            bool lit = (i + 1) <= current;
            Color c = (i + 1) == current ? VelvetPalette.RoseHot : lit ? VelvetPalette.BrassLight : VelvetPalette.VelvetDark;
            TacticalChrome.Px(sb, px, y, 10, 8, VelvetPalette.InkDark);
            TacticalChrome.Px(sb, px + 2, y + 2, 6, 4, c);
        }
    }

    private static void DrawSpaceDistortionFrame(SpriteBatch sb, int sw, int sh, float strain, int age)
    {
        float flash = BattleEffects.Flash;
        float a = MathHelper.Clamp(strain * (BattleEffects.Reduced ? 0.35f : 0.68f) * flash, 0f, 0.72f);
        int arm = 36;
        int drift = BattleEffects.Reduced ? 0 : (int)(MathF.Sin(age * 0.08f) * 4f * strain) & ~1;
        Color outer = VelvetPalette.VelvetMid * a;
        Color hot = VelvetPalette.RoseHot * (a * 0.85f);

        // Four stained-glass prism corner brackets (keeps center gameplay completely unobstructed!)
        // Top-left
        TacticalChrome.Px(sb, 8 + drift, 8, arm, 4, outer);
        TacticalChrome.Px(sb, 8 + drift, 8, 4, arm, outer);
        TacticalChrome.Px(sb, 14 + drift, 14, arm / 2, 2, hot);
        // Top-right
        TacticalChrome.Px(sb, sw - 8 - arm - drift, 8, arm, 4, outer);
        TacticalChrome.Px(sb, sw - 12 - drift, 8, 4, arm, outer);
        TacticalChrome.Px(sb, sw - 14 - arm / 2 - drift, 14, arm / 2, 2, hot);
        // Bottom-left
        TacticalChrome.Px(sb, 8 - drift, sh - 12, arm, 4, outer);
        TacticalChrome.Px(sb, 8 - drift, sh - 8 - arm, 4, arm, outer);
        TacticalChrome.Px(sb, 14 - drift, sh - 16, arm / 2, 2, hot);
        // Bottom-right
        TacticalChrome.Px(sb, sw - 8 - arm + drift, sh - 12, arm, 4, outer);
        TacticalChrome.Px(sb, sw - 12 + drift, sh - 8 - arm, 4, arm, outer);
        TacticalChrome.Px(sb, sw - 14 - arm / 2 + drift, sh - 16, arm / 2, 2, hot);
    }
}

/// <summary>
/// Boss-specific map icon for the Velvet Nave arena &amp; Faceless Cantor (respects map fog, offscreen clip &amp; scale).
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class VelvetMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = VelvetSystem.Instance;
        if (Main.gameMenu || sys == null || !sys.Active || sys.Ending) return;

        NPC boss = sys.Boss;
        Vector2 worldPos = boss?.Center ?? sys.ArenaCenter;
        BastionCartography.DrawDomainMarker(
            ref context,
            ref text,
            BastionDomainIcon.Velvet,
            worldPos,
            sys.ArenaCenter,
            VelvetConst.ArenaRadius + 440f,
            "Ascension.Velvet.Title",
            boss);
    }
}
