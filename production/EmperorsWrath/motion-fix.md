# 《泰拉沦陷》1.1.0 · 机动、联机状态边界与武器重铸前缀修复交接（`motion-fix`）

本轮聚焦 `combat-review.md` 中的 **P0-4、P0-5、P2-1** 以及 `hud.md` 提示的死亡/入机甲迟到网络消息边界，独占修改以下 6 个源码文件，未触碰任何其他源码、本地化 `.hjson`、贴图或音频资源：

- `Warhammer40kMod/Common/Players/WalkerPilot.cs`
- `Warhammer40kMod/Common/Players/PowerArmor.cs`
- `Warhammer40kMod/Content/Projectiles/ThrusterImpact.cs`
- `Warhammer40kMod/Common/Systems/SuitOrders.cs`
- `Warhammer40kMod/Content/Items/Weapons/Bolter.cs`
- `Warhammer40kMod/Content/Items/Weapons/Chainsword.cs`

---

## 1. 关键假设与 tML 运行时实证

在修改前直接检视了本机安装的 `tModLoader.dll`（Terraria `1.4.4.9` / tML `2026.10.3.1`）关键方法 IL，得出以下硬事实与设计前提：

1. **tML 重铸前缀应用机制（`Terraria.Item.Prefix(int)`）**：
   - 前缀在生成/重铸时调用 `Item.TryGetPrefixStatMultipliersForItem`，直接对当前 `Item` 实例**一次性就地乘算并取整**：`useAnimation = (int)Math.Round(useAnimation * spd)`、`useTime = (int)Math.Round(useTime * spd)`、`reuseDelay = (int)Math.Round(reuseDelay * spd)`（哥布林重铸前先经 `ResetPrefix()` → `Refresh()` → `SetDefaults()` 复原初值）。
   - 因此物品实例上的 `Item.useTime` / `Item.useAnimation` 已内含前缀倍率；任何在 `CanUseItem` 中硬写常量都会永久抹除前缀，而在回调中累乘 `Item.useTime *= ...` 则会导致每次调用复乘失控。
2. **tML 实际用时与动画时长计算（`CombinedHooks` & `Player.ApplyItemAnimation / ApplyItemTime`）**：
   - `TotalUseTime(useTime, player, item) = Math.Max(1, (int)(useTime * PlayerLoader.UseTimeMultiplier * ItemLoader.UseTimeMultiplier / TotalUseSpeedMultiplier))`（截断取整）。
   - `TotalUseAnimationMultiplier` 先算 `scaledUseTime = Math.Max(1, (int)(item.useTime * (1f / TotalUseSpeedMultiplier)))`，再算 `scaledAnim = Math.Max(1, scaledUseTime * item.useAnimation / item.useTime)`，最终 `TotalAnimationTime = Math.Max(1, (int)(item.useAnimation * rawAnimMult * (scaledAnim / (float)item.useAnimation)))`。
   - 若对爆弹枪右键简单返回固定倍率 `0.25f / 0.75f`，在 `Unreal/Rapid`（前缀后 `useTime = 14`）或 `Sluggish`（`useTime = 19`）或特定攻速加成下，`TotalUseTime` 与 `TotalAnimationTime` 截断失配（如 `T = 3, A = 10` 或 `T = 4, A = 14`），会打出 **4 发（含双克拉肯弹）** 而非 3 发。
3. **右键第三弹与 `CanUseItem` 生命周期（`Player.ItemCheck_Inner` / `ItemCheck_StartActualUse` / `ItemCheck_Shoot`）**：
   - `CanUseItem` 可被多路径（`ItemCheck_CheckCanUse`、快捷药水/增益检查或其他模组）重复或试探性调用，tML 文档明确要求其无副作用。
   - 真正开始一次新动画时，`Player.ApplyItemAnimation` 仅调用一次 `ItemLoader.UseAnimation(sItem, this)`，随后读取 `sItem.reuseDelay` 并把 `Player.ItemUsesThisAnimation` 置 `0`，接着 `ItemCheck_StartActualUse` 读取 `sItem.UseSound`。
   - 每次实际发射时，`ItemCheck_Shoot` 先调用 `ApplyItemTime`（将 `Player.ItemUsesThisAnimation` 递增为 `1 → 2 → 3`），再调用 `CombinedHooks.Shoot`；且 `ItemCheck_OwnerOnlyCode` 内建尊重 `Item.useLimitPerAnimation`。
   - 因此，将右键计数改为读取 `player.ItemUsesThisAnimation` 并把 `reuseDelay / useLimitPerAnimation / UseSound` 迁入 `UseAnimation(Player)`，可保证第三弹（克拉肯弹）**绝不会因重复 `CanUseItem` 调用或慢速前缀下定时器提前归零而重置**。
4. **网络协议兼容假设**：
   - `PacketKind.WalkerState` 与 `PacketKind 80`（`ArmorPacket`）的既有双向字节格式保持 **100% 不变**，不新增/删改任何字段，不触碰 `FieldOrders.cs`。

---

## 2. 逐项改动说明

### 2.1 P0-4：双人无畏空降震地帧数修复 + 迟到机甲状态包防护（`WalkerPilot.cs`）
- **客户端 `_dropSlamTicks` 初始化与防重入**：
  - 新增常量 `DropSlamDuration = 55`、`ServerDropSlamGrace = 10` 及客户端本地结束锁 `_dropSlamLocalLock`（在 `ResetVisualState()` 一并重置）。
  - `WalkerPilot.Receive()` 收到 `flags & 1` 时：
    - `nextSlam == false`：清空 `_dropSlam = false`、`_dropSlamTicks = 0`、`_dropSlamLocalLock = false`。
    - `nextSlam == true && !_dropSlam && !_dropSlamLocalLock`：初始化 `_dropSlam = true; _dropSlamTicks = DropSlamDuration;`（55 帧），驾驶中立即施加初始下坠速度 `Math.Max(velocity.Y, 15.5f)` 并补播单人同款 `"Boost"` 音效。
    - 已有 `_dropSlam == true` 时收到周期 `Sync()` 不会重置倒计时；客户端本地已着陆/入水结束时置 `_dropSlamLocalLock = true`，防止服务端尚未收到着陆前发出的周期 `Sync()` 把客户端重新拉回俯冲态。
  - `UpdateLocomotion(bool authority)` 在超时或入水取消俯冲时同步归零 `_dropSlamTicks = 0`，并在 `authority` 端立即 `Sync()` 通知客户端解除；单人仍严格为 55 帧，专用服 `Salvo()` 给予 `55 + 10` 帧的 RTT 容错窗口（不改变单人行为）。
- **死亡 / 入机甲迟到消息边界**：
  - `UpdateDead()` 在 `MultiplayerClient` 端也立即清理本地 `Model / Descent / Timer / Battery / Secondary / Recoil` 与坐骑（保留 `Refit` 交由服务端 `Leave() -> Sync()` 权威覆盖）。
  - `Receive()` 在完整读完包体字节后，若 `!Player.active || Player.dead || Player.ghost`，保留服务端权威冷却 `RadioDelay / Refit`，丢弃迟到的非 `None` 机甲状态，杜绝向尸体重新挂载机甲、触发 `Touchdown()` 或设置 `_dropSlam`；同时校验 `Mark` 与 `cursor` 浮点有限性。
  - `Input()` 补充 `Player.dead || Player.ghost` 防御检查。
  - `Deploy()` 与 `Receive()` 进入机甲分支立即清理 `PowerArmor` 正在进行的冲刺/俯冲与穿戴动画（`CancelManeuvers(broadcast: false); DonningTimer = 0;`），消除跨帧残留。

### 2.2 P0-5：动力甲冲刺弹体竞态与死亡/入机甲迟到消息修复（`PowerArmor.cs`、`ThrusterImpact.cs`、`SuitOrders.cs`）
- **消除 `ThrusterDashWake` 被服务端提前 `Kill()` 的竞态**：
  - `PowerArmor.StartDash()` 将 `FieldOrders.SendArmorDash(Suit, direction)` 移至 `Projectile.NewProjectile(..., ThrusterDashWake)` **之前**，使 `ArmorNetOp.Dash` 先于 `SyncProjectile` 进入发包队列。
  - `ThrusterDashWake.AI()` 将 `!armor.IsDashing && Projectile.timeLeft > 2` 的提前终止检查限定在归属端（`Projectile.owner == Main.myPlayer`），单人下恒为真行为不变；多人下服务端与远端不再因包序或 1 帧计时差误杀冲刺碰撞体。
  - 同时在 `ThrusterDashWake.AI()` 顶部的存活检查中补充 `owner.GetModPlayer<WalkerPilot>().Model != Order.None`，进入机甲时全端立刻销毁残余冲刺波。
- **死亡 / 进入机甲后的迟到消息过滤**：
  - `SuitOrders.ReceiveArmor()` 客户端分支在收到 `Donning / Dash / DiveStart / DiveLand` 时，若 `target.dead || target.ghost || target.GetModPlayer<WalkerPilot>().Model != Order.None`，干净排空剩余载荷字节并丢弃（`Cancel` 仍放行以清理残留机动态）；`Donning` 额外校验 `!target.mount.Active`。
  - `SuitOrders.ReceiveArmor()` 服务端 `DiveLand` 分支补充 `actor.mount.Active` 拦截。
  - `PowerArmor.StartDash / StartDive / TriggerDiveSlamImpact / StartDonningSequence` 统一补充 `Player.dead || Player.ghost || WalkerPilot.Model != Order.None`（及 `Suit == PowerSuit.None`）纵深防御守卫。

### 2.3 P2-1：`Bolter` 与 `Chainsword` 重铸前缀保护与三发节奏精确化（`Bolter.cs`、`Chainsword.cs`）
- **`Bolter.cs`**：
  - 移除覆写 `Item.useTime / Item.useAnimation` 且重置 `BolterBurstIndex` 的 `CanUseItem` 实现，**全程永不改写 `Item.useTime` / `Item.useAnimation`**（杜绝抹除前缀与每次调用复乘）。
  - `UseTimeMultiplier(player)`：左键返回 `1f`，右键返回 `0.25f`（无前缀 `16 → 4`，`Unreal/Rapid` `14 → 3`）。
  - `UseAnimationMultiplier(player)`：左键返回 `1f`；右键按当前 `CombinedHooks.TotalUseTime(Item.useTime, player, Item) * 3` 反算精确倍率 `(desiredAnim + 0.05f) / scaledAnim`，确保对任意前缀与任意攻速倍率恒有 `TotalAnimationTime == 3 * TotalUseTime`。
  - `UseAnimation(player)`：仅在动画真正启动时设置 `Item.reuseDelay`（右键按 `Item.useTime / 16f` 同比缩放基准 24 帧、左键 `0`）、`Item.useLimitPerAnimation`（右键 `3` 硬上限、左键 `null`）与 `Item.UseSound`（右键 `null`、左键 `LeftUseSound`），并重置 `BolterBurstIndex / BolterBurstTimer`。
  - `Shoot()`：右键阶段号改为 `Math.Clamp(player.ItemUsesThisAnimation - 1, 0, 2)`，确保第 1/2/3 发依次为 `step = 0, 1, 2`（第 3 发恒为克拉肯弹 `ai[0] = 2f`），免疫重复 `CanUseItem` 与慢速前缀超时；同步更新 `BolterBurstIndex` 兼容外部读取。
- **`Chainsword.cs`**：
  - `CanUseItem(player)` 仅保留手持弹幕互斥检查（纯函数、无副作用），不再改写 `Item.useTime`、`Item.useAnimation` 或 `Item.shoot`（`Shoot()` 本身显式分流生成 `ChainswordSawProjectile` / `ChainswordSlash`）。
  - 通过 `UseTimeMultiplier` / `UseAnimationMultiplier` 返回左键 `(16f + 0.05f) / 18f`、右键 `(10f + 0.05f) / 18f`，使无前缀时与原 `16/16`、`10/10` 保持一致，同时随近战攻速前缀同比缩放。
  - `Shoot()` 计算 `ChainswordSlash` 挥砍持续帧 `duration` 时乘入 `prefixScale = Math.Clamp(Item.useAnimation / 18f, 0.5f, 1.5f)`，使 `Light / Legendary / Sluggish` 等前缀不仅保留面板数据，也真实加快/减慢三段连斩挥速（无前缀时 `prefixScale = 1f`，保持原 `17/15/22/21` 帧）。

---

## 3. 验证与回归断言

### 已执行的自动校验
1. **隔离构建（`python3 -B tools/build_local.py`）**：
   - **PASS**：成功打包隔离 `.tmod`（`0 errors`，本任务独占的 6 个源码文件 **0 errors, 0 warnings**；构建输出 SHA-256 `a3e05a099da79a66e9da05dfe8df753f223fbda379c78b757510f4db013fd2e4`）。
   - 注：全仓其余 4 条 `CS0169/CS0649` 警告均位于未触碰的 `Content/Doctrines/DoctrineProjectiles.cs`。
2. **资源与文本校验（`python3 -B tools/check_content.py`）**：**PASS**（698 对中英键、132 张 2px 透明图、35 音效、4 配乐）。
3. **离线精确公式穷举（复现 `tModLoader.dll` 2026.10.3.1 IL）**：
   - 覆盖 `Item.useTime ∈ [10..26]` × `attackSpeed ∈ [0.50..3.00]` 共 **867 组** `(前缀 × 攻速)` 组合：爆弹枪右键 **867/867 全部满足** `TotalAnimationTime == 3 * TotalUseTime` 且单次动画精准发射 **3 发**（含第 3 发克拉肯弹），无 2 发截断、无 4 发溢出、无复乘漂移。
   - 抽样验证：`Bolter` 无前缀 `LMB 16/16, RMB 4/12 reuse 24`；`Unreal/Rapid(14)` `LMB 14/14, RMB 3/9 reuse 21`；`Sluggish(19)` `LMB 19/19, RMB 4/12 reuse 28`。`Chainsword` 无前缀 `LMB 16, RMB 10, Slash(17,15,22)`；`Light(15)` `LMB 13, RMB 8, Slash(14,12,18)`；`Legendary(16)` `LMB 14, RMB 8, Slash(15,13,20)`。

### 集成测试阶段回归断言清单
1. **P0-4 双人无畏空降震地**：
   - 断言 A（双人）：客户端驾驶无畏跳起后右键，客户端立即播放 `Boost` 并以 `16.8 px/tick` 稳定急坠（不在首帧清空 `_dropSlam`），落地后服务端触发超载 `SupportPulse(185)` 与双侧 `SeismicWave(128)`；落地后紧接的周期 `Sync` 不把客户端拉回俯冲态。
   - 断言 B（单人）：单人空中右键仍精确维持 55 帧上限、急坠速度、音效与落地超载震地，无退化。
2. **P0-5 动力甲冲刺命中**：
   - 断言 C（双人）：阿斯塔特/终结者双击方向冲刺撞击敌怪，`ThrusterDashWake` 在全 14/12 帧内不被服务端提前 `Kill()`，稳定造成近战冲撞伤害与 `OnFire3 / Electrified`；冲刺中途上坐骑、受控、死亡或进入机甲时立即销毁弹体。
3. **死亡 / 进入机甲迟到消息**：
   - 断言 D（双人）：玩家冲刺/俯冲/穿戴途中立刻阵亡或部署无畏/骑士，其他客户端收到迟到的 `PacketKind 80` 包时不产生残影、音效、震屏或重入穿戴；阵亡瞬间收到迟到的 `WalkerState(Model != None)` 时不重新上机甲或触发 `Touchdown`，但 `RadioDelay / Refit` 冷却仍准确同步。
4. **P2-1 武器重铸前缀与三发节奏**：
   - 断言 E（单人/双人）：将 `Bolter` 重铸为 `Unreal / Rapid / Sluggish` 后交替左右键射击 ≥10 轮，面板攻速与 `Item.useTime / useAnimation` 恒定不复乘、不还原回 16；每次右键（弹药 ≥3 时）稳定射出 3 发且第 3 发必为金色克拉肯弹（带 `Servo` 音与扩大内爆），弹药仅剩 1–2 发时按真实弹量停射。
   - 断言 F（单人/双人）：将 `Chainsword` 重铸为 `Light / Legendary / Sluggish` 后交替左键三连与右键锯切，面板攻速不丢失，且三段挥砍速度肉眼可见随前缀变化。

---

## 4. 未测试边界与注意事项

- **未启动真实游戏客户端与双人联机实机验证**：按约定仅做隔离构建、tML IL 静态核验与离线数值仿真；高延迟（>150ms RTT）或丢包场景下无畏从极高空（>65 帧）坠落时的服务端超时窗口、以及两客户端在同帧死亡/入机甲的实时表现，仍需在后续联机整合测试中实机验收。
- **跨模组修改 `PlayerLoader.UseAnimationMultiplier` 的极端场景**：`Bolter` 已叠加 `Item.useLimitPerAnimation = 3` 防止外部动画延长倍率产生第 4 发；若外部模组将 `PlayerLoader.UseAnimationMultiplier` 大幅压低至 `< 0.67f`，可能导致第 3 发因总动画被强行截短而无法触发，属外部模组覆写范畴。
