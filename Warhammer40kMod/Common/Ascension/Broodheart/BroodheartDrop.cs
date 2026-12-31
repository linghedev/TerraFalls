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

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Chamber bio-infection debuff applied by Hive Infection saturation, acid pools, and Matriarch lashes.
/// Suppressed immediately by Action 1 Cauterize or immunity from the BroodheartGland drop.
/// </summary>
public sealed class BroodheartInfectionDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = false;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<BroodheartPlayer>().BioInfected = true;
    }
}

/// <summary>
/// Attractive new functional drop from defeating the Broodheart Matriarch inside Site(3) Hive.
/// - Grants immunity to Poison, Venom, and Hive Bio-Infection.
/// - Scales combat stats cleanly with Broodheart repeat-clear Mastery (Tiers 0..3).
/// - Charges up to 6 Synaptic Biomass nodes on hits, unleashing homing venomous bio-spines + bio-siphon heal.
/// - Empowers Thermal Cauterize (Action 1) inside Site(3) with shorter cooldown and deeper incubation rollback.
/// </summary>
public sealed class BroodheartGland : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/HiveSynapse";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 30;
        Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.Yellow;
        Item.value = Item.sellPrice(gold: 9, silver: 50);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        var bp = player.GetModPlayer<BroodheartPlayer>();
        bp.HasGland = true;
        bp.ShowGlandOrbit = !hideVisual;

        int mastery = BroodheartSystem.MasteryTier;
        player.GetDamage(DamageClass.Generic) += 0.10f + mastery * 0.01f;
        player.GetCritChance(DamageClass.Generic) += 8f;
        player.statDefense += 4 + mastery;
        player.lifeRegen += 2;
        player.buffImmune[BuffID.Poisoned] = true;
        player.buffImmune[BuffID.Venom] = true;
        player.buffImmune[ModContent.BuffType<BroodheartInfectionDebuff>()] = true;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ) return;
        int tier = BroodheartSystem.MasteryTier;
        int dmgPct = 10 + tier;
        int defBonus = 4 + tier;
        tooltips.Add(new TooltipLine(Mod, "BroodheartMastery",
            Words.Text("Ascension.Broodheart.GlandMastery", tier, dmgPct, defBonus))
        {
            OverrideColor = tier > 0 ? BroodheartArt.AcidHot : BroodheartArt.BoneBright
        });
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        BroodheartArt.DrawGlandIcon(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        BroodheartArt.DrawGlandIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }
}

/// <summary>
/// Per-player state for BroodheartGland biomass stacks, Symbiote Nova proc, and Bio-Infection debuff.
/// </summary>
public sealed class BroodheartPlayer : ModPlayer
{
    public const int MaxBiomass = 6;
    private const int NovaCooldownTicks = 150; // 2.5s cap so bio-siphon is tactical, never exploitable

    internal bool HasGland;
    internal bool ShowGlandOrbit;
    internal bool BioInfected;
    internal int Biomass;
    internal int NovaCooldown;
    private int _chargeThrottle;
    private int _biomassDecay;

    public override void ResetEffects()
    {
        HasGland = false;
        ShowGlandOrbit = false;
        BioInfected = false;
    }

    public override void UpdateDead()
    {
        Biomass = 0;
        NovaCooldown = 0;
        _chargeThrottle = 0;
        _biomassDecay = 0;
    }

    public override void UpdateBadLifeRegen()
    {
        if (!BioInfected) return;
        if (Player.lifeRegen > 0) Player.lifeRegen = 0;
        Player.lifeRegenTime = 0;
        Player.lifeRegen -= 12; // 6 HP/s clean readable pressure
    }

    public override void PostUpdateEquips()
    {
        if (BioInfected) Player.statDefense -= Math.Clamp((int)Player.statDefense, 0, 6);
    }

    public override void PostUpdate()
    {
        if (NovaCooldown > 0) NovaCooldown--;
        if (_chargeThrottle > 0) _chargeThrottle--;

        if (!HasGland)
        {
            Biomass = 0;
            _biomassDecay = 0;
        }
        else if (Biomass > 0 && ++_biomassDecay >= 360)
        {
            Biomass--;
            _biomassDecay = 0;
        }

        if (!Main.dedServ && BioInfected && Main.GameUpdateCount % (BattleEffects.Reduced ? 16 : 9) == 0)
        {
            BattleEffects.Sparks(Player.Center + Main.rand.NextVector2Circular(12f, 18f),
                DustID.CursedTorch, 1, 1.1f, 0.85f, -Vector2.UnitY * 0.8f);
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        => ChargeBiomass(target, damageDone);

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj.type == ModContent.ProjectileType<BroodheartSymbioteBolt>()) return;
        ChargeBiomass(target, damageDone);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (HasGland && Biomass >= 3 && NovaCooldown <= 0 && Player.whoAmI == Main.myPlayer)
            TriggerSymbioteNova(null);
    }

    private void ChargeBiomass(NPC target, int damageDone)
    {
        if (!HasGland || Player.whoAmI != Main.myPlayer || damageDone <= 0 || target.friendly || target.immortal) return;
        if (_chargeThrottle > 0) return;
        _chargeThrottle = 12;
        _biomassDecay = 0;
        Biomass = Math.Min(MaxBiomass, Biomass + 1);

        if (Biomass >= MaxBiomass && NovaCooldown <= 0)
            TriggerSymbioteNova(target);
    }

    private void TriggerSymbioteNova(NPC focus)
    {
        int stacks = Biomass;
        Biomass = 0;
        NovaCooldown = NovaCooldownTicks;

        int mastery = BroodheartSystem.MasteryTier;
        int boltDamage = (int)((64 + stacks * 8 + mastery * 8) * Player.GetDamage(DamageClass.Generic).Additive);
        Vector2 baseDir = focus != null
            ? (focus.Center - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction)
            : Vector2.UnitX * Player.direction;

        int bolts = 3;
        var src = Player.GetSource_Misc("wh40k_broodheart_gland");
        for (int i = 0; i < bolts; i++)
        {
            float spread = (i - 1) * 0.42f;
            Vector2 vel = baseDir.RotatedBy(spread) * 11.5f;
            Projectile.NewProjectile(src, Player.Center, vel,
                ModContent.ProjectileType<BroodheartSymbioteBolt>(), boltDamage, 3.5f, Player.whoAmI);
        }

        // Modest bio-siphon heal (capped by 2.5s cooldown)
        int heal = 4 + Math.Min(3, stacks / 2);
        if (Player.statLife < Player.statLifeMax2)
        {
            Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + heal);
            Player.HealEffect(heal);
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Spit", Player.Center, 0.52f, 0.14f, 2);
            BattleEffects.Burst(Player.Center, BroodheartArt.AcidHot, 10, 4.4f);
        }
    }
}

/// <summary>
/// Subtle orbiting 2x2 biomass pips around a player wearing BroodheartGland (zero SpriteBatch Begin/End).
/// </summary>
public sealed class BroodheartGlandLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p == null || !p.active || p.dead || p.ghost || drawInfo.shadow != 0f) return false;
        var bp = p.GetModPlayer<BroodheartPlayer>();
        return bp.HasGland && bp.ShowGlandOrbit && bp.Biomass > 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var bp = p.GetModPlayer<BroodheartPlayer>();
        int count = Math.Clamp(bp.Biomass, 0, BroodheartPlayer.MaxBiomass);
        if (count <= 0) return;

        var px = Terraria.GameContent.TextureAssets.MagicPixel?.Value;
        if (px == null) return;

        float t = Main.GameUpdateCount * 0.06f;
        for (int i = 0; i < count; i++)
        {
            float a = t + MathHelper.TwoPi * i / count;
            Vector2 worldPt = p.Center + new Vector2(MathF.Cos(a) * 28f, MathF.Sin(a) * 14f - 6f);
            Vector2 pos = new Vector2(BroodheartArt.Snap2(worldPt.X), BroodheartArt.Snap2(worldPt.Y)) - Main.screenPosition;
            bool full = count >= BroodheartPlayer.MaxBiomass;

            drawInfo.DrawDataCache.Add(new DrawData(px, pos, new Rectangle(0, 0, 1, 1),
                BroodheartArt.Ink, 0f, new Vector2(0.5f, 0.5f), new Vector2(8f, 8f), SpriteEffects.None, 0));
            drawInfo.DrawDataCache.Add(new DrawData(px, pos, new Rectangle(0, 0, 1, 1),
                full ? BroodheartArt.AcidHot : BroodheartArt.SporeHot, 0f, new Vector2(0.5f, 0.5f), new Vector2(4f, 4f), SpriteEffects.None, 0));
        }
    }
}
