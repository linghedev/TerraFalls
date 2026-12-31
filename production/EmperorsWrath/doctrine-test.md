# 《泰拉沦陷》1.1.0 · 24 支军团战技单人实机测试报告

测试日期：2026-12-24（UTC `08:11–08:17`）  
测试范围：`legions` 模块全部 24 项军团主动战技、穿甲/脱甲门控、单人试用与持久化隔离、切换角色、典籍 UI 实拍及运行日志审计  
隔离测试工具：[tools/doctrinecheck/run.py](../../tools/doctrinecheck/run.py) + 进程内探针 [DoctrineSuite.cs](../../tools/doctrinecheck/DoctrineCheck/DoctrineSuite.cs)  
总体结论：**未达到无缺陷放行标准（`FAIL`）** — 24 项战技在水平瞄准下均可触发、进入精准冷却并对真实敌人造成伤害，但实机验证发现 **5 项真实功能/持久化缺陷 + 1 项进世界首帧异常日志 + 1 项 UI 重叠问题**，需在合并发布前修复并复测。

---

## 1. 被测源码快照与产物哈希

测试严格基于当前工作树 `Warhammer40kMod/` 的独立隔离快照构建，未修改正式源码、他人脚本或用户安装/真实存档；隔离目录限定在 `obj/doctrinecheck-*`，所有临时探针均需校验 `DOCTRINE_JOB_DIR`（`obj/doctrinecheck-*`）、`DOCTRINE_RUN_DIR`、非符号链接 `Main.SavePath` 及 40 位一次性 `ticket` 后才激活。

- **源码树整体 SHA-256**（剔除 `bin/obj/.tmod` 后按规范路径排序）：  
  `4339a6db4517580b5cf06d065424894e9674d4969ac3182c1acee67aec76b76c`
- **本地化状态说明**：快照拷贝时，工作树 `zh-Hans_Mods.Warhammer40kMod.hjson` 与 `en-US_Mods.Warhammer40kMod.hjson` 已包含 `Doctrines:` 块（`working_tree_hjson_merged: {zh: true, en: true}`），因此两轮实机测试直接使用原快照 HJSON（`snapshot_hjson_keys_merged: {zh: 0, en: 0}`）；若未来在未合并 HJSON 的快照上复测，`run.py` 内置隔离快照自动合并 `production/EmperorsWrath/legions.json` 能力（可用 `--no-merge-hjson` 关闭）。
- **编译结果**：两轮构建 `Warhammer40kMod.tmod` 与 `DoctrineCheck.tmod` 均 **0 errors, 0 warnings**。

### 关键运行目录与产物 SHA-256

| 项目 | 路径 / 版本 | SHA-256 | 字节数 |
| --- | --- | --- | --- |
| 首轮测试目录 | `obj/doctrinecheck-ty1mnfe_` | — | — |
| 首轮 `Warhammer40kMod.tmod` | `obj/doctrinecheck-ty1mnfe_/artifacts/Warhammer40kMod.tmod` | `6adb53de7261b83d450666d45c985edeb7610c1882a9ace76b6e5090462fb3d7` | 5,714,336 |
| 首轮 `DoctrineCheck.tmod` | `obj/doctrinecheck-ty1mnfe_/artifacts/DoctrineCheck.tmod` | `bd6eabc66b402a4ace75d638ac785e889226b46c2958b860f951b116a48a8f0a` | 46,092 |
| 复核轮测试目录（最终数据基准） | `obj/doctrinecheck-abxsygfj` | — | — |
| 复核轮 `Warhammer40kMod.tmod` | `obj/doctrinecheck-abxsygfj/artifacts/Warhammer40kMod.tmod` | `94b58ae7051d486e4bdcc761384a222c2b604de246e14756fb9623b870983ab3` | 5,714,340 |
| 复核轮 `DoctrineCheck.tmod` | `obj/doctrinecheck-abxsygfj/artifacts/DoctrineCheck.tmod` | `357205f83268999774cf443a0b9e521db27dacc7745732f7df736659f2fbb4be` | 47,221 |
| `production/EmperorsWrath/legions.json` | 169 对双语键 | `1cbde1b4efe55e20f7481d9eac65f5803f6b8e48982a3b818e6b19a4fa26587e` | 27,832 |

### 军团核心源码与本地化文件 SHA-256

| 文件 | SHA-256 |
| --- | --- |
| `Warhammer40kMod/Common/Doctrines/LegionData.cs` | `44492eb28d8382809f183e41ff4145d3481feb44a32c67d1d678160cb9c06ed2` |
| `Warhammer40kMod/Common/Doctrines/DoctrinePlayer.cs` | `11161ce146ebe07dd3dd3d1e83b061b413038161587d6400885faf3881d895cb` |
| `Warhammer40kMod/Common/Doctrines/DoctrineUI.cs` | `774bc16dbc13d7509630aeccbf9d381920230c39d4969c6a946f61a4d744921f` |
| `Warhammer40kMod/Common/Doctrines/DoctrineDebug.cs` | `820b8ee78d8a6ffc9c49c0acd1370bb83e97314651c6e897e7d1c4cbc90bc22f` |
| `Warhammer40kMod/Common/Doctrines/DoctrineSystem.cs` | `d0de9f3264b0059c6ce5ffeae426d3e93633eda2a5e5a014b3b55a13164abe9b` |
| `Warhammer40kMod/Common/Doctrines/DoctrineTargetFilter.cs` | `bf9a2be442fbccd1468b5d13c1aee1c816f4f7e42b7808b1bdb86d8cd7c48064` |
| `Warhammer40kMod/Common/Doctrines/DoctrineCombatNpc.cs` | `4272475ed04f4c1fc168705d1549711cd112f6e4f75ef46e5c43f83f92c71719` |
| `Warhammer40kMod/Common/Doctrines/DoctrineNet.cs` | `8742945fe0861f1b5137fd9dcc5a21f38982a611d3c9d7d2052213105b429815` |
| `Warhammer40kMod/Common/Doctrines/DoctrineText.cs` | `27419ee2a2663dfde9010f5297880a7d6494017cc0e100940073c8f98509f9e3` |
| `Warhammer40kMod/Common/Doctrines/DoctrineEmblems.cs` | `fb41c03e6f04cd219af54165d201204d312d8e20d1dcaed534f0dd33da3085c5` |
| `Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs` | `6ef6660a007ea32f4f5bc03dedb136c570dccb33faefea89f3140156556f8d6a` |
| `Warhammer40kMod/Content/Doctrines/DoctrineAuraLayer.cs` | `de45b0c9098244f52c34aee05a6bc189e54ab85519e95785a6fd6862b73c85eb` |
| `Warhammer40kMod/Localization/zh-Hans_Mods.Warhammer40kMod.hjson` | `550fbe5e4db13131609f9403aa998d06b058e67d23f979d30fbefedaeee29d4c` |
| `Warhammer40kMod/Localization/en-US_Mods.Warhammer40kMod.hjson` | `71701cfbf2e71c3b0bb5581993ba75c72c2a46063c21d735df43376eacb01e26` |

---

## 2. 发现的真实问题汇总（按严重度排序）

### [P1-1] 进世界首帧偶发 `KeyNotFoundException: 'Warhammer40kMod/LegionCodex'`
- **影响**：携带持久化冷却或已穿动力甲的角色重新进入世界（尤其在首次/新建配置目录尚未落盘 `input profiles.json` 时），`DrawTacticalHud()` 在首帧绘制阶段直接抛出异常（被 tML 主线程静默捕获并刷出警告日志）。
- **实机证据**：首轮 `obj/doctrinecheck-ty1mnfe_/reload_alpha/client.log` 第 97–100 行：
  ```text
  [16:11:08.579] [Main Thread/WARN] [tML]: 静默捕获异常:
  System.Collections.Generic.KeyNotFoundException: The given key 'Warhammer40kMod/LegionCodex' was not present in the dictionary.
     at Warhammer40kMod.Common.Doctrines.DoctrineSystem.get_CodexKeyLabel() in Warhammer40kMod/Common/Doctrines/DoctrineSystem.cs:line 11
     at Warhammer40kMod.Common.Doctrines.DoctrineUISystem.DrawTacticalHud() in Warhammer40kMod/Common/Doctrines/DoctrineUI.cs:line 224
  ```
- **代码定位**：`DoctrineSystem.cs:10-11` 直接访问 `ArtKey?.GetAssignedKeys()` / `CodexKey?.GetAssignedKeys()`，未防御 `PlayerInput.CurrentProfile.InputModes[...].KeyStatus` 缺少该键时抛出的 `KeyNotFoundException`。
- **修复建议**：将 `ArtKeyLabel` / `CodexKeyLabel` 封装为安全读取辅助函数（检查键存在或捕获 `KeyNotFoundException`），失败时稳定返回 `"G"` / `"K"`。

### [P1-2] 单人试用严重污染未解锁军团的正式精通成长、选定状态与 `.tplr` 存档
实测发现**三条连环污染路径**：
1. **试用战斗向未解锁军团永久写入 `masteryXp` 并落盘 `.tplr`**：
   - **实机证据**：`main_zh` 开启 `LegionDebugApi.UnlockAll(player, true)` 后仅试用未解锁的 `BlackLegion`（命中 10 次、击杀 1 敌），其精通经验从 `0` 增至 `18`；24 军团全扫后保存 `BrotherAlpha` 并在 `reload_alpha` 重新从磁盘载入，全部 **18 支未解锁军团**均携带持久化试用 XP（如 `BlackLegion:36`、`ThousandSons:24`、`IronHands:22`、`Deathwatch:12`、`DeathGuard:12`、`IronWarriors:8` 等，见 `obj/doctrinecheck-abxsygfj/alpha_saved.json` 与 `summary.json`）。
   - **代码定位**：`DoctrineProjectiles.cs:69`、`DoctrineCombatNpc.cs:105`、`DoctrinePlayer.cs:AwardMasteryServer()` 未判断是否处于 `DebugUnlockAll` 试用态，也未校验目标军团是否真正满足正式解锁（`(UnlockedMask & bit) != 0 || IsProgressUnlocked(id)`）。
2. **关闭试用（`DebugUnlockAll=false`）及重登后，角色永久卡在未解锁军团上无法施放**：
   - **实机证据**：`main_zh` 关闭 `UnlockAll` 后，`SelectedLegion` 仍滞留在未解锁的 `BlackLegion`（`IsUnlocked=False`，调用 `TryCastActiveArt` 返回 `False`）；保存 `SelectedLegion=IronHands`（`UnlockedMask=0x0001DC`）后于 `reload_alpha` 从磁盘载入，角色仍卡死在未解锁的 `IronHands`（`IsUnlocked=False, cast=False`）。
   - **代码定位**：`LegionDebugApi.UnlockAll(..., false)` 关闭时未将未解锁的 `SelectedLegion` 回退至合法军团；`DoctrinePlayer.LoadData()` / `OnEnterWorld()` 在单人模式也未做 `IsUnlocked(SelectedLegion)` 回退校验（仅多人 `ServerHandleRestore` 做了回退）。
3. **`/legion set <id>` 与典籍 UI「满阶」按钮直接永久篡改正式存档字段**：
   - **实机证据**：执行 `/legion set DarkAngels`（`DoctrineDebug.cs:171` 传入 `forceUnlock: true`）后，`UnlockedMask` 永久从 `0x0001DC` 变为 `0x0001DD`（永久解锁位被写入）；典籍 UI「满阶」按钮（`DoctrineUI.cs:402`）调用 `SetRank` 直接向 `_masteryXp` 写入 `360` 永久经验。
- **修复建议**：
  - 正式试用态（`DebugUnlockAll` 生效且目标军团未正式解锁）禁止调用 `AwardMasteryServer`；
  - 关闭 `DebugUnlockAll` 及单人 `OnEnterWorld()` / `LoadData()` 时，若 `!IsUnlocked(SelectedLegion)` 自动回退为 `LegionId.Ultramarines`；
  - 区分「纯试用开关」与「永久解锁/满阶作弊」，`/legion set` 默认不写入永久 `UnlockedMask`（或明确区分 `/legion trial` 与 `/legion cheat`）。

### [P1-3] 黑色圣堂「绝不退缩圣誓」追加圣剑剑气与 1.1.0 重制近战武器完全不兼容
- **影响**：黑色圣堂激活圣誓后说明为「后续 3(4) 次攻击追加圣剑剑气」，但配合本模组 1.1.0 主打重制的 **阿斯塔特链锯剑**（左/右键）与 **雷霆战锤** 攻击时，追加剑气 **0 次触发**。
- **实机证据**：复核轮 `main_zh` 24 军团扫测中 23/24 通过，唯一失败项为 `BlackTemplars`；`events.jsonl` 中 `bt_swing_probe`（ticks 26–34）实录玩家挥砍 `阿斯塔特链锯剑` 时：
  `itemAnim` 从 `0` 直接跳变并锁定在 `2`（`itemAnimMax=16`），全程未经过 `15`，导致 `ZealCharges` 保持 `3 -> 3`，未生成任何追加剑气弹幕。
- **代码定位**：
  - `ChainswordSlash.cs:154`、`ChainswordSawProjectile.cs:73`、`ThunderHammerSwing.cs:215` 均使用持握弹幕并调用 `p.SetDummyItemTime(2)`；
  - `DoctrinePlayer.cs:1161` 依赖 `Player.itemAnimation > 0 && Player.itemAnimation == Player.itemAnimationMax - 1` 触发 `ZealCharges`，因此对所有调用 `SetDummyItemTime(2)` 的自定义挥砍武器永久失效。
- **修复建议**：改用 `ModPlayer.Shoot` / `UseItem` 或在 `PostUpdate` 检测攻击上升沿（上一帧 `itemAnimation == 0` 且当前帧 `itemAnimation > 0`，或 `heldProj` 变化）并结合 `_zealCooldown <= 0` 消费 `ZealCharges`。

### [P1-4] 暗鸦守卫（及午夜领主/鲨人战团）地面微向下瞄准时 `FindSafeBlinkPoint` 撞地导致 0 距离瞬步
- **影响**：玩家站立于平地，只要光标瞄准敌人下半身或较矮敌怪（如史莱姆、刀虫、圣甲虫等，任何满足 `aim.Y > Player.Center.Y` 的瞄准），瞬步第 1 步即碰触脚下实心砖并中止，导致 **0 像素位移**；对依赖位移长度决定走廊斩击长度的 **暗鸦守卫** 会直接空大（0 命中、0 伤害）。
- **实机证据**：
  - 首轮扫测（`aim.Y = _origin.Y - 16`，仅比玩家中心 `_origin.Y - 21` 低 5px）中，`RavenGuard` 实际打出 `enemyHits=0, totalDamage=0`；
  - 复核轮专项探针 `blink_ground_aim_probe`（`obj/doctrinecheck-abxsygfj/summary.json`）实测确认：暗鸦守卫朝平地前方 `135px` 敌人微向下瞄准（`aim.Y = Player.Center.Y + 5`）时，瞬步距离仅 **`0.0px`**、`hits=0, dmg=0`；将准星抬高至胸口（`aim.Y = _origin.Y - 24`）后立即恢复正常，打出 `2` 次命中、`350` 必暴伤害与流血。
- **代码定位**：`DoctrinePlayer.cs:FindSafeBlinkPoint()` 从 `Player.Center` 按 `dir * 16f` 步进并以完整玩家碰撞箱做 `Collision.SolidCollision`，玩家站地时 `Player.Bottom.Y` 贴紧地板，任意正 `dir.Y` 在 `i = 1` 即越过地表面触发 `break`。
- **修复建议**：在 `FindSafeBlinkPoint` 步进检测中，若当前点撞地且玩家正在水平/斜下瞄准，尝试小幅上抬（如 1–2 格 step-up）或对贴地段钳制 `Y` 沿地面贴行，避免首步误判撞墙。

### [P2-1] 战斗中脱甲未终止已激活的军团战技姿态、属性增益与自动伺服炮台
- **影响**：穿甲开启持续型战技（如钢铁之手 4.5s、帝国之拳 4.5s、极限战士 5s、黑色圣堂 5s、死亡守卫 5.5s）后立即脱掉动力甲，角色在裸甲状态下依然全程保留战技防御/减伤/增伤增益，且钢铁之手双侧伺服炮台继续自动索敌射击。
- **实机证据**：`main_zh` `armor_removal` 阶段：施放钢铁之手后第 4 帧脱光三件动力甲，`HasPowerArmor=False` 且再次施放被阻断（`recastBlocked=True`），但 32 帧后 `ActiveTicks` 仍有 `234`，裸甲 `statDefense` 依然保留 `+10`（`def=10`），且双侧悬浮炮台在脱甲后继续额外发射 **2 发**光束命中敌人；实拍 [11_unarmored_active_hud.png](../../obj/doctrinecheck-abxsygfj/main_zh/stills/11_unarmored_active_hud.png) 左下角 HUD 已灰显「需动力甲」，而角色头顶双伺服无人机仍在发射蓝色激光命中瘟疫战士。
- **代码定位**：`DoctrinePlayer.PostUpdateEquips()` 与 `PostUpdate()` 在 `ActiveSuit == PowerSuit.None` 时未中止姿态或屏蔽炮台/增益。
- **修复建议**：若设计要求穿齐动力甲维持战技，在 `ActiveSuit == PowerSuit.None` 时清理 `ActiveTicks`、炮台与瞬时姿态（保留 `CooldownTicks` 防止脱甲刷冷却）。

### [P2-2] 典籍 UI 与左下角冷却 HUD 实拍表现（聊天栏遮挡 + 高缩放边缘重叠）
- **正面验证**（已核查全部 12 张 1280×720 实拍静帧）：
  - 中英文典籍面板（[03_codex_starter_6of24_zh.png](../../obj/doctrinecheck-abxsygfj/main_zh/stills/03_codex_starter_6of24_zh.png)、[04_codex_locked_preview_zh.png](../../obj/doctrinecheck-abxsygfj/main_zh/stills/04_codex_locked_preview_zh.png)、[05_codex_trial_24of24_zh.png](../../obj/doctrinecheck-abxsygfj/main_zh/stills/05_codex_trial_24of24_zh.png)、[12_codex_en.png](../../obj/doctrinecheck-abxsygfj/codex_en/stills/12_codex_en.png)）整体哥特暗金排版工整，24 枚像素纹章辨识度高，中英文 169 个新增键无缺键/无原始键泄漏；英文长军团名（`Emperor's C…`、`Thousand S…`、`Black Templ…`）通过省略号安全截断，无越界。
  - 正常 1.0× 缩放下，左下角冷却 HUD 与上方 `armor` 模块的「喷射燃料 100%」条垂直衔接干净无互压（[01_hud_ready_astartes.png](../../obj/doctrinecheck-abxsygfj/main_zh/stills/01_hud_ready_astartes.png)）。
  - 1.25× `UIScale` 下典籍面板主框自动缩放适配，面板内部卡片与详情栏无溢出（[06_codex_uiscale125_zh.png](../../obj/doctrinecheck-abxsygfj/main_zh/stills/06_codex_uiscale125_zh.png)）。
- **视觉重叠问题**：
  1. 左下角战技冷却 HUD 固定绘制在 `x=18, y=screenH - h - 16`，与 Terraria 原版左下角聊天消息区直接重叠，战技提示/切换提示弹出时会完全遮挡 HUD 名称与冷却条（见 `01`/`02`/`03`/`11`）。
  2. 打开典籍 UI 时左下角冷却 HUD 未隐藏，在 `1280×720` + `UIScale=1.25` 下（[06_codex_uiscale125_zh.png](../../obj/doctrinecheck-abxsygfj/main_zh/stills/06_codex_uiscale125_zh.png)）典籍左边缘压住冷却 HUD 右侧，且原版聊天文本覆盖典籍底栏按键提示与「全解锁」按钮。
- **修复建议**：`DrawTacticalHud()` 在 `Open == true` 时隐藏，并将冷却 HUD 移出左下角聊天消息区（例如移至左上热键栏下方、屏幕底部居中偏右或小地图下方）。

---

## 3. 核心场景验收结果明细

| 验证项 | 会话 | 结果 | 实测观测证据 |
| --- | --- | --- | --- |
| 按键注册无冲突（不抢 `O`/`V`/`Space`） | `main_zh`, `codex_en` | PASS | `LegionArt` / `LegionCodex` 已注册，`conflicts=[]` |
| 双语本地化完整性（24 军团×4 字段 + 4 弹幕） | `main_zh`, `codex_en` | PASS | `zh-Hans` `missingOrInvalid=0`；`en-US` `missingOrInvalid=0` |
| 新角色初始基线 | `main_zh` | PASS | 默认 `Ultramarines`，`UnlockedMask=0x0001DC`（6/24），`cd=0`，全 24 项 `XP=0` |
| 未穿甲 / 缺件 / 侦察甲拦截 | `main_zh` | PASS | 3 种状态均 `HasPowerArmor=False`, `cast=False`, `cd=0` |
| 穿齐阿斯塔特动力甲默认战技（极限战士） | `main_zh` | PASS | `cast=True`, `cd=540`（9.0s）递减至 `504`, `active=300`, 冷却重放被阻断, 增益 `+14%` 全伤 / `+10%` 暴击, 3 发弹幕命中 2 次共 `117` 伤（实拍 `01`/`02`） |
| 终结者甲增幅对比 | `main_zh` | PASS | `IsTerminator=True`, 冷却缩至精确 `497`（`-8%`）, 伤害增至 `131`（vs 阿斯塔特 `117`） |
| 城镇 NPC / 小动物与靶场隔离 | `main_zh` | PASS | 灰骑士范围技命中敌人，紧贴的向导与兔子 `0` 伤；`ProvingGround.Range.Trial=1` 时施放被阻断 |
| 脱甲阻断新施放 vs 中断生效姿态 | `main_zh` | **部分异常（见 P2-1）** | 脱甲后新施放被阻断，但钢铁之手持续姿态与伺服炮台未中断（实拍 `11`） |
| 单人试用是否污染正式解锁与成长 | `main_zh`, `reload_alpha` | **异常（见 P1-2）** | `UnlockAll` 不改 `UnlockedMask`，但向 18 支未解锁军团永久写入精通 XP 并落盘，且关闭/重登后角色滞留未解锁军团；`/legion set` 直接改写 `UnlockedMask` |
| 切换角色隔离（`BrotherAlpha` → `BrotherBeta`） | `switch_beta` | PASS | `BrotherBeta` 进入同世界后保持干净初始态（`Ultramarines`, `0x0001DC`, `totalXp=0`, `cd=0`, `DebugUnlockAll=False`），默认战技正常命中（`hits=2, dmg=108`） |
| 存档重登冷却持久化与调试开关复位 | `reload_alpha` | PASS（含 P1-1/P1-2 发现） | `DebugUnlockAll` 重登归 `False`，冷却 `300 -> 293` 持久化未清零；但首轮捕获首帧 `KeyNotFoundException` 且滞留未解锁军团 + 保留 18 支未解锁军团试用 XP |

---

## 4. 全 24 支军团战技实弹扫测记录（复核轮 `obj/doctrinecheck-abxsygfj`）

测试条件：阿斯塔特动力甲、单人试用解锁、1 阶精通、水平胸口瞄准（`aim.Y = _origin.Y - 24`）、真实非雕像非靶场 `PlagueMarine` 目标。

| # | 军团 | 战技 | 施放 | 冷却（实测/预期 → 等待后） | 冷却重放拦截 | 弹幕数 | 命中/总伤 | 减益/标记与特色机制观测 | 结论 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | 暗黑天使 | 死翼等离子湮灭 | OK | 660/660 → 606 | 拦截 | 7 | 2 / 215 | 等离子热量 `60.0 -> 0.0` | PASS |
| 1 | 白色伤疤 | 雷霆疾风突骑 | OK | 540/540 → 496 | 拦截 | 3 | 2 / 135 | 施加「带电」 | PASS |
| 2 | 太空野狼 | 芬里斯霜狼猎杀 | OK | 540/540 → 496 | 拦截 | 3 | 8 / 550 | 施加「冻伤」 | PASS |
| 3 | 帝国之拳 | 铁拳金城壁垒 | OK | 720/720 → 676 | 拦截 | 2 | 1 / 44 | 成功拦截敌方弹幕（`shieldCounter=1`），实拍 `07` | PASS |
| 4 | 圣血天使 | 红渴圣翼俯冲 | OK | 600/600 → 538 | 拦截 | 1 | 1 / 136 | 施加「链锯撕裂」，实拍 `08` | PASS |
| 5 | 钢铁之手 | 美杜莎铁躯超载 | OK | 720/720 → 668 | 拦截 | 7 | 6 / 193 | 双侧伺服炮台自动索敌连射 | PASS |
| 6 | 极限战士 | 马库拉格战术齐射 | OK | 540/540 → 496 | 拦截 | 3 | 2 / 125 | 圣典姿态增益实测通过，实拍 `02` | PASS |
| 7 | 火蜥蜴 | 夜曲熔火封路 | OK | 660/660 → 616 | 拦截 | 5 | 2 / 84 | 施加「狱火」「涂油」 | PASS |
| 8 | 暗鸦守卫 | 影步闪击 | OK | 510/510 → 466 | 拦截 | 2 | 2 / 350 | 水平瞄准必暴+流血；**但微向下瞄准 0 距离空大（见 P1-4）** | PASS（带 P1-4） |
| 9 | 帝皇之子 | 完美音爆华彩 | OK | 570/570 → 526 | 拦截 | 3 | 3 / 178 | 施加「困惑」「灵液」 | PASS |
| 10 | 钢铁勇士 | 铁血攻城弹幕 | OK | 720/720 → 654 | 拦截 | 12 | 4 / 292 | 6 发迫击炮+6 次爆炸，施加「灵液」 | PASS |
| 11 | 午夜领主 | 诺斯特拉莫恐惧伏击 | OK | 600/600 → 556 | 拦截 | 2 | 2 / 168 | 施加 `Terror(257)` +「困惑」 | PASS |
| 12 | 吞世者 | 屠夫之钉狂怒连斩 | OK | 570/570 → 526 | 拦截 | 3 | 3 / 238 | 3 段旋风斩，施加「链锯撕裂」 | PASS |
| 13 | 死亡守卫 | 疫病瘴雾阵线 | OK | 690/690 → 646 | 拦截 | 3 | 6 / 213 | 3 片毒云持续跳伤 | PASS |
| 14 | 千子 | 千子万变幻刃阵 | OK | 600/600 → 532 | 拦截 | 6 | 12 / 575 | 6 幻刃成环蓄势追踪，施加「暗影焰」，实拍 `09` | PASS |
| 15 | 荷鲁斯之子 | 矛头斩首突击 | OK | 630/630 → 586 | 拦截 | 1 | 1 / 221 | 贯穿矛头楔触发高血增伤 | PASS |
| 16 | 怀言者 | 黑暗使徒焚咒阵 | OK | 690/690 → 646 | 拦截 | 1 | 3 / 152 | 施加 `Litany(261)` +「暗影焰」「诅咒地狱」并击杀弱敌 | PASS |
| 17 | 阿尔法军团 | 九头蛇镜像诡计 | OK | 600/600 → 528 | 拦截 | 4 | 2 / 91 | 2 全息干员协同发射消音狙击光束 | PASS |
| 18 | 黑色圣堂 | 绝不退缩圣誓 | OK | 600/600 → 552 | 拦截 | 1 | 1 / 110 | 初始横扫命中，**但链锯剑挥砍不触发 `ZealCharges 3->3`（见 P1-3）** | **FAIL（P1-3）** |
| 19 | 灰骑士 | 泰坦净化圣焰 | OK | 660/660 → 616 | 拦截 | 5 | 1 / 116 | 净化「中毒」「暗影焰」成功，施加「冻伤」「狱火」 | PASS |
| 20 | 死亡守望 | 异形猎手特化弹药 | OK | 540/540 → 496 | 拦截 | 6 | 6 / 386 | 施加「灵液」「狱火」「带电」与爆炸溅射 | PASS |
| 21 | 黑色军团 | 掠夺者混沌裂天斩 | OK | 720/720 → 660 | 拦截 | 7 | 9 / 751 | 裂隙+5 爪刃+坍缩引爆，施加「灵液」「暗影焰」，实拍 `10` | PASS |
| 22 | 鲜血鸦 | 灵能先知预判 | OK | 600/600 → 556 | 拦截 | 2 | 2 / 161 | 施加 `Prescience(320)` + 垂直圣遗光柱 | PASS |
| 23 | 鲨人战团 | 虚空暗鲨突袭 | OK | 570/570 → 526 | 拦截 | 1 | 1 / 430 | 残血必暴斩杀（`critSeen=True`）+「链锯撕裂」 | PASS |

---

## 5. 日志与实拍证据索引

- **日志审计**：
  - 复核轮全部 8 份日志（2 份编译、1 份世界生成、1 份建角、4 份客户端）均为 **0 ERROR / 0 FATAL**，仅有 tML 例行的资产阻塞 `WARN`（11–37ms）与 macOS FNA 深度格式良性 `WARN`；
  - 首轮 `obj/doctrinecheck-ty1mnfe_/reload_alpha/client.log` 捕获了上述 **P1-1** `KeyNotFoundException: 'Warhammer40kMod/LegionCodex'` 异常堆栈（已归档保留）。
- **进程内 PNG 实拍静帧**（位于 `obj/doctrinecheck-abxsygfj/`）：
  - `main_zh/stills/01_hud_ready_astartes.png` — 穿齐动力甲后左下角就绪 HUD 与燃料条
  - `main_zh/stills/02_ultramarines_cast_active.png` — 极限战士默认战技齐射与生效态 HUD
  - `main_zh/stills/03_codex_starter_6of24_zh.png` — 中文典籍初始 6/24 解锁态
  - `main_zh/stills/04_codex_locked_preview_zh.png` — 中文典籍未解锁军团（黑色军团）详情预览
  - `main_zh/stills/05_codex_trial_24of24_zh.png` — 中文典籍开启单人全解锁试用（24/24）
  - `main_zh/stills/06_codex_uiscale125_zh.png` — `UIScale=1.25` 下中文典籍缩放与 HUD/聊天栏边缘关系
  - `main_zh/stills/07_art_imperialfists_bastion.png` — 帝国之拳金城壁垒护盾与震波
  - `main_zh/stills/08_art_bloodangels_dive.png` — 圣血天使金红圣翼腾空俯冲
  - `main_zh/stills/09_art_thousandsons_blades.png` — 千子 6 柄悬浮灵能弯刀星阵
  - `main_zh/stills/10_art_blacklegion_rift.png` — 黑色军团黑金裂隙与 5 道汇聚魔爪刃
  - `main_zh/stills/11_unarmored_active_hud.png` — 战斗中脱甲后 HUD 显示「需动力甲」但铁手炮台仍继续开火实证
  - `codex_en/stills/12_codex_en.png` — 英文典籍 6/24 界面实拍

---

## 6. 发布复查可重跑命令

在项目根目录执行以下单条命令即可在全新 `obj/doctrinecheck-*` 目录中完成隔离快照拷贝、源码哈希记录、必要时 HJSON 快照合并、独立打包、新建世界/双角色、全部 4 个单人实机验证会话（含 24 军团扫测、试用污染检查、脱甲/切角/重登、中英文典籍实拍与全日志审计）：

```bash
python3 -B tools/doctrinecheck/run.py
```

如需对指定源码目录复测，可追加 `--source <path/to/Warhammer40kMod>`；详细机器可读汇总见该次运行的 `obj/doctrinecheck-*/summary.json` 与 `obj/doctrinecheck-*/main_zh/sweep24.json`。
