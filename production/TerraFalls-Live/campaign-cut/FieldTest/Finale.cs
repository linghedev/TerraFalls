using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Warhammer40kMod.Common.Chapters;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
namespace FieldTest;
public sealed partial class Lab {
    bool Gods=>take?.StartsWith("gods")==true;
    bool War=>take?.StartsWith("siege")==true;
    bool Ash=>take?.StartsWith("ashes")==true;
    bool Finale=>Gods||War||Ash;
    static readonly BindingFlags privateInstance=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static object InvokeCue(object o,string method,params object[] args)=>o.GetType().GetMethods(privateInstance).Single(m=>m.Name==method&&m.GetParameters().Length==args.Length).Invoke(o,args);
    static void SetCue(object o,string key,object value)=>o.GetType().GetField(key,privateInstance).SetValue(o,value);
    static float Ease(int time,int a,int b){float t=Math.Clamp((time-a)/(float)(b-a),0,1);return t*t*(3-2*t);}
    int God=>Frame<720?0:Frame<1440?1:Frame<2220?2:3;
    int Local=>Frame-(God switch{0=>0,1=>720,2=>1440,_=>2220});
    NPC Chief=>Main.npc.FirstOrDefault(n=>n.active&&n.boss&&n.ModNPC!=null);
    NPC Core=>Main.npc.FirstOrDefault(n=>n.active&&n.ModNPC?.Name is "OrchardHeartPod" or "VelvetResonatorNpc");
    static T Module<T>() where T:ModSystem=>ModContent.GetInstance<T>();
    Expedition Encounter(int index)=>index switch{0=>Module<BrassExpedition>(),1=>Module<OrchardSystem>(),2=>Module<RefractionSystem>(),_=>Module<VelvetSystem>()};
    void BuildFinale(){
        BuildBastion();
        Place(Pilot);
        Pilot.ConsumedLifeFruit=20;
        Pilot.statLifeMax=Pilot.statLife=500;
        Pilot.inventory[4]=Thing("OverchargeCore");
        Pilot.inventory[5]=Thing("PlasmaGun");
        Pilot.inventory[5].damage*=9;
        typeof(ChapterWorld).GetProperty("Victories").SetValue(ChapterWorld.World,(byte)3);
        Pilot.inventory[1].damage*=3;
        // Only in the separate ticketed test world, never persisted to a player's world.
        typeof(Conquest).GetField("Records",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,uint.MaxValue);
    }
    void ClearSet(){
        foreach(var n in Main.ActiveNPCs)n.active=false;
        foreach(var p in Main.ActiveProjectiles)p.active=false;
        foreach(var d in Main.dust)if(d!=null)d.active=false;
        var a=Pilot; a.itemAnimation=a.itemTime=a.reuseDelay=a.altFunctionUse=0;
        a.heldProj=-1;a.releaseUseItem=true;a.direction=1;
        Place(a);kick=0;
    }
    void FinaleTake(){
        Main.dayTime=false;Main.time=14200;Main.raining=false;Main.GameZoomTarget=1;Main.hideUI=false;Main.mapStyle=0;
        foreach(var t in Main.combatText)if(t!=null)t.active=false;
        var a=Pilot;
        a.statLife=a.statLifeMax2;a.immune=true;a.immuneTime=6;a.immuneNoBlink=true;
        if(Gods) Pantheon();else Front();
        foreach(var n in Main.ActiveNPCs)Lighting.AddLight(n.Center,1.17f,1.01f,.99f);
        Lighting.AddLight(a.Center,1.7f,1.7f,1.72f);
        for(int i=-22;i<=22;i++)Lighting.AddLight(At(i*48,8),.55f,.43f,.49f);
        camOffset+=new Vector2(MathF.Sin(Frame*2.4f),MathF.Cos(Frame*1.6f))*kick;kick*=.81f;
        if(Frame%20==0){
            var n=Chief;
            Record("scene",new{Frame,x=(int)(a.Center.X-origin.X),y=(int)(a.Bottom.Y-origin.Y),mt=a.mount.Active,boss=n?.ModNPC?.Name,bx=n?.Center.X-origin.X,by=n?.Center.Y-origin.Y,n?.life,core=Core?.life,st=Gods?Encounter(God).IsBattle:false,beam=Module<RefractionSystem>().State.SkyBeamTick,breach=Module<RefractionSystem>().State.BreachTick});
        }
    }
    void Pantheon(){
        int g=God,t=Local;
        var sys=Encounter(g);
        var a=Pilot;
        if(t==0){
            if(g>0)Encounter(g-1).ClearWorld();
            ClearSet();
            a.selectedItem=g==0?3:1;
            sys.Handle(a,0,0,origin);
            Record("reveal",new{g,sys.IsBattle,clean=Conquest.Clean(a),busy=Conquest.Busy});
            Place(a,-188);
        }
        if(t>=0&&t<196)for(int i=0;i<2;i++){
            if(g==3)sys.PostUpdateWorld();else sys.PostUpdateEverything();
        }
        if(g==0){
            if(t==239)sys.Handle(a,1,0,origin);
            if(t==318)InvokeCue(sys,"OnBossPhaseReached",BrassPhase.Phase4FinalStand);
            if(t==494)InvokeCue(sys,"TriggerAlliedBroadside",a);
            if(t==573&&Chief is NPC foe)InvokeCue(sys,"NotifyClashDeflected",a,foe.Center,35,true);
        }else if(g==1){
            if(t==265)InvokeCue(sys,"RequestPhaseTransition",(byte)4);
            if(t==312)InvokeCue(sys,"CompletePhaseTransition");
            if(t==349)a.selectedItem=5;
            if(t==421)for(int j=-3;j<=3;j++)InvokeCue(sys,"SpawnSkyColumn",origin.X+143f*j);
        }else if(g==2){
            if(t==261){InvokeCue(sys,"RequestPhaseAdvance",RefractionStage.Phase3);SetCue(sys,"_skyBeamCooldown",24);}
            if(t==470){a.selectedItem=2;}
        }else{
            if(t==236)InvokeCue(sys,"EnterPhase",VelvetPhase.Phase2);
            if(t==259||t==417)SetCue(sys,"_resonatorTimer",359);
            if(t==246){a.inventory[5].damage*=3;a.selectedItem=5;}
            if(t==562)InvokeCue(sys,"EnterPhase",VelvetPhase.Phase3);
            if(t==576)a.selectedItem=1;
            if(t is 241 or 467 or 563 or 647)InvokeCue(sys,"SpawnPulseWave",Chief?.Center??At(0,-150),660f,.5f,.32f,false,20);
        }
        var v=(Chief?.Center??At(0,-184))-origin;
        float x=a.Center.X-origin.X,y=a.Bottom.Y-origin.Y;
        float e=Ease(t,92,212),w=Ease(t,410,520),z=Ease(t,577,686);
        zoom=1.06f+.23f*Ease(t,0,149)+.62f*e-.41f*w+.48f*z;
        if(g==0)zoom+=.8f*z;
        if(g==2)zoom-=.28f*Ease(t,290,395);
        if(g==3)zoom-=.19f*e;
        camOffset=Vector2.Lerp(new Vector2(0,-294+104*Ease(t,0,165)),new Vector2((x+v.X)*.46f,(y+v.Y)*.48f-44),e);
        if(t==0||t==182)kick=5;
        if(g==1)camOffset.Y=Math.Clamp(camOffset.Y,-235,-86);
        if(g==3)camOffset.Y=Math.Clamp(camOffset.Y,-258,-75);
        if(g==2&&t==553)kick=11;
        if(g==3&&t==571)kick=9;
    }
    void WalkTo(Player p,float dx){
        float e=dx-(p.Center.X-origin.X)-p.velocity.X*4;p.controlLeft=e< -9;p.controlRight=e>9;
    }
    void FinaleInput(Player p){
        p.controlLeft=p.controlRight=p.controlUp=p.controlDown=p.controlJump=p.controlMount=false;
        if(!Gods){FrontInput(p);return;}
        int g=God,t=Local;
        var boss=Chief;
        float goal=-188;
        bool fire=false,alt=false;
        if(g==0){
            goal=t<194?-188:t<280?-321:t<398?74:t<490?-165:(boss?.Center.X-origin.X??0)-32;
            p.controlJump=t is >=199 and <213 or >=295 and <308 or >=522 and <538 or >=544 and <560;
            alt=t is 253 or 563; fire=t is >=346 and <439 or >=598;
        }else if(g==1){
            goal=t<168?-188:t<268?-342:t<388?-70:t<540?-328:115;
            p.controlJump=t is >=238 and <251 or >=498 and <513 or >=520 and <535;
            fire=t is >=191 and <312 or >=351;
        }else if(g==2){
            goal=t<180?-188:t<371?69:t<574?-280:24;
            p.controlJump=t is >=195 and <209 or >=586 and <601;
            fire=t is >=190 and <375 or >=700;
            alt=t is 571 or 672;
        }else{
            goal=t<197?-188:t<325?-345:t<476?116:t<570?-251:81;
            p.controlJump=t is >=174 and <187 or >=320 and <333 or >=339 and <351 or >=505 and <519 or >=643 and <658;
            fire=t is >=210 and <231 or >=260 and <560 or >=582;
        }
        WalkTo(p,goal);
        Aim(p,Core?.Center??boss?.Center??At(0,-145),fire,alt);
    }
    void FinaleArt(SpriteBatch b){if(!Gods)FrontArt(b);else GodArt(b);}
    void FinaleShot(Projectile p){if(p.ModProjectile.Name is "ThunderImpact" or "BrassBroadsideShell")kick=7;}
    partial void Front();
    partial void FrontInput(Player p);
    partial void FrontArt(SpriteBatch b);
}
