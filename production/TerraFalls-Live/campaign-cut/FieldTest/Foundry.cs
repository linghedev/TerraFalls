using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
namespace FieldTest;
public sealed partial class Lab
{
    // Crowd movement and player input use real frames. Only the practice omen accelerates.
    int Frame => ticks-150;
    int T => Frame + Math.Clamp((Frame-448)*3,0,240);
    void Block(int x,int y,int id) => Main.tile[ox+x,oy+y].ResetToType((ushort)id);
    void Wall(int x,int y,int id) => Main.tile[ox+x,oy+y].WallType=(ushort)id;
    void Box(int l,int r,int top,int low,int id){for(int x=l;x<=r;x++)for(int y=top;y<=low;y++)Block(x,y,id);}
    void Prop(int x,int y,int id,int style=0)=>WorldGen.PlaceTile(ox+x,oy+y,id,true,true,style:style);
    const int brick=TileID.GrayBrick, gold=TileID.GoldBrick, timber=TileID.RichMahogany, steel=TileID.TinBrick;
    void Floor(int l,int r,int y){
        Box(l,r,y,y,brick);Box(l,r,y+1,y+1,timber);
        for(int i=l;i<=r;i+=6)Block(i,y+1,gold);
    }
    void Room(int l,int r,int y,int h){
        Floor(l-1,r+1,y);
        for(int x=l;x<=r;x++){
            for(int b=1;b<h;b++){
                int d=Math.Min(x-l,r-x);int arch=Math.Abs((x-l)%8-4);
                Wall(x,y-b,b<h-1&&b>=3&&arch<=2&&b<=h-2-arch/2?WallID.Glass:WallID.Wood);
                if(arch==4||x==r)Wall(x,y-b,WallID.GrayBrick);
                if(d==0&&b>3)Block(x,y-b,timber);
                if(d<3 && b==h-1-d)Block(x,y-b,timber);
            }
        }
    }
    void Spire(int cx,int baseY,int r){
        for(int j=0;j<=r+1;j++){
            int w=r-j; if(w<0)w=0;
            Box(cx-w,cx+w,baseY-j,baseY-j, j==0?brick:timber);
            if(j%3==0){Block(cx-w,baseY-j,gold);Block(cx+w,baseY-j,gold);}
        }
        Box(cx,cx,baseY-r-5,baseY-r-1,gold);
        Box(cx-1,cx+1,baseY-r-4,baseY-r-4,gold);
    }
    void Wing(int side){
        int cx=side*43;
        Room(cx-16,cx+16,0,11);Room(cx-16,cx+16,-10,11);
        Floor(cx-17,cx+17,-20);
        Room(cx-8,cx+8,-20,10);
        Floor(cx-9,cx+9,-29);
        Spire(cx,-30,10);
        foreach(int d in new[]{-13,13}){
            Room(cx+d-3,cx+d+3,-20,7);
            Spire(cx+d,-27,5);
        }
        for(int j=-16;j<=16;j+=8){
            int x=cx+j;
            for(int h=0;h<2;h++){
                int y=-10*h;
                Box(x,x,y-8,y-4,TileID.WoodenBeam);
                Block(x,y-9,gold);
            }
        }
    }
    readonly List<(int x,int y)> lamps=new();
    void Lamp(int x,int y,int style=0){Prop(x,y,TileID.Torches,style);lamps.Add((x,y));}
    void Fit(int cx){
        for(int h=0;h<2;h++){
            int y=-10*h;
            for(int i=-14;i<17;i+=8)Lamp(cx+i,y-5,h);
            for(int i=-12;i<15;i+=8)Prop(cx+i,y-8,TileID.Chandeliers);
        }
        Lamp(cx-6,-24);Lamp(cx+6,-24);
        Prop(cx,-21,TileID.GrandfatherClocks);
        Prop(cx-11,-11,TileID.Bookcases);Prop(cx+11,-11,TileID.Bookcases);
        Prop(cx-4,-11,TileID.Tables);Prop(cx+4,-11,TileID.Loom);
        Prop(cx-11,-1,TileID.Hellforge);Prop(cx-4,-1,TileID.Sawmill);Prop(cx+3,-1,TileID.Anvils);Prop(cx+11,-1,TileID.Furnaces);
        foreach(int d in new[]{-13,13})Lamp(cx+d,-23);
    }
    void Stage(){
        for(int x=-103;x<=103;x++)for(int y=-75;y<47;y++){
            Main.tile[ox+x,oy+y].ClearEverything();
            if(y>=28)Block(x,y,brick);
        }
        for(int x=-85;x<=85;x++){
            Wall(x,-1,WallID.IronFence);Wall(x,-2,WallID.IronFence);
            for(int j=2;j<28;j++){
                int m=Math.Abs(x+600)%20;int dist=Math.Min(m,20-m);
                Wall(x,j,dist<=1?WallID.GrayBrick:dist is 3 or 17?WallID.Wood:WallID.GrayBrick);
                if(j<9&&dist>3&&j>2+Math.Max(0,8-dist)/2)Wall(x,j,WallID.Glass);
                // Keep the pier above the lintel. The lower four tiles are a walkable archway.
                bool doorway = j is >=7 and <=10 or >=18 and <=21;
                if(!doorway && (dist<=1||j<7-dist||j>25+dist))Block(x,j,dist==0?steel:brick);
            }
        }
        Floor(-85,85,0);Floor(-85,85,11);Floor(-85,85,22);
        Wing(-1);Wing(1);
        for(int x=-82;x<=82;x++)for(int y=-49;y<=31;y++){
            WorldGen.SquareTileFrame(ox+x,oy+y);WorldGen.SquareWallFrame(ox+x,oy+y);
        }
        Fit(-43);Fit(43);
        for(int x=-70;x<80;x+=20){
            for(int h=0;h<2;h++){
                int y=11+11*h;
                Lamp(x-5,y-4,h==0?0:1);Lamp(x+5,y-4,h==0?0:1);
                Prop(x-5,y-1,h==0?TileID.Hellforge:TileID.Sawmill);
                Prop(x+4,y-1,h==0?TileID.Anvils:TileID.MythrilAnvil);
                if(h==1)Prop(x,y-1,TileID.Furnaces);
            }
        }
    }
    readonly List<(NPC n,int x,int y,int span)> people=new();
    void Person(int id,int x,int y,int span){
        int k=NPC.NewNPC(new EntitySource_Misc("FoundryCrew"),ox*16+8+x*16,(oy+y)*16-1,id);
        if(k>=Main.maxNPCs)return;
        NPC n=Main.npc[k];n.dontTakeDamage=true;n.homeless=false;n.homeTileX=ox+x;n.homeTileY=oy+y-1;
        people.Add((n,x,y,span));
    }
    void Crew(){
        foreach(var n in Main.ActiveNPCs)if(n.townNPC)n.active=false;
        int[] ids={NPCID.Mechanic,NPCID.GoblinTinkerer,NPCID.ArmsDealer,NPCID.Pirate,NPCID.Steampunker,NPCID.Guide,NPCID.Merchant,NPCID.Demolitionist,NPCID.Painter,NPCID.DyeTrader,NPCID.Cyborg,NPCID.Nurse,NPCID.Clothier,NPCID.Wizard,NPCID.Dryad,NPCID.Angler};
        int i=0;
        foreach(int y in new[]{0,-10})foreach(int x in new[]{-52,-36,36,52})Person(ids[i++],x,y,5);
        foreach(int x in new[]{-43,43})Person(ids[i++],x,-20,5);
        foreach(int x in new[]{-50,-30,-10,10,30,50}){int which=ids[i++];Person(take=="refuge1" && x==10?NPCID.Painter:which,x,11,6);}
        for(int j=0;j<6;j++)Person(ids[j],-50+20*j,22,6);
        Person(NPCID.TravellingMerchant,-12,0,9);Person(NPCID.SkeletonMerchant,11,0,10);
        int[] street={NPCID.Merchant,NPCID.Painter,NPCID.Guide,NPCID.Nurse,NPCID.DyeTrader,NPCID.Clothier};
        for(int j=0;j<6;j++)Person(street[j],new[]{-24,-17,-6,5,18,25}[j],0,3);
    }
    // A single outbound route per worker. Suppress vanilla home-seeking only
    // during evacuation, while leaving collision and the walk cycle to Terraria.
    readonly Dictionary<NPC,(int side,int start,float speed)> exits=new();
    int escaped;
    readonly Dictionary<NPC,(int side,int start,float speed,int turn)> crowd=new();
    void Scatter(NPC n,int x,int y,int start){
        int seed=n.whoAmI;
        int side=x<0?-1:1;
        if(y==0 && Math.Abs(x)<27 && seed%3==1)side=-side;
        if(take is "seal2" or "seal3" && y==0)side=x<13?-1:1;
        int turn=y==0 && seed%3!=0?16+seed*13%24:0;
        crowd[n]=(side,start,4.1f+(seed*7%11)*.22f,turn);
    }
    internal bool Evacuating(NPC n){
        if(!Running)return false;
        if(crowd.TryGetValue(n,out var cue) && Frame>=cue.start){
            int age=Frame-cue.start;
            if(age==0)Record("alarm",new{Frame,n.whoAmI,cue.turn});
            if(Math.Abs(n.Center.X-origin.X)>1040){
                n.active=false;
                crowd.Remove(n);
                return true;
            }
            bool reverse=age<cue.turn;
            int side=reverse?-cue.side:cue.side;
            // Stagger the start, wrong turns and jumps at the shock wave.
            if(age==2 && n.whoAmI%3==0 && n.velocity.Y==0)n.velocity.Y=-3.1f;
            if(Frame==529+n.whoAmI%9 && n.velocity.Y==0)n.velocity.Y=-4.4f;
            float speed=age<5 || (cue.turn!=0 && Math.Abs(age-cue.turn)<3)?0:cue.speed;
            n.direction=n.spriteDirection=side;
            n.velocity.X=side*speed;
            return true;
        }
        if(!exits.TryGetValue(n,out var route) || Frame<route.start)return false;
        if(Frame==route.start)Record("alarm",new{Frame,n.whoAmI,turn=0});
        float x=n.Center.X-origin.X;
        if(x*route.side>1056){
            Record("leftGate",new{T,n.whoAmI,x,y=n.Bottom.Y-origin.Y});
            n.active=false;
            exits.Remove(n);
            escaped++;
            return true;
        }
        n.direction=n.spriteDirection=route.side;
        n.velocity.X=route.side*route.speed;
        return true;
    }
    void Setup(){
        ox=Main.spawnTileX+142;oy=(int)Main.worldSurface-38;
        Require(WorldGen.InWorld(ox,oy,112),"field out of range");
        origin=new Vector2(ox*16+8,oy*16);camOffset=new Vector2(0,-185);
        Stage();Place(Pilot,-295);Crew();Patrol();
        foreach(var (worker,x,y,_) in people)if(y>0)
            exits.Add(worker,(Math.Sign(x),444+(y==22?9:0)+(worker.whoAmI*7%25),4.85f+(worker.whoAmI%5)*.21f));
            else Scatter(worker,x,y,438+worker.whoAmI*11%23);
        if(take=="refuge1"){
            foreach(var (worker,x,y,_) in people){
                if(x==10 && y==11) exits[worker]=(1,466,4.85f);
            }
        }
        Pilot.ConsumedLifeCrystals=15;Pilot.statLifeMax=Pilot.statLife=400;
        Pilot.inventory[0]=Thing("Bolter");Pilot.inventory[1]=Thing("PlasmaGun");Pilot.inventory[54]=Thing("BoltRound",999);
        Pilot.inventory[2]=Thing("Chainsword");Pilot.inventory[3]=Thing("Eviscerator");
        Pilot.inventory[4]=Thing("OverchargeCore");
        Pilot.selectedItem=0;if (!take.StartsWith("seal")) Armor(Pilot);Pilot.direction=1;
        Record("built",new{ox,oy,crew=people.Count});
    }
    void RunTake(){
        Main.hideUI=false;Main.GameZoomTarget=1;Main.mapStyle=0;Main.dayTime=false;Main.time=9800;
        Main.raining=true;Main.rainTime=2800;Main.maxRaining=.48f;Main.windSpeedCurrent=.25f;
        Hazard(); Coverage();
        if(T==333)Command("deluge");
        if(T==20)Command("god");
        if(Frame is >448 and <=528){
            var story=ChapterWorld.World;
            Require(story.Scene.Practice && story.Scene.Phase==Act.Omen,"Lost practice scene");
            for(int i=0;i<3;i++)story.PostUpdateEverything();
        }
        if(take!="seal3" && Frame is >=492 and <630 && Frame%13==0 && (take!="seal2" || Frame<548)){
            int x=take=="seal2"?-26:Frame%3==0?26:-26;
            int before=people.Count;
            Person((Frame/13%4) switch {0=>NPCID.Merchant,1=>NPCID.ArmsDealer,2=>NPCID.Nurse,_=>NPCID.Guide},x,0,7);
            if(people.Count>before)crowd[people[^1].n]=(-Math.Sign(x),Frame,5.7f+Frame%3*.28f,0);
        }
        foreach(var (x,y) in lamps)
            Lighting.AddLight(At(x*16,y*16),y>=14?.25f:1.13f,y>=14?.71f:.63f,y>=14?1.25f:.25f);
        foreach(var (n,x,y,span) in people){
            if(!n.active)continue;
            n.timeLeft=750;
            int sign=(Frame/95+n.whoAmI)%2==0?1:-1;

            float dest=origin.X+x*16+span*sign*15;

            if((y>0 && exits.TryGetValue(n,out var route) && Frame>=route.start) || (crowd.TryGetValue(n,out var path) && Frame>=path.start)){
                Lighting.AddLight(n.Center,.62f,.48f,.31f);
                continue;
            }
            n.velocity.X=Math.Clamp((dest-n.Center.X)*.13f,-1.36f,1.36f);
            n.direction=n.velocity.X<0?-1:1;
            Lighting.AddLight(n.Center,.61f,.49f,.38f);
        }
        Lighting.AddLight(Pilot.Center,1.04f,1.13f,1.3f);
        foreach(var n in Main.ActiveNPCs)if(n.ModNPC!=null)Lighting.AddLight(n.Center,.91f,.53f,.36f);
        if(Frame%5==0)Record("blocking",new{T,Frame,x=Pilot.Bottom.X-origin.X,y=Pilot.Bottom.Y-origin.Y,
            vx=Pilot.velocity.X,vy=Pilot.velocity.Y,escaped,lower=exits.Count,dir=Pilot.direction});
        if(Frame%60==0){Observe();var c=ChapterWorld.World.Scene;Record("chapter",new{phase=c.Phase.ToString(),c.Tick,staff=people.Count(a=>a.n.active)});}
    }
    void Cue(Player p){
        p.controlJump=p.controlLeft=p.controlRight=p.controlUp=p.controlDown=p.controlMount=false;
        // Cross the bridge, dodge the first strike, then meet the vanguard.
        float x=p.Center.X-origin.X;
        float target=Frame<500 ? (Frame<381?0:Frame<450?250:-110) : T switch{
            <809=>299,
            <926=>-59, <1040=>258, <1170=>-98, <1305=>169, <1420=>-111, _=>112
        };
        float error=target-x-p.velocity.X*4;
        p.controlLeft=error < -9;
        p.controlRight=error > 9;
        // Two distinct jump presses trigger the equipped armour's jump jets.
        int launch=T switch{
            <809=>454, <927=>814, <1040=>936, <1170=>1060,
            <1305=>1207, <1420=>1323, _=>1432
        };
        int phase=(T<809?Frame:T)-launch;
        p.controlJump=phase is >=0 and <16 || (phase is >=25 and <47);
        if(take.StartsWith("seal") && Frame<681){
            if(Frame>=492) {
                p.controlLeft=false;
                p.controlRight=Frame<580 || Frame>631;
                p.controlJump=Frame>=648 && Frame<666;
            }
            Aim(p,p.Center+Vector2.UnitX*175,Frame>648);
            return;
        }
        Fight(p);
    }
}
