using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Content.Items.Relics;

public sealed class FieldManual : FieldToken
{
    public override Order Command => Order.Dusk;
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width=30;
        Item.height=32;
        Item.rare=ItemRarityID.Blue;
        Item.value=0;
        Item.useAnimation=Item.useTime=18;
        Item.UseSound = SoundID.MenuOpen;
    }

    public override bool AltFunctionUse(Player player) => true;
    public override bool? UseItem(Player player)
    {
        if (player.altFunctionUse==2) return base.UseItem(player);
        if (player.whoAmI==Main.myPlayer && !Main.dedServ) ModContent.GetInstance<ManualSystem>().Toggle();
        return true;
    }

    public override void AddRecipes() => CreateRecipe().AddRecipeGroup(RecipeGroupID.Wood,5)
        .AddIngredient(ItemID.Torch).AddTile(TileID.WorkBenches).Register();
}

public sealed class WelcomeKit : ModPlayer
{
    public override IEnumerable<Item> AddStartingItems(bool mediumCoreDeath)
    {
        if (!mediumCoreDeath) yield return new Item(ModContent.ItemType<FieldManual>());
    }
}
