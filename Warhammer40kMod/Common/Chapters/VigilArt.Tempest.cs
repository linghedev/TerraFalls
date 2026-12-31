using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;
internal static partial class VigilArt
{
    private static float Burn(ChapterScene s, in VigilTimeline tl) =>
        (s.Phase == Act.Omen ? SmoothStep(431,521,s.Tick) : 1) * tl.Fade * (1-tl.Rewind);

    private static void DrawWildfireSky(SpriteBatch b, ChapterScene s, in VigilTimeline tl, int w, int h)
    {
        float k=Burn(s,in tl);
        if(k<.005f)return;
        float t=tl.Time;
        // A rising front of orange light under a ceiling of rolling soot.
        for(int i=0;i<64;i++){
            float v=i/63f;
            Color c=v<.5f?Color.Lerp(new Color(32,4,24),new Color(168,26,28),v*2)
                         :Color.Lerp(new Color(168,26,28),new Color(255,139,43),(v-.5f)*2);
            int y=i*h/80;
            b.Draw(TextureAssets.MagicPixel.Value,new Rectangle(0,y,w,(i+1)*h/80-y),
                c*(k*(1-SmoothStep(.79f,1,v))*.95f));
        }
        for(int layer=0;layer<3;layer++){
            int stride=2*Math.Max(3,w/426);
            for(int x=0;x<w;x+=stride){
                float a=x*31f/w+.003f*t+layer*1.7f;
                float edge=.09f+.115f*layer+.041f*MathF.Sin(a)+.021f*MathF.Sin(2.23f*a+t*.008f)+.009f*MathF.Cos(a*6);
                float y=Snap2(edge*h);
                RectScreen(b,x,y,stride+2,h*.018f,AdditiveColor(EmberRed,k*.105f));
                RectScreen(b,x,y+h*.018f,stride+2,h*.047f,new Color(61,8,31)*(.24f*k));
            }
        }
        int count=BattleEffects.Reduced?42:204;
        for(int i=0;i<count;i++){
            float f=(Hash01(i*43)+t*(.001f+Hash01(i*13)*.003f))%1;
            float x=Hash01(i*39-5)*w+f*98+MathF.Sin(f*11+i)*16;
            float y=h*(.69f-.72f*f);
            RectScreen(b,x,y,i%6==0?4:2,3+6*Hash01(i),AdditiveColor(i%4==0?LampAmberHot:EmberHot,k*(1-f)));
        }
    }

    private static void Stroke(SpriteBatch b,Vector2 start,Vector2 end,float size,Color tint)
    {
        float grid=Main.screenHeight<900?4:6;
        int n=Math.Max(1,(int)MathF.Ceiling(Vector2.Distance(start,end)/grid));
        float w=Math.Max(grid,MathF.Round(size/grid)*grid);
        for(int i=0;i<=n;i++){
            var p=Vector2.Lerp(start,end,i/(float)n);
            RectScreen(b,p.X-w*.5f,p.Y-w*.5f,w,w,tint,grid);
        }
    }

    private static void DrawCrown(SpriteBatch b,in VigilTimeline tl,in SkyEyeFrame eye)
    {
        float k=tl.Fade*SmoothStep(.035f,.74f,tl.EyeOpen);
        if(k<=.005f)return;
        float t=tl.Time*.019f, l=eye.HalfW, h=eye.OpenHalfH;
        // Curled limbs on both sides of the vault. Motion travels from root to tip.
        for(int side=-1;side<=1;side+=2)
        for(int j=0;j<(BattleEffects.Reduced?4:8);j++){
            int sign=j%2==0?-1:1;
            float start=.12f+.73f*Hash01(j*91+side);
            float a=sign*(.26f+.67f*Hash01(93*j+5));
            float curl=sign*(1.3f+Hash01(32*j+side)*5.3f);
            Vector2 pt=eye.Center+new Vector2(side*l*start,sign*h*(.78f-start*.58f));
            float length=l*(.55f+Hash01(j*71)*.42f)*k;
            for(int i=0;i<28;i++){
                float u=i/28f;
                float phase=a+curl*u*u+.58f*MathF.Sin(t+j*2-u*7)+.2f*MathF.Sin(t*1.4f+i*.4f+side);
                Vector2 next=pt+new Vector2(side*MathF.Cos(phase),.72f*MathF.Sin(phase))*length/28;
                if(next.Y>Main.screenHeight*.555f)next.Y=pt.Y-1;
                float r=(.065f+.037f*Hash01(j*21+2))*l*(1-u)*(1-u)+2;
                Stroke(b,pt,next,r+12,new Color(19,4,27)*k);
                Stroke(b,pt,next,r,new Color(64,14,61)*k);
                Stroke(b,pt,next,r*.60f,new Color(19,5,35)*k);
                var off=new Vector2(0,-sign*r*.43f);
                if(i<15)Stroke(b,pt+off,next+off,5,new Color(148,48,95)*(.8f*k));
                if(i%4==1)RectScreen(b,pt.X,pt.Y,4,6,new Color(247,120,100)*(.8f*k));
                pt=next;
            }
        }
        // Bone barbs follow the lid instead of floating in front of the pupil.
        for(int i=0;i<=32;i++){
            float u=i/16f-1;
            EvaluateLidProfile(u,in eye,in tl,out float top,out float bottom);
            for(int sign=-1;sign<=1;sign+=2){
                Vector2 p=eye.Center+new Vector2(u*l,sign<0?top:bottom);
                float len=(.07f+.46f*Hash01(i*51+sign))*h*(sign==1?.4f:.76f);
                Vector2 end=p+new Vector2(u*len*.68f,len*sign);
                Stroke(b,p,end,7,new Color(35,6,42)*k);
                Stroke(b,p,Vector2.Lerp(p,end,.66f),3,new Color(156,46,93)*k);
            }
        }
    }
    // Rendered between the distant skyline and parapet. Neither actors nor flames
    // can hit players, move town NPCs or ignite a real building.
    private static void DrawEvacuation(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        float k=Burn(s,in tl);
        if(k<=.01f)return;
        float time=tl.Time;
        for(int site=0;site<11;site++){
            float x=s.Center.X+(site-5)*92+HashSigned(31*site)*25;
            float y=s.Center.Y-6;
            float heat=SmoothStep(0,.33f,k-.65f*Hash01(site*79+22));
            if(heat<.01f)continue;
            float h=heat*(135+110*Hash01(site*179+4));
            ForgeFire.Draw(b,new Vector2(x,y),84,h,time,heat*.9f,site);
        }
    }
    private static void DrawFugitives(SpriteBatch b,ChapterScene s,in VigilTimeline tl)
    {
        float k=Burn(s,in tl);
        if(k<=.01f)return;
        if(s.Phase!=Act.Omen && s.Phase!=Act.Siege)return;
        // Linear escape paths with staggered starts, leaving the combat lane clear.
        for(int i=0;i<52;i++){
            float a=s.Age-448-i*11;
            if(a<0||a>266)continue;
            int d=i%5==0?-1:1;
            float v=2.8f+Hash01(i*13+3)*1.52f;
            float x=s.Center.X+(v*a-370)*d;
            float y=s.Center.Y-5-(i%3)*3;
            float run=MathF.Sin(a*v*.098f);
            float o=k*SmoothStep(0,18,a)*(1-SmoothStep(184,250,a))*.94f;
            float Y=y-MathF.Abs(run)*4;
            Color cloth=Color.Lerp(new Color(26,15,40),new Color(92,36,38),Hash01(i*97))*o;
            for(int j=-1;j<=1;j+=2){
                var hip=new Vector2(x,Y-11);
                SteppedBarWorld(b, hip, new Vector2(x+j*run*9,y-Math.Max(0,j*run*5)),4,InkDark*o);
                SteppedBarWorld(b,new Vector2(x+d*3,Y-21),new Vector2(x-j*run*10,Y-15),4,cloth);
            }
            BoxWorld(b,x,Y-16,12,14,cloth);
            BoxWorld(b,x+d*4,Y-27,10,10,InkDark*o);
            BoxWorld(b,x+d*5,Y-32,8,2,EmberHot*o);
            BoxWorld(b,x+d*8,Y-26,4,6,BrassMid*o);
        }
    }
}
