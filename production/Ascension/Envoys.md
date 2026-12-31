# Module: Envoys (Channel 2)

## Overview
Provides 34 original named faction envoys (`EnvoysEmissary : ModNPC`) across all 34 factions (`0..33`), conditionally spawned near each `Conquest.Post(f)` with hysteresis cleanup, interactive bilingual dialogue (`CanChat` / `GetChat` / `SetChatButtons` / `OnChatButtonClicked`), modular 2px-logical-pixel unit rendering with per-faction silhouettes/wargear/idle animations (`EnvoysArt`), and 34 distinct, obtainable, cycle-free field missions across 6 gameplay archetypes.

## Channel / Action / Value & Prerequisite Table (for Parent Atlas & `/tf` Wiring)

| Channel | Action | Value | Prerequisites | Behavior (Server / SP) | Client / UI Notes |
|---:|---:|---:|---|---|---|
| `2` | `0` | `0..33` (`f`) | `Conquest.Clean(p)` (for Rank 0/1 progression); player within `260px` of `Conquest.Post(f)` or active envoy `f` | **Rank 0**: `Conquest.Advance(p, f, 0)`, opens mission & prints briefing.<br>**Rank 1**: evaluates mission objective; if met, `Conquest.Advance(p, f, 1)`, fairly spends stackable supplies (if delivery, skipping favorited slots + MP `SyncEquipment` & `OpConsumeSync`), prints return story + `/tf 3 0 <f>` notice; otherwise prints live smart hint.<br>**Rank 2**: instructs `/tf 3 0 <f>` or clicking local Trial button.<br>**Rank 3**: delivers unique epilogue & FX. | Primary envoy button & `/tf 2 0 <f>`. At **Rank 2**, clicking the envoy's local **Begin Trial** button dispatches `Conquest.Send(3, 0, f)` directly (with `Conquest.Busy` & module-3 safety checks). |
| `2` | `1` | `0..33` (`f`) | `Conquest.Clean(p)`, `Conquest.Rank(p, f) == 1`, faction `f` is a `FieldSignal` mission (`14, 16, 17, 27, 31, 33`) and player is in required site/zone/time | Locks the field signal / telemetry uplink for faction `f`, syncs progress via `Conquest.Packet(2)`, notifies player. | Optional explicit trigger (`/tf 2 1 <f>` or Atlas button). All 6 signal missions **also auto-lock after 2 seconds** in the target zone/condition so players are never blocked if they don't type slash commands. |
| `2` | `2` | `0..33` (`f`) | Active player (no proximity required, combat-compatible) | Echoes `[CharName — Faction] Status(p, f)` to the player via `Words.Tell`. | Remote status/hint lookup for Atlas or `/tf 2 2 <f>`. |

### Status API
- `EnvoysSystem.Status(Player p, int value)` returns a concise bilingual smart hint for Atlas and chat:
  - Rank 0: envoy name + home site to visit.
  - Rank 1: live progress counters / site checkboxes / favorited-item warning / ready-to-turn-in prompt.
  - Rank 2: direct instruction to talk to envoy or run `/tf 3 0 <f>`.
  - Rank 3: cleared epilogue indicator.

## 34 Characters & Field Mission Matrix

All missions use **only 1.2 items**, vanilla Terraria zones/items, and stated `Conquest` APIs. Weapons, armor, and walker cores are **never consumed** (inspection only). Supply deliveries use modest stackable quantities, skip favorited slots, accept both world-gen ore variants (`IronBar`/`LeadBar`), and sync spent slots on both server and owning client.

| ID | Faction | Home | Envoy (EN / ZH) | Archetype | Objective |
|---:|---|---:|---|---|---|
| 00 | Dark Angels | 1 Cathedral | Castellan Vaelen / 堡主瓦伦 | Gear Proof | Show `PlasmaGun` + `OverchargeCore` (not spent) |
| 01 | White Scars | 0 City | Outrider Jebe / 疾骑哲别 | Recon | Reach Sky/Space (`ZoneSkyHeight`), return |
| 02 | Space Wolves | 3 Hive | Pack-Hunter Fenrik / 猎群芬里克 | Field Hunt | Slay 5 hostile foes in Snow (`ZoneSnow`), return |
| 03 | Imperial Fists | 0 City | Warden Torvik / 壁垒守望托维克 | Gear Proof | Wear complete Heavy Power Armor (`Conquest.Suited(p)`) |
| 04 | Blood Angels | 1 Cathedral | Sanguine-Blade Cassiel / 赤翼卡西尔 | Dual Recon | Patrol City (`Near(0)`) AND Hive (`Near(3)`), return |
| 05 | Iron Hands | 2 Works | Iron-Father Korr / 铁父科尔 | Supplies | Deliver 5 `CeramiteBar` + 10 `Wire` (spent) |
| 06 | Ultramarines | 0 City | Tactician Lucian / 战术官卢西安 | Gear Proof | Show `Chainsword` + `Bolter` + 50 `BoltRound` (not spent) |
| 07 | Salamanders | 2 Works | Forge-Speaker Vulkar / 铸语者沃尔卡 | Recon | Reach Underworld (`ZoneUnderworldHeight`), return |
| 08 | Raven Guard | 4 Tomb | Shadow-Scout Kaelis / 影哨凯利斯 | Gear Proof | Wear complete Scout Armor (`ScoutHelmet/Breastplate/Greaves`) |
| 09 | Emperor's Children | 1 Cathedral | Chord-Master Sylvara / 和声大师希尔瓦拉 | Prior War | `Won(17)` Cathedral Site OR `Won(4)` Secrets Arena |
| 10 | Iron Warriors | 2 Works | Siege-Master Pertor / 攻城大师佩托尔 | Supplies | Deliver 100 `BoltRound` + 8 `IronBar`/`LeadBar` (spent) |
| 11 | Night Lords | 4 Tomb | Terror-Stalker Sevros / 夜魇塞夫罗斯 | Field Hunt | Slay 8 hostile foes at Night (`!Main.dayTime`), return |
| 12 | World Eaters | 3 Hive | Reaver-Champion Vorak / 血掠者沃拉克 | Field Hunt | Slay 8 hostile foes within 260px (~16 tiles), return |
| 13 | Death Guard | 3 Hive | Apothecary Gorath / 腐疫药剂师戈拉斯 | Prior War | `Won(3)` Plague Arena OR `Won(19)` Hive Site OR `Won(14)` Jungle |
| 14 | Thousand Sons | 4 Tomb | Scribe-Adept Menkaure / 秘书记门考拉 | Field Signal | Night signal near Cathedral (`!dayTime && Near(1)`), `/tf 2 1 14` or hold 2s |
| 15 | Sons of Horus | 0 City | Spear-Captain Marrak / 矛锋队长玛拉克 | Prior War | `Won(16)` City Site OR `Won(0)` Rescue OR `Won(1)` Last Stand |
| 16 | Word Bearers | 1 Cathedral | Crier-Apostle Malrik / 宣道者玛尔里克 | Field Signal | Cavern broadcast (`ZoneRockLayerHeight`), `/tf 2 1 16` or hold 2s |
| 17 | Alpha Legion | 4 Tomb | Operative Cypher-Nine / 九号特工赛弗 | Field Signal | City dead-drop (`Near(0)`), `/tf 2 1 17` or hold 2s |
| 18 | Black Templars | 1 Cathedral | Marshal Hadrian / 元帅哈德里安 | Gear Proof | Show `PowerSword`, `Eviscerator`, or `OathGlaive` (not spent) |
| 19 | Grey Knights | 1 Cathedral | Justicar Aurelius / 裁决官奥雷利乌斯 | Field Hunt | Slay 6 foes with Defense ≥20 in Underworld/Dungeon/Night |
| 20 | Deathwatch | 3 Hive | Watch-Sergeant Corvus / 守望军士科尔乌斯 | Field Hunt | Slay 8 foes in Jungle (`ZoneJungle`) OR near Hive (`Near(3)`) |
| 21 | Black Legion | 2 Works | Oath-Breaker Draven / 破誓者德雷文 | Prior War | `Count(p) >= 2` OR any Champion Arena (`Won(2..5)`) |
| 22 | Blood Ravens | 4 Tomb | Archivist Solon / 典藏官索伦 | Dual Recon | Visit Cathedral (`Near(1)`) AND Great Works (`Near(2)`), return |
| 23 | Carcharodons | 3 Hive | Void-Reaver Tangaroa / 虚渊猎手坦加罗亚 | Recon | Visit Ocean (`ZoneBeach`) & submerge (`wet`), return |
| 24 | Imperial Guard | 0 City | Commissar-Captain Brek / 政委连长布雷克 | Supplies | Deliver 50 `BoltRound` + 5 `HealingPotion` (spent) |
| 25 | Golden Guardians | 0 City | Shield-Tribune Valerion / 盾卫护民官瓦莱里昂 | Prior War + Gear | `Suited(p)` AND (`Won(1)` OR `Won(21)` OR `Count(p) >= 3`) |
| 26 | Battle Sisters | 1 Cathedral | Canoness Seraphina / 圣女院长塞拉菲娜 | Supplies | Deliver 4 `CeramiteBar` + 20 `Torch` (spent) |
| 27 | Mechanists | 2 Works | Magos-Tech Veridia / 铸机贤者维里迪亚 | Field Signal | Tomb conduit ping (`Near(4)`), `/tf 2 1 27` or hold 2s |
| 28 | Titans & Knights | 2 Works | Princeps Morvane / 机长莫尔文 | Gear Proof | Show `DreadnoughtCore` OR `KnightCore` (not spent) |
| 29 | Chaos Daemons | 3 Hive | Herald-Speaker Xylar / 先驱语者赛拉尔 | Field Hunt | Slay 8 foes in Evil biome, Underworld, or Hive at Night |
| 30 | Hive Brood | 3 Hive | Synapse-Seer Vexith / 突触先知维克西斯 | Prior War | `Won(19)` Hive Site OR `Won(6)` Hive Interior |
| 31 | Tomb Dynasty | 4 Tomb | Chrono-Warden Nekhbet / 时序守望涅赫贝特 | Field Signal | Desert or Great Works phase-node, `/tf 2 1 31` or hold 2s |
| 32 | Scrap Raiders | 2 Works | Mek-Boss Krumpa / 技霸克鲁帕 | Supplies | Deliver 4 `CeramiteBar`/`CeramiteScrap` + 10 `IronBar`/`LeadBar` (spent) |
| 33 | Azure Vanguard | 4 Tomb | Pathfinder Shas'Vela / 寻路者沙斯·维拉 | Dual Signal | Overworld away from Tomb AND Hive Fringe, `/tf 2 1 33` or hold 2s |

## Decisions, Sync & Limits
- **Single Parameterized Friendly ModNPC (`EnvoysEmissary`)**: Avoids polluting town-NPC housing slots, bestiary blanks, or saving 34 transient NPCs in world files. Spawns conditionally within `1850px` of `Conquest.Post(f)` and cleans up beyond `2450px` (600px hysteresis) or if `Post(f) == Vector2.Zero`.
- **Multiplayer Inventory Sync**: Terraria ignores server->owner `MessageID.SyncEquipment` when `Main.ServerSideCharacter` is false. On supply turn-in, the server sends both `SyncEquipment` (for SSC & peers) and a targeted `Conquest.Packet(2)` (`OpConsumeSync`) to the owning client, which deducts the exact slots and echoes `SyncEquipment` back.
- **No Cycles / No Lock-Ins**: No mission requires bits `7..11` (final avatars/finale) or `22` (titan built). The two missions referencing `Conquest.Count(p)` (21, 25) both include independent `Conquest.Won(...)` OR-paths, and 32 factions have zero `Count` dependency.
- **Performance & Visuals**: No `SpriteBatch.Begin/End`, throttled scans (spawn/cleanup every 20 ticks, recon/signal every 15 ticks), capped particles, respects `Main.dedServ` and `BattleEffects.Reduced`.

## Concise Gameplay Test Route
1. **Spawn & Visuals**: Visit Site 0 (Gothic City); verify envoys `01, 03, 06, 15, 24, 25` spawn at their `Conquest.Post(f)` rooms with distinct silhouettes/idle animations and clean up when leaving beyond ~155 tiles.
2. **Gear Proof (Zero Spend)**: Talk to Tactician Lucian (`f=6`) -> Accept -> carry `Chainsword`, `Bolter`, `50 BoltRound` -> Turn In -> verify Rank becomes `2` and zero items were lost.
3. **Supply Delivery + Net Sync**: Talk to Commissar-Captain Brek (`f=24`) -> Accept -> bring `50 BoltRound` + `5 HealingPotion` (test favoriting them first to confirm protection, then unfavorite) -> Turn In -> verify exact deduction in SP and MP.
4. **Recon & Field Signal**: Accept Outrider Jebe (`f=1`) and ascend to Space (verify instant recon lock notice); accept Operative Cypher-Nine (`f=17`, Tomb) and travel to City -> either run `/tf 2 1 17` or wait 2s -> return & turn in.
5. **Field Hunt**: Accept Reaver-Champion Vorak (`f=12`, Hive) -> kill 8 close-range enemies -> return & turn in.
6. **Trial Dispatch & Epilogue**: At Rank 2, click **Begin Trial** in chat (verifies `Conquest.Send(3, 0, f)` or `/tf 3 0 <f>` guidance when busy/unavailable); once Rank 3, talk again or run `/tf 2 0 <f>` to verify unique epilogue & story recap.
