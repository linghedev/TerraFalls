# Broodheart Module (Channel 5) — Site(3) Underground Hive Assault

Extends Chapter C (*Hivefall*) with a complete playable underground assault inside `Site(3)` (Hive Interior), culminating in persistent **Victory Bit 6** (`Conquest.Win(6, where)`), an original underground hive boss (**Broodheart Matriarch**), interactive hatchery/incubation/infection gameplay, and an equippable functional combat drop (**Broodheart Symbiote** / `BroodheartGland`).

---

## Atlas & `/tf` Command Action Table

| Channel | Action | Value | Prerequisites / Server Validation | Behavior |
| :---: | :---: | :---: | :--- | :--- |
| `5` | `0` | `0` | `Order.Tyrant cleared, or formal Hivefall victory, or a saved Bit 6`, `!Active`, `!Conquest.Busy`, `Conquest.Clean(p)`, `Conquest.Site(3) != Vector2.Zero && Conquest.Near(p, 3)` | Starts the standard **Broodheart Assault** inside Site(3): 3 interactive Hatcheries -> 4.5s Staged Boss Intro -> 3-Phase Broodheart Matriarch -> Authored Collapse -> Bit 6 Victory & Drop. |
| `5` | `0` | `1` | Same as above **plus** `Conquest.Won(6)` (at least 1 prior clear) | Starts **Escalated Broodheart Purge**: 4 reinforced faster Hatcheries, brisk 2.5s Boss Intro, +25% Boss HP & tighter attack cadence, richer repeat-clear spoils (`HiveSynapse`, `TyrantFang`, `TyranidChitin`, `CeramiteBar`) and Mastery tier progress. |
| `5` | `1` | `0` | `Active`, `Stage is Hatchery or BossFight`, `Conquest.Clean(p)`, `NearArena(p)`, per-player cooldown ready (`8s` base; `5s` while wearing `BroodheartGland`) | **Thermal Cauterize Pulse**: Fires an authoritative thermal beam at the active Incubator nearest to `aim` (within 640px; prioritizes Siphoned Incubators). Deals burst disruption damage, rolls back Incubation by `-45%` (`-65%` with `BroodheartGland`), reduces Hive Infection by `-12%` (`-18%` with Gland), purges nearby Acid Pools, and cleanses `BroodheartInfectionDebuff` from nearby allies. Cauterizing a Boss-siphoned Incubator below 55% HP triggers **Synaptic Backlash** immediately. |
| `5` | `2` | `0` | `Active`, `!Ending`, (`p.whoAmI == host` or `NearArena(p)`) | **Tactical Withdrawal**: Immediately and safely ends the assault, removes all Broodheart NPCs, Incubators, hatched waves, and hostile projectiles on server & clients, and returns cleanly to `Idle`. |
| `5` | `3` | `0` | Any time (combat-compatible read-only query) | Prints localized live assault status or Site(3) clear/mastery summary via `Words.Tell`. |

`BroodheartSystem.Status(Player p, int value)` returns a short localized status string for the Atlas UI across all states (locate Site 3, ready, hatchery purge progress & infection %, boss intro, boss phase / siphon alert / exposed window, collapse, victory/withdrawal, and repeat-clear mastery tier).

---

## Core Playable Loop & Mechanics

1. **Stage 1 — Interactive Hatchery & Hive Infection (`BroodheartStage.Hatchery`)**
   - Spawns 3 (or 4 in Escalated mode) targetable `BroodheartIncubator` sacs at verified enclosed-space cavern points (`FindChamberPoint` avoids solid tiles, lava, and occluded rooms with zero tile destruction).
   - Each incubator continuously fills its visible world-space **Incubation Ring (`0..100%`)**.
   - **Waves that hatch if ignored**: Reaching `100%` hatches capped brood units (`TyranidHormagaunt`, `Termagant`, and `TyranidWarrior` at `>=75%` Infection), spawns a floor `BroodheartAcidPoolProj`, and spikes **Hive Infection** (`+18%`).
   - Players can destroy incubators directly with weapons AND/OR use **Action 1 (Thermal Cauterize)** to roll back incubation, drop Infection, and purge acid pools/debuffs.
2. **Stage 2 — Staged Boss Intro (`BroodheartStage.BossIntro`)**
   - Clearing all initial hatcheries removes residual adds cleanly and spawns **Broodheart Matriarch** (`BroodheartMatriarch`) invulnerable (`dontTakeDamage = true`) over a 3-beat subterranean emergence: fissure fracture -> upward silhouette haul -> roar shockwave & title card (`4.5s`, or `2.5s` in Escalated mode).
3. **Stage 3 — Original Underground Hive Boss (`BroodheartStage.BossFight`)**
   - **Large Animated 2x2 Pixel-Art Silhouette**: Horned bone crest, 3-tier violet chitin thorax, 4 articulated multi-jointed limbs (scythe forelimbs + lower brood tendrils), pulsing hanging Broodheart sac, and glowing exposed ribcage core — drawn purely via `TextureAssets.MagicPixel` without `SpriteBatch.Begin/End`.
   - **Attacks Reflecting Live Incubators**:
     - *Incubator Spore Barrage*: Channels into living boss-linked Incubators, accelerating their incubation (`+32%`) and causing each node to fire a 4-way acid-dart burst alongside the Matriarch's aimed spine fan.
     - *Bio-Tether Cross-Lash*: Telegraphs crisp 2px danger lanes from the Matriarch plus cross-tether acid lashes from living Incubators.
     - *Burrow-Lunge & Spore Wake*: Locks a chamber-clamped trajectory with warning brackets, lunges swiftly, and leaves 3 pulsing `BroodheartSporeProj` mines that split into 4 dodgeable darts after `1.2s`.
     - *Synaptic Overgrowth (Phase 2 & 3 Counterplay)*: Marks a live Incubator with a golden targeting reticle and siphon tether for `4.0s`. Breaking it (or Cauterizing it below 55% HP) triggers **Synaptic Backlash**: `5.0s` Exposed stagger (`+65%` incoming damage, `-35%` Infection, open glowing core). Ignoring it hatches an emergency brood surge + radial spine corona.
4. **Stage 4 — Distinct Defeat & Functional Drop (`BroodheartStage.BossDefeat` -> `Won`)**
   - Lethal hit is intercepted via `CheckDead()` to immediately clear all adds/hazards and play an authored `2.5s` core-destabilization collapse with shearing chitin debris and 3 rhythmic shock pulses before shattering.
   - Server sets persistent **Bit 6** (`Conquest.Win(6, pos)`), increments persisted `TotalClears` (Mastery Tiers `0..3`), and grants every clean nearby participant **`BroodheartGland`** (if first clear or not owned) plus mastery-scaled `HiveSynapse`, `TyrantFang`, `TyranidChitin` (and `CeramiteBar` in Escalated mode).
   - **`BroodheartGland` (Broodheart Symbiote)**: Equippable accessory granting Poison/Venom/Bio-Infection immunity, `+10..13%` damage & `+4..7` defense scaling with Mastery Tier (`0..3`), `+8%` crit, `+2` life regen, 6-stack orbiting Biomass meter releasing homing venomous `BroodheartSymbioteBolt` volleys + capped bio-siphon heal, and Site(3) Cauterize empowerment (`5s` CD, `-65%` incubation rollback).

---

## Concise Gameplay Test Route

1. **Precondition & Site Check**: Stand away from `Site(3)` and run `/tf 5 0 0` -> verifies clean rejection (`TooFar`). Travel to `Site(3)` Hive chamber and run `/tf 5 3 0` -> verifies ready status.
2. **Hatchery, Hatch-If-Ignored & Cauterize**: Run `/tf 5 0 0` near `Site(3)`.
   - Leave one incubator untouched until `100%` -> verify a brood wave (`Hormagaunt`/`Termagant`) hatches, an acid pool spawns, and Hive Infection rises.
   - Aim near an incubator and run `/tf 5 1 0` -> verify Thermal Cauterize beam, incubation rollback, Infection reduction, acid pool & `BroodheartInfectionDebuff` cleanse, and cooldown enforcement on immediate re-cast.
   - Destroy all 3 initial incubators -> verify clean add sweep and automatic transition to Staged Boss Intro.
3. **Boss Intro, Multi-Phase Counterplay & Defeat**:
   - Watch the 4.5s subterranean fissure emergence and centered Boss title card (boss invulnerable until intro completes).
   - Fight into Phase 2 (`<=65% HP`) until **Synaptic Overgrowth** marks an incubator with the golden reticle; destroy or Cauterize it -> verify **Synaptic Backlash** stagger (`+65%` damage, glowing open core, `-35%` Infection).
   - Finish Phase 3 (`<=30% HP`) -> verify safe 2.5s authored death collapse (zero remaining adds/projectiles), persistent Bit 6 victory, and receipt of `BroodheartGland`.
4. **Functional Drop & Repeat Clear Improvement**:
   - Equip `BroodheartGland`, hit enemies 6 times -> verify orbiting 2x2 biomass pips, homing `BroodheartSymbioteBolt` volley + Venom/Ichor + modest heal, and tooltip Mastery Tier `1/3`.
   - Start Escalated Purge with `/tf 5 0 1` -> verify 4 hatcheries, 2.5s intro, `5s` Cauterize cooldown with Gland, and bonus spoils on clear.
5. **Retreat & Multiplayer Sync**:
   - Mid-fight, test manual retreat (`/tf 5 2 0`) AND walk >100 tiles away for 7s -> verify HUD return compass, zero leftover NPCs/projectiles, and `IsBattle == false`.
   - In Multiplayer (1 server + 2 clients, including mid-fight rejoin), verify Snapshot/Cauterize/EventFx sync via Channel 5 packets and `NetSend`/`NetReceive`, and verify only server awards Bit 6 & drops.

---

## Decisions & Limits

- **Zero SpriteBatch Begin/End**: All world-space art renders inside `ModNPC.PreDraw`, `ModProjectile.PreDraw`, and `PlayerDrawLayer`; HUD and Cauterize beam flash render inside `ModifyInterfaceLayers` (`InterfaceScaleType.UI`).
- **Zero Autoload Asset Misses**: Every `ModItem`, `ModNPC`, `ModProjectile`, and `ModBuff` explicitly overrides `Texture` to an existing author-owned PNG; boss omits `[AutoloadBossHead]` and uses `BroodheartMap` (`ModMapLayer`) with `FieldArt.Get("SporeNest")` instead.
- **No Tile Modification**: `FindChamberPoint` adapts to arbitrary underground chamber geometry without placing or breaking tiles.
- **Entity & Particle Caps**: Active hatched adds are capped at `7` (`9` Escalated), active acid pools at `4`, active boss incubators at `2`, and all dust/glow effects throttle cleanly under `BattleEffects.Reduced` and skip on `Main.dedServ`.
- **Single-Event Mutual Exclusion**: Uses `Conquest.Busy` and reports `IsBattle => Active`, ensuring no overlap with Chapter A/C, Crusade, or other Ascension modules.
