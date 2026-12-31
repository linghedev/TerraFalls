using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Weapons;

public class Eviscerator : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 64;
        Item.DamageType = DamageClass.Melee;
        Item.width = Item.height = 68;
        Item.useTime = Item.useAnimation = 26;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.knockBack = 7.5f;
        Item.value = Item.sellPrice(gold: 2, silver: 60);
        Item.rare = ItemRarityID.Orange;
        Item.autoReuse = false;
        Item.ArmorPenetration = 10;
        Item.noUseGraphic = Item.noMelee = true;
        Item.shoot = ModContent.ProjectileType<GreatCleave>();
        Item.shootSpeed = 1;
    }

    public override bool MeleePrefix() => true;

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player) =>
        player.ownedProjectileCounts[ModContent.ProjectileType<ChainswordSawProjectile>()] == 0 &&
        player.ownedProjectileCounts[ModContent.ProjectileType<GreatCleave>()] == 0;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        bool saw = player.altFunctionUse == 2;
        var arsenal = player.GetModPlayer<ArsenalState>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (saw)
        {
            Projectile.NewProjectile(source, player.MountedCenter, dir,
                ModContent.ProjectileType<ChainswordSawProjectile>(),
                (int)(damage * .45f), knockback * .35f, player.whoAmI, 1f);
        }
        else
        {
            Projectile.NewProjectile(source, player.MountedCenter, dir,
                ModContent.ProjectileType<GreatCleave>(),
                damage, knockback, player.whoAmI, 0f, 0f, arsenal.ChainHeatTier);
        }
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<Chainsword>().AddIngredient<CeramiteBar>(12)
            .AddIngredient<TyranidChitin>(8).AddIngredient(ItemID.Chain, 10).AddTile<ImperialForge>().Register();
        CreateRecipe().AddIngredient<Chainsword>().AddIngredient<CeramiteBar>(12)
            .AddIngredient(ItemID.HellstoneBar, 10).AddIngredient(ItemID.Chain, 10).AddTile<ImperialForge>().Register();
    }
}
