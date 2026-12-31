using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FieldTest;
public sealed class Sentinel : ModNPC
{
    public override string Texture=>"Warhammer40kMod/Assets/Walkers/Dreadnought";
    public override void SetStaticDefaults(){Main.npcFrameCount[Type]=10;}
    public override void SetDefaults(){
        NPC.width=85;NPC.height=103;NPC.lifeMax=5000;NPC.friendly=true;
        NPC.dontTakeDamage=true;NPC.knockBackResist=0;NPC.aiStyle=-1;NPC.damage=0;
    }
    public override void AI(){
        NPC.timeLeft=600;
        if(NPC.ai[1]==0)NPC.ai[1]=NPC.Center.X;
        float p=NPC.ai[2]+NPC.ai[0]++*.013f;
        NPC.velocity.X=NPC.ai[3]==0?1.32f*MathF.Cos(p):0;
        NPC.spriteDirection=NPC.velocity.X<0?-1:1;
        if(NPC.ai[3]!=0)NPC.spriteDirection=NPC.ai[3]>0?1:-1;
        Lighting.AddLight(NPC.Center,.92f,.81f,.58f);
    }
    public override void FindFrame(int frameHeight){NPC.frame.Y=frameHeight*(NPC.ai[3]!=0?0:(int)(NPC.ai[0]/8)%7);}
}
public sealed partial class Lab
{
    float zoom=1;
    float Ramp(int a,int b){float v=Math.Clamp((T-a)/(float)(b-a),0,1);return v*v*(3-2*v);}
    void Patrol(){
        foreach(int x in new[]{-285,245}){
            int i=NPC.NewNPC(new EntitySource_Misc("FoundryGuard"),(int)origin.X+x,(int)origin.Y-2,ModContent.NPCType<Sentinel>());
            if(i<Main.maxNPCs)Main.npc[i].ai[2]=x>0?3.14f:0;
        }
    }
    static readonly (int t,int x,int y,int r)[] strikes={
        (768,-18,-12,0),(770,-33,-29,7),(785,38,-22,6),(798,-30,-27,5),(819,-39,-32,6),(835,-44,-36,10),
        (852,-35,-22,7),(871,-31,-14,6),(898,-49,-22,5),(922,-27,-10,5),
        (945,30,-25,5),(974,36,-17,4),(1006,-16,5,3),(1037,-37,-8,5),
        (1078,30,-8,4),(1128,-44,-10,5),(1251,-26,-8,3),(1368,46,-31,8),(1457,-31,-15,5)};
    void Hazard(){
        foreach(var text in Main.combatText)if(text!=null)text.active=false;
        // Show the entire skyline, then drift down to street level as the title clears.
        float wide=Ramp(186,392),action=Ramp(956,1032);
        float close=action*(1-Ramp(1358,1420))+Ramp(1430,1497)*.55f;
        zoom=1+close*1.64f;
        var follow=Pilot.Center-origin;
        camOffset=new Vector2(action*follow.X*.80f,
           MathHelper.Lerp(-371,-172,wide)+action*(92+(follow.Y+102)*.51f));
        if(Frame==451)foreach(var n in Main.ActiveNPCs)if(n.ModNPC is Sentinel)n.ai[3]=n.Center.X<origin.X?1:-1;
        foreach(var (t,x,y,r) in strikes){
            int age=T-t;
            if(age<0)continue;
            var center=At(x*16,y*16);
            if(age==0){
                Record("fracture",new{T,x,y,r});
                for(int u=-r;u<=r&&r!=0;u++)for(int v=-r;v<=r;v++){
                    if(u*u+v*v>r*r+Main.rand.Next(-2,3)||y+v is 0 or 1)continue;
                    var tile=Main.tile[ox+x+u,oy+y+v];
                    if(tile.HasTile && Main.rand.NextBool(2))Dust.NewDustPerfect(center+new Vector2(u,v)*16,DustID.Stone,Main.rand.NextVector2Circular(7,8)-Vector2.UnitY*4,0,default,1.8f);
                    tile.ClearEverything();
                }
                for(int u=-r-1;u<=r+1&&r!=0;u++)for(int v=-r-1;v<=r+1;v++){
                    WorldGen.SquareTileFrame(ox+x+u,oy+y+v);WorldGen.SquareWallFrame(ox+x+u,oy+y+v);
                }
                for(int j=0;j<96;j++){
                    var d=Dust.NewDustPerfect(center,j%4==0?DustID.Smoke:DustID.Torch,Main.rand.NextVector2Circular(15,15),0,default,j%4==0?3:2.4f);
                    d.noGravity=j%2==0;
                }
            }
            if(age<31){
                camOffset+=Main.rand.NextVector2Circular(9,8)*(1-age/31f);
                Lighting.AddLight(center,4,2.3f,1.1f);
            }
            if(r>0){
                Vector2 fire=center+new Vector2(Main.rand.Next(-49,49),r*9);
                for(int i=0;i<2;i++){
                    var d=Dust.NewDustPerfect(fire,DustID.Torch,new Vector2(Main.rand.NextFloat(-.8f,2),Main.rand.NextFloat(-6,-2)),0,default,2.8f);
                    d.noGravity=true;
                }
                if(T%4==0)Dust.NewDustPerfect(fire,DustID.Smoke,new Vector2(1,-3),76,default,3).noGravity=true;
                Lighting.AddLight(fire,1.9f,.56f,.12f);
            }
        }
        foreach(int side in new[]{-1,1}){
            for(int j=0;j<5;j++)if(T<790||side==1)
                Lighting.AddLight(At(688*side,-465-38*j),.72f,.42f,.21f);
        }
        for(int j=-50;j<=50;j+=20){
            float v=MathF.Sin(.07f*Math.Min(529,Frame)+j);
            if(Frame<529&&v>.94f)Dust.NewDustPerfect(At(j*16,150),DustID.Torch,Main.rand.NextVector2Circular(4,3)-Vector2.UnitY*2,0,default,1.35f);
        }
    }
    void Bar(SpriteBatch b,Vector2 from,Vector2 to,Color c,float width){
        var d=to-from;b.Draw(TextureAssets.MagicPixel.Value,from-Main.screenPosition,new Rectangle(0,0,1,1),c,d.ToRotation(),new Vector2(0,.5f),new Vector2(d.Length()+1,width),SpriteEffects.None,0);
    }
    void Gear(SpriteBatch b,Vector2 a,float r,float rot){
        Color brass=new(125,81,51),dark=new(42,27,36);
        for(int j=0;j<18;j++){
            Vector2 e=(rot+j*MathHelper.TwoPi/18).ToRotationVector2(),q=(rot+(j+1)*MathHelper.TwoPi/18).ToRotationVector2();
            Bar(b,a+e*r,a+q*r,dark,11);Bar(b,a+e*r,a+q*r,brass,6);
            Bar(b,a+e*r,a+e*(r+7),brass,6);
            if(j%3==0){Bar(b,a,a+e*r,dark,9);Bar(b,a,a+e*r,brass,4);}
        }
        Bar(b,a-new Vector2(7,0),a+new Vector2(7,0),Color.Goldenrod,14);
    }
    // The chapter paints its railings over the regular town-NPC layer.
    // Replay the live walk frame on the near side of that railing.
    void NearStreet(SpriteBatch b){
        if(Frame<333 || Frame>854)return;
        foreach(var (n,x,y,_) in people){
            if(!n.active)continue;
            int start;
            if(crowd.TryGetValue(n,out var path))start=path.start;
            else if(exits.TryGetValue(n,out var route))start=route.start;
            else continue;
            int age=Frame-start;
            Vector2 foot=n.Bottom-Main.screenPosition;
            if(y==0 && Math.Abs(n.Center.X-origin.X)<449 && n.frame.Height>0){
                var atlas=TextureAssets.Npc[n.type].Value;
                var flip=n.spriteDirection==1?SpriteEffects.FlipHorizontally:SpriteEffects.None;
                Color light=age<0?new Color(178,169,187):new Color(255,234,212);
                b.Draw(atlas,foot+new Vector2(0,n.gfxOffY+2),n.frame,light,0,
                    new Vector2(n.frame.Width*.5f,n.frame.Height),n.scale,flip,0);
            }
            if(age<0 || age>28 || n.whoAmI%4!=1 || start>490)continue;
            var top=n.Top-Vector2.UnitY*(12+MathF.Sin(age*.112f)*7);
            for(int pass=0;pass<2;pass++){
                Color c=pass==0?new Color(27,13,23):new Color(255,220,105);
                int d=pass==0?3:0;
                Bar(b,top-new Vector2(0,22+d),top-new Vector2(0,8-d),c,6+d*2);
                Bar(b,top-new Vector2(3+d,0),top+new Vector2(2+d,0),c,5+d*2);
            }
        }
    }
    public override void PostDrawTiles(){
        if(!Running||ticks<10)return;
        var b=Main.spriteBatch;
        b.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,RasterizerState.CullNone,null,Main.GameViewMatrix.TransformationMatrix);
        if(Finale){FinaleArt(b);b.End();return;}
        if(Swarm){SwarmFX(b);b.End();return;}
        if(Armaments){
            if(Cut==2)Coil(b);
            if(Frame-arc>=0&&Frame-arc<30)Fork(b);
            if(Cut==6)Aftershock(b);
            b.End();return;
        }
        float time=Math.Min(Frame,529);
        for(int j=-50;j<=50;j+=20){
            Vector2 a=At(j*16,83);
            Gear(b,a-new Vector2(53,4),32,time*.024f+j);
            Gear(b,a+new Vector2(54,1),29,-time*.024f-j);
            Vector2 tip=a+Vector2.UnitY*(37+22*MathF.Sin(time*.07f+j));
            Bar(b,a-Vector2.UnitY*50,tip,new Color(41,31,41),25);
            Bar(b,a-Vector2.UnitY*50,tip,new Color(111,104,97),14);
            Bar(b,tip-Vector2.UnitX*23,tip+Vector2.UnitX*23,new Color(57,38,45),22);
            Bar(b,a-Vector2.UnitY*50-Vector2.UnitX*6,tip-Vector2.UnitX*6,new Color(185,163,114),3);
            for(int k=-1;k<=1;k+=2){
                Vector2 v=a+new Vector2(k*24,-37);
                Bar(b,v,v+Vector2.UnitY*37,new Color(55,38,41),9);
                Bar(b,v,v+Vector2.UnitY*34,new Color(144,95,51),3);
            }
            Bar(b,tip-Vector2.UnitX*21,tip+Vector2.UnitX*21,new Color(210,148,71),9);
        }
        var flag=ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Field/Standard").Value;
        foreach(int side in new[]{-1,1})foreach(int j in new[]{28,58,36,50}){
            if(side<0&&T>794&&j<51||side>0&&j==28&&T>930)continue;
            b.Draw(flag,At(side*j*16,-305)-Main.screenPosition,null,Color.White,.035f*MathF.Sin(Frame*.076f+j),new Vector2(18,0),1.23f,SpriteEffects.None,0);
        }
        var ship=ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Field/ThunderWing").Value;
        if(Frame<485)for(int i=0;i<3;i++){
            var a=At(-1280+(Frame-242)*11.2f-i*156,-326+i*49+18*MathF.Sin(Frame*.025f+i));
            Bar(b,a-new Vector2(140,1),a-new Vector2(40,1),new Color(49,140,241,0),5);
            b.Draw(ship,a-Main.screenPosition,null,Color.White,0,ship.Size()*.5f,1-i*.08f,SpriteEffects.None,0);
        }
        foreach(var (t,x,y,r) in strikes){
            int age=T-t;
            var a=At(x*16,y*16);
            if(age>=-12&&age<6&&r>0){
                Vector2 to=At(x*11,-830);
                for(int i=0;i<15;i++){
                    var v=Vector2.Lerp(a,to,i/15f)+Vector2.UnitX*MathF.Sin(i*8+T)*22;
                    var u=Vector2.Lerp(a,to,(i+1)/15f)+Vector2.UnitX*MathF.Sin((i+1)*8+T)*22;
                    Bar(b,v,u,new Color(163,62,235,0),13);Bar(b,v,u,Color.AntiqueWhite,4);
                }
            }
            if(age<0||r==0)continue;
            if(age<23)for(int j=0;j<20;j++){
                var d=(j*2.4f).ToRotationVector2();float k=age/23f;
                Bar(b,a+d*(k*113),a+d*(k*113+88*(1-k)),new Color(255,160,42,0)*(1-k),19*(1-k));
            }
            Warhammer40kMod.Common.Chapters.ForgeFire.Draw(b,a+new Vector2(0,r*15+6),r*14+31,120+r*12,age,.96f,t);
        }
        NearStreet(b); Shutter(b);
        b.End();
    }
}
