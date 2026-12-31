# 《泰拉沦陷》1.1.0 · `legions` 发布前修复交接文档

**修改范围（严格独占）**：仅改动 `Warhammer40kMod/Common/Doctrines/` 与 `Warhammer40kMod/Content/Doctrines/` 下的 6 个 C# 文件，未触碰 `FieldOrders.cs`、`WrathAccess.cs`、本地化或任何其他模块文件；未自行启动游戏客户端或修改测试探针。  
**隔离构建验证**：`python3 -B tools/build_local.py` — **0 errors, 0 warnings**（SHA-256: `83cbab734fbcbf11cabeea8593abae310723653fa8dc00eb7c2d1b5d449dbacd`）。

---

## 一、证据重审与实际弹道 Owner 核实

### 1. 弹道实际 Owner 确认
- **军团主动战技弹幕**（`DoctrineShockwaveProj`、`DoctrineLanceProj`、`DoctrineBladeProj`、`DoctrineZoneProj` 及 4 处子弹幕：死亡守望溅射、钢铁勇士落地爆、阿尔法干员狙击、暗黑天使/帝国之拳/黑色军团/阿尔法终爆）：
  - 单人由本地玩家（`owner.whoAmI`）创建；多人由服务端经 `LegionNetOp.AuthorizedProjectile` 授权归属客户端以 `local.whoAmI` 创建并经原版 `SyncProjectile` 同步到服务端与其他客户端。
  - **结论**：全部军团友方弹幕的实际 `Projectile.owner` 均为**施法玩家（`0..254`）而非服务端（`255`）**；因此多人中 `ModProjectile.ModifyHitNPC` / `OnHitNPC` 仅在**归属客户端**执行，而 `GlobalNPC.OnKill` 仅在**服务端**权威执行。
- **帝国之拳金盾拦截的敌方弹幕**：
  - 敌方弹幕的 `Projectile.owner` 为**服务端（`255`）**。服务端对 `p.Kill()` 的调用会以 `p.owner == Main.myPlayer` 身份触发爆炸类敌弹的 `OnKill` 贴脸引爆，并额外发一次 `KillProjectile`。

### 2. `combat-review.md` 逐项复核与新增真实缺陷
| 编号 | 复核结论 | 额外发现的真实根因 |
| --- | --- | --- |
| **P0-1** | **确认真实** | 除 `CanAffectNpc` 拦截 `npc.life <= 0` 外，还存在三处同源问题：① 一击必杀时 `StrikeNPC -> checkDead -> OnKill` 先于 `OnHitNPC` 运行，导致 `LastArtStampTicks` 尚未打标、且 `OnHitNPC` 时 `target.active` 已变为 `false`；② `IsProvingGroundNpc` 误判 `npc.active`，濒死/已死靶场怪会漏过靶场过滤；③ 怀言者殉爆冲击波若再次施加 `Litany` 存在连锁无限殉爆风险。 |
| **P0-2** | **确认真实** | 归属客户端发轻量回执必须在 `ModifyHitNPC`（原版 `SendStrikeNPC` 之前，TCP 严格 FIFO）发送，才能保证服务端在 `MessageID.DamageNPC` 触发一击杀 `OnKill` 前完成 `LastArtStampTicks` 标记；同时 `Player.Heal` 在专用服调用不会同步客户端 `statLife`，需服务端校验 `_healBudget` 后经 S2C `HealNotify` 通知归属客户端回血。服务端绝不信任客户端传来的伤害/军团/阶位/治疗量。 |
| **P0-3** | **确认真实** | 专用服上 `Main.MouseWorld` 恒为 `(0,0)`；且对近战挥砍武器（`ItemUseStyleID.Swing`），起手帧 `Player.itemRotation` 指向后上方，不能机械套用 `itemRotation`，仅 `ItemUseStyleID.Shoot` 才直接使用 `itemRotation * direction`，近战应取面朝半球最近有效敌怪或 `UnitX * direction`。同时修正 `itemAnimation >= Math.Max(1, itemAnimationMax - 1)` 兼容高速武器与联机同步帧差。 |
| **P1-1** | **确认真实** | 另发现 **1.0.0 旧角色迁移缺陷**：`LoadData` 未判断 `tag.ContainsKey("selectedLegion")`，导致旧角色 `GetInt` 返回 `0`（`LegionId.DarkAngels`，未解锁军团）而非默认的 `Ultramarines (6)`。同时单人试用（`DebugUnlockAll`）期间击杀敌怪会污染 `_masteryXp`，且自动存档/非正常退出若未先关试用，会把锁定中的试用军团写入 `selectedLegion`。 |
| **P1-2** | **确认真实** | 多人客户端每帧重复计数并虚增终爆倍率，服务端 `KillProjectile` + `p.Kill()` 既发双包又导致爆炸类敌弹在玩家身前 54px 贴脸引爆；但多人客户端若完全不做本地碰撞抑弹，高延迟下会出现子弹穿盾打人，需将**权威计数与终爆倍率完全收归服务端**，同时在归属客户端做仅限本地的防穿盾消弹预测（不改倍率、不刷音效）。 |
| **P1-3** | **确认真实** | 圣血天使俯冲在多人服务端提前进入 `DivePhase=2` 并因客户端尚在地面直接早爆；瞬步军团端间落点错位；10 支位移军团均未防护坐骑/钩爪/反重力/滑轮/睡眠/坐姿/冰冻石化等状态；`FindSafeBlinkPoint` 在 `maxDist < 16` 时可能越过目标，且未避让熔岩。 |

---

## 二、源码实际改动清单

1. **[DoctrineTargetFilter.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineTargetFilter.cs)**
   - `IsProvingGroundNpc(NPC npc)` 移除 `npc.active` 限制，确保死亡/濒死靶场实体仍被可靠识别。
   - `CanAffectNpc(NPC npc, Player owner = null, bool allowDead = false)` 新增 `allowDead` 参数；`allowDead == true` 时放行 `npc.life <= 0` 与 `!npc.active`（仍严格校核 `npc.type > 0 && npc.lifeMax > 0` 及友军/城镇/无敌/小动物/假人/靶场）。
   - `CanGrantMastery(NPC npc)` 传入 `allowDead: true`，并额外拦截 `IsProvingGroundActive()`、雕像怪、`lifeMax <= 15` 与 `BattleOrigin.Test / Trial != 0`。

2. **[DoctrineCombatNpc.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs)**
   - `ApplyPrescience` / `ApplyTerror` / `ApplyLitany` 返回 `bool` 指示是否发生实质刷新（用于节流网络广播）；新增 `ApplySyncedMarks` 供客户端接收权威标记同步。
   - `OnKill`：怀言者殉爆改为调用 `CanAffectNpc(npc, allowDead: true)`；结算击杀精通/殉爆前立即清零 `LastArtStampTicks`、`LitanyTicks`、`LitanyDamage` 防止重复触发；服务端触发怀言者殉爆时调用 `dp.NoteLitanyDetonationServer()` 续期合法命中校验窗口。

3. **[DoctrineSystem.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineSystem.cs)**
   - 新增仅限专用服的内存会话缓存 `ServerSessionRecord`（按 `Player.name` 索引，上限 256，切世界/卸载时清空），在玩家断线与关键状态变更时记录 `SelectedLegion`、`UnlockedMask`、带时间戳的 `CooldownTicks` 与 `MasteryXp[24]`，防重连清冷却与丢精通。

4. **[DoctrineNet.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineNet.cs)**（保持 `FieldOrders.LegionsPacketKind = (PacketKind)83` 与 `ReceiveLegions(BinaryReader, int)` 接口完全兼容）
   - C2S 新增：
     - `HitReport (4)`：仅传 `short npcIndex, short projIdentity`（4 字节；**不传伤害、军团、阶位、经验或治疗量**）。
     - `DiveImpact (5)`：圣血天使多人落地单次回报 `Vector2 impactPos`（**不传伤害或阶位**）。
     - `RestoreState (3)`：进服一次性附带 `ushort[24]` 精通经验（48 字节）。
   - S2C 新增/扩展：
     - `CastVisual (12)`：附带服务端解算的 `Vector2 resolvedDest` 与 `byte movementFlags`。
     - `SyncNpcMarks (14)`：向全体客户端同步 `PrescienceTicks / TerrorTicks / LitanyTicks`。
     - `HealNotify (15)`：仅向归属客户端发送服务端核准的治疗量（限 `1..42`）。
     - `ShieldIntercept (16)`：服务端向客户端同步帝国之拳金盾拦截计数与单次受击音效/火花位置。
   - `IsAllowedDoctrineProjectile` 开放为 `internal` 供服务端命中校验复用。

5. **[DoctrinePlayer.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs)**
   - **持久化与试用隔离**：
     - 修复 `LoadData` 旧存档迁移：`selectedLegion` 键缺失或不在 `UnlockedMask` 中时回落为 `LegionId.Ultramarines`。
     - 新增 `IsPermanentlyUnlocked(LegionId)`；将 `DebugUnlockAll` 改为属性，开启时记录 `_preTrialLegion`，关闭时自动清理临时阶位覆盖 `_trialRankOverride` 并将锁定中的试用军团还原并清瞬态。
     - `SaveData` 永不持久化试用中的未解锁 `SelectedLegion`、不持久化 `DebugUnlockAll` 与 `_trialRankOverride`。
     - `AwardMasteryServer` 在 `_debugUnlockAll || !IsPermanentlyUnlocked(id)` 时直接返回，彻底阻断试用期间及残留试用弹幕污染永久精通经验。
     - 新增 `SetDebugRankSinglePlayer`：试用中仅写入非持久化 `_trialRankOverride`；非试用时仅允许对已永久解锁军团提升阶位。
     - `OnEnterWorld` / `ServerHandleRestore` / `PlayerDisconnect`：进服一次性同步 `_masteryXp[24]`（严格校验 `_restoredOnServer` 单次生效、仅合并已解锁位经验、与服务端会话缓存取 `Math.Max` 并在服务端经验更高时回补客户端）；`ClientReceiveMastery` 改为 `Math.Max` 永不倒扣存档精通。
   - **多人权威命中校验与防刷**：
     - 每次 `ServerHandleCast` 记录服务端权威 `_castLegion / _castDamage / _castWindowTicks / _castHitReportsRemaining(32) / _castMasteryXpRemaining(24)`；新增零 GC 环形缓冲 `_serverProjs[24]` 与 `_hitDedupe[32]`。
     - `ServerHandleHitReport` 仅认服务端实际存在（或 20 帧内刚消亡）的该玩家名下 `Doctrine*Proj`、校验 `projLegion == _castLegion`（或服务端授权的怀言者殉爆窗口）、用 `npc.Hitbox.ClosestPointInRect(projCenter)` 校核空间合理性、按弹幕类型做 `(projIdentity, npcIndex)` 去重冷却（`Shockwave/Lance` 120 帧、`Blade` 14 帧、`Zone` 18 帧），完全使用服务端军团/阶位/伤害/预算结算精通、圣血回血与标记广播。
     - 鲜血鸦 `ExecuteLegionChoreography` 施加 `Prescience` 后在服务端广播 `SyncNpcMarks`。
     - `HealFromArt` 与 `OnDoctrineKillServer`（吞世者击杀回血）统一走服务端 `_healBudget` 限额 + `HealNotify` 同步。
     - 服务端对 `SelectRequest` 增加 6 帧节流与同军团早退。
   - **专用服禁鼠标（P0-3）**：
     - `ResolveZealDirection()`：单人读 `Main.MouseWorld`；专用服绝不读鼠标，`Shoot` 武器取 `itemRotation * direction`，近战/其他武器取面朝半球最近有效敌怪方向或 `Vector2.UnitX * Player.direction`。
   - **位移安全与多人同步（P1-3）**：
     - 新增 `CanPerformDisplacement()` 统一检查 `mount.Active`、`grappling[0] >= 0`、`gravDir != 1f`、`pulley`、`sleeping`、`sitting`、`CCed/stoned/webbed/frozen/tongued/shimmering` 及机甲驾驶状态；不满足时安全跳过冲刺/瞬步/起跳，原地或朝瞄准方向正常释放攻击弹幕；冲刺/俯冲中途状态变非法时立即取消。
     - `FindSafeBlinkPoint` 改为 12px 步进、修正 `maxDist < 16` 越界、检测包围盒四角边界并避开熔岩（除非 `lavaImmune`）。
     - 暗鸦/午夜/鲨人瞬步由服务端经 `CastVisual` 下发精确 `resolvedDest` 与 `movementFlags`，客户端对齐落点。
     - 圣血天使多人改为服务端单次 `_mpDivePending` 窗口（75 帧超时兜底）+ 归属客户端落地回报 `DiveImpact`（服务端校验范围并单次消费，使用服务端 `_mpDiveDamage / _mpDiveRank` 生成冲击波）；单人/客户端俯冲落地检测增加最低 4 帧起坠保护防帧 0 误触。

6. **[DoctrineDebug.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineDebug.cs)**
   - `SetLegion` 在 `DebugUnlockAll == true` 时即使传入 `forceUnlock: true` 也不改写 `UnlockedMask`。
   - `SetRank` 改为调用 `dp.SetDebugRankSinglePlayer(id, rank)`。

7. **[DoctrineProjectiles.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs)**
   - 全部 4 类弹幕在服务端 `AI()` 与 `OnKill()` 调用 `DoctrineProjUtil.TrackOnServer(Projectile)` 注册服务端实弹轨迹。
   - `ApplyStandardModifiers`：单人在 `StrikeNPC` 前打 `MarkHitByArt`（及怀言者 `DoctrineZoneProj` 咒印），保证一击必杀可触发 `OnKill` 击杀精通/回血/殉爆；多人归属客户端在 `SendStrikeNPC` 前发轻量 `HitReport`。
   - `ApplyStandardOnHit`：单人走 `CanGrantMastery(allowDead: true)` 结算命中精通与圣血回血；怀言者仅 `DoctrineZoneProj` 施加 `Litany` 杜绝殉爆无限连锁；多人客户端仅保留视觉爆发与原版自动同步减益，精通/回血/标记全由服务端权威结算。
   - `DoctrineZoneProj.InterceptHostileProjectiles`：服务端/单人改为静默消弹（`ShotOrigin.Canceled = true`，`hostile = false; damage = 0; active = false; timeLeft = 0;` + 服务端单次 `MessageID.SyncProjectile` + `BroadcastShieldIntercept`），彻底消除 `p.Kill()` 贴脸引爆与双 `KillProjectile` 发包；多人客户端不改 `InterceptCount`、不刷音效，仅在归属端做防穿盾本地消弹预测；终爆倍率严格以权威 `InterceptCount`（钳位至 `cap`）计算。

---

## 三、实机 / 自动化回归建议覆盖断言

1. **濒死 / 击杀 / 一击杀精通与怀言者殉爆（单人 + 多人）**
   - 正常敌怪被军团技能**一击必杀**：单人与多人下均同时获得命中精通（+2/+5）与击杀精通（+8/+45），总计 +10（普通）/ +50（首领），且吞世者激活期内一击杀正确回血（多人下归属客户端 `statLife` 实际增加）。
   - 残血敌怪被军团技能击杀、或被军团技能命中后 4 秒内由普通武器补刀击杀：均正常触发击杀精通。
   - 怀言者「黑暗使徒焚咒阵」标记目标阵亡时正常生成殉爆冲击波，且殉爆冲击波击杀次级弱怪**不会**触发无限连锁殉爆。
   - 雕像怪、假人、城镇 NPC、小动物、演练怪（`BattleOrigin.Test`）及靶场目标（`ProvingGround.Trial != 0`）无论受伤、濒死或击杀均为 **0 精通、0 殉爆**。

2. **军团试用零污染与非持久化（单人）**
   - 开启试用（`WrathAccess.StartLegionTrial` 或 `/legion unlock`）→ 切换至未解锁军团（如黑色军团）→ 点击满阶/施放战技并击杀真实敌怪：
     - 断言 `UnlockedMask` 未新增任何位；
     - 断言 `_masteryXp`（含已解锁与未解锁军团）保持 0 增量；
     - 断言在试用未关闭时直接执行 `SaveData -> LoadData`，读回后 `DebugUnlockAll == false`、`SelectedLegion` 恢复为试用前已解锁军团、阶位恢复为真实 XP 对应阶位。
   - 1.0.0 无军团字段旧存档 `LoadData` 后断言 `SelectedLegion == LegionId.Ultramarines`（而非 `DarkAngels`）且开放 6 支初始军团。

3. **多人权威命中、标记同步与防作弊（双客户端 + 专用服）**
   - 午夜领主 `Terror`、鲜血鸦 `Prescience`、怀言者 `Litany` 命中/施放后，队友客户端与服务端均同步收到对应计时器；队友攻击受标记目标享受增伤/暴击，且非首领 `Terror` 敌怪碰撞队友时伤害降低 15%。
   - 圣血天使命中吸血、吞世者击杀回血在多人归属客户端真实回复 `statLife` 且单次施法不超过 30 / 42 上限。
   - 异常客户端伪造 `HitReport`（无实弹、超距目标、重复刷同一弹幕/目标、非当前施法军团）或重发 `RestoreState` 时，服务端全部静默拒绝，不增长经验/不回血/不降冷却。

4. **专用服禁鼠标（P0-3）**
   - 多人专用服下黑色圣堂开启圣誓后，使用枪械（`Shoot`）与近战剑（`Swing`）朝右侧/斜向攻击，断言追加圣剑剑气沿玩家实际攻击方向飞出，绝不飞向地图左上角 `(0, 0)`。

5. **帝国之拳金盾拦截（P1-2）**
   - 拦截敌方爆炸类弹幕（火箭/爆弹等）时，玩家在 54px 盾后 **0 自伤、无贴脸爆炸**。
   - 多人下拦截 1 发敌弹时仅计数 `+1`、仅播 1 次盾击音效，终爆倍率与实际拦截发数一致（不虚增至上限）。

6. **位移安全与多人落点同步（P1-3）**
   - 骑乘矿车/坐骑、钩爪挂墙、或反转重力（`gravDir == -1`）时释放圣血天使/暗鸦/午夜/鲨人/白疤等战技：不脱轨、不被钩爪拉扯、不顶天花板，且攻击弹幕仍正常施放。
   - 多人移动中释放暗鸦/午夜/鲨人瞬步：客户端落地位置与服务端生成的斩击/尖啸/巨颚位置一致，不穿实心墙、不瞬入熔岩。
   - 多人释放圣血天使俯冲：客户端完成上升与俯冲落地瞬间在落点引爆冲击波，不在起跳点半空早爆且只引爆一次。

7. **重连与跨世界持久化（P1-1）**
   - 角色在世界 A（或联机服 A）升至 II/III 阶并装备非初始已解锁军团后，断开重连同一服务器或带入全新前肉山世界 B（单人/多人）：
     - 断言 `SelectedLegion`、`UnlockedMask` 与 `masteryXp[24]` 完整保留，联机施法按真实 II/III 阶威能、冷却与形态执行；
     - 断言多人中获得新精通经验后本地原有高阶 XP 绝不被覆盖清零；
     - 断言冷却期间强退重连同一服务器无法重置冷却。
