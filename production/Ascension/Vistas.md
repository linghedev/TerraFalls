# Module Vistas — Landmark Atmospherics, Pixel Architecture & Wayfinding

Client-side presentation module enhancing the five real landmarks anchored by `Conquest.Site(0..4)` and the 34 faction chambers anchored by `Conquest.Post(0..33)`. Zero world-generation edits, zero gameplay or balance changes, zero external assets, and no `Expedition` channel required.

## Owned Files
- `Warhammer40kMod/Common/Ascension/Vistas/VistasConfig.cs` — Client `ModConfig` (`VistasConfig`) and safe config helper (`VistasOptions`), coordinating with `BattleOptions.ShowBattleSky` and `BattleOptions.ReduceFlashes`.
- `Warhammer40kMod/Common/Ascension/Vistas/VistasState.cs` — 5 curated 3-value + hot-accent palettes, 2x2 pixel-snapped drawing primitives, capped particle pool (`MaxParticles = 136`, lowered to `42` in low-effects mode), and per-world runtime state.
- `Warhammer40kMod/Common/Ascension/Vistas/VistasCrests.cs` — 2x2 pixel heraldry for all 34 factions (delegating `0..23` to `DoctrineEmblems` and drawing original `10x10`-cell emblems for `24..33`), 5 architectural landmark micro-icons, and 8-way pixel direction arrows.
- `Warhammer40kMod/Common/Ascension/Vistas/VistasSky.cs` — `VistasScene` (`ModSceneEffect`, priority `BiomeMedium`, `Music => -1`) and `VistasSky` (`CustomSky` at depth `6.2f`, zero `SpriteBatch.Begin`/`End` calls).
- `Warhammer40kMod/Common/Ascension/Vistas/VistasWorldArt.cs` — World-frame landmark atmospherics (above ground and underground), animated entrance signposts near `Conquest.Site`, nearby faction crests & live rank pips near `Conquest.Post`, and capped particle rendering.
- `Warhammer40kMod/Common/Ascension/Vistas/VistasHud.cs` — Minimalist top-center Discovery Toast and compact Direction/Progress Wayfinder Pill, strictly suppressed during battles, menus, `WarAtlas.Visible`, and overlapping HUD windows.
- `Warhammer40kMod/Common/Ascension/Vistas/VistasSystem.cs` — Client `[Autoload(Side = ModSide.Client)]` `ModSystem` driving smooth spatial/temporal transitions, battle calming, localized lighting, `ModifySunLightColor`, `PostDrawTiles`, and `ModifyInterfaceLayers`.
- `production/Ascension/Vistas.json` — Flat bilingual localization table (`zh`/`en`).

## Visual Identity per Landmark
| Site | Landmark | World & Sky Atmospherics | Entrance Signpost & Post Framing |
| --- | --- | --- | --- |
| `0` | Gothic City | Slanted storm rain streaks + rising warm brazier embers; distant gothic spires & viaducts | Wrought-iron lantern post with swaying storm pennant + iron-arched sconces |
| `1` | Ornate Cathedral | Volumetric diagonal stained-glass window rays + drifting golden incense motes; vaulted rose-window nave | Gilded rose-finial reliquary standard with swinging silk banner + ray-grazed sconces |
| `2` | Factory Works | Overhead traversing gantry crane + billowing 2x2 crane steam plumes + forge sparks; sawtooth foundry skyline | Riveted stanchion with rotating 2px cogwheel & puffing steam elbow + riveted steel sconces |
| `3` | Underground Hive | Chitinous rib-arches + swaying bio-filaments + drifting magenta/chartreuse alien spores | Curved chitin rib-totem with pulsing suspended spore lantern + chitin cradle sconces |
| `4` | Underground Tomb | Beveled obsidian phase-pylons + inlaid emerald conduits + rising 5x7 geometric tomb glyphs | Hovering obsidian obelisk with orbiting emerald chevrons + obsidian corner-bracket sconces |

## HUD Collision & Battle-Calm Rules
- **Battle Calming**: When `Conquest.Busy`, `Crusade.World.Theatre != Front.None`, `ChapterEffects.InRange`, `TheatreSky.CommanderIndex >= 0`, or any active boss NPC is detected, HUD elements immediately hide, `VistasSky` yields to battle skies, and world atmospherics/particles smoothly calm to `22%` intensity.
- **Menu & Panel Coordination**: Suppressed cleanly on `Main.gameMenu`, `Main.hideUI`, `Main.playerInventory`, `Main.mapFullscreen`, `Main.ingameOptionsWindow`, `Main.inFancyUI`, `Main.drawingPlayerChat`, `WarAtlas.Visible`, `ManualSystem.Open`, `DebugPanelSystem.Open`, `DoctrineUISystem.Open`, walker piloting, and player death. Particle and animation clocks pause cleanly when `Main.gamePaused` is true.
- **Zero HUD Overlap**: Placed at top-center (`y = 14..66` on wide screens `>= 1140`, `y = 78..128` on narrow screens), leaving top-left hotbar/buffs/`DoctrineUI`/`TacticalHud`, top-right hearts/minimap, bottom-left chat/battle HUDs, bottom-center boss bars, and bottom-right `WalkerLayer`/`CounterplayHud` untouched. Automatically yields to `PlasmaHeatBar` and `ManualSystem`'s world-entry welcome tip, and the Wayfinder Pill yields whenever the Discovery Toast is visible.

## Gameplay Test Route
1. Load a world containing the five landmarks (or retrofit missing sites via War Atlas).
2. Walk or travel via `/tf site 0`..`4` to each landmark:
   - Verify smooth atmospheric fade-in/out across the outer boundary (no abrupt pop).
   - Confirm each landmark's signature effect: City rain/embers (`0`), Cathedral window rays (`1`), Works overhead crane & steam (`2`), Hive drifting spores (`3`), Tomb rising emerald glyphs (`4`).
   - Confirm the animated entrance signpost beside `Conquest.Site(s)` displays live faction seal pips and that nearby faction rooms (`Conquest.Post(f)`) display matching 2x2 pixel crests, rank pips, and close-up nameplate when standing within `200px`.
3. Confirm the minimalist Discovery Toast appears once on arrival and never spams when walking back and forth; verify the Wayfinder Pill points toward the nearest uncleared faction post inside a site and updates when advancing faction rank.
4. Trigger any battle/boss or open War Atlas (`U`), Field Manual, Inventory, Fullscreen Map, or Pause Menu: verify HUD elements hide immediately, battle skies take priority, and particles calm smoothly or pause cleanly.
5. Toggle `VistasConfig` options (`LowEffectsMode`, `ShowLandmarkSky`, `ShowWorldMarkers`, `ShowDiscoveryToast`, `CompassMode`, `AtmosphereIntensity`) and `BattleOptions` (`ShowBattleSky`, `ReduceFlashes`) in Mod Configuration and verify immediate response on both 800x600 and 1920x1080 (125% UI scale).

## Decisions & Limits
- **Pure Client Presentation**: Discovery memory (`DiscoveredMask`) is per world session rather than persisted in world save data, keeping world files untouched and avoiding extra network packets.
- **Bounded O(34) Evaluation**: Proximity, lighting, and world-marker culling only inspect `Conquest.Site(0..4)` and `Conquest.Post(0..33)` — zero tile scans per frame.
- **Underground Visibility**: Because Terraria's `CustomSky` only draws above cavern depth, underground landmarks (`3` Hive and `4` Tomb) rely primarily on world-space `PostDrawTiles` architecture, particles, and localized `Lighting.AddLight`, while also providing sky silhouettes for sky-variant retrofits.
