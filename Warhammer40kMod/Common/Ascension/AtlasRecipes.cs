using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Tiles;
using Warhammer40kMod.Content.Items.Placeables;

namespace Warhammer40kMod.Common.Ascension;

// Index mod recipes once, after recipe registration. Resolve localized strings at
// use time so changing language never leaves the previous language in the atlas.
public sealed class AtlasRecipes : ModSystem
{
    private readonly Dictionary<int,List<Recipe>> _byOutput = new();
    public override void PostAddRecipes()
    {
        _byOutput.Clear();
        if (Main.dedServ) return;
        for (int i=0;i<Recipe.numRecipes;i++)
        {
            var recipe=Main.recipe[i];
            if (recipe.Mod!=Mod || recipe.createItem.IsAir) continue;
            int id=recipe.createItem.type;
            if (!_byOutput.TryGetValue(id,out var list)) _byOutput.Add(id,list=new());
            list.Add(recipe);
        }
    }

    public override void Unload()=>_byOutput.Clear();

    internal static string Describe(int id,string fallback)
    {
        if (!ModContent.GetInstance<AtlasRecipes>()._byOutput.TryGetValue(id,out var recipes)) return fallback;
        List<string> lines=new();
        foreach (var r in recipes)
        {
            if (r.Disabled) continue;
            string station=r.requiredTile.Contains(ModContent.TileType<ImperialForge>())
                ? Lang.GetItemNameValue(ModContent.ItemType<ImperialForgeItem>())
                : r.requiredTile.Contains(TileID.Anvils) ? AtlasIndex.T("Anvil") : "";
            var parts=new List<string>();
            if (station.Length>0) parts.Add(station);
            foreach (var ingredient in r.requiredItem)
            {
                if (ingredient.IsAir) continue;
                string name=Lang.GetItemNameValue(ingredient.type);
                foreach (int groupId in r.acceptedGroups)
                {
                    var group=RecipeGroup.recipeGroups[groupId];
                    if (!group.ValidItems.Contains(ingredient.type)) continue;
                    name=group.ValidItems.Count<=6
                        ? string.Join(" / ",group.ValidItems.OrderBy(t=>t).Select(t=>Lang.GetItemNameValue(t)))
                        : group.GetText();
                    break;
                }
                parts.Add(name+" ×"+ingredient.stack);
            }
            foreach (var condition in r.Conditions)
                parts.Add(condition.Description.Value);
            if (parts.Count>0) lines.Add(string.Join(" · ",parts));
        }
        return lines.Count>0?string.Join("\n"+AtlasIndex.T("Alternative")+" ",lines):fallback;
    }
}
