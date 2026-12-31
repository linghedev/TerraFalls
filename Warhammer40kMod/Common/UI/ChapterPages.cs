using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Commands;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.UI;

/// <summary>
/// Shared bilingual text resolver, UI viewport helper, Three Fronts debug panel,
/// and illustrated Chapter Guide renderer for the 1.2.0 Three Fronts panels.
/// </summary>
internal static class PagesText
{
    internal static bool IsChinese =>
        Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;

    internal static string Get(string key, string fallbackZh, string fallbackEn, params object[] args)
    {
        string full = Words.Root + key;
        if (Language.Exists(full))
            return Words.Text(key, args);

        string template = IsChinese ? fallbackZh : fallbackEn;
        if (args is { Length: > 0 })
        {
            try { return string.Format(template, args); }
            catch (FormatException) { return template; }
        }
        return template;
    }

    internal static string ItemName(string internalName, string fallbackZh, string fallbackEn)
    {
        string key = "Items." + internalName + ".DisplayName";
        if (Language.Exists(Words.Root + key))
        {
            string value = Words.Text(key);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }
        if (ModContent.TryFind<ModItem>("Warhammer40kMod/" + internalName, out var modItem))
        {
            string name = Lang.GetItemNameValue(modItem.Type);
            if (!string.IsNullOrWhiteSpace(name) && (!IsChinese || !name.Equals(fallbackEn, StringComparison.Ordinal)))
                return name;
        }
        return IsChinese ? fallbackZh : fallbackEn;
    }

    /// <summary>
    /// Computes the true logical UI viewport independent of whether SetZoom_UI is currently active.
    /// At 1280x720 with 125% UI scale this reliably returns 1024x576 from UseItem, commands, and UpdateUI alike.
    /// </summary>
    internal static void GetUiViewport(out float width, out float height)
    {
        float uiScale = Math.Max(0.5f, Main.UIScale);
        var vp = Main.graphics?.GraphicsDevice?.Viewport;
        if (vp is { Width: > 0, Height: > 0 })
        {
            width = vp.Value.Width / uiScale;
            height = vp.Value.Height / uiScale;
            return;
        }
        width = Math.Max(320f, Main.screenWidth);
        height = Math.Max(240f, Main.screenHeight);
    }
}

/// <summary>
/// Enhanced solo debug panel preserving all original tabs, options, and Emperor's Wrath (B)
/// controls while adding Chapter A (Vigil) & C (Brood) practice, Omen skip, loan Knight, and exit.
/// </summary>
internal sealed class ThreeFrontsDebugPanel(Action close, int initialTab = 0) : FieldPage
{
    internal const int WrathTabIndex = 1;
    internal const int ChaptersTabIndex = 7;
    private const int BaseWidth = 496;
    private const int BaseHeight = 496;

    private sealed record Choice(
        Func<string> Text,
        Action Run,
        Color Tint,
        Func<bool> Lit = null,
        bool Disabled = false);

    private readonly string[] _tabs =
    [
        "Play", "WrathTab", "KitTab", "ChaosTab", "XenosTab", "SiegeTab", "SupportTab", "ChaptersTab"
    ];

    private int _tab = Math.Clamp(initialTab, 0, 7);
    private float _scale = 1f;
    private (Chapter Story, Act Phase, bool Practice) _lastChapterState;
    internal int CurrentTab => _tab;

    private int S(float v) => (int)MathF.Round(v * _scale);

    private static Player P => Main.LocalPlayer;
    private static WalkerPilot Pilot => P.GetModPlayer<WalkerPilot>();
    private static DebugPanelSystem SystemUI => ModContent.GetInstance<DebugPanelSystem>();
    private static ChapterWorld Chapters => ChapterWorld.World;
    private static bool Flying => P.mount.Active && P.mount.Type == MountID.UFO;
    private static bool Safe => P.GetModPlayer<DebugProtection>().Active;

    private static string L(string key, params object[] args) => key switch
    {
        "WrathTab" => WrathAccess.Local("DebugPanel.WrathTab", "帝怒", "Wrath"),
        "WrathQuick" => WrathAccess.Local("DebugPanel.WrathQuick", "帝皇之怒 · 安全领取体验装备包", "Emperor's Wrath · Safe Preview Kit"),
        "WrathUsageBtn" => WrathAccess.Local("DebugPanel.WrathUsageBtn", "查看操作说明", "Usage Guide"),
        "WrathResetCd" => WrathAccess.Local("DebugPanel.WrathResetCd", "重置支援/战技冷却", "Reset All Cooldowns"),
        "WrathLegionTrialOn" => WrathAccess.Local("DebugPanel.WrathLegionTrialOn", "开启军团试用", "Start Legion Trial"),
        "WrathLegionTrialOff" => WrathAccess.Local("DebugPanel.WrathLegionTrialOff", "结束军团试用", "End Legion Trial"),
        "WrathNote" => WrathAccess.Local("DebugPanel.WrathNote", "单人安全体验 · 不覆盖装备 · 不改战绩与设置", "Solo safe preview · Keeps gear, records & settings"),
        "ChaptersTab" => PagesText.Get("DebugPanel.ChaptersTab", "三章", "Fronts"),
        "ChaptersNote" => PagesText.Get("DebugPanel.ChaptersNote", "单人章节演练 · 不计通关与掉落 · 重按同章可跳序幕或登机", "Solo chapter practice · No clears/drops · Re-press to skip omen or board"),
        "ChapterVigil" => PagesText.Get("DebugPanel.ChapterVigil", "A：亚空间降临演练", "A: Vigil Practice"),
        "ChapterVigilSkip" => PagesText.Get("DebugPanel.ChapterVigilSkip", "A：跳过序幕开战", "A: Skip Omen"),
        "ChapterBrood" => PagesText.Get("DebugPanel.ChapterBrood", "C：虫巢降临演练", "C: Brood Practice"),
        "ChapterBroodSkip" => PagesText.Get("DebugPanel.ChapterBroodSkip", "C：跳过序幕开战", "C: Skip Omen"),
        "ChapterBroodBoard" => PagesText.Get("DebugPanel.ChapterBroodBoard", "C：借用帝国骑士", "C: Board Knight"),
        "ChapterSkipOmen" => PagesText.Get("DebugPanel.ChapterSkipOmen", "二次跳过序幕", "Skip Omen"),
        "ChapterBoardKnight" => PagesText.Get("DebugPanel.ChapterBoardKnight", "C 登机：借骑士", "C: Loan Knight"),
        "ChapterExit" => PagesText.Get("DebugPanel.ChapterExit", "退出章节演练", "Exit Chapter"),
        "ChapterGuide" => PagesText.Get("DebugPanel.ChapterGuide", "三章图文指引", "Fronts Guide"),
        "ChapterWrathKit" => PagesText.Get("DebugPanel.ChapterWrathKit", "B：帝皇之怒体验包", "B: Wrath Preview Kit"),
        "ChapterStatusIdle" => PagesText.Get("DebugPanel.ChapterStatusIdle", "当前演练：未启动 · 请在地表开阔处开启 A 或 C 演练", "Practice: Idle · Stand on open surface to start A or C"),
        "ChapterStatusActive" => PagesText.Get("DebugPanel.ChapterStatusActive", "当前演练：{0} · {1}", "Practice: {0} · {1}", args),
        "ChapterStatusFormal" => PagesText.Get("DebugPanel.ChapterStatusFormal", "当前进行中：{0} · {1}（正式战）", "Active: {0} · {1} (Formal)", args),
        "ChapterNameVigil" => PagesText.Get("DebugPanel.ChapterNameVigil", "A 亚空间降临", "A · Vigil"),
        "ChapterNameBrood" => PagesText.Get("DebugPanel.ChapterNameBrood", "C 虫巢降临", "C · Brood"),
        "PhaseOmen" => PagesText.Get("DebugPanel.PhaseOmen", "序幕（可重按跳过）", "Omen (re-press to skip)"),
        "PhaseSiege" => PagesText.Get("DebugPanel.PhaseSiege", "围攻清敌", "Siege"),
        "PhaseDescent" => PagesText.Get("DebugPanel.PhaseDescent", "首领降临", "Descent"),
        "PhaseDescentBrood" => PagesText.Get("DebugPanel.PhaseDescentBrood", "巨兽破土（可借骑士）", "Descent (Knight ready)"),
        "PhaseDuel" => PagesText.Get("DebugPanel.PhaseDuel", "首领决战", "Boss Duel"),
        "PhaseDuelBrood" => PagesText.Get("DebugPanel.PhaseDuelBrood", "暴君决战（可借骑士）", "Duel (Knight ready)"),
        "PhaseEnding" => PagesText.Get("DebugPanel.PhaseEnding", "战后收尾", "Ending"),
        "ChapterEnded" => PagesText.Get("DebugPanel.ChapterEnded", "[三章演练] 已退出当前章节演练。", "[Chapters] Exited active chapter practice."),
        "ChapterNeedOmen" => PagesText.Get("DebugPanel.ChapterNeedOmen", "[三章演练] 仅在章节演练的序幕阶段可跳过序幕。", "[Chapters] Skip Omen is only available during a practice Omen phase."),
        "ChapterNeedBrood" => PagesText.Get("DebugPanel.ChapterNeedBrood", "[三章演练] 仅在 C 虫巢降临演练的破土或决战阶段可借用帝国骑士。", "[Chapters] Loan Knight is available during Chapter C practice Descent or Duel."),
        _ => Words.Text("DebugPanel." + key, args)
    };

    private void RunSolo(Action action)
    {
        if (Main.netMode == NetmodeID.SinglePlayer && !P.dead && !P.ghost)
            action();
    }

    private void RunChapterAction(Chapter story)
    {
        var cw = Chapters;
        bool wasActive = cw.Active;
        Act prevPhase = cw.Scene.Phase;
        Order prevModel = Pilot.Model;

        cw.Start(P, story, true);

        bool started = !wasActive && cw.Active;
        bool advanced = wasActive && cw.Active && cw.Scene.Phase != prevPhase;
        bool boarded = Pilot.Model != prevModel;

        if (started || advanced || boarded)
            close();
        else
            BuildPage();
    }

    private void RunSkipOmen()
    {
        var cw = Chapters;
        if (!cw.Active || !cw.Scene.Practice || cw.Scene.Phase != Act.Omen)
        {
            Main.NewText(L("ChapterNeedOmen"), Color.Orange);
            return;
        }
        RunChapterAction(cw.Scene.Story);
    }

    private void RunBoardKnight()
    {
        var cw = Chapters;
        if (!cw.Active || !cw.Scene.Practice || cw.Scene.Story != Chapter.Brood
            || cw.Scene.Phase is not (Act.Descent or Act.Duel))
        {
            Main.NewText(L("ChapterNeedBrood"), Color.Orange);
            return;
        }
        RunChapterAction(Chapter.Brood);
    }

    private void RunExitPractice()
    {
        var cw = Chapters;
        if (!cw.Active || !cw.Scene.Practice)
            return;
        cw.CancelPractice();
        Main.NewText(L("ChapterEnded"), Color.LightGray);
        BuildPage();
    }

    private static string VigilButtonLabel()
    {
        var s = Chapters.Scene;
        if (s.Story == Chapter.Vigil && s.Practice && s.Phase == Act.Omen)
            return L("ChapterVigilSkip");
        return L("ChapterVigil");
    }

    private static string BroodButtonLabel()
    {
        var s = Chapters.Scene;
        if (s.Story == Chapter.Brood && s.Practice)
        {
            if (s.Phase == Act.Omen)
                return L("ChapterBroodSkip");
            if (s.Phase is Act.Descent or Act.Duel)
                return L("ChapterBroodBoard");
        }
        return L("ChapterBrood");
    }

    private static bool IsPracticeOmen()
    {
        var s = Chapters.Scene;
        return s.Story != Chapter.None && s.Practice && s.Phase == Act.Omen;
    }

    private static bool IsBroodKnightWindow()
    {
        var s = Chapters.Scene;
        return s.Story == Chapter.Brood && s.Practice && s.Phase is Act.Descent or Act.Duel;
    }

    private static bool IsPracticeActive()
    {
        var s = Chapters.Scene;
        return s.Story != Chapter.None && s.Practice;
    }

    private void BuildPage()
    {
        Body.RemoveAllChildren();
        var s = Chapters.Scene;
        _lastChapterState = (s.Story, s.Phase, s.Practice);

        // Top-right close button
        Button(S(448), S(10), S(36), S(30), () => "X", close, Enemy, .82f * _scale);

        // 8 gothic metallic tabs (13 + 59*i, width 57 -> 13..483 inside 496)
        for (int i = 0; i < _tabs.Length; i++)
        {
            int index = i;
            Color tabColor = index == WrathTabIndex ? Gilded : index == ChaptersTabIndex ? Purple : Slate;
            Button(
                S(13 + 59 * i), S(50), S(57), S(32),
                () => L(_tabs[index]),
                () => { _tab = index; BuildPage(); },
                tabColor,
                .72f * _scale,
                () => _tab == index);
        }

        // Featured full-width Emperor's Wrath quickstart bar on Play, Wrath, and Gear tabs
        bool hasHeroBanner = _tab is 0 or WrathTabIndex or 2;
        if (hasHeroBanner)
        {
            Button(
                S(14), S(88), S(468), S(36),
                () => L("WrathQuick"),
                () => RunSolo(() => WrathAccess.IssueLoadout(P)),
                Gilded,
                .84f * _scale,
                featured: true);
        }

        var list = new List<Choice>();
        void Add(string key, Action run, Color color = default, bool hide = false, bool disabled = false)
            => list.Add(new Choice(
                () => L(key),
                () => { run(); if (hide) close(); },
                color == default ? Teal : color,
                Disabled: disabled));
        void Toggle(string on, string off, Func<bool> flag, Action action)
            => list.Add(new Choice(() => L(flag() ? on : off), action, Teal, flag));
        void DrillButton(string key, Drill drill) => Add(key, () => ProvingGround.Range.Replay(drill), Purple, true);
        void Kit(string key, string kind) => Add(key, () => WarhammerCommand.GiveKit(P, kind), Teal);
        void Unit(int i)
        {
            var (key, name) = WarhammerCommand.Roster[i];
            list.Add(new Choice(() => Words.Text("NPCs." + name + ".DisplayName"), () => WarhammerCommand.Spawn(P, key), Enemy));
        }
        void Test(Order order)
        {
            ProvingGround.Range.Stop();
            FieldOrders.Execute(P, order, P.Bottom + new Vector2(P.direction * 295, -12), true);
        }
        void Clear() => Add("Clear", WarhammerCommand.Clear, Brass);
        void Guide() => Add("Guide", () => ModContent.GetInstance<ManualSystem>().Toggle(), Brass);

        switch (_tab)
        {
            case 0: // Play (all original controls preserved)
                Kit("Kit", "");
                Add("Heal", () => WarhammerCommand.HealForDebug(P));
                Toggle("GodOn", "GodOff", () => Safe, () => P.GetModPlayer<DebugProtection>().Toggle());
                Toggle("FlyOn", "FlyOff", () => Flying, WarhammerCommand.ToggleFlight);
                Toggle("ToNight", "ToDay", () => Main.dayTime, () => WarhammerCommand.SetClock(!Main.dayTime));
                Toggle("TimeLockOn", "TimeLockOff", () => SystemUI.TimeLocked, SystemUI.ToggleTimeLock);
                Add("Cool", () => ProvingGround.Vent(P));
                Clear();
                DrillButton("PinkDrill", Drill.Pink);
                DrillButton("StraightDrill", Drill.Straight);
                DrillButton("SplitDrill", Drill.Split);
                Add("Replay", () => ProvingGround.Range.Replay(ProvingGround.Range.Mode), Purple, true);
                Toggle("RiftOff", "RiftOn", () => TheatreSky.Preview > 0, WarhammerCommand.Rift);
                Guide();
                break;

            case WrathTabIndex: // Emperor's Wrath dedicated quick experience tab (14 controls = 7x2 grid)
                Add("WrathUsageBtn", () => WrathAccess.PrintUsageGuide(P), Brass);
                Add("WrathResetCd", () => WrathAccess.ResetPracticeCooldowns(P), Brass);
                list.Add(new Choice(() => WrathAccess.LegionCodexButtonLabel(), () => WrathAccess.OpenLegionCodex(P), Gilded));
                list.Add(new Choice(() => WrathAccess.LegionCycleButtonLabel(P), () => WrathAccess.CycleLegion(P), Purple));
                list.Add(new Choice(
                    () => L(WrathAccess.IsLegionTrialActive(P) ? "WrathLegionTrialOff" : "WrathLegionTrialOn"),
                    () => WrathAccess.ToggleLegionTrial(P),
                    Purple,
                    () => WrathAccess.IsLegionTrialActive(P)));
                Add("Legion", () => WarhammerCommand.Spawn(P, "legion"), Enemy);
                Add("Dread", () => Test(Order.Dreadnought), Purple, true);
                Add("Knight", () => Test(Order.Knight), Purple, true);
                Add("Supply", () => Test(Order.Supply), Teal, true);
                Add("Airstrike", () => Test(Order.Airstrike), Teal, true);
                Toggle("Confirm", "Orbital", () => Pilot.MarkTime > 0, () => Test(Order.Orbital));
                Add("Bail", () => Pilot.Leave(), Brass);
                Add("Heal", () => WarhammerCommand.HealForDebug(P));
                Clear();
                break;

            case 2: // KitTab
                Kit("Kit", ""); Kit("MoreWeapons", "weapons");
                Kit("ExtraArmor", "armor"); Kit("SupportKit", "support");
                Kit("Signals", "signals"); Kit("Salvage", "salvage");
                Kit("PlasmaOnly", "plasma"); Add("Cool", () => ProvingGround.Vent(P));
                Add("Here", () => ProvingGround.Range.Replay(Drill.Split, true), Purple, true);
                Add("StopDrill", () => ProvingGround.Range.Stop(), Purple);
                Guide(); Clear();
                break;

            case 3: // ChaosTab
                foreach (int i in new[] { 0, 1, 2, 3, 4, 7, 8, 9, 10, 11, 12 }) Unit(i);
                Add("Legion", () => WarhammerCommand.Spawn(P, "legion"), Enemy);
                Add("All", () => WarhammerCommand.Spawn(P, "all"), Purple); Clear();
                break;

            case 4: // XenosTab
                foreach (int i in new[] { 5, 13, 14, 6, 15, 16 }) Unit(i);
                Add("Xenos", () => WarhammerCommand.Spawn(P, "xenos"), Enemy);
                Add("Roster", () => WarhammerCommand.Spawn(P, "roster"), Enemy);
                Add("Hive", () => Test(Order.Hive), Purple, true);
                Add("Dynasty", () => Test(Order.Dynasty), Purple, true);
                Clear(); Guide();
                break;

            case 5: // SiegeTab (all 12 original controls preserved + 4 A/C practice shortcuts = 8x2 grid)
                Add("Rift", () => Test(Order.Rift), Purple, true);
                Add("Hive", () => Test(Order.Hive), Purple, true);
                Add("Dynasty", () => Test(Order.Dynasty), Purple, true);
                Add("StopSiege", WarhammerCommand.Clear, Brass);
                for (int i = 0; i < Crusade.Champions.Length; i++)
                {
                    string name = Crusade.Champions[i];
                    Order order = (Order)((int)Order.Blood + i);
                    list.Add(new Choice(() => Words.Text("NPCs." + name + ".DisplayName"), () => { Test(order); close(); }, Enemy));
                }
                Toggle("RiftOff", "RiftOn", () => TheatreSky.Preview > 0, WarhammerCommand.Rift);
                Guide();
                // Chapter A/C quick access directly on Battles tab
                list.Add(new Choice(
                    VigilButtonLabel,
                    () => RunChapterAction(Chapter.Vigil),
                    Purple,
                    () => Chapters.Scene.Story == Chapter.Vigil && Chapters.Scene.Practice));
                list.Add(new Choice(
                    BroodButtonLabel,
                    () => RunChapterAction(Chapter.Brood),
                    Brass,
                    () => Chapters.Scene.Story == Chapter.Brood && Chapters.Scene.Practice));
                list.Add(new Choice(
                    () => IsBroodKnightWindow() ? L("ChapterBoardKnight") : L("ChapterSkipOmen"),
                    () => { if (IsBroodKnightWindow()) RunBoardKnight(); else RunSkipOmen(); },
                    Gilded,
                    () => IsPracticeOmen() || IsBroodKnightWindow(),
                    Disabled: !IsPracticeOmen() && !IsBroodKnightWindow()));
                list.Add(new Choice(
                    () => L("ChapterExit"),
                    RunExitPractice,
                    Enemy,
                    Disabled: !IsPracticeActive()));
                break;

            case 6: // SupportTab
                Add("Dread", () => Test(Order.Dreadnought), Purple, true);
                Add("Knight", () => Test(Order.Knight), Purple, true);
                Add("Bail", () => Pilot.Leave(), Brass);
                Add("Recharge", () => { Pilot.RadioDelay = Pilot.Refit = Pilot.MarkTime = 0; }, Brass);
                Add("Supply", () => Test(Order.Supply), Teal, true);
                Add("Airstrike", () => Test(Order.Airstrike), Teal, true);
                Toggle("Confirm", "Orbital", () => Pilot.MarkTime > 0, () => Test(Order.Orbital));
                Add("Cancel", () => Pilot.MarkTime = 0);
                Kit("SupportKit", "support"); Clear();
                Toggle("GodOn", "GodOff", () => Safe, () => P.GetModPlayer<DebugProtection>().Toggle());
                Guide();
                break;

            case ChaptersTabIndex: // Dedicated Three Fronts practice tab (7x2 grid under live chapter status banner)
                list.Add(new Choice(
                    VigilButtonLabel,
                    () => RunChapterAction(Chapter.Vigil),
                    Purple,
                    () => Chapters.Scene.Story == Chapter.Vigil && Chapters.Scene.Practice));
                list.Add(new Choice(
                    BroodButtonLabel,
                    () => RunChapterAction(Chapter.Brood),
                    Brass,
                    () => Chapters.Scene.Story == Chapter.Brood && Chapters.Scene.Practice));
                list.Add(new Choice(
                    () => L("ChapterSkipOmen"),
                    RunSkipOmen,
                    Gilded,
                    IsPracticeOmen,
                    Disabled: !IsPracticeOmen()));
                list.Add(new Choice(
                    () => L("ChapterBoardKnight"),
                    RunBoardKnight,
                    Gilded,
                    IsBroodKnightWindow,
                    Disabled: !IsBroodKnightWindow()));
                list.Add(new Choice(
                    () => L("ChapterExit"),
                    RunExitPractice,
                    Enemy,
                    Disabled: !IsPracticeActive()));
                list.Add(new Choice(
                    () => L("ChapterGuide"),
                    () => ModContent.GetInstance<ManualSystem>()?.OpenPage(ManualPage.ChaptersPageIndex),
                    Brass));
                list.Add(new Choice(
                    () => L("ChapterWrathKit"),
                    () => WrathAccess.IssueLoadout(P),
                    Gilded));
                list.Add(new Choice(
                    () => WrathAccess.LegionCodexButtonLabel(),
                    () => WrathAccess.OpenLegionCodex(P),
                    Gilded));
                Add("WrathResetCd", () => WrathAccess.ResetPracticeCooldowns(P), Brass);
                Add("Bail", () => Pilot.Leave(), Brass);
                Add("Heal", () => WarhammerCommand.HealForDebug(P));
                Toggle("GodOn", "GodOff", () => Safe, () => P.GetModPlayer<DebugProtection>().Toggle());
                Toggle("FlyOn", "FlyOff", () => Flying, WarhammerCommand.ToggleFlight);
                Clear();
                break;
        }

        int gridTop = hasHeroBanner ? 132 : _tab == ChaptersTabIndex ? 140 : 90;
        int rowStep = _tab == 5 ? 44 : _tab == ChaptersTabIndex ? 44 : 44;
        int btnHeight = 36;
        if (list.Count > 14)
        {
            rowStep = 41;
            btnHeight = 35;
        }
        else if (hasHeroBanner || _tab == ChaptersTabIndex)
        {
            rowStep = 43;
            btnHeight = 36;
        }

        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            Button(
                S(14 + 238 * (i % 2)),
                S(gridTop + (i / 2) * rowStep),
                S(230),
                S(btnHeight),
                c.Text,
                () => RunSolo(c.Run),
                c.Tint,
                .80f * _scale,
                c.Lit,
                disabled: c.Disabled);
        }
    }

    public override void OnInitialize()
    {
        PagesText.GetUiViewport(out float screenW, out float screenH);
        _scale = Math.Clamp(Math.Min((screenW - 24f) / BaseWidth, (screenH - 24f) / BaseHeight), 0.65f, 1f);
        Create(S(BaseWidth), S(BaseHeight), false);
        BuildPage();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        var s = Chapters.Scene;
        if ((_tab == ChaptersTabIndex || _tab == 5)
            && (_lastChapterState.Story != s.Story || _lastChapterState.Phase != s.Phase || _lastChapterState.Practice != s.Practice))
        {
            BuildPage();
        }
    }

    private static string FormatChapterStatus(out Color ink)
    {
        var s = Chapters.Scene;
        if (s.Story == Chapter.None)
        {
            ink = GothicChrome.MutedSteel;
            return L("ChapterStatusIdle");
        }

        string name = s.Story == Chapter.Vigil ? L("ChapterNameVigil") : L("ChapterNameBrood");
        string phase = s.Phase switch
        {
            Act.Omen => L("PhaseOmen"),
            Act.Siege => L("PhaseSiege"),
            Act.Descent => s.Story == Chapter.Brood ? L("PhaseDescentBrood") : L("PhaseDescent"),
            Act.Duel => s.Story == Chapter.Brood ? L("PhaseDuelBrood") : L("PhaseDuel"),
            _ => L("PhaseEnding")
        };

        if (!s.Practice)
        {
            ink = Color.Orange;
            return L("ChapterStatusFormal", name, phase);
        }

        ink = s.Phase == Act.Omen || (s.Story == Chapter.Brood && s.Phase is Act.Descent or Act.Duel)
            ? GothicChrome.ActiveMint
            : GothicChrome.GoldText;
        return L("ChapterStatusActive", name, phase);
    }

    protected override void Paint(SpriteBatch b, Rectangle r)
    {
        // Header backing plate + dark-gold divider rule
        var header = new Rectangle(r.X + S(6), r.Y + S(6), r.Width - S(12), S(38));
        GothicChrome.Rect(b, header, GothicChrome.IronMid * 0.92f);
        GothicChrome.PlateRule(b, r.X + S(10), r.Y + S(44), r.Width - S(20));

        // Centered header title leaving clear margin from close button
        var titleBox = new Rectangle(r.X + S(14), r.Y + S(8), r.Width - S(62), S(34));
        GothicChrome.CenteredText(b, L("Title"), titleBox, GothicChrome.GoldText, 1.02f * _scale, 10, 4);

        // Live chapter status strip on Chapters tab
        if (_tab == ChaptersTabIndex)
        {
            var statusBox = new Rectangle(r.X + S(14), r.Y + S(90), r.Width - S(28), S(40));
            GothicChrome.RecessedTray(b, statusBox);
            string statusText = FormatChapterStatus(out Color statusInk);
            Color accent = Chapters.Scene.Story == Chapter.Vigil ? ChapterWorld.Violet
                : Chapters.Scene.Story == Chapter.Brood ? ChapterWorld.Amber
                : GothicChrome.GoldShadow;
            GothicChrome.Rect(b, new Rectangle(statusBox.X + 2, statusBox.Y + 2, 4, statusBox.Height - 4), accent);
            GothicChrome.CenteredText(b, statusText, statusBox, statusInk, .76f * _scale, 16, 4);
        }

        // Recessed gothic footer tray with centered auto-fitted note
        var footer = new Rectangle(r.X + S(14), r.Y + S(456), r.Width - S(28), S(28));
        GothicChrome.RecessedTray(b, footer);
        string note = L(_tab switch
        {
            WrathTabIndex => "WrathNote",
            ChaptersTabIndex => "ChaptersNote",
            2 => "GearNote",
            6 => "RadioNote",
            5 => "BossNote",
            0 => "DrillNote",
            _ => "SpawnNote"
        });
        GothicChrome.CenteredText(b, note, footer, GothicChrome.MutedSteel, .74f * _scale, 12, 4);
    }
}

/// <summary>
/// Renders the ninth tab of the Field Manual, illustrated Three Fronts (A/B/C) tactical cards,
/// coarse-pixel schematics, completion slots (.Victories bit0/bit1 & OathPlayer.CompletedCount),
/// and localized weapon names (VigilPrism, BroodMortar, OathGlaive).
/// </summary>
internal static class ManualChapterView
{
    private static readonly Color GoldBright = new(246, 214, 128);
    private static readonly Color GreenMint = new(136, 239, 164);
    private static readonly Color VioletAccent = new(194, 162, 255);
    private static readonly Color AmberAccent = new(252, 178, 102);
    private static readonly Color TriggerInk = new(184, 216, 240);
    private static readonly Color BodyInk = new(234, 238, 246);
    private static readonly Color PendingInk = new(182, 192, 210);

    internal static void Draw(SpriteBatch b, Rectangle area, float scale)
    {
        int S(float n) => (int)MathF.Round(n * scale);

        byte victories = ChapterWorld.World?.Victories ?? 0;
        bool vigilCleared = (victories & 1) != 0;
        bool broodCleared = (victories & 2) != 0;

        OathPlayer oaths = Main.LocalPlayer?.GetModPlayer<OathPlayer>();
        int oathDone = oaths?.CompletedCount ?? 0;
        int oathTotal = LegionCatalog.Count;

        string eyeName = PagesText.ItemName("ShiftingEye", "万变之眼", "Shifting Eye");
        string fangName = PagesText.ItemName("BroodFang", "虫巢獠牙", "Brood Fang");
        string forgeName = PagesText.ItemName("ImperialForgeItem", "帝国铸造台", "Imperial Forge");
        string vigilWeapon = PagesText.ItemName("VigilPrism", "守望棱镜", "Vigil Prism");
        string broodWeapon = PagesText.ItemName("BroodMortar", "虫巢孢囊迫击炮", "Brood Mortar");
        string oathWeapon = PagesText.ItemName("OathGlaive", "誓约战刃", "Oath Glaive");
        string codexKey = DoctrineSystem.CodexKeyLabel;

        // Card A: Descent of the Warp
        DrawCard(
            b,
            new Rectangle(area.X + S(16), area.Y + S(128), S(676), S(98)),
            scale,
            VioletAccent,
            cleared: vigilCleared,
            partial: false,
            badgeText: vigilCleared
                ? PagesText.Get("Manual.FrontCleared", "已通关", "Cleared")
                : PagesText.Get("Manual.FrontPending", "待通关", "Pending"),
            title: PagesText.Get("Manual.FrontAName", "A · 亚空间降临", "A · The Warp Descends"),
            trigger: PagesText.Get("Manual.FrontATrigger", "地表右键 {0}（左键仍为原首领战）", "Surface RMB {0} (LMB = classic boss)", eyeName),
            body: PagesText.Get("Manual.FrontABody",
                "把巨眼的光柱引向幻镜，等红线锁定后闪开。\n破镜清除首领弹幕，接下来 2.5 秒对首领增伤 75%。",
                "Aim at a mirror. Dodge when the red line locks.\nBreak it to clear boss fire and deal 75% more damage for 2.5s."),
            reward: PagesText.Get("Manual.FrontAReward",
                "正式通关后，全队共享一件{0}。",
                "Clear the battle to earn one {0} for the team.",
                vigilWeapon),
            schematicKind: 0,
            itemInternalName: "ShiftingEye",
            tagText: PagesText.Get("Manual.FrontTagRmb", "右键", "RMB"));

        // Card B: Emperor's Wrath
        DrawCard(
            b,
            new Rectangle(area.X + S(16), area.Y + S(232), S(676), S(98)),
            scale,
            GoldBright,
            cleared: oathDone >= oathTotal,
            partial: oathDone > 0,
            badgeText: PagesText.Get("Manual.FrontOathBadge", "誓约 {0}/{1}", "Oaths {0}/{1}", oathDone, oathTotal),
            title: PagesText.Get("Manual.FrontBName", "B · 帝皇之怒", "B · Emperor's Wrath"),
            trigger: PagesText.Get("Manual.FrontBTrigger", "穿齐动力甲 · 按 [{0}] 查看各军团誓约", "Wear Power Armor · Press [{0}] for Oaths", codexKey),
            body: PagesText.Get("Manual.FrontBBody",
                "[{0}] 格挡后接近战反击，方向键 + [{1}] 闪避，[{2}] 施放战技。\n穿齐动力甲，完成所选军团的誓约，解锁专属特长。",
                "[{0}] Parry, then strike. Move + [{1}] to evade. [{2}] Legion Art.\nWear the full set and fulfill your Legion's Oath to unlock its trait.",
                CounterplaySystem.ParryKeyLabel, CounterplaySystem.EvadeKeyLabel, DoctrineSystem.ArtKeyLabel),
            reward: PagesText.Get("Manual.FrontBReward",
                "完成任一誓约后，在{0}锻造{1}。",
                "Fulfill any Oath to craft the {1} at the {0}.",
                forgeName, oathWeapon),
            schematicKind: 1,
            itemInternalName: "AstartesHelmet",
            tagText: $"[{codexKey}]");

        // Card C: Descent of the Brood
        DrawCard(
            b,
            new Rectangle(area.X + S(16), area.Y + S(336), S(676), S(98)),
            scale,
            AmberAccent,
            cleared: broodCleared,
            partial: false,
            badgeText: broodCleared
                ? PagesText.Get("Manual.FrontCleared", "已通关", "Cleared")
                : PagesText.Get("Manual.FrontPending", "待通关", "Pending"),
            title: PagesText.Get("Manual.FrontCName", "C · 虫巢降临", "C · Hivefall"),
            trigger: PagesText.Get("Manual.FrontCTrigger", "地表右键 {0}（左键仍为原首领战）", "Surface RMB {0} (LMB = classic boss)", fangName),
            body: PagesText.Get("Manual.FrontCBody",
                "靠近炮台维修。暴君破土时按 [{1}] 或右键{0}登机。\n每人每场限借一台骑士，再按 [{1}] 离机。",
                "Repair nearby guns. At the breach, use [{1}] or RMB {0}.\nEach player gets one Knight per battle. Press [{1}] to exit.",
                fangName, WalkerPilot.ExitBinding),
            reward: PagesText.Get("Manual.FrontCReward",
                "正式通关后，全队共享一件{0}。",
                "Clear the battle to earn one {0} for the team.",
                broodWeapon),
            schematicKind: 2,
            itemInternalName: "BroodFang",
            tagText: PagesText.Get("Manual.FrontTagRmb", "右键", "RMB"));
    }

    private static void DrawCard(
        SpriteBatch b,
        Rectangle card,
        float scale,
        Color accent,
        bool cleared,
        bool partial,
        string badgeText,
        string title,
        string trigger,
        string body,
        string reward,
        int schematicKind,
        string itemInternalName,
        string tagText)
    {
        int S(float n) => (int)MathF.Round(n * scale);

        // Coarse-pixel gothic card frame
        PanelInk.Fill(b, card, GothicChrome.Ink);
        Rectangle inner = new(card.X + 2, card.Y + 2, card.Width - 4, card.Height - 4);
        Color bodyFill = cleared ? new Color(18, 44, 42, 246) : new Color(20, 27, 44, 246);
        PanelInk.Fill(b, inner, bodyFill);
        Color rim = cleared ? GreenMint : accent;
        PanelInk.Fill(b, new Rectangle(inner.X, inner.Y, inner.Width, 2), rim * 0.55f);
        PanelInk.Fill(b, new Rectangle(inner.X, inner.Y, 4, inner.Height), rim * 0.9f);
        PanelInk.Fill(b, new Rectangle(inner.X, inner.Bottom - 2, inner.Width, 2), GothicChrome.Ink * 0.7f);

        // Left illustrated schematic tray
        Rectangle tray = new(card.X + S(10), card.Y + S(7), S(106), S(84));
        GothicChrome.RecessedTray(b, tray);
        DrawSchematic(b, tray, scale, schematicKind, accent, itemInternalName, tagText);

        // Right text column
        int cx = tray.Right + S(10);
        int cw = card.Right - cx - S(10);

        // Completion slot badge on top-right
        Rectangle badge = new(card.Right - S(116), card.Y + S(7), S(106), S(22));
        Color badgeBorder = cleared ? GreenMint : partial ? GoldBright : new Color(92, 104, 128);
        Color badgeFill = cleared ? new Color(22, 62, 54, 246) : partial ? new Color(56, 46, 22, 246) : new Color(18, 22, 34, 246);
        Color badgeInk = cleared ? GreenMint : partial ? GoldBright : PendingInk;
        PanelInk.Fill(b, badge, GothicChrome.Ink);
        PanelInk.Fill(b, new Rectangle(badge.X + 2, badge.Y + 2, badge.Width - 4, badge.Height - 4), badgeFill);
        PanelInk.Fill(b, new Rectangle(badge.X + 2, badge.Y + 2, badge.Width - 4, 2), badgeBorder * 0.85f);

        // 2x2 pixel status pip inside left side of badge
        int pipSize = Math.Max(4, S(6));
        PanelInk.Fill(b, new Rectangle(badge.X + S(7), badge.Y + (badge.Height - pipSize) / 2, pipSize, pipSize), badgeBorder);
        Rectangle badgeTextBox = new(badge.X + S(16), badge.Y + 1, badge.Width - S(20), badge.Height - 2);
        GothicChrome.CenteredText(b, badgeText, badgeTextBox, badgeInk, 0.72f * scale, 4, 2);

        // Title + trigger hint (measured dynamically so ZH & EN never collide)
        int headerMaxW = badge.X - cx - S(8);
        float titleScale = 0.84f * scale;
        float measuredTitle = FontAssets.MouseText.Value.MeasureString(title).X * titleScale;
        int titleBoxW = (int)MathF.Min(S(184), MathF.Ceiling(measuredTitle) + S(4));
        DoctrineText.DrawFittedSingleLine(
            b, title, new Vector2(cx, card.Y + S(17)),
            cleared ? GreenMint : accent, titleBoxW, titleScale, 0.62f * scale);

        int trigX = cx + titleBoxW + S(8);
        int trigW = headerMaxW - titleBoxW - S(8);
        if (trigW > S(48))
        {
            DoctrineText.DrawFittedSingleLine(
                b, trigger, new Vector2(trigX, card.Y + S(18)),
                TriggerInk, trigW, 0.70f * scale, 0.50f * scale);
        }

        // Tactical body (2 wrapped lines)
        DoctrineText.DrawWrapped(
            b, body, new Vector2(cx, card.Y + S(30)),
            BodyInk, cw, 2, S(16), 0.70f * scale);

        // Bottom reward / weapon drop strip
        Rectangle strip = new(cx, card.Y + S(70), cw, S(21));
        PanelInk.Fill(b, strip, GothicChrome.Ink);
        PanelInk.Fill(b, new Rectangle(strip.X + 1, strip.Y + 1, strip.Width - 2, strip.Height - 2), new Color(14, 18, 28, 245));
        PanelInk.Fill(b, new Rectangle(strip.X + 1, strip.Y + 1, 3, strip.Height - 2), (cleared || partial ? GreenMint : GoldBright) * 0.85f);
        DoctrineText.DrawFittedSingleLine(
            b, reward, new Vector2(strip.X + S(9), strip.Center.Y),
            cleared || partial ? GreenMint : GoldBright, strip.Width - S(16), 0.69f * scale, 0.50f * scale);
    }

    private static void DrawSchematic(
        SpriteBatch b, Rectangle tray, float scale, int kind, Color accent, string itemInternalName, string tagText)
    {
        int S(float n) => (int)MathF.Round(n * scale);
        void Px(int ox, int oy, int w, int h, Color c) =>
            PanelInk.Fill(b, new Rectangle(tray.X + S(ox), tray.Y + S(oy), Math.Max(2, S(w)), Math.Max(2, S(h))), c);

        // Real trigger/armor item icon on the left side of the tray
        if (ModContent.TryFind<ModItem>("Warhammer40kMod/" + itemInternalName, out var modItem))
        {
            Main.instance.LoadItem(modItem.Type);
            Texture2D tex = TextureAssets.Item[modItem.Type].Value;
            Rectangle src = Main.itemAnimations[modItem.Type]?.GetFrame(tex) ?? tex.Frame();
            float fit = Math.Min(1.15f, 34f / Math.Max(1, Math.Max(src.Width, src.Height))) * scale;
            Vector2 pos = new Vector2(tray.X + S(23), tray.Y + S(28)).Floor();
            b.Draw(tex, pos, src, Color.White, 0f, src.Size() * 0.5f, fit, SpriteEffects.None, 0f);
        }

        // Action tag pill under item icon ("RMB" / "[K]")
        Rectangle tagRect = new(tray.X + S(6), tray.Y + S(56), S(36), S(20));
        PanelInk.Fill(b, tagRect, GothicChrome.Ink);
        PanelInk.Fill(b, new Rectangle(tagRect.X + 2, tagRect.Y + 2, tagRect.Width - 4, tagRect.Height - 4), new Color(34, 42, 62));
        PanelInk.Fill(b, new Rectangle(tagRect.X + 2, tagRect.Y + 2, tagRect.Width - 4, 2), accent * 0.8f);
        GothicChrome.CenteredText(b, tagText, tagRect, GoldBright, 0.62f * scale, 4, 2);

        // Vertical divider separating icon from coarse-pixel tactical schematic
        Px(46, 8, 2, 68, GothicChrome.GoldShadow * 0.55f);

        if (kind == 0)
        {
            // Chapter A schematic: Sky Eye -> Lock Beam -> Mirror Shatter + Dodge arrow
            // Giant eye in sky
            Px(58, 12, 34, 4, new Color(110, 62, 178));
            Px(54, 16, 42, 6, VioletAccent);
            Px(58, 22, 34, 4, new Color(110, 62, 178));
            Px(72, 14, 6, 10, GoldBright);
            Px(74, 16, 2, 6, GothicChrome.Ink);

            // Vertical lock beam hitting mirror
            Px(73, 28, 4, 26, new Color(255, 220, 120, 190));
            Px(74, 28, 2, 26, Color.White * 0.85f);

            // Shattered cyan mirror shard + sparks
            Px(71, 52, 8, 14, new Color(74, 224, 255));
            Px(73, 54, 4, 10, Color.White);
            Px(64, 54, 4, 4, GoldBright);
            Px(82, 50, 4, 4, GoldBright);

            // Dodge chevron to the right
            Px(86, 66, 10, 2, GreenMint);
            Px(92, 64, 4, 2, GreenMint);
            Px(92, 68, 4, 2, GreenMint);
            // Ground line
            Px(52, 72, 46, 2, GothicChrome.IronBevel);
        }
        else if (kind == 1)
        {
            // Chapter B schematic: Purity Oath Seal -> Forge Anvil + Golden Glaive gleam
            // Golden purity seal + twin crimson parchment ribbons
            Px(68, 12, 14, 14, GothicChrome.GoldMid);
            Px(70, 14, 10, 10, GoldBright);
            Px(73, 17, 4, 4, new Color(206, 46, 54));
            Px(70, 26, 4, 12, new Color(188, 44, 56));
            Px(76, 26, 4, 10, new Color(224, 66, 74));

            // Down arrow to forge
            Px(74, 42, 2, 8, GoldBright);
            Px(72, 46, 6, 2, GoldBright);

            // Imperial Forge anvil + golden glaive slash
            Px(58, 56, 34, 6, GothicChrome.IronBevel);
            Px(64, 62, 22, 6, GothicChrome.IronMid);
            Px(58, 68, 34, 4, GothicChrome.GoldMid);
            // Diagonal blade gleam
            Px(82, 44, 12, 2, GoldBright);
            Px(86, 42, 6, 2, Color.White);
        }
        else
        {
            // Chapter C schematic: Left & Right Defense Turrets + Repair cross + Central Eruption/Knight crest
            // Ground line
            Px(52, 72, 46, 2, GothicChrome.IronBevel);
            // Left turret + green repair cross
            Px(54, 56, 10, 16, GothicChrome.IronBevel);
            Px(56, 52, 8, 4, AmberAccent);
            Px(57, 38, 2, 8, GreenMint);
            Px(54, 41, 8, 2, GreenMint);

            // Right turret
            Px(86, 56, 10, 16, GothicChrome.IronBevel);
            Px(86, 52, 8, 4, AmberAccent);

            // Central hive surge spike
            Px(70, 62, 10, 10, new Color(168, 46, 74));
            Px(73, 56, 4, 8, AmberAccent);

            // Golden Imperial Knight chevron above
            Px(68, 16, 14, 10, GothicChrome.GoldMid);
            Px(70, 18, 10, 6, GoldBright);
            Px(72, 20, 6, 2, new Color(74, 224, 255));
            Px(64, 22, 4, 8, GothicChrome.IronBevel);
            Px(82, 22, 4, 8, GothicChrome.IronBevel);
            Px(74, 30, 2, 10, GoldBright * 0.85f);
        }
    }
}
