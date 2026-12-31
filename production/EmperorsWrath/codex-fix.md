# 《泰拉沦陷》1.1.0 · 军团典籍 UI / 战术 HUD 避让与 P1-1 按键标签安全读取交接

对应问题：`production/EmperorsWrath/doctrine-test.md` **P1-1**（进世界首帧 `KeyNotFoundException: 'Warhammer40kMod/LegionCodex'`）与 **P2-2**（典籍开启时左下 HUD 重叠、聊天提示与顶部黄字压字、125% 缩放偏位、开叠其他 UI 冲突及正常玩法左下角冷却 HUD / 喷射条被聊天栏遮挡）。

---

## 1. 根因定位

1. **P1-1 首帧 `KeyNotFoundException`**：
   - `DoctrineSystem.ArtKeyLabel` / `CodexKeyLabel` 直接调用 `ModKeybind.GetAssignedKeys()`，在首次进入世界或新建配置目录尚未把模组键写入 `PlayerInput.CurrentProfile.InputModes[...].KeyStatus` 时直接索引字典抛出异常。
   - tModLoader 的 `FirstChanceExceptionHandler` 会将已捕获异常也记录为 `静默捕获异常` 警告，因此必须先用 `KeyStatus.TryGetValue(...)` 检查，不能依赖 `try/catch`。
2. **125% 缩放整体偏位（实拍 `06_codex_uiscale125_zh.png` 像素实测确认）**：
   - `ModSystem.UpdateUI` 与 `InterfaceScaleType.UI` 图层回调均已运行在 `PlayerInput.SetZoom_UI()` 作用域内，`Main.screenWidth` / `Main.screenHeight` **已经是除以 `Main.UIScale` 后的 UI 坐标**。
   - 原 `DoctrineUI.cs` 与 `TacticalHud.cs` 再次执行 `Main.screenWidth / Main.UIScale` 导致**二次缩放**：在 1280×720 + `UIScale=1.25`（Terraria 实际钳制 `1.20x`，UI 空间 `1066×600`）下被误算成 `888×500`，把典籍左推至物理 `x=95..969, y=14..585` 顶住热键栏并压上左侧 HUD，同时把原左下 HUD 上抬到 `y=523`。
3. **典籍开启时聊天滚动条、顶部黄字与冷却 HUD 压字**：
   - `DoctrineUISystem.DrawTacticalHud()` 未在 `Open == true` 或其他界面打开时隐藏。
   - `"Warhammer40kMod: Legion Codex"` 原插在 `"Vanilla: Mouse Text"` 之前：
     - `ManualSystem` 在其后向 `"Vanilla: Mouse Text"` 插入 `"Warhammer40kMod: Field manual tip"`（顶部黄字），因此黄字直接画在典籍正上方（穿过「黑色军团」副标题）；
     - `"Vanilla: Player Chat"` 原版位于 `"Vanilla: Mouse Text"` 之后，因此左下被动聊天滚动条直接画在典籍底栏按键提示和「全解锁」按钮上。
4. **正常玩法左下角 HUD 与聊天区天然冲突**：
   - 原版聊天区固定在左下角（10 行消息可上伸约 210–240px），原左下冷却 HUD + 喷射条在任何带提示消息的场景（实拍 `01`/`02`/`11`）均被文字直接覆盖。
5. **多模态 UI 开叠冲突**：
   - `ManualSystem.Toggle()` 不会关闭典籍，`DoctrineUISystem` 也未监测 `Main.playerInventory`、`Main.ingameOptionsWindow`、`Main.inFancyUI`、NPC 对话、箱子/标牌/理发/衣柜或手册/调试面板打开。

---

## 2. 本次改动文件清单

严格限定在独占文件内，未修改 `DoctrinePlayer.cs` 及其他任何文件（未改本地化 HJSON / JSON）：

| 文件 | 操作 | 说明 |
| --- | --- | --- |
| `Warhammer40kMod/Common/UI/KeyLabels.cs` | 新增 | 零异常安全按键读取与状态区分（`Uninitialized` / `Bound` / `Cleared`），提供 `TryGetAssignedKey`、`Format`、`IsDown`、`UnboundLabel` |
| `Warhammer40kMod/Common/Doctrines/DoctrineSystem.cs` | 修改（仅 2 行） | 仅替换 `ArtKeyLabel`、`CodexKeyLabel` 为 `UI.KeyLabels.Format(...)` |
| `Warhammer40kMod/Common/UI/TacticalHud.cs` | 修改 | 新增统一布局协调器 `TacticalDock`，将冷却 HUD + 喷射/武器遥测 HUD 整体迁至左上热键栏与 Buff 栏下方安全区；修复 `UIScale` 二次除法；补充全套模态 UI 抑制条件与窄屏 `DefenceView` 避让 |
| `Warhammer40kMod/Common/Doctrines/DoctrineUI.cs` | 修改 | 修复 `UIScale` 二次除法居中；开启典籍时隐藏战术 HUD；重排典籍图层（正常开启置于 `"Vanilla: Player Chat"` 之后、`"Vanilla: Cursor"` 之前；玩家主动打字 `Main.drawingPlayerChat` 时退回 `"Vanilla: Player Chat"` 之前且不抢焦点/点击/滚轮）；补全所有原版/模组 UI 互斥关闭；实心化底板与克制投影防止透字 |

> 保留了 `DoctrineUISystem._state` 与 `LegionCodexState._previewLegion` 字段名，保证 `tools/doctrinecheck/DoctrineCheck/DoctrineSuite.cs` 反射探针继续兼容。

---

## 3. 核心设计要点

### 3.1 安全按键标签（`Common/UI/KeyLabels.cs`）
- 通过 `PlayerInput.CurrentProfile.InputModes[mode].KeyStatus.TryGetValue(fullName, out var bindings)` 零异常读取，不触发 tML 一阶异常日志。
- 明确区分三种状态：
  - **`Bound`**：配置中存在非空绑定，返回实际按键名（如 `G`、`Mouse3`；手柄激活时优先检查 `XBoxGamepad`，未设再读 `Keyboard`）。
  - **`Uninitialized`**：输入配置尚未初始化或字典尚无该模组键，安全回退至默认键名（`"G"` / `"K"`）。
  - **`Cleared`**：字典键已存在但玩家在按键设置中主动清空，按当前语言如实显示 `"未绑定"` / `"Unbound"`，不误报默认键。

### 3.2 正常玩法左上战术停靠区（`TacticalDock`）
- 锚点从左下角迁移至**左上角热键栏下方（`x = 18`）**，军团冷却 HUD 固定在顶位，喷射燃料/冲刺/俯冲/光环/链锯/战锤遥测 HUD 紧贴其下（间距 6px）按需淡入淡出——淡入淡出时上层锚点完全不抖动。
- **动态避让**：
  - 实时统计玩家 Buff 数量（原版 11 个一行、行高 50px，起于 `y = 76`）：0 Buff 时 `y = 82`；1 行 Buff 时 `y = 130`；2 行 `y = 180`；3 行 `y = 230`（`uiH < 520` 时上限 2 行，确保 800×600 高缩放下也不压入左下聊天区）。
  - 中继防御 `DefenceView` 开启且窄屏（`uiW < 1410`）水平接近左侧停靠区时自动下移至 `y >= 134`。
- **响应式三档尺寸**（使用已缩放的 `Main.screenWidth/Height`，无二次除法）：
  - `>= 1120×640`：`scale = 1.00`, `width = 224`
  - `>= 960×540`（含 1280×720 @ 125%）：`scale = 0.92`, `width = 208`（右缘 `x = 226`，连 5 秒顶部黄字都完全不碰）
  - `< 960`（含 800×600 @ 100%/125%）：`scale = 0.86`, `width = 192`（右缘 `x = 210`，远清居中 `PlasmaHeatBar`；冲刺/俯冲芯片在 `chipW < 92` 时省去操作提示词避免挤字）。
- **悬停联动**：`DoctrineUISystem.IsHudHovered` 由 `DrawTacticalHud()` 实时维护，`TacticalHudSystem.PostUpdateEverything()` 直接读取，彻底消除 `PostUpdateEverything`（未缩放坐标）与 `InterfaceScaleType.UI`（已缩放坐标）的坐标错位。
- **全状态抑制**：打开背包、聊天输入、设置/图鉴、全屏地图、对话 NPC、箱子/标牌/理发/衣柜、驾驶机甲、或打开手册/调试面板/军团典籍时，两块战术 HUD 同步自动隐藏。

### 3.3 军团典籍层级与不屏蔽真实聊天
- **不拦截、不篡改原版聊天**：从未禁用 `"Vanilla: Player Chat"`，从未清空或过滤 `Main.chatMonitor` 或原版消息。
- **正常开启典籍（`!Main.drawingPlayerChat`）**：
  - 典籍插入 `"Vanilla: Player Chat"` 之后、`"Vanilla: Death Text"` / `"Vanilla: Cursor"` 之前；
  - 实心暗金哥特底板（`BgOuter` alpha 255、`BgBody` alpha 253）+ 4px 轻投影，被动聊天滚动条与顶部黄字提示均自然落在典籍背后，不再压字或透字；
  - 战术 HUD 与冷却 HUD 已同步隐藏，无任何边缘重叠；
  - `EnsureLayout()` 修正为直接读 `Main.screenWidth/Height` 并缓存 `_lastUiScale`，100%/125% 缩放与 800×600 均严格居中。
- **玩家主动开启真实聊天（`Main.drawingPlayerChat == true`）**：
  - 典籍图层自动退回 `"Vanilla: Player Chat"` 之前，原版聊天输入框与历史记录完整显示在典籍之上；
  - `LegionCodexState.Update()` 立即让出 `mouseInterface`、滚轮与点击，且 `DrawSelf()` 抑制按钮悬停高亮；
  - 按 `Esc` 关闭聊天时通过 `_wasDrawingChat` 防抖，不会同一帧顺带关闭典籍；
  - `/legion` 聊天命令调用 `OpenCodex()` 不受 `Main.drawingPlayerChat` 阻挡。
- **多 UI 互斥**：
  - 打开典籍时关闭 `ManualSystem`、`DebugPanelSystem` 及已打开的背包/NPC 对话/箱子/标牌；
  - `UpdateUI()` 每帧监测任意原版或模组模态界面（背包、选项、图鉴/成就、全屏地图、NPC/箱子/标牌/理发/衣柜、战地手册、调试面板）打开时自动关闭典籍，且 `ModifyInterfaceLayers` 同步加同条件守卫避免单帧闪烁。

---

## 4. `DoctrinePlayer.cs` 与其他模块兼容说明（供并行负责人集成参考）

本次按约定**未编辑 `DoctrinePlayer.cs`**，以下两处建议由 `DoctrinePlayer.cs` 负责人同步接入 `KeyLabels`：

1. **`DoctrinePlayer.IsKeybindDown`（约第 1517–1524 行）**：
   - 当前实现仍直接调用 `bind.GetAssignedKeys().Count == 0`，存在两点问题：
     1. 若 `ProcessTriggers` 在未初始化的 `PlayerInput.CurrentProfile` 上先于配置水合触发，同样会抛 `KeyNotFoundException`；
     2. 当玩家在按键设置中**主动清空** `LegionArt` / `LegionCodex` 时，UI 现已如实显示 `未绑定` / `Unbound`，但 `DoctrinePlayer.IsKeybindDown` 仍会回退响应实体 `Keys.G` / `Keys.K`。
   - **建议改动**：直接改为调用本次已写好的零异常辅助方法：
     ```csharp
     bool artDown = Common.UI.KeyLabels.IsDown(DoctrineSystem.ArtKey, Keys.G, "Warhammer40kMod/LegionArt");
     bool codexDown = Common.UI.KeyLabels.IsDown(DoctrineSystem.CodexKey, Keys.K, "Warhammer40kMod/LegionCodex");
     ```
     这样仅在配置未初始化（`Uninitialized`）时回退 `G`/`K`，玩家主动清空绑定（`Cleared`）后按键不再偷跑，与 UI 展示完全一致。
2. **`WalkerPilot.ExitBinding`（可选）**：
   - `Warhammer40kMod/Common/Players/WalkerPilot.cs:66` 与 `:278` 也直接调用 `_eject.GetAssignedKeys()`，如整合阶段希望一并消除首帧潜在 `KeyNotFoundException`，可复用 `KeyLabels.Format(_eject, "Warhammer40kMod/...", "V")` 与 `KeyLabels.IsDown(...)`。

---

## 5. 隔离构建验证

执行 `python3 -B tools/build_local.py`：
- 结果：**0 errors, 0 warnings**
- 产物：`obj/release-2vqa9vtg/save/Mods/Warhammer40kMod.tmod`
- SHA-256：`d568de8f96b947b80b52694ae39e7c1202a74c1b237f7cdc6ae8cb44d39eeeb5`

---

## 6. 后续实机复查清单

供测试/整合负责人在复跑 `python3 -B tools/doctrinecheck/run.py` 及手工实机抽查时逐项核验：

- [ ] **P1-1 日志零异常**：新建干净存档目录重登携带冷却/穿动力甲角色，确认 `client.log` 不再出现 `KeyNotFoundException: 'Warhammer40kMod/LegionCodex'` 或 `LegionArt`（包括 `静默捕获异常` WARN）。
- [ ] **按键三态实测**：
  - 默认配置显示 `[G]` / `[K]`；
  - 改键（如改为 `F` / `H` 或鼠标侧键）后 HUD、典籍底栏、`WrathAccess` 提示实时更新；
  - 在 Controls 中主动清除绑定后，HUD 与典籍底栏中文显示 `[未绑定]`、英文显示 `[Unbound]`（若 `DoctrinePlayer.cs` 已接入 `KeyLabels.IsDown`，确认原 `G`/`K` 不再误触发）。
- [ ] **典籍开启零遮挡（`03`–`06`、`12` 复拍）**：
  - `1280×720` @ `100%` 与 `125%` 缩放：典籍严格屏幕居中（不再左偏顶热键栏），左下冷却 HUD 与喷射条完全隐藏，被动聊天滚动条与顶部黄字不再压在典籍底栏/副标题上。
  - `800×600` @ `100%` 与 `125%` 缩放：典籍完整居中无裁切，中英文长名称、按钮文字、详情换行无溢出。
- [ ] **真实聊天不受影响**：
  - 典籍开启状态下按 `Enter` 打开聊天输入，聊天框与历史消息正常显示在典籍最上层，可正常输入发送及输入 `/legion status`；按 `Esc` 先关聊天、再按 `Esc` 关典籍。
  - 输入 `/legion` 聊天命令可正常开关典籍。
- [ ] **其他 UI 开叠互斥**：
  - 典籍开启时按 `Esc`/`I` 开背包、按 `M` 开全屏地图、打开原版设置/图鉴、点开 NPC 对话/箱子、或从外部打开战地手册 / 调试面板（`O`），典籍自动关闭不重叠。
  - 背包开启时按 `K` 打开典籍，背包自动收起不叠底。
- [ ] **正常玩法左上战术停靠区避让（`01`、`02`、`11` 复拍）**：
  - 穿齐动力甲（阿斯塔特 / 终结者）后，冷却 HUD 稳居左上热键栏下方，喷射燃料/冲刺/俯冲/光环及链锯剑/雷霆战锤遥测面板贴于其下平滑淡入淡出，彻底离开左下聊天区（即使连刷 10 行聊天消息亦无遮挡）。
  - 拥有 0 / 1 / 2 行 Buff 时自动下移不压 Buff 图标与倒计时；开启中继防御（`DefenceView`）在 `800×600` 下自动避让不与横幅重叠；鼠标悬停冷却 HUD 可稳定唤醒下方喷射条。
