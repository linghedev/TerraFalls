using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

public abstract class OutridersSalvageMaterial : ModItem
{
    protected abstract OutridersItemIconKind IconKind { get; }
    protected virtual int Rarity => ItemRarityID.LightRed;
    protected virtual int SilverValue => 45;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 10;
        ItemID.Sets.SortingPriorityMaterials[Type] = 86;
    }

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = Rarity;
        Item.value = Item.sellPrice(silver: SilverValue);
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        OutridersArt.DrawItemIcon(spriteBatch, IconKind, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        OutridersArt.DrawItemIcon(spriteBatch, IconKind, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

public sealed class OutridersScrapAlloy : OutridersSalvageMaterial
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/CeramiteScrap";
    protected override OutridersItemIconKind IconKind => OutridersItemIconKind.ScrapAlloy;
}

public sealed class OutridersRigCore : OutridersSalvageMaterial
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/RageCog";
    protected override OutridersItemIconKind IconKind => OutridersItemIconKind.RigCore;
    protected override int Rarity => ItemRarityID.Pink;
    protected override int SilverValue => 220;
}

public sealed class OutridersAzureOptic : OutridersSalvageMaterial
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/PrismEye";
    protected override OutridersItemIconKind IconKind => OutridersItemIconKind.AzureOptic;
}

public sealed class OutridersJetHarnessCore : OutridersSalvageMaterial
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/Resonator";
    protected override OutridersItemIconKind IconKind => OutridersItemIconKind.JetHarnessCore;
    protected override int Rarity => ItemRarityID.Pink;
    protected override int SilverValue => 240;
}

public sealed class OutridersCogPlate : OutridersSalvageMaterial
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/RunePlate";
    protected override OutridersItemIconKind IconKind => OutridersItemIconKind.CogPlate;
}

public sealed class OutridersArtilleryCore : OutridersSalvageMaterial
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/BlightCell";
    protected override OutridersItemIconKind IconKind => OutridersItemIconKind.ArtilleryCore;
    protected override int Rarity => ItemRarityID.Pink;
    protected override int SilverValue => 250;
}

/// <summary>
/// Obtainable Functional Machine #1: Armored Scrap Ram-Truck Controller.
/// - Not mounted: Left-click deploys & mounts the Scrap Ram-Truck (R to dismount).
/// - While mounted: Left-click fires Twin Roof Flak Cannon; Right-click triggers Turbo Ram Surge.
/// </summary>
public sealed class OutridersScrapRigKey : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/DreadnoughtCore";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 74;
        Item.DamageType = DamageClass.Ranged;
        Item.width = 34;
        Item.height = 30;
        Item.useTime = 16;
        Item.useAnimation = 16;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 5.5f;
        Item.value = Item.sellPrice(gold: 6);
        Item.rare = ItemRarityID.Lime;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<OutridersRigFlakProj>();
        Item.shootSpeed = 15.5f;
    }

    public override bool AltFunctionUse(Player player) => player.GetModPlayer<OutridersMachinePlayer>().InScrapRig;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        var mp = player.GetModPlayer<OutridersMachinePlayer>();
        int mountType = ModContent.MountType<OutridersScrapRigMount>();

        if (!mp.InScrapRig)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                if (player.mount.CanMount(mountType, player))
                {
                    player.mount.SetMount(mountType, player);
                    if (!Main.dedServ)
                    {
                        BattleEffects.Play("Roar", player.Center, 0.56f, -0.25f, 2);
                        BattleEffects.Sparks(player.Bottom, DustID.Smoke, 14, 3.8f);
                    }
                }
                else
                {
                    Words.Tell(player, "Ascension.Outriders.NoMountSpace", Color.Orange);
                }
            }
            return false;
        }

        if (player.altFunctionUse == 2)
        {
            if (!mp.TryTurboSurge() && player.whoAmI == Main.myPlayer)
                Words.Tell(player, "Ascension.Outriders.AbilityCooling", Color.Orange, (mp.TurboCooldown + 59) / 60);
            return false;
        }

        // Fire Twin Roof Scrap-Flak Burst
        mp.RecoilTicks = 6;
        Vector2 roof = player.Bottom + new Vector2(player.direction * 10f, -46f);
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 v = dir.RotatedBy(i * 0.06f) * Item.shootSpeed;
            Projectile.NewProjectile(source, roof, v, type, damage, knockback, player.whoAmI);
        }
        if (!Main.dedServ)
        {
            BattleEffects.Play("Burst", roof, 0.52f, -0.18f, 3);
            BattleEffects.Sparks(roof + dir * 12f, DustID.Torch, 4, 2.8f);
        }
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<OutridersRigCore>(1)
            .AddIngredient<OutridersScrapAlloy>(6)
            .AddIngredient<CeramiteBar>(8)
            .AddTile(TileID.Anvils)
            .Register();
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        OutridersArt.DrawItemIcon(spriteBatch, OutridersItemIconKind.ScrapRigKey, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        OutridersArt.DrawItemIcon(spriteBatch, OutridersItemIconKind.ScrapRigKey, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

/// <summary>
/// Obtainable Functional Machine #2: Azure Jet Combat Suit & Linked Drone Controller.
/// - Not mounted: Left-click deploys & mounts the Azure Jet Combat Suit + 2 orbiting Tactical Drones.
/// - While mounted: Hold Jump in air for vector jet hover; Left-click fires Twin Linked Pulse-Rail Bolts
///   (drones fire synchronized convergent beams!); Right-click triggers Vector Jet-Dash + 4x Micro-Missiles.
/// </summary>
public sealed class OutridersJetSuitBeacon : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/AirstrikePod";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 84;
        Item.DamageType = DamageClass.Ranged;
        Item.width = 34;
        Item.height = 30;
        Item.useTime = 18;
        Item.useAnimation = 18;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 4.5f;
        Item.value = Item.sellPrice(gold: 7);
        Item.rare = ItemRarityID.Lime;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<OutridersSuitRailProj>();
        Item.shootSpeed = 19.5f;
    }

    public override bool AltFunctionUse(Player player) => player.GetModPlayer<OutridersMachinePlayer>().InJetSuit;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        var mp = player.GetModPlayer<OutridersMachinePlayer>();
        int mountType = ModContent.MountType<OutridersJetSuitMount>();

        if (!mp.InJetSuit)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                if (player.mount.CanMount(mountType, player))
                {
                    player.mount.SetMount(mountType, player);
                    if (!Main.dedServ)
                    {
                        BattleEffects.Play("Boost", player.Center, 0.58f, 0.2f, 2);
                        BattleEffects.Burst(player.Center, OutridersArt.AzureHot, 12, 4.5f);
                    }
                }
                else
                {
                    Words.Tell(player, "Ascension.Outriders.NoMountSpace", Color.Orange);
                }
            }
            return false;
        }

        if (player.altFunctionUse == 2)
        {
            if (!mp.TryVectorDash(Main.MouseWorld, (int)(damage * 0.72f)) && player.whoAmI == Main.myPlayer)
                Words.Tell(player, "Ascension.Outriders.AbilityCooling", Color.Orange, (mp.DashCooldown + 59) / 60);
            return false;
        }

        // Fire Twin Pulse-Rail Bolts + Synchronized Convergent Drone Fire
        mp.RecoilTicks = 6;
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = player.Center + new Vector2(player.direction * 22f, 2f);
        Vector2 perp = new(-dir.Y, dir.X);
        Projectile.NewProjectile(source, muzzle + perp * 4f, dir * Item.shootSpeed, type, damage, knockback, player.whoAmI);
        Projectile.NewProjectile(source, muzzle - perp * 4f, dir * Item.shootSpeed, type, damage, knockback, player.whoAmI);

        // Command orbiting Tactical Linked Drones to converge on cursor/marked target
        int droneType = ModContent.ProjectileType<OutridersAllyDroneProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == droneType && p.ModProjectile is OutridersAllyDroneProj drone)
                drone.FireSynchronizedShot(Main.MouseWorld, (int)(damage * 0.55f));
        }

        if (!Main.dedServ)
            BattleEffects.Play("Gauss", muzzle, 0.52f, 0.2f, 3);
        return false;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<OutridersJetHarnessCore>(1)
            .AddIngredient<OutridersAzureOptic>(6)
            .AddIngredient<CeramiteBar>(8)
            .AddTile(TileID.Anvils)
            .Register();
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        OutridersArt.DrawItemIcon(spriteBatch, OutridersItemIconKind.JetSuitBeacon, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        OutridersArt.DrawItemIcon(spriteBatch, OutridersItemIconKind.JetSuitBeacon, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

/// <summary>
/// Obtainable Functional Machine #3: Deployable Siege Artillery Battery & Fire-for-Effect Spotter.
/// - Left-click: Deploys (or relocates) an autonomous Siege Artillery Battery on solid ground near cursor
///   (spawns 2 point-defense micro-servos and fires high-arc armor-piercing shells at foes).
/// - Right-click: Designates cursor coordinates for an immediate 3-shell Overcharged Barrage (4s cooldown).
/// </summary>
public sealed class OutridersArtilleryBeacon : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 118;
        Item.DamageType = DamageClass.Summon;
        Item.width = 34;
        Item.height = 30;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 6.5f;
        Item.value = Item.sellPrice(gold: 7, silver: 50);
        Item.rare = ItemRarityID.Lime;
        Item.autoReuse = false;
        Item.shoot = ModContent.ProjectileType<OutridersAllyArtilleryProj>();
        Item.shootSpeed = 0f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        var mp = player.GetModPlayer<OutridersMachinePlayer>();

        if (player.altFunctionUse == 2)
        {
            OutridersAllyArtilleryProj existing = FindOwnBattery(player);
            if (existing == null)
            {
                if (player.whoAmI == Main.myPlayer)
                    Words.Tell(player, "Ascension.Outriders.NeedBattery", Color.Orange);
                return false;
            }
            if (mp.ArtilleryBarrageCooldown > 0)
            {
                if (player.whoAmI == Main.myPlayer)
                    Words.Tell(player, "Ascension.Outriders.AbilityCooling", Color.Orange, (mp.ArtilleryBarrageCooldown + 59) / 60);
                return false;
            }

            Vector2 aim = Main.MouseWorld;
            if (existing.Projectile.DistanceSQ(aim) > 1400f * 1400f)
                aim = existing.Projectile.Center + (aim - existing.Projectile.Center).SafeNormalize(Vector2.UnitX) * 1400f;

            existing.FireDesignatedBarrage(aim);
            mp.ArtilleryBarrageCooldown = 240; // 4s
            return false;
        }

        // Deploy or relocate the single Siege Artillery Battery onto solid ground near cursor
        Vector2 wanted = Main.MouseWorld;
        if (player.DistanceSQ(wanted) > 480f * 480f)
            wanted = player.Center + (wanted - player.Center).SafeNormalize(Vector2.UnitX) * 480f;

        if (!Crusade.Ground(wanted, out Vector2 floor, 48, 44, 12, 24))
        {
            if (!Crusade.Ground(player.Bottom, out floor, 48, 44, 8, 16))
            {
                if (player.whoAmI == Main.myPlayer)
                    Words.Tell(player, "Ascension.Outriders.NeedOpenGround", Color.Orange);
                return false;
            }
        }

        // Retire any previous Siege Artillery Battery owned by this player
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == type)
                p.Kill();
        }

        Vector2 spawnCenter = floor - new Vector2(0f, 22f);
        Projectile.NewProjectile(source, spawnCenter, Vector2.Zero, type, damage, knockback, player.whoAmI, ai0: -0.6f);
        if (!Main.dedServ)
        {
            BattleEffects.Play("Landing", floor, 0.62f, -0.18f, 2);
            BattleEffects.Sparks(floor, DustID.Smoke, 12, 3.6f);
        }
        return false;
    }

    private static OutridersAllyArtilleryProj FindOwnBattery(Player player)
    {
        int type = ModContent.ProjectileType<OutridersAllyArtilleryProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == type && p.ModProjectile is OutridersAllyArtilleryProj art)
                return art;
        }
        return null;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<OutridersArtilleryCore>(1)
            .AddIngredient<OutridersCogPlate>(6)
            .AddIngredient<CeramiteBar>(8)
            .AddTile(TileID.Anvils)
            .Register();
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        OutridersArt.DrawItemIcon(spriteBatch, OutridersItemIconKind.ArtilleryBeacon, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        OutridersArt.DrawItemIcon(spriteBatch, OutridersItemIconKind.ArtilleryBeacon, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}
