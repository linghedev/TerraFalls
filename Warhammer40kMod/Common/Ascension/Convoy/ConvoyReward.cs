using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Bit 7 Cross-Region Convoy Finale reward: Lord-Castellan's Vox Baton.
/// Left-click designates a high-arc, room-safe Earthshaker Artillery Shell onto the cursor.
/// Right-click triggers a Tactical Vox Pulse: fires live Convoy/Chapter C artillery barrage if deployed,
/// or unleashes a rapid las-suppression volley and grants ConvoyRallyBuff.
/// </summary>
public sealed class ConvoyVoxBaton : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/VictoryStandard";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 88;
        Item.DamageType = DamageClass.Generic;
        Item.width = 40;
        Item.height = 40;
        Item.useTime = 32;
        Item.useAnimation = 32;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.noMelee = true;
        Item.knockBack = 6.5f;
        Item.ArmorPenetration = 12;
        Item.mana = 12;
        Item.value = Item.sellPrice(gold: 9);
        Item.rare = ItemRarityID.Yellow;
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<ConvoyBatonShell>();
        Item.shootSpeed = 14f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 1.8f;
    }

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 1.25f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 1.25f : 1f;

    public override bool Shoot(
        Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        if (player.altFunctionUse == 2)
        {
            player.AddBuff(ModContent.BuffType<ConvoyRallyBuff>(), 10 * 60);
            BattleEffects.Play("Ready", player.Center, 0.72f);

            // If our armored column is currently deployed nearby, issue live artillery barrage at cursor!
            var sys = ConvoySystem.Current;
            if (sys != null && sys.HasActiveColumn && player.whoAmI == Main.myPlayer
                && player.DistanceSQ(sys.GetColumnCenter()) <= ConvoyConstants.EngageRadius * ConvoyConstants.EngageRadius)
            {
                Conquest.Send(ConvoyConstants.ChannelId, 3, 0);
            }

            // Also fire a 3-bolt tactical suppression burst toward cursor
            if (player.whoAmI == Main.myPlayer)
            {
                Vector2 dir = (Main.MouseWorld - player.Center).SafeNormalize(Vector2.UnitX * player.direction);
                int boltType = ModContent.ProjectileType<ConvoyVoxBolt>();
                int boltDmg = Math.Max(24, (int)(damage * 0.62f));
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 v = dir.RotatedBy(i * 0.14f) * 16.5f;
                    Projectile.NewProjectile(source, player.Center - Vector2.UnitY * 6f, v, boltType, boltDmg, 2.5f, player.whoAmI);
                }
            }
            return false;
        }

        // Left-click: launch arcing Earthshaker shell from player's rear flank toward cursor
        if (player.whoAmI == Main.myPlayer)
        {
            Vector2 target = Main.MouseWorld;
            Vector2 delta = target - player.Center;
            if (delta.Length() > 780f)
                target = player.Center + delta.SafeNormalize(Vector2.UnitX) * 780f;

            Vector2 origin = player.Center + new Vector2(-player.direction * 22f, -26f);
            Projectile.NewProjectile(
                source, origin, Vector2.Zero, ModContent.ProjectileType<ConvoyBatonShell>(),
                damage, knockback, player.whoAmI, target.X, target.Y, 0f);
            BattleEffects.Play("Missile", origin, 0.62f, -0.22f);
        }
        return false;
    }

    public override void PostDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        DrawVoxCrestOverlay(spriteBatch, center, drawColor, scale);
    }

    public override void PostDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, float rotation, float scale, int whoAmI)
    {
        Vector2 center = Item.Center - Main.screenPosition;
        DrawVoxCrestOverlay(spriteBatch, center, lightColor, scale);
    }

    private static void DrawVoxCrestOverlay(SpriteBatch sb, Vector2 center, Color tint, float scale)
    {
        if (Main.dedServ || TextureAssets.MagicPixel?.Value == null) return;
        float s = MathF.Max(0.5f, scale);
        Texture2D px = TextureAssets.MagicPixel.Value;
        Color ink = new Color(22, 15, 36) * (tint.A / 255f);
        Color gold = new Color(252, 212, 104);
        Color cyan = new Color(88, 224, 255);

        Vector2 head = center + new Vector2(6f * s, -8f * s);
        sb.Draw(px, head, new Rectangle(0, 0, 1, 1), ink, 0f, new Vector2(0.5f), new Vector2(10f * s, 10f * s), SpriteEffects.None, 0f);
        sb.Draw(px, head, new Rectangle(0, 0, 1, 1), gold, 0f, new Vector2(0.5f), new Vector2(6f * s, 6f * s), SpriteEffects.None, 0f);
        sb.Draw(px, head, new Rectangle(0, 0, 1, 1), cyan, 0f, new Vector2(0.5f), new Vector2(3f * s, 3f * s), SpriteEffects.None, 0f);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient<HiveSynapse>(3)
            .AddIngredient<TyrantFang>(2)
            .AddTile<ImperialForge>()
            .AddCondition(
                Language.GetText(Words.Root + "Ascension.Convoy.BatonCondition"),
                () => Conquest.Won(ConvoyConstants.VictoryBit))
            .Register();
    }
}

public sealed class ConvoyBatonShell : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    private const int FlightTicks = 34;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false; // Hover-guided arc clears room ceilings cleanly
        Projectile.ignoreWater = true;
        Projectile.timeLeft = FlightTicks + 3;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
    }

    public override bool? CanDamage() => Projectile.localAI[0] >= FlightTicks;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[1] = Projectile.Center.X;
            Projectile.localAI[2] = Projectile.Center.Y;
        }

        Vector2 start = new(Projectile.localAI[1], Projectile.localAI[2]);
        Vector2 dest = new(Projectile.ai[0], Projectile.ai[1]);
        Projectile.localAI[0]++;
        int age = (int)Projectile.localAI[0];

        if (age < FlightTicks)
        {
            float t = age / (float)FlightTicks;
            Vector2 prev = Projectile.Center;
            float arc = Collision.CanHitLine(start, 2, 2, Vector2.Lerp(start, dest, 0.5f) - Vector2.UnitY * 80f, 2, 2)
                ? 110f
                : 30f;
            Vector2 lin = Vector2.Lerp(start, dest, t);
            Projectile.Center = new Vector2(lin.X, lin.Y - 4f * t * (1f - t) * arc);
            Projectile.velocity = Projectile.Center - prev;
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            return;
        }

        // Detonation frame: expand hitbox for 2 ticks cleanly
        if (age == FlightTicks)
        {
            Projectile.Resize(124, 124);
            Projectile.Center = dest;
            Projectile.velocity = Vector2.Zero;
            Projectile.timeLeft = 2;

            if (!Main.dedServ)
            {
                BattleEffects.Play("Burst", dest, 0.72f, -0.22f);
                BattleEffects.Kick(dest, 4.4f, 950f);
                BattleEffects.Sparks(dest, DustID.Torch, 12, 5.5f, 1.2f);
                EngineEffects.SpawnShockwave(dest, 10f, 96f, new Color(252, 206, 92), new Color(255, 244, 204), 18, grounded: true);
                EngineEffects.SpawnDebris(dest, BattleEffects.Reduced ? 4 : 9, 2.5f, 6.2f, new Color(36, 32, 44), new Color(255, 132, 66), -4f);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Projectile.localAI[0] >= FlightTicks)
            return false;

        Vector2 dest = new(Projectile.ai[0], Projectile.ai[1]);
        float prog = Math.Clamp(Projectile.localAI[0] / FlightTicks, 0f, 1f);
        Color amber = new Color(252, 196, 86) * (0.82f * BattleEffects.Flash);
        EngineEffects.GroundEllipse(dest, MathHelper.Lerp(42f, 14f, prog), MathHelper.Lerp(12f, 4f, prog), amber, 2f, 14);
        BattleEffects.Trail(Projectile, amber, 5f);
        EngineEffects.PixelBox(Projectile.Center, 10, 10, new Color(22, 15, 36));
        EngineEffects.PixelBox(Projectile.Center, 6, 6, new Color(255, 236, 178));
        return false;
    }
}

public sealed class ConvoyVoxBolt : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 75;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.72f, 0.50f, 0.20f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        BattleEffects.Trail(Projectile, new Color(255, 146, 74), 3.5f);
        EngineEffects.PixelBox(Projectile.Center, 6, 6, new Color(255, 240, 198));
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
            BattleEffects.Sparks(Projectile.Center, DustID.Torch, 4, 2.6f, 0.9f);
    }
}

public sealed class ConvoyRallyBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetDamage(DamageClass.Generic) += 0.08f;
        player.statDefense += 6;
        player.moveSpeed += 0.10f;
    }
}
