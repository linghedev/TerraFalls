# `suit-art` 终轮动力甲视觉精修说明（《泰拉沦陷》1.1.0 · B 章）

本轮针对实机静帧 `obj/wrathcheck-nihcphe2/single/stills/03*` 至 `07*`（`03_armor_astartes_donning.png`、`04_jumppack_boost.png`、`05_backpack_dash.png`、`06_backpack_dive.png`、`07_armor_terminator.png`）完成纯渲染层终轮视觉精修。全程严格在现有角色贴图与 `TextureAssets.MagicPixel` 2×2 粗像素几何上实现，零外部新资产、零音频视频新增、零碰撞/操作/时序/伤害/音效/网络改动，未触碰 `PowerArmor.cs`、`ThrusterImpact.cs` 及其他模块文件。

---

## 一、静帧诊断与精修要点

### 1. 喷口与阶梯尾焰（`04_jumppack_boost.png`、`05_backpack_dash.png`）
- **原静帧问题**：旧版尾焰逐段叠加 1px 半透明描边并大幅降透明度（尾段低至 `0.32`），在白昼蓝天背景下与天色混成发灰发暗的断开方格；阿斯塔特 `Thruster.png` 以 `0.94f` 非整数倍缩放，且常态存在常驻蓝点辉光。
- **精修实现（`SuitThrusterArt.DrawThrusterPlumes` + `SuitLayer.DrawAstartesJumpPack`）**：
  - `Thruster.png` 恢复 `1f` 整倍比例以对齐 2×2 物理像素格，移除待机常驻核心辉光，仅在主动喷射（`IsThrusterActive || PackThrust > 0.28f`）时点亮喷口喉部。
  - 尾焰改为**三遍统一轮廓绘制**（冷铁喷口箍 → 连续 2px 暗墨实描边外轮廓 → 高饱和阶梯焰体 → 喷口明芯），消除段间暗缝与白昼泛灰：普通阿斯塔特甲采用**橙金喷流**（暗烬 → 亮橙 → 炽金 → 白热喉芯），终结者重甲采用更宽厚的**青白离子**（深蓝离子 → 电青 → 亮冰青 → 白热离子芯）。
  - 尾焰后段附加少量确定性 2×2 / 4×2 暗描边稀疏火星，按 `Main.ColorOfTheSkies` 自适应昼夜对比，确保白昼锐利、夜间不过曝。

### 2. 双击方向冲刺动势（`05_backpack_dash.png`）
- **原静帧问题**：旧版残影为淡蓝半透明 `16×30` 矩形，在白昼山景前几乎不可见，冲刺方向与爆发速度感偏弱。
- **精修实现（`SuitThrusterArt.DrawDashMomentumWake` + `DrawDashFrontShear`）**：
  - 去除大面积淡蓝半透明色块，改以**短促、高对比的方向性动势尾迹**：沿 `-DashDirection` 绘制 2–3 条暗墨描边的阶梯流线带（普通甲橙金、终结者更宽青白离子）与 1–2 道紧凑肩背轮廓回声折线，并在前缘上下角补两道极简风切高光。
  - 所有大面积尾迹绘制在 `SuitBackThrusterLayer`（角色身后），保持人物甲胄、目镜与持枪轮廓完整清晰。

### 3. 俯冲动压锥与跳跃落差（`06_backpack_dive.png`）
- **原静帧问题**：普通跳仍会触发微弱尾焰，俯冲下落仅在脚底画数个分散 4×4 小点，落地仅有一条 4px 细黄线，与普通跳跃的视觉落差与落地冲击感严重不足。
- **精修实现（`SuitThrusterArt.DrawDiveBackSlipstream`、`DrawDivePressureCone`、`DrawSlamImpactBack`、`DrawSlamImpactFront`）**：
  - **普通跳跃留白**：喷流阈值提高至 `IsThrusterActive || PackThrust > 0.28f`，普通跳跃保持干净甲胄，二段跳/冲刺/俯冲立即拉开动作层级。
  - **俯冲前摇与下落动压锥**：前摇（`Telegraph`）在靴底呈现向内收紧的暗描边锁止箭纹（蓄势 → 点亮）；下落（`Descending`）在身后爆发强力向上双喷流与两侧纵向高速风切线，靴底包裹两遍统一暗描边的 **2×2 阶梯动压 V 锥** 与紧凑白热滞止尖端，严格停留在膝下不遮挡人物主体与落点。
  - **短时落地冲击（`SlamImpactFlash` 14 帧内自然收束）**：
    - 前层（靴底接触线）：前 6 帧短时**接触白热芯**（暗墨底座 + 橙金/电青环 + 紧凑白热核）与低矮贴地冲击环前唇，第 6 帧起彻底收敛无残留过曝，不遮敌怪血条与落点。
    - 后层（人物身后）：**两侧向上叉开的阶梯余波翼**（~38° 朝外上挑，暗描边 + 橙金/青白芯）、透视压扁的**地面冲击环后弧**，以及 4–6 枚暗描边 2×2/4×4 **地面碎石块**沿抛物线向左右两侧抛飞。
    - 整体尺度控制在低矮近地范围（地面环半径 `54–70px`、叉开余波 `42–54px`），与顶级轨道打击（`±76px` 破云通天光柱）保持清晰战斗等级差距。

### 4. 终结者重型轮廓、冷雾与目镜收敛（`03_armor_astartes_donning.png`、`07_armor_terminator.png`）
- **终结者重甲背甲（`SuitThrusterArt.DrawTerminatorDorsalPack`）**：加宽加厚骨金/冷铁背甲主壳，增设上拱背兜、暗金哥特饰带、冷铁侧翼、双排气烟囱与厚重双离子喷口，所有子件随 `PackPitch` 整体刚性旋转；待机时反应堆百叶窗呈暗冷铁色**无常驻辉光**，仅在喷射/泄压时点亮青白离子；铁光环就绪时呈现暗描边暗金实体光环背饰与单颗 2×2 冰青徽石，去除常驻荧光晕染。
- **冷雾与目镜**：将 `03`/`07` 中飘浮的半透明大方块冷雾改为暗边收束的 2×2 阶梯喷雾束；收紧 `SuitVisorLayer` 点亮眩光横向延伸长度（`+6..8px`），保留目镜辨识度并杜绝长条贴纸感与过曝。

---

## 二、性能、重力/朝向与减闪约束

- **零每帧分配与节制 `DrawData`**：全部通过值类型直接写入 `PlayerDrawSet.DrawDataCache`，待机状态阿斯塔特 3 个 / 终结者约 14 个 `DrawData`，高强度机动/落地峰值控制在 ~48–57 个（减闪模式 ~28–34 个）。
- **重力与朝向完备**：统一使用 `GroundScreenPos` 与 `gravDir` / `direction` 计算靴底、动压锥、冲击环、碎石抛物线、背甲倾角与目镜坐标，倒置重力与左右转身均对齐无错位。
- **减闪与回滚**：严格读取 `BattleEffects.Reduced` 与 `BattleEffects.Flash`（减闪时减少阶梯段数、流线道数、火星与碎石数并压低白热芯峰值，取消 30Hz 机械抖动与目镜十字尖峰）；保留 `PowerArmor.ClassicMode` 一键回退能力与 `Main.dedServ` 零客户端绘制守卫。

---

## 三、涉及文件与构建校验

### 涉及文件（严格限定范围）
- 修改：`Warhammer40kMod/Common/Graphics/SuitLayer.cs`
- 新增：`Warhammer40kMod/Common/Graphics/SuitThrusterArt.cs`
- 新增说明：`production/EmperorsWrath/suit-art.md`

### 隔离构建与内容校验结果
执行 `python3 -B tools/build_local.py && python3 -B tools/check_content.py`：
- `Compilation finished with 0 errors and 0 warnings`
- 产物：`5b8683086a41975e6ba39a12368ba66d05bfdd993527f7363d00a6b3c083ebec`（`obj/release-jaww9ra9/save/Mods/Warhammer40kMod.tmod`）
- `PASS  707 matched English and Chinese keys, 60 item names, 26 NPC names.`
- `PASS  132 binary-alpha PNGs on the 2px grid. 231 frames on 28 vertical sheets.`
- `PASS  35 PCM effects and 4 Vorbis tracks.`
