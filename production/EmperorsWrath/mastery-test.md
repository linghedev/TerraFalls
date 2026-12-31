# 《泰拉沦陷》1.1.0 · 联机精通持久化与断线重连专项实测报告

- **专项范围**：军团战技（`Doctrines / PacketKind 83`）联机实弹命中获得精通、非试用击杀奖励（含一击杀与武器补刀击杀）、演练/雕像/靶场零污染过滤、1.0.0 旧角色迁移、已积累精通跨保存退出与重进多人世界保留（不丢档、不重复加 XP）、冷却与军团选择恢复、跨角色防错档，以及真实客户端断线重连（含优雅 `SaveAndQuit` 进程内重连 + OS 级 `SIGKILL` 未保存异常断线重连 + 独立冷服空缓存重进）。
- **结论**：**PASS（全部通过，0 ERROR / 0 阻断缺陷）** — 源码隔离构建实测（`29/29` 通过）与 `--tmod` 预构建包复测（`29/29` 通过）均全绿，7 份服务端/客户端日志 0 错误、专服 0 警告。
- **独占资产（仅新建，未改动任何正式项目源码或其他人文件）**：
  - 独立测试套件与探针：[tools/masterycheck/run.py](/Users/linghe/project/terraria/tools/masterycheck/run.py)、[tools/masterycheck/MasteryCheck/MasteryCheck.cs](/Users/linghe/project/terraria/tools/masterycheck/MasteryCheck/MasteryCheck.cs)、[tools/masterycheck/MasteryCheck/HostSuite.cs](/Users/linghe/project/terraria/tools/masterycheck/MasteryCheck/HostSuite.cs)、[tools/masterycheck/MasteryCheck/ClientSuite.cs](/Users/linghe/project/terraria/tools/masterycheck/MasteryCheck/ClientSuite.cs)
  - 源码快照构建实测产出：[obj/masterycheck-fr6548sk/summary.json](/Users/linghe/project/terraria/obj/masterycheck-fr6548sk/summary.json)
  - 预构建 `--tmod` 复测产出：[obj/masterycheck-sarffnv2/summary.json](/Users/linghe/project/terraria/obj/masterycheck-sarffnv2/summary.json)

---

## 一、安全隔离与运行约束核查

- **隔离沙箱**：全部构建快照、探针、独立存档（`saves/{HostA,HostB,P1,P2}`）、日志与同步标记均严格限制在 `obj/masterycheck-*`，探针 `MasteryGuard` 强制校验 `obj/masterycheck-*` 目录结构、无符号链接及 40 位一次性 `MASTERY_KEY` 票据。
- **不触碰用户环境**：未安装到用户日常 `Mods`、未读写用户真实角色/世界存档、未修改 `obj/wrathcheck-hec51z4s/fixture` 原件（先复制到 `obj/masterycheck-*/fixture_copy`）、未修改 `Warhammer40kMod/` 正式源码。
- **静音无录屏无控桌**：客户端强制 `VolumeSound=0`、`VolumeAmbient=0`、`VolumeMusic=0`、`CloudSavingDefault=false`、`AutoSave=false`、`1280×720` 窗口化；不录视频/音频、不做系统级键鼠模拟。
- **回环独立端口与进程隔离**：仅绑定 `127.0.0.1` 动态空闲端口；所有子进程停止/模拟崩溃前均通过 `ps -p <pid> -o command=` 二次核对 `-tmlsavedirectory <exact_save>`，结束时确认 0 残留进程。

---

## 二、可重跑命令（支持 `--source` 与 `--tmod` 预构建包）

均在项目根目录 `/Users/linghe/project/terraria` 执行：

```bash
# 1) 从当前集成源码制作隔离快照编译并运行全套 4 阶段联机精通与重连测试
python3 -B tools/masterycheck/run.py \
  --source Warhammer40kMod \
  --fixture obj/wrathcheck-hec51z4s/fixture

# 2) 直接指定预构建 .tmod 包运行同一全套测试（验收发布包推荐）
python3 -B tools/masterycheck/run.py \
  --tmod obj/masterycheck-fr6548sk/artifacts/Warhammer40kMod.tmod \
  --fixture obj/wrathcheck-hec51z4s/fixture
```

可选参数：`--lang zh-Hans|en-US`（默认 `zh-Hans`）、`--no-merge-loc`（跳过未合并本地化检查）。

---

## 三、测试快照哈希与版本基线

### 3.1 构建与输入基线哈希

| 轮次 / 工件 | 模式 / 来源 | SHA-256 | 编译与日志状态 |
| --- | --- | --- | --- |
| 轮次 1 源码快照树（`fr6548sk`） | `source:/Users/linghe/project/terraria/Warhammer40kMod` | `e5395bc60f4133070fd4436a1cbf9539f5f976dff766d2e0459cdd7bc43ee0bf` | 本地化 dry-run 0 差异（`252` 键已合入） |
| `Warhammer40kMod.tmod`（v1.1.0） | 隔离编译产出（`fr6548sk`）& `--tmod` 复测目标（`sarffnv2`） | `cc0f965b20ba1ef10ce5c3153d620ec46e63c247023801e2202249960d99bda9` | **0 errors, 0 warnings** |
| `MasteryCheck.tmod`（轮次 1） | 隔离探针（`fr6548sk`） | `8590782820f89555a1865be5b3440858d27f3c09663a973209b650962f0ba1b9` | **0 errors, 0 warnings** |
| `MasteryCheck.tmod`（轮次 2） | 隔离探针（`sarffnv2`） | `fb8ac43e939e8cb83a2dbe6579f72553e8d8ddab08e4b747655822a42288b356` | **0 errors, 0 warnings** |
| 1.0.0 隔离世界 `WrathField.wld` | `obj/wrathcheck-hec51z4s/fixture` 副本 | `76616259f6469a7908202ce9518e5b9ab5da292154c4be40a5104be5814daa63` | 初始 `downedBoss3=False` |
| 1.0.0 隔离世界 `WrathField.twld` | `obj/wrathcheck-hec51z4s/fixture` 副本 | `3983dfd65238dd7e4920d80894156ae85bf04ebc6b762792ba491504e5b61631` | 未修改原件 |
| 1.0.0 初始角色 `Vanguard.plr` / `.tplr` | `P1` 初始基线 | `2e0a5e7b7dc8...762f` / `ec275e983013...8d85` | 无 `doctrine*` 字段 |
| 1.0.0 初始角色 `VanguardB.plr` / `.tplr` | `P2` 初始基线 | `0f56cc8bb0c2...fd36` / `2a8d83cc5a45...ea7c` | 无 `doctrine*` 字段 |

### 3.2 角色存档 `.tplr` 跨阶段演化哈希（轮次 1：`obj/masterycheck-fr6548sk`）

| 阶段节点 | `P1 (Vanguard.tplr)` SHA-256 | `P2 (VanguardB.tplr)` SHA-256 | 关键断言 |
| --- | --- | --- | --- |
| 1.0.0 初始基线 | `ec275e983013570b0e1debb81d358e1393a2a30bfd1b2eb567f7b89fee538d85` | `2a8d83cc5a456b2670c847c8899041f5874e88a926c2016d42ac12585d8aea7c` | 迁移默认 `Ultramarines (6)`、`StarterMask=0x1DC` |
| Phase 1 优雅 `SaveAndQuit` 后 | `39d77ca2fe0ff03f3d1746a27f080f87157221ffda5d18c2cc84fef91026a498` | `3180b3b19cce907a513ad108c399ba1b8463d62e131f2fa325001719060b809c` | 哈希变化，落盘 `P1: Salamanders XP=36, CD=619`；`P2: DarkAngels XP=12` |
| Phase 2 OS `SIGKILL` 未保存断线后 | `39d77ca2fe0ff03f3d1746a27f080f87157221ffda5d18c2cc84fef91026a498` | `3180b3b19cce907a513ad108c399ba1b8463d62e131f2fa325001719060b809c` | **与上一步逐字节一致**，证实 `X2=46` 未写入磁盘 |
| Phase 3 恢复 `X2` 并赚取 `X3` 后保存 | `23504ea0c2f6867751285502ef003511645ed2ef015d3997db000ac469a6e53c` | `3180b3b19cce907a513ad108c399ba1b8463d62e131f2fa325001719060b809c` | 哈希更新，落盘 `P1: Salamanders XP=56, CD=619` |
| Phase 4 冷服 `HostB` 验完保存后 | `1c22cfa002b9f888e8afb9eb26760efbafcf80702fb0ed61eb8974713848b5b1` | `2f4783182337ba1554002e386808555dcb956e4435337507dae6e36c5f5309c8` | `P1` 稳态 `56`，`P2` 施法增长 `12 -> 22` |

---

## 四、4 阶段联机实测结果明细

### 4.1 汇总总览

| 实测轮次 | 端口（HostA / HostB） | 耗时 | 角色结论（7 进程） | 断言通过数 | 日志 ERROR |
| --- | --- | --- | --- | --- | --- |
| 轮次 1（`--source`，[summary.json](/Users/linghe/project/terraria/obj/masterycheck-fr6548sk/summary.json)） | `127.0.0.1:63126` / `64037` | 2m51s | 7/7 PASS | **29/29 PASS**（游戏内 26 + 文件哈希 3） | **0** |
| 轮次 2（`--tmod`，[summary.json](/Users/linghe/project/terraria/obj/masterycheck-sarffnv2/summary.json)） | `127.0.0.1:64570` / `49252` | 2m53s | 7/7 PASS | **29/29 PASS**（游戏内 26 + 文件哈希 3） | **0** |

### 4.2 关键场景实测数据（以轮次 1 `fr6548sk` 为代表，轮次 2 `sarffnv2` 完全一致）

1. **1.0.0 角色迁移与联机调试封锁（防错选 `DarkAngels` / 防联机作弊）**
   - `P1 (Vanguard)` 与 `P2 (VanguardB)` 首次加入 `HostA`：客户端与服务端一致显示 `SelectedLegion=Ultramarines (6)`（未误落入 ID `0` 的 `DarkAngels`）、`UnlockedMask=0x1DC`（6 支初始军团）、24 军团经验全为 `0`、`CooldownTicks=0`、`DebugUnlockAll=False`。
   - 联机客户端调用 `LegionDebugApi.UnlockAll / ResetCooldown / SetRank` 全部返回 `false`。

2. **非合格目标零精通（防试用/演练/雕像/靶场刷 XP）**
   - `P1` 切换至非默认初始军团 `Salamanders (7)`，对专服生成的 3 个非合格目标（`BattleOrigin.Test=true`、`SpawnedFromStatue=true`、`BattleOrigin.Trial=1`，均 30 HP）实弹施放岩浆喷泉。
   - 实弹命中并击杀演练/雕像目标（`nonQualHits=3`，靶场目标被 `CanAffectNpc` 拦截），但客户端与服务端精通经验均为 **`0`**（`clientXp=0, srvXp=0`），冷却正常进入 `583` ticks。

3. **联机实弹命中精通 + 非试用一击杀 + 战技标记武器补刀击杀**
   - 待冷却自然归零后，专服生成 3 个真实非试用敌怪：`oneshot (30 HP)`、`finisher (210 HP)`、`tank (25000 HP)`。
   - `P1` 施放 `Salamanders`（生成 5 座实弹 `DoctrineZoneProj`，命中 7 次）：
     - 施法中段（`midcheck`）：`oneshot` 一击必杀（`+2` 命中 + `+8` 击杀）+ `finisher` 首次命中打标（`+2`）+ `tank` 命中（`+4`）→ `midXp=16`；
     - 随后 `P1` 使用普通 `Bolter` 在 4 秒 `LastArtStampTicks` 窗口内补刀击杀 `finisher` → 正确触发服务端 `OnKill` `+8` 击杀奖励 + `tank` 后续 1 次命中（`+2`）→ **`X1 = 26`**（轮次 2 实测 `X1 = 30`，多 2 次 `tank` 命中），客户端与服务端严格一致（`clientX1 == srvX1`），其余 23 支军团均为 `0` XP。
   - 同步验证 `P2 (VanguardB)`：在 `HostA` 解锁 `downedBoss3=true` 后自动经 `RefreshWorldUnlocks` 解锁非初始军团 `DarkAngels (ID 0)`（掩码 `0x1DC -> 0x1FD`），切换至 `DarkAngels (0)` 并在独立靶道实弹施放等离子光束命中 2 个真实目标（`40 HP` 一击杀 + `25000 HP` 存活），精确获得 **`Y1 = 12`**（`+2` 命中 + `+8` 击杀 + `+2` 命中），与 `P1` 之间 **0 交叉污染**（`P1.DarkAngels=0`, `P2.Salamanders=0`）。

4. **优雅 `SaveAndQuit` → 读盘 → 快速进程内重连同一专服 `HostA`（保留精通、不重复加 XP、冷却与选择恢复）**
   - `P1` 再次实弹一击杀获得 `+10`（`26 -> 36`，`preSaveCd=620`），随即执行真实 `WorldGen.SaveAndQuit` 退回主菜单。
   - 直接调用 `Player.GetFileData("Vanguard.plr", false)` 从磁盘重读 `.tplr`（SHA-256 `39d77ca2fe0f`）：`diskSel=Salamanders`、`diskXp=36`、`diskCd=619`、`diskMask=0x1FD`。
   - 调用 `Netplay.StartTcpClient()` 重连 `HostA`（耗时约 1.5s）：
     - 服务端与客户端精确同步为 **`36` XP**（未丢为 0，也未翻倍为 72）；
     - 军团选择保持 **`Salamanders (7)`**、解锁掩码保持 `0x1FD`；
     - 冷却保持有效（`clientCd=574, srvCd=569 <= 620`），且在冷却期内调用 `RequestCastArt` 被正确拦截（`castBlocked=True`）。

5. **真实 OS 级未保存异常断线（`SIGKILL`）→ 全新客户端进程重连同一专服 `HostA`**
   - 冷却结束后，`P1` 再次实弹一击杀使精通从 `36 -> 46`（`cd=620`），**不调用保存**，由测试宿主对已核验子进程发送 `SIGKILL` 强制终止，模拟真实崩溃/掉线。
   - 核查结果：
     - `Vanguard.tplr` 磁盘哈希与上一次保存完全一致（`39d77ca2fe0f == 39d77ca2fe0f`），证明 `46` 从未落盘；
     - `HostA` 在 `PlayerDisconnect()` 立刻捕获断线（[ack_p1_abrupt_disc.json](/Users/linghe/project/terraria/obj/masterycheck-fr6548sk/sync/ack_p1_abrupt_disc.json)），在 `DoctrineSystem.ServerRecords` 缓存 `salamandersXp=46, cooldownTicks=558, selectedLegion=7, unlockedMask=0x1FD`；
     - 启动全新 OS 进程 `p1_phase3` 重连 `HostA`：`OnEnterWorld` 瞬间从磁盘读到旧值 `diskEnterXp=36`，经 `RestoreState` 与服务端缓存 `Math.Max` 合并 + `MasteryNotify` 回补后，客户端与服务端统一恢复为 **`46`**（未回档丢成 36，也未叠加成 82），随后再次实弹击杀升至 **`X3 = 56`** 并在 `exitCd=619` 时优雅 `SaveAndQuit` 落盘（`.tplr` 哈希更新为 `23504ea0c2f6`）。

6. **全新独立冷服 `HostB`（空内存缓存、`downedBoss3=False`）跨世界持久化与防重放**
   - 启动全新专服 `HostB`（独立端口 `64037` / `49252`，`ServerRecords` 为空且未击杀骷髅王），全新进程启动 `P1` 与 `P2` 共同加入：
     - `P1 (Vanguard)`：纯靠 `.tplr` 恢复 `SelectedLegion=Salamanders (7)`、`XP=56`（服务端与客户端一致）、`UnlockedMask=0x1FD`（跨入未打骷髅王的新世界不丢失已解锁掩码）、`CooldownTicks > 0`（`clientCd=563, srvCd=521`，冷却期内禁施法 `castBlocked=True`）、`DarkAngels=0`；
     - **重复 `RestoreState` 重放测试**：`P1` 进服后主动伪造并重发一次 `SendLegionRestore(Salamanders, mask, cd=0, xp=106)`，服务端凭 `_restoredOnServer` 门禁静默拒收，经验保持 `56`、冷却保持 `527` 未被清零或翻倍；
     - `P2 (VanguardB)`：纯靠 `.tplr` 恢复**非初始军团 ID `0`（`DarkAngels`）**选择与 `UnlockedMask=0x1FD`、`XP=12`、`CooldownTicks > 0`（`clientCd=490, srvCd=440`）、`Salamanders=0`（无错档串号）；冷却结束后在 `HostB` 实弹施放 `DarkAngels` 一击杀，精准增长至 **`Y2 = 22`**（`clientY2 == srvY2 == 22`）。

---

## 五、日志审计与非阻塞加固建议

### 5.1 日志审计
- 两轮共 14 份运行日志（4 份专服 `server.log` + 10 份客户端 `client.log`）：**0 `/ERROR]`、0 `/FATAL]`、0 未捕获异常**。
- 专用服务端日志 **0 WARN**；客户端仅包含已知非阻塞项（macOS FNA `D32S8` 深度格式提示，以及 tML 加载期 `AssetRequestMode.ImmediateLoad` 11–29ms 常规提示）。

### 5.2 代码复核发现的非阻塞小范围加固建议（仅建议，未改动正式源码）
本次全部联机实测均 100% 通过，未复现阻断性缺陷；结合源码审查，提出以下两条低风险防错档加固项供后续迭代参考：

1. **服务端内存会话缓存增加客户端唯一标识，防极端同名跨玩家串档**
   - 位置：[DoctrineSystem.cs:48-78](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrineSystem.cs#L48-L78)
   - 现象：`ServerRecords` 当前仅以 `Player.name` 为键。不同角色名（`Vanguard` / `VanguardB`）实测完全隔离，但若同一专用服先后进入两个**不同客户端但恰好同名**的角色，后者会经 `Math.Max` 继承前者的内存缓存。
   - 建议小改：将缓存键改为 `$"{dp.Player.name}\0{Netplay.Clients[dp.Player.whoAmI].ClientUUID}"`（当 `ClientUUID` 非空时拼接，空时退化为 `Player.name`），可在不改协议的前提下同时保留断线重连恢复与防同名串档。
2. **登录握手期本地待恢复快照兜底，防极端高延迟下 `SyncPlayer` 抢先覆盖选择/掩码**
   - 位置：[DoctrinePlayer.cs:208-235](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs#L208-L235) 与 [DoctrinePlayer.cs:718-736](/Users/linghe/project/terraria/Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs#L718-L736)
   - 现象：`LoadData` 已对 `CooldownTicks` 做了 `_savedCooldownOnLoad` 备份，但未对 `SelectedLegion` / `UnlockedMask` 做同等备份。本机回环实测未触发竞态，但若公网高延迟下服务端 `SyncPlayer` 在客户端 `OnEnterWorld` 发出 `RestoreState` 之前回发默认态 `SyncPlayerState`，理论上可能先改写客户端 `SelectedLegion` / `UnlockedMask`。
   - 建议小改：在 `DoctrinePlayer.LoadData` 同步缓存 `_savedSelectedOnLoad` / `_savedMaskOnLoad` 供 `OnEnterWorld` 发送 `SendLegionRestore` 使用，或在服务端 `SyncPlayer` 当 `!_restoredOnServer` 时跳过向本人回发默认状态包。
