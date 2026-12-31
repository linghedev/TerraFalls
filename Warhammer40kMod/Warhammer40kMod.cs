using System.IO;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod;

public class Warhammer40kMod : Mod
{
    public override void HandlePacket(BinaryReader reader, int whoAmI) => FieldOrders.Receive(reader, whoAmI);
}
