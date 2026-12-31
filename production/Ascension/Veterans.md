# Ascension Module: Veterans

## Audit of All 16 Original Combat Weapons

### Existing 2-Action Weapons (8 — Kept Unchanged)
1. **Bolter** — LMB single bolt / RMB 3-round Kraken burst.
2. **Chainsword** — LMB 3-step combo + Ripper finisher / RMB continuous saw rev.
3. **Eviscerator** — LMB GreatCleave / RMB heavy saw rev.
4. **PlasmaGun** — LMB standard bolt / RMB overcharge with plasma heat meltdown risk.
5. **ThunderHammer** (`FieldBlades.cs`) — LMB charged swing / RMB HammerSurge leap-slam.
6. **BroodMortar** (`Content/Trophies/BroodMortar.cs`) — LMB lob spore pods / RMB staggered Synaptic Detonation.
7. **OathGlaive** (`Content/Trophies/OathGlaive.cs`) — LMB twin-tempo cleave+thrust & Catch-Empowered Oath Sever / RMB returning boomerang throw + mid-flight Snap Recall.
8. **VigilPrism** (`Content/Trophies/VigilPrism.cs`) — LMB refracting psychic lance / RMB deploy/reposition Vigil Mirrors.

### Upgraded to 2 Deliberate Actions (8 — FieldGuns.cs & FieldBlades.cs)

| Weapon | File | RMB Action | Cooldown & Risk | Distinct Synergy / Payoff |
| --- | --- | --- | --- | --- |
| **Lasgun** | `FieldGuns.cs` | Hot-Shot Overcharge (`VeteransLasHotshotProj`) | 3.0s CD, 2.0x thermal vent recovery, micro-recoil kick | 2.35x piercing crimson beam + lingering scorch scar; hitting 3+ or slaying real non-practice foes trims 0.75s CD |
| **GaussFlayer** | `FieldGuns.cs` | Molecular Flay Tether (`VeteransGaussArcProj`) | 4.0s CD, 1.65x recovery, full CD spent on miss | Chains emerald arcs across up to 3 nearby LoS enemies + `VeteransGaussRiftDebuff` (-12 def + DoT); +35% Atom-Strip Rupture vs Ichor targets |
| **Meltagun** | `FieldGuns.cs` | Slag-Breach Thermal Lance (`VeteransMeltaLanceProj` + `VeteransMeltaSlagProj`) | 4.5s CD, 1.45x recovery, heavy backblast kick, cap 1 vent | Focused 340px +45 AP thermal lance planting a 2.5s non-destructive Molten Slag Vent (Oiled + OnFire3 + expiry pop) |
| **SonicBlaster** | `FieldGuns.cs` | Resonant Shatter Pulse (`VeteransSonicPulseProj`) | 3.5s CD, 2.25x mana (18), 1.45x cast, 0.45s buildup | Plants a 3-beat harmonic shatter chord (inward stagger -> `VeteransDiscordDebuff` -> outward blast +40% vs Confused/Fractured) |
| **WarpStaff** | `FieldGuns.cs` | Immaterium Singularity Rift (`VeteransWarpRiftProj` + `VeteransWarpShardProj`) | 5.0s CD, 2.5x mana (30), `VeteransWarpStrainDebuff` (-6 def), cap 1 rift | Tears a 3.0s pulling rift at LoS-safe cursor; owner LMB Warp/Ember bolts passing through charge it up to 3x -> homing Warp Shard Nova |
| **PowerSword** | `FieldBlades.cs` | Disruption Field Guard & Riposte (`VeteransPowerGuardProj` + `VeteransPowerRiposteArcProj`) | 3.5s CD, committed 0.45s guard stance | 45% DR + KB resist while guarding; blocking a real enemy attack fires a 2.1x Riposte Lunge + twin Cross-PowerArcs & halves CD (no refund in practice); otherwise ends in a 1.15x thrust |
| **Chainaxe** | `FieldBlades.cs` | Executioner's Cleave-Lunge (`VeteransChainaxeRushProj`) | 3.5s CD, 1.55x anim, `VeteransRecklessDebuff` (-8 def / +10% melee speed) | Windup roar -> tile-safe forward lunge + 1.65x serrated slam preserving <=40% execute bonus; real non-practice kill refunds 60% CD + Swiftness |
| **StormLance** | `FieldBlades.cs` | Tempest Vault & Conduit Slam (`VeteransStormVaultProj` + `VeteransStormSpireProj` + `VeteransStormBoltProj`) | 4.5s CD, 1.20x anim, committed vault, cap 1 spire | Tile-safe spear-vault impale (1.45x dmg) planting a 3.5s Storm Conduit Spire that answers nearby LMB `StormNova` detonations with chained Tempest Sky-Bolts |

## Decisions & Safety Guarantees
- **Zero LMB / Legacy Regressions**: All existing LMB damage, intervals, mana costs, recoil, recipes, item/class names, reforge prefix compatibility (`UseTimeMultiplier`/`UseAnimationMultiplier` instead of mutating base `useTime`), Oath/Doctrine projectile checks (`FieldRay`, `PowerArc`), mastery, and Chapter A/B/C trophy drops remain untouched.
- **Multiplayer Owner Safety**: All child spawns (`VeteransMeltaSlagProj`, `VeteransWarpShardProj`, `VeteransPowerRiposteArcProj`, `VeteransStormSpireProj`, `VeteransStormBoltProj`) and authoritative phase transitions (`BeginPulse`, parry transition) run exclusively on `Projectile.owner == Main.myPlayer` with `netUpdate = true`; NPC velocity pulls run only on server/SP (`Main.netMode != NetmodeID.MultiplayerClient`).
- **Practice & Debug Filter**: Cooldown refunds and kill buffs (`Lasgun`, `Chainaxe`, `PowerSword`) gate strictly through `VeteransUtil.IsValidRewardTarget` / `VeteransUtil.IsPracticeOrDebug` — never triggered by Target Dummies, statues, critters, Proving Ground trials, Chapter Practice, or debug-blocked players.
- **Visual & Perf Compliance**: 2px pixel-snapped silhouettes via `ArsenalFx` / `BattleEffects`, zero `SpriteBatch.Begin/End`, zero per-frame entity-wide projectile scans (O(1) cached deployables + `VeteransSynergyGlobalProj`), full `Main.dedServ` and `ReduceFlashes` support, and existing local textures for all 13 projectiles and 4 buffs.
- **No Expedition Channel Needed**: Pure weapon-extension module; no `/tf` channel claimed.

## Gameplay Test Route
1. **Tooltip Verification (EN & ZH)**: Hover all 8 upgraded weapons in inventory/forge; confirm original tooltips are preserved, localized RMB hints appear beneath them, and live Ready/Cooldown/Active status updates dynamically. Confirm `Bolter`, `Chainsword`, `Eviscerator`, `PlasmaGun`, `ThunderHammer`, `BroodMortar`, `OathGlaive`, `VigilPrism` are completely unchanged.
2. **Ranged/Magic FieldGuns**:
   - **Lasgun**: LMB rapid red beam unchanged; RMB Hot-Shot beam + lingering scar + barrel vent gauge; confirm 3.0s CD and cooldown trim on real enemy kills (and NO trim on Target Dummy / Proving Ground).
   - **GaussFlayer**: LMB green beam applies Ichor; RMB chains across grouped enemies with emerald triangular markers and extra rupture burst on Ichor-marked foes.
   - **Meltagun**: LMB close-range cone unchanged; RMB focused lance + backblast impulse + 2.5s Molten Slag Vent (recasting pops old vent, zero tile destruction).
   - **SonicBlaster**: LMB expanding wave unchanged; RMB consumes 18 mana, plants 3-beat harmonic shatter with louder final shatter on Confused/Fractured targets.
   - **WarpStaff**: LMB bolt->3 embers unchanged; RMB consumes 30 mana, applies `-6` defense Warp Strain, opens 3s rift at LoS-safe cursor; shoot LMB warp bolts through the rift to light all 3 charge diamonds -> 5 homing shards on collapse.
3. **Melee FieldBlades**:
   - **PowerSword**: LMB swing + PowerArc unchanged; RMB raises 0.45s cobalt Disruption Guard -> test letting an enemy hit land (45% DR, no KB, immediate 2.1x Riposte Lunge + twin arcs + 50% CD refund) AND letting guard expire proactively (1.15x thrust).
   - **Chainaxe**: LMB swing + execute + bleed unchanged; RMB windup roar -> tile-safe forward lunge + serrated slam + Reckless Momentum debuff; confirm kill refund on real enemies only.
   - **StormLance**: LMB thrown StormJavelin -> StormNova unchanged; RMB spear-vault plants Storm Conduit Spire -> throw LMB StormJavelin near the spire to verify automatic chained Tempest Sky-Bolt strikes.
4. **Multiplayer / Low-Effects Check**: Test with `ReduceFlashes = true` and verify all tells remain legible; verify no orphan projectiles/buffs after death, weapon swap, or world unload.
