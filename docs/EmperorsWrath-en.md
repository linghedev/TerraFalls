# Terra Falls 2.0.0 · Emperor's Wrath Player Guide

[2.0 War Atlas and progression](Ascension-en.md) · [Factions and Arsenal](Collection-en.md) · [Battles and bosses](Battles-en.md)

**Emperor’s Wrath** starts with your first suit of power armor. Learn to dash, dive, parry and riposte, then switch between 24 Legions to master their combat arts. Bring Dreadnoughts, Imperial Knights and orbital support into larger battles.

The mod keeps its existing item and world identifiers. Back up your character and world before upgrading. You can open the in-game **Terra Field Manual** at any time (left-click the item or type `/wh40k guide`).

---

## 1. Quick solo preview

**Use a spare character.** The kit adds real gear to your inventory. Ending a Legion trial leaves those items in your bag. For a crafting playthrough, start with the [campaign guide](Play-en.md) and [recipes](Crafting-en-US.md).

1. Find an open area on the surface. Enter `/wh40k wrath` or press the letter **O**, open **Wrath**, and claim the kit. The armor equips automatically only if all three armor slots are empty and you own no Astartes pieces. Check the helmet, breastplate, and greaves before moving on.
2. Jump, release Jump, and press it again to fire the jets. Double-tap Left or Right. When the dash ends, hold Down and press Jump again in the air to dive. This combo costs 95 fuel in Astartes armor.
3. Hold the right mouse button against an enemy with the Chainsword. At 60 heat, release it and immediately left-click to finish. Try a Bolter burst with right-click or charge a Thunder Hammer slam.
4. Enter `/wh40k legion trial`. Press **K**, select a Legion, and click **Equip Doctrine**. Close the Codex, aim, and press **G**. Try the Black Legion rift and the Thousand Sons blades. Enter `/wh40k legion end` to restore your previous Legion.
5. Use a Dreadnought or Imperial Knight Core. Left-click for the main gun and right-click for a slam or salvo. Press **V** to exit. Mark a distant spot with the Orbital Designator and confirm within 8 seconds. **Leave the red zone immediately. Your own strike can hurt you.**

### Kit contents and progress

The kit includes Astartes armor, Chainsword, Bolter, Thunder Hammer, both Walker Cores, Resupply Flare, Thunderwing Beacon and Orbital Designator. It tops up .75 Bolt Rounds to 500. It keeps existing gear and places missing items into free slots. If space runs out, the game tells you how many slots to free before trying again. Claiming a kit leaves campaign records, God Mode, Flight and Time Lock unchanged.

| Goal | Solo chat command |
| --- | --- |
| Open Wrath or just read the tips | `/wh40k wrath ui` or `/wh40k wrath guide` |
| Try the Eviscerator, Plasma Gun, or Terminator armor | `/wh40k kit`, `/wh40k kit plasma`, or `/wh40k kit armor` respectively |
| Reset refit, support and Art cooldowns, vent plasma heat, and cancel the orbital mark | `/wh40k wrath reset` |
| Check the current Legion, unlocks, cooldown and bindings | `/wh40k legion status` |

## 2. Controls at a glance

| Default input | Action | Tips |
| --- | --- | --- |
| Press Jump again in the air | Jump Jets | Wear full Astartes armor and release Down |
| Double-tap Left or Right | Thruster dash | Both suits can dash. Astartes can also dash diagonally. |
| Hold Down in the air, then press Jump | Dive-slam | Steer with Left and Right while falling |
| **G** | Cast Legion Art | Wear a full suit, exit the Walker and the Proving Ground, then close the Codex |
| **K** | Open or close the Codex | Outside combat you can also click the badge below the hotbar |
| **V** or Quick Mount | Exit a Walker | The refit timer still applies |
| Quick Heal (default **H**) | Drink a potion in the cockpit | Potion Sickness still applies |
| Letter **O** | Debug panel | Available to a living single-player character |

**If a key does nothing**, close chat, your inventory and the map. The number **0** selects the tenth hotbar slot. Open the solo panel with `/wh40k ui` or open the Codex in solo or multiplayer with `/legion ui`. If a binding reads **Unbound** or conflicts with another action, change it under **Settings → Controls**.

For a lasting change, bind a different key. tModLoader may omit cleared entries when it saves a profile, so a cleared key can return to its default after a restart.

---

## 3. Power Armor Suit-Up, Jump Jets & Dive-Slam

### Four-Stage Suit-Up Sequence
Equipping a full **Astartes Power Armor** or **Terminator Armor** set in-world (or switching between the two) plays a four-stage mechanical ceremony:
1. Greaves, breastplate, and pauldrons clamp into place;
2. The dorsal jump pack (or Terminator reactor housing) slides in and the helmet lowers to seal;
3. The visor ignites (crimson on Astartes, icy cyan on Terminator) with an optical flare sweep;
4. Cryo-mist vents from the pack and collar (Terminator also pulses its Iron Halo check).

**Anti-spam protection**: The animation **never locks your controls** and does **not** replay when entering a world, respawning, or quickly unequipping/re-equipping within 2 seconds. Vanity helmets and dyes remain respected.

### Thruster Mobility & Fuel
Both full suits share a `0–100` Thruster/Reactor Fuel bar (recharges faster on solid ground than midair after a brief delay) and require no extra keybinds:

| Armor Set | Midair Jump Jets | Directional Dash (Double-tap Left/Right) | Dive-Slam (Hold Down + Jump Midair) | Signature Defense |
| --- | --- | --- | --- | --- |
| **Astartes Power Armor** | Yes (works even when fuel is low; negates fall damage) | 45 fuel · ~1.1s CD; hold Up/Down to angle diagonally; dash wake inflicts Hellfire | 50 fuel · 2.0s CD; fall-scaled blast + twin ground-hugging thermal ripples | +8 defense, +8% DR, +15% melee & ranged damage, bleed/fire immunity |
| **Terminator Armor** | No (heavy grounded feel) | 55 fuel · ~1.75s CD; heavy ceramite ram-dash with high knockback & Electrified | 65 fuel · 2.5s CD; high-AP (28) dreadnought drop-slam + wide arc ripples | **Iron Halo** blocks one dodgeable hit every 15s; +60 max HP, +20% damage, +12% DR |

- **Aerial chaining**: Astartes has enough fuel (`45 + 50 = 95`) to link **Jump → Jump Jets → Air Dash → Dive-Slam** in one launch.
- **Platform & anti-misfire design**: Pressing Down to drop through platforms while standing, or holding Down midair to fall past platforms, will **not** accidentally trigger a dive—you must press Jump while holding Down in genuine midair. During a dive, release Down to land on wooden platforms, or hold Down to smash straight through platforms to solid ground. Entering deep water or hitting the fall time cap safely cancels the dive.
- **Fair impact rules**: Dash hits and dive landings grant brief contact-immunity frames; shockwaves respect line of sight and solid walls.
- **Lockout protection**: Automatically disabled/cancelled while riding any mount (including solo UFO flight), piloting a Walker, grappling/on ropes, crowd-controlled, or typing in chat/UI.

---

## 4. Weapons & Multi-Action Guide

### 1. Astartes Chainsword
- **Left-click (tap or hold)**: 3-hit melee combo—① Downward Cleave (`1.0×`) → ② Rising Rip (`1.08×`) → ③ Heavy Finisher (`1.38×`, wider reach, `+4` AP), inflicting *Chainsword Rend* bleed. Scales with melee speed and accepts melee prefixes.
- **Hold Right-click**: Continuous close-range sawing toward the cursor that builds **Engine Heat (0–100)** (revving in air caps at 45; hitting enemies drives it to 100; cools after a short pause, with a compact 2px heat bar under your feet when ≥10).
- **Redline bonus (Heat ≥75)**: LMB combo gains **+15% damage and +4 AP**; RMB sawing hits faster (every 4 ticks instead of 5) with **+14% damage and +4 AP**.
- **Overrev Ripper Finisher**: Saw with RMB until heat reaches **≥60**, release RMB, and immediately press LMB to spend 35 heat on a **`1.65×` damage, `1.5×` knockback, `+7` AP** empowered slash.

### 2. Eviscerator
- **Hold Left-click & release**: Sweeping two-handed cleave scaling up to **`3.35×` damage**.
- **Hold Right-click**: Heavy continuous sawing sharing the same Engine Heat bar—Hot (≥35) speeds charge by **12%**, and Redline (≥75) speeds charge by **25%** with **+5 AP**.

### 3. Astartes Bolter (uses .75 Bolt Rounds)
- **Left-click**: Steady full-auto fire with crisp recoil, muzzle flash, and bouncing brass casings.
- **Right-click**: Controlled **3-round tactical burst** (legitimately spends 1 `.75 Bolt Round` per shot and stops early if out of ammo, with slight upward climb). Rounds 1–2 fire fast for suppression (`0.86×` direct); **Round 3 is a golden Kraken round** (`1.08×` direct, higher speed, `+6` AP, longer armor break, and a larger, stronger implosion).
- **Two-stage mass-reactive implosion**: Bolts accelerate in flight, embed into the target (or wall), lock on briefly, then detonate. Guaranteed hit on the embedded target; splash checks line of sight so it will not clip through thick walls.

### 4. Thunder Hammer
- **Tap Left-click**: Fast overhead slam sending a ground-hugging **Seismic Wave** forward (climbs 1-tile steps, stops at full walls).
- **Hold Left-click (up to 0.8s)**: Overhead electric charge with a charge bar and audio cues at 50% and 100%. Release for up to **`2.15×` melee damage, `1.5×` knockback, `+14` AP**, a larger disruption blast, and a faster, longer Seismic Wave. Full charge also emits a reverse wave and chains **Thunder Arc** lightning to up to 3 visible enemies (direct hammer hits also chain).
- **Right-click (2.5s cooldown)**: **Thunder Leap-Slam**—short tactical leap (or fast drop if midair) with brief fall-damage protection that triggers a full-charge slam on landing. While mounted, grappling, or in inverted gravity, performs an in-place full-charge Disruption Smash instead of hijacking mount velocity.

### 5. Imperial Plasma Gun & Other Arsenal Highlights
- **Imperial Plasma Gun**: Left-click adds `14` heat; Right-click fires an overcharged piercing bolt (`2.1×` damage, `+34` heat). Reaching `100` heat on overcharge causes a damaging meltdown and temporarily locks Right-click—pause firing to cool (the **Dark Angels** Legion Art also vents `35` heat immediately). Carrying a **Plasma Overcharge Core** splits overcharged shots after ~5 tiles into two homing bolts when two visible targets are ahead; store the core in a chest to keep straight piercing shots.
- **Other Armory**: **Pattern Lasgun** (ammo-free piercing beam), **Power Sword** (melee + short-range piercing arc), **Rending Chainaxe** (`+55%` damage below 40% enemy HP, speed burst on kill), **Meltagun** (`+68%` close-range cone), **Gauss Flayer** (armor strip, `+18%` vs Ichor), **Sonic Blaster** (mana, widening knockback/confuse wave), **Warpfire Staff** (mana, splits into 3 homing shadowflame embers), and **Storm Lance** (endgame thrown storm javelin).

---

## 5. Dual Walkers, Tactical & Orbital Support, and Quick Heal

All Walker Cores and Support Beacons are **reusable** and require **open surface terrain** with upright gravity. Holding any core or beacon on the surface while ready draws a live ground preview (drop zone, 8 bombing lanes, or orbital corridor), dimming if out of range or blocked. All craters and scorch marks are purely visual overlays—**no tiles are ever destroyed**.

### Cockpit Controls & Quick Heal
- **Exiting**: Press **`V`** (default `Eject`) or **Quick Mount** to dismount early. Exiting or relogging never resets refit timers.
- **Battery & Heat**: Primary and secondary fire share the walker's recharging Battery. The bottom-right cockpit HUD marks the secondary battery threshold and shows a compact barrel heat/venting bar below it.
- **Quick Heal**: While piloting a walker, LMB and RMB exclusively fire walker weapons—holding a healing potion will **not** accidentally consume it when you shoot. Press Terraria's **Quick Heal** key (`H` by default) to drink potions safely in-cockpit (standard Potion Sickness applies).

### Dreadnought vs. Imperial Knight

| Walker | Duration / Refit | Cockpit Stats & Drop-In | Left-Click Primary | Right-Click Secondary |
| --- | --- | --- | --- | --- |
| **Dreadnought** (`Dreadnought Core`) | 35s / 25s | +17 defense, 7% DR, no knockback/fall dmg; retro-thruster touchdown triggers a 65-dmg clearing shockwave | **Rotary Autocannon**: Rapid fire with brass casings; spins faster at heat ≥55 without jamming; **every 4th round is a high-explosive tracer**; vents steam when pausing | **Ground**: Seismic Slam (Electrified, Broken Armor, non-boss pop-up) + twin Seismic Waves + delayed aftershock<br>**Midair**: **Drop-Slam**—hydraulic plunge triggering an empowered Seismic Slam on landing |
| **Imperial Knight** (`Imperial Knight Core`) | 45s / 35s | +28 defense, 10% DR, no knockback/fall dmg; heavy touchdown triggers a 110-dmg shockwave | **Piercing Battle Cannon**: 215 dmg, 48 AP, pierces up to 6 targets with a concussive burst at impact; reticle shows reload arc | **Staggered 6-Pod Lock-On Salvo**: Scans up to 6 visible enemies near cursor (focus-firing a solo boss) and launches 6 shoulder missiles sequentially for chained explosions |

### Tactical & Orbital Support (Shared Radio Cooldown)

| Beacon | Shared CD | How It Works |
| --- | --- | --- |
| **Resupply Flare** | 45s | Calls a drop pod that opens into a **Supply Crate**; right-click the crate in inventory for `65–90` `.75 Bolt Rounds`, `2` Healing Potions, and `2` Mana Potions. |
| **Thunderwing Beacon** | 35s | Marks a wide surface bombing corridor with red target smoke and 8 lane markers; a Thunderwing sweeps overhead launching 8 heavy rockets sequentially. |
| **Orbital Designator** *(top firepower tier)* | 60s | **Two-step confirmation**: First use marks a `±76px` red-gold strike corridor (8s window with HUD countdown); activate again within 8s to confirm. After warning klaxons and a brief orbital charge, the strongest vertical lance (`420` dmg, `55` AP, multi-hit) and expanding ground shockwave (`240` dmg, `45` AP) strike ~2s later. **Danger: Leave the red corridor immediately—the caller takes 105 self-damage if caught inside.** |

---

## 6. Legion Tactical Arts & 24-Legion Quick Reference

> All 24 Legions share one campaign of three defenses and six boss fights. Each has an active Art, its own unlock conditions, and three mastery ranks.

### Activation, Mastery & Unlocks
- **Armor requirement**: Requires a full **Astartes Power Armor** or **Terminator Armor** set. Full **Terminator Armor** empowers all Legion Arts with **`+22%` Power** and **`-8%` Cooldown**.
- **Controls** — Press **K** to open the Codex. Outside combat you can also click the badge below the hotbar. Select a Legion, equip its Art, close the Codex, then aim and press **G**.
- **Switching**: Switch freely among unlocked Legions anytime. Swapping mid-stance or mid-dash cancels the active effect and enforces at least a `2s` cooldown to prevent aura stacking or cooldown resets.
- **Mastery** — Characters gain XP separately for each Legion. Eligible Art hits earn 2 XP against regular enemies or 5 XP against bosses. A credited kill adds 8 or 45 XP respectively. Multiplayer caps hit XP at 24 per cast. Trials, drills, statue spawns, practice targets, critters, and town NPCs give no XP.
  - **Rank I** (`0` XP): Base ability.
  - **Rank II** (`120` XP): **`+12%` Power**, **`-8%` Cooldown**.
  - **Rank III** (`360` XP): **`+25%` Power**, **`-16%` Cooldown**, **`+8` AP**, plus each Legion's unique Rank III upgrade.
  - Power also scales with your matching damage class bonuses and world progression (Hardmode, Mechanical Boss, Plantera).
- **Unlocks** — With full Power Armor, choose from six starter Legions. Ultramarines are equipped by default. The other 18 unlock through defenses, bosses, and vanilla progression. Your character keeps those unlocks across worlds.
- **Solo previews** — Select **Try All** in the Codex to try all 24 Legions. **Rank III** and **Test Cast** also start a trial. Trial ranks, selections, and cooldown resets do not change saved progress. Your normal cooldown keeps ticking during a trial. Choose **End Trial** or type `/wh40k legion end` to restore your usual Legion. Trials isolate Art progression only. Items from the preview kit remain in your inventory.

### Quick-Reference Table — All 24 Legion Tactical Arts

> Base cooldowns below are for **Astartes Power Armor at Rank I**; Mastery Ranks and Terminator Armor shorten them further.

#### Loyalist First Founding (9)

| Legion | Tactical Art | Base CD | Practical Combat Role | Rank III Upgrade | Unlock Condition |
| --- | --- | --- | --- | --- | --- |
| **Ultramarines** | Codex Tactical Volley | 9.0s | 5s stance (`+14%` dmg, `+10%` crit, `+12%` speed) + central piercing lance & converging flank fire (all-round burst) | Adds a 2nd flank pair (5 lanes total) | **Starter** (default) |
| **Space Wolves** | Fenrisian Frost Hunt | 9.0s | Howling lunge + move/attack haste + 3 terrain-bounding spectral frost-wolf fangs with Frostburn (chase & pack clear) | 4 frost-wolf fangs + higher AP | **Starter** |
| **Imperial Fists** | Phalanx Bastion | 12.0s | 4.5s golden aegis (`+24` def, `+10%` DR, no knockback) that destroys incoming hostile projectiles, then detonates in a repulsor blast | Wider shield intercepting up to 16 shots | **Starter** |
| **Blood Angels** | Sanguinary Descent | 10.0s | Winged leap followed by high-speed dive slam toward cursor; bleed shockwave, heal on hits, and melee haste/damage | `+16%` shockwave radius, heal cap raised to 42 HP | **Starter** |
| **Salamanders** | Nocturne Magma Wall | 11.0s | Fire/lava resilience (`+12` def) + 5 sequential volcanic ground geysers inflicting Oiled & Hellfire (lane denial) | Extends to 6 volcanic geysers | **Starter** |
| **Raven Guard** | Shadowstep Blitz | 8.5s | Safe line-of-sight shadow blink dropping aggro while twin lightning claws rend the path with guaranteed crits & bleed | Max blink range extended to `420px` | **Starter** |
| **Dark Angels** | Plasma Annihilator | 11.0s | **Instantly vents 35 plasma heat** + high-AP emerald plasma lance leaving 3 delayed unstable plasma orbs (ideal for Plasma Gun) | Leaves 4 delayed plasma orbs | Any Defence Front or Skeletron |
| **White Scars** | Stormseer Gale Rush | 9.0s | High-speed horizontal surge with brief immunity & gale haste, calling 3 electrifying sky-lightning pillars along your wake | Faster surge + 4 lightning pillars | Any Defence Front or Eye of Cthulhu / Evil Boss |
| **Iron Hands** | Gorgon Servo-Aegis | 12.0s | 4.5s bionic overclock (`+20%` DR, `+10` def, no knockback) + twin orbiting servo-turrets auto-firing piercing pulses | Faster turret fire cadence & stronger rounds | Dynasty Defence or Skeletron / any Mech Boss |

#### Traitor Legions (9)

| Legion | Tactical Art | Base CD | Practical Combat Role | Rank III Upgrade | Unlock Condition |
| --- | --- | --- | --- | --- | --- |
| **Emperor's Children** | Cacophony Crescendo | 9.5s | 4.5s tempo (`+16%` attack speed, `+15%` speed) + 3 widening harmonic sonic waves that shred armor & disorient non-bosses | Boosted 3-wave damage & AP | Keeper of Secrets or Rift Defence |
| **Iron Warriors** | Siege Breaker Barrage | 12.0s | Lobs 6 parabolic heavy siege mortar shells into the target corridor, blasting in waves & applying Ichor | Increases barrage to 8 mortar shells | Dynasty/Rift Defence or any Mech Boss |
| **Night Lords** | Nostraman Terror Ambush | 10.0s | Shadow leap + fear shriek & 3 chain lightning arcs applying Terror Mark (`+25%` dmg taken, `+12%` on bosses; `-15%` non-boss contact dmg) | Chains to 4 targets with wider shriek | Rift Defence or Eye of Cthulhu + Skeletron |
| **World Eaters** | Butcher's Nails Rampage | 9.5s | 5s Blood Frenzy (up to `+35%` dmg at low HP, `+22%` speed, heals on kill) + surging 3-stage crimson chain-cleave waves | `+16%` cleave radius & higher kill-heal cap | Bloodthirster or Rift Defence |
| **Death Guard** | Plague Miasma Trench | 11.5s | Deploys 3 expanding toxic clouds inflicting Venom + 5.5s Disgustingly Resilient (`+18%` DR & life regen) | Deploys 4 larger miasma clouds | Great Unclean One or Rift Defence |
| **Thousand Sons** | Kinesis Phantom Blades | 10.0s | Conjures 6 hovering psychic khopesh blades that wind up and launch sequentially as curved homing Shadowflame blades | Conjures 8 homing blades | Lord of Change or Rift Defence |
| **Sons of Horus** | Speartip Decapitation | 10.5s | Forward thrust firing a piercing speartip wedge dealing **`+35%` decapitation damage to bosses & elites**, plus `+15%` dmg / `+10` def | Stronger speartip power & AP | 3 Terra Falls Commanders or all 3 Defence Fronts |
| **Word Bearers** | Dark Litany Rite | 11.5s | Inscribes a burning Chaos-Star ritual circle at cursor; marked foes detonate in a Dark Pact explosion on death (chain-kills) | Larger ritual circle & stronger blasts | Rift Defence or 2 Terra Falls Commanders |
| **Alpha Legion** | Hydra Mirror Gambit | 10.0s | Evades backward leaving 2 holographic sniper operatives that fire synchronized beams and end in an EMP pulse | Deploys 3 operatives firing faster | 2 Defence Fronts or 2 Terra Falls Commanders |

#### Chapters & Special Orders (6)

| Legion | Tactical Art | Base CD | Practical Combat Role | Rank III Upgrade | Unlock Condition |
| --- | --- | --- | --- | --- | --- |
| **Black Templars** | Crusader's Vow | 10.0s | 5s vow (`+22%` dmg, `+15%` speed, no knockback/confusion) + broadsword sweep; next 3 attacks unleash bonus holy cleave arcs | 4 bonus cleave charges with wider reach | Hive Defence or Evil Boss |
| **Grey Knights** | Purifying Aegis Nova | 11.0s | Cleanses common debuffs (burn/poison/bleed/confused), grants Nemesis Ward, and fires a double sanctic nova + 4 lances (**`+40%` vs Chaos/Daemons/Bosses**) | 6 radial force lances + 16% wider nova | Any Chaos Daemon Commander or Hardmode + 2 Fronts |
| **Deathwatch** | Special Issue Kill-Team | 9.0s | Rapid-fires 4 Special-Issue rounds (Hellfire venom, Kraken AP, Dragonfire burst, Vengeance shock) dealing **`+30%` vs Xenos & Bosses** | 5-round Special-Issue salvo | Hive Tyrant or Necron Overlord |
| **Black Legion** | Despoiler Rift Cleave | 12.0s | Tears a warp rift at cursor pulling non-bosses inward, converges 5 obsidian talon blades, then collapses in a high-AP singularity | 7 obsidian talon blades + larger collapse | 4 Terra Falls Commanders or all 9 campaign records |
| **Blood Ravens** | Librarius Forewarning | 10.0s | Scry wave marks foes for 6s (`+18%` dmg taken, `+20%` crit) and immediately drops 3 precision relic beams onto highest-HP targets | 4 relic beams + wider scry wave | Any Defence Front or Hardmode |
| **Carcharodons** | Void Shark Ambush | 9.5s | Silent void lunge snapping serrated jaws shut with bleed; **executes targets below 45% HP with guaranteed crits & `+50%` damage** | `+16%` snap radius & stronger execution | Hive Defence or Queen Bee / Hardmode |

---

## 7. Normal Acquisition & Progression

Everything is earnable through normal survival and campaign progression at the **Imperial Forge** (crafted at a Work Bench from `10 Iron/Lead Bars + 15 Stone + 4 Torches`; also functions as a Furnace and Anvil):

1. **Early Alloy**: Hunt nighttime Chaos raiders outside towns for *Warp-Touched Ceramite* to smelt **Ceramite Bars** (2 per craft: `3 Warp-Touched Ceramite + 2 Iron/Lead Bars`, or `2 Iron/Lead Bars + 1 Demonite/Crimtane Bar + 1 Obsidian`).
2. **Power Armor & Core Arms**:
   - **Astartes Power Armor**: Helmet (`12 Ceramite + 4 Glass`), Breastplate (`18 Ceramite + 4 Hellstone` or `20 Ceramite + 4 Warp Essence`), Greaves (`14 Ceramite`). Equipping all 3 activates Jump Jets, thruster maneuvers, and the 6 starter Legion Arts.
   - **Chainsword / Eviscerator / Bolter**: Forged from Ceramite Bars and standard progression materials (`.75 Bolt Rounds ×50`: `1 Ceramite Bar + 2 Torches` or `50 Musket Balls + 1 Warp-Touched Ceramite`).
3. **Three Defence Fronts & Support Gear**:
   - **Hive Lure** (Jungle/night Tyranids) → awards `5 Hive Synapses` → craft **Dreadnought Core**, **Thunderwing Beacon**, and the Hive Tyrant summon.
   - **Tomb Key** (Desert/underground *Necrodermis Shards*) → awards `5 Dynasty Sigils` → craft **Orbital Designator** (with a Rift Seal) and the Necron Overlord summon.
   - **Warp Beacon** (night *Warp Essence*) → awards `8 Rift Seals` plus Wave-3 specialist parts (*Blight Cells* from Plague Marines forge the **Thunder Hammer**; all four specialist parts craft the four Daemon Commander summons).
   - **Resupply Flare** is available early (`4 Ceramite Bars + 6 Torches + 1 Fallen Star`).
4. **Commanders & Endgame**:
   - Defeat **Hive Tyrant** and **Necron Overlord** for *Tyrant Talons* and *Crown Shards* to craft the **Imperial Knight Core** (with Rift Seals and Ceramite Bars).
   - Upgrade each Astartes Power Armor piece with Commander trophies, Ceramite Bars, and Necrodermis Shards into **Terminator Armor** (Iron Halo + empowered Legion Arts), complete all 9 campaign records, and unlock the remaining Legions along the way.

---

## 8. Multiplayer Rules, Limits & Comfort Settings

### Multiplayer Support & Restrictions
- **Version match**: The host/dedicated server and all clients must run the exact same mod version.
- **Co-op** — Play all three defenses and six boss fights together with Power Armor, weapons, Walkers, support, and Legion Arts. Each additional nearby defender adds two slots per wave, up to four players. Eligible defenders near the beacon earn individual rewards. The team shares boss drops.
- **Progress and timers** — The server checks armor, Art activation, and support cooldowns. Your character saves Legion unlocks and mastery. During the same server session, the server also merges records by character name. Use distinct character names and play with people you trust.
- **Disabled in Multiplayer**: The **`O` Debug Panel**, `/wh40k wrath`, `/wh40k ui`, `/wh40k kit`, `/wh40k spawn`, `/wh40k god`, `/wh40k fly`, Proving Ground drills, `/legion unlock|cd|set|rank|cast`, and the 4 debug buttons inside the `K` Codex are **strictly single-player only**.
- **Commands available in Multiplayer**: `/wh40k guide`, `/wh40k help`, `/legion ui`, `/legion status`, and `/legion list`.

### Comfort & Visual Options
Open **Mod Configuration → Terra Falls | Display** anytime to adjust client-side visuals without affecting multiplayer sync:
- **Camera shake** (`0–100`, default `65`): Set to `0` to disable screen shake completely.
- **Reduce flashes**: Significantly reduces particle counts, additive glows, and orbital ambient brightness pulses.
- **Battle skies / Campaign tips / Boss attack cues**: Independently toggleable.
