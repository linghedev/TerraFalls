# 《泰拉沦陷》1.1.0 B 版战斗与系统独立复核报告

- **复核范围**：只读审查 `Warhammer40kMod/` 相对 `obj/emperor-baseline/Warhammer40kMod/` 的全部 1.1.0 B 变更及 `BRIEF.md`、`access.md`、`armor.md`、`arsenal.md`、`engines.md`、`legions.md`。
- **排除项**：按约定忽略正在集成中的 `FieldOrders.Receive` 路由接线与 `Localization/*.hjson` 合并。
- **总体结论**：无旧配方丢失、无重复生成伤害、无专用服绘制崩溃、无明显帧耗热点或位移穿墙；但存在 **5 项 P0** 与 **3 项 P1** 可直接复现的战斗失效/多人归属与同步缺陷（集中在 `legions`、`engines` 无畏空降、`armor` 冲刺弹体），建议集成合入前按优先级打小范围补丁。

---

## P0 · 必须修复（核心机制失效 / 专用服客户端状态误读 / 多人技能失效）

### P0-1. `DoctrineTargetFilter.CanAffectNpc` 拦截 `npc.life <= 0`，导致军团击杀精通永不触发、一击必杀零经验、怀言者殉爆成为死代码
- **位置**：
  - `Warhammer40kMod/Common/Doctrines/DoctrineTargetFilter.cs:21-46`
  - `Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs:91-127`
  - `Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs:69-70`
- **真实症状**：
  - tML 中 `GlobalNPC.OnKill(npc)` 在 `npc.life <= 0` 后调用；`ModProjectile.OnHitNPC` 亦在 `NPC.StrikeNPC` 扣血后调用。
  - `CanAffectNpc(npc)` 第 23 行判定 `if (npc == null || !npc.active || npc.life <= 0) return false;`。
  - 因此单人及多人下：① `DoctrineCombatNpc.OnKill:96` 的 `CanGrantMastery(npc)` 恒返回 `false`，击杀精通（普通 +8 / 首领 +45）**永不生效**；② 技能一击必杀目标时，`OnHitNPC:69` 的 `CanGrantMastery(target)` 也因 `target.life <= 0` 返回 `false`，整次击杀 **0 经验**；③ `DoctrineCombatNpc.OnKill:113` 的怀言者「黑暗使徒焚咒阵」死亡殉爆因 `CanAffectNpc(npc)` 恒为 `false` 而**永不触发**。
- **建议最小补丁**：
  - 为 `CanAffectNpc(NPC npc, Player owner = null, bool allowDead = false)` 增加 `allowDead` 参数，第 23 行改为 `if (npc == null || !npc.active || (!allowDead && npc.life <= 0)) return false;`。
  - `CanGrantMastery(npc)` 与 `DoctrineCombatNpc.OnKill:113` 传入 `allowDead: true`。

### P0-2. 军团弹幕命中归属、吸血、精通与 `DoctrineCombatNpc` 标记在双人联机全线失效
- **位置**：
  - `Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs:66-78, 117, 128, 132`
  - `Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs:67-127`
  - `Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs:885`
- **真实症状**：
  - Terraria/tML 联机中，玩家友方弹幕的 `ModProjectile.OnHitNPC` **仅在弹幕归属客户端**（`Main.netMode == NetmodeID.MultiplayerClient`）执行，专用服不执行。
  - `DoctrineProjUtil.ApplyStandardOnHit` 中：
    - 命中精通（第 69 行）与圣血天使命中吸血（第 76 行）均写了 `Main.netMode != NetmodeID.MultiplayerClient`，在双人联机下**恒不执行**。
    - `MarkHitByArt`（第 67 行）、午夜领主 `ApplyTerror`（第 117 行）、怀言者 `ApplyLitany`（第 128 行）、鲜血鸦 `ApplyPrescience`（第 132 行）均仅修改客户端本地 `DoctrineCombatNpc` 字段且无网络同步；服务端 `DoctrineCombatNpc.OnKill` 读到的始终是初始零值，导致联机下**吞世者击杀回血、击杀精通、怀言者殉爆全部失效**，且午夜领主/鲜血鸦减益对队友及服务端碰撞减伤（`ModifyHitPlayer`）均不生效；反过来 `DoctrinePlayer.cs:885` 在服务端施加的 `ApplyPrescience` 未同步给客户端，客户端射中目标时 `ModifyIncomingHit` 读不到该标记。
- **建议最小补丁**：
  - 在 `PacketKind 83`（`DoctrineNet.cs`）增加轻量 `HitReport`（C2S：仅传 `npcIndex` + `legionId`，服务端校验玩家 `ActiveArtLegion`/近期施放窗口、NPC 存活与 `CanAffectNpc` 后在服务端结算精通、`HealFromArt`、`MarkHitByArt` 并按需广播 `NpcMark` 给全体客户端同步 `PrescienceTicks`/`TerrorTicks`/`LitanyTicks`）；同时在 `DoctrinePlayer.cs:885` 施加 `Prescience` 后同步该标记。

### P0-3. 黑色圣堂「绝不退缩圣誓」追加剑气在专用服读取 `Main.MouseWorld`，方向恒指 `(0, 0)`
- **位置**：`Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs:1160-1172`
- **真实症状**：
  - 该逻辑在 `Main.netMode != NetmodeID.MultiplayerClient` 下执行，即包含专用服（`NetmodeID.Server`）。
  - 第 1168 行直接读取客户端全局量 `Main.MouseWorld`（专用服上恒为 `(0, 0)`），导致双人联机时黑色圣堂全部追加剑气一律朝地图左上角 `(0, 0)` 发射，而非玩家攻击方向。
- **建议最小补丁**：
  - 第 1168 行改为：单人用 `Main.MouseWorld - Player.Center`，专用服改用 `Player.itemRotation != 0f ? Player.itemRotation.ToRotationVector2() * Player.direction : Vector2.UnitX * Player.direction`（或复用施放时记录的朝向）。

### P0-4. 无畏机甲空中右键「空降震地」在双人联机客户端首帧被清零，耗电冷却却不急坠甚至不引爆
- **位置**：`Warhammer40kMod/Common/Players/WalkerPilot.cs:489-511, 680-693, 807, 840`
- **真实症状**：
  - 服务端 `Salvo()`（第 682-683 行）设置 `_dropSlam = true; _dropSlamTicks = 55;` 并 `Sync()`，但 `Sync()`（第 807 行）仅同步 `_dropSlam` 布尔位，未同步 `_dropSlamTicks`。
  - 客户端 `Receive()`（第 840 行）仅写 `_dropSlam = (flags & 1) != 0;`，此时客户端 `_dropSlamTicks` 仍为 `0`。
  - 下一帧客户端进入 `UpdateLocomotion(authority: false)`（第 489-511 行），因人在空中 `onGround == false`，直接命中第 507 行 `else if (--_dropSlamTicks <= 0 || Player.wet) _dropSlam = false;`——**客户端首帧即退出俯冲状态**。
  - 因联机中玩家位移由客户端主导，无畏失去 `velocity.Y = 16.8f` 急坠与俯冲特效；若缓慢下落超过服务端 55 帧超时，服务端同样放弃引爆，白耗 250 电量与 92 帧冷却。
- **建议最小补丁**：
  - 在 `WalkerPilot.Receive()` 第 840 行改为：`bool nextSlam = (flags & 1) != 0; if (nextSlam && !_dropSlam) _dropSlamTicks = 55; _dropSlam = nextSlam;`（并在 `UpdateLocomotion` 第 507 行仅在 `authority` 或 `_dropSlamTicks` 归零兜底时清除）。

### P0-5. 动力甲冲刺弹体 `ThrusterDashWake` 在双人联机存在被服务端提前 `Kill()` 的竞态
- **位置**：
  - `Warhammer40kMod/Common/Players/PowerArmor.cs:573-585`
  - `Warhammer40kMod/Content/Projectiles/ThrusterImpact.cs:66-70`
- **真实症状**：
  - `PowerArmor.StartDash` 先调用 `Projectile.NewProjectile(..., ThrusterDashWake)`（立刻发 `SyncProjectile`），再调用 `FieldOrders.SendArmorDash`（PacketKind 80）。
  - `ThrusterDashWake.AI()` 第 66-70 行在**所有端**（包括服务端）执行 `if (!armor.IsDashing && Projectile.timeLeft > 2) { Projectile.Kill(); return; }`。
  - 一旦服务端先收到 `SyncProjectile`（或因 1 帧状态偏差导致 `ArmorNetOp.Dash` 未通过 `CanUseThrusterAbilities` 或服务端 `DashTimer` 提前 1 帧归零），服务端会立刻 `Kill()` 该弹体并广播 `KillProjectile`，导致双人联机中阿斯塔特/终结者方向冲刺**直接失去碰撞伤害**。
- **建议最小补丁**：
  - `ThrusterImpact.cs:67` 仅在归属端做提前终止检查：`if (Projectile.owner == Main.myPlayer && !armor.IsDashing && Projectile.timeLeft > 2)`；同时 `PowerArmor.cs` 将 `SendArmorDash` 挪到 `Projectile.NewProjectile` 之前。

---

## P1 · 建议集成前修复（联机存档/状态异常与边界缺陷）

### P1-1. 多人进服未同步 `_masteryXp[24]`：联机军团战技锁死 I 阶，且获得经验时会清空存档精通
- **位置**：
  - `Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs:135-139, 274-289, 380-384`
  - `Warhammer40kMod/Common/Doctrines/DoctrineNet.cs:54-61, 185-191`
- **真实症状**：
  - 角色本地存档读取了 `_masteryXp[24]`，但 `OnEnterWorld` 发送的 `RestoreState` 只含 `selected / unlockedMask / cooldownTicks`，不含 `_masteryXp`。
  - 服务端 `_masteryXp` 全为 `0`，导致联机中 `ServerHandleCast` 永远按 **Rank 1** 计算伤害、冷却、穿甲与技能形态（Rank II/III 全部不生效）。
  - 更严重的是，服务端发放精通后触发 `ClientReceiveMastery`（第 383 行）直接覆盖 `_masteryXp[(int)id] = Math.Clamp(xp, 0, 9999);`（从 `0 + delta` 起算），**会把玩家本地已刷到 II/III 阶的存档经验覆盖回个位数**。
- **建议最小补丁**：
  - `RestoreState` 附带 24 个 `ushort`（48 字节，仅进服发一次），服务端按 `Math.Max(_masteryXp[i], Math.Clamp(loaded[i], 0, 9999))` 合并；`ClientReceiveMastery:383` 改为 `Math.Max(_masteryXp[(int)id], Math.Clamp(xp, 0, 9999))`。

### P1-2. 帝国之拳金盾拦截在多人客户端每帧重复计数/刷音效并虚增终爆伤害；`p.Kill()` 会贴脸引爆敌方爆炸弹
- **位置**：`Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs:1032-1051, 1071`
- **真实症状**：
  - 多人客户端不销毁 `p`（第 1044 行仅服务端/单人执行），在等待服务端 `KillProjectile` 到达的数帧内，同一发敌弹每帧都触发 `Projectile.localAI[1]++` 与 `Shield` 音效/粒子，迅速叠满上限（12/16），进而在归属客户端 `OnKill`（第 1071 行）将终爆倍率虚增至 `1.86×~2.18×`。
  - 单人/服务端直接对敌弹调用 `p.Kill()`（第 1048 行）会触发爆炸类敌弹（火箭/爆弹等）的 `OnKill` 爆炸逻辑，在玩家身前 54px 处贴脸引爆；且服务端第 1047 行已手动发 `KillProjectile`，随后 `p.Kill()` 会再发一次重复包。
- **建议最小补丁**：
  - 仅在 `Main.netMode != NetmodeID.MultiplayerClient` 执行拦截计数与销毁（音效/粒子仅单人或借 `p.active = false` + `NetMessage.SendData(MessageID.KillProjectile, ...)` 静默消弹而不调用 `p.Kill()` 触发爆炸，或在客户端用 `p.active = false` 避免同弹重复计数）；若需多人终爆倍率同步，将拦截次数写入 `Projectile.ai` 或取消客户端本地 `localAI[1]` 累加。

### P1-3. 军团位移战技在多人存在端间落点/起跳失步，且未防护普通坐骑、钩爪与反重力
- **位置**：`Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs:489-531, 665-735, 895-902, 1175-1209`
- **真实症状**：
  - **圣血天使俯冲**：服务端在 `ExecuteLegionChoreography` 立刻进入 `DivePhase = 1`（14 帧），客户端收到 `CastVisual` 后才起跳。由于客户端主控位移且有 RTT 延迟，服务端切入 `DivePhase = 2` 时常恰逢客户端尚在地面（`velocity.Y == 0`）或上升顶点，导致服务端提前在半空/原地生成冲击波，而客户端落地时无伤害。
  - **暗鸦/午夜/鲨人瞬步**：服务端先按旧 `Player.Center` 计算 `FindSafeBlinkPoint` 并生成弹幕，客户端收到 `CastVisual` 后又按客户端新 `Player.Center` 重算瞬步，移动中施放会导致角色落点与斩击/冲击波错位。
  - **坐骑/钩爪/反重力**：`DoctrinePlayer` 仅阻断机甲（`WalkerPilot`），未像 `PowerArmor`/`ThunderHammer` 那样检查 `Player.mount.Active`、`Player.grappling[0] >= 0`、`Player.gravDir != 1`。矿车/钩爪中施放瞬步会脱轨或被钩爪拉扯；反重力（`gravDir == -1`）下圣血天使 `-13.5f` 会先撞天花板再向空中下坠。
- **建议最小补丁**：
  - `CastVisual` 直接携带服务端算好的精确 `dest` 给客户端执行瞬步；圣血天使俯冲在多人下允许在 `CastVisual`/冲击点校验，或对骑乘/钩爪/反重力玩家跳过位移部分改为原地/朝目标释放攻击弹幕（与 `ThunderHammerSwing.cs:111-125` 策略一致）。

---

## P2 · 低优先级改进

### P2-1. `Bolter` 与 `Chainsword` 在 `CanUseItem` 硬写 `Item.useTime`/`Item.useAnimation`，抹除重铸攻速词缀
- **位置**：
  - `Warhammer40kMod/Content/Items/Weapons/Bolter.cs:51-65`
  - `Warhammer40kMod/Content/Items/Weapons/Chainsword.cs:54-65`
- **真实症状**：玩家将爆弹枪重铸为「虚幻/迅捷」等改攻速词缀后，首次使用进入 `CanUseItem` 会把 `Item.useTime` / `Item.useAnimation` 硬重置为 `16/16`（链锯剑重置为 `16/16`），永久覆盖该物品实例的词缀攻速修正。
- **建议最小补丁**：改用 `UseTimeMultiplier` / `UseAnimationMultiplier` 动态返回右键倍率（如爆弹枪右键 `0.25f` / `0.75f`），不直接覆写 `Item.useTime` 与 `Item.useAnimation`。

---

## 已复核无问题项（证据确认）

1. **旧版配方保留**：全量比对 `obj/emperor-baseline/Warhammer40kMod/Content/` 与新版 `Content/` 共 17 份配方文件，**0 条旧配方丢失或篡改**。
2. **单人/双人重复生成伤害**：已核验 `PowerArmor`（仅本地归属端生成）、`Arsenal`（`MassDetonation`、`ThunderImpact`、`ThunderArc` 均限 `Projectile.owner == Main.myPlayer` 且单帧命中窗口 + `localNPCHitCooldown = -1`）、`Engines`（`FieldOrders.Friendly` 服务端仅授权给归属客户端单次生成；`Inbound` 轨道自伤限 `Main.myPlayer == Caller && !_exposed`）、`Legions`（`SpawnDoctrineProjectile` 走服务端授权单次生成），**未发现重复伤害生成路径**。
3. **专用服客户端资源访问**：`SuitLayer`、`EngineVisualsSystem`、`SupportView`、`DoctrineAuraLayer`、`DoctrineUISystem`、`DebugPanelSystem` 均正确标记 `[Autoload(Side = ModSide.Client)]`；`BattleEffects` 与 `ArsenalFx` 均做 `Main.dedServ` 守卫（除 P0-3 的 `Main.MouseWorld` 外，未见专用服空引用或贴图/字体崩溃）。
4. **位移穿墙**：`PowerArmor` 冲刺/俯冲与 `WalkerPilot` 俯冲均通过原版速度积分与瓦片碰撞；`DoctrinePlayer.FindSafeBlinkPoint` 以 `16px` 步进检测 `20×42` 角色碰撞盒 `Collision.SolidCollision` 及 `WorldGen.InWorld(..., 12)`，不会穿透实心墙或世界边界。
5. **靶场隔离与帧耗**：`DoctrineTargetFilter` 与 `DoctrinePlayer` 完整拦截 `ProvingGround.Trial != 0` 与城镇 NPC/小动物/假人；`EngineVisualsSystem` 使用定长结构体对象池（96/56/20/20），`SuitLayer` 与 `ArsenalFx` 无每帧堆分配且遵守 `BattleEffects.Reduced` / `Flash`，无异常帧耗、无时间停顿或全屏频闪。
