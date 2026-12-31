using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
/// Base class for all 12 Module Cohort summon weapons (SealWeapon70..81).
/// Left-click deploys minions, drones, or sentries respecting Terraria slot limits;
/// Right-click issues an individualized active tactical maneuver synced over MP via owned projectiles.
/// </summary>
public abstract class CohortWeapon : ModItem
{
    public override string Texture => ArmorySprites.WeaponPath(70 + WeaponIndex);

    internal abstract int WeaponIndex { get; }
    internal abstract int UnitProjectileType { get; }
    internal abstract int BuffType { get; }
    internal virtual bool IsSentry => false;
    internal virtual bool IsAirSentry => false;
    internal virtual float SlotCost => 1f;
    internal abstract int OrderCooldownTicks { get; }
    internal virtual float DeployRange => 560f;
    internal virtual float OrderRange => 760f;
    internal virtual string SummonSound => "Ready";
    internal virtual string OrderSound => "Lock";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        ItemID.Sets.LockOnIgnoresCollision[Type] = true;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    protected void Configure(int damage, float knockBack, int mana, int useTime, int rarity, int sellCopper)
    {
        Item.width = 36;
        Item.height = 36;
        Item.damage = damage;
        Item.DamageType = DamageClass.Summon;
        Item.knockBack = knockBack;
        Item.mana = mana;
        Item.useTime = useTime;
        Item.useAnimation = useTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.autoReuse = false;
        Item.rare = rarity;
        Item.value = sellCopper;
        Item.UseSound = null;
        Item.buffType = BuffType;
        Item.shoot = UnitProjectileType;
        Item.shootSpeed = 1f;
    }

    public override bool AltFunctionUse(Player player)
    {
        if (player.ownedProjectileCounts[UnitProjectileType] <= 0)
            return false;
        return player.GetModPlayer<CohortPlayer>().IsOrderReady(WeaponIndex);
    }

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.65f : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.65f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 0.5f;
    }

    public override bool CanUseItem(Player player)
    {
        var state = player.GetModPlayer<CohortPlayer>();
        if (player.altFunctionUse == 2)
        {
            return player.ownedProjectileCounts[UnitProjectileType] > 0 && state.IsOrderReady(WeaponIndex);
        }

        if (!IsSentry && player.maxMinions + 0.001f < SlotCost)
        {
            state.NotifyNeedSlots(SlotCost);
            return false;
        }

        return base.CanUseItem(player);
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        var state = player.GetModPlayer<CohortPlayer>();

        if (player.altFunctionUse == 2)
            return ExecuteAltOrder(player, state, source, damage, knockback);

        // Left-click: Deploy minion/drone or sentry while strictly enforcing Terraria slot limits.
        if (!IsSentry)
        {
            if (!CohortTargeting.EnsureMinionSlotSpace(player, SlotCost))
            {
                state.NotifyNeedSlots(SlotCost);
                return false;
            }
        }

        Vector2 spawnPos = IsSentry
            ? (IsAirSentry
                ? CohortTargeting.ResolveAirSpot(player, Main.MouseWorld, DeployRange)
                : CohortTargeting.ResolveGroundSpot(player, Main.MouseWorld, DeployRange, 14, 18))
            : CohortTargeting.ResolveAirSpot(player, Main.MouseWorld, DeployRange);

        player.AddBuff(BuffType, 20);

        int idx = Projectile.NewProjectile(
            source,
            spawnPos,
            Vector2.Zero,
            UnitProjectileType,
            damage,
            knockback,
            player.whoAmI
        );

        if (idx >= 0 && idx < Main.maxProjectiles)
        {
            Projectile proj = Main.projectile[idx];
            proj.originalDamage = Item.damage;
            if (proj.ModProjectile is CohortUnitBase unit)
                unit.SpawnSerial = ++state.SpawnSerial;
            proj.netUpdate = true;
        }

        if (IsSentry)
            player.UpdateMaxTurrets();

        state.TriggerCastFlash(WeaponIndex);
        BattleEffects.Play(SummonSound, spawnPos, 0.52f, 0.06f, 3);
        BattleEffects.Burst(spawnPos, CohortArt.AccentFor(WeaponIndex), 10, 3.6f);
        return false;
    }

    private bool ExecuteAltOrder(
        Player player,
        CohortPlayer state,
        EntitySource_ItemUse_WithAmmo source,
        int damage,
        float knockback)
    {
        List<Projectile> units = new();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == UnitProjectileType)
                units.Add(p);
        }

        if (units.Count == 0)
            return false;

        Vector2 rawCursor = Main.MouseWorld;
        Vector2 orderPoint = CohortTargeting.ClampPoint(player, rawCursor, OrderRange);
        int hovered = CohortTargeting.FindHoveredEnemy(orderPoint, 145f);
        if (hovered >= 0)
        {
            player.MinionAttackTargetNPC = hovered;
            orderPoint = Main.npc[hovered].Center;
        }

        state.StartOrderCooldown(WeaponIndex, OrderCooldownTicks);

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i].ModProjectile is CohortUnitBase unit)
            {
                unit.IssueOrder(orderPoint, i, units.Count, hovered);
                units[i].netUpdate = true;
            }
        }

        OnOrderExecuted(player, source, orderPoint, units.Count, damage, knockback);

        BattleEffects.Play(OrderSound, player.Center, 0.56f, 0.08f, 3);
        BattleEffects.Burst(orderPoint, CohortArt.AccentFor(WeaponIndex), 10, 4.2f);
        return false;
    }

    protected virtual void OnOrderExecuted(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 orderPoint,
        int unitCount,
        int damage,
        float knockback)
    {
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        Player p = Main.LocalPlayer;
        var state = p.GetModPlayer<CohortPlayer>();
        int active = p.ownedProjectileCounts[UnitProjectileType];
        int cd = state.OrderCooldown[WeaponIndex];

        string lineText = cd > 0
            ? Words.Text("Ascension.Cohort.StatusCooldown", active, (cd / 60f).ToString("0.0"))
            : Words.Text("Ascension.Cohort.StatusReady", active);

        tooltips.Add(new TooltipLine(Mod, "CohortStatus", lineText)
        {
            OverrideColor = active > 0 && cd <= 0 ? CohortArt.AccentFor(WeaponIndex) : CohortArt.LightFor(WeaponIndex)
        });
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        Vector2 center = CohortArt.InventoryCenter(position, frame, origin, scale);
        CohortArt.DrawWeaponIcon(spriteBatch, WeaponIndex, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch,
        Color lightColor,
        Color alphaColor,
        ref float rotation,
        ref float scale,
        int whoAmI)
    {
        CohortArt.DrawWeaponIcon(spriteBatch, WeaponIndex, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

// =============================================================================
// SealWeapon70 .. SealWeapon81 (12 Summon Weapons: Minions, Drones, Sentries)
// =============================================================================

/// <summary>70: Entry Pre-Boss minion — Iron Servitor-Skull with Searchlight Sweep alt order.</summary>
public sealed class SealWeapon70 : CohortWeapon
{
    internal override int WeaponIndex => 0;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit70>();
    internal override int BuffType => ModContent.BuffType<CohortBuff70>();
    internal override int OrderCooldownTicks => 210;
    internal override string SummonSound => "Servo";
    internal override string OrderSound => "Las";

    public override void SetDefaults() =>
        Configure(damage: 15, knockBack: 2.5f, mana: 10, useTime: 26, rarity: ItemRarityID.Blue, sellCopper: Item.sellPrice(silver: 45));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 8)
            .AddIngredient(ItemID.FallenStar, 2)
            .AddIngredient(ItemID.Glass, 4)
            .AddIngredient(ItemID.Torch, 6)
            .AddTile(TileID.Anvils)
            .Register();
}

/// <summary>71: Entry Pre-Boss ground sentry — Brass Tarantula Tripod with Suppressor Fan alt order.</summary>
public sealed class SealWeapon71 : CohortWeapon
{
    internal override int WeaponIndex => 1;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit71>();
    internal override int BuffType => ModContent.BuffType<CohortBuff71>();
    internal override bool IsSentry => true;
    internal override int OrderCooldownTicks => 270;
    internal override string SummonSound => "Landing";
    internal override string OrderSound => "Bolt";

    public override void SetDefaults() =>
        Configure(damage: 19, knockBack: 4.0f, mana: 12, useTime: 28, rarity: ItemRarityID.Green, sellCopper: Item.sellPrice(silver: 75));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddIngredient(ItemID.StoneBlock, 8)
            .AddIngredient(ItemID.Torch, 4)
            .AddIngredient(ItemID.Lens, 2)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>72: Post-Evil 0.5-slot swarm minion — Chitin Ripper-Mite with Pheromone Frenzy Leap.</summary>
public sealed class SealWeapon72 : CohortWeapon
{
    internal override int WeaponIndex => 2;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit72>();
    internal override int BuffType => ModContent.BuffType<CohortBuff72>();
    internal override float SlotCost => 0.5f;
    internal override int OrderCooldownTicks => 240;
    internal override string SummonSound => "Chitin";
    internal override string OrderSound => "Rush";

    public override void SetDefaults() =>
        Configure(damage: 21, knockBack: 3.2f, mana: 10, useTime: 22, rarity: ItemRarityID.Orange, sellCopper: Item.sellPrice(gold: 1, silver: 40));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddRecipeGroup(WarhammerRecipeSystem.EvilBarGroup, 8)
            .AddRecipeGroup(WarhammerRecipeSystem.EvilMaterialGroup, 6)
            .AddIngredient<CeramiteBar>(6)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>73: Post-Skeletron escort drone — Azure Shield-Drone with Interlocking Barrier Pulse (+Ward buff).</summary>
public sealed class SealWeapon73 : CohortWeapon
{
    internal override int WeaponIndex => 3;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit73>();
    internal override int BuffType => ModContent.BuffType<CohortBuff73>();
    internal override int OrderCooldownTicks => 360;
    internal override string SummonSound => "Ready";
    internal override string OrderSound => "Shield";

    public override void SetDefaults() =>
        Configure(damage: 29, knockBack: 3.8f, mana: 12, useTime: 26, rarity: ItemRarityID.Orange, sellCopper: Item.sellPrice(gold: 2, silver: 20));

    protected override void OnOrderExecuted(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 orderPoint,
        int unitCount,
        int damage,
        float knockback)
    {
        player.AddBuff(ModContent.BuffType<CohortWardBuff>(), 180);
    }

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.Bone, 12)
            .AddIngredient(ItemID.FallenStar, 3)
            .AddIngredient(ItemID.Wire, 10)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>74: Late Pre-Hardmode flame sentry — Sanctum Brazier Pylon with Consecrated Pillar eruption.</summary>
public sealed class SealWeapon74 : CohortWeapon
{
    internal override int WeaponIndex => 4;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit74>();
    internal override int BuffType => ModContent.BuffType<CohortBuff74>();
    internal override bool IsSentry => true;
    internal override int OrderCooldownTicks => 300;
    internal override string SummonSound => "Toll";
    internal override string OrderSound => "Melta";

    public override void SetDefaults() =>
        Configure(damage: 38, knockBack: 4.5f, mana: 14, useTime: 28, rarity: ItemRarityID.LightRed, sellCopper: Item.sellPrice(gold: 3));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.HellstoneBar, 10)
            .AddIngredient(ItemID.Obsidian, 8)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>75: Early Hardmode phase minion — Emerald Scarab Construct with Phase-Shift Gauss Convergence.</summary>
public sealed class SealWeapon75 : CohortWeapon
{
    internal override int WeaponIndex => 5;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit75>();
    internal override int BuffType => ModContent.BuffType<CohortBuff75>();
    internal override int OrderCooldownTicks => 300;
    internal override string SummonSound => "Blink";
    internal override string OrderSound => "Gauss";

    public override void SetDefaults() =>
        Configure(damage: 46, knockBack: 4.2f, mana: 14, useTime: 24, rarity: ItemRarityID.LightRed, sellCopper: Item.sellPrice(gold: 4, silver: 20));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient<NecrodermisShard>(10)
            .AddIngredient<DynastySigil>(2)
            .AddIngredient<CeramiteBar>(8)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>76: Early-Mid Hardmode air minion — Scrap Deff-Kopter with Dive-Bombing Run.</summary>
public sealed class SealWeapon76 : CohortWeapon
{
    internal override int WeaponIndex => 6;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit76>();
    internal override int BuffType => ModContent.BuffType<CohortBuff76>();
    internal override int OrderCooldownTicks => 330;
    internal override string SummonSound => "Plane";
    internal override string OrderSound => "Roar";

    public override void SetDefaults() =>
        Configure(damage: 56, knockBack: 5.0f, mana: 14, useTime: 26, rarity: ItemRarityID.Pink, sellCopper: Item.sellPrice(gold: 5, silver: 40));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient(ItemID.SoulofFlight, 8)
            .AddIngredient(ItemID.Wire, 10)
            .AddRecipeGroup(RecipeGroupID.IronBar, 15)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>77: Post-Mech fighter drone — Vox-Wing Interceptor with Guided Seeker Salvo.</summary>
public sealed class SealWeapon77 : CohortWeapon
{
    internal override int WeaponIndex => 7;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit77>();
    internal override int BuffType => ModContent.BuffType<CohortBuff77>();
    internal override int OrderCooldownTicks => 300;
    internal override string SummonSound => "Boost";
    internal override string OrderSound => "Missile";

    public override void SetDefaults() =>
        Configure(damage: 68, knockBack: 4.0f, mana: 16, useTime: 24, rarity: ItemRarityID.Pink, sellCopper: Item.sellPrice(gold: 6, silver: 80));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.SoulofSight, 8)
            .AddIngredient<Resonator>(2)
            .AddIngredient<CeramiteBar>(6)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>78: Post-Mech voltaic sentry — Arc-Coil Tesla Spire with Supercharge Chain Discharge.</summary>
public sealed class SealWeapon78 : CohortWeapon
{
    internal override int WeaponIndex => 8;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit78>();
    internal override int BuffType => ModContent.BuffType<CohortBuff78>();
    internal override bool IsSentry => true;
    internal override int OrderCooldownTicks => 330;
    internal override string SummonSound => "Servo";
    internal override string OrderSound => "Overload";

    public override void SetDefaults() =>
        Configure(damage: 78, knockBack: 4.5f, mana: 16, useTime: 28, rarity: ItemRarityID.LightPurple, sellCopper: Item.sellPrice(gold: 7, silver: 50));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient(ItemID.HallowedBar, 12)
            .AddIngredient(ItemID.SoulofMight, 8)
            .AddIngredient<BlightCell>(2)
            .AddIngredient(ItemID.Wire, 10)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>79: Post-Plantera teleporting minion — Warp-Glass Familiar with Kaleidoscope Crossfire Blink.</summary>
public sealed class SealWeapon79 : CohortWeapon
{
    internal override int WeaponIndex => 9;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit79>();
    internal override int BuffType => ModContent.BuffType<CohortBuff79>();
    internal override int OrderCooldownTicks => 300;
    internal override string SummonSound => "Warp";
    internal override string OrderSound => "Rift";

    public override void SetDefaults() =>
        Configure(damage: 88, knockBack: 4.2f, mana: 16, useTime: 24, rarity: ItemRarityID.Lime, sellCopper: Item.sellPrice(gold: 9));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient(ItemID.ChlorophyteBar, 12)
            .AddIngredient<WarpEssence>(8)
            .AddIngredient<RunePlate>(2)
            .AddIngredient<PrismEye>(1)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>80: Post-Golem heavy 2-slot walker — Automaton Siege-Strider with Siege Barrage Protocol.</summary>
public sealed class SealWeapon80 : CohortWeapon
{
    internal override int WeaponIndex => 10;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit80>();
    internal override int BuffType => ModContent.BuffType<CohortBuff80>();
    internal override float SlotCost => 2f;
    internal override int OrderCooldownTicks => 390;
    internal override string SummonSound => "Step";
    internal override string OrderSound => "Alarm";

    public override void SetDefaults() =>
        Configure(damage: 138, knockBack: 7.5f, mana: 20, useTime: 30, rarity: ItemRarityID.Yellow, sellCopper: Item.sellPrice(gold: 11));

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient(ItemID.BeetleHusk, 12)
            .AddIngredient<CeramiteBar>(12)
            .AddIngredient<RageCog>(2)
            .AddIngredient<TyrantFang>(1)
            .AddIngredient<CrownShard>(1)
            .AddTile<ImperialForge>()
            .Register();
}

/// <summary>81: Endgame aerial sentry — Aurelian Relay Monolith with Orbital Triangulation Lance.</summary>
public sealed class SealWeapon81 : CohortWeapon
{
    internal override int WeaponIndex => 11;
    internal override int UnitProjectileType => ModContent.ProjectileType<CohortUnit81>();
    internal override int BuffType => ModContent.BuffType<CohortBuff81>();
    internal override bool IsSentry => true;
    internal override bool IsAirSentry => true;
    internal override int OrderCooldownTicks => 420;
    internal override float OrderRange => 860f;
    internal override string SummonSound => "Honours";
    internal override string OrderSound => "Strike";

    public override void SetDefaults() =>
        Configure(damage: 152, knockBack: 6.0f, mana: 22, useTime: 28, rarity: ItemRarityID.Red, sellCopper: Item.sellPrice(gold: 15));

    protected override void OnOrderExecuted(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 orderPoint,
        int unitCount,
        int damage,
        float knockback)
    {
        // Coordinated orbital strike scales moderately with triangulating monolith count (capped cleanly at 4).
        int relays = Math.Clamp(unitCount, 1, 4);
        float mult = 1.45f + (relays - 1) * 0.25f;
        int strikeDmg = Math.Max(1, (int)(damage * mult));
        Projectile.NewProjectile(
            source,
            orderPoint,
            Vector2.Zero,
            ModContent.ProjectileType<CohortBlastProj>(),
            strikeDmg,
            knockback * 1.4f,
            player.whoAmI,
            (int)CohortBlastStyle.OrbitalTriangulationStrike,
            relays
        );
    }

    public override void AddRecipes() =>
        CreateRecipe()
            .AddIngredient(ItemID.FragmentStardust, 12)
            .AddIngredient(ItemID.LunarBar, 8)
            .AddIngredient<BloodEmber>(1)
            .AddIngredient<RotHeart>(1)
            .AddIngredient<DiscordPearl>(1)
            .AddIngredient<PrismEye>(1)
            .AddTile<ImperialForge>()
            .Register();
}
