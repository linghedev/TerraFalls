# Module Scourge (Channel 12)

Enhanced playable set-piece boss arenas built around the mod's existing **Bloodthirster** and **Great Unclean One** Commanders without modifying any existing source files. Distinct in visual language and mechanics from both Chapters A/C and the later four Chaos God avatar finales (bits 8–11).

## Channel, Action & Value Contract (Atlas / `/tf` Wiring)

| Channel | Action | Value | Prerequisite | Behavior | Win Bit |
| --- | --- | --- | --- | --- | --- |
| `12` | `0` | `0` | `Crusade.World.HasWon(Order.Blood) or the rematch was already cleared` + `!Conquest.Busy`, `Conquest.Clean(p)`, `Crusade.World.HasWon(Front.Rift)`, open surface ground (~20 tiles clear each side) | Starts **Crucible of Iron & Gore** (Bloodthirster enhanced arena) at the player. Repeating `(12, 0, 0)` during Intro skips straight to Duel once bit 2 is won. | `2` |
| `12` | `0` | `1` | `Crusade.World.HasWon(Order.Plague) or the rematch was already cleared` + `!Conquest.Busy`, `Conquest.Clean(p)`, `Crusade.World.HasWon(Front.Rift)`, open surface ground (~20 tiles clear each side) | Starts **Garden of Blighted Spires** (Great Unclean One enhanced arena) at the player. Repeating `(12, 0, 1)` during Intro skips straight to Duel once bit 3 is won. | `3` |
| `12` | `1` | `0` | Active Scourge encounter (host or nearby defender) | Clean manual withdrawal: removes all Scourge-owned NPCs/projectiles and fades scenery cleanly. | — |

## Arena Overview

### 1. Crucible of Iron & Gore (`Action 0, Value 0`, Win bit `2`)
- **Boss**: Existing `Bloodthirster` (`1.55x` enhanced HP, full native loot `BloodEmber` + `CeramiteBar` and `Crusade.World.Victory(Order.Blood)` compatibility).
- **Intro (10.0s, repeat-skippable after first clear)**: Flanking iron foundry viaduct piers and a 3-span riveted furnace bridge kindle overhead; hanging slag cauldrons pour molten streams; the left span fractures and collapses visually (zero tile edits) before the Bloodthirster descends.
- **Staged Escalation**:
  - **Stage 1 (`>65% HP`)**: Left span collapsed; periodic telegraphed falling molten cinders from overhead furnace grates.
  - **Stage 2 (`65%–30% HP`)**: Center bridge span shears apart with shockwave/debris; owned `Berserker` vanguard reinforces flanks; faster ultimate cycle.
  - **Stage 3 (`<30% HP`)**: Right span collapses into glowing ribs; heightened slag cadence and final fury.
- **Ultimate & Environmental Counter**:
  - Boss ascends above the bridge channeling **Crucible Overpressure** (50% damage reduction while channeling).
  - One flank **Cryo-Steam Quench Valve** (`ScourgeCounterNode`) pressurizes with cyan chevrons and a beam guide.
  - Players counter by **striking the valve with any attack** (~180–260 HP) **OR standing beside it for 0.4s**.
  - **Success**: Pressurized cryo-steam blasts upward into the Bloodthirster, cancels owned hostile projectiles, deals a 4% thermal-shock chunk, lowers the boss for melee access, and opens a **3.0s stagger (+65% damage taken)**.
  - **Missed**: Twin ground-hugging `SlagWave` shockwaves + falling `MoltenCinder` barrage (all jumpable/dodgeable).
- **Reward (`ScourgeFurnaceCleaver` / 熔炉断桥斧)**: Melee axe with left-click molten arc sweep building up to 3 Slag Heat stacks and right-click Bridgebreaker Slag Wave consuming Heat for wider, stronger bursts.

### 2. Garden of Blighted Spires (`Action 0, Value 1`, Win bit `3`)
- **Boss**: Existing `GreatUncleanOne` (`1.60x` enhanced HP, full native loot `RotHeart` + `CeramiteBar` and `Crusade.World.Victory(Order.Plague)` compatibility).
- **Intro (10.5s, repeat-skippable after first clear)**: Plague bells toll as two colossal corroded-iron **Diseased Breathing Towers** rise on the flanks, their ribbed organic lung-sacs visibly expanding and exhaling chartreuse spore clouds before the Great Unclean One heaves from the center mound.
- **Staged Escalation**:
  - **Stage 1 (`>65% HP`)**: Slow tower respiration; periodic belfry bile arcs alongside native `BlightBud` and `Nurgling` mechanics.
  - **Stage 2 (`65%–30% HP`)**: Towers bloat wider with glowing blisters and faster respiration; owned `PlagueMarine` + `Nurgling` vanguard spawns; unpurged ultimates grant temporary blight-crust DR.
  - **Stage 3 (`<30% HP`)**: Rapid heaving respiration and septic miasma surge.
- **Ultimate & Environmental Counter**:
  - Boss channels into both inhaling towers for **Miasma Deluge** (50% DR while channeling).
  - One flank **Sanctified Purge Brazier** (`ScourgeCounterNode`) ignites its gold fuel grate with a flue path up the inhaling tower.
  - Players counter by **striking the brazier** **OR standing beside it for 0.4s**.
  - **Success**: Promethium flame blasts up the inhaling tower flue in a roaring **Backdraft**, incinerating every owned `BlightBud`, stripping blight-crust DR, clearing owned hostile projectiles, dealing a 4% cauterize chunk, and opening a **3.1s stagger (+65% damage taken)**.
  - **Missed**: Twin rolling `SporeBillow` ground waves from both towers + high `BileDrop` rain, plus brief blight-crust DR.
- **Reward (`ScourgeBlightCenser` / 疫塔净火炉)**: Magic censer with left-click arcing spore canister leaving up to 3 lingering corrosive `ScourgeSporeCloudProj` zones (`ScourgeBlightedBuff`), and right-click Promethium Spark Bolt chaining into active clouds for high-burst **Backdraft** explosions.

## Ownership, Sync, Filters & Safety Guarantees
- **No existing files modified**: All code resides in `Warhammer40kMod/Common/Ascension/Scourge/*.cs`, with localization in `production/Ascension/Scourge.json`.
- **Distinct from regular boss summons**: `ScourgeCommanderHook` only applies when `ScourgeSystem.IsOwnedBoss(npc)` matches the encounter's unique `Mark` (`0x4000..0x7FFF`). Regular `BloodSigil` and `PlagueCenser` fights are completely unaffected.
- **Strict own-unit cleanup**: `ScourgeOrigin` and `ScourgeShotOrigin` propagate `Mark` down spawn chains; withdrawal, defeat, and `OnWorldUnload` remove only entities matching `Mark`, never touching unrelated wild mobs, town NPCs, or other players' projectiles.
- **Zero destructive tiles**: All furnace bridges, breathing towers, counter pedestals, and craters are non-destructive world/sky renders.
- **Config & multiplayer**: Respects `Main.dedServ`, `BattleEffects.Options.ShowBattleSky`, `BattleEffects.Options.ReduceFlashes`, and `CameraImpulse`. Syncs via `Conquest.Packet(12)` + `NetSend`/`NetReceive` for mid-fight joins and disconnects.

## Gameplay Test Route
1. Verify prereq gate: Before clearing the Chaos Rift front, run `/tf 12 0 0` and confirm rejection message (`NeedRift`).
2. Clear Chaos Rift front (or test on a world with `Front.Rift` won) and stand on open surface terrain (~20 tiles clear on each side).
3. Run `/tf 12 0 0`:
   - Confirm 10s Blood intro (furnace bridge kindling, slag pour, left-span collapse) and Bloodthirster spawn with enhanced HP.
   - Confirm HP escalation at 65% (center bridge collapse + Berserker) and 30% (right bridge collapse).
   - During **Crucible Overpressure**, strike (or stand beside) the glowing cyan **Quench Valve** and verify steam jet discharge, projectile clear, and 3.0s `+65%` stagger window. Let one ultimate finish uncountered to verify dodgeable `SlagWave` + `MoltenCinder`.
   - Defeat Bloodthirster: verify compatible `BloodEmber` + `CeramiteBar` loot, 4s animated boss shatter & bridge cooling, Win bit `2`, and `ScourgeFurnaceCleaver` grant (test left-click Slag Heat gain + right-click wave spend).
   - Start `/tf 12 0 0` again and repeat `/tf 12 0 0` during Intro to verify repeat-skip.
   - Start `/tf 12 0 0` and run `/tf 12 1 0` (or leave arena for 7s) to verify clean withdrawal with zero leftover units/projectiles and zero unrelated mob deletions.
4. Repeat steps 3–4 for `/tf 12 0 1` (**Garden of Blighted Spires** / Great Unclean One, Win bit `3`, breathing towers, Purge Brazier Backdraft counter popping `BlightBud`s, animated tower deflation defeat, and `ScourgeBlightCenser` spore-cloud + right-click Backdraft combo).
5. Summon a regular `Bloodthirster` (`BloodSigil`) and `GreatUncleanOne` (`PlagueCenser`) to verify zero Scourge hooks, scenery, or HP changes leak onto standard bosses.
6. Toggle `ShowBattleSky = false` and `ReduceFlashes = true` in mod config to confirm clean visual degradation and readable tells.

## Decisions & Limits
- **Own sky layer without editing `TheatreSky.cs`**: `ScourgeScene` (`Priority = BossHigh`) activates `ScourgeSky` at `depth = 0.15f` so it renders cleanly over `TheatreSky` (`depth = 6.6f`) behind all tiles/NPCs/players while respecting `ShowBattleSky`.
- **Counter node durability**: `ScourgeCounterNode` caps HP at `160–260` across difficulties and supports a `0.4s` proximity manual trip so every weapon class (melee, ranged, magic, summoner, walker) can reliably execute the counter.
- **Reward delivery**: Uses `Conquest.Give` for every participating clean defender in/from the arena so multiplayer parties never fight over a single drop, alongside the Commander's own vanilla `NPCLoot`.
