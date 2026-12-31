using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Items.Materials;

public class NecrodermisShard : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 25;
    }

    public override void PostUpdate()
    {
        if (!Main.dedServ) Lighting.AddLight(Item.Center,.06f,.29f,.08f);
    }

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 26;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.sellPrice(silver: 10);
        Item.rare = ItemRarityID.Orange;
    }
}
