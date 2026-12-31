# Module Apothecary — Channel 7 (`Warhammer40kMod.Common.Ascension`)

Combinable, non-exclusive 4-track progression (`Heavy Gene Therapy`, `Melee Action Augments`, `Mechanical Pilot Implants`, `Psychic Discipline`) plus the playable 3-phase **Psychic Awakening Rite (World Flag Bit 21)**.

- **Expedition Channel**: `7` (`ApothecarySystem : Expedition`)
- **World Victory Bit**: `21` (`Conquest.Win(21, anchor)`)
- **Keybinds**: `C` (`ApothecarySkill`: cast bound active skill / surge-attune during Awakening Rite), `N` (`ApothecaryPanel`: open/close Apothecarion Console UI)
- **Armor Movement Safety**: Never overrides `Player.velocity`, `PreUpdateMovement`, `FreeDodge`, or `ConsumableDodge`. Fully compatible with `PowerArmor` (dash/dive/jumpjets/Iron Halo), `CounterplayPlayer` (parry/riposte/evade), `DoctrinePlayer`, and `WalkerPilot`.
- **Titan Production**: Separate module by others; Pilot Implants enhance `Dreadnought` / `ImperialKnight` sorties and plasma cooling without touching Titan build chains.

---

## 1. Parent Atlas & `/tf 7 <action> <value>` Action API

All client UI buttons and `/tf` commands dispatch through `Conquest.Send(7, action, value)` and execute strictly on Server / SP inside `ApothecarySystem.Handle(Player p, int action, int value, Vector2 aim)`.

| Action | Name | Value (`0..65535`) | Description | Prerequisites / Authority Checks |
|---:|---|---:|---|---|
| `0` | `StatusReport` | `0` | Prints localized progression summary + live lab proximity to chat | Active player |
| `1` | `UpgradeTrack` | `0`=Gene, `1`=Melee, `2`=Implant, `3`=Psy | Advances track `0→1→2→3`, atomically consuming real inventory materials (synced via `SyncEquipment` in MP) | `Conquest.Clean(p)`, Tier `< 3`, matching **Smart Lab**, required materials. For `Psy 0→1`, requires `Conquest.Won(21)` (or run `Action 20` Awakening Rite) |
| `2` | `SetMode` | `(track << 2) \| mode` (`0..15`) | Sets active stance/discipline (`0`=Dormant, `1..2`, or `1..3` for Psy). **Zero cost, instant mix-and-switch** | `mode == 0` always valid; `mode > 0` requires track Tier `>= 1` |
| `3` | `CycleMode` | `0`=Gene, `1`=Melee, `2`=Implant, `3`=Psy | Cycles active mode (`1 → 2 → (3) → 0 → 1`) for one-click Atlas wiring | Track Tier `>= 1` |
| `4` | `SelectActiveSkill` | `0`=Gene, `1`=Melee, `2`=Implant, `3`=Psy | Binds track's active skill to `[C]` hotkey | Track Tier `>= 1` |
| `10` | `CastSkill` | `0..3` specific track, or `4` currently bound `[C]` track | Executes server-authoritative active skill toward `aim` (spawns player-owned projectile via `AuthorizedShot` in MP) | Track Tier `>= 1`, Mode `!= 0`, off cooldown, `30` Mana for Psy |
| `20` | `StartAwakening` | `0` | Starts the 3-phase interactive **Psychic Awakening Rite (Bit 21)** at player's surface or sky-fallback Cathedral anchor | `!Conquest.Busy && Conquest.Clean(p)`, **Chapel Lab**, open ground in `ZoneOverworldHeight` (or `ZoneSkyHeight` at the generated `Site(1)` Cathedral landmark), `WarpEssence x6 + FallenStar x3` |
| `21` | `RitualPulse` | `0` | Interactive **Harmonic Surge** during active Awakening Rite: `+55%` instant attune on nearby Harmonic Ring (`<=185px`) or disrupt nearby Perils Conduit (`<=340px`, `-90t` charge + 65 dmg) | Awakening active, within `1480px`, 2s cooldown |
| `22` | `AbortAwakening` | `0` | Clean tactical withdrawal from active Awakening Rite, despawning all event NPCs/projectiles | Awakening active; host or solo |
| `30` | `ToggleConsole` | `0` | Opens/closes the client Apothecarion Console modal | Active player |
| `99` | `SyncRestore` | `0` (payload ignored) | Internal client-join read-only resync request (sent by `ApothecaryPlayer.OnEnterWorld`); server replies with its own authoritative per-name record and **never trusts client payload to raise tiers or alter modes/cooldowns** | Internal MP resync only |

### Localized `Status(Player p, int value)` Endpoints
- `Status(p, 0)`: Active Awakening progress banner if `IsBattle`, otherwise 4-track summary (`Gene/Melee/MIU/Psy` tiers + Awakened flag).
- `Status(p, 1..4)`: Detailed per-track status (`Gene=1`, `Melee=2`, `Implant=3`, `Psy=4`) with active mode & next upgrade price.
- `Status(p, 5)`: Awakening Rite status (live phase/progress/stability, Completed, or Ready at Chapel).

---

## 2. Smart Lab Requirements (Factory / Chapel + Legacy Field Fallback)

| Lab Key | Landmark Satisfaction | Field / Legacy World Satisfaction (`±7` tiles bounded scan) |
|---|---|---|
| `Either` (Gene, Melee) | Near **Cathedral/Chapel** (`Conquest.Near(p, 1)`) OR **Works/Factory** (`Conquest.Near(p, 2)`) | `ImperialForge` + any of `AlchemyTable`, `Bottles`, `CrystalBall`, `Bookcases`, `TinkerersWorkbench`, `Anvils`, `MythrilAnvil`, `HeavyWorkBench` |
| `Factory` (Pilot Implants) | Near **Works/Factory** (`Conquest.Near(p, 2)`) | `ImperialForge` + any of `TinkerersWorkbench`, `Anvils`, `MythrilAnvil`, `HeavyWorkBench` |
| `Chapel` (Psychic Discipline & Awakening Rite) | Near **Cathedral/Chapel** (`Conquest.Near(p, 1)`) | `ImperialForge` + any of `CrystalBall`, `AlchemyTable`, `Bottles`, `Bookcases` |

---

## 3. Material Price Sheet & Track Breakdown (No Permanent Exclusivity)

### Track 0 — Heavy Gene Therapy (`Lab: Either`)
- **Tier 1 (Ossmodula Graft)**: `CeramiteBar x5`, `TyranidChitin x6`, `HealingPotion x5`
  - `+20 Max HP`, `+4 Def`, `+1 HP/s` regen, `+4%` DR while suited.
- **Tier 2 (Black Carapace)**: `CeramiteBar x10`, `HiveSynapse x2`, `TyranidChitin x12`, `GreaterHealingPotion x5`
  - `+45 Max HP`, `+9 Def`, `+2 HP/s` regen, `+7%` DR & grounded knockback immunity while suited; **Parry/Riposte Clotting** (`+12 HP`, 4s ICD).
- **Tier 3 (Belisarian Furnace)**: `CeramiteBar x16`, `RotHeart x1`, `TyrantFang x1`, `BlightCell x2`
  - `+75 Max HP`, `+15 Def`, `+3.5 HP/s` regen, `+10%` DR while suited; **Parry/Riposte Clotting** (`+22 HP`, 4s ICD); **Emergency Bio-Furnace** (at `<=30% HP`, cleanses DoTs, heals `25% Max HP`, grants 5s Gene Surge + Bio-Shock Pulse, 75s debuff ICD).
- **Switchable Modes**:
  - `1 · Bulwark Carapace`: `+(2/4/6)` Def, `+3/5/8%` DR, halves `CounterplayPlayer` parry-whiff vulnerability.
  - `2 · Stimulant Gland`: `+6/10/15%` Melee & Ranged crit, `+5/8/12%` additive `moveSpeed`.
- **Active Skill (`CD 28s`)**: **Gene-Seed Surge** — 6–8s heavy regen & +12% DR, cleanses Bleed/Poison/Chilled/BrokenArmor, emits `ApothecaryBioPulse`.

### Track 1 — Melee Action Augments (`Lab: Either`)
- **Tier 1 (Myomer Reflex Tendons)**: `CeramiteBar x5`, `CeramiteScrap x8`, `FallenStar x4`
  - `+8%` Melee dmg, `+8%` Melee speed, `+6` Melee AP.
- **Tier 2 (Servo-Lock Wrist Stabilizers)**: `CeramiteBar x10`, `RageCog x2`, `HiveSynapse x1`, `HellstoneBar x8`
  - `+14%` Melee dmg, `+13%` Melee speed, `+12` Melee AP; **Counterplay Follow-Through** (next melee hit within 2.5s of Parry/Riposte/Evade Graze fires `ApothecaryCleaveArc` + `+10` AP).
- **Tier 3 (Apex Duelist Synaptics)**: `CeramiteBar x16`, `BloodEmber x1`, `DiscordPearl x1`, `RageCog x3`
  - `+20%` Melee dmg, `+18%` Melee speed, `+18` Melee AP; Counterplay Follow-Through shaves `10%` off Melee skill CD; every 4th melee strike unleashes `ApothecaryCleaveArc` applying `Sundered (-12 Def)`.
- **Switchable Modes**:
  - `1 · Reflex Tempo`: `+6/10/14%` Melee speed, `+6/9/12%` Melee crit; Parry/Riposte/Evade Graze grants 2.5s `Myomer Reflex Surge`.
  - `2 · Execution Rend`: `+8/14/20%` Melee dmg vs foes `<=50% HP`, `+5/9/14` Melee AP, melee strikes apply `Sundered (-12 Def)`.
- **Active Skill (`CD 14s`)**: **Kinetic Cleave Arc** — fires aimed 3-pierce sunder wave (`ApothecaryCleaveArc`), grants 4s Reflex Surge, and primes next melee hit within 3s for guaranteed crit `+35%` dmg.

### Track 2 — Mechanical Pilot Implants (`Lab: Factory`)
- **Tier 1 (Cortex MIU Jack)**: `CeramiteBar x6`, `NecrodermisShard x6`, `Wire x25`
  - On foot: `+6%` Ranged & Summon dmg, `+6%` Ranged crit, faster Plasma cooling.
  - In Walker (`Dreadnought`/`ImperialKnight`): `+6` Def, extra Battery regen, `~15%` faster Refit & RadioDelay recovery.
- **Tier 2 (Gyro-Stabilized Servo Spine)**: `CeramiteBar x12`, `DynastySigil x2`, `NecrodermisShard x12`, `Cog x20`
  - On foot: `+11%` Ranged & Summon dmg, `+10%` Ranged crit, `+4` Def, faster Plasma cooling.
  - In Walker: `+10` Def, `+6%` DR, active Heat cooling, `+15%` sortie duration, `~25%` faster Refit/Radio recovery.
- **Tier 3 (Machine-Spirit Neural Lattice)**: `CeramiteBar x18`, `CrownShard x1`, `DynastySigil x3`, `NecrodermisShard x18`
  - On foot: `+16%` Ranged & Summon dmg, `+14%` Ranged crit, `+8` Def, hovering **Servo-Skull Auspex** pings nearest enemy every 1.5s (`Auspex Lock +10% dmg taken`).
  - In Walker: `+14` Def, `+10%` DR, `+25%` sortie duration, `~35%` faster Refit/Radio recovery, Walker hits apply `Auspex Lock`.
- **Switchable Modes**:
  - `1 · Auspex Gyro`: `+4/7/10%` Generic crit, faster Walker Battery regen & Heat dissipation.
  - `2 · Reactor Overlink`: `+4/8/12%` Ranged/Summon dmg, `+4/8/12` Generic AP; periodic bio-shock vent when Walker `Heat >= 50`.
- **Active Skill (`CD 22s`)**: **Machine-Spirit Overdrive** — vents `60` Walker Heat & refills `350` Battery (or clears `PlasmaHeat` on foot), grants 6s Overdrive buff, and fires chaining `ApothecaryArcBolt` (chains 3 targets + `Auspex Lock`).

### Track 3 — Psychic Awakening & Discipline (`Lab: Chapel`)
- **Psychic Awakening Rite Offering (`Action 20`, Bit 21)**: `WarpEssence x6`, `FallenStar x3`
  - Completing the 3-phase Rite sets `Conquest.Win(21)`, grants **Psy Tier 1** directly to all clean nearby participants, and awards `RiftSeal x1` on first personal awakening.
- **Tier 1 (Sanctioned Psyker — Chapel Attunement if Bit 21 already won)**: `WarpEssence x8`, `RiftSeal x1`, `FallenStar x5`
  - `+40 Max Mana`, `+10%` Magic dmg, `+6%` Magic crit, `+4` Mana regen.
- **Tier 2 (Epistolary Conduit)**: `WarpEssence x16`, `RunePlate x2`, `Resonator x2`, `RiftSeal x2`
  - `+80 Max Mana`, `+17%` Magic dmg, `+11%` Magic crit, `+8` Mana regen, `+6%` DR while `Mana >= 40%`.
- **Tier 3 (Chief Librarian Transcendence)**: `WarpEssence x24`, `PrismEye x1`, `RiftSeal x3`, `RunePlate x3`, `Resonator x3`
  - `+120 Max Mana`, `+24%` Magic dmg, `+16%` Magic crit, `+12` Mana regen, `+10` Magic AP; **Psychic Counterplay** (Parry/Evade Graze restores `+35 Mana` and shaves `2s` off Psy skill CD).
- **Switchable Disciplines (3 modes + Dormant)**:
  - `1 · Telekinesis Aegis`: `+(6/10/14)` Def & knockback immunity while `Mana >= 20%`. Active (`30 Mana, CD 12s`): expanding `ApothecaryPsyWave` that **clears non-boss hostile projectiles** in `152px` + grants 5s `Telekinetic Aegis`.
  - `2 · Pyromancy Lance`: `+5/9/14%` Magic dmg & magic hits ignite foes. Active (`30 Mana, CD 12s`): piercing aimed `ApothecaryPsyLance` with burst detonation.
  - `3 · Divination Ward`: `+6/10/15%` all-class crit & creature detection. Active (`30 Mana, CD 12s`): `400px` `ApothecaryPsyWave` applying `Prescient Mark (-10 Def, +8% dmg taken)` + 4s Reflex Surge.

---

## 4. Server Authority, World Isolation & Persistence

- **Server-Owned Upgrade Levels (MP)**: On a multiplayer server, all track tiers (`0..3`), active modes (including intentional `0` = Dormant), bound `[C]` active skill, remaining per-track cooldowns, and first-awakening bonus are strictly owned by the server/world in `ApothecarySystem._records` (keyed by character name, persisted in `apothecaryChars`). Tiers advance only via server-validated `UpgradeTrack` or server-completed Awakening victory.
- **No Client Tier Injection via `SyncRestore (99)`**: `HandleSyncRestore` never reads or trusts client-supplied `packed` bits to raise tiers or modify modes/cooldowns. On MP servers it acts solely as a read-only resync request that ensures the server's per-name record is restored and broadcasts `SyncPlayer` back to the caller; in SP it is a no-op.
- **SP Local Character Backup & Zero World Mixing**: `ApothecaryPlayer` captures an in-memory backup of the local SinglePlayer character progression on `LoadData` (and updates it during SP play). When joining a multiplayer server, active runtime fields are cleared until the server pushes its world-owned state, and `SaveData` persists the in-memory SP backup rather than the server's progression—preserving local SP character progress even after joining a server with different progression and preventing SP and MP worlds from mixing.
- **Per-Name Mode & Cooldown Restoration**: World records store sanitized modes (preserving Dormant `0` without forcing mode `1`), bound skill, and remaining per-track cooldowns (`cd0..cd3`). Rejoining a running server subtracts elapsed server update ticks from stored cooldowns, preventing disconnect-reconnect cooldown bypass while letting cooldowns naturally tick down while disconnected or dead.
- **Sky-Fallback `Site(1)` Awakening Safety**: `HandleStartAwakening` accepts `ZoneSkyHeight` when the player is at the generated `Site(1)` Cathedral landmark (such as small-world or retrofitted old-world sky variants), safely falling back to `Site(1)`'s arrival-pad floor if needed and clamping all spawned ritual nodes, NPCs, teleports, and shear columns inside safe world bounds.

---

## 5. Concise End-to-End Gameplay Test Route

1. **Lab Discovery & Console**: Stand near Cathedral (`site 1`), Works (`site 2`), or a placed `ImperialForge` + `AlchemyTable`/`TinkerersWorkbench`. Verify bottom-left lab prompt appears; press `N` (or `/tf 7 30 0`) to open Apothecarion Console.
2. **Real-Material Upgrade & Mix/Switch**: Bring `CeramiteBar x5`, `TyranidChitin x6`, `HealingPotion x5`. Click **Upgrade T1** on Gene Therapy (or `/tf 7 1 0`). Verify materials consumed, HP/Def increased, and `/tf 7 3 0` freely cycles `Bulwark ↔ Stimulant ↔ Dormant` with zero loss.
3. **Active Skills & Zero Movement Conflict**: Upgrade Melee T1 & Implant T1 (at Factory/Forge+Anvil). Wear Astartes/Terminator armor: verify double-tap dash, Down+Jump dive, `X` Parry, and `Z` Evade work identically while casting `[C]` skills (`ApothecaryBioPulse`, `ApothecaryCleaveArc`, `ApothecaryArcBolt`).
4. **Psychic Awakening Event (Bit 21)**: At Chapel (including sky-fallback `Site(1)` in `ZoneSkyHeight`, or `ImperialForge` + `CrystalBall` on surface), carry `WarpEssence x6 + FallenStar x3` and click **Start Awakening Rite** (`/tf 7 20 0`).
   - Stand inside cyan-gold **Harmonic Rings** or press `[C]` nearby to surge-attune.
   - Destroy spawning **Perils Conduits** before their tether ring closes (verify heal + progress backlash).
   - Dodge telegraphed **Astral Shear** beams in Phase 2, then defeat the **Astral Veil Warden** in Phase 3.
   - Confirm `Conquest.Won(21)` is set, `Psy Tier 1` unlocks automatically, and Telekinesis/Pyromancy/Divination modes switch freely with `[C]` casts.
5. **Save/Load, MP Server Authority & SP Isolation**: Save & exit world, reload character in SP and MP; verify all 4 tiers, Dormant/active modes, remaining cooldowns, and Bit 21 persist and sync per world. Verify `/tf 7 99 65535` cannot raise tiers on MP or SP, and verify joining an MP server with different progression leaves the character's local SP `.plr` progression untouched on return to SP. Test withdrawal/abort (`/tf 7 22 0` or leaving arena >6s) to confirm zero remnant NPCs or projectiles.
