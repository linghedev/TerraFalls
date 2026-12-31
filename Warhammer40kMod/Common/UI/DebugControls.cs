using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Commands;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.UI;

internal sealed class DebugPanel(Action close, int initialTab = 0) : FieldPage
{
    internal const int WrathTabIndex = 1;
    private const int BaseWidth = 440;
    private const int BaseHeight = 456;

    private sealed record Choice(
        Func<string> Text,
        Action Run,
        Color Tint,
        Func<bool> Lit = null,
        bool Disabled = false);

    private readonly string[] _tabs = ["Play", "WrathTab", "KitTab", "ChaosTab", "XenosTab", "SiegeTab", "SupportTab"];
    private int _tab = Math.Clamp(initialTab, 0, 6);
    private float _scale = 1f;
    internal int CurrentTab => _tab;

    private int S(float v) => (int)MathF.Round(v * _scale);

    private static Player P => Main.LocalPlayer;
    private static WalkerPilot Pilot => P.GetModPlayer<WalkerPilot>();
    private static DebugPanelSystem SystemUI => ModContent.GetInstance<DebugPanelSystem>();
    private static bool Flying => P.mount.Active && P.mount.Type == MountID.UFO;
    private static bool Safe => P.GetModPlayer<DebugProtection>().Active;

    private static string L(string key) => key switch
    {
        "WrathTab" => WrathAccess.Local("DebugPanel.WrathTab", "帝怒", "Wrath"),
        "WrathQuick" => WrathAccess.Local("DebugPanel.WrathQuick", "帝皇之怒 · 安全领取体验装备包", "Emperor's Wrath · Safe Preview Kit"),
        "WrathUsageBtn" => WrathAccess.Local("DebugPanel.WrathUsageBtn", "查看操作说明", "Usage Guide"),
        "WrathResetCd" => WrathAccess.Local("DebugPanel.WrathResetCd", "重置支援/战技冷却", "Reset All Cooldowns"),
        "WrathLegionTrialOn" => WrathAccess.Local("DebugPanel.WrathLegionTrialOn", "开启军团试用", "Start Legion Trial"),
        "WrathLegionTrialOff" => WrathAccess.Local("DebugPanel.WrathLegionTrialOff", "结束军团试用", "End Legion Trial"),
        "WrathNote" => WrathAccess.Local("DebugPanel.WrathNote", "单人安全体验 · 不覆盖装备 · 不改战绩与设置", "Solo safe preview · Keeps gear, records & settings"),
        _ => Words.Text("DebugPanel." + key)
    };

    private void RunSolo(Action action)
    {
        if (Main.netMode == NetmodeID.SinglePlayer && !P.dead && !P.ghost)
            action();
    }

    private void BuildPage()
    {
        Body.RemoveAllChildren();

        // Top-right close button
        Button(S(392), S(10), S(36), S(30), () => "X", close, Enemy, .82f * _scale);

        // 7 gothic metallic tabs (12 + 60*i, width 58 -> 12..430 inside 440)
        for (int i = 0; i < _tabs.Length; i++)
        {
            int index = i;
            Color tabColor = index == WrathTabIndex ? Gilded : Slate;
            Button(
                S(12 + 60 * i), S(50), S(58), S(32),
                () => L(_tabs[index]),
                () => { _tab = index; BuildPage(); },
                tabColor,
                .74f * _scale,
                () => _tab == index);
        }

        // Featured full-width Emperor's Wrath quickstart bar on Play, Wrath, and Gear tabs
        bool hasHeroBanner = _tab is 0 or WrathTabIndex or 2;
        if (hasHeroBanner)
        {
            Button(
                S(12), S(90), S(416), S(38),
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

            case 5: // SiegeTab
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
        }

        int gridTop = hasHeroBanner ? 134 : 92;
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            Button(
                S(12 + 210 * (i % 2)),
                S(gridTop + (i / 2) * 40),
                S(206),
                S(36),
                c.Text,
                () => RunSolo(c.Run),
                c.Tint,
                .81f * _scale,
                c.Lit,
                disabled: c.Disabled);
        }
    }

    public override void OnInitialize()
    {
        float screenW = Main.screenWidth / Math.Max(0.5f, Main.UIScale);
        float screenH = Main.screenHeight / Math.Max(0.5f, Main.UIScale);
        _scale = Math.Clamp(Math.Min((screenW - 24f) / BaseWidth, (screenH - 24f) / BaseHeight), 0.65f, 1f);
        Create(S(BaseWidth), S(BaseHeight), false);
        BuildPage();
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

        // Recessed gothic footer tray with centered auto-fitted note
        var footer = new Rectangle(r.X + S(12), r.Y + S(418), r.Width - S(24), S(28));
        GothicChrome.RecessedTray(b, footer);
        string note = L(_tab switch
        {
            WrathTabIndex => "WrathNote",
            2 => "GearNote",
            6 => "RadioNote",
            5 => "BossNote",
            0 => "DrillNote",
            _ => "SpawnNote"
        });
        GothicChrome.CenteredText(b, note, footer, GothicChrome.MutedSteel, .74f * _scale, 12, 4);
    }
}
