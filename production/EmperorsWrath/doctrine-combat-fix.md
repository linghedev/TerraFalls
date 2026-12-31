# 《泰拉沦陷》1.1.0 · 军团战斗实机遗留修复交接文档

**修改范围（严格独占）**：仅改动以下 4 个允许文件，未触碰 `DoctrineUI.cs`、`DoctrineSystem.cs`、`DoctrineTargetFilter.cs`、`DoctrineCombatNpc.cs`、`FieldOrders.cs`、本地化、测试脚本或其他模块；完整保留 `legions-fix.md` 既有试用精通与联机安全修复，未运行实机客户端。  
**隔离构建验证**：`python3 -B tools/build_local.py` — **0 errors, 0 warnings**（`Warhammer40kMod.tmod` SHA-256：`2aac807d325e698dec2c9545cd0ce05f3eedb888826293c4586e2a951a166a80`）。

| 修改文件 | SHA-256 |
| --- | --- |
| `Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs` | `1e64d21412d4eb5cc5f6ec522e531140f3cea83a00a17fc1d7150c61d4512458` |
| `Warhammer40kMod/Common/Doctrines/DoctrineDebug.cs` | `c3f500aefebdf6ff82b1814fcb95269a9c32067fe0889595aac671dbd805adad` |
| `Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs` | `36bd1bb911a5871bd2d637594d2d6e2c1fd27783c8e829f3d23ef0fd855ab82b` |
| `Warhammer40kMod/Common/Doctrines/DoctrineNet.cs` | `785d8632da1298c18ff8b2ab453f58a982fb852b9f3568515322f10bcb61d78e` |

---

## 一、实机报告剩余缺陷修复明细

### 1. [P1-3] 黑色圣堂「绝不退缩圣誓」追加圣剑剑气兼容持握弹体武器
- **根因**：1.1.0 重制的阿斯塔特链锯剑（左键 `ChainswordSlash` / 右键 `ChainswordSawProjectile`）、撕裂者重链锯（`GreatCleave` / `ChainswordSawProjectile`）与雷霆战锤（`ThunderHammerSwing`）均通过持握弹体调用 `SetDummyItemTime(2)` 锁定 `itemAnimation = 2`，导致 `DoctrinePlayer.PostUpdate` 依赖 `itemAnimation >= itemAnimationMax - 1` 永久漏触发；且在专用服上，这些武器 `useStyle == Shoot` 但 `itemRotation` 在起手期指向肩后。
- **修复**（`DoctrinePlayer.cs`）：
  - 新增 `TryFindActiveHeldWeaponProjectile` 与 `IsHeldWeaponProjectile`：支持 `ChainswordSlash`、`HeldChain`（`ChainswordSawProjectile`/`GreatCleave`）、`ThunderHammerSwing` 以及原版/其他 Mod 持握近战弹体（长矛/短剑/钻头/`ownerHitCheck` 且位于玩家 180px 内），过滤召唤物/哨塔与军团自身弹体。
  - 尊重 `ModProjectile.CanDamage() == false`：雷霆战锤与撕裂者蓄力/腾空期间不提前消耗 `ZealCharges`，在进入有效挥砍/下砸帧的瞬间精准触发；链锯剑左键在有效斩击帧触发、右键持续锯切按 `_zealCooldown`（24 帧）节律触发。
  - 常规武器沿用攻击上升沿检测（`prevItemAnim == 0 || itemAnimation > prevItemAnim || itemAnimation >= itemAnimationMax - 1`），并限定 `HeldItem.damage > 0` 防止喝药/放方块消耗圣誓层数。
  - 扩展 `ResolveZealDirection(Projectile activeHeld)`：专用服优先取活跃持握弹体已同步的 `activeHeld.velocity` 作为真实瞄准方向，其次才对可见射击武器（`useStyle == Shoot && !noUseGraphic`）取 `itemRotation * direction`，最后回退至面朝半球最近有效敌怪或 `Player.direction`，绝不读 `Main.MouseWorld`。

### 2. [P1-4] 地面瞄低于胸口目标瞬步为 0（暗鸦守卫、午夜领主、鲨人战团）
- **根因**：玩家站立平地时脚底贴紧地砖，光标瞄准低于玩家中心（`dir.Y > 0`）的矮敌或下盘时，`FindSafeBlinkPoint` 第 1 步即因 `candidate.Y` 落入地板砖触发 `Collision.SolidCollision` 中止，导致 0px 瞬步（暗鸦直接空大）。
- **修复**（`DoctrinePlayer.cs`）：
  - 拆分 `IsBlinkBoxSafe`（四角 `WorldGen.InWorld(..., 12)` + `SolidCollision` + 非 `lavaImmune` 禁 `LavaCollision`）与 `HasSafeFloorWithin(center, maxDropTiles)`（仅检测玩家脚底宽度内缩 1px 的真实支撑列，遇到任意熔岩立即判不安全，支持实心砖与木平台）。
  - 重构 `FindSafeBlinkPoint`（12px 步进，小于 1 格砖宽防穿墙）：
    - 地面瞄下（`dir.Y > 0.001f && |dir.X| >= 0.15f`）且直步撞地时，先尝试沿当前高度水平贴地滑行（`slide`）；若遇单格地形台阶，仅在当前头顶（`current.Y - 16`）与目标格均无实心/熔岩遮挡且下方有实心支撑时允许 1 格抬升，彻底杜绝穿墙或穿顶。
    - 每步额外以 `Collision.CanHitLine(current, 4, 4, candidate, 4, 4)` 校验无穿墙隧道。
    - 地面起手且水平/向下瞄准（`startGrounded && dir.Y >= -0.2f`）时启用悬崖与熔岩坑保护：仅当候选点 8 格内有安全落脚点且下落路径无熔岩时才提交 `best`，既允许贴地/跨浅坑，又绝不会把玩家瞬步甩下悬崖或落入熔岩；空中瞬步与向上瞄准（`dir.Y < -0.2f`）保持原有自由度。
  - `ResolveClientBlinkDest` 复用 `IsBlinkBoxSafe` 与服务端落点校验保持一致。

### 3. [P2-1] 战斗中脱甲立即终止姿态、炮台、护盾与增益（保留冷却）
- **根因**：`PostUpdateEquips` 与 `PostUpdate` 在 `ActiveSuit == PowerSuit.None` 时未中止持续型战技，导致裸甲仍保留防御/减伤/增伤且钢铁之手伺服炮台与帝国之拳盾墙继续工作。
- **修复**（`DoctrinePlayer.cs`、`DoctrineProjectiles.cs`）：
  - `HasPowerArmor` / `IsTerminator` 改为实时调用 `DoctrineTargetFilter.DetectEquippedSuit(Player)`，消除跨帧缓存滞后。
  - 新增 `HasActiveCombatState()` 与 `CancelActiveStanceForArmorLoss()`：在 `PostUpdateEquips()` 与 `PostUpdate()` 中检测到 `ActiveSuit == PowerSuit.None` 时立即清零 `ActiveTicks`、`ActiveMaxTicks`、`CastAnimTicks`、`DashTicks`、`DivePhase`、`_mpDivePending`、`_burstRemaining`、`_turretTimer`、`ZealCharges`、`_zealCooldown`、`_healBudget`，**严格保留 `CooldownTicks`**（防脱甲刷冷却）；专用服同步调用 `FieldOrders.BroadcastLegionState(this)` 立即清理客户端光环与 HUD。
  - `DoctrineZoneProj.AI()` 中帝国之拳金城壁垒检测到持有者脱甲、离线或死亡/幽灵时静默消散（`damage = 0; active = false; timeLeft = 0`，不触发免费终爆，服务端发 `SyncProjectile`）。
  - `ServerHandleDiveImpact`、`OnDoctrineKillServer`、`ApplyClientAuthorizedMovement` 与 `PostUpdate` 全部战斗分支均增加 `HasPowerArmor` / `ActiveSuit != PowerSuit.None` 门控。

### 4. 防止未初始化按键引发 `GetAssignedKeys` 异常
- **修复**（`DoctrinePlayer.cs`）：`IsKeybindDown(ModKeybind bind, Keys fallback)` 增加 `bind == null` 防御与 `try/catch (KeyNotFoundException)`，同时保护 `bind.Current` 与 `bind.GetAssignedKeys()` 在新配置首帧尚未写入 `input profiles.json` 时安全回退至 `Main.keyState.IsKeyDown(fallback)`。
- **范围说明**：`DoctrineSystem.cs:27-28`（`ArtKeyLabel` / `CodexKeyLabel`）位于禁止修改范围，交由 UI/System 负责通道处理。

### 5. [P1-2] 复查：`/legion set` 不可写永久权限 + 试用结束后延迟命中零污染
- **已有修复复核**：`legions-fix.md` 已在 `AwardMasteryServer` 阻断 `_debugUnlockAll || !IsPermanentlyUnlocked(id)`，并在 `SaveData`/`LoadData`/`OnEnterWorld` 防止持久化未解锁军团与临时阶位。未重复改动。
- **补齐遗漏缺陷**：
  1. `DoctrineDebug.cs`：`LegionDebugApi.SetLegion` 移除 `dp.UnlockedMask |= 1u << (int)id`（保留方法签名兼容调用方），任何情况下都不再向永久 `UnlockedMask` 写入解锁位；`/legion set <id>` 改为传入 `forceUnlock: false`，对未解锁军团安全拒绝并提示锁定信息（需正式解锁或先开启单人试用 `/legion unlock`）。
  2. `DoctrinePlayer.cs`：`DebugUnlockAll` 由 `true` 切为 `false` 时无条件调用 `ClearTrialCombatResidue()`（涵盖试用已永久解锁的初始 6 军团时升满阶/刷新冷却的场景）：
     - 立即调用 `ResetTransientState()`（保留 `CooldownTicks`）；
     - 静默清理该玩家名下所有残留 `Doctrine*` 弹幕（避免试用期发出的延迟弹幕或终爆在关试用后命中已解锁军团并写入永久 XP）；
     - 清除 `Main.ActiveNPCs` 上属于该玩家的 `DoctrineCombatNpc.LastArtStampTicks` 与 `LitanyTicks`/`LitanyDamage`（避免试用期打标的敌怪在关试用后 4 秒内死亡污染永久精通或触发试用殉爆）。

### 6. 客户端与服务器方向、冷却及死亡边界复核
- **方向**：
  - `DoctrineNet.SendLegionCast` 增加客户端 `float.IsFinite` 拦截；`ServerHandleCast`、`CastVisual` 与 `ApplyClientAuthorizedMovement` 的朝向/位移矢量一一对应；黑色圣堂专用服方向优先走活跃持握弹体同步速度矢量。
- **冷却**：
  - 脱甲、死亡、重登、切换军团、关闭试用均不可清零或缩短 `CooldownTicks`；切换军团拦截扩展覆盖 `_burstRemaining > 0 || ZealCharges > 0`。
  - `UpdateDead()` 内 `CooldownTicks` 按正常帧率递减 1（不重置），并在死亡清空活跃状态时与 `OnRespawn()` 时由专用服广播 `BroadcastLegionState`，与服务端 `ServerSessionRecord` 墙钟计时保持一致。
- **死亡与幽灵边界**：
  - `UpdateDead()`、`OnRespawn()`、`PostUpdateEquips()`、`PostUpdate()`、`HealFromArt()`、`OnDoctrineKillServer()`、`ClientPlayCastEffects()`、`ClientReceiveSync()` 及 `DoctrineNet.ReceiveLegions(CastVisual)` 统一校验 `Player.dead || Player.ghost`；
  - 阿尔法军团全息干员（`DoctrineZoneProj`）在持有者死亡/幽灵后停止发射新狙击光束；帝国之拳盾墙在持有者死亡/幽灵时静默消散。

---

## 二、建议复测清单（交由测试负责人执行）

1. **P1-3**：黑色圣堂开启圣誓后，分别用阿斯塔特链锯剑（左键连斩 + 右键锯切）、撕裂者（左键蓄力释放 + 右键）、雷霆战锤（轻点 + 满蓄释放 + 右键跳砸）与常规枪剑攻击；验证单人及专用服均正常消耗 `ZealCharges` 并沿真实瞄准方向发射追加剑气，蓄力期不空耗、喝药/放方块不误触。
2. **P1-4**：暗鸦守卫、午夜领主、鲨人战团站立平地向胸口以下（如 `aim.Y = Player.Center.Y + 5`、`+18`）目标施放瞬步，验证正常贴地位移并命中；分别在 2+ 格高实心墙前、熔岩池前、> 8 格深悬崖边测试，验证不穿墙、不进熔岩、不跳崖。
3. **P2-1**：开启钢铁之手/帝国之拳/黑色圣堂/极限战士战技后立即脱甲，验证 `ActiveTicks` 归 0、防/减伤/增伤立即失效、炮台停火、盾墙静默消散、光环消失且 `CooldownTicks` 不被重置。
4. **P1-2**：未开启试用时执行 `/legion set DarkAngels` 验证 `UnlockedMask` 不变；开启试用后切换初始已解锁军团（如极限战士/火蜥蜴）升 3 阶施放延时弹幕/打标敌怪，立即关闭试用再击杀敌怪，验证延迟命中与击杀均 0 精通污染。
5. **按键与联机边界**：删除 `input profiles.json` 首次进世界无 `GetAssignedKeys` 异常；联机中施法后死亡/重生验证光环与护盾即时清理且冷却与服务端一致。
