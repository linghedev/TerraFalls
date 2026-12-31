using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

public sealed partial class Check : ModSystem
{
    private const int ConvoyLab_WatchChannel = 4;
    private const int ConvoyLab_ConvoyChannel = 6;
    private const int ConvoyLab_TravelChannel = 63;

    private const int ConvoyLab_WatchRescueBit = 0;
    private const int ConvoyLab_WatchHoldBit = 1;
    private const int ConvoyLab_ConvoyFinaleBit = 7;

    private const int ConvoyLab_CmdThrottleWait = 15;
    private const float ConvoyLab_ArenaScanRadius = 2400f;

    private static readonly int[] ConvoyLab_CityPosts = [24, 25, 3, 6, 1, 15];

    private static readonly Vector2[] ConvoyLab_RescueSweepOffsets =
    [
        new Vector2(-264f, -168f),
        new Vector2(276f, -32f),
        new Vector2(224f, -192f),
        new Vector2(-296f, 96f),
        new Vector2(328f, 112f),
        new Vector2(-220f, 0f),
        new Vector2(220f, 0f)
    ];

    private IEnumerable<int> TestConvoy()
    {
        bool run0 = ConvoyLab_InRange(0);
        bool run1 = ConvoyLab_InRange(1);
        bool run2 = ConvoyLab_InRange(2);

        Vector2[] sites = new Vector2[Conquest.Sites];
        bool[] skyVariants = new bool[Conquest.Sites];
        int[] siteCoords = new int[Conquest.Sites * 2];
        for (int s = 0; s < Conquest.Sites; s++)
        {
            sites[s] = Conquest.Site(s);
            skyVariants[s] = BastionMap.IsSkyVariant(s);
            siteCoords[s * 2] = (int)sites[s].X;
            siteCoords[s * 2 + 1] = (int)sites[s].Y;
        }

        Log("convoy_lab_start", new
        {
            mode = Mode ?? "",
            offset = Offset,
            limit = Limit,
            run0,
            run1,
            run2,
            clean = Conquest.Clean(P),
            busy = Conquest.Busy,
            placedSites = BastionMap.PlacedSiteCount,
            siteCoords,
            skyVariants,
            fixtures = "none (no progression flags, gear, or armor fixtures used)",
            harnessAids = "parent probe invulnerability, HP/mana restore, Move, Strike, ClearFoes, natural spawn suppression"
        });

        if (!Conquest.Clean(P))
        {
            Checkpoint("convoy_lab_prereq_clean", false, "Conquest.Clean(P) is false; aborting live campaign tests.");
            yield break;
        }

        WatchSystem watch = WatchSystem.Current;
        ConvoySystem convoy = ConvoySystem.Current;
        bool modulesWired = watch != null
            && convoy != null
            && ReferenceEquals(Conquest.Module(ConvoyLab_WatchChannel), watch)
            && ReferenceEquals(Conquest.Module(ConvoyLab_ConvoyChannel), convoy);
        Checkpoint("convoy_lab_modules", modulesWired,
            modulesWired ? "Channel 4 (Watch) and Channel 6 (Convoy) resolved." : "WatchSystem or ConvoySystem missing from Conquest.Module.");
        if (!modulesWired)
            yield break;

        if (!run0 && !run1 && !run2)
        {
            Log("convoy_lab_empty_slice", new { offset = Offset, limit = Limit });
            yield break;
        }

        bool needSite0 = run0 || run1 || run2;
        bool needSite2 = run2;
        bool needSite3 = run2;
        bool sitesReady = (!needSite0 || sites[0] != Vector2.Zero)
            && (!needSite2 || sites[2] != Vector2.Zero)
            && (!needSite3 || sites[3] != Vector2.Zero);

        Checkpoint("convoy_lab_sites", sitesReady,
            $"PlacedSites={BastionMap.PlacedSiteCount} Site0={(sites[0] != Vector2.Zero)} Site2={(sites[2] != Vector2.Zero)} Site3={(sites[3] != Vector2.Zero)}");
        if (!sitesReady)
            yield break;

        if (run0)
        {
            foreach (int w in ConvoyLab_RunWatchRescue(sites[0]))
                yield return w;
        }

        if (run1)
        {
            foreach (int w in ConvoyLab_RunWatchHold(sites[0], alreadyTestedReplayCancel: run0))
                yield return w;
        }

        if (run2)
        {
            foreach (int w in ConvoyLab_RunConvoyCampaign(sites[0], sites[2], sites[3]))
                yield return w;
        }

        Log("convoy_lab_done", new
        {
            tick = Tick,
            wonWatchRescue = Conquest.Won(ConvoyLab_WatchRescueBit),
            wonWatchHold = Conquest.Won(ConvoyLab_WatchHoldBit),
            wonConvoyFinale = Conquest.Won(ConvoyLab_ConvoyFinaleBit),
            watchActive = WatchSystem.Current?.Active ?? false,
            convoyMode = ConvoySystem.Current?.Mode.ToString() ?? "None",
            convoyStageProgress = ConvoySystem.Current?.StageProgress ?? 0,
            busy = Conquest.Busy
        });
    }

    // =========================================================================
    // Campaign 0: Watch — Street Rescue (Channel 4, Branch 0 -> Win bit 0)
    // =========================================================================

    private IEnumerable<int> ConvoyLab_RunWatchRescue(Vector2 site0)
    {
        WatchSystem watch = WatchSystem.Current;
        ConvoySystem convoy = ConvoySystem.Current;
        Vector2 anchor = ConvoyLab_SnapFloor(site0, 30, 52, 16, 20);
        Vector2 vault = ConvoyLab_ResolveWatchVault(anchor);

        foreach (int w in ConvoyLab_WaitNotBusy(240))
            yield return w;

        ClearFoes();
        Move(vault);
        foreach (int w in ConvoyLab_WaitTicks(16))
            yield return w;

        // Idle chronicle & out-of-state skip sequencing check.
        string idleStatus = Conquest.Status(ConvoyLab_WatchChannel, P, 0);
        Conquest.Send(ConvoyLab_WatchChannel, 4, 0);
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;

        Conquest.Send(ConvoyLab_WatchChannel, 3, 0); // Skip while idle must be ignored.
        foreach (int w in ConvoyLab_WaitTicks(4))
            yield return w;
        bool idleSkipIgnored = !watch.Active && !watch.IsBattle;
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;

        bool preWon0 = Conquest.Won(ConvoyLab_WatchRescueBit);
        Conquest.Send(ConvoyLab_WatchChannel, 0, 0);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;

        bool started = watch.Active && watch.IsBattle && Conquest.NewBattle && Conquest.Busy;
        Checkpoint("watch_rescue_start", started,
            $"Active={watch.Active} IsBattle={watch.IsBattle} Busy={Conquest.Busy} IdleStatus='{idleStatus}'");
        if (!started)
            yield break;

        int[] cityPostCoords = new int[ConvoyLab_CityPosts.Length * 2];
        for (int i = 0; i < ConvoyLab_CityPosts.Length; i++)
        {
            Vector2 cp = Conquest.Post(ConvoyLab_CityPosts[i]);
            cityPostCoords[i * 2] = (int)cp.X;
            cityPostCoords[i * 2 + 1] = (int)cp.Y;
        }
        Log("watch_rescue_stage", new
        {
            tick = Tick,
            site0 = new[] { (int)site0.X, (int)site0.Y },
            anchor = new[] { (int)anchor.X, (int)anchor.Y },
            vault = new[] { (int)vault.X, (int)vault.Y },
            cityPosts = cityPostCoords
        });

        string pfxEntry = ConvoyLab_LocPrefix("Ascension.Watch.StatusEntryRescue");
        string pfxClash = ConvoyLab_LocPrefix("Ascension.Watch.StatusRescueProgress");
        string pfxBombAlert = ConvoyLab_LocPrefix("Ascension.Watch.StatusBombAlert");
        string pfxShock = ConvoyLab_LocPrefix("Ascension.Watch.StatusShockCycle");
        string pfxChampion = ConvoyLab_LocPrefix("Ascension.Watch.StatusChampion");
        string pfxWon = ConvoyLab_LocPrefix("Ascension.Watch.StatusWon");
        string pfxLost = ConvoyLab_LocPrefix("Ascension.Watch.StatusLost");

        string entryStatus = Conquest.Status(ConvoyLab_WatchChannel, P, 0);

        // Mutual exclusion check: starting Convoy while Watch is active must be rejected.
        Conquest.Send(ConvoyLab_ConvoyChannel, 0, 0);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool convoyBlocked = convoy.Mode == ConvoyMode.None;

        // First-run replay-skip guard: Action 3 must NOT skip EntryStorm before first clear.
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_WatchChannel, 3, 0);
        foreach (int w in ConvoyLab_WaitTicks(5))
            yield return w;
        bool firstRunSkipBlocked = preWon0 || (watch.Active && Conquest.Status(ConvoyLab_WatchChannel, P, 0) == entryStatus);

        Checkpoint("watch_rescue_sequencing", idleSkipIgnored && convoyBlocked && firstRunSkipBlocked,
            $"IdleSkipIgnored={idleSkipIgnored} ConvoyBlocked={convoyBlocked} FirstRunSkipBlocked={firstRunSkipBlocked} PreWon0={preWon0}");

        int bombType = ModContent.NPCType<WatchShockBomb>();
        int waveProjType = ModContent.ProjectileType<WatchShockWave>();
        int resolveBuff = ModContent.BuffType<WatchResolve>();

        bool sawStreetClash = false;
        bool sawBombShock = false;
        bool sawFinalPush = false;
        bool sawResolveBuff = false;
        bool sawShockWave = false;
        bool didInitialSweep = false;
        bool signalSent = false;
        bool wardSent = false;
        bool stillStreetTaken = false;
        bool stillShelterTaken = false;
        bool bombInterceptAttempted = false;
        bool bombShelterHeld = false;

        int shockBombCount = 0;
        int trackedBombWhoAmI = -1;
        int observedBombCycle = 0;
        int bombShelterWaitTicks = 0;
        int lastSignalTick = -1000;
        int lastSweepTick = -1000;
        int maxRescued = 0;
        int maxKills = 0;
        int maxIntercepts = 0;
        int maxSheltered = 0;
        int[] parsed = new int[4];
        string lastLoggedBaseStatus = "";
        string lastObservedStatus = "";

        void ObserveRescueState(int step, out string curStatus, out bool curIsEntry, out bool curIsClash, out bool curIsShock, out bool curIsBombAlert, out bool curIsChampion, out bool curIsWon, out bool curIsLost)
        {
            if (P.HasBuff(resolveBuff))
                sawResolveBuff = true;
            if (ConvoyLab_HasProjectileType(waveProjType))
                sawShockWave = true;

            curStatus = Conquest.Status(ConvoyLab_WatchChannel, P, 0);
            lastObservedStatus = curStatus;
            int cueIdx = curStatus.IndexOf(" [", StringComparison.Ordinal);
            string baseStatus = cueIdx > 0 ? curStatus[..cueIdx] : curStatus;
            if (baseStatus != lastLoggedBaseStatus && (step == 0 || !ConvoyLab_StartsWith(curStatus, pfxBombAlert)))
            {
                lastLoggedBaseStatus = baseStatus;
                Log("watch_rescue_status", new
                {
                    tick = Tick,
                    step,
                    status = curStatus,
                    x = (int)P.Center.X,
                    y = (int)P.Center.Y,
                    raiders = ConvoyLab_CountHostileModNpcs(site0, ConvoyLab_ArenaScanRadius)
                });
            }

            curIsWon = ConvoyLab_StartsWith(curStatus, pfxWon) || Conquest.Won(ConvoyLab_WatchRescueBit);
            curIsLost = ConvoyLab_StartsWith(curStatus, pfxLost);
            curIsEntry = ConvoyLab_StartsWith(curStatus, pfxEntry);
            curIsClash = ConvoyLab_StartsWith(curStatus, pfxClash);
            curIsShock = ConvoyLab_StartsWith(curStatus, pfxShock);
            curIsBombAlert = ConvoyLab_StartsWith(curStatus, pfxBombAlert);
            curIsChampion = ConvoyLab_StartsWith(curStatus, pfxChampion);

            if (curIsClash)
            {
                sawStreetClash = true;
                int n = ConvoyLab_ParseInts(curStatus, parsed);
                if (n >= 1 && parsed[0] > maxRescued) maxRescued = parsed[0];
                if (n >= 3 && parsed[2] > maxKills) maxKills = parsed[2];
            }
            if (curIsShock)
            {
                sawBombShock = true;
                int n = ConvoyLab_ParseInts(curStatus, parsed);
                if (n >= 4)
                {
                    if (parsed[0] > observedBombCycle) observedBombCycle = parsed[0];
                    if (parsed[2] > maxIntercepts) maxIntercepts = parsed[2];
                    if (parsed[3] > maxSheltered) maxSheltered = parsed[3];
                }
            }
            if (curIsBombAlert)
            {
                int n = ConvoyLab_ParseInts(curStatus, parsed);
                if (n >= 3)
                {
                    if (parsed[1] > maxIntercepts) maxIntercepts = parsed[1];
                    if (parsed[2] > maxSheltered) maxSheltered = parsed[2];
                }
            }
            if (curIsChampion)
            {
                sawFinalPush = true;
                int n = ConvoyLab_ParseInts(curStatus, parsed);
                if (n >= 2)
                {
                    if (parsed[0] > maxIntercepts) maxIntercepts = parsed[0];
                    if (parsed[1] > maxSheltered) maxSheltered = parsed[1];
                }
            }
        }

        const int maxRescueTicks = 11000;
        for (int t = 0; t < maxRescueTicks; t++)
        {
            if (!watch.Active)
                break;

            ObserveRescueState(t, out _, out bool isEntry, out bool isClash, out bool isShockCycle, out _, out bool isChampion, out bool isWon, out bool isLost);
            if (isWon || isLost)
                break;

            NPC activeBomb = ConvoyLab_FindNpcByType(bombType, site0, ConvoyLab_ArenaScanRadius);
            if (activeBomb == null)
            {
                trackedBombWhoAmI = -1;
                bombShelterWaitTicks = 0;
            }
            else if (sawBombShock && !sawFinalPush && activeBomb.whoAmI != trackedBombWhoAmI)
            {
                trackedBombWhoAmI = activeBomb.whoAmI;
                shockBombCount = Math.Max(shockBombCount + 1, observedBombCycle + 1);
                bombShelterWaitTicks = 0;
                Log("watch_rescue_bomb_spawned", new { tick = Tick, shockBombCount, observedBombCycle, fuse = (int)activeBomb.ai[1] });
            }

            // Bomb #2 in BombShock: test Shelter Dome counterplay (stay planted at Vault!).
            if (activeBomb != null && sawBombShock && !sawFinalPush && shockBombCount == 2)
            {
                Move(vault);
                bombShelterWaitTicks++;
                bombShelterHeld = true;

                if (!wardSent && Tick - lastSignalTick >= 290)
                {
                    Conquest.Send(ConvoyLab_WatchChannel, 2, 1);
                    wardSent = true;
                    lastSignalTick = Tick;
                }

                if (!stillShelterTaken && bombShelterWaitTicks >= 35)
                {
                    Still("watch_rescue_shelter");
                    stillShelterTaken = true;
                    yield return 1;
                }

                yield return 1;
                continue;
            }

            // Bomb #1 in BombShock (or preview bomb during StreetClash): intercept via real Strike!
            if (activeBomb != null)
            {
                bombInterceptAttempted = true;
                foreach (int w in ConvoyLab_EngageTarget(activeBomb, vault, maxTicks: 60))
                    yield return w;
                continue;
            }

            // Capture a street-clash action still once raiders are active near the plaza.
            NPC raider = ConvoyLab_FindNearestHostileModNpc(vault, site0, ConvoyLab_ArenaScanRadius, excludeType: bombType);
            if (!stillStreetTaken && isClash && raider != null)
            {
                Move(vault);
                yield return 1;
                Still("watch_rescue_street");
                stillStreetTaken = true;
                yield return 1;
            }

            // During StreetClash: rally all 3 residents across physical city posts & sweep probes, then escort to Vault.
            if (isClash && !didInitialSweep)
            {
                didInitialSweep = true;
                lastSweepTick = Tick;
                foreach (int w in ConvoyLab_SweepRescueLocations(anchor, vault, bombType, () =>
                {
                    if (!watch.Active) return true;
                    ObserveRescueState(t, out _, out _, out _, out bool swShock, out _, out bool swChamp, out bool swWon, out bool swLost);
                    return swShock || swChamp || swWon || swLost;
                }))
                    yield return w;

                Move(vault);
                if (Tick - lastSignalTick >= 290)
                {
                    Conquest.Send(ConvoyLab_WatchChannel, 2, 0);
                    signalSent = true;
                    lastSignalTick = Tick;
                }
                yield return 1;
                continue;
            }

            // Re-send Field Signal during StreetClash when off cooldown to keep residents rallied/healed & draw aggro.
            if (isClash && Tick - lastSignalTick >= 290)
            {
                Move(vault);
                Conquest.Send(ConvoyLab_WatchChannel, 2, 0);
                signalSent = true;
                lastSignalTick = Tick;
                yield return 1;
            }

            if (raider != null)
            {
                foreach (int w in ConvoyLab_EngageTarget(raider, vault, maxTicks: 70))
                    yield return w;
                continue;
            }

            // Failsafe re-sweep if still in StreetClash after 950 ticks (handles any missed or downed resident).
            if (isClash && Tick - lastSweepTick >= 950)
            {
                lastSweepTick = Tick;
                foreach (int w in ConvoyLab_SweepRescueLocations(anchor, vault, bombType, () =>
                {
                    if (!watch.Active) return true;
                    ObserveRescueState(t, out _, out _, out _, out bool swShock, out _, out bool swChamp, out bool swWon, out bool swLost);
                    return swShock || swChamp || swWon || swLost;
                }, revivePauseTicks: 95, onStopEntered: () =>
                {
                    if (Tick - lastSignalTick >= 290)
                    {
                        Conquest.Send(ConvoyLab_WatchChannel, 2, 0);
                        signalSent = true;
                        lastSignalTick = Tick;
                    }
                }))
                    yield return w;
                Move(vault);
            }
            else if (isEntry || isClash || isShockCycle || isChampion)
            {
                Move(vault);
            }

            yield return 1;
        }

        // Wait briefly at Vault so dropped keepsake reward is collected.
        int lanternType = ModContent.ItemType<WatchLanternCharm>();
        foreach (int w in ConvoyLab_CollectDroppedItem(lanternType, vault, waitTicks: 30))
            yield return w;

        bool won0 = Conquest.Won(ConvoyLab_WatchRescueBit);
        bool hasLantern = ConvoyLab_HasOrNearbyItem(lanternType, vault);
        bool mechanismsOk = sawStreetClash && sawBombShock && sawFinalPush
            && signalSent && sawResolveBuff
            && (maxIntercepts >= 1 || bombInterceptAttempted)
            && (maxSheltered >= 1 || (bombShelterHeld && sawShockWave));

        Log("watch_rescue_summary", new
        {
            tick = Tick,
            won0,
            hasLantern,
            maxRescued,
            maxKills,
            maxIntercepts,
            maxSheltered,
            sawStreetClash,
            sawBombShock,
            sawFinalPush,
            sawResolveBuff,
            sawShockWave,
            signalSent,
            wardSent,
            shockBombCount,
            observedBombCycle,
            finalStatus = lastObservedStatus,
            player = new[] { (int)P.Center.X, (int)P.Center.Y }
        });

        Checkpoint("watch_rescue_victory", won0 && hasLantern,
            $"WonBit0={won0} LanternCharm={hasLantern} Rescued={maxRescued} Kills={maxKills} Intercepts={maxIntercepts} Sheltered={maxSheltered}");
        Checkpoint("watch_rescue_mechanisms", mechanismsOk,
            $"Clash={sawStreetClash} Shock={sawBombShock} Champion={sawFinalPush} Signal={signalSent} Ward={wardSent} Resolve={sawResolveBuff} Intercepts={maxIntercepts} Sheltered={maxSheltered} ShockWave={sawShockWave}");

        // Failsafe cancel if Watch timed out without finishing.
        if (!won0 && watch.Active)
        {
            Conquest.Send(ConvoyLab_WatchChannel, 1, 0);
            foreach (int w in ConvoyLab_WaitTicks(6))
                yield return w;
        }

        // Wait for Won aftermath (270 ticks) to tear down cleanly.
        bool cleaned = false;
        for (int t = 0; t < 360; t++)
        {
            if (!watch.Active && !watch.IsBattle && !Conquest.Busy)
            {
                cleaned = true;
                break;
            }
            yield return 1;
        }

        int leftoverNpcs = ConvoyLab_CountHostileModNpcs(site0, ConvoyLab_ArenaScanRadius);
        int leftoverProjs = ConvoyLab_CountWatchProjectiles();
        Checkpoint("watch_rescue_cleanup", cleaned && leftoverNpcs == 0 && leftoverProjs == 0,
            $"Idle={cleaned} LeftoverNpcs={leftoverNpcs} LeftoverProjs={leftoverProjs} Busy={Conquest.Busy}");

        // Replay Entry-Storm Skip (Action 3) + Clean Mid-Battle Cancel (Action 1) verification.
        if (won0 && cleaned)
        {
            foreach (int w in ConvoyLab_RunWatchReplayAndCancelCheck(0, vault, site0, pfxEntry))
                yield return w;
        }
    }

    // =========================================================================
    // Campaign 1: Watch — Street Last Stand / Hold (Channel 4, Branch 1 -> Win bit 1)
    // =========================================================================

    private IEnumerable<int> ConvoyLab_RunWatchHold(Vector2 site0, bool alreadyTestedReplayCancel)
    {
        WatchSystem watch = WatchSystem.Current;
        Vector2 anchor = ConvoyLab_SnapFloor(site0, 30, 52, 16, 20);

        foreach (int w in ConvoyLab_WaitNotBusy(240))
            yield return w;

        ClearFoes();
        Move(anchor);
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;

        bool preWon1 = Conquest.Won(ConvoyLab_WatchHoldBit);
        Conquest.Send(ConvoyLab_WatchChannel, 0, 1);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;

        bool started = watch.Active && watch.IsBattle && Conquest.NewBattle && Conquest.Busy;
        Checkpoint("watch_hold_start", started,
            $"Active={watch.Active} IsBattle={watch.IsBattle} Busy={Conquest.Busy}");
        if (!started)
            yield break;

        string pfxEntry = ConvoyLab_LocPrefix("Ascension.Watch.StatusEntryHold");
        string pfxClash = ConvoyLab_LocPrefix("Ascension.Watch.StatusHoldProgress");
        string pfxBombAlert = ConvoyLab_LocPrefix("Ascension.Watch.StatusBombAlert");
        string pfxShock = ConvoyLab_LocPrefix("Ascension.Watch.StatusShockCycle");
        string pfxChampion = ConvoyLab_LocPrefix("Ascension.Watch.StatusChampion");
        string pfxWon = ConvoyLab_LocPrefix("Ascension.Watch.StatusWon");
        string pfxLost = ConvoyLab_LocPrefix("Ascension.Watch.StatusLost");

        string entryStatus = Conquest.Status(ConvoyLab_WatchChannel, P, 1);
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_WatchChannel, 3, 0);
        foreach (int w in ConvoyLab_WaitTicks(5))
            yield return w;
        bool firstRunSkipBlocked = preWon1 || (watch.Active && Conquest.Status(ConvoyLab_WatchChannel, P, 1) == entryStatus);
        Checkpoint("watch_hold_sequencing", firstRunSkipBlocked,
            $"FirstRunSkipBlocked={firstRunSkipBlocked} PreWon1={preWon1}");

        int bombType = ModContent.NPCType<WatchShockBomb>();
        int resolveBuff = ModContent.BuffType<WatchResolve>();

        bool sawStreetClash = false;
        bool sawBombShock = false;
        bool sawFinalPush = false;
        bool sawResolveBuff = false;
        bool signalSent = false;
        bool wardSent = false;
        bool stillHoldTaken = false;
        bool stillChampTaken = false;
        int shockBombCount = 0;
        int observedBombCycle = 0;
        int trackedBombWhoAmI = -1;
        int lastSignalTick = -1000;
        int maxKills = 0;
        int lastLeftBarricade = 100;
        int lastRightBarricade = 100;
        int maxIntercepts = 0;
        int[] parsed = new int[4];
        string lastLoggedStatus = "";

        const int maxHoldTicks = 11000;
        for (int t = 0; t < maxHoldTicks; t++)
        {
            if (!watch.Active)
                break;

            if (P.HasBuff(resolveBuff))
                sawResolveBuff = true;

            string status = Conquest.Status(ConvoyLab_WatchChannel, P, 1);
            if (status != lastLoggedStatus && (t == 0 || !ConvoyLab_StartsWith(status, pfxBombAlert)))
            {
                lastLoggedStatus = status;
                Log("watch_hold_status", new { tick = Tick, step = t, status });
            }

            bool isWon = ConvoyLab_StartsWith(status, pfxWon) || Conquest.Won(ConvoyLab_WatchHoldBit);
            bool isLost = ConvoyLab_StartsWith(status, pfxLost);
            if (isWon || isLost)
                break;

            bool isClash = ConvoyLab_StartsWith(status, pfxClash);
            bool isShockCycle = ConvoyLab_StartsWith(status, pfxShock);
            bool isBombAlert = ConvoyLab_StartsWith(status, pfxBombAlert);
            bool isChampion = ConvoyLab_StartsWith(status, pfxChampion);

            if (isClash)
            {
                sawStreetClash = true;
                int n = ConvoyLab_ParseInts(status, parsed);
                if (n >= 4)
                {
                    if (parsed[0] > maxKills) maxKills = parsed[0];
                    lastLeftBarricade = parsed[2];
                    lastRightBarricade = parsed[3];
                }
            }
            if (isShockCycle)
            {
                sawBombShock = true;
                int n = ConvoyLab_ParseInts(status, parsed);
                if (n >= 3)
                {
                    if (parsed[0] > observedBombCycle) observedBombCycle = parsed[0];
                    if (parsed[2] > maxIntercepts) maxIntercepts = parsed[2];
                }
            }
            if (isBombAlert)
            {
                int n = ConvoyLab_ParseInts(status, parsed);
                if (n >= 2 && parsed[1] > maxIntercepts) maxIntercepts = parsed[1];
            }
            if (isChampion)
            {
                sawFinalPush = true;
                int n = ConvoyLab_ParseInts(status, parsed);
                if (n >= 1 && parsed[0] > maxIntercepts) maxIntercepts = parsed[0];
            }

            NPC activeBomb = ConvoyLab_FindNpcByType(bombType, site0, ConvoyLab_ArenaScanRadius);
            if (activeBomb == null)
            {
                trackedBombWhoAmI = -1;
            }
            else
            {
                if (sawBombShock && !sawFinalPush && activeBomb.whoAmI != trackedBombWhoAmI)
                {
                    trackedBombWhoAmI = activeBomb.whoAmI;
                    shockBombCount = Math.Max(shockBombCount + 1, observedBombCycle + 1);
                    Log("watch_hold_bomb_spawned", new { tick = Tick, shockBombCount, observedBombCycle, fuse = (int)activeBomb.ai[1] });
                }

                // Exercise Aegis Ward (Action 2 Value 1) on Bomb #2 before intercepting it.
                if (shockBombCount == 2 && !wardSent)
                {
                    if (Tick - lastSignalTick < 290 && (int)activeBomb.ai[1] > 110)
                    {
                        Move(anchor);
                        yield return 1;
                        continue;
                    }
                    if (Tick - lastSignalTick >= 290)
                    {
                        Move(anchor);
                        Conquest.Send(ConvoyLab_WatchChannel, 2, 1);
                        wardSent = true;
                        lastSignalTick = Tick;
                        foreach (int w in ConvoyLab_WaitTicks(10))
                            yield return w;
                    }
                }

                foreach (int w in ConvoyLab_EngageTarget(activeBomb, anchor, maxTicks: 60))
                    yield return w;
                continue;
            }

            NPC target = ConvoyLab_FindNearestHostileModNpc(anchor, site0, ConvoyLab_ArenaScanRadius, excludeType: bombType);

            // During StreetClash: issue Reinforce Barricade + Synchronized Garrison Volley signal & capture action still.
            if (isClash && target != null && Tick - lastSignalTick >= 290)
            {
                Move(anchor);
                Conquest.Send(ConvoyLab_WatchChannel, 2, 0);
                signalSent = true;
                lastSignalTick = Tick;
                yield return 1;
                if (!stillHoldTaken)
                {
                    Still("watch_hold_barricade");
                    stillHoldTaken = true;
                    yield return 1;
                }
            }

            // Capture a Breach Champion action still before finishing FinalPush.
            if (isChampion && !stillChampTaken && target != null)
            {
                Move(target.Bottom);
                yield return 1;
                Still("watch_hold_champion");
                stillChampTaken = true;
                yield return 1;
            }

            if (target != null)
            {
                foreach (int w in ConvoyLab_EngageTarget(target, anchor, maxTicks: 70))
                    yield return w;
                continue;
            }

            Move(anchor);
            yield return 1;
        }

        int signetType = ModContent.ItemType<WatchBastionSignet>();
        int hornType = ModContent.ItemType<WatchSignalHorn>();
        foreach (int w in ConvoyLab_CollectDroppedItem(signetType, anchor, waitTicks: 30))
            yield return w;

        bool won1 = Conquest.Won(ConvoyLab_WatchHoldBit);
        bool hasSignet = ConvoyLab_HasOrNearbyItem(signetType, anchor);
        bool hasHorn = ConvoyLab_HasOrNearbyItem(hornType, anchor);
        bool mechanismsOk = sawStreetClash && sawBombShock && sawFinalPush
            && signalSent && sawResolveBuff
            && maxIntercepts >= 1
            && (lastLeftBarricade > 0 || lastRightBarricade > 0);

        Log("watch_hold_summary", new
        {
            tick = Tick,
            won1,
            hasSignet,
            hasHorn,
            maxKills,
            maxIntercepts,
            barricades = $"{lastLeftBarricade}/{lastRightBarricade}",
            sawStreetClash,
            sawBombShock,
            sawFinalPush,
            sawResolveBuff,
            signalSent,
            wardSent,
            shockBombCount,
            observedBombCycle,
            finalStatus = lastLoggedStatus
        });

        Checkpoint("watch_hold_victory", won1 && hasSignet,
            $"WonBit1={won1} BastionSignet={hasSignet} SignalHorn={hasHorn} Kills={maxKills} Intercepts={maxIntercepts} Barricades={lastLeftBarricade}/{lastRightBarricade}");
        Checkpoint("watch_hold_mechanisms", mechanismsOk,
            $"Clash={sawStreetClash} Shock={sawBombShock} Champion={sawFinalPush} Signal={signalSent} Ward={wardSent} Resolve={sawResolveBuff} Intercepts={maxIntercepts}");

        if (!won1 && watch.Active)
        {
            Conquest.Send(ConvoyLab_WatchChannel, 1, 0);
            foreach (int w in ConvoyLab_WaitTicks(6))
                yield return w;
        }

        bool cleaned = false;
        for (int t = 0; t < 360; t++)
        {
            if (!watch.Active && !watch.IsBattle && !Conquest.Busy)
            {
                cleaned = true;
                break;
            }
            yield return 1;
        }

        int leftoverNpcs = ConvoyLab_CountHostileModNpcs(site0, ConvoyLab_ArenaScanRadius);
        int leftoverProjs = ConvoyLab_CountWatchProjectiles();
        Checkpoint("watch_hold_cleanup", cleaned && leftoverNpcs == 0 && leftoverProjs == 0,
            $"Idle={cleaned} LeftoverNpcs={leftoverNpcs} LeftoverProjs={leftoverProjs} Busy={Conquest.Busy}");

        // Chronicle check after victory (exercises Twin-Vigil status when both branches cleared).
        if (cleaned)
        {
            foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
                yield return w;
            Conquest.Send(ConvoyLab_WatchChannel, 4, 0);
            foreach (int w in ConvoyLab_WaitTicks(4))
                yield return w;
        }

        if (!alreadyTestedReplayCancel && won1 && cleaned)
        {
            foreach (int w in ConvoyLab_RunWatchReplayAndCancelCheck(1, anchor, site0, pfxEntry))
                yield return w;
        }
    }

    private IEnumerable<int> ConvoyLab_RunWatchReplayAndCancelCheck(int branch, Vector2 standPos, Vector2 site0, string pfxEntry)
    {
        WatchSystem watch = WatchSystem.Current;
        Move(standPos);
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;

        Conquest.Send(ConvoyLab_WatchChannel, 0, branch);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;

        bool replayStarted = watch.Active;
        string beforeSkip = Conquest.Status(ConvoyLab_WatchChannel, P, branch);

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_WatchChannel, 3, 0); // Skip EntryStorm (allowed on replay).
        foreach (int w in ConvoyLab_WaitTicks(6))
            yield return w;

        string afterSkip = Conquest.Status(ConvoyLab_WatchChannel, P, branch);
        bool skippedEntry = replayStarted && watch.Active && !ConvoyLab_StartsWith(afterSkip, pfxEntry) && afterSkip != beforeSkip;

        // Let StreetClash spawn initial raiders, then cancel cleanly via Action 1.
        foreach (int w in ConvoyLab_WaitTicks(30))
            yield return w;

        Conquest.Send(ConvoyLab_WatchChannel, 1, 0);
        foreach (int w in ConvoyLab_WaitTicks(5))
            yield return w;

        int remNpcs = ConvoyLab_CountHostileModNpcs(site0, ConvoyLab_ArenaScanRadius);
        int remProjs = ConvoyLab_CountWatchProjectiles();
        bool canceledCleanly = !watch.Active && !watch.IsBattle && !Conquest.Busy && remNpcs == 0 && remProjs == 0;

        Checkpoint($"watch_branch{branch}_replay_cancel", skippedEntry && canceledCleanly,
            $"ReplayStarted={replayStarted} SkippedEntry={skippedEntry} CanceledCleanly={canceledCleanly} RemNpcs={remNpcs} RemProjs={remProjs}");
    }

    // =========================================================================
    // Campaign 2: Convoy — Cross-Region Operation (City -> Works -> Hive -> Win bit 7)
    // =========================================================================

    private IEnumerable<int> ConvoyLab_RunConvoyCampaign(Vector2 site0, Vector2 site2, Vector2 site3)
    {
        ConvoySystem convoy = ConvoySystem.Current;
        Vector2 anchor0 = ConvoyLab_SnapFloor(site0, 30, 52, 16, 20);
        Vector2 anchor2 = ConvoyLab_SnapFloor(site2, 30, 52, 16, 20);
        Vector2 anchor3 = ConvoyLab_SnapFloor(site3, 30, 52, 16, 20);

        foreach (int w in ConvoyLab_WaitNotBusy(240))
            yield return w;
        foreach (int w in ConvoyLab_WaitConvoyIdle(220))
            yield return w;

        ClearFoes();

        // Ensure campaign starts from Stage 0 cleanly.
        if (convoy.StageProgress != 0)
        {
            foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
                yield return w;
            Conquest.Send(ConvoyLab_ConvoyChannel, 6, 0);
            foreach (int w in ConvoyLab_WaitTicks(4))
                yield return w;
        }

        // Pre-campaign sequencing check: attempting Stage 0 while at Site 2 (Forge Works) must be rejected.
        Move(anchor2);
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        bool wrongSiteRejected = true;
        if (!Conquest.Near(P, 0))
        {
            Conquest.Send(ConvoyLab_ConvoyChannel, 0, 0);
            foreach (int w in ConvoyLab_WaitTicks(4))
                yield return w;
            wrongSiteRejected = convoy.Mode == ConvoyMode.None;
            foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
                yield return w;
        }

        // Doctrine selection check before starting Stage 0.
        Conquest.Send(ConvoyLab_ConvoyChannel, 2, (int)ConvoyDoctrine.ArmorSpearhead);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool docArmor = convoy.Doctrine == ConvoyDoctrine.ArmorSpearhead;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 2, (int)ConvoyDoctrine.RapidSupply);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool docSupply = convoy.Doctrine == ConvoyDoctrine.RapidSupply;

        Checkpoint("convoy_pre_sequencing", wrongSiteRejected && docArmor && docSupply && convoy.StageProgress == 0,
            $"WrongSiteRejected={wrongSiteRejected} DocArmor={docArmor} DocSupply={docSupply} StageProgress={convoy.StageProgress}");

        // ----- STAGE 0: City Relief & Breakout (Site 0) -----
        Move(anchor0);
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;

        Conquest.Send(ConvoyLab_ConvoyChannel, 0, 0);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;

        bool s0Started = convoy.Mode == ConvoyMode.Operation
            && convoy.ActiveStage == 0
            && convoy.OpPhase == ConvoyStagePhase.Briefing
            && convoy.IsBattle
            && Conquest.Busy;
        Checkpoint("convoy_stage0_start", s0Started,
            $"Mode={convoy.Mode} Stage={convoy.ActiveStage} Phase={convoy.OpPhase} IsBattle={convoy.IsBattle}");
        if (!s0Started)
            yield break;

        // Stage 0 Risk Choice rejection check (only Stages 1 & 2 allow Overclock/Fortify).
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 4, (int)ConvoyRiskChoice.Overclock);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool s0RiskBlocked = convoy.RiskChoice == ConvoyRiskChoice.Fortify;

        // Wait for Briefing (120 ticks) -> Active.
        for (int t = 0; t < 180 && convoy.OpPhase == ConvoyStagePhase.Briefing; t++)
            yield return 1;

        // Exercise Tactical Orders (Hold, FocusFire, Repair, Advance) & Artillery Barrage in Stage 0.
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 1, (int)ConvoyOrder.Hold);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool ordHold = convoy.ActiveOrder == ConvoyOrder.Hold;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 1, (int)ConvoyOrder.FocusFire);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool ordFocus = convoy.ActiveOrder == ConvoyOrder.FocusFire;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 3, 0); // Designate Artillery Barrage.

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 1, (int)ConvoyOrder.Repair); // Field Repair.

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 1, (int)ConvoyOrder.Advance);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool ordAdvance = convoy.ActiveOrder == ConvoyOrder.Advance;

        Checkpoint("convoy_stage0_mechanisms", s0RiskBlocked && ordHold && ordFocus && ordAdvance,
            $"Stage0RiskBlocked={s0RiskBlocked} Hold={ordHold} FocusFire={ordFocus} Advance={ordAdvance}");

        foreach (int w in ConvoyLab_FightConvoyStage(anchor0, site0, "convoy_stage0_city", maxTicks: 5400, fireBarragePeriodically: false))
            yield return w;

        bool s0Won = convoy.StageProgress >= 1 && !convoy.IsBattle && !Conquest.Busy;
        Checkpoint("convoy_stage0_victory", s0Won,
            $"StageProgress={convoy.StageProgress} Phase={convoy.OpPhase} IsBattle={convoy.IsBattle} Busy={Conquest.Busy}");

        if (!s0Won && convoy.IsBattle)
        {
            Conquest.Send(ConvoyLab_ConvoyChannel, 5, 0);
            foreach (int w in ConvoyLab_WaitTicks(6))
                yield return w;
        }
        foreach (int w in ConvoyLab_WaitConvoyIdle(220))
            yield return w;

        int s0Leftover = ConvoyLab_CountHostileModNpcs(site0, ConvoyLab_ArenaScanRadius);
        Checkpoint("convoy_stage0_cleanup", convoy.Mode == ConvoyMode.None && convoy.OpPhase == ConvoyStagePhase.Idle && s0Leftover == 0,
            $"Mode={convoy.Mode} Phase={convoy.OpPhase} LeftoverNpcs={s0Leftover}");
        if (!s0Won)
            yield break;

        // ----- BETWEEN-STAGE TRAVEL TO FORGE WORKS (Site 2) -----
        bool travel2Ok = false;
        foreach (int w in ConvoyLab_TravelToSite(2, anchor2, ok => travel2Ok = ok))
            yield return w;
        Checkpoint("convoy_travel_works", Conquest.Near(P, 2), $"NearSite2={Conquest.Near(P, 2)} StarRoutesDirect={travel2Ok}");

        // ----- STAGE 1: Forge Works Rearmament & Defense (Site 2) -----
        // First verify clean Withdraw (Action 5) preserves StageProgress == 1 and cleans up immediately.
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 0, 0);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool s1PreStarted = convoy.Mode == ConvoyMode.Operation && convoy.ActiveStage == 1 && convoy.IsBattle;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 5, 0); // Withdraw.
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool s1WithdrawnNow = convoy.OpPhase == ConvoyStagePhase.Lost
            && !convoy.IsBattle
            && !Conquest.Busy
            && convoy.StageProgress == 1;

        foreach (int w in ConvoyLab_WaitConvoyIdle(220))
            yield return w;
        int withdrawLeftover = ConvoyLab_CountHostileModNpcs(site2, ConvoyLab_ArenaScanRadius);
        Checkpoint("convoy_stage1_withdraw_cleanup", s1PreStarted && s1WithdrawnNow && convoy.Mode == ConvoyMode.None && withdrawLeftover == 0,
            $"PreStarted={s1PreStarted} WithdrawnNow={s1WithdrawnNow} Mode={convoy.Mode} StageProgress={convoy.StageProgress} LeftoverNpcs={withdrawLeftover}");

        // Now launch Stage 1 for real.
        Move(anchor2);
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 0, 0);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;

        bool s1Started = convoy.Mode == ConvoyMode.Operation && convoy.ActiveStage == 1 && convoy.IsBattle;
        Checkpoint("convoy_stage1_start", s1Started,
            $"Mode={convoy.Mode} Stage={convoy.ActiveStage} Phase={convoy.OpPhase} IsBattle={convoy.IsBattle}");
        if (!s1Started)
            yield break;

        // Verify Risk Choice toggling (Overclock -> Fortify -> Overclock) during Stage 1.
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 4, (int)ConvoyRiskChoice.Overclock);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool riskOver1 = convoy.RiskChoice == ConvoyRiskChoice.Overclock;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 4, (int)ConvoyRiskChoice.Fortify);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool riskFort = convoy.RiskChoice == ConvoyRiskChoice.Fortify;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 4, (int)ConvoyRiskChoice.Overclock);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool riskOver2 = convoy.RiskChoice == ConvoyRiskChoice.Overclock;

        Checkpoint("convoy_stage1_risk_choice", riskOver1 && riskFort && riskOver2,
            $"Overclock1={riskOver1} Fortify={riskFort} Overclock2={riskOver2}");

        for (int t = 0; t < 180 && convoy.OpPhase == ConvoyStagePhase.Briefing; t++)
            yield return 1;

        foreach (int w in ConvoyLab_FightConvoyStage(anchor2, site2, "convoy_stage1_works", maxTicks: 5400, fireBarragePeriodically: true))
            yield return w;

        bool s1Won = convoy.StageProgress >= 2 && !convoy.IsBattle && !Conquest.Busy;
        Checkpoint("convoy_stage1_victory", s1Won,
            $"StageProgress={convoy.StageProgress} Phase={convoy.OpPhase} IsBattle={convoy.IsBattle} Busy={Conquest.Busy}");

        if (!s1Won && convoy.IsBattle)
        {
            Conquest.Send(ConvoyLab_ConvoyChannel, 5, 0);
            foreach (int w in ConvoyLab_WaitTicks(6))
                yield return w;
        }
        foreach (int w in ConvoyLab_WaitConvoyIdle(220))
            yield return w;

        int s1Leftover = ConvoyLab_CountHostileModNpcs(site2, ConvoyLab_ArenaScanRadius);
        Checkpoint("convoy_stage1_cleanup", convoy.Mode == ConvoyMode.None && convoy.OpPhase == ConvoyStagePhase.Idle && s1Leftover == 0,
            $"Mode={convoy.Mode} Phase={convoy.OpPhase} LeftoverNpcs={s1Leftover}");
        if (!s1Won)
            yield break;

        // ----- BETWEEN-STAGE TRAVEL TO HIVE (Site 3) -----
        bool travel3Ok = false;
        foreach (int w in ConvoyLab_TravelToSite(3, anchor3, ok => travel3Ok = ok))
            yield return w;
        Checkpoint("convoy_travel_hive", Conquest.Near(P, 3), $"NearSite3={Conquest.Near(P, 3)} StarRoutesDirect={travel3Ok}");

        // ----- STAGE 2: Hive Breach Combined-Arms Assault (Site 3 -> Win bit 7) -----
        // Switch Doctrine to CombinedArtillery before Stage 2 enters Active (locked once Stage 2 is Active).
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 2, (int)ConvoyDoctrine.CombinedArtillery);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool docArtillery = convoy.Doctrine == ConvoyDoctrine.CombinedArtillery;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 0, 0);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;

        bool s2Started = convoy.Mode == ConvoyMode.Operation && convoy.ActiveStage == 2 && convoy.IsBattle;
        Checkpoint("convoy_stage2_start", s2Started,
            $"Mode={convoy.Mode} Stage={convoy.ActiveStage} Phase={convoy.OpPhase} IsBattle={convoy.IsBattle}");
        if (!s2Started)
            yield break;

        for (int t = 0; t < 180 && convoy.OpPhase == ConvoyStagePhase.Briefing; t++)
            yield return 1;

        // Verify Stage 2 Active locks Doctrine changes, then enable Overclock + FocusFire for Bio-Node siege.
        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 2, (int)ConvoyDoctrine.ArmorSpearhead);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool doctrineLocked = docArtillery && convoy.Doctrine == ConvoyDoctrine.CombinedArtillery;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 4, (int)ConvoyRiskChoice.Overclock);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool s2Overclock = convoy.RiskChoice == ConvoyRiskChoice.Overclock;

        foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
            yield return w;
        Conquest.Send(ConvoyLab_ConvoyChannel, 1, (int)ConvoyOrder.FocusFire);
        foreach (int w in ConvoyLab_WaitTicks(3))
            yield return w;
        bool s2Focus = convoy.ActiveOrder == ConvoyOrder.FocusFire;

        Checkpoint("convoy_stage2_mechanisms", doctrineLocked && s2Overclock && s2Focus,
            $"DoctrineArtillery={docArtillery} DoctrineLockedInStage2={doctrineLocked} Overclock={s2Overclock} FocusFire={s2Focus}");

        foreach (int w in ConvoyLab_FightConvoyStage(anchor3, site3, "convoy_stage2_hive", maxTicks: 7200, fireBarragePeriodically: true))
            yield return w;

        int batonType = ModContent.ItemType<ConvoyVoxBaton>();
        foreach (int w in ConvoyLab_CollectDroppedItem(batonType, anchor3, waitTicks: 30))
            yield return w;

        bool won7 = Conquest.Won(ConvoyLab_ConvoyFinaleBit);
        bool hasBaton = ConvoyLab_HasOrNearbyItem(batonType, anchor3);
        bool s2Won = convoy.StageProgress == 3 && won7 && !convoy.IsBattle && !Conquest.Busy;
        Checkpoint("convoy_stage2_victory", s2Won && hasBaton,
            $"StageProgress={convoy.StageProgress} WonBit7={won7} VoxBaton={hasBaton} Nodes={convoy.BioNodesDestroyed}/{convoy.BioNodesTotal} Phase={convoy.OpPhase} IsBattle={convoy.IsBattle}");

        if (!s2Won && convoy.IsBattle)
        {
            Conquest.Send(ConvoyLab_ConvoyChannel, 5, 0);
            foreach (int w in ConvoyLab_WaitTicks(6))
                yield return w;
        }
        foreach (int w in ConvoyLab_WaitConvoyIdle(220))
            yield return w;

        int s2Leftover = ConvoyLab_CountHostileModNpcs(site3, ConvoyLab_ArenaScanRadius);
        bool s2Cleaned = convoy.Mode == ConvoyMode.None
            && convoy.OpPhase == ConvoyStagePhase.Idle
            && !convoy.IsBattle
            && !Conquest.Busy
            && s2Leftover == 0;
        Checkpoint("convoy_cleanup", s2Cleaned,
            $"Mode={convoy.Mode} Phase={convoy.OpPhase} IsBattle={convoy.IsBattle} Busy={Conquest.Busy} LeftoverNpcs={s2Leftover}");

        // Verify Campaign Reset (Action 6) restores StageProgress to 0 for replay while keeping Conquest.Won(7).
        if (s2Cleaned && s2Won)
        {
            foreach (int w in ConvoyLab_WaitTicks(ConvoyLab_CmdThrottleWait))
                yield return w;
            Conquest.Send(ConvoyLab_ConvoyChannel, 6, 0);
            foreach (int w in ConvoyLab_WaitTicks(4))
                yield return w;
            Checkpoint("convoy_reset_replay", convoy.StageProgress == 0 && Conquest.Won(ConvoyLab_ConvoyFinaleBit) && convoy.Mode == ConvoyMode.None,
                $"StageProgress={convoy.StageProgress} WonBit7={Conquest.Won(ConvoyLab_ConvoyFinaleBit)} Mode={convoy.Mode}");
        }
    }

    private IEnumerable<int> ConvoyLab_FightConvoyStage(
        Vector2 anchor, Vector2 sitePos, string stillName, int maxTicks, bool fireBarragePeriodically)
    {
        ConvoySystem convoy = ConvoySystem.Current;
        bool stillTaken = false;
        bool spiresCleared = false, coveringFire = false;
        int lastBarrageTick = Tick - 880; // Wait ~40 ticks past prior command throttle before first periodic barrage.
        int lastRepairTick = Tick;
        string lastStatus = "";
        Vector2 lastEscortPos = anchor;

        for (int t = 0; t < maxTicks; t++)
        {
            if (convoy.Mode != ConvoyMode.Operation || convoy.OpPhase != ConvoyStagePhase.Active)
                break;

            Vector2 escortPos = lastEscortPos;
            Vector2 col = convoy.ColumnCenter;
            if (col != Vector2.Zero
                && col.DistanceSQ(sitePos) <= 1400f * 1400f
                && ConvoyLab_TryFindFloor(col, out Vector2 colFloor, 30, 52, 16, 20))
            {
                escortPos = colFloor;
                lastEscortPos = colFloor;
            }

            if (t % 90 == 0)
            {
                string st = Conquest.Status(ConvoyLab_ConvoyChannel, P, 0);
                if (st != lastStatus)
                {
                    lastStatus = st;
                    Log("convoy_stage_progress", new
                    {
                        stage = convoy.ActiveStage,
                        tick = Tick,
                        step = t,
                        nodes = $"{convoy.BioNodesDestroyed}/{convoy.BioNodesTotal}",
                        status = st
                    });
                }
            }

            if (fireBarragePeriodically && Tick - lastBarrageTick >= 920)
            {
                Move(escortPos);
                Conquest.Send(ConvoyLab_ConvoyChannel, 3, 0);
                lastBarrageTick = Tick;
                yield return 1;
            }
            else if (Tick - lastRepairTick >= 1560)
            {
                Move(escortPos);
                Conquest.Send(ConvoyLab_ConvoyChannel, 1, (int)ConvoyOrder.Repair);
                lastRepairTick = Tick;
                yield return 1;
            }

            NPC foe = ConvoyLab_FindNearestHostileModNpc(escortPos, sitePos, ConvoyLab_ArenaScanRadius, excludeType: -1);
            if (!stillTaken && (foe != null || t >= 240))
            {
                Move(escortPos);
                yield return 1;
                Still(stillName);
                stillTaken = true;
                yield return 1;
            }

            // Keep an additional view after the opening orders fade. Capture the
            // live node count to distinguish progress from the entry shot.
            if (convoy.ActiveStage == 2 && t >= 660 && !spiresCleared &&
                convoy.BioNodesTotal > 0 && convoy.BioNodesDestroyed == convoy.BioNodesTotal)
            {
                Log("convoy_open_lane", new { destroyed = convoy.BioNodesDestroyed, total = convoy.BioNodesTotal });
                Still(stillName + "_advance");
                spiresCleared = true;
            }
            if (spiresCleared && !coveringFire && t >= 945 && foe != null)
            {
                Still(stillName + "_cover");
                coveringFire = true;
            }

            if (foe != null)
            {
                foreach (int w in ConvoyLab_EngageTarget(foe, escortPos, maxTicks: 70))
                    yield return w;
                continue;
            }

            Move(escortPos);
            yield return 1;
        }
    }

    // =========================================================================
    // Movement, Combat, Travel & Inspection Helpers (All Public APIs Only)
    // =========================================================================

    private bool ConvoyLab_InRange(int index)
    {
        int start = Offset > 0 ? Offset : 0;
        return index >= start && (Limit <= 0 || index < start + Limit);
    }

    private IEnumerable<int> ConvoyLab_WaitTicks(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            yield return 1;
    }

    private IEnumerable<int> ConvoyLab_WaitNotBusy(int maxTicks)
    {
        for (int t = 0; t < maxTicks && Conquest.Busy; t++)
            yield return 1;
    }

    private IEnumerable<int> ConvoyLab_WaitConvoyIdle(int maxTicks)
    {
        ConvoySystem convoy = ConvoySystem.Current;
        for (int t = 0; t < maxTicks && convoy.Mode != ConvoyMode.None; t++)
            yield return 1;
    }

    private IEnumerable<int> ConvoyLab_TravelToSite(int siteIndex, Vector2 fallbackAnchor, Action<bool> reportStarRoutes)
    {
        foreach (int w in ConvoyLab_WaitTicks(12))
            yield return w;

        Conquest.Send(ConvoyLab_TravelChannel, 0, siteIndex);
        foreach (int w in ConvoyLab_WaitTicks(8))
            yield return w;

        bool direct = Conquest.Near(P, siteIndex);
        reportStarRoutes?.Invoke(direct);
        if (!direct)
        {
            Log("convoy_travel_fallback", new { siteIndex, x = (int)fallbackAnchor.X, y = (int)fallbackAnchor.Y });
            Move(fallbackAnchor);
            foreach (int w in ConvoyLab_WaitTicks(6))
                yield return w;
        }
    }

    private IEnumerable<int> ConvoyLab_SweepRescueLocations(
        Vector2 anchor, Vector2 vault, int bombType, Func<bool> shouldAbort, int revivePauseTicks = 6, Action onStopEntered = null)
    {
        List<Vector2> stops = new(ConvoyLab_CityPosts.Length + ConvoyLab_RescueSweepOffsets.Length);
        for (int i = 0; i < ConvoyLab_CityPosts.Length; i++)
        {
            Vector2 post = Conquest.Post(ConvoyLab_CityPosts[i]);
            if (post != Vector2.Zero && post.Distance(vault) <= 1050f)
                stops.Add(ConvoyLab_SnapFloor(post, 28, 48, 12, 16));
        }

        for (int i = 0; i < ConvoyLab_RescueSweepOffsets.Length; i++)
        {
            Vector2 probe = anchor + ConvoyLab_RescueSweepOffsets[i];
            if (ConvoyLab_TryFindFloor(probe, out Vector2 floor, 28, 48, 14, 18))
                stops.Add(floor);
        }

        foreach (Vector2 stop in stops)
        {
            if (shouldAbort())
                yield break;

            Move(stop);
            onStopEntered?.Invoke();
            for (int hold = 0; hold < revivePauseTicks; hold++)
            {
                if (shouldAbort())
                    yield break;

                NPC bomb = ConvoyLab_FindNpcByType(bombType, anchor, ConvoyLab_ArenaScanRadius);
                if (bomb != null)
                {
                    foreach (int w in ConvoyLab_EngageTarget(bomb, stop, maxTicks: 60))
                        yield return w;
                    continue;
                }

                NPC closeFoe = ConvoyLab_FindNearestHostileModNpc(stop, anchor, 340f, excludeType: bombType);
                if (closeFoe != null)
                {
                    foreach (int w in ConvoyLab_EngageTarget(closeFoe, stop, maxTicks: 50))
                        yield return w;
                    continue;
                }

                yield return 1;
            }
        }
    }

    private IEnumerable<int> ConvoyLab_EngageTarget(NPC target, Vector2 returnAnchor, int maxTicks)
    {
        if (target == null || !target.active)
            yield break;

        int who = target.whoAmI;
        int type = target.type;
        for (int t = 0; t < maxTicks; t++)
        {
            NPC n = Main.npc[who];
            if (!n.active || n.type != type || n.life <= 0 || n.friendly || n.dontTakeDamage || n.immortal)
                break;

            Move(n.Bottom);
            yield return 1;

            n = Main.npc[who];
            if (!n.active || n.type != type || n.life <= 0)
                break;

            if (n.immune[P.whoAmI] <= 0)
                Strike(n, 4000);

            yield return 1;
        }

        if (returnAnchor != Vector2.Zero)
            Move(returnAnchor);
    }

    private IEnumerable<int> ConvoyLab_CollectDroppedItem(int itemType, Vector2 nearPos, int waitTicks)
    {
        for (int t = 0; t < waitTicks; t++)
        {
            if (P.HasItem(itemType))
                yield break;

            for (int i = 0; i < Main.maxItems; i++)
            {
                Item it = Main.item[i];
                if (it is { active: true } && it.type == itemType
                    && (it.Center.DistanceSQ(nearPos) <= 1800f * 1800f || it.Center.DistanceSQ(P.Center) <= 1800f * 1800f))
                {
                    Move(it.Bottom);
                    break;
                }
            }
            yield return 1;
        }
    }

    private bool ConvoyLab_HasOrNearbyItem(int itemType, Vector2 nearPos)
    {
        if (P.HasItem(itemType))
            return true;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it is { active: true } && it.type == itemType
                && (it.Center.DistanceSQ(nearPos) <= 1800f * 1800f || it.Center.DistanceSQ(P.Center) <= 1800f * 1800f))
                return true;
        }
        return false;
    }

    private static Vector2 ConvoyLab_ResolveWatchVault(Vector2 anchor)
    {
        Vector2 guardPost = Conquest.Post(24);
        if (guardPost != Vector2.Zero
            && guardPost.DistanceSQ(anchor) <= 320f * 320f
            && ConvoyLab_TryFindFloor(guardPost, out Vector2 guardFloor, 30, 52, 12, 16))
        {
            return guardFloor;
        }
        return anchor;
    }

    private static Vector2 ConvoyLab_SnapFloor(Vector2 origin, int width, int height, int riseTiles, int dropTiles) =>
        ConvoyLab_TryFindFloor(origin, out Vector2 floor, width, height, riseTiles, dropTiles) ? floor : origin;

    private static bool ConvoyLab_TryFindFloor(
        Vector2 origin, out Vector2 floor, int width, int height, int riseTiles, int dropTiles)
    {
        floor = origin;
        if (origin == Vector2.Zero || !float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            return false;

        int tx = (int)(origin.X / 16f);
        int ty = (int)((origin.Y + 2f) / 16f);
        if (!WorldGen.InWorld(tx, ty, 22))
            return false;

        int maxDist = Math.Max(riseTiles, dropTiles);
        for (int d = 0; d <= maxDist; d++)
        {
            int tries = d == 0 ? 1 : 2;
            for (int side = 0; side < tries; side++)
            {
                bool up = side == 1;
                if (up && d > riseTiles) continue;
                if (!up && d > dropTiles) continue;

                int j = ty + (up ? -d : d);
                if (!WorldGen.InWorld(tx, j, 22)) continue;

                Tile tile = Main.tile[tx, j];
                if (!tile.HasUnactuatedTile) continue;
                if (!Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]) continue;

                Vector2 feet = new(tx * 16f + 8f, j * 16f);
                Vector2 topLeft = feet - new Vector2(width * 0.5f, height);
                if (Collision.SolidCollision(topLeft, width, height)) continue;
                if (Collision.LavaCollision(topLeft, width, height)) continue;

                floor = feet;
                return true;
            }
        }
        return false;
    }

    private static bool ConvoyLab_IsHostileModNpc(NPC n)
    {
        if (n == null || !n.active || n.friendly || n.townNPC || n.immortal || n.dontTakeDamage || n.life <= 0)
            return false;
        if (n.ModNPC?.Mod?.Name != "Warhammer40kMod")
            return false;
        if (n.type == ModContent.NPCType<EnvoysEmissary>())
            return false;
        return true;
    }

    private static NPC ConvoyLab_FindNpcByType(int npcType, Vector2 center, float radius)
    {
        float rSq = radius * radius;
        NPC best = null;
        float bestSq = float.MaxValue;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != npcType || n.life <= 0 || n.immortal || n.dontTakeDamage)
                continue;
            float dSq = n.Center.DistanceSQ(center);
            if (dSq <= rSq && dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    private static NPC ConvoyLab_FindNearestHostileModNpc(Vector2 from, Vector2 arenaCenter, float arenaRadius, int excludeType)
    {
        float arenaSq = arenaRadius * arenaRadius;
        NPC best = null;
        float bestSq = float.MaxValue;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!ConvoyLab_IsHostileModNpc(n))
                continue;
            if (excludeType >= 0 && n.type == excludeType)
                continue;
            if (n.Center.DistanceSQ(arenaCenter) > arenaSq)
                continue;
            float dSq = n.Center.DistanceSQ(from);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    private static int ConvoyLab_CountHostileModNpcs(Vector2 center, float radius)
    {
        float rSq = radius * radius;
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (ConvoyLab_IsHostileModNpc(n) && n.Center.DistanceSQ(center) <= rSq)
                count++;
        }
        return count;
    }

    private static bool ConvoyLab_HasProjectileType(int projType)
    {
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == projType)
                return true;
        }
        return false;
    }

    private static int ConvoyLab_CountWatchProjectiles()
    {
        int waveType = ModContent.ProjectileType<WatchShockWave>();
        int boltType = ModContent.ProjectileType<WatchRiftBolt>();
        int count = 0;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == waveType || proj.type == boltType)
                count++;
        }
        return count;
    }

    private static string ConvoyLab_LocPrefix(string subKey)
    {
        string fullKey = "Mods.Warhammer40kMod." + subKey;
        string sample = Language.GetTextValue(fullKey, "\x1F", "\x1F", "\x1F", "\x1F");
        if (string.IsNullOrEmpty(sample) || sample == fullKey)
            return string.Empty;
        int idx = sample.IndexOf('\x1F');
        return idx > 0 ? sample[..idx] : sample;
    }

    private static bool ConvoyLab_StartsWith(string text, string prefix) =>
        !string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(prefix) && text.StartsWith(prefix, StringComparison.Ordinal);

    private static int ConvoyLab_ParseInts(string text, int[] dest)
    {
        int found = 0;
        if (string.IsNullOrEmpty(text))
            return 0;

        int i = 0;
        while (i < text.Length && found < dest.Length)
        {
            if (text[i] is >= '0' and <= '9')
            {
                int val = 0;
                while (i < text.Length && text[i] is >= '0' and <= '9')
                {
                    val = val * 10 + (text[i] - '0');
                    i++;
                }
                dest[found++] = val;
            }
            else
            {
                i++;
            }
        }
        return found;
    }
}
