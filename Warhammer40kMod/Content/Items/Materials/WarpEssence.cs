using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Items.Materials;

public class WarpEssence : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 25;
        ItemID.Sets.ItemNoGravity[Type] = true;
    }

    public override void GrabRange(Player player, ref int grabRange)
    {
        // Flying daemons can leave an essence hovering above the player's head.
        // Keep the normal pickup rules and any larger range granted by gear.
        grabRange = Math.Max(grabRange, 8 * 16);
    }

    public override void PostUpdate()
    {
        if (Main.dedServ || Item.DistanceSQ(Main.LocalPlayer.Center) > 820*820) return;
        float pulse = .38f + .055f * MathF.Sin((Main.GameUpdateCount%3600 + (uint)Item.whoAmI) * .056f);
        Lighting.AddLight(Item.Center, pulse*.77f, pulse*.29f, pulse);
    }

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.value = Item.sellPrice(silver: 12);
        Item.rare = ItemRarityID.LightRed;
    }
}
