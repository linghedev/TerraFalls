using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
namespace FieldTest;
public sealed partial class Lab
{
    private static int ItemT(string k)=>ModContent.Find<ModItem>("Warhammer40kMod/"+k).Type;
    private static int MobT(string k)=>ModContent.Find<ModNPC>("Warhammer40kMod/"+k).Type;
    private static Item Thing(string k,int num=1)=>new Item(ItemT(k),num);
    private static void Armor(Player p,string kit="Astartes",bool helmet=true)
    {
        for(int i=0;i<3;i++)p.armor[i]=i==0&&!helmet?new Item():Thing(kit+new[]{"Helmet","Breastplate","Greaves"}[i]);
    }
    private int ox,oy;
    private bool PlayingHome=>take is "home" or "build" or "finish" or "duo";
    private Vector2 At(float dx=0,float dy=0)=>origin+new Vector2(dx,dy);
    private void Place(Player p,float dx=0,float dy=0)
    {
        p.Bottom=At(dx,dy);p.velocity=Vector2.Zero;p.fallStart=oy;p.fallStart2=oy;
    }
    private static void Aim(Player player,Vector2 aim,bool live=false,bool alt=false)
    {
        var cursor=aim-Main.screenPosition;
        Main.mouseX=(int)cursor.X; Main.mouseY=(int)cursor.Y;
        player.controlUseItem=alt||live;
        Main.mouseLeft=live;
        player.controlUseTile=Main.mouseRight=alt;
        if(!live&&!alt)player.releaseUseItem=true;
        if(!alt)Main.mouseRightRelease=true;
        if(alt && !player.mount.Active && player.itemAnimation==0)player.altFunctionUse=1;
    }
    private void Observe()
    {
        var p=Pilot;
        Record("pose",new{x=p.Bottom.X-origin.X,y=p.Bottom.Y-origin.Y,vx=p.velocity.X,vy=p.velocity.Y,hp=p.statLife,p.dead,mt=p.mount.Active,d=p.direction,
          mobs=Main.npc.Where(a=>a.active&&a.ModNPC?.Mod.Name=="Warhammer40kMod").Select(a=>new{type=a.ModNPC.Name,x=(int)(a.Center.X-origin.X),y=(int)(a.Center.Y-origin.Y),life=a.life}).ToArray()});
    }
}
