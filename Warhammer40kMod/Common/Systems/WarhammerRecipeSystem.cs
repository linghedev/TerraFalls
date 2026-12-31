using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Systems;

public class WarhammerRecipeSystem : ModSystem
{
    public const string EvilBarGroup = "Warhammer40kMod:EvilBar";
    public const string EvilMaterialGroup = "Warhammer40kMod:EvilMaterial";

    public override void AddRecipeGroups()
    {
        var evilBarGroup = new RecipeGroup(
            () => $"{Language.GetTextValue("LegacyMisc.37")} {Lang.GetItemNameValue(ItemID.DemoniteBar)}",
            ItemID.DemoniteBar,
            ItemID.CrimtaneBar
        );
        RecipeGroup.RegisterGroup(EvilBarGroup, evilBarGroup);

        var evilMaterialGroup = new RecipeGroup(
            () => $"{Language.GetTextValue("LegacyMisc.37")} {Lang.GetItemNameValue(ItemID.ShadowScale)}",
            ItemID.ShadowScale,
            ItemID.TissueSample
        );
        RecipeGroup.RegisterGroup(EvilMaterialGroup, evilMaterialGroup);
    }
}
