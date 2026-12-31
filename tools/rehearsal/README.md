# 开发、隔离打包与实弹复测

当前版本请使用 [1.2.0 玩家包](../../dist/v1.2.0/TerraFalls-1.2.0-Play.zip) 或 [Warhammer40kMod.tmod](../../dist/v1.2.0/Warhammer40kMod.tmod)。本目录是测试工程，发行包独立运行。新版本的验证命令见[项目说明](../../README.md#本地开发与验证)。

## 环境

本次使用 macOS、Terraria 1.4.4.9、tModLoader 2026.10.3.1 与 .NET 8。命令均从项目根目录运行。打包脚本需要 Python 3.9 或更新版本和本地 tModLoader。非默认 Steam 库可将 `TML_DIR` 指向包含 `tModLoader.dll` 的目录。实弹测试需要图形桌面，运行时会出现另一个游戏窗口。

| 命令 | 用途 |
| --- | --- |
| `python3 -B tools/build_local.py` | 将源码拷贝到全新的项目内临时目录，用 tML 自带编译器生成普通发行包。输出路径、大小和摘要写入该轮的 result.json |
| `python3 -B tools/check_content.py` | 核对中英键名、参数占位、图集尺寸、透明像素及音频格式。需要 Pillow，只读文件 |
| `dotnet build Warhammer40kMod/Warhammer40kMod.csproj -p:BuildMod=false` | 用 .NET 8 SDK 检查开发工程。会产生 bin、obj，不安装。使用此命令前停止同工程的旧监听 |
| `python3 -B tools/rehearsal/run.py` | 从当前源码打包，创建临时世界，单人中文客户端跑手册、六轮弹道与清理测试 |
| `python3 -B tools/rehearsal/run.py --release --en --stress` | 用本地 dist 里和 build.txt 同版本、摘要一致的包做英文长测。去掉 `--en` 切回中文，去掉 `--stress` 可略过机甲压测 |

脚本每次使用独立的 `obj/rehearsal-*` 目录，拒绝传入外部存档路径。新建世界前只启用内容 Mod，临时服务器仅监听回环地址，建好世界便保存退出。随后在同一轮的临时目录编译 FieldTest，客户端加载它，在生成的世界里设置测试场地、装备和靶标。不要把 FieldTest 放入日常 Mods。测试入口会核对运行目录、一次性标记和临时存档位置。

## 如何看结果

- `run.json` 包含本次两个包的 SHA-256 和模式。`build-*.log`、`standalone.log` 和 `client.log` 用于区分编译、开服和进世界问题。
- `catalog.json` 由已加载的游戏导出。含生效配方、实际替代材料组、NPC 掉落、箱子内容与本地化名称。1.2.0 的检查要求 63 件物品、26 个 NPC、6 位首领和 50 条有效配方。1.1.0 的目录保留 60 件物品和 49 条配方。
- `events.jsonl` 记录手册开关、每轮站位、开火、弹体、伤害、目标、热量及清理结果。直线对照、三次双目标、粉红惧妖与普通左键合计六轮。检查双目标没有多算母弹伤害、左键仍为 14 热量、右键为 34，复位保留原持枪对象、背包、场外怪物和荧光棒。
- `--stress` 附加驾驶、主炮、导弹、选中药水时开炮、快速治疗、冷却、离舱和清场检查。静音窗口 1280×720，空场采样 300 次更新，战斗采样 1,800 次更新。计时覆盖实体更新到世界更新结束，画面间隔取两次绘制回调之差。截图在采样区间外。三个连续窗口各约 10 秒。
- `result.json` 必须为 `passed=true` 且进程正常退出才算通过。保留每轮独立记录。长测使用调试装备和无敌，只评估功能与帧耗。常规成长另见[战役验证报告](../../production/STATUS.md)。

## 1.1.0 归档流程

以下历史命令仅适用于 1.1.0 版本的源码与产物。当前版本的打包入口为 `tools/threefronts/release.py`，证据导出入口为 `tools/threefronts/evidence.py`。

在项目根目录取同一个候选包，用每项命令打印的独立目录做后续输入。发行前可用 `python3 -B tools/build_local.py --portable` 返回的文件替换下列 `MOD`。发布目录由 `python3 -B tools/wrath/release.py "$MOD"` 生成，压测的 `--release` 直接读取发布目录。

建议依次运行各套件。每套测试都有独立的角色和世界位置，但同一安装下的 tModLoader 仍可能在启动时归档同一份 `client.log.old`。并发启动碰到日志归档错误时，单独重跑对应套件并核对新日志。联机套件内部会自行安排玩家进出。

战技套件在初始进度、同一角色与同一阶位下记录极限战士主弹、两枚侧弹生成时的基础伤害，逐发校验两套护甲的倍率，并分别检查实际命中。命中结算有随机浮动与暴击，单次总伤害仅用于记录。

```bash
MOD=dist/v1.1.0/Warhammer40kMod.tmod
python3 -B tools/wrathcheck/run.py --tmod "$MOD" --suite all --lang zh-Hans --p2-lang en-US
python3 -B tools/wrathcheck/run.py --tmod "$MOD" --suite single --lang en-US --night --reduced
python3 -B tools/doctrinecheck/run.py --tmod "$MOD" --with-night
python3 -B tools/keycheck/run.py --tmod "$MOD"
python3 -B tools/masterycheck/run.py --tmod "$MOD" --fixture "$COMBAT/fixture"
python3 -B tools/legacycheck/run.py --tmod "$MOD"
python3 -B tools/rehearsal/run.py --release
python3 -B tools/rehearsal/run.py --release --en --stress
```

将第一轮的目录设为 `COMBAT` 后再执行需要它的命令。若第一轮用了已有的 `--fixture`，联机精通测试也要指向同一份原始测试数据。旧档测试默认从本项目 `obj/campaign/expeditions/archiverc/save` 复制 1.0.0 通关角色与世界。测试工具及存档均保留在工作区，交付给玩家和开发者的 ZIP 不含存档。

按上述八次输出依次设置 `COMBAT`、`NIGHT`、`ARTS`、`KEYS`、`MASTERY`、`LEGACY`、`CHINESE`、`STRESS` 为各自创建的目录，最后交叉检查二进制摘要、旧版注册表与实测结果。相同版本号但不同构建的结果不能拼用。图鉴直接内嵌对应战斗的 PNG。

```bash
python3 -B tools/wrath/verify_tests.py --combat "$COMBAT" --night "$NIGHT" \
  --doctrines "$ARTS" --keys "$KEYS" --mastery "$MASTERY" --legacy "$LEGACY" \
  --chinese "$CHINESE" --stress "$STRESS"
python3 -B tools/wrath/field_guide.py "$ARTS" --out "$ARTS/Legions.html"
```

## 重建合成表

对中、英文各跑一轮后，把两个输出目录传给以下脚本。也可用随项目归档的两份注册表复查。

```bash
python3 -B tools/rehearsal/guide.py \
  production/evidence/v1.1.0/catalog-zh-Hans.json \
  production/evidence/v1.1.0/catalog-en-US.json
```

脚本在新的 `obj/handbook-*` 写入两本 Markdown 手册，比较两种语言的实际数值。可达性检查假定原版原料可通过正常游戏取得，初始只允许三类自然敌人的掉落。随后按配方、三场防守、空投和六种召唤递推，检查每种物品是否有来源。守城奖励等脚本事件由 `guide.py` 显式列出，改动后需要同步复核。它不能推断采集时长或玩家实际能打过哪一场。

## 本地开发启动

在 macOS 项目根目录执行 `./hot-reload.sh`，或运行原来的 T3 Code「40K 热更新」。这个入口会调用 `./build.sh` 生成调试包并写入本地 Mods，再运行 dotnet watch。若要保留日常安装，优先选用上面的隔离打包命令。首次从 0.1.3 切到 1.0.0 请停止旧监听后重启。日常游玩可用已校验的本地发行包覆盖开发包。

监听期间可修改已有 C# 方法体。单人客户端收到更新后显示 `[40K] Hot Reload`。再次做靶场测试，确认实际命中结果。若终端报告需要重启、改了注册内容、素材、翻译或项目结构，保存退出并重新构建。此套复测工具不录制视频。
