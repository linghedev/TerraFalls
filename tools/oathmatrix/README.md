# `tools/oathmatrix` — 24 军团誓约判定、特长隔离与暗黑天使热量门槛单机矩阵探针

面向《泰拉沦陷》1.2.0 `Common/Oaths` 与 `WarhammerPlayer.AddPlasmaHeat` 的轻量级、独立可运行单机隔离测试探针与 Python Runner。

设计原则：
- **仅单机**：聚焦 24 军团逐项判定与特长/套装/热量逻辑矩阵；双人联机包 91/92 同步仍由 `tools/oathcheck --suite duo` 负责。
- **精简复用**：Python 侧直接复用 `tools/build_local.py` 与 `tools/oathcheck/run.py` 的通用运行时、日志审计、子进程保护和配置函数，不复制整套其他 runner，也不包含大资源或存档。
- **零篡改真实判定**：绝不修改生产代码，绝不在探针中抄写判定实现代替调用，绝不直接写入通过标记；所有隔离存档预置均显式记录在 `result.json -> presets`。
- **结果分级标注**：JSON 中每条检查与每个军团均显式标注 `scope`（`live_combat_hook` / `controlled_state_plus_real_judgment` / `internal_api_reflection`）与 `logicOnlyNote`，区分“触发真实游戏钩子”与“逻辑/状态受控测试（非全流程实战）”。

---

## 用法

```bash
# 推荐：主集成传入已构建的 Warhammer40kMod.tmod 并复用本地隔离 fixture
python3 -B tools/oathmatrix/run.py --tmod <path/to/Warhammer40kMod.tmod> --fixture obj/wrathcheck-hec51z4s/fixture

# 自动发现最新可用隔离 fixture（obj/wrathcheck-*/oathcheck-*/frontcheck-*/oathmatrix-*）
python3 -B tools/oathmatrix/run.py --tmod <path/to/Warhammer40kMod.tmod>

# 强制在本次 obj/oathmatrix-*/fixture 内新建单机基座
python3 -B tools/oathmatrix/run.py --tmod <path/to/Warhammer40kMod.tmod> --fixture fresh --lang en-US
```

### 参数

| 参数 | 说明 | 默认值 |
| --- | --- | --- |
| `--tmod <path>` | 指定预构建的 `Warhammer40kMod.tmod`（与 `--source` 互斥） | — |
| `--source <dir>` | 可选：从源码快照隔离编译 `Warhammer40kMod` | — |
| `--fixture <path\|auto\|fresh>` | 复用只读隔离基座（校验前后 SHA-256 不变）、自动发现或重建 | `auto` |
| `--lang` | `zh-Hans` 或 `en-US` | `zh-Hans` |
| `--timeout` | 单机超时秒数 | `240` |
| `--no-merge-loc` | 仅 `--source` 模式下跳过向隔离快照合并 `production/ThreeFronts/*.json` | 否 |

### 输出产物

全部写入本次隔离目录 `obj/oathmatrix-<随机>/`：
- `summary.json`：顶层汇总（含 `passed`、`.tmod`/探针 SHA-256、fixture 前后 SHA-256 校验、日志审计与 `matrix` 详情）。
- `matrix/result.json`：结构化矩阵结果，包含 `scopeLegend`、`presets`、`legionJudgments`（24 项，每项含 `deny` / `allow` 详细计数）、`legionTraits`（24 项，含单激活计数与防叠加泄漏校验）及 `checks`。
- `matrix/events.jsonl` 与 `matrix/client.log`：完整运行轨迹与日志。

---

## 覆盖范围

### 1. 24 军团誓约判定矩阵（`legionJudgments`，每军团 ≥1 拒绝 + ≥1 允许）

全部通过真实生产判定链（`Projectile.Damage -> OathPlayer.ModifyHitNPCWithProj -> HandleResolvedHitInfo -> OathCombatNpc.RecordValidatedHit -> OnKill -> EvaluatePlayerKill -> EvaluateKillCondition -> ServerAdvanceOath`，或对应专属系统钩子）执行，且每个拒绝样本均额外断言目标确实死亡/被拦截，防止漏命中产生假通过。

| # | 军团 | 拒绝样例（预期 Δ=0） | 允许样例（预期 Δ=+1） | `scope`（逻辑/实战分级） |
|---|---|---|---|---|
| 0 | DarkAngels | 非等离子 `Bullet` 击杀僵尸 | `PlasmaBoltProjectile` 击杀僵尸 | `live_combat_hook` |
| 1 | WhiteScars | 静止地面（`vel=0`）击杀 | `PostUpdate` 维持高速（`vel=9.0 >= 6.5`）击杀 | `controlled_state_plus_real_judgment` |
| 2 | SpaceWolves | 48px 近距击杀无霜火/流血僵尸 | 48px 近距击杀 `BuffID.Frostburn` 僵尸 | `live_combat_hook` |
| 3 | ImperialFists | 真实 `DoctrineZoneProj` 拦截 `PoisonDartTrap`（`trap=true`，验证 `InterceptCount` 递增但被 `OathProjectileTracker` 过滤） | 同护盾拦截敌对 `ChaosBoltProjectile`（附近存在有效战斗 NPC） | `live_combat_hook` |
| 4 | BloodAngels | 落地状态（`IsPlayerGrounded=true`）击杀 | 滞空（地面上 110px，`vy=-1.5`）击杀 | `controlled_state_plus_real_judgment` |
| 5 | IronHands | 满血击杀低血低防僵尸（100 HP / 6 DEF） | 满血击杀真实 `NecronWarrior`（185 HP / 16 DEF） | `controlled_state_plus_real_judgment` |
| 6 | Ultramarines | 反射触发 `Crusade.Start(sandbox=true)` + `Finish(true)` 经真实 `OathSystem.PostUpdateEverything()` 拒绝 | `ResetTest()` 保持 `Serial` 递增后触发 `Start(sandbox=false)` + `Finish(true)` 经真实 `OathSystem` 结算 `1/1` 并授勋 | `internal_api_reflection` |
| 7 | Salamanders | 击杀无燃烧/浸油僵尸 | 击杀 `BuffID.OnFire3` 僵尸 | `live_combat_hook` |
| 8 | RavenGuard | `DisableCrit` 非暴击 `Bullet` 击杀 | `SetCrit` 必暴 `Bullet` 击杀 | `controlled_state_plus_real_judgment` |
| 9 | EmperorsChildren | 脱甲击杀僵尸（Δ=0）；额外：穿甲连杀 `+1` 后触发真实 `Player.Hurt(90)` 验证 `OnHurt` 将连杀归零（`1 -> 0`） | 穿阿斯塔特套无伤击杀僵尸 | `live_combat_hook` |
| 10 | IronWarriors | `FieldRay(RayKind.Las)` 非攻城光束击杀 | `FieldRay(RayKind.Gauss)` 攻城光束击杀（同步验证 P1-2 高斯映射修复） | `live_combat_hook` |
| 11 | NightLords | 白昼无恐惧击杀僵尸 | 白昼通过反射 `DoctrineCombatNpc.ApplyTerror(300)` 后击杀 | `internal_api_reflection` |
| 12 | WorldEaters | 满血（100% > 75%）用近战 `StormJavelin` 击杀 | 低血（240/400 = 60% ≤ 75%）用近战 `StormJavelin` 击杀 | `controlled_state_plus_real_judgment` |
| 13 | DeathGuard | 击杀无毒/酸毒僵尸 | 击杀 `BuffID.Venom` 僵尸 | `live_combat_hook` |
| 14 | ThousandSons | 远程 `Bullet` 击杀 | 魔法 `FieldRay(RayKind.Warp)` 击杀（验证首帧魔法归类） | `live_combat_hook` |
| 15 | SonsOfHorus | 击杀 `lifeMax=150`（<300）非首领僵尸 | 击杀 `lifeMax=350`（≥300）精英僵尸 | `live_combat_hook` |
| 16 | WordBearers | 击杀无咒火/暗影焰/连祷僵尸 | 仅挂反射 `DoctrineCombatNpc.ApplyLitany` 后击杀（同步验证 P0-1 `OnKill` 顺序保留 `LitanyTicks`） | `internal_api_reflection` |
| 17 | AlphaLegion | 72px（<352px）近距击杀 | 440px（≥352px）远距击杀 | `live_combat_hook` |
| 18 | BlackTemplars | 非帝国近战 `StormJavelin` 击杀 | 帝国近战 `PowerArc` 击杀 | `live_combat_hook` |
| 19 | GreyKnights | 击杀非混沌 `TyranidHormagaunt` | 击杀 `ChaosSpaceMarine` | `live_combat_hook` |
| 20 | Deathwatch | 击杀非异形 `ChaosSpaceMarine` | 击杀 `TyranidHormagaunt` | `live_combat_hook` |
| 21 | BlackLegion | 击杀非首领僵尸 | 击杀真实首领 `NPCID.KingSlime`（`boss=true`，预降血至 50） | `controlled_state_plus_real_judgment` |
| 22 | BloodRavens | `DisableCrit` 非暴击远程 `Bullet` 击杀 | `SetCrit` 远程暴击 `Bullet` 击杀 | `controlled_state_plus_real_judgment` |
| 23 | Carcharodons | 满血（100/100）一击近战 `StormJavelin` 击杀 | 半血以下（40/100）近战 `StormJavelin` 击杀 | `controlled_state_plus_real_judgment` |

### 2. 24 军团特长跟随所选军团、不叠加与套装/摘下失效（`legionTraits` + `armor_isolation`）

- 全部 24 军团授勋（经 `OathPlayer.LoadData` 预置）后逐一切换：
  - 验证每个军团的 `IsActiveBonus(id) == true`、全 24 军团同时激活数严格为 `1`、无跨军团属性泄漏（魔力上限 / 暗黑天使热量倍率 / 防御），且真实观测到每个军团在 `OathPlayer.PostUpdateEquips()` 中对应的属性/免疫增量（`NightLords` 同步校验白昼地表不生效、夜间 `Main.time=1200` 生效）。
- 套装与摘下矩阵（以 `ThousandSons` +40 魔力上限为对照）：
  - 阿斯塔特全套生效 -> 终结者全套生效 -> 仅摘头盔（2/3）立即失效 -> 全脱（0/3）失效 -> 侦察兵全套（非动力甲）失效 -> 阿斯塔特+终结者混穿失效 -> 重新穿齐阿斯塔特恢复 -> 切至 `SpaceWolves` 立即切换为 `+12%` 近战攻速且魔力恢复基线 -> 切至未授勋军团零激活。

### 3. 暗黑天使热量过载门槛（`dark_angels_heat`）

直接调用真实 `WarhammerPlayer.AddPlasmaHeat(amount, isOvercharge)`（不依赖被动散热速率细节，避免受热量冷却流程改动影响）：
1. 对照（未授勋暗黑天使 + 阿斯塔特）：`85 + 18 = 103 >= 100` 触发过载熔毁（返回 `true`、`PlasmaHeat == 0`、挂 `PlasmaOverheat`）。
2. 已授勋暗黑天使 + 阿斯塔特：`85 + 18 × 0.80 = 99.4 < 100` 不熔毁（返回 `false`、`PlasmaHeat ≈ 99.4`），且下一帧在 `HeatDecayDelay > 0` 期间仍维持 `99.4`（验证 `OathPlayer.PostUpdate` 未二次扣减 `-20%`）。
3. 越过减免后门槛：从 `99.4` 再加 `AddPlasmaHeat(2, true)`（`99.4 + 1.6 = 101 >= 100`）正常熔毁。
4. 终结者全套下同样减免不熔毁。
5. 摘下头盔（2/3）后 `85 + 18` 立即恢复熔毁。
6. 切至 `Ultramarines` 后 `85 + 18` 立即恢复熔毁。
7. `isOvercharge: false` 在 `95 + 18 × 0.80` 下钳制至 `100` 且不触发熔毁。

### 4. 反刷与序列化回归（`anti_farm_save`）

- 试用模式（`LegionDebugApi.UnlockAll`）下攻击僵尸确认写入 `OathCombatNpc.TaintedByDebug == true`，退出试用后用等离子弹补刀击杀进度仍为 `0`。
- `OathPlayer.SaveData` / `LoadData` 内存 `TagCompound` 往返一致性校验。

---

## 限制与明确边界

1. **逻辑与钩子矩阵，非全流程实战替代**：
   - 本探针在平整隔离场中采用固定目标、受控状态（速度、滞空、血量、暴击、时间、`LoadData` 授勋、`AddPlasmaHeat` 阈值调用）及少量内部状态反射（`Crusade.Start/Finish/ResetTest`、`DoctrineCombatNpc.ApplyTerror/ApplyLitany`），用于高密度覆盖全部 24 军团的真实判定分支。
   - **未覆盖**完整 3 波次防线自然清怪、完整 24 支战技全冷却演出、真实机甲驾驶（`WalkerPilot`）进出交互、多人专服包 92 网络同步、K 面板截图及跨进程磁盘重进；这些场景分别由 `tools/oathcheck` 与 `tools/doctrinecheck` 承担。
2. **不测被动冷却速率曲线与调试飞行细节**：
   - 为避免与并行修改的调试辅助飞行和热量冷却流程耦合，暗黑天使测试锁定在 `AddPlasmaHeat` / `ApplyPlasmaHeatModifier` 过载门槛与防二次扣减，不校验每帧散热速率常量。
3. **本任务静态编写，未在本会话执行实机验证**：
   - 按协作要求未启动 tModLoader / Steam、未执行编译，待主集成使用真实游戏与已构建 `.tmod` 运行验证。
