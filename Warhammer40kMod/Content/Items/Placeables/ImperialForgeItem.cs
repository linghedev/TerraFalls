using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Placeables;

public class ImperialForgeItem : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<ImperialForge>());
        Item.width = 36;
        Item.height = 28;
        Item.value = Item.sellPrice(silver: 25);
        Item.rare = ItemRarityID.Blue;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddIngredient(ItemID.StoneBlock, 15)
            .AddIngredient(ItemID.Torch, 4)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}
