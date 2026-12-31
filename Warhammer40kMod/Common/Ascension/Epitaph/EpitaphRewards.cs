using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Brief harmonic / phase cadence buff granted by Epitaph arena counterplay and reward combos.
/// </summary>
public sealed class EpitaphCadenceBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.moveSpeed += 0.14f;
        player.GetCritChance(DamageClass.Magic) += 8f;
        player.GetCritChance(DamageClass.Melee) += 8f;
    }
}

public sealed class EpitaphRewardPlayer : ModPlayer
{
    internal int SonicBeatStep;
    internal int AnchorCooldown;
    internal int GateCooldown;

    public override void OnEnterWorld()
    {
        SonicBeatStep = 0;
        AnchorCooldown = 0;
        GateCooldown = 0;
    }

    public override void PostUpdate()
    {
        if (AnchorCooldown > 0) AnchorCooldown--;
        if (GateCooldown > 0) GateCooldown--;
    }
}

internal static class EpitaphRewardArt
{
    private static Asset<Texture2D> _sonicTex, _gaussTex, _pearlTex, _crownTex;

    internal static readonly Color Ink = new(16, 12, 24);
    internal static readonly Color RoseBrass = new(236, 192, 114);
    internal static readonly Color SirenMag = new(255, 108, 204);
    internal static readonly Color SirenCyan = new(112, 246, 255);
    internal static readonly Color TombDark = new(26, 40, 46);
    internal static readonly Color TombGreen = new(118, 255, 110);
    internal static readonly Color TombGold = new(244, 218, 122);

    private static Texture2D Ready(ref Asset<Texture2D> cache, string path)
    {
        cache ??= ModContent.Request<Texture2D>(path);
        return cache.IsLoaded && !cache.Value.IsDisposed ? cache.Value : null;
    }

    internal static Vector2 InventoryCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale)
        => position + (frame.Size() * 0.5f - origin) * scale;

    internal static void DrawSirenLyreIcon(SpriteBatch sb, Vector2 center, Color tint, float rot, float scale)
    {
        if (Main.dedServ) return;
        Texture2D body = Ready(ref _sonicTex, "Warhammer40kMod/Content/Items/Weapons/SonicBlaster");
        Texture2D pearl = Ready(ref _pearlTex, "Warhammer40kMod/Content/Items/Relics/SirenPearl");
        if (body != null)
        {
            sb.Draw(body, center, null, Mul(tint, new Color(246, 198, 232)), rot, body.Size() * 0.5f,
                scale * 0.90f, SpriteEffects.None, 0f);
        }
        float s = MathF.Max(0.5f, scale);
        Vector2 crest = center + new Vector2(8f, -8f).RotatedBy(rot) * scale;
        if (pearl != null)
        {
            sb.Draw(pearl, crest, null, Mul(tint, new Color(255, 224, 244)), rot, pearl.Size() * 0.5f,
                scale * 0.52f, SpriteEffects.None, 0f);
        }
        UiBox(sb, crest, 10f * s, 4f * s, rot, Mul(tint, Ink));
        UiBox(sb, crest, 6f * s, 2f * s, rot, Mul(tint, SirenCyan));
        Vector2 harpTop = center + new Vector2(-9f, -9f).RotatedBy(rot) * scale;
        UiBox(sb, harpTop, 8f * s, 8f * s, rot + MathHelper.PiOver4, Mul(tint, Ink));
        UiBox(sb, harpTop, 4f * s, 4f * s, rot + MathHelper.PiOver4, Mul(tint, RoseBrass));
    }

    internal static void DrawPhaseScytheIcon(SpriteBatch sb, Vector2 center, Color tint, float rot, float scale)
    {
        if (Main.dedServ) return;
        Texture2D shaft = Ready(ref _gaussTex, "Warhammer40kMod/Content/Items/Weapons/GaussFlayer");
        Texture2D crown = Ready(ref _crownTex, "Warhammer40kMod/Content/Items/Relics/RoyalCrown");
        if (shaft != null)
        {
            sb.Draw(shaft, center, null, Mul(tint, new Color(172, 236, 188)), rot - 0.35f, shaft.Size() * 0.5f,
                scale * 0.92f, SpriteEffects.None, 0f);
        }
        float s = MathF.Max(0.5f, scale);
        Vector2 blade = center + new Vector2(10f, -10f).RotatedBy(rot) * scale;
        UiBox(sb, blade, 18f * s, 8f * s, rot + 0.55f, Mul(tint, Ink));
        UiBox(sb, blade, 14f * s, 4f * s, rot + 0.55f, Mul(tint, TombGreen));
        if (crown != null)
        {
            Vector2 collar = center + new Vector2(-4f, 4f).RotatedBy(rot) * scale;
            sb.Draw(crown, collar, null, Mul(tint, new Color(230, 244, 186)), rot, crown.Size() * 0.5f,
                scale * 0.45f, SpriteEffects.None, 0f);
        }
        UiBox(sb, center, 6f * s, 6f * s, rot + MathHelper.PiOver4, Mul(tint, TombGold));
    }

    private static void UiBox(SpriteBatch sb, Vector2 center, float w, float h, float rot, Color color)
    {
        if (color.A == 0 || w <= 0f || h <= 0f) return;
        sb.Draw(TextureAssets.MagicPixel.Value, center, new Rectangle(0, 0, 1, 1), color, rot,
            new Vector2(0.5f, 0.5f), new Vector2(MathF.Max(1f, w), MathF.Max(1f, h)), SpriteEffects.None, 0f);
    }

    private static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255), (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255), (byte)(a.A * b.A / 255));
}

// =============================================================================
// Reward 1 (Sonic Temple): EpitaphSirenLyre — Rhythmic 3-Beat Sonic Magic Weapon
// =============================================================================

public sealed class EpitaphSirenLyre : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/SonicBlaster";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 104;
        Item.DamageType = DamageClass.Magic;
        Item.mana = 11;
        Item.width = 48;
        Item.height = 38;
        Item.useTime = 20;
        Item.useAnimation = 20;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.knockBack = 4.2f;
        Item.ArmorPenetration = 16;
        Item.value = Item.sellPrice(gold: 8, silver: 50);
        Item.rare = ItemRarityID.Yellow;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<EpitaphChoirWave>();
        Item.shootSpeed = 14.5f;
    }

    public override bool AltFunctionUse(Player player)
        => player.GetModPlayer<EpitaphRewardPlayer>().AnchorCooldown <= 0;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EpitaphRewardPlayer>().AnchorCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var rp = player.GetModPlayer<EpitaphRewardPlayer>();

        // Right-click: Deploy / reposition 1 Acoustic Tuning Anchor at cursor (up to 480px)
        if (player.altFunctionUse == 2)
        {
            if (player.whoAmI != Main.myPlayer) return false;
            Vector2 delta = Main.MouseWorld - player.MountedCenter;
            float dist = MathF.Min(delta.Length(), 480f);
            Vector2 dir = delta.SafeNormalize(Vector2.UnitX * player.direction);
            Vector2 spot = Targeting.End(player.MountedCenter, dir, MathF.Max(32f, dist));

            int anchorType = ModContent.ProjectileType<EpitaphTuningAnchor>();
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.owner == player.whoAmI && p.type == anchorType) p.Kill();

            rp.AnchorCooldown = 20;
            Projectile.NewProjectile(source, spot, Vector2.Zero, anchorType, (int)(damage * 0.65f), knockback * 0.7f, player.whoAmI);
            BattleEffects.Play("Ready", spot, 0.62f, 0.14f, 2);
            return false;
        }

        // Left-click: 3-Beat Harmonic Crescendo (every 3rd cast fires an amplified Golden Crest)
        int beat = rp.SonicBeatStep;
        rp.SonicBeatStep = (rp.SonicBeatStep + 1) % 3;
        bool crescendo = beat == 2;
        int shotDamage = crescendo ? (int)Math.Round(damage * 1.35f) : damage;
        Vector2 vel = velocity * (crescendo ? 1.18f : 1f);

        Projectile.NewProjectile(source, position + vel.SafeNormalize(Vector2.UnitX) * 20f, vel, type,
            shotDamage, knockback * (crescendo ? 1.3f : 1f), player.whoAmI, crescendo ? 1f : 0f);
        BattleEffects.Play("Sonic", position, crescendo ? 0.62f : 0.46f, crescendo ? 0.22f : -0.05f + beat * 0.12f, 3);
        return false;
    }

    public override bool PreDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        EpitaphRewardArt.DrawSirenLyreIcon(sb, EpitaphRewardArt.InventoryCenter(position, frame, origin, scale), drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch sb, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        EpitaphRewardArt.DrawSirenLyreIcon(sb, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

public sealed class EpitaphChoirWave : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    private bool Crescendo => Projectile.ai[0] >= 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 72;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            Vector3 rgb = Crescendo ? new Vector3(0.92f, 0.78f, 0.34f) : new Vector3(0.86f, 0.34f, 0.72f);
            Lighting.AddLight(Projectile.Center, rgb * (0.55f * BattleEffects.Flash));
        }

        // Passing through the owner's Tuning Anchor triggers a stereo Harmonic Echo Burst!
        if (Projectile.owner == Main.myPlayer && Projectile.localAI[1] == 0f)
        {
            int anchorType = ModContent.ProjectileType<EpitaphTuningAnchor>();
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != Projectile.owner || p.type != anchorType || p.ai[1] > 0f) continue;
                if (p.Center.DistanceSQ(Projectile.Center) <= 68f * 68f)
                {
                    Projectile.localAI[1] = 1f;
                    p.ai[1] = 16f;
                    p.netUpdate = true;
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), p.Center, Vector2.Zero,
                        ModContent.ProjectileType<EpitaphEchoPulse>(), Math.Max(1, (int)(Projectile.damage * 0.65f)),
                        Projectile.knockBack * 0.7f, Projectile.owner);
                    Main.player[Projectile.owner].AddBuff(ModContent.BuffType<EpitaphCadenceBuff>(), 240);
                    BattleEffects.Play("Shield", p.Center, 0.58f, 0.25f, 2);
                    break;
                }
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Crescendo)
        {
            target.AddBuff(BuffID.ShadowFlame, 180);
            target.AddBuff(BuffID.Slow, 120);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float angle = Projectile.rotation;
        Vector2 dir = angle.ToRotationVector2();
        float span = (Crescendo ? 26f : 18f) + Math.Min(16f, Projectile.localAI[0] * 0.3f);
        Vector2 pivot = Projectile.Center - dir * (span * 0.5f);
        Color mid = Crescendo ? EpitaphRewardArt.RoseBrass : EpitaphRewardArt.SirenMag;
        Color core = Crescendo ? EpitaphRewardArt.SirenCyan : Color.White;

        BattleEffects.Ring(pivot, span, EpitaphRewardArt.Ink, 8f, 12, angle - 0.85f, 1.70f);
        BattleEffects.Ring(pivot, span, mid, 4f, 12, angle - 0.85f, 1.70f);
        BattleEffects.Ring(pivot, span + 3f, core * BattleEffects.Flash, 2f, 12, angle - 0.65f, 1.30f);
        return false;
    }
}

public sealed class EpitaphTuningAnchor : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/MirrorShard";

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 720; // 12s
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1300f * 1300f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        if (Projectile.ai[1] > 0f) Projectile.ai[1]--;
        Projectile.velocity = Vector2.Zero;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.45f, 0.85f, 0.92f) * (0.55f * BattleEffects.Flash));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float flare = Math.Clamp(Projectile.ai[1] / 16f, 0f, 1f);
        Vector2 p = ArsenalFx.Snap2(Projectile.Center + new Vector2(0f, MathF.Sin(Projectile.localAI[0] * 0.08f) * 3f));

        BattleEffects.Ring(p, 26f + flare * 12f, EpitaphRewardArt.SirenCyan * (0.72f + 0.28f * flare), 2f, 16);
        ArsenalFx.PixelRect(p, 14f, 22f, 0f, EpitaphRewardArt.Ink);
        ArsenalFx.PixelRect(p, 8f, 16f, 0f, EpitaphRewardArt.RoseBrass);
        ArsenalFx.PixelRect(p, 4f, 10f, 0f, flare > 0.2f ? Color.White : EpitaphRewardArt.SirenCyan);
        return false;
    }
}

public sealed class EpitaphEchoPulse : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 240;
        Projectile.height = 240;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 14;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft >= 10 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        => targetHitbox.ClosestPointInRect(Projectile.Center).DistanceSQ(Projectile.Center) <= 150f * 150f;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float t = 1f - Projectile.timeLeft / 14f;
        float r = MathHelper.Lerp(26f, 150f, 1f - (1f - t) * (1f - t));
        float fade = Projectile.timeLeft / 14f;
        ArsenalFx.ShockRing(Projectile.Center, r, EpitaphRewardArt.SirenCyan, EpitaphRewardArt.RoseBrass, 4f, 24, fade);
        return false;
    }
}

// =============================================================================
// Reward 2 (Necropolis Tomb): EpitaphPhaseScythe — Phase-Reaper Melee Warscythe
// =============================================================================

public sealed class EpitaphPhaseScythe : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/GaussFlayer";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 112;
        Item.DamageType = DamageClass.Melee;
        Item.width = 56;
        Item.height = 56;
        Item.useTime = 22;
        Item.useAnimation = 22;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 5.5f;
        Item.ArmorPenetration = 22;
        Item.value = Item.sellPrice(gold: 8, silver: 50);
        Item.rare = ItemRarityID.Yellow;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<EpitaphPhaseSlash>();
        Item.shootSpeed = 12f;
    }

    public override bool AltFunctionUse(Player player)
        => player.GetModPlayer<EpitaphRewardPlayer>().GateCooldown <= 0;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<EpitaphRewardPlayer>().GateCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var rp = player.GetModPlayer<EpitaphRewardPlayer>();

        // Right-click: Open a Spatial Rift Gate at cursor & fire a convergent Dimensional Gauss Crossfire Lance
        if (player.altFunctionUse == 2)
        {
            if (player.whoAmI != Main.myPlayer) return false;
            Vector2 delta = Main.MouseWorld - player.MountedCenter;
            float dist = MathF.Min(delta.Length(), 480f);
            Vector2 dir = delta.SafeNormalize(Vector2.UnitX * player.direction);
            Vector2 spot = Targeting.End(player.MountedCenter, dir, MathF.Max(36f, dist));

            int gateType = ModContent.ProjectileType<EpitaphRiftGateProj>();
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.owner == player.whoAmI && p.type == gateType) p.Kill();

            rp.GateCooldown = 28;
            Projectile.NewProjectile(source, spot, Vector2.Zero, gateType, damage, knockback, player.whoAmI);

            // Convergent Rift Lance fires immediately from the opened gate back along the player axis
            Vector2 lanceDir = (player.MountedCenter - spot).SafeNormalize(-dir);
            float lanceLen = MathF.Max(40f, spot.Distance(player.MountedCenter));
            Projectile.NewProjectile(source, spot, lanceDir, ModContent.ProjectileType<EpitaphRiftLanceProj>(),
                (int)Math.Round(damage * 1.20f), knockback, player.whoAmI, lanceLen);

            player.AddBuff(ModContent.BuffType<EpitaphCadenceBuff>(), 240);
            BattleEffects.Play("Rift", spot, 0.65f, 0.16f, 2);
            BattleEffects.Play("Gauss", spot, 0.58f, -0.10f, 2);
            return false;
        }

        // Left-click: Wide piercing emerald Phase-Reaper Warscythe arc + echo lance if player has an open Rift Gate
        float aim = velocity.ToRotation();
        float swingSign = player.direction >= 0 ? 1f : -1f;
        Projectile.NewProjectile(source, player.MountedCenter, aim.ToRotationVector2(), type, damage, knockback,
            player.whoAmI, aim, swingSign);
        BattleEffects.Play("Cleave", position, 0.62f, 0.08f, 3);

        // If an active Rift Gate exists, sync a short crossfire lance toward the aim point!
        if (player.whoAmI == Main.myPlayer)
        {
            int gateType = ModContent.ProjectileType<EpitaphRiftGateProj>();
            foreach (Projectile g in Main.ActiveProjectiles)
            {
                if (g.owner != player.whoAmI || g.type != gateType || g.ai[1] > 0f) continue;
                g.ai[1] = 24f;
                g.netUpdate = true;
                Vector2 targetPt = Main.MouseWorld;
                Vector2 gDir = (targetPt - g.Center).SafeNormalize(aim.ToRotationVector2());
                Vector2 end = Targeting.End(g.Center, gDir, 440f);
                float len = MathF.Max(28f, g.Center.Distance(end));
                Projectile.NewProjectile(source, g.Center, gDir, ModContent.ProjectileType<EpitaphRiftLanceProj>(),
                    (int)Math.Round(damage * 0.55f), knockback * 0.6f, player.whoAmI, len);
                BattleEffects.Play("Gauss", g.Center, 0.42f, 0.20f, 2);
                break;
            }
        }
        return false;
    }

    public override bool PreDrawInInventory(SpriteBatch sb, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        EpitaphRewardArt.DrawPhaseScytheIcon(sb, EpitaphRewardArt.InventoryCenter(position, frame, origin, scale), drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch sb, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        EpitaphRewardArt.DrawPhaseScytheIcon(sb, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

public sealed class EpitaphPhaseSlash : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    private const int Duration = 16;
    private float Aim => Projectile.ai[0];
    private float Sign => Projectile.ai[1] >= 0f ? 1f : -1f;

    public override void SetDefaults()
    {
        Projectile.width = 148;
        Projectile.height = 148;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Duration;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead) { Projectile.Kill(); return; }
        Projectile.Center = owner.MountedCenter;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center + Aim.ToRotationVector2() * 54f, new Vector3(0.26f, 0.88f, 0.34f) * (0.55f * BattleEffects.Flash));
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float t = 1f - Projectile.timeLeft / (float)Duration;
        float curAngle = Aim + Sign * MathHelper.Lerp(-1.15f, 1.15f, t);
        Vector2 tip = Projectile.Center + curAngle.ToRotationVector2() * 108f;
        return Targeting.Hits(targetHitbox, Projectile.Center, tip, 28f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => target.AddBuff(BuffID.CursedInferno, 180);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float t = 1f - Projectile.timeLeft / (float)Duration;
        float head = Aim + Sign * MathHelper.Lerp(-1.15f, 1.25f, t);
        float tail = Aim + Sign * MathHelper.Lerp(-1.35f, 0.35f, t * t);
        float fade = Math.Clamp(Projectile.timeLeft / 6f, 0f, 1f);

        ArsenalFx.SlashRibbon(Projectile.Center, 84f, 14f, tail, head,
            EpitaphRewardArt.Ink, EpitaphRewardArt.TombGreen, EpitaphRewardArt.TombGold, 10, fade);
        // Warscythe haft + emerald crescent head
        Vector2 tip = Projectile.Center + head.ToRotationVector2() * 92f;
        ArsenalFx.PixelLine(Projectile.Center, tip, EpitaphRewardArt.TombDark, 6f);
        ArsenalFx.PixelLine(Projectile.Center + head.ToRotationVector2() * 48f, tip, EpitaphRewardArt.TombGreen * fade, 4f);
        return false;
    }
}

public sealed class EpitaphRiftGateProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/Pylon";

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 52;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600; // 10s
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1300f * 1300f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.localAI[0]++;
        if (Projectile.ai[1] > 0f) Projectile.ai[1]--;
        Projectile.velocity = Vector2.Zero;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.24f, 0.84f, 0.34f) * (0.55f * BattleEffects.Flash));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float flare = Math.Clamp(Projectile.ai[1] / 24f, 0f, 1f);
        Vector2 p = ArsenalFx.Snap2(Projectile.Center + new Vector2(0f, MathF.Sin(Projectile.localAI[0] * 0.08f) * 3f));

        ArsenalFx.PixelRect(p, 24f, 44f, 0f, EpitaphRewardArt.Ink);
        ArsenalFx.PixelRect(p, 18f, 38f, 0f, EpitaphRewardArt.TombDark);
        ArsenalFx.PixelRect(p, 8f, 30f, 0f, EpitaphRewardArt.TombGreen * (0.80f + 0.20f * flare));
        ArsenalFx.PixelRect(p, 4f, 22f, 0f, (flare > 0.2f ? EpitaphRewardArt.TombGold : Color.White) * BattleEffects.Flash);
        return false;
    }
}

public sealed class EpitaphRiftLanceProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    private const int Life = 12;
    private float Length => MathF.Max(24f, Projectile.ai[0]);
    private Vector2 Dir => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Dir * Length;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Life;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft == Life - 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        => Projectile.timeLeft == Life - 1 && Targeting.Hits(targetHitbox, Projectile.Center, End, 16f);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => target.AddBuff(BuffID.CursedInferno, 150);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Projectile.timeLeft / (float)Life;
        EngineEffects.PixelBeam(Projectile.Center, End, EpitaphRewardArt.TombGreen, EpitaphRewardArt.TombGold, 10f * fade + 2f, fade);
        return false;
    }
}
