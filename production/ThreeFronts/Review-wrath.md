# 《泰拉沦陷》1.2.0 · B《帝皇之怒》独立只读复核报告

> 复核范围：24 项军团战场誓约（`Common/Oaths/*`、`Common/Doctrines/*`、`Common/Systems/FieldOrders.cs`）、动力甲精确格挡与八向矢量闪避（`Common/Counterplay/*`、`Common/Players/PowerArmor.cs`）、三件战利品武器（`Content/Trophies/*`、`Common/Chapters/ChapterRewards.cs`）及对应的单人调试/防刷入口（`Common/Commands/*`、`Common/UI/*`、`Common/Combat/BattleOrigin.cs`、`Common/Systems/Crusade.cs`、`ProvingGround.cs`、`Common/Chapters/ChapterWorld.cs`）。  
> 复核方式：纯静态只读源码核验（对照 `tModLoader.xml` 1.4.4 生命周期约定），未修改源码、未运行游戏。

---

## 一、总体结论

整体框架结构清晰、主集成已完成包号 `91 / 92` 路由接线（[FieldOrders.cs:76-77](/Users/linghe/project/terraria/Warhammer40kMod/Common/Systems/FieldOrders.cs:76-77)）、K 面板 UI 接入（[DoctrineUI.cs:545-845](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineUI.cs:545-845)）、双语 HJSON 合并与 1.1.0 存档兼容。但独立复核发现了 **14 项确定性缺陷/漏洞**（其中 **6 项高优先级**）和 **6 项需实机/专服联机验证的假设**，集中分布在以下五个薄弱面：

1. **誓约回调顺序冲突**：`DoctrineCombatNpc.OnKill` 在 `OathCombatNpc.OnKill` 之前清零 `LastArtStampTicks` 和 `LitanyTicks`，导致战技补记回退路径完全成为死代码，并影响怀言者誓约与特长。
2. **专服联机与重登**：`OathPlayer.OnEnterWorld` 在专服不执行导致帝皇之子连杀在低血登录时误清零、且 `OnHurt` 不在专服执行导致瞬回漏判；`ServerHandleHitReport` 漏掉 `VigilBeamProj`、截断 `Gauss` 射线并误判 `FieldRay(Warp/Sonic)` 首帧伤害类型；`OathGlaiveThrowProj` 在专服提前 `Kill()` 会吞掉客户端的「誓约涌动」并覆盖急召状态。
3. **调试与防刷缺口**：`/wh40k god` 开关不中断帝皇之子无伤连杀，`/wh40k fly`、重置冷却、回血、切夜未纳入防刷过滤，帝国之拳挡弹可被玩家自建机关陷阱刷满。
4. **精确格挡与闪避**：可格挡地刺/岩浆/摔落等环境伤白嫖反击；`IsValidRiposteTarget` 先拒绝 `immortal` 导致注释声称允许的木桩实际被拦截；`PreUpdateMovement` 与 `PowerArmor` 冲刺/俯冲存在同帧冲突与取消未广播。
5. **战利品武器漏洞**：`VigilPrism` 双镜 4 束独立无敌帧叠加可达 `3.90×`（约 1148 裸面板 DPS）；`BroodPodProj` 撞击重叠怪同帧多伤且附着穿墙怪时炸 0 伤；`OathGlaive` 对脚下地板投掷可形成 100% 覆盖的无限「誓约断斩」循环，且换武器绕过在飞禁挥限制。

---

## 二、确定性问题（源码级必现）

### A. 24 项誓约达成、特长与持久保存

#### [P0-1] `DoctrineCombatNpc.OnKill` 在 `OathCombatNpc.OnKill` 之前清零 `LastArtStampTicks` 与 `LitanyTicks`
- **位置**：
  - [DoctrineCombatNpc.cs:117-140](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs:117-140)（第 122 行 `LastArtStampTicks = 0;`，第 137 行 `LitanyTicks = 0;`）
  - [OathTracking.cs:218-236](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathTracking.cs:218-236)、[OathTracking.cs:267](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathTracking.cs:267)、[OathTracking.cs:279](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathTracking.cs:279)
  - [OathData.cs:343-363](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathData.cs:343-363)（`IsCursedOrLitany`、`HasAnyCombatDebuff`）
- **原因与影响**：tModLoader 按类型 `FullName` 字母序加载 `GlobalNPC`，`Common.Doctrines.DoctrineCombatNpc` 恒在 `Common.Oaths.OathCombatNpc` 之前执行 `OnKill`。结果：
  1. `OathCombatNpc.OnKill` 第 218–236 行的“服务端战技/黑暗连祷击杀回退补记”分支**永不触发**（死代码）；第 279 行 `artHit` 的第二个判定分支也恒为 `false`。
  2. 敌人仅剩 `LitanyTicks > 0`（持续 270t，长于 `ShadowFlame`/`CursedInferno` 的 210t，或敌人免疫后两者）死亡时，`OathTargets.IsCursedOrLitany(npc)` 与 `HasAnyCombatDebuff(npc)` 读到已被清零的 `LitanyTicks == 0`，导致**怀言者誓约（#16）**与**怀言者专属特长击杀加速/暴击**漏判。
- **复现条件**：选怀言者释放战技法阵命中免疫暗影焰/咒火的敌人（或等 210t 火焰结束、210–270t 内击杀），或在联机下靠黑暗连祷爆炸/未上报 `HitReport` 的战技 DoT 击杀敌人。
- **最小修复**：在 `OathCombatNpc` 重写 `PreKill(NPC npc)`（或 `PostAI`），在任何 `OnKill` 清零之前快照 `docNpc.LastArtStampTicks / LastArtOwner / LastArtLegion / LitanyTicks` 到 `OathCombatNpc` 实例字段；或修改 `DoctrineCombatNpc.OnKill` 使用内部 `bool _killHandled` 防重入而不再覆盖这两个字段。

#### [P1-2] 钢铁勇士誓约（#10）的高斯枪映射了敌方弹幕 `GaussBeamProjectile`，而非玩家武器 `FieldRay(RayKind.Gauss)`
- **位置**：
  - [OathPlayer.cs:1138-1146](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:1138-1146)（`BuildProjectileFlags`）
  - [OathData.cs:393-402](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathData.cs:393-402)（`IsSiegeProjectile`，且 `OathData.cs:365-420` 整组 `*Projectile` 辅助方法均未被调用）
  - [FieldGuns.cs:76-86](/Users/linghe/project/terraria/Warhammer40kMod/Content/Items/Weapons/FieldGuns.cs:76-86)（`GaussFlayer` 发射 `FieldRay`，`ai[0] = (int)RayKind.Gauss`）
  - [NecronWarrior.cs:110](/Users/linghe/project/terraria/Warhammer40kMod/Content/NPCs/Necrons/NecronWarrior.cs:110)（`GaussBeamProjectile` 仅由敌方太空死灵发射）
- **原因与影响**：`GaussFlayer` 为 `noMelee = true` 远程武器，从不走 `BuildItemFlags`，只走 `BuildProjectileFlags`；因判断了错误的弹幕类型，用高斯枪**一击秒杀**（尚未挂上灵液）或击杀**免疫灵液**的敌人时，不满足 `SiegeWeapon`，钢铁勇士誓约不计数（与 [Oaths.md:73](/Users/linghe/project/terraria/production/ThreeFronts/Oaths.md:73) 声明不符）。
- **复现条件**：穿动力甲选钢铁勇士，持 `GaussFlayer` 一枪击杀无灵液的敌怪（如史莱姆/僵尸/免疫灵液怪）。
- **最小修复**：在 `ServerProjRecord` 与 `BuildProjectileFlags` 中记录/传入 `FieldRay` 的 `ai[0]`（`RayKind`），将 `projType == ModContent.ProjectileType<FieldRay>() && rayKind == RayKind.Gauss` 计入 `OathHitFlags.SiegeWeapon`，并移除 `GaussBeamProjectile` 误引用。

#### [P2-3] 暗黑天使专属特长（#0）「等离子蓄热 -20%」无法阻止临界过载爆炸
- **位置**：
  - [OathPlayer.cs:990-1000](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:990-1000)（`PostUpdate` 中事后扣减增量 20%）
  - [WarhammerPlayer.cs:71-79](/Users/linghe/project/terraria/Warhammer40kMod/Common/Players/WarhammerPlayer.cs:71-79)（`AddPlasmaHeat` 内直接判定 `PlasmaHeat >= MaxPlasmaHeat` 并立即 `TriggerPlasmaMeltdown()`）
- **原因与影响**：`PlasmaGun.Shoot` 调用 `AddPlasmaHeat(34f, true)` 时立刻引爆并把 `PlasmaHeat` 归零、扣血；待 `OathPlayer.PostUpdate` 运行时熔毁已经发生，72 热量下过充（按 -20% 应为 `72 + 27.2 = 99.2 < 100`）仍会直接自爆。
- **复现条件**：达成暗黑天使誓约并选中穿甲，将等离子枪热量打到 70–72 后右键过充。
- **最小修复**：在 `WarhammerPlayer.AddPlasmaHeat` 内检查 `Player.GetModPlayer<OathPlayer>().ActiveOathBonusLegion == LegionId.DarkAngels` 时直接 `amount *= 0.80f`，同时删除 `OathPlayer.PostUpdate` 的事后差分回退逻辑。

#### [P2-4] K 面板「特长生效」状态标签与实际特长生效条件不一致
- **位置**：
  - [DoctrineUI.cs:813](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineUI.cs:813)（`bool traitLive = honored && equipped && dp.HasPowerArmor && !dp.DebugUnlockAll;`）
  - [OathPlayer.cs:117-130](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:117-130)（`ActiveOathBonusLegion` / `IsActiveBonus`）
- **原因与影响**：
  1. 驾驶无畏/骑士机甲时打开 K 面板，UI 仍显示「特长生效」，实际 `ActiveOathBonusLegion` 因 `WalkerPilot.Model != Order.None` 为 `null`。
  2. 开启单人试用模式但选中**已永久解锁且已授勋**的军团时，UI 显示「已达成」而非「特长生效」，实际 `ActiveOathBonusLegion` 仍生效。
- **复现条件**：穿动力甲达成任一誓约后登上无畏机甲并按 `K` 查看该军团；或开启军团试用后查看已授勋的初始军团。
- **最小修复**：将 [DoctrineUI.cs:813](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineUI.cs:813) 改为 `bool traitLive = oath != null && oath.IsActiveBonus(_previewLegion);`。

---

### B. 多人联机与重登

#### [P0-5] 专服下 `OathPlayer.ServerHandleHitReport` 误拒 `VigilBeamProj`、截断 `Gauss`，并误判首帧 `FieldRay(Warp/Sonic)` 与 `Doctrine*Proj` 伤害类型
- **位置**：
  - [OathPlayer.cs:448-475](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:448-475)、[OathPlayer.cs:1118-1121](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:1118-1121)
  - [VigilPrism.cs:23-25, 577](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/VigilPrism.cs:577)（`ShouldUpdatePosition => false`，中心停在枪口/棱镜，射程 640–720px）
  - [FieldRay.cs:48, 96, 102](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/FieldRay.cs:48)（`SetDefaults` 设为 `DamageClass.Ranged`，直到首次 `AI()` 的 `Ignite()` 才把 `Sonic/Warp/Ember` 改为 `Magic`；`Gauss` 射程 1100px）
  - [DoctrineProjectiles.cs:238, 353, 558, 745](/Users/linghe/project/terraria/Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs:238)（`SetDefaults` 未设 `DamageType`，首次 `AI()` 才赋值）
- **原因与影响**：
  1. `IsLongBeamProjectile` 仅含 `DoctrineLanceProj / FieldRay / GaussBeamProjectile` 且上限 `1050f`，**漏掉 `VigilBeamProj`**。专服下用守望棱镜从 `> 440px`（27.5 格）命中敌人时，`projCenter` 停留在发射点/棱镜，`ServerHandleHitReport` 直接丢弃命中记录，导致千子、阿尔法、血鸦等誓约及击杀特长不计入。
  2. `FieldRay(Gauss)` 射程 `1100px` 超过 `1050f`，1050–1100px 远距狙杀被专服丢弃。
  3. 专服收到 `SyncProjectile` 后尚未执行 `Projectile.AI()` 即处理同批到达的 `HitReport` 时，`FieldRay`（`WarpStaff` / `SonicBlaster`）仍为 `DamageClass.Ranged` 而非 `Magic`，近距离首帧击杀会被判成远程而非魔法，导致**千子（#14）**等魔法誓约漏记。
- **复现条件**：专服联机下用 `VigilPrism` 在 450px 外击杀敌人，或贴脸用 `WarpStaff`/`SonicBlaster` 首帧秒杀敌人。
- **最小修复**：
  1. 将 `VigilBeamProj` 加入 `IsLongBeamProjectile` 并将上限提至 `1150f`（或按弹幕类型分档）。
  2. 在 `ServerHandleHitReport` / `RecordServerProjectile` 中，对 `FieldRay` 直接按 `(RayKind)(int)p.ai[0]` 判断 `>= RayKind.Sonic` 为 `Magic`，对 `Doctrine*Proj` 直接按 `LegionCatalog.Get(artLegion).DamageKind` 推导伤害类别，不依赖专服是否已跑过首帧 `AI()`。

#### [P1-6] 专服不执行 `ModPlayer.OnEnterWorld` 与 `ModPlayer.OnHurt`，导致帝皇之子无伤连杀（#9）低血重登误清零、同帧回血漏清零
- **位置**：
  - [OathPlayer.cs:178-194](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:178-194)（`_lifeWatchGrace = 35` 仅在 `OnEnterWorld` 设置）
  - [OathPlayer.cs:256-297](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:256-297)（`ServerHandleRestore` 未重置 `_lifeWatchGrace` / `_lastObservedLife`）
  - [OathPlayer.cs:641-645](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:641-645)、[OathPlayer.cs:980-985](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:980-985)
- **原因与影响**：据 `tModLoader.xml`，`ModPlayer.OnEnterWorld` 与 `ModPlayer.OnHurt` 均**仅在本地客户端执行，不在专服执行**：
  1. **低血重登误清零**：专服新建 `Player` 时默认 `statLife = 100, statLifeMax2 = 100`，且 `_lifeWatchGrace` 保持 `0`。若玩家带着 6/10 帝皇之子连杀进度在 `< 100 HP`（如 60/500 HP）下线重登，专服 `PostUpdate` 先记录 `_lastObservedLife = 100`，随后收到 `PlayerLifeMana`（60/500）且 `RestoreState` 已恢复连杀时，触发 `60 < 100 && 500 >= 100` 误判受伤，立刻把连杀清零。
  2. **专服受击漏清零**：`OnHurt` 不在专服触发，专服仅靠 `statLife < _lastObservedLife` 监测；若玩家受低额伤害的同时喝药/捡心/吸血使净血量未下降（或同帧脱终结者甲导致 `statLifeMax2` 下降），专服不会重置连杀。
- **复现条件**：
  - 误清零：专服下帝皇之子连杀 5 只，故意残血至 60/500 HP 退出再重登。
  - 漏清零：专服下满血连杀期间吃小额伤害同时立即吃红心/治疗药水，使同步后的 `statLife` 未低于上一帧。
- **最小修复**：
  1. 在 `ServerHandleRestore` 中显式设置 `_lifeWatchGrace = 35; _lastObservedLife = Player.statLife; _lastObservedLifeMax = Player.statLifeMax2;`（并在 `OathPlayer` 字段默认初始化 `_lifeWatchGrace = 35`）。
  2. 在 `OathNetOp` 增加一个客户端上行 `HurtNotice`（在 `OathPlayer.OnHurt` 当 `Main.netMode == MultiplayerClient && info.Damage > 0` 时发送），专服收到后调用 `ServerBreakUnscathedStreak()`，并保留现有血量下降监测作为服务端兜底。

---

### C. 调试与防刷过滤

#### [P1-7] 单人防刷过滤存在 5 处确定性绕过路径（无敌切开关保连杀、UFO 飞行、刷 CD/回血/切夜、重进清防线污染、陷阱刷盾）
- **位置**：
  - [OathData.cs:126-158](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathData.cs:126-158)（`IsDebugOrTrialBlocked`、`HasActiveArmorForOath`）
  - [OathTracking.cs:102-124](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathTracking.cs:102-124)（`_defenseTaintedByDebug`）、[OathTracking.cs:465-489](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathTracking.cs:465-489)（`ImperialFists` 挡弹）
  - [DoctrineProjectiles.cs:895-905](/Users/linghe/project/terraria/Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs:895-905)（`IsInterceptableHostile`）
  - [WarhammerCommand.cs:127-134, 174-182](/Users/linghe/project/terraria/Warhammer40kMod/Common/Commands/WarhammerCommand.cs:127-134)、[WrathAccess.cs:378-392](/Users/linghe/project/terraria/Warhammer40kMod/Common/Commands/WrathAccess.cs:378-392)、[DoctrineDebug.cs:41-47](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineDebug.cs:41-47)
- **原因与影响**：
  1. **`/wh40k god` 不破坏帝皇之子无伤连杀**：连杀 5 只后开 `/wh40k god` 顶过危险期并回满血，再关 god 继续杀 5 只自然怪，可直接完成帝皇之子誓约。
  2. **`/wh40k fly`（调试 UFO 坐骑）未拦截誓约**：`HasActiveArmorForOath` 仅排除了 `WalkerPilot`，未检查 `Player.mount.Active`（或调试飞行态），开启 `/wh40k fly` 可全天候滞空高速直接刷圣血天使、白色疤痕、帝皇之子誓约。
  3. **单人调试按钮/指令（重置战技冷却 `/wh40k wrath reset` / `/legion cd`、O 面板 `Heal`、`ToNight`）不触发防刷拦截**：在不开启 `DebugUnlockAll` 时可无限重置战技冷却对自然怪连放战技，或一键满血/切夜刷午夜领主、钢铁之手、帝皇之子等誓约。
  4. **防线污染标记 `_defenseTaintedByDebug` 不随存档持久**：防线第 1–2 波开 `/wh40k god` 打完，第 3 波前退出重进世界，`Crusade` 恢复第 3 波而 `OathSystem.ClearWorld()` 把 `_defenseTaintedByDebug` 归 `false`，打完第 3 波即可拿到极限战士/黑色军团防线胜利计数。
  5. **帝国之拳挡弹（#3）未区分自然敌怪与玩家自建机关陷阱**：`IsInterceptableHostile` 仅看 `p.hostile && !p.friendly && p.damage > 0`，玩家接电线连 2 个毒镖/尖球机关开一次方阵壁垒即可无怪瞬间刷满 15 发拦截。
  6. （次要）`IsDebugOrTrialBlocked` 未纳入 `ChapterWorld.World.Active && ChapterWorld.World.Scene.Practice`（虽然章节演练怪带 `Test = true` 已被 `CanCountNpc` 拦截，但演练态本身未统一阻断周边自然怪/挡弹）。
- **复现条件**：单人模式依次执行上述对应操作即可 100% 复现。
- **最小修复**：
  1. 在 `DebugProtection.Toggle()` 开启无敌时调用 `OathPlayer.ServerBreakUnscathedStreak(silent: true)`；在 `OathPlayer` 记录会话级调试锁（或为 `/wh40k fly` / 调试回血 / 重置 CD 加轻量会话标记，至少在开启 `DebugProtection` / `ChapterWorld.Scene.Practice` 时统一纳入 `IsDebugOrTrialBlocked`）。
  2. `Crusade` 保存 `assault` 时顺带持久化 `tainted` 标志位（或在 `OathSystem.SaveWorldData` 保存 `_defenseTaintedByDebug`）。
  3. 帝国之拳 `OathProjectileTracker` 计分前排除原版机关弹幕 ID（`ProjectileID.PoisonDartTrap`、`SpearTrap`、`SpikyBallTrap`、`FlamethrowerTrap`、`GeyserTrap` 等）或要求附近存在有效敌对非测试 NPC。

---

### D. 精确格挡、近战反击与八向矢量闪避

#### [P1-8] 精确格挡可格挡地刺、岩浆、摔落等环境伤害，白嫖「近战反击」与闪避冷却返还
- **位置**：[CounterplayPlayer.cs:831-862](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplayPlayer.cs:831-862)（`FreeDodge`）
- **原因与影响**：`FreeDodge` 仅校验 `!info.PvP && info.Dodgeable && info.Damage >= 1`，未检查伤害来源是否为敌对实体/弹幕。Terraria 中地刺、狱石、陨石、仙人掌、岩浆、摔落伤害均为 `Dodgeable == true`。玩家只需故意踩地刺/狱石或从高处落地时按 `X`，即可在无敌攻击的情况下凭空触发 `ApplyParrySuccess`：获得 2.0–2.25s 必暴击 +55%/+70% 伤害 +18/+28 穿甲的近战反击与 -24t 闪避冷却返还。
- **复现条件**：穿动力甲站到地牢尖刺/狱石上或高空落地瞬间按 `X`。
- **最小修复**：在 `FreeDodge` 的 `IsParryActive` 分支中校验伤害来源为真实战斗攻击：`info.DamageSource.SourceNPCIndex >= 0 || info.DamageSource.SourceProjectileLocalIndex >= 0 || info.DamageSource.SourceProjectileType > 0`（可选对 `IsEvadeIframeActive` 同样排除岩浆与摔落 `SourceOtherIndex is 0 or 2`）。

#### [P1-9] `IsValidRiposteTarget` 先拒绝 `target.immortal`，导致设计允许的「训练假人（TargetDummy）」永远无法触发近战反击
- **位置**：[CounterplayPlayer.cs:899-907](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplayPlayer.cs:899-907)
- **原因与影响**：第 901 行检查 `if (... || target.immortal || target.dontTakeDamage) return false;`，而原版 `NPCID.TargetDummy` 的 `immortal` 恒为 `true`，导致第 906 行 `return target.type == NPCID.TargetDummy || target.lifeMax > 5;` 对假人完全不可达，测试和练习近战反击时木桩无效。
- **复现条件**：格挡成功后在木桩前用近战武器攻击，反击状态不被消耗且无反击加成。
- **最小修复**：第 901 行改为 `if (target == null || !target.active || target.friendly || target.dontTakeDamage || (target.immortal && target.type != NPCID.TargetDummy)) return false;`。

#### [P2-10] `CounterplayPlayer` 与 `PowerArmor` 移动抢占、`PreUpdateMovement` 同帧递减及联机取消未广播
- **位置**：
  - [CounterplayPlayer.cs:465-503](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplayPlayer.cs:465-503)（`PreUpdateMovement`）
  - [PowerArmor.cs:544-580](/Users/linghe/project/terraria/Warhammer40kMod/Common/Players/PowerArmor.cs:544-580)（`PowerArmor.PreUpdateMovement` 与 `JumpJets.CanStart`）
- **原因与影响**：
  1. **移动冲突**：`CounterplayPlayer` 字母序早于 `PowerArmor`，且 `PowerArmor` 未感知 `IsEvading / IsParryActive`。在矢量闪避（8t）或格挡窗（14–16t）期间双击左右或空中下+跳，`PowerArmor` 会立刻触发冲刺/俯冲并在下一帧强行打断闪避/格挡，同时扣除双方冷却与燃料；空中矢量闪避时按跳也可触发 `JumpJets` 抢占 `velocity.Y`。
  2. **联机视觉残留与就绪提示丢失**：第 472–481 行中途被冲刺/俯冲打断有效格挡时，未调用 `FieldOrders.SendCounterplayCancel()`（远端队友仍继续看到格挡弧光），也未置 `_parryWasCooling = true`（冷却结束缺少就绪光效与音效）。
  3. **闪避位移帧数少 1 帧**：`PreUpdateMovement` 第 498 行调用 `TryTriggerEvade` 设 `EvadeTimer = 8`（终结者 `7`）后，第 502 行**同一帧**立刻调用 `UpdateEvadeMovement()` 将其减为 `7`（终结者 `6`），导致实际位移比常量/文档少 1 帧。
- **复现条件**：按 `Z` 闪避同帧或第 2 帧双击方向键；或联机下按 `X` 后立即双击方向冲刺观察队友视角。
- **最小修复**：
  1. 在 `PowerArmor.CheckDirectionalDashInput` / `WantsDiveTrigger` / `JumpJets.CanStart` 中增加 `if (Player.GetModPlayer<CounterplayPlayer>() is { IsEvading: true } or { IsParryActive: true }) return;`。
  2. 在 [CounterplayPlayer.cs:474-480](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplayPlayer.cs:474-480) 补上 `_parryWasCooling = true;` 与联机 `FieldOrders.SendCounterplayCancel()`。
  3. 若本帧刚启动闪避（`TryTriggerEvade` 返回 `true`），跳过同帧再次调用 `UpdateEvadeMovement()`。

---

### E. 三件战利品武器（操作冲突、连发、资源与多端伤害漏洞）

#### [P0-11] `OathGlaive`（誓约战刃）专服联机提前 `Kill()` 吞掉「誓约涌动」并覆盖急召状态；且存在地板反弹无限「誓约断斩」循环与操作冲突
- **位置**：
  - [OathGlaive.cs:531-543, 565-610](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/OathGlaive.cs:531-543)（`OathGlaiveThrowProj.OnTileCollide` & `AI`）
  - [OathGlaive.cs:58-63, 78](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/OathGlaive.cs:58-63)（`UseAnimationMultiplier = 0.65f` vs `localAI[0] >= 8f`）
  - [TrophyState.cs:133-147](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/TrophyState.cs:133-147)（切换武器不回收战刃且保留 `OathSurgeTicks`）
- **原因与影响**：
  1. **专服多端状态竞态（高危）**：`OathGlaiveThrowProj.AI()` 中阶段切换（`0→1`、`1→2`、`OnTileCollide`）和返手回收（`if (dist <= 38f) { ... Projectile.Kill(); }`）**未限制仅拥有者执行**。联机有延迟时：
     - 专服若比拥有者早 1–2 帧判定 `dist <= 38f`，专服因 `Projectile.owner != Main.myPlayer` 不发 `GrantOathSurge()`，却直接调用 `Projectile.Kill()` 广播 `KillProjectile` 把客户端战刃删掉，导致玩家**正常接刃却触发不了「誓约涌动」**。
     - 专服若在客户端触发急召（`ai[0] = 3`）前后跑完 `0→1` 或 `1→2` 并 `netUpdate = true`，专服下发的 `SyncProjectile` 会把客户端的 `ai[0] = 3` 覆盖回 `1` 或 `2`，**直接打断急召**并降伤。
  2. **地板反弹无限「誓约涌动」漏洞**：朝脚下地板右键投掷，第 1 帧撞地进悬停（10t），第 11 帧返手因距手仅 ~16px (`<= 38px`) 立刻被接住触发 `OathSurge`，第 13 帧动画一结束立刻左键释放 `1.55×`「誓约断斩」+ `0.81×` 穿透金弧（总 `2.36×`），无需瞄敌或急召即可 100% 覆盖强化斩。
  3. **急召 8 帧窗口与 13 帧动画锁死冲突**：`BaseUseTime = 20` 乘右键倍率 `0.65` = `13` 帧 `itemAnimation`（慢前缀可达 15 帧），期间 `CanUseItem` 根本不会运行，导致 `thrown.localAI[0] >= 8f` 实际在第 8–12 帧完全按不出来；近距撞墙时几乎错过急召窗口。
  4. **切武器绕过在飞禁挥限制**：右键掷出战刃后立刻切换其他武器输出，`OathGlaiveThrowProj` 仍全程造成往返伤害并在飞回时白给 `OathSurge`，再切回战刃直接放断斩，绕过了“飞行期间禁止左键挥斩”的平衡约束。
- **复现条件**：
  - 联机竞态：专服联机中右键投掷并朝战刃跑去接刃，或在接近最远点时按右键急召。
  - 地板循环：站立朝脚下右键 -> 等 13 帧自动接刃 -> 左键挥砍，循环往复。
- **最小修复**：
  1. `OathGlaiveThrowProj` 中所有阶段切换（`0→1`、`1→2`、`OnTileCollide`）和 `dist <= 38f` 回收均加 `if (Projectile.owner == Main.myPlayer)` 守卫（专服只保留超时/超距兜底销毁）。
  2. 接刃授予 `OathSurge` 增加前置条件：本次投掷累计飞出距离 `>= 120px` 或命中过至少 1 名有效敌人或经由急召返手。
  3. 若需保留 8 帧即可急召，将右键 `UseTimeMultiplier / UseAnimationMultiplier` 调至 `0.40f`（8t）或显式设 `useTime = 8`；若需禁止切武器白嫖，在 `OathGlaiveThrowProj` 返手接刃时校验 `owner.HeldItem?.ModItem is OathGlaive` 才赋予 `OathSurge`。

#### [P0-12] `VigilPrism`（守望棱镜）双镜三角汇聚单发 4 道光束独立无敌帧叠加可达 `3.90×`（约 1148 裸面板 DPS），且棱镜冷却无法限频
- **位置**：[VigilPrism.cs:143-199, 558-568](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/VigilPrism.cs:143-199)
- **原因与影响**：
  - 每次左键仅消耗 12 魔力、间隔 22 帧，却在双镜下生成 4 个独立的 `VigilBeamProj`（主射 `0.85×` AP18 + 镜 A 折射 `1.15×` AP24 + 中继线 `0.60×` AP24 + 镜 B 汇聚 `1.30×` AP30），且各自使用 `usesLocalNPCImmunity = true, localNPCHitCooldown = -1`（互不共享无敌帧）。
  - 仅常规焦点汇聚（镜 A + 镜 B）已达 **`2.45×`**（约 720 裸 DPS）；将镜 A 放 Boss 身后、镜 B 放 Boss 另一侧即可让全部 4 道光束稳定命中同一 Boss，单发 **`3.90×`**（421 面板伤 / 22t ≈ **1148 裸 DPS**，接近同档标杆 `StormLance` 390 裸 DPS 的 **3 倍**）。
  - 同时 `mirrorA.localAI[1] = 10f` 短于武器 `useTime = 22`，永远不会限制下一发左键触发双镜齐射。
- **复现条件**：在木桩或 Boss 两侧各右键部署 1 面棱镜，持续按住左键瞄准镜 A。
- **最小修复**：降低双镜各段倍率（例如主射 `0.60×`、中继 `0.35×`、镜 A 折射 `0.75×`、镜 B 汇聚 `0.85×`，焦点双射 `1.60×`、极限四叠封顶 `~2.55×`），或对同一左键发射的折射/汇聚光束增加魔力额外消耗/每镜更长折射冷却（如 `localAI[1] = 30f` 让每两发触发一次双镜汇聚）。

#### [P1-13] `BroodMortar`（虫巢孢囊迫击炮）：`BroodPodProj` 飞行撞击重叠怪同帧多伤，且 `BroodBlastProj` 对穿墙宿主炸 0 伤
- **位置**：
  - [BroodMortar.cs:204-246](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/BroodMortar.cs:204-246)（`BroodPodProj`：`penetrate = -1`、`CanDamage()` 仅按 `Phase == 0`，未重写 `CanHitNPC`）
  - [BroodMortar.cs:474-480](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/BroodMortar.cs:474-480)（`BroodBlastProj.Colliding`）
- **原因与影响**：
  1. **飞行直击同帧穿透多伤**：Terraria `Projectile.Damage()` 仅在遍历 200 个 NPC 的循环**之前**调用一次 `CanDamage()`。`BroodPodProj` 设 `penetrate = -1`，当它飞入重叠怪堆时，命中第 1 只怪虽在 `OnHitNPC` 中把 `ai[0]` 改为 `2`（附着），但同一帧循环继续命中重叠的第 2..N 只怪，全部吃到 `0.75×` 直击伤害。
  2. **穿墙宿主炸 0 伤**：`BroodPodProj` 附着在穿墙型 Boss/敌怪（如暴君、万变魔君、蠕虫、世纪之花、幽灵）上时，若宿主中心位于实心方块内，爆破弹幕 `BroodBlastProj.Colliding` 的 `Collision.CanHitLine` 返回 `false`，导致**连宿主自身都炸出 0 伤害**（对比 [BoltProjectile.cs:190](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/BoltProjectile.cs:190) 的 `MassDetonation` 专门对附着目标豁免了 `CanHitLine`）。
- **复现条件**：
  - 多伤：向重叠的 3 只以上敌怪左键发射 1 枚孢囊。
  - 0 伤：孢囊附着到穿过地面的蠕虫/幽灵/Boss 身上后，等其进入砖块内部时右键引爆。
- **最小修复**：
  1. 在 `BroodPodProj` 中添加 `public override bool? CanHitNPC(NPC target) => Phase == 0 ? null : false;`。
  2. `BroodPodProj.OnKill` 把 `LatchedNpc + 1` 通过 `BroodBlastProj` 的 `ai[2]` 传入，在 `BroodBlastProj.Colliding` 对 `targetHitbox == Main.npc[latched].Hitbox` 豁免 `CanHitLine`。

#### [P2-14] `CounterplaySystem` 的键位未注册进 `KeyLabels.TrackedKeys`，手柄清空绑定跟踪存在微小缺口
- **位置**：[CounterplaySystem.cs:55-61](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplaySystem.cs:55-61)、[KeyLabels.cs:62-69, 343-358](/Users/linghe/project/terraria/Warhammer40kMod/Common/UI/KeyLabels.cs:62-69)
- **原因与影响**：`SyncCounterplayKeyLabels()` 调用 `KeyLabels.Format(...)`，而 `Format` 仅在 `PlayerInput.UsingGamepad == true` 时触碰 `XBoxGamepad` 状态；若玩家在键鼠模式下进入改键菜单配置并清空手柄的 `PowerParry`/`VectorEvade` 绑定，不会像 `TrackedKeys` 那样同时记录 `Keyboard` 与 `XBoxGamepad` 两种输入模式。另外 `CounterplayPlayer.ProcessTriggers` 未检查 `!Player.mouseInterface`，若玩家将格挡/闪避改绑到鼠标侧键/右键，点击 HUD 时可能误触发。
- **最小修复**：在 `KeyLabels.TrackedKeys` 追加 `PowerParry` / `VectorEvade`（或在 `CounterplayPlayer.ProcessTriggers` 补 `!Player.mouseInterface` 校验）。

---

## 三、需实测假设（需在实机 / 专服运行中验证）

| 编号 | 关注点 | 涉及位置 | 假设与潜在风险 | 建议实测验证方法 |
|---|---|---|---|---|
| **H1** | 联机 10 帧 `HitReport` 节流导致击杀状态过期 | [OathPlayer.cs:614-623](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathPlayer.cs:614-623) | 高频攻击（链锯剑锯切 `ChainswordSawProjectile` 或极高攻速近战 `projId == -1`）且多人集火时，客户端看到的 `target.life` 若因延迟略高于实际血量，`!likelyKill` 成立并被 10 帧节流跳过；若该击实际在专服完成击杀，专服只会使用 ≤10 帧前的旧 `PlayerStateFlags`（可能漏掉起跳/加速/掉血/拉开距离的状态变化）。 | 专服双人集火下，P1 用锯切/高攻速剑在最后 0.15s 起跳或拉距完成击杀，核对圣血天使/白色疤痕/噬人鲨誓约计数是否偶发漏计。 |
| **H2** | 联机一击秒杀的 Buff 同步时序（`AddNPCBuff` vs `SendStrikeNPC`） | [OathTracking.cs:320, 339, 348, 363](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathTracking.cs:320) | 理论上客户端 `OnHitNPC` 内的 `AddBuff` 在 `SendStrikeNPC` 之前发包（TCP FIFO），但在高延迟或客户端/服务端 Buff 免疫差异下，专服 `OathCombatNpc.OnKill` 读取 `npc.HasBuff(...)` 是否在**一击秒杀**时 100% 生效仍需实机验证（涉及太空野狼、火蜥蜴、死亡守卫、噬人鲨）。 | 专服下穿动力甲分别选太空野狼/火蜥蜴/死亡守卫，使用高伤武器一击秒杀低血自然怪（非战技），检查进度是否递增。 |
| **H3** | 同名角色在专服 `ServerRecords` 缓存碰撞 | [OathTracking.cs:24, 69](/Users/linghe/project/terraria/Warhammer40kMod/Common/Oaths/OathTracking.cs:24) | 专服会话缓存按 `Player.name` 索引；若双端测试使用相同角色名，或两名玩家同名登录，重登时双方 `HonoredMask` 与 `_progress` 会互相合并污染（属已有 `DoctrineSystem` 同构设计，需确认是否接受）。 | 专服接入两个同名角色分别推进不同誓约，断线重登观察进度是否串号。 |
| **H4** | 专服 `ServerAllowEvadeStart(48)` 在双次连续格挡减 CD 后可能丢 1 次远端视觉包 | [CounterplayNet.cs:197](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplayNet.cs:197)、[CounterplayPlayer.cs:46, 565](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplayPlayer.cs:46) | 阿斯塔特闪避 CD 为 72t，若玩家在 46 帧内连续成功格挡 2 次（返还 `24 × 2 = 48t`），第 46 帧即可再次闪避，但专服限频 `48t` 会静默丢弃这次 `EvadeStart` 远端视觉同步（本地闪避仍生效）。 | 专服下对着高频敌怪做 `Z → X(成功) → 36t后 X(成功) → 立即 Z`，观察队友视角是否丢尾迹。 |
| **H5** | 右下角 Counterplay HUD 与原版入侵进度条重叠 | [CounterplayHudSystem.cs:145-146](/Users/linghe/project/terraria/Warhammer40kMod/Common/Counterplay/CounterplayHudSystem.cs:145-146) | 面板固定在右下角 `(uiW - w - 18, uiH - h - 20)`，原版哥布林/海盗/火星/四柱入侵进度条同样位于右下角，触发格挡/闪避唤醒 HUD 时可能重叠遮挡。 | 开启任意原版入侵事件后穿动力甲按 `X`/`Z`，在 1280×720（100%/125% UI 缩放）下检查右下角是否重叠。 |
| **H6** | 三件战利品武器右键与场景交互物及长按手感 | [VigilPrism.cs:52](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/VigilPrism.cs:52)、[BroodMortar.cs:48](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/BroodMortar.cs:48)、[OathGlaive.cs:54](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/OathGlaive.cs:54) | 三把武器均未设置 `ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true`；鼠标悬停在箱子/门/NPC 上右键时原版优先交互，且 `OathGlaive` 在急召后立刻按左键是否会出现短暂卡手需实机手感复核。 | 实机中测试三把武器长按右键、近门/近箱子右键、以及 `OathGlaive` 投掷→急召→接刃→断斩连续节奏。 |

---

## 四、24 项誓约逐项复核摘要

| # | 军团 | 达成逻辑 | 持久化/1.1.0 兼容 | 复核状态与关联问题 |
|---|---|---|---|---|
| 0 | DarkAngels 暗黑天使 | 等离子枪/战技击杀 12 | 正常 | **特长缺陷**：[P2-3] -20% 蓄热无法防临界熔毁 |
| 1 | WhiteScars 白色疤痕 | 高速/冲刺/战技击杀 14 | 正常 | 正常；受 [P1-7] `/wh40k fly` 绕过影响 |
| 2 | SpaceWolves 太空野狼 | 11 格内霜火/流血击杀 14 | 正常 | 正常；联机秒杀挂 Buff 见 [H2] |
| 3 | ImperialFists 帝国之拳 | 方阵壁垒拦弹 15 | 正常 | **防刷漏洞**：[P1-7] 可用自建机关陷阱刷满 |
| 4 | BloodAngels 圣血天使 | 滞空/俯冲/战技击杀 12 | 正常 | 正常；受 [P1-7] `/wh40k fly` 绕过影响 |
| 5 | IronHands 钢铁之手 | >=50%血/战技杀重甲/死灵/180+血 10 | 正常 | 正常 |
| 6 | Ultramarines 极限战士 | 穿甲赢 1 场正式防线 | 正常 | **防刷漏洞**：[P1-7] 存档重进可清除防线无敌污染 |
| 7 | Salamanders 火蜥蜴 | 燃烧/浸油敌击杀 16 | 正常 | 正常；联机秒杀见 [H2] |
| 8 | RavenGuard 暗鸦守卫 | 暴击/暗影闪袭击杀 14 | 正常 | 正常（联机暴击由客户端上报 `isCrit`） |
| 9 | EmperorsChildren 帝皇之子 | 无伤连杀 10（受伤归零） | 正常 | **多端与防刷缺陷**：[P1-6] 专服低血重登误清零 & 瞬回漏清零；[P1-7] 切 `/wh40k god` 不清连杀 |
| 10 | IronWarriors 钢铁勇士 | 灵液/炮火/爆弹/高斯/雷锤击杀 14 | 正常 | **确定性缺陷**：[P1-2] 高斯枪映射错弹幕 `GaussBeamProjectile`，秒杀不计 |
| 11 | NightLords 午夜领主 | 夜间或恐惧印记击杀 14 | 正常 | 正常（单人切夜未防刷，见 [P1-7]） |
| 12 | WorldEaters 吞世者 | <=75%血或狂暴近战/战技击杀 14 | 正常 | 正常 |
| 13 | DeathGuard 死亡守卫 | 中毒/酸毒/灵液/咒火击杀 16 | 正常 | 正常；联机秒杀见 [H2] |
| 14 | ThousandSons 千子 | 魔法武器/战技击杀 16 | 正常 | **专服缺陷**：[P0-5] `VigilPrism` >440px 被拒、`WarpStaff/SonicBlaster` 首帧误判远程 |
| 15 | SonsOfHorus 荷鲁斯之子 | 斩首积分 8（300+血=1，首领=4） | 正常 | 正常 |
| 16 | WordBearers 怀言者 | 黑暗连祷/暗影焰/咒火击杀 12 | 正常 | **确定性缺陷**：[P0-1] `DoctrineCombatNpc.OnKill` 提前清零 `LitanyTicks` 与 `LastArtStampTicks` |
| 17 | AlphaLegion 阿尔法军团 | 22 格外狙杀或诱饵击杀 14 | 正常 | **专服缺陷**：[P0-5] `VigilPrism` >440px 与 `Gauss` >1050px 被拒 |
| 18 | BlackTemplars 黑色圣堂 | 帝国近战或远征誓言近战击杀 14 | 正常 | 正常（注：`OathGlaive`/`Chainaxe`/`StormLance` 未列入 `ImperialMelee`，仅列 4 把原武器） |
| 19 | GreyKnights 灰骑士 | 驱逐混沌/战帮/恶魔 15 | 正常 | 正常（全模组混沌怪与地狱恶魔均匹配） |
| 20 | Deathwatch 死亡守望 | 清除泰伦/死灵/异形 15 | 正常 | 正常（全模组虫族/死灵与原版外星人/四柱均匹配） |
| 21 | BlackLegion 黑色军团 | 2 次战帅凯旋（首领/正式防线） | 正常 | 同 #6 受 [P1-7] 防线重载清污染影响 |
| 22 | BloodRavens 血鸦 | 预视标记或魔法/远程暴击击杀 12 | 正常 | **专服缺陷**：同 #14 受 [P0-5] 影响 |
| 23 | Carcharodons 噬人鲨 | 近战/战技处决流血或半血目标 14 | 正常 | 正常（`SawBelowHalfHp` + `TargetWounded` 覆盖良好） |

> 注：所有 24 项誓约在**持久化**（`SaveData`/`LoadData`）、**1.1.0 角色向后兼容**、**单军团特长不叠加**（`ActiveOathBonusLegion` 仅返回单一选中军团）及**联机战技补记之外的常规击杀路径**上均设计正确。

---

## 五、三件战利品武器复核清单

| 武器 | 操作冲突 | 连发 / 倍率漏洞 | 资源 / 防空耗 | 多端伤害 / 同步漏洞 |
|---|---|---|---|---|
| **VigilPrism**（守望棱镜） | 低：缺 `ItemsThatAllowRepeatedRightClick` [H6] | **高危 [P0-12]**：双镜 4 道独立光束无敌帧叠加达 `3.90×`（~1148 裸 DPS），且棱镜 10t 冷却短于 22t 射速 | 正常：`CanUseItem` 在扣魔前拦截受阻与 34px 同点重复右键 | **中/高**：无多端重复伤（单帧 `CanDamage` + `localNPCHitCooldown = -1`），但被誓约专服 `ServerHandleHitReport` 在 `>440px` 误拒 [P0-5] |
| **BroodMortar**（虫巢孢囊迫击炮） | 低：空场右键在 `CanUseItem` 拦截，无空动作 | **中危 [P1-13]**：`BroodPodProj` 飞行直击重叠怪同帧多伤（`penetrate = -1` 且缺 `CanHitNPC`）；满 5 枚顶掉最早 1 枚正常 | 正常：免弹药，5 枚上限，死亡静默溶解不误炸 | **中危 [P1-13]**：无多端重复爆破（仅 `owner == Main.myPlayer` 生成 `BroodBlastProj`），但附着穿墙宿主时 `CanHitLine` 炸 0 伤 |
| **OathGlaive**（誓约战刃） | **中危 [P0-11]**：右键 13t 动画锁死导致 8–12t 无法触发急召；切武器可绕过在飞禁挥限制 | **高危 [P0-11]**：朝脚下地板右键投掷可 12t 秒接刃，形成 100% 覆盖的无限「誓约断斩 + 金弧」循环 | 正常：单把在飞上限，左键挥砍有 `ownedProjectileCounts` 保护 | **高危 [P0-11]**：无多端双倍伤害，但专服执行 `OathGlaiveThrowProj` 阶段切换与 `dist <= 38f -> Kill()` 会吞掉客户端「誓约涌动」并覆盖急召状态 |
