# Warhammer 40K Terraria Mod (`Warhammer40kMod`)

面向 **tModLoader 1.4.4 (.NET 8)** 的战锤 40K 主题内容 Mod。完整设计路线图请见 [DESIGN.md](./DESIGN.md)。

《泰拉沦陷》的[首幕分镜](./DEMO.md)与[持续开发和实机宣传片提案](./production/PLAN.md)分别说明镜头内容和 Agent 如何接续工作。

## v0.1.3 远征老兵与混沌星际战士

在单人世界按 `O` 或输入 `/wh40k ui` 打开调试面板。领取装备包后穿上阿斯塔特头盔、胸甲和护腿，拿起帝国等离子枪，输入 `/wh40k spawn chaos` 查看敌人接近、举枪和三连发。已有的同名装备自动使用新外观。

动力甲沿用 D 远征老兵的蓝甲白纹，头盔、胸甲与护腿独立穿戴。混沌星际战士沿用 B 圣堂遗甲的骨面、双角与绿核，空手和持枪各有站立、八帧步行和腾空姿势。两套造型都按 2×2 像素一格制作。

贴图已随源码保存。两套角色的网格和色板在 [armor-grid.json](tools/armor-grid.json)，部件定位与动作在 [pack-armor.mjs](tools/pack-armor.mjs)。在仓库根目录使用 Node.js 和 ImageMagick 7 执行 `node tools/pack-armor.mjs`，可在 `obj/armor-export/Content` 检查三个装备图标、三个穿戴图集和一个敌人图集。敌人的枪身取自现有爆弹枪贴图。要写回正式贴图，保存退出游戏并停止监听后执行 `node tools/pack-armor.mjs Warhammer40kMod`，随后重新构建。旧版细节稿可用 `node tools/pack-armor-detail.mjs` 单独导出到 `obj/armor-detail-export`。

### 同风格的七种怪物

恐虐放血鬼、纳垢瘟疫携带者、色孽欲魔、奸奇粉红惧妖和蓝色惧妖、泰伦刀虫、太空死灵战士也采用 2×2 像素网格。每种怪物沿用原来的四帧画布和碰撞范围。刀虫在地面按 0、1、0、2 的顺序跑动，腾空时使用第 3 帧的抬镰姿势，帧号从 0 开始。

单人世界中输入 `/wh40k spawn all` 可召唤混沌星际战士和六种怪物。击败粉红惧妖后会出现两只蓝色惧妖。单独测试分裂可用 `/wh40k spawn tzeentch`，测试刀虫扑击可用 `/wh40k spawn tyranid`。

最终色板及 28 帧像素数据在 [bestiary-grid.json](tools/bestiary-grid.json)。执行 `node tools/pack-bestiary.mjs` 可在 `obj/bestiary-export/Content/NPCs` 查看独立输出。要写回模组，请先保存退出游戏并停止监听，再执行 `node tools/pack-bestiary.mjs Warhammer40kMod` 并重新构建。[制作记录](art_studies/bestiary/README.md) 保留了原始底稿和分帧参数。

## 快速编译与打包

在项目根目录执行一键脚本（已自动处理 macOS 的 `libFNA3D` 动态库映射）：

```bash
./build.sh
```

执行完成后，会自动编译 `Warhammer40kMod.dll` 并生成可加载的 `.tmod` 包到：
`~/Library/Application Support/Terraria/tModLoader/Mods/Warhammer40kMod.tmod`

如果你仅想验证 C# 编译而不触发 `.tmod` 打包，可执行：

```bash
dotnet build Warhammer40kMod/Warhammer40kMod.csproj -p:BuildMod=false
```

## 在游戏中启用

1. 通过 Steam 启动一次 **tModLoader**（用于初始化 `~/Library/Application Support/Terraria/tModLoader/` 目录）。
2. 确保 `Warhammer40kMod.tmod` 位于 tModLoader 的 `Mods/` 目录中（直接执行上面的 `dotnet build` 即会自动生成）。
3. 在游戏主菜单进入 **模组管理（Workshop -> Manage Mods）**，启用 **战锤 40K (Warhammer40kMod)** 并重载模组。

## v0.1 玩法上手

1. 在普通**工作台**用 `铁/铅锭 ×10 + 石块 ×15 + 火把 ×4` 制作 **帝国铸造台 (Imperial Forge)** 并放置。
2. 在帝国铸造台合成 **陶钢锭 (Ceramite Bar)**（可直接用原版矿石合成，也可击杀混沌星际战士掉落的腐化陶钢碎片净化）。
3. 打造 **链锯剑**（右键按住持续电锯撕裂）、**双手链锯巨剑·剔骨者**、**阿斯塔特爆弹枪 + .75 爆弹**、**帝国等离子枪**（右键过载射击，注意右侧/上方热量条，爆表会炸膛！），以及全套 **阿斯塔特动力甲**。
4. 探索地表夜晚、腐化/猩红、地狱、丛林与地下洞穴，迎战**黑色军团混沌星际战士、恐虐放血鬼、会分裂的奸奇粉红/蓝色惧妖、泰伦刀虫、以及具备再生协议的太空死灵战士**！

## 单人调试面板

进入单人世界后按字母 O 或在聊天栏输入 `/wh40k ui` 开关面板，也可以在控制设置中重新绑定。面板不会暂停游戏。
面板最下方左侧的按钮显示下一次切换的目标。白天点击会跳到午夜（00:00），夜里点击会跳到正午（12:00）。切换会推进世界时间，可能触发或结束昼夜事件。
右侧的「锁定时间」可停住当前时刻，角色和战斗照常运行。关闭面板后仍然锁定，手动切换昼夜后会锁在新时刻。再次点击即可恢复时间流动。每次进入世界默认关闭。
领取装备包会把物品发到当前角色，建议使用测试角色并预留背包空间。
可单独召唤七类敌人或一次召唤全部。清除测试怪只移除面板和 `/wh40k spawn` 召出的敌人及其分裂后代，不触发掉落，也不清除已发射的弹幕。
回满生命和清空热量可以分别重置生命值及等离子枪热量与过热状态。

### v0.1.2 单人无敌与 C# 热更新

在调试面板底部切换无敌，或输入 `/wh40k god`。每次进世界默认关闭。开启时恢复满血、阻止受伤与死亡。关闭后已有的负面状态仍会生效。

macOS 上用 VS Code 打开包含 build.sh 的项目根目录，安装 Microsoft C# 扩展，保持 Steam 在线并先退出已有的游戏进程。按 F5 选择「40K • tModLoader (macOS)」。首次启动前会编译并安装本地模组。进入单人世界后试着修改 DebugPanel.OnInitialize 中的按钮文本并保存。调试器成功应用更新且回调收到通知后，游戏会显示 [40K] Hot Reload，并重建已打开的面板。

回调只消费 .NET 已应用的更新。直接通过 Steam 启动不能监听 C# 文件。已创建的物品不会自动重跑 SetDefaults，需要重新领取。新增内容、资源和不受调试器支持的结构改动需要停止调试并重新构建。

### T3 Code 一键热更新（macOS）

保持 Steam 在线，保存并退出已有的 tModLoader。点击项目顶栏的「40K 热更新」（等同于在项目根目录执行 `./hot-reload.sh`）。首次启动会构建并安装本地模组，随后由 .NET 8 SDK 监听 C# 文件并启动游戏，无需 VS Code。保留终端，等模组加载完再修改方法体并保存。终端应显示 `Hot reload of changes succeeded`，单人世界里会提示 `[40K] Hot Reload`。

监听期间只建议修改现有方法体。新增或删除源文件可能触发 dotnet watch 自动重启，建议用测试存档。改动资源、注册内容或项目结构前，先保存退出游戏，再在操作终端按 Ctrl+C 结束监听，重新点击操作以重新打包。热更新只改变当前进程，下一次从 Steam 单独启动前可运行 `./build.sh` 将改动写入模组包。

### 调试飞行

单人模式点击面板底部的飞行开关，或输入 `/wh40k fly` 切换原版 UFO 坐骑。用方向控制移动，松开悬停。会替换当前坐骑，不消耗物品。高空解除前请先降落或开启无敌。

## 录制游戏窗口（macOS 15 及以上）

在游戏已启动且窗口未最小化时，从项目目录运行 [record.sh](./record.sh)。第一次运行会用本机 Swift 编译 [录制工具](./tools/RecordGame.swift)，后续复用。执行命令的宿主应用需要屏幕录制权限。

```bash
./record.sh 30
```

默认录 30 秒，可填 1 到 600 秒。当前带标题栏的窗口可以用 `TRIM_TOP=28 ./record.sh 30` 裁掉上方 28 个逻辑点。无边框或全屏时省略该参数。MP4 文件写到项目的 `recordings/`，等终端输出路径后再打开。录制期间保持游戏在前台，避免暂停和中途改变窗口大小。

工具只选择唯一的 tModLoader 客户端窗口。找不到或有多个候选时会停止。使用应用音频，不采集麦克风，不调整音量。结束后检查视频时长、帧率和音频信号。若音轨静音，检查游戏内的音效、音乐和环境音设置。录制本身不会控制角色或切换界面。
