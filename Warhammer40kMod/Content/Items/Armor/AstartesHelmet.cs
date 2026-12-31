using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Armor;

[AutoloadEquip(EquipType.Head)]
public class AstartesHelmet : ModItem
{
    public static LocalizedText SetBonusText { get; private set; }

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        SetBonusText = this.GetLocalization("SetBonus");

        if (Main.netMode == NetmodeID.Server)
            return;

        ArmorIDs.Head.Sets.DrawHead[Item.headSlot] = false;
    }

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.value = Item.sellPrice(gold: 1, silver: 20);
        Item.rare = ItemRarityID.Orange;
        Item.defense = 9;
    }

    public override void UpdateEquip(Player player)
    {
        player.GetModPlayer<global::Warhammer40kMod.Common.Players.PowerArmor>().EquippedHeadSuit = global::Warhammer40kMod.Common.Players.PowerSuit.Astartes;
        player.GetDamage(DamageClass.Generic) += 0.06f;
        player.GetCritChance(DamageClass.Generic) += 5f;
    }

    public override bool IsArmorSet(Item head, Item body, Item legs)
    {
        return body.type == ModContent.ItemType<AstartesBreastplate>()
            && legs.type == ModContent.ItemType<AstartesGreaves>();
    }

    public override void UpdateArmorSet(Player player)
    {
        player.setBonus = SetBonusText.Value;
        player.GetModPlayer<global::Warhammer40kMod.Common.Players.PowerArmor>().Suit = global::Warhammer40kMod.Common.Players.PowerSuit.Astartes;
        player.GetJumpState<global::Warhammer40kMod.Common.Players.JumpJets>().Enable();
        player.noFallDmg = true;
        player.statDefense += 8;
        player.endurance += 0.08f;
        player.GetDamage(DamageClass.Melee) += 0.15f;
        player.GetDamage(DamageClass.Ranged) += 0.15f;
        player.buffImmune[BuffID.Bleeding] = true;
        player.buffImmune[BuffID.OnFire] = true;
        player.buffImmune[BuffID.OnFire3] = true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(12)
            .AddIngredient(ItemID.Glass, 4)
            .AddTile<ImperialForge>()
            .Register();
    }
}
