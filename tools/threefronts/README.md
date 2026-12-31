# 三线战役 · 复测和导出

本目录对应 [1.2.0 交付记录](../../production/ThreeFronts/RELEASE.md)。[玩家包](../../dist/v1.2.0/TerraFalls-1.2.0-Play.zip)只需安装里面的 `Warhammer40kMod.tmod`。以下说明供在完整项目中复测的开发者使用。源码压缩包保留独立构建所需文件，不包含这些测试工具与历史世界。

## 固定一个版本

所有命令在项目根目录运行。实机测试需要本机的图形桌面和 tModLoader，会打开临时游戏窗口。多进程测试使用本地回环服务器。建议按组依次运行。

```bash
python3 -B tools/check_content.py
python3 -B -m unittest discover -s tools/wrath
python3 -B -m unittest discover -s tools/threefronts
python3 -B tools/build_local.py --portable
```

最后一行给出校验值和路径。用该路径设置 `MOD`。复查已交付的版本时，可以直接使用下列文件。

```bash
MOD="$PWD/dist/v1.2.0/Warhammer40kMod.tmod"
```

每次实机测试都会在 `obj/` 创建独立目录。测试装备、角色、世界、运行标记和探针都只用于各自的隔离副本。记录每行打印的目录，作为导出时对应的输入。不要混用重新编译的二进制，即便版本号一致，构建路径和时间也可能改变文件摘要。

## 运行分组

下表用 `python3 -B tools/目录/run.py --tmod "$MOD"` 加最后一列参数运行。表末的 `shipped` 单独执行。历史升级测试默认读取项目中保留的 1.0.0 通关测试档副本，缺失时用 `--legacy-save` 提供原有测试档。不要拿个人档替代。

| 导出键 | 目录 | 附加参数 | 检查重点 |
| --- | --- | --- | --- |
| wrath | wrathcheck | `--suite all --p2-lang en-US` | 动力甲、喷射、武器、机甲、支援和无探针启动 |
| night | wrathcheck | `--suite single --lang en-US --night --reduced` | 英文夜景、减闪与关闭震屏 |
| front | frontcheck | `--suite all --with-cold --p2-lang en-US` | 双章单人、真实重载、双人和无探针启动 |
| front_en | frontcheck | `--suite single --lang en-US` | 英文回归和重载 |
| duo | frontcheck | `--suite duo --p2-lang en-US` | 第二次独立联机 |
| outdoors | frontcheck | `--suite outdoors` | 新世界自然出生点、发装备、跳过、停止与地形 |
| combat | frontcheck | `--suite combat` | 后期装备，在正常伤害规则下打通 A 和 C |
| sustained | frontcheck | `--suite sustained` | A 章正常相机下按住开火，不重复按键 |
| oath | oathcheck | `--suite all --p2-lang en-US` | 反击、闪避、誓约、奖励、联机与重载 |
| oath_en | oathcheck | `--suite single --lang en-US` | 英文誓约、反制与重载 |
| matrix | oathmatrix | 默认 | 24 支军团达标和拒绝条件、穿甲特长 |
| keys | keycheck | 默认 | 清空和改键、混合设置 |
| legions | doctrinecheck | `--with-night` | 24 项战技昼夜实测、图鉴 |
| mastery | masterycheck | 默认 | 使用完整的 wrathcheck 测试存档，断开、恢复与换服 |
| legacy | legacycheck | 默认 | 1.0.0 通关世界、空白世界和三阶精通 |
| play | rehearsal | `--stress` | 中文登记表、弹道与机甲压力测试 |
| play_en | rehearsal | `--en` | 英文登记表和弹道 |
| shipped | rehearsal | 见下一节 | 从正式发布目录核对英文登记表和第二轮机甲采样 |

`frontcheck` 的三种辅助程度、战斗断言、多人比对和存档隔离详见[章节测试说明](../frontcheck/README.md)。`masterycheck` 会中断自身创建的隔离客户端来验证未保存断线恢复。

## 复核攻略与发布包

`PLAY` 和 `PLAY_EN` 指向两个新世界运行目录。攻略生成器会打印新的临时输出目录。比对其中的两张配方表与项目 `docs/` 中同名文件。表格出现变化时先检查实际配方与本地化。证据导出器会拒绝过期的攻略。

```bash
python3 -B tools/rehearsal/guide.py "$PLAY" "$PLAY_EN"
```

首次打包才执行下面的命令。输入应指向 `tools/build_local.py --portable` 输出的原始文件和快照。打包器对照快照、逐项解压核验并用解压后的源码独立构建。已有发布目录时，复查直接使用已有文件。若只要检查新的候选包，可加 `--out obj/新的目录名`。

```bash
python3 -B tools/threefronts/release.py "$MOD"
```

在正式目录存在后单独运行 `shipped` 组。它依据 `build.txt` 选取发布目录，先与校验清单比对，随后在新世界中运行。

```bash
python3 -B tools/rehearsal/run.py --release --en --stress
```

## 导出证据

把表中 18 个导出键与对应的项目相对路径逐行保存到本地文件 `obj/threefronts-1.2.0-runs.args`。每行采用 `front=obj/frontcheck-随机后缀` 格式。文件中只写目录，不放个人路径和运行标记。保留测试目录到导出完成。下例使用临时输出，可与本次完整的[实测记录](../../production/evidence/v1.2.0/verified.json)比对。

```bash
xargs python3 -B tools/threefronts/evidence.py \
  --tmod dist/v1.2.0/Warhammer40kMod.tmod \
  --out obj/threefronts-review < obj/threefronts-1.2.0-runs.args
```

`ThreeFronts.html` 和 `Legions.html` 均为独立离线文件。两本图鉴嵌入客户端直接捕获的原始 PNG。另有六张便于单独分享的图片、两份游戏登记表和去除本机路径的校验记录。仅在确认需要更新项目交付资料时，将输出换为 `production/evidence/v1.2.0`。导出器不会向创意工坊发布，也不安装模组。
