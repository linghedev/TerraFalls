# Atlas split

Parent owns content/data callbacks and assigning hotkey, command. Neon owns responsive, beautifully crafted visual presentation and UX ("Atlas" module with localization). Page model supplied by parent, do not implement it:
```
namespace Warhammer40kMod.Common.Ascension;
public sealed record AtlasChoice(string Label, string Hint, System.Action Run, bool Close = false, bool Enabled = true);
public sealed record AtlasCard(string Title, string Kicker, string Description, string Objective, Color Accent, int[] Items, AtlasChoice[] Actions, bool Completed, int Badge);
public static class AtlasIndex {
 public static int Tabs => 7;
 public static string Tab(int tab); // localized
 public static int Count(int tab);
 public static AtlasCard Card(Player p,int tab,int index);
 public static string Title(int tab,int index); // for list
 public static bool Complete(Player p,int tab,int index);
}
```
Tab indices 0 overview,1 sites,2 factions,3 warfronts,4 growth,5 endgame,6 weapon compendium. Up to 94 records, most 5-10. Badge is faction index or -1, original high craft decorative medal optional. Items int[] contains 0..4 actual ModItem type IDs to preview (honor custom inventory drawing via ItemSlot.DrawItemIcon or enclosed similar); actions 0..6, show tooltips, Enabled dims/gates. Kicker 30 char max, Title up to 42 English/22 Chinese, Description up to 170 English chars, Objective up to 180 English, can show additional interaction details via hover. Tabs short max 12 English. Need clear navigation on 800x600 at 100%, 1280x720, 1920x1080 at 125%, min logical width 620; use paging or contextual. Efficient, don't build all 94 per frame. Dynamic current status. Always safe clicks, close and key handoff, use existing KeyLabels where relevant. Implement your own public sealed class WarAtlas : ModSystem with [Autoload(Side=ModSide.Client)] and static public bool Visible {get;} + public static void Open(int tab=0,int index=0), Toggle(), Close(). Invoke proper closures, block clicks behind panel, allow gameplay away, coordinate other UIs (parent patches other panels to close yours). Provide controller/keyboard (arrows/enter acceptable) and mouse. See Common/UI/ManualSystem, ChapterPages for existing styling. Strong graphical hierarchy in muted dark navy, engraved metal gothic gold arches & columned rail, illuminated faction crests, crisp aligned typography. Parent owns /tf, hotkey, welcome and data.
