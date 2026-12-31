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

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// REWARD 1 (Blood Arena): ScourgeFurnaceCleaver ("Crucible Cleaver")
// Left-click: Wide roaring molten-iron cleave that builds Slag Heat (0..3).
// Right-click: Bridgebreaker Slag Shockwave consuming Slag Heat for scaling width,
//              damage, and twin rising furnace geysers on hit.
// =============================================================================

public sealed class ScourgeFurnaceCleaver : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/Chainaxe";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 114;
        Item.DamageType = DamageClass.Melee;
        Item.width = 56;
        Item.height = 56;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 6.5f;
        Item.ArmorPenetration = 16;
        Item.value = Item.sellPrice(gold: 9);
        Item.rare = ItemRarityID.Yellow;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<ScourgeCleaverProj>();
        Item.shootSpeed = 14f;
    }

    public override bool AltFunctionUse(Player player) =>
        player.GetModPlayer<ScourgePlayer>().CleaverAltCooldown <= 0;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<ScourgePlayer>().CleaverAltCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 1.15f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 1.15f : 1f;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var sp = player.GetModPlayer<ScourgePlayer>();
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            int heat = sp.ConsumeSlagHeat();
            sp.CleaverAltCooldown = 36;
            float mult = 1.05f + heat * 0.35f;
            int waveDmg = Math.Max(1, (int)(damage * mult));
            Projectile.NewProjectile(source, player.MountedCenter + dir * 24f, dir * (11.5f + heat * 1.2f),
                ModContent.ProjectileType<ScourgeSlagWaveProj>(), waveDmg, knockback * 1.25f, player.whoAmI, heat);
            BattleEffects.Play("Hammer", player.Center, 0.72f, -0.10f + heat * 0.08f, 3);
            BattleEffects.Kick(player.Center, 2.2f + heat * 0.8f);
            return false;
        }

        int swingDir = player.direction >= 0 ? 1 : -1;
        Projectile.NewProjectile(source, player.MountedCenter, dir,
            ModContent.ProjectileType<ScourgeCleaverProj>(), damage, knockback, player.whoAmI, swingDir, sp.SlagHeat);
        BattleEffects.Play("Cleave", player.Center, 0.62f, -0.12f, 3);
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int heat = Main.LocalPlayer.GetModPlayer<ScourgePlayer>().SlagHeat;
        tooltips.Add(new TooltipLine(Mod, "ScourgeCleaverHeat",
            Words.Text("Ascension.Scourge.CleaverHeat", heat, ScourgePlayer.MaxSlagHeat))
        {
            OverrideColor = heat >= ScourgePlayer.MaxSlagHeat ? ScourgeArt.SlagHot : ScourgeArt.SlagMid
        });
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        ScourgeArt.DrawCleaverIcon(spriteBatch, ScourgeArt.InventoryCenter(position, frame, origin, scale), drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        ScourgeArt.DrawCleaverIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

public sealed class ScourgeCleaverProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/ChainswordSawProjectile";
    private const int Duration = 16;
    private int Age => (int)Projectile.localAI[0];
    private float BaseAngle => Projectile.velocity.ToRotation();
    private int SwingDir => Projectile.ai[0] >= 0f ? 1 : -1;
    private int Heat => Math.Clamp((int)Projectile.ai[1], 0, ScourgePlayer.MaxSlagHeat);
    private bool _builtHeat;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Duration;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead) { Projectile.Kill(); return; }

        Projectile.localAI[0]++;
        float t = Math.Clamp(Age / (float)Duration, 0f, 1f);
        float sweep = MathHelper.Lerp(-1.35f, 1.35f, t) * SwingDir;
        Projectile.rotation = BaseAngle + sweep;
        Projectile.Center = owner.MountedCenter;
        owner.heldProj = Projectile.whoAmI;
        owner.ChangeDir(Math.Cos(BaseAngle) >= 0 ? 1 : -1);

        if (!Main.dedServ && Age % 2 == 0)
        {
            Vector2 tip = Projectile.Center + Projectile.rotation.ToRotationVector2() * 76f;
            Lighting.AddLight(tip, 0.9f, 0.36f, 0.14f);
            BattleEffects.Sparks(tip, DustID.Torch, 1, 2.2f, 1.0f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float reach = 92f + Heat * 8f;
        Vector2 tip = Projectile.Center + Projectile.rotation.ToRotationVector2() * reach;
        return Targeting.Hits(targetHitbox, Projectile.Center, tip, 30f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 210);
        if (!_builtHeat && Projectile.owner == Main.myPlayer)
        {
            _builtHeat = true;
            Main.player[Projectile.owner].GetModPlayer<ScourgePlayer>().AddSlagHeat(1);
        }
        if (!Main.dedServ)
        {
            BattleEffects.Burst(target.Center, ScourgeArt.SlagMid, 8, 4.5f);
            BattleEffects.Kick(target.Center, 1.8f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float t = Math.Clamp(Age / (float)Duration, 0f, 1f);
        float head = BaseAngle + MathHelper.Lerp(-1.35f, 1.35f, t) * SwingDir;
        float tail = BaseAngle + MathHelper.Lerp(-1.55f, 0.65f, t) * SwingDir;
        float radius = 78f + Heat * 8f;
        float opacity = MathF.Sin(t * MathHelper.Pi);

        ArsenalFx.SlashRibbon(Projectile.Center, radius, 16f + Heat * 3f, tail, head,
            ScourgeArt.InkDark, ScourgeArt.SlagMid, ScourgeArt.SlagHot, 10, opacity, serrated: true);
        return false;
    }
}

public sealed class ScourgeSlagWaveProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    private int Heat => Math.Clamp((int)Projectile.ai[0], 0, ScourgePlayer.MaxSlagHeat);
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 34;
        Projectile.height = 42;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 5;
        Projectile.timeLeft = 48;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity *= 0.985f;
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 1.0f, 0.45f, 0.16f);
            if (Age % 2 == 0)
            {
                BattleEffects.Sparks(Projectile.Center, DustID.Torch, 2, 2.8f, 1.15f, -Vector2.UnitY * 1.4f);
                if (Heat >= 2)
                    BattleEffects.Sparks(Projectile.Center, DustID.IceTorch, 1, 2.0f, 0.85f, -Vector2.UnitY * 2.0f);
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 240);
        if (!Main.dedServ)
        {
            EngineEffects.SpawnShockwave(target.Center, 10f, 52f + Heat * 16f, ScourgeArt.SlagMid, ScourgeArt.SlagHot, 14, false);
            BattleEffects.Burst(target.Center, Heat >= 2 ? ScourgeArt.SteamTeal : ScourgeArt.SlagHot, 10, 5.5f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        float w = 14f + Heat * 5f;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);

        BattleEffects.Trail(Projectile, ScourgeArt.SlagMid, w * 0.65f);
        ArsenalFx.PixelLine(Projectile.Center - perp * (20f + Heat * 6f), Projectile.Center + perp * (20f + Heat * 6f),
            ScourgeArt.InkDark * (0.9f * fade), w + 6f);
        ArsenalFx.PixelLine(Projectile.Center - perp * (18f + Heat * 5f), Projectile.Center + perp * (18f + Heat * 5f),
            ScourgeArt.SlagMid * fade, w);
        ArsenalFx.PixelLine(Projectile.Center - perp * (12f + Heat * 3f), Projectile.Center + perp * (12f + Heat * 3f),
            (Heat >= 3 ? ScourgeArt.SteamWhite : ScourgeArt.SlagHot) * (fade * BattleEffects.Flash), Math.Max(4f, w * 0.4f));
        return false;
    }
}

// =============================================================================
// REWARD 2 (Decay Arena): ScourgeBlightCenser ("Belfry Purge Censer")
// Left-click (11 mana): Launches arcing Bile-Spore Canister leaving lingering
//                       toxic Spore Cloud (max 3) applying ScourgeBlightedBuff.
// Right-click (18 mana): Fires Sanctified Promethium Spark Bolt that chains into
//                        active Spore Clouds, igniting massive Backdraft Explosions!
// =============================================================================

public sealed class ScourgeBlightCenser : ModItem
{
    public const int MaxClouds = 3;

    public override string Texture => "Warhammer40kMod/Content/Items/Relics/PlagueCenser";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 96;
        Item.DamageType = DamageClass.Magic;
        Item.mana = 11;
        Item.width = 40;
        Item.height = 40;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.knockBack = 3.5f;
        Item.ArmorPenetration = 14;
        Item.value = Item.sellPrice(gold: 9);
        Item.rare = ItemRarityID.Yellow;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<ScourgeSporeOrbProj>();
        Item.shootSpeed = 12.5f;
    }

    public override bool AltFunctionUse(Player player) =>
        player.GetModPlayer<ScourgePlayer>().CenserAltCooldown <= 0;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2) mult *= 1.64f; // ~18 mana for Backdraft Ignition
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<ScourgePlayer>().CenserAltCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var sp = player.GetModPlayer<ScourgePlayer>();
        if (player.altFunctionUse == 2)
        {
            sp.CenserAltCooldown = 28;
            Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(source, player.MountedCenter + dir * 20f, dir * 18f,
                ModContent.ProjectileType<ScourgeSparkBoltProj>(), (int)(damage * 1.15f), knockback * 1.3f, player.whoAmI);
            BattleEffects.Play("Las", player.Center, 0.56f, 0.22f, 3);
            return false;
        }

        Projectile.NewProjectile(source, player.MountedCenter, velocity,
            ModContent.ProjectileType<ScourgeSporeOrbProj>(), damage, knockback, player.whoAmI);
        BattleEffects.Play("Spit", player.Center, 0.54f, -0.14f, 3);
        return false;
    }

    internal static int CountClouds(Player p)
    {
        int type = ModContent.ProjectileType<ScourgeSporeCloudProj>();
        int count = 0;
        foreach (Projectile proj in Main.ActiveProjectiles)
            if (proj.owner == p.whoAmI && proj.type == type) count++;
        return count;
    }

    internal static void EnforceCloudCap(Player p, int maxRemaining)
    {
        int type = ModContent.ProjectileType<ScourgeSporeCloudProj>();
        List<Projectile> clouds = new();
        foreach (Projectile proj in Main.ActiveProjectiles)
            if (proj.owner == p.whoAmI && proj.type == type) clouds.Add(proj);
        clouds.Sort((a, b) => a.ai[0].CompareTo(b.ai[0]));
        while (clouds.Count > maxRemaining)
        {
            Projectile oldest = clouds[0];
            clouds.RemoveAt(0);
            oldest.Kill();
        }
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int clouds = CountClouds(Main.LocalPlayer);
        tooltips.Add(new TooltipLine(Mod, "ScourgeCenserClouds",
            Words.Text("Ascension.Scourge.CenserClouds", clouds, MaxClouds))
        {
            OverrideColor = clouds > 0 ? ScourgeArt.PurgeAmber : ScourgeArt.LungBright
        });
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        ScourgeArt.DrawCenserIcon(spriteBatch, ScourgeArt.InventoryCenter(position, frame, origin, scale), drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        ScourgeArt.DrawCenserIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

public sealed class ScourgeSporeOrbProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 65;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.velocity.Y = Math.Min(12f, Projectile.velocity.Y + 0.24f);
        Projectile.rotation += 0.2f;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.45f, 0.85f, 0.20f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        target.AddBuff(ModContent.BuffType<ScourgeBlightedBuff>(), 240);

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active)
            {
                ScourgeBlightCenser.EnforceCloudCap(owner, ScourgeBlightCenser.MaxClouds - 1);
                var sp = owner.GetModPlayer<ScourgePlayer>();
                int serial = ++sp.SporeCloudSerial;
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
                    ModContent.ProjectileType<ScourgeSporeCloudProj>(), Math.Max(1, (int)(Projectile.damage * 0.42f)),
                    0.5f, Projectile.owner, serial);
            }
        }
        if (!Main.dedServ)
        {
            BattleEffects.Burst(Projectile.Center, ScourgeArt.LungBright, 12, 4.2f);
            BattleEffects.Play("Burst", Projectile.Center, 0.44f, 0.22f, 3);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        BattleEffects.Trail(Projectile, ScourgeArt.LungMid, 6f);
        ArsenalFx.PixelRect(Projectile.Center, 14f, 14f, Projectile.rotation, ScourgeArt.InkDark);
        ArsenalFx.PixelRect(Projectile.Center, 10f, 10f, Projectile.rotation, ScourgeArt.LungMid);
        ArsenalFx.PixelRect(Projectile.Center, 4f, 4f, 0f, ScourgeArt.LungBright);
        return false;
    }
}

public sealed class ScourgeSporeCloudProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    private const float CloudRadius = 62f;

    public override void SetDefaults()
    {
        Projectile.width = 112;
        Projectile.height = 112;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 420; // 7s lingering cloud
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 22;
    }

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;
        Projectile.localAI[0]++;
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.35f, 0.72f, 0.16f);
            if ((int)Projectile.localAI[0] % (BattleEffects.Reduced ? 16 : 8) == 0)
            {
                BattleEffects.Sparks(Projectile.Center + Main.rand.NextVector2Circular(44f, 36f),
                    DustID.CursedTorch, 1, 1.2f, 0.9f, -Vector2.UnitY * 0.6f);
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Projectile.Center.DistanceSQ(closest) <= CloudRadius * CloudRadius;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        target.AddBuff(ModContent.BuffType<ScourgeBlightedBuff>(), 210);

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || Projectile.ai[1] <= 0f) return;
        BattleEffects.Play("Burst", Projectile.Center, 0.72f, -0.05f, 3);
        BattleEffects.Kick(Projectile.Center, 3.6f);
        BattleEffects.Burst(Projectile.Center, ScourgeArt.PurgeAmber, 22, 7.5f);
        EngineEffects.SpawnShockwave(Projectile.Center, 16f, 128f, ScourgeArt.PurgeAmber, ScourgeArt.PurgeCore, 18, false);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float age = Projectile.localAI[0];
        float fade = Math.Clamp(age / 14f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 28f, 0f, 1f);
        float pulse = 0.92f + 0.08f * MathF.Sin(age * 0.09f + Projectile.whoAmI);
        float r = CloudRadius * pulse;

        BattleEffects.Ring(Projectile.Center, r, ScourgeArt.LungMid * (0.65f * fade), 3f, 20, age * 0.02f, MathHelper.TwoPi);
        BattleEffects.Ring(Projectile.Center, r * 0.62f, ScourgeArt.LungBright * (0.45f * fade), 2f, 14, -age * 0.03f, MathHelper.TwoPi);
        for (int i = 0; i < 4; i++)
        {
            float a = age * 0.025f + i * MathHelper.PiOver2;
            Vector2 lobe = Projectile.Center + a.ToRotationVector2() * (r * 0.42f);
            ArsenalFx.PixelRect(lobe, 18f, 14f, 0f, ScourgeArt.LungDark * (0.45f * fade));
            ArsenalFx.PixelRect(lobe, 10f, 8f, 0f, ScourgeArt.LungBright * (0.35f * fade));
        }
        return false;
    }
}

public sealed class ScourgeSparkBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private const float DetonateRadius = 128f;
    private bool _detonated;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 42;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 1.0f, 0.78f, 0.25f);

        // Ignite any of this player's Spore Clouds that the Promethium Spark passes near!
        if (Projectile.owner == Main.myPlayer && !_detonated)
        {
            int cloudType = ModContent.ProjectileType<ScourgeSporeCloudProj>();
            foreach (Projectile cloud in Main.ActiveProjectiles)
            {
                if (cloud.owner != Projectile.owner || cloud.type != cloudType) continue;
                if (cloud.Center.DistanceSQ(Projectile.Center) <= 92f * 92f)
                {
                    TriggerBackdraftChain();
                    Projectile.Kill();
                    return;
                }
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.CursedInferno, 210);
        if (Projectile.owner == Main.myPlayer && !_detonated)
            TriggerBackdraftChain();
    }

    private void TriggerBackdraftChain()
    {
        _detonated = true;
        Player owner = Main.player[Projectile.owner];
        if (!owner.active) return;

        int cloudType = ModContent.ProjectileType<ScourgeSporeCloudProj>();
        List<Vector2> centers = new();
        foreach (Projectile cloud in Main.ActiveProjectiles)
        {
            if (cloud.owner != Projectile.owner || cloud.type != cloudType) continue;
            if (cloud.Center.DistanceSQ(Projectile.Center) <= 560f * 560f)
            {
                centers.Add(cloud.Center);
                cloud.ai[1] = 1f;
                cloud.netUpdate = true;
                cloud.Kill();
            }
        }
        if (centers.Count == 0) return;

        int burstDmg = Math.Max(1, (int)(Projectile.damage * 1.95f));
        foreach (Vector2 c in centers)
        {
            // Owner-authoritative AoE burst per ignited Spore Cloud
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!npc.CanBeChasedBy() || npc.friendly || npc.immortal) continue;
                if (npc.Center.DistanceSQ(c) > DetonateRadius * DetonateRadius) continue;
                bool blighted = npc.HasBuff(ModContent.BuffType<ScourgeBlightedBuff>());
                int finalDmg = blighted ? (int)(burstDmg * 1.25f) : burstDmg;
                owner.ApplyDamageToNPC(npc, finalDmg, 5f, Math.Sign(npc.Center.X - c.X),
                    crit: blighted && Main.rand.NextBool(3), damageType: DamageClass.Magic);
                npc.AddBuff(BuffID.CursedInferno, 240);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        BattleEffects.Trail(Projectile, ScourgeArt.PurgeAmber, 7f);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        EngineEffects.PixelBeam(Projectile.Center - dir * 12f, Projectile.Center + dir * 10f,
            ScourgeArt.PurgeAmber, ScourgeArt.PurgeCore, 6f, 0.95f);
        return false;
    }
}
