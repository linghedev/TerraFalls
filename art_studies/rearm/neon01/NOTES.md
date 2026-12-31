# neon01 — 军团武器 `arm` 000–016 重绘交付说明

## 1. 交付范围与完成状态
- **全部 17 件（`arm` 索引 `000`–`016`，`SealWeapon00`–`SealWeapon16`）均已使用内建图像生成工具完成原画并交付最终 2× RGBA 生产贴图**，无任何缺项或占位图。
- 仅写入 `art_studies/rearm/neon01/`，未改动项目源码、其他目录或游戏构建。

## 2. 内建生图工具与分包原画
- **生图工具**：Antigravity 内建 `image-generator`（Nano Banana 模型 `gemini-nano-banana-3`）。
- **风格参考**：`art_studies/plasma-01/PlasmaGun.png`（粗像素体积、深靛黑蓝外描边、三阶金属受光、黄铜小件与高对比发光核心）。
- **布局参考**：使用 `generate2dsprite/scripts/make_layout_guide.py` 生成 3 份横宽安全区参考图（存入 `guides/`），确保每把横向武器独立居中、不触边。
- **5 组同类武器纯品红（`#FF00FF`）横宽原画包**：
  1. `raw/pack1_ranged.png`（2×2 横宽，16:9）：`000` 卡利班等离子大剑炮、`005` 美杜莎伺服重炮、`006` 马库拉格法典复合爆弹枪、`010` 奥林匹亚攻城迫击炮
  2. `raw/pack2_axes_hammers.png`（2×2 横宽，16:9）：`002` 芬里斯霜牙战斧、`003` 泰拉壁垒盾锤、`007` 诺克图恩火龙战锤、`012` 努凯里亚屠夫双锯斧
  3. `raw/pack3_arcane_sonic.png`（2×2 横宽，16:9）：`009` 禁卫谐音音波炮、`013` 巴巴鲁斯瘟疫香炉镰、`014` 普罗斯佩罗星界镰杖、`016` 科尔基斯暗祈权杖
  4. `raw/pack4_blades_glaives.png`（3×1 超宽行，1:1）：`001` 巧高里斯风暴长刀、`004` 圣血羽翼长剑、`011` 诺斯特拉莫恐虐镰戟
  5. `raw/pack5_claws.png`（2×1 宽行，4:3）：`008` 拯救者影袭闪电爪、`015` 克托尼亚矛尖利爪

## 3. 去底分帧参数（`generate2dsprite.py process`）
- Packs 1 / 2 / 4 / 5：
  `--target asset --mode sheet --cell-size 512 --fit-scale 0.92 --align center --component-mode largest --threshold 100 --edge-threshold 150 --trim-border 0 --edge-clean-depth 2 --reject-edge-touch`
- Pack 3（含深紫 `009` 与酒红/红宝石核心 `016`，收紧品红阈值以保护紫/粉琴弦）：
  同上，改用 `--threshold 75 --edge-threshold 120`
- 全部 5 组 17 帧均通过 `--reject-edge-touch` 验收（`edge_touch_frames: []`，每帧均为单一主连通域 `component_count: 1`）。

## 4. 2×2 逻辑像素网格校准与质检
- 校准脚本：`calibrate_weapons.py`（非膨胀直接网格采样，保留三爪缝隙/竖琴弦缝/提手孔/锯齿凹槽负形；厚度感知深靛黑 `#141222` 描边；发光核心独立保留色槽；少量针对性像素微调如 `000` 等离子栅格竖线、`001`/`011`/`016` 细杆连续性、`009` 琴弦分缝；四周统一加 1 逻辑格透明边后严格 2× 最近邻导出）。
- 严格校验命令：`inspect_sprite.py final/NNN.png --pitch 2 --strict`
  - **17 / 17 全部通过**（结果见 `checks/inspect_report.json`）：
    - `mixed_blocks == 0`，`uniform_solid_blocks == solid_blocks`（100% 严格 2×2 同色逻辑格）
    - `partial_alpha == 0`（纯二值透明 0/255）
    - `edges == []`（四周严格留 1 逻辑格 = 2px 透明边）
    - 逻辑长边 `34–37` 格（物理 `68–74px`），单件色数 `12–16` 色
- 视觉检查图：
  - `checks/review_1x_4x_silhouette.png`（1× 原尺寸、纯白剪影、放大最近邻三联对照）
  - `checks/anchors_overlay.png`（绿十字 `grip` / 红十字 `tip` 像素级定位复核）
- 锚点备注：`manifest.json` 坐标单位为**逻辑格（含四周 1 格透明边，左上原点 `[0, 0]`）**。其中 `000` 卡利班等离子大剑炮的 `tip` 标注为上方等离子炮口 `[27, 5]`（前探刺刀尖位于 `[34, 10]`）。
