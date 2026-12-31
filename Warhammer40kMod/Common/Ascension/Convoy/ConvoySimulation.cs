using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace Warhammer40kMod.Common.Ascension;

public sealed partial class ConvoySystem
{
    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ClientInterpolateUnits();
            return;
        }

        for (int i = 0; i < _playerCommandCd.Length; i++)
        {
            if (_playerCommandCd[i] > 0)
                _playerCommandCd[i]--;
        }

        if (BarrageCooldown > 0) BarrageCooldown--;
        if (RepairCooldown > 0) RepairCooldown--;
        if (FocusOrderTicks > 0) FocusOrderTicks--;
        if (EruptionWarnTick > 0) EruptionWarnTick--;

        // 1. Observe Chapter C non-practice defense (strictly read-only on ChapterWorld)
        if (Mode != ConvoyMode.Operation)
            ObserveChapterC();

        // 2. Tick active Cross-Region Operation
        if (Mode == ConvoyMode.Operation)
            UpdateOperation();

        // 3. Tick active autonomous units & ballistic shells (both Chapter C and Operation)
        if (Mode != ConvoyMode.None && UnitCount > 0)
        {
            UpdateUnits();
            UpdateShells();
            UpdateEnemyPressure();

            if (++_syncTick >= ConvoyConstants.SnapshotIntervalTicks)
            {
                _syncTick = 0;
                BroadcastSnapshot();
            }
        }
    }

    // =========================================================================
    // Part A: Read-Only Chapter C Observer & Attached Armored Column
    // =========================================================================

    private void ObserveChapterC()
    {
        var cw = ChapterWorld.World;
        bool eligible = cw != null
            && cw.Active
            && cw.Scene.Story == Chapter.Brood
            && !cw.Scene.Practice
            && cw.Scene.Phase is Act.Siege or Act.Descent or Act.Duel or Act.Won;

        if (!eligible)
        {
            if (Mode == ConvoyMode.ChapterC)
            {
                Mode = ConvoyMode.None;
                UnitCount = 0;
                SpottedNpc = -1;
                Array.Clear(Units);
                Array.Clear(Shells);
                BroadcastSnapshot();
            }
            return;
        }

        if (Mode != ConvoyMode.ChapterC || _observedChapterMark != cw.Mark)
        {
            if (cw.Scene.Phase is Act.Siege or Act.Descent or Act.Duel)
                DeployChapterCColumn(cw);
        }
    }

    private void DeployChapterCColumn(ChapterWorld cw)
    {
        Mode = ConvoyMode.ChapterC;
        _observedChapterMark = cw.Mark;
        ActiveOrder = ConvoyOrder.Advance;
        OpAnchor = cw.Scene.Center;
        SpottedNpc = -1;
        UnitCount = 0;
        Array.Clear(Units);
        Array.Clear(Shells);

        Vector2 center = cw.Scene.Center;
        Vector2 left = cw.Scene.Left;
        Vector2 right = cw.Scene.Right;

        // 4 Autonomous Infantry (Sergeant, 2 Riflemen, 1 Heavy Gunner) + 1 Battle Tank + 1 Mobile Artillery
        AddUnit(ConvoyUnitKind.BattleTank, FindFloorOrVirtual(Vector2.Lerp(center, left, 0.55f), center), -1, -130f);
        AddUnit(ConvoyUnitKind.Artillery, FindFloorOrVirtual(Vector2.Lerp(center, right, 0.42f), center), 1, 96f);
        AddUnit(ConvoyUnitKind.Sergeant, FindFloorOrVirtual(center + new Vector2(-64f, 0f), center), -1, -64f);
        AddUnit(ConvoyUnitKind.Rifleman, FindFloorOrVirtual(Vector2.Lerp(center, left, 0.82f), left), -1, -210f);
        AddUnit(ConvoyUnitKind.Rifleman, FindFloorOrVirtual(Vector2.Lerp(center, right, 0.78f), right), 1, 200f);
        AddUnit(ConvoyUnitKind.HeavyGunner, FindFloorOrVirtual(center + new Vector2(58f, 0f), center), 1, 58f);

        ApplyDoctrineBonusesToLiveUnits();
        Words.Announce("Ascension.Convoy.ChapterCDeployed", new Color(250, 206, 102));
        BroadcastOrderCue((byte)ConvoyOrder.Advance, center);
        BroadcastSnapshot();
    }

    // =========================================================================
    // Part B: Cross-Region Playable Operation (City -> Works -> Hive)
    // =========================================================================

    private void StartOperationStage(Player host, byte stage, Vector2 siteAnchor)
    {
        if (_waveMark != 0)
            BattleOrigin.Clear(wave: _waveMark);

        _waveSerial = (ushort)((_waveSerial + 1) & ConvoyConstants.WaveMarkMask);
        if (_waveSerial == 0) _waveSerial = 1;
        _waveMark = (ushort)(ConvoyConstants.WaveMarkBase | _waveSerial);

        Mode = ConvoyMode.Operation;
        ActiveStage = stage;
        OpPhase = ConvoyStagePhase.Briefing;
        ActiveOrder = ConvoyOrder.Advance;
        RiskChoice = ConvoyRiskChoice.Fortify;
        OpAnchor = FindFloorOrVirtual(siteAnchor, host.Bottom);
        StageMeter = 0f;
        StageKills = 0;
        StageTick = 0;
        AwayTick = 0;
        _spawnTimer = 60;
        _spawnedTotal = 0;
        _pressureTimer = 0;
        _forgeLoadTicks = 0;
        _endTick = 0;
        SpottedNpc = -1;
        FocusOrderTicks = 0;
        EruptionWarnTick = 0;
        _pendingBarrage = false;
        _counterSwarmAnnounced = false;
        _operationTainted = false;

        Array.Clear(Units);
        Array.Clear(Shells);
        Array.Clear(Waypoints);
        ClearBioNodeHitTracking();
        UnitCount = 0;

        int party = CountNearbyLivingPlayers(OpAnchor);
        int extraQuota = Math.Clamp(party - 1, 0, 3) * 4;

        switch (stage)
        {
            case 0: // Stage I: City Relief & Breakout
                StageQuota = 16 + extraQuota;
                StageTimeLimit = 4 * 60 * 60;
                BuildVirtualRoute(OpAnchor, host.direction >= 0 ? 1 : -1, span: 780f, nodeCount: 3, withBioNodes: false);
                DeployOperationColumn(stage: 0);
                Words.Announce("Ascension.Convoy.StartStage0", new Color(250, 206, 102));
                break;

            case 1: // Stage II: Forge Works Rearmament & Defense
                StageQuota = 20 + extraQuota;
                StageTimeLimit = 5 * 60 * 60;
                _forgeLoadTarget = 72 * 60; // 72s base loading (faster with Overclock)
                BuildVirtualRoute(OpAnchor, host.direction >= 0 ? 1 : -1, span: 540f, nodeCount: 3, withBioNodes: false);
                DeployOperationColumn(stage: 1);
                Words.Announce("Ascension.Convoy.StartStage1", new Color(250, 178, 84));
                break;

            default: // Stage III: Hive Breach Combined-Arms Assault
                StageQuota = 26 + extraQuota;
                StageTimeLimit = 6 * 60 * 60;
                BuildVirtualRoute(OpAnchor, host.direction >= 0 ? 1 : -1, span: 880f, nodeCount: 3, withBioNodes: true);
                DeployOperationColumn(stage: 2);
                Words.Announce(
                    Conquest.Won(6) ? "Ascension.Convoy.StartStage2Echo" : "Ascension.Convoy.StartStage2",
                    new Color(255, 134, 86));
                break;
        }

        ApplyDoctrineBonusesToLiveUnits();
        BroadcastOrderCue((byte)ConvoyOrder.Advance, OpAnchor);
        BroadcastSnapshot();
    }

    private void BuildVirtualRoute(Vector2 anchor, int preferredDir, float span, int nodeCount, bool withBioNodes)
    {
        // Pick the side with cleaner world clearance so rooms/edges never trap the route.
        int dir = preferredDir >= 0 ? 1 : -1;
        float rightClear = MeasureClearance(anchor, 1, span);
        float leftClear = MeasureClearance(anchor, -1, span);
        if (dir > 0 && leftClear > rightClear + 160f) dir = -1;
        else if (dir < 0 && rightClear > leftClear + 160f) dir = 1;

        WaypointCount = Math.Clamp(nodeCount, 2, ConvoyConstants.MaxWaypoints);
        CurrentWaypoint = 0;

        Vector2 prev = anchor;
        for (int i = 0; i < WaypointCount; i++)
        {
            float frac = (i + 1f) / WaypointCount;
            // Stage II docks near center then pushes to exit bay
            float dist = ActiveStage == 1
                ? (i == 0 ? 0f : i == 1 ? dir * 180f : dir * span)
                : dir * span * frac;

            Vector2 hint = new(anchor.X + dist, prev.Y);
            Vector2 resolved = FindFloorOrVirtual(hint, prev);
            Waypoints[i] = new ConvoyWaypoint
            {
                Pos = resolved,
                Reached = false,
                NodeMaxHp = withBioNodes ? (620 + i * 140) : 0,
                NodeHp = withBioNodes ? (620 + i * 140) : 0,
                NodeHitCooldown = 0
            };
            prev = resolved;
        }
    }

    private static float MeasureClearance(Vector2 anchor, int dir, float span)
    {
        float score = 0f;
        for (int step = 1; step <= 4; step++)
        {
            float x = anchor.X + dir * (span * step * 0.25f);
            int tx = (int)(x / 16f);
            int ty = (int)(anchor.Y / 16f);
            if (!WorldGen.InWorld(tx, ty, 36))
                break;
            if (Crusade.Ground(new Vector2(x, anchor.Y), out _, 34, 52, 16, 20))
                score += 200f;
            else
                score += 90f; // Still traversable via virtual hover assist
        }
        return score;
    }

    private void DeployOperationColumn(byte stage)
    {
        Vector2 start = OpAnchor;
        sbyte face = WaypointCount > 0 && Waypoints[0].Pos.X < start.X ? (sbyte)-1 : (sbyte)1;

        // Primary objective vehicle: Armored Supply Rig
        int rigHp = stage switch { 0 => 900, 1 => 1100, _ => 1350 };
        int rigIdx = AddUnit(ConvoyUnitKind.SupplyRig, start, face, 0f, rigHp);
        RigMaxHp = Units[rigIdx].MaxHp;
        RigHp = Units[rigIdx].Hp;
        RigShield = stage >= 1 ? 160 : 80;

        // Vanguard Battle Tank
        AddUnit(ConvoyUnitKind.BattleTank, FindFloorOrVirtual(start + new Vector2(face * 92f, 0f), start), face, face * 92f);

        // Second Flank Tank in Stage II & Stage III
        if (stage >= 1)
            AddUnit(ConvoyUnitKind.BattleTank, FindFloorOrVirtual(start + new Vector2(-face * 102f, 0f), start), (sbyte)-face, -face * 102f);

        // Mobile Artillery Battery (1 in Stage I/II, 2 in Stage III finale!)
        AddUnit(ConvoyUnitKind.Artillery, FindFloorOrVirtual(start + new Vector2(-face * 158f, 0f), start), face, -face * 158f);
        if (stage >= 2)
            AddUnit(ConvoyUnitKind.Artillery, FindFloorOrVirtual(start + new Vector2(-face * 218f, 0f), start), face, -face * 218f);

        // Autonomous Infantry Squad (5 in Stage I/II, 6 in Stage III)
        AddUnit(ConvoyUnitKind.Sergeant, FindFloorOrVirtual(start + new Vector2(face * 54f, 0f), start), face, face * 54f);
        AddUnit(ConvoyUnitKind.Rifleman, FindFloorOrVirtual(start + new Vector2(face * 138f, 0f), start), face, face * 138f);
        AddUnit(ConvoyUnitKind.Rifleman, FindFloorOrVirtual(start + new Vector2(-face * 56f, 0f), start), (sbyte)-face, -face * 56f);
        AddUnit(ConvoyUnitKind.HeavyGunner, FindFloorOrVirtual(start + new Vector2(face * 26f, 0f), start), face, face * 26f);

        if (stage == 0)
            AddUnit(ConvoyUnitKind.Rifleman, FindFloorOrVirtual(start + new Vector2(face * 168f, 0f), start), face, face * 168f);
        else
            AddUnit(ConvoyUnitKind.HeavyGunner, FindFloorOrVirtual(start + new Vector2(-face * 86f, 0f), start), (sbyte)-face, -face * 86f);

        if (stage >= 2)
            AddUnit(ConvoyUnitKind.Rifleman, FindFloorOrVirtual(start + new Vector2(face * 176f, 0f), start), face, face * 176f);
    }

    private int AddUnit(ConvoyUnitKind kind, Vector2 pos, sbyte facing, float laneOffset, int customHp = 0)
    {
        if (UnitCount >= ConvoyConstants.MaxUnits)
            return UnitCount - 1;

        int maxHp = customHp > 0 ? customHp : kind switch
        {
            ConvoyUnitKind.Rifleman => 220,
            ConvoyUnitKind.Sergeant => 310,
            ConvoyUnitKind.HeavyGunner => 280,
            ConvoyUnitKind.BattleTank => 780,
            ConvoyUnitKind.SupplyRig => 950,
            ConvoyUnitKind.Artillery => 520,
            _ => 240
        };

        int idx = UnitCount++;
        Units[idx] = new ConvoyUnit
        {
            Id = (byte)idx,
            Kind = kind,
            Active = true,
            Alive = true,
            Facing = facing == 0 ? (sbyte)1 : facing,
            Pos = pos,
            PrevPos = pos,
            TargetPos = pos,
            AimAngle = facing >= 0 ? 0f : MathHelper.Pi,
            Hp = maxHp,
            MaxHp = maxHp,
            FireCooldown = 25 + idx * 9,
            AltCooldown = 45 + idx * 7,
            TargetNpc = -1,
            LaneOffset = laneOffset,
            Deployed = kind == ConvoyUnitKind.Artillery
        };
        return idx;
    }

    private void ApplyDoctrineBonusesToLiveUnits()
    {
        for (int i = 0; i < UnitCount; i++)
        {
            if (!Units[i].Active) continue;
            if (Units[i].Kind == ConvoyUnitKind.BattleTank)
            {
                int baseHp = 780;
                int desired = Doctrine == ConvoyDoctrine.ArmorSpearhead ? 980 : baseHp;
                if (Units[i].MaxHp != desired)
                {
                    float frac = Units[i].MaxHp > 0 ? (float)Units[i].Hp / Units[i].MaxHp : 1f;
                    Units[i].MaxHp = desired;
                    Units[i].Hp = Math.Max(1, (int)(desired * frac));
                }
            }
        }
    }

    private void UpdateOperation()
    {
        if (OpPhase is ConvoyStagePhase.Won or ConvoyStagePhase.Lost)
        {
            if (++_endTick >= ConvoyConstants.EndDisplayTicks)
            {
                ResetRuntimeState(clearPersistent: false);
                BroadcastSnapshot();
            }
            return;
        }

        // Singleplayer debug/practice assist latched at any point during the operation
        // aborts cleanly with zero saved checkpoint advancement, drops, or victory credit.
        if (_operationTainted || IsSinglePlayerDebugTainted())
        {
            _operationTainted = true;
            Words.Announce("Ascension.Convoy.NeedClean", Color.Orange);
            FinishOperation(won: false, announceDefault: false);
            return;
        }

        Vector2 rigPos = GetColumnCenter();
        int nearbyPlayers = CountNearbyLivingPlayers(rigPos);
        if (nearbyPlayers == 0)
        {
            if (++AwayTick >= ConvoyConstants.AwayWithdrawLimit)
            {
                Words.Announce("Ascension.Convoy.AwayLost", Color.LightGray);
                FinishOperation(won: false, announceDefault: false);
                return;
            }
            return;
        }
        AwayTick = 0;

        StageTick++;
        if (OpPhase == ConvoyStagePhase.Briefing)
        {
            if (StageTick >= ConvoyConstants.BriefingDuration)
            {
                OpPhase = ConvoyStagePhase.Active;
                StageTick = 0;
                BroadcastSnapshot();
            }
            return;
        }

        if (StageTick >= StageTimeLimit)
        {
            Words.Announce("Ascension.Convoy.TimeOut", Color.OrangeRed);
            FinishOperation(won: false, announceDefault: false);
            return;
        }

        // Check Supply Rig survival
        int rigIdx = FindUnitByKind(ConvoyUnitKind.SupplyRig);
        if (rigIdx >= 0)
        {
            RigHp = Units[rigIdx].Hp;
            RigMaxHp = Units[rigIdx].MaxHp;
            if (!Units[rigIdx].Alive || RigHp <= 0)
            {
                Words.Announce("Ascension.Convoy.RigLost", Color.OrangeRed);
                FinishOperation(won: false, announceDefault: false);
                return;
            }
        }

        // Spawn bounded enemy waves
        UpdateWaveSpawning(rigPos);

        // Stage-specific objective progression
        if (ActiveStage == 0)
            UpdateStage0City(rigIdx);
        else if (ActiveStage == 1)
            UpdateStage1Works(rigIdx);
        else
            UpdateStage2Hive(rigIdx);
    }

    private void UpdateStage0City(int rigIdx)
    {
        int aliveEnemies = CountActiveWaveEnemies();
        if (rigIdx >= 0 && CurrentWaypoint < WaypointCount)
        {
            ref var wp = ref Waypoints[CurrentWaypoint];
            float distToWp = Vector2.Distance(Units[rigIdx].Pos, wp.Pos);
            int killsNeededForWp = (StageQuota * (CurrentWaypoint + 1)) / (WaypointCount + 1);
            if (distToWp < 58f && (StageKills >= killsNeededForWp || aliveEnemies <= 1))
            {
                wp.Reached = true;
                CurrentWaypoint++;
                Words.Announce("Ascension.Convoy.WaypointReached", new Color(146, 238, 172), CurrentWaypoint, WaypointCount);
                BroadcastOrderCue(11, wp.Pos);
            }
        }

        float wpFrac = WaypointCount > 0 ? (float)CurrentWaypoint / WaypointCount : 1f;
        float killFrac = StageQuota > 0 ? (float)StageKills / StageQuota : 1f;
        StageMeter = Math.Clamp(wpFrac * 0.5f + killFrac * 0.5f, 0f, 1f);

        if (CurrentWaypoint >= WaypointCount && StageKills >= StageQuota)
            FinishOperation(won: true);
    }

    private void UpdateStage1Works(int rigIdx)
    {
        // Stage II: Load ordnance at Forge Works (0..100%), paused if heavy breach near rig, then clear remaining wave
        Vector2 rigPos = rigIdx >= 0 ? Units[rigIdx].Pos : OpAnchor;
        int breachers = CountEnemiesWithin(rigPos, 150f);
        if (breachers < 3 && _forgeLoadTicks < _forgeLoadTarget)
        {
            int step = RiskChoice == ConvoyRiskChoice.Overclock ? 3 : 2; // Overclock accelerates 50%
            if (Doctrine == ConvoyDoctrine.RapidSupply) step += 1;
            if (StageKills >= StageQuota) step *= 3; // Finish loading rapidly once all attackers are cleared
            _forgeLoadTicks = Math.Min(_forgeLoadTarget, _forgeLoadTicks + step);
        }

        // Advance rig across factory bays as fabrication hits 33%, 66%, 100%
        float loadFrac = _forgeLoadTarget > 0 ? (float)_forgeLoadTicks / _forgeLoadTarget : 1f;
        int targetWp = loadFrac < 0.45f ? 0 : loadFrac < 0.85f ? 1 : WaypointCount - 1;
        CurrentWaypoint = Math.Clamp(targetWp, 0, Math.Max(0, WaypointCount - 1));
        for (int i = 0; i < CurrentWaypoint; i++)
            Waypoints[i].Reached = true;

        float killFrac = StageQuota > 0 ? (float)StageKills / StageQuota : 1f;
        StageMeter = Math.Clamp(loadFrac * 0.6f + killFrac * 0.4f, 0f, 1f);

        if (_forgeLoadTicks >= _forgeLoadTarget && StageKills >= StageQuota)
            FinishOperation(won: true);
    }

    private void UpdateStage2Hive(int rigIdx)
    {
        if (_operationTainted || IsSinglePlayerDebugTainted())
        {
            _operationTainted = true;
            return;
        }

        // Stage III: Shatter 3 Bio-Spore Pylons along the Hive perimeter & break the Synapse Counter-Swarm
        int totalNodes = 0;
        for (int i = 0; i < WaypointCount; i++)
        {
            if (Waypoints[i].NodeHitCooldown > 0)
                Waypoints[i].NodeHitCooldown--;
            if (Waypoints[i].HasNode)
                totalNodes++;
        }

        // Let player projectiles (including held weapons & beams with custom Colliding) and melee swings
        // damage living Bio-Nodes without per-tick multi-hits or destroying held/persistent projectiles.
        EvaluateBioNodeCombatHits();

        // Unconditionally process any Bio-Node shattered by autonomous units, artillery splash, or players.
        int destroyedNodes = 0;
        for (int i = 0; i < WaypointCount; i++)
        {
            if (Waypoints[i].HasNode && !Waypoints[i].NodeAlive)
                destroyedNodes++;
        }

        for (int i = 0; i < WaypointCount; i++)
        {
            ref var node = ref Waypoints[i];
            if (!node.HasNode || node.NodeAlive || node.Reached)
                continue;

            node.Reached = true;
            BroadcastImpact(ConvoyShellKind.Earthshaker, node.Pos - Vector2.UnitY * 22f, 125f);
            Words.Announce("Ascension.Convoy.BioNodeShattered", new Color(255, 198, 96), destroyedNodes, Math.Max(1, totalNodes));
            if (!_counterSwarmAnnounced && totalNodes >= 2 && destroyedNodes == totalNodes - 1)
            {
                _counterSwarmAnnounced = true;
                Words.Announce("Ascension.Convoy.CounterSwarm", new Color(255, 108, 92));
            }
        }

        // Always advance CurrentWaypoint past every destroyed/completed Bio-Node so the column advances cleanly.
        while (CurrentWaypoint < WaypointCount && (!Waypoints[CurrentWaypoint].HasNode || !Waypoints[CurrentWaypoint].NodeAlive))
            CurrentWaypoint++;

        float nodeFrac = totalNodes > 0 ? (float)destroyedNodes / totalNodes : 1f;
        float killFrac = StageQuota > 0 ? (float)StageKills / StageQuota : 1f;
        StageMeter = Math.Clamp(nodeFrac * 0.55f + killFrac * 0.45f, 0f, 1f);

        if (destroyedNodes >= totalNodes && StageKills >= StageQuota)
            FinishOperation(won: true);
    }

    private void EvaluateBioNodeCombatHits()
    {
        bool anyLivingNode = false;
        for (int i = 0; i < WaypointCount; i++)
        {
            if (Waypoints[i].NodeAlive)
            {
                anyLivingNode = true;
                break;
            }
        }
        if (!anyLivingNode)
            return;

        ulong now = Main.GameUpdateCount;

        // Prune hit records for inactive or replaced projectile slots every tick.
        if (_bioNodeProjHits.Count > 0)
        {
            _staleBioProjKeys.Clear();
            foreach (var kv in _bioNodeProjHits)
            {
                int slot = kv.Key;
                BioNodeProjHitRecord rec = kv.Value;
                if ((uint)slot >= Main.maxProjectiles)
                {
                    _staleBioProjKeys.Add(slot);
                    continue;
                }
                Projectile cur = Main.projectile[slot];
                if (!cur.active || cur.type != rec.Type || cur.owner != rec.Owner || cur.identity != rec.Identity)
                    _staleBioProjKeys.Add(slot);
            }
            for (int i = 0; i < _staleBioProjKeys.Count; i++)
                _bioNodeProjHits.Remove(_staleBioProjKeys[i]);
        }

        // Periodically prune expired ID-static hit gates.
        if (StageTick % 120 == 0 && _bioNodeIdStaticGate.Count > 0)
        {
            _staleBioStaticKeys.Clear();
            foreach (var kv in _bioNodeIdStaticGate)
            {
                if (kv.Value <= now)
                    _staleBioStaticKeys.Add(kv.Key);
            }
            for (int i = 0; i < _staleBioStaticKeys.Count; i++)
                _bioNodeIdStaticGate.Remove(_staleBioStaticKeys[i]);
        }

        // 1. Friendly projectiles (including held blades/saws/beams & custom Colliding/ModifyDamageHitbox).
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (!proj.friendly || proj.hostile || proj.damage <= 0 || proj.penetrate == 0 || proj.trap)
                continue;
            if (OathValidator.IsTrapOrTestProjectile(proj))
                continue;
            if ((uint)proj.owner >= Main.maxPlayers)
                continue;

            Player owner = Main.player[proj.owner];
            if (!owner.active || owner.dead || owner.ghost)
                continue;

            // Respect CanDamage() so telegraphs, windup frames, and visual-only projectiles never ghost-hit.
            if (ProjectileLoader.CanDamage(proj) == false)
                continue;

            Rectangle projHitbox = proj.Hitbox;
            ProjectileLoader.ModifyDamageHitbox(proj, ref projHitbox);
            if (projHitbox.Width <= 0 || projHitbox.Height <= 0)
                continue;

            _bioNodeProjHits.TryGetValue(proj.whoAmI, out BioNodeProjHitRecord rec);
            bool usesStaticGate = proj.usesIDStaticNPCImmunity && proj.idStaticNPCHitCooldown > 0;
            bool usesGlobalGate = !proj.usesLocalNPCImmunity && !usesStaticGate && proj.penetrate != 1;

            for (int i = 0; i < WaypointCount; i++)
            {
                if (!Waypoints[i].NodeAlive)
                    continue;
                if (!CanProjectileHitBioNode(proj, rec, usesStaticGate, usesGlobalGate, i, now, out long staticKey))
                    continue;

                Rectangle nodeHitbox = GetBioNodeHitbox(in Waypoints[i]);
                if (!DoesProjectileHitTarget(proj, projHitbox, nodeHitbox))
                    continue;
                if (proj.ownerHitCheck && !CanOwnerReachTarget(owner, nodeHitbox))
                    continue;

                rec = RecordBioNodeProjectileHit(proj, rec, usesStaticGate, usesGlobalGate, staticKey, i, now);
                int dmg = Math.Clamp(proj.damage, 14, 110);
                DamageBioNode(i, dmg);

                if (ConsumeBioNodeProjectilePenetration(proj, owner))
                    break;
            }
        }

        // 2. Anchored melee swings (!held.noMelee) with real swing hitbox + ItemLoader.UseItemHitbox.
        for (int idx = 0; idx < Main.maxPlayers; idx++)
        {
            Player p = Main.player[idx];
            if (p == null || !p.active || p.dead || p.ghost || p.itemAnimation <= 0)
            {
                _bioNodeMeleeHitMask[idx] = 0;
                _bioNodeMeleeLastAnim[idx] = 0;
                continue;
            }

            Item held = p.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0 || held.noMelee)
            {
                _bioNodeMeleeHitMask[idx] = 0;
                _bioNodeMeleeLastAnim[idx] = p.itemAnimation;
                _bioNodeMeleeLastItem[idx] = held?.type ?? 0;
                continue;
            }

            // Detect new swing start so each Bio-Node is struck at most once per swing.
            if (p.itemAnimation > _bioNodeMeleeLastAnim[idx] || held.type != _bioNodeMeleeLastItem[idx])
                _bioNodeMeleeHitMask[idx] = 0;
            _bioNodeMeleeLastAnim[idx] = p.itemAnimation;
            _bioNodeMeleeLastItem[idx] = held.type;

            // Skip if weapon is driven by an active damaging held projectile (already evaluated in pass 1).
            if ((uint)p.heldProj < Main.maxProjectiles
                && Main.projectile[p.heldProj] is { active: true, friendly: true, hostile: false } hp
                && hp.owner == idx && hp.damage > 0)
                continue;

            if (held.useStyle is not (ItemUseStyleID.Swing or ItemUseStyleID.Thrust))
                continue;

            Rectangle meleeRect = BuildBioNodeMeleeHitbox(p, held);
            bool noHitbox = false;
            ItemLoader.UseItemHitbox(held, p, ref meleeRect, ref noHitbox);
            if (noHitbox || meleeRect.Width <= 0 || meleeRect.Height <= 0)
                continue;

            for (int i = 0; i < WaypointCount; i++)
            {
                if (!Waypoints[i].NodeAlive)
                    continue;
                byte bit = (byte)(1 << i);
                if ((_bioNodeMeleeHitMask[idx] & bit) != 0)
                    continue;

                Rectangle nodeHitbox = GetBioNodeHitbox(in Waypoints[i]);
                if (!meleeRect.Intersects(nodeHitbox) || !CanOwnerReachTarget(p, nodeHitbox))
                    continue;

                _bioNodeMeleeHitMask[idx] |= bit;
                int dmg = Math.Clamp((int)p.GetTotalDamage(held.DamageType).ApplyTo(held.damage), 16, 110);
                DamageBioNode(i, dmg);
            }
        }
    }

    private static Rectangle GetBioNodeHitbox(in ConvoyWaypoint node) =>
        new((int)(node.Pos.X - 30f), (int)(node.Pos.Y - 64f), 60, 66);

    private static bool DoesProjectileHitTarget(Projectile proj, Rectangle projHitbox, Rectangle targetHitbox)
    {
        bool? custom = ProjectileLoader.Colliding(proj, projHitbox, targetHitbox);
        if (custom.HasValue)
            return custom.Value;
        return proj.Colliding(projHitbox, targetHitbox);
    }

    private static bool CanOwnerReachTarget(Player owner, Rectangle targetRect)
    {
        int insetX = Math.Min(4, targetRect.Width / 4);
        int insetY = Math.Min(4, targetRect.Height / 4);
        Vector2 targetPos = new(targetRect.X + insetX, targetRect.Y + insetY);
        int targetW = Math.Max(4, targetRect.Width - insetX * 2);
        int targetH = Math.Max(4, targetRect.Height - insetY * 2);
        return Collision.CanHit(owner.position, owner.width, owner.height, targetPos, targetW, targetH);
    }

    private bool CanProjectileHitBioNode(
        Projectile proj, BioNodeProjHitRecord rec, bool usesStaticGate, bool usesGlobalGate,
        int nodeIndex, ulong now, out long staticKey)
    {
        staticKey = 0;
        if (rec != null && rec.ReadyAt[nodeIndex] > now)
            return false;

        if (usesStaticGate)
        {
            staticKey = ((long)proj.owner << 32) | ((long)proj.type << 8) | (uint)nodeIndex;
            if (_bioNodeIdStaticGate.TryGetValue(staticKey, out ulong readyAt) && readyAt > now)
                return false;
        }

        if (usesGlobalGate && _bioNodeGlobalProjGate[proj.owner, nodeIndex] > now)
            return false;

        return true;
    }

    private BioNodeProjHitRecord RecordBioNodeProjectileHit(
        Projectile proj, BioNodeProjHitRecord rec, bool usesStaticGate, bool usesGlobalGate,
        long staticKey, int nodeIndex, ulong now)
    {
        if (rec == null)
        {
            rec = new BioNodeProjHitRecord
            {
                Type = proj.type,
                Owner = proj.owner,
                Identity = proj.identity
            };
            _bioNodeProjHits[proj.whoAmI] = rec;
        }

        rec.ReadyAt[nodeIndex] = ComputeBioNodeHitCooldown(proj, now);
        if (usesStaticGate)
            _bioNodeIdStaticGate[staticKey] = now + (ulong)Math.Max(6, proj.idStaticNPCHitCooldown);
        if (usesGlobalGate)
            _bioNodeGlobalProjGate[proj.owner, nodeIndex] = now + 12;
        return rec;
    }

    private static ulong ComputeBioNodeHitCooldown(Projectile proj, ulong now)
    {
        if (proj.usesLocalNPCImmunity)
        {
            if (proj.localNPCHitCooldown < 0)
                return ulong.MaxValue;
            return now + (ulong)Math.Max(6, proj.localNPCHitCooldown);
        }

        if (proj.usesIDStaticNPCImmunity && proj.idStaticNPCHitCooldown > 0)
            return now + (ulong)Math.Max(6, proj.idStaticNPCHitCooldown);

        if (proj.penetrate == 1)
            return ulong.MaxValue;

        return now + 12;
    }

    private static bool ShouldConsumeBioNodePenetration(Projectile proj, Player owner)
    {
        if (proj.penetrate <= 0)
            return false;
        if (owner != null && owner.heldProj == proj.whoAmI)
            return false;
        if (proj.minion || proj.sentry)
            return false;
        // Preserve held/returning/persistent weapon projectiles (spears, drills, boomerangs, flails, yoyos, whips).
        if (proj.aiStyle is ProjAIStyleID.Spear or ProjAIStyleID.ShortSword or ProjAIStyleID.Drill
            or 3 or 15 or 99 or 165)
            return false;
        return true;
    }

    private static bool ConsumeBioNodeProjectilePenetration(Projectile proj, Player owner)
    {
        if (!ShouldConsumeBioNodePenetration(proj, owner))
            return false;

        proj.penetrate--;
        if (proj.penetrate <= 0)
        {
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: proj.identity, number2: proj.owner);
            proj.Kill();
            return true;
        }
        return false;
    }

    private static Rectangle BuildBioNodeMeleeHitbox(Player p, Item held)
    {
        float scale = MathF.Max(0.25f, p.GetAdjustedItemScale(held));
        int baseW = Math.Max(8, (int)(Math.Max(16, held.width) * scale));
        int baseH = Math.Max(8, (int)(Math.Max(16, held.height) * scale));

        Vector2 anchor = p.itemLocation;
        if (anchor == Vector2.Zero || Vector2.DistanceSquared(anchor, p.Center) > 160f * 160f)
            anchor = p.MountedCenter + new Vector2(p.direction * 10f, 0f);

        int x, y, w, h;
        if (held.useStyle == ItemUseStyleID.Thrust)
        {
            w = (int)(baseW * 1.4f);
            h = (int)(baseH * 1.1f);
            x = p.direction >= 0 ? (int)anchor.X : (int)anchor.X - w;
            y = (int)anchor.Y - h / 2;
        }
        else
        {
            float swingFrac = p.itemAnimation / (float)Math.Max(1, p.itemAnimationMax);
            if (swingFrac > 0.666f)
            {
                w = baseW * 2;
                h = (int)(baseH * 1.1f);
                x = (int)anchor.X - baseW;
                y = (int)anchor.Y - (int)(baseH * 1.4f);
            }
            else if (swingFrac > 0.333f)
            {
                w = (int)(baseW * 1.8f);
                h = (int)(baseH * 1.4f);
                x = p.direction >= 0 ? (int)anchor.X : (int)anchor.X - w;
                y = (int)anchor.Y - baseH + (int)(baseH * 0.1f);
            }
            else
            {
                w = (int)(baseW * 1.8f);
                h = (int)(baseH * 1.2f);
                x = p.direction >= 0 ? (int)anchor.X : (int)anchor.X - w;
                y = (int)anchor.Y - baseH + (int)(baseH * 0.4f);
            }
        }

        if (p.gravDir < 0f)
            y = (int)(2f * anchor.Y - (y + h));

        return new Rectangle(x, y, w, h);
    }

    internal void DamageBioNode(int index, int damage)
    {
        if (index < 0 || index >= WaypointCount || !Waypoints[index].NodeAlive)
            return;
        Waypoints[index].NodeHp = Math.Max(0, Waypoints[index].NodeHp - Math.Max(1, damage));
        if (Waypoints[index].NodeHitCooldown <= 0 || Waypoints[index].NodeHp <= 0)
        {
            Waypoints[index].NodeHitCooldown = 6;
            BroadcastImpact(ConvoyShellKind.TankCannon, Waypoints[index].Pos - Vector2.UnitY * 26f, 44f);
        }
    }

    private void FinishOperation(bool won, bool announceDefault = true)
    {
        if (Mode != ConvoyMode.Operation)
            return;

        Vector2 anchor = GetColumnCenter();
        if (_waveMark != 0)
        {
            BattleOrigin.Clear(wave: _waveMark);
            _waveMark = 0;
        }
        Array.Clear(Shells);
        ClearBioNodeHitTracking();

        // Defense-in-depth: never persist StageProgress, grant drops, or award VictoryBit
        // if singleplayer debug assistance was active at any point during this operation.
        bool spBlocked = Main.netMode == NetmodeID.SinglePlayer
            && (_operationTainted || Conquest.Assisted || !Conquest.Clean(Main.LocalPlayer));
        if (won && spBlocked)
        {
            _operationTainted = true;
            won = false;
            announceDefault = false;
            Words.Announce("Ascension.Convoy.NeedClean", Color.Orange);
        }

        if (won)
        {
            OpPhase = ConvoyStagePhase.Won;
            _endTick = 0;
            StageMeter = 1f;
            GrantStageRewards(ActiveStage, anchor);

            if (ActiveStage == 0)
            {
                if (StageProgress < 1 || StageProgress >= 3) StageProgress = 1;
                Conquest.SyncWorld();
                Words.Announce("Ascension.Convoy.ClearedStage0", Color.Gold);
            }
            else if (ActiveStage == 1)
            {
                if (StageProgress < 2) StageProgress = 2;
                Conquest.SyncWorld();
                Words.Announce("Ascension.Convoy.ClearedStage1", Color.Gold);
            }
            else
            {
                StageProgress = 3;
                Conquest.Win(ConvoyConstants.VictoryBit, anchor);
                Conquest.SyncWorld();
                Words.Announce("Ascension.Convoy.ClearedStage2", Color.Gold);
            }
            BroadcastOrderCue(30, anchor);
        }
        else
        {
            OpPhase = ConvoyStagePhase.Lost;
            _endTick = 0;
            if (announceDefault)
                Words.Announce("Ascension.Convoy.StageFailed", Color.LightGray);
            BroadcastOrderCue(31, anchor);
        }

        // Note: OpPhase is now Won/Lost so IsBattle is IMMEDIATELY false, allowing Atlas travel!
        BroadcastSnapshot();
    }

    private void GrantStageRewards(byte stage, Vector2 anchor)
    {
        if (_operationTainted || IsSinglePlayerDebugTainted())
            return;
        int ceramite = ModContent.ItemType<CeramiteBar>();
        int bolt = ModContent.ItemType<BoltRound>();
        int synapse = ModContent.ItemType<HiveSynapse>();
        int fang = ModContent.ItemType<TyrantFang>();
        int baton = ModContent.ItemType<ConvoyVoxBaton>();

        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p)) continue;
            if (p.DistanceSQ(anchor) > (ConvoyConstants.EngageRadius + 450f) * (ConvoyConstants.EngageRadius + 450f))
                continue;

            if (stage == 0)
            {
                Conquest.Give(p, ceramite, 4);
                Conquest.Give(p, bolt, 40);
            }
            else if (stage == 1)
            {
                Conquest.Give(p, ceramite, 6);
                Conquest.Give(p, synapse, 2);
            }
            else
            {
                if (!PlayerOwnsItem(p, baton))
                    Conquest.Give(p, baton, 1);
                Conquest.Give(p, ceramite, 10);
                Conquest.Give(p, synapse, 4);
                Conquest.Give(p, fang, 2);
            }
        }
    }

    private static bool PlayerOwnsItem(Player p, int itemType)
    {
        if (p.HasItem(itemType)) return true;
        foreach (Item item in p.bank.item) if (item != null && !item.IsAir && item.type == itemType) return true;
        foreach (Item item in p.bank2.item) if (item != null && !item.IsAir && item.type == itemType) return true;
        foreach (Item item in p.bank3.item) if (item != null && !item.IsAir && item.type == itemType) return true;
        foreach (Item item in p.bank4.item) if (item != null && !item.IsAir && item.type == itemType) return true;
        return false;
    }

    // =========================================================================
    // Part C: Bounded Wave Spawning (No Vanilla Interference)
    // =========================================================================

    private void UpdateWaveSpawning(Vector2 anchor)
    {
        // Periodically pull stranded wave enemies back onto a flank so enclosed rooms never stall a wave
        if (StageTick % 60 == 0)
        {
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!IsValidTargetNpc(n.whoAmI)) continue;
                if (n.DistanceSQ(anchor) <= 1080f * 1080f) continue;
                int side = n.Center.X < anchor.X ? -1 : 1;
                Vector2 pullPos = FindFloorOrVirtual(anchor + new Vector2(side * 340f, -12f), anchor);
                n.Bottom = pullPos;
                n.velocity = new Vector2(-side * 2.4f, -3f);
                n.netUpdate = true;
            }
        }

        int activeCount = CountActiveWaveEnemies();
        int remainingNeeded = StageQuota - (StageKills + activeCount);
        if (remainingNeeded <= 0)
            return;

        int maxConcurrent = ActiveStage switch
        {
            0 => 5,
            1 => RiskChoice == ConvoyRiskChoice.Overclock ? 7 : 6,
            _ => RiskChoice == ConvoyRiskChoice.Overclock ? 8 : 7
        };
        if (activeCount >= maxConcurrent)
            return;

        if (--_spawnTimer > 0)
            return;

        int batch = Math.Min(remainingNeeded, Math.Min(2, maxConcurrent - activeCount));
        for (int b = 0; b < batch; b++)
        {
            int side = ((_spawnedTotal + b) & 1) == 0 ? 1 : -1;
            float offset = side * (340f + ((_spawnedTotal * 47) % 190));
            Vector2 hint = anchor + new Vector2(offset, -12f);
            Vector2 spawnPos = FindFloorOrVirtual(hint, anchor);

            if (ActiveStage == 2 && b == 0)
            {
                EruptionWarnPos = spawnPos;
                EruptionWarnTick = 54;
            }

            int npcType = PickEnemyType(ActiveStage, _spawnedTotal);
            int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_convoy"),
                (int)spawnPos.X, (int)spawnPos.Y - 12, npcType);
            if ((uint)id >= Main.maxNPCs)
                break;

            NPC n = Main.npc[id];
            var origin = n.GetGlobalNPC<BattleOrigin>();
            origin.Wave = _waveMark;
            origin.Slot = _spawnedTotal + 1;
            origin.Test = false;
            n.Bottom = spawnPos;
            n.direction = n.spriteDirection = spawnPos.X < anchor.X ? 1 : -1;
            n.velocity = new Vector2(n.direction * 2.4f, -3.5f);
            n.TargetClosest(false);
            n.netUpdate = true;
            _spawnedTotal++;
        }

        _spawnTimer = ActiveStage switch
        {
            0 => 145,
            1 => RiskChoice == ConvoyRiskChoice.Overclock ? 110 : 140,
            _ => RiskChoice == ConvoyRiskChoice.Overclock ? 102 : 128
        };
    }

    private static int PickEnemyType(byte stage, int index)
    {
        if (stage == 0)
        {
            return (index % 6) switch
            {
                0 or 3 => ModContent.NPCType<ChaosSpaceMarine>(),
                1 => ModContent.NPCType<KhorneBloodletter>(),
                2 => ModContent.NPCType<TyranidHormagaunt>(),
                4 => ModContent.NPCType<Termagant>(),
                _ => ModContent.NPCType<TzeentchPinkHorror>()
            };
        }
        if (stage == 1)
        {
            return (index % 7) switch
            {
                0 => ModContent.NPCType<Berserker>(),
                1 or 4 => ModContent.NPCType<Termagant>(),
                2 => ModContent.NPCType<PlagueMarine>(),
                3 => ModContent.NPCType<TyranidWarrior>(),
                5 => ModContent.NPCType<RubricMarine>(),
                _ => ModContent.NPCType<TyranidHormagaunt>()
            };
        }
        return (index % 7) switch
        {
            0 or 4 => ModContent.NPCType<TyranidWarrior>(),
            1 or 3 or 6 => ModContent.NPCType<TyranidHormagaunt>(),
            _ => ModContent.NPCType<Termagant>()
        };
    }

    // =========================================================================
    // Part D: Autonomous Combined-Arms Unit AI (Infantry, Tanks, Rig, Artillery)
    // =========================================================================

    private void UpdateUnits()
    {
        bool chapterWon = Mode == ConvoyMode.ChapterC && ChapterWorld.World?.Scene.Phase == Act.Won;
        bool opEnded = Mode == ConvoyMode.Operation && OpPhase is ConvoyStagePhase.Won or ConvoyStagePhase.Lost;
        Vector2 columnAnchor = ComputeColumnFormationAnchor();

        // Update infantry auspex spotter target every 12 ticks (works in both Operation and Chapter C)
        if (Main.GameUpdateCount % 12 == 0 || (SpottedNpc >= 0 && !IsValidTargetNpc(SpottedNpc)))
        {
            Vector2 spotOrigin = FocusOrderTicks > 0 ? FocusOrderPos : columnAnchor;
            SpottedNpc = FindBestValidEnemy(spotOrigin, 760f, preferBossOrElite: true);
        }

        // Consume player-designated Artillery Barrage order
        bool fireBarrageNow = _pendingBarrage;
        Vector2 barrageTarget = _pendingBarrageTarget;
        _pendingBarrage = false;

        for (int i = 0; i < UnitCount; i++)
        {
            ref var u = ref Units[i];
            if (!u.Active) continue;

            u.PrevPos = u.Pos;
            if (u.RecoilTick > 0) u.RecoilTick--;
            if (u.HurtTick > 0) u.HurtTick--;
            if (u.HoverTick > 0) u.HoverTick--;
            if (u.FireCooldown > 0) u.FireCooldown--;
            if (u.AltCooldown > 0) u.AltCooldown--;

            if (!u.Alive)
            {
                if (u.Kind != ConvoyUnitKind.SupplyRig && ++u.RespawnTimer >= (u.IsVehicle ? 1320 : 840))
                {
                    u.Alive = true;
                    u.Hp = (int)(u.MaxHp * 0.7f);
                    u.RespawnTimer = 0;
                    u.Pos = FindFloorOrVirtual(columnAnchor + new Vector2(u.LaneOffset * 0.5f, 0f), columnAnchor);
                    u.HoverTick = 30;
                }
                continue;
            }

            // Passive RapidSupply repair aura around Supply Rig
            if (Doctrine == ConvoyDoctrine.RapidSupply && Main.GameUpdateCount % 90 == 0 && u.Hp < u.MaxHp)
                u.Hp = Math.Min(u.MaxHp, u.Hp + (u.IsVehicle ? 12 : 8));

            // 1. Compute unit's desired formation position
            u.TargetPos = ComputeDesiredUnitPosition(ref u, columnAnchor);

            // 2. Move with terrain walking + room-safe grav-hover / virtual path assist
            MoveUnitAlongVirtualPath(ref u);

            if (chapterWon || opEnded)
            {
                u.AimAngle = u.Facing >= 0 ? -0.55f : MathHelper.Pi + 0.55f;
                continue;
            }

            // 3. Autonomous target acquisition & coordinated firing
            if (u.Kind == ConvoyUnitKind.Artillery && fireBarrageNow)
            {
                FireArtillerySalvo(ref u, barrageTarget, shells: 3, isOrderBarrage: true);
                continue;
            }

            RunUnitCombatAI(ref u);
        }
    }

    private Vector2 ComputeColumnFormationAnchor()
    {
        if (Mode == ConvoyMode.ChapterC && ChapterWorld.World is { Active: true } cw)
            return cw.Scene.Center;

        int rigIdx = FindUnitByKind(ConvoyUnitKind.SupplyRig);
        if (rigIdx >= 0 && Units[rigIdx].Alive)
            return Units[rigIdx].Pos;

        return OpAnchor;
    }

    private Vector2 ComputeDesiredUnitPosition(ref ConvoyUnit u, Vector2 anchor)
    {
        if (Mode == ConvoyMode.ChapterC && ChapterWorld.World is { Active: true } cw)
        {
            float spread = ActiveOrder == ConvoyOrder.Hold ? 0.68f : 1.0f;
            Vector2 desired = cw.Scene.Center + new Vector2(u.LaneOffset * spread, 0f);
            // Keep units inside the left..right wing defense lane
            float minX = MathF.Min(cw.Scene.Left.X, cw.Scene.Right.X) + 28f;
            float maxX = MathF.Max(cw.Scene.Left.X, cw.Scene.Right.X) - 28f;
            desired.X = Math.Clamp(desired.X, minX, maxX);
            return FindFloorOrVirtual(desired, u.Pos);
        }

        // Cross-region operation movement
        if (u.Kind == ConvoyUnitKind.SupplyRig)
        {
            if (ActiveOrder == ConvoyOrder.Hold || OpPhase == ConvoyStagePhase.Briefing)
                return u.Pos;

            if (CurrentWaypoint < WaypointCount)
            {
                Vector2 wpPos = Waypoints[CurrentWaypoint].Pos;
                // In Stage III stop 150px short of a living Bio-Node so tanks/artillery shell it safely
                if (ActiveStage == 2 && Waypoints[CurrentWaypoint].NodeAlive)
                {
                    float dir = MathF.Sign(wpPos.X - u.Pos.X);
                    if (dir == 0f) dir = u.Facing;
                    Vector2 standOff = new(wpPos.X - dir * 165f, wpPos.Y);
                    if (MathF.Abs(u.Pos.X - wpPos.X) <= 185f)
                        return u.Pos;
                    return FindFloorOrVirtual(standOff, u.Pos);
                }

                // Pause advance briefly if heavy enemies are right in front of the Rig
                int closeThreats = CountEnemiesWithin(u.Pos, 175f);
                if (closeThreats >= 3)
                    return u.Pos;

                return wpPos;
            }
            return u.Pos;
        }

        // Escort formation around Supply Rig
        float formationScale = ActiveOrder switch
        {
            ConvoyOrder.Hold => 0.62f,
            ConvoyOrder.Advance => 1.12f,
            _ => 0.92f
        };
        if (Doctrine == ConvoyDoctrine.ArmorSpearhead && u.IsInfantry)
            formationScale *= 0.84f;

        float offset = u.LaneOffset * formationScale;
        if (u.Kind == ConvoyUnitKind.Artillery)
        {
            // Artillery holds slightly further back and only repositions when anchor moves > 220px away
            float distFromAnchor = Vector2.Distance(u.Pos, anchor);
            if (distFromAnchor < 250f && ActiveOrder != ConvoyOrder.Advance)
            {
                u.Deployed = true;
                return u.Pos;
            }
        }

        return FindFloorOrVirtual(anchor + new Vector2(offset, 0f), anchor);
    }

    private void MoveUnitAlongVirtualPath(ref ConvoyUnit u)
    {
        Vector2 delta = u.TargetPos - u.Pos;
        float dist = delta.Length();
        if (dist < 10f || (u.Kind == ConvoyUnitKind.Artillery && u.Deployed && dist < 44f))
        {
            u.Vel *= 0.6f;
            if (u.Kind == ConvoyUnitKind.Artillery)
                u.Deployed = true;
            return;
        }

        float baseSpeed = u.Kind switch
        {
            ConvoyUnitKind.Rifleman => 2.55f,
            ConvoyUnitKind.Sergeant => 2.65f,
            ConvoyUnitKind.HeavyGunner => 2.15f,
            ConvoyUnitKind.BattleTank => 1.65f,
            ConvoyUnitKind.SupplyRig => Doctrine == ConvoyDoctrine.RapidSupply ? 1.45f : 1.12f,
            ConvoyUnitKind.Artillery => 1.15f,
            _ => 2.0f
        };
        if (ActiveOrder == ConvoyOrder.Advance && u.Kind != ConvoyUnitKind.SupplyRig)
            baseSpeed *= 1.18f;

        if (u.Kind == ConvoyUnitKind.Artillery)
            u.Deployed = false;

        float stepX = Math.Clamp(delta.X, -baseSpeed, baseSpeed);
        if (MathF.Abs(stepX) > 0.15f)
            u.Facing = stepX >= 0f ? (sbyte)1 : (sbyte)-1;

        float nextX = u.Pos.X + stepX;
        bool hasWalkableFloor = TryProbeWalkableFloor(nextX, u.Pos.Y, out float floorY)
            && MathF.Abs(floorY - u.Pos.Y) <= 44f
            && !Collision.SolidCollision(new Vector2(nextX - 10f, floorY - 36f), 20, 30);

        if (hasWalkableFloor && MathF.Abs(delta.Y) <= 52f && u.HoverTick <= 0)
        {
            u.Pos.X = nextX;
            u.Pos.Y = MathHelper.Lerp(u.Pos.Y, floorY, 0.35f);
            u.Vel = new Vector2(stepX, 0f);
            u.StuckTick = 0;
        }
        else
        {
            // Room wall, gap, platform jump, or vertical elevation change -> engage Grav-Hover / Jump-Pack assist!
            u.HoverTick = Math.Max(u.HoverTick, 18);
            Vector2 dir = delta / MathF.Max(dist, 0.001f);
            float hoverSpeed = baseSpeed * 1.38f;
            u.Vel = Vector2.Lerp(u.Vel, dir * hoverSpeed, 0.25f);
            u.Pos += u.Vel;
            // Subtle hover lift so silhouettes visibly clear floor tiles/ledges
            if (MathF.Abs(delta.Y) < 16f)
                u.Pos.Y = MathHelper.Lerp(u.Pos.Y, u.TargetPos.Y - 10f, 0.12f);
        }

        if (u.IsVehicle)
            u.TreadPhase = (u.TreadPhase + MathF.Abs(u.Pos.X - u.PrevPos.X) * 0.35f) % 16f;
        else
            u.WalkPhase = (u.WalkPhase + MathF.Abs(u.Pos.X - u.PrevPos.X) * 0.24f) % MathHelper.TwoPi;
    }

    private void RunUnitCombatAI(ref ConvoyUnit u)
    {
        float range = u.Kind switch
        {
            ConvoyUnitKind.Rifleman => 540f,
            ConvoyUnitKind.Sergeant => 580f,
            ConvoyUnitKind.HeavyGunner => 560f,
            ConvoyUnitKind.BattleTank => 690f,
            ConvoyUnitKind.SupplyRig => 390f,
            ConvoyUnitKind.Artillery => 1120f,
            _ => 500f
        };

        float rateMult = ActiveOrder == ConvoyOrder.FocusFire ? 0.76f : 1.0f;
        if (u.Kind == ConvoyUnitKind.Artillery && Doctrine == ConvoyDoctrine.CombinedArtillery)
            rateMult *= 0.80f;
        if (RiskChoice == ConvoyRiskChoice.Overclock && Mode == ConvoyMode.Operation)
            rateMult *= 0.86f;

        // Target selection: prioritize spotted target / FocusFire / Bio-Node / nearest valid wave enemy
        int targetIdx = -1;
        Vector2 targetPos = Vector2.Zero;
        bool targetingNode = false;
        int targetNodeIdx = -1;

        if (SpottedNpc >= 0 && IsValidTargetNpc(SpottedNpc))
        {
            NPC spot = Main.npc[SpottedNpc];
            if (spot.DistanceSQ(u.Pos) <= range * range)
            {
                if (u.Kind == ConvoyUnitKind.Artillery || Collision.CanHitLine(u.Pos - Vector2.UnitY * 22f, 2, 2, spot.Center, 2, 2))
                {
                    targetIdx = SpottedNpc;
                    targetPos = spot.Center;
                }
            }
        }

        if (targetIdx < 0)
        {
            targetIdx = FindBestValidEnemy(u.Pos, range, preferBossOrElite: u.Kind is ConvoyUnitKind.BattleTank or ConvoyUnitKind.Artillery,
                requireLineOfSight: u.Kind != ConvoyUnitKind.Artillery);
            if (targetIdx >= 0)
                targetPos = Main.npc[targetIdx].Center;
        }

        // In Chapter C, Artillery also preemptively shells active burrowing eruption mounds!
        bool targetingEruption = false;
        if (targetIdx < 0 && u.Kind == ConvoyUnitKind.Artillery && Mode == ConvoyMode.ChapterC
            && ChapterWorld.World is { Active: true } cw && cw.Scene.EruptionTick is >= 35 and <= 85)
        {
            if (Vector2.DistanceSquared(u.Pos, cw.Scene.Eruption) <= range * range)
            {
                targetPos = cw.Scene.Eruption - Vector2.UnitY * 12f;
                targetingEruption = true;
            }
        }

        // In Stage III, Tanks & Artillery bombard the active Hive Bio-Node!
        if (targetIdx < 0 && Mode == ConvoyMode.Operation && ActiveStage == 2
            && CurrentWaypoint < WaypointCount && Waypoints[CurrentWaypoint].NodeAlive
            && u.Kind is ConvoyUnitKind.BattleTank or ConvoyUnitKind.Artillery or ConvoyUnitKind.HeavyGunner)
        {
            Vector2 nodePos = Waypoints[CurrentWaypoint].Pos - Vector2.UnitY * 26f;
            if (Vector2.DistanceSquared(u.Pos, nodePos) <= range * range)
            {
                targetPos = nodePos;
                targetingNode = true;
                targetNodeIdx = CurrentWaypoint;
            }
        }

        u.TargetNpc = targetIdx;
        if (targetIdx < 0 && !targetingNode && !targetingEruption)
        {
            float restAngle = u.Kind == ConvoyUnitKind.Artillery
                ? (u.Facing >= 0 ? -0.68f : MathHelper.Pi + 0.68f)
                : (u.Facing >= 0 ? -0.08f : MathHelper.Pi + 0.08f);
            u.AimAngle = SmoothAngle(u.AimAngle, restAngle, 0.12f);
            return;
        }

        Vector2 muzzle = GetUnitMuzzle(ref u);
        Vector2 toTarget = targetPos - muzzle;
        if (toTarget.X != 0f)
            u.Facing = toTarget.X >= 0f ? (sbyte)1 : (sbyte)-1;

        float desiredAngle = u.Kind == ConvoyUnitKind.Artillery
            ? (u.Facing >= 0 ? -0.78f : MathHelper.Pi + 0.78f)
            : toTarget.ToRotation();
        u.AimAngle = SmoothAngle(u.AimAngle, desiredAngle, 0.24f);

        // Execute weapon firing based on unit class
        switch (u.Kind)
        {
            case ConvoyUnitKind.Rifleman:
                if (u.FireCooldown <= 0 && targetIdx >= 0)
                {
                    FireInstantTracer(ref u, muzzle, targetIdx, ConvoyShellKind.LasBolt, damage: 13, knockback: 0.9f);
                    u.FireCooldown = Math.Max(22, (int)(48 * rateMult) + Main.rand.Next(-4, 7));
                }
                break;

            case ConvoyUnitKind.Sergeant:
                if (u.FireCooldown <= 0 && targetIdx >= 0)
                {
                    FireInstantTracer(ref u, muzzle, targetIdx, ConvoyShellKind.HeavyBolter, damage: 18, knockback: 1.4f);
                    u.FireCooldown = Math.Max(20, (int)(40 * rateMult));
                }
                if (u.AltCooldown <= 0 && targetIdx >= 0)
                {
                    LaunchBallisticShell(ref u, muzzle, targetPos, ConvoyShellKind.FragGrenade,
                        damage: 28, blastRadius: 64f, knockback: 3.2f, flightTicks: 34, arcHeight: 58f);
                    u.AltCooldown = Math.Max(110, (int)(195 * rateMult));
                }
                break;

            case ConvoyUnitKind.HeavyGunner:
                if (u.FireCooldown <= 0)
                {
                    if (targetIdx >= 0)
                        FireInstantTracer(ref u, muzzle, targetIdx, ConvoyShellKind.HeavyBolter, damage: 16, knockback: 1.2f);
                    else if (targetingNode)
                    {
                        DamageBioNode(targetNodeIdx, 18);
                        u.RecoilTick = 6;
                        BroadcastFire(ConvoyShellKind.HeavyBolter, muzzle, targetPos, 10, u.Id);
                    }
                    u.FireCooldown = Math.Max(16, (int)(30 * rateMult));
                }
                break;

            case ConvoyUnitKind.SupplyRig:
                if (u.FireCooldown <= 0 && targetIdx >= 0)
                {
                    FireInstantTracer(ref u, muzzle, targetIdx, ConvoyShellKind.HeavyBolter, damage: 15, knockback: 1.6f);
                    u.FireCooldown = Math.Max(20, (int)(34 * rateMult));
                }
                break;

            case ConvoyUnitKind.BattleTank:
                // Main Battle Cannon
                if (u.FireCooldown <= 0)
                {
                    int dmg = Doctrine == ConvoyDoctrine.ArmorSpearhead ? 48 : 40;
                    float blast = Doctrine == ConvoyDoctrine.ArmorSpearhead ? 84f : 70f;
                    LaunchBallisticShell(ref u, muzzle, targetPos, ConvoyShellKind.TankCannon,
                        damage: dmg, blastRadius: blast, knockback: 4.8f, flightTicks: 20, arcHeight: 24f,
                        targetIsNode: targetingNode, targetNodeIdx: targetNodeIdx);
                    u.FireCooldown = Math.Max(70, (int)(116 * rateMult));
                }
                // Secondary Hull Heavy Bolter
                if (u.AltCooldown <= 0 && targetIdx >= 0 && Vector2.DistanceSquared(u.Pos, targetPos) <= 440f * 440f)
                {
                    Vector2 hullMuzzle = u.Pos + new Vector2(u.Facing * 24f, -14f);
                    FireInstantTracer(ref u, hullMuzzle, targetIdx, ConvoyShellKind.HeavyBolter, damage: 14, knockback: 1.1f);
                    u.AltCooldown = Math.Max(24, (int)(44 * rateMult));
                }
                break;

            case ConvoyUnitKind.Artillery:
                if (u.FireCooldown <= 0 && u.Deployed)
                {
                    FireArtillerySalvo(ref u, targetPos, shells: 1, isOrderBarrage: false,
                        targetIsNode: targetingNode, targetNodeIdx: targetNodeIdx);
                    u.FireCooldown = Math.Max(120, (int)(205 * rateMult));
                }
                break;
        }
    }

    private void FireArtillerySalvo(
        ref ConvoyUnit u, Vector2 targetPos, int shells, bool isOrderBarrage,
        bool targetIsNode = false, int targetNodeIdx = -1)
    {
        u.Deployed = true;
        if (targetPos.X != u.Pos.X)
            u.Facing = targetPos.X >= u.Pos.X ? (sbyte)1 : (sbyte)-1;
        u.AimAngle = u.Facing >= 0 ? -0.78f : MathHelper.Pi + 0.78f;

        Vector2 muzzle = GetUnitMuzzle(ref u);
        bool overclock = Mode == ConvoyMode.Operation && RiskChoice == ConvoyRiskChoice.Overclock;
        ConvoyShellKind kind = overclock ? ConvoyShellKind.OverclockShell : ConvoyShellKind.Earthshaker;
        int baseDmg = isOrderBarrage ? 72 : 58;
        if (overclock) baseDmg = (int)(baseDmg * 1.22f);
        float radius = isOrderBarrage ? 132f : 112f;

        for (int s = 0; s < shells; s++)
        {
            Vector2 spread = shells > 1 ? new Vector2((s - (shells - 1) * 0.5f) * 68f, 0f) : Vector2.Zero;
            Vector2 dest = targetIsNode && shells == 1
                ? targetPos
                : FindFloorOrVirtual(targetPos + spread, targetPos);
            LaunchBallisticShell(ref u, muzzle, dest, kind, baseDmg, radius, knockback: 5.5f,
                flightTicks: 46 + s * 10, arcHeight: 155f, targetIsNode: targetIsNode, targetNodeIdx: targetNodeIdx);
        }
    }

    private void FireInstantTracer(ref ConvoyUnit u, Vector2 muzzle, int npcIdx, ConvoyShellKind kind, int damage, float knockback)
    {
        if (!IsValidTargetNpc(npcIdx)) return;
        NPC target = Main.npc[npcIdx];
        if (SpottedNpc == npcIdx)
            damage = (int)(damage * 1.15f);

        StrikeEnemyServer(target, muzzle, damage, knockback);
        u.RecoilTick = 7;
        BroadcastFire(kind, muzzle, target.Center, 8, u.Id);
    }

    private void LaunchBallisticShell(
        ref ConvoyUnit u, Vector2 start, Vector2 dest, ConvoyShellKind kind,
        int damage, float blastRadius, float knockback, int flightTicks, float arcHeight,
        bool targetIsNode = false, int targetNodeIdx = -1)
    {
        int slot = -1;
        for (int i = 0; i < Shells.Length; i++)
        {
            if (!Shells[i].Active) { slot = i; break; }
        }
        if (slot < 0) return;

        // If a low room ceiling blocks the high arc, automatically switch to hover-guided low-clearance arc!
        Vector2 apexCheck = Vector2.Lerp(start, dest, 0.5f) - new Vector2(0f, arcHeight * 0.7f);
        bool roomGuided = !Collision.CanHitLine(start, 2, 2, apexCheck, 2, 2)
            || !Collision.CanHitLine(apexCheck, 2, 2, dest, 2, 2);

        Shells[slot] = new ConvoyShell
        {
            Active = true,
            Kind = kind,
            SourceUnit = u.Id,
            Start = start,
            Dest = dest,
            Pos = start,
            PrevPos = start,
            ArcHeight = roomGuided ? MathF.Min(arcHeight, 34f) : arcHeight,
            Age = 0,
            FlightTicks = Math.Max(10, flightTicks),
            Damage = damage,
            BlastRadius = blastRadius,
            Knockback = knockback,
            RoomGuided = roomGuided,
            TargetIsNode = targetIsNode,
            TargetNodeIndex = targetNodeIdx
        };

        u.RecoilTick = kind is ConvoyShellKind.Earthshaker or ConvoyShellKind.OverclockShell ? 18 : 12;
        BroadcastFire(kind, start, dest, Shells[slot].FlightTicks, u.Id);
    }

    private void UpdateShells()
    {
        for (int i = 0; i < Shells.Length; i++)
        {
            ref var sh = ref Shells[i];
            if (!sh.Active) continue;

            sh.PrevPos = sh.Pos;
            sh.Age++;
            float t = Math.Clamp(sh.Age / (float)sh.FlightTicks, 0f, 1f);
            Vector2 linear = Vector2.Lerp(sh.Start, sh.Dest, t);
            float parabola = 4f * t * (1f - t) * sh.ArcHeight;
            sh.Pos = new Vector2(linear.X, linear.Y - parabola);

            if (sh.Age >= sh.FlightTicks)
            {
                DetonateShell(ref sh);
                sh.Active = false;
            }
        }
    }

    private void DetonateShell(ref ConvoyShell sh)
    {
        float radSq = sh.BlastRadius * sh.BlastRadius;
        int hitCount = 0;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsValidTargetNpc(n.whoAmI)) continue;
            float distSq = n.DistanceSQ(sh.Pos);
            if (distSq > radSq) continue;

            float falloff = 1f - 0.35f * MathF.Sqrt(distSq) / MathF.Max(1f, sh.BlastRadius);
            int dmg = Math.Max(8, (int)(sh.Damage * falloff));
            if (SpottedNpc == n.whoAmI)
                dmg = (int)(dmg * 1.15f);

            StrikeEnemyServer(n, sh.Pos, dmg, sh.Knockback);
            if (++hitCount >= 8) break;
        }

        if (Mode == ConvoyMode.Operation && ActiveStage == 2)
        {
            for (int w = 0; w < WaypointCount; w++)
            {
                if (!Waypoints[w].NodeAlive) continue;
                Vector2 nodeCenter = Waypoints[w].Pos - Vector2.UnitY * 24f;
                if (Vector2.DistanceSquared(sh.Pos, nodeCenter) <= (sh.BlastRadius + 46f) * (sh.BlastRadius + 46f))
                    DamageBioNode(w, sh.Damage);
            }
        }

        BroadcastImpact(sh.Kind, sh.Pos, sh.BlastRadius);
    }

    // Server-authoritative validated damage application (identical pattern to ChapterSiege.Gun)
    private void StrikeEnemyServer(NPC target, Vector2 from, int rawDamage, float knockback)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsValidTargetNpc(target.whoAmI))
            return;

        // Keep boss fights led by the player: cap autonomous unit damage against bosses cleanly
        int finalDamage = target.boss ? Math.Max(10, (int)(rawDamage * 0.62f)) : rawDamage;
        int hitDir = target.Center.X >= from.X ? 1 : -1;
        var hit = target.CalculateHitInfo(finalDamage, hitDir, crit: false, knockback);
        target.StrikeNPC(hit, noPlayerInteraction: true);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendStrikeNPC(target, hit);
    }

    // Two-way combat: nearby hostile wave enemies damage friendly units & Supply Rig
    private void UpdateEnemyPressure()
    {
        if (++_pressureTimer < 22)
            return;
        _pressureTimer = 0;

        float armorMult = ActiveOrder == ConvoyOrder.Hold ? 0.65f : 1.0f;

        for (int i = 0; i < UnitCount; i++)
        {
            ref var u = ref Units[i];
            if (!u.Active || !u.Alive) continue;

            int pressure = 0;
            float threatRadius = u.IsVehicle ? 118f : 86f;
            float threatRadSq = threatRadius * threatRadius;

            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!IsValidTargetNpc(n.whoAmI)) continue;
                if (n.DistanceSQ(u.Pos - Vector2.UnitY * 18f) > threatRadSq) continue;
                int weight = n.boss ? 26 : (n.ModNPC is TyranidWarrior or Berserker or PlagueMarine ? 15 : 8);
                pressure += weight;
                if (pressure >= 48) break;
            }

            if (pressure <= 0) continue;

            float unitMitigation = u.Kind switch
            {
                ConvoyUnitKind.BattleTank => Doctrine == ConvoyDoctrine.ArmorSpearhead ? 0.58f : 0.72f,
                ConvoyUnitKind.SupplyRig => RiskChoice == ConvoyRiskChoice.Fortify ? 0.66f : 0.85f,
                _ => 1.0f
            };
            int dmg = Math.Max(3, (int)(pressure * armorMult * unitMitigation));

            if (u.Kind == ConvoyUnitKind.SupplyRig && RigShield > 0)
            {
                int absorbed = Math.Min(RigShield, dmg);
                RigShield -= absorbed;
                dmg -= absorbed;
            }

            if (dmg > 0)
            {
                u.Hp = Math.Max(0, u.Hp - dmg);
                u.HurtTick = 14;
                if (u.Hp <= 0)
                {
                    u.Alive = false;
                    u.RespawnTimer = 0;
                    BroadcastImpact(ConvoyShellKind.FragGrenade, u.Pos - Vector2.UnitY * 18f, 48f);
                }
            }
        }
    }

    private void ExecuteFieldRepair()
    {
        for (int i = 0; i < UnitCount; i++)
        {
            ref var u = ref Units[i];
            if (!u.Active) continue;
            if (!u.Alive && u.Kind != ConvoyUnitKind.SupplyRig)
            {
                u.Alive = true;
                u.Hp = (int)(u.MaxHp * 0.55f);
                u.RespawnTimer = 0;
            }
            else if (u.Alive)
            {
                int heal = (int)(u.MaxHp * (u.Kind == ConvoyUnitKind.SupplyRig ? 0.24f : 0.35f));
                u.Hp = Math.Min(u.MaxHp, u.Hp + heal);
            }
        }

        if (Mode == ConvoyMode.Operation)
            RigShield = Math.Min(RigMaxHp / 3, RigShield + 120);
    }

    // =========================================================================
    // Part E: Queries, Floor Probes & Helpers
    // =========================================================================

    internal bool IsValidTargetNpc(int npcIndex)
    {
        if ((uint)npcIndex >= Main.maxNPCs) return false;
        NPC n = Main.npc[npcIndex];
        if (!n.active || n.friendly || n.immortal || n.dontTakeDamage || n.life <= 0)
            return false;

        if (Mode == ConvoyMode.ChapterC)
            return ChapterWorld.World is { Active: true } cw && cw.Ours(n);

        if (Mode == ConvoyMode.Operation)
            return _waveMark != 0 && n.GetGlobalNPC<BattleOrigin>().Wave == _waveMark;

        return false;
    }

    private bool HasEnemyOrNodeNear(Vector2 pos, float radius)
    {
        float rSq = radius * radius;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (IsValidTargetNpc(n.whoAmI) && n.DistanceSQ(pos) <= rSq)
                return true;
        }
        if (Mode == ConvoyMode.Operation && ActiveStage == 2)
        {
            for (int i = 0; i < WaypointCount; i++)
            {
                if (Waypoints[i].NodeAlive && Vector2.DistanceSquared(Waypoints[i].Pos - Vector2.UnitY * 24f, pos) <= rSq)
                    return true;
            }
        }
        return false;
    }

    private int FindBestValidEnemy(Vector2 from, float maxRange, bool preferBossOrElite, bool requireLineOfSight = false)
    {
        int bestIdx = -1;
        float bestScore = float.MaxValue;
        float maxRangeSq = maxRange * maxRange;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsValidTargetNpc(n.whoAmI)) continue;
            float distSq = n.DistanceSQ(from);
            if (distSq > maxRangeSq) continue;
            if (requireLineOfSight && !Collision.CanHitLine(from - Vector2.UnitY * 18f, 2, 2, n.Center, 2, 2))
                continue;

            float score = MathF.Sqrt(distSq);
            if (preferBossOrElite && (n.boss || n.ModNPC is TyranidWarrior or ChaosSpaceMarine or Berserker or PlagueMarine))
                score *= 0.62f;

            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = n.whoAmI;
            }
        }
        return bestIdx;
    }

    private int CountActiveWaveEnemies()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (IsValidTargetNpc(n.whoAmI))
                count++;
        }
        return count;
    }

    private int CountEnemiesWithin(Vector2 pos, float radius)
    {
        int count = 0;
        float rSq = radius * radius;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (IsValidTargetNpc(n.whoAmI) && n.DistanceSQ(pos) <= rSq)
                count++;
        }
        return count;
    }

    private static int CountNearbyLivingPlayers(Vector2 center)
    {
        int count = 0;
        float rSq = ConvoyConstants.EngageRadius * ConvoyConstants.EngageRadius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!p.dead && !p.ghost && p.DistanceSQ(center) <= rSq)
                count++;
        }
        return count;
    }

    private int FindUnitByKind(ConvoyUnitKind kind)
    {
        for (int i = 0; i < UnitCount; i++)
        {
            if (Units[i].Active && Units[i].Kind == kind)
                return i;
        }
        return -1;
    }

    internal static Vector2 GetUnitMuzzle(ref ConvoyUnit u)
    {
        Vector2 dir = u.AimAngle.ToRotationVector2();
        return u.Kind switch
        {
            ConvoyUnitKind.BattleTank => u.Pos + new Vector2(0f, -34f) + dir * 28f,
            ConvoyUnitKind.Artillery => u.Pos + new Vector2(-u.Facing * 4f, -30f) + dir * 36f,
            ConvoyUnitKind.SupplyRig => u.Pos + new Vector2(u.Facing * 10f, -36f) + dir * 16f,
            ConvoyUnitKind.HeavyGunner => u.Pos + new Vector2(u.Facing * 4f, -18f) + dir * 18f,
            _ => u.Pos + new Vector2(u.Facing * 2f, -20f) + dir * 16f
        };
    }

    private static bool TryProbeWalkableFloor(float worldX, float hintY, out float floorY)
    {
        floorY = hintY;
        int tx = (int)(worldX / 16f);
        int ty = (int)(hintY / 16f);
        if (!WorldGen.InWorld(tx, ty, 20))
            return false;

        for (int d = 0; d <= 4; d++)
        {
            for (int side = 0; side < (d == 0 ? 1 : 2); side++)
            {
                int j = ty + (side == 0 ? d : -d);
                if (!WorldGen.InWorld(tx, j, 20)) continue;
                Tile tile = Main.tile[tx, j];
                if (!tile.HasUnactuatedTile || !(Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                    continue;
                Tile above = Main.tile[tx, j - 1];
                if (above.HasUnactuatedTile && Main.tileSolid[above.TileType] && !Main.tileSolidTop[above.TileType])
                    continue;
                floorY = j * 16f;
                return true;
            }
        }
        return false;
    }

    // Room-safe floor/virtual waypoint resolver: tries Crusade.Ground first, then scans for an
    // open air pocket near hintY so enclosed rooms/multi-floor halls never break convoy routing.
    private static Vector2 FindFloorOrVirtual(Vector2 hint, Vector2 fallback)
    {
        float minX = 28f * 16f;
        float maxX = (Main.maxTilesX - 28f) * 16f;
        float minY = 28f * 16f;
        float maxY = (Main.maxTilesY - 28f) * 16f;
        Vector2 clamped = new(Math.Clamp(hint.X, minX, maxX), Math.Clamp(hint.Y, minY, maxY));

        if (Crusade.Ground(clamped, out Vector2 floor, width: 32, height: 48, rise: 14, drop: 18))
            return floor;

        if (TryProbeWalkableFloor(clamped.X, clamped.Y, out float nearY))
            return new Vector2(clamped.X, nearY);

        // Virtual rail fallback: find nearest clear 32x32 air pocket vertically near clamped.Y
        for (int dy = 0; dy <= 160; dy += 16)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 probe = new(clamped.X, Math.Clamp(clamped.Y + s * dy, minY, maxY));
                if (!Collision.SolidCollision(probe - new Vector2(16f, 40f), 32, 36))
                    return probe;
                if (dy == 0) break;
            }
        }
        return fallback != Vector2.Zero ? fallback : clamped;
    }

    private static float SmoothAngle(float current, float target, float factor)
    {
        float diff = MathHelper.WrapAngle(target - current);
        return MathHelper.WrapAngle(current + diff * factor);
    }
}
