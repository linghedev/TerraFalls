# 三线战役界面接入（Pages）

## 涉及文件

- `Warhammer40kMod/Common/Doctrines/DoctrineUI.cs`：K 军团典籍接入军团誓约显示。
- `Warhammer40kMod/Common/UI/DebugPanel.cs`：`DebugPanelSystem` 接入含 A/C 章节演练控件的 `ThreeFrontsDebugPanel`，保留原 `O` 键位、热重载与 `OpenWrath()` 入口，并补充 `OpenChapters()`。
- `Warhammer40kMod/Common/UI/ManualSystem.cs`：战地手册保留原 `0..7` 页索引与九项世界战绩，新增第 `8` 页（`Tab8`「三章 / Fronts」）图文操作指引与通关位，补充 `OpenPage(int)`。
- `Warhammer40kMod/Common/UI/ChapterPages.cs`：新增共享模块，包含双语回退与武器本地化名解析 `PagesText`、统一 UI 视口计算 `GetUiViewport`、新版单人调试面板 `ThreeFrontsDebugPanel` 与手册第 8 页粗像素哥特图文绘制器 `ManualChapterView`。
- `production/ThreeFronts/Pages.json`：三面板新增中英双语扁平词条（54 条，无 `Mods.Warhammer40kMod.` 前缀，未改动本体 HJSON）。
- `production/ThreeFronts/Pages.md`：本说明文档。

> 未改动 `DebugControls.cs`、本体 HJSON 或任何其他共享源码文件。

## 操作路径与界面功能

### 1. K 军团典籍（`DoctrineUI.cs`）

- 顶栏右侧新增誓约总完成数徽章（`誓约 {CompletedCount}/24` / `Oaths {CompletedCount}/24`），与已解锁军团数并排显示。
- 左侧 4×6 军团卡片底部在已达成誓约的军团上显示暗金赤蜡誓约印记（位于阶位格与装备绿点之间，不遮挡军团名）。
- 右侧检视栏新增「军团誓约」框，显示当前预览军团的誓约状态（特长生效 / 已达成 / 进行中 / 解锁后推进）、带计数的本地化目标 `OathPlayer.Objective(id)` 以及奖励说明 `OathPlayer.Reward(id)`。
- 面板基准尺寸 `780×540`，在 `1280×720`、125% UI（逻辑视口 `1024×576`）下按 `1.0x` 居中显示。

### 2. O 单人调试面板（`DebugPanel.cs` + `ChapterPages.cs`）

- 完整保留原 7 个页签（`Play`、`WrathTab`、`KitTab`、`ChaosTab`、`XenosTab`、`SiegeTab`、`SupportTab`）、原 B《帝皇之怒》入口（`WrathTabIndex = 1` 及顶部安全体验包横幅）与全部原按钮、键位（`O` 开关、`Esc` 关闭）。
- 新增第 8 页签 `ChaptersTab`（「三章 / Fronts」），并在 `SiegeTab`（「战役 / Battles」）底部同步提供 4 个章节演练快捷按钮：
  - **A 演练**：调用 `ChapterWorld.World.Start(Main.LocalPlayer, Chapter.Vigil, true)`；在 A 序幕期重按同章或点「二次跳过序幕」直接跳至围攻阶段，触发启动/跳过时自动关闭面板。
  - **C 演练**：调用 `ChapterWorld.World.Start(Main.LocalPlayer, Chapter.Brood, true)`；在 C 序幕期重按跳过序幕，在 C 破土（`Descent`）或暴君决战（`Duel`）期重按或点「C 登机：借骑士」借用帝国骑士一次，登机时自动关闭面板。
  - **退出章节演练**：调用 `ChapterWorld.World.CancelPractice()`，单人演练期间随时安全退场并刷新面板状态栏。
  - **三章图文指引**：直接打开战地手册第 8 页。
- 面板基准尺寸 `496×496`，在 `1280×720`、125% UI（`1024×576`）下按 `1.0x` 显示，章节阶段切换时实时同步按钮状态与顶部演练状态条。

### 3. 战地手册（`ManualSystem.cs` + `ChapterPages.cs`）

- 保留原 `0..7` 页索引及第 7 页原九战绩（三条防线 + 六位首领）和点击跳转；页码翻页与页签栏扩展为 `0..8`。
- 新增第 8 页（`ManualPage.ChaptersPageIndex = 8`，「三章 / Fronts」），绘制三张粗像素哥特图文卡片：
  - **A · 亚空间降临**：读取 `ChapterWorld.World.Victories & 1` 显示通关位；展示万变之眼图标 + 巨眼锁定幻镜与闪避示意图；说明地表右键万变之眼开启（左键仍为原首领战）、引巨眼锁定幻镜并躲开光柱、破镜触发 2.5 秒 +75% 易伤，以及正式击杀掉落本地化武器名 `VigilPrism`（守望棱镜）。
  - **B · 帝皇之怒**：读取 `OathPlayer.CompletedCount / 24` 显示誓约通关位；展示阿斯塔特头盔图标 + 誓约纯洁印与铸造示意图；说明穿齐动力甲按 `[K]`（随键位动态显示）完成对应军团誓约，以及完成任一誓约后在帝国铸造台打造本地化武器名 `OathGlaive`（誓约战刃）。
  - **C · 虫巢降临**：读取 `ChapterWorld.World.Victories & 2` 显示通关位；展示虫巢獠牙图标 + 双侧防线炮维修与骑士登机示意图；说明地表右键虫巢獠牙开启（左键仍为原首领战）、守两侧炮并靠近维修、破土/决战再右键獠牙借骑士一次，以及正式击杀掉落本地化武器名 `BroodMortar`（虫巢孢囊迫击炮）。
- 面板基准尺寸 `708×496`，使用 `PagesText.GetUiViewport` 规避 `UseItem` / `UpdateUI` 间缩放差异，在 `1280×720`、125% UI 下按 `1.0x` 居中显示。

## 接口与包号

- 仅消费以下既有只读/控制接口，未新增网络包号：
  - `Warhammer40kMod.Common.Oaths.OathPlayer`：`CompletedCount`、`Honored(LegionId)`、`Objective(LegionId)`、`Reward(LegionId)`。
  - `Warhammer40kMod.Common.Chapters.ChapterWorld.World`：`Scene`、`Victories`（bit0=A、bit1=C）、`Active`、`Start(Player, Chapter, bool)`、`CancelPractice()`。
  - 物品本地化名读取 `Mods.Warhammer40kMod.Items.<InternalName>.DisplayName`（并在合并前提供中英回退），涵盖 `ShiftingEye`、`BroodFang`、`ImperialForgeItem`、`VigilPrism`、`BroodMortar`、`OathGlaive`。

## 实测验证

1. 本地化干跑校验：
   - 命令：`python3 -B tools/wrath/merge_localization.py --modules-dir production/ThreeFronts`
   - 结果：`PASS [DRY-RUN] modules=['Chapters.json', 'Counterplay.json', 'Oaths.json', 'Pages.json', 'Trophies.json'] (206 keys) | zh: +54 ~0 =152 | en: +54 ~0 =152 | total=911 matched keys | idempotent=True`（零键冲突、占位符完全匹配、幂等通过）。
2. 隔离编译打包：
   - 命令：`python3 -B tools/build_local.py`
   - 结果：`Compilation finished with 0 errors and 0 warnings`，生成隔离包 `obj/release-pki0_x55/save/Mods/Warhammer40kMod.tmod`（SHA-256 `3c101901bf2b8c4d1cc56f05d83c244a7204ed2fd546e6d6ed70e2c59cbdac03`）。

## 局限与待主集成事项

- 本任务按协作规范未启动游戏进程、未安装本地模组，也未改动本体 HJSON；需主集成合并 `production/ThreeFronts/*.json` 至本体 HJSON 后，在 `1280×720` 125% UI 中英文实机环境中做最终视觉截图抽检。
- `Common/UI/DebugControls.cs` 按边界保持原样未修改，`DebugPanelSystem` 运行时已切换至 `ThreeFrontsDebugPanel`；如需清理旧类可由主集成统一处理。
