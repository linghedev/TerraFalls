# 《泰拉沦陷》1.1.0 · Arsenal 模块交接说明

负责范围：链锯剑（`Chainsword`）、双手链锯巨剑·剔骨者（`Eviscerator`）、阿斯塔特爆弹枪（`Bolter`）、雷霆战锤（`ThunderHammer`）及同族近战/射击特效管线重制。保留全部既有物品/弹幕内部 ID、合成配方、稀有度、左键基础可用性与靶场（`ProvingGround`）行为。

---

## 一、真实操作与战斗机制

### 1. 链锯剑（`Chainsword`）与剔骨者（`Eviscerator`）
- **左键（链锯剑三段连斩 · `ChainswordSlash`）**
  - 支持单点与按住自动连招（`autoReuse = true`），挥击周期受玩家近战攻速加成影响，并保留 `MeleePrefix() => true` 支持正常近战前缀。
  - **第一段（下劈）**：1.00× 伤害，标准斜下斩，施加「链锯撕裂」（`ChainsawBleed`，240 帧）。
  - **第二段（反手挑锯）**：1.08× 伤害，更紧凑的反手上挑，剑齿反转并沿切线喷射火星与血花。
  - **第三段（重型终结斩）**：1.38× 伤害、1.35× 击退、+4 额外穿甲、更宽范围（75 px）与 300 帧撕裂。
  - 连段窗口约 58 帧；死亡、受控（CC）、切武器或超时自动清零。
- **右键按住（持续锯切 · `ChainswordSawProjectile`）**
  - 按住右键持续指向光标贴身锯切，锯齿咬中敌人时触发定向切线火花与轻微咬合震颤（blade chatter），并快速拉升引擎热量。
- **引擎升温系统（`ArsenalState.ChainRev`，0–100）**
  - 三档热度：冷态（0–34，冷铁银白刀光）、热态（35–74，琥珀金光 + 排气烟火）、红温（75–100，熔岩橙红锯齿刃边 + 更高转速帧率 + 音效升调）。
  - 空转锯切最多预热至 45，命中敌人可推至 100；停手约 44 帧后自然散热。仅在本地玩家持有链锯武器且热量 ≥ 10 时于角色脚下绘制轻量 2px 像素热条。
  - **红温收益**：链锯剑普通连段额外 +15% 伤害与 +4 穿甲；持续锯切命中间隔由 5 帧提速至 4 帧，且获得 +14% 伤害与 +4 穿甲。
  - **锯切转斩联动（Overrev Ripper Finisher）**：右键持续锯切将热量堆至 ≥ 60 后松手接左键，消耗 35 热量直接释放 1.65× 伤害、1.50× 击退、+7 额外穿甲的过载撕裂终结斩。
- **剔骨者（`Eviscerator`）成长差异**
  - 保持双手重型定位：左键按住蓄力横扫（`GreatCleave`，最高 3.35× 伤害，83 px 长臂展）+ 右键重型锯切（`HeavySaw`）。
  - 接入同一引擎热量系统：热态蓄力提速 12%，红温蓄力提速 25% 并附加 +5 穿甲，挥砍刀光升级为三层锯齿熔岩赤金弧带。

### 2. 阿斯塔特爆弹枪（`Bolter`）
- **左键（稳定全自动连射）**
  - 16 帧射击间隔，消耗 1 发 `.75 爆弹`（`BoltRound`）。
  - 逐发触发 `GunEffects.BolterShot`：后坐回缩、枪口轻度上跳、3 帧三层像素制退器膛口焰（`ArsenalGunFlashLayer`）以及带弹跳与微光的黄铜抛壳（`Brass`）。
- **右键（可控三连点射 · Kraken 穿甲收尾）**
  - `useTime = 4`、`useAnimation = 12`、`reuseDelay = 24`，一次扣动最多连续射出 3 发，每发均通过 Terraria 原生弹药流程真实消耗 1 发 `.75 爆弹`（弹药不足会中途停射，尊重侦察兵省弹效果）。
  - 带有递进式可控上跳后坐（第 1→2→3 发弹道略微上抬，玩家可轻压准星控制）。
  - 第 1、2 发（`ai[0] = 1`）：0.86× 直击伤害、更快初速（1.14×）用于快速削甲与压制。
  - 第 3 发克拉肯弹（`ai[0] = 2`）：1.08× 直击伤害、1.24× 初速、额外 +6 穿甲（总 14）、延长破甲至 210 帧、金色火箭尾迹并伴随拉栓回膛音（`Servo`），二段内爆伤害倍率由 0.55× 提升至 0.72×、半径由 60 px 扩至 74 px、内爆穿甲由 12 升至 18。
- **二段质量反应内爆（`BoltProjectile` → `MassDetonation`）**
  - **一段（火箭推进与嵌入）**：飞行阶段加速并留下像素火箭尾迹，命中时沿反方向溅出破甲火花并嵌入目标（或墙面）。
  - **二段（倒计时收缩 → 冲击内爆）**：嵌入后 8 帧锁定收缩环（追踪存活目标），第 6 帧单次权威判定爆炸，绘制双层冲击环与定向破片刺；对直接嵌入目标必中，对周围溅射严格检测 `Collision.CanHitLine`，不穿厚墙作弊。

### 3. 雷霆战锤（`ThunderHammer`）与同族近战
- **左键（轻点快砸 / 按住蓄力释放 · `ThunderHammerSwing`）**
  - **轻点左键**：立即执行沉重下砸，挥锤命中近战目标（1.0× 伤害，保留原版左键即用体验）并向前沿地面释放 `SeismicWave` 与基础 `ThunderImpact`。
  - **按住左键蓄力（最长 48 帧 / 0.8 秒）**：双手高举战锤，锤头产生 15 Hz 像素电弧（避免 60 Hz 高频闪屏），头顶显示 2px 蓄力条；50% 轻响提示，100% 播放 `Ready` 与金青提示环。
  - **释放收益**：近战伤害最高 2.15×、击退 1.5×、额外穿甲 +14；触地生成大范围 `ThunderImpact`（尊重地形视线判定），并放出更长更快的强化 `SeismicWave`；满蓄力额外放出反向余波并自动向周围视线内最多 3 名敌人传导 `ThunderArc` 连锁电弧。直接锤中敌人也会按节流上限触发连锁电弧。
- **右键（脉冲跃击重砸，冷却 2.5 秒 / 150 帧）**
  - 未骑乘坐骑、未挂钩爪且正常重力时：发动一次短距战术跃击（空中则为快速下坠），落地或满 24 帧自动砸出满蓄力震地冲击、双向震波与连锁电弧；跃击期间仅提供短暂 48 帧防摔落保护。
  - **坐骑 / 钩爪 / 反转重力兼容**：不篡改坐骑速度，改为原地立即释放一次满蓄力震地重击与电弧。
  - 冷却结束时若正手持雷霆战锤，会播放低音量 `Ready` 提示音与小型电火花。
- **无畏机甲兼容性（`SeismicWave`）**
  - `WalkerPilot` 生成的 `SeismicWave` 默认 `ai[0] = 0`，保持 48 帧寿命、57 px 高度与单格爬坡逻辑不变，同时免费获得升级后的地面裂隙尾迹与分层锯齿电弧视觉。

---

## 二、多人联机、性能与减闪处理

- **零自定义协议依赖**：所有连段序号、引擎热度档位、爆弹点射阶段、战锤蓄力/跃击状态全部编码在标准 `Projectile.ai[0..2]` 中，随 `Projectile.NewProjectile` 与 `netUpdate` 原生同步，无需修改 `FieldOrders.cs` 或申请 81 号包。
- **归属与防重复伤害**：
  - 子弹幕（`MassDetonation`、`ThunderImpact`、`SeismicWave`、`ThunderArc`）均严格仅由 `Projectile.owner == Main.myPlayer` 生成。
  - 近战弹幕均设 `ownerHitCheck = true`、`usesLocalNPCImmunity = true`、`localNPCHitCooldown = -1`（锯切除外，为 4–5 帧高频咬合）。
  - `ThunderArc` 仅在 `timeLeft == 9` 对指定 `TargetIndex` 单次命中，杜绝连锁重复伤害。
- **性能与无障碍（`BattleEffects` 设置）**：
  - 所有绘制、粒子、光照与音效均保护 `Main.dedServ`，专用服务器零客户端绘制。
  - 严格读取 `BattleEffects.Reduced`、`BattleEffects.Flash` 与 `CameraImpulse`：开启减闪后禁用叠加辉光、降低亮度与粒子数；锯齿电弧采用每 3–4 帧步进伪随机种子，杜绝全屏闪烁或高频频闪；无游戏时间停顿（hitstop）。
- **状态安全**：`ArsenalState` 在 `UpdateDead`、`OnRespawn`、`OnEnterWorld` 以及 `CCed` / `noItems` / 切武器时自动清理连段、散热、后坐与冷却异常。

---

## 三、涉及文件清单

### 修改的独占文件
- [Bolter.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Items/Weapons/Bolter.cs)
- [Chainsword.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Items/Weapons/Chainsword.cs)
- [Eviscerator.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Items/Weapons/Eviscerator.cs)
- [FieldBlades.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Items/Weapons/FieldBlades.cs)
- [ChainswordSawProjectile.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/ChainswordSawProjectile.cs)
- [BoltProjectile.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/BoltProjectile.cs)
- [BladeWaves.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/BladeWaves.cs)
- [GunEffects.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/GunEffects.cs)

### 新增的专用文件
- [ArsenalState.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Players/ArsenalState.cs)
- [ArsenalFx.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/ArsenalFx.cs)
- [ChainswordSlash.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/ChainswordSlash.cs)
- [ThunderHammerSwing.cs](/Users/linghe/project/terraria/Warhammer40kMod/Content/Projectiles/ThunderHammerSwing.cs)

### 交接文件
- [arsenal.json](/Users/linghe/project/terraria/production/EmperorsWrath/arsenal.json)（待集成合并的中英文文本）
- [arsenal.md](/Users/linghe/project/terraria/production/EmperorsWrath/arsenal.md)（本文档）

未新增任何 PNG 或音频文件（全部复用现有 2×2 像素贴图与程序化几何图形，不影响 `tools/check_content.py` 的 132 张贴图与 35 音效校验）。

---

## 四、测试建议与验证步骤

1. **快速领取装备（单人独立测试存档）**
   - `/wh40k kit` 可领取 `Chainsword`、`Eviscerator`、`Bolter`、`BoltRound ×500`。
   - `/wh40k kit weapons` 可领取 `ThunderHammer`、`PowerSword`、`Chainaxe`、`StormLance`。
   - `/wh40k spawn all` 或 `/wh40k spawn legion` 召唤测试敌军。
2. **链锯剑 / 剔骨者测试项**
   - 连续点按/按住左键：确认 1→2→3 段弧线方向（下劈→反手上挑→重斩）与音效/火星差异；检查近战攻速装备加成与重铸近战前缀。
   - 按住右键持续锯切敌人至热条进入红温（≥75）：确认锯齿转速加快、红温刃边亮起、排气冒火星，松右键立即点左键触发过载撕裂终结斩且热量下降 35。
   - 切换武器、被控、死亡复活、退出重进：确认连段与热量归零，无残留弹幕。
3. **爆弹枪测试项**
   - 左键连射：确认每发后坐、膛口焰、黄铜抛壳落地反弹，命中后先出现收缩锁定环再爆炸，墙后敌人不被溅射穿墙误伤。
   - 右键点射：确认 3 发快速点射真实消耗 3 发 `.75 爆弹`；携带仅 1–2 发弹药时测试右键，确认弹尽即停不白嫖弹药；确认第 3 发金色克拉肯弹有更强爆破环与回膛音效。
   - 同时确认 `PlasmaGun` 与 `FieldGun`（如激光枪、热熔枪）仍正常使用 `GunEffects.Recoil`，且 `/wh40k duel`、`/wh40k straight`、`/wh40k pink` 靶场不受任何影响。
4. **雷霆战锤测试项**
   - 左键轻点：立即下砸并放出单道贴地 `SeismicWave`（能爬单格台阶、撞全墙停止）。
   - 左键按住蓄力至 50% / 100% 释放：确认头顶蓄力条、锤头电弧、`Ready` 提示、释放后双向震波 + 最多 3 目标连锁电弧（不穿墙、不重复伤害同一目标）。
   - 右键跃击重砸：地面与空中分别测试，确认 2.5 秒冷却、防摔落仅持续跃击窗口；骑乘坐骑（如 `/wh40k fly` UFO 或矿车）右键，确认改为原地满蓄力震击不劫持坐骑速度。
   - 开启无畏机甲（`DreadnoughtCore`）右键震地，确认 `SeismicWave` 完全兼容。
5. **减闪、震屏与联机测试项**
   - 在模组配置将 `ReduceFlashes` 设为 `true`、`CameraImpulse` 设为 `0`：确认电弧/膛口焰/冲击环明显收敛且镜头完全静止。
   - 双人联机：房主与客户端分别互看对方使用链锯三连、锯切、爆弹三连点射与雷霆战锤蓄力/跃击，确认朝向、动画、内爆与电弧同步且专用服务器无异常日志。

---

## 五、集成注意点与当前限制

- **必须合并的文本**：将 [arsenal.json](/Users/linghe/project/terraria/production/EmperorsWrath/arsenal.json) 中的 8 组中英键合并进 `Warhammer40kMod/Localization/zh-Hans_Mods.Warhammer40kMod.hjson` 与 `en-US_Mods.Warhammer40kMod.hjson`（4 个武器 Tooltip 更新 + 4 个新弹幕 DisplayName 新增）。
- **按键与 UI**：无需新增按键绑定，无需改动现有 UI 或 `FieldOrders.cs`。若整合阶段希望在 HUD 上统一展示链锯热量或战锤右键冷却，可直接读取 `player.GetModPlayer<ArsenalState>()` 的公开字段 `ChainRev`（0–100）与 `HammerSurgeCooldown`（0–150）。
- **调试入口**：现有 `/wh40k kit` 与 `/wh40k kit weapons` 已覆盖所有重制武器，无需新增调试命令。
- **已知边界**：链锯引擎热量（`ChainRev`）在联机中通过挥砍/锯切起始时的 `Projectile.ai` 档位同步视觉表现，未为持续锯切中的微小数帧同步引入高频网络包，以优先保护联机带宽与帧率。
- **隔离编译记录（`python3 -B tools/build_local.py`）**：
  - `arsenal` 负责的全部 12 个源码文件 **0 错误、0 警告**；`tools/check_content.py` 全部通过；`arsenal.json` 结构与键路径校验通过。
  - 编译时观察到其他并行模块尚存在进行中的编译错误（均未修改）：
    - `Common/Doctrines/DoctrinePlayer.cs`（L34 CS0273，L911/L916 CS0246 `DoctrineUISystem`）
    - `Content/Doctrines/DoctrineProjectiles.cs`（L571 CS8310）
    - `Common/Graphics/SuitLayer.cs`（L388/L395 CS0117 `TextureAssets.ArmorLegs`）
    - `Common/Graphics/WalkerLayer.cs`（L242 CS0165 `floor`）
