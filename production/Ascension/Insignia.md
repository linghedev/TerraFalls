# Module Insignia (`SealWeapon00`..`SealWeapon33`)

34 faction trial signature reward weapons aligned to the 24 legions in `Common/Doctrines/LegionData.cs` (`00..23`) and the 10 non-legion factions (`24..33`). Parent grants and refits these items on faction rank `2 -> 3`; no crafting recipes, quest logic, or custom `Expedition` channel are added here.

## Ownership & Files
- Code (`namespace Warhammer40kMod.Common.Ascension`):
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaCatalog.cs` — 34 weapon specs, balance tiers, palettes, sounds
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaState.cs` — transient `InsigniaPlayer`, `InsigniaGlobalNpc` synergy marks, 3 `ModBuff`s, bounded targeting helper
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaArt.cs` — 34 bespoke 2x2 coarse-pixel two-pass outlined silhouettes & world VFX
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaDrawLayer.cs` — held weapon rendering + local tactical micro-pips
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaWeaponBase.cs` — shared `ModItem` base class (no recipes)
  - `Warhammer40kMod/Common/Ascension/Insignia/SealWeapons.cs` — concrete `SealWeapon00`..`SealWeapon33` classes
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaActions.cs` — 34 primary (LMB) + 34 alt (RMB) action handlers
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaBladeProj.cs` — melee swings, thrusts, whips, cyclones, shark-jaws, dives
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaBoltProj.cs` — ballistic, plasma, ordnance, sonic, magic, special-issue rounds
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaBeamProj.cs` — hitscan & telegraphed lances, arc-chains, volcano/rail/gauss beams
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaFieldProj.cs` — turrets, barriers, clouds, banners, flares, pylons, obelisks, tears
  - `Warhammer40kMod/Common/Ascension/Insignia/InsigniaWingProj.cs` — frost-wolves, phantom khopeshes, ripper spores, disc drones
- Localization: `production/Ascension/Insignia.json` (flat bilingual `zh`/`en` covering all 34 items, 5 projectiles, 3 buffs, and dynamic UI labels)

## Channel / Integration Notes
- No custom `Expedition` channel required; parent grants `SealWeapon00..33` via `Conquest.Weapon(0..33)` and handles refit access.
- All `ModItem`, `ModProjectile`, and `ModBuff` classes override `Texture` to verified local assets (`Content/Items/Weapons/*`, `Content/Projectiles/BoltProjectile`, `Assets/Field/*`, `Content/Buffs/*`, or `Terraria/Images/MagicPixel`) to guarantee zero autoload misses.

## Gameplay Test Route
1. Grant/refit sample weapons across each archetype (`SealWeapon00` plasma, `01` rush glaive, `02` frost wolves, `03` bastion shield, `05` servo turrets, `06` tactical bolter, `10` braced mortar, `13` miasma censer, `14` hovering khopeshes, `17` holo-decoys, `18` crusade banner, `20` 4-mode Deathwatch bolter, `24` artillery flare, `25` guardian spear, `26` miracle flamer, `27` galvanic pylon, `28` volcano lance, `30` synapse whip+spores, `31` gauss obelisk, `32` ork rokkit choppa, `33` synced drone rail-beam).
2. Inspect inventory, world drop, and held idle/firing poses at 1x zoom to confirm distinct 2x2 ink-outlined silhouettes and zero doubled vanilla sprites.
3. Exercise LMB + RMB synergy loops on Target Dummies and live enemies (verify ammo/mana conservation, cooldown gating, active deployable caps, no tile destruction, and `ReduceFlashes` visual readability).
4. Verify in multiplayer (client + dedicated server) that all swings, beams, turrets, drones, decoys, and impacts sync cleanly without duplicate spawns or server-side draw/texture exceptions.
