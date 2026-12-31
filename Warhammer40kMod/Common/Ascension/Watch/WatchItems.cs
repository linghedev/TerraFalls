using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Route 0 (Street Rescue) signature keepsake accessory awarded by the Lamp-Warden.
/// Provides warm sanctuary light, steady life regeneration, and bonus defense when near allies or town residents.
/// </summary>
public sealed class WatchLanternCharm : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/WarpBeacon";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 32;
        Item.accessory = true;
        Item.value = Item.sellPrice(gold: 2, silver: 50);
        Item.rare = ItemRarityID.LightRed;
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        WatchAccessoryPlayer wp = player.GetModPlayer<WatchAccessoryPlayer>();
        wp.LanternEquipped = true;
        wp.LanternVisible = !hideVisual;
        player.statDefense += 4;
        player.lifeRegen += 2;
        if (player.ZonePeaceCandle || player.townNPCs > 0f || WatchSystem.Current?.Active == true)
        {
            player.statDefense += 4;
            player.endurance += 0.06f;
        }
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        WatchArt.DrawLanternIcon(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        WatchArt.DrawLanternIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

/// <summary>
/// Route 1 (Street Last Stand) signature keepsake accessory awarded by the Watch-Sergeant.
/// Grants steadfast footing, defense, crit chance, and a short defensive counter-resolve when struck hard.
/// </summary>
public sealed class WatchBastionSignet : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/VictoryStandard";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.accessory = true;
        Item.value = Item.sellPrice(gold: 2, silver: 50);
        Item.rare = ItemRarityID.LightRed;
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        WatchAccessoryPlayer wp = player.GetModPlayer<WatchAccessoryPlayer>();
        wp.SignetEquipped = true;
        player.statDefense += 6;
        player.GetCritChance(DamageClass.Generic) += 8f;
        if (MathF.Abs(player.velocity.Y) < 0.25f)
            player.noKnockback = true;
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        WatchArt.DrawSignetIcon(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        WatchArt.DrawSignetIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

/// <summary>
/// Controllable tactical field horn for Channel 4 ("Watch").
/// - Left-click during active Watch: sends Channel 4 Action 2 Value 0 (Rally Residents / Reinforce Barricade + Garrison Volley).
/// - Right-click during active Watch: sends Channel 4 Action 2 Value 1 (Deploy Shelter / Aegis Ward immediately).
/// - Outside Watch: displays localized Watch chronicle status &amp; guidance (Channel 4 Action 4).
/// </summary>
public sealed class WatchSignalHorn : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/FieldManual";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.noMelee = true;
        Item.value = Item.sellPrice(silver: 65);
        Item.rare = ItemRarityID.Orange;
        Item.UseSound = null;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return true;

        WatchSystem sys = WatchSystem.Current;
        if (sys != null && sys.Active)
        {
            int signalVal = player.altFunctionUse == 2 ? 1 : 0;
            Conquest.Send(4, 2, signalVal);
            BattleEffects.Play("Ready", player.Center, 0.55f, signalVal == 1 ? 0.16f : -0.05f, 2);
        }
        else
        {
            Conquest.Send(4, 4, 0);
            BattleEffects.Play("Toll", player.Center, 0.42f, 0.25f, 2);
        }
        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteScrap>(4)
            .AddRecipeGroup(RecipeGroupID.IronBar, 4)
            .AddIngredient(ItemID.Torch, 4)
            .AddTile<ImperialForge>()
            .Register();
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        WatchArt.DrawHornIcon(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        WatchArt.DrawHornIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

public sealed class WatchAccessoryPlayer : ModPlayer
{
    internal bool LanternEquipped;
    internal bool LanternVisible;
    internal bool SignetEquipped;
    private int _signetCooldown;

    public override void ResetEffects()
    {
        LanternEquipped = false;
        LanternVisible = false;
        SignetEquipped = false;
    }

    public override void PostUpdate()
    {
        if (_signetCooldown > 0) _signetCooldown--;

        if (!Main.dedServ && LanternEquipped && LanternVisible)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Player.Center, 0.62f * flash, 0.44f * flash, 0.18f * flash);
        }
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!SignetEquipped || _signetCooldown > 0 || info.Damage < 15) return;
        _signetCooldown = 360;
        Player.AddBuff(ModContent.BuffType<WatchResolve>(), 210);
        if (!Main.dedServ)
        {
            BattleEffects.Play("Shield", Player.Center, 0.48f, 0.12f, 2);
            BattleEffects.Burst(Player.Center, WatchSystem.WatchAmber, 8, 3.8f);
        }
    }
}
