# Module Velvet — The Velvet Nave (Final Avatar)

- **Module**: `Velvet` (`Warhammer40kMod.Common.Ascension`)
- **Channel**: `17`
- **Win Bit**: `11` (`Conquest.Win(11, ArenaCenter)`)
- **Gate / Prerequisite**: `Conquest.Won(4)` (enhanced Secrets champion arena)
- **Audio / Video**: 100% visual and playable with muted audio; zero new audio/music files or sound generation.

## Interaction Sheet (for Parent Atlas / `/tf` Wiring)

| Channel | Action | Value | Prerequisite | Effect |
| --- | --- | --- | --- | --- |
| `17` | `0` | `0` | `Conquest.Won(4)`, `!Conquest.Busy`, `Conquest.Clean(p)`, open surface overworld | Starts the Velvet Nave encounter at the player's location with a 10s staged playable entrance (`Intro`). |
| `17` | `0` | `0` | Encounter currently in `Intro` AND `Conquest.Won(11)` (prior victory) | Skips the remaining staged intro and begins Phase I immediately. |
| `17` | `1` | `0` | Active encounter & nearby (4s per-player cooldown) | Optional manual **Null-Focus**: boosts nearby Phase IV Silencer Beacon charge by +35%, cracks nearby Phase II Resonator Core, or activates 3s Acoustic Sight highlighting safe gaps & traces. (All mechanics are also 100% completable via natural movement & weapon attacks.) |
| `17` | `2` | `0` | Active encounter & initiator/host | Clean voluntary withdrawal (transitions to `Lost`, clears Velvet actors/projectiles, awards no loot). |

- `Status(p, 0)` returns a concise localized prerequisite when `!Conquest.Won(4)`, ready/cleared prompt when idle, or the current phase tactical cue while active.

## Four-Phase Encounter Overview

1. **Staged Entrance (`Intro`, 10s, skippable after first clear)**: Visual stave lines etch the sky, virtual cathedral organ pipes rise without touching tiles, and a non-lethal teaching pulse wave reveals the glowing mint-gold Safe Gaps before the **Faceless Cantor** steps out of a vertical trace tear.
2. **Phase I (100% -> 72% HP) — High-Speed Executioner Duel**: Chained high-speed dashes leaving delayed snap-cut **Executioner Traces**, expanding **Visual Pulse Waves** with explicit Safe Gaps (stepping cleanly through a gap awards `VelvetInStepBuff`), and horizontal stave crescent lanes.
3. **Phase II (72% -> 46% HP) — Collapsing Organ**: Transition theatre fractures the virtual organ pillars without modifying any world tiles. Vertical **Collapsing Organ Pipes** slam down in staggered lanes leaving refuge gaps, flanked by two glowing **Acoustic Refuge Alcoves** and attackable **Resonator Cores** that cancel the choir wave and stagger the Cantor when shattered.
4. **Phase III (46% -> 22% HP) — Sky-Sized Living Rose Window**: A 12-petal gothic Living Rose Window blooms across the sky (`VelvetSky`, with a crisp world-space fallback canopy when `ShowBattleSky` is off) and sunders reality with diagonal **Reality Sunder Fault-Lines** (forming clear safe polygons) and **Rose Sky-Lances**, paired with subtle cosmetic space-distortion corner brackets.
5. **Phase IV (22% -> 0% HP) — Allied Silencer Lance Under Real Countdown**: The Living Rose Window locks into a real **38-second Annihilation Countdown** while granting the Cantor Harmonic Aegis (clamped at 6% HP until broken). The allied **Silencer Lance** breaches the sky and deploys 3 sequential golden **Silencer Beacons** (charge by holding the ring, destroying the orbiting **Harmonic Shackle**, or optional Action 1). Breaking all 3 seals triggers the **Grand Silencer Strike**, shattering the sky Rose Window, halting the countdown, and exposing the Cantor for the finish. Reaching `0:00` executes a real defeat wipe and clean withdrawal.

## Victory Reward

- **`VelvetSilencerDiapason` (Silencer's Velvet Diapason)**: Victory-gated endgame accessory granted via `Conquest.Give` to every clean nearby defender on real victory (`!_tainted`).
  - `+8` defense, `+14%` all damage, `+10%` crit, `+16%` speed & flight acceleration, immunity to `Silenced` & `Confused`.
  - **Silent Cadence**: Every 4th attack hit (or attacking on the orbiting 2x2 visual cadence pip) spawns a delayed piercing `VelvetRelicTraceProj` behind the target (28-tick internal cap).
  - **Null-Grace Ward**: Taking a heavy hit (`>=15%` max HP) grants `VelvetCadenceBuff` (2.5s of +18% endurance, +25% speed, +12% crit) and launches 2 homing `VelvetRelicShardProj` shards (10s internal cooldown).

## Concise Gameplay Test Route

1. **Gate Check**: Before clearing bit 4, check `Status(p, 0)` and run `/tf 17 0 0` -> verifies locked status message and refusal.
2. **Start & Intro**: Clear bit 4, stand on open surface sky, run `/tf 17 0 0` -> verify 10s playable entrance, non-lethal teaching pulse wave with mint-gold safe gaps, and zero tile edits to nearby housing.
3. **Phase I -> II -> III -> IV**: Fight down through 72% / 46% / 22% HP (verify high DPS clamps cleanly at each threshold so transitions always play).
   - In P2: step inside an Acoustic Alcove during a choir wave and shatter a Resonator Core -> verify boss stagger.
   - In P3: verify sky Living Rose Window, Reality Sunder safe polygons, and toggle `ShowBattleSky = false` + `ReduceFlashes = true` to confirm fallback canopy and clear telegraphs.
   - In P4: verify Allied Silencer Lance arrival, real countdown ticking down, charging all 3 Beacons (test both standing in ring, breaking Shackle, and optional `/tf 17 1 0`), Grand Silencer Strike shattering the Rose Window, and finishing the Cantor.
4. **Reward & Skip Verification**: Confirm `VelvetSilencerDiapason` is granted, `Conquest.Won(11)` is set, sky/lighting return to normal with zero leaked actors/projectiles, equip the Diapason and confirm Silent Cadence traces + Null-Grace Ward trigger. Re-run `/tf 17 0 0` and immediately repeat `/tf 17 0 0` during `Intro` -> confirms intro skip works.
5. **Failure & Late Join**: Test countdown expiry (`0:00` wipe -> clean reset), walking out of arena (>7s withdrawal -> clean reset), and multiplayer late-join during Phase III/IV -> confirms full phase/countdown/seal/beacon sync.

## Decisions & Limits

- **No SpriteBatch Begin/End**: All graphics render inside active Terraria batches (`CustomSky.Draw`, `ModNPC.PreDraw`, `ModProjectile.PreDraw`, `PlayerDrawLayer.DrawDataCache`, and `LegacyGameInterfaceLayer` `Game`/`UI` layers).
- **Scoped Cleanup Only**: Entity cleanup retires exclusively Velvet-owned NPC and projectile types; unrelated world/player projectiles are never touched.
- **Anti-Dogpile Balance**: Soft rolling 1-second DPS dampener plus strict phase-floor clamps prevent endgame party bursts from skipping transitions or Phase IV's Allied Silencer Lance climax.
- **No Persistent Visual State / Tile Edits**: All cathedral organ landmarks, alcoves, and sky effects are purely virtual and clear completely on victory, withdrawal, or world unload.
