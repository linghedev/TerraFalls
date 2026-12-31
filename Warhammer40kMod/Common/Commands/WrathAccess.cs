using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Commands;

/// <summary>
/// Single-player Emperor's Wrath quick experience launcher, safe loadout issuer,
/// and non-mutating Legion debug bridge.
/// Never overwrites equipped gear or occupied inventory slots, refuses multiplayer,
/// and never modifies world campaign records, permanent unlocks, mastery XP, or settings.
/// </summary>
internal static class WrathAccess
{
    internal const int TargetBoltRounds = 500;
    private const int MainInventorySlots = 50;
    private const int AmmoSlotStart = 54;
    private const int AmmoSlotEnd = 58;

    private static readonly string[] ArmorSet =
    [
        "AstartesHelmet",
        "AstartesBreastplate",
        "AstartesGreaves"
    ];

    private static readonly string[] GearPack =
    [
        "Chainsword",
        "Bolter",
        "ThunderHammer",
        "DreadnoughtCore",
        "KnightCore",
        "DropFlare",
        "AirstrikePod",
        "OrbitalTargeter"
    ];

    internal static bool IsChinese =>
        GameCulture.FromCultureName(GameCulture.CultureName.Chinese).IsActive;

    /// <summary>
    /// Reads a localized string from Mods.Warhammer40kMod.*, falling back cleanly
    /// to bilingual text if a key is not yet loaded.
    /// </summary>
    internal static string Local(string key, string fallbackZh, string fallbackEn, params object[] args)
    {
        string fullKey = Words.Root + key;
        if (Language.Exists(fullKey))
            return Language.GetTextValue(fullKey, args);
        string template = IsChinese ? fallbackZh : fallbackEn;
        return args.Length == 0 ? template : string.Format(template, args);
    }

    internal static bool CanUse(Player player) =>
        Main.netMode == NetmodeID.SinglePlayer &&
        !Main.gameMenu &&
        player != null &&
        player.active &&
        player.whoAmI == Main.myPlayer &&
        !player.dead &&
        !player.ghost;

    private static bool TryResolveItemType(string internalName, out int type)
    {
        if (ModContent.TryFind<ModItem>("Warhammer40kMod/" + internalName, out var modItem))
        {
            type = modItem.Type;
            return true;
        }
        type = ItemID.None;
        return false;
    }

    private static bool PlayerOwnsItem(Player player, int itemType)
    {
        for (int i = 0; i < 3; i++)
        {
            if (!player.armor[i].IsAir && player.armor[i].type == itemType)
                return true;
        }
        for (int i = 0; i < AmmoSlotEnd; i++)
        {
            if (!player.inventory[i].IsAir && player.inventory[i].type == itemType)
                return true;
        }
        return !Main.mouseItem.IsAir && Main.mouseItem.type == itemType;
    }

    private static int CountOwnedItem(Player player, int itemType)
    {
        int total = 0;
        for (int i = 0; i < AmmoSlotEnd; i++)
        {
            if (!player.inventory[i].IsAir && player.inventory[i].type == itemType)
                total += player.inventory[i].stack;
        }
        if (!Main.mouseItem.IsAir && Main.mouseItem.type == itemType)
            total += Main.mouseItem.stack;
        return total;
    }

    private static int CountEmptyMainSlots(Player player)
    {
        int free = 0;
        for (int i = 0; i < MainInventorySlots; i++)
        {
            if (player.inventory[i].IsAir)
                free++;
        }
        return free;
    }

    private static int GetAmmoCapacityWithoutMainSlots(Player player, int ammoType, int maxStack)
    {
        int capacity = 0;
        for (int i = AmmoSlotStart; i < AmmoSlotEnd; i++)
        {
            Item slot = player.inventory[i];
            if (slot.IsAir) capacity += maxStack;
            else if (slot.type == ammoType && slot.stack < slot.maxStack)
                capacity += slot.maxStack - slot.stack;
        }
        for (int i = 0; i < MainInventorySlots; i++)
        {
            Item slot = player.inventory[i];
            if (!slot.IsAir && slot.type == ammoType && slot.stack < slot.maxStack)
                capacity += slot.maxStack - slot.stack;
        }
        return capacity;
    }

    private static bool PlaceInEmptyMainSlot(Player player, int itemType, int stack)
    {
        for (int i = 0; i < MainInventorySlots; i++)
        {
            if (!player.inventory[i].IsAir) continue;
            player.inventory[i].SetDefaults(itemType);
            player.inventory[i].stack = Math.Clamp(stack, 1, player.inventory[i].maxStack);
            return true;
        }
        return false;
    }

    private static int TopUpAmmo(Player player, int ammoType, int amount, int maxStack)
    {
        int remaining = amount;

        // 1. Top up existing BoltRound stacks in ammo slots first, then main inventory.
        for (int i = AmmoSlotStart; i < AmmoSlotEnd && remaining > 0; i++)
        {
            Item slot = player.inventory[i];
            if (slot.IsAir || slot.type != ammoType || slot.stack >= slot.maxStack) continue;
            int add = Math.Min(remaining, slot.maxStack - slot.stack);
            slot.stack += add;
            remaining -= add;
        }
        for (int i = 0; i < MainInventorySlots && remaining > 0; i++)
        {
            Item slot = player.inventory[i];
            if (slot.IsAir || slot.type != ammoType || slot.stack >= slot.maxStack) continue;
            int add = Math.Min(remaining, slot.maxStack - slot.stack);
            slot.stack += add;
            remaining -= add;
        }

        // 2. Use empty ammo slots before touching main inventory.
        for (int i = AmmoSlotStart; i < AmmoSlotEnd && remaining > 0; i++)
        {
            if (!player.inventory[i].IsAir) continue;
            player.inventory[i].SetDefaults(ammoType);
            int add = Math.Min(remaining, Math.Max(1, player.inventory[i].maxStack));
            player.inventory[i].stack = add;
            remaining -= add;
        }

        // 3. Fallback to empty main inventory slots only if ammo slots were full.
        while (remaining > 0)
        {
            int chunk = Math.Min(remaining, maxStack);
            if (!PlaceInEmptyMainSlot(player, ammoType, chunk))
                break;
            remaining -= chunk;
        }

        return amount - remaining;
    }

    /// <summary>
    /// Safely issues the full Emperor's Wrath preview kit for a single-player character.
    /// Guarantees zero overwrite of equipped armor or occupied slots, atomic space check with
    /// explicit slot shortfall notice, and concise usage instructions.
    /// </summary>
    internal static bool IssueLoadout(Player player)
    {
        if (!CanUse(player))
        {
            if (player != null)
                Words.Tell(player, "DebugPanel.Single", Color.Orange);
            return false;
        }

        int[] armorTypes = new int[ArmorSet.Length];
        for (int i = 0; i < ArmorSet.Length; i++)
        {
            if (!TryResolveItemType(ArmorSet[i], out armorTypes[i]))
                return false;
        }

        bool armorSlotsEmpty = player.armor[0].IsAir && player.armor[1].IsAir && player.armor[2].IsAir;
        bool ownsAnyArmorPiece =
            PlayerOwnsItem(player, armorTypes[0]) ||
            PlayerOwnsItem(player, armorTypes[1]) ||
            PlayerOwnsItem(player, armorTypes[2]);

        bool autoEquipArmor = armorSlotsEmpty && !ownsAnyArmorPiece;

        var missingBagItems = new List<int>();
        foreach (string id in GearPack)
        {
            if (TryResolveItemType(id, out int type) && !PlayerOwnsItem(player, type))
                missingBagItems.Add(type);
        }

        int missingArmorToBag = 0;
        if (!autoEquipArmor)
        {
            foreach (int armorType in armorTypes)
            {
                if (!PlayerOwnsItem(player, armorType))
                {
                    missingBagItems.Add(armorType);
                    missingArmorToBag++;
                }
            }
        }

        int boltType = ItemID.None;
        int boltDeficit = 0;
        int boltMaxStack = 9999;
        if (TryResolveItemType("BoltRound", out boltType))
        {
            int ownedBolts = CountOwnedItem(player, boltType);
            boltDeficit = Math.Max(0, TargetBoltRounds - ownedBolts);
            var probe = new Item();
            probe.SetDefaults(boltType);
            boltMaxStack = Math.Max(1, probe.maxStack);
        }

        int freeMain = CountEmptyMainSlots(player);
        int extraAmmoMainSlots = 0;
        if (boltDeficit > 0)
        {
            int nonMainCap = GetAmmoCapacityWithoutMainSlots(player, boltType, boltMaxStack);
            int overflow = Math.Max(0, boltDeficit - nonMainCap);
            if (overflow > 0)
                extraAmmoMainSlots = (overflow + boltMaxStack - 1) / boltMaxStack;
        }

        int neededMain = missingBagItems.Count + extraAmmoMainSlots;
        if (freeMain < neededMain)
        {
            int shortBy = neededMain - freeMain;
            Main.NewText(
                Local(
                    "DebugPanel.WrathNoSpace",
                    "[帝皇之怒] 背包空位不足：需要 {0} 格空位，当前仅剩 {1} 格（还差 {2} 格）。未发放物品，也未覆盖现有装备；清出空位后再用 /wh40k wrath 或 O 面板启动。",
                    "[Emperor's Wrath] Not enough bag space: need {0} free slots, only {1} available ({2} more needed). No items issued and no existing gear touched; free slots and retry /wh40k wrath or the O panel.",
                    neededMain, freeMain, shortBy),
                Color.Orange);
            return false;
        }

        int issuedGear = 0;
        if (autoEquipArmor)
        {
            for (int i = 0; i < 3; i++)
            {
                if (player.armor[i].IsAir)
                {
                    player.armor[i].SetDefaults(armorTypes[i]);
                    player.armor[i].stack = 1;
                    issuedGear++;
                }
            }
        }

        foreach (int itemType in missingBagItems)
        {
            if (PlaceInEmptyMainSlot(player, itemType, 1))
                issuedGear++;
        }

        int issuedBolts = boltDeficit > 0 ? TopUpAmmo(player, boltType, boltDeficit, boltMaxStack) : 0;

        Recipe.FindRecipes();
        SoundEngine.PlaySound(SoundID.Grab with { Volume = 0.7f });

        if (issuedGear == 0 && issuedBolts == 0)
        {
            Main.NewText(
                Local(
                    "DebugPanel.WrathAlreadyReady",
                    "[帝皇之怒] 体验装备已齐备（未重复发放，也未改动现有装备与世界战绩）。",
                    "[Emperor's Wrath] Experience loadout is already complete (no duplicates added; existing gear and world records untouched)."),
                new Color(244, 214, 132));
        }
        else if (autoEquipArmor)
        {
            Main.NewText(
                Local(
                    "DebugPanel.WrathIssuedEquipped",
                    "[帝皇之怒] 已安全发放 {0} 件核心装备与 {1} 发爆弹，并已将动力甲穿入空闲护甲栏（未改变世界战绩或永久设置）。",
                    "[Emperor's Wrath] Safely issued {0} core items and {1} bolt rounds; Power Armor equipped into your empty armor slots (world records and permanent settings untouched).",
                    issuedGear, issuedBolts),
                new Color(244, 214, 132));
        }
        else if (missingArmorToBag > 0)
        {
            Main.NewText(
                Local(
                    "DebugPanel.WrathIssuedBagArmor",
                    "[帝皇之怒] 已安全发放 {0} 件核心装备与 {1} 发爆弹。已保留你当前穿戴的护甲，动力甲已放入空背包格（穿齐三件启用喷射背包与军团战技）。",
                    "[Emperor's Wrath] Safely issued {0} core items and {1} bolt rounds. Your equipped armor was kept untouched; Power Armor pieces were placed into empty bag slots (equip all 3 for jump jets and Legion arts).",
                    issuedGear, issuedBolts),
                new Color(244, 214, 132));
        }
        else
        {
            Main.NewText(
                Local(
                    "DebugPanel.WrathIssued",
                    "[帝皇之怒] 已安全补齐 {0} 件装备与 {1} 发爆弹（未覆盖现有装备，未改变世界战绩或永久设置）。",
                    "[Emperor's Wrath] Safely topped up {0} items and {1} bolt rounds (no gear overwritten; world records and permanent settings untouched).",
                    issuedGear, issuedBolts),
                new Color(244, 214, 132));
        }

        PrintUsageGuide(player);
        return true;
    }

    internal static void PrintUsageGuide(Player player)
    {
        if (!CanUse(player)) return;
        string ejectKey = WalkerPilot.ExitBinding;
        string artKey = DoctrineSystem.ArtKeyLabel;
        string codexKey = DoctrineSystem.CodexKeyLabel;

        Main.NewText(
            Local(
                "DebugPanel.WrathGuideArmor",
                "  · 动力甲与武装：穿齐阿斯塔特三件套后空中再跳喷射、双击左右冲刺、空中下+跳俯冲；链锯剑三连/右键蓄热锯切，爆弹枪右键三连克拉肯弹，雷霆战锤蓄力震地/右键跃击。",
                "  · Armor & Arms: equip full Astartes armor to jump-jet, double-tap Left/Right to dash, Down+Jump midair to dive-slam; Chainsword 3-hit/RMB saw, Bolter RMB 3-round Kraken burst, Thunder Hammer charge/RMB leap-slam."),
            new Color(224, 218, 202));
        Main.NewText(
            Local(
                "DebugPanel.WrathGuideLegions",
                "  · 军团战技：穿齐动力甲或终结者套（机甲外且非靶场）按 {0} 释放战技、按 {1} 打开军团典籍；单人可在帝怒页或 /wh40k legion trial 临时试用全部 24 支军团。",
                "  · Legion Arts: in full Power or Terminator Armor (outside Walkers/drills), press {0} to cast and {1} for the Codex; solo players can use the Wrath tab or /wh40k legion trial to preview all 24 Legions.",
                artKey, codexKey),
            new Color(224, 218, 202));
        Main.NewText(
            Local(
                "DebugPanel.WrathGuideSupport",
                "  · 机甲与支援：在开阔地表部署无畏（地面/空中右键震地）或骑士（右键六联锁敌齐射），按 {0} 或坐骑键离舱；轨道打击需 8 秒内二次确认并撤出红线。",
                "  · Walkers & Support: deploy Dreadnought (ground/midair RMB slam) or Knight (RMB 6-pod lock-on salvo) on open surface, exit via {0} or Quick Mount; confirm Orbital Strike within 8s and clear the red lines.",
                ejectKey),
            new Color(224, 218, 202));
        Main.NewText(
            Local(
                "DebugPanel.WrathGuidePanel",
                "  · 面板入口：按 O 或输入 /wh40k ui wrath 打开帝皇之怒页，可切换军团、开启/结束军团试用、重置冷却或发起不计战绩的演练。",
                "  · Panel: press O or run /wh40k ui wrath for the Wrath tab to switch Legions, start/end Legion Trial, reset cooldowns, or run practice battles without affecting records."),
            new Color(172, 188, 208));
    }

    internal static void ResetPracticeCooldowns(Player player)
    {
        if (!CanUse(player)) return;
        Chapters.ChapterWorld.World.MakePractice(player);
        var pilot = player.GetModPlayer<WalkerPilot>();
        pilot.RadioDelay = 0;
        pilot.Refit = 0;
        pilot.MarkTime = 0;
        ProvingGround.Vent(player);
        LegionDebugApi.ResetCooldown(player);
        Main.NewText(
            Local(
                "DebugPanel.WrathCooled",
                "[帝皇之怒] 已重置机甲整备、支援冷却、军团战技冷却与等离子热量（未改变世界战绩或永久设置）。",
                "[Emperor's Wrath] Walker refit, radio cooldown, Legion art cooldown, and plasma heat reset (world records and permanent settings untouched)."),
            new Color(146, 224, 168));
    }

    // --- Wired Legion Debug Bridge (strictly SinglePlayer, zero persistent record/unlock mutation) ---

    internal static bool IsLegionTrialActive(Player player) =>
        CanUse(player) && LegionDebugApi.GetSnapshot(player).DebugUnlockAll;

    internal static string LegionCodexButtonLabel() =>
        Local("DebugPanel.WrathLegionCodex", "军团典籍 [{0}]", "Legion Codex [{0}]", DoctrineSystem.CodexKeyLabel);

    internal static string LegionCycleButtonLabel(Player player)
    {
        LegionId id = CanUse(player) ? LegionDebugApi.GetSnapshot(player).SelectedLegion : LegionId.Ultramarines;
        return Local("DebugPanel.WrathLegionCycle", "切换：{0}", "Next: {0}", DoctrineText.LegionName(id));
    }

    internal static void OpenLegionCodex(Player player)
    {
        if (!CanUse(player)) return;
        LegionDebugApi.OpenUi();
    }

    internal static bool CycleLegion(Player player)
    {
        if (!CanUse(player)) return false;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        int start = (int)LegionDebugApi.GetSnapshot(player).SelectedLegion;

        for (int step = 1; step <= LegionCatalog.Count; step++)
        {
            var candidate = (LegionId)((start + step) % LegionCatalog.Count);
            if (!dp.IsUnlocked(candidate))
                continue;
            // Never pass forceUnlock: true so UnlockedMask is never mutated.
            return LegionDebugApi.SetLegion(player, candidate, forceUnlock: false);
        }
        return false;
    }

    internal static void StartLegionTrial(Player player)
    {
        if (!CanUse(player)) return;
        var snap = LegionDebugApi.GetSnapshot(player);

        if (snap.DebugUnlockAll)
        {
            LegionDebugApi.ResetCooldown(player);
            Main.NewText(
                Local(
                    "DebugPanel.WrathLegionTrialAlready",
                    "[帝皇之怒] 单人军团试用已在开启中（已重置战技冷却）；可在帝怒页点击「结束军团试用」或输入 /wh40k legion end 随时恢复。",
                    "[Emperor's Wrath] Solo Legion Trial is already active (cooldown reset); click 'End Legion Trial' in the Wrath tab or run /wh40k legion end to restore."),
                new Color(146, 224, 168));
            return;
        }

        LegionDebugApi.UnlockAll(player, true);
        LegionDebugApi.ResetCooldown(player);
        Main.NewText(
            Local(
                "DebugPanel.WrathLegionTrialStarted",
                "[帝皇之怒] 已开启单人军团试用：可临时切换体验全部 24 支军团（按 {0} 选军团、按 {1} 放战技，穿齐动力甲生效）；结束试用或退出时自动恢复，不影响战绩与永久解锁。",
                "[Emperor's Wrath] Solo Legion Trial active: temporarily try all 24 Legions ({0} for Codex, {1} to cast in full Power Armor); ending trial or exiting restores normal unlocks without changing records.",
                DoctrineSystem.CodexKeyLabel,
                DoctrineSystem.ArtKeyLabel),
            new Color(244, 214, 132));
    }

    internal static void EndLegionTrial(Player player)
    {
        if (!CanUse(player)) return;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        var snap = LegionDebugApi.GetSnapshot(player);

        if (snap.DebugUnlockAll)
            LegionDebugApi.UnlockAll(player, false);

        LegionId? restoredTo = dp.SelectedLegion != snap.SelectedLegion ? dp.SelectedLegion : null;

        if (restoredTo.HasValue)
        {
            Main.NewText(
                Local(
                    "DebugPanel.WrathLegionTrialEndedRestored",
                    "[帝皇之怒] 已结束军团试用并切回「{0}」，恢复正常进度解锁（未修改任何世界战绩或永久解锁）。",
                    "[Emperor's Wrath] Legion Trial ended and restored to {0}; normal progression unlocks restored (world records and permanent unlocks untouched).",
                    DoctrineText.LegionName(restoredTo.Value)),
                new Color(244, 214, 132));
        }
        else
        {
            Main.NewText(
                Local(
                    "DebugPanel.WrathLegionTrialEnded",
                    "[帝皇之怒] 已结束军团试用，恢复正常进度解锁（未修改任何世界战绩或永久解锁）。",
                    "[Emperor's Wrath] Legion Trial ended; normal progression unlocks restored (world records and permanent unlocks untouched)."),
                new Color(244, 214, 132));
        }
    }

    internal static void EndLegionTrialQuiet(Player player)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || player == null || !player.active)
            return;
        var dp = player.GetModPlayer<DoctrinePlayer>();
        dp.DebugUnlockAll = false;
    }

    internal static void ToggleLegionTrial(Player player)
    {
        if (!CanUse(player)) return;
        if (IsLegionTrialActive(player)) EndLegionTrial(player);
        else StartLegionTrial(player);
    }

    private static bool TryResolveLegion(string raw, out LegionId id)
    {
        if (LegionCatalog.TryParse(raw, out id))
            return true;
        if (string.IsNullOrWhiteSpace(raw))
            return false;
        string trimmed = raw.Trim();
        for (int i = 0; i < LegionCatalog.Count; i++)
        {
            var candidate = (LegionId)i;
            string localName = DoctrineText.LegionName(candidate);
            if (localName.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
                localName.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                id = candidate;
                return true;
            }
        }
        return false;
    }

    private static void SwitchLegionSafe(Player player, LegionId targetId)
    {
        var dp = player.GetModPlayer<DoctrinePlayer>();
        if (!dp.IsUnlocked(targetId))
        {
            Main.NewText(
                Local(
                    "DebugPanel.WrathLegionNeedTrial",
                    "[帝皇之怒] 「{0}」尚未在当前进度解锁。可在 O 面板帝怒页点击「开启军团试用」或输入 /wh40k legion trial 进行单人临时试用（不影响战绩）。",
                    "[Emperor's Wrath] {0} is not unlocked yet. Click 'Start Legion Trial' in the O panel Wrath tab or run /wh40k legion trial for a solo temporary trial (records untouched).",
                    DoctrineText.LegionName(targetId)),
                Color.Orange);
            return;
        }
        LegionDebugApi.SetLegion(player, targetId, forceUnlock: false);
    }

    internal static void PrintLegionStatus(Player player)
    {
        if (!CanUse(player)) return;
        var snap = LegionDebugApi.GetSnapshot(player);
        string modeTag = snap.DebugUnlockAll
            ? Local("DebugPanel.WrathLegionTrialTag", "试用中", "Trial")
            : Local("DebugPanel.WrathLegionNormalTag", "正常进度", "Normal");

        Main.NewText(
            Local(
                "DebugPanel.WrathLegionStatus",
                "[帝皇之怒] 当前军团：{0} · {1} | 可用 {2}/{3}（{4}）| 冷却 {5:0.0}秒 | 快捷键：[{6}] 释放、[{7}] 典籍",
                "[Emperor's Wrath] Legion: {0} · {1} | Available {2}/{3} ({4}) | CD {5:0.0}s | Keys: [{6}] Cast, [{7}] Codex",
                DoctrineText.LegionName(snap.SelectedLegion),
                DoctrineText.ArtName(snap.SelectedLegion),
                snap.UnlockedCount,
                LegionCatalog.Count,
                modeTag,
                snap.CooldownTicks / 60f,
                DoctrineSystem.ArtKeyLabel,
                DoctrineSystem.CodexKeyLabel),
            new Color(244, 214, 132));
    }

    internal static void RunLegionCommand(CommandCaller caller, string[] args, int startIndex = 1)
    {
        Player player = caller.Player;
        if (!CanUse(player))
        {
            caller.Reply(Words.Text("DebugPanel.Single"), Color.Orange);
            return;
        }

        string sub = args.Length > startIndex ? args[startIndex].ToLowerInvariant() : "ui";
        string arg2 = args.Length > startIndex + 1 ? args[startIndex + 1] : "";

        switch (sub)
        {
            case "ui":
            case "codex":
                OpenLegionCodex(player);
                break;

            case "next":
            case "cycle":
                CycleLegion(player);
                break;

            case "trial":
            case "on":
            case "unlock":
                if (arg2.Equals("off", StringComparison.OrdinalIgnoreCase) ||
                    arg2.Equals("end", StringComparison.OrdinalIgnoreCase) ||
                    arg2.Equals("stop", StringComparison.OrdinalIgnoreCase))
                    EndLegionTrial(player);
                else
                    StartLegionTrial(player);
                break;

            case "end":
            case "off":
            case "stop":
            case "restore":
                EndLegionTrial(player);
                break;

            case "cd":
            case "reset":
            case "cool":
                LegionDebugApi.ResetCooldown(player);
                Main.NewText(DoctrineText.Get("Msg.DebugResetCd"), Color.LightGreen);
                break;

            case "cast":
                LegionDebugApi.TestCast(player, player.GetModPlayer<DoctrinePlayer>().SelectedLegion);
                break;

            case "status":
                PrintLegionStatus(player);
                break;

            case "set":
                if (string.IsNullOrWhiteSpace(arg2) || !TryResolveLegion(arg2, out LegionId parsed))
                {
                    caller.Reply(
                        Local(
                            "DebugPanel.WrathLegionUsage",
                            "用法：/wh40k legion [ui|next|set <名称>|trial|end|cd|cast|status]",
                            "Usage: /wh40k legion [ui|next|set <name>|trial|end|cd|cast|status]"),
                        Color.Orange);
                    return;
                }
                SwitchLegionSafe(player, parsed);
                break;

            default:
                if (TryResolveLegion(args[startIndex], out LegionId directId))
                {
                    SwitchLegionSafe(player, directId);
                    return;
                }
                caller.Reply(
                    Local(
                        "DebugPanel.WrathLegionUsage",
                        "用法：/wh40k legion [ui|next|set <名称>|trial|end|cd|cast|status]",
                        "Usage: /wh40k legion [ui|next|set <name>|trial|end|cd|cast|status]"),
                    Color.Orange);
                break;
        }
    }
}

/// <summary>
/// Ensures temporary single-player Legion trial state is cleanly restored before saving or unloading.
/// </summary>
public sealed class WrathAccessSystem : ModSystem
{
    public override void PreSaveAndQuit()
    {
        if (Main.netMode == NetmodeID.SinglePlayer && Main.LocalPlayer is { active: true } p)
            WrathAccess.EndLegionTrialQuiet(p);
    }
}
