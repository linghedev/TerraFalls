using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.NPCs;

public class WarhammerGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public bool ChainsawBleeding;

    public override void ResetEffects(NPC npc)
    {
        ChainsawBleeding = false;
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (ChainsawBleeding)
        {
            if (npc.lifeRegen > 0)
                npc.lifeRegen = 0;

            npc.lifeRegen -= 32; // 16 damage per second
            if (damage < 4)
                damage = 4;
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (ChainsawBleeding && Main.rand.NextBool(3))
        {
            int dust = Dust.NewDust(npc.position, npc.width, npc.height, DustID.Blood, npc.velocity.X * 0.2f, npc.velocity.Y * 0.2f, 80, default, 1.25f);
            Main.dust[dust].noGravity = false;
        }
    }
}
