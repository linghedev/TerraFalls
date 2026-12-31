using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Chapters;
namespace FieldTest;
public sealed partial class Lab {
    bool Swarm=>take?.StartsWith("swarm",StringComparison.Ordinal)==true;
    NPC Tyrant=>ChapterWorld.World.Scene is {Phase:Act.Duel,BossIndex:>=0} s?Main.npc[s.BossIndex]:null;
    void BuildHive(){
        BuildBastion();
        for(int x=-84;x<=84;x++){
            for(int y=-2;y<33;y++){
                Main.tile[ox+x,oy+y].ClearEverything();
                if(y<0)continue;
                int r=(x*17+19*y+2390)%37;
                float scar=MathF.Sin(.32f*x-.46f*y)+.64f*MathF.Sin(.78f*x+.4f*y);
                Block(x,y, y==0?TileID.Ash: scar>1.21f?TileID.Crimtane:scar>.64f?TileID.FleshBlock: r<16?TileID.Ebonstone:TileID.Crimstone);
            }
        }
        for(int x=-83;x<84;x++)for(int y=0;y<30;y++)WorldGen.SquareTileFrame(ox+x,oy+y);
        Place(Pilot);
        Pilot.selectedItem=1;
    }
    void BroodWave(int x,int count,int spacing){
        for(int j=0;j<count;j++)Cast(j%7==5?"TyranidWarrior":j%4==3?"Termagant":"TyranidHormagaunt",x+spacing*j);
    }
    void Invade(){
        Main.hideUI=Frame>=945;Main.GameZoomTarget=1;Main.mapStyle=0;
        Main.dayTime=false;Main.time=10300;Main.raining=false;
        foreach(var text in Main.combatText)if(text!=null)text.active=false;
        int f=Frame;
        var w=ChapterWorld.World;
        var a=Pilot;
        if(f==-106)Command("god");
        if(f==-59)Command("brood");
        if(f==295){
            Require(w.Scene is {Story:Chapter.Brood, Practice:true,Phase:Act.Omen},"missing practice brood");
            typeof(ChapterWorld).GetMethod("Enter",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,new object[]{Act.Descent});
        }
        if((f>=55&&f<295)||(f>=301&&f<398))w.PostUpdateEverything();
        if(f==519){BroodWave(337,13,46);BroodWave(-722,6,-50);}
        if(f is 608 or 721 or 814){BroodWave(340,10,43);BroodWave(-635,7,-44);}
        if(f==903)Command("ride");
        if(f==945)BroodWave(399,9,46);
        if(f>=1200)foreach(var n in Main.ActiveNPCs)if(!n.boss&&!n.friendly)n.active=false;
        if(f==404||f==953)kick=11;
        if(f>=1200&&f<1380&&f%30==0)Record("scan",new{f});
        if(f%10==0){
            var boss=Tyrant;
            Record("bio",new{f,phase=w.Scene.Phase.ToString(),w.Scene.Tick,w.Scene.BossIndex,x=a.Center.X-origin.X,y=a.Bottom.Y-origin.Y,jet=a.GetModPlayer<PowerArmor>().IsJumpJetActive,mt=a.mount.Active,bx=boss?.Center.X-origin.X,by=boss?.Center.Y-origin.Y,boss?.life});
        }
        Lighting.AddLight(a.Center,1.54f,1.62f,1.69f);
        foreach(var n in Main.ActiveNPCs)Lighting.AddLight(n.Center,1.1f,.93f,.96f);
        for(int i=-20;i<=20;i++)Lighting.AddLight(At(i*48,8),.56f,.32f,.63f);
        float S(int l,int h){float t=Math.Clamp((float)(f-l)/(h-l),0,1);return t*t*(3-2*t);}
        float px=a.Center.X-origin.X,py=a.Bottom.Y-origin.Y;
        Vector2 target=(Tyrant?.Center??At(0,-155))-origin;
        if(f<295){
            zoom=1.02f+.32f*S(0,294);
            camOffset=new Vector2(-124+185*S(0,290),-334+100*S(100,294));
        }else if(f<600){
            zoom=2.66f-.96f*S(353,465)+.37f*S(469,572);
            camOffset=new Vector2(px*.39f,-68-96*S(338,438));
        }else if(f<900){
            zoom=2.52f-.78f*S(601,655)+.41f*S(706,754)-.45f*S(761,828);
            camOffset=new Vector2(px+56,-99+py*.49f);
        }else if(f<1200){
            float t=S(974,1070);
            zoom=2.18f+.88f*S(920,974)-1.1f*t;
            camOffset=Vector2.Lerp(new Vector2(px+33,-159+89*S(913,949)),new Vector2(px,-78)*.47f+target*.53f,t);
        }else{
            float u=S(1190,1308)-S(1366,1412)+S(1440,1496);
            zoom=1.89f+.83f*u;
            camOffset=Vector2.Lerp(new Vector2(px,-126)*.49f+target*.51f,target,u);
        }
        camOffset+=new Vector2(MathF.Sin(f*2.4f),MathF.Cos(f*1.6f))*kick;kick*=.8f;
    }
    void Repel(Player p){
        int f=Frame;
        p.controlLeft=p.controlRight=p.controlUp=p.controlDown=p.controlJump=p.controlMount=false;
        float px=p.Center.X-origin.X;
        float goal=f<156?0:f<353?-94:f<606?-294:f<753?40:f<836?-188:-246;
        p.controlLeft=px>goal+11;p.controlRight=px<goal-11;
        p.controlJump=f is >=365 and <378 or >=607 and <621 or >=627 and <644 or >=736 and <751 or >=760 and <777;
        var mob=Main.npc.Where(n=>n.active&&!n.boss&&!n.friendly&&n.ModNPC!=null).OrderBy(n=>n.DistanceSQ(p.Center+new Vector2(101,163))).FirstOrDefault();
        Vector2 aim=(f is >=598 and <891?mob?.Center:null)??Tyrant?.Center??At(174,-76);
        bool fire=f is >=584 and <878 or >=980 and <1197;
        Aim(p,aim,fire,f==1424);
    }
    readonly List<(int f,Vector2 p)> blasts=new();
    void ShellImpact(Projectile p,NPC n){
        if(p.ModProjectile.Name=="SupportRocket")kick=7;
        if(p.ModProjectile.Name=="CannonShell")kick=3;
    }
    void SwarmFX(SpriteBatch b){
        int f=Frame;
        if(Swarm&&f>=0&&f<544)Hail(b);
        if(Swarm&&f>=600&&f<900)Jets(b);
        if(f>=1200&&f<1453&&Tyrant is NPC boss){
            for(int j=0;j<6;j++){
                float t=Math.Clamp((f-1200-30*j)/30f,0,1);
                if(t<=0)continue;
                var e=(MathHelper.TwoPi*j/6+.18f*(1-t)).ToRotationVector2();
                var o=boss.Center+e*(117+95*(1-t)*(1-t));
                Color c=t<1?new Color(255,205,69):new Color(255,59,30);
                for(int s=-1;s<=1;s+=2){
                    Vector2 tip=o+e*11+new Vector2(-e.Y,e.X)*s*12;
                    Bar(b,o,tip,new Color(44,11,25)*t,6);Bar(b,o,tip,c*t,3);
                }
            }
        }
        foreach(var (time,pos) in blasts){
            int age=f-time;
            if(age>49)continue;
            Fireball(b,pos,age,time);
            if(age>=29)continue;
            float t=age/29f,r=165*MathF.Sqrt(t);
            for(int j=0;j<36;j++){
                Vector2 e=(MathHelper.TwoPi*j/36).ToRotationVector2();
                Bar(b,pos+e*r,pos+e.RotatedBy(.18f)*r,new Color(255,117,31,0)*(1-t),9*(1-t));
                Bar(b,pos+e*r*.85f,pos+e*r*(1.1f+.34f*MathF.Sin(17*j)),new Color(255,229,120,0)*(1-t),4*(1-t));
            }
        }
    }
    void Hail(SpriteBatch b){
        // Two bands of escort organisms, then faster foreground sacs shed from their bellies.
        int f=Frame;
        float fade=Math.Clamp((544-f)/157f,0,1);
        var hull=ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Field/Leviathan").Value;
        for(int j=0;j<14;j++){
            float z=.27f+.18f*(j%3);
            float x=(HashAt(j+51)%2250)-675-(f+18)*z*2.6f;
            float y=-361+HashAt(j+30)%224+16*MathF.Sin(f*.035f+j);
            Vector2 pos=At(x,y);
            b.Draw(hull,pos-Main.screenPosition,null,new Color(184,107,169)*(.78f*fade),.06f*MathF.Sin(f*.04f+j),hull.Size()*.5f,z,SpriteEffects.None,0);
        }
        for(int j=0;j<225;j++){
            int birth=HashAt(j+192)%352+22;
            int age=f-birth;
            if(age<0||age>105)continue;
            float z=1+(j%4)*.36f;
            float u=age/(106-11*z);
            Vector2 p=At(HashAt(j+122)%1770-838-u*123,-455+HashAt(j+56)%150);
            p.Y=origin.Y+(p.Y-origin.Y)*(1-u*u);
            if(u>=1){
                float k=(u-1)*6;if(k>1)continue;
                for(int h=-2;h<=2;h++){
                    Vector2 a=new(p.X+k*h*15,origin.Y-(1-k)*k*(69-13*Math.Abs(h)));
                    Bar(b,a,a+Vector2.UnitY*4,new Color(255,58,141,0)*((1-k)*fade),5);
                }
                continue;
            }
            float alpha=fade*Math.Min(1,age/12f);
            var axis=new Vector2(1.6f,-u*8);
            Bar(b,p,p+axis*(4*z),new Color(213,34,159,0)*(.27f*alpha),5*z);
            Bar(b,p,p+axis*(1.9f*z),new Color(251,66,164,0)*(.69f*alpha),2*z);
            Bar(b,p-Vector2.UnitY*4*z,p+Vector2.UnitY*3*z,new Color(49,11,53)*alpha,z*8);
            Bar(b,p-Vector2.UnitY*4*z,p+Vector2.UnitY*2*z,new Color(209,51,136)*alpha,z*5);
            Bar(b,p,p+Vector2.UnitY*2*z,new Color(255,206,144)*alpha,z*3);
        }
    }
    void Jets(SpriteBatch b){
        int t=Frame<717?Frame-627:Frame-760;
        if(t<0||t>37)return;
        float m=MathF.Min(1,(38-t)/19f);
        for(int k=-1;k<=1;k+=2){
            var p=Pilot.Bottom+new Vector2(k*6,-4);
            Vector2 tail=new Vector2(-Pilot.velocity.X*4,53+MathF.Sin(Frame*2)*10)*m;
            Bar(b,p,p+tail,new Color(26,122,255,0)*(.6f*m),13*m);
            Bar(b,p,p+tail*.79f,new Color(64,209,255,0)*m,6*m);
            Bar(b,p,p+tail*.47f,new Color(221,251,255,0)*m,4*m);
        }
    }
    void Fireball(SpriteBatch b,Vector2 pos,int age,int seed){
        // Pixel fire expands from the actual support-pulse spawn points.
        float k=age/50f;
        for(int j=0;j<17;j++){
            float a=HashAt(j+seed)*.31f;
            float lag=(HashAt(seed+121*j)%14);
            float u=Math.Clamp((age-lag)/39f,0,1);if(u<=0||u>=1)continue;
            float scale=1+Math.Clamp((seed-1449)/22f,0,1)*.88f;
            var o=pos+new Vector2(MathF.Cos(a),MathF.Sin(a))*(33+HashAt(j+42)%98)*MathF.Sqrt(u)*scale-Vector2.UnitY*67*u;
            float radius=(22+HashAt(j+8)%37)*MathF.Sin(MathF.Sqrt(u)*MathHelper.Pi)*scale;
            for(int y=-6;y<=6;y++){
                float r=radius*MathF.Sqrt(1-y*y/45f);
                Vector2 mid=o+Vector2.UnitY*y*radius/6;
                float v=MathF.Min(1,(1-u)*2.5f);
                Bar(b,mid-Vector2.UnitX*r,mid+Vector2.UnitX*r,new Color(249,54,11,62)*(.66f*v),radius/6+1);
                if(Math.Abs(y)<5)Bar(b,mid-Vector2.UnitX*r*.68f,mid+Vector2.UnitX*r*.69f,new Color(255,180,38,48)*(.9f*v),radius/6+1);
                if(Math.Abs(y)<3)Bar(b,mid-Vector2.UnitX*r*.47f,mid+Vector2.UnitX*r*.47f,new Color(255,253,211,0)*(.8f*v),radius/6+1);
            }
        }
    }
}
