using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Tiles;

namespace FieldTest;

// Export the live registry, including substitutions provided by recipe groups.
// A drop from a boss add or a test spawn is not a loot source in the campaign.
public sealed partial class Lab
{
    private static string Id(int type) => ItemLoader.GetItem(type)?.Name ?? "Terraria." + ItemID.Search.GetName(type);

    private static object Ingredient(Recipe r,Item item)
    {
        var substitute = RecipeGroup.recipeGroups
            .Where(g=>r.AcceptsGroup(g.Key) && g.Value.ContainsItem(item.type))
            .SelectMany(g=>g.Value.ValidItems).Append(item.type).Distinct().Order().ToArray();
        return new {key=Id(item.type),count=item.stack,choices=substitute.Select(t=>
            new {key=Id(t),name=Lang.GetItemNameValue(t)}).ToArray()};
    }

    private static object[] Drops(IEnumerable<IItemDropRule> rules)
    {
        List<DropRateInfo> drops=new();
        foreach(var rule in rules)
            rule.ReportDroprates(drops,new DropRateInfoChainFeed(1));
        return drops.Where(d=>d.dropRate>0).Select(d=>(object)new {
            key=Id(d.itemId),name=Lang.GetItemNameValue(d.itemId),min=d.stackMin,max=d.stackMax,
            chance=Math.Round(d.dropRate,6),conditional=d.conditions?.Count>0
        }).ToArray();
    }

    private void Catalog(ModItem[] items,ModNPC[] npcs,List<Recipe> recipes)
    {
        int forge=ModContent.TileType<ImperialForge>();
        Require(recipes.All(r=>r.requiredTile.Count==1 && (r.requiredTile[0]==TileID.WorkBenches ||
            r.requiredTile[0]==forge)), "Unexpected station");
        var data=new
        {
            language=Language.ActiveCulture.Name,
            version=ModLoader.GetMod("Warhammer40kMod").Version.ToString(),
            items=items.OrderBy(i=>i.Name,StringComparer.Ordinal).Select(i=>new {
                key=i.Name,name=i.DisplayName.Value,texture=i.Texture,crate=Drops(Main.ItemDropsDB.GetRulesForItemID(i.Type))
            }).ToArray(),
            actors=npcs.OrderBy(n=>n.Name,StringComparer.Ordinal).Select(n=>new {
                key=n.Name,name=n.DisplayName.Value,boss=n.NPC.boss,
                drops=Drops(Main.ItemDropsDB.GetRulesForNPCID(n.Type,false))
            }).ToArray(),
            recipes=recipes.Select(r=>new {
                key=Id(r.createItem.type),count=r.createItem.stack,
                station=r.requiredTile[0]==forge?"ImperialForgeItem":"Terraria.WorkBench",
                ingredients=r.requiredItem.Select(i=>Ingredient(r,i)).ToArray()
            }).ToArray()
        };
        File.WriteAllText(Path.Combine(folder,"catalog.json"),JsonSerializer.Serialize(data,
            new JsonSerializerOptions { WriteIndented=true }));
    }
}
