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
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

[Autoload(Side = ModSide.Client)]
public sealed class RefractionSceneEffect : ModSceneEffect
{
    internal const string SkyKey = "Warhammer40kMod:RefractionSky";
    private int _musicCalm;
    private int _musicClimax;

    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;

    public override int Music
    {
        get
        {
            var stage = RefractionSystem.Current.State.Stage;
            return stage is RefractionStage.Phase3 or RefractionStage.Phase4 ? _musicClimax : _musicCalm;
        }
    }

    public override void Load()
    {
        if (Main.dedServ) return;
        SkyManager.Instance[SkyKey] = new RefractionSky();
        _musicCalm = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Vigil");
        _musicClimax = MusicLoader.GetMusicSlot(Mod, "Assets/Music/LastLight");
    }

    public override void Unload()
    {
        if (Main.dedServ) return;
        if (SkyManager.Instance[SkyKey] is RefractionSky sky)
            sky.Reset();
        RefractionOrrery.Release();
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || Main.gameMenu || player.whoAmI != Main.myPlayer) return false;
        return RefractionSystem.Current.IsLocalInVisualRange();
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer) return;
        if (SkyManager.Instance[SkyKey] is not RefractionSky sky) return;
        bool want = isActive && BattleEffects.Options.ShowBattleSky;
        if (want == sky.Requested) return;
        if (want) SkyManager.Instance.Activate(SkyKey, player.Center);
        else SkyManager.Instance.Deactivate(SkyKey);
    }
}

/// <summary>
/// CustomSky delegating the Refraction domain sky dome, runic parallax ticking observatory,
/// colossal eldritch celestial telescope-orrery &amp; ominous fractal eye, layered refracted shards,
/// and Phase IV Allied Orbital Prism Relay vessel to RefractionOrrery (zero Begin/End).
/// </summary>
internal sealed class RefractionSky : CustomSky
{
    private bool _active;
    private float _intensity;
    internal bool Requested => _active;

    public override void Activate(Vector2 position, params object[] args) => _active = true;
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; _intensity = 0f; }
    public override bool IsActive() => _active || _intensity > 0.005f;
    public override float GetCloudAlpha() => 1f - 0.65f * _intensity;

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu || !RefractionSystem.Current.State.Active)
        {
            _active = false;
        }
        _intensity = MathHelper.Clamp(_intensity + (_active ? 0.025f : -0.02f), 0f, 1f);
    }

    public override Color OnTileColor(Color input)
    {
        if (_intensity <= 0.01f) return input;
        return Color.Lerp(input, new Color(118, 148, 198), _intensity * 0.24f);
    }

    public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
    {
        if (Main.gameMenu || _intensity <= 0.005f) return;
        const float layerDepth = 0.2f;
        if (minDepth > layerDepth || maxDepth <= layerDepth) return;

        var s = RefractionSystem.Current.State;
        if (!s.Active) return;

        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        float step = h >= 1350 ? 4f : 2f;
        float k = _intensity * s.Fade;
        if (k <= 0.01f) return;

        RefractionOrrery.DrawSky(spriteBatch, w, h, step, k, s);
    }
}

/// <summary>
/// World-space game layer (virtual split landmarks, Negative Space cutouts, Prism Anchors,
/// Allied Orbital Relay Pylons) and UI-space thematic Refraction HUD.
/// Uses Terraria's active interface SpriteBatch with ZERO Begin/End calls!
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class RefractionWorldOverlay : ModSystem
{
    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (Main.gameMenu || !BattleEffects.Options.ShowBattleSky) return;
        var sys = RefractionSystem.Current;
        if (!sys.IsLocalInVisualRange()) return;
        float k = sys.State.Fade * 0.68f;
        tileColor = Color.Lerp(tileColor, new Color(112, 138, 188), k);
        backgroundColor = Color.Lerp(backgroundColor, new Color(16, 26, 58), k);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int entityBarIdx = layers.FindIndex(l => l.Name == "Vanilla: Entity Health Bars");
        int gameInsert = entityBarIdx >= 0 ? entityBarIdx : 0;
        layers.Insert(gameInsert, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Refraction World Domain",
            DrawWorldDomain,
            InterfaceScaleType.Game));

        int mouseIdx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        int uiInsert = mouseIdx >= 0 ? mouseIdx : layers.Count;
        layers.Insert(uiInsert, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Refraction HUD",
            DrawHud,
            InterfaceScaleType.UI));
    }

    private static bool DrawWorldDomain()
    {
        var sys = RefractionSystem.Current;
        if (!sys.IsLocalInVisualRange()) return true;

        var s = sys.State;
        SpriteBatch sb = Main.spriteBatch;
        float fade = s.Fade;
        if (fade <= 0.01f) return true;

        // 1. Virtual Observatory Crystal Pillars (intact in Intro/Phase I, split/sheared in Phase II+)
        DrawVirtualPillars(sb, s, fade);

        // 2. Phase II: Negative Space Refuge Cutouts & Positive Space Lattice Telegraph
        if (s.Stage == RefractionStage.Phase2)
            DrawNegativeSpacePuzzle(sb, s, fade);

        // 3. Phase III: Floating Prism Anchors, Astrolabe Sky Beam Telegraph, Spatial Seams & Reflection Beam
        if (s.Stage == RefractionStage.Phase3)
            DrawAstrolabeFieldLayer(sb, s, fade);

        // 4. Phase IV: 3 Allied Orbital Prism Relay Pylons & Counter-Convergence
        if (s.Stage == RefractionStage.Phase4)
            DrawAlliedRelayPylons(sb, s, fade);

        // 5. Active Breach Reflection Beam connecting ReflectOrigin -> Avatar
        if (s.BreachTick > 155 && s.ReflectOrigin != Vector2.Zero && sys.ActiveBoss is { } boss)
        {
            float p = MathHelper.Clamp((s.BreachTick - 155f) / 55f, 0f, 1f);
            RefractionDraw.WorldBeam(sb, s.ReflectOrigin, boss.Center,
                RefractionPalette.GoldDark, RefractionPalette.GoldBright, RefractionPalette.GoldHot, 14f * p, p);
        }

        return true;
    }

    private static void DrawVirtualPillars(SpriteBatch sb, in RefractionSnapshot s, float fade)
    {
        // Purely virtual crystal obelisks at LeftPillar & RightPillar — preserves all player housing/tiles!
        float split = s.Stage switch
        {
            RefractionStage.Intro or RefractionStage.Phase1 => 0f,
            RefractionStage.OutroWon => MathHelper.Clamp(1f - s.StageTick / 140f, 0f, 1f),
            _ => s.TransitionTick > 0 && s.Stage == RefractionStage.Phase2
                ? 1f - s.TransitionTick / (float)RefractionSystem.TransitionDuration
                : 1f
        };

        float rise = s.Stage == RefractionStage.Intro
            ? RefractionDraw.SmoothStep(20f, 220f, s.StageTick)
            : 1f;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 foot = side < 0 ? s.LeftPillar : s.RightPillar;
            float baseH = 190f * rise;
            if (baseH < 8f) continue;

            // Lower half stays anchored; upper half shears diagonally apart when Phase II splits the landmark!
            Vector2 lowCenter = foot - new Vector2(0f, baseH * 0.25f);
            Vector2 shearOffset = new Vector2(side * 42f * split, -34f * split + MathF.Sin(s.TotalTick * 0.04f + side) * 6f * split);
            Vector2 highCenter = foot - new Vector2(0f, baseH * 0.78f) + shearOffset;

            float a = fade * 0.62f;
            RefractionDraw.WorldBox(sb, lowCenter, 26f, baseH * 0.5f, RefractionPalette.Ink * a);
            RefractionDraw.WorldBox(sb, lowCenter, 20f, baseH * 0.46f, RefractionPalette.CrystalDark * a);
            RefractionDraw.WorldBox(sb, lowCenter - Vector2.UnitX * 4f, 6f, baseH * 0.42f, RefractionPalette.CrystalMid * a);

            RefractionDraw.WorldBox(sb, highCenter, 22f, baseH * 0.46f, RefractionPalette.Ink * a);
            RefractionDraw.WorldBox(sb, highCenter, 16f, baseH * 0.42f, RefractionPalette.CrystalDark * a);
            RefractionDraw.WorldBox(sb, highCenter - Vector2.UnitX * 3f, 4f, baseH * 0.38f, RefractionPalette.CrystalBright * a);

            // Glowing fracture line linking the sheared halves
            if (split > 0.08f)
            {
                RefractionDraw.WorldDashedLine(sb, lowCenter - Vector2.UnitY * (baseH * 0.24f),
                    highCenter + Vector2.UnitY * (baseH * 0.20f), RefractionPalette.NegMint * (0.65f * split * fade), 2f);
            }
        }
    }

    private static void DrawNegativeSpacePuzzle(SpriteBatch sb, in RefractionSnapshot s, float fade)
    {
        if (s.PuzzleInverted)
        {
            // Brief serene mint-gold pulse while inverted
            float p = MathHelper.Clamp(1f - s.PuzzleTick / 60f, 0f, 1f);
            if (p > 0.02f)
                RefractionDraw.WorldRing(sb, s.Anchor - Vector2.UnitY * 90f, 120f + (1f - p) * 260f,
                    RefractionPalette.NegMint * (p * fade), 4f, 32);
            return;
        }

        // 1. Positive Space Lattice Warning Lanes (90-tick telegraph before sweep!)
        if (s.PuzzleTick is >= 20 and < 110)
        {
            float warn = MathHelper.Clamp((s.PuzzleTick - 20f) / 90f, 0f, 1f);
            for (int i = -3; i <= 3; i++)
            {
                float x = s.Anchor.X + i * 165f;
                Vector2 top = new(x, s.Anchor.Y - 420f);
                Vector2 bot = new(x, s.Anchor.Y + 60f);
                RefractionDraw.WorldDashedLine(sb, top, bot,
                    RefractionPalette.HazardBright * ((0.25f + 0.50f * warn) * fade), warn > 0.7f ? 4f : 2f, 14f, 12f, -s.TotalTick * 2f);
            }
        }

        // 2. Two High-Contrast Negative Space Sanctuary Cutouts (SafeZoneA & SafeZoneB)
        DrawNegativeCutout(sb, s.SafeZoneA, s.SafeRadius, s.TotalTick, fade, isKeystoneZone: s.KeystoneAlive && s.KeystonePos.DistanceSQ(s.SafeZoneA) < 32f * 32f);
        DrawNegativeCutout(sb, s.SafeZoneB, s.SafeRadius, s.TotalTick, fade, isKeystoneZone: s.KeystoneAlive && s.KeystonePos.DistanceSQ(s.SafeZoneB) < 32f * 32f);
    }

    private static void DrawNegativeCutout(SpriteBatch sb, Vector2 center, float radius, int tick, float fade, bool isKeystoneZone)
    {
        bool playerInside = Main.LocalPlayer.Center.DistanceSQ(center) <= radius * radius;
        Color border = playerInside ? RefractionPalette.GoldBright : RefractionPalette.NegMint;
        Color chalk = RefractionPalette.NegChalk;

        // Crisp dark negative-space interior wash + double geometric octagonal border (always legible at low VFX!)
        RefractionDraw.WorldBox(sb, center, radius * 1.48f, radius * 1.48f, RefractionPalette.NegFill * (0.22f * fade), MathHelper.PiOver4);
        RefractionDraw.WorldRing(sb, center, radius + 3f, RefractionPalette.Ink * (0.88f * fade), 6f, 8, MathHelper.Pi / 8f);
        RefractionDraw.WorldRing(sb, center, radius, border * (0.94f * fade), 4f, 8, MathHelper.Pi / 8f);
        RefractionDraw.WorldRing(sb, center, radius - 10f, chalk * (0.55f * fade), 2f, 8, MathHelper.Pi / 8f);

        // Inward sanctuary chevrons at 4 cardinal points
        float pulse = MathF.Sin(tick * 0.08f) * 5f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathHelper.PiOver2;
            Vector2 dir = a.ToRotationVector2();
            Vector2 outer = center + dir * (radius + 14f + pulse);
            Vector2 inner = center + dir * (radius - 4f + pulse * 0.5f);
            RefractionDraw.WorldLine(sb, outer, inner, border * (0.92f * fade), 4f);
        }

        if (isKeystoneZone)
            RefractionDraw.WorldBracket(sb, center, 40f, RefractionPalette.GoldBright * (0.85f * fade), -tick * 0.04f, 2f);
    }

    private static void DrawAstrolabeFieldLayer(SpriteBatch sb, in RefractionSnapshot s, float fade)
    {
        // 1. Spatial refraction mirror seams at arena flanks (visual cue for folded crystal space)
        for (int side = -1; side <= 1; side += 2)
        {
            float x = s.Anchor.X + side * 490f;
            Vector2 top = new(x, s.Anchor.Y - 400f);
            Vector2 bot = new(x, s.Anchor.Y + 40f);
            RefractionDraw.WorldDashedLine(sb, top, bot, RefractionPalette.CrystalBright * (0.28f * fade), 2f, 18f, 16f, side * s.TotalTick);
        }

        // 2. Two Floating Prism Anchors (evolved Chapter A lesson: guide Astrolabe beam here to bend into Boss!)
        bool beamActive = s.SkyBeamTick is > 0 and <= 120;
        DrawPrismAnchor(sb, s.PrismAnchorA, s, fade, beamActive && MathF.Abs(s.SkyBeamTarget.X - s.PrismAnchorA.X) <= 74f);
        DrawPrismAnchor(sb, s.PrismAnchorB, s, fade, beamActive && MathF.Abs(s.SkyBeamTarget.X - s.PrismAnchorB.X) <= 74f);

        // 3. Focused Astrolabe Sky Beam Lock & Fire Column
        if (s.SkyBeamTick > 0)
        {
            bool locked = s.SkyBeamTick >= 79;
            bool firing = s.SkyBeamTick >= 121;
            bool aligned = MathF.Abs(s.SkyBeamTarget.X - s.PrismAnchorA.X) <= 74f
                || MathF.Abs(s.SkyBeamTarget.X - s.PrismAnchorB.X) <= 74f;

            Vector2 skyTop = s.SkyBeamTarget - Vector2.UnitY * 720f;
            Vector2 groundBot = s.SkyBeamTarget + Vector2.UnitY * 220f;
            Color col = aligned ? RefractionPalette.GoldBright : locked ? RefractionPalette.HazardBright : RefractionPalette.CrystalBright;

            if (!firing)
            {
                float frac = MathHelper.Clamp(s.SkyBeamTick / 120f, 0f, 1f);
                RefractionDraw.WorldLine(sb, skyTop, groundBot, col * ((locked ? 0.24f : 0.10f) * fade), 56f);
                RefractionDraw.WorldDashedLine(sb, skyTop - Vector2.UnitX * 28f, groundBot - Vector2.UnitX * 28f, col * (0.85f * fade), locked ? 4f : 2f);
                RefractionDraw.WorldDashedLine(sb, skyTop + Vector2.UnitX * 28f, groundBot + Vector2.UnitX * 28f, col * (0.85f * fade), locked ? 4f : 2f);
                RefractionDraw.WorldBracket(sb, s.SkyBeamTarget, MathHelper.Lerp(56f, 20f, frac), col * fade, frac * 2.5f, locked ? 4f : 2f);
            }
            else
            {
                float power = MathHelper.Clamp(1f - (s.SkyBeamTick - 121f) / 30f, 0f, 1f);
                RefractionDraw.WorldBeam(sb, skyTop, groundBot, RefractionPalette.HazardDark, col, RefractionPalette.GoldHot, 46f * power + 4f, power * fade);
            }
        }
    }

    private static void DrawPrismAnchor(SpriteBatch sb, Vector2 pos, in RefractionSnapshot s, float fade, bool aligned)
    {
        float t = s.TotalTick * 0.05f;
        Color col = aligned ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright;
        Color mid = aligned ? RefractionPalette.GoldMid : RefractionPalette.CrystalMid;

        // Vertical alignment hint rail during active sky beam tracking
        if (s.SkyBeamTick is > 0 and <= 120)
        {
            RefractionDraw.WorldDashedLine(sb, pos - Vector2.UnitY * 220f, pos + Vector2.UnitY * 180f,
                col * ((aligned ? 0.85f : 0.40f) * fade), aligned ? 4f : 2f, 12f, 10f);
        }

        RefractionDraw.WorldRing(sb, pos, aligned ? 38f : 28f, col * (0.85f * fade), aligned ? 4f : 2f, 16, t);
        RefractionDraw.WorldDiamond(sb, pos, 16f, 22f, RefractionPalette.Ink * fade, mid * fade,
            (aligned ? RefractionPalette.GoldHot : RefractionPalette.CrystalCore) * fade, 0f);
        RefractionDraw.WorldBox(sb, pos, 6f, 6f, RefractionPalette.GoldHot * fade);
    }

    private static void DrawAlliedRelayPylons(SpriteBatch sb, in RefractionSnapshot s, float fade)
    {
        float t = s.TotalTick * 0.05f;
        for (int i = 0; i < 3; i++)
        {
            Vector2 pos = s.GetRelayPos(i);
            float charge = s.GetRelayCharge(i);
            bool ready = charge >= 100f;
            bool playerNear = Main.LocalPlayer.Center.DistanceSQ(pos) <= 136f * 136f;

            Color ringCol = ready ? RefractionPalette.GoldBright : playerNear ? RefractionPalette.NegMint : RefractionPalette.CrystalBright;

            // 136px activation perimeter ring (readable even at low effects!)
            RefractionDraw.WorldRing(sb, pos, 136f, ringCol * ((ready ? 0.55f : playerNear ? 0.72f : 0.34f) * fade),
                playerNear ? 4f : 2f, 28);

            // Radial progress arc
            if (charge > 0.5f)
            {
                RefractionDraw.WorldRing(sb, pos, 54f, RefractionPalette.Ink * (0.85f * fade), 8f, 24);
                RefractionDraw.WorldRing(sb, pos, 54f, RefractionPalette.GoldBright * (0.95f * fade), 4f, 24,
                    -MathHelper.PiOver2, MathHelper.TwoPi * (charge / 100f));
            }

            // Allied Gilded Prism Relay Pylon structure (2x2 pixel spire)
            RefractionDraw.WorldBox(sb, pos + Vector2.UnitY * 18f, 24f, 44f, RefractionPalette.Ink * fade);
            RefractionDraw.WorldBox(sb, pos + Vector2.UnitY * 18f, 18f, 38f, RefractionPalette.CrystalDark * fade);
            RefractionDraw.WorldBox(sb, pos + Vector2.UnitY * 18f, 8f, 34f, RefractionPalette.GoldMid * fade);
            RefractionDraw.WorldDiamond(sb, pos - Vector2.UnitY * 14f, 14f, 18f,
                RefractionPalette.Ink * fade,
                (ready ? RefractionPalette.GoldBright : RefractionPalette.CrystalMid) * fade,
                RefractionPalette.GoldHot * fade, 0f);

            // Vertical orbital uplink beam to Allied Orbital Relay once charged!
            if (ready)
            {
                float pulse = 0.85f + 0.15f * MathF.Sin(t * 2f + i);
                RefractionDraw.WorldBeam(sb, pos - Vector2.UnitY * 22f, pos - Vector2.UnitY * 950f,
                    RefractionPalette.GoldDark, RefractionPalette.GoldBright, RefractionPalette.GoldHot,
                    (s.CounterFireTick > 0 ? 20f : 10f) * pulse, fade);
            }
        }
    }

    // =========================================================================
    // Thematic Refraction HUD (InterfaceScaleType.UI, Zero Permanent UI Changes)
    // =========================================================================

    private static bool DrawHud()
    {
        var sys = RefractionSystem.Current;
        var s = sys.State;
        if (!s.Active || Main.gameMenu || Main.hideUI || Main.playerInventory || Main.drawingPlayerChat
            || Main.mapFullscreen || Main.ingameOptionsWindow || Main.LocalPlayer.dead || Main.LocalPlayer.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        if (!sys.IsLocalInVisualRange()) return true;

        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 440 || h < 320) return true;

        SpriteBatch sb = Main.spriteBatch;

        // Subtle thematic crystal-refraction corner brackets during Phase III & IV (purely cosmetic, cleared on end!)
        if (s.Stage is RefractionStage.Phase3 or RefractionStage.Phase4 && !BattleEffects.Reduced)
        {
            float cornerAlpha = 0.36f * s.Fade;
            Color seamCol = s.Stage == RefractionStage.Phase4 ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright;
            RefractionDraw.ScreenLine(sb, new Vector2(12, 12), new Vector2(56, 12), seamCol * cornerAlpha, 2f);
            RefractionDraw.ScreenLine(sb, new Vector2(12, 12), new Vector2(12, 56), seamCol * cornerAlpha, 2f);
            RefractionDraw.ScreenLine(sb, new Vector2(w - 12, 12), new Vector2(w - 56, 12), seamCol * cornerAlpha, 2f);
            RefractionDraw.ScreenLine(sb, new Vector2(w - 12, 12), new Vector2(w - 12, 56), seamCol * cornerAlpha, 2f);
        }

        Player p = Main.LocalPlayer;
        bool outside = !sys.IsNearArena(p) && !s.Ending;
        bool showCenterBanner = !outside && (s.TransitionTick > 25 || (s.Stage == RefractionStage.Intro && s.StageTick is > 30 and < 260) || s.Ending);

        string title = Words.Text("Ascension.Refraction.Title");
        string tip = outside
            ? Words.Text("Ascension.Refraction.Hud.Return",
                p.Center.X < s.Anchor.X ? ">" : "<",
                (int)MathF.Ceiling(p.Distance(s.Anchor) / 16f),
                Math.Max(0, (RefractionSystem.WithdrawalLimit - s.AwayTicks + 59) / 60))
            : BuildObjectiveLine(s);

        Color accent = outside
            ? RefractionPalette.HazardBright
            : s.BreachTick > 0
                ? RefractionPalette.GoldBright
                : s.Stage == RefractionStage.Phase4 && s.CounterFireTick == 0 && s.AnnihilationTicks <= 600
                    ? RefractionPalette.HazardBright
                    : s.Stage == RefractionStage.Phase2
                        ? RefractionPalette.NegMint
                        : RefractionPalette.CrystalBright;

        int boxW = showCenterBanner ? Math.Min(436, w - 48) : Math.Clamp(w / 3, 276, 360);
        int boxH = s.Stage == RefractionStage.Phase4 && !showCenterBanner && !outside ? 88 : (showCenterBanner ? 74 : 66);
        int bx = showCenterBanner ? (w - boxW) / 2 : 16;
        int by = showCenterBanner ? BattleControls.Banner(h) : BattleControls.Top(h);

        TacticalChrome.ChamferedFrame(sb, new Rectangle(bx, by, boxW, boxH), accent);

        int innerX = bx + 14;
        int innerW = boxW - 28;

        if (showCenterBanner)
        {
            string phaseHeader = s.Stage switch
            {
                RefractionStage.Intro => Words.Text("Ascension.Refraction.Banner.Intro"),
                RefractionStage.Phase2 => Words.Text("Ascension.Refraction.Banner.Phase2"),
                RefractionStage.Phase3 => Words.Text("Ascension.Refraction.Banner.Phase3"),
                RefractionStage.Phase4 => Words.Text("Ascension.Refraction.Banner.Phase4"),
                RefractionStage.OutroWon => Words.Text("Ascension.Refraction.Banner.Won"),
                RefractionStage.OutroLost => Words.Text("Ascension.Refraction.Banner.Lost"),
                _ => title
            };
            TacticalChrome.FittedText(sb, phaseHeader, new Vector2(bx + boxW * 0.5f, by + 23),
                TacticalChrome.GoldText, innerW, 24, 1.02f, 0.54f, 0.5f);
            TacticalChrome.FittedText(sb, tip, new Vector2(bx + boxW * 0.5f, by + 50),
                accent, innerW, 18, 0.84f, 0.48f, 0.5f);
            return true;
        }

        // Standard compact combat telemetry panel
        string phaseTag = Words.Text($"Ascension.Refraction.PhaseTag.{s.Stage}");
        TacticalChrome.FittedText(sb, $"{title} · {phaseTag}", new Vector2(innerX, by + 17),
            TacticalChrome.GoldText, innerW - 64, 17, 0.82f);

        // Right-aligned live timer (Phase IV annihilation countdown or Breach timer)
        if (s.Stage == RefractionStage.Phase4 && s.CounterFireTick == 0 && s.AnnihilationTicks > 0)
        {
            float sec = s.AnnihilationTicks / 60f;
            TacticalChrome.FittedText(sb, $"{sec:0.0}s", new Vector2(bx + boxW - 14, by + 17),
                sec <= 10f ? RefractionPalette.HazardBright : RefractionPalette.GoldBright, 60, 17, 0.82f, 0.5f, 1f);
        }
        else if (s.BreachTick > 0)
        {
            TacticalChrome.FittedText(sb, $"{s.BreachTick / 60f:0.0}s", new Vector2(bx + boxW - 14, by + 17),
                RefractionPalette.GoldBright, 60, 17, 0.80f, 0.5f, 1f);
        }

        TacticalChrome.FittedText(sb, tip, new Vector2(innerX, by + 37), accent, innerW, 16, 0.76f);

        if (s.Stage == RefractionStage.Phase4 && !outside)
        {
            // Annihilation countdown bar + 3 Allied Orbital Relay charge pips
            float cdRatio = s.CounterFireTick > 0
                ? s.CounterFireTick / 180f
                : s.AnnihilationTicks / (float)Math.Max(1, s.AnnihilationMax);
            Color barCol = s.CounterFireTick > 0 ? RefractionPalette.GoldBright : RefractionPalette.HazardMid;
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, by + 50, innerW, 10), cdRatio, barCol);

            int pipGap = 6;
            int pipW = (innerW - pipGap * 2) / 3;
            for (int i = 0; i < 3; i++)
            {
                float c = s.GetRelayCharge(i) / 100f;
                Color pc = c >= 1f ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright;
                TacticalChrome.GaugeBar(sb, new Rectangle(innerX + i * (pipW + pipGap), by + 66, pipW, 10), c, pc);
            }
        }
        else
        {
            float progress = s.Stage switch
            {
                RefractionStage.Intro => s.StageTick / (float)RefractionSystem.IntroDuration,
                _ when s.BreachTick > 0 => MathHelper.Clamp(s.BreachTick / 210f, 0f, 1f),
                RefractionStage.Phase2 when !s.PuzzleInverted => s.PuzzleTick / 360f,
                RefractionStage.Phase3 when s.SkyBeamTick > 0 => MathHelper.Clamp(s.SkyBeamTick / 121f, 0f, 1f),
                _ => 1f
            };
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, by + 50, innerW, 8), progress, accent);
        }

        return true;
    }

    private static string BuildObjectiveLine(in RefractionSnapshot s)
    {
        if (s.BreachTick > 0)
            return Words.Text("Ascension.Refraction.Hud.Breach", s.BreachTick / 60f);

        return s.Stage switch
        {
            RefractionStage.Intro => Words.Text("Ascension.Refraction.Hud.Intro"),
            RefractionStage.Phase1 => Words.Text("Ascension.Refraction.Hud.Phase1"),
            RefractionStage.Phase2 => Words.Text(s.PuzzleInverted
                ? "Ascension.Refraction.Hud.Phase2Inverted"
                : "Ascension.Refraction.Hud.Phase2"),
            RefractionStage.Phase3 when s.SkyBeamTick is > 0 and <= 120 => Words.Text("Ascension.Refraction.Hud.Phase3Beam"),
            RefractionStage.Phase3 => Words.Text("Ascension.Refraction.Hud.Phase3"),
            RefractionStage.Phase4 when s.CounterFireTick > 0 => Words.Text("Ascension.Refraction.Hud.Phase4Burn"),
            RefractionStage.Phase4 => Words.Text("Ascension.Refraction.Hud.Phase4", s.ChargedRelayCount),
            RefractionStage.OutroWon => Words.Text("Ascension.Refraction.Hud.Won"),
            _ => Words.Text("Ascension.Refraction.Hud.Lost")
        };
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class RefractionMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = RefractionSystem.Current;
        if (Main.gameMenu || sys == null || !sys.State.Active || sys.State.Ending) return;

        NPC boss = sys.ActiveBoss;
        Vector2 worldPos = boss?.Center ?? sys.State.Anchor;
        BastionCartography.DrawDomainMarker(
            ref context,
            ref text,
            BastionDomainIcon.Refraction,
            worldPos,
            sys.State.Anchor,
            RefractionSystem.ArenaRadius + 560f,
            "Ascension.Refraction.Title",
            boss);
    }
}
