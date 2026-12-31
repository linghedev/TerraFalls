# BroodArt — Chapter C《虫巢降临》实机绘图交接说明

## 新增文件
- `Warhammer40kMod/Common/Chapters/BroodArt.cs`：公开入口、统一粗像素色板（2×2 网格对齐）、阶段曲线与地形高度插值 `SurfaceY`、Boss 避让透明度与零分配底层绘图原语。
- `Warhammer40kMod/Common/Chapters/BroodArtSky.cs`：天空层演出（巨型生物母舰多层骨甲/紫壳鳞片/腹囊呼吸律动/摆动触须/背鳍孢子烟囱、双层 `Leviathan` 护卫群、Descent 灵能聚焦柱、深度衰减孢子雪、胜利退潮与晨光）。
- `Warhammer40kMod/Common/Chapters/BroodArtField.cs`：世界层演出（背景帝国坚实堡垒与有人有炮军阵、近景蔓延菌毯与外翼 `SporeNest`、左右双翼自动炮塔地底升起及四档损毁/熄火态、钻地暴起预警与破土）。
- `Warhammer40kMod/Common/Chapters/BroodArtDescent.cs`：360 帧 `Act.Descent` 巨兽破土大场景（0..110 地裂蓄势、110..215 巨爪裂地、216 主爆发抛石冲击波与巨兽破土咆哮、与真实 Boss 无缝交接及 `Duel` 地面裂口余痕）。
- `production/ThreeFronts/BroodArt.md`：本交接说明。

未改动任何共享文件（`ChapterScene.cs`、`TheatreSky.cs`、`FieldOrders.cs`、HJSON 等）。

## 接口与坐标/时间契约
- 命名空间：`Warhammer40kMod.Common.Chapters`
- 类型与签名：`internal static partial class BroodArt`
  - `internal static void DrawSky(SpriteBatch b, ChapterScene s)` — 假定已在天空坐标 `0..Main.screenWidth/Height` 内 `Begin`；世界点投影采用 `Vector2.Transform(world - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix)`。
  - `internal static void DrawField(SpriteBatch b, ChapterScene s)` — 假定已绑定 `Main.GameViewMatrix.TransformationMatrix`；世界坐标减 `Main.screenPosition` 绘制。
- 严格约束：
  - 不调用 `b.Begin`/`b.End` 或修改 `SpriteBatch` 状态；不改战斗逻辑、地形或 NPC；`Main.dedServ` 直接返回；无逐帧堆分配（不使用闭包/LINQ/`new Texture2D`）。
  - 关闭战斗天空（仅调用 `DrawField`）时，两翼炮塔、帝国堡垒、菌毯、`EruptionTick` 预警与 `Descent` 破土均完整可读。
  - 地面双翼自动炮塔满部署后炮口轴心严格锁定在 `s.Left - (0, 44)` 与 `s.Right - (0, 44)`，与主控实弹发射点 1:1 对齐；`LeftLife`/`RightLife == 0` 时切换为塌陷断管、死暗光学镜与慢速黑烟（残损熄火）。
  - 地面菌毯与外翼道具通过 `SurfaceY(in s, worldX)` 在 `s.Left`、`s.Center`、`s.Right` 之间插值，自适应三点高差。
- 阶段时间轴匹配 `BRIEF.md`：
  - `Omen`（0..600）：0..200 巨舰压入与护卫群进场；200..400 菌毯由外向内侵蚀扩散与孢子飘落；400..600 两翼地窖装甲门打开、液压升起自动炮塔并锁定。
  - `Siege`：随 `s.Threat`（0..100）动态调节菌毯厚度、孢子密度与天幕压迫；`EruptionTick` 1..72 隆起龟裂与战术预警括号，73 破土三叉骨棘与抛石，74..100 退潮。
  - `Descent`（0..360，中心 `s.Center`）：0..110 地裂与震动碎石，110..215 巨爪撕裂地缝，216 爆发抛落土石块/地面冲击环/甩动棘须/巨兽破土（检测到 `s.BossIndex` 激活后平滑淡出避免重影），295..360 沉降为地面裂口。
  - `Duel`：保留低矮裂口余痕；天空母舰与孢子自动避让 `s.BossIndex` 所在屏幕区域以维持角色与弹幕可读性。
  - `Won` / `Lost`（240 帧）：`Won` 母舰熄光收须撤升、护卫群散去、金光破云、菌毯枯萎退潮、炮塔微抬致敬与守军欢呼；`Lost` 巨舰下压、菌毯蔓延、军阵暗沉垂旗。

## 复用素材与风格控制
- 仅通过既有 `FieldArt.Get(...)` 复用项目内透明像素素材：`Leviathan`、`SporeNest`、`Relay`、`Standard`、`DropPod`（第 5 帧开启态）、`Dreadnought`（第 1/9 帧），无新增或拷贝外部受保护资产。
- 全套原创几何采用 2×2 物理像素格吸附（无旋转糊边）、深紫黑统一外轮廓 `(22,15,36)`、同材质三档明暗；背景堡垒与天幕降低对比并远离近景人物区，尊重 `BattleEffects.Reduced` 与 `BattleEffects.Flash`，无全屏白闪。
- 估算 Draw Call 上限：`DrawSky` 常规约 310–350（减闪约 240–260）；`DrawField` 常规约 380–460，Descent 216 帧主爆发峰值约 620（减闪约 300–410）。

## 验证记录与局限
- 隔离编译检查：执行 `python3 -B tools/build_local.py`（最新一次 `obj/release-d9o4ifko`）。
  - `BroodArt.cs`、`BroodArtSky.cs`、`BroodArtField.cs`、`BroodArtDescent.cs`：**0 错误、0 警告**（首轮排查并修复了 `BroodArtField.cs` 一处 `dreadSrc` 拼写笔误后复测通过）。
  - 跨模块未通过项（非本模块文件，未改动，交主集成/对应模块处理）：`Common/Oaths/OathPlayer.cs` 存在 10 处 `CS0104`（`Vector2` 在 `Microsoft.Xna.Framework.Vector2` 与 `System.Numerics.Vector2` 间存在二义性）。
- 尚未实机运行验证：主集成尚未接入章节入口/天幕调用且跨模块 `OathPlayer.cs` 阻断打包，实机画面比例、昼夜对比与动效节奏待主集成合入后实机复核微调。未执行安装操作。
