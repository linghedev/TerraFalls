using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Doctrines;

[Autoload(Side = ModSide.Client)]
public sealed class DoctrineUISystem : ModSystem
{
    private UserInterface _ui;
    private GameTime _lastTime;
    private LegionCodexState _state;
    private bool _wasDrawingChat;

    public bool Open => _ui?.CurrentState != null;
    internal bool IsHudHovered { get; private set; }

    public override void Load()
    {
        _ui = new UserInterface();
        IsHudHovered = false;
        _wasDrawingChat = false;
    }

    public override void Unload()
    {
        _ui = null;
        _state = null;
        IsHudHovered = false;
        _wasDrawingChat = false;
    }

    public override void OnWorldUnload()
    {
        IsHudHovered = false;
        _wasDrawingChat = false;
        Close();
    }

    public void OpenCodex()
    {
        if (Main.gameMenu || Main.hideUI || Main.mapFullscreen || Main.ingameOptionsWindow
            || Main.inFancyUI || Main.editSign || Main.editChest || Main.hairWindow || Main.clothesWindow)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead || player.ghost)
            return;

        Ascension.WarAtlas.Close();
        ModContent.GetInstance<ManualSystem>()?.Close();
        ModContent.GetInstance<DebugPanelSystem>()?.Close();

        // Dismiss open vanilla modal screens cleanly so the Codex never stacks over inventory/NPC/chest UIs.
        if (Main.playerInventory) Main.playerInventory = false;
        if (player.talkNPC >= 0) player.SetTalkNPC(-1);
        if (player.sign >= 0) player.sign = -1;
        if (player.chest != -1) player.chest = -1;

        IsHudHovered = false;
        _state = new LegionCodexState(Close);
        _ui.SetState(_state);
        SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = 0.55f });
    }

    public void Close()
    {
        if (_ui?.CurrentState == null) return;
        _ui.SetState(null);
        _state = null;
        SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.45f });
    }

    public void Toggle()
    {
        if (Open) Close();
        else OpenCodex();
    }

    private static bool HasConflictingModalUi(Player player)
    {
        if (Main.gameMenu || Main.hideUI || Main.mapFullscreen
            || Main.ingameOptionsWindow || Main.inFancyUI
            || Main.playerInventory || Main.editSign || Main.editChest
            || Main.hairWindow || Main.clothesWindow)
            return true;

        if (player == null || !player.active || player.dead || player.ghost)
            return true;

        if (player.talkNPC >= 0 || player.sign >= 0 || player.chest != -1)
            return true;

        if (ModContent.GetInstance<ManualSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DebugPanelSystem>()?.Open == true) return true;
        return false;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        _lastTime = gameTime;
        if (!Open)
        {
            _wasDrawingChat = Main.drawingPlayerChat;
            return;
        }

        Player player = Main.LocalPlayer;
        bool escPressed = !Main.drawingPlayerChat && !_wasDrawingChat
            && Main.keyState.IsKeyDown(Keys.Escape) && Main.oldKeyState.IsKeyUp(Keys.Escape);
        _wasDrawingChat = Main.drawingPlayerChat;

        if (HasConflictingModalUi(player) || escPressed)
        {
            Close();
            return;
        }

        _ui.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        int hudInsertAt = mouseTextIndex < 0 ? layers.Count : mouseTextIndex;

        layers.Insert(hudInsertAt, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Legion Doctrine HUD",
            DrawTacticalHud,
            InterfaceScaleType.UI));

        if (Open && _lastTime != null && !HasConflictingModalUi(Main.LocalPlayer))
        {
            layers.Insert(FieldPage.OverlayIndex(layers), new LegacyGameInterfaceLayer(
                "Warhammer40kMod: Legion Codex",
                () =>
                {
                    _ui.Draw(Main.spriteBatch, _lastTime);
                    return true;
                },
                InterfaceScaleType.UI));
        }
    }

    private bool DrawTacticalHud()
    {
        Player player = Main.LocalPlayer;
        Rectangle box = TacticalDock.GetDoctrineHudRect(player, out float hudScale);
        if (box.IsEmpty)
        {
            IsHudHovered = false;
            return true;
        }

        var dp = player.GetModPlayer<DoctrinePlayer>();
        bool hasArmor = dp.HasPowerArmor;

        int h = box.Height;
        SpriteBatch sb = Main.spriteBatch;
        LegionProfile profile = LegionCatalog.Get(dp.SelectedLegion);
        int rank = dp.GetRank(dp.SelectedLegion);
        // Aiming at an enemy behind the meter must not open a modal or set
        // delayUseItem. The codex binding remains available during combat.
        bool hovering = !Open && box.Contains(Main.MouseScreen.ToPoint()) && !Ascension.Conquest.Busy;
        IsHudHovered = hovering;

        if (hovering)
        {
            player.mouseInterface = true;
            if (Main.mouseLeft && Main.mouseLeftRelease)
            {
                Main.mouseLeftRelease = false;
                OpenCodex();
            }
        }

        // Gothic obsidian & dark gold frame
        Color borderGold = !hasArmor ? new Color(110, 114, 126)
            : dp.ActiveTicks > 0 ? profile.Accent
            : dp.CooldownTicks > 0 ? new Color(176, 132, 62)
            : new Color(235, 194, 102);

        PanelInk.Fill(sb, box, new Color(10, 12, 22, 236));
        Rectangle inner = new(box.X + 2, box.Y + 2, box.Width - 4, box.Height - 4);
        PanelInk.Fill(sb, inner, hovering ? new Color(34, 42, 66, 245) : new Color(20, 26, 42, 240));
        PanelInk.Fill(sb, new Rectangle(inner.X, inner.Y, inner.Width, 2), borderGold * 0.9f);
        PanelInk.Fill(sb, new Rectangle(inner.X, inner.Y, 3, 8), borderGold);
        PanelInk.Fill(sb, new Rectangle(inner.Right - 3, inner.Y, 3, 8), borderGold);
        PanelInk.Fill(sb, new Rectangle(inner.X, inner.Bottom - 2, inner.Width, 2), borderGold * 0.45f);

        // Emblem + cooldown dark curtain
        int embPad = Math.Max(5, (int)MathF.Round(7f * hudScale));
        int embSize = Math.Max(26, h - embPad * 2);
        Rectangle embRect = new(box.X + embPad, box.Y + (h - embSize) / 2, embSize, embSize);
        DoctrineEmblems.Draw(sb, embRect, dp.SelectedLegion, !hasArmor);

        // Cooldown starts on cast. Keep the emblem lit for the active interval,
        // in sync with the colored bar and duration text below.
        if (dp.ActiveTicks <= 0 && dp.CooldownTicks > 0)
        {
            float cdRatio = MathHelper.Clamp(dp.CooldownTicks / (float)Math.Max(1, dp.MaxCooldownForCurrent), 0f, 1f);
            int maskH = (int)((embRect.Height - 4) * cdRatio);
            if (maskH > 0)
                PanelInk.Fill(sb, new Rectangle(embRect.X + 2, embRect.Bottom - 2 - maskH, embRect.Width - 4, maskH), new Color(6, 8, 14, 126));
        }

        // Text column
        int tx = embRect.Right + 7;
        int tw = box.Right - tx - 7;

        // Top line: Art name + Rank pips
        int pipW = hudScale < 0.9f ? 4 : 5;
        int pipH = hudScale < 0.9f ? 6 : 7;
        int pipStep = pipW + 2;
        int pipsWidth = pipStep * 3 + 4;
        DoctrineText.DrawFittedSingleLine(
            sb,
            DoctrineText.ArtName(dp.SelectedLegion),
            new Vector2(tx, box.Y + 14f * hudScale),
            hasArmor ? new Color(246, 220, 146) : Color.LightGray,
            tw - pipsWidth,
            0.78f * hudScale,
            0.56f * hudScale);

        int pipStartX = box.Right - 7 - pipStep * 3 + 2;
        int pipY = box.Y + (int)MathF.Round(10f * hudScale);
        for (int i = 0; i < 3; i++)
        {
            Rectangle pip = new(pipStartX + i * pipStep, pipY, pipW, pipH);
            PanelInk.Fill(sb, pip, i < rank ? new Color(242, 198, 92) : new Color(54, 62, 82));
        }

        // Middle bar: active duration or cooldown progress
        int barH = Math.Max(6, (int)MathF.Round(8f * hudScale));
        Rectangle barRect = new(tx, box.Y + (int)MathF.Round(25f * hudScale), tw, barH);
        if (dp.ActiveTicks > 0 && dp.ActiveMaxTicks > 0)
        {
            float ratio = MathHelper.Clamp(dp.ActiveTicks / (float)dp.ActiveMaxTicks, 0f, 1f);
            PanelInk.Bar(sb, barRect, ratio, profile.Accent);
        }
        else if (dp.CooldownTicks > 0)
        {
            float readyRatio = 1f - MathHelper.Clamp(dp.CooldownTicks / (float)Math.Max(1, dp.MaxCooldownForCurrent), 0f, 1f);
            PanelInk.Bar(sb, barRect, readyRatio, new Color(214, 134, 52));
        }
        else
        {
            PanelInk.Bar(sb, barRect, hasArmor ? 1f : 0f, hasArmor ? new Color(235, 194, 96) : new Color(80, 86, 102));
        }

        // Bottom status line
        string status;
        Color statusColor;
        if (!hasArmor)
        {
            status = DoctrineText.Get("HUD.NoArmor");
            statusColor = Color.Orange;
        }
        else if (DoctrineTargetFilter.IsProvingGroundActive() || player.CCed || player.noItems)
        {
            status = DoctrineText.Get(DoctrineTargetFilter.IsProvingGroundActive() ? "UI.Drill" : "UI.Disabled");
            statusColor = Color.Orange;
        }
        else if (dp.ActiveTicks > 0)
        {
            status = $"{DoctrineText.Get("UI.Active")} {dp.ActiveTicks / 60f:0.0}s";
            statusColor = profile.Accent;
        }
        else if (dp.CooldownTicks > 0)
        {
            status = $"{dp.CooldownTicks / 60f:0.0}s  ·  [{DoctrineSystem.CodexKeyLabel}]";
            statusColor = new Color(244, 184, 108);
        }
        else
        {
            status = $"{DoctrineText.Get("UI.Ready")} [{DoctrineSystem.ArtKeyLabel}]  ·  [{DoctrineSystem.CodexKeyLabel}]";
            statusColor = new Color(152, 242, 168);
        }

        if (dp.DebugUnlockAll)
            status = $"{DoctrineText.Get("UI.Trial")} · {status}";

        DoctrineText.DrawFittedSingleLine(
            sb,
            status,
            new Vector2(tx, box.Y + 43f * hudScale),
            statusColor,
            tw,
            0.70f * hudScale,
            0.52f * hudScale);

        return true;
    }
}

internal sealed class LegionCodexState : UIState
{
    private const float BaseW = 780f;
    private const float BaseH = 540f;

    private readonly Action _close;
    private readonly List<LegionId> _filtered = new(LegionCatalog.Count);

    private int _filterTab; // 0=All, 1=Loyalist, 2=Traitor, 3=Chapter
    private LegionId _previewLegion;
    private float _scale = 1f;
    private int _lastScreenW;
    private int _lastScreenH;
    private float _lastUiScale;
    private Rectangle _panelRect;
    private bool _clickConsumed;

    // Cached interactive rects recomputed cleanly on layout
    private Rectangle _closeRect;
    private readonly Rectangle[] _tabRects = new Rectangle[4];
    private readonly Rectangle[] _cardRects = new Rectangle[LegionCatalog.Count];
    private readonly (string First, string Second)[] _cardNames = new (string, string)[LegionCatalog.Count];
    private Rectangle _equipRect;
    private readonly Rectangle[] _debugRects = new Rectangle[4];

    private static readonly Color BgOuter = new(9, 11, 20, 255);
    private static readonly Color BgBody = new(19, 24, 38, 253);
    private static readonly Color BgCard = new(27, 34, 52, 246);
    private static readonly Color BgCardLocked = new(20, 23, 33, 242);
    private static readonly Color GoldTrim = new(216, 174, 82);
    private static readonly Color GoldBright = new(246, 214, 128);
    private static readonly Color SlateDim = new(148, 162, 184);

    internal LegionCodexState(Action close)
    {
        _close = close;
        var dp = Main.LocalPlayer?.GetModPlayer<DoctrinePlayer>();
        _previewLegion = dp != null ? dp.SelectedLegion : LegionId.Ultramarines;
        // Narrow English cards have room for two lines above the rank pips. Measure once
        // per opening, and keep the full name even on small screens and translated clients.
        for (int i = 0; i < LegionCatalog.Count; i++)
        {
            string name = DoctrineText.LegionName((LegionId)i);
            int split = name.IndexOf(' ');
            if (split > 0 && FontAssets.MouseText.Value.MeasureString(name).X * 0.57f > 58f)
            {
                for (int next = name.IndexOf(' ', split + 1); next > 0; next = name.IndexOf(' ', next + 1))
                    if (Math.Abs(next * 2 - name.Length) < Math.Abs(split * 2 - name.Length)) split = next;
                _cardNames[i] = (name[..split], name[(split + 1)..]);
            }
            else
                _cardNames[i] = (name, null);
        }
        RebuildFilter();
    }

    private void RebuildFilter()
    {
        _filtered.Clear();
        for (int i = 0; i < LegionCatalog.Count; i++)
        {
            var p = LegionCatalog.All[i];
            if (_filterTab == 0
                || (_filterTab == 1 && p.Allegiance == LegionAllegiance.Loyalist)
                || (_filterTab == 2 && p.Allegiance == LegionAllegiance.Traitor)
                || (_filterTab == 3 && p.Allegiance == LegionAllegiance.Chapter))
            {
                _filtered.Add(p.Id);
            }
        }
    }

    private int S(float v) => (int)MathF.Round(v * _scale);

    private void EnsureLayout()
    {
        // Both UpdateUI and InterfaceScaleType.UI run under PlayerInput.SetZoom_UI(), so Main.screenWidth/Height
        // are already divided by Main.UIScale. Dividing again shifted the panel off-center at 125% UIScale.
        int sw = Math.Max(320, Main.screenWidth);
        int sh = Math.Max(240, Main.screenHeight);
        if (sw == _lastScreenW && sh == _lastScreenH && MathF.Abs(_lastUiScale - Main.UIScale) < 0.001f && _panelRect.Width > 0)
            return;

        _lastScreenW = sw;
        _lastScreenH = sh;
        _lastUiScale = Main.UIScale;
        _scale = Math.Clamp(Math.Min((sw - 20f) / BaseW, (sh - 20f) / BaseH), 0.62f, 1f);

        int pw = S(BaseW);
        int ph = S(BaseH);
        int px = Math.Max(8, (sw - pw) / 2);
        int py = Math.Max(8, (sh - ph) / 2);
        _panelRect = new Rectangle(px, py, pw, ph);

        _closeRect = new Rectangle(px + S(734), py + S(10), S(34), S(28));

        for (int i = 0; i < 4; i++)
            _tabRects[i] = new Rectangle(px + S(14 + i * 111), py + S(50), S(106), S(28));

        // 4 columns x 6 rows = 24 cards
        for (int i = 0; i < LegionCatalog.Count; i++)
        {
            int col = i % 4;
            int row = i / 4;
            _cardRects[i] = new Rectangle(px + S(14 + col * 111), py + S(86 + row * 66), S(106), S(60));
        }

        _equipRect = new Rectangle(px + S(476), py + S(447), S(280), S(32));

        for (int i = 0; i < 4; i++)
            _debugRects[i] = new Rectangle(px + S(450 + i * 80), py + S(499), S(76), S(28));
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        EnsureLayout();

        // While the player actively opens chat, let chat own cursor/scroll/clicks unobstructed.
        if (Main.drawingPlayerChat)
        {
            _clickConsumed = false;
            return;
        }

        Point mouse = Main.MouseScreen.ToPoint();
        if (_panelRect.Contains(mouse))
        {
            Main.LocalPlayer.mouseInterface = true;
            PlayerInput.LockVanillaMouseScroll("Warhammer40kMod: Legion Codex");
        }

        if (Main.mouseLeft && Main.mouseLeftRelease && !_clickConsumed)
        {
            HandleClick(mouse);
            _clickConsumed = true;
        }
        else if (!Main.mouseLeft)
        {
            _clickConsumed = false;
        }
    }

    private void HandleClick(Point mouse)
    {
        if (!_panelRect.Contains(mouse))
            return;

        Main.mouseLeftRelease = false;
        Player player = Main.LocalPlayer;
        var dp = player.GetModPlayer<DoctrinePlayer>();

        if (_closeRect.Contains(mouse))
        {
            _close?.Invoke();
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            if (_tabRects[i].Contains(mouse))
            {
                _filterTab = i;
                RebuildFilter();
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.48f });
                return;
            }
        }

        for (int i = 0; i < _filtered.Count && i < _cardRects.Length; i++)
        {
            if (_cardRects[i].Contains(mouse))
            {
                LegionId clicked = _filtered[i];
                if (_previewLegion == clicked && dp.IsUnlocked(clicked))
                    dp.RequestSelectLegion(clicked);
                else
                    _previewLegion = clicked;
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
                return;
            }
        }

        if (_equipRect.Contains(mouse))
        {
            if (dp.IsUnlocked(_previewLegion))
            {
                dp.RequestSelectLegion(_previewLegion);
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.62f });
            }
            else
            {
                Main.NewText(DoctrineText.Get("Msg.Locked", DoctrineText.LegionName(_previewLegion)), Color.Orange);
            }
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (_debugRects[0].Contains(mouse))
            {
                LegionDebugApi.UnlockAll(player, !dp.DebugUnlockAll);
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.55f });
            }
            else if (_debugRects[1].Contains(mouse))
            {
                LegionDebugApi.ResetCooldown(player);
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.55f });
            }
            else if (_debugRects[2].Contains(mouse))
            {
                LegionDebugApi.SetRank(player, _previewLegion, 3);
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.55f });
            }
            else if (_debugRects[3].Contains(mouse))
            {
                LegionId preview = _previewLegion;
                _close?.Invoke();
                LegionDebugApi.TestCast(player, preview);
            }
        }
    }

    protected override void DrawSelf(SpriteBatch sb)
    {
        EnsureLayout();
        Player player = Main.LocalPlayer;
        if (player == null || !player.active) return;

        var dp = player.GetModPlayer<DoctrinePlayer>();
        var oath = player.GetModPlayer<OathPlayer>();
        Point mouse = Main.drawingPlayerChat ? new Point(-9999, -9999) : Main.MouseScreen.ToPoint();

        if (!Main.drawingPlayerChat)
            PanelInk.Fill(sb, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.Black * 0.36f);

        // Subtle restrained drop shadow + fully opaque gothic panel frame so passive chat/tips behind cannot bleed through
        PanelInk.Fill(sb, new Rectangle(_panelRect.X + 4, _panelRect.Y + 4, _panelRect.Width, _panelRect.Height), new Color(4, 6, 12, 132));
        DrawGothicBox(sb, _panelRect, BgBody, GoldTrim, 2);
        PanelInk.Fill(sb, new Rectangle(_panelRect.X + S(12), _panelRect.Y + S(44), _panelRect.Width - S(24), 2), GoldTrim * 0.45f);
        PanelInk.Fill(sb, new Rectangle(_panelRect.X + S(12), _panelRect.Y + S(492), _panelRect.Width - S(24), 2), GoldTrim * 0.45f);

        // Header
        DoctrineEmblems.Draw(sb, new Rectangle(_panelRect.X + S(14), _panelRect.Y + S(9), S(28), S(28)), dp.SelectedLegion);
        DoctrineText.DrawFittedSingleLine(
            sb,
            DoctrineText.Get("UI.Title"),
            new Vector2(_panelRect.X + S(50), _panelRect.Y + S(23)),
            GoldBright,
            S(370),
            1.02f * _scale,
            0.72f * _scale);

        // Header unlocked & oath completed pills
        Rectangle unlockPill = new(_panelRect.X + S(430), _panelRect.Y + S(10), S(144), S(28));
        DrawGothicBox(sb, unlockPill, new Color(16, 22, 36, 240), GoldTrim * 0.65f, 1);
        string unlockedBadge = dp.DebugUnlockAll
            ? DoctrineText.Get("UI.Trial")
            : PagesText.Get("Doctrines.UI.UnlockedBadge", "军团 {0}/{1}", "Legions {0}/{1}", dp.CountUnlocked(), LegionCatalog.Count);
        DoctrineText.DrawFittedSingleLine(
            sb,
            unlockedBadge,
            new Vector2(unlockPill.Center.X, unlockPill.Center.Y),
            dp.DebugUnlockAll ? new Color(148, 244, 174) : GoldTrim,
            unlockPill.Width - S(10),
            0.78f * _scale,
            0.58f * _scale,
            0.5f);

        int oathDone = oath?.CompletedCount ?? 0;
        Rectangle oathPill = new(_panelRect.X + S(580), _panelRect.Y + S(10), S(146), S(28));
        Color oathPillBorder = oathDone > 0 ? new Color(128, 226, 162) : GoldTrim * 0.65f;
        DrawGothicBox(sb, oathPill, oathDone > 0 ? new Color(20, 44, 42, 240) : new Color(16, 22, 36, 240), oathPillBorder, 1);
        string oathBadge = PagesText.Get("Doctrines.UI.OathCount", "誓约 {0}/{1}", "Oaths {0}/{1}", oathDone, LegionCatalog.Count);
        DoctrineText.DrawFittedSingleLine(
            sb,
            oathBadge,
            new Vector2(oathPill.Center.X, oathPill.Center.Y),
            oathDone > 0 ? new Color(148, 244, 174) : GoldBright,
            oathPill.Width - S(10),
            0.78f * _scale,
            0.58f * _scale,
            0.5f);

        DrawButton(sb, _closeRect, "X", new Color(108, 42, 54), Color.White, _closeRect.Contains(mouse), false, 0.84f * _scale);

        // Filter tabs
        string[] tabKeys = ["UI.FilterAll", "UI.FilterLoyalist", "UI.FilterTraitor", "UI.FilterChapter"];
        for (int i = 0; i < 4; i++)
        {
            DrawButton(sb, _tabRects[i], DoctrineText.Get(tabKeys[i]), new Color(36, 46, 68),
                _filterTab == i ? GoldBright : Color.White, _tabRects[i].Contains(mouse), _filterTab == i, 0.76f * _scale);
        }

        // Armor status banner (top-right above inspector)
        Rectangle armorPill = new(_panelRect.X + S(466), _panelRect.Y + S(50), S(300), S(28));
        bool hasArmor = dp.HasPowerArmor;
        bool term = dp.IsTerminator;
        Color armorBg = !hasArmor ? new Color(74, 34, 38, 225) : term ? new Color(56, 46, 22, 235) : new Color(24, 58, 70, 235);
        Color armorTextCol = !hasArmor ? new Color(255, 168, 120) : term ? GoldBright : new Color(138, 236, 178);
        DrawGothicBox(sb, armorPill, armorBg, armorTextCol * 0.7f, 1);
        bool walker = player.GetModPlayer<WalkerPilot>().Model != Order.None;
        bool drill = DoctrineTargetFilter.IsProvingGroundActive();
        bool disabled = player.CCed || player.noItems;
        if (walker || drill || disabled || dp.CooldownTicks > 0)
        {
            armorBg = new Color(60, 42, 24, 236);
            armorTextCol = new Color(246, 193, 122);
        }
        string armorText = walker ? DoctrineText.Get("UI.Walker")
            : !hasArmor ? DoctrineText.Get("UI.NeedArmor")
            : drill ? DoctrineText.Get("UI.Drill")
            : disabled ? DoctrineText.Get("UI.Disabled")
            : dp.CooldownTicks > 0 ? DoctrineText.Get("UI.CooldownStat", dp.CooldownTicks / 60f)
            : term ? DoctrineText.Get("UI.ArmorTerminator")
            : DoctrineText.Get("UI.ArmorAstartes");
        DoctrineText.DrawFittedSingleLine(sb, armorText, new Vector2(armorPill.Center.X, armorPill.Center.Y),
            armorTextCol, armorPill.Width - S(12), 0.72f * _scale, 0.52f * _scale, 0.5f);

        // Left 4x6 Legion Card Grid
        for (int i = 0; i < _filtered.Count && i < _cardRects.Length; i++)
        {
            LegionId id = _filtered[i];
            Rectangle card = _cardRects[i];
            bool unlocked = dp.IsUnlocked(id);
            bool selected = dp.SelectedLegion == id;
            bool previewed = _previewLegion == id;
            bool hovered = card.Contains(mouse);
            LegionProfile profile = LegionCatalog.Get(id);

            Color fill = !unlocked ? BgCardLocked : selected ? new Color(34, 58, 72, 246) : BgCard;
            if (hovered) fill = Color.Lerp(fill, Color.White, 0.10f);
            Color border = previewed ? GoldBright : selected ? profile.Accent : unlocked ? GoldTrim * 0.55f : new Color(64, 68, 82);

            DrawGothicBox(sb, card, fill, border, previewed ? 2 : 1);

            int emb = S(32);
            Rectangle embRect = new(card.X + S(5), card.Y + (card.Height - emb) / 2, emb, emb);
            DoctrineEmblems.Draw(sb, embRect, id, !unlocked);

            int textX = embRect.Right + S(5);
            int textW = card.Right - textX - S(4);
            var (first, second) = _cardNames[(int)id];
            bool wrap = second != null;
            Color nameInk = unlocked ? (selected ? GoldBright : Color.White) : SlateDim;
            DoctrineText.DrawFittedSingleLine(sb, first,
                new Vector2(textX, card.Y + S(wrap ? 12 : 19)), nameInk, textW,
                (wrap ? 0.63f : 0.74f) * _scale, 0.46f * _scale);
            if (wrap)
                DoctrineText.DrawFittedSingleLine(sb, second, new Vector2(textX, card.Y + S(26)),
                    nameInk, textW, 0.63f * _scale, 0.46f * _scale);

            // Rank pips or Locked indicator + Honored Oath seal pip on bottom row
            bool honored = oath != null && oath.Honored(id);
            if (unlocked)
            {
                int rank = dp.GetRank(id);
                for (int r = 0; r < 3; r++)
                {
                    Rectangle pip = new(textX + r * S(9), card.Y + S(wrap ? 42 : 38), S(6), S(7));
                    PanelInk.Fill(sb, pip, r < rank ? GoldBright : new Color(56, 64, 84));
                }
                if (honored)
                {
                    int sealX = selected ? card.Right - S(20) : card.Right - S(11);
                    Rectangle sealOuter = new(sealX, card.Y + S(wrap ? 42 : 38), S(6), S(7));
                    PanelInk.Fill(sb, sealOuter, GoldBright);
                    PanelInk.Fill(sb, new Rectangle(sealOuter.X + 2, sealOuter.Y + 2, Math.Max(2, sealOuter.Width - 4), Math.Max(2, sealOuter.Height - 4)), new Color(206, 46, 54));
                }
                if (selected)
                {
                    Rectangle dot = new(card.Right - S(11), card.Y + S(wrap ? 42 : 38), S(6), S(7));
                    PanelInk.Fill(sb, dot, new Color(128, 240, 158));
                }
            }
            else
            {
                DoctrineText.DrawFittedSingleLine(
                    sb,
                    DoctrineText.Get("UI.Locked"),
                    new Vector2(textX, card.Y + S(wrap ? 46 : 42)),
                    new Color(186, 134, 92),
                    textW,
                    0.62f * _scale,
                    0.48f * _scale);
            }
        }

        // Right Inspector Pane
        DrawInspector(sb, dp, oath, mouse);

        // Footer: Keybind hint + Single-Player Debug Controls
        string keyHint = DoctrineText.Get("UI.HintKeys", DoctrineSystem.ArtKeyLabel, DoctrineSystem.CodexKeyLabel);
        int hintWidth = Main.netMode == NetmodeID.SinglePlayer ? S(422) : S(748);
        DoctrineText.DrawFittedSingleLine(
            sb,
            keyHint,
            new Vector2(_panelRect.X + S(16), _panelRect.Y + S(513)),
            new Color(196, 212, 228),
            hintWidth,
            0.76f * _scale,
            0.56f * _scale);

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            string[] dbgKeys = [dp.DebugUnlockAll ? "UI.EndTrial" : "UI.DebugUnlock", "UI.DebugResetCd", "UI.DebugRankMax", "UI.DebugCast"];
            for (int i = 0; i < 4; i++)
            {
                bool lit = i == 0 && dp.DebugUnlockAll;
                DrawButton(sb, _debugRects[i], DoctrineText.Get(dbgKeys[i]),
                    new Color(62, 46, 86), lit ? Color.LightGreen : GoldBright,
                    _debugRects[i].Contains(mouse), lit, 0.68f * _scale);
            }
        }
    }

    private void DrawInspector(SpriteBatch sb, DoctrinePlayer dp, OathPlayer oath, Point mouse)
    {
        Rectangle pane = new(_panelRect.X + S(466), _panelRect.Y + S(86), S(300), S(400));
        LegionProfile profile = LegionCatalog.Get(_previewLegion);
        bool unlocked = dp.IsUnlocked(_previewLegion);
        bool equipped = dp.SelectedLegion == _previewLegion;
        int rank = dp.GetRank(_previewLegion);
        int xp = dp.GetXp(_previewLegion);
        int nextXp = LegionCatalog.XpForNextRank(xp);

        DrawGothicBox(sb, pane, new Color(15, 20, 32, 246), GoldTrim * 0.8f, 2);

        // Top Heraldry + Name + Tags
        Rectangle bigEmb = new(pane.X + S(10), pane.Y + S(8), S(48), S(48));
        DoctrineEmblems.Draw(sb, bigEmb, _previewLegion, !unlocked);

        int hx = bigEmb.Right + S(10);
        int hw = pane.Right - hx - S(10);
        DoctrineText.DrawFittedSingleLine(sb, DoctrineText.LegionName(_previewLegion),
            new Vector2(hx, pane.Y + S(20)), GoldBright, hw, 0.94f * _scale, 0.66f * _scale);

        string subTag = $"{DoctrineText.AllegianceText(profile.Allegiance)}  ·  {DoctrineText.ArchetypeText(profile.Archetype)}";
        DoctrineText.DrawFittedSingleLine(sb, subTag,
            new Vector2(hx, pane.Y + S(42)), profile.Accent, hw, 0.72f * _scale, 0.54f * _scale);

        // Mastery XP bar
        int y = pane.Y + S(62);
        string rankLine = rank >= LegionCatalog.MaxRank
            ? DoctrineText.Get("UI.RankMax")
            : $"{DoctrineText.Get("UI.Rank", rank)}  ({xp}/{nextXp})";
        DoctrineText.DrawFittedSingleLine(sb, rankLine, new Vector2(pane.X + S(12), y + S(6)),
            rank >= 3 ? GoldBright : Color.White, pane.Width - S(24), 0.72f * _scale, 0.54f * _scale);

        float xpFill = rank >= 3 ? 1f : MathHelper.Clamp(xp / (float)Math.Max(1, nextXp), 0f, 1f);
        PanelInk.Bar(sb, new Rectangle(pane.X + S(12), y + S(16), pane.Width - S(24), S(7)), xpFill, GoldTrim);

        // Tactical Art description box
        Rectangle artBox = new(pane.X + S(10), pane.Y + S(90), pane.Width - S(20), S(112));
        DrawGothicBox(sb, artBox, new Color(22, 29, 46, 238), profile.Accent * 0.55f, 1);

        DoctrineText.DrawFittedSingleLine(sb, DoctrineText.ArtName(_previewLegion),
            new Vector2(artBox.X + S(8), artBox.Y + S(13)), GoldBright, artBox.Width - S(16), 0.82f * _scale, 0.58f * _scale);

        PowerSuit suit = dp.HasPowerArmor ? (dp.IsTerminator ? PowerSuit.Terminator : PowerSuit.Astartes) : PowerSuit.Astartes;
        int scaledDmg = DoctrineTargetFilter.ComputeScaledDamage(Main.LocalPlayer, profile, rank, suit);
        float cdSec = DoctrineTargetFilter.ComputeCooldown(profile, rank, suit) / 60f;
        string stats = $"{DoctrineText.Get("UI.CooldownStat", cdSec)}   ·   {DoctrineText.Get("UI.PowerStat", scaledDmg)}";
        DoctrineText.DrawFittedSingleLine(sb, stats,
            new Vector2(artBox.X + S(8), artBox.Y + S(30)), new Color(172, 224, 248), artBox.Width - S(16), 0.68f * _scale, 0.50f * _scale);

        DoctrineText.DrawWrapped(
            sb,
            DoctrineText.ArtSummary(_previewLegion),
            new Vector2(artBox.X + S(8), artBox.Y + S(42)),
            new Color(226, 232, 242),
            artBox.Width - S(16),
            4,
            S(16),
            0.66f * _scale);

        // Rank III Upgrade OR Unlock Requirement box
        Rectangle infoBox = new(pane.X + S(10), pane.Y + S(207), pane.Width - S(20), S(54));
        Color infoAccent = unlocked ? new Color(128, 226, 162) : new Color(238, 166, 78);
        DrawGothicBox(sb, infoBox, new Color(20, 26, 40, 238), infoAccent * 0.55f, 1);

        string infoHeader = unlocked ? DoctrineText.Get("UI.Rank3Header") : DoctrineText.Get("UI.UnlockHeader");
        string infoBody = unlocked ? DoctrineText.ArtRank3Note(_previewLegion) : DoctrineText.UnlockText(profile.Unlock);
        DoctrineText.DrawFittedSingleLine(sb, infoHeader,
            new Vector2(infoBox.X + S(8), infoBox.Y + S(11)), infoAccent, infoBox.Width - S(16), 0.70f * _scale, 0.52f * _scale);
        DoctrineText.DrawWrapped(sb, infoBody,
            new Vector2(infoBox.X + S(8), infoBox.Y + S(22)), Color.White, infoBox.Width - S(16), 2, S(15), 0.65f * _scale);

        // Legion Oath Objective, Progress & Reward box
        Rectangle oathBox = new(pane.X + S(10), pane.Y + S(266), pane.Width - S(20), S(90));
        bool honored = oath != null && oath.Honored(_previewLegion);
        bool traitLive = oath != null && oath.IsActiveBonus(_previewLegion);
        Color oathAccent = honored ? new Color(136, 239, 164) : unlocked ? GoldBright : new Color(238, 166, 78);
        Color oathFill = honored ? new Color(18, 38, 38, 242) : new Color(20, 25, 40, 242);
        DrawGothicBox(sb, oathBox, oathFill, oathAccent * 0.72f, 1);

        string oathTitle = PagesText.Get("Doctrines.UI.OathHeader", "军团誓约", "Legion Oath");
        string oathState = traitLive
            ? PagesText.Get("Doctrines.UI.OathActive", "特长生效", "Trait Active")
            : honored
                ? PagesText.Get("Doctrines.UI.OathHonored", "已达成", "Honored")
                : unlocked
                    ? PagesText.Get("Doctrines.UI.OathInProgress", "进行中", "In Progress")
                    : PagesText.Get("Doctrines.UI.OathLocked", "解锁后推进", "Unlock first");

        if (!honored && unlocked && oath != null && OathValidator.IsDebugOrTrialBlocked(dp.Player))
        {
            oathState = oath.IsDebugAssistBlocked
                ? PagesText.Get("Doctrines.UI.OathTimedPause", "调试暂停 {0}秒", "Paused {0}s", oath.AssistSeconds)
                : PagesText.Get("Doctrines.UI.OathPaused", "演练暂停", "Trial paused");
        }
        DoctrineText.DrawFittedSingleLine(sb, oathTitle,
            new Vector2(oathBox.X + S(8), oathBox.Y + S(11)), oathAccent, S(128), 0.70f * _scale, 0.52f * _scale);
        DoctrineText.DrawFittedSingleLine(sb, oathState,
            new Vector2(oathBox.Right - S(8), oathBox.Y + S(11)), oathAccent, S(124), 0.68f * _scale, 0.50f * _scale, 1f);

        string objective = oath?.Objective(_previewLegion) ?? string.Empty;
        string reward = oath != null
            ? PagesText.Get("Doctrines.UI.OathRewardPrefix", "奖励：{0}", "Reward: {0}", oath.Reward(_previewLegion))
            : string.Empty;

        DoctrineText.DrawWrapped(sb, objective,
            new Vector2(oathBox.X + S(8), oathBox.Y + S(21)), Color.White, oathBox.Width - S(16), 2, S(15), 0.63f * _scale);

        PanelInk.Fill(sb, new Rectangle(oathBox.X + S(8), oathBox.Y + S(53), oathBox.Width - S(16), 1), oathAccent * 0.35f);

        DoctrineText.DrawWrapped(sb, reward,
            new Vector2(oathBox.X + S(8), oathBox.Y + S(56)), honored ? new Color(184, 246, 202) : GoldBright,
            oathBox.Width - S(16), 2, S(15), 0.61f * _scale);

        // Equip / Equipped / Locked button
        string btnText = !unlocked ? DoctrineText.Get("UI.Locked")
            : equipped ? DoctrineText.Get("UI.Equipped")
            : DoctrineText.Get("UI.Equip");
        Color btnFill = !unlocked ? new Color(54, 48, 52)
            : equipped ? new Color(32, 92, 74)
            : new Color(108, 78, 32);
        Color btnTextCol = !unlocked ? SlateDim : equipped ? new Color(148, 244, 174) : GoldBright;

        DrawButton(sb, _equipRect, btnText, btnFill, btnTextCol, unlocked && _equipRect.Contains(mouse), equipped, 0.82f * _scale);
    }

    private static void DrawGothicBox(SpriteBatch sb, Rectangle r, Color fill, Color border, int thickness)
    {
        PanelInk.Fill(sb, r, BgOuter);
        Rectangle inner = new(r.X + thickness, r.Y + thickness, r.Width - thickness * 2, r.Height - thickness * 2);
        PanelInk.Fill(sb, inner, fill);
        PanelInk.Fill(sb, new Rectangle(r.X, r.Y, r.Width, thickness), border * 0.9f);
        PanelInk.Fill(sb, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), border * 0.55f);
        PanelInk.Fill(sb, new Rectangle(r.X, r.Y, thickness, r.Height), border * 0.7f);
        PanelInk.Fill(sb, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), border * 0.7f);
        // Gothic brass corner accents
        PanelInk.Fill(sb, new Rectangle(r.X, r.Y, 6, 2), border);
        PanelInk.Fill(sb, new Rectangle(r.Right - 6, r.Y, 6, 2), border);
    }

    private static void DrawButton(SpriteBatch sb, Rectangle r, string label, Color fill, Color textColor,
        bool hovered, bool active, float fontScale)
    {
        Color face = active ? Color.Lerp(fill, new Color(72, 118, 124), 0.45f) : fill;
        if (hovered) face = Color.Lerp(face, Color.White, 0.14f);
        Color border = active ? GoldBright : hovered ? GoldTrim : new Color(92, 102, 124);
        DrawGothicBox(sb, r, face, border, 2);
        DoctrineText.DrawFittedSingleLine(sb, label, r.Center.ToVector2(), textColor, r.Width - 10, fontScale, fontScale * 0.7f, 0.5f);
    }
}
