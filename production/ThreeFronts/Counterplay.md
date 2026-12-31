# Counterplay（动力甲精确格挡 · 近战反击 · 八向矢量闪避）

对应《泰拉沦陷》1.2.0 · B 章补强（含 `Review-wrath.md` P1-8、P1-9、P2-10、P2-14 复核修复）。不新增图像/音频资产，保持 2×2 粗像素视觉与中英文模块一致。

## 1. 涉及文件

- `Warhammer40kMod/Common/Counterplay/CounterplaySystem.cs`：注册两个独立可绑定快捷键（`PowerParry` 默认 `X`，`VectorEvade` 默认 `Z`），封装 `Words.Text` 双语安全读取。
- `Warhammer40kMod/Common/Counterplay/CounterplayPlayer.cs`：核心 `ModPlayer` 状态机、tML 玩家伤害回调（`FreeDodge` / `ModifyHurt` / `OnHurt`）、敌人攻击来源校验（屏蔽环境/陷阱/自伤）、原生近战反击回调（`ModifyHitNPCWithItem/Proj`、`OnHitNPCWithItem/Proj`，允许训练假人体验视觉且不计战绩）、八向矢量闪避与瓦片碰撞约束、坐骑/机甲/受控/UI/死亡/断线保护及可测试接口。
- `Warhammer40kMod/Common/Counterplay/CounterplayNet.cs`：`partial class FieldOrders` 扩展，实现 `PacketKind` `91` 远端视觉同步（`ReceiveCounterplay`），含服务端穿甲/存活/载具/受控校验与按操作独立的防刷限频（闪避限频适配双次格挡返还 CD）。
- `Warhammer40kMod/Common/Counterplay/CounterplayDrawLayer.cs`：客户端专属 `PlayerDrawLayer`（`CounterplayBackLayer`、`CounterplayFrontLayer`），2×2 粗像素分层格挡弧光、窗口收缩标尺、破防裂括弧、反击倒计时与对角反击斩弧、八向闪避尾迹与擦弹光环；遵循 `BattleEffects.Reduced` / `Flash`，闲置零 draw call，专服不绘制。
- `Warhammer40kMod/Common/Counterplay/CounterplayHudSystem.cs`：客户端专属右下角自动隐藏暗金哥特 HUD 条（避开左上角战技/战术条、顶部中央等离子热量/防线横幅、左下聊天、底部 Boss 条及右上地图/血蓝），背包/UI/机甲/坐骑时自动让位。
- `Warhammer40kMod/Common/UI/KeyLabels.cs`：将 `PowerParry` 与 `VectorEvade` 纳入 `TrackedKeys`，统一跟踪键鼠与手柄改键及显式清空绑定状态。
- `Warhammer40kMod/Common/Players/PowerArmor.cs`：在 `JumpJets.CanStart`、`WantsDiveTrigger`、`CheckDirectionalDashInput` 中让位给进行中的精确格挡/矢量闪避，避免同帧抢占并空耗双方冷却与燃料。
- `production/ThreeFronts/Counterplay.json`：14 条扁平双语本地化键（不带 `Mods.Warhammer40kMod.` 前缀），与中英文 HJSON 保持一致。
- `production/ThreeFronts/Counterplay.md`：本交付文档。

## 2. 操作、按键与数值

仅在穿齐现有两套完整动力甲（阿斯塔特三件套 / 终结者三件套）时生效；避开原有 `O / K / G / V`、双击左右冲刺与空中下+跳俯冲。

| 能力 | 默认按键 | 阿斯塔特动力甲 | 终结者重甲 | 说明与防滥用 |
| --- | --- | --- | --- | --- |
| 主动精确格挡（`PowerParry`） | `X`（可改/可清空） | 窗口 `14t`（0.23s）；成功冷却 `36t`（0.60s）、无敌帧 `24t`；失误冷却 `96t`（1.60s） | 窗口 `16t`（0.27s）；成功冷却 `44t`（0.73s）、无敌帧 `28t`；失误冷却 `120t`（2.00s） | 上升沿触发，不可按住连发；无敌帧严格短于冷却，杜绝被动无敌。仅对真实敌对 NPC 攻击或敌对非机关弹体生效，拒绝地刺/岩浆/摔落/狱石/仙人掌/机关滚石/自爆/轨道自伤与 PvP，防止靠环境伤害白嫖反击、无敌与军团进度。成功格挡返还 `24t` 闪避冷却并开启近战反击。 |
| 格挡失败代价（`WhiffRecovery`） | 格挡窗自然结束未挡到攻击 | 破防恢复 `20t`（0.33s） | 破防恢复 `24t`（0.40s） | 破防期间移速 `-12%`、禁用格挡与闪避；若在此期间受击（且未被铁光环吸收），承受 **`+20%`** 额外伤害并立即打断破防态。中途被军团位移动作打断有效格挡亦按失误冷却结算，同步广播取消并保留冷却就绪提示。 |
| 近战反击机会（`Riposte`） | 格挡成功后任意近战攻击 | 窗口 `120t`（2.00s）；必暴击、`+55%` 源伤害、`+18` 破甲、`+35%` 击退、`+18%` 近战攻速、附带狱火 | 窗口 `135t`（2.25s）；必暴击、`+70%` 源伤害、`+28` 破甲、`+55%` 击退、`+12%` 近战攻速、附带电击 | 支持真近战物品与 `240px` 内近战武器弹体（排除喷射冲刺/俯冲震波与军团战技弹体，不抢刀）；原子单次消耗，经 tML 原生 `StrikeNPC` 结算，零重复伤害。允许在训练假人（`TargetDummy`）上触发反击视觉与暴击反馈，但不施加减益、不计入 `TotalRipostesLanded` 及任何军团/誓约战绩。 |
| 八方向短促矢量闪避（`VectorEvade`） | `Z`（可改/可清空） | 持续 `8t`、闪避窗 `6t`、速度 `13.5 px/t`（~6.5 格）、冷却 `72t`（1.20s） | 持续 `7t`、闪避窗 `5t`、速度 `11.5 px/t`（~4.8 格）、冷却 `96t`（1.60s） | 读取方向键量化为 8 向（无方向输入则沿朝向）；纯 `Player.velocity` + `Collision.TileCollision` 驱动（单 tick 位移 `< 16px`），启动帧不重复递减，**禁止传送与穿墙/穿门/穿实心块**；紧贴实心墙/地面启动时不空耗冷却。擦弹仅对真实敌人攻击消单次命中并给 `14t` 脱身无敌帧，不触发反击，不可借环境伤刷无敌。 |

### 与终结者原被动及既有系统的兼容

- **终结者铁光环（`PowerArmor.ConsumableDodge`）**：`CounterplayPlayer.FreeDodge` 按 tML 回调顺序早于 `ConsumableDodge` 执行。主动格挡或矢量闪避命中真实敌人攻击时，先由反制吞掉本次伤害并**保留铁光环不进入 15 秒冷却**；平时未格挡、破防期间或遭遇非敌人环境伤时，`FreeDodge` 返回 `false`，交由后续机制正常结算。
- **冲刺 / 俯冲 / 军团技互斥与独立冷却**：`PowerArmor` 在 `IsEvading` / `IsParryActive` 期间暂不触发双击冲刺、空中俯冲与二段喷射，避免抢占位移并同时扣除双方冷却/燃料；平时 `X` / `Z` 与动力甲冲刺/燃料、军团战技冷却完全独立互不影响。
- **保护边界**：聊天、牌子、箱子、NPC 对话、暂停/设置/改键菜单、全屏地图、背包、`Player.mouseInterface` 交互悬停、手册/调试/军团典籍界面均屏蔽按键；进入坐骑（含 `/wh40k fly` UFO）、无畏/骑士机甲、抓钩、滑索、受控、脱甲/切甲、死亡、复活、切世界、断线均即时清理临时状态（脱甲/切甲保留冷却防止刷 CD）。

## 3. 主集成接线与接口

### 网络包 91（`FieldOrders.cs` 接线）

- 实现文件：`Warhammer40kMod/Common/Counterplay/CounterplayNet.cs`（`namespace Warhammer40kMod.Common.Systems`）。
- 常量与签名：`FieldOrders.CounterplayPacket = (PacketKind)91`，`internal static void ReceiveCounterplay(BinaryReader reader, int sender)`。
- 主集成仅需在 `FieldOrders.cs` 的 `Receive` 中分别于 **Server**（`if (p.dead || p.ghost) return;` 之后）与 **MultiplayerClient** 分支各加 1 行：
  ```csharp
  else if (kind == (PacketKind)91) ReceiveCounterplay(reader, sender);
  ```
- 注：伤害与位移均走 tML 原生归属（本地端 `Hurt`/`StrikeNPC` 与位置同步），未接包 91 前单人与联机核心机制已可运行；接包 91 后联机队友可同步看到格挡弧光、破防、反击斩弧与八向闪避尾迹。

### 本地化合并

- 将 `production/ThreeFronts/Counterplay.json` 通过 `tools/wrath/merge_localization.py` 合并进双语 HJSON。合并前代码内保留一致回退文本，不会出现裸 key。

### 可测试公开接口

- `CounterplaySystem`：`ParryKeyLabel`、`EvadeKeyLabel`（动态响应改键与清空绑定）。
- `CounterplayPlayer`（通过 `player.GetModPlayer<CounterplayPlayer>()` 读取）：
  - 状态与比例：`WearingPowerArmor`、`IsAstartes`、`IsTerminator`、`ParryStage`、`IsParryActive`、`IsParryWhiffRecovering`、`ParryTicks`、`ParryWindowRatio`、`ParryCooldown`、`ParryCooldownRatio`、`CanParryNow`、`RiposteReady`、`RiposteTicks`、`RiposteWindowRatio`、`IsEvading`、`IsEvadeIframeActive`、`EvadeDirection`、`EvadeCooldown`、`EvadeCooldownRatio`、`CanEvadeNow`、`CounterplayLockedOut`。
  - 统计计数（非持久化，用于自动化校验）：`TotalParriesSucceeded`、`TotalParriesWhiffed`、`TotalRipostesLanded`、`TotalEvadesStarted`、`TotalEvadeGrazes`。
  - 可测试方法：`TryTriggerParry()`、`TryTriggerEvade(Vector2? explicitDirection = null)`、`ResolveEightWayDirection(left, right, up, down, fallbackFacing)`、`QuantizeToEightWay(raw, fallbackFacing)`、`ComputeBlockedEvadeVelocity(...)`。
  - 总开关与 HUD 接管：`CounterplayPlayer.Enabled`（默认 `true`）；若主集成决定将状态整合进 `TacticalHud`，可设 `CounterplayHudSystem.ExternalHudManaged = true` 关闭独立右下角条。

## 4. 复核修复与状态说明

本轮按 `production/ThreeFronts/Review-wrath.md` 完成 P1-8、P1-9、P2-10、P2-14（及联机闪避视觉限频）静态复核与定点修复：
- **P1-8（环境伤白嫖）**：`CounterplayPlayer.FreeDodge` 增加 `IsEnemyCombatAttack` 校验，精确格挡与矢量闪避无敌帧仅对真实敌对 NPC 或敌对非机关弹体生效，拒绝地刺/岩浆/摔落/狱石/仙人掌/机关滚石/玩家自爆/轨道自伤。
- **P1-9（训练假人反击）**：`IsValidRiposteTarget` 对 `NPCID.TargetDummy` 放行 `immortal` 检查；`CompleteRiposteStrike` 保留假人反击视觉与消费窗口，同时跳过减益且不递增 `TotalRipostesLanded`（不计战绩、不计军团/誓约进度）。
- **P2-10（移动冲突/取消同步/同帧递减）**：`PowerArmor` 在 `IsEvading || IsParryActive` 期间让位双击冲刺、俯冲与二段喷射；`CounterplayPlayer` 在被军团位移动作打断时补发 `SendCounterplayCancel()` 并置 `_parryWasCooling = true`；闪避启动帧跳过同帧 `UpdateEvadeMovement()` 并置 `Player.gravity = 0f`；`CounterplayNet` 将 `EvadeStart` / `EvadeGraze` 服务端限频由 `48t` 调整为 `36t` 避免双次格挡返还 CD 后丢包。
- **P2-14（键位追踪与交互防误触）**：`KeyLabels.TrackedKeys` 注册 `PowerParry` / `VectorEvade` 以同时跟踪键鼠与手柄改键/清空；`CounterplaySystem` 移除冗余单端同步；`CounterplayPlayer.ProcessTriggers` 补充 `Player.mouseInterface` 校验防止鼠标改键点击 HUD 误触。
- **中英文一致性**：核验 `Counterplay.json` 全部 14 条双语键与 `CounterplayHudSystem.cs`、`CounterplaySystem.cs` 及 `Localization/zh-Hans_Mods.Warhammer40kMod.hjson`、`en-US_Mods.Warhammer40kMod.hjson` 完全一致。
- **编译与实机测试**：按协作分工本轮不执行打包与 tML 实机启动，交由主集成统一汇总编译与实机/联机验证。

## 5. 测试建议（供主集成在完整包编通后实机验证）

1. **精确格挡与破防代价**：穿阿斯塔特 / 终结者套对敌按 `X`，验证 14t/16t 收缩弧光与格挡成功后开启 2.0s/2.25s 反击条；空按 `X` 核对进入破防态、移速略降、长冷却且破防期间挨打伤害 `+20%`。
2. **近战反击与防重复伤**：格挡成功后切换链锯剑/雷霆战锤/原版近战武器攻击，验证单次必暴击高破甲斩击与对角斩弧，确认后续命中不再重复触发，且远程枪械/冲刺震波不误吞反击机会。
3. **终结者铁光环兼容**：穿终结者套（铁光环就绪）精准按 `X` 格挡，确认铁光环保持就绪；不按 `X` 挨打确认铁光环仍正常触发格挡并进入 15 秒冷却。
4. **八向闪避与防穿墙**：测试 8 个方向（含对角）按 `Z` 的短促位移与尾迹；紧贴 1 格厚实心墙、关闭的门、实心天花板与实心石地按 `Z` 向墙/地下闪避，确认零穿墙、贴墙不空耗冷却；站在木平台上按 `下+Z` 可穿平台下落并停在实心层。
5. **保护与联机**：在聊天框、牌子、箱子、背包、`O`/`K` 面板、`/wh40k fly` 坐骑、无畏/骑士机甲中按 `X`/`Z` 均无响应；脱甲/切甲不重置冷却；改键与清空绑定后右下 HUD 标签同步更新；开启 `ReduceFlashes` 核对亮度与弧段收敛；接包 91 后双端联机验证远端视觉同步且无双倍伤害。

## 6. 已知局限

- 本轮仅做源码静态核验与定点修复，未运行 tML、未打包、未执行实机/专服测试（交由主集成统一汇总编译与实机验收）。
- 精确格挡成功时不直接删除客户端侧敌方弹体，以避免联机弹体归属不同步；通过受控无敌帧、偏转弧光与近战反击回报体现反制收益。
