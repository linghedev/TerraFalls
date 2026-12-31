# Three Fronts (`frontcheck`) 独立实机 QA 测试工具

用于验证《泰拉沦陷》1.2.0 三线战役新增的 **A《亚空间降临》（Vigil）** 与 **C《虫巢降临》（Brood）**。本工具完全独立于主项目与旧测试，仅从 `--tmod` 读取目标 `Warhammer40kMod.tmod`，所有临时构建、存档、日志、机器可读断言与 PNG 截图均严格隔离在 `obj/frontcheck-*` 内，且**绝不读写发行 Mod 的私有/internal 状态**。

## 目录结构

- `tools/frontcheck/run.py`：隔离启动器、日志审计、跨端一致校验（含双语、`Descent` 精确 360、`GazeTarget` / `Breach`、`Victories` 与战利品单件掉落）与失败诊断汇总。
- `tools/frontcheck/FrontCheck/`：独立 tML 诊断 Mod（仅在本次运行的工作区隔离编译，绝不进入主 Mod）。
  - `FrontCheck.cs`：纯公开 API 契约适配器（`ChapterWorld.World / Scene / Victories / GazeTarget`、`PublicLookup`）、`FrontGuard` 隔离门禁、原版聊天监听（用于区分 `Chapters.Spent` 与 `Support.Refit` / `Campaign.Cooldown`）、截图前清理原版历史聊天（不隐藏任务 HUD）、NDJSON 事件日志与 `last_state.json` 心跳、`TrophyBaseline / TrophyAudit` 战利品增量核算与 `TileSnapshot` 地形校验。
  - `SingleSuite.cs`：单机全流程验证（演练 `/wh40k a`、`/wh40k c`、`/wh40k stop`、正式 A、紧接正式 C 无章节冷却）。
  - `DuoSuite.cs`：本地 2 人联机验证（专服 `Host` + `P1 Vanguard (zh-Hans)` + `P2 VanguardB (en-US)` 同局先后运行正式 C 与正式 A，保留进服空手 `selectedItem = 2` 与 `DuoSpawnTrace`）。

## 1.2.0 自然地表、实战与存档

`--suite outdoors` 直接使用世界生成时的地表和正常摄像机。先在出生地发出两次 `/wh40k b`，检查三个护甲栏、八件装备和 500 发弹药。依次检查调试面板、手册与 `a`、`c` 演练。序幕中再发同一命令跳过，进入围攻后用 `stop` 结束。演练结束时比对 97 × 49 格内的实体占用、坡形和背景墙。植物、液体和草皮变化不纳入结构检查。

测试通过模组公开的指令处理函数传入参数，未模拟系统键盘。在出生地被拒绝时才移动测试角色，以每次 4 格向左右探测，最远 48 格。`result.json` 的 `extra.offsetTiles` 记录实际偏移。禁止用这组结果推断所有种子、地区或基地都满足开战条件。

`--suite combat` 用两套单独的世界与角色副本分别执行 A、C。也可使用 `--suite combat_a` 或 `--suite combat_c`。在隔离世界预置平坦地表，角色有 500 点基础生命、终结者全套、高斯剥离枪、五件饰品和 5 瓶强效治疗药水。开战后由探针操作移动、瞄准、射击、喝药与借调。记录受伤量、首领命中、射击来源、破镜、骑士主炮、时间和单件掉落。此套件不使用免伤或直接伤害辅助。它衡量指定后期装备的可通关性，不能等同于新角色开荒或人工平衡验证。

`--suite sustained` 在独立的 A 章实战里恢复默认相机，持续按住开火。目标暂时消失时仍向前方射击。以射线生成事件检查弹数和最大间隔，不加入周期性重按。该测试针对持续开火，鼠标指向可点击界面时的行为不在其范围内。

`single` 的阶段回归会使用免伤、加速击杀与预设场地。成功后，游戏对该次运行的私有副本执行 `WorldGen.SaveAndQuit`。工具创建新的 `single_reload` 进程，先核对世界胜利位与战斗清理，再退出，不向上游测试存档写入。双人场景另查无獠牙的队友按 V 登机、离机后再次借调被拒和队伍共享掉落。

## 运行命令

> 从项目根目录执行。`$MOD` 可设为 `MOD="$PWD/dist/v1.2.0/Warhammer40kMod.tmod"`，也可换成本地隔离构建的文件。`all` 包含单人、保存重载与联机。`combat` 和 `outdoors` 分开运行。

```bash
# 运行全部（单机 A/C + 双人联机 C+A，默认 P1=zh-Hans、P2=en-US），默认自动只读复用现有 fixture
python3 -B tools/frontcheck/run.py --tmod /abs/path/to/Warhammer40kMod.tmod

# 显式指定复用的 1.1.0 临时 fixture（只读复制，结束前后校验 SHA-256 不变）
python3 -B tools/frontcheck/run.py \
  --tmod /abs/path/to/Warhammer40kMod.tmod \
  --fixture obj/wrathcheck-hec51z4s/fixture

# 直接检查快速上手与自然地表
python3 -B tools/frontcheck/run.py --tmod "$MOD" --suite outdoors

# 两场独立实战，正常受伤
python3 -B tools/frontcheck/run.py --tmod "$MOD" --suite combat

# 仅跑单机（演练 + 正式 A + 正式 C）
python3 -B tools/frontcheck/run.py --tmod /abs/path/to/Warhammer40kMod.tmod --suite single

# 仅跑双人联机（专服 + Vanguard + VanguardB 同局依次跑正式 C 与正式 A）
python3 -B tools/frontcheck/run.py --tmod /abs/path/to/Warhammer40kMod.tmod --suite duo

# 附带无探针冷启动检查，或强制生成全新隔离 fixture
python3 -B tools/frontcheck/run.py --tmod /abs/path/to/Warhammer40kMod.tmod --with-cold
python3 -B tools/frontcheck/run.py --tmod /abs/path/to/Warhammer40kMod.tmod --fresh-fixture

# 指定双语 / 超时（秒）与 SHA-256 校验（--p2-lang 默认 en-US）
python3 -B tools/frontcheck/run.py \
  --tmod /abs/path/to/Warhammer40kMod.tmod \
  --expected-sha256 <64位十六进制> \
  --lang zh-Hans --p2-lang en-US \
  --timeout-single 420 --timeout-duo 420
```

## 依赖的公开 API 契约

- `Warhammer40kMod.Common.Chapters.ChapterWorld : ModSystem`（全部通过 `public` 成员访问，禁止非公开反射）
  - `public static ChapterWorld World`
  - `public ChapterScene Scene { get; }`（读取 `Common/Chapters/ChapterScene.cs`）
  - `public byte Victories { get; }`（bit 0 = `1` 为 A/Vigil，bit 1 = `2` 为 C/Brood，全通为 `0x03`）
  - `public int GazeTarget { get; }`（A `Duel` 凝视追踪期 `GazeTick 1..120` 暴露牵引玩家 `whoAmI`，非追踪期为 `-1`）
- 公开内容注册：`ShiftingEye`、`BroodFang`、`VigilPrism`、`BroodMortar`、`LordOfChange`、`HiveTyrant`、`MirrorShard` 与公开坐骑 `Warhammer40kMod/ImperialKnight`（通过原版 `Player.mount` 检测借用骑士落地与撤离）。
- 右键触发：手持 `ShiftingEye`（A）或 `BroodFang`（C），令 `player.altFunctionUse = 2` 调用 `.ModItem.UseItem(player)`（联机调用前显式发送 `SyncEquipment` 与 `PlayerControls` 并等待同步）；允许白天触发；A 与 C 之间无新增冷却。
- 单机演练指令：`/wh40k a`、`/wh40k c`、`/wh40k stop`（仅单机允许，联机拒绝；不得写入 `Victories` 或掉落正式奖励）。
- 奖励物品与数量核算：`VigilPrism`（A）、`BroodMortar`（C），战前统计地面 + 背包基线（`pre`），战后分别核算地面增量（`groundDelta`）、背包捡起增量（`pickedUpDelta`）与总新增量（`totalNew`），每场正式胜利严格只掉 1 件。

## 断言与截图清单

### 单机（`obj/frontcheck-*/single/`）
- `chapter_world_contract`（含 `GazeTarget`）/ `frontcheck_registry`（含 `ImperialKnight` 坐骑）/ `single_language` / `initial_clean_state`
- `practice_a_and_stop`：`/wh40k a` 启动演练、忙时互斥（尝试 `BroodFang` 右键与 `/wh40k c`）、`/wh40k stop` 取消回 `Idle`、`Victories == 0`、无奖励、地形无变更。
- `practice_c_no_formal_record`：`/wh40k c` 启动演练、忙时互斥、跑完至 `Act.Won -> Idle` 后 `Victories == 0` 且无 `BroodMortar`、地形无变更。
- 正式 A（`formal_a_*`）：白天 `ShiftingEye` 右键启动、忙时互斥、`Omen -> Siege -> Descent（精确 360 帧且权威差值精确 360）-> Duel -> Won -> Idle`、`LordOfChange` 与 `BossIndex`、`GazeTarget`（非追踪 `-1`、追踪期等于本玩家）及实操引镜破防 `s.Breach > 0`、`Victories == 0x01` 与严格新增 1 件 `VigilPrism`、地形与白天未变更。
  - 截图：`a_01_warmth.png`、`a_02_eye.png`、`a_03_belltower.png`、`a_04_breach.png`、`a_05_won.png`。
- 正式 C（`formal_c_*`）：紧接正式 A 立即白天 `BroodFang` 右键启动（无新增冷却）、忙时互斥、`Omen -> Siege -> Descent（精确 360）-> Duel -> Won -> Idle`、`HiveTyrant` 与 `BossIndex`、`ImperialKnight` 借机落地 -> 真实坐骑键撤离 -> 二次右键 `BroodFang` 有效送达并明确收到 `Chapters.Spent`（且未收到 `Support.Refit`）、`Victories == 0x03` 与严格新增 1 件 `BroodMortar`、地形与白天未变更。
  - 截图：`c_01_mothership.png`、`c_02_turrets.png`、`c_03_burrow.png`、`c_04_erupt_surface.png`、`c_05_descent_breach.png`、`c_06_mech_tyrant.png`、`c_07_won.png`。

### 双人联机（`obj/frontcheck-*/duo/{Host,P1,P2}/`）
- **通用前置**：保留进服空手（`selectedItem = 2`）与 `DuoSpawnTrace`；两端核验 `duo_client_chapter_world_contract`（含 `GazeTarget`）与 `duo_client_language`（确认 `P1=zh-Hans`、`P2=en-US` 文化与本地化词条均真实生效）。
- **Descent 精确 360 裁决**：
  - `Host`：服务端精确计数 `DescentLocalFrames == 360` 且权威阶段差值 `(duelStartAge - descentStartAge) == 360`（其中阶段起始 `Age` 为 `s.Age - s.Tick`）。
  - `P1` / `P2`：以 `s.Age - s.Tick` 在 `Act.Descent` 与 `Act.Duel` 的真实差值严格断言 `authDescent == 360`（绝不放宽），本地观察帧数仅作为诊断输出。
- **阶段 1：正式 C（Brood）**（`P1` 触发，`P2` 验证同步与互斥）
  - `Host`：核验双人进入、C 全流程、`Descent` 精确 360、`HiveTyrant`、`P1` 借机（公开 `ImperialKnight` 坐骑）与撤离后不复得且服务端向 `P1` 发送 `Chapters.Spent`（无 `Support.Refit`）、战后 `Victories == 0x02` 与严格新增 1 件 `BroodMortar`。
  - `P1`：核验联机 `/wh40k a|c` 被拦截、白天右键 `BroodFang` 启动 C、合法清编队与击杀暴君、真实坐骑键撤离后二次申请有效并收到 `Chapters.Spent`（未受 `Support.Refit` 假拦截）、`Victories == 0x02`、输出 `duo_p1_c_01..07.png`。
  - `P2`：核验看到同一 C（同 `Story`、同 `Center`、同阶段、看到 `HiveTyrant` 与远端 `P1` 骑士坐骑、`Descent` 权威精确 360）、忙时右键 `ShiftingEye` 互斥与联机 `/wh40k stop` 被拦截、`Victories == 0x02`、输出 `duo_p2_c_01..04.png`。
- **阶段 2：同局紧接正式 A（Vigil）**（`C` 回到 `Idle` 后由 `P2` 直接触发，验证 C/A 之间无冷却）
  - `Host` / `P1` / `P2`：核验 A 同步全流程、`P1` 在 A `Omen` 尝试 `BroodFang` 互斥被拦、A `Descent` 精确 360、`LordOfChange` 与 `BossIndex`、两端与服务端分别看见 `ChapterWorld.GazeTarget`（非追踪 `-1`，追踪期为合法在线玩家 ID）、被 `GazeTarget` 锁定的玩家以真实移动控制引镜移位使服务端触发 `s.Breach > 0`、`P1` 合法击杀后三端 `Victories` 均为 `0x03`、地面严格新增 1 件 `VigilPrism`（区分战前/地面/捡起，且未额外增发 `BroodMortar`）、最终 `Host` 关键格零地形变更且保持白天。
  - 截图：`duo_p1_a_01_eye.png`、`duo_p1_a_02_belltower.png`、`duo_p1_a_03_breach.png`、`duo_p1_a_04_won.png`；`duo_p2_a_01_omen.png`、`duo_p2_a_02_siege.png`、`duo_p2_a_03_breach.png`、`duo_p2_a_04_won.png`。
- **`cross_peer`（`run.py` 跨端裁决）**：核对双语（`P1`/`P2` 实际文化）、C 与 A 的 `Story`/`Center`（误差 ≤ 4px）与 `authDescent == 360`、三端共享合法 `aGazeTargets`、三端均见 `aBreachMax > 0`、`Victories` 从 `0x02` 推进到 `0x03`，以及 `BroodMortar` 新增 1 件与 `VigilPrism` 地面新增 1 件。

## 明确声明的测试辅助（不篡改章节进度、不触碰 Mod 私有数据）

1. **测试区域平整**：在隔离存档开局前，测试 Mod 使用惰性实心方块 `TileID.GrayBrick` 平整战斗平台并放置火把（避免原版草地自然生长杂草造成地形校验误报），之后拍摄 `TileSnapshot` 抽查关键格；章节开始后再也不改动地形。
2. **玩家无敌保护与合法移动装备**：测试角色开启 `immune / immuneTime` 与满血蓝，并佩戴原版饰品 `LightningBoots`（联机正常 `SyncEquipment`），确保 Astartes 与 Terminator 角色在 A `Duel` 引镜移位窗口内具备可靠机动速度；所有引镜与撤离均通过真实控制输入（`controlLeft/Right/Mount`）完成。
3. **合法游戏击杀辅助**：在 `Siege` 清编队与 `Duel` 击杀 Boss 时，使用原版/tML 合法伤害接口 `Player.ApplyDamageToNPC`（联机自动经 `SendStrikeNPC` 同步到服务端，正常触发 `playerInteraction`、`OnKill`、`NPCLoot` 与章节击杀统计），绝不由客户端伪造命中/胜利，也不改写 `Kills`、`Phase`、`Victories` 或 Mod 私有字段。
4. **截图前清理原版历史聊天**：仅在测试探针中，排队截图前通过原版 `Main.chatMonitor?.Clear()` 清理历史聊天记录，避免单/双人截图左下角黑底聊天文字与 Boss 血条或章节任务 HUD 交叠；绝不隐藏 `ChapterHud`、`Main.hideUI` 或任何实际游戏 HUD。

## 诊断输出与局限

- **可诊断输出**：每个进程持续写入 `events.jsonl`（全事件流，含阶段 `phaseStartAge = s.Age - s.Tick`、`gazeTarget`、`Chapters.Spent`/`Support.Refit` 聊天回执与战利品增量）、`last_state.json`（每 120 帧及切阶段刷新）与 `result.json`；失败或超时时 `run.py` 自动汇总各端诊断与 `cross_peer` 失败项到 `obj/frontcheck-*/summary.json`。
- **已知局限**：
  - 1.2.0 的运行记录见[交付报告](../../production/ThreeFronts/RELEASE.md)。运行环境是本机 macOS。测试使用单机和回环网络，没有跨公网的延迟或丢包测试。
  - 双人 A `Duel` 破镜依赖服务端 `GazeTick 1..72` 锁定与 `MirrorShard` 同步，已通过 `LightningBoots`、实测 `GazeTarget` 分工与最多 2400 帧多轮凝视重试提高稳健性；若实机因高延迟首轮未破镜，可通过 `events.jsonl` 中的 `duo_a_gaze_target_seen` 与 `duo_a_gaze_locked_on_shard` 定位具体偏移。
  - 客户端侧 `TrophyAudit` 仅能读本地玩家背包与地面 `Main.item`（Terraria 联机不同步他人的完整背包），因此探针在击杀 Boss 前令双端退离中心 ≥ 140px 使战利品留在地面供三端共同核验；权威全员背包 + 地面总件数由 `Host` 终审。
