# 《泰拉沦陷》1.1.0 · 帝皇之怒 B 实机测试交接（QA）

- **负责人角色**：B 实机测试负责人（隔离工具与实机回归）
- **当前阶段**：隔离测试工具与基线验证已完成，待 `armor / arsenal / engines / legions` 合并为集成版后执行 1.1.0 全量实机验收。
- **独占资产**：
  - 测试套件与独立探针源码：[tools/wrathcheck/run.py](../../tools/wrathcheck/run.py)、[tools/wrathcheck/WrathCheck/](../../tools/wrathcheck/WrathCheck/)
  - 基线全量实测产出（含可复用独立存档）：[obj/wrathcheck-hec51z4s/summary.json](../../obj/wrathcheck-hec51z4s/summary.json)
  - 基线源码隔离构建冷启动验证：[obj/wrathcheck-1k25n9c4/summary.json](../../obj/wrathcheck-1k25n9c4/summary.json)

---

## 1. 安全与隔离边界

- 所有临时编译、世界、角色、配置、日志、验收静帧均严格限定在 `obj/wrathcheck-*`，拒绝外部存档路径。
- **不安装到用户日常 `Mods`**，不读写用户真实角色/世界存档，不修改 `Warhammer40kMod/` 源码、`tools/rehearsal/` 旧测试或其他人文件。
- **纯静帧验收，禁止录制视频/音频**：客户端配置强制 `VolumeSound=0`、`VolumeAmbient=0`、`VolumeMusic=0`、`1280×720` 窗口化、`CloudSavingDefault=false`；静帧通过 `GraphicsDevice.GetBackBufferData` 导出 PNG。
- **不控制桌面**：不使用系统级键鼠模拟或窗口抢焦点；通过独立探针 `WrathCheck`（强制校验 `obj/wrathcheck-*` 路径与 40 位一次性 `WRATH_KEY` 票据）在游戏内驱动 `ModPlayer.SetControls()` 与 `Main.mouseX/Y`。
- **进程清理隔离**：仅管理本脚本自己启动的子进程，终止前通过 `ps -p <pid> -o command=` 二次核对 `-tmlsavedirectory <exact_save>`。

---

## 2. 可复跑命令

所有命令均在项目根目录执行：

```bash
# 1) 对已打包 .tmod 跑全套（独立世界/角色生成 + 无探针冷启动 + 单人中文 B 回归 + 本机双人回归）
python3 -B tools/wrathcheck/run.py \
  --tmod dist/v1.0.0/Warhammer40kMod.tmod \
  --suite all --lang zh-Hans --p2-lang zh-Hans

# 2) 集成版就绪后：直接从当前源码隔离编译并跑全套（复用已生成的独立存档以省去建图时间）
python3 -B tools/wrathcheck/run.py \
  --source Warhammer40kMod \
  --suite all --lang zh-Hans --p2-lang zh-Hans \
  --fixture obj/wrathcheck-hec51z4s/fixture

# 3) 仅跑纯冷启动（不加载任何测试探针）或双语联机（P1 中文 / P2 英文）
python3 -B tools/wrathcheck/run.py --source Warhammer40kMod --suite cold --fixture obj/wrathcheck-hec51z4s/fixture
python3 -B tools/wrathcheck/run.py --source Warhammer40kMod --suite duo --lang zh-Hans --p2-lang en-US --fixture obj/wrathcheck-hec51z4s/fixture
```

支持参数：
- `--tmod <path>` 或 `--source <dir>`（二选一；不传时默认 `--source Warhammer40kMod`）
- `--suite all|fixture|cold|single|duo`
- `--lang zh-Hans|en-US`（单人与 P1 语言，默认 `zh-Hans`）
- `--p2-lang zh-Hans|en-US`（双人 P2 语言，默认 `zh-Hans`）
- `--fixture obj/wrathcheck-*/fixture`（复用已有独立世界 `WrathField.wld/.twld` 与独立角色 `Vanguard`/`VanguardB`）

---

## 3. 1.0.0 基线工具验证结果

### 3.1 独立打包与冷启动验证

| 验证轮次 | 目标来源 | 目标 SHA-256 | 结论 | 关键指标 |
| --- | --- | --- | --- | --- |
| 全量套件（[summary.json](../../obj/wrathcheck-hec51z4s/summary.json)） | `dist/v1.0.0/Warhammer40kMod.tmod` | `2891744b...188cf995` | **PASS** | `cold` + `single` (18/18, 3 deferred) + `duo` (Host 4/4, P1 5/5, P2 4/4)，全日志 0 ERROR |
| 源码隔离构建（[summary.json](../../obj/wrathcheck-1k25n9c4/summary.json)） | `obj/emperor-baseline/Warhammer40kMod` | `50aa4d66...ec5c95` | **PASS** | `Warhammer40kMod` 0 错误 0 警告，`WrathCheck` 0 错误 0 警告，`cold` 稳态 10.07s，0 ERROR |

### 3.2 单人 B 模块实机验证明细（`obj/wrathcheck-hec51z4s/single`）

- **注册表与中文界面**：`zh-Hans` 生效，60 件物品（60/60 含中文）、26 种 NPC（26/26 含中文）、5 个 Buff、2 个坐骑、49 条有效配方、0 未解析 `Mods.` 键；《泰拉战地手册》与 `40K 调试` 面板开关正常，完整基线注册表已导出至 [catalog.json](../../obj/wrathcheck-hec51z4s/single/catalog.json)。
- **穿甲与背包**：
  - 侦察兵三件套：防御 16、`ammoCost80=True`、中文套装描述正常。
  - 阿斯塔特三件套：`Suit=Astartes`、防御 38、免摔伤、`JumpJets` 启用；空中二段跳成功触发喷射背包（`jumpJetsActive=True`，升空高度 `+172.4 px`）。
  - 终结者三件套：`Suit=Terminator`、防御 62、生命上限 460、免疫击退；实测非 PvP 受击触发 `IronHalo` 格挡（生命 460→460 无损，进入冷却且 `ShieldReady=False`）。
  - `backpack_dive`：基线 1.0.0 尚无背包俯冲 API，已标记 `deferred_baseline`，待 `armor` 合入后自动转为强校验。
- **链锯剑 / 爆弹枪 / 雷霆战锤 / 等离子回归**：
  - 链锯剑：左键挥砍命中并施加 `ChainsawBleed`，右键持续锯切生成 `ChainswordSawProjectile` 并造成 9 次连续命中。
  - 爆弹枪：消耗 4 发 `.75 爆弹`，发射 4 发 `BoltProjectile` 并触发 `MassDetonation`，命中 4 次。
  - 雷霆战锤：生成 2 道 `SeismicWave` 并命中 2 次；`arsenal_hammer_alt` 标记 `deferred_baseline`（待 `arsenal` 合入后自动检测 `AltFunctionUse` 右键蓄力/重制招式）。
  - 等离子枪防回归：左键热量精准增至 `14`。
- **机甲**：
  - 无畏机甲：空降着陆入舱（`Driving=True`），机炮 `CannonShell` 10/10 命中，震地 `SupportPulse/SeismicWave` 命中；选中药水左键开炮未误喝药，`QuickHeal` 正常回血并进冷却；离舱后 `Refit=1481`。
  - 帝国骑士：空降着陆入舱，主炮 `CannonShell` 命中，右键 6 联导弹（2 轮共 12 枚 `SupportRocket`）18 次命中；离舱后 `Refit=2081`。
- **火力支援**：
  - 补给空投信标：生成 `Inbound`，冷却 `RadioDelay=2528`，实测掉落 `SupplyCrate`。
  - 雷翼空袭信标：生成 `Inbound`，8 枚 `SupportRocket` 轰炸命中 13 次，`RadioDelay=1898`。
  - 轨道打击指示仪：首次标记 `MarkTime>0`（冷却未扣），二次确认 `MarkTime==0`、`Inbound=1`、光柱命中 4 次、`RadioDelay=3385`。
- **战技探针与场地隔离**：
  - `legions_tactics`：基线仅注册 `Eject` / `DebugPanel` 两个快捷键、8 种 `PacketKind`，标记 `deferred_baseline`，待 `legions` 合入后执行按键不冲突（不抢 `O`/`V`/跳跃）与技能实测。
  - 场地清理未误删场外对照 NPC（`controlNpcAlive=True`）。

### 3.3 本机双人联机验证明细（`obj/wrathcheck-hec51z4s/duo`，回环端口 `127.0.0.1:54256`）

- **专用服务端 Host（[server.log](../../obj/wrathcheck-hec51z4s/duo/Host/server.log)）**：4/4 通过，0 ERROR，0 WARN。实测双客户端接入、共享靶标累计受击 `13,206` 伤害（`75000 → 61794`）、同时观测到 P1 无畏机甲 + P2 帝国骑士驾驶及离舱 `Refit` 同步、观测到 `Inbound` 与 `RadioDelay` 同步，且无服务端调用客户端绘制崩溃。
- **P1（Vanguard，中文，[client.log](../../obj/wrathcheck-hec51z4s/duo/P1/client.log)）**：5/5 通过，0 ERROR。中文界面生效、多人模式禁止打开调试面板（`debugBlocked=True`）、阿斯塔特喷射背包生效、武器命中 19 次、驾驶无畏同时观测到 P2 帝国骑士并同步离舱整备、两段式轨道打击生效。
- **P2（VanguardB，中文，[client.log](../../obj/wrathcheck-hec51z4s/duo/P2/client.log)）**：4/4 通过，0 ERROR。中文界面生效、多人调试面板禁用、雷霆战锤命中 9 次、驾驶帝国骑士同时观测到 P1 无畏并同步离舱整备、雷翼空袭发射 16 枚同步弹幕。

### 3.4 客户端与服务端日志审计

- 所有运行日志（建图服务端、角色生成客户端、冷启动客户端、单人客户端、双人 Host/P1/P2）均 **0 `/ERROR]`、0 `/FATAL]`、0 未捕获异常**。
- 客户端保留 2 类已知非阻塞提示：
  1. macOS FNA 启动深度格式提示（`D32S8`，已归类为 `benign_warnings=1`）。
  2. tML 加载期 `AssetRequestMode.ImmediateLoad` 约 10–32ms 的常规 `[WARN]`（来自 1.0.0 基线模组与探针加载，非错误）。

### 3.5 基线静态验收图索引（共 20 张 PNG，无音视频）

- 单人 14 张（目录 `obj/wrathcheck-hec51z4s/single/stills/`）：
  - `01_ui_manual_zh.png`、`02_ui_debug_zh.png`（中文战地手册与调试面板）
  - `03_armor_astartes.png`、`04_jumppack_boost.png`、`05_armor_terminator.png`（穿甲与喷射背包）
  - `06_arsenal_chainsword.png`、`07_arsenal_bolter.png`、`08_arsenal_hammer.png`（链锯剑锯切、爆弹、雷霆战锤）
  - `09_walker_dreadnought.png`、`10_walker_knight.png`（无畏机甲、帝国骑士及中文 HUD）
  - `11_support_supply.png`、`12_support_airstrike.png`、`13_support_orbital_mark.png`、`14_support_orbital_strike.png`（补给空投、雷翼空袭、轨道标记与光柱打击）
- 双人 6 张（目录 `obj/wrathcheck-hec51z4s/duo/{P1,P2}/stills/`）：
  - `duo_p1_armor_pack.png`、`duo_p1_arsenal.png`、`duo_p1_walkers.png`、`duo_p1_support.png`
  - `duo_p2_walkers.png`、`duo_p2_support.png`

---

## 4. 下一轮（1.1.0 集成版）实机验收清单

待整合者合入 `armor / arsenal / engines / legions` 的源码、`PacketKind 80..83` 路由及合并后的双语 Localization 文件后，本测试套件将按以下清单执行正式回归并补充新模块断言：

1. **前置静态与构建检查**：
   - 运行 `python3 -B tools/check_content.py`（核对合并后的中英键、占位符、2×2 像素网格与音频）。
   - 用 `python3 -B tools/wrathcheck/run.py --source Warhammer40kMod --suite all --fixture obj/wrathcheck-hec51z4s/fixture` 验证隔离构建 0 错误、无探针冷启动通过，并对比 `catalog.json` 与 1.0.0 基线确认全部旧物品/NPC/世界 ID 与存档兼容性保留。
2. **穿甲与背包俯冲（`armor`）**：
   - 将 `backpack_dive` 从 `deferred_baseline` 升级为强校验：按 `armor.md` 实际操作触发空中俯冲、落地冲击波与伤害，验证 `BattleEffects` 减闪/震屏选项生效，验证双人同步（如启用 `PacketKind 80`）与死亡/切世界重置。
3. **重制武器（`arsenal`）**：
   - 按 `arsenal.md` 验证链锯剑、爆弹枪、雷霆战锤的新增连招/蓄力/震地状态（含 `arsenal_hammer_alt`），核查不重复计算伤害、专用服务端无绘制调用、多人伤害与特效同步（如启用 `PacketKind 81`）。
4. **机甲与火力支援（`engines`）**：
   - 按 `engines.md` 验证两台机甲、重火力与轨道打击的新分级表现与玩法，验证双人同时驾驶与支援无串号/残留危险弹幕，校验 `PacketKind 82`（如启用）。
5. **军团技能与战技（`legions`）**：
   - 按 `legions.md` 补全 `legions_tactics` 实机触发测试：核对注册按键不与 `O`、`V`、跳跃冲突，尊重聊天/UI/CC/坐骑屏蔽，校验冷却/Buff/特效/中文 HUD 及多人同步（如启用 `PacketKind 83`）。
6. **双语与终验**：
   - 追加 `--lang zh-Hans --p2-lang en-US` 混合语言双人实测，审核全部新增中文界面静帧及客户端/服务端日志 0 错误后给出 1.1.0 放行结论。
