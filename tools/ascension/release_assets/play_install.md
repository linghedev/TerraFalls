# 泰拉沦陷 · Terra Falls {version}

本包用于 tModLoader。实测平台为 macOS，tModLoader 版本为 `{tml_version}`。运行只需要 **Warhammer40kMod.tmod**。

## 安装和升级

1. 先保存游戏。在 tModLoader 的「管理模组」页面打开本地模组文件夹，然后退出游戏和相关服务器。若在本地开发，也先停下热更新监听。
2. 备份角色、世界与旧版模组。保留同名的 `.plr` 和 `.tplr`、`.wld` 和 `.twld`。请把备份放到游戏目录外。
3. 解压玩家包，把 `Warhammer40kMod.tmod` 放进刚才打开的 `Mods` 文件夹。相同内部名称只保留一份，避免同时使用开发版或创意工坊副本。
4. 在 tModLoader 中启用 **Warhammer 40K - Terra Falls (泰拉沦陷)**，重新加载模组。联机时服务器和所有玩家使用同一份模组。请给不同玩家取不同的角色名。
5. 首次体验建议用新世界。已有世界先用副本验证，按 **U** 或输入 `/tf` 进入「地标」逐座补建。补建会永久改动地形。联机默认关闭补建，服主可以临时打开模组配置中的「战区施工许可」，建好后再关闭。空间不足时系统会拒绝建造。
6. 如需回退，请退出游戏，恢复此前的模组、角色和世界整套备份。旧版无法识别新增内容，切勿在唯一一份升级过的存档上直接降级。

[离线图鉴](docs/Fieldbook.html) · [开局和成长](docs/Ascension-zh.md) · [战区和首领](docs/Battles-zh.md) · [势力与武库](docs/Collection-zh.md) · [配方和掉落](docs/Crafting-zh-Hans.md)

## Installation and upgrades

This package was tested on macOS with tModLoader `{tml_version}`. The only file to install is **Warhammer40kMod.tmod**.

1. Save and use the local mods folder button in Manage Mods. Quit the game and any server. Stop the local development watcher if one is running.
2. Back up your characters, worlds and previous mod outside the game folder. Keep the matching `.plr` and `.tplr` files together, and keep the `.wld` and `.twld` files together.
3. Extract the ZIP and copy `Warhammer40kMod.tmod` into the opened `Mods` folder. Keep a single enabled copy of this mod, including any Workshop or development copies.
4. Start tModLoader, enable **Warhammer 40K - Terra Falls (泰拉沦陷)** and reload. Use the same build for the server and each client. Choose distinct character names.
5. Start with a new world or a copy of your old save. Press **U** or type `/tf` and select **Sites** to add missing landmarks. This permanently changes terrain. On a server, the owner must enable **Construction permits** for this step and can disable it afterwards. Construction stops if a safe site cannot be found.
6. To roll back, quit and restore the previous mod, characters and worlds together. A downgrade on your only copy can lose new content.

[Searchable fieldbook](docs/Fieldbook.html) · [First steps and progression](docs/Ascension-en.md) · [Battle tactics](docs/Battles-en.md) · [Factions and Arsenal](docs/Collection-en.md) · [Recipes and loot](docs/Crafting-en-US.md)

## 文件校验 · File verification

`Warhammer40kMod.tmod` · SHA-256

`{tmod_sha256}`

在解压目录核验全部文件。Run this from the extracted package directory.

```sh
shasum -a 256 -c SHA256SUMS
```

Windows PowerShell 可核对主文件。Check the main file on Windows with PowerShell.

```powershell
Get-FileHash .\Warhammer40kMod.tmod -Algorithm SHA256
```
