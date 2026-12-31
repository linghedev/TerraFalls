# Module Edge — Melee Arsenal (`SealWeapon34`..`SealWeapon45`)

No `Conquest` channel required; all 12 melee weapons are self-contained craftable items spanning early Pre-Hardmode through Endgame with distinct 2x2 coarse-pixel silhouettes, custom telegraphed swing/impact animations, and 2+ deliberate player actions each.

## Files Owned
- `Warhammer40kMod/Common/Ascension/Edge/EdgeCore.cs` — Enums, `EdgeWeaponBase`, shared helpers, debuffs (`EdgeExposedBuff`, `EdgeSunderBuff`, `EdgeDoomBuff`), `EdgeGlobalNPC`
- `Warhammer40kMod/Common/Ascension/Edge/EdgePlayer.cs` — Transient per-player combo/guard/parry/counter/mobility state + `EdgeDrawLayer`
- `Warhammer40kMod/Common/Ascension/Edge/EdgeArt.cs` — 12 handcrafted 2x2 pixel-snapped weapon silhouettes + 12 bespoke multi-frame hit/impact renderers
- `Warhammer40kMod/Common/Ascension/Edge/EdgeMeleeProjs.cs` — `EdgeSwingProj`, `EdgeChargeProj`, `EdgeGuardProj`, `EdgePlungeProj`, `EdgeFlailProj`
- `Warhammer40kMod/Common/Ascension/Edge/EdgeTechProjs.cs` — `EdgeThrownDirkProj`, `EdgeHookProj`, `EdgeGaleBladeProj`, `EdgePhaseRingProj`, `EdgeTempestBoltProj`, `EdgeVoidRiftProj`, `EdgeImpactProj`
- `Warhammer40kMod/Common/Ascension/Edge/EdgeWeaponsEarly.cs` — `SealWeapon34`..`SealWeapon37`
- `Warhammer40kMod/Common/Ascension/Edge/EdgeWeaponsMid.cs` — `SealWeapon38`..`SealWeapon41`
- `Warhammer40kMod/Common/Ascension/Edge/EdgeWeaponsLate.cs` — `SealWeapon42`..`SealWeapon45`
- `production/Ascension/Edge.json` — Flat bilingual (`zh`/`en`) localization

## Progression & Mechanics Table

| Class | Name (EN / ZH) | Tier & Station | Recipe | Actions & Signature Loop |
| --- | --- | --- | --- | --- |
| `SealWeapon34` | Vanguard Trench Dirk / 先锋战壕短刃 | Early Pre-Boss (Anvil) | 10 Iron/Lead Bar, 6 Wood, 2 Chain | LMB 3-hit stitch combo; RMB feint backstep + Exposed-marking dirk; beat-3 lunge executes Exposed foes for 1.6x guaranteed crit |
| `SealWeapon35` | Bastion Breacher Maul / 堡垒破门重槌 | Early Pre-HM (Anvil) | 10 Iron/Lead Bar, 8 Evil Bar, 12 Stone | Hold LMB charge overhead smash; Hold RMB front brace (55% DR) & release Breacher Ram; blocking primes instant full-power smash |
| `SealWeapon36` | Duelist Sabre-Buckler / 决斗军刀圆盾 | Post-EoC (Imperial Forge) | 8 CeramiteBar, 6 Iron/Lead Bar, 4 FallenStar | LMB 3-beat fencing combo; RMB 16t Buckler Parry (negates attacks + shatters small shots) -> Riposte Ready guaranteed-crit counter lunge |
| `SealWeapon37` | Trench Pike-Halberd / 战壕长柄戟 | Post-Evil (Imperial Forge) | 10 CeramiteBar, 8 Evil Bar, 6 Evil Material | LMB cleave/thrust with outer 38% tip sweetspot (+45% dmg, builds Momentum 0..3); Ground RMB Pole-Vault; Air RMB Diagonal Plunge consuming Momentum |
| `SealWeapon38` | Serrated Hook-Cleaver / 锯齿钩刃砍刀 | Late Pre-HM (Imperial Forge) | 10 CeramiteBar, 10 HellstoneBar (or 8 TyranidChitin), 6 Chain | LMB chop/tear applying Chainsword Rend; RMB Chain-Hook pulls light foes or zips player to heavy/boss foes -> primes Butcher's Execution Cleave |
| `SealWeapon39` | Valkyrie Wing-Glaives / 女武神双翼刃 | Early HM (Imperial Forge) | 10 CeramiteBar, 10 SoulofFlight, 6 Feather | LMB twin arcs (airborne 360° whirl +18% dmg & up to 3 hit-hovers/jump); Ground RMB Rising Gale Uppercut; Air RMB Twin Scissor Wind-Blades |
| `SealWeapon40` | Aegis Tower-Lance / 神盾塔枪 | Early-Mid HM (Imperial Forge) | 12 CeramiteBar, 6 NecrodermisShard, 10 SoulofLight | LMB momentum-scaled jousting thrusts; Hold RMB Tower-Bulwark (65% DR, no KB, deflects shots) -> LMB while guarding fires Counter-Charge (supercharged on absorb) |
| `SealWeapon41` | Phase-Scythe Reaver / 相位收割巨镰 | Mid HM (Imperial Forge) | 12 NecrodermisShard, 8 WarpEssence, 10 SoulofNight | LMB delayed-snap scythe arc leaving a 14t Delayed Phase Echo; RMB tile-safe Phase-Step Flicker leaving a hovering/returning Reaping Ring |
| `SealWeapon42` | Furnace Chain-Flail / 熔炉链锤 | Post-Mech (Imperial Forge) | 12 HallowedBar, 8 CeramiteBar, 10 Chain, 2 RageCog | Hold LMB orbital spin building Heat -> release Meteor Whip-Slam; RMB mid-spin/flight triggers Thermic Vent slag blast & snap-return (idle RMB quick launch) |
| `SealWeapon43` | Tempest Naginata / 雷暴薙刀 | Post-Plantera (Imperial Forge) | 12 ChlorophyteBar, 8 TyranidChitin, 2 RiftSeal, 8 SoulofFlight | LMB 4-beat kata firing beat-4 forked Lightning Piercer; Hold RMB Iai Flash-Draw stance (includes Tempest Parry) -> release on ring chime or parry for 26-tile Storm Sever |
| `SealWeapon44` | Sun-Anvil Greatsword / 旭日铁砧巨剑 | Post-Golem (Imperial Forge) | 10 BeetleHusk, 12 CeramiteBar, 2 BloodEmber, 2 CrownShard | LMB 3-hit Earthshaker with zenith-telegraphed Anvil Splitter & Solar Geyser; Ground RMB Solar Guard-Stance (60% DR + counter geyser under attacker); Air RMB Meteor Anvil Drop |
| `SealWeapon45` | Void-Crowned Executioner / 虚空冠冕处刑刃 | Endgame (Imperial Forge) | 10 LunarBar + 1 each BloodEmber, RotHeart, PrismEye, DiscordPearl, TyrantFang, CrownShard | LMB 3-stage Sovereign Reap projecting Void Rift Wave & Rift Fracture; RMB 18t Void Mirror Ward (negate + blink + Crown Verdict) and Void Tether Execution Lance while Ward cools down |

## Decisions & Limits
- **Zero autoload asset misses:** All `ModItem`, `ModProjectile`, and `ModBuff` classes explicitly override `Texture` to existing mod textures; inventory, world drop, idle held poses, active swings, and all 12 impact styles render via `EdgeArt` using `TextureAssets.MagicPixel.Value` on a strict 2x2 logical pixel grid (zero runtime `Texture2D` creation, zero `SpriteBatch.Begin/End`, fully `Main.dedServ` and `ReduceFlashes` compliant).
- **Fairness & MP safety:** Weapon parries (`BucklerParry`, `TempestIai`, `VoidMirror`) and directional guards (`BreacherBrace`, `AegisBulwark`, `SolarGuard`) validate `CounterplayPlayer.IsEnemyCombatAttack` so traps/lava/fall/PvP cannot farm counters; parry i-frames are strictly shorter than cooldowns; all dashes/vaults/steps use `Collision.TileCollision` capped under 15.2 px/tick so 1-tile walls are never tunneled.
- **No destructive tile edits:** Ground fissures, craters, and solar geysers are pure visual + combat hitboxes and never break tiles.

## Concise Gameplay Test Route
1. **Early crafting & silhouette check:** At a vanilla Anvil craft `SealWeapon34` (Dirk) and `SealWeapon35` (Maul). Verify distinct hotbar/world/held 2px silhouettes. On a mob, RMB with `SealWeapon34` to backstep-mark **Exposed**, then LMB x3 to confirm 1.6x crit amber cross-cut burst. With `SealWeapon35`, hold RMB into an enemy hit (55% DR + orange spark), then tap LMB to verify instant full-power crater slam.
2. **Parry, pole-vault & hook loop:** At an Imperial Forge craft `SealWeapon36`..`SealWeapon38`. Time `SealWeapon36` RMB against a mob hit/shot to verify `FreeDodge` parry + cyan Riposte Lunge. With `SealWeapon37`, hit at spear tip to build 3 crimson pips, ground-RMB to Pole-Vault, then air-RMB to plunge-crater. With `SealWeapon38`, RMB-hook a light mob (pulls in) and a boss/dummy (zips player in), then LMB for Butcher's Execution Cleave.
3. **Aerial, fortress & phase loop:** Test `SealWeapon39` ground-RMB uppercut -> air LMB 360° whirls (confirm max 3 hit-hovers per jump) -> air-RMB twin scissor blades. Test `SealWeapon40` hold-RMB shield into enemy hit -> tap LMB while holding RMB for golden Aegis Counter-Charge. Test `SealWeapon41` delayed scythe snap + 14t emerald echo + RMB Phase-Step boomerang ring.
4. **Late/endgame mastery & low-effects check:** Test `SealWeapon42` hold-LMB orbital heat spin -> release whip-slam -> RMB Thermic Vent slag explosion. Test `SealWeapon43` 4-beat lightning piercer + RMB Iai chime release & parry Storm Sever. Test `SealWeapon44` beat-3 zenith Anvil Splitter, ground Solar Guard counter-geyser, and midair Meteor Drop. Test `SealWeapon45` Sovereign Cleave Rift Wave, RMB Void Mirror blink counter, and cooldown RMB Void Tether Lance. Toggle `BattleOptions.ReduceFlashes = true` and verify all telegraphs remain legible.
