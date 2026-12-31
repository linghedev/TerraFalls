using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Chapters;
namespace FieldTest;

public sealed partial class Lab {
    bool Armaments=>take?.StartsWith("wrath",StringComparison.Ordinal)==true;
    int Reel=>Math.Max(0,Frame);
    // Finish the montage on the dive, leaving its wings and shockwave in the last shot.
    int Cut=>Reel<1200?Reel/300:Reel<1350?4+(Reel-1200)/75:Reel<1425?7:6;
    int Beat=>Reel<(1200)?Reel%300:Reel%75;
    static readonly LegionId[] arts={LegionId.WhiteScars,LegionId.Salamanders,LegionId.BloodAngels,LegionId.Ultramarines};
    static readonly string[] troops={"ChaosSpaceMarine","Berserker","KhorneBloodletter","PlagueMarine","NurglePlaguebearer"};
    void BuildBastion(){
        ox=Main.spawnTileX+142;oy=(int)Main.worldSurface-38;
        Require(WorldGen.InWorld(ox,oy,112),"stage");
        origin=new Vector2(ox*16+8,oy*16);
        for(int x=-96;x<=96;x++)for(int y=-75;y<45;y++)Main.tile[ox+x,oy+y].ClearEverything();
        for(int x=-84;x<=84;x++){
            Floor(x,x,0);Block(x,2,steel);
            Wall(x,-1,WallID.IronFence);Wall(x,-2,WallID.IronFence);
            for(int y=3;y<27;y++){
                int span=Math.Abs((x+108)%12-6);
                if(span<2||y<8-span)Block(x,y,span==0?steel:brick);
                else Wall(x,y,WallID.GrayBrick);
            }
        }
        for(int x=-83;x<84;x++)for(int y=0;y<26;y++)WorldGen.SquareTileFrame(ox+x,oy+y);
        foreach(var n in Main.ActiveNPCs) n.active=false;
        Place(Pilot,-230);
        Pilot.ConsumedLifeCrystals=15;Pilot.statLifeMax=Pilot.statLife=400;
        for(int i=0;i<4;i++)Pilot.inventory[i]=Thing(new[]{"Chainsword","Bolter","PlasmaGun","ThunderHammer"}[i]);
        Pilot.inventory[54]=Thing("BoltRound",999);
        Armor(Pilot);Pilot.direction=1;
        if(!Finale)LegionDebugApi.UnlockAll(Pilot);
    }
    float kick;
    int arc=-999;
    Vector2 strikeAt;
    void Impact(Projectile p,NPC n){
        if(!p.friendly)return;
        string id=p.ModProjectile.Name;
        kick=Math.Max(kick,id switch{"ThunderImpact"=>8,"ChainswordSlash"=>2.6f,"MassDetonation"=>3.5f,"PlasmaBoltProjectile"=>2.9f,_=>1.5f});
    }
    void LineUp(int x,int count,int step,int seed=0){
        for(int j=0;j<count;j++)Cast(troops[(j+seed)%troops.Length],x+step*j);
    }
    void CutTo(int c){
        foreach(var n in Main.ActiveNPCs)n.active=false;
        foreach(var p in Main.ActiveProjectiles)p.active=false;
        foreach(var d in Main.dust)if(d!=null)d.active=false;
        var a=Pilot;
        a.itemAnimation=a.itemTime=a.reuseDelay=a.altFunctionUse=0;
        a.releaseUseItem=true;a.direction=1;a.heldProj=-1;
        a.selectedItem=c<4?c:1;
        Place(a,c switch{0=>-220,1=>-246,2=>-278,3=>-225,_=>-172});
        kick=0;arc=-999;
        if(c>=4){
            int dye=c switch{4=>ItemID.SilverDye,5=>ItemID.GreenDye,6=>ItemID.RedDye,_=>0};
            Armor(a,c is 5 or 7?"Terminator":"Astartes");
            for(int i=0;i<3;i++)a.dye[i]=new Item(dye);
            var id=arts[c-4];
            LegionDebugApi.SetLegion(a,id);LegionDebugApi.SetRank(a,id,3);
            LegionDebugApi.ResetCooldown(a);
            LineUp(19,8,48,c%3);
        }else if(c==0)LineUp(-79,7,62);
        else if(c==1)LineUp(49,9,52);
        else if(c==2)LineUp(65,9,42);
        else LineUp(-19,6,55,1);
        Record("cut",new{c,Frame});
    }
    void Rehearse(){
        Main.hideUI=false;Main.GameZoomTarget=1;Main.mapStyle=0;
        Main.dayTime=false;Main.time=12700;Main.raining=false;
        if(Frame==-108)Command("god");
        foreach(var text in Main.combatText)if(text!=null)text.active=false;
        int b=Beat,c=Cut;
        if(Frame>=0 && b==0)CutTo(c);
        var a=Pilot;
        float x=a.Center.X-origin.X;
        if(Frame>=0){
            if(c==0){
                if(b==78)LineUp((int)x+169,4,52,1);
                if(b==143)LineUp((int)x-105,5,-53);
                if(b==211)LineUp((int)x+124,4,47);
            }
            if(c==1 && b is 76 or 146 or 219)LineUp((int)x+335,6,54,b%3);
            if(c==2 && b==116){a.inventory[4]=Thing("OverchargeCore");LineUp(5,6,49,2);}
            if(c==2 && b==194)LineUp(55,8,42);
            if(c==3 && b is 85 or 177 or 226){LineUp((int)x+130,4,48);LineUp((int)x-106,4,-55);}
            if(c==4 && b==28)LineUp(448,6,56);
            if(c>=4 && b==(c is 4 or 6?27:12)){
                bool ok=LegionDebugApi.TryCastActiveArt(a,At(122,-15));
                Record("art",new{c,id=arts[c-4].ToString(),ok,selected=LegionDebugApi.GetSnapshot(a).SelectedLegion.ToString()});
            }
            if(b%10==0) Record("arm",new{c,b,x,y=a.Bottom.Y-origin.Y,d=a.direction,slot=a.selectedItem,anim=a.itemAnimation});
            if(b%60==0)Observe();
        }
        foreach(var n in Main.ActiveNPCs)Lighting.AddLight(n.Center,1.12f,.95f,.9f);
        Lighting.AddLight(a.Center,1.54f,1.62f,1.69f);
        for(int i=-16;i<=16;i++)Lighting.AddLight(At(i*48,8),c==2?.44f:.84f,.55f,c==2?.96f:.56f);
        float y=a.Bottom.Y-origin.Y;
        float S(int l,int h){float t=Math.Clamp((float)(b-l)/(h-l),0,1);return t*t*(3-2*t);}
        zoom=c switch{
            0=>2.8f+.85f*S(0,58)-.66f*S(122,166)+.82f*S(205,280),
            1=>2.5f+.7f*S(0,70)-.86f*S(98,138)+.53f*S(172,240),
            2=>3.45f-1.25f*S(44,71)+.53f*S(95,156)-.32f*S(165,218),
            3=>2.28f+.61f*S(62,115)-.65f*S(166,211),
            _=>2.85f-.49f*S(10,42)};
        // Hold aim for the first shot. Reframe the next burst on the detonation.
        float push=c switch {
            0=>.53f*(S(68,90)-S(117,144)),
            1=>.82f*(S(52,80)-S(91,113)),
            2=>.46f*(1-S(25,61)),
            3=>.68f*(S(101,140)-S(160,173)),
            4=>.72f*(1-S(12,32)),6=>.94f*S(28,49)-.82f*S(51,66),_=>0
        };
        zoom+=push;
        float pan=c switch{0=>x+38-83*S(125,161)+92*S(195,241),1=>x+159,2=>x+153+70*S(40,90),3=>x+76-57*S(50,121),4=>x*.87f+40,6=>x*.78f+21,_=>x*.45f+35};
        if(c==2)pan-=66*(1-S(20,60));
        camOffset=new Vector2(pan,-73+y*.64f+push*21);
        camOffset+=new Vector2(MathF.Sin(Frame*2.4f),MathF.Cos(Frame*1.6f))*kick;
        kick*=.78f;
    }
    void Volley(Player p){
        p.controlLeft=p.controlRight=p.controlUp=p.controlDown=p.controlJump=p.controlMount=false;
        if(Frame<0){Aim(p,At(0,-20));return;}
        int b=Beat,c=Cut;
        float x=p.Center.X-origin.X;
        void Walk(float goal){
            float e=goal-x-p.velocity.X*4;
            p.controlLeft=e < -9;p.controlRight=e>9;
        }
        var mob=Main.npc.Where(n=>n.active&&!n.friendly&&n.ModNPC!=null&&n.Center.X>p.Center.X+24).OrderBy(n=>n.DistanceSQ(p.Center)).FirstOrDefault();
        Vector2 aim=mob?.Center??p.Center+Vector2.UnitX*280;
        bool live=false,alt=false;
        if(c==0){
            Walk(b<131?216:b<213?-72:204);
            bool back=b>=142&&b<217;
            aim=p.Center+new Vector2(back?-145:145,b%42<20?-22:13);
            alt=b>=83&&b<131;
            live=b>=9&&b<289&&(b<62||b>=137);
        }else if(c==1){
            Walk(b<92?-135:b<176?-295:-66);
            p.controlJump=b>=107&&b<121;
            alt=b>4&&b<283&&b%38<26;
        }else if(c==2){
            if(b>120)Walk(b<215?-186:-55);
            aim=p.Center+new Vector2(430,6);
            alt=b is 62 or 148 or 232;
        }else if(c==3){
            p.controlJump=b is >=3 and <19 or >=28 and <45;
            if(b<51)Walk(-85);
            aim=p.Center+new Vector2(b>=95&&b<180?-117:117,10);
            alt=b==53||b==237;live=b>=98&&b<163;
        }else if(c==7)alt=b>=23&&b<69;
        Aim(p,aim,live,alt);
    }
}
