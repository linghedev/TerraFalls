using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Doctrines;

public readonly record struct LegionStateSnapshot(
    LegionId SelectedLegion,
    bool HasPowerArmor,
    bool IsTerminator,
    int CooldownTicks,
    int ActiveTicks,
    int UnlockedCount,
    int SelectedRank,
    int SelectedXp,
    bool DebugUnlockAll);

/// <summary>
/// Internal and integration-facing API for DebugPanel, WarhammerCommand, and automated tests.
/// All mutating helpers are strictly restricted to SinglePlayer.
/// </summary>
public static class LegionDebugApi
{
    public static bool UnlockAll(Player player, bool enable = true)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || player == null || !player.active)
            return false;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        dp.DebugUnlockAll = enable;
        if (player.whoAmI == Main.myPlayer)
        {
            Main.NewText(
                enable
                    ? DoctrineText.Get("Msg.DebugUnlockOn")
                    : DoctrineText.Get("Msg.DebugUnlockOff"),
                enable ? Color.LightGreen : Color.Gold);
        }
        return true;
    }

    public static bool ResetCooldown(Player player)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || player == null || !player.active)
            return false;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        if (!dp.DebugUnlockAll && dp.CooldownTicks > 0)
        {
            Chapters.ChapterWorld.World.MakePractice(player);
            player.GetModPlayer<Oaths.OathPlayer>().RecordDebugAssist(dp.CooldownTicks + 120);
        }
        dp.CooldownTicks = 0;
        return true;
    }

    public static bool SetLegion(Player player, LegionId id, bool forceUnlock = false)
    {
        if (player == null || !player.active || (uint)id >= LegionCatalog.Count)
            return false;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        // Never mutate persistent UnlockedMask from debug commands; locked legions require
        // permanent progression or non-persistent single-player trial mode (DebugUnlockAll).
        if (!dp.IsUnlocked(id))
            return false;
        dp.RequestSelectLegion(id);
        return true;
    }

    public static bool SetRank(Player player, LegionId id, int rank)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || player == null || !player.active || (uint)id >= LegionCatalog.Count)
            return false;
        return player.GetModPlayer<DoctrinePlayer>().SetDebugRankSinglePlayer(id, rank);
    }

    internal static bool TestCast(Player player, LegionId preview)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || player == null || !player.active
            || player.dead || player.ghost || (uint)preview >= LegionCatalog.Count)
            return false;

        var dp = player.GetModPlayer<DoctrinePlayer>();
        if (!dp.DebugUnlockAll && !UnlockAll(player))
            return false;
        dp.RequestSelectLegion(preview);
        if (dp.SelectedLegion != preview)
            return false;
        ResetCooldown(player);
        return dp.RequestCastArt(player.Center + Vector2.UnitX * player.direction * 260f);
    }

    public static bool TryCastActiveArt(Player player, Vector2? aimWorld = null)
    {
        if (player == null || !player.active)
            return false;
        return player.GetModPlayer<DoctrinePlayer>().RequestCastArt(aimWorld);
    }

    public static void ToggleUi() => ModContent.GetInstance<DoctrineUISystem>()?.Toggle();
    public static void OpenUi() => ModContent.GetInstance<DoctrineUISystem>()?.OpenCodex();
    public static void CloseUi() => ModContent.GetInstance<DoctrineUISystem>()?.Close();
    public static bool IsUiOpen => ModContent.GetInstance<DoctrineUISystem>()?.Open == true;

    public static LegionStateSnapshot GetSnapshot(Player player)
    {
        if (player == null || !player.active)
            return default;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        return new LegionStateSnapshot(
            dp.SelectedLegion,
            dp.HasPowerArmor,
            dp.IsTerminator,
            dp.CooldownTicks,
            dp.ActiveTicks,
            dp.CountUnlocked(),
            dp.GetRank(dp.SelectedLegion),
            dp.GetXp(dp.SelectedLegion),
            dp.DebugUnlockAll);
    }
}

public sealed class LegionCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "legion";
    public override string Usage => "/legion <ui|status|list|set <id/name>|unlock|cd|rank <1-3>|cast>";
    public override string Description => DoctrineText.Get("UI.Title");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        Player player = caller.Player;
        if (player == null || !player.active) return;

        string sub = args.Length == 0 ? "ui" : args[0].ToLowerInvariant();
        var dp = player.GetModPlayer<DoctrinePlayer>();

        if (sub == "ui")
        {
            if (Main.netMode != NetmodeID.Server && !player.dead)
                LegionDebugApi.ToggleUi();
            return;
        }

        if (sub == "status")
        {
            var snap = LegionDebugApi.GetSnapshot(player);
            string suit = snap.IsTerminator ? "Terminator" : snap.HasPowerArmor ? "Astartes" : "None";
            string mode = snap.DebugUnlockAll ? DoctrineText.Get("UI.Trial") : DoctrineText.Get("UI.Title");
            caller.Reply(DoctrineText.Get("Msg.Status", mode, DoctrineText.LegionName(snap.SelectedLegion),
                DoctrineText.ArtName(snap.SelectedLegion), snap.SelectedRank, snap.SelectedXp, snap.UnlockedCount,
                DoctrineText.Get("UI.Suit" + suit), snap.CooldownTicks / 60f), Color.Gold);
            return;
        }

        if (sub == "list")
        {
            for (int i = 0; i < LegionCatalog.Count; i++)
            {
                var p = LegionCatalog.All[i];
                string mark = dp.IsUnlocked(p.Id) ? "+" : "-";
                caller.Reply($"[{i:00}] ({mark}) {p.Key} - {DoctrineText.LegionName(p.Id)} / {DoctrineText.ArtName(p.Id)}",
                    dp.SelectedLegion == p.Id ? Color.LightGreen : Color.LightSteelBlue);
            }
            return;
        }

        // Everything below mutates state and is strictly SinglePlayer-only.
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply(DoctrineText.Get("Msg.SingleOnly"), Color.Orange);
            return;
        }

        switch (sub)
        {
            case "unlock":
                LegionDebugApi.UnlockAll(player, !dp.DebugUnlockAll);
                break;

            case "cd":
                LegionDebugApi.ResetCooldown(player);
                caller.Reply(DoctrineText.Get("Msg.DebugResetCd"), Color.LightGreen);
                break;

            case "set":
                if (args.Length < 2 || !LegionCatalog.TryParse(args[1], out LegionId targetId))
                {
                    caller.Reply(Usage, Color.Orange);
                    return;
                }
                if (!LegionDebugApi.SetLegion(player, targetId, forceUnlock: false))
                    caller.Reply(DoctrineText.Get("Msg.Locked", DoctrineText.LegionName(targetId)), Color.Orange);
                break;

            case "rank":
                int rank = args.Length >= 2 && int.TryParse(args[1], out int parsed) ? Math.Clamp(parsed, 1, 3) : 3;
                LegionDebugApi.SetRank(player, dp.SelectedLegion, rank);
                break;

            case "cast":
                LegionDebugApi.TestCast(player, dp.SelectedLegion);
                break;

            default:
                caller.Reply(Usage, Color.Orange);
                break;
        }
    }
}
