using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

// Fixed cost per fire, all animation tied to simulation age, with no tile mutations.
public static class ForgeFire
{
    public static void Draw(SpriteBatch batch,Vector2 foot,float width,float height,float age,float alpha,int seed)
    {
        if(alpha<=.01f || age<0)return;
        Vector2 origin=foot-Main.screenPosition;
        if(origin.X < -220 || origin.X>Main.screenWidth+220)return;
        float t=age*.089f+seed*12.63f;
        int count=BattleEffects.Reduced?5:10;
        // Build interlocking flame silhouettes, narrowing to wind-driven tips.
        for(int n=0;n<count;n++){
            float u=n/(float)(count-1);
            float speed=.81f+.34f*MathF.Cos(n*1.73f);
            float phase=t*speed+15.17f*n;
            float h=height*(.53f+.21f*MathF.Sin(phase)+.2f*MathF.Sin(phase*.57f+2.3f*n));
            float w=width*(.13f+.045f*MathF.Sin(n*3.87f));
            float x0=origin.X+(u-.5f)*width;
            int slices=BattleEffects.Reduced?10:19;
            for(int j=slices-1;j>=0;j--){
                float v=(j+.5f)/slices;
                float x=x0+h*v*(.17f+.093f*MathF.Sin(phase-7*v)+.06f*MathF.Sin(phase*.4f+4*v));
                float half=w*MathF.Pow(1-v,.78f)*(.95f+.18f*MathF.Sin(v*11+phase));
                int top=2*(int)MathF.Floor((origin.Y-(j+1)*h/slices)*.5f);
                int bottom=2*(int)MathF.Floor((origin.Y-j*h/slices)*.5f);
                if(bottom<=top)continue;
                float hue=v+.12f*MathF.Cos(phase*.61f);
                Color c=hue<.31f?Color.Lerp(new Color(255,234,114),new Color(255,123,14),Math.Clamp(hue/.31f,0,1)):
                    Color.Lerp(new Color(255,123,14),new Color(165,21,15),Math.Min(1,(hue-.31f)*1.55f));
                int a=2*(int)((x-half)*.5f),b=2*(int)((x+half)*.5f);
                batch.Draw(TextureAssets.MagicPixel.Value,new Rectangle(a,top,Math.Max(2,b-a),bottom-top),c*(alpha*(1-v*.28f)));
            }
        }
        for(int i=0;i<14;i++){
            float u=(i*.7123f+age*(.006f+.002f*(i%3)))%1;
            float x=origin.X+MathF.Sin(i*24+seed)*width*.54f+u*height*.38f+MathF.Cos(u*11)*8;
            batch.Draw(TextureAssets.MagicPixel.Value,new Rectangle((int)x,(int)(origin.Y-u*height*1.37f),2,4+i%5),new Color(255,177,46,0)*(alpha*(1-u)));
        }
    }
}
