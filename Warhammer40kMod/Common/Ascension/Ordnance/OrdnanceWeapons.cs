using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Support;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

public abstract class OrdnanceWeapon : ModItem
{
    internal abstract int WeaponIndex { get; }
    public override string Texture => ArmorySprites.WeaponPath(WeaponIndex);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    protected void ConfigureHeavy(
        int damage, DamageClass damageClass, int useTime, float knockBack,
        int rarity, int goldValue, int shootType, float shootSpeed,
        int armorPen = 12, int mana = 0, bool useBoltAmmo = false)
    {
        Item.width = 62;
        Item.height = 34;
        Item.damage = damage;
        Item.DamageType = damageClass;
        Item.useTime = useTime;
        Item.useAnimation = useTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = knockBack;
        Item.ArmorPenetration = armorPen;
        Item.mana = mana;
        Item.rare = rarity;
        Item.value = Item.sellPrice(gold: goldValue);
        Item.autoReuse = true;
        Item.UseSound = null;
        Item.shoot = shootType;
        Item.shootSpeed = shootSpeed;
        if (useBoltAmmo)
            Item.useAmmo = ModContent.ItemType<BoltRound>();
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = OrdnanceArt.InventoryCenter(position, frame, origin, scale);
        OrdnanceArt.DrawWeaponIcon(spriteBatch, WeaponIndex, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        OrdnanceArt.DrawWeaponIcon(spriteBatch, WeaponIndex, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }

    protected void AddStatusLine(List<TooltipLine> tooltips, string keySuffix, Color color, params object[] args)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        tooltips.Add(new TooltipLine(Mod, "OrdnanceStatus_" + WeaponIndex, Words.Text("Ascension.Ordnance." + keySuffix, args))
        {
            OverrideColor = color
        });
    }
}

// =============================================================================
// TIER 1: SHOULDER ORDNANCE (Entry & Early Hardmode — Accessible Crafting)
// =============================================================================

/// <summary>
/// SealWeapon82 — Bastion Shoulder Launcher.
/// LMB: Krak high-velocity anti-armor rocket.
/// RMB: Frag airburst shell that detonates near cursor range into 5 staggered shrapnel sub-munitions.
/// </summary>
public sealed class SealWeapon82 : OrdnanceWeapon
{
    internal override int WeaponIndex => 82;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 56, damageClass: DamageClass.Ranged, useTime: 36, knockBack: 7.5f,
        rarity: ItemRarityID.Orange, goldValue: 2,
        shootType: ModContent.ProjectileType<OrdnanceRocketProj>(), shootSpeed: 14.5f,
        armorPen: 22, useBoltAmmo: true);

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 1.12f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 1.12f : 1f;
    public override bool CanConsumeAmmo(Item ammo, Player player) => Main.rand.NextFloat() >= 0.25f;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        bool frag = player.altFunctionUse == 2;
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 34f, -6f);
        float targetDist = MathHelper.Clamp(player.Distance(Main.MouseWorld), 140f, 640f);

        Vector2 vel = dir * (frag ? 12.2f : 15.8f);
        int finalDmg = frag ? Math.Max(1, (int)(damage * 0.84f)) : Math.Max(1, (int)(damage * 1.12f));

        Projectile.NewProjectile(source, muzzle, vel, ModContent.ProjectileType<OrdnanceRocketProj>(),
            finalDmg, knockback * (frag ? 0.85f : 1.15f), player.whoAmI,
            frag ? 1f : 0f, frag ? targetDist : 0f);

        var op = player.GetModPlayer<OrdnancePlayer>();
        op.RegisterShot(82, muzzle, dir, frag ? 0.95f : 1.15f,
            frag ? OrdnanceArt.HazardYellow : OrdnanceArt.HazardOrange, OrdnanceArt.SolarHot, 1.15f, 7);
        OrdnanceUtil.ApplyPhysicalRecoil(player, dir, frag ? 1.8f : 2.6f);

        BattleEffects.Play("Missile", muzzle, 0.72f, frag ? 0.08f : -0.14f, 3);
        BattleEffects.Kick(muzzle, frag ? 3.2f : 4.2f, 750f);
        if (!Main.dedServ)
        {
            // Backblast smoke vent behind shoulder tube
            Vector2 back = muzzle - dir * 40f;
            EngineEffects.SpawnSmoke(back, 3, 6f, 0.9f, new Color(46, 48, 56), OrdnanceArt.HazardOrange, 7f, 22);
            ArsenalFx.DirectionalSparks(muzzle, dir, DustID.Torch, 6, 4.5f, 0.35f, 1.1f);
        }
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(8)
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddIngredient(ItemID.Grenade, 12)
            .AddIngredient(ItemID.Torch, 8)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon83 — Reaper Heavy Autocannon.
/// LMB: Alternating twin-barrel fire that spins up cadence; every 4th shell is an HE tracer.
/// RMB: Armored Firing Brace (knockback resist + defense) and 4-round synchronized Flak Burst volley.
/// </summary>
public sealed class SealWeapon83 : OrdnanceWeapon
{
    internal override int WeaponIndex => 83;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 42, damageClass: DamageClass.Ranged, useTime: 16, knockBack: 5.2f,
        rarity: ItemRarityID.LightRed, goldValue: 4,
        shootType: ModContent.ProjectileType<OrdnanceAutocannonProj>(), shootSpeed: 17f,
        armorPen: 16, useBoltAmmo: true);

    public override bool AltFunctionUse(Player player) =>
        player.GetModPlayer<OrdnancePlayer>().BraceCooldown <= 0;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<OrdnancePlayer>().BraceCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override float UseTimeMultiplier(Player player)
    {
        if (player.altFunctionUse == 2) return 1.55f;
        float spin = player.GetModPlayer<OrdnancePlayer>().AutocannonSpin;
        return MathHelper.Lerp(1f, 0.65f, spin);
    }

    public override float UseAnimationMultiplier(Player player) => UseTimeMultiplier(player);

    public override bool CanConsumeAmmo(Item ammo, Player player)
    {
        if (player.HasBuff<OrdnanceBraceBuff>() || player.GetModPlayer<OrdnancePlayer>().AutocannonSpin > 0.55f)
            return Main.rand.NextFloat() >= 0.40f;
        return true;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 perp = new(-dir.Y, dir.X);

        if (player.altFunctionUse == 2)
        {
            op.BraceCooldown = 58;
            player.AddBuff(ModContent.BuffType<OrdnanceBraceBuff>(), 110);

            float flakRange = MathHelper.Clamp(player.Distance(Main.MouseWorld), 150f, 620f);
            Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 38f, -2f);

            for (int i = 0; i < 4; i++)
            {
                float spread = (i - 1.5f) * 0.055f;
                Vector2 v = dir.RotatedBy(spread) * (16.5f + (i % 2) * 1.1f);
                Vector2 barrel = muzzle + perp * ((i % 2 == 0 ? -4f : 4f) * player.direction);
                Projectile.NewProjectile(source, barrel, v, ModContent.ProjectileType<OrdnanceAutocannonProj>(),
                    Math.Max(1, (int)(damage * 0.78f)), knockback * 0.9f, player.whoAmI,
                    2f, flakRange + (i - 1.5f) * 26f);
            }

            op.RegisterShot(83, muzzle, dir, 1.1f, OrdnanceArt.HazardOrange, OrdnanceArt.SolarHot, 1.25f, 7);
            OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 1.6f);
            BattleEffects.Play("Burst", muzzle, 0.74f, -0.16f, 3);
            BattleEffects.Play("Servo", player.Center, 0.52f, -0.12f, 2);
            BattleEffects.Kick(muzzle, 4.0f, 780f);
            OrdnanceUtil.EjectHeavyBrass(player, muzzle, dir, oversized: true);
            OrdnanceUtil.EjectHeavyBrass(player, muzzle, dir, oversized: true);
            return false;
        }

        op.AutocannonSpin = MathF.Min(1f, op.AutocannonSpin + 0.16f);
        op.AutocannonSpinDecay = 32;
        int step = ++op.AutocannonCounter;
        bool heTracer = step % 4 == 0;
        float barrelSide = (step & 1) == 0 ? -4f : 4f;
        float jitter = Main.rand.NextFloat(-0.028f, 0.028f) * (player.HasBuff<OrdnanceBraceBuff>() ? 0.35f : 1f);
        Vector2 shotDir = dir.RotatedBy(jitter);
        Vector2 mPos = OrdnanceUtil.SafeMuzzle(player, shotDir, 38f, -2f) + perp * (barrelSide * player.direction);

        Projectile.NewProjectile(source, mPos, shotDir * (heTracer ? 18.8f : 17.2f),
            ModContent.ProjectileType<OrdnanceAutocannonProj>(),
            heTracer ? Math.Max(1, (int)(damage * 1.28f)) : damage,
            knockback * (heTracer ? 1.25f : 1f), player.whoAmI, heTracer ? 1f : 0f, 0f);

        op.RegisterShot(83, mPos, shotDir, heTracer ? 0.85f : 0.52f,
            heTracer ? OrdnanceArt.HotCrimson : OrdnanceArt.HazardOrange, OrdnanceArt.SolarHot, heTracer ? 1.05f : 0.82f, 5);
        if (!player.HasBuff<OrdnanceBraceBuff>())
            OrdnanceUtil.ApplyPhysicalRecoil(player, shotDir, heTracer ? 0.9f : 0.45f);

        BattleEffects.Play("Bolt", mPos, heTracer ? 0.64f : 0.48f, heTracer ? -0.22f : -0.06f + op.AutocannonSpin * 0.14f, 4);
        BattleEffects.Kick(mPos, heTracer ? 2.5f : 1.4f, 620f);
        OrdnanceUtil.EjectHeavyBrass(player, mPos, shotDir, oversized: heTracer);
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        var op = Main.LocalPlayer.GetModPlayer<OrdnancePlayer>();
        if (Main.LocalPlayer.HasBuff<OrdnanceBraceBuff>())
            AddStatusLine(tooltips, "Status.BraceActive", OrdnanceArt.HazardYellow);
        else if (op.BraceCooldown > 0)
            AddStatusLine(tooltips, "Status.CooldownSec", OrdnanceArt.SteelMid, (op.BraceCooldown / 60f).ToString("0.0"));
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(12)
            .AddIngredient<BoltRound>(50)
            .AddIngredient(ItemID.HellstoneBar, 8)
            .AddIngredient(ItemID.IllegalGunParts, 1)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon84 — Earthshaker Siege Mortar.
/// LMB: High-arc tremor shell triggering safe ground shockwaves + 2 delayed aftershocks.
/// RMB: Spotting flare designating a 3-point rolling bombardment corridor (max 1 active corridor).
/// </summary>
public sealed class SealWeapon84 : OrdnanceWeapon
{
    internal override int WeaponIndex => 84;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 88, damageClass: DamageClass.Ranged, useTime: 40, knockBack: 9f,
        rarity: ItemRarityID.LightRed, goldValue: 5,
        shootType: ModContent.ProjectileType<OrdnanceMortarProj>(), shootSpeed: 13.5f,
        armorPen: 24, useBoltAmmo: true);

    public override bool AltFunctionUse(Player player) =>
        player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceMortarFlareProj>()] == 0;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 &&
            player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceMortarFlareProj>()] > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.72f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.72f : 1f;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 30f, -4f);

        if (player.altFunctionUse == 2)
        {
            Vector2 aim = OrdnanceUtil.ClampAim(player, Main.MouseWorld, 680f);
            Vector2 pad = OrdnanceUtil.SnapToGround(aim);
            float sweepDir = pad.X >= player.Center.X ? 1f : -1f;

            Projectile.NewProjectile(source, pad, Vector2.Zero,
                ModContent.ProjectileType<OrdnanceMortarFlareProj>(),
                Math.Max(1, (int)(damage * 0.88f)), knockback * 0.9f, player.whoAmI, sweepDir, 0f);

            op.RegisterShot(84, muzzle, dir, 0.55f, OrdnanceArt.HazardYellow, OrdnanceArt.SolarHot, 0.85f, 5);
            BattleEffects.Play("Lock", pad, 0.70f, 0.05f, 2);
            BattleEffects.Play("Spit", muzzle, 0.52f, -0.15f, 2);
            return false;
        }

        // High-arc lofted siege shell
        Vector2 lob = velocity + new Vector2(0f, -2.6f * player.gravDir);
        Projectile.NewProjectile(source, muzzle, lob, ModContent.ProjectileType<OrdnanceMortarProj>(),
            damage, knockback, player.whoAmI, 0f, 0f);

        op.RegisterShot(84, muzzle, dir, 1.2f, OrdnanceArt.HazardOrange, OrdnanceArt.SolarHot, 1.25f, 7);
        OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 2.2f);
        BattleEffects.Play("Hammer", muzzle, 0.74f, -0.24f, 3);
        BattleEffects.Kick(muzzle, 4.2f, 820f);
        if (!Main.dedServ)
        {
            EngineEffects.SpawnSmoke(muzzle, 4, 8f, 1.2f, new Color(40, 42, 48), OrdnanceArt.HazardOrange, 8f, 26);
        }
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient<TyranidChitin>(8)
            .AddIngredient<HiveSynapse>(1)
            .AddIngredient(ItemID.ExplosivePowder, 15)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// TIER 2: HEAVY BEAMS, CLUSTER ORDNANCE & DEPLOYED EMPLACEMENTS
// =============================================================================

/// <summary>
/// SealWeapon85 — Predator Twin Lascannon.
/// LMB: Instant twin-parallel high-penetration crimson laser beam.
/// RMB: Hold or tap to lock converging focus rails -> overcharged piercing ruby lance (2.35x damage).
/// </summary>
public sealed class SealWeapon85 : OrdnanceWeapon
{
    internal override int WeaponIndex => 85;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 112, damageClass: DamageClass.Ranged, useTime: 28, knockBack: 6f,
        rarity: ItemRarityID.Pink, goldValue: 7,
        shootType: ModContent.ProjectileType<OrdnanceLascannonProj>(), shootSpeed: 16f,
        armorPen: 36);

    public override bool AltFunctionUse(Player player) =>
        player.GetModPlayer<OrdnancePlayer>().LascannonFocusCooldown <= 0
        && player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceLascannonFocusProj>()] == 0;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceLascannonFocusProj>()] > 0)
            return false;
        if (player.altFunctionUse == 2 && player.GetModPlayer<OrdnancePlayer>().LascannonFocusCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 40f, -2f);

        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(source, muzzle, dir,
                ModContent.ProjectileType<OrdnanceLascannonFocusProj>(),
                damage, knockback * 1.4f, player.whoAmI, 0f, 0f);
            BattleEffects.Play("Lock", muzzle, 0.56f, 0.16f, 2);
            return false;
        }

        Vector2 end = Targeting.End(muzzle, dir, 760f);
        float len = MathF.Max(20f, muzzle.Distance(end));
        Projectile.NewProjectile(source, muzzle, dir, ModContent.ProjectileType<OrdnanceLascannonProj>(),
            damage, knockback, player.whoAmI, len, 0f);

        op.RegisterShot(85, muzzle, dir, 0.95f, OrdnanceArt.HotCrimson, OrdnanceArt.SolarHot, 1.1f, 6);
        OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 1.3f);
        BattleEffects.Play("Las", muzzle, 0.78f, -0.22f, 3);
        BattleEffects.Kick(muzzle, 3.0f, 760f);
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int cd = Main.LocalPlayer.GetModPlayer<OrdnancePlayer>().LascannonFocusCooldown;
        if (cd > 0)
            AddStatusLine(tooltips, "Status.CooldownSec", OrdnanceArt.HotRuby, (cd / 60f).ToString("0.0"));
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<Lasgun>(1)
            .AddIngredient<CeramiteBar>(12)
            .AddIngredient<DynastySigil>(2)
            .AddIngredient<NecrodermisShard>(8)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon86 — Whirlwind Cluster Pod.
/// LMB: Lofted carrier rocket that splits mid-flight into 6 staggered cluster bomblets.
/// RMB: 4-missile low-altitude guided saturation fan for rapid crowd clearing.
/// </summary>
public sealed class SealWeapon86 : OrdnanceWeapon
{
    internal override int WeaponIndex => 86;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 94, damageClass: DamageClass.Ranged, useTime: 36, knockBack: 6.5f,
        rarity: ItemRarityID.Pink, goldValue: 8,
        shootType: ModContent.ProjectileType<OrdnanceClusterCarrierProj>(), shootSpeed: 14f,
        armorPen: 26, useBoltAmmo: true);

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 1.18f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 1.18f : 1f;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 30f, -8f);

        if (player.altFunctionUse == 2)
        {
            for (int i = 0; i < 4; i++)
            {
                float fan = (i - 1.5f) * 0.14f;
                Vector2 v = dir.RotatedBy(fan) * (12.8f + (i % 2) * 1.2f);
                Projectile.NewProjectile(source, muzzle, v,
                    ModContent.ProjectileType<OrdnanceMicroMissileProj>(),
                    Math.Max(1, (int)(damage * 0.46f)), knockback * 0.65f, player.whoAmI, 0f, 0f);
            }

            op.RegisterShot(86, muzzle, dir, 1.0f, OrdnanceArt.HazardYellow, OrdnanceArt.SolarHot, 1.15f, 6);
            OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 1.9f);
            BattleEffects.Play("Missile", muzzle, 0.70f, 0.14f, 4);
            BattleEffects.Kick(muzzle, 3.2f, 750f);
            return false;
        }

        // Lofted carrier rocket splits above cursor distance
        float splitDist = MathHelper.Clamp(player.Distance(Main.MouseWorld), 180f, 620f);
        Vector2 climbVel = dir * 13.8f + new Vector2(0f, -2.4f * player.gravDir);
        Projectile.NewProjectile(source, muzzle, climbVel,
            ModContent.ProjectileType<OrdnanceClusterCarrierProj>(),
            damage, knockback, player.whoAmI, splitDist, 0f);

        op.RegisterShot(86, muzzle, dir, 1.1f, OrdnanceArt.HazardOrange, OrdnanceArt.SolarHot, 1.2f, 7);
        OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 2.2f);
        BattleEffects.Play("Missile", muzzle, 0.78f, -0.18f, 3);
        BattleEffects.Kick(muzzle, 3.8f, 820f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<AirstrikePod>(1)
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient<HiveSynapse>(2)
            .AddIngredient(ItemID.SoulofMight, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon87 — Tarantula Heavy Sentry.
/// LMB: Deploy armored twin-autocannon sentry at grounded cursor (max 2 active).
/// RMB: Fire-Control Focus Order — all sentries immediately swivel and fire a 3-rocket overdrive salvo.
/// </summary>
public sealed class SealWeapon87 : OrdnanceWeapon
{
    public const int MaxSentries = 2;
    internal override int WeaponIndex => 87;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 84, damageClass: DamageClass.Ranged, useTime: 26, knockBack: 5.5f,
        rarity: ItemRarityID.Pink, goldValue: 8,
        shootType: ModContent.ProjectileType<OrdnanceSentryProj>(), shootSpeed: 10f,
        armorPen: 22);

    public override bool AltFunctionUse(Player player) =>
        CountSentries(player) > 0 && player.GetModPlayer<OrdnancePlayer>().SentryOrderCooldown <= 0;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return CountSentries(player) > 0 && player.GetModPlayer<OrdnancePlayer>().SentryOrderCooldown <= 0;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 aim = OrdnanceUtil.ClampAim(player, Main.MouseWorld, OrdnanceUtil.MaxDeployRange);

        if (player.altFunctionUse == 2)
        {
            List<Projectile> sentries = CollectSentries(player);
            if (sentries.Count == 0) return false;
            op.SentryOrderCooldown = 140;

            for (int i = 0; i < sentries.Count; i++)
            {
                Projectile s = sentries[i];
                s.ai[0] = aim.X;
                s.ai[1] = aim.Y;
                s.ai[2] = 36f + i * 8f; // Staggered 3-rocket overdrive salvo timer
                s.netUpdate = true;
            }

            BattleEffects.Play("Lock", aim, 0.72f, 0.12f, 2);
            BattleEffects.Play("Servo", player.Center, 0.56f, 0.14f, 2);
            if (!Main.dedServ)
                EngineEffects.SpawnShockwave(aim, 10f, 54f, OrdnanceArt.HazardYellow, OrdnanceArt.SolarHot, 14, grounded: false);
            return false;
        }

        // Enforce cap of 2 active sentries: oldest cleanly salvages
        List<Projectile> existing = CollectSentries(player);
        if (existing.Count >= MaxSentries)
        {
            existing.Sort((a, b) => a.localAI[0].CompareTo(b.localAI[0]));
            existing[0].Kill();
        }

        Vector2 spot = OrdnanceUtil.SnapToGround(aim, 24, 8) - new Vector2(0f, 16f);
        int idx = Projectile.NewProjectile(source, spot, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceSentryProj>(), damage, knockback, player.whoAmI, 0f, 0f, 0f);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].localAI[0] = ++op.SentrySerial;

        BattleEffects.Play("Landing", spot, 0.68f, 0.08f, 2);
        BattleEffects.Play("Servo", spot, 0.58f, -0.06f, 2);
        BattleEffects.Kick(spot, 2.8f, 650f);
        if (!Main.dedServ)
            EngineEffects.SpawnShockwave(spot + new Vector2(0f, 14f), 8f, 48f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 12, grounded: true);
        return false;
    }

    internal static int CountSentries(Player player)
    {
        int t = ModContent.ProjectileType<OrdnanceSentryProj>();
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.type == t) count++;
        return count;
    }

    private static List<Projectile> CollectSentries(Player player)
    {
        int t = ModContent.ProjectileType<OrdnanceSentryProj>();
        List<Projectile> list = new();
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.type == t) list.Add(p);
        return list;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int active = CountSentries(Main.LocalPlayer);
        AddStatusLine(tooltips, "Status.Sentries", active > 0 ? OrdnanceArt.CyanMid : OrdnanceArt.SteelMid, active, MaxSentries);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient<RageCog>(2)
            .AddIngredient<RiftSeal>(1)
            .AddIngredient(ItemID.SoulofSight, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// TIER 3: CHARGED HEAVY CANNONS (Gated by 2.0 Victories via Condition)
// =============================================================================

/// <summary>
/// SealWeapon88 — Valkyrie Rail Cannon (Gated by Works Site Cleared — bit 18).
/// LMB: Hold to charge 3 electromagnetic rail stages -> hypersonic piercing sabot with Mach rings & heavy recoil.
/// RMB: Instant snap-shot bolt + close-range magnetic vent shockcone pushing back nearby hostiles.
/// </summary>
public sealed class SealWeapon88 : OrdnanceWeapon
{
    internal override int WeaponIndex => 88;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 148, damageClass: DamageClass.Ranged, useTime: 26, knockBack: 9.5f,
        rarity: ItemRarityID.Lime, goldValue: 11,
        shootType: ModContent.ProjectileType<OrdnanceRailSlugProj>(), shootSpeed: 22f,
        armorPen: 48, useBoltAmmo: true);

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceChargeProj>()] > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.85f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.85f : 1f;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 40f, -2f);

        if (player.altFunctionUse == 2)
        {
            // Fast uncharged rail bolt
            Projectile.NewProjectile(source, muzzle, dir * 22f,
                ModContent.ProjectileType<OrdnanceRailSlugProj>(),
                Math.Max(1, (int)(damage * 0.62f)), knockback * 0.85f, player.whoAmI, 0f, 0f);

            // Magnetic vent cone blast if off cooldown
            if (op.RailVentCooldown <= 0)
            {
                op.RailVentCooldown = 50;
                Projectile.NewProjectile(source, muzzle + dir * 24f, dir * 4f,
                    ModContent.ProjectileType<OrdnanceBlastProj>(),
                    Math.Max(1, (int)(damage * 0.72f)), 11f, player.whoAmI,
                    (float)OrdnanceBlastKind.MagneticVent, 110f);
                BattleEffects.Play("Wave", muzzle, 0.66f, 0.14f, 2);
            }

            op.RegisterShot(88, muzzle, dir, 0.85f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 1.0f, 5);
            OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 2.0f);
            BattleEffects.Play("Gauss", muzzle, 0.68f, 0.18f, 3);
            BattleEffects.Kick(muzzle, 2.8f, 700f);
            return false;
        }

        // Start 3-stage hold-to-charge rail sequence
        Projectile.NewProjectile(source, muzzle, dir,
            ModContent.ProjectileType<OrdnanceChargeProj>(), damage, knockback, player.whoAmI, 88f, 0f);
        BattleEffects.Play("Gauss", muzzle, 0.42f, -0.32f, 2);
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient<GaussFlayer>(1)
            .AddIngredient<CeramiteBar>(16)
            .AddIngredient<CrownShard>(1)
            .AddIngredient<NecrodermisShard>(10)
            .AddTile<ImperialForge>();
        OrdnanceUtil.AddVictoryCondition(r, "Cond.Works", () => Conquest.Won(18));
        r.Register();
    }
}

/// <summary>
/// SealWeapon89 — Singularity Grav-Cannon (Gated by Enhanced Overlord Arena Victory — bit 5).
/// LMB: Launches a pulsing Graviton Well that gently draws non-boss hostiles inward before imploding (max 2).
/// RMB: Instant staggered Singularity Collapse across all active Graviton Wells with armor-crushing bonus damage.
/// </summary>
public sealed class SealWeapon89 : OrdnanceWeapon
{
    public const int MaxWells = 2;
    internal override int WeaponIndex => 89;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 156, damageClass: DamageClass.Magic, useTime: 34, knockBack: 6f,
        rarity: ItemRarityID.Yellow, goldValue: 13,
        shootType: ModContent.ProjectileType<OrdnanceGravWellProj>(), shootSpeed: 10.5f,
        armorPen: 40, mana: 18);

    public override bool AltFunctionUse(Player player) =>
        CountGravWells(player) > 0 && player.GetModPlayer<OrdnancePlayer>().GravCollapseCooldown <= 0;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return CountGravWells(player) > 0 && player.GetModPlayer<OrdnancePlayer>().GravCollapseCooldown <= 0;
        return base.CanUseItem(player);
    }

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2) mult *= 0.50f;
    }

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.58f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.58f : 1f;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 34f, -2f);

        if (player.altFunctionUse == 2)
        {
            List<Projectile> wells = CollectGravWells(player);
            if (wells.Count == 0) return false;
            op.GravCollapseCooldown = 28;

            for (int i = 0; i < wells.Count; i++)
            {
                wells[i].ai[1] = 1f; // Empowered early collapse flag
                wells[i].timeLeft = 2 + i * 5;
                wells[i].netUpdate = true;
            }

            op.RegisterShot(89, muzzle, dir, 0.7f, OrdnanceArt.VioletMid, OrdnanceArt.VioletHot, 1.0f, 6);
            BattleEffects.Play("Rift", player.Center, 0.72f, 0.16f, 2);
            BattleEffects.Kick(player.Center, 3.0f, 760f);
            return false;
        }

        List<Projectile> existing = CollectGravWells(player);
        if (existing.Count >= MaxWells)
        {
            existing.Sort((a, b) => a.localAI[0].CompareTo(b.localAI[0]));
            existing[0].timeLeft = 2;
            existing[0].netUpdate = true;
        }

        int idx = Projectile.NewProjectile(source, muzzle, dir * 10.5f,
            ModContent.ProjectileType<OrdnanceGravWellProj>(), damage, knockback, player.whoAmI, 0f, 0f);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].localAI[0] = ++op.GravSerial;

        op.RegisterShot(89, muzzle, dir, 1.0f, OrdnanceArt.VioletMid, OrdnanceArt.VioletHot, 1.1f, 6);
        OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 1.6f);
        BattleEffects.Play("Warp", muzzle, 0.72f, -0.22f, 3);
        BattleEffects.Kick(muzzle, 3.0f, 750f);
        return false;
    }

    internal static int CountGravWells(Player player)
    {
        int t = ModContent.ProjectileType<OrdnanceGravWellProj>();
        int c = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.type == t) c++;
        return c;
    }

    private static List<Projectile> CollectGravWells(Player player)
    {
        int t = ModContent.ProjectileType<OrdnanceGravWellProj>();
        List<Projectile> list = new();
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.type == t) list.Add(p);
        return list;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int w = CountGravWells(Main.LocalPlayer);
        AddStatusLine(tooltips, "Status.GravWells", w > 0 ? OrdnanceArt.VioletMid : OrdnanceArt.SteelMid, w, MaxWells);
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient<CeramiteBar>(16)
            .AddIngredient<CrownShard>(2)
            .AddIngredient<PrismEye>(1)
            .AddIngredient<WarpEssence>(10)
            .AddTile<ImperialForge>();
        OrdnanceUtil.AddVictoryCondition(r, "Cond.Overlord", () => Conquest.Won(5));
        r.Register();
    }
}

/// <summary>
/// SealWeapon90 — Sunfury Plasma Siege Cannon (Gated by Hive Interior Victory — bit 6).
/// LMB: Hold to charge -> heavy arcing solar plasma mortar leaving a safe 2.5s thermal ember pool.
/// RMB: Thermal Vent Sweep — vents stored heat in a sweeping frontal plasma arc, clears overheat, grants Vented surge buff.
/// </summary>
public sealed class SealWeapon90 : OrdnanceWeapon
{
    internal override int WeaponIndex => 90;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 182, damageClass: DamageClass.Magic, useTime: 30, knockBack: 9f,
        rarity: ItemRarityID.Yellow, goldValue: 14,
        shootType: ModContent.ProjectileType<OrdnancePlasmaSiegeProj>(), shootSpeed: 14.5f,
        armorPen: 44, mana: 22);

    public override bool AltFunctionUse(Player player) =>
        player.GetModPlayer<OrdnancePlayer>().SiegeVentCooldown <= 0;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceChargeProj>()] > 0)
            return false;
        var op = player.GetModPlayer<OrdnancePlayer>();
        if (player.altFunctionUse == 2)
            return op.SiegeVentCooldown <= 0;
        return op.SiegeOverheatTicks <= 0;
    }

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2) mult *= 0.45f;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 38f, -4f);

        if (player.altFunctionUse == 2)
        {
            float vented = op.SiegeHeat;
            op.SiegeHeat = 0f;
            op.SiegeOverheatTicks = 0;
            op.SiegeVentCooldown = 72;

            float bonus = 0.72f + (vented / 100f) * 0.85f;
            int sweepDmg = Math.Max(1, (int)(damage * bonus));
            for (int i = -1; i <= 1; i++)
            {
                Vector2 v = dir.RotatedBy(i * 0.22f) * 14f;
                Projectile.NewProjectile(source, muzzle, v,
                    ModContent.ProjectileType<OrdnanceVentArcProj>(),
                    sweepDmg, knockback * 1.1f, player.whoAmI, vented / 100f, 0f);
            }

            if (vented >= 20f)
                player.AddBuff(ModContent.BuffType<OrdnanceVentedBuff>(), 240);

            op.RegisterShot(90, muzzle, dir, 1.15f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 1.3f, 8);
            OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 2.8f);
            BattleEffects.Play("Melta", muzzle, 0.76f, 0.10f, 2);
            BattleEffects.Play("Wave", muzzle, 0.62f, -0.10f, 2);
            BattleEffects.Kick(muzzle, 4.2f, 820f);
            return false;
        }

        Projectile.NewProjectile(source, muzzle, dir,
            ModContent.ProjectileType<OrdnanceChargeProj>(), damage, knockback, player.whoAmI, 90f, 0f);
        BattleEffects.Play("Melta", muzzle, 0.45f, -0.28f, 2);
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        var op = Main.LocalPlayer.GetModPlayer<OrdnancePlayer>();
        Color c = op.SiegeOverheatTicks > 0 ? OrdnanceArt.HotCrimson : op.SiegeHeat >= 65f ? OrdnanceArt.HazardOrange : OrdnanceArt.CyanMid;
        AddStatusLine(tooltips, "Status.SiegeHeat", c, (int)MathF.Round(op.SiegeHeat));
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient<PlasmaGun>(1)
            .AddIngredient<Meltagun>(1)
            .AddIngredient<CeramiteBar>(18)
            .AddIngredient<TyrantFang>(2)
            .AddIngredient<RotHeart>(1)
            .AddTile<ImperialForge>();
        OrdnanceUtil.AddVictoryCondition(r, "Cond.HiveInterior", () => Conquest.Won(6));
        r.Register();
    }
}

// =============================================================================
// TIER 4: STAGED ORBITAL FIRE & DELAYED SUPERWEAPONS (Endgame Pinnacle)
// =============================================================================

/// <summary>
/// SealWeapon91 — Macro-Battery Designator (Gated by Cross-Region Finale — bit 7).
/// LMB: Marks a 360px horizontal bombardment corridor -> 0.9s warning -> 5 staggered orbital macro-shells.
/// RMB: Danger-Close Pinpoint Salvo -> 0.55s lock -> 3 stacked high-AP bunker-buster shells onto exact spot.
/// </summary>
public sealed class SealWeapon91 : OrdnanceWeapon
{
    internal override int WeaponIndex => 91;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 215, damageClass: DamageClass.Ranged, useTime: 28, knockBack: 10f,
        rarity: ItemRarityID.Cyan, goldValue: 18,
        shootType: ModContent.ProjectileType<OrdnanceBarrageBeaconProj>(), shootSpeed: 10f,
        armorPen: 50);

    public override bool AltFunctionUse(Player player) => CanCallBarrage(player);
    public override bool CanUseItem(Player player) => CanCallBarrage(player) && base.CanUseItem(player);

    private static bool CanCallBarrage(Player player) =>
        player.GetModPlayer<OrdnancePlayer>().BarrageCooldown <= 0
        && player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceBarrageBeaconProj>()] < 2;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        bool pinpoint = player.altFunctionUse == 2;
        op.BarrageCooldown = pinpoint ? 78 : 112;

        Vector2 aim = OrdnanceUtil.ClampAim(player, Main.MouseWorld, OrdnanceUtil.MaxOrbitalRange);
        Vector2 pad = OrdnanceUtil.SnapToGround(aim);
        Vector2 dir = (pad - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 34f, -4f);

        float sweepDir = pad.X >= player.Center.X ? 1f : -1f;
        Projectile.NewProjectile(source, pad, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBarrageBeaconProj>(),
            damage, knockback, player.whoAmI, pinpoint ? 1f : 0f, sweepDir);

        op.RegisterShot(91, muzzle, dir, 0.55f, OrdnanceArt.HazardYellow, OrdnanceArt.SolarHot, 0.9f, 6);
        BattleEffects.Play("Lock", pad, 0.80f, pinpoint ? 0.16f : 0f, 2);
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int cd = Main.LocalPlayer.GetModPlayer<OrdnancePlayer>().BarrageCooldown;
        AddStatusLine(tooltips, cd > 0 ? "Status.OrbitalWait" : "Status.OrbitalReady",
            cd > 0 ? OrdnanceArt.HazardOrange : OrdnanceArt.BrassBright, (cd / 60f).ToString("0.0"));
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient<OrbitalTargeter>(1)
            .AddIngredient<CeramiteBar>(20)
            .AddIngredient<BloodEmber>(2)
            .AddIngredient<DiscordPearl>(2)
            .AddIngredient<RiftSeal>(3)
            .AddTile<ImperialForge>();
        OrdnanceUtil.AddVictoryCondition(r, "Cond.Finale", () => Conquest.Won(7));
        r.Register();
    }
}

/// <summary>
/// SealWeapon92 — Aegis Lance Relayer (Gated by Titan Built — bit 22).
/// LMB: Staged 4-beat orbital lance convergence (warning -> sky rift tear -> sustained stepped column -> cooling bed).
/// RMB: Scissoring Twin Orbital Lances sweeping inward from ±190px to meet in a pressurized collar blast.
/// </summary>
public sealed class SealWeapon92 : OrdnanceWeapon
{
    internal override int WeaponIndex => 92;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 260, damageClass: DamageClass.Magic, useTime: 30, knockBack: 11f,
        rarity: ItemRarityID.Red, goldValue: 22,
        shootType: ModContent.ProjectileType<OrdnanceOrbitalLanceProj>(), shootSpeed: 10f,
        armorPen: 62, mana: 36);

    public override bool AltFunctionUse(Player player) => CanCallLance(player);
    public override bool CanUseItem(Player player) => CanCallLance(player) && base.CanUseItem(player);

    private static bool CanCallLance(Player player) =>
        player.GetModPlayer<OrdnancePlayer>().LanceCooldown <= 0
        && player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceOrbitalLanceProj>()] < 1;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2) mult *= 1.12f;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        bool scissor = player.altFunctionUse == 2;
        op.LanceCooldown = scissor ? 130 : 150;

        Vector2 aim = OrdnanceUtil.ClampAim(player, Main.MouseWorld, OrdnanceUtil.MaxOrbitalRange);
        Vector2 pad = OrdnanceUtil.SnapToGround(aim);
        Vector2 dir = (pad - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 36f, -4f);

        Projectile.NewProjectile(source, pad, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceOrbitalLanceProj>(),
            damage, knockback, player.whoAmI, scissor ? 1f : 0f, 0f);

        op.RegisterShot(92, muzzle, dir, 0.70f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 1.05f, 7);
        BattleEffects.Play("Lock", pad, 0.84f, scissor ? 0.14f : -0.06f, 2);
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int cd = Main.LocalPlayer.GetModPlayer<OrdnancePlayer>().LanceCooldown;
        AddStatusLine(tooltips, cd > 0 ? "Status.OrbitalWait" : "Status.OrbitalReady",
            cd > 0 ? OrdnanceArt.CyanDeep : OrdnanceArt.CyanHot, (cd / 60f).ToString("0.0"));
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient<OrbitalTargeter>(1)
            .AddIngredient<CeramiteBar>(24)
            .AddIngredient<TyrantFang>(2)
            .AddIngredient<CrownShard>(2)
            .AddIngredient<BloodEmber>(2)
            .AddTile<ImperialForge>();
        OrdnanceUtil.AddVictoryCondition(r, "Cond.Titan", () => Conquest.Won(22));
        r.Register();
    }
}

/// <summary>
/// SealWeapon93 — Cyclonic Dawn Superweapon (Gated by Any Final Avatar Victory — bits 8..11).
/// LMB: Launches a 4-stage delayed Cyclonic Exterminatus Beacon (Anchor -> Atmospheric Bore -> Staggered Solar Pillars -> Cooling Field).
/// RMB: If a Cyclonic Beacon is currently arming, triggers immediate Emergency Overdrive Detonation (0 mana);
///      otherwise fires a fast Delayed Solar Lance Spear that impales and erupts after 0.55s.
/// </summary>
public sealed class SealWeapon93 : OrdnanceWeapon
{
    internal override int WeaponIndex => 93;

    public override void SetDefaults() => ConfigureHeavy(
        damage: 340, damageClass: DamageClass.Magic, useTime: 34, knockBack: 12f,
        rarity: ItemRarityID.Purple, goldValue: 30,
        shootType: ModContent.ProjectileType<OrdnanceCyclonicProj>(), shootSpeed: 15f,
        armorPen: 75, mana: 50);

    public override bool AltFunctionUse(Player player)
    {
        if (FindArmingCyclonic(player) != null)
            return true;
        return player.GetModPlayer<OrdnancePlayer>().SuperweaponCooldown <= 0;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return AltFunctionUse(player);
        return player.GetModPlayer<OrdnancePlayer>().SuperweaponCooldown <= 0
            && player.ownedProjectileCounts[ModContent.ProjectileType<OrdnanceCyclonicProj>()] < 1;
    }

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse != 2) return;
        if (FindArmingCyclonic(player) != null)
            mult = 0f;
        else
            mult *= 0.44f;
    }

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.56f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.56f : 1f;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var op = player.GetModPlayer<OrdnancePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = OrdnanceUtil.SafeMuzzle(player, dir, 38f, -6f);

        if (player.altFunctionUse == 2)
        {
            Projectile arming = FindArmingCyclonic(player);
            if (arming != null)
            {
                // Immediate Emergency Overdrive jump straight to Stage 3 eruption (at 82% scale)
                arming.ai[0] = 1f; // Emergency overdrive flag
                arming.ai[1] = 104f; // Jumps to ignition beat
                arming.netUpdate = true;

                op.RegisterShot(93, muzzle, dir, 0.85f, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot, 1.1f, 6);
                BattleEffects.Play("Overload", arming.Center, 0.82f, 0.15f, 2);
                BattleEffects.Kick(arming.Center, 4.5f, 1100f);
                return false;
            }

            op.SuperweaponCooldown = 86;
            Projectile.NewProjectile(source, muzzle, dir * 19.5f,
                ModContent.ProjectileType<OrdnanceSolarSpearProj>(),
                Math.Max(1, (int)(damage * 0.74f)), knockback * 0.9f, player.whoAmI, 0f, 0f);

            op.RegisterShot(93, muzzle, dir, 1.05f, OrdnanceArt.SolarDeep, OrdnanceArt.SolarHot, 1.2f, 7);
            OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 2.4f);
            BattleEffects.Play("Strike", muzzle, 0.62f, 0.22f, 2);
            BattleEffects.Kick(muzzle, 3.6f, 860f);
            return false;
        }

        op.SuperweaponCooldown = 310;
        Vector2 aim = OrdnanceUtil.ClampAim(player, Main.MouseWorld, OrdnanceUtil.MaxOrbitalRange);
        Vector2 pad = OrdnanceUtil.SnapToGround(aim);

        Projectile.NewProjectile(source, pad, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceCyclonicProj>(), damage, knockback, player.whoAmI, 0f, 0f);

        op.RegisterShot(93, muzzle, dir, 1.2f, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot, 1.35f, 8);
        OrdnanceUtil.ApplyPhysicalRecoil(player, dir, 2.2f);
        BattleEffects.Play("Toll", pad, 0.86f, -0.14f, 2);
        BattleEffects.Play("Lock", pad, 0.82f, -0.08f, 2);
        BattleEffects.Kick(pad, 4.0f, 1100f);
        return false;
    }

    private static Projectile FindArmingCyclonic(Player player)
    {
        int t = ModContent.ProjectileType<OrdnanceCyclonicProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == t && p.ai[1] < 103f)
                return p;
        }
        return null;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        if (FindArmingCyclonic(Main.LocalPlayer) != null)
        {
            AddStatusLine(tooltips, "Status.CyclonicArmed", OrdnanceArt.SolarHot);
            return;
        }
        int cd = Main.LocalPlayer.GetModPlayer<OrdnancePlayer>().SuperweaponCooldown;
        AddStatusLine(tooltips, cd > 0 ? "Status.OrbitalWait" : "Status.SuperReady",
            cd > 0 ? OrdnanceArt.SolarDeep : OrdnanceArt.SolarHot, (cd / 60f).ToString("0.0"));
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient<OrbitalTargeter>(1)
            .AddIngredient<CeramiteBar>(28)
            .AddIngredient<BloodEmber>(2)
            .AddIngredient<RotHeart>(2)
            .AddIngredient<PrismEye>(2)
            .AddIngredient<DiscordPearl>(2)
            .AddTile<ImperialForge>();
        OrdnanceUtil.AddVictoryCondition(r, "Cond.FinalAvatar", OrdnanceUtil.AnyFinalAvatarWon);
        r.Register();
    }
}
