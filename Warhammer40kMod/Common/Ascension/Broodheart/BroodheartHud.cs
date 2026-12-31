using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Minimap & fullscreen map markers for the Site(3) Broodheart assault, active Incubators, and the Matriarch.
/// Uses existing FieldArt SporeNest icon — zero autoload asset misses, zero SpriteBatch Begin/End calls.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BroodheartMap : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = BroodheartSystem.Instance;
        if (Main.gameMenu || !sys.Active || sys.Ending) return;

        Texture2D icon;
        try { icon = FieldArt.Get("SporeNest"); }
        catch { return; }
        if (icon == null || icon.IsDisposed) return;

        float baseScale = (Main.mapFullscreen ? 26f : 18f) / Math.Max(1, icon.Height);

        // Draw active Incubators on map
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is not BroodheartIncubator inc || !sys.IsOurs(n)) continue;
            Color tint = inc.IsSiphoned ? BroodheartArt.CauterizeGold : BroodheartArt.AcidHot;
            if (context.Draw(icon, n.Center / 16f, tint, new SpriteFrame(1, 1),
                baseScale * 0.85f, baseScale * 1.1f, Alignment.Center).IsMouseOver)
            {
                text = Words.Text(inc.IsSiphoned ? "Ascension.Broodheart.MapSiphon" : "Ascension.Broodheart.MapIncubator");
            }
        }

        // Draw Broodheart Matriarch or chamber anchor
        Vector2 focus = sys.GetLiveBoss() is { } boss ? boss.Center : sys.Center;
        if (focus == Vector2.Zero) return;
        Color mainTint = sys.GetLiveBoss() != null ? BroodheartArt.SporeHot : BroodheartArt.AcidMid;
        if (context.Draw(icon, focus / 16f, mainTint, new SpriteFrame(1, 1),
            baseScale * 1.2f, baseScale * 1.45f, Alignment.Center).IsMouseOver)
        {
            text = Words.Text(sys.GetLiveBoss() != null ? "Ascension.Broodheart.BossTitle" : "Ascension.Broodheart.Title");
        }
    }
}

/// <summary>
/// Client-only HUD, ambient chamber light tinting, and Cauterize beam flash for Broodheart (Channel 5).
/// Never calls SpriteBatch.Begin/End on the game's batch; draws cleanly inside InterfaceScaleType.UI.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BroodheartHud : ModSystem
{
    private static bool InVisualRange
    {
        get
        {
            if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return false;
            var sys = BroodheartSystem.Instance;
            return sys != null && sys.Active && sys.Center != Vector2.Zero
                && Main.LocalPlayer.DistanceSQ(sys.Center) <= 2200f * 2200f;
        }
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!InVisualRange || !BattleEffects.Options.ShowBattleSky) return;
        var sys = BroodheartSystem.Instance;
        float inf = Math.Clamp(sys.Infection / 100f, 0f, 1f);
        float strength = (0.28f + inf * 0.34f) * (BattleEffects.Reduced ? 0.6f : 1f);
        if (sys.Ending) strength *= Math.Clamp((BroodheartSystem.EndLingerTicks - sys.StageTick) / 90f, 0f, 1f);

        Color hiveTint = Color.Lerp(new Color(118, 56, 128), new Color(168, 44, 96), inf);
        tileColor = Color.Lerp(tileColor, hiveTint, strength * 0.55f);
        backgroundColor = Color.Lerp(backgroundColor, new Color(46, 18, 52), strength * 0.72f);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseText = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (mouseText >= 0)
            layers.Insert(mouseText, new LegacyGameInterfaceLayer("Warhammer40kMod: Broodheart HUD", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        var sys = BroodheartSystem.Instance;
        if (sys == null || !sys.Active || Main.gameMenu || Main.hideUI || Main.playerInventory
            || Main.drawingPlayerChat || Main.mapFullscreen || Main.ingameOptionsWindow)
            return true;

        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.ghost) return true;
        if (ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        if (p.DistanceSQ(sys.Center) > 2500f * 2500f) return true;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw < 420 || sh < 300) return true;

        SpriteBatch sb = Main.spriteBatch;

        // Transient Cauterize beam flash projected safely into UI space (no Begin/End needed!)
        if (sys.LastCauterizeTimer > 0)
            DrawCauterizeBeamUi(sb, sys);

        bool outside = !sys.NearArena(p) && !sys.Ending && sys.Stage != BroodheartStage.BossDefeat;
        bool titleCard = !outside && (sys.Stage == BroodheartStage.BossIntro && sys.StageTick is > 28 and < 220
            || sys.Stage is BroodheartStage.Won or BroodheartStage.Lost);

        string headline = Words.Text(sys.Escalated ? "Ascension.Broodheart.TitleEscalated" : "Ascension.Broodheart.Title");
        string statusText = outside
            ? Words.Text("Ascension.Broodheart.ReturnChamber",
                p.Center.X < sys.Center.X ? ">" : "<",
                (int)MathF.Ceiling(p.Distance(sys.Center) / 16f),
                Math.Max(0, BroodheartSystem.WithdrawalTicks - sys.AwayTicks + 59) / 60)
            : sys.Status(p, 0);

        Color accent = outside || sys.Infection >= 75
            ? BroodheartArt.WarnRed
            : sys.BossExposedTicks > 0
                ? BroodheartArt.AcidHot
                : sys.SiphonNodeIndex >= 0
                    ? BroodheartArt.CauterizeGold
                    : BroodheartArt.SporeHot;

        if (titleCard)
        {
            int cw = Math.Min(430, sw - 48);
            int cx = (sw - cw) / 2;
            int cy = (int)(sh * 0.70f);
            int ch = 76;
            TacticalChrome.ChamferedFrame(sb, new Rectangle(cx, cy, cw, ch), accent);

            string title = sys.Stage == BroodheartStage.BossIntro
                ? Words.Text("Ascension.Broodheart.BossTitle")
                : headline;
            TacticalChrome.FittedText(sb, title, new Vector2(cx + cw * 0.5f, cy + 24f),
                TacticalChrome.GoldText, cw - 28, 24f, 1.02f, 0.54f, 0.5f);
            TacticalChrome.FittedText(sb, statusText, new Vector2(cx + cw * 0.5f, cy + 52f),
                accent, cw - 28, 18f, 0.84f, 0.50f, 0.5f);
            return true;
        }

        // Compact lower-left telemetry frame matching ChapterHud visual grammar
        int w = Math.Clamp(sw / 4, 256, 332);
        int x = 16;
        int h = 84;
        int y = BattleControls.Top(sh);
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, h), accent);

        int innerX = x + 12;
        int innerW = w - 24;

        // Row 1: Headline + Cauterize Readiness Chip
        int chipW = 86;
        TacticalChrome.FittedText(sb, headline, new Vector2(innerX, y + 16f),
            TacticalChrome.GoldText, innerW - chipW - 6, 16f, 0.82f);

        bool cautReady = sys.LocalCauterizeCd <= 0 && sys.Stage is BroodheartStage.Hatchery or BroodheartStage.BossFight;
        string cautLabel = cautReady
            ? Words.Text("Ascension.Broodheart.CauterizeReady")
            : Words.Text("Ascension.Broodheart.CauterizeCd", (sys.LocalCauterizeCd + 59) / 60);
        Color cautCol = cautReady ? BroodheartArt.CauterizeGold : TacticalChrome.SteelMuted;
        TacticalChrome.FittedText(sb, cautLabel, new Vector2(x + w - 12, y + 16f),
            cautCol, chipW, 15f, 0.70f, 0.48f, 1f);

        // Row 2: Live Objective
        TacticalChrome.FittedText(sb, statusText, new Vector2(innerX, y + 36f), accent, innerW, 16f, 0.76f);

        // Row 3: Dual Bars — Left: Hive Infection % | Right: Stage Progress / Expose / Boss Phase
        int halfW = (innerW - 6) / 2;
        int barY = y + 50;
        float infFrac = sys.Infection / 100f;
        Color infColor = sys.Infection >= 75 ? BroodheartArt.WarnRed
            : sys.Infection >= 40 ? BroodheartArt.CauterizeGold
            : BroodheartArt.SporeHot;
        TacticalChrome.GaugeBar(sb, new Rectangle(innerX, barY, halfW, 10), infFrac, infColor);

        float rightFrac = sys.Stage switch
        {
            BroodheartStage.Hatchery => sys.TotalHatcheries > 0 ? sys.PurgedCount / (float)sys.TotalHatcheries : 0f,
            BroodheartStage.BossFight when sys.BossExposedTicks > 0 => sys.BossExposedTicks / 300f,
            BroodheartStage.BossFight when sys.GetLiveBoss() is { lifeMax: > 0 } b => b.life / (float)b.lifeMax,
            BroodheartStage.BossDefeat => 1f - Math.Clamp(sys.StageTick / 150f, 0f, 1f),
            _ => 1f
        };
        Color rightColor = sys.BossExposedTicks > 0 ? BroodheartArt.AcidHot
            : sys.SiphonNodeIndex >= 0 ? BroodheartArt.CauterizeGold
            : BroodheartArt.ChitinLight;
        TacticalChrome.GaugeBar(sb, new Rectangle(innerX + halfW + 6, barY, halfW, 10), rightFrac, rightColor);

        // Compact micro captions under bars
        TacticalChrome.FittedText(sb, Words.Text("Ascension.Broodheart.BarInfection", sys.Infection),
            new Vector2(innerX, y + 69f), TacticalChrome.Parchment, halfW, 13f, 0.64f, 0.46f);
        string rightCaption = sys.Stage == BroodheartStage.Hatchery
            ? Words.Text("Ascension.Broodheart.BarHatchery", sys.PurgedCount, sys.TotalHatcheries)
            : sys.BossExposedTicks > 0
                ? Words.Text("Ascension.Broodheart.BarExposed")
                : Words.Text("Ascension.Broodheart.BarPhase", sys.BossPhase + 1);
        TacticalChrome.FittedText(sb, rightCaption,
            new Vector2(innerX + halfW + 6, y + 69f), TacticalChrome.Parchment, halfW, 13f, 0.64f, 0.46f);

        return true;
    }

    private static void DrawCauterizeBeamUi(SpriteBatch sb, BroodheartSystem sys)
    {
        Texture2D px = TextureAssets.MagicPixel?.Value;
        if (px == null) return;
        float t = sys.LastCauterizeTimer / 22f;
        float flash = BattleEffects.Flash;
        Vector2 a = Vector2.Transform(sys.LastCauterizeFrom - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
        Vector2 b = Vector2.Transform(sys.LastCauterizeTo - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 4f) return;
        float rot = d.ToRotation();
        sb.Draw(px, a, new Rectangle(0, 0, 1, 1), BroodheartArt.CauterizeDark * (t * 0.9f), rot, new Vector2(0f, 0.5f), new Vector2(len, 10f * t + 2f), SpriteEffects.None, 0f);
        sb.Draw(px, a, new Rectangle(0, 0, 1, 1), BroodheartArt.CauterizeGold * (t * flash), rot, new Vector2(0f, 0.5f), new Vector2(len, 6f * t + 2f), SpriteEffects.None, 0f);
        sb.Draw(px, a, new Rectangle(0, 0, 1, 1), BroodheartArt.CauterizeCore * (t * flash), rot, new Vector2(0f, 0.5f), new Vector2(len, 2f), SpriteEffects.None, 0f);
    }
}
