using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Oaths;

namespace Warhammer40kMod.Common.Systems;

internal enum OathNetOp : byte
{
    RestoreState = 1,
    HitReport = 2,
    HurtNotice = 3,
    SyncFullState = 10,
    SyncProgress = 11,
    OathCompleted = 12,
    SyncPeerHonors = 13,
    OathHeal = 14,
    StreakReset = 15,
    BonusTrigger = 16
}

// Partial extension of FieldOrders for PacketKind 92 (Legion Battlefield Oaths).
// Integrator wires `(PacketKind)92 => ReceiveOaths(reader, sender)` into FieldOrders.Receive.
internal static partial class FieldOrders
{
    internal const PacketKind OathsPacketKind = (PacketKind)92;

    private static ModPacket OathsPacket(OathNetOp op)
    {
        ModPacket packet = Packet(OathsPacketKind);
        packet.Write((byte)op);
        return packet;
    }

    // --- Client -> Server ---

    internal static void SendOathRestore(uint honoredMask, int[] progress)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        ModPacket packet = OathsPacket(OathNetOp.RestoreState);
        packet.Write(honoredMask & LegionCatalog.AllMask);
        for (int i = 0; i < OathCatalog.Count; i++)
        {
            int val = progress != null && i < progress.Length ? progress[i] : 0;
            packet.Write((ushort)Math.Clamp(val, 0, OathCatalog.All[i].Target));
        }
        packet.Send();
    }

    internal static void SendOathHitReport(int npcIndex, short projIdentity, bool isCrit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        if ((uint)npcIndex >= Main.maxNPCs)
            return;

        ModPacket packet = OathsPacket(OathNetOp.HitReport);
        packet.Write((short)npcIndex);
        packet.Write(projIdentity);
        packet.Write(isCrit);
        packet.Send();
    }

    internal static void SendOathHurtNotice()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        ModPacket packet = OathsPacket(OathNetOp.HurtNotice);
        packet.Send();
    }

    // --- Server -> Client ---

    internal static void SendOathFullSync(OathPlayer op)
    {
        if (Main.netMode != NetmodeID.Server || op?.Player == null || !op.Player.active)
            return;

        ModPacket packet = OathsPacket(OathNetOp.SyncFullState);
        packet.Write(op.HonoredMask & LegionCatalog.AllMask);
        for (int i = 0; i < OathCatalog.Count; i++)
            packet.Write((ushort)Math.Clamp(op.GetRawProgress((LegionId)i), 0, OathCatalog.All[i].Target));
        packet.Send(op.Player.whoAmI);
    }

    internal static void SendOathProgress(OathPlayer op, LegionId id, int value)
    {
        if (Main.netMode != NetmodeID.Server || op?.Player == null || !op.Player.active || !OathCatalog.IsValid(id))
            return;

        ModPacket packet = OathsPacket(OathNetOp.SyncProgress);
        packet.Write((byte)id);
        packet.Write((ushort)Math.Clamp(value, 0, OathCatalog.Get(id).Target));
        packet.Send(op.Player.whoAmI);
    }

    internal static void SendOathCompleted(OathPlayer op, LegionId id)
    {
        if (Main.netMode != NetmodeID.Server || op?.Player == null || !op.Player.active || !OathCatalog.IsValid(id))
            return;

        ModPacket packet = OathsPacket(OathNetOp.OathCompleted);
        packet.Write((byte)id);
        packet.Send(op.Player.whoAmI);
    }

    internal static void BroadcastOathPeerHonors(OathPlayer op, int toWho = -1)
    {
        if (Main.netMode != NetmodeID.Server || op?.Player == null || !op.Player.active)
            return;

        ModPacket packet = OathsPacket(OathNetOp.SyncPeerHonors);
        packet.Write((byte)op.Player.whoAmI);
        packet.Write(op.HonoredMask & LegionCatalog.AllMask);
        packet.Send(toWho, ignoreClient: toWho == -1 ? op.Player.whoAmI : -1);
    }

    internal static void SendOathHeal(Player actor, byte amount)
    {
        if (Main.netMode != NetmodeID.Server || actor == null || !actor.active || amount == 0)
            return;

        ModPacket packet = OathsPacket(OathNetOp.OathHeal);
        packet.Write((byte)Math.Clamp((int)amount, 1, 10));
        packet.Send(actor.whoAmI);
    }

    internal static void SendOathStreakReset(OathPlayer op, bool notify)
    {
        if (Main.netMode != NetmodeID.Server || op?.Player == null || !op.Player.active)
            return;

        ModPacket packet = OathsPacket(OathNetOp.StreakReset);
        packet.Write(notify);
        packet.Send(op.Player.whoAmI);
    }

    internal static void SendOathBonusTrigger(Player actor, byte bonusKind)
    {
        if (Main.netMode != NetmodeID.Server || actor == null || !actor.active || bonusKind == 0)
            return;

        ModPacket packet = OathsPacket(OathNetOp.BonusTrigger);
        packet.Write(bonusKind);
        packet.Send(actor.whoAmI);
    }

    // --- Packet 92 Dispatch ---

    internal static void ReceiveOaths(BinaryReader reader, int sender)
    {
        try
        {
            var op = (OathNetOp)reader.ReadByte();
            if (Main.netMode == NetmodeID.Server)
            {
                if ((uint)sender >= Main.maxPlayers)
                    return;
                Player player = Main.player[sender];
                if (player == null || !player.active)
                    return;
                var oathPlayer = player.GetModPlayer<OathPlayer>();

                switch (op)
                {
                    case OathNetOp.RestoreState:
                    {
                        uint savedMask = reader.ReadUInt32();
                        ushort[] savedProgress = new ushort[OathCatalog.Count];
                        for (int i = 0; i < OathCatalog.Count; i++)
                            savedProgress[i] = reader.ReadUInt16();
                        oathPlayer.ServerHandleRestore(savedMask, savedProgress);
                        break;
                    }
                    case OathNetOp.HitReport:
                    {
                        short npcIndex = reader.ReadInt16();
                        short projIdentity = reader.ReadInt16();
                        bool isCrit = reader.ReadBoolean();
                        if (player.dead || player.ghost)
                            return;
                        oathPlayer.ServerHandleHitReport(npcIndex, projIdentity, isCrit);
                        break;
                    }
                    case OathNetOp.HurtNotice:
                    {
                        oathPlayer.ServerBreakUnscathedStreak(silent: player.dead || player.ghost);
                        break;
                    }
                }
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                Player local = Main.LocalPlayer;
                if (local == null || !local.active)
                    return;
                var localOath = local.GetModPlayer<OathPlayer>();

                switch (op)
                {
                    case OathNetOp.SyncFullState:
                    {
                        uint honoredMask = reader.ReadUInt32();
                        ushort[] progress = new ushort[OathCatalog.Count];
                        for (int i = 0; i < OathCatalog.Count; i++)
                            progress[i] = reader.ReadUInt16();
                        localOath.ClientReceiveFullSync(honoredMask, progress);
                        break;
                    }
                    case OathNetOp.SyncProgress:
                    {
                        byte rawLegion = reader.ReadByte();
                        ushort value = reader.ReadUInt16();
                        if (rawLegion < OathCatalog.Count)
                            localOath.ClientReceiveProgress((LegionId)rawLegion, value);
                        break;
                    }
                    case OathNetOp.OathCompleted:
                    {
                        byte rawLegion = reader.ReadByte();
                        if (rawLegion < OathCatalog.Count)
                            localOath.ClientReceiveComplete((LegionId)rawLegion);
                        break;
                    }
                    case OathNetOp.SyncPeerHonors:
                    {
                        byte who = reader.ReadByte();
                        uint honoredMask = reader.ReadUInt32();
                        if (who >= Main.maxPlayers || who == Main.myPlayer)
                            return;
                        Player target = Main.player[who];
                        if (target != null && target.active)
                            target.GetModPlayer<OathPlayer>().ClientReceivePeerHonors(honoredMask);
                        break;
                    }
                    case OathNetOp.OathHeal:
                    {
                        byte amount = reader.ReadByte();
                        localOath.ClientReceiveHeal(amount);
                        break;
                    }
                    case OathNetOp.StreakReset:
                    {
                        bool notify = reader.ReadBoolean();
                        localOath.ClientReceiveStreakReset(notify);
                        break;
                    }
                    case OathNetOp.BonusTrigger:
                    {
                        byte bonusKind = reader.ReadByte();
                        localOath.ApplyKillBonusLocal(bonusKind);
                        break;
                    }
                }
            }
        }
        catch (EndOfStreamException)
        {
            // Safely ignore truncated packets.
        }
    }
}
