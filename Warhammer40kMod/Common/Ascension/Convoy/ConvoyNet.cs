using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Warhammer40kMod.Common.Ascension;

public sealed partial class ConvoySystem
{
    private readonly Vector2[] _clientTargetPos = new Vector2[ConvoyConstants.MaxUnits];
    private readonly float[] _clientTargetAngle = new float[ConvoyConstants.MaxUnits];

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(StageProgress);
        writer.Write((byte)Doctrine);
        writer.Write((byte)Mode);
        writer.Write((byte)OpPhase);
        writer.Write(ActiveStage);
        writer.Write((byte)RiskChoice);
        writer.Write((byte)ActiveOrder);
        writer.Write(OpAnchor.X);
        writer.Write(OpAnchor.Y);
        writer.Write(StageMeter);
    }

    public override void NetReceive(BinaryReader reader)
    {
        try
        {
            StageProgress = Math.Min((byte)3, reader.ReadByte());
            Doctrine = (ConvoyDoctrine)Math.Clamp((int)reader.ReadByte(), 0, 2);
            Mode = (ConvoyMode)Math.Clamp((int)reader.ReadByte(), 0, 2);
            OpPhase = (ConvoyStagePhase)Math.Clamp((int)reader.ReadByte(), 0, 4);
            ActiveStage = Math.Min((byte)2, reader.ReadByte());
            RiskChoice = (ConvoyRiskChoice)Math.Clamp((int)reader.ReadByte(), 0, 1);
            ActiveOrder = (ConvoyOrder)Math.Clamp((int)reader.ReadByte(), 0, 3);
            OpAnchor = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            StageMeter = Math.Clamp(reader.ReadSingle(), 0f, 1f);
            if (Mode == ConvoyMode.None)
                UnitCount = 0;
        }
        catch (EndOfStreamException) { }
    }

    private void BroadcastSnapshot()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        var packet = Conquest.Packet(Channel);
        packet.Write((byte)ConvoyNetPacket.Snapshot);
        packet.Write((byte)Mode);
        packet.Write((byte)OpPhase);
        packet.Write(StageProgress);
        packet.Write(ActiveStage);
        packet.Write((byte)Doctrine);
        packet.Write((byte)RiskChoice);
        packet.Write((byte)ActiveOrder);
        packet.Write(OpAnchor.X);
        packet.Write(OpAnchor.Y);
        packet.Write(StageMeter);
        packet.Write((short)StageKills);
        packet.Write((short)StageQuota);
        packet.Write(StageTick);
        packet.Write(StageTimeLimit);
        packet.Write((short)AwayTick);
        packet.Write((short)BarrageCooldown);
        packet.Write((short)RepairCooldown);
        packet.Write((short)SpottedNpc);
        packet.Write((short)RigHp);
        packet.Write((short)RigMaxHp);
        packet.Write((short)RigShield);
        packet.Write((byte)Math.Clamp(EruptionWarnTick, 0, 255));
        packet.Write(EruptionWarnPos.X);
        packet.Write(EruptionWarnPos.Y);

        byte wpCount = (byte)Math.Clamp(WaypointCount, 0, ConvoyConstants.MaxWaypoints);
        packet.Write(wpCount);
        packet.Write((byte)Math.Clamp(CurrentWaypoint, 0, ConvoyConstants.MaxWaypoints));
        for (int i = 0; i < wpCount; i++)
        {
            packet.Write(Waypoints[i].Pos.X);
            packet.Write(Waypoints[i].Pos.Y);
            packet.Write(Waypoints[i].Reached);
            packet.Write((short)Waypoints[i].NodeHp);
            packet.Write((short)Waypoints[i].NodeMaxHp);
        }

        byte count = (byte)Math.Clamp(UnitCount, 0, ConvoyConstants.MaxUnits);
        packet.Write(count);
        for (int i = 0; i < count; i++)
        {
            ref readonly var u = ref Units[i];
            packet.Write(u.Id);
            packet.Write((byte)u.Kind);
            byte flags = (byte)((u.Active ? 1 : 0)
                | (u.Alive ? 2 : 0)
                | (u.Facing >= 0 ? 4 : 0)
                | (u.Deployed ? 8 : 0)
                | (u.HoverTick > 0 ? 16 : 0)
                | (u.HurtTick > 0 ? 32 : 0));
            packet.Write(flags);
            packet.Write(u.Pos.X);
            packet.Write(u.Pos.Y);
            packet.Write(u.AimAngle);
            packet.Write((short)u.Hp);
            packet.Write((short)u.MaxHp);
            packet.Write((byte)Math.Clamp(u.RecoilTick, 0, 255));
        }

        packet.Send();
    }

    private void BroadcastFire(ConvoyShellKind kind, Vector2 start, Vector2 dest, int flightTicks, byte sourceUnit)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (!Main.dedServ)
                ConvoyArtSystem.OnFireEvent(kind, start, dest, flightTicks, sourceUnit);
            return;
        }
        if (Main.netMode != NetmodeID.Server)
            return;

        var packet = Conquest.Packet(Channel);
        packet.Write((byte)ConvoyNetPacket.Fire);
        packet.Write((byte)kind);
        packet.Write(start.X);
        packet.Write(start.Y);
        packet.Write(dest.X);
        packet.Write(dest.Y);
        packet.Write((byte)Math.Clamp(flightTicks, 4, 200));
        packet.Write(sourceUnit);
        packet.Send();
    }

    private void BroadcastImpact(ConvoyShellKind kind, Vector2 pos, float radius)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (!Main.dedServ)
                ConvoyArtSystem.OnImpactEvent(kind, pos, radius);
            return;
        }
        if (Main.netMode != NetmodeID.Server)
            return;

        var packet = Conquest.Packet(Channel);
        packet.Write((byte)ConvoyNetPacket.Impact);
        packet.Write((byte)kind);
        packet.Write(pos.X);
        packet.Write(pos.Y);
        packet.Write(radius);
        packet.Send();
    }

    private void BroadcastOrderCue(byte cueId, Vector2 pos)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (!Main.dedServ)
                ConvoyArtSystem.OnOrderCueEvent(cueId, pos);
            return;
        }
        if (Main.netMode != NetmodeID.Server)
            return;

        var packet = Conquest.Packet(Channel);
        packet.Write((byte)ConvoyNetPacket.OrderCue);
        packet.Write(cueId);
        packet.Write(pos.X);
        packet.Write(pos.Y);
        packet.Send();
    }

    public override void Read(BinaryReader r)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        try
        {
            var kind = (ConvoyNetPacket)r.ReadByte();
            switch (kind)
            {
                case ConvoyNetPacket.Snapshot:
                    ReadSnapshot(r);
                    break;
                case ConvoyNetPacket.Fire:
                {
                    var shellKind = (ConvoyShellKind)r.ReadByte();
                    Vector2 start = new(r.ReadSingle(), r.ReadSingle());
                    Vector2 dest = new(r.ReadSingle(), r.ReadSingle());
                    int ticks = r.ReadByte();
                    byte src = r.ReadByte();
                    if (src < UnitCount)
                        Units[src].RecoilTick = Math.Max(Units[src].RecoilTick, shellKind >= ConvoyShellKind.Earthshaker ? 18 : 10);
                    ConvoyArtSystem.OnFireEvent(shellKind, start, dest, ticks, src);
                    break;
                }
                case ConvoyNetPacket.Impact:
                {
                    var shellKind = (ConvoyShellKind)r.ReadByte();
                    Vector2 pos = new(r.ReadSingle(), r.ReadSingle());
                    float radius = r.ReadSingle();
                    ConvoyArtSystem.OnImpactEvent(shellKind, pos, radius);
                    break;
                }
                case ConvoyNetPacket.OrderCue:
                {
                    byte cue = r.ReadByte();
                    Vector2 pos = new(r.ReadSingle(), r.ReadSingle());
                    ConvoyArtSystem.OnOrderCueEvent(cue, pos);
                    break;
                }
            }
        }
        catch (EndOfStreamException) { }
    }

    private void ReadSnapshot(BinaryReader r)
    {
        Mode = (ConvoyMode)Math.Clamp((int)r.ReadByte(), 0, 2);
        OpPhase = (ConvoyStagePhase)Math.Clamp((int)r.ReadByte(), 0, 4);
        StageProgress = Math.Min((byte)3, r.ReadByte());
        ActiveStage = Math.Min((byte)2, r.ReadByte());
        Doctrine = (ConvoyDoctrine)Math.Clamp((int)r.ReadByte(), 0, 2);
        RiskChoice = (ConvoyRiskChoice)Math.Clamp((int)r.ReadByte(), 0, 1);
        ActiveOrder = (ConvoyOrder)Math.Clamp((int)r.ReadByte(), 0, 3);
        OpAnchor = new Vector2(r.ReadSingle(), r.ReadSingle());
        StageMeter = Math.Clamp(r.ReadSingle(), 0f, 1f);
        StageKills = r.ReadInt16();
        StageQuota = r.ReadInt16();
        StageTick = r.ReadInt32();
        StageTimeLimit = r.ReadInt32();
        AwayTick = r.ReadInt16();
        BarrageCooldown = r.ReadInt16();
        RepairCooldown = r.ReadInt16();
        SpottedNpc = r.ReadInt16();
        RigHp = r.ReadInt16();
        RigMaxHp = r.ReadInt16();
        RigShield = r.ReadInt16();
        EruptionWarnTick = r.ReadByte();
        EruptionWarnPos = new Vector2(r.ReadSingle(), r.ReadSingle());

        int wpCount = Math.Clamp((int)r.ReadByte(), 0, ConvoyConstants.MaxWaypoints);
        WaypointCount = wpCount;
        CurrentWaypoint = Math.Clamp((int)r.ReadByte(), 0, ConvoyConstants.MaxWaypoints);
        for (int i = 0; i < wpCount; i++)
        {
            Waypoints[i].Pos = new Vector2(r.ReadSingle(), r.ReadSingle());
            Waypoints[i].Reached = r.ReadBoolean();
            Waypoints[i].NodeHp = r.ReadInt16();
            Waypoints[i].NodeMaxHp = r.ReadInt16();
        }

        int count = Math.Clamp((int)r.ReadByte(), 0, ConvoyConstants.MaxUnits);
        bool resetInterp = count != UnitCount || Mode == ConvoyMode.None;
        UnitCount = count;
        for (int i = 0; i < count; i++)
        {
            byte id = r.ReadByte();
            var uKind = (ConvoyUnitKind)Math.Clamp((int)r.ReadByte(), 0, 5);
            byte flags = r.ReadByte();
            Vector2 pos = new(r.ReadSingle(), r.ReadSingle());
            float aim = r.ReadSingle();
            int hp = r.ReadInt16();
            int maxHp = r.ReadInt16();
            int recoil = r.ReadByte();

            ref var u = ref Units[i];
            bool teleport = resetInterp || !u.Active || u.Kind != uKind || Vector2.DistanceSquared(u.Pos, pos) > 260f * 260f;
            u.Id = id;
            u.Kind = uKind;
            u.Active = (flags & 1) != 0;
            u.Alive = (flags & 2) != 0;
            u.Facing = (flags & 4) != 0 ? (sbyte)1 : (sbyte)-1;
            u.Deployed = (flags & 8) != 0;
            u.HoverTick = (flags & 16) != 0 ? 12 : 0;
            u.HurtTick = (flags & 32) != 0 ? 10 : 0;
            u.Hp = hp;
            u.MaxHp = maxHp;
            u.RecoilTick = Math.Max(u.RecoilTick, recoil);

            _clientTargetPos[i] = pos;
            _clientTargetAngle[i] = aim;
            if (teleport)
            {
                u.Pos = pos;
                u.PrevPos = pos;
                u.AimAngle = aim;
            }
        }
    }

    private void ClientInterpolateUnits()
    {
        if (BarrageCooldown > 0) BarrageCooldown--;
        if (RepairCooldown > 0) RepairCooldown--;
        if (EruptionWarnTick > 0) EruptionWarnTick--;

        for (int i = 0; i < UnitCount; i++)
        {
            ref var u = ref Units[i];
            if (!u.Active) continue;
            u.PrevPos = u.Pos;
            u.Pos = Vector2.Lerp(u.Pos, _clientTargetPos[i], 0.28f);
            u.AimAngle = SmoothAngle(u.AimAngle, _clientTargetAngle[i], 0.28f);
            if (u.RecoilTick > 0) u.RecoilTick--;
            if (u.HurtTick > 0) u.HurtTick--;
            if (u.HoverTick > 0) u.HoverTick--;
            float dx = MathF.Abs(u.Pos.X - u.PrevPos.X);
            if (u.IsVehicle) u.TreadPhase = (u.TreadPhase + dx * 0.35f) % 16f;
            else u.WalkPhase = (u.WalkPhase + dx * 0.24f) % MathHelper.TwoPi;
        }
    }
}
