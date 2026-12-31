# 《泰拉沦陷》1.1.0 · B 章整合与战术 HUD 交接文档（`hud`）

本交接涵盖 B 章三项整合交付：
1. **版本号升级与网络协议路由接入**（`build.txt` → `1.1.0`；`FieldOrders.cs` 接入 `ArmorPacket` 与 `LegionsPacketKind`）。
2. **暗金 2×2 像素战术 HUD 集成与既有热量条完善**（`TacticalHud.cs`、`PlasmaHeatBar.cs`、`PlasmaHeatUISystem.cs`）。
3. **增量本地化文本与校验**（`production/EmperorsWrath/hud.json`，供最终集成者通过 `merge_localization.py` 统一合并）。

未修改任何原始 `.hjson` 文件或其他模块代码，未新增 PNG/音频资源，未触发真实安装、游戏启动或录制。

---

## 1. 涉及文件清单

### 修改（独占整合范围）
- `Warhammer40kMod/build.txt`：版本号由 `1.0.0` 升级为 `1.1.0`。
- `Warhammer40kMod/Common/Systems/FieldOrders.cs`：在 `FieldOrders.Receive` 中按服务端/客户端方向分别接入 `ArmorPacket`（80）与 `LegionsPacketKind`（83）。
- `Warhammer40kMod/Common/UI/PlasmaHeatBar.cs`：升级为与新战术界面统一的 2×2 暗金机械倒角样式，增加 `60%`/`85%` 警戒刻度、过热熔毁（`PlasmaOverheat`）倒计时状态、减闪兼容、机甲驾驶/界面遮罩避让与顶部防线栏动态避让。
- `Warhammer40kMod/Common/Systems/PlasmaHeatUISystem.cs`：补充 `Unload()` 资源释放及 `Main.gameMenu || Main.hideUI` 保护，复用缓存 `GameTime` 避免每帧无谓分配。

### 新增
- `Warhammer40kMod/Common/UI/TacticalHud.cs`：包含 `TacticalChrome`（2×2 像素暗金机械倒角绘制原语、安全中英兜底文本、微像素机械图标）与 `TacticalHudSystem`（紧凑、自动让出空间的 B 章战术状态栏）。
- `production/EmperorsWrath/hud.json`：14 对增量中英键（相对 `Mods.Warhammer40kMod` 扁平路径，零键冲突）。
- `production/EmperorsWrath/hud.md`：本交接文档。

---

## 2. 协议核查与 `FieldOrders.Receive` 安全审计

### 各模块自定义协议核实结果
经全仓检索 `FieldOrders.Packet` 与 `PacketKind` 调用确认：
- **既有协议 `PacketKind 0..7`**（`Use`、`State`、`WalkerInput`、`WalkerState`、`ClearHazards`、`ReturningPilot`、`AuthorizedShot`、`Complete`）：**保持原样零改动**。
- **`armor`（PacketKind 80 · `ArmorPacket`）**：已接入 `FieldOrders.Receive` → `ReceiveArmor(reader, sender)`。
- **`arsenal`（预留 81）**：**无自定义协议**（全部通过 `Projectile.ai[0..2]` 与 `netUpdate` 同步），按 BRIEF 约定不接入空分支。
- **`engines`（预留 82）**：**确认无额外自定义协议**。机甲热力与齐射/俯冲标志已对称附着在既有 `PacketKind.WalkerState` 的 `WalkerPilot.Sync`/`Receive` 末尾（2 字节），炮弹与导弹继续走既有 `AuthorizedShot` 与 `WalkerInput`。按 BRIEF 约定不接入空分支。
- **`legions`（PacketKind 83 · `LegionsPacketKind`）**：已接入 `FieldOrders.Receive` → `ReceiveLegions(reader, sender)`。
- **`access`**：纯单人模块，无网络协议。

### 方向、玩家有效性、死亡与截断校验矩阵

| 路径 | 校验规则 | 处理说明 |
| --- | --- | --- |
| `Server` 入口 | `(uint)sender >= Main.maxPlayers` 或 `p == null \|\| !p.active` | 立即丢弃非法/未激活发送者。 |
| `Server` + `LegionsPacketKind (83)` | 在 `p.dead \|\| p.ghost` 之前分发至 `ReceiveLegions` | 允许进服/重生阶段活跃玩家执行一次性 `RestoreState`（仅延长冷却与合并世界解锁）；`SelectRequest` 与 `CastRequest` 在 `ReceiveLegions` 内严格拦截 `player.dead \|\| player.ghost`；服务端忽略所有 `S2C` 操作码（10..13）。 |
| `Server` + `ArmorPacket (80)` | 经 `if (p.dead \|\| p.ghost) return;` 后分发至 `ReceiveArmor` | `ReceiveArmor` 二次复核存活、实际穿戴套装归属、`WalkerPilot.Model == Order.None`、`CanUseThrusterAbilities` 与有限向量后再广播其他客户端。 |
| `Server` + 既有包（`ReturningPilot`/`Use`/`WalkerInput`） | 保持原逻辑与死亡拦截不变 | 忽略所有 `S2C` 包（`State`/`WalkerState`/`AuthorizedShot`/`Complete`/`ClearHazards`）。 |
| `MultiplayerClient` 入口 | 不以 `sender < maxPlayers` 误杀服务端包（tModLoader 服务端 `whoAmI` 为 256） | 仅分发 `S2C` 方向既有包 + `ArmorPacket` + `LegionsPacketKind`，忽略客户端上行包；`ReceiveArmor` 与 `ReceiveLegions` 各自校验目标 `who < maxPlayers`、`active`、非自身重复回放与有限浮点。 |
| 截断/畸形包 | 外层 `FieldOrders.Receive` 与内层 `ReceiveArmor`/`ReceiveLegions` 均捕获 `EndOfStreamException` | 安全静默丢弃，不抛出异常中断网络线程。 |

---

## 3. 暗金 2×2 像素战术 HUD 设计与避让方案

### 视觉语言（复用现有像素生态，零新增 PNG）
- `TacticalChrome` 全部坐标与尺寸经 `Snap2` 对齐原游戏 **2×2 物理像素网格**。
- 外框采用 **克制机械倒角**（四角 2×2 切角 + 2px 深墨描边 `#0A0B10` + 3 档暗金金属斜角 + 冷铁深底板 `#12151E` + 顶部居中色标凹槽），与 `FieldButtons.GothicChrome` 和 `DoctrineUI` 视觉同源。
- 全部状态图标（喷射翼、终结者反应堆、锯齿、战锤、等离子线圈）由 `MagicPixel` 2×2 几何绘制，**不改动贴图数量**（保留 `check_content.py` 132 张透明图校验）。
- 严格遵守 `BattleEffects.Reduced`（减闪开启时停用高对比频闪脉冲）与 `[Autoload(Side = ModSide.Client)]`（专用服务器零绘制）。

### 清晰状态与避免信息重复

| 状态来源 | 本 HUD 呈现内容 | 与既有显示的分工（无重复） |
| --- | --- | --- |
| **动力甲机动**（`PowerArmor`） | 喷射燃料 / 反应堆能量条（含冲刺 45%/55%、俯冲 50%/65% 机械耗能刻度）、穿戴锁合进度、冲刺/俯冲就绪或精确冷却倒计时（阿斯塔特在宽芯片下附带简洁提示 `双击方向`/`下+跳`）、终结者铁光环就绪/充能倒计时、受控锁定态。 | `SuitLayer` 仅负责角色自绘动画与尾焰；本模块直接消费 `armor.json` 的 `ArmorHud.Thruster`/`Reactor`/`Locked` 键，补齐原本空白的机动读数。 |
| **链锯升温**（`ArsenalState`） | 冷态/升温/红温三档状态、精确百分比与 `35%`/`60%`/`75%` 机械刻度、链锯剑三段连招 3 枚像素点、以及右键蓄热松手后最关键的 **「撕裂终结 [左键] / RIPPER [LMB]」** 可读提示。 | 武器自带的脚下 2px 小条仅在按住挥砍/锯切弹幕存活时出现，一停手即消失；本模块在停手散热与准备打「撕裂终结」时持续可读，且不重复绘制剔骨者头顶蓄力条。 |
| **雷霆战锤冷却**（`ArsenalState`） | 右键「雷霆跃击 / THUNDER SURGE」2.5s 冷却进度条与倒计时，以及冷却完成 / 首次切到战锤时的短暂 **「就绪 [右键] / READY [RMB]」** 提示。 | `ThunderHammerSwing` 仅在按住左键时于头顶绘制左键蓄力条，原本无右键冷却显示；二者完全互补无重复。 |
| **等离子热量**（`PlasmaHeatBar`） | 保持顶部居中位置，升级为同款 2×2 暗金倒角框、`60%`/`85%` 警戒刻度，新增熔毁后 4s `PlasmaOverheat` 过热倒计时。 | 保留 1.0.0 玩家熟悉位置，不迁移重复。 |

### 自动让出战斗空间与全界面避让
- **大多数时候隐身让空间**：
  - 动力甲满能且无冷却/无机动/铁光环就绪时、链锯冷态无连段时、战锤右键就绪且过短暂提示窗后，各分栏在约 1.5~2.0s 缓留后平滑淡出至完全消失（0 绘制调用）。
  - 鼠标悬停左下角 **军团技能 HUD** 时会轻柔唤醒动力甲栏方便随时查看；本 HUD **绝不设置 `player.mouseInterface = true`**，战斗点击零拦截。
- **全场景避让矩阵**：
  - **军团技能 HUD（`DoctrineUI`）**：左下角 `x = 18`、同宽 `224 * scale`（`uiW < 1000` 为 `0.88f`）。当 `DoctrineUI` 显示时紧贴其正上方 `6px` 叠放；无动力甲无军团冷却时自动下沉至左下角 `uiH - 16`。
  - **机甲驾驶 HUD（`SupportView`）**：位于右下角；且进入无畏/骑士驾驶舱（`WalkerPilot.Model != Order.None`）时本 HUD 立即隐藏让权。骑乘坐骑/UFO 调试飞行时自动隐藏动力甲栏。
  - **Boss 血条与 `CommandBar`**：当屏幕较窄（`uiW < 880`）且存在原版或本模组 Boss 血条时，自动收缩宽度（最小 `152px`，右缘 `< uiW/2 - 206`）防止触碰底部居中 Boss 提示栏。
  - **原版 UI 与全屏/弹窗面板**：打开背包、聊天输入、全屏地图、隐藏 UI、系统菜单、战地手册（`ManualSystem`）、调试面板（`DebugPanel`）或军团典籍（`DoctrineUISystem`）时完全隐藏；顶部高度下限锁在 `y >= 124`，永不遮挡左上快捷栏与 Buff 栏。
  - **防线栏（`DefenceView`）**：`PlasmaHeatBar` 根据 `Crusade.World.Theatre` 与宽度 `< 1410` 自动切换 `y = 138` / `78` / `84`，避免与防线栏重叠。
  - **中英文与分辨率适配**：所有文字走 `TacticalChrome.FittedText` 双向宽高缩放与像素取整（使用原版字体安全字符，无生僻 Unicode 缺字），适配 800×600 ~ 4K 及不同 `Main.UIScale`。

---

## 4. 待合并本地化文本（`production/EmperorsWrath/hud.json`）

新增 14 对 `TacticalHud.*` 键（代码内置 `TacticalChrome.SafeText` 双语兜底，合并前不显示裸键；合并后优先读取 HJSON）：
- 动力甲：`TacticalHud.Donning`、`TacticalHud.Dash`、`TacticalHud.Dive`、`TacticalHud.Halo`、`TacticalHud.LowFuel`、`TacticalHud.DashHint`、`TacticalHud.DiveHint`
- 链锯：`TacticalHud.ChainRev`、`TacticalHud.ChainWarm`、`TacticalHud.ChainRedline`、`TacticalHud.ChainRipper`
- 战锤：`TacticalHud.HammerSurge`、`TacticalHud.HammerReady`
- 等离子：`TacticalHud.PlasmaOverheat`（含 `{0}` 秒数占位符）

复用既有/他模块键（未重复写入 `hud.json`）：`UI.PlasmaHeat`（原 HJSON）、`ArmorHud.Thruster` / `ArmorHud.Reactor` / `ArmorHud.Locked`（`armor.json`）。

---

## 5. 隔离构建与校验结果

执行命令：
```bash
python3 -B tools/build_local.py
python3 -B tools/check_content.py
python3 -B tools/wrath/merge_localization.py
python3 -B tools/wrath/test_merge_localization.py
```
- `tools/build_local.py`：**0 errors, 0 warnings**，成功打包隔离 `.tmod`（版本 `1.1.0`）。
- `tools/check_content.py`：全部通过（698 对中英键、60 物品、26 NPC、132 张 2px 透明图、35 音效、4 音乐）。
- `tools/wrath/merge_localization.py`（Dry-Run 及 `--output-dir obj/loc-hud-preview` 全 6 模块）：**PASS**，`access.json` + `armor.json` + `arsenal.json` + `engines.json` + `hud.json` + `legions.json` 共 246 键（合并后 698 对匹配键，零冲突、`idempotent=True`）。
- `tools/wrath/test_merge_localization.py`：4/4 单元测试通过。

---

## 6. 实机与联机验收建议及剩余风险

### 建议实机验收项（由后续测试阶段在隔离存档执行）
1. **HUD 布局与分辨率抽检**：在 `1280×720`、`1920×1080` 及 `800×600`（含不同 `Main.UIScale`、中英文切换）分别验证：
   - 穿阿斯塔特甲与终结者甲触发冲刺/俯冲/铁光环，确认叠放在左下角 `DoctrineUI` 正上方且无重叠，满能空闲 ~2s 后自动淡出，悬停 `DoctrineUI` 可唤醒查看。
   - 使用链锯剑左键三连 + 右键锯切至红温松手，确认「撕裂终结 [左键]」醒目提示且与脚下小条不冲突。
   - 使用雷霆战锤右键跃击，确认 2.5s 冷却条与就绪提示清晰；测试等离子枪蓄热至 100% 熔毁，确认顶部热量条切换为 4s 过热熔毁倒计时，并验证有防线事件时的避让。
   - 召唤首领（如 `HiveTyrant`）并开启 `CommandBar`，在窄屏下核对零重叠；进入无畏/骑士驾驶舱及开启 `O` 面板 / `K` 军团典籍 / 背包时，确认本 HUD 自动让出。
2. **双人联机协议验收**：
   - 验证 `PacketKind 80`（动力甲穿戴动画、冲刺残影、俯冲落地震击特效互看，穿假套装或坐骑/死亡态发包被服务端拦截）。
   - 验证 `PacketKind 83`（军团切换、战技释放、弹幕白名单、进服档案同步冷却不可绕过、死亡态禁施放）。

### 剩余风险（供最终整合与测试负责人留意）
1. **本地化合并核对**：本模块遵守约定未直接改写原始 `.hjson` 文件，仅产出 `production/EmperorsWrath/hud.json`（复测时监测到并行集成已同步合并至 698 键且幂等一致；若后续再增删模块文本，请由集成者重新执行 `python3 -B tools/wrath/merge_localization.py --in-place` 复核）。
2. **`access` 面板与 `legions` 调试槽尚未桥接**：`access.md` 预留了 `WrathAccess.RegisterLegionAction` 与 `WrathAccess.LegionCommandHandler` 供 `O` 面板帝怒页对接 `LegionDebugApi`，本次职责边界禁止修改他人文件，留待后续总装配或按需对接（玩家当前已可通过 `K` 键军团典籍内置单人调试条与 `/legion` 完整调试）。
3. **未运行真实游戏客户端渲染与双端联机实测**：本轮严格遵守约定仅执行隔离编译与静态/合并测试；实际字体视觉居中、极小分辨率叠加与双端联机延迟边界需在隔离测试存档中完成实机验收。
4. **`SuitOrders.ReceiveArmor` 客户端死亡帧边界**：`SuitOrders.cs`（属 `armor` 模块，本次未改）在客户端收包分支检查了 `!target.active || who == Main.myPlayer`，未额外判断 `target.dead || target.ghost`；服务端转发前已严格过滤 `dead || ghost`，且客户端 `PowerArmor.UpdateDead()` 会每帧清空机动状态，实际风险极低但建议双端联机测试中顺带观察死亡瞬间边界。
