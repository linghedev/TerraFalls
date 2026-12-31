using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public sealed partial class ConvoySystem : Expedition
{
    public static ConvoySystem Current => ModContent.GetInstance<ConvoySystem>();

    public override int Channel => ConvoyConstants.ChannelId;

    // Only report IsBattle during active cross-region combat stages.
    // Between stages (after saving a checkpoint) IsBattle is false so Conquest.Busy is false
    // and Atlas fast-travel between City, Forge Works, and Hive works uninterrupted.
    // During Chapter C observation, ChapterWorld already manages Busy.
    public override bool IsBattle =>
        Mode == ConvoyMode.Operation && OpPhase is ConvoyStagePhase.Briefing or ConvoyStagePhase.Active;

    public ConvoyMode Mode { get; private set; }
    public ConvoyStagePhase OpPhase { get; private set; }
    public byte StageProgress { get; private set; } // 0=City ready, 1=Works ready, 2=Hive ready, 3=Complete
    public byte ActiveStage { get; private set; }   // 0, 1, 2 during active operation
    public ConvoyDoctrine Doctrine { get; private set; }
    public ConvoyRiskChoice RiskChoice { get; private set; }
    public ConvoyOrder ActiveOrder { get; private set; }

    internal Vector2 OpAnchor { get; private set; }
    internal float StageMeter { get; private set; } // 0..1 objective progress
    internal int StageKills { get; private set; }
    internal int StageQuota { get; private set; }
    internal int StageTick { get; private set; }
    internal int StageTimeLimit { get; private set; }
    internal int AwayTick { get; private set; }
    internal int BarrageCooldown { get; private set; }
    internal int RepairCooldown { get; private set; }
    internal int SpottedNpc { get; private set; } = -1;
    internal int WaypointCount { get; private set; }
    internal int CurrentWaypoint { get; private set; }
    internal int UnitCount { get; private set; }
    internal int RigHp { get; private set; }
    internal int RigMaxHp { get; private set; }
    internal int RigShield { get; private set; }
    internal int FocusOrderTicks { get; private set; }
    internal Vector2 FocusOrderPos { get; private set; }
    internal int EruptionWarnTick { get; private set; }
    internal Vector2 EruptionWarnPos { get; private set; }

    internal readonly ConvoyUnit[] Units = new ConvoyUnit[ConvoyConstants.MaxUnits];
    internal readonly ConvoyShell[] Shells = new ConvoyShell[ConvoyConstants.MaxShells];
    internal readonly ConvoyWaypoint[] Waypoints = new ConvoyWaypoint[ConvoyConstants.MaxWaypoints];

    private sealed class BioNodeProjHitRecord
    {
        public int Type;
        public int Owner;
        public int Identity;
        public readonly ulong[] ReadyAt = new ulong[ConvoyConstants.MaxWaypoints];
    }

    private readonly int[] _playerCommandCd = new int[Main.maxPlayers];
    private readonly Dictionary<int, BioNodeProjHitRecord> _bioNodeProjHits = new();
    private readonly Dictionary<long, ulong> _bioNodeIdStaticGate = new();
    private readonly ulong[,] _bioNodeGlobalProjGate = new ulong[Main.maxPlayers, ConvoyConstants.MaxWaypoints];
    private readonly List<int> _staleBioProjKeys = new();
    private readonly List<long> _staleBioStaticKeys = new();
    private readonly byte[] _bioNodeMeleeHitMask = new byte[Main.maxPlayers];
    private readonly int[] _bioNodeMeleeLastAnim = new int[Main.maxPlayers];
    private readonly int[] _bioNodeMeleeLastItem = new int[Main.maxPlayers];
    private ushort _waveSerial;
    private ushort _waveMark;
    private ushort _observedChapterMark;
    private int _spawnTimer;
    private int _spawnedTotal;
    private int _pressureTimer;
    private int _forgeLoadTicks;
    private int _forgeLoadTarget;
    private int _syncTick;
    private int _endTick;
    private bool _pendingBarrage;
    private Vector2 _pendingBarrageTarget;
    private bool _operationTainted;

    internal bool HasActiveColumn => Mode != ConvoyMode.None && UnitCount > 0;
    internal bool IsOurWaveNpc(ushort wave) => Mode == ConvoyMode.Operation && _waveMark != 0 && wave == _waveMark;

    public Vector2 ColumnCenter => GetColumnCenter();

    public int BioNodesTotal
    {
        get
        {
            int count = 0;
            for (int i = 0; i < WaypointCount; i++)
            {
                if (Waypoints[i].HasNode)
                    count++;
            }
            return count;
        }
    }

    public int BioNodesDestroyed
    {
        get
        {
            int count = 0;
            for (int i = 0; i < WaypointCount; i++)
            {
                if (Waypoints[i].HasNode && !Waypoints[i].NodeAlive)
                    count++;
            }
            return count;
        }
    }

    public Vector2 ActiveBioNodePosition
    {
        get
        {
            if (Mode != ConvoyMode.Operation || ActiveStage != 2)
                return Vector2.Zero;
            if (CurrentWaypoint >= 0 && CurrentWaypoint < WaypointCount && Waypoints[CurrentWaypoint].NodeAlive)
                return Waypoints[CurrentWaypoint].Pos;
            for (int i = 0; i < WaypointCount; i++)
            {
                if (Waypoints[i].NodeAlive)
                    return Waypoints[i].Pos;
            }
            return Vector2.Zero;
        }
    }

    private bool _counterSwarmAnnounced;

    public override void ClearWorld()
    {
        ResetRuntimeState(clearPersistent: true);
    }

    public override void OnWorldUnload()
    {
        ResetRuntimeState(clearPersistent: true);
        if (!Main.dedServ)
            ConvoyArtSystem.ClearPools();
    }

    private void ResetRuntimeState(bool clearPersistent)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && _waveMark != 0)
            BattleOrigin.Clear(wave: _waveMark);

        Mode = ConvoyMode.None;
        OpPhase = ConvoyStagePhase.Idle;
        ActiveStage = 0;
        ActiveOrder = ConvoyOrder.Advance;
        RiskChoice = ConvoyRiskChoice.Fortify;
        OpAnchor = Vector2.Zero;
        StageMeter = 0f;
        StageKills = 0;
        StageQuota = 0;
        StageTick = 0;
        StageTimeLimit = 0;
        AwayTick = 0;
        BarrageCooldown = 0;
        RepairCooldown = 0;
        SpottedNpc = -1;
        WaypointCount = 0;
        CurrentWaypoint = 0;
        UnitCount = 0;
        RigHp = 0;
        RigMaxHp = 0;
        RigShield = 0;
        FocusOrderTicks = 0;
        FocusOrderPos = Vector2.Zero;
        EruptionWarnTick = 0;
        EruptionWarnPos = Vector2.Zero;
        _waveMark = 0;
        _observedChapterMark = 0;
        _spawnTimer = 0;
        _spawnedTotal = 0;
        _pressureTimer = 0;
        _forgeLoadTicks = 0;
        _forgeLoadTarget = 0;
        _syncTick = 0;
        _endTick = 0;
        _pendingBarrage = false;
        _pendingBarrageTarget = Vector2.Zero;
        _counterSwarmAnnounced = false;
        _operationTainted = false;

        Array.Clear(Units);
        Array.Clear(Shells);
        Array.Clear(Waypoints);
        Array.Clear(_playerCommandCd);
        ClearBioNodeHitTracking();

        if (clearPersistent)
        {
            StageProgress = 0;
            Doctrine = ConvoyDoctrine.ArmorSpearhead;
            _waveSerial = 0;
        }
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (StageProgress != 0)
            tag["convoyStage"] = (int)StageProgress;
        if (Doctrine != ConvoyDoctrine.ArmorSpearhead)
            tag["convoyDoctrine"] = (int)Doctrine;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ResetRuntimeState(clearPersistent: true);
        StageProgress = (byte)Math.Clamp(tag.GetInt("convoyStage"), 0, 3);
        Doctrine = (ConvoyDoctrine)Math.Clamp(tag.GetInt("convoyDoctrine"), 0, 2);
    }

    public override string Status(Player p, int value)
    {
        if (Mode == ConvoyMode.Operation && OpPhase is ConvoyStagePhase.Briefing or ConvoyStagePhase.Active)
        {
            int pct = Math.Clamp((int)MathF.Round(StageMeter * 100f), 0, 100);
            string stageKey = ActiveStage switch
            {
                0 => "Ascension.Convoy.StatusOp0",
                1 => "Ascension.Convoy.StatusOp1",
                _ => "Ascension.Convoy.StatusOp2"
            };
            return Words.Text(stageKey, pct);
        }

        if (Mode == ConvoyMode.ChapterC)
            return Words.Text("Ascension.Convoy.StatusChapterC");

        return StageProgress switch
        {
            0 => Words.Text("Ascension.Convoy.StatusReadyCity"),
            1 => Words.Text("Ascension.Convoy.StatusReadyWorks"),
            2 => Words.Text("Ascension.Convoy.StatusReadyHive"),
            _ => Words.Text(Conquest.Won(ConvoyConstants.VictoryBit)
                ? "Ascension.Convoy.StatusCleared"
                : "Ascension.Convoy.StatusReadyCity")
        };
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active)
            return;
        if (!float.IsFinite(aim.X) || !float.IsFinite(aim.Y))
            aim = p.Center;

        if ((uint)p.whoAmI < _playerCommandCd.Length)
        {
            if (_playerCommandCd[p.whoAmI] > 0)
                return;
            _playerCommandCd[p.whoAmI] = ConvoyConstants.CommandThrottleTicks;
        }

        switch (action)
        {
            case 0:
                HandleContinueOrStart(p);
                break;
            case 1:
                HandleTacticalOrder(p, value, aim);
                break;
            case 2:
                HandleDoctrineChoice(p, value);
                break;
            case 3:
                HandleDesignateBarrage(p, aim);
                break;
            case 4:
                HandleRiskChoice(p, value);
                break;
            case 5:
                HandleWithdraw(p);
                break;
            case 6:
                HandleResetCampaign(p);
                break;
        }
    }

    private void HandleContinueOrStart(Player p)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Convoy.NeedClean", Color.Orange);
            return;
        }

        if (Mode == ConvoyMode.Operation && OpPhase is ConvoyStagePhase.Briefing or ConvoyStagePhase.Active)
        {
            if (!IsPlayerNearColumn(p))
            {
                Words.Tell(p, "Ascension.Convoy.TooFar", Color.Orange);
                return;
            }
            ActiveOrder = ConvoyOrder.Advance;
            Words.Tell(p, "Ascension.Convoy.OrderAdvance", new Color(250, 206, 102));
            BroadcastOrderCue((byte)ConvoyOrder.Advance, GetColumnCenter());
            BroadcastSnapshot();
            return;
        }

        if (Mode == ConvoyMode.ChapterC)
        {
            HandleTacticalOrder(p, (int)ConvoyOrder.Advance, p.Center);
            return;
        }

        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Convoy.Busy", Color.Orange);
            return;
        }

        byte targetStage = StageProgress >= 3 ? (byte)0 : StageProgress;
        int siteIndex = StageToSite(targetStage);
        Vector2 sitePos = Conquest.Site(siteIndex);
        if (sitePos == Vector2.Zero || !WorldGen.InWorld((int)(sitePos.X / 16f), (int)(sitePos.Y / 16f), 20))
        {
            Words.Tell(p, "Ascension.Convoy.SiteUnavailable", Color.Orange);
            return;
        }

        if (!Conquest.Near(p, siteIndex))
        {
            string siteMsg = targetStage switch
            {
                0 => "Ascension.Convoy.NeedSiteCity",
                1 => "Ascension.Convoy.NeedSiteWorks",
                _ => "Ascension.Convoy.NeedSiteHive"
            };
            Words.Tell(p, siteMsg, Color.Gold);
            return;
        }

        // Defer replay StageProgress transition until Stage I completes cleanly so
        // aborted/debug-tainted replay attempts never clobber previously cleared progress.
        StartOperationStage(p, targetStage, sitePos);
    }

    private void HandleTacticalOrder(Player p, int value, Vector2 aim)
    {
        if (!HasActiveColumn || Mode == ConvoyMode.None)
        {
            Words.Tell(p, "Ascension.Convoy.NoColumn", Color.Orange);
            return;
        }
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Convoy.NeedClean", Color.Orange);
            return;
        }
        if (!IsPlayerNearColumn(p))
        {
            Words.Tell(p, "Ascension.Convoy.TooFar", Color.Orange);
            return;
        }

        var order = (ConvoyOrder)Math.Clamp(value, 0, 3);
        if (order == ConvoyOrder.Repair)
        {
            if (RepairCooldown > 0)
            {
                Words.Tell(p, "Ascension.Convoy.RepairCooling", Color.Orange, (RepairCooldown + 59) / 60);
                return;
            }
            ExecuteFieldRepair();
            RepairCooldown = ConvoyConstants.RepairCooldownTicks;
            Words.Announce("Ascension.Convoy.OrderRepair", new Color(138, 236, 174));
            BroadcastOrderCue((byte)ConvoyOrder.Repair, GetColumnCenter());
            BroadcastSnapshot();
            return;
        }

        ActiveOrder = order;
        if (order == ConvoyOrder.FocusFire)
        {
            FocusOrderTicks = 240;
            FocusOrderPos = ClampAimNearPlayer(p, aim, 780f);
            SpottedNpc = FindBestValidEnemy(FocusOrderPos, 540f, preferBossOrElite: true);
            if (SpottedNpc < 0)
                SpottedNpc = FindBestValidEnemy(GetColumnCenter(), 760f, preferBossOrElite: true);
        }

        string msgKey = order switch
        {
            ConvoyOrder.Advance => "Ascension.Convoy.OrderAdvance",
            ConvoyOrder.Hold => "Ascension.Convoy.OrderHold",
            _ => "Ascension.Convoy.OrderFocus"
        };
        Color hue = order switch
        {
            ConvoyOrder.Hold => new Color(118, 214, 248),
            ConvoyOrder.FocusFire => new Color(255, 134, 86),
            _ => new Color(250, 206, 102)
        };
        Words.Tell(p, msgKey, hue);
        BroadcastOrderCue((byte)order, order == ConvoyOrder.FocusFire ? FocusOrderPos : GetColumnCenter());
        BroadcastSnapshot();
    }

    private void HandleDoctrineChoice(Player p, int value)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Convoy.NeedClean", Color.Orange);
            return;
        }
        if (Mode == ConvoyMode.Operation && OpPhase == ConvoyStagePhase.Active && ActiveStage == 2)
        {
            Words.Tell(p, "Ascension.Convoy.DoctrineLocked", Color.Orange);
            return;
        }

        Doctrine = (ConvoyDoctrine)Math.Clamp(value, 0, 2);
        ApplyDoctrineBonusesToLiveUnits();
        Conquest.SyncWorld();

        string key = Doctrine switch
        {
            ConvoyDoctrine.ArmorSpearhead => "Ascension.Convoy.DoctrineArmor",
            ConvoyDoctrine.CombinedArtillery => "Ascension.Convoy.DoctrineArtillery",
            _ => "Ascension.Convoy.DoctrineSupply"
        };
        Words.Tell(p, key, new Color(246, 218, 138));
        BroadcastSnapshot();
    }

    private void HandleDesignateBarrage(Player p, Vector2 aim)
    {
        if (!HasActiveColumn || Mode == ConvoyMode.None)
        {
            Words.Tell(p, "Ascension.Convoy.NoColumn", Color.Orange);
            return;
        }
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Convoy.NeedClean", Color.Orange);
            return;
        }
        if (!IsPlayerNearColumn(p))
        {
            Words.Tell(p, "Ascension.Convoy.TooFar", Color.Orange);
            return;
        }
        if (BarrageCooldown > 0)
        {
            Words.Tell(p, "Ascension.Convoy.BarrageCooling", Color.Orange, (BarrageCooldown + 59) / 60);
            return;
        }

        bool hasArtillery = false;
        for (int i = 0; i < UnitCount; i++)
        {
            if (Units[i].Active && Units[i].Alive && Units[i].Kind == ConvoyUnitKind.Artillery)
            {
                hasArtillery = true;
                break;
            }
        }
        if (!hasArtillery)
        {
            Words.Tell(p, "Ascension.Convoy.NoArtillery", Color.Orange);
            return;
        }

        Vector2 target = ClampAimNearPlayer(p, aim, ConvoyConstants.BarrageMaxRange);
        // If triggered from HUD button or aimed at empty space, smart-assist onto the best active combat target.
        if (!HasEnemyOrNodeNear(target, 240f))
        {
            if (SpottedNpc >= 0 && IsValidTargetNpc(SpottedNpc)
                && Main.npc[SpottedNpc].DistanceSQ(p.Center) <= ConvoyConstants.BarrageMaxRange * ConvoyConstants.BarrageMaxRange)
            {
                target = Main.npc[SpottedNpc].Center;
            }
            else
            {
                int bestEnemy = FindBestValidEnemy(p.Center, ConvoyConstants.BarrageMaxRange, preferBossOrElite: true);
                if (bestEnemy >= 0)
                {
                    target = Main.npc[bestEnemy].Center;
                }
                else
                {
                    Vector2 activeNode = ActiveBioNodePosition;
                    if (activeNode != Vector2.Zero && Vector2.DistanceSquared(GetColumnCenter(), activeNode) <= 1200f * 1200f)
                        target = activeNode - Vector2.UnitY * 24f;
                }
            }
        }
        _pendingBarrage = true;
        _pendingBarrageTarget = target;
        BarrageCooldown = Doctrine == ConvoyDoctrine.CombinedArtillery
            ? (int)(ConvoyConstants.BarrageCooldownTicks * 0.8f)
            : ConvoyConstants.BarrageCooldownTicks;

        Words.Announce("Ascension.Convoy.BarrageInbound", new Color(255, 168, 72));
        BroadcastOrderCue(10, target);
        BroadcastSnapshot();
    }

    private void HandleRiskChoice(Player p, int value)
    {
        if (Mode != ConvoyMode.Operation || OpPhase is not (ConvoyStagePhase.Briefing or ConvoyStagePhase.Active) || ActiveStage == 0)
        {
            Words.Tell(p, "Ascension.Convoy.RiskUnavailable", Color.Orange);
            return;
        }
        if (!Conquest.Clean(p) || !IsPlayerNearColumn(p))
        {
            Words.Tell(p, "Ascension.Convoy.TooFar", Color.Orange);
            return;
        }

        var next = (ConvoyRiskChoice)Math.Clamp(value, 0, 1);
        if (next == RiskChoice)
            return;

        RiskChoice = next;
        if (RiskChoice == ConvoyRiskChoice.Fortify)
        {
            RigShield = Math.Min(RigMaxHp / 3, RigShield + 140);
            Words.Announce("Ascension.Convoy.ChoiceFortify", new Color(118, 214, 248));
        }
        else
        {
            Words.Announce("Ascension.Convoy.ChoiceOverclock", new Color(255, 134, 72));
        }
        BroadcastOrderCue((byte)(20 + (byte)RiskChoice), GetColumnCenter());
        BroadcastSnapshot();
    }

    private void HandleWithdraw(Player p)
    {
        if (Mode != ConvoyMode.Operation || OpPhase is not (ConvoyStagePhase.Briefing or ConvoyStagePhase.Active))
        {
            Words.Tell(p, "Ascension.Convoy.NoOperation", Color.Orange);
            return;
        }
        Words.Announce("Ascension.Convoy.Withdrawn", Color.LightGray);
        FinishOperation(won: false, announceDefault: false);
    }

    private void HandleResetCampaign(Player p)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Convoy.NeedClean", Color.Orange);
            return;
        }
        if (Conquest.Busy || Mode == ConvoyMode.Operation)
        {
            Words.Tell(p, "Ascension.Convoy.Busy", Color.Orange);
            return;
        }

        StageProgress = 0;
        Conquest.SyncWorld();
        Words.Tell(p, "Ascension.Convoy.ResetDone", Color.Gold);
        BroadcastSnapshot();
    }

    internal static int StageToSite(byte stage) => stage switch
    {
        0 => ConvoyConstants.SiteCity,
        1 => ConvoyConstants.SiteWorks,
        _ => ConvoyConstants.SiteHive
    };

    internal Vector2 GetColumnCenter()
    {
        for (int i = 0; i < UnitCount; i++)
        {
            if (Units[i].Active && Units[i].Kind == ConvoyUnitKind.SupplyRig)
                return Units[i].Pos;
        }
        if (Mode == ConvoyMode.ChapterC && ChapterWorld.World is { Active: true } cw)
            return cw.Scene.Center;
        if (OpAnchor != Vector2.Zero)
            return OpAnchor;
        return UnitCount > 0 ? Units[0].Pos : Vector2.Zero;
    }

    internal bool IsPlayerNearColumn(Player p)
    {
        Vector2 center = GetColumnCenter();
        if (center == Vector2.Zero) return false;
        return p.DistanceSQ(center) <= ConvoyConstants.EngageRadius * ConvoyConstants.EngageRadius;
    }

    private static Vector2 ClampAimNearPlayer(Player p, Vector2 aim, float maxRange)
    {
        Vector2 delta = aim - p.Center;
        float dist = delta.Length();
        if (dist > maxRange && dist > 0.001f)
            aim = p.Center + delta * (maxRange / dist);

        float minX = 24f * 16f;
        float maxX = (Main.maxTilesX - 24f) * 16f;
        float minY = 24f * 16f;
        float maxY = (Main.maxTilesY - 24f) * 16f;
        return new Vector2(Math.Clamp(aim.X, minX, maxX), Math.Clamp(aim.Y, minY, maxY));
    }

    internal void ClearBioNodeHitTracking()
    {
        _bioNodeProjHits.Clear();
        _bioNodeIdStaticGate.Clear();
        Array.Clear(_bioNodeGlobalProjGate);
        _staleBioProjKeys.Clear();
        _staleBioStaticKeys.Clear();
        Array.Clear(_bioNodeMeleeHitMask);
        Array.Clear(_bioNodeMeleeLastAnim);
        Array.Clear(_bioNodeMeleeLastItem);
    }

    internal static bool IsSinglePlayerDebugTainted()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return false;
        if (Conquest.Assisted)
            return true;
        Player local = Main.LocalPlayer;
        return local is { active: true } && OathValidator.IsDebugOrTrialBlocked(local);
    }

    internal void OnWaveNpcKilled(NPC npc, BattleOrigin origin)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsOurWaveNpc(origin.Wave))
            return;

        if (_operationTainted || IsSinglePlayerDebugTainted())
        {
            _operationTainted = true;
            return;
        }

        StageKills = Math.Min(StageQuota, StageKills + 1);
        if (SpottedNpc == npc.whoAmI)
            SpottedNpc = -1;
    }
}

public sealed class ConvoyWaveTracker : GlobalNPC
{
    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var sys = ConvoySystem.Current;
        if (sys == null || sys.Mode != ConvoyMode.Operation)
            return;

        var origin = npc.GetGlobalNPC<BattleOrigin>();
        if (sys.IsOurWaveNpc(origin.Wave))
            sys.OnWaveNpcKilled(npc, origin);
    }
}
