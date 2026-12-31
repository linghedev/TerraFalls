using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
namespace FieldTest;

public sealed partial class Lab {
    static int HashAt(int id)=> (int)(((uint)id*2654435761u>>13)%7919);
    static readonly Color[] horizons={new(228,63,31),new(232,117,43),new(65,165,189),new(141,88,201),new(87,120,192),new(228,77,30),new(176,25,42),new(40,134,215)};
    void Backdrop(On_Main.orig_DrawNPCs orig, Main self,bool behindTiles){
        if(!behindTiles && Running && ticks>9){if(Finale)FinaleSky(Main.spriteBatch);else BastionArt(Main.spriteBatch);}
        orig(self,behindTiles);
    }
    void BastionArt(SpriteBatch b){
        int c=Cut,t=Beat;
        if(c>7)return;
        var horizon=horizons[c];
        Color ash=new(22,16,32), coal=new(13,12,26),slate=new(48,41,58);
        Color light=Color.Lerp(horizon,Color.White,.48f);
        Vector2 mid=origin-Main.screenPosition;
        int x0=(int)MathF.Round(mid.X),y0=(int)MathF.Round(mid.Y);
        void Rect(int x,int y,int w,int h,Color col){
            if(w<=0||h<=0)return;
            b.Draw(TextureAssets.MagicPixel.Value,new Rectangle(x+x0,y+y0,w,h),col);
        }
        void Sprite(string name,int x,int y,float size,Color tint){
            var tex=ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Field/"+name).Value;
            b.Draw(tex,mid+new Vector2(x,y),null,tint,0,tex.Size()*.5f,size,SpriteEffects.None,0);
        }
        int pan=(int)camOffset.X;
        int center=pan*7/10+(c==2?140:c==1?-228:0);
        int left=pan-530;
        for(int i=0;i<80;i++){
            float v=Math.Clamp((i-28)/46f,0,1);
            Rect(left,-640+i*8,1060,8,Color.Lerp(coal,horizon,v*v*.86f));
        }
        for(int i=0;i<95;i++){
            int h=HashAt(i+400);
            Rect(left+h%1040,-80-h%340,2+(h%5==0?2:0),2,light*.67f);
        }
        // Occulted sun over the spires. The skyline slides more slowly than the deck.
        int radius=c==3?94:c==2?105:c==1?22:57;
        int sy=c==3?-196:-154;
        for(int j=-radius;j<=radius;j+=2){
            int w=2*(int)(Math.Sqrt(radius*radius-j*j)*.5);
            Rect(center-w-8,sy+j,2*w+16,2,horizon*.28f);
            Rect(center-w,sy+j,2*w,2,Color.Lerp(light,horizon,(j+radius)/(2f*radius)));
            if(c is 0 or 3 or 6 && w>9)Rect(center-w+5,sy+j-6,2*w-10,2,ash);
        }
        if(c==2){
            // Ringed moon over the plasma range.
            for(int j=-255;j<255;j+=2){
                float u=j/255f;
                int v=sy+(int)(u*68+21*MathF.Sqrt(1-u*u));
                Rect(center+j,v,3,7,new Color(123,204,217)*.67f);
                Rect(center+j,v+8,3,2,new Color(218,255,255)*.81f);
            }
        }
        for(int i=0;i<29;i++){
            int h=HashAt(i+122);
            Rect(left+(h+1000+t/3)%1200-160,-92-h%184,h%114+38,2+h%3*2,ash*.40f);
        }
        for(int layer=0;layer<2;layer++){
            for(int i=-31;i<=31;i++){
                int id=HashAt(i+77+layer*172);
                int x=i*32+pan*(layer==0?6:3)/10;
                if(Math.Abs(x-pan)>488)continue;
                int h=24+id%(layer==0?85:60),w=11+id%15;
                var col=Color.Lerp(ash,horizon,layer==0?.255f:.092f);
                Rect(x-w,-h,w*2,h,col);
                if(id%3!=1){
                    for(int j=0;j<w;j+=2)Rect(x-w+j,-h-2*j,w*2-j*2,5,col);
                    Rect(x-1,-h-w*2-17,3,21,col);
                    if(id%3==0)Rect(x-6,-h-w*2-10,13,2,col);
                }
                for(int j=0;j<4;j++)if((id>>(j+1))%3!=1)Rect(x-w+4+j*6,-h+6,2,5,light*.66f);
            }
        }
        if(c==1 || c==7)Sprite("Citadel",pan/2+245-t,-179,1f,new Color(196,175,186));
        for(int i=-4;i<=4;i++){
            int x=i*244+pan/5+108;
            if(Math.Abs(pan-x)>496)continue;
            int h=128+HashAt(i+45)%52;
            if(c==1 || c==5){
                for(int a=-1;a<=1;a++){
                    int pipe=x+a*24;
                    int chimney=h+(a==0?40:0);
                    Rect(pipe-11,-chimney,22,chimney,coal);
                    Rect(pipe-6,-chimney,8,chimney,slate);
                    for(int z=0;z<4;z++){
                        Rect(pipe-13,-chimney+z*32,26,6,ash);
                        Rect(pipe-12,-chimney+z*32,24,1,horizon);
                    }
                    ForgeFire.Draw(b,At(pipe,-chimney),18,41,Reel+63,.78f,i+18+a);
                }
                Rect(x-56,-68,112,68,coal);
                for(int q=-42;q<=42;q+=12)Rect(x+q,-62,6,40,horizon*.62f);
                Rect(x-49,-46,98,3,ash);
                Gear(b,At(x-61,-87),40,Reel*.012f);
                ForgeFire.Draw(b,At(x+74,-2),62,66,Reel+24,.82f,i+6);
                continue;
            }
            if(c==2 || c==4){
                Rect(x-8,-h+40,16,h-40,coal);
                for(int j=0;j<5;j++){
                    Rect(x-17,-h+37+j*8,34,4,ash);
                    Rect(x-11,-h+41+j*8,22,3,light);
                }
                Rect(x-5,-h-8,10,43,slate);
                Rect(x-1,-h-29,3,58,light);
                for(int j=0;j<16;j++){
                    float u=j/16f;
                    Rect(x+j*15,-h+48+(int)(MathF.Sin(u*3.14f)*27),16,2,coal);
                }
                continue;
            }
            Rect(x-19,-h,38,h,coal);Rect(x-13,-h,26,h,slate);
            for(int j=-1;j<=1;j++){
                int xp=x+j*15,baseY=-h+Math.Abs(j)*22;
                Rect(xp-6,baseY,12,85,ash);
                for(int v=0;v<6;v++)Rect(xp-6+v,baseY-6*v,12-2*v,7,coal);
                Rect(xp-1,baseY-51,2,34,slate);
                Rect(xp-5,baseY-43,10,2,slate);
                Rect(xp-3,baseY+4,6,26,horizon);
                Rect(xp-1,baseY+3,2,26,ash);
                Rect(xp-4,baseY+13,8,2,ash);
            }
            Rect(x-27,-h+52,54,7,coal);
            Sprite("Standard",x,-h+85,.82f,Color.White);
            for(int j=0;j<23;j++){
                int a=x+j*11,y=-h+49+(int)(Math.Sin(j*.142)*38);
                Rect(a,y,9,4,coal);Rect(a+1,y-1,5,1,slate);
            }
            if(c==0 || c==1 || c==5 || c==6)ForgeFire.Draw(b,At(x+42,-3),62,78+HashAt(i+20)%42,Reel+75,.84f,i+6);
        }
        for(int i=-13;i<=13;i++){
            int x=i*64;
            if(Math.Abs(x-pan)>530)continue;
            Rect(x-1,-21,65,3,coal);Rect(x,-18,63,2,slate);
            Rect(x-5,-28,10,28,coal);Rect(x-3,-25,6,24,slate);
            Rect(x-2,-27,4,3,light);
            Rect(x-5,9,10,28,ash);Rect(x-2,14,4,17,horizon);
            for(int j=0;j<3;j++)Rect(x-3,17+j*6,6,2,coal);
            if(i%3==0)Gear(b,At(x,94),35,Reel*.021f+i);
        }
        for(int i=0;i<106;i++){
            int h=HashAt(800+i);
            int x=left+(h+Reel*(h%3+1)/3)%1024;
            Rect(x,-(h*7+Reel*(1+h%3)/2)%241,2,2+(i%2)*2,light*((h%6+3)*.09f));
        }


    }

    void Coil(SpriteBatch b){
        int t=Beat;
        int trigger=t<100?62:t<190?148:232;
        float v=Math.Clamp((t-trigger+48)/48f,0,1);
        var start=Pilot.Center+new Vector2(35,-7);
        if(t<trigger && v>0){
            var tex=TextureAssets.Item[Pilot.inventory[2].type].Value;
            b.Draw(tex,Pilot.Center-Main.screenPosition+new Vector2(14,-6),null,Color.White,0,tex.Size()*.5f,1f,SpriteEffects.None,0);
            for(int j=0;j<16;j++){
                float u=(j*.618f+t*.036f)%1;
                var dir=(j*2.4f+t*.05f).ToRotationVector2();
                var q=start+dir*((1-u)*64);
                Bar(b,q,q-dir*(2+u*7),new Color(43,208,255,0)*(v*u),3);
            }
            Bar(b,start-new Vector2(10,0)*v,start+new Vector2(10,0)*v,new Color(33,135,255,0)*v,18*v);
            Bar(b,start-new Vector2(6,0)*v,start+new Vector2(6,0)*v,new Color(195,255,255,0)*v,9*v);
        }
        if(t>=trigger && t-trigger<(trigger==62?23:7)){
            var tip=start+new Vector2(1,.014f)*((t-trigger+1)*17.5f);
            float k=1-(t-trigger)/23f;
            Bar(b,start,tip,new Color(27,158,255,0)*k,15*k);
            Bar(b,start,tip,new Color(165,250,255,0)*k,5*k);
        }
    }
    int nova=-999;
    Vector2 halo;
    void Aftershock(SpriteBatch b){
        int age=Frame-nova;
        float u=age/24f;
        if(age<0||age>=24)return;
        // Link the visual radius to the travel time of the actual doctrine shockwave.
        for(int i=0;i<50;i++){
            var ray=(MathHelper.TwoPi*i/50).ToRotationVector2();
            float r=(1-(1-u)*(1-u))*(157+HashAt(216+i)%88);
            Vector2 a=halo+ray*r;
            if(a.Y>origin.Y+12)continue;
            Bar(b,a-ray*48*(1-u),a,new Color(220,31,12,0)*(1-u),7*(1-u));
            Bar(b,a-ray*22*(1-u),a,new Color(255,204,76,0)*(1-u),3);
        }
        for(int i=-3;i<=3;i++){
            float v=age-Math.Abs(i)*3;
            if(v<0)continue;
            ForgeFire.Draw(b,new Vector2(halo.X+i*61,origin.Y-3),51,Math.Min(v*11,114),v+1,.7f*(1-u*u),i+13);
        }
    }
    void Fork(SpriteBatch b){
        int age=Frame-arc;
        float k=1-age/30f;
        var foot=strikeAt;
        for(int side=-1;side<=1;side+=2){
            Vector2 last=foot;
            for(int j=1;j<=22;j++){
                int seed=HashAt(j*73+side*32+age/4*43+90);
                Vector2 q=foot+new Vector2(side*j*Math.Min(16,age*2),-5-seed%32);
                Bar(b,last,q,new Color(28,102,243,0)*k,8*k);
                Bar(b,last,q,new Color(213,252,255,0)*k,3*k);
                last=q;
            }
        }
        if(age>15)return;
        Vector2 a=foot;
        for(int i=1;i<26;i++){
            var end=foot+new Vector2(i*3-24+HashAt(i+age/2*17)%50,-i*20);
            Bar(b,a,end,new Color(76,104,250,0)*k,15*k);
            Bar(b,a,end,new Color(180,231,255,0)*k,8*k);
            Bar(b,a,end,Color.White*k,4*k);
            if(i==4 || i==8){
                var twig=end;
                for(int n=0;n<6;n++){
                    var q=twig+new Vector2((i==4?1:-1)*(4+HashAt(i+n+age/3)%25),-12);
                    Bar(b,twig,q,new Color(115,186,255,0)*k,3*k);
                    twig=q;
                }
            }
            a=end;
        }
    }
}
