# 泰拉沦陷 · Terra Falls v{version} 源码与构建说明

本包提供构建 `Warhammer40kMod.tmod` 的完整游戏源码、素材、构建脚本与玩家文档。各次构建使用独立路径，文件摘要可能不同。验证收到的文件请使用包内的 `SHA256SUMS`。

## 目录结构

- `Warhammer40kMod/`：C# 源码、项目文件、本地化文件（`.hjson`）、贴图与音频素材。
- `tModLoader.targets`：tModLoader MSBuild 目标导入文件（供 `Warhammer40kMod.csproj` 引用）。
- `tools/build_local.py`：跨平台隔离打包脚本（Python 3.9+ 标准库），常规构建写入本目录 `obj/`，不安装到系统 `Mods` 目录，也不读写真实存档。
- `docs/`：中英玩家文档（含 `EmperorsWrath-zh.md`、`EmperorsWrath-en.md`、`Play.md`、`Play-en.md`、`Crafting-zh-Hans.md`、`Crafting-en-US.md`）。
- `SHA256SUMS`：本源码包内全部文件的 SHA-256 摘要。

## 本地隔离构建（Windows / macOS / Linux）

前置条件：已安装 Python 3.9+ 与 Steam 版 tModLoader（已验证环境：tModLoader `{tml_version}`）。

在解压后的源码根目录运行：

```bash
python3 -B tools/build_local.py
```

在 macOS 或 Linux 上准备分享包时，运行 `python3 -B tools/build_local.py --portable`。编译期间会在 `/tmp` 建立一个私有临时目录和源码链接，结束后自动清理。这样 tModLoader 的构建信息和调试符号不会记录开发者的本机用户目录。

- 如 Steam / tModLoader 不在默认位置，请先设置环境变量 `TML_DIR` 指向包含 `tModLoader.dll` 的目录：
  - macOS / Linux：`TML_DIR="/path/to/tModLoader" python3 -B tools/build_local.py`
  - Windows (PowerShell)：`$env:TML_DIR="D:\SteamLibrary\steamapps\common\tModLoader"; python -B tools/build_local.py`
- 构建产物位于新生成的 `obj/release-*/save/Mods/Warhammer40kMod.tmod`，摘要与路径记录在对应的 `obj/release-*/result.json`。脚本不会修改你的游戏安装目录或存档。

## 仅检查 C# 编译（可选）

若 tModLoader 安装在默认位置，可用 .NET 8 SDK 单独检查编译。自定义 Steam 库需要在下列命令末尾添加 `-p:tMLSteamPath="/path/to/tModLoader/"`，请保留最后的斜杠。

```bash
dotnet build Warhammer40kMod/Warhammer40kMod.csproj -p:BuildMod=false
```

---

## English Build Notes

This archive includes the mod source, assets, build scripts and player guides. Use the bundled `SHA256SUMS` to verify the received files. Rebuilds use fresh directories and may produce different binary hashes.

### Isolated Local Build

Requires Python 3.9+ and a local tModLoader installation (tested with tModLoader `{tml_version}`). From the extracted source root:

```bash
python3 -B tools/build_local.py
```

To prepare a shareable build on macOS or Linux, run `python3 -B tools/build_local.py --portable`. The script creates a private temporary link under `/tmp` for compilation and removes it afterwards. This keeps your home directory out of tModLoader build metadata and debugging symbols.

Set `TML_DIR` to the directory containing `tModLoader.dll` if tModLoader is installed in a non-default location. Output is written strictly under `obj/release-*/` without touching your user `Mods` folder or saves.

To check the C# project with .NET 8, run the command below. For a custom Steam library, append `-p:tMLSteamPath="/path/to/tModLoader/"` including the trailing slash.

```bash
dotnet build Warhammer40kMod/Warhammer40kMod.csproj -p:BuildMod=false
```
