# 《泰拉沦陷》1.1.0 · 军团战技最终包隔离复测报告

测试日期：2026-12-24（UTC `08:43–08:54`）  
被测二进制：`obj/release-jluv90gi/save/Mods/Warhammer40kMod.tmod`（5,736,006 字节）  
核验 SHA-256：`b98a8785b271dee31c268c9caa5ef1d4cb1c5eb2fbef0a53f9bea9aea5e353d2`（与原样拷贝至隔离目录产物一致，`sha256_verified=true`）  
隔离测试工具：[tools/doctrinecheck/run.py](../../tools/doctrinecheck/run.py) + 探针 [DoctrineSuite.cs](../../tools/doctrinecheck/DoctrineCheck/DoctrineSuite.cs) / [DoctrineCheck.cs](../../tools/doctrinecheck/DoctrineCheck/DoctrineCheck.cs)  
总体结论：**`FAIL`（暂不建议放行）** — 前次 6 类问题中 **4 类已完全修复，全 24 军团战技实弹扫测 24/24 通过、首帧日志 0 异常、典籍中英 100%/125% UI 排版与避让全部通过**，但复测检出 **2 项需集成者修改正式源码的真实阻断缺陷**（新存档默认热键被 `KeyLabels` 误判为「未绑定」且 `G`/`K` 失效；三支地面瞬步在熔岩坑边停住后仍被瞬步后初速度送入熔岩）。

---

## 1. 运行命令与隔离目录

```bash
python3 -B tools/doctrinecheck/run.py \
  --tmod obj/release-jluv90gi/save/Mods/Warhammer40kMod.tmod \
  --expected-sha256 b98a8785b271dee31c268c9caa5ef1d4cb1c5eb2fbef0a53f9bea9aea5e353d2
```

- **工具扩展**：`run.py` 已支持 `--tmod <file>`（及可选 `--expected-sha256`）原样复制并校验二进制 SHA-256，保留原 `--source` 与 `obj/doctrinecheck-*`、非符号链接 `Main.SavePath`、40 位一次性 `ticket` 隔离约束，并强制校验每轮客户端启动前 `save/input profiles.json` 不存在以稳定复现首帧状态。
- **两轮复测工作目录**：
  - 首轮（含 1 处探针旧字段误判）：`obj/doctrinecheck-6u3t8dhb`
  - 终轮（修正探针误判并补齐诊断采样，本报告基准）：`obj/doctrinecheck-opfep3i5`
    - 汇总：`obj/doctrinecheck-opfep3i5/summary.json`
    - 24 军团实弹扫测：`obj/doctrinecheck-opfep3i5/main_zh/sweep24.json`
    - 17 张 1280×720 实拍静帧：`obj/doctrinecheck-opfep3i5/main_zh/stills/`（14 张）、`obj/doctrinecheck-opfep3i5/codex_en/stills/`（3 张）

> **探针误判核实与修正记录**：首轮 `sweep_24` 中帝国之拳 `shieldCounter=0`（`intercepted=True`）经核查 `Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs:906,1126` 确认，权威拦截计数已由旧版 `Projectile.localAI[1]` 迁移至 `DoctrineZoneProj.InterceptCount`，属探针读取旧字段导致的误判；修正探针读取 `InterceptCount` 后，终轮全 24 军团 `24/24 PASS`。其余全部失败项均未弱化断言。

---

## 2. 关键失败点（需交由集成者修改正式游戏源码）

### [P1-A] 全新存档 / `Custom` 默认配置下 `KeyLabels` 将 tML 初始空列表误判为「用户清空」，导致开局显示 `[未绑定]`/`[Unbound]` 且默认 `G`/`K` 完全无响应
- **影响**：任何新建存档或首次启用 1.1.0 的玩家（默认 `Custom` 方案、`input profiles.json` 尚无本 Mod 键项）进入世界后，战术 HUD 与典籍底栏直接显示 **`[未绑定]`**（英文 **`[Unbound]`**），且直接按默认键 **`G` 无法施放战技、`K` 无法打开典籍**，必须手动进游戏按键设置逐项绑定。
- **实机证据**（`obj/doctrinecheck-opfep3i5/main_zh/events.jsonl` tick 186/190 + `summary.json`）：
  - 未改动任何键位时，`PlayerInput.CurrentProfile.Name == "Custom"`，但 `InputModes[Keyboard].KeyStatus` 中本 Mod 4 个键（`Warhammer40kMod/LegionArt`、`LegionCodex`、`DebugPanel`、`Eject`）均已存在且值为空列表 `[] (count=0)`（磁盘 `input profiles.json` 无 `Warhammer40kMod/*` 键）。
  - `keybind_default_display_zh` **FAIL**：`art='未绑定' (exp 'G'), codex='未绑定' (exp 'K')`。
  - `keybind_default_response_G_K_fresh` **FAIL**：在未修改 `KeyStatus` 时实按 `Keys.G` 与 `Keys.K`，`defaultG_cast=False (cd=0), defaultK_codexOpen=False`。
  - `keybind_display_en_all_states` **FAIL**：英文默认开局 `default=(Unbound, Unbound)`。
  - 实拍佐证：[01_hud_ready_astartes.png](../../obj/doctrinecheck-opfep3i5/main_zh/stills/01_hud_ready_astartes.png)、[03_codex_starter_6of24_zh.png](../../obj/doctrinecheck-opfep3i5/main_zh/stills/03_codex_starter_6of24_zh.png)、[12_codex_en.png](../../obj/doctrinecheck-opfep3i5/codex_en/stills/12_codex_en.png) 均实拍到开局即显示 `[未绑定]` / `[Unbound]`。
- **已通过的相关子项**（证明改键与逻辑本身生效）：
  - 自定义改键为 `F`/`H`：`keybind_custom_display_zh` PASS（实拍 [06c_codex_custom_keys_zh.png](../../obj/doctrinecheck-opfep3i5/main_zh/stills/06c_codex_custom_keys_zh.png) 显示 `[F] 释放战技 · [H] 军团选择`）、旧默认 `G`/`K` 被忽略 PASS、新键 `F` 施放与 `H` 开关典籍均 PASS。
  - 显式清空 `[]`：显示 `未绑定`/`Unbound`（实拍 [06d_hud_unbound_zh.png](../../obj/doctrinecheck-opfep3i5/main_zh/stills/06d_hud_unbound_zh.png)、[14_hud_unbound_en.png](../../obj/doctrinecheck-opfep3i5/codex_en/stills/14_hud_unbound_en.png)）且阻断默认 `G`/`K` PASS。
  - 字典缺失键（移除键模拟未水合）：显示 `G`/`K` 且回退响应 PASS，0 异常。
- **根因定位**：`Warhammer40kMod/Common/UI/KeyLabels.cs:46-47` 仅根据 `KeyStatus.TryGetValue(...) == true && bindings.Count == 0` 判定 `BindingState.Cleared`，无法区分“tML 在 `Custom` 方案为未持久化 Mod 热键生成的初始空列表”与“玩家主动在 Controls 中清空绑定”（对比 `DebugPanel.cs:109` 曾用 `bindings == null || bindings.Count == 0` 兜底）。

### [P1-B] 三支地面瞬步在熔岩坑前虽于落点停住，但瞬步后赋予的固定 `Player.velocity` 将玩家直接滑入/跳入熔岩
- **影响**：无 `lavaImmune` 的玩家站在熔岩坑前 3.5 格处，朝熔岩方向施放 **暗鸦守卫 / 午夜领主 / 鲨人战团** 瞬步时，`FindSafeBlinkPoint` 虽安全停在坑边前 20px，但紧随其后的技能初速度会在随后数帧内把三支军团全部推进熔岩。
- **实机证据**（`obj/doctrinecheck-opfep3i5/main_zh/events.jsonl` `blink_probe` `scenario="lava"`，`lavaX=35616.0`，起点 `35560.0`）：
  - **暗鸦守卫**（`DoctrinePlayer.cs:1226`, `velocity = dir * 6f`）：瞬时落点 `immCenterX=35596.0 (immLava=False)`，`immVel=(6.0, 0.2)` → 36 帧后 `settledCenterX=35692.1`（深入熔岩 76px，`anyLava=True`）。
  - **午夜领主**（`DoctrinePlayer.cs:1277`, `velocity = (dir.X * 5f, -5.5f)`）：瞬时落点 `immCenterX=35596.0 (immLava=False)`，`immVel=(5.0, -5.5)` → 向前起跳跨过坑沿落入 `settledCenterX=35703.3`（深入熔岩 87px，`anyLava=True`）。
  - **鲨人战团**（`DoctrinePlayer.cs:1465`, `velocity = dir * 9f`）：瞬时落点 `immCenterX=35596.0 (immLava=False)`，`immVel=(9.0, 0.3)` → 滑入 `settledCenterX=35750.0`（深入熔岩 134px，`anyLava=True`）。
- **建议修复方向**：当 `FindSafeBlinkPoint` 因前方悬崖或熔岩提前截断（或目标前方 1–2 格存在熔岩/悬崖）时，清零或大幅抑制瞬步后的水平前冲速度（含午夜领主水平跳速），确保安全停步后不再被自身惯性带入熔岩。

---

## 3. 四轮实机复测结果总表（基准：`obj/doctrinecheck-opfep3i5`）

| 复测项 / 会话 | 结果 | 实测观测证据 |
| --- | --- | --- |
| 全 6 份进程日志审计（`worldgen`/`prep` + 4 客户端） | **PASS** | **0 ERROR / 0 FATAL / 0 `KeyNotFoundException` / 0 静默捕获异常**（含新建存档无 `input profiles.json` 首帧） |
| 4 轮基础隔离（`main_zh` / `switch_beta` / `reload_alpha` / `codex_en`） | `switch_beta` **PASS**（3/3）<br>`reload_alpha` **PASS**（5/5）<br>`main_zh` **FAIL**（42/45）<br>`codex_en` **FAIL**（2/3） | 4 个失败项全部归属上述 **P1-A**（3 项）与 **P1-B**（1 项） |
| 穿甲门控 + 默认极限战士 + 终结者增幅 + 靶场/友军隔离 | **PASS** | 裸甲/缺件/侦察甲拦截；阿斯塔特 CD `540` 伤 `113` 增益 `+14%` 伤 / `+10%` 暴；终结者 CD `497` 伤 `142`；向导与兔子 0 伤；靶场演练期阻断施放 |
| 全 24 军团实弹扫测（`sweep_24`） | **PASS（24/24）** | 全 24 支精准冷却、冷却递减、重放拦截、真实命中与伤害、特色机制全过（含帝国之拳 `InterceptCount` 拦截、暗黑天使排热、灰骑士净化、午夜/鲜血鸦/怀言者标记与弱敌殉爆、鲨人残血必暴），且全程试用期 `mutatedLegions=0` |
| **复测 1：试用退出/重登零污染 & `/legion set` 锁定拒切** | **PASS** | 试用锁定黑色军团升 3 阶并真实命中 12 次击杀 1 敌，关闭试用后 `UnlockedMask=0x0001DC` 不变、24 军团 XP 零变更、临时阶位归 1、选定自动回退 `Ultramarines` 且可施放；试用火蜥蜴立即关试用残余弹幕归 0 且延迟 0 XP；`/legion set DarkAngels`（含 API `forceUnlock:true/false`）全部拒绝且不改位；**带试用态锁定钢铁之手 3 阶直接落盘重登（`reload_alpha`）**后 `DebugUnlockAll=False`、`cd=293` 保留、`UnlockedMask=0x0001DC`、`selected=Ultramarines` 可施放、`lockedWithXp=0`、`ironHandsRank=1` |
| **复测 2：三地面瞬步 Y+5 / Y+18 / 防穿墙 / 防入熔岩** | **部分 FAIL（P1-B）** | `Y+5` 全 3 支均 `135.0px` 真实命中（暗鸦 370 / 午夜 159 / 鲨人 116）；`Y+18` 全 3 支均 `135.0px` 真实命中（402 / 175 / 136）；2 格实心石墙前全 3 支均停在 `rightX=35632.0 <= wallX=35632.0` 无穿墙；**熔岩坑前全 3 支因瞬步后初速度入熔岩（FAIL，见 P1-B）** |
| **复测 3：黑色圣堂真实持握链锯剑 / 雷霆战锤追加斩** | **PASS** | 阿斯塔特链锯剑左键（`ChainswordSlash`）与右键锯切（`ChainswordSawProjectile`）均正确消耗 `ZealCharges`（`3->2->1`）并打出 `DoctrineShockwaveProj` 实伤（`69` / `72`）；雷霆战锤蓄力期 `ZealCharges` 保持 `3` 不空耗、松手下砸后精准触发追加斩（`3->2`，实伤 `76`） |
| **复测 4：战斗中脱甲立即终止姿态 / 炮台 / 盾墙** | **PASS** | 钢铁之手施放后脱甲 2 帧内 `ActiveTicks=0`、`statDefense=0`，脱甲后 32 帧炮台 `0` 发补射且冷却 `716->684` 保留（实拍 [11_unarmored_active_hud.png](../../obj/doctrinecheck-opfep3i5/main_zh/stills/11_unarmored_active_hud.png)）；帝国之拳脱甲后金盾静默消散、`hitsAfter=0` 无免费终爆、冷却 `714->708` 保留 |
| **复测 5：首帧日志无 `KeyNotFoundException`** | **PASS** | 全 6 份日志 `KeyNotFoundException = 0`，无 `静默捕获异常` |
| **复测 6：按键自定义 / 清空显示与响应** | **部分 FAIL（P1-A）** | 自定义 `F`/`H` 与显式清空后显示/响应/旧键屏蔽全部 PASS，但全新存档默认态因 `Custom` 空列表被误判为「未绑定」且默认 `G`/`K` 失效（FAIL，见 P1-A） |
| **复测 7：中英典籍 100%/125% UI 与 HUD 避让（实拍目检）** | **PASS（排版与遮挡全过）** | 实拍核查 17 张 1280×720 静帧：左上 `TacticalDock (18,82,224×56)` 彻底脱离左下聊天区（`01`/`02`/`06d`/`11`/`14`）；典籍开时 HUD 隐藏，中英 100% 与 125% `UIScale` 均严格居中无溢字，被动聊天与顶部黄字留在典籍后方（`03`–`06`/`12`–`13`）；主动聊天输入置于典籍最上层且不关闭典籍（`06b`）；背包与典籍双向互斥关闭 PASS（仅底栏/HUD 默认键文案受 P1-A 影响） |

---

## 4. 已知盲区

1. **多人专用服与跨客户端网络同步**：本套件严格在单人模式（`NetmodeID.SinglePlayer`）下运行，未实测 `DoctrineNet` 多人包（`HitReport` 校验/防伪造、`DiveImpact` 落地同步、帝国之拳多人防穿盾预测与权威计数、午夜/鲜血鸦/怀言者 `SyncNpcMarks` 队友同步、专用服禁 `Main.MouseWorld`、断线重连 `ServerSessionRecord` 冷却与精通同步）。
2. **800×600 低分辨率、手柄模式与多 Buff 行避让**：本轮实拍固定在 `1280×720`（`UIScale=1.0` 与 `1.25`）及 0 Buff 态；未实测 `800×600`、手柄 `XBoxGamepad` 提示切换、1–3 行 Buff 动态下移以及窄屏中继防御 `DefenceView` 避让。
3. **1.0.0 历史旧 `.tplr` 迁移与位移限制状态**：未构造无 `doctrineVersion` 字段的真实 1.0.0 旧 `.tplr` 文件测试 `LoadData` 迁移；未实测坐骑/钩爪/反重力/石化/冰冻/机甲驾驶态下的 `CanPerformDisplacement()` 及 `Eviscerator`（撕裂者重链锯）蓄力配合黑色圣堂圣誓。
4. **物理按键输入链路**：探针在 `PreUpdatePlayers` 中按 `CurrentProfile.InputModes[Keyboard].KeyStatus` 同步填充 `Main.keyState` 与 `Triggers.Current.KeyStatus` 以驱动 `DoctrinePlayer.ProcessTriggers`，未覆盖系统级 OS 硬件键盘事件或游戏内 Controls 菜单点击“清除/重置默认”时的实际持久化行为。
