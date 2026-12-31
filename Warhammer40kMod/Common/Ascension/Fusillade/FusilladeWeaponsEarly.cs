using System;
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
// SealWeapon46 — Trench Autogun (Entry / Pre-Boss, Bullet)
// Left: Crisp controlled rifle tracers that build Suppressive Sight (0..3).
// Right: Underbarrel Frag Grenade consuming Sight stacks for wider blast & shrapnel.
// =============================================================================
public sealed class SealWeapon46 : FusilladeGun
{
    public override int GunId => 46;
    protected override float AltUseTimeMult => 2.2f;
    protected override float AltUseAnimMult => 2.2f;
    protected override float MuzzleForward => 30f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 11,
            useTime: 10,
            knockBack: 2.4f,
            shootSpeed: 13f,
            rarity: ItemRarityID.Blue,
            sellValueCopper: Item.sellPrice(silver: 45),
            shootProj: ModContent.ProjectileType<FusilladeTracerProj>(),
            useAmmo: AmmoID.Bullet,
            armorPen: 2,
            crit: 4,
            width: 52,
            height: 24);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            int stacks = state.ConsumeSightStacks();
            state.StartAltCooldown(90);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.AmberRifle, 1.05f, 0.12f, 1.25f, 5, FusilladeCasingKind.HeavyBrass, heavyCasing: true);

            Vector2 lob = dir * MathF.Max(10.5f, velocity.Length() * 0.72f) + new Vector2(0f, -2.2f * player.gravDir);
            int fragDmg = Math.Max(1, (int)(damage * (1.75f + stacks * 0.24f)));
            Projectile.NewProjectile(source, position, lob, ModContent.ProjectileType<FusilladeFragGrenadeProj>(),
                fragDmg, knockback * 1.8f, player.whoAmI, stacks);

            BattleEffects.Play("Burst", position, 0.56f, 0.14f, 3);
            BattleEffects.Play("Servo", position, 0.34f, 0.12f, 2);
            BattleEffects.Kick(position, 2.5f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Torch, 6, 4.4f, 0.42f, 1.0f);
            return false;
        }

        Vector2 shotVel = velocity.RotatedBy(Main.rand.NextFloat(-0.022f, 0.022f));
        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.AmberRifle, 0.55f, 0.045f, 0.9f, 3, FusilladeCasingKind.BrassRifle);
        Projectile.NewProjectile(source, position, shotVel, ModContent.ProjectileType<FusilladeTracerProj>(),
            damage, knockback, player.whoAmI);

        BattleEffects.Play("Bolt", position, 0.34f, 0.28f, 4);
        BattleEffects.Kick(position, 0.9f);
        ArsenalFx.DirectionalSparks(position, dir, DustID.Torch, 3, 3.4f, 0.25f, 0.8f);
        return false;
    }

    protected override string GetDynamicStatusLine(Player player, FusilladePlayer state, out Color color)
    {
        color = state.SightStacks >= FusilladePlayer.MaxSightStacks
            ? new Color(255, 224, 112)
            : new Color(236, 186, 86);
        return Words.Text("Ascension.Fusillade.Status.Sight", state.SightStacks, FusilladePlayer.MaxSightStacks);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddRecipeGroup(RecipeGroupID.Wood, 12)
            .AddIngredient(ItemID.Torch, 6)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

// =============================================================================
// SealWeapon47 — Breacher Combat Shotgun (Early Pre-Hardmode, Bullet)
// Left: 5-pellet steel flechette spread with close-range bonus; applies Buckshot Shred.
// Right: High-velocity Breacher Sabot Slug + backward mobility recoil burst; shatters Shredded targets.
// =============================================================================
public sealed class SealWeapon47 : FusilladeGun
{
    public override int GunId => 47;
    protected override float AltUseTimeMult => 0.85f;
    protected override float AltUseAnimMult => 0.85f;
    protected override float MuzzleForward => 28f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 14,
            useTime: 34,
            knockBack: 4.5f,
            shootSpeed: 12.5f,
            rarity: ItemRarityID.Green,
            sellValueCopper: Item.sellPrice(gold: 1),
            shootProj: ModContent.ProjectileType<FusilladeBuckshotProj>(),
            useAmmo: AmmoID.Bullet,
            armorPen: 4,
            crit: 5,
            width: 50,
            height: 26);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(54);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.ShotgunBlast, 1.35f, 0.16f, 1.35f, 5, FusilladeCasingKind.CrimsonShell, heavyCasing: true);

            // Tactile backward breacher kickback (clamped so it never launches out of bounds)
            Vector2 kickVel = -dir * 5.8f;
            player.velocity = new Vector2(
                Math.Clamp(player.velocity.X + kickVel.X, -11f, 11f),
                Math.Clamp(player.velocity.Y + kickVel.Y * 0.72f, -10f, 10f));

            int slugDmg = Math.Max(1, (int)(damage * 2.35f));
            Projectile.NewProjectile(source, position, dir * MathF.Max(16f, velocity.Length() * 1.25f),
                ModContent.ProjectileType<FusilladeBreacherSlugProj>(), slugDmg, knockback * 2.1f, player.whoAmI);

            BattleEffects.Play("Burst", position, 0.66f, -0.18f, 3);
            BattleEffects.Play("Servo", position, 0.42f, -0.08f, 2);
            BattleEffects.Kick(position, 3.8f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Torch, 10, 6.0f, 0.36f, 1.15f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.ShotgunBlast, 1.12f, 0.13f, 1.15f, 4, FusilladeCasingKind.CrimsonShell);
        const int pellets = 5;
        for (int i = 0; i < pellets; i++)
        {
            float fan = MathHelper.Lerp(-0.145f, 0.145f, i / (float)(pellets - 1)) + Main.rand.NextFloat(-0.02f, 0.02f);
            float spdScale = Main.rand.NextFloat(0.90f, 1.08f);
            Projectile.NewProjectile(source, position, velocity.RotatedBy(fan) * spdScale,
                ModContent.ProjectileType<FusilladeBuckshotProj>(), damage, knockback, player.whoAmI);
        }

        BattleEffects.Play("Bolt", position, 0.60f, -0.24f, 3);
        BattleEffects.Kick(position, 2.9f);
        ArsenalFx.DirectionalSparks(position, dir, DustID.Torch, 8, 5.0f, 0.52f, 1.05f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(8)
            .AddRecipeGroup(RecipeGroupID.IronBar, 6)
            .AddIngredient(ItemID.Obsidian, 8)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon48 — Censer Pyre-Flamer (Mid Pre-Hardmode, Gel)
// Left: Pressurized promethium flame stream that pierces and coats enemies in Fuel Soak.
// Right: Ignition Flare Canister that flash-detonates every Fuel-Soaked foe in radius.
// =============================================================================
public sealed class SealWeapon48 : FusilladeGun
{
    public override int GunId => 48;
    protected override float AltUseTimeMult => 2.5f;
    protected override float AltUseAnimMult => 2.5f;
    protected override bool AltConsumesAmmo => false;
    protected override float AmmoSaveChance => 0.33f;
    protected override float MuzzleForward => 30f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 24,
            useTime: 9,
            knockBack: 1.5f,
            shootSpeed: 9.5f,
            rarity: ItemRarityID.Orange,
            sellValueCopper: Item.sellPrice(gold: 1, silver: 80),
            shootProj: ModContent.ProjectileType<FusilladeFlameJetProj>(),
            useAmmo: AmmoID.Gel,
            armorPen: 6,
            crit: 4,
            width: 54,
            height: 28);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(66);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.FlamerJet, 0.95f, 0.10f, 1.25f, 5, FusilladeCasingKind.SpentCell);

            Vector2 lob = dir * 13.5f + new Vector2(0f, -1.6f * player.gravDir);
            int flareDmg = Math.Max(1, (int)(damage * 1.45f));
            Projectile.NewProjectile(source, position, lob, ModContent.ProjectileType<FusilladeFlareCanisterProj>(),
                flareDmg, knockback * 2.2f, player.whoAmI);

            BattleEffects.Play("Melta", position, 0.56f, 0.16f, 2);
            BattleEffects.Kick(position, 2.3f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Torch, 8, 5.2f, 0.45f, 1.15f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.FlamerJet, 0.32f, 0.025f, 1.05f, 3, FusilladeCasingKind.None);
        Vector2 jetVel = velocity.RotatedBy(Main.rand.NextFloat(-0.08f, 0.08f));
        Projectile.NewProjectile(source, position, jetVel, ModContent.ProjectileType<FusilladeFlameJetProj>(),
            damage, knockback, player.whoAmI);

        if (Main.GameUpdateCount % 2 == 0)
            BattleEffects.Play("Melta", position, 0.34f, 0.25f, 4);
        BattleEffects.Kick(position, 0.5f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.HellstoneBar, 10)
            .AddIngredient(ItemID.Obsidian, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon49 — Vigil Long-Las Rifle (Late Pre-Hardmode, Energy Capacitor)
// Left: Instant precision crimson las-beam that paints targets with Optic Lock.
// Right: Piercing Overload Capacitor Lance that detonates Optic-Locked foes for massive bonus damage.
// =============================================================================
public sealed class SealWeapon49 : FusilladeGun
{
    public override int GunId => 49;
    protected override float AltUseTimeMult => 1.45f;
    protected override float AltUseAnimMult => 1.45f;
    protected override float MuzzleForward => 36f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 38,
            useTime: 22,
            knockBack: 3.2f,
            shootSpeed: 1f,
            rarity: ItemRarityID.Orange,
            sellValueCopper: Item.sellPrice(gold: 2, silver: 40),
            shootProj: ModContent.ProjectileType<FusilladeLongLasBeamProj>(),
            useAmmo: AmmoID.None,
            armorPen: 10,
            crit: 12,
            width: 62,
            height: 24);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(84);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.CrimsonLas, 1.15f, 0.12f, 1.45f, 5, FusilladeCasingKind.SpentCell, heavyCasing: true);

            int lanceDmg = Math.Max(1, (int)(damage * 1.90f));
            Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<FusilladeLongLasBeamProj>(),
                lanceDmg, knockback * 1.7f, player.whoAmI, 1f);

            BattleEffects.Play("Overload", position, 0.56f, 0.14f, 2);
            BattleEffects.Play("Las", position, 0.68f, -0.20f, 3);
            BattleEffects.Kick(position, 3.2f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.RedTorch, 8, 5.4f, 0.35f, 1.1f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.CrimsonLas, 0.48f, 0.04f, 0.95f, 3, FusilladeCasingKind.None);
        Projectile.NewProjectile(source, position, dir, ModContent.ProjectileType<FusilladeLongLasBeamProj>(),
            damage, knockback, player.whoAmI, 0f);

        BattleEffects.Play("Las", position, 0.54f, 0.12f, 4);
        BattleEffects.Kick(position, 1.2f);
        ArsenalFx.DirectionalSparks(position, dir, DustID.RedTorch, 4, 3.6f, 0.28f, 0.9f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<Lasgun>(1)
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.Lens, 4)
            .AddIngredient(ItemID.FallenStar, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}
