using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Ammo;

public class BoltRound : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 99;
    }

    public override void SetDefaults()
    {
        Item.damage = 12;
        Item.DamageType = DamageClass.Ranged;
        Item.width = 14;
        Item.height = 18;
        Item.maxStack = Item.CommonMaxStack;
        Item.consumable = true;
        Item.knockBack = 3.5f;
        Item.value = Item.sellPrice(copper: 18);
        Item.rare = ItemRarityID.Blue;
        Item.shoot = ModContent.ProjectileType<BoltProjectile>();
        Item.shootSpeed = 12f;
        Item.ammo = Type;
    }

    public override void AddRecipes()
    {
        // Accessible pre-Arms Dealer recipe
        CreateRecipe(50)
            .AddIngredient<CeramiteBar>(1)
            .AddIngredient(ItemID.Torch, 2)
            .AddTile<ImperialForge>()
            .Register();

        // Standard conversion from Musket Balls + Ceramite Scrap
        CreateRecipe(50)
            .AddIngredient(ItemID.MusketBall, 50)
            .AddIngredient<CeramiteScrap>(1)
            .AddTile<ImperialForge>()
            .Register();
    }
}
