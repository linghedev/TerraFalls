using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;

namespace Warhammer40kMod.Common.Chapters;

// Explicit single-player practice variant. The campaign's quota, loot, difficulty
// and network traffic are independent of this high-density rehearsal.
public sealed partial class ChapterWorld
{
    internal bool Deluge { get; private set; }
    private int reinforcements;

    internal void BeginDeluge(Player player)
    {
        if(Active || Main.netMode!=NetmodeID.SinglePlayer)return;
        Start(player,Chapter.Vigil,true);
        Deluge=Active && Vigil && Scene.Practice;
    }
    private void Spill()
    {
        if(!Deluge||!Vigil||!Scene.Practice||Main.netMode!=NetmodeID.SinglePlayer)return;
        int t=Scene.Age-476;
        if(t<0||t>=760||t%6!=0)return;
        int active=0,count=0;
        foreach(var unit in Main.ActiveNPCs){
            active++;
            if(Ours(unit))count++;
        }
        // Leave room for normal chapter waves, split horrors, town NPCs and the boss.
        int slots=Math.Min(Main.maxNPCs-34-active,116-count);
        for(int j=0;j<Math.Min(slots,t<102?5:3);j++){
            int k=reinforcements++;
            int side=(k%5<3)?-1:1;
            int type=(k%17) switch {
                0 or 7=>ModContent.NPCType<ChaosSpaceMarine>(),
                1 or 6 or 14=>ModContent.NPCType<KhorneBloodletter>(),
                2 or 13=>ModContent.NPCType<TzeentchBlueHorror>(),
                3=>ModContent.NPCType<PlagueMarine>(),
                4 or 15=>ModContent.NPCType<SlaaneshDaemonette>(),
                5 or 12=>ModContent.NPCType<NurglePlaguebearer>(),
                8=>ModContent.NPCType<Berserker>(),
                9=>ModContent.NPCType<TzeentchPinkHorror>(),
                10=>ModContent.NPCType<NoiseMarine>(),
                _=>ModContent.NPCType<Nurgling>()};
            var at=Scene.Center+new Vector2(side*(105+(k*137%329)),-(257+(k*73%197)));
            int id=NPC.NewNPC(new EntitySource_WorldEvent("wh40k_spawn"),(int)at.X,(int)at.Y,type);
            if((uint)id>=Main.maxNPCs)break;
            var n=Main.npc[id];
            var tag=n.GetGlobalNPC<BattleOrigin>();
            tag.Wave=Mark;tag.Slot=0;tag.Test=true;
            n.value=0;n.TargetClosest(false);
            n.GetGlobalNPC<WarpArrival>().Prepare(n,k,side,Scene.Center);
        }
    }
}

public sealed class WarpArrival : GlobalNPC
{
    public override bool InstancePerEntity=>true;
    private int elapsed,duration,seed;
    private Vector2 from,to;
    private bool gravity,collision;

    internal void Prepare(NPC n,int k,int side,Vector2 center)
    {
        seed=k;
        duration=k%4==0?83+k*37%62:187+k*113%238;
        from=n.Center;
        to=center+new Vector2(side*(64+k*97%335),-n.height*.5f-6);
        gravity=n.noGravity;collision=n.noTileCollide;
        n.noGravity=n.noTileCollide=true;
        n.direction=n.spriteDirection=-side;
        n.scale=.38f;
    }
    public override bool PreAI(NPC n)
    {
        if(duration==0)return true;
        if(++elapsed>=duration){
            duration=0;n.scale=1;n.noGravity=gravity;n.noTileCollide=collision;
            n.velocity=new Vector2(2*n.direction,0);
            return true;
        }
        float u=elapsed/(float)duration;
        float q=MathF.Sin(u*MathHelper.Pi);
        var p=Vector2.Lerp(from,to,u);
        p.X+=MathF.Sin(seed*3.71f+u*6)*q*107;
        p.Y-=q*(22+seed%81);
        n.velocity=p-n.Center;
        n.scale=.38f+.62f*Math.Min(1,u*3);
        n.spriteDirection=n.direction=n.Center.X<ChapterWorld.World.Scene.Center.X?1:-1;
        n.rotation=q*.12f*MathF.Sin(u*11+seed);
        if(elapsed==duration-1)n.rotation=0;
        if(elapsed%9==1&&!Main.dedServ){
            var d=Dust.NewDustPerfect(n.Center,DustID.Shadowflame,-n.velocity*.56f,75,default,1.27f);
            d.noGravity=true;
        }
        Lighting.AddLight(n.Center,.45f,.15f,.31f);
        return false;
    }
}
