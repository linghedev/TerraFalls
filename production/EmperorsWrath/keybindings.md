# 《泰拉沦陷》1.1.0 · B 章按键首启回退与三态检测修复交接

对应问题：干净隔离环境直接进世界时（如 `obj/wrathcheck-nihcphe2/single/stills/19_legions_codex_zh.png`、`18_support_orbital_strike.png` 与 `catalog.json`），4 个 Mod 按键 `GetAssignedKeys()` 均为 `[]` 且 `input profiles.json` 无对应条目；原 `KeyLabels` 将 `KeyStatus` 中存在的空列表一律判为“玩家主动清空（`Cleared`）”，导致首次直接进游戏时 HUD 与军团典籍误显示 `[未绑定]` 且默认 `G`/`K` 失效。

---

## 1. 根因分析（对照实机 `tModLoader.dll` IL 核实）

1. **tModLoader 1.4.4 不会在首启时把 `DefaultBinding` 自动写入 `KeyStatus`**：
   - `ModContent.Load()` 完成模组加载后置位 `PlayerInput.reinitialize = true`。
   - 下一帧 `PlayerInput.UpdateInput()` 调用 `PlayerInput.ReInitialize()` → `Initialize_Inner()` / `PlayerInput.Load()` → `KeyConfiguration.SetupKeys()`。
   - `KeyConfiguration.SetupKeys()` 会为每一个已注册的 `ModKeybind` 插入 `KeyStatus[keybind.FullName] = new List<string>()`（**空列表 `[]`**），而 `ModKeybind.DefaultBinding` 仅在玩家于 Controls 界面手动点击“重置默认（`CopyModKeybindSettingsFrom` / `CopyIndividualModKeybindSettingsFrom`）”时才被复制进 `KeyStatus`。
   - 因此，全新配置首次进世界后，`KeyStatus.TryGetValue(fullName, out bindings)` 返回 **`true` 且 `bindings.Count == 0`**，而非键缺失。
2. **原 `KeyLabels` 误判**：
   - 原实现以“字典键不存在 = `Uninitialized`、键存在且 `Count == 0` = `Cleared`”划分状态，结果只要 `ReInitialize()` 执行完，全新环境的 4 个 Mod 键全部落入 `Cleared`，显示 `未绑定` 且关闭默认回退。
3. **`DebugPanel.cs` 与 `WalkerPilot.cs` 原实现缺口**：
   - `DebugPanel.cs` 直接对 `PlayerInput.CurrentProfile.InputModes[InputMode.Keyboard]` 取值并把 `Count == 0` 无条件回退 `Keyboard.GetState().IsKeyDown(Keys.O)`，既缺少空值保护，也会在玩家主动清空调试键后继续响应 `O`。
   - `WalkerPilot.cs` 的 `ExitBinding` 与 `ProcessTriggers` 直接调用 `_eject.GetAssignedKeys()` / `_eject.JustPressed`，在首帧未水合配置上有 `KeyNotFoundException` 风险，且玩家主动清空离舱键后仍继续回退 `V` 并显示 `V`。

---

## 2. 本次改动文件清单

严格限定在允许范围内，未改动 `DoctrinePlayer.cs`、`DoctrineSystem.cs`、本地化文件、`tools/wrathcheck`、`tools/doctrinecheck` 或其他源码：

| 文件 | 操作 | 说明 |
| --- | --- | --- |
| `Warhammer40kMod/Common/UI/KeyLabels.cs` | 修改 | 保留原有无反射 API `Format(string fullName, string defaultKey)` 与 `IsDown(string fullName, Keys defaultKey)`；新增四态机（`Uninitialized` / `DefaultFallback` / `Bound` / `Cleared`）与 `KeyLabelsSystem`（仅客户端，订阅 `PlayerInput.OnBindingChange` 与 `Main.InputProfiles.OnLoad`，并在打开 `UIManageControls` 时轻量同步） |
| `Warhammer40kMod/Common/UI/DebugPanel.cs` | 修改（按键检测段） | `DebugPanelSystem.UpdateUI` 改为统一调用 `KeyLabels.IsDown("Warhammer40kMod/DebugPanel", Keys.O)`，保持单次按下不重复开关，尊重改键与清空 |
| `Warhammer40kMod/Common/Players/WalkerPilot.cs` | 修改（按键检测与标签段） | `ExitBinding` 改为 `KeyLabels.Format("Warhammer40kMod/Eject", "V")`；`ProcessTriggers` 改为基于 `KeyLabels.IsDown("Warhammer40kMod/Eject", Keys.V)` + `_ejectKeyHeld` 边沿检测，消除首帧异常并尊重改键与清空 |
| `tools/keycheck/run.py`、`tools/keycheck/KeyCheck/*` | 新增 | 独立按键三态实机验证探针，仅运行于 `obj/keycheck-*`，支持 `--tmod` / `--source` / `--lang` / `--fixture`，强制绑定隔离 save 与一次性 `ticket` |
| `production/EmperorsWrath/keybindings.md` | 新增 | 本交接文档 |

---

## 3. 核心机制与约束保障

### 3.1 四态判定（`Common/UI/KeyLabels.cs`）
通过 `ConditionalWeakTable<PlayerInputProfile, ProfileState>` 按输入配置对象实例隔离跟踪（并缓存最近一次 `PlayerInputProfile` 指针，常规热路径仅 1 次指针比较，零分配、零反射、零每帧磁盘 IO），绝不修改或保存 `PlayerInput.CurrentProfile` / `input profiles.json`：

1. **`Uninitialized`**：配置对象或 `KeyStatus` 尚未包含该键（如首帧 `ReInitialize` 前）→ 零异常回退默认键名与 `Main.keyState.IsKeyDown(defaultKey)`。
2. **`DefaultFallback`**：`KeyStatus[fullName]` 为 tML `SetupKeys()` 预置的空列表 `[]`，且当前配置从未绑定过该键、也未显式清空过 → UI 显示默认键（`G`/`K`/`V`/`O`），键盘响应默认键。
3. **`Bound`**：`KeyStatus[fullName]` 含有效键名（非空白且非 `"None"`）→ 记入 `SeenBound` 并移出 `Cleared`；`IsDown` **仅**通过 `PlayerInput.Triggers.Current.KeyStatus` 触发（同时覆盖键盘、鼠标侧键如 `Mouse3` 及手柄按键），**不再**回退原默认键。
4. **`Cleared`**：以下任一情况即判定为显式清空，UI 按当前语言显示 `未绑定` / `Unbound`，并禁止默认键回退：
   - 会话内曾经观测到 `Bound`（包括启动时从 `input profiles.json` / `KeyStatus` 载入的绑定，或在 Controls 界面改键/点重置后又清空），随后变为空列表 `[]`；
   - `KeyStatus[fullName]` 中显式写入空白字符串或 `"None"`；
   - `Main.InputProfiles` 内存配置在加载时（`KeyLabelsSystem.Load()` 立即扫描及 `Main.InputProfiles.OnLoad` 回调，零磁盘读写）显式存在 `"Warhammer40kMod/*": []` 或 `["None"]` 条目。
   - 若玩家之后在 Controls 重新绑定或点击“重置默认”，`KeyStatus` 重新变为非空，状态立刻恢复 `Bound`。

### 3.2 手柄与键盘兼容、防一键双切、防误写配置
- **手柄兼容**：`IsDown` 优先读取 `PlayerInput.Triggers?.Current?.KeyStatus`（由 tML `KeyboardInput` 与 `GamePadInput` 共同驱动），即使键盘侧处于 `Cleared`，已绑定的手柄键仍可正常触发；`Format` 在 `PlayerInput.UsingGamepad` 为真时优先展示 `InputMode.XBoxGamepad` 绑定（或手柄显式清空态），未设手柄键时再回退键盘侧显示。
- **防重绑定干扰与防双切**：`DefaultFallback` 在 `PlayerInput.CurrentlyRebinding` 为真时抑制原始键回退；`DoctrinePlayer`（`_artKeyHeld`/`_codexKeyHeld`）、`DebugPanelSystem`（`_held`）与 `WalkerPilot`（`_ejectKeyHeld`）均对统一的 `KeyLabels.IsDown` 布尔值做上升沿检测，单次按键（即使按住多帧或默认键同时已绑定进 `Triggers`）绝不触发两次开关。
- **零反射 / 零每帧磁盘 IO / 零配置覆盖**：全程未使用 `System.Reflection`、未在每帧读取文件，也从未调用 `PlayerInput.Save()` 或向 `KeyStatus` / `Main.InputProfiles` 写入任何条目。仅在 `Main.inFancyUI`（或主菜单）且当前界面为 `UIManageControls` 时于 `PostUpdateInput` 轻量扫描 4 个已知键，常规游玩开销为两次静态布尔判断。

---

## 4. 如实报告：tModLoader 架构下不可区分的边界情况

经对照 `tModLoader.dll` 的 `KeyConfiguration.WritePreferences()` 与 `UIManageControls` IL 核实，在不额外自建持久化文件且不篡改玩家 `input profiles.json` 的约束下，存在两类**底层不可区分**场景，特此如实说明：

1. **清空绑定 → 保存退出 → 重启游戏进程后**：
   - `Terraria.GameInput.KeyConfiguration.WritePreferences()` 在序列化 `input profiles.json` 时会执行 `KeyStatus.Where(x => x.Value.Count > 0)`，**主动丢弃所有空列表 `[]` 条目**。
   - 因此，玩家在 Controls 清空某 Mod 键并退出重启后，磁盘上的 `input profiles.json` 与“从未配置过该键的全新存档”**逐字节完全一致**（两者都不含该键条目）。重启后的新进程无法仅凭 tML 原生 `input profiles.json` 区分这两种历史，会重新按全新空配置回退到默认键（`G`/`K`/`V`/`O`）。
   - 补充：若用户或配置工具在 `input profiles.json` 中手动保留了 `"Warhammer40kMod/LegionArt": []` 或 `["None"]`，本次实现已在 `Load()` / `OnLoad` 阶段从内存 `Main.InputProfiles` 捕获并正确识别为 `Cleared`（`未绑定` / `Unbound`）。
2. **全新首启（该键从未绑定过、一直为 `[]`）直接打开 Controls 点击“全部清除（Clear）”按钮**：
   - `UIManageControls` 的 `ClearModKeybinds` 回调（编译器私有闭包 `<>c__DisplayClass64_0.<HandlePanelCreation>b__3`）仅对 `KeyStatus[kb.FullName]` 执行 `.Clear()`，且**不触发 `PlayerInput.OnBindingChange`**。
   - 对原本已经是空列表 `[]` 的键调用 `.Clear()` 不会产生任何可观测的数据或事件变化；在不引入反射/IL Hook 侵入 tML 私有闭包的约束下，无法与“只是打开 Controls 改了别的原版键”区分。
   - 一旦该键曾被绑定（无论设为自定义键还是点击“重置默认”），之后的任何清除（再次按原键解绑或点击 Clear 按钮）均在会话内 100% 准确识别为 `Cleared`。

---

## 5. 隔离构建与实机验证记录

### 5.1 隔离构建
- 命令：`python3 -B tools/build_local.py`
- 结果：**`Compilation finished with 0 errors and 0 warnings`**
- 产物：`obj/release-drx6a81u/save/Mods/Warhammer40kMod.tmod`
- SHA-256：`b4fe1074fd89b25268d640362ca23974f50197a28251ca080a6014a5b2e0341e`

### 5.2 独立实机验证（`tools/keycheck/run.py`）
复用本机已安装 tML 与隔离目录 `obj/keycheck-*`（每项测试独立 save 与一次性 `ticket`，不接触用户真实存档与全局 Mods）：

- **中文（`zh-Hans`）**：`obj/keycheck-l_75ia2p/summary.json`
  - `clean_tristate`：**20/20 PASS**，0 errors（日志无 `KeyNotFoundException` 或一阶异常 WARN），7 张静帧
  - `mixed_json`：**4/4 PASS**，0 errors，1 张静帧
- **英文（`en-US`）**：`obj/keycheck-xg5_npue/summary.json`
  - `clean_tristate`：**20/20 PASS**，0 errors，7 张静帧
  - `mixed_json`：**4/4 PASS**，0 errors，1 张静帧

### 5.3 验证覆盖矩阵与静帧核验
- **全空首启（无 `input profiles.json`，4 个键 `GetAssignedKeys()` 全为 `[]`）**：
  - HUD 显示 `就绪 [G] · [K]`，典籍底栏显示 `[G] 释放战技 · [K] 军团选择`（英文 `[G] Cast Art · [K] Legion Codex`），`ExitBinding == "V"`，`DebugPanel == "O"`。
  - 实测按住 `K` 3 帧仅打开典籍 1 次、再次按 `K` 关闭；按 `G` 成功施放军团战技；按住 `O` 3 帧仅打开调试面板 1 次、再按关闭；部署无畏机甲后按 `V` 成功离舱。
  - 静帧：`obj/keycheck-l_75ia2p/clean_tristate/stills/01_clean_codex_zh.png`、`02_clean_hud_zh.png`、`03_clean_debug_zh.png`（英文对应 `obj/keycheck-xg5_npue/...`）。
- **显式改键（键盘 `F`/`H`/`B`/`P`、鼠标 `Mouse3`、手柄 `RightShoulder`）**：
  - HUD 与典籍实时更新为 `[F]` / `[H]`，机甲离舱提示更新为 `B`；`Mouse3` 与手柄 `RightShoulder` 标签与触发均正常。
  - 原默认键 `G`/`K`/`O`/`V` 均不再误触发；新键 `F`/`H`/`P`/`B` 正常触发且单次按压不双切。
  - 静帧：`04_rebound_codex_zh.png`、`05_rebound_hud_zh.png`。
- **显式清空（会话内清空 + 预置 JSON 显式 `[]` / `["None"]`）**：
  - 中文显示 `[未绑定]`、英文显示 `[Unbound]`；原默认键 `G`/`K`/`O`/`V` 与旧改键 `F`/`H`/`P`/`B` 均不触发；键盘清空时独立绑定的手柄键 `RightShoulder` 仍可触发。
  - 预置混合 JSON（`LegionArt: []`、`LegionCodex: ["J"]`、`Eject: ["None"]`、`DebugPanel` 省略）实测 HUD 显示 `就绪 [未绑定] · [J]`（英文 `READY [Unbound] · [J]`），`G`/`K`/`V` 均被拦截，`J` 正常开典籍、`O` 正常开调试面板。
  - 静帧：`06_cleared_codex_zh.png`、`07_cleared_hud_zh.png`、`obj/keycheck-l_75ia2p/mixed_json/stills/08_mixed_json_hud_zh.png`。
- **清空后重置默认（`CopyModKeybindSettingsFrom`）与零配置污染**：
  - 重置默认后恢复 `G`/`K`/`V`/`O` 且按 `K`（此时 `Triggers` 与 `keyState` 同时为真）保持单次开关不双切。
  - 干净首启的 `input profiles.json` 全程不含任何 `Warhammer40kMod/` 条目，确认模组未覆盖或保存玩家输入配置。

### 5.4 复跑命令
```bash
python3 -B tools/build_local.py
python3 -B tools/keycheck/run.py --tmod <上述产物.tmod> --lang zh-Hans
python3 -B tools/keycheck/run.py --tmod <上述产物.tmod> --lang en-US
```
