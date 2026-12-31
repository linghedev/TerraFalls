# Reliquary (Channel 9) — Atlas Wiring & Exploration Sheet

Owns five distinct, optional, replayable landmark exploration adventures across the real world landmarks (`Conquest.Site(0..4)`) and their faction rooms (`Conquest.Post(f)` discovered dynamically via `Conquest.Home(f)`). Zero permanent tile edits, zero mandatory hotkey bindings, isolated guardian/projectile tagging (`ReliquaryUnit`/`ReliquaryShot`), full SP/MP synchronization.

## Channel 9 Action Table (Atlas & `/tf 9 <action> <value>`)

| Channel | Action | Value | Purpose | Server Prerequisites |
| --- | --- | --- | --- | --- |
| `9` | `0` | `0..4` | Start or replay landmark exploration at site `s` (`0=City, 1=Cathedral, 2=Works, 3=Hive, 4=Tomb`). | `!Conquest.Busy`, `Conquest.Clean(p)`, `Conquest.Site(s) != Zero`, `Conquest.Near(p, s, 1900f)`. |
| `9` | `1` | `0` | Interact with nearest eligible world object or Tomb Reanimation Flux (prefers object near cursor aim). | `ReliquarySystem.Active`, player alive/not CCed, within `188px`, 12-tick per-player debounce. |
| `9` | `1` | `1..14` | Interact with specific node index `value - 1` (sent automatically by hover + right-click on world objects). | Same as above; server re-verifies range and node state. |
| `9` | `2` | `0` | Pulse clue bearing & compass distance to next objective (or fold through nearest active Tomb Gate if standing at one). | `ReliquarySystem.Active`, player alive. |
| `9` | `3` | `0` | Cleanly withdraw/abort the current Reliquary exploration (removes all temporary guardians/projectiles). | `ReliquarySystem.Active`, participating player (or SP). |

## `Status(Player p, int value)` Contract for Atlas

- `value` in `0..4`:
  - If Reliquary is active on site `value`: returns live objective progress (e.g. bells/timer, censers/Faith, grid MW/sync/fault, clutches/hatch timer, Tomb pylons/active fluxes/countered count).
  - If idle: returns `Cleared (Replayable)` when `Conquest.Won(16 + value)` is set, `Ready to explore` otherwise, or `Landmark unavailable` if `Conquest.Site(value) == Zero`.
  - If active on another site: indicates which site is currently running.
- Any other `value` (e.g. `> 4` or `< 0`): returns active objective if running, or overall `X/5 landmarks cleared` summary.

## Five Landmarks, Mechanics, Persistent Flags & Unique Functional Rewards

| Site | Persistent Bit | Landmark Adventure | Key World Objects (`Site(s)` + `Post(f)`) | Unique Functional Reward (`ModItem`) |
| --- | --- | --- | --- | --- |
| `0` City | `16` | **Bells of the Watch-Route** | Clue lectern, 3 pitch-ordered Watch-Bells (`I→II→III`) across City Posts, glowing timed Watch-Route chevrons + stride tailwind, ambush raiders, Reliquary Cache. | `ReliquaryWatchBell` (*Watch-Tower Carillon*): Active bell relic granting 8s Watch-Route Stride + treasure/enemy sense + repelling acoustic ring (10s CD). |
| `1` Cathedral | `17` | **Censers of the Unbroken Flame** | Missal clue, Eternal Brazier at `Site(1)`, carried Sacred Flame aura, Faith meter (`0..100`), Warp Cinder hazards, 3 Cold Sanctum Censers at Posts (become refill points on light), Reliquary Cache. | `ReliquarySacredCenser` (*Sanctified Flame Censer*): Accessory shedding sanctuary light, +6% DR & regen above 50% HP, auto Sanctified Flame Purge on low HP/burn (24s CD). |
| `2` Works | `18` | **Grid of the Iron Kiln** | Cog-slate clue, Central Dynamo at `Site(2)`, 3 linked Substation Breakers + Grid Stabilizer across Posts, visible overhead power conduits, Surge Fault venting, telegraphed conduit arcs, Reliquary Cache. | `ReliquaryDynamoCoil` (*Voltaic Grid Coil*): Accessory granting +10% move speed, +12% mining speed, movement static charge discharging a 3-target Chain Voltaic Arc. |
| `3` Hive | `19` | **Clutch of the Synapse** | Auspex clue, 4 pulsing Hive Egg Clutches across Posts, maturing hatch countdown bar/ring (early purge releases weakening pheromone burst; expiry hatches brood reinforcements), Reliquary Cache. | `ReliquaryBioGland` (*Synaptic Pheromone Gland*): Accessory granting Poison/Venom immunity, +1 minion, +8% ranged/summon damage, 9s Acid Spore mark & kill spore burst. |
| `4` Tomb | `20` | **Gates of the Folding Crypt** | Dimensional stele, **2 paired Folding-Space Monolith Gates** + **Phase Prism Switch** across Tomb Posts (safe bidirectional warp + phase-grace), **3 Reanimation Crypt Pylons** tethered to Tomb Guardians, and **live Reanimation Counter** (3.5s emerald tether flux; attacking or interacting shatters it for **40% Phase-Backlash** straight into the linked Pylon!), Tesseract Cache. | `ReliquaryPhaseKey` (*Folding-Space Tesseract*): LMB safe non-solid spatial blink + phase-dodge grace + stasis pulse (7s CD); RMB deploys 16s personal Folding Anchor & recalls to it (5s CD). |

## Gameplay Test Route

1. Travel to each landmark (`0..4`) via Atlas and trigger `/tf 9 0 <site>` (or Atlas button) with a clean character.
2. **Site 0 (City)**: Inspect Clue lectern → ring Bell I → follow golden chevron route for Stride buff → ring Bell II → Bell III → open unlocked Cache → verify `Conquest.Won(16)` and `ReliquaryWatchBell` usability.
3. **Site 1 (Cathedral)**: Draw flame at Eternal Brazier → carry flame to 3 Cold Censers (right-click or stand adjacent 1s), dodging violet Warp Cinder pools → open Cache → verify `Conquest.Won(17)` and `ReliquarySacredCenser`.
4. **Site 2 (Works)**: Energize all 3 Substation Breakers (`12/12 MW`) → engage Grid Stabilizer → vent flashing Surge Fault (RMB or attack) and dodge conduit arcs → open Cache → verify `Conquest.Won(18)` and `ReliquaryDynamoCoil` chain arc.
5. **Site 3 (Hive)**: Purge all 4 Egg Clutches (attack or RMB bio-charge); test both early purge (pheromone burst) and letting one hatch → open Cache → verify `Conquest.Won(19)` and `ReliquaryBioGland`.
6. **Site 4 (Tomb)**: Step through active Folding-Space Gate Pair 1 (RMB or `/tf 9 2`) → flip Phase Prism to unlock Gate Pair 2 → kill a Necron guardian to trigger a green tethered Reanimation Flux → counter it within 3.5s via attack or RMB (`/tf 9 1`) and verify 40% Phase-Backlash hits the linked Pylon → shatter all 3 Pylons → open Tesseract Cache → verify `Conquest.Won(20)` and both LMB blink & RMB Anchor/Recall on `ReliquaryPhaseKey`.
7. **Replay & Teardown**: Re-run `/tf 9 0 4` to verify replay supply payout (no duplicate unique item), test `/tf 9 3` mid-run and leaving landmark bounds for 8s to confirm zero leftover NPCs, projectiles, or tile edits.
