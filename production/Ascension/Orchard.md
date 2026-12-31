# Module Orchard — Decaying Garden Final Avatar

- **Channel**: `15`
- **Win Bit**: `9` (`Conquest.Win(9, Center)`)
- **Prerequisite Gate**: `Conquest.Won(3)` (Enhanced Plague Champion arena cleared)
- **Namespace**: `Warhammer40kMod.Common.Ascension`

## Channel 15 Interaction & Atlas Wiring Table

| Channel | Action | Value | Prerequisite | Server Behavior |
| --- | --- | --- | --- | --- |
| `15` | `0` | `0` | `Conquest.Won(3)`, `!Conquest.Busy`, `Conquest.Clean(p)`, open surface ground | Starts the 9.5s staged playable intro and anchors twin Sanctum Cleanse Braziers safely without modifying tiles. If already in `Intro` and `Conquest.Won(9)` is set, skips straight into Phase I. |
| `15` | `1` | `0` | Encounter active in combat, within arena, standing near a lit Sanctum Brazier or Phase IV Medic Sanctuary, `PurgeCooldown == 0` (15s) | Optional manual **Sanctum Purge**: strips `-55` Rot from nearby defenders, heals 40 HP, unchokes both braziers, burns nearby ground root spikes, and triggers a Phase IV Flamethrower sweep. (All cleansing is also fully achievable through natural spatial positioning and breaking Heart Pods.) |
| `15` | `2` | `0` | Encounter active (not ending) | Voluntary clean withdrawal without reward; clears all Orchard actors, projectiles, Rot, and visuals. |

## 4-Phase Encounter Overview

1. **Staged Playable Intro (9.5s; skippable after first clear)**: Pale roots creep across the virtual ground layer, twin iron Sanctum Braziers appear, corroded greenhouse arches rise across the sky, and a pulsing conservatory seed-bulb ruptures into **Orchard Colossus**.
2. **Phase I (100% -> 75% HP) — High-Speed Mutating Stinger Duel**: Faceless lantern-bell conservatory organism executing readable amber lunge lines, tri-whip stinger fans, and mire vaults that seed an initial **Vascular Heart Pod** to teach cleansing.
3. **Phase II (75% -> 46% HP) — Growing Roots & Split Refuge**: Transition theatre splits the arena visually with flanking conservatory arches. Ground root fissures telegraph for `54` ticks before erupting; encroaching roots alternate choking one Brazier while the opposite Brazier stays lit. Destroying Heart Pods cleanses `-36` Rot, heals 35 HP, unchokes braziers, and exposes the Colossus (`+22%` damage for 4s).
4. **Phase III (46% -> 22% HP) — Sky-Sized Breathing Greenhouse**: The colossal conservatory avatar unfurls across the sky with parallax ribs, pulsing sap veins, and a breathing downward maw. Inhales apply gentle spatial pull; exhales launch telegraphed sky-to-ground glass-shard columns (with world-space warning rails always visible even when `ShowBattleSky` is off). Breaking Heart Pods ruptures the breath cycle and cancels pending columns.
5. **Phase IV (22% -> 0% HP) — Flamethrower & Medic Relief vs. Annihilation Timer**: A real countdown (`65s` Classic / `55s` Expert+) begins as sky iron jaws close in. Two **Flamethrower Vanguard** units and one **Apothecary Medic** drop in via flaming trails. The Medic projects a cyan Triage Sanctuary (`-46 Rot/s`, `+16 HP/s`, `+10%` damage), Flamethrowers burn root lanes and scorch Heart Pods, and every Heart Pod shattered fires **Promethium Overload** (`4.5%` boss burst, `+10s`/`+8s` timer extension, `+35%` exposed core window).
6. **Staged Victory / Failure**: Lethal damage triggers a 4-second staged dome collapse into dawn light, clears only Orchard actors/projectiles, calls `Conquest.Win(9, Center)`, awards **Blight-Purge Censer** (`OrchardCenserRelic`) via `Conquest.Give`, and drops bonus `RotHeart` and `CeramiteBar`. Failure (party gone 7s, timer 0, or Action 2) withdraws cleanly with zero terrain/housing edits.

## Gameplay Test Route

1. Confirm gate lock before clearing bit 3: `/tf 15 0 0` rejects with `NeedGate` and `Status(p, 0)` reports the bit-3 prerequisite.
2. Clear Plague Enhanced Arena (`Conquest.Won(3) == true`), stand on open surface ground with clean character (`Conquest.Clean(p)`), run `/tf 15 0 0` (or Atlas button).
3. Observe 9.5s intro, twin braziers, and Colossus emergence. Test high-DPS burst to confirm HP stops cleanly at `75%`, `46%`, and `22%` for full transition theatre.
4. Let Rot rise above `30%` and `65%` in Phase II to verify `OrchardBlightBuff` attrition, then verify natural cleansing via (a) standing in the lit Brazier ring, (b) destroying a Heart Pod (check stagger + Rot purge), and (c) optional `/tf 15 1 0`.
5. In Phase III, verify breathing greenhouse sky parallax, inhale pull, glass-shard columns, and toggle `ShowBattleSky = false` + `ReduceFlashes = true` to confirm world-space warning columns and root brackets stay fully legible.
6. In Phase IV, verify Flamethrower & Medic drop-in, Medic cyan beam healing/cleansing, Heart Pod Flamer Overload timer extension, and both victory collapse (`OrchardCenserRelic` granted + `Conquest.Won(9)` set + forge recipe unlocked) and timeout/withdrawal cleanup.
7. Start a rematch and repeat `/tf 15 0 0` during intro to verify instant intro skip. Test multiplayer late-join mid-Phase III/IV to verify `NetSend`/`NetReceive` full state sync.

## Decisions & Limits

- **No tile edits / housing safe**: All conservatory arches, creeping roots, braziers, and allied troopers are virtual world-space layers anchored via `Crusade.Ground`; player builds and terrain are never modified.
- **Scoped cleanup**: Only `OrchardColossus`, `OrchardHeartPod`, `OrchardHazardProj`, and `OrchardAllyFlameProj` are removed on transition/end; unrelated NPCs and projectiles are never touched.
- **Original art without new PNGs**: All entities, buffs, sky domes, and the `OrchardCenserRelic` icon draw original 2x2 coarse-pixel art via `MagicPixel` while declaring existing mod PNGs for `Texture` to prevent autoload misses.
- **Limits**: Requires open surface sky clearance (not underground/underworld) for the sky-sized greenhouse and drop-pod reinforcements; single active Orchard instance per world (`!Conquest.Busy`).
