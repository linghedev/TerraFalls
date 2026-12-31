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
public sealed class EpitaphMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = EpitaphSystem.Instance;
        if (Main.gameMenu || !sys.Active || sys.Ending) return;
        if (!Main.mapFullscreen && Main.LocalPlayer.DistanceSQ(sys.Scene.Center) < 180f * 180f) return;

        Texture2D icon = null;
        try { icon = FieldArt.Get(sys.Scene.IsTomb ? "Pylon" : "Wound"); } catch { icon = null; }
        if (icon == null || icon.IsDisposed) return;

        float size = (Main.mapFullscreen ? 30f : 20f) / Math.Max(1, icon.Height);
        if (context.Draw(icon, sys.Scene.Center / 16f, Color.White, new SpriteFrame(1, 1), size, size * 1.25f,
            Alignment.Bottom).IsMouseOver)
        {
            text = Words.Text(sys.Scene.IsTomb ? "Ascension.Epitaph.TombTitle" : "Ascension.Epitaph.SonicTitle");
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class EpitaphHud : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Epitaph Arena", Draw, InterfaceScaleType.UI));
    }

    private static string Objective(in EpitaphScene s)
    {
        if (s.Phase == EpitaphPhase.Intro)
        {
            int bit = s.IsTomb ? EpitaphSystem.TombBit : EpitaphSystem.SonicTempleBit;
            return Words.Text(Conquest.Won(bit)
                ? "Ascension.Epitaph.HudIntroSkip"
                : (s.IsTomb ? "Ascension.Epitaph.HudTombIntro" : "Ascension.Epitaph.HudSonicIntro"));
        }

        if (s.Phase == EpitaphPhase.Victory)
            return Words.Text(s.IsTomb ? "Ascension.Epitaph.HudTombWon" : "Ascension.Epitaph.HudSonicWon");
        if (s.Phase == EpitaphPhase.Lost)
            return Words.Text("Ascension.Epitaph.HudLost");

        if (s.BreachTick > 0)
            return Words.Text("Ascension.Epitaph.HudBreach", (s.BreachTick + 5) / 6 / 10f);

        if (s.UltState == EpitaphUltState.Active)
        {
            if (s.IsSonic)
            {
                bool inWin = s.UltTick >= EpitaphSystem.SonicWindowStart;
                return Words.Text(inWin ? "Ascension.Epitaph.HudSonicSnap" : "Ascension.Epitaph.HudSonicBeat",
                    s.UltBeat + 1, s.UltBeatMax, s.UltHits);
            }
            return Words.Text("Ascension.Epitaph.HudTombGates", s.UltHits, s.UltBeatMax);
        }

        if (s.Stage == 2 && s.CollapseTick < EpitaphScene.CollapseDuration)
            return Words.Text(s.IsTomb ? "Ascension.Epitaph.HudTombCollapse" : "Ascension.Epitaph.HudSonicCollapse");

        return Words.Text(s.IsTomb ? "Ascension.Epitaph.HudTombDuel" : "Ascension.Epitaph.HudSonicDuel", s.Stage);
    }

    private static bool Draw()
    {
        var sys = EpitaphSystem.Instance;
        if (!sys.Active || Main.gameMenu || Main.hideUI || Main.playerInventory || Main.drawingPlayerChat
            || Main.mapFullscreen || Main.ingameOptionsWindow || Main.LocalPlayer.dead || Main.LocalPlayer.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        var s = sys.Scene;
        var p = Main.LocalPlayer;
        if (p.DistanceSQ(s.Center) > 2500f * 2500f) return true;

        int screenW = Main.screenWidth;
        int screenH = Main.screenHeight;
        if (screenW < 420 || screenH < 310) return true;

        bool outside = !sys.Nearby(p) && !sys.Ending;
        bool inUlt = s.Phase == EpitaphPhase.Duel && s.UltState == EpitaphUltState.Active;
        bool inSnap = inUlt && s.IsSonic && s.UltTick >= EpitaphSystem.SonicWindowStart;

        string stageRoman = s.Stage switch { 3 => "III", 2 => "II", _ => "I" };
        string headline = Words.Text(s.IsTomb ? "Ascension.Epitaph.TombTitle" : "Ascension.Epitaph.SonicTitle");
        if (s.Phase == EpitaphPhase.Duel)
            headline = $"{headline}  [{stageRoman}]";

        string status = outside
            ? Words.Text(s.Away == 0 ? "Ascension.Epitaph.HudRejoin" : "Ascension.Epitaph.HudReturn",
                p.Center.X < s.Center.X ? ">" : "<",
                (int)MathF.Ceiling(p.Distance(s.Center) / 16f),
                Math.Max(0, EpitaphSystem.WithdrawalTicks - s.Away + 59) / 60)
            : Objective(in s);

        int width = Math.Clamp(screenW / 4, 248, 336);
        int x = 16;
        int y = BattleControls.Top(screenH);
        int h = 66;

        Color accent = outside
            ? new Color(255, 145, 94)
            : s.BreachTick > 0
                ? TacticalChrome.ReadyMint
                : inSnap
                    ? new Color(112, 246, 255)
                    : sys.Accent;

        SpriteBatch sb = Main.spriteBatch;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, width, h), accent);

        int left = x + 14;
        int inner = width - 28;
        bool timed = s.Phase == EpitaphPhase.Duel;
        int sec = Math.Max(0, EpitaphSystem.DuelTimeLimit - s.Tick + 59) / 60;

        TacticalChrome.FittedText(sb, headline, new Vector2(left, y + 17),
            TacticalChrome.GoldText, inner - (timed ? 52 : 0), 17, 0.84f);
        if (timed)
        {
            TacticalChrome.FittedText(sb, $"{sec / 60}:{sec % 60:00}", new Vector2(x + width - 14, y + 17),
                sec <= 20 ? Color.Salmon : TacticalChrome.Parchment, 48, 16, 0.72f, 0.44f, 1f);
        }

        TacticalChrome.FittedText(sb, status, new Vector2(left, y + 37), accent, inner, 16, 0.78f);

        float ratio = s.Phase switch
        {
            EpitaphPhase.Intro => Math.Clamp(s.Tick / (float)Math.Max(1, s.IntroLength), 0f, 1f),
            EpitaphPhase.Duel when s.BreachTick > 0 => s.BreachTick / (float)EpitaphScene.BreachDuration,
            EpitaphPhase.Duel when inUlt && s.IsSonic => s.UltTick / (float)EpitaphSystem.SonicBeatTicks,
            EpitaphPhase.Duel when inUlt && s.IsTomb => s.UltTick / (float)EpitaphSystem.TombChannelTicks,
            EpitaphPhase.Victory => Math.Clamp(1f - s.Tick / (float)EpitaphScene.VictoryDuration, 0f, 1f),
            EpitaphPhase.Lost => Math.Clamp(1f - s.Tick / (float)EpitaphScene.LostDuration, 0f, 1f),
            _ => 1f
        };

        TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 48, inner, 8), ratio, accent);
        return true;
    }
}
