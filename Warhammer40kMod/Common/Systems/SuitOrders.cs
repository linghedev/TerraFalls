using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Common.Systems;

// Dedicated PacketKind 80 handler for Power Armor / Thruster multiplayer synchronization.
// Integrator wires `else if (kind == (PacketKind)80) ReceiveArmor(reader, sender);` inside FieldOrders.Receive.
internal static partial class FieldOrders
{
    internal const PacketKind ArmorPacket = (PacketKind)80;

    private enum ArmorNetOp : byte
    {
        Donning = 1,
        Dash = 2,
        DiveStart = 3,
        DiveLand = 4,
        Cancel = 5
    }

    internal static void SendArmorDonning(PowerSuit suit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        var packet = Packet(ArmorPacket);
        packet.Write((byte)ArmorNetOp.Donning);
        packet.Write((byte)suit);
        packet.Send();
    }

    internal static void SendArmorDash(PowerSuit suit, Vector2 direction)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        direction = direction.SafeNormalize(Vector2.UnitX);
        var packet = Packet(ArmorPacket);
        packet.Write((byte)ArmorNetOp.Dash);
        packet.Write((byte)suit);
        packet.Write(direction.X);
        packet.Write(direction.Y);
        packet.Send();
    }

    internal static void SendArmorDiveStart(PowerSuit suit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        var packet = Packet(ArmorPacket);
        packet.Write((byte)ArmorNetOp.DiveStart);
        packet.Write((byte)suit);
        packet.Send();
    }

    internal static void SendArmorDiveLand(PowerSuit suit, float fallRatio)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || suit == PowerSuit.None)
            return;
        var packet = Packet(ArmorPacket);
        packet.Write((byte)ArmorNetOp.DiveLand);
        packet.Write((byte)suit);
        packet.Write(MathHelper.Clamp(fallRatio, 0f, 1f));
        packet.Send();
    }

    internal static void SendArmorCancel()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        var packet = Packet(ArmorPacket);
        packet.Write((byte)ArmorNetOp.Cancel);
        packet.Send();
    }

    // Standard contract per BRIEF.md: ReceiveArmor(BinaryReader reader, int sender) for PacketKind 80.
    internal static void ReceiveArmor(BinaryReader reader, int sender)
    {
        try
        {
            if (Main.netMode == NetmodeID.Server)
            {
                if ((uint)sender >= Main.maxPlayers)
                    return;
                Player actor = Main.player[sender];
                if (!actor.active || actor.dead || actor.ghost)
                    return;

                var armor = actor.GetModPlayer<PowerArmor>();
                var op = (ArmorNetOp)reader.ReadByte();

                if (op == ArmorNetOp.Cancel)
                {
                    armor.CancelManeuvers(broadcast: false);
                    var fwd = Packet(ArmorPacket);
                    fwd.Write((byte)sender);
                    fwd.Write((byte)ArmorNetOp.Cancel);
                    fwd.Send(ignoreClient: sender);
                    return;
                }

                var claimedSuit = (PowerSuit)reader.ReadByte();
                if (claimedSuit == PowerSuit.None || claimedSuit != armor.Suit)
                    return;

                if (actor.GetModPlayer<WalkerPilot>().Model != Order.None)
                    return;

                switch (op)
                {
                    case ArmorNetOp.Donning:
                    {
                        if (actor.mount.Active)
                            return;
                        armor.StartDonningSequence(claimedSuit, fromNetwork: true);
                        var fwd = Packet(ArmorPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)ArmorNetOp.Donning);
                        fwd.Write((byte)claimedSuit);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case ArmorNetOp.Dash:
                    {
                        float dx = reader.ReadSingle();
                        float dy = reader.ReadSingle();
                        if (!float.IsFinite(dx) || !float.IsFinite(dy) || !armor.CanUseThrusterAbilities)
                            return;
                        Vector2 dir = new Vector2(dx, dy).SafeNormalize(Vector2.UnitX * actor.direction);
                        armor.StartDash(dir, fromNetwork: true);
                        var fwd = Packet(ArmorPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)ArmorNetOp.Dash);
                        fwd.Write((byte)claimedSuit);
                        fwd.Write(dir.X);
                        fwd.Write(dir.Y);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case ArmorNetOp.DiveStart:
                    {
                        if (!armor.CanUseThrusterAbilities || actor.gravDir != 1f)
                            return;
                        armor.StartDive(fromNetwork: true);
                        var fwd = Packet(ArmorPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)ArmorNetOp.DiveStart);
                        fwd.Write((byte)claimedSuit);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                    case ArmorNetOp.DiveLand:
                    {
                        float ratio = reader.ReadSingle();
                        if (!float.IsFinite(ratio) || actor.mount.Active)
                            return;
                        ratio = MathHelper.Clamp(ratio, 0f, 1f);
                        armor.TriggerDiveSlamImpact(ratio, fromNetwork: true);
                        var fwd = Packet(ArmorPacket);
                        fwd.Write((byte)sender);
                        fwd.Write((byte)ArmorNetOp.DiveLand);
                        fwd.Write((byte)claimedSuit);
                        fwd.Write(ratio);
                        fwd.Send(ignoreClient: sender);
                        break;
                    }
                }
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                byte who = reader.ReadByte();
                if (who >= Main.maxPlayers)
                    return;
                var op = (ArmorNetOp)reader.ReadByte();
                Player target = Main.player[who];
                bool skipAll = !target.active || who == Main.myPlayer;
                bool blockedLateAction = !skipAll && op != ArmorNetOp.Cancel &&
                    (target.dead || target.ghost || target.mount.Active || target.GetModPlayer<WalkerPilot>().Model != Order.None);
                if (skipAll || blockedLateAction)
                {
                    // Drain remaining bytes cleanly if needed.
                    if (op == ArmorNetOp.Donning || op == ArmorNetOp.DiveStart) reader.ReadByte();
                    else if (op == ArmorNetOp.Dash) { reader.ReadByte(); reader.ReadSingle(); reader.ReadSingle(); }
                    else if (op == ArmorNetOp.DiveLand) { reader.ReadByte(); reader.ReadSingle(); }
                    return;
                }

                var armor = target.GetModPlayer<PowerArmor>();
                switch (op)
                {
                    case ArmorNetOp.Cancel:
                        armor.CancelManeuvers(broadcast: false);
                        break;
                    case ArmorNetOp.Donning:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        if (suit != PowerSuit.None && !target.mount.Active)
                            armor.StartDonningSequence(suit, fromNetwork: true);
                        break;
                    }
                    case ArmorNetOp.Dash:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        float dx = reader.ReadSingle();
                        float dy = reader.ReadSingle();
                        if (suit != PowerSuit.None && float.IsFinite(dx) && float.IsFinite(dy))
                            armor.StartDash(new Vector2(dx, dy), fromNetwork: true);
                        break;
                    }
                    case ArmorNetOp.DiveStart:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        if (suit != PowerSuit.None)
                            armor.StartDive(fromNetwork: true);
                        break;
                    }
                    case ArmorNetOp.DiveLand:
                    {
                        var suit = (PowerSuit)reader.ReadByte();
                        float ratio = reader.ReadSingle();
                        if (suit != PowerSuit.None && float.IsFinite(ratio))
                            armor.TriggerDiveSlamImpact(MathHelper.Clamp(ratio, 0f, 1f), fromNetwork: true);
                        break;
                    }
                }
            }
        }
        catch (EndOfStreamException)
        {
            // Ignore truncated armor packets safely.
        }
    }
}
