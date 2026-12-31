# 折光终相（RefractionAvatar）原创 Boss 像素美术交付说明

## 1. 交付范围与合规说明
- **交付目录**：仅写入 `art_studies/rearm/boss-prism/`，未修改任何游戏代码、发布目录、存档或其他美术目录，未进行编译或视频录制。
- **原画来源**：全部 8 帧（2 张 2×2 原画网格）均由 Antigravity 内建图像生成模型（`image-generator` / Nano Banana `gemini-nano-banana-3`）直接生成真正姿态变化，未使用脚本、SVG 或程序拼图代替原画。
- **风格参考**：仅以 `art_studies/rearm/boss-ref/campaign.png` 作为粗像素密度、连贯暗色轮廓、深影与明暗体积参考，未复制既有单位。
- **造型要点（去图标化、原创异界镜翼生物）**：
  - 胸前中央镶嵌带锐利暗色竖瞳的冰蓝钻形棱镜核心（作为全动作统一中心锚点 `(88, 80)`）；
  - 鸟喙状黑金面甲（带亮青眼缝）与 5 枚向上刺出的金冠；
  - 从肩胛金属关节向上后方生长的成层巨大冰蓝晶翼（深靛蓝阴影、冰蓝晶面、纯白高光、连贯深靛黑外轮廓）；
  - 肩下两只弯曲关节金爪，腹下衔接尖细碎晶尾；
  - 正面悬浮微向右，脸部面甲、胸棱镜竖瞳与晶翼为最高对比视觉焦点；
  - 无球体图标、无无轮廓光雾、无整圈几何环、无符文、无背景、无文字、无粒子与投影。

---

## 2. 动作帧顺序（`00`–`07`）与机制映射

对应 `Warhammer40kMod/Common/Ascension/Refraction/RefractionAvatar.cs` 的战斗状态（`StepIntro` / `StepReposition` / `StepWindup` / `StepAct` / `StepTransition` / `BreachTick` / `StepDying`）：

| 帧号 | 文件 | 原画来源（格位） | 动作名称 | 战斗机制映射 | 可见尺寸（物理 px） | 四周留白 L/R/T/B（px） | 颜色数 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `00` | `final/00.png` | `raw/sheet1_raw.png` `(0,0)` | 休息振翼（Hover Idle） | `StepIntro` / `StepReposition` 常态悬浮 | `130×138` | `14 / 32 / 16 / 6` | 19 |
| `01` | `final/01.png` | `raw/sheet1_raw.png` `(0,1)` | 翼略展开（Wingbeat Spread） | `StepReposition` 巡航振翼交替帧 | `142×140` | `8 / 26 / 14 / 6` | 19 |
| `02` | `final/02.png` | `raw/sheet1_raw.png` `(1,0)` | 缩翼蓄力（Folded Wing Charge） | `StepWindup` 蓄力预警（`_wingSpread=0.25`） | `126×124` | `20 / 30 / 24 / 12` | 18 |
| `03` | `final/03.png` | `raw/sheet1_raw.png` `(1,1)` | 完全开翼（Full Wing Spread） | `StepTransition` / 转阶段展开威慑 | `150×142` | `6 / 20 / 12 / 6` | 18 |
| `04` | `final/04.png` | `raw/sheet2_raw.png` `(0,0)` | 棱镜施法（Prism Cast） | `StepAct` Move 1（折光齐射）/ Move 3（棱镜环） | `130×134` | `14 / 32 / 18 / 8` | 19 |
| `05` | `final/05.png` | `raw/sheet2_raw.png` `(0,1)` | 破防蜷缩（Breach Recoil） | `BreachTick > 0` 破防硬直（`_wingSpread=0.15`） | `136×116` | `12 / 28 / 32 / 12` | 18 |
| `06` | `final/06.png` | `raw/sheet2_raw.png` `(1,0)` | 跃迁突袭（Blink Dash Lunge） | `StepAct` Move 0（镜像瞬移斩）/ Move 2（Z 折冲刺） | `134×122` | `4 / 38 / 10 / 28` | 19 |
| `07` | `final/07.png` | `raw/sheet2_raw.png` `(1,1)` | 崩溃低头（Collapse Bow） | `StepDying` 击败崩解低头 | `130×114` | `14 / 32 / 34 / 12` | 18 |

---

## 3. 原画批次、提示词与布局参考
- 布局引导：`guides/layout_2x2_11x10.png`（`make_layout_guide.py --rows 2 --cols 2 --cell-width 440 --cell-height 400 --safe-margin-x 56 --safe-margin-y 52`）。
- **Sheet 1（`00`–`03`）**：
  - 完整提示词：`prompts/sheet1_prompt.txt`
  - 参考输入：`boss-ref/campaign.png`（仅风格/像素密度）、`guides/layout_2x2_11x10.png`（仅槽位留白）
  - 原始输出：`raw/sheet1_raw.png`（1024×1024，纯 `#FF00FF` 底，四格均无触边）
  - 状态：首次生成即完成且质量合格。
- **Sheet 2（`04`–`07`）**：
  - 完整提示词：`prompts/sheet2_prompt.txt`
  - 参考输入：`raw/sheet1_raw.png`（严格身份、结构、比例与色板锁定）、`guides/layout_2x2_11x10.png`（仅槽位留白）
  - 原始输出：`raw/sheet2_raw.png`（1024×1024，纯 `#FF00FF` 底，四格均无触边）
  - 状态：一次成功，与 Sheet 1 造型与比例高度一致。

---

## 4. `generate2dsprite.py process` 去底分帧参数

两张 2×2 原画均实际执行 `/Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process`：

```sh
# Sheet 1 (frames 00-03)
python3 /Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process \
  --input art_studies/rearm/boss-prism/raw/sheet1_raw.png \
  --output-dir art_studies/rearm/boss-prism/processed/sheet1 \
  --target creature --mode idle --rows 2 --cols 2 --cell-size 512 --label-prefix frame \
  --fit-scale 0.92 --align center --shared-scale --component-mode largest \
  --threshold 100 --edge-threshold 150 --trim-border 0 --edge-clean-depth 2 \
  --reject-edge-touch --prompt-file art_studies/rearm/boss-prism/prompts/sheet1_prompt.txt

# Sheet 2 (frames 04-07)
python3 /Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process \
  --input art_studies/rearm/boss-prism/raw/sheet2_raw.png \
  --output-dir art_studies/rearm/boss-prism/processed/sheet2 \
  --target creature --mode combat --rows 2 --cols 2 --cell-size 512 --label-prefix frame \
  --fit-scale 0.92 --align center --shared-scale --component-mode largest \
  --threshold 100 --edge-threshold 150 --trim-border 0 --edge-clean-depth 2 \
  --reject-edge-touch --prompt-file art_studies/rearm/boss-prism/prompts/sheet2_prompt.txt
```

- 验收结果（见 `processed/sheet1/pipeline-meta.json` 与 `processed/sheet2/pipeline-meta.json`）：
  - 全部 8 帧 `component_count == 1`（单一主连通体，无浮尘噪点）；
  - `edge_touch_frames == []`（零触边）。

---

## 5. 像素网格校准、锚点对齐与严格质检

校准脚本：`calibrate_boss.py`
- **透明原尺寸交付**：`clean/00.png`..`clean/07.png`（512×512 RGBA，基于 `raw-sheet-clean.png` 剔除 JPEG 品红渗边、仅保留主连通体）。
- **最终生产帧交付**：`final/00.png`..`final/07.png`
  - 画布：`176×160` 透明 RGBA（逻辑 `88×80`，2× 最近邻导出，严格 `2×2` 同色块，Alpha 二值 `0/255`）；
  - 锚定：自动定位每帧胸前钻形棱镜中心，并统一以相同比例 `UNIFORM_SCALE = 0.150` 锚定到逻辑 `(44, 40)` = 物理 `(88, 80)`；
  - 轮廓与材质保护：按材质分组（深靛黑墨线、深靛蓝甲、冰蓝晶翼、黑金饰件与金爪）下采样，避免蓝金混色发灰；采用非侵入式外扩 1 逻辑格 `#0C0B1B` 闭合暗轮廓，保住金爪、金冠尖端与白色晶翼高光；
  - 共享色板：全 8 帧共用 19 色（单帧 18–19 色，处于 18–27 色区间）。
- **严格校验命令**：
  `python3 /Users/linghe/.codex/skills/terraria-sprite-workflow/scripts/inspect_sprite.py final/0X.png --pitch 2 --strict`
  - **8 / 8 全部严格通过**（详单见 `checks/inspect_report.json`）：
    - `mixed_blocks == 0`，`uniform_solid_blocks == solid_blocks`（100% 严格 2×2）；
    - `partial_alpha == 0`（纯二值透明）；
    - `edges == []`（全部留白 ≥ 4px，不裁边）；
    - `checks/atlas_1x8_transparent.png`（`176×1280`，1×8）同步通过 `--strict`。

---

## 6. 目录清单与检查预览
- `raw/sheet1_raw.png`、`raw/sheet2_raw.png`：内建生图原始 2×2 图集
- `prompts/sheet1_prompt.txt`、`prompts/sheet2_prompt.txt`：完整生图提示词
- `guides/layout_2x2_11x10.png`：2×2 布局安全区引导图
- `processed/sheet1/`、`processed/sheet2/`：`generate2dsprite.py process` 完整输出与 `pipeline-meta.json`
- `clean/00.png`..`07.png`：512×512 去底去紫边透明原尺寸单帧
- `final/00.png`..`07.png`：176×160 最终 2×2 像素生产单帧
- `checks/preview_1x_grid.png`：1× 游戏原尺寸 8 帧预览
- `checks/preview_2x_grid.png`：2× 最近邻细节检查图
- `checks/preview_silhouettes.png`：8 帧纯白剪影辨识度检查
- `checks/preview_anchors.png`：`(88, 80)` 胸核中心十字线与边界留白核对图
- `checks/preview_vs_campaign.png`：与 `boss-ref/campaign.png` 同逻辑像素密度对照图
- `checks/preview_1x_loop.gif`、`checks/preview_2x_loop.gif`：透明动作循环预览
- `checks/atlas_1x8_transparent.png`：1×8 竖排透明图集预览
- `checks/inspect_report.json`：`inspect_sprite.py --strict` 校验报告
- `manifest.json`、`calibrate_boss.py`：结构化清单与可复现校准脚本
