# Outriders Module (Channel 11)

Three optional, replayable mechanized faction warfare events with bespoke 2x2 pixel-art enemies, formation behaviors, full combat states (advance, rush telegraph, hurt recoil, <50% HP damaged tells, articulated death animations), and three obtainable, functional player machines crafted from salvaged parts.

## Channel 11 Action Table (Atlas & `/tf 11 <action> <value>`)

| Channel | Action | Value | Purpose | Prerequisites / Validation (Server-Authoritative) | Win Bit |
| --- | --- | --- | --- | --- | --- |
| `11` | `0` | `0` | Start **Ironscrap Rush** (Orc Scrap Trucks & Rush Horde) | `!Conquest.Busy`, `Conquest.Clean(p)`, cooldown == 0, open surface (`ZoneOverworldHeight`) with solid center & flank ground | `23` |
| `11` | `0` | `1` | Start **Azure Convergence** (Tactical Drone Swarms, Ranged Linkage & Jet Suits) | Same as above | `24` |
| `11` | `0` | `2` | Start **Forge-Battery Protocol** (Machine Legion Minions & 3-Stage Artillery Assembly) | Same as above | `25` |
| `11` | `1` | `0` | **Tactical Field Action** (Event 2: Fire-for-Effect Artillery Salvo at cursor if Assembly >= 34% & ready, or Manual Calibration Weld near Rig; Event 0/1: status readout) | Active Outriders event, `Conquest.Clean(p)`, within `1650px` of arena | — |
| `11` | `2` | `0` | **Safe Tactical Withdrawal** (abort active event cleanly with full cleanup, zero rewards) | Active Outriders event, within `1850px` of arena | — |

## Events & Enemy Rosters

1. **Event 0 — Ironscrap Rush (`bit 23`)**: 3 escalating convoy waves led by armored **Ironscrap Battle-Trucks** (`OutridersScrapTruck`, heavy War-Rig variant in Wave 3) flanked by **Ironscrap Rush Raiders** (`OutridersScrapRunner`) and **Ironscrap Flak Skirmishers** (`OutridersScrapSkirmisher`). Trucks rev & horn-telegraph turbo ram-charges, fire roof flak turrets, deploy backup runners, catch fire & drop burning canisters when damaged (<50% HP), and split apart with a flying turret on death.
2. **Event 1 — Azure Convergence (`bit 24`)**: 3 waves of **Azure Markerlink Drones** (`OutridersAzureDrone`), **Azure Pulse Marksmen** (`OutridersAzureMarksman`), and airborne **Azure Jet Combat Suits** (`OutridersAzureSuit`). Drones orbit Suits with visible cyan **Ranged Linkage** tethers that tighten Suit rail-lance spread & velocity; breaking the drones weakens the Suit and opens clean counterplay.
3. **Event 2 — Forge-Battery Protocol (`bit 25`)**: Defend an interactive non-destructive **Artillery Assembly Rig** (`0% -> 100%` across 3 visual construction stages) against **Brass Servo-Skitters** (`OutridersServoSkitter`), **Voltaic Coil-Walkers** (`OutridersCoilWalker`), and **Siege Automaton Hulks** (`OutridersSiegeAutomaton`). Stand inside the Rig's green/amber brackets to weld (+3.3%/s) and collect dropped glowing **Ordnance Cells** (+10% assembly & +10% integrity). At 34% and 67% the Rig unlocks defensive auto-fire & manual Fire-for-Effect (`/tf 11 1 0`); at 100% the completed twin-rail cannon fires a climax barrage against the Heavy Siege Commander.

## Obtainable Functional Machines & Controls

All salvage drops from enemies and victory payouts (`Conquest.Give` to eligible participants). Craft at any **Anvil** or **Imperial Forge**:

1. **Scrap Ram-Truck Key (`OutridersScrapRigKey`)** — `1x Scrap Rig Engine Core + 6x Riveted Scrap Alloy + 8x Ceramite Bar`
   - **On foot LMB**: Deploy & drive the armored Scrap Ram-Truck (`+18` defense, knockback immunity, no fall damage).
   - **High-speed driving**: Front spiked plow automatically rams hostile enemies ahead.
   - **Mounted LMB**: Fire roof-mounted Twin Scrap-Flak Cannon.
   - **Mounted RMB**: **Turbo Ram Surge** — high-speed fiery plow charge + shockwave (`3.5s` cooldown).
   - **Dismount**: Vanilla Mount key (`R`).

2. **Azure Jet Combat Suit Beacon (`OutridersJetSuitBeacon`)** — `1x Vector Jet Matrix + 6x Azure Markerlink Optic + 8x Ceramite Bar`
   - **On foot LMB**: Equip the Azure Jet Combat Suit (`+16` defense, no fall damage) and deploy **2 Linked Tactical Drones**.
   - **Hold Jump (`Space`) in mid-air**: Vector jet hover & glide (recharging Jet Fuel bar shown on HUD).
   - **Mounted LMB**: Twin Pulse-Rail Cannon — both orbiting Drones immediately fire synchronized convergent rail bolts at your cursor/marked foe!
   - **Mounted RMB**: **Vector Jet-Dash & Micro-Missile Salvo** — crisp directional jet-dash + 4 homing micro-missiles prioritizing Drone-marked targets (`3s` cooldown).
   - **Exit Suit**: Vanilla Mount key (`R`).

3. **Siege Artillery Battery Beacon (`OutridersArtilleryBeacon`)** — `1x Siege Artillery Core + 6x Forge-Stamped Cogplate + 8x Ceramite Bar`
   - **LMB**: Deploy or relocate an autonomous **Siege Artillery Battery** on solid ground near cursor (spawns 2 orbiting point-defense micro-servos and autonomously shells enemies with high-arc explosive rounds for 5 minutes).
   - **RMB**: **Fire-for-Effect** — designate cursor coordinates for an immediate 3-shell Overcharged Artillery Barrage (`4s` cooldown).

## Recommended Gameplay Test Route

1. Move to an open surface field and run `/tf 11 0 0` (Ironscrap Rush). Observe Scrap Trucks ram-telegraphing, damaged (<50% HP) burning hoods, and articulated split-turret death animations across 3 waves. Verify `bit 23` and salvage payout (`Riveted Scrap Alloy` + `Scrap Rig Engine Core`).
2. Craft `OutridersScrapRigKey` at an Anvil/Imperial Forge. Left-click to drive, plow-ram enemies at speed, fire roof flak (LMB), trigger Turbo Ram Surge (RMB), and dismount (`R`).
3. Run `/tf 11 0 1` (Azure Convergence). Observe cyan Markerlink tethers between orbiting Drones and Jet Suits; kill Drones to break linkage, defeat all 3 waves, verify `bit 24`, craft `OutridersJetSuitBeacon`, and test mid-air Jet Hover, LMB synchronized Drone-Suit rail fire, and RMB Vector Dash + Missiles.
4. Run `/tf 11 0 2` (Forge-Battery Protocol). Stand in the Rig zone to weld, grab dropped Ordnance Cells, test `/tf 11 1 0` Fire-for-Effect once >=34%, push to 100%, defeat the Heavy Siege Automaton Commander, verify `bit 25`, craft `OutridersArtilleryBeacon`, and test LMB deployment + RMB 3-shell barrage.
5. Verify fail-safe cleanup: start any event and run `/tf 11 2 0` (or walk >1650px away for 7s) to confirm immediate removal of all event NPCs and enemy projectiles with zero tile changes and no reward grant.

## Decisions & Limits

- **Zero SpriteBatch Begin/End & Zero Tile Destruction**: All world-space set pieces, drone linkage tethers, articulated death animations, units, and machines render inside vanilla-begun `PreDraw`, `PlayerDrawLayer`, and `LegacyGameInterfaceLayer` passes using 2x2 pixel primitives.
- **Safe-Area Protection**: Outriders enemies return `false` from `CanHitNPC` so friendly Town NPCs are never attacked; no tiles are ever placed or destroyed during combat or assembly.
- **Multiplayer Sync**: Event state syncs via `NetSend`/`NetReceive` on join plus throttled `Conquest.Packet(11)` broadcasts; player machine mounts and projectiles use native Terraria owner/server sync with zero client progression grants.
- **Capped Client Effects**: Death animation pool is capped at 28 slots and respects `BattleEffects.Reduced` and `Main.dedServ`.
