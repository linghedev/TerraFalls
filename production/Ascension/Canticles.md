# Module: Canticles (`SealWeapon58`..`SealWeapon69`)

No channel required (pure item/projectile/player/draw-layer module under namespace `Warhammer40kMod.Common.Ascension`).

## 12 Psyker Weapons Matrix

| Class | Name (EN / ZH) | Tier & Station | Recipe | Tuning / Lingering-Trigger / Repositioning |
| --- | --- | --- | --- | --- |
| `SealWeapon58` | Astrolabe of Omen / 占兆星盘 | Entry Pre-Boss (`Anvils`) | 6 Iron/Lead + 4 Fallen Star + 8 Glass | Tune Narrow/Tri-Arc (0 mana) + Omen Marks (max 3) -> RMB cross-cut collapse & 3 Prescience flank casts |
| `SealWeapon59` | Ember-Censer of Ignis / 炽灰香炉 | Early Pre-HM (`ImperialForge`) | 4 Ceramite + 12 Torch + 4 Fallen Star | LMB Braziers (max 3) -> RMB escalating Backdraft pyre + **Thermal Updraft Vault** near Brazier |
| `SealWeapon60` | Grav-Fork of Telekinesis / 念动音叉 | Post-Evil (`ImperialForge`) | 6 Ceramite + 6 Evil Bar + 5 Fallen Star | Tune Repulse (wall-shatter) / Vortex (pull-snare) + RMB polarity flip & **Directional Kinetic Vault** |
| `SealWeapon61` | Vena-Chalice of Biomancy / 生灵圣杯 | Post-Evil/Jungle (`ImperialForge`) | 6 Tyranid Chitin + 8 Jungle Spores + 1 Life Crystal | Real hits build 6 Bio-Charges -> RMB **relocates** Bio-Font or overflows at 2+ charges (rupture + 6s-gated heal) |
| `SealWeapon62` | Choir-Bell of Telepathy / 灵歌钟铃 | Late Pre-HM (`ImperialForge`) | 6 Ceramite + 18 Bone + 6 Hellstone Bar | Tune Dirge/Paean (0 mana) + wall-passing Chime Toll-Echoes (max 3) -> RMB Cathedral Knell + telepathic pair arcs |
| `SealWeapon63` | Hex-Grimoire of the Rift / 裂隙咒典 | Early Hardmode (`ImperialForge`) | 1 Spell Tome + 8 Warp Essence + 8 Soul of Night | 3 Rune Seals (Fang/Chain/Crown, Cycle/Lock) + hovering Pages -> RMB **snaps all Pages to cursor** for combo-scaled hexagram blast |
| `SealWeapon64` | Sandglass of Echoed Seconds / 回秒沙漏 | Early Hardmode (`ImperialForge`) | 8 Necrodermis + 8 Soul of Light + 12 Glass + 10 Crystal Shard | Every 2nd needle freezes Second-Echoes (max 4) -> RMB plants Temporal Anchor + replays echoes; 2nd RMB **safe player rewind teleport** + dual shatter |
| `SealWeapon65` | Abjuration Crook of Null / 破法牧杖 | Early-Mid HM (`ImperialForge`) | 8 Ceramite + 1 Rift Seal + 1 Dynasty Sigil + 4 Soul of Sight | +25% vs Chaos/Bosses; Null-Bolts upgrade to Purge Lances through your Ward -> RMB **relocates** bullet-dampening Ward Dome or shatters it (+12 mana) |
| `SealWeapon66` | Fulmination Rod of Tempest / 唤雷电杆 | Post-Mech (`ImperialForge`) | 10 Ceramite + 2 Resonator + 8 Soul of Might + 20 Wire | Hitscan jagged arc conducts through all Storm Pylons (max 3) -> RMB stakes Pylons or overcharges Pylon Grid into Tempest Rails |
| `SealWeapon67` | Aether-Loom Spindle / 以太织梭 | Post-Mech (`ImperialForge`) | 2 Rune Plate + 2 Hive Synapse + 8 Hallowed Bar + 6 Soul of Fright | Pins (max 4) weave live cutting Weft Threads -> RMB shears all threads along full line + **Silk-Zip teleport** to newest Pin |
| `SealWeapon68` | Sanguine Canticle Athame / 猩红圣咏仪刃 | Post-Plantera (`ImperialForge`) | 1 Blood Ember + 1 Rot Heart + 10 Ectoplasm + 10 Warp Essence | Tune Frenzy/Reaper (0 mana) + 4 orbiting Verse Sigils -> RMB **Sanguine Lunge-Step** + converging guillotine rays (4 Verses = Crimson Rose-Seal) |
| `SealWeapon69` | Empyrean Choir-Reliquary / 苍穹圣咏匣 | Endgame (`ImperialForge`) | 1 Prism Eye + 1 Discord Pearl + 1 Crown Shard + 1 Tyrant Fang + 2 Rune Plate + 12 Ectoplasm | 3 Movements (Radiance/Tempest/Requiem) transformed through Choir-Halos (max 2) -> RMB deploys Halo & cycles Movement, or collapses Halos for Crescendo Judgement + Choir buff |

## Gameplay Test Route

1. **Entry & Tuning (Pre-Boss)**: Craft `SealWeapon58` at an Anvil (Iron/Lead + Fallen Star + Glass). Tap RMB with 0 marks to confirm 0-mana bearing flip (Narrow <-> Tri-Arc); tag enemies with LMB to plant 3 Omen Marks, then RMB to collapse marks and verify 3 Prescience flank casts.
2. **Lingering Triggers & Active Movement (Pre-HM)**: Test `SealWeapon59` Brazier detonation + thermal vault jump near a Brazier; `SealWeapon60` RMB polarity flip back-leap (Repulse) vs forward-vault (Vortex) and wall-shatter; `SealWeapon61` Bio-Font buff + charge overflow (verify Target Dummy does NOT grant Bio-Charges or healing); `SealWeapon62` wall-passing Chimes + Knell pair arcs.
3. **Hardmode Spatial & Grid Combos**: Test `SealWeapon63` 3-distinct-rune cursor-snap fusion; `SealWeapon64` Anchor drop -> move away -> RMB rewind teleport + dual shatter + echo replay; `SealWeapon65` Null-Bolt upgrade through Ward Dome + Ward shatter mana refund; `SealWeapon66` 3-Pylon chain conduction + grid overcharge; `SealWeapon67` 4-Pin live cutting threads + RMB shear & silk-zip to newest Pin.
4. **Late/Endgame & Low-Effects Check**: Test `SealWeapon68` 4-Verse lunge guillotine + Rose-Seal; `SealWeapon69` Radiance 3-beam split, Tempest double-burst, Requiem judgement expansion through Choir-Halo, and RMB Crescendo collapse. Toggle `BattleOptions.ReduceFlashes = true` and verify every icon silhouette, mode pip, sigil outline, and burst remains crisp and legible.
5. **Multiplayer Verification**: Run on host + client; verify mana deduction matches LMB/RMB (0 mana on blocked clicks / mode toggles), all hit damage routes through friendly projectiles owned by the caster with per-shot anti-stacking caps, and player teleports/vaults sync cleanly without wall clipping.

## Decisions & Limits

- **Zero Runtime Textures / Zero External Assets**: All 12 individual inventory/world/held silhouettes and world sigils render via `TextureAssets.MagicPixel` with 2x2 coarse-pixel dark-outlined clusters; autoload backing `Texture` points strictly to existing mod PNGs (`WarpStaff`, `PlasmaBoltProjectile`, `WarpFlameProjectile`, `ChaosBoltProjectile`, `GaussBeamProjectile`, `IronHalo`).
- **Practice & Balance Safeguards**: Healing/charge builders (`SealWeapon61`, `SealWeapon68`) filter through `DoctrineTargetFilter.CanAffectNpc` + `!SpawnedFromStatue` so Target Dummies and statue spawns cannot be exploited. Multi-node combos enforce owner-local per-shot damage caps (`1.65x`–`2.05x`).
- **Tile Safety**: Zero destructive tile edits; teleport destinations (`SealWeapon64`, `SealWeapon67`) validate world bounds, solid collision, and lava safety before moving the player.
