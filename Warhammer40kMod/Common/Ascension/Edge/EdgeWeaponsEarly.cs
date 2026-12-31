using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// SealWeapon34 — Vanguard Trench Dirk (Early Pre-Boss, Anvil).
/// LMB: Rapid 3-hit stitch combo (flick jab -> rising cross-cut -> lunging stab).
/// RMB: Feint Backstep + piercing throwing dirk that marks enemies Exposed.
/// Landing the LMB lunge stab on an Exposed target triggers a guaranteed crit cross-cut burst.
/// </summary>
public sealed class SealWeapon34 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.TrenchDirk;
    protected override int BaseUseTime => 13;

    public override void SetDefaults() =>
        ConfigureWeapon(38, 19, BaseUseTime, 3.6f, 4, ItemRarityID.Blue, gold: 0, silver: 45);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EdgePlayer>().AltCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            ep.AltCooldown = 28;
            // Crisp tile-safe feint backstep while flinging an Exposed-marking dirk
            Vector2 hop = new(-MathF.Sign(dir.X == 0f ? player.direction : dir.X) * 9.2f, -3.2f);
            ep.BeginStep(hop, 7, fallThrough: false, fallGrace: 24);

            Projectile.NewProjectile(source, player.MountedCenter + dir * 12f, dir * 16.5f,
                ModContent.ProjectileType<EdgeThrownDirkProj>(), Math.Max(1, (int)(damage * 0.85f)),
                knockback * 0.6f, player.whoAmI);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Blink", player.Center, 0.44f, 0.34f, 2);
                ArsenalFx.DirectionalSparks(player.Center, dir, DustID.GoldFlame, 6, 3.8f, 0.6f, 0.9f);
            }
            return false;
        }

        int beat = ep.NextComboStep(WeaponId, 3, 48);
        EdgeSwingMotion motion = beat switch
        {
            1 => EdgeSwingMotion.UpSlash,
            2 => EdgeSwingMotion.Thrust,
            _ => EdgeSwingMotion.DownSlash
        };
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, beat == 2 ? 14f : 11f, 8, 22);
        float mult = beat == 2 ? 1.24f : beat == 1 ? 1.05f : 0.96f;

        if (beat == 2)
            ep.BeginStep(dir * 7.5f, 5, fallThrough: false, fallGrace: 18);

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * mult)), knockback, player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: beat == 2), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddRecipeGroup(RecipeGroupID.Wood, 6)
            .AddIngredient(ItemID.Chain, 2)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

/// <summary>
/// SealWeapon35 — Bastion Breacher Maul (Early Pre-HM, Anvil).
/// LMB: Hold-to-charge overhead siege smash with ground-cracking anvil impact.
/// RMB: Hold Front Brace Guard (55% DR + knockback resist); blocking a hit instantly primes Full Kinetic
/// for an immediate uncharged full-power slam; releasing Brace executes a Breacher Ram shove.
/// </summary>
public sealed class SealWeapon35 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.BreacherMaul;
    protected override int BaseUseTime => 26;

    public override void SetDefaults() =>
        ConfigureWeapon(54, 32, BaseUseTime, 8.2f, 8, ItemRarityID.Blue, gold: 0, silver: 85, autoReuse: false);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EdgePlayer>().GuardCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = ep.HasKineticReady ? EdgeArt.AccentOrange : EdgeArt.SteelMid;
        return ep.HasKineticReady ? "Ascension.Edge.KineticReady" : null;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        float dirX = velocity.X != 0f ? MathF.Sign(velocity.X) : player.direction;

        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(source, player.MountedCenter, new Vector2(dirX, 0f),
                ModContent.ProjectileType<EdgeGuardProj>(), 0, 0f, player.whoAmI,
                (float)WeaponId, (float)EdgeGuardKind.BreacherBrace, 1f);
            return false;
        }

        Projectile.NewProjectile(source, player.MountedCenter, new Vector2(dirX, 0f),
            ModContent.ProjectileType<EdgeChargeProj>(), damage, knockback, player.whoAmI,
            (float)WeaponId, 0f, 0f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddRecipeGroup(WarhammerRecipeSystem.EvilBarGroup, 8)
            .AddIngredient(ItemID.StoneBlock, 12)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

/// <summary>
/// SealWeapon36 — Duelist Sabre-Buckler (Pre-HM Post-EoC, Imperial Forge).
/// LMB: Flowing 3-beat fencing combo (quick cut -> diagonal sweep -> lunging thrust);
///      if Riposte Ready, lunges forward in a piercing cyan cross-slash with guaranteed crit & +65% dmg.
/// RMB: 16-tick Precision Buckler Parry that negates genuine enemy attacks, deflects small projectiles,
///      and opens the Riposte Ready window.
/// </summary>
public sealed class SealWeapon36 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.SabreBuckler;
    protected override int BaseUseTime => 16;

    public override void SetDefaults() =>
        ConfigureWeapon(52, 36, BaseUseTime, 5.2f, 9, ItemRarityID.Green, gold: 1, silver: 35);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EdgePlayer>().GuardCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = ep.HasRiposteReady ? EdgeArt.AccentCyan : EdgeArt.SteelMid;
        return ep.HasRiposteReady ? "Ascension.Edge.RiposteReady" : null;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            float dirX = dir.X != 0f ? MathF.Sign(dir.X) : player.direction;
            Projectile.NewProjectile(source, player.MountedCenter, new Vector2(dirX, 0f),
                ModContent.ProjectileType<EdgeGuardProj>(), 0, 0f, player.whoAmI,
                (float)WeaponId, (float)EdgeGuardKind.BucklerParry, 0f);
            return false;
        }

        if (ep.HasRiposteReady)
        {
            ep.RiposteTicks = 0;
            ep.BeginStep(dir * 13.5f, 7, fallThrough: false, fallGrace: 24);
            int durR = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, 15f, 10, 22);
            Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
                damage, knockback * 1.35f, player.whoAmI,
                EdgeSwingProj.PackAi0(WeaponId, EdgeSwingMotion.Thrust, empowered: true), durR, 2f);
            return false;
        }

        int beat = ep.NextComboStep(WeaponId, 3, 52);
        EdgeSwingMotion motion = beat switch
        {
            1 => EdgeSwingMotion.UpSlash,
            2 => EdgeSwingMotion.Thrust,
            _ => EdgeSwingMotion.DownSlash
        };
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, beat == 2 ? 17f : 14f, 10, 24);
        float mult = beat == 2 ? 1.20f : beat == 1 ? 1.06f : 0.96f;

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * mult)), knockback, player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: false), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(8)
            .AddRecipeGroup(RecipeGroupID.IronBar, 6)
            .AddIngredient(ItemID.FallenStar, 4)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon37 — Trench Pike-Halberd (Pre-HM Post-Evil, Imperial Forge).
/// LMB: Directional sweetspot polearm combo (halberd cleave -> long pike thrust);
///      tip hits (outer 38% reach) deal +45% dmg and build Momentum (up to 3).
/// RMB: On ground -> Pole-Vault forward-up into the air; in midair -> Diagonal Spear-Plunge
///      consuming Momentum for a wider crimson ground-shock crater!
/// </summary>
public sealed class SealWeapon37 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.PikeHalberd;
    protected override int BaseUseTime => 22;

    public override void SetDefaults() =>
        ConfigureWeapon(68, 44, BaseUseTime, 6.8f, 10, ItemRarityID.Orange, gold: 1, silver: 90);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EdgePlayer>().AltCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = ep.PikeMomentum > 0 ? EdgeArt.AccentCrimson : EdgeArt.SteelMid;
        return ep.PikeMomentum >= 3 ? "Ascension.Edge.PikeMomentumMax" : null;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (EdgeUtil.IsGrounded(player))
            {
                // Grounded Pole-Vault forward-up!
                ep.AltCooldown = 26;
                float vx = (dir.X != 0f ? MathF.Sign(dir.X) : player.direction) * 7.8f;
                ep.BeginStep(new Vector2(vx, -10.8f), 9, fallThrough: false, fallGrace: 60);
                if (!Main.dedServ)
                {
                    BattleEffects.Play("Boost", player.Center, 0.56f, 0.14f, 2);
                    ArsenalFx.DirectionalSparks(player.Bottom, Vector2.UnitY, DustID.Stone, 8, 4.2f, 0.9f, 1.0f, gravity: true);
                }
                return false;
            }

            // Airborne Diagonal Spear-Plunge!
            ep.AltCooldown = 30;
            int stacks = ep.PikeMomentum;
            ep.PikeMomentum = 0;
            ep.PikeMomentumTicks = 0;

            Vector2 dive = new Vector2(dir.X * 0.65f, Math.Max(0.75f, MathF.Abs(dir.Y) + 0.5f)).SafeNormalize(Vector2.UnitY);
            Projectile.NewProjectile(source, player.MountedCenter, dive, ModContent.ProjectileType<EdgePlungeProj>(),
                damage, knockback, player.whoAmI, (float)WeaponId, stacks);
            if (!Main.dedServ)
                BattleEffects.Play("Rush", player.Center, 0.62f, -0.10f, 2);
            return false;
        }

        int beat = ep.NextComboStep(WeaponId, 2, 58);
        EdgeSwingMotion motion = beat == 1 ? EdgeSwingMotion.Thrust : EdgeSwingMotion.WideCleave;
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, beat == 1 ? 18f : 21f, 12, 28);
        float mult = beat == 1 ? 1.12f : 1.00f;

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * mult)), knockback, player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: ep.PikeMomentum >= 3), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddRecipeGroup(WarhammerRecipeSystem.EvilBarGroup, 8)
            .AddRecipeGroup(WarhammerRecipeSystem.EvilMaterialGroup, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}
