# 《泰拉沦陷》1.2.0 · A《亚空间降临》实机绘图模块交接（VigilArt）

本模块负责 A 章《亚空间降临》（`Chapter.Vigil`）的全套客户端 2×2 粗像素实机场景与天空绘图，严格只读 `ChapterScene s`，不修改任何游戏逻辑、共享文件、本地化、音效、碰撞、地形、时间或天气。

---

## 一、新增文件

| 文件 | 说明 |
| --- | --- |
| [VigilArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Chapters/VigilArt.cs) | `namespace Warhammer40kMod.Common.Chapters`、`internal static partial class VigilArt`；入口 `DrawSky(SpriteBatch b, ChapterScene s)` 与 `DrawField(SpriteBatch b, ChapterScene s)`；共享只读时间轴求值 `VigilTimeline`、色板与零分配 2×2 像素图元 |
| [VigilArt.Sky.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Chapters/VigilArt.Sky.cs) | 深夜天空渐层与星点、新月竖缝切开、退散风暴云、横跨近半屏的有机裂隙巨眼（眼睑、三层虹膜、上睑投影、巩膜裂脉、星屑、收瞳、月牙反光）、天空凝视汇聚与开火光喉、Boss 降临帷幕与胜利封印 |
| [VigilArt.Town.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Chapters/VigilArt.Town.cs) | 远景视差哥特街区（逐扇熄灯、战后屋脊微卷）、中景左侧哥特钟楼（高约 265px、钟室中心 `s.Left-(0,190)`、复用 `Clock.png`、半腰 112px 断裂与重力坠落）、大铜钟抛物线坠落砸穿中央石桥形成断墙、右侧暖光工坊、5 盏逐一熄灭的哥特街灯、重力弹跳碎块与余烬、首击钟楼光束、战中天穹汇聚与光柱、破镜反馈及胜利时间倒流修复 |
| [VigilArt.md](/Users/linghe/project/terraria/production/ThreeFronts/VigilArt.md) | 本交接文档 |

---

## 二、接口与坐标系契约

- **命名空间与类**：`Warhammer40kMod.Common.Chapters` / `internal static class VigilArt`
- **入口签名**：
  - `internal static void DrawSky(SpriteBatch b, ChapterScene s)`：使用天空屏幕坐标 `0..Main.screenWidth/Height`，世界坐标（`s.Focus`、`s.Center`、Boss 中心）通过 `Vector2.Transform(world - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix)` 投影。内部检测 `BattleEffects.Options.ShowBattleSky`，关闭天空时立即返回。
  - `internal static void DrawField(SpriteBatch b, ChapterScene s)`：使用已 `Begin` 的 `Main.GameViewMatrix.TransformationMatrix`，所有世界坐标直接减 `Main.screenPosition`。**即使关闭天空，世界层演出（钟楼首次受击光束、塔断钟落桥毁、战中高空汇聚与光柱、破镜碎片、时间倒流修复）仍完整绘制。**
- **SpriteBatch 与资源安全**：
  - 绝不调用 `b.Begin` / `b.End` 或更改渲染状态；柔光使用预乘 Alpha 技巧 `new Color(r, g, b, 0) * (alpha * BattleEffects.Flash)`，无额外合批打断。
  - 全程 `Main.dedServ` / `Main.gameMenu` 守卫；零每帧堆分配（仅 `stackalloc` 与值类型）；复用项目既有透明资源 `FieldArt.Get("Clock" / "Standard" / "Wound" / "Citadel")` 并带安全空值保护。
- **职责边界**：
  - 第一次钟楼受击预警线、碎石上浮与光束（`Omen 355..468` 命中 `s.Left - (0, 190)`）由 `VigilArt` 绘制。
  - 战中 `GazeTick`（`1..72` 跟随、`73..120` 锁定、`121..145` 命中与消退）仅绘制高空汇聚丝带、高空锁定准星（`s.Focus.Y - 185`）与下劈光柱，**不绘制地面危险判定带**，避免与主控地面预警重叠冲突。

---

## 三、阶段时间轴与视听层次

| 阶段 / 状态 | 帧范围 | 天空（`DrawSky`） | 世界场景（`DrawField`） |
| --- | --- | --- | --- |
| `Omen` 宁静 | `0..99` | 深夜星幕、温和云层、新月 | 暖光街区、5 盏街灯全亮、钟楼摆锤匀速摆动、工坊暖窗有人影掠过 |
| `Omen` 睁眼 | `100..259` | 竖缝切开新月 → 云层退散 → 有机巨眼睁开，新月转为虹膜右上月牙反光 | 远景与建筑边沿渐转冷紫月光 |
| `Omen` 追踪 | `260..354` | 瞳孔追踪 `s.Focus`，星屑缓转 | 远景窗灯与 5 盏街灯由外向内依次闪烁熄灭，保留工坊暖窗 |
| `Omen` 锁定钟楼 | `355..434` | 瞳孔转向左下方并急剧收瞳，裂隙丝带汇入瞳心 | 高空瞄准丝线指向 `s.Left - (0, 190)`，钟楼顶碎石上浮、半腰裂纹亮起并错开半格、钟链绷直 |
| `Omen` 首次打击与毁灭 | `435..570` | 瞳心爆亮，上段紫金光喉射向钟楼 | `435..468` 粗像素紫金光束轰击钟室；`436+` 钟楼自半腰（112px）折断，钟室/钟柱/尖顶三段重力坠落；`442..488` 大铜钟脱链抛物线砸穿中央石桥，形成左右断墙、重力弹跳碎石与余烬 |
| `Omen` 入侵展开 | `570..839` | 眼角展开 `Wound` 侧裂、远空隐现低对比度 `Citadel` 剪影 | 远景部分屋顶向裂口微卷起，废墟余烬持续升腾 |
| `Siege` / `Duel` | 持续 | 瞳孔实时注视 `s.Focus`；随 `GazeTick` 跟随/收瞳/爆发；Boss 附近降低背景对比度 | 残塔断墙、斜插裂钟、余烬与孤灯工坊维持；`GazeTick` 驱动高空汇聚与下劈光柱 |
| `Descent` | `0..359` | 眼下垂落蓝紫能量流 | 废墟后方展开竖向 `Wound` 裂口与巨型灵能影翼剪影 |
| `s.Breach > 0` | 破镜易伤 | 巨眼不对称抽搐畏缩、瞳孔散大、虹膜青金碎纹与镜片飞溅 | Boss/落点与桥上裂钟迸发青金镜片与微浮共鸣反馈 |
| `Won` | `0..239` | 金青时序缝线合拢裂口、眼睑闭合、新月复原 | `36..194` 断桥、裂钟、钟楼三段残骸与全部重力碎石沿原抛物线**时间倒流**拼回原位；`142..224` 街灯与窗灯逐一复亮 |
| `Lost` | `0..239` | 巨眼渐暗半闭退入灰紫云层 | 工坊最后暖窗熄灭，冷灰余烬沉降 |

---

## 四、分辨率、无障碍与性能控制

- **多分辨率适配**：巨眼半宽按 `Clamp(W * 0.232, 150, min(W * 0.255, H * 0.425))` 自适应，横跨 16:9 画面约 46% 且在超宽屏/小窗口下保持自然眼型；垂直中心锁定在 HUD 下方与地面角色区上方（1280×720 下眼体位于 `y ≈ 78..310`，清晰避让顶部快捷栏/血条及 `y ≈ 385` 地面角色区）；4K 分辨率自动切至 4px 粗像素步进。
- **对比度分层**：远景街区无黑描边且压低明暗差；中央石桥护墙压低至腰高（18px）；所有建筑按各自的 `s.Left.Y`、`s.Center.Y`、`s.Right.Y` 贴地，适配高低差地形。
- **减闪与开销**：全面尊重 `BattleEffects.Reduced` 与 `BattleEffects.Flash`（无全屏白闪，减闪下自动收低高光与粒子/条带密度）；单帧 `DrawSky` 约 260–350 次、`DrawField` 约 360–510 次 `SpriteBatch.Draw` 调用，远离数千 draw call。

---

## 五、隔离编译验证与局限

- **隔离编译命令**：`python3 -B tools/build_local.py`（日志目录 `obj/release-tv86xj9j/build-Warhammer40kMod.log`）
- **本模块编译结果**：`VigilArt.cs`、`VigilArt.Sky.cs`、`VigilArt.Town.cs` 均为 **0 错误、0 警告**。
- **跨模块阻塞记录（未擅自修改）**：同共享工作区中并行模块 `Warhammer40kMod/Common/Oaths/OathPlayer.cs` 存在 10 处 `error CS0104`（`Vector2` 在 `Microsoft.Xna.Framework.Vector2` 与 `System.Numerics.Vector2` 间歧义，位于第 28、474、511、512、523、524、539、687、955 行），导致整包 `.tmod` 打包在最终链接前中止；按协作约定仅作记录并交回主集成处理。
- **尚未验证项（局限）**：本子任务按协作边界不改主入口、不启动游戏进程、不生成音频、不产出安装态；实机画面、多分辨率实拍、`ShowBattleSky=false` 回退及 `GazeTick` / `Breach` / `Won` 时间倒流联动需主集成接入 `DrawSky` / `DrawField` 并解除 `OathPlayer.cs` 编译阻塞后在实机中复核。
