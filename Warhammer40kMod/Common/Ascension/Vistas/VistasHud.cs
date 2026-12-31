using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Minimalist landmark discovery toast and non-intrusive direction/progress wayfinder pill.
/// Automatically hides for battles, menus, WarAtlas, and overlapping mod/vanilla panels,
/// and yields cleanly to PlasmaHeatBar and ManualSystem's world-entry welcome banner.
/// Never calls SpriteBatch.Begin or End.
/// </summary>
internal static class VistasHud
{
    internal static bool IsSuppressed(Player player, VistasRuntime rt)
    {
        if (Main.dedServ || Main.gameMenu || Main.hideUI || Main.mapFullscreen
            || Main.playerInventory || Main.drawingPlayerChat || Main.ingameOptionsWindow
            || Main.inFancyUI || Main.editSign || Main.editChest
            || Main.hairWindow || Main.clothesWindow)
            return true;

        if (player == null || !player.active || player.dead || player.ghost)
            return true;

        if (player.talkNPC >= 0 || player.sign >= 0 || player.chest != -1)
            return true;

        if (player.GetModPlayer<WalkerPilot>().Model != Order.None)
            return true;

        if (WarAtlas.Visible)
            return true;

        if (ModContent.GetInstance<ManualSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DebugPanelSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DoctrineUISystem>()?.Open == true) return true;

        if (rt.BattleActive || Conquest.Busy || Crusade.World.Theatre != Front.None
            || ChapterEffects.InRange || TheatreSky.CommanderIndex >= 0)
            return true;

        return false;
    }

    private static bool IsPlasmaBarShowing(Player player)
    {
        var wp = player.GetModPlayer<WarhammerPlayer>();
        bool hot = wp.PlasmaHeat > 0.1f || wp.PlasmaOverheated;
        return hot || player.HeldItem?.type == ModContent.ItemType<PlasmaGun>();
    }

    internal static bool Draw(SpriteBatch sb, VistasRuntime rt)
    {
        Player player = Main.LocalPlayer;
        if (IsSuppressed(player, rt))
            return true;

        // Inside InterfaceScaleType.UI, Main.screenWidth/Height are already UI-scaled.
        int uiW = Math.Max(320, Main.screenWidth);
        int uiH = Math.Max(240, Main.screenHeight);
        if (uiW < 440 || uiH < 300)
            return true;

        bool plasmaVisible = IsPlasmaBarShowing(player);
        bool wide = uiW >= 1140;

        // 1. Minimalist Discovery Toast (takes priority over the compact wayfinder pill)
        if (VistasOptions.ToastEnabled && rt.HasActiveToast)
        {
            float alpha = rt.ToastAlpha;
            if (alpha > 0.02f)
                DrawDiscoveryToast(sb, rt, player, uiW, wide, plasmaVisible, alpha);
            return true;
        }

        // 2. Minimalist Direction & Progress Pill (yields during welcome banner & narrow plasma overlap)
        if (rt.WorldEnterGraceTicks > 0 || rt.WayfinderAlpha <= 0.02f || !rt.Wayfinder.HasData)
            return true;

        if (!wide && plasmaVisible)
            return true;

        DrawWayfinderPill(sb, rt, player, uiW, wide, rt.WayfinderAlpha);
        return true;
    }

    private static void DrawDiscoveryToast(
        SpriteBatch sb,
        VistasRuntime rt,
        Player player,
        int uiW,
        bool wide,
        bool plasmaVisible,
        float alpha)
    {
        int site = rt.ToastSite;
        if ((uint)site >= Conquest.Sites) return;

        ref readonly VistasTheme t = ref VistasPalette.Get(site);
        bool low = VistasOptions.LowEffects;

        int w = TacticalChrome.Snap2(wide ? 292 : Math.Min(256, uiW - 40));
        int h = 46;
        int x = TacticalChrome.Snap2((uiW - w) / 2);
        int baseY = wide ? 20 : (plasmaVisible ? 128 : 82);
        int slide = low ? 0 : TacticalChrome.Snap2((1f - alpha) * 8f);
        int y = TacticalChrome.Snap2(baseY - slide);

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, h), t.Accent, alpha);

        // Left landmark architectural emblem (24x24)
        Rectangle iconRect = new(x + 10, y + 11, 24, 24);
        VistasCrests.DrawSiteIcon(sb, iconRect, site, alpha);

        // Compute live seal counts for this landmark
        int[] factions = rt.SiteFactions[site];
        int cleared = 0;
        for (int i = 0; i < factions.Length; i++)
            if (Conquest.Rank(player, factions[i]) >= 3) cleared++;

        int textX = x + 42;
        int textW = w - 52;

        string kicker = Words.Text(rt.ToastIsFirst ? "Ascension.Vistas.Discovered" : "Ascension.Vistas.Arrived");
        string siteName = Words.Text("Ascension.Vistas.Site" + site);
        string titleLine = $"{kicker} · {siteName}";

        TacticalChrome.FittedText(
            sb,
            titleLine,
            new Vector2(textX, y + 15),
            Color.Lerp(TacticalChrome.GoldText, t.Accent, 0.25f) * alpha,
            textW,
            16f,
            0.78f,
            0.48f,
            0f);

        string sealsText = Words.Text("Ascension.Vistas.Seals", cleared, factions.Length);
        string tagline = Words.Text("Ascension.Vistas.SiteTag" + site);
        string subLine = $"{sealsText} · {tagline}";

        TacticalChrome.FittedText(
            sb,
            subLine,
            new Vector2(textX, y + 32),
            TacticalChrome.Parchment * (0.90f * alpha),
            textW,
            14f,
            0.66f,
            0.46f,
            0f);
    }

    private static void DrawWayfinderPill(
        SpriteBatch sb,
        VistasRuntime rt,
        Player player,
        int uiW,
        bool wide,
        float alpha)
    {
        ref readonly VistasWayfinderSnapshot wf = ref rt.Wayfinder;
        if ((uint)wf.Site >= Conquest.Sites) return;

        ref readonly VistasTheme t = ref VistasPalette.Get(wf.Site);
        Color accent = wf.AtPost && (uint)wf.ActivePostFaction < Conquest.Factions
            ? Conquest.Tint(wf.ActivePostFaction)
            : wf.AllSiteCleared ? TacticalChrome.GoldBright : t.Accent;

        int w = TacticalChrome.Snap2(wide ? 266 : Math.Min(236, uiW - 44));
        int h = 26;
        int x = TacticalChrome.Snap2((uiW - w) / 2);
        int y = wide ? 14 : 78;

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, w, h), accent, alpha * 0.92f);

        // Left slot: directional pixel arrow toward target, or compact site icon when standing at destination
        int leftSlotX = x + 10;
        int centerY = y + h / 2;
        bool showArrow = !wf.AtPost && !(wf.InsideLandmark && wf.AllSiteCleared) && wf.TargetPos != Vector2.Zero;
        if (showArrow)
        {
            Vector2 delta = wf.TargetPos - player.Center;
            VistasCrests.DrawDirectionArrow(sb, leftSlotX + 5, centerY, delta, accent * alpha);
        }
        else
        {
            VistasCrests.DrawSiteIcon(sb, new Rectangle(leftSlotX - 1, y + 6, 14, 14), wf.Site, alpha);
        }

        // Right slot: compact seal progress ratio (e.g. "2/6") + mini progress bar beneath
        string progressText = $"{wf.ClearedInSite}/{wf.TotalInSite}";
        int progW = 36;
        int progRightX = x + w - 10;

        TacticalChrome.FittedText(
            sb,
            progressText,
            new Vector2(progRightX, y + 10),
            (wf.AllSiteCleared ? TacticalChrome.ReadyMint : TacticalChrome.GoldText) * alpha,
            progW,
            12f,
            0.64f,
            0.46f,
            1f);

        float ratio = wf.TotalInSite > 0 ? wf.ClearedInSite / (float)wf.TotalInSite : 0f;
        int barW = 30;
        int barX = TacticalChrome.Snap2(progRightX - barW);
        int barY = y + 18;
        TacticalChrome.Px(sb, barX, barY, barW, 4, TacticalChrome.Ink * (0.9f * alpha));
        int fillW = ratio <= 0.01f ? 0 : Math.Max(2, TacticalChrome.Snap2((barW - 2) * ratio));
        if (fillW > 0)
            TacticalChrome.Px(sb, barX + 1, barY + 1, Math.Min(fillW, barW - 2), 2, accent * alpha);

        // Middle slot: single concise label (never wraps, auto-fits cleanly)
        int labelX = x + 28;
        int labelW = Math.Max(40, barX - labelX - 8);
        string label = BuildWayfinderLabel(player, in wf);

        TacticalChrome.FittedText(
            sb,
            label,
            new Vector2(labelX, centerY),
            TacticalChrome.Parchment * alpha,
            labelW,
            14f,
            0.68f,
            0.46f,
            0f);
    }

    private static string BuildWayfinderLabel(Player player, in VistasWayfinderSnapshot wf)
    {
        string siteName = Words.Text("Ascension.Vistas.Site" + wf.Site);

        if (wf.InsideLandmark)
        {
            if (wf.AtPost && (uint)wf.ActivePostFaction < Conquest.Factions)
            {
                string fName = Conquest.Faction(wf.ActivePostFaction);
                return $"{fName} · {Words.Text("Ascension.Vistas.AtPost")}";
            }

            if (wf.AllSiteCleared)
                return $"{siteName} · {Words.Text("Ascension.Vistas.SiteCleared")}";

            if ((uint)wf.TargetFaction < Conquest.Factions && wf.TargetPos != Vector2.Zero)
            {
                int tiles = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(player.Center, wf.TargetPos) / 16f));
                string fName = Conquest.Faction(wf.TargetFaction);
                return $"{fName} · {Words.Text("Ascension.Vistas.Distance", tiles)}";
            }

            return siteName;
        }

        if (wf.TargetPos != Vector2.Zero)
        {
            int tiles = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(player.Center, wf.TargetPos) / 16f));
            return $"{siteName} · {Words.Text("Ascension.Vistas.Distance", tiles)}";
        }

        return siteName;
    }
}
