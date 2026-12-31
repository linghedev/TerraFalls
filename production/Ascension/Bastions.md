# Module Bastions (Channel 1)

Permanent main-world generation and safe opt-in old-world retrofit for **5 huge, enterable, playable landmarks** containing **34 individualized physical faction chambers** (`0..33`), interconnected traversal routes, and shared multi-tier battle spaces.

## Shared API & Parent Wiring

### Public Static API
Implemented in [BastionMap.cs](../../Warhammer40kMod/Common/Ascension/Bastions/BastionMap.cs) (`namespace Warhammer40kMod.Common.Ascension`):
- `public static Vector2 BastionMap.Site(int s)` — returns world feet pixels for landmark `s` (`0..4`), or `Vector2.Zero` when absent / invalid.
- `public static Vector2 BastionMap.Post(int f)` — returns world feet pixels for faction chamber `f` (`0..33`), or `Vector2.Zero` when absent / invalid.
- Additional read-only helpers: `HasSite(int s)`, `HasPost(int f)`, `IsSkyVariant(int s)`, `Bounds(int s)`, `HomeOf(int f)`, `PlacedSiteCount`, `PlacedPostCount`.

Parent routes `Conquest.Site(s)` and `Conquest.Post(f)` directly to `BastionMap.Site(s)` and `BastionMap.Post(f)`.

### Channel / Action / Value Wiring Table (`Expedition`, Channel 1)

| Channel | Action | Value | Prereqs | Effect |
| --- | --- | --- | --- | --- |
| `1` | `0` | `0..4` (site ID) | Server/SP, living active player, `!BastionMap.HasSite(value)`, `!Conquest.Busy`, 1s cooldown | Opt-in safe retrofit of an **absent** landmark in an old world (never overwrites existing sites or player builds). |

`Status(Player p, int value)`:
- `value` in `0..4`: localized per-site status (`Established`, `Established (Covered-Earth Sky Vault)`, or `Absent (safe retrofit available)`).
- Any other `value` (e.g. `-1`): summary string `Landmarks established: X/5, faction posts: Y/34`.

## Landmark Layouts & All 34 Faction Chambers

Every faction chamber provides **20–26 tiles interior floor width** (strictly exceeding the >= 6 tile minimum) and **9–14 tiles interior ceiling height** (strictly exceeding the >= 5 tile clearance minimum). Every arrival point (`Site(s)` and `Post(f)`) is post-verified and sanitized to guarantee:
- At least **7–11 contiguous solid floor tiles** centered on the arrival X coordinate.
- **6–7 tiles vertical air clearance** with zero solid tiles, zero closed doors, zero platforms at head height, and zero liquids.
- Full on-foot reachability with a fresh character (open 5–7 tile archways, vertical platform shafts spaced every 4 tiles, aligned cleanly to every story floor).

### Site 0 — Gothic City with Evacuation Streets (`168 × 64`, Sky Variant `168 × 78`)
- **Theme**: Stone slabs, gray bricks, obsidian spires, gold trim, wrought-iron street fences, streetlamps, yellow evacuation chevron road markings, and a towering central gothic clock belfry.
- **Shared Battle Space (`Site(0)` at `dx = 84, dy = 46`)**: Continuous 168-tile Evacuation Avenue with twin open West & East Gatehouses, a 52-tile-wide Central Evacuation Plaza with 2-tier combat overpasses + high skybridge, and a full-length Sub-Street Evacuation Shelter Tunnel beneath the avenue.
- **6 Faction Chambers**:
  - `1` White Scars — West 3rd-Story Wind-Spire Pavilion (ivory Dynasty wood, crimson stained glass)
  - `3` Imperial Fists — West Street-Level Fortified Bastion Bunker (yellow/black masonry, `ImperialForge`, iron grates)
  - `6` Ultramarines — West 2nd-Story Tactical Strategium (cobalt marble colonnade, gold pilasters)
  - `15` Sons of Horus — East Street-Level Speartip War Room (sea-green slab, obsidian, iron chains)
  - `24` Imperial Guard — East 2nd-Story Garrison Command Post (khaki brick & planked bunker, hazard dado)
  - `25` Golden Guardians — East 3rd-Story Auramite Palace Sanctum (gold brick, crimson marble carpet, gilded glass)

### Site 1 — Ornate Cathedral (`172 × 68`, Sky Variant `172 × 82`)
- **Theme**: Smooth marble, gold brick ribs, soaring central spire, twin bell-tower finials, flying-buttress porticos, and stained-glass rose & lancet windows.
- **Shared Battle Space (`Site(1)` at `dx = 86, dy = 50`)**: Vaulted 56×26 Grand Central Nave backed by a giant multi-colored stained-glass Rose Window, 3 tiers of gilded choir combat balconies, twin open exterior porticos, and a Lower Crypt Cloister loop.
- **7 Faction Chambers**:
  - `0` Dark Angels — West Lower Monastic Cloister (deep green slab, bone marble floor, emerald glass)
  - `4` Blood Angels — West Upper Sanguinary Chapel (crimson marble, gold floor & red lancets)
  - `9` Emperor's Children — East Upper Gilded Sonic Choir (royal purple marble, gold trim, violet glass)
  - `16` Word Bearers — East Lower Dark Scriptorium (crimson-obsidian vaults, library archive, chains)
  - `18` Black Templars — West Main Crusade Nave (stark shadow-black & white contrast, hanging chains)
  - `19` Grey Knights — Upper Central Belfry Silver Sanctum (platinum & silver brick, azure glass, bridged from both stairwells)
  - `26` Sisters of Battle — East Main Sanctuary of the Sacred Flame (ivory marble, crimson floor, non-damaging `LivingFire` ceiling hearth)

### Site 2 — Industrial Factory / Works (`174 × 66`, Sky Variant `174 × 80`)
- **Theme**: Tin & copper plating, iron brick, animated `Cog` tracks, twin towering smokestacks, sawtooth factory roofline, overhead crane chains, safe `LivingFire` furnace alcoves, and working `ImperialForge` stations.
- **Shared Battle Space (`Site(2)` at `dx = 87, dy = 48`)**: 58×22 Central Assembly Line & Gantry Hall with geared sub-floor track, 3 suspended gantry stations, multi-tier steel catwalks, West & East Loading Dock portals, and a Lower Maintenance Conduit Tunnel.
- **7 Faction Chambers**:
  - `5` Iron Hands — West Lower Bionic Forge Bay (steel tin-plating, cog walls, `ImperialForge`, chains)
  - `7` Salamanders — West Main Nocturne Foundry (deep-green obsidian & safe `LivingFire` hearth, `ImperialForge`)
  - `10` Iron Warriors — West Upper Siege Ordnance Workshop (gunmetal iron, yellow/black hazard stripes, `ImperialForge`)
  - `21` Black Legion — East Lower Despoiler Warforge (obsidian & gold trim, violet glass, `ImperialForge`)
  - `27` Mechanists — East Main Cogitator & Augmetic Shrine (crimson copper plating & pipes, cog arches, `ImperialForge`)
  - `28` Titans — Upper Central Titan Gantry Bay (`28 × 15` cathedral-scale mechanical berth with upper scaffolding catwalks and `ImperialForge`)
  - `32` Orc Scrap — East Upper Scrapyard Mekshop (cobbled copper, Boreal wood, red/orange patchwork scrap walls, `ImperialForge`)

### Site 3 — Organic Underground Hive (`168 × 64`, Sky Variant `180 × 78`)
- **Theme**: Biome-safe organic carapace (`FleshBlock` painted deep plum/crimson + `BoneBlock` exoskeleton ribs — never spreads Crimson/Corruption and never spawns Dungeon/Hive enemies), domed rib-vault ceilings, bioluminescent ceiling nodules (`LivingCursedFire`), and curved bio-artery tunnels.
- **Shared Battle Space (`Site(3)` at `dx = 84, dy = 46`)**: 56×21 Rib-Vaulted Central Gestation Cavern with bone-ribbed arches, 2-tier organic tendril combat ledges, West & East Burrow Entrances, and a Lower Bio-Artery flanking tunnel.
- **7 Faction Chambers**:
  - `2` Space Wolves — West Upper Fenrisian Hunter Lodge (ice brick, Boreal wood, hearth glow)
  - `12` World Eaters — West Lower Blood Fighting Pit (crimson flesh & obsidian, brass trim, chains)
  - `13` Death Guard — West Mid Blight Trench (olive mudstone & green bone ribs, toxic green lanterns)
  - `20` Deathwatch — Upper Central Quarantine Watch-Station (bolted black-steel bunker embedded in the hive ceiling, `ImperialForge`)
  - `23` Carcharodons — East Upper Void-Hunter Grotto (pale shark-grey stone, jagged bone teeth ceiling ribs)
  - `29` Chaos — East Lower Warp-Scarred Rift Shrine (obsidian, amethyst gemspark conduits, chains)
  - `30` Hive — East Mid Prime Brood Chamber (deep-plum living chitin & calcified bone rib arches)

### Site 4 — Spatial Underground Tomb (`170 × 66`, Sky Variant `182 × 80`)
- **Theme**: Razor-sharp stepped monolith geometry in black `GraniteBlock`, `ObsidianBrick`, `MartianConduitPlating`, and self-lit `EmeraldGemspark` / `SapphireGemspark` circuit bands.
- **Shared Battle Space (`Site(4)` at `dx = 85, dy = 48`)**: 58×22 Central Spatial Nexus framed by a towering background Emerald-and-Obsidian Obelisk (background walls only — zero collision), symmetric floating phase-platforms, West & East Tomb Portals, luminous vertical phase-shafts, and a Lower Crypt Axis.
- **7 Faction Chambers**:
  - `8` Raven Guard — West Upper Shadow Recon Vault (matte-black granite, obsidian & subtle silver trim)
  - `11` Night Lords — West Lower Midnight Terror Alcove (midnight-blue granite, ruby gemspark lightning conduits, chains)
  - `14` Thousand Sons — West Mid Arcane Librarium (lapis conduit plating, gold floor, bookshelves, sapphire strips)
  - `17` Alpha Legion — Upper Central Hydra Cipher Chamber (symmetric teal-silver mirrored alcove at the tomb apex)
  - `22` Blood Ravens — East Upper Reliquary Archive (crimson stone, parchment marble floor, gold trim, bookshelves)
  - `31` Tomb — East Mid Dynastic Stasis Crypt (pure black obsidian/granite with emerald gemspark floor & wall conduits)
  - `33` Azure — East Lower Tactical Drone Bay (crisp white & deep-sky-blue modular plating, sapphire light bars)

## World Generation, Retrofit Safety & Multiplayer Sync

### WorldGen (`ModifyWorldGenTasks`)
- Runs once right before `"Final Cleanup"` (deterministic with `WorldGen.genRand`) and registers each landmark via `GenVars.structures.AddProtectedStructure(bounds, 8)`.
- Surface sites (`0, 1, 2`) anchor naturally to surface terrain across distributed sectors away from Spawn, Oceans, Dungeon, Jungle Temple, Shimmer, Floating Islands, and Living Trees, with foundation pillars and carved exterior approaches.
- Underground sites (`3, 4`) strongly prefer **genuinely below** in the Underground/Cavern layer (`rockLayer + 28 .. maxTilesY - 225`), avoiding Dungeon, Temple, Shimmer, chests, and lava pockets.
- Bounded attempts scale cleanly across Small (`4200×1200`), Medium (`6400×1800`), and Large (`8400×2400`) worlds, falling back to a covered-earth sky-vault only if terrain is completely saturated.

### Old-World Opt-In Retrofit Safety (`Action 0`)
- **Zero recurring generation on load**: `LoadWorldData` strictly restores saved coordinates and never edits tiles.
- **Absent sites only**: refuses to place or overwrite any site already registered in `BastionMap`.
- **Hard zero-damage validation** over the full bounding box plus a 6-tile safety margin:
  - Rejects world borders, ocean margins (`300` tiles), Underworld margin (`225` tiles), sky ceiling (`y < 54`), world spawn protection zone & spawn sky column, and existing Bastions (`+24` tiles).
  - Rejects any box containing players, active NPCs, chests (`Main.chest` + `Main.tileContainer`), ANY liquid (`LiquidAmount > 0`), ANY wire or actuator, ANY modded tile/wall (`>= TileID.Count` / `>= WallID.Count`), ANY player-placed house wall (`Main.wallHouse`), ANY Dungeon/Temple/Hive/Shimmer/progression tile, or ANY painted tile.
  - Underground sites (`3, 4`) first seek a 100% pristine untouched natural underground rock pocket; if unavailable, they deploy as a **covered-earth subterranean sky vault** (sculpted earth/rock cavern shell enclosing the entire landmark with open side portals) in verified 100% empty sky space.
  - Surface sites (`0, 1, 2`) deploy in verified 100% empty sky space atop a sculpted **covered-earth floating island keel**, guaranteeing zero interference with existing player bases, arenas, railways, or lakes.

### Persistence & Multiplayer Sync
- `SaveWorldData` / `LoadWorldData`: stores site/sky bitmasks, `Site(0..4)` feet, `Post(0..33)` feet, and tile bounds as compact primitive arrays.
- `NetSend` / `NetReceive`: automatically syncs full `BastionMap` state to joining/rejoining clients.
- `Conquest.Packet(Channel)` + `Read`: immediately pushes updated `BastionMap` coordinates to connected clients upon retrofit.
- **Changed-tiles-only sync**: `BastionCanvas` tracks exact dirty `16×16` tile chunks clamped to modified bounds. On dedicated/MP servers, the 4 arrival-pad chunks sync immediately and remaining dirty chunks drain smoothly at 6 chunks/tick in `PostUpdateWorld()` via `NetMessage.SendTileSquare(-1, x, y, w, h)` (never exceeding packet limits and never syncing untouched tiles).

## Assumptions & Limits
- Parent integrates `Expedition`, `Conquest.Busy`, `Conquest.Packet(int)`, and routes `Conquest.Site` / `Conquest.Post` to `BastionMap.Site` / `BastionMap.Post`.
- Parent handles player teleportation/travel; other modules populate NPCs, loot, quests, trials, and events at `BastionMap.Site(s)` and `BastionMap.Post(f)` feet coordinates.
- No loot chests, traps, spreading biome blocks, or unsafe Dungeon/Lihzahrd walls are placed by Bastions.
- In extreme old worlds where every sky sector is completely filled with player builds and every underground sector contains liquids/tunnels/wires, retrofit cleanly refuses placement and reports `Ascension.Bastions.NoSafeSpace` rather than damaging player work.

## Concise Gameplay Test Route
1. **New World (Small & Large)**: Generate a fresh world; verify `BastionMap.PlacedSiteCount == 5` and `BastionMap.PlacedPostCount == 34`, with Sites `0..2` grounded on the surface and Sites `3..4` genuinely deep underground.
2. **Arrival & Traversal Check**: Travel to each `Site(0..4)` and `Post(0..33)` via parent Atlas/travel; verify zero solid collision on arrival, solid floor >= 6 tiles wide, clearance >= 5 tiles, and walk/climb on foot (without wings/hook) from every `Site(s)` arrival plaza to every faction chamber in that landmark.
3. **Old World Opt-In Retrofit**: Load a pre-existing world with player buildings, chests, wires, and ponds; confirm `BastionMap.PlacedSiteCount == 0` on load (no automatic generation). Run `/tf 1 0 0` through `/tf 1 0 4`; confirm each absent site places safely (sky-vault covered-earth for surface / pristine cavern or covered-earth sky-vault for underground) with zero damage to existing builds, and running `/tf 1 0 0` a second time cleanly refuses overwrite.
4. **Save/Reload & Multiplayer**: Save, reload, and join with a second client; confirm all `Site(s)` and `Post(f)` positions persist identically, retrofitting an absent site in multiplayer syncs both `BastionMap` and all newly placed tiles cleanly to clients without packet overflow.
