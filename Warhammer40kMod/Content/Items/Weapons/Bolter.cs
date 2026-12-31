using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Weapons;

public class Bolter : ModItem
{
    private const int BaseUseTime = 16;
    private const int BaseBurstReuseDelay = 24;
    private const int BurstShotCount = 3;
    private static readonly SoundStyle LeftUseSound = SoundID.Item36 with { Pitch = -0.35f, Volume = 0.72f };

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 34;
        Item.DamageType = DamageClass.Ranged;
        Item.width = 50;
        Item.height = 28;
        Item.useTime = BaseUseTime;
        Item.useAnimation = BaseUseTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.knockBack = 5.5f;
        Item.value = Item.sellPrice(gold: 1, silver: 50);
        Item.rare = ItemRarityID.Orange;
        Item.UseSound = LeftUseSound;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<BoltProjectile>();
        Item.shootSpeed = 13f;
        Item.useAmmo = ModContent.ItemType<BoltRound>();
    }

    public override bool AltFunctionUse(Player player) => true;

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.25f : 1f;

    public override float UseAnimationMultiplier(Player player)
    {
        if (player.altFunctionUse != 2)
            return 1f;

        // Keep TotalAnimationTime == BurstShotCount * TotalUseTime across all reforge prefixes
        // and attack-speed multipliers so right-click always fires an exact 3-round burst.
        int shotInterval = CombinedHooks.TotalUseTime(Item.useTime, player, Item);
        int desiredAnim = shotInterval * BurstShotCount;
        float speed = CombinedHooks.TotalUseSpeedMultiplier(player, Item);
        float invSpeed = speed > 0.01f && float.IsFinite(speed) ? 1f / speed : 1f;
        int safeUseTime = Math.Max(1, Item.useTime);
        int scaledUseTime = Math.Max(1, (int)(safeUseTime * invSpeed));
        int scaledAnim = Math.Max(1, scaledUseTime * Math.Max(1, Item.useAnimation) / safeUseTime);
        return (desiredAnim + 0.05f) / scaledAnim;
    }

    public override void UseAnimation(Player player)
    {
        // Runs once at actual animation start (inside Player.ApplyItemAnimation) rather than in
        // CanUseItem, so speculative/duplicate CanUseItem calls can never reset burst state or
        // overwrite prefix-modified Item.useTime / Item.useAnimation.
        var arsenal = player.GetModPlayer<ArsenalState>();
        if (player.altFunctionUse == 2)
        {
            float prefixScale = Item.useTime / (float)BaseUseTime;
            Item.reuseDelay = Math.Max(1, (int)MathF.Round(BaseBurstReuseDelay * prefixScale));
            Item.useLimitPerAnimation = BurstShotCount;
            Item.UseSound = null;
            arsenal.BolterBurstIndex = 0;
            arsenal.BolterBurstTimer = 0;
        }
        else
        {
            Item.reuseDelay = 0;
            Item.useLimitPerAnimation = null;
            Item.UseSound = LeftUseSound;
            arsenal.BolterBurstIndex = 0;
            arsenal.BolterBurstTimer = 0;
        }
    }

    public override Vector2? HoldoutOffset()
    {
        return new Vector2(-6f, 2f);
    }

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
    {
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzleOffset = dir * 32f - Vector2.UnitY * (2f * player.gravDir);
        if (Collision.CanHit(position, 0, 0, position + muzzleOffset, 0, 0))
            position += muzzleOffset;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        var arsenal = player.GetModPlayer<ArsenalState>();
        if (player.altFunctionUse == 2)
        {
            // Player.ItemUsesThisAnimation is incremented by ApplyItemTime right before Shoot()
            // (1 -> 2 -> 3) and only resets when a brand-new animation starts, never on CanUseItem.
            int step = Math.Clamp(player.ItemUsesThisAnimation - 1, 0, BurstShotCount - 1);
            arsenal.BolterBurstIndex = step + 1;
            arsenal.BolterBurstTimer = Math.Max(18, player.itemAnimation + 4);
            bool kraken = step == BurstShotCount - 1;

            // Controllable upward recoil climb across the 3-round salvo
            float climb = -step * 0.022f * player.direction * player.gravDir + Main.rand.NextFloat(-0.008f, 0.008f);
            Vector2 burstVel = velocity.RotatedBy(climb) * (kraken ? 1.24f : 1.14f);
            int burstDamage = Math.Max(1, (int)(damage * (kraken ? 1.08f : 0.86f)));
            float burstKb = knockback * (kraken ? 1.25f : 0.9f);

            GunEffects.BolterShot(player, position, burstVel, kraken, step + 1);
            BattleEffects.Play("Bolt", position, kraken ? 0.62f : 0.45f, kraken ? -0.18f : 0.03f * step, 4);
            if (kraken)
                BattleEffects.Play("Servo", position, 0.34f, 0.22f, 2);

            Projectile.NewProjectile(source, position, burstVel, type, burstDamage, burstKb, player.whoAmI, kraken ? 2f : 1f);
            return false;
        }

        GunEffects.BolterShot(player, position, velocity, false, 0);
        BattleEffects.Play("Bolt", position, 0.49f, 0f, 3);
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, 0f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(12)
            .AddRecipeGroup(RecipeGroupID.IronBar, 8)
            .AddIngredient(ItemID.IllegalGunParts, 1)
            .AddTile<ImperialForge>()
            .Register();

        // Pre-Arms Dealer alternative using Obsidian + Ceramite
        CreateRecipe()
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient(ItemID.Obsidian, 12)
            .AddIngredient(ItemID.Torch, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}
