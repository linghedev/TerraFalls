# 《泰拉沦陷》1.2.0 · 三线章节招牌武器（Trophies）交接说明

命名空间：`Warhammer40kMod.Content.Trophies`  
定档基准：与现有终局武器「六印风暴长矛」（`StormLance`，伤害 130 / 间隔 20 / 黄色稀有度 / 卖价 8 金 / 穿甲 24–28）同档。三件武器均**未编写合成配方或掉落来源**，供主集成在 A/B/C 章节奖励或战利品表统一接入。

---

## 一、精确内部名称与定位

| 章节 | 物品类名（`ModItem`） | 中文 / 英文名 | 职业 / 稀有度 / 面板 | 关联弹幕类名（`ModProjectile`） |
| --- | --- | --- | --- | --- |
| A《亚空间降临》 | `VigilPrism` | 守望棱镜 / `Vigil Prism` | 魔法 / 黄色 / 108 伤、22 间隔、12 魔、18 穿甲、8g50s | `VigilMirrorProj`、`VigilBeamProj` |
| B《帝皇之怒》 | `OathGlaive` | 誓约战刃 / `Oath Glaive` | 近战 / 黄色 / 126 伤、20 间隔、16 穿甲、8g50s（支持近战前缀） | `OathGlaiveSwingProj`、`OathGlaiveThrowProj`、`OathWaveProj` |
| C《虫巢降临》 | `BroodMortar` | 虫巢孢囊迫击炮 / `Brood Mortar` | 远程 / 黄色 / 116 伤、26 间隔、14 穿甲、8g50s（免弹药） | `BroodPodProj`、`BroodBlastProj`、`BroodGlobProj` |

辅助状态与渲染类型（同在 `Warhammer40kMod.Content.Trophies`）：
- `TrophyAssets`（`ModSystem`）：客户端缓存既有透明 PNG 纹理引用，专服不加载，`Unload()` 清空。
- `TrophyPlayer`（`ModPlayer`）：纯瞬态连段/涌动/后坐/FIFO 序号状态，**不写入存档**，在 `UpdateDead` / `OnRespawn` / `OnEnterWorld` 自动清零。
- `TrophyWeaponLayer`（`PlayerDrawLayer`）：绘制三件武器手持分层形态与本地孢囊数量微指示点。
- `TrophyArt`（`internal static`）：统一处理背包图标（`PreDrawInInventory`）、掉落形态（`PreDrawInWorld`）与 2×2 粗像素战时特效。

---

## 二、操作方式与战斗节奏

### 1. `VigilPrism`（守望棱镜 · 借镜反射与二次瞄准）
- **右键（部署悬浮棱镜）**：在光标处部署 `VigilMirrorProj`（最远 540 px，自动沿视线避开实心墙面），最多同时存在 2 面，超出自动解散最早一面；单面持续 18 秒，不产生被动触碰伤害。支持 `ItemsThatAllowRepeatedRightClick` 与快速部署动画（0.45×，10 帧），**防空耗且不与主控打架**：`AltFunctionUse` 与 `CanUseItem` 双重校验 14 帧冷却、墙体阻挡（< 28 px）及既有有效棱镜 34 px 同点重复；无效右键不会扣魔，也不会在按住左键连射时卡死主射。
- **左键（主射线与借镜折射）**：
  - 未穿过前方己方棱镜：发射 640 px 贯穿灵能射线（1.00× 伤害，施加暗影焰）。
  - 穿过或贴近前方棱镜 A（要求位于瞄准前半球 `Dot >= 0.25`，38 px 射线吸附 / 48 px 准星吸附，杜绝背身误吸）：主射线在棱镜 A 处截断（单镜 0.60× / 双镜 0.55×），随即由棱镜 A 向光标附近的可见目标（无活体敌怪时兼容训练假人，否则沿光标方向）折射 1.25× 强化青金光束（+6 穿甲，延迟 1 帧）；同发单镜对单一目标总倍率封顶 1.45×。
  - 存在互通视线的第二面棱镜 B（620 px 内）：棱镜 A 折射 0.80× 光束（延迟 1 帧）并向 B 放出 0.40× 切割中继线（延迟 2 帧，为汇聚保留预算），棱镜 B 于第 5 帧向同一焦点放出 0.85× 金白汇聚光束（+12 穿甲），常规双镜焦点汇聚为 1.65×（约 486 裸 DPS），同发多束对同一目标总倍率硬封顶 1.80×，避免四束叠加失衡。

### 2. `BroodMortar`（虫巢孢囊迫击炮 · 熟化孢囊与突触引爆）
- **左键（抛射孢囊）**：发射受重力影响的 `BroodPodProj`，不消耗弹药。直击敌人造成 0.35× 撞击伤害并仅附着首位命中目标（`CanHitNPC` 防止穿透重叠怪同帧多伤），落地则锚定地表；单名玩家上限 5 枚，第 6 枚会自动引爆最早一枚。
- **熟化节奏**：附着或落地后 36 帧（0.6 秒）膨胀熟化（本地脚下进度条 → 熟化青绿脉动环与轻提示音）；爆破倍率由未熟化 0.85× 升至熟化 1.10×、半径由 96 px 扩至 124 px、额外 +12 穿甲，并迸射 3 枚短程腐蚀孢滴 `BroodGlobProj`（各 0.22×，附带剧毒，对附着宿主有 10 帧飞离豁免以向外散射破片而非贴脸三连叠伤）。宿主死亡时附着孢囊会立即自爆；附着在穿墙宿主身上引爆时，`BroodBlastProj` 对宿主自身豁免地形视线截断，确保不炸 0 伤，其余溅射仍遵循墙体遮挡。
- **右键（突触引爆）**：支持 `ItemsThatAllowRepeatedRightClick` 与 0.50× 快节奏触发。**防空耗且不抢主控**：无未引爆孢囊时 `AltFunctionUse` 与 `CanUseItem` 直接返回 `false`，杜绝空动作也不干扰左键连射。有孢囊时按距光标由近及远以 3 帧间隔逐枚引爆（伤害 ×1.22，熟化即 1.34×；半径 +14 px、施加灵液 + 剧毒）；单次引爆 ≥ 3 枚时最后一枚升级为「虫巢裂爆」（×1.36，熟化即 1.50×，最高封顶 1.55×；+24 px、+6 额外穿甲）。

### 3. `OathGlaive`（誓约战刃 · 近战连段与往返召回）
- **左键（近战二段连击）**：
  - 一段「月牙横斩」：104 px 宽幅斩击（1.00× 伤害），冷铁暗金弧光。
  - 二段「前刺突进」：118 px 直线突刺（1.18× 伤害、额外 +8 穿甲），金色破空突刺锥。
  - 连击受玩家近战攻速与近战前缀加成正常缩放。
- **右键（往返投掷与中段急召）**：
  - 在手时：以 0.35×（7 帧）干脆出手动作向前掷出高速旋转的 `OathGlaiveThrowProj`（最远 450 px，14×14 紧凑地形碰撞体避免贴地平投误剐地板；撞墙/触地单次停稳并触发火花转入悬停，绝不无限反弹或钻墙）；到达最远点后原地悬停旋切 10 帧（0.80×），随后加速返手（1.20×）。
  - 飞行中（≥ 7 帧后）再次右键：触发「急召（Snap Recall）」，战刃拉出金色誓约丝线高速直线返手（1.35× 伤害、额外 +10 穿甲）。单名玩家严格限 1 把在飞，飞行期间禁止左键挥斩；若中途切换至其他武器，在飞战刃暂停伤害并立即返手且不授予「誓约涌动」，杜绝切武器绕过限制。
- **接刃联动（「誓约涌动」）**：持刃接住返手战刃，且本次投掷满足**有效飞出距离 ≥ 120 px 或命中过至少 1 名有效目标（含训练假人）**时，获得 2.5 秒（150 帧）誓约涌动状态（并收短残留投掷/急召后摇至 ≤ 2 帧以便即刻衔接断斩），下次左键自动升级为「誓约断斩」（1.55× 近战伤害、122 px 范围、+14 穿甲），并释放穿透 4 敌的金色月弧 `OathWaveProj`。朝脚下地板近距触地返手不会刷出无限「誓约涌动」。

---

## 三、联机权威、专服与存档安全说明

- **零自定义协议依赖与多端生命周期一致**：所有弹幕阶段、光束长度/折射层级/延迟帧、孢囊附着目标与引爆模式、战刃飞行/急召状态均编码在原生 `Projectile.ai[0..2]` 中，通过 `Projectile.NewProjectile` 与 `netUpdate` 自动同步，不改动 `FieldOrders.cs`。`OathGlaiveThrowProj` 与 `BroodPodProj` 的阶段切换、撞墙停稳和返手回收均严格由 `Projectile.owner == Main.myPlayer` 驱动，专服与远端客户端不提前 `Kill()`、不回写 `ai[]` 覆盖急召或附着状态，仅保留断线/死亡/超距/超时兜底清理。
- **防重复伤害与防刷弹**：
  - `VigilBeamProj` 与 `BroodBlastProj` 均只在单一权威帧打开 `CanDamage()`，配合 `usesLocalNPCImmunity = true`、`localNPCHitCooldown = -1`，避免同弹幕多帧重复判定；`VigilBeamProj` 额外通过 `TrophyPlayer` 同发单目标伤害预算封顶（单镜 1.45× / 双镜 1.80×），杜绝多光束过叠；折射/爆破子弹幕仅在 `Projectile.owner == Main.myPlayer` 生成。
  - `BroodPodProj` 重写 `CanHitNPC` 杜绝飞行直击重叠怪同帧多伤；`BroodBlastProj` 仅对附着宿主豁免 `Collision.CanHitLine`（其余溅射严格校验墙体）；`OathWaveProj` 保持 `Collision.CanHitLine` 校验；`VigilPrism` 射线与棱镜部署均走 `Targeting.End` 地形截断。
  - `OathGlaiveThrowProj` 设 `localNPCHitCooldown = 14`，往返节奏清晰且不高频刷伤；角色死亡/断线/超距时所有棱镜、孢囊、飞行战刃自动静默清理（孢囊死亡溶解不误炸）。
- **专用服务器与减闪兼容**：全部纹理请求、绘制、光照与粒子均做 `Main.dedServ` 保护；视觉尊重 `BattleEffects.Reduced`、`BattleEffects.Flash` 与 `CameraImpulse`，无全屏闪烁与每帧堆分配。
- **存档安全**：物品与 `TrophyPlayer` 不写入任何自定义 `TagCompound` 字段，不影响既有 1.1.0 角色/世界存档读写。

---

## 四、复用资源清单（零新增图片/音频）

- **复用透明贴图（`Texture` override + `TrophyAssets` 分层绘制）**：
  - `VigilPrism`：`Content/Items/Weapons/WarpStaff.png`（杖身）+ `Content/NPCs/Bosses/MirrorShard.png`（棱镜冠与悬浮镜本体）+ `Content/Projectiles/PlasmaBoltProjectile.png`（射线弹幕占位纹理）。
  - `BroodMortar`：`Content/Items/Weapons/SonicBlaster.png`（重炮底盘）+ `Assets/Field/SporeNest.png`（炮膛孢巢与孢囊本体）+ `Content/NPCs/Bosses/BlightBud.png`（爆破与孢滴占位纹理）。
  - `OathGlaive`：`Content/Items/Weapons/StormLance.png`（长柄主体）+ `Content/Items/Weapons/PowerSword.png`（月牙刃锋与金弧占位纹理）。
- **复用音效（`Assets/Sounds/*.wav`，通过 `BattleEffects.Play` 调用）**：
  - `VigilPrism`：`Blink`、`Las`、`Split`、`Warp`
  - `BroodMortar`：`Spit`、`Burst`、`Chitin`、`Wave`、`Overload`、`Ready`
  - `OathGlaive`：`Cleave`、`Rush`、`Strike`、`Honours`、`Ready`

---

## 五、涉及文件

- [TrophyState.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/TrophyState.cs)
- [TrophyArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/TrophyArt.cs)
- [VigilPrism.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/VigilPrism.cs)
- [BroodMortar.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/BroodMortar.cs)
- [OathGlaive.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Trophies/OathGlaive.cs)
- [Trophies.json](/Users/linghe/project/terraria/production/ThreeFronts/Trophies.json)
- [Trophies.md](/Users/linghe/project/terraria/production/ThreeFronts/Trophies.md)

---

## 六、测试建议（主集成接入后）

1. **本地化合并核对**：将 `production/ThreeFronts/Trophies.json` 合并入中英 HJSON 后，在背包悬停三把武器确认名称、多行说明及动态状态行（棱镜数 / 孢囊与熟化数 / 誓约涌动状态）无缺失键。
2. **资源与防空耗验证**：
   - `VigilPrism`：连续右键点击墙内或同一位置，确认魔力不减少；部署 3 面确认最早一面解散；穿单镜/双镜射击木桩与墙后目标，观察 0→1→5 帧折射汇聚节奏。
   - `BroodMortar`：场内 0 孢囊按右键确认无动作；分别测试直击附着移动目标、落地 0.6 秒熟化与 3 枚以上右键连锁引爆，确认无穿墙误伤且人物死亡时孢囊不残留爆炸。
   - `OathGlaive`：测试左键二段连击、右键掷出撞墙悬停、飞行中二按右键急召、接刃后左键释放誓约断斩与金弧；确认在飞时左键不重复挥砍、右键不刷出第二把战刃。
3. **联机与减闪验证**：双人联机分别以房主与客机身份使用三把武器，核对远端手持分层外观、折射光束、孢囊附着/引爆、战刃急召丝线与单次伤害数值同步；开启 `ReduceFlashes` 验证画面柔和无频闪。

---

## 七、静态复核与局限说明

- **本轮针对复核报告（P0-11 / P0-12 / P1-13）静态校对结果**：
  - 已完成 `TrophyState.cs`、`OathGlaive.cs`、`VigilPrism.cs`、`BroodMortar.cs` 与 `Trophies.json` / `Trophies.md` 同步修正及源码级静态校验（JSON 合法性、方法签名、联机多端状态流、单发伤害预算与文案一致性）。
  - 遵循约束未改动本体 HJSON、配方、战利品表或其他目录文件，未新增图像/音频，未运行 tModLoader 打包或启动游戏进程。
- **已知局限**：需待主集成合并 `Trophies.json`、统一编译并在单人及专服联机实机中复测三把武器手感与边界情况（如 H6 场景交互物旁右键、专服延迟下战刃急召与接刃判定）。
