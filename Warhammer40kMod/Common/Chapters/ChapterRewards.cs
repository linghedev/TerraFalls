using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Tiles;
using Warhammer40kMod.Content.Trophies;

namespace Warhammer40kMod.Common.Chapters;

public sealed class ChapterRewards : ModSystem
{
    public override void AddRecipes()
    {
        Recipe.Create(ModContent.ItemType<OathGlaive>())
            .AddIngredient<PowerSword>()
            .AddIngredient<CeramiteBar>(8)
            .AddIngredient<WarpEssence>(4)
            .AddTile<ImperialForge>()
            .AddCondition(Language.GetText(Words.Root + "Chapters.OathCondition"),
                () => !Main.dedServ && Main.LocalPlayer.GetModPlayer<OathPlayer>().CompletedCount > 0)
            .Register();
    }
}
