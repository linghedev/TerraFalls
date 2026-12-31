# 巢心母体（BroodheartMatriarch）原创 Boss 像素美术完整 8 帧交付说明

## 1. 交付总览与来源说明

**全部 8 帧（`00`–`07`）均已使用内建生图模型出图、实际运行 `generate2dsprite.py process` 去底分帧、共享 22 色主色板校准并通过严格 `2×2` 质检**，无程序/SVG 代绘原画。仅写入 `art_studies/rearm/boss-brood/`，未改动游戏代码、发布包、其他美术或存档。

| 批次 | 帧号与动作 | 原画来源（均来自内建生图模型） | 原始分辨率 | 交付物 |
| --- | --- | --- | --- | --- |
| **Sheet 1（2×2）** | `00` 平稳悬浮、`01` 呼吸鼓腹、`02` 收爪蓄力、`03` 突袭张爪 | **设计子代理**调用内建 `gemini-nano-banana-3` 生成（首试 HTTP 503，按规单次重试成功），参考 `boss-ref/campaign.png` 风格与 `guides/2x2-layout-guide.png` 布局 | `1024×1024`（每格 `512×512`，原生 `4×4` 像素节距） | `raw/sheet1.png`（原档 `raw/sheet1_orig.jpg`）、`prompts/sheet1.txt`、`processed/sheet1/`、`clean/00.png..03.png`、`final/00.png..03.png` |
| **Sheet 2（2×2）** | `04` 喷吐、`05` 露出巢心、`06` 侧身痛击、`07` 崩溃收拢 | **父线程**使用内建 `image_gen` 严格按已保存的 `prompts/sheet2.txt` 与 `raw/sheet1.png` 身份参考补齐（在设计子代理遭遇 HTTP 503 汇报后补齐） | `1254×1254`（每格 `627×627`，解剖缩放约 Sheet 1 的 `1.152×`） | `raw/sheet2.png`、`prompts/sheet2.txt`、`processed/sheet2/`、`clean/04.png..07.png`、`final/04.png..07.png` |

---

## 2. 生物设计与风格校准要点

参考同场合格 Boss [campaign.png](file:///Users/linghe/project/terraria/art_studies/rearm/boss-ref/campaign.png) 的粗像素颗粒、深色闭合外轮廓与三至四阶明暗体积，同时对照 [BroodheartArt.cs](file:///Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Broodheart/BroodheartArt.cs) 与 [BroodheartMatriarch.cs](file:///Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Broodheart/BroodheartMatriarch.cs) 的战斗阶段，彻底摆脱旧版紫色积木块与方腹小虫，塑造原创**庞大悬空异形巢母**：

1. **视角与整体结构**：3/4 侧面朝右，悬空驼背捕食体态，非对称生物轮廓；厚重重叠的黑紫与靛紫背甲逐层覆脊，腹下垂挂强健暗酒红根须与弯曲节肢支撑腿。
2. **三大视觉要点**：
   - **头**：压低覆额的棱纹紫甲头冠、象牙白颅骨利齿颚部、高对比亮黄绿小眼（`04` 喷吐帧颚内同步保留高对比毒绿喉光）。
   - **爪**：左右两侧宽大弯曲的象牙白骨镰爪，3/4 透视错落向前下方勾抱，蓄力回收、突袭猛劈、暴露大张、受击上扬、崩溃内拢动作层次鲜明。
   - **巢心**：肋骨与腹下小节肢抱托醒目的猩红至玫瑰粉凸节肉质巢心囊体，`01` 呼吸鼓胀、`05` 腹肢大张完全暴露弱点、`07` 坍缩收暗。
3. **无杂物约束**：纯平品红 `#FF00FF` 底出图，无图标底板、背景、粒子光雾、文字与地面投影。

---

## 3. 动作顺序与游戏状态映射（`00`–`07`）

| 帧号 | 中文动作 | 英文代号 | 对应 `BroodheartMatriarch` 状态 | 透明原尺寸 | 终稿 `208×192` |
| --- | --- | --- | --- | --- | --- |
| `00` | 平稳悬浮 | Calm Hover Idle | `StepIdle`（常驻悬浮 A） | `clean/00.png` (`512×512`) | `final/00.png` |
| `01` | 呼吸鼓腹 | Breathing Sac Swell | `StepIdle`（常驻呼吸 B / 囊体搏动） | `clean/01.png` (`512×512`) | `final/01.png` |
| `02` | 收爪蓄力 | Coiling Claw Wind-up | `StepTelegraph`（突袭/鞭击前摇蓄力） | `clean/02.png` (`512×512`) | `final/02.png` |
| `03` | 突袭张爪 | Lunge Strike Slash | `StepStrike`（洞窟突袭 / 镰爪横劈） | `clean/03.png` (`512×512`) | `final/03.png` |
| `04` | 喷吐 | Spore Spit Barrage | `StepStrike`（孢子齐射张颚喷吐） | `clean/04.png` (`627×627`) | `final/04.png` |
| `05` | 露出巢心 | Exposed Broodheart | `StepSiphon` / `StepExposed`（腹肢大张暴露巢心） | `clean/05.png` (`627×627`) | `final/05.png` |
| `06` | 侧身痛击 | Sideways Hit Recoil | `StepTransition` / 受击硬直后仰 | `clean/06.png` (`627×627`) | `final/06.png` |
| `07` | 崩溃收拢 | Collapse Curl | `StepDying`（2.5 秒坍缩死亡蜷曲） | `clean/07.png` (`627×627`) | `final/07.png` |

---

## 4. 技能分帧与校准参数（均可复现）

### 4.1 实际运行的 `generate2dsprite.py process` 命令
- **Sheet 1**（`processed/sheet1/pipeline-meta.json`）：
  ```sh
  python3 /Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process \
    --input /Users/linghe/project/terraria/art_studies/rearm/boss-brood/raw/sheet1.png \
    --output-dir /Users/linghe/project/terraria/art_studies/rearm/boss-brood/processed/sheet1 \
    --target creature --mode actions --rows 2 --cols 2 --cell-size 512 --label-prefix brood \
    --fit-scale 0.90 --align center --shared-scale --component-mode largest \
    --threshold 65 --edge-threshold 115 --trim-border 0 --edge-clean-depth 2 \
    --component-padding 0 --min-component-area 20 --edge-touch-margin 0 --reject-edge-touch \
    --duration 260 --prompt-file /Users/linghe/project/terraria/art_studies/rearm/boss-brood/prompts/sheet1.txt
  ```
- **Sheet 2**（`processed/sheet2/pipeline-meta.json`）：
  ```sh
  python3 /Users/linghe/.codex/skills/generate2dsprite/scripts/generate2dsprite.py process \
    --input /Users/linghe/project/terraria/art_studies/rearm/boss-brood/raw/sheet2.png \
    --output-dir /Users/linghe/project/terraria/art_studies/rearm/boss-brood/processed/sheet2 \
    --target creature --mode actions --rows 2 --cols 2 --cell-size 627 --label-prefix brood2 \
    --fit-scale 0.90 --align center --shared-scale --component-mode largest \
    --threshold 65 --edge-threshold 115 --trim-border 0 --edge-clean-depth 2 \
    --component-padding 0 --min-component-area 20 --edge-touch-margin 0 --reject-edge-touch \
    --duration 260 --prompt-file /Users/linghe/project/terraria/art_studies/rearm/boss-brood/prompts/sheet2.txt
  ```
- 两批共 8 帧全部通过 `--reject-edge-touch`（`edge_touch_frames: []`，每帧 `component_count: 1`）。

### 4.2 统一尺度、锚定与低色像素修整（`calibrate_broodheart.py`）
- **跨图体积一致**：Sheet 1 按 `0.18625`（从 `128×128` 还原网格 `×0.745`），Sheet 2 依据背甲解剖面积比 `1.152×` 按 `0.1617` 映射到同一 `104×96` 逻辑网格，保证 8 帧头颅、背甲与躯干体积无缝一致。
- **胸腹锚定 `(104, 96)`**：8 帧统一将胸腹交界核心（肋胸下缘与巢心上缘之间）对齐到物理 `(104, 96)`（逻辑 `(52, 48)`）。
- **共享 22 色主色板**：1 深紫黑墨线 `#100A1A` + 5 黑紫/靛紫背甲 + 5 象牙骨 + 3 暗酒红腹肉根须 + 5 猩红粉巢心 + 3 亮黄绿眼/喉光；CIE Lab 感知映射 + 保护细根须与尖爪的非破坏性外轮廓闭合 + 孤立噪点及骨尖品红杂边微修，严格 `2×2` 最近邻导出 `208×192` 二值透明 PNG。

---

## 5. 严格质检汇总（`inspect_sprite.py --pitch 2 --strict` 8/8 全通过）

详见 [inspect_report.json](file:///Users/linghe/project/terraria/art_studies/rearm/boss-brood/checks/inspect_report.json) 与 [manifest.json](file:///Users/linghe/project/terraria/art_studies/rearm/boss-brood/manifest.json)：

| 帧 | 来源批次 | 物理画布 | 可见尺寸 | 物理 BBox | 四周留白 (L,T,R,B) | 胸腹锚点 | 色数 | `mixed_blocks` | `partial_alpha` | `edges` |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `final/00.png` | Sheet 1 | `208×192` | `140×154` | `[36, 20, 176, 174]` | `(36, 20, 32, 18)` | `(104, 96)` | `20` | `0` | `0` | `[]` |
| `final/01.png` | Sheet 1 | `208×192` | `144×158` | `[38, 18, 182, 176]` | `(38, 18, 26, 16)` | `(104, 96)` | `20` | `0` | `0` | `[]` |
| `final/02.png` | Sheet 1 | `208×192` | `148×154` | `[36, 22, 184, 176]` | `(36, 22, 24, 16)` | `(104, 96)` | `21` | `0` | `0` | `[]` |
| `final/03.png` | Sheet 1 | `208×192` | `176×154` | `[18, 18, 194, 172]` | `(18, 18, 14, 20)` | `(104, 96)` | `20` | `0` | `0` | `[]` |
| `final/04.png` | Sheet 2 | `208×192` | `154×154` | `[32, 20, 186, 174]` | `(32, 20, 22, 18)` | `(104, 96)` | `21` | `0` | `0` | `[]` |
| `final/05.png` | Sheet 2 | `208×192` | `174×154` | `[24, 18, 198, 172]` | `(24, 18, 10, 20)` | `(104, 96)` | `20` | `0` | `0` | `[]` |
| `final/06.png` | Sheet 2 | `208×192` | `154×164` | `[28, 12, 182, 176]` | `(28, 12, 26, 16)` | `(104, 96)` | `20` | `0` | `0` | `[]` |
| `final/07.png` | Sheet 2 | `208×192` | `132×144` | `[42, 26, 174, 170]` | `(42, 26, 34, 22)` | `(104, 96)` | `18` | `0` | `0` | `[]` |

- **全套共享色数**：`22` 色，单帧 `18–21` 色（严格满足 `18–27` 色规范）。
- **体积与留白**：可见包络稳定在 `~176×154` 量级，四周均留 `≥10px` 透明安全边，零裁边。
- **质检可视化**：
  - `checks/review_1x_2x_silhouette.png`（全 8 帧 1× 原尺寸、纯白剪影、2× 最近邻三联）
  - `checks/anchor_overlay.png`（全 8 帧 `(104, 96)` 青色胸腹锚点十字 + 黄色可见框复核）
  - `checks/detail_3x_closeup.png` & `checks/detail_sheet2_3x_closeup.png`（Sheet 1 与 Sheet 2 三倍近距像素工艺复核）
  - `checks/campaign_compare.png`（与 `boss-ref/campaign.png` 同逻辑像素倍率并排风格/体积对照）
  - `checks/palette_swatches.png`（共享 22 色色板色卡）
  - `checks/preview_animation.gif`（全 8 帧连播预览）
