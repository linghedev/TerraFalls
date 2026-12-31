using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Necrons;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace AtlasCheck;

internal enum SitesLabControlMode : byte
{
    None = 0,
    LeftClick = 1,
    RightClick = 2
}

internal static class SitesLabInput
{
    public static bool Active;
    public static SitesLabControlMode Mode = SitesLabControlMode.None;
    public static Vector2 AimWorld;
    public static bool EdgePending;

    public static void SetLeftClick(Vector2 aimWorld)
    {
        Active = true;
        Mode = SitesLabControlMode.LeftClick;
        AimWorld = aimWorld;
        EdgePending = true;
    }

    public static void SetRightClick(Vector2 aimWorld)
    {
        Active = true;
        Mode = SitesLabControlMode.RightClick;
        AimWorld = aimWorld;
        EdgePending = true;
    }

    public static void Reset()
    {
        Active = false;
        Mode = SitesLabControlMode.None;
        AimWorld = Vector2.Zero;
        EdgePending = false;
    }
}

public sealed class SitesLabPlayerHooks : ModPlayer
{
    public override void OnEnterWorld() => SitesLabInput.Reset();
    public override void UpdateDead() => SitesLabInput.Reset();

    public override void SetControls()
    {
        if (!SitesLabInput.Active || Player.whoAmI != Main.myPlayer)
            return;

        Vector2 screen = SitesLabInput.AimWorld - Main.screenPosition;
        int mx = Math.Clamp((int)screen.X, 16, Math.Max(32, Main.screenWidth - 17));
        int my = Math.Clamp((int)screen.Y, 16, Math.Max(32, Main.screenHeight - 17));
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;

        Main.playerInventory = false;
        Player.mouseInterface = false;

        switch (SitesLabInput.Mode)
        {
            case SitesLabControlMode.LeftClick:
                Main.mouseLeft = true;
                Main.mouseRight = false;
                Main.mouseLeftRelease = SitesLabInput.EdgePending;
                Main.mouseRightRelease = true;
                Player.controlUseItem = true;
                Player.controlUseTile = false;
                if (SitesLabInput.EdgePending)
                    Player.releaseUseItem = true;
                Player.releaseUseTile = true;
                PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = true;
                PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = false;
                SitesLabInput.EdgePending = false;
                break;

            case SitesLabControlMode.RightClick:
            {
                bool triggerAlt = false;
                if (SitesLabInput.EdgePending)
                {
                    Item held = Player.HeldItem;
                    if (held != null && !held.IsAir && Player.itemAnimation == 0 && Player.itemTime == 0 &&
                        ItemLoader.AltFunctionUse(held, Player))
                    {
                        Player.altFunctionUse = 1;
                        triggerAlt = true;
                        SitesLabInput.EdgePending = false;
                    }
                }

                Main.mouseLeft = false;
                Main.mouseRight = true;
                Main.mouseLeftRelease = true;
                Main.mouseRightRelease = triggerAlt;
                Player.controlUseTile = true;
                Player.controlUseItem = triggerAlt;
                if (triggerAlt)
                {
                    Player.releaseUseItem = true;
                    Player.releaseUseTile = true;
                }
                PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = false;
                PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = true;
                break;
            }
        }
    }
}

public sealed partial class Check : ModSystem
{
    private const int SitesLab_Channel = 9;
    private const int SitesLab_ActionStart = 0;
    private const int SitesLab_ActionInteract = 1;
    private const int SitesLab_ActionPulse = 2;
    private const int SitesLab_ActionWithdraw = 3;

    private const int SitesLab_WinBitBase = 16;
    private const int SitesLab_InteractSpacingTicks = 16; // ReliquaryPlayer.InteractCooldown is 12 ticks
    private const int SitesLab_GateCooldownTicks = 96;    // ReliquaryPlayer.GateCooldown is 90 ticks
    private const int SitesLab_NaturalCleanupBudget = 500; // CelebrateTicks is 420
    private const int SitesLab_BoundsWithdrawBudget = 560; // WithdrawalTicks is 480

    private static readonly string[] SitesLab_Slugs = ["city", "cathedral", "works", "hive", "tomb"];

    private int _sitesLabLastInteractTick = -1000;
    private int _sitesLabLastGateFoldTick = -1000;
    private Vector2 _sitesLabOpenField;

    private IEnumerable<int> TestSites()
    {
        _sitesLabLastInteractTick = -1000;
        _sitesLabLastGateFoldTick = -1000;
        _sitesLabOpenField = Vector2.Zero;
        SitesLabInput.Reset();

        int start = Math.Clamp(Offset, 0, Conquest.Sites);
        int end = Limit > 0 ? Math.Min(Conquest.Sites, start + Limit) : Conquest.Sites;
        int planned = Math.Max(0, end - start);

        var siteCoords = new int[Conquest.Sites * 2];
        var missingSites = new List<int>();
        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 pos = Conquest.Site(s);
            siteCoords[s * 2] = (int)pos.X;
            siteCoords[s * 2 + 1] = (int)pos.Y;
            if (pos == Vector2.Zero)
                missingSites.Add(s);
        }

        Log("sites_start", new
        {
            mode = Mode ?? "",
            offset = Offset,
            limit = Limit,
            start,
            end,
            planned,
            tick = Tick,
            clean = Conquest.Clean(P),
            busy = Conquest.Busy,
            siteCoords,
            aids = "Parent probe invulnerability & HP/mana restore; Move, Strike, ClearFoes, OpenField; temporary hotbar/accessory slot swap & SetControls LMB/RMB for reward item verification. Zero progression cheats or private reflection."
        });

        ReliquarySystem sys = ReliquarySystem.Instance;
        bool moduleOk = sys != null && sys.Channel == SitesLab_Channel && ReferenceEquals(Conquest.Module(SitesLab_Channel), sys);
        Checkpoint("sites_env_module", moduleOk,
            moduleOk ? $"Channel {SitesLab_Channel} bound to ReliquarySystem." : "ReliquarySystem missing or channel mismatch.");
        if (!moduleOk)
            yield break;

        bool sitesPresent = missingSites.Count == 0;
        Checkpoint("sites_env_sites", sitesPresent,
            sitesPresent ? "All 5 physical sites present." : $"Missing sites: [{string.Join(",", missingSites)}]. Aborting.");
        if (!sitesPresent)
            yield break;

        bool cleanOk = Conquest.Clean(P);
        Checkpoint("sites_env_clean", cleanOk,
            cleanOk ? "Conquest.Clean(P) == true." : "Conquest.Clean(P) is false. Aborting.");
        if (!cleanOk)
            yield break;

        if (sys.Active)
        {
            Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
            foreach (int w in SitesLab_WaitTicks(6))
                yield return w;
        }
        for (int i = 0; i < 60 && Conquest.Busy; i++)
            yield return 1;

        bool idleOk = !sys.Active && !Conquest.Busy;
        Checkpoint("sites_env_idle", idleOk,
            idleOk ? "World idle before start." : $"World busy (sys.Active={sys.Active}, Busy={Conquest.Busy}). Aborting.");
        if (!idleOk)
            yield break;

        if (planned == 0)
        {
            Checkpoint("sites_slice_empty", true, $"Empty slice requested (Offset={Offset}, Limit={Limit}, start={start}, end={end}).");
            yield break;
        }

        var passedSites = new List<int>();
        var failedSites = new List<int>();
        var stillsTaken = new List<string>();
        bool extraChecksOk = true;

        try
        {
            // One-time TooFar gate check before starting the first site in the slice.
            Vector2 farStartSpot = SitesLab_PickFarPoint(Conquest.Site(start), minDist: 2300f);
            if (farStartSpot != Vector2.Zero)
            {
                Move(farStartSpot);
                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;

                Conquest.Send(SitesLab_Channel, SitesLab_ActionStart, start);
                foreach (int w in SitesLab_WaitTicks(4))
                    yield return w;

                bool tooFarRejected = !sys.Active;
                Checkpoint("sites_gate_toofar", tooFarRejected,
                    $"Site {start} start from {Vector2.Distance(P.Center, Conquest.Site(start)):0}px rejected={!sys.Active}");
                if (!tooFarRejected)
                {
                    extraChecksOk = false;
                    Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
                    foreach (int w in SitesLab_WaitTicks(6))
                        yield return w;
                }
            }

            // Run each requested landmark site in [start..end).
            for (int s = start; s < end; s++)
            {
                bool siteOk = false;
                foreach (int w in SitesLab_RunSite(sys, s, stillsTaken, ok => siteOk = ok))
                    yield return w;

                if (siteOk)
                    passedSites.Add(s);
                else
                    failedSites.Add(s);

                // Ensure fully idle before the next site.
                if (sys.Active)
                {
                    Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
                    foreach (int w in SitesLab_WaitTicks(6))
                        yield return w;
                }
            }

            // Post-slice Replay, Action 3 Mid-Run Withdraw, and 8s Out-of-Bounds Auto-Withdraw verification.
            if (passedSites.Count > 0)
            {
                int replaySite = passedSites.Contains(0) ? 0 : passedSites[passedSites.Count - 1];
                bool replayOk = false;
                foreach (int w in SitesLab_VerifyReplay(sys, replaySite, ok => replayOk = ok))
                    yield return w;
                if (!replayOk)
                    extraChecksOk = false;

                int withdrawSite = passedSites.Contains(4) ? 4 : passedSites[0];
                bool withdrawOk = false;
                foreach (int w in SitesLab_VerifyMidRunWithdraw(sys, withdrawSite, ok => withdrawOk = ok))
                    yield return w;
                if (!withdrawOk)
                    extraChecksOk = false;

                bool boundsOk = false;
                foreach (int w in SitesLab_VerifyBoundsAutoWithdraw(sys, withdrawSite, ok => boundsOk = ok))
                    yield return w;
                if (!boundsOk)
                    extraChecksOk = false;
            }
        }
        finally
        {
            SitesLabInput.Reset();
            if (sys.Active)
                Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
        }

        // Wait a few ticks if finally triggered withdrawal.
        for (int w = 0; w < 8 && (sys.Active || Conquest.Busy); w++)
            yield return 1;

        string summaryStatus = Conquest.Status(SitesLab_Channel, P, -1);
        int clearedTotal = 0;
        for (int s = 0; s < Conquest.Sites; s++)
            if (Conquest.Won(SitesLab_WinBitBase + s))
                clearedTotal++;

        bool allClean = !sys.Active && sys.Phase == ReliquaryPhase.Idle && !Conquest.Busy;
        bool suitePass = failedSites.Count == 0 && passedSites.Count == planned && extraChecksOk && allClean;

        Log("sites_summary", new
        {
            start,
            end,
            planned,
            passed = passedSites,
            failed = failedSites,
            extraChecksOk,
            allClean,
            clearedTotal,
            summaryStatus,
            stills = stillsTaken,
            tick = Tick
        });

        Checkpoint("sites_suite_complete", suitePass,
            $"Slice [{start}..{end}): passed={passedSites.Count}/{planned} failed=[{string.Join(",", failedSites)}] extra={extraChecksOk} clean={allClean} won={clearedTotal}/5 stills={stillsTaken.Count}");
    }

    // =========================================================================
    // Per-Site Driver (Start -> Puzzle -> Cache/Reward -> Cleanup -> Relic Use)
    // =========================================================================
    private IEnumerable<int> SitesLab_RunSite(ReliquarySystem sys, int site, List<string> stillsTaken, Action<bool> setOk)
    {
        string slug = SitesLab_Slugs[site];
        string prefix = $"site_{site}_{slug}";
        int winBit = SitesLab_WinBitBase + site;
        int rewardType = SitesLab_RewardItemType(site);
        Vector2 sitePos = Conquest.Site(site);

        ClearFoes();
        bool wonBefore = Conquest.Won(winBit);
        int rewardCountBefore = SitesLab_CountOwnedOrDroppedItem(rewardType, 450f);
        string statusBefore = Conquest.Status(SitesLab_Channel, P, site);

        // For Site 1 (Cathedral), start at a Cathedral post away from the Eternal Brazier (if available)
        // so we can honestly test cold-censer rejection without flame before drawing flame.
        Vector2 startFeet = sitePos;
        if (site == (int)ReliquarySite.Cathedral)
        {
            Vector2 awayPost = SitesLab_PickSitePostAwayFromOrigin(site, sitePos, 150f, 1750f);
            if (awayPost != Vector2.Zero)
                startFeet = awayPost;
        }

        Move(startFeet);
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        // Real Channel 9 Action 0 start!
        Conquest.Send(SitesLab_Channel, SitesLab_ActionStart, site);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;

        bool started = sys.Active
            && sys.SiteId == site
            && sys.Phase == ReliquaryPhase.Active
            && sys.IsBattle
            && Conquest.Busy
            && Conquest.NewBattle
            && sys.NodeCount > 0;

        int clueIdx = SitesLab_FindNode(sys, ReliquaryNodeKind.Clue);
        int cacheIdx = SitesLab_FindNode(sys, ReliquaryNodeKind.Cache);
        bool layoutValid = started && clueIdx >= 0 && cacheIdx >= 0;

        Checkpoint($"{prefix}_start", layoutValid,
            $"site={site} Active={sys.Active} SiteId={sys.SiteId} Phase={sys.Phase} Nodes={sys.NodeCount} Serial={sys.Serial} IsReplay={sys.IsReplay} StatusBefore='{statusBefore}'");
        if (!layoutValid)
        {
            Log("site_result", new { site, slug, ok = false, stage = "start_failed" });
            setOk(false);
            yield break;
        }

        string activeStatusSample = Conquest.Status(SitesLab_Channel, P, site);
        Vector2 savedOrigin = sys.SiteOrigin;
        var savedNodePositions = SitesLab_SnapshotNodePositions(sys);

        // Run site-specific puzzle mechanics.
        bool puzzleOk = false;
        switch (site)
        {
            case (int)ReliquarySite.City:
                foreach (int w in SitesLab_SolveCity(sys, clueIdx, stillsTaken, ok => puzzleOk = ok))
                    yield return w;
                break;

            case (int)ReliquarySite.Cathedral:
                foreach (int w in SitesLab_SolveCathedral(sys, clueIdx, stillsTaken, ok => puzzleOk = ok))
                    yield return w;
                break;

            case (int)ReliquarySite.Works:
                foreach (int w in SitesLab_SolveWorks(sys, clueIdx, stillsTaken, ok => puzzleOk = ok))
                    yield return w;
                break;

            case (int)ReliquarySite.Hive:
                foreach (int w in SitesLab_SolveHive(sys, clueIdx, stillsTaken, ok => puzzleOk = ok))
                    yield return w;
                break;

            case (int)ReliquarySite.Tomb:
                foreach (int w in SitesLab_SolveTomb(sys, clueIdx, stillsTaken, ok => puzzleOk = ok))
                    yield return w;
                break;
        }

        bool cacheUnlocked = sys.Active && sys.Phase == ReliquaryPhase.CacheReady
            && cacheIdx >= 0 && cacheIdx < sys.NodeCount && sys.Nodes[cacheIdx].State == 1;
        string cacheReadyStatus = Conquest.Status(SitesLab_Channel, P, site);

        if (!cacheUnlocked)
        {
            Checkpoint($"{prefix}_reward", false,
                $"Cache did not unlock (Active={sys.Active}, Phase={sys.Phase}, Obj={sys.ObjectiveCount}/{sys.ObjectiveGoal}).");
            if (sys.Active)
            {
                Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
                foreach (int w in SitesLab_WaitTicks(6))
                    yield return w;
            }
            Log("site_result", new { site, slug, ok = false, stage = "puzzle_incomplete", puzzleOk, phase = sys.Phase.ToString() });
            setOk(false);
            yield break;
        }

        // Move to unlocked Cache, capture visible still, and open it via Channel 9 Action 1!
        Vector2 cachePos = sys.Nodes[cacheIdx].Position;
        Move(cachePos);
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        string cacheStill = $"sites_{site}_{slug}_cache";
        Still(cacheStill);
        stillsTaken.Add(cacheStill);
        foreach (int w in SitesLab_WaitTicks(2))
            yield return w;

        foreach (int w in SitesLab_InteractNode(cacheIdx, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;

        // Collect QuickSpawnItem reward drop.
        foreach (int w in SitesLab_CollectDroppedItem(rewardType, cachePos, waitTicks: 32))
            yield return w;

        bool wonAfter = Conquest.Won(winBit);
        bool phaseCleared = sys.Phase == ReliquaryPhase.Cleared || !sys.Active;
        int rewardInInv = SitesLab_CountItemInInventoryOrArmor(rewardType);
        int rewardTotal = SitesLab_CountOwnedOrDroppedItem(rewardType, 450f);
        bool rewardAcquired = wonBefore
            ? rewardTotal >= 1
            : (rewardTotal >= rewardCountBefore + 1 && rewardInInv >= 1);
        bool rewardOk = phaseCleared && wonAfter && rewardAcquired;

        Checkpoint($"{prefix}_reward", rewardOk,
            $"WonBit{winBit}={wonAfter} Phase={sys.Phase} RewardItem={Lang.GetItemNameValue(rewardType)} Owned={rewardInInv} (before={rewardCountBefore}, total={rewardTotal}) CacheStatus='{cacheReadyStatus}'");

        // Wait for natural celebration-to-idle teardown (420 ticks), verifying zero leftover entities.
        bool naturalIdle = false;
        for (int t = 0; t < SitesLab_NaturalCleanupBudget; t++)
        {
            if (!sys.Active && sys.Phase == ReliquaryPhase.Idle && !Conquest.Busy)
            {
                naturalIdle = true;
                break;
            }
            yield return 1;
        }

        if (!naturalIdle && sys.Active)
        {
            Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
            foreach (int w in SitesLab_WaitTicks(6))
                yield return w;
        }

        int remNpcs = SitesLab_CountGuardianNpcsNear(savedOrigin, savedNodePositions, 2800f);
        int remProjs = SitesLab_CountHostileProjectilesNear(savedOrigin, 2800f);
        int remFluxes = SitesLab_CountActiveFluxes(sys);
        int remHazards = SitesLab_CountActiveHazards(sys);
        string statusAfter = Conquest.Status(SitesLab_Channel, P, site);

        bool cleanupOk = !sys.Active && sys.Phase == ReliquaryPhase.Idle && !sys.IsBattle && !Conquest.Busy
            && remNpcs == 0 && remProjs == 0 && remFluxes == 0 && remHazards == 0;
        Checkpoint($"{prefix}_cleanup", cleanupOk,
            $"NaturalIdle={naturalIdle} Idle={!sys.Active} Busy={Conquest.Busy} Rem(Npc/Proj/Flux/Haz)=({remNpcs},{remProjs},{remFluxes},{remHazards}) StatusAfter='{statusAfter}'");

        // Verify the unique functional reward actually works via real equip / player controls!
        bool relicOk = false;
        if (rewardInInv >= 1)
        {
            foreach (int w in SitesLab_VerifyUniqueReward(site, rewardType, ok => relicOk = ok))
                yield return w;
        }
        else
        {
            Checkpoint($"{prefix}_relic_use", false, $"Reward item {Lang.GetItemNameValue(rewardType)} not in inventory to exercise.");
        }

        bool sitePassed = layoutValid && puzzleOk && rewardOk && cleanupOk && relicOk;
        Log("site_result", new
        {
            site,
            slug,
            ok = sitePassed,
            wonBefore,
            wonAfter,
            puzzleOk,
            rewardOk,
            cleanupOk,
            naturalIdle,
            relicOk,
            remNpcs,
            remProjs,
            activeStatusSample,
            statusAfter
        });
        setOk(sitePassed);
    }

    // =========================================================================
    // Site 0: Shattered City — Watch-Bells (I -> II -> III) & Golden Watch-Route
    // =========================================================================
    private IEnumerable<int> SitesLab_SolveCity(ReliquarySystem sys, int clueIdx, List<string> stillsTaken, Action<bool> setOk)
    {
        int bell0 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CityBell, 0);
        int bell1 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CityBell, 1);
        int bell2 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CityBell, 2);
        if (bell0 < 0 || bell1 < 0 || bell2 < 0)
        {
            Checkpoint("site_0_city_puzzle", false, $"Missing Watch-Bells ({bell0},{bell1},{bell2}).");
            setOk(false);
            yield break;
        }

        // Inspect Clue using auto-interact (value = 0) and send Action 2 clue bearing pulse.
        Move(sys.Nodes[clueIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(clueIdx, useAutoZero: true))
            yield return w;
        Conquest.Send(SitesLab_Channel, SitesLab_ActionPulse, 0);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;

        // Negative sequencing check: ringing Bell II out of order must be rejected.
        Move(sys.Nodes[bell1].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(bell1, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        bool wrongOrderRejected = sys.ObjectiveCount == 0 && sys.Nodes[bell1].State == 0;

        // Toll Bell I.
        Move(sys.Nodes[bell0].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(bell0, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool bell0Ok = sys.ObjectiveCount == 1 && sys.AuxTimer == 1 && sys.AuxValue > 0 && sys.Nodes[bell0].State == 1;
        bool sawStrideBuff = P.HasBuff(ModContent.BuffType<ReliquaryStrideBuff>());

        // Move to Bell II along the golden chevron route and capture visible route/belfry still.
        Move(sys.Nodes[bell1].Position);
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;
        sawStrideBuff |= P.HasBuff(ModContent.BuffType<ReliquaryStrideBuff>());

        string routeStill = "sites_0_city_route";
        Still(routeStill);
        stillsTaken.Add(routeStill);
        foreach (int w in SitesLab_WaitTicks(2))
            yield return w;

        // Toll Bell II.
        foreach (int w in SitesLab_InteractNode(bell1, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;
        bool bell1Ok = sys.ObjectiveCount == 2 && sys.AuxTimer == 2 && sys.AuxValue > 0 && sys.Nodes[bell1].State == 1;

        // Toll Bell III -> unlocks Cache!
        Move(sys.Nodes[bell2].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(bell2, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool bell2Ok = sys.ObjectiveCount == 3 && sys.Phase == ReliquaryPhase.CacheReady;
        bool ok = wrongOrderRejected && bell0Ok && bell1Ok && bell2Ok && sawStrideBuff;
        Checkpoint("site_0_city_puzzle", ok,
            $"WrongOrderRejected={wrongOrderRejected} Bells=({bell0Ok},{bell1Ok},{bell2Ok}) StrideBuff={sawStrideBuff} Phase={sys.Phase}");
        setOk(ok);
    }

    // =========================================================================
    // Site 1: High Cathedral — Eternal Brazier, Sacred Flame, 3 Sanctum Censers
    // =========================================================================
    private IEnumerable<int> SitesLab_SolveCathedral(ReliquarySystem sys, int clueIdx, List<string> stillsTaken, Action<bool> setOk)
    {
        int brazierIdx = SitesLab_FindNode(sys, ReliquaryNodeKind.CathedralBrazier);
        int c0 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CathedralCenser, 0);
        int c1 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CathedralCenser, 1);
        int c2 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CathedralCenser, 2);
        if (brazierIdx < 0 || c0 < 0 || c1 < 0 || c2 < 0)
        {
            Checkpoint("site_1_cathedral_puzzle", false, $"Missing Cathedral nodes (brazier={brazierIdx}, censers={c0},{c1},{c2}).");
            setOk(false);
            yield break;
        }

        int flameBuff = ModContent.BuffType<ReliquaryFlameBuff>();

        // Negative check: interacting with cold Censer 0 before drawing flame must NOT ignite it.
        bool noFlameCheckDone = false;
        bool noFlameRejected = true;
        if (!P.HasBuff(flameBuff))
        {
            noFlameCheckDone = true;
            Move(sys.Nodes[c0].Position);
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            foreach (int w in SitesLab_InteractNode(c0, useAutoZero: false))
                yield return w;
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            noFlameRejected = sys.Nodes[c0].State == 0 && sys.ObjectiveCount == 0;
        }

        // Inspect Clue lectern.
        Move(sys.Nodes[clueIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(clueIdx, useAutoZero: false))
            yield return w;

        // Draw Sacred Fire at Eternal Brazier.
        Move(sys.Nodes[brazierIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(brazierIdx, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool drewFlame = P.HasBuff(flameBuff) && sys.AuxTimer >= 1;

        // Light Censer 0 via direct Action 1 interact.
        Move(sys.Nodes[c0].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(c0, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;
        bool c0Lit = sys.Nodes[c0].State == 1 && sys.ObjectiveCount >= 1;

        // Capture visible still showing lit Censer / carried Sacred Flame aura.
        string flameStill = "sites_1_cathedral_flame";
        Still(flameStill);
        stillsTaken.Add(flameStill);
        foreach (int w in SitesLab_WaitTicks(2))
            yield return w;

        // Light Censer 1 via proximity dwell (~1s standing next to it with Sacred Flame!).
        if (!P.HasBuff(flameBuff))
        {
            Move(sys.Nodes[c0].Position);
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            foreach (int w in SitesLab_InteractNode(c0, useAutoZero: false))
                yield return w;
        }

        Move(sys.Nodes[c1].Position);
        bool proximityLit = false;
        for (int t = 0; t < 110 && sys.Active && sys.Phase == ReliquaryPhase.Active; t++)
        {
            if (sys.Nodes[c1].State == 1)
            {
                proximityLit = true;
                break;
            }
            if (Vector2.Distance(P.Bottom, sys.Nodes[c1].Position) > 36f)
                Move(sys.Nodes[c1].Position);
            yield return 1;
        }

        // Fallback direct interact on Censer 1 if Warp Cinder Pool drained flame mid-dwell.
        if (sys.Nodes[c1].State == 0)
        {
            Move(sys.Nodes[brazierIdx].Position);
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            foreach (int w in SitesLab_InteractNode(brazierIdx, useAutoZero: false))
                yield return w;
            Move(sys.Nodes[c1].Position);
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            foreach (int w in SitesLab_InteractNode(c1, useAutoZero: false))
                yield return w;
            foreach (int w in SitesLab_WaitTicks(4))
                yield return w;
        }
        bool c1Lit = sys.Nodes[c1].State == 1 && sys.ObjectiveCount >= 2;

        // Refill flame if needed and light Censer 2 -> unlocks Cache!
        if (!P.HasBuff(flameBuff))
        {
            Move(sys.Nodes[c1].Position);
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            foreach (int w in SitesLab_InteractNode(c1, useAutoZero: false))
                yield return w;
        }

        Move(sys.Nodes[c2].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(c2, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool c2Lit = sys.Nodes[c2].State == 1 && sys.ObjectiveCount >= 3 && sys.Phase == ReliquaryPhase.CacheReady;
        bool ok = noFlameRejected && drewFlame && c0Lit && c1Lit && c2Lit;
        Checkpoint("site_1_cathedral_puzzle", ok,
            $"NoFlameCheck=({noFlameCheckDone}:{noFlameRejected}) DrewFlame={drewFlame} Censers=({c0Lit},{c1Lit}[prox={proximityLit}],{c2Lit}) Faith={sys.AuxValue}% Phase={sys.Phase}");
        setOk(ok);
    }

    // =========================================================================
    // Site 2: Great Works — 3 Substation Breakers, Stabilizer, Surge Fault & Arcs
    // =========================================================================
    private IEnumerable<int> SitesLab_SolveWorks(ReliquarySystem sys, int clueIdx, List<string> stillsTaken, Action<bool> setOk)
    {
        int dynamoIdx = SitesLab_FindNode(sys, ReliquaryNodeKind.WorksDynamo);
        int b0 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.WorksBreaker, 0);
        int b1 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.WorksBreaker, 1);
        int b2 = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.WorksBreaker, 2);
        int stabIdx = SitesLab_FindNode(sys, ReliquaryNodeKind.WorksStabilizer);
        if (dynamoIdx < 0 || b0 < 0 || b1 < 0 || b2 < 0 || stabIdx < 0)
        {
            Checkpoint("site_2_works_puzzle", false, $"Missing Works nodes (dyn={dynamoIdx}, b={b0},{b1},{b2}, stab={stabIdx}).");
            setOk(false);
            yield break;
        }

        // Inspect Clue & Dynamo.
        Move(sys.Nodes[clueIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(clueIdx, useAutoZero: false))
            yield return w;

        Move(sys.Nodes[dynamoIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(dynamoIdx, useAutoZero: false))
            yield return w;

        // Negative check: Stabilizer must reject engagement below 12 MW.
        Move(sys.Nodes[stabIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(stabIdx, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        bool underPowerRejected = sys.Nodes[stabIdx].State == 0 && sys.AuxValue == 0;

        // Energize all 3 Substation Breakers to reach 12/12 MW.
        int[] breakers = [b0, b1, b2];
        for (int i = 0; i < breakers.Length; i++)
        {
            int bi = breakers[i];
            if (sys.Nodes[bi].State == 0)
            {
                Move(sys.Nodes[bi].Position);
                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;
                foreach (int w in SitesLab_InteractNode(bi, useAutoZero: false))
                    yield return w;
                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;
            }
        }
        bool gridFull = sys.ObjectiveCount == 12 && sys.Nodes[stabIdx].State == 1;

        // Engage Grid Stabilizer.
        Move(sys.Nodes[stabIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(stabIdx, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;
        bool stabilizerEngaged = sys.Nodes[stabIdx].State == 2 && sys.AuxValue >= 5;

        // Hold sync, vent any flashing Surge Faults, observe conduit arcs, and wait for 100%.
        bool sawFault = false;
        bool ventedFault = false;
        bool sawConduitArc = false;
        bool activeStillTaken = false;

        for (int t = 0; t < 1200 && sys.Active && sys.Phase == ReliquaryPhase.Active; t++)
        {
            if (!sawConduitArc && SitesLab_HasHazardKind(sys, 2))
                sawConduitArc = true;

            int faultNode = sys.AuxTimer;
            if (faultNode >= 0 && faultNode < sys.NodeCount && sys.Nodes[faultNode].State == 2)
            {
                sawFault = true;
                int syncBefore = sys.AuxValue;
                Move(sys.Nodes[faultNode].Position);
                foreach (int w in SitesLab_WaitTicks(4))
                    yield return w;

                if (!activeStillTaken)
                {
                    activeStillTaken = true;
                    string faultStill = "sites_2_works_fault";
                    Still(faultStill);
                    stillsTaken.Add(faultStill);
                    foreach (int w in SitesLab_WaitTicks(2))
                        yield return w;
                }

                // Re-check fault still active before venting so we never toggle a cleared breaker off.
                if (sys.Active && sys.Phase == ReliquaryPhase.Active && sys.Nodes[faultNode].State == 2)
                {
                    foreach (int w in SitesLab_InteractNode(faultNode, useAutoZero: false))
                        yield return w;
                    foreach (int w in SitesLab_WaitTicks(4))
                        yield return w;

                    if (sys.Nodes[faultNode].State == 1 && sys.AuxTimer < 0 && sys.AuxValue >= Math.Min(98, syncBefore + 20))
                        ventedFault = true;
                }
                continue;
            }

            if (!activeStillTaken && sys.AuxValue >= 55)
            {
                activeStillTaken = true;
                Move(sys.Nodes[dynamoIdx].Position);
                foreach (int w in SitesLab_WaitTicks(4))
                    yield return w;
                string syncStill = "sites_2_works_sync";
                Still(syncStill);
                stillsTaken.Add(syncStill);
                foreach (int w in SitesLab_WaitTicks(2))
                    yield return w;
            }

            // Stay safely at Stabilizer while sync climbs.
            if (Vector2.Distance(P.Bottom, sys.Nodes[stabIdx].Position) > 64f)
                Move(sys.Nodes[stabIdx].Position);

            yield return 1;
        }

        bool synced = sys.Phase == ReliquaryPhase.CacheReady && sys.AuxValue >= 100;
        bool ok = underPowerRejected && gridFull && stabilizerEngaged && sawFault && ventedFault && synced;
        Checkpoint("site_2_works_puzzle", ok,
            $"UnderPowerRejected={underPowerRejected} Grid12MW={gridFull} StabEngaged={stabilizerEngaged} FaultSeen={sawFault} FaultVented={ventedFault} ArcSeen={sawConduitArc} Synced={synced} Phase={sys.Phase}");
        setOk(ok);
    }

    // =========================================================================
    // Site 3: Brood Hive — 4 Egg Clutches (Early Purge + Hatch & Post-Hatch Purge)
    // =========================================================================
    private IEnumerable<int> SitesLab_SolveHive(ReliquarySystem sys, int clueIdx, List<string> stillsTaken, Action<bool> setOk)
    {
        var clutches = new List<int>(4);
        for (int c = 0; c < 4; c++)
        {
            int idx = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.HiveClutch, c);
            if (idx >= 0) clutches.Add(idx);
        }
        if (clutches.Count < 4)
        {
            Checkpoint("site_3_hive_puzzle", false, $"Expected 4 Hive Clutches, found {clutches.Count}.");
            setOk(false);
            yield break;
        }

        // Inspect Clue.
        Move(sys.Nodes[clueIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(clueIdx, useAutoZero: false))
            yield return w;

        // Capture visible still beside maturing Clutch 0 (countdown ring + pulsing egg clutch).
        int c0 = clutches[0];
        Move(sys.Nodes[c0].Position);
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;
        string clutchStill = "sites_3_hive_clutch";
        Still(clutchStill);
        stillsTaken.Add(clutchStill);
        foreach (int w in SitesLab_WaitTicks(2))
            yield return w;

        // Early-purge Clutches 0, 1, and 2 while maturing (State == 1, Timer > 0).
        int earlyPurged = 0;
        for (int k = 0; k < 3; k++)
        {
            int idx = clutches[k];
            // Wait 2 ticks so UpdateHive selects this clutch as maturing if not already.
            for (int w = 0; w < 4 && sys.Nodes[idx].State == 0; w++)
                yield return 1;

            bool wasMaturing = sys.Nodes[idx].State == 1 && sys.Nodes[idx].Timer > 0;
            foreach (int w in SitesLab_PurgeClutch(sys, idx))
                yield return w;

            if (sys.Nodes[idx].State == 3 && wasMaturing)
                earlyPurged++;
        }

        // Let Clutch 3 mature all the way to hatch (State == 2) to verify hatch reinforcements + post-hatch purge!
        int c3 = clutches[3];
        Move(sys.Nodes[c3].Position);
        bool sawHatch = false;
        int broodStruck = 0;
        for (int t = 0; t < 1700 && sys.Active && sys.Phase == ReliquaryPhase.Active; t++)
        {
            if (sys.Nodes[c3].State == 2)
            {
                sawHatch = true;
                break;
            }
            if (sys.Nodes[c3].State == 3)
                break;
            if (Vector2.Distance(P.Bottom, sys.Nodes[c3].Position) > 64f)
                Move(sys.Nodes[c3].Position);
            yield return 1;
        }

        // Engage spawned hatched brood briefly via legal Strike before purging Clutch 3.
        if (sawHatch)
        {
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            NPC brood = SitesLab_FindNearestGuardianNpc(sys.Nodes[c3].Position, 380f);
            if (brood != null)
            {
                Move(new Vector2(brood.Center.X, brood.Center.Y + P.height * 0.5f));
                if (Strike(brood, 4000))
                    broodStruck++;
                yield return 1;
            }
        }

        // Purge Clutch 3 -> unlocks Cache!
        foreach (int w in SitesLab_PurgeClutch(sys, c3))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool allPurged = sys.ObjectiveCount >= 4 && sys.Phase == ReliquaryPhase.CacheReady;
        bool ok = earlyPurged >= 2 && sawHatch && allPurged;
        Checkpoint("site_3_hive_puzzle", ok,
            $"EarlyPurged={earlyPurged}/3 SawHatch={sawHatch} BroodStruck={broodStruck} AllPurged={allPurged} Obj={sys.ObjectiveCount}/{sys.ObjectiveGoal} Phase={sys.Phase}");
        setOk(ok);
    }

    private IEnumerable<int> SitesLab_PurgeClutch(ReliquarySystem sys, int clutchIdx)
    {
        for (int attempt = 0; attempt < 10 && sys.Active && sys.Phase == ReliquaryPhase.Active && sys.Nodes[clutchIdx].State < 3; attempt++)
        {
            Move(sys.Nodes[clutchIdx].Position);
            foreach (int w in SitesLab_WaitTicks(2))
                yield return w;
            foreach (int w in SitesLab_InteractNode(clutchIdx, useAutoZero: false))
                yield return w;
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
        }
    }

    // =========================================================================
    // Site 4: Silent Tomb — Folding-Space Gates, Phase Prism, Reanimation Counter, 3 Pylons
    // =========================================================================
    private IEnumerable<int> SitesLab_SolveTomb(ReliquarySystem sys, int clueIdx, List<string> stillsTaken, Action<bool> setOk)
    {
        int g0A = -1, g0B = -1, g1A = -1, g1B = -1;
        int prismIdx = SitesLab_FindNode(sys, ReliquaryNodeKind.TombPhasePrism);
        var pylons = new List<int>(3);

        for (int i = 0; i < sys.NodeCount; i++)
        {
            ref readonly var n = ref sys.Nodes[i];
            if (n.Kind == ReliquaryNodeKind.TombGate)
            {
                if (n.Param == 0)
                {
                    if (g0A < 0) g0A = i;
                    else g0B = i;
                }
                else if (n.Param == 1)
                {
                    if (g1A < 0) g1A = i;
                    else g1B = i;
                }
            }
            else if (n.Kind == ReliquaryNodeKind.TombPylon)
            {
                pylons.Add(i);
            }
        }

        if (g0A < 0 || g0B < 0 || g1A < 0 || g1B < 0 || prismIdx < 0 || pylons.Count < 3)
        {
            Checkpoint("site_4_tomb_gates", false, $"Missing Tomb nodes (g0={g0A}/{g0B}, g1={g1A}/{g1B}, prism={prismIdx}, pylons={pylons.Count}).");
            setOk(false);
            yield break;
        }

        int phaseBuff = ModContent.BuffType<ReliquaryPhaseBuff>();

        // 1. Inspect Dimensional Stele Clue.
        Move(sys.Nodes[clueIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(clueIdx, useAutoZero: false))
            yield return w;

        // 2. Negative check: Phase-locked Gate Pair 1 must NOT fold before Phase Prism is aligned.
        Move(sys.Nodes[g1A].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        Vector2 beforeLockedPos = P.Bottom;
        foreach (int w in SitesLab_InteractNode(g1A, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        bool lockedGateRejected = sys.Nodes[g1A].State == 0 && Vector2.Distance(P.Bottom, beforeLockedPos) < 90f;

        // 3. Fold through active Gate Pair 0 using Action 2 (Pulse/Fold) and capture visible gate still.
        Move(sys.Nodes[g0A].Position);
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        string gateStill = "sites_4_tomb_gate";
        Still(gateStill);
        stillsTaken.Add(gateStill);
        foreach (int w in SitesLab_WaitTicks(2))
            yield return w;

        Conquest.Send(SitesLab_Channel, SitesLab_ActionPulse, 0);
        _sitesLabLastGateFoldTick = Tick;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool gate0Folded = Vector2.Distance(P.Bottom, sys.Nodes[g0B].Position) <= 130f && P.HasBuff(phaseBuff);

        // 4. Align Phase Prism (beside Gate 0B) to unlock Gate Pair 1!
        Move(sys.Nodes[prismIdx].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(prismIdx, useAutoZero: false))
            yield return w;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool prismAligned = sys.Nodes[prismIdx].State == 1 && sys.Nodes[g1A].State == 1 && sys.Nodes[g1B].State == 1;

        // 5. Wait for GateCooldown (90 ticks) and fold through unlocked Gate Pair 1 via Action 1!
        while (Tick - _sitesLabLastGateFoldTick < SitesLab_GateCooldownTicks)
            yield return 1;

        Move(sys.Nodes[g1A].Position);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;
        foreach (int w in SitesLab_InteractNode(g1A, useAutoZero: false))
            yield return w;
        _sitesLabLastGateFoldTick = Tick;
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool gate1Folded = Vector2.Distance(P.Bottom, sys.Nodes[g1B].Position) <= 130f && P.HasBuff(phaseBuff);

        bool gatesOk = lockedGateRejected && gate0Folded && prismAligned && gate1Folded;
        Checkpoint("site_4_tomb_gates", gatesOk,
            $"LockedRejected={lockedGateRejected} Gate0Fold={gate0Folded} PrismUnlock={prismAligned} Gate1Fold={gate1Folded}");

        // 6. Live Reanimation Counter test: kill a Tomb Guardian via real Strike -> counter Flux -> verify 40% Phase-Backlash!
        bool reanimCounterOk = false;
        int backlashDealt = 0;
        int expectedBacklash = 0;
        bool reanimStillTaken = false;

        for (int attempt = 0; attempt < 3 && !reanimCounterOk && sys.Active && sys.Phase == ReliquaryPhase.Active; attempt++)
        {
            // Ensure interact cooldown is already clear before spawning a 3.5s flux.
            while (Tick - _sitesLabLastInteractTick < SitesLab_InteractSpacingTicks)
                yield return 1;

            int fluxIdx = SitesLab_FindFirstActiveFlux(sys);
            if (fluxIdx < 0)
            {
                // Find (or wait briefly for) a Tomb Guardian to strike down legally.
                NPC guardian = null;
                for (int w = 0; w < 340 && sys.Active && sys.Phase == ReliquaryPhase.Active; w++)
                {
                    fluxIdx = SitesLab_FindFirstActiveFlux(sys);
                    if (fluxIdx >= 0)
                        break;

                    guardian = SitesLab_FindTombGuardian(sys);
                    if (guardian != null)
                        break;

                    Move(sys.SiteOrigin);
                    yield return 1;
                }

                if (fluxIdx < 0 && guardian != null)
                {
                    for (int s = 0; s < 40 && guardian.active && guardian.life > 0 && sys.Active; s++)
                    {
                        Move(new Vector2(guardian.Center.X, guardian.Center.Y + P.height * 0.5f));
                        if (guardian.immune[P.whoAmI] <= 0)
                            Strike(guardian, 4000);
                        yield return 1;
                        fluxIdx = SitesLab_FindFirstActiveFlux(sys);
                        if (fluxIdx >= 0)
                            break;
                    }
                    if (fluxIdx < 0)
                    {
                        foreach (int w in SitesLab_WaitTicks(3))
                            yield return w;
                        fluxIdx = SitesLab_FindFirstActiveFlux(sys);
                    }
                }
            }

            if (fluxIdx < 0)
                continue;

            int srcPylon = sys.Fluxes[fluxIdx].SourcePylonNode;
            int counterBefore = sys.AuxValue;
            int pylonHpBefore = (srcPylon >= 0 && srcPylon < sys.NodeCount) ? sys.Nodes[srcPylon].Hp : 0;
            int pylonMaxHp = (srcPylon >= 0 && srcPylon < sys.NodeCount) ? sys.Nodes[srcPylon].MaxHp : 0;
            expectedBacklash = Math.Min(pylonHpBefore, Math.Max(70, pylonMaxHp * 40 / 100));

            Move(sys.Fluxes[fluxIdx].Position);
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;

            if (!reanimStillTaken && sys.Fluxes[fluxIdx].Active)
            {
                reanimStillTaken = true;
                string reanimStill = "sites_4_tomb_reanim";
                Still(reanimStill);
                stillsTaken.Add(reanimStill);
                foreach (int w in SitesLab_WaitTicks(2))
                    yield return w;
            }

            if (sys.Fluxes[fluxIdx].Active)
            {
                // Auto-interact (value = 0) prioritizes active Tomb Reanimation Fluxes!
                foreach (int w in SitesLab_InteractNode(0, useAutoZero: true))
                    yield return w;
                foreach (int w in SitesLab_WaitTicks(4))
                    yield return w;

                int pylonHpAfter = (srcPylon >= 0 && srcPylon < sys.NodeCount) ? sys.Nodes[srcPylon].Hp : 0;
                backlashDealt = pylonHpBefore - pylonHpAfter;
                bool fluxGone = !sys.Fluxes[fluxIdx].Active;
                bool counterInc = sys.AuxValue >= counterBefore + 1;
                bool backlashOk = srcPylon >= 0 && backlashDealt >= expectedBacklash;
                reanimCounterOk = fluxGone && counterInc && backlashOk;
            }
        }

        Checkpoint("site_4_tomb_reanim_counter", reanimCounterOk,
            $"CounteredTotal={sys.AuxValue} BacklashDealt={backlashDealt} (expected>={expectedBacklash})");

        // 7. Shatter all 3 Reanimation Pylons (countering any live fluxes along the way!).
        for (int p = 0; p < pylons.Count && sys.Active && sys.Phase == ReliquaryPhase.Active; p++)
        {
            int pyIdx = pylons[p];
            for (int t = 0; t < 1200 && sys.Active && sys.Phase == ReliquaryPhase.Active && sys.Nodes[pyIdx].State == 0; t++)
            {
                int liveFlux = SitesLab_FindFirstActiveFlux(sys);
                if (liveFlux >= 0 && Tick - _sitesLabLastInteractTick >= SitesLab_InteractSpacingTicks)
                {
                    Move(sys.Fluxes[liveFlux].Position);
                    foreach (int w in SitesLab_WaitTicks(2))
                        yield return w;
                    if (sys.Fluxes[liveFlux].Active)
                    {
                        foreach (int w in SitesLab_InteractNode(0, useAutoZero: true))
                            yield return w;
                    }
                    continue;
                }

                if (Vector2.Distance(P.Bottom, sys.Nodes[pyIdx].Position) > 48f)
                    Move(sys.Nodes[pyIdx].Position);

                if (sys.Nodes[pyIdx].Timer <= 0 && Tick - _sitesLabLastInteractTick >= SitesLab_InteractSpacingTicks)
                {
                    foreach (int w in SitesLab_InteractNode(pyIdx, useAutoZero: false))
                        yield return w;
                }

                yield return 1;
            }
        }

        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        bool pylonsShattered = sys.ObjectiveCount >= 3 && sys.Phase == ReliquaryPhase.CacheReady;
        bool ok = gatesOk && reanimCounterOk && pylonsShattered;
        Checkpoint("site_4_tomb_puzzle", ok,
            $"Gates={gatesOk} ReanimCounter={reanimCounterOk} Pylons={sys.ObjectiveCount}/{sys.ObjectiveGoal} Countered={sys.AuxValue} Phase={sys.Phase}");
        setOk(ok);
    }

    // =========================================================================
    // Functional Verification of Each Unique Exploration Reward
    // =========================================================================
    private IEnumerable<int> SitesLab_VerifyUniqueReward(int site, int rewardType, Action<bool> setOk)
    {
        string prefix = $"site_{site}_{SitesLab_Slugs[site]}";
        int slot = SitesLab_FindInventorySlot(rewardType);
        if (slot < 0)
        {
            Checkpoint($"{prefix}_relic_use", false, $"Could not find {Lang.GetItemNameValue(rewardType)} in inventory.");
            setOk(false);
            yield break;
        }

        switch (site)
        {
            case (int)ReliquarySite.City:
            {
                // Exercise ReliquaryWatchBell via real LMB player control!
                int strideBuff = ModContent.BuffType<ReliquaryStrideBuff>();
                int watchBuff = ModContent.BuffType<ReliquaryWatchBuff>();
                int pulseProj = ModContent.ProjectileType<ReliquaryPulseProj>();

                int savedSelected = P.selectedItem;
                int hotbarSlot = slot < 10 ? slot : 9;
                bool swapped = slot != hotbarSlot;
                if (swapped)
                    (P.inventory[hotbarSlot], P.inventory[slot]) = (P.inventory[slot], P.inventory[hotbarSlot]);

                bool sawPulse = false;
                try
                {
                    P.selectedItem = hotbarSlot;
                    foreach (int w in SitesLab_WaitTicks(3))
                        yield return w;

                    SitesLabInput.SetLeftClick(P.Center + new Vector2(100f, 0f));
                    for (int t = 0; t < 16; t++)
                    {
                        if (SitesLab_HasFriendlyProjectile(pulseProj))
                            sawPulse = true;
                        if (P.HasBuff(watchBuff) && P.HasBuff(strideBuff) && sawPulse)
                            break;
                        yield return 1;
                    }
                    SitesLabInput.Reset();
                    for (int t = 0; t < 6; t++)
                    {
                        if (SitesLab_HasFriendlyProjectile(pulseProj))
                            sawPulse = true;
                        yield return 1;
                    }
                }
                finally
                {
                    SitesLabInput.Reset();
                    P.selectedItem = savedSelected;
                    if (swapped)
                        (P.inventory[hotbarSlot], P.inventory[slot]) = (P.inventory[slot], P.inventory[hotbarSlot]);
                }

                bool ok = P.HasBuff(strideBuff) && P.HasBuff(watchBuff) && sawPulse;
                Checkpoint($"{prefix}_relic_use", ok,
                    $"WatchBell Stride={P.HasBuff(strideBuff)} Watch={P.HasBuff(watchBuff)} PulseProj={sawPulse}");
                setOk(ok);
                yield break;
            }

            case (int)ReliquarySite.Cathedral:
            {
                // Equip ReliquarySacredCenser in accessory slot 3 and verify +6% DR & +3 lifeRegen.
                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;
                float endBefore = P.endurance;
                int regenBefore = P.lifeRegen;

                float endEq = 0f;
                int regenEq = 0;
                Item savedAcc = P.armor[3];
                try
                {
                    P.armor[3] = P.inventory[slot];
                    P.inventory[slot] = new Item();
                    foreach (int w in SitesLab_WaitTicks(4))
                        yield return w;
                    endEq = P.endurance;
                    regenEq = P.lifeRegen;
                }
                finally
                {
                    P.inventory[slot] = P.armor[3];
                    P.armor[3] = savedAcc;
                }

                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;
                int regenAfter = P.lifeRegen;

                bool drOk = endEq >= endBefore + 0.05f;
                bool regenOk = regenEq >= regenBefore + 2 || regenEq >= regenAfter + 2;
                bool ok = drOk && regenOk;
                Checkpoint($"{prefix}_relic_use", ok,
                    $"SacredCenser Endurance={endBefore:F2}->{endEq:F2} LifeRegen={regenBefore}->{regenEq}->{regenAfter}");
                setOk(ok);
                yield break;
            }

            case (int)ReliquarySite.Works:
            {
                // Equip ReliquaryDynamoCoil in accessory slot 3 and verify +10% moveSpeed & -12% pickSpeed.
                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;
                float moveBefore = P.moveSpeed;
                float pickBefore = P.pickSpeed;

                float moveEq = 0f;
                float pickEq = 0f;
                Item savedAcc = P.armor[3];
                try
                {
                    P.armor[3] = P.inventory[slot];
                    P.inventory[slot] = new Item();
                    foreach (int w in SitesLab_WaitTicks(4))
                        yield return w;
                    moveEq = P.moveSpeed;
                    pickEq = P.pickSpeed;
                }
                finally
                {
                    P.inventory[slot] = P.armor[3];
                    P.armor[3] = savedAcc;
                }

                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;
                float moveAfter = P.moveSpeed;

                bool moveOk = moveEq >= moveBefore + 0.09f || moveEq >= moveAfter + 0.09f;
                bool pickOk = pickEq <= pickBefore - 0.11f;
                bool ok = moveOk && pickOk;
                Checkpoint($"{prefix}_relic_use", ok,
                    $"DynamoCoil MoveSpeed={moveBefore:F2}->{moveEq:F2}->{moveAfter:F2} PickSpeed={pickBefore:F2}->{pickEq:F2}");
                setOk(ok);
                yield break;
            }

            case (int)ReliquarySite.Hive:
            {
                // Equip ReliquaryBioGland in accessory slot 3 and verify Poison/Venom immunity & +1 maxMinions.
                foreach (int w in SitesLab_WaitTicks(3))
                    yield return w;
                int minionsBefore = P.maxMinions;

                bool immunePoison = false;
                bool immuneVenom = false;
                int minionsEq = 0;
                Item savedAcc = P.armor[3];
                try
                {
                    P.armor[3] = P.inventory[slot];
                    P.inventory[slot] = new Item();
                    foreach (int w in SitesLab_WaitTicks(4))
                        yield return w;
                    immunePoison = P.buffImmune[BuffID.Poisoned];
                    immuneVenom = P.buffImmune[BuffID.Venom];
                    minionsEq = P.maxMinions;
                }
                finally
                {
                    P.inventory[slot] = P.armor[3];
                    P.armor[3] = savedAcc;
                }

                bool ok = immunePoison && immuneVenom && minionsEq >= minionsBefore + 1;
                Checkpoint($"{prefix}_relic_use", ok,
                    $"BioGland PoisonImmune={immunePoison} VenomImmune={immuneVenom} MaxMinions={minionsBefore}->{minionsEq}");
                setOk(ok);
                yield break;
            }

            case (int)ReliquarySite.Tomb:
            {
                // Exercise ReliquaryPhaseKey in OpenField(): RMB Anchor deploy + RMB Recall AND LMB safe spatial blink!
                Vector2 field = SitesLab_GetOpenField();
                int phaseBuff = ModContent.BuffType<ReliquaryPhaseBuff>();
                int foldCdBuff = ModContent.BuffType<ReliquaryFoldCooldownBuff>();
                int pulseProj = ModContent.ProjectileType<ReliquaryPulseProj>();

                int savedSelected = P.selectedItem;
                int hotbarSlot = slot < 10 ? slot : 9;
                bool swapped = slot != hotbarSlot;
                if (swapped)
                    (P.inventory[hotbarSlot], P.inventory[slot]) = (P.inventory[slot], P.inventory[hotbarSlot]);

                bool anchorDeployed = false;
                bool recallOk = false;
                bool blinkOk = false;
                bool sawPulse = false;

                try
                {
                    P.selectedItem = hotbarSlot;
                    Move(field);
                    foreach (int w in SitesLab_WaitTicks(6))
                        yield return w;

                    // Wait out any existing fold cooldown first.
                    for (int w = 0; w < 440 && P.HasBuff(foldCdBuff); w++)
                        yield return 1;

                    // Step A: RMB deploy Folding Anchor.
                    Vector2 anchorFeet = P.Bottom;
                    SitesLabInput.SetRightClick(P.Center + new Vector2(120f, -16f));
                    for (int t = 0; t < 12; t++)
                    {
                        if (P.itemAnimation > 0)
                        {
                            anchorDeployed = true;
                            break;
                        }
                        yield return 1;
                    }
                    SitesLabInput.Reset();
                    for (int t = 0; t < 30 && (P.itemAnimation > 0 || P.itemTime > 0); t++)
                        yield return 1;

                    // Step B: Move 220px away, then RMB recall back to anchor!
                    Move(field + new Vector2(220f, 0f));
                    foreach (int w in SitesLab_WaitTicks(5))
                        yield return w;

                    SitesLabInput.SetRightClick(P.Center + new Vector2(-120f, -16f));
                    for (int t = 0; t < 16; t++)
                    {
                        if (SitesLab_HasFriendlyProjectile(pulseProj))
                            sawPulse = true;
                        if (Vector2.Distance(P.Bottom, anchorFeet) <= 56f && P.HasBuff(foldCdBuff))
                            break;
                        yield return 1;
                    }
                    SitesLabInput.Reset();
                    foreach (int w in SitesLab_WaitTicks(4))
                        yield return w;
                    if (SitesLab_HasFriendlyProjectile(pulseProj))
                        sawPulse = true;

                    recallOk = Vector2.Distance(P.Bottom, anchorFeet) <= 64f && P.HasBuff(phaseBuff) && P.HasBuff(foldCdBuff);

                    // Wait out 5s recall cooldown before testing LMB blink.
                    for (int w = 0; w < 360 && P.HasBuff(foldCdBuff); w++)
                        yield return 1;
                    for (int w = 0; w < 30 && (P.itemAnimation > 0 || P.itemTime > 0); w++)
                        yield return 1;

                    // Step C: LMB safe non-solid spatial blink toward cursor in OpenField().
                    Move(field);
                    foreach (int w in SitesLab_WaitTicks(6))
                        yield return w;

                    Vector2 blinkStart = P.Bottom;
                    SitesLabInput.SetLeftClick(P.Center + new Vector2(210f, -20f));
                    for (int t = 0; t < 16; t++)
                    {
                        if (SitesLab_HasFriendlyProjectile(pulseProj))
                            sawPulse = true;
                        if (Vector2.Distance(P.Bottom, blinkStart) >= 80f && P.HasBuff(foldCdBuff))
                            break;
                        yield return 1;
                    }
                    SitesLabInput.Reset();
                    foreach (int w in SitesLab_WaitTicks(4))
                        yield return w;
                    if (SitesLab_HasFriendlyProjectile(pulseProj))
                        sawPulse = true;

                    blinkOk = Vector2.Distance(P.Bottom, blinkStart) >= 80f && P.HasBuff(phaseBuff) && P.HasBuff(foldCdBuff);
                }
                finally
                {
                    SitesLabInput.Reset();
                    P.selectedItem = savedSelected;
                    if (swapped)
                        (P.inventory[hotbarSlot], P.inventory[slot]) = (P.inventory[slot], P.inventory[hotbarSlot]);
                }

                bool ok = anchorDeployed && recallOk && blinkOk && sawPulse;
                Checkpoint($"{prefix}_relic_use", ok,
                    $"PhaseKey Anchor={anchorDeployed} Recall={recallOk} Blink={blinkOk} PulseProj={sawPulse}");
                setOk(ok);
                yield break;
            }
        }
    }

    // =========================================================================
    // Replay Supply Payout, Mid-Run Action 3 Withdraw, and 8s Bounds Auto-Withdraw
    // =========================================================================
    private IEnumerable<int> SitesLab_VerifyReplay(ReliquarySystem sys, int site, Action<bool> setOk)
    {
        int rewardType = SitesLab_RewardItemType(site);
        int matType = SitesLab_ReplayMaterialType(site);
        int barType = ModContent.ItemType<CeramiteBar>();

        int uniqueBefore = SitesLab_CountOwnedOrDroppedItem(rewardType, 500f);
        int barsBefore = SitesLab_CountOwnedOrDroppedItem(barType, 500f);
        int matsBefore = SitesLab_CountOwnedOrDroppedItem(matType, 500f);

        Move(Conquest.Site(site));
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        Conquest.Send(SitesLab_Channel, SitesLab_ActionStart, site);
        foreach (int w in SitesLab_WaitTicks(3))
            yield return w;

        bool startedReplay = sys.Active && sys.SiteId == site && sys.IsReplay;
        if (!startedReplay)
        {
            Checkpoint("sites_replay_supply", false, $"Failed to start replay on site {site} (Active={sys.Active}, IsReplay={sys.IsReplay}).");
            setOk(false);
            yield break;
        }

        // Fast deterministic completion of the replay site.
        foreach (int w in SitesLab_QuickSolveForReplay(sys, site))
            yield return w;

        int cacheIdx = SitesLab_FindNode(sys, ReliquaryNodeKind.Cache);
        bool opened = false;
        if (sys.Active && sys.Phase == ReliquaryPhase.CacheReady && cacheIdx >= 0)
        {
            Vector2 cachePos = sys.Nodes[cacheIdx].Position;
            Move(cachePos);
            foreach (int w in SitesLab_WaitTicks(3))
                yield return w;
            foreach (int w in SitesLab_InteractNode(cacheIdx, useAutoZero: false))
                yield return w;
            foreach (int w in SitesLab_WaitTicks(4))
                yield return w;
            foreach (int w in SitesLab_CollectDroppedItem(barType, cachePos, waitTicks: 24))
                yield return w;
            opened = sys.Phase == ReliquaryPhase.Cleared || !sys.Active;
        }

        int uniqueAfter = SitesLab_CountOwnedOrDroppedItem(rewardType, 500f);
        int barsAfter = SitesLab_CountOwnedOrDroppedItem(barType, 500f);
        int matsAfter = SitesLab_CountOwnedOrDroppedItem(matType, 500f);

        // Cleanly conclude celebration phase via Action 3 so replay doesn't need another 7s wait.
        if (sys.Active)
        {
            Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
            foreach (int w in SitesLab_WaitTicks(6))
                yield return w;
        }

        bool noDuplicateUnique = uniqueAfter == uniqueBefore;
        bool gotSupplies = barsAfter >= barsBefore + 2 && matsAfter >= matsBefore + 3;
        bool cleanAfter = !sys.Active && sys.Phase == ReliquaryPhase.Idle && !Conquest.Busy;
        bool ok = startedReplay && opened && noDuplicateUnique && gotSupplies && cleanAfter;

        Checkpoint("sites_replay_supply", ok,
            $"Site={site} IsReplay={startedReplay} Opened={opened} Unique={uniqueBefore}->{uniqueAfter} Bars=+{barsAfter - barsBefore} Mats=+{matsAfter - matsBefore} Clean={cleanAfter}");
        setOk(ok);
    }

    private IEnumerable<int> SitesLab_QuickSolveForReplay(ReliquarySystem sys, int site)
    {
        switch (site)
        {
            case (int)ReliquarySite.City:
                for (int p = 0; p < 3 && sys.Active && sys.Phase == ReliquaryPhase.Active; p++)
                {
                    int b = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CityBell, p);
                    if (b < 0) yield break;
                    Move(sys.Nodes[b].Position);
                    foreach (int w in SitesLab_WaitTicks(2)) yield return w;
                    foreach (int w in SitesLab_InteractNode(b, useAutoZero: false)) yield return w;
                    foreach (int w in SitesLab_WaitTicks(3)) yield return w;
                }
                break;

            case (int)ReliquarySite.Cathedral:
            {
                int flameBuff = ModContent.BuffType<ReliquaryFlameBuff>();
                int brazier = SitesLab_FindNode(sys, ReliquaryNodeKind.CathedralBrazier);
                if (brazier < 0) yield break;
                Move(sys.Nodes[brazier].Position);
                foreach (int w in SitesLab_WaitTicks(2)) yield return w;
                foreach (int w in SitesLab_InteractNode(brazier, useAutoZero: false)) yield return w;
                for (int c = 0; c < 3 && sys.Active && sys.Phase == ReliquaryPhase.Active; c++)
                {
                    if (!P.HasBuff(flameBuff))
                    {
                        Move(sys.Nodes[brazier].Position);
                        foreach (int w in SitesLab_WaitTicks(2)) yield return w;
                        foreach (int w in SitesLab_InteractNode(brazier, useAutoZero: false)) yield return w;
                    }
                    int ci = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.CathedralCenser, c);
                    if (ci < 0) yield break;
                    Move(sys.Nodes[ci].Position);
                    foreach (int w in SitesLab_WaitTicks(2)) yield return w;
                    foreach (int w in SitesLab_InteractNode(ci, useAutoZero: false)) yield return w;
                    foreach (int w in SitesLab_WaitTicks(3)) yield return w;
                }
                break;
            }

            case (int)ReliquarySite.Works:
            {
                int stab = SitesLab_FindNode(sys, ReliquaryNodeKind.WorksStabilizer);
                for (int i = 0; i < 3; i++)
                {
                    int bi = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.WorksBreaker, i);
                    if (bi >= 0 && sys.Nodes[bi].State == 0)
                    {
                        Move(sys.Nodes[bi].Position);
                        foreach (int w in SitesLab_WaitTicks(2)) yield return w;
                        foreach (int w in SitesLab_InteractNode(bi, useAutoZero: false)) yield return w;
                    }
                }
                if (stab >= 0)
                {
                    Move(sys.Nodes[stab].Position);
                    foreach (int w in SitesLab_WaitTicks(3)) yield return w;
                    foreach (int w in SitesLab_InteractNode(stab, useAutoZero: false)) yield return w;
                    for (int t = 0; t < 1200 && sys.Active && sys.Phase == ReliquaryPhase.Active; t++)
                    {
                        if (sys.AuxTimer >= 0 && sys.AuxTimer < sys.NodeCount && sys.Nodes[sys.AuxTimer].State == 2)
                        {
                            int fn = sys.AuxTimer;
                            Move(sys.Nodes[fn].Position);
                            foreach (int w in SitesLab_WaitTicks(2)) yield return w;
                            if (sys.Nodes[fn].State == 2)
                                foreach (int w in SitesLab_InteractNode(fn, useAutoZero: false)) yield return w;
                        }
                        yield return 1;
                    }
                }
                break;
            }

            case (int)ReliquarySite.Hive:
                for (int c = 0; c < 4 && sys.Active && sys.Phase == ReliquaryPhase.Active; c++)
                {
                    int ci = SitesLab_FindNodeByParam(sys, ReliquaryNodeKind.HiveClutch, c);
                    if (ci >= 0)
                        foreach (int w in SitesLab_PurgeClutch(sys, ci)) yield return w;
                }
                break;

            case (int)ReliquarySite.Tomb:
                for (int i = 0; i < sys.NodeCount && sys.Active && sys.Phase == ReliquaryPhase.Active; i++)
                {
                    if (sys.Nodes[i].Kind != ReliquaryNodeKind.TombPylon) continue;
                    for (int t = 0; t < 1200 && sys.Active && sys.Phase == ReliquaryPhase.Active && sys.Nodes[i].State == 0; t++)
                    {
                        Move(sys.Nodes[i].Position);
                        if (sys.Nodes[i].Timer <= 0 && Tick - _sitesLabLastInteractTick >= SitesLab_InteractSpacingTicks)
                            foreach (int w in SitesLab_InteractNode(i, useAutoZero: false)) yield return w;
                        yield return 1;
                    }
                }
                break;
        }
    }

    private IEnumerable<int> SitesLab_VerifyMidRunWithdraw(ReliquarySystem sys, int site, Action<bool> setOk)
    {
        Move(Conquest.Site(site));
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        Conquest.Send(SitesLab_Channel, SitesLab_ActionStart, site);
        foreach (int w in SitesLab_WaitTicks(6))
            yield return w;

        bool started = sys.Active && sys.SiteId == site && sys.IsBattle && Conquest.Busy;
        Vector2 origin = sys.SiteOrigin;
        var nodes = SitesLab_SnapshotNodePositions(sys);

        Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
        foreach (int w in SitesLab_WaitTicks(5))
            yield return w;

        int remNpcs = SitesLab_CountGuardianNpcsNear(origin, nodes, 2800f);
        int remProjs = SitesLab_CountHostileProjectilesNear(origin, 2800f);
        bool clean = !sys.Active && sys.Phase == ReliquaryPhase.Idle && !sys.IsBattle && !Conquest.Busy
            && remNpcs == 0 && remProjs == 0 && SitesLab_CountActiveFluxes(sys) == 0 && SitesLab_CountActiveHazards(sys) == 0;

        bool ok = started && clean;
        Checkpoint("sites_withdraw_action3", ok,
            $"Site={site} Started={started} Clean={clean} Rem(Npc/Proj)=({remNpcs},{remProjs})");
        setOk(ok);
    }

    private IEnumerable<int> SitesLab_VerifyBoundsAutoWithdraw(ReliquarySystem sys, int site, Action<bool> setOk)
    {
        Move(Conquest.Site(site));
        foreach (int w in SitesLab_WaitTicks(4))
            yield return w;

        Conquest.Send(SitesLab_Channel, SitesLab_ActionStart, site);
        foreach (int w in SitesLab_WaitTicks(6))
            yield return w;

        bool started = sys.Active && sys.SiteId == site;
        if (!started)
        {
            Checkpoint("sites_bounds_autowithdraw", false, $"Could not start site {site} for bounds test.");
            setOk(false);
            yield break;
        }

        Vector2 origin = sys.SiteOrigin;
        var nodes = SitesLab_SnapshotNodePositions(sys);

        Vector2 farSpot = SitesLab_PickFarFromAllNodes(origin, nodes, minSiteDist: 3000f, minNodeDist: 2000f);
        if (farSpot == Vector2.Zero)
        {
            Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
            foreach (int w in SitesLab_WaitTicks(4))
                yield return w;
            Checkpoint("sites_bounds_autowithdraw", false, "Could not locate a point outside landmark withdrawal bounds.");
            setOk(false);
            yield break;
        }

        Move(farSpot);
        bool sawAwayTicking = false;
        int maxAwayTicks = 0;
        bool autoWithdrew = false;
        int elapsed = 0;

        for (int t = 0; t < SitesLab_BoundsWithdrawBudget; t++)
        {
            elapsed = t + 1;
            if (!sys.Active && sys.Phase == ReliquaryPhase.Idle)
            {
                autoWithdrew = true;
                break;
            }
            if (sys.AwayTicks > 0)
            {
                sawAwayTicking = true;
                if (sys.AwayTicks > maxAwayTicks)
                    maxAwayTicks = sys.AwayTicks;
            }
            yield return 1;
        }

        if (!autoWithdrew && sys.Active)
        {
            Conquest.Send(SitesLab_Channel, SitesLab_ActionWithdraw, 0);
            foreach (int w in SitesLab_WaitTicks(5))
                yield return w;
        }

        int remNpcs = SitesLab_CountGuardianNpcsNear(origin, nodes, 2800f);
        int remProjs = SitesLab_CountHostileProjectilesNear(origin, 2800f);
        bool clean = !sys.Active && sys.Phase == ReliquaryPhase.Idle && !Conquest.Busy && remNpcs == 0 && remProjs == 0;
        bool ok = sawAwayTicking && autoWithdrew && clean;

        Checkpoint("sites_bounds_autowithdraw", ok,
            $"Site={site} SawAway={sawAwayTicking} (max={maxAwayTicks}) AutoWithdrew={autoWithdrew} Ticks={elapsed} Rem(Npc/Proj)=({remNpcs},{remProjs})");
        setOk(ok);
    }

    // =========================================================================
    // Helper Utilities (strictly public APIs only)
    // =========================================================================
    private IEnumerable<int> SitesLab_WaitTicks(int count)
    {
        for (int i = 0; i < count; i++)
            yield return 1;
    }

    private IEnumerable<int> SitesLab_InteractNode(int nodeIdx, bool useAutoZero)
    {
        while (Tick - _sitesLabLastInteractTick < SitesLab_InteractSpacingTicks)
            yield return 1;

        int value = useAutoZero ? 0 : nodeIdx + 1;
        Conquest.Send(SitesLab_Channel, SitesLab_ActionInteract, value);
        _sitesLabLastInteractTick = Tick;
        yield return 1;
    }

    private static int SitesLab_FindNode(ReliquarySystem sys, ReliquaryNodeKind kind)
    {
        for (int i = 0; i < sys.NodeCount; i++)
            if (sys.Nodes[i].Kind == kind)
                return i;
        return -1;
    }

    private static int SitesLab_FindNodeByParam(ReliquarySystem sys, ReliquaryNodeKind kind, int param)
    {
        for (int i = 0; i < sys.NodeCount; i++)
            if (sys.Nodes[i].Kind == kind && sys.Nodes[i].Param == param)
                return i;
        return -1;
    }

    private static int SitesLab_FindFirstActiveFlux(ReliquarySystem sys)
    {
        for (int f = 0; f < sys.Fluxes.Length; f++)
            if (sys.Fluxes[f].Active)
                return f;
        return -1;
    }

    private static int SitesLab_CountActiveFluxes(ReliquarySystem sys)
    {
        int n = 0;
        for (int f = 0; f < sys.Fluxes.Length; f++)
            if (sys.Fluxes[f].Active) n++;
        return n;
    }

    private static int SitesLab_CountActiveHazards(ReliquarySystem sys)
    {
        int n = 0;
        for (int h = 0; h < sys.Hazards.Length; h++)
            if (sys.Hazards[h].Active) n++;
        return n;
    }

    private static bool SitesLab_HasHazardKind(ReliquarySystem sys, byte kind)
    {
        for (int h = 0; h < sys.Hazards.Length; h++)
            if (sys.Hazards[h].Active && sys.Hazards[h].Kind == kind)
                return true;
        return false;
    }

    private static List<Vector2> SitesLab_SnapshotNodePositions(ReliquarySystem sys)
    {
        var list = new List<Vector2>(sys.NodeCount);
        for (int i = 0; i < sys.NodeCount; i++)
            list.Add(sys.Nodes[i].Position);
        return list;
    }

    private static Vector2 SitesLab_PickSitePostAwayFromOrigin(int site, Vector2 sitePos, float minDist, float maxDist)
    {
        for (int f = 0; f < Conquest.Factions; f++)
        {
            if (Conquest.Home(f) != site) continue;
            Vector2 post = Conquest.Post(f);
            if (post == Vector2.Zero) continue;
            float d = Vector2.Distance(post, sitePos);
            if (d >= minDist && d <= maxDist)
                return post;
        }
        return Vector2.Zero;
    }

    private Vector2 SitesLab_GetOpenField()
    {
        if (_sitesLabOpenField == Vector2.Zero)
            _sitesLabOpenField = OpenField();
        return _sitesLabOpenField;
    }

    private Vector2 SitesLab_PickFarPoint(Vector2 target, float minDist)
    {
        Vector2 best = Vector2.Zero;
        float bestDist = 0f;

        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 pos = Conquest.Site(s);
            if (pos == Vector2.Zero) continue;
            float d = Vector2.Distance(pos, target);
            if (d >= minDist && d > bestDist)
            {
                bestDist = d;
                best = pos;
            }
        }
        if (best != Vector2.Zero)
            return best;

        Vector2 field = SitesLab_GetOpenField();
        if (field != Vector2.Zero && Vector2.Distance(field, target) >= minDist)
            return field;
        return Vector2.Zero;
    }

    private Vector2 SitesLab_PickFarFromAllNodes(Vector2 origin, List<Vector2> nodes, float minSiteDist, float minNodeDist)
    {
        Vector2 best = Vector2.Zero;
        float bestMinDist = 0f;

        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 cand = Conquest.Site(s);
            if (cand == Vector2.Zero) continue;
            if (SitesLab_CheckFarCandidate(cand, origin, nodes, minSiteDist, minNodeDist, out float minD) && minD > bestMinDist)
            {
                bestMinDist = minD;
                best = cand;
            }
        }
        if (best != Vector2.Zero)
            return best;

        Vector2 field = SitesLab_GetOpenField();
        if (field != Vector2.Zero && SitesLab_CheckFarCandidate(field, origin, nodes, minSiteDist, minNodeDist, out _))
            return field;
        return Vector2.Zero;
    }

    private static bool SitesLab_CheckFarCandidate(Vector2 cand, Vector2 origin, List<Vector2> nodes,
        float minSiteDist, float minNodeDist, out float minD)
    {
        float dOrigin = Vector2.Distance(cand, origin);
        minD = dOrigin;
        if (dOrigin < minSiteDist)
            return false;

        for (int i = 0; i < nodes.Count; i++)
        {
            float dn = Vector2.Distance(cand, nodes[i]);
            if (dn < minNodeDist)
                return false;
            if (dn < minD) minD = dn;
        }
        return true;
    }

    private static int SitesLab_RewardItemType(int site) => site switch
    {
        0 => ModContent.ItemType<ReliquaryWatchBell>(),
        1 => ModContent.ItemType<ReliquarySacredCenser>(),
        2 => ModContent.ItemType<ReliquaryDynamoCoil>(),
        3 => ModContent.ItemType<ReliquaryBioGland>(),
        4 => ModContent.ItemType<ReliquaryPhaseKey>(),
        _ => 0
    };

    private static int SitesLab_ReplayMaterialType(int site) => site switch
    {
        0 => ModContent.ItemType<CeramiteScrap>(),
        1 => ModContent.ItemType<WarpEssence>(),
        2 => ModContent.ItemType<RageCog>(),
        3 => ModContent.ItemType<TyranidChitin>(),
        4 => ModContent.ItemType<NecrodermisShard>(),
        _ => 0
    };

    private static bool SitesLab_IsGuardianNpcType(int npcType)
    {
        return npcType == ModContent.NPCType<KhorneBloodletter>()
            || npcType == ModContent.NPCType<NoiseMarine>()
            || npcType == ModContent.NPCType<ChaosSpaceMarine>()
            || npcType == ModContent.NPCType<TzeentchPinkHorror>()
            || npcType == ModContent.NPCType<SlaaneshDaemonette>()
            || npcType == ModContent.NPCType<Berserker>()
            || npcType == ModContent.NPCType<RubricMarine>()
            || npcType == ModContent.NPCType<Scarab>()
            || npcType == ModContent.NPCType<TyranidHormagaunt>()
            || npcType == ModContent.NPCType<Termagant>()
            || npcType == ModContent.NPCType<TyranidWarrior>()
            || npcType == ModContent.NPCType<NecronWarrior>()
            || npcType == ModContent.NPCType<FlayedOne>();
    }

    private static bool SitesLab_IsTombGuardianNpcType(int npcType)
    {
        return npcType == ModContent.NPCType<NecronWarrior>()
            || npcType == ModContent.NPCType<FlayedOne>()
            || npcType == ModContent.NPCType<Scarab>();
    }

    private static NPC SitesLab_FindTombGuardian(ReliquarySystem sys)
    {
        NPC best = null;
        float bestSq = float.MaxValue;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n == null || !n.active || n.friendly || n.life <= 0) continue;
            if (!SitesLab_IsTombGuardianNpcType(n.type)) continue;

            float dSq = Vector2.DistanceSquared(n.Center, sys.SiteOrigin);
            bool nearAny = dSq <= 3400f * 3400f;
            if (!nearAny)
            {
                for (int k = 0; k < sys.NodeCount; k++)
                {
                    if (Vector2.DistanceSquared(n.Center, sys.Nodes[k].Position) <= 1800f * 1800f)
                    {
                        nearAny = true;
                        break;
                    }
                }
            }
            if (!nearAny) continue;

            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    private static NPC SitesLab_FindNearestGuardianNpc(Vector2 from, float radius)
    {
        NPC best = null;
        float bestSq = radius * radius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n == null || !n.active || n.friendly || n.life <= 0) continue;
            if (!SitesLab_IsGuardianNpcType(n.type)) continue;
            float dSq = Vector2.DistanceSquared(n.Center, from);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    private static int SitesLab_CountGuardianNpcsNear(Vector2 origin, List<Vector2> nodes, float radius)
    {
        int count = 0;
        float rSq = radius * radius;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n == null || !n.active || n.friendly || n.life <= 0) continue;
            if (!SitesLab_IsGuardianNpcType(n.type)) continue;

            bool near = Vector2.DistanceSquared(n.Center, origin) <= rSq;
            if (!near && nodes != null)
            {
                for (int k = 0; k < nodes.Count; k++)
                {
                    if (Vector2.DistanceSquared(n.Center, nodes[k]) <= 1600f * 1600f)
                    {
                        near = true;
                        break;
                    }
                }
            }
            if (near)
                count++;
        }
        return count;
    }

    private static int SitesLab_CountHostileProjectilesNear(Vector2 origin, float radius)
    {
        int count = 0;
        float rSq = radius * radius;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p == null || !p.active || !p.hostile) continue;
            if (Vector2.DistanceSquared(p.Center, origin) <= rSq)
                count++;
        }
        return count;
    }

    private bool SitesLab_HasFriendlyProjectile(int projType)
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p != null && p.active && p.friendly && p.owner == P.whoAmI && p.type == projType)
                return true;
        }
        return false;
    }

    private int SitesLab_FindInventorySlot(int itemType)
    {
        if (itemType <= 0) return -1;
        int limit = Math.Min(50, P.inventory.Length);
        for (int i = 0; i < limit; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == itemType)
                return i;
        }
        return -1;
    }

    private int SitesLab_CountItemInInventoryOrArmor(int itemType)
    {
        if (itemType <= 0) return 0;
        int total = 0;
        int limit = Math.Min(50, P.inventory.Length);
        for (int i = 0; i < limit; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == itemType)
                total += it.stack;
        }
        for (int i = 0; i < P.armor.Length; i++)
        {
            Item it = P.armor[i];
            if (it != null && !it.IsAir && it.type == itemType)
                total += it.stack;
        }
        return total;
    }

    private int SitesLab_CountOwnedOrDroppedItem(int itemType, float radius)
    {
        int total = SitesLab_CountItemInInventoryOrArmor(itemType);
        if (itemType <= 0) return total;
        float rSq = radius * radius;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it != null && it.active && !it.IsAir && it.type == itemType &&
                Vector2.DistanceSquared(it.Center, P.Center) <= rSq)
                total += it.stack;
        }
        return total;
    }

    private IEnumerable<int> SitesLab_CollectDroppedItem(int itemType, Vector2 fallbackPos, int waitTicks)
    {
        for (int t = 0; t < waitTicks; t++)
        {
            Item found = null;
            float bestSq = 600f * 600f;
            for (int i = 0; i < Main.maxItems; i++)
            {
                Item it = Main.item[i];
                if (it == null || !it.active || it.IsAir || it.type != itemType) continue;
                float dSq = Vector2.DistanceSquared(it.Center, P.Center);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    found = it;
                }
            }

            if (found != null)
                Move(new Vector2(found.Center.X, found.Center.Y + P.height * 0.5f));
            else if (SitesLab_CountItemInInventoryOrArmor(itemType) > 0 && t >= 4)
                break;
            else
                Move(fallbackPos);

            yield return 1;
        }
    }
}
