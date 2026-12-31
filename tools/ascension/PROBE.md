# AtlasCheck QA specification
Work only in assigned *.cs file under tools/ascension/AtlasCheck, NOT in Warhammer40kMod or any other files. Write integration tests for actual mod, no builds, no runs, no external assets, no screenshots except calls to Still as below, no shell OS control. Parent provides launcher, builds and runs in disposable private SP copies of WrathField. Tools not shipped. tModLoader C#12. Read production/Ascension/BRIEF.md and relevant .cs sources. Use public APIs for gameplay checks. The only exception for reflection is the isolated ConvoyCollisionLab test, which exercises hit predicates in a disposable third-stage setup. Keep this code out of the mod and release archives. Use real public API, player controls, legal NPC strikes, movement helpers, log all test aids; avoid pretending fixture preparation equals natural full playthrough. Clear reports on failures. Don't use unavailable or undocumented symbols.
```
namespace AtlasCheck;
public sealed partial class Check : ModSystem
{
 // You implement ONE private System.Collections.Generic.IEnumerable<int> method named in assignment. yield return 1 to wait one game tick. Called from PreUpdatePlayers. End by yield break or end iterator. No check when paused.
 // Parent supplies members, NO need to add Load/guard/Mod class etc.
 // Player P => Main.LocalPlayer;    int Tick;   string Mode;   int Offset, Limit; // optional positive bounds i>=Offset && i<Offset+Limit
 // Checkpoint(string name,bool pass,string detail="")    // records success/failure, continues
 // Log(string name,object details)   // details JSON serializable, avoid cycles
 // Still(string name)   // enqueues png next draw, safe English file names
 // Move(Vector2 feet)  // Bottom and velocity and fallStart reset with teleport if far
 // Gear(int slot,int type,int stack=1)  // overwrites P.inventory[slot] in isolated saves
 // Equip(int f) // full new armor on P.armor 0..2
 // bool Strike(NPC n,int damage=4000)  // real attack from P if allowed, not forced death
 // OpenField() returns Vector2 feet of disposable flat arena in private world
 // ClearFoes() non-boss ordinary hostile vanilla mobs only, combat minions untouched
 // Parent sets P to 500 life, max mana, restores HP and mana every tick, prevents death via probe, suppresses natural hostile spawns unless you request otherwise. Production Conquest.Clean(P) remains true, no debug APIs. Fresh new world with all 5 sites auto-generated unless absent (report and abort if absent). Parent harness logs aids and ensures safe test environment.
}
```
Separate adjacent actions by a few ticks where needed. Test code may be assembled during development of mod (some classes under construction); use stable public APIs. Report runtime and mechanism assumptions.
