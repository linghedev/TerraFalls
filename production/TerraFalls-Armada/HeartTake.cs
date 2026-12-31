// Included only in the offline FieldTest companion by reshoot.py.
// Stage a fresh boss intro without setting a completion flag or altering the release assembly.
using System;
using System.Reflection;
using System.Linq;
using Terraria;
using Terraria.ID;
using Microsoft.Xna.Framework;
using Warhammer40kMod.Common.Ascension;
namespace FieldTest;

public sealed partial class Lab
{
    void WakeMatriarch()
    {
        var director=BroodheartSystem.Instance;
        var type=typeof(BroodheartSystem);
        type.GetProperty("Center").SetValue(director,At(97,-24));
        type.GetProperty("WaveMark").SetValue(director,(ushort)0xA001);
        type.GetProperty("Escalated").SetValue(director,true);
        type.GetField("_hostWhoAmI",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(director,Pilot.whoAmI);
        type.GetMethod("StartBossIntro",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(director,null);
        Require(director.Active&&director.BossIndex>=0,"Missing matriarch");
        Pilot.inventory[1]=Thing("Bolter");Pilot.inventory[2]=Thing("PlasmaGun");
        Pilot.selectedItem=1;
        Record("emergence",new{Frame,director.BossIndex});
    }
    NPC Mother=>BroodheartSystem.Instance.BossIndex is int i && i>=0 && i<Main.maxNPCs ? Main.npc[i] : null;
    void MatriarchTake()
    {
        Main.dayTime=false;Main.time=12700;Main.raining=false;Main.GameZoomTarget=1;Main.mapStyle=0;Main.hideUI=false;
        foreach(var text in Main.combatText)if(text!=null)text.active=false;
        int f=Frame;var a=Pilot;
        if(f==-113){
            Place(a,-148);
            for(int x=-66;x<66;x++)for(int k=1;k<36;k++){
                // Back wall only. Leave the play space empty for the attack telegraphs.
                float shell=10f+5f*MathF.Sin(.31f*x)+6f*MathF.Sin(.45f*x);
                if(k>=shell+13f||k<=Math.Max(0f,4f*MathF.Sin(.18f*x)+2f))
                    Wall(x,-k,k>=shell+13f?WallID.CrimstoneUnsafe:WallID.Flesh);
            }
        }
        if(f==-106)Command("god");
        if(f==-10)WakeMatriarch();
        if(f==234)a.selectedItem=2;
        a.statLife=a.statLifeMax2;a.immune=true;a.immuneTime=6;a.immuneNoBlink=true;
        Lighting.AddLight(a.Center,1.58f,1.36f,1.41f);
        foreach(var n in Main.ActiveNPCs)Lighting.AddLight(n.Center,1.32f,.93f,1.04f);
        for(int i=-18;i<=18;i++){
            Lighting.AddLight(At(i*46,8),.48f,.19f,.40f);
            Lighting.AddLight(At(i*46,-355),.34f,.10f,.23f);
        }
        var n0=Mother;
        Vector2 target=(n0?.Center??At(97,-132))-origin;
        Vector2 player=a.Center-origin;
        float t=MathHelper.SmoothStep(0f,1f,Math.Clamp((f-98)/54f,0,1));
        float hold=MathHelper.SmoothStep(0f,1f,Math.Clamp((f-230)/96f,0,1));
        float span=MathF.Max(305,MathF.Abs(target.X-player.X));
        zoom=MathHelper.Lerp(2.62f+.6f*Math.Clamp(f/102f,0,1),Math.Min(2.48f,1430f/span),t)+.22f*hold;
        camOffset=Vector2.Lerp(new Vector2(42,-105),target*.56f+player*.44f-new Vector2(0,34),t);
        camOffset+=new Vector2(MathF.Sin(f*2.4f),MathF.Cos(f*1.6f))*kick;kick*=.8f;
        if(n0!=null&&f%12==0)Record("heart",new{Frame,n0.life,x=target.X,y=target.Y,step=n0.ai[0],pose=n0.frame.Y/192});
    }
    void MatriarchInput(Player p)
    {
        p.controlLeft=p.controlRight=p.controlUp=p.controlDown=p.controlJump=p.controlMount=false;
        if(Frame<0)return;
        float dx=p.Center.X-origin.X,goal=Frame<138?-148:Frame<245?-308:Frame<358?-110:-215;
        p.controlLeft=dx>goal+9;p.controlRight=dx<goal-9;
        p.controlJump=Frame is >=177 and <192 or >=302 and <317;
        Aim(p,Mother?.Center??At(97,-132),Frame is >=145 and <227 or >=240 and <366 or >=374);
    }
}
