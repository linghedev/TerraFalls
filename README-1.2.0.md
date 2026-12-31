# 泰拉沦陷 · Terra Falls 1.2.0

**三线战役**　巨眼转向钟楼时，看它的光柱落在哪里。把下一束光引向幻镜，就能把整片弹幕清空，给全队争取 2.5 秒的反击时间。想玩机甲，可以从另一条防线开始。守住两侧炮台，等虫巢暴君破土，再呼叫骑士。

[玩家包（含中英说明）](dist/v1.2.0/TerraFalls-1.2.0-Play.zip) · [单独下载模组](dist/v1.2.0/Warhammer40kMod.tmod) · [源码与素材](dist/v1.2.0/TerraFalls-1.2.0-Source.zip) · [SHA-256](dist/v1.2.0/SHA256SUMS)

[三线战役实机图集](production/evidence/v1.2.0/ThreeFronts.html) · [三章攻略与 24 项誓约](docs/ThreeFronts-zh.md) · [English guide](docs/ThreeFronts-en.md) · [开荒指南](docs/Play.md) · [配方与掉落](docs/Crafting-zh-Hans.md) · [动力甲操作](docs/EmperorsWrath-zh.md)

## 安装与升级

1. 在 tModLoader 的「管理模组」打开本地模组文件夹。保存并退出游戏，停止开发用的热更新监听，备份旧模组、角色和世界。
2. 把玩家包中的 `Warhammer40kMod.tmod` 放进刚才打开的 `Mods` 文件夹。只保留需要的版本，联机时服务器和所有客户端使用同一份文件。
3. 启动 tModLoader，启用 **Warhammer 40K - Terra Falls (泰拉沦陷)** 并重新加载。建议先用存档副本验证升级。回退时请一并还原升级前的角色和世界。

## 先玩哪条线

进入世界，输入 **`/wh40k fronts`** 查看「三章」。下表使用默认键位，改键后以游戏中显示的按键为准。

| 章节 | 正式入口 | 战术与收获 |
| --- | --- | --- |
| A · 亚空间降临 | 在开阔地表右键使用万变之眼 | 看钟楼倒塌，击退混沌军团。把光柱引向幻镜，等红线锁定后闪开。破镜后魔君受到的伤害提升 75%。全队共享一把守望棱镜。 |
| B · 帝皇之怒 | 穿齐阿斯塔特或终结者动力甲，按 **K** 选军团 | **G** 施放军团战技，**X** 精确格挡后接近战反击，方向键配合 **Z** 八向闪避。完成任一誓约后可锻造誓约战刃。 |
| C · 虫巢降临 | 在开阔地表右键使用虫巢獠牙 | 留意地下预警，靠近受损炮台维修。从巨兽破土开始，按 **V** 借调骑士，再按一次离机。每人每场一次。全队共享一把孢囊迫击炮。 |

**单人快速体验**　用测试角色按字母 **O** 打开调试面板。输入 `/wh40k b` 领取真实装备。空护甲栏的新角色会直接穿上整套动力甲。到开阔地表输入 `/wh40k a` 或 `/wh40k c` 开始演练，序幕中重复相同指令可以跳过开场。`/wh40k stop` 结束演练。正式挑战前请退出试用，关闭无敌、飞行和锁时。

**战绩与存档**　A、C 的胜利保存在世界中。两件召唤物的左键仍可挑战原有首领。场景坍塌和侵蚀只在战斗中显示，结束后消退。24 支军团的誓约、解锁与精通随角色保存。联机建议使用不同角色名。

## 这一版的范围

保留三条防线、六名首领和九项原有战绩。A、C 为其中两名首领增加战场、登场演出和反制机制。B 的 24 支军团各有主动战技、三阶精通、誓约和特长。当前共 63 件物品、16 件武器、3 套护甲和 50 条配方。独立军团据点、可探索的大型城市、四神终局和百件武器仍在后续规划中。

[完整设计差距表](production/ThreeFronts/FULL-MOD-GAPS.zh-CN.md) · [实测记录与限制](production/ThreeFronts/RELEASE.md) · [机器可读结果](production/evidence/v1.2.0/verified.json) · [24 军团战技与誓约图鉴](production/evidence/v1.2.0/Legions.html)

## 本地开发与验证

[复测与打包](tools/threefronts/README.md)列出了完整的测试分组、双语配方复核和两本图鉴的导出方式。

本项目的隔离测试脚本使用 macOS 上的 Steam、tModLoader 和本地 .NET 环境，在 `obj/` 创建独立副本。游戏测试会启动窗口。建议一次运行一组。下表中的 `$MOD` 可在项目根目录设置为 `MOD="$PWD/dist/v1.2.0/Warhammer40kMod.tmod"`。

| 用途 | 命令 |
| --- | --- |
| 检查双语文本、像素网格、帧表和音频格式 | `python3 -B tools/check_content.py` |
| 检查打包和手册约束 | `python3 -B -m unittest discover -s tools/threefronts` |
| 在隔离目录编译，输出路径与校验值 | `python3 -B tools/build_local.py --portable` |
| 自然地表领取装备、跳过序幕和停止演练 | `python3 -B tools/frontcheck/run.py --tmod "$MOD" --suite outdoors` |
| A、C 实战检查，预设装备，保留正常受伤和武器伤害 | `python3 -B tools/frontcheck/run.py --tmod "$MOD" --suite combat` |
| A 章持续开火检查，使用跟随角色的镜头 | `python3 -B tools/frontcheck/run.py --tmod "$MOD" --suite sustained` |
| A、C 单人、保存重载、本机双人和模组独立启动 | `python3 -B tools/frontcheck/run.py --tmod "$MOD" --suite all --with-cold --p2-lang en-US` |
| B 格挡、闪避、誓约、战利品、保存重载及双人同步 | `python3 -B tools/oathcheck/run.py --tmod "$MOD" --suite all --p2-lang en-US` |
| 24 支军团的誓约判定和特长隔离 | `python3 -B tools/oathmatrix/run.py --tmod "$MOD"` |
| 穿甲、喷射、重武器、机甲及支援 | `python3 -B tools/wrathcheck/run.py --tmod "$MOD" --suite all --p2-lang en-US` |
| 昼夜 24 项战技、瞬步落点、试用隔离 | `python3 -B tools/doctrinecheck/run.py --tmod "$MOD" --with-night` |
| 默认、清空、改键与恢复按键 | `python3 -B tools/keycheck/run.py --tmod "$MOD"` |
| 旧通关档副本升级、换世界、三阶精通 | `python3 -B tools/legacycheck/run.py --tmod "$MOD"` |
| 联机精通、断线重连和重启服务器，先运行上面的 wrathcheck 生成测试存档 | `python3 -B tools/masterycheck/run.py --tmod "$MOD"` |
| 新世界流程与持续作战 | `python3 -B tools/rehearsal/run.py --release --stress` |

[1.1.0 说明](README-1.1.0.md) · [1.0.0 说明](README-1.0.0.md) · [早期版本](README-0.1.3.md) · [创意简报](production/ThreeFronts/BRIEF.md)
