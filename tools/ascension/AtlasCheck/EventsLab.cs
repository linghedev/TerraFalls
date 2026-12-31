using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Necrons;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace AtlasCheck;

public sealed partial class Check : ModSystem
{
    private const int EventsLab_TotalEncounters = 7;
    private const int EventsLab_PortentsChannel = 10;
    private const int EventsLab_OutridersChannel = 11;

    private const int EventsLab_BitBloodMoon = 12;
    private const int EventsLab_BitDungeonRuin = 13;
    private const int EventsLab_BitJungleHive = 14;
    private const int EventsLab_BitBossEscalation = 15;

    private const int EventsLab_PortentsCooldownBudget = 2200;
    private const int EventsLab_OutridersCooldownBudget = 900;

    /// <summary>
    /// Live integration suite covering all 4 Portents (Channel 10, indices 0..3, win bits 12..15)
    /// and all 3 Outriders faction warfare events (Channel 11, indices 4..6, win bits 23..25).
    /// Respects Offset/Limit bounds [start, end) over indices 0..6.
    /// Uses real public Conquest/Expedition APIs and declares every disposable SP fixture used.
    /// </summary>
    private IEnumerable<int> TestEvents()
    {
        int start = Math.Max(0, Offset);
        int end = Limit > 0 ? Math.Min(EventsLab_TotalEncounters, start + Limit) : EventsLab_TotalEncounters;

        Vector2 field = OpenField();
        PortentsSystem portents = Conquest.Module(EventsLab_PortentsChannel) as PortentsSystem;
        OutridersSystem outriders = Conquest.Module(EventsLab_OutridersChannel) as OutridersSystem;
        PortentsServerConfig portentsConfig = ModContent.GetInstance<PortentsServerConfig>();
        bool portentsEnabled = portentsConfig == null || portentsConfig.EnableWorldPortents;
        bool portentsAutoTrigger = portentsConfig == null || portentsConfig.AutoTriggerWhenArmed;

        Log("events_lab_start", new
        {
            mode = Mode ?? "",
            offset = Offset,
            limit = Limit,
            start,
            end,
            netMode = Main.netMode,
            clean = Conquest.Clean(P),
            busy = Conquest.Busy,
            fieldX = MathF.Round(field.X, 1),
            fieldY = MathF.Round(field.Y, 1),
            portentsWired = portents != null,
            outridersWired = outriders != null,
            portentsEnabled,
            portentsAutoTrigger,
            initialArmedMask = portents?.ArmedMask ?? 0,
            initialPortentsPhase = portents?.Phase.ToString() ?? "None",
            initialOutridersPhase = outriders?.Phase.ToString() ?? "None",
            initialDayTime = Main.dayTime,
            initialBloodMoon = Main.bloodMoon,
            declaredFixtures = "Disposable SP only: time/BloodMoon for Portent 0 & 3; boss prereq flags (downedBoss1/downedBoss3/downedQueenBee) if unset; real spawned EyeofCthulhu for Portent 3 War Charge; real Dungeon/Jungle search with SP zone fallback if biome absent",
            harnessAids = "parent probe invulnerability, HP/mana restore, Move, Strike, ClearFoes, natural spawn suppression"
        });

        bool envReady = Conquest.Clean(P)
            && field != Vector2.Zero
            && portents != null
            && outriders != null
            && portentsEnabled;

        Checkpoint("events_env_ready", envReady,
            envReady
                ? $"Clean SP ready at OpenField=({field.X:0},{field.Y:0}), Ch10+Ch11 wired, EnableWorldPortents=true"
                : $"clean={Conquest.Clean(P)} field={field} ch10={portents != null} ch11={outriders != null} portentsEnabled={portentsEnabled}");

        if (!envReady)
            yield break;

        if (start >= end)
        {
            Log("events_lab_empty_slice", new { offset = Offset, limit = Limit, total = EventsLab_TotalEncounters });
            yield break;
        }

        if (start == 0)
        {
            bool defaultOptOut = portents.ArmedMask == 0 && portents.Phase == PortentsPhase.Idle;
            Checkpoint("events_portents_default_optout", defaultOptOut,
                $"initialArmedMask={portents.ArmedMask} initialPhase={portents.Phase}");
        }

        Move(field);
        ClearFoes();
        for (int i = 0; i < 6; i++) yield return 1;

        foreach (int w in EventsLab_WaitNotBusy(180))
            yield return w;

        for (int idx = start; idx < end; idx++)
        {
            Move(field);
            ClearFoes();
            for (int i = 0; i < 4; i++) yield return 1;

            IEnumerable<int> routine = idx switch
            {
                0 => EventsLab_RunPortentBloodMoon(portents, field),
                1 => EventsLab_RunPortentDungeon(portents, field),
                2 => EventsLab_RunPortentJungle(portents, field),
                3 => EventsLab_RunPortentBossEscalation(portents, field),
                4 => EventsLab_RunOutridersOrc(outriders, field),
                5 => EventsLab_RunOutridersAzure(outriders, field),
                6 => EventsLab_RunOutridersMachine(outriders, field),
                _ => Array.Empty<int>()
            };

            foreach (int w in routine)
                yield return w;
        }

        // Clean post-suite restoration in disposable SP world
        if (portents.ArmedMask != 0)
        {
            Conquest.Send(EventsLab_PortentsChannel, 1, 4);
            for (int i = 0; i < 6; i++) yield return 1;
        }

        EventsLab_RestoreClearDaytime();
        Move(field);
        ClearFoes();
        foreach (int w in EventsLab_WaitNotBusy(240))
            yield return w;

        bool suiteClean = !Conquest.Busy
            && !Conquest.NewBattle
            && portents.Phase == PortentsPhase.Idle
            && portents.ArmedMask == 0
            && !outriders.Active
            && outriders.Phase == OutridersPhase.Idle;

        Checkpoint("events_suite_clean_exit", suiteClean,
            $"busy={Conquest.Busy} newBattle={Conquest.NewBattle} portents={portents.Phase}/armed={portents.ArmedMask} outriders={outriders.Phase}/active={outriders.Active}");

        Log("events_lab_complete", new
        {
            tick = Tick,
            start,
            end,
            wonBits = new
            {
                portentBloodMoon = Conquest.Won(EventsLab_BitBloodMoon),
                portentDungeonRuin = Conquest.Won(EventsLab_BitDungeonRuin),
                portentJungleHive = Conquest.Won(EventsLab_BitJungleHive),
                portentBossEscalation = Conquest.Won(EventsLab_BitBossEscalation),
                outridersOrc = Conquest.Won(OutridersSystem.WinBitOrc),
                outridersAzure = Conquest.Won(OutridersSystem.WinBitAzure),
                outridersMachine = Conquest.Won(OutridersSystem.WinBitMachine)
            },
            portentsEscalationLevel = portents.EscalationLevel,
            portentsEscalationClears = portents.EscalationClears,
            busy = Conquest.Busy,
            newBattle = Conquest.NewBattle,
            clean = Conquest.Clean(P)
        });
    }

    // =========================================================================
    // Index 0: Portent 0 - Blood Moon Contamination (Ch 10, Value 0, Bit 12)
    // =========================================================================

    private IEnumerable<int> EventsLab_RunPortentBloodMoon(PortentsSystem portents, Vector2 field)
    {
        const string tag = "p0_bloodmoon";
        const int kindVal = (int)PortentsKind.BloodMoon;

        foreach (int w in EventsLab_WaitPortentsReady(portents, EventsLab_PortentsCooldownBudget))
            yield return w;

        bool progFixtureApplied = false;
        if (!(NPC.downedBoss1 || NPC.downedBoss2 || NPC.downedSlimeKing || Main.hardMode))
        {
            NPC.downedBoss1 = true;
            progFixtureApplied = true;
        }

        // Disposable SP fixture: vanilla Blood Moon night on surface
        Main.dayTime = false;
        Main.time = 3600.0;
        Main.bloodMoon = true;

        Move(field);
        ClearFoes();
        for (int i = 0; i < 6; i++) yield return 1;

        Log("events_p0_fixture", new
        {
            progFixtureApplied,
            downedBoss1 = NPC.downedBoss1,
            dayTime = Main.dayTime,
            time = Main.time,
            bloodMoon = Main.bloodMoon,
            zoneOverworld = P.ZoneOverworldHeight,
            cooldown = portents.Cooldown
        });

        long tileHashBefore = EventsLab_SampleTileHash(field, 18);

        Conquest.Send(EventsLab_PortentsChannel, 0, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        bool setupOk = portents.IsArmed(PortentsKind.BloodMoon)
            && P.ZoneOverworldHeight
            && Main.bloodMoon
            && !Main.dayTime
            && portents.Cooldown <= 0
            && !Conquest.Busy;

        Checkpoint($"events_{tag}_setup", setupOk,
            $"armed={portents.IsArmed(PortentsKind.BloodMoon)} surface={P.ZoneOverworldHeight} bloodMoon={Main.bloodMoon} night={!Main.dayTime} cd={portents.Cooldown} busy={Conquest.Busy}");

        if (!setupOk)
        {
            EventsLab_RestoreClearDaytime();
            yield break;
        }

        // Engage via real Channel 10 Action 3
        for (int attempt = 0; attempt < 3 && portents.Phase != PortentsPhase.Active; attempt++)
        {
            Conquest.Send(EventsLab_PortentsChannel, 3, kindVal);
            for (int w = 0; w < 8 && portents.Phase != PortentsPhase.Active; w++)
                yield return 1;
        }

        bool started = portents.Phase == PortentsPhase.Active
            && portents.ActiveKind == kindVal
            && portents.IsBattle
            && Conquest.Busy
            && portents.ActiveAnomaly != null;

        Checkpoint($"events_{tag}_started", started,
            $"phase={portents.Phase} kind={portents.ActiveKind} isBattle={portents.IsBattle} anomaly={portents.ActiveAnomaly != null} nodes={portents.LiveNodeCount()} status='{Conquest.Status(EventsLab_PortentsChannel, P, kindVal)}'");

        if (!started)
        {
            EventsLab_AbortPortent(portents);
            EventsLab_RestoreClearDaytime();
            yield break;
        }

        Still("events_p0_bloodmoon_start");

        int nodeType = ModContent.NPCType<PortentsNodeNpc>();
        bool sawShielded = portents.IsAnomalyShielded();
        bool sawExpose = false;
        bool sawUnshielded = false;
        bool sawPressureCleansed = false;
        bool shotExposed = false;
        bool didPhase2ProbeHit = false;
        int phase2WaitTicks = 0;
        int maxPressure = portents.Pressure;
        int prevPressure = portents.Pressure;
        int nodesShattered = 0;
        int strikeCd = 0;
        bool timedOut = false;

        // Allow ~65 ticks of live Blood Moon pressure buildup before shattering first Blood Vial
        for (int elapsed = 0; elapsed < 3600; elapsed++)
        {
            if (!portents.IsBattle || portents.Phase != PortentsPhase.Active)
                break;

            // Keep disposable SP Blood Moon night from expiring mid-test
            if (Main.time > 28000.0)
                Main.time = 6000.0;

            if (portents.IsAnomalyShielded()) sawShielded = true;
            if (portents.ExposeTicks > 0) sawExpose = true;
            if (!portents.IsAnomalyShielded()) sawUnshielded = true;
            if (portents.Pressure > maxPressure) maxPressure = portents.Pressure;
            if (portents.Pressure < prevPressure) sawPressureCleansed = true;
            prevPressure = portents.Pressure;

            if (strikeCd > 0) strikeCd--;
            if (phase2WaitTicks > 0) phase2WaitTicks--;

            if (elapsed < 65 && portents.Pressure == 0 && portents.LiveNodeCount() > 0)
            {
                yield return 1;
                continue;
            }

            if (strikeCd == 0)
            {
                NPC node = EventsLab_FindNearestNpcOfType(nodeType, portents.Anchor, 1800f);
                if (node != null)
                {
                    EventsLab_MoveSafeNear(node.Bottom, field);
                    if (node.immune[P.whoAmI] <= 0)
                    {
                        bool aliveBefore = node.active && node.life > 0;
                        if (Strike(node, 4000))
                        {
                            strikeCd = 6;
                            if (aliveBefore && (!node.active || node.life <= 0))
                                nodesShattered++;
                        }
                    }
                }
                else if (phase2WaitTicks == 0)
                {
                    NPC anomaly = portents.ActiveAnomaly;
                    if (anomaly != null)
                    {
                        if (!shotExposed && !portents.IsAnomalyShielded())
                        {
                            shotExposed = true;
                            Still("events_p0_bloodmoon_exposed");
                        }

                        EventsLab_MoveSafeNear(new Vector2(anomaly.Center.X, field.Y), field);
                        if (anomaly.immune[P.whoAmI] <= 0)
                        {
                            int dmg = 4000;
                            if (!didPhase2ProbeHit && anomaly.life > 600)
                            {
                                // Push across the 55% HP Phase 2 threshold without one-shotting so regrowth Blood Vials can be exercised
                                dmg = Math.Clamp((int)(anomaly.lifeMax * 0.42f), 500, anomaly.life - 250);
                                didPhase2ProbeHit = true;
                                phase2WaitTicks = 12;
                            }
                            if (Strike(anomaly, dmg))
                                strikeCd = 8;
                        }
                    }
                }
            }

            yield return 1;
            if (elapsed == 3599 && portents.IsBattle)
                timedOut = true;
        }

        if (timedOut)
        {
            Still("events_p0_bloodmoon_timeout");
            Checkpoint($"events_{tag}_counterplay", false,
                $"Timed out after 3600 ticks: phase={portents.Phase} anomalyHp={portents.ActiveAnomaly?.life ?? -1} nodes={portents.LiveNodeCount()} pressure={portents.Pressure}");
            EventsLab_AbortPortent(portents);
            foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
                yield return w;
            Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
            for (int i = 0; i < 4; i++) yield return 1;
            EventsLab_RestoreClearDaytime();
            yield break;
        }

        bool counterplayOk = sawShielded && nodesShattered >= 2 && sawExpose && sawUnshielded;
        Checkpoint($"events_{tag}_counterplay", counterplayOk,
            $"sawShielded={sawShielded} nodesShattered={nodesShattered} sawExpose={sawExpose} sawUnshielded={sawUnshielded} maxPressure={maxPressure} pressureCleansed={sawPressureCleansed}");

        int relicType = ModContent.ItemType<PortentsBloodCharm>();
        bool hasRelic = false;
        foreach (int w in EventsLab_CollectItemWait(relicType, field, 30, found => hasRelic = found))
            yield return w;

        // Verify Blood Moon passive ward buff activates while still in Blood Moon night
        int wardBuff = ModContent.BuffType<PortentsBloodWardBuff>();
        bool hasWardBuff = false;
        for (int w = 0; w < 45; w++)
        {
            if (P.HasBuff(wardBuff)) { hasWardBuff = true; break; }
            yield return 1;
        }

        bool wonOk = Conquest.Won(EventsLab_BitBloodMoon)
            && portents.IsWon(PortentsKind.BloodMoon)
            && hasRelic;

        Checkpoint($"events_{tag}_won", wonOk,
            $"wonBit12={Conquest.Won(EventsLab_BitBloodMoon)} isWon={portents.IsWon(PortentsKind.BloodMoon)} relic={hasRelic} wardBuff={hasWardBuff}");

        foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
            yield return w;

        long tileHashAfter = EventsLab_SampleTileHash(field, 18);
        int remAnomalies = EventsLab_CountNpcsOfType(ModContent.NPCType<PortentsAnomalyNpc>());
        int remNodes = EventsLab_CountNpcsOfType(nodeType);
        int remHazards = EventsLab_CountProjectilesOfType(ModContent.ProjectileType<PortentsHazardProj>());

        Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        EventsLab_RestoreClearDaytime();

        bool cleanExit = portents.Phase == PortentsPhase.Idle
            && !portents.IsBattle
            && !Conquest.Busy
            && !portents.IsArmed(PortentsKind.BloodMoon)
            && remAnomalies == 0
            && remNodes == 0
            && portents.LiveRaiderCount() == 0
            && remHazards == 0
            && tileHashBefore == tileHashAfter;

        Checkpoint($"events_{tag}_clean_exit", cleanExit,
            $"phase={portents.Phase} busy={Conquest.Busy} armed={portents.IsArmed(PortentsKind.BloodMoon)} remA={remAnomalies} remN={remNodes} remR={portents.LiveRaiderCount()} remH={remHazards} tilesIntact={tileHashBefore == tileHashAfter}");
    }

    // =========================================================================
    // Index 1: Portent 1 - Dungeon Spatial Ruins (Ch 10, Value 1, Bit 13)
    // =========================================================================

    private IEnumerable<int> EventsLab_RunPortentDungeon(PortentsSystem portents, Vector2 field)
    {
        const string tag = "p1_dungeon";
        const int kindVal = (int)PortentsKind.DungeonRuin;

        foreach (int w in EventsLab_WaitPortentsReady(portents, EventsLab_PortentsCooldownBudget))
            yield return w;

        // Set downedBoss3 BEFORE entering Dungeon so Dungeon Guardians never spawn
        bool progFixtureApplied = false;
        if (!NPC.downedBoss3)
        {
            NPC.downedBoss3 = true;
            progFixtureApplied = true;
        }

        Vector2 arenaFeet = field;
        bool biomeFixtureFallback = true;
        List<Vector2> candidates = EventsLab_FindRealDungeonSpots(6);
        foreach (Vector2 cand in candidates)
        {
            Move(cand);
            ClearFoes();
            for (int w = 0; w < 10; w++)
            {
                if (P.ZoneDungeon) break;
                yield return 1;
            }
            if (P.ZoneDungeon)
            {
                arenaFeet = cand;
                biomeFixtureFallback = false;
                break;
            }
        }

        if (biomeFixtureFallback)
        {
            Move(field);
            ClearFoes();
            for (int w = 0; w < 4; w++) yield return 1;
        }

        Log("events_p1_fixture", new
        {
            progFixtureApplied,
            downedBoss3 = NPC.downedBoss3,
            candidatesFound = candidates.Count,
            biomeFixtureFallback,
            arenaX = MathF.Round(arenaFeet.X, 1),
            arenaY = MathF.Round(arenaFeet.Y, 1),
            zoneDungeon = P.ZoneDungeon,
            dungeonX = Main.dungeonX,
            dungeonY = Main.dungeonY
        });

        long tileHashBefore = EventsLab_SampleTileHash(arenaFeet, 18);

        Conquest.Send(EventsLab_PortentsChannel, 0, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        bool setupOk = portents.IsArmed(PortentsKind.DungeonRuin)
            && NPC.downedBoss3
            && (P.ZoneDungeon || biomeFixtureFallback)
            && portents.Cooldown <= 0
            && !Conquest.Busy;

        Checkpoint($"events_{tag}_setup", setupOk,
            $"armed={portents.IsArmed(PortentsKind.DungeonRuin)} downedBoss3={NPC.downedBoss3} zoneDungeon={P.ZoneDungeon} biomeFallback={biomeFixtureFallback} cd={portents.Cooldown} busy={Conquest.Busy}");

        if (!setupOk)
        {
            Move(field);
            yield break;
        }

        for (int attempt = 0; attempt < 3 && portents.Phase != PortentsPhase.Active; attempt++)
        {
            if (biomeFixtureFallback)
                P.ZoneDungeon = true;
            Conquest.Send(EventsLab_PortentsChannel, 3, kindVal);
            for (int w = 0; w < 8 && portents.Phase != PortentsPhase.Active; w++)
                yield return 1;
        }

        bool started = portents.Phase == PortentsPhase.Active
            && portents.ActiveKind == kindVal
            && portents.IsBattle
            && Conquest.Busy
            && portents.ActiveAnomaly != null;

        Checkpoint($"events_{tag}_started", started,
            $"phase={portents.Phase} kind={portents.ActiveKind} isBattle={portents.IsBattle} anomaly={portents.ActiveAnomaly != null} nodes={portents.LiveNodeCount()} status='{Conquest.Status(EventsLab_PortentsChannel, P, kindVal)}'");

        if (!started)
        {
            EventsLab_AbortPortent(portents);
            Move(field);
            yield break;
        }

        Still("events_p1_dungeon_start");

        int nodeType = ModContent.NPCType<PortentsNodeNpc>();
        int hazardType = ModContent.ProjectileType<PortentsHazardProj>();
        int surgeBuff = ModContent.BuffType<PortentsSurgeBuff>();

        bool sawShielded = portents.IsAnomalyShielded();
        bool sawExpose = false;
        bool sawUnshielded = false;
        bool sawShockDamage = false;
        bool sawSurgeRing = false;
        bool sawSurgeBuff = false;
        bool shotSurge = false;
        int nodesShattered = 0;
        int ringSeekTicks = 0;
        int strikeCd = 0;
        bool timedOut = false;

        for (int elapsed = 0; elapsed < 3600; elapsed++)
        {
            if (!portents.IsBattle || portents.Phase != PortentsPhase.Active)
                break;

            if (portents.IsAnomalyShielded()) sawShielded = true;
            if (portents.ExposeTicks > 0) sawExpose = true;
            if (!portents.IsAnomalyShielded()) sawUnshielded = true;
            if (P.HasBuff(surgeBuff))
            {
                sawSurgeBuff = true;
                if (!shotSurge)
                {
                    shotSurge = true;
                    Still("events_p1_dungeon_surge");
                }
            }

            if (strikeCd > 0) strikeCd--;

            // Step into any spawned Stabilizer Ring (PortentsHazardProj mode 4) to earn PortentsSurgeBuff
            // The first buff and ring can arrive during the same tick.
            if (!sawSurgeRing || (!sawSurgeBuff && ringSeekTicks < 45))
            {
                Projectile ring = EventsLab_FindPortentSurgeRing(hazardType, portents.Anchor);
                if (ring != null)
                {
                    sawSurgeRing = true;
                    ringSeekTicks++;
                    EventsLab_MoveSafeNear(ring.Center + new Vector2(0f, P.height * 0.5f), arenaFeet);
                    yield return 1;
                    continue;
                }
            }

            if (strikeCd == 0)
            {
                NPC node = EventsLab_FindNearestNpcOfType(nodeType, portents.Anchor, 1800f);
                if (node != null)
                {
                    EventsLab_MoveSafeNear(node.Bottom, arenaFeet);
                    if (node.immune[P.whoAmI] <= 0)
                    {
                        int anomalyHpBefore = portents.ActiveAnomaly?.life ?? 0;
                        bool aliveBefore = node.active && node.life > 0;
                        if (Strike(node, 4000))
                        {
                            strikeCd = 6;
                            if (aliveBefore && (!node.active || node.life <= 0))
                            {
                                nodesShattered++;
                                int anomalyHpAfter = portents.ActiveAnomaly?.life ?? 0;
                                if (anomalyHpBefore > 0 && anomalyHpAfter < anomalyHpBefore)
                                    sawShockDamage = true;
                            }
                        }
                    }
                }
                else
                {
                    NPC anomaly = portents.ActiveAnomaly;
                    if (anomaly != null && anomaly.immune[P.whoAmI] <= 0)
                    {
                        EventsLab_MoveSafeNear(arenaFeet, arenaFeet);
                        if (Strike(anomaly, 4000))
                            strikeCd = 8;
                    }
                }
            }

            yield return 1;
            if (elapsed == 3599 && portents.IsBattle)
                timedOut = true;
        }

        if (timedOut)
        {
            Still("events_p1_dungeon_timeout");
            Checkpoint($"events_{tag}_counterplay", false,
                $"Timed out after 3600 ticks: phase={portents.Phase} anomalyHp={portents.ActiveAnomaly?.life ?? -1} nodes={portents.LiveNodeCount()}");
            EventsLab_AbortPortent(portents);
            foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
                yield return w;
            Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
            for (int i = 0; i < 4; i++) yield return 1;
            Move(field);
            yield break;
        }

        bool counterplayOk = sawShielded && nodesShattered >= 1 && sawExpose && sawShockDamage && sawSurgeRing && sawSurgeBuff;
        Checkpoint($"events_{tag}_counterplay", counterplayOk,
            $"sawShielded={sawShielded} nodesShattered={nodesShattered} sawExpose={sawExpose} sawUnshielded={sawUnshielded} shockDmg={sawShockDamage} surgeRing={sawSurgeRing} surgeBuff={sawSurgeBuff}");

        int relicType = ModContent.ItemType<PortentsRuinCompass>();
        bool hasRelic = false;
        foreach (int w in EventsLab_CollectItemWait(relicType, P.Bottom, 30, found => hasRelic = found))
            yield return w;

        int wardBuff = ModContent.BuffType<PortentsRuinWardBuff>();
        bool hasWardBuff = false;
        if (!biomeFixtureFallback)
        {
            Move(arenaFeet);
            for (int w = 0; w < 45; w++)
            {
                if (P.HasBuff(wardBuff)) { hasWardBuff = true; break; }
                yield return 1;
            }
        }

        bool wonOk = Conquest.Won(EventsLab_BitDungeonRuin)
            && portents.IsWon(PortentsKind.DungeonRuin)
            && hasRelic;

        Checkpoint($"events_{tag}_won", wonOk,
            $"wonBit13={Conquest.Won(EventsLab_BitDungeonRuin)} isWon={portents.IsWon(PortentsKind.DungeonRuin)} relic={hasRelic} wardBuff={hasWardBuff} realDungeon={!biomeFixtureFallback}");

        foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
            yield return w;

        long tileHashAfter = EventsLab_SampleTileHash(arenaFeet, 18);
        int remAnomalies = EventsLab_CountNpcsOfType(ModContent.NPCType<PortentsAnomalyNpc>());
        int remNodes = EventsLab_CountNpcsOfType(nodeType);
        int remHazards = EventsLab_CountProjectilesOfType(hazardType);

        Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        bool cleanExit = portents.Phase == PortentsPhase.Idle
            && !portents.IsBattle
            && !Conquest.Busy
            && !portents.IsArmed(PortentsKind.DungeonRuin)
            && remAnomalies == 0
            && remNodes == 0
            && portents.LiveRaiderCount() == 0
            && remHazards == 0
            && tileHashBefore == tileHashAfter;

        Checkpoint($"events_{tag}_clean_exit", cleanExit,
            $"phase={portents.Phase} busy={Conquest.Busy} armed={portents.IsArmed(PortentsKind.DungeonRuin)} remA={remAnomalies} remN={remNodes} remR={portents.LiveRaiderCount()} remH={remHazards} tilesIntact={tileHashBefore == tileHashAfter}");

        Move(field);
    }

    // =========================================================================
    // Index 2: Portent 2 - Jungle Hive Infection (Ch 10, Value 2, Bit 14)
    // =========================================================================

    private IEnumerable<int> EventsLab_RunPortentJungle(PortentsSystem portents, Vector2 field)
    {
        const string tag = "p2_jungle";
        const int kindVal = (int)PortentsKind.JungleHive;

        foreach (int w in EventsLab_WaitPortentsReady(portents, EventsLab_PortentsCooldownBudget))
            yield return w;

        bool progFixtureApplied = false;
        if (!(NPC.downedQueenBee || NPC.downedBoss2 || Main.hardMode))
        {
            NPC.downedQueenBee = true;
            progFixtureApplied = true;
        }

        Vector2 arenaFeet = field;
        bool biomeFixtureFallback = true;
        List<Vector2> candidates = EventsLab_FindRealJungleSpots(6);
        foreach (Vector2 cand in candidates)
        {
            Move(cand);
            ClearFoes();
            for (int w = 0; w < 10; w++)
            {
                if (P.ZoneJungle) break;
                yield return 1;
            }
            if (P.ZoneJungle)
            {
                arenaFeet = cand;
                biomeFixtureFallback = false;
                break;
            }
        }

        if (biomeFixtureFallback)
        {
            Move(field);
            ClearFoes();
            for (int w = 0; w < 4; w++) yield return 1;
        }

        Log("events_p2_fixture", new
        {
            progFixtureApplied,
            downedQueenBee = NPC.downedQueenBee,
            candidatesFound = candidates.Count,
            biomeFixtureFallback,
            arenaX = MathF.Round(arenaFeet.X, 1),
            arenaY = MathF.Round(arenaFeet.Y, 1),
            zoneJungle = P.ZoneJungle
        });

        long tileHashBefore = EventsLab_SampleTileHash(arenaFeet, 18);

        Conquest.Send(EventsLab_PortentsChannel, 0, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        bool setupOk = portents.IsArmed(PortentsKind.JungleHive)
            && (NPC.downedQueenBee || NPC.downedBoss2 || Main.hardMode)
            && (P.ZoneJungle || biomeFixtureFallback)
            && portents.Cooldown <= 0
            && !Conquest.Busy;

        Checkpoint($"events_{tag}_setup", setupOk,
            $"armed={portents.IsArmed(PortentsKind.JungleHive)} zoneJungle={P.ZoneJungle} biomeFallback={biomeFixtureFallback} cd={portents.Cooldown} busy={Conquest.Busy}");

        if (!setupOk)
        {
            Move(field);
            yield break;
        }

        for (int attempt = 0; attempt < 3 && portents.Phase != PortentsPhase.Active; attempt++)
        {
            if (biomeFixtureFallback)
                P.ZoneJungle = true;
            Conquest.Send(EventsLab_PortentsChannel, 3, kindVal);
            for (int w = 0; w < 8 && portents.Phase != PortentsPhase.Active; w++)
                yield return 1;
        }

        bool started = portents.Phase == PortentsPhase.Active
            && portents.ActiveKind == kindVal
            && portents.IsBattle
            && Conquest.Busy
            && portents.ActiveAnomaly != null;

        Checkpoint($"events_{tag}_started", started,
            $"phase={portents.Phase} kind={portents.ActiveKind} isBattle={portents.IsBattle} anomaly={portents.ActiveAnomaly != null} nodes={portents.LiveNodeCount()} status='{Conquest.Status(EventsLab_PortentsChannel, P, kindVal)}'");

        if (!started)
        {
            EventsLab_AbortPortent(portents);
            Move(field);
            yield break;
        }

        Still("events_p2_jungle_start");

        int nodeType = ModContent.NPCType<PortentsNodeNpc>();
        int hazardType = ModContent.ProjectileType<PortentsHazardProj>();

        bool sawShielded = portents.IsAnomalyShielded();
        bool sawExpose = false;
        bool sawUnshielded = false;
        bool sawSynapseBacklash = false;
        bool shotExposed = false;
        int nodesShattered = 0;
        int strikeCd = 0;
        bool timedOut = false;

        for (int elapsed = 0; elapsed < 3600; elapsed++)
        {
            if (!portents.IsBattle || portents.Phase != PortentsPhase.Active)
                break;

            if (portents.IsAnomalyShielded()) sawShielded = true;
            if (portents.ExposeTicks > 0) sawExpose = true;
            if (!portents.IsAnomalyShielded()) sawUnshielded = true;
            if (strikeCd > 0) strikeCd--;

            if (strikeCd == 0)
            {
                NPC node = EventsLab_FindNearestNpcOfType(nodeType, portents.Anchor, 1800f);
                if (node != null)
                {
                    EventsLab_MoveSafeNear(node.Bottom, arenaFeet);
                    if (node.immune[P.whoAmI] <= 0)
                    {
                        int anomalyHpBefore = portents.ActiveAnomaly?.life ?? 0;
                        bool aliveBefore = node.active && node.life > 0;
                        if (Strike(node, 4000))
                        {
                            strikeCd = 6;
                            if (aliveBefore && (!node.active || node.life <= 0))
                            {
                                nodesShattered++;
                                int anomalyHpAfter = portents.ActiveAnomaly?.life ?? 0;
                                if (anomalyHpBefore > 0 && anomalyHpAfter < anomalyHpBefore)
                                    sawSynapseBacklash = true;
                            }
                        }
                    }
                }
                else
                {
                    NPC anomaly = portents.ActiveAnomaly;
                    if (anomaly != null)
                    {
                        if (!shotExposed && !portents.IsAnomalyShielded())
                        {
                            shotExposed = true;
                            Still("events_p2_jungle_exposed");
                        }

                        if (anomaly.immune[P.whoAmI] <= 0)
                        {
                            EventsLab_MoveSafeNear(arenaFeet, arenaFeet);
                            if (Strike(anomaly, 4000))
                                strikeCd = 8;
                        }
                    }
                }
            }

            yield return 1;
            if (elapsed == 3599 && portents.IsBattle)
                timedOut = true;
        }

        if (timedOut)
        {
            Still("events_p2_jungle_timeout");
            Checkpoint($"events_{tag}_counterplay", false,
                $"Timed out after 3600 ticks: phase={portents.Phase} anomalyHp={portents.ActiveAnomaly?.life ?? -1} nodes={portents.LiveNodeCount()}");
            EventsLab_AbortPortent(portents);
            foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
                yield return w;
            Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
            for (int i = 0; i < 4; i++) yield return 1;
            Move(field);
            yield break;
        }

        bool counterplayOk = sawShielded && nodesShattered >= 3 && sawSynapseBacklash && sawExpose && sawUnshielded;
        Checkpoint($"events_{tag}_counterplay", counterplayOk,
            $"sawShielded={sawShielded} cystsPurged={nodesShattered} synapseBacklash={sawSynapseBacklash} sawExpose={sawExpose} sawUnshielded={sawUnshielded}");

        int relicType = ModContent.ItemType<PortentsHiveFilter>();
        bool hasRelic = false;
        foreach (int w in EventsLab_CollectItemWait(relicType, P.Bottom, 30, found => hasRelic = found))
            yield return w;

        int wardBuff = ModContent.BuffType<PortentsHiveWardBuff>();
        bool hasWardBuff = false;
        if (!biomeFixtureFallback)
        {
            Move(arenaFeet);
            for (int w = 0; w < 45; w++)
            {
                if (P.HasBuff(wardBuff)) { hasWardBuff = true; break; }
                yield return 1;
            }
        }

        bool wonOk = Conquest.Won(EventsLab_BitJungleHive)
            && portents.IsWon(PortentsKind.JungleHive)
            && hasRelic;

        Checkpoint($"events_{tag}_won", wonOk,
            $"wonBit14={Conquest.Won(EventsLab_BitJungleHive)} isWon={portents.IsWon(PortentsKind.JungleHive)} relic={hasRelic} wardBuff={hasWardBuff} realJungle={!biomeFixtureFallback}");

        foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
            yield return w;

        long tileHashAfter = EventsLab_SampleTileHash(arenaFeet, 18);
        int remAnomalies = EventsLab_CountNpcsOfType(ModContent.NPCType<PortentsAnomalyNpc>());
        int remNodes = EventsLab_CountNpcsOfType(nodeType);
        int remHazards = EventsLab_CountProjectilesOfType(hazardType);

        Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        bool cleanExit = portents.Phase == PortentsPhase.Idle
            && !portents.IsBattle
            && !Conquest.Busy
            && !portents.IsArmed(PortentsKind.JungleHive)
            && remAnomalies == 0
            && remNodes == 0
            && portents.LiveRaiderCount() == 0
            && remHazards == 0
            && tileHashBefore == tileHashAfter;

        Checkpoint($"events_{tag}_clean_exit", cleanExit,
            $"phase={portents.Phase} busy={Conquest.Busy} armed={portents.IsArmed(PortentsKind.JungleHive)} remA={remAnomalies} remN={remNodes} remR={portents.LiveRaiderCount()} remH={remHazards} tilesIntact={tileHashBefore == tileHashAfter}");

        Move(field);
    }

    // =========================================================================
    // Index 3: Portent 3 - Vanilla Boss Victory Escalating Wars (Ch 10, Val 3, Bit 15)
    // =========================================================================

    private IEnumerable<int> EventsLab_RunPortentBossEscalation(PortentsSystem portents, Vector2 field)
    {
        const string tag = "p3_boss";
        const int kindVal = (int)PortentsKind.BossEscalation;

        foreach (int w in EventsLab_WaitPortentsReady(portents, EventsLab_PortentsCooldownBudget))
            yield return w;

        // Disposable SP fixture: night sky for authentic Eye of Cthulhu defeat on surface
        Main.dayTime = false;
        Main.time = 3600.0;
        Main.bloodMoon = false;

        Move(field);
        ClearFoes();
        for (int i = 0; i < 6; i++) yield return 1;

        Conquest.Send(EventsLab_PortentsChannel, 0, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        byte chargesBefore = portents.BossWarCharges;
        int clearsBefore = portents.EscalationClears;

        Log("events_p3_fixture", new
        {
            dayTime = Main.dayTime,
            time = Main.time,
            armed = portents.IsArmed(PortentsKind.BossEscalation),
            chargesBefore,
            clearsBefore,
            action = "Spawning real vanilla EyeofCthulhu to earn War Charge via PortentsNpcTag.OnKill"
        });

        // Spawn real vanilla Eye of Cthulhu and defeat it via legal player strikes
        int eocIdx = NPC.NewNPC(
            P.GetSource_Misc("EventsLab_Portent3BossFixture"),
            (int)field.X,
            (int)(field.Y - 120f),
            NPCID.EyeofCthulhu);

        bool eocSpawned = (uint)eocIdx < Main.maxNPCs && Main.npc[eocIdx].active && Main.npc[eocIdx].type == NPCID.EyeofCthulhu;
        bool eocDefeated = false;
        if (eocSpawned)
        {
            int bossStrikeCd = 0;
            for (int t = 0; t < 360; t++)
            {
                NPC eoc = Main.npc[eocIdx];
                if (!eoc.active || eoc.type != NPCID.EyeofCthulhu || eoc.life <= 0)
                {
                    eocDefeated = true;
                    break;
                }
                // Stay grounded on OpenField underneath EoC so Strike connects cleanly and Crusade.Ground succeeds on kill
                float clampedX = Math.Clamp(eoc.Center.X, field.X - 320f, field.X + 320f);
                Move(new Vector2(clampedX, field.Y));
                if (bossStrikeCd > 0) bossStrikeCd--;
                if (bossStrikeCd == 0 && eoc.immune[P.whoAmI] <= 0)
                {
                    if (Strike(eoc, 4000))
                        bossStrikeCd = 6;
                }
                yield return 1;
            }
        }

        // Return to field center, clear any Servants of Cthulhu, and wait briefly for OnKill -> OnVanillaBossDefeated
        Move(field);
        ClearFoes();
        for (int w = 0; w < 12; w++) yield return 1;

        bool omenAutoStarted = portents.Phase == PortentsPhase.Omen && portents.ActiveKind == kindVal;
        bool chargeEarned = eocDefeated
            && portents.IsArmed(PortentsKind.BossEscalation)
            && (portents.BossWarCharges > chargesBefore || omenAutoStarted);

        Checkpoint($"events_{tag}_charge", chargeEarned,
            $"eocSpawned={eocSpawned} eocDefeated={eocDefeated} downedBoss1={NPC.downedBoss1} charges={chargesBefore}->{portents.BossWarCharges} phase={portents.Phase} omenAutoStarted={omenAutoStarted} escLvl={portents.EscalationLevel}");

        if (!chargeEarned)
        {
            EventsLab_AbortPortent(portents);
            Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
            EventsLab_RestoreClearDaytime();
            yield break;
        }

        if (omenAutoStarted)
            Still("events_p3_boss_omen");

        long tileHashBefore = EventsLab_SampleTileHash(field, 18);

        // Engage via Channel 10 Action 3 (either early-starts Omen or launches from stored War Charge)
        for (int attempt = 0; attempt < 3 && portents.Phase != PortentsPhase.Active; attempt++)
        {
            Conquest.Send(EventsLab_PortentsChannel, 3, kindVal);
            for (int w = 0; w < 8 && portents.Phase != PortentsPhase.Active; w++)
                yield return 1;
        }

        bool started = portents.Phase == PortentsPhase.Active
            && portents.ActiveKind == kindVal
            && portents.IsBattle
            && Conquest.Busy
            && portents.ActiveAnomaly != null;

        Checkpoint($"events_{tag}_started", started,
            $"phase={portents.Phase} kind={portents.ActiveKind} wave={portents.Wave}/{portents.MaxWaves} quota={portents.WaveQuota} nodes={portents.LiveNodeCount()} status='{Conquest.Status(EventsLab_PortentsChannel, P, kindVal)}'");

        if (!started)
        {
            EventsLab_AbortPortent(portents);
            Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
            EventsLab_RestoreClearDaytime();
            yield break;
        }

        Still("events_p3_boss_wave");

        HashSet<int> raiderTypes = EventsLab_BuildPortentsRaiderTypes();
        int anomalyType = ModContent.NPCType<PortentsAnomalyNpc>();
        int nodeType = ModContent.NPCType<PortentsNodeNpc>();
        int hazardType = ModContent.ProjectileType<PortentsHazardProj>();
        int surgeBuff = ModContent.BuffType<PortentsSurgeBuff>();

        bool sawShielded = portents.IsAnomalyShielded();
        bool sawSurgeRing = false;
        bool sawSurgeBuff = false;
        bool sawWaveAdvance = false;
        bool allWavesCleared = false;
        bool sawUnshielded = false;
        bool shotCoreOpen = false;
        int initialWave = portents.Wave;
        int maxWaveSeen = portents.Wave;
        int maxWavesExpected = portents.MaxWaves;
        int nodesShattered = 0;
        int raidersKilled = 0;
        int ringSeekTicks = 0;
        int strikeCd = 0;
        bool timedOut = false;

        for (int elapsed = 0; elapsed < 6400; elapsed++)
        {
            if (!portents.IsBattle || portents.Phase != PortentsPhase.Active)
                break;

            if (portents.IsAnomalyShielded()) sawShielded = true;
            if (!portents.IsAnomalyShielded()) sawUnshielded = true;
            if (portents.Wave > maxWaveSeen) maxWaveSeen = portents.Wave;
            if (portents.Wave > initialWave) sawWaveAdvance = true;
            if (portents.Wave >= portents.MaxWaves && portents.WaveKills >= portents.WaveQuota)
                allWavesCleared = true;
            if (P.HasBuff(surgeBuff))
                sawSurgeBuff = true;

            if (strikeCd > 0) strikeCd--;

            // Step into Counter-Battery Surge ring dropped by Shield Beacon
            // The first buff and ring can arrive during the same tick.
            if (!sawSurgeRing || (!sawSurgeBuff && ringSeekTicks < 45))
            {
                Projectile ring = EventsLab_FindPortentSurgeRing(hazardType, portents.Anchor);
                if (ring != null)
                {
                    sawSurgeRing = true;
                    ringSeekTicks++;
                    EventsLab_MoveSafeNear(ring.Center + new Vector2(0f, P.height * 0.5f), field);
                    yield return 1;
                    continue;
                }
            }

            if (strikeCd == 0)
            {
                // 1. Prioritize Shield Beacons (PortentsNodeNpc)
                NPC node = EventsLab_FindNearestNpcOfType(nodeType, portents.Anchor, 1800f);
                if (node != null)
                {
                    EventsLab_MoveSafeNear(node.Bottom, field);
                    if (node.immune[P.whoAmI] <= 0)
                    {
                        bool aliveBefore = node.active && node.life > 0;
                        if (Strike(node, 4000))
                        {
                            strikeCd = 6;
                            if (aliveBefore && (!node.active || node.life <= 0))
                                nodesShattered++;
                        }
                    }
                }
                else if (!allWavesCleared && elapsed < 5600)
                {
                    // 2. Defeat combined-arms wave raiders until all waves complete
                    NPC raider = EventsLab_FindPortentsRaider(raiderTypes, anomalyType, nodeType, portents.Anchor, 1900f);
                    if (raider != null)
                    {
                        EventsLab_MoveSafeNear(raider.Bottom, field);
                        if (raider.immune[P.whoAmI] <= 0)
                        {
                            bool aliveBefore = raider.active && raider.life > 0;
                            if (Strike(raider, 4000))
                            {
                                strikeCd = 5;
                                if (aliveBefore && (!raider.active || raider.life <= 0))
                                    raidersKilled++;
                            }
                        }
                    }
                    else
                    {
                        // Hold near field center inside arena while next raider spawns
                        if (P.DistanceSQ(field) > 220f * 220f)
                            Move(field);
                    }
                }
                else
                {
                    // 3. All waves & Shield Beacons cleared -> destroy exposed War Relay
                    NPC anomaly = portents.ActiveAnomaly;
                    if (anomaly != null)
                    {
                        if (!shotCoreOpen)
                        {
                            shotCoreOpen = true;
                            Still("events_p3_boss_core_open");
                        }
                        if (anomaly.immune[P.whoAmI] <= 0)
                        {
                            EventsLab_MoveSafeNear(new Vector2(anomaly.Center.X, field.Y), field);
                            if (Strike(anomaly, 4000))
                                strikeCd = 8;
                        }
                    }
                }
            }

            yield return 1;
            if (elapsed == 6399 && portents.IsBattle)
                timedOut = true;
        }

        if (timedOut)
        {
            Still("events_p3_boss_timeout");
            Checkpoint($"events_{tag}_counterplay", false,
                $"Timed out after 6400 ticks: wave={portents.Wave}/{portents.MaxWaves} kills={portents.WaveKills}/{portents.WaveQuota} nodes={portents.LiveNodeCount()} anomalyHp={portents.ActiveAnomaly?.life ?? -1}");
            EventsLab_AbortPortent(portents);
            foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
                yield return w;
            Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
            for (int i = 0; i < 4; i++) yield return 1;
            EventsLab_RestoreClearDaytime();
            yield break;
        }

        bool counterplayOk = sawShielded
            && nodesShattered >= 1
            && sawSurgeRing
            && sawSurgeBuff
            && allWavesCleared
            && (maxWavesExpected <= 1 || sawWaveAdvance)
            && sawUnshielded;

        Checkpoint($"events_{tag}_counterplay", counterplayOk,
            $"nodes={nodesShattered} surgeRing={sawSurgeRing} surgeBuff={sawSurgeBuff} maxWave={maxWaveSeen}/{maxWavesExpected} waveAdv={sawWaveAdvance} allWaves={allWavesCleared} raidersKilled={raidersKilled} unshielded={sawUnshielded}");

        int relicType = ModContent.ItemType<PortentsWarBanner>();
        bool hasRelic = false;
        foreach (int w in EventsLab_CollectItemWait(relicType, field, 30, found => hasRelic = found))
            yield return w;

        bool wonOk = Conquest.Won(EventsLab_BitBossEscalation)
            && portents.IsWon(PortentsKind.BossEscalation)
            && portents.EscalationClears > clearsBefore
            && hasRelic;

        Checkpoint($"events_{tag}_won", wonOk,
            $"wonBit15={Conquest.Won(EventsLab_BitBossEscalation)} isWon={portents.IsWon(PortentsKind.BossEscalation)} clears={clearsBefore}->{portents.EscalationClears} escLvl={portents.EscalationLevel} relic={hasRelic}");

        foreach (int w in EventsLab_WaitPortentsIdle(portents, 180))
            yield return w;

        long tileHashAfter = EventsLab_SampleTileHash(field, 18);
        int remAnomalies = EventsLab_CountNpcsOfType(anomalyType);
        int remNodes = EventsLab_CountNpcsOfType(nodeType);
        int remHazards = EventsLab_CountProjectilesOfType(hazardType);

        Conquest.Send(EventsLab_PortentsChannel, 1, kindVal);
        for (int i = 0; i < 4; i++) yield return 1;

        EventsLab_RestoreClearDaytime();

        bool cleanExit = portents.Phase == PortentsPhase.Idle
            && !portents.IsBattle
            && !Conquest.Busy
            && !portents.IsArmed(PortentsKind.BossEscalation)
            && remAnomalies == 0
            && remNodes == 0
            && portents.LiveRaiderCount() == 0
            && remHazards == 0
            && tileHashBefore == tileHashAfter;

        Checkpoint($"events_{tag}_clean_exit", cleanExit,
            $"phase={portents.Phase} busy={Conquest.Busy} armed={portents.IsArmed(PortentsKind.BossEscalation)} remA={remAnomalies} remN={remNodes} remR={portents.LiveRaiderCount()} remH={remHazards} tilesIntact={tileHashBefore == tileHashAfter}");
    }

    // =========================================================================
    // Index 4: Outriders 0 - Ironscrap Rush (Ch 11, Value 0, Bit 23)
    // =========================================================================

    private IEnumerable<int> EventsLab_RunOutridersOrc(OutridersSystem outriders, Vector2 field)
    {
        const string tag = "o0_orc";
        const int eventId = 0;

        foreach (int w in EventsLab_WaitOutridersReady(outriders, EventsLab_OutridersCooldownBudget))
            yield return w;

        EventsLab_RestoreClearDaytime();
        Move(field);
        ClearFoes();
        for (int i = 0; i < 6; i++) yield return 1;

        long tileHashBefore = EventsLab_SampleTileHash(field, 20);

        // Start via Channel 11 Action 0 Value 0
        for (int attempt = 0; attempt < 3 && !outriders.Active; attempt++)
        {
            Conquest.Send(EventsLab_OutridersChannel, 0, eventId);
            for (int w = 0; w < 8 && !outriders.Active; w++)
                yield return 1;
        }

        // Wait for 2.5s Rally countdown -> Combat
        for (int w = 0; w < 240 && outriders.Active && outriders.Phase == OutridersPhase.Rally; w++)
            yield return 1;

        bool started = outriders.Active
            && outriders.EventId == eventId
            && outriders.Phase == OutridersPhase.Combat
            && outriders.IsBattle
            && Conquest.Busy;

        Checkpoint($"events_{tag}_started", started,
            $"active={outriders.Active} eventId={outriders.EventId} phase={outriders.Phase} wave={outriders.Wave} quota={outriders.Quota} cd={outriders.Cooldown} busy={Conquest.Busy}");

        if (!started)
        {
            EventsLab_AbortOutriders(outriders);
            yield break;
        }

        int truckType = ModContent.NPCType<OutridersScrapTruck>();
        int runnerType = ModContent.NPCType<OutridersScrapRunner>();
        int skirmisherType = ModContent.NPCType<OutridersScrapSkirmisher>();

        int maxWave = outriders.Wave;
        bool sawTruck = false;
        bool sawRunner = false;
        bool sawSkirmisher = false;
        bool sawTruckDamaged = false;
        bool statusActionSent = false;
        bool shotWave1 = false;
        bool shotWave3 = false;
        int unitsKilled = 0;
        int strikeCd = 0;
        bool timedOut = false;

        for (int elapsed = 0; elapsed < 4800; elapsed++)
        {
            if (!outriders.Active || outriders.Phase is OutridersPhase.Won or OutridersPhase.Lost)
                break;

            if (outriders.Wave > maxWave) maxWave = outriders.Wave;

            if (!statusActionSent && elapsed == 45)
            {
                Conquest.Send(EventsLab_OutridersChannel, 1, 0);
                statusActionSent = true;
            }

            NPC target = null;
            float bestDistSq = float.MaxValue;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.life <= 0) continue;
                int t = n.type;
                if (t != truckType && t != runnerType && t != skirmisherType) continue;

                if (t == truckType)
                {
                    sawTruck = true;
                    if (n.life * 2 < n.lifeMax) sawTruckDamaged = true;
                    if (!shotWave1 && outriders.Wave == 1)
                    {
                        shotWave1 = true;
                        Still("events_o0_orc_wave1");
                    }
                    if (!shotWave3 && outriders.Wave >= 3)
                    {
                        shotWave3 = true;
                        Still("events_o0_orc_wave3");
                    }
                }
                else if (t == runnerType) sawRunner = true;
                else if (t == skirmisherType) sawSkirmisher = true;

                float dSq = n.DistanceSQ(outriders.ArenaCenter);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    target = n;
                }
            }

            if (strikeCd > 0) strikeCd--;

            if (target != null && strikeCd == 0)
            {
                Vector2 moveSpot = EventsLab_ClampToArena(target.Bottom, outriders.ArenaCenter, 1380f);
                Move(moveSpot);
                if (target.immune[P.whoAmI] <= 0)
                {
                    int dmg = 4000;
                    // Probe damaged <50% HP state on Scrap Trucks until observed (safe against occasional crits)
                    if (target.type == truckType && !sawTruckDamaged && target.life * 2 >= target.lifeMax)
                        dmg = Math.Clamp((int)(target.lifeMax * 0.56f), 400, Math.Max(400, target.life - 100));

                    bool aliveBefore = target.active && target.life > 0;
                    if (Strike(target, dmg))
                    {
                        strikeCd = 5;
                        if (target.type == truckType && target.active && target.life > 0 && target.life * 2 < target.lifeMax)
                            sawTruckDamaged = true;
                        if (aliveBefore && (!target.active || target.life <= 0))
                            unitsKilled++;
                    }
                }
            }
            else if (target == null && P.DistanceSQ(outriders.ArenaCenter) > 260f * 260f)
            {
                Move(outriders.ArenaCenter);
            }

            yield return 1;
            if (elapsed == 4799 && outriders.Active && outriders.Phase == OutridersPhase.Combat)
                timedOut = true;
        }

        if (timedOut || outriders.Phase == OutridersPhase.Lost)
        {
            Still("events_o0_orc_timeout");
            Checkpoint($"events_{tag}_counterplay", false,
                $"Did not finish Ironscrap Rush: timedOut={timedOut} phase={outriders.Phase} wave={outriders.Wave} kills={outriders.Kills}/{outriders.Quota}");
            EventsLab_AbortOutriders(outriders);
            foreach (int w in EventsLab_WaitOutridersIdle(outriders, 260))
                yield return w;
            yield break;
        }

        bool counterplayOk = maxWave >= 3 && sawTruck && (sawRunner || sawSkirmisher) && sawTruckDamaged && statusActionSent;
        Checkpoint($"events_{tag}_counterplay", counterplayOk,
            $"maxWave={maxWave} truck={sawTruck} truckDamaged={sawTruckDamaged} runner={sawRunner} skirmisher={sawSkirmisher} action1={statusActionSent} killed={unitsKilled}");

        int alloyType = ModContent.ItemType<OutridersScrapAlloy>();
        int coreType = ModContent.ItemType<OutridersRigCore>();
        bool hasAlloy = false;
        bool hasCore = false;
        foreach (int w in EventsLab_CollectItemWait(alloyType, outriders.ArenaCenter, 24, found => hasAlloy = found))
            yield return w;
        foreach (int w in EventsLab_CollectItemWait(coreType, outriders.ArenaCenter, 24, found => hasCore = found))
            yield return w;

        bool wonOk = Conquest.Won(OutridersSystem.WinBitOrc) && hasAlloy && hasCore;
        Checkpoint($"events_{tag}_won", wonOk,
            $"wonBit23={Conquest.Won(OutridersSystem.WinBitOrc)} alloy={hasAlloy} core={hasCore}");

        foreach (int w in EventsLab_WaitOutridersIdle(outriders, 260))
            yield return w;

        long tileHashAfter = EventsLab_SampleTileHash(field, 20);
        int remUnits = EventsLab_CountOutridersUnits();
        int remShots = EventsLab_CountProjectilesOfType(ModContent.ProjectileType<OutridersEnemyShotProj>());

        bool cleanExit = !outriders.Active
            && outriders.Phase == OutridersPhase.Idle
            && !outriders.IsBattle
            && !Conquest.Busy
            && remUnits == 0
            && remShots == 0
            && tileHashBefore == tileHashAfter;

        Checkpoint($"events_{tag}_clean_exit", cleanExit,
            $"active={outriders.Active} phase={outriders.Phase} busy={Conquest.Busy} remUnits={remUnits} remShots={remShots} tilesIntact={tileHashBefore == tileHashAfter}");
    }

    // =========================================================================
    // Index 5: Outriders 1 - Azure Convergence (Ch 11, Value 1, Bit 24)
    // =========================================================================

    private IEnumerable<int> EventsLab_RunOutridersAzure(OutridersSystem outriders, Vector2 field)
    {
        const string tag = "o1_azure";
        const int eventId = 1;

        foreach (int w in EventsLab_WaitOutridersReady(outriders, EventsLab_OutridersCooldownBudget))
            yield return w;

        EventsLab_RestoreClearDaytime();
        Move(field);
        ClearFoes();
        for (int i = 0; i < 6; i++) yield return 1;

        long tileHashBefore = EventsLab_SampleTileHash(field, 20);

        for (int attempt = 0; attempt < 3 && !outriders.Active; attempt++)
        {
            Conquest.Send(EventsLab_OutridersChannel, 0, eventId);
            for (int w = 0; w < 8 && !outriders.Active; w++)
                yield return 1;
        }

        for (int w = 0; w < 240 && outriders.Active && outriders.Phase == OutridersPhase.Rally; w++)
            yield return 1;

        bool started = outriders.Active
            && outriders.EventId == eventId
            && outriders.Phase == OutridersPhase.Combat
            && outriders.IsBattle
            && Conquest.Busy;

        Checkpoint($"events_{tag}_started", started,
            $"active={outriders.Active} eventId={outriders.EventId} phase={outriders.Phase} wave={outriders.Wave} quota={outriders.Quota} cd={outriders.Cooldown} busy={Conquest.Busy}");

        if (!started)
        {
            EventsLab_AbortOutriders(outriders);
            yield break;
        }

        int droneType = ModContent.NPCType<OutridersAzureDrone>();
        int marksmanType = ModContent.NPCType<OutridersAzureMarksman>();
        int suitType = ModContent.NPCType<OutridersAzureSuit>();

        int maxWave = outriders.Wave;
        bool sawDrone = false;
        bool sawMarksman = false;
        bool sawSuit = false;
        bool sawLinkedDrone = false;
        int linkedDronesBroken = 0;
        bool shotLinkage = false;
        bool shotWave3 = false;
        int unitsKilled = 0;
        int strikeCd = 0;
        bool timedOut = false;

        for (int elapsed = 0; elapsed < 4800; elapsed++)
        {
            if (!outriders.Active || outriders.Phase is OutridersPhase.Won or OutridersPhase.Lost)
                break;

            if (outriders.Wave > maxWave) maxWave = outriders.Wave;

            NPC linkedDrone = null;
            NPC anyDrone = null;
            NPC marksman = null;
            NPC suit = null;

            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.life <= 0) continue;
                int t = n.type;
                if (t == suitType)
                {
                    sawSuit = true;
                    suit ??= n;
                }
                else if (t == droneType)
                {
                    sawDrone = true;
                    anyDrone ??= n;
                    int linkIdx = (int)n.ai[3] - 1;
                    if ((uint)linkIdx < Main.maxNPCs && Main.npc[linkIdx].active
                        && Main.npc[linkIdx].type == suitType && Main.npc[linkIdx].life > 0)
                    {
                        sawLinkedDrone = true;
                        linkedDrone ??= n;
                    }
                }
                else if (t == marksmanType)
                {
                    sawMarksman = true;
                    marksman ??= n;
                }
            }

            if (linkedDrone != null && suit != null && !shotLinkage)
            {
                shotLinkage = true;
                Still("events_o1_azure_linkage");
            }
            if (suit != null && outriders.Wave >= 3 && !shotWave3)
            {
                shotWave3 = true;
                Still("events_o1_azure_wave3");
            }

            if (strikeCd > 0) strikeCd--;

            // Counterplay priority: break linked Markerlink Drones first, then other Drones, Marksmen, Suits
            NPC target = linkedDrone ?? anyDrone ?? marksman ?? suit;

            if (target != null && strikeCd == 0)
            {
                Vector2 moveSpot = EventsLab_ClampToArena(target.Bottom, outriders.ArenaCenter, 1380f);
                Move(moveSpot);
                if (target.immune[P.whoAmI] <= 0)
                {
                    bool wasLinked = target == linkedDrone;
                    bool aliveBefore = target.active && target.life > 0;
                    if (Strike(target, 4000))
                    {
                        strikeCd = 5;
                        if (aliveBefore && (!target.active || target.life <= 0))
                        {
                            unitsKilled++;
                            if (wasLinked) linkedDronesBroken++;
                        }
                    }
                }
            }
            else if (target == null && P.DistanceSQ(outriders.ArenaCenter) > 260f * 260f)
            {
                Move(outriders.ArenaCenter);
            }

            yield return 1;
            if (elapsed == 4799 && outriders.Active && outriders.Phase == OutridersPhase.Combat)
                timedOut = true;
        }

        if (timedOut || outriders.Phase == OutridersPhase.Lost)
        {
            Still("events_o1_azure_timeout");
            Checkpoint($"events_{tag}_counterplay", false,
                $"Did not finish Azure Convergence: timedOut={timedOut} phase={outriders.Phase} wave={outriders.Wave} kills={outriders.Kills}/{outriders.Quota}");
            EventsLab_AbortOutriders(outriders);
            foreach (int w in EventsLab_WaitOutridersIdle(outriders, 260))
                yield return w;
            yield break;
        }

        bool counterplayOk = maxWave >= 3 && sawSuit && sawDrone && sawLinkedDrone && linkedDronesBroken > 0;
        Checkpoint($"events_{tag}_counterplay", counterplayOk,
            $"maxWave={maxWave} suit={sawSuit} drone={sawDrone} marksman={sawMarksman} sawLink={sawLinkedDrone} linksBroken={linkedDronesBroken} killed={unitsKilled}");

        int opticType = ModContent.ItemType<OutridersAzureOptic>();
        int coreType = ModContent.ItemType<OutridersJetHarnessCore>();
        bool hasOptic = false;
        bool hasCore = false;
        foreach (int w in EventsLab_CollectItemWait(opticType, outriders.ArenaCenter, 24, found => hasOptic = found))
            yield return w;
        foreach (int w in EventsLab_CollectItemWait(coreType, outriders.ArenaCenter, 24, found => hasCore = found))
            yield return w;

        bool wonOk = Conquest.Won(OutridersSystem.WinBitAzure) && hasOptic && hasCore;
        Checkpoint($"events_{tag}_won", wonOk,
            $"wonBit24={Conquest.Won(OutridersSystem.WinBitAzure)} optic={hasOptic} core={hasCore}");

        foreach (int w in EventsLab_WaitOutridersIdle(outriders, 260))
            yield return w;

        long tileHashAfter = EventsLab_SampleTileHash(field, 20);
        int remUnits = EventsLab_CountOutridersUnits();
        int remShots = EventsLab_CountProjectilesOfType(ModContent.ProjectileType<OutridersEnemyShotProj>());

        bool cleanExit = !outriders.Active
            && outriders.Phase == OutridersPhase.Idle
            && !outriders.IsBattle
            && !Conquest.Busy
            && remUnits == 0
            && remShots == 0
            && tileHashBefore == tileHashAfter;

        Checkpoint($"events_{tag}_clean_exit", cleanExit,
            $"active={outriders.Active} phase={outriders.Phase} busy={Conquest.Busy} remUnits={remUnits} remShots={remShots} tilesIntact={tileHashBefore == tileHashAfter}");
    }

    // =========================================================================
    // Index 6: Outriders 2 - Forge-Battery Protocol (Ch 11, Value 2, Bit 25)
    // =========================================================================

    private IEnumerable<int> EventsLab_RunOutridersMachine(OutridersSystem outriders, Vector2 field)
    {
        const string tag = "o2_machine";
        const int eventId = 2;

        foreach (int w in EventsLab_WaitOutridersReady(outriders, EventsLab_OutridersCooldownBudget))
            yield return w;

        EventsLab_RestoreClearDaytime();
        Move(field);
        ClearFoes();
        for (int i = 0; i < 6; i++) yield return 1;

        long tileHashBefore = EventsLab_SampleTileHash(field, 20);

        for (int attempt = 0; attempt < 3 && !outriders.Active; attempt++)
        {
            Conquest.Send(EventsLab_OutridersChannel, 0, eventId);
            for (int w = 0; w < 8 && !outriders.Active; w++)
                yield return 1;
        }

        for (int w = 0; w < 240 && outriders.Active && outriders.Phase == OutridersPhase.Rally; w++)
            yield return 1;

        bool started = outriders.Active
            && outriders.EventId == eventId
            && outriders.Phase == OutridersPhase.Combat
            && outriders.IsBattle
            && Conquest.Busy;

        Checkpoint($"events_{tag}_started", started,
            $"active={outriders.Active} eventId={outriders.EventId} phase={outriders.Phase} assembly={outriders.AssemblyPct}% rig={outriders.RigIntegrity}% cd={outriders.Cooldown} busy={Conquest.Busy}");

        if (!started)
        {
            EventsLab_AbortOutriders(outriders);
            yield break;
        }

        int skitterType = ModContent.NPCType<OutridersServoSkitter>();
        int walkerType = ModContent.NPCType<OutridersCoilWalker>();
        int automatonType = ModContent.NPCType<OutridersSiegeAutomaton>();
        int shellProjType = ModContent.ProjectileType<OutridersArtilleryShellProj>();

        bool sawWelding = false;
        bool manualWeldAttempted = false;
        bool manualWeldWorked = false;
        bool salvoFired = false;
        bool sawStage1 = false;
        bool sawStage2 = false;
        bool sawFinale = false;
        bool sawSkitter = false;
        bool sawWalker = false;
        bool sawAutomaton = false;
        bool shotStage1 = false;
        bool shotFinale = false;
        int cellsCollected = 0;
        int minRigIntegrity = outriders.RigIntegrity;
        int prevAssembly = outriders.AssemblyPct;
        int unitsKilled = 0;
        int strikeCd = 0;
        bool timedOut = false;

        var pendingCells = new Queue<Vector2>();
        Vector2 activeCellSweep = Vector2.Zero;
        int cellSweepTicks = 0;

        for (int elapsed = 0; elapsed < 5400; elapsed++)
        {
            if (!outriders.Active || outriders.Phase is OutridersPhase.Won or OutridersPhase.Lost)
                break;

            if (outriders.WeldingActive) sawWelding = true;
            if (outriders.RigIntegrity < minRigIntegrity) minRigIntegrity = outriders.RigIntegrity;
            if (outriders.AssemblyPct >= 34)
            {
                sawStage1 = true;
                if (!shotStage1)
                {
                    shotStage1 = true;
                    Still("events_o2_machine_stage1");
                }
            }
            if (outriders.AssemblyPct >= 67) sawStage2 = true;

            int deltaPct = outriders.AssemblyPct - prevAssembly;
            if (deltaPct >= 5)
                cellsCollected++;
            prevAssembly = outriders.AssemblyPct;

            if (strikeCd > 0) strikeCd--;

            // 1. Exercise Manual Calibration Weld (Action 1 before 34% near Rig)
            if (!manualWeldAttempted && outriders.Phase == OutridersPhase.Combat && outriders.AssemblyPct < 34 && elapsed >= 20)
            {
                Move(outriders.ArenaCenter);
                yield return 1;
                yield return 1;
                int before = outriders.AssemblyPct;
                Conquest.Send(EventsLab_OutridersChannel, 1, 0);
                manualWeldAttempted = true;
                yield return 1;
                if (outriders.AssemblyPct >= before + 5)
                    manualWeldWorked = true;
                prevAssembly = outriders.AssemblyPct;
                continue;
            }

            // 2. Exercise Fire-for-Effect Artillery Salvo (Action 1 once Assembly >= 34%)
            if (!salvoFired && outriders.AssemblyPct >= 34 && outriders.SalvoCooldown <= 0)
            {
                Move(outriders.ArenaCenter);
                yield return 1;
                Conquest.Send(EventsLab_OutridersChannel, 1, 0);
                yield return 1;
                if (outriders.SalvoCooldown > 0 || outriders.RigFireTicks > 0 || EventsLab_CountProjectilesOfType(shellProjType) > 0)
                    salvoFired = true;
                prevAssembly = outriders.AssemblyPct;
                continue;
            }

            if (outriders.Phase == OutridersPhase.Combat)
            {
                // Sweep recently dropped Ordnance Cell locations (+10% assembly & +10% integrity)
                if (cellSweepTicks > 0)
                {
                    Move(activeCellSweep);
                    cellSweepTicks--;
                    yield return 1;
                    continue;
                }
                if (pendingCells.Count > 0)
                {
                    activeCellSweep = EventsLab_ClampToArena(pendingCells.Dequeue(), outriders.ArenaCenter, 1350f);
                    cellSweepTicks = 2;
                    Move(activeCellSweep);
                    yield return 1;
                    continue;
                }

                // Defend Assembly Rig: prioritize Machine Legion enemies closest to ArenaCenter
                NPC threat = null;
                float bestDistSq = 720f * 720f;
                foreach (NPC n in Main.ActiveNPCs)
                {
                    if (n.life <= 0) continue;
                    int t = n.type;
                    if (t != skitterType && t != walkerType && t != automatonType) continue;

                    if (t == skitterType) sawSkitter = true;
                    else if (t == walkerType) sawWalker = true;
                    else if (t == automatonType) sawAutomaton = true;

                    float dSq = n.DistanceSQ(outriders.ArenaCenter);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        threat = n;
                    }
                }

                if (threat != null && strikeCd == 0)
                {
                    Vector2 deathPos = threat.Bottom;
                    Move(EventsLab_ClampToArena(deathPos, outriders.ArenaCenter, 1380f));
                    if (threat.immune[P.whoAmI] <= 0)
                    {
                        bool aliveBefore = threat.active && threat.life > 0;
                        if (Strike(threat, 4000))
                        {
                            strikeCd = 5;
                            if (aliveBefore && (!threat.active || threat.life <= 0))
                            {
                                unitsKilled++;
                                pendingCells.Enqueue(deathPos);
                            }
                        }
                    }
                }
                else
                {
                    // Stand inside Assembly Rig zone (138px) to maintain active welding
                    if (P.DistanceSQ(outriders.ArenaCenter) > 48f * 48f)
                        Move(outriders.ArenaCenter);
                }
            }
            else if (outriders.Phase == OutridersPhase.Finale)
            {
                sawFinale = true;
                if (!shotFinale)
                {
                    shotFinale = true;
                    Still("events_o2_machine_finale");
                }

                // Hunt Heavy Siege Automaton Commander (ai[3] > 0.5f) first, then any remaining Machine units
                NPC commander = null;
                NPC other = null;
                foreach (NPC n in Main.ActiveNPCs)
                {
                    if (n.life <= 0) continue;
                    int t = n.type;
                    if (t != skitterType && t != walkerType && t != automatonType) continue;
                    if (t == automatonType)
                    {
                        sawAutomaton = true;
                        if (n.ai[3] > 0.5f) commander = n;
                        else commander ??= n;
                    }
                    else
                    {
                        other ??= n;
                    }
                }

                NPC target = commander ?? other;
                if (target != null && strikeCd == 0)
                {
                    Move(EventsLab_ClampToArena(target.Bottom, outriders.ArenaCenter, 1380f));
                    if (target.immune[P.whoAmI] <= 0)
                    {
                        bool aliveBefore = target.active && target.life > 0;
                        if (Strike(target, 4000))
                        {
                            strikeCd = 5;
                            if (aliveBefore && (!target.active || target.life <= 0))
                                unitsKilled++;
                        }
                    }
                }
            }

            yield return 1;
            if (elapsed == 5399 && outriders.Active && outriders.Phase is OutridersPhase.Combat or OutridersPhase.Finale)
                timedOut = true;
        }

        if (timedOut || outriders.Phase == OutridersPhase.Lost)
        {
            Still("events_o2_machine_timeout");
            Checkpoint($"events_{tag}_counterplay", false,
                $"Did not finish Forge-Battery Protocol: timedOut={timedOut} phase={outriders.Phase} assembly={outriders.AssemblyPct}% rig={outriders.RigIntegrity}%");
            EventsLab_AbortOutriders(outriders);
            foreach (int w in EventsLab_WaitOutridersIdle(outriders, 260))
                yield return w;
            yield break;
        }

        bool counterplayOk = sawWelding
            && manualWeldWorked
            && cellsCollected > 0
            && salvoFired
            && sawStage1
            && sawStage2
            && sawFinale
            && sawAutomaton
            && minRigIntegrity > 0;

        Checkpoint($"events_{tag}_counterplay", counterplayOk,
            $"welding={sawWelding} manualWeld={manualWeldWorked} cells={cellsCollected} salvo={salvoFired} stages={sawStage1}/{sawStage2}/finale={sawFinale} units=({sawSkitter},{sawWalker},{sawAutomaton}) minRig={minRigIntegrity}% killed={unitsKilled}");

        int plateType = ModContent.ItemType<OutridersCogPlate>();
        int coreType = ModContent.ItemType<OutridersArtilleryCore>();
        bool hasPlate = false;
        bool hasCore = false;
        foreach (int w in EventsLab_CollectItemWait(plateType, outriders.ArenaCenter, 24, found => hasPlate = found))
            yield return w;
        foreach (int w in EventsLab_CollectItemWait(coreType, outriders.ArenaCenter, 24, found => hasCore = found))
            yield return w;

        bool wonOk = Conquest.Won(OutridersSystem.WinBitMachine) && hasPlate && hasCore;
        Checkpoint($"events_{tag}_won", wonOk,
            $"wonBit25={Conquest.Won(OutridersSystem.WinBitMachine)} plate={hasPlate} core={hasCore}");

        foreach (int w in EventsLab_WaitOutridersIdle(outriders, 260))
            yield return w;

        long tileHashAfter = EventsLab_SampleTileHash(field, 20);
        int remUnits = EventsLab_CountOutridersUnits();
        int remShots = EventsLab_CountProjectilesOfType(ModContent.ProjectileType<OutridersEnemyShotProj>());

        bool cleanExit = !outriders.Active
            && outriders.Phase == OutridersPhase.Idle
            && !outriders.IsBattle
            && !Conquest.Busy
            && remUnits == 0
            && remShots == 0
            && tileHashBefore == tileHashAfter;

        Checkpoint($"events_{tag}_clean_exit", cleanExit,
            $"active={outriders.Active} phase={outriders.Phase} busy={Conquest.Busy} remUnits={remUnits} remShots={remShots} tilesIntact={tileHashBefore == tileHashAfter}");
    }

    // =========================================================================
    // Wait, Cleanup, Biome Locator, Entity & Tile Integrity Helpers
    // =========================================================================

    private IEnumerable<int> EventsLab_WaitNotBusy(int maxTicks)
    {
        for (int i = 0; i < maxTicks && Conquest.Busy; i++)
            yield return 1;
    }

    private IEnumerable<int> EventsLab_WaitPortentsIdle(PortentsSystem portents, int maxTicks)
    {
        for (int i = 0; i < maxTicks && (portents.Phase != PortentsPhase.Idle || portents.IsBattle); i++)
            yield return 1;
    }

    private IEnumerable<int> EventsLab_WaitPortentsReady(PortentsSystem portents, int maxTicks)
    {
        for (int i = 0; i < maxTicks && (portents.Phase != PortentsPhase.Idle || portents.Cooldown > 0 || Conquest.Busy); i++)
            yield return 1;
    }

    private IEnumerable<int> EventsLab_WaitOutridersIdle(OutridersSystem outriders, int maxTicks)
    {
        for (int i = 0; i < maxTicks && (outriders.Active || outriders.Phase != OutridersPhase.Idle); i++)
            yield return 1;
    }

    private IEnumerable<int> EventsLab_WaitOutridersReady(OutridersSystem outriders, int maxTicks)
    {
        for (int i = 0; i < maxTicks && (outriders.Active || outriders.Phase != OutridersPhase.Idle || outriders.Cooldown > 0 || Conquest.Busy); i++)
            yield return 1;
    }

    private static void EventsLab_AbortPortent(PortentsSystem portents)
    {
        if (portents != null && portents.Phase is PortentsPhase.Omen or PortentsPhase.Active)
            Conquest.Send(EventsLab_PortentsChannel, 2, 0);
    }

    private static void EventsLab_AbortOutriders(OutridersSystem outriders)
    {
        if (outriders != null && outriders.Active && !outriders.Ending)
            Conquest.Send(EventsLab_OutridersChannel, 2, 0);
    }

    private static void EventsLab_RestoreClearDaytime()
    {
        Main.bloodMoon = false;
        Main.dayTime = true;
        Main.time = 18000.0;
    }

    private static readonly Vector2[] EventsLab_SafeMoveOffsets =
    [
        Vector2.Zero,
        new Vector2(0f, 24f),
        new Vector2(0f, -24f),
        new Vector2(36f, 0f),
        new Vector2(-36f, 0f),
        new Vector2(36f, 24f),
        new Vector2(-36f, 24f),
        new Vector2(0f, 52f),
        new Vector2(64f, 0f),
        new Vector2(-64f, 0f)
    ];

    private void EventsLab_MoveSafeNear(Vector2 desiredFeet, Vector2 fallbackFeet)
    {
        for (int i = 0; i < EventsLab_SafeMoveOffsets.Length; i++)
        {
            Vector2 cand = desiredFeet + EventsLab_SafeMoveOffsets[i];
            Vector2 topLeft = cand - new Vector2(P.width * 0.5f, P.height);
            if (WorldGen.InWorld((int)(cand.X / 16f), (int)(cand.Y / 16f), 42)
                && !Collision.SolidCollision(topLeft, P.width, P.height)
                && !Collision.LavaCollision(topLeft, P.width, P.height))
            {
                Move(cand);
                return;
            }
        }
        if (fallbackFeet != Vector2.Zero)
            Move(fallbackFeet);
    }

    private static Vector2 EventsLab_ClampToArena(Vector2 feet, Vector2 center, float maxDist)
    {
        if (center == Vector2.Zero) return feet;
        Vector2 delta = feet - center;
        float distSq = delta.LengthSquared();
        if (distSq <= maxDist * maxDist) return feet;
        return center + delta * (maxDist / MathF.Sqrt(distSq));
    }

    private IEnumerable<int> EventsLab_CollectItemWait(int itemType, Vector2 nearPos, int maxTicks, Action<bool> setResult)
    {
        if (EventsLab_PlayerOwnsItem(itemType))
        {
            setResult(true);
            yield break;
        }

        for (int t = 0; t < maxTicks; t++)
        {
            if (EventsLab_PlayerOwnsItem(itemType))
            {
                setResult(true);
                yield break;
            }

            // Walk onto dropped world item from Conquest.Give if it has not been picked up yet
            for (int i = 0; i < Main.maxItems; i++)
            {
                Item it = Main.item[i];
                if (it == null || !it.active || it.type != itemType) continue;
                if (nearPos == Vector2.Zero || it.Center.DistanceSQ(nearPos) <= 1800f * 1800f)
                {
                    EventsLab_MoveSafeNear(it.Bottom, nearPos);
                    break;
                }
            }

            yield return 1;
        }

        setResult(EventsLab_PlayerOwnsItem(itemType));
    }

    private bool EventsLab_PlayerOwnsItem(int itemType)
    {
        if (P.HasItem(itemType)) return true;
        if (P.armor != null)
        {
            for (int i = 0; i < P.armor.Length; i++)
                if (P.armor[i] != null && P.armor[i].type == itemType)
                    return true;
        }
        return false;
    }

    private static NPC EventsLab_FindNearestNpcOfType(int npcType, Vector2 origin, float maxRange)
    {
        NPC best = null;
        float bestSq = maxRange * maxRange;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != npcType || n.life <= 0) continue;
            float dSq = n.DistanceSQ(origin);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    private static Projectile EventsLab_FindPortentSurgeRing(int hazardProjType, Vector2 origin)
    {
        Projectile best = null;
        float bestSq = 1800f * 1800f;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type != hazardProjType || (int)proj.ai[0] != 4) continue;
            float dSq = proj.DistanceSQ(origin);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = proj;
            }
        }
        return best;
    }

    private static HashSet<int> EventsLab_BuildPortentsRaiderTypes() => new()
    {
        ModContent.NPCType<KhorneBloodletter>(),
        ModContent.NPCType<TyranidHormagaunt>(),
        ModContent.NPCType<Scarab>(),
        ModContent.NPCType<Nurgling>(),
        ModContent.NPCType<ChaosSpaceMarine>(),
        ModContent.NPCType<NecronWarrior>(),
        ModContent.NPCType<Termagant>(),
        ModContent.NPCType<SlaaneshDaemonette>(),
        ModContent.NPCType<Berserker>(),
        ModContent.NPCType<PlagueMarine>(),
        ModContent.NPCType<RubricMarine>(),
        ModContent.NPCType<TyranidWarrior>(),
        ModContent.NPCType<FlayedOne>(),
        ModContent.NPCType<NoiseMarine>()
    };

    private static NPC EventsLab_FindPortentsRaider(
        HashSet<int> raiderTypes, int anomalyType, int nodeType, Vector2 anchor, float maxRange)
    {
        NPC knownBest = null;
        float knownSq = maxRange * maxRange;
        NPC fallbackBest = null;
        float fallbackSq = maxRange * maxRange;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.life <= 0 || n.friendly || n.townNPC || n.dontTakeDamage || n.boss) continue;
            if (n.type == anomalyType || n.type == nodeType) continue;
            float dSq = n.DistanceSQ(anchor);
            if (dSq >= maxRange * maxRange) continue;

            if (raiderTypes.Contains(n.type))
            {
                if (dSq < knownSq) { knownSq = dSq; knownBest = n; }
            }
            else if (n.lifeMax > 10)
            {
                if (dSq < fallbackSq) { fallbackSq = dSq; fallbackBest = n; }
            }
        }

        return knownBest ?? fallbackBest;
    }

    private static int EventsLab_CountNpcsOfType(int npcType)
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == npcType) count++;
        return count;
    }

    private static int EventsLab_CountOutridersUnits()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is OutridersUnit) count++;
        return count;
    }

    private static int EventsLab_CountProjectilesOfType(int projType)
    {
        int count = 0;
        foreach (Projectile proj in Main.ActiveProjectiles)
            if (proj.type == projType) count++;
        return count;
    }

    /// <summary>
    /// Samples tile types and actuation state in a deterministic grid around center
    /// to verify zero destructive tile changes across Portents and Outriders events.
    /// </summary>
    private static long EventsLab_SampleTileHash(Vector2 worldPos, int radiusTiles)
    {
        int cx = (int)(worldPos.X / 16f);
        int cy = (int)(worldPos.Y / 16f);
        int minX = Math.Max(10, cx - radiusTiles);
        int maxX = Math.Min(Main.maxTilesX - 10, cx + radiusTiles);
        int minY = Math.Max(10, cy - radiusTiles);
        int maxY = Math.Min(Main.maxTilesY - 10, cy + radiusTiles);

        unchecked
        {
            long hash = 1469598103934665603L;
            for (int x = minX; x <= maxX; x += 2)
            {
                for (int y = minY; y <= maxY; y += 2)
                {
                    Tile t = Main.tile[x, y];
                    long v = (t.HasUnactuatedTile ? 1L : 0L)
                        | ((long)t.TileType << 1)
                        | ((long)t.WallType << 17);
                    hash ^= v;
                    hash *= 1099511628211L;
                }
            }
            return hash;
        }
    }

    private static List<Vector2> EventsLab_FindRealDungeonSpots(int maxResults)
    {
        var scored = new List<(int score, Vector2 feet)>();
        int minY = Math.Max(64, (int)Main.worldSurface + 14);
        int maxY = Math.Min(Main.maxTilesY - 130, (int)Main.worldSurface + 340);

        int xStart = Main.dungeonX > 100 ? Math.Max(64, Main.dungeonX - 240) : 64;
        int xEnd = Main.dungeonX > 100 ? Math.Min(Main.maxTilesX - 64, Main.dungeonX + 240) : Main.maxTilesX - 64;

        EventsLab_ScanDungeonBox(xStart, xEnd, minY, maxY, scored);
        if (scored.Count == 0 && Main.dungeonX > 100)
            EventsLab_ScanDungeonBox(64, Main.maxTilesX - 64, minY, maxY, scored);

        return EventsLab_SelectSpacedCandidates(scored, maxResults, 240f);
    }

    private static void EventsLab_ScanDungeonBox(int xStart, int xEnd, int minY, int maxY, List<(int score, Vector2 feet)> scored)
    {
        for (int tx = xStart; tx <= xEnd; tx += 3)
        {
            for (int ty = minY; ty <= maxY; ty += 3)
            {
                Tile wallCheck = Main.tile[tx, ty - 1];
                if (wallCheck.WallType >= WallID.Count || !Main.wallDungeon[wallCheck.WallType])
                    continue;
                Tile headWall = Main.tile[tx, ty - 2];
                if (headWall.WallType >= WallID.Count || !Main.wallDungeon[headWall.WallType])
                    continue;

                Tile floor = Main.tile[tx, ty + 1];
                if (!floor.HasUnactuatedTile || !Main.tileSolid[floor.TileType] || floor.TileType == TileID.Spikes)
                    continue;

                if (!EventsLab_IsOpenAirPocket(tx, ty, 1, 3))
                    continue;

                int bricks = 0;
                int openRoom = 0;
                for (int dx = -18; dx <= 18; dx += 3)
                {
                    for (int dy = -14; dy <= 14; dy += 3)
                    {
                        int sx = tx + dx;
                        int sy = ty + dy;
                        if (!WorldGen.InWorld(sx, sy, 20)) continue;
                        Tile st = Main.tile[sx, sy];
                        if (st.HasUnactuatedTile && st.TileType < TileID.Count && Main.tileDungeon[st.TileType])
                            bricks++;
                        else if (!st.HasUnactuatedTile && st.LiquidAmount == 0 && st.WallType < WallID.Count && Main.wallDungeon[st.WallType])
                            openRoom++;
                    }
                }

                if (bricks >= 12)
                    scored.Add((bricks * 2 + openRoom, new Vector2((tx + 0.5f) * 16f, (ty + 1) * 16f)));
            }
        }
    }

    private static List<Vector2> EventsLab_FindRealJungleSpots(int maxResults)
    {
        var scored = new List<(int score, Vector2 feet)>();
        int surfMinY = Math.Max(64, (int)Main.worldSurface - 180);
        int surfMaxY = Math.Min(Main.maxTilesY - 140, (int)Main.worldSurface + 45);

        // Pass 1: open surface Jungle clearings (cleanest air room for Hive cysts & core)
        for (int tx = 76; tx <= Main.maxTilesX - 76; tx += 4)
        {
            for (int ty = surfMinY; ty <= surfMaxY; ty++)
            {
                Tile floor = Main.tile[tx, ty + 1];
                if (!floor.HasUnactuatedTile || !Main.tileSolid[floor.TileType])
                    continue;

                if (floor.TileType == TileID.JungleGrass && EventsLab_IsOpenAirPocket(tx, ty, 2, 4))
                {
                    int density = EventsLab_ScoreJungleDensity(tx, ty);
                    if (density >= 8)
                        scored.Add((density + 40, new Vector2((tx + 0.5f) * 16f, (ty + 1) * 16f)));
                }
                break; // Hit top surface solid tile in this column
            }
        }

        // Pass 2: underground Jungle caverns if no surface clearing found
        if (scored.Count == 0)
        {
            int ugMinY = Math.Max(64, (int)Main.worldSurface + 10);
            int ugMaxY = Math.Min(Main.maxTilesY - 140, (int)Main.rockLayer + 160);
            for (int tx = 76; tx <= Main.maxTilesX - 76; tx += 5)
            {
                for (int ty = ugMinY; ty <= ugMaxY; ty += 4)
                {
                    Tile floor = Main.tile[tx, ty + 1];
                    if (!floor.HasUnactuatedTile || !Main.tileSolid[floor.TileType])
                        continue;
                    if (floor.TileType != TileID.JungleGrass && floor.TileType != TileID.Hive)
                        continue;
                    if (!EventsLab_IsOpenAirPocket(tx, ty, 1, 3))
                        continue;

                    int density = EventsLab_ScoreJungleDensity(tx, ty);
                    if (density >= 10)
                        scored.Add((density, new Vector2((tx + 0.5f) * 16f, (ty + 1) * 16f)));
                }
            }
        }

        return EventsLab_SelectSpacedCandidates(scored, maxResults, 320f);
    }

    private static int EventsLab_ScoreJungleDensity(int tx, int ty)
    {
        int count = 0;
        for (int dx = -24; dx <= 24; dx += 3)
        {
            for (int dy = -16; dy <= 16; dy += 3)
            {
                int sx = tx + dx;
                int sy = ty + dy;
                if (!WorldGen.InWorld(sx, sy, 20)) continue;
                Tile st = Main.tile[sx, sy];
                if (!st.HasUnactuatedTile) continue;
                ushort tt = st.TileType;
                if (tt == TileID.JungleGrass || tt == TileID.JungleVines || tt == TileID.JunglePlants
                    || tt == TileID.JunglePlants2 || tt == TileID.Hive || tt == TileID.LihzahrdBrick
                    || tt == TileID.LivingMahogany)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static bool EventsLab_IsOpenAirPocket(int tx, int ty, int halfWidth, int heightUp)
    {
        for (int dx = -halfWidth; dx <= halfWidth; dx++)
        {
            for (int dy = -heightUp; dy <= 0; dy++)
            {
                int sx = tx + dx;
                int sy = ty + dy;
                if (!WorldGen.InWorld(sx, sy, 42)) return false;
                Tile t = Main.tile[sx, sy];
                if ((t.HasUnactuatedTile && Main.tileSolid[t.TileType]) || t.LiquidAmount > 0)
                    return false;
            }
        }
        return true;
    }

    private static List<Vector2> EventsLab_SelectSpacedCandidates(
        List<(int score, Vector2 feet)> scored, int maxResults, float minSpacing)
    {
        scored.Sort((a, b) => b.score.CompareTo(a.score));
        var chosen = new List<Vector2>(maxResults);
        float minSq = minSpacing * minSpacing;
        foreach (var (_, feet) in scored)
        {
            bool tooClose = false;
            for (int i = 0; i < chosen.Count; i++)
            {
                if (chosen[i].DistanceSQ(feet) < minSq)
                {
                    tooClose = true;
                    break;
                }
            }
            if (!tooClose)
            {
                chosen.Add(feet);
                if (chosen.Count >= maxResults)
                    break;
            }
        }
        return chosen;
    }
}
