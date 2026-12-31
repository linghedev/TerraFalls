# neon06 — 兵团召唤武器重绘交付（070–081）

## 生图与处理流程说明

- **内建生图模型**：全部 12 件武器原画均通过 Antigravity 内建 `image-generator`（Nano Banana `generate_image`）生成，未采用任何 SVG 或程序绘制原画。
- **原始模型位图**：保留在 `raw/`（同时保留原始 `.jpg` 与无损转存 `.png`）：
  - `raw/pack_horizontal_a.png`（4:3，2×2：070、073、076、077）
  - `raw/pack_units_b.png`（1:1，2×2：071、075、080、072）
  - `raw/pack_spires_c.png`（3:4，2×2：074、078、079、081）
- **布局参考图**（仅用于辅助网格定位，不含创意造型）：`guides/pack_*_2x2.png`（`make_layout_guide.py` 生成）。
- **手写英文提示词**：`prompts/pack_horizontal_a.txt`、`prompts/pack_units_b.txt`、`prompts/pack_spires_c.txt`。
- **去底与分帧**：全部 3 组原图均实际运行 `$generate2dsprite/scripts/generate2dsprite.py process`，结果与 `pipeline-meta.json` 保留在 `processed/pack_*/`（3 组全部 `edge_touch_frames: []`）。
  - 统一分帧参数：`--target asset --mode single --rows 2 --cols 2 --cell-size 512 --fit-scale 0.88 --align center --component-mode all --threshold 105 --edge-threshold 155 --trim-border 0 --edge-clean-depth 3 --component-padding 0 --min-component-area 25 --edge-touch-margin 2 --reject-edge-touch`。
- **2×2 逻辑像素校准与细节微调**：由 `calibrate_neon06.py` 在 `processed/` 透明分帧位图基础上完成最近邻网格采样、深靛墨线（`#12101C`）闭合、核心高光/目镜/炮口亮点保真与 14–15 色量化，四周严格留出 1 逻辑格（2px）透明安全区。
- **严格质检**：全部 12 张定稿 `final/070.png`–`final/081.png` 均通过 `$terraria-sprite-workflow/scripts/inspect_sprite.py --pitch 2 --strict` 零报错校验（`off_grid: []`、`mixed_blocks: 0`、`partial_alpha: 0`、`edges: []`）。

## 逐件清单与锚点（单位：逻辑格，含四周 1 格透明安全区，左上原点）

| Index | Key | 中文名 | 英文名 | 逻辑尺寸 | 物理尺寸 (px) | 色数 | grip `[x,y]` | tip `[x,y]` | 原画包与格位 | 状态 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 070 | SealWeapon70 | 铁颅伺服仪 | Servo-Cranium Relay | 30×18 | 60×36 | 14 | `[6, 8]` | `[26, 8]` | `pack_horizontal_a` (0,0) | 已完成 |
| 071 | SealWeapon71 | 黄铜三足哨炮 | Tripod Autocannon Beacon | 26×24 | 52×48 | 14 | `[4, 9]` | `[24, 8]` | `pack_units_b` (0,0) | 已完成 |
| 072 | SealWeapon72 | 甲壳撕裂诱囊 | Ripper Swarm Pheromone | 16×26 | 32×52 | 14 | `[8, 22]` | `[8, 4]` | `pack_units_b` (1,1) | 已完成 |
| 073 | SealWeapon73 | 苍蓝护盾浮机 | Aegis Disc Controller | 28×19 | 56×38 | 14 | `[9, 14]` | `[26, 9]` | `pack_horizontal_a` (0,1) | 已完成 |
| 074 | SealWeapon74 | 圣焰铜炉塔 | Sanctified Brazier Standard | 17×27 | 34×54 | 15 | `[8, 20]` | `[8, 4]` | `pack_spires_c` (0,0) | 已完成 |
| 075 | SealWeapon75 | 翠金甲虫构装 | Crypt Scarab Matrix | 28×18 | 56×36 | 14 | `[4, 8]` | `[25, 9]` | `pack_units_b` (0,1) | 已完成 |
| 076 | SealWeapon76 | 废铁旋翼调度器 | Scrap Rotor Squawkbox | 30×20 | 60×40 | 15 | `[8, 10]` | `[28, 12]` | `pack_horizontal_a` (1,0) | 已完成 |
| 077 | SealWeapon77 | 苍穹截击浮翼 | Markerlight Wing Array | 31×18 | 62×36 | 15 | `[6, 9]` | `[29, 10]` | `pack_horizontal_a` (1,1) | 已完成 |
| 078 | SealWeapon78 | 弧光特斯拉塔 | Voltaic Conduit Spire | 18×27 | 36×54 | 15 | `[9, 22]` | `[9, 3]` | `pack_spires_c` (0,1) | 已完成 |
| 079 | SealWeapon79 | 亚空间折镜灵仆 | Refracted Tether Grimoire | 22×28 | 44×56 | 15 | `[11, 22]` | `[11, 11]` | `pack_spires_c` (1,0) | 已完成 |
| 080 | SealWeapon80 | 攻城自动机兵 | Automaton Siege-Strider | 26×27 | 52×54 | 15 | `[11, 13]` | `[24, 14]` | `pack_units_b` (1,0) | 已完成 |
| 081 | SealWeapon81 | 金辉轨道中继碑 | Sovereign Relay Monolith | 16×30 | 32×60 | 14 | `[8, 22]` | `[8, 4]` | `pack_spires_c` (1,1) | 已完成 |

## 复核对照图

- `review/neon06_review_1x_4x_sil.png`：全部 12 件 1× 实机尺寸、6× 逻辑放大与纯黑剪影对照
- `review/neon06_silhouettes.png`：12 件纯黑剪影横向辨识度总览
- `review/neon06_anchors.png`：12 件 `grip`（绿十字）与 `tip`（红十字）逻辑格锚点校核图
