# 《泰拉沦陷》1.1.0（B 发行候选）黑色军团真实升阶（II / III 阶）与落盘实测报告

- **验证范围**：在保留既有 1.0.0 旧版通关档向前兼容全部 17 项检查（`legacy_fort`、`reload_fort`、`fresh_world` 初段）的基础上，于 `fresh_world` 后段在独立副本内使用旧角色 `Ember` 原有终结者套（`Terminator`）自然施放非初始终局军团 **`BlackLegion`（ID 21）** 战技、自然等待冷却、击杀多名定点 Mod 敌人（`PlagueMarine`），完整实测 **Rank I → Rank II（≥ 120 XP）→ Rank III（≥ 360 XP）** 真实升阶、阶位冷却缩放（`720 × 0.92 × 1.00 / 0.92 / 0.84` → `662 / 609 / 556` ticks）、魔爪弹幕数升级（`5 → 7`）、实弹伤害命中、真实 `WorldGen.SaveAndQuit` 落盘，以及新增第 4 阶段独立冷客户端重载（`reload_fresh_rank3`）验证 III 阶与精通经验持久化。
- **总结论**：**PASS（4 阶段 25/25 断言全绿，0 阻断缺陷，6 份日志 0 ERROR / 0 异常）**，全流程耗时 `2m55s`。
- **目标产物（原样复测）**：[Warhammer40kMod.tmod](/Users/linghe/project/terraria/obj/release-3v707hga/save/Mods/Warhammer40kMod.tmod)（SHA-256：`7cbbfce8d671e9c40be3abc69c4e50109faab70d386f4a436f15cfa656239dc5`，`5,758,913` 字节）。
- **测试工具与产出路径**：
  - 入口脚本：[tools/legacycheck/run.py](/Users/linghe/project/terraria/tools/legacycheck/run.py)
  - 隔离探针：[tools/legacycheck/LegacyCheck/LegacyCheck.cs](/Users/linghe/project/terraria/tools/legacycheck/LegacyCheck/LegacyCheck.cs)
  - 汇总报告：[obj/legacycheck-wk4id2qd/summary.json](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/summary.json)
  - 保存前快照：[obj/legacycheck-wk4id2qd/pre_save_snapshot.json](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/pre_save_snapshot.json)、[obj/legacycheck-wk4id2qd/fresh_pre_save_snapshot.json](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/fresh_pre_save_snapshot.json)

---

## 一、隔离与无作弊核查

- **隔离沙箱**：全程仅在 [obj/legacycheck-wk4id2qd](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd) 下运行；1 个 `1280×720` 静音窗口顺序执行，未录视频/音频，未修改游戏源码、其他测试目录、原有 `obj` 存档或全局环境；结束后确认 0 残留进程。
- **严禁作弊/注入**：全程 `DebugUnlockAll=False`、`ProvingGround.Trial=0`；未注入精通经验、未伪造解锁、未重置冷却、未开启试用、未修改真实玩家文件。所有靶子均由探针生成的真实非雕像、非演练 Mod 敌人 `PlagueMarine`（`SpawnedFromStatue=false`、`lifeMax >= 80`）构成。
- **超时、场景与 ID 复用处理**：
  - **超时**：`fresh_world` 外部进程超时上调至 `420s`，探针内设总 tick 护栏（`9000` ticks）及每轮冷却等待上限（`1000` ticks），并在 `run.py` 捕获超时后通过 `safe_stop_child` 精确清理并照常写盘汇总。
  - **场景**：`FindOpenClusterPoint()` 在不改动世界方块前提下选取 `96×96` 空中净空且与角色有直视通线的靶点，集群目标校验 `CanHitLine` 与无实心碰撞，每 tick 清理周围自然敌怪。
  - **NPC/掉落 ID 复用**：`LegacyCheckNpcHooks` 启用 `InstancePerEntity => true` 并以递增 `SpawnWaveId` 标记当波靶子，击杀瞬间清零 `SpawnWaveId`，杜绝 Terraria `Main.npc` 槽位复用导致的误锁定/误计数；每波清理靶点附近地面掉落物（`ClearCombatAreaDrops`），防止掉落物堆积或误拾取污染角色 `52` 件原装清单。
- **原始 1.0.0 旧档零篡改**（[obj/campaign/expeditions/archiverc/save](/Users/linghe/project/terraria/obj/campaign/expeditions/archiverc/save)）：4 个原始文件运行前后 SHA-256 逐字节一致。

---

## 二、可重跑命令

```bash
python3 -B tools/legacycheck/run.py \
  --tmod obj/release-3v707hga/save/Mods/Warhammer40kMod.tmod \
  --expected-sha256 7cbbfce8d671e9c40be3abc69c4e50109faab70d386f4a436f15cfa656239dc5
```

默认参数 `python3 -B tools/legacycheck/run.py --tmod <path>` 自动跑完 4 个冷进程阶段，保留原 `summary.json` 结构。

---

## 三、黑色军团真实升阶与阶位数值对照（终结者套）

| 阶位 | 触发前 XP → 施放后 XP | 理论冷却（ticks） | 实测初始冷却 / `MaxCooldownForCurrent` | 实测魔爪弹幕（`DoctrineBladeProj`） | 实测魔爪命中 / 伤害 | 当次总弹幕 / 总命中 / 总伤害 / 击杀 |
| --- | --- | --- | --- | --- | --- | --- |
| **Rank I**（`fresh_world` 首轮） | `28 → 56` | `Round(720 × 0.92 × 1.00) = 662` | **`662` / `662`** | **`5`** | 纳入总命中 | `7` / `10` / `1429` / `1` |
| **Rank I → II 推进波** | `56 → 174`（跨越 `120`） | `662` | **`662` / `662`** | **`5`** | — | `7` / `19` / `2892` / `10` |
| **Rank II 实测波**（同步推至 III） | `174 → 412`（跨越 `360`） | `Round(720 × 0.92 × 0.92) = 609` | **`609` / `609`** | **`5`** | **`5` 命中 / `586` 伤害** | `7` / `31` / `5375` / `22` |
| **Rank III 实测波** | `412 → 444` | `Round(720 × 0.92 × 0.84) = 556` | **`556` / `556`** | **`7`（`5 → 7`）** | **`7` 命中 / `849` 伤害** | `9`（`zone=1, blade=7, shock=1`）/ `12`（`zone=4, blade=7, shock=1`）/ `2006` / `1` |

> 其余 23 支军团精通经验全程均为 **`0`**，无任何跨军团串号或污染。

---

## 四、四阶段冷进程实测明细（25/25 PASS）

### 4.1 Session 1：`legacy_fort`（9/9 PASS，保留全部既有检查）

| 断言 ID | 结果 | 关键实测数据 |
| --- | --- | --- |
| `legacy_campaign_9_of_9` | **PASS** | `Defended=0x7 (3/3)`, `Defeated=0x3F (6/6)`, `Complete=True`, `9/9` |
| `legacy_equipment_recognized` | **PASS** | 角色 `52` 件物品（`33` 件 WH40k），`unloadedPlayer=0`，世界 `unloaded=0/0/0` |
| `legacy_power_armor_recognized` | **PASS** | `Terminator` 三件套正常识别 |
| `legacy_natural_unlock_24_of_24` | **PASS** | `DebugUnlockAll=False`, `Trial=0`, `0xFFFFFF`, `24/24` 自然解锁 |
| `non_starter_chapter_selected` | **PASS** | 切换至非初始军团 `BlackLegion (21)` |
| `non_starter_cast_and_combat_hit` | **PASS** | `initCd=662`, `talons=5`, `projs=7`, `hits=10`, `totalDmg=1388`, `kills=1`, `cdNow=591` |
| `natural_mastery_growth_earned` | **PASS** | `xp=0->28`, `rank=1`, `otherLegionsXpSum=0` |
| `disk_tplr_updated_after_save` | **PASS** | `Ember.tplr` SHA-256 `528e2754b1c9` → `7d2ed8671be6` |
| `legacy_sources_untouched` | **PASS** | 原始 1.0.0 存档 4/4 文件哈希未变 |

### 4.2 Session 2：`reload_fort`（5/5 PASS，保留全部既有检查）

| 断言 ID | 结果 | 关键实测数据 |
| --- | --- | --- |
| `reload_campaign_9_of_9_preserved` | **PASS** | `9/9` 完整保留 |
| `reload_equipment_preserved` | **PASS** | `exact_match(52 items)`, `Terminator`, `unloaded=0` |
| `reload_legion_selection_and_unlocks_preserved` | **PASS** | `BlackLegion`, `24/24`, `DebugUnlockAll=False` |
| `reload_mastery_growth_preserved` | **PASS** | `xp=28`, `rank=1`, `otherLegionsXpSum=0` |
| `reload_cooldown_persisted_and_ticks` | **PASS** | `savedCd=587 -> loadCd=579 -> after15Ticks=564`, `recastBlocked=True` |

### 4.3 Session 3：`fresh_world`（8/8 PASS，保留原 3 项 + 新增 5 项升阶与落盘检查）

| 断言 ID | 结果 | 关键实测数据 |
| --- | --- | --- |
| `fresh_world_is_blank` | **PASS** | 新世界 `BlankField` 为 `0/9` 空白世界 |
| `fresh_world_character_state_carried` | **PASS** | 携带 `24/24`, `BlackLegion`, `xp=28`, `Terminator`, `exact_match(52 items)` |
| `fresh_world_non_starter_cast_and_growth` | **PASS** | Rank I `initCd=662`, `talons=5`, `hits=10`, `dmg=1429`, `kills=1`, `xp=28->56` |
| `mastery_rank2_reached_naturally` | **PASS** | 自然等冷却后 1 波击杀 `10` 名 `PlagueMarine`，`xp=56->174 (>= 120)`，真实升至 **Rank 2** |
| `mastery_rank2_cooldown_and_combat` | **PASS** | Rank 2 施放：`initCd=609`（`720×0.92×0.92`）, `maxCd=609`, `talons=5`, `talonHits=5 (dmg=586)`, `totalHits=31`, `totalDmg=5375`, `kills=22`, `xp=174->412` |
| `mastery_rank3_reached_naturally` | **PASS** | `xp=412 (>= 360)`，真实升至 **Rank 3**，`otherLegionsXpSum=0`, `DebugUnlockAll=False` |
| `mastery_rank3_cooldown_talons_and_hit` | **PASS** | Rank 3 施放：`cdProgression=662->609->556`, `maxCd=556`（`720×0.92×0.84`）, `talons=5->5->7`, `projs=9`, `talonHits=7 (dmg=849)`, `totalHits=12`, `totalDmg=2006`, `kills=1`, `xp=412->444` |
| `disk_fresh_tplr_updated_after_save` | **PASS** | `WorldGen.SaveAndQuit` 落盘后 `Ember.tplr` SHA-256 `7d2ed8671be6` → `4c591dec4e73` |

### 4.4 Session 4：`reload_fresh_rank3`（3/3 PASS，新增冷客户端重载验证）

| 断言 ID | 结果 | 关键实测数据 |
| --- | --- | --- |
| `reload_rank3_mastery_persisted` | **PASS** | 全新冷进程载入保存后的 `Ember + BlankField`：`BlackLegion`, **`rank=3`**, **`xp=444`**（与保存前 `444` 一致且 `>= 360`）, 其余 23 军团均为 `0`, `24/24`, `DebugUnlockAll=False`, `Trial=0` |
| `reload_rank3_equipment_and_blank_world_preserved` | **PASS** | `BlankField` 仍为空白世界，`Terminator` 完好，`exact_match(52 items)`，零 `Unloaded` |
| `reload_rank3_cooldown_and_maxcd_persisted` | **PASS** | `savedCd=471 -> loadCd=463 -> after15Ticks=448`, `maxCd=556`, 冷却期间拦截施放 `recastBlocked=True` |

---

## 五、视觉截图证据与日志审计

- **Rank III 实战 7 道魔爪汇聚命中截图**（左上 HUD 显示 `掠夺者混沌裂天斩` 三格金点亮，画面可见 7 道紫金魔爪对称汇聚至黑金裂隙并打出实弹伤害 `230`）：
  - [04_fresh_blacklegion_rank3_combat.png](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/fresh_world/stills/04_fresh_blacklegion_rank3_combat.png)
- **Rank III 典籍面板实证截图**（`24 / 24`、`战技阶位 III · 满阶精通`、金色满条、`冷却 9.3秒 · 威能 171`、`试用全部` 未激活、仅黑色军团 3 格点亮）：
  - [05_fresh_codex_rank3.png](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/fresh_world/stills/05_fresh_codex_rank3.png)
- **沿用既有截图**：
  - [01_legacy_codex_natural_24.png](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/legacy_fort/stills/01_legacy_codex_natural_24.png)
  - [02_legacy_manual_9of9.png](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/legacy_fort/stills/02_legacy_manual_9of9.png)
  - [03_legacy_blacklegion_combat.png](/Users/linghe/project/terraria/obj/legacycheck-wk4id2qd/legacy_fort/stills/03_legacy_blacklegion_combat.png)
- **日志审计**：全部 6 份日志（`build-LegacyCheck.log`、`blank_worldgen/server.log`、`legacy_fort/client.log`、`reload_fort/client.log`、`fresh_world/client.log`、`reload_fresh_rank3/client.log`）均 **0 `/ERROR]`、0 `/FATAL]`、0 异常**。
