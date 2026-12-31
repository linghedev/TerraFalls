# 泰拉沦陷 · Terra Falls

**1.1.0 帝皇之怒**　穿齐动力甲，在地面冲刺或从空中俯冲。把链锯剑锯到高温，接终结斩。切换军团战技、部署机甲，在三条防线呼叫空中与轨道支援。

[玩家包（含中英说明）](dist/v1.1.0/TerraFalls-1.1.0-Play.zip) · [单独下载模组](dist/v1.1.0/Warhammer40kMod.tmod) · [源码与素材](dist/v1.1.0/TerraFalls-1.1.0-Source.zip) · [SHA-256](dist/v1.1.0/SHA256SUMS)

[24 支军团实机图鉴](production/evidence/v1.1.0/Legions.html) · [帝皇之怒操作手册](docs/EmperorsWrath-zh.md) · [战役指南](docs/Play.md) · [配方与掉落](docs/Crafting-zh-Hans.md) · [English guide](docs/EmperorsWrath-en.md) · [实测记录与限制](production/EmperorsWrath/RELEASE.md)

## 安装与升级

1. 在 tModLoader 的「管理模组」里打开本地模组文件夹。保存并退出游戏，停止开发用的热更新监听，备份旧模组、角色和世界。
2. 解压玩家包，把其中的 `Warhammer40kMod.tmod` 放入刚才打开的 `Mods` 文件夹。已有同名文件时只保留需要的版本。联机时所有人和服务器都使用同一个包。
3. 启动 tModLoader，启用 **Warhammer 40K - Terra Falls (泰拉沦陷)** 并重新加载。旧角色可以继续玩，建议先在存档副本里验证。要退回旧版时，同时恢复升级前备份的角色和世界。

## 先玩哪一段

**单人快速试玩**　用独立测试角色进入一个地表开阔的世界。按字母 **O** 选「帝怒」，或在聊天框输入 `/wh40k wrath`。体验包会发放真实装备，已有装备不会被替换。检查头、胸、腿三个护甲栏是否穿齐阿斯塔特套装。

| 想试的玩法 | 操作 |
| --- | --- |
| 喷射机动 | 双击左或右冲刺。跳起后松开跳跃键，按住下再跳一次俯冲。 |
| 近身连招 | 链锯剑右键贴身锯切，热量到 60 后松开右键接左键。雷霆战锤左键蓄力、右键跃击。 |
| 爆弹枪 | 左键连射，右键三连点射。第三颗克拉肯穿甲弹需要足够的弹药。 |
| 军团战技 | 按 **K** 选军团并启用，关掉典籍后瞄准按 **G**。初始可选 6 支，正常战役可逐步解锁 24 支。 |
| 临时试用 | 单人输入 `/wh40k legion trial`，或在典籍点「试用全部」。试用期间暂停精通成长，输入 `/wh40k legion end` 恢复原军团。 |
| 驾驶机甲 | 在地表使用无畏或帝国骑士核心，左键主炮、右键重武器、快速治疗键喝药，**V** 或坐骑键离舱。 |
| 轨道打击 | 在地表标记落点，8 秒内再次使用指示仪确认，立即离开红线以免被自己的炮击命中。 |

**战役目标**　在同一世界守住虫巢、王朝和裂隙三道防线，击败六位首领。1.1.0 保留 13 件武器、3 套护甲、2 台机甲、3 种支援和 49 条配方。24 支军团各有主动战技和三阶精通，共用这套战役进度。

**正常开局**　新角色的背包里有《泰拉战地手册》。左键使用，点「战绩」查看世界还缺哪一战。旧角色也可以输入 `/wh40k guide`，或用 5 块木材和 1 支火把在工作台补做。先收集 10 个铁锭或铅锭、15 块石块和 4 支火把，在工作台造帝国铸造台。接下来造激光枪，去丛林猎取甲壳。

**想先看一枪双命中**　用单人测试角色找右侧至少 32 格、上方约 12 格无遮挡的平地。依次输入以下命令，期间拿起等离子枪，每轮都只点一次右键。

| 命令 | 操作与结果 |
| --- | --- |
| `/wh40k kit plasma` | 领取等离子枪和过载核心。确认背包有空位，手持枪。 |
| `/wh40k straight` | 瞄准金色准星。一颗过载弹从两只目标之间穿过。 |
| `/wh40k duel` | 瞄准青色准星。两道弧线分别打向两只目标，热量只增加 34。 |
| `/wh40k reset` | 回到灯旁，重置本轮目标与热量，再试一次。 |
| `/wh40k stop` | 结束靶场。正式战斗中携带核心即可分叉，放回箱子可切回穿透。 |

**想直接打首领、开机甲**　单人按字母 **O** 或输入 `/wh40k ui`。调试面板包含装备、敌军、防守、首领和支援。直接发起的练习战不会计入世界战绩。装备包会给角色真实物品，推荐使用单独的测试角色。联机时只保留手册和帮助。

## 开发与复测

| 目的 | 在项目根目录运行 |
| --- | --- |
| 在项目内的临时目录打包，不安装 | `python3 -B tools/build_local.py` |
| macOS 或 Linux 打包分享版，隐藏本机用户路径 | `python3 -B tools/build_local.py --portable` |
| 校验翻译、像素网格和音频 | `python3 -B tools/check_content.py` |
| 核对增量中英文本 | `python3 -B tools/wrath/merge_localization.py` |
| 核对 24 支军团的名称、战技、冷却与中英手册链接 | `python3 -B -m unittest discover -s tools/wrath -p 'test_*.py'` |
| 单人、冷启动和本机两名玩家联机 | `python3 -B tools/wrathcheck/run.py --tmod dist/v1.1.0/Warhammer40kMod.tmod --suite all --p2-lang en-US` |
| 夜间减闪与关闭震屏 | `python3 -B tools/wrathcheck/run.py --tmod dist/v1.1.0/Warhammer40kMod.tmod --suite single --night --reduced --lang en-US` |
| 初次加载、改键和清空绑定 | `python3 -B tools/keycheck/run.py --tmod dist/v1.1.0/Warhammer40kMod.tmod` |
| 验证昼夜全部战技、瞬步落点、试用隔离与角色重载 | `python3 -B tools/doctrinecheck/run.py --tmod dist/v1.1.0/Warhammer40kMod.tmod --with-night` |
| 验证联机精通、换人、重连和重启服务器 | `python3 -B tools/masterycheck/run.py --tmod dist/v1.1.0/Warhammer40kMod.tmod --fixture obj/wrathcheck-本轮目录/fixture` |
| 用项目留存的旧版通关档副本验证升级、换世界和三阶精通 | `python3 -B tools/legacycheck/run.py --tmod dist/v1.1.0/Warhammer40kMod.tmod` |
| 在独立存档验证发行包、实弹、机甲和持续战斗 | `python3 -B tools/rehearsal/run.py --release --stress` |
| macOS 安装开发包、启动游戏并监听 C# 编辑 | `./hot-reload.sh` |

常规游玩无需安装开发工具。隔离构建和复测的运行要求见[开发者说明](tools/rehearsal/README.md)。`./build.sh` 和 `./hot-reload.sh` 会写入默认 Mods 目录，适用于本地开发。开发版启动后，支持的 C# 方法体改动会显示 `[40K] Hot Reload`。修改注册项、程序集结构、HJSON 或素材后请重新构建并启动。

[制作记录和素材来源](art_studies/campaign/README.md) · [原始设计](DESIGN.md) · [第一幕分镜](DEMO.md) · [开发提案](production/PLAN.md) · [历史说明](README-0.1.3.md)

[1.0.0 原版说明](README-1.0.0.md) · [1.0.0 发行存档](dist/v1.0.0/) · [1.0.0 战役实测记录](production/STATUS.md) · [更早的备份](dist/rollback/TerraFalls-0.1.3-backup.zip)
