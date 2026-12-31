# Module Refraction — Domain of Refraction (Crystal Space Final Avatar)

## Expedition Wiring & Action Table

- **System**: `Warhammer40kMod.Common.Ascension.RefractionSystem : Expedition`
- **Channel**: `16`
- **Win Bit**: `10` (`Conquest.Win(10, Anchor)`, checked via `Conquest.Won(10)`)
- **Prerequisite**: `(ChapterWorld.World.Victories & 1) != 0` (Original Chapter A — *Vigil / The Warp Descends*)

| Channel | Action | Value | Prerequisite / Condition | Behavior |
| :---: | :---: | :---: | :--- | :--- |
| `16` | `0` | `0` | `(ChapterWorld.World.Victories & 1) != 0`, `!Conquest.Busy`, `Conquest.Clean(p)`, open surface overworld | Starts the 4-phase Refraction encounter at the player's open-world location (9s staged playable entrance). If already in `Intro` and `Conquest.Won(10)` is true, skips directly to boss materialization. |
| `16` | `1` | `0` | Active Phase I–IV, inside arena, 3s per-player cooldown | Optional **Prism Focus** pulse: shatters a nearby Fold Node / Keystone / Disruptor, bends a locked Phase III Astrolabe sky beam onto a nearby Prism Anchor, or surges `+28%` charge into a nearby Phase IV Allied Orbital Prism Pylon. Every encounter mechanic is also fully solvable via natural movement and weapon attacks. |
| `16` | `2` | `0` | Active encounter (not ending), host or arena participant | Gracefully withdraws the encounter (`OutroLost`), clearing all Refraction actors/projectiles and restoring the sky with zero loot or progression granted. |

Atlas command examples: `/tf 16 0 0` (start / repeat-skip intro), `/tf 16 1 0` (optional focus pulse), `/tf 16 2 0` (withdraw).

---

## Four-Phase Design & Rewarding Chapter A's Lesson

- **Staged Playable Entrance (`Intro`, 9s)**: Crystal fractures spread across the sky, virtual observatory pillars rise without touching real tiles, and the faceless multi-ringed **Apex of Refraction** (`RefractionAvatar`) materializes overhead. Skippable on repeat Action 0 after Win Bit 10 is earned.
- **Phase I (100%–75% HP) · Teleporting Mirror Duel & Folded Trajectories**:
  - High-speed mirror-blink cross-slashes (gilded diamond = true arrival; cyan ring = mirror clone), Z-fold dashes, and **Folded Prism Lances** that telegraph a dashed post-fold exit vector, glint 11 ticks at a visible fold vertex, then bend sharply.
  - Flanking **Fold Nodes** spawn periodically; any weapon shatters them for a 3s **Refraction Breach** (`+32%` boss damage taken, clears encounter shards), and Chapter A's **VigilPrism** deals `2.2x` bonus damage to Fold Nodes.
- **Phase II (75%–50% HP) · Landmark Split & Negative Space Puzzle**:
  - The virtual crystal pillars shear apart diagonally. Positive-space crimson lattice sweeps descend across the arena while two rotating **Negative Space Sanctuary Cutouts** (high-contrast mint-chalk octagons) physically negate lattice damage inside them.
  - Shattering the **Inversion Keystone** inside the refuge inverts the fracture, cancelling sweeps and exposing the Avatar.
- **Phase III (50%–25% HP) · Giant Moving Fractured Cosmic Astrolabe**:
  - A colossal broken armillary astrolabe traverses horizontally across the upper sky, rotating nested rings and raining telegraphed **Astrolabe Sky Lances**.
  - **Evolved Chapter A Lesson (without duplication)**: Instead of stationary ground mirrors, two drifting **Prism Anchors** orbit the flanks. Guiding the Astrolabe's focused sky beam across either anchor (or focusing with Action 1) bends the cosmic beam horizontally into the Avatar, staggering the Astrolabe, dealing reflection shock damage, and opening a Breach window.
- **Phase IV (25%–0% HP) · Allied Orbital Prism Relay & Annihilation Countdown**:
  - The Astrolabe arms a real **38-second Annihilation Countdown** (`28s` on subsequent cycles). An **Allied Orbital Prism Relay** vessel breaks through the upper sky and deploys **3 Allied Prism Pylons** across the arena.
  - Standing in a pylon's 136px ring charges it (slower while jammed by orbiting **Disruptor** shards; shattering a Disruptor adds `+18%` surge; Action 1 adds `+28%`). Reaching **3/3 Relay Lock** fires an orbital golden counter-convergence through the Astrolabe, cancelling the countdown and opening a massive burn window. If the timer hits `0.0s`, Prism Annihilation detonates across the arena (`62%` Classic / `80%` Expert+ maxHP, dodgeable/mitigable for clutch survival).
- **Staged Defeat, Loot & Cleanup**:
  - `CheckDead()` stages a 130-tick shattering sequence before completing via `OutroWon` (240 ticks).
  - Server/SP awards `Conquest.Win(10, Anchor)`, grants **Astrolabe's Diadem** (`RefractionLens`) via `Conquest.Give` to all clean participants, and drops bonus `PrismEye` + `WarpEssence`.
  - All visual state is non-persistent, zero tiles/housing are modified, and cleanup strictly removes only `Refraction*` entities matching the encounter `Serial`.

---

## Victory Relic: Astrolabe's Diadem (`RefractionLens`)

- **Stats**: `+10%` generic damage, `+6%` crit, `+12%` move speed, `+1.4` jump speed boost.
- **Refraction Aegis (14s CD)**: Heavy hits (`>= 10%` maxHP) refract 35% damage, grant 2.5s **Phase Clarity** (`RefractionAegisBuff`: `+15%` speed & knockback immunity), and fire 3 friendly folded `RefractionEchoBoltProj` counter lances.
- **Folded Critical Echo (1.2s ICD)**: Critical hits launch a flank crystal lance that folds cleanly back into the target for `45%` hit damage.
- **Repeat Recipe**: Craftable at `ImperialForge` (`4 PrismEye + 8 WarpEssence + 6 CeramiteBar`) strictly gated by `Conquest.Won(10)`.

---

## Concise Gameplay Test Route

1. **Gate check**: On a fresh world where `(ChapterWorld.World.Victories & 1) == 0`, run `/tf 16 0 0` → verify refusal message (`NeedVigil`) and `Status(p, 0)` shows locked prerequisite.
2. **Start & Intro**: On a world with Chapter A cleared, stand on open surface ground and run `/tf 16 0 0` → verify 9s playable crystal entrance, virtual pillars (no tiles altered), and `RefractionAvatar` spawn.
3. **Phase I (100%–75%)**: Verify mirror-blink true (gold) vs clone (cyan) telegraphs, folded lance vertex previews, and shattering a Fold Node triggers Breach (`+32%` damage, shard clear). Test with `VigilPrism` for `2.2x` Fold Node bonus.
4. **Phase II (75%–50%)**: Verify virtual pillars split, standing inside mint-chalk Negative Space cutouts takes zero damage from `RefractionNegSweepProj`, and shattering the Keystone inverts the puzzle.
5. **Phase III (50%–25%)**: Verify colossal moving Fractured Astrolabe in sky, angled sky lance telegraphs (also test with `ShowBattleSky = false` & `ReduceFlashes = true` to confirm ground/lane warnings remain sharp), and guiding the focused sky beam onto a Prism Anchor bends it into the boss.
6. **Phase IV (25%–0%)**: Verify Allied Orbital Relay appears in sky, 3 pylons deploy, Disruptors slow charging until shattered, charging all 3 triggers golden counter-convergence and cancels the countdown. Also verify `0.0s` detonation damages without locking the encounter.
7. **Defeat, Loot, Skip & Withdrawal**: Defeat in Phase IV → verify staged shatter, `Conquest.Won(10)` set, `RefractionLens` granted & functional (Aegis + Crit Echo), repeat `/tf 16 0 0` twice to verify intro skip, and test `/tf 16 2 0` + leaving arena for 7s + late-join MP sync.

---

## Decisions & Limits

- **Zero `SpriteBatch.Begin`/`End` calls**: All graphics render inside Terraria's active `CustomSky`, `ModNPC`/`ModProjectile`/`ModItem`, and `InterfaceScaleType.Game` / `InterfaceScaleType.UI` layers.
- **Anti-dogpile & lower-mode fairness**: Minimum 7s phase floor + smooth excess-DPS damping above `7.5% maxHP/s` preserves all 4 phase transitions even in 4-player endgame parties; Classic mode features slower projectiles, wider Negative Space cutouts, longer windups, and gentler annihilation damage.
- **No external assets**: Uses existing mod textures strictly as autoload backing references (`MirrorShard`, `PrismEye`, `PlasmaBoltProjectile`, `WarpFlameProjectile`, `IronHalo`) with custom 2x2 pixel-art rendering.
