using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Warhammer40kMod.Common.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Relics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Weapons;

public class PlasmaGun : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.damage = 44;
        Item.DamageType = DamageClass.Ranged;
        Item.width = 56;
        Item.height = 28;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.knockBack = 5f;
        Item.value = Item.sellPrice(gold: 2, silver: 20);
        Item.rare = ItemRarityID.LightRed;
        Item.UseSound = SoundID.Item91 with { Pitch = -0.15f, Volume = 0.85f };
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<PlasmaBoltProjectile>();
        Item.shootSpeed = 14f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        var modPlayer = player.GetModPlayer<WarhammerPlayer>();
        if (player.altFunctionUse == 2)
        {
            if (modPlayer.PlasmaOverheated)
                return false;

            Item.useTime = 30;
            Item.useAnimation = 30;
            Item.UseSound = SoundID.Item92 with { Pitch = -0.2f, Volume = 1.0f };
        }
        else
        {
            Item.useTime = 24;
            Item.useAnimation = 24;
            Item.UseSound = SoundID.Item91 with { Pitch = -0.15f, Volume = 0.85f };
        }

        return base.CanUseItem(player);
    }

    public override Vector2? HoldoutOffset()
    {
        return new Vector2(-12f, -5f);
    }

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
    {
        // The coil sits above the grip. Mirror the barrel height for inverted gravity.
        Vector2 muzzleOffset = velocity.SafeNormalize(Vector2.UnitX * player.direction) * 34f
            - Vector2.UnitY * (8f * player.gravDir);
        if (Collision.CanHit(position, 0, 0, position + muzzleOffset, 0, 0))
            position += muzzleOffset;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        var modPlayer = player.GetModPlayer<WarhammerPlayer>();
        bool overcharge = player.altFunctionUse == 2;

        bool meltedDown = modPlayer.AddPlasmaHeat(overcharge ? 34f : 14f, overcharge);
        if (meltedDown)
            return false;

        GunEffects.Recoil(player, position, velocity, DustID.Electric, overcharge ? 4.5f : 1.6f);
        int finalDamage = overcharge ? (int)(damage * 2.1f) : damage;
        float speedMult = overcharge ? 1.25f : 1.0f;
        Projectile.NewProjectile(
            source,
            position,
            velocity * speedMult,
            type,
            finalDamage,
            overcharge ? knockback * 1.6f : knockback,
            player.whoAmI,
            overcharge ? 1f : 0f,
            overcharge && OverchargeCore.Carried(player) ? 1f : 0f
        );

        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ) return;
        var range = ProvingGround.Range;
        bool split = range.Trial != 0 ? range.Mode == Drill.Split : OverchargeCore.Carried(Main.LocalPlayer);
        tooltips.Add(new TooltipLine(Mod, "CoreStatus", Words.Text(split ? "Plasma.Core" : "Plasma.Base"))
        {
            OverrideColor = split ? new Color(91,242,255) : new Color(240,206,138)
        });
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient<WarpEssence>(6)
            .AddIngredient(ItemID.MeteoriteBar, 10)
            .AddTile<ImperialForge>()
            .Register();

        CreateRecipe()
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient<NecrodermisShard>(6)
            .AddIngredient(ItemID.FallenStar, 8)
            .AddTile<ImperialForge>()
            .Register();
    }
}
