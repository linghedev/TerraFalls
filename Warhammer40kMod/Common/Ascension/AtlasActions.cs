using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using static Warhammer40kMod.Common.Ascension.Conquest;

namespace Warhammer40kMod.Common.Ascension;

public static partial class AtlasIndex
{
    private static string Front(Player p,int i,List<AtlasChoice> a,ref Color ink)
    {
        switch(i)
        {
            case 0: case 1:
                ink=Terrain[0]; a.Add(Travel(0)); a.Add(Do("Start",4,0,i,true));
                a.Add(Do("Signal",4,2,0,true)); a.Add(Do("Shelter",4,2,1,true));
                if (Module(4)?.IsBattle==true) { a.Add(Do("Skip",4,3,0,true)); a.Add(Do("Withdraw",4,1)); }
                else a.Add(Do("Debrief",4,4));
                return Status(4,p,i);
            case 2:
                ink=Terrain[3]; a.Add(Travel(3));
                if (!BroodheartSystem.Unlocked) a.Add(Go("Origin",0,2));
                else a.Add(Do("Start",5,0,0,true,!Busy));
                a.Add(Do("Escalate",5,0,1,true,Won(6))); a.Add(Do("Burn",5,1,0,true));
                if (Module(5)?.IsBattle==true) a.Add(Do("Withdraw",5,2));
                return Status(5,p);
            case 3:
                int step=Module(6) is ConvoySystem convoy ? convoy.StageProgress : 0;
                int s=step switch {1=>2,2=>3,_=>0}; ink=Terrain[s];
                a.Add(Travel(s));
                a.Add(step==3?Do("ResetConvoy",6,6,0,false,!Busy):Do("Continue",6,0,0,true,!Busy));
                a.Add(Go("Orders",3,4));
                a.Add(Go("Tactics",3,5)); if (Module(6)?.IsBattle==true) a.Add(Do("Withdraw",6,5));
                return Status(6,p);
            case 4:
                a.Add(Do("Advance",6,1,0,true)); a.Add(Do("Hold",6,1,1,true));
                a.Add(Do("Focus",6,1,2,true)); a.Add(Do("Repair",6,1,3,true));
                a.Add(Do("Barrage",6,3,0,true)); a.Add(Go("Convoy",3,3));
                return Status(6,p);
            case 5:
                a.Add(Do("Spear",6,2)); a.Add(Do("Combined",6,2,1)); a.Add(Do("Speed",6,2,2));
                a.Add(Do("Fortify",6,4)); a.Add(Do("Risk",6,4,1)); a.Add(Go("Convoy",3,3));
                return Status(6,p);
            case <10:
                int e=i-6;
                ink=Terrain[(e+2)%Sites];
                a.Add(Do("Arm",10,0,e)); a.Add(Do("Off",10,1,e)); a.Add(Do("Trigger",10,3,e,true));
                a.Add(Do("Withdraw",10,2)); return Status(10,p,e);
            default:
                ink=Tint(i==10?32:i==11?33:27);
                a.Add(Do("Start",11,0,i-10,true));a.Add(Do("Interact",11,1,0,true));
                a.Add(Do("Withdraw",11,2));return Status(11,p,i-10);
        }
    }

    private static string Laboratory(Player p,int i,List<AtlasChoice> a,ref Color ink)
    {
        int s=i is 3 or 4?1:2;
        ink=Terrain[s];
        switch (i)
        {
            case <4:
                a.Add(Travel(s));a.Add(Do("Upgrade",7,1,i));a.Add(Do("Cycle",7,3,i));
                a.Add(Do("Select",7,4,i));a.Add(Do("Cast",7,10,i,true));
                a.Add(i==3?Go("Ritual",4,4):Do("Report",7,0,0,true));
                return Status(7,p,i+1);
            case 4:
                a.Add(Travel(1));a.Add(Do("Ritual",7,20,0,true));a.Add(Do("Pulse",7,21,0,true));
                a.Add(Do("Withdraw",7,22));return Status(7,p,5);
            case 5:
                a.Add(Travel(2));a.Add(Do("Invest",8,1));a.Add(Do("Fabricate",8,2));a.Add(Do("Relay",8,3));
                a.Add(Go("Pilot",4,6));return Status(8,p);
            case 6:
                a.Add(Do("Board",8,4,0,true));a.Add(Do("Station",8,5,0,true));
                a.Add(Do("Recall",8,6));a.Add(Do("Refit",8,7));a.Add(Go("Production",4,5));return Status(8,p);
            default:
                a.Add(Codex());a.Add(Go("Envoys",2));a.Add(Manual());return T("OathTip");
        }
    }
}
