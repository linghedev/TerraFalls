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
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Chapters;

[Autoload(Side = ModSide.Client)]
public sealed class ChapterMap : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var w = ChapterWorld.World;
        if (Main.gameMenu || !w.Active || w.Ending || !Main.mapFullscreen && Main.LocalPlayer.DistanceSQ(w.Scene.Center) < 180*180) return;
        var image = FieldArt.Get(w.Scene.Story == Chapter.Vigil ? "Clock" : "SporeNest");
        float size = (Main.mapFullscreen ? 33f : 22f) / image.Height;
        if (context.Draw(image, w.Scene.Center / 16f, Color.White, new SpriteFrame(1, 1), size, size * 1.25f,
            Alignment.Bottom).IsMouseOver)
            text = Words.Text("Chapters." + w.Scene.Story);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class ChapterHud : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0) layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Chapter order", Draw, InterfaceScaleType.UI));
    }

    private static string Text(string name, params object[] args) => Words.Text("Chapters." + name, args);

    private static string Objective(ChapterScene s)
    {
        bool eye = s.Story == Chapter.Vigil;
        int target = ChapterWorld.World.GazeTarget;
        return s.Phase switch
        {
            Act.Omen when eye => Text(s.Tick < 350 ? "Still" : s.Tick < 555 ? "Tower" : "Prepare"),
            Act.Omen => Text(s.Tick < 360 ? "Shadow" : "Deploy"),
            Act.Siege => Text(eye ? "Rout" : "Hold", s.Kills, s.Quota),
            Act.Descent when eye => Text("MirrorLesson"),
            Act.Won => Text(s.Practice ? "DrillWin" : eye ? "Town" : "Sunrise"),
            Act.Lost => Text("Lost"),
            _ when !eye && Main.LocalPlayer.GetModPlayer<WalkerPilot>().Driving => Text("Barrage", s.Threat),
            _ when !eye && ChapterWorld.World.HasUsedLoan(Main.LocalPlayer) => Text("Barrage", s.Threat),
            _ when !eye && (s.Phase == Act.Descent || s.Tick < 240) => Text(s.Practice ? "TestRide" : "Ride", WalkerPilot.ExitBinding),
            _ when !eye => Text("Barrage", s.Threat),
            _ when s.Breach > 0 => Text("Punish", (s.Breach + 5) / 6 / 10f),
            _ when s.GazeTick is >= 73 and < 121 => Text("Evade"),
            _ when s.GazeTick is > 0 and < 73
                && (uint)target < Main.maxPlayers && target != Main.myPlayer
                => Text("Remote", Main.player[target].name),
            _ when s.GazeTick is > 0 and < 73 => Text("Align"),
            _ => Text("MirrorLesson")
        };
    }

    private static bool Draw()
    {
        var w = ChapterWorld.World;
        if (!w.Active || Main.gameMenu || Main.hideUI || Main.playerInventory || Main.drawingPlayerChat
            || Main.mapFullscreen || Main.ingameOptionsWindow || Main.LocalPlayer.dead || Main.LocalPlayer.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true) return true;
        var s = w.Scene;
        var p = Main.LocalPlayer;
        if (p.DistanceSQ(s.Center) > 2450 * 2450) return true;
        int screen = Main.screenWidth, height = Main.screenHeight;
        if (screen < 420 || height < 310) return true;
        bool eye = s.Story == Chapter.Vigil;
        bool outside = !w.Nearby(p) && !w.Ending;
        bool lockOn = s.GazeTick is >= 73 and <= 120;
        bool title = !outside && (s.Phase == Act.Descent && s.Tick is > 42 and < 207 || w.Ending);
        // Leave the illuminated windows and the first tracking shot unobstructed.
        if (!outside && s.Phase == Act.Omen && s.Tick < (eye ? 565 : 180)) return true;
        string headline = Text(s.Story.ToString());
        if (s.Practice) headline = Text("TestBadge") + "   " + headline;
        var status = outside
            ? Text(w.Away == 0 ? "Rejoin" : "Return", p.Center.X < s.Center.X ? ">" : "<",
                (int)MathF.Ceiling(p.Distance(s.Center) / 16f), Math.Max(0, ChapterWorld.Withdrawal - w.Away + 59) / 60)
            : Objective(s);
        int width = title ? Math.Min(418, screen - 50) : Math.Clamp(screen / 4, 235, 316);
        int x = title ? (screen - width) / 2 : 16;
        int y = title ? (int)(height * .71f) : height - Math.Clamp(height / 4, 122, 194);
        int h = title ? 72 : 62;
        var b = Main.spriteBatch;
        Color c = outside || lockOn ? new Color(255, 145, 94) : s.Breach > 0 ? TacticalChrome.ReadyMint : w.Accent;
        TacticalChrome.ChamferedFrame(b, new Rectangle(x, y, width, h), c);
        int left = x + 14;
        int inner = width - 28;
        int limit = s.Phase == Act.Siege ? ChapterWorld.SiegeLimit : ChapterWorld.DuelLimit;
        int sec = Math.Max(0, limit - s.Tick + 59) / 60;
        if (title)
        {
            string label = s.Phase == Act.Descent ? Text(eye ? "Seer" : "Devourer") : headline;
            TacticalChrome.FittedText(b, label, new Vector2(x + width * .5f, y + 22),
                TacticalChrome.GoldText, inner, 23, 1.04f, .56f, .5f);
            TacticalChrome.FittedText(b, status, new Vector2(x + width * .5f, y + 48), c, inner, 18, .86f, .5f, .5f);
            return true;
        }
        bool timed = s.Phase is Act.Siege or Act.Duel;
        TacticalChrome.FittedText(b, headline, new Vector2(left, y + 17), TacticalChrome.GoldText, inner - (timed ? 49 : 0), 17, .84f);
        if (timed)
            TacticalChrome.FittedText(b, $"{sec / 60}:{sec % 60:00}", new Vector2(x + width - 14, y + 17),
                sec <= 15 ? Color.Salmon : TacticalChrome.Parchment, 48, 16, .73f, .42f, 1f);
        TacticalChrome.FittedText(b, status, new Vector2(left, y + 37), c, inner, 16, .78f);
        if (!eye && timed)
        {
            PanelInk.Bar(b, new Rectangle(left, y + 48, inner / 2 - 3, 6), s.LeftLife * .01f, s.LeftLife < 35 ? Color.Salmon : c);
            PanelInk.Bar(b, new Rectangle(left + inner / 2 + 3, y + 48, inner / 2 - 3, 6), s.RightLife * .01f,
                s.RightLife < 35 ? Color.Salmon : c);
        }
        else
        {
            float progress = s.Phase switch
            {
                Act.Omen => s.Tick / (eye ? 840f : 600f),
                Act.Siege => (float)s.Kills / s.Quota,
                Act.Descent => s.Tick / 360f,
                Act.Duel when s.Breach > 0 => s.Breach / (float)ChapterWorld.Reprieve,
                Act.Duel when s.GazeTick > 0 => s.GazeTick / 121f,
                _ => 1f
            };
            PanelInk.Bar(b, new Rectangle(left, y + 48, inner, 6), progress, c);
        }
        return true;
    }
}
