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

// Non-shipping, opt-in dedicated-server + 2-real-clients QA suite for a Terra Falls 2.0
// final 4-phase domain encounter: Module Velvet (The Velvet Nave, Channel 17, Gate Bit 4, Win Bit 11).
//
// Why Velvet (Channel 17) for multiplayer verification:
//   - Full public snapshot API on VelvetSystem.Instance (no private/internal access or reflection).
//   - Clean public prerequisite bit (Conquest.Won(4), unlocked on server via public Conquest.Win(4, ...)).
//   - Explicit server-enforced non-host withdraw protection (HandleVoluntaryWithdraw rejects non-host
//     clients with HostOnlyWithdraw even while inside the arena).
//   - Genuine mid-fight late-join NetSend/NetReceive sync during Phase 1 (which has no annihilation timer),
//     plus deterministic multi-client counter mechanics in Phase 2 (Acoustic Alcoves, Resonator Core shatter,
//     Action 1 Null-Focus) and Phase 4 (Allied Silencer Lance, 3 Beacons, Harmonic Shackles, Grand Strike).
//
// Strictly gated by FRONTCHECK_MODE in { domainduo_host, domainduo_p1, domainduo_p2 } on top of
// FrontGuard's obj/frontcheck-* workspace ticket gate. Leaves ordinary FrontCheck suites untouched.
// Uses ONLY public Warhammer40kMod APIs (no private/internal reflection, no test hooks in shipping mod,
// no tile edits, no user saves).
//
// Protocol summary:
//   1. Host boots fresh 5-site WrathField and samples loaded world data in PreUpdatePlayers (not OnWorldLoad):
//      verifies 5 sites / 34 posts, clean initial state (!Busy, !Won(4), !Won(11), Velvet Idle).
//   2. P1 (Vanguard) joins alone, verifies 5 sites / 34 posts / clean state / culture, tests locked gate
//      rejection (Conquest.Send(17, 0, 0) before Gate Bit 4 stays Idle), and signals Host via selectedItem.
//   3. Host supplies ONLY prerequisite Gate Bit 4 via public Conquest.Win(4, spawn) (disclosed aid;
//      Win Bit 11 is NEVER granted artificially).
//   4. P1 verifies unlocked status and starts Velvet via Conquest.Send(17, 0, 0) on natural open surface
//      near spawn (no tile edits). Intro runs 600t, Cantor spawns at 440t, Phase 1 begins at 600t.
//   5. Once Host confirms Phase 1 active with exactly 1 VelvetCantorNpc, Host writes late_join_ready.flag
//      while P1 holds Phase 1 (holding fire) waiting for late-joining P2 (VanguardB).
//   6. P2 connects mid-fight (accounting for 20-45s tML startup), verifies synced 5 sites / 34 posts,
//      synced Phase 1 snapshot (Serial, ArenaCenter, BossIndex, 1 boss, Busy, Status), verifies duplicate
//      start (Action 0) is rejected with NO duplicate boss, verifies non-host withdraw (Action 2) is
//      rejected by server while inside the arena, and signals P1 to begin 4-phase co-op combat.
//   7. Both clients fight through all 4 phases with controlled movement/equipment and legal Player.ApplyDamageToNPC
//      strikes (disclosed aids):
//      - Phase 1 (100%->72%): both clients strike boss; boss HP drop & transition sync across all 3 peers.
//      - Phase 2 (72%->46%): both shelter in Acoustic Alcoves (IsProtectedByAlcove), hold boss >54% until
//        VelvetResonatorNpc spawns (~220t); P2 executes Action 1 Null-Focus + shatters Resonator ->
//        StaggerTicks & AcousticSightTicks sync across Host, P1, P2; then push to Phase 3.
//      - Phase 3 (46%->22%): P1 executes Action 1 Null-Focus; both push boss through Rose Window to Phase 4.
//      - Phase 4 (22%->0%): Allied Silencer Lance arrives; real CountdownTicks ticks down; both hold all 3
//        Silencer Beacons, smash Harmonic Shackles, and use Action 1 -> SealsBroken 0->1->2->3 ->
//        GrandStrikeFired & AegisActive==false sync across all 3 peers -> defeat Cantor cleanly.
//   8. Real victory enters VelvetPhase.Won (240t), sets Conquest.Won(11), grants VelvetSilencerDiapason
//      to both clean clients, then restores to Idle (!Busy, 0 leftover Velvet NPCs/projectiles).
//      (If combat safety timeout ever triggers, P1 executes real voluntary withdraw Action 2 and verifies
//      clean Idle teardown with zero unearned reward.)
public sealed class DomainDuoLab : ModSystem
{
    internal const string ModeHost = "domainduo_host";
    internal const string ModeP1 = "domainduo_p1";
    internal const string ModeP2 = "domainduo_p2";
    internal const string LateJoinFlagFile = "late_join_ready.flag";

    private const string P1Name = "Vanguard";
    private const string P2Name = "VanguardB";

    // Velvet (Channel 17) public contract constants (mirrors VelvetConst without accessing internal type)
    private const int VelvetChannel = 17;
    private const int VelvetGateBit = 4;
    private const int VelvetWinBit = 11;
    private const int VelvetTotalSeals = 3;
    private const int VelvetActionStart = 0;
    private const int VelvetActionFocus = 1;
    private const int VelvetActionWithdraw = 2;

    // Handshake slots via synced Player.selectedItem (avoids default slot 0 and empty-hand slot 2)
    private const int SlotEmptyHand = 2;
    private const int SlotP1GateChecked = 3;
    private const int SlotP2ReadyCombat = 4;
    private const int SlotP2VerifiedClean = 5;

    // Robust time bounds (60Hz ticks), accounting for 20-45s P2 tML startup & scene pacing
    private const int SyncTimeout = 480;              // 8s for state/entity sync
    private const int StartFightTimeout = 900;        // 15s for open-surface start retries
    private const int IntroWaitTimeout = 1080;        // 18s (Intro is 600t)
    private const int LateJoinWaitTimeout = 5400;     // 90s waiting for P2 process launch & join
    private const int CombatTimeout = 7800;           // 130s active 4-phase fight safety bound
    private const int WonCleanupTimeout = 900;        // 15s (Won outro is 240t)
    private const int P1TotalTimeout = 16200;         // 270s hard client bound
    private const int P2TotalTimeout = 12600;         // 210s hard client bound
    private const int HostTotalTimeout = 19200;       // 320s hard server bound

    internal static DomainDuoLab Current;
    private static FrontGuard Guard => FrontGuard.Instance;
    private static Player Me => Main.LocalPlayer;

    internal static bool IsHost => Guard?.Mode == ModeHost;
    internal static bool IsP1 => Guard?.Mode == ModeP1;
    internal static bool IsP2 => Guard?.Mode == ModeP2;
    internal static bool IsDomainDuo => IsHost || IsP1 || IsP2;

    internal bool Active => IsDomainDuo && Guard != null && !Guard.Done && !_exiting;

    // Common runtime state
    private bool _worldReady, _equipped, _exiting;
    private int _tick, _stageTick;
    private string _stage = "init";
    private Vector2 _spawnPos;
    private int _broodFangType, _relicType;
    private int _bossNpcType, _resonatorNpcType, _shackleNpcType;

    // Bastion snapshot (fresh 5-site WrathField check)
    private int _siteCount, _postCount;
    private bool _allBastionsValid;

    // Shared domain encounter telemetry (observed independently by Host, P1, and P2)
    private ushort _encounterSerial;
    private Vector2 _arenaCenter;
    private int _bossIndex = -1;
    private int _maxBossCount;
    private int _bossMaxHpSeen;
    private int _bossMinHpSeen = int.MaxValue;
    private readonly List<string> _phasesSeen = new();
    private readonly HashSet<string> _phasesSeenSet = new(StringComparer.Ordinal);
    private readonly List<string> _statusSamples = new();
    private readonly HashSet<string> _statusSamplesSet = new(StringComparer.Ordinal);

    private bool _sawIntro, _sawP1, _sawToP2, _sawP2, _sawToP3, _sawP3, _sawToP4, _sawP4, _sawWon, _sawLost;
    private bool _sawCleanIdleAfter;
    private bool _sawResonator, _sawStagger, _sawAcousticSight;
    private bool _sawLanceArrived, _sawBeaconActive, _sawShackle, _sawGrandStrike;
    private int _maxSealsBroken;
    private int _countdownMaxSeen, _countdownMinSeen = int.MaxValue;
    private bool _wonBeforeVictory;
    private bool _endedByVictory;
    private int _leftoversAfter = -1;

    // Host telemetry
    private bool _hostInitialBastionsOk, _hostInitialCleanOk;
    private bool _hostSawP1Alone, _hostP1Joined, _hostGateUnlocked;
    private int _hostP1JoinedTick = -1;
    private bool _hostLateJoinFlagWritten, _hostLateJoinTooEarly;
    private int _hostLateJoinFlagTick = -1;
    private bool _hostSawP2Joined, _hostLateJoinOrderValid, _hostP2JoinedMidFight;
    private string _hostLateJoinPhase = "";
    private bool _hostP2InCombat, _hostP1RelicSeen, _hostP2RelicSeen;
    private int _hostDisconnectGrace, _hostSoloDisconnectGrace;

    // P1 telemetry
    private bool _p1InitialStateOk, _p1GateRejected, _p1StartSent, _p1SawP2MidFight;
    private int _p1StartAttempt, _p1SawP2Tick = -1;
    private bool _p1AlcoveProtected, _p1FocusUsed;
    private int _p1BossStrikesSent, _p1ShackleStrikesSent;
    private int _p1CombatTicks, _p1GrandStrikeSeenTick = -1;
    private int _p1StrikeCd, _p1FocusCd, _p1MoveCd;
    private bool _p1RelicBeforeVictory, _p1RelicAfterVictory;
    private int _p1CleanWaitTicks;

    // P2 telemetry
    private bool _p2LateJoinBastionsOk, _p2LateJoinMidFightOk;
    private string _p2LateJoinPhase = "";
    private bool _p2DupStartAttempted, _p2DupStartBlocked;
    private bool _p2WithdrawAttempted, _p2WithdrawBlocked;
    private bool _p2AlcoveProtected, _p2ResonatorFocusSent, _p2ResonatorHitSent, _p2ResonatorCountered, _p2FocusUsed;
    private int _p2BossStrikesSent, _p2ShackleStrikesSent;
    private int _p2CombatTicks, _p2GrandStrikeSeenTick = -1;
    private int _p2StrikeCd, _p2FocusCd, _p2MoveCd;
    private bool _p2RelicBeforeVictory, _p2RelicAfterVictory;
    private int _p2CleanWaitTicks, _p2VerifiedCleanTick = -1;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    private void ResetRunState()
    {
        _worldReady = _equipped = _exiting = false;
        _tick = _stageTick = 0;
        _stage = "init";
        _spawnPos = Vector2.Zero;

        _siteCount = _postCount = 0;
        _allBastionsValid = false;

        _encounterSerial = 0;
        _arenaCenter = Vector2.Zero;
        _bossIndex = -1;
        _maxBossCount = 0;
        _bossMaxHpSeen = 0;
        _bossMinHpSeen = int.MaxValue;
        _phasesSeen.Clear();
        _phasesSeenSet.Clear();
        _statusSamples.Clear();
        _statusSamplesSet.Clear();

        _sawIntro = _sawP1 = _sawToP2 = _sawP2 = _sawToP3 = _sawP3 = _sawToP4 = _sawP4 = _sawWon = _sawLost = false;
        _sawCleanIdleAfter = false;
        _sawResonator = _sawStagger = _sawAcousticSight = false;
        _sawLanceArrived = _sawBeaconActive = _sawShackle = _sawGrandStrike = false;
        _maxSealsBroken = 0;
        _countdownMaxSeen = 0;
        _countdownMinSeen = int.MaxValue;
        _wonBeforeVictory = false;
        _endedByVictory = false;
        _leftoversAfter = -1;

        _hostInitialBastionsOk = _hostInitialCleanOk = false;
        _hostSawP1Alone = _hostP1Joined = _hostGateUnlocked = false;
        _hostP1JoinedTick = -1;
        _hostLateJoinFlagWritten = _hostLateJoinTooEarly = false;
        _hostLateJoinFlagTick = -1;
        _hostSawP2Joined = _hostLateJoinOrderValid = _hostP2JoinedMidFight = false;
        _hostLateJoinPhase = "";
        _hostP2InCombat = _hostP1RelicSeen = _hostP2RelicSeen = false;
        _hostDisconnectGrace = _hostSoloDisconnectGrace = 0;

        _p1InitialStateOk = _p1GateRejected = _p1StartSent = _p1SawP2MidFight = false;
        _p1StartAttempt = 0;
        _p1SawP2Tick = -1;
        _p1AlcoveProtected = _p1FocusUsed = false;
        _p1BossStrikesSent = _p1ShackleStrikesSent = 0;
        _p1CombatTicks = 0;
        _p1GrandStrikeSeenTick = -1;
        _p1StrikeCd = _p1FocusCd = _p1MoveCd = 0;
        _p1RelicBeforeVictory = _p1RelicAfterVictory = false;
        _p1CleanWaitTicks = 0;

        _p2LateJoinBastionsOk = _p2LateJoinMidFightOk = false;
        _p2LateJoinPhase = "";
        _p2DupStartAttempted = _p2DupStartBlocked = false;
        _p2WithdrawAttempted = _p2WithdrawBlocked = false;
        _p2AlcoveProtected = _p2ResonatorFocusSent = _p2ResonatorHitSent = _p2ResonatorCountered = _p2FocusUsed = false;
        _p2BossStrikesSent = _p2ShackleStrikesSent = 0;
        _p2CombatTicks = 0;
        _p2GrandStrikeSeenTick = -1;
        _p2StrikeCd = _p2FocusCd = _p2MoveCd = 0;
        _p2RelicBeforeVictory = _p2RelicAfterVictory = false;
        _p2CleanWaitTicks = 0;
        _p2VerifiedCleanTick = -1;
    }

    public override void OnWorldLoad()
    {
        if (!IsDomainDuo) return;
        ResetRunState();
        Main.autoSave = false;
        _worldReady = true;

        PublicLookup.TryItemType("BroodFang", out _broodFangType);
        PublicLookup.TryItemType("VelvetSilencerDiapason", out _relicType);
        _bossNpcType = ModContent.NPCType<VelvetCantorNpc>();
        _resonatorNpcType = ModContent.NPCType<VelvetResonatorNpc>();
        _shackleNpcType = ModContent.NPCType<VelvetShackleNpc>();

        Guard.RegisterTestAid("Disclosed QA aid: clients are kept invulnerable (immune/full HP/mana, PreKill guard) and equipped with standard Astartes/Terminator armor + Lightning Boots on disposable characters.");
        Guard.RegisterTestAid("Disclosed QA aid: after P1 verifies locked Gate Bit 4 rejection, Host supplies ONLY prerequisite Gate Bit 4 via public Conquest.Win(4, spawn) on the disposable world copy; Win Bit 11 and VelvetSilencerDiapason are earned strictly by actual 4-phase combat.");
        Guard.RegisterTestAid("Disclosed QA aid: clients use controlled non-solid ground movement (synced via PlayerControls) to occupy Alcoves/Beacons and legal Player.ApplyDamageToNPC strikes against VelvetCantorNpc, VelvetResonatorNpc, and VelvetShackleNpc; zero tiles are modified and no private/internal mod state is accessed.");

        if (IsHost && Main.netMode == NetmodeID.Server)
        {
            // ModSystem.LoadWorldData runs after OnWorldLoad; sample loaded world data on first PreUpdatePlayers tick.
            SetStage("host_load_data");
        }
        else if (IsP1)
        {
            SetStage("p1_equip");
        }
        else if (IsP2)
        {
            SetStage("p2_equip");
        }
    }

    public override void OnWorldUnload()
    {
        if (IsHost && Guard != null && !Guard.Done)
            FinalizeHost(passed: false, "Server world unloaded before clean completion");
    }

    internal void OnServerPlayerDisconnect(int disconnectingWho)
    {
        if (!IsHost || Guard == null || Guard.Done || !_hostSawP2Joined) return;
        int remaining = Main.player.Count(p => p.active && p.whoAmI != disconnectingWho);
        Guard.Log("domainduo_host_player_disconnect", new { disconnectingWho, remaining, stage = _stage });
        if (remaining == 0)
            FinalizeHost(passed: true, "All clients disconnected cleanly");
    }

    private void SetStage(string next)
    {
        if (_stage != next)
        {
            Guard?.Log("domainduo_stage", new { from = _stage, to = next, tick = _tick, prevStageTicks = _stageTick });
            _stage = next;
            _stageTick = 0;
            WriteHeartbeat();
        }
    }

    private void WriteHeartbeat()
    {
        if (Guard == null) return;
        VelvetSystem sys = VelvetSystem.Instance;
        NPC boss = sys?.Boss;
        Guard.WriteHeartbeat(_stage, _tick, new
        {
            stageTick = _stageTick,
            sites = BastionMap.PlacedSiteCount,
            posts = BastionMap.PlacedPostCount,
            busy = Conquest.Busy,
            wonGate4 = Conquest.Won(VelvetGateBit),
            wonWin11 = Conquest.Won(VelvetWinBit),
            velvet = sys == null ? null : new
            {
                active = sys.Active,
                phase = sys.Phase.ToString(),
                serial = sys.Serial,
                phaseTick = sys.PhaseTick,
                bossIdx = sys.BossIndex,
                bossCount = CountNpcsOfType(_bossNpcType),
                bossLife = boss?.life ?? -1,
                bossLifeMax = boss?.lifeMax ?? -1,
                resonatorIdx = sys.ResonatorNpcIndex,
                stagger = sys.StaggerTicks,
                sight = sys.AcousticSightTicks,
                seals = (int)sys.SealsBroken,
                beacon = sys.BeaconActive,
                beaconCharge = MathF.Round(sys.BeaconCharge, 1),
                grandStrike = sys.GrandStrikeFired,
                countdown = sys.CountdownTicks,
                center = Arr(sys.ArenaCenter)
            },
            players = Main.player.Where(p => p.active).Select(p => new
            {
                p.whoAmI,
                p.name,
                x = MathF.Round(p.Bottom.X, 1),
                y = MathF.Round(p.Bottom.Y, 1),
                selectedItem = p.selectedItem,
                clean = Conquest.Clean(p)
            }).ToArray()
        });
    }

    private void CaptureBastionSnapshot(out string detail)
    {
        _siteCount = BastionMap.PlacedSiteCount;
        _postCount = BastionMap.PlacedPostCount;

        int validSites = 0;
        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 v = Conquest.Site(s);
            if (BastionMap.HasSite(s) && v != Vector2.Zero && float.IsFinite(v.X) && float.IsFinite(v.Y))
                validSites++;
        }

        int validPosts = 0;
        for (int f = 0; f < Conquest.Factions; f++)
        {
            Vector2 v = Conquest.Post(f);
            if (BastionMap.HasPost(f) && v != Vector2.Zero && float.IsFinite(v.X) && float.IsFinite(v.Y))
                validPosts++;
        }

        _allBastionsValid =
            _siteCount == Conquest.Sites &&
            _postCount == Conquest.Factions &&
            validSites == Conquest.Sites &&
            validPosts == Conquest.Factions;

        detail = $"sites={_siteCount}/{Conquest.Sites}(valid={validSites}), posts={_postCount}/{Conquest.Factions}(valid={validPosts})";
    }

    private void RecordPhase(VelvetPhase phase)
    {
        string name = phase.ToString();
        if (_phasesSeenSet.Add(name))
        {
            _phasesSeen.Add(name);
            Guard?.Log("domainduo_phase_seen", new
            {
                phase = name,
                tick = _tick,
                serial = VelvetSystem.Instance?.Serial ?? 0,
                bossLife = VelvetSystem.Instance?.Boss?.life ?? -1,
                seals = (int)(VelvetSystem.Instance?.SealsBroken ?? 0)
            });
        }
    }

    private void SampleStatus(Player contextPlayer)
    {
        if (contextPlayer == null || !contextPlayer.active) return;
        string st = Conquest.Status(VelvetChannel, contextPlayer, 0);
        if (!string.IsNullOrWhiteSpace(st) && _statusSamplesSet.Add(st) && _statusSamples.Count < 16)
            _statusSamples.Add(st);
    }

    private void SampleEncounterTelemetry(Player statusPlayer)
    {
        VelvetSystem sys = VelvetSystem.Instance;
        if (sys == null) return;

        int bossCount = CountNpcsOfType(_bossNpcType);
        if (bossCount > _maxBossCount)
            _maxBossCount = bossCount;

        if (statusPlayer != null && (_tick % 15 == 0 || sys.PhaseTick <= 2))
            SampleStatus(statusPlayer);

        if (!sys.Active)
        {
            if (_encounterSerial > 0 && (_sawWon || _sawLost) && sys.Phase == VelvetPhase.Idle)
            {
                RecordPhase(VelvetPhase.Idle);
                if (!Conquest.Busy)
                    _sawCleanIdleAfter = true;
            }
            return;
        }

        if (_encounterSerial == 0 && sys.Serial > 0)
            _encounterSerial = sys.Serial;
        if (_arenaCenter == Vector2.Zero && sys.ArenaCenter != Vector2.Zero)
            _arenaCenter = sys.ArenaCenter;
        if (_bossIndex < 0 && sys.BossIndex >= 0)
            _bossIndex = sys.BossIndex;

        RecordPhase(sys.Phase);

        switch (sys.Phase)
        {
            case VelvetPhase.Intro: _sawIntro = true; break;
            case VelvetPhase.Phase1: _sawP1 = true; break;
            case VelvetPhase.ToPhase2: _sawToP2 = true; break;
            case VelvetPhase.Phase2: _sawP2 = true; break;
            case VelvetPhase.ToPhase3: _sawToP3 = true; break;
            case VelvetPhase.Phase3: _sawP3 = true; break;
            case VelvetPhase.ToPhase4: _sawToP4 = true; break;
            case VelvetPhase.Phase4: _sawP4 = true; break;
            case VelvetPhase.Won:
                _sawWon = true;
                _endedByVictory = true;
                break;
            case VelvetPhase.Lost:
                _sawLost = true;
                break;
        }

        // Verify Win Bit 11 is never awarded before VelvetPhase.Won
        if (sys.Phase is not VelvetPhase.Won and not VelvetPhase.Idle && Conquest.Won(VelvetWinBit))
            _wonBeforeVictory = true;

        NPC boss = sys.Boss ?? FindNpcByType(_bossNpcType);
        if (boss != null && boss.active)
        {
            if (_bossIndex < 0) _bossIndex = boss.whoAmI;
            if (boss.lifeMax > _bossMaxHpSeen) _bossMaxHpSeen = boss.lifeMax;
            if (boss.life > 0 && boss.life < _bossMinHpSeen) _bossMinHpSeen = boss.life;
        }

        if (sys.ResonatorNpcIndex >= 0 || FindNpcByType(_resonatorNpcType) != null)
            _sawResonator = true;
        if (sys.StaggerTicks > 0)
            _sawStagger = true;
        if (sys.AcousticSightTicks > 0)
            _sawAcousticSight = true;
        if (sys.LanceArrived)
            _sawLanceArrived = true;
        if (sys.BeaconActive)
            _sawBeaconActive = true;
        if (sys.ShackleNpcIndex >= 0 || FindNpcByType(_shackleNpcType) != null)
            _sawShackle = true;
        if (sys.SealsBroken > _maxSealsBroken)
            _maxSealsBroken = sys.SealsBroken;
        if (sys.GrandStrikeFired)
            _sawGrandStrike = true;

        if (sys.Phase == VelvetPhase.Phase4 && sys.SealsBroken < VelvetTotalSeals && sys.CountdownTicks > 0)
        {
            if (sys.CountdownTicks > _countdownMaxSeen) _countdownMaxSeen = sys.CountdownTicks;
            if (sys.CountdownTicks < _countdownMinSeen) _countdownMinSeen = sys.CountdownTicks;
        }
    }

    private int CountNpcsOfType(int npcType)
    {
        if (npcType <= 0) return 0;
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == npcType) count++;
        return count;
    }

    private NPC FindNpcByIndexOrType(int index, int npcType)
    {
        if ((uint)index < Main.maxNPCs)
        {
            NPC n = Main.npc[index];
            if (n.active && n.type == npcType)
                return n;
        }
        return FindNpcByType(npcType);
    }

    private NPC FindNpcByType(int npcType)
    {
        if (npcType <= 0) return null;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == npcType) return n;
        return null;
    }

    private static int CountVelvetLeftovers()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC != null
                && n.ModNPC.GetType().Namespace == "Warhammer40kMod.Common.Ascension"
                && n.ModNPC.GetType().Name.StartsWith("Velvet", StringComparison.Ordinal))
            {
                count++;
            }
        }
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile != null
                && p.hostile
                && p.ModProjectile.GetType().Namespace == "Warhammer40kMod.Common.Ascension"
                && p.ModProjectile.GetType().Name.StartsWith("Velvet", StringComparison.Ordinal))
            {
                count++;
            }
        }
        return count;
    }

    private bool PlayerHasRelic(Player player)
    {
        if (player == null || !player.active || _relicType <= ItemID.None) return false;
        if (FrontHelpers.CountInventoryItem(player, _relicType) > 0) return true;
        if (FrontHelpers.CountGroundItemStacks(_relicType, player.Center, out float dist) > 0 && dist <= 360f)
            return true;
        return false;
    }

    private static string Fmt(Vector2 v) => $"({v.X:0.0},{v.Y:0.0})";
    private static float[] Arr(Vector2 v) => new[] { MathF.Round(v.X, 1), MathF.Round(v.Y, 1) };

    public override void PreUpdatePlayers()
    {
        if (!Active || !_worldReady) return;
        if (!IsHost && Main.gameMenu) return;

        try
        {
            _tick++;
            _stageTick++;
            if (_tick % 60 == 0)
                WriteHeartbeat();

            if (IsHost)
                TickHost();
            else if (IsP1)
                TickP1();
            else if (IsP2)
                TickP2();
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("domainduo_exception", false, $"stage={_stage}, tick={_tick}: {ex}");
            WriteHeartbeat();
            if (IsHost)
                FinalizeHost(passed: false, "Unhandled host exception: " + ex.Message);
            else
                FinishClient(passed: false, "Unhandled client exception: " + ex.Message);
        }
    }

    // ==================== HOST (DEDICATED SERVER) ====================

    private void TickHost()
    {
        if (_stage == "host_load_data")
        {
            FrontHelpers.SetDaytime();
            _spawnPos = new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16);
            CaptureBastionSnapshot(out string bastionDetail);
            _hostInitialBastionsOk = _allBastionsValid;

            VelvetSystem initialSys = VelvetSystem.Instance;
            _hostInitialCleanOk =
                !Conquest.Busy &&
                !Conquest.Won(VelvetGateBit) &&
                !Conquest.Won(VelvetWinBit) &&
                initialSys is { Active: false, Phase: VelvetPhase.Idle } &&
                CountVelvetLeftovers() == 0;

            Guard.RecordCheck("domainduo_host_initial_bastions", _hostInitialBastionsOk, bastionDetail);
            Guard.RecordCheck("domainduo_host_initial_clean", _hostInitialCleanOk,
                $"busy={Conquest.Busy}, wonGate4={Conquest.Won(VelvetGateBit)}, wonWin11={Conquest.Won(VelvetWinBit)}, velvetPhase={initialSys?.Phase}");

            SetStage("host_wait_p1");
            WriteHeartbeat();
        }

        if (_tick % 300 == 0)
            FrontHelpers.SetDaytime();

        Player[] activePlayers = Main.player.Where(p => p.active).ToArray();
        Player p1 = activePlayers.FirstOrDefault(p => p.name == P1Name);
        Player p2 = activePlayers.FirstOrDefault(p => p.name == P2Name);

        SampleEncounterTelemetry(p1 ?? p2);

        if (p1 != null && !_hostP1Joined && p1.Bottom != Vector2.Zero)
        {
            _hostP1Joined = true;
            _hostP1JoinedTick = _tick;
            Guard.Log("domainduo_host_p1_joined", new { whoAmI = p1.whoAmI, pos = Arr(p1.Bottom), p2Present = p2 != null });
            if (_stage == "host_wait_p1")
                SetStage("host_wait_gate_check");
        }

        if (p1 != null && p2 == null)
            _hostSawP1Alone = true;

        if (p2 != null && !_hostLateJoinFlagWritten)
            _hostLateJoinTooEarly = true;

        // Once P1 verified locked-gate rejection (or 3s fallback after P1 join), unlock ONLY prerequisite Gate Bit 4
        if (_hostP1Joined && !_hostGateUnlocked && p1 != null)
        {
            bool p1Signaled = p1.selectedItem == SlotP1GateChecked;
            bool fallback = _hostP1JoinedTick >= 0 && (_tick - _hostP1JoinedTick) >= 240;
            if (p1Signaled || fallback)
            {
                _hostGateUnlocked = true;
                Conquest.Win(VelvetGateBit, _spawnPos);
                Guard.Log("domainduo_host_gate_unlocked", new
                {
                    gateBit = VelvetGateBit,
                    wonGate = Conquest.Won(VelvetGateBit),
                    p1Signaled,
                    fallback
                });
                SetStage("host_wait_phase1_for_late_join");
            }
        }

        // Write late_join_ready.flag as soon as Velvet reaches Phase 1 with 1 live VelvetCantorNpc
        VelvetSystem sys = VelvetSystem.Instance;
        if (!_hostLateJoinFlagWritten &&
            _hostGateUnlocked &&
            sys is { Active: true, Phase: VelvetPhase.Phase1 } &&
            sys.Serial > 0 &&
            sys.Boss != null &&
            CountNpcsOfType(_bossNpcType) == 1)
        {
            _hostLateJoinFlagWritten = true;
            _hostLateJoinFlagTick = _tick;
            string flagPath = Path.Combine(Guard.RunDir, LateJoinFlagFile);
            var payload = new
            {
                ts = DateTime.UtcNow.ToString("O"),
                tick = _tick,
                domain = "Velvet",
                channel = VelvetChannel,
                serial = sys.Serial,
                phase = sys.Phase.ToString(),
                arenaCenter = Arr(sys.ArenaCenter),
                bossIndex = sys.BossIndex,
                p1 = P1Name
            };
            File.WriteAllText(flagPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Guard.Log("domainduo_host_late_join_flag_written", payload);
            SetStage("host_wait_p2_late_join");
        }

        // Observe P2 genuine late join mid-fight
        if (p2 != null && !_hostSawP2Joined && p2.Bottom != Vector2.Zero)
        {
            _hostSawP2Joined = true;
            _hostLateJoinOrderValid = _hostSawP1Alone && _hostLateJoinFlagWritten && !_hostLateJoinTooEarly;
            _hostLateJoinPhase = sys?.Phase.ToString() ?? "Unknown";
            _hostP2JoinedMidFight = sys is { Active: true, InCombat: true } && sys.Boss != null && CountNpcsOfType(_bossNpcType) == 1;
            Guard.Log("domainduo_host_p2_late_joined", new
            {
                whoAmI = p2.whoAmI,
                pos = Arr(p2.Bottom),
                lateJoinOrderValid = _hostLateJoinOrderValid,
                midFight = _hostP2JoinedMidFight,
                phase = _hostLateJoinPhase,
                serial = sys?.Serial ?? 0,
                bossCount = CountNpcsOfType(_bossNpcType)
            });
            SetStage("host_combat_active");
        }

        if (_hostSawP2Joined && p2 != null && sys is { Active: true, InCombat: true } && sys.IsPlayerNearby(p2))
            _hostP2InCombat = true;

        if (_sawWon)
        {
            if (p1 != null && PlayerHasRelic(p1)) _hostP1RelicSeen = true;
            if (p2 != null && PlayerHasRelic(p2)) _hostP2RelicSeen = true;
        }

        if (_sawCleanIdleAfter && _stage == "host_combat_active")
        {
            _leftoversAfter = CountVelvetLeftovers();
            Guard.Log("domainduo_host_post_battle_clean", new
            {
                wonWin11 = Conquest.Won(VelvetWinBit),
                busy = Conquest.Busy,
                leftovers = _leftoversAfter,
                endedByVictory = _endedByVictory
            });
            SetStage("host_wait_disconnect");
        }

        // Finalize once both clients disconnect cleanly
        if (_hostSawP2Joined)
        {
            if (activePlayers.Length == 0)
            {
                if (++_hostDisconnectGrace >= 45)
                {
                    FinalizeHost(passed: true, "All clients disconnected cleanly");
                    return;
                }
            }
            else
            {
                _hostDisconnectGrace = 0;
            }
        }
        else if (_hostP1Joined && activePlayers.Length == 0)
        {
            if (++_hostSoloDisconnectGrace >= 60)
            {
                Guard.RecordCheck("domainduo_host_p1_early_disconnect", false,
                    $"P1 disconnected at stage={_stage}, tick={_tick} before P2 late-join completed");
                FinalizeHost(passed: false, "P1 disconnected before P2 late-join completed");
                return;
            }
        }
        else
        {
            _hostSoloDisconnectGrace = 0;
        }

        if (_hostLateJoinFlagWritten && !_hostSawP2Joined && (_tick - _hostLateJoinFlagTick) > LateJoinWaitTimeout)
        {
            Guard.RecordCheck("domainduo_host_late_join_timeout", false,
                $"Timed out waiting {LateJoinWaitTimeout} ticks for late-joining P2 ({P2Name}) after writing {LateJoinFlagFile}");
            FinalizeHost(passed: false, "Timed out waiting for late-joining P2");
            return;
        }

        if (_tick > HostTotalTimeout)
        {
            Guard.RecordCheck("domainduo_host_timeout", false,
                $"Host safety timeout reached at tick={_tick}, stage={_stage}, phase={sys?.Phase}, p1={p1 != null}, p2={p2 != null}");
            FinalizeHost(passed: false, $"Host safety timeout at stage={_stage}");
        }
    }

    private void FinalizeHost(bool passed, string reason)
    {
        if (Guard == null || Guard.Done) return;

        int leftoversNow = CountVelvetLeftovers();
        if (_leftoversAfter < 0) _leftoversAfter = leftoversNow;
        bool wonAfter = Conquest.Won(VelvetWinBit);
        bool busyAfter = Conquest.Busy;
        bool damagedBoss = _bossMaxHpSeen > 0 && _bossMinHpSeen < _bossMaxHpSeen;
        bool countdownTicked = _countdownMaxSeen > 0 && _countdownMinSeen < _countdownMaxSeen;

        Guard.RecordCheck("domainduo_host_late_join_mid_fight",
            _hostSawP2Joined && _hostLateJoinOrderValid && _hostP2JoinedMidFight && _hostP2InCombat,
            $"p1Alone={_hostSawP1Alone}, flagWritten={_hostLateJoinFlagWritten}, tooEarly={_hostLateJoinTooEarly}, p2Joined={_hostSawP2Joined}, midFight={_hostP2JoinedMidFight}, phase={_hostLateJoinPhase}, inCombat={_hostP2InCombat}");

        Guard.RecordCheck("domainduo_host_no_duplicate_boss_and_damage",
            _encounterSerial > 0 && _arenaCenter != Vector2.Zero && _bossIndex >= 0 && _maxBossCount == 1 && damagedBoss,
            $"serial={_encounterSerial}, center={Fmt(_arenaCenter)}, bossIdx={_bossIndex}, maxBossCount={_maxBossCount}, hpRange={_bossMinHpSeen}/{_bossMaxHpSeen}");

        Guard.RecordCheck("domainduo_host_all_4_phases_and_counters",
            _sawIntro && _sawP1 && _sawP2 && _sawP3 && _sawP4 && _sawResonator && _sawStagger && _sawAcousticSight &&
            _sawLanceArrived && _sawBeaconActive && _maxSealsBroken == VelvetTotalSeals && _sawGrandStrike && countdownTicked,
            $"phases=[{string.Join(",", _phasesSeen)}], res={_sawResonator}, stag={_sawStagger}, sight={_sawAcousticSight}, lance={_sawLanceArrived}, beacon={_sawBeaconActive}, seals={_maxSealsBroken}/{VelvetTotalSeals}, grand={_sawGrandStrike}, cd={_countdownMaxSeen}->{_countdownMinSeen}");

        Guard.RecordCheck("domainduo_host_victory_and_clean_state",
            _endedByVictory && _sawWon && _sawCleanIdleAfter && !_wonBeforeVictory && wonAfter && !busyAfter && leftoversNow == 0 && _statusSamples.Count >= 3,
            $"endedVictory={_endedByVictory}, wonBefore={_wonBeforeVictory}, wonAfter={wonAfter}, idleAfter={_sawCleanIdleAfter}, busy={busyAfter}, leftovers={leftoversNow}, statuses={_statusSamples.Count}");

        Guard.WriteResult(passed, reason, new
        {
            domain = "Velvet",
            channel = VelvetChannel,
            gateBit = VelvetGateBit,
            winBit = VelvetWinBit,
            ticks = _tick,
            stage = _stage,
            siteCount = _siteCount,
            postCount = _postCount,
            encounterSerial = (int)_encounterSerial,
            arenaCenter = Arr(_arenaCenter),
            bossIndex = _bossIndex,
            maxBossCount = _maxBossCount,
            bossMaxHp = _bossMaxHpSeen,
            bossMinHp = _bossMinHpSeen == int.MaxValue ? -1 : _bossMinHpSeen,
            phasesSeen = _phasesSeen.ToArray(),
            sawIntro = _sawIntro,
            sawPhase1 = _sawP1,
            sawPhase2 = _sawP2,
            sawPhase3 = _sawP3,
            sawPhase4 = _sawP4,
            sawTransitions = _sawToP2 && _sawToP3 && _sawToP4,
            sawWon = _sawWon,
            sawCleanIdleAfter = _sawCleanIdleAfter,
            sawResonator = _sawResonator,
            sawStagger = _sawStagger,
            sawAcousticSight = _sawAcousticSight,
            sawLanceArrived = _sawLanceArrived,
            sawBeaconActive = _sawBeaconActive,
            sawShackle = _sawShackle,
            maxSealsBroken = _maxSealsBroken,
            sawGrandStrike = _sawGrandStrike,
            countdownTicked,
            statusCount = _statusSamples.Count,
            statusSamples = _statusSamples.ToArray(),
            p1JoinedAlone = _hostSawP1Alone,
            lateJoinOrderValid = _hostLateJoinOrderValid,
            lateJoinPhase = _hostLateJoinPhase,
            p2LateJoinedMidFight = _hostP2JoinedMidFight,
            p2PresentInCombat = _hostP2InCombat,
            endedByVictory = _endedByVictory,
            wonBeforeVictory = _wonBeforeVictory,
            wonAfter,
            busyAfter,
            leftoversAfter = leftoversNow,
            p1HasRelicServer = _hostP1RelicSeen,
            p2HasRelicServer = _hostP2RelicSeen
        });
    }

    // ==================== CLIENT COMMON HELPERS ====================

    private void MaintainClientVitals()
    {
        Main.hasFocus = true;
        Me.immune = true;
        Me.immuneTime = 4;
        Me.immuneNoBlink = true;
        Me.statLife = Me.statLifeMax2;
        Me.statMana = Me.statManaMax2;
        Me.noFallDmg = true;
        Me.hostile = false;
        Me.gravDir = 1f;
        if (Me.talkNPC >= 0) Me.SetTalkNPC(-1);
        if (Me.chest != -1) Me.chest = -1;
        if (Me.grappling[0] >= 0) Me.RemoveAllGrapplingHooks();
        if (Me.mount.Active) Me.mount.Dismount(Me);
    }

    private void EquipClient(bool isP1)
    {
        _equipped = true;
        Me.ConsumedLifeCrystals = 15;
        Me.ConsumedManaCrystals = 9;
        Me.statLife = Me.statLifeMax = 400;
        Me.statMana = Me.statManaMax = 200;

        string armorPrefix = isP1 ? "Astartes" : "Terminator";
        if (PublicLookup.TryItemType(armorPrefix + "Helmet", out int h) &&
            PublicLookup.TryItemType(armorPrefix + "Breastplate", out int b) &&
            PublicLookup.TryItemType(armorPrefix + "Greaves", out int g))
        {
            Me.armor[0] = new Item(h);
            Me.armor[1] = new Item(b);
            Me.armor[2] = new Item(g);
        }
        Me.armor[3] = new Item(ItemID.LightningBoots);

        for (int i = 0; i < 58; i++)
            Me.inventory[i].TurnToAir();

        Me.selectedItem = SlotEmptyHand;
        Me.itemAnimation = Me.itemTime = Me.altFunctionUse = 0;
        Me.controlUseItem = Me.controlUseTile = false;
        Me.releaseUseItem = true;

        _spawnPos = Me.Bottom;
        SyncClientEquipmentAndControls();

        bool langOk = FrontHelpers.VerifyLocalizedCulture(Guard.ExpectedLang, _broodFangType, out string langDetail);
        Guard.RecordCheck(isP1 ? "domainduo_p1_language" : "domainduo_p2_language", langOk, langDetail);

        Guard.Log(isP1 ? "domainduo_p1_equipped" : "domainduo_p2_equipped", new
        {
            whoAmI = Me.whoAmI,
            name = Me.name,
            spawn = Arr(_spawnPos),
            clean = Conquest.Clean(Me),
            lang = Language.ActiveCulture.Name
        });
    }

    private void SyncClientEquipmentAndControls()
    {
        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        for (int i = 0; i < 4; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: PlayerItemSlotID.Armor0 + i);
    }

    // Controlled non-solid ground positioning (zero tile edits; synced via PlayerControls).
    private void MoveClientToFeet(Vector2 desiredFeet, ref int moveCd, bool force = false)
    {
        if (!force && moveCd > 0) return;
        float clampedX = Math.Clamp(desiredFeet.X, 480f, Main.maxTilesX * 16f - 480f);
        float clampedY = Math.Clamp(desiredFeet.Y, 480f, Main.maxTilesY * 16f - 480f);
        Vector2 targetFeet = FindSafeGroundFeet(new Vector2(clampedX, clampedY));

        if (!force && Vector2.DistanceSquared(Me.Bottom, targetFeet) <= 22f * 22f)
            return;

        Me.Bottom = targetFeet;
        Me.velocity = Vector2.Zero;
        Me.fallStart = (int)(Me.position.Y / 16f);
        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        moveCd = 14;
    }

    private Vector2 FindSafeGroundFeet(Vector2 hintFeet)
    {
        int tx = Math.Clamp((int)(hintFeet.X / 16f), 25, Main.maxTilesX - 25);
        int baseTy = Math.Clamp((int)(hintFeet.Y / 16f), 25, Main.maxTilesY - 25);

        // Prefer a clear non-solid stand position right on top of a solid/platform floor tile
        for (int r = 0; r <= 24; r++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (r == 0 && sign > 0) continue;
                int ty = baseTy + r * sign;
                if (!WorldGen.InWorld(tx, ty, 15)) continue;

                Tile floorTile = Main.tile[tx, ty];
                bool hasFloor = floorTile.HasUnactuatedTile && (Main.tileSolid[floorTile.TileType] || Main.tileSolidTop[floorTile.TileType]);
                if (!hasFloor) continue;

                Vector2 feet = new(hintFeet.X, ty * 16f);
                Vector2 topLeft = new(feet.X - Me.width * 0.5f, feet.Y - Me.height);
                if (!Collision.SolidCollision(topLeft, Me.width, Me.height) &&
                    !Collision.LavaCollision(topLeft, Me.width, Me.height))
                {
                    return feet;
                }
            }
        }

        // Fallback: first non-colliding air spot above hint
        for (int dy = 0; dy >= -24; dy--)
        {
            int ty = baseTy + dy;
            if (!WorldGen.InWorld(tx, ty, 15)) continue;
            Vector2 feet = new(hintFeet.X, ty * 16f);
            Vector2 topLeft = new(feet.X - Me.width * 0.5f, feet.Y - Me.height);
            if (!Collision.SolidCollision(topLeft, Me.width, Me.height))
                return feet;
        }

        return hintFeet;
    }

    // Legal multiplayer player strike via vanilla Player.ApplyDamageToNPC (triggers ModifyIncomingHit & SendStrikeNPC).
    private static bool LegalStrike(NPC target, int damage)
    {
        if (target == null || !target.active || target.life <= 0 || target.friendly || target.immortal || target.dontTakeDamage)
            return false;
        Me.ApplyDamageToNPC(target, damage, 0f, 1, crit: false, damageType: DamageClass.Generic, damageVariation: false);
        return true;
    }

    private void FailClientStage(string checkId, string reason)
    {
        VelvetSystem sys = VelvetSystem.Instance;
        string diag = $"{reason} | stage={_stage}, stageTick={_stageTick}, tick={_tick}, pos={Fmt(Me.Bottom)}, " +
                      $"sites={BastionMap.PlacedSiteCount}, posts={BastionMap.PlacedPostCount}, " +
                      $"busy={Conquest.Busy}, won4={Conquest.Won(VelvetGateBit)}, won11={Conquest.Won(VelvetWinBit)}, " +
                      $"velvet=({sys?.Phase},serial={sys?.Serial},pTick={sys?.PhaseTick},boss={sys?.BossIndex},seals={sys?.SealsBroken},grand={sys?.GrandStrikeFired})";
        Guard.RecordCheck(checkId, false, diag);
        FinishClient(passed: false, diag);
    }

    // ==================== P1 (INITIAL CLIENT & FIGHT HOST: Vanguard) ====================

    private void TickP1()
    {
        if (!Me.active) return;
        MaintainClientVitals();
        if (_p1StrikeCd > 0) _p1StrikeCd--;
        if (_p1FocusCd > 0) _p1FocusCd--;
        if (_p1MoveCd > 0) _p1MoveCd--;

        SampleEncounterTelemetry(Me);

        VelvetSystem sys = VelvetSystem.Instance;
        if (sys is { Active: true } && sys.Phase != VelvetPhase.Won && PlayerHasRelic(Me))
            _p1RelicBeforeVictory = true;

        if (_tick > P1TotalTimeout)
        {
            FailClientStage("domainduo_p1_total_timeout", $"P1 exceeded total bound ({P1TotalTimeout} ticks)");
            return;
        }

        switch (_stage)
        {
            case "p1_equip":
                if (!_equipped && _tick >= 18)
                {
                    EquipClient(isP1: true);
                    SetStage("p1_initial_verify");
                }
                break;

            case "p1_initial_verify":
                if (_stageTick >= 20 &&
                    BastionMap.PlacedSiteCount == Conquest.Sites &&
                    BastionMap.PlacedPostCount == Conquest.Factions)
                {
                    CaptureBastionSnapshot(out string bastionDetail);
                    SampleStatus(Me);

                    _p1InitialStateOk =
                        _allBastionsValid &&
                        Conquest.Clean(Me) &&
                        !Conquest.Busy &&
                        !Conquest.Won(VelvetGateBit) &&
                        !Conquest.Won(VelvetWinBit) &&
                        sys is { Active: false, Phase: VelvetPhase.Idle } &&
                        CountVelvetLeftovers() == 0;

                    Guard.RecordCheck("domainduo_p1_initial_state", _p1InitialStateOk,
                        $"{bastionDetail}, clean={Conquest.Clean(Me)}, busy={Conquest.Busy}, won4={Conquest.Won(VelvetGateBit)}, won11={Conquest.Won(VelvetWinBit)}, phase={sys?.Phase}");

                    SetStage("p1_test_locked_gate");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("domainduo_p1_initial_timeout", "Timed out waiting for initial 5 sites / 34 posts sync");
                }
                break;

            case "p1_test_locked_gate":
                if (_stageTick == 10)
                    Conquest.Send(VelvetChannel, VelvetActionStart, 0);

                if (_stageTick >= 55)
                {
                    _p1GateRejected = sys is { Active: false, Phase: VelvetPhase.Idle } && !Conquest.Busy;
                    Guard.RecordCheck("domainduo_p1_gate_locked_before_prereq", _p1GateRejected,
                        $"active={sys?.Active}, phase={sys?.Phase}, busy={Conquest.Busy}");

                    // Signal Host that locked-gate test completed so Host unlocks prerequisite Gate Bit 4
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
                    _p1StartAttempt = 0;
                    SetStage("p1_start_fight");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("domainduo_p1_gate_unlock_timeout",
                        $"Timed out waiting for Host prerequisite Gate Bit {VelvetGateBit} sync");
                }
                break;

            case "p1_start_fight":
            {
                if (sys is { Active: true } && sys.Serial > 0)
                {
                    _p1StartSent = true;
                    Guard.Log("domainduo_p1_fight_started", new
                    {
                        serial = sys.Serial,
                        phase = sys.Phase.ToString(),
                        center = Arr(sys.ArenaCenter),
                        attempt = _p1StartAttempt
                    });
                    SetStage("p1_wait_phase1");
                    break;
                }

                // Try starting on natural open ground near spawn (offset 0 first, then gentle surface shifts if needed).
                // Separate position sync (% 90 == 10) from start command (% 90 == 24) so server has updated feet first.
                int[] offsets = { 0, 240, -240, 480, -480, 720, -720 };
                int slot = _stageTick % 90;
                if (slot == 10 && _p1StartAttempt < offsets.Length)
                {
                    int off = offsets[_p1StartAttempt];
                    if (off != 0)
                        MoveClientToFeet(new Vector2(_spawnPos.X + off, _spawnPos.Y), ref _p1MoveCd, force: true);
                }
                else if (slot == 24 && _p1StartAttempt < offsets.Length)
                {
                    int off = offsets[_p1StartAttempt];
                    _p1StartAttempt++;
                    Conquest.Send(VelvetChannel, VelvetActionStart, 0);
                    Guard.Log("domainduo_p1_send_start", new { attempt = _p1StartAttempt, off, pos = Arr(Me.Bottom) });
                }
                else if (_stageTick > StartFightTimeout)
                {
                    FailClientStage("domainduo_p1_start_timeout",
                        $"Velvet (Channel {VelvetChannel}) failed to start after {_p1StartAttempt} attempts near {Fmt(_spawnPos)}");
                }
                break;
            }

            case "p1_wait_phase1":
                if (sys is { Active: true })
                {
                    MoveClientToFeet(sys.ArenaCenter, ref _p1MoveCd);
                    if (sys.Phase == VelvetPhase.Phase1 && sys.Boss != null)
                    {
                        Guard.Log("domainduo_p1_entered_phase1", new
                        {
                            serial = sys.Serial,
                            bossIdx = sys.BossIndex,
                            bossLife = sys.Boss.life,
                            center = Arr(sys.ArenaCenter)
                        });
                        SetStage("p1_hold_for_p2_late_join");
                        break;
                    }
                }
                if (_stageTick > IntroWaitTimeout)
                    FailClientStage("domainduo_p1_intro_timeout", "Timed out waiting for Velvet Intro -> Phase 1");
                break;

            case "p1_hold_for_p2_late_join":
            {
                if (sys is not { Active: true })
                {
                    FailClientStage("domainduo_p1_fight_dropped_waiting_p2", "Velvet became inactive while holding Phase 1 for late-joining P2");
                    break;
                }

                // Stay inside arena center without pushing Phase 1 down until P2 joins and completes guard checks
                MoveClientToFeet(sys.ArenaCenter, ref _p1MoveCd);

                Player p2 = Main.player.FirstOrDefault(p => p.active && p.whoAmI != Me.whoAmI && p.name == P2Name);
                if (p2 != null)
                {
                    if (!_p1SawP2MidFight)
                    {
                        _p1SawP2MidFight = true;
                        _p1SawP2Tick = _stageTick;
                        Guard.Log("domainduo_p1_saw_p2_mid_fight", new
                        {
                            p2Who = p2.whoAmI,
                            phase = sys.Phase.ToString(),
                            serial = sys.Serial
                        });
                    }

                    bool p2ReadySignal = p2.selectedItem == SlotP2ReadyCombat;
                    bool fallbackElapsed = _p1SawP2Tick >= 0 && (_stageTick - _p1SawP2Tick) >= 420;
                    if (p2ReadySignal || fallbackElapsed)
                    {
                        Guard.Log("domainduo_p1_p2_ready_combat", new { tick = _tick, p2ReadySignal, fallbackElapsed });
                        SetStage("p1_combat_4_phases");
                    }
                }
                else if (_stageTick > LateJoinWaitTimeout)
                {
                    FailClientStage("domainduo_p1_late_join_timeout",
                        $"Timed out waiting {LateJoinWaitTimeout} ticks for late-joining P2 ({P2Name})");
                }
                break;
            }

            case "p1_combat_4_phases":
                TickP1Combat(sys);
                break;

            case "p1_wait_abort_clean":
                if (sys is { Active: false, Phase: VelvetPhase.Idle } && !Conquest.Busy)
                {
                    _leftoversAfter = CountVelvetLeftovers();
                    FinishClient(passed: false, "Combat timed out and withdrew cleanly via Action 2 without unearned reward");
                }
                else if (_stageTick > WonCleanupTimeout)
                {
                    FailClientStage("domainduo_p1_abort_clean_timeout", "Timed out waiting for Velvet Action 2 withdrawal cleanup");
                }
                break;

            case "p1_wait_victory_cleanup":
                if (PlayerHasRelic(Me))
                    _p1RelicAfterVictory = true;

                if (sys is { Active: false, Phase: VelvetPhase.Idle } && !Conquest.Busy && Conquest.Won(VelvetWinBit))
                {
                    _p1CleanWaitTicks++;

                    Player p2 = Main.player.FirstOrDefault(p => p.active && p.whoAmI != Me.whoAmI && p.name == P2Name);
                    bool p2Ready = p2 == null || p2.selectedItem == SlotP2VerifiedClean;
                    bool relicReady = _p1RelicAfterVictory || _p1CleanWaitTicks >= 120;

                    if (relicReady && (p2Ready || _p1CleanWaitTicks >= 180))
                    {
                        _leftoversAfter = CountVelvetLeftovers();
                        FinishClient(passed: true, "DomainDuo P1 completed full 4-phase Velvet co-op victory cleanly");
                    }
                }
                else if (_stageTick > WonCleanupTimeout)
                {
                    FailClientStage("domainduo_p1_victory_cleanup_timeout", "Timed out waiting for Velvet Won -> Idle cleanup");
                }
                break;
        }
    }

    private void TickP1Combat(VelvetSystem sys)
    {
        if (sys == null || !sys.Active)
        {
            if (_sawWon || Conquest.Won(VelvetWinBit))
                SetStage("p1_wait_victory_cleanup");
            else
                FailClientStage("domainduo_p1_unexpected_idle", "Velvet ended unexpectedly before victory");
            return;
        }

        if (sys.Phase == VelvetPhase.Won)
        {
            if (PlayerHasRelic(Me)) _p1RelicAfterVictory = true;
            SetStage("p1_wait_victory_cleanup");
            return;
        }

        if (sys.Phase == VelvetPhase.Lost)
        {
            FailClientStage("domainduo_p1_entered_lost", "Velvet unexpectedly entered Lost phase during combat");
            return;
        }

        if (++_p1CombatTicks > CombatTimeout)
        {
            Guard.RecordCheck("domainduo_p1_combat_timeout", false,
                $"Combat exceeded {CombatTimeout} ticks at phase={sys.Phase}, seals={sys.SealsBroken}; issuing real Action 2 withdraw");
            Conquest.Send(VelvetChannel, VelvetActionWithdraw, 0);
            SetStage("p1_wait_abort_clean");
            return;
        }

        NPC boss = sys.Boss ?? FindNpcByType(_bossNpcType);

        switch (sys.Phase)
        {
            case VelvetPhase.Phase1:
                MoveClientToFeet(sys.ArenaCenter + new Vector2(-120f, 0f), ref _p1MoveCd);
                if (boss != null && _p1StrikeCd == 0 && _p1CombatTicks >= 15)
                {
                    if (LegalStrike(boss, 3400))
                    {
                        _p1BossStrikesSent++;
                        _p1StrikeCd = 11;
                    }
                }
                break;

            case VelvetPhase.ToPhase2:
                MoveClientToFeet(sys.LeftAlcove, ref _p1MoveCd);
                break;

            case VelvetPhase.Phase2:
                // Shelter inside Left Acoustic Refuge Alcove and hold boss >54% until P2 counters Resonator!
                MoveClientToFeet(sys.LeftAlcove, ref _p1MoveCd);
                if (sys.IsProtectedByAlcove(Me.Center))
                    _p1AlcoveProtected = true;

                if (boss != null && _p1StrikeCd == 0)
                {
                    float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
                    bool canPush = _sawStagger || sys.PhaseTick >= 540 || hp > 0.56f;
                    if (canPush && LegalStrike(boss, 3400))
                    {
                        _p1BossStrikesSent++;
                        _p1StrikeCd = 11;
                    }
                }
                break;

            case VelvetPhase.ToPhase3:
                MoveClientToFeet(sys.ArenaCenter, ref _p1MoveCd);
                break;

            case VelvetPhase.Phase3:
                MoveClientToFeet(sys.ArenaCenter + new Vector2(-160f, 0f), ref _p1MoveCd);
                if (!_p1FocusUsed && sys.PhaseTick >= 30 && _p1FocusCd == 0)
                {
                    Conquest.Send(VelvetChannel, VelvetActionFocus, 0);
                    _p1FocusUsed = true;
                    _p1FocusCd = 250;
                }
                if (boss != null && sys.PhaseTick >= 60 && _p1StrikeCd == 0)
                {
                    if (LegalStrike(boss, 3400))
                    {
                        _p1BossStrikesSent++;
                        _p1StrikeCd = 11;
                    }
                }
                break;

            case VelvetPhase.ToPhase4:
                MoveClientToFeet(sys.ArenaCenter, ref _p1MoveCd);
                break;

            case VelvetPhase.Phase4:
                if (sys.AegisActive)
                {
                    if (sys.BeaconActive)
                    {
                        MoveClientToFeet(sys.BeaconPos + new Vector2(0f, 42f), ref _p1MoveCd);
                        NPC shackle = FindNpcByIndexOrType(sys.ShackleNpcIndex, _shackleNpcType);
                        if (shackle != null && _p1StrikeCd == 0)
                        {
                            if (LegalStrike(shackle, 3200))
                            {
                                _p1ShackleStrikesSent++;
                                _p1StrikeCd = 9;
                            }
                        }
                        if (_p1FocusCd == 0 && Vector2.Distance(Me.Center, sys.BeaconPos) <= 260f)
                        {
                            Conquest.Send(VelvetChannel, VelvetActionFocus, 0);
                            _p1FocusUsed = true;
                            _p1FocusCd = 250;
                        }
                    }
                    else
                    {
                        MoveClientToFeet(sys.ArenaCenter, ref _p1MoveCd);
                    }
                }
                else if (sys.GrandStrikeFired)
                {
                    if (_p1GrandStrikeSeenTick < 0) _p1GrandStrikeSeenTick = _p1CombatTicks;
                    MoveClientToFeet(sys.ArenaCenter, ref _p1MoveCd);
                    // Brief 30t window so Host/P1/P2 all capture GrandStrikeFired before lethal finish
                    if (_p1CombatTicks >= _p1GrandStrikeSeenTick + 30 && boss != null && _p1StrikeCd == 0)
                    {
                        if (LegalStrike(boss, 3800))
                        {
                            _p1BossStrikesSent++;
                            _p1StrikeCd = 10;
                        }
                    }
                }
                break;
        }
    }

    // ==================== P2 (LATE-JOINING CLIENT: VanguardB) ====================

    private void TickP2()
    {
        if (!Me.active) return;
        MaintainClientVitals();
        if (_p2StrikeCd > 0) _p2StrikeCd--;
        if (_p2FocusCd > 0) _p2FocusCd--;
        if (_p2MoveCd > 0) _p2MoveCd--;

        SampleEncounterTelemetry(Me);

        VelvetSystem sys = VelvetSystem.Instance;
        if (sys is { Active: true } && sys.Phase != VelvetPhase.Won && PlayerHasRelic(Me))
            _p2RelicBeforeVictory = true;

        if (_tick > P2TotalTimeout)
        {
            FailClientStage("domainduo_p2_total_timeout", $"P2 exceeded total bound ({P2TotalTimeout} ticks)");
            return;
        }

        switch (_stage)
        {
            case "p2_equip":
                if (!_equipped && _tick >= 18)
                {
                    EquipClient(isP1: false);
                    SetStage("p2_late_join_verify");
                }
                break;

            case "p2_late_join_verify":
            {
                bool synced =
                    _stageTick >= 20 &&
                    BastionMap.PlacedSiteCount == Conquest.Sites &&
                    BastionMap.PlacedPostCount == Conquest.Factions &&
                    Conquest.Won(VelvetGateBit) &&
                    sys is { Active: true, InCombat: true } &&
                    sys.Serial > 0 &&
                    sys.ArenaCenter != Vector2.Zero &&
                    sys.Boss != null;

                if (synced)
                {
                    CaptureBastionSnapshot(out string bastionDetail);
                    SampleStatus(Me);
                    _p2LateJoinBastionsOk = _allBastionsValid;
                    _p2LateJoinPhase = sys.Phase.ToString();
                    int bossCount = CountNpcsOfType(_bossNpcType);
                    _p2LateJoinMidFightOk =
                        sys.Active &&
                        sys.Phase == VelvetPhase.Phase1 &&
                        sys.Serial > 0 &&
                        sys.BossIndex >= 0 &&
                        sys.Boss != null &&
                        bossCount == 1 &&
                        Conquest.Busy &&
                        Conquest.Won(VelvetGateBit) &&
                        !Conquest.Won(VelvetWinBit);

                    Guard.RecordCheck("domainduo_p2_late_join_bastions", _p2LateJoinBastionsOk, bastionDetail);
                    Guard.RecordCheck("domainduo_p2_late_join_mid_fight_snapshot", _p2LateJoinMidFightOk,
                        $"phase={sys.Phase}, serial={sys.Serial}, center={Fmt(sys.ArenaCenter)}, bossIdx={sys.BossIndex}, bossCount={bossCount}, busy={Conquest.Busy}, won4={Conquest.Won(VelvetGateBit)}, won11={Conquest.Won(VelvetWinBit)}");

                    // Move squarely into the arena before testing duplicate start & non-host withdraw guards
                    MoveClientToFeet(sys.ArenaCenter + new Vector2(120f, 0f), ref _p2MoveCd, force: true);
                    SetStage("p2_test_guards");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("domainduo_p2_late_join_timeout",
                        "Timed out waiting for mid-fight late-join sync (5 sites, 34 posts, Velvet Phase 1 snapshot & boss)");
                }
                break;
            }

            case "p2_test_guards":
            {
                if (sys is not { Active: true })
                {
                    FailClientStage("domainduo_p2_guards_inactive", "Velvet became inactive during P2 guard tests");
                    break;
                }

                // 1. Attempt duplicate start while encounter is active -> must NOT spawn duplicate boss or change serial
                if (_stageTick == 12 && !_p2DupStartAttempted)
                {
                    _p2DupStartAttempted = true;
                    Conquest.Send(VelvetChannel, VelvetActionStart, 0);
                    Guard.Log("domainduo_p2_send_dup_start", new { serial = sys.Serial, bossCount = CountNpcsOfType(_bossNpcType) });
                }

                if (_stageTick == 50)
                {
                    _p2DupStartBlocked =
                        sys.Active &&
                        sys.Serial == _encounterSerial &&
                        CountNpcsOfType(_bossNpcType) == 1 &&
                        _maxBossCount == 1;
                    Guard.Log("domainduo_p2_dup_start_result", new { blocked = _p2DupStartBlocked, serial = sys.Serial, maxBossCount = _maxBossCount });
                }

                // 2. Attempt non-host voluntary withdraw (Action 2) while inside arena -> server MUST reject!
                if (_stageTick == 62 && !_p2WithdrawAttempted)
                {
                    _p2WithdrawAttempted = true;
                    Conquest.Send(VelvetChannel, VelvetActionWithdraw, 0);
                    Guard.Log("domainduo_p2_send_nonhost_withdraw", new { serial = sys.Serial, phase = sys.Phase.ToString(), nearby = sys.IsPlayerNearby(Me) });
                }

                if (_stageTick >= 112)
                {
                    _p2WithdrawBlocked =
                        sys.Active &&
                        !sys.Ending &&
                        sys.Phase == VelvetPhase.Phase1 &&
                        sys.Serial == _encounterSerial &&
                        CountNpcsOfType(_bossNpcType) == 1 &&
                        !Conquest.Won(VelvetWinBit);

                    Guard.RecordCheck("domainduo_p2_dup_start_and_nonhost_withdraw_blocked",
                        _p2DupStartBlocked && _p2WithdrawBlocked,
                        $"dupStartBlocked={_p2DupStartBlocked}, nonHostWithdrawBlocked={_p2WithdrawBlocked}, phase={sys.Phase}, serial={sys.Serial}, bossCount={CountNpcsOfType(_bossNpcType)}");

                    // Signal P1 that P2 finished late-join & guard checks and is ready for 4-phase co-op combat
                    Me.selectedItem = SlotP2ReadyCombat;
                    NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                    SetStage("p2_combat_4_phases");
                }
                break;
            }

            case "p2_combat_4_phases":
                TickP2Combat(sys);
                break;

            case "p2_wait_victory_cleanup":
                if (PlayerHasRelic(Me))
                    _p2RelicAfterVictory = true;

                if (sys is { Active: false, Phase: VelvetPhase.Idle } && !Conquest.Busy && Conquest.Won(VelvetWinBit))
                {
                    _p2CleanWaitTicks++;

                    if ((_p2RelicAfterVictory || _p2CleanWaitTicks >= 120) && Me.selectedItem != SlotP2VerifiedClean)
                    {
                        Me.selectedItem = SlotP2VerifiedClean;
                        _p2VerifiedCleanTick = _p2CleanWaitTicks;
                        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                    }

                    if (_p2VerifiedCleanTick >= 0 && _p2CleanWaitTicks >= _p2VerifiedCleanTick + 30)
                    {
                        _leftoversAfter = CountVelvetLeftovers();
                        FinishClient(passed: true, "DomainDuo P2 completed mid-fight late-join, guards, counter, and 4-phase co-op victory cleanly");
                    }
                }
                else if (_stageTick > WonCleanupTimeout)
                {
                    FailClientStage("domainduo_p2_victory_cleanup_timeout", "Timed out waiting for Velvet Won -> Idle cleanup");
                }
                break;
        }
    }

    private void TickP2Combat(VelvetSystem sys)
    {
        if (sys == null || !sys.Active)
        {
            if (_sawWon || Conquest.Won(VelvetWinBit))
                SetStage("p2_wait_victory_cleanup");
            else
                FailClientStage("domainduo_p2_unexpected_idle", "Velvet ended unexpectedly before victory");
            return;
        }

        if (sys.Phase == VelvetPhase.Won)
        {
            if (PlayerHasRelic(Me)) _p2RelicAfterVictory = true;
            SetStage("p2_wait_victory_cleanup");
            return;
        }

        if (sys.Phase == VelvetPhase.Lost)
        {
            FailClientStage("domainduo_p2_entered_lost", "Velvet entered Lost phase during co-op combat");
            return;
        }

        if (++_p2CombatTicks > CombatTimeout)
        {
            FailClientStage("domainduo_p2_combat_timeout",
                $"P2 combat exceeded {CombatTimeout} ticks at phase={sys.Phase}, seals={sys.SealsBroken}");
            return;
        }

        if (_sawStagger && (_p2ResonatorFocusSent || _p2ResonatorHitSent))
            _p2ResonatorCountered = true;

        NPC boss = sys.Boss ?? FindNpcByType(_bossNpcType);

        switch (sys.Phase)
        {
            case VelvetPhase.Phase1:
                MoveClientToFeet(sys.ArenaCenter + new Vector2(120f, 0f), ref _p2MoveCd);
                if (boss != null && _p2StrikeCd == 0)
                {
                    if (LegalStrike(boss, 3400))
                    {
                        _p2BossStrikesSent++;
                        _p2StrikeCd = 11;
                    }
                }
                break;

            case VelvetPhase.ToPhase2:
                MoveClientToFeet(sys.RightAlcove, ref _p2MoveCd);
                break;

            case VelvetPhase.Phase2:
            {
                NPC res = FindNpcByIndexOrType(sys.ResonatorNpcIndex, _resonatorNpcType);
                if (res != null)
                {
                    // Move directly under the Resonator Organ Pipe and execute Action 1 Null-Focus + legal shatter!
                    MoveClientToFeet(new Vector2(res.Center.X, sys.ArenaCenter.Y), ref _p2MoveCd);

                    // Wait >= 6 ticks after moving (_p2MoveCd <= 8) so server sees updated proximity <= 300px
                    if (!_p2ResonatorFocusSent && _p2FocusCd == 0 && _p2MoveCd <= 8 && Vector2.Distance(Me.Center, res.Center) <= 280f)
                    {
                        Conquest.Send(VelvetChannel, VelvetActionFocus, 0);
                        _p2ResonatorFocusSent = true;
                        _p2FocusUsed = true;
                        _p2FocusCd = 250;
                        _p2StrikeCd = Math.Max(_p2StrikeCd, 18); // let AcousticSight broadcast land before lethal blow
                    }
                    else if (_p2StrikeCd == 0 && _p2MoveCd <= 8)
                    {
                        if (LegalStrike(res, 3200))
                        {
                            _p2ResonatorHitSent = true;
                            _p2StrikeCd = 9;
                        }
                    }
                }
                else
                {
                    if ((_p2ResonatorFocusSent || _p2ResonatorHitSent) && _sawStagger)
                        _p2ResonatorCountered = true;

                    MoveClientToFeet(sys.RightAlcove, ref _p2MoveCd);
                    if (sys.IsProtectedByAlcove(Me.Center))
                        _p2AlcoveProtected = true;

                    if (boss != null && _p2StrikeCd == 0)
                    {
                        float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
                        bool canPush = _p2ResonatorCountered || _sawStagger || sys.PhaseTick >= 540 || hp > 0.56f;
                        if (canPush && LegalStrike(boss, 3400))
                        {
                            _p2BossStrikesSent++;
                            _p2StrikeCd = 11;
                        }
                    }
                }
                break;
            }

            case VelvetPhase.ToPhase3:
                if (_sawStagger && (_p2ResonatorFocusSent || _p2ResonatorHitSent))
                    _p2ResonatorCountered = true;
                MoveClientToFeet(sys.ArenaCenter + new Vector2(160f, 0f), ref _p2MoveCd);
                break;

            case VelvetPhase.Phase3:
                MoveClientToFeet(sys.ArenaCenter + new Vector2(160f, 0f), ref _p2MoveCd);
                if (boss != null && sys.PhaseTick >= 60 && _p2StrikeCd == 0)
                {
                    if (LegalStrike(boss, 3400))
                    {
                        _p2BossStrikesSent++;
                        _p2StrikeCd = 11;
                    }
                }
                break;

            case VelvetPhase.ToPhase4:
                MoveClientToFeet(sys.ArenaCenter, ref _p2MoveCd);
                break;

            case VelvetPhase.Phase4:
                if (sys.AegisActive)
                {
                    if (sys.BeaconActive)
                    {
                        MoveClientToFeet(sys.BeaconPos + new Vector2(0f, 42f), ref _p2MoveCd);
                        NPC shackle = FindNpcByIndexOrType(sys.ShackleNpcIndex, _shackleNpcType);
                        if (shackle != null && _p2StrikeCd == 0)
                        {
                            if (LegalStrike(shackle, 3200))
                            {
                                _p2ShackleStrikesSent++;
                                _p2StrikeCd = 9;
                            }
                        }
                        if (_p2FocusCd == 0 && Vector2.Distance(Me.Center, sys.BeaconPos) <= 260f)
                        {
                            Conquest.Send(VelvetChannel, VelvetActionFocus, 0);
                            _p2FocusUsed = true;
                            _p2FocusCd = 250;
                        }
                    }
                    else
                    {
                        MoveClientToFeet(sys.ArenaCenter, ref _p2MoveCd);
                    }
                }
                else if (sys.GrandStrikeFired)
                {
                    if (_p2GrandStrikeSeenTick < 0) _p2GrandStrikeSeenTick = _p2CombatTicks;
                    MoveClientToFeet(sys.ArenaCenter + new Vector2(80f, 0f), ref _p2MoveCd);
                    if (_p2CombatTicks >= _p2GrandStrikeSeenTick + 30 && boss != null && _p2StrikeCd == 0)
                    {
                        if (LegalStrike(boss, 3800))
                        {
                            _p2BossStrikesSent++;
                            _p2StrikeCd = 10;
                        }
                    }
                }
                break;
        }
    }

    // ==================== CLIENT FINALIZATION & CONTROLS ====================

    private void FinishClient(bool passed, string reason)
    {
        if (_exiting) return;
        _exiting = true;

        int leftoversNow = CountVelvetLeftovers();
        if (_leftoversAfter < 0) _leftoversAfter = leftoversNow;
        bool wonAfter = Conquest.Won(VelvetWinBit);
        bool busyAfter = Conquest.Busy;
        bool damagedBoss = _bossMaxHpSeen > 0 && _bossMinHpSeen < _bossMaxHpSeen;
        bool countdownTicked = _countdownMaxSeen > 0 && _countdownMinSeen < _countdownMaxSeen;

        if (IsP1)
        {
            Guard.RecordCheck("domainduo_p1_start_and_no_dup_boss",
                _p1StartSent && _sawIntro && _encounterSerial > 0 && _arenaCenter != Vector2.Zero && _bossIndex >= 0 && _maxBossCount == 1 && _p1SawP2MidFight,
                $"started={_p1StartSent}, intro={_sawIntro}, serial={_encounterSerial}, center={Fmt(_arenaCenter)}, bossIdx={_bossIndex}, maxBossCount={_maxBossCount}, sawP2={_p1SawP2MidFight}");

            Guard.RecordCheck("domainduo_p1_4_phases_damage_and_counters",
                _sawP1 && _sawP2 && _sawP3 && _sawP4 && damagedBoss && _p1BossStrikesSent > 0 &&
                _p1AlcoveProtected && _p1FocusUsed && _sawResonator && _sawStagger && _sawAcousticSight &&
                _sawLanceArrived && _sawBeaconActive && _maxSealsBroken == VelvetTotalSeals && _sawGrandStrike && countdownTicked,
                $"phases=[{string.Join(",", _phasesSeen)}], strikes={_p1BossStrikesSent}, hpRange={_bossMinHpSeen}/{_bossMaxHpSeen}, alcove={_p1AlcoveProtected}, focus={_p1FocusUsed}, res={_sawResonator}, stag={_sawStagger}, sight={_sawAcousticSight}, seals={_maxSealsBroken}/{VelvetTotalSeals}, grand={_sawGrandStrike}, cd={_countdownMaxSeen}->{_countdownMinSeen}");

            Guard.RecordCheck("domainduo_p1_victory_relic_and_clean_state",
                _endedByVictory && _sawWon && _sawCleanIdleAfter && !_wonBeforeVictory && !_p1RelicBeforeVictory &&
                wonAfter && _p1RelicAfterVictory && !busyAfter && leftoversNow == 0 && _statusSamples.Count >= 3,
                $"endedVictory={_endedByVictory}, wonBefore={_wonBeforeVictory}, relicBefore={_p1RelicBeforeVictory}, wonAfter={wonAfter}, relicAfter={_p1RelicAfterVictory}, idleAfter={_sawCleanIdleAfter}, busy={busyAfter}, leftovers={leftoversNow}, statuses={_statusSamples.Count}");

            Guard.WriteResult(passed, reason, new
            {
                domain = "Velvet",
                channel = VelvetChannel,
                gateBit = VelvetGateBit,
                winBit = VelvetWinBit,
                ticks = _tick,
                stage = _stage,
                whoAmI = Me.whoAmI,
                lang = Language.ActiveCulture.Name,
                expectedLang = Guard.ExpectedLang,
                siteCount = _siteCount,
                postCount = _postCount,
                encounterSerial = (int)_encounterSerial,
                arenaCenter = Arr(_arenaCenter),
                bossIndex = _bossIndex,
                maxBossCount = _maxBossCount,
                bossMaxHp = _bossMaxHpSeen,
                bossMinHp = _bossMinHpSeen == int.MaxValue ? -1 : _bossMinHpSeen,
                phasesSeen = _phasesSeen.ToArray(),
                sawIntro = _sawIntro,
                sawPhase1 = _sawP1,
                sawPhase2 = _sawP2,
                sawPhase3 = _sawP3,
                sawPhase4 = _sawP4,
                sawTransitions = _sawToP2 && _sawToP3 && _sawToP4,
                sawWon = _sawWon,
                sawCleanIdleAfter = _sawCleanIdleAfter,
                sawResonator = _sawResonator,
                sawStagger = _sawStagger,
                sawAcousticSight = _sawAcousticSight,
                sawLanceArrived = _sawLanceArrived,
                sawBeaconActive = _sawBeaconActive,
                sawShackle = _sawShackle,
                maxSealsBroken = _maxSealsBroken,
                sawGrandStrike = _sawGrandStrike,
                countdownTicked,
                statusCount = _statusSamples.Count,
                statusSamples = _statusSamples.ToArray(),
                gateRejectedBeforeUnlock = _p1GateRejected,
                sawP2MidFight = _p1SawP2MidFight,
                alcoveProtected = _p1AlcoveProtected,
                focusUsed = _p1FocusUsed,
                bossStrikesSent = _p1BossStrikesSent,
                shackleStrikesSent = _p1ShackleStrikesSent,
                endedByVictory = _endedByVictory,
                wonBeforeVictory = _wonBeforeVictory,
                wonAfter,
                relicBeforeVictory = _p1RelicBeforeVictory,
                relicAfterVictory = _p1RelicAfterVictory,
                busyAfter,
                leftoversAfter = leftoversNow
            });
        }
        else
        {
            Guard.RecordCheck("domainduo_p2_4_phases_damage_and_counters",
                _sawP1 && _sawP2 && _sawP3 && _sawP4 && _maxBossCount == 1 && damagedBoss && _p2BossStrikesSent > 0 &&
                _p2AlcoveProtected && _p2ResonatorCountered && _p2FocusUsed && _sawResonator && _sawStagger && _sawAcousticSight &&
                _sawLanceArrived && _sawBeaconActive && _maxSealsBroken == VelvetTotalSeals && _sawGrandStrike && countdownTicked,
                $"phases=[{string.Join(",", _phasesSeen)}], maxBossCount={_maxBossCount}, strikes={_p2BossStrikesSent}, hpRange={_bossMinHpSeen}/{_bossMaxHpSeen}, alcove={_p2AlcoveProtected}, resCounter={_p2ResonatorCountered}(focus={_p2ResonatorFocusSent},hit={_p2ResonatorHitSent}), stag={_sawStagger}, sight={_sawAcousticSight}, seals={_maxSealsBroken}/{VelvetTotalSeals}, grand={_sawGrandStrike}, cd={_countdownMaxSeen}->{_countdownMinSeen}");

            Guard.RecordCheck("domainduo_p2_victory_relic_and_clean_state",
                _endedByVictory && _sawWon && _sawCleanIdleAfter && !_wonBeforeVictory && !_p2RelicBeforeVictory &&
                wonAfter && _p2RelicAfterVictory && !busyAfter && leftoversNow == 0 && _statusSamples.Count >= 3,
                $"endedVictory={_endedByVictory}, wonBefore={_wonBeforeVictory}, relicBefore={_p2RelicBeforeVictory}, wonAfter={wonAfter}, relicAfter={_p2RelicAfterVictory}, idleAfter={_sawCleanIdleAfter}, busy={busyAfter}, leftovers={leftoversNow}, statuses={_statusSamples.Count}");

            Guard.WriteResult(passed, reason, new
            {
                domain = "Velvet",
                channel = VelvetChannel,
                gateBit = VelvetGateBit,
                winBit = VelvetWinBit,
                ticks = _tick,
                stage = _stage,
                whoAmI = Me.whoAmI,
                lang = Language.ActiveCulture.Name,
                expectedLang = Guard.ExpectedLang,
                siteCount = _siteCount,
                postCount = _postCount,
                encounterSerial = (int)_encounterSerial,
                arenaCenter = Arr(_arenaCenter),
                bossIndex = _bossIndex,
                maxBossCount = _maxBossCount,
                bossMaxHp = _bossMaxHpSeen,
                bossMinHp = _bossMinHpSeen == int.MaxValue ? -1 : _bossMinHpSeen,
                phasesSeen = _phasesSeen.ToArray(),
                sawIntro = _sawIntro,
                sawPhase1 = _sawP1,
                sawPhase2 = _sawP2,
                sawPhase3 = _sawP3,
                sawPhase4 = _sawP4,
                sawTransitions = _sawToP2 && _sawToP3 && _sawToP4,
                sawWon = _sawWon,
                sawCleanIdleAfter = _sawCleanIdleAfter,
                sawResonator = _sawResonator,
                sawStagger = _sawStagger,
                sawAcousticSight = _sawAcousticSight,
                sawLanceArrived = _sawLanceArrived,
                sawBeaconActive = _sawBeaconActive,
                sawShackle = _sawShackle,
                maxSealsBroken = _maxSealsBroken,
                sawGrandStrike = _sawGrandStrike,
                countdownTicked,
                statusCount = _statusSamples.Count,
                statusSamples = _statusSamples.ToArray(),
                lateJoinPhase = _p2LateJoinPhase,
                lateJoinMidFightOk = _p2LateJoinMidFightOk,
                dupStartBlocked = _p2DupStartBlocked,
                nonHostWithdrawBlocked = _p2WithdrawBlocked,
                alcoveProtected = _p2AlcoveProtected,
                resonatorCountered = _p2ResonatorCountered,
                focusUsed = _p2FocusUsed,
                bossStrikesSent = _p2BossStrikesSent,
                shackleStrikesSent = _p2ShackleStrikesSent,
                endedByVictory = _endedByVictory,
                wonBeforeVictory = _wonBeforeVictory,
                wonAfter,
                relicBeforeVictory = _p2RelicBeforeVictory,
                relicAfterVictory = _p2RelicAfterVictory,
                busyAfter,
                leftoversAfter = leftoversNow
            });
        }

        WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() => Main.instance.Exit()));
    }

    internal void ApplyControls(Player player)
    {
        if (!Active || IsHost || player.whoAmI != Main.myPlayer) return;
        Vector2 cursor = Me.Center + new Vector2(80f, -16f) - Main.screenPosition;
        int mx = Math.Clamp((int)cursor.X, 4, Main.screenWidth - 5);
        int my = Math.Clamp((int)cursor.Y, 4, Main.screenHeight - 5);
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;
        player.controlLeft = false;
        player.controlRight = false;
        player.controlJump = false;
        player.controlMount = false;
        player.controlUseItem = false;
        player.controlUseTile = false;
        Main.mouseLeft = false;
        Main.mouseRight = false;
        player.releaseUseItem = true;
        Main.mouseRightRelease = true;
    }

    internal bool OnPreKill(Player player)
    {
        if (!Active || IsHost || player.whoAmI != Main.myPlayer) return true;
        player.statLife = player.statLifeMax2;
        return false;
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if (Active && !IsHost)
            matrix.Zoom = Vector2.One;
    }
}

public sealed class DomainDuoPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        DomainDuoLab.Current?.ApplyControls(Player);
    }

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound,
        ref bool genDust, ref PlayerDeathReason damageSource)
    {
        return DomainDuoLab.Current?.OnPreKill(Player) ?? true;
    }

    public override void PlayerDisconnect()
    {
        DomainDuoLab.Current?.OnServerPlayerDisconnect(Player.whoAmI);
    }
}
