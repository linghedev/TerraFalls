using Microsoft.Xna.Framework;

namespace Warhammer40kMod.Common.Chapters;

public enum Chapter : byte { None, Vigil, Brood }
public enum Act : byte { Idle, Omen, Siege, Descent, Duel, Won, Lost }

// Immutable snapshot shared by sky, world-space animation and the in-game briefing.
// Stage coordinates are in world pixels. Time is counted in simulation updates.
public readonly record struct ChapterScene(
    Chapter Story, Act Phase, int Tick, int Age, Vector2 Center, Vector2 Left, Vector2 Right,
    int LeftLife, int RightLife, int Quota, int Kills, int BossIndex, int Threat,
    Vector2 Focus, int GazeTick, int Breach, Vector2 Eruption, int EruptionTick,
    float Fade, bool Practice);
