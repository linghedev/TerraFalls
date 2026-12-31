using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Relics;

public abstract class FieldToken : ModItem
{
    public abstract Order Command { get; }
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 27;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(silver: 35);
        Item.noMelee = true;
        Item.consumable = false;
        Item.UseSound = SoundID.Item4 with { Volume = .56f };
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer) FieldOrders.Request(player, Command);
        return true;
    }
}

public sealed class WarpBeacon : FieldToken
{
    public override Order Command => Order.Rift;
    public override void AddRecipes() => CreateRecipe().AddIngredient<WarpEssence>(4)
        .AddIngredient<CeramiteBar>(4).AddIngredient(ItemID.FallenStar, 2).AddTile<ImperialForge>().Register();
}

public sealed class HiveLure : FieldToken
{
    public override Order Command => Order.Hive;
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<TyranidChitin>(3).AddRecipeGroup(RecipeGroupID.IronBar, 4)
            .AddIngredient(ItemID.Gel, 8).AddTile<ImperialForge>().Register();
        CreateRecipe().AddIngredient(ItemID.Stinger, 3).AddIngredient(ItemID.JungleSpores, 4)
            .AddIngredient(ItemID.Gel, 8).AddTile<ImperialForge>().Register();
    }
}

public sealed class TombKey : FieldToken
{
    public override Order Command => Order.Dynasty;
    public override void AddRecipes() => CreateRecipe().AddIngredient<NecrodermisShard>(3)
        .AddRecipeGroup(RecipeGroupID.IronBar, 4).AddIngredient(ItemID.Glass, 5).AddTile<ImperialForge>().Register();
}

public abstract class ChampionToken : FieldToken
{
    public override bool AltFunctionUse(Player player) => Command is Order.Change or Order.Tyrant or Order.Blood or Order.Plague or Order.Secrets or Order.Overlord;
    public override bool? UseItem(Player player)
    {
        if (player.altFunctionUse != 2 || !AltFunctionUse(player)) return base.UseItem(player);
        if (player.whoAmI != Main.myPlayer) return true;
        switch (Command)
        {
            case Order.Change: ChapterWorld.Request(player, Chapter.Vigil); break;
            case Order.Tyrant: ChapterWorld.Request(player, Chapter.Brood); break;
            case Order.Blood: case Order.Plague: Conquest.Send(12, 0, Command == Order.Blood ? 0 : 1); break;
            case Order.Secrets: case Order.Overlord: Conquest.Send(13, 0, Command == Order.Secrets ? 0 : 1); break;
        }
        return true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 1);
    }

    protected void Chaos<T>() where T : ModItem => CreateRecipe().AddIngredient<RiftSeal>(2)
        .AddIngredient<T>().AddIngredient<WarpEssence>(3).AddTile<ImperialForge>().Register();
}

public sealed class BloodSigil : ChampionToken
{
    public override Order Command => Order.Blood;
    public override void AddRecipes() => Chaos<RageCog>();
}

public sealed class PlagueCenser : ChampionToken
{
    public override Order Command => Order.Plague;
    public override void AddRecipes() => Chaos<BlightCell>();
}

public sealed class ShiftingEye : ChampionToken
{
    public override Order Command => Order.Change;
    public override void AddRecipes() => Chaos<RunePlate>();
}

public sealed class SirenPearl : ChampionToken
{
    public override Order Command => Order.Secrets;
    public override void AddRecipes() => Chaos<Resonator>();
}

public sealed class BroodFang : ChampionToken
{
    public override Order Command => Order.Tyrant;
    public override void AddRecipes() => CreateRecipe().AddIngredient<HiveSynapse>(2)
        .AddIngredient<TyranidChitin>(6).AddTile<ImperialForge>().Register();
}

public sealed class RoyalCrown : ChampionToken
{
    public override Order Command => Order.Overlord;
    public override void AddRecipes() => CreateRecipe().AddIngredient<DynastySigil>(2)
        .AddIngredient<NecrodermisShard>(6).AddTile<ImperialForge>().Register();
}

public sealed class VictoryStandard : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 32;
        Item.accessory = true;
        Item.defense = 5;
        Item.rare = ItemRarityID.Yellow;
        Item.value = Item.sellPrice(gold: 7);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetDamage(DamageClass.Generic) += .1f;
        player.lifeRegen += 3;
        player.statManaMax2 += 40;
        if (!hideVisual && !Main.dedServ) Lighting.AddLight(player.Center, new Vector3(.47f, .33f, .1f));
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<BloodEmber>().AddIngredient<RotHeart>()
        .AddIngredient<PrismEye>().AddIngredient<DiscordPearl>().AddIngredient<TyrantFang>().AddIngredient<CrownShard>()
        .AddTile<ImperialForge>().Register();
}
