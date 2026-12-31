# 泰拉沦陷 · Terra Falls 2.0.1

**四重神域 · Four Domains**　黑钟城区响起警报时，先找居民还是先守街垒，由你决定。也可以离开钟楼，去机械工厂接手装配线。到了最后一战，站进战旗的光圈，等炮阵就位，再亲手下令齐射。

[下载 2.0.1 和高清成片](https://github.com/linghedev/TerraFalls/releases/tag/v2.0.1)　[视频目录、字幕与实机录像](VIDEOS.md)

[玩家包 · Play](dist/v2.0.1/TerraFalls-2.0.1-Play.zip)　[仅模组 · Mod](dist/v2.0.1/Warhammer40kMod.tmod)　[源码与素材 · Source](dist/v2.0.1/TerraFalls-2.0.1-Source.zip)　[SHA-256](dist/v2.0.1/SHA256SUMS)

**2.0.1 美术更新**　重绘 110 件武器、34 套战甲的 102 个部件和穿戴外观。丝绒无面咏者、巢心母体、折光终相各有 8 帧战斗动作。可打开 [装备对照](production/TerraFalls-Armada/export/TerraFalls-Armory.html) 或 [首领动作对照](production/TerraFalls-Armada/export/TerraFalls-Bosses.html) 查看实机贴图。

[武器与战甲全景 · 4K](production/TerraFalls-Armada/export/TerraFalls-Logo-4K.png)　[正式预告](production/TerraFalls-Armada/export/TerraFalls-Rally-Logo-720p.mp4)　[六幕完整版](production/TerraFalls-Armada/export/TerraFalls-Saga-Logo-720p.mp4)

[全军图鉴](production/TerraFalls-Armada/export/TerraFalls-Collection.html)　[三位首领实机短片](production/TerraFalls-Armada/export/TerraFalls-Encounters-Armada-720p.mp4)

## 开始游戏

1. 使用 Steam 上的 tModLoader。保存退出，关闭开发用热更新，备份旧版模组、角色和世界。将玩家包里的 `Warhammer40kMod.tmod` 放进本地 `Mods`，同名模组只保留一个版本。
2. 启用 **Warhammer 40K - Terra Falls (泰拉沦陷)** 并重新加载。多人游戏每端使用同一个文件，角色名各自不同。实测环境为 macOS、Terraria 1.4.4.9 和 tModLoader 2026.10.3.1。
3. 首次体验建议创建新世界。按 **U** 或输入 `/tf` 打开战区星图。选择「总览 → 第一道命令 → 查看联络人 → 前往据点」。首份委托只要跑一趟王陵就能交差。试炼还需通过战役或原版进度门槛。
4. **已有世界可以继续玩。** 先用副本测试。在星图「地标」页按需补建，施工会永久改变世界。联机默认关闭补建，服主可临时允许施工。游戏不会在首次载入时替你重建旧地图。

## 这次可以玩什么

| 目标 | 入口与玩法 |
| --- | --- |
| 从开荒到防线 | 在工作台用 10 铁锭或铅锭、15 石块和 4 火把做帝国铸造台。通过战地手册开启三条防线，挑战六位战役首领。 |
| 找到势力并收集套装 | 五座可进入的地标容纳 34 个据点。完成联络人任务和试炼，拿专武、三件套与补造资格。24 支军团另有战技、精通和誓约。 |
| 经营角色与机械 | **N** 查看四条强化路线，**C** 施放已绑定能力。在工厂装配泰坦，驾驶、驻守或召回。 |
| 参与世界战事 | 「战区」可选疏散、守城、三段补给线、巢心深潜、世界异象和机械战线。原有「亚空间降临」「帝皇之怒」「虫巢降临」仍可游玩。 |
| 挑战终局 | 「决战」列出四场强化战与四座神域。用 **J** 触发当前反制。各神域分四阶段，有独立援军、战场机制和战利品。 |
| 查装备、看进度 | 「武库」索引 110 件武器。星图同时显示所选分页、当前角色的试炼、世界的 26 项目标。 |

**English quick start.** Back up characters, worlds and the old mod. Put the single `.tmod` in the local tModLoader Mods folder, enable it and reload. Use the same build on every peer. Start a fresh world, then use **U** or `/tf` → **Briefing → First orders → View envoy → Go to post**. Building missing landmarks in old worlds is optional and permanent. Try a backup first.

## 中英手册

[打开离线图鉴](docs/Fieldbook.html)　用浏览器打开文件，可切换中英文并搜索联络人、武器、材料与配方。玩家包和源码包内都附有这份文件。

| 中文 | English |
| --- | --- |
| [星图入门与首份委托](docs/Ascension-zh.md) | [War Atlas and first orders](docs/Ascension-en.md) |
| [战区行动、世界异象与四重神域](docs/Battles-zh.md) | [Battles, portents and domains](docs/Battles-en.md) |
| [34 支势力与 110 件武器](docs/Collection-zh.md) | [Factions and arsenal](docs/Collection-en.md) |
| [三章与 24 项誓约](docs/ThreeFronts-zh.md) | [Three chapters and 24 oaths](docs/ThreeFronts-en.md) |
| [动力甲、军团与机甲](docs/EmperorsWrath-zh.md) | [Power armor, Legions and walkers](docs/EmperorsWrath-en.md) |
| [开荒、防线与六位首领](docs/Play.md) | [Early game, fronts and commanders](docs/Play-en.md) |
| [合成与掉落](docs/Crafting-zh-Hans.md) | [Crafting and drops](docs/Crafting-en-US.md) |

## 开发与验证

在项目根目录运行 `python3 -B tools/check_content.py` 核对资源和本地化，再运行 `python3 -B tools/build_local.py --portable` 得到独立构建。它只在 `obj/` 下准备游戏目录。开发用的 `./build.sh` 和热更新会影响本地安装，请分开使用。

[2.0.1 美术复检方法与范围](tools/rearm/README.md) · [2.0.1 实机检查记录](production/evidence/v2.0.1/art-checks.json)

[2.0.0 实机静帧](production/evidence/v2.0.0/Showcase.html) · [2.0.0 交付和测试边界](production/Ascension/RELEASE.md) · [隔离测试说明](tools/ascension/README.md) · [上一版手册](README-1.2.0.md)

本仓库提供本地试玩与开发用包。公开发布前需单独核对素材及发行条件。
