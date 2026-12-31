using System;
using Microsoft.Xna.Framework;
using Terraria;
namespace FieldTest;

public sealed partial class Lab
{
    const int Bolt=0, Plasma=1, Sword=2, Heavy=3;
    int holdTo, nextHeavy, swings, sawUntil, nextSaw;
    Vector2 chopDir;
    void Fight(Player p)
    {
        if(T<809){Aim(p,At(0,-310));return;}
        NPC target=null;
        float distance=float.MaxValue;
        int pack=0;
        foreach(var a in Main.ActiveNPCs){
            if(a.friendly || a.dontTakeDamage || a.ModNPC?.Mod.Name!="Warhammer40kMod")continue;
            float d=Vector2.Distance(a.Center,p.Center);
            if(d<145)pack++;
            if(d<distance){target=a;distance=d;}
        }
        var point=target?.Center??At(0,-170);
        if(T<822 || target==null){Aim(p,point);return;}
        // Honor the actual weapon animations. Never swap in the middle of a swing.
        if(p.selectedItem==Heavy && (T<=holdTo+23 || p.itemAnimation>0)){
            bool charge=T<holdTo;
            if(T==holdTo)Record("release",new{T,pack,distance});
            Aim(p,p.Center+chopDir,charge);
            return;
        }
        if(p.selectedItem==Sword && T<sawUntil){
            Aim(p,p.Center+chopDir,false,true);
            return;
        }
        if(p.itemAnimation>0 || p.itemTime>0){
            Aim(p,point);
            return;
        }
        // Start the heavy wind-up airborne so the edge bites into the crowd on landing.
        bool dropping=p.Bottom.Y<origin.Y-75 && p.velocity.Y<0;
        int slot;
        if(T>=1080 && T>=nextHeavy && pack>=2 && dropping && distance<115){
            slot=Heavy; holdTo=T+56;nextHeavy=T+235;
            chopDir=new Vector2(p.velocity.X<0?-160:160,9);
        }else if(T>=960 && (distance<99 || (swings%3!=0 && distance<137))){
            slot=Sword;
        }else if(T>=870 && !p.GetModPlayer<Warhammer40kMod.Common.Players.WarhammerPlayer>().PlasmaOverheated){
            slot=Plasma;
        }else slot=Bolt;
        if(slot!=p.selectedItem){
            p.selectedItem=slot;
            p.altFunctionUse=0;
            Record("equip",new{T,slot,distance,pack});
        }
        bool saw=slot==Sword && swings>=3 && swings%3==0 && T>=nextSaw && distance<64 && T>1150;
        if(saw){
            sawUntil=T+33;nextSaw=T+215;
            chopDir=new Vector2(p.velocity.X<0?-145:145,-22);
        }
        if(slot==Sword && !saw)swings++;
        bool alt=slot==Bolt || slot==Plasma || saw;
        if(slot==Heavy || saw)point=p.Center+chopDir;
        if(slot==Sword && !saw && distance<32)point=p.Center+new Vector2(p.velocity.X<0?-100:100,-30);
        Aim(p,point,!alt,alt);
    }
}
