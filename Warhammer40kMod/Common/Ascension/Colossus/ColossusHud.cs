using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

// Screen-readable 2x2 pixel-snapped Pilot HUD, Drydock Factory Panel, and Stationed Control Bar.
// Runs inside Terraria's UI layer (zero SpriteBatch.Begin/End). Clickable buttons mean
// zero compulsory new keybinds are ever needed.
[Autoload(Side = ModSide.Client)]
public sealed class ColossusHud : ModSystem
{
    internal static bool IsHoveringInteractiveButton { get; private set; }
    private static int _clickCooldown;

    private static readonly Color HintTextColor = new(214, 222, 234);
    private static readonly Color SubHintTextColor = new(192, 204, 220);

    public override void OnWorldUnload()
    {
        IsHoveringInteractiveButton = false;
        _clickCooldown = 0;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int idx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (idx >= 0)
            layers.Insert(idx, new LegacyGameInterfaceLayer("Warhammer40kMod: ColossusHud", DrawAll, InterfaceScaleType.UI));
    }

    private static bool HasActiveBossBar()
    {
        if (TheatreSky.CommanderIndex >= 0) return true;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.boss) return true;
        }
        return false;
    }

    private static bool IsHudSuppressed(Player p)
    {
        if (Main.dedServ || Main.hideUI || Main.gameMenu || p == null || !p.active || p.dead || p.ghost
            || Main.playerInventory || Main.drawingPlayerChat || Main.mapFullscreen || Main.ingameOptionsWindow
            || Main.inFancyUI || Main.editSign || Main.editChest || Main.hairWindow || Main.clothesWindow)
            return true;

        if (p.talkNPC >= 0 || p.sign >= 0 || p.chest != -1)
            return true;

        if (WarAtlas.Visible || ApothecaryHudSystem.PanelOpen)
            return true;

        if (ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        return false;
    }

    // Inside InterfaceScaleType.UI, Main.screenWidth and Main.screenHeight are already scaled by Main.UIScale.
    private static void ComputeBottomRightBounds(
        int fullW, int fullH, int compactW, int compactH, int narrowW,
        out Rectangle panel, out bool compact)
    {
        int uiW = Math.Max(320, Main.screenWidth);
        int uiH = Math.Max(240, Main.screenHeight);
        compact = uiW < 1040 || uiH < 640;
        bool narrow = uiW < 720 || uiH < 500;

        int margin = narrow ? 10 : (compact ? 12 : 16);
        int desiredW = narrow ? narrowW : (compact ? compactW : fullW);
        int desiredH = compact ? compactH : fullH;

        int maxW = SupportHudChrome.Snap2(Math.Max(200, uiW - margin * 2));
        int maxH = SupportHudChrome.Snap2(Math.Max(60, uiH - 16));
        int panelW = SupportHudChrome.Snap2(Math.Min(desiredW, maxW));
        int panelH = SupportHudChrome.Snap2(Math.Min(desiredH, maxH));

        int x = SupportHudChrome.Snap2(Math.Max(8, uiW - panelW - margin));
        int y = SupportHudChrome.Snap2(Math.Max(8, uiH - panelH - margin));

        // Keep strictly clear of bottom-center Boss HP bar & Commander CommandBar.
        if (HasActiveBossBar())
        {
            const int safeGap = 12;
            int bossRight = uiW / 2 + 240;
            if (x < bossRight + safeGap)
            {
                int lift = 78;
                if (TheatreSky.CommanderIndex >= 0 && BattleEffects.Options?.ShowBossCues == true)
                {
                    int cmdRight = uiW / 2 + Math.Min(412, uiW - 20) / 2;
                    if (x < cmdRight + safeGap)
                    {
                        bool cmdRaised = uiW < 1320 && uiH >= 540;
                        lift = cmdRaised ? 150 : 106;
                    }
                }
                y = SupportHudChrome.Snap2(Math.Max(8, uiH - panelH - lift));
            }
        }

        // Final protective viewport clamp for small 800x600 / high UI scales.
        x = SupportHudChrome.Snap2(Math.Clamp(x, 8, Math.Max(8, uiW - panelW - 8)));
        y = SupportHudChrome.Snap2(Math.Clamp(y, 8, Math.Max(8, uiH - panelH - 8)));
        panel = new Rectangle(x, y, panelW, panelH);
    }

    private static bool DrawAll()
    {
        IsHoveringInteractiveButton = false;
        if (_clickCooldown > 0) _clickCooldown--;

        var p = Main.LocalPlayer;
        var sys = ColossusSystem.Instance;
        if (sys == null || IsHudSuppressed(p) || Main.screenWidth < 320 || Main.screenHeight < 240)
            return true;

        if (sys.IsPilotedBy(p))
        {
            DrawPilotHud(p, sys);
            return true;
        }

        // Aiming across the factory during a fight must not spend materials.
        // Keep explicit Atlas actions, boarding and pilot controls available.
        if (!sys.IsBuilt && sys.IsPlayerNearFactory(p) && !Conquest.Busy)
        {
            DrawFactoryHud(p, sys);
            return true;
        }

        if (sys.IsBuilt && sys.State == ColossusState.Stationed &&
            (p.DistanceSQ(sys.StationedPos) <= ColossusData.BoardRange * ColossusData.BoardRange ||
             p.HeldItem.ModItem is ColossusControlRelay))
        {
            DrawStationedHud(p, sys);
            return true;
        }

        if (sys.IsBuilt && sys.State == ColossusState.Docked && sys.IsPlayerNearFactory(p) &&
            (sys.Hull < ColossusData.MaxHull || sys.Fuel < ColossusData.MaxFuel || sys.RefitCooldown > 0)
            && !Conquest.Busy)
        {
            DrawDrydockRefitHud(p, sys);
        }

        return true;
    }

    private static void DrawPilotHud(Player p, ColossusSystem sys)
    {
        var sb = Main.spriteBatch;
        // 1280x720 (full): 368x154 | 800x600 (compact): 336x138 | narrow/high UIScale: <=316x138
        ComputeBottomRightBounds(368, 154, 336, 138, 316, out Rectangle panel, out bool compact);
        int x = panel.X;
        int y = panel.Y;
        int panelW = panel.Width;

        bool alert = sys.Hull < 250 || sys.Fuel < 220 || sys.OverheatTicks > 0;
        Color accent = sys.OverheatTicks > 0 ? SupportHudChrome.AlertCrimson
            : (sys.SiegePhase != ColossusSiegePhase.None ? SupportHudChrome.EmberAmber : SupportHudChrome.GoldBright);
        SupportHudChrome.ChamferedFrame(sb, panel, alert ? SupportHudChrome.AlertCrimson : accent);

        int padX = compact ? 8 : 10;
        int innerX = x + padX;
        int innerW = panelW - padX * 2;
        int colGap = 8;
        int colW = SupportHudChrome.Snap2((innerW - colGap) * 0.5f);
        int rightColX = innerX + colW + colGap;
        int rightColW = innerW - colW - colGap;

        // Row 1: Walker Glyph + Title + Live Status Tag
        int row1Y = y + (compact ? 6 : 8);
        int tagH = compact ? 18 : 20;
        int tagW = SupportHudChrome.Snap2(Math.Min(compact ? 100f : 112f, innerW * 0.36f));
        int tagX = x + panelW - padX - tagW;
        SupportHudChrome.DrawWalkerGlyph(sb, innerX, row1Y + (tagH - 8) / 2, knight: true, accent);

        string badge;
        Color badgeCol;
        if (sys.State == ColossusState.Descending)
        {
            badge = Words.Text("Ascension.Colossus.HudDrop");
            badgeCol = SupportHudChrome.GoldBright;
        }
        else if (sys.OverheatTicks > 0)
        {
            badge = Words.Text("Ascension.Colossus.HudVent");
            badgeCol = SupportHudChrome.AlertCrimson;
        }
        else if (sys.SiegePhase == ColossusSiegePhase.Charging)
        {
            badge = Words.Text("Ascension.Colossus.HudLock");
            badgeCol = SupportHudChrome.EmberAmber;
        }
        else if (sys.SiegePhase == ColossusSiegePhase.Firing)
        {
            badge = Words.Text("Ascension.Colossus.HudFiring");
            badgeCol = SupportHudChrome.GoldBright;
        }
        else if (sys.SecondaryCooldown > 0)
        {
            badge = (Math.Ceiling(sys.SecondaryCooldown / 6f) * 0.1).ToString("0.0") + "s";
            badgeCol = SupportHudChrome.SteelMuted;
        }
        else if (sys.IsOverclocked)
        {
            badge = Words.Text("Ascension.Colossus.HudOverclock");
            badgeCol = SupportHudChrome.EmberAmber;
        }
        else
        {
            badge = Words.Text("Ascension.Colossus.HudSiegeReady");
            badgeCol = sys.Charge >= ColossusData.SiegeChargeCost ? SupportHudChrome.ReadyMint : SupportHudChrome.EmberAmber;
        }

        SupportHudChrome.StatusTag(sb, new Rectangle(tagX, row1Y, tagW, tagH), badge, badgeCol, badgeCol * 0.8f, compact ? 0.70f : 0.74f);

        string title = Words.Text("Ascension.Colossus.Title");
        SupportHudChrome.FittedText(sb, title, new Vector2(innerX + 14, row1Y + tagH * 0.5f),
            SupportHudChrome.GoldText, Math.Max(40, tagX - (innerX + 18)), compact ? 16f : 18f, compact ? 0.78f : 0.84f, 0.58f, 0f);

        // Row 2: Hull & Fuel (readable normal-size labels + gauges)
        int barH = compact ? 8 : 10;
        float labelMaxH = compact ? 15f : 16f;
        float labelMaxScale = compact ? 0.72f : 0.76f;

        int row2LblY = y + (compact ? 34 : 39);
        int row2BarY = y + (compact ? 44 : 50);

        int hullPct = Math.Clamp(sys.Hull / 10, 0, 100);
        float hullRatio = sys.Hull / (float)ColossusData.MaxHull;
        Color hullCol = hullRatio < 0.25f ? SupportHudChrome.AlertCrimson
            : (hullRatio < 0.50f ? SupportHudChrome.EmberAmber : SupportHudChrome.ReadyMint);
        Color hullTextCol = hullRatio < 0.25f ? SupportHudChrome.AlertCrimson : SupportHudChrome.Parchment;

        int fuelPct = Math.Clamp(sys.Fuel / 10, 0, 100);
        float fuelRatio = sys.Fuel / (float)ColossusData.MaxFuel;
        Color fuelCol = fuelRatio < 0.22f ? SupportHudChrome.AlertCrimson : SupportHudChrome.GoldBright;
        Color fuelTextCol = fuelRatio < 0.22f ? SupportHudChrome.AlertCrimson : SupportHudChrome.GoldText;

        SupportHudChrome.FittedText(sb, Words.Text("Ascension.Colossus.HudHull", hullPct),
            new Vector2(innerX, row2LblY), hullTextCol, colW, labelMaxH, labelMaxScale, 0.56f, 0f);
        SupportHudChrome.GaugeBar(sb, new Rectangle(innerX, row2BarY, colW, barH), hullRatio, hullCol, -1f);

        SupportHudChrome.FittedText(sb, Words.Text("Ascension.Colossus.HudFuel", fuelPct),
            new Vector2(rightColX, row2LblY), fuelTextCol, rightColW, labelMaxH, labelMaxScale, 0.56f, 0f);
        SupportHudChrome.GaugeBar(sb, new Rectangle(rightColX, row2BarY, rightColW, barH), fuelRatio, fuelCol, -1f);

        // Row 3: Reactor Charge (42% Siege threshold notch) & Thermal Heat (60% Overclock notch)
        int row3LblY = y + (compact ? 62 : 71);
        int row3BarY = y + (compact ? 72 : 82);

        int chargePct = Math.Clamp(sys.Charge / 10, 0, 100);
        float chargeRatio = sys.Charge / (float)ColossusData.MaxCharge;
        Color chargeCol = sys.Charge >= ColossusData.SiegeChargeCost ? SupportHudChrome.StormCyan : SupportHudChrome.EmberAmber;
        string chargeLabel = EngineEffects.SafeText("Ascension.Colossus.HudCharge", "充能 {0}%", "CHARGE {0}%", chargePct);

        int heatPct = Math.Clamp(sys.Heat, 0, 100);
        float heatRatio = sys.Heat / (float)ColossusData.MaxHeat;
        Color heatCol = sys.OverheatTicks > 0 ? SupportHudChrome.AlertCrimson
            : (sys.IsOverclocked ? SupportHudChrome.EmberAmber : new Color(92, 168, 224));
        Color heatTextCol = sys.OverheatTicks > 0 ? SupportHudChrome.AlertCrimson
            : (sys.IsOverclocked ? SupportHudChrome.EmberAmber : SupportHudChrome.Parchment);
        string heatLabel = EngineEffects.SafeText("Ascension.Colossus.HudHeat", "热量 {0}%", "HEAT {0}%", heatPct);

        SupportHudChrome.FittedText(sb, chargeLabel,
            new Vector2(innerX, row3LblY), chargeCol, colW, labelMaxH, labelMaxScale, 0.56f, 0f);
        SupportHudChrome.GaugeBar(sb, new Rectangle(innerX, row3BarY, colW, barH), chargeRatio, chargeCol, 0.42f);

        SupportHudChrome.FittedText(sb, heatLabel,
            new Vector2(rightColX, row3LblY), heatTextCol, rightColW, labelMaxH, labelMaxScale, 0.56f, 0f);
        SupportHudChrome.GaugeBar(sb, new Rectangle(rightColX, row3BarY, rightColW, barH), heatRatio, heatCol, 0.60f);

        // Divider
        int divY = y + (compact ? 86 : 98);
        SupportHudChrome.Divider(sb, innerX, divY, innerW);

        // Row 4: Full-size Clickable [STATION] / [WITHDRAW] buttons (or drop status during descent)
        int btnY = y + (compact ? 92 : 104);
        int btnH = compact ? 20 : 22;
        float btnScale = compact ? 0.72f : 0.76f;

        if (sys.State == ColossusState.Piloted)
        {
            var stationRect = new Rectangle(innerX, btnY, colW, btnH);
            if (DrawButton(sb, stationRect, Words.Text("Ascension.Colossus.BtnStation"), SupportHudChrome.StormCyan, btnScale))
                Conquest.Send(ColossusData.ChannelId, ColossusData.ActionStation, 0);

            var withdrawRect = new Rectangle(rightColX, btnY, rightColW, btnH);
            if (DrawButton(sb, withdrawRect, Words.Text("Ascension.Colossus.BtnWithdraw"), SupportHudChrome.EmberAmber, btnScale))
                Conquest.Send(ColossusData.ChannelId, ColossusData.ActionWithdraw, 0);
        }
        else
        {
            float dropProgress = sys.DescentTotal > 0 ? 1f - MathHelper.Clamp(sys.Descent / (float)sys.DescentTotal, 0f, 1f) : 1f;
            var dropRect = new Rectangle(innerX, btnY, innerW, btnH);
            SupportHudChrome.GaugeBar(sb, new Rectangle(dropRect.X, dropRect.Y + (btnH - 10) / 2, dropRect.Width, 10),
                dropProgress, SupportHudChrome.GoldBright, -1f);
        }

        // Row 5: Dedicated single readable full-width bottom hint (existing HudWeapons localization)
        int hintCenterY = y + (compact ? 124 : 139);
        SupportHudChrome.FittedText(sb, Words.Text("Ascension.Colossus.HudWeapons"),
            new Vector2(x + panelW * 0.5f, hintCenterY),
            HintTextColor, innerW, compact ? 15f : 16f, compact ? 0.70f : 0.74f, 0.52f, 0.5f);
    }

    private static void DrawFactoryHud(Player p, ColossusSystem sys)
    {
        var sb = Main.spriteBatch;
        // 1280x720 (full): 368x120 | 800x600 (compact): 336x110 | narrow/high UIScale: <=316x110
        ComputeBottomRightBounds(368, 120, 336, 110, 316, out Rectangle panel, out bool compact);
        int x = panel.X;
        int y = panel.Y;
        int panelW = panel.Width;

        Color accent = sys.TaskActive ? SupportHudChrome.EmberAmber : SupportHudChrome.GoldBright;
        SupportHudChrome.ChamferedFrame(sb, panel, accent);

        int padX = compact ? 8 : 10;
        int innerX = x + padX;
        int innerW = panelW - padX * 2;
        int colGap = 8;
        int colW = SupportHudChrome.Snap2((innerW - colGap) * 0.5f);
        int rightColX = innerX + colW + colGap;
        int rightColW = innerW - colW - colGap;

        // Row 1: Stage Header
        int headerCenterY = y + (compact ? 15 : 17);
        string stageName = Words.Text("Ascension.Colossus.StageName" + sys.Stage);
        string header = Words.Text("Ascension.Colossus.FactoryHeader", sys.Stage + 1, ColossusData.TotalStages, stageName);
        SupportHudChrome.FittedText(sb, header, new Vector2(innerX, headerCenterY),
            SupportHudChrome.GoldText, innerW, compact ? 16f : 17f, compact ? 0.74f : 0.78f, 0.54f, 0f);

        // Row 2-3: Two readable lines for either Materials (balanced across 2 rows) or Task Progress
        int line1Y = y + (compact ? 32 : 36);
        int line2Y = y + (compact ? 49 : 54);
        var costs = ColossusData.GetStageCosts(sys.Stage);
        bool hasAll = ColossusData.HasAllMaterials(p, costs);

        if (!sys.IsCurrentStageInvested)
        {
            BuildMaterialLines(p, costs, out string line1, out bool line1Met, out string line2, out bool line2Met);
            Color col1 = line1Met ? SupportHudChrome.ReadyMint : SupportHudChrome.Parchment;
            Color col2 = line2Met ? SupportHudChrome.ReadyMint : SupportHudChrome.Parchment;

            if (string.IsNullOrEmpty(line2))
            {
                SupportHudChrome.FittedText(sb, line1, new Vector2(innerX, (line1Y + line2Y) * 0.5f),
                    col1, innerW, compact ? 15f : 16f, compact ? 0.70f : 0.74f, 0.54f, 0f);
            }
            else
            {
                SupportHudChrome.FittedText(sb, line1, new Vector2(innerX, line1Y),
                    col1, innerW, compact ? 15f : 16f, compact ? 0.70f : 0.74f, 0.52f, 0f);
                SupportHudChrome.FittedText(sb, line2, new Vector2(innerX, line2Y),
                    col2, innerW, compact ? 15f : 16f, compact ? 0.70f : 0.74f, 0.52f, 0f);
            }
        }
        else
        {
            string taskTxt = Words.Text("Ascension.Colossus.TaskProgressLine", sys.TaskProgress);
            SplitParenthetical(taskTxt, out string mainLine, out string subLine);
            if (string.IsNullOrEmpty(subLine))
            {
                SupportHudChrome.FittedText(sb, mainLine, new Vector2(innerX, (line1Y + line2Y) * 0.5f),
                    SupportHudChrome.StormCyan, innerW, compact ? 15f : 16f, compact ? 0.72f : 0.76f, 0.54f, 0f);
            }
            else
            {
                SupportHudChrome.FittedText(sb, mainLine, new Vector2(innerX, line1Y),
                    SupportHudChrome.StormCyan, innerW, compact ? 15f : 16f, compact ? 0.72f : 0.76f, 0.54f, 0f);
                SupportHudChrome.FittedText(sb, subLine, new Vector2(innerX, line2Y),
                    SubHintTextColor, innerW, compact ? 14f : 15f, compact ? 0.68f : 0.72f, 0.52f, 0f);
            }
        }

        // Row 4: Progress Gauge Bar
        int barY = y + (compact ? 60 : 66);
        int barH = compact ? 8 : 10;
        float prog = sys.IsCurrentStageInvested ? sys.TaskProgress * 0.01f : (hasAll ? 1f : 0f);
        Color barCol = sys.IsCurrentStageInvested
            ? (sys.TaskActive ? SupportHudChrome.EmberAmber : SupportHudChrome.StormCyan)
            : (hasAll ? SupportHudChrome.ReadyMint : SupportHudChrome.GoldShadow);
        SupportHudChrome.GaugeBar(sb, new Rectangle(innerX, barY, innerW, barH), prog, barCol, -1f);

        int divY = y + (compact ? 74 : 82);
        SupportHudChrome.Divider(sb, innerX, divY, innerW);

        // Row 5: Action Buttons
        int btnY = y + (compact ? 82 : 90);
        int btnH = compact ? 20 : 22;
        float btnScale = compact ? 0.72f : 0.76f;

        Color invCol = !sys.IsCurrentStageInvested && hasAll ? SupportHudChrome.ReadyMint : SupportHudChrome.SteelMuted;
        if (DrawButton(sb, new Rectangle(innerX, btnY, colW, btnH), Words.Text("Ascension.Colossus.BtnInvest"), invCol, btnScale))
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionInvest, 0);

        Color fabCol = sys.IsCurrentStageInvested ? SupportHudChrome.EmberAmber : SupportHudChrome.SteelMuted;
        string fabLabel = sys.TaskActive ? Words.Text("Ascension.Colossus.BtnBoost") : Words.Text("Ascension.Colossus.BtnFabricate");
        if (DrawButton(sb, new Rectangle(rightColX, btnY, rightColW, btnH), fabLabel, fabCol, btnScale))
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionFabricate, 0);
    }

    private static void DrawStationedHud(Player p, ColossusSystem sys)
    {
        var sb = Main.spriteBatch;
        // 1280x720 (full): 332x68 | 800x600 (compact): 304x62 | narrow/high UIScale: <=292x62
        ComputeBottomRightBounds(332, 68, 304, 62, 292, out Rectangle panel, out bool compact);
        int x = panel.X;
        int y = panel.Y;
        int panelW = panel.Width;

        SupportHudChrome.ChamferedFrame(sb, panel, SupportHudChrome.StormCyan);
        int padX = compact ? 8 : 10;
        int innerX = x + padX;
        int innerW = panelW - padX * 2;
        int colGap = 8;
        int colW = SupportHudChrome.Snap2((innerW - colGap) * 0.5f);
        int rightColX = innerX + colW + colGap;
        int rightColW = innerW - colW - colGap;

        int hullPct = Math.Clamp(sys.Hull / 10, 0, 100);
        int fuelPct = Math.Clamp(sys.Fuel / 10, 0, 100);
        string head = Words.Text("Ascension.Colossus.StationedBar", hullPct, fuelPct);
        SupportHudChrome.FittedText(sb, head, new Vector2(innerX, y + (compact ? 15 : 16)),
            SupportHudChrome.GoldText, innerW, compact ? 15f : 16f, compact ? 0.74f : 0.78f, 0.54f, 0f);

        SupportHudChrome.Divider(sb, innerX, y + (compact ? 26 : 28), innerW);

        int btnY = y + (compact ? 34 : 36);
        int btnH = compact ? 20 : 22;
        float btnScale = compact ? 0.72f : 0.76f;

        if (DrawButton(sb, new Rectangle(innerX, btnY, colW, btnH), Words.Text("Ascension.Colossus.BtnBoard"), SupportHudChrome.ReadyMint, btnScale))
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionDeployOrBoard, 0);

        if (DrawButton(sb, new Rectangle(rightColX, btnY, rightColW, btnH), Words.Text("Ascension.Colossus.BtnWithdraw"), SupportHudChrome.EmberAmber, btnScale))
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionWithdraw, 0);
    }

    private static void DrawDrydockRefitHud(Player p, ColossusSystem sys)
    {
        var sb = Main.spriteBatch;
        // 1280x720 (full): 332x68 | 800x600 (compact): 304x62 | narrow/high UIScale: <=292x62
        ComputeBottomRightBounds(332, 68, 304, 62, 292, out Rectangle panel, out bool compact);
        int x = panel.X;
        int y = panel.Y;
        int panelW = panel.Width;

        SupportHudChrome.ChamferedFrame(sb, panel, SupportHudChrome.GoldBright);
        int padX = compact ? 8 : 10;
        int innerX = x + padX;
        int innerW = panelW - padX * 2;

        int hullPct = Math.Clamp(sys.Hull / 10, 0, 100);
        int fuelPct = Math.Clamp(sys.Fuel / 10, 0, 100);
        string msg = sys.RefitCooldown > 0
            ? Words.Text("Ascension.Colossus.StatusRefit", (sys.RefitCooldown + 59) / 60)
            : Words.Text("Ascension.Colossus.StatusReady", hullPct, fuelPct);
        SupportHudChrome.FittedText(sb, msg, new Vector2(innerX, y + (compact ? 15 : 16)),
            SupportHudChrome.GoldText, innerW, compact ? 15f : 16f, compact ? 0.72f : 0.76f, 0.54f, 0f);

        SupportHudChrome.Divider(sb, innerX, y + (compact ? 26 : 28), innerW);

        int btnY = y + (compact ? 34 : 36);
        int btnH = compact ? 20 : 22;
        Color col = ColossusData.HasRefitBars(p) ? SupportHudChrome.ReadyMint : SupportHudChrome.SteelMuted;
        if (DrawButton(sb, new Rectangle(innerX, btnY, innerW, btnH), Words.Text("Ascension.Colossus.BtnRefit"), col, compact ? 0.72f : 0.76f))
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionFieldRefit, 0);
    }

    private static bool DrawButton(SpriteBatch sb, Rectangle rect, string label, Color accent, float maxScale)
    {
        bool hovered = rect.Contains(Main.mouseX, Main.mouseY);
        if (hovered)
        {
            IsHoveringInteractiveButton = true;
            Main.LocalPlayer.mouseInterface = true;
        }

        Color fill = hovered ? new Color(36, 44, 62, 244) : new Color(20, 25, 36, 238);
        Color border = hovered ? Color.Lerp(accent, Color.White, 0.35f) : accent * 0.78f;

        Texture2D px = TextureAssets.MagicPixel.Value;
        sb.Draw(px, rect, SupportHudChrome.Ink * 0.96f);
        sb.Draw(px, new Rectangle(rect.X + 2, rect.Y + 2, Math.Max(0, rect.Width - 4), Math.Max(0, rect.Height - 4)), fill);
        sb.Draw(px, new Rectangle(rect.X + 2, rect.Y + 2, Math.Max(0, rect.Width - 4), 2), border);

        SupportHudChrome.FittedText(sb, label, new Vector2(rect.X + rect.Width * 0.5f, rect.Y + rect.Height * 0.5f),
            hovered ? Color.White : accent, rect.Width - 8, rect.Height - 4, maxScale, 0.54f, 0.5f);

        if (hovered && Main.mouseLeft && Main.mouseLeftRelease && _clickCooldown == 0)
        {
            _clickCooldown = 14;
            return true;
        }
        return false;
    }

    private static void BuildMaterialLines(
        Player p,
        ColossusData.MaterialCost[] costs,
        out string line1,
        out bool line1Met,
        out string line2,
        out bool line2Met)
    {
        line1 = string.Empty;
        line2 = string.Empty;
        line1Met = true;
        line2Met = true;

        int n = costs?.Length ?? 0;
        if (n == 0)
            return;

        var font = FontAssets.MouseText.Value;
        float sepW = font.MeasureString(" · ").X;
        string[] parts = new string[n];
        float[] widths = new float[n];
        bool[] met = new bool[n];

        for (int i = 0; i < n; i++)
        {
            int owned = ColossusData.CountOwned(p, in costs[i]);
            met[i] = owned >= costs[i].Count;
            string name = Words.Text("Ascension.Colossus." + costs[i].LabelKey);
            parts[i] = $"{name} {Math.Min(owned, costs[i].Count)}/{costs[i].Count}";
            widths[i] = font.MeasureString(parts[i]).X;
        }

        if (n <= 2)
        {
            line1 = string.Join(" · ", parts);
            for (int i = 0; i < n; i++)
                line1Met &= met[i];
            return;
        }

        int bestSplit = (n + 1) / 2;
        float bestMax = float.MaxValue;
        for (int split = 1; split < n; split++)
        {
            float w1 = 0f;
            for (int i = 0; i < split; i++)
                w1 += widths[i] + (i > 0 ? sepW : 0f);
            float w2 = 0f;
            for (int i = split; i < n; i++)
                w2 += widths[i] + (i > split ? sepW : 0f);
            float worst = MathF.Max(w1, w2);
            if (worst < bestMax)
            {
                bestMax = worst;
                bestSplit = split;
            }
        }

        line1 = string.Join(" · ", parts, 0, bestSplit);
        line2 = string.Join(" · ", parts, bestSplit, n - bestSplit);
        for (int i = 0; i < bestSplit; i++)
            line1Met &= met[i];
        for (int i = bestSplit; i < n; i++)
            line2Met &= met[i];
    }

    private static void SplitParenthetical(string text, out string mainLine, out string subLine)
    {
        mainLine = text;
        subLine = string.Empty;
        if (string.IsNullOrEmpty(text))
            return;

        int idx = text.IndexOf(" (", StringComparison.Ordinal);
        if (idx > 0)
        {
            mainLine = text[..idx].TrimEnd();
            subLine = text[(idx + 1)..].Trim();
            return;
        }

        idx = text.IndexOf('（');
        if (idx > 0)
        {
            mainLine = text[..idx].TrimEnd();
            subLine = text[idx..].Trim();
        }
    }
}
