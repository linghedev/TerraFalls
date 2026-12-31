# 《泰拉沦陷》1.2.0 · 三线战役

目标是补强 B《帝皇之怒》并交付可玩的 A《亚空间降临》与 C《虫巢降临》。1.1.0 中的物品、内部 ID、按键、存档、军团及九项战役保留。以实际游玩和结果为准。全 34 势力独立内容、四神终局、百武器和视频另有规划。

## 协作

- 使用用户已有的游戏 Mod 源码与原创分层资源。项目无 Git，各自在共享目录中只写自己被分配的文件。不运行其他 Agent。不做视频、音频生成、抓取、外部发布或安装。不要操作用户游戏窗口或日常存档。禁用 build.sh、hot-reload.sh。仅用 python3 -B tools/build_local.py 隔离编译。主集成负责版本、合并、游戏进程和打包。跨模块错误记录后交回。
- 先读 README.md 和生产目录相关记录。美术使用 ~/.codex/skills/terraria-sprite-workflow/SKILL.md 及 references/armor-case.md，沿用现有合格透明分层和项目素材，自绘原创新场景和动态效果使用游戏绘制代码。物理 2×2 像素为一格，深色外轮廓、大色块、同材质三档明暗、少量亮点。帝国冷铁暗金，阵营色分明。按蓄势、聚焦、打击、余波安排时间，保留角色轮廓、落脚点和预警。避免闪屏/动辄数千 draw call 和实时分配，尊重 BattleEffects 的选项。不得复制外部受保护的素材或角色。
- 所有内容中英双语，别改本体 HJSON。在 production/ThreeFronts/任务名.json 写扁平 JSON 对象，如 {"Chapters.Ready":{"zh":"已就绪","en":"Ready"}}，不加 Mods.Warhammer40kMod 前缀，使用 Common.Systems.Words.Text 或 Tell/Announce。完工写同名简短 md 说明操作、涉及的文件、接口/包号、有效验证及局限。只报实测，不宣称已安装。
- 联机服务端权威，输入需验证，避免重复伤害、奖励、刷进度和随机不同步，专服禁绘制与 UI。正常角色的试炼不依赖作弊指令。单人试用与调试不能提供进度奖励。保留原版控制/文字输入/暂停。退出、死亡或离开后清理各自临时状态。任何破坏只在临时事件层，绝不改房屋、地形、NPC 住所、箱子、时间或天气。
- 主集成统一改 FieldOrders.cs 与共享的 UI、crusade 和 localization。扩展协议使用新的 partial class FieldOrders，读包同签名 internal static void Receive包名(BinaryReader reader, int sender)。90 章节 / 91 反击 / 92 军团誓约。引用使用 (PacketKind)整型。不要在临时合并前破坏已有功能。任务之间无依赖时各自提交。

## A/C 场景接口

共享的 Common/Chapters/ChapterScene.cs 是只读快照。namespace Warhammer40kMod.Common.Chapters。主集成在自有天空和 PostDrawTiles 处启用绘制。所有 .DrawSky(SpriteBatch b, ChapterScene s) 使用现成天空坐标 0..Main.screenWidth/Height（要投影世界坐标需 Vector2.Transform(world-Main.screenPosition,Main.GameViewMatrix.TransformationMatrix)）。所有 .DrawField(SpriteBatch b, ChapterScene s) 使用已经 Begin 的 Main.GameViewMatrix.TransformationMatrix，世界坐标减 Main.screenPosition 即可。禁止改 SpriteBatch 状态/Begin/End。场景可做成分层几何和基于现有纹理/模块的程序化组合动画，勿在每帧 new Texture2D 等。专服主控不绘制。主集成负责音效、HUD、预警实判、网络、战斗与清理，绘图模块只读 s。
- Center 是开始处地面中心，Left 与 Right 是约 ±280px 两处地面，各自 y 可能有高差。控制点生命 0..100。Age 章节累计帧，Tick 当前阶段帧从 0 开始，60帧/秒。Fade 0..1 是整场视觉淡入、战后淡出强度。演出避免全屏闪烁和过度遮挡。Sky 可关闭，关键预警和玩法绑定的世界元素仍需显示。原版 1280×720 画面地面约 y=385，塔顶高度约 265px，2×2 方块，保持近景角色区明亮可读。远景建筑与巨物可占屏。实机后继续迭代。
- Vigil: Omen 共 840 帧，前 100 帧宁静，100..260 睁眼，260..355 追踪玩家，355..435 注视左侧钟楼顶 s.Left-(0,190)，435 首次打击，435..570 塔楼断裂钟落桥毁，之后混沌入侵。战斗阶段 Siege 清怪，Descent 360 帧 Boss 登场，Duel 直至击杀。天空瞳孔看向 s.Focus（世界点）。战中 GazeTick 0 表示无预警，1..72 跟随，73..120 锁定，121 命中，121..145 光柱消退。s.Breach > 0 是破镜后的易伤余帧。战斗主控负责世界坐标危险竖直带、落点和反击计时、真伤判定。画师负责天空到目标的能量汇聚和锁定、钟楼演出和城镇大场景。Won/Lost 240 帧收尾，胜利后时间倒流修复场景。
- Brood: Omen 共 600 帧，0..200 巨舰压入，200..400 侵蚀扩散，400..600 两翼防御阵地升起。Siege 防御实战，Descent 共 360 帧巨兽破土（主要爆发帧 216，中心在 s.Center），Duel 暴君战，Won/Lost 240 帧。两边阵地生命 LeftLife 和 RightLife，0 时损毁。主控负责炮火实判弹道（从左/右地面往上 44 处）、敌人预警、机甲和 UI。EruptionTick 1..72 为钻地暴起预警，73 破土，74..100 退潮，Eruption 为世界落点。Threat 0..100 是侵蚀强度。可用 FieldArt.Get("Leviathan") 等现有用户透明素材。避免在角色周围持续遮挡。
