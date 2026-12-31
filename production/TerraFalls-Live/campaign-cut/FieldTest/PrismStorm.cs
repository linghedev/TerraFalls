using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using System;
namespace FieldTest;

public sealed partial class Lab {
    int coreHit=-3000;
    Vector2 impact;
    void ScoreHit(NPC n){
        if(take!="siegeFloor1"|| n.ModNPC?.Name!="RefractionAvatar" || n.life>1 || coreHit>0)return;
        coreHit=Frame;impact=n.Center;
        Record("shatter",new{coreHit,x=impact.X-origin.X,y=impact.Y-origin.Y});
    }
    // Additional light from the prism breaking. No overlay until a real projectile has triggered defeat.
    void PrismStorm(SpriteBatch b){
        int age=Frame-coreHit;
        if(age<0||age>182||take!="siegeFloor1")return;
        if(age<117 && Chief is NPC n)impact=n.Center;
        var o=impact;
        var ice=new Color(92,191,255,0);var gold=new Color(255,161,45,0);
        float wind=Ease(age,45,115);
        for(int j=0;j<42;j++){
            float u=((age*2+HashAt(j))%64)/64f;
            float a=j*2.4f+age*.002f;
            Vector2 v=new Vector2(MathF.Cos(a),MathF.Sin(a));
            if(age<117){
                var p=o+v*(79+265*(1-u)*(1-u));
                Bar(b,p,p+v*(3+42*u),j%2==0?gold*(u*wind):ice*(u*wind),3);
            }
        }
        for(int k=0;k<3;k++){
            int t=age-109-k*7;
            if(t<0 || t>=33)continue;
            float r=30+11*t;
            for(int j=0;j<48;j++){
                float u=j*MathHelper.TwoPi/48;
                var a=o+new Vector2(MathF.Cos(u)*r,MathF.Sin(u)*r);
                var c=o+new Vector2(MathF.Cos(u+.133f)*r,MathF.Sin(u+.133f)*r);
                Bar(b,a,c,(k==1?ice:gold)*(1-t/33f),7-k*2);
            }
        }
        int boom=age-118;
        if(boom<0)return;
        if(boom<46)Fireball(b,o,boom,1449);
        float f=MathF.Min(1f,boom/38f),light=MathF.Sin(MathHelper.Pi*MathF.Pow(f,.45f));
        Bar(b,o-Vector2.UnitX*610,o+Vector2.UnitX*610,new Color(255,189,132,0)*light,1+17*light*light);
        for(int i=0;i<69;i++){
            int seed=HashAt(i+501);
            float t=boom-seed%9;
            if(t<0||t>46)continue;
            float a=(i*2.399963f)+seed%3*.15f;
            Vector2 ray=new(MathF.Cos(a),MathF.Sin(a));
            var p=o+ray*((3+seed%16)*t+32)+Vector2.UnitY*(.154f*t*t);
            if(p.Y>origin.Y)continue;
            float k=1-t/46f;
            var v=new Vector2(MathF.Cos(a+t*.13f),MathF.Sin(a+t*.13f))*(7+seed%17);
            Bar(b,p,p+v,new Color(36,22,56)*k,9*k);
            Bar(b,p,p+v,(i%3==0?gold:ice)*k,6*k);
            Bar(b,p,p+v*.57f,Color.White*k,3*k);
        }
    }
}
