# 《泰拉沦陷》1.1.0 · 帝皇之怒桥接集成与本地化合入交接（`bridge`）

本交接记录《泰拉沦陷》1.1.0（帝皇之怒 / Emperor’s Wrath）后续桥接集成任务，聚焦两项核心工作：
1. **军团调试入口实装与文案清理**：对接 `Common/Doctrines/DoctrineDebug.cs` 既有的 `LegionDebugApi`，接通 `O` 面板「帝怒 / Wrath」页全部预留军团按钮及 `/wh40k legion`、`/wh40k wrath legion` 命令，清除失效占位、开发代号与“待接入”提示，并核对全部模块的真实按键与可用条件。
2. **全模块双语本地化正式合入**：使用 `tools/wrath/merge_localization.py --in-place` 合并 `production/EmperorsWrath/*.json`（含 `access`、`armor`、`arsenal`、`engines`、`hud`、`legions` 共 6 份模块文本），完成术语/标签/换行/幂等性核验、内容检查与隔离编译。

本次工作严格限定在授权范围内：仅编辑 `access` 模块源码、`production/EmperorsWrath/access.json` 与两份正式 Localization HJSON（经由合并工具），未修改任何其他模块源码、HUD 或 `FieldOrders.cs`，未安装或启动游戏，未启动额外代理。

---

## 1. 涉及文件清单

| 文件 | 变更说明 |
| --- | --- |
| `Warhammer40kMod/Common/Commands/WrathAccess.cs` | 接通 `LegionDebugApi`，实现单人非持久化的军团典籍打开、军团循环/指定切换、开启/结束军团试用（含退出自动复原 `PreSaveAndQuit`）、全冷却重置与完整指引输出；清除 `WrathLegionPending` / `WrathLegionNotice` 占位与开发代号文案。 |
| `Warhammer40kMod/Common/Commands/WarhammerCommand.cs` | 更新 `Usage` 包含 `legion`；修正 `/wh40k wrath legion ...`（子参数起始位 2）与 `/wh40k legion ...`（子参数起始位 1）参数切分。 |
| `Warhammer40kMod/Common/UI/DebugControls.cs` | 替换「帝怒 / Wrath」页的禁用占位按钮，接入 3 枚实装军团控制按钮（共 14 枚 7×2 网格，与底栏零重叠）；移除“B 版”与“待接入”文案。 |
| `Warhammer40kMod/Common/UI/DebugPanel.cs` | 在打开 `O` 面板（`Toggle` / `OpenWrath`）时调用 `LegionDebugApi.CloseUi()`，与军团典籍界面互斥防重叠。 |
| `production/EmperorsWrath/access.json` | 移除 2 个失效占位键（`WrathLegionPending`、`WrathLegionNotice`），新增 14 个实装军团与指引键，修正其余 8 条文案（共 31 键，全部不含开发代号或待接入字样）。 |
| `Warhammer40kMod/Localization/zh-Hans_Mods.Warhammer40kMod.hjson` | 由 `tools/wrath/merge_localization.py --in-place` 正式合入全 6 模块文本（总计 698 对键）。 |
| `Warhammer40kMod/Localization/en-US_Mods.Warhammer40kMod.hjson` | 由 `tools/wrath/merge_localization.py --in-place` 正式合入全 6 模块文本（总计 698 对键）。 |
| `production/EmperorsWrath/bridge.md` | 本交接文档。 |

未改动 `Warhammer40kMod/Common/UI/FieldButtons.cs`（既有 2×2 暗金哥特粗像素绘制与双向防截断居中文字无需变更）。

---

## 2. 军团调试入口接线与安全边界

### 2.1 `O` 面板「帝怒 / Wrath」页实装按钮（7×2 完整布局）
- 顶部暗金通栏：**「帝皇之怒 · 安全领取体验装备包」**（`WrathAccess.IssueLoadout`，不覆盖已穿护甲与非空背包格、空位不足原子拒绝不丢地上）。
- 第 1 行：`查看操作说明` | `重置支援/战技冷却`（同时重置机甲整备、支援频道、等离子热量与 `LegionDebugApi.ResetCooldown`）。
- 第 2 行（军团接入）：
  - **`军团典籍 [K]`**（动态读取 `DoctrineSystem.CodexKeyLabel`）：调用 `LegionDebugApi.OpenUi()` 打开 24 支军团典籍选择界面（自动关闭 `O` 面板避免重叠）。
  - **`切换：<当前军团>`**（实时显示 `DoctrineText.LegionName(SelectedLegion)`）：调用 `WrathAccess.CycleLegion` 在当前可用军团间顺次切换（正常模式下在已解锁军团间切换；试用模式下遍历全部 24 支军团）。
- 第 3 行（军团试用 + 演练靶）：
  - **`开启军团试用` / `结束军团试用`**（高亮状态绑定 `LegionDebugApi.GetSnapshot(P).DebugUnlockAll`）：
    - 开启时记录当前正常已解锁军团 `_preTrialLegion`，调用 `LegionDebugApi.UnlockAll(player, true)` + `LegionDebugApi.ResetCooldown(player)`，临时开放全部 24 支军团供单人试玩。
    - 结束时调用 `LegionDebugApi.UnlockAll(player, false)`；若当前选中军团未在正常进度解锁，则自动切回 `_preTrialLegion`（若仍不可用则回退至初始军团 `Ultramarines`）。
  - **`四神战帮`**（演练刷怪）。
- 第 4–7 行：完整保留既有 `无畏机甲`、`帝国骑士`、`空投补给箱`、`雷翼空袭`、`轨道打击标记/确认`、`离开机甲`、`回满生命`、`清除测试怪`。

### 2.2 聊天命令入口（仅单人存活角色）
`/wh40k legion ...` 与 `/wh40k wrath legion ...` 路由等价：
- `ui` / `codex`（或缺省）：打开军团典籍界面。
- `next` / `cycle`：切换至下一支当前可用军团。
- `set <编号/英文Key/中文名>`（或直接传军团名/编号）：切换至指定军团；若尚未解锁且未开启试用，则提示先开启单人临时试用，**绝不写入永久解锁**。
- `trial` / `on` / `unlock`：开启单人军团临时试用（支持 `trial off/end/stop` 关闭）。
- `end` / `off` / `stop` / `restore`：结束单人军团试用并复原军团选择。
- `cd` / `reset` / `cool`：重置军团战技冷却。
- `cast`：重置冷却并按真实施放条件试放当前军团战技（受穿甲、机甲、靶场校验约束）。
- `status`：查看当前军团、战技、可用数量、试用状态、剩余冷却与实际快捷键。

### 2.3 不影响正常战绩 & 多人防作弊核查
- **不改战绩与永久进度**：
  - `WrathAccess` 全程调用 `LegionDebugApi.SetLegion(player, id, forceUnlock: false)`，**从不传 `forceUnlock: true`**，绝不篡改持久化字段 `DoctrinePlayer.UnlockedMask`。
  - 不调用 `LegionDebugApi.SetRank`（避免写入持久化 `_masteryXp`），不触碰 `Crusade.World.Defended` / `Defeated` / `DuskArmed` 或 `BattleOptions`。
  - `DebugUnlockAll` 为纯内存瞬态开关（`DoctrinePlayer.SaveData` 不落盘、`OnEnterWorld` / `PlayerDisconnect` 自动清零）；且 `WrathAccessSystem.PreSaveAndQuit()` 会在保存退回主菜单前静默结束试用并复原未解锁的试用军团选择，防止把试用军团残留到存档里。
- **多人零作弊路径**：
  - `WarhammerCommand`、`DebugPanelSystem`、`DebugPanel.RunSolo`、`WrathAccess.CanUse` 以及 `LegionDebugApi.UnlockAll` / `ResetCooldown` 均强制校验 `Main.netMode == NetmodeID.SinglePlayer` 与本地存活非幽灵状态。
  - 多人客户端与专用服务器下，`/wh40k wrath`、`/wh40k ui`、`/wh40k legion` 与 `O` 面板全部禁用并返回单人限制提示，无任何联机发包作弊口。

---

## 3. 全模块真实按键与可用条件核对

经直接核查各模块源码（`DebugPanel.cs`、`WalkerPilot.cs`、`DoctrineSystem.cs`、`DoctrinePlayer.cs`、`PowerArmor.cs` 与各交接文档），全模组注册键位与真实操作条件如下（零键位冲突）：

| 模块 | 真实按键 | 核心操作与可用条件 |
| --- | --- | --- |
| `access` | **`O`**（`DebugPanel`） | 仅单人存活非幽灵且无聊天/菜单/全屏地图输入时打开；与军团典籍和战地手册互斥。 |
| `armor` | 无新增键（复用 **跳跃 + 方向键**） | 穿齐阿斯塔特三件套：空中再跳二段喷射、双击左/右方向冲刺（可配合上/下斜推）、离地空中按住下+跳俯冲落地冲击。终结者三件套：15s 铁光环格挡、重装冲撞与重压震地。坐骑/UFO 调试飞行/驾驶机甲/受控/深水/输入时自动锁定。 |
| `arsenal` | 无新增键（仅 **左右键**） | 链锯剑左键三连斩、右键蓄热锯切，红温增益且蓄热后接左键触发过载撕裂终结斩；爆弹枪左键连射、右键 3 连点射（末发克拉肯高穿甲强爆弹）；雷霆战锤左键轻点快砸/按住蓄力震地与连锁电弧、右键脉冲跃击重砸（坐骑上为原地满蓄力震击，2.5s 冷却）。 |
| `engines` | **`V`**（`Eject`，可改键）或坐骑键 | 无畏（35s/整备 25s，地面或空中右键震地）与骑士（45s/整备 35s，右键六联锁敌齐射）需在开阔地表、未骑乘坐骑时部署；按 `V` 或坐骑键离舱。空投/雷翼空袭/轨道打击（8s 内二次确认并撤出 `±76px` 红线）共用支援冷却。 |
| `legions` | **`G`**（`LegionArt`）、**`K`**（`LegionCodex`） | 需穿齐完整阿斯塔特动力甲或终结者三件套（终结者 +22% 威能 / -8% 冷却）；驾驶机甲时禁放步兵战技，靶场演练（`ProvingGround.Range.Trial != 0`）期间屏蔽施放，城镇 NPC 与靶场目标免疫误伤；初始可用 6 支军团，其余 18 支按战役/首领进度解锁或单人临时试用。 |
| `hud` | 无新增键 | 自动展示动力甲机动/铁光环、链锯转速与撕裂终结提示、战锤跃击冷却与等离子过热倒计时；机甲驾驶、面板开启及满能空闲时自动让出画面，不拦截鼠标。 |

以上真实键位与条件已同步写入 `WrathAccess.PrintUsageGuide`（动态读取 `WalkerPilot.ExitBinding`、`DoctrineSystem.ArtKeyLabel`、`DoctrineSystem.CodexKeyLabel`）及 `access.json`。

---

## 4. 本地化正式合入与检查结果

### 4.1 合并明细（`production/EmperorsWrath/*.json` → 双语 HJSON）
- `access.json`：31 键（原 19 键去掉 2 处失效占位、更新 8 处文案、新增 14 处军团实装与指引键）
- `armor.json`：14 键
- `arsenal.json`：8 键
- `engines.json`：10 键
- `hud.json`：14 键
- `legions.json`：169 键
- **合计模块键数**：246 键（其中既有键更新 17 处，新增 229 处），合并后两份正式 HJSON 均为 **698 对中英完全匹配键**（原 469 + 新增 229）。

### 4.2 术语、标签、换行与幂等验证
- **术语与标签**：复核 698 对中英键值，中文玩家文案零开发代号（无“B 版/B 章/Q33”）、零“待接入/尚未接入”占位、无未解析 `Mods.Warhammer40kMod.` 键名、无空 `DisplayName`、无 `\r` 或首尾多余空行；所有 `{0}`、`{0:0.0}` 等插值占位符中英 100% 一致；多行说明均规范输出为 HJSON `'''` 块，含方括号或前导空格的单行值均规范加引号。
- **幂等性验证**：连续执行两次 `python3 -B tools/wrath/merge_localization.py --in-place`：
  - 第 1 次：`PASS [IN-PLACE] modules=['access.json', 'armor.json', 'arsenal.json', 'engines.json', 'hud.json', 'legions.json'] (246 keys) | zh: +229 ~17 =0 | en: +229 ~17 =0 | total=698 matched keys | idempotent=True`
  - 第 2 次：`PASS [IN-PLACE] modules=['access.json', 'armor.json', 'arsenal.json', 'engines.json', 'hud.json', 'legions.json'] (246 keys) | zh: +0 ~0 =246 | en: +0 ~0 =246 | total=698 matched keys | idempotent=True`
- **合并工具回归测试**：`python3 -B tools/wrath/test_merge_localization.py` → `Ran 4 tests ... OK`。

---

## 5. 内容检查与隔离编译状态

1. **内容检查（`python3 -B tools/check_content.py`）**：**PASS**
   - `PASS  698 matched English and Chinese keys, 60 item names, 26 NPC names.`
   - `PASS  132 binary-alpha PNGs on the 2px grid. 231 frames on 28 vertical sheets.`
   - `PASS  35 PCM effects and 4 Vorbis tracks.`
2. **隔离编译（`python3 -B tools/build_local.py`）**：**PASS**
   - `Compilation finished with 0 errors and 0 warnings`
   - 成功隔离打包 `Warhammer40kMod.tmod`（SHA-256: `1fb682c8d8819e4d9733824a099e2965b2697271c5a2094a9d9668a326ae76ab`），未安装至用户目录，未启动游戏。

---

## 6. 给后续测试与发布阶段的验证建议

1. **单人实机抽检**：
   - 在隔离存档按 `O` 切到「帝怒」页，核对 14 枚按钮（含 `军团典籍 [K]`、`切换：<当前军团>`、`开启/结束军团试用`）在中英文与 720p/1080p 不同 `UIScale` 下无截断、无遮挡，与按 `K` 打开军团典籍互斥不重叠。
   - 依次执行「开启军团试用 → 切换至未解锁军团（如黑色军团）→ 按 `G` 试放战技 → 点击结束军团试用」，核对自动切回原已解锁军团且 `UnlockedMask`、精通经验、世界战绩未改变；再测试试用中直接保存退出重进，确认 `PreSaveAndQuit` 已自动复原。
   - 核对 `/wh40k wrath`、`/wh40k wrath guide`、`/wh40k wrath legion status`、`/wh40k legion next`、`/wh40k legion trial`、`/wh40k legion end` 均符合预期。
2. **多人安全抽检**：
   - 联机客户端下按 `O` 及输入 `/wh40k wrath`、`/wh40k ui`、`/wh40k legion trial`，确认全部被拒绝且不影响联机同步。
