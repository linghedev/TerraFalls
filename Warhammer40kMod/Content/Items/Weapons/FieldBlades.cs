using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Weapons;

public abstract class FieldBlade : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    protected void Blade(int size, int damage, int interval, float knockback, int rarity)
    {
        Item.width = Item.height = size;
        Item.damage = damage;
        Item.DamageType = DamageClass.Melee;
        Item.useTime = Item.useAnimation = interval;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.knockBack = knockback;
        Item.value = Item.sellPrice(gold: rarity);
        Item.rare = rarity;
        Item.UseSound = SoundID.Item1;
        Item.autoReuse = true;
        Item.ArmorPenetration = 7;
    }

    public override void MeleeEffects(Player player, Rectangle hitbox)
    {
        int dust = this is Chainaxe ? DustID.Torch : this is StormLance ? DustID.PurpleTorch : DustID.Electric;
        BattleEffects.Sparks(Main.rand.NextVector2FromRectangle(hitbox), dust, 2, 1.5f);
    }
}

public sealed class PowerSword : FieldBlade
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Blade(50, 37, 21, 5, ItemRarityID.Orange);
        Item.shoot = ModContent.ProjectileType<PowerArc>();
        Item.shootSpeed = 10;
    }

    public override bool MeleePrefix() => true;

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<VeteransPowerGuardProj>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            if (player.GetModPlayer<VeteransPlayer>().PowerGuardCooldown > 0)
                return false;

            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            Item.UseSound = null;
        }
        else
        {
            Item.useStyle = ItemUseStyleID.Swing;
            Item.noMelee = false;
            Item.noUseGraphic = false;
            Item.UseSound = SoundID.Item1;
        }

        return base.CanUseItem(player);
    }

    public override void HoldItem(Player player)
    {
        if (player.itemAnimation <= 0 && player.ownedProjectileCounts[ModContent.ProjectileType<VeteransPowerGuardProj>()] == 0)
        {
            Item.useStyle = ItemUseStyleID.Swing;
            Item.noMelee = false;
            Item.noUseGraphic = false;
            Item.UseSound = SoundID.Item1;
        }
    }

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback)
    {
        if (player.altFunctionUse != 2)
            damage = (int)(damage * .68f);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            var vp = player.GetModPlayer<VeteransPlayer>();
            vp.PowerGuardCooldown = VeteransPlayer.PowerGuardCooldownMax;
            Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(source, player.MountedCenter, dir,
                ModContent.ProjectileType<VeteransPowerGuardProj>(), damage, knockback, player.whoAmI);
            return false;
        }

        return true;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
            ? Main.LocalPlayer.GetModPlayer<VeteransPlayer>().PowerGuardCooldown : 0;
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.PowerSword", new Color(86, 198, 255), cd);
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<CeramiteBar>(8)
        .AddIngredient(ItemID.FallenStar, 3).AddIngredient(ItemID.Wire, 5).AddTile<ImperialForge>().Register();
}

public sealed class Chainaxe : FieldBlade
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Blade(54, 74, 15, 6, ItemRarityID.Pink);
        Item.UseSound = SoundID.Item22;
        Item.shoot = ModContent.ProjectileType<VeteransChainaxeRushProj>();
        Item.shootSpeed = 1f;
    }

    public override bool MeleePrefix() => true;

    public override bool AltFunctionUse(Player player) => true;

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 1.55f : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 1.55f : 1f;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<VeteransChainaxeRushProj>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            if (player.GetModPlayer<VeteransPlayer>().ChainaxeCooldown > 0)
                return false;

            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            Item.UseSound = null;
        }
        else
        {
            Item.useStyle = ItemUseStyleID.Swing;
            Item.noMelee = false;
            Item.noUseGraphic = false;
            Item.UseSound = SoundID.Item22;
        }

        return base.CanUseItem(player);
    }

    public override void HoldItem(Player player)
    {
        if (player.itemAnimation <= 0 && player.ownedProjectileCounts[ModContent.ProjectileType<VeteransChainaxeRushProj>()] == 0)
        {
            Item.useStyle = ItemUseStyleID.Swing;
            Item.noMelee = false;
            Item.noUseGraphic = false;
            Item.UseSound = SoundID.Item22;
        }
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse != 2)
            return false;

        var vp = player.GetModPlayer<VeteransPlayer>();
        vp.ChainaxeCooldown = VeteransPlayer.ChainaxeRushCooldownMax;
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Projectile.NewProjectile(source, player.MountedCenter, dir,
            ModContent.ProjectileType<VeteransChainaxeRushProj>(), damage, knockback * 1.25f, player.whoAmI);
        return false;
    }

    public override void ModifyHitNPC(Player player, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (target.life <= target.lifeMax * .4f) modifiers.SourceDamage *= 1.55f;
    }

    public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 420);
        bool execute = target.life <= target.lifeMax * 0.4f;
        BattleEffects.Kick(target.Center, execute ? 3.4f : 2.5f);
        ArsenalFx.DirectionalSparks(target.Center, new Vector2(hit.HitDirection, -0.35f), DustID.Blood, execute ? 11 : 8, 5.2f, 0.7f, 1.35f, true);
        if (execute)
            ArsenalFx.DirectionalSparks(target.Center, new Vector2(hit.HitDirection, -0.2f), DustID.Torch, 6, 5.0f, 0.55f, 1.15f);
        if (target.life <= 0 && target.lifeMax > 5 && !target.SpawnedFromStatue)
            player.AddBuff(BuffID.Swiftness, 240);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
            ? Main.LocalPlayer.GetModPlayer<VeteransPlayer>().ChainaxeCooldown : 0;
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.Chainaxe", new Color(246, 98, 72), cd);
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<Chainsword>()
        .AddIngredient<RageCog>(2).AddIngredient<RiftSeal>().AddTile<ImperialForge>().Register();
}

public sealed class ThunderHammer : FieldBlade
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Blade(62, 104, 28, 10, ItemRarityID.Pink);
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.UseSound = null;
        Item.autoReuse = false;
        Item.shoot = ModContent.ProjectileType<ThunderHammerSwing>();
        Item.shootSpeed = 1f;
    }

    public override bool MeleePrefix() => true;

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ThunderHammerSwing>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && player.GetModPlayer<ArsenalState>().HammerSurgeCooldown > 0)
            return false;

        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        bool surge = player.altFunctionUse == 2;
        if (surge)
            player.GetModPlayer<ArsenalState>().HammerSurgeCooldown = ArsenalState.MaxHammerSurgeCooldown;

        float dirX = velocity.X != 0f ? MathF.Sign(velocity.X) : player.direction;
        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            new Vector2(dirX, 0f),
            ModContent.ProjectileType<ThunderHammerSwing>(),
            damage,
            knockback,
            player.whoAmI,
            surge ? 1f : 0f
        );
        return false;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<CeramiteBar>(12)
        .AddIngredient<BlightCell>(2).AddIngredient<RiftSeal>().AddIngredient<NecrodermisShard>(5)
        .AddTile<ImperialForge>().Register();
}

public sealed class StormLance : FieldBlade
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Blade(68, 130, 20, 8, ItemRarityID.Yellow);
        Item.shoot = ModContent.ProjectileType<StormJavelin>();
        Item.shootSpeed = 17;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = Item.noUseGraphic = true;
    }

    public override bool MeleePrefix() => true;

    public override bool AltFunctionUse(Player player) => true;

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 1.20f : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 1.20f : 1f;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<VeteransStormVaultProj>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
        {
            if (player.GetModPlayer<VeteransPlayer>().StormVaultCooldown > 0)
                return false;

            Item.UseSound = null;
        }
        else
        {
            Item.UseSound = SoundID.Item1;
        }

        return base.CanUseItem(player);
    }

    public override void HoldItem(Player player)
    {
        if (player.itemAnimation <= 0 && player.ownedProjectileCounts[ModContent.ProjectileType<VeteransStormVaultProj>()] == 0)
            Item.UseSound = SoundID.Item1;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            var vp = player.GetModPlayer<VeteransPlayer>();
            vp.StormVaultCooldown = VeteransPlayer.StormVaultCooldownMax;
            Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(source, player.MountedCenter, dir,
                ModContent.ProjectileType<VeteransStormVaultProj>(), damage, knockback * 1.15f, player.whoAmI);
            return false;
        }

        return true;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = 0;
        string activeKey = null;
        if (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
        {
            var vp = Main.LocalPlayer.GetModPlayer<VeteransPlayer>();
            cd = vp.StormVaultCooldown;
            if (vp.GetActiveStormSpire() != null)
                activeKey = "Ascension.Veterans.Status.StormSpireActive";
        }
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.StormLance", new Color(164, 134, 255), cd, activeKey);
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<PowerSword>()
        .AddIngredient<BloodEmber>().AddIngredient<RotHeart>().AddIngredient<PrismEye>()
        .AddIngredient<DiscordPearl>().AddIngredient<TyrantFang>().AddIngredient<CrownShard>()
        .AddTile<ImperialForge>().Register();
}
