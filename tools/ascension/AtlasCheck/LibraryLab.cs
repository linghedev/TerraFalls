using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

// Take data from tML's registered recipes in the selected language, including
// group substitutions and registered conditions. Never infer costs from damage.
public sealed partial class Check
{
    private void ExportLibrary(Recipe[] recipes)
    {
        const string root="Mods.Warhammer40kMod.";
        string Local(string key)=>Language.GetTextValue(root+key);
        string Stable(int id)=>ItemLoader.GetItem(id)?.Name??ItemID.Search.GetName(id);
        string Station(int tile)=>tile switch {
            TileID.WorkBenches=>"Workbench",TileID.Anvils=>"Anvil",
            _=>TileLoader.GetTile(tile)?.Name??TileID.Search.GetName(tile)
        };
        var formulae=recipes.Select(recipe=>new {
            key=Stable(recipe.createItem.type),
            label=Lang.GetItemNameValue(recipe.createItem.type),
            stack=recipe.createItem.stack,
            needs=recipe.requiredItem.Where(t=>!t.IsAir).Select(ing=>{
                var group=recipe.acceptedGroups.Select(g=>RecipeGroup.recipeGroups[g]).FirstOrDefault(g=>g.ValidItems.Contains(ing.type));
                return new {
                    key=Stable(ing.type),label=Lang.GetItemNameValue(ing.type),stack=ing.stack,
                    group=group?.GetText(),members=group!=null?
                        group.ValidItems.OrderBy(n=>n).Select(id=>Lang.GetItemNameValue(id)).ToArray():Array.Empty<string>()
                };
            }).ToArray(),
            stations=recipe.requiredTile.Select(Station).ToArray(),
            when=recipe.Conditions.Select(c=>c.Description.Value).ToArray(),
            disabled=recipe.Disabled
        }).ToArray();
        var arms=Enumerable.Range(0,AtlasIndex.Count(6)).Select(i=>{
            AtlasCard card=AtlasIndex.Card(P,6,i);
            int id=card.Items.Single();
            var item=ContentSamples.ItemsByType[id];
            return new {
                i, key=Stable(id), label=card.Title, controls=card.Description, route=card.Objective,
                damage=item.damage, mana=item.mana, damageClass=item.DamageType.DisplayName.Value
            };
        }).ToArray();
        var factions=Enumerable.Range(0,34).Select(i=>{
            var card=AtlasIndex.Card(P,2,i);
            return new {
                i,label=card.Title, post=card.Kicker, mission=card.Description,
                trial=Conquest.Status(3,P,i).Split(" — ")[0], tier=Mobilization.Tier(i),
                seal=arms[i].label,
                gear=card.Items.Take(3).Select(t=>Lang.GetItemNameValue(t)).ToArray(),
                armor=card.Items.Take(3).Sum(t=>ContentSamples.ItemsByType[t].defense),
                set=Local($"Items.SealHelm{i:00}.SetBonus")
            };
        }).ToArray();
        var missing=arms.Where(a=>a.i>=34&&a.i<94&&!a.route.Contains('×')).Select(a=>a.i).ToArray();
        Checkpoint("atlas-recipe-details",missing.Length==0,string.Join(",",missing));
        Checkpoint("atlas-roster",factions.Select(f=>f.label).Distinct().Count()==34 &&
            factions.Select(f=>f.trial).Distinct().Count()==34 && arms.Length==110 && arms.Select(a=>a.key).Distinct().Count()==110);
        Checkpoint("all-stations",formulae.All(f=>!f.disabled&&f.stations.All(s=>s is "Workbench" or "Anvil" or "ImperialForge")),
            string.Join(",",formulae.SelectMany(f=>f.stations).Distinct()));
        string data=JsonSerializer.Serialize(new {lang=Language.ActiveCulture.Name,arms,factions,recipes=formulae},
            new JsonSerializerOptions {WriteIndented=true});
        Checkpoint("library-keys",!data.Contains(root)&&!data.Contains("{0}"));
        File.WriteAllText(Path.Combine(_root,"library.json"),data);
    }
}
