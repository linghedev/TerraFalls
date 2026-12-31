using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Victory-gated endgame accessory earned by defeating the Apex of Refraction (Win Bit 10).
/// Combines universal endgame stats with Refraction Aegis (damage folding + counter lances)
/// and Folded Critical Echo (angled refracted follow-up lance on critical hits).
/// </summary>
public sealed class RefractionLens : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Materials/PrismEye";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 34;
        Item.height = 34;
        Item.accessory = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 12);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetDamage(DamageClass.Generic) += 0.10f;
        player.GetCritChance(DamageClass.Generic) += 6f;
        player.moveSpeed += 0.12f;
        player.jumpSpeedBoost += 1.4f;
        player.GetModPlayer<RefractionPlayer>().HasLens = true;
    }

    public override void AddRecipes()
    {
        var cleared = new Condition(Language.GetText(Words.Root + "Ascension.Refraction.RecipeCondition"),
            () => Conquest.Won(RefractionSystem.WinBit));

        CreateRecipe()
            .AddIngredient<PrismEye>(4)
            .AddIngredient<WarpEssence>(8)
            .AddIngredient<CeramiteBar>(6)
            .AddTile<ImperialForge>()
            .AddCondition(cleared)
            .Register();
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        DrawDiademIcon(spriteBatch, center, drawColor, scale);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        DrawDiademIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, scale);
        return false;
    }

    private static void DrawDiademIcon(SpriteBatch sb, Vector2 center, Color tint, float scale)
    {
        if (Main.dedServ) return;
        float s = MathF.Max(0.6f, scale);
        float t = Main.GameUpdateCount * 0.03f;

        Color Mul(Color c) => new(
            (byte)(c.R * tint.R / 255),
            (byte)(c.G * tint.G / 255),
            (byte)(c.B * tint.B / 255),
            c.A);

        // Outer fractured gold astrolabe ring
        RefractionDraw.ScreenArc(sb, center, 13f * s, 9f * s, t, MathHelper.TwoPi * 0.78f,
            Mul(RefractionPalette.Ink), 4f * s, 10, 2f);
        RefractionDraw.ScreenArc(sb, center, 13f * s, 9f * s, t, MathHelper.TwoPi * 0.78f,
            Mul(RefractionPalette.GoldBright), 2f * s, 10, 2f);

        // Inner vertical crystal prism diamond
        RefractionDraw.ScreenDiamond(sb, center, 6f * s, 10f * s,
            Mul(RefractionPalette.Ink),
            Mul(RefractionPalette.CrystalMid),
            Mul(RefractionPalette.CrystalCore), 2f);

        // Crown gold focal pixel
        RefractionDraw.ScreenBox(sb, center - new Vector2(0f, 11f * s), 4f * s, 4f * s, Mul(RefractionPalette.GoldHot), 2f);
    }
}

public sealed class RefractionAegisBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.moveSpeed += 0.15f;
        player.noKnockback = true;
    }
}

public sealed class RefractionPlayer : ModPlayer
{
    internal int ActionCooldown;
    internal int FocusCooldown;
    internal bool HasLens;
    internal int AegisCooldown;
    internal int EchoCooldown;

    public override void ResetEffects()
    {
        HasLens = false;
    }

    public override void OnEnterWorld()
    {
        ActionCooldown = FocusCooldown = AegisCooldown = EchoCooldown = 0;
    }

    public override void OnRespawn()
    {
        AegisCooldown = 0;
        EchoCooldown = 0;
    }

    public override void PostUpdate()
    {
        if (ActionCooldown > 0) ActionCooldown--;
        if (FocusCooldown > 0) FocusCooldown--;
        if (AegisCooldown > 0) AegisCooldown--;
        if (EchoCooldown > 0) EchoCooldown--;
    }

    private bool _refracting;

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        _refracting = false;
        if (!HasLens || AegisCooldown > 0 || modifiers.PvP || !modifiers.Dodgeable) return;
        modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) =>
        {
            if (info.Damage < Math.Max(18, Player.statLifeMax2 / 10)) return;
            info.Damage = Math.Max(1, (int)MathF.Ceiling(info.Damage * .65f));
            _refracting = true;
        };
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!HasLens || AegisCooldown > 0 || info.PvP || !info.Dodgeable) return;
        if (!_refracting) return;
        _refracting = false;
        AegisCooldown = 14 * 60;
        Player.AddBuff(ModContent.BuffType<RefractionAegisBuff>(), 150);

        if (!Main.dedServ)
        {
            BattleEffects.Play("Shield", Player.Center, 0.72f, 0.22f, 2);
            BattleEffects.Burst(Player.Center, RefractionPalette.GoldBright, 16, 6f);
        }

        if (Player.whoAmI == Main.myPlayer)
        {
            int counterDmg = Math.Max(65, (int)(info.Damage * 1.4f));
            var src = Player.GetSource_FromThis("RefractionAegis");
            for (int i = -1; i <= 1; i++)
            {
                float angle = -MathHelper.PiOver2 + i * 0.95f;
                Vector2 vel = angle.ToRotationVector2() * 9.5f;
                Projectile.NewProjectile(src, Player.Center, vel,
                    ModContent.ProjectileType<RefractionEchoBoltProj>(), counterDmg, 2f, Player.whoAmI,
                    -1f, 9f, 0f);
            }
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (hit.Crit) TrySpawnFoldedEcho(target, damageDone);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (hit.Crit && proj.ModProjectile is not RefractionEchoBoltProj)
            TrySpawnFoldedEcho(target, damageDone);
    }

    private void TrySpawnFoldedEcho(NPC target, int damageDone)
    {
        if (!HasLens || EchoCooldown > 0 || Player.whoAmI != Main.myPlayer) return;
        if (target == null || !target.active || target.friendly || target.immortal) return;

        EchoCooldown = 72; // 1.2s ICD to prevent particle/projectile spam
        int echoDmg = Math.Clamp((int)(damageDone * 0.45f), 24, 480);

        Vector2 toTarget = (target.Center - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction);
        Vector2 perp = new(-toTarget.Y, toTarget.X);
        float side = Main.rand.NextBool() ? 1f : -1f;
        Vector2 launchVel = (toTarget * 0.45f + perp * (side * 0.90f)).SafeNormalize(perp) * 10.5f;

        Projectile.NewProjectile(
            Player.GetSource_FromThis("RefractionEcho"),
            Player.Center,
            launchVel,
            ModContent.ProjectileType<RefractionEchoBoltProj>(),
            echoDmg,
            1.5f,
            Player.whoAmI,
            target.whoAmI,
            8f,
            0f);
    }
}
