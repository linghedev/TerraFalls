# Module Brass — Domain of the Murdered Sun (Channel 14, Win Bit 8)

Original brass/blood final avatar encounter (**Crucible of Brass**, a faceless animated colossal weapon-forge under a bleeding Murdered Sun).

## Channel / Action / Value / Prerequisite Table

| Channel | Action | Value | Prerequisite | Effect |
| --- | --- | --- | --- | --- |
| `14` | `0` | `0` | `Conquest.Won(2)`, `!Conquest.Busy`, `Conquest.Clean(p)`, open surface | Starts the Brass Domain final avatar encounter with a 9s staged playable entrance. Repeating `action 0` while in `Intro` skips the remaining intro if `Conquest.Won(8)` is already set. |
| `14` | `0` | `1` | `Conquest.Won(2)` & `Conquest.Won(8)` | Starts the encounter directly skipping the staged intro (veteran fast-start). |
| `14` | `1` | `0` | Active Brass battle, player inside arena | **Iron Clash Focus** (optional manual counter stance, 22t active / 36t success cd / 92t whiff cd). Works without Power Armor to intercept/deflect golden-sign strikes. Natural melee/weapon swings, close attacks, and Power Armor X-Parry also deflect without needing Action 1. |
| `14` | `2` | `0` | Phase IV active, Gunline deployed, Charge >= 50% | **Allied Gunline Full Broadside** order: unleashes synchronized twin-flank fire onto the boss, pushes back the Annihilation Timer by up to +8s, and shatters Phase IV Iron Guard for 4s. (Also auto-triggers at 100% charge via natural deflections or rallying at either flank Banner.) |

Atlas status hook: `Conquest.Status(14, p, 0)` returns a succinct localized prerequisite or live phase tip.

## Four-Phase Encounter Overview

1. **Staged Entrance (9s, playable)**: Murdered Sun splits overhead, distant parallax forge chains drop, molten crucible pillar descends, and the Crucible of Brass forges mid-air. Skippable on repeat clears (`Conquest.Won(8)`).
2. **Phase I — High-Speed Weapon Duel (`100% -> 72%`)**: Flanking twin cross-slashes, Anvil Drop shockwaves, falling forge chains, and **Golden-Sign Clash Lunges** (white-gold cross-star glint + chime). Countering via melee swing, close attack, X-Parry, or Action 1 triggers **Clash Stagger (3s)** and grants `BrassTemperedBuff`.
3. **Phase II — The Battlefield Breaks (`72% -> 45%`)**: Virtual blood-slag fissures split the arena floor (zero tile edits) while two **Steel-Gold Refuge Wards** appear on the flanks. Periodic **Slag Tide** eruptions damage open ground outside Refuge Wards; falling chains anchor briefly and can be smashed.
4. **Phase III — Towering Sky Engine (`45% -> 20%`)**: An enormous animated distant forge-god silhouette emerges behind the Murdered Sun in `BrassSky` with rotating gear-halos and articulated sky-arms. Intervenes with a **Giant Sky-Sword** (`BrassSkySwordProj`) that cleaves vertically and emits two deflectable Golden-Sign shock-discs (deflecting cracks the Sky Engine and staggers the boss), plus diagonal bellows volleys containing deflectable furnace cores. Adds subtle edge-frame space distortion without altering inputs.
5. **Phase IV — Final Stand & Allied Gunline (`20% -> 0%`)**: A real **45-second Annihilation Countdown** lowers a giant execution blade from the Murdered Sun. At 2s, a visible **Allied Imperial Gunline** breaks in on both flanks (armored barricades, troopers, heavy cannons, banners, autonomous tracer fire). Deflecting golden strikes (`+35%`), smashing anchored chains (`+18%`), or rallying inside the flank Banner zone charges **Full Broadsides** (auto at 100% or manual via `/tf 14 2` at >=50%) that push back the Annihilation Timer by +8s and shatter Phase IV armor.
6. **Staged Defeat, Loot, Restoration & Withdrawal**: 3.5s staged shatter animation -> `Conquest.Win(8, center)` -> grants **Heart of the Brass Crucible (`BrassAnvilHeart`)** to each clean participant in range + material drops -> 2.5s sky/field restoration. Leaving/dying for 7s or letting Annihilation hit 0 cleanly withdraws and removes only Brass entities.

## Concise Gameplay Test Route

1. Confirm gate: before `Conquest.Won(2)`, `/tf 14 0 0` rejects with prerequisite notice and `Status(p, 0)` displays lock tip.
2. Clear Enhanced Blood Champion (bit 2), stand on open surface, run `/tf 14 0 0`.
3. Watch 9s staged entrance (confirm player can move, no tiles altered).
4. **Phase I**: Let a Golden-Sign Clash Lunge or Cleaver approach; counter via melee swing, X-Parry, or `/tf 14 1 0` -> confirm golden rebound, 3s Clash Stagger, and `BrassTemperedBuff`.
5. **Phase II (~72% HP)**: Confirm hard phase gate prevents skipping; wait for Slag Tide warning and stand inside either Steel-Gold Refuge Ward (safe) vs outside (damaged); smash an anchored falling chain.
6. **Phase III (~45% HP)**: Observe Towering Sky Engine in sky, dodge Giant Sky-Sword corridor, deflect one of its Golden-Sign shock-discs -> confirm sky engine recoils and boss staggers. Toggle `ShowBattleSky = false` and `ReduceFlashes = true` to verify all ground corridors and golden glints remain legible.
7. **Phase IV (~20% HP)**: Verify 45s countdown starts, Allied Gunline deploys on left/right flanks at 2s and fires tracers. Build charge via deflections/banners and trigger Full Broadside (auto at 100% or `/tf 14 2 0` at >=50%) -> confirm countdown pushes back +8s and armor shatters.
8. Defeat boss -> verify 3.5s collapse, `Conquest.Win(8)`, `BrassAnvilHeart` granted (equip to test 100-Heat cross-cleave & retaliation shockwave), sky restores, housing untouched.
9. Re-run `/tf 14 0 0`, then immediately repeat `/tf 14 0 0` during intro to verify veteran intro skip; also test stepping away >1760px for 7s to confirm clean fail-safe withdrawal and zero leaked NPCs/projectiles.
10. Multiplayer check: have a second player join mid-Phase III/IV to verify `NetSend`/`NetReceive` full phase & timer synchronization.

## Design Decisions & Limits

- **Zero SpriteBatch Begin/End**: All runtime pixel rendering runs strictly inside `CustomSky.Draw`, `ModNPC.PreDraw`, `ModProjectile.PreDraw`, `PlayerDrawLayer.Draw`, and `ModifyInterfaceLayers` with zero `Begin`/`End` calls on engine batches.
- **Zero Tile Mutation**: Battlefield fissures, Refuge Wards, and Allied Gunline embankments are 100% virtual overlays so player housing and world terrain are never damaged.
- **Scoped Cleanup**: Teardown removes only `BrassAvatar` and the 5 Brass encounter projectile types; unrelated world/player projectiles are untouched.
- **Dogpile DPS & Phase Integrity**: Single-hit clamping at `72% / 45% / 20%` plus an adaptive rolling-DPS soft-cap (lifted during Clash Stagger & Gunline Broadsides) ensures all 4 phases stay playable and readable even with endgame multiplayer DPS.
- **Asset Safety**: Uses only existing author-owned backing textures (`Common/Graphics/Brass`, `Content/Items/Materials/RageCog`, `Content/Buffs/IronHalo`, `Content/Projectiles/WarpFlameProjectile`, `Terraria/Images/MagicPixel`) and existing mod sound effects.
