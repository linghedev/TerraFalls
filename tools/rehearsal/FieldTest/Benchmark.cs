using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Support;
using Warhammer40kMod.Content.Projectiles;

namespace FieldTest;

// Optional local stress test. No timings include still capture, setup or menu loading.
// The sector between the two update hooks is a CPU time sample, not a GPU timer.
public sealed partial class Lab
{
    private int bench, shells, rockets;
    private long start;
    private readonly Samples calm=new(), battle=new();
    private Samples Sample => bench switch { >=91 and <=390 => calm, >=601 and <=2400 => battle, _ => null };
    private const string EndOfRange="Straight control, three paired hits, pink split, primary fire and cleanup";

    private sealed class Samples
    {
        private readonly List<(int step, double ms)> updates=new(1800), draws=new(1800);
        private readonly List<int> collections=new(12), reinforcements=new(24);
        private int lastGc=GC.CollectionCount(0);
        public void Spawned(int step) => reinforcements.Add(step);
        private long last;
        private int busiest, bullets;
        private static double Millis(long ticks) => ticks*1000d / Stopwatch.Frequency;
        internal void OnDraw(int step)
        {
            long now=Stopwatch.GetTimestamp();
            if(last!=0)draws.Add((step,Millis(now-last)));
            last=now;
        }
        internal void OnUpdate(long stamp,int step)
        {
            if (stamp!=0)updates.Add((step,Millis(Stopwatch.GetTimestamp()-stamp)));
            int gc=GC.CollectionCount(0);
            if(gc!=lastGc){ collections.Add(step); lastGc=gc; }
            int enemies=0, shots=0;
            foreach(var n in Main.ActiveNPCs)if(!n.friendly && n.ModNPC?.Mod.Name=="Warhammer40kMod")enemies++;
            foreach(var p in Main.ActiveProjectiles)if(p.ModProjectile?.Mod.Name=="Warhammer40kMod")shots++;
            busiest=Math.Max(enemies,busiest);
            bullets=Math.Max(shots,bullets);
        }
        private static object Stats(List<(int step, double ms)> values)
        {
            Require(values.Count>2,"Insufficient samples");
            values.Sort((a,b)=>a.ms.CompareTo(b.ms));
            double P(double q)=>Math.Round(values[(int)Math.Ceiling(values.Count*q)-1].ms,3);
            return new {count=values.Count,median=P(.5),p95=P(.95),p99=P(.99),max=P(1),
                peakTick=values[^1].step,over25=values.Count(v=>v.ms>25),over50=values.Count(v=>v.ms>50)};
        }
        internal object Result() => new {peakNpcs=busiest,peakShots=bullets,
            updateMs=Stats(updates),drawIntervalMs=Stats(draws),collections,reinforcements,
            windows=draws.GroupBy(v=>Math.Max(0,(v.step-601)/600)).OrderBy(g=>g.Key)
                .Select(g=>new {start=g.Min(v=>v.step),end=g.Max(v=>v.step),draw=Stats(g.ToList())}).ToArray()};
    }

    public override void PreUpdateEntities()
    {
        if(bench>0)start=Stopwatch.GetTimestamp();
    }

    public override void PostUpdateEverything()
    {
        if(Running && bench>0)Sample?.OnUpdate(start,bench);
    }

    private void Drive()
    {
        bool firing=bench==426 || bench is >=491 and <=2398;
        Pilot.controlUseItem=Main.mouseLeft=firing;
        if(!firing)Pilot.releaseUseItem=true;
        Main.mouseRight=Pilot.controlUseTile=bench is 609 or 820 or 1030 or 1240 or 1450 or 1660 or 1870 or 2080 or 2290;
        var aim=origin+new Vector2(bench%180<90?302:-263,-27)-Main.screenPosition;
        Main.mouseX=(int)aim.X;
        Main.mouseY=(int)aim.Y;
    }

    private void Stress()
    {
        ++bench;
        if(bench==2)
        {
            Pilot.Bottom=origin;
            Pilot.velocity=Vector2.Zero;
            Pilot.inventory[0]=new Item(ModContent.ItemType<KnightCore>());
            Pilot.inventory[1]=new Item(ItemID.HealingPotion,3);
            Pilot.selectedItem=0;
            Record("performance",new {mode="isolated, sound muted",Main.screenWidth,Main.screenHeight});
        }
        if(bench==490)
        {
            Require(Pilot.mount.Active,"Could not pilot Knight");
            Pilot.statLife=45;
            Pilot.selectedItem=1;
        }
        if(bench==534)
        {
            // Firing the cannon with a potion selected must never consume that potion.
            Record("fire",new {Pilot.potionDelay,held=Pilot.HeldItem.Name,potions=Pilot.inventory[1].stack,shells});
            Require(Pilot.potionDelay==0 && Pilot.inventory[1].stack==3,"An attack consumed the selected potion");
            int life=Pilot.statLife;
            Pilot.QuickHeal();
            Record("heal",new {life,after=Pilot.statLife,Pilot.potionDelay,potions=Pilot.inventory[1].stack});
            Require(Pilot.statLife>life && Pilot.potionDelay>0 && Pilot.inventory[1].stack==2,"Pilot heal failed");
            Pilot.QuickHeal();
            Require(Pilot.inventory[1].stack==2,"Potion delay was bypassed");
            Command("god");
            Command("rift");
        }
        if(bench>=560 && bench<=2360 && bench%40==0 &&
            Main.npc.Count(n=>n.active && !n.friendly && n.ModNPC?.Mod.Name=="Warhammer40kMod")<14)
        {
            Sample?.Spawned(bench);
            Command("spawn roster");
        }
        if(bench==2420)
        {
            Record("benchmark",new {calm=calm.Result(),battle=battle.Result(),shells,rockets});
            Require(Pilot.mount.Active && shells>=5 && rockets>=6,"Missing weapon input");
            Command("clear");
            Command("eject");
            Command("god");
        }
        if(bench==2460)
        {
            Require(!Pilot.mount.Active && unrelated.active,"Scoped cleanup or eject failed");
            Finish(true,EndOfRange+"; stress test, heal, cannon, rockets, cleanup and dismount.");
        }
    }
}
