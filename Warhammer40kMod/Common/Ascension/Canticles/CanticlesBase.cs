using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Shared abstract base for all 12 Canticles psyker magic weapons (SealWeapon58..69).
/// Uses an existing transparent mod weapon texture for autoload safety and draws each weapon's
/// bespoke 2x2 pixel-art silhouette in inventory and world drop.
/// </summary>
public abstract class CanticlesWeapon : ModItem
{
    public override string Texture => ArmorySprites.WeaponPath(WeaponIndex);

    public abstract int WeaponIndex { get; }

    public virtual Color AccentColor(CanticlesPlayer state) => CanticlesArt.OmenMid;

    protected virtual string LiveStatusText(Player player, CanticlesPlayer state) => null;

    protected virtual Color LiveStatusColor(CanticlesPlayer state) => AccentColor(state);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        Item.staff[Type] = true;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    protected void InitPsyker(
        int damage, int mana, int useTime, float knockback, int armorPen,
        int rarity, int goldValue, int silverValue, int shootType, float shootSpeed)
    {
        Item.damage = damage;
        Item.DamageType = DamageClass.Magic;
        Item.mana = mana;
        Item.width = 44;
        Item.height = 44;
        Item.useTime = useTime;
        Item.useAnimation = useTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = knockback;
        Item.ArmorPenetration = armorPen;
        Item.rare = rarity;
        Item.value = Item.sellPrice(gold: goldValue, silver: silverValue);
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.shoot = shootType;
        Item.shootSpeed = shootSpeed;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        var st = Main.LocalPlayer.GetModPlayer<CanticlesPlayer>();
        string status = LiveStatusText(Main.LocalPlayer, st);
        if (!string.IsNullOrEmpty(status))
        {
            tooltips.Add(new TooltipLine(Mod, $"CanticlesStatus{WeaponIndex}", status)
            {
                OverrideColor = LiveStatusColor(st)
            });
        }
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = CanticlesArt.InventoryCenter(position, frame, origin, scale);
        CanticlesArt.DrawWeaponIcon(spriteBatch, WeaponIndex, center, drawColor, 0f, scale * 1.05f);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        CanticlesArt.DrawWeaponIcon(spriteBatch, WeaponIndex, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}
