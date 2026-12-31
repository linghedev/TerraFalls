using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public sealed partial class TrialsSystem
{
    private const byte PacketSnapshot = 0;
    private const byte PacketFx = 1;

    private void SyncStateNow()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write(PacketSnapshot);
        WriteSnapshot(packet);
        packet.Send();
    }

    private void BroadcastFx(byte fxKind, Vector2 pos, int faction)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlayClientFx(fxKind, pos, faction);
            return;
        }
        if (Main.netMode != NetmodeID.Server) return;

        ModPacket packet = Conquest.Packet(Channel);
        packet.Write(PacketFx);
        packet.Write(Serial);
        packet.Write(fxKind);
        packet.Write((byte)Math.Clamp(faction, 0, TrialsCatalog.Count - 1));
        packet.Write(pos.X);
        packet.Write(pos.Y);
        packet.Send();
    }

    // tML world-sync hook guarantees join-in-progress clients receive the full active trial snapshot immediately.
    public override void NetSend(BinaryWriter writer) => WriteSnapshot(writer);

    public override void NetReceive(BinaryReader reader) => ReadSnapshot(reader);

    public override void Read(BinaryReader r)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        byte msgKind = r.ReadByte();
        if (msgKind == PacketSnapshot)
        {
            ReadSnapshot(r);
        }
        else if (msgKind == PacketFx)
        {
            ushort serial = r.ReadUInt16();
            byte fxKind = r.ReadByte();
            int faction = r.ReadByte();
            Vector2 pos = new(r.ReadSingle(), r.ReadSingle());
            if (serial == Serial || Active)
                PlayClientFx(fxKind, pos, faction);
        }
    }

    private void WriteSnapshot(BinaryWriter w)
    {
        w.Write(Active);
        w.Write(Serial);
        if (!Active) return;

        w.Write((byte)Math.Clamp(Faction, 0, TrialsCatalog.Count - 1));
        w.Write((byte)Phase);
        w.Write((byte)Math.Clamp(Stage, 0, 3));

        byte flags = 0;
        if (Tainted) flags |= 1;
        if (PracticeRun) flags |= 2;
        w.Write(flags);

        w.Write((short)Math.Clamp(StageTick, 0, short.MaxValue));
        w.Write((short)Math.Clamp(TotalTick, 0, short.MaxValue));
        w.Write((short)Math.Clamp(TimeLimit, 0, short.MaxValue));
        w.Write((short)Math.Clamp(AwayTicks, 0, short.MaxValue));

        w.Write(Anchor.X);
        w.Write(Anchor.Y);

        w.Write((byte)Math.Clamp(MeterA, 0, 100));
        w.Write((byte)Math.Clamp(MeterB, 0, 100));
        w.Write((byte)Math.Clamp(GoalCurrent, 0, 255));
        w.Write((byte)Math.Clamp(GoalTarget, 0, 255));
        w.Write((byte)Math.Clamp(WarpAspect, 0, 15));

        w.Write(FocusKind);
        if (FocusKind != 0)
        {
            w.Write(FocusPos.X);
            w.Write(FocusPos.Y);
            w.Write(FocusRadius);
        }

        byte zc = (byte)Math.Clamp(ZoneCount, 0, MaxZones);
        w.Write(zc);
        for (int i = 0; i < zc; i++)
        {
            w.Write(Zones[i].Pos.X);
            w.Write(Zones[i].Pos.Y);
            w.Write(Zones[i].Radius);
            w.Write((byte)Zones[i].Kind);
        }
    }

    private void ReadSnapshot(BinaryReader r)
    {
        bool active = r.ReadBoolean();
        ushort serial = r.ReadUInt16();

        if (!active)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                Serial = serial;
                ResetState(clearEntities: false);
            }
            return;
        }

        int faction = Math.Clamp((int)r.ReadByte(), 0, TrialsCatalog.Count - 1);
        var phase = (TrialsPhase)r.ReadByte();
        int stage = r.ReadByte();
        byte flags = r.ReadByte();

        int stageTick = r.ReadInt16();
        int totalTick = r.ReadInt16();
        int timeLimit = r.ReadInt16();
        int awayTicks = r.ReadInt16();

        Vector2 anchor = new(r.ReadSingle(), r.ReadSingle());
        int meterA = r.ReadByte();
        int meterB = r.ReadByte();
        int goalCur = r.ReadByte();
        int goalTgt = r.ReadByte();
        int aspect = r.ReadByte();

        byte focusKind = r.ReadByte();
        Vector2 focusPos = Vector2.Zero;
        float focusRadius = 0f;
        if (focusKind != 0)
        {
            focusPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            focusRadius = r.ReadSingle();
        }

        int zc = Math.Min((int)r.ReadByte(), MaxZones);
        bool isClient = Main.netMode == NetmodeID.MultiplayerClient;
        for (int i = 0; i < zc; i++)
        {
            TrialsZone z = new()
            {
                Pos = new Vector2(r.ReadSingle(), r.ReadSingle()),
                Radius = r.ReadSingle(),
                Kind = (TrialsZoneKind)r.ReadByte()
            };
            if (isClient) Zones[i] = z;
        }

        if (!isClient) return;

        Active = true;
        Serial = serial;
        Faction = faction;
        Phase = phase;
        Stage = stage;
        Tainted = (flags & 1) != 0;
        PracticeRun = (flags & 2) != 0;
        StageTick = stageTick;
        TotalTick = totalTick;
        TimeLimit = timeLimit;
        AwayTicks = awayTicks;
        Anchor = anchor;
        MeterA = meterA;
        MeterB = meterB;
        GoalCurrent = goalCur;
        GoalTarget = goalTgt;
        WarpAspect = aspect;
        FocusKind = focusKind;
        FocusPos = focusPos;
        FocusRadius = focusRadius;
        ZoneCount = zc;
    }

    private static void PlayClientFx(byte fxKind, Vector2 pos, int faction)
    {
        if (Main.dedServ) return;
        TrialsProfile prof = TrialsCatalog.Get(faction);
        switch (fxKind)
        {
            case 0: // Stage start
                BattleEffects.Play("Ready", pos, 0.58f);
                BattleEffects.Burst(pos - Vector2.UnitY * 24f, prof.Palette.Accent, 14, 4.8f);
                break;
            case 1: // Core hit / pulse
                BattleEffects.Play("Alarm", pos, 0.5f);
                BattleEffects.Burst(pos, Color.OrangeRed, 10, 4f);
                BattleEffects.Kick(pos, 3.2f, 520f);
                break;
            case 2: // Shield crack / aspect shift / cipher solve
                BattleEffects.Play("Overload", pos, 0.58f);
                BattleEffects.Burst(pos, prof.Palette.Accent, 16, 5.5f);
                BattleEffects.Kick(pos, 4.2f, 600f);
                break;
            case 3: // Victory
                BattleEffects.Play("Victory", pos, 0.72f);
                BattleEffects.Burst(pos - Vector2.UnitY * 32f, Color.Gold, 22, 6f);
                break;
            case 4: // Defeat / withdrawn
                BattleEffects.Play("Defeat", pos, 0.62f);
                BattleEffects.Burst(pos - Vector2.UnitY * 24f, Color.Salmon, 14, 4f);
                break;
        }
    }
}
