# 《泰拉沦陷》1.1.0 · 动力甲冲刺/俯冲实机阻断修复交接（`thruster-fix`）

本轮针对 `qa-v11.md` 报告的两项 `PowerArmor.cs` 实机阻断缺陷（缺陷 1：`PreUpdateMovement` 读取已被原版清空的 `releaseLeft/releaseRight/releaseJump`；缺陷 2：`IsGrounded` 受重力预加 `velY=0.4` 影响在平地恒假并导致 `_airTicks` 无限累加）实施定向修复，完整保留 `motion-fix.md` 已合入的竞态与迟到网络消息修复，并完成全量隔离实机回归（`cold` + `single` 33/33 + `duo` Host/P1/P2 全通过，全日志 0 ERROR）。

---

## 1. 修改范围与校验哈希

严格遵守文件独占边界，仅修改以下 3 个正式源码文件，未触碰测试代码、本地化文件或其他模块：

| 文件 / 产物 | SHA-256 | 说明 |
| --- | --- | --- |
| `Warhammer40kMod/Common/Players/PowerArmor.cs` | `f836500e0a1c6c8c7375d7ffc67e08d7c705103d5aee2facecab4c142b830fd9` | 核心修复：边沿捕获、地面/平台/斜坡/下落判定、二段跳与俯冲一致性、冲刺首帧残影与朝向锁定、坐骑纵深守卫 |
| `Warhammer40kMod/Common/Systems/SuitOrders.cs` | `39e1fa43fac8aa26387b399ac80dc7ab19447ddd9ada50bca75cbaf513315385` | 客户端 `ReceiveArmor` 迟到动作过滤补充 `target.mount.Active` |
| `Warhammer40kMod/Content/Projectiles/ThrusterImpact.cs` | `903aa6b076ae48c84ddf5f0e90d4cce14a4a530943308398aadcbf45eb70d16f` | `ThrusterDashWake.AI()` 存活守卫补充 `owner.mount.Active`（保留 `motion-fix` 归属端早停边界） |
| 实测源码树（`obj/wrathcheck-vqlsaj_f` 快照） | `83f2a06304d9c63706b6c55dbb44eaf50fdd2d96c587bd4ad178286eed68742d` | 隔离编译 0 errors, 0 warnings |
| 隔离构建 `Warhammer40kMod.tmod`（v1.1.0） | `924ccb071728a801e965ea894ef475fe11382f0db0a2fb3056bb6ba0d0c3351d` | `obj/wrathcheck-vqlsaj_f/artifacts/Warhammer40kMod.tmod` |
| 探针 `WrathCheck.tmod` | `651586362faf26f3d6a8c6e5ed64dcd66f6d3b0d18efd5a6487249bbcb6fafe3` | 隔离编译 0 errors, 0 warnings（未修改探针源码） |

---

## 2. 修复内容与机制说明

### 2.1 可靠上升沿捕获（兼容原版输入与 `ModPlayer.SetControls` 加载顺序）
- **根因**：原版 `Player.Update` 在 `PostUpdateEquips()` 与 `PreUpdateMovement()` 之间执行 `DashMovement()`/`HorizontalMovement()`/`JumpMovement()`，将 `releaseLeft/releaseRight/releaseJump` 清为 `false`；同时因 `WrathCheck` 等扩展模组声明 `modReferences = Warhammer40kMod`，其 `ModPlayer.SetControls()` 晚于 `PowerArmor.SetControls()` 执行，不能在 `PowerArmor.SetControls()` 采样。
- **实现（`PowerArmor.cs`）**：
  - 新增自维护边沿状态 `_prevControlLeft / _prevControlRight / _prevControlJump` 及单帧脉冲 `_pressedLeftThisTick / _pressedRightThisTick / _pressedJumpThisTick`（在 `ResetEffects()` 清零，在 `ResetTransientStates()` 置 `_prev*=true` 防止进世界/重生/死亡首帧误触发）。
  - 在 **`PostUpdateEquips()`**（所有 `ModPlayer.SetControls()` 均已完成、且原版 `DashMovement()`/`JumpMovement()` 与重力叠加尚未执行）统一采样上升沿：
    - 当 `InputBlocked || Player.dead || Player.ghost` 时，脉冲清零、`_prevControl* = true`、清空双击窗口 `_tapDir = _tapWindow = 0`，避免关闭 UI/聊天/选项窗口或解除失焦当帧按住按键产生伪边沿；
    - 正常帧按 `control && !_prevControl` 生成单帧上升沿，支持 1-tick 连按双击，持续按住不重复触发。
  - `CheckDirectionalDashInput()` 改为读取 `_pressedLeftThisTick` / `_pressedRightThisTick`，不再依赖 `Player.releaseLeft/releaseRight`；`WantsDiveTrigger()` 改为读取 `_pressedJumpThisTick`，不再依赖 `Player.releaseJump`。

### 2.2 站立重力 / 平台 / 斜坡 / 下落地面判定与二段跳防抢占
- **根因**：`PreUpdateMovement()` 阶段原版已向 `velocity.Y` 叠加重力（平地站立 `velY = +0.4`），导致旧 `IsGrounded()`（`Math.Abs(velocity.Y) > 0.05f`）恒返回 `false`，`_airTicks` 持续涨到 `237+`；且旧版在 `PreUpdateMovement()` 才更新 `_airTicks`，与先执行的 `JumpJets.CanStart()` 存在 1 帧状态分叉。
- **实现（`PowerArmor.cs`）**：
  - 将地面与空中帧计数 `_groundedAtStartOfTick` / `_airTicks` 前移至 **`PostUpdateEquips()`**（碰撞后、重力前 `velocity.Y` 洁净）统一计算一次；`JumpJets.CanStart()` 与 `PreUpdateMovement()` 中的 `CheckDiveInput()` 调用同一 `WantsDiveTrigger()`（并补齐 `ClassicMode` 守卫），确保二者 100% 一致：
    - 站立于实心地面、木平台、半砖或斜坡时 `_groundedAtStartOfTick == true` 且 `_airTicks == 0`，按 `下+跳` 绝不误触俯冲（木平台正常下穿、地面正常起跳）；
    - 空中条件不满足（`_airTicks < 4`、冷却中、燃料不足、水下非人鱼、反重力、`ClassicMode`）时 `WantsDiveTrigger()` 返回 `false`，`JumpJets` 二段跳不被抢占；
    - 空中满足全部俯冲条件时，`JumpJets.CanStart()` 抑制二段跳且不消耗可用次数，同帧 `PreUpdateMovement()` 稳定进入 `StartDive()`。
  - 重写 `HasGroundSupport(bool acceptPlatforms)`、`IsFloorTileSupporting()`、`IsCeilingTileSupporting()` 与 `IsGrounded()`（纯 `Main.tile` 读取，不调用有静态副作用的 `Collision.SlopeCollision`）：
    - 速度门槛 `vy = velocity.Y * gravDir ∈ [-0.05, Clamp(gravity, 0.05, 0.8) + 0.05]`：上升起跳与真正下落（`vy > gravity + 0.05`，含下落经过平台）直接判空中；
    - 贴片判定同时覆盖平地实心块、顶面平台（仅在顶面 `[-3, +4]px` 生效，下穿即脱地）、半砖（`tileTop + 8`）、斜坡/楼梯（`SlopeDownLeft/Right`）及反重力顶面（`gravDir < 0` + `SlopeUpLeft/Right`）。
  - `PostUpdate()` 俯冲落地检测同步改用 `HasGroundSupport(acceptPlatforms: !Player.controlDown)`，保留按住下键穿透平台直砸实地的能力，并兼容半砖与斜坡着陆。

### 2.3 冲刺视觉/位移/命中、坐骑与 `motion-fix` 保留
- `StartDash()` 在客户端首帧写入初始残影 `DashAfterPos[0] / DashAfterAlpha[0]`，`UpdateDashMovement()` 在高速段维持 `Player.direction` 与 `DashDirection.X` 一致，防止中段反向闪烁；真实位移（Astartes `15.8 px/tick` / Terminator `13.8 px/tick`）与 `ThrusterDashWake` 命中及 `GrantDashContactGrace()` 完整生效。
- 完整保留 `motion-fix.md` 全部改动：`StartDash` 先发 `FieldOrders.SendArmorDash`（PacketKind 80）再生成 `ThrusterDashWake`、`ThrusterDashWake.AI()` 仅归属端执行 `!armor.IsDashing` 早停、死亡/入机甲迟到包排空过滤；并在 `PowerArmor.StartDash / StartDive / TriggerDiveSlamImpact / StartDonningSequence`、`SuitOrders.ReceiveArmor` 与 `ThrusterDashWake.AI()` 补充 `mount.Active` 纵深守卫。

---

## 3. 全量隔离实测结果

执行命令（复现与验收一致）：
```bash
python3 -B tools/check_content.py
python3 -B tools/wrathcheck/run.py --source Warhammer40kMod --suite all --fixture obj/wrathcheck-hec51z4s/fixture
```

### 3.1 最终通过归档：`obj/wrathcheck-vqlsaj_f`（**OVERALL: PASS**）
- 报告文件：`obj/wrathcheck-vqlsaj_f/summary.json`
- 静态校验：`check_content.py` **PASS**（704 对中英键、60 物品、26 NPC、132 张 2px 网格图、35 音效、4 音乐）
- `cold`（无探针纯冷启动，中文）：**PASS**（稳态 `10.08s`，`0 ERROR`）
- `single`（单人全量强断言，中文）：**PASS（`33/33 PASS`，`0 FAIL`，`0 deferred`，`20 stills`，`0 ERROR`）**
  - `armor_astartes_donning`：**PASS**（`def=38, noFall=True, jets=True, donStarted=True, donMaxProg=0.98, donDone=True`）
  - `backpack_jumpjets`：**PASS**（`jumpJetsActive=True, heightGainPx=172.4`）
  - `backpack_dash`：**PASS**（`triggered=True, finished=True, cdSeen=True, fuel=100.0->55.0, wakeProjs=1, hits=1, dmg=53`；`events.jsonl` 证实平地站立全程 `air=0`，`pt=155` `tapDir=1, tapWin=14` → `pt=156` `tapWin=13` → `pt=157` `dashing=true, fuel=55`）
  - `backpack_dive`：**PASS**（`stages=T:True/D:True/R:True/EndNone:True, cdSeen=True, slamProjs=1, ripples=2, hits=4, dmg=279`；`events.jsonl` 证实 `pt=285` `air=15, cD=true, cJ=true, diving=true, fuel=50`）
  - `armor_terminator_donning` / `armor_terminator_ironhalo`：**PASS**
- `duo`（本机回环 `127.0.0.1:60070` 专用服 + 双中文客户端）：**PASS（`0 ERROR`）**
  - **Host**：`6/6 PASS`，其中 `duo_host_armor_dash_pkt80`: `p1Dash=True, p2Dash=True`
  - **P1（Vanguard · 阿斯塔特）**：`7/7 PASS`，其中 `duo_client_armor_dash_pkt80`: `localDash=True, cd=True, wakeProjs=1, wakeHits=3, sawRemoteDash=True`
  - **P2（VanguardB · 终结者）**：`6/6 PASS`，其中 `duo_client_armor_dash_pkt80`: `localDash=True, cd=True, wakeProjs=1, wakeHits=2, sawRemoteDash=True`

### 3.2 关键验收静帧（已人工目检）
- 单人冲刺实景（真实位移、双喷口尾焰、燃料 `55%`、命中 `53` 伤害）：
  `obj/wrathcheck-vqlsaj_f/single/stills/05_backpack_dash.png`
- 单人俯冲落地实景（此前阻断未生成，现已正常产出；燃料 `50%`、冲击波与双侧余波命中双靶）：
  `obj/wrathcheck-vqlsaj_f/single/stills/06_backpack_dive.png`
- 双人联机 P1 阿斯塔特冲刺同步（PacketKind 80）：
  `obj/wrathcheck-vqlsaj_f/duo/P1/stills/duo_p1_dash_pkt80.png`
- 双人联机 P2 终结者冲刺同步（PacketKind 80，冰青推进尾焰与高额冲撞伤害）：
  `obj/wrathcheck-vqlsaj_f/duo/P2/stills/duo_p2_dash_pkt80.png`

---

## 4. 其他模块问题上报（供统筹 / 机甲与 QA 负责人跟进）

在首轮全量实测（`obj/wrathcheck-7njipn_c`）中，本模块所有单项（含 `backpack_dash`、`backpack_dive` 及 `duo` 三端全部检查）均已通过，但 `single` 偶发出现 1 项与本模块无关的失败：`walker_dreadnought`（`groundSlam=1/0`，`12_walker_dreadnought.png` 显示在 `_phaseTick=104` 主炮阶段，无畏右键震地冷却已读秒 `1.1s` 且左侧可见已释放的蓝色 `SeismicWave`，导致 `_phaseTick=132` 阶段冷却未好、`groundSlamHits=0`）。

- **定位根因**：`Warhammer40kMod/Common/Players/WalkerPilot.cs` 在 `SetControls()` 中直接缓存 `_right = Player.controlUseTile;`。由于 `Warhammer40kMod` 早于 `WrathCheck` 加载，若测试运行期间宿主机鼠标/触控板偶发右键输入，`WalkerPilot.SetControls()` 会在 `WrathCheck.SetControls()` 覆写 `controlUseTile=false` 之前锁存该右键信号。第二轮复测（`obj/wrathcheck-vqlsaj_f`）中未触发宿主机右键，`walker_dreadnought` 恢复 **PASS**（`groundSlam=1/2`）。
- **建议**：交由 `engines` 或 QA 负责人评估是否将 `WalkerPilot` 输入采集移至 `PostUpdateEquips()` 或由测试探针屏蔽宿主机鼠标键位输入（本任务未触碰 `WalkerPilot.cs` 与 `WrathCheck`）。

---

## 5. 剩余风险与边界说明

1. **斜坡/半砖/多层木平台实景手感**：自动化隔离竞技场为平坦草地，斜坡走下、锤击半砖、多层木平台连续下穿、反重力药水与深水中止俯冲等分支均已按 tML 物理周期完成逻辑与边界校验，但未在隔离测试中搭建对应地形用例，建议发版前人工跑图抽检。
2. **中英混合联机与高延迟网络**：本轮按指令完成了 `zh-Hans + zh-Hans` 回环双人联机全量实测并通过；`zh-Hans + en-US` 混语及高 RTT（>150ms）下俯冲着陆/瞬时上坐骑或死亡的 PacketKind 80 边际竞态尚未在广域网实测。
3. **第三方模组在 `PostUpdateEquips` 之后改写 `Player.control*`**：若外部模组不走 `ModPlayer.SetControls()` 而是在 `PostUpdateEquips()` 之后强行注入方向/跳跃键，则不会触发本次边沿采样（属非标准输入钩子范畴）。
