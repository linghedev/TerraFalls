using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Relics;

namespace Warhammer40kMod.Common.Chapters;

public sealed partial class ChapterWorld
{
    private const PacketKind Channel = (PacketKind)90;
    private const byte Snapshot = 0, Fire = 1, Borrow = 3;

    private bool CanCall(Player p) => Scene.Story == Chapter.Brood && Scene.Phase is Act.Descent or Act.Duel
        && Nearby(p) && !p.CCed && !p.noItems && p.GetModPlayer<WalkerPilot>().Model == Order.None;

    internal static void RequestLoan(Player p)
    {
        if (Main.dedServ || p.whoAmI != Main.myPlayer || !World.CanCall(p)) return;
        if (Main.netMode == NetmodeID.SinglePlayer) { World.BorrowWalker(p); return; }
        var packet = FieldOrders.Packet(Channel);
        packet.Write(Borrow);
        packet.Write(World.Mark);
        packet.Send();
    }

    internal static void Request(Player player, Chapter story)
    {
        if (player.whoAmI != Main.myPlayer || player.CCed || player.noItems ||
            player.GetModPlayer<WalkerPilot>().Model != Order.None) return;
        if (Main.netMode == NetmodeID.SinglePlayer) World.Start(player, story, false);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            // One byte declares intent. The server owns the location, party,
            // equipment check, marks, cooldowns and rewards.
            var packet = FieldOrders.Packet(Channel);
            packet.Write((byte)story);
            packet.Send();
        }
    }

    internal static void Receive(BinaryReader r, int sender)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            if ((uint)sender >= Main.maxPlayers || !Living(Main.player[sender])) return;
            var player = Main.player[sender];
            if (player.CCed || player.noItems || player.GetModPlayer<WalkerPilot>().Model != Order.None) return;
            byte op = r.ReadByte();
            var limit = player.GetModPlayer<OrderLimit>();
            if (limit.Delay > 0) return;
            if (op == Borrow)
            {
                if (r.ReadUInt16() != World.Mark || !World.CanCall(player)) return;
                limit.Delay = 16;
                World.BorrowWalker(player);
                return;
            }
            var requested = (Chapter)op;
            bool valid = requested switch
            {
                Chapter.Vigil => player.HeldItem.ModItem is ShiftingEye,
                Chapter.Brood => player.HeldItem.ModItem is BroodFang,
                _ => false
            };
            if (!valid) return;
            limit.Delay = 16;
            World.Start(player, requested, false);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            switch (r.ReadByte())
            {
                case Snapshot: World.NetReceive(r); break;
                case Fire:
                    if (r.ReadUInt16() != World.Mark) return;
                    ChapterEffects.Flash(ReadPoint(r), ReadPoint(r));
                    break;
            }
        }
    }

    private static Vector2 ReadPoint(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());

    private static void Point(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }

    private void Tracer(Vector2 from, Vector2 to)
    {
        if (Main.netMode == NetmodeID.SinglePlayer) { ChapterEffects.Flash(from, to); return; }
        var packet = FieldOrders.Packet(Channel);
        packet.Write(Fire);
        packet.Write(Mark);
        Point(packet, from);
        Point(packet, to);
        packet.Send();
    }

    private void Sync()
    {
        if (Main.netMode != NetmodeID.Server) return;
        var packet = FieldOrders.Packet(Channel);
        packet.Write(Snapshot);
        NetSend(packet);
        packet.Send();
    }

    // NetSend is also tML's world sync path for joining midway through a chapter.
    public override void NetSend(BinaryWriter w)
    {
        var s = Scene;
        w.Write(Victories); w.Write(Mark); w.Write((byte)s.Story);
        if (!Active) return;
        w.Write((byte)s.Phase); w.Write(s.Tick); w.Write(s.Age);
        Point(w, s.Center); Point(w, s.Left); Point(w, s.Right);
        w.Write((byte)s.LeftLife); w.Write((byte)s.RightLife);
        w.Write((byte)s.Quota); w.Write((byte)s.Kills); w.Write((short)s.BossIndex);
        w.Write((byte)s.Threat); Point(w, s.Focus); w.Write((byte)s.GazeTick);
        w.Write((short)s.Breach); Point(w, s.Eruption); w.Write((byte)s.EruptionTick);
        w.Write(s.Fade); w.Write((ushort)Away); w.Write((short)_gazer);
        if (s.Breach > 0) Point(w, BrokenAt);
        if (s.Story == Chapter.Brood && s.Phase is Act.Descent or Act.Duel)
        {
            // Terraria reserves 255 for the server. Only send occupied slots.
            if (_issued.Count != 0)
                foreach (var p in Main.ActivePlayers)
                    if (HasUsedLoan(p)) w.Write((byte)p.whoAmI);
            w.Write(byte.MaxValue);
        }
    }

    public override void NetReceive(BinaryReader r)
    {
        byte wins = r.ReadByte();
        ushort mark = r.ReadUInt16();
        var story = (Chapter)r.ReadByte();
        var data = story == Chapter.None ? default :
            new ChapterScene(story, (Act)r.ReadByte(), r.ReadInt32(), r.ReadInt32(),
                ReadPoint(r), ReadPoint(r), ReadPoint(r), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(),
                r.ReadInt16(), r.ReadByte(), ReadPoint(r), r.ReadByte(), r.ReadInt16(), ReadPoint(r), r.ReadByte(),
                r.ReadSingle(), false);
        int away = story == Chapter.None ? 0 : r.ReadUInt16();
        int gazer = story == Chapter.None ? -1 : r.ReadInt16();
        var brokenAt = data.Breach > 0 ? ReadPoint(r) : default;
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        Array.Clear(_loanSlots);
        if (story == Chapter.Brood && data.Phase is Act.Descent or Act.Duel)
        {
            byte id;
            while ((id = r.ReadByte()) != byte.MaxValue) _loanSlots[id] = true;
        }
        Victories = wins; Mark = mark; Scene = data; Away = away; _gazer = gazer; BrokenAt = brokenAt;
    }
}
