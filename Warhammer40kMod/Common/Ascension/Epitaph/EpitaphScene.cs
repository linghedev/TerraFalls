using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace Warhammer40kMod.Common.Ascension;

public enum EpitaphArena : byte
{
    None = 0,
    SonicTemple = 1,
    Tomb = 2
}

public enum EpitaphPhase : byte
{
    Idle = 0,
    Intro = 1,
    Duel = 2,
    Victory = 3,
    Lost = 4
}

public enum EpitaphUltState : byte
{
    Idle = 0,
    Active = 1,
    Detonate = 2
}

// Immutable encounter snapshot shared between server simulation, client sky/field art,
// and HUD. All world coordinates are in world pixels; time is in simulation ticks (60/s).
public readonly record struct EpitaphScene(
    EpitaphArena Arena,
    EpitaphPhase Phase,
    ushort Mark,
    byte Stage,
    int Tick,
    int Age,
    Vector2 Center,
    Vector2 Left,
    Vector2 Right,
    int BossIndex,
    int Away,
    int CollapseTick,
    int Stage3Tick,
    EpitaphUltState UltState,
    int UltTick,
    byte UltBeat,
    byte UltBeatMax,
    byte UltHits,
    byte UltPad,
    byte UltHitMask,
    int BreachTick,
    Vector2 DefeatPos,
    sbyte DefeatFacing,
    float Fade)
{
    public const int SonicIntroTicks = 570;   // 9.5s original Sonic Temple intro
    public const int TombIntroTicks = 600;    // 10.0s original Necropolis Tomb intro
    public const int CollapseDuration = 90;   // 1.5s animated arena collapse
    public const int Stage3Duration = 65;     // ~1.1s crescendo / overdrive escalation
    public const int BreachDuration = 165;    // 2.75s counterplay punish window
    public const int VictoryDuration = 240;   // 4.0s unique defeat animation + restoration
    public const int LostDuration = 180;      // 3.0s graceful fade on retreat/failure

    public bool Active => Arena != EpitaphArena.None && Phase != EpitaphPhase.Idle;
    public bool Ending => Phase is EpitaphPhase.Victory or EpitaphPhase.Lost;
    public bool IsSonic => Arena == EpitaphArena.SonicTemple;
    public bool IsTomb => Arena == EpitaphArena.Tomb;
    public int IntroLength => IsSonic ? SonicIntroTicks : TombIntroTicks;
    public int EndLength => Phase == EpitaphPhase.Victory ? VictoryDuration : LostDuration;

    public Vector2 PadPosition(int padIndex) => padIndex switch
    {
        0 => Left,
        2 => Right,
        _ => Center
    };

    public static EpitaphScene Advance(in EpitaphScene s)
    {
        int age = s.Age + 1;
        int tick = s.Tick + 1;
        int collapse = s.Stage >= 2 ? Math.Min(CollapseDuration + 240, s.CollapseTick + 1) : 0;
        int stage3 = s.Stage >= 3 ? Math.Min(Stage3Duration + 240, s.Stage3Tick + 1) : 0;
        int breach = Math.Max(0, s.BreachTick - 1);
        int ultTick = s.UltTick;
        if (s.UltState == EpitaphUltState.Active)
        {
            int cap = s.IsTomb ? EpitaphSystem.TombChannelTicks : EpitaphSystem.SonicBeatTicks;
            ultTick = Math.Min(cap, ultTick + 1);
        }
        else if (s.UltState == EpitaphUltState.Detonate)
        {
            ultTick = Math.Min(32, ultTick + 1);
        }

        int endLen = s.Phase == EpitaphPhase.Victory ? VictoryDuration : LostDuration;
        float fade = s.Ending
            ? Math.Clamp((endLen - tick) / 72f, 0f, 1f)
            : Math.Min(1f, age / 48f);

        return s with
        {
            Tick = tick,
            Age = age,
            CollapseTick = collapse,
            Stage3Tick = stage3,
            UltTick = ultTick,
            BreachTick = breach,
            Fade = fade
        };
    }

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Arena);
        w.Write((byte)Phase);
        if (Arena == EpitaphArena.None || Phase == EpitaphPhase.Idle)
            return;

        w.Write(Mark);
        w.Write(Stage);
        w.Write(Tick);
        w.Write(Age);
        w.Write(Center.X); w.Write(Center.Y);
        w.Write(Left.X); w.Write(Left.Y);
        w.Write(Right.X); w.Write(Right.Y);
        w.Write((short)BossIndex);
        w.Write((ushort)Math.Clamp(Away, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(CollapseTick, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(Stage3Tick, 0, ushort.MaxValue));
        w.Write((byte)UltState);
        w.Write((ushort)Math.Clamp(UltTick, 0, ushort.MaxValue));
        w.Write(UltBeat);
        w.Write(UltBeatMax);
        w.Write(UltHits);
        w.Write(UltPad);
        w.Write(UltHitMask);
        w.Write((ushort)Math.Clamp(BreachTick, 0, ushort.MaxValue));
        w.Write(DefeatPos.X); w.Write(DefeatPos.Y);
        w.Write(DefeatFacing);
        w.Write(Fade);
    }

    public static EpitaphScene Read(BinaryReader r)
    {
        var arena = (EpitaphArena)r.ReadByte();
        var phase = (EpitaphPhase)r.ReadByte();
        if (arena == EpitaphArena.None || phase == EpitaphPhase.Idle)
            return default;

        ushort mark = r.ReadUInt16();
        byte stage = r.ReadByte();
        int tick = r.ReadInt32();
        int age = r.ReadInt32();
        Vector2 center = new(r.ReadSingle(), r.ReadSingle());
        Vector2 left = new(r.ReadSingle(), r.ReadSingle());
        Vector2 right = new(r.ReadSingle(), r.ReadSingle());
        int bossIndex = r.ReadInt16();
        int away = r.ReadUInt16();
        int collapseTick = r.ReadUInt16();
        int stage3Tick = r.ReadUInt16();
        var ultState = (EpitaphUltState)r.ReadByte();
        int ultTick = r.ReadUInt16();
        byte ultBeat = r.ReadByte();
        byte ultBeatMax = r.ReadByte();
        byte ultHits = r.ReadByte();
        byte ultPad = r.ReadByte();
        byte ultHitMask = r.ReadByte();
        int breachTick = r.ReadUInt16();
        Vector2 defeatPos = new(r.ReadSingle(), r.ReadSingle());
        sbyte defeatFacing = r.ReadSByte();
        float fade = r.ReadSingle();

        return new EpitaphScene(
            arena, phase, mark, stage, tick, age,
            center, left, right, bossIndex, away,
            collapseTick, stage3Tick,
            ultState, ultTick, ultBeat, ultBeatMax, ultHits, ultPad, ultHitMask,
            breachTick, defeatPos, defeatFacing, fade);
    }
}
