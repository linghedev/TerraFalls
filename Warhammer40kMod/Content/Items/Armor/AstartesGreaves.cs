using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Armor;

[AutoloadEquip(EquipType.Legs)]
public class AstartesGreaves : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        if (!Main.dedServ)
            ArmorIDs.Legs.Sets.HidesBottomSkin[Item.legSlot] = true;
    }

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 22;
        Item.value = Item.sellPrice(gold: 1, silver: 40);
        Item.rare = ItemRarityID.Orange;
        Item.defense = 9;
    }

    public override void UpdateEquip(Player player)
    {
        player.GetModPlayer<global::Warhammer40kMod.Common.Players.PowerArmor>().EquippedLegsSuit = global::Warhammer40kMod.Common.Players.PowerSuit.Astartes;
        player.moveSpeed += 0.12f;
        player.GetCritChance(DamageClass.Generic) += 6f;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(14)
            .AddTile<ImperialForge>()
            .Register();
    }
}
