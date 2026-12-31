using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Items.Materials;

public class TyranidChitin : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 25;
    }

    public override void SetDefaults()
    {
        Item.width = 26;
        Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.sellPrice(silver: 7);
        Item.rare = ItemRarityID.Green;
    }
}
