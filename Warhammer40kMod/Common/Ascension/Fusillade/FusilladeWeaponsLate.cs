using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// SealWeapon54 — Thermal Ray Culverin (Post-Mech / Plantera, Energy Thermal Core)
// Left: Searing Deflagration Ray beam that stacks Thermal Instability (0..6) on targets.
// Right: Magnetic Deflagration Collapse pulse that detonates stored Instability in chain-spreading novas.
// =============================================================================
public sealed class SealWeapon54 : FusilladeGun
{
    public override int GunId => 54;
    protected override float AltUseTimeMult => 1.4f;
    protected override float AltUseAnimMult => 1.4f;
    protected override float MuzzleForward => 34f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 74,
            useTime: 16,
            knockBack: 3.6f,
            shootSpeed: 1f,
            rarity: ItemRarityID.Lime,
            sellValueCopper: Item.sellPrice(gold: 7, silver: 80),
            shootProj: ModContent.ProjectileType<FusilladeThermalRayProj>(),
            useAmmo: AmmoID.None,
            armorPen: 22,
            crit: 8,
            width: 60,
            height: 28);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(90);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.ThermalCulverin, 1.15f, 0.11f, 1.4f, 5, FusilladeCasingKind.SpentCell, heavyCasing: true);

            int pulseDmg = Math.Max(1, (int)(damage * 1.45f));
            Projectile.NewProjectile(source, position, dir * 18.5f, ModContent.ProjectileType<FusilladeCollapsePulseProj>(),
                pulseDmg, knockback * 1.8f, player.whoAmI);

            BattleEffects.Play("Melta", position, 0.64f, -0.18f, 3);
            BattleEffects.Play("Overload", position, 0.42f, 0.18f, 2);
            BattleEffects.Kick(position, 3.0f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Flare, 9, 5.8f, 0.42f, 1.15f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.ThermalCulverin, 0.56f, 0.045f, 1.05f, 4, FusilladeCasingKind.None);
        Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<FusilladeThermalRayProj>(),
            damage, knockback, player.whoAmI);

        BattleEffects.Play("Melta", position, 0.46f, 0.18f, 4);
        BattleEffects.Kick(position, 1.5f);
        ArsenalFx.DirectionalSparks(position, dir, DustID.Flare, 5, 4.4f, 0.30f, 0.95f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<Meltagun>(1)
            .AddIngredient(ItemID.ChlorophyteBar, 12)
            .AddIngredient<BloodEmber>(2)
            .AddIngredient(ItemID.SoulofFright, 8)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon55 — Pulse Accelerator Carbine (Post-Plantera, Bullet 40% save)
// Left: Twin-rail azure plasma-pulse bolts that curve hard onto Markerlight-Locked targets.
// Right: Markerlight Designator laser painting up to 3 foes + launching paired micro-seekers.
// =============================================================================
public sealed class SealWeapon55 : FusilladeGun
{
    public override int GunId => 55;
    protected override float AltUseTimeMult => 1.3f;
    protected override float AltUseAnimMult => 1.3f;
    protected override bool AltConsumesAmmo => false;
    protected override float AmmoSaveChance => 0.40f;
    protected override float MuzzleForward => 30f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 68,
            useTime: 11,
            knockBack: 3.8f,
            shootSpeed: 18f,
            rarity: ItemRarityID.Yellow,
            sellValueCopper: Item.sellPrice(gold: 9),
            shootProj: ModContent.ProjectileType<FusilladePulseBoltProj>(),
            useAmmo: AmmoID.Bullet,
            armorPen: 18,
            crit: 10,
            width: 54,
            height: 26);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 perp = new(-dir.Y, dir.X);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(78);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.AzurePulse, 0.55f, 0.04f, 1.2f, 4, FusilladeCasingKind.None);

            int beamDmg = Math.Max(1, (int)(damage * 0.85f));
            Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<FusilladeMarkerBeamProj>(),
                beamDmg, knockback * 0.6f, player.whoAmI);

            BattleEffects.Play("Lock", position, 0.58f, 0.24f, 3);
            BattleEffects.Play("Las", position, 0.46f, 0.34f, 3);
            BattleEffects.Kick(position, 1.4f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Electric, 6, 4.6f, 0.26f, 0.95f);
            return false;
        }

        float rail = state.BarrelToggle ? 3f : -3f;
        Vector2 muzzle = position + perp * (rail * player.direction * player.gravDir);
        state.RegisterShot(GunId, muzzle, dir, FusilladeMuzzleKind.AzurePulse, 0.36f, 0.025f, 0.95f, 3, FusilladeCasingKind.None);

        Projectile.NewProjectile(source, muzzle, velocity, ModContent.ProjectileType<FusilladePulseBoltProj>(),
            damage, knockback, player.whoAmI);

        BattleEffects.Play("Las", muzzle, 0.44f, 0.40f, 4);
        BattleEffects.Kick(muzzle, 0.9f);
        ArsenalFx.DirectionalSparks(muzzle, dir, DustID.Electric, 3, 3.6f, 0.22f, 0.8f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient(ItemID.ShroomiteBar, 12)
            .AddIngredient<PrismEye>(2)
            .AddIngredient(ItemID.Nanites, 20)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon56 — Graviton Flux Cannon (Post-Golem, Energy Flux Core)
// Left: Heavy violet-teal Graviton Wave dealing defense-crushing bonus damage & Heavy Gravity drag.
// Right: Singularity Anchor orb (max 1) that pulls nearby foes & amplifies Graviton Waves passing through it!
// =============================================================================
public sealed class SealWeapon56 : FusilladeGun
{
    public override int GunId => 56;
    protected override float AltUseTimeMult => 1.2f;
    protected override float AltUseAnimMult => 1.2f;
    protected override float MuzzleForward => 30f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 96,
            useTime: 22,
            knockBack: 4.2f,
            shootSpeed: 13f,
            rarity: ItemRarityID.Yellow,
            sellValueCopper: Item.sellPrice(gold: 10, silver: 50),
            shootProj: ModContent.ProjectileType<FusilladeGravitonWaveProj>(),
            useAmmo: AmmoID.None,
            armorPen: 26,
            crit: 8,
            width: 56,
            height: 28);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(144);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.VioletGrav, 1.05f, 0.10f, 1.35f, 5, FusilladeCasingKind.SpentCell);

            // Replace any existing Singularity Anchor cleanly (max 1 active)
            int orbType = ModContent.ProjectileType<FusilladeSingularityOrbProj>();
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner == player.whoAmI && p.type == orbType)
                    p.Kill();
            }

            int idx = Projectile.NewProjectile(source, position, dir * 11f, orbType,
                Math.Max(1, (int)(damage * 0.60f)), 1.5f, player.whoAmI);
            if (idx >= 0 && idx < Main.maxProjectiles)
                Main.projectile[idx].localAI[0] = ++state.GravSerial;

            BattleEffects.Play("Wave", position, 0.62f, -0.22f, 2);
            BattleEffects.Play("Rift", position, 0.42f, 0.18f, 2);
            BattleEffects.Kick(position, 2.8f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.PurpleTorch, 8, 4.6f, 0.5f, 1.1f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.VioletGrav, 0.72f, 0.06f, 1.05f, 4, FusilladeCasingKind.None);
        Projectile.NewProjectile(source, position, velocity, ModContent.ProjectileType<FusilladeGravitonWaveProj>(),
            damage, knockback, player.whoAmI, 0f);

        BattleEffects.Play("Wave", position, 0.54f, 0.08f, 3);
        BattleEffects.Kick(position, 2.1f);
        ArsenalFx.DirectionalSparks(position, dir, DustID.PurpleTorch, 5, 4.0f, 0.36f, 0.95f);
        return false;
    }

    protected override string GetDynamicStatusLine(Player player, FusilladePlayer state, out Color color)
    {
        bool hasOrb = player.ownedProjectileCounts[ModContent.ProjectileType<FusilladeSingularityOrbProj>()] > 0;
        color = hasOrb ? new Color(178, 108, 255) : new Color(132, 206, 178);
        return Words.Text(hasOrb ? "Ascension.Fusillade.Status.AnchorLive" : "Ascension.Fusillade.Status.AnchorIdle");
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(16)
            .AddIngredient(ItemID.BeetleHusk, 8)
            .AddIngredient<DynastySigil>(2)
            .AddIngredient<CrownShard>(1)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon57 — Twin-Rail Siege Marksman (Endgame / Post-Lunar, Bullet)
// Left: Hyper-velocity tungsten rail dart with Mach shock-rings; hits charge Capacitor Banks (0..3).
// Right: Siege Overdrive Lance consuming all Capacitor Banks for a colossal ionized rail corridor!
// =============================================================================
public sealed class SealWeapon57 : FusilladeGun
{
    public override int GunId => 57;
    protected override float AltUseTimeMult => 1.35f;
    protected override float AltUseAnimMult => 1.35f;
    protected override float MuzzleForward => 38f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 155,
            useTime: 28,
            knockBack: 7.5f,
            shootSpeed: 24f,
            rarity: ItemRarityID.Red,
            sellValueCopper: Item.sellPrice(gold: 16),
            shootProj: ModContent.ProjectileType<FusilladeRailSlugProj>(),
            useAmmo: AmmoID.Bullet,
            armorPen: 36,
            crit: 16,
            width: 66,
            height: 26);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            int banks = state.ConsumeRailBanks();
            state.StartAltCooldown(120);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.RailDischarge, 1.45f, 0.19f, 1.35f + banks * 0.22f, 6, FusilladeCasingKind.RailSleeve, heavyCasing: true);

            // Firm tactical recoil kick
            player.velocity = new Vector2(
                Math.Clamp(player.velocity.X - dir.X * (3.2f + banks * 1.1f), -12f, 12f),
                Math.Clamp(player.velocity.Y - dir.Y * 2.2f, -10f, 10f));

            float mult = 1.45f + banks * 0.58f;
            int lanceDmg = Math.Max(1, (int)(damage * mult));
            Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<FusilladeSiegeLanceProj>(),
                lanceDmg, knockback * (1.4f + banks * 0.3f), player.whoAmI, banks);

            BattleEffects.Play("Overload", position, 0.68f, -0.22f + banks * 0.06f, 2);
            BattleEffects.Play("Strike", position, 0.58f, 0.12f, 2);
            BattleEffects.Kick(position, 4.2f + banks * 0.9f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Electric, 10 + banks * 3, 7.2f, 0.36f, 1.25f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.RailDischarge, 1.05f, 0.10f, 1.12f, 4, FusilladeCasingKind.RailSleeve);
        Projectile.NewProjectile(source, position, dir * MathF.Max(22f, velocity.Length()),
            ModContent.ProjectileType<FusilladeRailSlugProj>(), damage, knockback, player.whoAmI);

        BattleEffects.Play("Gauss", position, 0.62f, -0.18f, 3);
        BattleEffects.Play("Bolt", position, 0.44f, 0.24f, 3);
        BattleEffects.Kick(position, 2.8f);
        ArsenalFx.DirectionalSparks(position, dir, DustID.Electric, 6, 5.4f, 0.25f, 1.0f);
        return false;
    }

    protected override string GetDynamicStatusLine(Player player, FusilladePlayer state, out Color color)
    {
        color = state.RailBanks >= FusilladePlayer.MaxRailCapacitor
            ? new Color(255, 244, 152)
            : new Color(102, 242, 255);
        return Words.Text("Ascension.Fusillade.Status.Rail", state.RailBanks, FusilladePlayer.MaxRailCapacitor);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(18)
            .AddIngredient(ItemID.FragmentVortex, 16)
            .AddIngredient(ItemID.LunarBar, 10)
            .AddIngredient<RiftSeal>(2)
            .AddTile<ImperialForge>()
            .Register();
    }
}
