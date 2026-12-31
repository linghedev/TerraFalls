# 24 军团战场誓约（Oaths）

为 B《帝皇之怒》补强 24 支阿斯塔特军团的持续成长体系：每支军团拥有 1 条符合军团特性的**战场誓约**，穿齐动力甲（阿斯塔特或终结者套）并选中已永久解锁的对应军团后自动追踪；完成后记录永久荣誉并解锁该军团的**专属特长/被动**。

## 核心规则

- **不永久叠加 24 军团**：所有荣誉与进度永久随角色保存，但**仅当前选中且已授勋的军团**在穿齐动力甲、未驾驶机甲时生效其专属特长。切换军团时立即清空旧军团临时状态（击杀回血冷却、短暂增益等），并在本地给出清晰单行提示（已启用特长 / 正在追踪誓约）。
- **防刷与隔离**：
  - 试用模式（`DoctrinePlayer.DebugUnlockAll`）、单人无敌（`DebugProtection.Active`）、靶场演练（`ProvingGround`）、练习防线（`Crusade.World.Sandbox`）、调试刷怪（`BattleOrigin.Test`）、靶场怪（`BattleOrigin.Trial`）、雕像怪、小动物、假人、低血杂兵、首领召唤杂兵（`BattleOrigin.Master != 0 && !boss`）均不计入进度。
  - 在单人无敌或试用期间攻击过的敌人会打上 `TaintedByDebug` 标记，关闭无敌/试用后补最后一刀也无法刷进度；防线战期间开启无敌/试用同样标记整场防线无效。
  - 击杀类誓约要求玩家自身在 8 秒（480 帧）内、1800px 范围内对该敌人造成过有效伤害（或由本人的战技/黑暗连祷造成），地形/岩浆/NPC/无关击杀不计入。
  - 帝国之拳护盾挡弹在附近 1800px 存在测试/靶场 NPC 时禁止计数。
  - 帝皇之子无伤连杀在未完成前任何受伤或死亡都会归零，无法通过切换军团或脱甲规避。
- **单人与专服权威**：
  - 联机下由服务端验证玩家护甲、活体状态、有效弹幕/近战距离及 NPC 有效性后统一推进进度并下发同步；客户端只发送 `RestoreState` 与 `HitReport`，无法自报进度或完成状态。
  - 断线重登由 `OathSystem` 服务端会话缓存（按玩家名记录 `HonoredMask` 与 `Progress[24]`，切世界/卸载清空）与角色 `TagCompound` 存档双向合并，避免丢进度或重复播报。
- **1.1.0 存档兼容**：未新增物品/NPC/弹幕/Buff ID；旧角色缺少 `oathVersion`/`oathHonoredMask`/`oathProgress` 键时安全初始化为 0。

## 新增文件

- `Warhammer40kMod/Common/Oaths/OathData.cs`：24 军团誓约定义（`OathCatalog`）、目标/阵营判定（`OathTargets`）、反作弊校验（`OathValidator`）及双语文本回退（`OathText`，优先读取 `Words.Text`）。
- `Warhammer40kMod/Common/Oaths/OathPlayer.cs`：`OathPlayer : ModPlayer`，实现 K 面板接口、存档读写、切换提示、零分配 `ModifyHitInfo` 命中采集与 24 项专属特长效果。
- `Warhammer40kMod/Common/Oaths/OathTracking.cs`：`OathSystem`（防线胜利监听 + 专服会话缓存）、`OathCombatNpc`（8 槽位归属追踪与击杀判定）、`OathProjectileTracker`（专服弹幕登记 + 帝国之拳护盾拦弹计数）。
- `Warhammer40kMod/Common/Oaths/OathNet.cs`：`partial class FieldOrders`，实现包号 92 收发协议。
- `production/ThreeFronts/Oaths.json`：77 条扁平中英双语文本（无 `Mods.Warhammer40kMod.` 前缀）。
- `production/ThreeFronts/Oaths.md`：本说明文档。

## 集成接口与包号

### K 面板 UI 接口（`namespace Warhammer40kMod.Common.Oaths`）

`public sealed class OathPlayer : ModPlayer`：

- `public int CompletedCount { get; }` — 已完成荣誉总数（0..24）。
- `public bool Honored(LegionId id)` — 指定军团是否已达成誓约。
- `public string Objective(LegionId id)` — 本地化目标文案（含实时计数 `cur/target`，达成后显示 `target/target`）。
- `public string Reward(LegionId id)` — 本地化专属特长说明（穿甲选中该军团时生效）。

### 网络包 92 路由（`Warhammer40kMod/Common/Systems/FieldOrders.cs`）

常量 `FieldOrders.OathsPacketKind`（`(PacketKind)92`），方法签名：

```csharp
internal static void ReceiveOaths(BinaryReader reader, int sender)
```

在 `FieldOrders.Receive(BinaryReader reader, int sender)` 接入：

- **Server 分支**（建议放在 `LegionsPacketKind` 旁边、`if (p.dead || p.ghost) return;` 之前，以便加入恢复包可通行；`HitReport` 内部已强制校验 `!dead && !ghost`）：
  ```csharp
  if (kind == OathsPacketKind) { ReceiveOaths(reader, sender); return; }
  ```
- **MultiplayerClient 分支**：
  ```csharp
  else if (kind == OathsPacketKind) ReceiveOaths(reader, sender);
  ```

### 本地化合并

将 `production/ThreeFronts/Oaths.json` 合并入主 HJSON（合并前 `OathText` 已自带一致的中英回退文本，可直接可读运行）。

## 24 军团目标与可达性自检

| # | 军团 | 解锁节点 | 誓约目标（无作弊路径） | 专属特长（穿甲选中时生效） |
|---|---|---|---|---|
| 0 | DarkAngels 暗黑天使 | 任一防线或骷髅王 | 等离子枪或暗黑天使战技击杀 12 敌（战技常驻可用，等离子枪帝国铸造台可造） | 等离子蓄热-20%、散热+35%，远程+8穿甲/+8%暴击 |
| 1 | WhiteScars 白色疤痕 | 任一防线或早期首领 | 高速移动(>=6.5)、喷射冲刺或疾风战技击杀 14 敌（动力甲自带冲刺，战技自带疾风突进） | 移速+14%、加速提升，高速移动时伤害+10% |
| 2 | SpaceWolves 太空野狼 | 初始 | 10格内击杀霜火或流血敌 14 名（战技挂霜火，链锯剑挂流血） | 近战攻速+12%、近战附霜火，近距击杀回血4点 |
| 3 | ImperialFists 帝国之拳 | 初始 | 方阵壁垒护盾墙拦截敌方弹幕 15 发（对任何远程怪/虫/死灵/混沌开 G 即可） | 防御+10、减伤+6%、免击退，立足地面伤害+10% |
| 4 | BloodAngels 圣血天使 | 初始 | 滞空、俯冲震击或圣血俯冲击杀 12 敌（动力甲喷射跳/俯冲与战技均满足） | 近战伤害+12%、跃升强化，空中近战+8%暴击，近战击杀短暂回血 |
| 5 | IronHands 钢铁之手 | 王朝或机械首领 | >=50%血或伺服护盾下击杀重甲/死灵/180+血敌 10 名（死灵战士185血/16防即满足） | 防御+8、减伤+6%，>=60%血时伤害+10%/穿甲+12 |
| 6 | Ultramarines 极限战士 | 初始 | 穿甲赢得 1 场正式防线防御战（蜂巢诱饵/墓穴钥匙/亚空间信标均可制作并无限重打） | 全伤害+7%、暴击+6%、移速+8%，战技冷却-8% |
| 7 | Salamanders 火蜥蜴 | 初始 | 击杀燃烧或浸油敌人 16 名（战技施加灼烧+浸油，喷射冲刺/热熔枪亦可点燃） | 防御+6、免灼烧，攻击点燃目标并对燃烧敌伤害+10% |
| 8 | RavenGuard 暗鸦守卫 | 初始 | 暴击斩杀或暗影闪袭战技期间击杀 14 敌（战技必暴且自带+12%暴击） | 仇恨-350、暴击+10%、移速+10%，穿甲+12且暴伤+8% |
| 9 | EmperorsChildren 帝皇之子 | 欢愉首领或裂隙 | 无伤连杀 10 敌（受伤重置；战技音波混乱击退利于无伤控场） | 攻速+12%、移速+8%，>=90%血时伤害+12%/暴击+6% |
| 10 | IronWarriors 钢铁勇士 | 王朝/裂隙/机械 | 击杀灵液破甲敌或用攻城炮火/爆弹枪/高斯枪/雷霆战锤击杀 14 敌 | 穿甲+14、远程伤害+10%、防御+6%，对首领与高防敌伤害+12% |
| 11 | NightLords 午夜领主 | 裂隙或骷髅王 | 夜间或对恐惧印记敌人击杀 14 名（自然入夜或白昼开战技挂恐惧均可） | 夜间/地下伤害+10%/暴击+8%，对恐惧/混乱/流血敌伤害+12% |
| 12 | WorldEaters 吞世者 | 恐虐首领或裂隙 | <=75%血或屠夫之钉狂暴下用近战/战技击杀 14 敌（战技持续5秒狂暴窗口） | 近战攻速+10%、近战伤害+10~24%(随失血提升)，近战击杀回血3点 |
| 13 | DeathGuard 死亡守卫 | 纳垢首领或裂隙 | 击杀中毒/酸毒/灵液/咒火敌 16 名（战技毒雾直接挂酸毒） | 免中毒/酸毒、减伤+8%、生命恢复+3，对毒素/破甲敌伤害+10% |
| 14 | ThousandSons 千子 | 奸奇首领或裂隙 | 魔法武器或灵能幻刃战技击杀 16 敌（战技本身为魔法伤害，另有亚空间法杖等） | 魔法伤害+12%、魔力上限+40、魔耗-12%、回蓝提升 |
| 15 | SonsOfHorus 荷鲁斯之子 | 3 首领或全防线 | 斩首积分 8 分（300+血精英=1，正式首领=4；战帮军官319~447血、武士虫385血均计1分） | 穿甲+12、暴击+8%，对首领及300+血精英伤害+12% |
| 16 | WordBearers 怀言者 | 裂隙或 2 首领 | 击杀受黑暗连祷/暗影焰/咒火敌 12 名（战技法阵同时挂三者） | 魔法+10%/全伤+5%，击杀减益敌后3秒暴击+8%/移速+12% |
| 17 | AlphaLegion 阿尔法军团 | 2 防线或 2 首领 | 22格外远距狙杀或由九头蛇诱饵击杀 14 敌（诱饵660px瞬光狙击） | 仇恨-400、远程伤害+8%/暴击+8%，对20格外目标伤害+12% |
| 18 | BlackTemplars 黑色圣堂 | 虫巢或腐化/血腥首领 | 帝国近战武器（链锯剑/剔骨者/动力剑/雷霆战锤）或远征誓言期间近战击杀 14 敌 | 近战伤害+12%/攻速+8%、免击退混乱，持近战时防御+8 |
| 19 | GreyKnights 灰骑士 | 任一恶魔首领或肉后双防线 | 驱逐混沌战士/战帮/恶魔 15 名（裂隙防线单场19+只，地狱恶魔亦计） | 减伤+8%、免混乱/咒火/暗影焰，对混沌恶魔与首领伤害+12% |
| 20 | Deathwatch 死亡守望 | 异形首领 | 清除泰伦虫族/太空死灵/异形入侵者 15 名（虫巢/王朝防线单场19+只，丛林/地下自然刷） | 穿甲+10、远程暴击+8%，对异形与首领伤害+14% |
| 21 | BlackLegion 黑色军团 | 4 首领或通关 | 2 次战帅凯旋（任一正式首领击杀或任一正式防线胜利各+1） | 全伤害+10%、穿甲+12、暴击+6%、减伤+5% |
| 22 | BloodRavens 血鸦 | 任一防线或肉后 | 击杀预视标记目标或魔法/远程暴击斩杀 12 敌（战技直接标记3~4名高血敌人） | 全暴击+10%、魔法/远程伤害+8%，对标记或减益目标伤害+10% |
| 23 | Carcharodons 噬人鲨 | 虫巢或蜂王 | 用近战或虚空鲨袭处决流血或半血以下目标 14 名（链锯剑与战技均挂流血，半血后补刀亦算） | 穿甲+10、近战附链锯流血，对<=50%血敌人伤害+15% |

## 测试方法

1. **单人正常追踪与完成反馈**：
   - 使用正常存档角色穿齐阿斯塔特动力甲（勿开 `/wh40k god`、勿进靶场、勿开试用）。
   - 切至太空野狼 / 暗鸦守卫 / 帝国之拳等初始军团，按规则击杀自然怪或挡弹；确认 K 面板（接入 `OathPlayer` 后）计数实时递增，达成后弹出金色聊天公告、`CombatText` 与 `Honours` 音效粒子。
   - 切换至未完成军团与已完成军团之间来回切换，确认聊天提示清晰，且面板/属性仅生效当前选中军团的 1 项特长（不叠加多个军团）。
2. **反作弊与边界隔离测试**：
   - 开启试用（`/wh40k legion trial`）或无敌（`/wh40k god`）、进入靶场（`/wh40k duel`）、使用调试刷怪（`/wh40k spawn`）或练习防线，确认 24 项誓约进度均为 0 增长；开启无敌打残自然怪再关无敌补刀，确认仍不增长。
   - 选帝皇之子连杀 4 只后挨打一次，确认进度归零并提示中断；完成后再挨打，确认荣誉永不丢失。
   - 脱掉任意一件动力甲或驾驶机甲，确认誓约停止追踪且专属特长立即失效。
3. **1.1.0 存档兼容与专服联机测试**（主集成接入包 92 路由后）：
   - 用 1.1.0 旧角色直接进入单人与专服，确认加载无报错、初始 `CompletedCount == 0`。
   - 专服双人组队：P1 与 P2 分别选中不同军团作战，验证各自主进度独立增长、P1 击杀不会误算给未参与的 P2、一击秒杀与暴击秒杀正常计数、帝国之拳挡弹与极限战士防线胜利由服务端权威结算。
   - 达成 1 项誓约或半途进度后主动断线重登（以及重启专服后重登），验证荣誉与进度完整恢复且不重复触发完成播报。

## 验证与局限

- **已完成验证（实测）**：
  - `python3 -B tools/build_local.py`：隔离编译打包通过，**0 errors, 0 warnings**（产物 `/Users/linghe/project/terraria/obj/release-6wfycvv8/save/Mods/Warhammer40kMod.tmod`，SHA-256：`e7943c6bffd4b1be6d80cea172cd62127087d34915ab5d2ad678ebf4875b2d4d`，未安装至 Mods 目录）。
  - `python3 -B tools/wrath/merge_localization.py --module production/ThreeFronts/Oaths.json`：dry-run 通过（`77 keys | zh: +77 ~0 =0 | en: +77 ~0 =0 | total=784 matched keys | idempotent=True`）。
  - 一致性脚本校验：24 支 `LegionId` 顺序与 `LegionCatalog.All` 完全一致，24 项 `OathGoalKind` 互不重复，77 条中英 key 与 `OathText` 内置回退逐条对齐。
- **当前局限**：
  - 按分工未修改 `FieldOrders.cs`、`DoctrineUI.cs` 与主 HJSON，因此专服联机同步需待主集成接入包 92 路由、K 面板展示需待主集成调用 `OathPlayer` 四项公共接口、正式翻译需待主集成合并 `Oaths.json`（合并前已自带一致的中英回退文案）。
  - 本次仅做隔离编译与本地化/一致性脚本校验，未启动游戏实机进程，实机手感与专服端到端联机回归交由主集成合并后执行。
