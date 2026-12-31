using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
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
public sealed class PortentsMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        if (Main.gameMenu) return;
        var sys = ModContent.GetInstance<PortentsSystem>();
        if (sys == null || sys.ActiveKind < 0 || sys.Phase is not (PortentsPhase.Omen or PortentsPhase.Active))
            return;

        if (!Main.mapFullscreen && Main.LocalPlayer.DistanceSQ(sys.Anchor) < 200f * 200f)
            return;

        string artKey = (PortentsKind)sys.ActiveKind switch
        {
            PortentsKind.BloodMoon => "Wound",
            PortentsKind.DungeonRuin => "Pylon",
            PortentsKind.JungleHive => "SporeNest",
            _ => "Standard"
        };

        var tex = FieldArt.Get(artKey);
        if (tex == null || tex.Height <= 0) return;

        float scale = (Main.mapFullscreen ? 32f : 22f) / tex.Height;
        Color tint = PortentsPalette.For(sys.ActiveKind).Accent;
        if (context.Draw(tex, sys.Anchor / 16f, Color.Lerp(Color.White, tint, 0.35f),
            new SpriteFrame(1, 1), scale, scale * 1.25f, Alignment.Center).IsMouseOver)
        {
            text = Words.Text("Ascension.Portents.Name" + sys.ActiveKind);
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class PortentsVisuals : ModSystem
{
    private static bool InVisualRange(PortentsSystem sys) =>
        !Main.dedServ && !Main.gameMenu && sys != null && sys.ActiveKind >= 0
        && sys.Phase is PortentsPhase.Omen or PortentsPhase.Active
        && Main.LocalPlayer is { active: true } p
        && p.DistanceSQ(sys.Anchor) <= PortentsRules.HudRadius * PortentsRules.HudRadius;

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!BattleEffects.Options.ShowBattleSky) return;
        var sys = ModContent.GetInstance<PortentsSystem>();
        if (!InVisualRange(sys)) return;

        PortentsTheme pal = PortentsPalette.For(sys.ActiveKind);
        float strength = sys.Phase == PortentsPhase.Active ? 0.36f : 0.18f;
        if (BattleEffects.Reduced) strength *= 0.55f;

        tileColor = Color.Lerp(tileColor, Color.Lerp(pal.Shadow, Color.White, 0.42f), strength * 0.55f);
        backgroundColor = Color.Lerp(backgroundColor, pal.Shadow, strength);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (index >= 0)
        {
            layers.Insert(index, new LegacyGameInterfaceLayer(
                "Warhammer40kMod: Portents Telemetry",
                DrawHud,
                InterfaceScaleType.UI));
        }
    }

    private static bool DrawHud()
    {
        var sys = ModContent.GetInstance<PortentsSystem>();
        if (!InVisualRange(sys)) return true;

        if (Main.hideUI || Main.playerInventory || Main.drawingPlayerChat || Main.mapFullscreen
            || Main.ingameOptionsWindow || Main.LocalPlayer.dead || Main.LocalPlayer.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw < 420 || sh < 310) return true;

        Player p = Main.LocalPlayer;
        PortentsKind kind = (PortentsKind)sys.ActiveKind;
        PortentsTheme pal = PortentsPalette.For(kind);
        bool outside = sys.Phase == PortentsPhase.Active
            && p.DistanceSQ(sys.Anchor) > PortentsRules.ArenaRadius * PortentsRules.ArenaRadius;

        string title = Words.Text("Ascension.Portents.Name" + sys.ActiveKind);
        if (kind == PortentsKind.BossEscalation)
            title = Words.Text("Ascension.Portents.HudTierTitle", title, sys.ActiveTier + 1);

        string status;
        if (outside)
        {
            string arrow = p.Center.X < sys.Anchor.X ? ">" : "<";
            int dist = (int)MathF.Ceiling(p.Distance(sys.Anchor) / 16f);
            int leftSec = Math.Max(0, PortentsRules.AbandonTicks - sys.AwayTicks + 59) / 60;
            status = Words.Text("Ascension.Portents.HudReturn", arrow, dist, leftSec);
        }
        else
        {
            status = sys.BuildObjectiveText();
        }

        int width = Math.Clamp(sw / 4, 248, 336);
        int height = sys.Phase == PortentsPhase.Active ? 74 : 60;
        int x = 16;
        int y = BattleControls.Top(sh);

        var sb = Main.spriteBatch;
        Color accent = outside
            ? TacticalChrome.AlertCrimson
            : sys.ExposeTicks > 0 ? TacticalChrome.ReadyMint : pal.Accent;

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, width, height), accent);

        int left = x + 14;
        int inner = width - 28;
        int sec = Math.Max(0, sys.Timer + 59) / 60;
        string clock = $"{sec / 60}:{sec % 60:00}";

        TacticalChrome.FittedText(sb, title, new Vector2(left, y + 16), TacticalChrome.GoldText, inner - 52, 17, 0.84f);
        TacticalChrome.FittedText(sb, clock, new Vector2(x + width - 14, y + 16),
            sec <= 15 ? Color.Salmon : TacticalChrome.Parchment, 48, 16, 0.74f, 0.44f, 1f);
        TacticalChrome.FittedText(sb, status, new Vector2(left, y + 36), accent, inner, 16, 0.78f);

        if (sys.Phase == PortentsPhase.Omen)
        {
            float omenProg = sys.OmenDuration > 0
                ? Math.Clamp(1f - sys.Timer / (float)sys.OmenDuration, 0f, 1f)
                : 0f;
            PanelInk.Bar(sb, new Rectangle(left, y + 48, inner, 6), omenProg, pal.Accent);
        }
        else
        {
            // Bar 1: Anomaly Integrity
            NPC anomaly = sys.ActiveAnomaly;
            float hpRatio = anomaly != null
                ? Math.Clamp(anomaly.life / (float)Math.Max(1, anomaly.lifeMax), 0f, 1f)
                : 0f;
            PanelInk.Bar(sb, new Rectangle(left, y + 48, inner, 6), hpRatio,
                sys.ExposeTicks > 0 ? TacticalChrome.ReadyMint : pal.Accent);

            // Bar 2: World Pressure (Contamination / Distortion / Infection / War Intensity)
            float pressureRatio = Math.Clamp(sys.Pressure / 100f, 0f, 1f);
            Color pressCol = kind != PortentsKind.BossEscalation && sys.Pressure >= 75
                ? TacticalChrome.AlertCrimson
                : pal.Mid;
            PanelInk.Bar(sb, new Rectangle(left, y + 58, inner, 5), pressureRatio, pressCol);
        }

        return true;
    }
}
