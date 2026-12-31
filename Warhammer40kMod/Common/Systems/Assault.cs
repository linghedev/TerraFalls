using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Necrons;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace Warhammer40kMod.Common.Systems;

public sealed partial class Crusade
{
    internal const int WaveTicks = 90 * 60;
    internal const int Radius = 1460;
    private static int T<TNpc>() where TNpc : ModNPC => ModContent.NPCType<TNpc>();
    // Slot order is deterministic. Each of the four warband officers is
    // guaranteed in the last rift wave even with only one defender.
    private int[] Formation() => (Theatre,Wave) switch
    {
        (Front.Hive,1) => [T<TyranidHormagaunt>(),T<Termagant>(),T<TyranidHormagaunt>(),T<Termagant>(),T<TyranidHormagaunt>()],
        (Front.Hive,2) => [T<TyranidWarrior>(),T<TyranidHormagaunt>(),T<Termagant>(),T<TyranidHormagaunt>(),T<Termagant>(),T<TyranidHormagaunt>()],
        (Front.Hive,_) => [T<TyranidWarrior>(),T<TyranidHormagaunt>(),T<Termagant>(),T<Termagant>(),T<TyranidWarrior>(),T<TyranidHormagaunt>(),T<Termagant>(),T<TyranidHormagaunt>()],
        (Front.Dynasty,1) => [T<Scarab>(),T<NecronWarrior>(),T<Scarab>(),T<FlayedOne>(),T<Scarab>()],
        (Front.Dynasty,2) => [T<FlayedOne>(),T<Scarab>(),T<NecronWarrior>(),T<FlayedOne>(),T<Scarab>(),T<NecronWarrior>()],
        (Front.Dynasty,_) => [T<NecronWarrior>(),T<FlayedOne>(),T<Scarab>(),T<Scarab>(),T<NecronWarrior>(),T<FlayedOne>(),T<NecronWarrior>(),T<Scarab>()],
        (Front.Rift,1) => [T<Nurgling>(),T<KhorneBloodletter>(),T<NurglePlaguebearer>(),T<SlaaneshDaemonette>(),T<TzeentchPinkHorror>()],
        (Front.Rift,2) => [T<ChaosSpaceMarine>(),T<KhorneBloodletter>(),T<TzeentchPinkHorror>(),T<Nurgling>(),T<NurglePlaguebearer>(),T<ChaosSpaceMarine>()],
        _ => [T<Berserker>(),T<PlagueMarine>(),T<Nurgling>(),T<RubricMarine>(),T<NoiseMarine>(),T<ChaosSpaceMarine>(),T<SlaaneshDaemonette>(),T<KhorneBloodletter>()]
    };

    internal static bool Ground(Vector2 from, out Vector2 floor, int width = 42, int height = 68, int rise = 8, int drop = 29)
    {
        floor = from;
        if (!Valid(from)) return false;
        int x = (int)from.X/16, y = (int)(from.Y+2)/16;
        // Search nearest to the intended level, rather than selecting a treetop
        // or roof above the player. No tiles are placed, flattened or removed.
        for (int d = 0; d <= Math.Max(rise,drop); d++)
        {
            for (int side = 0; side < (d == 0 ? 1 : 2); side++)
            {
                if (side == 1 && d > rise || side == 0 && d > drop) continue;
                int j = y + (side == 1 ? -d : d);
                if (!WorldGen.InWorld(x,j,20)) continue;
                var t = Main.tile[x,j];
                if (!t.HasUnactuatedTile || !(Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType])) continue;
                Vector2 point = new(x*16+8, j*16);
                Vector2 topleft = point - new Vector2(width/2f,height);
                if (Collision.SolidCollision(topleft,width,height) || Collision.LavaCollision(topleft,width,height)) continue;
                floor = point;
                return true;
            }
        }
        return false;
    }

    private int PlayersNear(Vector2 site)
    {
        int count = 0;
        foreach (var p in Main.ActivePlayers)
            if (!p.dead && !p.ghost && p.DistanceSQ(site) <= Radius*Radius) count++;
        return count;
    }

    internal void Start(Player player, Front front, bool sandbox, Vector2? prepared = null)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Active || Ending) return;
        if (!Ground(prepared ?? player.Bottom,out Vector2 ground))
        {
            Words.Tell(player,"Campaign.NoGround",Color.Orange);
            return;
        }
        Beacon = ground;
        Theatre = front;
        Sandbox = sandbox;
        if (++Serial == 0) Serial = 1;
        Integrity = 100;
        if (!sandbox) Cooldown = 0;
        _outside = 0;
        _party = Math.Clamp(PlayersNear(Beacon),1,4);
        Restoring = false;
        if (front == Front.Hive && !sandbox) DuskArmed = false;
        Prepare(1);
        Stage = AssaultPhase.Rally;
        Timer = 240;
        Words.Announce("Campaign.Start"+front,Hue(front));
        Cue();
        Sync();
    }

    private void Prepare(int index)
    {
        Wave = index;
        _total = Formation().Length + 2 * (_party-1);
        _fallen = _deployed = _saveTimer = _nextSpawn = 0;
    }

    private void Launch()
    {
        Stage = AssaultPhase.Fighting;
        Timer = _saveTimer > 0 ? _saveTimer : WaveTicks;
        _saveTimer = 0;
        _nextSpawn = 1;
        Words.Announce("Campaign.Wave",Hue(Theatre),Wave,_total);
        Cue();
        Sync();
    }

    private bool Deploy(int slot)
    {
        int[] choices = Formation();
        int type = choices[slot%choices.Length];
        int side = (slot + Wave) % 2 == 0 ? -1 : 1;
        int start = 360 + slot%4 * 54;
        for (int i = 0; i < 18; i++)
        {
            int offset = (i%2 == 0 ? 1 : -1) * side * (start + ((i/2)%2==0 ? 1 : -1) * (i/2)*15);
            if (!Ground(Beacon + Vector2.UnitX*offset,out var landing,46,68,15,18)) continue;
            if (type == T<Scarab>()) landing.Y -= 46;
            int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_assault"),
                (int)landing.X,(int)landing.Y,type);
            if (id >= Main.maxNPCs) return false;
            var n = Main.npc[id];
            n.Bottom = landing;
            var tag = n.GetGlobalNPC<BattleOrigin>();
            tag.Wave = Serial;
            tag.Slot = slot+1;
            tag.Test = Sandbox;
            n.direction = n.spriteDirection = landing.X > Beacon.X ? -1 : 1;
            n.velocity.X = n.direction * 2;
            n.TargetClosest(false);
            n.netUpdate = true;
            _deployed |= 1 << slot;
            BattleEffects.Burst(n.Center,Hue(Theatre),15,4);
            return true;
        }
        return false;
    }

    internal void Credit(BattleOrigin mark)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || mark.Wave != Serial ||
            mark.Slot < 1 || mark.Slot > _total) return;
        _fallen |= 1 << (mark.Slot-1);
        Sync();
    }

    private void Fight()
    {
        int near = 0, active = 0, present = 0;
        foreach (var n in Main.ActiveNPCs)
        {
            var tag = n.GetGlobalNPC<BattleOrigin>();
            if (tag.Wave != Serial) continue;
            if (n.DistanceSQ(Beacon) > 1840*1840)
            {
                BattleOrigin.Remove(n);
                continue;
            }
            active++;
            if (tag.Slot > 0) present |= 1 << (tag.Slot-1);
            float range = n.DistanceSQ(Beacon-Vector2.UnitY*23);
            if (range < 73*73) near++;
            // Nudge stragglers back if a runner drags the fight away.
            if (range > 704*704 && Math.Abs(n.velocity.X) < 7)
                n.velocity.X = MathHelper.Lerp(n.velocity.X,Math.Sign(Beacon.X-n.Center.X)*4.8f,.18f);
        }
        _deployed = present;
        if (Remaining == 0 && active == 0)
        {
            BattleOrigin.Clear(wave:Serial);
            if (Wave == 3) { Finish(true); return; }
            Prepare(Wave+1);
            Stage = AssaultPhase.Break;
            Timer = 220;
            Integrity = Math.Min(100, Integrity+9);
            Words.Announce("Campaign.Break",Color.LightGreen,Wave);
            Sync();
            return;
        }

        if (--_nextSpawn <= 0 && active < 6 + _party)
        {
            for (int i=0; i<_total; i++)
            {
                if (((_deployed|_fallen) & (1<<i)) != 0) continue;
                bool success = Deploy(i);
                _nextSpawn = success ? 42 - _party*4 : 60;
                break;
            }
        }
        if (near > 0 && Timer%90 == 0)
        {
            Integrity = Math.Max(0, Integrity-Math.Min(9,near*3));
            BattleEffects.Kick(Beacon,3);
            BattleEffects.Play("Alarm",Beacon,.32f);
            Sync();
        }
        if (--Timer <= 0 || Integrity <= 0) Finish(false);
    }

    private void Finish(bool win)
    {
        if (!Active) return;
        BattleOrigin.Clear(wave:Serial);
        Stage = win ? AssaultPhase.Won : AssaultPhase.Lost;
        Timer = 180;
        if (!Sandbox) Cooldown = win ? 2400 : 900;
        _outside = 0;
        Restoring = false;
        if (win && !Sandbox)
        {
            bool before = Complete;
            Defended |= (byte)(1 << ((int)Theatre-1));
            int reward = Theatre switch
            {
                Front.Hive => ModContent.ItemType<HiveSynapse>(),
                Front.Dynasty => ModContent.ItemType<DynastySigil>(),
                _ => ModContent.ItemType<RiftSeal>()
            };
            foreach (Player p in Main.ActivePlayers)
            {
                if (p.ghost || p.DistanceSQ(Beacon) > Radius*Radius) continue;
                var src = p.GetSource_GiftOrReward("wh40k_defense");
                p.QuickSpawnItem(src, reward, Theatre==Front.Rift ? 8 : 5);
                p.QuickSpawnItem(src,ModContent.ItemType<CeramiteBar>(),4);
            }
            FirstVictory(before);
        }
        Words.Announce(win ? "Campaign.Victory"+Theatre : "Campaign.Defeat",win ? Color.Gold : Color.OrangeRed);
        Cue();
        Sync();
    }

    internal void ResetTest()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || !Sandbox) return;
        BattleOrigin.Clear(wave:Serial);
        Stage = AssaultPhase.Idle;
        Theatre = Front.None;
        Timer = 0;
        Sandbox = false;
    }

    // A debug time jump must not consume a pending natural sunset order.
    internal void ObserveDebugClock() => _day = Main.dayTime;

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;
        if (Main.netMode == NetmodeID.Server) ExpireReservations();
        if (Cooldown>0) Cooldown--;
        if (_bossDelay>0) _bossDelay--;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (Timer > 0 && !Restoring) Timer--;
            return;
        }
        bool sunset = _day && !Main.dayTime;
        _day = Main.dayTime;
        if (sunset && DuskArmed && !Active && !Ending)
        {
            foreach (var p in Main.ActivePlayers)
            {
                if (p.dead || p.ghost || p.DistanceSQ(_duskSite)>Radius*Radius || Blocked(p,false)!=null) continue;
                Start(p,Front.Hive,false,_duskSite);
                break;
            }
        }
        if (Ending)
        {
            if (--Timer <= 0)
            {
                Theatre = Front.None;
                Stage = AssaultPhase.Idle;
                Sandbox = false;
                Sync();
            }
            return;
        }
        if (!Active) return;
        int participants = PlayersNear(Beacon);
        if (Restoring)
        {
            if (participants==0) return;
            Restoring = false;
            Words.Announce("Campaign.Resume",Hue(Theatre),Wave);
            Sync();
        }
        _outside = participants > 0 ? 0 : _outside+1;
        if (_outside==90) Words.Announce("Campaign.Abandon",Color.OrangeRed);
        if (_outside>=360) { Finish(false); return; }
        if (Stage == AssaultPhase.Fighting) Fight();
        else if (--Timer <= 0) Launch();
        if (Timer % 180 == 0) Sync();
    }
}
