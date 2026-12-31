# 《泰拉沦陷》1.1.0 · 武器命中反馈视觉交接（Weapon Impact Art）

本轮针对 B 章 1.1.0 白天实机复查（`09b_arsenal_kraken.png`、`10b_arsenal_impact.png`），对**爆弹枪二段内爆（`MassDetonation`）**与**雷霆战锤震地冲击（`ThunderImpact`）**进行最后一次纯客户端渲染重制；链锯弧（`08b_arsenal_ripper.png`）与轨道炮（`18_support_orbital_strike.png`）保持原样，不改动任何时序、伤害、判定、AI、状态、网络、音频或控制。

---

## 一、涉及文件

| 文件 | 变更性质 | 说明 |
| --- | --- | --- |
| [ArsenalImpacts.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/ArsenalImpacts.cs) | 新增 | 共享客户端 2×2 粗像素命中渲染器（零单帧堆分配、无贴图遍历、无旋转细线） |
| [BoltProjectile.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/BoltProjectile.cs) | 仅改 `MassDetonation.PreDraw` | 接入 `ArsenalImpacts.DrawBoltDetonation` |
| [ThunderHammerSwing.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/ThunderHammerSwing.cs) | 仅改 `ThunderImpact.PreDraw` | 接入 `ArsenalImpacts.DrawThunderImpact` |

---

## 二、视觉设计与剪影分化

所有命中效果统一采用**原生 Terraria 2×2 轴对齐粗像素块 + 实体深色外轮廓 + 3 档明暗分层**（按轮廓 → 暗部/烟灰 → 主体 → 亮芯的画家顺序分层绘制，避免内部拼接黑缝，白天浅蓝山地背景下依然锐利清晰）：

1. **普通爆弹（`MassDetonation`，`!IsKraken`）**
   - 取消空心细线圆环；引信段仅在嵌入点保留紧凑深描边铜橙火星针与收缩小缺口，连射不糊屏。
   - 引爆段（`timeLeft 6..1`）表现为**短暂有力的不对称 5 瓣铜橙星芒**（深褐红 → 铜橙 → 暖金芯，约 28–42px），迅速中空散为少量暗灰烟点与 2×2 火星。
2. **第三发克拉肯弹（`MassDetonation`，`IsKraken`）**
   - **收束（`timeLeft 13..7`）**：4 道不对称深描边铜金气流向嵌入核加速内吸，中心破甲火结收紧变亮，彻底取代雷达标记感细圈。
   - **极短金白热芯（`timeLeft 6..5`）**：紧凑十字/菱形金白热核瞬闪即裂，不遮挡角色与敌人。
   - **不对称撕裂火瓣 + 碎钢火星 + 暗烟残灰（`timeLeft 5..1`）**：沿射入/穿出轴偏重炸开 6 片带弯折缺口的粗像素撕裂火瓣（深绯红 → 熔铜橙 → 金白内喉），中心快速镂空涌出深描边炭黑暗烟残灰并微微上浮，外缘迸射 7 枚暗铁亮刃碎钢片与火星，读得出物理内爆质感。
3. **雷霆战锤震地（`ThunderImpact`）**
   - 彻底移除与爆弹雷同的 360° 圆形光圈及穿入地下的半圆，也取消易与轨道炮混淆的高耸竖柱。
   - **锤头落点与贴地裂隙**：落点处仅出现低矮扁平的深海军蓝描边冲击楔（`timeLeft 13..10`）与紧贴草皮的锯齿裂隙线，不干扰星际战士角色剪影。
   - **向两边劈开的青白雷叉**：从锤头向左右两侧低弧劈出 2×2 阶梯折线青白主雷叉（根部 6px 深钴→4px 电青→2px 青白芯渐细至 2px 尖端），中蓄力以上生出上行分叉与贴地次弧，视觉高度压在约 22–54px，自然衔接既有 `ThunderArc` 连锁电弧并明显低于轨道炮层级。
   - **贴地碎石**：触地时按确定性低抛弹道向左右崩出 4–8 块深描边 3 档冷灰碎石板/碎块（前段承接青光高光、落地小跳后衰减）与低矮贴地尘簇；空中释放时保留横向劈叉电弧、不生成碎石。

---

## 三、性能、无障碍与复拍验收要点

- **零堆分配 / 服务端安全**：全部使用 `MagicPixel` 批处理矩形与 `stackalloc` 栈缓冲，全流程守卫 `Main.dedServ`。
- **减闪合规（`BattleEffects.Reduced`）**：无全屏闪烁、无叠加态过曝辉光；开启减闪后金白/青白热芯降阶为柔和琥珀/天青、禁用雷叉中段重步进，同时保留深色外轮廓与碎石/暗烟辨识度。
- **建议根集成复拍关注点**：
  - `09b_arsenal_kraken`（白天）：确认第三发克拉肯在收束帧呈内吸、引爆中后段呈不对称撕裂火瓣 + 暗烟残灰 + 碎钢火星，无细线圆圈或瞄准标记感。
  - `10b_arsenal_impact`（白天）：确认雷锤落地为左右劈开的青白雷叉 + 贴地碎石与草皮裂隙，无地下大圆环，玩家蓝金甲与 `ThunderArc` 连锁电弧清晰，整体体量低于 `18_support_orbital_strike`。
