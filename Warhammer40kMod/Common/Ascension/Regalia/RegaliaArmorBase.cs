using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Armor;

namespace Warhammer40kMod.Common.Ascension;

internal static class RegaliaSlots
{
    internal static int Head = -1;
    internal static int Body = -1;
    internal static int Legs = -1;

    internal static void Ensure(Mod mod)
    {
        if (Head >= 0 && Body >= 0 && Legs >= 0)
            return;
        mod ??= ModContent.GetInstance<Warhammer40kMod>();
        if (mod == null)
            return;
        if (Head < 0)
            Head = EquipLoader.GetEquipSlot(mod, nameof(AstartesHelmet), EquipType.Head);
        if (Body < 0)
            Body = EquipLoader.GetEquipSlot(mod, nameof(AstartesBreastplate), EquipType.Body);
        if (Legs < 0)
            Legs = EquipLoader.GetEquipSlot(mod, nameof(AstartesGreaves), EquipType.Legs);
    }

    internal static void Reset()
    {
        Head = Body = Legs = -1;
    }
}

public abstract class RegaliaArmorItem : ModItem
{
    public abstract int FactionId { get; }
    public abstract int SlotIndex { get; }

    protected RegaliaSpec Spec => RegaliaCatalog.Get(FactionId);

    public override string Texture => ArmorySprites.PiecePath(FactionId, SlotIndex);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ApplyBackingEquipSlot();
    }

    public override void SetDefaults()
    {
        RegaliaSpec spec = Spec;
        Item.width = SlotIndex == 1 ? 30 : 24;
        Item.height = SlotIndex == 2 ? 22 : 24;
        Item.rare = spec.Rarity;
        Item.value = Item.sellPrice(gold: spec.HeavySuit ? 6 : 4, silver: SlotIndex == 1 ? 50 : 0);
        Item.defense = SlotIndex switch
        {
            0 => spec.HelmDef,
            1 => spec.BodyDef,
            _ => spec.LegsDef
        };
        ApplyBackingEquipSlot();
    }

    private void ApplyBackingEquipSlot()
    {
        RegaliaSlots.Ensure(Mod);
        switch (SlotIndex)
        {
            case 0:
                if (RegaliaSlots.Head >= 0) Item.headSlot = RegaliaSlots.Head;
                break;
            case 1:
                if (RegaliaSlots.Body >= 0) Item.bodySlot = RegaliaSlots.Body;
                break;
            default:
                if (RegaliaSlots.Legs >= 0) Item.legSlot = RegaliaSlots.Legs;
                break;
        }
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        RegaliaSpec spec = Spec;
        string tierKey = spec.HeavySuit ? "Ascension.Regalia.SuitClassHeavy" : "Ascension.Regalia.SuitClassAstartes";
        string fullKey = Words.Root + tierKey;
        string text;
        if (Language.Exists(fullKey))
        {
            text = Words.Text(tierKey);
        }
        else
        {
            bool zh = Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;
            text = spec.HeavySuit
                ? (zh ? "重型圣印战甲 · 整套激活终结者动力甲与铁光环" : "Heavy Regalia Plate · Full set activates Terminator Power Armor & Iron Halo")
                : (zh ? "圣印动力战甲 · 整套激活阿斯塔特动力甲与喷射系统" : "Regalia Power Armor · Full set activates Astartes Power Armor & Jump Jets");
        }

        Color badgeColor = Color.Lerp(spec.Accent, Color.White, 0.25f);
        tooltips.Add(new TooltipLine(Mod, "RegaliaTier", text) { OverrideColor = badgeColor });
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        if (Main.dedServ)
            return true;
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        ArmorySprites.Piece(spriteBatch, FactionId, SlotIndex, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        if (Main.dedServ)
            return true;
        Vector2 center = Item.Center - Main.screenPosition;
        Color tint = Item.GetAlpha(lightColor);
        ArmorySprites.Piece(spriteBatch, FactionId, SlotIndex, center, tint, rotation, scale);
        return false;
    }
}

public abstract class RegaliaHelmBase : RegaliaArmorItem
{
    public override int SlotIndex => 0;

    public override void UpdateEquip(Player player)
    {
        RegaliaSpec spec = Spec;
        var armor = player.GetModPlayer<PowerArmor>();
        armor.EquippedHeadSuit = spec.HeavySuit ? PowerSuit.Terminator : PowerSuit.Astartes;

        if (spec.HelmCrit > 0f)
            player.GetCritChance(spec.ResolvedPrimaryClass) += spec.HelmCrit;
        if (spec.HelmPen > 0)
            player.GetArmorPenetration(spec.ResolvedPrimaryClass) += spec.HelmPen;
        if (spec.HelmMana > 0)
            player.statManaMax2 += spec.HelmMana;
        if (spec.HelmMinions > 0)
            player.maxMinions += spec.HelmMinions;
        if (spec.HelmNightVision)
            player.nightVision = true;
        if (spec.HelmDetectCreature)
            player.detectCreature = true;
    }

    public override bool IsArmorSet(Item head, Item body, Item legs)
        => body.type == RegaliaCatalog.GetArmorItemType(FactionId, 1)
        && legs.type == RegaliaCatalog.GetArmorItemType(FactionId, 2);

    public override void UpdateArmorSet(Player player)
    {
        RegaliaSpec spec = Spec;
        player.setBonus = this.GetLocalization("SetBonus").Value;

        var armor = player.GetModPlayer<PowerArmor>();
        armor.Suit = spec.HeavySuit ? PowerSuit.Terminator : PowerSuit.Astartes;

        if (spec.GrantJumpJets)
            player.GetJumpState<JumpJets>().Enable();

        player.noFallDmg = true;
        player.statDefense += spec.SetDef;
        player.endurance += spec.SetEndurance;

        if (spec.SetPrimaryDmg > 0f)
            player.GetDamage(spec.ResolvedPrimaryClass) += spec.SetPrimaryDmg;
        if (spec.SetSecondaryDmg > 0f)
            player.GetDamage(spec.ResolvedSecondaryClass) += spec.SetSecondaryDmg;
        if (spec.SetPen > 0)
            player.GetArmorPenetration(DamageClass.Generic) += spec.SetPen;
        if (spec.SetCrit > 0f)
            player.GetCritChance(DamageClass.Generic) += spec.SetCrit;
        if (spec.SetMoveSpeed != 0f)
            player.moveSpeed += spec.SetMoveSpeed;
        if (spec.SetAttackSpeed > 0f)
            player.GetAttackSpeed(spec.ResolvedPrimaryClass) += spec.SetAttackSpeed;
        if (spec.SetLifeRegen > 0)
            player.lifeRegen += spec.SetLifeRegen * 2;
        if (spec.SetManaBonus > 0)
            player.statManaMax2 += spec.SetManaBonus;
        if (spec.SetManaCostReduce > 0f)
            player.manaCost -= spec.SetManaCostReduce;
        if (spec.SetMinions > 0)
            player.maxMinions += spec.SetMinions;
        if (spec.SetSentries > 0)
            player.maxTurrets += spec.SetSentries;
        if (spec.SetAggro != 0)
            player.aggro += spec.SetAggro;
        if (spec.SetAmmoSave)
            player.ammoCost80 = true;

        player.buffImmune[BuffID.Bleeding] = true;
        if (spec.SetFireImmune)
        {
            player.buffImmune[BuffID.OnFire] = true;
            player.buffImmune[BuffID.OnFire3] = true;
            player.buffImmune[BuffID.Burning] = true;
        }
        if (spec.SetPoisonImmune)
        {
            player.buffImmune[BuffID.Poisoned] = true;
            player.buffImmune[BuffID.Venom] = true;
        }
        if (spec.SetChaosImmune)
        {
            player.buffImmune[BuffID.Confused] = true;
            player.buffImmune[BuffID.CursedInferno] = true;
            player.buffImmune[BuffID.ShadowFlame] = true;
        }
        if (spec.SetWaterFreedom)
        {
            player.ignoreWater = true;
            player.accFlipper = true;
            player.gills = true;
        }

        player.GetModPlayer<RegaliaPlayer>().ActiveFaction = FactionId;
    }

    public override void ArmorSetShadows(Player player)
    {
        RegaliaSpec spec = Spec;
        if (spec.WingTimeBonus >= 70 || spec.SetAggro <= -250)
            player.armorEffectDrawShadow = true;
        else if (spec.PrimaryFocus == RegaliaDamageFocus.Magic || spec.HeavySuit)
            player.armorEffectDrawShadowSubtle = true;
    }
}

public abstract class RegaliaBodyBase : RegaliaArmorItem
{
    public override int SlotIndex => 1;

    public override void UpdateEquip(Player player)
    {
        RegaliaSpec spec = Spec;
        var armor = player.GetModPlayer<PowerArmor>();
        armor.EquippedBodySuit = spec.HeavySuit ? PowerSuit.Terminator : PowerSuit.Astartes;

        player.noKnockback = true;
        if (spec.BodyDmg > 0f)
            player.GetDamage(spec.ResolvedPrimaryClass) += spec.BodyDmg;
        if (spec.BodyLife > 0)
            player.statLifeMax2 += spec.BodyLife;
        if (spec.BodyEndurance > 0f)
            player.endurance += spec.BodyEndurance;
        if (spec.BodyMinions > 0)
            player.maxMinions += spec.BodyMinions;
    }
}

public abstract class RegaliaLegsBase : RegaliaArmorItem
{
    public override int SlotIndex => 2;

    public override void UpdateEquip(Player player)
    {
        RegaliaSpec spec = Spec;
        var armor = player.GetModPlayer<PowerArmor>();
        armor.EquippedLegsSuit = spec.HeavySuit ? PowerSuit.Terminator : PowerSuit.Astartes;

        if (spec.LegsMoveSpeed != 0f)
            player.moveSpeed += spec.LegsMoveSpeed;
        if (spec.LegsJumpBoost > 0f)
            player.jumpSpeedBoost += spec.LegsJumpBoost;
        if (spec.LegsAttackSpeed > 0f)
            player.GetAttackSpeed(spec.ResolvedPrimaryClass) += spec.LegsAttackSpeed;
        if (spec.LegsCrit > 0f)
            player.GetCritChance(DamageClass.Generic) += spec.LegsCrit;
        if (spec.HeavySuit)
            player.noFallDmg = true;
    }
}
