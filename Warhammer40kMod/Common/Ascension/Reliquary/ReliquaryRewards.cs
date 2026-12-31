using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

// ============================================================================
// Supporting Buffs for Reliquary Adventures & Functional Exploration Rewards
// ============================================================================

public sealed class ReliquaryStrideBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.moveSpeed += 0.16f;
        player.jumpSpeedBoost += 1.4f;
        player.noFallDmg = true;
    }
}

public sealed class ReliquaryWatchBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.detectCreature = true;
        player.findTreasure = true;
        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(player.Center, 0.85f * f, 0.72f * f, 0.36f * f);
        }
    }
}

public sealed class ReliquaryFlameBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.lifeRegen += 2;
        if (!Main.dedServ)
        {
            float f = BattleEffects.Flash;
            Lighting.AddLight(player.Center, 0.96f * f, 0.66f * f, 0.24f * f);
        }
    }
}

public sealed class ReliquaryCenserCooldownBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}

public sealed class ReliquaryPhaseBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.moveSpeed += 0.18f;
        if (!Main.dedServ && Main.GameUpdateCount % (BattleEffects.Reduced ? 10 : 5) == 0)
            BattleEffects.Sparks(player.Center, DustID.CursedTorch, 1, 1.8f, 0.85f);
    }
}

public sealed class ReliquaryFoldCooldownBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}

// ============================================================================
// Five Unique Functional Exploration Rewards (one per landmark site 0..4)
// ============================================================================

/// <summary>
/// Site 0 (City) Reward: Watch-Tower Carillon.
/// Active exploration utility relic: tolls a resonant watch-bell that grants Watch-Route Stride,
/// reveals nearby threats &amp; caches, and emits a golden acoustic shock ring.
/// </summary>
public sealed class ReliquaryWatchBell : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/VictoryStandard";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.noMelee = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 4);
    }

    public override bool CanUseItem(Player player) => player.GetModPlayer<ReliquaryPlayer>().BellCooldown <= 0;

    public override bool? UseItem(Player player)
    {
        var rp = player.GetModPlayer<ReliquaryPlayer>();
        rp.BellCooldown = 600; // 10 seconds

        player.AddBuff(ModContent.BuffType<ReliquaryStrideBuff>(), 480);
        player.AddBuff(ModContent.BuffType<ReliquaryWatchBuff>(), 480);

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            foreach (Player ally in Main.ActivePlayers)
            {
                if (ally.whoAmI == player.whoAmI || ally.dead || ally.ghost) continue;
                if (ally.DistanceSQ(player.Center) <= 520f * 520f)
                {
                    ally.AddBuff(ModContent.BuffType<ReliquaryStrideBuff>(), 480);
                    ally.AddBuff(ModContent.BuffType<ReliquaryWatchBuff>(), 480);
                }
            }
        }

        if (player.whoAmI == Main.myPlayer)
        {
            int dmg = Main.hardMode ? 52 : 26;
            Projectile.NewProjectile(
                player.GetSource_ItemUse(Item),
                player.Center,
                Vector2.Zero,
                ModContent.ProjectileType<ReliquaryPulseProj>(),
                dmg,
                6.5f,
                player.whoAmI,
                0f, // mode 0 = Watch-Bell acoustic ring
                290f
            );
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Toll", player.Center, 0.78f, 0.12f, 2);
            BattleEffects.Kick(player.Center, 2.2f);
            BattleEffects.Burst(player.Center, ReliquaryData.SiteAccent(0), 16, 4.8f);
        }
        return true;
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        ReliquaryIconArt.DrawWatchBell(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        ReliquaryIconArt.DrawWatchBell(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

/// <summary>
/// Site 1 (Cathedral) Reward: Sanctified Flame Censer.
/// Equippable accessory: sheds warm sanctuary light, grants Faith DR and regeneration above 50% HP,
/// and triggers an automatic Sanctified Flame Purge on low HP or fire/shadowflame affliction.
/// </summary>
public sealed class ReliquarySacredCenser : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/PlagueCenser";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 4);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetModPlayer<ReliquaryPlayer>().HasSacredCenser = true;
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        ReliquaryIconArt.DrawSacredCenser(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        ReliquaryIconArt.DrawSacredCenser(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

/// <summary>
/// Site 2 (Works / Factory) Reward: Voltaic Grid Coil.
/// Equippable accessory: +10% move speed, +12% mining speed, builds static charge while moving
/// that discharges a 3-target Chain Voltaic Arc on your next attack.
/// </summary>
public sealed class ReliquaryDynamoCoil : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/OverchargeCore";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 4);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetModPlayer<ReliquaryPlayer>().HasDynamoCoil = true;
        player.moveSpeed += 0.10f;
        player.pickSpeed -= 0.12f;
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        ReliquaryIconArt.DrawDynamoCoil(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        ReliquaryIconArt.DrawDynamoCoil(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

/// <summary>
/// Site 3 (Hive) Reward: Synaptic Pheromone Gland.
/// Equippable accessory: Poison/Venom immunity, +1 minion slot, +8% summon/ranged damage,
/// periodic Acid Spore mark on nearby foes, and acid spore burst on kills.
/// </summary>
public sealed class ReliquaryBioGland : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/HiveLure";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 4);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetModPlayer<ReliquaryPlayer>().HasBioGland = true;
        player.buffImmune[BuffID.Poisoned] = true;
        player.buffImmune[BuffID.Venom] = true;
        player.maxMinions += 1;
        player.GetDamage(DamageClass.Summon) += 0.08f;
        player.GetDamage(DamageClass.Ranged) += 0.08f;
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        ReliquaryIconArt.DrawBioGland(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        ReliquaryIconArt.DrawBioGland(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

/// <summary>
/// Site 4 (Tomb) Reward: Folding-Space Tesseract.
/// Active spatial mobility relic:
/// LMB folds space cleanly to cursor (validated safe non-solid spot) with phase-dodge grace + stasis pulse.
/// RMB places a personal Folding Anchor (16s) or folds straight back to it on second press.
/// </summary>
public sealed class ReliquaryPhaseKey : ModItem
{
    public const float MaxBlinkRange = 285f;
    public const float MaxRecallRange = 980f;

    public override string Texture => "Warhammer40kMod/Content/Items/Relics/TombKey";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 18;
        Item.useAnimation = 18;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 5);
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        var rp = player.GetModPlayer<ReliquaryPlayer>();
        if (player.altFunctionUse == 2)
        {
            // Placing an anchor is free even on cooldown; recalling requires off cooldown & in range
            if (rp.FoldAnchorTicks > 0)
            {
                return !player.HasBuff(ModContent.BuffType<ReliquaryFoldCooldownBuff>()) &&
                    player.DistanceSQ(rp.FoldAnchorPos) <= MaxRecallRange * MaxRecallRange &&
                    ReliquaryData.HasSafeStandSpace(rp.FoldAnchorPos);
            }
            return ReliquaryData.HasSafeStandSpace(player.Bottom);
        }

        if (player.HasBuff(ModContent.BuffType<ReliquaryFoldCooldownBuff>()))
            return false;
        if (player.whoAmI == Main.myPlayer && !TryResolveBlinkSpot(player, Main.MouseWorld, out _))
            return false;
        return true;
    }

    public override bool? UseItem(Player player)
    {
        var rp = player.GetModPlayer<ReliquaryPlayer>();
        if (player.altFunctionUse == 2)
        {
            if (rp.FoldAnchorTicks <= 0)
            {
                rp.FoldAnchorPos = player.Bottom;
                rp.FoldAnchorTicks = 16 * 60;
                if (!Main.dedServ)
                {
                    BattleEffects.Play("Lock", player.Center, 0.55f, 0.16f, 2);
                    BattleEffects.Burst(player.Bottom - Vector2.UnitY * 18f, ReliquaryData.SiteAccent(4), 12, 3.6f);
                }
                return true;
            }

            // Recall to anchor
            Vector2 destFeet = rp.FoldAnchorPos;
            rp.FoldAnchorTicks = 0;
            rp.FoldAnchorPos = Vector2.Zero;
            ExecuteFoldTeleport(player, rp, destFeet, 300);
            return true;
        }

        if (player.whoAmI == Main.myPlayer && TryResolveBlinkSpot(player, Main.MouseWorld, out Vector2 blinkFeet))
        {
            ExecuteFoldTeleport(player, rp, blinkFeet, 420);
        }
        return true;
    }

    private static void ExecuteFoldTeleport(Player player, ReliquaryPlayer rp, Vector2 destFeet, int cooldownTicks)
    {
        Vector2 origin = player.Center;
        Vector2 targetTopLeft = new(destFeet.X - player.width * 0.5f, destFeet.Y - player.height);
        if (Collision.SolidCollision(targetTopLeft, player.width, player.height))
            return;

        player.Teleport(targetTopLeft, TeleportationStyleID.DebugTeleport);
        player.velocity *= 0.25f;
        player.fallStart = (int)(player.position.Y / 16f);
        if (Main.netMode == NetmodeID.MultiplayerClient && player.whoAmI == Main.myPlayer)
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);

        rp.PhaseGraceTicks = 24;
        player.AddBuff(ModContent.BuffType<ReliquaryPhaseBuff>(), 90);
        player.AddBuff(ModContent.BuffType<ReliquaryFoldCooldownBuff>(), cooldownTicks);

        if (player.whoAmI == Main.myPlayer)
        {
            int dmg = Main.hardMode ? 58 : 28;
            Projectile.NewProjectile(
                player.GetSource_Misc("ReliquaryPhaseKey"),
                player.Center,
                Vector2.Zero,
                ModContent.ProjectileType<ReliquaryPulseProj>(),
                dmg,
                4f,
                player.whoAmI,
                2f, // mode 2 = Tomb Stasis Pulse
                165f
            );
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Warp", origin, 0.52f, 0.22f, 2);
            BattleEffects.Play("Blink", player.Center, 0.56f, 0.18f, 2);
            BattleEffects.Burst(origin, ReliquaryData.SiteAccent(4), 10, 4.2f);
            BattleEffects.Burst(player.Center, ReliquaryData.SiteAccent(4), 14, 4.8f);
        }
    }

    private static bool TryResolveBlinkSpot(Player player, Vector2 cursor, out Vector2 feet)
    {
        Vector2 from = player.Center;
        Vector2 delta = cursor - from;
        float dist = delta.Length();
        if (dist < 28f)
        {
            feet = player.Bottom;
            return false;
        }
        Vector2 dir = delta / dist;
        float maxDist = MathF.Min(dist, MaxBlinkRange);

        // Step backward from desired point to find the furthest unobstructed safe space
        for (float d = maxDist; d >= 36f; d -= 16f)
        {
            Vector2 probeCenter = from + dir * d;
            Vector2 candFeet = probeCenter + new Vector2(0f, player.height * 0.5f);
            Vector2 topLeft = new(candFeet.X - player.width * 0.5f, candFeet.Y - player.height);
            if (!ReliquaryData.ValidWorldPos(candFeet)) continue;
            if (Collision.SolidCollision(topLeft, player.width, player.height)) continue;
            if (Collision.LavaCollision(topLeft, player.width, player.height)) continue;
            feet = candFeet;
            return true;
        }

        feet = player.Bottom;
        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        var rp = Main.LocalPlayer.GetModPlayer<ReliquaryPlayer>();
        if (rp.FoldAnchorTicks > 0)
        {
            int sec = (rp.FoldAnchorTicks + 59) / 60;
            tooltips.Add(new TooltipLine(Mod, "ReliquaryAnchorStatus",
                Words.Text("Ascension.Reliquary.AnchorLive", sec))
            {
                OverrideColor = ReliquaryData.SiteAccent(4)
            });
        }
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        ReliquaryIconArt.DrawPhaseKey(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        ReliquaryIconArt.DrawPhaseKey(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

// ============================================================================
// Reward Supporting Projectiles (all with verified backing textures + 2x2 PreDraw)
// ============================================================================

/// <summary>
/// Expanding 2x2 pixel ring projectile used by WatchBell (mode 0), SacredCenser (mode 1), and PhaseKey (mode 2).
/// ai[0] = mode (0 gold bell, 1 sacred fire, 2 emerald stasis), ai[1] = max radius.
/// </summary>
public sealed class ReliquaryPulseProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private int Mode => (int)Projectile.ai[0];
    private float MaxRadius => MathF.Max(80f, Projectile.ai[1]);

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 18;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float t = 1f - Projectile.timeLeft / 18f;
        float radius = MaxRadius * MathHelper.Clamp(t * 1.1f, 0.2f, 1f);
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return Vector2.DistanceSquared(closest, Projectile.Center) <= radius * radius;
    }

    public override void AI()
    {
        if (!Main.dedServ)
        {
            Color c = Mode switch
            {
                1 => ReliquaryData.SiteAccent(1),
                2 => ReliquaryData.SiteAccent(4),
                _ => ReliquaryData.SiteAccent(0)
            };
            Lighting.AddLight(Projectile.Center, c.ToVector3() * (0.7f * BattleEffects.Flash));
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Mode == 1)
            target.AddBuff(BuffID.OnFire3, 210);
        else if (Mode == 2)
        {
            target.AddBuff(BuffID.Electrified, 240);
            target.AddBuff(BuffID.Slow, 240);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float progress = 1f - Projectile.timeLeft / 18f;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        float radius = MaxRadius * (0.18f + 0.82f * progress);
        Color accent = Mode switch
        {
            1 => ReliquaryData.SiteAccent(1),
            2 => ReliquaryData.SiteAccent(4),
            _ => ReliquaryData.SiteAccent(0)
        };
        BattleEffects.Ring(Projectile.Center, radius, ReliquaryData.InkDark * (0.75f * fade), 6f, 24);
        BattleEffects.Ring(Projectile.Center, radius, accent * (fade * (0.65f + 0.35f * BattleEffects.Flash)), 3f, 24);
        return false;
    }
}

/// <summary>
/// Crisp jagged 2x2 voltaic arc segment emitted by ReliquaryDynamoCoil.
/// ai[0] = length, ai[1] = hop index.
/// </summary>
public sealed class ReliquaryArcProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    private float Length => MathF.Max(16f, Projectile.ai[0]);
    private Vector2 Dir => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Dir * Length;

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 11;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.timeLeft >= 10 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        return Targeting.Hits(targetHitbox, Projectile.Center, End, 16f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 150);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 11f, 0f, 1f);
        ArsenalFx.JaggedBolt(Projectile.Center, End, ReliquaryData.SiteAccent(2), Color.White,
            3.5f, 10f, Projectile.whoAmI * 17 + (int)(Main.GameUpdateCount / 3), 6, fade);
        return false;
    }
}

/// <summary>
/// Acid spore cloud burst released on kills when wearing ReliquaryBioGland.
/// </summary>
public sealed class ReliquarySporeProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";

    public override void SetDefaults()
    {
        Projectile.width = 88;
        Projectile.height = 88;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 28;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        if (!Main.dedServ && Projectile.timeLeft % (BattleEffects.Reduced ? 8 : 4) == 0)
        {
            BattleEffects.Sparks(Projectile.Center + Main.rand.NextVector2Circular(26f, 26f),
                DustID.CursedTorch, 1, 1.6f, 0.9f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Venom, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 16f, 0f, 1f);
        float r = 18f + (1f - Projectile.timeLeft / 28f) * 26f;
        BattleEffects.Ring(Projectile.Center, r, ReliquaryData.SiteSecondary(3) * (0.7f * fade), 4f, 14);
        BattleEffects.Ring(Projectile.Center, r * 0.65f, ReliquaryData.SiteAccent(3) * (0.85f * fade), 2f, 12);
        return false;
    }
}

// ============================================================================
// Bespoke 2x2 Pixel-Art Item Icon Renderer (zero allocations, dedServ safe)
// ============================================================================

internal static class ReliquaryIconArt
{
    private static void Box(SpriteBatch sb, Vector2 center, float ox, float oy, float w, float h, float scale, Color c)
    {
        float s = MathF.Max(0.5f, scale);
        sb.Draw(TextureAssets.MagicPixel.Value,
            center + new Vector2(ox, oy) * s,
            new Rectangle(0, 0, 1, 1),
            c,
            0f,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(2f, w * s), MathF.Max(2f, h * s)),
            SpriteEffects.None,
            0f);
    }

    private static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255));

    public static void DrawWatchBell(SpriteBatch sb, Vector2 c, Color tint, float scale)
    {
        Color ink = Mul(tint, ReliquaryData.InkDark);
        Color iron = Mul(tint, ReliquaryData.IronMid);
        Color brassLo = Mul(tint, new Color(152, 102, 34));
        Color brassHi = Mul(tint, ReliquaryData.SiteAccent(0));
        Color core = Mul(tint, new Color(255, 244, 198));

        // Top iron yoke
        Box(sb, c, 0, -12, 18, 6, scale, ink);
        Box(sb, c, 0, -12, 14, 2, scale, iron);
        // Bell crown & flared silhouette
        Box(sb, c, 0, -5, 16, 12, scale, ink);
        Box(sb, c, 0, 4, 24, 10, scale, ink);
        Box(sb, c, 0, -5, 12, 8, scale, brassLo);
        Box(sb, c, -2, -6, 6, 6, scale, brassHi);
        Box(sb, c, 0, 4, 20, 6, scale, brassLo);
        Box(sb, c, -3, 3, 10, 4, scale, brassHi);
        Box(sb, c, -4, 2, 4, 2, scale, core);
        // Clapper
        Box(sb, c, 0, 11, 8, 6, scale, ink);
        Box(sb, c, 0, 11, 4, 2, scale, core);
    }

    public static void DrawSacredCenser(SpriteBatch sb, Vector2 c, Color tint, float scale)
    {
        Color ink = Mul(tint, ReliquaryData.InkDark);
        Color goldLo = Mul(tint, new Color(148, 94, 30));
        Color goldHi = Mul(tint, new Color(242, 196, 86));
        Color flame = Mul(tint, ReliquaryData.SiteAccent(1));
        Color core = Mul(tint, new Color(255, 248, 212));

        // Chain & ring
        Box(sb, c, 0, -12, 6, 10, scale, ink);
        Box(sb, c, 0, -12, 2, 6, scale, goldHi);
        // Ornate hexagonal thurible body
        Box(sb, c, 0, 1, 20, 18, scale, ink);
        Box(sb, c, 0, 1, 24, 10, scale, ink);
        Box(sb, c, 0, 1, 16, 14, scale, goldLo);
        Box(sb, c, 0, -4, 14, 4, scale, goldHi);
        Box(sb, c, 0, 6, 14, 4, scale, goldHi);
        // Glowing sacred fire window
        Box(sb, c, 0, 1, 10, 6, scale, flame);
        Box(sb, c, 0, 1, 4, 4, scale, core);
        // Bottom finial
        Box(sb, c, 0, 12, 6, 6, scale, ink);
        Box(sb, c, 0, 12, 2, 2, scale, goldHi);
    }

    public static void DrawDynamoCoil(SpriteBatch sb, Vector2 c, Color tint, float scale)
    {
        Color ink = Mul(tint, ReliquaryData.InkDark);
        Color iron = Mul(tint, ReliquaryData.IronMid);
        Color copper = Mul(tint, ReliquaryData.SiteSecondary(2));
        Color cyan = Mul(tint, ReliquaryData.SiteAccent(2));
        Color core = Mul(tint, new Color(230, 254, 255));

        // Outer industrial spool flanges
        Box(sb, c, 0, -10, 24, 8, scale, ink);
        Box(sb, c, 0, 10, 24, 8, scale, ink);
        Box(sb, c, 0, -10, 20, 4, scale, iron);
        Box(sb, c, 0, 10, 20, 4, scale, iron);
        // Copper winding core
        Box(sb, c, 0, 0, 18, 16, scale, ink);
        Box(sb, c, 0, -4, 14, 4, scale, copper);
        Box(sb, c, 0, 4, 14, 4, scale, copper);
        // Hot voltaic plasma band
        Box(sb, c, 0, 0, 16, 6, scale, cyan);
        Box(sb, c, 0, 0, 8, 2, scale, core);
    }

    public static void DrawBioGland(SpriteBatch sb, Vector2 c, Color tint, float scale)
    {
        Color ink = Mul(tint, ReliquaryData.InkDark);
        Color chitin = Mul(tint, ReliquaryData.SiteSecondary(3));
        Color bone = Mul(tint, new Color(224, 206, 166));
        Color acid = Mul(tint, ReliquaryData.SiteAccent(3));
        Color core = Mul(tint, new Color(242, 255, 204));

        // Organic pod silhouette
        Box(sb, c, 0, 1, 20, 22, scale, ink);
        Box(sb, c, 0, 2, 24, 14, scale, ink);
        Box(sb, c, 0, 1, 16, 18, scale, chitin);
        // Bone carapace ribs
        Box(sb, c, -6, -4, 4, 12, scale, bone);
        Box(sb, c, 6, -4, 4, 12, scale, bone);
        // Pulsing bio-acid core
        Box(sb, c, 0, 2, 10, 10, scale, acid);
        Box(sb, c, -1, 1, 4, 4, scale, core);
        // Dorsal node
        Box(sb, c, 0, -11, 8, 6, scale, ink);
        Box(sb, c, 0, -11, 4, 2, scale, acid);
    }

    public static void DrawPhaseKey(SpriteBatch sb, Vector2 c, Color tint, float scale)
    {
        Color ink = Mul(tint, ReliquaryData.InkDark);
        Color obsidian = Mul(tint, new Color(24, 44, 40));
        Color gold = Mul(tint, new Color(228, 192, 86));
        Color gauss = Mul(tint, ReliquaryData.SiteAccent(4));
        Color core = Mul(tint, new Color(224, 255, 236));

        // Outer obsidian tesseract frame
        Box(sb, c, 0, 0, 22, 22, scale, ink);
        Box(sb, c, 0, 0, 18, 18, scale, obsidian);
        // Golden geometric corner anchors
        Box(sb, c, -7, -7, 4, 4, scale, gold);
        Box(sb, c, 7, -7, 4, 4, scale, gold);
        Box(sb, c, -7, 7, 4, 4, scale, gold);
        Box(sb, c, 7, 7, 4, 4, scale, gold);
        // Inner folding-space rift cross
        Box(sb, c, 0, 0, 12, 4, scale, gauss);
        Box(sb, c, 0, 0, 4, 12, scale, gauss);
        Box(sb, c, 0, 0, 4, 4, scale, core);
    }
}
