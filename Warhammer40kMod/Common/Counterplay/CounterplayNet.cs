using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Common.Systems;

// Dedicated PacketKind 91 handler for Power Armor Counterplay multiplayer visual sync.
// Main integrator wires in FieldOrders.Receive (both Server & MultiplayerClient branches):
//   else if (kind == (PacketKind)91) ReceiveCounterplay(reader, sender);
// Damage & movement remain strictly within tML's native owning-client/server callbacks
// (no custom damage packets, zero duplicate damage).
internal static partial class FieldOrders
{
    internal const PacketKind CounterplayPacket = (PacketKind)91;

    private enum CounterplayNetOp : byte
    {
        ParryStart = 1,
        ParrySuccess = 2,
        ParryWhiff = 3,
        RiposteStrike = 4,
        EvadeStart = 5,
        EvadeGraze = 6,
        Cancel = 7
    }

    internal static void SendCounterplayParryStart(PowerSuit suit, sbyte facing)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        var packet = Packet(CounterplayPacket);
        packet.Write((byte)CounterplayNetOp.ParryStart);
        packet.Write((byte)suit);
        packet.Write(facing);
        packet.Send();
    }

    internal static void SendCounterplayParrySuccess(PowerSuit suit, sbyte facing)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        var packet = Packet(CounterplayPacket);
        packet.Write((byte)CounterplayNetOp.ParrySuccess);
        packet.Write((byte)suit);
        packet.Write(facing);
        packet.Send();
    }

    internal static void SendCounterplayParryWhiff(PowerSuit suit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        var packet = Packet(CounterplayPacket);
        packet.Write((byte)CounterplayNetOp.ParryWhiff);
        packet.Write((byte)suit);
        packet.Send();
    }

    internal static void SendCounterplayRiposteStrike(PowerSuit suit, Vector2 impactWorld, sbyte facing)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        if (!float.IsFinite(impactWorld.X) || !float.IsFinite(impactWorld.Y))
            return;
        var packet = Packet(CounterplayPacket);
        packet.Write((byte)CounterplayNetOp.RiposteStrike);
        packet.Write((byte)suit);
        packet.Write(impactWorld.X);
        packet.Write(impactWorld.Y);
        packet.Write(facing);
        packet.Send();
    }

    internal static void SendCounterplayEvadeStart(PowerSuit suit, Vector2 direction)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        direction = CounterplayPlayer.QuantizeToEightWay(direction, 1);
        var packet = Packet(CounterplayPacket);
        packet.Write((byte)CounterplayNetOp.EvadeStart);
        packet.Write((byte)suit);
        packet.Write(direction.X);
        packet.Write(direction.Y);
        packet.Send();
    }

    internal static void SendCounterplayEvadeGraze(PowerSuit suit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        var packet = Packet(CounterplayPacket);
        packet.Write((byte)CounterplayNetOp.EvadeGraze);
        packet.Write((byte)suit);
        packet.Send();
    }

    internal static void SendCounterplayCancel()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        var packet = Packet(CounterplayPacket);
        packet.Write((byte)CounterplayNetOp.Cancel);
        packet.Send();
    }

    // Standard ThreeFronts contract: PacketKind 91 -> ReceiveCounterplay(BinaryReader reader, int sender).
    internal static void ReceiveCounterplay(BinaryReader reader, int sender)
    {
        try
        {
            if (Main.netMode == NetmodeID.Server)
            {
                if ((uint)sender >= Main.maxPlayers)
                    return;
                Player actor = Main.player[sender];
                if (actor == null || !actor.active)
                    return;

                var cp = actor.GetModPlayer<CounterplayPlayer>();
                var op = (CounterplayNetOp)reader.ReadByte();

                if (op == CounterplayNetOp.Cancel)
                {
                    cp.CancelActiveStates(keepCooldowns: true, broadcast: false);
                    var fwd = Packet(CounterplayPacket);
                    fwd.Write((byte)sender);
                    fwd.Write((byte)CounterplayNetOp.Cancel);
                    fwd.Send(ignoreClient: sender);
                    return;
                }

                if (actor.dead || actor.ghost)
                    return;

                var claimedSuit = (PowerSuit)reader.ReadByte();
                PowerSuit actualSuit = cp.DetectCurrentSuit();
                if (claimedSuit == PowerSuit.None || claimedSuit != actualSuit)
                    return;

                if (actor.mount.Active || actor.GetModPlayer<WalkerPilot>().Model != Order.None)
                    return;

                switch (op)
                {
                    case CounterplayNetOp.ParryStart:
                    {
                        sbyte facing = reader.ReadSByte() < 0 ? (sbyte)-1 : (sbyte)1;
                        if (actor.CCed || !cp.ServerAllowParryStart(28))
                            return;
                        cp.StartParry(actualSuit, facing, fromNetwork: true);
                        var fwd = Packet(CounterplayPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)CounterplayNetOp.ParryStart);
                        fwd.Write((byte)actualSuit);
                        fwd.Write(facing);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case CounterplayNetOp.ParrySuccess:
                    {
                        sbyte facing = reader.ReadSByte() < 0 ? (sbyte)-1 : (sbyte)1;
                        if (actor.CCed || !cp.ServerAllowParrySuccess(28))
                            return;
                        cp.ApplyParrySuccess(actualSuit, facing, fromNetwork: true);
                        var fwd = Packet(CounterplayPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)CounterplayNetOp.ParrySuccess);
                        fwd.Write((byte)actualSuit);
                        fwd.Write(facing);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case CounterplayNetOp.ParryWhiff:
                    {
                        if (!cp.ServerAllowParryWhiff(28))
                            return;
                        cp.ClientReceiveWhiff(actualSuit);
                        var fwd = Packet(CounterplayPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)CounterplayNetOp.ParryWhiff);
                        fwd.Write((byte)actualSuit);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case CounterplayNetOp.RiposteStrike:
                    {
                        float x = reader.ReadSingle();
                        float y = reader.ReadSingle();
                        sbyte facing = reader.ReadSByte() < 0 ? (sbyte)-1 : (sbyte)1;
                        if (!float.IsFinite(x) || !float.IsFinite(y) || !cp.ServerAllowRipostePacket(20))
                            return;
                        Vector2 impact = new(x, y);
                        if (Vector2.DistanceSquared(impact, actor.Center) > 480f * 480f)
                            impact = actor.Center + Vector2.UnitX * facing * 48f;
                        cp.ApplyRiposteVisual(actualSuit, impact, facing);
                        var fwd = Packet(CounterplayPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)CounterplayNetOp.RiposteStrike);
                        fwd.Write((byte)actualSuit);
                        fwd.Write(impact.X);
                        fwd.Write(impact.Y);
                        fwd.Write(facing);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case CounterplayNetOp.EvadeStart:
                    {
                        float dx = reader.ReadSingle();
                        float dy = reader.ReadSingle();
                        if (!float.IsFinite(dx) || !float.IsFinite(dy) || actor.CCed || !cp.ServerAllowEvadeStart(36))
                            return;
                        Vector2 dir = CounterplayPlayer.QuantizeToEightWay(new Vector2(dx, dy), actor.direction);
                        cp.TryStartEvade(actualSuit, dir, fromNetwork: true);
                        var fwd = Packet(CounterplayPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)CounterplayNetOp.EvadeStart);
                        fwd.Write((byte)actualSuit);
                        fwd.Write(dir.X);
                        fwd.Write(dir.Y);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case CounterplayNetOp.EvadeGraze:
                    {
                        if (!cp.ServerAllowEvadeGraze(36))
                            return;
                        cp.ApplyEvadeGraze(actualSuit, fromNetwork: true);
                        var fwd = Packet(CounterplayPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)CounterplayNetOp.EvadeGraze);
                        fwd.Write((byte)actualSuit);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                }
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                byte who = reader.ReadByte();
                var op = (CounterplayNetOp)reader.ReadByte();

                bool validPlayer = who < Main.maxPlayers && Main.player[who] != null && Main.player[who].active;
                bool skip = !validPlayer || who == Main.myPlayer;
                Player target = validPlayer ? Main.player[who] : null;
                bool blockedLate = !skip && op != CounterplayNetOp.Cancel
                    && (target.dead || target.ghost || target.mount.Active || target.GetModPlayer<WalkerPilot>().Model != Order.None);

                if (skip || blockedLate)
                {
                    DrainClientPayload(reader, op);
                    return;
                }

                var cp = target.GetModPlayer<CounterplayPlayer>();
                switch (op)
                {
                    case CounterplayNetOp.Cancel:
                        cp.CancelActiveStates(keepCooldowns: true, broadcast: false);
                        break;
                    case CounterplayNetOp.ParryStart:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        sbyte facing = reader.ReadSByte();
                        if (suit != PowerSuit.None)
                            cp.StartParry(suit, facing, fromNetwork: true);
                        break;
                    }
                    case CounterplayNetOp.ParrySuccess:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        sbyte facing = reader.ReadSByte();
                        if (suit != PowerSuit.None)
                            cp.ApplyParrySuccess(suit, facing, fromNetwork: true);
                        break;
                    }
                    case CounterplayNetOp.ParryWhiff:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        if (suit != PowerSuit.None)
                            cp.ClientReceiveWhiff(suit);
                        break;
                    }
                    case CounterplayNetOp.RiposteStrike:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        float x = reader.ReadSingle();
                        float y = reader.ReadSingle();
                        sbyte facing = reader.ReadSByte();
                        if (suit != PowerSuit.None && float.IsFinite(x) && float.IsFinite(y))
                            cp.ApplyRiposteVisual(suit, new Vector2(x, y), facing);
                        break;
                    }
                    case CounterplayNetOp.EvadeStart:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        float dx = reader.ReadSingle();
                        float dy = reader.ReadSingle();
                        if (suit != PowerSuit.None && float.IsFinite(dx) && float.IsFinite(dy))
                            cp.TryStartEvade(suit, new Vector2(dx, dy), fromNetwork: true);
                        break;
                    }
                    case CounterplayNetOp.EvadeGraze:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        if (suit != PowerSuit.None)
                            cp.ApplyEvadeGraze(suit, fromNetwork: true);
                        break;
                    }
                }
            }
        }
        catch (EndOfStreamException)
        {
            // Safely drop truncated counterplay packets.
        }
    }

    private static void DrainClientPayload(BinaryReader reader, CounterplayNetOp op)
    {
        switch (op)
        {
            case CounterplayNetOp.ParryStart:
            case CounterplayNetOp.ParrySuccess:
                reader.ReadByte();
                reader.ReadSByte();
                break;
            case CounterplayNetOp.ParryWhiff:
            case CounterplayNetOp.EvadeGraze:
                reader.ReadByte();
                break;
            case CounterplayNetOp.RiposteStrike:
                reader.ReadByte();
                reader.ReadSingle();
                reader.ReadSingle();
                reader.ReadSByte();
                break;
            case CounterplayNetOp.EvadeStart:
                reader.ReadByte();
                reader.ReadSingle();
                reader.ReadSingle();
                break;
        }
    }
}
