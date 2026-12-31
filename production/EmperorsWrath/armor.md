# 模块交付说明：armor（动力甲穿戴动画与喷射背包机动系统）

> 对应《泰拉沦陷》1.1.0 · 帝皇之怒（B 章）动力甲与背包俯冲模块。未修改任何公共文件、原版贴图或原始 Localization `.hjson` 文件。

## 1. 涉及文件

### 修改（独占范围）
- `Warhammer40kMod/Common/Players/PowerArmor.cs`：动力甲核心状态机（穿戴动画四阶段时序、防打扰迟滞机制、喷射燃料、方向冲刺、俯冲落地冲击、终结者重甲分支、联机/坐骑/调试飞行/受控保护、HUD 只读状态接口与旧版回滚开关）。
- `Warhammer40kMod/Content/Items/Armor/AstartesHelmet.cs`、`AstartesBreastplate.cs`、`AstartesGreaves.cs`、`FieldArmor.cs`：仅在 `UpdateEquip` 中记录单件穿戴状态供分件扣合微反馈使用，完全保留原有物品 ID、防御、属性加成、套装效果、配方与兼容存档。

### 新增（独立 `Suit` / `Thruster` 命名）
- `Warhammer40kMod/Common/Graphics/SuitLayer.cs`：客户端专属 `PlayerDrawLayer`（`SuitBackThrusterLayer`、`SuitDonningLayer`、`SuitVisorLayer`），复用现有蓝金/终结者盔甲贴图分层与 `FieldArt.Get("Thruster")`，按 2×2 粗像素网格程序化驱动穿戴扣合、目镜点亮、冷雾泄压、动态背包倾角、双喷口火焰喷流、冲刺残影与俯冲激波锥。
- `Warhammer40kMod/Content/Projectiles/ThrusterImpact.cs`：新增三个专属友方战斗弹体（`ThrusterDashWake` 方向冲刺冲击波、`ThrusterSlamWave` 俯冲落地主震击、`ThrusterGroundRipple` 沿地面扩散双侧余波），使用 `usesLocalNPCImmunity` 与视线/实心块检测防止穿墙和重复伤害。
- `Warhammer40kMod/Common/Systems/SuitOrders.cs`：`partial class FieldOrders` 的 `PacketKind` 80（`ReceiveArmor`）网络同步实现。

### 交接文件
- `production/EmperorsWrath/armor.json`：需合并进双语 Localization 的全部新增/变更文本。
- `production/EmperorsWrath/armor.md`：本说明文档。

---

## 2. 真实操作与按键（不抢 O、V、跳跃）

本模块**不注册新快捷键**，严格仅复用原有跳跃键与方向键：

| 能力 | 触发方式 | 适用套装 | 说明与防误触设计 |
| --- | --- | --- | --- |
| 动力甲穿戴动画 | 局内穿齐三件套（或阿斯塔特 ↔ 终结者切换） | 阿斯塔特、终结者 | 进世界（前 35 tick）、复活（前 20 tick）、短时脱穿（<2 秒）或连续切预设均不重复播放；不锁死玩家操作。 |
| 喷射背包二段跳（保留并强化） | 空中再次按 **跳跃**（不按住下） | 阿斯塔特 | 完全保留原 `JumpJets` (`ExtraJump`)，不受燃料耗尽阻断；重做背包倾角、双喷口 2×2 火焰喷流与微震。 |
| 可操控方向冲刺 | **双击左 / 右**（14 tick 窗口）；阿斯塔特可同时按住 **上 / 下** 调整斜向冲刺角度 | 阿斯塔特、终结者 | 仅在无聊天/UI/坐骑/机甲/受控状态生效；冲刺触发时压制原版冲刺饰品避免叠加异常。命中敌人赋予一次短暂 14 tick 接触无敌缓冲。 |
| 俯冲落地冲击 | 真正离地（≥4 tick 且未站在平台/地面）时 **按住下 + 按跳跃** | 阿斯塔特、终结者 | 站木平台按 `下` 穿透不会误触；空中按住 `下` 穿过平台也不会误触；必须主动在空中按 `下 + 跳跃`。下落过程可用左/右微调落点；松开 `下` 可落于木平台，按住 `下` 可穿透木平台直击地面。 |

### 数值与阿斯塔特 / 终结者差异
- **喷射燃料 `ThrusterFuel`**：上限 `100`；地面回复快（阿斯塔特 `1.05/t`，终结者 `0.78/t`），空中回复慢（`0.45/t` / `0.32/t`），消耗后有短暂回充延迟（24~30 tick）。
- **阿斯塔特动力甲**：保留轻盈二段跳；方向冲刺耗能 `45`、冷却 `68t`（~1.13s）、支持上/下斜向推进、冲刺基础伤 `42`（吃近战加成，附加地狱火）；俯冲耗能 `50`、冷却 `120t`（2.0s）、按落差缩放基础伤 `58~102` + 双侧热能地面余波。单次腾空可流畅打出 **跳跃 → 二段跳 → 空中冲刺 → 俯冲落地**（45+50=95 燃料）。
- **终结者重甲**：保留沉重感与每 15 秒一次的铁光环格挡（不赋予轻飘二段跳），背甲绘制骨金哥特式双排气反应堆与铁光环背饰；重装短冲耗能 `55`、冷却 `105t`（~1.75s）、基础伤 `92` + 高击退 + `Electrified`；终结者重压震地耗能 `65`、冷却 `150t`（2.5s）、按落差缩放基础伤 `125~195`、高破甲（28）与更宽电弧震波。

### 穿戴动画四阶段（2×2 粗像素 + 复用现有贴图分层）
1. **分件扣合 — 腿甲与胸甲（tick 1~20）**：临时隐藏原版腿甲，驱动真实 `ArmorLeg` 贴图向上/向内扣合并配膝部钳口闪光；复用 `ArmorBody` 胸甲与肩甲槽向胸口闭合，触发暗金焊缝闪光与 `Servo`/`Lock` 音效。
2. **分件扣合 — 背包与头盔（tick 14~30）**：背包（阿斯塔特复用 `FieldArt.Get("Thruster")`，终结者为骨金反应堆背甲）从背后滑入锁死；头盔槽在下降前显示深色底衬兜帽（无“无头帧”穿帮），随后真实 `ArmorHead` 从上方气动下降扣紧领环。
3. **目镜点亮（tick 28~44）**：头盔锁死后先有 3 tick 熄灭暗镜，随后按贴图实测坐标（阿斯塔特 `x=26..35, y=12..13` 猩红目镜；终结者 `x=24..35, y=12..13` 冰青目镜）点亮并扫过一道 2px 高光学眩光，同时渐亮头盔照明；常态下亦保持清晰自发光目镜。
4. **冷雾泄压（tick 35~56/64）**：从背甲排气口与领口喷出 2×2 像素冷雾气团与稀疏云雾粒子（遵守 `BattleEffects.Reduced` 减闪），终结者额外释放一次铁光环检测光环。

### 兼容与防误触边界
- **调试飞行（UFO 坐骑）与任意坐骑 / 机甲**：`Player.mount.Active` 或 `WalkerPilot.Model != Order.None` 时，自动禁用方向冲刺、俯冲和主动喷流，若中途上坐骑/机甲会立即取消当前机动；驾驶无畏/骑士时自动隐藏本模块所有绘制层。
- **输入框 / UI / 受控 / 液体 / 死亡 / 切世界**：打开聊天、牌子、箱子、全屏地图、失焦、被石化/冰冻/蛛网/抓钩/绳索、倒置重力、深水游泳均受保护，不会误触或卡死在俯冲态（俯冲另有 56 tick 最大下落保险）。
- **减闪与性能**：全部绘制层与弹体读取 `BattleEffects.Reduced` / `BattleEffects.Flash` / `BattleEffects.Options.CameraImpulse`，无全屏闪烁、无时间停顿、专用服务器（`Main.dedServ`）零客户端绘制。
- **旧版回滚开关**：`PowerArmor.ClassicMode = true` 即可一键回退至 1.0.0 经典纯二段跳与静态外观；所有原始 PNG 贴图均未改动。

---

## 3. 多人联机处理与需集成的协议入口

- **伤害与弹体同步**：`ThrusterDashWake`、`ThrusterSlamWave`、`ThrusterGroundRipple` 均只在操作者本地端（`Player.whoAmI == Main.myPlayer`）生成标准友方弹体，由 tModLoader 原生同步给服务端及其他客户端，天然避免重复伤害与权限越界。
- **远端视觉动作同步（PacketKind 80）**：已在 `Warhammer40kMod/Common/Systems/SuitOrders.cs` 中按约定实现 `FieldOrders.ReceiveArmor(BinaryReader reader, int sender)`（服务端逐项校验玩家存活、实际穿戴的 `Suit` 归属、受控/坐骑/机甲状态、方向向量与落差比例有限性后再转发其他客户端）。
- **整合者仅需在 `FieldOrders.cs` 的 `Receive` 中增加 1 行分发**：
  - 在读取 `var kind = (PacketKind)reader.ReadByte();` 后（或分别在 Server 与 MultiplayerClient 分支中）加入：
    ```csharp
    if (kind == (PacketKind)80) { ReceiveArmor(reader, sender); return; }
    ```
  - 说明：即使尚未接入该分发，单人模式与多人伤害/二段跳均完全正常；接入后联机队友可精准看到彼此的穿戴动画、方向冲刺残影与俯冲落地震击特效。

---

## 4. HUD 可用状态接口（供整合者直接读取）

通过 `player.GetModPlayer<PowerArmor>()` 可直接读取以下公开只读属性（无分配、每帧已同步）：

| 属性 | 类型 | 含义 |
| --- | --- | --- |
| `WearingPowerArmor` / `IsAstartes` / `IsTerminator` | `bool` | 是否穿着完整动力甲及套装类型 |
| `ThrusterFuel` / `ThrusterFuelRatio` | `float` | 喷射燃料当前值（`0..100`）与归一化比例（`0..1`） |
| `DashCooldown` / `DashCooldownMax` / `DashCooldownRatio` | `int` / `float` | 方向冲刺剩余冷却 tick、上限与冷却比例 |
| `DiveCooldown` / `DiveCooldownMax` / `DiveCooldownRatio` | `int` / `float` | 俯冲落地剩余冷却 tick、上限与冷却比例 |
| `CanDashNow` / `CanDiveNow` / `ThrusterLockedOut` | `bool` | 冲刺/俯冲当前是否可用，或因坐骑/机甲/受控锁定 |
| `IsDonning` / `DonningProgress` | `bool` / `float` | 穿戴动画进行中与进度（`0..1`） |
| `IsDashing` / `IsDiving` / `IsJumpJetActive` / `IsThrusterActive` | `bool` | 当前机动状态标志 |
| `IronHaloReady` / `IronHaloCooldownTicks` / `IronHaloChargeRatio` | `bool` / `int` / `float` | 终结者铁光环就绪状态、剩余冷却 tick 与充能进度（`0..1`） |
| `PowerArmor.ClassicMode` | `static bool` | 可选回滚开关（默认 `false`） |

---

## 5. 需合并的本地化文本与可选调试入口

### 本地化合并
- 请合并 `production/EmperorsWrath/armor.json` 中的全部键至 `zh-Hans_Mods.Warhammer40kMod.hjson` 与 `en-US_Mods.Warhammer40kMod.hjson`：
  - 更新：`Items.AstartesHelmet.SetBonus`、`Items.TerminatorHelmet.SetBonus`、`Manual.A4`、`Manual.B4`
  - 新增弹体名：`Projectiles.ThrusterDashWake.DisplayName`、`Projectiles.ThrusterSlamWave.DisplayName`、`Projectiles.ThrusterGroundRipple.DisplayName`
  - 新增 HUD 标签：`ArmorHud.Thruster`、`ArmorHud.Reactor`、`ArmorHud.DashReady`、`ArmorHud.DiveReady`、`ArmorHud.IronHaloReady`、`ArmorHud.IronHaloCharging`、`ArmorHud.Locked`

### 建议可选调试入口（交由整合者决定是否加入 `DebugPanel` / `WarhammerCommand`）
- 调试面板“穿甲重放”按钮（单人）：调用 `player.GetModPlayer<PowerArmor>().StartDonningSequence(suit, false)` 方便演示或录像检查穿戴四阶段。
- 配置/调试开关：绑定 `PowerArmor.ClassicMode` 以提供旧版外观/动作回滚选项。

---

## 6. 测试方法

1. **隔离编译验证**：在项目根目录执行 `python3 -B tools/build_local.py` 确认本模块零编译错误、零警告。
2. **单人穿戴动画与防打扰测试**：
   - 使用独立测试存档，按 `O` 领基础装备包（`/wh40k kit`）和额外护甲包（`/wh40k kit armor`）。
   - 穿齐阿斯塔特三件套：核对腿甲扣合 → 胸肩闭合 → 背包滑入 → 头盔下降（无无头帧）→ 猩红目镜点亮与眩光 → 冷雾泄压。
   - 保存退出重进世界：确认**不重播**穿戴动画；死亡复活后亦**不重播**。
   - 快速摘戴头盔（<2 秒）：确认不反复打扰；摘下超过 2 秒再穿齐或切换为终结者三件套：确认正常播放对应穿戴仪式（终结者为骨金背甲 + 冰青目镜 + 铁光环检测环）。
   - 穿戴时装头盔/染料：核对时装不被错误隐藏、染料正常生效。
3. **喷射机动、木平台防误触与战斗实测**：
   - 在双层木平台上站立按 `下` 穿透、空中按住 `下` 穿过平台：确认均**不误触**俯冲。
   - 空中按 `跳跃`：确认原二段跳正常且动态喷射背包 + 双喷流清晰可见；再尝试 **跳跃 → 二段跳 → 双击左/右（配合上/下）斜向冲刺 → 按住下+跳跃俯冲落地**，召怪（`/wh40k spawn chaos` 或 `legion`）核对冲刺冲击与落地主震击 + 双侧余波命中、无重复伤害、无穿墙伤害。
   - 切换终结者套重复冲撞与高空重压震地，同时验证受击时铁光环仍正常触发格挡。
4. **调试飞行 / 机甲 / 联机边界测试**：
   - 开启调试飞行（`/wh40k fly`）：确认 UFO 飞行期间双击方向与空中下+跳不会误触冲刺/俯冲。
   - 召唤并进入无畏/帝国骑士：确认动力甲图层完全隐藏、机动被禁用，离舱后恢复且不误播穿戴动画。
   - 在模组配置开启 `ReduceFlashes` 并调低 `CameraImpulse`：确认粒子/眩光显著收敛且无全屏闪屏。
   - 整合者接入 `PacketKind 80` 后，在独立双客户端联机核对双方互看穿戴、冲刺、俯冲特效与弹体命中无双倍伤害。

---

## 7. 已知限制

- 联机环境下，其他客户端看到队友的穿戴动画、方向冲刺残影与俯冲落地震击视觉依赖整合者在 `FieldOrders.cs` 接入 `PacketKind 80`（`ReceiveArmor`）；未接入前仅影响远端队友视觉呈现，不影响伤害同步与单人体验。
- 穿戴动画中的胸甲闭合效果在复合 `ArmorBody` 上以叠加壳片方式呈现以保证持握武器和原版手臂图层零穿帮；因此若玩家在穿戴动画进行中持续挥舞武器，手臂仍保持正常动作而不被隐藏。
- 本模块未新增 PNG 资源，背包与背甲完全沿用 `Assets/Field/Thruster.png` 与 2×2 粗像素几何绘制；如需未来为终结者补充独立 PNG 贴图，可直接替换 `SuitBackThrusterLayer.DrawTerminatorDorsalPack`。
