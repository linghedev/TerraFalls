# 《泰拉沦陷》2.0.x 隔离验收

使用已安装 tModLoader 的 macOS 桌面。在项目根目录执行命令。图形测试会启动独立窗口，联机组会同时启动一个本机专用服务器和两个客户端。请留出可用的图形会话。测试写入 `obj/`，不要把探针装到自己的存档目录。只对测试副本使用这些工具。

## 先取得待测文件和测试角色

```bash
python3 -B tools/check_content.py
python3 -B tools/build_local.py --portable
```

将输出末行的模组绝对路径设为 `MOD`。同一轮各项测试使用同一个二进制文件。若已有本项目生成的 `obj/wrathcheck-*/fixture` 或 `obj/frontcheck-*/fixture`，可直接设为 `FIXTURE`。需要一份新夹具时，先用下面的命令，取输出中独立目录的 `fixture` 子目录。

```bash
python3 -B tools/frontcheck/run.py --tmod "$MOD" --suite fixture --fresh-fixture
```

已有角色夹具中必须有 Vanguard 和 VanguardB 两套人物文件，以及 WrathField 的世界文件。不要传日常目录。所有参与方都从副本启动。模组本身没有启动测试的命令。AtlasCheck 与 FrontCheck 放在源码树外，只给隔离环境加载。

## 分组运行

```bash
python3 -B tools/ascension/matrix.py "$MOD" --source "$FIXTURE" --cases AtlasEN CompactZH World Reload Orders Practice
```

不传 `--cases` 时执行 37 组基础验收。另有 9 组跨版本回归与 2 组正常承伤对照可按下文追加。每个用例都重新启动 tModLoader。首行是本轮的 `obj/atlas-matrix-*/`。其中 `jobs.json` 指向各独立工作目录，记录是否成功、模组与探针的 SHA-256、耗时和夹具校验结果。单组失败不会跳过其余独立用例。若 World 失败，依赖其存档的 Reload 会明确记为失败。

| 分组 | 核对内容 |
| --- | --- |
| AtlasEN、CompactZH、CompactEN | 中英文星图、目录卡片、世界地图、紧凑布局、关天空与减闪。实际分辨率由窗口和引擎决定，读 `events.jsonl` 的 still 记录。 |
| World、Medium、Large | 启动真实专用服生成三个尺寸的世界，客户端验证五座地标及 34 个据点、可落脚位置、联络人及返程。World 还导出配方和图鉴。 |
| Reload | 读取 World 实际退出保存后的角色和世界，核对收集记录、试炼和目标。 |
| Retrofit、EarlyWorld | 载入指定旧版生成的地图与旧测试夹具，检查未默认施工、逐座补建、阻止重复以及据点可用性。 |
| Upgrade、Revisit | 在上一版的独立世界副本里布置红线，补建、保存、退出、重开，比较线路、所有宝箱内容、五座地标和 34 个落点。 |
| Orders、Practice | 完成机械神教第一份委托。检查调试辅助进入后撤销能否绕过结算，验证面板互斥。 |
| Sites、Envoys、Trials | 地标探索、34 位联络人的任务、试炼阶段、奖励与重试。 |
| Arms、Veterans、Growth | 新装备与旧武器、弹药、召唤指令、强化、仪式、泰坦装配及驾驶。 |
| Events、Convoy、Collision | 异象、机械战线、疏散、街垒、三段补给线、孢囊塔与碰撞判定。 |
| Champions、Divine、Loadout | 强化战、巢心、四神域的阶段、清理与战利品。另用同一套终局首通前可取得的远程武器打四场，记录真实弹丸命中、反制、阶段和用时。 |
| HudAim | 在游戏的军团和强化界面层送入测试点击，验证战斗外响应、星图防误触、战斗内穿透、显式打开与撤退后恢复。另在工厂备好材料，用同一个坐标测试投入、整备两种按钮。战中不应扣料，退出后点击应按配方消耗。 |
| Clash | 在黄铜熔炉内放置可反弹的真实震波。比较静止持剑、普通开枪、近战挥击与主动反制，并验证一发返回震波只结算一次伤害。 |
| FrameDefault、FrameReduced、Wide | 两次不回读截图的四神域运行，以及大窗口英文运行。帧间隔见 `frame-times.json`。 |
| atlasduo、domainduo、reliefduo | 地标联机、神域中途加入、发起者离场后接手及清场。分别核对服务端和中英客户端的原始记录与 `summary.json`，再重算跨端结论。三组依次含 21、54、26 项跨端比对，连同三端本地断言，共 43、72、43 项。 |
| all、combat、outdoors、sustained | 沿用 FrontCheck 的旧章冷启动、单人、重载、双人、配装、野外和连续战斗验证。这里的 all 是旧章基础组。 |

补充组 `--cases Survival SurvivalWide` 让同一支测试角色以正常承伤和死亡规则依次挑战四神域，单独保留逐战受到的伤害、药水、最低血量及死亡记录。它使用独立角色和场地，预设前置进度、满初始生命、武器、战甲、饰品与消耗品。测试调用游戏的快捷增益和快捷治疗，允许战间休整。战中位置仍由程序控制，横纵向步长有上限，不能由此推断普通玩家可以做出相同走位。此组没有每次更新自动回满或免死保护。游戏没有内置这套驾驶逻辑。

窗口对照在同一份模组和探针上运行，默认请求 1280 × 720，宽窗口请求 1920 × 1080。实际尺寸以 `capture_sizes` 为准。探针在原版资源栏绘制前后观察鼠标占用，记录 `delayUseItem` 由关到开的时间与最近一次资源栏取得鼠标的时刻。`item_waits` 记录等待，`retry_ticks` 记录持续未开火后重新按键的时刻，二者含义不同。没有用探针修改资源栏的鼠标判定。

Loadout、Survival 与 SurvivalWide 在首领死亡演出分支之前记录折光星盘的首轮齐射。`relay_discharge` 必须同时满足首轮、三塔全满、齐射仍在进行、湮灭倒计时为零。即使剩余弹体在同次更新造成致命伤，仍需观测到这些条件才能通过。

要复测早期版本的战役、军团、誓约、键位和通关存档，另用 `--cases legacy keys matrix oath oath_en wrath night legions mastery`。这组采用 `obj/wrathcheck-*/fixture` 角色夹具。legacy 还需要保留在项目测试目录的 1.0.0 通关测试世界。与桌面游戏目录无关。

Collision 在专用测试副本隔离第三站孢囊塔，使用测试弹体和反射调用内部判定函数，用于检验自定义碰撞、视线、所有者、冷却与辅助中断。正常三段护送由 Convoy 另行验证。

## 单独复测与复用

```bash
python3 -B tools/ascension/world.py "$MOD" --size 1 --seed Blackbell-171
python3 -B tools/ascension/run.py Build "$MOD"
python3 -B tools/ascension/run.py World "$MOD" --source "$FIXTURE" --field "$FIELD" --probe "$PROBE"
python3 -B tools/ascension/run.py Loadout "$MOD" --source "$FIXTURE" --field "$FIELD" --probe "$PROBE" --timeout 3400
```

`FIELD` 取生成的 `atlasfield-*/save`，`PROBE` 取 Build 输出中的 `AtlasCheck.tmod`。matrix 可重复传入 `--field "$FIELD"` 复用不同尺寸。它会校验世界生成时的模组摘要。旧世界默认用 `dist/v1.2.0/Warhammer40kMod.tmod` 重新生成。可用 `--legacy` 与 `--old-field` 指定相符的旧版和旧场地。探针源码或接口更改后需重新编译探针。

## 如何解读

- 验收在本机实际 tModLoader 和专用服务器运行。用例会布置角色、位置、敌人和前置条件。部分机制测试用控制伤害走阶段，单人 AtlasCheck 抑制自然刷怪，除 Survival 外还回补生命与魔力。Loadout 用武器和战场反制造成首领伤害，仍有移动和续航辅助。用时按游戏每秒 60 更新折算。
- 帧统计来自更新和绘制的墙钟间隔。读取静帧、启动和操作系统调度都可能造成长帧。查看各分组的 `steadyState` 与未裁剪数据，不能据此推断其他机器的帧率。不要把 50 毫秒裁剪后的分位数当成原始结果。
- 机器报告不代替自然开荒、不同平台、广域网和其他模组共存测试。发布目录仅保留通过检查的二进制、玩家包、源码包和摘要。探针、个人存档、路径信息和原始运行日志不会随包分发。

## 合并测试证据

所有批次必须使用同一份待发模组。把首行输出的目录按实际执行顺序传入。可在运行时使用 `--draft` 查看部分结果。正式报告只接受已结束、夹具未改变的批次。某组失败后，需要使用同一二进制重新完整跑过该组。修改模组则必须开启新一轮验收。测试探针改动会记录在相应组的哈希中。

```bash
python3 -B tools/ascension/report.py "$MOD" "$BATCH_1" "$BATCH_2" --draft
python3 -B tools/ascension/report.py "$MOD" "$BATCH_1" "$BATCH_2"
python3 -B tools/ascension/gallery.py "$MOD" "$BATCH_1" "$BATCH_2"
python3 -B tools/ascension/gallery.py "$MOD" "$BATCH_1" "$BATCH_2" --check
```

依据 `jobs.json`、游戏内断言、独立日志、文件摘要和重读存档校验生成 `production/evidence/v2.0.0/verified.json`。分组数和断言数只统计通过的最终结果。单人 Loadout 若检测到前台窗口打开了典籍、星图、地图或背包，会记录并合上面板，以免挡住武器输入。键位和界面用例不做此处理。

当同一份模组通过 World、Envoys、Trials、Arms 和 Veterans 后，报告的 `linked_loadouts` 会把星图登记、据点任务、三阶段试炼、首胜奖励、战甲实装和武器操作逐项比对。`weapons` 的 `hits` 数组依次记录左键与右键测试期间的命中次数。位移、指挥等动作可以不造成直接伤害。各组使用独立测试存档，这部分比对不会增加游戏内断言计数。

静帧页内嵌相同运行中的原始 PNG，可单独离线打开。旧章节还会核对单人运行的事件和截图清单。附加运行兼容组 `wrath` 后，静帧页会加入喷射俯冲和轨道打击。旁边的 verified.json 提供完整校验记录。生成前会校验游戏记录中的帧名、尺寸、每个 PNG 数据块与 SHA-256，页面清单保留场景和游戏更新计数。静帧页和探针都不进入分发包。

## 导出手册和发布

```bash
python3 -B tools/ascension/library.py "$ZH_JOB" "$EN_JOB"
python3 -B tools/ascension/library.py "$ZH_JOB" "$EN_JOB" --check
python3 -B -m unittest discover -s tools/ascension
python3 -B tools/ascension/release.py "$MOD"
(cd dist/v2.0.1 && shasum -a 256 -c SHA256SUMS)
```

`ZH_JOB`、`EN_JOB` 分别取同一模组文件通过 World 和 AtlasEN 测试后的独立目录。中英文表格与离线检索页 Fieldbook.html 取自游戏实际注册项。掉落说明取自 `release_assets/loot-*.md`。打包时会核对源码快照、条目、调试路径和解压后的重建结果。

配方检查覆盖 259 条配方对应的 251 种产物。它将帝国铸造台也计入材料依赖，允许同一产物的多条配方互为替代，并核对世界矿物、暗影鳞片的替代组和两件章节专属武器。检查假定原版材料、掉落物与解锁条件已满足，用于发现循环依赖。掉率、实际获取难度和首通耗时需在游戏里另外验证。
