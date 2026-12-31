using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Weapons;

public class Chainsword : ModItem
{
    private const int BaseUseTime = 18;
    private const float LeftUseMultiplier = (16f + 0.05f) / BaseUseTime;
    private const float RightUseMultiplier = (10f + 0.05f) / BaseUseTime;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 38;
        Item.DamageType = DamageClass.Melee;
        Item.width = 50;
        Item.height = 50;
        Item.useTime = BaseUseTime;
        Item.useAnimation = BaseUseTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 5.5f;
        Item.value = Item.sellPrice(gold: 1, silver: 10);
        Item.rare = ItemRarityID.Green;
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.ArmorPenetration = 5;
        Item.shoot = ModContent.ProjectileType<ChainswordSlash>();
        Item.shootSpeed = 1f;
    }

    public override bool MeleePrefix() => true;

    public override bool AltFunctionUse(Player player) => true;

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? RightUseMultiplier : LeftUseMultiplier;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? RightUseMultiplier : LeftUseMultiplier;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ChainswordSawProjectile>()] > 0 ||
            player.ownedProjectileCounts[ModContent.ProjectileType<ChainswordSlash>()] > 0)
            return false;

        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            int sawDamage = Math.Max(1, (int)(damage * 0.42f));
            Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<ChainswordSawProjectile>(), sawDamage, knockback * 0.25f, player.whoAmI, 0f);
            return false;
        }

        var arsenal = player.GetModPlayer<ArsenalState>();
        int heatTier = arsenal.ChainHeatTier;
        int step = arsenal.ConsumeComboStep(allowRipperFinisher: true, out bool ripperEmpowered);
        int stepCode = ripperEmpowered ? 3 : step;

        float baseDur = stepCode switch
        {
            1 => 15f,
            2 => 22f,
            3 => 21f,
            _ => 17f
        };
        float prefixScale = Math.Clamp(Item.useAnimation / (float)BaseUseTime, 0.5f, 1.5f);
        float speedScale = Math.Max(0.55f, player.GetTotalAttackSpeed(DamageClass.Melee));
        int duration = Math.Clamp((int)MathF.Round(baseDur * prefixScale / speedScale), 10, 30);

        float dmgMult = stepCode switch
        {
            1 => 1.08f,
            2 => 1.38f,
            3 => 1.65f,
            _ => 1.00f
        };
        if (heatTier == 2 && !ripperEmpowered)
            dmgMult *= 1.15f;

        float kbMult = stepCode switch
        {
            2 => 1.35f,
            3 => 1.50f,
            _ => 1.00f
        };

        int finalDamage = Math.Max(1, (int)(damage * dmgMult));
        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            dir,
            ModContent.ProjectileType<ChainswordSlash>(),
            finalDamage,
            knockback * kbMult,
            player.whoAmI,
            stepCode,
            heatTier,
            duration
        );
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddRecipeGroup(RecipeGroupID.IronBar, 6)
            .AddIngredient(ItemID.Chain, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}
