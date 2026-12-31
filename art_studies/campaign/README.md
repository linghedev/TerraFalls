# 泰拉沦陷 · 美术与音频底稿

游戏加载的是 [Warhammer40kMod](../../Warhammer40kMod/) 内的 PNG、WAV 和 Ogg Vorbis。这里保留本轮制作依据。每份底稿目录含原始图 `sheet.png`、生成说明 `prompt.txt` 和本地参考清单 `references.txt`。清单按项目根目录解析，已转向归档副本。

## 造型依据

- 角色比例和甲片明暗以此前确认的[动力甲与混沌战士](reference/stand.png)为准。七种旧敌人的[队列](reference/lineup.png)与[惧妖实机](reference/horrors.png)用于检查画面里的相对大小。旧枪与锯剑的四个图标归档在 [reference/v0.1.3](reference/v0.1.3/)。
- 本轮用图像生成器制作八张原始底稿。先按 `terraria-sprite-workflow` 约束角色读形、色块和轮廓，再用 `generate2dsprite` 做分格、去底和统一比例。经色板量化、逻辑像素重绘和局部关节动作处理后导出游戏图集。角色装备沿用 [armor-grid.json](../../tools/armor-grid.json) 及手部锚点，首批敌人沿用 [bestiary-grid.json](../../tools/bestiary-grid.json)。
- 所有游戏 PNG 使用 2×2 同色网格，透明度只有 0 和 255。近战挥动、冲锋、举枪与机甲行走按动作帧绘制。天空、弹道、能量、电弧、预警及界面由游戏运行时绘制。
- `SHA256SUMS` 覆盖底稿、参考和提示文本。原始图片可能带有高饱和色背景，供分帧时移除。不要把底稿直接复制进游戏贴图目录。

| 底稿 | 网格 | 用途 |
| --- | --- | --- |
| [weapons](weapons/sheet.png) | 3×3 | 枪械与枪口轮廓 |
| [blades](blades/sheet.png) | 3×3 | 锯剑、近战武器与法杖 |
| [legions](legions/sheet.png) | 3×3 | 九种新增敌人 |
| [colossi](colossi/sheet.png) | 2×3 | 六位首领 |
| [landfall](landfall/sheet.png) | 3×3 | 机甲、空投与空中单位 |
| [implements](implements/sheet.png) | 4×4 | 工具、武装和召唤物 |
| [insignia](insignia/sheet.png) | 4×4 | 阵营标记和战利品 |
| [salvage](salvage/sheet.png) | 4×4 | 掉落与材料 |

## 离线重建

从根目录运行 `node tools/rebuild-assets.mjs`。使用 Node.js 和 ImageMagick 7 的 `magick` 命令。默认根据保存的像素网格和合成器计算图像及音效，输出到新的 `obj/assets-*`，逐项与主工程比较。

- `--from-sheets` 会从八张原始图重新进行分格与像素化。依赖本地的 generate2dsprite 处理器，可用 `SPRITE_PROCESSOR` 指向其 Python 脚本，用 `PYTHON` 选择环境。
- `--music` 会重建四首循环配乐并核对解码后的音频。需要带 libvorbis 的 FFmpeg，可设置 `FFMPEG` 为可执行文件路径。
- `python3 -B tools/check_content.py` 用 Pillow 只读检查最终图集、透明像素、装备模板和全部 2×2 色块。

原始生成过程无需再次联网。重建结果按图像尺寸和解码像素、WAV 数据及 Vorbis 解码后的音频比较，允许容器元数据差异。工作区以外没有输出。

## 音乐与声音

[foley.mjs](../../tools/campaign/foley.mjs) 合成 35 个音效，[score.mjs](../../tools/campaign/score.mjs) 用程序合成四首器乐循环。未引入商业原声或采样包。游戏仍会调用部分原版的公共音效。

| 曲目 | 场景 |
| --- | --- |
| Vigil | 亚空间风暴 |
| Chitin | 虫巢入侵 |
| Sepulchre | 墓穴苏醒 |
| LastLight | 首领战 |

本地测试材料仅用于本项目。作品名、世界观与相关标识归其各自权利人。公开发行范围另行决定。
