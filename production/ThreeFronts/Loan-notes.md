# 1.2.0 三线战役机甲借用修正笔记（R-03 / WalkerPilot）

## 改动摘要（`Warhammer40kMod/Common/Players/WalkerPilot.cs`）

1. **`Deploy` 签名与重载兼容**
   - 新增 `internal void Deploy(Order order, bool test, bool loan = false)`，并保留两参转发重载 `internal void Deploy(Order order, bool test) => Deploy(order, test, loan: false);`。
   - 原因：`tools/keycheck/KeyCheck/KeyCheck.cs:429` 通过 `ProbeReflect.Call(Wp, "Deploy", dread, true)` 按 `x.GetParameters().Length == args.Length`（即 `2`）反射查找 `Deploy`。若仅留三参带默认值版本，反射长度变为 `3` 会静默返回 `null`。
   - 普通 C# 调用兼容验证（ECMA-334 §12.6.4.3）：
     - `pilot.Deploy(order, sandbox)`（`SupportOrders.cs:20`）精确匹配两参重载（无默认参数替换，严格优于三参可选重载，无歧义）；
     - `pilot.Deploy(Order.Knight, Scene.Practice, loan: true)`（`ChapterWorld.cs:193`）与三参位置调用均精确匹配三参重载；
     - `KeyCheck.cs:429` 两参反射命中两参重载；全仓无无参类型 `GetMethod("Deploy")` 调用，不会触发 `AmbiguousMatchException`。

2. **借机冷却隔离与 `_test` 真机隔离**
   - `Deploy`：`Refit > 0` 校验改为 `if (Refit > 0 && !test && !loan)`；仅在校验全部通过准备起飞时设 `OnLoan = loan; _test = test; Model = order;`；清理冷却改为 `if (!test && !loan) Refit = 0;`，确保借机既不被个人 `Refit` 阻拦，也不抹掉原有 `Refit`。
   - `Practice => _test` 仅由 `test` 决定：正式 C 章借机（`test = false, loan = true`）下 `Practice == false`，`SupportOrders.Friendly` 仍使用 `wh40k_support`，保持正式战场正常伤害与非测试标签；演练 C 章借机（`test = true, loan = true`）保持 `wh40k_test_support` 隔离。
   - `Leave()`：先暂存 `bool loaned = OnLoan;` 再清 `OnLoan = false;`，仅在 `!_test && !loaned` 时施加 `Refit = Heavy ? 2100 : 1500`，既不扣个人冷却也不清空原有冷却。
   - `SaveData()`：`delay = Math.Max(Refit, Model != Order.None && !_test && !OnLoan ? (Heavy ? 2100 : 1500) : 0)`，存盘时借机不倒扣 35s 冷却、不抹掉原有 `Refit`；因 `OnLoan` 已同步至客户端，联机客户端自动存档/退房存盘亦安全。
   - `PlayerDisconnect()`（仅服务端）：`wait = Model != Order.None && !_test && !OnLoan ? Math.Max(Refit, Heavy ? 2100 : 1500) : Refit;`，传入 `Crusade.World.RememberPilot`，并重置 `OnLoan = false`、`_test = false` 与机甲瞬态字段。
   - `UpdateDead()`（客户端分支）与 `OnEnterWorld()`（`Model == Order.None` 时）均补清 `OnLoan = false`。

3. **中途空投 `CanMount` 失败退还借调次数**
   - 仅在 `PostUpdate()` 空投结束（`--Descent == 0`）且 `Player.mount.Active || Player.gravDir != 1 || !Player.mount.CanMount(MountId, Player)` 分支中，若 `OnLoan && authority`（非客户端），在 `Leave()` 前调用 `Chapters.ChapterWorld.World.RefundLoan(Player)`。
   - 不在 `Deploy()`、`Leave()`、`PlayerDisconnect()`、`UpdateDead()` 等其他位置调用。

## 网络协议与序列化对称复核

- **`PacketKind.WalkerState`（`WalkerPilot.Sync` <-> `SupportOrders.ReadWalker` + `WalkerPilot.Receive`）**：
  - 复用 `Model != Order.None` 负载末尾 `flags` 字节的空闲位 `bit 3 (8)` 承载 `OnLoan`（`bit 0 = _dropSlam`、`bit 1 = _salvoQueue > 0`、`bit 2 = _ventTicks > 0`、`bit 3 = OnLoan`），**零额外字节开销**。
  - `Model == Order.None`：写/读均为 `16B`（`whoAmI(1) + Model(1) + RadioDelay(2) + Refit(2) + MarkTime(2) + Mark(8)`），接收端明确清 `OnLoan = false`。
  - `Model != Order.None`：写/读均为 `32B`（额外 `Timer(2) + Descent(1) + Battery(2) + Secondary(1) + Recoil(1) + Aim(8) + Heat(1) + flags(1)`）；接收端先完整读完所有字节再判 `!Player.active || Player.dead || Player.ghost`（避免流错位并清 `OnLoan = false`），活跃玩家则置 `OnLoan = (flags & 8) != 0`。
  - `Deploy` 在设好 `OnLoan = loan` 后立即 `Sync()`，连同 `SyncPlayer` 与周期同步，确保本机与远端客户端（含中途加入）均可可靠获知 `OnLoan`。
- **其他相关协议复核**：`ReturningPilot`（`ushort × 2`）、`WalkerInput`（`byte + float × 2`）、`AuthorizedShot`（`int + float × 4 + int + float × 4`）、`SaveData`/`LoadData`（`supportDelay`/`walkerDelay`，`OnLoan` 不落盘）均保持对称且无冲突。

## 其他关联文件检查（供主 Agent 参考）

- **无需修改**：
  - `Warhammer40kMod/Common/Systems/SupportOrders.cs`：`pilot.Deploy(order, sandbox)` 与 `ReadWalker`、`Friendly` 均已兼容。
  - `Warhammer40kMod/Common/Chapters/ChapterWorld.cs`：已由另一位 Agent 对接 `pilot.Deploy(Order.Knight, Scene.Practice, loan: true)`、`RefundLoan(Player)`、`RecallWalkers(onlyAbsent)` 与 `PreSaveAndQuit()`。
  - `tools/keycheck/KeyCheck/KeyCheck.cs`：因保留两参转发重载，`KeyCheck.cs:429` 反射调用保持兼容，无需改动（若日后删除两参重载，则需同步调整此处或 `ProbeReflect.Call` 支持默认参数）。
- **可选测试清理（非阻塞）**：
  - `tools/frontcheck/FrontCheck/SingleSuite.cs`（L264、L1063-1066）与 `tools/frontcheck/README.md`（L76、L85）：原单机测试因 R-03 在退机后手动清零 `Refit`；现借机退场后 `Refit` 自然保持为 `0`，该兼容分支不会误触发，可按需收紧断言验证 `refitAfterEject == 0`（含 `DuoSuite.cs:634`）。
