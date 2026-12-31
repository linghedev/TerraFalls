# 《泰拉沦陷》1.1.0 · 帝皇之怒实机测试报告（QA v1.1）

- **测试角色**：B 实机测试子代理（独占 `tools/wrathcheck/` 与本报告，未修改任何正式源码）
- **测试时间（UTC）**：`2026-12-24T08:26:10Z`
- **总体结论**：**FAIL（阻断放行 — 存在 2 处 `PowerArmor.cs` 正式代码真实缺陷导致冲刺/俯冲及多人 80 号包冲刺同步均无法触发）**
- **核心汇总（零 `deferred_baseline`，全日志 0 ERROR）**：
  - 静态资产与本地化校验：`check_content.py` **PASS**（698 对中英键、60 物品、26 NPC、132 张 2px 网格透明图、35 音效、4 音乐）；`merge_localization.py` **PASS**（6 模块 246 键已完整合入且幂等）
  - `cold`（无探针纯冷启动）：**PASS**（稳态 `10.08s`，0 ERROR）
  - `single`（单人全量强断言回归）：**FAIL**（`29/31 PASS`，`2 FAIL`，`0 deferred`，0 ERROR；失败项为 `backpack_dash`、`backpack_dive`）
  - `duo`（本机双人专用服 + 双客户端联机）：**FAIL**（`Host 5/6`、`P1 6/7`、`P2 5/6`，`0 deferred`，0 ERROR；三端唯一失败项均为 `armor_dash_pkt80`，其余 `PacketKind 83` 军团同步、MP 禁调试、武器、双机甲、双支援全部通过）

---

## 1. 构建产物、隔离边界与校验哈希

本次实测严格遵守隔离规范：将当前最新 `Warhammer40kMod/` 源码拷贝至 `obj/wrathcheck-6lrv5986/source_snapshot/Warhammer40kMod` 隔离编译（不等待并行改动、不修改原源码、不安装到用户 `Mods`、不读写用户真实存档、静音 `Volume=0` 窗口化、零音视频录制、零 OS 桌面键鼠模拟），复用 `obj/wrathcheck-hec51z4s/fixture` 既有隔离世界与角色（`WrathField.wld/.twld`、`Vanguard.plr/.tplr`、`VanguardB.plr/.tplr`）。

| 产物 / 标识 | 路径 / 值 |
| --- | --- |
| 实测工作区（完整保留可复核） | [obj/wrathcheck-6lrv5986/summary.json](../../obj/wrathcheck-6lrv5986/summary.json) |
| 复用隔离 Fixture | `obj/wrathcheck-hec51z4s/fixture`（与 1.0.0 基线同档，验证旧存档向前兼容） |
| 源码快照目录 | `obj/wrathcheck-6lrv5986/source_snapshot/Warhammer40kMod` |
| 源码树 SHA-256 | `bef31a808b096067a303eedd6a619e7a45933228ab4b42d32537e9d4bbcd45b5` |
| 隔离构建 `Warhammer40kMod.tmod`（v1.1.0） | `obj/wrathcheck-6lrv5986/artifacts/Warhammer40kMod.tmod` |
| `Warhammer40kMod.tmod` SHA-256 | `ccd18a015682c89d0a8d81894ab9283dd437eff86b9ba4e8db1d98de2a34c689` |
| `WrathCheck.tmod` 探针 SHA-256 | `da1f488bcb2332c66fb282f8760d5c6c5d202661ece63c34421a988144032002` |
| 编译结果 | `Warhammer40kMod` **0 errors, 0 warnings**；`WrathCheck` **0 errors, 0 warnings** |
| 本地化合并检测 | 6 模块（`access/armor/arsenal/engines/hud/legions.json`，246 键）已合入原 HJSON（`zh: +0 ~0`, `en: +0 ~0`, `idempotent=True`），副本未需额外覆写 |
| 1.0.0 → 1.1.0 注册表兼容性 | 60 物品 / 26 NPC / 5 Buff / 2 坐骑 **0 移除、0 断链**（详见 [catalog.json](../../obj/wrathcheck-6lrv5986/single/catalog.json)）；新增 4 组快捷键、30 个弹幕、698 对双语键 |

> **说明**：本次开发过程中在 `obj/wrathcheck-9a7jukb3` 与 `obj/wrathcheck-x7cakqs6` 先行定位并修复了探针自身一处隔离缺陷（未同步写入 `PlayerInput.MouseX/Y` 导致宿主机光标在 UI 渲染阶段漏入并误点左下角军团徽章、进而阻断无畏部署）。修正探针后，`walker_dreadnought` 与全量流程均稳定复现，最终正式归档数据统一以 `obj/wrathcheck-6lrv5986` 为准。

---

## 2. 真实阻断缺陷与问题清单

### [P0 · 阻断] 缺陷 1：`PowerArmor.PreUpdateMovement()` 读取已被原版清空的 `releaseRight` / `releaseLeft` / `releaseJump`，导致方向冲刺与背包俯冲在真实游戏中完全无法触发

- **涉及文件与位置**：
  - `Warhammer40kMod/Common/Players/PowerArmor.cs`：`PreUpdateMovement()`（L360）、`CheckDirectionalDashInput()`（L409–410）、`WantsDiveTrigger()`（L239–250）
- **实测现象**：
  - 单人实机输入双击右方向（`pt=155` 按下 → `pt=156` 松开 → `pt=157` 再次按下）：`backpack_dash` **FAIL**（`triggered=False, fuel=100.0->100.0, wakeProjs=0, hits=0, dmg=0`）。
  - 单人空中起跳松开跳跃后再按 `下 + 跳`（`pt=285`）：`backpack_dive` **FAIL**（`stages=T:False/D:False/R:False, slamProjs=0, ripples=0, hits=0, dmg=0`）。
  - 双人联机 P1（阿斯塔特）与 P2（终结者）双击右方向冲刺：`duo_host_armor_dash_pkt80`、`duo_client_armor_dash_pkt80` **三端均 FAIL**（因本地客户端永远无法进入 `StartDash`，`PacketKind 80` 冲刺同步路径无法经由真实操作触发）。
- **逐帧 Hook 根因证据**（摘自 [obj/wrathcheck-6lrv5986/single/events.jsonl](../../obj/wrathcheck-6lrv5986/single/events.jsonl)）：
  - **冲刺第 1 次按下（tick 238 / `pt=155`）**：
    - `SetControls`：`cR=true, rR=true, velY=0`
    - `PostUpdateEquips`：`cR=true, rR=true, velY=0`
    - **`PreUpdateMovement`**：**`cR=true, rR=false, velY=0.4`**（原版 `Player.Update` 已在进入 `PreUpdateMovement` 前将 `releaseRight` 置 `false`！）
  - **冲刺第 2 次按下（tick 240 / `pt=157`）**：
    - `SetControls`：`cR=true, rR=true` → `PostUpdateEquips`：`cR=true, rR=true` → **`PreUpdateMovement`**：**`cR=true, rR=false`**
    - 导致 `PowerArmor.CheckDirectionalDashInput()` 中 `Player.controlRight && Player.releaseRight` 恒为 `false`，`_tapDir` 始终为 `0`。
  - **空中 `下 + 跳` 俯冲（tick 368 / `pt=285`）**：
    - `SetControls`：`cD=true, cJ=true, rJ=true, velY=-3.41`
    - `PostUpdateEquips`：`cD=true, cJ=true, rJ=true, velY=-3.41`
    - **`PreUpdateMovement`**：**`cD=true, cJ=true, rJ=false, velY=-3.01`**
    - 原版 `JumpMovement()` 在 `PostUpdateEquips` 与 `PreUpdateMovement` 之间执行：此时 `JumpJets.CanStart()` 虽看到了 `rJ=true` 并抑制了二段跳，但随后原版立即把 `releaseJump` 置为 `false`；紧接着 `PowerArmor.PreUpdateMovement()` 调用 `CheckDiveInput() -> WantsDiveTrigger()` 时 `player.controlDown && player.controlJump && player.releaseJump` 恒为 `false`，导致阿斯塔特与终结者均永远无法进入 `StartDive()`。
- **修复建议（交由 `armor` 模块负责人）**：
  - 不在 `PreUpdateMovement()` 中依赖原版 `Player.releaseLeft / releaseRight / releaseJump`；改为在 `PowerArmor` 自身于 `SetControls()` 或 `PostUpdateEquips()` 捕获上升沿（或自维护 `_prevLeft / _prevRight / _prevJump` 边缘检测标志并在 `PreUpdateMovement()` 消费）。

### [P1 · 高危] 缺陷 2：`PowerArmor.IsGrounded()` 在 `PreUpdateMovement()` 时因重力已叠加 `velY=0.4` 而恒返回 `false`，导致站立地面时 `_airTicks` 无限累加

- **涉及文件与位置**：
  - `Warhammer40kMod/Common/Players/PowerArmor.cs`：`IsGrounded()`（L227–236）及 `PreUpdateMovement()`（L366–371）
- **实测证据**（同上 `events.jsonl`）：
  - 角色静止站在平坦草地上（`pt=154..158`）：`SetControls` 与 `PostUpdateEquips` 时 `velY=0`，进入 `PreUpdateMovement` 时原版已先施加重力使 `velY=0.4`（图块碰撞归零发生在 `PreUpdateMovement` 之后）。
  - 因 `IsGrounded()` 第一句判断 `if (Math.Abs(Player.velocity.Y) > 0.05f) return false;`，平地站立时该方法恒假，`_airTicks` 持续涨至 `237 -> 238 -> 239 -> 240 -> 241 -> 242...`。
- **影响**：缺陷 1 修复后，若不并修缺陷 2，角色站在地面或木平台上按 `下 + 跳` 将无法被 `_airTicks < 4 || IsGrounded()` 拦截（破坏木平台防误触），且地面斜向冲刺的 `!grounded` 判定也会失真。
- **修复建议**：将 `_airTicks` 维护移至 `PostUpdate()`（图块碰撞后 `velocity.Y == 0`），或在 `IsGrounded()` 允许 `Player.velocity.Y >= 0f && Player.velocity.Y <= Player.gravity + 0.05f` 并结合脚底 `Collision.SolidCollision(..., acceptTopSurfaces: true)` 判定。

### [P2 / P3 · 非阻断体验观察]

1. **左下角军团徽章（`DoctrineUI`）与原版聊天栏文字重叠**（见 `18_support_orbital_strike.png`、`20_legions_art_cast.png`、`duo_p1_legion_pkt83.png`、`duo_p2_legion_pkt83.png`）：当聊天栏输出提示（如 `/wh40k wrath` 指引、轨道警告、联机加入提示）时，原版聊天文字会覆盖左下角 `x=18, y=screenH-72` 位置的军团状态徽章。
2. **机甲驾驶期间 `DoctrineUI` 徽章未让出/灰化**（见 `12_walker_dreadnought.png`、`13_walker_knight.png`、`duo_p1_walkers.png`）：`TacticalHud` 进入机甲后已自动隐藏，但左下角 `DoctrineUI` 仍显示「就绪 [G] · [K]」，而机甲内按 `G` 实际是被拦截的。
3. **日志常规加载提示（非错误）**：`Warhammer40kMod` 与 `WrathCheck` 在加载期各触发 1 条 tML `ImmediateLoad` 18–34ms `[WARN]`，macOS FNA 触发 1 条已知 `D32S8` 深度格式提示；全部 5 个进程（冷启动、单人、双人 Host/P1/P2）均 **0 `/ERROR]`、0 `/FATAL]`、0 未捕获异常**。

---

## 3. 分套件实测明细（`obj/wrathcheck-6lrv5986`）

### 3.1 纯冷启动（`cold`，无任何测试探针）

- **结果**：**PASS**
- **指标**：`language=zh-Hans`，`entered_world=True`，`stable_seconds=10.08s`，`mod_loaded=True`，`no_probe_loaded=True`，`alive_before_stop=True`，`errors=0`（日志：[cold/client.log](../../obj/wrathcheck-6lrv5986/cold/client.log)）。

### 3.2 单人 B 全量强断言实测（`single`，31 项：29 PASS / 2 FAIL / 0 deferred）

| # | 检查项 ID | 结论 | 实测关键断言与数值 |
| --- | --- | --- | --- |
| 1 | `registry_localization_v11` | **PASS** | `ver=1.1.0`, `lang=zh-Hans`, 60 物品(60 中文), 26 NPC(26 中文), 5 Buff, 2 坐骑, 30 弹幕, 49 配方, 0 未解析键, 19 个新增核心键全中文解析 |
| 2 | `ui_manual_zh` | **PASS** | 《泰拉战地手册》打开、翻页至第 3 页、关闭正常 |
| 3 | `ui_debug_wrath_zh` | **PASS** | `DebugPanelSystem.OpenWrath()` 直开「帝怒」页，暗金按钮与已桥接军团按钮渲染居中无截断，关闭正常 |
| 4 | `armor_scout` | **PASS** | 防御 `16`、`ammoCost80=True`、中文套装效果生效 |
| 5 | `armor_astartes_donning` | **PASS** | 真实触发穿甲动画（`donStarted=True, donMaxProg=0.98, donDone=True`），防御 `38`、免摔伤、喷射背包启用 |
| 6 | `backpack_jumpjets` | **PASS** | 真实二段跳触发 `JumpJets.Active=True`，升空 `+172.4 px` |
| 7 | `backpack_dash` | **FAIL** | 真实双击右未触发（`triggered=False, fuel=100->100, wakeProjs=0, hits=0`）— 见缺陷 1 |
| 8 | `backpack_dive` | **FAIL** | 真实空中 `下+跳` 未触发（`stages=T:F/D:F/R:F, slamProjs=0, ripples=0, hits=0`）— 见缺陷 1 & 2 |
| 9 | `armor_terminator_donning` | **PASS** | 阿斯塔特→终结者切换真实触发终结者穿甲仪式并完成；防御 `62`、血量上限 `460`、免击退、`haloReady=True` |
| 10 | `armor_terminator_ironhalo` | **PASS** | 非 PvP 受击触发铁光环格挡（`hp 460→460` 无损，进入冷却且 `shieldReadyAfter=False`） |
| 11 | `arsenal_chainsword_combo` | **PASS** | 左键自动连斩完整覆盖 `steps=[0,1,2]` 三段，命中 `4` 次总伤 `233`，施加 `ChainsawBleed`，升温至 `54.0` |
| 12 | `arsenal_chainsword_saw` | **PASS** | 右键持续锯切生成 `ChainswordSawProjectile`，命中 `16` 次总伤 `334`，引擎推至红温 `100.0` 且 `ripperReady=True` |
| 13 | `arsenal_chainsword_ripper` | **PASS** | 松右键接左键触发过载撕裂终结斩（`step=3`），命中伤 `87`，热量实耗 `100.0 → 73.0` |
| 14 | `arsenal_bolter_primary` | **PASS** | 左键全自动耗弹 `3` 发、射出 `3` 发 `BoltProjectile`、命中 `3` 次、`MassDetonation` 引爆 `3` 次命中 `3` 次 |
| 15 | `arsenal_bolter_rmb_burst` | **PASS** | 右键单次扣动精准消耗 `3` 发 `.75 爆弹`，射出 `2` 发标准点射 + `1` 发克拉肯弹（`krakenDets=1`），总命中 `6` 次伤害 `316` |
| 16 | `arsenal_bolter_low_ammo` | **PASS** | 仅携 `2` 发弹药右键点射：耗尽至 `0` 发、仅射 `2` 发、`freeKrakenShots=0`（无白嫖第 3 发） |
| 17 | `arsenal_hammer_charge` | **PASS** | 左键蓄力至满 `48/48` 释放重砸并收尾：生成 `1` 冲击波 + `2` 双向 `SeismicWave` + `5` 连锁 `ThunderArc`，命中 `12` 次总伤 `2030` |
| 18 | `arsenal_hammer_leap` | **PASS** | 右键雷霆跃击进入冷却、完整经历 `leap→smash→ended` 生命周期，生成 `1` 冲击波 + `2` 震波，命中 `14` 次总伤 `2397` |
| 19 | `arsenal_plasma_heat` | **PASS** | 等离子枪左键防回归：热量精准增至 `14` |
| 20 | `walker_dreadnought` | **PASS** | 空降入舱+着陆冲击波；机炮 `13/13` 命中（含第 4 发高爆曳光+微爆+升温）；地面震地 `1/2` 命中；**空中右键空降震地 `DropSlam=True` + 超载震地命中 `5` 次**；持药开火不误喝且 `QuickHeal` 生效；离舱 `Refit=1479` |
| 21 | `walker_knight` | **PASS** | 空降入舱+着陆冲击波；重型穿甲炮 `5` 发贯穿命中 `15` 次；**右键六联仓锁敌顺序齐射 `SalvoActive=True`、`6` 枚导弹分布于 `6` 个独立帧发射（非同帧倾倒）**、`6` 次爆破命中 `27` 次；离舱 `Refit=2081` |
| 22 | `support_supply_drop` | **PASS** | 补给空投 `Inbound=1`，`RadioDelay=2528`，实测掉落 `SupplyCrate` |
| 23 | `support_airstrike` | **PASS** | 雷翼空袭 `Inbound=1`，精准投射 `8` 枚火箭与 `8` 次爆破，命中 `14` 次，`RadioDelay=1898` |
| 24 | `support_orbital_multistage` | **PASS** | 两段标记+确认通过；完整观测四拍生命周期（`Des→Chg→Beam→Emb`, `maxAge=224`, 结束自毁）；同时生成垂直光柱（`lance=1`, 柱内靶命中 `6` 次伤 `2459`）与地面扩散环（`collar=1`, 柱外 `140px` 靶命中 `1` 次伤 `250`） |
| 25 | `access_full_bag_refusal` | **PASS** | 满包（50 主格 + 4 弹药格全满）调用 `WrathAccess.IssueLoadout` 原子拒绝（返回 `False`），零覆盖、护甲栏未动、地面掉落数 `2→2` 无增 |
| 26 | `access_safe_loadout_equip_guard` | **PASS** | 已穿侦察套时安全发放：侦察套原封不动、已有背包物未覆盖、动力甲与 8 件核心装备全部入空位、爆弹补足至 `500`；二次调用幂等零重复 |
| 27 | `access_auto_equip_and_world_safe` | **PASS** | 空护甲栏自动穿齐阿斯塔特三件套；全程 `Crusade.World`（`Defended`/`Defeated`/`DuskArmed`）零改动 |
| 28 | `legions_keybind_and_ui` | **PASS** | 注册 `LegionArt` / `LegionCodex`（与 `O`/`V`/`Space` 零冲突），军团典籍 UI 打开与关闭正常 |
| 29 | `legions_unarmored_guard` | **PASS** | 未穿齐动力甲施放战技被严格拦截（`blocked=True, cd=0, projs=0`） |
| 30 | `legions_sample_art_cast` | **PASS** | 穿阿斯塔特套施放极限战士战技，进冷却（`cd=466`）并激活姿态（`active=226`），生成 `3` 道 `Doctrine*Proj`，命中 `2` 次伤 `123` |
| 31 | `arena_cleanup_isolation` | **PASS** | 清理未误删场外对照 NPC（`controlNpcAlive=True`） |

### 3.3 本机双人联机实测（`duo`，回环端口 `127.0.0.1:50553`，P1/P2 均为 `zh-Hans`）

| 端 | 汇总 | 通过项 | 失败项 | 日志审计 |
| --- | --- | --- | --- | --- |
| **Host（专用服）** | `5/6 PASS` | 双端接入、共享靶标累计受击 `23,058` 伤害（`105000→81942`）、**`PacketKind 83` 双端军团切换（野狼/火蜥蜴）与战技释放权威复核通过**、双机甲+离舱 `Refit` 同步、支援 `Inbound`+`RadioDelay` 同步 | `duo_host_armor_dash_pkt80`（`p1Dash=False, p2Dash=False`） | [server.log](../../obj/wrathcheck-6lrv5986/duo/Host/server.log)：**0 ERROR, 0 WARN** |
| **P1（Vanguard · 阿斯塔特）** | `6/7 PASS` | 中文生效+**全量多人禁调试通过**（`DebugPanel` Toggle/OpenWrath 禁用、`WrathAccess.CanUse/IssueLoadout` 禁用、`LegionDebugApi` 调试禁用）、喷射背包二段跳、**`PacketKind 83` 选太空野狼+施放授权弹幕（3 弹幕 9 命中伤 `608`）且观测到 P2 火蜥蜴战技**、武器命中 `18` 次、无畏+互看 P2 骑士+离舱 `Refit`、两段轨道打击同步 | `duo_client_armor_dash_pkt80`（本地与远端均未触发冲刺） | [P1/client.log](../../obj/wrathcheck-6lrv5986/duo/P1/client.log)：**0 ERROR** |
| **P2（VanguardB · 终结者）** | `5/6 PASS` | 中文生效+**全量多人禁调试通过**、**`PacketKind 83` 选火蜥蜴+施放授权弹幕（5 弹幕 37 命中伤 `2485`）且观测到 P1 野狼战技**、武器命中 `24` 次、帝国骑士+互看 P1 无畏+离舱 `Refit`、雷翼空袭 `16` 同步弹幕 | `duo_client_armor_dash_pkt80`（本地与远端均未触发冲刺） | [P2/client.log](../../obj/wrathcheck-6lrv5986/duo/P2/client.log)：**0 ERROR** |

---

## 4. 静态验收截图清单（共 29 张 PNG，零音视频）

### 4.1 单人静帧（19 张，目录 `obj/wrathcheck-6lrv5986/single/stills/`）

| 序号 | 文件路径 | 画面内容 |
| --- | --- | --- |
| 01 | [01_ui_manual_zh.png](../../obj/wrathcheck-6lrv5986/single/stills/01_ui_manual_zh.png) | 《泰拉战地手册》中文界面 |
| 02 | [02_ui_debug_wrath_zh.png](../../obj/wrathcheck-6lrv5986/single/stills/02_ui_debug_wrath_zh.png) | `40K 调试` 面板「帝怒」页（含安全领取包与已桥接军团按钮） |
| 03 | [03_armor_astartes_donning.png](../../obj/wrathcheck-6lrv5986/single/stills/03_armor_astartes_donning.png) | 阿斯塔特穿甲仪式（`甲胄锁合 64%`、目镜点亮与冷雾泄压） |
| 04 | [04_jumppack_boost.png](../../obj/wrathcheck-6lrv5986/single/stills/04_jumppack_boost.png) | 阿斯塔特喷射背包空中二段跳 |
| 05 | [05_backpack_dash.png](../../obj/wrathcheck-6lrv5986/single/stills/05_backpack_dash.png) | 冲刺未触发故障现场（燃料仍 100%，佐证缺陷 1） |
| 07 | [07_armor_terminator.png](../../obj/wrathcheck-6lrv5986/single/stills/07_armor_terminator.png) | 终结者重甲穿戴与冰青目镜/骨金背甲 |
| 08 | [08_arsenal_chainsword_saw.png](../../obj/wrathcheck-6lrv5986/single/stills/08_arsenal_chainsword_saw.png) | 链锯剑右键红温持续锯切 + 战术 HUD `撕裂终结 [左键] 100%` |
| 09 | [09_arsenal_bolter.png](../../obj/wrathcheck-6lrv5986/single/stills/09_arsenal_bolter.png) | 爆弹枪射击与质量反应内爆 |
| 10 | [10_arsenal_hammer_charge.png](../../obj/wrathcheck-6lrv5986/single/stills/10_arsenal_hammer_charge.png) | 雷霆战锤左键满蓄力电弧 + 战术 HUD `雷霆跃击 就绪 [右键]` |
| 11 | [11_arsenal_hammer_leap.png](../../obj/wrathcheck-6lrv5986/single/stills/11_arsenal_hammer_leap.png) | 雷霆战锤右键跃击重砸与连锁电弧 |
| 12 | [12_walker_dreadnought.png](../../obj/wrathcheck-6lrv5986/single/stills/12_walker_dreadnought.png) | 无畏机甲旋转机炮高爆曳光弹与热力条 HUD |
| 13 | [13_walker_knight.png](../../obj/wrathcheck-6lrv5986/single/stills/13_walker_knight.png) | 帝国骑士重型轨道穿甲炮贯穿三靶与马赫环 |
| 14 | [14_support_supply.png](../../obj/wrathcheck-6lrv5986/single/stills/14_support_supply.png) | 补给空投舱降落 |
| 15 | [15_support_airstrike.png](../../obj/wrathcheck-6lrv5986/single/stills/15_support_airstrike.png) | 雷翼空袭 8 弹道轰炸走廊 |
| 16 | [16_support_orbital_mark.png](../../obj/wrathcheck-6lrv5986/single/stills/16_support_orbital_mark.png) | 轨道打击阶段 1：目标标定与 8 秒确认倒计时 |
| 17 | [17_support_orbital_charge.png](../../obj/wrathcheck-6lrv5986/single/stills/17_support_orbital_charge.png) | 轨道打击阶段 2：聚能光环、环境压暗与 `±76px` 走廊线 |
| 18 | [18_support_orbital_strike.png](../../obj/wrathcheck-6lrv5986/single/stills/18_support_orbital_strike.png) | 轨道打击阶段 3：主光柱（`403/250/382`）与地面扩散环命中柱外靶（`218`） |
| 19 | [19_legions_codex_zh.png](../../obj/wrathcheck-6lrv5986/single/stills/19_legions_codex_zh.png) | 阿斯塔特军团战技典籍中文界面 |
| 20 | [20_legions_art_cast.png](../../obj/wrathcheck-6lrv5986/single/stills/20_legions_art_cast.png) | 极限战士军团战技实放 |

*(注：因 `backpack_dive` 受缺陷 1 阻断未进入 `Recovery` 阶段，`06_backpack_dive.png` 按真实结果未生成。)*

### 4.2 双人联机静帧（10 张，目录 `obj/wrathcheck-6lrv5986/duo/{P1,P2}/stills/`）

- **P1**：[duo_p1_armor_pack.png](../../obj/wrathcheck-6lrv5986/duo/P1/stills/duo_p1_armor_pack.png)、[duo_p1_dash_pkt80.png](../../obj/wrathcheck-6lrv5986/duo/P1/stills/duo_p1_dash_pkt80.png)、[duo_p1_legion_pkt83.png](../../obj/wrathcheck-6lrv5986/duo/P1/stills/duo_p1_legion_pkt83.png)、[duo_p1_arsenal.png](../../obj/wrathcheck-6lrv5986/duo/P1/stills/duo_p1_arsenal.png)、[duo_p1_walkers.png](../../obj/wrathcheck-6lrv5986/duo/P1/stills/duo_p1_walkers.png)、[duo_p1_support.png](../../obj/wrathcheck-6lrv5986/duo/P1/stills/duo_p1_support.png)
- **P2**：[duo_p2_dash_pkt80.png](../../obj/wrathcheck-6lrv5986/duo/P2/stills/duo_p2_dash_pkt80.png)、[duo_p2_legion_pkt83.png](../../obj/wrathcheck-6lrv5986/duo/P2/stills/duo_p2_legion_pkt83.png)、[duo_p2_walkers.png](../../obj/wrathcheck-6lrv5986/duo/P2/stills/duo_p2_walkers.png)、[duo_p2_support.png](../../obj/wrathcheck-6lrv5986/duo/P2/stills/duo_p2_support.png)

---

## 5. 后续修复与版本复测交接命令

待 `armor` 模块修复 `PowerArmor.cs` 缺陷 1 与缺陷 2 后，可在项目根目录直接运行以下隔离复测命令（`tools/wrathcheck/run.py` 已内置源码快照拷贝、自动检测未合并翻译仅写副本、零 `deferred` 放行门禁，全部产物严格限定在 `obj/wrathcheck-*`）：

```bash
# 1) 静态资产、本地化键与幂等校验
python3 -B tools/check_content.py
python3 -B tools/wrath/merge_localization.py

# 2) 从当前源码副本隔离编译并执行全套（cold + single 31项 + duo 双人联机），复用既有独立 fixture
python3 -B tools/wrathcheck/run.py \
  --source Warhammer40kMod \
  --suite all --lang zh-Hans --p2-lang zh-Hans \
  --fixture obj/wrathcheck-hec51z4s/fixture

# 3) 中英混合双人联机复测（P1 中文 / P2 英文，含 PacketKind 80 冲刺与 PacketKind 83 军团战技）
python3 -B tools/wrathcheck/run.py \
  --source Warhammer40kMod \
  --suite duo --lang zh-Hans --p2-lang en-US \
  --fixture obj/wrathcheck-hec51z4s/fixture

# 4) 发行前对最终拟发布 .tmod 原包做全量实机复测（不重建，直接测发行包）
python3 -B tools/wrathcheck/run.py \
  --tmod dist/v1.1.0/Warhammer40kMod.tmod \
  --suite all --lang zh-Hans --p2-lang zh-Hans \
  --fixture obj/wrathcheck-hec51z4s/fixture
```

**放行门禁标准**：
- `summary.json` 中 `passed == true`；
- `single` 全部 `31/31` 通过且 `deferred == 0`（含 `06_backpack_dive.png` 正常产出）；
- `duo` 三端（`Host 6/6`、`P1 7/7`、`P2 6/6`）全部通过，验证 `PacketKind 80` 双向冲刺同步与 `PacketKind 83` 双向战技同步；
- 全日志 `error_count == 0`。
