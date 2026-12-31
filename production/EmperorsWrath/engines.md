# `engines` 模块交接文档（《泰拉沦陷》1.1.0 · B 章）

本模块负责 **两台机甲（无畏机甲 / 帝国骑士）** 与 **重火力战术支援（轨道轰炸 / 雷翼空袭 / 补给空投）** 的 1.1.0 全面升级。所有工作均基于用户现有 1.0.0 素材与代码体系完成，未增删物品/NPC/配方/贴图数量，未改地形，未改动公共 UI/调试/协议根文件及原始 `.hjson` 本地化文件。

---

## 一、真实操作与玩法机制

### 1. 保留的既有操控与按键
- **无新增抢占按键**：完全沿用现有按键与交互逻辑（离舱仍为 `Eject` 默认 `V` 或坐骑键，不抢占 `O` / 跳跃 / 方向键）。
- **快速治疗兼容**：完整保留 `On_Player.QuickHeal` 与 `CanUseItem` 闸门；在驾驶舱内手持治疗药水按左/右键开火不会误喝药水，按「快速治疗」键可正常回血并遵守药水冷却。
- **支持手持预瞄标定**：在地表且冷却就绪时，手持 `OrbitalTargeter` / `AirstrikePod` / `DropFlare` / `DreadnoughtCore` / `KnightCore` 将在世界空间显示轻量地面标定预览（轨道炮显示 `±76px` 精确轰击走廊、空袭显示 `±224px` 含 8 条弹道刻度、空投显示落点框、机甲显示降落净空框），超距或无落点时自动降暗提示。

### 2. 无畏机甲（`DreadnoughtCore` · 持续 35s / 离舱整备 25s）
- **辨识度入场（`FallTime = 54` 帧，与压力测试兼容）**：
  - 降落区出现蓝金双侧地面标定框、收敛高度环与下降引导线。
  - 最后 36 帧反推引擎点火（橙红双喷流 + `Boost` 音效 + 地面气浪吹散烟尘）。
  - 触地瞬间机身沿脚底锚点产生液压下蹲回弹（`_landSquash`），迸发地面椭圆冲击环、弹跳碎石铁片、烟尘与临时焦痕（不改地形），同时由权威端触发一次 **着陆冲击波**（`SupportPulse` 模式 3，65 伤 / 105px 半径）清开围堵敌怪。
- **厚重步态与起落**：
  - 步伐交替播放 `Step` 与 `Servo`、扬尘；跳跃时背喷口喷出稳定尾焰，从高处落地自动触发膝部缓震压缩、重脚踏声与小范围尘环。
- **左键旋转机炮与散热系统**：
  - 使用共享 `GetMuzzle()` 坐标（对齐精灵右侧枪口 `(+56 * Facing, -46)`，贴墙时自动回退至 `Player.Center` 防止穿墙且视觉枪口火光同步回退），保证 **枪口走向与实际弹道 100% 一致**。
  - 发射高速机炮弹（46 伤），每发向后抛出旋转弹壳（`Brass`），并积累枪管热量（`Heat 0..100`）；热量 ≥ 55 时机炮进入预热高速连射（射击间隔 `6 → 5` 帧，绝不锁死射击，保证持续火力与压力测试稳定）。
  - **每第 4 发为高爆曳光弹**（54 伤 + 高穿甲 28），命中或击墙时触发微型高爆（`SupportPulse` 微爆，60px 半径，附带灼烧）。
  - 枪口随热量呈现暗铁 → 暗红 → 亮橙像素辉光；停火冷却时从背部排气管（`(-26 * Facing, -86)`）有节奏地喷出蒸汽烟柱并伴随轻度泄压声。
- **右键升级玩法 · 震地 / 空降震地（`Seismic Slam` & `Drop-Slam`）**：
  - **地面右键**：立即释放厚重震地（148 伤 / 148px 半径），附加 `Electrified` 与 `BrokenArmor` 并对非首领敌怪施加短距上挑击飞；向左右释放强化 `SeismicWave`（108 伤）；并在 12 帧后爆发第二段 **余震冲击环**（利用 `localNPCHitCooldown = 10` 无需额外弹幕即可二次打击未撤离敌怪），附带大范围碎石、烟尘与焦痕。
  - **空中右键（新玩法：空降震地）**：空中不再无效，而是立即启动液压急坠（`_dropSlam`，垂直加速下砸，伴随电弧与推进尾焰）；触地瞬间自动引爆 **超载震地**（185 伤 / 182px 半径 / 更强余震、双倍碎石与更高速 `SeismicWave` 128 伤）。若落水或超时 55 帧自动安全解除，不卡死。

### 3. 帝国骑士（`KnightCore` · 持续 45s / 离舱整备 35s）
- **辨识度入场与步态**：
  - 降落区为金青色大型标定框，反推引擎为高能蓝白等离子喷流；着陆伴随深沉低频 `Landing` + `Servo` 泄压、大范围液压缓震与 **110 伤 / 140px 着陆冲击波**。
  - 迈步节拍比无畏更沉稳低沉，高速奔跑时伴随轻微镜头脚步震颤（服从 `CameraImpulse` 设置）。
- **左键重型穿甲炮与后坐/散热**：
  - 精确对齐精灵炮口 `(+74 * Facing, -90)`，开火时车身出现明显向后液压后坐位移与微仰角，并触发炮口冲击环、角状炮口焰与炮尾蒸汽泄压。
  - 炮弹升级为高初速重型轨道穿甲炮（215 伤 / 穿甲 48 / 穿透 6 目标 / `extraUpdates = 2`），沿途留下一串马赫冲击环，每次穿透造成 `Electrified` + `BrokenArmor` 与碎屑迸发，最终撞墙/耗尽穿透时触发震荡微爆（52% 伤害）。
  - 炮口蓄热呈现蓝白电浆光泽，准星外围显示实时装填进度弧。
- **右键升级玩法 · 肩部六联发射仓顺序锁定齐射（`Staggered 6-Pod Lock-On Salvo`）**：
  - 不再同帧堆叠发射，而是由权威端自动扫描光标附近 300px 内最多 6 个可见有效敌怪（轮询分配锁敌，单首领则饱和集中，无敌怪时沿光标展开散布），在 18 帧内按 **每 3 帧 1 发** 从精灵肩部 3×2 红色导弹仓（`(-44.. -32, -148.. -142)`）逐管点火升空！
  - 发射管逐一闪光并喷出背焰与烟雾；导弹先垂直拉高越过顶点，随后锁定实时目标位置（`ai[2] = npc.whoAmI + 2`，目标阵亡后平滑落向最后坐标）俯冲轰炸。
  - 6 发依次落地形成连绵重爆节奏（每发 112 伤 / 88% 范围爆破 / 106px 半径），附带双层火环、热破片、黑灰浓烟、地面焦痕与暖色局部光照闪烁。

### 4. 轨道轰炸（`OrbitalTargeter` · 最强火力层级 · 共用冷却 60s）
严格落实 **「标定 → 短暂聚能 → 点亮冲击 → 余烬冷却」** 四拍节奏与 **视觉/伤害边界 1:1 一致**：
1. **标定阶段（首次使用 8 秒确认窗 + 确认后 1.4 秒预警）**：
   - 未确认时在目标点绘制 `±76px` 双红金走廊线、内指箭头、旋转准星与 8 秒倒计时弧（HUD 同步显示倒计时条）。
   - 确认后锁定 `±76px` 精准红线走廊（与 `SupportPulse.Column` 完全一致），滚动下行警告箭纹并播放两段递增警报。
2. **短暂聚能阶段（`Age 85..119`，约 0.58 秒）**：
   - 播放 `Overload` 低频充能与 `Strike` 预热音；高空形成双层收缩聚能光环，四周电弧从 `±76px` 边界向中轴汇拢，地表电光碎屑轻微上浮。
   - **环境光压暗蓄势**：通过 `EngineVisualsSystem.ModifySunLightColor` 对附近 2000px 内的环境光施加克制的冷蓝压暗（严格受 `ReduceFlashes` 限制，绝不黑屏或刺眼）。
3. **点亮 → 最强冲击阶段（`Age 120..170`）**：
   - **最强权威伤害**：垂直光柱 `SupportPulse(ai0=1)` 升级至 **420 伤 / 穿甲 55 / 每 10 帧命中一次**，附加 `Electrified` + `OnFire3` + `Ichor`；同时引爆 **地面扩散冲击波** `SupportPulse(ai0=4)`（**240 伤 / 穿甲 45**，按与视觉冲击环完全相同的缓动曲线从 `28px` 扩散至 `215px`）。
   - **视觉与边界严格一致**：外层电浆鞘总宽 `152px`（即精确 `±76px`），与预警红线和 `SupportPulse.Column(Site)` 伤害盒 1:1 对齐；内含高速下行电浆纹、边界电弧、白炽核心与地表马赫冲击冠。
   - **环境光、碎片与烟尘**：触发最重一档震屏（强度 14，受 `CameraImpulse` 控制）、短暂青白环境光脉冲（减闪模式自动压低至 ≤13% 强度）、38 块弹跳炽热碎块 V 形喷发、18 团灰黑烟尘与电离蒸汽柱、三重扩散地面冲击波与冷却耗时 280 帧的青色地表焦痕（零地形改动）。
   - **友伤边界公平一致**：呼叫者自伤仍严格限制在 `SupportPulse.Column(Site)` 红线范围内且最多触发一次（105 伤）。
4. **余烬阶段（`Age 171..225`）**：光柱收缩为灼热余痕通道，漂浮电离余烬、上升余烟与缓慢冷却的焦痕，自然收尾。

### 5. 雷翼空袭（`AirstrikePod` · 共用冷却 35s）与补给空投（`DropFlare` · 共用冷却 45s）
- **雷翼空袭**：
  - 地面标定升级为 `±224px` 完整轰炸走廊，带从左至右推进的方向箭纹、8 条精确落点刻度（随战机逼近依次高亮）以及在落点中心升起的红橙色目标烟雾信号弹。
  - `ThunderWing` 战机带动态俯仰倾角、蓝白尾焰、翼尖拉烟、掠空音爆轻震及挂载点发射火光。
  - 8 枚俯冲重型火箭（185 伤 / 118px 范围爆破）按走廊依次引爆，每发触发火金双环、15 块碎石弹片、浓黑硝烟、焦痕与局部暖橙环境光闪烁。
- **补给空投**：
  - 新增落点标定框、末端反推焰与地面尘浪、触地椭圆冲击环/碎屑/焦痕、舱门开启蒸汽泄压与内部金光提示，开箱掉落与原有逻辑完全一致。

---

## 二、联机权威、性能与兼容性处理

1. **零新增 `FieldOrders.cs` 协议改动**：
   - 未修改 `FieldOrders.cs` 与 `PacketKind`。所有机甲与支援权威判定仍位于服务端/单人主机（冷却、消耗、落点验证、发射授权、伤害弹幕通过 `FieldOrders.Friendly → AuthorizedShot` 派发）。
   - 仅在我们独占的 `WalkerPilot.Sync / Receive` 中于 `Model != Order.None` 分支末尾附加 2 字节（`byte Heat`, `byte stateFlags`），两端读写严格对称。
   - **双人视觉零额外带宽同步**：`CannonShell.AI` 与 `SupportRocket.AI` 在首帧触发 `WalkerPilot.NotifyClientShot` / `NotifyClientPodLaunch`，因此在双人联机中，远端队友也能实时看到机甲开火后坐、枪口焰、抛壳与六联仓逐管点火，无需高频发包。
2. **专用服务器与性能保护**：
   - `EngineVisualsSystem`、`SupportView` 均标记 `[Autoload(Side = ModSide.Client)]`；所有光照、粒子、音效与绘制均以 `!Main.dedServ` 保护。
   - `EngineVisualsSystem` 采用固定容量结构体对象池（碎屑上限 96、烟尘 56、焦痕 20、冲击环 20），零每帧堆分配；开启 `BattleEffects.Options.ReduceFlashes` 时自动减半粒子/碎屑/烟尘并将环境光偏移上限压低至 13%，无全屏闪烁、无时间停顿。
3. **防改地形与存档安全**：
   - 零 `WorldGen` 改块或炸块调用；碎屑仅通过 `Collision.SolidCollision` 弹跳，焦痕为纯客户端 `PostDrawTiles` 覆层。
   - `WalkerPilot.SaveData / LoadData` 保持 `supportDelay` / `walkerDelay` 键与上限完全不变；死亡、离舱、断线、切世界均完整清理视觉与队列状态。
4. **压力测试兼容（`tools/rehearsal/FieldTest/Benchmark.cs`）**：
   - 保留 `FallTime = 54`（确保 64 帧内成功上机甲）、骑士 45s 续航、左键产生 `CannonShell`、右键产生 6 发 `SupportRocket`、持药开火不误耗与 `QuickHeal` 正常。
5. **可回滚开关**：
   - 所有原始 PNG 与 ID 保持未变；`EngineEffects.LegacyEffects`（`Warhammer40kMod/Common/Graphics/EngineVisuals.cs`）可一键切回 1.0.0 精简几何视觉。

---

## 三、涉及文件清单

### 修改的独占文件
- `Warhammer40kMod/Common/Players/WalkerPilot.cs`
- `Warhammer40kMod/Common/Graphics/WalkerLayer.cs`
- `Warhammer40kMod/Content/Mounts/Walkers.cs`
- `Warhammer40kMod/Common/Systems/SupportOrders.cs`
- `Warhammer40kMod/Content/Projectiles/Inbound.cs`
- `Warhammer40kMod/Content/Projectiles/SupportWeapons.cs`

### 新增的机甲支援专属文件
- `Warhammer40kMod/Common/Graphics/EngineVisuals.cs`（`EngineEffects`、`EngineVisualsSystem`）

### 交接产物
- `production/EmperorsWrath/engines.json`
- `production/EmperorsWrath/engines.md`

### 保持未改动但检查确认兼容的文件
- `Warhammer40kMod/Content/Items/Support/SupportItems.cs`（6 件物品 ID、配方、战利品表完整保留）

---

## 四、给集成者的特别标注

### 1. 需合并的本地化文本（`production/EmperorsWrath/engines.json`）
共 10 对中英键（扁平路径相对 `Mods.Warhammer40kMod`）：
- **新增 3 个驾驶 HUD 状态键**（代码中已内置 `EngineEffects.SafeText` 运行时中英兜底，未合并前亦不显示裸键）：
  - `Support.SalvoFiring`
  - `Support.DropSlam`
  - `Support.DropReady`
- **建议更新的 4 条物品说明与 3 条手册说明**（体现 1.1.0 升级玩法，占位符与既有键名不变）：
  - `Items.DreadnoughtCore.Tooltip`
  - `Items.KnightCore.Tooltip`
  - `Items.AirstrikePod.Tooltip`
  - `Items.OrbitalTargeter.Tooltip`
  - `Manual.B9`、`Manual.B10`、`Manual.B11`

### 2. 已有驾驶 HUD 的优化标注（`WalkerLayer.cs` -> `SupportView.DrawHud`）
- 保持原有右下角锚点及 `TheatreSky.CommanderIndex` 避让逻辑不变，不与首领血条冲突。
- **新增优化内容**：
  1. 机甲面板微扩至 `276×94`，在电量条上增加了 **右键技能耗电刻度线**（骑士 36%、无畏 25%）；
  2. 在电量条下方增加一条 6px 紧凑 **武器热力/散热条**（冷却排气时高亮青白）；
  3. 右上特技状态栏可动态显示 `齐射中 / SALVO` 与 `空降震地 / DROP SLAM`；
  4. 轨道打击待确认提示框新增 8 秒实时倒计时进度条。
- 若后续集成统一 HUD 布局，可直接读取 `WalkerPilot` 的公开内部属性：`Heat`、`Venting`、`DropSlamming`、`SalvoActive`、`PrimaryReloadRatio`、`MarkTime`。

### 3. 按键与调试入口建议
- **按键**：无新增键位，沿用 `Eject`（默认 `V`）。
- **调试面板建议入口**：现有 `DebugControls.cs` 的「支援 / SupportTab」已覆盖无畏、骑士、离舱、重置冷却、空投、空袭、轨道标记/确认/取消；整合者可选添加一个开关挂载 `EngineEffects.LegacyEffects` 用于 1.0.0 / 1.1.0 视觉对照与回滚测试。

---

## 五、隔离构建与校验记录

执行命令：
```bash
python3 -B tools/build_local.py
python3 -B tools/check_content.py
```

1. **本模块编译状态**：**0 错误，0 警告**（上述 7 个修改/新增文件均无任何报错或警告）。
2. **并行构建时观察到的其他模块未完工报错（未触碰，仅记录供集成者知悉）**：
   - `Common/Doctrines/DoctrinePlayer.cs(34,50)`: `CS0273` (`DebugUnlockAll.set` 访问修饰符限制)
   - `Common/Doctrines/DoctrineUI.cs(420,425,430,437)`: `CS0103` (`LegionDebugApi` 未定义)
   - `Content/Doctrines/DoctrineProjectiles.cs(571,32)`: `CS8310` (`new(float, float)` 乘法)
3. **内容校验结果**：`python3 -B tools/check_content.py` 全部通过（469 对中英键、60 物品、26 NPC、132 张 2px 网格透明图、35 音效、4 配乐）。

---

## 六、测试与复测建议

1. **单人实机手感测试**：
   - 打开 `O` 调试面板「支援」页，分别测试无畏与骑士降落入场、跑跳着陆、左键连射观察枪口焰与瞄准线重合度及停火散热蒸汽。
   - 无畏分别在地面与跳跃至空中按右键，核对地面震地+余震与空中急坠空降震地。
   - 骑士在多怪场景按右键，观察肩部 6 管顺序喷火锁敌齐射与连环爆炸。
   - 依次测试补给空投、雷翼 8 弹道空袭（观察地面红烟与轰炸走廊）以及轨道轰炸（观察未确认预览 → 8 秒标定 → 短暂聚能压暗环境光 → 精确 `±76px` 最强光柱与地面扩散冲击波 → 余烬焦痕，确认零地形破坏）。
2. **减闪与震屏测试**：在模组设置开启 `ReduceFlashes` 并将 `CameraImpulse` 设为 `0`，重测轨道轰炸与骑士齐射，确认无刺眼闪烁、无震屏且粒子/烟尘减半。
3. **压力测试与快速治疗回归**：待其他模块编译通过后运行 `python3 -B tools/rehearsal/run.py --release --stress`，确认骑士上舱、持药开火、`QuickHeal`、6 发导弹、炮弹计数与帧间隔全部通过。
4. **双人联机测试**：两名客户端同时在地表分别驾驶无畏与骑士并互相呼叫空袭与轨道打击，确认远端队友可见降落反推、开火枪口焰/抛壳、六联仓逐管发射、轨道聚能与环境光，且无重复伤害或状态失步。
