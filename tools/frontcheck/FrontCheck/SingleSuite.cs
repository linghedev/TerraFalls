using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;

namespace FrontCheck;

// Singleplayer automated verification for Three Fronts (1.2.0):
// 1. Public ChapterWorld API contract (World, Scene, Victories, GazeTarget) & registry check
// 2. Practice commands (/wh40k a, /wh40k stop, /wh40k c) -> debug cancel, busy mutex, zero Victories/rewards
// 3. Formal Chapter A (Vigil) in daytime via ShiftingEye RMB:
//    Omen (warmth/eye/belltower) -> Siege -> Descent (exact 360t) -> Duel (LordOfChange + GazeTarget +
//    MirrorShard Gaze 73..116 strafe -> Breach>0) -> Won (Victories bit 0 + exact 1 VigilPrism)
// 4. Formal Chapter C (Brood) immediately after A (no inter-chapter cooldown) via BroodFang RMB:
//    Omen (mothership/turrets) -> Siege (turrets/burrow/eruption) -> Descent (exact 360t, burst 216, mech loan) ->
//    Duel (ImperialKnight mount + HiveTyrant + real eject + valid 2nd BroodFang rejected by Chapters.Spent, not Refit) ->
//    Won (Victories 0x03 + exact 1 BroodMortar)
// 5. Terrain integrity audit (zero permanent tile changes) and daytime preservation after every run.
public sealed partial class SingleFrontLab : ModSystem
{
    internal static SingleFrontLab Current;
    private static FrontGuard Guard => FrontGuard.Instance;
    private static Player Pilot => Main.LocalPlayer;

    private bool _selected, _entered;
    private int _menuTicks, _tick;
    private string _stage = "init";
    private int _stageTick;
    private int _frozenTick, _beforeRetreatAge, _sawWithdrawal;
    private bool _wasFormal, _converted, _resumed, _leftPaused, _blockedInGod;

    private int _arenaX, _arenaY;
    private Vector2 _origin;
    private Vector2 _cameraTarget;
    private TileSnapshot _terrainBefore;

    // Controls applied in ModPlayer.SetControls
    private bool _ctrlMoveLeft, _ctrlMoveRight, _ctrlJump, _ctrlMount;
    private Vector2 _aimWorld;

    // Resolved public types
    private int _shiftingEyeType, _broodFangType, _vigilPrismType, _broodMortarType;
    private int _imperialKnightMountType = -1;

    // Practice A state
    private bool _pracAStarted, _pracAPracticeFlag, _pracAMutexOk, _pracAStopped;
    private TrophyBaseline _pracAPrismBase;

    // Practice C state
    private bool _pracCStarted, _pracCPracticeFlag, _pracCMutexOk;
    private bool _pracCSawOmen, _pracCSawSiege, _pracCSawDescent, _pracCSawDuel, _pracCSawWon;
    private TrophyBaseline _pracCMortarBase;
    private bool _pracCRewardSeen;

    // Formal Chapter A (Vigil) state
    private Act _aLastPhase = Act.Idle;
    private bool _aStarted, _aDaytimeStart, _aMutexTested, _aMutexOk;
    private bool _aSawOmen, _aSawSiege, _aSawDescent, _aSawDuel, _aSawWon;
    private int _aSiegeTicks, _aSiegeMaxKills, _aSiegeQuota;
    private int _aDescentFrames, _aDuelTicks;
    private bool _aHasDescentStart, _aHasDuelStart;
    private int _aDescentStartAge, _aDuelStartAge;
    private bool _aBossSeen, _aBossIndexMatched;
    private bool _aSawGazeIdleMinusOne, _aSawGazeTargetSelf, _aGazeInvalidDuringTrack;
    private int _aLockedShardWho = -1;
    private bool _aShardSeen, _aAlignedAtLock, _aEvading, _aBreachSeen, _aBreachStillRequested;
    private int _aEvadeDir, _aBreachTickMark, _aBreachMax, _aMaxGazeSeen;
    private float _aMinDistAtLock = float.MaxValue;
    private TrophyBaseline _aPrismBase;
    private TrophyAudit _aPrismAudit;
    private bool _aPrismAuditCaptured;
    private bool _aVictoryBitSeen;
    private bool _aWarmthShot, _aEyeShot, _aBellShot, _aWonShot;
    private int _aStartRetries;

    // Formal Chapter C (Brood) state
    private Act _cLastPhase = Act.Idle;
    private bool _cStarted, _cDaytimeStart, _cMutexTested, _cMutexOk, _cSawCooldownMsg;
    private bool _cSawOmen, _cSawSiege, _cSawDescent, _cSawDuel, _cSawWon;
    private int _cSiegeTicks, _cSiegeMaxKills, _cSiegeQuota;
    private int _cMaxLeftLife, _cMaxRightLife, _cMaxThreat;
    private bool _cSawBurrowTelegraph, _cSawEruptionBurst;
    private int _cMaxEruptionTick;
    private int _cDescentFrames, _cDuelTicks;
    private bool _cHasDescentStart, _cHasDuelStart;
    private int _cDescentStartAge, _cDuelStartAge;
    private bool _cBossSeen, _cBossIndexMatched;
    private bool _cMechRequestedInDescent, _cMechRequestedInDuel, _cMechMountedSeen;
    private int _cMechStillTick = -1;
    private bool _cMechEjectRequested, _cMechEjected, _cMechSecondTested, _cMechSecondBlocked;
    private bool _cMechSecondWindowActive, _cMechSecondSawSpent, _cMechSecondSawRefit;
    private int _cMechEjectDoneTick = -1, _cMechSecondTick = -1;
    private TrophyBaseline _cMortarBase;
    private TrophyAudit _cMortarAudit;
    private bool _cMortarAuditCaptured;
    private bool _cVictoryBitSeen;
    private bool _cMothershipShot, _cTurretShot, _cBurrowShot, _cEruptShot, _cDescentShot, _cMechTyrantShot, _cWonShot;
    private int _cStartRetries;

    internal bool Running => Guard?.IsSingle == true && _entered && !Main.gameMenu && !Guard.Done &&
                             Main.netMode == NetmodeID.SinglePlayer && Main.LocalPlayer.active;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal void OnChatMessage(string text)
    {
        if (!Running) return;
        if (Guard.IsCombat && _tick < 180)
            Guard.Log("combat_start_message", new { text });
        if (_stage == "formal_c" && !_cStarted && FrontHelpers.MatchesCooldownMessage(text))
        {
            _cSawCooldownMsg = true;
            Guard.Log("formal_c_cooldown_msg", new { text });
        }
        if (_stage == "formal_c" && _cMechSecondWindowActive)
        {
            if (FrontHelpers.MatchesLoanSpentMessage(text))
            {
                _cMechSecondSawSpent = true;
                Guard.Log("formal_c_mech_second_spent_msg", new { text });
            }
            if (FrontHelpers.MatchesRefitMessage(text))
            {
                _cMechSecondSawRefit = true;
                Guard.Log("formal_c_mech_second_refit_msg", new { text });
            }
        }
    }

    internal void OnMenuTick()
    {
        if (_selected || !Main.gameMenu) return;
        if (++_menuTicks >= 8 && Main.menuMode == 0)
        {
            _selected = true;
            string plrPath = Path.Combine(Main.SavePath, "Players", "Vanguard.plr");
            string wldPath = Path.Combine(Main.SavePath, "Worlds", "WrathField.wld");
            if (!File.Exists(plrPath)) throw new FileNotFoundException("Missing isolated player", plrPath);
            if (!File.Exists(wldPath)) throw new FileNotFoundException("Missing isolated world", wldPath);

            var pf = Player.GetFileData(plrPath, false);
            if (pf == null || pf.IsCloudSave) throw new InvalidOperationException("Invalid isolated player file");
            pf.SetAsActive();

            var wf = WorldFile.GetAllMetadata(wldPath, false);
            if (wf == null || wf.IsCloudSave || wf.Name != "WrathField")
                throw new InvalidOperationException("Invalid isolated world file");
            wf.SetAsActive();

            Guard.Log("single_launch", new { player = pf.Name, world = wf.Name });
            Main.menuMode = 10;
            WorldGen.playWorld();
        }
    }

    public override void OnWorldLoad()
    {
        if (Guard?.IsSingle != true || Main.netMode != NetmodeID.SinglePlayer) return;
        Main.autoSave = false;
        _entered = true;
        _tick = 0;
        SetStage("setup");
        Guard.Log("world_loaded", new { world = Main.worldName, lang = Language.ActiveCulture.Name });
    }

    private void SetStage(string next)
    {
        _stage = next;
        _stageTick = 0;
        ResetControls();
        FrontHelpers.ClearChatHistory();
        Guard.Log("stage", new { next, tick = _tick });
        WriteDiagnosticHeartbeat();
    }

    private void ResetControls()
    {
        _ctrlMoveLeft = _ctrlMoveRight = _ctrlJump = _ctrlMount = false;
        _aimWorld = _origin + new Vector2(0, -24);
    }

    private void ResetPlayerToOrigin(float dx = 0f)
    {
        Pilot.Bottom = _origin + new Vector2(dx, 0f);
        Pilot.fallStart = _arenaY;
        Pilot.velocity = Vector2.Zero;
        Pilot.ChangeDir(1);
    }

    private void WriteDiagnosticHeartbeat()
    {
        object sceneObj = null;
        byte victories = 0;
        try
        {
            if (ChapterApi.GetWorldInstance() != null)
            {
                sceneObj = ChapterApi.Describe(ChapterApi.Scene);
                victories = ChapterApi.Victories;
            }
        }
        catch { /* Contract may not be verified yet. */ }

        Guard.WriteHeartbeat(_stage, _tick, new
        {
            stageTick = _stageTick,
            dayTime = Main.dayTime,
            time = Math.Round(Main.time, 1),
            victories = $"0x{victories:X2}",
            scene = sceneObj,
            playerX = Pilot != null && Pilot.active ? MathF.Round(Pilot.Center.X, 1) : 0f,
            playerY = Pilot != null && Pilot.active ? MathF.Round(Pilot.Bottom.Y, 1) : 0f,
            knightMounted = FrontHelpers.IsKnightMounted(Pilot, _imperialKnightMountType),
            activeModNpcs = FrontHelpers.SummarizeActiveWarhammerNpcs(10)
        });
    }

    private void FailAndExit(string checkId, string reason)
    {
        Guard.RecordCheck(checkId, false, reason);
        Guard.RequestStill("fail_" + _stage, allowDuplicate: true);
        WriteDiagnosticHeartbeat();
        Guard.WriteResult(false, reason, new
        {
            stage = _stage,
            stageTick = _stageTick,
            tick = _tick
        });
        Main.instance.Exit();
    }

    public override void PreUpdatePlayers()
    {
        if (!Running) return;
        try
        {
            _tick++;
            _stageTick++;
            if (Guard.Mode == "single_reload")
            {
                // Observe the loaded save before the lab can build an arena, issue items or touch progress.
                if (_tick == 15)
                {
                    ChapterScene state = ChapterApi.Scene;
                    byte wins = ChapterApi.Victories;
                    Guard.RecordCheck("reload_both_world_victories", wins == 3,
                        $"victories=0x{wins:X2} after SaveAndQuit and a fresh tML process");
                    Guard.RecordCheck("reload_no_transient_scene",
                        state.Story == Chapter.None && state.Phase == Act.Idle && ChapterApi.GazeTarget == -1 && !Pilot.mount.Active,
                        $"scene={state.Story}/{state.Phase}, target={ChapterApi.GazeTarget}, mounted={Pilot.mount.Active}");
                    Guard.WriteResult(true, "Isolated cold reload complete", new { ticks = _tick });
                    Main.instance.Exit();
                }
                return;
            }
            Main.hasFocus = true;

            if (Guard.Mode == "outdoors")
            {
                TickOutdoors();
                return;
            }

            if (Guard.IsCombat)
            {
                TickCombat();
                return;
            }

            // Explicit test aid: keep probe pilot alive during positioning/screenshotting.
            Pilot.immune = true;
            Pilot.immuneTime = 4;
            Pilot.immuneNoBlink = true;
            Pilot.statLife = Pilot.statLifeMax2;
            Pilot.statMana = Pilot.statManaMax2;

            if (_tick % 120 == 0)
                WriteDiagnosticHeartbeat();

            if (_tick > 15000)
            {
                FailAndExit("single_global_timeout", $"Singleplayer suite timed out in stage '{_stage}' at tick {_tick}");
                return;
            }

            switch (_stage)
            {
                case "setup":
                    if (_stageTick == 10)
                        RunSetup();
                    break;
                case "safety":
                    TickSafety();
                    break;
                case "practice_a":
                    TickPracticeA();
                    break;
                case "practice_c":
                    TickPracticeC();
                    break;
                case "formal_a":
                    TickFormalA();
                    break;
                case "formal_c":
                    TickFormalC();
                    break;
                case "cleanup":
                    TickCleanup();
                    break;
            }
        }
        catch (Exception ex)
        {
            FailAndExit("single_exception", $"Unhandled exception in stage '{_stage}': {ex}");
        }
    }

    private void RunSetup()
    {
        Guard.RegisterTestAid("Player invulnerability (immune/immuneTime/full HP) during automated positioning and screenshot capture.");
        Guard.RegisterTestAid("Legal combat kill aid via vanilla Player.ApplyDamageToNPC on Siege formation NPCs and Duel bosses (never mutating chapter progress, Kills, or Victories).");
        Guard.RegisterTestAid("Clears vanilla chat monitor history (Main.chatMonitor.Clear) right before screenshot capture so accumulated test notices do not overlap HUD; never hides ChapterHud or gameplay UI.");

        _arenaX = Main.spawnTileX + 140;
        _arenaY = (int)Main.worldSurface - 32;
        _origin = new Vector2(_arenaX * 16 + 8, _arenaY * 16);
        _cameraTarget = _origin + new Vector2(0, -40);

        FrontHelpers.FlattenArena(_arenaX, _arenaY);
        FrontHelpers.SetDaytime();
        Main.mapStyle = 0;
        Main.GameZoomTarget = 1f;
        Main.hideUI = false;

        _terrainBefore = TileSnapshot.CaptureArena(_arenaX, _arenaY);

        if (Pilot.mount.Active) Pilot.mount.Dismount(Pilot);
        Pilot.ConsumedLifeCrystals = 15;
        Pilot.ConsumedManaCrystals = 9;
        Pilot.statLife = Pilot.statLifeMax = 400;
        Pilot.statMana = Pilot.statManaMax = 200;

        if (PublicLookup.TryItemType("AstartesHelmet", out int h) &&
            PublicLookup.TryItemType("AstartesBreastplate", out int b) &&
            PublicLookup.TryItemType("AstartesGreaves", out int g))
        {
            Pilot.armor[0] = new Item(h);
            Pilot.armor[1] = new Item(b);
            Pilot.armor[2] = new Item(g);
        }
        Pilot.armor[3] = new Item(ItemID.LightningBoots);

        bool contractOk = ChapterApi.VerifyContract(out string contractDetail);
        Guard.RecordCheck("chapter_world_contract", contractOk, contractDetail);
        if (!contractOk)
        {
            FailAndExit("chapter_world_contract_abort", "Cannot continue without ChapterWorld contract: " + contractDetail);
            return;
        }

        bool hasEye = PublicLookup.TryItemType("ShiftingEye", out _shiftingEyeType);
        bool hasFang = PublicLookup.TryItemType("BroodFang", out _broodFangType);
        bool hasPrism = PublicLookup.TryItemType("VigilPrism", out _vigilPrismType);
        bool hasMortar = PublicLookup.TryItemType("BroodMortar", out _broodMortarType);
        bool hasLoc = PublicLookup.TryNpcType("LordOfChange", out _);
        bool hasTyrant = PublicLookup.TryNpcType("HiveTyrant", out _);
        bool hasShard = PublicLookup.TryNpcType("MirrorShard", out _);
        bool hasKnightMount = PublicLookup.TryMountType("ImperialKnight", out _imperialKnightMountType);

        bool regOk = hasEye && hasFang && hasPrism && hasMortar && hasLoc && hasTyrant && hasShard && hasKnightMount;
        Guard.RecordCheck("frontcheck_registry", regOk,
            $"ShiftingEye={hasEye}, BroodFang={hasFang}, VigilPrism={hasPrism}, BroodMortar={hasMortar}, LordOfChange={hasLoc}, HiveTyrant={hasTyrant}, MirrorShard={hasShard}, ImperialKnight={hasKnightMount}");
        if (!regOk)
        {
            FailAndExit("frontcheck_registry_abort", "Required Three Fronts items, NPCs, or mounts missing from Warhammer40kMod");
            return;
        }

        bool langOk = FrontHelpers.VerifyLocalizedCulture(Guard.ExpectedLang, _broodFangType, out string langDetail);
        Guard.RecordCheck("single_language", langOk, langDetail);

        for (int i = 0; i < 58; i++) Pilot.inventory[i].TurnToAir();
        Pilot.inventory[0] = new Item(_shiftingEyeType);
        Pilot.inventory[1] = new Item(_broodFangType);
        Pilot.selectedItem = 2;
        ResetPlayerToOrigin();

        ChapterScene initial = ChapterApi.Scene;
        byte initialVic = ChapterApi.Victories;
        int initialGaze = ChapterApi.GazeTarget;
        Guard.RecordCheck("initial_clean_state",
            initial.Story == Chapter.None && initial.Phase == Act.Idle && initialVic == 0 && initialGaze == -1,
            $"story={initial.Story}, phase={initial.Phase}, victories=0x{initialVic:X2}, gazeTarget={initialGaze}, terrainSamples={_terrainBefore.SampleCount}");

        SetStage("safety");
    }

    // On a live character, verify debug conversion, withdrawal, closing
    // cleanup, and immediate reuse of the same arena, before either win.
    private void TickSafety()
    {
        int t = _stageTick;
        ChapterScene state = ChapterApi.Scene;
        if (t == 12)
        {
            ResetPlayerToOrigin();
            FrontHelpers.TriggerTokenRightClick(Pilot, 0, "ShiftingEye", out _);
        }
        if (t == 26)
        {
            _wasFormal = state is { Story: Chapter.Vigil, Practice: false, Phase: Act.Omen };
            FrontHelpers.RunWh40kCommand(Pilot, "god", out _);
        }
        if (t == 30)
        {
            _converted = state.Story == Chapter.Vigil && state.Practice;
            FrontHelpers.RunWh40kCommand(Pilot, "stop", out _);
        }
        if (t == 42)
            FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out _);
        if (t == 50)
        {
            _blockedInGod = state.Story == Chapter.None;
            FrontHelpers.RunWh40kCommand(Pilot, "god", out _);
            Guard.RecordCheck("formal_assist_downgrade", _wasFormal && _converted && _blockedInGod && ChapterApi.Victories == 0,
                $"beganFormal={_wasFormal}, practiceOnGod={_converted}, formalBlocked={_blockedInGod}, wins={ChapterApi.Victories}");
        }
        if (t == 70)
        {
            ResetPlayerToOrigin();
            FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out _);
        }
        if (t == 93) _frozenTick = state.Tick;
        if (t is >= 93 and < 159 || t is >= 185 and < 620)
        {
            // Straight displacement only in an isolated fixture. The event
            // clock, countdown and transitions are exclusively mod-owned.
            Pilot.Bottom = _origin + new Vector2(1820, -210);
            Pilot.velocity = Vector2.Zero;
            Pilot.fallStart = (int)Pilot.Bottom.Y / 16;
        }
        if (t == 159)
        {
            _leftPaused = state is { Story: Chapter.Brood, Practice: false, Phase: Act.Omen }
                && state.Tick == _frozenTick && _frozenTick > 0;
            ResetPlayerToOrigin();
        }
        if (t == 185)
        {
            _resumed = state.Tick > _frozenTick && state.Tick <= _frozenTick + 27;
            _beforeRetreatAge = state.Age;
        }
        if (_sawWithdrawal == 0 && state.Phase == Act.Lost)
        {
            _sawWithdrawal = t - 185;
            Guard.RecordCheck("away_pause_resume_timeout", _leftPaused && _resumed && _sawWithdrawal == 420 && state.Age == _beforeRetreatAge,
                $"paused={_leftPaused}, resumed={_resumed}, outside={_sawWithdrawal}, ageBefore={_beforeRetreatAge}, ageAfter={state.Age}");
        }
        if (t == 620) ResetPlayerToOrigin();
        if (t != 864) return;
        bool clean = _sawWithdrawal == 420 && state.Phase == Act.Idle && ChapterApi.Victories == 0 &&
            FrontHelpers.CountGroundItemStacks(_broodMortarType, _origin, out _) == 0 &&
            FrontHelpers.CountInventoryItem(Pilot, _broodMortarType) == 0 &&
            FrontHelpers.CountGroundItemStacks(_vigilPrismType, _origin, out _) == 0 &&
            FrontHelpers.CountInventoryItem(Pilot, _vigilPrismType) == 0;
        Guard.RecordCheck("away_lost_clean", clean, $"withdrawal={_sawWithdrawal}, state={state.Phase}, wins={ChapterApi.Victories}");
        if (!clean) { FailAndExit("safety_not_reset","Lost encounter did not release the arena cleanly"); return; }
        SetStage("practice_a");
    }

    // --- Stage 1: /wh40k a practice start, busy mutual exclusion, /wh40k stop cancel ---
    private void TickPracticeA()
    {
        ChapterScene s = ChapterApi.Scene;
        _cameraTarget = (s.Center != Vector2.Zero ? s.Center : _origin) + new Vector2(0, -40);

        if (_stageTick == 10)
        {
            ResetPlayerToOrigin();
            _pracAPrismBase = FrontHelpers.CaptureTrophyBaseline(_vigilPrismType, Pilot, checkAllPlayers: false);
            bool ok = FrontHelpers.RunWh40kCommand(Pilot, "a", out var replies);
            Guard.Log("cmd_wh40k_a", new { ok, replies });
        }
        else if (_stageTick is >= 12 and <= 45 && !_pracAStarted)
        {
            if (s.Story == Chapter.Vigil && s.Phase != Act.Idle)
            {
                _pracAStarted = true;
                _pracAPracticeFlag = s.Practice;
                Guard.Log("practice_a_started", ChapterApi.Describe(s));
            }
        }
        else if (_stageTick == 50)
        {
            if (!_pracAStarted)
            {
                Guard.RecordCheck("practice_a_and_stop", false,
                    $"/wh40k a failed to start Chapter.Vigil (scene={s.Story}/{s.Phase}, practice={s.Practice})");
                SetStage("practice_c");
                return;
            }
            FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out string rmbDetail);
            FrontHelpers.RunWh40kCommand(Pilot, "c", out var cReplies);
            Guard.Log("practice_a_mutex_attempt", new { rmbDetail, cReplies });
        }
        else if (_stageTick == 66)
        {
            _pracAMutexOk = s.Story == Chapter.Vigil && s.Phase != Act.Idle;
            bool ok = FrontHelpers.RunWh40kCommand(Pilot, "stop", out var replies);
            Guard.Log("cmd_wh40k_stop", new { ok, replies });
        }
        else if (_stageTick is >= 68 and <= 120)
        {
            if (s.Story == Chapter.None && s.Phase == Act.Idle)
                _pracAStopped = true;
        }

        if (_stageTick == 125)
        {
            byte vic = ChapterApi.Victories;
            TrophyAudit prismAudit = FrontHelpers.AuditTrophy(_pracAPrismBase, Pilot, _origin, checkAllPlayers: false);
            bool noPrism = prismAudit.TotalNew == 0;
            bool terrainOk = _terrainBefore.VerifyUnchanged(out int diffCount, out var diffs);
            bool ok = _pracAStarted && _pracAPracticeFlag && _pracAMutexOk && _pracAStopped && vic == 0 && noPrism && terrainOk;
            Guard.RecordCheck("practice_a_and_stop", ok,
                $"started={_pracAStarted}, practiceFlag={_pracAPracticeFlag}, mutexBlocked={_pracAMutexOk}, stopped={_pracAStopped}, victories=0x{vic:X2}, noReward={noPrism} ({prismAudit.Format()}), terrainDiffs={diffCount} [{string.Join("; ", diffs.Take(3))}]");
            SetStage("practice_c");
        }
    }

    // --- Stage 2: /wh40k c completed practice run must still record zero Victories & zero rewards ---
    private void TickPracticeC()
    {
        ChapterScene s = ChapterApi.Scene;
        Vector2 anchor = s.Center != Vector2.Zero ? s.Center : _origin;
        _cameraTarget = anchor + new Vector2(0, -40);

        if (_stageTick == 15)
        {
            ResetPlayerToOrigin();
            _pracCMortarBase = FrontHelpers.CaptureTrophyBaseline(_broodMortarType, Pilot, checkAllPlayers: false);
            bool ok = FrontHelpers.RunWh40kCommand(Pilot, "c", out var replies);
            Guard.Log("cmd_wh40k_c", new { ok, replies });
        }

        if (_stageTick > 15 && !_pracCStarted && s.Story == Chapter.Brood && s.Phase != Act.Idle)
        {
            _pracCStarted = true;
            _pracCPracticeFlag = s.Practice;
            Guard.Log("practice_c_started", ChapterApi.Describe(s));
        }

        if (_stageTick == 55 && _pracCStarted)
        {
            FrontHelpers.TriggerTokenRightClick(Pilot, 0, "ShiftingEye", out string rmbDetail);
            Guard.Log("practice_c_mutex_attempt", new { rmbDetail });
        }
        if (_stageTick == 70 && _pracCStarted)
        {
            _pracCMutexOk = s.Story == Chapter.Brood && s.Phase != Act.Idle;
        }

        if (_pracCStarted && s.Story == Chapter.Brood)
        {
            if (s.Phase == Act.Omen) _pracCSawOmen = true;
            if (s.Phase == Act.Siege)
            {
                _pracCSawSiege = true;
                if (_stageTick % 12 == 0)
                {
                    foreach (NPC n in FrontHelpers.FindSiegeFormationNpcs(anchor))
                        FrontHelpers.LegalStrikeNpc(Pilot, n);
                }
            }
            if (s.Phase == Act.Descent) _pracCSawDescent = true;
            if (s.Phase == Act.Duel)
            {
                _pracCSawDuel = true;
                if (_stageTick % 10 == 0)
                {
                    NPC boss = FrontHelpers.FindBossNpc(s, "HiveTyrant", out _);
                    if (boss != null) FrontHelpers.LegalStrikeNpc(Pilot, boss);
                }
            }
            if (s.Phase == Act.Won) _pracCSawWon = true;
        }

        if (_pracCStarted)
        {
            TrophyAudit mortarCheck = FrontHelpers.AuditTrophy(_pracCMortarBase, Pilot, anchor, checkAllPlayers: false);
            if (mortarCheck.TotalNew > 0) _pracCRewardSeen = true;
        }

        bool finished = _pracCSawWon && s.Story == Chapter.None && s.Phase == Act.Idle;
        if (finished || _stageTick > 2600)
        {
            if (!finished && s.Story != Chapter.None)
                FrontHelpers.RunWh40kCommand(Pilot, "stop", out _);

            byte vic = ChapterApi.Victories;
            bool terrainOk = _terrainBefore.VerifyUnchanged(out int diffCount, out var diffs);
            bool ok = _pracCStarted && _pracCPracticeFlag && _pracCMutexOk &&
                      _pracCSawOmen && _pracCSawSiege && _pracCSawDescent && _pracCSawDuel && _pracCSawWon &&
                      finished && vic == 0 && !_pracCRewardSeen && terrainOk;
            Guard.RecordCheck("practice_c_no_formal_record", ok,
                $"started={_pracCStarted}, practice={_pracCPracticeFlag}, mutex={_pracCMutexOk}, phases=O:{_pracCSawOmen}/S:{_pracCSawSiege}/D:{_pracCSawDescent}/Du:{_pracCSawDuel}/W:{_pracCSawWon}, idle={finished}, victories=0x{vic:X2}, rewardSeen={_pracCRewardSeen}, terrainDiffs={diffCount} [{string.Join("; ", diffs.Take(3))}]");
            SetStage("formal_a");
        }
    }

    // --- Stage 3: Formal Chapter A (Vigil) via ShiftingEye RMB in daytime ---
    private void TickFormalA()
    {
        ChapterScene s = ChapterApi.Scene;
        Vector2 anchor = s.Center != Vector2.Zero ? s.Center : _origin;

        if (_stageTick == 25)
        {
            FrontHelpers.SetDaytime();
            ResetPlayerToOrigin();
            _aPrismBase = FrontHelpers.CaptureTrophyBaseline(_vigilPrismType, Pilot, checkAllPlayers: false);
            _aDaytimeStart = Main.dayTime;
            bool called = FrontHelpers.TriggerTokenRightClick(Pilot, 0, "ShiftingEye", out string detail);
            Guard.Log("formal_a_trigger", new { called, detail, dayTime = Main.dayTime, time = Main.time, prePrism = _aPrismBase.PreTotal });
        }

        if (!_aStarted && _stageTick > 25 && _stageTick <= 450)
        {
            if (s.Story == Chapter.Vigil && s.Phase != Act.Idle)
            {
                _aStarted = true;
                _aLastPhase = s.Phase;
                Guard.Log("formal_a_started", ChapterApi.Describe(s));
            }
            else if (_stageTick % 60 == 25 && _aStartRetries < 6)
            {
                _aStartRetries++;
                bool called = FrontHelpers.TriggerTokenRightClick(Pilot, 0, "ShiftingEye", out string detail);
                Guard.Log("formal_a_trigger_retry", new { retry = _aStartRetries, called, detail });
            }
        }

        if (!_aStarted)
        {
            if (_stageTick > 460)
            {
                Guard.RecordCheck("formal_a_start", false,
                    $"ShiftingEye right-click in daytime did not start Chapter.Vigil (scene={s.Story}/{s.Phase}, retries={_aStartRetries})");
                SetStage("formal_c");
            }
            return;
        }

        if (s.Story == Chapter.Vigil && s.Phase != _aLastPhase)
        {
            Guard.Log("formal_a_phase", new { from = _aLastPhase.ToString(), to = s.Phase.ToString(), tick = s.Tick, age = s.Age, phaseStartAge = s.Age - s.Tick });
            _aLastPhase = s.Phase;
        }

        if (s.Story == Chapter.Vigil && s.Phase == Act.Duel)
            _cameraTarget = Vector2.Lerp(anchor, Pilot.Center, 0.5f) + new Vector2(0, -65);
        else
            _cameraTarget = anchor + new Vector2(0, -40);

        ResetControls();

        if (s.Story == Chapter.Vigil)
        {
            switch (s.Phase)
            {
                case Act.Omen:
                    _aSawOmen = true;
                    if (!_aWarmthShot && s.Tick >= 45 && s.Tick <= 95)
                    {
                        _aWarmthShot = true;
                        Guard.RequestStill("a_01_warmth");
                    }
                    if (!_aMutexTested && s.Tick >= 150)
                    {
                        _aMutexTested = true;
                        FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out string detail);
                        Pilot.selectedItem = 0;
                        Guard.Log("formal_a_busy_mutex_attempt", new { detail });
                    }
                    if (_aMutexTested && !_aMutexOk && s.Tick >= 170)
                    {
                        _aMutexOk = s.Story == Chapter.Vigil && s.Phase == Act.Omen;
                    }
                    if (!_aEyeShot && s.Tick >= 280 && s.Tick <= 335)
                    {
                        _aEyeShot = true;
                        Guard.RequestStill("a_02_eye");
                    }
                    if (!_aBellShot && s.Tick >= 448 && s.Tick <= 520)
                    {
                        _aBellShot = true;
                        Guard.RequestStill("a_03_belltower");
                    }
                    break;

                case Act.Siege:
                    _aSawSiege = true;
                    _aSiegeTicks++;
                    if (s.Quota > _aSiegeQuota) _aSiegeQuota = s.Quota;
                    if (s.Kills > _aSiegeMaxKills) _aSiegeMaxKills = s.Kills;
                    if (_aSiegeTicks >= 24 && _aSiegeTicks % 10 == 0)
                    {
                        foreach (NPC n in FrontHelpers.FindSiegeFormationNpcs(anchor))
                            FrontHelpers.LegalStrikeNpc(Pilot, n);
                    }
                    break;

                case Act.Descent:
                    // Death and the phase transition can occur between probe ticks.
                    _aSiegeMaxKills = Math.Max(_aSiegeMaxKills, s.Kills);
                    _aSawDescent = true;
                    _aDescentFrames++;
                    _aHasDescentStart = true;
                    _aDescentStartAge = s.Age - s.Tick;
                    break;

                case Act.Duel:
                    _aSawDuel = true;
                    _aDuelTicks++;
                    _aHasDuelStart = true;
                    _aDuelStartAge = s.Age - s.Tick;
                    TickFormalADuel(s, anchor);
                    break;

                case Act.Won:
                    _aSawWon = true;
                    if (!_aWonShot && s.Tick >= 45)
                    {
                        _aWonShot = true;
                        Guard.RequestStill("a_05_won");
                    }
                    if (ChapterApi.HasVictoryA(ChapterApi.Victories))
                        _aVictoryBitSeen = true;
                    UpdateFormalAPrismAudit(anchor);
                    break;

                case Act.Lost:
                    FailAndExit("formal_a_lost", $"Formal Chapter A unexpectedly entered Act.Lost at age={s.Age}");
                    return;
            }
        }

        if (_aSawWon)
        {
            UpdateFormalAPrismAudit(anchor);
            if (ChapterApi.HasVictoryA(ChapterApi.Victories))
                _aVictoryBitSeen = true;
        }

        bool finished = _aSawWon && s.Story == Chapter.None && s.Phase == Act.Idle;
        if (finished || _stageTick > 5200)
        {
            UpdateFormalAPrismAudit(anchor);
            FinalizeFormalA(finished);
            SetStage("formal_c");
        }
    }

    private void UpdateFormalAPrismAudit(Vector2 anchor)
    {
        TrophyAudit audit = FrontHelpers.AuditTrophy(_aPrismBase, Pilot, anchor, checkAllPlayers: false);
        if (!_aPrismAuditCaptured || audit.TotalNew >= _aPrismAudit.TotalNew)
        {
            bool newlyFound = (!_aPrismAuditCaptured || _aPrismAudit.TotalNew == 0) && audit.TotalNew > 0;
            _aPrismAudit = audit;
            _aPrismAuditCaptured = true;
            if (newlyFound)
                Guard.Log("formal_a_reward", new { item = "VigilPrism", audit = audit.Format(), location = audit.Location });
        }
    }

    private void TickFormalADuel(ChapterScene s, Vector2 anchor)
    {
        NPC boss = FrontHelpers.FindBossNpc(s, "LordOfChange", out bool idxMatch);
        if (boss != null)
        {
            _aBossSeen = true;
            if (idxMatch) _aBossIndexMatched = true;
        }

        int gazeTarget = ChapterApi.GazeTarget;
        if (s.GazeTick is > 0 and < 121)
        {
            if (gazeTarget == Pilot.whoAmI) _aSawGazeTargetSelf = true;
            else _aGazeInvalidDuringTrack = true;
        }
        else if (gazeTarget == -1)
        {
            _aSawGazeIdleMinusOne = true;
        }

        if (s.GazeTick > _aMaxGazeSeen) _aMaxGazeSeen = s.GazeTick;
        if (s.Breach > _aBreachMax) _aBreachMax = s.Breach;

        if (!_aBreachSeen && s.Breach > 0)
        {
            _aBreachSeen = true;
            _aBreachTickMark = _aDuelTicks;
            if (!_aBreachStillRequested)
            {
                _aBreachStillRequested = true;
                Guard.RequestStill("a_04_breach");
            }
            Guard.Log("formal_a_breach", new
            {
                breach = s.Breach,
                gazeTick = s.GazeTick,
                duelTicks = _aDuelTicks,
                playerX = MathF.Round(Pilot.Center.X, 1),
                focusX = MathF.Round(s.Focus.X, 1)
            });
        }

        // Phase 1 of Duel: move player to MirrorShard X until GazeTick 73..116, then strafe away to trigger Breach > 0
        if (!_aBreachSeen && _aDuelTicks < 2400)
        {
            NPC shard = PickBestMirrorShard(anchor);
            if (shard != null)
            {
                _aShardSeen = true;
                float shardX = Math.Clamp(shard.Center.X, _origin.X - 900f, _origin.X + 900f);
                float dx = shardX - Pilot.Center.X;
                float absDx = MathF.Abs(dx);

                if (s.GazeTick < 73)
                {
                    _aAlignedAtLock = false;
                    _aEvading = false;
                    if (absDx > 8f)
                    {
                        _ctrlMoveRight = dx > 0f;
                        _ctrlMoveLeft = dx < 0f;
                    }
                    else
                    {
                        Pilot.velocity.X *= 0.45f;
                    }
                }
                else if (s.GazeTick is >= 73 and <= 116)
                {
                    if (!_aAlignedAtLock)
                    {
                        if (absDx < _aMinDistAtLock) _aMinDistAtLock = absDx;
                        float focusDist = MathF.Abs(s.Focus.X - shardX);
                        if (absDx <= 44f || focusDist <= 56f)
                        {
                            _aAlignedAtLock = true;
                            _aEvadeDir = shardX >= anchor.X ? -1 : 1;
                            Guard.Log("formal_a_gaze_locked_on_shard", new
                            {
                                gazeTick = s.GazeTick,
                                gazeTarget,
                                shardX = MathF.Round(shardX, 1),
                                playerX = MathF.Round(Pilot.Center.X, 1),
                                focusX = MathF.Round(s.Focus.X, 1),
                                evadeDir = _aEvadeDir
                            });
                        }
                    }

                    if (_aAlignedAtLock && s.GazeTick >= 78)
                    {
                        _aEvading = true;
                        DriveRapidStrafe(_aEvadeDir, s.GazeTick - 78);
                    }
                    else if (absDx > 8f)
                    {
                        _ctrlMoveRight = dx > 0f;
                        _ctrlMoveLeft = dx < 0f;
                    }
                    else
                    {
                        Pilot.velocity.X *= 0.45f;
                    }
                }
                else if (_aEvading && s.GazeTick <= 135)
                {
                    DriveRapidStrafe(_aEvadeDir, s.GazeTick - 78);
                }
            }
            else
            {
                float dx = anchor.X - Pilot.Center.X;
                if (MathF.Abs(dx) > 20f)
                {
                    _ctrlMoveRight = dx > 0f;
                    _ctrlMoveLeft = dx < 0f;
                }
            }
            return;
        }

        // Phase 2 of Duel: step clear of anchor (>= 140px) so VigilPrism stays on ground, then legally kill LordOfChange
        float distFromCenterX = Pilot.Center.X - anchor.X;
        if (MathF.Abs(distFromCenterX) < 140f)
        {
            int dir = distFromCenterX >= 0f ? 1 : -1;
            _ctrlMoveRight = dir > 0;
            _ctrlMoveLeft = dir < 0;
        }
        bool clearOfCenter = MathF.Abs(distFromCenterX) >= 120f;
        bool readyToKill = ((_aBreachSeen && _aDuelTicks >= _aBreachTickMark + 18) && (clearOfCenter || _aDuelTicks >= _aBreachTickMark + 55)) || _aDuelTicks >= 2400;
        if (readyToKill && boss != null && _aDuelTicks % 10 == 0)
        {
            FrontHelpers.LegalStrikeNpc(Pilot, boss);
        }
    }

    private void DriveRapidStrafe(int dir, int step)
    {
        bool tap = step != 1;
        _ctrlMoveRight = dir > 0 && tap;
        _ctrlMoveLeft = dir < 0 && tap;
    }

    private NPC PickBestMirrorShard(Vector2 anchor)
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
            float d = MathF.Abs(n.Center.X - anchor.X);
            if (d < bestDist)
            {
                bestDist = d;
                best = n;
            }
        }
        if (best != null) _aLockedShardWho = best.whoAmI;
        return best;
    }

    private void FinalizeFormalA(bool finished)
    {
        byte vic = ChapterApi.Victories;
        int authDescent = (_aHasDescentStart && _aHasDuelStart) ? (_aDuelStartAge - _aDescentStartAge) : -1;
        bool descentOk = _aDescentFrames == 360 && authDescent == 360;
        bool terrainOk = _terrainBefore.VerifyUnchanged(out int diffCount, out var diffs);
        bool dayIntact = Main.dayTime;

        Guard.RecordCheck("formal_a_lifecycle",
            _aStarted && _aDaytimeStart && _aMutexOk && _aSawOmen && _aSawSiege && _aSawDescent && _aSawDuel && _aSawWon && finished,
            $"dayStart={_aDaytimeStart}, mutex={_aMutexOk}, phases=O:{_aSawOmen}/S:{_aSawSiege}/D:{_aSawDescent}/Du:{_aSawDuel}/W:{_aSawWon}, idle={finished}, siegeKills={_aSiegeMaxKills}/{_aSiegeQuota}");

        Guard.RecordCheck("formal_a_descent_360", descentOk,
            $"authDescent={authDescent}, localFrames={_aDescentFrames} (exact 360 required; startAge={_aDescentStartAge}, duelAge={_aDuelStartAge})");

        Guard.RecordCheck("formal_a_boss_lord_of_change", _aBossSeen && _aBossIndexMatched,
            $"bossSeen={_aBossSeen}, bossIndexMatched={_aBossIndexMatched}");

        Guard.RecordCheck("formal_a_gaze_target_and_breach",
            _aShardSeen && _aSawGazeIdleMinusOne && _aSawGazeTargetSelf && !_aGazeInvalidDuringTrack && _aBreachSeen && _aBreachMax > 0,
            $"shardSeen={_aShardSeen}, gazeIdleMinusOne={_aSawGazeIdleMinusOne}, gazeTargetSelf={_aSawGazeTargetSelf}, invalidTrack={_aGazeInvalidDuringTrack}, maxGaze={_aMaxGazeSeen}, minDistAtLock={(_aMinDistAtLock < 99999f ? MathF.Round(_aMinDistAtLock, 1) : -1f)}, breachSeen={_aBreachSeen}, breachMax={_aBreachMax}");

        Guard.RecordCheck("formal_a_victory_and_prism_drop",
            _aVictoryBitSeen && ChapterApi.HasVictoryA(vic) && !ChapterApi.HasVictoryC(vic) && _aPrismAuditCaptured && _aPrismAudit.ExactOneNew,
            $"victories=0x{vic:X2}, bitA={ChapterApi.HasVictoryA(vic)}, bitC={ChapterApi.HasVictoryC(vic)}, reward=VigilPrism, {_aPrismAudit.Format()}");

        Guard.RecordCheck("formal_a_stills",
            _aWarmthShot && _aEyeShot && _aBellShot && _aBreachStillRequested && _aWonShot,
            $"warmth={_aWarmthShot}, eye={_aEyeShot}, belltower={_aBellShot}, breach={_aBreachStillRequested}, won={_aWonShot}");

        Guard.RecordCheck("formal_a_terrain_and_time_intact", terrainOk && dayIntact,
            $"dayTime={dayIntact}, terrainDiffs={diffCount} [{string.Join("; ", diffs.Take(4))}]");
    }

    // --- Stage 4: Formal Chapter C (Brood) via BroodFang RMB in daytime ---
    private void TickFormalC()
    {
        ChapterScene s = ChapterApi.Scene;
        Vector2 anchor = s.Center != Vector2.Zero ? s.Center : _origin;

        if (_stageTick == 35)
        {
            FrontHelpers.SetDaytime();
            ResetPlayerToOrigin(-160f);
            _cMortarBase = FrontHelpers.CaptureTrophyBaseline(_broodMortarType, Pilot, checkAllPlayers: false);
            _cDaytimeStart = Main.dayTime;
            bool called = FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out string detail);
            Guard.Log("formal_c_trigger", new { called, detail, dayTime = Main.dayTime, time = Main.time, preMortar = _cMortarBase.PreTotal });
        }

        if (!_cStarted && _stageTick > 35 && _stageTick <= 520)
        {
            if (s.Story == Chapter.Brood && s.Phase != Act.Idle)
            {
                _cStarted = true;
                _cLastPhase = s.Phase;
                Guard.Log("formal_c_started", ChapterApi.Describe(s));
            }
            else if (_stageTick % 60 == 35 && _cStartRetries < 7)
            {
                _cStartRetries++;
                bool called = FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out string detail);
                Guard.Log("formal_c_trigger_retry", new { retry = _cStartRetries, called, detail });
            }
        }

        if (!_cStarted)
        {
            if (_stageTick > 530)
            {
                Guard.RecordCheck("formal_c_start", false,
                    $"BroodFang right-click in daytime did not start Chapter.Brood (scene={s.Story}/{s.Phase}, retries={_cStartRetries}, sawCooldown={_cSawCooldownMsg})");
                SetStage("cleanup");
            }
            return;
        }

        if (s.Story == Chapter.Brood && s.Phase != _cLastPhase)
        {
            Guard.Log("formal_c_phase", new { from = _cLastPhase.ToString(), to = s.Phase.ToString(), tick = s.Tick, age = s.Age, phaseStartAge = s.Age - s.Tick });
            _cLastPhase = s.Phase;
        }

        if (s.Story == Chapter.Brood && s.Phase == Act.Duel)
        {
            NPC boss = FrontHelpers.FindBossNpc(s, "HiveTyrant", out _);
            if (boss != null)
            {
                Vector2 mid = Vector2.Lerp(Pilot.Center, boss.Center, 0.45f) + new Vector2(0, -40);
                Vector2 offset = mid - anchor;
                if (offset.Length() > 260f) offset = Vector2.Normalize(offset) * 260f;
                _cameraTarget = anchor + offset;
            }
            else
                _cameraTarget = anchor + new Vector2(0, -50);
        }
        else
        {
            _cameraTarget = anchor + new Vector2(0, -40);
        }

        ResetControls();

        if (s.Story == Chapter.Brood)
        {
            if (s.LeftLife > _cMaxLeftLife) _cMaxLeftLife = s.LeftLife;
            if (s.RightLife > _cMaxRightLife) _cMaxRightLife = s.RightLife;
            if (s.Threat > _cMaxThreat) _cMaxThreat = s.Threat;
            if (s.EruptionTick > _cMaxEruptionTick) _cMaxEruptionTick = s.EruptionTick;

            if (s.EruptionTick is >= 1 and <= 72) _cSawBurrowTelegraph = true;
            if (s.EruptionTick >= 73) _cSawEruptionBurst = true;

            if (!_cBurrowShot && s.EruptionTick is >= 30 and <= 68)
            {
                _cBurrowShot = true;
                Guard.RequestStill("c_03_burrow");
                Guard.Log("formal_c_burrow_still", new { eruptionTick = s.EruptionTick, x = s.Eruption.X, y = s.Eruption.Y });
            }
            if (!_cEruptShot && s.EruptionTick is >= 73 and <= 92)
            {
                _cEruptShot = true;
                Guard.RequestStill("c_04_erupt_surface");
                Guard.Log("formal_c_erupt_still", new { eruptionTick = s.EruptionTick, x = s.Eruption.X, y = s.Eruption.Y });
            }

            switch (s.Phase)
            {
                case Act.Omen:
                    _cSawOmen = true;
                    if (!_cMothershipShot && s.Tick >= 145 && s.Tick <= 190)
                    {
                        _cMothershipShot = true;
                        Guard.RequestStill("c_01_mothership");
                    }
                    if (!_cMutexTested && s.Tick >= 205)
                    {
                        _cMutexTested = true;
                        FrontHelpers.TriggerTokenRightClick(Pilot, 0, "ShiftingEye", out string detail);
                        Pilot.selectedItem = 1;
                        Guard.Log("formal_c_busy_mutex_attempt", new { detail });
                    }
                    if (_cMutexTested && !_cMutexOk && s.Tick >= 225)
                    {
                        _cMutexOk = s.Story == Chapter.Brood && s.Phase == Act.Omen;
                    }
                    if (!_cTurretShot && s.Tick >= 550 && s.Tick <= 590)
                    {
                        _cTurretShot = true;
                        Guard.RequestStill("c_02_turrets");
                    }
                    break;

                case Act.Siege:
                    _cSawSiege = true;
                    _cSiegeTicks++;
                    if (s.Quota > _cSiegeQuota) _cSiegeQuota = s.Quota;
                    if (s.Kills > _cSiegeMaxKills) _cSiegeMaxKills = s.Kills;

                    if (_cSiegeTicks >= 30 && _cSiegeTicks % 12 == 0)
                    {
                        var mobs = FrontHelpers.FindSiegeFormationNpcs(anchor);
                        bool holdLastForEruption = !_cEruptShot && _cSiegeTicks < 380;
                        int killCount = holdLastForEruption ? Math.Max(0, mobs.Count - 1) : mobs.Count;
                        for (int i = 0; i < killCount; i++)
                            FrontHelpers.LegalStrikeNpc(Pilot, mobs[i]);
                    }
                    break;

                case Act.Descent:
                    _cSiegeMaxKills = Math.Max(_cSiegeMaxKills, s.Kills);
                    _cSawDescent = true;
                    _cDescentFrames++;
                    _cHasDescentStart = true;
                    _cDescentStartAge = s.Age - s.Tick;
                    if (!_cDescentShot && s.Tick >= 216 && s.Tick <= 232)
                    {
                        _cDescentShot = true;
                        Guard.RequestStill("c_05_descent_breach");
                    }
                    if (!_cMechRequestedInDescent && s.Tick >= 300)
                    {
                        _cMechRequestedInDescent = true;
                        bool called = FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out string detail);
                        Guard.Log("formal_c_mech_request_descent", new { called, detail });
                    }
                    if (FrontHelpers.IsKnightMounted(Pilot, _imperialKnightMountType))
                        _cMechMountedSeen = true;
                    break;

                case Act.Duel:
                    _cSawDuel = true;
                    _cDuelTicks++;
                    _cHasDuelStart = true;
                    _cDuelStartAge = s.Age - s.Tick;
                    TickFormalCDuel(s, anchor);
                    break;

                case Act.Won:
                    _cSawWon = true;
                    if (!_cWonShot && s.Tick >= 45)
                    {
                        _cWonShot = true;
                        Guard.RequestStill("c_07_won");
                    }
                    if (ChapterApi.HasVictoryC(ChapterApi.Victories))
                        _cVictoryBitSeen = true;
                    UpdateFormalCMortarAudit(anchor);
                    break;

                case Act.Lost:
                    FailAndExit("formal_c_lost", $"Formal Chapter C unexpectedly entered Act.Lost at age={s.Age}");
                    return;
            }
        }

        if (_cSawWon)
        {
            UpdateFormalCMortarAudit(anchor);
            if (ChapterApi.HasVictoryC(ChapterApi.Victories))
                _cVictoryBitSeen = true;
        }

        bool finished = _cSawWon && s.Story == Chapter.None && s.Phase == Act.Idle;
        if (finished || _stageTick > 5000)
        {
            UpdateFormalCMortarAudit(anchor);
            FinalizeFormalC(finished);
            SetStage("cleanup");
        }
    }

    private void UpdateFormalCMortarAudit(Vector2 anchor)
    {
        TrophyAudit audit = FrontHelpers.AuditTrophy(_cMortarBase, Pilot, anchor, checkAllPlayers: false);
        if (!_cMortarAuditCaptured || audit.TotalNew >= _cMortarAudit.TotalNew)
        {
            bool newlyFound = (!_cMortarAuditCaptured || _cMortarAudit.TotalNew == 0) && audit.TotalNew > 0;
            _cMortarAudit = audit;
            _cMortarAuditCaptured = true;
            if (newlyFound)
                Guard.Log("formal_c_reward", new { item = "BroodMortar", audit = audit.Format(), location = audit.Location });
        }
    }

    private void TickFormalCDuel(ChapterScene s, Vector2 anchor)
    {
        NPC boss = FrontHelpers.FindBossNpc(s, "HiveTyrant", out bool idxMatch);
        if (boss != null)
        {
            _cBossSeen = true;
            if (idxMatch) _cBossIndexMatched = true;
        }

        bool mounted = FrontHelpers.IsKnightMounted(Pilot, _imperialKnightMountType);
        if (mounted) _cMechMountedSeen = true;

        // Wait past 54-tick drop pod fall before trying fallback Duel request
        if (!_cMechMountedSeen && !_cMechRequestedInDuel && _cDuelTicks == 65)
        {
            _cMechRequestedInDuel = true;
            bool called = FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out string detail);
            Guard.Log("formal_c_mech_request_duel", new { called, detail });
        }

        if (_cMechMountedSeen && mounted && boss != null && !_cMechTyrantShot && _cDuelTicks >= 25)
        {
            _cMechTyrantShot = true;
            _cMechStillTick = _cDuelTicks;
            Guard.RequestStill("c_06_mech_tyrant");
            Guard.Log("formal_c_mech_tyrant_still", new { duelTicks = _cDuelTicks, bossX = boss.Center.X });
        }

        // Eject via real vanilla mount input (no private WalkerPilot.Leave call, no Refit mutation)
        if (_cMechMountedSeen && !_cMechEjectRequested && ((_cMechStillTick >= 0 && _cDuelTicks >= _cMechStillTick + 16) || _cDuelTicks >= 180))
        {
            _cMechEjectRequested = true;
            _ctrlMount = true;
            Guard.Log("formal_c_mech_eject_key", new { duelTicks = _cDuelTicks });
        }
        else if (_cMechEjectRequested && !_cMechEjected)
        {
            if (!mounted)
            {
                _cMechEjected = true;
                _cMechEjectDoneTick = _cDuelTicks;
                Guard.Log("formal_c_mech_ejected", new { duelTicks = _cDuelTicks });
            }
            else if (_cDuelTicks % 16 is 0 or 1)
            {
                _ctrlMount = true;
            }
        }

        // Valid second BroodFang RMB after eject: verify rejected specifically by Chapters.Spent (not Support.Refit)
        if (_cMechEjected && !_cMechSecondTested && _cDuelTicks >= _cMechEjectDoneTick + 24)
        {
            _cMechSecondTested = true;
            _cMechSecondTick = _cDuelTicks;
            _cMechSecondWindowActive = true;
            _cMechSecondSawSpent = false;
            _cMechSecondSawRefit = false;
            bool called = FrontHelpers.TriggerTokenRightClick(Pilot, 1, "BroodFang", out string detail);
            Guard.Log("formal_c_mech_second_attempt", new { called, detail, mountedBefore = mounted });
        }

        if (_cMechSecondTested && _cDuelTicks == _cMechSecondTick + 36)
        {
            _cMechSecondWindowActive = false;
            _cMechSecondBlocked = !mounted && _cMechSecondSawSpent && !_cMechSecondSawRefit;
            Guard.Log("formal_c_mech_second_result", new
            {
                mountedAfter = mounted,
                sawSpent = _cMechSecondSawSpent,
                sawRefit = _cMechSecondSawRefit,
                blockedByLoanQuota = _cMechSecondBlocked
            });
        }

        // Keep Pilot clear of anchor (>= 140px) before killing HiveTyrant so BroodMortar stays on ground
        bool readyToKill = (_cMechSecondTested && _cDuelTicks >= _cMechSecondTick + 40) || _cDuelTicks >= 380;
        if (readyToKill)
        {
            float distFromCenterX = Pilot.Center.X - anchor.X;
            if (MathF.Abs(distFromCenterX) < 140f)
            {
                int dir = distFromCenterX >= 0f ? 1 : -1;
                _ctrlMoveRight = dir > 0;
                _ctrlMoveLeft = dir < 0;
            }
            if ((MathF.Abs(distFromCenterX) >= 120f || _cDuelTicks >= _cMechSecondTick + 75) && boss != null && _cDuelTicks % 10 == 0)
            {
                FrontHelpers.LegalStrikeNpc(Pilot, boss);
            }
        }
    }

    private void FinalizeFormalC(bool finished)
    {
        byte vic = ChapterApi.Victories;
        int authDescent = (_cHasDescentStart && _cHasDuelStart) ? (_cDuelStartAge - _cDescentStartAge) : -1;
        bool descentOk = _cDescentFrames == 360 && authDescent == 360;
        bool terrainOk = _terrainBefore.VerifyUnchanged(out int diffCount, out var diffs);
        bool dayIntact = Main.dayTime;

        Guard.RecordCheck("formal_c_lifecycle",
            _cStarted && _cDaytimeStart && !_cSawCooldownMsg && _cStartRetries == 0 && _cMutexOk &&
            _cSawOmen && _cSawSiege && _cSawDescent && _cSawDuel && _cSawWon && finished,
            $"dayStart={_cDaytimeStart}, noCooldown={!_cSawCooldownMsg}, retries={_cStartRetries}, mutex={_cMutexOk}, phases=O:{_cSawOmen}/S:{_cSawSiege}/D:{_cSawDescent}/Du:{_cSawDuel}/W:{_cSawWon}, idle={finished}, turretsMax={_cMaxLeftLife}/{_cMaxRightLife}, maxThreat={_cMaxThreat}, siegeKills={_cSiegeMaxKills}/{_cSiegeQuota}");

        Guard.RecordCheck("formal_c_descent_360", descentOk,
            $"authDescent={authDescent}, localFrames={_cDescentFrames} (exact 360 required; startAge={_cDescentStartAge}, duelAge={_cDuelStartAge})");

        Guard.RecordCheck("formal_c_boss_hive_tyrant", _cBossSeen && _cBossIndexMatched,
            $"bossSeen={_cBossSeen}, bossIndexMatched={_cBossIndexMatched}");

        Guard.RecordCheck("formal_c_mech_borrow_once",
            _cMechMountedSeen && _cMechEjected && _cMechSecondTested && _cMechSecondBlocked,
            $"mounted={_cMechMountedSeen}, reqDescent={_cMechRequestedInDescent}, reqDuel={_cMechRequestedInDuel}, ejected={_cMechEjected}, sawSpent={_cMechSecondSawSpent}, sawRefit={_cMechSecondSawRefit}, blockedByLoanQuota={_cMechSecondBlocked}");

        Guard.RecordCheck("formal_c_victory_and_mortar_drop",
            _cVictoryBitSeen && ChapterApi.HasVictoryA(vic) && ChapterApi.HasVictoryC(vic) && _cMortarAuditCaptured && _cMortarAudit.ExactOneNew,
            $"victories=0x{vic:X2}, bitA={ChapterApi.HasVictoryA(vic)}, bitC={ChapterApi.HasVictoryC(vic)}, reward=BroodMortar, {_cMortarAudit.Format()}");

        Guard.RecordCheck("formal_c_stills",
            _cMothershipShot && _cTurretShot && _cBurrowShot && (_cEruptShot || _cDescentShot) && _cMechTyrantShot && _cWonShot,
            $"mothership={_cMothershipShot}, turrets={_cTurretShot}, burrow={_cBurrowShot} (sawTelegraph={_cSawBurrowTelegraph}), eruptSurface={_cEruptShot} (maxEruptTick={_cMaxEruptionTick}, seenBurst={_cSawEruptionBurst}), descentBreach={_cDescentShot}, mechTyrant={_cMechTyrantShot}, won={_cWonShot}");

        Guard.RecordCheck("formal_c_terrain_and_time_intact", terrainOk && dayIntact,
            $"dayTime={dayIntact}, terrainDiffs={diffCount} [{string.Join("; ", diffs.Take(4))}]");
    }

    private void TickCleanup()
    {
        if (_stageTick == 15) FrontHelpers.RunWh40kCommand(Pilot, "fronts", out _);
        if (_stageTick == 43) Guard.RequestStill("abc_field_manual");
        if (_stageTick == 58) FrontHelpers.RunWh40kCommand(Pilot, "guide", out _);
        if (Guard.HasPendingStills && _stageTick < 130) return;
        if (_stageTick >= 72)
        {
            if (Pilot.mount.Active) Pilot.mount.Dismount(Pilot);
            bool terrainOk = _terrainBefore.VerifyUnchanged(out int diffCount, out var diffs);
            Guard.RecordCheck("single_final_terrain_intact", terrainOk,
                $"samples={_terrainBefore.SampleCount}, diffs={diffCount} [{string.Join("; ", diffs.Take(4))}]");
            // Save only the run's private copy. The runner reopens it in a second process.
            _entered = false;
            var final = new { ticks = _tick, lang = Language.ActiveCulture.Name, finalVictories = $"0x{ChapterApi.Victories:X2}" };
            WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() =>
            {
                Guard.WriteResult(true, "Singleplayer Three Fronts A/C complete and saved", final);
                Main.instance.Exit();
            }));
        }
    }

    internal void ApplyControls(Player player)
    {
        if (!Running || player.whoAmI != Main.myPlayer) return;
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
        if (Guard.IsCombat)
        {
            player.controlUseItem = Main.mouseLeft = _shoot;
            player.controlUseTile = Main.mouseRight = _salvo;
            // Terraria promotes a requested alternate use (1) to an active use (2) during ItemCheck.
            if (_alternate && _shoot && player.itemAnimation == 0) player.altFunctionUse = 1;
            if (!_shoot) player.releaseUseItem = true;
            if (!_salvo) Main.mouseRightRelease = true;
            return;
        }
        player.controlUseItem = false;
        player.controlUseTile = false;
        Main.mouseLeft = false;
        Main.mouseRight = false;
        player.releaseUseItem = true;
        Main.mouseRightRelease = true;
    }

    public override void ModifyScreenPosition()
    {
        if (Running && Guard.Mode is not ("outdoors" or "sustained"))
            Main.screenPosition = _cameraTarget - new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if (Running && Guard.Mode is not ("outdoors" or "sustained")) matrix.Zoom = Vector2.One;
    }
}
