using Microsoft.Xna.Framework;

namespace Warhammer40kMod.Common.Ascension;

public enum ConvoyMode : byte
{
    None = 0,
    ChapterC = 1,
    Operation = 2
}

public enum ConvoyUnitKind : byte
{
    Rifleman = 0,
    Sergeant = 1,
    HeavyGunner = 2,
    BattleTank = 3,
    SupplyRig = 4,
    Artillery = 5
}

public enum ConvoyOrder : byte
{
    Advance = 0,
    Hold = 1,
    FocusFire = 2,
    Repair = 3
}

public enum ConvoyDoctrine : byte
{
    ArmorSpearhead = 0,
    CombinedArtillery = 1,
    RapidSupply = 2
}

public enum ConvoyRiskChoice : byte
{
    Fortify = 0,
    Overclock = 1
}

public enum ConvoyStagePhase : byte
{
    Idle = 0,
    Briefing = 1,
    Active = 2,
    Won = 3,
    Lost = 4
}

internal enum ConvoyShellKind : byte
{
    LasBolt = 0,
    HeavyBolter = 1,
    TankCannon = 2,
    Earthshaker = 3,
    FragGrenade = 4,
    OverclockShell = 5
}

internal enum ConvoyNetPacket : byte
{
    Snapshot = 0,
    Fire = 1,
    Impact = 2,
    OrderCue = 3
}

internal struct ConvoyUnit
{
    public byte Id;
    public ConvoyUnitKind Kind;
    public bool Active;
    public bool Alive;
    public sbyte Facing;
    public Vector2 Pos;
    public Vector2 PrevPos;
    public Vector2 Vel;
    public Vector2 TargetPos;
    public float AimAngle;
    public float TreadPhase;
    public float WalkPhase;
    public int Hp;
    public int MaxHp;
    public int FireCooldown;
    public int AltCooldown;
    public int RespawnTimer;
    public int RecoilTick;
    public int HurtTick;
    public int HoverTick;
    public int StuckTick;
    public int TargetNpc;
    public float LaneOffset;
    public bool Deployed;

    public bool IsVehicle => Kind is ConvoyUnitKind.BattleTank or ConvoyUnitKind.SupplyRig or ConvoyUnitKind.Artillery;
    public bool IsInfantry => Kind is ConvoyUnitKind.Rifleman or ConvoyUnitKind.Sergeant or ConvoyUnitKind.HeavyGunner;
}

internal struct ConvoyShell
{
    public bool Active;
    public ConvoyShellKind Kind;
    public byte SourceUnit;
    public Vector2 Start;
    public Vector2 Dest;
    public Vector2 Pos;
    public Vector2 PrevPos;
    public float ArcHeight;
    public int Age;
    public int FlightTicks;
    public int Damage;
    public float BlastRadius;
    public float Knockback;
    public bool RoomGuided;
    public bool TargetIsNode;
    public int TargetNodeIndex;
}

internal struct ConvoyWaypoint
{
    public Vector2 Pos;
    public bool Reached;
    public int NodeHp;
    public int NodeMaxHp;
    public int NodeHitCooldown;
    public bool HasNode => NodeMaxHp > 0;
    public bool NodeAlive => NodeMaxHp > 0 && NodeHp > 0;
}

internal static class ConvoyConstants
{
    internal const int ChannelId = 6;
    internal const int VictoryBit = 7;

    internal const int SiteCity = 0;
    internal const int SiteWorks = 2;
    internal const int SiteHive = 3;

    internal const int MaxUnits = 12;
    internal const int MaxShells = 40;
    internal const int MaxWaypoints = 4;

    internal const float EngageRadius = 1700f;
    internal const float BarrageMaxRange = 920f;
    internal const int AwayWithdrawLimit = 420; // 7 seconds
    internal const int BriefingDuration = 120;  // 2 seconds
    internal const int EndDisplayTicks = 150;   // 2.5 seconds
    internal const int BarrageCooldownTicks = 18 * 60;
    internal const int RepairCooldownTicks = 25 * 60;
    internal const int CommandThrottleTicks = 12;
    internal const int SnapshotIntervalTicks = 6;

    // Distinct from ChapterWorld (0x8000) and Crusade (small serials 1..1000)
    internal const ushort WaveMarkBase = 0x4000;
    internal const ushort WaveMarkMask = 0x3FFF;
}
