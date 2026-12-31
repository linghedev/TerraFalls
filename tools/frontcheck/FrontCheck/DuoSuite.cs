using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;

namespace FrontCheck;

internal sealed class DuoChapterTracker
{
    public readonly Chapter TargetStory;
    public readonly string ExpectedBossName;

    public Act LastPhase = Act.Idle;
    public bool SawStory, SawPracticeFalse;
    public Vector2 SeenCenter;
    public bool SawOmen, SawSiege, SawDescent, SawDuel, SawWon, SawIdleAfterWon;
    public int SiegeTicks, DuelTicks;
    public int MaxSiegeKills, SiegeQuota;

    public int DescentLocalFrames;
    public bool HasDescentStart, HasDuelStart;
    public int DescentStartAge, DuelStartAge;
    public int AuthoritativeDescentTicks => (HasDescentStart && HasDuelStart) ? (DuelStartAge - DescentStartAge) : -1;

    public bool SawBoss, BossIndexMatched;

    public DuoChapterTracker(Chapter story, string bossName)
    {
        TargetStory = story;
        ExpectedBossName = bossName;
    }

    public void Observe(ChapterScene s, FrontGuard guard, string tag)
    {
        if (s.Story == TargetStory)
        {
            SawStory = true;
            if (!s.Practice) SawPracticeFalse = true;
            if (s.Center != Vector2.Zero && SeenCenter == Vector2.Zero)
                SeenCenter = s.Center;

            if (s.Phase != LastPhase)
            {
                guard.Log(tag + "_phase", new
                {
                    story = s.Story.ToString(),
                    from = LastPhase.ToString(),
                    to = s.Phase.ToString(),
                    tick = s.Tick,
                    age = s.Age,
                    phaseStartAge = s.Age - s.Tick
                });
                LastPhase = s.Phase;
            }

            switch (s.Phase)
            {
                case Act.Omen:
                    SawOmen = true;
                    break;
                case Act.Siege:
                    SawSiege = true;
                    SiegeTicks++;
                    if (s.Quota > SiegeQuota) SiegeQuota = s.Quota;
                    if (s.Kills > MaxSiegeKills) MaxSiegeKills = s.Kills;
                    break;
                case Act.Descent:
                    SawDescent = true;
                    DescentLocalFrames++;
                    HasDescentStart = true;
                    DescentStartAge = s.Age - s.Tick;
                    break;
                case Act.Duel:
                    SawDuel = true;
                    DuelTicks++;
                    HasDuelStart = true;
                    DuelStartAge = s.Age - s.Tick;
                    NPC boss = FrontHelpers.FindBossNpc(s, ExpectedBossName, out bool idxMatch);
                    if (boss != null)
                    {
                        SawBoss = true;
                        if (idxMatch) BossIndexMatched = true;
                    }
                    break;
                case Act.Won:
                    SawWon = true;
                    break;
            }
        }
        else if (SawWon && s.Story == Chapter.None && s.Phase == Act.Idle)
        {
            SawIdleAfterWon = true;
        }
    }

    public bool FullLifecycleOk =>
        SawStory && SawPracticeFalse && SawOmen && SawSiege && SawDescent && SawDuel && SawWon && SawIdleAfterWon;

    public object DescribePhases() => new
    {
        omen = SawOmen,
        siege = SawSiege,
        descent = SawDescent,
        duel = SawDuel,
        won = SawWon,
        idle = SawIdleAfterWon
    };
}

// Local 2-player dedicated server + 2 clients live QA suite for Three Fronts (1.2.0: Chapter C Brood + Chapter A Vigil).
// Preserves empty-handed join (selectedItem = 2) and DuoSpawnTrace, accesses ONLY public Warhammer40kMod APIs,
// verifies P2 en-US localization, exact 360 authoritative Descent (s.Age - s.Tick) on both clients + exact 360 frames on server,
// valid second mech loan request blocked by Chapters.Spent (not Support.Refit), and full Duo Chapter A (GazeTarget sync,
// MirrorShard lure/evade -> server Breach, Victories == 0x03, single-drop VigilPrism on ground, zero inter-chapter cooldown).
public sealed class DuoFrontLab : ModSystem
{
    internal static DuoFrontLab Current;
    private static FrontGuard Guard => FrontGuard.Instance;
    private static Player Me => Main.LocalPlayer;

    private int _baseX, _baseY;
    private Vector2 _basePos;
    private Vector2 _cameraTarget;
    private int _tick, _bothJoinedTick;
    private bool _worldReady, _equipped, _bothJoined, _exiting;
    private TileSnapshot _hostTerrainBefore;

    // Resolved public types
    private int _shiftingEyeType, _broodFangType, _vigilPrismType, _broodMortarType;
    private int _imperialKnightMountType = -1;

    // Controls (clients only)
    private bool _ctrlMoveLeft, _ctrlMoveRight, _ctrlJump, _ctrlMount;
    private Vector2 _aimWorld;

    // Chapter C & Chapter A trackers (Host, P1, P2)
    private readonly DuoChapterTracker _c = new(Chapter.Brood, "HiveTyrant");
    private readonly DuoChapterTracker _a = new(Chapter.Vigil, "LordOfChange");

    // Chapter C shared metrics
    private int _cMaxLeftLife, _cMaxRightLife, _cMaxThreat, _cMaxEruptionTick;
    private bool _cVictoryBitSeen;
    private byte _cVictoriesSnapshot;
    private TrophyBaseline _cMortarBase;
    private bool _cMortarBaseCaptured;
    private TrophyAudit _cMortarAudit;
    private bool _cMortarAuditCaptured;
    private int _postCIdleTicks;

    // Chapter A shared metrics
    private bool _aSawGazeIdleMinusOne, _aGazeInvalidDuringTrack;
    private readonly HashSet<int> _aSeenGazeTargets = new();
    private bool _aBreachSeen;
    private int _aBreachMax, _aBreachTickMark;
    private bool _aVictoryBitSeen;
    private TrophyBaseline _aPrismBase;
    private bool _aPrismBaseCaptured;
    private TrophyAudit _aPrismAudit;
    private bool _aPrismAuditCaptured, _aPrismAppearedOnGround;
    private int _postAIdleTicks;

    // Host-specific telemetry
    private bool _hostContractOk, _hostSeenTwoPlayers, _hostDayStart;
    private bool _hostSeenP1Mech, _hostSeenP1MechEject, _hostP1MechStayedOffAfterEject = true;
    private bool _hostSawP1SpentMsg, _hostSawP1RefitMsg;
    private int _hostDisconnectGrace;

    // P1-specific state
    private bool _p1MpCmdBlocked, _p1TriggeredC, _p1DayStartC;
    private int _p1TriggerCRetries;
    private bool _p1MechSynced, _p1MechReqDescent, _p1MechReqDuel, _p1MechMounted;
    private int _p1MechStillTick = -1;
    private bool _p1MechEjectRequested, _p1MechEjected, _p1MechSecondSynced, _p1MechSecondTested, _p1MechSecondBlocked;
    private bool _p1SecondWindowActive, _p1SecondSawSpent, _p1SecondSawRefit;
    private int _p1MechEjectDoneTick = -1, _p1MechSecondTick = -1;
    private bool _p1ShotCMothership, _p1ShotCTurrets, _p1ShotCBurrow, _p1ShotCErupt, _p1ShotCDescent, _p1ShotCMechTyrant, _p1ShotCWon;
    private bool _p1AMutexSynced, _p1AMutexTested, _p1AMutexBlocked;
    private bool _p1ShotAEye, _p1ShotABell, _p1ShotABreach, _p1ShotAWon;

    // P2-specific state
    private bool _p2CMutexSynced, _p2CMutexTested, _p2CMutexBlocked, _p2StopBlocked;
    private bool _p2SawP1Mech, _p2KeyPressed, _p2MountedOnKey, _p2SawBothQuotas, _p2NoFang;
    private bool _hostP1SpentPersisted, _hostP2LoanVerified;
    private bool _p2ShotCOmen, _p2ShotCSiege, _p2ShotCDuel, _p2ShotCWon;
    private bool _p2TriggeredA, _p2DayStartA, _p2ASawCooldownMsg;
    private int _p2TriggerARetries;
    private bool _p2ShotAOmen, _p2ShotASiege, _p2ShotABreach, _p2ShotAWon;

    // Shared client Chapter A mirror-lure state (used by whichever player GazeTarget points to)
    private int _aLockedShardWho = -1;
    private int _aLastLoggedGazeCycle = -1;
    private int _aChaseSteps;
    private bool _aShardSeen, _aAlignedAtLock, _aEvading;
    private int _aEvadeDir;

    internal bool Active => Guard?.IsDuo == true && !Guard.Done && !_exiting;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal void OnChatMessage(int targetPlayer, string text)
    {
        if (!Active || string.IsNullOrEmpty(text)) return;

        if (Guard.IsDuoHost)
        {
            Player p1 = Main.player.FirstOrDefault(p => p.active && p.name == "Vanguard");
            if (p1 != null && targetPlayer == p1.whoAmI && _hostSeenP1MechEject && !_c.SawIdleAfterWon)
            {
                if (FrontHelpers.MatchesLoanSpentMessage(text))
                {
                    _hostSawP1SpentMsg = true;
                    Guard.Log("duo_host_p1_spent_msg", new { targetPlayer, text });
                }
                if (FrontHelpers.MatchesRefitMessage(text))
                {
                    _hostSawP1RefitMsg = true;
                    Guard.Log("duo_host_p1_refit_msg", new { targetPlayer, text });
                }
            }
            return;
        }

        if (Guard.IsDuoP1 && _p1SecondWindowActive)
        {
            if (FrontHelpers.MatchesLoanSpentMessage(text))
            {
                _p1SecondSawSpent = true;
                Guard.Log("duo_p1_mech_second_spent_msg", new { text });
            }
            if (FrontHelpers.MatchesRefitMessage(text))
            {
                _p1SecondSawRefit = true;
                Guard.Log("duo_p1_mech_second_refit_msg", new { text });
            }
        }

        if (Guard.IsDuoP2 && _c.SawIdleAfterWon && !_a.SawStory && FrontHelpers.MatchesCooldownMessage(text))
        {
            _p2ASawCooldownMsg = true;
            Guard.Log("duo_p2_a_cooldown_msg", new { text });
        }
    }

    public override void OnWorldLoad()
    {
        if (Guard?.IsDuo != true) return;
        Main.autoSave = false;
        _worldReady = true;
        _tick = 0;
        _bothJoinedTick = 0;
        _bothJoined = false;
        _equipped = false;

        _baseX = Main.spawnTileX;
        _baseY = Main.spawnTileY;
        _basePos = new Vector2(_baseX * 16 + 8, _baseY * 16);
        _cameraTarget = _basePos + new Vector2(0, -40);

        PublicLookup.TryItemType("ShiftingEye", out _shiftingEyeType);
        PublicLookup.TryItemType("BroodFang", out _broodFangType);
        PublicLookup.TryItemType("VigilPrism", out _vigilPrismType);
        PublicLookup.TryItemType("BroodMortar", out _broodMortarType);
        PublicLookup.TryMountType("ImperialKnight", out _imperialKnightMountType);

        Guard.RegisterTestAid("Client players are kept invulnerable (immune/full HP) during automated positioning and screenshot capture.");
        Guard.RegisterTestAid("P1 uses legal vanilla Player.ApplyDamageToNPC (synced over multiplayer via SendStrikeNPC) to clear Siege formation NPCs and kill HiveTyrant / LordOfChange.");
        Guard.RegisterTestAid("Clients clear vanilla chat monitor history right before screenshot capture so accumulated test notices do not overlap HUD; never hides ChapterHud or gameplay UI.");

        if (Guard.IsDuoHost && Main.netMode == NetmodeID.Server)
        {
            FrontHelpers.FlattenArena(_baseX, _baseY);
            FrontHelpers.SetDaytime();
            _hostDayStart = Main.dayTime;
            _hostTerrainBefore = TileSnapshot.CaptureArena(_baseX, _baseY);

            _hostContractOk = ChapterApi.VerifyContract(out string contractDetail);
            Guard.RecordCheck("duo_host_chapter_world_contract", _hostContractOk, contractDetail);
            Guard.Log("duo_host_arena", new
            {
                bx = _baseX,
                by = _baseY,
                world = Main.worldName,
                terrainSamples = _hostTerrainBefore.SampleCount,
                dayTime = Main.dayTime
            });
            WriteHeartbeat();
        }
    }

    public override void OnWorldUnload()
    {
        if (Guard?.IsDuoHost == true && !Guard.Done)
            FinalizeHost("Server world unload");
    }

    internal void OnServerPlayerDisconnect(int disconnectingWho)
    {
        if (Guard?.IsDuoHost != true || Guard.Done || !_hostSeenTwoPlayers) return;
        int remaining = Main.player.Count(p => p.active && p.whoAmI != disconnectingWho);
        Guard.Log("duo_host_player_disconnect", new { disconnectingWho, remaining });
        if (remaining == 0)
            FinalizeHost("All clients disconnected cleanly");
    }

    private void WriteHeartbeat()
    {
        object sceneObj = null;
        byte vic = 0;
        try
        {
            if (ChapterApi.GetWorldInstance() != null)
            {
                sceneObj = ChapterApi.Describe(ChapterApi.Scene);
                vic = ChapterApi.Victories;
            }
        }
        catch { }

        Guard.WriteHeartbeat(Guard.Mode, _tick, new
        {
            bothJoined = _bothJoined,
            dayTime = Main.dayTime,
            victories = $"0x{vic:X2}",
            cIdle = _c.SawIdleAfterWon,
            aIdle = _a.SawIdleAfterWon,
            scene = sceneObj,
            players = Main.player.Where(p => p.active).Select(p => new
            {
                p.whoAmI,
                p.name,
                x = MathF.Round(p.Center.X, 1),
                held = p.HeldItem?.ModItem?.Name ?? p.HeldItem?.Name ?? "air",
                knightMounted = FrontHelpers.IsKnightMounted(p, _imperialKnightMountType)
            }).ToArray(),
            activeModNpcs = FrontHelpers.SummarizeActiveWarhammerNpcs(8)
        });
    }

    public override void PreUpdatePlayers()
    {
        if (!Active || !_worldReady) return;
        if (!Guard.IsDuoHost && Main.gameMenu) return;

        try
        {
            _tick++;
            if (_tick % 120 == 0)
                WriteHeartbeat();

            if (Guard.IsDuoHost)
                TickHost();
            else
                TickClient();
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("duo_exception", false, ex.ToString());
            WriteHeartbeat();
            Guard.WriteResult(false, ex.ToString());
            if (!Main.dedServ) Main.instance.Exit();
        }
    }

    // ==================== HOST (DEDICATED SERVER) ====================
    private void TickHost()
    {
        var activePlayers = Main.player.Where(p => p.active).ToArray();
        if (activePlayers.Length >= 2 && !_hostSeenTwoPlayers)
        {
            _hostSeenTwoPlayers = true;
            _bothJoined = true;
            _bothJoinedTick = _tick;
            _cMortarBase = FrontHelpers.CaptureTrophyBaseline(_broodMortarType, null, checkAllPlayers: true);
            _cMortarBaseCaptured = true;
            Guard.Log("duo_host_both_joined", new
            {
                players = activePlayers.Select(p => new { p.whoAmI, p.name }).ToArray(),
                preMortar = _cMortarBase.PreTotal
            });
        }

        if (_hostContractOk && _hostSeenTwoPlayers)
        {
            ChapterScene s = ChapterApi.Scene;
            ObserveCommonState(s, isHost: true);

            // Track P1 borrowed Knight mount lifecycle via public mount API on authoritative server
            if (!_c.SawIdleAfterWon)
            {
                Player p1 = activePlayers.FirstOrDefault(p => p.name == "Vanguard");
                if (p1 != null)
                {
                    bool mounted = FrontHelpers.IsKnightMounted(p1, _imperialKnightMountType);
                    if (_hostSeenP1MechEject && s.Phase == Act.Duel && s.Tick > 140)
                        _hostP1SpentPersisted |= ChapterWorld.World.HasUsedLoan(p1);
                    if (s.Phase is Act.Descent or Act.Duel)
                    {
                        foreach (Player peer in activePlayers)
                            if (peer.name == "VanguardB" && !peer.HasItem(_broodFangType) &&
                                ChapterWorld.World.HasUsedLoan(peer) && FrontHelpers.IsKnightMounted(peer, _imperialKnightMountType))
                                _hostP2LoanVerified = true;
                    }
                    if (mounted)
                    {
                        if (!_hostSeenP1Mech)
                        {
                            _hostSeenP1Mech = true;
                            Guard.Log("duo_host_p1_mech_mounted", new { phase = s.Phase.ToString(), tick = s.Tick });
                        }
                        else if (_hostSeenP1MechEject)
                        {
                            _hostP1MechStayedOffAfterEject = false;
                            Guard.Log("duo_host_p1_mech_second_unexpected", new { phase = s.Phase.ToString(), tick = s.Tick });
                        }
                    }
                    else if (_hostSeenP1Mech && !_hostSeenP1MechEject && s.Story == Chapter.Brood)
                    {
                        _hostSeenP1MechEject = true;
                        Guard.Log("duo_host_p1_mech_ejected", new { phase = s.Phase.ToString(), tick = s.Tick });
                    }
                }
            }

            if (activePlayers.Length == 0)
            {
                if (++_hostDisconnectGrace >= 45)
                {
                    FinalizeHost("All clients disconnected cleanly");
                    return;
                }
            }
            else
            {
                _hostDisconnectGrace = 0;
            }
        }

        if (_tick > 18000)
            FinalizeHost("Host safety timeout reached");
    }

    private void FinalizeHost(string reason)
    {
        byte vic = _hostContractOk ? ChapterApi.Victories : (byte)0;
        bool cDescentOk = _c.DescentLocalFrames == 360 && _c.AuthoritativeDescentTicks == 360;
        bool aDescentOk = _a.DescentLocalFrames == 360 && _a.AuthoritativeDescentTicks == 360;
        int diffCount = -1;
        var diffs = new List<string> { "no snapshot" };
        bool terrainOk = _hostTerrainBefore != null && _hostTerrainBefore.VerifyUnchanged(out diffCount, out diffs);
        bool dayIntact = Main.dayTime;

        // Verify Chapter A did not spawn any extra BroodMortar
        int finalMortarGround = FrontHelpers.CountGroundItemStacks(_broodMortarType, _c.SeenCenter, out _);
        int finalMortarInv = 0;
        foreach (Player p in Main.ActivePlayers) finalMortarInv += FrontHelpers.CountInventoryItem(p, _broodMortarType);
        bool noExtraMortarAfterA = _cMortarAuditCaptured && (finalMortarGround + finalMortarInv <= _cMortarAudit.GroundStacks + _cMortarAudit.InventoryStacks);

        Guard.RecordCheck("duo_host_players_joined", _hostSeenTwoPlayers, "Server observed both clients active");

        // Chapter C host checks
        Guard.RecordCheck("duo_host_chapter_c_lifecycle",
            _c.FullLifecycleOk && _hostDayStart,
            $"brood={_c.SawStory}, practiceFalse={_c.SawPracticeFalse}, dayStart={_hostDayStart}, phases=O:{_c.SawOmen}/S:{_c.SawSiege}/D:{_c.SawDescent}/Du:{_c.SawDuel}/W:{_c.SawWon}/Idle:{_c.SawIdleAfterWon}, turretsMax={_cMaxLeftLife}/{_cMaxRightLife}, maxThreat={_cMaxThreat}, siegeKills={_c.MaxSiegeKills}/{_c.SiegeQuota}");
        Guard.RecordCheck("duo_host_c_descent_360", cDescentOk,
            $"authDescent={_c.AuthoritativeDescentTicks}, serverFrames={_c.DescentLocalFrames} (exact 360 required; startAge={_c.DescentStartAge}, duelAge={_c.DuelStartAge})");
        Guard.RecordCheck("duo_host_c_boss_hive_tyrant", _c.SawBoss && _c.BossIndexMatched,
            $"bossSeen={_c.SawBoss}, bossIndexMatched={_c.BossIndexMatched}");
        Guard.RecordCheck("duo_host_c_mech_borrow_once",
            _hostSeenP1Mech && _hostSeenP1MechEject && _hostP1MechStayedOffAfterEject && _hostP1SpentPersisted && !_hostSawP1RefitMsg,
            $"p1Mounted={_hostSeenP1Mech}, ejected={_hostSeenP1MechEject}, stayedOff={_hostP1MechStayedOffAfterEject}, authoritativeQuotaSpent={_hostP1SpentPersisted}, optionalChatHook={_hostSawP1SpentMsg}, sawRefit={_hostSawP1RefitMsg}");
        Guard.RecordCheck("duo_host_c_second_pilot", _hostP2LoanVerified, $"P2 mounted with no Fang, server quota={_hostP2LoanVerified}");
        Guard.RecordCheck("duo_host_c_victory_and_mortar_drop",
            _cVictoryBitSeen && _cVictoriesSnapshot == 0x02 && _cMortarAuditCaptured && _cMortarAudit.ExactOneNew && noExtraMortarAfterA,
            $"cVictories=0x{_cVictoriesSnapshot:X2}, reward=BroodMortar, {_cMortarAudit.Format()}, noExtraAfterA={noExtraMortarAfterA}");

        // Chapter A host checks
        Guard.RecordCheck("duo_host_chapter_a_lifecycle",
            _a.FullLifecycleOk,
            $"vigil={_a.SawStory}, practiceFalse={_a.SawPracticeFalse}, phases=O:{_a.SawOmen}/S:{_a.SawSiege}/D:{_a.SawDescent}/Du:{_a.SawDuel}/W:{_a.SawWon}/Idle:{_a.SawIdleAfterWon}, siegeKills={_a.MaxSiegeKills}/{_a.SiegeQuota}");
        Guard.RecordCheck("duo_host_a_descent_360", aDescentOk,
            $"authDescent={_a.AuthoritativeDescentTicks}, serverFrames={_a.DescentLocalFrames} (exact 360 required; startAge={_a.DescentStartAge}, duelAge={_a.DuelStartAge})");
        Guard.RecordCheck("duo_host_a_boss_lord_of_change", _a.SawBoss && _a.BossIndexMatched,
            $"bossSeen={_a.SawBoss}, bossIndexMatched={_a.BossIndexMatched}");
        Guard.RecordCheck("duo_host_a_gaze_and_breach",
            _aSawGazeIdleMinusOne && _aSeenGazeTargets.Count > 0 && !_aGazeInvalidDuringTrack && _aBreachSeen && _aBreachMax > 0,
            $"gazeIdleMinusOne={_aSawGazeIdleMinusOne}, gazeTargets=[{string.Join(",", _aSeenGazeTargets.OrderBy(x => x))}], invalidTrack={_aGazeInvalidDuringTrack}, breachSeen={_aBreachSeen}, breachMax={_aBreachMax}");
        Guard.RecordCheck("duo_host_a_victory_and_prism_ground",
            _aVictoryBitSeen && vic == 0x03 && _aPrismAppearedOnGround && _aPrismAuditCaptured && _aPrismAudit.ExactOneNew,
            $"finalVictories=0x{vic:X2}, bitA={ChapterApi.HasVictoryA(vic)}, bitC={ChapterApi.HasVictoryC(vic)}, reward=VigilPrism, {_aPrismAudit.Format()}");

        Guard.RecordCheck("duo_host_terrain_and_time_intact", terrainOk && dayIntact,
            $"dayTime={dayIntact}, terrainDiffs={diffCount} [{string.Join("; ", diffs.Take(4))}]");

        Guard.WriteResult(true, reason, new
        {
            ticks = _tick,
            cStory = _c.SawStory ? "Brood" : "None",
            cCenter = new[] { MathF.Round(_c.SeenCenter.X, 1), MathF.Round(_c.SeenCenter.Y, 1) },
            cAuthDescent = _c.AuthoritativeDescentTicks,
            cLocalDescentFrames = _c.DescentLocalFrames,
            cVictories = $"0x{_cVictoriesSnapshot:X2}",
            cTrophyTotalNew = _cMortarAuditCaptured ? _cMortarAudit.TotalNew : 0,
            cTrophyGroundDelta = _cMortarAuditCaptured ? _cMortarAudit.GroundDelta : 0,
            cPhases = _c.DescribePhases(),
            aStory = _a.SawStory ? "Vigil" : "None",
            aCenter = new[] { MathF.Round(_a.SeenCenter.X, 1), MathF.Round(_a.SeenCenter.Y, 1) },
            aAuthDescent = _a.AuthoritativeDescentTicks,
            aLocalDescentFrames = _a.DescentLocalFrames,
            aGazeTargets = _aSeenGazeTargets.OrderBy(x => x).ToArray(),
            aBreachMax = _aBreachMax,
            aTrophyTotalNew = _aPrismAuditCaptured ? _aPrismAudit.TotalNew : 0,
            aTrophySpawnedOnce = _aPrismAppearedOnGround,
            aTrophyGroundDelta = _aPrismAuditCaptured ? _aPrismAudit.GroundDelta : 0,
            aPhases = _a.DescribePhases(),
            victories = $"0x{vic:X2}"
        });
    }

    // ==================== CLIENTS (P1 Vanguard & P2 VanguardB) ====================
    private void EquipClient()
    {
        _equipped = true;
        bool p1 = Guard.IsDuoP1;

        Me.ConsumedLifeCrystals = 15;
        Me.ConsumedManaCrystals = 9;
        Me.statLife = Me.statLifeMax = 400;
        Me.statMana = Me.statManaMax = 200;

        string armor = p1 ? "Astartes" : "Terminator";
        if (PublicLookup.TryItemType(armor + "Helmet", out int h) &&
            PublicLookup.TryItemType(armor + "Breastplate", out int b) &&
            PublicLookup.TryItemType(armor + "Greaves", out int g))
        {
            Me.armor[0] = new Item(h);
            Me.armor[1] = new Item(b);
            Me.armor[2] = new Item(g);
        }
        // Legal vanilla mobility boots so both Astartes and Terminator players cover MirrorShard spacing reliably
        Me.armor[3] = new Item(ItemID.LightningBoots);

        for (int i = 0; i < 58; i++) Me.inventory[i].TurnToAir();
        if (_shiftingEyeType > ItemID.None) Me.inventory[0] = new Item(_shiftingEyeType);
        if (p1 && _broodFangType > ItemID.None) Me.inventory[1] = new Item(_broodFangType);
        // Do not let an input left over from joining the server use a real summon.
        Me.selectedItem = 2;
        Me.itemAnimation = Me.itemTime = Me.altFunctionUse = 0;
        Me.controlUseItem = Me.controlUseTile = false;
        Me.releaseUseItem = true;

        Me.Bottom = _basePos + new Vector2(p1 ? -120 : 120, 0);
        Me.fallStart = _baseY;
        Me.velocity = Vector2.Zero;
        Me.ChangeDir(p1 ? 1 : -1);

        SyncClientEquipmentAndControls();

        bool contractOk = ChapterApi.VerifyContract(out string contractDetail);
        Guard.RecordCheck("duo_client_chapter_world_contract", contractOk, contractDetail);

        bool langOk = FrontHelpers.VerifyLocalizedCulture(Guard.ExpectedLang, _broodFangType, out string langDetail);
        Guard.RecordCheck("duo_client_language", langOk, langDetail);

        Guard.Log("duo_client_equipped", new
        {
            p1,
            whoAmI = Me.whoAmI,
            lang = Language.ActiveCulture.Name,
            expectedLang = Guard.ExpectedLang,
            selectedItem = Me.selectedItem,
            held = Me.HeldItem?.ModItem?.Name ?? "air"
        });
    }

    private void SyncClientEquipmentAndControls()
    {
        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: 0);
        NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: 1);
        for (int i = 0; i < 4; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: PlayerItemSlotID.Armor0 + i);
    }

    private void TickClient()
    {
        if (!Me.active) return;
        Main.hasFocus = true;
        Me.immune = true;
        Me.immuneTime = 4;
        Me.immuneNoBlink = true;
        Me.statLife = Me.statLifeMax2;
        Me.statMana = Me.statManaMax2;
        _ctrlMoveLeft = _ctrlMoveRight = _ctrlJump = _ctrlMount = false;

        if (!_equipped && _tick >= 18)
            EquipClient();
        if (!_equipped) return;

        int activeCount = Main.player.Count(p => p.active);
        if (!_bothJoined)
        {
            if (activeCount >= 2)
            {
                _bothJoined = true;
                _bothJoinedTick = _tick;
                _cMortarBase = FrontHelpers.CaptureTrophyBaseline(_broodMortarType, Me, checkAllPlayers: false);
                _cMortarBaseCaptured = true;
                SyncClientEquipmentAndControls();
                Guard.Log("duo_client_both_ready", new { activeCount, whoAmI = Me.whoAmI, preMortar = _cMortarBase.PreTotal });
            }
            else if (_tick > 2400)
            {
                FinishClient(false, "Timed out waiting for second player");
            }
            return;
        }

        int t = _tick - _bothJoinedTick;
        ChapterScene s = ChapterApi.Scene;
        Vector2 anchor = s.Center != Vector2.Zero ? s.Center : (_c.SawIdleAfterWon ? _basePos + new Vector2(120, 0) : _basePos + new Vector2(-120, 0));
        _aimWorld = anchor + new Vector2(0, -24);

        UpdateClientCamera(s, anchor);
        ObserveCommonState(s, isHost: false);

        if (!_c.SawIdleAfterWon)
        {
            if (Guard.IsDuoP1)
                TickP1ChapterC(t, s, anchor);
            else
                TickP2ChapterC(t, s, anchor);
        }
        else
        {
            _postCIdleTicks++;
            if (Guard.IsDuoP1)
                TickP1ChapterA(s, anchor);
            else
                TickP2ChapterA(s, anchor);
        }

        // Clean exit once both C and A have returned to Idle and stills have flushed
        if (_c.SawIdleAfterWon && _a.SawIdleAfterWon && ++_postAIdleTicks >= (Guard.IsDuoP1 ? 35 : 45) && !Guard.HasPendingStills)
        {
            FinishClient(true, "Multiplayer Chapter C + A verification finished cleanly");
            return;
        }

        if (!_c.SawStory && t > 720)
        {
            Guard.RequestStill("fail_duo_c_start_timeout", allowDuplicate: true);
            FinishClient(false, $"Chapter C failed to start within t={t}, scene={s.Story}/{s.Phase}");
            return;
        }

        if (_c.SawIdleAfterWon && !_a.SawStory && _postCIdleTicks > 720)
        {
            Guard.RequestStill("fail_duo_a_start_timeout", allowDuplicate: true);
            FinishClient(false, $"Chapter A failed to start after C within postC={_postCIdleTicks}, scene={s.Story}/{s.Phase}");
            return;
        }

        if (t > 16000)
        {
            Guard.RequestStill("fail_duo_timeout", allowDuplicate: true);
            FinishClient(false, $"Multiplayer client timed out at t={t}, scene={s.Story}/{s.Phase}");
        }
    }

    private void UpdateClientCamera(ChapterScene s, Vector2 anchor)
    {
        if (s.Story == Chapter.Brood && s.Phase == Act.Duel)
        {
            NPC boss = FrontHelpers.FindBossNpc(s, "HiveTyrant", out _);
            _cameraTarget = boss != null
                ? Vector2.Lerp(anchor, boss.Center, 0.35f) + new Vector2(0, -45)
                : anchor + new Vector2(0, -45);
        }
        else if (s.Story == Chapter.Vigil && s.Phase == Act.Duel)
        {
            _cameraTarget = Vector2.Lerp(anchor, Me.Center, 0.45f) + new Vector2(0, -60);
        }
        else
        {
            _cameraTarget = anchor + new Vector2(0, -40);
        }
    }

    private void ObserveCommonState(ChapterScene s, bool isHost)
    {
        // Chapter C tracking (before A starts)
        if (!_c.SawIdleAfterWon)
        {
            if (s.Story == Chapter.Brood)
            {
                if (s.LeftLife > _cMaxLeftLife) _cMaxLeftLife = s.LeftLife;
                if (s.RightLife > _cMaxRightLife) _cMaxRightLife = s.RightLife;
                if (s.Threat > _cMaxThreat) _cMaxThreat = s.Threat;
                if (s.EruptionTick > _cMaxEruptionTick) _cMaxEruptionTick = s.EruptionTick;
            }
            _c.Observe(s, Guard, "duo_c");

            if (_c.SawWon || _c.SawIdleAfterWon)
            {
                byte vic = ChapterApi.Victories;
                if (ChapterApi.HasVictoryC(vic))
                {
                    _cVictoryBitSeen = true;
                    _cVictoriesSnapshot = vic;
                }
                if (_cMortarBaseCaptured)
                {
                    Vector2 cAnchor = _c.SeenCenter != Vector2.Zero ? _c.SeenCenter : _basePos;
                    TrophyAudit audit = FrontHelpers.AuditTrophy(_cMortarBase, isHost ? null : Me, cAnchor, checkAllPlayers: isHost);
                    if (!_cMortarAuditCaptured || audit.TotalNew >= _cMortarAudit.TotalNew)
                    {
                        bool newlyFound = (!_cMortarAuditCaptured || _cMortarAudit.TotalNew == 0) && audit.TotalNew > 0;
                        _cMortarAudit = audit;
                        _cMortarAuditCaptured = true;
                        if (newlyFound)
                            Guard.Log("duo_c_reward_seen", new { item = "BroodMortar", audit = audit.Format(), location = audit.Location });
                    }
                }
            }
            return;
        }

        // Capture pre-A VigilPrism baseline as soon as C is idle (before A starts)
        if (!_aPrismBaseCaptured && !_a.SawStory)
        {
            _aPrismBase = FrontHelpers.CaptureTrophyBaseline(_vigilPrismType, isHost ? null : Me, checkAllPlayers: isHost);
            _aPrismBaseCaptured = true;
            Guard.Log("duo_a_prism_baseline", new { preGround = _aPrismBase.PreGroundStacks, preInv = _aPrismBase.PreInventoryStacks });
        }

        // Chapter A tracking
        _a.Observe(s, Guard, "duo_a");

        if (s.Story == Chapter.Vigil && s.Phase == Act.Duel)
        {
            int gt = ChapterApi.GazeTarget;
            if (s.GazeTick is > 0 and < 121)
            {
                if (gt >= 0 && gt < Main.maxPlayers && Main.player[gt].active)
                {
                    if (_aSeenGazeTargets.Add(gt))
                        Guard.Log("duo_a_gaze_target_seen", new { gazeTarget = gt, targetName = Main.player[gt].name, gazeTick = s.GazeTick });
                }
                else
                {
                    _aGazeInvalidDuringTrack = true;
                }
            }
            else if (gt == -1)
            {
                _aSawGazeIdleMinusOne = true;
            }

            if (s.Breach > _aBreachMax) _aBreachMax = s.Breach;
            if (!_aBreachSeen && s.Breach > 0)
            {
                _aBreachSeen = true;
                _aBreachTickMark = _a.DuelTicks;
                Guard.Log("duo_a_breach", new
                {
                    breach = s.Breach,
                    gazeTick = s.GazeTick,
                    duelTicks = _a.DuelTicks,
                    focusX = MathF.Round(s.Focus.X, 1)
                });
            }
        }

        if (_a.SawWon || _a.SawIdleAfterWon)
        {
            if (ChapterApi.HasVictoryA(ChapterApi.Victories))
                _aVictoryBitSeen = true;
            if (_aPrismBaseCaptured)
            {
                Vector2 aAnchor = _a.SeenCenter != Vector2.Zero ? _a.SeenCenter : _basePos + new Vector2(120, 0);
                TrophyAudit audit = FrontHelpers.AuditTrophy(_aPrismBase, isHost ? null : Me, aAnchor, checkAllPlayers: isHost);
                // Record the spawn separately: at the last tick the recipient may
                // have picked it up already, and a peer cannot see their bag.
                _aPrismAppearedOnGround |= audit.ExactOneOnGround;
                if (!_aPrismAuditCaptured || audit.TotalNew >= _aPrismAudit.TotalNew)
                {
                    bool newlyFound = (!_aPrismAuditCaptured || _aPrismAudit.TotalNew == 0) && audit.TotalNew > 0;
                    _aPrismAudit = audit;
                    _aPrismAuditCaptured = true;
                    if (newlyFound)
                        Guard.Log("duo_a_reward_seen", new { item = "VigilPrism", audit = audit.Format(), location = audit.Location });
                }
            }
        }
    }

    // ==================== P1 CHAPTER C ====================
    private void TickP1ChapterC(int t, ChapterScene s, Vector2 anchor)
    {
        if (t == 25)
        {
            FrontHelpers.RunWh40kCommand(Me, "a", out var repA);
            FrontHelpers.RunWh40kCommand(Me, "c", out var repC);
            Guard.Log("duo_p1_mp_cmd_guard_attempt", new { repA, repC });
        }
        if (t == 42)
        {
            _p1MpCmdBlocked = s.Story == Chapter.None && s.Phase == Act.Idle;
            Me.selectedItem = 1; // BroodFang
            SyncClientEquipmentAndControls();
        }

        if (t == 65 && !_p1TriggeredC)
        {
            _p1TriggeredC = true;
            _p1DayStartC = Main.dayTime;
            bool called = FrontHelpers.TriggerTokenRightClick(Me, 1, "BroodFang", out string detail);
            Guard.Log("duo_p1_trigger_c", new { called, detail, dayTime = Main.dayTime, time = Main.time });
        }
        if (_p1TriggeredC && !_c.SawStory && t > 65 && t <= 420 && t % 75 == 65 && _p1TriggerCRetries < 4)
        {
            _p1TriggerCRetries++;
            Me.selectedItem = 1;
            SyncClientEquipmentAndControls();
            bool called = FrontHelpers.TriggerTokenRightClick(Me, 1, "BroodFang", out string detail);
            Guard.Log("duo_p1_trigger_c_retry", new { retry = _p1TriggerCRetries, called, detail });
        }

        if (s.Story != Chapter.Brood) return;

        if (!_p1ShotCBurrow && s.EruptionTick is >= 30 and <= 68)
        {
            _p1ShotCBurrow = true;
            Guard.RequestStill("duo_p1_c_03_burrow");
        }
        if (!_p1ShotCErupt && s.EruptionTick is >= 73 and <= 92)
        {
            _p1ShotCErupt = true;
            Guard.RequestStill("duo_p1_c_04_erupt_surface");
        }

        switch (s.Phase)
        {
            case Act.Omen:
                if (!_p1ShotCMothership && s.Tick >= 145 && s.Tick <= 190)
                {
                    _p1ShotCMothership = true;
                    Guard.RequestStill("duo_p1_c_01_mothership");
                }
                if (!_p1ShotCTurrets && s.Tick >= 550 && s.Tick <= 590)
                {
                    _p1ShotCTurrets = true;
                    Guard.RequestStill("duo_p1_c_02_turrets");
                }
                break;

            case Act.Siege:
                if (_c.SiegeTicks >= 30 && _c.SiegeTicks % 14 == 0)
                {
                    var mobs = FrontHelpers.FindSiegeFormationNpcs(anchor);
                    bool holdLast = !_p1ShotCErupt && _c.SiegeTicks < 360;
                    int killCount = holdLast ? Math.Max(0, mobs.Count - 1) : mobs.Count;
                    for (int i = 0; i < killCount; i++)
                        FrontHelpers.LegalStrikeNpc(Me, mobs[i]);
                }
                break;

            case Act.Descent:
                if (!_p1ShotCDescent && s.Tick >= 216 && s.Tick <= 232)
                {
                    _p1ShotCDescent = true;
                    Guard.RequestStill("duo_p1_c_05_descent_breach");
                }
                if (!_p1MechSynced && s.Tick >= 285)
                {
                    _p1MechSynced = true;
                    Me.selectedItem = 1;
                    SyncClientEquipmentAndControls();
                }
                if (!_p1MechReqDescent && s.Tick >= 305)
                {
                    _p1MechReqDescent = true;
                    bool called = FrontHelpers.TriggerTokenRightClick(Me, 1, "BroodFang", out string detail);
                    Guard.Log("duo_p1_mech_request_descent", new { called, detail });
                }
                if (FrontHelpers.IsKnightMounted(Me, _imperialKnightMountType))
                    _p1MechMounted = true;
                break;

            case Act.Duel:
                bool mounted = FrontHelpers.IsKnightMounted(Me, _imperialKnightMountType);
                if (mounted) _p1MechMounted = true;
                NPC boss = FrontHelpers.FindBossNpc(s, "HiveTyrant", out _);

                // Wait past 54-tick drop pod descent before any Duel fallback request
                if (!_p1MechMounted && !_p1MechReqDuel && _c.DuelTicks == 55)
                {
                    Me.selectedItem = 1;
                    SyncClientEquipmentAndControls();
                }
                if (!_p1MechMounted && !_p1MechReqDuel && _c.DuelTicks == 70)
                {
                    _p1MechReqDuel = true;
                    bool called = FrontHelpers.TriggerTokenRightClick(Me, 1, "BroodFang", out string detail);
                    Guard.Log("duo_p1_mech_request_duel", new { called, detail });
                }

                if (_p1MechMounted && mounted && boss != null && !_p1ShotCMechTyrant && _c.DuelTicks >= 30)
                {
                    _p1ShotCMechTyrant = true;
                    _p1MechStillTick = _c.DuelTicks;
                    Guard.RequestStill("duo_p1_c_06_mech_tyrant");
                }

                // Eject via real vanilla mount key (2-tick pulse) so server processes eject authoritatively
                if (_p1MechMounted && !_p1MechEjectRequested && ((_p1MechStillTick >= 0 && _c.DuelTicks >= _p1MechStillTick + 20) || _c.DuelTicks >= 190))
                {
                    _p1MechEjectRequested = true;
                    _ctrlMount = true;
                    Guard.Log("duo_p1_mech_eject_key", new { duelTicks = _c.DuelTicks });
                }
                else if (_p1MechEjectRequested && !_p1MechEjected)
                {
                    if (!mounted)
                    {
                        _p1MechEjected = true;
                        _p1MechEjectDoneTick = _c.DuelTicks;
                        Guard.Log("duo_p1_mech_ejected", new { duelTicks = _c.DuelTicks });
                    }
                    else if (_c.DuelTicks % 20 is 0 or 1)
                    {
                        _ctrlMount = true;
                    }
                }

                if (_p1MechEjected && !_p1MechSecondSynced && _c.DuelTicks >= _p1MechEjectDoneTick + 20)
                {
                    _p1MechSecondSynced = true;
                    Me.selectedItem = 1;
                    SyncClientEquipmentAndControls();
                }

                // Valid second BroodFang RMB after eject & OrderLimit.Delay(16): must receive Chapters.Spent (not Support.Refit)
                if (_p1MechEjected && !_p1MechSecondTested && _c.DuelTicks >= _p1MechEjectDoneTick + 36)
                {
                    _p1MechSecondTested = true;
                    _p1MechSecondTick = _c.DuelTicks;
                    _p1SecondWindowActive = true;
                    _p1SecondSawSpent = false;
                    _p1SecondSawRefit = false;
                    bool called = FrontHelpers.TriggerTokenRightClick(Me, 1, "BroodFang", out string detail);
                    Guard.Log("duo_p1_mech_second_attempt", new { called, detail, mountedBefore = mounted });
                }

                if (_p1MechSecondTested && _c.DuelTicks == _p1MechSecondTick + 45)
                {
                    _p1SecondWindowActive = false;
                    _p1MechSecondBlocked = !mounted && _p1SecondSawSpent && !_p1SecondSawRefit;
                    Guard.Log("duo_p1_mech_second_result", new
                    {
                        mountedAfter = mounted,
                        sawSpent = _p1SecondSawSpent,
                        sawRefit = _p1SecondSawRefit,
                        blockedByLoanQuota = _p1MechSecondBlocked
                    });
                }

                // Keep P1 >= 150px left of anchor before killing HiveTyrant so BroodMortar stays cleanly on ground
                bool readyToKill = (_p1MechSecondTested && _c.DuelTicks >= _p1MechSecondTick + 50) || _c.DuelTicks >= 420;
                if (readyToKill)
                {
                    float targetX = anchor.X - 180f;
                    WalkTowardX(targetX, 18f);
                    bool clear = MathF.Abs(Me.Center.X - anchor.X) >= 130f || _c.DuelTicks >= _p1MechSecondTick + 95;
                    if (clear && boss != null && _c.DuelTicks % 12 == 0)
                        FrontHelpers.LegalStrikeNpc(Me, boss);
                }
                break;

            case Act.Won:
                if (!_p1ShotCWon && s.Tick >= 45)
                {
                    _p1ShotCWon = true;
                    Guard.RequestStill("duo_p1_c_07_won");
                }
                break;
        }
    }

    // ==================== P2 CHAPTER C ====================
    private void TickP2ChapterC(int t, ChapterScene s, Vector2 anchor)
    {
        if (s.Story != Chapter.Brood) return;
        bool deploy = s.Phase == Act.Descent && s.Tick >= 100 && !_p2KeyPressed;
        if (deploy)
        {
            _p2NoFang = !Me.HasItem(_broodFangType);
            _p2KeyPressed = true;
            Me.selectedItem = 2;
            Me.mouseInterface = false;
            Main.playerInventory = Main.mapFullscreen = false;
            Guard.Log("duo_p2_V", new { noFang = _p2NoFang, phase = s.Phase.ToString(), s.Tick });
        }
        FrontHelpers.KnightKey(deploy);
        if (_p2KeyPressed && FrontHelpers.IsKnightMounted(Me, _imperialKnightMountType))
            _p2MountedOnKey = true;

        foreach (Player other in Main.ActivePlayers)
        {
            if (other.whoAmI == Me.whoAmI) continue;
            if (FrontHelpers.IsKnightMounted(other, _imperialKnightMountType))
                _p2SawP1Mech = true;
            if (ChapterWorld.World.HasUsedLoan(Me) && ChapterWorld.World.HasUsedLoan(other))
                _p2SawBothQuotas = true;
        }

        // Stay cleanly clear of C center (+240px right of C center = _basePos + 120) so BroodMortar stays on ground
        WalkTowardX(_basePos.X + 120f, 18f);

        switch (s.Phase)
        {
            case Act.Omen:
                if (!_p2CMutexSynced && s.Tick >= 155)
                {
                    _p2CMutexSynced = true;
                    Me.selectedItem = 0; // ShiftingEye
                    SyncClientEquipmentAndControls();
                }
                if (!_p2CMutexTested && s.Tick >= 180)
                {
                    _p2CMutexTested = true;
                    FrontHelpers.TriggerTokenRightClick(Me, 0, "ShiftingEye", out string detail);
                    FrontHelpers.RunWh40kCommand(Me, "stop", out var stopReplies);
                    Guard.Log("duo_p2_mutex_and_stop_attempt", new { detail, stopReplies });
                }
                if (_p2CMutexTested && s.Tick >= 210)
                {
                    _p2CMutexBlocked = s.Story == Chapter.Brood && s.Phase == Act.Omen;
                    _p2StopBlocked = s.Story == Chapter.Brood && s.Phase != Act.Idle;
                }
                if (!_p2ShotCOmen && s.Tick >= 220 && s.Tick <= 265)
                {
                    _p2ShotCOmen = true;
                    Guard.RequestStill("duo_p2_c_01_omen");
                }
                break;

            case Act.Siege:
                if (!_p2ShotCSiege && _c.SiegeTicks >= 35)
                {
                    _p2ShotCSiege = true;
                    Guard.RequestStill("duo_p2_c_02_siege");
                }
                break;

            case Act.Duel:
                if (!_p2ShotCDuel && _c.SawBoss && (_p2SawP1Mech || _c.DuelTicks >= 95))
                {
                    _p2ShotCDuel = true;
                    Guard.RequestStill("duo_p2_c_03_duel");
                }
                break;

            case Act.Won:
                if (!_p2ShotCWon && s.Tick >= 45)
                {
                    _p2ShotCWon = true;
                    Guard.RequestStill("duo_p2_c_04_won");
                }
                break;
        }
    }

    // ==================== P1 CHAPTER A ====================
    private void TickP1ChapterA(ChapterScene s, Vector2 anchor)
    {
        if (_postCIdleTicks == 10)
        {
            Me.selectedItem = 2; // Empty-handed during transition
            SyncClientEquipmentAndControls();
        }

        if (!_a.SawStory)
        {
            WalkTowardX(_basePos.X - 300f, 18f);
            return;
        }
        if (s.Story != Chapter.Vigil) return;

        switch (s.Phase)
        {
            case Act.Omen:
                WalkTowardX(anchor.X - 420f, 18f);
                if (!_p1AMutexSynced && s.Tick >= 155)
                {
                    _p1AMutexSynced = true;
                    Me.selectedItem = 1; // BroodFang
                    SyncClientEquipmentAndControls();
                }
                if (!_p1AMutexTested && s.Tick >= 180)
                {
                    _p1AMutexTested = true;
                    FrontHelpers.TriggerTokenRightClick(Me, 1, "BroodFang", out string detail);
                    Guard.Log("duo_p1_a_mutex_attempt", new { detail });
                }
                if (_p1AMutexTested && s.Tick >= 210)
                {
                    _p1AMutexBlocked = s.Story == Chapter.Vigil && s.Phase == Act.Omen;
                }
                if (!_p1ShotAEye && s.Tick >= 280 && s.Tick <= 335)
                {
                    _p1ShotAEye = true;
                    Guard.RequestStill("duo_p1_a_01_eye");
                }
                if (!_p1ShotABell && s.Tick >= 448 && s.Tick <= 520)
                {
                    _p1ShotABell = true;
                    Guard.RequestStill("duo_p1_a_02_belltower");
                }
                break;

            case Act.Siege:
                WalkTowardX(anchor.X - 420f, 18f);
                if (_a.SiegeTicks >= 24 && _a.SiegeTicks % 10 == 0)
                {
                    foreach (NPC n in FrontHelpers.FindSiegeFormationNpcs(anchor))
                        FrontHelpers.LegalStrikeNpc(Me, n);
                }
                break;

            case Act.Descent:
                WalkTowardX(anchor.X - 420f, 18f);
                break;

            case Act.Duel:
                if (_aBreachSeen && !_p1ShotABreach)
                {
                    _p1ShotABreach = true;
                    Guard.RequestStill("duo_p1_a_03_breach");
                }

                if (!_aBreachSeen && _a.DuelTicks < 2400)
                {
                    TickClientADuelMirrorLure(s, anchor, idleWingX: anchor.X - 420f);
                }
                else
                {
                    // Stay clearly away from both aAnchor (VigilPrism drop) and cAnchor (BroodMortar) before killing LordOfChange
                    WalkTowardX(anchor.X - 420f, 20f);
                    bool clear = MathF.Abs(Me.Center.X - anchor.X) >= 150f || _a.DuelTicks >= _aBreachTickMark + 75;
                    bool readyToKill = (_aBreachSeen && _a.DuelTicks >= _aBreachTickMark + 22 && clear) || _a.DuelTicks >= 2400;
                    if (readyToKill && _a.DuelTicks % 10 == 0)
                    {
                        NPC boss = FrontHelpers.FindBossNpc(s, "LordOfChange", out _);
                        if (boss != null) FrontHelpers.LegalStrikeNpc(Me, boss);
                    }
                }
                break;

            case Act.Won:
                WalkTowardX(anchor.X - 420f, 20f);
                if (!_p1ShotAWon && s.Tick >= 45)
                {
                    _p1ShotAWon = true;
                    Guard.RequestStill("duo_p1_a_04_won");
                }
                break;
        }
    }

    // ==================== P2 CHAPTER A ====================
    private void TickP2ChapterA(ChapterScene s, Vector2 anchor)
    {
        if (!_a.SawStory)
        {
            WalkTowardX(_basePos.X + 120f, 18f);

            if (_postCIdleTicks == 20)
            {
                Me.selectedItem = 0; // ShiftingEye
                SyncClientEquipmentAndControls();
            }
            if (_postCIdleTicks == 45 && !_p2TriggeredA)
            {
                _p2TriggeredA = true;
                _p2DayStartA = Main.dayTime;
                bool called = FrontHelpers.TriggerTokenRightClick(Me, 0, "ShiftingEye", out string detail);
                Guard.Log("duo_p2_trigger_a", new { called, detail, dayTime = Main.dayTime, time = Main.time, postCIdleTicks = _postCIdleTicks });
            }
            if (_p2TriggeredA && !_a.SawStory && _postCIdleTicks > 45 && _postCIdleTicks <= 420 &&
                (_postCIdleTicks - 45) % 75 == 0 && _p2TriggerARetries < 4)
            {
                _p2TriggerARetries++;
                Me.selectedItem = 0;
                SyncClientEquipmentAndControls();
                bool called = FrontHelpers.TriggerTokenRightClick(Me, 0, "ShiftingEye", out string detail);
                Guard.Log("duo_p2_trigger_a_retry", new { retry = _p2TriggerARetries, called, detail });
            }
            return;
        }

        if (s.Story != Chapter.Vigil) return;

        switch (s.Phase)
        {
            case Act.Omen:
                WalkTowardX(anchor.X + 200f, 18f);
                if (!_p2ShotAOmen && s.Tick >= 448 && s.Tick <= 520)
                {
                    _p2ShotAOmen = true;
                    Guard.RequestStill("duo_p2_a_01_omen");
                }
                break;

            case Act.Siege:
                WalkTowardX(anchor.X + 200f, 18f);
                if (!_p2ShotASiege && _a.SiegeTicks >= 30)
                {
                    _p2ShotASiege = true;
                    Guard.RequestStill("duo_p2_a_02_siege");
                }
                break;

            case Act.Descent:
                WalkTowardX(anchor.X + 200f, 18f);
                break;

            case Act.Duel:
                if (_aBreachSeen && !_p2ShotABreach)
                {
                    _p2ShotABreach = true;
                    Guard.RequestStill("duo_p2_a_03_breach");
                }

                if (!_aBreachSeen && _a.DuelTicks < 2400)
                {
                    TickClientADuelMirrorLure(s, anchor, idleWingX: anchor.X + 200f);
                }
                else
                {
                    // Stay >= 180px right of aAnchor so VigilPrism stays undisturbed on ground
                    WalkTowardX(anchor.X + 200f, 20f);
                }
                break;

            case Act.Won:
                WalkTowardX(anchor.X + 200f, 20f);
                if (!_p2ShotAWon && s.Tick >= 45)
                {
                    _p2ShotAWon = true;
                    Guard.RequestStill("duo_p2_a_04_won");
                }
                break;
        }
    }

    // Shared real-input MirrorShard lure & evade driven by public ChapterWorld.GazeTarget.
    // Whoever GazeTarget selects moves under the nearest MirrorShard during GazeTick 1..72,
    // holds briefly into the lock window (73..77), then rapidly strafes away before beam at 121.
    private void TickClientADuelMirrorLure(ChapterScene s, Vector2 anchor, float idleWingX)
    {
        int gazeTarget = ChapterApi.GazeTarget;
        bool isMyGaze = s.GazeTick is > 0 and < 121 && gazeTarget == Me.whoAmI;

        if (s.GazeTick == 0)
        {
            _aLockedShardWho = -1;
            _aChaseSteps = 0;
            _aAlignedAtLock = false;
            _aEvading = false;
            WalkTowardX(idleWingX, 20f);
            return;
        }

        if (!isMyGaze && !_aEvading)
        {
            WalkTowardX(idleWingX, 20f);
            return;
        }

        NPC shard = PickBestMirrorShardForMe(anchor);
        if (shard == null)
        {
            WalkTowardX(idleWingX, 20f);
            return;
        }

        _aShardSeen = true;
        float shardX = Math.Clamp(shard.Center.X, _basePos.X - 1100f, _basePos.X + 1100f);
        float dx = shardX - Me.Center.X;
        float absDx = MathF.Abs(dx);

        if (s.GazeTick <= 72)
        {
            _aAlignedAtLock = false;
            _aEvading = false;
            _aChaseSteps++;
            if (absDx > 10f)
            {
                bool dashGap = absDx > 75f && _aChaseSteps == 2;
                if (!dashGap)
                {
                    _ctrlMoveRight = dx > 0f;
                    _ctrlMoveLeft = dx < 0f;
                }
            }
            else if (MathF.Abs(Me.velocity.X) > 3.2f)
            {
                // Brief counter-input brake via real controls (no direct velocity mutation)
                _ctrlMoveRight = Me.velocity.X < 0f;
                _ctrlMoveLeft = Me.velocity.X > 0f;
            }
        }
        else if (s.GazeTick is >= 73 and <= 120)
        {
            if (!_aAlignedAtLock)
            {
                _aAlignedAtLock = true;
                _aEvadeDir = shardX >= anchor.X ? -1 : 1;
                if (_aLastLoggedGazeCycle != _a.DuelTicks / 180)
                {
                    _aLastLoggedGazeCycle = _a.DuelTicks / 180;
                    Guard.Log("duo_a_gaze_locked_on_shard", new
                    {
                        whoAmI = Me.whoAmI,
                        gazeTarget,
                        gazeTick = s.GazeTick,
                        shardX = MathF.Round(shardX, 1),
                        playerX = MathF.Round(Me.Center.X, 1),
                        focusX = MathF.Round(s.Focus.X, 1),
                        evadeDir = _aEvadeDir
                    });
                }
            }

            if (s.GazeTick >= 78)
            {
                _aEvading = true;
                DriveRapidStrafe(_aEvadeDir, s.GazeTick - 78);
            }
            else if (absDx > 10f)
            {
                _ctrlMoveRight = dx > 0f;
                _ctrlMoveLeft = dx < 0f;
            }
        }
        else if (_aEvading && s.GazeTick <= 135)
        {
            DriveRapidStrafe(_aEvadeDir, s.GazeTick - 78);
        }
        else
        {
            _aEvading = false;
        }
    }

    private void WalkTowardX(float targetX, float tolerance)
    {
        float dx = targetX - Me.Center.X;
        if (MathF.Abs(dx) > tolerance)
        {
            _ctrlMoveRight = dx > 0f;
            _ctrlMoveLeft = dx < 0f;
        }
    }

    private void DriveRapidStrafe(int dir, int step)
    {
        bool tap = step != 1;
        _ctrlMoveRight = dir > 0 && tap;
        _ctrlMoveLeft = dir < 0 && tap;
    }

    private NPC PickBestMirrorShardForMe(Vector2 anchor)
    {
        if (_aLockedShardWho >= 0 && _aLockedShardWho < Main.maxNPCs)
        {
            NPC existing = Main.npc[_aLockedShardWho];
            if (existing.active && existing.ModNPC?.Name == "MirrorShard")
                return existing;
            _aLockedShardWho = -1;
        }

        NPC best = null;
        float bestDist = float.MaxValue;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC?.Name != "MirrorShard") continue;
            if (MathF.Abs(n.Center.X - anchor.X) > 950f) continue;
            float d = MathF.Abs(n.Center.X - Me.Center.X);
            if (d < bestDist)
            {
                bestDist = d;
                best = n;
            }
        }
        if (best != null) _aLockedShardWho = best.whoAmI;
        return best;
    }

    private void FinishClient(bool passed, string reason)
    {
        if (_exiting) return;
        _exiting = true;
        byte vic = ChapterApi.GetWorldInstance() != null ? ChapterApi.Victories : (byte)0;
        bool cDescentOk = _c.AuthoritativeDescentTicks == 360;
        bool aDescentOk = _a.AuthoritativeDescentTicks == 360;

        if (Guard.IsDuoP1)
        {
            // Chapter C checks
            Guard.RecordCheck("duo_p1_mp_cmd_guard", _p1MpCmdBlocked, $"mpCommandsBlocked={_p1MpCmdBlocked}");
            Guard.RecordCheck("duo_p1_chapter_c_lifecycle",
                _p1DayStartC && _c.FullLifecycleOk,
                $"dayStart={_p1DayStartC}, brood={_c.SawStory}, practiceFalse={_c.SawPracticeFalse}, phases=O:{_c.SawOmen}/S:{_c.SawSiege}/D:{_c.SawDescent}/Du:{_c.SawDuel}/W:{_c.SawWon}/Idle:{_c.SawIdleAfterWon}, siegeKills={_c.MaxSiegeKills}/{_c.SiegeQuota}");
            Guard.RecordCheck("duo_p1_c_descent_360", cDescentOk,
                $"authDescent={_c.AuthoritativeDescentTicks} (exact 360 required; startAge={_c.DescentStartAge}, duelAge={_c.DuelStartAge}; diag localFrames={_c.DescentLocalFrames})");
            Guard.RecordCheck("duo_p1_c_boss_hive_tyrant", _c.SawBoss && _c.BossIndexMatched,
                $"bossSeen={_c.SawBoss}, bossIndexMatched={_c.BossIndexMatched}");
            Guard.RecordCheck("duo_p1_c_mech_borrow_once",
                _p1MechMounted && _p1MechEjected && _p1MechSecondTested && _p1MechSecondBlocked,
                $"mounted={_p1MechMounted}, ejected={_p1MechEjected}, sawSpent={_p1SecondSawSpent}, sawRefit={_p1SecondSawRefit}, blockedByLoanQuota={_p1MechSecondBlocked}");
            Guard.RecordCheck("duo_p1_c_victory_and_mortar",
                _cVictoryBitSeen && _cVictoriesSnapshot == 0x02 && _cMortarAuditCaptured && _cMortarAudit.ExactOneNew,
                $"cVictories=0x{_cVictoriesSnapshot:X2}, reward=BroodMortar, {_cMortarAudit.Format()}");
            Guard.RecordCheck("duo_p1_c_stills",
                _p1ShotCMothership && _p1ShotCTurrets && _p1ShotCDescent && _p1ShotCMechTyrant && _p1ShotCWon,
                $"mothership={_p1ShotCMothership}, turrets={_p1ShotCTurrets}, burrow={_p1ShotCBurrow}, erupt={_p1ShotCErupt}, descent={_p1ShotCDescent}, mechTyrant={_p1ShotCMechTyrant}, won={_p1ShotCWon}");

            // Chapter A checks
            Guard.RecordCheck("duo_p1_chapter_a_lifecycle",
                _a.FullLifecycleOk && _p1AMutexTested && _p1AMutexBlocked,
                $"vigil={_a.SawStory}, practiceFalse={_a.SawPracticeFalse}, mutexTested={_p1AMutexTested}, mutexBlocked={_p1AMutexBlocked}, phases=O:{_a.SawOmen}/S:{_a.SawSiege}/D:{_a.SawDescent}/Du:{_a.SawDuel}/W:{_a.SawWon}/Idle:{_a.SawIdleAfterWon}, siegeKills={_a.MaxSiegeKills}/{_a.SiegeQuota}");
            Guard.RecordCheck("duo_p1_a_descent_360", aDescentOk,
                $"authDescent={_a.AuthoritativeDescentTicks} (exact 360 required; startAge={_a.DescentStartAge}, duelAge={_a.DuelStartAge}; diag localFrames={_a.DescentLocalFrames})");
            Guard.RecordCheck("duo_p1_a_boss_lord_of_change", _a.SawBoss && _a.BossIndexMatched,
                $"bossSeen={_a.SawBoss}, bossIndexMatched={_a.BossIndexMatched}");
            Guard.RecordCheck("duo_p1_a_gaze_and_breach",
                _aSawGazeIdleMinusOne && _aSeenGazeTargets.Count > 0 && !_aGazeInvalidDuringTrack && _aBreachSeen && _aBreachMax > 0,
                $"gazeIdleMinusOne={_aSawGazeIdleMinusOne}, gazeTargets=[{string.Join(",", _aSeenGazeTargets.OrderBy(x => x))}], invalidTrack={_aGazeInvalidDuringTrack}, shardSeen={_aShardSeen}, breachSeen={_aBreachSeen}, breachMax={_aBreachMax}");
            Guard.RecordCheck("duo_p1_a_victory_and_prism_ground",
                _aVictoryBitSeen && vic == 0x03 && _aPrismAppearedOnGround && _aPrismAuditCaptured && _aPrismAudit.ExactOneNew,
                $"finalVictories=0x{vic:X2}, bitA={ChapterApi.HasVictoryA(vic)}, bitC={ChapterApi.HasVictoryC(vic)}, reward=VigilPrism, {_aPrismAudit.Format()}");
            Guard.RecordCheck("duo_p1_a_stills",
                _p1ShotAEye && _p1ShotABell && _p1ShotABreach && _p1ShotAWon,
                $"eye={_p1ShotAEye}, belltower={_p1ShotABell}, breach={_p1ShotABreach}, won={_p1ShotAWon}");
        }
        else
        {
            // Chapter C checks (P2)
            Guard.RecordCheck("duo_p2_same_chapter_c_sync",
                _c.FullLifecycleOk,
                $"brood={_c.SawStory}, practiceFalse={_c.SawPracticeFalse}, center=({_c.SeenCenter.X:0.0},{_c.SeenCenter.Y:0.0}), phases=O:{_c.SawOmen}/S:{_c.SawSiege}/D:{_c.SawDescent}/Du:{_c.SawDuel}/W:{_c.SawWon}/Idle:{_c.SawIdleAfterWon}");
            Guard.RecordCheck("duo_p2_c_descent_360", cDescentOk,
                $"authDescent={_c.AuthoritativeDescentTicks} (exact 360 required; startAge={_c.DescentStartAge}, duelAge={_c.DuelStartAge}; diag localFrames={_c.DescentLocalFrames})");
            Guard.RecordCheck("duo_p2_busy_mutex_and_stop_guard",
                _p2CMutexTested && _p2CMutexBlocked && _p2StopBlocked,
                $"tested={_p2CMutexTested}, mutexBlocked={_p2CMutexBlocked}, stopBlocked={_p2StopBlocked}");
            Guard.RecordCheck("duo_p2_c_key_without_fang",
                _p2NoFang && _p2KeyPressed && _p2MountedOnKey && _p2SawBothQuotas && !ChapterWorld.World.HasUsedLoan(Me),
                $"noFang={_p2NoFang}, V={_p2KeyPressed}, mounted={_p2MountedOnKey}, sawBothQuotas={_p2SawBothQuotas}, after={ChapterWorld.World.HasUsedLoan(Me)}");
            Guard.RecordCheck("duo_p2_c_boss_and_remote_mech",
                _c.SawBoss && _p2SawP1Mech,
                $"bossSeen={_c.SawBoss}, bossIndexMatched={_c.BossIndexMatched}, sawP1KnightMount={_p2SawP1Mech}");
            Guard.RecordCheck("duo_p2_c_victory_sync",
                _cVictoryBitSeen && _cVictoriesSnapshot == 0x02 && _cMortarAuditCaptured && _cMortarAudit.ExactOneNew,
                $"cVictories=0x{_cVictoriesSnapshot:X2}, reward=BroodMortar, {_cMortarAudit.Format()}");
            Guard.RecordCheck("duo_p2_c_stills",
                _p2ShotCOmen && _p2ShotCSiege && _p2ShotCDuel && _p2ShotCWon,
                $"omen={_p2ShotCOmen}, siege={_p2ShotCSiege}, duel={_p2ShotCDuel}, won={_p2ShotCWon}");

            // Chapter A checks (P2)
            Guard.RecordCheck("duo_p2_chapter_a_lifecycle",
                _p2DayStartA && !_p2ASawCooldownMsg && _p2TriggerARetries == 0 && _a.FullLifecycleOk,
                $"dayStart={_p2DayStartA}, noCooldown={!_p2ASawCooldownMsg}, retries={_p2TriggerARetries}, vigil={_a.SawStory}, practiceFalse={_a.SawPracticeFalse}, center=({_a.SeenCenter.X:0.0},{_a.SeenCenter.Y:0.0}), phases=O:{_a.SawOmen}/S:{_a.SawSiege}/D:{_a.SawDescent}/Du:{_a.SawDuel}/W:{_a.SawWon}/Idle:{_a.SawIdleAfterWon}");
            Guard.RecordCheck("duo_p2_a_descent_360", aDescentOk,
                $"authDescent={_a.AuthoritativeDescentTicks} (exact 360 required; startAge={_a.DescentStartAge}, duelAge={_a.DuelStartAge}; diag localFrames={_a.DescentLocalFrames})");
            Guard.RecordCheck("duo_p2_a_boss_lord_of_change", _a.SawBoss && _a.BossIndexMatched,
                $"bossSeen={_a.SawBoss}, bossIndexMatched={_a.BossIndexMatched}");
            Guard.RecordCheck("duo_p2_a_gaze_and_breach",
                _aSawGazeIdleMinusOne && _aSeenGazeTargets.Count > 0 && !_aGazeInvalidDuringTrack && _aBreachSeen && _aBreachMax > 0,
                $"gazeIdleMinusOne={_aSawGazeIdleMinusOne}, gazeTargets=[{string.Join(",", _aSeenGazeTargets.OrderBy(x => x))}], invalidTrack={_aGazeInvalidDuringTrack}, shardSeen={_aShardSeen}, breachSeen={_aBreachSeen}, breachMax={_aBreachMax}");
            Guard.RecordCheck("duo_p2_a_victory_and_prism_ground",
                _aVictoryBitSeen && vic == 0x03 && _aPrismAppearedOnGround && _aPrismAuditCaptured && _aPrismAudit.ExactOneNew,
                $"finalVictories=0x{vic:X2}, bitA={ChapterApi.HasVictoryA(vic)}, bitC={ChapterApi.HasVictoryC(vic)}, reward=VigilPrism, {_aPrismAudit.Format()}");
            Guard.RecordCheck("duo_p2_a_stills",
                _p2ShotAOmen && _p2ShotASiege && _p2ShotABreach && _p2ShotAWon,
                $"omen={_p2ShotAOmen}, siege={_p2ShotASiege}, breach={_p2ShotABreach}, won={_p2ShotAWon}");
        }

        Guard.WriteResult(passed, reason, new
        {
            ticks = _tick,
            whoAmI = Me.whoAmI,
            lang = Language.ActiveCulture.Name,
            expectedLang = Guard.ExpectedLang,
            cStory = _c.SawStory ? "Brood" : "None",
            cCenter = new[] { MathF.Round(_c.SeenCenter.X, 1), MathF.Round(_c.SeenCenter.Y, 1) },
            cAuthDescent = _c.AuthoritativeDescentTicks,
            cLocalDescentFrames = _c.DescentLocalFrames,
            cVictories = $"0x{_cVictoriesSnapshot:X2}",
            cTrophyTotalNew = _cMortarAuditCaptured ? _cMortarAudit.TotalNew : 0,
            cTrophyGroundDelta = _cMortarAuditCaptured ? _cMortarAudit.GroundDelta : 0,
            cPhases = _c.DescribePhases(),
            aStory = _a.SawStory ? "Vigil" : "None",
            aCenter = new[] { MathF.Round(_a.SeenCenter.X, 1), MathF.Round(_a.SeenCenter.Y, 1) },
            aAuthDescent = _a.AuthoritativeDescentTicks,
            aLocalDescentFrames = _a.DescentLocalFrames,
            aGazeTargets = _aSeenGazeTargets.OrderBy(x => x).ToArray(),
            aBreachMax = _aBreachMax,
            aTrophyTotalNew = _aPrismAuditCaptured ? _aPrismAudit.TotalNew : 0,
            aTrophySpawnedOnce = _aPrismAppearedOnGround,
            aTrophyGroundDelta = _aPrismAuditCaptured ? _aPrismAudit.GroundDelta : 0,
            aPhases = _a.DescribePhases(),
            victories = $"0x{vic:X2}"
        });
        WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() => Main.instance.Exit()));
    }

    internal void ApplyControls(Player player)
    {
        if (!Active || Guard.IsDuoHost || player.whoAmI != Main.myPlayer) return;
        var cursor = _aimWorld - Main.screenPosition;
        int mx = Math.Clamp((int)cursor.X, 4, Main.screenWidth - 5);
        int my = Math.Clamp((int)cursor.Y, 4, Main.screenHeight - 5);
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;
        player.controlLeft = _ctrlMoveLeft;
        player.controlRight = _ctrlMoveRight;
        player.controlJump = _ctrlJump;
        player.controlMount = _ctrlMount;
        player.controlUseItem = false;
        player.controlUseTile = false;
        Main.mouseLeft = false;
        Main.mouseRight = false;
        player.releaseUseItem = true;
        Main.mouseRightRelease = true;
    }

    public override void ModifyScreenPosition()
    {
        if (Active && !Guard.IsDuoHost && _bothJoined)
            Main.screenPosition = _cameraTarget - new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if (Active && !Guard.IsDuoHost) matrix.Zoom = Vector2.One;
    }
}

public sealed class DuoSpawnTrace : GlobalNPC
{
    public override void OnSpawn(NPC npc, Terraria.DataStructures.IEntitySource source)
    {
        if (npc.boss && FrontGuard.Instance?.IsDuo == true)
            FrontGuard.Instance.Log("boss_spawn", new {
                name = npc.ModNPC?.Name, npc.lifeMax, source = source?.GetType().Name, source?.Context,
                chapter = ChapterApi.Scene.Story.ToString(), phase = ChapterApi.Scene.Phase.ToString()
            });
    }
}

public sealed class FrontPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        SingleFrontLab.Current?.ApplyControls(Player);
        DuoFrontLab.Current?.ApplyControls(Player);
    }

    public override void PlayerDisconnect()
    {
        DuoFrontLab.Current?.OnServerPlayerDisconnect(Player.whoAmI);
    }
}
