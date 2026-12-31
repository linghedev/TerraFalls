# 泰拉沦陷 · Terra Falls v{version} 安装与游玩说明

本压缩包适用于 **Windows / macOS / Linux**，仅包含可玩的单文件模组 `Warhammer40kMod.tmod`、校验清单与中英玩家文档，不含开发脚本或测试模组。

- **模组版本**：`v{version}`（tModLoader `{tml_version}`）
- **`Warhammer40kMod.tmod` SHA-256**：`{tmod_sha256}`

---

## 中文安装步骤

1. **退出并备份**：在游戏内保存并退出 tModLoader（如使用过本地热更新监听也请先停止）。升级前请备份角色、世界存档与旧版 `Warhammer40kMod.tmod`。
2. **定位本地 `Mods` 目录**：最稳妥的方式是在 tModLoader 内点击「管理模组 -> 打开模组文件夹」，打开后先退出游戏。常见默认路径：
   - **Windows**：`%USERPROFILE%\Documents\My Games\Terraria\tModLoader\Mods\`
   - **macOS**：`~/Library/Application Support/Terraria/tModLoader/Mods/`
   - **Linux**：`~/.local/share/Terraria/tModLoader/Mods/`
3. **复制单文件**：完整解压本 ZIP，将 `Warhammer40kMod.tmod` 复制到 `Mods` 目录中（若存在旧版请先备份再替换）。只需这一个 `.tmod` 文件。
4. **启用并重载**：启动 tModLoader，在「管理模组」中启用 **Warhammer 40K - Terra Falls (泰拉沦陷)** 并点击重新加载模组。

> 升级与联机提示：保留原有角色、世界和内部 ID；如需回退旧版，请同时恢复升级前备份的角色与世界存档。多人联机请确保服务器与所有玩家使用同一版本。

### 校验文件完整性（可选）

在解压后的目录运行：

- **macOS**：`shasum -a 256 -c SHA256SUMS`
- **Linux**：`sha256sum -c SHA256SUMS`
- **Windows (PowerShell)**：`Get-FileHash .\Warhammer40kMod.tmod -Algorithm SHA256`（与 `SHA256SUMS` 中的值比对）

### 中文玩家文档

- 本版《帝皇之怒》新内容与玩法：[docs/EmperorsWrath-zh.md](docs/EmperorsWrath-zh.md)
- 完整主线与战斗手册：[docs/Play.md](docs/Play.md)
- 合成配方与掉落表：[docs/Crafting-zh-Hans.md](docs/Crafting-zh-Hans.md)

进世界后，新角色可直接使用背包里的《泰拉战地手册》，旧角色可输入 `/wh40k guide`。单人快速试玩可按 **O** 或输入 `/wh40k ui` 打开调试面板（建议使用单独测试角色）。

---

## English Installation Guide

1. **Save, Exit & Back Up**: Save your game, close tModLoader, and stop any local hot-reload watcher. Back up your characters, worlds, and any previous `Warhammer40kMod.tmod`.
2. **Locate Your Local `Mods` Folder**: You can open it directly via **tModLoader -> Manage Mods -> Open Mods Folder**, then close the game. Default paths:
   - **Windows**: `%USERPROFILE%\Documents\My Games\Terraria\tModLoader\Mods\`
   - **macOS**: `~/Library/Application Support/Terraria/tModLoader/Mods/`
   - **Linux**: `~/.local/share/Terraria/tModLoader/Mods/`
3. **Copy the Mod**: Extract this entire archive and copy `Warhammer40kMod.tmod` into your `Mods` folder (back up and overwrite any older copy). Only this single `.tmod` file is required.
4. **Enable & Reload**: Launch tModLoader, open **Manage Mods**, enable **Warhammer 40K - Terra Falls**, and reload mods.

> Compatibility & Co-op: Existing characters, worlds, and internal IDs are preserved. If you ever roll back to an earlier release, restore your pre-upgrade character and world backups. In multiplayer, every peer and the host must run the exact same version.

### Verify Checksums (Optional)

Run inside the extracted folder:

- **macOS**: `shasum -a 256 -c SHA256SUMS`
- **Linux**: `sha256sum -c SHA256SUMS`
- **Windows (PowerShell)**: `Get-FileHash .\Warhammer40kMod.tmod -Algorithm SHA256`

### English Guides

- Emperor's Wrath guide: [docs/EmperorsWrath-en.md](docs/EmperorsWrath-en.md)
- Full field guide: [docs/Play-en.md](docs/Play-en.md)
- Recipes & loot table: [docs/Crafting-en-US.md](docs/Crafting-en-US.md)

New characters start with the Terra Field Manual; existing characters can type `/wh40k guide` in chat. In singleplayer, press **O** or type `/wh40k ui` for the optional practice panel (use a dedicated test character).
