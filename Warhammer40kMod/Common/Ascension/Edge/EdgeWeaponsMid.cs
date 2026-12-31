using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// SealWeapon38 — Serrated Hook-Cleaver (Late Pre-HM, Imperial Forge).
/// LMB: Brutal downward chop -> upward hook-tear applying Chainsword Rend;
///      within 1.75s of a Hook Latch, upgrades into Butcher's Execution Cleave bursting cinder-blood rupture!
/// RMB: Casts a tethered grappling hook that pulls light foes in OR zips you toward heavy/boss foes.
/// </summary>
public sealed class SealWeapon38 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.HookCleaver;
    protected override int BaseUseTime => 20;

    public override void SetDefaults() =>
        ConfigureWeapon(58, 54, BaseUseTime, 6.8f, 11, ItemRarityID.Orange, gold: 2, silver: 40);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
        {
            if (EdgeUtil.HasOwnedProj(player, ModContent.ProjectileType<EdgeHookProj>()))
                return false;
            if (player.GetModPlayer<EdgePlayer>().HookCooldown > 0)
                return false;
        }
        return base.CanUseItem(player);
    }

    protected override string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = ep.HasHookExecution ? EdgeArt.AccentCinder : EdgeArt.SteelMid;
        return ep.HasHookExecution ? "Ascension.Edge.HookExecutionReady" : null;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            ep.HookCooldown = 36;
            Projectile.NewProjectile(source, player.MountedCenter + dir * 16f, dir * 21f,
                ModContent.ProjectileType<EdgeHookProj>(), Math.Max(1, (int)(damage * 0.72f)),
                knockback * 0.4f, player.whoAmI);
            if (!Main.dedServ)
                BattleEffects.Play("Rush", player.Center, 0.56f, -0.12f, 2);
            return false;
        }

        bool exec = ep.HasHookExecution;
        if (exec)
            ep.HookLatchTicks = 0;

        int beat = ep.NextComboStep(WeaponId, 2, 56);
        EdgeSwingMotion motion = exec ? EdgeSwingMotion.HeavyOverhead : (beat == 1 ? EdgeSwingMotion.UpSlash : EdgeSwingMotion.DownSlash);
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, exec ? 21f : 18f, 11, 28);
        float mult = exec ? 1.42f : (beat == 1 ? 1.12f : 1.00f);

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * mult)), knockback * (exec ? 1.3f : 1f), player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: exec), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.HellstoneBar, 10)
            .AddIngredient(ItemID.Chain, 6)
            .AddTile<ImperialForge>()
            .Register();

        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient<TyranidChitin>(8)
            .AddIngredient(ItemID.Chain, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon39 — Valkyrie Wing-Glaives (Early Hardmode, Imperial Forge).
/// LMB: Rapid twin-blade whirl combo; airborne slashes spin wider (+18% dmg) and grant up to 3 micro-hovers per jump.
/// RMB: On ground -> Rising Gale Uppercut launching you airborne with twin wind crescents;
///      in midair -> Fires Twin Scissor Wind-Blades downward-forward!
/// </summary>
public sealed class SealWeapon39 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.WingGlaives;
    protected override int BaseUseTime => 15;

    public override void SetDefaults() =>
        ConfigureWeapon(56, 66, BaseUseTime, 5.4f, 12, ItemRarityID.LightRed, gold: 3, silver: 60);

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
        bool grounded = EdgeUtil.IsGrounded(player);

        if (player.altFunctionUse == 2)
        {
            ep.AltCooldown = 26;
            if (grounded)
            {
                // Grounded Rising Gale Uppercut launching into aerial combo!
                float vx = (dir.X != 0f ? MathF.Sign(dir.X) : player.direction) * 4.8f;
                ep.BeginStep(new Vector2(vx, -11.4f), 9, fallThrough: false, fallGrace: 64);
                EdgeUtil.SpawnImpact(source, player.MountedCenter + new Vector2(vx * 3f, -14f), -Vector2.UnitY,
                    (int)(damage * 0.95f), knockback * 1.1f, player.whoAmI, EdgeImpactStyle.GaleScissor, 1.15f);
                if (!Main.dedServ)
                    BattleEffects.Play("Wave", player.Center, 0.64f, 0.22f, 2);
                return false;
            }

            // Airborne Twin Scissor Wind-Blades!
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 bladeDir = dir.RotatedBy(side * 0.24f);
                Projectile.NewProjectile(source, player.MountedCenter + bladeDir * 16f, bladeDir * 15.5f,
                    ModContent.ProjectileType<EdgeGaleBladeProj>(), Math.Max(1, (int)(damage * 0.78f)),
                    knockback * 0.7f, player.whoAmI, side);
            }
            if (!Main.dedServ)
                BattleEffects.Play("Wave", player.Center, 0.58f, 0.34f, 2);
            return false;
        }

        int beat = ep.NextComboStep(WeaponId, 2, 48);
        EdgeSwingMotion motion = !grounded ? EdgeSwingMotion.TwinWhirl : (beat == 1 ? EdgeSwingMotion.UpSlash : EdgeSwingMotion.DownSlash);
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, !grounded ? 12f : 14f, 9, 22);

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            damage, knockback, player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: !grounded), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.SoulofFlight, 10)
            .AddIngredient(ItemID.Feather, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon40 — Aegis Tower-Lance (Early-Mid Hardmode, Imperial Forge).
/// LMB: Momentum-scaled shielded jousting thrusts (+35% dmg with forward speed).
/// RMB: Hold Tower-Bulwark Shield (65% frontal DR, knockback immunity, deflects small hostile shots);
///      absorbing a hit supercharges the shield boss—press LMB while shielding for an explosive Aegis Counter-Charge!
/// </summary>
public sealed class SealWeapon40 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.AegisLance;
    protected override int BaseUseTime => 20;

    public override void SetDefaults() =>
        ConfigureWeapon(66, 78, BaseUseTime, 7.8f, 15, ItemRarityID.Pink, gold: 4, silver: 50);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EdgePlayer>().GuardCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = ep.HasAegisSupercharge ? EdgeArt.AccentGold : EdgeArt.SteelMid;
        return ep.HasAegisSupercharge ? "Ascension.Edge.AegisSupercharged" : null;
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
                (float)WeaponId, (float)EdgeGuardKind.AegisBulwark, 1f);
            return false;
        }

        bool super = ep.HasAegisSupercharge;
        if (super)
        {
            ep.AegisSuperchargeTicks = 0;
            ep.BeginStep(dir * 13.5f, 7, fallThrough: false, fallGrace: 24);
        }

        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, super ? 16f : 18f, 11, 26);
        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * (super ? 1.48f : 1.0f))), knockback * (super ? 1.35f : 1f), player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, EdgeSwingMotion.Thrust, empowered: super), dur, 0f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(12)
            .AddIngredient<NecrodermisShard>(6)
            .AddIngredient(ItemID.SoulofLight, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon41 — Phase-Scythe Reaver (Mid Hardmode, Imperial Forge).
/// LMB: Deceptive slow-windup -> razor-fast Phase Snap reaping arcs that carve a Delayed Phase Echo 14 ticks later.
/// RMB: Tile-safe Phase-Step Flicker forward leaving a spinning emerald Reaping Ring that boomerangs back to you!
/// </summary>
public sealed class SealWeapon41 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.PhaseScythe;
    protected override int BaseUseTime => 22;

    public override void SetDefaults() =>
        ConfigureWeapon(68, 92, BaseUseTime, 6.4f, 18, ItemRarityID.Pink, gold: 5, silver: 20);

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
            ep.AltCooldown = 34;
            ep.PhaseAfterimagePos = player.Center;
            ep.PhaseAfterimageTicks = 14;
            ep.BeginStep(dir * 14.2f, 7, fallThrough: dir.Y > 0.35f, fallGrace: 30);

            // Spawn hovering & returning emerald Reaping Ring at the flicker origin
            Projectile.NewProjectile(source, player.MountedCenter, -dir * 3.5f,
                ModContent.ProjectileType<EdgePhaseRingProj>(), Math.Max(1, (int)(damage * 0.88f)),
                knockback * 0.7f, player.whoAmI, 1f, player.direction, 84f);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Blink", player.Center, 0.56f, 0.14f, 2);
                BattleEffects.Play("Gauss", player.Center, 0.44f, 0.24f, 2);
            }
            return false;
        }

        int beat = ep.NextComboStep(WeaponId, 2, 58);
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, 22f, 13, 30);
        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            damage, knockback, player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, EdgeSwingMotion.DelayedSnap, empowered: beat == 1), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<NecrodermisShard>(12)
            .AddIngredient<WarpEssence>(8)
            .AddIngredient(ItemID.SoulofNight, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}
