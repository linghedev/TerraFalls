using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Relics;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Support;

public sealed class DropFlare : FieldToken
{
    public override Order Command => Order.Supply;
    public override void SetDefaults() { base.SetDefaults(); Item.width=36; Item.height=24; }
    public override void AddRecipes() => CreateRecipe().AddIngredient<CeramiteBar>(4).AddIngredient(ItemID.Torch,6)
        .AddIngredient(ItemID.FallenStar,1).AddTile<ImperialForge>().Register();
}

public sealed class AirstrikePod : FieldToken
{
    public override Order Command => Order.Airstrike;
    public override void SetDefaults() { base.SetDefaults(); Item.width=52; Item.height=30; }
    public override void AddRecipes() => CreateRecipe().AddIngredient<HiveSynapse>(1)
        .AddIngredient<CeramiteBar>(7).AddIngredient<BoltRound>(40).AddTile<ImperialForge>().Register();
}

public sealed class OrbitalTargeter : FieldToken
{
    public override Order Command => Order.Orbital;
    public override void SetDefaults() { base.SetDefaults(); Item.width=44; Item.height=30; Item.rare=ItemRarityID.Pink; }
    public override void AddRecipes() => CreateRecipe().AddIngredient<DynastySigil>(2).AddIngredient<RiftSeal>(1)
        .AddIngredient<NecrodermisShard>(6).AddIngredient(ItemID.FallenStar,4).AddTile<ImperialForge>().Register();
}

public sealed class DreadnoughtCore : FieldToken
{
    public override Order Command => Order.Dreadnought;
    public override void AddRecipes() => CreateRecipe().AddIngredient<HiveSynapse>(2).AddIngredient<TyranidChitin>(5)
        .AddIngredient<CeramiteBar>(10).AddRecipeGroup(RecipeGroupID.IronBar,8).AddTile<ImperialForge>().Register();
}

public sealed class KnightCore : FieldToken
{
    public override Order Command => Order.Knight;
    public override void SetDefaults() { base.SetDefaults(); Item.rare = ItemRarityID.Lime; }
    public override void AddRecipes() => CreateRecipe().AddIngredient<TyrantFang>().AddIngredient<CrownShard>()
        .AddIngredient<RiftSeal>(2).AddIngredient<CeramiteBar>(16).AddTile<ImperialForge>().Register();
}

public sealed class SupplyCrate : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 5;
    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 28;
        Item.rare = ItemRarityID.Blue;
        Item.maxStack = Item.CommonMaxStack;
    }
    public override bool CanRightClick() => true;
    public override void ModifyItemLoot(ItemLoot loot)
    {
        loot.Add(ItemDropRule.Common(ModContent.ItemType<BoltRound>(),1,65,90));
        loot.Add(ItemDropRule.Common(ItemID.HealingPotion,1,2,2));
        loot.Add(ItemDropRule.Common(ItemID.ManaPotion,1,2,2));
    }
}
