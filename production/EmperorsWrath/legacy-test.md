# 《泰拉沦陷》1.1.0（B 发行候选）单人旧版通关档向前兼容实测报告

- **验证范围**：1.0.0 已通关单人世界与角色（`Fort.wld/.twld` + `Ember.plr/.tplr`）在 1.1.0 发行候选 `.tmod` 包下的向前兼容，覆盖 3 场防守 + 6 位首领 `9/9` 战绩保留、旧版装备与世界方块/箱子零 `Unloaded` 识别、现有终结者动力甲识别、无试用无调试下全 24 支军团自然解锁、非初始军团选择与实战施放命中成长、正常 `WorldGen.SaveAndQuit` 后冷进程重载保留，以及同一已解锁角色携带状态进入全新空白 1.1.0 世界。
- **总结论**：**PASS（全部通过，17/17 断言全绿，0 阻断缺陷，0 日志 ERROR / 异常）**。
- **目标产物**：[Warhammer40kMod.tmod](/Users/linghe/project/terraria/obj/release-e0pfe4hx/save/Mods/Warhammer40kMod.tmod)（原样副本，SHA-256：`0699947277e75de523785d2dd25ed096fbfa652c749ca068ffa83615deb0b308`，`5,758,350` 字节）。
- **独占产物与实测汇总**：
  - 验证入口：[tools/legacycheck/run.py](/Users/linghe/project/terraria/tools/legacycheck/run.py)
  - 隔离探针：[tools/legacycheck/LegacyCheck/LegacyCheck.cs](/Users/linghe/project/terraria/tools/legacycheck/LegacyCheck/LegacyCheck.cs)、[tools/legacycheck/LegacyCheck/build.txt](/Users/linghe/project/terraria/tools/legacycheck/LegacyCheck/build.txt)
  - 汇总报告：[obj/legacycheck-z89uelbe/summary.json](/Users/linghe/project/terraria/obj/legacycheck-z89uelbe/summary.json)
  - 保存前快照：[obj/legacycheck-z89uelbe/pre_save_snapshot.json](/Users/linghe/project/terraria/obj/legacycheck-z89uelbe/pre_save_snapshot.json)

---

## 一、隔离约束与旧档零篡改核查

- **隔离运行**：全流程仅在 [obj/legacycheck-z89uelbe](/Users/linghe/project/terraria/obj/legacycheck-z89uelbe) 下运行，探针 `LegacyGuard` 强制校验 `obj/legacycheck-*` 目录边界、无符号链接与 40 位一次性 `LEGACYCHECK_KEY` 票据；未使用默认 `Mods` 或用户真实存档，未修改正式源码与其他测试目录。
- **静音单窗**：仅按顺序启动 1 个 `1280×720` 静音窗口（`VolumeSound=0`、`VolumeAmbient=0`、`VolumeMusic=0`、`CloudSavingDefault=false`、`AutoSave=false`）；未录屏/录音、未触碰全局进程、未外传、未额外委派；结束确认 0 残留进程。
- **严禁伪造进度**：全程未调用 `LegionDebugApi.UnlockAll / SetRank / ResetCooldown`，未通过反射写 `UnlockedMask`、`Defended`、`Defeated`、`_masteryXp` 或 `CooldownTicks`，未改动 `Ember` 的装备栏或 `Fort` 世界地形方块；全部流程走真实 `RequestSelectLegion`、`RequestCastArt`、自然冷却递减与真实 `WorldGen.SaveAndQuit`。
- **1.0.0 原始测试素材零篡改**（来源：[obj/campaign/expeditions/archiverc/save](/Users/linghe/project/terraria/obj/campaign/expeditions/archiverc/save)）：

| 原始素材文件 | 大小（字节） | 运行前 SHA-256 | 运行后 SHA-256 | Session 1 正常保存后副本 SHA-256 |
| --- | ---: | --- | --- | --- |
| `Worlds/Fort.wld` | 7,075,977 | `9da2f7d97565...e071455f` | `9da2f7d97565...e071455f`（一致） | `2e6a1d949396...572585f` |
| `Worlds/Fort.twld` | 46,178 | `0176037ba122...af37b5d` | `0176037ba122...af37b5d`（一致） | `402031a3580c...01b3a1aa` |
| `Players/Ember.plr` | 3,696 | `856f46f6914e...50eab53` | `856f46f6914e...50eab53`（一致） | `8060ff883a16...135da7b1` |
| `Players/Ember.tplr` | 824 | `528e2754b1c9...53dedf9b` | `528e2754b1c9...53dedf9b`（一致） | `ae384e9b17c6...09e0885a`（已落盘更新） |

---

## 二、可重跑命令

在项目根目录 `/Users/linghe/project/terraria` 执行：

```bash
python3 -B tools/legacycheck/run.py \
  --tmod obj/release-e0pfe4hx/save/Mods/Warhammer40kMod.tmod \
  --expected-sha256 0699947277e75de523785d2dd25ed096fbfa652c749ca068ffa83615deb0b308
```

产物 `obj/legacycheck-*/summary.json` 固定包含顶层 `target_sha256`、`passed` 及 `sessions`（`legacy_fort` / `reload_fort` / `fresh_world` 各项含 `verdict.passed` 与 `verdict.checks` 列表，每项含 `id` 与 `status="pass"|"fail"`）。

---

## 三、三阶段冷进程实测明细（17/17 PASS）

### 3.1 Session 1：`legacy_fort`（1.0.0 `Ember` 载入 `Fort` → 核查 → 实战 → 正常保存退出）

| 断言 ID | 结果 | 实测数据 |
| --- | --- | --- |
| `legacy_campaign_9_of_9` | **PASS** | `Defended=0x7 (3/3)`（虫巢/墓穴/亚空间）、`Defeated=0x3F (6/6)`（六位首领）、`Complete=True`、总计 `9/9` |
| `legacy_equipment_recognized` | **PASS** | 角色持有 `52` 件物品（含 `33` 件 `Warhammer40kMod` 装备/武器/核心/材料，如终结者三件套、`VictoryStandard`、`StormLance`、`PlasmaGun`、`Bolter`、`DreadnoughtCore`、`KnightCore`、`OrbitalTargeter`、`FieldManual`、`BoltRound×3318` 等），`unloadedPlayer=0`；世界含 `6` 个模组方块（如 `ImperialForge`）与 `16` 件箱内模组物品，`unloadedTiles/Walls/ChestItems = 0/0/0` |
| `legacy_power_armor_recognized` | **PASS** | 角色现有装备栏 `armor[0..2]` 为 `[TerminatorHelmet, TerminatorBreastplate, TerminatorGreaves]`，`PowerArmor.WearingPowerArmor=True`、`DoctrinePlayer.HasPowerArmor=True`，正确识别为 `Terminator` 套装（获 `威能+22% 冷却-8%` 增幅） |
| `legacy_natural_unlock_24_of_24` | **PASS** | `DebugUnlockAll=False`、`ProvingGround.Trial=0` 下，`UnlockedMask=0xFFFFFF`、`CountUnlocked()=24/24`、`IsPermanentlyUnlocked=24/24`；1.0.0 旧角色无 `doctrine*` 键时安全迁移为默认 `Ultramarines`、`initCd=0`、`initXpSum=0` |
| `non_starter_chapter_selected` | **PASS** | 通过正常 `RequestSelectLegion` 切换至非初始终局军团 **`BlackLegion`（ID 21，解锁条件 `FourBossesOrComplete`）**，`isNonStarter=True`、`permUnlocked=True` |
| `non_starter_cast_and_combat_hit` | **PASS** | 以现有 `Terminator` 套装正常调用 `RequestCastArt` 释放「掠夺者混沌裂天斩」，生成 `7` 个战技弹幕（`DoctrineZoneProj` / `DoctrineBladeProj` / `DoctrineShockwaveProj`），实弹命中 `10` 次、总伤 `1343`、击杀 `1` 个非演练真实 `PlagueMarine`，进入冷却（初始 `662` ticks，75 ticks 后 `591` ticks） |
| `natural_mastery_growth_earned` | **PASS** | 实战命中与击杀自然积累精通经验 `0 -> 28`（`+28` XP，Rank 1），其余 23 支军团均为 `0` XP，`DebugUnlockAll=False` |
| `disk_tplr_updated_after_save` | **PASS** | 真实 `WorldGen.SaveAndQuit` 落盘后 `Ember.tplr` SHA-256 由 `528e2754b1c9` 更新为 `ae384e9b17c6` |
| `legacy_sources_untouched` | **PASS** | 原始 1.0.0 目录下 4 个存档文件 SHA-256 逐字节未变 |

### 3.2 Session 2：`reload_fort`（全新冷 OS 进程重载保存后的 `Ember` + `Fort`）

| 断言 ID | 结果 | 实测数据 |
| --- | --- | --- |
| `reload_campaign_9_of_9_preserved` | **PASS** | `Defended=0x7 (3/3)`、`Defeated=0x3F (6/6)`、`Complete=True`、`9/9` 完整保留 |
| `reload_equipment_preserved` | **PASS** | 全部 `52` 件物品逐槽位/类型/堆叠/词缀精确一致（`exact_match(52 items)`），`unloadedPlayer=0`、世界 `unloaded=0/0/0`，`Terminator` 套装持续识别 |
| `reload_legion_selection_and_unlocks_preserved` | **PASS** | `SelectedLegion=BlackLegion`、`UnlockedMask=0xFFFFFF`、`24/24` 自然解锁、`DebugUnlockAll=False` 完整保留 |
| `reload_mastery_growth_preserved` | **PASS** | `BlackLegion` 精通保留为 `28` XP（Rank 1），其余 23 支军团均为 `0` XP |
| `reload_cooldown_persisted_and_ticks` | **PASS** | 冷却跨冷进程保留（保存 `587` → 重载 `579` → 15 ticks 后 `564`），冷却期间调用 `RequestCastArt` 正确拦截（`recastBlocked=True`） |

### 3.3 Session 3：`fresh_world`（已解锁 `Ember` 携带状态进入空白 1.1.0 世界 `BlankField`）

| 断言 ID | 结果 | 实测数据 |
| --- | --- | --- |
| `fresh_world_is_blank` | **PASS** | 新生成隔离世界 `BlankField` 确为 0 进度空白世界：`Defended=0x0`、`Defeated=0x0`、`Complete=False`、`hardMode=False`、`downedBoss1/2/3=(False,False,False)` |
| `fresh_world_character_state_carried` | **PASS** | `Ember` 携带 `UnlockedMask=0xFFFFFF (24/24)`、`SelectedLegion=BlackLegion`、`XP=28`、`Terminator` 套装及全部 `52` 件物品（`exact_match(52 items)`、`unloaded=0`）完整进入空白世界，`DebugUnlockAll=False` |
| `fresh_world_non_starter_cast_and_growth` | **PASS** | 自然等待冷却归零后，在空白世界以现有 `Terminator` 套装再次成功施放 `BlackLegion`（`7` 弹幕、`10` 命中、总伤 `1388`、击杀 `1`），精通经验自然续涨 `28 -> 56` |

---

## 四、自然解锁与实战游戏截图证据

1. **无试用无调试全 24 支自然解锁典籍截图**（顶部显示 `24 / 24`、全部 24 支军团点亮、顶部横幅识别 `终结者甲增幅 · 威能+22% 冷却-8%`、底部 `试用全部` 未激活）：
   - [01_legacy_codex_natural_24.png](/Users/linghe/project/terraria/obj/legacycheck-z89uelbe/legacy_fort/stills/01_legacy_codex_natural_24.png)
2. **1.0.0 旧世界 9/9 战绩保留手册截图**（3 条防线 + 6 位首领全部 `已完成`、`九战皆胜。泰拉守住了。`）：
   - [02_legacy_manual_9of9.png](/Users/linghe/project/terraria/obj/legacycheck-z89uelbe/legacy_fort/stills/02_legacy_manual_9of9.png)
3. **非初始军团 `BlackLegion` 现有终结者套装实战命中截图**（左侧 HUD 显示 `掠夺者混沌裂天斩` 生效中 + `反应堆能量 100% / 光环`，右侧实弹伤害 `157 / 144`，世界旧 `ImperialForge` 与箱子同框完好）：
   - [03_legacy_blacklegion_combat.png](/Users/linghe/project/terraria/obj/legacycheck-z89uelbe/legacy_fort/stills/03_legacy_blacklegion_combat.png)

---

## 五、日志审计、缺陷与验证限制

- **日志审计**：全部 5 份运行日志（`build-LegacyCheck.log`、`blank_worldgen/server.log`、`legacy_fort/client.log`、`reload_fort/client.log`、`fresh_world/client.log`）均 **0 `/ERROR]`、0 `/FATAL]`、0 异常**；仅见 tML 启动阶段常规资产阻塞提示（`Warhammer40kMod spent 20–29ms blocking on asset loading`）及 macOS FNA 良性 `D32S8` 深度缓冲警告。
- **真实缺陷**：本轮单人旧版通关档向前兼容实测 **未发现缺陷（0 项）**。
- **验证限制**：
  1. 本专项覆盖单人模式（多人旧档迁移与同步由 `tools/masterycheck` / `tools/wrathcheck` 专项验证）。
  2. 1.0.0 开发通关角色 `Ember` 现穿全套 `Terminator` 终结者甲，因此现有装甲实战链路直接实测的是 `Terminator` 套装（`Astartes` 普通动力甲共用同一 `PowerArmor` / `DoctrineTargetFilter` 识别路径，已在 `tools/doctrinecheck` 验证）。
  3. 实战验证使用简体中文（`zh-Hans`）客户端并在 `Fort` 出生点附近空旷处生成真实非演练 `PlagueMarine` 目标（不改动旧世界任何地形），精通成长验证覆盖 Rank 1 实弹累积与跨保存/跨空白世界续涨（`0 -> 28 -> 56` XP），未拉长至 Rank 2/3（`120/360` XP）阈值。
