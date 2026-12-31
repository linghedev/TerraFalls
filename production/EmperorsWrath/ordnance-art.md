# 《泰拉沦陷》1.1.0 · B 章军团远程与弹体美术终审交接（Legion Ordnance Art）

本轮针对 `obj/doctrinecheck-ndi1z2m7/main_zh/stills/art_*.png` 实机截图暴露的问题（千子幻刃像细折线、钢铁勇士迫击炮像简单黄黑方块、太空野狼与多支远程军团光束/枪弹辨识度不足），按 `production/EmperorsWrath/BRIEF.md`、`terraria-sprite-workflow` 与 `references/armor-case.md` 的 Terraria 原生粗像素标准，新增纯客户端 2×2 像素渲染器 [LegionOrdnanceArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/LegionOrdnanceArt.cs)，全面重做 `DoctrineLanceProj.PreDraw` 与 `DoctrineBladeProj.PreDraw` 的**全部非 `BlackLegion` 分支**。

本轮严格遵守并行开发边界：**仅新增 2 个文件**，未改动 `DoctrineProjectiles.cs` 及任何其他源码、数值、碰撞判定、AI、网络协议、材质、本地化或音频。`BlackLegion` 仍由 [LegionRiftArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/LegionRiftArt.cs) 独立负责，本模块入口遇 `BlackLegion` 直接返回。

---

## 一、涉及文件与接线入口

| 文件 | 变更性质 | 说明 |
| --- | --- | --- |
| [LegionOrdnanceArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/LegionOrdnanceArt.cs) | 新增 | `namespace Warhammer40kMod.Common.Graphics; internal static class LegionOrdnanceArt`，纯客户端 2×2 粗像素弹体渲染器 |
| [ordnance-art.md](/Users/linghe/project/terraria/production/EmperorsWrath/ordnance-art.md) | 新增 | 本交接文档 |

### 整合者接线签名（已按约定锁定）
1. `DoctrineLanceProj.PreDraw`（非 `BlackLegion`）：
   ```csharp
   LegionOrdnanceArt.DrawLance(Projectile, profile, Rank, Variant, Heading, IsInstantBeam,
       IsInstantBeam ? BeamEnd : Projectile.Center, GetEffectiveColor(profile));
   ```
2. `DoctrineBladeProj.PreDraw`（非 `BlackLegion`）：
   ```csharp
   LegionOrdnanceArt.DrawBlade(Projectile, profile, Rank, Slot);
   ```

---

## 二、视觉重制清单（覆盖全部 15 个非黑军团分支 + 兜底）

全套绘制严格执行 **2×2 轴对齐像素网格**（`rotation = 0f`，所有矩形落于偶数像素坐标）、**实体深色外描边**（昼夜高对比）、**3 档明暗分层**与**画家顺序合批**，杜绝平滑圆环、空心细线、全屏闪白与遮挡怪物/主角的糊屏光效。

### A. `DrawBlade`（`DoctrineBladeProj`，3 军团 + 兜底）

1. **千子 · 万变幻刃阵（`ThousandSons`，6 把 / 三阶 8 把）**
   - **完整弧形灵能弯刀（Khopesh）结构**：深青金石包裹握柄、亮金剑首、带中央圣甲虫宝石的厚重暗金护手、直颈段向外大幅拱起的前钩镰状宽刀腹与尖锐回钩刃尖；环绕期刀腹一致朝外，形成极具辨识度的普罗斯佩罗莲环剪影。
   - **三档分层着色**：统一深蓝黑外描边 → 深蓝/青金石刀背 → 暗金护手与刀脊镶边 → 亮青灵能宽锋刃与青白刃尖。
   - **异色尾焰与分批蓄势**：融合奸奇标志性的**灵能青 ↔ 亚空间品红/紫**双色交缠阶梯尾焰与金/品红火星；环绕蓄势期（`age < 18 + slot * 3`）护手宝石随蓄能切换品红亮闪，发射前 5 tick 在护手两侧出现收束蓄势火花，错峰离环瞬间爆发紧凑金品红十字点火闪光，进入追踪飞行后拖出长段双色异色尾焰。
2. **太空野狼 · 芬里斯霜狼猎杀（`SpaceWolves`，3 枚 / 三阶 4 枚弹跳霜牙）**
   - **冰霜狼首双獠牙造型**：深蓝黑描边包覆的后掠芬里斯灰蓝狼耳/额脊、琥珀金狼目、上下咬合的三档冰川蓝白双弯獠牙与内侧小臼齿；张合度随弹跳垂直速度动态变化（腾空微张、俯冲咬合），尾迹改为暗描边冰霜鬃尾与脱落冰晶碎块。
3. **钢铁勇士 · 铁血攻城弹幕（`IronWarriors`，6 发 / 三阶 8 发抛物线迫击炮弹）**
   - **实体斜纹迫击炮弹**：彻底取代原扁平黄黑方块；前部为三档冷铁尖拱弹头与武装橙红引信（下坠段高亮点亮），中段为明暗分层的工业警戒黄弹体配 **3 道真正的 2×2 阶梯黑黄斜纹警戒带**与钢箍，尾部为外张冷铁稳定尾翼、紧凑橙金推进尾焰与暗描边块状黑灰迫击炮烟团。
4. **兜底分支**：统一深描边 2×2 阶梯刀弹与拖尾，确保无退化细线。

### B. `DrawLance` · 瞬发光束类（`instant == true`，6 军团 + 兜底）

所有瞬发分支严格对齐实际伤害窗口（`age <= 3` 满宽强爆发贴合碰撞宽度，随后按 `timeLeft` 阶梯收缩冷却消散，绝无残留糊屏光晕）：

1. **暗黑天使（`DarkAngels`，碰撞宽 26px）**：卡利班高热翠绿等离子主束，起点配骨白色磁约束发射夹，束身每 72px（减闪 96px）排布骨白磁约束扼流环与高热节点，末端带紧凑翠绿溅射冠。
2. **白色疤痕（`WhiteScars`，碰撞宽 28px）**：深海蓝描边高对比锯齿天雷主干（每 2 tick 量化步进，无 60Hz 频闪），生出 4 道（减闪 2 道）不对称下劈阶梯**闪电叉**，落点绘出白疤专属**猩红白芯疾风雷纹折角**，与午夜领主一目了然区分。
3. **午夜领主（`NightLords`，碰撞宽 18px）**：漆黑午夜蓝描边幽蓝锁链主电，缠绕一条锯齿**剥皮猩红恐惧电脉**与倒刺小叉，命中端点绘出双侧猩红蝠牙咬合尖角。
4. **暗鸦守卫（`RavenGuard`，碰撞宽 34px）**：以 **3 道错落平行的暗鸦闪电爪撕裂痕**覆盖完整 34px 突袭走廊（漆黑影体 + 科拉克斯亮银锋刃 + 末端勾尖），中段穿插暗紫雷电横丝，外缘飘落 2×2 黑羽碎影。
5. **血鸦（`BloodRavens`，碰撞宽 26px）**：彻底解决原版白天几乎隐形的问题——深猩红描边与绯红外壳托出琥珀金灵能柱，沿束下坠暗金先知折角，末端于目标处张开**中空四角红金先知锁定框**（不遮挡目标本体）。
6. **阿尔法军团（`AlphaLegion`，碰撞宽 18px）**：冷冽深青描边薄荷银消音狙击轨束，起点配两侧消音导气槽（非张扬圆闪），沿途带全息战术测距折角（`>`），末端为外科手术式十字针点。
7. **兜底分支**：2×2 深描边三层阶梯光束。

### C. `DrawLance` · 飞行弹体类（`instant == false`，6 军团 + 兜底）

1. **帝皇之子（`EmperorsChildren`，3 阶段扩张音波扇）**：严格贴合 `halfSpan = 22 + age * 2.2 + variant * 10` 实际碰撞宽度；前凸粗像素紫红声波主脊带随阶段（`variant = 0/1/2`）增强的声学均衡器尖齿，后随一层暗金和声回波与翼尖震颤音符像素，后方留空不遮怪。
2. **荷鲁斯之子（`SonsOfHorus`，穿透尖楔）**：严格对齐 `±28px` 实际翼宽；重装海绿陶钢三档斜甲楔头配战帅暗金前刃与中央**荷鲁斯之眼竖瞳金徽**，双翼拖出暗金与海绿滑流尾带。
3. **极限战士（`Ultramarines`，马库拉格战术齐射）**：区分中路主弹与两翼侧弹——`variant == 0` 为带暗金桂冠护翼与蓝白穿甲尖的**马库拉格海怪重弹矛**；`variant >= 1` 为紧凑蓝甲金头汇集陀螺爆弹，齐射队列层次鲜明。
4. **钢铁之手（`IronHands`，伺服炮塔电镀穿甲弹）**：粗犷工业冷铁铆钉炮弹配双银箍、电蓝电磁线圈弹头、短促机械钢灰-电弧折线拖尾与出膛前 3 tick 推进火星。
5. **灰骑士（`GreyKnights`，复仇灵能长矛）**：锻银菱形灵能矛头配圣化暗金十字护手与圣蓝灵能火焰拖尾，附带暗金圣化火星。
6. **死亡守望（`Deathwatch`，4 种异形猎手特化弹药）**：统一哑光黑陶钢+银箍+红守望印记尾部建立家族感，弹头与尾迹按 `variant` 彻底差异化：
   - `0` 地狱火酸液弹：鼓胀荧光酸绿生化药瓶弹头 + 酸液滴尾迹；
   - `1` 海怪穿甲弹：修长银色脱壳尾翼 + 冰蓝高速针尖穿甲矛；
   - `2` 龙炎燃烧弹：粗重平头热熔燃烧罐 + 炽橙尾焰火星；
   - `3` 复仇通量弹：双银约束爪夹持不稳定金白等离子通量核心。
7. **兜底分支**：深描边 2×2 实心弹体与阶梯拖尾。

---

## 三、性能、无障碍与隔离编译验证

- **多弹同屏帧率保护**：
  - 短小实体轮廓使用 `PlotSteppedBar`，超长光束（暗黑天使 760px、阿尔法 680px、血鸦 400px 等）采用**游程合并阶梯绘制 `PlotSteppedSpan`**——纯横/纵光束仅需 1 次 `MagicPixel` 绘制，斜向光束自动按 2×2 阶梯合并且无缝无旋转锯齿。
  - 全程零每帧堆分配（仅 `stackalloc` 栈缓冲、`static readonly` 调色板与值类型），无 LINQ、无临时数组、无 `Main.rand` 随机抖动。
- **专服与无障碍合规**：
  - `DrawLance` 与 `DrawBlade` 入口均前置 `Main.dedServ` 及 `TextureAssets.MagicPixel.IsLoaded` 守卫。
  - 全面遵循 `BattleEffects.Reduced` 与 `BattleEffects.Flash`：减闪开启时压低过白热芯并按 `Flash` 收敛高光透明度、精简次级尾迹/分叉/火花密度，同时完整保留深色描边与军团核心剪影辨识度。
- **隔离编译结果**：执行 `python3 -B tools/build_local.py`：
  - `Compilation finished with 0 errors and 0 warnings`
  - 隔离产物：`obj/release-npgw4hj2/save/Mods/Warhammer40kMod.tmod`
  - SHA-256：`7d0dfe45ce10cc2b61c60c6d3b1a90d42133906ac46ce4e730747b506f784646`

---

## 四、接线后验收检查点（供整合与复测参考）

1. **千子（`art_14_ThousandSons`）**：环绕期 6 把（三阶 8 把）弯刀呈外拱弧形镰刀轮廓，清晰可见金柄/金护手/宝石、青金锋刃与青/品红异色蓄势尾焰；追踪飞行期拖出明显双色灵能火焰，不糊住主角。
2. **钢铁勇士（`art_10_IronWarriors`）**：6–8 发抛物线炮弹均可见冷铁尖头、橙红引信、黄黑斜纹警戒带、尾翼与块状迫击炮烟团，无扁平方块感。
3. **太空野狼（`art_02_SpaceWolves`）**：弹跳霜牙呈现带狼耳、金目与咬合双冰牙的冰霜狼首与冰晶尾迹。
4. **闪电与远程军团分化**：
   - 白疤（天雷主干 + 闪电叉 + 红白落点折角）vs 午夜领主（蓝红双脉恐惧链电 + 红蝠牙）；
   - 暗鸦三道黑银爪痕 + 黑羽；血鸦白天高对比红金光柱 + 中空四角锁定框；暗黑天使翠绿带扼流环等离子束；阿尔法消音细轨；
   - 帝皇之子带声学尖齿的扩张紫金音波；荷鲁斯之子海绿金边带眼徽重装尖楔；极限战士中路重矛+侧翼爆弹；铁手冷铁电弧炮弹；灰骑士银金圣蓝长矛；死亡守望 4 种特化弹头轮廓一眼可辨。
5. **减闪模式（`BattleOptions.ReduceFlashes = true`）与昼夜对照**：确认无全屏闪白、无过曝、所有暗描边轮廓在蓝天与夜空下均清晰且不遮挡怪与玩家。
