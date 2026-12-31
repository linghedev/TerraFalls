# `tools/oathcheck` — 三线战役 B 补强隔离验收工具

面向《泰拉沦陷》1.2.0 B 补强内容的独立可运行实机验收工具，覆盖：

1. **动力甲反制（`Common/Counterplay`）**：未穿甲锁定、穿甲八向矢量闪避位移与冷却、1 格实心石墙贴墙拒绝/跑入防穿墙、精确格挡成功与无敌帧/冷却、近战反击伤害对比与单次原子消耗、格挡失败破防窗口与 `+20%` 受击倍率惩罚、终结者铁光环保留。
2. **军团誓约（`Common/Oaths`）**：试用模式与试用污染目标防刷进度、选定军团（太空野狼 `SpaceWolves`）正规战斗实杀推进、切换军团保留进度、达成 `Honored(LegionId)` 与 `OathPlayer.CompletedCount`、专属奖励实效（`+12%` 近战攻速、近战附加霜火、近距击杀回血 `+4`）、切换军团与脱甲后奖励隔离、存档 `TagCompound` 序列化、以及 **K 军团典籍新菜单截图**。
3. **三件战利品武器（`Content/Trophies`）**：`VigilPrism`、`BroodMortar`、`OathGlaive` 的左右键实际发射、弹体机制与命中判定。
4. **双人联机同步（`duo` 套件）**：独立本地专服（`Host`）+ 双客户端（`P1`/`P2`）回环联机，验证联机调试禁用、Counterplay 包 `91` 同步、Oaths 包 `92` 服务端权威推进与回传、以及三件战利品原生弹体与伤害同步。

---

## 隔离与安全保证

- **严格隔离目录**：全部运行产物、隔离存档、日志、事件流（`events.jsonl`）、结果（`result.json` / `summary.json`）与关键实图（`stills/*.png`）均落在 `obj/oathcheck-<随机>/`。
- **复用只读隔离基座**：默认 `--fixture auto` 自动复用最新的有效隔离基座（`obj/wrathcheck-*/fixture` 或 `obj/oathcheck-*/fixture`）并**复制**到本次运行的私有 `save/` 目录；若无现成基座或指定 `--fixture fresh`，则在本次 `obj/oathcheck-*/fixture` 内独立生成。绝不读写用户日常存档或用户 `Mods` 目录。
- **双保险探针门禁**：测试 Mod `OathCheck` 仅在环境变量 `OATH_JOB_DIR`、`OATH_RUN_DIR`、`OATH_KEY`（40 位随机票据匹配 `obj/oathcheck-*/ticket`）及 `Main.SavePath` 严格位于本次隔离目录内时才激活；绝不打包进 `Warhammer40kMod`。
- **进程与超时保护**：单人与双人模式均内置 C# tick 安全超时及 Python `subprocess` 超时；超时回收子进程前校验 `-tmlsavedirectory` 命令行标记，只终止自身启动的子进程。
- **反作弊实测原则**：不直接写入成功标记或使用静态字符串断言冒充实测；所有隔离存档内的测试预置均经 `OathGuard.RecordPreset` 显式记录到 `events.jsonl` 与 `result.json` 的 `presets` 数组。

---

## 用法

```bash
# 推荐：主集成打包出 .tmod 后优先跑单人验收（默认自动复用 obj/wrathcheck-*/fixture）
python3 -B tools/oathcheck/run.py --tmod obj/<release>/save/Mods/Warhammer40kMod.tmod --suite single

# 单人 + 双人完整验收
python3 -B tools/oathcheck/run.py --tmod obj/<release>/save/Mods/Warhammer40kMod.tmod --suite all

# 指定明确基座或强制重建新基座
python3 -B tools/oathcheck/run.py --tmod <path/to/Warhammer40kMod.tmod> --fixture obj/wrathcheck-xxxx/fixture --suite single
python3 -B tools/oathcheck/run.py --tmod <path/to/Warhammer40kMod.tmod> --fixture fresh --suite single

# 仅验证双人同步（可自定义超时秒数与语言）
python3 -B tools/oathcheck/run.py --tmod <path/to/Warhammer40kMod.tmod> --suite duo --duo-timeout 360 --lang zh-Hans --p2-lang en-US

# 从源码隔离快照编译并运行（默认仅向快照副本合并 production/ThreeFronts/*.json，不改原仓库 HJSON）
python3 -B tools/oathcheck/run.py --source Warhammer40kMod --suite single
```

### 主要参数

| 参数 | 说明 | 默认值 |
| --- | --- | --- |
| `--tmod <path>` | 指定已构建好的 `Warhammer40kMod.tmod`（与 `--source` 互斥） | — |
| `--source <dir>` | 指定源码目录，复制到本次 `obj/oathcheck-*/source_snapshot` 后隔离编译 | `Warhammer40kMod`（当未传 `--tmod` 时） |
| `--suite` | `single` / `duo` / `all`（先 `single` 后 `duo`）/ `fixture` | `all` |
| `--fixture` | `auto`（优先复用最新 `obj/wrathcheck-*/fixture` 或 `obj/oathcheck-*/fixture`）/ `fresh` / 显式隔离路径 | `auto` |
| `--lang` / `--p2-lang` | `zh-Hans` 或 `en-US` | `zh-Hans` |
| `--single-timeout` / `--duo-timeout` | 单人 / 双人运行超时（秒） | `300` / `300` |
| `--no-merge-loc` | 使用 `--source` 时跳过向隔离快照合并 `production/ThreeFronts/*.json` | 否 |

---

## 验收项与实图清单

### 单人套件（`SingleSuite.cs`）

| Check ID | 验证内容 | 对应实图 |
| --- | --- | --- |
| `registry_counterplay_trophies` | `PowerParry`(`X`) / `VectorEvade`(`Z`) 按键注册、不与 `O/K/G/V/Space` 冲突，3 件战利品注册 | — |
| `counterplay_unarmored_guard` | 未穿动力甲时格挡与闪避均被拒绝 | — |
| `counterplay_evade_displacement_cooldown` | 阿斯塔特水平矢量闪避真实位移（`55..165px`）、冷却 `72t`、冷却中拒发及冷却恢复 | `01_counterplay_evade.png` |
| `counterplay_evade_8way_diagonal` | 右上 45° 八向对角矢量闪避方向与双轴位移 | — |
| `counterplay_evade_wall_collision` | 1 格实心石墙：贴墙启动拒绝且不空耗冷却；32px 跑入墙体零穿墙 | `02_counterplay_wall_stop.png` |
| `counterplay_parry_success` | 主动格挡拦截真实 `Player.Hurt`（0 扣血、消耗窗口、冷却 `36t`、开启 `120t` 反击窗） | `03_counterplay_parry_arc.png`, `04_counterplay_parry_success.png` |
| `counterplay_parry_riposte_damage` | 链锯剑基线伤害 vs 反击必暴击伤害增幅、狱火附着、单次原子消耗（后续挥击不重复触发） | `05_counterplay_riposte_slash.png` |
| `counterplay_parry_whiff_window` | 格挡空窗后进入破防态、长冷却（`96t`）、受击禁用格挡/闪避、观测 `ModifyHurt` `1.20x` 受击倍率与真实扣血并打断破防 | `06_counterplay_parry_whiff.png` |
| `counterplay_terminator_preserves_ironhalo` | 终结者主动格挡优先于铁光环执行并保留 `IronHaloReady` | — |
| `oath_initial_state` | 初始 `CompletedCount == 0`、`Honored(SpaceWolves) == false`、`Progress == 0/14`、公开文案非空 | — |
| `oath_trial_no_progress_and_taint_guard` | 试用模式（`DebugUnlockAll`）击杀不刷进度；试用期造成伤害后关试用再补刀仍受污染标记阻止 | — |
| `oath_partial_progress_and_switch_preserve` | 正规击杀推进部分进度；切换其他军团再切回后进度保留 | — |
| `oath_completion_and_public_api` | 太空野狼实杀满 `14/14` 完成誓约：`Honored(SpaceWolves) == true`、`CompletedCount == 1`、其他军团未误标 | `07_oath_completed.png` |
| `oath_reward_effects_active` | 太空野狼荣誉奖励实测：`+12%` 近战攻速、近战命中附带霜火、近距击杀回血 `+4` | — |
| `oath_switch_armor_and_save_isolation` | 切至未荣誉军团奖励即时失效、切回恢复、脱甲失效、内存 `TagCompound` 持久化格式完整 | — |
| `oath_codex_k_menu_screenshot` | 荣誉达成后打开 K 军团典籍菜单截图并正常关闭 | `08_codex_k_menu_oath.png` |
| `trophy_vigil_prism_lmb_rmb` | `VigilPrism` 左键直射（`depth=0`）+ 右键双镜部署 + 左键折射/双镜汇聚（`depth=1,2`）命中与暗影焰 | `09_trophy_vigil_prism.png` |
| `trophy_brood_mortar_lmb_rmb` | `BroodMortar` 左键抛射 3 枚孢囊命中并成熟 + 右键突触引爆（`BroodBlastProj` + `BroodGlobProj`）命中与剧毒/灵液 + 空囊右键禁发 | `10_trophy_brood_mortar.png` |
| `trophy_oath_glaive_lmb_rmb` | `OathGlaive` 左键二段连招（`step 0,1`）+ 右键回旋投掷与中途召回（`ai[0]=3`）接回触发 `OathSurge` + 左键强化 `OathSever`（`step 2` + `OathWaveProj`）命中与消耗 | `11_trophy_oath_glaive_throw.png`, `12_trophy_oath_glaive_sever.png` |
| `arena_cleanup_isolation` | 清理后远端对照 NPC 仍存活 | — |

### 双人套件（`DuoSuite.cs`）

| 角色 | Check ID | 验证内容 | 对应实图 |
| --- | --- | --- | --- |
| `Host` | `duo_host_players_joined` | 专服观察到 `Vanguard` 与 `VanguardB` 双人在线 | — |
| `Host` | `duo_host_counterplay_pkt91` | 专服收到并校验 P1/P2 的闪避与格挡同步（包 `91`） | — |
| `Host` | `duo_host_oaths_pkt92` | 专服校验 P1 太空野狼正规击杀并权威推进誓约进度（包 `92`） | — |
| `Host` | `duo_host_trophies_and_damage_sync` | 专服同步三件战利品弹体并对共享目标产生权威扣血 | — |
| `P1`/`P2` | `duo_client_connection_and_mp_guard` | 双端互见，且联机下 `LegionDebugApi.UnlockAll` / `DebugPanelSystem` 严格禁用 | — |
| `P1`/`P2` | `duo_client_counterplay_pkt91` | 本地触发闪避/格挡，且观测到远端队友的 Counterplay 同步状态 | — |
| `P1` | `duo_p1_oath_pkt92_sync` | 客户端收到专服回传的太空野狼誓约进度（`>= 1`） | — |
| `P1`/`P2` | `duo_client_trophies_sync` | 本地战利品发射/命中，且观测到远端队友的战利品弹体同步 | `duo_p1_oath_trophies.png`, `duo_p2_oath_trophies.png` |

---

## 记录的测试预置（仅存在于本次隔离存档 `obj/oathcheck-*/`）

以下预置均在运行时自动写入 `events.jsonl` 与 `result.json -> presets`：

1. `arena_flat_surface` / `duo_host_arena`：在隔离测试世界内平整测试地面与空域，防止地形起伏干扰位移与弹道观测。
2. `pilot_baseline_stats` / `duo_p1_loadout` / `duo_p2_loadout`：为隔离测试角色配置 `400 HP / 200 Mana`、动力甲与待测武器。
3. `counterplay_stone_wall`：临时放置 1 格厚实心石块墙体用于测试矢量闪避防穿墙，测毕即刻移除。
4. `counterplay_parry_dummy`：生成 `20000 HP / 18 DEF / 0` 接触伤害的固定 `PlagueMarine` 用于格挡反击伤害实测。
5. `oath_trial_mobs` / `oath_real_combat_waves` / `duo_host_targets`：在隔离测试存档内使用标准 `EntitySource_SpawnNPC`（不带 `wh40k_spawn` 测试标记）生成真实敌对 `PlagueMarine`，使正规战斗击杀自然走完 `OathCombatNpc.OnKill` 与 `OathPlayer` 真实判定路径。

---

## 依赖与主集成待补缺项

本工具编写时已对齐以下实际公开接口：
- `Warhammer40kMod.Common.Counterplay.CounterplayPlayer` / `CounterplayParryStage` / `CounterplaySystem`
- `Warhammer40kMod.Common.Oaths.OathPlayer`（`CompletedCount`, `Honored(LegionId)`, `Objective(LegionId)`, `Reward(LegionId)`, `Progress(LegionId)`, `Target(LegionId)`, `IsActiveBonus(LegionId)`）
- `Warhammer40kMod.Content.Trophies.VigilPrism` / `BroodMortar` / `OathGlaive` / `TrophyPlayer` 及对应弹体类

在主集成尚未合入前，存在以下明确依赖（**未伪造通过**）：

1. **网络包分派（影响 `duo` 套件的包 `91` / `92` 项）**：`Warhammer40kMod/Common/Systems/FieldOrders.cs` 尚未在 `FieldOrders.Receive` 的服务端与客户端分支接入 `(PacketKind)91 => ReceiveCounterplay(reader, sender)` 与 `(PacketKind)92 => ReceiveOaths(reader, sender)`。未接线前运行 `--suite duo` 时，`duo_host_counterplay_pkt91`、`duo_client_counterplay_pkt91`、`duo_host_oaths_pkt92`、`duo_p1_oath_pkt92_sync` 会如实报 `FAIL`；单人套件 `--suite single` 不依赖网络包分派。
2. **K 菜单誓约展示（影响 `08_codex_k_menu_oath.png` 视觉内容）**：`Warhammer40kMod/Common/Doctrines/DoctrineUI.cs` 尚未由主集成接入 `OathPlayer.CompletedCount`、`Honored(id)`、`Objective(id)`、`Reward(id)` 的 UI 绘制。当前单人套件在完成太空野狼誓约后会如实打开并截取 K 菜单实图，主集成合入 `DoctrineUI.cs` 后即可直接凭该图人工复核新 UI 排版。
3. **本地化合并**：`production/ThreeFronts/*.json`（含 `Counterplay.json` 及并行模块陆续提交的 `Oaths.json` / `Trophies.json`）尚未由主集成合入本体 HJSON；各模块目前保留代码内双语回退，且 `run.py --source` 会在隔离快照副本中尝试预合并 `production/ThreeFronts/*.json`。
4. **并行模块整包编译状态**：本任务遵守协作约束未启动客户端/服务器、未改主项目代码。若主集成在并行章节代码（如 `Common/Chapters/*`）尚未收尾前尝试从源码构建整包，需待主集成修复跨模块编译后再用 `--tmod` 或 `--source` 执行本工具。
