using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Functional endgame accessory gated on Orchard victory (Conquest.Won(9)).
/// Grants Blight/Venom immunity, +6 defense, +6% endurance, 35% reduced Orchard Rot buildup,
/// and triggers a Symbiotic Cleanse Bloom every 12s in combat (cleansing debuffs, restoring 28 HP,
/// and releasing 3 seeking purging bolts that mark targets with +8% vulnerability).
/// </summary>
public sealed class OrchardCenserRelic : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/PlagueCenser";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 36;
        Item.accessory = true;
        Item.defense = 6;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 18);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.endurance += 0.06f;
        player.buffImmune[BuffID.Poisoned] = true;
        player.buffImmune[BuffID.Venom] = true;
        player.GetModPlayer<OrchardPlayer>().HasOrchardRelic = true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<RotHeart>(4)
            .AddIngredient<CeramiteBar>(8)
            .AddIngredient<WarpEssence>(6)
            .AddTile<ImperialForge>()
            .AddCondition(Language.GetText(Words.Root + "Ascension.Orchard.RelicCondition"), () => Conquest.Won(OrchardSystem.WinBit))
            .Register();
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        DrawCenserPixelIcon(spriteBatch, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        DrawCenserPixelIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }

    private static void DrawCenserPixelIcon(SpriteBatch sb, Vector2 center, Color tint, float rot, float scale)
    {
        float s = MathF.Max(0.55f, scale);
        void Box(float ox, float oy, float w, float h, Color col)
        {
            Vector2 p = center + new Vector2(ox, oy).RotatedBy(rot) * s;
            Color m = new(
                (byte)(col.R * tint.R / 255),
                (byte)(col.G * tint.G / 255),
                (byte)(col.B * tint.B / 255),
                (byte)(col.A * tint.A / 255));
            sb.Draw(TextureAssets.MagicPixel.Value, p, new Rectangle(0, 0, 1, 1), m, rot,
                new Vector2(0.5f, 0.5f), new Vector2(w * s, h * s), SpriteEffects.None, 0f);
        }

        // Hanging top ring & chain
        Box(0f, -15f, 8f, 6f, OrchardPalette.Ink);
        Box(0f, -15f, 4f, 2f, OrchardPalette.AllyGold);
        Box(0f, -10f, 6f, 6f, OrchardPalette.Ink);
        Box(0f, -10f, 2f, 4f, OrchardPalette.AllyPlate);

        // Stepped gothic botanical lantern housing
        Box(0f, 0f, 22f, 22f, OrchardPalette.Ink);
        Box(0f, 0f, 18f, 18f, OrchardPalette.GlassDark);
        Box(0f, -7f, 16f, 4f, OrchardPalette.AllyGold);
        Box(0f, 7f, 14f, 4f, OrchardPalette.BarkMid);

        // Glowing amber-promethium & sterile cyan purifying core
        Box(0f, 0f, 10f, 10f, OrchardPalette.FlameMid);
        Box(0f, -1f, 6f, 6f, OrchardPalette.FlameCore);
        Box(-7f, 0f, 4f, 8f, OrchardPalette.MedicCyan);
        Box(7f, 0f, 4f, 8f, OrchardPalette.MedicCyan);

        // Bottom finial drop
        Box(0f, 12f, 8f, 6f, OrchardPalette.Ink);
        Box(0f, 12f, 4f, 4f, OrchardPalette.AllyGold);
    }
}
