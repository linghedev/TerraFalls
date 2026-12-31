# Epitaph Module (Channel 13) — Twin Cinematic Commander Arenas

Two independent, replayable cinematic arenas built around the mod's existing `KeeperOfSecrets` and `NecronOverlord` Commanders, matching the scope and presentation of Chapters A & C while keeping normal field summons (`SirenPearl` / `RoyalCrown`) completely untouched.

---

## Channel, Actions & Prerequisites

Module system: `Warhammer40kMod.Common.Ascension.EpitaphSystem : Expedition` (`Channel => 13`).

| Command / Call | Action | Value | Prerequisite | World Bit | Behavior |
| --- | --- | --- | --- | --- | --- |
| `/tf 13 0 0` / Atlas | `0` | `0` | `Crusade.World.HasWon(Front.Rift)` + `Crusade.World.HasWon(Order.Secrets) or the rematch was already cleared` + `!Conquest.Busy` + `Conquest.Clean(p)` + open surface with clear left/right flanks | `4` | Starts **Sonic Temple** (`KeeperOfSecrets`). Re-invoking during `Intro` after bit 4 is already won skips straight to `Duel`. |
| `/tf 13 0 1` / Atlas | `0` | `1` | `Crusade.World.HasWon(Front.Dynasty)` + `Crusade.World.HasWon(Order.Overlord) or the rematch was already cleared` + `!Conquest.Busy` + `Conquest.Clean(p)` + open surface with clear left/right flanks | `5` | Starts **Necropolis Tomb** (`NecronOverlord`). Re-invoking during `Intro` after bit 5 is already won skips straight to `Duel`. |
| `/tf 13 1 0` / Optional | `1` | `0` | Active Epitaph arena (`Nearby(p)`) | — | Combat-compatible manual interact: skips `Intro` on replay, triggers the Sonic Temple beat counter within `148px` of the lit floor pad during the gold-cyan window, or overloads a Tomb Spatial Gate within `148px`. (Both arenas can be countered 100% naturally via movement/attacks without using action `1`.) |

`Status(p, 0)` reports **Sonic Temple** gate/progress/live objective; `Status(p, 1)` reports **Necropolis Tomb** gate/progress/live objective.

---

## Gameplay Test Route

### 1. Sonic Temple (`KeeperOfSecrets`, Bit `4`)
1. Ensure **Rift Front** (`Front.Rift`) is cleared on the world (`Crusade.World.HasWon(Front.Rift)`), stand on an open surface with clear ground ±300px on both sides, and ensure no practice/debug mode or active boss/event is running.
2. Run `/tf 13 0 0` (or trigger via Atlas). Verify:
   - **9.5s Intro (`570` ticks)**: Velvet-plum twilight & Celestial Rose-Window Astrolabe unfurl in sky; twin fluted Acoustic Columns & central Rose-Arch Dais materialize; ascending chimes crack the keystone and summon `KeeperOfSecrets`.
   - **Stage I (100% → 65% HP)**: Periodic 2-beat **Resonance Wave** rhythm. Step onto the lit floor counter-pad during the gold-cyan window (or strike the hovering `EpitaphChoirNode` bell once it turns gold-cyan). Hitting 2/2 triggers **Dissonance Breach** (`2.75s` stagger, clears arena projectiles, `+70%` incoming damage).
   - **Stage II (≤ 65% HP — Animated Collapse)**: Brief theatrical hold; Rose-Window fractures into shifted quadrants, flank columns visibly shear & tumble with falling masonry/shockwaves; rhythm escalates to 3 beats.
   - **Stage III (≤ 30% HP)**: Crimson harmonic curtains descend; faster 3-beat crescendo cadence.
   - **Defeat & Reward**: Slaying `KeeperOfSecrets` triggers the unique **4.0s horizontal harmonic-ribbon shatter & Rose-Window restoration** animation, awards `Conquest.Win(4, center)`, existing `Crusade.World.Victory(Order.Secrets, false)` + `DiscordPearl`, and grants `EpitaphSirenLyre` (Resonant Siren-Lyre).
3. **Replay Skip**: Start `/tf 13 0 0` again after bit 4 is set, then re-invoke `/tf 13 0 0` (or `/tf 13 1 0`) during `Intro` to skip straight to `Duel`.

### 2. Necropolis Tomb (`NecronOverlord`, Bit `5`)
1. Ensure **Dynasty Front** (`Front.Dynasty`) is cleared (`Crusade.World.HasWon(Front.Dynasty)`), stand on an open surface with clear flanks.
2. Run `/tf 13 0 1` (or trigger via Atlas). Verify:
   - **10.0s Intro (`600` ticks)**: Gauss Emerald Aurora & Floating Tomb Monolith rise in sky; twin Obsidian Obelisks & Sarcophagus Plinth materialize; emerald Phase Pillar opens and summons `NecronOverlord` (with its existing `ReanimationOrb`).
   - **Stage I (100% → 62% HP)**: Periodic 1-pylon **Spatial Gate** (`EpitaphTombGate`) channels reanimation energy into the Overlord. Destroy the pylon with weapons OR stand within `76px` for `0.5s` to overload it. Collapsing all active gates before the `3.83s` channel finishes triggers **Phase Collapse Breach** (`2.75s` stagger, `+70%` damage, weakens active `ReanimationOrb` by 35%). Failing lets the gate fire a gauss barrage, heal 5% HP, and summon capped Scarabs.
   - **Stage II (≤ 62% HP — Animated Collapse)**: Sky Monolith splits into 4 separated basalt quadrants; flank Obelisks fracture into hovering gravity-tethered monolith blocks; Spatial Gates escalate to dual pylons.
   - **Stage III (≤ 28% HP)**: Outer tesseract ring unlocks; fastest gate cadence.
   - **Defeat & Reward**: Slaying `NecronOverlord` (after its built-in orb revival check) triggers the unique **4.0s bottom-to-top emerald scanline Tesseract Recall** animation, awards `Conquest.Win(5, center)`, existing `Crusade.World.Victory(Order.Overlord, false)` + `CrownShard`, and grants `EpitaphPhaseScythe` (Phase-Gate Warscythe).

### 3. Safety, Separation & Low-Settings Checks
- **Normal Summons**: Summoning `KeeperOfSecrets` with `SirenPearl` or `NecronOverlord` with `RoyalCrown` has `BattleOrigin.Wave == 0` and behaves 100% identically to vanilla mod behavior.
- **Withdrawal / Failure**: Leaving the `1560px` arena radius pauses the boss & starts a `7s` countdown; after `7s` the arena clears ONLY actors/projectiles tagged with its `0x4000..0x7FFF` `Mark` and fades cleanly.
- **Multiplayer & Late Join**: `NetSend`/`NetReceive` + throttled `Conquest.Packet(13)` snapshots share `EpitaphScene.Write`/`Read`, restoring exact sky, collapse state, active ultimate beat/gates, and HUD for late joiners.
- **Low Settings**: Disabling `ShowBattleSky` turns off `EpitaphSky` and lighting tint while keeping all floor brackets, shrinking timing rings, choir bells, spatial gates, and breach rings clearly readable; `ReduceFlashes` halves particles and removes additive glare.

---

## Decisions & Limits
- **Zero tile mutation**: All columns, obelisks, collapse rubble, and counter-pads are virtual world-space pixel layers + non-destructive entities; player housing and terrain are never modified.
- **Dedicated `BattleOrigin.Wave` band**: Uses `0x4000..0x7FFF` (disjoint from `Crusade` `1..N` and `ChapterWorld` `0x8000..0xFFFF`) so `BattleOrigin.Clear(wave: Mark)` never collides with other systems or unrelated enemies/projectiles.
- **Independent from avatar modules**: No shared references to any avatar/divinity module; only uses existing mod systems (`Crusade`, `BattleOrigin`, `BattleEffects`, `EngineEffects`, `ArsenalFx`, `TacticalChrome`, `Words`, `KeeperOfSecrets`, `NecronOverlord`) and parent `Conquest` / `Expedition` APIs.
- **Existing textures**: All `ModItem`, `ModNPC`, `ModProjectile`, and `ModBuff` classes point to verified existing author-owned PNG assets as backing textures and render bespoke 2x2 pixel visuals in custom draw hooks.
