using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Granted for 5 seconds when a player successfully lands a Brass Counter-Clash / Deflection
/// or triggers the BrassAnvilHeart shockwave retaliation.
/// </summary>
public sealed class BrassTemperedBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = false;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetDamage(DamageClass.Generic) += 0.16f;
        player.GetAttackSpeed(DamageClass.Generic) += 0.14f;
        player.moveSpeed += 0.15f;
        player.GetArmorPenetration(DamageClass.Generic) += 12f;

        if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 12 : 6))
        {
            var d = Dust.NewDustPerfect(player.Center + Main.rand.NextVector2Circular(14f, 20f),
                DustID.GoldFlame, new Vector2(0f, -1.6f), 40, default, 0.95f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
    }
}

/// <summary>
/// Victory-gated endgame functional accessory awarded exclusively upon defeating the Crucible of Brass
/// (Channel 14 / Win bit 8). No crafting bypass; meaningful active combat synergy across all classes.
/// </summary>
public sealed class BrassAnvilHeart : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/RageCog";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 18);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.statDefense += 10;
        player.GetDamage(DamageClass.Generic) += 0.12f;
        player.GetCritChance(DamageClass.Generic) += 8f;
        player.buffImmune[BuffID.Bleeding] = true;
        player.buffImmune[BuffID.OnFire] = true;
        player.buffImmune[BuffID.OnFire3] = true;
        var bp = player.GetModPlayer<BrassPlayer>();
        bp.HasAnvilHeart = true;
        bp.AnvilHeartItem = Item;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return;
        var bp = Main.LocalPlayer.GetModPlayer<BrassPlayer>();
        if (bp.HasAnvilHeart)
        {
            tooltips.Add(new TooltipLine(Mod, "BrassHeatLine",
                Words.Text("Ascension.Brass.RelicHeat", (int)MathF.Round(bp.CrucibleHeat)))
            {
                OverrideColor = bp.CrucibleHeat >= 100f ? BrassPalette.ParryGold : BrassPalette.BrassLight
            });
        }
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        DrawRelicIcon(spriteBatch, center, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        DrawRelicIcon(spriteBatch, Item.Center - Main.screenPosition, scale);
        return false;
    }

    private static void DrawRelicIcon(SpriteBatch sb, Vector2 center, float scale)
    {
        float g = MathF.Max(2f, MathF.Round(2f * scale));
        float pulse = 0.55f + 0.45f * MathF.Sin((float)(Main.GameUpdateCount % 3600) * 0.08f);

        // Outer obsidian octagonal silhouette
        BrassDraw.RectScreen(sb, center.X - g * 6f, center.Y - g * 4f, g * 12f, g * 8f, BrassPalette.Ink, g);
        BrassDraw.RectScreen(sb, center.X - g * 4f, center.Y - g * 6f, g * 8f, g * 12f, BrassPalette.Ink, g);

        // 4 brass gear crown teeth
        BrassDraw.RectScreen(sb, center.X - g * 1f, center.Y - g * 7f, g * 2f, g * 2f, BrassPalette.BrassLight, g);
        BrassDraw.RectScreen(sb, center.X - g * 1f, center.Y + g * 5f, g * 2f, g * 2f, BrassPalette.BrassDark, g);
        BrassDraw.RectScreen(sb, center.X - g * 7f, center.Y - g * 1f, g * 2f, g * 2f, BrassPalette.BrassMid, g);
        BrassDraw.RectScreen(sb, center.X + g * 5f, center.Y - g * 1f, g * 2f, g * 2f, BrassPalette.BrassMid, g);

        // Burnished brass ring body (3-value cluster)
        BrassDraw.RectScreen(sb, center.X - g * 5f, center.Y - g * 3f, g * 10f, g * 6f, BrassPalette.BrassDark, g);
        BrassDraw.RectScreen(sb, center.X - g * 3f, center.Y - g * 5f, g * 6f, g * 10f, BrassPalette.BrassMid, g);
        BrassDraw.RectScreen(sb, center.X - g * 3f, center.Y - g * 5f, g * 6f, g * 2f, BrassPalette.BrassLight, g);

        // Murdered-sun crimson crucible cavity & pulsing white-gold anvil core
        BrassDraw.RectScreen(sb, center.X - g * 3f, center.Y - g * 3f, g * 6f, g * 6f, BrassPalette.BloodDeep, g);
        BrassDraw.RectScreen(sb, center.X - g * 2f, center.Y - g * 2f, g * 4f, g * 4f, BrassPalette.BloodBright, g);
        BrassDraw.RectScreen(sb, center.X - g * 1f, center.Y - g * 2f, g * 2f, g * 4f,
            Color.Lerp(BrassPalette.SlagOrange, BrassPalette.ParryCore, pulse), g);
    }
}

/// <summary>
/// Tracks manual Iron Clash Focus (Action 1) and the victory-reward BrassAnvilHeart combat loop.
/// </summary>
public sealed class BrassPlayer : ModPlayer
{
    public const int ClashFocusDuration = 22;
    public const int ClashSuccessCooldown = 36;
    public const int ClashWhiffCooldown = 92;
    public const int ClashSuccessIframes = 24;

    public bool HasAnvilHeart;
    internal Item AnvilHeartItem;
    public float CrucibleHeat;
    public int AnvilCleaveCooldown;
    public int RetaliationCooldown;
    private int _combatIdleTicks;

    // Action 1: Optional manual Iron Clash Focus (works with or without Power Armor)
    public int ClashFocusTicks;
    public int ClashFocusCooldown;
    private int _lastParryCount;

    public bool IsClashFocusActive => ClashFocusTicks > 0;
    // An active melee swing can meet the blade. Ranged, magic and summon users
    // have the same explicit focus/parry window, without a passive shield from firing.
    internal bool IsMeleeSwing => Player.itemAnimation > 0 && Player.HeldItem.damage > 0 &&
        Player.HeldItem.DamageType.CountsAsClass(DamageClass.Melee);
    internal bool CanClash => IsAnyParryActive || IsMeleeSwing;

    public bool IsAnyParryActive => ClashFocusTicks > 0 || Player.GetModPlayer<CounterplayPlayer>().IsParryActive;

    public override void ResetEffects()
    {
        HasAnvilHeart = false;
        AnvilHeartItem = null;
    }

    public override void OnEnterWorld() => ResetRuntime();
    public override void OnRespawn() => ResetRuntime();
    public override void UpdateDead()
    {
        ClashFocusTicks = 0;
        CrucibleHeat = 0f;
    }

    private void ResetRuntime()
    {
        ClashFocusTicks = 0;
        ClashFocusCooldown = 0;
        CrucibleHeat = 0f;
        AnvilCleaveCooldown = 0;
        RetaliationCooldown = 0;
        _combatIdleTicks = 0;
        _lastParryCount = 0;
    }

    internal bool TryActivateClashFocusServer()
    {
        if (Player.dead || Player.ghost || ClashFocusTicks > 0 || ClashFocusCooldown > 0)
            return false;

        ClashFocusTicks = ClashFocusDuration;
        ClashFocusCooldown = ClashWhiffCooldown;
        return true;
    }

    internal void ApplyClashFocusSuccess()
    {
        ClashFocusTicks = 0;
        ClashFocusCooldown = Math.Min(ClashFocusCooldown, ClashSuccessCooldown);
        Player.immune = true;
        Player.SetImmuneTimeForAllTypes(ClashSuccessIframes);
        Player.AddBuff(ModContent.BuffType<BrassTemperedBuff>(), 300);

        if (HasAnvilHeart)
            TriggerAnvilRetaliation(Player.Center);
    }

    public override void PostUpdate()
    {
        if (ClashFocusTicks > 0)
            ClashFocusTicks--;
        if (ClashFocusCooldown > 0)
            ClashFocusCooldown--;
        if (AnvilCleaveCooldown > 0)
            AnvilCleaveCooldown--;
        if (RetaliationCooldown > 0)
            RetaliationCooldown--;

        if (!HasAnvilHeart)
        {
            CrucibleHeat = 0f;
            return;
        }

        // Synergy with existing Power Armor Precision Parry (X key)
        var cp = Player.GetModPlayer<CounterplayPlayer>();
        if (cp.TotalParriesSucceeded > _lastParryCount)
        {
            _lastParryCount = cp.TotalParriesSucceeded;
            CrucibleHeat = Math.Min(100f, CrucibleHeat + 45f);
            Player.AddBuff(ModContent.BuffType<BrassTemperedBuff>(), 240);
            if (Player.whoAmI == Main.myPlayer)
                TriggerAnvilRetaliation(Player.Center);
        }
        else if (cp.TotalParriesSucceeded < _lastParryCount)
        {
            _lastParryCount = cp.TotalParriesSucceeded;
        }

        if (++_combatIdleTicks > 240 && CrucibleHeat > 0f)
            CrucibleHeat = MathF.Max(0f, CrucibleHeat - 0.35f);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        // Manual Iron Clash Focus (Action 1) intercepts Brass boss / deflectable strikes cleanly
        if (ClashFocusTicks <= 0)
            return false;

        bool brassSource = false;
        if ((uint)info.DamageSource.SourceNPCIndex < Main.maxNPCs)
        {
            NPC srcNpc = Main.npc[info.DamageSource.SourceNPCIndex];
            if (srcNpc.active && srcNpc.type == ModContent.NPCType<BrassAvatar>())
                brassSource = true;
        }
        if (info.DamageSource.SourceProjectileType == ModContent.ProjectileType<BrassDeflectableProj>())
            brassSource = true;

        if (!brassSource)
            return false;

        ApplyClashFocusSuccess();
        if (!Main.dedServ)
        {
            BattleEffects.Play("Shield", Player.Center, 0.82f, 0.14f, 2);
            BattleEffects.Play("Hammer", Player.Center, 0.65f, 0.20f, 2);
            BattleEffects.Burst(Player.Center, BrassPalette.ParryGold, 16, 6.2f);
            BattleEffects.Kick(Player.Center, 4.5f, 800f);
        }
        return true;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!HasAnvilHeart || Player.whoAmI != Main.myPlayer)
            return;
        CrucibleHeat = Math.Min(100f, CrucibleHeat + 22f);
        _combatIdleTicks = 0;
        TriggerAnvilRetaliation(Player.Center);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        HandleAnvilHit(target, damageDone, item.DamageType);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj.type == ModContent.ProjectileType<BrassAnvilCleaveProj>())
            return;
        HandleAnvilHit(target, damageDone, proj.DamageType);
    }

    private void HandleAnvilHit(NPC target, int damageDone, DamageClass dmgClass)
    {
        if (!HasAnvilHeart || Player.whoAmI != Main.myPlayer || target.friendly || target.lifeMax <= 5)
            return;

        _combatIdleTicks = 0;
        CrucibleHeat = Math.Min(100f, CrucibleHeat + Math.Clamp(6f + damageDone * 0.045f, 6f, 18f));

        if (CrucibleHeat >= 100f && AnvilCleaveCooldown == 0)
        {
            CrucibleHeat = 0f;
            AnvilCleaveCooldown = 210; // 3.5s internal cooldown
            int cleaveDamage = (int)Player.GetTotalDamage(dmgClass).ApplyTo(135f);
            Projectile.NewProjectile(
                AnvilHeartItem != null ? Player.GetSource_Accessory(AnvilHeartItem) : Player.GetSource_FromThis(),
                target.Center,
                (target.Center - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction),
                ModContent.ProjectileType<BrassAnvilCleaveProj>(),
                Math.Max(60, cleaveDamage),
                6f,
                Player.whoAmI,
                0f // 0 = Sundering Cross-Cleave
            );
            BattleEffects.Play("Cleave", target.Center, 0.58f, -0.06f, 2);
            BattleEffects.Play("Hammer", target.Center, 0.44f, 0.24f, 2);
        }
    }

    private void TriggerAnvilRetaliation(Vector2 origin)
    {
        if (RetaliationCooldown > 0 || Player.whoAmI != Main.myPlayer)
            return;

        RetaliationCooldown = 90; // 1.5s internal cooldown
        int ringDamage = (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(115f);
        Projectile.NewProjectile(
            AnvilHeartItem != null ? Player.GetSource_Accessory(AnvilHeartItem) : Player.GetSource_FromThis(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<BrassAnvilCleaveProj>(),
            Math.Max(55, ringDamage),
            7f,
            Player.whoAmI,
            1f // 1 = Crucible Shockwave Retaliation Ring
        );
        Player.AddBuff(ModContent.BuffType<BrassTemperedBuff>(), 240);
        if (!Main.dedServ)
            BattleEffects.Play("Shield", origin, 0.54f, -0.10f, 2);
    }
}

/// <summary>
/// Renders a crisp 2x2 golden-brass guard bracket around the player during Action 1 Iron Clash Focus.
/// Uses the engine's active player draw batch (no SpriteBatch.Begin/End).
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BrassFocusLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.FrontAccFront);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (drawInfo.shadow != 0f || p.dead || p.ghost) return false;
        return p.GetModPlayer<BrassPlayer>().ClashFocusTicks > 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var bp = p.GetModPlayer<BrassPlayer>();
        float ratio = MathHelper.Clamp(bp.ClashFocusTicks / (float)BrassPlayer.ClashFocusDuration, 0f, 1f);
        Vector2 c = p.Center;
        float r = 24f + (1f - ratio) * 8f;
        var sb = Main.spriteBatch;

        BrassDraw.RingWorld(sb, c, r, 4f, BrassPalette.Ink * (0.85f * ratio), 16);
        BrassDraw.RingWorld(sb, c, r, 2f, BrassPalette.ParryGold * ratio, 16);
        BrassDraw.DrawParryGlint(sb, c + new Vector2(p.direction * 18f, -4f), 14f, ratio, (1f - ratio) * 1.4f);
    }
}
