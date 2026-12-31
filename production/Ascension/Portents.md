# Portents Module (Channel 10 • Win Bits 12..15)

Individually opt-in vanilla-world-linked encounters that never alter or damage world tiles, default to **all opted out** in every world, never compete with campaign/bosses (`Conquest.Busy` + `IsBattle`), and respect private-world server policy (`PortentsServerConfig`).

## Channel 10 Routes & Actions (`/tf 10 <action> <value>` / Atlas)

| Action | Value | Behavior | Prerequisites / Notes |
| --- | --- | --- | --- |
| `0` | `0..3` | **Arm / Opt-in** to Portent `0..3` | Requires server permission (`PortentsServerConfig`). Idempotent: if already armed, prints live readiness hint. |
| `1` | `0..3` or `4` | **Opt-out / Disarm** Portent `0..3` (`4` = all) | Clears armed flag(s) and cleanly withdraws if that Portent is currently in Omen/Active (zero rewards). |
| `2` | `0` (any) | **Cancel / Withdraw** active Omen or encounter | Immediately clears all Portent NPCs & projectiles with zero tile damage and no rewards; keeps opt-in flags intact. 15s cooldown. |
| `3` | `0..3` | **Field Engage / Tactical Ping** | If idle & armed & `!Conquest.Busy` & `Conquest.Clean(p)` & time/location/progression met, launches encounter at player's site. If already active for `value`, pings anchor direction/distance & live objective. If Omen host, starts early. |
| `4` | `0..3` | **Toggle Opt-in** (convenience alias) | Arms if off; disarms (and withdraws if active) if on. |

`Status(Player p, int value)`:
- `value = 0..3`: per-Portent localized status (Active progress, Omen countdown, Armed + live readiness hint, or Opted out / Cleared).
- `value >= 4`: overall summary (`Cleared X/4 | Armed Y/4 | Boss War Charges: Z`, or live active encounter summary).

## The Four Opt-In Portents

| Value | Key | Win Bit | Progression Prereq | Time / Location / World Link | Encounter & Counterplay | Reward Relic & World Effect |
| --- | --- | --- | --- | --- | --- | --- |
| `0` | `BloodMoon` | `12` | Eye of Cthulhu, Evil Boss, King Slime, or Hardmode | **Vanilla Blood Moon night** + **Surface** (`Main.bloodMoon && !Main.dayTime && ZoneOverworldHeight`). Auto-recedes at dawn. | **Sanguine Siphon Spire**: shatter orbiting **Blood Vials** to drop barrier, cleanse 18% contamination, and expose core; dodge vertical Blood Eclipse lances. | `PortentsBloodCharm` (Sanguine Astrolabe) + Blood Moon Ward buff (`PortentsBloodWardBuff`) on future Blood Moons. |
| `1` | `DungeonRuin` | `13` | Skeletron defeated (`NPC.downedBoss3`) | Inside **Vanilla Dungeon** (`ZoneDungeon`). Uses open-air anchoring; zero tile edits. | **Spatial Ruin Monolith**: shatter **Phase Pylons** to open emerald **Stabilizer Rings** (`PortentsSurgeBuff`: +20% dmg & immunity to Spatial Fold pulse) and shock the monolith. | `PortentsRuinCompass` (Phase-Fold Compass) + Dungeon Spatial Ward (`PortentsRuinWardBuff`) in Dungeon. |
| `2` | `JungleHive` | `14` | Queen Bee, Evil Boss, or Hardmode | Inside **Jungle / Underground Jungle** (`ZoneJungle`). Zero tile/grass/bulb modification. | **Mycelial Bio-Bloom Core**: purge **Incubation Cysts** to trigger Synapse Backlash damage, cleanse 22% infection, and heal nearby defenders (+20 HP); evade drifting Bio-Spore Bombs. | `PortentsHiveFilter` (Chitin Spore Rebreather) + Jungle Purge Ward (`PortentsHiveWardBuff`) in Jungle. |
| `3` | `BossEscalation` | `15` | Any vanilla boss defeated | **Vanilla boss kill** (`PortentsNpcTag.OnKill`) while armed charges a War Signal (up to 3) & raises Escalation Tier (`1..4`). Surface kill -> 18s omen; underground kill -> stored until returning to **Surface**. Rematchable via Action 3 after bit 15 is won. | **Escalating War Front** (Tier I–IV): defeat 2–3 combined-arms waves and break **Shield Beacons** (dropping Counter-Battery Surge rings) to breach the **War Relay** while dodging Orbital Drop columns. | `PortentsWarBanner` (Escalation War Pennant, scales with cleared Portents 12..15) + Boss War Ward (`PortentsWarWardBuff`). |

## Server Config (`PortentsServerConfig`, ServerSide)

- `EnableWorldPortents` (default `true`): master toggle; disabling immediately withdraws any active Portent and blocks arming/triggers on private worlds.
- `AllowNonHostToggles` (default `true`): when `false` on a multiplayer server, only the localhost host may toggle/engage/cancel Portents.
- `AutoTriggerWhenArmed` (default `true`): when `false`, armed Portents never auto-start omens and only start on explicit `Action 3`.

## Gameplay Test Route

1. Verify default state in a fresh or existing world: `/tf 10 1 4` (or check Atlas `Status(10, p, 4)`) confirms `Armed 0/4`; nothing triggers unprompted.
2. **Blood Moon (0)**: `/tf 10 0 0` to arm. During a vanilla Blood Moon night on the Surface (post-EoC/Evil/King Slime), wait ~10s for the 12s Omen sigil (or `/tf 10 3 0`). Shatter Blood Vials, punish exposed Spire, verify Win bit 12 + `PortentsBloodCharm` + `PortentsBloodWardBuff`. Test `/tf 10 2 0` mid-omen or mid-fight to verify clean zero-remnant withdrawal.
3. **Dungeon Ruins (1)**: `/tf 10 0 1` to arm. Enter post-Skeletron Dungeon; wait ~9s or `/tf 10 3 1`. Shatter Phase Pylon, stand in emerald Stabilizer Ring during Spatial Fold pulse, shatter Monolith; verify Win bit 13 + `PortentsRuinCompass` + intact Dungeon tiles.
4. **Jungle Hive (2)**: `/tf 10 0 2` to arm. Enter Jungle (post-Queen Bee/Evil); wait ~11s or `/tf 10 3 2`. Purge Incubation Cysts (observe Synapse Backlash + heal), destroy Core; verify Win bit 14 + `PortentsHiveFilter` + intact Jungle tiles.
5. **Boss Escalation (3)**: `/tf 10 0 3` to arm. Defeat any vanilla boss (e.g., Eye of Cthulhu on surface -> 18s omen; or Wall of Flesh underground -> stored War Charge that starts omen on returning to surface). Clear waves & War Relay; verify Win bit 15 + `PortentsWarBanner` + Escalation Level persisted across save/reload.
6. **Private World & Opt-Out**: Toggle `EnableWorldPortents = false` or `AllowNonHostToggles = false` in Server Config and verify remote clients are denied with localized messages; opt out via `/tf 10 1 <0..3>` or `/tf 10 1 4`.
