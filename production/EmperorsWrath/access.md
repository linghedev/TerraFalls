# `access` 模块交接文档 · B 版快速体验入口与本地化合并工具

本模块负责《泰拉沦陷》1.1.0（帝皇之怒 / Emperor’s Wrath）两项基础能力：
1. **本地化合并与校验工具**：`tools/wrath/merge_localization.py`（纯 Python 3 标准库，无第三方依赖）。
2. **单人 B 版快速体验入口与暗金哥特粗像素 UI**：`/wh40k wrath` 命令、`O` 键调试面板入口与安全装备发放系统（`WrathAccess`）。

---

## 1. 真实操作与入口说明

### 1.1 聊天命令入口（仅单人存活角色）
| 命令 | 行为 |
| --- | --- |
| `/wh40k wrath` 或 `/wh40k wrath pack` 或 `/wh40k kit wrath` | 安全发放 B 版体验装备包并输出简明操作指引。 |
| `/wh40k wrath ui` 或 `/wh40k ui wrath` | 直接打开 `O` 面板并切到「帝怒 / Wrath」标签页。 |
| `/wh40k wrath guide` 或 `/wh40k wrath help` | 仅在聊天栏输出 B 版体验操作说明，不发放物品。 |
| `/wh40k wrath reset` | 仅重置当前角色的机甲整备、支援冷却与等离子热量。 |
| `/wh40k wrath legion` 或 `/wh40k legion` | 预留军团调试命令入口；集成前输出明确待接入提示，集成后转发至军团处理器。 |

既有命令 `/wh40k`、`/wh40k ui`、`/wh40k guide`、`/wh40k help`、`/wh40k kit [weapons|armor|support|signals|salvage|plasma]`、`/wh40k spawn`、`/wh40k duel`、`/wh40k straight`、`/wh40k pink`、`/wh40k reset`、`/wh40k stop`、`/wh40k clear`、`/wh40k rift`、`/wh40k cool`、`/wh40k day`、`/wh40k night`、`/wh40k lock`、`/wh40k eject` 全部保留兼容。

### 1.2 `O` 键面板入口
- 按默认按键 **`O`**（沿用既有 `Warhammer40kMod/DebugPanel` 键位，不新增抢占按键）或输入 `/wh40k ui` 打开调试面板。
- 保留全部原有 6 个标签页（`Play / 常用`、`KitTab / 武备`、`ChaosTab / 混沌`、`XenosTab / 异形`、`SiegeTab / 战役`、`SupportTab / 支援`）及其全部原有按钮。
- 新增第 2 个标签页 **`WrathTab`（帝怒 / Wrath）**，并在 `Play`、`WrathTab`、`KitTab` 顶部提供醒目的暗金金属通栏按钮 **「帝皇之怒 · 安全领取 B 版体验包」**，打开 `O` 面板即可一键启动。
- `WrathTab` 汇集：安全体验包、操作说明、重置支援与热量、无畏机甲、帝国骑士、补给空投、雷翼空袭、轨道打击（标记/确认）、离开机甲、回满生命、清除测试怪、四神战帮演练，以及预留的**军团调试接口按钮槽位**。

---

## 2. 核心机制与安全边界

### 2.1 安全发放内容（`WrathAccess.IssueLoadout`）
- **完整阿斯塔特动力甲**：`AstartesHelmet`、`AstartesBreastplate`、`AstartesGreaves`
- **B 版核心武装**：`Chainsword`、`Bolter`、`ThunderHammer`
- **弹药**：`BoltRound` 补足至至少 `500` 发（优先合并进已有堆叠与弹药栏 `inventory[54..57]`，不足时才占用主背包空位）
- **两台机甲**：`DreadnoughtCore`、`KnightCore`
- **重火力与轨道支援**：`DropFlare`、`AirstrikePod`、`OrbitalTargeter`

### 2.2 装备与存档保护
- **防覆盖**：
  - 绝不覆盖任何非空背包槽位、弹药栏、钱币栏或鼠标手持物。
  - 若角色三个护甲栏 `player.armor[0..2]` **全部为空**且背包/身上尚未持有任一阿斯塔特部件，则安全自动穿入空护甲栏；只要角色**已经穿戴任意护甲**，则绝不触碰 `player.armor[0..2]`，仅将缺失的动力甲部件放入空背包格并明确提示「已保留你当前穿戴的护甲」。
- **防重复刷屏**：发放前检查 `armor[0..2]`、`inventory[0..57]` 与 `Main.mouseItem`，已持有的唯一装备不会重复发放，弹药仅补差额。
- **原子空位预检（防掉落丢失）**：
  - 发放前先精确计算所需主背包空位数 `neededMain` 与当前空闲槽位数 `freeMain`。
  - 若 `freeMain < neededMain`，**不发放、不往地面丢弃、不改动任何现有物品**，直接用橙色聊天提示告知所需格数、现有空位与缺口格数。
- **不改世界战绩与永久设置**：
  - 绝不写入 `Crusade.World.Defended` / `Defeated` / `DuskArmed`。
  - 绝不修改 `BattleOptions` 模组配置、不自动开启无敌/飞行/锁时、不改动角色生命/法力上限或快捷键。
  - 面板中直接触发的机甲/支援/敌军演练全部沿用 `sandbox = true` 路径，不计战绩、不掉战利品。

### 2.3 多人处理
- `WarhammerCommand` 与 `WrathAccess.CanUse`、`DebugPanelSystem` 均严格校验 `Main.netMode == NetmodeID.SinglePlayer && !player.dead && !player.ghost && !Main.gameMenu`。
- 多人客户端与专用服务器完全禁用 `/wh40k wrath`、`/wh40k ui`、`/wh40k legion` 与 `O` 面板，尝试调用时返回 `DebugPanel.Single` 提示；多人仅保留 `/wh40k guide` 和 `/wh40k help`。
- 不新增任何网络消息或 `FieldOrders` 协议包。

### 2.4 暗金金属、哥特粗像素 UI 优化
- 在 `Warhammer40kMod/Common/UI/FieldButtons.cs` 中实现 `GothicChrome` 绘制原语（全 2px 粗像素步进、实心暗墨描边 `#0A0B10`、冷铁 + 暗金 3 档明暗立体斜角、哥特阶梯护角与铆钉、顶部菱形纹章）。
- `GothicChrome.CenteredText` 同时按可用宽度与高度双向约束字体缩放，并做像素取整与 `MouseText` 基线中心修正（`+4f * scale`），防止中英文在按钮、标签和底部提示栏中偏心或截断。
- `DebugPanel` 与 `ManualPage` 共同继承 `FieldPage`，保持原有 `FieldPage` 受保护颜色与方法签名 100% 兼容，且 `DebugPanel` 增加按屏幕分辨率与 `Main.UIScale` 自动缩放（`0.65..1.0`）。

---

## 3. 本地化合并工具说明（`tools/wrath/merge_localization.py`）

### 3.1 能力特性
- 纯 Python 3 标准库，无第三方依赖。
- 读取 `production/EmperorsWrath/*.json`（格式 `{"Flat.Key": {"zh": "...", "en": "..."}}`，相对 `Mods.Warhammer40kMod` 根前缀）。
- 保留原 HJSON 的所有未改动键、注释（`//`、`#`、`/* ... */`）、嵌套块结构、点分键（如 `UI.*`、`Projectiles.*`、`NPCs.*`）、空字符串（规范输出为 `""`）与多行 `'''` 块。
- 支持新增键（自动归并到最深既有父块，或按需创建有序嵌套块）、替换既有键（单行/多行/空串任意互换），以及严格幂等多次运行（自动执行二次合并字节级比对）。
- 严格校验：
  - 禁止携带 `Mods.Warhammer40kMod.` 前缀、禁止键名非法或 JSON 重复键、禁止多模块同键冲突；
  - 禁止值中泄漏未解析键名 `Mods.Warhammer40kMod.`；
  - 禁止 `.DisplayName` 为空（允许 `.Tooltip` 等其他键为空字符串 `""`）；
  - 校验 C# 插值占位符（`{0}`、`{1}`、格式说明符与 `{{`/`}}` 转义及括号配对）在中英文间完全一致；
  - 校验合并后中英文键集合完全一致、`Items.*.DisplayName` 具备对应 `Tooltip`，并校验与既有 `tools/check_content.py` 解析器完全兼容。

### 3.2 常用命令（默认安全模式，绝不误改原文件）
```bash
# 1. 仅校验并模拟合并（Dry-run，不写任何文件）
python3 -B tools/wrath/merge_localization.py

# 2. 输出合并副本到临时目录（原 HJSON 保持不变）
python3 -B tools/wrath/merge_localization.py --output-dir obj/loc-preview

# 3. 仅测试单个模块 JSON 到副本目录
python3 -B tools/wrath/merge_localization.py --module production/EmperorsWrath/access.json --output-dir obj/loc-access

# 4. 最终集成阶段由集成者显式原地写回两份正式 HJSON
python3 -B tools/wrath/merge_localization.py --in-place

# 5. 运行自动化回归测试（全程在临时副本上执行，核验原文件 SHA-256 不变）
python3 -B tools/wrath/test_merge_localization.py
```

---

## 4. 涉及文件清单

| 文件 | 类型 | 说明 |
| --- | --- | --- |
| `tools/wrath/merge_localization.py` | 新增 | 本地化 HJSON 合并与校验工具（纯标准库） |
| `tools/wrath/test_merge_localization.py` | 新增 | 副本合并、注释/空串/多行/幂等与异常拒绝自测 |
| `Warhammer40kMod/Common/Commands/WrathAccess.cs` | 新增 | B 版安全体验包发放、使用指引、冷却重置、本地化回退与军团调试扩展点 |
| `Warhammer40kMod/Common/Commands/WarhammerCommand.cs` | 修改 | 新增 `/wh40k wrath`、`/wh40k ui wrath`、`/wh40k kit wrath`、`/wh40k legion` |
| `Warhammer40kMod/Common/UI/FieldButtons.cs` | 修改 | 新增 `GothicChrome` 暗金哥特粗像素绘制与双向防截断居中文字，兼容 `ManualSystem` |
| `Warhammer40kMod/Common/UI/DebugPanel.cs` | 修改 | 新增 `OpenWrath()`、热重载保持当前标签、`Unload()` 清理 |
| `Warhammer40kMod/Common/UI/DebugControls.cs` | 修改 | 升级暗金哥特粗像素面板、新增「帝怒 / Wrath」页与顶部一键体验按钮、自适应缩放、军团调试槽位 |
| `production/EmperorsWrath/access.json` | 新增 | 本模块需合并的 19 组中英文本（2 处既有更新 + 17 处新增） |
| `production/EmperorsWrath/access.md` | 新增 | 本交接文档 |

未触碰任何原始 Localization 文件、未触碰 `FieldOrders.cs` / `Warhammer40kMod.cs` / `ManualSystem.cs` / `DefenceView.cs` / `BattleEffects.cs` 或其他模块目录。

---

## 5. 集成建议与待接入交接项

### 5.1 需合并的本地化文本（必做）
- 待所有并行模块产出 `production/EmperorsWrath/*.json` 后，集成者先运行：
  1. `python3 -B tools/wrath/merge_localization.py --output-dir obj/loc-preview` 预览并检查全部模块间是否存在键冲突、插值差异或中英缺漏；
  2. 确认无误后执行 `python3 -B tools/wrath/merge_localization.py --in-place` 写回 `Warhammer40kMod/Localization/zh-Hans_Mods.Warhammer40kMod.hjson` 与 `en-US_Mods.Warhammer40kMod.hjson`。
- 在未合并 `access.json` 前，`WrathAccess.Local(...)` 内置双语回退，不会在界面或聊天栏暴露原始键名；合并完成后将自动优先读取 HJSON 正文。

### 5.2 按键说明
- 本模块**未新增任何 ModKeybind**，完全复用既有 `O`（`DebugPanel`）与 `V`（`Eject`，仅在说明文本中动态读取 `WalkerPilot.ExitBinding`），不与战技模块或穿甲模块冲突。

### 5.3 军团调试接口接入指南（供集成者对接 `legions` 模块）
由于军团战技模块正在并行制作且公开 API 尚未定稿，本模块已在 `Warhammer40kMod.Common.Commands.WrathAccess` 中预留零依赖扩展口（并在 `WrathAccessSystem.Unload()` 自动清理）：

1. **接入 `O` 面板「帝怒 / Wrath」页按钮（最多自动显示 3 个按钮）**：
   在军团模块或集成启动的 `ModSystem.PostSetupContent()`（或 `Load()`）中调用：
   ```csharp
   WrathAccess.RegisterLegionAction(new LegionDebugAction(
       LabelKey: "DebugPanel.LegionCycle",
       FallbackZh: "切换军团",
       FallbackEn: "Cycle Legion",
       Run: player => { /* 仅单人下调用军团切换逻辑 */ },
       IsLit: player => false));
   ```
   注册后，「帝怒 / Wrath」页中的 `军团调试（待接入）` 占位按钮会自动替换为已注册的军团调试按钮。
2. **接入 `/wh40k legion` 与 `/wh40k wrath legion` 命令**：
   ```csharp
   WrathAccess.LegionCommandHandler = (caller, args) =>
   {
       // caller.Player 已由 WrathAccess.RunLegionCommand 保证为单人存活本地角色
   };
   ```
3. **可选更新体验指引文本**：
   当军团技能按键和俯冲操作定稿后，建议在集成阶段一并更新 `DebugPanel.WrathGuideArmor` 或新增一行军团技能提示键（经 `merge_localization.py` 合并）。

---

## 6. 测试与验证办法

1. **本地化合并工具与 `access.json` 副本测试（无需启动游戏）**：
   ```bash
   python3 -B tools/wrath/test_merge_localization.py
   python3 -B tools/wrath/merge_localization.py --module production/EmperorsWrath/access.json --output-dir obj/loc-access-check
   ```
2. **隔离编译验证（不安装、不启动游戏）**：
   ```bash
   python3 -B tools/build_local.py
   ```
3. **后续集成测试者实机核验清单**：
   - 使用已有保存的单人测试角色（分别测「裸装空护甲栏」「已穿戴其他护甲」「背包剩余不足 5 格」「连续执行两次 `/wh40k wrath`」四种情形）。
   - 验证 `/wh40k wrath`、`/wh40k ui wrath`、按 `O` 键点击顶部暗金按钮，检查文字居中无截断（1280×720 及不同 `UIScale`）、中英文双语切换正常。
   - 验证 `ManualSystem`（战地手册）在升级 `FieldButtons.cs` 后界面布局与翻页正常。
   - 验证多人客户端执行 `/wh40k wrath` 和按 `O` 均被拒绝且不影响联机同步；单人执行后退出重进，世界战绩 `Defended`/`Defeated` 与 `BattleOptions` 均未变化。

---

## 7. 已知限制
- `WrathAccess.IssueLoadout` 按当前 1.0.0 既有物品内部名发放（动力甲三件套、链锯剑、爆弹枪、.75 爆弹、雷霆战锤、无畏核心、骑士核心、补给信标、雷翼空袭、轨道打击指示仪）。若 B 版其他模块新增需随体验包一起发放的独立新物品，可在集成阶段直接追加到 `WrathAccess.GearPack`。
- 若测试角色的主背包空位不足，`IssueLoadout` 采取保守的原子拒绝策略（不往地面丢弃、不部分发放），需要玩家清出提示数量的空位后再触发。
