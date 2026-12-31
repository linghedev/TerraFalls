# Module: Watch (Channel 4) — Bell-Quarter Vigil

Companion street-level branching arc to Chapter A (`Chapter.Vigil`), set inside the **physical Gothic city** around `Conquest.Site(0)` (including multi-floor interiors and sky-island placements, with zero tile damage).

## Channel / Action / Value & Prerequisites Table

| Channel | Action | Value | Purpose | Prerequisites / Authority |
| --- | --- | --- | --- | --- |
| `4` | `0` | `0` | Start **Branch 0: Street Rescue** (Escort Lamp-Warden & 3 residents to Sanctuary Vault -> **Win bit 0**) | Server/SP only; `!Conquest.Busy`, `Conquest.Clean(p)`, `Conquest.Site(0) != Zero`, `Conquest.Near(p, 0)` |
| `4` | `0` | `1` | Start **Branch 1: Street Last Stand** (Hold West & East barricades with Watch-Sergeant, Sapper-Corporal, Heavy Gunner -> **Win bit 1**) | Server/SP only; `!Conquest.Busy`, `Conquest.Clean(p)`, `Conquest.Site(0) != Zero`, `Conquest.Near(p, 0)` |
| `4` | `1` | `0` | **Cancel / Withdraw** active Watch cleanly (removes all Watch NPCs, bombs, and projectiles immediately) | Server/SP only; `Active`, caller is host or within arena (`1480px`) |
| `4` | `2` | `0` | **Field Signal (Auto-Context)**: Rescue rallies/heals nearby residents + draws aggro (+ raises Shelter Dome if bomb active); Last Stand reinforces nearest barricade + fires Garrison Volley (+ raises Aegis Ward if bomb active) | Server/SP only; `Active && !Ending`, caller in arena, `SignalCooldown == 0` (4.5s) |
| `4` | `2` | `1` | **Deploy Shelter / Aegis Ward** immediately around Lamp-Warden or Watch-Sergeant (`280` ticks / 4.6s) | Server/SP only; `Active && !Ending`, caller in arena, `SignalCooldown == 0` (6s) |
| `4` | `2` | `2` | **Rally / Reinforce Only** (same as `0` without auto-ward) | Server/SP only; `Active && !Ending`, caller in arena, `SignalCooldown == 0` (4.5s) |
| `4` | `3` | `0` | **Skip Entry Storm (Replay Fast-Forward)** straight into `StreetClash` | Server/SP only; `Phase == EntryStorm`, `Conquest.Won((int)Branch)` already true, host or in arena |
| `4` | `4` | `0` | **Chronicle & Keepsake Check**: prints Route 0 / Route 1 / Chapter A / Guard Rank status and grants any earned unclaimed keepsake (`WatchLanternCharm` / `WatchBastionSignet`) once per character per world | Server/SP only; caller alive (combat-compatible, works outside battle) |

`Status(Player p, int value)`:
- During active battle: returns live objective, timer/progress, or urgent Bomb Shock countdown & intercept/shelter counters.
- When idle near `Conquest.Site(0)`: passing `value = 0` or `value = 1` returns that specific branch's ready/replay summary; any other value returns overall Twin-Vigil guidance prompting the unplayed branch.

## Owned Files & Locations

- [WatchState.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Watch/WatchState.cs) — Enums, `WatchActor`, `WatchSnapshot` binary serializer.
- [WatchStage.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Watch/WatchStage.cs) — Multi-floor & sky-island-safe floor finder (`Conquest.Site(0)` + nearby city posts `24, 25, 3, 6, 1, 15`), zero tile edits.
- [WatchSystem.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Watch/WatchSystem.cs) — `WatchSystem : Expedition` (`Channel => 4`, `IsBattle`), `Handle`, `Status`, `NetSend`/`NetReceive`, `Read`, `SaveWorldData`/`LoadWorldData`, callbacks, rewards, clean teardown.
- [WatchSystem.Simulation.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Watch/WatchSystem.Simulation.cs) — Phase state machine (`EntryStorm -> StreetClash -> BombShock -> FinalPush -> Won/Lost`), 7 specific characters' AI & multi-floor pathing, garrison firing, barricade repair, resident escort/downed-revive, Warp-Shock Bomb intercept/shelter counterplay.
- [WatchEntities.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Watch/WatchEntities.cs) — `WatchGlobalNpc`, `WatchGlobalProjectile`, `WatchShockBomb` (`ModNPC`), `WatchShockWave` & `WatchRiftBolt` (`ModProjectile`), `WatchResolve` (`ModBuff`).
- [WatchItems.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Watch/WatchItems.cs) — `WatchLanternCharm` (Route 0 keepsake), `WatchBastionSignet` (Route 1 keepsake), `WatchSignalHorn` (combat-usable Channel 4 field horn + craftable recipe), `WatchAccessoryPlayer`.
- [WatchArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Ascension/Watch/WatchArt.cs) — Client-only `WatchClientSystem`, `WatchMapLayer`, and `WatchArt` 2x2 coarse-pixel renderer + HUD + narrative caption strip + victory tableau.
- [Watch.json](/Users/linghe/project/terraria/production/Ascension/Watch.json) — Flat bilingual (`zh`/`en`) localization table.

## Cast, Branch Outcomes & Story Callbacks

- **Route 0 — Street Rescue (`Win bit 0`)**:
  - Cast: **Lamp-Warden**, **Bell-Foundry Apprentice**, **Hearth-Keeper**, **Quarter-Archivist**.
  - Mechanics: Multi-floor rescue & escort to Sanctuary Vault, aggro drawing, 18s downed-resident revive window, Sanctuary Lantern Halo, Shelter Dome vs Warp-Shock Bombs.
  - Outcomes: `PerfectRescue` (3/3 saved — rising hearth lanterns & triumphant epilogue) vs `CostlyRescue` (1–2 saved — sober vigil flame epilogue).
  - Reward: `WatchLanternCharm` (once per character per world) + `CeramiteBar` + `WarpEssence` (+ `WatchSignalHorn` on perfect / 2+ intercepts).
- **Route 1 — Street Last Stand (`Win bit 1`)**:
  - Cast: **Watch-Sergeant**, **Sapper-Corporal** (West Barricade), **Heavy Gunner** (East Barricade).
  - Mechanics: Two physical-floor street barricades with integrity & proximity/horn repair, real server-authoritative garrison las/stubber fire, Aegis Shield Wall vs Warp-Shock Bombs.
  - Outcomes: `UnbrokenLine` (both barricades standing — raised banner & sky flare) vs `BloodyHold` (one flank fallen — gritty last-step hold).
  - Reward: `WatchBastionSignet` (once per character per world) + `CeramiteBar` + `RiftSeal` (+ `WatchSignalHorn` on unbroken / 2+ intercepts).
- **Non-Cyclic Story Callbacks**:
  - Reads `ChapterWorld.World.Victories` bit 1 (Chapter A cleared), `Crusade.World.HasWon(Front.Rift)`, `Conquest.Suited(p)`, `Conquest.Rank(p, 24)`, and `Conquest.Won(0/1)` without mutating or depending cyclically on any other module.
  - Clearing one branch unlocks a localized prompt to replay the opposite branch; clearing both triggers the Twin-Vigil Chronicle (with distinct text depending on whether Chapter A is already cleared).

## Gameplay Test Route

1. Travel to the physical Gothic city (`Conquest.Site(0)` — works on surface, multi-floor interiors, or sky island).
2. Run `/tf 4 4 0` to verify idle localized Chronicle & guidance.
3. Run `/tf 4 0 0` (Route 0: Street Rescue):
   - Observe playable 9s `EntryStorm` with breach fissures, vanguard raiders, and narrative caption.
   - Move across city floors to rally all 3 pinned residents (or trigger `/tf 4 2 0` / left-click `WatchSignalHorn`), escort them into the Sanctuary Vault, and test downed-resident revive if one falls.
   - During `BombShock`: destroy Bomb #1 (`WatchShockBomb`) before fuse hits 0 to verify **Intercept** backlash (`Intercepts` counter increments); let Bomb #2 detonate while standing inside the Lamp-Warden's golden **Shelter Dome** to verify **Shelter** block (`0` damage, `Sheltered` counter increments).
   - Defeat the `FinalPush` Breach Champion -> verify `Conquest.Won(0)` set, `WatchLanternCharm` granted, unique `PerfectRescue`/`CostlyRescue` outcome banner, and replay prompt for Route 1.
4. Run `/tf 4 0 1` (Route 1: Street Last Stand):
   - Fight beside Watch-Sergeant, Sapper-Corporal, and Heavy Gunner; verify garrison laser tracers damage raiders, stand near damaged barricade (or use `/tf 4 2 0`) to repair it, handle `BombShock` intercept/shelter, defeat Breach Champion -> verify `Conquest.Won(1)` set, `WatchBastionSignet` granted, and **Twin-Vigil Complete** announcement.
5. Verify replay & clean cancel:
   - Start `/tf 4 0 0` again, immediately run `/tf 4 3 0` to verify replay storm skip.
   - Run `/tf 4 1 0` mid-battle to verify instant zero-remnant teardown (all raiders, bombs, projectiles removed, zero tile damage).
   - Verify `ReduceFlashes` and `ShowBattleSky = false` in `BattleOptions` keep bomb countdown rings, shelter domes, and character silhouettes crisp.

## Design Decisions & Limits

- Friendly guard & resident characters are server-authoritative tracked structs synced in compact `Conquest.Packet(4)` snapshots rather than Terraria town NPCs so they never corrupt town housing, never fall into sky-island void, and cross multi-floor interiors reliably via stairwell-tether step recovery.
- `WatchShockBomb` is a real targetable `ModNPC` so any weapon/class/doctrine can physically intercept it; `WatchShockWave` checks `IsPointSheltered` so the golden Shelter Dome provides authoritative zero-damage counterplay.
- No tiles or walls are ever placed or destroyed; all barricades, vaults, fissures, and banners are 2x2 pixel world overlays.
- Active raiders are hard-capped at 6 during clashes (4 during bomb waves) and tracers at a 16-slot ring buffer for steady frame times and low-effects clarity.
