using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Content.Items.Weapons;

public abstract class FieldGun : ModItem
{
    protected abstract RayKind Kind { get; }
    protected virtual int Mana => 0;
    protected virtual float Kick => 1.4f;
    protected virtual float AltUseMult => 1f;
    protected virtual float AltManaMult => 1f;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
        if (this is WarpStaff) Item.staff[Type] = true;
    }

    protected void Gun(int w, int h, int damage, int interval, float knockback, int rarity, float speed = 1)
    {
        Item.width = w;
        Item.height = h;
        Item.damage = damage;
        Item.mana = Mana;
        Item.DamageType = Mana > 0 ? DamageClass.Magic : DamageClass.Ranged;
        Item.useTime = Item.useAnimation = interval;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.knockBack = knockback;
        Item.value = Item.sellPrice(gold: rarity);
        Item.rare = rarity;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<FieldRay>();
        Item.shootSpeed = speed;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? AltUseMult : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? AltUseMult : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2 && AltManaMult != 1f)
            mult *= AltManaMult;
    }

    public override Vector2? HoldoutOffset() => this is WarpStaff ? null : new Vector2(-9, -2);

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback)
    {
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 start = position + dir * (this is WarpStaff ? 51 : Item.width * .62f)
            - dir.RotatedBy(MathHelper.PiOver2) * (player.direction * player.gravDir * 3);
        if (Collision.CanHitLine(position, 1, 1, start, 1, 1))
            position = start;
    }

    protected virtual void ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int damage, float knockback) { }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            ShootAlt(player, source, position, velocity, damage, knockback);
            return false;
        }

        GunEffects.Recoil(player, position, velocity, FieldRay.DustFor(Kind), Kick);
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, (int)Kind);
        return false;
    }
}

public sealed class Lasgun : FieldGun
{
    protected override RayKind Kind => RayKind.Las;
    protected override float AltUseMult => 2.0f;
    public override void SetDefaults() => Gun(52, 22, 18, 12, 1.6f, ItemRarityID.Green);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<VeteransPlayer>().LasCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override void ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int damage, float knockback)
    {
        var vp = player.GetModPlayer<VeteransPlayer>();
        vp.LasCooldown = VeteransPlayer.LasHotshotCooldownMax;
        vp.LasVentTicks = 24;

        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        GunEffects.Recoil(player, position, velocity, DustID.RedTorch, 3.6f);
        if (player.whoAmI == Main.myPlayer && !player.mount.Active && player.grappling[0] < 0
            && player.GetModPlayer<WalkerPilot>().Model == Order.None)
        {
            player.velocity = VeteransUtil.SafeVelocity(player, player.velocity - dir * 2.0f);
        }

        Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<VeteransLasHotshotProj>(),
            Math.Max(1, (int)(damage * 2.35f)), knockback * 1.6f, player.whoAmI);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
            ? Main.LocalPlayer.GetModPlayer<VeteransPlayer>().LasCooldown : 0;
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.Lasgun", new Color(251, 86, 98), cd);
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddRecipeGroup(RecipeGroupID.IronBar, 8).AddIngredient(ItemID.Glass, 6)
            .AddIngredient(ItemID.FallenStar, 2).AddTile<ImperialForge>().Register();
    }
}

public sealed class GaussFlayer : FieldGun
{
    protected override RayKind Kind => RayKind.Gauss;
    protected override float AltUseMult => 1.65f;
    public override void SetDefaults() => Gun(60, 30, 48, 17, 2.8f, ItemRarityID.LightRed);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<VeteransPlayer>().GaussCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override void ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int damage, float knockback)
    {
        var vp = player.GetModPlayer<VeteransPlayer>();
        vp.GaussCooldown = VeteransPlayer.GaussArcCooldownMax;

        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        GunEffects.Recoil(player, position, velocity, DustID.GreenTorch, 3.2f);
        Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<VeteransGaussArcProj>(),
            Math.Max(1, (int)(damage * 1.45f)), knockback * 1.3f, player.whoAmI);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
            ? Main.LocalPlayer.GetModPlayer<VeteransPlayer>().GaussCooldown : 0;
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.GaussFlayer", new Color(132, 241, 84), cd);
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<Lasgun>().AddIngredient<NecrodermisShard>(8)
            .AddIngredient<DynastySigil>(2).AddTile<ImperialForge>().Register();
    }
}

public sealed class Meltagun : FieldGun
{
    protected override RayKind Kind => RayKind.Melta;
    protected override float Kick => 4.4f;
    protected override float AltUseMult => 1.45f;
    public override void SetDefaults() => Gun(60, 34, 86, 29, 7, ItemRarityID.LightRed);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<VeteransPlayer>().MeltaCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override void ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int damage, float knockback)
    {
        var vp = player.GetModPlayer<VeteransPlayer>();
        vp.MeltaCooldown = VeteransPlayer.MeltaLanceCooldownMax;
        vp.MeltaHeatGlowTicks = 120;

        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        GunEffects.Recoil(player, position, velocity, DustID.Torch, 5.5f);
        if (player.whoAmI == Main.myPlayer && !player.mount.Active && player.grappling[0] < 0
            && player.GetModPlayer<WalkerPilot>().Model == Order.None)
        {
            player.velocity = VeteransUtil.SafeVelocity(player, player.velocity - dir * 4.8f);
        }

        Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<VeteransMeltaLanceProj>(),
            Math.Max(1, (int)(damage * 1.55f)), knockback * 1.35f, player.whoAmI);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = 0;
        string activeKey = null;
        if (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
        {
            var vp = Main.LocalPlayer.GetModPlayer<VeteransPlayer>();
            cd = vp.MeltaCooldown;
            if (vp.GetActiveMeltaSlag() != null)
                activeKey = "Ascension.Veterans.Status.MeltaSlagActive";
        }
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.Meltagun", new Color(255, 134, 58), cd, activeKey);
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<CeramiteBar>(10).AddIngredient<HiveSynapse>(2)
            .AddIngredient<TyranidChitin>(6).AddIngredient(ItemID.HellstoneBar, 5).AddTile<ImperialForge>().Register();
    }
}

public sealed class SonicBlaster : FieldGun
{
    protected override RayKind Kind => RayKind.Sonic;
    protected override int Mana => 8;
    protected override float Kick => 3.3f;
    protected override float AltUseMult => 1.45f;
    protected override float AltManaMult => 2.25f;
    public override void SetDefaults() => Gun(58, 36, 59, 21, 8.5f, ItemRarityID.Pink, 10);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<VeteransPlayer>().SonicCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override void ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int damage, float knockback)
    {
        var vp = player.GetModPlayer<VeteransPlayer>();
        vp.SonicCooldown = VeteransPlayer.SonicPulseCooldownMax;

        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        GunEffects.Recoil(player, position, velocity, DustID.PinkTorch, 4.0f);
        Projectile.NewProjectile(source, position, dir * 16.5f, ModContent.ProjectileType<VeteransSonicPulseProj>(),
            damage, knockback, player.whoAmI);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
            ? Main.LocalPlayer.GetModPlayer<VeteransPlayer>().SonicCooldown : 0;
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.SonicBlaster", new Color(255, 118, 204), cd);
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<Resonator>(2).AddIngredient<RiftSeal>(1).AddIngredient<CeramiteBar>(6)
            .AddIngredient(ItemID.FallenStar, 4).AddTile<ImperialForge>().Register();
    }
}

public sealed class WarpStaff : FieldGun
{
    protected override RayKind Kind => RayKind.Warp;
    protected override int Mana => 12;
    protected override float AltUseMult => 1.50f;
    protected override float AltManaMult => 2.50f;
    public override void SetDefaults() => Gun(52, 52, 52, 26, 4, ItemRarityID.Pink, 11);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<VeteransPlayer>().WarpCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override void ShootAlt(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int damage, float knockback)
    {
        var vp = player.GetModPlayer<VeteransPlayer>();
        vp.WarpCooldown = VeteransPlayer.WarpRiftCooldownMax;
        player.AddBuff(ModContent.BuffType<VeteransWarpStrainDebuff>(), 180);

        // Collapse previous rift cleanly (cap 1 active per player)
        Projectile old = vp.GetActiveWarpRift();
        if (old != null)
        {
            old.timeLeft = 1;
            old.netUpdate = true;
        }

        Vector2 rawTarget = player.whoAmI == Main.myPlayer ? Main.MouseWorld : position + velocity.SafeNormalize(Vector2.UnitX * player.direction) * 240f;
        Vector2 delta = rawTarget - player.MountedCenter;
        float dist = Math.Clamp(delta.Length(), 48f, 440f);
        Vector2 dir = delta.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 spot = Targeting.End(player.MountedCenter, dir, dist);

        GunEffects.Recoil(player, position, velocity, DustID.PurpleTorch, 2.8f);
        int idx = Projectile.NewProjectile(source, spot, Vector2.Zero, ModContent.ProjectileType<VeteransWarpRiftProj>(),
            damage, knockback * 0.5f, player.whoAmI);
        if ((uint)idx < Main.maxProjectiles)
            vp.ActiveWarpRiftProj = idx;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        int cd = 0;
        string activeKey = null;
        object[] activeArgs = Array.Empty<object>();
        if (!Main.gameMenu && !Main.dedServ && Main.LocalPlayer.active)
        {
            var vp = Main.LocalPlayer.GetModPlayer<VeteransPlayer>();
            cd = vp.WarpCooldown;
            Projectile rift = vp.GetActiveWarpRift();
            if (rift != null)
            {
                activeKey = "Ascension.Veterans.Status.WarpRiftActive";
                activeArgs = new object[] { Math.Clamp((int)rift.ai[1], 0, 3) };
            }
        }
        VeteransUtil.AppendAltTooltips(Mod, tooltips, "Ascension.Veterans.Hint.WarpStaff", new Color(178, 122, 255), cd, activeKey, activeArgs);
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient<RunePlate>(2).AddIngredient<RiftSeal>()
            .AddIngredient<WarpEssence>(6).AddIngredient(ItemID.FallenStar, 5).AddTile<ImperialForge>().Register();
    }
}
