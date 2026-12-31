using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Shared ranged firearm foundation for SealWeapon46..57.
/// Guarantees zero missing autoload textures, bespoke 2px silhouettes in inventory/world/hand,
/// prefix-safe right-click multiplier pacing, and safe ammo consumption rules.
/// </summary>
public abstract class FusilladeGun : ModItem
{
    public abstract int GunId { get; }

    protected virtual float AltUseTimeMult => 1f;
    protected virtual float AltUseAnimMult => 1f;
    protected virtual bool AltConsumesAmmo => true;
    protected virtual float AmmoSaveChance => 0f;
    protected virtual float MuzzleForward => 30f;
    protected virtual float MuzzleLift => 2f;

    // Backing existing project PNG so tModLoader autoload always succeeds; visuals are drawn by FusilladeArt.
    public override string Texture => ArmorySprites.WeaponPath(GunId);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    protected void ConfigureGun(
        int damage,
        int useTime,
        float knockBack,
        float shootSpeed,
        int rarity,
        int sellValueCopper,
        int shootProj,
        int useAmmo = 0,
        int armorPen = 0,
        int crit = 4,
        int width = 54,
        int height = 26)
    {
        Item.damage = damage;
        Item.DamageType = DamageClass.Ranged;
        Item.width = width;
        Item.height = height;
        Item.useTime = useTime;
        Item.useAnimation = useTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = knockBack;
        Item.ArmorPenetration = armorPen;
        Item.crit = crit;
        Item.value = sellValueCopper;
        Item.rare = rarity;
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.shoot = shootProj;
        Item.shootSpeed = shootSpeed;
        if (useAmmo != AmmoID.None)
            Item.useAmmo = useAmmo;
    }

    protected virtual bool CanTriggerAlt(Player player, FusilladePlayer state) => state.AltReady;

    public override bool AltFunctionUse(Player player)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        return CanTriggerAlt(player, state);
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
        {
            var state = player.GetModPlayer<FusilladePlayer>();
            if (!CanTriggerAlt(player, state))
                return false;
        }
        return base.CanUseItem(player);
    }

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? AltUseTimeMult : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? AltUseAnimMult : 1f;

    public override bool NeedsAmmo(Player player)
    {
        if (player.altFunctionUse == 2 && !AltConsumesAmmo)
            return false;
        return base.NeedsAmmo(player);
    }

    public override bool CanConsumeAmmo(Item ammo, Player player)
    {
        if (player.altFunctionUse == 2 && !AltConsumesAmmo)
            return false;
        if (AmmoSaveChance > 0f && Main.rand.NextFloat() < AmmoSaveChance)
            return false;
        return base.CanConsumeAmmo(ammo, player);
    }

    public override Vector2? HoldoutOffset() => new Vector2(-8f, -2f);

    public override void ModifyShootStats(
        Player player,
        ref Vector2 position,
        ref Vector2 velocity,
        ref int type,
        ref int damage,
        ref float knockback)
    {
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        position = FusilladeUtil.SafeMuzzle(player, dir, MuzzleForward, MuzzleLift);
    }

    protected virtual string GetDynamicStatusLine(Player player, FusilladePlayer state, out Color color)
    {
        color = FusilladeArt.GetModel(GunId).Accent;
        if (!state.AltReady)
            return Words.Text("Ascension.Fusillade.Status.Cooldown", (state.AltCooldown + 59) / 60);
        return Words.Text("Ascension.Fusillade.Status.Ready");
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        var state = Main.LocalPlayer.GetModPlayer<FusilladePlayer>();
        string line = GetDynamicStatusLine(Main.LocalPlayer, state, out Color col);
        if (!string.IsNullOrEmpty(line))
        {
            tooltips.Add(new TooltipLine(Mod, "FusilladeStatus", line) { OverrideColor = col });
        }
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        FusilladeArt.DrawIcon(spriteBatch, GunId, center, drawColor, -0.34f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch,
        Color lightColor,
        Color alphaColor,
        ref float rotation,
        ref float scale,
        int whoAmI)
    {
        FusilladeArt.DrawIcon(spriteBatch, GunId, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}
