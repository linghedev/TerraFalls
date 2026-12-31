using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

[Autoload(Side = ModSide.Client)]
public sealed class ConvoyMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = ConvoySystem.Current;
        if (Main.gameMenu || sys == null || !sys.HasActiveColumn)
            return;

        Vector2 pos = sys.GetColumnCenter();
        if (pos == Vector2.Zero) return;

        var tex = FieldArt.Get("Standard");
        float scale = (Main.mapFullscreen ? 28f : 18f) / MathF.Max(1f, tex.Height);
        if (context.Draw(tex, pos / 16f, Color.White, new SpriteFrame(1, 1), scale, scale * 1.2f, Alignment.Bottom).IsMouseOver)
            text = Words.Text("Ascension.Convoy.Title");

        Vector2 nodePos = sys.ActiveBioNodePosition;
        if (sys.Mode == ConvoyMode.Operation && nodePos != Vector2.Zero)
        {
            float nodeScale = (Main.mapFullscreen ? 24f : 15f) / MathF.Max(1f, tex.Height);
            if (context.Draw(tex, nodePos / 16f, new Color(255, 108, 178), new SpriteFrame(1, 1), nodeScale, nodeScale * 1.25f, Alignment.Bottom).IsMouseOver)
                text = Words.Text("Ascension.Convoy.MapBioNode", sys.BioNodesDestroyed, sys.BioNodesTotal);
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class ConvoyHudSystem : ModSystem
{
    private int _clickLock;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int idx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (idx >= 0)
            layers.Insert(idx, new LegacyGameInterfaceLayer("Warhammer40kMod: Convoy Tactical Bar", Draw, InterfaceScaleType.UI));
    }

    public override void PostUpdateEverything()
    {
        if (_clickLock > 0) _clickLock--;
    }

    private bool Draw()
    {
        var sys = ConvoySystem.Current;
        if (sys == null || !sys.HasActiveColumn || Main.gameMenu || Main.hideUI
            || Main.playerInventory || Main.drawingPlayerChat || Main.mapFullscreen || Main.ingameOptionsWindow
            || Main.LocalPlayer.dead || Main.LocalPlayer.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        if (Main.LocalPlayer.DistanceSQ(sys.GetColumnCenter()) > 2350f * 2350f)
            return true;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw < 520 || sh < 340) return true;

        bool isOp = sys.Mode == ConvoyMode.Operation;
        int panelW = isOp ? 396 : 348;
        int panelH = isOp ? 96 : 64;
        int x = TacticalChrome.Snap2((sw - panelW) / 2);
        int y = isOp ? 26 : 22;

        var sb = Main.spriteBatch;
        Color accent = isOp
            ? (sys.ActiveStage == 2 ? TacticalChrome.AlertCrimson : TacticalChrome.EmberAmber)
            : TacticalChrome.GoldBright;

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, panelW, panelH), accent, 0.94f);

        int innerX = x + 12;
        int innerW = panelW - 24;

        // Header line: Operation stage title + unit summary + timer
        string headline = isOp
            ? Words.Text(sys.ActiveStage switch
            {
                0 => "Ascension.Convoy.HudStage0",
                1 => "Ascension.Convoy.HudStage1",
                _ => "Ascension.Convoy.HudStage2"
            })
            : Words.Text("Ascension.Convoy.HudChapterC");

        CountAliveByRole(sys, out int inf, out int armor, out int arty);
        string unitsLabel = Words.Text("Ascension.Convoy.HudForces", inf, armor, arty);

        TacticalChrome.FittedText(sb, headline, new Vector2(innerX, y + 15), TacticalChrome.GoldText, innerW - 118, 16, 0.78f);
        TacticalChrome.FittedText(sb, unitsLabel, new Vector2(x + panelW - 12, y + 15), TacticalChrome.Parchment, 114, 15, 0.68f, 0.44f, 1f);

        int btnY = y + 32;
        if (isOp)
        {
            // Progress gauge & Supply Rig integrity gauge side-by-side
            int halfW = (innerW - 8) / 2;
            float rigFrac = sys.RigMaxHp > 0 ? Math.Clamp(sys.RigHp / (float)sys.RigMaxHp, 0f, 1f) : 0f;
            Color rigCol = rigFrac < 0.35f ? TacticalChrome.AlertCrimson : TacticalChrome.ReadyMint;

            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, y + 28, halfW, 10), sys.StageMeter, accent, 0.95f);
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX + halfW + 8, y + 28, halfW, 10), rigFrac, rigCol, 0.95f);

            string progTxt = sys.ActiveStage == 2 && sys.BioNodesTotal > 0
                ? Words.Text("Ascension.Convoy.HudProgressHive", (int)MathF.Round(sys.StageMeter * 100f), sys.BioNodesDestroyed, sys.BioNodesTotal, sys.StageKills, sys.StageQuota)
                : Words.Text("Ascension.Convoy.HudProgress", (int)MathF.Round(sys.StageMeter * 100f), sys.StageKills, sys.StageQuota);
            string rigTxt = sys.RigShield > 0
                ? Words.Text("Ascension.Convoy.HudRigShield", sys.RigHp, sys.RigShield)
                : Words.Text("Ascension.Convoy.HudRig", sys.RigHp, sys.RigMaxHp);

            TacticalChrome.FittedText(sb, progTxt, new Vector2(innerX, y + 46), TacticalChrome.Parchment, halfW, 14, 0.64f);
            TacticalChrome.FittedText(sb, rigTxt, new Vector2(innerX + halfW + 8, y + 46), rigCol, halfW, 14, 0.64f);
            btnY = y + 60;
        }

        // Interactive Tactical Order Chips (calls Conquest.Send(6, action, value) directly!)
        bool showChoice = isOp && sys.ActiveStage >= 1 && sys.OpPhase is ConvoyStagePhase.Briefing or ConvoyStagePhase.Active;
        int chipCount = showChoice ? 6 : 5;
        int gap = 4;
        int chipW = (innerW - gap * (chipCount - 1)) / chipCount;
        int chipH = 24;

        DrawOrderChip(sb, new Rectangle(innerX + (chipW + gap) * 0, btnY, chipW, chipH),
            Words.Text("Ascension.Convoy.BtnAdvance"), sys.ActiveOrder == ConvoyOrder.Advance, 1f, TacticalChrome.GoldBright,
            () => Conquest.Send(ConvoyConstants.ChannelId, 1, (int)ConvoyOrder.Advance));

        DrawOrderChip(sb, new Rectangle(innerX + (chipW + gap) * 1, btnY, chipW, chipH),
            Words.Text("Ascension.Convoy.BtnHold"), sys.ActiveOrder == ConvoyOrder.Hold, 1f, TacticalChrome.StormCyan,
            () => Conquest.Send(ConvoyConstants.ChannelId, 1, (int)ConvoyOrder.Hold));

        DrawOrderChip(sb, new Rectangle(innerX + (chipW + gap) * 2, btnY, chipW, chipH),
            Words.Text("Ascension.Convoy.BtnFocus"), sys.ActiveOrder == ConvoyOrder.FocusFire, 1f, TacticalChrome.EmberAmber,
            () => Conquest.Send(ConvoyConstants.ChannelId, 1, (int)ConvoyOrder.FocusFire));

        float repairReady = sys.RepairCooldown <= 0 ? 1f : 1f - sys.RepairCooldown / (float)ConvoyConstants.RepairCooldownTicks;
        DrawOrderChip(sb, new Rectangle(innerX + (chipW + gap) * 3, btnY, chipW, chipH),
            Words.Text("Ascension.Convoy.BtnRepair"), false, repairReady, TacticalChrome.ReadyMint,
            () => Conquest.Send(ConvoyConstants.ChannelId, 1, (int)ConvoyOrder.Repair));

        float barrageReady = sys.BarrageCooldown <= 0 ? 1f : 1f - sys.BarrageCooldown / (float)ConvoyConstants.BarrageCooldownTicks;
        DrawOrderChip(sb, new Rectangle(innerX + (chipW + gap) * 4, btnY, chipW, chipH),
            Words.Text("Ascension.Convoy.BtnBarrage"), false, barrageReady, TacticalChrome.AlertCrimson,
            () => Conquest.Send(ConvoyConstants.ChannelId, 3, 0));

        if (showChoice)
        {
            bool overclock = sys.RiskChoice == ConvoyRiskChoice.Overclock;
            DrawOrderChip(sb, new Rectangle(innerX + (chipW + gap) * 5, btnY, chipW, chipH),
                Words.Text(overclock ? "Ascension.Convoy.BtnOverclock" : "Ascension.Convoy.BtnFortify"),
                overclock, 1f, overclock ? TacticalChrome.AlertCrimson : TacticalChrome.StormCyan,
                () => Conquest.Send(ConvoyConstants.ChannelId, 4, overclock ? 0 : 1));
        }

        return true;
    }

    private void DrawOrderChip(
        SpriteBatch sb, Rectangle rect, string label, bool active, float readyRatio, Color accent, Action onClick)
    {
        bool hover = rect.Contains(Main.mouseX, Main.mouseY);
        if (hover)
        {
            Main.LocalPlayer.mouseInterface = true;
            if (Main.mouseLeft && Main.mouseLeftRelease && _clickLock <= 0)
            {
                _clickLock = 14;
                onClick();
            }
        }

        Color face = active
            ? Color.Lerp(TacticalChrome.PlateDark, accent, 0.28f)
            : hover ? TacticalChrome.SteelSheen : TacticalChrome.PlateTrench;
        Color border = active || hover ? accent : TacticalChrome.GoldShadow;
        Color text = readyRatio >= 0.995f
            ? (active ? TacticalChrome.GoldText : TacticalChrome.Parchment)
            : TacticalChrome.SteelMuted;

        TacticalChrome.StatusChip(sb, rect, label, text, border, face, readyRatio, accent, 0.96f, 0.62f);
    }

    private static void CountAliveByRole(ConvoySystem sys, out int infantry, out int armor, out int artillery)
    {
        infantry = armor = artillery = 0;
        for (int i = 0; i < sys.UnitCount; i++)
        {
            ref readonly var u = ref sys.Units[i];
            if (!u.Active || !u.Alive) continue;
            if (u.IsInfantry) infantry++;
            else if (u.Kind == ConvoyUnitKind.Artillery) artillery++;
            else armor++;
        }
    }
}
