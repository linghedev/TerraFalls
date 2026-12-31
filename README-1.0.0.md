# 泰拉沦陷 · Terra Falls

在木屋前点亮信标，击破三支入侵军团，带着六位首领的战利品回到帝国铸造台。

**本地版 1.0.0**　支持简体中文和英语，单人或多人合作。已在 macOS 的 Terraria 1.4.4.9、tModLoader 2026.10.3.1 上测试。游戏内容包含 13 件武器、3 套护甲、2 台可驾驶机甲、3 种战术支援、3 场三波防守和 6 场首领战。

[发行文件](dist/v1.0.0/) · [玩法手册](docs/Play.md) · [合成与掉落](docs/Crafting-zh-Hans.md) · [English guide](docs/Play-en.md) · [测试与已知限制](production/STATUS.md)

[macOS 离线安装包](dist/v1.0.0/TerraFalls-1.0.0-macOS.zip) · [源码与素材](dist/v1.0.0/TerraFalls-1.0.0-Source.zip) · [旧版备份](dist/rollback/TerraFalls-0.1.3-backup.zip) · [双人实机](production/evidence/v1.0.0/stills/joint.png) · [通关战绩](production/evidence/v1.0.0/stills/record.png)

## 安装

1. 保存并退出游戏。若旧版本通过 T3 Code 的「40K 热更新」启动，也请停止原来的监听任务。这次加入了新物品、敌人、贴图和音乐，需要完整加载一次。
2. macOS 默认目录可直接运行 [install.command](dist/v1.0.0/install.command)，或在项目根目录执行 `bash dist/v1.0.0/install.command`。它核对文件摘要，将旧包备份到 tModLoader 目录下的 `TerraFallsBackups/`，只替换本 Mod。它不会改动启用列表或存档。
3. 其他系统或自定义存档位置，打开 tModLoader 的本地模组目录，备份同名旧包，复制 [Warhammer40kMod.tmod](dist/v1.0.0/Warhammer40kMod.tmod) 到 `Mods`。只需这一个文件。不要安装测试工具。
4. 在「管理模组」中启用 **Warhammer 40K - Terra Falls (泰拉沦陷)** 并重新加载。多人游戏请确保主机和所有客户端使用同一版本。

旧角色可继续使用。建议先复制重要世界和角色的存档，在副本中升级。回退时使用配套的旧版存档，以免旧版本无法识别新增道具。

## 先玩哪一段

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
| 校验翻译、像素网格和音频 | `python3 -B tools/check_content.py` |
| 从图集、色板和音频生成器复查素材 | `node tools/rebuild-assets.mjs --from-sheets --music` |
| 在独立存档验证发行包、实弹、机甲和持续战斗 | `python3 -B tools/rehearsal/run.py --release --stress` |
| macOS 安装开发包、启动游戏并监听 C# 编辑 | `./hot-reload.sh` |

常规游玩无需安装开发工具。隔离构建和复测的运行要求见[开发者说明](tools/rehearsal/README.md)。`./build.sh` 和 `./hot-reload.sh` 会写入默认 Mods 目录，适用于本地开发。开发版启动后，支持的 C# 方法体改动会显示 `[40K] Hot Reload`。修改注册项、程序集结构、HJSON 或素材后请重新构建并启动。

[制作记录和素材来源](art_studies/campaign/README.md) · [原始设计](DESIGN.md) · [第一幕分镜](DEMO.md) · [开发提案](production/PLAN.md) · [历史说明](README-0.1.3.md)

本次交付范围为本地 Mod、开发工具和验证材料。项目保留早期宣传片方案及既有素材。1.0.0 没有新增录像、录屏任务或发布到创意工坊。
