# Module Convoy (Channel 6) — Operation Iron Lifeline & Autonomous Combined-Arms Column

## Overview

Module `Convoy` implements an autonomous Imperial Guard combined-arms fighting force—**Infantry Squad (Sergeant, Riflemen, Heavy Gunners)**, **Battle Tanks**, **Armored Supply Rig**, and **Self-Propelled Artillery**—that fights and coordinates independently of the player, responds to tactical orders, and deploys in two playable contexts:

1. **Read-Only Chapter C Defense Integration (`ConvoyMode.ChapterC`)**:
   - Strictly observes `ChapterWorld.World` without editing any original `Common/Chapters/*` files.
   - Automatically deploys a balanced 6-unit detachment (1 Battle Tank, 1 Mobile Artillery, 1 Sergeant, 2 Riflemen, 1 Heavy Gunner) during non-practice Chapter C (`Chapter.Brood`) encounters (`Act.Siege`, `Act.Descent`, `Act.Duel`, and salute pose in `Act.Won`).
   - Immediately stands down if Chapter C ends or switches to practice mode. Does not set `IsBattle` (Chapter C already controls `Busy`).
2. **Cross-Region Operation Iron Lifeline (`ConvoyMode.Operation`, Bit 7)**:
   - Links **Site 0 (City)** → **Site 2 (Forge Works)** → **Site 3 (Hive Front)** across three distinct combat stages with persistent inter-stage checkpoints saved in world data (`StageProgress`: `0..3`).
   - Between completed stages, `IsBattle` is `false` so `Conquest.Busy` is `false` and **Atlas fast-travel works uninterrupted**.
   - **Action 0** near the current objective's site automatically starts or continues the next stage (and resets/replays from Stage I at City once Bit 7 is cleared).
   - **No circular prerequisite on Bit 6 (Broodheart)**: Stage III is fully playable regardless of Bit 6 status (with optional flavor acknowledgment if Bit 6 is already won).
   - Clearing Stage III calls `Conquest.Win(7, anchor)` and awards the real usable reward **`ConvoyVoxBaton`** (*Lord-Castellan's Vox Baton*) plus campaign spoils (`CeramiteBar`, `HiveSynapse`, `TyrantFang`).

## Channel 6 Action Table (for Atlas & `/tf 6 <action> <value>`)

| Channel | Action | Value | Prerequisites | Effect |
| --- | --- | --- | --- | --- |
| `6` | `0` | `0` | `!Conquest.Busy && Conquest.Clean(p)` and `Conquest.Near(p, site)` (`0→City`, `1→Works`, `2→Hive`; `3→City` replay) | Start/continue current cross-region stage. If already inside active combat near column, issues **Advance** order. |
| `6` | `1` | `0..3` | Active `Operation` or `ChapterC` column, `Conquest.Clean(p)`, within 1700px | Issue Tactical Order: `0`=Advance, `1`=Hold (`-35%` incoming damage, tighter defense), `2`=Focus Fire (`+24%` fire rate + paints cursor/elite auspex target), `3`=Field Repair (heals column/shields & revives downed escorts, 25s CD). |
| `6` | `2` | `0..2` | `Conquest.Clean(p)`, not mid-combat in Stage III | Select persistent Column Doctrine: `0`=Armor Spearhead (heavier tanks & wider cannon splash), `1`=Combined Artillery (`-20%` artillery reload & barrage CD), `2`=Rapid Supply (faster Rig & passive repair aura). |
| `6` | `3` | `0` | Active column with living Artillery, `Conquest.Clean(p)`, within 1700px (18s CD) | Designate synchronized 3-shell **Earthshaker Artillery Barrage** onto `aim` (clamped to 920px from player, in-world validated). |
| `6` | `4` | `0..1` | Active Stage II (Works) or Stage III (Hive) combat, `Conquest.Clean(p)`, within 1700px | Mid-operation Tactical Choice: `0`=Fortify (+Aegis shield, standard waves), `1`=Overclock (+50% loading speed & incendiary artillery shells, heavier enemy pressure). |
| `6` | `5` | `0` | Active `Operation` combat | Clean Tactical Withdrawal (clears wave NPCs/shells, preserves previously completed stage checkpoints). |
| `6` | `6` | `0` | `!Conquest.Busy && Conquest.Clean(p)` | Reset `StageProgress` checkpoint back to Stage I (City) without erasing Bit 7 completion flag. |

## Owned Files

- `Warhammer40kMod/Common/Ascension/Convoy/ConvoyTypes.cs` — enums, unit/shell/waypoint structs, constants.
- `Warhammer40kMod/Common/Ascension/Convoy/ConvoySystem.cs` — `ConvoySystem : Expedition` (Channel 6), `IsBattle`, `Status`, `Handle`, world save/load, `ConvoyWaveTracker : GlobalNPC`.
- `Warhammer40kMod/Common/Ascension/Convoy/ConvoySimulation.cs` — Chapter C observer, 3-stage cross-region operation, room-safe virtual path & grav-hover assist, autonomous multi-arm AI, server-validated damage & wave cleanup.
- `Warhammer40kMod/Common/Ascension/Convoy/ConvoyNet.cs` — `NetSend`/`NetReceive`, `Conquest.Packet(6)` snapshots & fire/impact/order events, client interpolation.
- `Warhammer40kMod/Common/Ascension/Convoy/ConvoyArt.cs` — 2×2 pixel-art world renderer (rolling tank treads, sloped hulls, recoiling cannons, deployable artillery spades, infantry stances, grav-hover jets, Bio-Nodes, capped explosion/tracer pools).
- `Warhammer40kMod/Common/Ascension/Convoy/ConvoyHud.cs` — clickable `TacticalChrome` command bar + `ConvoyMapLayer` map icon.
- `Warhammer40kMod/Common/Ascension/Convoy/ConvoyReward.cs` — Bit 7 reward `ConvoyVoxBaton`, `ConvoyBatonShell`, `ConvoyVoxBolt`, `ConvoyRallyBuff`.
- `production/Ascension/Convoy.json` — flat bilingual localization (`zh` / `en`).

## Gameplay Test Route

1. **Chapter C Autonomous Support Test**:
   - Start a non-practice Chapter C (`Brood`) encounter on the surface.
   - Verify that when `Act.Siege` begins, 4 Infantry + 1 Battle Tank + 1 Artillery deploy automatically and fight `ChapterWorld` enemies independently without touching vanilla enemies.
   - Click **Advance / Hold / Focus / Repair / Barrage** on the top Tactical Bar (or `/tf 6 1 <0..3>` / `/tf 6 3 0`) and confirm live recoil, tracers, artillery arcs, and explosions.
   - Confirm units withdraw cleanly when Chapter C finishes or if practice mode is toggled.
2. **Cross-Region Operation Iron Lifeline (Bit 7) Test**:
   - Travel to **City (Site 0)** via Atlas; optionally pick a Doctrine via `/tf 6 2 <0..2>`.
   - Trigger **Action 0** (`/tf 6 0 0` or Atlas button) to launch **Stage I (City Breakout)**. Escort the Armored Supply Rig across 3 waypoints and defeat the ambush wave.
   - On Stage I victory, verify `IsBattle == false` (`Conquest.Busy == false`), checkpoint saved (`StageProgress == 1`), and use Atlas to travel to **Forge Works (Site 2)**.
   - At **Forge Works (Site 2)**, trigger **Action 0** to continue into **Stage II (Rearmament & Defense)**. Test toggling **Fortify / Overclock** (`Action 4`), defend the Supply Rig through loading, and verify Stage II checkpoint (`StageProgress == 2`) + `Busy == false`.
   - Travel via Atlas to **Hive Front (Site 3)** (works even if Bit 6 is not won) and trigger **Action 0** for **Stage III (Hive Breach Assault)**. Escort the column across all 3 Hive Bio-Nodes (damaged by player projectiles, melee swings, and autonomous tank/heavy-gunner/artillery fire, tracked on the Tactical Bar, map, and off-screen directional edge marker) and clear the counter-swarm.
   - Verify Bit 7 (`Conquest.Won(7)`) is set, **`ConvoyVoxBaton`** is granted, and test both Left-Click (room-safe arcing Earthshaker shell) and Right-Click (Tactical Vox Pulse + `ConvoyRallyBuff` + live artillery barrage hook).
3. **Fail-Safe & Persistence Checks**:
   - Withdraw via `/tf 6 5 0` or leave the area for 7s during Stage II: confirm all wave NPCs/shells vanish cleanly and `StageProgress == 1` checkpoint is preserved.
   - Save & reload the world between Stage I and Stage II: confirm `StageProgress == 1` and chosen `Doctrine` persist cleanly.

## Decisions & Limits

- **Simulated Server-Authoritative Units vs. Vanilla ModNPCs**: Friendly troops/vehicles are server-simulated entities synced via `Conquest.Packet(6)` rather than `ModNPC`s, guaranteeing zero interference with Terraria's 200-NPC cap, Town NPC housing, vanilla boss aggro, or door/platform AI stalls.
- **Room & Interior Navigation**: Virtual routes resolve ground via `Crusade.Ground` with a safe air-pocket fallback; units smoothly engage grav-hover / jump-pack assists when crossing gaps, stairs, or room walls, and artillery shells automatically switch to low-clearance hover-guided arcs beneath ceilings.
- **Server Damage Authority & Balance**: All unit damage is validated and applied strictly on server/SP via `CalculateHitInfo` + `StrikeNPC(..., noPlayerInteraction: true)` + `NetMessage.SendStrikeNPC`, scoped exclusively to `ChapterWorld.Ours(n)` (Chapter C) or `_waveMark` (Operation), with a `0.62x` damage scalar vs. bosses so players remain the decisive combatants.
- **Visual Capping & Accessibility**: World rendering uses fixed-size pools (48 tracers, 28 blasts, 12 pings), zero per-frame heap allocations, 2×2 pixel snapping, and respects `BattleEffects.Reduced`, `BattleEffects.Flash`, `BattleOptions.CameraImpulse`, and `Main.dedServ`.
