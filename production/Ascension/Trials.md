# Ascension Module: Trials (Channel 3)

## Channel / Action / Value Wiring Table

| Channel | Action | Value | Prerequisites | Effect |
| --- | --- | --- | --- | --- |
| `3` | `0` | `f` (`0..33`) | Server/SP, `!Active && !Conquest.Busy`, `Conquest.Clean(p)`, `Conquest.Rank(p, f) >= 2`, `Conquest.At(p, f)` | Starts the 3-stage faction combat trial `f` anchored at `Conquest.Post(f)` (fallback `p.Bottom` if post is zero). Rank 2 runs award `Conquest.Advance(player, f, 2)` to all eligible nearby Rank-2 participants on victory; Rank 3 runs launch as repeatable practice with zero duplicate loot. |
| `3` | `1` | `0` (ignored) | Server/SP, `Active && !Ending`, caller is starter or within arena radius | Gracefully withdraws the active trial, sweeps all trial foes/objectives/hazards, broadcasts idle state, no rewards. |

- **Status Hook**: `TrialsSystem.Status(Player p, int f)` returns a compact localized status/objective hint for faction `f` (locked / ready + mechanic hint / cleared + replayable / live active stage & objective).
- **IsBattle**: `TrialsSystem.IsBattle` reports `Active` throughout the encounter so `Conquest.Busy` blocks competing major events.
- **MP Sync**: Bounded SERVER->CLIENT snapshots via `Conquest.Packet(3)` + `Read(BinaryReader)`, plus `ModSystem.NetSend`/`NetReceive` for late-joining clients.

## 34 Distinct Faction Trials Summary

All 34 factions (`00..23` from `LegionCatalog`, `24..33` Guard / Guardians / Sisters / Mechanists / Titans / Chaos / Hive / Tomb / Orc / Azure) have unique `(TrialsMode, TrialsTwist)` combinations, faction 2x2 pixel-art palettes, 3-stage encounter scripts, and distinct win/risk mechanics:

- **Precision / Cipher / Order**: `00 DarkAngels` (linked 4s conduit meltdown window), `14 ThousandSons` (true Rune-Seal cipher + hovering blades), `27 Mechanists` (ordered `1->2->3` circuit nodes), `08 RavenGuard` (silver glint tells vs exploding decoys), `11 NightLords` (blackout vigilance flare + Terror Totems), `17 AlphaLegion` (Hydra counter-phase operative dissection).
- **Defend / Escort**: `03 ImperialFists` (Aegis Core vs sappers & mortars), `05 IronHands` (dual servo-relay repair + gun-drones), `19 GreyKnights` (Silver Ward + upper/lower Warp Tears), `24 Guard` (trench hold + Tank main-cannon lanes), `18 BlackTemplars` (Consecrated Banner 3-checkpoint escort), `22 BloodRavens` (Relic Servo-Skull 3-waypoint escort).
- **Dodge Zones / Safe Pockets / Gauntlets**: `07 Salamanders` (magma geysers + cooling safe pockets + Forge Vents), `09 EmperorsChildren` (harmonic sonic rings + Resonator Crystals), `10 IronWarriors` (Spotter-accelerated artillery craters), `21 BlackLegion` (diagonal rift-cleaves + Rift Anchors), `13 DeathGuard` (rising low-tier miasma + Blight Cysts).
- **Relay / Stampede / Aerial / Stance Duels**: `01 WhiteScars` (waypoint sprint gates + lightning trails), `32 Orc` (charging Scrap-Buggies stalling into overheated engine windows), `04 BloodAngels` (aerial dive zones + landing punish windows), `25 Guardians` (3-stance glaive precision duels), `33 Azure` (Markerlight Drones locking rail-lances).
- **Timed Priority / Pack / Arena / Void-Shield**: `02 SpaceWolves` (Howler Totems enraging pack), `23 Carcharodons` (floor ripple jaw-lunges), `30 Hive` (Synapse Nodes shocking brood swarm), `31 Tomb` (5s Reanimation Cores reviving warriors), `16 WordBearers` (channeling Obelisks vs 100% ritual gauge), `28 Titans` (Capacitor Pylons cracking miniature Titan-Proxy Void-Shield), `12 WorldEaters` (shrinking brass ring stabilized by hits), `15 SonsOfHorus` (marked Command Captain decapitation timer), `20 Deathwatch` (rotating Melee/Ranged/Arcane expose aspects), `06 Ultramarines` (Codex fire-box -> priority officer -> crossfire), `26 Sisters` (3 tiered Sacred Braziers), `29 Chaos` (9s Fourfold Warp Shift).

## Gameplay Test Route

1. Reach a faction post (`Conquest.At(p, f)`) with `Conquest.Rank(p, f) == 2` and `Conquest.Clean(p) == true`.
2. Verify Atlas shows `Status(p, f)` ready hint; trigger `/tf 3 0 <f>` (or Atlas button) to start.
3. Confirm Stage 1 -> 2 -> 3 progression, telegraphs (visible at normal and `ReduceFlashes` low effects), custom 2x2 pixel silhouettes, and active risk/objective HUD bars.
4. Test **victory**: defeat Stage 3 -> verify `Conquest.Advance(p, f, 2)` advances nearby Rank-2 participants once, zero NPC/coin drops, and zero lasting tile edits.
5. Test **repeatable practice**: at Rank 3, run `/tf 3 0 <f>` again -> verify `[Practice]` badge, full combat trial, and no duplicate loot on clear.
6. Test **withdrawal & failure**: run `/tf 3 1 0` (immediate clean withdraw) and also leave arena >7s (countdown banner + automatic withdraw) and let core/timer fail -> verify all trial NPCs and projectiles vanish cleanly.
7. Test **MP & join-in-progress**: start trial on server with Player A (Rank 2), have Player B (Rank 2) join server mid-trial and walk to post -> verify Player B immediately sees synced HUD/zones/foes and also receives `Conquest.Advance` on victory; verify Rank 0/1 bystanders do not skip rank.

## Decisions & Limits

- **Zero SpriteBatch Begin/End**: World overlays render inside `ModifyInterfaceLayers` (`InterfaceScaleType.Game` before `"Vanilla: Entity Health Bars"`), HUD renders in `InterfaceScaleType.UI` before `"Vanilla: Mouse Text"`, and entities/hazards draw directly in `PreDraw`.
- **Layered Platform Rooms**: `FindRoomPoint` scans vertically for open non-solid spaces (treating `Main.tileSolidTop` platforms as valid floors), grounded foes support `CanFallThroughPlatforms` + anti-stuck room phasing, and airborne/hovering foes stay bounded near the room anchor so compact or multi-floor rooms never softlock.
- **No Loot / No Tile Edits / No Debug Credit**: All trial NPCs set `NPC.value = 0` and return `false` in `PreKill`; no `WorldGen` or `Main.tile` writes occur; SP debug activation mid-fight taints the attempt so progression cannot be cheesed.
- **Entity Backing Texture**: Uses vanilla `"Terraria/Images/MagicPixel"` with 100% custom 2x2 pixel-grid `PreDraw` rendering, avoiding any autoload asset misses.
