using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Doctrines;

namespace AtlasCheck;

public sealed partial class Check : ModSystem
{
    private const int TrialDefaultTimeoutTicks = 3600;
    private const int TrialHoldTimeoutTicks = 4500;
    private const int TrialEndResetWaitTicks = 220;

    private IEnumerable<int> TestTrials()
    {
        bool verifiedProgressGate=false;
        TrialsSystem sys = TrialsSystem.Instance;
        if (sys == null)
        {
            Checkpoint("trials_system_present", false, "TrialsSystem.Instance is null.");
            yield break;
        }
        Checkpoint("trials_system_present", true, $"Channel={sys.Channel}");

        // Verify all 5 world sites are generated before running trial automation.
        var missingSites = new List<int>();
        for (int s = 0; s < Conquest.Sites; s++)
        {
            if (Conquest.Site(s) == Vector2.Zero)
                missingSites.Add(s);
        }

        if (missingSites.Count > 0)
        {
            string missingText = string.Join(",", missingSites);
            Log("trials_sites_missing", new { missingSites = missingText, expected = Conquest.Sites });
            Checkpoint("trials_sites_present", false, $"Missing sites: [{missingText}]. Aborting.");
            yield break;
        }
        Checkpoint("trials_sites_present", true, "All 5 sites present.");

        if (!Conquest.Clean(P))
        {
            Checkpoint("trials_player_clean", false, "Conquest.Clean(P) is false at test start. Aborting.");
            yield break;
        }
        Checkpoint("trials_player_clean", true, "Player is clean and eligible.");

        // Ensure world starts idle (withdraw only if a trial was somehow already active).
        if (sys.Active)
        {
            foreach (int w in TrialWaitIdle(sys, sys.Faction, TrialEndResetWaitTicks))
                yield return w;
        }
        for (int i = 0; i < 60 && Conquest.Busy; i++)
            yield return 1;

        if (Conquest.Busy || sys.Active)
        {
            Checkpoint("trials_world_idle", false, $"World busy before start (sys.Active={sys.Active}, Busy={Conquest.Busy}). Aborting.");
            yield break;
        }
        Checkpoint("trials_world_idle", true, "No competing active event.");

        int start = Math.Clamp(Offset, 0, Conquest.Factions);
        int end = Limit > 0 ? Math.Min(Conquest.Factions, start + Limit) : Conquest.Factions;
        int planned = Math.Max(0, end - start);

        Log("trials_run_plan", new
        {
            mode = Mode ?? "",
            offset = Offset,
            limit = Limit,
            start,
            end,
            planned,
            totalFactions = Conquest.Factions,
            aids = "Conquest.Advance used ONLY for prerequisite ranks 0->1->2 (never 2->3); previously verified Seal reward items tidied from inventory when free slots < 8."
        });

        if (planned == 0)
        {
            Checkpoint("trials_slice_valid", true, $"Empty slice requested (Offset={Offset}, Limit={Limit}, start={start}, end={end}).");
            yield break;
        }

        int foeType = ModContent.NPCType<TrialsFoeNpc>();
        int objType = ModContent.NPCType<TrialsObjectiveNpc>();
        int hazType = ModContent.ProjectileType<TrialsHazardProj>();

        var verifiedRewardTypes = new HashSet<int>();
        var failedFactions = new List<int>();
        var timedOutFactions = new List<int>();
        int attempted = 0;
        int wonCount = 0;
        int rewardVerifiedCount = 0;
        int practiceRunCount = 0;
        int cleanupLeakCount = 0;
        bool gateCheckDone = false;
        bool withdrawCheckDone = false;

        for (int f = start; f < end; f++)
        {
            attempted++;
            string factionName = Conquest.Faction(f);
            Vector2 post = Conquest.Post(f);

            if (post == Vector2.Zero)
            {
                failedFactions.Add(f);
                Checkpoint($"trial_f{f:00}_start", false, $"Post({f}) is Vector2.Zero for '{factionName}'.");
                Log("trial_result", new { faction = f, factionName, ok = false, stage = "post_missing" });
                continue;
            }

            // Guarantee idle state before starting each trial.
            if (sys.Active || Conquest.Busy)
            {
                foreach (int w in TrialWaitIdle(sys, f, TrialEndResetWaitTicks))
                    yield return w;
            }
            ClearFoes();
            Move(post);
            for (int w = 0; w < 4; w++)
                yield return 1;

            if (!Conquest.At(P, f))
            {
                Move(post);
                yield return 1;
                yield return 1;
            }

            // Honest Rank-0 gate check once on the first eligible fresh faction in the slice.
            int initialRank = Conquest.Rank(P, f);
            if (!gateCheckDone && initialRank == 0)
            {
                gateCheckDone = true;
                string lockedStatus = Conquest.Status(sys.Channel, P, f);
                Conquest.Send(sys.Channel, 0, f);
                for (int w = 0; w < 4; w++)
                    yield return 1;
                bool rejected = !sys.Active;
                Checkpoint("trial_gate_rank0_rejected", rejected,
                    $"f={f} rank=0 rejected={!sys.Active}, status='{lockedStatus}'");
                if (sys.Active)
                {
                    foreach (int w in TrialWaitIdle(sys, f, TrialEndResetWaitTicks))
                        yield return w;
                }
            }

            // Prerequisite setup ONLY: advance 0->1->2 via public Conquest.Advance (never 2->3).
            bool prereqAdvanced = false;
            int rankNow = Conquest.Rank(P, f);
            if (rankNow == 0)
            {
                bool a0 = Conquest.Advance(P, f, 0);
                prereqAdvanced |= a0;
                rankNow = Conquest.Rank(P, f);
            }
            if (rankNow == 1)
            {
                bool a1 = Conquest.Advance(P, f, 1);
                prereqAdvanced |= a1;
                rankNow = Conquest.Rank(P, f);
            }
            if (prereqAdvanced)
            {
                Log("trial_fixture_aid", new
                {
                    faction = f,
                    factionName,
                    aid = "Conquest.Advance_prereq_only",
                    initialRank,
                    preparedRank = rankNow
                });
            }

            if (!verifiedProgressGate && rankNow==2 && Mobilization.TrialRequirement(f)!=null)
            {
                Conquest.Send(3,0,f);
                yield return 8;
                Checkpoint("trial_trophy_locked",!sys.Active && Conquest.Rank(P,f)==2,Conquest.Status(3,P,f));
                if (sys.Active) yield break;
                var crusade=Warhammer40kMod.Common.Systems.Crusade.World;
                var tag=new Terraria.ModLoader.IO.TagCompound();
                crusade.SaveWorldData(tag);
                tag["defended"]=7;
                tag["defeated"]=63;
                crusade.LoadWorldData(tag);
                verifiedProgressGate=true;
                Log("trial_fixture_aid", new { aid = "Campaign trophies supplied after proving entry lock" });
            }
            if (rankNow < 2)
            {
                failedFactions.Add(f);
                Checkpoint($"trial_f{f:00}_start", false, $"Failed to prepare rank 2 (rank={rankNow}, clean={Conquest.Clean(P)}).");
                Log("trial_result", new { faction = f, factionName, ok = false, stage = "prereq_failed", initialRank, rankNow });
                continue;
            }

            // One-time verification of public action=1 graceful withdrawal without granting rank/rewards.
            if (!withdrawCheckDone && rankNow == 2)
            {
                withdrawCheckDone = true;
                Move(post);
                yield return 1;
                Conquest.Send(sys.Channel, 0, f);
                for (int w = 0; w < 12 && !sys.Active; w++)
                    yield return 1;

                bool startedForWithdraw = sys.Active && sys.Faction == f;
                for (int w = 0; w < 5 && sys.Active; w++)
                    yield return 1;

                Conquest.Send(sys.Channel, 1, 0);
                for (int w = 0; w < 12 && sys.Active && sys.Phase != TrialsPhase.Withdrawn; w++)
                    yield return 1;

                bool enteredWithdrawn = sys.Phase == TrialsPhase.Withdrawn || !sys.Active;
                foreach (int w in TrialWaitIdle(sys, f, TrialEndResetWaitTicks))
                    yield return w;

                TrialCountActiveEntities(foeType, objType, hazType, out int wFoes, out int wObjs, out int wHaz);
                bool rankUnchanged = Conquest.Rank(P, f) == 2;
                bool cleanAfterWithdraw = !sys.Active && sys.Phase == TrialsPhase.Idle && wFoes == 0 && wObjs == 0 && wHaz == 0;
                Checkpoint("trial_action1_withdraw", startedForWithdraw && enteredWithdrawn && rankUnchanged && cleanAfterWithdraw,
                    $"f={f} started={startedForWithdraw} withdrawn={enteredWithdrawn} rankStill2={rankUnchanged} clean={cleanAfterWithdraw} rem=({wFoes},{wObjs},{wHaz})");

                Move(post);
                for (int w = 0; w < 3; w++)
                    yield return 1;
            }

            // Reward item types and inventory headroom preparation.
            int weaponType = Conquest.Weapon(f);
            int helmType = Conquest.Armor(f, 0);
            int bodyType = Conquest.Armor(f, 1);
            int legsType = Conquest.Armor(f, 2);

            int tidied = TrialTidyVerifiedRewards(verifiedRewardTypes, weaponType, helmType, bodyType, legsType);
            if (tidied > 0)
            {
                Log("trial_inventory_tidy", new
                {
                    beforeFaction = f,
                    clearedSlots = tidied,
                    freeSlotsAfter = TrialCountEmptyInventorySlots()
                });
            }

            int rankBefore = Conquest.Rank(P, f);
            int clearedBefore = Conquest.Count(P);
            int weaponBefore = TrialCountItemInInventory(weaponType) + TrialCountItemDroppedNear(weaponType, 400f);
            int helmBefore = TrialCountItemInInventory(helmType) + TrialCountItemDroppedNear(helmType, 400f);
            int bodyBefore = TrialCountItemInInventory(bodyType) + TrialCountItemDroppedNear(bodyType, 400f);
            int legsBefore = TrialCountItemInInventory(legsType) + TrialCountItemDroppedNear(legsType, 400f);
            bool hadDoctrineBefore = f < 24 && (P.GetModPlayer<DoctrinePlayer>().UnlockedMask & (1u << f)) != 0;
            string readyStatus = Conquest.Status(sys.Channel, P, f);

            // Real public trial start via Conquest.Send(channel=3, action=0, value=f).
            ClearFoes();
            Move(post);
            yield return 1;
            Conquest.Send(sys.Channel, 0, f);

            for (int w = 0; w < 18 && !(sys.Active && sys.Faction == f); w++)
                yield return 1;

            bool started = sys.Active && sys.Faction == f && sys.IsBattle && Conquest.Busy && Conquest.NewBattle;
            if (!started)
            {
                failedFactions.Add(f);
                Checkpoint($"trial_f{f:00}_start", false,
                    $"Did not start cleanly (Active={sys.Active}, Faction={sys.Faction}, Busy={Conquest.Busy}, At={Conquest.At(P, f)}, Clean={Conquest.Clean(P)}).");
                Log("trial_result", new { faction = f, factionName, ok = false, stage = "start_failed", active = sys.Active, sysFaction = sys.Faction });
                if (sys.Active)
                {
                    foreach (int w in TrialWaitIdle(sys, f, TrialEndResetWaitTicks))
                        yield return w;
                }
                continue;
            }
            Checkpoint($"trial_f{f:00}_start", true,
                $"Started f={f} '{factionName}' Serial={sys.Serial} FocusKind={sys.FocusKind} TimeLimit={sys.TimeLimit} ReadyStatus='{readyStatus}'");

            // Active trial combat & objective automation loop.
            int timeoutBudget = sys.FocusKind is 2 or 3 ? TrialHoldTimeoutTicks : TrialDefaultTimeoutTicks;
            int elapsed = 0;
            int activeStage = 0;
            int stageSeenMask = 0;
            int maxStageReached = 0;
            int strikesSucceeded = 0;
            int strikesRejected = 0;
            int objectivesStruck = 0;
            int foesStruck = 0;
            int hazardTicksObserved = 0;
            int maxConcurrentHazards = 0;
            int minMeterA = 100;
            int maxMeterB = 0;
            int nextStrikeTick = 0;
            string activeStatusSample = "";

            bool stillStage1Taken = false;
            bool stillStage3Taken = false;
            bool timedOut = false;

            var deprioritizedObjs = new Dictionary<int, int>();
            var skipFoeUntil = new Dictionary<int, int>();
            var foeMissCount = new Dictionary<int, int>();

            List<Vector2> zoneProbes = null;
            Vector2? lockedZoneFeet = null;
            int probeIdx = 0;
            int probeHoldTicks = 0;
            int probeMeterStart = 0;
            int lockedLastMeter = 0;
            int lockedTicksWithoutGain = 0;
            int lastGoalSeen = -1;

            while (sys.Active && sys.Faction == f &&
                   sys.Phase is not (TrialsPhase.Victory or TrialsPhase.Defeat or TrialsPhase.Withdrawn))
            {
                elapsed++;
                if (elapsed > timeoutBudget)
                {
                    timedOut = true;
                    break;
                }

                if (sys.FocusKind is 1 or 2 or 4)
                    minMeterA = Math.Min(minMeterA, sys.MeterA);
                maxMeterB = Math.Max(maxMeterB, sys.MeterB);

                if (sys.Phase == TrialsPhase.Prep)
                {
                    Vector2 prepFeet = sys.FocusKind is 1 or 2 or 4 && sys.FocusPos != Vector2.Zero
                        ? TrialSafeHoldFeet(sys.FocusPos, sys)
                        : sys.Anchor;
                    if (prepFeet != Vector2.Zero && Vector2.Distance(P.Bottom, prepFeet) > 40f)
                        Move(prepFeet);
                    yield return 1;
                    continue;
                }

                // Active combat stages (Stage1, Stage2, Stage3).
                if (sys.Stage != activeStage)
                {
                    activeStage = sys.Stage;
                    if (activeStage is >= 1 and <= 3)
                        stageSeenMask |= 1 << (activeStage - 1);
                    maxStageReached = Math.Max(maxStageReached, activeStage);
                    deprioritizedObjs.Clear();
                    skipFoeUntil.Clear();
                    foeMissCount.Clear();
                    zoneProbes = null;
                    lockedZoneFeet = null;
                    probeIdx = 0;
                    probeHoldTicks = 0;
                    probeMeterStart = sys.MeterA;
                    lockedLastMeter = sys.MeterA;
                    lockedTicksWithoutGain = 0;
                    lastGoalSeen = sys.GoalCurrent;
                }

                if (string.IsNullOrEmpty(activeStatusSample))
                    activeStatusSample = Conquest.Status(sys.Channel, P, f);

                TrialCountActiveEntities(foeType, objType, hazType, out int foeCount, out int objCount, out int hazCount);
                if (hazCount > 0)
                {
                    hazardTicksObserved++;
                    if (hazCount > maxConcurrentHazards)
                        maxConcurrentHazards = hazCount;
                }

                // Capture representative key stills during active combat.
                if (!stillStage1Taken && TrialIsShowcaseFaction(f, start, end) && activeStage == 1 && (foeCount > 0 || objCount > 0) && sys.StageTick >= 15)
                {
                    stillStage1Taken = true;
                    Still(TrialStillName(f, "stage1"));
                    yield return 1;
                    yield return 1;
                    continue;
                }
                if (!stillStage3Taken && TrialNeedsBossStill(f, end) && activeStage == 3 && (foeCount > 0 || objCount > 0) && sys.StageTick >= 15)
                {
                    stillStage3Taken = true;
                    Still(TrialStillName(f, "stage3"));
                    yield return 1;
                    yield return 1;
                    continue;
                }

                // Priority 1: Destructible trial objectives (Conduits, Totems, Capacitors, Seals, Obelisks, Cysts, ReanimCores, ServoNodes, etc.).
                if (objCount > 0)
                {
                    NPC obj = TrialPickObjective(objType, deprioritizedObjs, elapsed);
                    if (obj != null)
                    {
                        Vector2 approach = TrialSafeApproach(obj.Center, sys.Anchor, sys, preferRing: false);
                        Move(approach);
                        P.direction = obj.Center.X >= P.Center.X ? 1 : -1;

                        if (elapsed >= nextStrikeTick && obj.immune[P.whoAmI] <= 0)
                        {
                            int hpBefore = obj.life;
                            bool hit = Strike(obj, 4000);
                            nextStrikeTick = elapsed + 3;
                            if (hit)
                            {
                                strikesSucceeded++;
                                objectivesStruck++;
                                int dealt = hpBefore - obj.life;
                                // If an objective has soft armor (e.g. out-of-order Mechanists node), rotate to another node.
                                if (obj.active && dealt > 0 && dealt < 1000 && objCount > 1)
                                    deprioritizedObjs[obj.whoAmI] = elapsed + 60;
                            }
                            else
                            {
                                strikesRejected++;
                            }
                        }
                    }
                    yield return 1;
                    continue;
                }

                // Priority 2: Active trial foes (prioritize core hunters near FocusPos when defending/escorting).
                if (foeCount > 0)
                {
                    NPC foe = TrialPickFoe(foeType, sys, skipFoeUntil, elapsed);
                    if (foe != null)
                    {
                        int misses = foeMissCount.GetValueOrDefault(foe.whoAmI, 0);
                        Vector2 approach = misses >= 2
                            ? TrialClampToArena(new Vector2(foe.Center.X, foe.Center.Y + P.height * 0.5f), sys, preferRing: false)
                            : TrialSafeApproach(foe.Center, sys.Anchor, sys, preferRing: sys.FocusKind == 4);
                        Move(approach);
                        P.direction = foe.Center.X >= P.Center.X ? 1 : -1;

                        if (elapsed >= nextStrikeTick && foe.immune[P.whoAmI] <= 0)
                        {
                            bool hit = Strike(foe, 4000);
                            nextStrikeTick = elapsed + 3;
                            if (hit)
                            {
                                strikesSucceeded++;
                                foesStruck++;
                                foeMissCount.Remove(foe.whoAmI);
                            }
                            else
                            {
                                strikesRejected++;
                                misses++;
                                foeMissCount[foe.whoAmI] = misses;
                                if (misses >= 10 && foeCount > 1)
                                {
                                    skipFoeUntil[foe.whoAmI] = elapsed + 20;
                                    foeMissCount[foe.whoAmI] = 0;
                                }
                            }
                        }
                    }
                    yield return 1;
                    continue;
                }

                // Priority 3: Active positional / zone goals (Escort, Waypoint Sprint, Tactical Hold / Sacred Braziers).
                if (sys.FocusKind == 2 && sys.MeterB < 100)
                {
                    Vector2 escortFeet = TrialSafeHoldFeet(sys.FocusPos, sys);
                    Move(escortFeet);
                    yield return 1;
                    continue;
                }

                if (sys.GoalTarget > 0 && sys.GoalCurrent < sys.GoalTarget)
                {
                    if (sys.GoalCurrent != lastGoalSeen || zoneProbes == null)
                    {
                        lastGoalSeen = sys.GoalCurrent;
                        zoneProbes = TrialBuildZoneProbes(sys.Anchor, sys.GoalCurrent % 3, isWaypoint: true, anchorFirst: false);
                        probeIdx = 0;
                        probeHoldTicks = 0;
                    }

                    Vector2 probeCenter = zoneProbes[probeIdx % zoneProbes.Count];
                    Move(TrialSafeHoldFeet(probeCenter, sys));
                    probeHoldTicks++;
                    if (probeHoldTicks >= 2)
                    {
                        probeHoldTicks = 0;
                        probeIdx++;
                    }
                    yield return 1;
                    continue;
                }

                if (sys.FocusKind == 3 && sys.ZoneCount > 0 && sys.MeterA < 100)
                {
                    if (lockedZoneFeet.HasValue)
                    {
                        Move(lockedZoneFeet.Value);
                        if (sys.MeterA > lockedLastMeter)
                        {
                            lockedLastMeter = sys.MeterA;
                            lockedTicksWithoutGain = 0;
                        }
                        else
                        {
                            lockedTicksWithoutGain++;
                            if (lockedTicksWithoutGain >= 15)
                            {
                                lockedZoneFeet = null;
                                probeHoldTicks = 0;
                                probeIdx++;
                            }
                        }
                    }
                    else
                    {
                        if (zoneProbes == null)
                        {
                            bool singleAnchorZone = sys.ZoneCount == 1;
                            zoneProbes = TrialBuildZoneProbes(sys.Anchor, Math.Clamp(sys.Stage - 1, 0, 2), isWaypoint: false, anchorFirst: singleAnchorZone);
                            probeIdx = 0;
                            probeHoldTicks = 0;
                            probeMeterStart = sys.MeterA;
                        }

                        if (probeHoldTicks == 0)
                            probeMeterStart = sys.MeterA;

                        Vector2 probeCenter = zoneProbes[probeIdx % zoneProbes.Count];
                        Vector2 probeFeet = TrialSafeHoldFeet(probeCenter, sys);
                        Move(probeFeet);
                        probeHoldTicks++;

                        if (sys.MeterA > probeMeterStart)
                        {
                            lockedZoneFeet = probeFeet;
                            lockedLastMeter = sys.MeterA;
                            lockedTicksWithoutGain = 0;
                        }
                        else if (probeHoldTicks >= 6)
                        {
                            probeHoldTicks = 0;
                            probeIdx++;
                        }
                    }
                    yield return 1;
                    continue;
                }

                // Idle / waiting for 12-tick empty-stage transition: stay safely inside focus/ring/arena.
                Vector2 idleFeet = sys.FocusKind is 1 or 4 && sys.FocusPos != Vector2.Zero
                    ? TrialSafeHoldFeet(sys.FocusPos, sys)
                    : sys.Anchor;
                if (idleFeet != Vector2.Zero && Vector2.Distance(P.Bottom, idleFeet) > 48f)
                    Move(idleFeet);
                yield return 1;
            }

            TrialsPhase endPhase = sys.Phase;
            bool victory = !timedOut && endPhase == TrialsPhase.Victory;
            bool tainted = sys.Tainted;
            bool practiceRun = sys.PracticeRun;

            if (victory)
            {
                wonCount++;
                if (TrialNeedsBossStill(f, end) || f == start)
                {
                    Still(TrialStillName(f, "victory"));
                    yield return 1;
                    yield return 1;
                }
            }
            else
            {
                Still(TrialStillName(f, "issue"));
                yield return 1;
                yield return 1;
                failedFactions.Add(f);
                if (timedOut)
                    timedOutFactions.Add(f);
            }

            Checkpoint($"trial_f{f:00}_victory", victory,
                $"f={f} '{factionName}' phase={endPhase} timedOut={timedOut} ticks={elapsed} stagesMask=0x{stageSeenMask:X} maxStage={maxStageReached} strikes={strikesSucceeded}/{strikesSucceeded + strikesRejected} objs={objectivesStruck} foes={foesStruck} hazTicks={hazardTicksObserved}");

            // On victory, let P pick up QuickSpawnItem rewards and verify progression & drops.
            bool rewardsOk = false;
            int rankAfter = Conquest.Rank(P, f);
            int clearedAfter = Conquest.Count(P);
            int weaponDelta = 0, helmDelta = 0, bodyDelta = 0, legsDelta = 0;
            bool doctrineOk = f >= 24;

            if (victory)
            {
                if (rankBefore == 2)
                {
                    for (int pick = 0; pick < 36; pick++)
                    {
                        weaponDelta = TrialCountItemInInventory(weaponType) - weaponBefore;
                        helmDelta = TrialCountItemInInventory(helmType) - helmBefore;
                        bodyDelta = TrialCountItemInInventory(bodyType) - bodyBefore;
                        legsDelta = TrialCountItemInInventory(legsType) - legsBefore;

                        if (weaponDelta >= 1 && helmDelta >= 1 && bodyDelta >= 1 && legsDelta >= 1)
                            break;

                        // Nudge onto any matching dropped reward item if it bounced aside.
                        if (weaponDelta < 1 && TrialMoveToDroppedItem(weaponType)) { }
                        else if (helmDelta < 1 && TrialMoveToDroppedItem(helmType)) { }
                        else if (bodyDelta < 1 && TrialMoveToDroppedItem(bodyType)) { }
                        else if (legsDelta < 1 && TrialMoveToDroppedItem(legsType)) { }

                        yield return 1;
                    }

                    rankAfter = Conquest.Rank(P, f);
                    clearedAfter = Conquest.Count(P);
                    weaponDelta = (TrialCountItemInInventory(weaponType) + TrialCountItemDroppedNear(weaponType, 400f)) - weaponBefore;
                    helmDelta = (TrialCountItemInInventory(helmType) + TrialCountItemDroppedNear(helmType, 400f)) - helmBefore;
                    bodyDelta = (TrialCountItemInInventory(bodyType) + TrialCountItemDroppedNear(bodyType, 400f)) - bodyBefore;
                    legsDelta = (TrialCountItemInInventory(legsType) + TrialCountItemDroppedNear(legsType, 400f)) - legsBefore;
                    doctrineOk = f >= 24 || (P.GetModPlayer<DoctrinePlayer>().UnlockedMask & (1u << f)) != 0;

                    rewardsOk = !tainted && !practiceRun
                        && rankAfter == 3
                        && clearedAfter == clearedBefore + 1
                        && weaponType > 0 && helmType > 0 && bodyType > 0 && legsType > 0
                        && weaponDelta >= 1 && helmDelta >= 1 && bodyDelta >= 1 && legsDelta >= 1
                        && doctrineOk;

                    if (rewardsOk)
                    {
                        rewardVerifiedCount++;
                        verifiedRewardTypes.Add(weaponType);
                        verifiedRewardTypes.Add(helmType);
                        verifiedRewardTypes.Add(bodyType);
                        verifiedRewardTypes.Add(legsType);
                    }
                    else
                    {
                        if (!failedFactions.Contains(f))
                            failedFactions.Add(f);
                    }

                    Checkpoint($"trial_f{f:00}_rewards", rewardsOk,
                        $"f={f} rank={rankBefore}->{rankAfter} cleared={clearedBefore}->{clearedAfter} tainted={tainted} practice={practiceRun} deltas(W/H/B/L)=({weaponDelta},{helmDelta},{bodyDelta},{legsDelta}) doctrineOk={doctrineOk} (hadBefore={hadDoctrineBefore})");
                }
                else
                {
                    practiceRunCount++;
                    rewardsOk = rankAfter == 3;
                    Checkpoint($"trial_f{f:00}_rewards", rewardsOk,
                        $"f={f} already Rank 3 (practiceRun={practiceRun}); first-clear reward grant not applicable, rank preserved={rankAfter}.");
                }
            }
            else
            {
                Checkpoint($"trial_f{f:00}_rewards", false, $"Skipped reward verification because trial f={f} did not win (phase={endPhase}, timedOut={timedOut}).");
            }

            // Robust reset back to Idle (with public withdraw if timed out) and zero-leak verification.
            foreach (int w in TrialWaitIdle(sys, f, TrialEndResetWaitTicks))
                yield return w;

            TrialCountActiveEntities(foeType, objType, hazType, out int remFoes, out int remObjs, out int remHaz);
            bool cleanupOk = !sys.Active && sys.Phase == TrialsPhase.Idle && !Conquest.Busy
                && remFoes == 0 && remObjs == 0 && remHaz == 0;
            if (!cleanupOk)
            {
                cleanupLeakCount++;
                if (!failedFactions.Contains(f))
                    failedFactions.Add(f);
            }
            Checkpoint($"trial_f{f:00}_cleanup", cleanupOk,
                $"f={f} active={sys.Active} phase={sys.Phase} busy={Conquest.Busy} remFoes={remFoes} remObjs={remObjs} remHaz={remHaz}");

            Log("trial_result", new
            {
                faction = f,
                factionName,
                homeSite = Conquest.Home(f),
                initialRank,
                rankBefore,
                rankAfter,
                victory,
                rewardsOk,
                cleanupOk,
                timedOut,
                endPhase = endPhase.ToString(),
                elapsedTicks = elapsed,
                stageSeenMask,
                maxStageReached,
                strikesSucceeded,
                strikesRejected,
                objectivesStruck,
                foesStruck,
                hazardTicksObserved,
                maxConcurrentHazards,
                minMeterA,
                maxMeterB,
                tainted,
                practiceRun,
                weaponDelta,
                helmDelta,
                bodyDelta,
                legsDelta,
                doctrineOk,
                activeStatusSample
            });

            // Small breather between trials.
            for (int w = 0; w < 4; w++)
                yield return 1;
        }

        string failedText = string.Join(",", failedFactions);
        string timedOutText = string.Join(",", timedOutFactions);
        Log("trials_summary", new
        {
            start,
            end,
            planned,
            attempted,
            wonCount,
            rewardVerifiedCount,
            practiceRunCount,
            failedCount = failedFactions.Count,
            timedOutCount = timedOutFactions.Count,
            cleanupLeakCount,
            totalClearedNow = Conquest.Count(P),
            failedFactions = failedText,
            timedOutFactions = timedOutText
        });

        Checkpoint("trials_suite_complete", failedFactions.Count == 0 && attempted == planned,
            $"Slice [{start}..{end}): attempted={attempted}/{planned} won={wonCount} rewardsVerified={rewardVerifiedCount} practice={practiceRunCount} failed={failedFactions.Count} ([{failedText}]) timedOut={timedOutFactions.Count} cleanupLeaks={cleanupLeakCount} totalCleared={Conquest.Count(P)}");
    }

    private static bool TrialIsShowcaseFaction(int f, int start, int end)
        => f == start || f == end - 1 || f is 0 or 1 or 3 or 4 or 6 or 7 or 8 or 12 or 18 or 26 or 28 or 31 or 32 or 33;

    private static bool TrialNeedsBossStill(int f, int end)
        => f == end - 1 || f is 0 or 12 or 18 or 28 or 33;

    private static string TrialStillName(int f, string tag)
        => $"trial_f{f:00}_{tag}";

    private int TrialCountEmptyInventorySlots()
    {
        int count = 0;
        int limit = Math.Min(50, P.inventory.Length);
        for (int i = 0; i < limit; i++)
        {
            Item it = P.inventory[i];
            if (it == null || it.IsAir)
                count++;
        }
        return count;
    }

    private int TrialCountItemInInventory(int itemType)
    {
        if (itemType <= 0)
            return 0;
        int total = 0;
        int limit = Math.Min(50, P.inventory.Length);
        for (int i = 0; i < limit; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == itemType)
                total += it.stack;
        }
        return total;
    }

    private int TrialCountItemDroppedNear(int itemType, float radius)
    {
        if (itemType <= 0)
            return 0;
        int total = 0;
        float rSq = radius * radius;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it != null && it.active && !it.IsAir && it.type == itemType
                && Vector2.DistanceSquared(it.Center, P.Center) <= rSq)
            {
                total += it.stack;
            }
        }
        return total;
    }

    private bool TrialMoveToDroppedItem(int itemType)
    {
        if (itemType <= 0)
            return false;
        float bestSq = 640f * 640f;
        Item best = null;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it == null || !it.active || it.IsAir || it.type != itemType)
                continue;
            float dSq = Vector2.DistanceSquared(it.Center, P.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = it;
            }
        }
        if (best == null)
            return false;
        Move(new Vector2(best.Center.X, best.Center.Y + P.height * 0.5f));
        return true;
    }

    private int TrialTidyVerifiedRewards(HashSet<int> verifiedTypes, int keepW, int keepH, int keepB, int keepL)
    {
        if (verifiedTypes.Count == 0 || TrialCountEmptyInventorySlots() >= 8)
            return 0;

        int cleared = 0;
        int limit = Math.Min(50, P.inventory.Length);
        for (int i = 0; i < limit; i++)
        {
            Item it = P.inventory[i];
            if (it == null || it.IsAir)
                continue;
            int t = it.type;
            if (t == keepW || t == keepH || t == keepB || t == keepL)
                continue;
            if (!verifiedTypes.Contains(t))
                continue;
            it.TurnToAir();
            cleared++;
        }
        return cleared;
    }

    private static void TrialCountActiveEntities(int foeType, int objType, int hazType, out int foes, out int objs, out int hazards)
    {
        foes = 0;
        objs = 0;
        hazards = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == foeType) foes++;
            else if (n.type == objType) objs++;
        }
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == hazType) hazards++;
        }
    }

    private NPC TrialPickObjective(int objType, Dictionary<int, int> deprioritized, int tick)
    {
        NPC primary = null;
        int primaryWho = int.MaxValue;
        NPC fallback = null;
        float fallbackDistSq = float.MaxValue;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != objType)
                continue;

            bool deprio = deprioritized.TryGetValue(n.whoAmI, out int until) && tick < until;
            if (!deprio)
            {
                if (n.whoAmI < primaryWho)
                {
                    primaryWho = n.whoAmI;
                    primary = n;
                }
            }
            else
            {
                float dSq = Vector2.DistanceSquared(n.Center, P.Center);
                if (dSq < fallbackDistSq)
                {
                    fallbackDistSq = dSq;
                    fallback = n;
                }
            }
        }
        return primary ?? fallback;
    }

    private NPC TrialPickFoe(int foeType, TrialsSystem sys, Dictionary<int, int> skipUntil, int tick)
    {
        bool prioritizeFocus = sys.FocusKind is 1 or 2 or 4 && sys.FocusPos != Vector2.Zero;
        Vector2 refPos = prioritizeFocus ? sys.FocusPos : P.Center;

        NPC best = null;
        float bestDistSq = float.MaxValue;
        NPC fallback = null;
        float fallbackDistSq = float.MaxValue;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != foeType)
                continue;

            float dSq = Vector2.DistanceSquared(n.Center, refPos);
            bool skipped = skipUntil.TryGetValue(n.whoAmI, out int until) && tick < until;
            if (!skipped)
            {
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = n;
                }
            }
            else if (dSq < fallbackDistSq)
            {
                fallbackDistSq = dSq;
                fallback = n;
            }
        }
        return best ?? fallback;
    }

    private Vector2 TrialClampToArena(Vector2 feet, TrialsSystem sys, bool preferRing)
    {
        Vector2 anchor = sys.Anchor;
        if (anchor != Vector2.Zero)
        {
            Vector2 delta = feet - anchor;
            float len = delta.Length();
            if (len > 540f)
                feet = anchor + delta * (540f / len);
        }

        if (preferRing && sys.FocusKind == 4 && sys.FocusPos != Vector2.Zero)
        {
            float maxR = Math.Max(56f, sys.FocusRadius - 24f);
            Vector2 center = feet - new Vector2(0f, P.height * 0.5f);
            Vector2 delta = center - sys.FocusPos;
            float len = delta.Length();
            if (len > maxR)
            {
                center = sys.FocusPos + delta * (maxR / len);
                feet = center + new Vector2(0f, P.height * 0.5f);
            }
        }
        return feet;
    }

    private bool TrialIsNonSolidFeet(Vector2 feet)
    {
        Vector2 topLeft = new(feet.X - P.width * 0.5f, feet.Y - P.height);
        return !Collision.SolidCollision(topLeft, P.width, P.height);
    }

    private Vector2 TrialSafeApproach(Vector2 targetCenter, Vector2 fallbackFeet, TrialsSystem sys, bool preferRing)
    {
        float side = P.Center.X <= targetCenter.X ? -1f : 1f;
        Vector2[] offsets =
        [
            new(side * 54f, P.height * 0.5f),
            new(-side * 54f, P.height * 0.5f),
            new(0f, P.height * 0.5f + 24f),
            new(side * 36f, 8f),
            new(-side * 36f, 8f),
            new(0f, P.height * 0.5f)
        ];

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2 candidate = TrialClampToArena(targetCenter + offsets[i], sys, preferRing);
            if (TrialIsNonSolidFeet(candidate))
                return candidate;
        }

        Vector2 direct = TrialClampToArena(new Vector2(targetCenter.X, targetCenter.Y + P.height * 0.5f), sys, preferRing: false);
        return TrialIsNonSolidFeet(direct) ? direct : (fallbackFeet != Vector2.Zero ? fallbackFeet : direct);
    }

    private Vector2 TrialSafeHoldFeet(Vector2 zoneCenter, TrialsSystem sys)
    {
        Vector2[] nudges =
        [
            new(0f, P.height * 0.5f),
            new(0f, P.height * 0.5f - 16f),
            new(0f, P.height * 0.5f + 16f),
            new(-24f, P.height * 0.5f),
            new(24f, P.height * 0.5f),
            new(0f, P.height * 0.5f - 32f),
            new(0f, P.height * 0.5f + 32f)
        ];

        for (int i = 0; i < nudges.Length; i++)
        {
            Vector2 candidate = TrialClampToArena(zoneCenter + nudges[i], sys, preferRing: false);
            if (TrialIsNonSolidFeet(candidate))
                return candidate;
        }
        return TrialClampToArena(zoneCenter + new Vector2(0f, P.height * 0.5f), sys, preferRing: false);
    }

    private static List<Vector2> TrialBuildZoneProbes(Vector2 anchor, int nominalIndex, bool isWaypoint, bool anchorFirst)
    {
        var list = new List<Vector2>(96);
        if (anchorFirst)
        {
            list.Add(anchor - new Vector2(0f, 24f));
            list.Add(anchor);
        }

        Vector2 baseOffset = nominalIndex switch
        {
            0 => new Vector2(-175f, -12f),
            1 => new Vector2(0f, -86f),
            _ => new Vector2(175f, -12f)
        };

        float[] scales = [1f, 0.65f, 0.32f, 0f];
        float[] yShifts = [0f, -32f, 32f, -64f, 64f, -96f, 96f];
        for (int s = 0; s < scales.Length; s++)
        {
            for (int y = 0; y < yShifts.Length; y++)
            {
                list.Add(anchor + new Vector2(baseOffset.X * scales[s], baseOffset.Y * scales[s] - 22f + yShifts[y]));
            }
        }

        // Complete fallback grid covering FindRoomPoint search bounds.
        int step = isWaypoint ? 60 : 70;
        for (int dy = -220; dy <= 110; dy += step)
        {
            for (int dx = -210; dx <= 210; dx += step)
            {
                list.Add(anchor + new Vector2(dx, dy));
            }
        }
        return list;
    }

    private IEnumerable<int> TrialWaitIdle(TrialsSystem sys, int faction, int maxWaitTicks)
    {
        if (!sys.Active)
            yield break;

        if (sys.Phase is not (TrialsPhase.Victory or TrialsPhase.Defeat or TrialsPhase.Withdrawn))
        {
            Vector2 anchor = sys.Anchor != Vector2.Zero ? sys.Anchor : Conquest.Post(faction);
            if (anchor != Vector2.Zero)
                Move(anchor);
            yield return 1;
            yield return 1;
            Conquest.Send(sys.Channel, 1, 0);

            for (int i = 0; i < 24 && sys.Active && sys.Phase is not (TrialsPhase.Victory or TrialsPhase.Defeat or TrialsPhase.Withdrawn); i++)
                yield return 1;

            if (sys.Active && sys.Phase is not (TrialsPhase.Victory or TrialsPhase.Defeat or TrialsPhase.Withdrawn))
            {
                if (anchor != Vector2.Zero)
                    Move(anchor);
                yield return 1;
                Conquest.Send(sys.Channel, 1, 0);
            }
        }

        for (int i = 0; i < maxWaitTicks && (sys.Active || sys.Phase != TrialsPhase.Idle); i++)
            yield return 1;
    }
}
