using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

internal static class PortentsItemArt
{
    internal static Vector2 InvCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale) =>
        position + (frame.Size() * 0.5f - origin) * scale;

    private static void Box(SpriteBatch sb, Vector2 c, float w, float h, float rot, Color col)
    {
        if (col.A == 0 || w <= 0f || h <= 0f) return;
        sb.Draw(TextureAssets.MagicPixel.Value, c, new Rectangle(0, 0, 1, 1), col, rot,
            new Vector2(0.5f, 0.5f), new Vector2(MathF.Max(1f, w), MathF.Max(1f, h)), SpriteEffects.None, 0f);
    }

    private static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255), (byte)(a.G * b.G / 255), (byte)(a.B * b.B / 255), (byte)(a.A * b.A / 255));

    /// <summary>
    /// Draws a distinctive 2x2-grid gothic emblem icon for each Portent relic accessory.
    /// Zero SpriteBatch Begin/End, zero runtime textures.
    /// </summary>
    internal static void DrawRelicIcon(SpriteBatch sb, PortentsKind kind, Vector2 center, Color tint, float rot, float scale)
    {
        if (Main.dedServ) return;
        float s = MathF.Max(0.5f, scale);
        PortentsTheme pal = PortentsPalette.For(kind);
        Color ink = Mul(tint, pal.Ink);
        Color sh = Mul(tint, pal.Shadow);
        Color mid = Mul(tint, pal.Mid);
        Color hi = Mul(tint, pal.Accent);

        // Outer octagonal 2px silhouette frame
        Box(sb, center, 22f * s, 18f * s, rot, ink);
        Box(sb, center, 18f * s, 22f * s, rot, ink);
        Box(sb, center, 18f * s, 14f * s, rot, sh);
        Box(sb, center, 14f * s, 18f * s, rot, sh);

        switch (kind)
        {
            case PortentsKind.BloodMoon:
                // Sanguine Astrolabe: brass cross-rings + crimson crescent & core
                Box(sb, center, 20f * s, 4f * s, rot, ink);
                Box(sb, center, 4f * s, 20f * s, rot, ink);
                Box(sb, center, 16f * s, 2f * s, rot, mid);
                Box(sb, center, 2f * s, 16f * s, rot, mid);
                Box(sb, center + new Vector2(-2f, 0f).RotatedBy(rot) * s, 10f * s, 10f * s, rot + MathHelper.PiOver4, hi);
                Box(sb, center + new Vector2(2f, -1f).RotatedBy(rot) * s, 6f * s, 6f * s, rot + MathHelper.PiOver4, sh);
                Box(sb, center, 4f * s, 4f * s, rot, Mul(tint, Color.White));
                break;

            case PortentsKind.DungeonRuin:
                // Phase-Fold Compass: twin nested diamonds + cardinal emerald ticks
                Box(sb, center, 16f * s, 16f * s, rot + MathHelper.PiOver4, ink);
                Box(sb, center, 12f * s, 12f * s, rot + MathHelper.PiOver4, mid);
                Box(sb, center, 8f * s, 8f * s, rot, sh);
                Box(sb, center, 4f * s, 4f * s, rot + MathHelper.PiOver4, hi);
                for (int i = 0; i < 4; i++)
                {
                    float a = rot + i * MathHelper.PiOver2;
                    Vector2 tip = center + a.ToRotationVector2() * (11f * s);
                    Box(sb, tip, 4f * s, 4f * s, a, hi);
                }
                break;

            case PortentsKind.JungleHive:
                // Chitin Spore Rebreather: bone-plate respirator + twin acid filter cells
                Box(sb, center + new Vector2(0f, -2f).RotatedBy(rot) * s, 16f * s, 10f * s, rot, mid);
                Box(sb, center + new Vector2(0f, 5f).RotatedBy(rot) * s, 12f * s, 8f * s, rot, sh);
                Vector2 leftCell = center + new Vector2(-5f, 1f).RotatedBy(rot) * s;
                Vector2 rightCell = center + new Vector2(5f, 1f).RotatedBy(rot) * s;
                Box(sb, leftCell, 6f * s, 6f * s, rot, ink);
                Box(sb, leftCell, 4f * s, 4f * s, rot, hi);
                Box(sb, rightCell, 6f * s, 6f * s, rot, ink);
                Box(sb, rightCell, 4f * s, 4f * s, rot, hi);
                Box(sb, center + new Vector2(0f, -4f).RotatedBy(rot) * s, 6f * s, 2f * s, rot, ink);
                break;

            default:
                // Escalation War Pennant: vertical imperial banner + twin chevrons + gold crest
                Box(sb, center + new Vector2(0f, -8f).RotatedBy(rot) * s, 20f * s, 4f * s, rot, ink);
                Box(sb, center + new Vector2(0f, -8f).RotatedBy(rot) * s, 16f * s, 2f * s, rot, hi);
                Box(sb, center + new Vector2(0f, 1f).RotatedBy(rot) * s, 12f * s, 16f * s, rot, mid);
                Box(sb, center + new Vector2(0f, 2f).RotatedBy(rot) * s, 8f * s, 12f * s, rot, sh);
                Box(sb, center + new Vector2(0f, -2f).RotatedBy(rot) * s, 6f * s, 6f * s, rot + MathHelper.PiOver4, hi);
                Box(sb, center + new Vector2(0f, 5f).RotatedBy(rot) * s, 6f * s, 2f * s, rot, hi);
                break;
        }
    }
}

public abstract class PortentsRelicAccessory : ModItem
{
    protected abstract PortentsKind RelicKind { get; }
    protected abstract int CraftMaterialType { get; }

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 2, silver: 50);
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = PortentsItemArt.InvCenter(position, frame, origin, scale);
        PortentsItemArt.DrawRelicIcon(spriteBatch, RelicKind, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        PortentsItemArt.DrawRelicIcon(spriteBatch, RelicKind, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }

    public override void AddRecipes()
    {
        int bit = PortentsRules.WinBit(RelicKind);
        var cond = new Condition(
            Language.GetText(Words.Root + "Ascension.Portents.CraftCond" + (int)RelicKind),
            () => Conquest.Won(bit));

        CreateRecipe()
            .AddIngredient(CraftMaterialType, 4)
            .AddIngredient<CeramiteBar>(4)
            .AddTile<ImperialForge>()
            .AddCondition(cond)
            .Register();
    }
}

/// <summary>Win bit 12 reward: Blood Moon Contamination accessory.</summary>
public sealed class PortentsBloodCharm : PortentsRelicAccessory
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/BloodEmber";
    protected override PortentsKind RelicKind => PortentsKind.BloodMoon;
    protected override int CraftMaterialType => ModContent.ItemType<BloodEmber>();

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.buffImmune[BuffID.Bleeding] = true;
        var mp = player.GetModPlayer<PortentsPlayer>();
        mp.HasBloodCharm = true;
        if (!Main.dayTime)
        {
            player.GetDamage(DamageClass.Generic) += Main.bloodMoon ? 0.08f : 0.05f;
            player.GetCritChance(DamageClass.Generic) += Main.bloodMoon ? 10 : 5;
        }
    }
}

/// <summary>Win bit 13 reward: Dungeon Spatial Ruins accessory.</summary>
public sealed class PortentsRuinCompass : PortentsRelicAccessory
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/DynastySigil";
    protected override PortentsKind RelicKind => PortentsKind.DungeonRuin;
    protected override int CraftMaterialType => ModContent.ItemType<DynastySigil>();

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.buffImmune[BuffID.BrokenArmor] = true;
        player.moveSpeed += 0.08f;
        player.GetArmorPenetration(DamageClass.Generic) += 10f;
        player.GetModPlayer<PortentsPlayer>().HasRuinCompass = true;

        if (player.ZoneDungeon || player.ZoneDirtLayerHeight || player.ZoneRockLayerHeight)
        {
            player.runAcceleration *= 1.14f;
            player.jumpSpeedBoost += 0.7f;
            if (!Main.dedServ && !hideVisual)
                Lighting.AddLight(player.Center, new Vector3(0.18f, 0.56f, 0.44f));
        }
    }
}

/// <summary>Win bit 14 reward: Jungle Hive Infection accessory.</summary>
public sealed class PortentsHiveFilter : PortentsRelicAccessory
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/HiveSynapse";
    protected override PortentsKind RelicKind => PortentsKind.JungleHive;
    protected override int CraftMaterialType => ModContent.ItemType<HiveSynapse>();

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.buffImmune[BuffID.Poisoned] = true;
        player.buffImmune[BuffID.Venom] = true;
        player.lifeRegen += player.ZoneJungle ? 4 : 2;
        if (player.statLife * 2 >= player.statLifeMax2)
        {
            player.GetAttackSpeed(DamageClass.Generic) += 0.08f;
            if (player.ZoneJungle)
                player.GetDamage(DamageClass.Generic) += 0.06f;
        }
        player.GetModPlayer<PortentsPlayer>().HasHiveFilter = true;
    }
}

/// <summary>Win bit 15 reward: Vanilla Boss Victory Escalating War accessory.</summary>
public sealed class PortentsWarBanner : PortentsRelicAccessory
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/RiftSeal";
    protected override PortentsKind RelicKind => PortentsKind.BossEscalation;
    protected override int CraftMaterialType => ModContent.ItemType<RiftSeal>();

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 3, silver: 50);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        int portentsCleared = 0;
        for (int i = 0; i < PortentsRules.Count; i++)
            if (Conquest.Won(PortentsRules.FirstWinBit + i)) portentsCleared++;

        player.GetDamage(DamageClass.Generic) += 0.05f + 0.01f * portentsCleared;
        player.statDefense += 4;
        player.moveSpeed += 0.08f;
        player.GetModPlayer<PortentsPlayer>().HasWarBanner = true;
    }
}

// =============================================================================
// World-Linked Passive Ward Buffs & Active Tactical Counterplay Buff
// =============================================================================

public sealed class PortentsBloodWardBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense += 4;
        player.GetDamage(DamageClass.Generic) += 0.05f;
    }
}

public sealed class PortentsRuinWardBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetArmorPenetration(DamageClass.Generic) += 6f;
        if (!Main.dedServ)
            Lighting.AddLight(player.Center, new Vector3(0.14f, 0.42f, 0.34f));
    }
}

public sealed class PortentsHiveWardBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.lifeRegen += 2;
        player.moveSpeed += 0.05f;
    }
}

public sealed class PortentsWarWardBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense += 4;
        player.GetDamage(DamageClass.Generic) += 0.05f;
    }
}

/// <summary>
/// Tactical combat buff granted when standing inside a shattered Dungeon Phase Pylon
/// Stabilizer ring or a War Shield Beacon Counter-Battery zone.
/// </summary>
public sealed class PortentsSurgeBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetDamage(DamageClass.Generic) += 0.20f;
        player.moveSpeed += 0.15f;
        player.GetModPlayer<PortentsPlayer>().SpatialShielded = true;
    }
}

public sealed class PortentsPlayer : ModPlayer
{
    public bool HasBloodCharm;
    public bool HasRuinCompass;
    public bool HasHiveFilter;
    public bool HasWarBanner;
    public bool SpatialShielded;

    private int _siphonCooldown;
    private int _warFuryTicks;

    public override void ResetEffects()
    {
        HasBloodCharm = false;
        HasRuinCompass = false;
        HasHiveFilter = false;
        HasWarBanner = false;
        SpatialShielded = false;
    }

    public override void PostUpdateEquips()
    {
        if (_warFuryTicks > 0)
        {
            _warFuryTicks--;
            Player.GetDamage(DamageClass.Generic) += 0.08f;
        }
        if (_siphonCooldown > 0)
            _siphonCooldown--;
    }

    public override void PostUpdate()
    {
        if (Player.dead || Player.ghost) return;

        // Refresh passive world-linked Portent Ward buffs every 30 ticks when Win bits 12..15 are earned.
        if ((Main.GameUpdateCount + (uint)Player.whoAmI) % 30 != 0) return;

        if (Conquest.Won(12) && Main.bloodMoon && !Main.dayTime && Player.ZoneOverworldHeight)
            Player.AddBuff(ModContent.BuffType<PortentsBloodWardBuff>(), 60);

        if (Conquest.Won(13) && Player.ZoneDungeon)
            Player.AddBuff(ModContent.BuffType<PortentsRuinWardBuff>(), 60);

        if (Conquest.Won(14) && Player.ZoneJungle)
            Player.AddBuff(ModContent.BuffType<PortentsHiveWardBuff>(), 60);

        if (Conquest.Won(15))
        {
            var sys = ModContent.GetInstance<PortentsSystem>();
            bool warActive = sys != null && sys.IsBattle;
            if (warActive || PortentsRules.OtherVanillaEventOrBoss())
                Player.AddBuff(ModContent.BuffType<PortentsWarWardBuff>(), 60);
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) =>
        HandleAccessoryKillEffects(target);

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone) =>
        HandleAccessoryKillEffects(target);

    private void HandleAccessoryKillEffects(NPC target)
    {
        if (target == null || target.friendly || target.life > 0 || target.SpawnedFromStatue)
            return;

        if (HasBloodCharm && Main.bloodMoon && !Main.dayTime && _siphonCooldown <= 0
            && Player.statLife < Player.statLifeMax2)
        {
            _siphonCooldown = 90;
            int heal = Math.Min(4, Player.statLifeMax2 - Player.statLife);
            if (heal > 0 && Player.whoAmI == Main.myPlayer)
                Player.Heal(heal);
        }

        if (HasWarBanner)
        {
            var sys = ModContent.GetInstance<PortentsSystem>();
            if ((sys != null && sys.IsBattle) || PortentsRules.OtherVanillaEventOrBoss())
                _warFuryTicks = 240;
        }
    }
}
