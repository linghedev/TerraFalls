# `engine-art` 视觉精修交接文档（《泰拉沦陷》1.1.0 · B 章）

本轮针对实机静帧（`18_support_orbital_strike.png`、`17_support_orbital_charge.png`、`13_walker_knight.png`、`12_walker_dreadnought.png`、`16_support_orbital_mark.png`）发现的两类核心视觉问题完成纯渲染路径精修：**轨道打击视觉尺度与定向质量感重塑**，以及 **机甲控制面板与支援读数的暗金冷铁重排与 `UIScale` 坐标修正**。全程零外部素材、零碰撞/伤害/定位/输入/联网/时序改动、零触碰军团徽章及他人文件。

---

## 一、静帧诊断与改进对照

### 1. 轨道打击（`17_support_orbital_charge.png` & `18_support_orbital_strike.png`）
- **原静帧问题**：
  - 主光束由四条等宽平行实心矩形色块（外鞘 / DeepSkyBlue / Cyan / White）直通屏幕顶部构成，缺少冲破云层的纵深层次、不规则边缘轮廓与自上而下的定向压迫质量感。
  - 聚能阶段（`Age 85..119`）的收敛电弧为 6 条刚硬直线段，高空仅悬浮两枚空心椭圆，缺乏云底氛围承托。
  - 落地瞬间叠加了每帧 7 个、尺寸 `1.65f` 的原版 `DustID.Electric` 噪点，遮挡中心敌怪与伤害跳字且缺少利落的接地喷溅与收束余辉。
- **精修实现（新增 `Warhammer40kMod/Common/Graphics/OrbitalLanceRenderer.cs` + `Inbound.cs` 纯渲染接入 + `EngineVisuals.cs` 焦痕细化）**：
  1. **有层次的云底光晕与可读天空裂痕（前后两层纵深）**：
     - 依据视口顶边与缩放比（`Main.GameViewMatrix.Zoom.Y`）动态将云底裂口定位在视口上方云层带（`deckY ≈ viewTopY + 62px`，并受地表与轨道高度钳制），确保 1280×720 及高分屏均清晰可读。
     - **后层（`DrawCloudDeckBack`）**：5 层 2×2 像素台阶状深蓝风暴云底压暗（日间强对比锚定轮廓，夜间自动降暗）+ 3 档叠加态云底反光（冷蓝散射 → 电青离子边 → 裂口炽白/暖金唇边）+ 锯齿状深蓝描边天空裂痕（漏斗形自云端向裂口收拢）。
     - **前层（`DrawCloudDeckFront`）**：在主束顶端之后绘制翻卷云唇、透视压扁的破云喉环与横向阶梯像素云底闪电分叉，使光柱真实呈现**冲破云层向下倾泻**的遮挡关系。
  2. **聚能阶段（`Age 85..119`）**：
     - 完整保留 `±76px`（`SupportPulse.OrbitalHalfWidth`）红线走廊、下行警告箭纹、金色地面角标与收缩准星。
     - 天空裂痕随聚能进度从窄缝撕开，原刚性直线段改为 2×2 像素阶梯状向心电浆须，最后 7 帧（`Age 113..119`）增加一道自裂口急速下坠至地面的压缩光环，准确预告击发瞬间。
  3. **主束边缘不规则轮廓与定向质量感（`Age 120..170`）**：
     - 击发首 3 帧（`Age 120..122`）光柱前锋自裂口高速贯地，随后将可见光柱按 `14px` 纵向像素切片（全 2×2 对齐）渲染，彻底消除平行实心矩形块。
     - 每层切片具备**喉口外扩 → 中段收紧 → 落地压缩外扩**的质量包络，叠加每秒高速下行的 **马赫压缩波节（26 px/tick）**，左右边缘采用独立多频 2px 阶梯扰动（主体均宽 `0.70..0.84 × ±76px`，扰动后自然起伏且严格落于 `±76px` 实际伤害盒内，无平直裁切硬边与伤害区歧义）。
     - 遵循 Terraria 实心深描边 + 3 档明暗：外层呼吸式叠加蓝光鞘 → `2–4px` 深钴蓝锯齿外轮廓（确保白昼蓝天下的高可读性）→ 湛蓝/电青双层错位主体 → 仅在马赫波峰处闪耀的狭窄冰白核心脊线（避免全屏泛白）。
  4. **断续高速纵向流光**：
     - 在 `±72px` 内布设 10 条（减闪 5 条）高速下行（`28..50 px/tick`）断续像素流光，每条流光底部带 `4×6px` 炽白液滴前锋，**即便在静态截图中也能一眼读出极速向下的冲击方向**；配合 3 道下行透视马赫环增强纵向尺度感。
  5. **接地短促喷溅与后续余辉**：
     - 落地处收敛原版杂乱 `DustID.Electric`（7/帧 scale 1.65 → 2/帧 scale 1.15 外向肩部火花，首发粒子 44 → 24），以 2×2 像素几何绘制 10 道短促高频（6–9 帧循环）斜向抛射喷溅鳍片、10 帧贴地低矮水平冲击波环、紧凑马赫接地冠及 `±76px` 暗金地面边界刻度。
     - 收束余辉阶段（`Age 170..224`）：主束 22 帧内急剧收细，转为自上而下消散的深边残余电离丝、缓慢闭合的天空裂口，以及 `±76px` 地表青转橙余热裂隙与升腾热浪丝；`EngineVisualsSystem` 焦痕同步升级为 2×2 阶梯焦坑与 3 段冷却余烬裂纹。

### 2. 机甲操作面板与支援读数（`13_walker_knight.png`、`12_walker_dreadnought.png`、`18_support_orbital_strike.png`）
- **原静帧根因诊断**：
  - 在 `LegacyGameInterfaceLayer(..., InterfaceScaleType.UI)` 中，tModLoader 的 `PlayerInput.SetZoom_UI()` **已将 `Main.screenWidth / Main.screenHeight` 按 `Main.UIScale` 预缩放并绑定了 `Main.UIScaleMatrix`**。原代码再次执行 `(int)(Main.screenWidth / Main.UIScale)` 导致**双重除缩放**：在 1280×720（`UIScale ≈ 1.135`）下，原本应贴右下角的面板被拉偏至物理像素 `(792..1100, 454..553)`，加之 `y = uiH - 160` 过高且面板偏大（`276×94`），正好压死准星旁的敌怪悬停提示（`死亡守卫瘟疫战士: 19540/20000`）。
- **精修实现（`Warhammer40kMod/Common/Graphics/WalkerLayer.cs` -> `SupportView.DrawHud` + `SupportHudChrome`）**：
  - **修正 `UIScale` 坐标**：直接使用 `InterfaceScaleType.UI` 下已换算的 `Main.screenWidth` / `Main.screenHeight`，并按窄屏阈值（`< 1080` → `0.94f`，`< 960` → `0.88f`）自适配缩放。
  - **暗金冷铁精致重构（零外部依赖 / 零外部贴图）**：内置 2×2 像素对齐的 `SupportHudChrome`（2px 切角暗墨外描边、三档暗金金属边框、冷铁内凹底板、四角铆钉、居中顶槽饰条、内凹三档能量条与 8×8 像素机甲/准星/电台微图标）。
  - **显著瘦身与右下贴角避让**：
    - 机甲面板缩减为 `218×68`（较旧版 `276×94` 面积减少 37%），紧凑排布「微图标 + 机甲名与倒计时 | 右键特技状态小标签」「带右键耗电刻度的反应堆/电量条」「细热力/散热条」「金属分隔线 + 简明操作提示」。
    - 轨道待确认框缩减为 `212×38`（含准星图标与 6px 倒计时条）；支援/整备冷却条缩减为 `198×30`。
    - 锚定右下角 `margin = 16`：在 1280×720（`UIScale = 1.0` 至 `1.25`）下位于物理底部暗区（`UIScale ≈ 1.135` 时落在物理 `x = 1012..1260, y = 624..701`），距敌怪悬停提示 > 150px、距中下 Boss 血条右缘留足空隙；仅在极窄屏或超高 `UIScale` 且存在活跃 Boss 血条时优先微缩宽度或干净上移避开 Boss 血条与 `CommandBar`。
  - **边界遵守**：未改动 `DoctrineUI.cs` 等军团徽章文件（机甲态徽章隐藏由对应模块负责）。

---

## 二、日夜、减闪、预算与可回滚设计

- **日夜自适应**：通过 `Main.ColorOfTheSkies` 计算天空亮度 `nightFactor`；白昼强化深蓝风暴云底与光柱深钴描边以防蓝天吞轮廓，夜间柔和压暗层并收束叠加辉光避免刺眼。
- **减闪兼容（`BattleEffects.Reduced` / `BattleEffects.Flash`）**：开启减闪时自动降低叠加辉光倍率、关闭云底高频分叉闪电与高频抖动、流光车道减半（`10 → 5`）、喷溅鳍片减少（`10 → 6`）、白炽核心透明度上限收紧，杜绝持续白屏或频闪。
- **性能与零分配预算**：`OrbitalLanceRenderer` 与 `SupportHudChrome` 全程零每帧堆分配（无临时集合/纹理创建），全部复用单张 `TextureAssets.MagicPixel`，不触发额外 `SpriteBatch.End()/Begin()` 切换；轨道主束单帧绘制量控制在约 ~350–400 个 `MagicPixel` 精灵（减闪模式约 ~220 个），且全路径受客户端上下文保护。
- **一键回滚开关**：保留 `EngineEffects.LegacyEffects`，置 `true` 时 `Inbound.DrawLance()` 立即回退至旧版几何光柱。

---

## 三、涉及文件清单

- **新增独占渲染文件**：
  - `Warhammer40kMod/Common/Graphics/OrbitalLanceRenderer.cs`
- **修改的独占渲染文件**：
  - `Warhammer40kMod/Content/Projectiles/Inbound.cs`（仅修改 `DrawLance()` 入口委托及 `!Main.dedServ` 下过密原版电火花粒子密度，未改任何碰撞/伤害/定位/输入/联网/时序逻辑）
  - `Warhammer40kMod/Common/Graphics/EngineVisuals.cs`（仅细化 `ScorchMark` 焦痕与冷却裂隙像素绘制）
  - `Warhammer40kMod/Common/Graphics/WalkerLayer.cs`（仅重构 `SupportView.DrawHud()` 布局、暗金冷铁皮肤与 `UIScale` 适配，未改机甲动作/逻辑）
- **新增交接文档**：
  - `production/EmperorsWrath/engine-art.md`
- **未改动确认**：未触碰任何 `.hjson` 本地化文件、`WalkerPilot.cs`、`SupportWeapons.cs`、`SupportOrders.cs`、`FieldOrders.cs`、`DoctrineUI.cs` 及其他模块文件。

---

## 四、隔离构建与内容校验结果

```bash
python3 -B tools/build_local.py && python3 -B tools/check_content.py
```

- **隔离编译**：`Compilation finished with 0 errors and 0 warnings`
- **产物校验**：`a0d19537bec85ad2ac175e845a9b1d1c5fa4d131a8cab66fca94af23b57e31f1`（`obj/release-atnpiis8/save/Mods/Warhammer40kMod.tmod`）
- **内容检查**：
  - `PASS  698 matched English and Chinese keys, 60 item names, 26 NPC names.`
  - `PASS  132 binary-alpha PNGs on the 2px grid. 231 frames on 28 vertical sheets.`
  - `PASS  35 PCM effects and 4 Vorbis tracks.`

---

## 五、整合实测对照建议

1. **1280×720（默认 `UIScale` 与 `1.0` / `1.25`）机甲实测**：对比原 `12_walker_dreadnought.png` 与 `13_walker_knight.png`，确认右下角暗金冷铁面板紧贴右下边缘、完全离开敌怪悬停提示文字与准星区域，且不与中下 Boss 血条碰撞。
2. **轨道打击四拍与日夜/减闪对照**：对比原 `16/17/18_support_orbital_*.png`，核对聚能期 `±76px` 红线精确对齐、云底光晕与天空裂痕的破云层次、主束不规则锯齿外廓与下行液滴流光、接地短促喷溅与余辉焦痕，以及夜间与 `ReduceFlashes = true` 下的柔和可读表现。
