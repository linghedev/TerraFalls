using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Counterplay;

/// <summary>
/// Compact, auto-yielding dark-gold gothic Counterplay telemetry strip anchored at bottom-right
/// (clear of top-left DoctrineUI/TacticalHud, top-center PlasmaHeatBar/DefenceView, bottom-left chat,
/// bottom-center boss bar, and top-right hearts/minimap).
/// Automatically suppressed whenever inventory, chat, maps, menus, walkers, or mod UIs are open.
/// Integrators can set ExternalHudManaged = true if they choose to embed these readouts inside TacticalHud.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class CounterplayHudSystem : ModSystem
{
    public static bool ExternalHudManaged;

    private const int WakeFadeTicks = 6;
    private const int HideFadeTicks = 22;

    private int _lingerTicks;
    private float _alpha;
    private PowerSuit _lastSuit = PowerSuit.None;
    private bool _wasActiveOrCooling;

    public override void OnWorldLoad() => ResetState();
    public override void OnWorldUnload() => ResetState();
    public override void Unload() => ResetState();

    private void ResetState()
    {
        _lingerTicks = 0;
        _alpha = 0f;
        _lastSuit = PowerSuit.None;
        _wasActiveOrCooling = false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || Main.gamePaused || ExternalHudManaged || !CounterplayPlayer.Enabled)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead || player.ghost)
        {
            ResetState();
            return;
        }

        if (player.GetModPlayer<WalkerPilot>().Model != Order.None || player.mount.Active)
        {
            _lingerTicks = 0;
            StepAlpha(ref _alpha, false);
            return;
        }

        var cp = player.GetModPlayer<CounterplayPlayer>();
        bool valid = cp.WearingPowerArmor;
        if (!valid)
        {
            _lingerTicks = 0;
            _wasActiveOrCooling = false;
            _lastSuit = PowerSuit.None;
            StepAlpha(ref _alpha, false);
            return;
        }

        // Brief discovery cue when equipping Astartes/Terminator armor, then yields screen space when idle.
        if (cp.ActiveSuit != _lastSuit)
            _lingerTicks = Math.Max(_lingerTicks, 150);
        _lastSuit = cp.ActiveSuit;

        bool busy = cp.ParryStage != CounterplayParryStage.None
            || cp.ParryCooldown > 0
            || cp.RiposteReady
            || cp.IsEvading
            || cp.EvadeCooldown > 0;

        if (busy)
        {
            _lingerTicks = 105;
            _wasActiveOrCooling = true;
        }
        else if (_wasActiveOrCooling)
        {
            _wasActiveOrCooling = false;
            _lingerTicks = Math.Max(_lingerTicks, 85);
        }
        else if (_lingerTicks > 0)
        {
            _lingerTicks--;
        }

        StepAlpha(ref _alpha, _lingerTicks > 0);
    }

    private static void StepAlpha(ref float value, bool wantVisible)
    {
        float step = wantVisible ? (1f / WakeFadeTicks) : (-1f / HideFadeTicks);
        value = MathHelper.Clamp(value + step, 0f, 1f);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        int insertAt = mouseTextIndex < 0 ? layers.Count : mouseTextIndex;
        layers.Insert(insertAt, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Counterplay Telemetry HUD",
            DrawHud,
            InterfaceScaleType.UI));
    }

    private bool DrawHud()
    {
        if (ExternalHudManaged || !CounterplayPlayer.Enabled || _alpha <= 0.02f)
            return true;

        Player player = Main.LocalPlayer;
        if (TacticalDock.IsHudSuppressed(player) || player.mount.Active)
            return true;

        var cp = player.GetModPlayer<CounterplayPlayer>();
        if (!cp.WearingPowerArmor)
            return true;

        int uiW = Math.Max(320, Main.screenWidth);
        int uiH = Math.Max(240, Main.screenHeight);
        float scale = uiW >= 1120 && uiH >= 640 ? 1.0f : (uiW >= 960 && uiH >= 540 ? 0.92f : 0.86f);

        bool heavy = cp.IsTerminator;
        bool showRiposte = cp.RiposteReady;
        int w = TacticalChrome.Snap2((heavy ? 214f : 204f) * scale);
        int riposteH = showRiposte ? TacticalChrome.Snap2(22f * scale) : 0;
        int chipH = TacticalChrome.Snap2(22f * scale);
        int headerH = TacticalChrome.Snap2(14f * scale);
        int h = TacticalChrome.Snap2(12 + headerH + chipH + (showRiposte ? riposteH + 4 : 0));

        // Bottom-right corner: completely clear of hotbar, buffs, top-left dock, top-center bar, chat, and boss bar.
        int x = TacticalChrome.Snap2(uiW - w - 18);
        int y = TacticalChrome.Snap2(uiH - h - 20);

        Color accent = DetermineAccent(cp, heavy);
        SpriteBatch sb = Main.spriteBatch;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, h), accent, _alpha);

        int innerX = x + 8;
        int innerW = w - 16;
        int curY = y + 6;

        // Compact header line
        string title = heavy
            ? CounterplayText.Get("Counterplay.HudTitleTerminator", "终结者反制", "TERM COUNTER")
            : CounterplayText.Get("Counterplay.HudTitleAstartes", "动力甲反制", "COUNTERPLAY");

        string statusRight = cp.IsParryWhiffRecovering
            ? CounterplayText.Get("Counterplay.GuardBroken", "破防受创", "OPEN")
            : cp.RiposteReady
                ? CounterplayText.Get("Counterplay.RiposteShort", "近战反击!", "RIPOSTE!")
                : cp.CounterplayLockedOut
                    ? CounterplayText.Get("Counterplay.Locked", "受限", "LOCK")
                    : CounterplayText.Get("Counterplay.Ready", "就绪", "READY");

        Color rightCol = cp.IsParryWhiffRecovering
            ? TacticalChrome.AlertCrimson
            : cp.RiposteReady
                ? (heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldBright)
                : cp.CounterplayLockedOut
                    ? TacticalChrome.AlertCrimson
                    : TacticalChrome.ReadyMint;

        TacticalChrome.FittedText(sb, title, new Vector2(innerX, curY + headerH * 0.45f),
            TacticalChrome.Parchment * _alpha, innerW * 0.56f, headerH, 0.66f * scale, 0.48f, 0f);
        TacticalChrome.FittedText(sb, statusRight, new Vector2(innerX + innerW, curY + headerH * 0.45f),
            rightCol * _alpha, innerW * 0.44f, headerH, 0.64f * scale, 0.48f, 1f);
        curY += headerH + 2;

        // Optional Riposte melee counterstrike countdown gauge
        if (showRiposte)
        {
            string riposteLabel = CounterplayText.Get("Counterplay.RiposteWindow", "反击窗口 {0:0.0}s", "RIPOSTE {0:0.0}s", cp.RiposteTicks / 60f);
            Color riposteFill = heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldBright;
            TacticalChrome.FittedText(sb, riposteLabel, new Vector2(innerX, curY + 5f * scale),
                riposteFill * _alpha, innerW, 12f * scale, 0.62f * scale, 0.46f, 0f);
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, curY + TacticalChrome.Snap2(11f * scale), innerW, 8),
                cp.RiposteWindowRatio, riposteFill, _alpha);
            curY += riposteH + 2;
        }

        // Two side-by-side readable cooldown/window chips: [X] Parry | [Z] Vector Evade
        int gap = 4;
        int chipW = TacticalChrome.Snap2((innerW - gap) / 2);
        float chipFont = 0.60f * scale;

        DrawParryChip(sb, new Rectangle(innerX, curY, chipW, chipH), cp, heavy, chipFont);
        DrawEvadeChip(sb, new Rectangle(innerX + chipW + gap, curY, innerW - chipW - gap, chipH), cp, heavy, chipFont);

        return true;
    }

    private static Color DetermineAccent(CounterplayPlayer cp, bool heavy)
    {
        if (cp.IsParryWhiffRecovering)
            return TacticalChrome.AlertCrimson;
        if (cp.IsParryActive || cp.RiposteReady)
            return heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldBright;
        if (cp.IsEvading)
            return heavy ? TacticalChrome.StormCyan : TacticalChrome.EmberAmber;
        return heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldMid;
    }

    private void DrawParryChip(SpriteBatch sb, Rectangle r, CounterplayPlayer cp, bool heavy, float fontScale)
    {
        string key = CounterplaySystem.ParryKeyLabel;
        string label;
        Color textCol;
        Color borderCol;
        Color faceCol;
        float fillRatio;
        Color fillCol;

        if (cp.IsParryActive)
        {
            label = CounterplayText.Get("Counterplay.ParryActive", "格挡中", "GUARD");
            textCol = TacticalChrome.Parchment;
            borderCol = heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldBright;
            faceCol = new Color(34, 42, 58, 236);
            fillRatio = cp.ParryWindowRatio;
            fillCol = borderCol;
        }
        else if (cp.IsParryWhiffRecovering)
        {
            label = CounterplayText.Get("Counterplay.ParryWhiff", "破防!", "OPEN!");
            textCol = TacticalChrome.AlertCrimson;
            borderCol = TacticalChrome.AlertCrimson;
            faceCol = new Color(46, 18, 22, 238);
            fillRatio = cp.ParryWindowRatio;
            fillCol = TacticalChrome.AlertCrimson;
        }
        else if (cp.ParryCooldown > 0)
        {
            label = $"[{key}] {cp.ParryCooldown / 60f:0.0}s";
            textCol = TacticalChrome.SteelMuted;
            borderCol = TacticalChrome.SteelSheen;
            faceCol = TacticalChrome.PlateTrench;
            fillRatio = 1f - cp.ParryCooldownRatio;
            fillCol = TacticalChrome.GoldMid;
        }
        else
        {
            label = $"[{key}] " + CounterplayText.Get("Counterplay.ParryName", "格挡", "PARRY");
            textCol = TacticalChrome.ReadyMint;
            borderCol = heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldBright;
            faceCol = new Color(24, 34, 40, 234);
            fillRatio = 1f;
            fillCol = borderCol;
        }

        TacticalChrome.StatusChip(sb, r, label, textCol, borderCol, faceCol, fillRatio, fillCol, _alpha, fontScale);
    }

    private void DrawEvadeChip(SpriteBatch sb, Rectangle r, CounterplayPlayer cp, bool heavy, float fontScale)
    {
        string key = CounterplaySystem.EvadeKeyLabel;
        string label;
        Color textCol;
        Color borderCol;
        Color faceCol;
        float fillRatio;
        Color fillCol;

        if (cp.IsEvading)
        {
            label = CounterplayText.Get("Counterplay.EvadeActive", "闪避中", "EVADE");
            textCol = TacticalChrome.Parchment;
            borderCol = heavy ? TacticalChrome.StormCyan : TacticalChrome.EmberAmber;
            faceCol = new Color(30, 42, 56, 236);
            fillRatio = 1f - cp.EvadeProgress;
            fillCol = borderCol;
        }
        else if (cp.EvadeCooldown > 0)
        {
            label = $"[{key}] {cp.EvadeCooldown / 60f:0.0}s";
            textCol = TacticalChrome.SteelMuted;
            borderCol = TacticalChrome.SteelSheen;
            faceCol = TacticalChrome.PlateTrench;
            fillRatio = 1f - cp.EvadeCooldownRatio;
            fillCol = heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldMid;
        }
        else
        {
            label = $"[{key}] " + CounterplayText.Get("Counterplay.EvadeName", "闪避", "EVADE");
            textCol = TacticalChrome.ReadyMint;
            borderCol = heavy ? TacticalChrome.StormCyan : TacticalChrome.GoldBright;
            faceCol = new Color(24, 34, 40, 234);
            fillRatio = 1f;
            fillCol = borderCol;
        }

        TacticalChrome.StatusChip(sb, r, label, textCol, borderCol, faceCol, fillRatio, fillCol, _alpha, fontScale);
    }
}
