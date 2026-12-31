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
/// Boss-specific map icon for the active Brass Domain encounter (respects map fog, offscreen clip &amp; scale).
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BrassMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var exp = BrassExpedition.Instance;
        if (Main.gameMenu || exp == null || !exp.Active || exp.State.Ending) return;
        NPC boss = exp.Boss;
        Vector2 worldPos = boss?.Center ?? exp.State.Center;
        BastionCartography.DrawDomainMarker(
            ref context,
            ref text,
            BastionDomainIcon.Brass,
            worldPos,
            exp.State.Center,
            BrassExpedition.VisualRadius,
            "Ascension.Brass.Title",
            boss);
    }
}

/// <summary>
/// Thematic Brass Domain HUD &amp; Phase III–IV space-distortion frame:
/// - Never alters input, cursor, or permanent UI state; vanishes cleanly on combat end.
/// - Retains crisp, high-contrast warnings even when ReduceFlashes is true or ShowBattleSky is false.
/// - Zero SpriteBatch.Begin/End calls.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BrassHud : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Brass Domain HUD", DrawHud, InterfaceScaleType.UI));
    }

    private static bool DrawHud()
    {
        var exp = BrassExpedition.Instance;
        if (exp == null || !exp.Active || Main.gameMenu || Main.hideUI || Main.mapFullscreen
            || Main.ingameOptionsWindow || Main.LocalPlayer is not { active: true } lp)
            return true;

        ref readonly var s = ref exp.State;
        if (lp.DistanceSQ(s.Center) > BrassExpedition.VisualRadius * BrassExpedition.VisualRadius)
            return true;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw < 420 || sh < 300) return true;

        var sb = Main.spriteBatch;

        // 1. Phase III–IV Thematic Space Distortion Edge Frame (non-obstructive, no input impact!)
        if (s.Phase is BrassPhase.Phase3SkyEngine or BrassPhase.Phase4FinalStand && !Main.playerInventory)
            DrawDomainDistortionFrame(sb, sw, sh, in s);

        // Hide tactical banner while major panels/inventory/chat are open
        if (Main.playerInventory || Main.drawingPlayerChat || lp.dead || lp.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        bool outside = lp.DistanceSQ(s.Center) > BrassExpedition.ArenaRadius * BrassExpedition.ArenaRadius && !s.Ending;
        int width = Math.Clamp(sw / 3, 276, 368);
        int height = s.Phase == BrassPhase.Phase4FinalStand && !outside ? 92 : 68;
        int x = 18;
        int y = BattleControls.Top(sh);

        Color accent = outside || s.SlagTideTick > 0 || s.SkySwordTick is > 0 and <= 115
            ? BrassPalette.SlagOrange
            : s.GoldenSignTicks > 0 || s.StaggerTicks > 0
                ? BrassPalette.ParryGold
                : s.Phase == BrassPhase.Phase4FinalStand
                    ? BrassPalette.AllyCyan
                    : BrassPalette.BloodBright;

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, width, height), accent);

        int innerX = x + 12;
        int innerW = width - 24;

        // Header line: Title + Phase Numeral
        string phaseTag = s.Phase switch
        {
            BrassPhase.Intro => Words.Text("Ascension.Brass.PhaseIntro"),
            BrassPhase.Phase1Duel => Words.Text("Ascension.Brass.Phase1Tag"),
            BrassPhase.Phase2Shatter => Words.Text("Ascension.Brass.Phase2Tag"),
            BrassPhase.Phase3SkyEngine => Words.Text("Ascension.Brass.Phase3Tag"),
            BrassPhase.Phase4FinalStand => Words.Text("Ascension.Brass.Phase4Tag"),
            BrassPhase.Defeat or BrassPhase.Restoring => Words.Text(s.VictoryOutcome ? "Ascension.Brass.PhaseWinTag" : "Ascension.Brass.PhaseEndTag"),
            _ => ""
        };

        string header = Words.Text("Ascension.Brass.Title") + "  ·  " + phaseTag;
        TacticalChrome.FittedText(sb, header, new Vector2(innerX, y + 16), TacticalChrome.GoldText, innerW - 58, 17, 0.80f);

        // Right-aligned live counter (Phase IV Annihilation countdown OR Clash Focus indicator)
        if (s.Phase == BrassPhase.Phase4FinalStand)
        {
            int sec = Math.Max(0, (s.AnnihilationTicks + 59) / 60);
            Color tCol = sec <= 12 ? BrassPalette.BloodBright : BrassPalette.ParryGold;
            TacticalChrome.FittedText(sb, $"{sec / 60}:{sec % 60:00}", new Vector2(x + width - 12, y + 16),
                tCol, 56, 17, 0.82f, 0.46f, 1f);
        }
        else
        {
            var bp = lp.GetModPlayer<BrassPlayer>();
            string focusTag = bp.ClashFocusTicks > 0
                ? Words.Text("Ascension.Brass.FocusActive")
                : bp.ClashFocusCooldown > 0
                    ? $"{(bp.ClashFocusCooldown + 59) / 60}s"
                    : Words.Text("Ascension.Brass.FocusReady");
            Color fCol = bp.ClashFocusTicks > 0 ? BrassPalette.ParryGold : bp.ClashFocusCooldown > 0 ? TacticalChrome.SteelMuted : BrassPalette.RefugeMint;
            TacticalChrome.FittedText(sb, focusTag, new Vector2(x + width - 12, y + 16), fCol, 64, 15, 0.68f, 0.46f, 1f);
        }

        // Primary tactical tip / warning line (always readable even at low VFX / ShowBattleSky off)
        string tip;
        if (outside)
        {
            string arrow = lp.Center.X < s.Center.X ? ">" : "<";
            int tiles = (int)MathF.Ceiling(lp.Distance(s.Center) / 16f);
            int secLeft = Math.Max(0, (BrassExpedition.WithdrawalLimit - s.AwayTicks + 59) / 60);
            tip = Words.Text("Ascension.Brass.ReturnArena", arrow, tiles, secLeft);
        }
        else if (s.StaggerTicks > 0)
        {
            tip = Words.Text("Ascension.Brass.TipStagger", (s.StaggerTicks + 5) / 6 / 10f);
        }
        else if (s.GoldenSignTicks > 0)
        {
            tip = Words.Text("Ascension.Brass.TipGoldenSign");
        }
        else if (s.SlagTideTick > 0)
        {
            tip = Words.Text("Ascension.Brass.TipSlagTide");
        }
        else if (s.SkySwordTick is > 0 and <= 115)
        {
            tip = Words.Text("Ascension.Brass.TipSkySword");
        }
        else
        {
            tip = exp.Status(lp, 0);
        }

        TacticalChrome.FittedText(sb, tip, new Vector2(innerX, y + 36), accent, innerW, 16, 0.75f);

        // Progress / Mechanics gauges
        if (s.Phase == BrassPhase.Phase4FinalStand && !outside)
        {
            // Bar 1: Annihilation Timer remaining
            float doomRatio = MathHelper.Clamp(s.AnnihilationTicks / (float)Math.Max(1, s.AnnihilationMaxTicks), 0f, 1f);
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, y + 48, innerW, 10), doomRatio,
                doomRatio < 0.3f ? BrassPalette.BloodBright : BrassPalette.SlagOrange);

            // Bar 2: Allied Gunline Broadside Charge
            float gunRatio = MathHelper.Clamp(s.GunlineCharge / 100f, 0f, 1f);
            string gunLabel = s.GunlineDeploy < 0.75f
                ? Words.Text("Ascension.Brass.HudGunlineIncoming")
                : s.GunlineCharge >= 50f
                    ? Words.Text("Ascension.Brass.HudGunlineReady", (int)s.GunlineCharge)
                    : Words.Text("Ascension.Brass.HudGunlineCharge", (int)s.GunlineCharge);
            TacticalChrome.FittedText(sb, gunLabel, new Vector2(innerX, y + 66), BrassPalette.AllyCyan, innerW, 14, 0.66f);
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, y + 76, innerW, 8), gunRatio,
                s.GunlineCharge >= 50f ? BrassPalette.ParryGold : BrassPalette.AllyCyan);
        }
        else
        {
            float barRatio = s.Phase switch
            {
                BrassPhase.Intro => MathHelper.Clamp(s.PhaseTick / (float)BrassExpedition.IntroDuration, 0f, 1f),
                BrassPhase.Phase2Shatter when s.SlagTideTick > 0 => MathHelper.Clamp(s.SlagTideTick / 150f, 0f, 1f),
                BrassPhase.Phase3SkyEngine when s.SkySwordTick is > 0 and <= 115 => MathHelper.Clamp(s.SkySwordTick / 110f, 0f, 1f),
                _ when s.StaggerTicks > 0 => MathHelper.Clamp(s.StaggerTicks / 185f, 0f, 1f),
                _ => 1f
            };
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, y + 50, innerW, 8), barRatio, accent);
        }

        return true;
    }

    private static void DrawDomainDistortionFrame(SpriteBatch sb, int w, int h, in BrassBattleState s)
    {
        float time = (float)(Main.GameUpdateCount % 360000);
        float k = s.Fade * (BattleEffects.Reduced ? 0.35f : 0.72f);
        if (k <= 0.02f) return;

        int arm = Math.Clamp(w / 14, 40, 88);
        int thick = 4;
        float pulse = 0.65f + 0.35f * MathF.Sin(time * 0.09f);
        Color frameCol = (s.Phase == BrassPhase.Phase4FinalStand ? BrassPalette.BloodBright : BrassPalette.BrassMid) * (k * pulse);
        Color trimCol = BrassPalette.Ink * (0.75f * k);

        // 4 mechanical brass-forge viewport corner brackets (purely aesthetic, zero obstruction)
        DrawCorner(sb, 8, 8, 1, 1, arm, thick, trimCol, frameCol);
        DrawCorner(sb, w - 8, 8, -1, 1, arm, thick, trimCol, frameCol);
        DrawCorner(sb, 8, h - 8, 1, -1, arm, thick, trimCol, frameCol);
        DrawCorner(sb, w - 8, h - 8, -1, -1, arm, thick, trimCol, frameCol);

        // Subtle stepped heat-distortion ticks along top & bottom edges in Phase III–IV
        if (!BattleEffects.Reduced)
        {
            int ticks = 8;
            for (int i = 0; i < ticks; i++)
            {
                float frac = (i + 0.5f) / ticks;
                float tx = frac * w + MathF.Sin(time * 0.07f + i * 2.1f) * 14f;
                BrassDraw.RectScreen(sb, tx, 4f, 18f, 2f, BrassPalette.SlagOrange * (0.35f * k), 2f);
                BrassDraw.RectScreen(sb, w - tx, h - 6f, 18f, 2f, BrassPalette.BloodBright * (0.35f * k), 2f);
            }
        }
    }

    private static void DrawCorner(SpriteBatch sb, int x, int y, int dx, int dy, int arm, int thick, Color ink, Color col)
    {
        int hx = dx > 0 ? x : x - arm;
        int hy = dy > 0 ? y : y - thick;
        int vx = dx > 0 ? x : x - thick;
        int vy = dy > 0 ? y : y - arm;

        BrassDraw.RectScreen(sb, hx - 2, hy - 2, arm + 4, thick + 4, ink, 2f);
        BrassDraw.RectScreen(sb, vx - 2, vy - 2, thick + 4, arm + 4, ink, 2f);
        BrassDraw.RectScreen(sb, hx, hy, arm, thick, col, 2f);
        BrassDraw.RectScreen(sb, vx, vy, thick, arm, col, 2f);
    }
}
