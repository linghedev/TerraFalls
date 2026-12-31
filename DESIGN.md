# Warhammer 40K Terraria Mod (`Warhammer40kMod`) 设计方案与开发路线图

> 这份文件保留起初的范围和里程碑。1.0.0 已实现各章。实际数值、验证和交付范围见 [1.0.0 交付记录](production/STATUS.md)，玩法以[玩家手册](docs/Play.md)为准。

## 1. 项目定位
将《战锤 40,000》的黑暗科幻美学、标志性武器装备与经典敌对势力融入《泰拉瑞亚》原版探索—刷怪—合成—挑战 Boss 的成长闭环中：
- **主角成长线**：玩家通过采集原版矿石与击杀 40K 敌对势力掉落专属材料，在**帝国铸造台**合成**链锯剑 / 双手链锯巨剑（剔骨者）**、**爆弹枪**、**等离子枪**等标志性武装，并逐步锻造**阿斯塔特动力甲**乃至**终结者盔甲**。
- **三大敌对势力**：
  1. **混沌四神（四小贩）及其混沌星际战士与恶魔手下**：恐虐（Khorne）、纳垢（Nurgle）、奸奇（Tzeentch）、色孽（Slaanesh）及黑色军团混沌星际战士。
  2. **泰伦虫巢（Tyranids）**：以群体高速突袭与生物进化为特征的异形虫群。
  3. **太空死灵（Necrons）**：拥有高斯剥离武器与“再生协议”自愈机制的远古机械军团。

---

## 2. 核心机制与合成闭环

### 2.1 专属制造站与材料
| 名称 | 类型 | 获取方式 | 用途 |
| :--- | :--- | :--- | :--- |
| **帝国铸造台 (Imperial Forge)** | 制作站 | 工作台用铁/铅锭 + 石块 + 火把合成 | 锻造陶钢锭、链锯剑、爆弹枪、星际战士动力甲等全部 40K 装备 |
| **腐化陶钢碎片 (Warp-Touched Ceramite)** | 材料 | 混沌星际战士等重甲敌人掉落 | 在帝国铸造台净化锻造为陶钢锭 |
| **陶钢锭 (Ceramite Bar)** | 核心合金 | 由腐化陶钢碎片净化，或由铁/铅锭 + 魔矿/猩红矿锭 + 黑曜石锻造 | 制作星际战士动力甲与帝国标准武器 |
| **泰伦甲壳 (Tyranid Chitin)** | 异形材料 | 泰伦虫巢单位掉落 | 升级双手链锯巨剑、后期异形抗性装备 |
| **活体金属碎片 (Necrodermis Shard)** | 死灵材料 | 太空死灵单位掉落 | 制作高斯武器与高阶终结者护甲 |
| **亚空间精华 (Warp Essence)** | 混沌材料 | 四神恶魔与混沌星际战士掉落 | 制作等离子过载核心、灵能武器与混沌装备 |

### 2.2 星际战士装备体系
- **阿斯塔特动力甲（v0.1 已规划并实装）**：
  - 头盔 / 胸甲 / 护腿三件套，在帝国铸造台使用陶钢锭与对应矿锭合成。
  - 胸甲自带防击退，三件套触发套装奖励“帝皇的死亡天使”：额外防御与减伤、近战/远程伤害加成、免疫流血与着火。
- **终结者盔甲（v0.3 规划）**：
  - 由动力甲 + 活体金属 + 四神精华锻造，附带周期性“铁光环”护盾。

### 2.3 战锤 40K 武器体系
- **链锯剑 (Chainsword)**（v0.1）：左键重劈附加持续撕裂流血；**右键按住启动高转速电锯模式**贴脸高频撕裂敌人。
- **双手链锯巨剑·剔骨者 (Eviscerator)**（v0.1）：链锯剑的巨型双手升级版，超大挥砍半径、高击退与高额撕裂流血，右键可发动重型电锯碾压。
- **阿斯塔特爆弹枪 (Bolter) + .75 爆弹 (Bolt Round)**（v0.1）：火箭推进弹道，命中目标后触发二次质量反应内爆与小范围破甲溅射。
- **帝国等离子枪 (Plasma Gun)**（v0.1）：左键稳定射击，**右键高能过载**发射穿透等离子球并累积屏幕热量条；热量满格强行开火触发过热炸膛自爆（经典 40K 机制）。
- **后续武器（v0.2~v0.3）**：激光枪、动力剑、热熔枪、雷霆战锤、高斯剥离枪、恐虐链锯斧、色孽噪音音爆枪、奸奇亚空间火焰法杖。

---

## 3. 敌对势力与分版本路线图

### v0.1「星际战士起航」（当前开发版本）
- 工程骨架、中英双语本地化（`zh-Hans` / `en-US`）与全套像素贴图
- 帝国铸造台 + 5 种核心材料 + `.75 爆弹`
- 4 把核心武器：链锯剑、双手链锯巨剑（剔骨者）、爆弹枪、等离子枪（含 HUD 热量条与过热炸膛）
- 完整阿斯塔特动力甲三件套（含自定义角色穿着贴图）
- 首批三大势力共 6 个敌对实体：
  - **混沌**：黑色军团混沌星际战士、恐虐放血鬼、奸奇粉红惧妖（死亡分裂为 2 只蓝色惧妖）、奸奇蓝色惧妖
  - **虫巢**：泰伦刀虫（高速突进飞扑）
  - **太空死灵**：太空死灵战士（高斯绿色射线 + 残血再生协议自愈）

### v0.2「异形威胁：虫巢与死灵」
- 新增泰伦枪虫、泰伦武士虫（突触强化光环）、冥工圣甲虫、死灵剥皮者
- 新增首个 Boss：**太空死灵霸主 (Necron Overlord)**（复活球 + 圣甲虫群 + 高斯激光扫描）
- 新增激光枪、动力剑、高斯剥离枪、侦察兵护甲

### v0.3「四神降临：混沌战帮」
- 补齐纳垢与色孽手下：纳垢灵、瘟疫携带着、色孽欲魔
- 实装四神专属混沌星际战士：吞世者狂战士、死亡守卫瘟疫战士、千子红字战士、帝皇之子噪音战士
- 实装 **终结者盔甲**、雷霆战锤、恐虐链锯斧、噪音音爆枪、亚空间火焰法杖

### v0.4「亚空间大魔与虫巢暴君」
- 四小贩终极 Boss：嗜血狂魔、大不净者、万变魔君、守密者
- 虫巢终极 Boss：泰伦暴君 (Hive Tyrant)
- 自定义音效、像素动画精修与多人联机平衡打磨

---

## 4. 目录结构
```text
Warhammer40kMod/
├── Common/
│   ├── Players/        # WarhammerPlayer（等离子热量、过热炸膛、联机同步）
│   ├── Systems/        # PlasmaHeatUISystem（HUD 热量条绘制）
│   └── UI/             # PlasmaHeatBar（界面组件）
├── Content/
│   ├── Buffs/          # ChainsawBleed（链锯撕裂）、PlasmaOverheat（过热灼烧）
│   ├── Items/
│   │   ├── Ammo/       # BoltRound
│   │   ├── Armor/      # AstartesHelmet / AstartesBreastplate / AstartesGreaves
│   │   ├── Materials/  # CeramiteBar / CeramiteScrap / TyranidChitin / NecrodermisShard / WarpEssence
│   │   ├── Placeables/ # ImperialForgeItem
│   │   └── Weapons/    # Chainsword / Eviscerator / Bolter / PlasmaGun
│   ├── NPCs/
│   │   ├── Chaos/      # ChaosSpaceMarine / KhorneBloodletter / TzeentchPinkHorror / TzeentchBlueHorror
│   │   ├── Necrons/    # NecronWarrior
│   │   └── Tyranids/   # TyranidHormagaunt
│   ├── Projectiles/    # BoltProjectile / ChainswordSawProjectile / PlasmaBoltProjectile / GaussBeamProjectile / WarpFlameProjectile
│   └── Tiles/          # ImperialForge
└── Localization/       # zh-Hans_Mods.Warhammer40kMod.hjson & en-US_Mods.Warhammer40kMod.hjson
```
