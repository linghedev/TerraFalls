# neon07 — 重型军械重绘交付（arm 082–093）

- **生成模型 / 工具**：内建 `image-generator`（Nano Banana）生成 3 组 `16:9` 宽格 `2×2` 纯品红（`#FF00FF`）原画包（每组 4 件同系重型军械，参考 `art_studies/plasma-01/raw.png` 材质与 `references/2x2-wide-layout-guide.png` 布局引导）。
- **去底分帧**：严格执行 `/Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process`（`--rows 2 --cols 2 --cell-size 540 --fit-scale 0.92 --align center --component-mode largest --threshold 100 --edge-threshold 155 --trim-border 0 --edge-clean-depth 2 --min-component-area 10 --reject-edge-touch`；`pack_b` 因左列超长双轨武器跨越 50% 物理中线 16px，仅在右侧补 100px 纯 `#FF00FF` 留白后再运行同一命令，原始原图完整保留未改）。
- **像素校准与微调**：`calibrate_sprites.py` 将 12 件去底原画映射至严格 `2×2` 同色逻辑像素网格（`pitch=2`）、二值透明（`0/255`）、统一深靛墨线（`#0E0F18`）与 `OrdnanceArt.cs` 材质色阶，并在逻辑格上进行极小范围修边与细节收口（修复缩图造成的双管粘连、雷达碟凹面、护手闭合及单点溢色）。
- **验收状态**：全部 12 件已通过 `/Users/linghe/.codex/skills/terraria-sprite-workflow/scripts/inspect_sprite.py --pitch 2 --strict`（`off_grid=[]`, `mixed_blocks=0`, `partial_alpha=0`, `edges=[]`），并完成 1×、4×、纯剪影与握点/枪口锚点目视复核。

## 目录清单

- `raw/`：Nano Banana 原始位图（`.jpg` 原件与无损 `.png` 副本）
  - `pack_a_ballistic_raw.{jpg,png}` — 082, 083, 084, 086
  - `pack_b_energy_tech_raw.{jpg,png}` — 085, 087, 088, 089
  - `pack_c_siege_orbital_raw.{jpg,png}` — 090, 091, 092, 093
- `prompts/`：3 组完整手写英文提示词（`pack_a_ballistic.txt`、`pack_b_energy_tech.txt`、`pack_c_siege_orbital.txt`）
- `references/2x2-wide-layout-guide.png`：`make_layout_guide.py` 生成的 `512×288` 宽格 `2×2` 几何参考
- `processed/{pack_a_ballistic,pack_b_energy_tech,pack_c_siege_orbital}/`：`generate2dsprite.py process` 输出的透明单帧、`sheet-transparent.png`、`pipeline-meta.json`、`prompt-used.txt`
- `final/082.png` – `final/093.png`：12 件最终交付 RGBA PNG
- `manifest.json`：12 件依次对应的握点 `grip:[x,y]` 与枪口 `tip:[x,y]`（逻辑格单位，含四周 1 格透明安全区，左上原点）
- `checks/`：`review_1x.png`、`review_4x.png`、`review_silhouette.png`、`review_anchors.png`
- `calibrate_sprites.py`：可复现的校准与验收图生成脚本

## 12 件交付明细

| Index | Key | 名称 | 来源包与格位 | 逻辑尺寸 | 物理尺寸 | 色数 | Grip | Tip | Strict QC |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 082 | SealWeapon82 | 堡垒肩扛火箭筒 | Pack A [0,0] | 36×18 | 72×36 | 14 | [16, 13] | [34, 6] | PASS |
| 083 | SealWeapon83 | 收割者双联重机炮 | Pack A [0,1] | 36×18 | 72×36 | 12 | [6, 7] | [34, 8] | PASS |
| 084 | SealWeapon84 | 震地攻城迫击炮 | Pack A [1,0] | 32×18 | 64×36 | 12 | [10, 12] | [30, 6] | PASS |
| 085 | SealWeapon85 | 掠食者双联激光炮 | Pack B [0,0] | 36×18 | 72×36 | 11 | [6, 13] | [34, 7] | PASS |
| 086 | SealWeapon86 | 旋风集束弹幕架 | Pack A [1,1] | 30×21 | 60×42 | 13 | [8, 16] | [28, 9] | PASS |
| 087 | SealWeapon87 | 狼蛛重型自动炮台 | Pack B [0,1] | 26×19 | 52×38 | 11 | [11, 13] | [24, 6] | PASS |
| 088 | SealWeapon88 | 女武神磁轨加速炮 | Pack B [1,0] | 37×16 | 74×32 | 11 | [7, 11] | [35, 6] | PASS |
| 089 | SealWeapon89 | 奇点引力坍缩重炮 | Pack B [1,1] | 33×19 | 66×38 | 12 | [3, 14] | [31, 8] | PASS |
| 090 | SealWeapon90 | 日怒重型等离子攻城炮 | Pack C [0,0] | 36×17 | 72×34 | 12 | [9, 12] | [34, 6] | PASS |
| 091 | SealWeapon91 | 舰队宏炮齐射标定仪 | Pack C [0,1] | 34×21 | 68×42 | 11 | [9, 15] | [32, 10] | PASS |
| 092 | SealWeapon92 | 圣盾光矛阵列呼唤器 | Pack C [1,0] | 35×16 | 70×32 | 17 | [8, 11] | [33, 5] | PASS |
| 093 | SealWeapon93 | 旋风拂晓灭绝信标炮 | Pack C [1,1] | 36×20 | 72×40 | 14 | [8, 15] | [34, 9] | PASS |
