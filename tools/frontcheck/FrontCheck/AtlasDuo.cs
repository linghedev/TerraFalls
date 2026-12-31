using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace FrontCheck;

// Non-shipping, opt-in 2-client + dedicated server QA suite for Ascension Atlas / Bastions /
// StarRoutes (Channel 63) / Envoys (Channel 2) / Ledger / Reliquary (Channel 9).
//
// Strictly gated by FRONTCHECK_MODE in { atlasduo_host, atlasduo_p1, atlasduo_p2 } on top of
// FrontGuard's obj/frontcheck-* workspace ticket gate. Uses ONLY public Warhammer40kMod APIs
// (no private/internal reflection, no test hooks in shipping mod, no tile edits, no user saves).
//
// Assumes the supplied isolated fixture already contains 5 Bastion sites and 34 faction posts
// on a fresh WrathField world plus two disposable characters (Vanguard, VanguardB).
//
// Protocol summary:
//   1. Host boots WrathField and verifies 5 sites / 34 posts + clean initial world state.
//   2. P1 (Vanguard) joins FIRST (initial load), verifies 5 sites / 34 posts / clean ledger,
//      performs server-backed Channel 63 travel to Site 0 and Post 3, sees Envoy 3 spawn,
//      progresses Rank 0 -> 1 -> 2 via Channel 2 Envoy interactions (WearSuited), receives
//      controlled server-side Rank 2 -> 3 via public Conquest.Advance (+ Seal rewards & guard
//      checks), returns to spawn via Channel 63 Action 2, travels to Site 2 & its first post,
//      and starts a real Reliquary Works expedition (Channel 9 Action 0).
//   3. Host marks LateJoinRouteBit (23) via public Conquest.Win and writes late_join_ready.flag.
//   4. P2 (VanguardB) launches and connects as a genuine LATE JOINER, verifies synced 5 sites /
//      34 posts, synced LateJoinRouteBit, strict individual ledger isolation (Rank(P2, 3) == 0),
//      and synced active Reliquary Works state (Active, SiteId == 2, ObjectiveCount == 0, Busy).
//   5. While Reliquary is active (Conquest.Busy == true), P2 verifies Channel 63 travel is blocked.
//      P1 then performs a real Reliquary interaction (Channel 9 Action 1 on WorksBreaker 0 ->
//      ObjectiveCount == 4 synced across Host, P1, P2) and cleanly aborts (Channel 9 Action 3 ->
//      Phase == Idle, Busy == false, Won(18) == false across Host, P1, P2).
//   6. P2 performs server-backed Channel 63 travel to Site 1 and Post 18, sees Envoy 18 spawn,
//      progresses Rank 0 -> 1 -> 2 via Channel 2 Envoy interactions (PowerSword), receives
//      controlled server-side Rank 2 -> 3 via public Conquest.Advance (+ Seal rewards), returns
//      to spawn via Channel 63 Action 2, and all three peers verify cross-player isolation.
//   7. Host marks CompleteRouteBit (25) via public Conquest.Win; both clients verify final
//      isolation & sync, write result.json, and disconnect cleanly; Host writes result.json.
public sealed class AtlasDuoLab : ModSystem
{
    internal const string ModeHost = "atlasduo_host";
    internal const string ModeP1 = "atlasduo_p1";
    internal const string ModeP2 = "atlasduo_p2";
    internal const string LateJoinFlagFile = "late_join_ready.flag";

    private const string P1Name = "Vanguard";
    private const string P2Name = "VanguardB";

    // Sites & factions exercised across both clients
    private const int P1Site = 0;         // Gothic City
    private const int P1Faction = 3;      // Imperial Fists (Home = 0, WearSuited)
    private const int P2Site = 1;         // Ornate Cathedral
    private const int P2Faction = 18;     // Black Templars (Home = 1, ShowAnyItem: PowerSword)
    private const int ExpSite = 2;        // Factory Works (ReliquarySite.Works)
    private const int ExpWinBit = 18;     // Reliquary win bit for Site 2 (16 + 2)
    private const int LateJoinRouteBit = 23;
    private const int CompleteRouteBit = 25;

    // Reliquary Channel 9 action contract (mirrors ReliquaryData)
    private const int ReliquaryChannel = 9;
    private const int ReliquaryActionStart = 0;
    private const int ReliquaryActionInteract = 1;
    private const int ReliquaryActionWithdraw = 3;

    // StarRoutes Channel 63 action contract
    private const int StarRoutesChannel = 63;
    private const int TravelActionSite = 0;
    private const int TravelActionPost = 1;
    private const int TravelActionBack = 2;

    // P2 selectedItem handshake values (avoids default slot 0 and empty-hand slot 2)
    private const int SlotEmptyHand = 2;
    private const int SlotP2ReadyForInteract = 3;
    private const int SlotP2ObservedInteract = 4;

    // Time bounds (in 60Hz game ticks)
    private const int StarRoutesCooldownWait = 90;  // StarRoutes server cooldown is 70 ticks
    private const int EnvoyGateWait = 30;           // EnvoysSystem server action gate is 12 ticks
    private const int TravelTimeout = 360;          // 6s per travel leg
    private const int SyncTimeout = 360;            // 6s for ledger / envoy / expedition sync
    private const int LateJoinWaitTimeout = 4800;   // 80s waiting for P2 process launch & join
    private const int P1TotalTimeout = 12000;       // 200s hard client bound
    private const int P2TotalTimeout = 9000;        // 150s hard client bound
    private const int HostTotalTimeout = 15000;     // 250s hard server bound

    internal static AtlasDuoLab Current;
    private static FrontGuard Guard => FrontGuard.Instance;
    private static Player Me => Main.LocalPlayer;

    internal static bool IsHost => Guard?.Mode == ModeHost;
    internal static bool IsP1 => Guard?.Mode == ModeP1;
    internal static bool IsP2 => Guard?.Mode == ModeP2;
    internal static bool IsAtlasDuo => IsHost || IsP1 || IsP2;

    internal bool Active => IsAtlasDuo && Guard != null && !Guard.Done && !_exiting;

    // Common runtime state
    private bool _worldReady, _equipped, _exiting;
    private int _tick, _stageTick, _lastTravelTick;
    private string _stage = "init";
    private Vector2 _spawnPos;
    private int _broodFangType, _powerSwordType;
    private int _expFaction = -1;
    private int _expBreakerIdx = -1;
    private ushort _expSerial;
    private int _expMaxObjective;
    private readonly List<string> _recentChat = new();

    // Bastion snapshots for cross-peer verification
    private int _siteCount, _postCount;
    private bool _allBastionsValid;
    private readonly Vector2[] _siteCoords = new Vector2[Conquest.Sites];
    private Vector2 _post3Coord, _post18Coord, _expPostCoord;

    // Host telemetry
    private bool _hostInitialBastionsOk, _hostInitialCleanOk;
    private bool _hostSawP1Alone, _hostLateJoinFlagWritten, _hostLateJoinTooEarly;
    private int _hostLateJoinFlagTick = -1;
    private bool _hostSawP2Joined, _hostLateJoinOrderValid, _hostP2InitialIsolated;
    private Vector2 _hostP1SpawnPos, _hostP2SpawnPos;
    private bool _hostP1SpawnCaptured, _hostP2SpawnCaptured;
    private bool _hostP1Site0, _hostP1Post3, _hostP1Envoy3, _hostP1ReturnedSpawn, _hostP1ExpSite, _hostP1ExpPost;
    private bool _hostAdvancedP1, _hostAdvanceP1Ok, _hostAdvanceP1RepeatBlocked;
    private int _hostP1Rank2Ticks, _hostP2Rank2Ticks;
    private int _hostSoloDisconnectGrace;
    private bool _hostExpSawActive, _hostExpSawAbortIdle, _hostExpWonBitAfterAbort;
    private bool _hostP2Site1, _hostP2Post18, _hostP2Envoy18, _hostP2ReturnedSpawn;
    private bool _hostAdvancedP2, _hostAdvanceP2Ok, _hostAdvanceP2RepeatBlocked;
    private bool _hostServerIsolationOk, _hostSignaledComplete;
    private int _hostFinalP1RankF3, _hostFinalP1RankF18, _hostFinalP1Count;
    private int _hostFinalP2RankF18, _hostFinalP2RankF3, _hostFinalP2Count;
    private int _hostDisconnectGrace;

    // P1 telemetry
    private bool _p1InitialStateOk, _p1ClientAdvanceRejected, _p1PeerRankIsolated;
    private bool _p1TraveledSite0, _p1TraveledPost3, _p1SawEnvoy3;
    private bool _p1EnvoyRank1, _p1EnvoyRank2, _p1SealRank3;
    private int _p1SealRewardTick = -1, _p1SealRewardsFound;
    private bool _p1ReturnedSpawn, _p1TraveledExpSite, _p1TraveledExpPost;
    private bool _p1ExpStarted, _p1ExpInteracted, _p1ExpAborted, _p1ExpWonBitAfterAbort;
    private bool _p1SawP2Active, _p1SawLateJoinBit, _p1SawCompleteBit, _p1FinalIsolationOk;
    private int _p1SawP2Tick = -1, _p1CompleteTick = -1;
    private int _p1TravelRetries;

    // P2 telemetry
    private bool _p2LateJoinBastionsOk, _p2LateJoinRouteBitOk, _p2LateJoinLedgerIsolated, _p2LateJoinExpActiveOk;
    private bool _p2ClientAdvanceRejected, _p2PeerRankIsolated;
    private Vector2 _p2BeforeBusyTravelPos;
    private bool _p2BusyTravelAttempted, _p2BusyTravelBlocked;
    private bool _p2SawExpInteract, _p2SawExpAbort, _p2ExpWonBitAfterAbort;
    private bool _p2TraveledSite1, _p2TraveledPost18, _p2SawEnvoy18;
    private bool _p2EnvoyRank1, _p2EnvoyRank2, _p2SealRank3;
    private int _p2SealRewardTick = -1, _p2SealRewardsFound;
    private bool _p2ReturnedSpawn, _p2SawCompleteBit, _p2FinalIsolationOk;
    private int _p2TravelRetries;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal void OnChatMessage(int targetPlayer, string text)
    {
        if (!Active || string.IsNullOrEmpty(text)) return;
        if (_recentChat.Count >= 24)
            _recentChat.RemoveAt(0);
        _recentChat.Add($"p{targetPlayer}: {text}");
    }

    private void ResetRunState()
    {
        _worldReady = _equipped = _exiting = false;
        _tick = _stageTick = 0;
        _lastTravelTick = -1000;
        _stage = "init";
        _spawnPos = Vector2.Zero;
        _expFaction = -1;
        _expBreakerIdx = -1;
        _expSerial = 0;
        _expMaxObjective = 0;
        _recentChat.Clear();

        _siteCount = _postCount = 0;
        _allBastionsValid = false;
        Array.Clear(_siteCoords);
        _post3Coord = _post18Coord = _expPostCoord = Vector2.Zero;

        _hostInitialBastionsOk = _hostInitialCleanOk = false;
        _hostSawP1Alone = _hostLateJoinFlagWritten = _hostLateJoinTooEarly = false;
        _hostLateJoinFlagTick = -1;
        _hostSawP2Joined = _hostLateJoinOrderValid = _hostP2InitialIsolated = false;
        _hostP1SpawnPos = _hostP2SpawnPos = Vector2.Zero;
        _hostP1SpawnCaptured = _hostP2SpawnCaptured = false;
        _hostP1Site0 = _hostP1Post3 = _hostP1Envoy3 = _hostP1ReturnedSpawn = _hostP1ExpSite = _hostP1ExpPost = false;
        _hostAdvancedP1 = _hostAdvanceP1Ok = _hostAdvanceP1RepeatBlocked = false;
        _hostP1Rank2Ticks = _hostP2Rank2Ticks = _hostSoloDisconnectGrace = 0;
        _hostExpSawActive = _hostExpSawAbortIdle = _hostExpWonBitAfterAbort = false;
        _hostP2Site1 = _hostP2Post18 = _hostP2Envoy18 = _hostP2ReturnedSpawn = false;
        _hostAdvancedP2 = _hostAdvanceP2Ok = _hostAdvanceP2RepeatBlocked = false;
        _hostServerIsolationOk = _hostSignaledComplete = false;
        _hostFinalP1RankF3 = _hostFinalP1RankF18 = _hostFinalP1Count = 0;
        _hostFinalP2RankF18 = _hostFinalP2RankF3 = _hostFinalP2Count = 0;
        _hostDisconnectGrace = 0;

        _p1InitialStateOk = _p1ClientAdvanceRejected = _p1PeerRankIsolated = false;
        _p1TraveledSite0 = _p1TraveledPost3 = _p1SawEnvoy3 = false;
        _p1EnvoyRank1 = _p1EnvoyRank2 = _p1SealRank3 = false;
        _p1SealRewardTick = -1;
        _p1SealRewardsFound = 0;
        _p1ReturnedSpawn = _p1TraveledExpSite = _p1TraveledExpPost = false;
        _p1ExpStarted = _p1ExpInteracted = _p1ExpAborted = _p1ExpWonBitAfterAbort = false;
        _p1SawP2Active = _p1SawLateJoinBit = _p1SawCompleteBit = _p1FinalIsolationOk = false;
        _p1SawP2Tick = _p1CompleteTick = -1;
        _p1TravelRetries = 0;

        _p2LateJoinBastionsOk = _p2LateJoinRouteBitOk = _p2LateJoinLedgerIsolated = _p2LateJoinExpActiveOk = false;
        _p2ClientAdvanceRejected = _p2PeerRankIsolated = false;
        _p2BeforeBusyTravelPos = Vector2.Zero;
        _p2BusyTravelAttempted = _p2BusyTravelBlocked = false;
        _p2SawExpInteract = _p2SawExpAbort = _p2ExpWonBitAfterAbort = false;
        _p2TraveledSite1 = _p2TraveledPost18 = _p2SawEnvoy18 = false;
        _p2EnvoyRank1 = _p2EnvoyRank2 = _p2SealRank3 = false;
        _p2SealRewardTick = -1;
        _p2SealRewardsFound = 0;
        _p2ReturnedSpawn = _p2SawCompleteBit = _p2FinalIsolationOk = false;
        _p2TravelRetries = 0;
    }

    public override void OnWorldLoad()
    {
        if (!IsAtlasDuo) return;
        ResetRunState();
        Main.autoSave = false;
        _worldReady = true;

        PublicLookup.TryItemType("BroodFang", out _broodFangType);
        PublicLookup.TryItemType("PowerSword", out _powerSwordType);

        Guard.RegisterTestAid("Clients are kept invulnerable (immune/full HP) during automated travel, envoy, and expedition verification.");
        Guard.RegisterTestAid("Server uses public Conquest.Advance(player, faction, 2) for Rank 2 -> 3 progression and public Conquest.Win(23/25) for late-join/completion world-data sync on the isolated disposable world copy.");
        Guard.RegisterTestAid("No tiles are modified and no player positions are teleported client-side; all travel uses real server-backed Channel 63 StarRoutes.");

        if (IsHost && Main.netMode == NetmodeID.Server)
        {
            // ModSystem.LoadWorldData follows OnWorldLoad. Sample the loaded world on its first update.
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
        Guard.Log("atlasduo_host_player_disconnect", new { disconnectingWho, remaining, stage = _stage });
        if (remaining == 0)
            FinalizeHost(passed: true, "All clients disconnected cleanly");
    }

    private void SetStage(string next)
    {
        if (_stage != next)
        {
            Guard?.Log("atlasduo_stage", new { from = _stage, to = next, tick = _tick, prevStageTicks = _stageTick });
            _stage = next;
            _stageTick = 0;
            WriteHeartbeat();
        }
    }

    private void WriteHeartbeat()
    {
        if (Guard == null) return;
        ReliquarySystem rel = ReliquarySystem.Instance;
        Guard.WriteHeartbeat(_stage, _tick, new
        {
            stageTick = _stageTick,
            sites = BastionMap.PlacedSiteCount,
            posts = BastionMap.PlacedPostCount,
            busy = Conquest.Busy,
            wonLateJoinBit = Conquest.Won(LateJoinRouteBit),
            wonCompleteBit = Conquest.Won(CompleteRouteBit),
            wonExpBit = Conquest.Won(ExpWinBit),
            reliquary = rel == null ? null : new
            {
                active = rel.Active,
                phase = rel.Phase.ToString(),
                siteId = rel.SiteId,
                serial = rel.Serial,
                obj = rel.ObjectiveCount,
                goal = rel.ObjectiveGoal,
                nodes = rel.NodeCount,
                tick = rel.Tick
            },
            players = Main.player.Where(p => p.active).Select(p => new
            {
                p.whoAmI,
                p.name,
                x = MathF.Round(p.Bottom.X, 1),
                y = MathF.Round(p.Bottom.Y, 1),
                selectedItem = p.selectedItem,
                rankF3 = Conquest.Rank(p, P1Faction),
                rankF18 = Conquest.Rank(p, P2Faction),
                count = Conquest.Count(p)
            }).ToArray(),
            recentChat = _recentChat.TakeLast(4).ToArray()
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
            _siteCoords[s] = v;
            if (BastionMap.HasSite(s) && v != Vector2.Zero && float.IsFinite(v.X) && float.IsFinite(v.Y))
                validSites++;
        }

        int validPosts = 0;
        int validHomes = 0;
        for (int f = 0; f < Conquest.Factions; f++)
        {
            Vector2 v = Conquest.Post(f);
            if (BastionMap.HasPost(f) && v != Vector2.Zero && float.IsFinite(v.X) && float.IsFinite(v.Y))
                validPosts++;
            int h = Conquest.Home(f);
            if (h is >= 0 and < Conquest.Sites)
                validHomes++;
        }

        _expFaction = FindFirstSitePost(ExpSite);
        _post3Coord = Conquest.Post(P1Faction);
        _post18Coord = Conquest.Post(P2Faction);
        _expPostCoord = _expFaction >= 0 ? Conquest.Post(_expFaction) : Vector2.Zero;

        _allBastionsValid =
            _siteCount == Conquest.Sites &&
            _postCount == Conquest.Factions &&
            validSites == Conquest.Sites &&
            validPosts == Conquest.Factions &&
            validHomes == Conquest.Factions &&
            _post3Coord != Vector2.Zero &&
            _post18Coord != Vector2.Zero &&
            _expPostCoord != Vector2.Zero;

        detail = $"sites={_siteCount}/{Conquest.Sites}(valid={validSites}), posts={_postCount}/{Conquest.Factions}(valid={validPosts},homes={validHomes}), p1Post3={Fmt(_post3Coord)}, p2Post18={Fmt(_post18Coord)}, expPost({_expFaction})={Fmt(_expPostCoord)}";
    }

    private static int FindFirstSitePost(int site)
    {
        Vector2 sitePos = Conquest.Site(site);
        int bestF = -1;
        Vector2 bestPos = default;
        for (int f = 0; f < Conquest.Factions; f++)
        {
            if (Conquest.Home(f) != site) continue;
            Vector2 pos = Conquest.Post(f);
            if (pos == Vector2.Zero || !float.IsFinite(pos.X) || !float.IsFinite(pos.Y)) continue;
            if (sitePos != Vector2.Zero && Vector2.DistanceSquared(pos, sitePos) > 4600f * 4600f) continue;

            if (bestF < 0 || pos.X < bestPos.X - 1f || (MathF.Abs(pos.X - bestPos.X) <= 1f && pos.Y < bestPos.Y))
            {
                bestF = f;
                bestPos = pos;
            }
        }
        return bestF;
    }

    private static bool TryFindEnvoy(int faction, out NPC envoy, out float distToPost)
    {
        envoy = null;
        distToPost = float.MaxValue;
        Vector2 post = Conquest.Post(faction);
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is EnvoysEmissary em && em.FactionId == faction)
            {
                float d = post != Vector2.Zero ? Vector2.Distance(n.Bottom, post) : 0f;
                if (d < distToPost)
                {
                    distToPost = d;
                    envoy = n;
                }
            }
        }
        return envoy != null;
    }

    private static int CountSealRewards(Player player, int faction)
    {
        int found = 0;
        int[] types =
        {
            Conquest.Weapon(faction),
            Conquest.Armor(faction, 0),
            Conquest.Armor(faction, 1),
            Conquest.Armor(faction, 2)
        };
        foreach (int itemType in types)
        {
            if (itemType <= ItemID.None) continue;
            if (FrontHelpers.CountInventoryItem(player, itemType) > 0)
            {
                found++;
                continue;
            }
            if (FrontHelpers.CountGroundItemStacks(itemType, player.Center, out float dist) > 0 && dist <= 320f)
                found++;
        }
        return found;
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
            Guard.RecordCheck("atlasduo_exception", false, $"stage={_stage}, tick={_tick}: {ex}");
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
            _hostInitialBastionsOk = _allBastionsValid && _expFaction >= 0;

            ReliquarySystem initialRel = ReliquarySystem.Instance;
            _hostInitialCleanOk =
                !Conquest.Busy &&
                !Conquest.Won(LateJoinRouteBit) &&
                !Conquest.Won(CompleteRouteBit) &&
                !Conquest.Won(ExpWinBit) &&
                initialRel is { Active: false, Phase: ReliquaryPhase.Idle };

            Guard.RecordCheck("atlasduo_host_initial_bastions", _hostInitialBastionsOk,
                $"{bastionDetail}, expSite={ExpSite}, expFaction={_expFaction}");
            Guard.RecordCheck("atlasduo_host_initial_clean", _hostInitialCleanOk,
                $"busy={Conquest.Busy}, won23={Conquest.Won(LateJoinRouteBit)}, won25={Conquest.Won(CompleteRouteBit)}, won18={Conquest.Won(ExpWinBit)}, relPhase={initialRel?.Phase}");

            SetStage("host_wait_p1");
            WriteHeartbeat();
        }
        Player[] activePlayers = Main.player.Where(p => p.active).ToArray();
        Player p1 = activePlayers.FirstOrDefault(p => p.name == P1Name);
        Player p2 = activePlayers.FirstOrDefault(p => p.name == P2Name);

        if (p1 != null && !_hostP1SpawnCaptured && p1.Bottom != Vector2.Zero && Vector2.Distance(p1.Bottom, _spawnPos) <= 1200f)
        {
            _hostP1SpawnCaptured = true;
            _hostP1SpawnPos = p1.Bottom;
            Guard.Log("atlasduo_host_p1_joined", new
            {
                whoAmI = p1.whoAmI,
                spawn = Arr(_hostP1SpawnPos),
                p2Present = p2 != null
            });
            if (_stage == "host_wait_p1")
                SetStage("host_p1_solo_phase");
        }

        if (p1 != null && p2 == null)
            _hostSawP1Alone = true;

        if (p2 != null && !_hostLateJoinFlagWritten)
            _hostLateJoinTooEarly = true;

        // Track P1 travel, envoy, and controlled Rank 2 -> 3 advancement
        if (p1 != null)
        {
            if (!_hostP1Site0 && Conquest.Near(p1, P1Site, 400f))
            {
                _hostP1Site0 = true;
                Guard.Log("atlasduo_host_p1_at_site0", new { pos = Arr(p1.Bottom) });
            }
            if (!_hostP1Post3 && Conquest.At(p1, P1Faction, 260f))
            {
                _hostP1Post3 = true;
                Guard.Log("atlasduo_host_p1_at_post3", new { pos = Arr(p1.Bottom) });
            }
            if (_hostP1Post3 && !_hostP1Envoy3 && TryFindEnvoy(P1Faction, out NPC env3, out float d3) && d3 <= 260f)
            {
                _hostP1Envoy3 = true;
                Guard.Log("atlasduo_host_envoy3_spawned", new { who = env3.whoAmI, dist = MathF.Round(d3, 1) });
            }

            if (!_hostAdvancedP1 && Conquest.Rank(p1, P1Faction) == 2 && ++_hostP1Rank2Ticks >= 30)
            {
                _hostAdvancedP1 = true;
                bool wrongFromRejected = !Conquest.Advance(p1, P1Faction, 0);
                bool advanced = Conquest.Advance(p1, P1Faction, 2);
                bool repeatRejected = !Conquest.Advance(p1, P1Faction, 2);
                int rankAfter = Conquest.Rank(p1, P1Faction);
                int countAfter = Conquest.Count(p1);

                Conquest.Win(LateJoinRouteBit, Conquest.Site(P1Site));
                bool routeSet = Conquest.Won(LateJoinRouteBit);

                _hostAdvanceP1Ok = wrongFromRejected && advanced && rankAfter == 3 && countAfter == 1 && routeSet;
                _hostAdvanceP1RepeatBlocked = repeatRejected;

                _hostFinalP1RankF3 = rankAfter;
                _hostFinalP1RankF18 = Conquest.Rank(p1, P2Faction);
                _hostFinalP1Count = countAfter;

                Guard.Log("atlasduo_host_p1_rank3", new
                {
                    wrongFromRejected,
                    advanced,
                    repeatRejected,
                    rankAfter,
                    countAfter,
                    routeSet
                });
            }

            if (_hostAdvancedP1 && !_hostP1ReturnedSpawn &&
                (Vector2.Distance(p1.Bottom, _hostP1SpawnPos) <= 320f || Vector2.Distance(p1.Bottom, _spawnPos) <= 320f))
            {
                _hostP1ReturnedSpawn = true;
                Guard.Log("atlasduo_host_p1_returned_spawn", new { pos = Arr(p1.Bottom) });
            }
            if (_hostP1ReturnedSpawn && !_hostP1ExpSite && Conquest.Near(p1, ExpSite, 400f))
            {
                _hostP1ExpSite = true;
                Guard.Log("atlasduo_host_p1_at_exp_site", new { pos = Arr(p1.Bottom) });
            }
            if (_hostP1ExpSite && _expFaction >= 0 && !_hostP1ExpPost && Conquest.At(p1, _expFaction, 260f))
            {
                _hostP1ExpPost = true;
                Guard.Log("atlasduo_host_p1_at_exp_post", new { expFaction = _expFaction, pos = Arr(p1.Bottom) });
            }
        }

        // Observe Reliquary Works expedition lifecycle on server
        ReliquarySystem rel = ReliquarySystem.Instance;
        if (rel != null && rel.Active && rel.SiteId == ExpSite)
        {
            if (!_hostExpSawActive)
            {
                _hostExpSawActive = true;
                _expSerial = rel.Serial;
                Guard.Log("atlasduo_host_exp_started", new
                {
                    siteId = rel.SiteId,
                    serial = rel.Serial,
                    nodes = rel.NodeCount,
                    goal = rel.ObjectiveGoal
                });
            }
            if (rel.ObjectiveCount > _expMaxObjective)
            {
                _expMaxObjective = rel.ObjectiveCount;
                Guard.Log("atlasduo_host_exp_objective", new
                {
                    objective = _expMaxObjective,
                    goal = rel.ObjectiveGoal,
                    serial = rel.Serial
                });
            }
        }
        else if (_hostExpSawActive && _expMaxObjective >= 4 && !_hostExpSawAbortIdle &&
                 rel is { Active: false, Phase: ReliquaryPhase.Idle } && !Conquest.Busy)
        {
            _hostExpSawAbortIdle = true;
            _hostExpWonBitAfterAbort = Conquest.Won(ExpWinBit);
            Guard.Log("atlasduo_host_exp_aborted", new { wonBitAfterAbort = _hostExpWonBitAfterAbort });
            SetStage("host_p2_phase");
        }

        // Release late-joining P2 once P1 has finished solo progression AND started Reliquary Works
        if (!_hostLateJoinFlagWritten &&
            _hostAdvancedP1 &&
            _hostExpSawActive &&
            _expMaxObjective == 0 &&
            Conquest.Won(LateJoinRouteBit))
        {
            _hostLateJoinFlagWritten = true;
            _hostLateJoinFlagTick = _tick;
            string flagPath = Path.Combine(Guard.RunDir, LateJoinFlagFile);
            var payload = new
            {
                ts = DateTime.UtcNow.ToString("O"),
                tick = _tick,
                p1 = P1Name,
                p1RankF3 = p1 != null ? Conquest.Rank(p1, P1Faction) : -1,
                lateJoinRouteBit = LateJoinRouteBit,
                expSite = ExpSite,
                expSerial = _expSerial
            };
            File.WriteAllText(flagPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Guard.Log("atlasduo_host_late_join_flag_written", payload);
            SetStage("host_wait_p2_late_join");
        }

        // Observe P2 late join
        if (p2 != null && !_hostSawP2Joined && p2.Bottom != Vector2.Zero)
        {
            _hostSawP2Joined = true;
            _hostP2SpawnCaptured = Vector2.Distance(p2.Bottom, _spawnPos) <= 1200f;
            _hostP2SpawnPos = _hostP2SpawnCaptured ? p2.Bottom : _spawnPos;
            _hostLateJoinOrderValid = _hostSawP1Alone && _hostLateJoinFlagWritten && !_hostLateJoinTooEarly;
            _hostP2InitialIsolated =
                Conquest.Rank(p2, P1Faction) == 0 &&
                Conquest.Rank(p2, P2Faction) == 0 &&
                Conquest.Count(p2) == 0;

            Guard.Log("atlasduo_host_p2_late_joined", new
            {
                whoAmI = p2.whoAmI,
                spawn = Arr(_hostP2SpawnPos),
                lateJoinOrderValid = _hostLateJoinOrderValid,
                p2InitialIsolated = _hostP2InitialIsolated,
                relActive = rel?.Active == true,
                relObj = rel?.ObjectiveCount ?? -1
            });
            SetStage("host_exp_coop_phase");
        }

        // Track P2 travel, envoy, controlled Rank 2 -> 3 advancement, and cross-player isolation
        if (_hostExpSawAbortIdle && p2 != null)
        {
            if (!_hostP2Site1 && Conquest.Near(p2, P2Site, 400f))
            {
                _hostP2Site1 = true;
                Guard.Log("atlasduo_host_p2_at_site1", new { pos = Arr(p2.Bottom) });
            }
            if (!_hostP2Post18 && Conquest.At(p2, P2Faction, 260f))
            {
                _hostP2Post18 = true;
                Guard.Log("atlasduo_host_p2_at_post18", new { pos = Arr(p2.Bottom) });
            }
            if (_hostP2Post18 && !_hostP2Envoy18 && TryFindEnvoy(P2Faction, out NPC env18, out float d18) && d18 <= 260f)
            {
                _hostP2Envoy18 = true;
                Guard.Log("atlasduo_host_envoy18_spawned", new { who = env18.whoAmI, dist = MathF.Round(d18, 1) });
            }

            if (!_hostAdvancedP2 && Conquest.Rank(p2, P2Faction) == 2 && ++_hostP2Rank2Ticks >= 30)
            {
                _hostAdvancedP2 = true;
                bool wrongFromRejected = !Conquest.Advance(p2, P2Faction, 1);
                bool advanced = Conquest.Advance(p2, P2Faction, 2);
                bool repeatRejected = !Conquest.Advance(p2, P2Faction, 2);

                _hostFinalP2RankF18 = Conquest.Rank(p2, P2Faction);
                _hostFinalP2RankF3 = Conquest.Rank(p2, P1Faction);
                _hostFinalP2Count = Conquest.Count(p2);

                if (p1 != null)
                {
                    _hostFinalP1RankF3 = Conquest.Rank(p1, P1Faction);
                    _hostFinalP1RankF18 = Conquest.Rank(p1, P2Faction);
                    _hostFinalP1Count = Conquest.Count(p1);
                }

                _hostAdvanceP2Ok = wrongFromRejected && advanced && _hostFinalP2RankF18 == 3 && _hostFinalP2Count == 1;
                _hostAdvanceP2RepeatBlocked = repeatRejected;
                _hostServerIsolationOk =
                    _hostFinalP1RankF3 == 3 && _hostFinalP1RankF18 == 0 && _hostFinalP1Count == 1 &&
                    _hostFinalP2RankF18 == 3 && _hostFinalP2RankF3 == 0 && _hostFinalP2Count == 1;

                Guard.Log("atlasduo_host_p2_rank3", new
                {
                    wrongFromRejected,
                    advanced,
                    repeatRejected,
                    p1Ranks = new { f3 = _hostFinalP1RankF3, f18 = _hostFinalP1RankF18, count = _hostFinalP1Count },
                    p2Ranks = new { f18 = _hostFinalP2RankF18, f3 = _hostFinalP2RankF3, count = _hostFinalP2Count },
                    isolationOk = _hostServerIsolationOk
                });
            }

            if (_hostAdvancedP2 && !_hostP2ReturnedSpawn &&
                (Vector2.Distance(p2.Bottom, _hostP2SpawnPos) <= 320f || Vector2.Distance(p2.Bottom, _spawnPos) <= 320f))
            {
                _hostP2ReturnedSpawn = true;
                Guard.Log("atlasduo_host_p2_returned_spawn", new { pos = Arr(p2.Bottom) });
            }
        }

        // Signal completion via public Conquest.Win(CompleteRouteBit) once P2 finishes return to spawn
        if (!_hostSignaledComplete && _hostAdvancedP2 && _hostP2ReturnedSpawn)
        {
            _hostSignaledComplete = true;
            Conquest.Win(CompleteRouteBit, Conquest.Site(P2Site));
            Guard.Log("atlasduo_host_signaled_complete", new
            {
                completeBit = CompleteRouteBit,
                wonComplete = Conquest.Won(CompleteRouteBit)
            });
            SetStage("host_wait_disconnect");
        }

        // Finalize once both clients have disconnected (or if P1 exited early before P2 joined)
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
        else if (_hostP1SpawnCaptured && activePlayers.Length == 0)
        {
            if (++_hostSoloDisconnectGrace >= 60)
            {
                Guard.RecordCheck("atlasduo_host_p1_early_disconnect", false,
                    $"P1 disconnected at stage={_stage}, tick={_tick} before P2 late-join completed");
                FinalizeHost(passed: false, "P1 disconnected before P2 late-join completed");
                return;
            }
        }
        else
        {
            _hostSoloDisconnectGrace = 0;
        }

        // Host time bounds
        if (_hostLateJoinFlagWritten && !_hostSawP2Joined && (_tick - _hostLateJoinFlagTick) > LateJoinWaitTimeout)
        {
            Guard.RecordCheck("atlasduo_host_late_join_timeout", false,
                $"Timed out waiting {LateJoinWaitTimeout} ticks for late-joining P2 ({P2Name}) after writing {LateJoinFlagFile}");
            FinalizeHost(passed: false, "Timed out waiting for late-joining P2");
            return;
        }

        if (_tick > HostTotalTimeout)
        {
            Guard.RecordCheck("atlasduo_host_timeout", false,
                $"Host safety timeout reached at tick={_tick}, stage={_stage}, p1Present={p1 != null}, p2Present={p2 != null}");
            FinalizeHost(passed: false, $"Host safety timeout at stage={_stage}");
        }
    }

    private void FinalizeHost(bool passed, string reason)
    {
        if (Guard == null || Guard.Done) return;

        Guard.RecordCheck("atlasduo_host_late_join_order",
            _hostSawP2Joined && _hostLateJoinOrderValid && _hostP2InitialIsolated,
            $"p1Alone={_hostSawP1Alone}, flagWritten={_hostLateJoinFlagWritten}, tooEarly={_hostLateJoinTooEarly}, p2Joined={_hostSawP2Joined}, p2InitialIsolated={_hostP2InitialIsolated}");

        Guard.RecordCheck("atlasduo_host_p1_travel_and_envoy",
            _hostP1Site0 && _hostP1Post3 && _hostP1Envoy3 && _hostP1ReturnedSpawn && _hostP1ExpSite && _hostP1ExpPost,
            $"site0={_hostP1Site0}, post3={_hostP1Post3}, envoy3={_hostP1Envoy3}, back={_hostP1ReturnedSpawn}, expSite={_hostP1ExpSite}, expPost({_expFaction})={_hostP1ExpPost}");

        Guard.RecordCheck("atlasduo_host_p1_ledger_advance",
            _hostAdvancedP1 && _hostAdvanceP1Ok && _hostAdvanceP1RepeatBlocked,
            $"advanced={_hostAdvancedP1}, ok={_hostAdvanceP1Ok}, repeatBlocked={_hostAdvanceP1RepeatBlocked}, p1F3={_hostFinalP1RankF3}, p1Count={_hostFinalP1Count}");

        Guard.RecordCheck("atlasduo_host_expedition_lifecycle",
            _hostExpSawActive && _expMaxObjective >= 4 && _hostExpSawAbortIdle && !_hostExpWonBitAfterAbort && !Conquest.Busy,
            $"active={_hostExpSawActive}, serial={_expSerial}, maxObj={_expMaxObjective}, abortIdle={_hostExpSawAbortIdle}, wonBitAfterAbort={_hostExpWonBitAfterAbort}, busy={Conquest.Busy}");

        Guard.RecordCheck("atlasduo_host_p2_travel_and_envoy",
            _hostP2Site1 && _hostP2Post18 && _hostP2Envoy18 && _hostP2ReturnedSpawn,
            $"site1={_hostP2Site1}, post18={_hostP2Post18}, envoy18={_hostP2Envoy18}, back={_hostP2ReturnedSpawn}");

        Guard.RecordCheck("atlasduo_host_p2_ledger_and_isolation",
            _hostAdvancedP2 && _hostAdvanceP2Ok && _hostAdvanceP2RepeatBlocked && _hostServerIsolationOk && _hostSignaledComplete,
            $"advanced={_hostAdvancedP2}, ok={_hostAdvanceP2Ok}, repeatBlocked={_hostAdvanceP2RepeatBlocked}, isolation={_hostServerIsolationOk}, p1=(f3:{_hostFinalP1RankF3},f18:{_hostFinalP1RankF18},cnt:{_hostFinalP1Count}), p2=(f18:{_hostFinalP2RankF18},f3:{_hostFinalP2RankF3},cnt:{_hostFinalP2Count})");

        Guard.WriteResult(passed, reason, new
        {
            ticks = _tick,
            stage = _stage,
            siteCount = _siteCount,
            postCount = _postCount,
            siteCoords = _siteCoords.Select(Arr).ToArray(),
            post3Coord = Arr(_post3Coord),
            post18Coord = Arr(_post18Coord),
            expPostCoord = Arr(_expPostCoord),
            lateJoinRouteBit = LateJoinRouteBit,
            sawLateJoinRouteBit = Conquest.Won(LateJoinRouteBit),
            completeRouteBit = CompleteRouteBit,
            sawCompleteRouteBit = Conquest.Won(CompleteRouteBit),
            p1JoinedAlone = _hostSawP1Alone,
            lateJoinOrderValid = _hostLateJoinOrderValid,
            expSite = ExpSite,
            expFaction = _expFaction,
            expSerial = _expSerial,
            expSawActive = _hostExpSawActive,
            expMaxObjective = _expMaxObjective,
            expSawAbortIdle = _hostExpSawAbortIdle,
            expWonBitAfterAbort = _hostExpWonBitAfterAbort,
            p1RankF3 = _hostFinalP1RankF3,
            p1RankF18 = _hostFinalP1RankF18,
            p1Count = _hostFinalP1Count,
            p2RankF18 = _hostFinalP2RankF18,
            p2RankF3 = _hostFinalP2RankF3,
            p2Count = _hostFinalP2Count
        });
    }

    // ==================== CLIENT COMMON SETUP ====================

    private void MaintainClientVitals()
    {
        Main.hasFocus = true;
        Me.immune = true;
        Me.immuneTime = 4;
        Me.immuneNoBlink = true;
        Me.statLife = Me.statLifeMax2;
        Me.statMana = Me.statManaMax2;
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

        if (!isP1 && _powerSwordType > ItemID.None)
            Me.inventory[0] = new Item(_powerSwordType);

        Me.selectedItem = SlotEmptyHand;
        Me.itemAnimation = Me.itemTime = Me.altFunctionUse = 0;
        Me.controlUseItem = Me.controlUseTile = false;
        Me.releaseUseItem = true;

        // Preserve natural world spawn without client-side teleportation
        _spawnPos = Me.Bottom;
        SyncClientEquipmentAndControls();

        bool langOk = FrontHelpers.VerifyLocalizedCulture(Guard.ExpectedLang, _broodFangType, out string langDetail);
        Guard.RecordCheck(isP1 ? "atlasduo_p1_language" : "atlasduo_p2_language", langOk, langDetail);

        Guard.Log(isP1 ? "atlasduo_p1_equipped" : "atlasduo_p2_equipped", new
        {
            whoAmI = Me.whoAmI,
            name = Me.name,
            spawn = Arr(_spawnPos),
            suited = Conquest.Suited(Me),
            hasPowerSword = !isP1 && _powerSwordType > ItemID.None && FrontHelpers.CountInventoryItem(Me, _powerSwordType) > 0,
            lang = Language.ActiveCulture.Name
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

    private void SendChannel63Travel(int action, int value, string label)
    {
        _lastTravelTick = _tick;
        Conquest.Send(StarRoutesChannel, action, value);
        Guard.Log("atlasduo_send_63", new
        {
            label,
            action,
            value,
            from = Arr(Me.Bottom),
            busy = Conquest.Busy
        });
    }

    private void FailClientStage(string checkId, string reason)
    {
        ReliquarySystem rel = ReliquarySystem.Instance;
        string diag = $"{reason} | stage={_stage}, stageTick={_stageTick}, tick={_tick}, pos={Fmt(Me.Bottom)}, " +
                      $"sites={BastionMap.PlacedSiteCount}, posts={BastionMap.PlacedPostCount}, " +
                      $"rankF3={Conquest.Rank(Me, P1Faction)}, rankF18={Conquest.Rank(Me, P2Faction)}, cnt={Conquest.Count(Me)}, " +
                      $"busy={Conquest.Busy}, won23={Conquest.Won(LateJoinRouteBit)}, won25={Conquest.Won(CompleteRouteBit)}, " +
                      $"rel=({rel?.Phase},site={rel?.SiteId},obj={rel?.ObjectiveCount}/{rel?.ObjectiveGoal},nodes={rel?.NodeCount})";
        Guard.RecordCheck(checkId, false, diag);
        FinishClient(passed: false, diag);
    }

    // ==================== P1 (INITIAL CLIENT: Vanguard) ====================

    private void TickP1()
    {
        if (!Me.active) return;
        MaintainClientVitals();

        if (_tick > P1TotalTimeout)
        {
            FailClientStage("atlasduo_p1_total_timeout", $"P1 exceeded total bound ({P1TotalTimeout} ticks)");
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
                    ReliquarySystem rel = ReliquarySystem.Instance;
                    _p1ClientAdvanceRejected = !Conquest.Advance(Me, P1Faction, 0);
                    bool atlasOk =
                        AtlasIndex.Count(1) == Conquest.Sites &&
                        AtlasIndex.Count(2) == Conquest.Factions &&
                        (Conquest.Rank(Me, 27) == 0 && !AtlasIndex.Complete(Me, 0, 0)) &&
                        !AtlasIndex.Complete(Me, 2, P1Faction);

                    _p1InitialStateOk =
                        _allBastionsValid &&
                        _expFaction >= 0 &&
                        Conquest.Count(Me) == 0 &&
                        Conquest.Rank(Me, P1Faction) == 0 &&
                        Conquest.Rank(Me, P2Faction) == 0 &&
                        !Conquest.Won(LateJoinRouteBit) &&
                        !Conquest.Won(CompleteRouteBit) &&
                        !Conquest.Won(ExpWinBit) &&
                        !Conquest.Busy &&
                        rel is { Active: false, Phase: ReliquaryPhase.Idle } &&
                        _p1ClientAdvanceRejected &&
                        atlasOk;

                    Guard.RecordCheck("atlasduo_p1_initial_state", _p1InitialStateOk,
                        $"{bastionDetail}, cleanCount={Conquest.Count(Me)}, busy={Conquest.Busy}, relPhase={rel?.Phase}, clientAdvanceBlocked={_p1ClientAdvanceRejected}, atlasOk={atlasOk}");

                    _p1TravelRetries = 0;
                    SetStage("p1_travel_site0");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_initial_timeout", "Timed out waiting for initial 5 sites / 34 posts sync");
                }
                break;

            case "p1_travel_site0":
                if (_stageTick == 15 || (_stageTick > 15 && _stageTick % 120 == 15 && _p1TravelRetries < 2))
                {
                    if (_stageTick > 15) _p1TravelRetries++;
                    SendChannel63Travel(TravelActionSite, P1Site, "p1_site0");
                }
                if (_stageTick >= 18 && Conquest.Near(Me, P1Site, 400f))
                {
                    _p1TraveledSite0 = true;
                    Guard.Log("atlasduo_p1_arrived_site0", new
                    {
                        pos = Arr(Me.Bottom),
                        dist = MathF.Round(Vector2.Distance(Me.Bottom, Conquest.Site(P1Site)), 1)
                    });
                    _p1TravelRetries = 0;
                    SetStage("p1_travel_post3");
                }
                else if (_stageTick > TravelTimeout)
                {
                    FailClientStage("atlasduo_p1_travel_site0_timeout",
                        $"Channel 63 travel to Site {P1Site} timed out (target={Fmt(Conquest.Site(P1Site))})");
                }
                break;

            case "p1_travel_post3":
            {
                bool cooled = _tick >= _lastTravelTick + StarRoutesCooldownWait;
                bool canRetry = _p1TravelRetries > 0 && _p1TravelRetries < 3 && _tick >= _lastTravelTick + 120;
                if ((_p1TravelRetries == 0 && cooled) || canRetry)
                {
                    _p1TravelRetries++;
                    SendChannel63Travel(TravelActionPost, P1Faction, "p1_post3");
                }
                if (_p1TravelRetries > 0 && Conquest.At(Me, P1Faction, 260f))
                {
                    _p1TraveledPost3 = true;
                    Guard.Log("atlasduo_p1_arrived_post3", new
                    {
                        pos = Arr(Me.Bottom),
                        dist = MathF.Round(Vector2.Distance(Me.Bottom, Conquest.Post(P1Faction)), 1)
                    });
                    SetStage("p1_envoy_wait");
                }
                else if (_stageTick > StarRoutesCooldownWait + TravelTimeout)
                {
                    FailClientStage("atlasduo_p1_travel_post3_timeout",
                        $"Channel 63 travel to Post {P1Faction} timed out (target={Fmt(Conquest.Post(P1Faction))})");
                }
                break;
            }

            case "p1_envoy_wait":
                if (TryFindEnvoy(P1Faction, out NPC envoy3, out float dist3) && dist3 <= 260f)
                {
                    _p1SawEnvoy3 = true;
                    Guard.Log("atlasduo_p1_saw_envoy3", new { who = envoy3.whoAmI, dist = MathF.Round(dist3, 1) });
                    SetStage("p1_envoy_accept");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_envoy_wait_timeout",
                        $"Timed out waiting for EnvoysEmissary faction {P1Faction} near Post {P1Faction}");
                }
                break;

            case "p1_envoy_accept":
                if (_stageTick == 10 || _stageTick == 130)
                    Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, P1Faction);

                if (Conquest.Rank(Me, P1Faction) >= 1)
                {
                    _p1EnvoyRank1 = Conquest.Rank(Me, P1Faction) == 1;
                    Guard.Log("atlasduo_p1_envoy_rank1", new { rank = Conquest.Rank(Me, P1Faction) });
                    SetStage("p1_envoy_turnin");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_envoy_accept_timeout",
                        $"Timed out waiting for Envoy {P1Faction} Rank 0 -> 1 sync");
                }
                break;

            case "p1_envoy_turnin":
                if (_stageTick == 10)
                    SyncClientEquipmentAndControls();

                if (_stageTick == EnvoyGateWait || _stageTick == EnvoyGateWait + 120)
                    Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, P1Faction);

                if (Conquest.Rank(Me, P1Faction) >= 2)
                {
                    _p1EnvoyRank2 = true;
                    Guard.Log("atlasduo_p1_envoy_rank2", new { rank = Conquest.Rank(Me, P1Faction), suited = Conquest.Suited(Me) });
                    SetStage("p1_wait_server_rank3");
                }
                else if (_stageTick > EnvoyGateWait + SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_envoy_turnin_timeout",
                        $"Timed out waiting for Envoy {P1Faction} Rank 1 -> 2 turn-in (suited={Conquest.Suited(Me)})");
                }
                break;

            case "p1_wait_server_rank3":
                if (Conquest.Rank(Me, P1Faction) == 3 && Conquest.Count(Me) == 1 && Conquest.Won(LateJoinRouteBit))
                {
                    _p1SealRank3 = true;
                    _p1SawLateJoinBit = true;
                    if (_p1SealRewardTick < 0)
                        _p1SealRewardTick = _stageTick;
                    _p1SealRewardsFound = Math.Max(_p1SealRewardsFound, CountSealRewards(Me, P1Faction));

                    if (_p1SealRewardsFound >= 4 || _stageTick >= _p1SealRewardTick + 90)
                    {
                        Guard.Log("atlasduo_p1_rank3_confirmed", new
                        {
                            rank = Conquest.Rank(Me, P1Faction),
                            count = Conquest.Count(Me),
                            rewards = _p1SealRewardsFound,
                            atlasComplete = AtlasIndex.Complete(Me, 2, P1Faction)
                        });
                        _p1TravelRetries = 0;
                        SetStage("p1_travel_back");
                    }
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_rank3_timeout",
                        $"Timed out waiting for server Rank 2 -> 3 & route bit {LateJoinRouteBit}");
                }
                break;

            case "p1_travel_back":
            {
                bool cooled = _tick >= _lastTravelTick + StarRoutesCooldownWait;
                bool canRetry = _p1TravelRetries > 0 && _p1TravelRetries < 3 && _tick >= _lastTravelTick + 120;
                if ((_p1TravelRetries == 0 && cooled) || canRetry)
                {
                    _p1TravelRetries++;
                    SendChannel63Travel(TravelActionBack, 0, "p1_back");
                }
                if (_p1TravelRetries > 0 && Vector2.Distance(Me.Bottom, _spawnPos) <= 260f)
                {
                    _p1ReturnedSpawn = true;
                    Guard.Log("atlasduo_p1_returned_spawn", new
                    {
                        pos = Arr(Me.Bottom),
                        dist = MathF.Round(Vector2.Distance(Me.Bottom, _spawnPos), 1)
                    });
                    _p1TravelRetries = 0;
                    SetStage("p1_travel_exp_site");
                }
                else if (_stageTick > StarRoutesCooldownWait + TravelTimeout)
                {
                    FailClientStage("atlasduo_p1_travel_back_timeout",
                        $"Channel 63 return to spawn timed out (spawn={Fmt(_spawnPos)})");
                }
                break;
            }

            case "p1_travel_exp_site":
            {
                bool cooled = _tick >= _lastTravelTick + StarRoutesCooldownWait;
                bool canRetry = _p1TravelRetries > 0 && _p1TravelRetries < 3 && _tick >= _lastTravelTick + 120;
                if ((_p1TravelRetries == 0 && cooled) || canRetry)
                {
                    _p1TravelRetries++;
                    SendChannel63Travel(TravelActionSite, ExpSite, "p1_exp_site");
                }
                if (_p1TravelRetries > 0 && Conquest.Near(Me, ExpSite, 400f))
                {
                    _p1TraveledExpSite = true;
                    Guard.Log("atlasduo_p1_arrived_exp_site", new { pos = Arr(Me.Bottom) });
                    _p1TravelRetries = 0;
                    SetStage("p1_travel_exp_post");
                }
                else if (_stageTick > StarRoutesCooldownWait + TravelTimeout)
                {
                    FailClientStage("atlasduo_p1_travel_exp_site_timeout",
                        $"Channel 63 travel to Site {ExpSite} timed out");
                }
                break;
            }

            case "p1_travel_exp_post":
            {
                bool cooled = _tick >= _lastTravelTick + StarRoutesCooldownWait;
                bool canRetry = _p1TravelRetries > 0 && _p1TravelRetries < 3 && _tick >= _lastTravelTick + 120;
                if ((_p1TravelRetries == 0 && cooled) || canRetry)
                {
                    _p1TravelRetries++;
                    SendChannel63Travel(TravelActionPost, _expFaction, "p1_exp_post");
                }
                if (_p1TravelRetries > 0 && Conquest.At(Me, _expFaction, 260f))
                {
                    _p1TraveledExpPost = true;
                    Guard.Log("atlasduo_p1_arrived_exp_post", new { expFaction = _expFaction, pos = Arr(Me.Bottom) });
                    SetStage("p1_exp_start");
                }
                else if (_stageTick > StarRoutesCooldownWait + TravelTimeout)
                {
                    FailClientStage("atlasduo_p1_travel_exp_post_timeout",
                        $"Channel 63 travel to expedition post {_expFaction} timed out");
                }
                break;
            }

            case "p1_exp_start":
            {
                if (_stageTick == 20 || _stageTick == 140)
                    Conquest.Send(ReliquaryChannel, ReliquaryActionStart, ExpSite);

                ReliquarySystem rel = ReliquarySystem.Instance;
                if (rel is { Active: true, Phase: ReliquaryPhase.Active, SiteId: ExpSite } && rel.NodeCount >= 7)
                {
                    _expBreakerIdx = FindNearestWorksBreaker(rel, out float breakerDist);
                    if (_expBreakerIdx >= 0 && breakerDist <= 210f && Conquest.Busy)
                    {
                        _p1ExpStarted = true;
                        _expSerial = rel.Serial;
                        Guard.Log("atlasduo_p1_exp_started", new
                        {
                            siteId = rel.SiteId,
                            serial = rel.Serial,
                            nodes = rel.NodeCount,
                            breakerIdx = _expBreakerIdx,
                            breakerDist = MathF.Round(breakerDist, 1),
                            status = Conquest.Status(ReliquaryChannel, Me, ExpSite)
                        });
                        SetStage("p1_wait_late_join");
                    }
                    else if (_stageTick > 60)
                    {
                        FailClientStage("atlasduo_p1_exp_breaker_missing",
                            $"Reliquary Works started but no WorksBreaker within 210px (idx={_expBreakerIdx}, dist={breakerDist:0.0})");
                    }
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_exp_start_timeout",
                        $"Timed out waiting for Reliquary Works (Channel 9, Site {ExpSite}) to activate");
                }
                break;
            }

            case "p1_wait_late_join":
            {
                Player p2 = Main.player.FirstOrDefault(p => p.active && p.whoAmI != Me.whoAmI && p.name == P2Name);
                if (p2 != null)
                {
                    if (!_p1SawP2Active)
                    {
                        _p1SawP2Active = true;
                        _p1SawP2Tick = _stageTick;
                        _p1PeerRankIsolated = Conquest.Rank(p2, P1Faction) == 0 && Conquest.Rank(p2, P2Faction) == 0;
                        Guard.Log("atlasduo_p1_saw_p2", new
                        {
                            p2Who = p2.whoAmI,
                            p2Selected = p2.selectedItem,
                            peerRankIsolated = _p1PeerRankIsolated
                        });
                    }

                    bool p2ReadySignal = p2.selectedItem == SlotP2ReadyForInteract;
                    bool fallbackElapsed = _p1SawP2Tick >= 0 && (_stageTick - _p1SawP2Tick) >= 360;
                    if (p2ReadySignal || fallbackElapsed)
                    {
                        Guard.Log("atlasduo_p1_proceed_interact", new { p2ReadySignal, fallbackElapsed });
                        SetStage("p1_exp_interact");
                    }
                }
                else if (_stageTick > LateJoinWaitTimeout)
                {
                    FailClientStage("atlasduo_p1_late_join_timeout",
                        $"Timed out waiting {LateJoinWaitTimeout} ticks for late-joining P2 ({P2Name})");
                }
                break;
            }

            case "p1_exp_interact":
            {
                if (_stageTick == 10 || _stageTick == 130)
                    Conquest.Send(ReliquaryChannel, ReliquaryActionInteract, _expBreakerIdx + 1);

                ReliquarySystem rel = ReliquarySystem.Instance;
                if (rel is { Active: true, SiteId: ExpSite } &&
                    rel.ObjectiveCount >= 4 &&
                    _expBreakerIdx >= 0 && _expBreakerIdx < rel.NodeCount &&
                    rel.Nodes[_expBreakerIdx].State == 1)
                {
                    _p1ExpInteracted = true;
                    _expMaxObjective = rel.ObjectiveCount;
                    Guard.Log("atlasduo_p1_exp_interacted", new
                    {
                        breakerIdx = _expBreakerIdx,
                        objective = rel.ObjectiveCount,
                        goal = rel.ObjectiveGoal
                    });
                    SetStage("p1_exp_wait_p2_observe_interact");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_exp_interact_timeout",
                        $"Timed out waiting for Reliquary WorksBreaker {_expBreakerIdx} interaction (ObjectiveCount >= 4)");
                }
                break;
            }

            case "p1_exp_wait_p2_observe_interact":
            {
                Player p2 = Main.player.FirstOrDefault(p => p.active && p.whoAmI != Me.whoAmI && p.name == P2Name);
                bool p2ObservedSignal = p2 != null && p2.selectedItem == SlotP2ObservedInteract;
                if (p2ObservedSignal || _stageTick >= 180)
                {
                    Guard.Log("atlasduo_p1_proceed_abort", new { p2ObservedSignal, stageTick = _stageTick });
                    SetStage("p1_exp_abort");
                }
                break;
            }

            case "p1_exp_abort":
            {
                if (_stageTick == 10 || _stageTick == 130)
                    Conquest.Send(ReliquaryChannel, ReliquaryActionWithdraw, 0);

                ReliquarySystem rel = ReliquarySystem.Instance;
                if (rel is { Active: false, Phase: ReliquaryPhase.Idle, NodeCount: 0 } && !Conquest.Busy)
                {
                    _p1ExpAborted = true;
                    _p1ExpWonBitAfterAbort = Conquest.Won(ExpWinBit);
                    Guard.Log("atlasduo_p1_exp_aborted", new { wonBitAfterAbort = _p1ExpWonBitAfterAbort });
                    SetStage("p1_wait_complete");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p1_exp_abort_timeout",
                        "Timed out waiting for Reliquary Withdraw (Channel 9 Action 3) to return to Idle");
                }
                break;
            }

            case "p1_wait_complete":
                if (Conquest.Won(CompleteRouteBit))
                {
                    if (_p1CompleteTick < 0)
                        _p1CompleteTick = _stageTick;
                    if (_stageTick >= _p1CompleteTick + 15)
                    {
                        _p1SawCompleteBit = true;
                        _p1FinalIsolationOk =
                            Conquest.Rank(Me, P1Faction) == 3 &&
                            Conquest.Rank(Me, P2Faction) == 0 &&
                            Conquest.Count(Me) == 1 &&
                            AtlasIndex.Complete(Me, 2, P1Faction) &&
                            !AtlasIndex.Complete(Me, 2, P2Faction) &&
                            !Conquest.Busy &&
                            ReliquarySystem.Instance is { Active: false, Phase: ReliquaryPhase.Idle };

                        FinishClient(passed: true, "AtlasDuo P1 verification finished cleanly");
                    }
                }
                else if (_stageTick > 4800)
                {
                    FailClientStage("atlasduo_p1_wait_complete_timeout",
                        $"Timed out waiting for Host completion signal (route bit {CompleteRouteBit}) while P2 runs");
                }
                break;
        }
    }

    private static int FindNearestWorksBreaker(ReliquarySystem rel, out float bestDist)
    {
        bestDist = float.MaxValue;
        int bestIdx = -1;
        for (int i = 0; i < rel.NodeCount; i++)
        {
            if (rel.Nodes[i].Kind != ReliquaryNodeKind.WorksBreaker) continue;
            float d = Vector2.Distance(Me.Center, rel.Nodes[i].Position - Vector2.UnitY * 26f);
            if (d < bestDist)
            {
                bestDist = d;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    // ==================== P2 (LATE-JOINING CLIENT: VanguardB) ====================

    private void TickP2()
    {
        if (!Me.active) return;
        MaintainClientVitals();

        if (_tick > P2TotalTimeout)
        {
            FailClientStage("atlasduo_p2_total_timeout", $"P2 exceeded total bound ({P2TotalTimeout} ticks)");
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
                ReliquarySystem rel = ReliquarySystem.Instance;
                bool worldSynced =
                    _stageTick >= 20 &&
                    BastionMap.PlacedSiteCount == Conquest.Sites &&
                    BastionMap.PlacedPostCount == Conquest.Factions &&
                    Conquest.Won(LateJoinRouteBit) &&
                    rel is { Active: true, Phase: ReliquaryPhase.Active, SiteId: ExpSite };

                if (worldSynced)
                {
                    CaptureBastionSnapshot(out string bastionDetail);
                    _p2LateJoinBastionsOk = _allBastionsValid && (Conquest.Rank(Me, 27) == 0 && !AtlasIndex.Complete(Me, 0, 0));
                    _p2LateJoinRouteBitOk = Conquest.Won(LateJoinRouteBit) && !Conquest.Won(CompleteRouteBit);
                    _p2ClientAdvanceRejected = !Conquest.Advance(Me, P2Faction, 0);

                    Player p1 = Main.player.FirstOrDefault(p => p.active && p.whoAmI != Me.whoAmI && p.name == P1Name);
                    _p2PeerRankIsolated = p1 != null && Conquest.Rank(p1, P1Faction) == 0;
                    _p2LateJoinLedgerIsolated =
                        Conquest.Rank(Me, P1Faction) == 0 &&
                        Conquest.Rank(Me, P2Faction) == 0 &&
                        Conquest.Count(Me) == 0 &&
                        !AtlasIndex.Complete(Me, 2, P1Faction) &&
                        _p2ClientAdvanceRejected &&
                        _p2PeerRankIsolated;

                    _expSerial = rel.Serial;
                    _p2LateJoinExpActiveOk =
                        rel.Active &&
                        rel.Phase == ReliquaryPhase.Active &&
                        rel.SiteId == ExpSite &&
                        rel.Serial > 0 &&
                        rel.NodeCount >= 7 &&
                        rel.ObjectiveCount == 0 &&
                        Conquest.Busy;

                    Guard.RecordCheck("atlasduo_p2_late_join_bastions", _p2LateJoinBastionsOk, bastionDetail);
                    Guard.RecordCheck("atlasduo_p2_late_join_ledger_and_routes",
                        _p2LateJoinRouteBitOk && _p2LateJoinLedgerIsolated,
                        $"won23={Conquest.Won(LateJoinRouteBit)}, won25={Conquest.Won(CompleteRouteBit)}, myF3={Conquest.Rank(Me, P1Faction)}, myF18={Conquest.Rank(Me, P2Faction)}, myCount={Conquest.Count(Me)}, peerIsolated={_p2PeerRankIsolated}, clientAdvanceBlocked={_p2ClientAdvanceRejected}");
                    Guard.RecordCheck("atlasduo_p2_late_join_expedition", _p2LateJoinExpActiveOk,
                        $"active={rel.Active}, phase={rel.Phase}, siteId={rel.SiteId}, serial={rel.Serial}, nodes={rel.NodeCount}, obj={rel.ObjectiveCount}/{rel.ObjectiveGoal}, busy={Conquest.Busy}");

                    SetStage("p2_busy_travel_block");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p2_late_join_timeout",
                        "Timed out waiting for late-join world sync (5 sites, 34 posts, route bit 23, active Reliquary Works)");
                }
                break;
            }

            case "p2_busy_travel_block":
                if (_stageTick == 10 && !_p2BusyTravelAttempted)
                {
                    _p2BusyTravelAttempted = true;
                    _p2BeforeBusyTravelPos = Me.Bottom;
                    SendChannel63Travel(TravelActionSite, P2Site, "p2_blocked_while_busy");
                }
                if (_stageTick >= 65)
                {
                    float drift = Vector2.Distance(Me.Bottom, _p2BeforeBusyTravelPos);
                    _p2BusyTravelBlocked = drift <= 120f && !Conquest.Near(Me, P2Site, 300f);
                    Guard.Log("atlasduo_p2_busy_travel_result", new
                    {
                        blocked = _p2BusyTravelBlocked,
                        drift = MathF.Round(drift, 1),
                        busy = Conquest.Busy
                    });

                    // Signal P1 that P2 finished late-join checks and is ready for Reliquary interaction
                    Me.selectedItem = SlotP2ReadyForInteract;
                    NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                    SetStage("p2_observe_exp_interact");
                }
                break;

            case "p2_observe_exp_interact":
            {
                ReliquarySystem rel = ReliquarySystem.Instance;
                if (rel is { Active: true, SiteId: ExpSite } && rel.ObjectiveCount >= 4)
                {
                    _p2SawExpInteract = true;
                    _expMaxObjective = rel.ObjectiveCount;
                    Guard.Log("atlasduo_p2_saw_exp_interact", new
                    {
                        objective = rel.ObjectiveCount,
                        goal = rel.ObjectiveGoal,
                        serial = rel.Serial
                    });

                    // Signal P1 that P2 observed ObjectiveCount >= 4 so P1 can withdraw
                    Me.selectedItem = SlotP2ObservedInteract;
                    NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
                    SetStage("p2_observe_exp_abort");
                }
                else if (_stageTick > 720)
                {
                    FailClientStage("atlasduo_p2_observe_exp_interact_timeout",
                        "Timed out waiting to observe P1 Reliquary WorksBreaker interaction (ObjectiveCount >= 4)");
                }
                break;
            }

            case "p2_observe_exp_abort":
            {
                ReliquarySystem rel = ReliquarySystem.Instance;
                if (rel is { Active: false, Phase: ReliquaryPhase.Idle, NodeCount: 0 } && !Conquest.Busy)
                {
                    _p2SawExpAbort = true;
                    _p2ExpWonBitAfterAbort = Conquest.Won(ExpWinBit);
                    Me.selectedItem = SlotEmptyHand;
                    SyncClientEquipmentAndControls();
                    Guard.Log("atlasduo_p2_saw_exp_abort", new { wonBitAfterAbort = _p2ExpWonBitAfterAbort });
                    _p2TravelRetries = 0;
                    SetStage("p2_travel_site1");
                }
                else if (_stageTick > 720)
                {
                    FailClientStage("atlasduo_p2_observe_exp_abort_timeout",
                        "Timed out waiting to observe Reliquary Withdraw return to Idle");
                }
                break;
            }

            case "p2_travel_site1":
            {
                bool cooled = _tick >= _lastTravelTick + StarRoutesCooldownWait && _stageTick >= 20;
                bool canRetry = _p2TravelRetries > 0 && _p2TravelRetries < 3 && _tick >= _lastTravelTick + 120;
                if ((_p2TravelRetries == 0 && cooled) || canRetry)
                {
                    _p2TravelRetries++;
                    SendChannel63Travel(TravelActionSite, P2Site, "p2_site1");
                }
                if (_p2TravelRetries > 0 && Conquest.Near(Me, P2Site, 400f))
                {
                    _p2TraveledSite1 = true;
                    Guard.Log("atlasduo_p2_arrived_site1", new
                    {
                        pos = Arr(Me.Bottom),
                        dist = MathF.Round(Vector2.Distance(Me.Bottom, Conquest.Site(P2Site)), 1)
                    });
                    _p2TravelRetries = 0;
                    SetStage("p2_travel_post18");
                }
                else if (_stageTick > StarRoutesCooldownWait + TravelTimeout)
                {
                    FailClientStage("atlasduo_p2_travel_site1_timeout",
                        $"Channel 63 travel to Site {P2Site} timed out (target={Fmt(Conquest.Site(P2Site))})");
                }
                break;
            }

            case "p2_travel_post18":
            {
                bool cooled = _tick >= _lastTravelTick + StarRoutesCooldownWait;
                bool canRetry = _p2TravelRetries > 0 && _p2TravelRetries < 3 && _tick >= _lastTravelTick + 120;
                if ((_p2TravelRetries == 0 && cooled) || canRetry)
                {
                    _p2TravelRetries++;
                    SendChannel63Travel(TravelActionPost, P2Faction, "p2_post18");
                }
                if (_p2TravelRetries > 0 && Conquest.At(Me, P2Faction, 260f))
                {
                    _p2TraveledPost18 = true;
                    Guard.Log("atlasduo_p2_arrived_post18", new
                    {
                        pos = Arr(Me.Bottom),
                        dist = MathF.Round(Vector2.Distance(Me.Bottom, Conquest.Post(P2Faction)), 1)
                    });
                    SetStage("p2_envoy_wait");
                }
                else if (_stageTick > StarRoutesCooldownWait + TravelTimeout)
                {
                    FailClientStage("atlasduo_p2_travel_post18_timeout",
                        $"Channel 63 travel to Post {P2Faction} timed out (target={Fmt(Conquest.Post(P2Faction))})");
                }
                break;
            }

            case "p2_envoy_wait":
                if (TryFindEnvoy(P2Faction, out NPC envoy18, out float dist18) && dist18 <= 260f)
                {
                    _p2SawEnvoy18 = true;
                    Guard.Log("atlasduo_p2_saw_envoy18", new { who = envoy18.whoAmI, dist = MathF.Round(dist18, 1) });
                    SetStage("p2_envoy_accept");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p2_envoy_wait_timeout",
                        $"Timed out waiting for EnvoysEmissary faction {P2Faction} near Post {P2Faction}");
                }
                break;

            case "p2_envoy_accept":
                if (_stageTick == 10 || _stageTick == 130)
                    Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, P2Faction);

                if (Conquest.Rank(Me, P2Faction) >= 1)
                {
                    _p2EnvoyRank1 = Conquest.Rank(Me, P2Faction) == 1;
                    Guard.Log("atlasduo_p2_envoy_rank1", new { rank = Conquest.Rank(Me, P2Faction) });
                    SetStage("p2_envoy_turnin");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p2_envoy_accept_timeout",
                        $"Timed out waiting for Envoy {P2Faction} Rank 0 -> 1 sync");
                }
                break;

            case "p2_envoy_turnin":
                if (_stageTick == 10)
                    SyncClientEquipmentAndControls();

                if (_stageTick == EnvoyGateWait || _stageTick == EnvoyGateWait + 120)
                    Conquest.Send(EnvoysSystem.ChannelId, EnvoysSystem.ActionInteract, P2Faction);

                if (Conquest.Rank(Me, P2Faction) >= 2)
                {
                    _p2EnvoyRank2 = true;
                    Guard.Log("atlasduo_p2_envoy_rank2", new { rank = Conquest.Rank(Me, P2Faction) });
                    SetStage("p2_wait_server_rank3");
                }
                else if (_stageTick > EnvoyGateWait + SyncTimeout)
                {
                    FailClientStage("atlasduo_p2_envoy_turnin_timeout",
                        $"Timed out waiting for Envoy {P2Faction} Rank 1 -> 2 turn-in (PowerSword count={FrontHelpers.CountInventoryItem(Me, _powerSwordType)})");
                }
                break;

            case "p2_wait_server_rank3":
                if (Conquest.Rank(Me, P2Faction) == 3 && Conquest.Count(Me) == 1)
                {
                    _p2SealRank3 = true;
                    if (_p2SealRewardTick < 0)
                        _p2SealRewardTick = _stageTick;
                    _p2SealRewardsFound = Math.Max(_p2SealRewardsFound, CountSealRewards(Me, P2Faction));

                    if (_p2SealRewardsFound >= 4 || _stageTick >= _p2SealRewardTick + 90)
                    {
                        Guard.Log("atlasduo_p2_rank3_confirmed", new
                        {
                            rank = Conquest.Rank(Me, P2Faction),
                            count = Conquest.Count(Me),
                            rewards = _p2SealRewardsFound,
                            atlasComplete = AtlasIndex.Complete(Me, 2, P2Faction)
                        });
                        _p2TravelRetries = 0;
                        SetStage("p2_travel_back");
                    }
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p2_rank3_timeout",
                        $"Timed out waiting for server Rank 2 -> 3 on faction {P2Faction}");
                }
                break;

            case "p2_travel_back":
            {
                bool cooled = _tick >= _lastTravelTick + StarRoutesCooldownWait;
                bool canRetry = _p2TravelRetries > 0 && _p2TravelRetries < 3 && _tick >= _lastTravelTick + 120;
                if ((_p2TravelRetries == 0 && cooled) || canRetry)
                {
                    _p2TravelRetries++;
                    SendChannel63Travel(TravelActionBack, 0, "p2_back");
                }
                if (_p2TravelRetries > 0 && Vector2.Distance(Me.Bottom, _spawnPos) <= 260f)
                {
                    _p2ReturnedSpawn = true;
                    Guard.Log("atlasduo_p2_returned_spawn", new
                    {
                        pos = Arr(Me.Bottom),
                        dist = MathF.Round(Vector2.Distance(Me.Bottom, _spawnPos), 1)
                    });
                    SetStage("p2_wait_complete");
                }
                else if (_stageTick > StarRoutesCooldownWait + TravelTimeout)
                {
                    FailClientStage("atlasduo_p2_travel_back_timeout",
                        $"Channel 63 return to spawn timed out (spawn={Fmt(_spawnPos)})");
                }
                break;
            }

            case "p2_wait_complete":
                if (Conquest.Won(CompleteRouteBit))
                {
                    _p2SawCompleteBit = true;
                    _p2FinalIsolationOk =
                        Conquest.Rank(Me, P2Faction) == 3 &&
                        Conquest.Rank(Me, P1Faction) == 0 &&
                        Conquest.Count(Me) == 1 &&
                        AtlasIndex.Complete(Me, 2, P2Faction) &&
                        !AtlasIndex.Complete(Me, 2, P1Faction) &&
                        !Conquest.Busy &&
                        ReliquarySystem.Instance is { Active: false, Phase: ReliquaryPhase.Idle };

                    FinishClient(passed: true, "AtlasDuo P2 verification finished cleanly");
                }
                else if (_stageTick > SyncTimeout)
                {
                    FailClientStage("atlasduo_p2_wait_complete_timeout",
                        $"Timed out waiting for Host completion signal (route bit {CompleteRouteBit})");
                }
                break;
        }
    }

    // ==================== CLIENT FINALIZATION & CONTROLS ====================

    private void FinishClient(bool passed, string reason)
    {
        if (_exiting) return;
        _exiting = true;

        int myRankF3 = Conquest.Rank(Me, P1Faction);
        int myRankF18 = Conquest.Rank(Me, P2Faction);
        int myCount = Conquest.Count(Me);

        if (IsP1)
        {
            Guard.RecordCheck("atlasduo_p1_travel_and_envoy",
                _p1TraveledSite0 && _p1TraveledPost3 && _p1SawEnvoy3 && _p1ReturnedSpawn && _p1TraveledExpSite && _p1TraveledExpPost,
                $"site0={_p1TraveledSite0}, post3={_p1TraveledPost3}, envoy3={_p1SawEnvoy3}, back={_p1ReturnedSpawn}, expSite={_p1TraveledExpSite}, expPost({_expFaction})={_p1TraveledExpPost}");

            Guard.RecordCheck("atlasduo_p1_ledger_progression",
                _p1EnvoyRank1 && _p1EnvoyRank2 && _p1SealRank3 && _p1SealRewardsFound >= 4 && _p1SawLateJoinBit,
                $"rank1={_p1EnvoyRank1}, rank2={_p1EnvoyRank2}, rank3={_p1SealRank3}, rewards={_p1SealRewardsFound}/4, won23={_p1SawLateJoinBit}");

            Guard.RecordCheck("atlasduo_p1_expedition_start_interact_abort",
                _p1ExpStarted && _p1ExpInteracted && _expMaxObjective >= 4 && _p1ExpAborted && !_p1ExpWonBitAfterAbort,
                $"started={_p1ExpStarted}, serial={_expSerial}, interacted={_p1ExpInteracted}, maxObj={_expMaxObjective}, aborted={_p1ExpAborted}, wonBitAfterAbort={_p1ExpWonBitAfterAbort}");

            Guard.RecordCheck("atlasduo_p1_isolation_and_complete",
                _p1SawP2Active && _p1PeerRankIsolated && _p1SawCompleteBit && _p1FinalIsolationOk,
                $"sawP2={_p1SawP2Active}, peerIsolated={_p1PeerRankIsolated}, won25={_p1SawCompleteBit}, finalIsolation={_p1FinalIsolationOk}, f3={myRankF3}, f18={myRankF18}, cnt={myCount}");

            Guard.WriteResult(passed, reason, new
            {
                ticks = _tick,
                stage = _stage,
                whoAmI = Me.whoAmI,
                lang = Language.ActiveCulture.Name,
                expectedLang = Guard.ExpectedLang,
                siteCount = _siteCount,
                postCount = _postCount,
                siteCoords = _siteCoords.Select(Arr).ToArray(),
                post3Coord = Arr(_post3Coord),
                post18Coord = Arr(_post18Coord),
                expPostCoord = Arr(_expPostCoord),
                lateJoinRouteBit = LateJoinRouteBit,
                sawLateJoinRouteBit = _p1SawLateJoinBit,
                completeRouteBit = CompleteRouteBit,
                sawCompleteRouteBit = _p1SawCompleteBit,
                expSite = ExpSite,
                expFaction = _expFaction,
                expSerial = _expSerial,
                expSawActive = _p1ExpStarted,
                expMaxObjective = _expMaxObjective,
                expSawAbortIdle = _p1ExpAborted,
                expWonBitAfterAbort = _p1ExpWonBitAfterAbort,
                p1RankF3 = myRankF3,
                p1RankF18 = myRankF18,
                p1Count = myCount,
                p2RankF18 = 0,
                p2RankF3 = 0,
                sealRewardsFound = _p1SealRewardsFound
            });
        }
        else
        {
            Guard.RecordCheck("atlasduo_p2_busy_travel_block",
                _p2BusyTravelAttempted && _p2BusyTravelBlocked,
                $"attempted={_p2BusyTravelAttempted}, blocked={_p2BusyTravelBlocked}");

            Guard.RecordCheck("atlasduo_p2_expedition_sync_and_abort",
                _p2LateJoinExpActiveOk && _p2SawExpInteract && _expMaxObjective >= 4 && _p2SawExpAbort && !_p2ExpWonBitAfterAbort,
                $"lateJoinActive={_p2LateJoinExpActiveOk}, serial={_expSerial}, sawInteract={_p2SawExpInteract}, maxObj={_expMaxObjective}, sawAbort={_p2SawExpAbort}, wonBitAfterAbort={_p2ExpWonBitAfterAbort}");

            Guard.RecordCheck("atlasduo_p2_travel_and_envoy",
                _p2TraveledSite1 && _p2TraveledPost18 && _p2SawEnvoy18 && _p2ReturnedSpawn,
                $"site1={_p2TraveledSite1}, post18={_p2TraveledPost18}, envoy18={_p2SawEnvoy18}, back={_p2ReturnedSpawn}");

            Guard.RecordCheck("atlasduo_p2_ledger_and_isolation",
                _p2EnvoyRank1 && _p2EnvoyRank2 && _p2SealRank3 && _p2SealRewardsFound >= 4 && _p2SawCompleteBit && _p2FinalIsolationOk,
                $"rank1={_p2EnvoyRank1}, rank2={_p2EnvoyRank2}, rank3={_p2SealRank3}, rewards={_p2SealRewardsFound}/4, won25={_p2SawCompleteBit}, finalIsolation={_p2FinalIsolationOk}, f18={myRankF18}, f3={myRankF3}, cnt={myCount}");

            Guard.WriteResult(passed, reason, new
            {
                ticks = _tick,
                stage = _stage,
                whoAmI = Me.whoAmI,
                lang = Language.ActiveCulture.Name,
                expectedLang = Guard.ExpectedLang,
                siteCount = _siteCount,
                postCount = _postCount,
                siteCoords = _siteCoords.Select(Arr).ToArray(),
                post3Coord = Arr(_post3Coord),
                post18Coord = Arr(_post18Coord),
                expPostCoord = Arr(_expPostCoord),
                lateJoinRouteBit = LateJoinRouteBit,
                sawLateJoinRouteBit = _p2LateJoinRouteBitOk,
                completeRouteBit = CompleteRouteBit,
                sawCompleteRouteBit = _p2SawCompleteBit,
                expSite = ExpSite,
                expFaction = _expFaction,
                expSerial = _expSerial,
                expSawActive = _p2LateJoinExpActiveOk,
                expMaxObjective = _expMaxObjective,
                expSawAbortIdle = _p2SawExpAbort,
                expWonBitAfterAbort = _p2ExpWonBitAfterAbort,
                p2RankF18 = myRankF18,
                p2RankF3 = myRankF3,
                p2Count = myCount,
                p1RankF3 = 0,
                p1RankF18 = 0,
                sealRewardsFound = _p2SealRewardsFound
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

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if (Active && !IsHost)
            matrix.Zoom = Vector2.One;
    }
}

public sealed class AtlasDuoPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        AtlasDuoLab.Current?.ApplyControls(Player);
    }

    public override void PlayerDisconnect()
    {
        AtlasDuoLab.Current?.OnServerPlayerDisconnect(Player.whoAmI);
    }
}
