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
/// SealWeapon42 — Furnace Chain-Flail (Post-Mech Hardmode, Imperial Forge).
/// LMB: Hold to spin the spiked magma furnace head in an accelerating protective orbit (building Furnace Heat);
///      release to whip-slam it out on a heavy curved arc that rebounds off terrain/foes with slag bursts!
/// RMB: While flail is active -> Thermic Vent Detonation exploding stored heat in molten slag & snapping the chain back;
///      while idle -> Quick direct whip-launch!
/// </summary>
public sealed class SealWeapon42 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.FurnaceFlail;
    protected override int BaseUseTime => 20;

    public override void SetDefaults() =>
        ConfigureWeapon(60, 104, BaseUseTime, 8.8f, 18, ItemRarityID.LightPurple, gold: 6, silver: 50, autoReuse: false);

    private static EdgeFlailProj FindActiveFlail(Player player)
    {
        int t = ModContent.ProjectileType<EdgeFlailProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == t && p.ModProjectile is EdgeFlailProj flail)
                return flail;
        }
        return null;
    }

    public override bool CanUseItem(Player player)
    {
        EdgeFlailProj active = FindActiveFlail(player);
        if (active != null)
        {
            // Allow RMB to trigger Thermic Vent while flail is spinning or in flight!
            return player.altFunctionUse == 2 && active.Projectile.ai[0] < 3f;
        }
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            EdgeFlailProj active = FindActiveFlail(player);
            if (active != null)
            {
                active.TriggerThermicVent();
                return false;
            }

            // Idle RMB: quick direct whip-launch using any banked heat
            float heat = ep.FlailHeat;
            int idx = Projectile.NewProjectile(source, player.MountedCenter + dir * 20f, dir * (21f + 5f * (heat / 100f)),
                ModContent.ProjectileType<EdgeFlailProj>(), damage, knockback, player.whoAmI, 1f, 0f, heat);
            if (idx >= 0 && idx < Main.maxProjectiles)
                Main.projectile[idx].tileCollide = true;
            if (!Main.dedServ)
                BattleEffects.Play("Cleave", player.Center, 0.62f, -0.10f, 2);
            return false;
        }

        // LMB: start orbital furnace spin
        Projectile.NewProjectile(source, player.MountedCenter + dir * 48f, Vector2.Zero,
            ModContent.ProjectileType<EdgeFlailProj>(), damage, knockback, player.whoAmI,
            0f, dir.ToRotation(), ep.FlailHeat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient<CeramiteBar>(8)
            .AddIngredient(ItemID.Chain, 10)
            .AddIngredient<RageCog>(2)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon43 — Tempest Naginata (Post-Plantera, Imperial Forge).
/// LMB: 4-beat Tempest Kata (rising slash -> wide sweep -> overhead cleave -> beat-4 forked Lightning Piercer).
/// RMB: Hold to enter Iai Flash-Draw Stance (also acts as a Tempest Parry window!); release on the bright
///      conductor ring chime (or parry an incoming hit) for a Zero-Delay Storm Sever across 26 tiles!
/// </summary>
public sealed class SealWeapon43 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.TempestNaginata;
    protected override int BaseUseTime => 17;

    public override void SetDefaults() =>
        ConfigureWeapon(72, 118, BaseUseTime, 6.8f, 20, ItemRarityID.Lime, gold: 8, silver: 20);

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EdgePlayer>().GuardCooldown > 0)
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
            float dirX = dir.X != 0f ? MathF.Sign(dir.X) : player.direction;
            Projectile.NewProjectile(source, player.MountedCenter, new Vector2(dirX, 0f),
                ModContent.ProjectileType<EdgeChargeProj>(), damage, knockback, player.whoAmI,
                (float)WeaponId, 0f, 0f);
            return false;
        }

        int beat = ep.NextComboStep(WeaponId, 4, 60);
        EdgeSwingMotion motion = beat switch
        {
            0 => EdgeSwingMotion.UpSlash,
            1 => EdgeSwingMotion.WideCleave,
            2 => EdgeSwingMotion.DownSlash,
            _ => EdgeSwingMotion.Thrust
        };
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, beat == 3 ? 18f : 14f, 10, 24);
        float mult = beat == 3 ? 1.32f : beat == 2 ? 1.15f : 1.00f;

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * mult)), knockback, player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: beat == 3), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.ChlorophyteBar, 12)
            .AddIngredient<TyranidChitin>(8)
            .AddIngredient<RiftSeal>(2)
            .AddIngredient(ItemID.SoulofFlight, 8)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon44 — Sun-Anvil Greatsword (Post-Golem, Imperial Forge).
/// LMB: Colossal 3-hit Earthshaker combo (lifting upward heft -> wide horizontal cleave -> telegraphed
///      Overhead Anvil Splitter erupting a rising Solar Geyser & melting armor).
/// RMB: On ground -> Solar Guard-Stance (60% DR; blocking an attack erupts a Solar Geyser beneath the attacker
///      and empowers your next cleave!); in midair -> Meteor Anvil Drop plunging blade-first!
/// </summary>
public sealed class SealWeapon44 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.SunAnvil;
    protected override int BaseUseTime => 26;

    public override void SetDefaults() =>
        ConfigureWeapon(76, 136, BaseUseTime, 9.6f, 22, ItemRarityID.Yellow, gold: 10, silver: 50);

    public override bool CanUseItem(Player player)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        if (player.altFunctionUse == 2)
        {
            if (EdgeUtil.IsGrounded(player) && ep.GuardCooldown > 0)
                return false;
            if (!EdgeUtil.IsGrounded(player) && ep.AltCooldown > 0)
                return false;
        }
        return base.CanUseItem(player);
    }

    protected override string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = ep.HasSolarCounter ? EdgeArt.AccentSolar : EdgeArt.SteelMid;
        return ep.HasSolarCounter ? "Ascension.Edge.SolarCounterReady" : null;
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
                float dirX = dir.X != 0f ? MathF.Sign(dir.X) : player.direction;
                Projectile.NewProjectile(source, player.MountedCenter, new Vector2(dirX, 0f),
                    ModContent.ProjectileType<EdgeGuardProj>(), 0, 0f, player.whoAmI,
                    (float)WeaponId, (float)EdgeGuardKind.SolarGuard, 1f);
                return false;
            }

            // Midair Meteor Anvil Drop!
            ep.AltCooldown = 34;
            Vector2 dive = new Vector2(dir.X * 0.40f, 0.92f).SafeNormalize(Vector2.UnitY);
            Projectile.NewProjectile(source, player.MountedCenter, dive, ModContent.ProjectileType<EdgePlungeProj>(),
                damage, knockback, player.whoAmI, (float)WeaponId, 1f);
            if (!Main.dedServ)
                BattleEffects.Play("Hammer", player.Center, 0.56f, 0.12f, 2);
            return false;
        }

        bool solarEmpowered = ep.HasSolarCounter;
        int beat = solarEmpowered ? 2 : ep.NextComboStep(WeaponId, 3, 66);
        if (solarEmpowered)
            ep.SolarCounterTicks = 0;

        EdgeSwingMotion motion = beat switch
        {
            0 => EdgeSwingMotion.UpSlash,
            1 => EdgeSwingMotion.WideCleave,
            _ => EdgeSwingMotion.HeavyOverhead
        };
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, beat == 2 ? 28f : 23f, 15, 34);
        float mult = beat == 2 ? (solarEmpowered ? 1.65f : 1.42f) : beat == 1 ? 1.16f : 1.00f;

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * mult)), knockback * (beat == 2 ? 1.3f : 1f), player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: beat == 2), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.BeetleHusk, 10)
            .AddIngredient<CeramiteBar>(12)
            .AddIngredient<BloodEmber>(2)
            .AddIngredient<CrownShard>(2)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon45 — Void-Crowned Executioner (Endgame / Post-Campaign, Imperial Forge).
/// LMB: 3-stage Sovereign Reap (twin-prong crescent -> inverted fang slash -> Sovereign Cleave projecting
///      a piercing Void Rift Wave & inflicting Rift Fracture / Doom).
/// RMB: Opens an 18-tick Void Mirror Ward (deflects shots; negating an attack triggers a tile-safe blink
///      + Crown Verdict cross-fissure!) AND casts a Void Tether Lance downrange when Guard is on cooldown!
/// </summary>
public sealed class SealWeapon45 : EdgeWeaponBase
{
    public override EdgeWeaponId WeaponId => EdgeWeaponId.VoidExecutioner;
    protected override int BaseUseTime => 19;

    public override void SetDefaults() =>
        ConfigureWeapon(78, 168, BaseUseTime, 8.2f, 26, ItemRarityID.Red, gold: 18, silver: 0);

    public override bool CanUseItem(Player player)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        if (player.altFunctionUse == 2 && ep.GuardCooldown > 0 && ep.AltCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    protected override string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = ep.HasVoidVerdict ? EdgeArt.AccentVoid : EdgeArt.SteelMid;
        return ep.HasVoidVerdict ? "Ascension.Edge.VoidVerdictReady" : null;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        EdgePlayer ep = player.GetModPlayer<EdgePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            if (ep.GuardCooldown == 0)
            {
                // Primary RMB: 18-tick Void Mirror Ward (Dimensional Counter) + instant execution lance if aiming at a Doomed/wounded foe
                float dirX = dir.X != 0f ? MathF.Sign(dir.X) : player.direction;
                Projectile.NewProjectile(source, player.MountedCenter, new Vector2(dirX, 0f),
                    ModContent.ProjectileType<EdgeGuardProj>(), 0, 0f, player.whoAmI,
                    (float)WeaponId, (float)EdgeGuardKind.VoidMirror, 0f);
                return false;
            }

            // Secondary RMB while Ward cools down: Void Tether Execution Lance
            ep.AltCooldown = 26;
            Projectile.NewProjectile(source, player.MountedCenter + dir * 20f, dir * 22f,
                ModContent.ProjectileType<EdgeVoidRiftProj>(), Math.Max(1, (int)(damage * 1.05f)),
                knockback * 0.8f, player.whoAmI, 1f, ep.HasVoidVerdict ? 1f : 0f);
            if (!Main.dedServ)
                BattleEffects.Play("Rift", player.Center, 0.58f, 0.24f, 2);
            return false;
        }

        bool verdict = ep.HasVoidVerdict;
        int beat = verdict ? 2 : ep.NextComboStep(WeaponId, 3, 62);
        if (verdict)
            ep.VoidVerdictTicks = 0;

        EdgeSwingMotion motion = beat switch
        {
            0 => EdgeSwingMotion.DownSlash,
            1 => EdgeSwingMotion.CrossFang,
            _ => EdgeSwingMotion.CrossFang
        };
        int dur = EdgeUtil.ScaledDuration(player, Item, BaseUseTime, beat == 2 ? 21f : 17f, 11, 28);
        float mult = verdict ? 1.55f : beat == 2 ? 1.32f : beat == 1 ? 1.12f : 1.00f;

        Projectile.NewProjectile(source, player.MountedCenter, dir, ModContent.ProjectileType<EdgeSwingProj>(),
            Math.Max(1, (int)(damage * mult)), knockback * (beat == 2 ? 1.25f : 1f), player.whoAmI,
            EdgeSwingProj.PackAi0(WeaponId, motion, empowered: verdict || beat == 2), dur, beat);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 10)
            .AddIngredient<BloodEmber>(1)
            .AddIngredient<RotHeart>(1)
            .AddIngredient<PrismEye>(1)
            .AddIngredient<DiscordPearl>(1)
            .AddIngredient<TyrantFang>(1)
            .AddIngredient<CrownShard>(1)
            .AddTile<ImperialForge>()
            .Register();
    }
}
