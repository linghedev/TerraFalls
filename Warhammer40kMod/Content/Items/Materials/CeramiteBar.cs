using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Materials;

public class CeramiteBar : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 25;
        ItemID.Sets.SortingPriorityMaterials[Type] = 65;
    }

    public override void SetDefaults()
    {
        Item.width = 30;
        Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.sellPrice(silver: 22);
        Item.rare = ItemRarityID.Green;
    }

    public override void AddRecipes()
    {
        // Route 1: Purify Warp-Touched Ceramite dropped by Chaos Space Marines
        CreateRecipe(2)
            .AddIngredient<CeramiteScrap>(3)
            .AddRecipeGroup(RecipeGroupID.IronBar, 2)
            .AddTile<ImperialForge>()
            .Register();

        // Route 2: Forge directly from vanilla ores for reliable crafting progression
        CreateRecipe(2)
            .AddRecipeGroup(RecipeGroupID.IronBar, 2)
            .AddRecipeGroup(WarhammerRecipeSystem.EvilBarGroup, 1)
            .AddIngredient(ItemID.Obsidian, 1)
            .AddTile<ImperialForge>()
            .Register();
    }
}
