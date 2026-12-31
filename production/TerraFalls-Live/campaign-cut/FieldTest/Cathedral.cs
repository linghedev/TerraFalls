using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Ascension;
namespace FieldTest;
public sealed partial class Lab{
    static readonly Color[] dyes={new(193,22,4,0),new(59,129,8,0),new(57,29,173,0),new(132,14,131,0)};
    int shattered=-200;
    Vector2 pieces;
    internal void Fallen(NPC n){
        if(!Finale||n.ModNPC==null)return;
        Record("fall",new{kind=n.ModNPC.Name,n.whoAmI});
        if(n.ModNPC.Name is "VelvetResonatorNpc" or "OrchardHeartPod"){
            shattered=Frame;pieces=n.Center;kick=7;
        }
    }
    partial void WarSky(SpriteBatch b);
    void FinaleSky(SpriteBatch b){
        if(!Gods){WarSky(b);return;}
        int g=God,t=Local;
        var c=dyes[g];
        for(int j=0;j<54;j++){
            int y=-856+j*16;
            Bar(b,At(-1350,y),At(1350,y),c*(.04f+.49f*MathF.Pow(j/54f,2)),16);
        }
        for(int i=0;i<118;i++){
            int h=HashAt(i+437);
            float x=h%1880-940+MathF.Sin(t*.025f+h)*17;
            float y=-((h*31+t*(1+i%3))%776);
            var p=At(x,y);
            Bar(b,p,p+new Vector2(1,-(3+i%7)),Color.Lerp(c,new Color(255,198,125,0),.38f)*(.43f+.31f*MathF.Sin(h+t*.05f)),i%3+1);
        }
        if(g==0||g==1&&t>480){
            for(int j=-12;j<=12;j++){
                int age=t-(g==0?82:480)-Math.Abs(j)*7;
                ForgeFire.Draw(b,At(j*76,0),91,(j%3==0?128:81)*Ease(age,0,26),age,.77f,j+13);
            }
        }
        if(g==1&&t<518){
            for(int i=0;i<110;i++){
                int h=HashAt(i*131+2);
                var p=At(h%1710-835,-((t*(4+i%5)+h)%620));
                Bar(b,p,p+new Vector2(4,-13),new Color(147,240,33,0)*.48f,3);
            }
        }
        if(g==2&&t<371){
            float k=Ease(t,0,92)-Ease(t,260,371);
            Vector2 o=At(0,-393);
            for(int i=-76;i<=76;i++){
                float v=i/76f;
                float h=(1-v*v)*122*k;
                if(h<1)continue;
                Vector2 p=o+Vector2.UnitX*i*4;
                void Slit(float size,Color c){Bar(b,p-Vector2.UnitY*size,p+Vector2.UnitY*size,c,4);}
                Slit(h+13,new Color(94,32,201,0)*k);Slit(h+5,new Color(255,165,248)*k);
                Slit(h,new Color(49,5,85)*k);
                Slit(h*.86f,new Color(101,25,149)*k);
                if(Math.Abs(i)<25){
                    float u=MathF.Sqrt(1-i*i/625f)*104*k;
                    Slit(u+3,new Color(22,4,65)*k);
                    Slit(u*.94f,new Color(248,62,165)*k);
                    Slit(u*.75f,new Color(255,149,126)*k);
                    if(Math.Abs(i)<7)Slit((1-Math.Abs(i)/7f)*99*k,new Color(10,3,34)*k);
                }
            }
            for(int j=0;j<42;j++){
                var e=(j*MathHelper.TwoPi/42+t*.018f).ToRotationVector2();
                Bar(b,o+e*64*k,o+e*96*k,new Color(254,187,216,0)*k,5);
            }
        }
        if(g==3&&t>=164){
            var o=Chief?.Center??At(0,-118);
            for(int j=0;j<3;j++){
                int v=(t-164+j*60)%180;
                for(int i=0;i<60;i++){
                    float a=i*MathHelper.TwoPi/60+v*.005f;
                    float r=v*(2.65f+1.11f*MathF.Sin(a*6+v*.035f));
                    Vector2 e=a.ToRotationVector2(),p=o+e*r;
                    Bar(b,p,p+e*8,new Color(247,56,188,0)*(1-v/180f),5);
                    Bar(b,p,p+e*3,new Color(255,201,238,0)*(1-v/180f),3);
                }
            }
        }
    }
    void GodArt(SpriteBatch b){
        var s=Module<RefractionSystem>().State;
        if(God==2&&s.BreachTick is >163 and <=210&&Chief is NPC n){
            float p=(s.BreachTick-163)/47f;
            Bar(b,s.PrismAnchorA-Vector2.UnitY*620,s.PrismAnchorA,new Color(158,57,255,0)*p,66*p);
            Bar(b,s.PrismAnchorA-Vector2.UnitY*620,s.PrismAnchorA,Color.White*p,14*p);
            Bar(b,s.PrismAnchorA,n.Center,new Color(255,120,27,0)*p,46*p);
            Bar(b,s.PrismAnchorA,n.Center,Color.White*p,14*p);
        }
        int age=Frame-shattered;
        if(age>=0&&age<36)for(int i=0;i<56;i++){
            var d=(i*2.4f).ToRotationVector2();
            float k=age/36f;
            var p=pieces+d*(k*(118+HashAt(i)%100));
            Bar(b,p,p+d*29*(1-k),new Color(255,223,124,0)*(1-k),8*(1-k));
        }
    }
}
