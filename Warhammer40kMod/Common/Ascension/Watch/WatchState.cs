using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace Warhammer40kMod.Common.Ascension;

public enum WatchBranch : byte
{
    Rescue = 0,
    LastStand = 1
}

public enum WatchPhase : byte
{
    Idle = 0,
    EntryStorm = 1,
    StreetClash = 2,
    BombShock = 3,
    FinalPush = 4,
    Won = 5,
    Lost = 6
}

public enum WatchRole : byte
{
    None = 0,
    LampWarden = 1,
    Apprentice = 2,
    HearthKeeper = 3,
    Archivist = 4,
    WatchSergeant = 5,
    SapperCorporal = 6,
    HeavyGunner = 7
}

public enum WatchActorState : byte
{
    Inactive = 0,
    Pinned = 1,
    Following = 2,
    Sheltered = 3,
    Downed = 4,
    Lost = 5,
    Holding = 6,
    Repairing = 7,
    Firing = 8,
    Bracing = 9,
    Saluting = 10
}

public enum WatchOutcome : byte
{
    None = 0,
    PerfectRescue = 1,
    CostlyRescue = 2,
    UnbrokenLine = 3,
    BloodyHold = 4,
    Retreat = 5
}

public enum WatchBeat : byte
{
    None = 0,
    StormBreaks = 1,
    RescueOrder = 2,
    DefenseOrder = 3,
    ChapterACallback = 4,
    SuitCallback = 5,
    ResidentRallied = 6,
    ResidentSheltered = 7,
    ResidentDowned = 8,
    ResidentRevived = 9,
    ResidentLost = 10,
    BarricadeReinforced = 11,
    BarricadeBreached = 12,
    BombInbound = 13,
    BombIntercepted = 14,
    BombSheltered = 15,
    BombShockHit = 16,
    ChampionBreach = 17,
    OutcomePerfectRescue = 18,
    OutcomeCostlyRescue = 19,
    OutcomeUnbrokenLine = 20,
    OutcomeBloodyHold = 21,
    OutcomeRetreat = 22
}

public enum WatchPacketTag : byte
{
    Snapshot = 1,
    Tracer = 2,
    Pulse = 3,
    CancelShots = 4
}

public enum WatchPulseKind : byte
{
    Intercept = 0,
    ShelterBlock = 1,
    ResidentSaved = 2,
    BarricadeRepair = 3,
    RallySignal = 4,
    BreachStrike = 5,
    BombBlast = 6
}

public struct WatchActor
{
    public WatchRole Role;
    public WatchActorState State;
    public Vector2 Position;
    public Vector2 Home;
    public Vector2 Target;
    public sbyte Facing;
    public byte Hp;
    public byte MaxHp;
    public ushort DownTimer;
    public byte HitFlash;
    public byte ActionTimer;
    public ushort AnimTick;
    public byte StuckTicks;

    public bool Alive => Role != WatchRole.None && State is not (WatchActorState.Inactive or WatchActorState.Lost);
    public bool IsResident => Role is WatchRole.Apprentice or WatchRole.HearthKeeper or WatchRole.Archivist;
    public bool IsGuard => Role is WatchRole.WatchSergeant or WatchRole.SapperCorporal or WatchRole.HeavyGunner;
    public bool IsWarden => Role == WatchRole.LampWarden;
    public float LifeRatio => MaxHp == 0 ? 0f : Math.Clamp(Hp / (float)MaxHp, 0f, 1f);

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Role);
        w.Write((byte)State);
        w.Write(Position.X);
        w.Write(Position.Y);
        w.Write(Facing);
        w.Write(Hp);
        w.Write(MaxHp);
        w.Write(DownTimer);
        w.Write(HitFlash);
        w.Write(ActionTimer);
    }

    public static WatchActor Read(BinaryReader r)
    {
        return new WatchActor
        {
            Role = (WatchRole)r.ReadByte(),
            State = (WatchActorState)r.ReadByte(),
            Position = new Vector2(r.ReadSingle(), r.ReadSingle()),
            Facing = r.ReadSByte(),
            Hp = r.ReadByte(),
            MaxHp = r.ReadByte(),
            DownTimer = r.ReadUInt16(),
            HitFlash = r.ReadByte(),
            ActionTimer = r.ReadByte()
        };
    }
}

public struct WatchSnapshot
{
    public const int MaxActors = 4;

    public ushort Mark;
    public WatchBranch Branch;
    public WatchPhase Phase;
    public WatchOutcome Outcome;
    public WatchBeat Beat;
    public int Tick;
    public int Age;
    public int Away;
    public int BeatAge;

    public Vector2 Anchor;
    public Vector2 Vault;
    public Vector2 LeftPost;
    public Vector2 RightPost;
    public Vector2 ShelterPos;
    public Vector2 BombTarget;

    public byte LeftBarricade;
    public byte RightBarricade;
    public byte Rescued;
    public byte LostResidents;
    public byte Kills;
    public byte Quota;
    public byte Intercepts;
    public byte ShelteredCount;
    public byte BombCycle;
    public byte BombTotal;
    public short BombTimer;
    public short BombMaxTimer;
    public short ShelterTimer;
    public short SignalCooldown;
    public short ChampionIndex;
    public bool ChapterAKnown;
    public bool ReplayRun;
    public bool TwinReady;
    public float Fade;

    public WatchActor Actor0;
    public WatchActor Actor1;
    public WatchActor Actor2;
    public WatchActor Actor3;

    public WatchActor GetActor(int index) => index switch
    {
        0 => Actor0,
        1 => Actor1,
        2 => Actor2,
        _ => Actor3
    };

    public void SetActor(int index, WatchActor actor)
    {
        switch (index)
        {
            case 0: Actor0 = actor; break;
            case 1: Actor1 = actor; break;
            case 2: Actor2 = actor; break;
            default: Actor3 = actor; break;
        }
    }

    public bool Active => Phase != WatchPhase.Idle;
    public bool Ending => Phase is WatchPhase.Won or WatchPhase.Lost;
    public bool ShelterActive => ShelterTimer > 0 && ShelterPos != Vector2.Zero;
    public bool BombActive => BombTimer > 0 && BombMaxTimer > 0 && BombTarget != Vector2.Zero;

    public void Write(BinaryWriter w)
    {
        w.Write(Mark);
        w.Write((byte)Branch);
        w.Write((byte)Phase);
        w.Write((byte)Outcome);
        w.Write((byte)Beat);
        w.Write(Tick);
        w.Write(Age);
        w.Write((short)Math.Clamp(Away, 0, short.MaxValue));
        w.Write((short)Math.Clamp(BeatAge, 0, short.MaxValue));

        WriteVec(w, Anchor);
        WriteVec(w, Vault);
        WriteVec(w, LeftPost);
        WriteVec(w, RightPost);
        WriteVec(w, ShelterPos);
        WriteVec(w, BombTarget);

        w.Write(LeftBarricade);
        w.Write(RightBarricade);
        w.Write(Rescued);
        w.Write(LostResidents);
        w.Write(Kills);
        w.Write(Quota);
        w.Write(Intercepts);
        w.Write(ShelteredCount);
        w.Write(BombCycle);
        w.Write(BombTotal);
        w.Write(BombTimer);
        w.Write(BombMaxTimer);
        w.Write(ShelterTimer);
        w.Write(SignalCooldown);
        w.Write(ChampionIndex);

        byte flags = 0;
        if (ChapterAKnown) flags |= 1;
        if (ReplayRun) flags |= 2;
        if (TwinReady) flags |= 4;
        w.Write(flags);
        w.Write(Fade);

        Actor0.Write(w);
        Actor1.Write(w);
        Actor2.Write(w);
        Actor3.Write(w);
    }

    public static WatchSnapshot Read(BinaryReader r)
    {
        WatchSnapshot s = default;
        s.Mark = r.ReadUInt16();
        s.Branch = (WatchBranch)r.ReadByte();
        s.Phase = (WatchPhase)r.ReadByte();
        s.Outcome = (WatchOutcome)r.ReadByte();
        s.Beat = (WatchBeat)r.ReadByte();
        s.Tick = r.ReadInt32();
        s.Age = r.ReadInt32();
        s.Away = r.ReadInt16();
        s.BeatAge = r.ReadInt16();

        s.Anchor = ReadVec(r);
        s.Vault = ReadVec(r);
        s.LeftPost = ReadVec(r);
        s.RightPost = ReadVec(r);
        s.ShelterPos = ReadVec(r);
        s.BombTarget = ReadVec(r);

        s.LeftBarricade = r.ReadByte();
        s.RightBarricade = r.ReadByte();
        s.Rescued = r.ReadByte();
        s.LostResidents = r.ReadByte();
        s.Kills = r.ReadByte();
        s.Quota = r.ReadByte();
        s.Intercepts = r.ReadByte();
        s.ShelteredCount = r.ReadByte();
        s.BombCycle = r.ReadByte();
        s.BombTotal = r.ReadByte();
        s.BombTimer = r.ReadInt16();
        s.BombMaxTimer = r.ReadInt16();
        s.ShelterTimer = r.ReadInt16();
        s.SignalCooldown = r.ReadInt16();
        s.ChampionIndex = r.ReadInt16();

        byte flags = r.ReadByte();
        s.ChapterAKnown = (flags & 1) != 0;
        s.ReplayRun = (flags & 2) != 0;
        s.TwinReady = (flags & 4) != 0;
        s.Fade = r.ReadSingle();

        s.Actor0 = WatchActor.Read(r);
        s.Actor1 = WatchActor.Read(r);
        s.Actor2 = WatchActor.Read(r);
        s.Actor3 = WatchActor.Read(r);
        return s;
    }

    private static void WriteVec(BinaryWriter w, Vector2 v)
    {
        w.Write(v.X);
        w.Write(v.Y);
    }

    private static Vector2 ReadVec(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
}
