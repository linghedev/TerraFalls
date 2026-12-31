# 泰拉沦陷 · Terra Falls v{version} · 三线战役

本包包含模组、双语攻略和文件校验清单。安装只需要 **`Warhammer40kMod.tmod`**。本次实机验证使用 macOS 和 tModLoader `{tml_version}`，Windows、Linux 的默认路径供定位文件夹时参考。

The only file you need to install is **`Warhammer40kMod.tmod`**. Tested on macOS with tModLoader `{tml_version}`. The Windows and Linux paths below are provided for reference.

**SHA-256 · Warhammer40kMod.tmod**  
`{tmod_sha256}`

## 安装与升级

1. 保存游戏，在 tModLoader「管理模组」中打开本地模组文件夹。退出游戏，停下开发用的热更新监听，备份角色、世界和旧版模组。
2. 解压玩家包，把 `Warhammer40kMod.tmod` 复制到刚才打开的 `Mods` 文件夹。同一模组只保留一个版本。所有联机玩家与服务器都使用相同文件。
3. 启动 tModLoader，启用 **Warhammer 40K - Terra Falls (泰拉沦陷)** 并重新加载。建议先用旧档的副本确认装备与战绩。回退时同时恢复升级前的角色和世界。

## 进入战场

输入 `/wh40k fronts` 查看三章进度。按键均为默认值，改键以后查看游戏内手册。

| 章节 | 第一次操作 |
| --- | --- |
| A · 亚空间降临 | 在开阔地表右键使用万变之眼。把巨眼光柱引向幻镜，双线变红后立刻闪开。 |
| B · 帝皇之怒 | 穿齐动力甲，按 K 选军团。按 G 施放战技，X 格挡后接近战反击，方向键加 Z 闪避。 |
| C · 虫巢降临 | 在开阔地表右键使用虫巢獠牙。靠近炮台维修，暴君破土时按 V 借用骑士，再按一次离机。 |

**单人演练**　用测试角色按字母 O 打开面板。`/wh40k a` 和 `/wh40k c` 进入演练，序幕中再输一次可以跳过开场。`/wh40k stop` 结束演练。`/wh40k b` 发放真实装备。新角色会自动穿上动力甲，已有装备会保留。

[三线战役与誓约](docs/ThreeFronts-zh.md) · [动力甲、军团与机甲操作](docs/EmperorsWrath-zh.md) · [开荒指南](docs/Play.md) · [配方与掉落](docs/Crafting-zh-Hans.md)

## Install or upgrade

1. Save your game. In tModLoader, go to **Manage Mods** and open the local Mods folder. Quit the game, stop any local development watcher and back up your characters, worlds and previous mod.
2. Extract the archive and copy `Warhammer40kMod.tmod` into the open `Mods` folder. Keep one version. Co-op players and servers need the same file.
3. Launch tModLoader, enable **Warhammer 40K - Terra Falls** and reload mods. Check your gear and records using a copy of your old save. If you roll back, also restore the matching character and world backups.

## Your first fight

Type `/wh40k fronts` for chapter progress. These are the defaults. The field manual reflects your key bindings.

| Front | First move |
| --- | --- |
| A · The Warp Descends | Right-click the Shifting Eye in an open area on the surface. Aim the gaze at a mirror. Dodge when the lines turn red. |
| B · Emperor's Wrath | Equip a full power armor set. Select a Legion with K and cast its Art with G. Parry with X, then strike. Move and press Z to evade. |
| C · Hivefall | Right-click the Brood Fang on open surface ground. Stand near damaged guns to repair them. Press V from the breach onward to board a Knight, then press V again to exit. |

**Solo drills**　Press O with a spare character. Enter `/wh40k a` or `/wh40k c` to start a drill. Repeat during the intro to skip it. Use `/wh40k stop` to end practice. The gear from `/wh40k b` stays with the character. Fresh characters automatically equip the armor. Existing equipment is preserved.

[Chapters and Oaths](docs/ThreeFronts-en.md) · [Power armor, Legion Arts and Walkers](docs/EmperorsWrath-en.md) · [Campaign guide](docs/Play-en.md) · [Recipes and drops](docs/Crafting-en-US.md)

## 默认目录与校验 · Folders and verification

在解压后的目录运行校验命令。PowerShell 用户请将结果与上方 SHA-256 比对。  
Run the command in the extracted folder. On Windows compare the result with the SHA-256 above.

| 系统 · Platform | 默认目录 · Default folder | 校验 · Check |
| --- | --- | --- |
| macOS | `~/Library/Application Support/Terraria/tModLoader/Mods/` | `shasum -a 256 -c SHA256SUMS` |
| Windows | `%USERPROFILE%\Documents\My Games\Terraria\tModLoader\Mods\` | `Get-FileHash .\Warhammer40kMod.tmod -Algorithm SHA256` |
| Linux | `~/.local/share/Terraria/tModLoader/Mods/` | `sha256sum -c SHA256SUMS` |
