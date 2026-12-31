# Module Ordnance (`SealWeapon82` .. `SealWeapon93`)

Heavy weapon progression module for Terra Falls 2.0 (`Warhammer40kMod.Common.Ascension`).
No custom `Expedition` channel is required; all 12 weapons use native Terraria item/projectile synchronization and `Conquest.Won(bit)` recipe conditions.

## Weapon Roster, Dual Actions & Crafting Progression

| ID | Class / Name | Tier & Rarity | Actions (LMB / RMB) | Crafting Recipe (`ImperialForge`) | 2.0 Victory Condition |
| --- | --- | --- | --- | --- | --- |
| 82 | `SealWeapon82` Bastion Missile Launcher | T1 · Orange | Krak AP Rocket / Frag 5-Shrapnel Airburst | 8 CeramiteBar, 10 IronBar group, 12 Grenade, 8 Torch | None (entry heavy) |
| 83 | `SealWeapon83` Reaper Heavy Autocannon | T1 · LightRed | Spin-up Twin Fire + 4th HE Tracer / Armored Brace + 4-Round Flak | 12 CeramiteBar, 50 BoltRound, 8 HellstoneBar, 1 IllegalGunParts | None |
| 84 | `SealWeapon84` Earthshaker Siege Mortar | T1 · LightRed | High-Arc Tremor + 2 Aftershocks / Spotting Flare 3-Shell Rolling Barrage | 14 CeramiteBar, 8 TyranidChitin, 1 HiveSynapse, 15 ExplosivePowder | None |
| 85 | `SealWeapon85` Predator Twin Lascannon | T2 · Pink | Twin Parallel Laser / Converging Focus Overcharged Ruby Lance | 1 Lasgun, 12 CeramiteBar, 2 DynastySigil, 8 NecrodermisShard | None |
| 86 | `SealWeapon86` Whirlwind Cluster Pod | T2 · Pink | Lofted 6-Bomblet Cluster Carrier / 4-Missile Guided Low Fan | 1 AirstrikePod, 14 CeramiteBar, 2 HiveSynapse, 10 SoulofMight | None |
| 87 | `SealWeapon87` Tarantula Heavy Sentry | T2 · Pink | Deploy Twin-Gun Sentry (max 2) / Fire-Control 3-Rocket Overdrive | 14 CeramiteBar, 2 RageCog, 1 RiftSeal, 10 SoulofSight | None |
| 88 | `SealWeapon88` Valkyrie Rail Cannon | T3 · Lime | 3-Stage Hold Charge Hypersonic Sabot / Snap-Shot + Magnetic Vent Cone | 1 GaussFlayer, 16 CeramiteBar, 1 CrownShard, 10 NecrodermisShard | `Conquest.Won(18)` (Forge Works cleared) |
| 89 | `SealWeapon89` Singularity Grav-Cannon | T3 · Yellow | Pulling Gravity Well + Implosion (max 2) / Instant Chain-Collapse | 16 CeramiteBar, 2 CrownShard, 1 PrismEye, 10 WarpEssence | `Conquest.Won(5)` (Enhanced Overlord Arena) |
| 90 | `SealWeapon90` Sunfury Plasma Siege Cannon | T3 · Yellow | Hold Charge Solar Mortar + 2.5s Safe Ember Pool / Thermal Vent Sweep + Buff | 1 PlasmaGun, 1 Meltagun, 18 CeramiteBar, 2 TyrantFang, 1 RotHeart | `Conquest.Won(6)` (Hive Interior) |
| 91 | `SealWeapon91` Macro-Battery Designator | T4 · Cyan | 5-Shell Rolling Orbital Corridor / Fast 3-Shell Pinpoint Bunker-Buster | 1 OrbitalTargeter, 20 CeramiteBar, 2 BloodEmber, 2 DiscordPearl, 3 RiftSeal | `Conquest.Won(7)` (Cross-Region Finale) |
| 92 | `SealWeapon92` Aegis Lance Relayer | T4 · Red | 4-Beat Staged Orbital Lance / Scissoring Twin Orbital Lances | 1 OrbitalTargeter, 24 CeramiteBar, 2 TyrantFang, 2 CrownShard, 2 BloodEmber | `Conquest.Won(22)` (Titan Built) |
| 93 | `SealWeapon93` Cyclonic Dawn Superweapon | T4 · Purple | 4-Stage Delayed Cyclonic Superweapon / Emergency Overdrive or Solar Spear | 1 OrbitalTargeter, 28 CeramiteBar, 2 BloodEmber, 2 RotHeart, 2 PrismEye, 2 DiscordPearl | `Conquest.Won(8..11)` (Any Final Avatar) |

## Concise Gameplay Test Route

1. **Entry & Tier 1 (`SealWeapon82..84`)**: At an `ImperialForge`, craft `SealWeapon82` (Pre-Hardmode), `83`, and `84`. Verify distinct inventory/held silhouettes, `.75 Bolt Round` consumption & save rolls, Krak vs Frag airburst ricochet, Autocannon spin-up + RMB Brace buff, and Mortar aftershocks + RMB 3-shell rolling lane. Confirm zero tile breaks and zero town NPC damage.
2. **Tier 2 (`SealWeapon85..87`)**: Test `SealWeapon85` LMB twin laser and RMB hold-to-converge ruby lance; `SealWeapon86` mid-air 6-bomblet cluster split and RMB guided fan (confirm critters/town NPCs are ignored); `SealWeapon87` deploying 2 sentries, verifying 3rd deployment cleanly salvages oldest, and RMB focus-fire 3-rocket salvo (blocked when 0 sentries).
3. **Victory-Gated Tier 3 (`SealWeapon88..90`)**: Check Guide / crafting UI to verify localized recipe conditions appear and remain locked until `Conquest.Won(18)`, `Won(5)`, and `Won(6)` are set. Test `SealWeapon88` 3-stage charge + physical recoil + RMB magnetic vent; `SealWeapon89` gravity pull + RMB chain-collapse bonus; `SealWeapon90` charge mortar + safe 2.5s ember pool + overheat lockout cleared cleanly by RMB thermal vent surge.
4. **Tier 4 Orbital & Superweapon (`SealWeapon91..93`)**: Unlock via `Won(7)`, `Won(22)`, and any of `Won(8..11)`. Verify `SealWeapon91` 5-lane corridor vs 3-shell pinpoint; `SealWeapon92` 4-beat orbital lance vs scissoring twin lances; `SealWeapon93` 4-stage cyclonic beacon (test both full 3-wave solar pillar eruption AND RMB 0-mana Emergency Overdrive mid-countdown, plus RMB Solar Spear when idle). Toggle `BattleOptions.ReduceFlashes` on/off and test near town NPCs to confirm safe visual limits and zero terrain/town harm.

## Decisions & Safety Limits

- **Zero tile & town harm**: No `WorldGen.KillTile` or tile edits anywhere. All projectiles are strictly `friendly = true; hostile = false;`. Auto-targeting, homing, sentry AI, and gravity wells filter via `OrdnanceUtil.CanAutoTarget` (`!friendly`, `!townNPC`, `!CountsAsACritter`, `CanBeChasedBy()`).
- **Visual readability & performance**: All 12 weapon icons, held combat silhouettes, beams, sky rifts, and superweapon columns render via 2x2 pixel-snapped `MagicPixel` primitives (`OrdnanceArt`) with zero runtime `Texture2D` creation and zero `SpriteBatch.Begin/End` calls. Active counts are capped per player (Sentries: 2, Grav Wells: 2, Barrage Beacons: 2, Orbital Lances: 1, Cyclonic Superweapons: 1), debris is staggered and capped via `EngineEffects.SpawnDebris`, and all glows/ambient tints respect `BattleEffects.Reduced`, `BattleEffects.Flash`, and `Main.dedServ`.
- **MP safety**: Child projectiles spawn only on `Projectile.owner == Main.myPlayer`; hold-to-charge controllers read local mouse input strictly on the owning peer and sync aim/state via `netUpdate`; transient `OrdnancePlayer` state resets on death, respawn, and world entry.
