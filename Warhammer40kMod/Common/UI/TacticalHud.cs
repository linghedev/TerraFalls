using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Common.UI;

/// <summary>
/// Shared 2x2 pixel-snapped dark-gold gothic HUD primitives with restrained mechanical chamfers.
/// Used by TacticalHudSystem and PlasmaHeatBar so all combat telemetry shares one cohesive style.
/// </summary>
internal static class TacticalChrome
{
    internal static readonly Color Ink = new(10, 11, 16);
    internal static readonly Color PlateDark = new(18, 21, 30, 232);
    internal static readonly Color PlateTrench = new(11, 13, 20, 242);
    internal static readonly Color SteelSheen = new(56, 65, 82);
    internal static readonly Color SteelMuted = new(144, 156, 176);
    internal static readonly Color GoldShadow = new(92, 66, 24);
    internal static readonly Color GoldMid = new(168, 126, 48);
    internal static readonly Color GoldBright = new(232, 192, 98);
    internal static readonly Color GoldText = new(246, 220, 144);
    internal static readonly Color Parchment = new(232, 226, 212);
    internal static readonly Color ReadyMint = new(146, 238, 172);
    internal static readonly Color StormCyan = new(94, 214, 248);
    internal static readonly Color EmberAmber = new(244, 166, 54);
    internal static readonly Color AlertCrimson = new(238, 72, 54);

    internal static int Snap2(int v) => v & ~1;
    internal static int Snap2(float v) => ((int)MathF.Round(v)) & ~1;

    internal static void Px(SpriteBatch sb, int x, int y, int w, int h, Color color)
    {
        if (w <= 0 || h <= 0 || color.A == 0) return;
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), color);
    }

    /// <summary>
    /// Draws a compact chamfered dark-gold and cold-iron bezel on a strict 2x2 pixel grid.
    /// </summary>
    internal static void ChamferedFrame(SpriteBatch sb, Rectangle r, Color accent, float alpha = 1f)
    {
        if (r.Width < 16 || r.Height < 16 || alpha <= 0.01f) return;
        int x = Snap2(r.X);
        int y = Snap2(r.Y);
        int w = Snap2(r.Width);
        int h = Snap2(r.Height);

        Color ink = Ink * (0.96f * alpha);
        Color goldLo = GoldShadow * alpha;
        Color goldMid = GoldMid * alpha;
        Color goldHi = Color.Lerp(GoldBright, accent, 0.25f) * alpha;
        Color plate = PlateDark * alpha;

        // 1. Chamfered 2px ink outer silhouette (corners clipped by 2x2 pixels)
        Px(sb, x + 2, y, w - 4, h, ink);
        Px(sb, x, y + 2, w, h - 4, ink);

        // 2. 2px 3-tier metallic dark-gold rim inside the chamfer
        Px(sb, x + 2, y + 2, w - 4, h - 4, goldLo);
        Px(sb, x + 4, y + 2, w - 8, 2, goldMid);
        Px(sb, x + 2, y + 4, 2, h - 8, goldMid);
        if (w >= 40)
            Px(sb, x + 12, y + 2, w - 24, 2, goldHi * 0.85f);

        // 3. Cold-iron recessed interior plate
        int ix = x + 4;
        int iy = y + 4;
        int iw = w - 8;
        int ih = h - 8;
        Px(sb, ix, iy, iw, ih, plate);
        Px(sb, ix, iy, iw, 2, SteelSheen * (0.45f * alpha));
        Px(sb, ix, iy + ih - 2, iw, 2, ink * 0.72f);

        // 4. Restrained mechanical chamfer glints and 2x2 corner rivets
        Px(sb, x + 2, y + 2, 2, 2, goldHi);
        Px(sb, x + w - 4, y + 2, 2, 2, goldHi);
        Px(sb, x + 2, y + h - 4, 2, 2, goldMid);
        Px(sb, x + w - 4, y + h - 4, 2, 2, goldLo);

        // Center-top restrained imperial accent notch
        int cx = Snap2(x + w / 2);
        Px(sb, cx - 8, y, 16, 2, ink);
        Px(sb, cx - 6, y + 2, 12, 2, accent * (0.95f * alpha));
    }

    internal static void Divider(SpriteBatch sb, int x, int y, int width, float alpha = 1f)
    {
        if (width < 12 || alpha <= 0.01f) return;
        x = Snap2(x);
        y = Snap2(y);
        width = Snap2(width);
        Px(sb, x, y, width, 2, Ink * (0.85f * alpha));
        Px(sb, x + 4, y, width - 8, 2, GoldShadow * (0.8f * alpha));
        if (width >= 48)
            Px(sb, x + width / 4, y, Snap2(width / 2), 2, GoldMid * (0.72f * alpha));
    }

    /// <summary>
    /// Draws a 2px-outlined recessed mechanical bar with 3-tier shading and optional threshold ticks.
    /// </summary>
    internal static void GaugeBar(
        SpriteBatch sb,
        Rectangle r,
        float ratio,
        Color fill,
        float alpha = 1f,
        ReadOnlySpan<float> notches = default)
    {
        if (r.Width < 10 || r.Height < 6 || alpha <= 0.01f) return;
        int x = Snap2(r.X);
        int y = Snap2(r.Y);
        int w = Snap2(r.Width);
        int h = Snap2(r.Height);

        Px(sb, x, y, w, h, Ink * (0.95f * alpha));
        int ix = x + 2;
        int iy = y + 2;
        int iw = w - 4;
        int ih = h - 4;
        Px(sb, ix, iy, iw, ih, PlateTrench * alpha);

        float clamped = MathHelper.Clamp(ratio, 0f, 1f);
        int fillW = clamped <= 0.005f ? 0 : Math.Max(2, Snap2(iw * clamped));
        if (fillW > iw) fillW = iw;

        if (fillW > 0)
        {
            Color body = fill * alpha;
            Color hi = Color.Lerp(fill, Color.White, 0.34f) * alpha;
            Color lo = Color.Lerp(fill, Ink, 0.42f) * alpha;
            Px(sb, ix, iy, fillW, ih, body);
            if (ih >= 4)
            {
                Px(sb, ix, iy, fillW, 2, hi);
                Px(sb, ix, iy + ih - 2, fillW, 2, lo);
            }
        }

        for (int i = 0; i < notches.Length; i++)
        {
            float t = notches[i];
            if (t <= 0.05f || t >= 0.95f) continue;
            int nx = Snap2(ix + iw * t);
            if (nx <= ix || nx >= ix + iw - 2) continue;
            Px(sb, nx, iy, 2, ih, Ink * (0.78f * alpha));
            Px(sb, nx, iy, 2, 2, Parchment * (0.65f * alpha));
        }
    }

    internal static void StatusChip(
        SpriteBatch sb,
        Rectangle r,
        string label,
        Color textColor,
        Color borderColor,
        Color faceColor,
        float fillRatio,
        Color fillColor,
        float alpha,
        float maxFontScale)
    {
        if (r.Width < 16 || r.Height < 12 || alpha <= 0.01f) return;
        int x = Snap2(r.X);
        int y = Snap2(r.Y);
        int w = Snap2(r.Width);
        int h = Snap2(r.Height);

        Px(sb, x, y, w, h, Ink * (0.94f * alpha));
        Px(sb, x + 2, y + 2, w - 4, h - 4, faceColor * alpha);
        // Subtle top metallic accent line
        Px(sb, x + 2, y + 2, w - 4, 2, borderColor * (0.82f * alpha));

        // Optional recharge progress strip along bottom 2px inside chip
        if (fillRatio > 0.01f && fillRatio < 0.995f)
        {
            int trackW = w - 4;
            int barW = Math.Max(2, Snap2(trackW * MathHelper.Clamp(fillRatio, 0f, 1f)));
            Px(sb, x + 2, y + h - 4, trackW, 2, PlateTrench * alpha);
            Px(sb, x + 2, y + h - 4, Math.Min(barW, trackW), 2, fillColor * alpha);
        }

        FittedText(
            sb,
            label,
            new Vector2(x + w * 0.5f, y + h * 0.5f),
            textColor * alpha,
            w - 6,
            h - 2,
            maxFontScale,
            0.46f,
            0.5f);
    }

    internal static void FittedText(
        SpriteBatch sb,
        string text,
        Vector2 anchor,
        Color color,
        float maxWidth,
        float maxHeight,
        float maxScale,
        float minScale = 0.48f,
        float alignX = 0f)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 4f || color.A == 0) return;
        Vector2 size = FontAssets.MouseText.Value.MeasureString(text);
        if (size.X <= 0.5f || size.Y <= 0.5f) return;

        float scaleW = maxWidth / size.X;
        // MouseText line height includes ~32% vertical spacing/descender padding; clamp against visible ink height.
        float scaleH = maxHeight > 0f ? maxHeight / (size.Y * 0.68f) : maxScale;
        float scale = Math.Min(maxScale, Math.Min(scaleW, scaleH));
        scale = Math.Max(minScale, Math.Min(scale, maxScale));
        if (size.X * scale > maxWidth)
            scale = maxWidth / size.X;

        float x = MathF.Round(anchor.X);
        float y = MathF.Round(anchor.Y + Words.CenterOffset(text) * scale);
        Utils.DrawBorderString(sb, text, new Vector2(x, y), color, scale, alignX, 0.5f);
    }

    // --- 2x2 Pixel Mechanical Micro-Glyphs (zero external texture dependency) ---

    internal static void DrawJetGlyph(SpriteBatch sb, int x, int y, Color accent, float alpha)
    {
        x = Snap2(x);
        y = Snap2(y);
        Color c = accent * alpha;
        Color hi = GoldBright * alpha;
        Px(sb, x + 2, y, 4, 2, hi);
        Px(sb, x, y + 2, 8, 2, c);
        Px(sb, x, y + 4, 2, 4, c);
        Px(sb, x + 6, y + 4, 2, 4, c);
        Px(sb, x + 2, y + 6, 4, 2, EmberAmber * alpha);
    }

    internal static void DrawReactorGlyph(SpriteBatch sb, int x, int y, Color accent, float alpha)
    {
        x = Snap2(x);
        y = Snap2(y);
        Color c = accent * alpha;
        Color hi = GoldBright * alpha;
        Px(sb, x + 2, y, 4, 2, hi);
        Px(sb, x, y + 2, 8, 4, GoldMid * alpha);
        Px(sb, x + 2, y + 2, 4, 4, c);
        Px(sb, x + 2, y + 6, 4, 2, hi);
    }

    internal static void DrawSawGlyph(SpriteBatch sb, int x, int y, Color accent, float alpha)
    {
        x = Snap2(x);
        y = Snap2(y);
        Color c = accent * alpha;
        Color hi = GoldBright * alpha;
        Px(sb, x, y + 2, 8, 2, hi);
        Px(sb, x + 2, y, 2, 2, c);
        Px(sb, x + 6, y, 2, 2, c);
        Px(sb, x, y + 4, 2, 2, c);
        Px(sb, x + 4, y + 4, 2, 2, c);
        Px(sb, x + 2, y + 6, 4, 2, GoldShadow * alpha);
    }

    internal static void DrawHammerGlyph(SpriteBatch sb, int x, int y, Color accent, float alpha)
    {
        x = Snap2(x);
        y = Snap2(y);
        Color c = accent * alpha;
        Color hi = GoldBright * alpha;
        Px(sb, x, y, 8, 4, hi);
        Px(sb, x + 2, y + 2, 4, 2, c);
        Px(sb, x + 2, y + 4, 4, 4, GoldMid * alpha);
    }

    internal static void DrawPlasmaGlyph(SpriteBatch sb, int x, int y, Color accent, float alpha)
    {
        x = Snap2(x);
        y = Snap2(y);
        Color c = accent * alpha;
        Px(sb, x + 2, y, 4, 2, c);
        Px(sb, x, y + 2, 8, 4, GoldMid * alpha);
        Px(sb, x + 2, y + 2, 4, 4, c);
        Px(sb, x + 2, y + 6, 4, 2, c);
    }

    internal static string SafeText(string key, string zhFallback, string enFallback, params object[] args)
    {
        string full = Words.Root + key;
        if (Language.Exists(full))
            return Language.GetTextValue(full, args);

        bool zh = GameCulture.FromCultureName(GameCulture.CultureName.Chinese).IsActive;
        string template = zh ? zhFallback : enFallback;
        return args is { Length: > 0 } ? string.Format(template, args) : template;
    }
}

/// <summary>
/// Shared layout coordinator for the top-left combat dock (Legion Doctrine HUD + Tactical Telemetry HUD).
/// Anchors below the vanilla hotbar and active buff rows so bottom-left chat scroll lines and
/// bottom-center boss bars never collide with tactical readouts at 800x600 or 125% UIScale.
/// Must be queried inside InterfaceScaleType.UI where Main.screenWidth/Height are already UI-scaled.
/// </summary>
internal static class TacticalDock
{
    internal const int MarginX = 18;
    internal const int StackGap = 6;
    internal static int MeterBottom;
    internal static ulong MeterTick;

    internal static bool IsHudSuppressed(Player player)
    {
        if (Main.dedServ || Main.gameMenu || Main.hideUI || Main.mapFullscreen
            || Main.playerInventory || Main.drawingPlayerChat || Main.ingameOptionsWindow
            || Main.inFancyUI || Main.editSign || Main.editChest
            || Main.hairWindow || Main.clothesWindow)
            return true;

        if (player == null || !player.active || player.dead || player.ghost)
            return true;

        if (player.talkNPC >= 0 || player.sign >= 0 || player.chest != -1)
            return true;

        if (player.GetModPlayer<WalkerPilot>().Model != Order.None)
            return true;

        if (Ascension.WarAtlas.Visible || Ascension.ApothecaryHudSystem.PanelOpen) return true;
        if (ModContent.GetInstance<ManualSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DebugPanelSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DoctrineUISystem>()?.Open == true) return true;
        return false;
    }

    internal static void ComputeLayout(Player player, out int x, out int topY, out int width, out float scale)
    {
        // Inside InterfaceScaleType.UI, PlayerInput.SetZoom_UI() has already scaled Main.screenWidth/Height.
        int uiW = Math.Max(320, Main.screenWidth);
        int uiH = Math.Max(240, Main.screenHeight);

        if (uiW >= 1120 && uiH >= 640)
        {
            scale = 1.0f;
            width = 224;
        }
        else if (uiW >= 960 && uiH >= 540)
        {
            scale = 0.92f;
            width = 208;
        }
        else
        {
            scale = 0.86f;
            width = 192;
        }

        x = MarginX;

        int buffCount = 0;
        if (player != null)
        {
            for (int i = 0; i < Player.MaxBuffs; i++)
            {
                if (player.buffType[i] > 0)
                    buffCount++;
            }
        }

        // Vanilla draws 11 buffs per row starting at y=76, spaced 50px vertically (icons + timers).
        int maxBuffRows = uiH < 520 ? 2 : 3;
        int buffRows = buffCount == 0 ? 0 : Math.Min(maxBuffRows, (buffCount + 10) / 11);
        int y = buffRows == 0 ? 82 : 76 + buffRows * 50 + 4;

        // Yield below DefenceView's relay banner when narrow viewports place it at y=78..129.
        if (Crusade.World.Theatre != Front.None && uiW < 1410)
        {
            int defWidth = Math.Min(346, Math.Max(246, uiW - 310));
            int defX = Math.Max(10, Math.Min((uiW - defWidth) / 2, uiW - defWidth - 276));
            if (defX < x + width + 6)
                y = Math.Max(y, 134);
        }

        topY = TacticalChrome.Snap2(y);
    }

    internal static bool IsDoctrineHudVisible(Player player)
    {
        if (IsHudSuppressed(player))
            return false;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        return dp.HasPowerArmor || dp.CooldownTicks > 0 || dp.ActiveTicks > 0;
    }

    internal static Rectangle GetDoctrineHudRect(Player player, out float scale)
    {
        ComputeLayout(player, out int x, out int topY, out int width, out scale);
        if (!IsDoctrineHudVisible(player))
            return Rectangle.Empty;

        int height = TacticalChrome.Snap2(56f * scale);
        return new Rectangle(x, topY, width, height);
    }
}

/// <summary>
/// Compact, auto-yielding dark-gold tactical telemetry HUD for B-chapter combat states:
/// Power Armor thrusters/dash/dive/Iron Halo, Chainsword/Eviscerator engine heat & Ripper Finisher,
/// and Thunder Hammer right-click Surge cooldown.
/// Stacks cleanly below the top-left Legion Doctrine HUD and yields screen space when idle.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class TacticalHudSystem : ModSystem
{
    private const int WakeFadeTicks = 7;
    private const int HideFadeTicks = 24;

    private int _armorLinger;
    private int _chainLinger;
    private int _hammerLinger;
    private int _lastHeldType = -1;
    private PowerSuit _lastSuit = PowerSuit.None;
    private bool _hammerWasCooling;
    private bool _armorWasRecovering;

    private float _armorAlpha;
    private float _chainAlpha;
    private float _hammerAlpha;

    public override void OnWorldLoad() => ResetState();
    public override void OnWorldUnload() => ResetState();
    public override void Unload() => ResetState();

    private void ResetState()
    {
        _armorLinger = 0;
        _chainLinger = 0;
        _hammerLinger = 0;
        _lastHeldType = -1;
        _lastSuit = PowerSuit.None;
        _hammerWasCooling = false;
        _armorWasRecovering = false;
        _armorAlpha = 0f;
        _chainAlpha = 0f;
        _hammerAlpha = 0f;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || Main.gamePaused)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead || player.ghost)
        {
            ResetState();
            return;
        }

        // Yield completely while piloting a Dreadnought or Imperial Knight.
        if (player.GetModPlayer<WalkerPilot>().Model != Order.None)
        {
            DecayAll();
            return;
        }

        var armor = player.GetModPlayer<PowerArmor>();
        var arsenal = player.GetModPlayer<ArsenalState>();
        int heldType = player.HeldItem?.type ?? -1;
        bool holdingChain = player.HeldItem?.ModItem is Chainsword or Eviscerator;
        bool holdingHammer = player.HeldItem?.ModItem is ThunderHammer;

        // 1. Power Armor telemetry wake/linger logic
        bool suitValid = armor.WearingPowerArmor && !PowerArmor.ClassicMode && !player.mount.Active;
        if (suitValid)
        {
            if (armor.Suit != _lastSuit)
                _armorLinger = Math.Max(_armorLinger, 135);

            bool armorActive = armor.ThrusterFuel < PowerArmor.MaxThrusterFuel - 0.5f
                || armor.DashCooldown > 0
                || armor.DiveCooldown > 0
                || armor.IsDashing
                || armor.IsDiving
                || armor.IsJumpJetActive
                || armor.IsDonning
                || (armor.IsTerminator && !armor.IronHaloReady);

            if (armorActive)
            {
                _armorLinger = 110;
                _armorWasRecovering = true;
            }
            else if (_armorWasRecovering)
            {
                _armorWasRecovering = false;
                _armorLinger = Math.Max(_armorLinger, 90);
            }
            else if (IsHoveringDoctrineDock())
            {
                _armorLinger = Math.Max(_armorLinger, 20);
            }
            else if (_armorLinger > 0)
            {
                _armorLinger--;
            }
        }
        else
        {
            _armorLinger = 0;
            _armorWasRecovering = false;
        }
        _lastSuit = suitValid ? armor.Suit : PowerSuit.None;

        // 2. Chainsword / Eviscerator engine heat wake/linger logic
        bool chainHot = arsenal.ChainRev >= 4f || arsenal.ChainRipperReady || arsenal.ChainComboWindow > 0;
        if (chainHot)
        {
            _chainLinger = 84;
        }
        else if (!holdingChain)
        {
            _chainLinger = 0;
        }
        else if (_chainLinger > 0)
        {
            _chainLinger--;
        }

        // 3. Thunder Hammer right-click Surge cooldown wake/linger logic
        if (arsenal.HammerSurgeCooldown > 0)
        {
            _hammerLinger = 100;
            _hammerWasCooling = true;
        }
        else if (_hammerWasCooling)
        {
            _hammerWasCooling = false;
            _hammerLinger = holdingHammer ? 120 : 60;
        }
        else if (holdingHammer && heldType != _lastHeldType)
        {
            // Brief discovery cue when switching to Thunder Hammer, then yields space.
            _hammerLinger = 135;
        }
        else if (!holdingHammer)
        {
            _hammerLinger = 0;
        }
        else if (_hammerLinger > 0)
        {
            _hammerLinger--;
        }

        _lastHeldType = heldType;

        // Smooth fade curves
        StepAlpha(ref _armorAlpha, suitValid && _armorLinger > 0);
        StepAlpha(ref _chainAlpha, (holdingChain || arsenal.ChainRev >= 4f) && _chainLinger > 0);
        StepAlpha(ref _hammerAlpha, (holdingHammer || arsenal.HammerSurgeCooldown > 0) && _hammerLinger > 0);
    }

    private void DecayAll()
    {
        _armorLinger = 0;
        _chainLinger = 0;
        _hammerLinger = 0;
        StepAlpha(ref _armorAlpha, false);
        StepAlpha(ref _chainAlpha, false);
        StepAlpha(ref _hammerAlpha, false);
    }

    private static void StepAlpha(ref float value, bool wantVisible)
    {
        float step = wantVisible ? (1f / WakeFadeTicks) : (-1f / HideFadeTicks);
        value = MathHelper.Clamp(value + step, 0f, 1f);
    }

    private static bool IsHoveringDoctrineDock()
        => ModContent.GetInstance<DoctrineUISystem>()?.IsHudHovered == true;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        int insertAt = mouseTextIndex < 0 ? layers.Count : mouseTextIndex;
        layers.Insert(insertAt, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Tactical Telemetry HUD",
            DrawHud,
            InterfaceScaleType.UI));
    }

    private bool DrawHud()
    {
        Player player = Main.LocalPlayer;
        if (TacticalDock.IsHudSuppressed(player))
            return true;

        var armor = player.GetModPlayer<PowerArmor>();
        var arsenal = player.GetModPlayer<ArsenalState>();

        bool showArmor = _armorAlpha > 0.02f && armor.WearingPowerArmor && !PowerArmor.ClassicMode && !player.mount.Active;
        bool showChain = _chainAlpha > 0.02f && (player.HeldItem?.ModItem is Chainsword or Eviscerator || arsenal.ChainRev >= 4f);
        bool showHammer = _hammerAlpha > 0.02f && (player.HeldItem?.ModItem is ThunderHammer || arsenal.HammerSurgeCooldown > 0);

        if (!showArmor && !showChain && !showHammer)
            return true;

        TacticalDock.ComputeLayout(player, out int x, out int topY, out int w, out float scale);
        int uiH = Math.Max(240, Main.screenHeight);

        // Compute modular section heights on the 2px grid.
        int padTop = 8;
        int padBot = 6;
        int divH = 6;
        int armorH = scale < 0.95f ? 40 : 46;
        int chainH = scale < 0.95f ? 26 : 28;
        int hammerH = scale < 0.95f ? 26 : 28;

        int sections = 0;
        int bodyH = 0;
        if (showArmor) { bodyH += armorH; sections++; }
        if (showChain) { bodyH += chainH; sections++; }
        if (showHammer) { bodyH += hammerH; sections++; }
        if (sections > 1) bodyH += (sections - 1) * divH;

        int totalH = TacticalChrome.Snap2(padTop + bodyH + padBot);

        // Anchor directly beneath Legion Doctrine HUD in the top-left tactical dock so fading in/out never shifts the dock anchor.
        Rectangle doctrineRect = TacticalDock.GetDoctrineHudRect(player, out _);
        int anchorY = doctrineRect.IsEmpty ? topY : doctrineRect.Bottom + TacticalDock.StackGap;
        int y = TacticalChrome.Snap2(Math.Min(anchorY, Math.Max(82, uiH - totalH - 16)));
        TacticalDock.MeterBottom = y + totalH;
        TacticalDock.MeterTick = Main.GameUpdateCount;

        float frameAlpha = Math.Max(_armorAlpha, Math.Max(_chainAlpha, _hammerAlpha));
        Color accent = DetermineFrameAccent(showArmor, showChain, showHammer, armor, arsenal);

        SpriteBatch sb = Main.spriteBatch;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, totalH), accent, frameAlpha);

        int innerX = x + 8;
        int innerW = w - 16;
        int curY = y + padTop;
        bool drewAny = false;

        if (showArmor)
        {
            DrawArmorSection(sb, innerX, curY, innerW, armorH, scale, armor, _armorAlpha);
            curY += armorH;
            drewAny = true;
        }

        if (showChain)
        {
            if (drewAny)
            {
                TacticalChrome.Divider(sb, innerX, curY + 2, innerW, Math.Min(frameAlpha, _chainAlpha));
                curY += divH;
            }
            DrawChainswordSection(sb, innerX, curY, innerW, chainH, scale, player, arsenal, _chainAlpha);
            curY += chainH;
            drewAny = true;
        }

        if (showHammer)
        {
            if (drewAny)
            {
                TacticalChrome.Divider(sb, innerX, curY + 2, innerW, Math.Min(frameAlpha, _hammerAlpha));
                curY += divH;
            }
            DrawHammerSection(sb, innerX, curY, innerW, hammerH, scale, arsenal, _hammerAlpha);
        }

        return true;
    }

    private static Color DetermineFrameAccent(bool showArmor, bool showChain, bool showHammer, PowerArmor armor, ArsenalState arsenal)
    {
        if (showChain && arsenal.ChainRipperReady && arsenal.ChainRev >= 60f)
            return TacticalChrome.EmberAmber;
        if (showChain && arsenal.ChainHeatTier >= 2)
            return TacticalChrome.AlertCrimson;
        if (showArmor && armor.IsTerminator)
            return TacticalChrome.StormCyan;
        if (showHammer && arsenal.HammerSurgeCooldown == 0)
            return TacticalChrome.StormCyan;
        return TacticalChrome.GoldBright;
    }

    private static void DrawArmorSection(SpriteBatch sb, int x, int y, int w, int h, float scale, PowerArmor armor, float alpha)
    {
        bool term = armor.IsTerminator;
        Color suitAccent = term ? TacticalChrome.StormCyan : TacticalChrome.GoldBright;

        // Top row: micro glyph + label + right-aligned percentage / lock status
        int glyphY = y + 2;
        if (term)
            TacticalChrome.DrawReactorGlyph(sb, x, glyphY, suitAccent, alpha);
        else
            TacticalChrome.DrawJetGlyph(sb, x, glyphY, suitAccent, alpha);

        string title;
        Color titleColor;
        float barRatio;
        Color barColor;

        if (armor.IsDonning)
        {
            title = TacticalChrome.SafeText("TacticalHud.Donning", "甲胄锁合", "ARMOR LOCK");
            titleColor = TacticalChrome.GoldText;
            barRatio = armor.DonningProgress;
            barColor = TacticalChrome.GoldBright;
        }
        else if (term)
        {
            title = TacticalChrome.SafeText("ArmorHud.Reactor", "反应堆能量", "REACTOR");
            titleColor = TacticalChrome.Parchment;
            barRatio = armor.ThrusterFuelRatio;
            barColor = armor.ThrusterFuel < armor.DashFuelCost
                ? TacticalChrome.EmberAmber
                : Color.Lerp(new Color(52, 148, 206), TacticalChrome.StormCyan, barRatio);
        }
        else
        {
            title = TacticalChrome.SafeText("ArmorHud.Thruster", "喷射燃料", "THRUSTER");
            titleColor = TacticalChrome.Parchment;
            barRatio = armor.ThrusterFuelRatio;
            barColor = armor.ThrusterFuel < armor.DashFuelCost
                ? TacticalChrome.AlertCrimson
                : Color.Lerp(TacticalChrome.EmberAmber, TacticalChrome.GoldBright, barRatio);
        }

        int labelX = x + 12;
        int pctW = TacticalChrome.Snap2(48f * scale);
        TacticalChrome.FittedText(
            sb,
            title,
            new Vector2(labelX, y + 6f * scale),
            titleColor * alpha,
            w - 12 - pctW,
            14f * scale,
            0.70f * scale,
            0.50f);

        string rightText = armor.ThrusterLockedOut && !armor.IsDonning
            ? TacticalChrome.SafeText("ArmorHud.Locked", "受控中", "LOCKED")
            : $"{(int)MathF.Round(barRatio * 100f)}%";
        Color rightColor = armor.ThrusterLockedOut && !armor.IsDonning
            ? TacticalChrome.AlertCrimson
            : barRatio >= 0.99f ? TacticalChrome.ReadyMint : TacticalChrome.GoldText;

        TacticalChrome.FittedText(
            sb,
            rightText,
            new Vector2(x + w, y + 6f * scale),
            rightColor * alpha,
            pctW,
            14f * scale,
            0.68f * scale,
            0.48f,
            1f);

        // Middle row: Fuel / Reactor gauge with Dash & Dive cost threshold ticks
        int barY = y + (scale < 0.95f ? 14 : 16);
        int barH = 8;
        ReadOnlySpan<float> ticks = armor.IsDonning
            ? ReadOnlySpan<float>.Empty
            : stackalloc float[] { armor.DashFuelCost / PowerArmor.MaxThrusterFuel, armor.DiveFuelCost / PowerArmor.MaxThrusterFuel };
        TacticalChrome.GaugeBar(sb, new Rectangle(x, barY, w, barH), barRatio, barColor, alpha, ticks);

        // Bottom row: 2 chips (Astartes: Dash | Dive) or 3 chips (Terminator: Dash | Dive | Halo)
        int chipY = barY + barH + (scale < 0.95f ? 2 : 4);
        int chipH = Math.Max(14, TacticalChrome.Snap2(y + h - chipY));
        int cols = term ? 3 : 2;
        int gap = 4;
        int chipW = TacticalChrome.Snap2((w - gap * (cols - 1)) / cols);
        float chipFont = (term ? 0.60f : 0.64f) * scale;

        // Chip 1: Directional Thruster Dash
        DrawManeuverChip(
            sb,
            new Rectangle(x, chipY, chipW, chipH),
            TacticalChrome.SafeText("TacticalHud.Dash", "冲刺", "DASH"),
            TacticalChrome.SafeText("TacticalHud.DashHint", "双击方向", "2x L/R"),
            armor.IsDashing,
            armor.CanDashNow,
            armor.DashCooldown,
            armor.DashCooldownRatio,
            armor.ThrusterLockedOut,
            armor.ThrusterFuel >= armor.DashFuelCost,
            showHint: !term && chipW >= 92,
            alpha,
            chipFont);

        // Chip 2: Powered Dive-Slam
        DrawManeuverChip(
            sb,
            new Rectangle(x + chipW + gap, chipY, chipW, chipH),
            TacticalChrome.SafeText("TacticalHud.Dive", "俯冲", "DIVE"),
            TacticalChrome.SafeText("TacticalHud.DiveHint", "下+跳", "DN+JMP"),
            armor.IsDiving,
            armor.CanDiveNow,
            armor.DiveCooldown,
            armor.DiveCooldownRatio,
            armor.ThrusterLockedOut,
            armor.ThrusterFuel >= armor.DiveFuelCost,
            showHint: !term && chipW >= 92,
            alpha,
            chipFont);

        // Chip 3 (Terminator only): Iron Halo Aegis
        if (term)
        {
            int x3 = x + (chipW + gap) * 2;
            int w3 = w - (chipW + gap) * 2;
            bool haloReady = armor.IronHaloReady;
            string haloName = TacticalChrome.SafeText("TacticalHud.Halo", "光环", "HALO");
            string haloText = haloReady
                ? haloName
                : $"{haloName} {(armor.IronHaloCooldownTicks + 59) / 60}s";
            Color haloBorder = haloReady ? TacticalChrome.StormCyan : TacticalChrome.GoldShadow;
            Color haloFace = haloReady ? new Color(22, 48, 62, 236) : new Color(24, 26, 36, 236);
            Color haloTextCol = haloReady ? TacticalChrome.StormCyan : TacticalChrome.SteelMuted;

            TacticalChrome.StatusChip(
                sb,
                new Rectangle(x3, chipY, w3, chipH),
                haloText,
                haloTextCol,
                haloBorder,
                haloFace,
                haloReady ? 1f : armor.IronHaloChargeRatio,
                TacticalChrome.StormCyan,
                alpha,
                chipFont);
        }
    }

    private static void DrawManeuverChip(
        SpriteBatch sb,
        Rectangle rect,
        string name,
        string hint,
        bool activeNow,
        bool readyNow,
        int cdTicks,
        float cdRatio,
        bool lockedOut,
        bool hasFuel,
        bool showHint,
        float alpha,
        float fontScale)
    {
        string text;
        Color textCol;
        Color borderCol;
        Color faceCol;
        float progress = 0f;
        Color progCol = TacticalChrome.GoldMid;

        if (activeNow)
        {
            text = name;
            textCol = Color.White;
            borderCol = TacticalChrome.GoldBright;
            faceCol = new Color(84, 62, 24, 240);
        }
        else if (lockedOut)
        {
            text = name;
            textCol = TacticalChrome.SteelMuted * 0.75f;
            borderCol = TacticalChrome.SteelSheen;
            faceCol = new Color(22, 24, 32, 232);
        }
        else if (cdTicks > 0)
        {
            text = $"{name} {cdTicks / 60f:0.0}s";
            textCol = TacticalChrome.EmberAmber;
            borderCol = TacticalChrome.GoldShadow;
            faceCol = new Color(24, 26, 36, 236);
            progress = 1f - cdRatio;
            progCol = TacticalChrome.EmberAmber;
        }
        else if (!hasFuel)
        {
            string low = TacticalChrome.SafeText("TacticalHud.LowFuel", "低能", "LOW");
            text = $"{name} {low}";
            textCol = TacticalChrome.SteelMuted;
            borderCol = TacticalChrome.SteelSheen;
            faceCol = new Color(24, 26, 36, 232);
        }
        else
        {
            text = showHint ? $"{name} {hint}" : name;
            textCol = readyNow ? TacticalChrome.ReadyMint : TacticalChrome.GoldText;
            borderCol = readyNow ? TacticalChrome.ReadyMint * 0.85f : TacticalChrome.GoldMid;
            faceCol = new Color(24, 42, 40, 236);
        }

        TacticalChrome.StatusChip(sb, rect, text, textCol, borderCol, faceCol, progress, progCol, alpha, fontScale);
    }

    private static void DrawChainswordSection(
        SpriteBatch sb,
        int x,
        int y,
        int w,
        int h,
        float scale,
        Player player,
        ArsenalState arsenal,
        float alpha)
    {
        float rev = arsenal.ChainRev;
        float ratio = MathHelper.Clamp(rev / ArsenalState.MaxChainRev, 0f, 1f);
        int tier = arsenal.ChainHeatTier;
        bool ripper = arsenal.ChainRipperReady && rev >= 60f;
        bool pulseOn = ripper && !BattleEffects.Reduced && ((Main.GameUpdateCount / 10) % 2 == 0);

        Color glyphCol = ripper ? TacticalChrome.GoldBright
            : tier == 2 ? TacticalChrome.AlertCrimson
            : tier == 1 ? TacticalChrome.EmberAmber
            : TacticalChrome.SteelMuted;

        TacticalChrome.DrawSawGlyph(sb, x, y + 2, glyphCol, alpha);

        string label;
        Color labelCol;
        if (ripper)
        {
            label = TacticalChrome.SafeText("TacticalHud.ChainRipper", "撕裂终结 [左键]", "RIPPER [LMB]");
            labelCol = pulseOn ? Color.White : TacticalChrome.GoldBright;
        }
        else if (tier == 2)
        {
            label = TacticalChrome.SafeText("TacticalHud.ChainRedline", "红温过载", "REDLINE");
            labelCol = TacticalChrome.AlertCrimson;
        }
        else if (tier == 1)
        {
            label = TacticalChrome.SafeText("TacticalHud.ChainWarm", "引擎升温", "HEATED");
            labelCol = TacticalChrome.EmberAmber;
        }
        else
        {
            label = TacticalChrome.SafeText("TacticalHud.ChainRev", "链锯转速", "CHAIN REV");
            labelCol = TacticalChrome.Parchment;
        }

        bool showComboPips = player.HeldItem?.ModItem is Chainsword && arsenal.ChainComboWindow > 0;
        int rightW = TacticalChrome.Snap2(showComboPips ? 56f * scale : 38f * scale);

        TacticalChrome.FittedText(
            sb,
            label,
            new Vector2(x + 12, y + 6f * scale),
            labelCol * alpha,
            w - 12 - rightW,
            14f * scale,
            0.70f * scale,
            0.48f);

        // Combo step pips (3 tiny 4x6 pixel bars) for Chainsword 3-hit cadence + numeric heat
        if (showComboPips)
        {
            int pipStartX = TacticalChrome.Snap2(x + w - 20);
            int pipY = TacticalChrome.Snap2(y + 3);
            int activeStep = arsenal.ChainComboStep == 0 ? 3 : arsenal.ChainComboStep;
            for (int i = 0; i < 3; i++)
            {
                Color pipCol = i < activeStep
                    ? (activeStep == 3 ? TacticalChrome.GoldBright : TacticalChrome.EmberAmber)
                    : TacticalChrome.SteelSheen;
                TacticalChrome.Px(sb, pipStartX + i * 6, pipY, 4, 6, pipCol * alpha);
            }
            TacticalChrome.FittedText(
                sb,
                $"{(int)MathF.Round(rev)}%",
                new Vector2(pipStartX - 4, y + 6f * scale),
                labelCol * alpha,
                34f * scale,
                14f * scale,
                0.66f * scale,
                0.48f,
                1f);
        }
        else
        {
            TacticalChrome.FittedText(
                sb,
                $"{(int)MathF.Round(rev)}%",
                new Vector2(x + w, y + 6f * scale),
                labelCol * alpha,
                rightW,
                14f * scale,
                0.68f * scale,
                0.48f,
                1f);
        }

        Color barCol = ripper
            ? Color.Lerp(TacticalChrome.EmberAmber, TacticalChrome.GoldBright, pulseOn ? 0.75f : 0.35f)
            : tier == 2
                ? TacticalChrome.AlertCrimson
                : tier == 1
                    ? TacticalChrome.EmberAmber
                    : new Color(118, 146, 178);

        int barY = y + (scale < 0.95f ? 16 : 18);
        ReadOnlySpan<float> ticks = stackalloc float[] { 0.35f, 0.60f, 0.75f };
        TacticalChrome.GaugeBar(sb, new Rectangle(x, barY, w, 8), ratio, barCol, alpha, ticks);
    }

    private static void DrawHammerSection(
        SpriteBatch sb,
        int x,
        int y,
        int w,
        int h,
        float scale,
        ArsenalState arsenal,
        float alpha)
    {
        int cd = arsenal.HammerSurgeCooldown;
        bool ready = cd <= 0;
        float ratio = ready ? 1f : 1f - MathHelper.Clamp(cd / (float)ArsenalState.MaxHammerSurgeCooldown, 0f, 1f);

        Color accent = ready ? TacticalChrome.StormCyan : TacticalChrome.GoldMid;
        TacticalChrome.DrawHammerGlyph(sb, x, y + 2, accent, alpha);

        string title = TacticalChrome.SafeText("TacticalHud.HammerSurge", "雷霆跃击", "THUNDER SURGE");
        string right = ready
            ? TacticalChrome.SafeText("TacticalHud.HammerReady", "就绪 [右键]", "READY [RMB]")
            : $"{cd / 60f:0.0}s";
        Color rightCol = ready ? TacticalChrome.ReadyMint : TacticalChrome.EmberAmber;

        int rightW = TacticalChrome.Snap2(ready ? 78f * scale : 42f * scale);
        TacticalChrome.FittedText(
            sb,
            title,
            new Vector2(x + 12, y + 6f * scale),
            TacticalChrome.Parchment * alpha,
            w - 12 - rightW,
            14f * scale,
            0.70f * scale,
            0.48f);

        TacticalChrome.FittedText(
            sb,
            right,
            new Vector2(x + w, y + 6f * scale),
            rightCol * alpha,
            rightW,
            14f * scale,
            0.68f * scale,
            0.48f,
            1f);

        Color barCol = ready
            ? TacticalChrome.StormCyan
            : Color.Lerp(new Color(74, 134, 198), TacticalChrome.GoldBright, ratio);

        int barY = y + (scale < 0.95f ? 16 : 18);
        TacticalChrome.GaugeBar(sb, new Rectangle(x, barY, w, 8), ratio, barCol, alpha);
    }
}
