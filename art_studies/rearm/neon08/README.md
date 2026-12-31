# `art_studies/rearm/neon08` — arm 094–109 独立重绘交付

## 交付状态
- **范围**：`arm` 索引 `094–109` 共 **16 件**（全部完成生图、去底分格、2×2 逻辑像素校准与严格质检，**0 件缺失/未生成**）。
- **生图工具**：Antigravity 内建生图模型 `image-generator`（Nano Banana），参考 `art_studies/plasma-01/PlasmaGun.png`（材质与色块语言）及 `prompts/layout-2x2-wide.png`（16:9 横宽 2×2 布局引导），生成 4 张纯品红 `#FF00FF` 原始位图（每张 `1344×756`），完整保留原始 `.jpg` 与无损 `.png`。
- **后处理与校准**：
  1. 严格运行 `/Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process` 去底分格（4 组 16 件均 `component_count=1`、`edge_touch=False`）。
  2. 基于去底后的 Nano Banana 原稿进行确定性 2×2 逻辑像素校准：保留源图负形、深靛闭合外描边 `#141222`、每件 10–16 扁平色、二值透明（`0/255`）、四周精确 1 逻辑格（2px）透明安全区、逻辑长边 31–37 格（物理 62–74px），并对下采样中容易糊掉的链锯齿、等离子线圈竖肋、热熔散热孔与激光枪红镜做小范围像素级保真微调。
  3. 全部 16 件已通过 `/Users/linghe/.codex/skills/terraria-sprite-workflow/scripts/inspect_sprite.py --pitch 2 --strict` 严格校验（`mixed_blocks=0`、`partial_alpha=0`、`edges=[]`）。

## 目录结构
- `final/094.png` – `final/109.png`：16 件最终透明生产 RGBA PNG（严格 2×2 同色逻辑像素）。
- `manifest.json`：按索引 `94–109` 顺序排列的 16 项对象数组，包含 `index`、`grip:[x,y]`、`tip:[x,y]`（逻辑格单位，含边缘 1 格透明安全区，左上角 `[0,0]` 原点）及尺寸与色数信息。
- `raw/`：4 组 Nano Banana 原始纯品红位图（`*_raw.jpg` 原档及 `*_raw.png`）。
- `prompts/`：4 组逐件手写英文提示词（`pack01_blades.txt`、`pack02_heavy_staves.txt`、`pack03_imperial_guns.txt`、`pack04_exotic_guns.txt`）与 `layout-2x2-wide.png`。
- `processed/`：4 组 `generate2dsprite.py process` 完整输出（含 `raw-sheet-clean.png`、`sheet-transparent.png`、`weapon-*.png`、`pipeline-meta.json`）。
- `pipeline_params.json`：完整可复现分帧与像素校准参数。
- `qc/`：`review_1x.png`（1× 实机尺寸）、`review_4x.png`（4× 最近邻放大）、`review_silhouette.png`（4× 纯剪影）、`review_anchors_4x.png`（4× 握点/尖端锚点核对图）及 `inspect_report.json`（16 件严格质检报告）。
