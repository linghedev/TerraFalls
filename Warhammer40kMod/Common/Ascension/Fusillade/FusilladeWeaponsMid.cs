using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// SealWeapon50 — Twin-Linked Storm Carbine (Early Hardmode, BoltRound)
// Left: Alternating upper/lower barrel gyrojet fire with dual compensator vents.
// Right: 5-bolt Box-Mag Suppression Sweep of delayed-fuse Kraken micro-charges.
// =============================================================================
public sealed class SealWeapon50 : FusilladeGun
{
    public override int GunId => 50;
    protected override float AltUseTimeMult => 2.5f;
    protected override float AltUseAnimMult => 2.5f;
    protected override float AmmoSaveChance => 0.25f;
    protected override float MuzzleForward => 28f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 42,
            useTime: 10,
            knockBack: 4.8f,
            shootSpeed: 14f,
            rarity: ItemRarityID.LightRed,
            sellValueCopper: Item.sellPrice(gold: 4),
            shootProj: ModContent.ProjectileType<FusilladeStormBoltProj>(),
            useAmmo: ModContent.ItemType<BoltRound>(),
            armorPen: 12,
            crit: 6,
            width: 54,
            height: 30);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 perp = new(-dir.Y, dir.X);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(132);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.StormTwin, 1.32f, 0.16f, 1.4f, 5, FusilladeCasingKind.HeavyBrass, heavyCasing: true);
            FusilladeUtil.EjectCasing(player, position, dir, FusilladeCasingKind.HeavyBrass, true);

            const int salvo = 5;
            int krakenDmg = Math.Max(1, (int)(damage * 0.72f));
            for (int i = 0; i < salvo; i++)
            {
                float fan = MathHelper.Lerp(-0.22f, 0.22f, i / (float)(salvo - 1));
                Vector2 vel = velocity.RotatedBy(fan) * (1.08f + (i == 2 ? 0.08f : 0f));
                Projectile.NewProjectile(source, position, vel, ModContent.ProjectileType<FusilladeStormBoltProj>(),
                    krakenDmg, knockback * 1.1f, player.whoAmI, 1f, i);
            }

            BattleEffects.Play("Burst", position, 0.64f, -0.14f, 3);
            BattleEffects.Play("Bolt", position, 0.56f, -0.22f, 3);
            BattleEffects.Kick(position, 3.6f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.GoldFlame, 10, 5.8f, 0.52f, 1.15f);
            return false;
        }

        // Alternate upper/lower twin barrel offset
        float lane = state.BarrelToggle ? 4f : -4f;
        Vector2 muzzle = position + perp * (lane * player.direction * player.gravDir);
        state.RegisterShot(GunId, muzzle, dir, FusilladeMuzzleKind.StormTwin, 0.68f, 0.055f, 1.0f, 3, FusilladeCasingKind.BrassRifle);

        Vector2 shotVel = velocity.RotatedBy(Main.rand.NextFloat(-0.03f, 0.03f));
        Projectile.NewProjectile(source, muzzle, shotVel, ModContent.ProjectileType<FusilladeStormBoltProj>(),
            damage, knockback, player.whoAmI, 0f, 0f);

        BattleEffects.Play("Bolt", muzzle, 0.44f, state.BarrelToggle ? 0.06f : -0.06f, 4);
        BattleEffects.Kick(muzzle, 1.5f);
        ArsenalFx.DirectionalSparks(muzzle, dir, DustID.Torch, 4, 4.2f, 0.30f, 0.95f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<Bolter>(1)
            .AddIngredient<CeramiteBar>(14)
            .AddIngredient(ItemID.SoulofNight, 6)
            .AddIngredient(ItemID.SoulofLight, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon51 — Spire Needle Carbine (Early Hardmode, Bullet -> Bio-Needles)
// Left: Ultra-fast whisper-recoil crystal toxin needles embedding up to 6 stacks.
// Right: Catalyst Detonator Dart that triggers Bio-Rupture across all embedded stacks + sprays splinters.
// =============================================================================
public sealed class SealWeapon51 : FusilladeGun
{
    public override int GunId => 51;
    protected override float AltUseTimeMult => 2.2f;
    protected override float AltUseAnimMult => 2.2f;
    protected override float AmmoSaveChance => 0.33f;
    protected override float MuzzleForward => 32f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 36,
            useTime: 9,
            knockBack: 1.4f,
            shootSpeed: 17.5f,
            rarity: ItemRarityID.LightRed,
            sellValueCopper: Item.sellPrice(gold: 4, silver: 20),
            shootProj: ModContent.ProjectileType<FusilladeNeedleProj>(),
            useAmmo: AmmoID.Bullet,
            armorPen: 14,
            crit: 8,
            width: 58,
            height: 24);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(60);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.ToxinNeedle, 0.78f, 0.07f, 1.3f, 4, FusilladeCasingKind.SpentCell);

            int dartDmg = Math.Max(1, (int)(damage * 1.55f));
            Projectile.NewProjectile(source, position, dir * MathF.Max(20f, velocity.Length() * 1.18f),
                ModContent.ProjectileType<FusilladeCatalystDartProj>(), dartDmg, knockback * 1.8f, player.whoAmI);

            BattleEffects.Play("Spit", position, 0.62f, 0.26f, 3);
            BattleEffects.Play("Chitin", position, 0.42f, 0.20f, 2);
            BattleEffects.Kick(position, 2.0f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.CursedTorch, 7, 5.2f, 0.32f, 1.0f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.ToxinNeedle, 0.25f, 0.018f, 0.85f, 2, FusilladeCasingKind.None);
        Vector2 shotVel = velocity.RotatedBy(Main.rand.NextFloat(-0.015f, 0.015f));
        Projectile.NewProjectile(source, position, shotVel, ModContent.ProjectileType<FusilladeNeedleProj>(),
            damage, knockback, player.whoAmI);

        BattleEffects.Play("Spit", position, 0.36f, 0.48f, 4);
        ArsenalFx.DirectionalSparks(position, dir, DustID.CursedTorch, 2, 3.0f, 0.2f, 0.75f);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<TyranidChitin>(14)
            .AddIngredient<HiveSynapse>(2)
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.Stinger, 8)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon52 — Galvanic Arc Carbine (Mid Hardmode, Energy Capacitor)
// Left: Crackling lightning bolt that chains to nearby foes and energizes Ground-Rod Pylons.
// Right: Fires a Ground-Rod Pylon (max 2) that sticks into terrain/foes and forms live arc relays.
// =============================================================================
public sealed class SealWeapon52 : FusilladeGun
{
    public const int MaxPylons = 2;

    public override int GunId => 52;
    protected override float AltUseTimeMult => 1.25f;
    protected override float AltUseAnimMult => 1.25f;
    protected override float MuzzleForward => 32f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 58,
            useTime: 18,
            knockBack: 3.5f,
            shootSpeed: 16f,
            rarity: ItemRarityID.Pink,
            sellValueCopper: Item.sellPrice(gold: 5, silver: 50),
            shootProj: ModContent.ProjectileType<FusilladeArcBoltProj>(),
            useAmmo: AmmoID.None,
            armorPen: 16,
            crit: 8,
            width: 58,
            height: 26);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            state.StartAltCooldown(96);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.CyanArc, 0.90f, 0.09f, 1.25f, 4, FusilladeCasingKind.CopperPin, heavyCasing: true);

            // Enforce FIFO cap of 2 active pylons per player
            int pylonType = ModContent.ProjectileType<FusilladeArcPylonProj>();
            List<Projectile> existing = new();
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner == player.whoAmI && p.type == pylonType)
                    existing.Add(p);
            }
            if (existing.Count >= MaxPylons)
            {
                existing.Sort((a, b) => a.localAI[0].CompareTo(b.localAI[0]));
                existing[0].Kill();
            }

            int idx = Projectile.NewProjectile(source, position, dir * 15f, pylonType,
                Math.Max(1, (int)(damage * 0.75f)), knockback * 1.4f, player.whoAmI);
            if (idx >= 0 && idx < Main.maxProjectiles)
                Main.projectile[idx].localAI[0] = ++state.PylonSerial;

            BattleEffects.Play("Gauss", position, 0.56f, 0.12f, 3);
            BattleEffects.Play("Servo", position, 0.36f, 0.22f, 2);
            BattleEffects.Kick(position, 2.2f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Electric, 7, 4.8f, 0.4f, 1.0f);
            return false;
        }

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.CyanArc, 0.52f, 0.045f, 1.0f, 3, FusilladeCasingKind.CopperPin);
        Projectile.NewProjectile(source, position, velocity, ModContent.ProjectileType<FusilladeArcBoltProj>(),
            damage, knockback, player.whoAmI);

        BattleEffects.Play("Gauss", position, 0.48f, 0.30f, 4);
        BattleEffects.Kick(position, 1.4f);
        ArsenalFx.DirectionalSparks(position, dir, DustID.Electric, 4, 3.8f, 0.3f, 0.85f);
        return false;
    }

    protected override string GetDynamicStatusLine(Player player, FusilladePlayer state, out Color color)
    {
        int pylonType = ModContent.ProjectileType<FusilladeArcPylonProj>();
        int active = player.ownedProjectileCounts[pylonType];
        color = active > 0 ? new Color(92, 240, 255) : new Color(216, 152, 86);
        return Words.Text("Ascension.Fusillade.Status.Pylons", active, MaxPylons);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(12)
            .AddIngredient<NecrodermisShard>(10)
            .AddIngredient(ItemID.SoulofSight, 8)
            .AddIngredient(ItemID.CrystalShard, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}

// =============================================================================
// SealWeapon53 — Rotary Assault Cannon (Post-Mech Hardmode, Bullet 50% save)
// Left: 6-barrel gatling that spools up fire rate (12 -> 6 ticks) & builds Barrel Heat.
// Right: Vent & Depleted-Core Burst (requires >=20 heat) — vents steam blast + piercing core shell scaled by heat!
// =============================================================================
public sealed class SealWeapon53 : FusilladeGun
{
    public override int GunId => 53;
    protected override float AltUseTimeMult => 2.0f;
    protected override float AltUseAnimMult => 2.0f;
    protected override bool AltConsumesAmmo => false;
    protected override float AmmoSaveChance => 0.50f;
    protected override float MuzzleForward => 32f;
    protected override float MuzzleLift => -2f;

    public override void SetDefaults()
    {
        ConfigureGun(
            damage: 48,
            useTime: 12,
            knockBack: 3.0f,
            shootSpeed: 15.5f,
            rarity: ItemRarityID.Pink,
            sellValueCopper: Item.sellPrice(gold: 6, silver: 50),
            shootProj: ModContent.ProjectileType<FusilladeRotaryRoundProj>(),
            useAmmo: AmmoID.Bullet,
            armorPen: 14,
            crit: 6,
            width: 58,
            height: 30);
    }

    protected override bool CanTriggerAlt(Player player, FusilladePlayer state) =>
        state.AltReady && state.RotaryHeat >= 20f;

    public override float UseTimeMultiplier(Player player)
    {
        if (player.altFunctionUse == 2) return AltUseTimeMult;
        var state = player.GetModPlayer<FusilladePlayer>();
        // Spool up from 1.0x down to 0.50x useTime as barrels reach full RPM
        return MathHelper.Lerp(1.0f, 0.50f, state.RotarySpin);
    }

    public override float UseAnimationMultiplier(Player player) => UseTimeMultiplier(player);

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<FusilladePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            float heat = state.ConsumeRotaryHeat();
            float ratio = Math.Clamp(heat / FusilladePlayer.MaxRotaryHeat, 0.2f, 1f);
            state.StartAltCooldown(72);
            state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.RotaryGatling, 1.4f, 0.14f, 1.55f, 6, FusilladeCasingKind.HeavyBrass, heavyCasing: true);

            int coreDmg = Math.Max(1, (int)(damage * MathHelper.Lerp(1.8f, 3.6f, ratio)));
            Projectile.NewProjectile(source, position, dir * 21f, ModContent.ProjectileType<FusilladeDepletedCoreProj>(),
                coreDmg, knockback * 2.4f, player.whoAmI, ratio);

            // Frontal superheated steam-and-ember vent plume
            BattleEffects.Play("Overload", position, 0.62f, -0.16f, 2);
            BattleEffects.Play("Burst", position, 0.58f, -0.22f, 3);
            BattleEffects.Kick(position, 4.0f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Torch, 12, 7.2f, 0.55f, 1.25f);
            ArsenalFx.DirectionalSparks(position, dir, DustID.Smoke, 8, 5.0f, 0.65f, 1.2f);
            return false;
        }

        state.StepRotaryFire();
        bool tracer = state.RotaryShotCount % 3 == 0;
        float spread = MathHelper.Lerp(0.03f, 0.068f, state.RotarySpin);
        Vector2 shotVel = velocity.RotatedBy(Main.rand.NextFloat(-spread, spread)) * (tracer ? 1.12f : 1f);

        state.RegisterShot(GunId, position, dir, FusilladeMuzzleKind.RotaryGatling, 0.56f, 0.03f, tracer ? 1.15f : 0.92f, 3, FusilladeCasingKind.BrassRifle, heavyCasing: tracer);

        float heatFrac = state.RotaryHeat / FusilladePlayer.MaxRotaryHeat;
        Projectile.NewProjectile(source, position, shotVel, ModContent.ProjectileType<FusilladeRotaryRoundProj>(),
            damage, knockback, player.whoAmI, tracer ? 1f : 0f, heatFrac);

        BattleEffects.Play("Bolt", position, 0.42f, -0.15f + state.RotarySpin * 0.28f, 5);
        BattleEffects.Kick(position, 1.1f + state.RotarySpin * 0.6f);
        ArsenalFx.DirectionalSparks(position, dir, tracer ? DustID.GoldFlame : DustID.Torch, 3, 4.4f, 0.34f, 0.9f);
        return false;
    }

    protected override string GetDynamicStatusLine(Player player, FusilladePlayer state, out Color color)
    {
        int pct = (int)MathF.Round(state.RotaryHeat);
        color = pct >= 75 ? new Color(255, 224, 96) : pct >= 20 ? new Color(255, 146, 52) : new Color(168, 178, 194);
        return Words.Text("Ascension.Fusillade.Status.Heat", pct);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(16)
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient<RageCog>(2)
            .AddIngredient(ItemID.IllegalGunParts, 1)
            .AddTile<ImperialForge>()
            .Register();
    }
}
