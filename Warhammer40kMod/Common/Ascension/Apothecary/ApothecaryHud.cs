using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only Gothic 2x2 pixel UI for Module Apothecary:
/// 1) Compact bottom-left status strip (active tracks, [C] skill cooldown, [N] console & lab badge)
/// 2) Top-center Psychic Awakening Ritual Banner during active Bit 21 event
/// 3) Interactive Apothecarion Console Panel ([N] or /tf 7 30 0) — every button routes strictly through Conquest.Send(7, ...)
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class ApothecaryHudSystem : ModSystem
{
    internal static bool PanelOpen { get; private set; }

    private static bool _prevLeftMouse;
    private static bool _cachedAnyLab;
    private static string _cachedLabLabel = "";
    private static ulong _lastLabCheckTick;

    internal static void TogglePanel()
    {
        if (Main.dedServ || Main.gameMenu)
            return;
        if (Main.ingameOptionsWindow || Main.inFancyUI || Main.mapFullscreen || Main.editSign || Main.editChest) return;
        PanelOpen = !PanelOpen;
        if (PanelOpen)
        {
            WarAtlas.Close();
            ModContent.GetInstance<ManualSystem>()?.Close();
            ModContent.GetInstance<DebugPanelSystem>()?.Close();
            LegionDebugApi.CloseUi();
            Main.playerInventory=false;
            Player p = Main.LocalPlayer;
            if (p is { active: true })
            {
                if (p.talkNPC >= 0) p.SetTalkNPC(-1);
                if (p.chest != -1) p.chest=-1;
                if (p.sign >= 0) p.sign=-1;
                _lastLabCheckTick = Main.GameUpdateCount;
                _cachedAnyLab = ApothecaryCatalog.HasLabAccess(p, ApothecaryLab.Either, out _);
                _cachedLabLabel = ApothecaryCatalog.LabHintForPlayer(p);
                BattleEffects.Play("Lock", p.Center, 0.36f, 0.2f, 1);
            }
        }
    }

    internal static void ClosePanel() => PanelOpen = false;

    public override void OnWorldUnload() => PanelOpen = false;
    public override void ClearWorld() => PanelOpen = false;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int at = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (at < 0)
            return;
        layers.Insert(at, new LegacyGameInterfaceLayer("Warhammer40kMod: Apothecary HUD", DrawApothecaryUi, InterfaceScaleType.UI));
    }

    private static bool DrawApothecaryUi()
    {
        if (Main.dedServ || Main.gameMenu || Main.hideUI || Main.mapFullscreen || WarAtlas.Visible)
            return true;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active)
            return true;

        if (p.dead || p.ghost || Main.ingameOptionsWindow || Main.inFancyUI || Main.playerInventory ||
            LegionDebugApi.IsUiOpen || ModContent.GetInstance<ManualSystem>()?.Open == true ||
            ModContent.GetInstance<DebugPanelSystem>()?.Open == true || p.talkNPC>=0 || p.sign>=0 || p.chest!=-1)
        {
            PanelOpen = false;
            return true;
        }

        // Throttled smart-lab check (every 20 ticks, zero per-frame tile scanning)
        if (Main.GameUpdateCount - _lastLabCheckTick >= 20)
        {
            _lastLabCheckTick = Main.GameUpdateCount;
            _cachedAnyLab = ApothecaryCatalog.HasLabAccess(p, ApothecaryLab.Either, out _);
            _cachedLabLabel = ApothecaryCatalog.LabHintForPlayer(p);
        }

        SpriteBatch sb = Main.spriteBatch;
        var sys = ModContent.GetInstance<ApothecarySystem>();
        var ap = p.GetModPlayer<ApothecaryPlayer>();

        bool leftNow = Main.mouseLeft;
        bool clicked = leftNow && !_prevLeftMouse;
        _prevLeftMouse = leftNow;

        if (PanelOpen && Main.keyState.IsKeyDown(Keys.Escape))
            PanelOpen = false;

        if (sys.AwakeningActive && p.DistanceSQ(sys.AwakeningAnchor) <= (ApothecarySystem.ArenaRadius + 160f) * (ApothecarySystem.ArenaRadius + 160f))
            DrawAwakeningBanner(sb, sys, p);

        if (!Main.drawingPlayerChat && !Main.playerInventory && !PanelOpen && !p.dead && !p.ghost && p.talkNPC<0 && (ap.HasAnyTrack || _cachedAnyLab))
            DrawCompactStrip(sb, ap, clicked);

        if (PanelOpen)
            DrawConsolePanel(sb, p, ap, sys, clicked);

        return true;
    }

    private static void DrawAwakeningBanner(SpriteBatch sb, ApothecarySystem sys, Player p)
    {
        int uiW = Math.Max(320, Main.screenWidth);
        int w = Math.Min(380, uiW - 40);
        int h = 76;
        int x = TacticalChrome.Snap2((uiW - w) / 2);
        int y = 26;

        Color accent = sys.PerilsTelegraphRatio > 0.05f ? TacticalChrome.AlertCrimson : ApothecaryCatalog.PsyTint;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, h), accent, 0.96f);

        string title = Words.Text("Ascension.Apothecary.Hud.RiteHeader", sys.AwakeningPhase, sys.AwakeningProgress, sys.AwakeningStability);
        TacticalChrome.FittedText(sb, title, new Vector2(x + w * 0.5f, y + 16), ApothecaryCatalog.GoldHot, w - 24, 18, 0.86f, 0.55f, 0.5f);

        // Progress bar (left) + Stability bar (right)
        int barW = (w - 28) / 2;
        TacticalChrome.GaugeBar(sb, new Rectangle(x + 10, y + 30, barW, 12), sys.AwakeningProgress / 100f, ApothecaryCatalog.PsyTint, 1f);
        Color stabColor = sys.AwakeningStability > 40 ? TacticalChrome.ReadyMint : TacticalChrome.AlertCrimson;
        TacticalChrome.GaugeBar(sb, new Rectangle(x + 18 + barW, y + 30, barW, 12), sys.AwakeningStability / 100f, stabColor, 1f);

        // Dynamic live objective cue
        string skillKey = KeyLabels.Format(ApothecarySystem.SkillKeyName, "C");
        string cue;
        if (sys.PerilsTelegraphRatio > 0.05f)
            cue = Words.Text("Ascension.Apothecary.Hud.CueConduit", skillKey);
        else if (sys.WardenAlive)
            cue = Words.Text("Ascension.Apothecary.Hud.CueWarden");
        else
            cue = Words.Text("Ascension.Apothecary.Hud.CueNode", skillKey);

        TacticalChrome.FittedText(sb, cue, new Vector2(x + w * 0.5f, y + 58), TacticalChrome.Parchment, w - 20, 18, 0.78f, 0.50f, 0.5f);
    }

    private static void DrawCompactStrip(SpriteBatch sb, ApothecaryPlayer ap, bool clicked)
    {
        int uiH = Math.Max(240, Main.screenHeight);
        int w = 264;
        // Keep both rows below the final line of vanilla chat, including rewards and multiplayer messages.
        int h = 36;
        int x = 16;
        int y = TacticalChrome.Snap2(uiH - h - 4);
        Rectangle rect = new(x, y, w, h);

        ApothecaryTrack sel = ap.SelectedSkill;
        Color accent = ap.HasAnyTrack ? ApothecaryCatalog.TrackColor(sel) : TacticalChrome.GoldMid;
        TacticalChrome.ChamferedFrame(sb, rect, accent, 0.90f);

        string skillKey = KeyLabels.Format(ApothecarySystem.SkillKeyName, "C");
        string panelKey = KeyLabels.Format(ApothecarySystem.PanelKeyName, "N");

        if (!ap.HasAnyTrack)
        {
            string labPrompt = Words.Text("Ascension.Apothecary.Hud.LabPrompt", panelKey, _cachedLabLabel);
            TacticalChrome.FittedText(sb, labPrompt, new Vector2(x + w * 0.5f, y + h * 0.5f), TacticalChrome.GoldText, w - 16, 20, 0.78f, 0.48f, 0.5f);
        }
        else
        {
            // 4 tiny track tier chips along top row
            int chipW = 58;
            for (int i = 0; i < 4; i++)
            {
                var tr = (ApothecaryTrack)i;
                int tier = ap.GetTier(tr);
                int mode = ap.GetMode(tr);
                Color trCol = ApothecaryCatalog.TrackColor(tr);
                Color border = tier > 0 && mode > 0 ? trCol : TacticalChrome.SteelSheen;
                Color textCol = tier > 0 && mode > 0 ? TacticalChrome.Parchment : TacticalChrome.SteelMuted;
                string shortLbl = $"{Words.Text("Ascension.Apothecary.Short." + ApothecaryCatalog.TrackKey(tr))}{tier}";
                TacticalChrome.StatusChip(
                    sb,
                    new Rectangle(x + 8 + i * (chipW + 4), y + 3, chipW, 16),
                    shortLbl,
                    textCol,
                    border,
                    TacticalChrome.PlateTrench,
                    sel == tr ? 1f : 0f,
                    trCol,
                    0.95f,
                    0.68f);
            }

            // Bottom row: Active skill cooldown gauge + [C] / [N] hint
            int cd = ap.GetCooldown(sel);
            int maxCd = Math.Max(1, ApothecaryCatalog.SkillCooldown(sel));
            float readyRatio = 1f - MathHelper.Clamp(cd / (float)maxCd, 0f, 1f);
            TacticalChrome.GaugeBar(sb, new Rectangle(x + 8, y + 21, 128, 10), readyRatio, cd == 0 ? TacticalChrome.ReadyMint : accent, 1f);

            string hint = cd == 0
                ? $"[{skillKey}] {Words.Text("Ascension.Apothecary.Short." + ApothecaryCatalog.TrackKey(sel))}  [{panelKey}]"
                : $"[{skillKey}] {(cd + 59) / 60}s  [{panelKey}]";
            TacticalChrome.FittedText(sb, hint, new Vector2(x + 142, y + 26), TacticalChrome.GoldText, 114, 16, 0.70f, 0.48f, 0f);
        }

        // Leave battle clicks to the equipped weapon, matching the doctrine meter.
        // The console binding still works during encounters.
        if (rect.Contains(Main.mouseX, Main.mouseY) && !Conquest.Busy)
        {
            Main.LocalPlayer.mouseInterface = true;
            if (clicked)
                TogglePanel();
        }
    }

    private static void DrawConsolePanel(SpriteBatch sb, Player p, ApothecaryPlayer ap, ApothecarySystem sys, bool clicked)
    {
        int uiW = Math.Max(320, Main.screenWidth);
        int uiH = Math.Max(240, Main.screenHeight);
        int w = TacticalChrome.Snap2(Math.Min(748, uiW - 36));
        int h = TacticalChrome.Snap2(Math.Min(420, uiH - 36));
        int x = TacticalChrome.Snap2((uiW - w) / 2);
        int y = TacticalChrome.Snap2((uiH - h) / 2);
        Rectangle panel = new(x, y, w, h);

        if (panel.Contains(Main.mouseX, Main.mouseY))
            p.mouseInterface = true;

        TacticalChrome.ChamferedFrame(sb, panel, TacticalChrome.GoldBright, 0.97f);

        // Header + Lab status + Close button
        string title = Words.Text("Ascension.Apothecary.Title");
        TacticalChrome.FittedText(sb, title, new Vector2(x + 16, y + 20), TacticalChrome.GoldText, w - 260, 22, 0.96f, 0.60f, 0f);
        TacticalChrome.FittedText(sb, _cachedLabLabel, new Vector2(x + w - 44, y + 20), _cachedAnyLab ? TacticalChrome.ReadyMint : TacticalChrome.EmberAmber, 220, 18, 0.72f, 0.48f, 1f);

        Rectangle closeBtn = new(x + w - 34, y + 8, 24, 22);
        if (DrawButton(sb, closeBtn, "X", TacticalChrome.AlertCrimson, enabled: true, clicked))
        {
            PanelOpen = false;
            return;
        }

        TacticalChrome.Divider(sb, x + 12, y + 36, w - 24, 0.9f);

        // 4 independent combinable track columns
        int gap = 8;
        int cardW = TacticalChrome.Snap2((w - 24 - gap * 3) / 4);
        int cardY = y + 46;
        int cardH = h - 134;

        for (int i = 0; i < 4; i++)
        {
            var track = (ApothecaryTrack)i;
            int cx = x + 12 + i * (cardW + gap);
            DrawTrackCard(sb, new Rectangle(cx, cardY, cardW, cardH), p, ap, track, clicked);
        }

        // Bottom bar: Psychic Awakening Event (Bit 21) controls + Active Skill summary
        int footY = cardY + cardH + 10;
        int footH = h - (footY - y) - 12;
        Rectangle foot = new(x + 12, footY, w - 24, footH);
        TacticalChrome.Px(sb, foot.X, foot.Y, foot.Width, foot.Height, TacticalChrome.PlateTrench);
        TacticalChrome.Divider(sb, foot.X, foot.Y, foot.Width, 0.8f);

        bool won21 = Conquest.Won(ApothecaryCatalog.AwakeningBit);
        string riteStatus = sys.AwakeningActive
            ? sys.Status(p, 5)
            : won21
                ? Words.Text("Ascension.Apothecary.Status.AwakeningDone")
                : Words.Text("Ascension.Apothecary.Status.AwakeningReady");
        string offeringStr = ApothecaryCatalog.FormatCostList(ApothecaryCatalog.AwakeningOffering(), p);

        Color noteTint = ApothecaryCatalog.PsyTint;
        if (!sys.AwakeningActive && SignalsFeed.Recent(out var message,out var note)) {riteStatus=message;noteTint=note;}
        TacticalChrome.FittedText(sb, riteStatus, new Vector2(foot.X + 10, foot.Y + 18), noteTint, foot.Width - 230, 18, 0.80f, 0.48f, 0f);
        TacticalChrome.FittedText(sb, Words.Text("Ascension.Apothecary.Hud.Offering", offeringStr),
            new Vector2(foot.X + 10, foot.Y + 42), TacticalChrome.SteelMuted, foot.Width - 230, 16, 0.68f, 0.45f, 0f);

        Rectangle riteBtn = new(foot.Right - 208, foot.Y + 12, 196, Math.Max(28, footH - 24));
        if (sys.AwakeningActive)
        {
            if (DrawButton(sb, riteBtn, Words.Text("Ascension.Apothecary.Btn.AbortRite"), TacticalChrome.AlertCrimson, enabled: true, clicked))
                Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.AbortAwakening, 0);
        }
        else
        {
            string btnLbl = won21
                ? Words.Text("Ascension.Apothecary.Btn.ReplayRite")
                : Words.Text("Ascension.Apothecary.Btn.StartRite");
            if (DrawButton(sb, riteBtn, btnLbl, ApothecaryCatalog.PsyTint, enabled: !Conquest.Busy, clicked))
                Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.StartAwakening, 0);
        }
    }

    private static void DrawTrackCard(SpriteBatch sb, Rectangle r, Player p, ApothecaryPlayer ap, ApothecaryTrack track, bool clicked)
    {
        Color tint = ApothecaryCatalog.TrackColor(track);
        int tier = ap.GetTier(track);
        int mode = ap.GetMode(track);
        bool selected = ap.SelectedSkill == track && tier > 0;

        TacticalChrome.Px(sb, r.X, r.Y, r.Width, r.Height, TacticalChrome.Ink);
        TacticalChrome.Px(sb, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4, TacticalChrome.PlateTrench);
        TacticalChrome.Px(sb, r.X + 2, r.Y + 2, r.Width - 4, 2, (tier > 0 ? tint : TacticalChrome.SteelSheen));

        // Track title & tier
        TacticalChrome.FittedText(sb, ApothecaryCatalog.TrackName(track), new Vector2(r.X + r.Width * 0.5f, r.Y + 18), tint, r.Width - 12, 18, 0.80f, 0.48f, 0.5f);
        TacticalChrome.FittedText(sb, $"T{tier} / {ApothecaryCatalog.MaxTier}", new Vector2(r.X + r.Width * 0.5f, r.Y + 36), TacticalChrome.GoldText, r.Width - 12, 16, 0.72f, 0.48f, 0.5f);

        // Current mode label
        string modeLbl = ApothecaryCatalog.ModeName(track, mode);
        TacticalChrome.FittedText(sb, modeLbl, new Vector2(r.X + r.Width * 0.5f, r.Y + 56), mode > 0 ? TacticalChrome.Parchment : TacticalChrome.SteelMuted, r.Width - 12, 16, 0.70f, 0.46f, 0.5f);

        // Required lab line
        ApothecaryLab reqLab = ApothecaryCatalog.RequiredLab(track);
        bool hasLab = ApothecaryCatalog.HasLabAccess(p, reqLab, out _);
        TacticalChrome.FittedText(sb, ApothecaryCatalog.LabName(reqLab), new Vector2(r.X + r.Width * 0.5f, r.Y + 76),
            hasLab ? TacticalChrome.ReadyMint : TacticalChrome.EmberAmber, r.Width - 12, 14, 0.64f, 0.44f, 0.5f);

        // Next tier materials (up to 4 compact lines)
        int costY = r.Y + 94;
        bool needRite = track == ApothecaryTrack.Psy && tier == 0 && !Conquest.Won(ApothecaryCatalog.AwakeningBit);
        if (tier >= ApothecaryCatalog.MaxTier)
        {
            TacticalChrome.FittedText(sb, Words.Text("Ascension.Apothecary.Hud.Maxed"), new Vector2(r.X + r.Width * 0.5f, costY + 20), TacticalChrome.ReadyMint, r.Width - 12, 16, 0.72f, 0.48f, 0.5f);
        }
        else if (needRite)
        {
            TacticalChrome.FittedText(sb, Words.Text("Ascension.Apothecary.Hud.NeedRiteShort"), new Vector2(r.X + r.Width * 0.5f, costY + 20), ApothecaryCatalog.PsyTint, r.Width - 12, 16, 0.68f, 0.44f, 0.5f);
        }
        else
        {
            ApothecaryCost[] costs = ApothecaryCatalog.UpgradeCost(track, tier + 1);
            for (int c = 0; c < costs.Length && c < 4; c++)
            {
                int have = ApothecaryCatalog.CountInInventory(p, costs[c].ItemType);
                bool ok = have >= costs[c].Stack;
                string line = $"{Lang.GetItemNameValue(costs[c].ItemType)} {have}/{costs[c].Stack}";
                TacticalChrome.FittedText(sb, line, new Vector2(r.X + 8, costY + c * 16),
                    ok ? TacticalChrome.ReadyMint : TacticalChrome.SteelMuted, r.Width - 16, 15, 0.62f, 0.42f, 0f);
            }
        }

        // Action buttons pinned to bottom of card
        int btnH = 24;
        int btnW = r.Width - 12;
        int bx = r.X + 6;
        int b3Y = r.Bottom - btnH - 6;
        int b2Y = b3Y - btnH - 4;
        int b1Y = b2Y - btnH - 4;

        // Button 1: Upgrade
        bool canUp = tier < ApothecaryCatalog.MaxTier && !needRite;
        string upLbl = tier >= ApothecaryCatalog.MaxTier
            ? Words.Text("Ascension.Apothecary.Btn.Max")
            : Words.Text("Ascension.Apothecary.Btn.Upgrade", tier + 1);
        if (DrawButton(sb, new Rectangle(bx, b1Y, btnW, btnH), upLbl, tint, canUp, clicked))
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.UpgradeTrack, (int)track);

        // Button 2: Switch Mode (free mix/switch)
        string modeBtnLbl = Words.Text("Ascension.Apothecary.Btn.SwitchMode");
        if (DrawButton(sb, new Rectangle(bx, b2Y, btnW, btnH), modeBtnLbl, TacticalChrome.GoldMid, tier > 0, clicked))
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.CycleMode, (int)track);

        // Button 3: Bind [C] Active Skill / Cast
        string skillKey = KeyLabels.Format(ApothecarySystem.SkillKeyName, "C");
        string bindLbl = selected
            ? Words.Text("Ascension.Apothecary.Btn.BoundSkill", skillKey)
            : Words.Text("Ascension.Apothecary.Btn.BindSkill", skillKey);
        if (DrawButton(sb, new Rectangle(bx, b3Y, btnW, btnH), bindLbl, selected ? TacticalChrome.ReadyMint : TacticalChrome.SteelSheen, tier > 0, clicked))
            Conquest.Send(ApothecaryCatalog.ChannelId, (int)ApothecaryAction.SelectActiveSkill, (int)track);
    }

    private static bool DrawButton(SpriteBatch sb, Rectangle r, string label, Color accent, bool enabled, bool clicked)
    {
        bool hover = enabled && r.Contains(Main.mouseX, Main.mouseY);
        Color face = !enabled
            ? TacticalChrome.PlateTrench
            : hover
                ? Color.Lerp(TacticalChrome.PlateDark, accent, 0.30f)
                : TacticalChrome.PlateDark;
        Color border = enabled ? (hover ? Color.Lerp(accent, Color.White, 0.35f) : accent) : TacticalChrome.SteelSheen;
        Color text = enabled ? (hover ? Color.White : TacticalChrome.Parchment) : TacticalChrome.SteelMuted;

        TacticalChrome.StatusChip(sb, r, label, text, border, face, 0f, accent, 0.96f, 0.68f);
        return hover && clicked;
    }
}
