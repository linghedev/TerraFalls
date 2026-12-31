# Module Regalia (`Warhammer40kMod.Common.Ascension`)

Implements all **34 faction wearable armor sets** (`34 × 3 = 102` `ModItem`s: `SealHelm00..33`, `SealBody00..33`, `SealLegs00..33`) with no crafting recipes (parent grants on rank 2→3 and handles refit access).

## Assigned Files Written
- `Warhammer40kMod/Common/Ascension/Regalia/RegaliaSpecs.cs` — `RegaliaSpec`, silhouette/trait enums, 34-faction `RegaliaCatalog` table, and parent integration lookup APIs.
- `Warhammer40kMod/Common/Ascension/Regalia/RegaliaArmorBase.cs` — `RegaliaSlots` (reuses `AstartesHelmet` / `AstartesBreastplate` / `AstartesGreaves` equip slots), `RegaliaArmorItem`, `RegaliaHelmBase`, `RegaliaBodyBase`, `RegaliaLegsBase`.
- `Warhammer40kMod/Common/Ascension/Regalia/RegaliaItems.cs` — `RegaliaSystem` registry + all 102 concrete `SealHelm00..33`, `SealBody00..33`, `SealLegs00..33` classes.
- `Warhammer40kMod/Common/Ascension/Regalia/RegaliaPlayer.cs` — `RegaliaPlayer` (`ModPlayer`) handling coherent wing/rocket/mobility suit boosts, conditional doctrine passives, hit/kill/hurt/dodge procs, and rate-limited motif dust.
- `Warhammer40kMod/Common/Ascension/Regalia/RegaliaDraw.cs` — zero-allocation 2px pixel-grid cell transform, 20-frame leg pose table matched to `AstartesGreaves_Legs.png`, walk-bob, sway, lighting & emissive helpers.
- `Warhammer40kMod/Common/Ascension/Regalia/RegaliaLayers.cs` — 5 client `PlayerDrawLayer`s (`RegaliaBackLayer`, `RegaliaLegsLayer`, `RegaliaBodyLayer`, `RegaliaShoulderLayer`, `RegaliaHeadLayer`) supporting vanity slots, dyes (`cHead`/`cBody`/`cLegs`), flip/gravity, rotations, 20-frame animation, and `PowerArmor` donning beats.
- `Warhammer40kMod/Common/Ascension/Regalia/RegaliaIconArt.cs` — custom 2x2 coarse-pixel inventory and world-drop icons for all 102 pieces.
- `production/Ascension/Regalia.json` — flat bilingual localization (`241` keys: 102 `DisplayName`, 102 `Tooltip`, 34 `SetBonus`, 3 `Ascension.Regalia.*`).

## Parent Integration & Wiring Checklist (Do Not Skip)
Module Regalia did **not** edit existing core files. Wire these 4 touchpoints during parent integration:

1. **`Conquest.Armor(int f, int slot)` / `Conquest.Suit(Player p)` / `Conquest.Suited(Player p)`**
   - `Conquest.Armor(f, slot)` → `RegaliaCatalog.GetArmorItemType(f, slot)` (`slot`: `0`=helm, `1`=body, `2`=legs).
   - `Conquest.Suit(p)` → `RegaliaCatalog.GetEquippedSetFaction(p)` (returns `0..33` or `-1`; works even before `UpdateArmorSets`).
   - `Conquest.Suited(p)` → `p.GetModPlayer<PowerArmor>().WearingPowerArmor || RegaliaCatalog.GetEquippedSetFaction(p) >= 0`.

2. **`Warhammer40kMod/Common/Players/PowerArmor.cs`**
   - Note: `RegaliaHelmBase.UpdateArmorSet` already sets `armor.Suit = spec.HeavySuit ? PowerSuit.Terminator : PowerSuit.Astartes`, and `UpdateEquip` sets `EquippedHeadSuit`/`EquippedBodySuit`/`EquippedLegsSuit`, so Thruster Dash, Dive-Slam, Jump Jets, Iron Halo, Counterplay, and Oaths already activate during normal updates.
   - To prevent re-playing the donning animation on world join/respawn and ensure single-piece latch audio counts Regalia pieces, update two private helpers in `PowerArmor.cs`:
     - `DetectCurrentSetFromArmorSlots()`:
       ```csharp
       int seal = Common.Ascension.RegaliaCatalog.GetEquippedSetFaction(Player);
       if (seal >= 0)
           return Common.Ascension.RegaliaCatalog.IsHeavySuit(seal) ? PowerSuit.Terminator : PowerSuit.Astartes;
       ```
     - `CountPowerArmorPieces()`: add `+ Common.Ascension.RegaliaCatalog.CountEquippedPieces(Player)`.

3. **`Warhammer40kMod/Common/Doctrines/DoctrineTargetFilter.cs`**
   - `DetectEquippedSuit(Player player)` already checks `armor.Suit != PowerSuit.None` first. For the pre-`UpdateArmorSets` fallback (e.g., `ProcessTriggers` tick 0), add:
     ```csharp
     int seal = Common.Ascension.RegaliaCatalog.GetEquippedSetFaction(player);
     if (seal >= 0)
         return Common.Ascension.RegaliaCatalog.IsHeavySuit(seal) ? PowerSuit.Terminator : PowerSuit.Astartes;
     ```

4. **`Warhammer40kMod/Common/Graphics/SuitLayer.cs` (Optional Polish)**
   - `RegaliaHeadLayer` is positioned `BeforeParent(PlayerDrawLayers.FaceAcc)` (strictly after `SuitVisorLayer`), so custom faction helmets and visors already cover `SuitVisorLayer` cleanly without red-visor bleed-through.
   - Optionally, in `SuitVisorLayer.GetDefaultVisibility`, return `false` when `Common.Ascension.RegaliaCatalog.GetVisiblePieceFaction(p, 0) >= 0` to save 2 draw calls per frame.

## 34-Faction Suit Matrix Summary
- **Terminator-tier Heavy Regalia (`PowerSuit.Terminator` + Iron Halo, 11 sets):** `03` Imperial Fists, `05` Iron Hands, `07` Salamanders, `10` Iron Warriors, `13` Death Guard, `15` Sons of Horus, `19` Grey Knights, `21` Black Legion, `25` Custodes, `28` Titan Legion, `31` Necron Tomb.
- **Astartes-tier Agile/Specialist Regalia (`PowerSuit.Astartes` + Jump Jets, 23 sets):** `00` Dark Angels, `01` White Scars, `02` Space Wolves, `04` Blood Angels, `06` Ultramarines, `08` Raven Guard, `09` Emperor's Children, `11` Night Lords, `12` World Eaters, `14` Thousand Sons, `16` Word Bearers, `17` Alpha Legion, `18` Black Templars, `20` Deathwatch, `22` Blood Ravens, `23` Carcharodons, `24` Imperial Guard, `26` Sisters of Battle, `27` Mechanicus, `29` Chaos Undivided, `30` Tyranid Hive, `32` Ork Waaagh, `33` Tau Empire.
- **Flight / Mobility Boosts:** Every set grants `noFallDmg`, agile/hybrid sets enable `JumpJets`, and `RegaliaPlayer.PostUpdateEquips` extends equipped `wingTimeMax` (+20 to +100 ticks, peaking on Tau `33`, Blood Angels `04`, Raven Guard `08`, White Scars `01`, Custodes `25`, Night Lords `11`, Sisters `26`, Hive `30`) plus `rocketTimeMax` and run acceleration.

## Gameplay Test Route
1. Merge `production/Ascension/Regalia.json` into Hjson and wire the 3 core hooks above; build & launch.
2. Obtain sample sets across archetypes (e.g., `00` Dark Angels, `04` Blood Angels, `08` Raven Guard, `14` Thousand Sons, `25` Custodes, `28` Titan Legion, `30` Tyranid Hive, `31` Necron Tomb, `32` Ork Scrap, `33` Tau Battlesuit).
3. **Icons & World Drops:** Inspect inventory grid and drop pieces on ground—verify each faction has distinct helm/body/legs pixel icons with zero blue Astartes fallback.
4. **Equip, Animation & Flip:** Equip full sets; walk, jump, swing melee, fire ranged, flip left/right, and use Gravitation Potion (`gravDir = -1`). Verify legs track all 20 frames, capes/plumes sway, shoulder pauldrons stay aligned, and `PowerArmor` donning/dash/dive/JumpJets/Iron Halo trigger cleanly.
5. **Vanity & Dyes:** Place a different faction set in vanity slots (`armor[10..12]`), mix pieces, put `FamiliarWig` or vanilla armor in vanity, and equip dyes (`Shadow Dye`, `Negative Dye`, `Reflective Gold Dye`) in `dye[0..2]`. Confirm vanity overrides visuals without altering equipped stats, non-Regalia vanity hides Regalia layers cleanly, and dyes shade all 5 layers.
6. **Set Bonuses & Flight:** Equip wings alongside `33` Tau or `04` Blood Angels and confirm extended flight time; test faction procs (`00` plasma cooling, `07`/`26` Hellfire, `13`/`30` Venom, `17` Mirage dodge, `26` Faith Aegis heal, `31` <50% HP Living Metal regen, `32` Waaagh frenzy on hurt).

## Decisions & Limits
- Reuses `AstartesHelmet` / `AstartesBreastplate` / `AstartesGreaves` backing equip slots via `EquipLoader.GetEquipSlot` in `SetStaticDefaults`/`SetDefaults` (no `[AutoloadEquip]`, zero duplicate equip textures or missing PNGs).
- Minimap head-only renders (`headOnlyRender`) skip custom unscaled overlays (matching existing `SuitLayer`/`CounterplayDrawLayer` convention) so the minimap never shows unscaled pixels.
- No recipes are registered anywhere in Regalia; acquisition and refit remain strictly under parent progression control.
- All combat procs validate targets with `DoctrineTargetFilter.CanAffectNpc` and use internal cooldowns to prevent statue/critter healing or proc exploits.
