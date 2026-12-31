using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;

namespace Warhammer40kMod.Common.Doctrines;

internal static class DoctrineText
{
    private const string Prefix = "Mods.Warhammer40kMod.Doctrines.";

    internal static bool IsChinese => Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;

    internal static string Get(string subKey, params object[] args)
    {
        string full = Prefix + subKey;
        if (Language.Exists(full))
            return Language.GetTextValue(full, args);

        string fallback = Fallback(subKey);
        if (args is { Length: > 0 })
        {
            try { return string.Format(fallback, args); }
            catch (FormatException) { return fallback; }
        }
        return fallback;
    }

    internal static string LegionName(LegionId id)
        => Get($"Legions.{LegionCatalog.Get(id).Key}.Name");

    internal static string ArtName(LegionId id)
        => Get($"Legions.{LegionCatalog.Get(id).Key}.Art");

    internal static string ArtSummary(LegionId id)
        => Get($"Legions.{LegionCatalog.Get(id).Key}.Summary");

    internal static string ArtRank3Note(LegionId id)
        => Get($"Legions.{LegionCatalog.Get(id).Key}.Rank3");

    internal static string UnlockText(UnlockRule rule)
        => Get($"Unlock.{rule}");

    internal static string AllegianceText(LegionAllegiance allegiance)
        => Get($"Allegiance.{allegiance}");

    internal static string ArchetypeText(DoctrineArchetype archetype)
        => Get($"Archetype.{archetype}");

    internal static void DrawFittedSingleLine(
        SpriteBatch sb,
        string text,
        Vector2 anchor,
        Color color,
        float maxWidth,
        float baseScale,
        float minScale,
        float originX = 0f,
        float originY = 0.5f)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8f)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float width = font.MeasureString(text).X;
        float scale = baseScale;

        if (width * scale > maxWidth)
        {
            float needed = maxWidth / Math.Max(1f, width);
            if (needed >= minScale)
            {
                scale = needed;
            }
            else
            {
                scale = minScale;
                text = Truncate(font, text, maxWidth / scale);
            }
        }

        Vector2 adjusted = anchor + new Vector2(0f, 5f * scale);
        Utils.DrawBorderString(sb, text, adjusted, color, scale, originX, originY);
    }

    internal static string Truncate(DynamicSpriteFont font, string text, float maxUnscaledWidth)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;
        if (font.MeasureString(text).X <= maxUnscaledWidth)
            return text;

        const string ellipsis = "…";
        float ellWidth = font.MeasureString(ellipsis).X;
        float limit = Math.Max(4f, maxUnscaledWidth - ellWidth);

        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (font.MeasureString(text.AsSpan(0, mid).ToString()).X <= limit)
                lo = mid;
            else
                hi = mid - 1;
        }
        return lo <= 0 ? ellipsis : text[..lo].TrimEnd() + ellipsis;
    }

    internal static int DrawWrapped(
        SpriteBatch sb,
        string text,
        Vector2 topLeft,
        Color color,
        float maxWidth,
        int maxLines,
        float lineHeight,
        float scale)
    {
        if (string.IsNullOrEmpty(text) || maxLines <= 0 || maxWidth <= 16f)
            return 0;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float unscaledLimit = maxWidth / Math.Max(0.1f, scale);
        var lines = WrapLines(font, text, unscaledLimit, maxLines);

        for (int i = 0; i < lines.Count; i++)
        {
            Vector2 pos = topLeft + new Vector2(0f, i * lineHeight);
            Utils.DrawBorderString(sb, lines[i], pos, color, scale, 0f, 0f);
        }
        return lines.Count;
    }

    private static List<string> WrapLines(DynamicSpriteFont font, string text, float maxUnscaledWidth, int maxLines)
    {
        var result = new List<string>(maxLines);
        string[] paragraphs = text.Replace("\r", "").Split('\n');

        foreach (string para in paragraphs)
        {
            if (result.Count >= maxLines) break;
            if (string.IsNullOrEmpty(para))
            {
                result.Add("");
                continue;
            }

            int idx = 0;
            while (idx < para.Length && result.Count < maxLines)
            {
                bool lastLine = result.Count == maxLines - 1;
                string remainder = para[idx..].TrimStart();
                if (remainder.Length == 0) break;

                if (font.MeasureString(remainder).X <= maxUnscaledWidth)
                {
                    result.Add(remainder);
                    break;
                }

                if (lastLine)
                {
                    result.Add(Truncate(font, remainder, maxUnscaledWidth));
                    break;
                }

                // Binary search longest prefix that fits
                int lo = 1;
                int hi = remainder.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (font.MeasureString(remainder[..mid]).X <= maxUnscaledWidth)
                        lo = mid;
                    else
                        hi = mid - 1;
                }

                int split = lo;
                // Avoid splitting inside an ASCII word when possible
                if (split < remainder.Length && IsAsciiWord(remainder[split - 1]) && IsAsciiWord(remainder[split]))
                {
                    int space = remainder.LastIndexOf(' ', split - 1);
                    if (space > 0 && space >= split / 2)
                        split = space;
                }

                // Keep Chinese closing punctuation with the previous glyph and
                // opening punctuation with the one it introduces.
                while (split > 1 && split < remainder.Length &&
                       ("，。、：！？；）》】…".Contains(remainder[split]) ||
                        "（《【".Contains(remainder[split - 1]) ||
                        char.IsLowSurrogate(remainder[split])))
                    split--;

                result.Add(remainder[..split].TrimEnd());
                int consumed = (para.Length - remainder.Length) + split;
                idx = consumed;
                while (idx < para.Length && para[idx] == ' ')
                    idx++;
            }
        }
        return result;
    }

    private static bool IsAsciiWord(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '\'';

    // Built-in minimal fallback so the system remains fully readable even before legions.json is merged.
    private static string Fallback(string key)
    {
        bool zh = IsChinese;
        return key switch
        {
            "UI.Title" => zh ? "阿斯塔特军团战技典籍" : "Astartes Legion Doctrines",
            "UI.FilterAll" => zh ? "全部(24)" : "All (24)",
            "UI.FilterLoyalist" => zh ? "忠诚" : "Loyalist",
            "UI.FilterTraitor" => zh ? "叛乱" : "Traitor",
            "UI.FilterChapter" => zh ? "战团" : "Chapters",
            "UI.Equip" => zh ? "启用该军团战技" : "Equip Doctrine",
            "UI.Equipped" => zh ? "当前已装备" : "Equipped",
            "UI.Locked" => zh ? "尚未解锁" : "Locked",
            "UI.Ready" => zh ? "就绪" : "READY",
            "UI.Active" => zh ? "生效" : "ACTIVE",
            "UI.NeedArmor" => zh ? "需穿齐动力甲或终结者套激活" : "Equip full Power or Terminator Armor",
            "UI.ArmorAstartes" => zh ? "动力甲已连接 · 战技就绪" : "Power Armor Online · Doctrines Ready",
            "UI.ArmorTerminator" => zh ? "终结者甲增幅 · 威能+22% 冷却-8%" : "Terminator Empowered · +22% Power -8% CD",
            "UI.Rank" => zh ? "战技阶位 {0}/3" : "Mastery Rank {0}/3",
            "UI.RankMax" => zh ? "战技阶位 III · 满阶精通" : "Mastery Rank III · Mastered",
            "UI.CooldownStat" => zh ? "冷却 {0:0.0}秒" : "CD {0:0.0}s",
            "UI.PowerStat" => zh ? "威能 {0}" : "Power {0}",
            "UI.UnlockHeader" => zh ? "解锁条件" : "Unlock Condition",
            "UI.Rank3Header" => zh ? "三阶强化" : "Rank III Upgrade",
            "UI.EndTrial" => zh ? "结束试用" : "End Trial",
            "UI.Trial" => zh ? "试用中" : "Trial",
            "UI.SuitNone" => zh ? "未穿甲" : "No armor",
            "UI.SuitTerminator" => zh ? "终结者" : "Terminator",
            "UI.SuitAstartes" => zh ? "阿斯塔特" : "Astartes",
            "Msg.Status" => zh ? "[{0}] {1} · {2}  |  {3} 阶（{4} 经验）  |  已开放 {5}/24  |  {6}  |  冷却 {7:0.0} 秒" : "[{0}] {1} · {2}  |  Rank {3}/3 ({4} XP)  |  Available {5}/24  |  {6}  |  CD {7:0.0}s",
            "UI.Drill" => zh ? "靶场演练中 · 战技暂停" : "Drill in progress · Arts paused",
            "UI.Walker" => zh ? "离开机甲后可施放战技" : "Exit the Walker to use Arts",
            "UI.Disabled" => zh ? "战技暂不可用" : "Arts unavailable",
            "UI.DebugUnlock" => zh ? "试用全部" : "Try All",
            "UI.DebugResetCd" => zh ? "清冷却" : "Reset CD",
            "UI.DebugRankMax" => zh ? "满阶" : "Rank III",
            "UI.DebugCast" => zh ? "试放" : "Test Cast",
            "UI.HintKeys" => zh ? "[{0}] 释放战技  ·  [{1}] 军团选择" : "[{0}] Cast Art  ·  [{1}] Legion Codex",
            "HUD.NoArmor" => zh ? "需动力甲" : "Need Armor",
            "Msg.NeedArmor" => zh ? "[军团战技] 穿齐阿斯塔特动力甲或终结者套后方可激活战技。" : "[Legion] Equip a full Astartes Power Armor or Terminator set to activate doctrines.",
            "Msg.ProvingGround" => zh ? "[军团战技] 靶场演练期间已屏蔽军团战技，避免干扰测试目标。" : "[Legion] Legion arts are paused during Proving Ground drills.",
            "Msg.Locked" => zh ? "[军团战技] 尚未解锁 {0}。" : "[Legion] {0} is not unlocked yet.",
            "Msg.Switched" => zh ? "[军团战技] 已切换至 {0} · {1}。" : "[Legion] Doctrine switched to {0} · {1}.",
            "Msg.Unlocked" => zh ? "[军团战技] 已解锁新军团：{0}！" : "[Legion] New Legion Doctrine unlocked: {0}!",
            "Msg.RankUp" => zh ? "[军团战技] {0} 精通晋升至阶位 {1}！" : "[Legion] {0} Mastery advanced to Rank {1}!",
            "Msg.Cooling" => zh ? "[军团战技] 战技整备中，还需 {0:0.0} 秒。" : "[Legion] Doctrine recharging: {0:0.0}s remaining.",
            "Msg.WalkerBusy" => zh ? "[军团战技] 机甲驾驶中无法施放步兵军团战技。" : "[Legion] Cannot cast infantry Legion arts while piloting a Walker.",
            "Msg.SingleOnly" => zh ? "[军团战技] 调试指令仅限单人模式使用。" : "[Legion] Debug commands are single-player only.",
            "Msg.DebugUnlockOn" => zh ? "[军团战技] 已开始试用全部 24 支军团。试用期间不积累精通经验，在典籍中可随时结束。" : "[Legion] Trying all 24 Legions. Mastery is paused until you end the trial in the Codex.",
            "Msg.DebugUnlockOff" => zh ? "[军团战技] 单人调试：已恢复正常进度解锁判定。" : "[Legion] Single-player debug: restored normal progression unlocks.",
            "Msg.DebugResetCd" => zh ? "[军团战技] 单人调试：战技冷却已重置。" : "[Legion] Single-player debug: tactical art cooldown reset.",
            _ => key
        };
    }
}
