using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public enum TrialsPhase : byte
{
    Idle = 0,
    Prep = 1,
    Stage1 = 2,
    Stage2 = 3,
    Stage3 = 4,
    Victory = 5,
    Defeat = 6,
    Withdrawn = 7
}

public enum TrialsZoneKind : byte
{
    SafePocket = 0,
    HoldBox = 1,
    Waypoint = 2,
    BrazierLit = 3,
    BrazierUnlit = 4,
    FlareZone = 5,
    WarningZone = 6
}

public struct TrialsZone
{
    public Vector2 Pos;
    public float Radius;
    public TrialsZoneKind Kind;
}

/// <summary>
/// Channel 3 Expedition: 34 distinct playable short repeatable faction combat trials.
/// Handle(p, action=0, value=f) starts trial f near Conquest.At(p, f) when Rank >= 2 and Conquest.Clean(p).
/// Handle(p, action=1, value=_) gracefully withdraws an active trial.
/// Victory advances eligible nearby Rank-2 participants via Conquest.Advance(player, f, 2).
/// </summary>
public sealed partial class TrialsSystem : Expedition
{
    public static TrialsSystem Instance => ModContent.GetInstance<TrialsSystem>();

    public override int Channel => 3;
    public override bool IsBattle => Active;

    internal const float ArenaRadius = 640f;
    internal const int WithdrawalLimit = 420; // 7 seconds outside arena
    internal const int PrepDuration = 75;     // 1.25s crisp stage banner
    internal const int EndBannerTicks = 150;  // 2.5s result banner
    internal const int MaxZones = 6;

    // Synchronized trial state (read by clients for HUD & world FX)
    public bool Active { get; private set; }
    public ushort Serial { get; private set; }
    public int Faction { get; private set; }
    public TrialsPhase Phase { get; private set; }
    public int Stage { get; private set; }
    public int StageTick { get; private set; }
    public int TotalTick { get; private set; }
    public int TimeLimit { get; private set; }
    public int AwayTicks { get; private set; }
    public Vector2 Anchor { get; private set; }
    public int MeterA { get; private set; }      // Integrity / Hold / Ring stability (0..100)
    public int MeterB { get; private set; }      // Danger / Ritual / Progress (0..100)
    public int GoalCurrent { get; private set; }
    public int GoalTarget { get; private set; }
    public int WarpAspect { get; private set; }  // 0..3 for Chaos Shift / Deathwatch Aspect
    public byte FocusKind { get; private set; }  // 0=none, 1=DefenseCore, 2=Escort, 3=Brazier/Hold, 4=ShrinkingRing
    public Vector2 FocusPos { get; private set; }
    public float FocusRadius { get; private set; }
    public bool Tainted { get; private set; }
    public bool PracticeRun { get; private set; }
    public int ZoneCount { get; private set; }
    internal readonly TrialsZone[] Zones = new TrialsZone[MaxZones];

    internal TrialsProfile Profile => TrialsCatalog.Get(Faction);
    internal bool Ending => Phase is TrialsPhase.Victory or TrialsPhase.Defeat or TrialsPhase.Withdrawn;
    internal bool HasProtectableFocus => Active && !Ending && FocusKind is 1 or 2;

    // Server-only encounter bookkeeping
    private int _starterSlot = -1;
    private int _scaleTier;
    private int _partyCount = 1;
    private int _hazardTimer;
    private int _reinforceTimer;
    private int _linkedWindowTimer;
    private int _emptyStageTicks;
    private int _escortWayIdx;
    private float _meterAFrac;
    private float _meterBFrac;
    private readonly Vector2[] _slots = new Vector2[6];
    private readonly Vector2[] _waypoints = new Vector2[3];
    private bool _dirtySync;

    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void ClearWorld() => ResetState(clearEntities: false);

    public override void OnWorldUnload() => ResetState(clearEntities: true);

    private void ResetState(bool clearEntities)
    {
        if (clearEntities && Authority)
            SweepTrialEntities();

        Active = false;
        Faction = 0;
        Phase = TrialsPhase.Idle;
        Stage = 0;
        StageTick = TotalTick = TimeLimit = AwayTicks = 0;
        Anchor = FocusPos = Vector2.Zero;
        MeterA = MeterB = GoalCurrent = GoalTarget = WarpAspect = 0;
        FocusKind = 0;
        FocusRadius = 0f;
        Tainted = PracticeRun = false;
        ZoneCount = 0;
        _starterSlot = -1;
        _hazardTimer = _reinforceTimer = _linkedWindowTimer = _emptyStageTicks = _escortWayIdx = 0;
        _meterAFrac = _meterBFrac = 0f;
        _dirtySync = false;
    }

    public override string Status(Player p, int value)
    {
        if (Active && !Ending && (value < 0 || value >= TrialsCatalog.Count || value == Faction))
        {
            string title = Words.Text("Ascension.Trials.Name." + Profile.Key);
            return Words.Text("Ascension.Trials.StatusActive", title, Math.Clamp(Stage, 1, 3), ObjectiveLine());
        }

        if ((uint)value >= TrialsCatalog.Count)
            return Words.Text("Ascension.Trials.StatusSummary", p != null ? Conquest.Count(p) : 0, TrialsCatalog.Count);

        TrialsProfile prof = TrialsCatalog.Get(value);
        string name = Words.Text("Ascension.Trials.Name." + prof.Key);
        string hint = Words.Text("Ascension.Trials.Hint." + prof.Key);

        if (Active && !Ending)
            return Words.Text("Ascension.Trials.StatusBusy", Words.Text("Ascension.Trials.Name." + Profile.Key));

        int rank = p != null ? Conquest.Rank(p, value) : 0;
        if (rank < 2)
            return Words.Text("Ascension.Trials.StatusLocked", name);
        if (rank == 2 && Mobilization.TrialRequirement(value) is { } gate)
            return Words.Text(gate);
        if (rank == 2)
            return Words.Text("Ascension.Trials.StatusReady", name, hint);
        return Words.Text("Ascension.Trials.StatusCleared", name, hint);
    }

    internal string ObjectiveLine()
    {
        TrialsProfile prof = Profile;
        return Phase switch
        {
            TrialsPhase.Prep => Words.Text("Ascension.Trials.StagePrep", Math.Clamp(Stage, 1, 3)),
            TrialsPhase.Victory => Words.Text(PracticeRun || Tainted ? "Ascension.Trials.ResultPractice" : "Ascension.Trials.ResultVictory"),
            TrialsPhase.Defeat => Words.Text("Ascension.Trials.ResultDefeat"),
            TrialsPhase.Withdrawn => Words.Text("Ascension.Trials.ResultWithdrawn"),
            _ => prof.Twist switch
            {
                TrialsTwist.SiegeMortar or TrialsTwist.DualRelayRepair or TrialsTwist.WarpTears or TrialsTwist.TrenchTank
                    => Words.Text("Ascension.Trials.ObjDefend", MeterA),
                TrialsTwist.CrusadeBanner or TrialsTwist.RelicSkull
                    => Words.Text("Ascension.Trials.ObjEscort", MeterA, MeterB),
                TrialsTwist.SacredBraziers or TrialsTwist.CodexOrders
                    => Words.Text("Ascension.Trials.ObjHoldZone", MeterA),
                TrialsTwist.RitualRace or TrialsTwist.BlackoutFlare
                    => Words.Text("Ascension.Trials.ObjInterrupt", MeterB),
                TrialsTwist.ShrinkingRing
                    => Words.Text("Ascension.Trials.ObjRing", MeterA),
                TrialsTwist.FourfoldShift
                    => Words.Text("Ascension.Trials.ObjShift." + (WarpAspect & 3)),
                TrialsTwist.AdaptiveAspect
                    => Words.Text("Ascension.Trials.ObjAspect." + (WarpAspect % 3)),
                TrialsTwist.OrderedCircuit
                    => Words.Text("Ascension.Trials.ObjOrdered", Math.Max(1, LowestObjectiveOrder())),
                TrialsTwist.VoidCapacitors
                    => Words.Text(HasActiveShieldAnchors() ? "Ascension.Trials.ObjCrackCapacitors" : "Ascension.Trials.ObjBurnCore"),
                TrialsTwist.LinkedWindow
                    => _linkedWindowTimer > 0
                        ? Words.Text("Ascension.Trials.ObjLinkedWindow", (_linkedWindowTimer + 59) / 60)
                        : Words.Text("Ascension.Trials.Hint." + prof.Key),
                _ => Words.Text("Ascension.Trials.Hint." + prof.Key)
            }
        };
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (!Authority || p == null || !p.active) return;

        if (action == 1)
        {
            // Action 1: Graceful withdrawal from active trial
            if (!Active || Ending)
            {
                Words.Tell(p, "Ascension.Trials.MsgNoneActive", Color.Silver);
                return;
            }
            if (p.whoAmI != _starterSlot && !IsParticipantInRange(p))
            {
                Words.Tell(p, "Ascension.Trials.MsgTooFar", Color.Orange);
                return;
            }
            EndTrial(TrialsPhase.Withdrawn, "Ascension.Trials.MsgWithdrawn");
            return;
        }

        if (action != 0) return;

        // Action 0: Start trial f (0..33)
        if ((uint)value >= TrialsCatalog.Count)
        {
            Words.Tell(p, "Ascension.Trials.MsgInvalidFaction", Color.Orange);
            return;
        }

        if (Active || Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Trials.MsgBusy", Color.Orange);
            return;
        }

        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Trials.MsgIneligible", Color.Orange);
            return;
        }

        int rank = Conquest.Rank(p, value);
        if (rank < 2)
        {
            Words.Tell(p, "Ascension.Trials.MsgNeedRank", Color.Orange, Conquest.FactionTag(value));
            return;
        }

        if (!Conquest.At(p, value))
        {
            Words.Tell(p, "Ascension.Trials.MsgGoToPost", Color.Orange, Conquest.FactionTag(value));
            return;
        }

        if (rank == 2 && Mobilization.TrialRequirement(value) is { } gate)
        {
            Words.Tell(p, gate, Color.Orange);
            return;
        }
        StartTrial(p, value, rank);
    }

    private void StartTrial(Player starter, int faction, int starterRank)
    {
        SweepTrialEntities();
        ResetState(clearEntities: false);

        Vector2 post = Conquest.Post(faction);
        Vector2 anchor = post != Vector2.Zero ? post : starter.Bottom;
        anchor = FindRoomPoint(anchor, 0f, 0f);

        TrialsProfile prof = TrialsCatalog.Get(faction);
        Serial = (ushort)(Serial + 1 == 0 ? 1 : Serial + 1);
        Active = true;
        Faction = faction;
        Phase = TrialsPhase.Prep;
        Stage = 1;
        StageTick = 0;
        TotalTick = 0;
        TimeLimit = prof.TimeLimitTicks;
        AwayTicks = 0;
        Anchor = anchor;
        PracticeRun = starterRank >= 3;
        Tainted = false;
        _starterSlot = starter.whoAmI;
        _scaleTier = ComputeScaleTier(starter);
        _partyCount = Math.Max(1, CountNearbyParticipants());

        BuildArenaSlots(anchor);
        InitTrialLayout(prof);

        object name = Words.Arg("Ascension.Trials.Name." + prof.Key);
        object factionName = Conquest.FactionTag(faction);
        if (PracticeRun)
            Words.Announce("Ascension.Trials.MsgStartPractice", prof.Palette.Accent, factionName, name);
        else
            Words.Announce("Ascension.Trials.MsgStart", prof.Palette.Accent, factionName, name);

        BroadcastFx(0, anchor, faction);
        SyncStateNow();
    }

    private static int ComputeScaleTier(Player p)
    {
        int cleared = p != null ? Conquest.Count(p) : 0;
        int fronts = System.Numerics.BitOperations.PopCount((uint)Crusade.World.Defeated);
        if (NPC.downedMoonlord || NPC.downedGolemBoss || cleared >= 18 || fronts>=6) return 3;
        if (NPC.downedMechBossAny || NPC.downedPlantBoss || cleared >= 9 || fronts>=3) return 2;
        if (Main.hardMode || cleared >= 3 || fronts>=1) return 1;
        return 0;
    }

    internal int ScaleHp(int baseHp)
    {
        float tierMult = _scaleTier switch
        {
            0 => 0.72f,
            1 => 1.35f,
            2 => 2.25f,
            _ => 3.45f
        };
        float partyMult = 1f + Math.Min(1.2f, (_partyCount - 1) * 0.30f);
        return Math.Max(60, (int)(baseHp * tierMult * partyMult));
    }

    internal int HazardDamage(float mult = 1f)
    {
        int baseDmg = _scaleTier switch
        {
            0 => 13,
            1 => 18,
            2 => 23,
            _ => 28
        };
        return Math.Max(8, (int)(baseDmg * mult));
    }

    internal int ContactDamage(bool champion)
    {
        int baseDmg = _scaleTier switch
        {
            0 => 24,
            1 => 36,
            2 => 48,
            _ => 62
        };
        return champion ? (int)(baseDmg * 1.18f) : baseDmg;
    }

    /// <summary>
    /// Probes open non-solid space around a room anchor, supporting layered non-solid platform rooms
    /// with forgiving fallback so a compact room never fails or traps entities inside walls.
    /// </summary>
    private static Vector2 FindRoomPoint(Vector2 origin, float dx, float dy)
    {
        foreach (float scale in new[] { 1f, 0.65f, 0.32f, 0f })
        {
            Vector2 probe = origin + new Vector2(dx * scale, dy * scale);
            int tx = (int)(probe.X / 16f);
            int ty = (int)(probe.Y / 16f);
            if (!WorldGen.InWorld(tx, ty, 12)) continue;

            // Search closest open cell vertically (-7..+8 tiles) that can fit a unit above floor or platform
            for (int d = 0; d <= 8; d++)
            {
                for (int s = 0; s < (d == 0 ? 1 : 2); s++)
                {
                    int j = ty + (s == 0 ? d : -d);
                    if (!WorldGen.InWorld(tx, j, 10)) continue;
                    Tile tile = Main.tile[tx, j];
                    bool hasFloor = tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
                    if (!hasFloor && d < 6) continue;

                    Vector2 foot = new(tx * 16f + 8f, j * 16f);
                    Vector2 box = foot - new Vector2(18f, 46f);
                    if (!Collision.SolidCollision(box, 36, 46) && !Collision.LavaCollision(box, 36, 46))
                        return foot;
                }
            }
        }
        return origin;
    }

    private void BuildArenaSlots(Vector2 anchor)
    {
        _slots[0] = FindRoomPoint(anchor, -195f, 0f);
        _slots[1] = FindRoomPoint(anchor, 195f, 0f);
        _slots[2] = FindRoomPoint(anchor, -145f, -96f);
        _slots[3] = FindRoomPoint(anchor, 145f, -96f);
        _slots[4] = FindRoomPoint(anchor, -255f, -32f);
        _slots[5] = FindRoomPoint(anchor, 255f, -32f);

        _waypoints[0] = FindRoomPoint(anchor, -175f, -12f);
        _waypoints[1] = FindRoomPoint(anchor, 0f, -86f);
        _waypoints[2] = FindRoomPoint(anchor, 175f, -12f);
    }

    internal Vector2 PickRoomSlot(int index)
        => _slots[(uint)index < _slots.Length ? index : 0];

    private void InitTrialLayout(TrialsProfile prof)
    {
        ZoneCount = 0;
        FocusKind = 0;
        FocusPos = Anchor - Vector2.UnitY * 28f;
        FocusRadius = 96f;
        MeterA = 100;
        MeterB = 0;
        _meterAFrac = 100f;
        _meterBFrac = 0f;
        WarpAspect = 0;
        _escortWayIdx = 0;

        switch (prof.Mode)
        {
            case TrialsMode.BastionDefend:
                FocusKind = 1;
                FocusPos = Anchor - Vector2.UnitY * 28f;
                FocusRadius = 96f;
                MeterA = 100;
                _meterAFrac = 100f;
                if (prof.Twist == TrialsTwist.TrenchTank)
                    AddZone(Anchor - Vector2.UnitY * 20f, 118f, TrialsZoneKind.HoldBox);
                break;

            case TrialsMode.MovingEscort:
                FocusKind = 2;
                FocusPos = _waypoints[0] - Vector2.UnitY * 32f;
                FocusRadius = 138f;
                MeterA = 100;
                _meterAFrac = 100f;
                MeterB = 0;
                _meterBFrac = 0f;
                AddZone(_waypoints[0] - Vector2.UnitY * 24f, 88f, TrialsZoneKind.Waypoint);
                break;

            case TrialsMode.TacticalHold:
                FocusKind = 3;
                MeterA = 0;
                _meterAFrac = 0f;
                if (prof.Twist == TrialsTwist.SacredBraziers)
                {
                    AddZone(_waypoints[0] - Vector2.UnitY * 22f, 92f, TrialsZoneKind.BrazierUnlit);
                    AddZone(_waypoints[1] - Vector2.UnitY * 22f, 92f, TrialsZoneKind.BrazierUnlit);
                    AddZone(_waypoints[2] - Vector2.UnitY * 22f, 92f, TrialsZoneKind.BrazierUnlit);
                }
                else if (prof.Twist == TrialsTwist.CodexOrders)
                {
                    AddZone(Anchor - Vector2.UnitY * 24f, 110f, TrialsZoneKind.HoldBox);
                }
                break;

            case TrialsMode.BloodArena when prof.Twist == TrialsTwist.ShrinkingRing:
                FocusKind = 4;
                FocusPos = Anchor - Vector2.UnitY * 26f;
                FocusRadius = 295f;
                MeterA = 100;
                _meterAFrac = 100f;
                break;

            case TrialsMode.HazardGauntlet when prof.Twist == TrialsTwist.MagmaSafePocket:
                AddZone(_slots[2] - Vector2.UnitY * 22f, 84f, TrialsZoneKind.SafePocket);
                break;

            case TrialsMode.PurgeInterrupt when prof.Twist == TrialsTwist.RisingMiasma:
                AddZone(_slots[2] - Vector2.UnitY * 22f, 92f, TrialsZoneKind.SafePocket);
                break;

            case TrialsMode.ShadowCipher when prof.Twist == TrialsTwist.BlackoutFlare:
                AddZone(Anchor - Vector2.UnitY * 24f, 140f, TrialsZoneKind.FlareZone);
                break;
        }
    }

    private void AddZone(Vector2 pos, float radius, TrialsZoneKind kind)
    {
        if (ZoneCount >= MaxZones) return;
        Zones[ZoneCount++] = new TrialsZone { Pos = pos, Radius = radius, Kind = kind };
    }

    internal bool IsParticipantInRange(Player p)
        => Active && p is { active: true, dead: false, ghost: false } && p.DistanceSQ(Anchor) <= ArenaRadius * ArenaRadius;

    private int CountNearbyParticipants()
    {
        int n = 0;
        foreach (Player p in Main.ActivePlayers)
            if (IsParticipantInRange(p)) n++;
        return n;
    }

    internal Player FindTargetPlayer(Vector2 from)
    {
        Player best = null;
        float bestDist = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!IsParticipantInRange(p)) continue;
            float d = p.DistanceSQ(from);
            if (d < bestDist)
            {
                bestDist = d;
                best = p;
            }
        }
        return best;
    }

    internal bool HasActiveShieldAnchors()
    {
        int objType = ModContent.NPCType<TrialsObjectiveNpc>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == objType && n.ModNPC is TrialsObjectiveNpc o && o.Faction == Faction)
                return true;
        }
        return false;
    }

    internal int LowestObjectiveOrder()
    {
        int objType = ModContent.NPCType<TrialsObjectiveNpc>();
        int best = 99;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == objType && n.ModNPC is TrialsObjectiveNpc o && o.Faction == Faction && o.OrderNum > 0)
                best = Math.Min(best, o.OrderNum);
        }
        return best == 99 ? 0 : best;
    }

    internal float GetFoeTempoMultiplier()
    {
        float mult = 1f;
        if (Profile.Twist == TrialsTwist.HowlerEnrage && CountActiveObjectives() > 0)
            mult *= 1.28f;
        if (Profile.Twist == TrialsTwist.FourfoldShift && WarpAspect == 0)
            mult *= 1.24f;
        return mult;
    }

    private int CountActiveFoes()
    {
        int foeType = ModContent.NPCType<TrialsFoeNpc>();
        int c = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == foeType && n.ModNPC is TrialsFoeNpc f && f.Faction == Faction) c++;
        return c;
    }

    private int CountActiveObjectives()
    {
        int objType = ModContent.NPCType<TrialsObjectiveNpc>();
        int c = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == objType && n.ModNPC is TrialsObjectiveNpc o && o.Faction == Faction) c++;
        return c;
    }

    private NPC SpawnFoe(Vector2 footPos, TrialsFoeArchetype arch, TrialsFoeFlags flags, int baseHp, int order = 0)
    {
        if (!Authority) return null;
        Vector2 at = footPos - Vector2.UnitY * 8f;
        int packed = TrialsFoeNpc.Pack(Faction, arch, flags, order);
        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_trial"), (int)at.X, (int)at.Y,
            ModContent.NPCType<TrialsFoeNpc>(), ai0: packed);
        if ((uint)id >= Main.maxNPCs) return null;

        NPC n = Main.npc[id];
        n.life = n.lifeMax = ScaleHp(baseHp);
        n.damage = ContactDamage((flags & TrialsFoeFlags.Champion) != 0);
        n.defense = 6 + _scaleTier * 5 + ((flags & TrialsFoeFlags.Champion) != 0 ? 6 : 0);
        n.value = 0f;
        n.netUpdate = true;
        return n;
    }

    private NPC SpawnObjective(Vector2 footPos, TrialsObjKind kind, int baseHp, int maxTimer = 0,
        TrialsFoeFlags flags = TrialsFoeFlags.None, int orderNum = 0)
    {
        if (!Authority) return null;
        Vector2 at = footPos - Vector2.UnitY * 26f;
        int packed = TrialsObjectiveNpc.Pack(Faction, kind, flags, orderNum);
        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_trial"), (int)at.X, (int)at.Y,
            ModContent.NPCType<TrialsObjectiveNpc>(), ai0: packed, ai2: maxTimer);
        if ((uint)id >= Main.maxNPCs) return null;

        NPC n = Main.npc[id];
        n.life = n.lifeMax = ScaleHp(baseHp);
        n.defense = 4 + _scaleTier * 3;
        n.value = 0f;
        n.netUpdate = true;
        return n;
    }

    private void SpawnHazard(TrialsHazardKind kind, Vector2 pos, Vector2 vel, int telegraph, float param, float dmgMult = 1f)
    {
        if (!Authority) return;
        int packed = TrialsHazardProj.Pack(Faction, kind, Stage >= 3 ? 1 : 0);
        Projectile.NewProjectile(new EntitySource_WorldEvent("wh40k_trial"), pos, vel,
            ModContent.ProjectileType<TrialsHazardProj>(), HazardDamage(dmgMult), 1f, Main.myPlayer,
            packed, telegraph, param);
    }

    private void BeginStage(int stage)
    {
        Stage = stage;
        Phase = stage switch
        {
            1 => TrialsPhase.Stage1,
            2 => TrialsPhase.Stage2,
            _ => TrialsPhase.Stage3
        };
        StageTick = 0;
        _hazardTimer = 54;
        _reinforceTimer = 240;
        _linkedWindowTimer = 0;
        _emptyStageTicks = 0;

        TrialsProfile prof = Profile;
        if (prof.Twist == TrialsTwist.ShrinkingRing)
            FocusRadius = Math.Max(FocusRadius, 240f);
        SpawnStageEncounter(prof, stage);
        BroadcastFx(0, Anchor, Faction);
        _dirtySync = true;
    }

    private void SpawnStageEncounter(TrialsProfile prof, int stage)
    {
        bool final = stage == 3;
        TrialsFoeFlags hunt = prof.Mode is TrialsMode.BastionDefend or TrialsMode.MovingEscort
            ? TrialsFoeFlags.CoreHunter : TrialsFoeFlags.None;
        TrialsFoeFlags reanim = prof.Twist == TrialsTwist.ReanimationLock
            ? TrialsFoeFlags.Reanimates : TrialsFoeFlags.None;

        switch (prof.Mode)
        {
            case TrialsMode.PrecisionConduit:
                if (prof.Twist == TrialsTwist.LinkedWindow)
                {
                    if (stage == 1)
                    {
                        SpawnObjective(_slots[0], TrialsObjKind.Conduit, 175);
                        SpawnObjective(_slots[1], TrialsObjKind.Conduit, 175);
                        SpawnFoe(_slots[2], prof.MainFoe, TrialsFoeFlags.None, 220, 0);
                        SpawnFoe(_slots[3], prof.SupportFoe, TrialsFoeFlags.None, 200, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[0], TrialsObjKind.Conduit, 200);
                        SpawnObjective(_slots[1], TrialsObjKind.Conduit, 200);
                        SpawnFoe(_slots[2], prof.MainFoe, TrialsFoeFlags.None, 240, 0);
                        SpawnFoe(_slots[3], prof.SupportFoe, TrialsFoeFlags.None, 240, 1);
                    }
                    else
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Conduit, 240);
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.Shielded, 420, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 210, 1);
                    }
                }
                else if (prof.Twist == TrialsTwist.PrismCipher)
                {
                    int trueIdx = Main.rand.Next(stage == 1 ? 2 : 3);
                    int sealCount = stage == 1 ? 2 : 3;
                    for (int i = 0; i < sealCount; i++)
                    {
                        var fl = i == trueIdx ? TrialsFoeFlags.TrueCipher : TrialsFoeFlags.Decoy;
                        SpawnObjective(_slots[i], TrialsObjKind.RuneSeal, 160, 0, fl);
                    }
                    if (final)
                        SpawnFoe(_slots[3], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.Shielded, 400, 0);
                    else
                        SpawnFoe(_slots[3], prof.MainFoe, TrialsFoeFlags.None, 230, 0);
                }
                else // OrderedCircuit (Mechanists)
                {
                    int count = stage == 1 ? 2 : 3;
                    for (int i = 0; i < count; i++)
                        SpawnObjective(_slots[i], TrialsObjKind.ServoNode, 165, 0, TrialsFoeFlags.None, orderNum: i + 1);
                    if (final)
                        SpawnFoe(_slots[3], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.Shielded, 420, 0);
                    else
                        SpawnFoe(_slots[3], prof.MainFoe, TrialsFoeFlags.None, 210, 0);
                    SpawnFoe(_slots[4], prof.SupportFoe, TrialsFoeFlags.None, 190, 1);
                }
                break;

            case TrialsMode.RelayChase:
                if (prof.Twist == TrialsTwist.LightningTrail)
                {
                    if (stage == 1)
                    {
                        ZoneCount = 0;
                        AddZone(_waypoints[0] - Vector2.UnitY * 22f, 74f, TrialsZoneKind.Waypoint);
                        GoalCurrent = 0;
                        GoalTarget = 3;
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.None, 240, 0);
                    }
                    else if (stage == 2)
                    {
                        ZoneCount = 0;
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 240, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 240, 1);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 450, 0);
                        SpawnFoe(_slots[2], prof.MainFoe, TrialsFoeFlags.None, 210, 1);
                    }
                }
                else // ScrapStampede (Orc)
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.ScrapRig, TrialsFoeFlags.None, 270, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 195, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.ScrapRig, TrialsFoeFlags.None, 260, 0);
                        SpawnFoe(_slots[1], TrialsFoeArchetype.ScrapRig, TrialsFoeFlags.None, 260, 1);
                        SpawnObjective(_slots[2], TrialsObjKind.Spotter, 160);
                    }
                    else
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.ScrapRig, TrialsFoeFlags.Champion, 480, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 210, 1);
                    }
                }
                break;

            case TrialsMode.PackHunt:
                if (prof.Twist == TrialsTwist.HowlerEnrage)
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 215, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.None, 215, 1);
                        SpawnFoe(_slots[2], prof.SupportFoe, TrialsFoeFlags.None, 200, 2);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Totem, 160);
                        SpawnObjective(_slots[3], TrialsObjKind.Totem, 160);
                        SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 230, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.None, 230, 1);
                    }
                    else
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Totem, 185);
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 450, 0);
                        SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 210, 1);
                    }
                }
                else if (prof.Twist == TrialsTwist.AbyssalLunge)
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.Stalker, TrialsFoeFlags.None, 225, 0);
                        SpawnFoe(_slots[1], TrialsFoeArchetype.Stalker, TrialsFoeFlags.None, 225, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.Stalker, TrialsFoeFlags.None, 240, 0);
                        SpawnFoe(_slots[1], TrialsFoeArchetype.Stalker, TrialsFoeFlags.None, 240, 1);
                        SpawnFoe(_slots[2], prof.SupportFoe, TrialsFoeFlags.None, 210, 2);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 460, 0);
                        SpawnFoe(_slots[0], TrialsFoeArchetype.Stalker, TrialsFoeFlags.None, 215, 1);
                    }
                }
                else // SynapseSever (Hive)
                {
                    if (stage == 1)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Synapse, 200);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 185, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.None, 185, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Synapse, 210);
                        SpawnObjective(_slots[3], TrialsObjKind.Synapse, 210);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 195, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 210, 1);
                    }
                    else
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Synapse, 230);
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.Shielded, 440, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 190, 1);
                    }
                }
                break;

            case TrialsMode.BastionDefend:
                if (prof.Twist == TrialsTwist.WarpTears)
                {
                    if (stage == 1)
                    {
                        SpawnObjective(_slots[0], TrialsObjKind.WarpTear, 180);
                        SpawnObjective(_slots[1], TrialsObjKind.WarpTear, 180);
                        SpawnFoe(_slots[2], prof.MainFoe, hunt, 210, 0);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.WarpTear, 195);
                        SpawnObjective(_slots[1], TrialsObjKind.WarpTear, 195);
                        SpawnFoe(_slots[0], prof.SupportFoe, hunt, 225, 0);
                        SpawnFoe(_slots[3], prof.MainFoe, TrialsFoeFlags.None, 215, 1);
                    }
                    else
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.WarpTear, 210);
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | hunt, 440, 0);
                    }
                }
                else
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], prof.MainFoe, hunt, 210, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, hunt, 210, 1);
                        if (prof.Twist == TrialsTwist.DualRelayRepair)
                            SpawnObjective(_slots[2], TrialsObjKind.ServoNode, 180);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[0], prof.SupportFoe, hunt, 245, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, hunt, 220, 1);
                        SpawnFoe(_slots[3], prof.MainFoe, TrialsFoeFlags.None, 210, 2);
                        if (prof.Twist == TrialsTwist.TrenchTank)
                            SpawnObjective(_slots[2], TrialsObjKind.Spotter, 165);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | hunt, 460, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, hunt, 210, 1);
                        if (prof.Twist == TrialsTwist.DualRelayRepair)
                            SpawnFoe(_slots[2], TrialsFoeArchetype.Drone, TrialsFoeFlags.None, 180, 2);
                    }
                }
                break;

            case TrialsMode.AerialCrucible:
                if (prof.Twist == TrialsTwist.MarkerlightLock)
                {
                    int drones = stage == 2 ? 3 : 2;
                    for (int i = 0; i < drones; i++)
                        SpawnFoe(_slots[2 + (i % 4)], TrialsFoeArchetype.Drone, TrialsFoeFlags.Priority, 145, i);
                    SpawnFoe(_slots[1], prof.BossFoe, final ? TrialsFoeFlags.Champion : TrialsFoeFlags.None, final ? 440 : 250, 3);
                }
                else if (prof.Twist == TrialsTwist.BladeStance)
                {
                    if (stage == 1)
                        SpawnFoe(_slots[1], TrialsFoeArchetype.Duelist, TrialsFoeFlags.None, 290, 0);
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.Duelist, TrialsFoeFlags.None, 260, 0);
                        SpawnFoe(_slots[1], TrialsFoeArchetype.Aerodiver, TrialsFoeFlags.None, 240, 1);
                    }
                    else
                        SpawnFoe(_slots[1], TrialsFoeArchetype.Duelist, TrialsFoeFlags.Champion, 490, 0);
                }
                else // SolarDive (Blood Angels)
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[2], TrialsFoeArchetype.Aerodiver, TrialsFoeFlags.None, 230, 0);
                        SpawnFoe(_slots[3], TrialsFoeArchetype.Aerodiver, TrialsFoeFlags.None, 230, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[2], TrialsFoeArchetype.Aerodiver, TrialsFoeFlags.None, 235, 0);
                        SpawnFoe(_slots[3], TrialsFoeArchetype.Aerodiver, TrialsFoeFlags.None, 235, 1);
                        SpawnFoe(_slots[4], TrialsFoeArchetype.Aerodiver, TrialsFoeFlags.None, 210, 2);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 450, 0);
                        SpawnFoe(_slots[2], TrialsFoeArchetype.Aerodiver, TrialsFoeFlags.None, 220, 1);
                    }
                }
                break;

            case TrialsMode.TacticalHold:
                if (prof.Twist == TrialsTwist.SacredBraziers)
                {
                    _meterAFrac = 0f;
                    MeterA = 0;
                    SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 225, 0);
                    SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 215, 1);
                    if (final)
                        SpawnFoe(_slots[2], prof.BossFoe, TrialsFoeFlags.Champion, 410, 2);
                }
                else if (prof.Twist == TrialsTwist.CodexOrders)
                {
                    if (stage == 1)
                    {
                        _meterAFrac = 0f;
                        MeterA = 0;
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 220, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 215, 1);
                    }
                    else if (stage == 2)
                    {
                        ZoneCount = 0;
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.Priority, 310, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 195, 1);
                        SpawnFoe(_slots[2], prof.MainFoe, TrialsFoeFlags.None, 195, 2);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 455, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 200, 1);
                    }
                }
                else // FourfoldShift (Chaos)
                {
                    WarpAspect = (stage - 1) & 3;
                    if (stage == 1)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Obelisk, 185);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 215, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 210, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Obelisk, 190);
                        SpawnObjective(_slots[3], TrialsObjKind.Obelisk, 190);
                        SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 225, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.None, 225, 1);
                    }
                    else
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Obelisk, 215);
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.Shielded, 440, 0);
                    }
                }
                break;

            case TrialsMode.HazardGauntlet:
                if (stage == 1)
                {
                    SpawnObjective(_slots[0], prof.ObjKind, 180);
                    if (prof.Twist == TrialsTwist.SpotterBarrage)
                        SpawnObjective(_slots[1], prof.ObjKind, 180);
                    SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.None, 225, 0);
                }
                else if (stage == 2)
                {
                    SpawnObjective(_slots[0], prof.ObjKind, 190);
                    SpawnObjective(_slots[1], prof.ObjKind, 190);
                    SpawnFoe(_slots[2], prof.MainFoe, TrialsFoeFlags.None, 230, 0);
                    SpawnFoe(_slots[3], prof.SupportFoe, TrialsFoeFlags.None, 220, 1);
                }
                else
                {
                    SpawnObjective(_slots[2], prof.ObjKind, 210);
                    SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 455, 0);
                    SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 210, 1);
                }
                break;

            case TrialsMode.ShadowCipher:
                if (prof.Twist == TrialsTwist.HydraDecoy)
                {
                    int trueSlot = Main.rand.Next(3);
                    for (int i = 0; i < 3; i++)
                    {
                        var fl = i == trueSlot
                            ? (final ? TrialsFoeFlags.Champion | TrialsFoeFlags.TrueCipher : TrialsFoeFlags.TrueCipher)
                            : TrialsFoeFlags.Decoy;
                        SpawnFoe(_slots[i], i == trueSlot && final ? prof.BossFoe : prof.MainFoe, fl,
                            i == trueSlot && final ? 390 : 215, i);
                    }
                }
                else if (prof.Twist == TrialsTwist.BlackoutFlare)
                {
                    if (stage == 1)
                    {
                        SpawnObjective(_slots[0], TrialsObjKind.Totem, 170);
                        SpawnObjective(_slots[1], TrialsObjKind.Totem, 170);
                        SpawnFoe(_slots[2], prof.MainFoe, TrialsFoeFlags.None, 215, 0);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Totem, 185);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 225, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 225, 1);
                    }
                    else
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.Totem, 200);
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 440, 0);
                    }
                }
                else // GlintAmbush (Raven Guard)
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.TrueCipher, 230, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.Decoy, 160, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.TrueCipher, 240, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.TrueCipher, 240, 1);
                        SpawnFoe(_slots[2], prof.SupportFoe, TrialsFoeFlags.Decoy, 170, 2);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.TrueCipher, 450, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.Decoy, 175, 1);
                    }
                }
                break;

            case TrialsMode.BloodArena:
                if (prof.Twist == TrialsTwist.SpeartipOfficer)
                {
                    _meterBFrac = 0f;
                    MeterB = 0;
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.Priority, 275, 0);
                        SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 185, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.Priority, 310, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 195, 1);
                        SpawnFoe(_slots[2], prof.SupportFoe, TrialsFoeFlags.None, 195, 2);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.Priority, 465, 0);
                        SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 200, 1);
                    }
                }
                else if (prof.Twist == TrialsTwist.AdaptiveAspect)
                {
                    WarpAspect = (stage - 1) % 3;
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.Vanguard, TrialsFoeFlags.None, 220, 0);
                        SpawnFoe(_slots[1], TrialsFoeArchetype.Marksman, TrialsFoeFlags.None, 220, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[0], TrialsFoeArchetype.Stalker, TrialsFoeFlags.None, 240, 0);
                        SpawnFoe(_slots[1], TrialsFoeArchetype.Marksman, TrialsFoeFlags.None, 235, 1);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 470, 0);
                        SpawnFoe(_slots[0], TrialsFoeArchetype.Stalker, TrialsFoeFlags.None, 210, 1);
                    }
                }
                else // ShrinkingRing (World Eaters)
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], prof.MainFoe, TrialsFoeFlags.None, 225, 0);
                        SpawnFoe(_slots[1], prof.MainFoe, TrialsFoeFlags.None, 225, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 250, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, TrialsFoeFlags.None, 250, 1);
                    }
                    else
                    {
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 475, 0);
                    }
                }
                break;

            case TrialsMode.MovingEscort:
                _escortWayIdx = Math.Clamp(stage - 1, 0, 2);
                _meterBFrac = 0f;
                MeterB = 0;
                ZoneCount = 0;
                AddZone(_waypoints[_escortWayIdx] - Vector2.UnitY * 24f, 88f, TrialsZoneKind.Waypoint);
                SpawnFoe(_slots[0], prof.MainFoe, hunt, 215, 0);
                SpawnFoe(_slots[1], prof.SupportFoe, hunt, 215, 1);
                if (final)
                    SpawnFoe(_slots[2], prof.BossFoe, TrialsFoeFlags.Champion | hunt, 420, 2);
                break;

            case TrialsMode.PurgeInterrupt:
                if (prof.Twist == TrialsTwist.VoidCapacitors)
                {
                    if (stage == 1)
                    {
                        SpawnObjective(_slots[0], TrialsObjKind.Capacitor, 200);
                        SpawnObjective(_slots[1], TrialsObjKind.Capacitor, 200);
                        SpawnFoe(_slots[2], TrialsFoeArchetype.Drone, TrialsFoeFlags.None, 185, 0);
                        SpawnFoe(_slots[3], TrialsFoeArchetype.Drone, TrialsFoeFlags.None, 185, 1);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[0], TrialsObjKind.Capacitor, 210);
                        SpawnObjective(_slots[1], TrialsObjKind.Capacitor, 210);
                        SpawnFoe(_slots[2], TrialsFoeArchetype.Juggernaut, TrialsFoeFlags.Shielded, 320, 0);
                    }
                    else
                    {
                        SpawnObjective(_slots[0], TrialsObjKind.Capacitor, 215);
                        SpawnObjective(_slots[1], TrialsObjKind.Capacitor, 215);
                        SpawnFoe(Anchor - Vector2.UnitY * 60f, TrialsFoeArchetype.TitanProxy,
                            TrialsFoeFlags.Champion | TrialsFoeFlags.Shielded, 540, 0);
                    }
                }
                else if (prof.Twist == TrialsTwist.ReanimationLock)
                {
                    if (stage == 1)
                    {
                        SpawnFoe(_slots[0], prof.MainFoe, reanim, 205, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, reanim, 205, 1);
                        SpawnFoe(_slots[2], prof.MainFoe, reanim, 205, 2);
                    }
                    else if (stage == 2)
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.RiftAnchor, 195);
                        SpawnFoe(_slots[0], prof.MainFoe, reanim, 225, 0);
                        SpawnFoe(_slots[1], prof.SupportFoe, reanim, 225, 1);
                    }
                    else
                    {
                        SpawnObjective(_slots[2], TrialsObjKind.RiftAnchor, 215);
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion | TrialsFoeFlags.Shielded, 440, 0);
                        SpawnFoe(_slots[0], prof.MainFoe, reanim, 200, 1);
                    }
                }
                else if (prof.Twist == TrialsTwist.RitualRace)
                {
                    _meterBFrac = Math.Max(0f, _meterBFrac - 18f);
                    MeterB = (int)_meterBFrac;
                    SpawnObjective(_slots[0], TrialsObjKind.Obelisk, 185);
                    SpawnObjective(_slots[1], TrialsObjKind.Obelisk, 185);
                    if (final)
                        SpawnFoe(_slots[2], prof.BossFoe, TrialsFoeFlags.Champion, 420, 0);
                    else
                        SpawnFoe(_slots[2], prof.MainFoe, TrialsFoeFlags.None, 225, 0);
                }
                else // RisingMiasma (Death Guard)
                {
                    int cysts = stage == 2 ? 3 : 2;
                    for (int i = 0; i < cysts; i++)
                        SpawnObjective(_slots[i], TrialsObjKind.Cyst, 165, maxTimer: 540);
                    if (final)
                        SpawnFoe(_slots[1], prof.BossFoe, TrialsFoeFlags.Champion, 455, 0);
                    else
                        SpawnFoe(_slots[3], prof.MainFoe, TrialsFoeFlags.None, 235, 0);
                }
                break;
        }
    }

    internal void DamageFocus(int amount, Vector2 hitPos)
    {
        if (!Authority || !HasProtectableFocus || Ending) return;
        _meterAFrac = Math.Max(0f, _meterAFrac - amount);
        MeterA = (int)MathF.Ceiling(_meterAFrac);
        BroadcastFx(1, hitPos, Faction);
        _dirtySync = true;
        if (MeterA <= 0)
            EndTrial(TrialsPhase.Defeat, "Ascension.Trials.MsgCoreLost");
    }

    internal void OnTrialFoeDamaged(NPC npc, Player attacker, int damageDone)
    {
        if (!Authority || !Active || Ending) return;

        // World Eaters Shrinking Ring: dealing melee/combat hits stabilizes & expands the brass ring!
        if (Profile.Twist == TrialsTwist.ShrinkingRing && damageDone > 0)
        {
            FocusRadius = Math.Min(305f, FocusRadius + 7f);
            _meterAFrac = Math.Min(100f, _meterAFrac + 2.2f);
            MeterA = (int)_meterAFrac;
        }
    }

    internal void OnTrialNpcKilled(NPC npc, bool isObjective)
    {
        if (!Authority || !Active || Ending) return;
        TrialsProfile prof = Profile;

        if (!isObjective && npc.ModNPC is TrialsFoeNpc foe)
        {
            // Tomb Reanimation Lock: spawns a 5s Reanimation Core unless all anchors are already cleared on stage 3
            if (foe.Reanimates && prof.Twist == TrialsTwist.ReanimationLock)
            {
                SpawnObjective(npc.Bottom, TrialsObjKind.ReanimCore, 120, maxTimer: 300);
                BroadcastFx(1, npc.Center, Faction);
            }

            // Alpha Legion / Raven Guard Cipher handling
            if (prof.Twist is TrialsTwist.HydraDecoy or TrialsTwist.GlintAmbush)
            {
                if (foe.IsDecoy)
                {
                    // Wrong decoy triggers punitive blast & spawns an ambush drone in HydraDecoy
                    SpawnHazard(TrialsHazardKind.ShockRing, npc.Center, Vector2.Zero, 18, 125f, 1f);
                    if (prof.Twist == TrialsTwist.HydraDecoy && CountActiveFoes() < 5)
                        SpawnFoe(npc.Bottom, TrialsFoeArchetype.Drone, TrialsFoeFlags.None, 130, 4);
                }
                else if (foe.IsTrueCipher && prof.Twist == TrialsTwist.HydraDecoy)
                {
                    // True Hydra operative identified: shatter all decoys!
                    ClearDecoys();
                }
            }

            // Sons of Horus Speartip Decapitation: slaying the Priority Officer breaks vanguard morale
            if (prof.Twist == TrialsTwist.SpeartipOfficer && foe.IsPriority)
            {
                ClearNonPriorityFoes();
                BroadcastFx(2, npc.Center, Faction);
            }
        }
        else if (isObjective && npc.ModNPC is TrialsObjectiveNpc obj)
        {
            // Dark Angels Linked Conduits: stage 2 opens a 4s window to break the paired conduit
            if (prof.Twist == TrialsTwist.LinkedWindow && Stage == 2 && CountActiveObjectives() > 1)
                _linkedWindowTimer = 240;

            // Thousand Sons Prism Cipher: shattering the True Rune-Seal clears mirror seals & drops shield
            if (prof.Twist == TrialsTwist.PrismCipher && obj.IsTrueCipher)
            {
                ClearDecoyObjectives();
                BroadcastFx(2, npc.Center, Faction);
            }

            // Word Bearers Ritual Race: destroying an Obelisk slashes ritual danger by 25%
            if (prof.Twist == TrialsTwist.RitualRace)
            {
                _meterBFrac = Math.Max(0f, _meterBFrac - 25f);
                MeterB = (int)_meterBFrac;
            }

            // Night Lords Blackout Flare: destroying Terror Totem drops dread & flashes light
            if (prof.Twist == TrialsTwist.BlackoutFlare)
            {
                _meterBFrac = Math.Max(0f, _meterBFrac - 30f);
                MeterB = (int)_meterBFrac;
                BroadcastFx(2, npc.Center, Faction);
            }

            // Hive Synapse Severance: shocks all active broodlings for 45% HP!
            if (prof.Twist == TrialsTwist.SynapseSever && obj.Kind == TrialsObjKind.Synapse)
            {
                ShockTrialFoes(0.45f);
                BroadcastFx(2, npc.Center, Faction);
            }

            // Titans Void-Shield Crack notification
            if (prof.Twist == TrialsTwist.VoidCapacitors && CountActiveObjectives() <= 1)
                BroadcastFx(2, npc.Center, Faction);
        }

        _dirtySync = true;
    }

    internal void OnObjectiveExpired(NPC npc, TrialsObjKind kind)
    {
        if (!Authority || !Active || Ending) return;

        if (kind == TrialsObjKind.ReanimCore)
        {
            // Failed to shatter Reanimation Core in 5s -> revives a Tomb warrior (without infinite reanim chain)
            SpawnFoe(npc.Bottom, Profile.MainFoe, TrialsFoeFlags.None, 185, 0);
            BroadcastFx(1, npc.Center, Faction);
        }
        else if (kind == TrialsObjKind.Cyst)
        {
            // Unpopped Blight Cyst bursts into a toxic Mire Pool & raises miasma pressure
            SpawnHazard(TrialsHazardKind.MirePool, npc.Bottom, Vector2.Zero, 24, 86f, 1f);
            _meterBFrac = Math.Min(100f, _meterBFrac + 22f);
            MeterB = (int)_meterBFrac;
        }
        _dirtySync = true;
    }

    private void ClearDecoys()
    {
        int foeType = ModContent.NPCType<TrialsFoeNpc>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == foeType && n.ModNPC is TrialsFoeNpc f && f.Faction == Faction && f.IsDecoy)
                DespawnNpc(n);
        }
    }

    private void ClearDecoyObjectives()
    {
        int objType = ModContent.NPCType<TrialsObjectiveNpc>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == objType && n.ModNPC is TrialsObjectiveNpc o && o.Faction == Faction && !o.IsTrueCipher)
                DespawnNpc(n);
        }
    }

    private void ClearNonPriorityFoes()
    {
        int foeType = ModContent.NPCType<TrialsFoeNpc>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == foeType && n.ModNPC is TrialsFoeNpc f && f.Faction == Faction && !f.IsPriority)
                DespawnNpc(n);
        }
    }

    private void ShockTrialFoes(float fraction)
    {
        int foeType = ModContent.NPCType<TrialsFoeNpc>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == foeType && n.ModNPC is TrialsFoeNpc f && f.Faction == Faction && !f.IsChampion)
            {
                int dmg = Math.Max(15, (int)(n.lifeMax * fraction));
                n.life = Math.Max(1, n.life - dmg);
                n.netUpdate = true;
            }
        }
    }

    private static void DespawnNpc(NPC n)
    {
        n.life = 0;
        n.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
    }

    private void SweepTrialEntities()
    {
        if (!Authority) return;
        int foeType = ModContent.NPCType<TrialsFoeNpc>();
        int objType = ModContent.NPCType<TrialsObjectiveNpc>();
        int projType = ModContent.ProjectileType<TrialsHazardProj>();

        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == foeType || n.type == objType)
                DespawnNpc(n);

        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type != projType) continue;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: proj.identity, number2: proj.owner);
            proj.Kill();
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Active) return;

        // Clients only smoothly tick local animation counters between server snapshots
        if (!Authority)
        {
            if (AwayTicks == 0 || Ending)
            {
                StageTick++;
                TotalTick++;
            }
            return;
        }

        if (Ending)
        {
            StageTick++;
            if (StageTick >= EndBannerTicks)
            {
                ResetState(clearEntities: true);
                SyncStateNow();
            }
            return;
        }

        // Anti-debug taint check in SinglePlayer: turning debug aids on mid-trial disables progression
        if (Main.netMode == NetmodeID.SinglePlayer && !Tainted)
        {
            Player lp = Main.LocalPlayer;
            if (lp is { active: true, dead: false, ghost: false } && !Conquest.Clean(lp))
            {
                Tainted = true;
                Words.Tell(lp, "Ascension.Trials.MsgTainted", Color.Orange);
                _dirtySync = true;
            }
        }

        Player lead = FindTargetPlayer(Anchor);
        if (lead == null)
        {
            AwayTicks++;
            if (AwayTicks >= WithdrawalLimit)
            {
                EndTrial(TrialsPhase.Withdrawn, "Ascension.Trials.MsgAbandoned");
                return;
            }
            if (AwayTicks % 15 == 1) SyncStateNow();
            return;
        }

        if (AwayTicks > 0)
        {
            AwayTicks = 0;
            _dirtySync = true;
        }

        StageTick++;
        TotalTick++;

        if (TotalTick >= TimeLimit)
        {
            EndTrial(TrialsPhase.Defeat, "Ascension.Trials.MsgTimeout");
            return;
        }

        if (Phase == TrialsPhase.Prep)
        {
            if (StageTick >= PrepDuration)
                BeginStage(Stage);
            else if (StageTick % 12 == 0)
                SyncStateNow();
            return;
        }

        UpdateStageMechanics(lead);

        if (_dirtySync || TotalTick % 12 == 0)
        {
            _dirtySync = false;
            SyncStateNow();
        }
    }

    private void UpdateStageMechanics(Player lead)
    {
        TrialsProfile prof = Profile;

        // 1. Linked Conduit window countdown (Dark Angels stage 2)
        if (_linkedWindowTimer > 0)
        {
            if (CountActiveObjectives() == 0)
            {
                _linkedWindowTimer = 0;
            }
            else if (--_linkedWindowTimer == 0 && CountActiveObjectives() == 1)
            {
                // Window expired -> reform paired conduit at 55% HP and pulse shockwave!
                NPC n = SpawnObjective(_slots[0], TrialsObjKind.Conduit, 120);
                if (n != null) SpawnHazard(TrialsHazardKind.ShockRing, n.Center, Vector2.Zero, 22, 130f, 1f);
                BroadcastFx(1, Anchor, Faction);
            }
        }

        // 2. Bastion Core proximity bolster / Iron Hands dual relay repair
        if (prof.Mode == TrialsMode.BastionDefend)
        {
            bool nearCore = Vector2.Distance(lead.Center, FocusPos) <= FocusRadius;
            if (nearCore && StageTick % 45 == 0 && _meterAFrac < 100f)
            {
                float heal = prof.Twist == TrialsTwist.DualRelayRepair ? 2f : 1f;
                _meterAFrac = Math.Min(100f, _meterAFrac + heal);
                MeterA = (int)_meterAFrac;
            }
        }

        // 3. Moving Escort advancement & checkpoint charging (Black Templars / Blood Ravens)
        if (prof.Mode == TrialsMode.MovingEscort)
        {
            Vector2 dest = _waypoints[_escortWayIdx] - Vector2.UnitY * 32f;
            bool playerNear = Vector2.Distance(lead.Center, FocusPos) <= FocusRadius;
            if (playerNear)
            {
                Vector2 delta = dest - FocusPos;
                if (delta.Length() > 10f)
                    FocusPos += delta.SafeNormalize(Vector2.Zero) * 2.1f;
                else
                    _meterBFrac = Math.Min(100f, _meterBFrac + 0.34f); // ~5s hold at checkpoint
            }
            MeterB = (int)_meterBFrac;
        }

        // 4. White Scars Stage 1 Waypoint Sprint
        if (prof.Twist == TrialsTwist.LightningTrail && Stage == 1 && ZoneCount > 0)
        {
            if (Vector2.Distance(lead.Center, Zones[0].Pos) <= Zones[0].Radius)
            {
                GoalCurrent++;
                BroadcastFx(2, Zones[0].Pos, Faction);
                if (GoalCurrent < GoalTarget)
                {
                    Zones[0].Pos = _waypoints[GoalCurrent % _waypoints.Length] - Vector2.UnitY * 22f;
                }
                else
                {
                    ZoneCount = 0;
                }
                _dirtySync = true;
            }
        }

        // 5. Sisters Sacred Braziers / Ultramarines Codex Fire-Box charging
        if (prof.Twist == TrialsTwist.SacredBraziers && ZoneCount >= 3)
        {
            int idx = Math.Clamp(Stage - 1, 0, 2);
            if (Vector2.Distance(lead.Center, Zones[idx].Pos) <= Zones[idx].Radius)
                _meterAFrac = Math.Min(100f, _meterAFrac + 0.28f); // ~6s presence
            MeterA = (int)_meterAFrac;
            if (MeterA >= 100) Zones[idx].Kind = TrialsZoneKind.BrazierLit;
        }
        else if (prof.Twist == TrialsTwist.CodexOrders && Stage == 1 && ZoneCount > 0)
        {
            if (Vector2.Distance(lead.Center, Zones[0].Pos) <= Zones[0].Radius)
                _meterAFrac = Math.Min(100f, _meterAFrac + 0.30f);
            MeterA = (int)_meterAFrac;
        }

        // 6. World Eaters Shrinking Brass Ring
        if (prof.Twist == TrialsTwist.ShrinkingRing)
        {
            FocusRadius = Math.Max(118f, FocusRadius - 0.14f);
            bool inside = Vector2.Distance(lead.Center, FocusPos) <= FocusRadius;
            if (!inside)
            {
                _meterAFrac = Math.Max(0f, _meterAFrac - 0.25f);
                MeterA = (int)_meterAFrac;
                if (MeterA <= 0)
                {
                    EndTrial(TrialsPhase.Defeat, "Ascension.Trials.MsgRingBroken");
                    return;
                }
            }
        }

        // 7. Timed pressure / danger gauges (Ritual Race, Blackout Flare, Speartip Officer)
        if (prof.Twist == TrialsTwist.RitualRace)
        {
            int obelisks = CountActiveObjectives();
            if (obelisks > 0)
            {
                _meterBFrac = Math.Min(100f, _meterBFrac + obelisks * 0.065f);
                MeterB = (int)_meterBFrac;
                if (MeterB >= 100)
                {
                    EndTrial(TrialsPhase.Defeat, "Ascension.Trials.MsgRitualComplete");
                    return;
                }
            }
        }
        else if (prof.Twist == TrialsTwist.BlackoutFlare)
        {
            bool inFlare = ZoneCount > 0 && Vector2.Distance(lead.Center, Zones[0].Pos) <= Zones[0].Radius;
            int totems = CountActiveObjectives();
            float delta = (inFlare ? -0.06f : 0.08f) + totems * 0.045f;
            _meterBFrac = Math.Clamp(_meterBFrac + delta, 0f, 100f);
            MeterB = (int)_meterBFrac;
            if (MeterB >= 100)
            {
                EndTrial(TrialsPhase.Defeat, "Ascension.Trials.MsgFearOverwhelmed");
                return;
            }
        }
        else if (prof.Twist == TrialsTwist.SpeartipOfficer)
        {
            _meterBFrac = Math.Min(100f, _meterBFrac + 0.055f);
            MeterB = (int)_meterBFrac;
            if (MeterB >= 100)
            {
                // Reinforcement wave arrives and timer resets
                _meterBFrac = 0f;
                MeterB = 0;
                if (CountActiveFoes() < 5)
                    SpawnFoe(_slots[0], prof.SupportFoe, TrialsFoeFlags.None, 175, 0);
            }
        }

        // 8. Chaos Fourfold Shift / Deathwatch Adaptive Aspect periodic rotation
        if (prof.Twist == TrialsTwist.FourfoldShift && StageTick > 0 && StageTick % 540 == 0)
        {
            WarpAspect = (WarpAspect + 1) & 3;
            BroadcastFx(2, Anchor, Faction);
            _dirtySync = true;
        }
        else if (prof.Twist == TrialsTwist.AdaptiveAspect && StageTick > 0 && StageTick % 420 == 0)
        {
            WarpAspect = (WarpAspect + 1) % 3;
            BroadcastFx(2, Anchor, Faction);
            _dirtySync = true;
        }

        // 9. Periodic arena hazards & reinforcements per faction twist
        if (--_hazardTimer <= 0)
        {
            int period = prof.HazardPeriod;
            if (prof.Twist == TrialsTwist.SpotterBarrage && CountActiveObjectives() > 0)
                period = (int)(period * 0.72f);
            _hazardTimer = Math.Max(66, period - Stage * 8);
            EmitArenaHazard(prof, lead);
        }

        if (--_reinforceTimer <= 0)
        {
            _reinforceTimer = 480;
            if (prof.Twist == TrialsTwist.SynapseSever && CountActiveObjectives() > 0 && CountActiveFoes() < 4)
                SpawnFoe(_slots[Main.rand.Next(4)], prof.MainFoe, TrialsFoeFlags.None, 150, 0);
            else if (prof.Twist == TrialsTwist.WarpTears && CountActiveObjectives() > 0 && CountActiveFoes() < 4)
                SpawnFoe(_slots[Main.rand.Next(4)], prof.SupportFoe, TrialsFoeFlags.CoreHunter, 165, 0);
        }

        // 10. Stage completion evaluation
        bool stageClear = EvaluateStageClear(prof);
        if (stageClear)
        {
            if (Stage < 3)
            {
                Stage++;
                Phase = TrialsPhase.Prep;
                StageTick = 0;
                _dirtySync = true;
            }
            else
            {
                HandleVictory();
            }
        }
    }

    private void EmitArenaHazard(TrialsProfile prof, Player lead)
    {
        switch (prof.Twist)
        {
            case TrialsTwist.MagmaSafePocket:
            {
                // Erupt magma geysers outside the safe pocket, then rotate safe pocket periodically
                Vector2 safePos = ZoneCount > 0 ? Zones[0].Pos : Anchor;
                for (int i = 0; i < 2; i++)
                {
                    Vector2 at = _slots[(StageTick / 60 + i * 2) % _slots.Length];
                    if (Vector2.Distance(at, safePos) > 95f)
                        SpawnHazard(TrialsHazardKind.MagmaGeyser, at, Vector2.Zero, 46, 155f);
                }
                break;
            }
            case TrialsTwist.SonicRings:
            {
                int objType = ModContent.NPCType<TrialsObjectiveNpc>();
                bool emitted = false;
                foreach (NPC n in Main.ActiveNPCs)
                {
                    if (n.type == objType && n.ModNPC is TrialsObjectiveNpc o && o.Faction == Faction)
                    {
                        SpawnHazard(TrialsHazardKind.ShockRing, n.Center, Vector2.Zero, 30, 175f);
                        emitted = true;
                    }
                }
                if (!emitted) SpawnHazard(TrialsHazardKind.ShockRing, Anchor - Vector2.UnitY * 32f, Vector2.Zero, 30, 170f);
                break;
            }
            case TrialsTwist.SpotterBarrage:
            case TrialsTwist.SiegeMortar:
                SpawnHazard(TrialsHazardKind.MortarZone, lead.Bottom, Vector2.Zero, 48, 82f);
                if (Stage >= 2)
                    SpawnHazard(TrialsHazardKind.MortarZone, lead.Bottom + new Vector2(Main.rand.Next(-120, 121), 0f), Vector2.Zero, 56, 74f);
                break;

            case TrialsTwist.RiftCleave:
            {
                float ang = Main.rand.NextBool() ? 0.65f : -0.65f;
                SpawnHazard(TrialsHazardKind.RiftSlash, lead.Center, Vector2.Zero, 42, ang);
                break;
            }
            case TrialsTwist.RisingMiasma:
                SpawnHazard(TrialsHazardKind.MirePool, Anchor + new Vector2(Main.rand.Next(-160, 161), 0f), Vector2.Zero, 36, 78f);
                break;

            case TrialsTwist.FourfoldShift:
            {
                TrialsHazardKind hk = WarpAspect switch
                {
                    0 => TrialsHazardKind.ShockRing,
                    1 => TrialsHazardKind.MirePool,
                    2 => TrialsHazardKind.Lance,
                    _ => TrialsHazardKind.RiftSlash
                };
                float param = hk switch
                {
                    TrialsHazardKind.Lance => (lead.Center - (Anchor - Vector2.UnitY * 80f)).SafeNormalize(Vector2.UnitX).ToRotation(),
                    TrialsHazardKind.RiftSlash => 0.72f,
                    TrialsHazardKind.ShockRing => 165f,
                    _ => 76f
                };
                Vector2 at = hk == TrialsHazardKind.Lance ? Anchor - Vector2.UnitY * 80f : lead.Bottom;
                SpawnHazard(hk, at, Vector2.Zero, 40, param);
                break;
            }
            case TrialsTwist.LinkedWindow:
            case TrialsTwist.OrderedCircuit:
            {
                float angle = (lead.Center - (Anchor - Vector2.UnitY * 72f)).SafeNormalize(Vector2.UnitX).ToRotation();
                SpawnHazard(TrialsHazardKind.Lance, Anchor - Vector2.UnitY * 72f, Vector2.Zero, 38, angle);
                break;
            }
            case TrialsTwist.AbyssalLunge:
                SpawnHazard(TrialsHazardKind.JawLunge, lead.Bottom, Vector2.Zero, 38, 130f);
                break;
            case TrialsTwist.SacredBraziers:
                SpawnHazard(TrialsHazardKind.MagmaGeyser, lead.Bottom + new Vector2(Main.rand.Next(-90, 91), 0f), Vector2.Zero, 44, 145f);
                break;
        }
    }

    private bool EvaluateStageClear(TrialsProfile prof)
    {
        int foes = CountActiveFoes();
        int objs = CountActiveObjectives();

        if (prof.Mode == TrialsMode.MovingEscort)
            return MeterB >= 100 && foes == 0;

        if (prof.Twist == TrialsTwist.SacredBraziers)
            return MeterA >= 100 && foes == 0;

        if (prof.Twist == TrialsTwist.CodexOrders && Stage == 1)
            return MeterA >= 100 && foes == 0;

        if (prof.Twist == TrialsTwist.LightningTrail && Stage == 1)
            return GoalCurrent >= GoalTarget && foes == 0;

        if (foes == 0 && objs == 0)
        {
            _emptyStageTicks++;
            return _emptyStageTicks >= 12;
        }
        _emptyStageTicks = 0;
        return false;
    }

    private void HandleVictory()
    {
        SweepTrialEntities();

        int advancedCount = 0;
        if (!Tainted && Mobilization.TrialRequirement(Faction)==null)
        {
            foreach (Player p in Main.ActivePlayers)
            {
                if (!IsParticipantInRange(p)) continue;
                if (!Conquest.Clean(p)) continue;
                if (Conquest.Rank(p, Faction) == 2 && Conquest.Advance(p, Faction, 2))
                    advancedCount++;
            }
        }

        object factionName = Conquest.FactionTag(Faction);
        object trialName = Words.Arg("Ascension.Trials.Name." + Profile.Key);
        if (advancedCount > 0)
            Words.Announce("Ascension.Trials.MsgVictory", Color.Gold, factionName, trialName);
        else
            Words.Announce("Ascension.Trials.MsgPracticeVictory", Color.LightCyan, factionName, trialName);

        Phase = TrialsPhase.Victory;
        StageTick = 0;
        AwayTicks = 0;
        BroadcastFx(3, Anchor, Faction);
        SyncStateNow();
    }

    private void EndTrial(TrialsPhase result, string messageKey)
    {
        SweepTrialEntities();
        Words.Announce(messageKey, result == TrialsPhase.Withdrawn ? Color.Silver : Color.Salmon,
            Conquest.FactionTag(Faction));
        Phase = result;
        StageTick = 0;
        AwayTicks = 0;
        BroadcastFx(4, Anchor, Faction);
        SyncStateNow();
    }
}
