using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Warhammer40kMod.Common.Combat;

// The event token and boss owner travel down the NPC/projectile source chain.
// Cleanup is scoped to one fight. A natural monster of the same type never matches.
public sealed class BattleOrigin : GlobalNPC
{
    public override bool InstancePerEntity => true;
    internal ushort Wave;
    internal int Slot;
    internal byte Master; // boss index + 1, zero = not a minion
    internal bool Test;
    internal int Trial;
    internal bool HasTag => Wave != 0 || Master != 0 || Test;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (npc.ModNPC?.Mod != Mod) return;
        if (source is EntitySource_Parent { Entity: NPC parent })
        {
            var tag = parent.GetGlobalNPC<BattleOrigin>();
            Wave = tag.Wave;
            Master = parent.boss ? (byte)(parent.whoAmI + 1) : tag.Master;
            Test = tag.Test;
            Trial = tag.Trial;
        }
        else Test = source?.Context == "wh40k_spawn";
    }

    public override bool PreAI(NPC npc) => Trial==0 || !Systems.ProvingGround.Range.Hold(npc,this);

    public override void PostAI(NPC npc)
    {
        if (Trial != 0) Systems.ProvingGround.Range.Platform(npc,this);
    }

    // Boss reinforcements are combat hazards, not an unlimited loot source.
    public override bool PreKill(NPC npc)
    {
        if (!Test) return Master == 0 || npc.boss;
        // Practice still exercises phase changes and split-on-death, without
        // coins, loot, world progression or a new source of boss materials.
        if (npc.ModNPC is Content.NPCs.Chaos.TzeentchPinkHorror pink) pink.Split();
        if (npc.boss) Clear(master:npc.whoAmI+1);
        if (Wave != 0) Credit(npc);
        return false;
    }

    public override void OnKill(NPC npc)
    {
        if (Wave != 0) Credit(npc);
    }

    private void Credit(NPC npc)
    {
        if (Chapters.ChapterWorld.World.Active) Chapters.ChapterWorld.World.Death(npc, this);
        else Systems.Crusade.World.Credit(this);
    }

    public override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
    {
        bits.WriteBit(Wave != 0 || Master != 0);
        if (Wave == 0 && Master == 0) return;
        writer.Write(Wave);
        writer.Write(Master);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader)
    {
        bool tagged = bits.ReadBit();
        Wave = tagged ? reader.ReadUInt16() : (ushort)0;
        Master = tagged ? reader.ReadByte() : (byte)0;
    }

    internal static void Remove(NPC npc)
    {
        npc.life = 0;
        npc.active = false;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
    }

    internal static void Clear(ushort wave = 0, int master = 0, bool tests = false, int trial = 0)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        foreach (var n in Main.ActiveNPCs)
        {
            var tag = n.GetGlobalNPC<BattleOrigin>();
            if (wave != 0 && tag.Wave == wave || master != 0 && tag.Master == master ||
                tests && tag.Test || trial != 0 && tag.Trial == trial) Remove(n);
        }
        ClearFire(wave, master, tests, trial);
    }

    internal static void ClearFire(ushort wave, int master, bool tests = false, int trial = 0)
    {
        CancelShots(wave,master,tests,trial);
        if (Main.netMode == NetmodeID.Server && (master!=0 || wave!=0))
        {
            // A pool may have expired on the server one tick before a client.
            // Also clear locally simulated shots with this fight's tag.
            var packet = Systems.FieldOrders.Packet(Systems.PacketKind.ClearHazards);
            packet.Write(wave);
            packet.Write((byte)master);
            packet.Send();
        }
    }

    internal static void CancelShots(ushort wave, int master, bool tests=false, int trial=0)
    {
        foreach (var p in Main.ActiveProjectiles)
        {
            if (!p.TryGetGlobalProjectile<ShotOrigin>(out var tag)) continue;
            if (wave != 0 && tag.Wave == wave || master != 0 && tag.Master == master ||
                tests && tag.Test || trial != 0 && tag.Trial == trial)
            {
                // A canceled training round must not detonate on cleanup.
                tag.Canceled = true;
                // PreKill=false skips vanilla's kill packet as well as the
                // explosion. Retire the same projectile on every peer.
                if (Main.netMode==NetmodeID.Server)
                    NetMessage.SendData(MessageID.KillProjectile,number:p.identity,number2:p.owner);
                p.Kill();
            }
        }
    }
}

public sealed class ShotOrigin : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.ModProjectile?.Mod == Mod;
    internal ushort Wave;
    internal byte Master;
    internal bool Test, Canceled;
    internal int Trial;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (source?.Context=="wh40k_test_support") Test = true;
        else if (source is EntitySource_Parent { Entity: NPC parent })
        {
            var tag = parent.GetGlobalNPC<BattleOrigin>();
            Wave = tag.Wave;
            Master = parent.boss ? (byte)(parent.whoAmI + 1) : tag.Master;
            Test = tag.Test;
            Trial = tag.Trial;
        }
        else if (source is EntitySource_Parent { Entity: Player } &&
            projectile.ModProjectile is Content.Projectiles.PlasmaBoltProjectile)
        {
            Systems.ProvingGround.Range.Register(projectile,this);
        }
        else if (source is EntitySource_Parent { Entity: Projectile shot } &&
            shot.TryGetGlobalProjectile<ShotOrigin>(out var origin))
        {
            Wave = origin.Wave;
            Master = origin.Master;
            Test = origin.Test;
            Trial = origin.Trial;
        }
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bits, BinaryWriter writer)
    {
        bool tagged = Main.netMode==NetmodeID.Server && (Wave!=0 || Master!=0);
        bits.WriteBit(tagged);
        if (!tagged) return;
        writer.Write(Wave);
        writer.Write(Master);
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bits, BinaryReader reader)
    {
        bool tagged = bits.ReadBit();
        ushort wave = tagged?reader.ReadUInt16():(ushort)0;
        byte master = tagged?reader.ReadByte():(byte)0;
        if (Main.netMode!=NetmodeID.MultiplayerClient) return;
        Wave = wave;
        Master = master;
    }

    public override bool PreKill(Projectile projectile, int timeLeft) => !Canceled;
}
