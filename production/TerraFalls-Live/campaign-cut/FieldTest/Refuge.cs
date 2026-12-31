using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.GameContent;

namespace FieldTest;

public sealed partial class Lab {
    // The aperture is in the set, beyond the factory's last forge.
    // Interlock it to the actual evacuation counter. No actor can walk through a closed gate.
    int safeAt = -1;
    void Shutter(SpriteBatch b){
        if(take!="refuge1")return;
        if(exits.Count==0 && safeAt<0){
            safeAt=Frame;
            Record("gate",new{Frame,escaped});
        }
        int age=safeAt<0?-1:Frame-safeAt;
        void Patch(int x,int y,int w,int h,int rgb){
            var c=new Color((rgb>>16)&255,(rgb>>8)&255,rgb&255);
            var a=At(936+x,176+y)-Main.screenPosition;
            b.Draw(TextureAssets.MagicPixel.Value,new Rectangle((int)a.X,(int)a.Y,w,h),c);
        }
        // Recessed vestibule with an overhead hazard stripe and a three-lamp interlock.
        Patch(-22,-84,202,84,0x100e19);
        Patch(24,-68,164,68,0x1a1723);
        Patch(26,-66,155,2,0x664334);
        for(int i=0;i<4;i++){
            Patch(26+32*i,-64,12,64,0x0c0d18);
            Patch(28+32*i,-64,2,64,0x413644);
        }
        Patch(-24,-94,50,24,0x160e17);Patch(-22,-92,46,18,0x6c4932);
        Patch(-20,-90,42,14,0x382332); Patch(-24,-76,50,4,0xb48448);
        for(int k=-1;k<=1;k++){
            int x=k*12;
            Patch(x-4,-88,10,10,0x170c18);
            Patch(x-2,-86,6,6,age>=22?0x5cf6b1:(age<0 && Frame/13%2==0?0xc7432c:0xff9935));
            Patch(x-2,-86,4,2,0xfff4c2);
        }
        for(int side=-1;side<=1;side+=2){
            int x=side*18;
            Patch(x-4,-71,10,71,0x151421);
            Patch(x-4,-71,3,71,0x796054);Patch(x+1,-71,3,71,0x47313b);
            for(int i=-66;i<0;i+=14)Patch(x-4,i,3,2,0xc8a16b);
        }
        if(age<0)return;
        float t=Math.Clamp(age/21f,0f,1f);
        int rise=(int)(t*t*35)*2;
        if(rise>0){
            Patch(-14,-70,30,rise,0x322f3e);
            for(int i=0;i<rise-9;i+=12){
                int y=rise-83-i;
                Patch(-14,Math.Max(-70,y),30,2,0x554b4b);
                Patch(-14,Math.Max(-70,y+2),30,2,0x161628);
            }
            if(rise>=8){
                Patch(-14,rise-78,30,8,0x1f1823);
                for(int i=-12;i<9;i+=10)for(int j=0;j<3;j++)Patch(i+2*j,rise-72-2*j,6,2,0xe4a242);
            }
        }
        if(age>=21 && age<35) {
            float t1=age-21;
            for(int r=0;r<14;r++){
                float u=r%2==0?1:-1;
                int x=(int)((18+t1*(1+r%4))*u);
                int y=(int)(-.7f-t1*(2+r%5)*.55f+.24f*t1*t1);
                if(y<=0)Patch(x,y,3,2,r%3==0?0xffdb7c:0xff6d19);
            }
        }
    }
}
