using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Armor;

[AutoloadEquip(EquipType.Body)]
public class AstartesBreastplate : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        if (!Main.dedServ)
        {
            ArmorIDs.Body.Sets.HidesTopSkin[Item.bodySlot] = true;
            ArmorIDs.Body.Sets.HidesArms[Item.bodySlot] = true;
            ArmorIDs.Body.Sets.showsShouldersWhileJumping[Item.bodySlot] = true;
        }
    }

    public override void SetDefaults()
    {
        Item.width = 30;
        Item.height = 24;
        Item.value = Item.sellPrice(gold: 1, silver: 80);
        Item.rare = ItemRarityID.Orange;
        Item.defense = 12;
    }

    public override void UpdateEquip(Player player)
    {
        player.GetModPlayer<global::Warhammer40kMod.Common.Players.PowerArmor>().EquippedBodySuit = global::Warhammer40kMod.Common.Players.PowerSuit.Astartes;
        player.noKnockback = true;
        player.GetDamage(DamageClass.Melee) += 0.08f;
        player.GetDamage(DamageClass.Ranged) += 0.08f;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(18)
            .AddIngredient(ItemID.HellstoneBar, 4)
            .AddTile<ImperialForge>()
            .Register();

        // Pre-Hellstone alternative using Chaos / Alien trophies
        CreateRecipe()
            .AddIngredient<CeramiteBar>(20)
            .AddIngredient<WarpEssence>(4)
            .AddTile<ImperialForge>()
            .Register();
    }
}
