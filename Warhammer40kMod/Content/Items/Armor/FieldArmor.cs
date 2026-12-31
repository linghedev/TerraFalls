using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Armor;

public abstract class FieldArmor : ModItem
{
    protected bool Heavy => this is TerminatorHelmet or TerminatorBreastplate or TerminatorGreaves;
    private bool Head => this is TerminatorHelmet or ScoutHelmet;
    private bool Chest => this is TerminatorBreastplate or ScoutBreastplate;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        if (Main.netMode == NetmodeID.Server) return;
        if (Head) ArmorIDs.Head.Sets.DrawHead[Item.headSlot] = false;
        else if (Chest)
        {
            ArmorIDs.Body.Sets.HidesTopSkin[Item.bodySlot] = true;
            ArmorIDs.Body.Sets.HidesArms[Item.bodySlot] = true;
            ArmorIDs.Body.Sets.showsShouldersWhileJumping[Item.bodySlot] = true;
        }
        else ArmorIDs.Legs.Sets.HidesBottomSkin[Item.legSlot] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Chest ? 30 : 24;
        Item.height = 24;
        Item.value = Item.sellPrice(gold: Heavy ? 6 : 0, silver: 60);
        Item.rare = Heavy ? ItemRarityID.Lime : ItemRarityID.Green;
        Item.defense = Heavy ? (Chest ? 26 : Head ? 17 : 19) : (Chest ? 7 : Head ? 4 : 5);
    }

    public override void AddRecipes()
    {
        if (!Heavy)
        {
            CreateRecipe().AddRecipeGroup(RecipeGroupID.IronBar, Chest ? 10 : 6)
                .AddIngredient(ItemID.Silk, Chest ? 6 : 4).AddIngredient(ItemID.Lens, Head ? 2 : 1)
                .AddTile<ImperialForge>().Register();
            return;
        }
        Recipe r = CreateRecipe().AddIngredient<NecrodermisShard>(6).AddIngredient<CeramiteBar>(6);
        if (Head) r.AddIngredient<AstartesHelmet>().AddIngredient<PrismEye>().AddIngredient<CrownShard>();
        else if (Chest) r.AddIngredient<AstartesBreastplate>().AddIngredient<BloodEmber>().AddIngredient<RotHeart>();
        else r.AddIngredient<AstartesGreaves>().AddIngredient<DiscordPearl>().AddIngredient<TyrantFang>();
        r.AddTile<ImperialForge>().Register();
    }
}

[AutoloadEquip(EquipType.Head)]
public sealed class ScoutHelmet : FieldArmor
{
    public override void UpdateEquip(Player player)
    {
        player.GetCritChance(DamageClass.Ranged) += 5;
        player.nightVision = true;
    }

    public override bool IsArmorSet(Item head, Item body, Item legs)
        => body.type == ModContent.ItemType<ScoutBreastplate>() && legs.type == ModContent.ItemType<ScoutGreaves>();

    public override void UpdateArmorSet(Player player)
    {
        player.setBonus = this.GetLocalization("SetBonus").Value;
        player.GetDamage(DamageClass.Ranged) += .13f;
        player.jumpSpeedBoost += 1.5f;
        player.aggro -= 160;
        player.ammoCost80 = true;
    }
}

[AutoloadEquip(EquipType.Body)]
public sealed class ScoutBreastplate : FieldArmor
{
    public override void UpdateEquip(Player player) => player.GetDamage(DamageClass.Generic) += .05f;
}

[AutoloadEquip(EquipType.Legs)]
public sealed class ScoutGreaves : FieldArmor
{
    public override void UpdateEquip(Player player) => player.moveSpeed += .16f;
}

[AutoloadEquip(EquipType.Head)]
public sealed class TerminatorHelmet : FieldArmor
{
    public override void UpdateEquip(Player player)
    {
        player.GetModPlayer<PowerArmor>().EquippedHeadSuit = PowerSuit.Terminator;
        player.GetCritChance(DamageClass.Generic) += 9;
        player.detectCreature = true;
    }

    public override bool IsArmorSet(Item head, Item body, Item legs)
        => body.type == ModContent.ItemType<TerminatorBreastplate>() && legs.type == ModContent.ItemType<TerminatorGreaves>();

    public override void UpdateArmorSet(Player player)
    {
        player.setBonus = this.GetLocalization("SetBonus").Value;
        player.GetModPlayer<PowerArmor>().Suit = PowerSuit.Terminator;
        player.GetDamage(DamageClass.Generic) += .2f;
        player.endurance += .12f;
        player.buffImmune[BuffID.Bleeding] = true;
        player.buffImmune[BuffID.OnFire] = true;
        player.buffImmune[BuffID.OnFire3] = true;
        player.buffImmune[BuffID.Poisoned] = true;
        player.buffImmune[BuffID.Venom] = true;
        player.aggro += 290;
    }
}

[AutoloadEquip(EquipType.Body)]
public sealed class TerminatorBreastplate : FieldArmor
{
    public override void UpdateEquip(Player player)
    {
        player.GetModPlayer<PowerArmor>().EquippedBodySuit = PowerSuit.Terminator;
        player.noKnockback = true;
        player.statLifeMax2 += 60;
        player.GetDamage(DamageClass.Generic) += .1f;
    }
}

[AutoloadEquip(EquipType.Legs)]
public sealed class TerminatorGreaves : FieldArmor
{
    public override void UpdateEquip(Player player)
    {
        player.GetModPlayer<PowerArmor>().EquippedLegsSuit = PowerSuit.Terminator;
        player.noFallDmg = true;
        player.moveSpeed -= .09f;
    }
}
