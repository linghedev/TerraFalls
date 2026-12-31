using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Items.Materials;

public class CeramiteScrap : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 25;
    }

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.sellPrice(silver: 6);
        Item.rare = ItemRarityID.Blue;
    }
}
