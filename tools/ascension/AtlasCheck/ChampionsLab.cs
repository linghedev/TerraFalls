using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.NPCs.Bosses;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Tyranids;
using Warhammer40kMod.Content.Projectiles;

namespace AtlasCheck;

public sealed partial class Check : ModSystem
{
    private const int ChampTotalEncounters = 5;

    /// <summary>
    /// Live integration suite covering the 4 enhanced champion arenas (Scourge Blood/Decay,
    /// Epitaph Sonic Temple/Necropolis Tomb) and the 5th Hive Interior encounter (Broodheart).
    /// Respects Offset/Limit bounds [start, end) over indices 0..4.
    /// </summary>
    private IEnumerable<int> TestChampions()
    {
        int start = Math.Max(0, Offset);
        int end = Limit > 0 ? Math.Min(ChampTotalEncounters, start + Limit) : ChampTotalEncounters;

        Log("champions_start", new
        {
            mode = Mode,
            offset = Offset,
            limit = Limit,
            start,
            end,
            netMode = Main.netMode,
            clean = Conquest.Clean(P),
            busy = Conquest.Busy,
            site3Present = Conquest.Site(BroodheartSystem.HiveSiteId) != Vector2.Zero
        });

        bool cleanPlayer = Conquest.Clean(P);
        Checkpoint("champions_clean_player", cleanPlayer,
            cleanPlayer ? "Conquest.Clean(P) is true" : "Conquest.Clean(P) is false; aborting champion run");
        if (!cleanPlayer)
            yield break;

        bool modulesLoaded = Conquest.Module(12) is ScourgeSystem
            && Conquest.Module(13) is EpitaphSystem
            && Conquest.Module(BroodheartSystem.AssignedChannel) is BroodheartSystem;
        Checkpoint("champions_modules_loaded", modulesLoaded,
            modulesLoaded ? "Channels 12 (Scourge), 13 (Epitaph), 5 (Broodheart) registered" : "Missing expected Ascension module(s)");
        if (!modulesLoaded)
            yield break;

        if (start >= end)
        {
            Log("champions_empty_slice", new { offset = Offset, limit = Limit, total = ChampTotalEncounters });
            yield break;
        }

        // Wait briefly if any prior world activity is settling
        for (int w = 0; w < 60 && Conquest.Busy; w++)
            yield return 1;

        bool needRift = start <= 2 && end > 0;
        bool needDynasty = start <= 3 && end > 3;
        bool gatesReady = true;
        if (needRift || needDynasty || end > 4)
        {
            gatesReady = ChampEnsureCrusadeGates(needRift, needDynasty);
            yield return 1;
            yield return 1;
        }

        Vector2 surfaceArena = Vector2.Zero;
        if (start < 4)
        {
            surfaceArena = OpenField();
            bool hasField = surfaceArena != Vector2.Zero;
            Checkpoint("champions_open_field", hasField,
                hasField ? $"OpenField at ({surfaceArena.X:F0}, {surfaceArena.Y:F0})" : "OpenField() returned Vector2.Zero");
        }

        for (int index = start; index < end; index++)
        {
            switch (index)
            {
                case 0:
                    if (gatesReady && surfaceArena != Vector2.Zero)
                        foreach (int t in ChampRunScourge(ScourgeArena.Blood, surfaceArena))
                            yield return t;
                    break;

                case 1:
                    if (gatesReady && surfaceArena != Vector2.Zero)
                        foreach (int t in ChampRunScourge(ScourgeArena.Decay, surfaceArena))
                            yield return t;
                    break;

                case 2:
                    if (gatesReady && surfaceArena != Vector2.Zero)
                        foreach (int t in ChampRunEpitaph(EpitaphArena.SonicTemple, surfaceArena))
                            yield return t;
                    break;

                case 3:
                    if (gatesReady && surfaceArena != Vector2.Zero)
                        foreach (int t in ChampRunEpitaph(EpitaphArena.Tomb, surfaceArena))
                            yield return t;
                    break;

                case 4:
                    foreach (int t in ChampRunBroodheart())
                        yield return t;
                    break;
            }

            ClearFoes();
            for (int rest = 0; rest < 16; rest++)
                yield return 1;
        }

        Log("champions_complete", new
        {
            start,
            end,
            wonBits = new
            {
                scourgeBlood = Conquest.Won(ScourgeSystem.WinBitBlood),
                scourgeDecay = Conquest.Won(ScourgeSystem.WinBitDecay),
                epitaphSonic = Conquest.Won(EpitaphSystem.SonicTempleBit),
                epitaphTomb = Conquest.Won(EpitaphSystem.TombBit),
                broodheart = Conquest.Won(BroodheartSystem.VictoryBit)
            },
            busy = Conquest.Busy,
            newBattle = Conquest.NewBattle,
            clean = Conquest.Clean(P)
        });
    }

    // =========================================================================
    // Test Fixture Disclosure: Unlock Crusade Front Gates on Isolated SP Only
    // =========================================================================

    private bool ChampEnsureCrusadeGates(bool needRift, bool needDynasty)
    {
        var crusade = Crusade.World;
        bool preRift = crusade.HasWon(Front.Rift);
        bool preDynasty = crusade.HasWon(Front.Dynasty);
        byte preDefended = crusade.Defended;

        if (crusade.Defeated==63 && (!needRift || preRift) && (!needDynasty || preDynasty))
        {
            Log("champions_gates_already_open", new { preDefended, preRift, preDynasty });
            Checkpoint("champions_gates_ready", true, "Required Crusade front gates already unlocked");
            return true;
        }

        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Checkpoint("champions_gates_ready", false,
                $"Cannot apply Crusade.LoadWorldData fixture outside SinglePlayer (netMode={Main.netMode})");
            return false;
        }

        int mask = preDefended;
        if (needRift) mask |= 1 << ((int)Front.Rift - 1);
        if (needDynasty) mask |= 1 << ((int)Front.Dynasty - 1);

        var tag = new TagCompound();
        crusade.SaveWorldData(tag);
        tag["defended"] = mask;
        tag["defeated"] = 63;
        crusade.LoadWorldData(tag);

        bool postRift = crusade.HasWon(Front.Rift);
        bool postDynasty = crusade.HasWon(Front.Dynasty);
        bool ok = (!needRift || postRift) && (!needDynasty || postDynasty);

        Log("champions_test_aid_crusade_gates", new
        {
            disclosed = true,
            testAid = "Crusade.World.LoadWorldData(TagCompound)",
            isolatedSinglePlayerOnly = true,
            note = "Fixture preparation to satisfy Front.Rift / Front.Dynasty prerequisites; not a full natural front playthrough.",
            preDefended,
            postDefended = crusade.Defended,
            preRift,
            postRift,
            preDynasty,
            postDynasty,
            cleanAfterFixture = Conquest.Clean(P)
        });

        Checkpoint("champions_gates_ready", ok,
            ok ? $"Disclosed SP fixture unlocked fronts (defended {preDefended}->{crusade.Defended})"
               : "Crusade.LoadWorldData failed to unlock required fronts");
        return ok;
    }

    // =========================================================================
    // Encounters 0 & 1: Scourge (Channel 12) — Blood & Decay Enhanced Arenas
    // =========================================================================

    private IEnumerable<int> ChampRunScourge(ScourgeArena arena, Vector2 arenaFeet)
    {
        bool blood = arena == ScourgeArena.Blood;
        string tag = blood ? "scourge_blood" : "scourge_decay";
        int sendValue = blood ? 0 : 1;
        int winBit = blood ? ScourgeSystem.WinBitBlood : ScourgeSystem.WinBitDecay;
        int bossType = blood ? ModContent.NPCType<Bloodthirster>() : ModContent.NPCType<GreatUncleanOne>();
        int rewardType = blood ? ModContent.ItemType<ScourgeFurnaceCleaver>() : ModContent.ItemType<ScourgeBlightCenser>();
        var sys = ScourgeSystem.Instance;

        Move(arenaFeet);
        ClearFoes();
        for (int i = 0; i < 12; i++)
            yield return 1;

        for (int w = 0; w < 60 && Conquest.Busy; w++)
            yield return 1;

        string preStatus = sys.Status(P, sendValue);
        int rewardBefore = ChampCountItem(rewardType, arenaFeet);
        bool wonBefore = Conquest.Won(winBit);

        Conquest.Send(sys.Channel, 0, sendValue);
        for (int i = 0; i < 3; i++)
            yield return 1;

        bool startedIntro = sys.Active && sys.State.Arena == arena && sys.State.Phase == ScourgePhase.Intro
            && sys.IsBattle && Conquest.Busy;
        Checkpoint($"{tag}_start_intro", startedIntro,
            $"active={sys.Active} arena={sys.State.Arena} phase={sys.State.Phase} busy={Conquest.Busy}");
        if (!startedIntro)
        {
            Log($"{tag}_abort", new { preStatus, active = sys.Active, phase = sys.State.Phase, busy = Conquest.Busy });
            yield break;
        }

        // Phase 1: Intro (600 ticks Blood / 630 ticks Decay)
        bool capturedIntro = false;
        int introWait = 0;
        while (sys.Active && sys.State.Phase == ScourgePhase.Intro && introWait < 760)
        {
            if (!capturedIntro && sys.State.Tick >= 100)
            {
                capturedIntro = true;
                Still($"champions_{tag}_intro");
            }
            introWait++;
            yield return 1;
        }

        NPC initialBoss = ChampGetNpcByIndex(sys.State.BossIndex, bossType);
        bool enteredDuel = sys.Active && sys.State.Phase == ScourgePhase.Duel && initialBoss != null;
        Checkpoint($"{tag}_intro_to_duel", enteredDuel,
            $"introTicks={introWait} phase={sys.State.Phase} bossIdx={sys.State.BossIndex} bossFound={initialBoss != null}");

        if (!enteredDuel)
        {
            if (sys.Active && !sys.Ending)
            {
                Conquest.Send(sys.Channel, 1, 0);
                for (int w = 0; w < 220 && sys.Active; w++)
                    yield return 1;
            }
            yield break;
        }

        // Phase 2: Duel — transitions (Stage 1 -> 2 -> 3), ultimate telegraph, counterplay breach, kill
        bool sawStage2 = false;
        bool sawStage3 = false;
        bool capturedStage2 = false;
        bool capturedStage3 = false;
        bool sawTelegraph = false;
        bool capturedTelegraph = false;
        bool sawBreach = false;
        bool capturedBreach = false;
        int stage2StillDelay = 0;
        int stage3StillDelay = 0;
        int breachStillDelay = 0;
        int strikes = 0;
        int strikeHits = 0;
        int counterStrikes = 0;
        int duelTicks = 0;
        byte peakStage = sys.State.Stage;

        // Allow Commander arrival invulnerability (32 ticks) to clear
        for (int i = 0; i < 36 && sys.Active && sys.State.Phase == ScourgePhase.Duel; i++)
        {
            duelTicks++;
            yield return 1;
        }

        while (sys.Active && sys.State.Phase == ScourgePhase.Duel && duelTicks < 3000)
        {
            ScourgeState s = sys.State;
            NPC boss = ChampGetNpcByIndex(s.BossIndex, bossType);
            if (s.Stage > peakStage) peakStage = s.Stage;

            if (s.Stage >= 2 && !sawStage2)
            {
                sawStage2 = true;
                stage2StillDelay = 4;
            }
            if (sawStage2 && !capturedStage2 && --stage2StillDelay <= 0)
            {
                capturedStage2 = true;
                Still($"champions_{tag}_stage2");
            }

            if (s.Stage >= 3 && !sawStage3)
            {
                sawStage3 = true;
                stage3StillDelay = 4;
            }
            if (sawStage3 && !capturedStage3 && --stage3StillDelay <= 0)
            {
                capturedStage3 = true;
                Still($"champions_{tag}_stage3");
            }

            if (s.UltPhase == ScourgeUltPhase.Telegraph)
            {
                sawTelegraph = true;
                Vector2 counterFeet = s.CounterSide < 0 ? s.Left : s.Right;
                if (P.DistanceSQ(counterFeet) > 42f * 42f)
                    Move(counterFeet);

                if (!capturedTelegraph && s.UltTick >= 12)
                {
                    capturedTelegraph = true;
                    Still($"champions_{tag}_telegraph");
                }

                NPC node = ChampGetNpcByIndex(s.CounterNodeIndex, ModContent.NPCType<ScourgeCounterNode>())
                    ?? ChampFindActiveNpc(ModContent.NPCType<ScourgeCounterNode>());
                if (node != null && duelTicks % 4 == 0)
                {
                    if (Strike(node, 4000))
                        counterStrikes++;
                }
            }
            else if (s.Breach > 0)
            {
                if (!sawBreach)
                {
                    sawBreach = true;
                    breachStillDelay = 4;
                    Move(arenaFeet);
                }
                if (!capturedBreach && --breachStillDelay <= 0)
                {
                    capturedBreach = true;
                    Still($"champions_{tag}_breach");
                }
                else if (capturedBreach && boss != null && !boss.dontTakeDamage && duelTicks % 8 == 0)
                {
                    // Take advantage of Breach after capturing the still, while preserving Stage 2 & Stage 3 transitions
                    if (!sawStage2 && boss.life <= (int)(boss.lifeMax * 0.64f))
                    {
                        // Wait one tick for Stage 2 promotion
                    }
                    else if (sawStage2 && !sawStage3 && boss.life <= (int)(boss.lifeMax * 0.29f))
                    {
                        // Wait one tick for Stage 3 promotion
                    }
                    else
                    {
                        int dmg = !sawStage2
                            ? ChampCappedDamage(boss, 0.48f, boss.lifeMax / 9, 600, 1600, 3.6f)
                            : !sawStage3
                                ? ChampCappedDamage(boss, 0.18f, boss.lifeMax / 10, 500, 1500, 3.6f)
                                : Math.Clamp(boss.lifeMax / 5, 1800, 4000);
                        if (dmg > 0)
                        {
                            strikes++;
                            if (Strike(boss, dmg)) strikeHits++;
                        }
                    }
                }
            }
            else
            {
                if (P.DistanceSQ(arenaFeet) > 150f * 150f)
                    Move(arenaFeet);

                if (boss != null && !boss.dontTakeDamage)
                {
                    if (!sawStage2)
                    {
                        if (boss.life > (int)(boss.lifeMax * 0.64f) && duelTicks % 10 == 0)
                        {
                            int dmg = ChampCappedDamage(boss, 0.48f, boss.lifeMax / 9, 600, 1800);
                            if (dmg > 0)
                            {
                                strikes++;
                                if (Strike(boss, dmg)) strikeHits++;
                            }
                        }
                    }
                    else if (!sawBreach && duelTicks < 950)
                    {
                        // Hold fire briefly in Stage 2 so the first Ultimate Telegraph (~420-450 ticks) triggers
                    }
                    else if (!sawStage3)
                    {
                        if (boss.life > (int)(boss.lifeMax * 0.29f) && duelTicks % 10 == 0)
                        {
                            int dmg = ChampCappedDamage(boss, 0.18f, boss.lifeMax / 10, 500, 1500);
                            if (dmg > 0)
                            {
                                strikes++;
                                if (Strike(boss, dmg)) strikeHits++;
                            }
                        }
                    }
                    else if (duelTicks % 7 == 0)
                    {
                        int dmg = Math.Clamp(boss.lifeMax / 5, 1800, 4000);
                        strikes++;
                        if (Strike(boss, dmg)) strikeHits++;
                    }
                }
            }

            duelTicks++;
            yield return 1;
        }

        // Fail-safe clean withdrawal if timed out
        if (sys.Active && sys.State.Phase == ScourgePhase.Duel)
        {
            Conquest.Send(sys.Channel, 1, 0);
            for (int i = 0; i < 3; i++)
                yield return 1;
        }

        // Phase 3: Animated Defeat curtain & full departure
        bool reachedDefeat = sys.Active && sys.State.Phase == ScourgePhase.Defeat;
        bool capturedDefeat = false;
        int endWait = 0;
        Move(arenaFeet);
        while (sys.Active && endWait < 340)
        {
            if (sys.State.Phase == ScourgePhase.Defeat && !capturedDefeat && sys.State.Tick >= 30)
            {
                capturedDefeat = true;
                Still($"champions_{tag}_defeat");
            }
            endWait++;
            yield return 1;
        }

        // Wait briefly for dropped reward pickup & world settling
        for (int i = 0; i < 16; i++)
            yield return 1;

        int rewardAfter = ChampCountItem(rewardType, arenaFeet);
        bool wonBit = Conquest.Won(winBit);

        var leaks = ChampScanLeaks(
            npcTypes:
            [
                bossType,
                ModContent.NPCType<ScourgeCounterNode>(),
                ModContent.NPCType<Berserker>(),
                ModContent.NPCType<PlagueMarine>(),
                ModContent.NPCType<Nurgling>(),
                ModContent.NPCType<BlightBud>()
            ],
            projTypes:
            [
                ModContent.ProjectileType<ScourgeHazardProj>(),
                ModContent.ProjectileType<HostileVolley>()
            ]);

        Checkpoint($"{tag}_transitions", sawStage2 && sawStage3,
            $"stage2={sawStage2} stage3={sawStage3} peakStage={peakStage}");
        Checkpoint($"{tag}_telegraph_counter", sawTelegraph && sawBreach,
            $"telegraph={sawTelegraph} breach={sawBreach} counterStrikes={counterStrikes}");
        Checkpoint($"{tag}_victory_bit", reachedDefeat && wonBit,
            $"reachedDefeat={reachedDefeat} wonBefore={wonBefore} wonBit={wonBit}");
        Checkpoint($"{tag}_reward", rewardAfter > rewardBefore,
            $"rewardBefore={rewardBefore} rewardAfter={rewardAfter}");
        Checkpoint($"{tag}_no_actor_leaks",
            !sys.Active && !sys.IsBattle && !Conquest.Busy && leaks.NpcCount == 0 && leaks.ProjCount == 0 && leaks.BossCount == 0,
            $"active={sys.Active} busy={Conquest.Busy} leakNpcs={leaks.NpcCount} leakProjs={leaks.ProjCount} bossNpcs={leaks.BossCount}");

        Log($"{tag}_summary", new
        {
            arena = arena.ToString(),
            preStatus,
            postStatus = sys.Status(P, sendValue),
            introTicks = introWait,
            duelTicks,
            endWait,
            strikes,
            strikeHits,
            counterStrikes,
            sawStage2,
            sawStage3,
            sawTelegraph,
            sawBreach,
            reachedDefeat,
            wonBit,
            rewardBefore,
            rewardAfter,
            leakNpcs = leaks.NpcCount,
            leakProjs = leaks.ProjCount,
            leakBosses = leaks.BossCount
        });
    }

    // =========================================================================
    // Encounters 2 & 3: Epitaph (Channel 13) — Sonic Temple & Necropolis Tomb
    // =========================================================================

    private IEnumerable<int> ChampRunEpitaph(EpitaphArena arena, Vector2 arenaFeet)
    {
        bool isTomb = arena == EpitaphArena.Tomb;
        string tag = isTomb ? "epitaph_tomb" : "epitaph_sonic";
        int sendValue = isTomb ? 1 : 0;
        int winBit = isTomb ? EpitaphSystem.TombBit : EpitaphSystem.SonicTempleBit;
        int bossType = isTomb ? ModContent.NPCType<NecronOverlord>() : ModContent.NPCType<KeeperOfSecrets>();
        int rewardType = isTomb ? ModContent.ItemType<EpitaphPhaseScythe>() : ModContent.ItemType<EpitaphSirenLyre>();
        var sys = EpitaphSystem.Instance;

        Move(arenaFeet);
        ClearFoes();
        for (int i = 0; i < 12; i++)
            yield return 1;

        for (int w = 0; w < 60 && Conquest.Busy; w++)
            yield return 1;

        string preStatus = sys.Status(P, sendValue);
        int rewardBefore = ChampCountItem(rewardType, arenaFeet);
        bool wonBefore = Conquest.Won(winBit);

        Conquest.Send(sys.Channel, 0, sendValue);
        for (int i = 0; i < 3; i++)
            yield return 1;

        bool startedIntro = sys.Active && sys.Scene.Arena == arena && sys.Scene.Phase == EpitaphPhase.Intro
            && sys.IsBattle && Conquest.Busy;
        Checkpoint($"{tag}_start_intro", startedIntro,
            $"active={sys.Active} arena={sys.Scene.Arena} phase={sys.Scene.Phase} busy={Conquest.Busy}");
        if (!startedIntro)
        {
            Log($"{tag}_abort", new { preStatus, active = sys.Active, phase = sys.Scene.Phase, busy = Conquest.Busy });
            yield break;
        }

        // Phase 1: Intro (570 ticks Sonic / 600 ticks Tomb)
        bool capturedIntro = false;
        int introWait = 0;
        while (sys.Active && sys.Scene.Phase == EpitaphPhase.Intro && introWait < 740)
        {
            if (!capturedIntro && sys.Scene.Tick >= 100)
            {
                capturedIntro = true;
                Still($"champions_{tag}_intro");
            }
            introWait++;
            yield return 1;
        }

        NPC initialBoss = ChampGetNpcByIndex(sys.Scene.BossIndex, bossType);
        bool enteredDuel = sys.Active && sys.Scene.Phase == EpitaphPhase.Duel && initialBoss != null;
        Checkpoint($"{tag}_intro_to_duel", enteredDuel,
            $"introTicks={introWait} phase={sys.Scene.Phase} bossIdx={sys.Scene.BossIndex} bossFound={initialBoss != null}");

        if (!enteredDuel)
        {
            foreach (int t in ChampWithdrawEpitaphFallback(sys, arenaFeet))
                yield return t;
            yield break;
        }

        // Phase 2: Duel — Stage 1 Ultimate counterplay -> Breach -> Stage 2 Collapse -> Stage 3 -> Kill
        bool sawTelegraph = false;
        bool capturedTelegraph = false;
        bool sawBreach = false;
        bool capturedBreach = false;
        bool sawStage2 = false;
        bool capturedStage2 = false;
        bool sawStage3 = false;
        bool capturedStage3 = false;
        bool sawTombRevive = false;
        int breachStillDelay = 0;
        int prevBossLife = initialBoss.life;
        int strikes = 0;
        int strikeHits = 0;
        int counterActions = 0;
        int duelTicks = 0;
        byte peakStage = sys.Scene.Stage;

        // Wait past Commander arrival invulnerability
        for (int i = 0; i < 36 && sys.Active && sys.Scene.Phase == EpitaphPhase.Duel; i++)
        {
            duelTicks++;
            yield return 1;
        }

        while (sys.Active && sys.Scene.Phase == EpitaphPhase.Duel && duelTicks < 3200)
        {
            EpitaphScene s = sys.Scene;
            NPC boss = ChampGetNpcByIndex(s.BossIndex, bossType);
            if (s.Stage > peakStage) peakStage = s.Stage;

            if (boss != null)
            {
                if (isTomb && prevBossLife > 0 && boss.life > prevBossLife + 500)
                    sawTombRevive = true;
                prevBossLife = boss.life;
            }

            if (s.Stage >= 2)
            {
                sawStage2 = true;
                if (!capturedStage2 && s.CollapseTick >= 16)
                {
                    capturedStage2 = true;
                    Still($"champions_{tag}_stage2");
                }
            }

            if (s.Stage >= 3)
            {
                sawStage3 = true;
                if (!capturedStage3 && s.Stage3Tick >= 14)
                {
                    capturedStage3 = true;
                    Still($"champions_{tag}_stage3");
                }
            }

            if (s.BreachTick > 0)
            {
                if (!sawBreach)
                {
                    sawBreach = true;
                    breachStillDelay = 4;
                    Move(arenaFeet);
                }
                if (!capturedBreach && --breachStillDelay <= 0)
                {
                    capturedBreach = true;
                    Still($"champions_{tag}_breach");
                }
                else if (capturedBreach && boss != null && !boss.dontTakeDamage && duelTicks % 7 == 0)
                {
                    int dmg = Math.Clamp(boss.lifeMax / 5, 1600, 3800);
                    strikes++;
                    if (Strike(boss, dmg)) strikeHits++;
                }
            }
            else if (s.UltState == EpitaphUltState.Active)
            {
                sawTelegraph = true;
                if (!isTomb)
                {
                    // Sonic Temple: stand on the active counter-pad and ring ChoirNode during golden window
                    Vector2 padPos = s.PadPosition(s.UltPad);
                    Move(padPos);
                    if (!capturedTelegraph && s.UltBeat == 0 && s.UltTick >= 18)
                    {
                        capturedTelegraph = true;
                        Still($"champions_{tag}_telegraph");
                    }
                    if (s.UltTick >= EpitaphSystem.SonicWindowStart)
                    {
                        NPC choir = ChampFindActiveNpc(ModContent.NPCType<EpitaphChoirNode>());
                        if (choir != null && !choir.dontTakeDamage && duelTicks % 2 == 0)
                        {
                            if (Strike(choir, 4000))
                                counterActions++;
                        }
                        else if (s.UltTick == EpitaphSystem.SonicWindowStart + 4)
                        {
                            Conquest.Send(sys.Channel, 1, 0);
                            counterActions++;
                        }
                    }
                }
                else
                {
                    // Necropolis Tomb: destroy active Spatial Phase Gate(s)
                    NPC gate = ChampFindActiveNpc(ModContent.NPCType<EpitaphTombGate>());
                    if (gate != null)
                    {
                        Vector2 flank = gate.Center.DistanceSQ(s.Left) <= gate.Center.DistanceSQ(s.Right)
                            ? s.Left
                            : s.Right;
                        if (P.DistanceSQ(flank) > 48f * 48f)
                            Move(flank);

                        if (!capturedTelegraph && s.UltTick >= 10)
                        {
                            capturedTelegraph = true;
                            Still($"champions_{tag}_telegraph");
                        }

                        if (duelTicks % 4 == 0)
                        {
                            if (Strike(gate, 4000))
                                counterActions++;
                            else if (P.DistanceSQ(gate.Center) <= EpitaphSystem.TombActionRadius * EpitaphSystem.TombActionRadius)
                            {
                                Conquest.Send(sys.Channel, 1, 0);
                                counterActions++;
                            }
                        }
                    }
                }
            }
            else
            {
                if (P.DistanceSQ(arenaFeet) > 150f * 150f)
                    Move(arenaFeet);

                // Wait in Stage 1 until the first Ultimate (210-230 ticks) triggers and is countered
                if (!sawBreach && duelTicks < 950)
                {
                    // Hold fire so Stage 1 Ultimate plays cleanly without being interrupted by Stage 2 collapse
                }
                else if (boss != null && !boss.dontTakeDamage && duelTicks % 7 == 0)
                {
                    // EpitaphBossHook enforces Stage 1 & Stage 2 HP floors so stage transitions always fire
                    int dmg = Math.Clamp(boss.lifeMax / 5, 1600, 3800);
                    strikes++;
                    if (Strike(boss, dmg)) strikeHits++;
                }
            }

            duelTicks++;
            yield return 1;
        }

        // Fail-safe clean withdrawal if timed out
        if (sys.Active && sys.Scene.Phase == EpitaphPhase.Duel)
        {
            foreach (int t in ChampWithdrawEpitaphFallback(sys, arenaFeet))
                yield return t;
        }

        // Phase 3: Victory animation & full departure
        bool reachedVictory = sys.Active && sys.Scene.Phase == EpitaphPhase.Victory;
        bool capturedVictory = false;
        int endWait = 0;
        Move(arenaFeet);
        while (sys.Active && endWait < 340)
        {
            if (sys.Scene.Phase == EpitaphPhase.Victory && !capturedVictory && sys.Scene.Tick >= 30)
            {
                capturedVictory = true;
                Still($"champions_{tag}_victory");
            }
            endWait++;
            yield return 1;
        }

        for (int i = 0; i < 16; i++)
            yield return 1;

        int rewardAfter = ChampCountItem(rewardType, arenaFeet);
        bool wonBit = Conquest.Won(winBit);

        var leaks = ChampScanLeaks(
            npcTypes:
            [
                bossType,
                ModContent.NPCType<EpitaphChoirNode>(),
                ModContent.NPCType<EpitaphTombGate>(),
                ModContent.NPCType<ReanimationOrb>(),
                ModContent.NPCType<Scarab>()
            ],
            projTypes:
            [
                ModContent.ProjectileType<EpitaphResonanceWave>(),
                ModContent.ProjectileType<EpitaphGateBeam>(),
                ModContent.ProjectileType<ReaperSweep>(),
                ModContent.ProjectileType<HostileVolley>()
            ]);

        Checkpoint($"{tag}_telegraph_counter", sawTelegraph && sawBreach,
            $"telegraph={sawTelegraph} breach={sawBreach} counterActions={counterActions}");
        Checkpoint($"{tag}_transitions", sawStage2 && sawStage3,
            $"stage2={sawStage2} stage3={sawStage3} peakStage={peakStage} tombRevive={sawTombRevive}");
        Checkpoint($"{tag}_victory_bit", reachedVictory && wonBit,
            $"reachedVictory={reachedVictory} wonBefore={wonBefore} wonBit={wonBit}");
        Checkpoint($"{tag}_reward", rewardAfter > rewardBefore,
            $"rewardBefore={rewardBefore} rewardAfter={rewardAfter}");
        Checkpoint($"{tag}_no_actor_leaks",
            !sys.Active && !sys.IsBattle && !Conquest.Busy && leaks.NpcCount == 0 && leaks.ProjCount == 0 && leaks.BossCount == 0,
            $"active={sys.Active} busy={Conquest.Busy} leakNpcs={leaks.NpcCount} leakProjs={leaks.ProjCount} bossNpcs={leaks.BossCount}");

        Log($"{tag}_summary", new
        {
            arena = arena.ToString(),
            preStatus,
            postStatus = sys.Status(P, sendValue),
            introTicks = introWait,
            duelTicks,
            endWait,
            strikes,
            strikeHits,
            counterActions,
            sawTelegraph,
            sawBreach,
            sawStage2,
            sawStage3,
            sawTombRevive,
            reachedVictory,
            wonBit,
            rewardBefore,
            rewardAfter,
            leakNpcs = leaks.NpcCount,
            leakProjs = leaks.ProjCount,
            leakBosses = leaks.BossCount
        });
    }

    private IEnumerable<int> ChampWithdrawEpitaphFallback(EpitaphSystem sys, Vector2 arenaFeet)
    {
        float farX = arenaFeet.X + (arenaFeet.X < Main.maxTilesX * 8f ? 2100f : -2100f);
        farX = Math.Clamp(farX, 800f, Main.maxTilesX * 16f - 800f);
        Move(new Vector2(farX, arenaFeet.Y));
        for (int w = 0; w < 700 && sys.Active; w++)
            yield return 1;
        Move(arenaFeet);
    }

    // =========================================================================
    // Encounter 4 (5th): Broodheart (Channel 5) — Site(3) Underground Hive Heart
    // =========================================================================

    private IEnumerable<int> ChampRunBroodheart()
    {
        const string tag = "broodheart";
        var sys = BroodheartSystem.Instance;
        Vector2 hiveSite = Conquest.Site(BroodheartSystem.HiveSiteId);

        bool sitePresent = hiveSite != Vector2.Zero;
        Checkpoint($"{tag}_site3_present", sitePresent,
            sitePresent ? $"Site(3) at ({hiveSite.X:F0}, {hiveSite.Y:F0})" : "Conquest.Site(3) is absent; aborting Broodheart encounter");
        if (!sitePresent)
        {
            Log($"{tag}_abort", new { reason = "Site(3) absent" });
            yield break;
        }

        Move(hiveSite);
        ClearFoes();
        for (int i = 0; i < 15; i++)
            yield return 1;

        for (int w = 0; w < 60 && Conquest.Busy; w++)
            yield return 1;

        bool nearSite = Conquest.Near(P, BroodheartSystem.HiveSiteId);
        string preStatus = sys.Status(P, 0);
        int clearsBefore = sys.TotalClears;
        bool wonBefore = Conquest.Won(BroodheartSystem.VictoryBit);
        int glandType = ModContent.ItemType<BroodheartGland>();
        int glandBefore = ChampCountItem(glandType, hiveSite);

        Conquest.Send(BroodheartSystem.AssignedChannel, 0, 0);
        for (int i = 0; i < 3; i++)
            yield return 1;

        bool startedHatchery = sys.Active && sys.Stage == BroodheartStage.Hatchery
            && sys.TotalHatcheries >= 3 && sys.IsBattle && Conquest.Busy;
        Checkpoint($"{tag}_start_hatchery", startedHatchery,
            $"nearSite={nearSite} active={sys.Active} stage={sys.Stage} hatcheries={sys.TotalHatcheries} busy={Conquest.Busy}");
        if (!startedHatchery)
        {
            Log($"{tag}_abort", new { preStatus, nearSite, active = sys.Active, stage = sys.Stage, busy = Conquest.Busy });
            yield break;
        }

        // Stage 1: Interactive Hatcheries + Action 1 Thermal Cauterize
        for (int i = 0; i < 24 && sys.Active && sys.Stage == BroodheartStage.Hatchery; i++)
            yield return 1;
        Still($"champions_{tag}_hatchery");
        yield return 1;
        yield return 1;

        int incType = ModContent.NPCType<BroodheartIncubator>();
        int bossType = ModContent.NPCType<BroodheartMatriarch>();

        int incHpBefore = ChampSumNpcLife(incType);
        int infBefore = sys.Infection;
        Conquest.Send(BroodheartSystem.AssignedChannel, 1, 0);
        for (int i = 0; i < 5; i++)
            yield return 1;
        int incHpAfter = ChampSumNpcLife(incType);
        int infAfter = sys.Infection;
        bool cauterizeWorked = incHpAfter < incHpBefore || infAfter < infBefore;
        Checkpoint($"{tag}_cauterize_action", cauterizeWorked,
            $"incHp {incHpBefore}->{incHpAfter}, infection {infBefore}->{infAfter}");

        int hatcheryTicks = 0;
        int hatcheryStrikes = 0;
        while (sys.Active && sys.Stage == BroodheartStage.Hatchery && hatcheryTicks < 900)
        {
            if (P.DistanceSQ(hiveSite) > 120f * 120f)
                Move(hiveSite);

            NPC inc = ChampFindActiveNpc(incType);
            if (inc != null && hatcheryTicks % 6 == 0)
            {
                if (Strike(inc, 2000))
                    hatcheryStrikes++;
            }
            hatcheryTicks++;
            yield return 1;
        }

        // Stage 2: Staged Boss Intro (270 ticks standard)
        bool enteredIntro = sys.Active && sys.Stage == BroodheartStage.BossIntro;
        bool capturedIntro = false;
        int introWait = 0;
        Move(hiveSite);
        while (sys.Active && sys.Stage == BroodheartStage.BossIntro && introWait < 380)
        {
            if (!capturedIntro && sys.StageTick >= 100)
            {
                capturedIntro = true;
                Still($"champions_{tag}_intro");
            }
            introWait++;
            yield return 1;
        }

        NPC initialBoss = ChampGetNpcByIndex(sys.BossIndex, bossType);
        bool enteredFight = sys.Active && sys.Stage == BroodheartStage.BossFight && initialBoss != null;
        Checkpoint($"{tag}_intro_to_fight", enteredIntro && enteredFight,
            $"enteredIntro={enteredIntro} introTicks={introWait} stage={sys.Stage} bossIdx={sys.BossIndex} bossFound={initialBoss != null}");

        if (!enteredFight)
        {
            if (sys.Active && sys.Stage is not (BroodheartStage.Won or BroodheartStage.Lost))
            {
                Conquest.Send(BroodheartSystem.AssignedChannel, 2, 0);
                for (int w = 0; w < 240 && sys.Active; w++)
                    yield return 1;
            }
            yield break;
        }

        // Stage 3: 3-Phase Matriarch Fight, Telegraphs, Synaptic Overgrowth Counterplay & Backlash
        bool sawPhase2 = false;
        bool capturedPhase2 = false;
        bool sawPhase3 = false;
        bool capturedPhase3 = false;
        bool sawTelegraph = false;
        bool sawSiphon = false;
        bool capturedSiphon = false;
        bool sentSiphonCauterize = false;
        bool sawBacklash = false;
        bool capturedBacklash = false;
        int phase2StillDelay = 0;
        int phase3StillDelay = 0;
        int siphonStillDelay = 0;
        int backlashStillDelay = 0;
        int phase2HoldTicks = 0;
        int fightTicks = 0;
        int bossStrikes = 0;
        int bossHits = 0;
        int siphonStrikes = 0;
        int peakPhase = sys.BossPhase;

        int lashProjType = ModContent.ProjectileType<BroodheartLashProj>();
        int sporeProjType = ModContent.ProjectileType<BroodheartSporeProj>();

        while (sys.Active && sys.Stage == BroodheartStage.BossFight && fightTicks < 3200)
        {
            if (P.DistanceSQ(hiveSite) > 120f * 120f)
                Move(hiveSite);

            NPC boss = ChampGetNpcByIndex(sys.BossIndex, bossType);
            if (sys.BossPhase > peakPhase) peakPhase = sys.BossPhase;

            if (!sawTelegraph && (ChampHasProjectile(lashProjType) || ChampHasProjectile(sporeProjType)))
            {
                sawTelegraph = true;
                Still($"champions_{tag}_telegraph");
            }

            if (sys.BossPhase >= 1 && !sawPhase2)
            {
                sawPhase2 = true;
                phase2StillDelay = 4;
            }
            if (sawPhase2 && !capturedPhase2 && --phase2StillDelay <= 0)
            {
                capturedPhase2 = true;
                Still($"champions_{tag}_phase2");
            }

            if (sys.BossPhase >= 2 && !sawPhase3)
            {
                sawPhase3 = true;
                phase3StillDelay = 4;
            }
            if (sawPhase3 && !capturedPhase3 && --phase3StillDelay <= 0)
            {
                capturedPhase3 = true;
                Still($"champions_{tag}_phase3");
            }

            if (sys.SiphonNodeIndex >= 0)
            {
                if (!sawSiphon)
                {
                    sawSiphon = true;
                    siphonStillDelay = 4;
                    sentSiphonCauterize = false;
                }
                if (!capturedSiphon && --siphonStillDelay <= 0)
                {
                    capturedSiphon = true;
                    Still($"champions_{tag}_siphon");
                }

                NPC siphonNode = ChampGetNpcByIndex(sys.SiphonNodeIndex, incType);
                if (siphonNode != null && capturedSiphon)
                {
                    if (!sentSiphonCauterize)
                    {
                        sentSiphonCauterize = true;
                        Conquest.Send(BroodheartSystem.AssignedChannel, 1, 0);
                    }
                    else if (fightTicks % 4 == 0)
                    {
                        if (Strike(siphonNode, 2000))
                            siphonStrikes++;
                    }
                }
            }
            else if (sys.BossExposedTicks > 0)
            {
                if (!sawBacklash)
                {
                    sawBacklash = true;
                    backlashStillDelay = 4;
                }
                if (!capturedBacklash && --backlashStillDelay <= 0)
                {
                    capturedBacklash = true;
                    Still($"champions_{tag}_backlash");
                }
                else if (capturedBacklash && boss != null && !boss.dontTakeDamage && fightTicks % 8 == 0)
                {
                    if (!sawPhase2 && boss.life <= (int)(boss.lifeMax * 0.64f))
                    {
                        // Wait one tick for Phase 2 promotion
                    }
                    else if (sawPhase2 && !sawPhase3 && boss.life <= (int)(boss.lifeMax * 0.29f))
                    {
                        // Wait one tick for Phase 3 promotion
                    }
                    else
                    {
                        int dmg = !sawPhase2
                            ? ChampCappedDamage(boss, 0.48f, boss.lifeMax / 9, 700, 1600, 3.6f)
                            : !sawPhase3
                                ? ChampCappedDamage(boss, 0.16f, boss.lifeMax / 10, 600, 1500, 3.6f)
                                : Math.Clamp(boss.lifeMax / 5, 1500, 3500);
                        if (dmg > 0)
                        {
                            bossStrikes++;
                            if (Strike(boss, dmg)) bossHits++;
                        }
                    }
                }
            }
            else if (boss != null && !boss.dontTakeDamage)
            {
                if (!sawPhase2)
                {
                    if (boss.life > (int)(boss.lifeMax * 0.64f) && fightTicks % 10 == 0)
                    {
                        int dmg = ChampCappedDamage(boss, 0.48f, boss.lifeMax / 9, 700, 1600);
                        if (dmg > 0)
                        {
                            bossStrikes++;
                            if (Strike(boss, dmg)) bossHits++;
                        }
                    }
                }
                else if (!sawBacklash && phase2HoldTicks < 900)
                {
                    // Hold fire in Phase 2 so Matriarch cycles to Move 3 (Synaptic Overgrowth siphon)
                    phase2HoldTicks++;
                }
                else if (!sawPhase3)
                {
                    if (boss.life > (int)(boss.lifeMax * 0.29f) && fightTicks % 10 == 0)
                    {
                        int dmg = ChampCappedDamage(boss, 0.16f, boss.lifeMax / 10, 600, 1500);
                        if (dmg > 0)
                        {
                            bossStrikes++;
                            if (Strike(boss, dmg)) bossHits++;
                        }
                    }
                }
                else if (fightTicks % 7 == 0)
                {
                    int dmg = Math.Clamp(boss.lifeMax / 5, 1500, 3500);
                    bossStrikes++;
                    if (Strike(boss, dmg)) bossHits++;
                }
            }

            fightTicks++;
            yield return 1;
        }

        // Fail-safe tactical withdrawal if timed out
        if (sys.Active && sys.Stage == BroodheartStage.BossFight)
        {
            Conquest.Send(BroodheartSystem.AssignedChannel, 2, 0);
            for (int i = 0; i < 3; i++)
                yield return 1;
        }

        // Stage 4: Authored 2.5s BossDefeat collapse -> Won -> full Idle departure
        bool sawCollapse = false;
        bool capturedCollapse = false;
        bool reachedWon = false;
        bool capturedWon = false;
        int endWait = 0;
        while (sys.Active && endWait < 480)
        {
            if (sys.Stage == BroodheartStage.BossDefeat)
            {
                sawCollapse = true;
                if (!capturedCollapse && sys.StageTick >= 35)
                {
                    capturedCollapse = true;
                    Still($"champions_{tag}_collapse");
                }
            }
            else if (sys.Stage == BroodheartStage.Won)
            {
                reachedWon = true;
                if (!capturedWon && sys.StageTick >= 15)
                {
                    capturedWon = true;
                    Still($"champions_{tag}_won");
                }
            }
            endWait++;
            yield return 1;
        }

        for (int i = 0; i < 16; i++)
            yield return 1;

        int glandAfter = ChampCountItem(glandType, hiveSite);
        bool wonBit = Conquest.Won(BroodheartSystem.VictoryBit);

        // Strict leak scan inside Site(3) before departing
        var leaksInSite = ChampScanLeaks(
            npcTypes:
            [
                bossType,
                incType,
                ModContent.NPCType<TyranidHormagaunt>(),
                ModContent.NPCType<Termagant>(),
                ModContent.NPCType<TyranidWarrior>()
            ],
            projTypes:
            [
                sporeProjType,
                lashProjType,
                ModContent.ProjectileType<BroodheartAcidPoolProj>(),
                ModContent.ProjectileType<HostileVolley>()
            ]);

        // Also depart Site(3) cleanly if an OpenField surface anchor exists
        Vector2 departPos = OpenField();
        if (departPos != Vector2.Zero)
        {
            Move(departPos);
            for (int i = 0; i < 10; i++)
                yield return 1;
        }

        var leaksAfterDepart = ChampScanLeaks(
            npcTypes: [bossType, incType],
            projTypes: [sporeProjType, lashProjType, ModContent.ProjectileType<BroodheartAcidPoolProj>()]);

        Checkpoint($"{tag}_transitions", sawPhase2 && sawPhase3 && sawCollapse,
            $"phase2={sawPhase2} phase3={sawPhase3} collapse={sawCollapse} peakPhase={peakPhase}");
        Checkpoint($"{tag}_telegraph_counter", (sawTelegraph || sawSiphon) && sawSiphon && sawBacklash,
            $"telegraph={sawTelegraph} siphon={sawSiphon} backlash={sawBacklash} siphonStrikes={siphonStrikes}");
        Checkpoint($"{tag}_victory_bit", reachedWon && wonBit && sys.TotalClears > clearsBefore,
            $"reachedWon={reachedWon} wonBefore={wonBefore} wonBit={wonBit} clears {clearsBefore}->{sys.TotalClears}");
        Checkpoint($"{tag}_reward", glandAfter > glandBefore || (wonBefore && glandAfter > 0),
            $"glandBefore={glandBefore} glandAfter={glandAfter} mastery={BroodheartSystem.MasteryTier}");
        Checkpoint($"{tag}_no_actor_leaks",
            !sys.Active && !sys.IsBattle && !Conquest.Busy
            && leaksInSite.NpcCount == 0 && leaksInSite.ProjCount == 0 && leaksInSite.BossCount == 0
            && leaksAfterDepart.NpcCount == 0 && leaksAfterDepart.ProjCount == 0 && leaksAfterDepart.BossCount == 0,
            $"active={sys.Active} busy={Conquest.Busy} siteNpcs={leaksInSite.NpcCount} siteProjs={leaksInSite.ProjCount} siteBosses={leaksInSite.BossCount} departNpcs={leaksAfterDepart.NpcCount} departProjs={leaksAfterDepart.ProjCount}");

        Log($"{tag}_summary", new
        {
            preStatus,
            postStatus = sys.Status(P, 0),
            hatcheryTicks,
            hatcheryStrikes,
            introTicks = introWait,
            fightTicks,
            endWait,
            bossStrikes,
            bossHits,
            siphonStrikes,
            sawPhase2,
            sawPhase3,
            sawTelegraph,
            sawSiphon,
            sawBacklash,
            sawCollapse,
            reachedWon,
            wonBit,
            clearsBefore,
            clearsAfter = sys.TotalClears,
            glandBefore,
            glandAfter,
            siteLeakNpcs = leaksInSite.NpcCount,
            siteLeakProjs = leaksInSite.ProjCount,
            departLeakNpcs = leaksAfterDepart.NpcCount,
            departLeakProjs = leaksAfterDepart.ProjCount
        });
    }

    // =========================================================================
    // Private Prefixed Helpers (Public Terraria / tModLoader APIs Only)
    // =========================================================================

    private readonly record struct ChampLeakReport(int NpcCount, int ProjCount, int BossCount);

    private static NPC ChampGetNpcByIndex(int index, int expectedType)
    {
        if ((uint)index >= Main.maxNPCs) return null;
        NPC n = Main.npc[index];
        return n.active && n.type == expectedType ? n : null;
    }

    private static NPC ChampFindActiveNpc(int npcType)
    {
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == npcType)
                return n;
        return null;
    }

    private static int ChampSumNpcLife(int npcType)
    {
        int sum = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == npcType)
                sum += Math.Max(0, n.life);
        return sum;
    }

    private static bool ChampHasProjectile(int projType)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.type == projType)
                return true;
        return false;
    }

    /// <summary>
    /// Computes a strike damage value capped so a single hit (even a crit or breach-amplified hit)
    /// does not skip past an intermediate HP phase threshold.
    /// </summary>
    private static int ChampCappedDamage(NPC boss, float floorFraction, int desired, int minDmg, int maxDmg, float multiplierMargin = 2.2f)
    {
        if (boss == null || !boss.active || boss.lifeMax <= 0) return 0;
        int floorLife = (int)(boss.lifeMax * floorFraction);
        int headroom = boss.life - floorLife;
        if (headroom <= 1) return 0;
        int safeCap = Math.Max(1, (int)(headroom / multiplierMargin));
        return Math.Min(Math.Clamp(desired, minDmg, maxDmg), safeCap);
    }

    private int ChampCountItem(int itemType, Vector2 nearCenter)
    {
        if (itemType <= 0) return 0;
        int total = 0;

        for (int i = 0; i < P.inventory.Length; i++)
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

        // Also count freshly spawned reward drops not yet vacuumed into inventory
        const float radiusSq = 600f * 600f;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it is { active: true } && it.type == itemType
                && (it.Center.DistanceSQ(P.Center) <= radiusSq || it.Center.DistanceSQ(nearCenter) <= radiusSq))
            {
                total += it.stack;
            }
        }
        return total;
    }

    private static ChampLeakReport ChampScanLeaks(int[] npcTypes, int[] projTypes)
    {
        int npcs = 0;
        int bosses = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.boss) bosses++;
            for (int i = 0; i < npcTypes.Length; i++)
            {
                if (n.type == npcTypes[i])
                {
                    npcs++;
                    break;
                }
            }
        }

        int projs = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            for (int i = 0; i < projTypes.Length; i++)
            {
                if (p.type == projTypes[i])
                {
                    projs++;
                    break;
                }
            }
        }

        return new ChampLeakReport(npcs, projs, bosses);
    }
}
