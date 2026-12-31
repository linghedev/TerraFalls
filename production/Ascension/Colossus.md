# Ascension Module: Colossus (Channel 8)

Owned files:
- `Warhammer40kMod/Common/Ascension/Colossus/ColossusData.cs`
- `Warhammer40kMod/Common/Ascension/Colossus/ColossusSystem.cs`
- `Warhammer40kMod/Common/Ascension/Colossus/ColossusPilot.cs`
- `Warhammer40kMod/Common/Ascension/Colossus/ColossusControlRelay.cs`
- `Warhammer40kMod/Common/Ascension/Colossus/ColossusProjectiles.cs`
- `Warhammer40kMod/Common/Ascension/Colossus/ColossusArt.cs`
- `Warhammer40kMod/Common/Ascension/Colossus/ColossusHud.cs`
- `production/Ascension/Colossus.json`
- `production/Ascension/Colossus.md`

Namespace: `Warhammer40kMod.Common.Ascension`  
System class: `ColossusSystem : Expedition` (`Channel => 8`, `IsBattle => false`)  
Persistent world victory bit: **bit 22** (`Conquest.Win(22, gantryPos)` on Stage 4 commissioning).

---

## 1. Channel 8 Action Scheme (for Parent Atlas & `/tf 8 <action> <value>`)

| Channel | Action | Value | Prereq / Validation | Effect |
| --- | --- | --- | --- | --- |
| `8` | `0` (`Status`) | `0` | Any active player | Tells localized factory/mech status and sends full state sync to caller. |
| `8` | `1` (`InvestMaterials`) | `0` | `Conquest.Clean(p)`, `!IsBuilt`, near `Site(2)` (`Conquest.Near(p, 2)`), current stage not yet invested, player holds stage materials | Atomically consumes stage materials, marks `MaterialsMask` bit, starts gantry fabrication cycle, syncs & `Conquest.SyncWorld()`. |
| `8` | `2` (`RunProductionTask`) | `0` | `Conquest.Clean(p)`, `!IsBuilt`, near `Site(2)`, current stage invested | Starts active gantry fabrication cycle (or applies +6% forge-press boost on 2s per-player cooldown). Completes stage at 100%; Stage 4 sets **bit 22** and grants `ColossusControlRelay`. |
| `8` | `3` (`ClaimRelay`) | `0` | `Conquest.Clean(p)`, `IsBuilt` (Stage 4 or `Conquest.Won(22)`) | Grants 1 `ColossusControlRelay` via `Conquest.Give` if player does not already hold one. |
| `8` | `4` (`DeployOrBoard`) | `0` | `Conquest.Clean(p)`, `IsBuilt`, `WalkerPilot.Model == Order.None`, no other mount active, clearance & `RefitCooldown == 0` (for drop), boss-combat compatible | Docked -> orbital/rapid drop & board; Stationed within 540px -> immediate cockpit board (preserving Hull/Fuel); Stationed far -> recall & re-drop. |
| `8` | `5` (`Station`) | `0` | Active pilot (`State == Piloted && PilotWhoAmI == p.whoAmI`) | Dismounts cleanly and stations Colossus in place as an autonomous point-defense sentry. |
| `8` | `6` (`Withdraw`) | `0` | Active pilot (when Piloted/Descending) OR any `Conquest.Clean(p)` (when Stationed) | Recalls Colossus to the Factory Drydock at `Site(2)` for repair/refuel & refit cooldown. |
| `8` | `7` (`FieldRefit`) | `0` | `Conquest.Clean(p)`, `IsBuilt`, `State == Docked`, near `Site(2)`, `CeramiteBar x2` | Consumes `CeramiteBar x2` to instantly restore Hull/Fuel to 100% and clear refit cooldown. |
| `8` | `8` (`PilotInput`) | bitmask (`1`=LMB, `2`=RMB, `4`=Station, `8`=Withdraw) | Internal pilot client input (`PilotWhoAmI == p.whoAmI`, throttled every 4 ticks or on transition) | Updates server-authoritative aim, primary Plasma-Rail fire, secondary Quake-Lance Siege Strike, or station/withdraw request. |

### `Status(Player p, int value)` Outputs
- Before completion, materials pending: `Drydock Stage X/4 (<StageName>): Invest Materials`
- Before completion, materials invested: `Drydock Stage X/4 (<StageName>): Production Y%`
- Built & Piloted: `Siege Colossus Active (Pilot: <Name> · Hull X% · Fuel Y%)`
- Built & Stationed: `Siege Colossus Stationed (Hull X% · Fuel Y%)`
- Built & Refitting: `Siege Colossus Refitting (Xs)`
- Built & Ready: `Siege Colossus Ready (Hull X% · Fuel Y%)`

---

## 2. Industrial Production Line (Near `Conquest.Site(2)`) — Material Costs & Tasks

| Stage | Assembly Milestone | Material Investment | Production Task | Visible Gantry Assembly |
| --- | --- | --- | --- | --- |
| `0 -> 1` | Articulated Leg Struts | `CeramiteBar x14`, `Iron/Lead Bar x20`, `Wire x30` | 15s Gantry Hydraulic Weld Cycle near `Site(2)` (boostable) | Blueprint hologram -> Footing clamps -> Full articulated reverse-joint legs & waist drum |
| `1 -> 2` | Reactor Core & Torso Hull | `CeramiteBar x18`, `NecrodermisShard x10`, `HallowedBar x12`, `RiftSeal x1` | 18s Factory Dynamo Cycle near `Site(2)` **and/or** Combat Charge (+4% Hardmode kill / +35% boss kill, capped at 95% until materials invested) | Vaulted armored torso, glowing plasma core, dorsal cooling stacks |
| `2 -> 3` | Superheavy Ordnance Arrays | `CeramiteBar x22`, `TyranidChitin x12`, `HiveSynapse x2`, `DynastySigil x2`, `Cog x30` | 18s Ballistic Proof-Fire Cycle near `Site(2)` **and/or** Combat Calibration (+4% Hardmode kill / +40% boss kill) | Right-arm Twin Plasma-Rail Destructor & left-shoulder Quake-Lance Siege Array mounted & test-cycling |
| `3 -> 4` | Command Prow & Commissioning | `CeramiteBar x26`, `WarpEssence x10`, `TyrantFang x1`, `CrownShard x1`, `ChlorophyteBar x14` | 12s Neural Commissioning Ignition near `Site(2)` -> sets **bit 22**, announces world completion, grants `ColossusControlRelay` | Full ~252px Colossus standing in retracted gantry; bay visibly empties when deployed/stationed! |

- **Save / Rejoin**: `Stage`, `MaterialsMask`, and `TaskProgress` persist in `SaveWorldData`/`LoadWorldData` and sync via `NetSend`/`NetReceive` + `SyncPlayer` -> `Conquest.Packet(8)`. If `Conquest.Won(22)` is set on load, `Stage` auto-reconciles to `4`.
- **Drydock Refit**: While docked, Hull & Fuel regenerate automatically (+4/+5 per tick), or players near `Site(2)` can spend `CeramiteBar x2` (Action 7 / HUD button) for instant 100% refit.

---

## 3. Controls (Zero Compulsory Keybinds) & Combat Mechanics

- **On Foot (`ColossusControlRelay` or Atlas / HUD)**:
  - **LMB** (`ColossusControlRelay`) / HUD `[BOARD]` / Action `4`: Deploy Colossus, board nearby stationed Colossus, or recall & re-drop.
  - **RMB** (`ColossusControlRelay`) / HUD `[WITHDRAW]` / Action `6`: Withdraw stationed Colossus to drydock; before completion near `Site(2)`, smart-advances Invest/Fabricate.
- **Piloting**:
  - **Move / Jump**: Standard movement + jump keys (`ColossusMount`).
  - **LMB**: **Twin Plasma-Rail Destructor** — superheavy piercing paired salvos, sliding arm barrel recoil, Mach rings, armor pen, splash. At `60..99%` Heat, shots enter **Overclock** (+22% damage, wider amber plasma wake, higher pierce).
  - **RMB**: **Quake-Lance Siege Strike** (costs 420/1000 Charge, 3.5s CD) — 3-phase sequence: (1) Braced Siege Lock telegraph with converging corridor rails, (2) Cataclysmic piercing Siege Beam + seismic crater detonation + dramatic upper-chassis **shoulder recoil**, (3) Dorsal cooling vent.
  - **Heat / Charge / Upkeep**: Reactor Charge regenerates faster while braced/stationary; hitting `100%` Heat triggers forced 1.8s Thermal Vent shockwave; Fuel drains slowly during piloting/sentry upkeep; Hull absorbs 40% of incoming boss damage; reaching 0 Fuel or 0 Hull triggers fail-safe emergency withdrawal with 45t pilot i-frames.
  - **Station / Withdraw**: Standard Mount key (`R`) stations in place; `Down + Mount` (`S + R`) withdraws immediately; clickable **`[STATION]`** & **`[WITHDRAW]`** HUD buttons work with mouse only; vanilla Quick Heal (`H`) remains usable.

---

## 4. Safety Guarantees (Boss Battles, Old Walker Anti-Exploit, World Switch)

- **Boss Battle Interaction**: `IsBattle => false` so Colossus never triggers `Conquest.Busy` or blocks boss/event spawns, and can be deployed before or during vanilla/mod boss fights (surface orbital drop or cavern rapid drop when clearance allows). Zero tile destruction.
- **Anti Old-Walker Exploit**: Action `4` rejects if `WalkerPilot.Model != Order.None`; `ColossusPilot.PostUpdate` actively calls `oldWalker.Leave()` if any race condition occurs; `ColossusMount` active causes legacy `WalkerPilot.Deploy` to reject automatically; `CanUseItem` blocks `KnightCore`/`DreadnoughtCore` during descent and piloting.
- **Single-Unit Ownership & Disconnect Safety**: One world Colossus (`PilotWhoAmI`); disconnect, death, ghost, or world unload immediately clears mount, stops beams/inputs, and safely withdraws to drydock.
- **Zero Leaks / Zero SpriteBatch Corruption**: `ClearWorld` & `OnWorldUnload` reset all world/HUD state; `ColossusLink` has `Main.buffNoSave = true`; all world rendering uses `PlayerDrawLayer.DrawDataCache` (zero `SpriteBatch.Begin/End` calls anywhere).

---

## 5. Gameplay Test Route (SP & MP)

1. **Factory Production (SP)**:
   - Travel near Factory `Site(2)` -> verify Drydock Gantry + Stage 1 blueprint & Factory HUD appear.
   - Deliver Stage 0..3 materials via HUD `[INVEST]`, `ColossusControlRelay` RMB, or `/tf 8 1 0`; run `[FABRICATE]` (`/tf 8 2 0`) and/or slay Hardmode enemies/bosses in Stages 1–2.
   - Verify visual piece-by-piece Titan assembly in the gantry, save & reload mid-stage (confirm stage/materials/progress persist), complete Stage 4 -> confirm **bit 22** set, world announcement, and `ColossusControlRelay` granted.
2. **Boss Battle & Mech Feel (SP)**:
   - Deploy Colossus with `ColossusControlRelay` LMB (verify drydock bay empties!).
   - Walk/jump (verify articulated dual-leg gait, landing squash, footstep dust), fire LMB Plasma-Rail into Overclock (60%+ Heat) and trigger Overheat Vent, fire RMB Quake-Lance Siege Strike (verify charge telegraph corridor, braced squat, beam + crater detonation, shoulder recoil).
   - Start an actual boss fight (e.g., Plantera / Golem / Mech / Mod Champion): verify Hull absorbs 40% damage, Quick Heal works, Station (`R` / `[STATION]`) leaves sentry firing at boss, Re-board preserves Hull/Fuel, Withdraw (`S+R` / `[WITHDRAW]` / Relay RMB) returns Titan to drydock.
   - Attempt to use `KnightCore` / `DreadnoughtCore` while piloting or deploy Colossus while inside Knight -> confirm clean mutual-exclusion rejection.
   - Exit to menu and load another world -> confirm zero leftover HUD, mount, buff, or state leak.
3. **Multiplayer Validation (Host + Client)**:
   - Client A invests/fabricates near `Site(2)` -> verify Client B sees gantry stage, progress bar, and welding cues update live.
   - Client A deploys & fires both modes -> verify Client B sees articulated Colossus, gait, recoil, plasma shells, and Siege Beam; verify Client B cannot steal occupied Colossus.
   - Client A stations Colossus -> verify Client B sees sentry shots, can board nearby or withdraw it.
   - Client A disconnects mid-pilot -> verify server auto-withdraws Colossus cleanly with no stuck pilot lock; rejoin -> verify `SyncPlayer`/`NetSend` restores exact state.

---

## 6. Decisions & Limits

- **Single World Colossus**: Mirrors the single industrial drydock at `Site(2)` and prevents MP titan duplication; teammates can share it by stationing/boarding or withdrawing.
- **Fallback Anchor**: If `Conquest.Site(2)` returns `Vector2.Zero` during early/uninitialized worlds, `ResolveGantryPos()` falls back safely near world spawn surface without breaking.
- **No Legacy Edits / No New Assets**: Uses procedural 2x2 pixel-snapped `MagicPixel` rendering for the mech, gantry, beams, and relay emblem, backed by existing author-owned textures for autoload compliance (`KnightCore`, `ImperialKnight`, `PlasmaBoltProjectile`, `OrbitalTargeter`).
