using System;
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
/// Shared base class for the 34 faction trial signature reward weapons (SealWeapon00..33).
/// Parent grants and refits these weapons; no crafting recipes or quest code live here.
/// </summary>
public abstract class InsigniaWeaponBase : ModItem
{
    public abstract int FactionIndex { get; }
    public InsigniaSpec Spec => InsigniaCatalog.Get(FactionIndex);

    public override string Texture => ArmorySprites.WeaponPath(FactionIndex);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
        if (Spec.HoldKind == InsigniaHoldKind.MagicStaff)
            Item.staff[Type] = true;
    }

    public override void SetDefaults()
    {
        var s = Spec;
        Item.damage = s.BaseDamage;
        Item.DamageType = s.DamageClass;
        Item.width = s.Width;
        Item.height = s.Height;
        Item.useTime = s.UseTime;
        Item.useAnimation = s.UseTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = s.Knockback;
        Item.ArmorPenetration = s.ArmorPen;
        Item.mana = s.Mana;
        Item.value = Item.sellPrice(gold: s.ValueGold);
        Item.rare = s.Rarity;
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.shootSpeed = s.ShootSpeed;

        if (s.UsesBullets)
            Item.useAmmo = AmmoID.Bullet;

        Item.shoot = s.IsMeleeOwnedSwing
            ? ModContent.ProjectileType<InsigniaBladeProj>()
            : ModContent.ProjectileType<InsigniaBoltProj>();
    }

    public override bool MeleePrefix() =>
        Spec.DamageClass == DamageClass.Melee || Spec.DamageClass == DamageClass.SummonMeleeSpeed;

    public override bool AltFunctionUse(Player player) => InsigniaActions.CanUseAlt(player, Spec);

    public override float UseTimeMultiplier(Player player)
    {
        if (player.altFunctionUse == 2)
            return Math.Clamp(Spec.AltUseTime / (float)Math.Max(1, Spec.UseTime), 0.35f, 2.2f);
        // World Eaters Butcher-Axes accelerate cleanly with Blood Frenzy stacks
        if (FactionIndex == 12)
        {
            int stacks = player.GetModPlayer<InsigniaPlayer>().Stacks;
            return 1f - stacks * 0.055f;
        }
        return 1f;
    }

    public override float UseAnimationMultiplier(Player player) => UseTimeMultiplier(player);

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        var s = Spec;
        if (player.altFunctionUse == 2)
        {
            if (s.Mana <= 0)
            {
                // Alt mana for weapons whose primary costs 0 mana is spent directly on execution
                return;
            }
            mult *= s.AltMana / (float)Math.Max(1, s.Mana);
        }
    }

    public override bool CanConsumeAmmo(Item ammo, Player player)
    {
        if (!Spec.UsesBullets) return false;
        // Utility / flare / decoy alt-actions do not waste player bullets
        if (player.altFunctionUse == 2 && FactionIndex is 17 or 24 or 32)
            return false;
        if (Spec.AmmoSaveChance > 0f && Main.rand.NextFloat() < Spec.AmmoSaveChance)
            return false;
        return base.CanConsumeAmmo(ammo, player);
    }

    public override bool CanUseItem(Player player)
    {
        if (Spec.IsMeleeOwnedSwing && player.ownedProjectileCounts[ModContent.ProjectileType<InsigniaBladeProj>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return InsigniaActions.CanUseAlt(player, Spec);

        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
            InsigniaActions.ExecuteAlt(player, Spec, source, position, velocity, damage, knockback);
        else
            InsigniaActions.ExecutePrimary(player, Spec, source, position, velocity, damage, knockback);
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;

        tooltips.Add(new TooltipLine(Mod, "InsigniaSealTag", Words.Text("Ascension.Insignia.SealTag"))
        {
            OverrideColor = Spec.Secondary
        });

        var st = Main.LocalPlayer.GetModPlayer<InsigniaPlayer>();
        if (FactionIndex == 20)
        {
            string modeKey = st.DeathwatchMode switch
            {
                0 => "Ascension.Insignia.AmmoHellfire",
                1 => "Ascension.Insignia.AmmoKraken",
                2 => "Ascension.Insignia.AmmoVengeance",
                _ => "Ascension.Insignia.AmmoDragonfire"
            };
            tooltips.Add(new TooltipLine(Mod, "InsigniaMode", Words.Text("Ascension.Insignia.ModeLine", Words.Text(modeKey)))
            {
                OverrideColor = Spec.Accent
            });
        }
        else if (FactionIndex == 10 && st.IsBraced)
        {
            tooltips.Add(new TooltipLine(Mod, "InsigniaBrace", Words.Text("Ascension.Insignia.Braced"))
            {
                OverrideColor = Spec.Accent
            });
        }
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = InsigniaArt.InventoryCenter(position, frame, origin, scale);
        InsigniaArt.DrawWeaponIcon(spriteBatch, FactionIndex, center, drawColor, 0f, scale, inventory: true);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        InsigniaArt.DrawWeaponIcon(spriteBatch, FactionIndex, Item.Center - Main.screenPosition, lightColor, rotation, scale, inventory: false);
        return false;
    }
}
