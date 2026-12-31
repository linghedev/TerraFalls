# 《泰拉沦陷》1.1.0 · 背包俯冲砸地实机视觉润色（Thruster Slam Art）

本轮针对 B 章 1.1.0 实机静帧 [06a_dive_descent.png](/Users/linghe/project/terraria/obj/wrathcheck-fnpgrx4f/single/stills/06a_dive_descent.png) 与 [06b_dive_impact.png](/Users/linghe/project/terraria/obj/wrathcheck-fnpgrx4f/single/stills/06b_dive_impact.png) 的复核（对照 [10b_arsenal_impact.png](/Users/linghe/project/terraria/obj/wrathcheck-fnpgrx4f/single/stills/10b_arsenal_impact.png) 雷霆战锤与 [18_support_orbital_strike.png](/Users/linghe/project/terraria/obj/wrathcheck-fnpgrx4f/single/stills/18_support_orbital_strike.png) 轨道打击），仅对砸地弹幕渲染进行纯客户端视觉润色，不改动任何 AI、碰撞、伤害、时长、动画状态、网络或输入逻辑。

---

## 一、实机问题定位

1. **图层遮挡与原弹幕过细**：`SuitThrusterArt` 绘制在玩家层（被群聚的瘟疫战士挡住），而在 NPC 之前可见的 `ThrusterSlamWave` 与 `ThrusterGroundRipple` 原先只绘制了 18 个分散的 `4×4` 虚线点半圆和 3 根 `4px` 细竖条。
2. **第 2–8 帧读图不足**：在 `06b_dive_impact.png` 的真实命中帧，伤害数字已正常跳出，但落地视觉淹没在敌群与草皮之间，缺少“从脚底向两侧轰开”的冲击厚度与方向感。

---

## 二、涉及文件（严格限定范围）

| 文件 | 变更性质 | 说明 |
| --- | --- | --- |
| [ThrusterSlamArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/ThrusterSlamArt.cs) | 新增 | 纯客户端 2×2 粗像素砸地弹幕渲染器（`DrawSlamWave`、`DrawGroundRipple`），零每帧分配、专服守卫、昼夜自适应与减闪合规 |
| [ThrusterImpact.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/ThrusterImpact.cs) | 仅改 `ThrusterSlamWave.PreDraw` 与 `ThrusterGroundRipple.PreDraw` | 接入 `ThrusterSlamArt`；`ThrusterDashWake` 及所有 AI/碰撞/时长/伤害/同步代码保持原样 |
| [slam-art.md](/Users/linghe/project/terraria/production/EmperorsWrath/slam-art.md) | 新增 | 本轮视觉设计与验收记录 |

---

## 三、视觉设计与判定对齐

整体遵循 Terraria 2×2 世界像素格对齐、画家顺序四遍绘制（统一深墨外轮廓 → 暗部基色 → 饱和主色 → 2px 阶梯高光/亮芯），彻底杜绝半透明圆圈、满屏粒子、常驻闪光、大平方块和细长条，且在中心留白保证主角与敌怪主体清晰可读：

1. **配色分化（普通阿斯塔特 vs 终结者重甲）**
   - **普通阿斯塔特（`!Heavy`）**：热焰橙金（深哥特墨边 `#130F1D` → 暗烬红 `#AC3414` → 炽橙 `#F28024` → 帝皇金 `#FFD45C` → 短促白金高光 `#FFF6D0`），浪脊附带后卷阶梯火舌。
   - **终结者重甲（`Heavy`）**：冰青离子（深冷靛墨边 `#101426` → 深钴蓝 `#185CB6` → 电冰青 `#2CBAF2` → 霜白青 `#94F4FF` → 短促离子白芯 `#ECFEFF`），浪脊与地面波峰附带前劈阶梯电弧齿。
2. **`ThrusterSlamWave`（主砸地波，第 2–8 帧爆发最强，第 9–15 帧干脆衰减）**
   - **草皮贴地裂隙底座**：锚定在真实地面 `Projectile.Center.Y + 10f`，仅沿草皮表面左右裂开至 `≤ 0.80 × MaxRadius`，不向地下画半圆，第 1–5 帧保留 2px 紧贴靴底的短促热缝，第 9–13 帧冷却收束。
   - **脚底向两侧扫开的厚实浪冠（中心镂空）**：每侧 8 阶 2×2 连续卷浪轮廓（前缘抬唇钩卷、中段厚实隆起、后缘压暗），外缘在第 2–8 帧迅速扫至 `0.52–0.94 × MaxRadius`（严守既有命中半径 `104–136px` / `142–180px`），内缘同步向外镂空（`12–16px` 起步并持续外推），不糊住主角胸甲头盔与中轴敌人；第 9–12 帧后缘逐阶断开衰减。
   - **斜向喷射气流（突破敌群轮廓线）**：从脚底两侧向斜上方（约 30° 宽扫主喷流 + 非减闪模式 52° 上挑副喷流）射出连续 2×2 阶梯锥形喷流与前导火星/电粒，高度控制在 `~44–62px` 左右——刚好越过瘟疫战士肩头形成醒目 V 字冲击冠，同时远低于轨道打击的通天光柱。
   - **地面破碎飞散**：按确定性抛物线与单次低弹跳向左右崩出深描边不规则 2×2 石板/碎石块（前 6 帧承接橙金/冰青反光高光，随后转冷灰并收缩消散）及低矮草皮尘簇。
3. **`ThrusterGroundRipple`（两侧贴地推进余波）**
   - 取代旧版 3 根 4px 细竖条，重塑为**贴地前倾破浪鳍（6 阶统一描边轮廓）**：紧贴 `Projectile.Bottom` 真实地形高度，浪峰高度严格匹配碰撞高度（普通 `~28–31px ≤ 34f`、终结者 `~38–42px ≤ 46f`），前缘 2px 阶梯亮刃、底部贴地灼痕/霜轨、后跟翻起 1–2 枚小碎石。
   - 早期帧按行进帧数收紧尾长，避免刚出生时反向越过落点中心；最后 6–7 帧平滑压低并断开收尾。

---

## 四、性能、无障碍与隔离编译验证

- **零每帧堆分配 & 低开销**：全部基于 `TextureAssets.MagicPixel.Value`、局部值类型与 `stackalloc` 栈缓冲，无新贴图/音频资产；单次俯冲命中自动合批为极少数 `SpriteBatch` 批次。
- **专服安全**：`PreDraw` 与 `ThrusterSlamArt` 入口均以 `Main.dedServ` 守卫，专服零绘制。
- **减闪合规（`BattleEffects.Reduced` & `BattleEffects.Flash`）**：
  - 开启减闪后白热芯向橙金/冰青柔和收敛并按 `BattleEffects.Flash` 压低亮芯倍率；
  - 斜向喷流收束为单主喷流、碎石与浪脊饰件减半、关闭地面余波 2px 跳动，同时保留深墨外轮廓与主体浪形辨识度。
- **隔离编译验证**：执行 `python3 -B tools/build_local.py` 通过，`Compilation finished with 0 errors and 0 warnings`，产物 SHA-256：`b48573a85ccc11605f15cc1f998c7abcbe79da5c187ee7083d8688a0caf56518`（`obj/release-rksp4mct/save/Mods/Warhammer40kMod.tmod`）。
- **待主线整合复测建议**：
  - 复拍 `06b_dive_impact.png`（第 2–8 帧）确认在群怪遮挡下，橙金/冰青双侧卷浪、斜向喷射与地面碎石清晰有力，主角与敌怪仍可分辨，层级明显高于普通爆弹/近战攻击、低于 `18_support_orbital_strike.png`。
