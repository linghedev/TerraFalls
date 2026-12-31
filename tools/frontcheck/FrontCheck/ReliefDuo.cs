using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace FrontCheck;

// Lean opt-in dedicated-server + 2-client QA suite for Velvet (Channel 17) host-disconnect withdrawal relief
// (VelvetSystem.HandleVoluntaryWithdraw). Strictly gated by FRONTCHECK_MODE in { reliefduo_host, reliefduo_p1,
// reliefduo_p2 } on top of FrontGuard's workspace ticket gate. Public APIs only; zero edits to FrontCheck.cs
// or production code; no file sync beyond host-issued late_join_ready.flag.
public sealed class ReliefDuoLab : ModSystem
{
    internal const string ModeHost = "reliefduo_host";
    internal const string ModeP1 = "reliefduo_p1";
    internal const string ModeP2 = "reliefduo_p2";
    internal const string LateJoinFlagFile = "late_join_ready.flag";

    private const string P1Name = "Vanguard";
    private const string P2Name = "VanguardB";
    private const int VelvetChannel = 17, VelvetGateBit = 4, VelvetWinBit = 11;
    private const int VelvetActionStart = 0, VelvetActionWithdraw = 2;
    private const int SlotEmptyHand = 2, SlotP1GateChecked = 3, SlotP2VerifiedRefusal = 4;

    // 60Hz tick bounds (tolerant of 20-45s P2 startup and frame/network drift)
    private const int SyncTimeout = 600, StartFightTimeout = 900, IntroWaitTimeout = 1080;
    private const int LateJoinWaitTimeout = 5400, RefusalWaitTimeout = 2400, HostDisconnectWaitTimeout = 1800;
    private const int WithdrawAcceptTimeout = 480, CleanupTimeout = 720;
    private const int P1TotalTimeout = 9600, P2TotalTimeout = 7200, HostTotalTimeout = 12000;

    internal static ReliefDuoLab Current;
    private static FrontGuard Guard => FrontGuard.Instance;
    private static Player Me => Main.LocalPlayer;

    internal static bool IsHost => Guard?.Mode == ModeHost;
    internal static bool IsP1 => Guard?.Mode == ModeP1;
    internal static bool IsP2 => Guard?.Mode == ModeP2;
    internal static bool IsReliefDuo => IsHost || IsP1 || IsP2;
    internal bool Active => IsReliefDuo && Guard != null && !Guard.Done && !_s.Exiting;

    private sealed class RunState
    {
        public bool WorldReady, Equipped, Exiting;
        public int Tick, StageTick;
        public string Stage = "init";
        public Vector2 SpawnPos, ArenaCenter;
        public int SiteCount, PostCount;
        public bool AllBastionsValid;

        // Shared encounter telemetry
        public ushort Serial;
        public int BossIndex = -1, MaxBossCount, MaxVelvetNpcs, MaxVelvetProjs, AwayTicksAtLost = -1;
        public int VelvetNpcsAfter = -1, VelvetProjsAfter = -1, RelicOnGroundAfter = -1;
        public string PhaseAfter = "";
        public bool SawIntro, SawPhase1, SawWon, SawLost, SawCleanIdleAfter;
        public bool WonBit11Ever, RelicEver, VelvetLootEver;
        public readonly List<string> PhasesSeen = new();
        public readonly HashSet<string> PhasesSeenSet = new(StringComparer.Ordinal);
        public readonly List<string> StatusSamples = new();
        public readonly HashSet<string> StatusSamplesSet = new(StringComparer.Ordinal);

        // Host telemetry
        public bool HostP1Joined, HostSawP1Alone, HostGateUnlocked, HostLateJoinFlagWritten, HostLateJoinTooEarly;
        public int HostP1WhoAmI = -1, HostP1JoinedTick = -1, HostLateJoinFlagTick = -1;
        public bool HostSawP2Joined, HostLateJoinOrderValid, HostP2JoinedMidFight, HostP2InArenaWithHost;
        public string HostLateJoinPhase = "";
        public bool HostObservedRefusalWhileHostPresent, HostP1DisconnectedMidFight, HostFightAliveAfterP1Disconnect;
        public int HostCleanSettleTicks, HostDisconnectGrace, HostSoloDisconnectGrace, HostEarlyEmptyGrace;

        // P1 telemetry
        public bool P1GateRejected, P1StartSent, P1SawP2MidFight, P1SawP2RefusalSignal;
        public bool P1DisconnectedMidFightCleanly, P1BusyAtDisconnect, P1WonAtDisconnect;
        public string P1PhaseAtDisconnect = "";
        public int P1BossCountAtDisconnect = -1, P1StartAttempt, P1MoveCd, P1SawP2Tick = -1, P1RefusalSignalTick = -1;

        // P2 telemetry
        public bool P2LateJoinMidFightOk, P2InArenaWithHost;
        public string P2LateJoinPhase = "";
        public bool P2WithdrawAttemptedWithHost, P2WithdrawRefusalBroken, P2WithdrawRefusedWithHost;
        public bool P2HostGoneObserved, P2FightAliveAfterHostGone, P2WithdrawSentAfterHostGone;
        public int P2MoveCd, P2HostGoneTicks, P2CleanSettleTicks;
    }

    private RunState _s = new();
    private int _broodFangType, _relicType, _bossNpcType;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    public override void OnWorldLoad()
    {
        if (!IsReliefDuo) return;
        _s = new RunState { WorldReady = true };
        Main.autoSave = false;

        PublicLookup.TryItemType("BroodFang", out _broodFangType);
        PublicLookup.TryItemType("VelvetSilencerDiapason", out _relicType);
        _bossNpcType = ModContent.NPCType<VelvetCantorNpc>();

        Guard.RegisterTestAid("Clients are kept invulnerable (immune/full HP/mana, PreKill guard) with standard Astartes/Terminator armor + Lightning Boots on disposable characters.");
        Guard.RegisterTestAid("After P1 verifies locked Gate Bit 4 rejection, Host supplies ONLY public prerequisite Conquest.Win(4, spawn) on the disposable world copy; Win Bit 11 is never granted and Velvet withdrawal/cleanup semantics are unaltered.");
        Guard.RegisterTestAid("Clients use controlled non-solid surface positioning (synced via PlayerControls) to occupy the Velvet arena; zero tiles are modified and no private/internal mod state is accessed.");

        if (IsHost && Main.netMode == NetmodeID.Server) SetStage("host_load_data");
        else if (IsP1) SetStage("p1_equip");
        else if (IsP2) SetStage("p2_equip");
    }

    public override void OnWorldUnload()
    {
        if (IsHost && Guard != null && !Guard.Done)
            FinalizeHost(false, "Server world unloaded before clean completion");
    }

    internal void OnServerPlayerDisconnect(int disconnectingWho)
    {
        if (!IsHost || Guard == null || Guard.Done) return;
        int remaining = Main.player.Count(p => p.active && p.whoAmI != disconnectingWho);
        string leavingName = (uint)disconnectingWho < Main.maxPlayers ? Main.player[disconnectingWho]?.name ?? "" : "";
        VelvetSystem sys = VelvetSystem.Instance;

        Guard.Log("reliefduo_host_player_disconnect", new
        {
            disconnectingWho, leavingName, remaining, stage = _s.Stage,
            phase = sys?.Phase.ToString() ?? "null", serial = sys?.Serial ?? 0, bossCount = CountNpcsOfType(_bossNpcType)
        });

        bool isP1Leaving = (_s.HostP1WhoAmI >= 0 && disconnectingWho == _s.HostP1WhoAmI)
            || string.Equals(leavingName, P1Name, StringComparison.Ordinal);

        if (isP1Leaving && _s.HostSawP2Joined && !_s.HostP1DisconnectedMidFight)
        {
            _s.HostP1DisconnectedMidFight = true;
            Guard.Log("reliefduo_host_p1_disconnected_mid_fight", new
            {
                disconnectingWho, remaining, phase = sys?.Phase.ToString() ?? "null",
                serial = sys?.Serial ?? 0, bossCount = CountNpcsOfType(_bossNpcType),
                observedRefusal = _s.HostObservedRefusalWhileHostPresent
            });
            if (_s.Stage == "host_wait_refusal_and_p1_disconnect")
                SetStage("host_wait_p2_withdraw");
            return;
        }

        if (_s.HostSawP2Joined && _s.SawCleanIdleAfter && remaining == 0)
            FinalizeHost(true, "ReliefDuo completed cleanly and all clients disconnected");
    }

    private void SetStage(string next)
    {
        if (_s.Stage == next) return;
        Guard?.Log("reliefduo_stage", new { from = _s.Stage, to = next, tick = _s.Tick, prevStageTicks = _s.StageTick });
        _s.Stage = next;
        _s.StageTick = 0;
        WriteHeartbeat();
    }

    private void WriteHeartbeat()
    {
        if (Guard == null) return;
        VelvetSystem sys = VelvetSystem.Instance;
        Guard.WriteHeartbeat(_s.Stage, _s.Tick, new
        {
            stageTick = _s.StageTick,
            sites = BastionMap.PlacedSiteCount,
            posts = BastionMap.PlacedPostCount,
            busy = Conquest.Busy,
            wonGate4 = Conquest.Won(VelvetGateBit),
            wonWin11 = Conquest.Won(VelvetWinBit),
            velvetNpcs = CountVelvetNpcs(),
            velvetProjs = CountVelvetProjectiles(),
            velvet = sys == null ? null : new
            {
                active = sys.Active, phase = sys.Phase.ToString(), serial = sys.Serial,
                phaseTick = sys.PhaseTick, awayTicks = sys.AwayTicks, bossIdx = sys.BossIndex,
                bossCount = CountNpcsOfType(_bossNpcType), center = Arr(sys.ArenaCenter)
            },
            players = Main.player.Where(p => p.active).Select(p => new
            {
                p.whoAmI, p.name, x = MathF.Round(p.Bottom.X, 1), y = MathF.Round(p.Bottom.Y, 1),
                selectedItem = p.selectedItem, clean = Conquest.Clean(p)
            }).ToArray()
        });
    }

    private void CaptureBastionSnapshot(out string detail)
    {
        _s.SiteCount = BastionMap.PlacedSiteCount;
        _s.PostCount = BastionMap.PlacedPostCount;
        int validSites = 0, validPosts = 0;
        for (int s = 0; s < Conquest.Sites; s++)
            if (BastionMap.HasSite(s) && IsFiniteNonZero(Conquest.Site(s))) validSites++;
        for (int f = 0; f < Conquest.Factions; f++)
            if (BastionMap.HasPost(f) && IsFiniteNonZero(Conquest.Post(f))) validPosts++;

        _s.AllBastionsValid = _s.SiteCount == Conquest.Sites && _s.PostCount == Conquest.Factions
            && validSites == Conquest.Sites && validPosts == Conquest.Factions;
        detail = $"sites={_s.SiteCount}/{Conquest.Sites}(valid={validSites}), posts={_s.PostCount}/{Conquest.Factions}(valid={validPosts})";
    }

    private static bool IsFiniteNonZero(Vector2 v) => v != Vector2.Zero && float.IsFinite(v.X) && float.IsFinite(v.Y);
    private static bool IsVelvetType(Type t) => t != null && t.Namespace == "Warhammer40kMod.Common.Ascension" && t.Name.StartsWith("Velvet", StringComparison.Ordinal);
    private static string Fmt(Vector2 v) => $"({v.X:0.0},{v.Y:0.0})";
    private static float[] Arr(Vector2 v) => new[] { MathF.Round(v.X, 1), MathF.Round(v.Y, 1) };
    private static Player FindPeerByName(string name) => Main.player.FirstOrDefault(p => p.active && p.whoAmI != Me.whoAmI && p.name == name);

    private int CountNpcsOfType(int npcType)
    {
        int count = 0;
        if (npcType > 0) foreach (NPC n in Main.ActiveNPCs) if (n.type == npcType) count++;
        return count;
    }

    private static int CountVelvetNpcs()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs) if (n.ModNPC != null && IsVelvetType(n.ModNPC.GetType())) count++;
        return count;
    }

    private static int CountVelvetProjectiles()
    {
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles) if (p.ModProjectile != null && IsVelvetType(p.ModProjectile.GetType())) count++;
        return count;
    }

    private bool HasRelicOrVelvetLoot(out bool hasRelic, out bool hasVelvetLoot)
    {
        hasRelic = _relicType > ItemID.None && FrontHelpers.CountGroundItemStacks(_relicType, Vector2.Zero, out _) > 0;
        hasVelvetLoot = false;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!IsHost && p != Me) continue;
            if (_relicType > ItemID.None && FrontHelpers.CountInventoryItem(p, _relicType) > 0) hasRelic = true;
            for (int i = 0; i < 58 && !hasVelvetLoot; i++)
                if (!p.inventory[i].IsAir && p.inventory[i].ModItem != null && IsVelvetType(p.inventory[i].ModItem.GetType()))
                    hasVelvetLoot = true;
        }
        for (int i = 0; i < Main.maxItems && !hasVelvetLoot; i++)
            if (Main.item[i] is { active: true, stack: > 0, ModItem: not null } it && IsVelvetType(it.ModItem.GetType()))
                hasVelvetLoot = true;
        return hasRelic || hasVelvetLoot;
    }

    private void RecordPhase(VelvetPhase phase)
    {
        string name = phase.ToString();
        if (_s.PhasesSeenSet.Add(name))
        {
            _s.PhasesSeen.Add(name);
            Guard?.Log("reliefduo_phase_seen", new
            {
                phase = name, tick = _s.Tick, serial = VelvetSystem.Instance?.Serial ?? 0,
                awayTicks = VelvetSystem.Instance?.AwayTicks ?? -1,
                velvetNpcs = CountVelvetNpcs(), velvetProjs = CountVelvetProjectiles()
            });
        }
    }

    private void SampleStatus(Player contextPlayer)
    {
        if (contextPlayer is not { active: true }) return;
        string st = Conquest.Status(VelvetChannel, contextPlayer, 0);
        if (!string.IsNullOrWhiteSpace(st) && _s.StatusSamplesSet.Add(st) && _s.StatusSamples.Count < 16)
            _s.StatusSamples.Add(st);
    }

    private void SampleEncounterTelemetry(Player statusPlayer)
    {
        VelvetSystem sys = VelvetSystem.Instance;
        if (sys == null) return;

        if (Conquest.Won(VelvetWinBit)) _s.WonBit11Ever = true;
        HasRelicOrVelvetLoot(out bool hasRelic, out bool hasVelvetLoot);
        if (hasRelic) _s.RelicEver = true;
        if (hasVelvetLoot) _s.VelvetLootEver = true;

        _s.MaxBossCount = Math.Max(_s.MaxBossCount, CountNpcsOfType(_bossNpcType));
        _s.MaxVelvetNpcs = Math.Max(_s.MaxVelvetNpcs, CountVelvetNpcs());
        _s.MaxVelvetProjs = Math.Max(_s.MaxVelvetProjs, CountVelvetProjectiles());

        if (statusPlayer != null && (_s.Tick % 15 == 0 || sys.PhaseTick <= 2))
            SampleStatus(statusPlayer);

        if (!sys.Active)
        {
            if (_s.Serial > 0 && _s.SawLost && sys.Phase == VelvetPhase.Idle)
                RecordPhase(VelvetPhase.Idle);
            return;
        }

        if (_s.Serial == 0 && sys.Serial > 0) _s.Serial = sys.Serial;
        if (_s.ArenaCenter == Vector2.Zero && sys.ArenaCenter != Vector2.Zero) _s.ArenaCenter = sys.ArenaCenter;
        if (_s.BossIndex < 0 && sys.BossIndex >= 0) _s.BossIndex = sys.BossIndex;

        RecordPhase(sys.Phase);
        switch (sys.Phase)
        {
            case VelvetPhase.Intro: _s.SawIntro = true; break;
            case VelvetPhase.Phase1: _s.SawPhase1 = true; break;
            case VelvetPhase.Won: _s.SawWon = true; break;
            case VelvetPhase.Lost:
                if (!_s.SawLost)
                {
                    _s.SawLost = true;
                    _s.AwayTicksAtLost = sys.AwayTicks;
                    SampleStatus(statusPlayer);
                }
                break;
        }
    }

    private bool IsPhase1Healthy(VelvetSystem sys)
        => sys is { Active: true, Phase: VelvetPhase.Phase1 } && !sys.Ending &&
           sys.Serial > 0 && (_s.Serial == 0 || sys.Serial == _s.Serial) &&
           sys.Boss != null && CountNpcsOfType(_bossNpcType) == 1 &&
           Conquest.Busy && !Conquest.Won(VelvetWinBit);

    public override void PreUpdatePlayers()
    {
        if (!Active || !_s.WorldReady) return;
        if (!IsHost && Main.gameMenu) return;

        try
        {
            _s.Tick++;
            _s.StageTick++;
            if (_s.Tick % 60 == 0) WriteHeartbeat();

            if (IsHost) TickHost();
            else if (IsP1) TickP1();
            else if (IsP2) TickP2();
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("reliefduo_exception", false, $"stage={_s.Stage}, tick={_s.Tick}: {ex}");
            WriteHeartbeat();
            if (IsHost) FinalizeHost(false, "Unhandled host exception: " + ex.Message);
            else FinishClient(false, "Unhandled client exception: " + ex.Message);
        }
    }

    // ==================== HOST (DEDICATED SERVER) ====================

    private void TickHost()
    {
        if (_s.Stage == "host_load_data")
        {
            FrontHelpers.SetDaytime();
            _s.SpawnPos = new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16);
            CaptureBastionSnapshot(out string bastionDetail);
            VelvetSystem initSys = VelvetSystem.Instance;
            bool clean = !Conquest.Busy && !Conquest.Won(VelvetGateBit) && !Conquest.Won(VelvetWinBit)
                && initSys is { Active: false, Phase: VelvetPhase.Idle }
                && CountVelvetNpcs() == 0 && CountVelvetProjectiles() == 0 && !HasRelicOrVelvetLoot(out _, out _);

            Guard.RecordCheck("reliefduo_host_initial_bastions", _s.AllBastionsValid, bastionDetail);
            Guard.RecordCheck("reliefduo_host_initial_clean", clean,
                $"busy={Conquest.Busy}, won4={Conquest.Won(VelvetGateBit)}, won11={Conquest.Won(VelvetWinBit)}, phase={initSys?.Phase}");
            SetStage("host_wait_p1");
        }

        if (_s.Tick % 300 == 0) FrontHelpers.SetDaytime();

        Player[] activePlayers = Main.player.Where(p => p.active).ToArray();
        Player p1 = activePlayers.FirstOrDefault(p => p.name == P1Name);
        Player p2 = activePlayers.FirstOrDefault(p => p.name == P2Name);

        SampleEncounterTelemetry(p1 ?? p2);
        VelvetSystem sys = VelvetSystem.Instance;

        if (p1 != null && !_s.HostP1Joined && p1.Bottom != Vector2.Zero)
        {
            _s.HostP1Joined = true;
            _s.HostP1WhoAmI = p1.whoAmI;
            _s.HostP1JoinedTick = _s.Tick;
            Guard.Log("reliefduo_host_p1_joined", new { whoAmI = p1.whoAmI, pos = Arr(p1.Bottom), p2Present = p2 != null });
            if (_s.Stage == "host_wait_p1") SetStage("host_wait_gate_check");
        }

        if (p1 != null && p2 == null) _s.HostSawP1Alone = true;
        if (p2 != null && !_s.HostLateJoinFlagWritten) _s.HostLateJoinTooEarly = true;

        // Supply ONLY public prerequisite Gate Bit 4 once P1 finishes locked-gate verification (or 4s fallback)
        if (_s.HostP1Joined && !_s.HostGateUnlocked && p1 != null)
        {
            bool p1Signaled = p1.selectedItem == SlotP1GateChecked;
            bool fallback = _s.HostP1JoinedTick >= 0 && (_s.Tick - _s.HostP1JoinedTick) >= 240;
            if (p1Signaled || fallback)
            {
                _s.HostGateUnlocked = true;
                Conquest.Win(VelvetGateBit, _s.SpawnPos);
                Guard.Log("reliefduo_host_gate_unlocked", new { gateBit = VelvetGateBit, wonGate = Conquest.Won(VelvetGateBit), p1Signaled, fallback });
                SetStage("host_wait_phase1_for_late_join");
            }
        }

        // Write late_join_ready.flag ONLY after Velvet Phase 1 is stable with 1 boss and P1 in arena
        if (!_s.HostLateJoinFlagWritten && _s.HostGateUnlocked && p1 != null &&
            IsPhase1Healthy(sys) && sys.ArenaCenter != Vector2.Zero && sys.IsPlayerNearby(p1) && sys.PhaseTick >= 30)
        {
            _s.HostLateJoinFlagWritten = true;
            _s.HostLateJoinFlagTick = _s.Tick;
            var payload = new
            {
                ts = DateTime.UtcNow.ToString("O"), tick = _s.Tick, domain = "Velvet", channel = VelvetChannel,
                serial = sys.Serial, phase = sys.Phase.ToString(), phaseTick = sys.PhaseTick,
                arenaCenter = Arr(sys.ArenaCenter), bossIndex = sys.BossIndex, p1 = P1Name
            };
            File.WriteAllText(Path.Combine(Guard.RunDir, LateJoinFlagFile),
                JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Guard.Log("reliefduo_host_late_join_flag_written", payload);
            SetStage("host_wait_p2_late_join");
        }

        // Observe P2 genuine late join mid-fight
        if (p2 != null && !_s.HostSawP2Joined && p2.Bottom != Vector2.Zero)
        {
            _s.HostSawP2Joined = true;
            _s.HostLateJoinOrderValid = _s.HostSawP1Alone && _s.HostLateJoinFlagWritten && !_s.HostLateJoinTooEarly;
            _s.HostLateJoinPhase = sys?.Phase.ToString() ?? "Unknown";
            _s.HostP2JoinedMidFight = IsPhase1Healthy(sys);
            Guard.Log("reliefduo_host_p2_late_joined", new
            {
                whoAmI = p2.whoAmI, pos = Arr(p2.Bottom), lateJoinOrderValid = _s.HostLateJoinOrderValid,
                midFight = _s.HostP2JoinedMidFight, phase = _s.HostLateJoinPhase, serial = sys?.Serial ?? 0
            });
            SetStage("host_wait_refusal_and_p1_disconnect");
        }

        // Track P2 in arena with P1 and independent confirmation that refusal kept Phase 1 alive
        if (_s.HostSawP2Joined && p1 != null && p2 != null && IsPhase1Healthy(sys))
        {
            if (sys.IsPlayerNearby(p1) && sys.IsPlayerNearby(p2))
                _s.HostP2InArenaWithHost = true;

            if (!_s.HostObservedRefusalWhileHostPresent &&
                p2.selectedItem == SlotP2VerifiedRefusal &&
                sys.IsPlayerNearby(p1) && sys.IsPlayerNearby(p2))
            {
                _s.HostObservedRefusalWhileHostPresent = true;
                Guard.Log("reliefduo_host_observed_refusal_window", new
                {
                    phase = sys.Phase.ToString(), serial = sys.Serial,
                    bossCount = CountNpcsOfType(_bossNpcType), velvetProjs = CountVelvetProjectiles()
                });
            }
        }

        // Polling backup for P1 disconnect + proving fight survives P1 departure while P2 stays in arena
        if (_s.HostSawP2Joined && p1 == null && p2 != null)
        {
            if (!_s.HostP1DisconnectedMidFight)
            {
                _s.HostP1DisconnectedMidFight = true;
                Guard.Log("reliefduo_host_p1_absent_detected", new { phase = sys?.Phase.ToString() ?? "null", serial = sys?.Serial ?? 0 });
                if (_s.Stage == "host_wait_refusal_and_p1_disconnect") SetStage("host_wait_p2_withdraw");
            }
            if (!_s.HostFightAliveAfterP1Disconnect && IsPhase1Healthy(sys) && sys.IsPlayerNearby(p2))
            {
                _s.HostFightAliveAfterP1Disconnect = true;
                Guard.Log("reliefduo_host_fight_alive_after_p1_disconnect", new
                {
                    phase = sys.Phase.ToString(), serial = sys.Serial, awayTicks = sys.AwayTicks, velvetProjs = CountVelvetProjectiles()
                });
            }
        }

        // Track accepted withdrawal: Lost -> Idle cleanup
        if (_s.Stage == "host_wait_p2_withdraw" && sys is { Phase: VelvetPhase.Lost })
        {
            Guard.Log("reliefduo_host_observed_lost", new { serial = sys.Serial, awayTicks = _s.AwayTicksAtLost });
            SetStage("host_wait_cleanup");
        }
        else if (_s.Stage == "host_wait_cleanup")
        {
            if (sys is { Active: false, Phase: VelvetPhase.Idle } && !Conquest.Busy)
            {
                _s.HostCleanSettleTicks++;
                int npcsNow = CountVelvetNpcs(), projsNow = CountVelvetProjectiles();
                if ((_s.HostCleanSettleTicks >= 20 && npcsNow == 0 && projsNow == 0) || _s.HostCleanSettleTicks >= 60)
                {
                    _s.SawCleanIdleAfter = true;
                    _s.VelvetNpcsAfter = npcsNow;
                    _s.VelvetProjsAfter = projsNow;
                    _s.RelicOnGroundAfter = _relicType > ItemID.None ? FrontHelpers.CountGroundItemStacks(_relicType, Vector2.Zero, out _) : 0;
                    _s.PhaseAfter = sys.Phase.ToString();
                    SampleStatus(p2);
                    Guard.Log("reliefduo_host_cleanup_verified", new
                    {
                        phaseAfter = _s.PhaseAfter, won11 = Conquest.Won(VelvetWinBit), busy = Conquest.Busy,
                        npcsAfter = npcsNow, projsAfter = projsNow, relicGroundAfter = _s.RelicOnGroundAfter
                    });
                    SetStage("host_wait_p2_disconnect");
                }
            }
            else if (_s.StageTick > CleanupTimeout)
            {
                Guard.RecordCheck("reliefduo_host_cleanup_timeout", false, $"Lost -> Idle cleanup timeout at phase={sys?.Phase}, busy={Conquest.Busy}");
                FinalizeHost(false, "Host cleanup timeout");
                return;
            }
        }

        // Disconnect & timeout guards
        if (_s.HostSawP2Joined)
        {
            if (activePlayers.Length == 0)
            {
                if (_s.SawCleanIdleAfter && ++_s.HostDisconnectGrace >= 30)
                {
                    FinalizeHost(true, "ReliefDuo completed cleanly and all clients disconnected");
                    return;
                }
                if (!_s.SawCleanIdleAfter && ++_s.HostEarlyEmptyGrace >= 90)
                {
                    Guard.RecordCheck("reliefduo_host_early_all_disconnect", false, $"All clients disconnected before cleanup at stage={_s.Stage}");
                    FinalizeHost(false, "Clients disconnected before withdrawal cleanup completed");
                    return;
                }
            }
            else _s.HostDisconnectGrace = _s.HostEarlyEmptyGrace = 0;
        }
        else if (_s.HostP1Joined && activePlayers.Length == 0)
        {
            if (++_s.HostSoloDisconnectGrace >= 60)
            {
                Guard.RecordCheck("reliefduo_host_p1_early_disconnect", false, $"P1 disconnected at stage={_s.Stage} before P2 joined");
                FinalizeHost(false, "P1 disconnected before P2 late-join completed");
                return;
            }
        }
        else _s.HostSoloDisconnectGrace = 0;

        if (_s.HostLateJoinFlagWritten && !_s.HostSawP2Joined && (_s.Tick - _s.HostLateJoinFlagTick) > LateJoinWaitTimeout)
        {
            Guard.RecordCheck("reliefduo_host_late_join_timeout", false, $"Timed out waiting {LateJoinWaitTimeout}t for late-joining P2");
            FinalizeHost(false, "Timed out waiting for late-joining P2");
            return;
        }

        if (_s.Tick > HostTotalTimeout)
        {
            Guard.RecordCheck("reliefduo_host_timeout", false, $"Host timeout at tick={_s.Tick}, stage={_s.Stage}, phase={sys?.Phase}");
            FinalizeHost(false, $"Host safety timeout at stage={_s.Stage}");
        }
    }

    private void FinalizeHost(bool passed, string reason)
    {
        if (Guard == null || Guard.Done) return;
        int npcsNow = _s.VelvetNpcsAfter >= 0 ? _s.VelvetNpcsAfter : CountVelvetNpcs();
        int projsNow = _s.VelvetProjsAfter >= 0 ? _s.VelvetProjsAfter : CountVelvetProjectiles();
        int relicGroundNow = _s.RelicOnGroundAfter >= 0 ? _s.RelicOnGroundAfter
            : (_relicType > ItemID.None ? FrontHelpers.CountGroundItemStacks(_relicType, Vector2.Zero, out _) : 0);
        bool wonAfter = Conquest.Won(VelvetWinBit), busyAfter = Conquest.Busy;
        string phaseAfter = string.IsNullOrEmpty(_s.PhaseAfter) ? (VelvetSystem.Instance?.Phase.ToString() ?? "Unknown") : _s.PhaseAfter;
        bool manualWithdraw = _s.SawLost && _s.AwayTicksAtLost >= 0 && _s.AwayTicksAtLost < 60;

        Guard.RecordCheck("reliefduo_host_late_join_mid_fight",
            _s.HostSawP2Joined && _s.HostLateJoinOrderValid && _s.HostP2JoinedMidFight && _s.HostP2InArenaWithHost &&
            _s.Serial > 0 && _s.ArenaCenter != Vector2.Zero && _s.BossIndex >= 0 && _s.MaxBossCount == 1,
            $"p1Alone={_s.HostSawP1Alone}, flag={_s.HostLateJoinFlagWritten}, tooEarly={_s.HostLateJoinTooEarly}, p2Joined={_s.HostSawP2Joined}, midFight={_s.HostP2JoinedMidFight}, phase={_s.HostLateJoinPhase}, inArena={_s.HostP2InArenaWithHost}, serial={_s.Serial}, maxBoss={_s.MaxBossCount}");

        Guard.RecordCheck("reliefduo_host_refusal_then_disconnect_then_withdraw",
            _s.HostObservedRefusalWhileHostPresent && _s.HostP1DisconnectedMidFight && _s.HostFightAliveAfterP1Disconnect && manualWithdraw,
            $"refusalObserved={_s.HostObservedRefusalWhileHostPresent}, p1Disc={_s.HostP1DisconnectedMidFight}, aliveAfterP1Disc={_s.HostFightAliveAfterP1Disconnect}, sawLost={_s.SawLost}, awayAtLost={_s.AwayTicksAtLost}");

        Guard.RecordCheck("reliefduo_host_cleanup_no_win_no_loot_no_busy",
            _s.SawCleanIdleAfter && !_s.SawWon && !_s.WonBit11Ever && !wonAfter && !_s.RelicEver && !_s.VelvetLootEver &&
            relicGroundNow == 0 && !busyAfter && phaseAfter == "Idle" &&
            _s.MaxVelvetNpcs >= 1 && _s.MaxVelvetProjs >= 1 && npcsNow == 0 && projsNow == 0,
            $"idleAfter={_s.SawCleanIdleAfter}, phaseAfter={phaseAfter}, sawWon={_s.SawWon}, won11Ever={_s.WonBit11Ever}, relicEver={_s.RelicEver}, velvetLootEver={_s.VelvetLootEver}, busy={busyAfter}, peak=({_s.MaxVelvetNpcs},{_s.MaxVelvetProjs}), after=({npcsNow},{projsNow})");

        Guard.WriteResult(passed, reason, new
        {
            domain = "Velvet", channel = VelvetChannel, gateBit = VelvetGateBit, winBit = VelvetWinBit,
            ticks = _s.Tick, stage = _s.Stage, siteCount = _s.SiteCount, postCount = _s.PostCount,
            encounterSerial = (int)_s.Serial, arenaCenter = Arr(_s.ArenaCenter), bossIndex = _s.BossIndex,
            maxBossCount = _s.MaxBossCount, maxVelvetNpcsDuringFight = _s.MaxVelvetNpcs, maxVelvetProjsDuringFight = _s.MaxVelvetProjs,
            phasesSeen = _s.PhasesSeen.ToArray(), sawIntro = _s.SawIntro, sawPhase1 = _s.SawPhase1,
            sawWon = _s.SawWon, sawLost = _s.SawLost, awayTicksAtLost = _s.AwayTicksAtLost,
            sawCleanIdleAfter = _s.SawCleanIdleAfter, wonBit11Ever = _s.WonBit11Ever,
            relicEver = _s.RelicEver, velvetLootEver = _s.VelvetLootEver,
            statusCount = _s.StatusSamples.Count, statusSamples = _s.StatusSamples.ToArray(),
            p1JoinedAlone = _s.HostSawP1Alone, lateJoinFlagWritten = _s.HostLateJoinFlagWritten,
            lateJoinTooEarly = _s.HostLateJoinTooEarly, lateJoinOrderValid = _s.HostLateJoinOrderValid,
            lateJoinPhase = _s.HostLateJoinPhase, p2LateJoinedMidFight = _s.HostP2JoinedMidFight,
            p2InArenaWithHost = _s.HostP2InArenaWithHost,
            observedRefusalWhileHostPresent = _s.HostObservedRefusalWhileHostPresent,
            p1DisconnectedMidFight = _s.HostP1DisconnectedMidFight,
            fightAliveAfterP1Disconnect = _s.HostFightAliveAfterP1Disconnect,
            phaseAfter, wonAfter, busyAfter,
            velvetNpcsAfter = npcsNow, velvetProjsAfter = projsNow,
            leftoversAfter = npcsNow + projsNow, relicOnGroundAfter = relicGroundNow
        });
    }

    // ==================== CLIENT HELPERS ====================

    private static void MaintainClientVitals()
    {
        Main.hasFocus = true;
        Me.immune = true; Me.immuneTime = 4; Me.immuneNoBlink = true;
        Me.statLife = Me.statLifeMax2; Me.statMana = Me.statManaMax2;
        Me.noFallDmg = true; Me.hostile = false; Me.gravDir = 1f;
        if (Me.talkNPC >= 0) Me.SetTalkNPC(-1);
        if (Me.chest != -1) Me.chest = -1;
        if (Me.grappling[0] >= 0) Me.RemoveAllGrapplingHooks();
        if (Me.mount.Active) Me.mount.Dismount(Me);
    }

    private void EquipClient(bool isP1)
    {
        _s.Equipped = true;
        Me.ConsumedLifeCrystals = 15; Me.ConsumedManaCrystals = 9;
        Me.statLife = Me.statLifeMax = 400; Me.statMana = Me.statManaMax = 200;

        string pfx = isP1 ? "Astartes" : "Terminator";
        if (PublicLookup.TryItemType(pfx + "Helmet", out int h) &&
            PublicLookup.TryItemType(pfx + "Breastplate", out int b) &&
            PublicLookup.TryItemType(pfx + "Greaves", out int g))
        {
            Me.armor[0] = new Item(h); Me.armor[1] = new Item(b); Me.armor[2] = new Item(g);
        }
        Me.armor[3] = new Item(ItemID.LightningBoots);
        for (int i = 0; i < 58; i++) Me.inventory[i].TurnToAir();

        Me.selectedItem = SlotEmptyHand;
        Me.itemAnimation = Me.itemTime = Me.altFunctionUse = 0;
        Me.controlUseItem = Me.controlUseTile = false; Me.releaseUseItem = true;

        _s.SpawnPos = Me.Bottom;
        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        for (int i = 0; i < 4; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: PlayerItemSlotID.Armor0 + i);

        bool langOk = FrontHelpers.VerifyLocalizedCulture(Guard.ExpectedLang, _broodFangType, out string langDetail);
        Guard.RecordCheck(isP1 ? "reliefduo_p1_language" : "reliefduo_p2_language", langOk, langDetail);
        Guard.Log(isP1 ? "reliefduo_p1_equipped" : "reliefduo_p2_equipped", new
        {
            whoAmI = Me.whoAmI, name = Me.name, spawn = Arr(_s.SpawnPos),
            clean = Conquest.Clean(Me), lang = Language.ActiveCulture.Name
        });
    }

    private static void MoveClientToFeet(Vector2 desiredFeet, ref int moveCd, bool force = false)
    {
        if (!force && moveCd > 0) return;
        Vector2 clamped = new(Math.Clamp(desiredFeet.X, 480f, Main.maxTilesX * 16f - 480f),
                              Math.Clamp(desiredFeet.Y, 480f, Main.maxTilesY * 16f - 480f));
        Vector2 targetFeet = FindSafeGroundFeet(clamped);
        if (!force && Vector2.DistanceSquared(Me.Bottom, targetFeet) <= 22f * 22f) return;

        Me.Bottom = targetFeet;
        Me.velocity = Vector2.Zero;
        Me.fallStart = (int)(Me.position.Y / 16f);
        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        moveCd = 14;
    }

    private static Vector2 FindSafeGroundFeet(Vector2 hintFeet)
    {
        int tx = Math.Clamp((int)(hintFeet.X / 16f), 25, Main.maxTilesX - 25);
        int baseTy = Math.Clamp((int)(hintFeet.Y / 16f), 25, Main.maxTilesY - 25);

        for (int r = 0; r <= 24; r++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (r == 0 && sign > 0) continue;
                int ty = baseTy + r * sign;
                if (!WorldGen.InWorld(tx, ty, 15)) continue;
                Tile tile = Main.tile[tx, ty];
                if (!(tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))) continue;
                Vector2 feet = new(hintFeet.X, ty * 16f);
                Vector2 tl = new(feet.X - Me.width * 0.5f, feet.Y - Me.height);
                if (!Collision.SolidCollision(tl, Me.width, Me.height) && !Collision.LavaCollision(tl, Me.width, Me.height))
                    return feet;
            }

        for (int dy = 0; dy >= -24; dy--)
        {
            int ty = baseTy + dy;
            if (!WorldGen.InWorld(tx, ty, 15)) continue;
            Vector2 feet = new(hintFeet.X, ty * 16f);
            if (!Collision.SolidCollision(new Vector2(feet.X - Me.width * 0.5f, feet.Y - Me.height), Me.width, Me.height))
                return feet;
        }
        return hintFeet;
    }

    private void FailClientStage(string checkId, string reason)
    {
        VelvetSystem sys = VelvetSystem.Instance;
        string diag = $"{reason} | stage={_s.Stage}, stageTick={_s.StageTick}, tick={_s.Tick}, pos={Fmt(Me.Bottom)}, " +
                      $"sites={BastionMap.PlacedSiteCount}, posts={BastionMap.PlacedPostCount}, busy={Conquest.Busy}, " +
                      $"won4={Conquest.Won(VelvetGateBit)}, won11={Conquest.Won(VelvetWinBit)}, " +
                      $"velvet=({sys?.Phase},serial={sys?.Serial},pTick={sys?.PhaseTick},away={sys?.AwayTicks},boss={sys?.BossIndex}), " +
                      $"npcs={CountVelvetNpcs()}, projs={CountVelvetProjectiles()}";
        Guard.RecordCheck(checkId, false, diag);
        FinishClient(false, diag);
    }

    // ==================== P1 (FIGHT HOST WHO EXITS CLEANLY MID-FIGHT: Vanguard) ====================

    private void TickP1()
    {
        if (!Me.active) return;
        MaintainClientVitals();
        if (_s.P1MoveCd > 0) _s.P1MoveCd--;
        SampleEncounterTelemetry(Me);
        VelvetSystem sys = VelvetSystem.Instance;

        if (_s.Tick > P1TotalTimeout)
        {
            FailClientStage("reliefduo_p1_total_timeout", $"P1 exceeded total bound ({P1TotalTimeout}t)");
            return;
        }

        switch (_s.Stage)
        {
            case "p1_equip":
                if (!_s.Equipped && _s.Tick >= 18) { EquipClient(true); SetStage("p1_initial_verify"); }
                break;

            case "p1_initial_verify":
                if (_s.StageTick >= 20 && BastionMap.PlacedSiteCount == Conquest.Sites && BastionMap.PlacedPostCount == Conquest.Factions)
                {
                    CaptureBastionSnapshot(out string detail);
                    SampleStatus(Me);
                    bool ok = _s.AllBastionsValid && Conquest.Clean(Me) && !Conquest.Busy &&
                              !Conquest.Won(VelvetGateBit) && !Conquest.Won(VelvetWinBit) &&
                              sys is { Active: false, Phase: VelvetPhase.Idle } &&
                              CountVelvetNpcs() == 0 && CountVelvetProjectiles() == 0 && !HasRelicOrVelvetLoot(out _, out _);
                    Guard.RecordCheck("reliefduo_p1_initial_state", ok, $"{detail}, clean={Conquest.Clean(Me)}, busy={Conquest.Busy}, phase={sys?.Phase}");
                    SetStage("p1_test_locked_gate");
                }
                else if (_s.StageTick > SyncTimeout) FailClientStage("reliefduo_p1_initial_timeout", "Initial 5 sites / 34 posts sync timeout");
                break;

            case "p1_test_locked_gate":
                if (_s.StageTick == 10) Conquest.Send(VelvetChannel, VelvetActionStart, 0);
                if (_s.StageTick >= 55)
                {
                    _s.P1GateRejected = sys is { Active: false, Phase: VelvetPhase.Idle } && !Conquest.Busy;
                    Guard.RecordCheck("reliefduo_p1_gate_locked_before_prereq", _s.P1GateRejected, $"active={sys?.Active}, phase={sys?.Phase}, busy={Conquest.Busy}");
                    Me.selectedItem = SlotP1GateChecked;
                    NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                    SetStage("p1_wait_gate_unlock");
                }
                break;

            case "p1_wait_gate_unlock":
                if (Conquest.Won(VelvetGateBit))
                {
                    Me.selectedItem = SlotEmptyHand;
                    NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                    SampleStatus(Me);
                    _s.P1StartAttempt = 0;
                    SetStage("p1_start_fight");
                }
                else if (_s.StageTick > SyncTimeout) FailClientStage("reliefduo_p1_gate_unlock_timeout", "Timed out waiting for Gate Bit 4");
                break;

            case "p1_start_fight":
            {
                if (sys is { Active: true } && sys.Serial > 0)
                {
                    _s.P1StartSent = true;
                    Guard.Log("reliefduo_p1_fight_started", new { serial = sys.Serial, phase = sys.Phase.ToString(), center = Arr(sys.ArenaCenter), attempt = _s.P1StartAttempt });
                    SetStage("p1_wait_phase1");
                    break;
                }
                int[] offsets = { 0, 240, -240, 480, -480, 720, -720 };
                int slot = _s.StageTick % 90;
                if (slot == 10 && _s.P1StartAttempt < offsets.Length && offsets[_s.P1StartAttempt] != 0)
                    MoveClientToFeet(new Vector2(_s.SpawnPos.X + offsets[_s.P1StartAttempt], _s.SpawnPos.Y), ref _s.P1MoveCd, force: true);
                else if (slot == 24 && _s.P1StartAttempt < offsets.Length)
                {
                    int off = offsets[_s.P1StartAttempt++];
                    Conquest.Send(VelvetChannel, VelvetActionStart, 0);
                    Guard.Log("reliefduo_p1_send_start", new { attempt = _s.P1StartAttempt, off, pos = Arr(Me.Bottom) });
                }
                else if (_s.StageTick > StartFightTimeout)
                    FailClientStage("reliefduo_p1_start_timeout", $"Velvet failed to start after {_s.P1StartAttempt} attempts near {Fmt(_s.SpawnPos)}");
                break;
            }

            case "p1_wait_phase1":
                if (sys is { Active: true })
                {
                    MoveClientToFeet(sys.ArenaCenter + new Vector2(-120f, 0f), ref _s.P1MoveCd);
                    if (sys.Phase == VelvetPhase.Phase1 && sys.Boss != null)
                    {
                        Guard.Log("reliefduo_p1_entered_phase1", new { serial = sys.Serial, bossIdx = sys.BossIndex, center = Arr(sys.ArenaCenter) });
                        SetStage("p1_hold_for_p2_refusal");
                        break;
                    }
                }
                if (_s.StageTick > IntroWaitTimeout) FailClientStage("reliefduo_p1_intro_timeout", "Timed out waiting for Intro -> Phase 1");
                break;

            case "p1_hold_for_p2_refusal":
            {
                if (sys is not { Active: true } || sys.Ending)
                {
                    FailClientStage("reliefduo_p1_fight_dropped_mid_hold", $"Velvet dropped ({sys?.Phase}) while holding Phase 1");
                    break;
                }
                MoveClientToFeet(sys.ArenaCenter + new Vector2(-120f, 0f), ref _s.P1MoveCd);
                Player p2 = FindPeerByName(P2Name);
                if (p2 != null)
                {
                    if (!_s.P1SawP2MidFight)
                    {
                        _s.P1SawP2MidFight = true;
                        _s.P1SawP2Tick = _s.StageTick;
                        Guard.Log("reliefduo_p1_saw_p2_mid_fight", new { p2Who = p2.whoAmI, phase = sys.Phase.ToString(), serial = sys.Serial });
                    }
                    if (p2.selectedItem == SlotP2VerifiedRefusal)
                    {
                        if (!_s.P1SawP2RefusalSignal)
                        {
                            _s.P1SawP2RefusalSignal = true;
                            _s.P1RefusalSignalTick = _s.StageTick;
                            Guard.Log("reliefduo_p1_saw_p2_refusal_signal", new { tick = _s.Tick, phase = sys.Phase.ToString(), bossCount = CountNpcsOfType(_bossNpcType) });
                        }
                        if (_s.StageTick >= _s.P1RefusalSignalTick + 20)
                        {
                            _s.P1PhaseAtDisconnect = sys.Phase.ToString();
                            _s.P1BusyAtDisconnect = Conquest.Busy;
                            _s.P1WonAtDisconnect = Conquest.Won(VelvetWinBit);
                            _s.P1BossCountAtDisconnect = CountNpcsOfType(_bossNpcType);
                            _s.P1DisconnectedMidFightCleanly = IsPhase1Healthy(sys);
                            FinishClient(true, "ReliefDuo P1 started Velvet Phase 1, held for P2 refusal check, and disconnected cleanly mid-fight");
                        }
                    }
                    else if (_s.P1SawP2Tick >= 0 && (_s.StageTick - _s.P1SawP2Tick) > RefusalWaitTimeout)
                        FailClientStage("reliefduo_p1_refusal_signal_timeout", "Timed out waiting for P2 refusal signal");
                }
                else if (!_s.P1SawP2MidFight && _s.StageTick > LateJoinWaitTimeout)
                    FailClientStage("reliefduo_p1_late_join_timeout", $"Timed out waiting {LateJoinWaitTimeout}t for late-joining P2");
                else if (_s.P1SawP2MidFight && !_s.P1SawP2RefusalSignal)
                    FailClientStage("reliefduo_p1_p2_vanished_early", "P2 disconnected before refusal check completed");
                break;
            }
        }
    }

    // ==================== P2 (LATE JOINER: REFUSAL BEFORE DISCONNECT, WITHDRAWAL AFTER) ====================

    private void TickP2()
    {
        if (!Me.active) return;
        MaintainClientVitals();
        if (_s.P2MoveCd > 0) _s.P2MoveCd--;
        SampleEncounterTelemetry(Me);
        VelvetSystem sys = VelvetSystem.Instance;

        if (_s.Tick > P2TotalTimeout)
        {
            FailClientStage("reliefduo_p2_total_timeout", $"P2 exceeded total bound ({P2TotalTimeout}t)");
            return;
        }

        switch (_s.Stage)
        {
            case "p2_equip":
                if (!_s.Equipped && _s.Tick >= 18) { EquipClient(false); SetStage("p2_late_join_verify"); }
                break;

            case "p2_late_join_verify":
            {
                Player p1 = FindPeerByName(P1Name);
                bool synced = _s.StageTick >= 20 && BastionMap.PlacedSiteCount == Conquest.Sites &&
                              BastionMap.PlacedPostCount == Conquest.Factions && Conquest.Won(VelvetGateBit) &&
                              p1 != null && p1.Bottom != Vector2.Zero && sys is { Active: true, InCombat: true } &&
                              sys.Serial > 0 && sys.ArenaCenter != Vector2.Zero && sys.Boss != null;
                if (synced)
                {
                    CaptureBastionSnapshot(out string detail);
                    SampleStatus(Me);
                    _s.P2LateJoinPhase = sys.Phase.ToString();
                    _s.P2LateJoinMidFightOk = IsPhase1Healthy(sys) && Conquest.Clean(Me) && Conquest.Won(VelvetGateBit) && !HasRelicOrVelvetLoot(out _, out _);
                    Guard.RecordCheck("reliefduo_p2_late_join_bastions", _s.AllBastionsValid, detail);
                    Guard.RecordCheck("reliefduo_p2_late_join_mid_fight_snapshot", _s.P2LateJoinMidFightOk,
                        $"phase={sys.Phase}, serial={sys.Serial}, center={Fmt(sys.ArenaCenter)}, bossIdx={sys.BossIndex}, bossCount={CountNpcsOfType(_bossNpcType)}, busy={Conquest.Busy}, clean={Conquest.Clean(Me)}, won4={Conquest.Won(VelvetGateBit)}, won11={Conquest.Won(VelvetWinBit)}");
                    MoveClientToFeet(sys.ArenaCenter + new Vector2(120f, 0f), ref _s.P2MoveCd, force: true);
                    SetStage("p2_verify_in_arena");
                }
                else if (_s.StageTick > SyncTimeout)
                    FailClientStage("reliefduo_p2_late_join_timeout", "Timed out waiting for mid-fight late-join sync");
                break;
            }

            case "p2_verify_in_arena":
            {
                if (sys is not { Active: true } || sys.Ending) { FailClientStage("reliefduo_p2_inactive_entering_arena", $"Velvet dropped ({sys?.Phase})"); break; }
                MoveClientToFeet(sys.ArenaCenter + new Vector2(120f, 0f), ref _s.P2MoveCd);
                Player p1 = FindPeerByName(P1Name);
                if (_s.StageTick >= 30 && sys.IsPlayerNearby(Me) && Conquest.Clean(Me) && p1 != null && sys.IsPlayerNearby(p1))
                {
                    _s.P2InArenaWithHost = true;
                    Guard.RecordCheck("reliefduo_p2_in_arena_with_host", true, $"me={Fmt(Me.Bottom)}, p1={Fmt(p1.Bottom)}, arena={Fmt(sys.ArenaCenter)}");
                    SetStage("p2_test_withdraw_refused");
                }
                else if (_s.StageTick > SyncTimeout)
                    FailClientStage("reliefduo_p2_in_arena_timeout", $"Arena check failed (nearbyMe={sys.IsPlayerNearby(Me)}, p1={p1 != null}, nearbyP1={p1 != null && sys.IsPlayerNearby(p1)})");
                break;
            }

            case "p2_test_withdraw_refused":
            {
                if (sys is not { Active: true }) { _s.P2WithdrawRefusalBroken = true; FailClientStage("reliefduo_p2_refusal_failed_inactive", "Velvet ended with host present"); break; }
                MoveClientToFeet(sys.ArenaCenter + new Vector2(120f, 0f), ref _s.P2MoveCd);
                Player p1 = FindPeerByName(P1Name);

                if (_s.StageTick == 10 && !_s.P2WithdrawAttemptedWithHost)
                {
                    if (p1 == null || !sys.IsPlayerNearby(p1)) { FailClientStage("reliefduo_p2_host_missing_before_refusal", "Host missing before refusal attempt"); break; }
                    _s.P2WithdrawAttemptedWithHost = true;
                    Conquest.Send(VelvetChannel, VelvetActionWithdraw);
                    Guard.Log("reliefduo_p2_send_withdraw_while_host_present", new { serial = sys.Serial, phase = sys.Phase.ToString(), nearbyMe = sys.IsPlayerNearby(Me), nearbyP1 = sys.IsPlayerNearby(p1) });
                }

                if (_s.P2WithdrawAttemptedWithHost && (sys.Ending || sys.Phase != VelvetPhase.Phase1))
                    _s.P2WithdrawRefusalBroken = true;

                if (_s.StageTick >= 100)
                {
                    _s.P2WithdrawRefusedWithHost = _s.P2WithdrawAttemptedWithHost && !_s.P2WithdrawRefusalBroken && IsPhase1Healthy(sys) && p1 != null && p1.active;
                    Guard.RecordCheck("reliefduo_p2_withdraw_refused_with_host", _s.P2WithdrawRefusedWithHost,
                        $"attempted={_s.P2WithdrawAttemptedWithHost}, broken={_s.P2WithdrawRefusalBroken}, phase={sys.Phase}, serial={sys.Serial}, bossCount={CountNpcsOfType(_bossNpcType)}, p1Active={p1 != null}");
                    if (!_s.P2WithdrawRefusedWithHost)
                    {
                        FinishClient(false, "Pre-disconnect Conquest.Send(17, 2) was not refused while host was still present");
                        break;
                    }
                    Me.selectedItem = SlotP2VerifiedRefusal;
                    NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                    SetStage("p2_wait_host_disconnect");
                }
                break;
            }

            case "p2_wait_host_disconnect":
            {
                if (sys is not { Active: true } || sys.Ending) { FailClientStage("reliefduo_p2_fight_dropped_waiting_host_disconnect", $"Velvet dropped ({sys?.Phase}) waiting for P1 exit"); break; }
                MoveClientToFeet(sys.ArenaCenter + new Vector2(120f, 0f), ref _s.P2MoveCd);
                Player p1 = FindPeerByName(P1Name);

                if (p1 == null || !p1.active)
                {
                    if (!_s.P2HostGoneObserved)
                    {
                        _s.P2HostGoneObserved = true;
                        Guard.Log("reliefduo_p2_host_gone_observed", new { tick = _s.Tick, phase = sys.Phase.ToString(), serial = sys.Serial, awayTicks = sys.AwayTicks });
                    }
                    _s.P2HostGoneTicks++;
                    if (_s.P2HostGoneTicks >= 35 && (_s.MaxVelvetProjs > 0 || _s.P2HostGoneTicks >= 240))
                    {
                        _s.P2FightAliveAfterHostGone = IsPhase1Healthy(sys) && sys.IsPlayerNearby(Me) && Conquest.Clean(Me);
                        Guard.RecordCheck("reliefduo_p2_host_gone_fight_still_active", _s.P2FightAliveAfterHostGone,
                            $"hostGoneTicks={_s.P2HostGoneTicks}, phase={sys.Phase}, bossCount={CountNpcsOfType(_bossNpcType)}, away={sys.AwayTicks}, peakProjs={_s.MaxVelvetProjs}");
                        Me.selectedItem = SlotEmptyHand;
                        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                        SetStage("p2_send_withdraw_after_disconnect");
                    }
                }
                else
                {
                    _s.P2HostGoneTicks = 0;
                    if (_s.StageTick % 60 == 30) { Me.selectedItem = SlotP2VerifiedRefusal; NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI); }
                    if (_s.StageTick > HostDisconnectWaitTimeout)
                        FailClientStage("reliefduo_p2_host_disconnect_timeout", $"Timed out waiting {HostDisconnectWaitTimeout}t for P1 disconnect");
                }
                break;
            }

            case "p2_send_withdraw_after_disconnect":
            {
                if (sys is { Phase: VelvetPhase.Lost })
                {
                    Guard.Log("reliefduo_p2_withdraw_accepted_lost", new { serial = sys.Serial, awayTicks = _s.AwayTicksAtLost });
                    Guard.RecordCheck("reliefduo_p2_withdraw_accepted_after_disconnect",
                        _s.P2WithdrawSentAfterHostGone && _s.SawLost && _s.AwayTicksAtLost >= 0 && _s.AwayTicksAtLost < 60,
                        $"sent={_s.P2WithdrawSentAfterHostGone}, sawLost={_s.SawLost}, awayAtLost={_s.AwayTicksAtLost}");
                    SetStage("p2_wait_cleanup");
                    break;
                }
                if (sys is { Active: true }) MoveClientToFeet(sys.ArenaCenter + new Vector2(120f, 0f), ref _s.P2MoveCd);

                if (_s.StageTick == 10 && !_s.P2WithdrawSentAfterHostGone)
                {
                    if (!IsPhase1Healthy(sys) || !sys.IsPlayerNearby(Me) || !Conquest.Clean(Me))
                    {
                        FailClientStage("reliefduo_p2_preconditions_failed_for_withdraw", $"Invalid state before withdraw: phase={sys?.Phase}, nearby={sys?.IsPlayerNearby(Me)}, clean={Conquest.Clean(Me)}");
                        break;
                    }
                    _s.P2WithdrawSentAfterHostGone = true;
                    Conquest.Send(VelvetChannel, VelvetActionWithdraw);
                    Guard.Log("reliefduo_p2_send_withdraw_after_host_gone", new
                    {
                        serial = sys.Serial, phase = sys.Phase.ToString(), nearbyMe = sys.IsPlayerNearby(Me),
                        velvetNpcs = CountVelvetNpcs(), velvetProjs = CountVelvetProjectiles()
                    });
                }
                else if (_s.StageTick > WithdrawAcceptTimeout)
                    FailClientStage("reliefduo_p2_withdraw_accept_timeout", $"Conquest.Send(17, 2) after host disconnect not accepted within {WithdrawAcceptTimeout}t");
                break;
            }

            case "p2_wait_cleanup":
                if (sys is { Active: false, Phase: VelvetPhase.Idle } && !Conquest.Busy)
                {
                    _s.P2CleanSettleTicks++;
                    int npcsNow = CountVelvetNpcs(), projsNow = CountVelvetProjectiles();
                    if ((_s.P2CleanSettleTicks >= 30 && npcsNow == 0 && projsNow == 0) || _s.P2CleanSettleTicks >= 90)
                    {
                        _s.SawCleanIdleAfter = true;
                        _s.VelvetNpcsAfter = npcsNow;
                        _s.VelvetProjsAfter = projsNow;
                        _s.RelicOnGroundAfter = _relicType > ItemID.None ? FrontHelpers.CountGroundItemStacks(_relicType, Vector2.Zero, out _) : 0;
                        _s.PhaseAfter = sys.Phase.ToString();
                        SampleStatus(Me);
                        FinishClient(true, "ReliefDuo P2 verified refusal with host, accepted Conquest.Send(17, 2) after disconnect, and clean teardown");
                    }
                }
                else if (_s.StageTick > CleanupTimeout)
                    FailClientStage("reliefduo_p2_cleanup_timeout", $"Lost -> Idle cleanup timeout (phase={sys?.Phase}, busy={Conquest.Busy})");
                break;
        }
    }

    // ==================== CLIENT FINALIZATION & HOOKS ====================

    private void FinishClient(bool passed, string reason)
    {
        if (_s.Exiting) return;
        _s.Exiting = true;

        if (IsP1)
        {
            Guard.RecordCheck("reliefduo_p1_start_hold_and_midfight_exit",
                _s.P1StartSent && _s.SawIntro && _s.SawPhase1 && _s.Serial > 0 && _s.ArenaCenter != Vector2.Zero &&
                _s.BossIndex >= 0 && _s.MaxBossCount == 1 && _s.MaxVelvetNpcs >= 1 && _s.MaxVelvetProjs >= 1 &&
                _s.P1SawP2MidFight && _s.P1SawP2RefusalSignal && _s.P1DisconnectedMidFightCleanly &&
                !_s.SawWon && !_s.WonBit11Ever && !_s.RelicEver && !_s.VelvetLootEver,
                $"started={_s.P1StartSent}, intro={_s.SawIntro}, p1={_s.SawPhase1}, serial={_s.Serial}, maxBoss={_s.MaxBossCount}, peak=({_s.MaxVelvetNpcs},{_s.MaxVelvetProjs}), sawP2={_s.P1SawP2MidFight}, refSig={_s.P1SawP2RefusalSignal}, cleanExit={_s.P1DisconnectedMidFightCleanly}, won11Ever={_s.WonBit11Ever}, relicEver={_s.RelicEver}");

            Guard.WriteResult(passed, reason, new
            {
                domain = "Velvet", channel = VelvetChannel, gateBit = VelvetGateBit, winBit = VelvetWinBit,
                ticks = _s.Tick, stage = _s.Stage, whoAmI = Me.whoAmI,
                lang = Language.ActiveCulture.Name, expectedLang = Guard.ExpectedLang,
                siteCount = _s.SiteCount, postCount = _s.PostCount,
                encounterSerial = (int)_s.Serial, arenaCenter = Arr(_s.ArenaCenter), bossIndex = _s.BossIndex,
                maxBossCount = _s.MaxBossCount, maxVelvetNpcsDuringFight = _s.MaxVelvetNpcs, maxVelvetProjsDuringFight = _s.MaxVelvetProjs,
                phasesSeen = _s.PhasesSeen.ToArray(), sawIntro = _s.SawIntro, sawPhase1 = _s.SawPhase1,
                sawWon = _s.SawWon, wonBit11Ever = _s.WonBit11Ever, relicEver = _s.RelicEver, velvetLootEver = _s.VelvetLootEver,
                statusCount = _s.StatusSamples.Count, statusSamples = _s.StatusSamples.ToArray(),
                gateRejectedBeforeUnlock = _s.P1GateRejected, startSent = _s.P1StartSent,
                sawP2MidFight = _s.P1SawP2MidFight, sawP2RefusalSignal = _s.P1SawP2RefusalSignal,
                disconnectedMidFightCleanly = _s.P1DisconnectedMidFightCleanly,
                phaseAtDisconnect = _s.P1PhaseAtDisconnect, busyAtDisconnect = _s.P1BusyAtDisconnect,
                wonAtDisconnect = _s.P1WonAtDisconnect, bossCountAtDisconnect = _s.P1BossCountAtDisconnect
            });
        }
        else
        {
            int npcsNow = _s.VelvetNpcsAfter >= 0 ? _s.VelvetNpcsAfter : CountVelvetNpcs();
            int projsNow = _s.VelvetProjsAfter >= 0 ? _s.VelvetProjsAfter : CountVelvetProjectiles();
            int relicGroundNow = _s.RelicOnGroundAfter >= 0 ? _s.RelicOnGroundAfter
                : (_relicType > ItemID.None ? FrontHelpers.CountGroundItemStacks(_relicType, Vector2.Zero, out _) : 0);
            bool wonAfter = Conquest.Won(VelvetWinBit), busyAfter = Conquest.Busy;
            string phaseAfter = string.IsNullOrEmpty(_s.PhaseAfter) ? (VelvetSystem.Instance?.Phase.ToString() ?? "Unknown") : _s.PhaseAfter;

            Guard.RecordCheck("reliefduo_p2_cleanup_no_win_no_loot_no_busy",
                _s.SawCleanIdleAfter && !_s.SawWon && !_s.WonBit11Ever && !wonAfter && !_s.RelicEver && !_s.VelvetLootEver &&
                relicGroundNow == 0 && !busyAfter && phaseAfter == "Idle" &&
                _s.MaxBossCount == 1 && _s.MaxVelvetNpcs >= 1 && _s.MaxVelvetProjs >= 1 && npcsNow == 0 && projsNow == 0,
                $"idleAfter={_s.SawCleanIdleAfter}, phaseAfter={phaseAfter}, sawWon={_s.SawWon}, won11Ever={_s.WonBit11Ever}, relicEver={_s.RelicEver}, velvetLootEver={_s.VelvetLootEver}, busy={busyAfter}, peak=({_s.MaxVelvetNpcs},{_s.MaxVelvetProjs}), after=({npcsNow},{projsNow})");

            Guard.WriteResult(passed, reason, new
            {
                domain = "Velvet", channel = VelvetChannel, gateBit = VelvetGateBit, winBit = VelvetWinBit,
                ticks = _s.Tick, stage = _s.Stage, whoAmI = Me.whoAmI,
                lang = Language.ActiveCulture.Name, expectedLang = Guard.ExpectedLang,
                siteCount = _s.SiteCount, postCount = _s.PostCount,
                encounterSerial = (int)_s.Serial, arenaCenter = Arr(_s.ArenaCenter), bossIndex = _s.BossIndex,
                maxBossCount = _s.MaxBossCount, maxVelvetNpcsDuringFight = _s.MaxVelvetNpcs, maxVelvetProjsDuringFight = _s.MaxVelvetProjs,
                phasesSeen = _s.PhasesSeen.ToArray(), sawPhase1 = _s.SawPhase1, sawWon = _s.SawWon,
                sawLost = _s.SawLost, awayTicksAtLost = _s.AwayTicksAtLost, sawCleanIdleAfter = _s.SawCleanIdleAfter,
                wonBit11Ever = _s.WonBit11Ever, relicEver = _s.RelicEver, velvetLootEver = _s.VelvetLootEver,
                statusCount = _s.StatusSamples.Count, statusSamples = _s.StatusSamples.ToArray(),
                lateJoinPhase = _s.P2LateJoinPhase, lateJoinMidFightOk = _s.P2LateJoinMidFightOk,
                inArenaWithHost = _s.P2InArenaWithHost,
                withdrawAttemptedWithHost = _s.P2WithdrawAttemptedWithHost,
                withdrawRefusedWithHost = _s.P2WithdrawRefusedWithHost,
                hostGoneObserved = _s.P2HostGoneObserved,
                fightAliveAfterHostGone = _s.P2FightAliveAfterHostGone,
                withdrawSentAfterHostGone = _s.P2WithdrawSentAfterHostGone,
                phaseAfter, wonAfter, busyAfter,
                velvetNpcsAfter = npcsNow, velvetProjsAfter = projsNow,
                leftoversAfter = npcsNow + projsNow, relicOnGroundAfter = relicGroundNow
            });
        }

        WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() => Main.instance.Exit()));
    }

    internal void ApplyControls(Player player)
    {
        if (!Active || IsHost || player.whoAmI != Main.myPlayer) return;
        Vector2 cursor = Me.Center + new Vector2(80f, -16f) - Main.screenPosition;
        Main.mouseX = PlayerInput.MouseX = Math.Clamp((int)cursor.X, 4, Main.screenWidth - 5);
        Main.mouseY = PlayerInput.MouseY = Math.Clamp((int)cursor.Y, 4, Main.screenHeight - 5);
        player.controlLeft = player.controlRight = player.controlJump = player.controlMount = false;
        player.controlUseItem = player.controlUseTile = Main.mouseLeft = Main.mouseRight = false;
        player.releaseUseItem = Main.mouseRightRelease = true;
    }

    internal bool OnPreKill(Player player)
    {
        if (!Active || IsHost || player.whoAmI != Main.myPlayer) return true;
        player.statLife = player.statLifeMax2;
        return false;
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if (Active && !IsHost) matrix.Zoom = Vector2.One;
    }
}

public sealed class ReliefDuoPlayerHooks : ModPlayer
{
    public override void SetControls() => ReliefDuoLab.Current?.ApplyControls(Player);
    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound,
        ref bool genDust, ref PlayerDeathReason damageSource) => ReliefDuoLab.Current?.OnPreKill(Player) ?? true;
    public override void PlayerDisconnect() => ReliefDuoLab.Current?.OnServerPlayerDisconnect(Player.whoAmI);
}
