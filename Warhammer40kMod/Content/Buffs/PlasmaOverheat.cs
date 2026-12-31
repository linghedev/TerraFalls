using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Content.Buffs;

public class PlasmaOverheat : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = false;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<WarhammerPlayer>().PlasmaOverheated = true;
    }
}
