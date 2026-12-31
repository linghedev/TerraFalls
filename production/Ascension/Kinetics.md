# Module Kinetics — Articulated Enemy & Commander Visual Upgrade

## Scope & Ownership
- **Namespace:** `Warhammer40kMod.Common.Ascension`
- **Files:**
  - `Warhammer40kMod/Common/Ascension/Kinetics/KineticsCatalog.cs`
  - `Warhammer40kMod/Common/Ascension/Kinetics/KineticsDraw.cs`
  - `Warhammer40kMod/Common/Ascension/Kinetics/KineticsWorldFx.cs`
  - `Warhammer40kMod/Common/Ascension/Kinetics/KineticsParts.cs`
  - `Warhammer40kMod/Common/Ascension/Kinetics/KineticsGlobalNpc.cs`
  - `production/Ascension/Kinetics.json`
- **Channel:** None (purely client-side visual `GlobalNPC` + client-only `ModSystem`; no server commands or progression gates).

## Species & Unit Coverage (17 Regular Enemies + 6 Commanders)

| Family | Units | Pose-Aligned Pixel Parts | Anticipation / Impact / Armor Break / Death |
|---|---|---|---|
| **Heretic Marines (5)** | `ChaosSpaceMarine`, `Berserker`, `PlagueMarine`, `RubricMarine`, `NoiseMarine` | Segmented pauldrons, spiked/gilded trims, backpacks, blight tanks, acoustic speakers, bolter/chain-axe/nozzle/inferno/sonic barrels | Bolter stance glint + ejected brass shell casings; revving chain-axe hoist; swelling blight nozzle; orbiting warp runes & blink sand bars; vibrating sonic muzzle; boot tread puffs; notched armor-break pauldrons + bouncing ceramite plates; armored fall & vent burnout death |
| **Chaos Daemons (6)** | `KhorneBloodletter`, `NurglePlaguebearer`, `SlaaneshDaemonette`, `TzeentchPinkHorror`, `TzeentchBlueHorror`, `Nurgling` | Dorsal spines, obsidian hellblade, trailing plague tendrils & pustules, silken sprint whips & snapping pincers, warp tendrils & palm flames | Heated blade & lunge smear; swelling pustules; twin pincer snap; palm flame charge pips & Pink Horror pre-split seam; warp-fire / pustule-deflate / twin prism-split deaths |
| **Bio-Hive Xenos (3)** | `TyranidHormagaunt`, `Termagant`, `TyranidWarrior` | Whipping counter-balance tails, stepped dorsal chitin plates, scything talons, bio-borer sac, dorsal bio-chimneys, dual bone-scythes | Talon cock-back & airborne slash smear; swelling bio-borer & Synapse crest glow; Warrior dual-scythe X-raise; chitin plate shear + amber ichor chips; inward chitin buckle & shrinking ichor pool death |
| **Necron Constructs (3)** | `NecronWarrior`, `Scarab`, `FlayedOne` | Articulated spine vertebrae, shoulder blades, Gauss Flayer conduit rod, skittering Scarab legs & mandibles, draped Flayed tatters & splayed razor claws | Sequential gauss rod charge; Scarab mandible snap; Flayed One uncloak claw splay (respecting `npc.alpha`); full emerald wireframe reanimation lattice on heal; horizontal scan-bar tomb phase-out death |
| **6 Commanders** | `Bloodthirster`, `GreatUncleanOne`, `LordOfChange`, `KeeperOfSecrets`, `NecronOverlord`, `HiveTyrant` | Articulated wings/pinions, swinging plague censer, gilded staff, silk-whips, metallic tesserae cloak, warscythe, dorsal bio-chimneys & tail, segmented officer pauldrons | Per-move weapon windups, 3-stage armor-break plates & cracks, Phase 1 (`<=58%`) and Phase 2 (`<=23%`) silhouette evolutions (elongated burning horns & furnace ribs; dorsal spore-chimneys & split ribs; 6-pinion astral halo; mirror-fin mantle; hovering pauldrons & dynasty crown; venom spires & apex horn-crest), plus Overlord Orb-revive reanimation pulse |

## Compatibility, Art Grid & Performance Decisions
- **Purely visual:** Never modifies `NPC.position`, `NPC.velocity`, `NPC.width`, `NPC.height`, `NPC.scale`, `NPC.ai[]`, `NPC.frame`, damage, hitboxes, spawns, or chapter rules.
- **No `SpriteBatch.Begin`/`End`:** `KineticsGlobalNpc` draws in `PreDraw`/`PostDraw` (always returning `true`), and `KineticsWorldFx` hooks `On_Main.DrawNPCs` to draw corpses/tread puffs behind live NPCs and impact sparks/airborne plates in front of them using the active world batch.
- **Art grid & lighting:** All primitives snap to 2 screen pixels per logical pixel at 1x, use dark ink silhouettes + 3-value clusters multiplied by Terraria world lighting (`drawColor` / `Lighting.GetColor`), and restrict emission to a single hot accent scaled by `BattleEffects.Flash`.
- **Low effects (`BattleEffects.Reduced`):** Preserves all structural silhouette parts and anticipation tells while halving debris/shard counts, disabling tread puffs & soft sheaths, and shortening lingering corpses.
- **Respecting Boss Theatrics:** Scales cleanly with `npc.scale` (including Chapter C `HiveTyrant` at `1.5x`), detects `ChapterWorld` `Breach` staggers for visual droop, avoids arena-wide rings/sky overlays, and switches commander death collapses to a compact 26-tick armor-shed burst whenever `Conquest.NewBattle` or a Chapter battle owns the boss so `Scourge`/`Epitaph`/Chapter victory cutscenes stay unobstructed.
- **Multiplayer & Dedicated Server:** `KineticsWorldFx` is `[Autoload(Side = ModSide.Client)]`, `KineticsGlobalNpc` exits immediately on `Main.dedServ`, and all hit/armor-break/death triggers run through `HitEffect` + synced `ai[]`/`life`/`frame` state with zero extra network packets.
- **Bounded Pools:** Fixed-size struct ring buffers (`72` shards, `40` pulses, `28` corpses) with `1650px` camera culling and automatic reset on `ClearWorld` / `OnWorldUnload`.

## Gameplay Test Route
1. **Regular Enemies (all 4 species):** Spawn or engage `ChaosSpaceMarine` (watch bolter stance raise + ejected brass shells + tread puffs), `Berserker`/`PlagueMarine`/`RubricMarine`/`NoiseMarine` (watch distinct weapon anticipation, armor-break pauldron plates at 65%/30% HP, and armored collapse death), `KhorneBloodletter`/`SlaaneshDaemonette`/`TzeentchPinkHorror`/`NurglePlaguebearer`/`Nurgling` (watch leap smears, tendrils, Pink Horror split-burst death), `TyranidHormagaunt`/`Termagant`/`TyranidWarrior` (watch talons, tails, Synapse crest, chitin buckle death), and `NecronWarrior`/`Scarab`/`FlayedOne` (watch emerald gauss charge, <30% reanimation wireframe lattice, and scan-bar phase-out death).
2. **Commanders & Phase Silhouette Evolution:** Fight each of the 6 commanders past `76%` (first armor crack), `58%` (Phase 1 silhouette evolution), and `23%` (Phase 2 apex silhouette), plus verify `NecronOverlord` Orb revival triggers reanimation bars instead of a premature death collapse.
3. **Boss Theatrics & Low-Effects Verification:** Test `LordOfChange` (Chapter A) and `HiveTyrant` (Chapter C at `1.5x` scale) plus `Scourge` / `Epitaph` arenas to confirm zero visual clashes during Breach/Victory cutscenes. Toggle `BattleOptions.ReduceFlashes = true` and verify anticipation tells and silhouettes remain crisp with reduced debris and flash intensity.
