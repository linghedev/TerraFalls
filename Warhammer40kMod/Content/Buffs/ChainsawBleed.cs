using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.NPCs;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Content.Buffs;

public class ChainsawBleed : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<WarhammerPlayer>().ChainsawBleeding = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<WarhammerGlobalNPC>().ChainsawBleeding = true;
    }
}
