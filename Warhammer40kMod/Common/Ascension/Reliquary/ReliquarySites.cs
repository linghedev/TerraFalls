using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Necrons;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace Warhammer40kMod.Common.Ascension;

public sealed partial class ReliquarySystem
{
    private const int CityRouteWindowTicks = 35 * 60;
    private const int CathedralFlameDuration = 28 * 60;
    private const int HiveHatchTicks = 26 * 60;
    private const int TombReanimTicks = 210; // 3.5 seconds to counter

    // =========================================================================
    // Landmark Layout Construction using Conquest.Site(s) + Conquest.Post(f)
    // =========================================================================
    private void BuildSiteLayout(int site, Vector2 sitePos)
    {
        var posts = new (Vector2 pos, int faction)[12];
        int postCount = ReliquaryData.CollectSitePosts(site, sitePos, posts);

        Vector2 PickPos(int slot, out sbyte factionId)
        {
            if (slot >= 0 && slot < postCount)
            {
                factionId = (sbyte)posts[slot].faction;
                return posts[slot].pos;
            }
            factionId = -1;
            return ReliquaryData.FallbackStation(sitePos, slot);
        }

        Vector2 OffsetOnFloor(Vector2 basePos, float dx)
        {
            Vector2 probe = basePos + new Vector2(dx, -8f);
            return ReliquaryData.TryFindFloor(probe, out Vector2 floor, 6, 10) ? floor : basePos + new Vector2(dx, 0f);
        }

        int AddNode(ReliquaryNode node)
        {
            if (NodeCount >= ReliquaryData.MaxNodes) return -1;
            int idx = NodeCount++;
            Nodes[idx] = node;
            return idx;
        }

        switch (site)
        {
            case (int)ReliquarySite.City:
            {
                // City: Watch-Chart Clue at Site(0), 3 Harmonic Watch-Bells across 3 Posts, Cache at Site(0) or 4th Post
                ObjectiveCount = 0;
                ObjectiveGoal = 3;
                AuxValue = 0;  // active resonance ticks
                AuxTimer = 0;  // next required bell index (0 -> 1 -> 2)

                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Clue,
                    Position = OffsetOnFloor(sitePos, -64f),
                    FactionId = -1
                });

                int bell0 = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.CityBell,
                    Position = PickPos(0, out sbyte f0),
                    FactionId = f0,
                    Param = 0,
                    LinkIndex = -1
                });
                int bell1 = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.CityBell,
                    Position = PickPos(1, out sbyte f1),
                    FactionId = f1,
                    Param = 1,
                    LinkIndex = -1
                });
                int bell2 = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.CityBell,
                    Position = PickPos(2, out sbyte f2),
                    FactionId = f2,
                    Param = 2,
                    LinkIndex = -1
                });

                // Link route sequence: bell0 -> bell1 -> bell2
                if (bell0 >= 0 && bell1 >= 0) Nodes[bell0].LinkIndex = (sbyte)bell1;
                if (bell1 >= 0 && bell2 >= 0) Nodes[bell1].LinkIndex = (sbyte)bell2;

                Vector2 cachePos = postCount >= 4 ? PickPos(3, out sbyte fc) : OffsetOnFloor(sitePos, 56f);
                sbyte cacheFac = postCount >= 4 ? (sbyte)posts[3].faction : (sbyte)-1;
                int cacheIdx = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Cache,
                    Position = cachePos,
                    FactionId = cacheFac,
                    State = 0
                });
                if (bell2 >= 0 && cacheIdx >= 0) Nodes[bell2].LinkIndex = (sbyte)cacheIdx;
                break;
            }

            case (int)ReliquarySite.Cathedral:
            {
                // Cathedral: Missal Clue + Eternal Brazier at Site(1), 3 Cold Sanctum Censers at Posts, Cache at 4th Post or Site(1)
                ObjectiveCount = 0;
                ObjectiveGoal = 3;
                AuxValue = 100; // Faith 0..100
                AuxTimer = 0;   // active flame bearers count

                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Clue,
                    Position = OffsetOnFloor(sitePos, -72f),
                    FactionId = -1
                });
                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.CathedralBrazier,
                    Position = sitePos,
                    FactionId = -1,
                    State = 1
                });

                for (int c = 0; c < 3; c++)
                {
                    Vector2 cPos = PickPos(c, out sbyte cf);
                    AddNode(new ReliquaryNode
                    {
                        Kind = ReliquaryNodeKind.CathedralCenser,
                        Position = cPos,
                        FactionId = cf,
                        State = 0,
                        Param = (byte)c
                    });
                }

                Vector2 cachePos = postCount >= 4 ? PickPos(3, out sbyte fCache) : OffsetOnFloor(sitePos, 74f);
                sbyte cacheFac = postCount >= 4 ? (sbyte)posts[3].faction : (sbyte)-1;
                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Cache,
                    Position = cachePos,
                    FactionId = cacheFac,
                    State = 0
                });
                _hazardTimer = 180;
                break;
            }

            case (int)ReliquarySite.Works:
            {
                // Works (Factory): Cog-Slate Clue + Central Dynamo at Site(2), 3 Substation Breakers + 1 Stabilizer at 4 Posts, Cache at Site(2)
                ObjectiveCount = 0;  // Grid MW (0..12)
                ObjectiveGoal = 12;
                AuxValue = 0;        // Spin-up sync 0..100%
                AuxTimer = -1;       // Active Surge Fault node index (-1 = none)

                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Clue,
                    Position = OffsetOnFloor(sitePos, -76f),
                    FactionId = -1
                });
                int dynamoIdx = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.WorksDynamo,
                    Position = sitePos,
                    FactionId = -1,
                    State = 0
                });

                // 3 linked substation breakers (A=Main Feed, B=Smelter Coil, C=Turbine Bus)
                int b0 = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.WorksBreaker,
                    Position = PickPos(0, out sbyte fb0),
                    FactionId = fb0,
                    Param = 0,
                    LinkIndex = (sbyte)dynamoIdx
                });
                int b1 = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.WorksBreaker,
                    Position = PickPos(1, out sbyte fb1),
                    FactionId = fb1,
                    Param = 1,
                    LinkIndex = (sbyte)b0
                });
                int b2 = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.WorksBreaker,
                    Position = PickPos(2, out sbyte fb2),
                    FactionId = fb2,
                    Param = 2,
                    LinkIndex = (sbyte)b0
                });

                // Stabilizer Vault at Post 3 (linked to Dynamo)
                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.WorksStabilizer,
                    Position = PickPos(3, out sbyte fStab),
                    FactionId = fStab,
                    State = 0,
                    LinkIndex = (sbyte)dynamoIdx
                });

                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Cache,
                    Position = OffsetOnFloor(sitePos, 74f),
                    FactionId = -1,
                    State = 0
                });
                _hazardTimer = 210;
                break;
            }

            case (int)ReliquarySite.Hive:
            {
                // Hive: Auspex Clue at Site(3), 4 Pulsing Egg Clutches at Posts, Cache at Site(3) or 5th Post
                ObjectiveCount = 0;
                ObjectiveGoal = 4;
                AuxValue = -1; // maturing clutch node index
                AuxTimer = 0;  // hatch timer ticks

                int eggHp = ReliquaryData.ScaledNodeHp(190, 360);

                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Clue,
                    Position = OffsetOnFloor(sitePos, -64f),
                    FactionId = -1
                });

                int firstClutch = -1;
                for (int c = 0; c < 4; c++)
                {
                    Vector2 ePos = PickPos(c, out sbyte ef);
                    int idx = AddNode(new ReliquaryNode
                    {
                        Kind = ReliquaryNodeKind.HiveClutch,
                        Position = ePos,
                        FactionId = ef,
                        State = 0,
                        Param = (byte)c,
                        Hp = (short)eggHp,
                        MaxHp = (short)eggHp,
                        Timer = 0
                    });
                    if (c == 0) firstClutch = idx;
                }

                // First clutch starts maturing immediately so the Hive feels alive right away!
                if (firstClutch >= 0)
                {
                    Nodes[firstClutch].State = 1;
                    Nodes[firstClutch].Timer = HiveHatchTicks;
                    AuxValue = firstClutch;
                    AuxTimer = HiveHatchTicks;
                }

                Vector2 cachePos = postCount >= 5 ? PickPos(4, out sbyte fCache) : OffsetOnFloor(sitePos, 64f);
                sbyte cacheFac = postCount >= 5 ? (sbyte)posts[4].faction : (sbyte)-1;
                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Cache,
                    Position = cachePos,
                    FactionId = cacheFac,
                    State = 0
                });
                _spawnTimer = 140;
                break;
            }

            case (int)ReliquarySite.Tomb:
            {
                // Tomb: Dimensional Stele Clue, 2 Paired Folding-Space Monolith Gates + Phase Prism Switch,
                //       3 Reanimation Crypt Pylons tethered to Tomb Guardians, and Tesseract Cache!
                ObjectiveCount = 0; // Pylons shattered (0..3)
                ObjectiveGoal = 3;
                AuxValue = 0;       // Reanimations Countered count!
                AuxTimer = 0;       // Active Reanimation Fluxes right now

                int pylonHp = ReliquaryData.ScaledNodeHp(230, 420);

                // Node 0: Dimensional Stele Clue at Site(4)
                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Clue,
                    Position = OffsetOnFloor(sitePos, -72f),
                    FactionId = -1
                });

                // Gate Pair 0 (Emerald, ACTIVE immediately): Site(4)+86 <-> Post 0
                Vector2 g0Pos = OffsetOnFloor(sitePos, 86f);
                Vector2 p0Pos = PickPos(0, out sbyte fp0);
                int g0A = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.TombGate,
                    Position = g0Pos,
                    FactionId = -1,
                    State = 1,
                    Param = 0 // Pair 0 (Diamond)
                });
                int g0B = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.TombGate,
                    Position = OffsetOnFloor(p0Pos, -48f),
                    FactionId = fp0,
                    State = 1,
                    Param = 0
                });
                if (g0A >= 0 && g0B >= 0)
                {
                    Nodes[g0A].LinkIndex = (sbyte)g0B;
                    Nodes[g0B].LinkIndex = (sbyte)g0A;
                }

                // Gate Pair 1 (Gold-Teal, starts Phase-Locked until Prism Switch at Post 0 is aligned!): Post 1 <-> Post 2
                Vector2 p1Pos = PickPos(1, out sbyte fp1);
                Vector2 p2Pos = PickPos(2, out sbyte fp2);
                int g1A = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.TombGate,
                    Position = OffsetOnFloor(p1Pos, -48f),
                    FactionId = fp1,
                    State = 0, // Phase-locked!
                    Param = 1  // Pair 1 (Triangle)
                });
                int g1B = AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.TombGate,
                    Position = OffsetOnFloor(p2Pos, -48f),
                    FactionId = fp2,
                    State = 0,
                    Param = 1
                });
                if (g1A >= 0 && g1B >= 0)
                {
                    Nodes[g1A].LinkIndex = (sbyte)g1B;
                    Nodes[g1B].LinkIndex = (sbyte)g1A;
                }

                // Phase Prism Switch placed beside Gate 0B (Post 0) so players fold through Gate 0 to unlock Gate 1!
                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.TombPhasePrism,
                    Position = OffsetOnFloor(p0Pos, 54f),
                    FactionId = fp0,
                    State = 0,
                    LinkIndex = (sbyte)g1A
                });

                // 3 Reanimation Crypt Pylons placed across Tomb Posts (using Posts 3,4,5 if available, else 0,1,2)
                int pStart = postCount >= 6 ? 3 : 0;
                for (int k = 0; k < 3; k++)
                {
                    Vector2 pyPos = PickPos(pStart + k, out sbyte fPy);
                    if (pStart == 0) pyPos = OffsetOnFloor(pyPos, 28f);
                    AddNode(new ReliquaryNode
                    {
                        Kind = ReliquaryNodeKind.TombPylon,
                        Position = pyPos,
                        FactionId = fPy,
                        State = 0,
                        Param = (byte)k,
                        Hp = (short)pylonHp,
                        MaxHp = (short)pylonHp
                    });
                }

                // Tesseract Reliquary Cache at Site(4) central dais
                AddNode(new ReliquaryNode
                {
                    Kind = ReliquaryNodeKind.Cache,
                    Position = sitePos,
                    FactionId = -1,
                    State = 0
                });

                // Spawn initial Tomb crypt guardians linked to Pylons
                SpawnTombWave(2);
                _spawnTimer = 260;
                break;
            }
        }
    }

    // =========================================================================
    // Clue Inspection Messages (dynamically names real Post Factions!)
    // =========================================================================
    private void SendClueText(Player p)
    {
        Color accent = ReliquaryData.SiteAccent(SiteId);
        switch (SiteId)
        {
            case (int)ReliquarySite.City:
            {
                string b0 = FindBellLoc(0);
                string b1 = FindBellLoc(1);
                string b2 = FindBellLoc(2);
                Words.Tell(p, "Ascension.Reliquary.ClueCity", accent, b0, b1, b2);
                break;
            }
            case (int)ReliquarySite.Cathedral:
                Words.Tell(p, "Ascension.Reliquary.ClueCathedral", accent);
                break;
            case (int)ReliquarySite.Works:
                Words.Tell(p, "Ascension.Reliquary.ClueWorks", accent);
                break;
            case (int)ReliquarySite.Hive:
                Words.Tell(p, "Ascension.Reliquary.ClueHive", accent);
                break;
            case (int)ReliquarySite.Tomb:
                Words.Tell(p, "Ascension.Reliquary.ClueTomb", accent);
                break;
        }
    }

    private string FindBellLoc(int param)
    {
        for (int i = 0; i < NodeCount; i++)
            if (Nodes[i].Kind == ReliquaryNodeKind.CityBell && Nodes[i].Param == param)
                return FormatNodeLocation(Nodes[i]);
        return Words.Text("Ascension.Reliquary.Site0");
    }

    // =========================================================================
    // Per-Tick Site Simulation
    // =========================================================================
    private void UpdateSiteLogic(Player leader, int partyCount)
    {
        if (Phase != ReliquaryPhase.Active) return;

        switch (SiteId)
        {
            case (int)ReliquarySite.City:
                UpdateCity(leader);
                break;
            case (int)ReliquarySite.Cathedral:
                UpdateCathedral(leader);
                break;
            case (int)ReliquarySite.Works:
                UpdateWorks(leader);
                break;
            case (int)ReliquarySite.Hive:
                UpdateHive(leader, partyCount);
                break;
            case (int)ReliquarySite.Tomb:
                UpdateTomb(leader, partyCount);
                break;
        }
    }

    // ----- Site 0: City (Bells & Watch-Routes) -----
    private void UpdateCity(Player leader)
    {
        if (AuxValue > 0)
        {
            AuxValue--;

            // Grant Watch-Route Stride to players traversing along the active lit route
            if (Tick % 20 == 0)
            {
                int prevBell = FindBellNode(Math.Max(0, AuxTimer - 1));
                int nextBell = FindBellNode(AuxTimer);
                if (prevBell >= 0 && nextBell >= 0)
                {
                    Vector2 a = Nodes[prevBell].Position - Vector2.UnitY * 24f;
                    Vector2 b = Nodes[nextBell].Position - Vector2.UnitY * 24f;
                    foreach (Player p in Main.ActivePlayers)
                    {
                        if (!IsParticipant(p)) continue;
                        if (DistanceToSegment(p.Center, a, b) <= 135f)
                            p.AddBuff(ModContent.BuffType<ReliquaryStrideBuff>(), 90);
                    }
                }
            }

            if (AuxValue <= 0 && ObjectiveCount < ObjectiveGoal)
            {
                // Resonance faded cleanly — reset bell chain safely so player can re-ring
                for (int i = 0; i < NodeCount; i++)
                    if (Nodes[i].Kind == ReliquaryNodeKind.CityBell) Nodes[i].State = 0;
                ObjectiveCount = 0;
                AuxTimer = 0;
                Words.Announce("Ascension.Reliquary.MsgCityFaded", Color.Orange);
                SyncState(ReliquaryCue.BellWrong, SiteOrigin, 0);
            }
        }
    }

    private int FindBellNode(int bellParam)
    {
        for (int i = 0; i < NodeCount; i++)
            if (Nodes[i].Kind == ReliquaryNodeKind.CityBell && Nodes[i].Param == bellParam)
                return i;
        return -1;
    }

    // ----- Site 1: Cathedral (Sacred Fire & Faith) -----
    private void UpdateCathedral(Player leader)
    {
        int bearers = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!IsParticipant(p)) continue;
            var rp = p.GetModPlayer<ReliquaryPlayer>();

            // Auto-refill flame if standing right beside the Eternal Brazier or any lit Censer
            for (int i = 0; i < NodeCount; i++)
            {
                ref readonly var n = ref Nodes[i];
                bool isLitSource = n.Kind == ReliquaryNodeKind.CathedralBrazier ||
                    (n.Kind == ReliquaryNodeKind.CathedralCenser && n.State == 1);
                if (!isLitSource) continue;

                if (Vector2.DistanceSquared(p.Center, n.Position - Vector2.UnitY * 24f) <= 90f * 90f)
                {
                    if (rp.FlameTicks < CathedralFlameDuration - 120)
                    {
                        rp.FlameTicks = CathedralFlameDuration;
                        p.AddBuff(ModContent.BuffType<ReliquaryFlameBuff>(), CathedralFlameDuration);
                    }
                    if (Tick % 30 == 0 && AuxValue < 100)
                        AuxValue = Math.Min(100, AuxValue + 2);
                }
            }

            // Auto-ignite a cold censer when standing right next to it carrying Sacred Flame for 1s!
            if (rp.FlameTicks > 0)
            {
                bearers++;
                if (Tick % 12 == 0)
                    p.AddBuff(ModContent.BuffType<ReliquaryFlameBuff>(), Math.Max(30, rp.FlameTicks));

                for (int i = 0; i < NodeCount; i++)
                {
                    if (Nodes[i].Kind != ReliquaryNodeKind.CathedralCenser || Nodes[i].State != 0) continue;
                    if (Vector2.DistanceSquared(p.Center, Nodes[i].Position - Vector2.UnitY * 24f) <= 78f * 78f)
                    {
                        Nodes[i].Timer += 2;
                        if (Nodes[i].Timer >= 60)
                        {
                            IgniteCenser(p, i);
                            break;
                        }
                    }
                }
            }
        }
        AuxTimer = bearers;

        // Periodically spawn a visible Warp Cinder Pool along cathedral aisles near participants
        if (--_hazardTimer <= 0)
        {
            _hazardTimer = 260;
            Vector2 poolSpot = leader.Bottom + new Vector2(Main.rand.Next(-220, 221), 0f);
            if (ReliquaryData.TryFindFloor(poolSpot, out Vector2 floor, 8, 12))
                AddHazard(1, floor, floor, 320);
        }

        // Warp Cinder Pools drain Faith & Flame if stood in
        if (Tick % 20 == 0)
        {
            ulong stamp = Main.GameUpdateCount + 1UL;
            for (int h = 0; h < ReliquaryData.MaxHazards; h++)
            {
                if (!Hazards[h].Active || Hazards[h].Kind != 1) continue;
                foreach (Player p in Main.ActivePlayers)
                {
                    if (!IsParticipant(p)) continue;
                    if (MathF.Abs(p.Bottom.X - Hazards[h].Start.X) <= 58f &&
                        MathF.Abs(p.Bottom.Y - Hazards[h].Start.Y) <= 44f)
                    {
                        if ((uint)p.whoAmI >= Main.maxPlayers || _cinderPoolStamp[p.whoAmI] == stamp) continue;
                        _cinderPoolStamp[p.whoAmI] = stamp;

                        AuxValue = Math.Max(0, AuxValue - 5);
                        var rp = p.GetModPlayer<ReliquaryPlayer>();
                        if (rp.FlameTicks > 0) rp.FlameTicks = Math.Max(0, rp.FlameTicks - 90);
                        p.AddBuff(BuffID.ShadowFlame, 60);
                        if (Main.netMode == NetmodeID.Server)
                            NetMessage.SendData(MessageID.AddPlayerBuff, number: p.whoAmI, number2: BuffID.ShadowFlame, number3: 60);
                        SyncState(ReliquaryCue.FaithDrain, p.Center, 0);
                    }
                }
            }
        }
    }

    private void IgniteCenser(Player p, int idx)
    {
        Nodes[idx].State = 1;
        Nodes[idx].Timer = 0;
        ObjectiveCount++;
        AuxValue = Math.Min(100, AuxValue + 20);
        var rp = p.GetModPlayer<ReliquaryPlayer>();
        rp.FlameTicks = CathedralFlameDuration;
        p.AddBuff(ModContent.BuffType<ReliquaryFlameBuff>(), CathedralFlameDuration);

        Words.Announce("Ascension.Reliquary.MsgCenserLit", ReliquaryData.SiteAccent(1),
            FormatNodeLocation(Nodes[idx]), ObjectiveCount, ObjectiveGoal);
        SyncState(ReliquaryCue.CenserLit, Nodes[idx].Position, (byte)ObjectiveCount);

        if (ObjectiveCount >= ObjectiveGoal)
        {
            UnlockCache();
            return;
        }

        // Spawn a small Faith Vigil ambush of warp acolytes
        if (CountActiveGuardians() < 4)
        {
            int t1 = Main.rand.NextBool() ? ModContent.NPCType<TzeentchPinkHorror>() : ModContent.NPCType<SlaaneshDaemonette>();
            SpawnGuardian(t1, Nodes[idx].Position + new Vector2(-95f, 0f));
            SpawnGuardian(ModContent.NPCType<ChaosSpaceMarine>(), Nodes[idx].Position + new Vector2(95f, 0f), hpScale: 0.85f);
        }
    }

    // ----- Site 2: Works / Factory (Power Network) -----
    private void UpdateWorks(Player leader)
    {
        // Recalculate power grid MW based on connected substations
        int mw = ComputeWorksPower();
        ObjectiveCount = mw;

        int stabIdx = FindNodeByKind(ReliquaryNodeKind.WorksStabilizer);
        if (stabIdx >= 0)
        {
            if (Nodes[stabIdx].State == 0 && mw >= ObjectiveGoal)
                Nodes[stabIdx].State = 1; // Ready to engage!
            else if (Nodes[stabIdx].State == 1 && mw < ObjectiveGoal)
                Nodes[stabIdx].State = 0;

            // Spinning up grid synchronization!
            if (Nodes[stabIdx].State == 2)
            {
                if (Tick % 12 == 0)
                {
                    int gain = AuxTimer >= 0 ? 1 : 2; // Fault slows spin-up until vented
                    AuxValue = Math.Min(100, AuxValue + gain);
                }

                // Trigger a visible Surge Fault on an energized breaker halfway through spin-up
                if (AuxTimer < 0 && AuxValue is >= 32 and <= 74 && Tick % 180 == 0)
                {
                    for (int i = 0; i < NodeCount; i++)
                    {
                        if (Nodes[i].Kind == ReliquaryNodeKind.WorksBreaker && Nodes[i].State == 1)
                        {
                            Nodes[i].State = 2; // Surge Fault!
                            AuxTimer = i;
                            Words.Announce("Ascension.Reliquary.MsgWorksFault", Color.OrangeRed, FormatNodeLocation(Nodes[i]));
                            SyncState(ReliquaryCue.GridFault, Nodes[i].Position, (byte)i);
                            break;
                        }
                    }
                }

                // Spawn hijacked factory servitor/raider wave during spin-up
                if (--_spawnTimer <= 0 && CountActiveGuardians() < 4)
                {
                    _spawnTimer = 260;
                    Vector2 spot = Nodes[stabIdx].Position + new Vector2(Main.rand.NextBool() ? -140f : 140f, 0f);
                    int kind = Main.rand.NextBool() ? ModContent.NPCType<Berserker>() : ModContent.NPCType<RubricMarine>();
                    SpawnGuardian(kind, spot, hpScale: 0.82f);
                    SpawnGuardian(ModContent.NPCType<Scarab>(), spot + new Vector2(0f, -48f), hpScale: 0.9f);
                }

                // Periodic telegraphed Conduit Arc between energized substations
                if (--_hazardTimer <= 0)
                {
                    _hazardTimer = 220;
                    int dynamoIdx = FindNodeByKind(ReliquaryNodeKind.WorksDynamo);
                    for (int i = 0; i < NodeCount; i++)
                    {
                        if (Nodes[i].Kind == ReliquaryNodeKind.WorksBreaker && Nodes[i].State >= 1 && dynamoIdx >= 0)
                        {
                            AddHazard(2, Nodes[dynamoIdx].Position - Vector2.UnitY * 36f,
                                Nodes[i].Position - Vector2.UnitY * 36f, 110);
                            SyncState(ReliquaryCue.GridArc, Nodes[i].Position, (byte)i);
                            break;
                        }
                    }
                }

                if (AuxValue >= 100)
                {
                    Nodes[stabIdx].State = 3;
                    AuxTimer = -1;
                    UnlockCache();
                }
            }
        }
    }

    private int ComputeWorksPower()
    {
        bool feedOn = false;
        int mw = 0;
        for (int i = 0; i < NodeCount; i++)
        {
            if (Nodes[i].Kind == ReliquaryNodeKind.WorksBreaker && Nodes[i].Param == 0 && Nodes[i].State >= 1)
                feedOn = true;
        }
        for (int i = 0; i < NodeCount; i++)
        {
            if (Nodes[i].Kind != ReliquaryNodeKind.WorksBreaker || Nodes[i].State == 0) continue;
            if (Nodes[i].Param == 0) mw += 4;
            else mw += feedOn ? 4 : 2;
        }
        return Math.Min(ObjectiveGoal, mw);
    }

    // ----- Site 3: Hive (Brood Egg Clutches) -----
    private void UpdateHive(Player leader, int partyCount)
    {
        // Find or advance the active maturing Egg Clutch
        int maturing = AuxValue;
        if (maturing < 0 || maturing >= NodeCount || Nodes[maturing].Kind != ReliquaryNodeKind.HiveClutch ||
            Nodes[maturing].State == 3)
        {
            maturing = -1;
            for (int i = 0; i < NodeCount; i++)
            {
                if (Nodes[i].Kind == ReliquaryNodeKind.HiveClutch && Nodes[i].State < 3)
                {
                    maturing = i;
                    Nodes[i].State = 1;
                    Nodes[i].Timer = HiveHatchTicks;
                    break;
                }
            }
            AuxValue = maturing;
        }

        if (maturing >= 0)
        {
            if (Nodes[maturing].Timer > 0)
                Nodes[maturing].Timer--;
            AuxTimer = Nodes[maturing].Timer;

            if (Nodes[maturing].Timer <= 0)
            {
                // Clutch hatched! Spawn brood reinforcement and reset hatch timer so it remains a threat until purged
                Nodes[maturing].State = 2; // Hatched brood sac (still must be purged!)
                Nodes[maturing].Timer = HiveHatchTicks;
                AuxTimer = HiveHatchTicks;

                if (CountActiveGuardians() < 6)
                {
                    Vector2 at = Nodes[maturing].Position;
                    SpawnGuardian(ModContent.NPCType<TyranidHormagaunt>(), at + new Vector2(-42f, 0f), (sbyte)maturing, 0.85f);
                    SpawnGuardian(ModContent.NPCType<Termagant>(), at + new Vector2(42f, 0f), (sbyte)maturing, 0.85f);
                    if (ObjectiveCount >= 2)
                        SpawnGuardian(ModContent.NPCType<TyranidWarrior>(), at, (sbyte)maturing, 0.85f);
                }

                Words.Announce("Ascension.Reliquary.MsgHiveHatched", Color.OrangeRed, FormatNodeLocation(Nodes[maturing]));
                SyncState(ReliquaryCue.EggHatch, Nodes[maturing].Position, (byte)maturing);
            }
        }
        else
        {
            AuxTimer = 0;
        }

        // Light ambient Hive patrol
        if (--_spawnTimer <= 0 && CountActiveGuardians() < 3 + Math.Min(2, partyCount))
        {
            _spawnTimer = 320;
            if (maturing >= 0)
            {
                int type = Main.rand.NextBool() ? ModContent.NPCType<TyranidHormagaunt>() : ModContent.NPCType<Termagant>();
                SpawnGuardian(type, Nodes[maturing].Position + new Vector2(Main.rand.Next(-90, 91), 0f), (sbyte)maturing, 0.85f);
            }
        }
    }

    // ----- Site 4: Tomb (Folding-Space Gates & Reanimation Counter) -----
    private void UpdateTomb(Player leader, int partyCount)
    {
        // Tick active Reanimation Fluxes!
        int activeFluxes = 0;
        for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
        {
            if (!Fluxes[f].Active) continue;

            // If its source Pylon was shattered, collapse the flux immediately!
            int src = Fluxes[f].SourcePylonNode;
            if (src < 0 || src >= NodeCount || Nodes[src].State != 0)
            {
                Fluxes[f].Active = false;
                continue;
            }

            Fluxes[f].TicksLeft--;
            if (Fluxes[f].TicksLeft <= 0)
            {
                // Uncountered Reanimation completed — Necron guardian rises again!
                Vector2 revivePos = Fluxes[f].Position;
                int reviveType = Fluxes[f].NpcType;
                sbyte srcPylon = Fluxes[f].SourcePylonNode;
                Fluxes[f].Active = false;

                if (CountActiveGuardians() < 6)
                {
                    SpawnGuardian(reviveType, revivePos, srcPylon, hpScale: 0.72f);
                    Words.Announce("Ascension.Reliquary.MsgTombRevived", ReliquaryData.SiteAccent(4));
                    SyncState(ReliquaryCue.ReanimComplete, revivePos, (byte)Math.Max(0, (int)srcPylon));
                }
                continue;
            }

            activeFluxes++;
        }
        AuxTimer = activeFluxes;

        // Keep Tomb Guardians active while Pylons stand
        if (--_spawnTimer <= 0 && ObjectiveCount < ObjectiveGoal)
        {
            _spawnTimer = 300;
            if (CountActiveGuardians() + activeFluxes < 3 + Math.Min(2, partyCount))
                SpawnTombWave(1);
        }
    }

    private void SpawnTombWave(int count)
    {
        for (int k = 0; k < count; k++)
        {
            int pylon = FindRandomIntactPylon();
            if (pylon < 0) return;

            int roll = Main.rand.Next(3);
            int npcType = roll switch
            {
                0 => ModContent.NPCType<NecronWarrior>(),
                1 => ModContent.NPCType<FlayedOne>(),
                _ => ModContent.NPCType<Scarab>()
            };
            Vector2 pos = Nodes[pylon].Position + new Vector2(Main.rand.Next(-96, 97), roll == 2 ? -44f : 0f);
            SpawnGuardian(npcType, pos, (sbyte)pylon, hpScale: 0.85f);
        }
    }

    private int FindRandomIntactPylon()
    {
        Span<int> intact = stackalloc int[4];
        int n = 0;
        for (int i = 0; i < NodeCount && n < 4; i++)
            if (Nodes[i].Kind == ReliquaryNodeKind.TombPylon && Nodes[i].State == 0)
                intact[n++] = i;
        return n > 0 ? intact[Main.rand.Next(n)] : -1;
    }

    private int FindNearestIntactPylon(Vector2 from)
    {
        int best = -1;
        float bestSq = float.MaxValue;
        for (int i = 0; i < NodeCount; i++)
        {
            if (Nodes[i].Kind != ReliquaryNodeKind.TombPylon || Nodes[i].State != 0) continue;
            float dSq = Vector2.DistanceSquared(from, Nodes[i].Position);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = i;
            }
        }
        return best;
    }

    // =========================================================================
    // Node Interactions (Server / SP Authoritative)
    // =========================================================================
    private void InteractNode(Player p, int idx)
    {
        ref var node = ref Nodes[idx];

        switch (node.Kind)
        {
            case ReliquaryNodeKind.Clue:
                SendClueText(p);
                SyncState(ReliquaryCue.Clue, node.Position, (byte)idx);
                break;

            case ReliquaryNodeKind.Cache:
                if (Phase == ReliquaryPhase.CacheReady && node.State == 1)
                    OpenCache(p, idx);
                break;

            case ReliquaryNodeKind.CityBell:
                HandleCityBell(p, idx);
                break;

            case ReliquaryNodeKind.CathedralBrazier:
            {
                var rp = p.GetModPlayer<ReliquaryPlayer>();
                rp.FlameTicks = CathedralFlameDuration;
                p.AddBuff(ModContent.BuffType<ReliquaryFlameBuff>(), CathedralFlameDuration);
                AuxValue = Math.Min(100, AuxValue + 12);
                Words.Tell(p, "Ascension.Reliquary.MsgFlameDrawn", ReliquaryData.SiteAccent(1));
                SyncState(ReliquaryCue.FlameDraw, node.Position, 0);
                break;
            }

            case ReliquaryNodeKind.CathedralCenser:
            {
                var rp = p.GetModPlayer<ReliquaryPlayer>();
                if (node.State == 1)
                {
                    rp.FlameTicks = CathedralFlameDuration;
                    p.AddBuff(ModContent.BuffType<ReliquaryFlameBuff>(), CathedralFlameDuration);
                    Words.Tell(p, "Ascension.Reliquary.MsgFlameDrawn", ReliquaryData.SiteAccent(1));
                    SyncState(ReliquaryCue.FlameDraw, node.Position, 1);
                }
                else if (rp.FlameTicks > 0)
                {
                    IgniteCenser(p, idx);
                }
                else
                {
                    Words.Tell(p, "Ascension.Reliquary.MsgNeedFlame", Color.Orange);
                }
                break;
            }

            case ReliquaryNodeKind.WorksDynamo:
                Words.Tell(p, "Ascension.Reliquary.MsgWorksStatus", ReliquaryData.SiteAccent(2),
                    ObjectiveCount, ObjectiveGoal, AuxValue);
                SyncState(ReliquaryCue.Clue, node.Position, (byte)idx);
                break;

            case ReliquaryNodeKind.WorksBreaker:
                HandleWorksBreaker(p, idx);
                break;

            case ReliquaryNodeKind.WorksStabilizer:
                HandleWorksStabilizer(p, idx);
                break;

            case ReliquaryNodeKind.HiveClutch:
                if (node.State < 3)
                {
                    // Close-range bio-charge purge deals heavy chunk damage (or clears immediately if weakened)
                    int dmg = Math.Max(node.MaxHp / 2 + 12, 95);
                    DamageDestructibleNode(p, idx, dmg);
                }
                break;

            case ReliquaryNodeKind.TombGate:
                HandleTombGate(p, idx);
                break;

            case ReliquaryNodeKind.TombPhasePrism:
                if (node.State == 0)
                {
                    node.State = 1;
                    // Unlock Folding-Space Gate Pair 1!
                    for (int i = 0; i < NodeCount; i++)
                        if (Nodes[i].Kind == ReliquaryNodeKind.TombGate && Nodes[i].Param == 1)
                            Nodes[i].State = 1;

                    Words.Announce("Ascension.Reliquary.MsgTombGatesUnlocked", ReliquaryData.SiteAccent(4));
                    SyncState(ReliquaryCue.GateUnlock, node.Position, 1);
                }
                break;

            case ReliquaryNodeKind.TombPylon:
                if (node.State == 0)
                {
                    if (node.Timer > 0)
                    {
                        Words.Tell(p, "Ascension.Reliquary.MsgPylonCooling", Color.Silver);
                        return;
                    }
                    node.Timer = 110; // 1.8s pulse-disrupt cooldown
                    int disruptDmg = Math.Max(node.MaxHp * 38 / 100, 80);
                    DamageDestructibleNode(p, idx, disruptDmg);
                }
                break;
        }
    }

    private void HandleCityBell(Player p, int idx)
    {
        ref var bell = ref Nodes[idx];
        if (bell.State == 1)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgBellAlreadyRung", Color.Silver);
            return;
        }

        if (bell.Param != AuxTimer)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgBellWrongOrder", Color.Orange,
                AuxTimer + 1, FindBellLoc(AuxTimer));
            SyncState(ReliquaryCue.BellWrong, bell.Position, bell.Param);
            return;
        }

        bell.State = 1;
        bell.Timer = 45; // visual swing animation
        ObjectiveCount = bell.Param + 1;
        AuxTimer = ObjectiveCount;
        p.AddBuff(ModContent.BuffType<ReliquaryStrideBuff>(), 360);

        if (ObjectiveCount >= ObjectiveGoal)
        {
            AuxValue = 0;
            SyncState(ReliquaryCue.BellToll, bell.Position, bell.Param);
            UnlockCache();
            return;
        }

        AuxValue = CityRouteWindowTicks;
        Words.Announce("Ascension.Reliquary.MsgCityBellRung", ReliquaryData.SiteAccent(0),
            ObjectiveCount, ObjectiveGoal, FindBellLoc(AuxTimer));
        SyncState(ReliquaryCue.BellToll, bell.Position, bell.Param);

        // Spawn a brisk ambush patrol trying to contest the watch-route
        if (CountActiveGuardians() < 4)
        {
            int nextIdx = FindBellNode(AuxTimer);
            Vector2 mid = nextIdx >= 0 ? Vector2.Lerp(bell.Position, Nodes[nextIdx].Position, 0.45f) : bell.Position + new Vector2(140f, 0f);
            int type = bell.Param == 0 ? ModContent.NPCType<KhorneBloodletter>() : ModContent.NPCType<NoiseMarine>();
            SpawnGuardian(type, mid, hpScale: 0.85f);
            SpawnGuardian(ModContent.NPCType<ChaosSpaceMarine>(), bell.Position + new Vector2(Main.rand.NextBool() ? -110f : 110f, 0f), hpScale: 0.8f);
        }
    }

    private void HandleWorksBreaker(Player p, int idx)
    {
        ref var b = ref Nodes[idx];
        if (b.State == 2)
        {
            // Vent Surge Fault!
            b.State = 1;
            if (AuxTimer == idx) AuxTimer = -1;
            AuxValue = Math.Min(98, AuxValue + 28);
            Words.Announce("Ascension.Reliquary.MsgWorksFaultCleared", ReliquaryData.SiteAccent(2), FormatNodeLocation(b));
            SyncState(ReliquaryCue.BreakerSwitch, b.Position, 2);
            return;
        }

        b.State = b.State == 0 ? (byte)1 : (byte)0;
        ObjectiveCount = ComputeWorksPower();
        Words.Tell(p, b.State == 1 ? "Ascension.Reliquary.MsgBreakerOn" : "Ascension.Reliquary.MsgBreakerOff",
            ReliquaryData.SiteAccent(2), FormatNodeLocation(b), ObjectiveCount, ObjectiveGoal);
        SyncState(ReliquaryCue.BreakerSwitch, b.Position, b.State);

        if (ObjectiveCount >= ObjectiveGoal)
            Words.Announce("Ascension.Reliquary.MsgWorksReady", ReliquaryData.SiteAccent(2));
    }

    private void HandleWorksStabilizer(Player p, int idx)
    {
        ref var stab = ref Nodes[idx];
        if (ObjectiveCount < ObjectiveGoal)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgWorksNeedPower", Color.Orange, ObjectiveCount, ObjectiveGoal);
            return;
        }

        if (stab.State < 2)
        {
            stab.State = 2;
            AuxValue = 5;
            _spawnTimer = 60;
            _hazardTimer = 110;
            Words.Announce("Ascension.Reliquary.MsgWorksSpinUp", ReliquaryData.SiteAccent(2));
            SyncState(ReliquaryCue.BreakerSwitch, stab.Position, 3);
        }
        else
        {
            Words.Tell(p, "Ascension.Reliquary.MsgWorksStatus", ReliquaryData.SiteAccent(2),
                ObjectiveCount, ObjectiveGoal, AuxValue);
        }
    }

    private void HandleTombGate(Player p, int idx)
    {
        ref readonly var gate = ref Nodes[idx];
        if (gate.State == 0)
        {
            Words.Tell(p, "Ascension.Reliquary.MsgTombGateLocked", Color.Orange);
            SyncState(ReliquaryCue.BellWrong, gate.Position, gate.Param);
            return;
        }

        int destIdx = gate.LinkIndex;
        if (destIdx < 0 || destIdx >= NodeCount || Nodes[destIdx].Kind != ReliquaryNodeKind.TombGate)
            return;

        var rp = p.GetModPlayer<ReliquaryPlayer>();
        if (rp.GateCooldown > 0) return;

        Vector2 destFeet = Nodes[destIdx].Position;
        Vector2 safeFeet = ReliquaryData.HasSafeStandSpace(destFeet)
            ? destFeet
            : (ReliquaryData.TryFindFloor(destFeet, out Vector2 f, 6, 8) ? f : destFeet);

        Vector2 topLeft = new(safeFeet.X - p.width * 0.5f, safeFeet.Y - p.height);
        if (Collision.SolidCollision(topLeft, p.width, p.height))
            topLeft = safeFeet - new Vector2(p.width * 0.5f, p.height + 16f);

        rp.GateCooldown = 90;     // 1.5s anti-bounce-loop
        rp.PhaseGraceTicks = 72;  // 1.2s arrival dodge grace
        p.AddBuff(ModContent.BuffType<ReliquaryPhaseBuff>(), 110);

        if (Main.netMode == NetmodeID.Server)
            RemoteClient.CheckSection(p.whoAmI, topLeft);
        p.RemoveAllGrapplingHooks();
        p.velocity *= 0.2f;
        p.Teleport(topLeft, TeleportationStyleID.DebugTeleport);
        p.fallStart = (int)(p.position.Y / 16f);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, p.whoAmI, topLeft.X, topLeft.Y, TeleportationStyleID.DebugTeleport);

        Words.Tell(p, "Ascension.Reliquary.MsgTombFolded", ReliquaryData.SiteAccent(4),
            FormatNodeLocation(Nodes[destIdx]));
        SyncState(ReliquaryCue.GateFold, safeFeet, gate.Param);
    }

    // =========================================================================
    // Destructible Nodes & Tomb Reanimation Counter Logic
    // =========================================================================
    private void DamageDestructibleNode(Player actor, int idx, int damage)
    {
        if ((uint)idx >= (uint)NodeCount) return;
        ref var n = ref Nodes[idx];

        if (n.Kind == ReliquaryNodeKind.WorksBreaker && n.State == 2)
        {
            // Shooting or striking a Surge Fault vents it too!
            HandleWorksBreaker(actor, idx);
            return;
        }

        if (n.Kind == ReliquaryNodeKind.HiveClutch && n.State < 3)
        {
            n.Hp = (short)Math.Max(0, n.Hp - damage);
            if (n.Hp > 0)
            {
                SyncState(ReliquaryCue.EggHit, n.Position, (byte)idx);
                return;
            }

            bool preventedHatch = n.State == 1 && n.Timer > 0;
            n.State = 3; // Purged!
            n.Timer = 0;
            ObjectiveCount++;
            if (AuxValue == idx) AuxValue = -1;

            // Early purge releases a pheromone burst weakening nearby brood
            if (preventedHatch)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (npc.TryGetGlobalNPC<ReliquaryUnit>(out var u) && u.RunSerial == Serial &&
                        Vector2.DistanceSquared(npc.Center, n.Position) <= 440f * 440f)
                    {
                        npc.AddBuff(BuffID.Oiled, 300);
                        npc.AddBuff(BuffID.Slow, 240);
                    }
                }
            }

            Words.Announce(preventedHatch ? "Ascension.Reliquary.MsgHivePurgedEarly" : "Ascension.Reliquary.MsgHivePurged",
                ReliquaryData.SiteAccent(3), FormatNodeLocation(n), ObjectiveCount, ObjectiveGoal);
            SyncState(ReliquaryCue.EggPurged, n.Position, (byte)ObjectiveCount);

            if (ObjectiveCount >= ObjectiveGoal)
                UnlockCache();
            return;
        }

        if (n.Kind == ReliquaryNodeKind.TombPylon && n.State == 0)
        {
            n.Hp = (short)Math.Max(0, n.Hp - damage);
            if (n.Hp > 0)
            {
                SyncState(ReliquaryCue.PylonHit, n.Position, (byte)idx);
                return;
            }

            ShatterTombPylon(idx);
        }
    }

    private void ShatterTombPylon(int pylonIdx)
    {
        ref var pylon = ref Nodes[pylonIdx];
        if (pylon.State != 0) return;
        pylon.State = 1;
        pylon.Hp = 0;
        ObjectiveCount++;

        // Collapse any Reanimation Flux fed by this Pylon
        for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
            if (Fluxes[f].Active && Fluxes[f].SourcePylonNode == pylonIdx)
                Fluxes[f].Active = false;

        Words.Announce("Ascension.Reliquary.MsgTombPylonShattered", ReliquaryData.SiteAccent(4),
            FormatNodeLocation(pylon), ObjectiveCount, ObjectiveGoal);
        SyncState(ReliquaryCue.PylonShattered, pylon.Position, (byte)ObjectiveCount);

        if (ObjectiveCount >= ObjectiveGoal)
            UnlockCache();
    }

    private int FindNearestFlux(Vector2 playerCenter, Vector2 aim, float reach)
    {
        float reachSq = reach * reach;
        int best = -1;
        float bestScore = float.MaxValue;
        for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
        {
            if (!Fluxes[f].Active) continue;
            Vector2 c = Fluxes[f].Position - Vector2.UnitY * 26f;
            float dSq = Vector2.DistanceSquared(playerCenter, c);
            if (dSq > reachSq) continue;
            float score = MathF.Sqrt(dSq) + MathF.Min(Vector2.Distance(aim, c), 160f) * 0.5f;
            if (score < bestScore)
            {
                bestScore = score;
                best = f;
            }
        }
        return best;
    }

    private void DamageReanimationFlux(Player actor, int fluxIdx, int damage)
    {
        if ((uint)fluxIdx >= ReliquaryData.MaxFluxes || !Fluxes[fluxIdx].Active) return;
        Fluxes[fluxIdx].Hp = (short)Math.Max(0, Fluxes[fluxIdx].Hp - damage);
        if (Fluxes[fluxIdx].Hp <= 0)
            CounterReanimationFlux(actor, fluxIdx, viaInteract: false);
        else
            SyncState(ReliquaryCue.PylonHit, Fluxes[fluxIdx].Position, (byte)fluxIdx);
    }

    private void CounterReanimationFlux(Player actor, int fluxIdx, bool viaInteract)
    {
        if ((uint)fluxIdx >= ReliquaryData.MaxFluxes || !Fluxes[fluxIdx].Active) return;

        Vector2 pos = Fluxes[fluxIdx].Position;
        int srcPylon = Fluxes[fluxIdx].SourcePylonNode;
        Fluxes[fluxIdx].Active = false;
        AuxValue++; // Reanimations Countered!

        // Phase-Backlash: countering a Reanimation slams 40% MaxHp backlash straight back into its source Pylon!
        bool pylonBroken = false;
        if (srcPylon >= 0 && srcPylon < NodeCount &&
            Nodes[srcPylon].Kind == ReliquaryNodeKind.TombPylon && Nodes[srcPylon].State == 0)
        {
            int backlash = Math.Max(70, Nodes[srcPylon].MaxHp * 40 / 100);
            Nodes[srcPylon].Hp = (short)Math.Max(0, Nodes[srcPylon].Hp - backlash);
            if (Nodes[srcPylon].Hp <= 0)
                pylonBroken = true;
        }

        Words.Announce("Ascension.Reliquary.MsgTombCountered", Color.Gold, AuxValue);
        SyncState(ReliquaryCue.ReanimCountered, pos, (byte)Math.Max(0, srcPylon));

        if (pylonBroken)
            ShatterTombPylon(srcPylon);
    }

    // =========================================================================
    // Callbacks from ReliquaryUnit / ReliquaryPlayer
    // =========================================================================
    internal void OnGuardianKilled(NPC npc, ReliquaryUnit unit)
    {
        if (!Active || Phase != ReliquaryPhase.Active || unit.RunSerial != Serial) return;
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        if (SiteId == (int)ReliquarySite.Cathedral)
        {
            // Banishing warp acolytes restores Cathedral Faith & extends nearby Sacred Flames!
            AuxValue = Math.Min(100, AuxValue + 18);
            foreach (Player p in Main.ActivePlayers)
            {
                if (!IsParticipant(p)) continue;
                var rp = p.GetModPlayer<ReliquaryPlayer>();
                if (rp.FlameTicks > 0)
                    rp.FlameTicks = Math.Min(CathedralFlameDuration, rp.FlameTicks + 300);
            }
            return;
        }

        if (SiteId == (int)ReliquarySite.Tomb && ObjectiveCount < ObjectiveGoal)
        {
            // Trigger Reanimation Flux tethered to nearest intact Pylon!
            int srcPylon = unit.LinkNode >= 0 && unit.LinkNode < NodeCount &&
                Nodes[unit.LinkNode].Kind == ReliquaryNodeKind.TombPylon && Nodes[unit.LinkNode].State == 0
                ? unit.LinkNode
                : FindNearestIntactPylon(npc.Center);

            if (srcPylon < 0) return;

            for (int f = 0; f < ReliquaryData.MaxFluxes; f++)
            {
                if (Fluxes[f].Active) continue;
                Vector2 floorPos = ReliquaryData.TryFindFloor(npc.Bottom, out Vector2 fl, 6, 10) ? fl : npc.Bottom;
                short fluxHp = (short)ReliquaryData.ScaledNodeHp(75, 140);
                Fluxes[f] = new ReliquaryReanimFlux
                {
                    Active = true,
                    Position = floorPos,
                    NpcType = (short)npc.type,
                    SourcePylonNode = (sbyte)srcPylon,
                    TicksLeft = TombReanimTicks,
                    MaxTicks = TombReanimTicks,
                    Hp = fluxHp,
                    MaxHp = fluxHp
                };
                SyncState(ReliquaryCue.ReanimStart, floorPos, (byte)srcPylon);
                break;
            }
        }
    }

    internal void OnPlayerHurt(Player p, int damage)
    {
        if (!Active || Phase != ReliquaryPhase.Active || SiteId != (int)ReliquarySite.Cathedral) return;
        if (!IsParticipant(p)) return;
        int loss = Math.Clamp(damage / 6, 4, 14);
        AuxValue = Math.Max(0, AuxValue - loss);
        var rp = p.GetModPlayer<ReliquaryPlayer>();
        if (rp.FlameTicks > 0)
            rp.FlameTicks = Math.Max(0, rp.FlameTicks - 120);
        SyncState(ReliquaryCue.FaithDrain, p.Center, 0);
    }

    // =========================================================================
    // Hazard Pool Helpers
    // =========================================================================
    private void AddHazard(byte kind, Vector2 start, Vector2 end, short duration)
    {
        for (int i = 0; i < ReliquaryData.MaxHazards; i++)
        {
            if (Hazards[i].Active) continue;
            Hazards[i] = new ReliquaryHazard
            {
                Active = true,
                Kind = kind,
                Start = start,
                End = end,
                TicksLeft = duration,
                MaxTicks = duration
            };
            return;
        }
    }

    private void UpdateHazards()
    {
        for (int i = 0; i < ReliquaryData.MaxHazards; i++)
        {
            if (!Hazards[i].Active) continue;
            Hazards[i].TicksLeft--;

            // Works Conduit Arc deals telegraphed shock damage only during the final active 24 ticks
            if (Hazards[i].Kind == 2 && Hazards[i].TicksLeft is > 0 and <= 24 && Hazards[i].TicksLeft % 8 == 0)
            {
                foreach (Player p in Main.ActivePlayers)
                {
                    if (!IsParticipant(p)) continue;
                    if (DistanceToSegment(p.Center, Hazards[i].Start, Hazards[i].End) <= 22f)
                    {
                        int dmg = Main.hardMode ? 36 : 18;
                        DispatchDamageCue(p, ReliquaryDamageKind.WorksConduitArc, dmg, 0);
                    }
                }
            }

            if (Hazards[i].TicksLeft <= 0)
                Hazards[i].Active = false;
        }
    }

    private int FindNodeByKind(ReliquaryNodeKind kind)
    {
        for (int i = 0; i < NodeCount; i++)
            if (Nodes[i].Kind == kind) return i;
        return -1;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.01f) return Vector2.Distance(p, a);
        float t = MathHelper.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
        return Vector2.Distance(p, a + ab * t);
    }
}
