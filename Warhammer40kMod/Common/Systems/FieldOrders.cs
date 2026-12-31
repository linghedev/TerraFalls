using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Content.Items.Relics;

namespace Warhammer40kMod.Common.Systems;

public enum Front : byte { None, Rift, Hive, Dynasty }
public enum Order : byte
{
    None, Rift, Hive, Dynasty,
    Blood, Plague, Change, Secrets, Tyrant, Overlord, Dusk,
    Supply, Airstrike, Orbital, Dreadnought, Knight
}

internal static class Words
{
    internal const string Root = "Mods.Warhammer40kMod.";

    // MouseText reserves extra space below its Han glyphs. Offset their visual
    // center without pushing numbers, key labels or Latin text off the baseline.
    internal static float CenterOffset(string label)
    {
        foreach (char c in label)
            if (c is >= '\u3400' and <= '\u9fff') return 8f;
        return 4f;
    }
    internal static string Text(string key, params object[] args) => Language.GetTextValue(Root + key, args);

    // Nested labels must be resolved on the receiving client, not in the
    // dedicated server's fallback language.
    internal static object Arg(string key) => Main.netMode == NetmodeID.Server
        ? NetworkText.FromKey(Root + key) : Text(key);

    internal static void Tell(Player p, string key, Color color, params object[] args)
    {
        if (Ascension.SignalsFeed.TryPersonal(p,key,color,args)) return;
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Root + key, args), color, p.whoAmI);
        else if (p.whoAmI == Main.myPlayer)
            Main.NewText(Text(key, args), color);
    }

    internal static void Announce(string key, Color color, params object[] args)
    {
        if (Ascension.SignalsFeed.TryCue(key, color, args)) return;
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(Root + key, args), color);
        else if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(Text(key, args), color);
    }
}

internal enum PacketKind : byte { Use, State, WalkerInput, WalkerState, ClearHazards, ReturningPilot, AuthorizedShot, Complete }

// Requests carry an order and cursor, never a player id, reward, damage value
// or a debug flag. The server authenticates the selected item and actor.
internal static partial class FieldOrders
{
    internal static ModPacket Packet(PacketKind kind)
    {
        ModPacket packet = ModContent.GetInstance<Warhammer40kMod>().GetPacket();
        packet.Write((byte)kind);
        return packet;
    }

    internal static void Request(Player player, Order order)
    {
        if (player.whoAmI != Main.myPlayer) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            var packet = Packet(PacketKind.Use);
            packet.Write((byte)order);
            packet.Write(Main.MouseWorld.X);
            packet.Write(Main.MouseWorld.Y);
            packet.Send();
        }
        else Execute(player, order, Main.MouseWorld);
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        try
        {
            var kind = (PacketKind)reader.ReadByte();
            if (kind == (PacketKind)93) { Ascension.Conquest.Receive(reader, sender); return; }
            if (kind == (PacketKind)92) { ReceiveOaths(reader, sender); return; }
            if (kind == (PacketKind)91) { ReceiveCounterplay(reader, sender); return; }
            if (kind == (PacketKind)90) { Chapters.ChapterWorld.Receive(reader, sender); return; }
            if (Main.netMode == NetmodeID.Server)
            {
                if ((uint)sender >= Main.maxPlayers) return;
                Player p = Main.player[sender];
                if (p == null || !p.active) return;

                if (kind == LegionsPacketKind)
                {
                    // Legions RestoreState is permitted for active joining/respawning players;
                    // SelectRequest and CastRequest enforce !dead && !ghost inside ReceiveLegions.
                    ReceiveLegions(reader, sender);
                    return;
                }

                if (p.dead || p.ghost) return;
                if (kind == ArmorPacket) ReceiveArmor(reader, sender);
                else if (kind == PacketKind.ReturningPilot)
                {
                    p.GetModPlayer<Players.WalkerPilot>().RestoreTimers(reader.ReadUInt16(),reader.ReadUInt16());
                }
                else if (kind == PacketKind.Use)
                {
                    var order = (Order)reader.ReadByte();
                    Vector2 pos = new(reader.ReadSingle(),reader.ReadSingle());
                    if (p.HeldItem.ModItem is not FieldToken token || token.Command != order ||
                        !float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || p.noItems || p.CCed ||
                        p.GetModPlayer<Players.WalkerPilot>().Model!=Order.None) return;
                    var limits = p.GetModPlayer<OrderLimit>();
                    if (limits.Delay > 0) return;
                    limits.Delay = 14;
                    Execute(p, order, pos);
                }
                else if (kind == PacketKind.WalkerInput) ReadInput(p, reader);
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                if (kind == PacketKind.State) Crusade.World.NetReceive(reader);
                else if (kind == PacketKind.WalkerState) ReadWalker(reader);
                else if (kind == PacketKind.AuthorizedShot) ReadShot(reader);
                else if (kind == PacketKind.Complete) Graphics.VictoryDisplay.Celebrate();
                else if (kind == PacketKind.ClearHazards)
                    BattleOrigin.CancelShots(reader.ReadUInt16(), reader.ReadByte());
                else if (kind == ArmorPacket) ReceiveArmor(reader, sender);
                else if (kind == LegionsPacketKind) ReceiveLegions(reader, sender);
            }
        }
        catch (EndOfStreamException) { /* Ignore truncated requests. */ }
    }

    internal static void Execute(Player actor, Order order, Vector2 cursor, bool debug = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !actor.active || actor.dead || actor.ghost) return;
        bool sandbox = debug && Main.netMode == NetmodeID.SinglePlayer;
        if (order >= Order.Supply) { Support(actor, order, cursor, sandbox); return; }
        var world = Crusade.World;
        if (order == Order.Dusk) { world.ArmAtDusk(actor); return; }
        string failure = world.Blocked(actor, sandbox);
        if (failure != null)
        {
            Words.Tell(actor, "Campaign." + failure, Color.Orange, (world.Cooldown + 59) / 60);
            return;
        }
        if (order is >= Order.Rift and <= Order.Dynasty) world.Start(actor, (Front)order, sandbox);
        else if (order is >= Order.Blood and <= Order.Overlord) world.Summon(actor, order, sandbox);
    }

    static partial void Support(Player actor, Order order, Vector2 cursor, bool sandbox);
    static partial void ReadInput(Player player, BinaryReader reader);
    static partial void ReadWalker(BinaryReader reader);
}

public sealed class OrderLimit : ModPlayer
{
    internal int Delay;
    public override void PostUpdate() { if (Delay > 0) Delay--; }
}
