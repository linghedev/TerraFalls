using Terraria;
using Terraria.ID;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public static class Mobilization
{
    // One ordinary commander for light seals, a choice of base-game and
    // campaign milestones for the two more powerful families. No gate on
    // travel or story contracts. Already earned seals remain valid on reload.
    public static int Tier(int faction)
    {
        var kit=RegaliaCatalog.Get(faction);
        return kit.Rarity==ItemRarityID.Cyan ? 3 : kit.HeavySuit ? 2 : 1;
    }

    public static string TrialRequirement(int faction)
    {
        int trophies=System.Numerics.BitOperations.PopCount((uint)Crusade.World.Defeated);
        return Tier(faction) switch
        {
            3 when trophies<6 && !NPC.downedPlantBoss => "Ascension.Input.Relics",
            2 when trophies<3 && !NPC.downedMechBossAny => "Ascension.Input.Heavy",
            1 when trophies<1 && !Main.hardMode => "Ascension.Input.Field",
            _ => null
        };
    }

    internal static string CommanderRequirement(int ordinal)
    {
        Order boss=ordinal switch {0=>Order.Blood,1=>Order.Plague,2=>Order.Secrets,_=>Order.Overlord};
        return Crusade.World.HasWon(boss) || Conquest.Won(2+ordinal)
            ? null : "Ascension.Input.Duel"+ordinal;
    }
}
