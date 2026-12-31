using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

[Autoload(Side = ModSide.Client)]
public sealed class OutridersMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = OutridersSystem.Instance;
        if (Main.gameMenu || sys == null || !sys.Active || sys.Ending) return;
        Texture2D icon = FieldArt.Get("Relay");
        if (icon == null) return;
        float size = (Main.mapFullscreen ? 28f : 20f) / icon.Height;
        if (context.Draw(icon, sys.ArenaCenter / 16f, sys.EventAccent, new SpriteFrame(1, 1), size, size * 1.25f, Alignment.Bottom).IsMouseOver)
        {
            text = sys.EventId switch
            {
                0 => Words.Text("Ascension.Outriders.EventOrcTitle"),
                1 => Words.Text("Ascension.Outriders.EventAzureTitle"),
                _ => Words.Text("Ascension.Outriders.EventMachineTitle")
            };
        }
    }
}

/// <summary>
/// Client-only world-space set-piece renderer (Artillery Assembly Rig, Drone Markerlink Tethers,
/// Ordnance Cells, Articulated Death FX) and compact dark-gold tactical HUD.
/// Uses LegacyGameInterfaceLayer exclusively — never calls SpriteBatch.Begin/End.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class OutridersVisualSystem : ModSystem
{
    public override void OnWorldUnload() => OutridersArt.ClearDeaths();

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;
        OutridersArt.UpdateDeaths();

        var sys = OutridersSystem.Instance;
        if (sys == null || !sys.Active || Main.LocalPlayer == null || !Main.LocalPlayer.active) return;
        if (Main.LocalPlayer.DistanceSQ(sys.ArenaCenter) > 2200f * 2200f) return;

        if (sys.EventId == 2)
        {
            Lighting.AddLight(sys.ArenaCenter + new Vector2(0f, -32f), 0.85f, 0.52f, 0.18f);
            for (int i = 0; i < OutridersSystem.MaxCells; i++)
            {
                if (!sys.Cells[i].Active) continue;
                Lighting.AddLight(sys.Cells[i].Pos - Vector2.UnitY * 14f, 0.72f, 0.48f, 0.14f);
            }
        }
        else
        {
            Lighting.AddLight(sys.ArenaCenter + new Vector2(0f, -24f), sys.EventAccent.ToVector3() * 0.42f);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int worldIdx = layers.FindIndex(l => l.Name == "Vanilla: Entity Health Bars");
        if (worldIdx < 0) worldIdx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (worldIdx >= 0)
            layers.Insert(worldIdx, new LegacyGameInterfaceLayer("Warhammer40kMod: Outriders World", DrawWorldLayer, InterfaceScaleType.Game));

        int uiIdx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (uiIdx >= 0)
            layers.Insert(uiIdx, new LegacyGameInterfaceLayer("Warhammer40kMod: Outriders HUD", DrawHudLayer, InterfaceScaleType.UI));
    }

    private static bool DrawWorldLayer()
    {
        if (Main.gameMenu || Main.LocalPlayer == null || !Main.LocalPlayer.active) return true;
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Main.screenPosition;

        // Articulated death animations (always active for any recently killed Outriders units)
        OutridersArt.DrawDeaths(sb, screenPos);

        var sys = OutridersSystem.Instance;
        if (sys == null || !sys.Active) return true;
        if (Main.LocalPlayer.DistanceSQ(sys.ArenaCenter) > 2200f * 2200f) return true;

        float flash = BattleEffects.Flash;

        if (sys.EventId == 0)
        {
            // Subtle Orc Scrap convoy rally markers on flanks
            DrawFlankMarker(sb, screenPos, sys.LeftFlank, OutridersArt.ScrapHot * (0.75f * flash));
            DrawFlankMarker(sb, screenPos, sys.RightFlank, OutridersArt.ScrapHot * (0.75f * flash));
        }
        else if (sys.EventId == 1)
        {
            // Crisp Azure Drone-to-Suit Ranged Linkage tethers
            int droneType = ModContent.NPCType<OutridersAzureDrone>();
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.type != droneType || n.life <= 0 || n.ModNPC is not OutridersAzureDrone drone) continue;
                NPC suit = drone.LinkedSuit;
                if (suit == null) continue;
                OutridersArt.Line(sb, screenPos, n.Center, suit.Center, OutridersArt.AzureHot * (0.58f * flash), 2f);
                OutridersArt.Ring(sb, screenPos, suit.Center, 36f, OutridersArt.AzureHot * (0.35f * flash), 2f, 12);
            }
            DrawFlankMarker(sb, screenPos, sys.LeftFlank, OutridersArt.AzureHot * (0.65f * flash));
            DrawFlankMarker(sb, screenPos, sys.RightFlank, OutridersArt.AzureHot * (0.65f * flash));
        }
        else if (sys.EventId == 2)
        {
            // Interactive 3-stage Artillery Assembly Rig + collectible Ordnance Cells
            OutridersArt.DrawArtilleryAssemblySite(
                sb,
                screenPos,
                sys.ArenaCenter,
                sys.AssemblyPct,
                sys.RigIntegrity,
                sys.RigFireTicks,
                sys.WeldingActive,
                sys.RigAimAngle);

            for (int i = 0; i < OutridersSystem.MaxCells; i++)
            {
                if (!sys.Cells[i].Active) continue;
                OutridersArt.DrawOrdnanceCell(sb, screenPos, sys.Cells[i].Pos, i * 19);
            }
        }

        return true;
    }

    private static void DrawFlankMarker(SpriteBatch sb, Vector2 screenPos, Vector2 ground, Color accent)
    {
        if (ground == Vector2.Zero || Main.LocalPlayer.DistanceSQ(ground) > 1500f * 1500f) return;
        OutridersArt.Line(sb, screenPos, ground + new Vector2(0f, -2f), ground + new Vector2(0f, -34f), OutridersArt.Ink, 6f);
        OutridersArt.Line(sb, screenPos, ground + new Vector2(0f, -4f), ground + new Vector2(0f, -32f), accent, 2f);
        OutridersArt.Box(sb, screenPos, ground + new Vector2(0f, -36f), 10f, 6f, 0f, accent);
    }

    private static bool DrawHudLayer()
    {
        if (Main.gameMenu || Main.hideUI || Main.playerInventory || Main.drawingPlayerChat
            || Main.mapFullscreen || Main.ingameOptionsWindow)
            return true;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.ghost) return true;

        SpriteBatch sb = Main.spriteBatch;
        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw < 420 || sh < 300) return true;

        // 1. Active Outriders Faction Warfare HUD Card
        var sys = OutridersSystem.Instance;
        if (sys != null && sys.Active && p.DistanceSQ(sys.ArenaCenter) <= 2600f * 2600f)
        {
            DrawEventCard(sb, sys, p, sw, sh);
        }

        // 2. Active Player Machine Telemetry Chip (Scrap Ram-Truck / Jet Combat Suit)
        var mp = p.GetModPlayer<OutridersMachinePlayer>();
        if (mp.InScrapRig || mp.InJetSuit)
        {
            DrawMachineStrip(sb, mp, sw, sh);
        }

        return true;
    }

    private static void DrawEventCard(SpriteBatch sb, OutridersSystem sys, Player p, int sw, int sh)
    {
        int w = Math.Clamp(sw / 4, 250, 326);
        int h = sys.EventId == 2 ? 78 : 66;
        int x = 16;
        int y = BattleControls.Top(sh);

        bool outside = p.DistanceSQ(sys.ArenaCenter) > OutridersSystem.ArenaRadius * OutridersSystem.ArenaRadius && !sys.Ending;
        Color accent = outside ? TacticalChrome.AlertCrimson : sys.EventAccent;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, h), accent);

        string title = sys.EventId switch
        {
            0 => Words.Text("Ascension.Outriders.EventOrcTitle"),
            1 => Words.Text("Ascension.Outriders.EventAzureTitle"),
            _ => Words.Text("Ascension.Outriders.EventMachineTitle")
        };

        int left = x + 12;
        int inner = w - 24;
        int sec = Math.Max(0, (sys.Timer + 59) / 60);
        TacticalChrome.FittedText(sb, title, new Vector2(left, y + 16), TacticalChrome.GoldText, inner - 48, 17, 0.84f);
        if (!sys.Ending)
            TacticalChrome.FittedText(sb, $"{sec / 60}:{sec % 60:00}", new Vector2(x + w - 12, y + 16),
                sec <= 20 ? Color.Salmon : TacticalChrome.Parchment, 46, 16, 0.72f, 0.44f, 1f);

        string sub;
        if (outside)
        {
            string arrow = p.Center.X < sys.ArenaCenter.X ? ">" : "<";
            int tiles = (int)MathF.Ceiling(p.Distance(sys.ArenaCenter) / 16f);
            int rem = Math.Max(0, (OutridersSystem.WithdrawLimit - sys.AwayTicks + 59) / 60);
            sub = Words.Text("Ascension.Outriders.HudReturn", arrow, tiles, rem);
        }
        else if (sys.Phase == OutridersPhase.Rally)
        {
            sub = Words.Text("Ascension.Outriders.HudRally");
        }
        else if (sys.Phase == OutridersPhase.Won)
        {
            sub = Words.Text("Ascension.Outriders.HudWon");
        }
        else if (sys.Phase == OutridersPhase.Lost)
        {
            sub = Words.Text("Ascension.Outriders.HudLost");
        }
        else if (sys.EventId == 0)
        {
            sub = Words.Text("Ascension.Outriders.HudOrcObj", sys.Wave, sys.Kills, sys.Quota);
        }
        else if (sys.EventId == 1)
        {
            int linked = CountActiveLinkedDrones();
            sub = Words.Text("Ascension.Outriders.HudAzureObj", sys.Wave, sys.Kills, sys.Quota, linked);
        }
        else if (sys.Phase == OutridersPhase.Finale)
        {
            sub = Words.Text("Ascension.Outriders.HudMachineFinale", sys.RigIntegrity);
        }
        else
        {
            sub = sys.AssemblyPct >= 34 && sys.SalvoCooldown <= 0
                ? Words.Text("Ascension.Outriders.HudSalvoReady", sys.AssemblyPct, sys.RigIntegrity)
                : Words.Text("Ascension.Outriders.HudMachineObj", sys.AssemblyPct, sys.RigIntegrity);
        }

        TacticalChrome.FittedText(sb, sub, new Vector2(left, y + 36), accent, inner, 16, 0.76f);

        if (sys.EventId == 2)
        {
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 50, inner, 8), sys.AssemblyPct / 100f, OutridersArt.ForgeHot);
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 62, inner, 8), sys.RigIntegrity / 100f,
                sys.RigIntegrity < 35 ? TacticalChrome.AlertCrimson : TacticalChrome.ReadyMint);
        }
        else if (sys.Quota > 0 && sys.Phase == OutridersPhase.Combat)
        {
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 50, inner, 8), sys.Kills / (float)sys.Quota, accent);
        }
    }

    private static void DrawMachineStrip(SpriteBatch sb, OutridersMachinePlayer mp, int sw, int sh)
    {
        int w = 216;
        int h = 56;
        int x = sw - w - 16;
        int y = sh - h - 78;
        Color accent = mp.InScrapRig ? OutridersArt.ScrapHot : OutridersArt.AzureHot;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, h), accent);

        int left = x + 10;
        int inner = w - 20;
        if (mp.InScrapRig)
        {
            string head = Words.Text("Ascension.Outriders.HudScrapRig");
            string status = mp.TurboCooldown <= 0
                ? Words.Text("Ascension.Outriders.HudTurboReady")
                : Words.Text("Ascension.Outriders.HudTurboCool", (mp.TurboCooldown + 59) / 60);
            TacticalChrome.FittedText(sb, head, new Vector2(left, y + 15), TacticalChrome.GoldText, inner, 15, 0.76f);
            TacticalChrome.FittedText(sb, status, new Vector2(left, y + 32), accent, inner, 14, 0.72f);
            float ready = mp.TurboCooldown <= 0 ? 1f : 1f - mp.TurboCooldown / 210f;
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 42, inner, 6), ready, accent);
        }
        else
        {
            string head = Words.Text("Ascension.Outriders.HudJetSuit");
            string status = mp.DashCooldown <= 0
                ? Words.Text("Ascension.Outriders.HudDashReady")
                : Words.Text("Ascension.Outriders.HudDashCool", (mp.DashCooldown + 59) / 60);
            TacticalChrome.FittedText(sb, head, new Vector2(left, y + 15), TacticalChrome.GoldText, inner, 15, 0.76f);
            TacticalChrome.FittedText(sb, status, new Vector2(left, y + 32), accent, inner, 14, 0.72f);
            TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 42, inner, 6), mp.JetFuel / 100f, OutridersArt.AzureHot);
        }
    }

    private static int CountActiveLinkedDrones()
    {
        int droneType = ModContent.NPCType<OutridersAzureDrone>();
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == droneType && n.life > 0 && n.ModNPC is OutridersAzureDrone d && d.LinkedSuit != null)
                count++;
        }
        return count;
    }
}
