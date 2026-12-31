# Terra Falls 2.0.0 · Three Fronts

[2.0 War Atlas and progression](Ascension-en.md) · [Factions and Arsenal](Collection-en.md) · [Battles and bosses](Battles-en.md)

[中文](ThreeFronts-zh.md) · [Starting a character](Play-en.md) · [Recipes and loot tables](Crafting-en-US.md) · [Armor, Legion arts and walkers](EmperorsWrath-en.md)

Type **`/wh40k fronts`** to open the Fronts tab of the Terra Field Manual. It shows two world victories and the current character’s progress on 24 oaths. The Record tab still tracks the three original defenses and six boss battles. You can play the three fronts in any order.

| Front | How to start | First objective |
| --- | --- | --- |
| A · The Warp Descends | Right-click with a Shifting Eye on open ground at the surface | Align a mirror with the gaze, then dodge sideways when the lines turn red |
| B · Emperor’s Wrath | Equip a full Astartes or Terminator set and press K | Select an unlocked Legion and read its oath. G activates its combat art |
| C · Hivefall | Right-click with a Brood Fang on open ground at the surface | Protect the guns, then press V to board a Knight when the tyrant breaks through |

**For a quick look**, use a spare single-player character. Press the letter O and choose Fronts or Wrath. The gear from `/wh40k b` stays with your character. It equips the armor if all three armor slots are empty and you own none of the pieces. Otherwise, equip all three pieces from your inventory. Chapter drills give no permanent victory credit or formal drops.

| Command | Action |
| --- | --- |
| `/wh40k a`, `/wh40k c` | Start a surface drill. Repeat during the opening to skip to the siege |
| `/wh40k b` | Receive an armor, weapon, walker and support kit. Make room in your pack first. Existing gear is preserved |
| `/wh40k ride` | Request a Knight during the breach or duel in a Hivefall drill |
| `/wh40k stop` | End the proving ground or the current chapter drill |
| `/wh40k legion trial`, `/wh40k legion end` | Start or end a temporary preview of all 24 Legions |
| `/wh40k guide`, `/wh40k fronts` | Toggle the Field Manual or jump directly to Fronts. Both commands also work in multiplayer |

## A · The Warp Descends

Combine 2 Rift Seals, 1 Rune Plate and 3 Warp Essence at an Imperial Forge for a reusable **Shifting Eye** (`ShiftingEye`). Left-click for the classic Lord of Change duel. Right-click for the chapter.

1. **Watch the clock tower.** A short projection shows the three items you are wearing. Over the 14-second opening, the eye tracks the party and turns toward the belfry. The night sky appears even in daylight. The actual world clock keeps running.
2. **Repel the advance.** Defeat 10 marked enemies when playing alone. You get six seconds to prepare for the Lord of Change, with about 1.42 times its usual health.
3. **Line up the mirror.** The eye tracks its target for 1.2 seconds. Move the beam onto a mirror. Once the lines turn red, dodge out during the 0.8-second lock. The column is 60 pixels wide and deals damage for 14 ticks. The eye rotates through nearby players in co-op.
4. **Punish the opening.** The shattered mirror reflects the beam at the boss and clears its crossfire. The boss is stunned for 2.5 seconds and takes 75% more damage. Spend a charged hammer strike, riposte or Legion art here.

The tower rebuilds after victory. Collect **one shared Vigil Prism** (`VigilPrism`) at the rally point. Right-click to place up to two floating mirrors. Fire through them with left-click. Give both mirrors a clear line of sight to relay the beam. Damage to the same enemy is capped per shot.

## B · Emperor’s Wrath

Build an Imperial Forge at a work bench with 10 iron or lead bars, 15 stone and 4 torches. In power armor, double-tap a direction to dash. Hold Down and press Jump in the air to dive. Try holding right-click to saw with a Chainsword. At 60 heat, release and left-click for the finisher.

### Parry, riposte and evade

These timings use 60 updates per second. Wear a full set and dismount first. You can rebind or clear the keys in Controls.

| Action | Astartes | Terminator | How it works |
| --- | --- | --- | --- |
| X · Parry | 14 ticks, 0.60s recovery on success | 16 ticks, about 0.73s recovery on success | Tap just before a hit to refund 0.4s of evade cooldown and preserve the Iron Halo |
| Missed parry | 20 ticks of guard break, 1.6s cooldown | 24 ticks of guard break, 2s cooldown | During guard break you move 12% slower, take 20% more damage and cannot parry or evade |
| Melee riposte | 2s to land a guaranteed crit with +55% damage and +18 armor penetration | 2.25s for +70% damage and +28 penetration | One hit consumes it. Melee projectiles must connect within 15 tiles. Arts and jet shock waves will not use the charge |
| Direction + Z · Evade | 8 ticks of movement, 6 active, 1.2s cooldown | 7 ticks of movement, 5 active, 1.6s cooldown | Eight directions, or forward without an input. Solid blocks stop you. Starting directly against a wall costs no cooldown |

Parrying leaves the projectile in play for other players. Evading protects you against one glancing hit and does not grant a riposte. PvP and unavoidable self-damage cannot be parried.

### All 24 Legion oaths

Open the Codex with **K**. Select a permanently unlocked Legion, wear its required full power armor set and fight outside your walker. Honors persist on the character. Only the selected Legion contributes its trait. Switching Legions clears the previous temporary effects.

**Your first Oath Glaive** (`OathGlaive`) requires one fulfilled oath. For example, select the Ultramarines and win a formal defense in power armor. Combine 1 Power Sword (`PowerSword`), 8 Ceramite Bars (`CeramiteBar`) and 4 Warp Essence (`WarpEssence`) at the Imperial Forge. Left-click for a cleave followed by a thrust. Right-click to throw. Right-click again to recall early. After a full throw or an enemy hit, catch it with the weapon selected and left-click within 2.5 seconds to release a golden crescent.

| Legion | Field Oath Objective | Target | Exclusive Trait | Active While Armored & Selected |
| --- | --- | --- | --- | --- |
| **Dark Angels** | Slay foes with Plasma Gun or Dark Angels Art | 12 | Plasma Consecration | -20% plasma heat, +35% cooling, +8 ranged pen & +8% crit |
| **White Scars** | Slay foes at high speed, Thruster Dash, or Gale Rush | 14 | Chogorian Gale | +14% move speed, sharper acceleration, +10% damage at high speed |
| **Space Wolves** | Within 11 tiles, slay foes hit by Frostburn, bleed or your Legion art | 14 | Heart of Fenris | +12% melee speed, melee inflicts Frostburn, close kills heal 4 HP |
| **Imperial Fists** | Intercept hostile projectiles with Phalanx Bastion | 15 | Praetorian Bastion | +10 defense, +6% endurance, no knockback, +10% grounded damage |
| **Blood Angels** | Slay foes while airborne, with Dive-Slam, or Sanguinary Descent | 12 | Sanguinary Alacrity | +12% melee dmg, stronger leap, +8% air melee crit, melee kill regen |
| **Iron Hands** | Slay tough/armored/Necron foes at >=50% HP or under Servo-Aegis | 10 | Bionic Calculus | +8 defense, +6% endurance, +10% damage & +12 armor pen at >=60% HP |
| **Ultramarines** | Win 1 real Front Defense battle while armored | 1 | Codex Astartes Mastery | +7% damage, +6% crit, +8% speed, -8% Legion Art cooldown |
| **Salamanders** | Slay burning or oiled foes | 16 | Promethean Tempering | +6 defense, burn immune, attacks ignite & +10% dmg vs burning |
| **Raven Guard** | Score critical kills or kills during Shadowstep Blitz | 14 | Wraith-Slip Precision | -350 aggro, +10% crit, +10% speed, +12 pen & +8% crit damage |
| **Emperor's Children** | Slay foes in a row without taking damage (resets on hit) | 10 | Symphony of Perfection | +12% attack speed, +8% speed, +12% dmg & +6% crit at >=90% HP |
| **Iron Warriors** | Slay Ichor-broken foes or with Siege Barrage/Bolter/Thunder Hammer | 14 | Siegecraft Attrition | +14 armor pen, +10% ranged dmg, +6 def, +12% vs bosses/heavy armor |
| **Night Lords** | Slay foes at night or afflicted by Night Lords Terror | 14 | In Midnight Clad | +10% dmg & +8% crit at night/underground, +12% vs Terror/bleed/confused |
| **World Eaters** | Slay foes with Melee/Art while below 75% HP or Rampaging | 14 | Crimson Fervor | +10% melee speed, +10-24% melee dmg as HP drops, melee kills heal 3 HP |
| **Death Guard** | Slay poisoned, venomed, ichor, or cursed-flame foes | 16 | Disgustingly Resilient | poison/venom immune, +8% endurance, +3 regen, +10% vs blighted |
| **Thousand Sons** | Slay foes with Magic weapons or Kinesis Phantom Blades | 16 | Corvidae Arcana | +12% magic damage, +40 max mana, -12% mana cost, faster mana regen |
| **Sons of Horus** | Speartip points: 300+ HP elite +1, real Boss +4 | 8 | Speartip Command | +12 armor pen, +8% crit, +12% damage vs bosses & 300+ HP elites |
| **Word Bearers** | Slay foes under Dark Litany, Shadowflame, or Cursed Inferno | 12 | Covenant of Ruin | +10% magic & +5% all dmg; killing debuffed foes grants +8% crit & +12% speed |
| **Alpha Legion** | Slay foes from 22+ tiles away or with Hydra Decoys | 14 | Ghost Protocol | -400 aggro, +8% ranged dmg/crit, +12% damage at 20+ tiles |
| **Black Templars** | Slay foes with Imperial melee weapons or during Crusader's Vow | 14 | Accept Any Challenge | +12% melee dmg, +8% speed, no KB/confused, +8 def holding melee |
| **Grey Knights** | Banish Chaos Marines, Warbands, or Daemon foes | 15 | Aegis of Titan | +8% endurance, immune to chaos debuffs, +12% dmg vs Chaos/Daemons/Bosses |
| **Deathwatch** | Purge Tyranid, Necron, or Xenos foes | 15 | Special-Issue Mastery | +10 armor pen, +8% ranged crit, +14% dmg vs Xenos & Bosses |
| **Black Legion** | Claim triumphs: slay a real Boss or win a real Front Defense | 2 | Mark of the Despoiler | +10% all damage, +12 armor pen, +6% crit, +5% endurance |
| **Blood Ravens** | Slay Prescience-marked foes or score Magic/Ranged crit kills | 12 | Foreknowledge | +10% crit, +8% magic/ranged dmg, +10% damage vs marked or debuffed foes |
| **Carcharodons** | Execute bleeding or <=50% HP foes with Melee or Void Shark Ambush | 14 | Void Apex Predator | +10 armor pen, melee inflicts Chainsaw Bleed, +15% dmg vs <=50% HP foes |

Debug spawns, statues, dummies, critters and boss minions give no oath credit. Trials, drills, debug flight, god mode and time lock pause progress. A debug heal pauses it for 30 seconds. Resetting an active art cooldown pauses progress for the remaining cooldown plus two seconds. The Codex shows the pause. Damage or death resets the Emperor’s Children streak until completed.

## C · Hivefall

Forge a reusable **Brood Fang** (`BroodFang`) from 2 Hive Synapses and 6 Tyranid Chitin at an Imperial Forge. Left-click for the original Hive Tyrant fight or right-click for the chapter.

1. **Hold both flanks.** The ship darkens the sky, infestation spreads and the guns rise over ten seconds. Defeat 15 marked enemies when playing solo. Turrets fire at enemies in sight. Stand within about six tiles of a damaged gun to repair it. Destroyed guns cannot be repaired. Losing both during the siege ends the attempt.
2. **Watch your footing.** A crack warns of a burrowing swarm 1.2 seconds before eruption. Move clear of the spike volley. The tyrant’s six-second entrance gives you time to call a Knight.
3. **Board your walker.** During the breach or duel, each player in the arena may press **V** once to call an Imperial Knight. Teammates need no Fang. A second right-click with the Fang also works. Use left-click for the cannon, right-click for the salvo, H to heal and V or Quick Mount to exit. Ejecting spends the loan. It leaves your personal core’s refit timer intact.
4. **Keep infestation down.** The tyrant is 1.5 times its usual size, with about 1.82 times its normal health. At 80% infestation it takes 20% less damage and the guns take additional wear. Kill nearby swarms to lower infestation before committing burst damage.

Collect **one shared Brood Mortar** (`BroodMortar`) at the rally point after a formal victory. Left-click to plant up to five spore pods on the ground or directly on enemies. Give them 0.6 seconds to ripen. Right-click to detonate the pods in order of distance from your cursor. Chaining at least three strengthens the final blast.

## Starting conditions, saves and multiplayer

- Leave about 20 tiles of open footing on either side, away from the edge of the world. End other defenses, boss encounters or drills first. After a formal victory in this world, the initiator can right-click the same item again during the opening to skip it.
- The siege lasts up to three minutes and the duel up to eight minutes. Add three siege targets per extra player, up to a four-player quota. When everyone moves farther than about 96 tiles from the center, the chapter clock pauses. Return within seven seconds or the encounter ends.
- The town, bell tower, infestation and guns are temporary scenery. They leave terrain, housing, chests, weather and world time intact. Turning off Battle Sky or reducing flashes and shake preserves essential combat warnings.
- End Legion Trial, god mode, test flight and time lock before a formal attempt. Turning on these aids, healing through the debug panel, changing the clock or forcing a cooldown reset mid-fight converts that encounter into a drill. Turning the aid off again will not restore the rewards.
- Front A and C clears belong to the world. Oaths, Legion unlocks and mastery belong to the character. An unfinished encounter, a borrowed Knight and a riposte window do not carry over on exit. Back up your player, world and old mod before upgrading. Restore the matched backups if you roll back.
- Use the same 2.0.0 package for the host, server and every player. Choose distinct character names. The server uses them to track loan use and session oath records. Debug tools and practice commands are single-player only.
