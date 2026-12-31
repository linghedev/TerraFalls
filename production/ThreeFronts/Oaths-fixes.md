# 24 军团战场誓约（Oaths）审阅核实与修复记录

> 改动范围：`Warhammer40kMod/Common/Oaths/*.cs`、`Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs`（未改动面板、Trophies、Counterplay、DoctrinePlayer、DoctrineTargetFilter、WarhammerPlayer、本地化或资源文件）。

## 已核实并修复项

### 1. [Review-wrath P0-1] `DoctrineCombatNpc.OnKill` 提前清零 `LastArtStampTicks` / `LitanyTicks`
- **核实结果**：确认为必现缺陷。`Common.Doctrines.DoctrineCombatNpc` 按类型名顺序早于 `Common.Oaths.OathCombatNpc` 执行，原有清零逻辑使 `OathCombatNpc.OnKill` 战技回退路径成死代码，并导致仅余 `LitanyTicks > 0` 的敌人漏判怀言者誓约（#16）及怀言者击杀特长。
- **修复**：
  - `Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs`：改用 `_artKillHandled` 与 `_litanyDetonated` 布尔防重入标记，不再清零 `LastArtStampTicks` 与 `LitanyTicks`（仍清 `LitanyDamage = 0`）。
  - `Warhammer40kMod/Common/Oaths/OathTracking.cs`：`OathCombatNpc.OnKill` 新增 `LitanyTicks > 0 && LitanyOwner` 的怀言者独立兜底分支，并在 `artHit` 判定中补充 `WordBearers` 黑暗连祷归属。

### 2. [Review-wrath P1-2] 钢铁勇士（#10）高斯剥离枪映射
- **核实结果**：确认为必现缺陷。玩家武器 `GaussFlayer` 发射 `FieldRay`（`ai[0] = (int)RayKind.Gauss`），原代码误匹配敌方弹幕 `GaussBeamProjectile`。
- **修复**：
  - `Warhammer40kMod/Common/Oaths/OathPlayer.cs`：在 `ServerProjRecord`、`RecordServerProjectile`、`ServerHandleHitReport`、`HandleResolvedHitInfo` 与 `BuildProjectileFlags` 中提取并传递 `FieldRay` 的 `SubKind`（`(int)p.ai[0]`），将 `FieldRay` + `RayKind.Gauss` 计入 `OathHitFlags.SiegeWeapon`，移除全部 `GaussBeamProjectile` 误引用。
  - `Warhammer40kMod/Common/Oaths/OathData.cs`：`OathTargets.IsSiegeProjectile` 同步改为匹配 `FieldRay`（`RayKind.Gauss`）；双语文案与既有 HJSON / `Oaths.json` 保持完全一致。

### 3. [Review-wrath P0-5 & Review-encounters R-06] 专服 `ServerHandleHitReport` 远距光束与首帧伤害类型
- **核实结果**：确认为必现缺陷。`VigilBeamProj`（640–720px，静止起点）未入长光束白名单；`FieldRay(Gauss)`（1100px）超 `1050f` 上限；专服在首帧 `AI()` 前读取 `FieldRay(Sonic/Warp/Ember)` 与 `Doctrine*Proj` 的 `DamageType` 会误判为远程/通用。
- **修复**：
  - `Warhammer40kMod/Common/Oaths/OathPlayer.cs`：
    - 拆分为按弹幕分档的 `GetMaxHitValidationDistance(projType, projSubKind)`：`FieldRay(Gauss) = 1180f`、`FieldRay(Las) = 960f`、`VigilBeamProj = 860f`、`DoctrineLanceProj = 920f`，其余弹幕维持严格 `440f`（不放宽普通弹幕鉴权）。
    - 新增 `ResolveProjectileDamageKind`：对 `FieldRay` 直接按 `ai[0] >= RayKind.Sonic` 判 `Magic` 否则 `Ranged`，对 `Doctrine*Proj` 按 `LegionCatalog.Get(artLegion).DamageKind` 推导，不再受首帧 `AI()` 时序影响。

### 4. [Review-wrath P1-6] 专服生命周期（`OnEnterWorld` / `OnHurt`）与帝皇之子连杀（#9）
- **核实结果**：确认为必现缺陷。专服不调用 `ModPlayer.OnEnterWorld` 与 `ModPlayer.OnHurt`，低血（<100 HP）重登会误判掉血清零连杀，同帧受击加回血会漏清连杀。
- **修复**：
  - `Warhammer40kMod/Common/Oaths/OathPlayer.cs`：`_lifeWatchGrace` 默认初始化为 `45`，重写 `Initialize()`，并在 `ServerHandleRestore` / `PlayerDisconnect` / `UpdateDead` / `OnRespawn` 同步重置宽限帧与基准血量；专服血量下降兜底在 `!_restoredOnServer` 前不误触发。
  - `Warhammer40kMod/Common/Oaths/OathNet.cs` & `OathPlayer.cs`：新增客户端上行 `OathNetOp.HurtNotice = 3`（仅在未达成帝皇之子且受到正伤害时上报，服务端仅重置发送者自身连杀，无提权风险），保留服务端血量下降监听作为防篡改兜底。

### 5. [Review-wrath P1-7 & Review-encounters R-06] 誓约层面防刷、演练隔离、真机甲与重进
- **核实结果**：逐项独立复核成立，均可在不修改调试面板/命令/Crusade 文件的前提下在誓约层完成隔离：
  - **章节演练与测试体隔离**：`OathValidator.IsDebugOrTrialBlocked` 加入 `ChapterWorld.World is { Active: true, Scene.Practice: true }`、`WalkerPilot` 测试机甲（`Model != Order.None && Practice`）、`DebugPanelSystem.TimeLocked`、`IsDebugFlightActive` 及 `_debugAssistBlockTicks`；`CanCountNpc` 同步在单人章节演练态拒绝计数；`HandleResolvedHitInfo` 与 `ServerHandleHitReport` 拒绝并（单人）污染 `ShotOrigin.Test / Trial != 0` 的测试支援/测试机甲弹幕。
  - **真机甲区分**：`HasActiveArmorForOath` 增加 `bool allowRealWalker = false` 参数。常规击杀追踪与专属特长维持 `allowRealWalker: false`（驾驶任意机甲时不生效特长、不计步兵击杀，符合 `Oaths.md` 与 K 面板 P2-4 约定）；正式防线胜利结算（极限战士 #6 / 黑色军团 #21）传入 `allowRealWalker: true`，允许穿甲使用真实非测试机甲的防守者正常获得防线胜利计数，同时真机甲伤害不会给敌怪或防线打上调试污染标记；残余无底盘机甲坐骑仍被拦截。
  - **单人防刷监听**：
    - `/wh40k god`、`/wh40k fly`（仅拦截无 `CosmicCarKey` 的调试 UFO，不误伤合法拥有宇宙车钥匙的玩家）、测试机甲在单人 `PostUpdate` 中立即中断帝皇之子无伤连杀。
    - 监测单人非试用态下 `DoctrinePlayer.CooldownTicks` 从 `>15` 骤降为 `0`（`/legion cd`、`/wh40k wrath reset`、O 面板重置冷却；已在 `UpdateDead` / `OnRespawn` 同步基线避免死亡自然走完误判），施加冷却等长 +120t 阻断窗口。
    - 监测 O 面板打开时的非药水/非护士瞬间满血（`>=21 HP` 至满血），施加 30s 阻断窗口并清零无伤连杀。
    - `OathSystem` 监测单人时间骤跳至子夜（`Main.nightLength * 0.5`，排除自然黄昏与日晷/月晷加速），在次日黎明前禁用午夜领主（#11）的 `!Main.dayTime` 快捷条件（恐惧印记/战技仍可正常推进）。
  - **防线污染重进持久化**：`OathSystem` 重写 `SaveWorldData` / `LoadWorldData`（无污染或非正式防线时不写入，1.1.0 存档完全兼容），通过 `_loadedDefenseTainted` 消除与 `Crusade.LoadWorldData` 的加载顺序依赖，重进后仍维持防线污染拦截。
  - **帝国之拳挡弹（#3）防机关刷分**：`OathProjectileTracker.PreAI` 在 `DoctrineZoneProj.AI()` 拦截前按相同半径统计有效敌方非机关/非测试弹幕数（过滤 `p.trap`、全部原版机关弹幕 ID 与 `ShotOrigin.Test/Trial`），`PostAI` 将增量夹紧至该有效数并额外要求 `HasNearbyValidCombatNpc(1800f)`。

### 6. [Review-encounters R-08] 单人暂停时钟
- **核实结果**：确认为必现缺陷。单人暂停/Autopause 期间 `Main.GameUpdateCount` 继续递增，导致 `OathCombatNpc` 8 秒归属窗过期。
- **修复**：
  - `OathCombatNpc.HitSlot` 改用 `int RemainingTicks`（命中设 `480`，在 `PostAI` 中每游戏帧递减，归零置 `Active = false`），暂停期间自然冻结。
  - `OathSystem` 维护仅在非菜单游戏帧递增的 `WorldTicks`，替换 `OathPlayer` 中其余 `Main.GameUpdateCount` 依赖。

---

## 供主 Agent 外部调用的非破坏性 API（P2-3 / P2-4）

在 `Warhammer40kMod.Common.Oaths.OathPlayer` 上已提供：

1. **P2-3（暗黑天使等离子蓄热 -20% 防临界熔毁）**：
   - **推荐调用**：`public float ApplyPlasmaHeatModifier(float amount)`
     - 在 `WarhammerPlayer.AddPlasmaHeat(float amount, bool isOvercharge)`（或等效 `Heat.cs`）第一行调用：
       ```csharp
       amount = Player.GetModPlayer<OathPlayer>().ApplyPlasmaHeatModifier(amount);
       ```
     - **非破坏性保证**：暗黑天使特长生效时返回 `amount * 0.80f`，否则原样返回；同时自动标记本帧已缩放，`OathPlayer.PostUpdate()` 会跳过旧的事后 `-20%` 回退，绝不双重扣减；在主 Agent 接入前旧回退仍保持工作。
   - **只读倍率属性（如需查询/UI 展示）**：
     - `public float PlasmaHeatGainMultiplier`（生效时 `0.80f`，否则 `1f`）
     - `public float PlasmaCoolRateMultiplier`（生效时 `1.35f`，否则 `1f`；注意当前 `+0.17f` 被动额外散热仍在 `OathPlayer.PostUpdate` 中执行，若外部改用 `PlasmaCoolRateMultiplier` 需告知或同步移除该行以免叠加）

2. **P2-4（K 面板特长生效标签）**：
   - 已有 `public bool IsActiveBonus(LegionId id)`（直接复用，无需新增）：
     ```csharp
     bool traitLive = oath != null && oath.IsActiveBonus(_previewLegion);
     ```

## 遗留项（按分工不在本次修改范围内）
- `WarhammerPlayer.AddPlasmaHeat`（或 `Heat.cs`）接入 `ApplyPlasmaHeatModifier`（P2-3）。
- `DoctrineUI.cs` 接入 `oath.IsActiveBonus(_previewLegion)`（P2-4）。
- `DoctrineTargetFilter.CanGrantMastery` 与 `DoctrinePlayer.AwardMasteryServer` 的熟练度防刷隔离（R-06 第 3 点）。
- `WarhammerCommand.SetClock` 同步 `Crusade` 昼夜边沿防切夜触发黄昏防线（R-08 第 2 点）。
- 隔离编译、专服/单人实机回归与打包（由主 Agent 负责）。
