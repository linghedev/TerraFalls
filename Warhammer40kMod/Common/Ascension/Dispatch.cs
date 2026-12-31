using Microsoft.Xna.Framework;
using Terraria;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Systems;
using static Warhammer40kMod.Common.Ascension.Conquest;

namespace Warhammer40kMod.Common.Ascension;

// Read the same replicated counters used by the envoy and the encounter gates.
// Visiting the briefing never changes a save or spends an item.
public static partial class AtlasIndex
{
    private const int FirstEnvoy=27;
    private static string FirstOrder(Player p,out AtlasChoice next)
    {
        int rank=Rank(p,FirstEnvoy);
        string envoy=EnvoysCatalog.CharName(FirstEnvoy);
        next=Go("Contact",2,FirstEnvoy);
        if (rank==3) return T("OrdersSeal");
        if (Post(FirstEnvoy)==Vector2.Zero)
        {
            next=Go("OrdersBuildSite",1,Home(FirstEnvoy));
            return T("OrdersBuild",Title(1,Home(FirstEnvoy)));
        }
        if (rank==0) return T("OrdersVisit",envoy);
        if (rank==1)
        {
            if (EnvoysSystem.Instance.GetProgress(p,FirstEnvoy)>0) return T("OrdersReport",envoy);
            next=Go("OrdersMark",1,4);
            return Site(4)==Vector2.Zero ? T("OrdersBuild",Title(1,4)) : T("OrdersCalibrate");
        }
        if (Mobilization.TrialRequirement(FirstEnvoy)==null) return T("OrdersTrial");
        next=Go("ToDefense",0,1);
        return T("OrdersField");
    }

    private static string Dispatch(Player p,int i,out AtlasChoice next)
    {
        static int Number(uint bits)=>System.Numerics.BitOperations.PopCount(bits);
        static string Chapter(int flag)=>T((ChapterWorld.World.Victories&flag)!=0?"OrdersDone":"OrdersOpen");
        next=null;
        return i switch {
            0=>FirstOrder(p,out next)+"\n"+Words.Text("Ascension.Core.Total",Conquest.Count(p),Number(Conquest.Records)),
            1=>T("OrdersDefense",Number(Crusade.World.Defended),Number(Crusade.World.Defeated)),
            2=>T("OrdersChapters",Chapter(1),Chapter(2)),
            3=>T("OrdersVeterans",Conquest.Count(p),p.GetModPlayer<Oaths.OathPlayer>().CompletedCount),
            _=>T("OrdersFinal",Number(Conquest.Records&0x3Cu),Number(Conquest.Records&0xF00u))
        };
    }
}
