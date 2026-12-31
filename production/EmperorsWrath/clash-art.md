# 1.1.0 B 军团近战冲击与光环美术交接（Clash Art & Aura Overhaul）

## 涉及文件（独占范围）
- 新增：`Warhammer40kMod/Common/Graphics/LegionClashArt.cs`
- 改造：`Warhammer40kMod/Content/Doctrines/DoctrineAuraLayer.cs`
- 未修改 `DoctrineProjectiles.cs` 或任何其他源码、本地化、素材与音频。

## 接线入口（供整合者在 `DoctrineShockwaveProj.PreDraw` 接入）
- 命名空间与类型：`Warhammer40kMod.Common.Graphics.LegionClashArt`（`internal static class`）
- 唯一公共入口：
  ```csharp
  internal static void Draw(Projectile p, LegionProfile profile, int rank, int variant, float progress, float radius)
  ```
- 行为约定：
  - `profile.Id == LegionId.BlackLegion` 时直接返回（黑军团继续由 `LegionRiftArt.DrawCollapseBurst` 负责）。
  - 内部已处理 `Main.dedServ` 禁绘、`BattleEffects.Reduced`（降闪与降粒子密度）、`BattleEffects.Flash`、昼夜对比校准及零每帧堆分配（全 `stackalloc` + `static readonly` 色板）。
  - 建议接线方式：在 `DoctrineShockwaveProj.PreDraw` 保留 `BlackLegion` 分支，其余军团统一调用 `LegionClashArt.Draw(Projectile, profile, Rank, Variant, progress, r); return false;`。

## `LegionClashArt` 各军团视觉与判定匹配设计
全部采用原创 2×2 粗像素程序化几何（轴对齐阶梯描边与 2×2 扫描线实心三角楔形，墨黑统一外轮廓 + 3 档明度 + 中空中心不遮挡角色与敌人），并与 `CurrentRadius` 扩张曲线、`Duration - 4` 伤害窗口（前 70%–75% 蓄力/爆发主形态，末尾 4 帧余烬衰减）及弹体速度/朝向 `p.ai[2]` 同步：

1. **吞世者（WorldEaters）· 大齿链旋斩**：三段错峰（`variant 0/1/2`）交替正反旋向，第 3 段斩幅与齿长强化；厚重血红-黄铜链轨弯月斩弧沿 `radius` 外缘焊接 6–9 枚前倾实心锯齿，附内侧破空血痕与切向飞溅血滴/黄铜火花。
2. **黑色圣堂（BlackTemplars）· 金十字圣誓斩**：区分主斩（`variant == 0`）与狂热连斩（`variant > 0`），黑铁-象牙白-圣金厚重阔剑挥斩弧，斩波内侧刻印 8 尖内缺口实心马耳他金十字圣徽。
3. **圣血天使（BloodAngels）· 红金俯冲爆发**：贴合着陆点 `groundY = center.Y + 10` 的红金地裂震痕与抛射碎石，左右对称展开 4–5 枚立体铠羽组成的红金天使翼冲击波，中心迅速掏空衬托落地星际战士。
4. **噬人鲨（Carcharodons）· 虚空巨颚咬杀**：3 拍动画匹配判定（`0..0.16` 张口蓄势 → `0.16..0.42` 立方加速猛咬合拢 → `0.42..1.0` 咬合震颤与侧向虚空水花）；上下灰岩装甲鲨颚配交错内扣的实心骨白利齿与青色流放战纹。
5. **灰骑士（GreyKnights）· 泰坦净化圣焰新星**：4 枚正十字方向（0°/90°/180°/270°，与 45° 斜向复仇力矛错位交错）带金护手的复仇戟刃尖塔 + 8 块银金倒角圣盾壁垒甲片（取代旧版同心圆与细放射线）。
6. **其他触发 `DoctrineShockwaveProj` 的军团（均独立造型，非换色圆圈）**：
   - **帝国之拳**：8 块金黑堡垒垛口城墙斥力甲片；
   - **钢铁之手**：6 枚机械教齿轮甲片与缺口间跳跃的电青电弧；
   - **暗鸦守卫**：3 道弧形平行闪电爪影步裂痕 + 外散鸦羽刃；
   - **午夜领主**：左右蝠翼锯齿恐惧震嵴 + 外缘锯齿蓝白闪电；
   - **血鸦**：6 组猩红羊皮纸金灵能星盘游标括号（适配 235px 大半径且不糊屏）；
   - **怀言者**：8 芒倒钩混沌咒符爆裂尖刺；
   - **钢铁勇士**：铁灰/警戒黄炮弹破片爆翼与飞溅弹片；
   - **暗黑天使**：6 簇翠绿等离子泄压火舌与死翼骨白楔片；
   - **阿尔法军团**：6 枚青银菱形九头蛇全息鳞片碎裂 + 横向 EMP 错位条；
   - **死亡守望**：十字银黑陶钢爆破折角与赤橙特种弹药破片；
   - **其余兜底**：军团配色哥特分片装甲震板。

## `DoctrineAuraLayer` 角色光环改造
拆分为 `DoctrineBackAuraLayer`（`BeforeParent(PlayerDrawLayers.BackAcc)`，绘制于身体、背包与头盔之后）与 `DoctrineAuraLayer`（`AfterParent(PlayerDrawLayers.FrontAccFront)`，仅画外侧与头顶/脚底不遮脸部件），统一支持 `gravDir` 倒置重力、`invis`/`ghost`/`dedServ` 守卫及 `BattleEffects.Reduced`/`Flash`：

- **圣血天使双翼（`DoctrineBackAuraLayer`）**：
  - `DivePhase == 1`（升空）：厚实金骨主梁 + 内层覆羽 + 5 枚红金铠羽大跨度灵动扇展拍打，接近顶点平滑过渡收束；
  - `DivePhase == 2`（俯冲降落）：双翼在肩后向上急剧收束成流线 V 型俯冲铠羽轮廓，外缘附橙金俯冲气流高光，完全不遮挡头盔与面部；
  - 落地后 `ActiveTicks > 0`：转为紧凑半收束肩翼并在末 24 tick 平滑淡出。
- **钢铁之手伺服无人机（`DoctrineAuraLayer`）**：悬停于精确开火锚点 `(±34, -24)`，由 12×12 纯方块改为带墨黑描边的八角装甲穹顶枪械无人机，含朝向炮管、高光钢顶、青色光学感应眼与底部反重力微光喷口。
- **黑色圣堂头顶圣徽**：改为头顶 `Y - 40` 处带铁环护括的 8 尖内缺口马耳他十字圣徽。
- **帝国之拳脚底壁垒**：改为贴合靴底的带双侧垛口金黑堡垒基座。
- **吞世者屠夫之钉气场（`DoctrineBackAuraLayer`）**：改为肩后双侧脉动锯齿血红-黄铜狂怒刃嵴。
- **其余军团通用指示**：改为外圈带墨黑描边的菱形圣物微光，经过角色面部前方时自动隐藏避免遮脸。

## 编译验证与限制说明
- 隔离编译命令：`python3 -B tools/build_local.py`
- 结果：**0 errors, 0 warnings**，产出：
  - `sha256`: `8fb77d1bf70669e80d80bf3a9cd379000f2f0239a315027c74bc3c4137bf4be8`
  - 路径：`obj/release-lqigsgoq/save/Mods/Warhammer40kMod.tmod`
- 未启动游戏实机抓帧、未动存档；需整合者在 `DoctrineShockwaveProj.PreDraw` 接入 `LegionClashArt.Draw` 后进行实机静帧复验（重点核验圣血天使升空/俯冲双翼、吞世者三段链斩、黑圣堂金十字斩、噬人鲨咬合、灰骑士净化新星与钢铁之手无人机）。
