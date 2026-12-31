# 《泰拉沦陷》1.2.0 三线战役代码复核报告（Encounters Review）

复核范围：`production/ThreeFronts/BRIEF.md`、`Common/Chapters/*`、`Common/Combat/BattleOrigin.cs`、`Common/Systems/FieldOrders.cs`（含 `Crusade`/`Assault`/`SupportOrders`/`ProvingGround`）、`Common/Players/WalkerPilot.cs`、`Content/Items/Relics/Signals.cs`、`Common/Doctrines/*`、`Common/Oaths/*`、`Common/Counterplay/*`、`Content/NPCs/Bosses/*`、`Content/Trophies/*` 及相关 UI/命令入口。  
复核方式：纯静态代码审阅（未改主项目、未运行游戏、未启动额外 Agent）。

---

## 优先级总览

| 编号 | 优先级 | 类别 | 核心风险摘要 |
|---|---|---|---|
| R-01 | **P0** | 战场退出 / 时钟状态机 | `Away > 0` 时仍调用 `Advance(Scene)`，导致出圈可逃课 A 巨眼与 C 钻地，且与 `Commander._abandon`（136t vs 420t）脱节双判负 |
| R-02 | **P0** | 奖励与演练防刷 | 正式 A/C 战役未禁 `/wh40k god`，也无战中 Debug/Trial 污染标记，可开无敌/试用白嫖永久 `Victories` 与招牌武器 |
| R-03 | **P0** | 借机甲判定 / 战场退出 | C 章借用帝国骑士可被带离战场、受个人 `Refit` 阻挡且退场/断线/存档倒扣 35s 个人冷却、空投受阻仍永久吞次数 |
| R-04 | **P1** | A 幻镜可反制性 | 临近自毁的旧幻镜仍被高亮为金色反制目标、285 血易被召唤物/AOE 误杀、单镜补刷同侧重叠、联机无牵引者提示与 `JudgementColumn` 8 帧过短 |
| R-05 | **P1** | 联机同步与体验 | 联机通关仅地面掉 1 件招牌武器、客机预测 `Advance` 遇延迟包回卷重放震屏/音效、无 `BroodFang` 队友无法借机甲、外围 HUD 误弹撤离警告 |
| R-06 | **P1** | 奖励与演练防刷 | `OathValidator` 漏判章节演练、`VigilBeamProj` 漏加长光束白名单致联机誓约漏计、`Doctrine` 熟练度可借 Boss 无限杂兵与无敌刷取 |
| R-07 | **P1** | 阵地判定 / 战场流程 | `FindPost` 允许 ±12~14 格落差且无通视校验易落室内/深坑、围攻残余掉队怪无回拉致卡阶段、`Threat` 带入决战、死亡玩家客户端误显修炮 |
| R-08 | **P2** | 时钟异常 | 单人暂停时 `Main.GameUpdateCount` 仍自增导致 `OathCombatNpc` 8 秒归属窗过期；`/wh40k night` 可直接拉起正式黄昏防线 |
| R-09 | **P2** | 奖励刷取 / 同类自然怪联动 | 正式 A/C 无冷却且信标不消耗可反复刷 A 围攻军官材料；Boss 击杀与 `Commander.OnKill` 双播报；丛林自然 `TyranidWarrior` 跨 `Wave` 链接章节虫群 |

---

## P0（阻塞上线/必须修复）

### [P0] R-01：`Away > 0` 期间仍推进 `Advance(Scene)`，导致出圈逃课核心机制且与 `Commander` 退场时钟脱节

- **定位**
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs:266-318`（`Advance`、`PostUpdateEverything`）
  - `Warhammer40kMod/Common/Chapters/ChapterGaze.cs:67-93`（`Watch` 精确依赖 `GazeTick == 73` / `121`）
  - `Warhammer40kMod/Common/Chapters/ChapterSiege.cs:115-125`（`Surge` 精确依赖 `EruptionTick != 73`）
  - `Warhammer40kMod/Content/NPCs/Bosses/Commander.cs:200-211`（`_abandon > 135`）
- **可复现条件**
  1. **出圈逃课 A 巨眼与 C 钻地**：在 A/C 决战中，于 `GazeTick == 70`/`118` 或 `EruptionTick == 70` 时走出 `Scene.Center` 半径 `1540px` 外停留 4~5 帧再回圈；或将 Boss 拉在 `1560~2800px`（超出 `ChapterWorld.Radius = 1540`，仍在 `Commander` 的 `2920px` 追击范围内）作战并每 6 秒进圈重置一次 `Away = 0`。由于 `Scene = Advance(Scene)` 在 `if (p == null)` 之前无条件执行，而 `if (p == null) return;` 跳过了 `Watch()`/`Surge()`/`HoldTheLine()`，`GazeTick` 直接跨过 `73`/`121`（不锁点、不发 `JudgementColumn`），`EruptionTick` 直接跨过 `73`（不刷钻地虫与骨刺）。
  2. **团灭/撤离时钟脱节与双播报**：决战中全员阵亡时，`Commander.AI()` 在第 `136` 帧（2.26s）先执行 `BattleOrigin.Remove(NPC)` 并播报 `Campaign.Retreat`；但 `ChapterWorld` 卡在 `if (p == null)` 分支不检查 `Commander`，天空/BGM/HUD 继续空跑 4.7 秒，直到 `Away == 420`（7s）或队友中途回圈才再次触发 `Finish(false)` 并二次播报 `Chapters.Retreat`。
- **最小修复建议**
  1. 在 `ChapterWorld.PostUpdateEverything` 中先判定 `Ending` / `_slain` / `Nearest`，若 `p == null`：
     - 立即检查 `if (Scene.Phase == Act.Duel && Commander == null) { Finish(false); return; }`；
     - 不调用 `Advance(Scene)`（或仅推进 `Age` 而冻结 `Tick`/`GazeTick`/`EruptionTick`/`Breach`），防止关键帧被静默跳过。
  2. 在 `ChapterBoss.PreAI` 中，对 `InStory` 的 Boss 在其距离 `s.Center > Radius` 时向 `s.Center` 施加柔和回拉，并在 `Away > 0` 期间防止 `Commander` 提前于 `ChapterWorld` 独立公告退场（或将 `ChapterWorld` 全员死亡时的撤离上限与 Boss 退场对齐）。

---

### [P0] R-02：正式 A/C 战役未屏蔽 `/wh40k god` 且无战中调试污染标记，可白嫖永久通关位与招牌武器

- **定位**
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs:129-133`（`Start` 仅入场检查 `DoctrinePlayer.DebugUnlockAll`）
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs:214-230`（`Finish` 仅以 `won && !Scene.Practice` 结算奖励）
  - `Warhammer40kMod/Common/Players/DebugProtection.cs:13-43`（`DebugProtection.Active`）
  - `Warhammer40kMod/Common/Doctrines/DoctrineDebug.cs:27-70`（单人可随时通过 `K` 面板或命令开启试用/3阶/清冷却）
- **可复现条件**
  1. 单人开启 `/wh40k god` 后在地表右键 `ShiftingEye` 或 `BroodFang`，`Start()` 直接放行正式战役，玩家无敌通关获得永久 `Victories` 与 `VigilPrism`/`BroodMortar`。
  2. 单人正常开正式 A/C 战役后，在战中按 `K` 点「开启试用 / 满阶 / 清冷却」或按 `O` 点「无敌 / 满血 / 飞行」，击杀 Boss 后 `Finish(true)` 仍记录 `Victories` 并掉落招牌武器，`Commander.OnKill()` 亦写入 `Crusade.Defeated` 并掉落 Boss 材料。
- **最小修复建议**
  1. `ChapterWorld.Start` 在 `!practice` 时补充阻断 `player.GetModPlayer<DebugProtection>().Active`。
  2. 参照 `OathSystem`（`OathTracking.cs:105-115`），在 `ChapterWorld` 增加非持久化 `private bool _tainted;`（`ResetEncounter` 置 `false`）；单人 `PostUpdateEverything` 若检测到 `Main.LocalPlayer` 激活 `DebugProtection.Active` 或 `DoctrinePlayer.DebugUnlockAll`，立刻置 `_tainted = true` 并将当前在场 `Ours(n)` 的 `BattleOrigin.Test` 置 `true`（防 Boss 掉料与写 `Crusade.Defeated`）。
  3. `Finish(true)` 改为 `if (won && !Scene.Practice && !_tainted)` 才写 `Victories` 与掉落招牌武器。

---

### [P0] R-03：C 章借用帝国骑士判定存在带离战场、冷却互串与空投失败吞次数缺陷

- **定位**
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs:59-66, 155-177`（`ClearWorld`、`OnWorldUnload`、`BorrowWalker`、`RecallWalkers`）
  - `Warhammer40kMod/Common/Players/WalkerPilot.cs:127-132, 159-170, 190-240, 355-366`（`SaveData`、`PlayerDisconnect`、`Deploy`、`Leave`、`PostUpdate`）
- **可复现条件**
  1. **借机甲带离战场**：联机中队友留守 C 章圈内（或单人 7 秒 `Withdrawal` 内），玩家在 `Descent`/`Duel` 借出帝国骑士后用魔镜/晶塔传送至世界其他位置。`ChapterWorld` 从未检查 `_pilots` 是否仍在 `Nearby(p)`，玩家可满时长（45s）在世界任意位置白嫖终局骑士。
  2. **个人冷却误拦与误罚**：正式 C 章（`Scene.Practice == false`）中，`BorrowWalker` 调用 `pilot.Deploy(Order.Knight, false)`：
     - 若玩家刚在围攻阶段使用过个人机甲（`Refit > 0`），`Deploy` 会因 `Refit > 0 && !test` 拒绝借机；
     - 借机成功后，无论是正常退机、Boss 死后被 `RecallWalkers()` 强行 `Leave()`、联机断线（`PlayerDisconnect` 写入 `Crusade.RememberPilot`），还是保存退出（`OnWorldUnload` 未召回且未覆写 `PreSaveAndQuit`，`SaveData` 判定 `Model != Order.None && !_test`），都会强行施加/持久化 **35 秒（`Refit = 2100`）个人机甲冷却**。
  3. **空投受阻永久吞次数**：`BorrowWalker` 在 54 帧空投刚开始时即执行 `_issued.Add(p.name)`。若玩家在 0.9 秒空投期间走入低矮屋顶/树冠下或上坐骑，`Descent == 0` 时 `CanMount` 失败导致 `Leave()` 中止部署，但 `_issued` 未回滚，玩家整场再点仅提示 `Chapters.Spent` 彻底失去借机资格。
- **最小修复建议**
  1. `WalkerPilot.Deploy(Order order, bool test, bool loan = false)` 直接在 `Deploy` 内设置 `OnLoan = loan`；`Deploy` 校验改为 `if (Refit > 0 && !test && !loan)`；`Leave()`、`SaveData()`、`PlayerDisconnect()` 将 `OnLoan` 与 `_test` 同等对待（不覆盖/不持久化 `Refit`，`PlayerDisconnect` 同时清 `OnLoan = false`）。
  2. 在 `ChapterWorld.PostUpdateEverything` 遍历 `_pilots`：若玩家不再 `Nearby(p)` 且 `pilot.OnLoan && pilot.Model == Order.Knight`，立即 `pilot.Leave()` 并提示；新增 `PreSaveAndQuit()` 调用 `RecallWalkers()`。
  3. 将 `_issued.Add(p.name)` 延后至空投落地成功（或在 `WalkerPilot.PostUpdate` 的 `CanMount` 失败分支回调 `ChapterWorld.RefundLoan(Player)` 移除 `_issued`）。

---

## P1（高优先/实质影响玩法、公平或联机）

### [P1] R-04：A 章幻镜反制存在过期镜误导、易被误杀、同侧补刷与联机失同步风险

- **定位**
  - `Warhammer40kMod/Common/Chapters/ChapterGaze.cs:21-44, 53-115`（`Mirrors`、`Watch`、`JudgementColumn`）
  - `Warhammer40kMod/Common/Chapters/ChapterEffects.cs:178-205`（`Gaze`）
  - `Warhammer40kMod/Content/NPCs/Bosses/Retinue.cs:130-143`（`MirrorShard`）
- **可复现条件**
  1. **过期旧镜误导高亮**：`LordOfChange` 招式 0 召唤的 `MirrorShard` 在 `Age > 283` 自毁。`Mirrors()` 虽然忽略 `n.ai[1] > 151` 的旧镜并补刷 2 面新镜，但 `ChapterEffects.Gaze()` 对所有 `IsMirror(n)` 绘制青/金瞄准环（且仅检查 X 轴，漏查 `BeamHalfHeight` Y 轴）。玩家将巨眼引至一面变金的旧镜后，旧镜在第 121 帧前自毁导致破镜落空。
  2. **召唤物/AOE 误杀破坏反制**：`MirrorShard` 仅 `285` 血且无保护，而 `Mirrors()` 仅在 `GazeTick == 1` 检查一次。召唤师仆从、钢铁之手自动炮台、千子追踪刃或范围战技可在 2 秒聚焦期内轻易清光幻镜，导致整轮无法触发 `Breach`。
  3. **单镜同侧重叠**：若玩家右侧已有 1 面有效幻镜（`count == 1`），`for (int i = count; i < 2; i++)` 固定令 `direction = +1`，第二面镜仍刷在右侧。
  4. **联机牵引者不明与光柱判定偏短**：`ChapterScene` 未同步 `_gazer`，多人均见「对齐」提示却不知谁在牵引；追踪期每 5 帧同步一次 `Focus`，高速冲刺/闪避时客机对齐位置与服务端第 73 帧锁点易偏差；`JudgementColumn.timeLeft = 8`（133ms）远短于客户端绘制的 24 帧光柱（`121..145`），高延迟联机易出现视觉与伤害错位。
- **最小修复建议**
  1. 在 `ChapterWorld.Watch` 聚焦期（`GazeTick is > 0 and <= 121`），对章节 `IsMirror(n)` 锁住 `n.ai[1]` 上限（如 `Math.Min(n.ai[1], 150)`）或仅在 `ChapterEffects.Gaze()` 中高亮满足 `n.ai[1] <= 151` 且 Y 轴在 `BeamHalfHeight + n.height * .5f` 内的镜子；同时为章节幻镜在聚焦期提供高减伤或提高基础血量（如章节内 `lifeMax *= 3`），避免被自动炮台/召唤物瞬间误杀。
  2. `Mirrors()` 统计现有有效镜在玩家左/右的数量，优先在空缺侧补刷。
  3. `ChapterScene` 增加 `byte GazeTarget`（同步 `_gazer`），追踪期缩短同步间隔至 2~3 帧并在 `GazeTick == 72` 强制同步；`JudgementColumn.timeLeft` 增至 `14` 帧（已设 `CooldownSlot = ImmunityCooldownID.Bosses`，不会多段连伤）。

---

### [P1] R-05：联机同步与体验缺陷（单一掉落、演出回卷双播、无信标队友无法借机、外围 HUD 误弹）

- **定位**
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs:220-226`（`Finish` 仅 `Item.NewItem` 生成 1 件）
  - `Warhammer40kMod/Common/Chapters/ChapterNet.cs:33-63, 102-118`（`Receive`、`NetReceive`）
  - `Warhammer40kMod/Common/Chapters/ChapterEffects.cs:50-115`（`PostUpdateEverything` 的 `Cross` 与 `_prev` 边沿判定）
  - `Warhammer40kMod/Common/Chapters/ChapterHud.cs:71-89`（`Draw`）
- **可复现条件**
  1. **联机仅掉 1 件招牌武器**：2~4 人联机通关正式 A/C 章，地上仅掉落 1 把 `VigilPrism`/`BroodMortar`，与 `Crusade.Finish`（`Assault.cs:223-230` 每名参战玩家 `QuickSpawnItem`）不一致。
  2. **客机时钟微回卷导致双倍巨响/震屏**：客机每帧执行 `Scene = Advance(Scene)`，当客机领先服务端 1~2 帧越过 `435`/`216`/`GazeTick == 121`/`EruptionTick == 73` 后，收到略早帧的服务端周期 `Sync()` 将 `Scene` 回卷，下一帧 `ChapterEffects` 再次跨过阈值，重放音效、震屏与粒子爆发。
  3. **联机队友无 `BroodFang` 无法借机甲**：`ChapterNet.Receive` 校验 `player.HeldItem.ModItem is BroodFang`。多人开 C 章时未持该物品的队友同样收到 `ChapterHud` 登机提示，但无法触发借机。
  4. **联机外围 HUD 误弹**：`ChapterHud.cs:71` 仅在 `dist > 2450 && Away == 0` 隐藏。场内有队友（`Away == 0`）时，处于 `1541~2450px` 的玩家会看到冻结在 `7s` 的红色撤离警告；而当 `Away > 0` 时，全图任意距离（>2450px）的玩家都会弹出撤离警告。
- **最小修复建议**
  1. `ChapterWorld.Finish(true)` 改为遍历参与玩家（`!p.ghost && p.DistanceSQ(Scene.Center) <= Radius * Radius`）逐人 `QuickSpawnItem`（若均已离场则保底在 `Scene.Center` 掉 1 件）。
  2. `ChapterEffects` 为每个 `Mark + Phase` 记录已触发过的单次事件位掩码（及本轮 `Gaze`/`Eruption` 已播最高阶段），不因 `NetReceive` 1~3 帧回卷重复播放。
  3. 明确 C 章联机借机入口（要么为 `Nearby` 队友提供免持 `BroodFang` 的借机请求通道，要么 `ChapterHud` 仅在持有 `BroodFang` 时提示右键登机）。
  4. `ChapterHud` 调整可见与警告条件：距离 > 2450 时直接隐藏；在 `1540..2450` 之间仅当 `w.Away > 0` 才显示倒计时撤离警告，否则显示柔和的「战场方向」提示。

---

### [P1] R-06：誓约与军团熟练度的演练/联机/无敌隔离存在 3 处漏口

- **定位**
  - `Warhammer40kMod/Common/Oaths/OathData.cs:135-153`（`OathValidator.IsDebugOrTrialBlocked`）
  - `Warhammer40kMod/Common/Oaths/OathPlayer.cs:433-436, 1110-1113`（`ServerHandleHitReport`、`IsLongBeamProjectile`）
  - `Warhammer40kMod/Common/Doctrines/DoctrineTargetFilter.cs:40-50`（`CanGrantMastery`）
  - `Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs:859-864`（`AwardMasteryServer`）
- **可复现条件**
  1. **章节演练未阻断自然怪推进誓约**：单人开启 A/C 演练（`ChapterWorld.Scene.Practice == true`）期间，`IsDebugOrTrialBlocked` 漏查 `ChapterWorld.Scene.Practice`，演练现场游荡进入的自然怪仍可推进誓约进度。
  2. **联机 `VigilPrism` 远距命中誓约漏计**：`VigilBeamProj`（`ShouldUpdatePosition() => false`，射程 640~720px）未加入 `OathPlayer.IsLongBeamProjectile`，专服 `ServerHandleHitReport` 按 `440f` 距离上限直接丢弃 `440~720px` 处的命中报告，导致千子/阿尔法/血鸦等誓约在联机下漏计。
  3. **军团熟练度（Mastery XP）可借无限召小怪与无敌刷取**：`DoctrineTargetFilter.CanGrantMastery` 未排除 `origin.Master != 0 && !npc.boss`（而 `OathValidator.CanCountNpc` 已排除），玩家可在正式 Boss 战（含 C 章决战每 296 帧无限刷新的 `TyranidHormagaunt` 与 A 章无限 `MirrorShard`）无限刷战技 XP；且 `AwardMasteryServer` 未校验 `DebugProtection.Active`，单人开 `/wh40k god` 击杀自然怪可无风险刷满 3 阶熟练度。
- **最小修复建议**
  1. `OathValidator.IsDebugOrTrialBlocked` 补充 `if (Chapters.ChapterWorld.World is { Active: true, Scene.Practice: true }) return true;`。
  2. `OathPlayer.IsLongBeamProjectile` 补充 `|| projType == ModContent.ProjectileType<Content.Trophies.VigilBeamProj>()`。
  3. `DoctrineTargetFilter.CanGrantMastery` 补充 `if (origin.Master != 0 && !npc.boss) return false;`；`DoctrinePlayer.AwardMasteryServer` 在单人模式拦截 `DebugProtection.Active`、`Crusade.World.Sandbox` 与 `ChapterWorld.World.Scene.Practice`。

---

### [P1] R-07：阵地选点与围攻清理存在卡阶段、室内落点、`Threat` 残留与死亡误显修炮风险

- **定位**
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs:93-99, 135-140`（`FindPost`、`Start`）
  - `Warhammer40kMod/Common/Chapters/ChapterSiege.cs:37-50, 129-192`（`Occupied`、`Siege`、`HoldTheLine`）
  - `Warhammer40kMod/Common/Chapters/ChapterEffects.cs:167-176`（`Fort`）
- **可复现条件**
  1. **阵地落入封闭房屋或深坑**：`FindPost` 仅检查 `Crusade.Ground(..., rise: 12, drop: 14)`，允许阵地相对中心高低差达 ±192~224px 且不检查通视/顶棚。在山坡、矿洞口或 NPC 城镇房屋旁开战时，C 章炮台可能生成在屋顶/封闭房间内导致 `Gun()` 的 `CanHitLine` 全被墙体挡死，A 章左侧钟楼亦错位至室内/坑底。
  2. **围攻残余掉队怪卡死阶段**：`Siege()` 在 `Kills >= Quota` 后要求场内 0 个 `Ours(n)`（含 `TzeentchPinkHorror` 分裂的蓝妖）才进入 `Descent`，但缺乏类似 `Crusade.Fight()`（`Assault.cs:171`）的远距回拉逻辑，且 `Occupied()` 仅清理 >2016px 目标。一旦一只残余怪掉入 500~1900px 深的洞穴/坑道，HUD 卡在 `10/10` 直至 3 分钟 `SiegeLimit` 超时判负。
  3. **C 章 `Threat` 跨阶段带入决战**：`Enter(Act.Descent)` 清空围攻小怪但未重置 `Scene.Threat`。若围攻结束时 `Threat >= 80`，暴君出场首帧即带 `-20%` 减伤且双炮台在无怪压力下持续扣血。
  4. **死亡玩家误显绿色修炮提示**：`ChapterEffects.Fort` 未判 `!Main.LocalPlayer.dead && !Main.LocalPlayer.ghost`，玩家死在炮台 92px 内仍显示绿色修复条与绿十字（实际服务端 `Condition` 仅对 `Living(p)` 生效）。
- **最小修复建议**
  1. `FindPost` 限制 `Math.Abs(ground.Y - center.Y) <= 144` 并校验炮口点 `(ground - (0,44))` 非实心且与 `center - (0,44)` 间存在通视（或上方 8 格内无封顶实心瓦片）。
  2. `ChapterSiege.Siege` 对距离 `Scene.Center > 760px` 的 `Ours(n)` 增加柔和回拉，且在 `Kills >= Quota` 后每 24 帧检查残余 `Slot == 0` 单位，超过一定距离或长时间无法接战时清理或给予引导提示。
  3. `Enter(Act.Descent)` 将 `Threat` 归落至 `Math.Min(Scene.Threat, 44)`（或 `24`）。
  4. `ChapterEffects.Fort` 的 `repair` 条件补加 `!Main.LocalPlayer.dead && !Main.LocalPlayer.ghost`。

---

## P2（中低优先/边界硬化与平衡性）

### [P2] R-08：时钟异常 —— 单人暂停导致誓约归属窗过期；`/wh40k night` 可直接触发正式黄昏防线

- **定位**
  - `Warhammer40kMod/Common/Oaths/OathTracking.cs:155, 167, 207, 217`（`OathCombatNpc` 基于 `Main.GameUpdateCount` 计算 `CreditWindowTicks = 480`）
  - `Warhammer40kMod/Common/Commands/WarhammerCommand.cs:127-136` & `Warhammer40kMod/Common/Systems/Assault.cs:262-271`（`SetClock` 与 `DuskArmed`）
- **可复现条件**
  1. 单人启用 Autopause 或手动按 ESC 暂停：`Main.GameUpdateCount` 在暂停界面仍持续递增。玩家攻击敌人后暂停 >8 秒，恢复后敌人被 DoT（燃烧/流血/毒）跳死，`now - StampTick > 480` 判定过期，丢失本次誓约击杀计数。
  2. 单人预约黄昏防线（`DuskArmed == true`）后在 O 面板点击「切至夜晚」或执行 `/wh40k night`，`Main.SkipToTime` 使 `Main.dayTime` 翻转为 `false`，下一帧 `Assault.PostUpdateEverything` 立刻触发一场**正式**虫巢防线战，可绕过昼夜等待反复刷正式防线奖励。
- **最小修复建议**
  1. `OathCombatNpc.HitSlot` 改用每帧在 `PostAI` 递减的 `int RemainingTicks`（命中设 480，归 0 失效），彻底脱离 `Main.GameUpdateCount`，不受暂停与计时器溢出影响。
  2. `WarhammerCommand.SetClock` 切换昼夜后同步更新 `Crusade` 的 `_day = Main.dayTime`（新增一个 `internal void SyncClockEdge()`），避免调试跳时拉起正式黄昏战役。

---

### [P2] R-09：正式 A/C 零冷却可反复刷围攻军官材料、Boss 击杀双播报、自然虫群跨 `Wave` 突触链接

- **定位**
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs:214-230`（`Finish` 无冷却）、`Warhammer40kMod/Content/Items/Relics/Signals.cs:22`（信标不消耗）
  - `Warhammer40kMod/Content/NPCs/Bosses/Commander.cs:387-392`（`OnKill` 播报并写 `Crusade.Defeated`）
  - `Warhammer40kMod/Content/NPCs/Legions/Xenos.cs:98`（`Synapse` 仅比对 `BattleOrigin.Test`）
- **可复现条件**
  1. 持有不消耗的 `ShiftingEye` 开正式 A 章（通关后可跳过序幕），击杀围攻中必掉 `RunePlate`/`RageCog`/`Resonator` 的战帮军官后主动撤离 7 秒判负，`Finish(false)` 不设冷却，可零间隔无限刷战帮军官掉落。
  2. 正式击败 A/C 章 Boss 时，`Commander.OnKill` 播报 `Campaign.FelledChange`/`Campaign.FelledTyrant`（甚至 `Campaign.Complete`）并写入原版 `Crusade.Defeated`，下一帧 `ChapterWorld.Finish(true)` 再播报 `Chapters.Mended`/`Chapters.Relief`，造成双播报。
  3. 正式 C 章在丛林边缘开战时，自然刷新的 `TyranidWarrior` 与章节 `Wave == Mark` 小虫会通过 `Synapse` 互相提供减伤与加速（不导致误清理，但形成跨阵营增益串联）。
- **最小修复建议**
  1. 正式 A/C 结束时设置轻量冷却（如胜 900t、败 300t，演练 0t）。
  2. `Commander.OnKill` 在 `ChapterWorld.World.Active && ChapterWorld.World.Ours(NPC)` 时不重复播报 `Campaign.Felled*`（若设计允许章战兼计原版首领进度，则静默置位 `Defeated`）。
  3. `Xenos.cs:98` `Synapse` 补充 `n.GetGlobalNPC<BattleOrigin>().Wave == npc.GetGlobalNPC<BattleOrigin>().Wave`。

---

## 已核验无实质风险的基线项

- **1.1.0 存档与既有内容保留**：`ChapterWorld` 仅新增可选 `chapterWins`（0 时不写），`OathPlayer` 缺失键默认 0，`TrophyPlayer` 纯瞬态不落盘；左键原版 6 Boss / 3 防线 / 原有物品 ID 与按键均完整保留。
- **同类自然怪清理隔离**：`ChapterWorld.Mark` 固定置位 `0x8000`，与 `Crusade.Serial` 隔离；自然怪 `Wave == 0, Master == 0, Test == false` 不会被 `BattleOrigin.Clear` 误删；`TzeentchPinkHorror` 分裂出的 `TzeentchBlueHorror` 正确继承 `Wave` / `Test`。
- **世界保护与专服安全**：`VigilArt` / `BroodArt` / `ChapterEffects` / `ChapterHud` 均不修改地形、箱子、NPC 住所、游戏时钟或天气，不破坏 `SpriteBatch` 状态，无每帧堆分配；`PacketKind 90/91/92` 在 `FieldOrders.Receive` 均已正确路由，`Main.dedServ` 防护到位。
