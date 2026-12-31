using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

// Primary player control item for the Siege Colossus (zero compulsory keybinds).
// Left-click: Deploy / Board / Recall Colossus.
// Right-click: Withdraw Colossus when deployed/stationed, OR smart Factory Invest/Fabricate near Site(2) before completion.
public sealed class ColossusControlRelay : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/KnightCore";

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 34;
        Item.height = 34;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.rare = ItemRarityID.Yellow;
        Item.value = Item.sellPrice(gold: 5);
        Item.noMelee = true;
        Item.consumable = false;
        Item.UseSound = SoundID.Item4 with { Volume = 0.58f, Pitch = -0.25f };
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return true;

        var sys = ColossusSystem.Instance;
        if (sys == null)
            return true;

        if (player.altFunctionUse == 2)
        {
            if (sys.IsBuilt)
            {
                Conquest.Send(ColossusData.ChannelId, ColossusData.ActionWithdraw, 0);
            }
            else if (sys.IsPlayerNearFactory(player))
            {
                int action = sys.IsCurrentStageInvested ? ColossusData.ActionFabricate : ColossusData.ActionInvest;
                Conquest.Send(ColossusData.ChannelId, action, 0);
            }
            else
            {
                Conquest.Send(ColossusData.ChannelId, ColossusData.ActionStatus, 0);
            }
            return true;
        }

        if (sys.IsBuilt)
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionDeployOrBoard, 0);
        else if (sys.IsPlayerNearFactory(player))
            Conquest.Send(ColossusData.ChannelId, sys.IsCurrentStageInvested ? ColossusData.ActionFabricate : ColossusData.ActionInvest, 0);
        else
            Conquest.Send(ColossusData.ChannelId, ColossusData.ActionStatus, 0);
        return true;
    }

    public override void AddRecipes()
    {
        // Affordable replacement crafting route at Imperial Forge (commissioning also grants one free).
        CreateRecipe()
            .AddIngredient<CeramiteBar>(6)
            .AddIngredient(ItemID.Wire, 10)
            .AddTile<ImperialForge>()
            .Register();
    }

    // Bespoke runtime pixel emblem overlay so the Colossus Control Relay is visually distinct from KnightCore.
    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        DrawColossusRelayIcon(spriteBatch, position, scale * 1.15f, 1f);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        Vector2 pos = Item.Center - Main.screenPosition;
        DrawColossusRelayIcon(spriteBatch, pos, scale, 1f);
        return false;
    }

    private static void DrawColossusRelayIcon(SpriteBatch sb, Vector2 center, float scale, float alpha)
    {
        Texture2D px = TextureAssets.MagicPixel.Value;
        float s = Math.Max(1.5f, 2f * scale);
        void Cell(float gx, float gy, float gw, float gh, Color col)
        {
            Vector2 p = center + new Vector2(gx * s, gy * s);
            sb.Draw(px, p, new Rectangle(0, 0, 1, 1), col * alpha, 0f, Vector2.Zero, new Vector2(gw * s, gh * s), SpriteEffects.None, 0f);
        }

        // Bold dark octagonal silhouette
        Cell(-6, -8, 12, 16, ColossusData.Ink);
        Cell(-8, -6, 16, 12, ColossusData.Ink);

        // Burnished gold housing rim
        Cell(-5, -7, 10, 14, ColossusData.GoldDark);
        Cell(-7, -5, 14, 10, ColossusData.GoldDark);
        Cell(-5, -7, 10, 2, ColossusData.GoldBright);
        Cell(-7, -5, 2, 10, ColossusData.GoldMid);

        // Armored slate faceplate
        Cell(-5, -5, 10, 10, ColossusData.SteelDark);
        Cell(-4, -4, 8, 8, ColossusData.SteelMid);
        Cell(-4, -4, 8, 2, ColossusData.SteelLight);

        // Twin shoulder bastion spires + crimson warplate stripe
        Cell(-6, -6, 3, 3, ColossusData.CrimsonMid);
        Cell(3, -6, 3, 3, ColossusData.CrimsonMid);
        Cell(-2, 2, 4, 3, ColossusData.CrimsonDark);

        // Glowing cyan-amber Titan command visor core
        float pulse = 0.78f + 0.22f * MathF.Sin(Main.GameUpdateCount * 0.14f);
        Cell(-3, -2, 6, 3, ColossusData.Ink);
        Cell(-2, -1, 4, 1, Color.Lerp(ColossusData.PlasmaCyan, ColossusData.PlasmaCore, pulse));
        Cell(-1, -4, 2, 1, ColossusData.SiegeAmber * pulse);
    }
}
