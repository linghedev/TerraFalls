# 泰拉沦陷 · Terra Falls v{version} · 源码与构建

本包包含 `Warhammer40kMod/` 下的 C#、项目文件、中英文本、贴图和音频，以及独立构建脚本。玩家只需使用玩家包里的 `Warhammer40kMod.tmod`。本包不含角色、世界或开发测试探针。

## 生成模组文件

准备 Python 3.9 或更高版本，并在 Steam 安装 tModLoader。实测版本为 macOS 上的 tModLoader `{tml_version}`。在解压后的根目录运行以下命令。

```bash
python3 -B tools/build_local.py
```

Windows 可将 `python3` 换为 `python`。如果 Steam 库不在默认位置，请把环境变量 `TML_DIR` 设为包含 `tModLoader.dll` 的文件夹。例如在 PowerShell 中运行以下两行。

```powershell
$env:TML_DIR = "D:\SteamLibrary\steamapps\common\tModLoader"
python -B tools/build_local.py
```

构建使用独立的 `obj/release-*/` 工作目录。最后一行会打印 SHA-256 与 `save/Mods/Warhammer40kMod.tmod` 的实际路径。脚本不会把模组安装进日常游戏目录，也不会读取个人角色和世界。

在 macOS 或 Linux 上准备分享时，可以运行 `python3 -B tools/build_local.py --portable`。构建过程会使用临时目录别名，避免把本机用户目录写入调试信息。重新构建的摘要可能变化。请用包内的 `SHA256SUMS` 核对收到的源码。

## Build from source

Install Python 3.9 or newer and a local Steam copy of tModLoader. This release was tested on macOS with tModLoader `{tml_version}`. Run `python3 -B tools/build_local.py` from the extracted folder. Use `python` on Windows if needed. Set `TML_DIR` to the folder containing `tModLoader.dll` for a custom Steam library.

The script builds a copy under `obj/release-*/` and prints the package path and SHA-256. It leaves your game saves and installed mods alone. On macOS or Linux, add `--portable` to keep your home path out of build metadata. Use the included `SHA256SUMS` to verify the extracted source files. Rebuilding can change the package hash.

## 仅检查 C# 编译 · Compile check

安装 .NET 8 SDK 后，可在根目录执行以下命令。`tModLoader.targets` 按平台查找默认 Steam 库。使用自定义目录时，追加 `-p:tMLSteamPath="/path/to/tModLoader/"`，保留末尾斜杠。

With the .NET 8 SDK installed, run the command below. For a custom library append `-p:tMLSteamPath="/path/to/tModLoader/"` with the trailing slash.

```bash
dotnet build Warhammer40kMod/Warhammer40kMod.csproj -p:BuildMod=false
```

## 玩家文档 · Guides

| 中文 | English |
| --- | --- |
| [离线图鉴](docs/Fieldbook.html) | [Offline fieldbook](docs/Fieldbook.html) |
| [星图入门](docs/Ascension-zh.md) | [War Atlas](docs/Ascension-en.md) |
| [势力与武库](docs/Collection-zh.md) | [Factions and Arsenal](docs/Collection-en.md) |
| [战役与决战](docs/Battles-zh.md) | [Battles and bosses](docs/Battles-en.md) |
| [三章攻略与 24 项誓约](docs/ThreeFronts-zh.md) | [Three Fronts and 24 oaths](docs/ThreeFronts-en.md) |
| [动力甲、军团与机甲操作](docs/EmperorsWrath-zh.md) | [Power armor, Legion Arts and walkers](docs/EmperorsWrath-en.md) |
| [开荒指南](docs/Play.md) | [Campaign guide](docs/Play-en.md) |
| [合成与掉落](docs/Crafting-zh-Hans.md) | [Recipes and drops](docs/Crafting-en-US.md) |
