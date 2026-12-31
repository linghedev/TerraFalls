using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Content.Items.Materials;

public abstract class Spoil : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 5;
        ItemID.Sets.SortingPriorityMaterials[Type] = 85;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 30;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(silver: 30);
    }
}

public sealed class RiftSeal : Spoil { }
public sealed class HiveSynapse : Spoil { }
public sealed class DynastySigil : Spoil { }
public sealed class BloodEmber : Spoil { }
public sealed class RotHeart : Spoil { }
public sealed class PrismEye : Spoil { }
public sealed class DiscordPearl : Spoil { }
public sealed class TyrantFang : Spoil { }
public sealed class CrownShard : Spoil { }
public sealed class RageCog : Spoil { }
public sealed class BlightCell : Spoil { }
public sealed class RunePlate : Spoil { }
public sealed class Resonator : Spoil { }
