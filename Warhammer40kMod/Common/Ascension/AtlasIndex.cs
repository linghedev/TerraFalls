using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;
using static Warhammer40kMod.Common.Ascension.Conquest;

namespace Warhammer40kMod.Common.Ascension;

public sealed record AtlasChoice(string Label,string Hint,Action Run,bool Close=false,bool Enabled=true);
public sealed record AtlasCard(string Title,string Kicker,string Description,string Objective,Color Accent,
    int[] Items,AtlasChoice[] Actions,bool Completed,int Badge);

public static partial class AtlasIndex
{
    internal static string T(string key,params object[] args)=>Words.Text("Ascension.Guide."+key,args);
    private static readonly string[] VeteranNames=["Chainsword","Eviscerator","PowerSword","Chainaxe","ThunderHammer","StormLance",
        "Bolter","Lasgun","PlasmaGun","GaussFlayer","Meltagun","SonicBlaster","WarpStaff","OathGlaive","VigilPrism","BroodMortar"];
    private static readonly Color[] Terrain=[new(253,179,100),new(246,207,115),new(230,134,94),new(215,147,237),new(116,237,179)];
    public static int Tabs=>7;
    public static string Tab(int tab)=>T("Tab"+tab);
    public static int Count(int tab)=>tab switch {0=>5,1=>5,2=>34,3=>13,4=>8,5=>8,6=>Weapons+VeteranNames.Length,_=>0};
    private static int ItemId(string name)=>ModContent.Find<ModItem>("Warhammer40kMod/"+name).Type;
    internal static int Library(int i)=>i<Weapons?Weapon(i):ItemId(VeteranNames[i-Weapons]);
    private static int FrontBit(int i)=>i switch {0 or 1=>i,2=>6,3 or 4 or 5=>7,6 or 7 or 8 or 9=>12+i-6,_=>23+i-10};
    public static string Title(int tab,int index)=>tab switch {
        0=>T("Map"+index),1=>T("Site"+index),2=>Faction(index),3=>T("War"+index),
        4=>T("Lab"+index),5=>T("End"+index),6=>Lang.GetItemNameValue(Library(index)),_=>""};
    public static bool Complete(Player p,int tab,int i)=>tab switch {
        0=>i switch {0=>Rank(p,FirstEnvoy)>=2,1=>Crusade.World.Defended==7,
            2=>ChapterWorld.World.Victories==3,3=>Conquest.Count(p)==Factions,_=>(Conquest.Records & 0xF00)==0xF00},
        1=>Won(16+i),2=>Rank(p,i)==3,3=>Won(FrontBit(i)),4=>i switch {
            <4=>p.GetModPlayer<ApothecaryPlayer>().GetTier((ApothecaryTrack)i)>=ApothecaryCatalog.MaxTier,
            4=>Won(21),5 or 6=>Won(22),_=>p.GetModPlayer<Oaths.OathPlayer>().CompletedCount==24},
        5=>Won(i<4?2+i:8+i-4),6=>(i<34 && Rank(p,i)==3) || p.GetModPlayer<ArmoryJournal>().Recorded(Library(i)),_=>false};

    private static AtlasChoice Go(string key,int tab,int index=0)=>new(T(key),Title(tab,index),()=>WarAtlas.Open(tab,index),true);
    private static AtlasChoice Do(string key,int ch,int act=0,int v=0,bool close=false,bool enabled=true)=>
        new(T(key),T(key)+"   /tf "+ch+" "+act+" "+v,()=>Send(ch,act,v),close,enabled);
    private static AtlasChoice Travel(int s)=>Site(s)==default ? Go("Establish",1,s) : Do("Travel",63,0,s,true);
    private static AtlasChoice Codex()=>new(T("Codex"),T("Codex"),()=>ModContent.GetInstance<DoctrineUISystem>().OpenCodex(),true);
    private static AtlasChoice Manual()=>new(T("Manual"),"/wh40k guide",()=>ModContent.GetInstance<ManualSystem>().Toggle(),true);

    public static AtlasCard Card(Player p,int tab,int i)
    {
        if ((uint)i>=Count(tab)) {tab=0; i=0;}
        var actions=new List<AtlasChoice>(6);
        int[] items=[];
        int badge=-1;
        var ink=new Color(246,201,118);
        string title=Title(tab,i), subtitle=Tab(tab), desc="", goal="";
        switch (tab)
        {
            case 0:
                desc=T("MapText"+i);
                if (i==0) desc+=" "+Words.Text("Ascension.Input.Help",BattleControls.Label);
                goal=Dispatch(p,i,out var next);
                actions.AddRange(i switch {
                    0=>new[]{next,Go("Sites",1),Go("Envoys",2),Go("Armory",6),Do("Return",63,2,0,true),Manual()},
                    1=>new[]{Manual(),Go("Fronts",3),Go("Leaders",5)},
                    2=>new[]{Manual(),Go("Streets",3),Go("Hive",3,2),Go("Convoy",3,3)},
                    3=>new[]{Go("Envoys",2),Codex(),Go("Labs",4),Go("Production",4,5)},
                    _=>new[]{Go("Leaders",5),Go("Finals",5,4),Go("Armory",6)}
                });
                if (i==1) items=[ItemId("WarpBeacon"),ItemId("HiveLure"),ItemId("TombKey")];
                if (i==2) items=[ItemId("ShiftingEye"),ItemId("BroodFang")];
                break;
            case 1:
                ink=Terrain[i];
                var pos=Site(i);
                subtitle=pos==default?T("Absent"):T("Coordinates",(int)pos.X/16,(int)pos.Y/16);
                desc=T("SiteText"+i);
                goal=pos==default?Status(1,p,i):Status(9,p,i);
                if (pos==default) actions.Add(Do("Build",1,0,i));
                else
                {
                    actions.Add(Travel(i));
                    actions.Add(Do("Explore",9,0,i,true));
                    actions.Add(Do("Return",63,2,0,true));
                    actions.Add(Go("Contact",2,i switch {0=>24,1=>26,2=>27,3=>30,_=>31}));
                    if (Module(9)?.IsBattle==true) {actions.Add(Do("Interact",9,1,0,true));actions.Add(Do("Withdraw",9,3));}
                    else actions.Add(i switch { 0=>Go("Streets",3),1=>Go("Ritual",4,4),2=>Go("Production",4,5),
                        3=>Go("Hive",3,2),_=>Go("Leaders",5,3)});
                }
                break;
            case 2:
                badge=i;
                ink=Tint(i);
                int r=Rank(p,i);
                subtitle=Title(1,Home(i))+" · "+EnvoysCatalog.CharName(i);
                desc=Words.Text($"Ascension.Envoys.Mission.{i:00}");
                goal=r>=2?Status(3,p,i):Status(2,p,i);
                items=[Armor(i,0),Armor(i,1),Armor(i,2),Weapon(i)];
                if (Post(i)==default) actions.Add(Go("Establish",1,Home(i)));
                else actions.Add(Do("ToPost",63,1,i,true));
                actions.Add(Do(r==0?"Accept":r==1?"TurnIn":"Talk",2,0,i,true));
                if (r==1 && EnvoysCatalog.IsSignalMission(i)) actions.Add(Do("Signal",2,1,i,true));
                if (r>=2)
                {
                    string gate=r==2?Mobilization.TrialRequirement(i):null;
                    var trial=Do(r==3?"Retry":"Trial",3,0,i,true,!Busy && gate==null);
                    actions.Add(gate==null?trial:trial with {Hint=Words.Text(gate)});
                }
                if (Module(3)?.IsBattle==true) actions.Add(Do("Withdraw",3,1));
                if (i<24) actions.Add(Codex());
                actions.Add(Go("Inspect",6,i));
                break;
            case 3:
                desc=T("WarText"+i);
                goal=Front(p,i,actions,ref ink);
                break;
            case 4:
                desc=T("LabText"+i);
                goal=Laboratory(p,i,actions,ref ink);
                break;
            case 5:
                desc=T("EndText"+i);
                int module=i<4?12+i/2:14+i-4;
                int value=i<4?i%2:0;
                ink=i switch {0 or 4=>new(245,107,80),1 or 5=>new(169,222,99),2 or 7=>new(240,127,225),
                    3=>new(95,225,167), _=>new(128,207,255)};
                goal=Status(module,p,value);
                bool active=Module(module)?.IsBattle==true && (module switch {
                    12 => (int)ScourgeSystem.Instance.State.Arena==value+1,
                    13 => (int)EpitaphSystem.Instance.Scene.Arena==value+1,
                    _ => true
                });
                bool replay=active && Won(i<4?2+i:8+i-4) && (module switch {
                    12=>ScourgeSystem.Instance.State.Phase==ScourgePhase.Intro,
                    13=>EpitaphSystem.Instance.Scene.Phase==EpitaphPhase.Intro,
                    14=>BrassExpedition.Instance.State.Phase==BrassPhase.Intro,
                    15=>OrchardSystem.Instance.Stage==OrchardStage.Intro,
                    16=>RefractionSystem.Current.State.Stage==RefractionStage.Intro,
                    17=>VelvetSystem.Instance.Phase==VelvetPhase.Intro,
                    _=>false
                });
                if (!active) actions.Add(Do("Challenge",module,0,value,true,!Busy));
                else
                {
                    if (replay) actions.Add(Do("Skip",module,0,value,true));
                    if (i>=2) actions.Add(Do("Counter",module,1,0,true));
                    if (i==4 && BrassExpedition.Instance.State.Phase==BrassPhase.Phase4FinalStand)
                        actions.Add(Do("Gunline",module,2,0,true));
                    actions.Add(Do("Withdraw",module,module switch {12=>1,14=>3,_=>2}));
                }
                if (i==6) actions.Add(Go("Origin",0,2));
                else if (i>=4) actions.Add(Go("Origin",5,i==7?2:i-4));
                else actions.Add(Manual());
                break;
            case 6:
                int id=Library(i);
                var item=Terraria.ID.ContentSamples.ItemsByType[id];
                subtitle=T("Weapon",i+1,item.damage)+"  ·  "+T(p.HasItem(id)?"Held":Complete(p,6,i)?"Recorded":"Unseen");
                items=[id];
                desc=Language.GetTextValue(Words.Root+"Items."+item.ModItem.Name+".Tooltip");
                goal=T("Craft"+(i<34?0:i<Weapons?1:i<107?2:i-104));
                if (i<34)
                {
                    ink=Tint(i); badge=i;
                    goal=Faction(i)+" · "+goal;
                    actions.Add(Go("Contact",2,i));
                }
                else
                {
                    if (i<107) goal=AtlasRecipes.Describe(id,goal);
                    actions.Add(Manual());
                }
                foreach (int ix in new[]{34,46,58,70,82}) actions.Add(Go("Category"+ix,6,ix));
                break;
        }
        return new AtlasCard(title,subtitle,desc,goal,ink,items,actions.ToArray(),Complete(p,tab,i),badge);
    }
}
