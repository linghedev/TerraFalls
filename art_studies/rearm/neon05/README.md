# neon05 — Arm 058–069 灵能圣器（Canticles）重绘交付包

## 生成与处理流水线说明

- **生图工具**：Antigravity 内建 Nano Banana 生图模型（`image-generator` / `generate_image`），全部 12 件均为模型生成纯品红 `#FF00FF` 原图，无 SVG、无手写像素矩阵、无旧图换色。
- **风格参考**：`art_studies/plasma-01/PlasmaGun.png`（材质、粗像素块面、顶左金属迎光、深靛墨线与克制核心）；`Warhammer40kMod/Common/Ascension/Canticles/`（武器构造、战斗行为与阵营色板）。
- **布局分组**（按紧凑正立与横向长杆分包，防止错位与挤压）：
  1. `raw/pack-compact-a.jpg`（2×2 方形格，参考 `guides/2x2-square-guide.png`）：`058` 占兆星盘、`059` 炽灰香炉、`061` 生灵圣杯、`062` 灵歌钟铃
  2. `raw/pack-horiz-a.jpg`（2×2 16:9 横宽格，参考 `guides/2x2-wide-guide.png`）：`060` 念动音叉、`065` 破法牧杖、`066` 唤雷电杆、`067` 以太织梭
  3. `raw/single-063.jpg`（1:1 单图）：`063` 裂隙咒典
  4. `raw/single-064.jpg`（1:1 单图）：`064` 回秒沙漏
  5. `raw/single-068.jpg`（16:9 单图）：`068` 猩红圣咏仪刃
  6. `raw/single-069.jpg`（1:1 单图）：`069` 苍穹圣咏匣
- **技能分帧去底**：对全部 6 组原图实际执行 `/Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process`（`--threshold 100 --edge-threshold 150`，2×2 包开启 `--component-mode largest --reject-edge-touch`），完整输出与 `pipeline-meta.json` 保留在 `processed/`。
- **2×2 逻辑像素校准**：`calibrate.py` 对去底原稿执行内部品红残留清理、保核心显著性网格采样、深靛 `#12101C` 外轮廓闭合、12–15 色量化与四周 1 逻辑格（2px）透明安全区留白，导出 `final/058.png`–`final/069.png`。
- **严格质检**：全部 12 张定稿 PNG 均通过 `terraria-sprite-workflow/scripts/inspect_sprite.py --pitch 2 --strict`（`mixed_blocks=0`、`partial_alpha=0`、`edges=[]`、`colors ∈ [12, 15]`），并生成 `review/qc-board.png`、`review/game-1x-silhouette.png`、`review/anchor-check.png`。

## 交付清单（12 / 12 全部完成）

| Index | Key | 中文名 | 形态 | 逻辑格 | 物理尺寸 | 色数 | Grip (逻辑格) | Tip (逻辑格) | 状态 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 058 | SealWeapon58 | 占兆星盘 | 正立紧凑 | 23×26 | 46×52 | 15 | `[11, 3]` | `[11, 14]` | completed |
| 059 | SealWeapon59 | 炽灰香炉 | 正立紧凑 | 15×26 | 30×52 | 15 | `[7, 3]` | `[7, 19]` | completed |
| 060 | SealWeapon60 | 念动音叉 | 横向朝右 | 36×13 | 72×26 | 15 | `[7, 6]` | `[34, 6]` | completed |
| 061 | SealWeapon61 | 生灵圣杯 | 正立紧凑 | 18×26 | 36×52 | 15 | `[9, 16]` | `[9, 3]` | completed |
| 062 | SealWeapon62 | 灵歌钟铃 | 正立紧凑 | 20×26 | 40×52 | 15 | `[10, 3]` | `[10, 23]` | completed |
| 063 | SealWeapon63 | 裂隙咒典 | 正立紧凑 | 24×26 | 48×52 | 13 | `[12, 18]` | `[12, 3]` | completed |
| 064 | SealWeapon64 | 回秒沙漏 | 正立紧凑 | 19×26 | 38×52 | 12 | `[9, 21]` | `[9, 2]` | completed |
| 065 | SealWeapon65 | 破法牧杖 | 横向朝右 | 37×13 | 74×26 | 14 | `[10, 6]` | `[34, 6]` | completed |
| 066 | SealWeapon66 | 唤雷电杆 | 横向朝右 | 37×12 | 74×24 | 14 | `[7, 6]` | `[35, 6]` | completed |
| 067 | SealWeapon67 | 以太织梭 | 横向朝右 | 37×12 | 74×24 | 15 | `[7, 6]` | `[35, 5]` | completed |
| 068 | SealWeapon68 | 猩红圣咏仪刃 | 横向朝右 | 36×13 | 72×26 | 13 | `[7, 6]` | `[34, 4]` | completed |
| 069 | SealWeapon69 | 苍穹圣咏匣 | 正立紧凑 | 18×26 | 36×52 | 15 | `[9, 18]` | `[9, 11]` | completed |

## 目录结构

- `final/058.png` – `final/069.png`：最终 RGBA PNG（2×2 同色逻辑像素，0/255 二值透明，四周 2px 安全区）
- `manifest.json`：12 件对象数组（含 `index`、`grip`、`tip` 等逻辑格元数据）
- `raw/`：Nano Banana 原始纯品红位图（6 张）
- `prompts/`：完整手写英文生图提示词（6 份）
- `guides/`：2×2 布局几何参考图（2 张）
- `processed/`：`generate2dsprite.py process` 完整去底、分帧与 `pipeline-meta.json`
- `review/`：`qc-board.png`（4×/1×/剪影对照）、`game-1x-silhouette.png`（深浅底 1× 与剪影横带）、`anchor-check.png`（握点绿标 / 发射端红标校验图）
- `calibrate.py`：可复现的 2×2 逻辑像素校准与质检脚本
