# 本地发行打包与核验工具说明（Emperor's Wrath / 1.1.0）

本模块为《泰拉沦陷》1.1.0（帝皇之怒 / Emperor's Wrath）提供纯 Python 3 标准库的本地发行打包与核验工具。仅用于本地交接，不安装到用户 `Mods` 目录、不启动游戏、不读写用户存档、不对外上传。

## 最终使用命令（整合完成后执行）

当整合完成、`Warhammer40kMod/build.txt` 版本已设为 `1.1.0`、且 `docs/EmperorsWrath-zh.md` 与 `docs/EmperorsWrath-en.md` 已就位后，在项目根目录执行一条命令即可将已测试的 `1.1.0` `.tmod` 原样打成 `dist/v1.1.0`：

```bash
python3 -B tools/wrath/release.py <已测1.1.0的Warhammer40kMod.tmod路径>
```

> 如需显式指定新玩家文档路径或覆盖已有输出目录，可附带 `--guide-zh docs/EmperorsWrath-zh.md --guide-en docs/EmperorsWrath-en.md` 或 `--force`；默认会自动读取 `docs/EmperorsWrath-zh.md`、`docs/EmperorsWrath-en.md` 与 `Warhammer40kMod/build.txt` 版本并输出到 `dist/v<version>`。

## 产物结构（`dist/v1.1.0/`）

| 文件 | 说明 |
| --- | --- |
| `Warhammer40kMod.tmod` | 与输入已测 `.tmod` 逐字节一致的原样拷贝（不以重建产物替换已测包） |
| `TerraFalls-1.1.0-Play.zip` | 跨平台玩家包（Windows / macOS / Linux），根目录 `TerraFalls-1.1.0-Play/`，全 ASCII 兼容文件名；含 `Warhammer40kMod.tmod`、`README.txt`（UTF-8 BOM + CRLF，适配 Windows 记事本）、`INSTALL.md`（中英三平台安装与 SHA-256 校验步骤）、`SHA256SUMS`，以及 `docs/EmperorsWrath-zh.md`、`docs/EmperorsWrath-en.md`、`docs/Play.md`、`docs/Play-en.md`、`docs/Crafting-zh-Hans.md`、`docs/Crafting-en-US.md` |
| `TerraFalls-1.1.0-Source.zip` | 最小可复现源码包，根目录 `TerraFalls-1.1.0-Source/`；仅含 `Warhammer40kMod/` 必要源码与素材、`tModLoader.targets`、`tools/build_local.py`、`docs/`、`README.md` 与 `SHA256SUMS` |
| `SHA256SUMS` | `<64位小写hex>  <文件名>` 格式（双空格、LF），覆盖上述三个交付文件；直接兼容 `tools/rehearsal/run.py --release` 及 `shasum -a 256 -c` / `sha256sum -c` |

## 自动核验项（任一项失败即终止，不写入半成品到输出目录）

全部打包与校验先在 `obj/wrath-release-<version>-*` 临时目录中完成，全部通过后才写入目标目录并做落盘复检：

1. **`.tmod` 包头与二进制完整性**：校验 `TMOD` 魔数、tModLoader 版本串、payload 字节长度、SHA-1 内嵌校验值、内部 `mod_name == Warhammer40kMod`、`mod_version == build.txt 版本`（及可选 `--version`）、文件表字节总和、所有 raw-deflate 压缩条目完整解压与解压长度核对，以及关键条目（`Warhammer40kMod.dll`、`Info`、中英 `.hjson`）存在性。
2. **ZIP 结构与跨平台文件名兼容**：校验 `ZipFile.testzip()` CRC-32、全 ASCII 安全字符集、无反斜杠/前导斜杠/`..`、无 Windows 保留名（`CON`/`NUL`/`COM1` 等）、无尾部空格或点、路径长度 <= 180、无大小写折叠冲突、无符号链接、确定性时间戳与规范权限（`0o100644`）。
3. **实际磁盘提取与逐字节核对**：将 `Play.zip` 与 `Source.zip` 实际解压至 `obj/` 下独立空目录，逐文件读盘比对每一字节与各自内部 `SHA256SUMS`；并再次对解压出的 `Play.zip` 中 `Warhammer40kMod.tmod` 做完整包头与 SHA-256 复核。
4. **隐私、路径与杂质排除审计**：
   - `Source.zip` 采用白名单收集 Mod 源码与素材（`.cs/.csproj/.txt/.hjson/.json/.png/.wav/.ogg/.mp3/.fx/.xnb/.rawimg`），自动跳过 `obj/`、`bin/`、`.vs/`、`.vscode/`、`.git/`、`__pycache__/`、隐藏文件、存档（`*.wld/*.twld/*.plr/*.tplr/*.map/*.bak`）、日志（`*.log/*.jsonl`）、编译产物（`*.dll/*.pdb/*.tmod/*.zip`）与录制素材（`*.mp4/*.mov` 等），并保留 `Warhammer40kMod/Common/Players/` 等合法 C# 命名空间目录。
   - 对两个压缩包解压出的全部文本文件执行隐私与路径扫描，阻断 `/Users/...`、`/home/...`、`C:\Users\...`、`/private/var/`、当前签出绝对路径与用户名路径、`.codex/.claude/.gemini/.t3` 路径、私钥头与常见凭证/Token 模式。
5. **隔离源码可重建验证**：从解压出的 `TerraFalls-<version>-Source/` 目录直接运行其内置 `python3 -B tools/build_local.py`（仅在解压目录内的 `obj/` 编译，不触碰用户 `Mods` 或存档），并对重建生成的 `.tmod` 执行完整包头、版本、SHA-1 与条目解压核验。
6. **`tools/rehearsal/run.py --release` 兼容性核验**：按 `run.py --release` 相同规则核对 `SHA256SUMS` 中 `<sha256>  Warhammer40kMod.tmod` 行与实际文件完全匹配。

## 涉及文件（本模块独占）

- `tools/wrath/release.py`：发行打包与全量核验主脚本（Python 3.9+ 标准库）
- `tools/wrath/release_assets/play_readme.txt`：玩家包 `README.txt` 模板（输出 UTF-8 BOM + CRLF）
- `tools/wrath/release_assets/play_install.md`：玩家包 `INSTALL.md` 模板（中英三平台安装与校验）
- `tools/wrath/release_assets/source_readme.md`：源码包 `README.md` 模板（中英隔离构建说明）
- `production/EmperorsWrath/packaging.md`：本交接文档

未修改正式源码、`dist/`、`docs/`、原版文件、其他脚本或用户存档。

## 实测记录与结论

在独立目录 `obj/wrath_release_test/` 中，使用旧版已测包 `dist/v1.0.0/Warhammer40kMod.tmod`、从 `dist/v1.0.0/TerraFalls-1.0.0-Source.zip` 解出的干净 v1.0.0 源码（并故意注入 `obj/Debug.log`、`bin/Warhammer40kMod.dll`、`.DS_Store`、`stray.wld`、`client.log`、`old.tmod`、`clip.mp4` 七类杂质）以及样例 `EmperorsWrath-zh.md` / `EmperorsWrath-en.md` 进行端到端实测（未触碰 `dist/`）：

- **输入 `.tmod` 核验**：通过（`Warhammer40kMod v1.0.0`，tML `2026.10.3.1`，177 条目全部校验并解压，5,572,393 字节，`sha256=2891744b30d4449116a3f022e1200ae57e289b0b8e3949f65b59ce9a188cf995`）。
- **Play.zip 核验与外部提取**：通过（10 个文件全部实际落盘提取并逐字节核对，`shasum -a 256 -c SHA256SUMS` 全 OK，`Warhammer40kMod.tmod` 与输入逐字节一致，`README.txt` 确认为 UTF-8 BOM + CRLF，样例中英说明逐字节一致，9 个文本文件隐私扫描清零）。
- **Source.zip 核验与外部提取**：通过（272 个文件全部实际落盘提取并逐字节核对，`shasum -a 256 -c SHA256SUMS` 全 OK，注入的 7 类杂质 0 泄漏，101 个文本文件隐私扫描清零，`Common/Players/` 等正常 C# 源码完整保留）。
- **隔离源码重建**：通过（解压后的 `TerraFalls-1.0.0-Source` 内直接运行 `python3 -B tools/build_local.py`，成功编译出 `Warhammer40kMod v1.0.0`，177 条目、5,572,506 字节，`.tmod` 包头与 SHA-1/解压完整性全部通过）。
- **`tools/rehearsal/run.py --release` 协议核验**：通过（`SHA256SUMS` 中 `Warhammer40kMod.tmod` 行与文件摘要完全匹配，`shasum -a 256 -c SHA256SUMS` 全 OK）。
- **异常拦截测试（9 项全部按预期拒绝且不污染输出目录）**：版本不一致、`.tmod` payload 单比特损坏（SHA-1 校验失败）、非法魔数、缺少 `EmperorsWrath-zh.md`、说明文档含 `/Users/...` 路径、源码含 `.codex/...` 路径、源码含非 ASCII 文件名、未传 `--force` 覆盖已有目录、目标目录指向 `Terraria/tModLoader` 路径。

## 限制与集成建议

- 本轮仅提供工具并在 `obj/wrath_release_test/` 用旧版 `1.0.0` 包实测，未生成 `dist/v1.1.0`。
- 整合阶段执行最终命令前，请先确认：`Warhammer40kMod/build.txt` 为 `version = 1.1.0`、输入 `.tmod` 由该版本源码构建并通过联调测试、`docs/EmperorsWrath-zh.md` 与 `docs/EmperorsWrath-en.md` 已定稿且不含本地绝对路径。
- 如 `Warhammer40kMod/` 在 1.1.0 新增了 `ALLOWED_MOD_EXTS` 以外的合法资产后缀，脚本会直接报错提示审核后再补充白名单；若需复测打包产物，可直接运行 `python3 -B tools/rehearsal/run.py --release --stress`（在 `dist/v1.1.0` 生成后）。
- 本次未修改、未新增任何本地化键、热键或网络协议。
