using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.GameContent;
using Warhammer40kMod.Common.Chapters;
namespace FieldTest;
public sealed partial class Lab{
    partial void WarSky(SpriteBatch b){
        int f=Frame;
        Vector2 mid=origin-Main.screenPosition;
        void Rect(float x,float y,float w,float h,Color c){
            b.Draw(TextureAssets.MagicPixel.Value,new Rectangle((int)(mid.X+x),(int)(mid.Y+y),(int)w,(int)h),c);
        }
        void Hull(string key,float x,float y,float size,Color c,float angle=0){
            var tex=ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Field/"+key).Value;
            b.Draw(tex,mid+new Vector2(x,y),null,c,angle,tex.Size()*.5f,size,SpriteEffects.None,0);
        }
        if(War&&f>=950){
            float a=Ease(f,1130,1285);
            for(int v=0;v<40;v++) Rect(-1250,-800+20*v,2500,20,new Color(138,19,66,0)*(a*v*.012f));
            
            for(int j=0;j<41;j++){
                var p=At(HashAt(j+91)%1560-780,-((f*2+HashAt(j+159))%560));
                Bar(b,p,p+Vector2.UnitY*5,new Color(255,175,92,0)*.76f,3);
            }
            return;
        }
        bool tomb=War&&f<310;
        bool drops=War&&f>=626;
        Color top=tomb?new(4,15,30):drops?new(25,12,44):new(30,12,39);
        Color bot=tomb?new(74,182,94):drops?new(176,49,114):new(241,78,23);
        for(int i=0;i<100;i++)Rect(-1360,-1000+10*i,2720,10,Color.Lerp(top,bot,i*i/10000f));
        for(int i=0;i<180;i++)Rect(HashAt(i)%2250-1125,-HashAt(i*12)%900,3,2,new Color(255,221,177)*.6f);
        Color night=new(15,16,30),iron=new(37,32,47),teal=new(122,255,95,0),coal=new(49,31,53);
        if(tomb){
            for(int i=-4;i<=4;i++){
                int x=i*297-(int)(camOffset.X*.16f),baseY=-34-HashAt(i+7)%97;
                Rect(x-164,baseY,328,-baseY,night);
                for(int row=0;row<6;row++){
                    Rect(x-164,baseY+row*17,328,4,iron);
                    for(int cell=-4;cell<=4;cell++)Rect(x+cell*33,baseY+row*17+5,5,8,teal*.44f);
                }
                for(int n=0;n<22;n++){
                    int w=164-7*n; Rect(x-w,baseY-8*n,w*2,9,night);
                    Rect(x-w,baseY-8*n,13,4,teal*.64f);Rect(x+w-13,baseY-8*n,13,4,teal*.64f);
                }
                float u=Ease(f,0,69);
                int y=(int)(baseY-160-135*u);
                Rect(x-28,y,56,-y,iron);Rect(x-20,y+8,40,-y-8,night);
                Rect(x-3,y+16,6,211,teal*u);
                Hull("Crescent",x,y-41,1,Color.White*u);
                for(int h=0;h<6;h++){Rect(x-24,y+24+h*32,12,4,teal*u);Rect(x+12,y+35+h*32,12,4,teal*u);} if(i%2==0)Rect(x-8,-700,16,720+y,teal*(.25f*u));
            }
            for(int j=-3;j<=3;j++){
                float x=j*202;
                float y=-383+16*MathF.Sin(f*.04f+j);
                Hull("Crescent",x+90-f*.48f,y,.66f,new Color(198,233,191));
            }
            return;
        }
        for(int j=-15;j<16;j++){
            int x=j*89-(int)(camOffset.X*.28f);
            int y=-77-HashAt(j+33)%172;
            Rect(x-41,y,82,-y+2,coal);Rect(x-32,y-25,64,32,iron);
            Rect(x-17,y-61,34,88,coal);
            Rect(x-3,y-94,6,98,night);
            for(int n=0;n<4;n++)Rect(x-27+n*16,y+19,7,31,new Color(255,134,55,0)*.56f);
        }
        for(int j=-12;j<=12;j++){
            int x=j*107,y=-47-HashAt(j+22)%83;
            Rect(x-52,y,104,-y+1,night);
            for(int n=-2;n<3;n++)Rect(x+19*n,y-12,12,14,night);
            for(int n=-2;n<3;n++)Rect(x+18*n,y+14,5,14,new Color(232,95,44,0));
            ForgeFire.Draw(b,At(x,y),75,88+HashAt(j+7)%140,f+42,.83f,j+16);
        }
        if(drops){
            for(int i=0;i<5;i++)Hull("Leviathan",645-(f-626)*1.23f-i*321,-408+37*MathF.Sin(i),1.65f,new Color(215,158,224));
        }else{
            for(int i=-2;i<=2;i++)Hull("Citadel",i*424-f*.21f,-349+i*57,1.6f,new Color(200,152,176));
        }
        if(Ash){
            float r=Ease(f,290,423);
            for(int j=0;j<3;j++){
                float x=435+j*321;
                Hull("Wound",x,-197-65*j,(2.9f+.24f*MathF.Sin(f*.034f+j))*r,Color.White*r);
                if(f>368&&f<984)for(int k=0;k<4;k++)Hull("Crescent",x-((f+77*k)%310),-153-j*74+k*12,.42f,new Color(193,175,190));
            }
            float t=Ease(f,628,1049);
            var wreck=At(-584+754*t,-622+456*t);
            Hull("Citadel",wreck.X-origin.X,wreck.Y-origin.Y,2.37f,Color.White,.07f+t*.76f);
            if(f>598)for(int j=0;j<7;j++)ForgeFire.Draw(b,wreck+new Vector2(48*j-153,(48*j-153)*t*.79f),82,100+HashAt(j)%156,f-598,1,j+2);
        }
        for(int j=0;j<190;j++){
            int h=HashAt(j+463);
            var p=At((h+f*(1+j%3))%2300-1150,-((h*91+f*(2+j%4))%730));
            Bar(b,p,p+new Vector2(3,-5),new Color(255,149,49,0)*(.69f+.27f*MathF.Sin(h+.1f*f)),3);
        }
        if(f>=0)for(int j=0;j<5;j++){
            int t=(f+73*j)%375;
            Hull("ThunderWing",-1340+t*7,-360-63*j+34*MathF.Sin(.04f*t),.81f+.13f*(j%3),Color.White);
        }
    }
}
