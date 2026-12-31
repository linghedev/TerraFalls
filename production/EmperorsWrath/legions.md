# 《泰拉沦陷》1.1.0 · B 章 `legions` 模块交接文档

模块负责人：`legions`  
独占目录：`Warhammer40kMod/Common/Doctrines/`、`Warhammer40kMod/Content/Doctrines/`  
双语增量文本：`production/EmperorsWrath/legions.json`（169 对扁平中英键，不含 `Mods.Warhammer40kMod.` 前缀）

---

## 1. 模块范围与交付概览

本模块交付实战可用的 **24 支军团特色主动战技、军团精通成长、进度解锁与哥特暗金像素选择界面 / 冷却 HUD**。本阶段不包含 24 套完整 NPC 据点或新音频/PNG 素材，全部视觉效果基于 Terraria 2px 几何像素原语与程序化军团纹章渲染，音效复用既有 `Assets/Sounds/*.wav`，并遵守 `BattleEffects` 的减闪、震屏和专用服务器保护。

### 激活条件与存档兼容
- **激活条件**：角色穿齐完整 **阿斯塔特动力甲三件套**（`PowerSuit.Astartes`）或 **终结者三件套**（`PowerSuit.Terminator`）后激活军团战技。终结者甲额外提供 **+22% 战技威能、-8% 冷却** 增幅。
- **自由切换**：同一角色可随时在军团典籍 UI 中自由切换已解锁军团；若在战技生效/突进期间强行切换，会清空当前姿态并强制保留不低于 2 秒的整备冷却，防止换军团卡刷新或叠加光环。
- **旧存档兼容**：1.0.0 旧角色载入时无军团存档字段，默认装备 **极限战士（Ultramarines）** 并自动开放 6 支初始军团；若载入已通关 9/9 的旧世界，会自动同步解锁全部对应进度军团并持久写入角色的 `UnlockedMask`（跨世界保留已得解锁）。

---

## 2. 真实操作与按键

| 按键 / 入口 | 默认键位 | 功能说明 |
| --- | --- | --- |
| `LegionArt` | **`G`** | 朝鼠标光标方向激活当前军团主动战技（不抢占 `O`、`V` 与跳跃） |
| `LegionCodex` | **`K`** | 开关哥特暗金像素风「阿斯塔特军团战技典籍」选择与精通界面 |
| 左下角冷却徽章 | 鼠标左键点击 | 穿齐动力甲（或冷却/生效期间）自动显示，点击可直接打开军团典籍 |
| `/legion` | 聊天栏指令 | 详见第 6 节单人调试与状态查询命令 |

### 输入与状态尊重
- 死亡、幽灵、受控（`CCed`）、禁物品（`noItems`）、驾驶无畏/帝国骑士机甲（`WalkerPilot.Model != Order.None`）、聊天/牌子/箱子/菜单输入、点击 UI 时均正确屏蔽施放。
- 死亡、重生、退世界、断线时清理所有瞬时突进/俯冲/连发队列与姿态，但保留角色冷却计时，避免重进清冷却。

---

## 3. 24 支军团战技、成长与解锁机制

### 精通成长系统（Rank I → II → III）
- 每支军团独立记录角色精通经验（持久化于 `DoctrinePlayer` 的 `masteryXp[24]`）。
- **阶位 I（0 XP）**：基础威能与冷却。
- **阶位 II（120 XP）**：战技威能 **+12%**，冷却 **-8%**。
- **阶位 III（360 XP）**：战技威能 **+25%**，冷却 **-16%**，穿甲 **+8**，并激活每支军团专属的三阶形态升级（如额外幻刃/火柱/炮弹/干员/冲击半径）。
- 仅真实敌怪命中与击杀（`DoctrineTargetFilter.CanGrantMastery`）可获取精通经验；**靶场目标、雕像怪、城镇 NPC、小动物、调试练习怪均不会产出任何精通经验**。

### 完整 24 支军团名单与战术架构（8 大战术引擎）

| # | 军团（中 / 英） | 阵营分类 | 主动战技 | 核心玩法与机制 | 解锁条件 |
| --- | --- | --- | --- | --- | --- |
| 0 | 暗黑天使 / Dark Angels | 忠诚 | 死翼等离子湮灭 | 立即排散 35 点等离子热量 + 高穿甲翠绿过载巨矛 + 沿线 3(4) 枚延迟引爆等离子球 | 任一防线胜利 或 骷髅王 |
| 1 | 白色伤疤 / White Scars | 忠诚 | 雷霆疾风突骑 | 高速水平无敌突进 + 疾风移跳增益 + 路径召唤 3(4) 道感电落雷光柱 | 任一防线胜利 或 克眼/邪恶首领 |
| 2 | 太空野狼 / Space Wolves | 忠诚 | 芬里斯霜狼猎杀 | 战吼突跃与攻移速加成 + 3(4) 道沿地形弹跳追猎的霜火狼牙 | 初始可用 |
| 3 | 帝国之拳 / Imperial Fists | 忠诚 | 铁拳金城壁垒 | 4.5s +24防御/免击退 + 随身金盾主动拦截摧毁敌方弹幕（上限12/16发），结束反震引爆 | 初始可用 |
| 4 | 圣血天使 / Blood Angels | 忠诚 | 红渴圣翼俯冲 | 二段金红圣翼腾空 → 朝光标高速俯冲砸地，大范围震波流血 + 命中吸血 + 近战加速 | 初始可用 |
| 5 | 钢铁之手 / Iron Hands | 忠诚 | 美杜莎铁躯超载 | 4.5s 义体超载（20%减伤/+10防御/免击退）+ 双侧悬浮伺服炮台自动索敌连射 | 死灵防线 或 骷髅王/机械首领 |
| 6 | 极限战士 / Ultramarines | 忠诚 | 马库拉格战术齐射 | 5s 圣典全伤+14%/暴击+10% + 中央破甲光束与两侧交叉汇聚火力（3/5束） | 初始可用（默认） |
| 7 | 火蜥蜴 / Salamanders | 忠诚 | 夜曲熔火封路 | 熔炉抗火护体 + 沿地形起伏依次喷发 5(6) 道持续火山火柱封锁通道（涂油+烈焰） | 初始可用 |
| 8 | 暗鸦守卫 / Raven Guard | 忠诚 | 影步闪击 | 安全穿墙检测瞬步闪现 + 减仇恨 + 双闪电爪贯穿走廊（必暴/高穿甲/流血） | 初始可用 |
| 9 | 帝皇之子 / Emperor's Children | 叛乱 | 完美音爆华彩 | 4.5s 完美节拍（+16%攻速/+15%移速）+ 3 段逐渐扩宽递增谐波音浪削甲震晕 | 守密者 或 裂隙防线 |
| 10 | 钢铁勇士 / Iron Warriors | 叛乱 | 铁血攻城弹幕 | 向光标走廊高抛齐射 6(8) 枚抛物线攻城迫击炮弹，落地阶梯爆破 + 灵液削甲 | 死灵/裂隙防线 或 机械首领 |
| 11 | 午夜领主 / Night Lords | 叛乱 | 诺斯特拉莫恐惧伏击 | 暗影突跃切入 + 恐惧尖啸 + 3(4) 段连锁午夜雷电，施加恐惧标记（易伤25%/减伤15%） | 裂隙防线 或 克眼+骷髅王 |
| 12 | 吞世者 / World Eaters | 叛乱 | 屠夫之钉狂怒连斩 | 5s 残血增伤血怒（最高+35%、击杀回血）+ 突进 3 段链锯旋风斩流血 | 嗜血狂魔 或 裂隙防线 |
| 13 | 死亡守卫 / Death Guard | 叛乱 | 疫病瘴雾阵线 | 地面铺设 3(4) 片扩张剧毒瘴云持续毒蚀 + 5.5s 恶心坚韧（18%减伤+生命再生） | 大不净者 或 裂隙防线 |
| 14 | 千子 / Thousand Sons | 叛乱 | 千子万变幻刃阵 | 周身凝成 6(8) 柄悬浮灵能弯刀星阵，蓄势后依次弧线追踪飞射并点燃暗影烈焰 | 万变魔君 或 裂隙防线 |
| 15 | 荷鲁斯之子 / Sons of Horus | 叛乱 | 矛头斩首突击 | 突刺跃进 + 海绿金芒贯穿矛头冲击楔，对首领与高血强敌额外 +35% 斩首伤害 | 击败3位首领 或 全3防线 |
| 16 | 怀言者 / Word Bearers | 叛乱 | 黑暗使徒焚咒阵 | 光标铭刻八芒混沌焚咒阵持续灼烧，被咒印标记的敌人阵亡时引发黑暗契约殉爆 | 裂隙防线 或 击败2位首领 |
| 17 | 阿尔法军团 / Alpha Legion | 叛乱 | 九头蛇镜像诡计 | 灵巧后撤闪避 + 留下 2(3) 名全息干员协同发射消音狙击光束，消散时 EMP 震爆 | 2条防线 或 击败2位首领 |
| 18 | 黑色圣堂 / Black Templars | 战团 | 绝不退缩圣誓 | 5s 圣誓（+22%全伤/+15%移速/免击退混乱）+ 圣剑横扫 + 后续 3(4) 次攻击追加圣剑剑气 | 虫巢防线 或 邪恶首领 |
| 19 | 灰骑士 / Grey Knights | 战团 | 泰坦净化圣焰 | 净化自身常见减益 + 银光护体 + 双环圣焰新星与 4(6) 道力场矛（对混沌/恶魔/首领 +40%） | 任一大魔首领 或 肉后+2防线 |
| 20 | 死亡守望 / Deathwatch | 战团 | 异形猎手特化弹药 | 速射 4(5) 发特化弹药（地狱火/海妖/龙息/复仇），对异形（虫巢/死灵）与首领 +30% | 泰伦暴君 或 死灵霸主 |
| 21 | 黑色军团 / Black Legion | 战团 | 掠夺者混沌裂天斩 | 光标处撕开黑金裂隙聚拢非首领 + 汇聚 5(7) 道黑曜魔爪刃 + 坍缩引爆高穿甲深渊奇点 | 击败4位首领 或 9/9通关 |
| 22 | 鲜血鸦 / Blood Ravens | 战团 | 灵能先知预判 | 智库先知波挂 6s 预判标记（受击+18%伤/+20%暴击）+ 向 3(4) 个最高血目标降下圣遗光柱 | 任一防线胜利 或 困难模式 |
| 23 | 鲨人战团 / Carcharodons | 战团 | 虚空暗鲨突袭 | 无声潜影突袭 + 锯齿虚空巨颚合拢撕咬流血，对 45% 血以下目标必暴且伤害 +50% | 虫巢防线 或 蜂王/困难模式 |

---

## 4. 多人安全与服务器复核（PacketKind 83）

本模块在 `Warhammer40kMod/Common/Doctrines/DoctrineNet.cs` 中以 `namespace Warhammer40kMod.Common.Systems` 下的 `internal static partial class FieldOrders` 实现 **PacketKind 83** 协议，遵循服务端权威模型：

- **消息号**：`FieldOrders.LegionsPacketKind = (PacketKind)83`
- **接收入口**：`internal static void ReceiveLegions(BinaryReader reader, int sender)`
- **子操作码（`LegionNetOp`）**：
  - `C2S`（服务端仅验证 `sender`，绝不信任客户端传来的伤害、冷却、解锁位或调试开关）：
    1. `SelectRequest (1)`：请求切换军团 → 服务端校验 `rawId < 24` 与解锁状态，必要时强制保留防刷冷却下限并广播。
    2. `CastRequest (2)`：请求施放战技（仅传 `aimX, aimY`）→ 服务端完整复核存活、未受控、未开机甲、穿齐动力甲/终结者甲、冷却归零、已解锁、有限且限距光标，按服务端公式计算伤害与冷却。
    3. `RestoreState (3)`：进服同步角色档案 → 服务端只允许延长冷却（绝不缩减），并合并世界解锁掩码。
  - `S2C`（严格限定客户端接收）：
    10. `SyncPlayerState (10)`：同步指定玩家的当前军团、解锁掩码、冷却、生效时长与精通阶位。
    11. `AuthorizedProjectile (11)`：与原 `FieldOrders.Friendly` 同款白名单授权发射，仅允许 4 种 `Doctrine*Proj` 类型且参数有限，由归属客户端生成并同步弹幕。
    12. `CastVisual (12)`：向全体客户端广播施法特效/音效/镜头震动，并通知归属客户端应用服务端核准的位移/瞬步/净化/排热。
    13. `MasteryNotify (13)`：服务端向对应玩家推送精通经验增长与晋升提示。

---

## 5. 靶场与城镇 NPC 防护

- 集中过滤器 `DoctrineTargetFilter.CanAffectNpc(NPC npc, Player owner)` 严格拦截：
  - `npc.friendly`、`npc.townNPC`、`npc.immortal`、`npc.dontTakeDamage`
  - 小动物（`CountsAsACritter` / `NPCID.Sets.CountsAsCritter`）、训练假人（`NPCID.TargetDummy`）、无害实体
  - **靶场实体**（`npc.GetGlobalNPC<BattleOrigin>().Trial != 0`）
- 全部 4 个 `Doctrine*Proj` 均重写 `CanHitNPC` 调用该过滤器；牵引（黑色军团）与标记（鲜血鸦/午夜领主/怀言者）循环同样全部通过该过滤器。
- 单人模式当 `ProvingGround.Range.Trial != 0`（靶场演练激活中）时，主动阻断军团战技施放并提示，彻底杜绝干扰等离子双目标分叉演练。

---

## 6. 调试接口与测试方法

### 对外程序接口（供 `DebugPanel` / `WarhammerCommand` / 自动化测试调用）
位于 `Warhammer40kMod.Common.Doctrines.LegionDebugApi`（所有状态修改方法严格限定单人模式，联机返回 `false`）：
- `LegionDebugApi.UnlockAll(Player player, bool enable = true)`
- `LegionDebugApi.ResetCooldown(Player player)`
- `LegionDebugApi.SetLegion(Player player, LegionId id, bool forceUnlock = false)`
- `LegionDebugApi.SetRank(Player player, LegionId id, int rank)`（`1..3`）
- `LegionDebugApi.TryCastActiveArt(Player player, Vector2? aimWorld = null)`
- `LegionDebugApi.ToggleUi()` / `OpenUi()` / `CloseUi()` / `IsUiOpen`
- `LegionDebugApi.GetSnapshot(Player player)` → 返回 `LegionStateSnapshot`

### 独立聊天命令 `/legion`
- 所有模式可用：`/legion ui`、`/legion status`、`/legion list`
- 仅单人模式可用：`/legion unlock`（开关全 24 支临时解锁）、`/legion cd`（清冷却）、`/legion set <0-23或英文Key>`（切换并解锁指定军团）、`/legion rank <1-3>`（设置当前军团阶位）、`/legion cast`（清冷却并向前试放）。
- 另外在单人模式打开军团典籍 UI 时，底栏右侧自带 4 个便捷调试按钮（`全解锁 / 清冷却 / 满阶 / 试放`），多人模式自动隐藏。

### 推荐测试清单
1. **未穿甲拦截**：脱下任意一件动力甲按 `G`，应提示需穿齐动力甲且不触发技能。
2. **穿甲与终结者对比**：穿齐阿斯塔特动力甲后左下角 HUD 出现，按 `K` 打开典籍检查中英文切换、720p/1080p/不同 `UIScale` 下无文字重叠或越界；换终结者套确认面板显示增幅与更短冷却。
3. **24 军团逐一实战验效**：单人执行 `/legion unlock` 后依次切换各军团并按 `G` 施放，验证圣血俯冲、暗鸦瞬步、火蜥蜴火墙、帝国之拳挡弹幕、千子悬浮追踪幻刃、黑色军团聚怪坍缩、鲨人斩杀巨颚等不同战术与动画。
4. **靶场与城镇隔离**：在城镇 NPC 旁及 `/wh40k duel` 期间测试按 `G` 与各类范围技能，确认城镇 NPC 零受伤、靶场零干扰。
5. **多人联机复核（需整合者接入 PacketKind 83 后测试）**：双客户端切换军团、释放战技，验证双方都能看到弹幕与特效、冷却无法通过断线重连清零、无法绕过解锁或穿甲限制。

---

## 7. 涉及文件清单

### 新建代码文件（均位于独占目录）
- `Warhammer40kMod/Common/Doctrines/LegionData.cs` — 24 支军团数据表、枚举、进度解锁与精通阶位规则
- `Warhammer40kMod/Common/Doctrines/DoctrineTargetFilter.cs` — 城镇/靶场安全过滤、穿甲检测、伤害与冷却缩放公式
- `Warhammer40kMod/Common/Doctrines/DoctrineText.cs` — 双语本地化读取、中英安全单行截断与多行自动换行
- `Warhammer40kMod/Common/Doctrines/DoctrineSystem.cs` — `LegionArt (G)` 与 `LegionCodex (K)` 按键注册
- `Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs` — 预判/恐惧/焚咒标记、击杀精通结算与黑暗殉爆
- `Warhammer40kMod/Common/Doctrines/DoctrineNet.cs` — `Warhammer40kMod.Common.Systems.FieldOrders` 分部类与 PacketKind 83 收发
- `Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs` — 存档持久化、24 军团战技编排、突进/俯冲/连发/姿态与多人客户端响应
- `Warhammer40kMod/Common/Doctrines/DoctrineEmblems.cs` — 24 支军团 2px 网格程序化哥特像素纹章
- `Warhammer40kMod/Common/Doctrines/DoctrineUI.cs` — 哥特暗金军团典籍界面（响应缩放+筛选+单人调试条）与左下角冷却 HUD
- `Warhammer40kMod/Common/Doctrines/DoctrineDebug.cs` — `LegionDebugApi` 与 `/legion` 命令
- `Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs` — 4 类共享可编程战技弹幕（冲击波、光矛、幻刃/炮弹、持续力场）
- `Warhammer40kMod/Content/Doctrines/DoctrineAuraLayer.cs` — 角色姿态绘制层（圣血光翼、铁手伺服炮台、黑堂十字等）

### 交接交付物
- `production/EmperorsWrath/legions.json` — 169 条双语本地化增量键
- `production/EmperorsWrath/legions.md` — 本交接文档

---

## 8. 整合者必接事项（Integration Checklist）

1. **【必须】接入 PacketKind 83 路由**（修改 `Warhammer40kMod/Common/Systems/FieldOrders.cs`）：
   - 在 `FieldOrders.Receive(BinaryReader reader, int sender)` 中，在读取 `kind` 后、进入 `Server` / `MultiplayerClient` 分支前（或在两个分支中同时）分发：
     ```csharp
     if (kind == LegionsPacketKind) { ReceiveLegions(reader, sender); return; }
     ```
   - `ReceiveLegions` 内部已自带 `Main.netMode == NetmodeID.Server` 与 `MultiplayerClient` 方向校验、`sender` 范围校验与异常保护。
2. **【必须】合并双语本地化文本**：
   - 将 `production/EmperorsWrath/legions.json` 的 169 个键合并入 `Warhammer40kMod/Localization/zh-Hans_Mods.Warhammer40kMod.hjson` 与 `en-US_Mods.Warhammer40kMod.hjson`（含 `Keybinds.LegionArt/LegionCodex`、`Projectiles.Doctrine*Proj` 与全部 `Doctrines.*` 键）。
   - 注意：合并前 `DoctrineText` 内置了核心 UI/消息回退文本，但 24 支军团的名称、战技描述与按键设置名需合并后完整显示。
3. **【可选推荐】接入现有调试面板与手册**：
   - 在 `DebugPanel` 的 Tab 0/1 增加按钮调用 `LegionDebugApi.ToggleUi()`、`LegionDebugApi.UnlockAll(P, ...)` 与 `LegionDebugApi.ResetCooldown(P)`。
   - 在《泰拉战地手册》或玩家指南中补充 `G`（释放军团战技）与 `K`（军团典籍）说明。

## 9. 已知限制与后续建议
- 多人模式下的 `PacketKind 83` 依赖整合者在 `FieldOrders.Receive` 中添加一行分发后生效；在未接入前，单人模式全功能已独立可玩。
- 隔离构建检查（`python3 -B tools/build_local.py`）与资产校验（`python3 -B tools/check_content.py`）均已 0 错误、0 警告通过；本模块未启动游戏客户端进行实机截图/联机压测，留待整合阶段统一验收。
