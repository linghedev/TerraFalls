using System;
using Microsoft.Xna.Framework;
namespace FieldTest;

// Extra coverage of the same evacuation timeline, in the isolated rehearsal world.
public sealed partial class Lab
{
    void Coverage()
    {
        float f = Frame;
        if (take=="homecoming1") {
            if (f<190) {
                camOffset=new Vector2(-705f+f*.284f,-368f+f*.054f);
                zoom=5.28f-.008f*f;
            } else if (f<571) {
                float p=Math.Clamp((f-190f)/265f,0,1);
                camOffset=new Vector2(-20f+20f*p,-263f+109f*p);
                zoom=1.06f-.06f*p;
            } else {
                float p=Math.Clamp((f-571f)/247f,0,1);
                camOffset=new Vector2(-690f+23f*p,-363f+17f*p);
                zoom=2.28f+1.44f*p;
            }
        }
        if(take.StartsWith("seal")){
            if (f==580) Armor(Pilot);
            if (f<542){
                float p=Math.Clamp((f-190f)/265f,0,1);
                camOffset=new Vector2(-20f+20f*p,-263f+109f*p);
                zoom=1.06f-.06f*p;
            } else {
                float p=Math.Clamp((f-542)/95,0,1);
                float u=Math.Clamp((f-637)/50,0,1);
                camOffset=Pilot.Center-origin+new Vector2(32f-p*25f+u*76f,-12f+4f*p);
                zoom=4.1f+3.6f*p-4.3f*u;
                Terraria.Lighting.AddLight(Pilot.Center,1.3f,1.4f,1.62f);
                if(Frame%4==0)Record("assembly",new{Frame,x=Pilot.Center.X-origin.X,y=Pilot.Center.Y-origin.Y,donning=Pilot.GetModPlayer<Warhammer40kMod.Common.Players.PowerArmor>().IsDonning});
            }
        }
        if(take=="refuge1"){
            if(f<355){
                camOffset=new Vector2(28+f*.72f,116);
                zoom=3.98f-f*.003f;
            } else if (f<528) {
                camOffset=new Vector2(-242f+.19f*(f-355),-74f);
                zoom=2.83f+.0043f*(f-355);
            } else {
                float p=Math.Clamp((f-528f)/113f,0,1);
                camOffset=new Vector2(575f+253f*(2*p-p*p),117f+9f*p);
                zoom=3.97f+.8f*p;
            }
        }
        if(take=="passage1"){
            if (f<237){
                camOffset=new Vector2(513f+f*.94f,98f);
                zoom=2.86f+.22f*(f/237f);
            } else if (f<512) {
                camOffset=new Vector2(-91+(f-237)*.66f,-56+(f-237)*.035f);
                zoom=3.06f+(f-237)*.0018f;
            } else {
                float p=Math.Clamp((f-512f)/163f,0,1);
                camOffset=new Vector2(505f+292f*(2*p-p*p),149f-32f*p);
                zoom=3.45f-.87f*p;
            }
        }
    }
}
