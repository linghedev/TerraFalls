# 《泰拉沦陷》1.1.0 · 黑色军团『掠夺者混沌裂天斩』视觉润色交接（Legion Rift Art）

本轮针对 B 章终检战技实机截图（`obj/doctrinecheck-n3zt3loz/main_zh/stills/10_art_blacklegion_rift.png`），对照武器命中（`10b_arsenal_impact.png`）与轨道打击（`18_support_orbital_strike.png`）的原生粗像素视觉标准，对**黑色军团『掠夺者混沌裂天斩』**的三类客户端弹体渲染进行纯视觉重制。未改动任何其他军团战技、战斗数值、伤害、碰撞判定、AI、持续时间、网络协议、音频、本地化或玩家资料。

---

## 一、涉及文件

| 文件 | 变更性质 | 说明 |
| --- | --- | --- |
| [LegionRiftArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/LegionRiftArt.cs) | 新增 | 黑色军团裂天斩专用纯客户端 2×2 粗像素渲染器（零每帧堆分配、无旋转细线、确定性无随机抖动、全流程 `Main.dedServ` 守卫） |
| [DoctrineProjectiles.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Doctrines/DoctrineProjectiles.cs) | 仅改 3 处 `BlackLegion` `PreDraw` 分支 | `DoctrineZoneProj.PreDraw` → `DrawWarpRift`；`DoctrineBladeProj.PreDraw` → `DrawObsidianTalon`；`DoctrineShockwaveProj.PreDraw` → `DrawCollapseBurst` |
| [rift-art.md](/Users/linghe/project/terraria/production/EmperorsWrath/rift-art.md) | 新增 | 本交接文档 |

---

## 二、视觉设计与三弹体动态阶段编排

全套绘制严格沿用 Terraria **2×2 轴对齐像素网格**（`rotation = 0f`，所有矩形落于偶数像素网格）、**实体深黑外轮廓（`VoidOutline`）**与**三档明暗分层**（黑曜冷铁 3 档 + 混沌暗金 3 档 + 亚空间紫晶 3 档），按「统一黑描边 → 黑曜骨架/暗影 → 暗金锯齿/紫晶主体 → 高光刃尖」画家顺序绘制，杜绝旋转细线、平直黑金方框、半透明细圆与内部接缝黑线。

### 1. 主裂隙（`DoctrineZoneProj`，持续 38 ticks，牵引半径 190px / 伤害半径 112px）
- **阶段一 · 裂口张开（`age 1..10`）**：沿斜向劈斩轴（`ai[2] + π/4`）急速撕裂展开至约 184px（三阶 ~206px），双侧黑金锯齿颌暴力撑开；在 `age 8..10` 魔爪交汇穿过裂口瞬间，唇缘暗金高光与内喉紫光产生短暂受击脉动。
- **阶段二 · 锯齿空腔与内吸搅动（`age 11..28`，对应 `10_art_blacklegion_rift.png` 常见抓拍帧）**：
  - **黑金锯齿边与双端钩角**：两侧不对称交错生出带黑曜底托、暗金主刃、亮金尖端与内向倒齿的混沌锯齿，裂隙上下两端延伸为尖锐弯曲的黑金钩角与紫晶尾丝，形成强辨识度框架轮廓。
  - **深色空腔（不遮怪物）**：采用**无重叠 4px 水平扫描线**填充，杜绝半透明方块叠画脏斑；贴近锯齿内壁保持深暗虚空阴影墙（约 72% 不透明）托出金齿厚度，中央腹腔窗口压低至约 34% 透暗，使位于裂隙正中的怪物与附近玩家剪影始终清晰可读。
  - **内层紫色扭曲**：2 条连续 2×2 阶梯状紫晶扭曲带沿裂口内腔反向滚动交缠，叠加每 2 tick 量化步进的横切紫晶空间错位条，表现空间撕扯而无 60Hz 频闪。
  - **向内吸入碎片**：12 枚（减闪 7 枚）黑曜甲片、暗金齿屑与紫晶碎片从外围（~146–178px，贴合实际 190px 牵引范围）沿螺旋轨道加速吸入裂口全长，每枚尾部附带 2 阶向心拖尾像素点，静帧亦可读出强烈内吸方向。
  - 外围以 4 段（减闪 2 段）深描边断裂紫金弯弧替代原半透明整圆。
- **阶段三 · 坍缩收束蓄势（`age 29..38` / `timeLeft 10..1`）**：裂口长度与腹腔急剧向内夹紧，4 枚黑金重力夹角从 88px 急速收拢至 22px；末 4 tick 在中心凝成紧凑黑金紫核奇点结，无缝衔接 `OnKill` 生成的坍缩爆发。

### 2. 收束魔爪（`DoctrineBladeProj`，5 把 / 三阶 7 把，出生半径 145px 向心突进并贯穿，持续 42 ticks）
- 彻底替换原先走 `default` 分支的细粉直线 + 小黄棍。
- **2×2 弯钩黑曜金魔爪本体**：基于 `stackalloc` 6 点弧形脊柱与双背刺倒钩构建 44px 级弯曲魔爪（相邻槽位交替左右弯弧，交错合围），具备黑曜厚爪体、暗金指节箍、锯齿金背脊、亮金钩尖与内凹紫晶割裂刃。
- **阶梯弧形爪痕尾迹**：采样 `oldPos` 叠加弧形侧偏与尾段断续斩痕，取代笔直细激光；`age 1..12` 合围撞入裂口阶段高亮紫金核心，`age 13..26` 贯穿撕出裂口时拖出黑描边紫晶撕裂弧，`age 27..42` 平滑缩放收尾消散。

### 3. 坍缩爆发（`DoctrineShockwaveProj`，持续 22 ticks，半径 18px → 185px / 三阶 214.6px）
- 彻底替换原先 3 个平滑同心圆环，严格贴合实时 `CurrentRadius` 碰撞边界：
  - **爆发瞬点（`age 1..4`）**：中心仅短暂闪现紧凑（≤22px）黑金紫芯奇点菱核，绝无全屏白闪。
  - **八芒混沌星尖刺（`age 1..16`）**：呼应黑色军团八芒星徽记，4 支粗黑金主刺与 4 支紫晶斜刺向外劈出，内径自第 4 tick 起迅速镂空，保持中心怪物清晰。
  - **断裂黑金锯齿爆裂板（`age 2..20`）**：沿实时 `CurrentRadius` 排布 8 块带外指尖牙与内缘紫晶等离子唇的断裂黑曜暗金甲板弧，外围伴随 4 道（减闪 2 道）阶梯紫晶裂电与 14 枚（减闪 8 枚）飞溅黑曜/暗金/紫晶碎片，中心留一道细淡斜向愈合裂痕并在第 18 tick 前收口清零。

---

## 三、性能、无障碍与隔离编译验证

- **零堆分配 / 服务端安全**：全部几何坐标使用 `stackalloc` 栈缓冲与 `static readonly` 常量表，底层全为单图集 `TextureAssets.MagicPixel.Value` 批绘制；所有入口均前置 `Main.dedServ` 检查。
- **无全屏闪 / 无随机抖动**：不使用 `Main.rand` 驱动渲染帧，全部偏移由确定性整数哈希与平滑周期函数或低频量化步进控制。
- **尊重 `BattleEffects.Reduced` 与 `BattleEffects.Flash`**：减闪开启时自动收低亮金与紫白热芯亮度、按 `Flash` 缩放紫晶光带不透明度、削减碎片/扭曲带/裂电密度（保留全部黑描边与黑金锯齿结构辨识度）。
- **隔离编译结果**：执行 `python3 -B tools/build_local.py` 通过：
  - `Compilation finished with 0 errors and 0 warnings`
  - 产物：`obj/release-b0_x39v7/save/Mods/Warhammer40kMod.tmod`（SHA-256: `6ee21b697ed5fd091e8dea7ef05fb288b7813f2f7a7e1a343088fdc2815f2ac4`）

---

## 四、整合者复测与实拍验收建议

1. **昼夜对照复拍 `10_art_blacklegion_rift`（主裂隙 + 魔爪中段，约施放后 `14–22 tick`）**：
   - 核查裂隙呈斜向粗像素黑金锯齿大口（双端钩角 + 交错金牙），绝无平滑透明细圆或旋转长方框；
   - 核查深色空腔内可见紫色扭曲丝带与四周向内吸入的碎片拖尾，且正中敌人与左侧玩家轮廓清楚不被糊死；
   - 核查 5 把（三阶 7 把）魔爪呈带黑描边与弯钩金尖的粗像素爪形及断续紫晶爪痕，而非细粉射线。
2. **加拍早期合围帧（`age 5..9`）与终爆帧（`age 35..46`，即收束夹紧 → 坍缩爆发）**：
   - 核查裂隙末段明显向内夹紧并出现 4 枚黑金夹角；
   - 核查终爆呈八芒星尖刺 + 8 块断裂黑金锯齿爆裂弧 + 中心迅速镂空，且不压过轨道炮层级。
3. **减闪模式（`BattleOptions.ReduceFlashes = true`）复查**：确认亮度收敛、无过曝闪烁，锯齿与魔爪剪影仍清晰。
