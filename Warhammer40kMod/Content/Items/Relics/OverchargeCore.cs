using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Relics;

// Inventory upgrade. Stowing it in a chest restores the original piercing shot.
// It never consumes a slot in the armor, touches an existing gun or writes a save flag.
public sealed class OverchargeCore : ModItem
{
    internal static bool Carried(Player player) => player.HasItem(ModContent.ItemType<OverchargeCore>());

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold:1);
    }

    public override void PostUpdate()
    {
        if (!Main.dedServ) Lighting.AddLight(Item.Center, new Vector3(.07f,.28f,.46f));
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<CeramiteBar>(2)
        .AddIngredient<WarpEssence>(3)
        .AddIngredient<NecrodermisShard>(2)
        .AddTile<ImperialForge>().Register();
}
