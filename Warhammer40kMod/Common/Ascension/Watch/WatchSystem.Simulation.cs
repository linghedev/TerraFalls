using System;
using Warhammer40kMod.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;

namespace Warhammer40kMod.Common.Ascension;

public sealed partial class WatchSystem
{
    private void SpawnBranchCast(WatchBranch branch, Vector2 anchor, Vector2 vault, Vector2 leftPost, Vector2 rightPost, Vector2[] rescueSpots)
    {
        if (branch == WatchBranch.Rescue)
        {
            // Actor 0: Lamp-Warden (anchors near Sanctuary Vault, escorts & raises Shelter Dome)
            _scene.Actor0 = new WatchActor
            {
                Role = WatchRole.LampWarden,
                State = WatchActorState.Holding,
                Position = vault,
                Home = vault,
                Target = vault,
                Facing = 1,
                Hp = 180,
                MaxHp = 180
            };

            // Actors 1..3: Three distinct Gothic city residents stranded across multi-floor quarters
            WatchRole[] roles = [WatchRole.Apprentice, WatchRole.HearthKeeper, WatchRole.Archivist];
            byte[] hps = [100, 110, 95];
            for (int i = 0; i < 3; i++)
            {
                Vector2 spot = rescueSpots[i];
                WatchActor resident = new()
                {
                    Role = roles[i],
                    State = WatchActorState.Pinned,
                    Position = spot,
                    Home = spot,
                    Target = spot,
                    Facing = (sbyte)(spot.X < vault.X ? 1 : -1),
                    Hp = hps[i],
                    MaxHp = hps[i]
                };
                _scene.SetActor(i + 1, resident);
            }
        }
        else
        {
            // Actor 0: Watch-Sergeant (patrols street center & flank under heaviest pressure)
            _scene.Actor0 = new WatchActor
            {
                Role = WatchRole.WatchSergeant,
                State = WatchActorState.Holding,
                Position = anchor,
                Home = anchor,
                Target = anchor,
                Facing = 1,
                Hp = 220,
                MaxHp = 220
            };

            // Actor 1: Sapper-Corporal (West Barricade engineer & repair specialist)
            _scene.Actor1 = new WatchActor
            {
                Role = WatchRole.SapperCorporal,
                State = WatchActorState.Holding,
                Position = leftPost + new Vector2(22f, 0f),
                Home = leftPost + new Vector2(22f, 0f),
                Target = leftPost + new Vector2(22f, 0f),
                Facing = -1,
                Hp = 150,
                MaxHp = 150
            };

            // Actor 2: Heavy Gunner (East Barricade suppressing fire)
            _scene.Actor2 = new WatchActor
            {
                Role = WatchRole.HeavyGunner,
                State = WatchActorState.Holding,
                Position = rightPost - new Vector2(22f, 0f),
                Home = rightPost - new Vector2(22f, 0f),
                Target = rightPost - new Vector2(22f, 0f),
                Facing = 1,
                Hp = 160,
                MaxHp = 160
            };

            _scene.Actor3 = default;
        }
    }

    private void EnterPhase(WatchPhase next)
    {
        _scene.Phase = next;
        _scene.Tick = 0;

        switch (next)
        {
            case WatchPhase.StreetClash:
                _nextSpawnTick = 20;
                _rescueClearDelay = 0;
                _bombCooldown = _scene.Branch == WatchBranch.LastStand ? 1440 : 1680;
                SetBeat(_scene.Branch == WatchBranch.Rescue ? WatchBeat.RescueOrder : WatchBeat.DefenseOrder,
                    announce: true, _scene.Branch == WatchBranch.Rescue ? WatchAmber : WatchViolet);
                break;

            case WatchPhase.BombShock:
                _scene.BombCycle = 0;
                _scene.BombTotal = 2;
                _bombCooldown = 48;
                _nextSpawnTick = 90;
                SetBeat(WatchBeat.BombInbound, announce: true, WatchViolet);
                break;

            case WatchPhase.FinalPush:
                _nextSpawnTick = 120;
                _championShotTimer = 95;
                SpawnBreachChampion();
                SetBeat(WatchBeat.ChampionBreach, announce: true, WatchViolet);
                break;

            case WatchPhase.Won:
            case WatchPhase.Lost:
                _scene.BombTimer = 0;
                _scene.BombMaxTimer = 0;
                _scene.BombTarget = Vector2.Zero;
                _scene.ChampionIndex = -1;
                SetResolutionPoses(next == WatchPhase.Won);
                break;
        }

        SyncSnapshot();
    }

    private void SetResolutionPoses(bool won)
    {
        for (int i = 0; i < WatchSnapshot.MaxActors; i++)
        {
            WatchActor a = _scene.GetActor(i);
            if (!a.Alive) continue;
            if (won)
            {
                a.State = a.IsResident ? WatchActorState.Sheltered : WatchActorState.Saluting;
                if (a.IsResident) a.Position = _scene.Vault + new Vector2((i - 2) * 28f, 0f);
            }
            else
            {
                a.State = WatchActorState.Bracing;
            }
            _scene.SetActor(i, a);
        }
    }

    private void FinishEncounter(bool won)
    {
        if (!Active || _scene.Ending) return;
        TeardownEntities();

        won &= !Conquest.Assisted;
        WatchOutcome outcome;
        WatchBeat beat;
        if (!won)
        {
            outcome = WatchOutcome.Retreat;
            beat = WatchBeat.OutcomeRetreat;
        }
        else if (_scene.Branch == WatchBranch.Rescue)
        {
            bool perfect = _scene.Rescued >= 3 && _scene.LostResidents == 0;
            outcome = perfect ? WatchOutcome.PerfectRescue : WatchOutcome.CostlyRescue;
            beat = perfect ? WatchBeat.OutcomePerfectRescue : WatchBeat.OutcomeCostlyRescue;
        }
        else
        {
            bool unbroken = _scene.LeftBarricade > 0 && _scene.RightBarricade > 0;
            outcome = unbroken ? WatchOutcome.UnbrokenLine : WatchOutcome.BloodyHold;
            beat = unbroken ? WatchBeat.OutcomeUnbrokenLine : WatchBeat.OutcomeBloodyHold;
        }

        _scene.Outcome = outcome;
        _scene.Away = 0;
        SetBeat(beat, announce: true, won ? Color.Gold : Color.LightGray);

        if (won)
            AwardVictoryRewards(outcome);

        EnterPhase(won ? WatchPhase.Won : WatchPhase.Lost);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;

        // Decrement per-player command throttles on server/SP (zero-allocation fixed array)
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
                if (_playerActionDelay[i] > 0)
                    _playerActionDelay[i]--;
        }

        if (!Active) return;

        // Client-side lightweight visual prediction between snapshots
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (_scene.Away == 0 || _scene.Ending)
                AdvanceClockOnly();
            return;
        }

        if (_scene.Ending)
        {
            AdvanceClockOnly();
            if (_scene.Tick >= EndSceneTicks)
            {
                ResetEncounter();
                SyncSnapshot();
            }
            return;
        }

        Player leader = NearestArenaPlayer(_scene.Anchor, out int partyCount);
        if (leader == null)
        {
            _scene.Away++;
            if (_scene.Away >= WithdrawalLimit)
            {
                FinishEncounter(false);
                return;
            }
            if (_scene.Away % 20 == 1)
                SyncSnapshot();
            return;
        }

        bool returned = _scene.Away != 0;
        _scene.Away = 0;
        AdvanceClockOnly();
        if (returned) SyncSnapshot();

        UpdateActiveBombTimer();
        UpdateActors(leader);
        RecoverFallenSkyIslandEnemies();

        switch (_scene.Phase)
        {
            case WatchPhase.EntryStorm:
                SimulateEntryStorm(leader);
                break;
            case WatchPhase.StreetClash:
                SimulateStreetClash(leader);
                break;
            case WatchPhase.BombShock:
                SimulateBombShock(leader);
                break;
            case WatchPhase.FinalPush:
                SimulateFinalPush(leader);
                break;
        }

        int syncRate = _scene.BombActive ? 8 : 16;
        if (_scene.Tick % syncRate == 0)
            SyncSnapshot();
    }

    private void AdvanceClockOnly()
    {
        _scene.Tick++;
        _scene.Age++;
        _scene.BeatAge++;
        if (_scene.ShelterTimer > 0) _scene.ShelterTimer--;
        if (_scene.SignalCooldown > 0) _scene.SignalCooldown--;
        _scene.Fade = _scene.Ending
            ? Math.Clamp((EndSceneTicks - _scene.Tick) / 80f, 0f, 1f)
            : Math.Min(1f, _scene.Age / 45f);

        for (int i = 0; i < WatchSnapshot.MaxActors; i++)
        {
            WatchActor a = _scene.GetActor(i);
            if (a.Role == WatchRole.None) continue;
            a.AnimTick++;
            if (a.HitFlash > 0) a.HitFlash--;
            if (a.ActionTimer > 0 && a.State != WatchActorState.Downed) a.ActionTimer--;
            _scene.SetActor(i, a);
        }
    }

    private void SimulateEntryStorm(Player leader)
    {
        if (_scene.Tick == 150)
        {
            SetBeat(_scene.ChapterAKnown ? WatchBeat.ChapterACallback : (_scene.Branch == WatchBranch.Rescue ? WatchBeat.RescueOrder : WatchBeat.DefenseOrder));
            BroadcastPulse(WatchPulseKind.BreachStrike, _scene.LeftPost - Vector2.UnitY * 80f);
            SyncSnapshot();
        }
        else if (_scene.Tick == 310)
        {
            BroadcastPulse(WatchPulseKind.BreachStrike, _scene.RightPost - Vector2.UnitY * 80f);
            // Spawn 2 vanguard breachers so the entry storm is immediately playable!
            SpawnRaider(0, WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, 0));
            SpawnRaider(1, WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, 1));
            SyncSnapshot();
        }

        if (_scene.Tick >= EntryStormTicks)
            EnterPhase(WatchPhase.StreetClash);
    }

    private void SimulateStreetClash(Player leader)
    {
        if (_scene.Tick >= StreetClashLimit)
        {
            // On timed resolution: if Rescue saved at least 1 resident or Last Stand still has a barricade,
            // escalate to BombShock climax; otherwise retreat.
            bool canEscalate = _scene.Branch == WatchBranch.Rescue
                ? _scene.Rescued > 0
                : (_scene.LeftBarricade + _scene.RightBarricade) > 0;
            if (canEscalate) EnterPhase(WatchPhase.BombShock);
            else FinishEncounter(false);
            return;
        }

        // Maintain readable, capped pressure (max 6 active non-bomb Watch enemies)
        if (_scene.Tick >= _nextSpawnTick && CountActiveRaiders() < 6)
        {
            int slot = FirstOpenSlot();
            if (slot >= 0)
            {
                Vector2 landing = WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, _waveCounter++);
                SpawnRaider(slot, landing);
            }
            _nextSpawnTick = _scene.Tick + (_scene.Branch == WatchBranch.LastStand ? 92 : 108);
        }

        // Mid-clash preview Warp-Shock Bomb so players experience the counterplay early!
        if (_bombCooldown > 0) _bombCooldown--;
        if (_bombCooldown == 0 && _activeBombNpc < 0 && _scene.Kills >= Math.Max(3, _scene.Quota / 3))
        {
            if (!_scene.ShelterActive)
            {
                _scene.ShelterPos = ResolveShelterAnchor(leader);
                _scene.ShelterTimer = 390;
            }
            SpawnShockBomb(cycle: 0, fuseTicks: 315);
            _bombCooldown = 2400; // One preview bomb during StreetClash
        }

        if (_scene.Branch == WatchBranch.Rescue)
        {
            // Fail if all 3 residents are lost or Lamp-Warden falls
            if (_scene.LostResidents >= 3 || !_scene.Actor0.Alive)
            {
                FinishEncounter(false);
                return;
            }
            // Escalate once all remaining living residents are sheltered in the Vault and any preview bomb clears.
            // Brief 45-tick beat lets the final "3/3 saved" HUD/caption read cleanly before BombShock begins.
            if (_scene.Rescued + _scene.LostResidents >= 3 && _scene.Rescued >= 1 && _activeBombNpc < 0)
            {
                if (++_rescueClearDelay >= 45)
                {
                    _rescueClearDelay = 0;
                    EnterPhase(WatchPhase.BombShock);
                }
                return;
            }
            _rescueClearDelay = 0;
        }
        else
        {
            // Last Stand: update barricade pressure & fail if both barricades fall
            if (_scene.Tick % 24 == 0)
            {
                UpdateBarricades();
                if (_scene.LeftBarricade == 0 && _scene.RightBarricade == 0)
                {
                    FinishEncounter(false);
                    return;
                }
            }
            if (_scene.Kills >= _scene.Quota && _activeBombNpc < 0)
            {
                EnterPhase(WatchPhase.BombShock);
                return;
            }
        }
    }

    private void SimulateBombShock(Player leader)
    {
        if (_scene.Tick >= BombShockLimit)
        {
            EnterPhase(WatchPhase.FinalPush);
            return;
        }

        if (_scene.Branch == WatchBranch.Rescue && !_scene.Actor0.Alive)
        {
            FinishEncounter(false);
            return;
        }
        if (_scene.Branch == WatchBranch.LastStand && _scene.Tick % 24 == 0)
        {
            UpdateBarricades();
            if (_scene.LeftBarricade == 0 && _scene.RightBarricade == 0)
            {
                FinishEncounter(false);
                return;
            }
        }

        // Light escort harassment while bomb is armed
        if (_scene.Tick >= _nextSpawnTick && CountActiveRaiders() < 4)
        {
            Vector2 landing = WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, _waveCounter++);
            SpawnRaider(slot: -1, landing);
            _nextSpawnTick = _scene.Tick + 160;
        }

        if (_activeBombNpc < 0)
        {
            if (_scene.BombCycle >= _scene.BombTotal)
            {
                EnterPhase(WatchPhase.FinalPush);
                return;
            }
            if (_bombCooldown > 0)
            {
                _bombCooldown--;
                return;
            }

            _scene.BombCycle++;
            // Automatically raise the Lamp-Warden / Watch-Sergeant Shelter Zone as the bomb drops so
            // players always have both Intercept AND Shelter counterplay available!
            _scene.ShelterPos = ResolveShelterAnchor(leader);
            _scene.ShelterTimer = 390;
            SpawnShockBomb(_scene.BombCycle, fuseTicks: _scene.BombCycle == 1 ? 300 : 270);
            _bombCooldown = 140;
            SyncSnapshot();
        }
    }

    private void SimulateFinalPush(Player leader)
    {
        if (_championSlain)
        {
            FinishEncounter(true);
            return;
        }
        if (_scene.Tick >= FinalPushLimit)
        {
            FinishEncounter(false);
            return;
        }
        if (_scene.Branch == WatchBranch.Rescue && !_scene.Actor0.Alive)
        {
            FinishEncounter(false);
            return;
        }
        if (_scene.Branch == WatchBranch.LastStand && _scene.Tick % 24 == 0)
        {
            UpdateBarricades();
            if (_scene.LeftBarricade == 0 && _scene.RightBarricade == 0)
            {
                FinishEncounter(false);
                return;
            }
        }

        NPC champ = GetChampionNpc();
        if (champ == null)
        {
            FinishEncounter(true);
            return;
        }

        // Keep the Breach-Champion from falling off a sky island
        if (champ.Center.Y > _scene.Anchor.Y + 460f || champ.DistanceSQ(_scene.Anchor) > 1200f * 1200f)
        {
            champ.Bottom = WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, _waveCounter++);
            champ.velocity = new Vector2(0f, -3f);
            champ.netUpdate = true;
        }

        // Telegraphed breach rift volley from the Champion
        if (--_championShotTimer <= 0)
        {
            _championShotTimer = 115;
            Vector2 dir = (leader.Center - champ.Center).SafeNormalize(Vector2.UnitX * champ.direction);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 vel = dir.RotatedBy(i * 0.22f) * 7.6f;
                int pid = Projectile.NewProjectile(champ.GetSource_FromAI(), champ.Center, vel,
                    ModContent.ProjectileType<WatchRiftBolt>(), 24, 1.5f, Main.myPlayer);
                if ((uint)pid < Main.maxProjectiles && Main.projectile[pid].TryGetGlobalProjectile<WatchGlobalProjectile>(out var pTag))
                    pTag.WatchMark = _mark;
            }
        }

        // One final reinforcement raider at low cap so the climax stays crisp
        if (_scene.Tick >= _nextSpawnTick && CountActiveRaiders() < 3)
        {
            SpawnRaider(-1, WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, _waveCounter++));
            _nextSpawnTick = _scene.Tick + 210;
        }
    }

    private void SpawnShockBomb(int cycle, int fuseTicks)
    {
        Vector2 targetFloor = WatchStage.FindBombTarget(_scene.Branch, _scene.Anchor, _scene.Vault, _scene.LeftPost, _scene.RightPost, cycle);
        Vector2 spawnPos = targetFloor - new Vector2(0f, 340f);
        if (!WorldGen.InWorld((int)(spawnPos.X / 16f), (int)(spawnPos.Y / 16f), 16))
            spawnPos = targetFloor - new Vector2(0f, 120f);

        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_watch"), (int)spawnPos.X, (int)spawnPos.Y,
            ModContent.NPCType<WatchShockBomb>(), ai0: targetFloor.Y, ai1: fuseTicks, ai2: fuseTicks);
        if ((uint)id >= Main.maxNPCs) return;

        NPC bomb = Main.npc[id];
        int party = CountNearbyCleanPlayers(_scene.Anchor);
        bomb.life = bomb.lifeMax = 460 + 160 * Math.Clamp(party - 1, 0, 3);
        WatchGlobalNpc tag = bomb.GetGlobalNPC<WatchGlobalNpc>();
        tag.WatchMark = _mark;
        bomb.netUpdate = true;

        _activeBombNpc = id;
        _scene.BombTarget = targetFloor;
        _scene.BombTimer = (short)fuseTicks;
        _scene.BombMaxTimer = (short)fuseTicks;
        SetBeat(WatchBeat.BombInbound, announce: false);
        Words.Announce("Ascension.Watch.BombIncoming", WatchViolet);
        SyncSnapshot();
    }

    private void UpdateActiveBombTimer()
    {
        if (_activeBombNpc < 0)
        {
            _scene.BombTimer = 0;
            _scene.BombMaxTimer = 0;
            return;
        }

        if ((uint)_activeBombNpc >= Main.maxNPCs || !Main.npc[_activeBombNpc].active || Main.npc[_activeBombNpc].type != ModContent.NPCType<WatchShockBomb>())
        {
            _activeBombNpc = -1;
            _scene.BombTimer = 0;
            _scene.BombMaxTimer = 0;
            return;
        }

        NPC bomb = Main.npc[_activeBombNpc];
        _scene.BombTimer = (short)Math.Clamp((int)bomb.ai[1], 0, short.MaxValue);
        _scene.BombMaxTimer = (short)Math.Clamp((int)bomb.ai[2], 1, short.MaxValue);
    }

    internal void OnBombIntercepted(Vector2 where)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active) return;

        _activeBombNpc = -1;
        _scene.BombTimer = 0;
        _scene.BombMaxTimer = 0;
        _scene.BombTarget = Vector2.Zero;
        _scene.Intercepts++;
        SetBeat(WatchBeat.BombIntercepted, announce: true, WatchCyan);
        BroadcastPulse(WatchPulseKind.Intercept, where);

        // Counter-shock backlash: damage & knock back nearby Watch enemies and empower players!
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsOurNpc(n) || n.type == ModContent.NPCType<WatchShockBomb>() || n.DistanceSQ(where) > 360f * 360f)
                continue;
            int dmg = n.GetGlobalNPC<WatchGlobalNpc>().IsChampion ? 140 : 195;
            int dir = Math.Sign(n.Center.X - where.X);
            if (dir == 0) dir = 1;
            NPC.HitInfo hit = n.CalculateHitInfo(dmg, dir, crit: true, knockBack: 7f);
            n.StrikeNPC(hit, noPlayerInteraction: true);
            if (Main.netMode == NetmodeID.Server) NetMessage.SendStrikeNPC(n, hit);
            BroadcastTracer(where, n.Center, style: 2);
        }

        GrantArenaResolve(where, 680f, 360);
        if (_scene.Branch == WatchBranch.LastStand)
        {
            if (_scene.LeftBarricade > 0) _scene.LeftBarricade = (byte)Math.Min(100, _scene.LeftBarricade + 12);
            if (_scene.RightBarricade > 0) _scene.RightBarricade = (byte)Math.Min(100, _scene.RightBarricade + 12);
        }
        SyncSnapshot();
    }

    internal void OnBombDetonated(Vector2 where, NPC bomb)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active) return;

        _activeBombNpc = -1;
        _scene.BombTimer = 0;
        _scene.BombMaxTimer = 0;
        _scene.BombTarget = Vector2.Zero;

        int pid = Projectile.NewProjectile(bomb.GetSource_FromAI(), where, Vector2.Zero,
            ModContent.ProjectileType<WatchShockWave>(), 36, 4f, Main.myPlayer);
        if ((uint)pid < Main.maxProjectiles && Main.projectile[pid].TryGetGlobalProjectile<WatchGlobalProjectile>(out var pTag))
            pTag.WatchMark = _mark;

        BroadcastPulse(WatchPulseKind.BombBlast, where);

        // Check players and actors inside vs outside the golden Shelter Zone
        bool anySheltered = false;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!PlayerInArena(p)) continue;
            if (IsPointSheltered(p.Center))
            {
                anySheltered = true;
                p.AddBuff(ModContent.BuffType<WatchResolve>(), 300);
            }
        }

        // Apply blast to un-sheltered actors or barricades (zero tile damage!)
        if (_scene.Branch == WatchBranch.Rescue)
        {
            for (int i = 0; i < WatchSnapshot.MaxActors; i++)
            {
                WatchActor a = _scene.GetActor(i);
                if (!a.Alive || a.State == WatchActorState.Sheltered) continue;
                if (IsPointSheltered(a.Position - Vector2.UnitY * 22f))
                {
                    anySheltered = true;
                    a.State = a.IsWarden ? WatchActorState.Bracing : a.State;
                    a.ActionTimer = 45;
                }
                else if (a.Position.Distance(where) <= WatchStage.BombBlastRadius + 60f)
                {
                    DamageActor(ref a, 32);
                }
                _scene.SetActor(i, a);
            }
        }
        else
        {
            if (_scene.LeftBarricade > 0 && !IsPointSheltered(_scene.LeftPost) && _scene.LeftPost.Distance(where) <= WatchStage.BombBlastRadius + 70f)
                _scene.LeftBarricade = (byte)Math.Max(0, _scene.LeftBarricade - 24);
            if (_scene.RightBarricade > 0 && !IsPointSheltered(_scene.RightPost) && _scene.RightPost.Distance(where) <= WatchStage.BombBlastRadius + 70f)
                _scene.RightBarricade = (byte)Math.Max(0, _scene.RightBarricade - 24);
        }

        if (anySheltered)
        {
            _scene.ShelteredCount++;
            SetBeat(WatchBeat.BombSheltered, announce: true, WatchAmber);
            BroadcastPulse(WatchPulseKind.ShelterBlock, _scene.ShelterPos);
        }
        else
        {
            SetBeat(WatchBeat.BombShockHit, announce: true, Color.OrangeRed);
        }

        SyncSnapshot();
    }

    internal void OnEnemyKilled(NPC npc, WatchGlobalNpc tag)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || tag.WatchMark != _mark) return;
        if (npc.type == ModContent.NPCType<WatchShockBomb>()) return;

        if (tag.IsChampion)
        {
            _championSlain = true;
            return;
        }

        if (_scene.Phase == WatchPhase.StreetClash && tag.Slot > 0 && tag.Slot <= 31)
        {
            _fallenMask |= 1u << (tag.Slot - 1);
            _scene.Kills = (byte)Math.Min(255, System.Numerics.BitOperations.PopCount(_fallenMask));
        }
    }

    private void UpdateActors(Player leader)
    {
        if (_scene.Branch == WatchBranch.Rescue)
            UpdateRescueCast(leader);
        else
            UpdateLastStandCast(leader);
    }

    private void UpdateRescueCast(Player leader)
    {
        // Actor 0: Lamp-Warden guards the Sanctuary Vault during BombShock/FinalPush and patrols close to Vault
        // during StreetClash so the Lantern Halo and Golden Shelter Dome always cover the Sanctuary Vault.
        WatchActor warden = _scene.Actor0;
        if (warden.Alive)
        {
            bool holdVault = _scene.BombActive || _scene.Phase is WatchPhase.BombShock or WatchPhase.FinalPush;
            Vector2 desired = holdVault ? _scene.Vault : PickWardenDestination(leader);
            StepActorToward(ref warden, desired, speed: holdVault ? 3.2f : 2.35f, allowTether: true);
            warden.State = _scene.BombActive ? WatchActorState.Bracing : WatchActorState.Holding;

            if (_scene.Tick % 45 == 0)
                GrantArenaResolve(warden.Position - Vector2.UnitY * 22f, 165f, 120);

            _scene.Actor0 = warden;
        }

        // Actors 1..3: Residents
        for (int i = 1; i <= 3; i++)
        {
            WatchActor res = _scene.GetActor(i);
            if (!res.Alive || res.State == WatchActorState.Sheltered) continue;

            if (res.State == WatchActorState.Downed)
            {
                // Standing near a downed resident revives them in 1.5 seconds (90 ticks); bleedout pauses while reviving.
                Player medic = FindPlayerNear(res.Position, 120f);
                if (medic != null)
                {
                    if (res.ActionTimer < 250) res.ActionTimer++;
                    if (res.ActionTimer >= 90)
                    {
                        res.State = WatchActorState.Following;
                        res.Hp = (byte)Math.Max(50, (int)(res.MaxHp * 0.65f));
                        res.DownTimer = 0;
                        res.ActionTimer = 0;
                        res.StuckTicks = 0;
                        SetBeat(WatchBeat.ResidentRevived, announce: true, WatchAmber);
                        BroadcastPulse(WatchPulseKind.ResidentSaved, res.Position - Vector2.UnitY * 22f);
                    }
                }
                else
                {
                    if (res.ActionTimer > 0) res.ActionTimer--;
                    if (++res.DownTimer >= 1080) // 18 seconds to revive
                    {
                        res.State = WatchActorState.Lost;
                        res.Hp = 0;
                        _scene.LostResidents++;
                        SetBeat(WatchBeat.ResidentLost, announce: true, Color.OrangeRed);
                    }
                }
                _scene.SetActor(i, res);
                continue;
            }

            if (res.State == WatchActorState.Pinned)
            {
                // Player reaching resident rallies them to evacuate toward the Sanctuary Vault!
                Player rescuer = FindPlayerNear(res.Position, 160f);
                if (rescuer != null)
                {
                    res.State = WatchActorState.Following;
                    res.StuckTicks = 0;
                    res.Facing = (sbyte)(rescuer.Center.X >= res.Position.X ? 1 : -1);
                    SetBeat(WatchBeat.ResidentRallied, announce: true, WatchAmber);
                    BroadcastPulse(WatchPulseKind.RallySignal, res.Position - Vector2.UnitY * 24f);
                }
            }
            else if (res.State == WatchActorState.Following)
            {
                // During Bomb Shock, sprint into the Golden Shelter Dome; otherwise evacuate directly to the Vault,
                // moving briskly when escorted by a nearby player.
                bool seekingShelter = _scene.BombActive && _scene.ShelterActive;
                Vector2 dest = seekingShelter ? _scene.ShelterPos : _scene.Vault;
                float speed = seekingShelter
                    ? 3.1f
                    : (FindPlayerNear(res.Position, 340f) != null ? 3.0f : 2.4f);

                StepActorToward(ref res, dest, speed: speed, allowTether: true);

                // Check Sanctuary Vault delivery on the Vault's actual floor level (must descend from upper overpasses).
                if (MathF.Abs(res.Position.X - _scene.Vault.X) <= 96f
                    && MathF.Abs(res.Position.Y - _scene.Vault.Y) <= 56f)
                {
                    res.State = WatchActorState.Sheltered;
                    res.Position = _scene.Vault + new Vector2((i - 2) * 26f, 0f);
                    res.Hp = res.MaxHp;
                    res.StuckTicks = 0;
                    _scene.Rescued++;
                    SetBeat(WatchBeat.ResidentSheltered, announce: true, Color.Gold);
                    BroadcastPulse(WatchPulseKind.ResidentSaved, _scene.Vault - Vector2.UnitY * 26f);
                    HealArenaPlayers(_scene.Vault, 340f, 25);
                    SyncSnapshot();
                }
            }

            // Enemy pressure on exposed residents (throttled every 36 ticks; pinned residents protected during EntryStorm).
            bool vulnerable = res.State == WatchActorState.Following
                || (res.State == WatchActorState.Pinned && _scene.Phase != WatchPhase.EntryStorm);
            if (vulnerable && _scene.Tick % 36 == i * 7)
            {
                if (CountEnemiesNear(res.Position - Vector2.UnitY * 22f, 82f) > 0)
                {
                    bool playerShielding = FindPlayerNear(res.Position, 128f) != null;
                    int dmg = playerShielding ? 6 : 13;
                    DamageActor(ref res, dmg);
                }
            }

            _scene.SetActor(i, res);
        }
    }

    private void UpdateLastStandCast(Player leader)
    {
        // Actor 0: Watch-Sergeant holds the central crossroad when both barricades are clear,
        // and shifts to reinforce whichever flank is damaged or under heavier enemy pressure.
        WatchActor sgt = _scene.Actor0;
        if (sgt.Alive)
        {
            Vector2 targetPost = _scene.Anchor;
            if (_scene.BombActive && _scene.ShelterActive)
            {
                targetPost = _scene.ShelterPos;
            }
            else if (_scene.LeftBarricade > 0 || _scene.RightBarricade > 0)
            {
                int westFoes = _scene.LeftBarricade > 0 ? CountEnemiesNear(_scene.LeftPost - Vector2.UnitY * 24f, 220f) : 0;
                int eastFoes = _scene.RightBarricade > 0 ? CountEnemiesNear(_scene.RightPost - Vector2.UnitY * 24f, 220f) : 0;
                if (_scene.LeftBarricade > 0 && (_scene.LeftBarricade < _scene.RightBarricade || westFoes > eastFoes))
                    targetPost = _scene.LeftPost + new Vector2(30f, 0f);
                else if (_scene.RightBarricade > 0 && (_scene.RightBarricade < _scene.LeftBarricade || eastFoes > westFoes))
                    targetPost = _scene.RightPost - new Vector2(30f, 0f);
            }

            StepActorToward(ref sgt, targetPost, speed: 2.4f, allowTether: true);
            sgt.State = _scene.BombActive ? WatchActorState.Bracing : WatchActorState.Holding;

            if (_scene.Tick % 45 == 0)
                GrantArenaResolve(sgt.Position - Vector2.UnitY * 22f, 180f, 120);

            _scene.Actor0 = sgt;
        }

        // Actor 1: Sapper-Corporal tends West Barricade; repairs when enemies are cleared
        WatchActor sapper = _scene.Actor1;
        if (sapper.Alive)
        {
            bool westSafe = CountEnemiesNear(_scene.LeftPost, 130f) == 0;
            sapper.State = _scene.LeftBarricade > 0 && _scene.LeftBarricade < 100 && westSafe
                ? WatchActorState.Repairing : WatchActorState.Holding;
            _scene.Actor1 = sapper;
        }

        // Actor 2: Heavy Gunner holds East Barricade
        WatchActor gunner = _scene.Actor2;
        if (gunner.Alive)
        {
            gunner.State = _scene.RightBarricade > 0 ? WatchActorState.Holding : WatchActorState.Bracing;
            _scene.Actor2 = gunner;
        }

        // Real server-authoritative garrison fire!
        if (++_guardShotTimer >= 34)
        {
            _guardShotTimer = 0;
            bool useSergeant = (_scene.Tick / 34) % 2 == 0;
            if (useSergeant && _scene.Actor0.Alive)
                FireGuardShot(ref _scene.Actor0, range: 520f, damage: 34, style: 0);
            else if (_scene.Actor2.Alive && _scene.RightBarricade > 0)
                FireGuardShot(ref _scene.Actor2, range: 580f, damage: 30, style: 1);
            else if (_scene.Actor1.Alive && _scene.LeftBarricade > 0)
                FireGuardShot(ref _scene.Actor1, range: 460f, damage: 28, style: 0);
        }
    }

    private void FireGuardShot(ref WatchActor shooter, float range, int damage, byte style)
    {
        Vector2 muzzle = shooter.Position - Vector2.UnitY * 32f;
        NPC best = null;
        float bestSq = range * range;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsOurNpc(n) || n.friendly || n.immortal || n.dontTakeDamage || n.life <= 0) continue;
            if (n.type == ModContent.NPCType<WatchShockBomb>()) continue; // Let the player own bomb intercepts!
            float dSq = n.Center.DistanceSQ(muzzle);
            if (dSq >= bestSq) continue;
            if (!Collision.CanHitLine(muzzle, 2, 2, n.Center, 2, 2)) continue;
            best = n;
            bestSq = dSq;
        }

        if (best == null) return;

        shooter.Facing = (sbyte)(best.Center.X >= muzzle.X ? 1 : -1);
        shooter.State = WatchActorState.Firing;
        shooter.ActionTimer = 14;

        NPC.HitInfo hit = best.CalculateHitInfo(damage, shooter.Facing, crit: false, knockBack: 1.5f);
        best.StrikeNPC(hit, noPlayerInteraction: true);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendStrikeNPC(best, hit);

        BroadcastTracer(muzzle, best.Center, style);
    }

    private void FireSynchronizedGarrisonVolley(Player caller)
    {
        if (_scene.Actor0.Alive) FireGuardShot(ref _scene.Actor0, 620f, 52, 0);
        if (_scene.Actor1.Alive) FireGuardShot(ref _scene.Actor1, 560f, 44, 0);
        if (_scene.Actor2.Alive) FireGuardShot(ref _scene.Actor2, 640f, 48, 1);
    }

    private void UpdateBarricades()
    {
        byte prevL = _scene.LeftBarricade;
        byte prevR = _scene.RightBarricade;

        _scene.LeftBarricade = StepBarricade(_scene.LeftPost, _scene.LeftBarricade, sapperBonus: _scene.Actor1.Alive);
        _scene.RightBarricade = StepBarricade(_scene.RightPost, _scene.RightBarricade, sapperBonus: false);

        if ((prevL > 0 && _scene.LeftBarricade == 0) || (prevR > 0 && _scene.RightBarricade == 0))
            SetBeat(WatchBeat.BarricadeBreached, announce: true, Color.OrangeRed);
    }

    private byte StepBarricade(Vector2 post, byte integrity, bool sapperBonus)
    {
        if (integrity == 0) return 0;
        int attackers = CountEnemiesNear(post - Vector2.UnitY * 24f, 138f);
        int delta = -Math.Min(10, attackers * 3);

        bool playerNear = FindPlayerNear(post, 104f) != null;
        if (playerNear && attackers == 0)
            delta += sapperBonus ? 5 : 4;
        else if (sapperBonus && attackers == 0 && integrity < 100)
            delta += 1;

        return (byte)Math.Clamp(integrity + delta, 0, 100);
    }

    private bool ReinforceNearestBarricade(Player p, int amount)
    {
        float dL = _scene.LeftBarricade > 0 ? p.Distance(_scene.LeftPost) : float.MaxValue;
        float dR = _scene.RightBarricade > 0 ? p.Distance(_scene.RightPost) : float.MaxValue;

        if (dL <= dR && dL <= 360f && _scene.LeftBarricade > 0)
        {
            _scene.LeftBarricade = (byte)Math.Min(100, _scene.LeftBarricade + amount);
            BroadcastPulse(WatchPulseKind.BarricadeRepair, _scene.LeftPost - Vector2.UnitY * 26f);
            return true;
        }
        if (dR <= 360f && _scene.RightBarricade > 0)
        {
            _scene.RightBarricade = (byte)Math.Min(100, _scene.RightBarricade + amount);
            BroadcastPulse(WatchPulseKind.BarricadeRepair, _scene.RightPost - Vector2.UnitY * 26f);
            return true;
        }
        return false;
    }

    private int RallyResidentsNear(Player p, float radius)
    {
        int count = 0;
        float rSq = radius * radius;
        float reviveSq = 200f * 200f;
        for (int i = 1; i <= 3; i++)
        {
            WatchActor a = _scene.GetActor(i);
            if (!a.Alive) continue;
            float dSq = MathF.Min(a.Position.DistanceSQ(p.Bottom), a.Position.DistanceSQ(p.Center));
            if (a.State == WatchActorState.Pinned && dSq <= rSq)
            {
                a.State = WatchActorState.Following;
                a.StuckTicks = 0;
                a.Facing = (sbyte)(p.Center.X >= a.Position.X ? 1 : -1);
                count++;
                _scene.SetActor(i, a);
            }
            else if (a.State == WatchActorState.Following && dSq <= rSq)
            {
                a.Hp = (byte)Math.Min(a.MaxHp, a.Hp + 16);
                count++;
                _scene.SetActor(i, a);
            }
            else if (a.State == WatchActorState.Downed && dSq <= reviveSq)
            {
                a.DownTimer = (ushort)Math.Max(0, a.DownTimer - 120);
                a.ActionTimer = (byte)Math.Min(250, a.ActionTimer + 45);
                if (a.ActionTimer >= 90)
                {
                    a.State = WatchActorState.Following;
                    a.Hp = (byte)Math.Max(50, (int)(a.MaxHp * 0.65f));
                    a.DownTimer = 0;
                    a.ActionTimer = 0;
                    a.StuckTicks = 0;
                    SetBeat(WatchBeat.ResidentRevived, announce: true, WatchAmber);
                    BroadcastPulse(WatchPulseKind.ResidentSaved, a.Position - Vector2.UnitY * 22f);
                }
                count++;
                _scene.SetActor(i, a);
            }
        }
        return count;
    }

    private void DrawEnemyAggro(Player p, float radius)
    {
        float rSq = radius * radius;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsOurNpc(n) || n.DistanceSQ(p.Center) > rSq) continue;
            n.target = p.whoAmI;
            n.netUpdate = true;
        }
    }

    private void DamageActor(ref WatchActor a, int dmg)
    {
        a.HitFlash = 14;
        if (a.Hp > dmg)
        {
            a.Hp -= (byte)dmg;
            return;
        }

        if (a.IsResident)
        {
            a.Hp = 1;
            a.State = WatchActorState.Downed;
            a.DownTimer = 0;
            a.ActionTimer = 0;
            SetBeat(WatchBeat.ResidentDowned, announce: true, Color.OrangeRed);
        }
        else
        {
            // Warden/Sergeant recovers at critical HP rather than deleting, except Warden at 0 loses rescue
            if (a.IsWarden)
            {
                a.Hp = 0;
                a.State = WatchActorState.Lost;
            }
            else
            {
                a.Hp = (byte)Math.Max(20, a.MaxHp / 4);
                a.State = WatchActorState.Bracing;
            }
        }
    }

    private Vector2 PickWardenDestination(Player leader)
    {
        Vector2 focus = leader.Bottom;
        for (int i = 1; i <= 3; i++)
        {
            WatchActor r = _scene.GetActor(i);
            if (r.Alive && r.State == WatchActorState.Following)
            {
                focus = r.Position;
                break;
            }
        }

        // Keep the Lamp-Warden anchored within 88px of the Sanctuary Vault so the Vault is always
        // covered by the Lantern Halo and Golden Shelter Dome.
        float dx = Math.Clamp((focus.X - _scene.Vault.X) * 0.35f, -88f, 88f);
        return new Vector2(_scene.Vault.X + dx, _scene.Vault.Y);
    }

    private Vector2 ResolveShelterAnchor(Player caller)
    {
        if (_scene.Branch == WatchBranch.Rescue)
        {
            if (_scene.Actor0.Alive && _scene.Actor0.Position.DistanceSQ(_scene.Vault) <= 104f * 104f)
                return _scene.Actor0.Position;
            return _scene.Vault;
        }

        if (_scene.Actor0.Alive)
            return _scene.Actor0.Position;
        if (_scene.LeftBarricade >= _scene.RightBarricade && _scene.LeftBarricade > 0)
            return _scene.LeftPost;
        if (_scene.RightBarricade > 0)
            return _scene.RightPost;
        return _scene.Anchor;
    }

    private void StepActorToward(ref WatchActor actor, Vector2 dest, float speed, bool allowTether)
    {
        Vector2 prev = actor.Position;
        Vector2 delta = dest - prev;
        float distX = MathF.Abs(delta.X);
        float distY = MathF.Abs(delta.Y);

        if (distX < 18f && distY < 32f)
        {
            actor.StuckTicks = 0;
            return;
        }

        int dir = delta.X >= 0f ? 1 : -1;
        if (distX >= 4f)
            actor.Facing = (sbyte)dir;

        float stepX = distX >= 2f ? MathF.Min(speed, distX) * dir : 0f;
        bool wantDrop = delta.Y > 40f;
        bool wantClimb = delta.Y < -40f;
        bool moved = false;

        // 1. Prioritize platform descent / stairwell climb when destination is on another story.
        if ((wantDrop || wantClimb) && TryVerticalFloorStep(prev, stepX * 0.65f, wantDrop, out Vector2 vertFeet))
        {
            actor.Position = vertFeet;
            moved = vertFeet.DistanceSQ(prev) >= 0.25f;
        }

        // 2. Continuous pixel-X horizontal walking (never quantizes back to tile center!).
        if (!moved && MathF.Abs(stepX) > 0.01f && TryHorizontalFloorStep(prev, stepX, dest.Y, out Vector2 horizFeet))
        {
            actor.Position = horizFeet;
            moved = horizFeet.DistanceSQ(prev) >= 0.25f;
        }

        // 3. Pure vertical shaft fallback when horizontally pressed against a stairwell wall:
        // try current X first, then nudge slightly away from the blocking wall back into the shaft.
        if (!moved && (wantDrop || wantClimb))
        {
            if (TryVerticalFloorStep(prev, 0f, wantDrop, out Vector2 shaftFeet))
            {
                actor.Position = shaftFeet;
                moved = shaftFeet.DistanceSQ(prev) >= 0.25f;
            }
            else if (TryVerticalFloorStep(prev, -dir * 10f, wantDrop, out Vector2 nudgedFeet))
            {
                actor.Position = nudgedFeet;
                moved = nudgedFeet.DistanceSQ(prev) >= 0.25f;
            }
        }

        if (moved)
        {
            float prevDistSq = prev.DistanceSQ(dest);
            float newDistSq = actor.Position.DistanceSQ(dest);
            if (newDistSq < prevDistSq - 0.5f || MathF.Abs(actor.Position.Y - dest.Y) < distY - 0.5f)
                actor.StuckTicks = 0;
            else if (actor.StuckTicks < 250)
                actor.StuckTicks++;
            return;
        }

        // 4. Bounded intermediate recovery hop for broken sky-island ledges or player-built walls
        // (never teleports directly to the destination).
        if (allowTether && ++actor.StuckTicks >= 80)
        {
            actor.StuckTicks = 0;
            float totalDist = prev.Distance(dest);
            float hopDist = MathF.Min(176f, MathF.Max(48f, totalDist * 0.45f));
            Vector2 toward = prev + delta.SafeNormalize(Vector2.Zero) * hopDist;

            if (WatchStage.FindFloor(toward, out Vector2 hopFloor, 24, 44, 16, 20)
                && hopFloor.DistanceSQ(dest) < prev.DistanceSQ(dest))
            {
                actor.Position = hopFloor;
            }
            else
            {
                Vector2 alt = new(prev.X + dir * MathF.Min(96f, MathF.Max(32f, distX)), dest.Y);
                if (WatchStage.FindFloor(alt, out Vector2 altFloor, 24, 44, 18, 22))
                    actor.Position = altFloor;
            }
        }
    }

    private static bool IsSolidFullBlock(int tx, int ty)
    {
        if (!WorldGen.InWorld(tx, ty, 20))
            return true;
        Tile t = Main.tile[tx, ty];
        return t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }

    private static bool IsWalkableSurface(int tx, int ty)
    {
        if (!WorldGen.InWorld(tx, ty, 20))
            return false;
        Tile t = Main.tile[tx, ty];
        return t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]);
    }

    private static bool HasActorClearance(float worldX, float feetY, int width = 20, int height = 42)
    {
        Vector2 topLeft = new(worldX - width * 0.5f, feetY - height);
        return !Collision.SolidCollision(topLeft, width, height)
            && !Collision.LavaCollision(topLeft, width, height);
    }

    private static bool TryVerticalFloorStep(Vector2 prev, float offsetX, bool wantDrop, out Vector2 nextFeet)
    {
        nextFeet = prev;
        float testX = prev.X + offsetX;
        int tx = (int)(testX / 16f);
        int prevTx = (int)(prev.X / 16f);
        int ty = (int)((prev.Y + 2f) / 16f);
        if (!WorldGen.InWorld(tx, ty, 22))
            return false;

        if (wantDrop)
        {
            // Cannot drop through a solid full-block floor; only through platforms or open air.
            if (IsSolidFullBlock(tx, ty) || (offsetX != 0f && IsSolidFullBlock(prevTx, ty)))
                return false;

            for (int j = ty + 1; j <= ty + 14; j++)
            {
                if (!WorldGen.InWorld(tx, j, 22)) break;
                if (IsWalkableSurface(tx, j))
                {
                    float floorY = j * 16f;
                    float nextY = MathF.Min(floorY, prev.Y + 6f);
                    if (HasActorClearance(testX, nextY) && HasActorClearance(testX, floorY))
                    {
                        nextFeet = new Vector2(testX, nextY);
                        return true;
                    }
                    if (IsSolidFullBlock(tx, j))
                        break;
                }
                else if (IsSolidFullBlock(tx, j))
                {
                    break;
                }
            }
            return false;
        }

        // Climb up through stairwell platforms (never pass through a solid ceiling).
        int startJ = prev.Y > ty * 16f + 0.5f ? ty : ty - 1;
        for (int j = startJ; j >= ty - 6; j--)
        {
            if (!WorldGen.InWorld(tx, j, 22)) break;
            if (IsSolidFullBlock(tx, j))
                break;

            if (IsWalkableSurface(tx, j))
            {
                float floorY = j * 16f;
                float nextY = MathF.Max(floorY, prev.Y - 4.5f);
                if (HasActorClearance(testX, nextY) && HasActorClearance(testX, floorY))
                {
                    nextFeet = new Vector2(testX, nextY);
                    return true;
                }
            }
        }
        return false;
    }

    private static bool TryHorizontalFloorStep(Vector2 prev, float stepX, float targetY, out Vector2 nextFeet)
    {
        nextFeet = prev;
        float nextX = prev.X + stepX;
        int tx = (int)(nextX / 16f);
        int ty = (int)((prev.Y + 2f) / 16f);
        if (!WorldGen.InWorld(tx, ty, 22))
            return false;

        int maxDrop = targetY > prev.Y + 32f ? 8 : 5;
        int maxRise = 3;
        int maxDist = Math.Max(maxDrop, maxRise);

        for (int d = 0; d <= maxDist; d++)
        {
            int tries = d == 0 ? 1 : 2;
            for (int side = 0; side < tries; side++)
            {
                bool goingUp = side == 1;
                if (goingUp && d > maxRise) continue;
                if (!goingUp && d > maxDrop) continue;

                int j = ty + (goingUp ? -d : d);
                if (!WorldGen.InWorld(tx, j, 22)) continue;
                if (!IsWalkableSurface(tx, j)) continue;

                // Ensure dropping to a lower step does not phase through a solid full block.
                if (!goingUp && d > 0)
                {
                    bool blocked = false;
                    for (int k = ty; k < j; k++)
                    {
                        if (IsSolidFullBlock(tx, k)) { blocked = true; break; }
                    }
                    if (blocked) continue;
                }

                float floorY = j * 16f;
                if (MathF.Abs(floorY - prev.Y) > 128f) continue;
                if (!HasActorClearance(nextX, floorY)) continue;

                float nextY = floorY > prev.Y + 8f
                    ? MathF.Min(floorY, prev.Y + 6f)
                    : floorY;
                if (nextY != floorY && !HasActorClearance(nextX, nextY))
                    nextY = floorY;

                nextFeet = new Vector2(nextX, nextY);
                return true;
            }
        }
        return false;
    }

    private int ChooseRaiderType(int seed) => (Math.Abs(seed) % 8) switch
    {
        0 or 5 => ModContent.NPCType<ChaosSpaceMarine>(),
        1 => ModContent.NPCType<TzeentchPinkHorror>(),
        2 or 6 => ModContent.NPCType<KhorneBloodletter>(),
        3 => ModContent.NPCType<RubricMarine>(),
        4 => ModContent.NPCType<SlaaneshDaemonette>(),
        _ => ModContent.NPCType<NoiseMarine>()
    };

    private bool SpawnRaider(int slot, Vector2 floor)
    {
        int type = ChooseRaiderType(slot >= 0 ? slot : _waveCounter);
        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_watch"), (int)floor.X, (int)floor.Y, type);
        if ((uint)id >= Main.maxNPCs) return false;

        NPC n = Main.npc[id];
        WatchGlobalNpc tag = n.GetGlobalNPC<WatchGlobalNpc>();
        tag.WatchMark = _mark;
        tag.Slot = slot >= 0 ? (byte)(slot + 1) : (byte)0;

        n.Bottom = floor;
        n.direction = n.spriteDirection = floor.X < _scene.Anchor.X ? 1 : -1;
        n.velocity = new Vector2(n.direction * 2f, -2.5f);
        n.TargetClosest(false);
        n.netUpdate = true;
        return true;
    }

    private void SpawnBreachChampion()
    {
        Vector2 landing = WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, _waveCounter++);
        int type = _scene.Branch == WatchBranch.Rescue
            ? ModContent.NPCType<RubricMarine>()
            : ModContent.NPCType<ChaosSpaceMarine>();
        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_watch"), (int)landing.X, (int)landing.Y, type);
        if ((uint)id >= Main.maxNPCs) { _championSlain = true; return; }

        NPC champ = Main.npc[id];
        int party = CountNearbyCleanPlayers(_scene.Anchor);
        champ.life = champ.lifeMax = (int)(champ.lifeMax * (3.6f + 0.85f * Math.Clamp(party - 1, 0, 3)));
        champ.damage = (int)(champ.damage * 1.18f);
        champ.defense += 8;
        champ.scale = 1.24f;
        champ.knockBackResist = 0.15f;
        champ.Bottom = landing;

        WatchGlobalNpc tag = champ.GetGlobalNPC<WatchGlobalNpc>();
        tag.WatchMark = _mark;
        tag.IsChampion = true;
        champ.netUpdate = true;

        _scene.ChampionIndex = (short)id;
        BroadcastPulse(WatchPulseKind.BreachStrike, landing - Vector2.UnitY * 44f);
    }

    private NPC GetChampionNpc()
    {
        if ((uint)_scene.ChampionIndex < Main.maxNPCs
            && Main.npc[_scene.ChampionIndex] is { active: true } n
            && IsOurNpc(n) && n.GetGlobalNPC<WatchGlobalNpc>().IsChampion)
        {
            return n;
        }
        return null;
    }

    private void RecoverFallenSkyIslandEnemies()
    {
        if (_scene.Tick % 60 != 0) return;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsOurNpc(n) || n.type == ModContent.NPCType<WatchShockBomb>()) continue;
            if (n.Center.Y <= _scene.Anchor.Y + 460f && n.DistanceSQ(_scene.Anchor) <= 1320f * 1320f) continue;

            Vector2 landing = WatchStage.FindEnemyLanding(_scene.Anchor, _scene.LeftPost, _scene.RightPost, _waveCounter++);
            n.Bottom = landing;
            n.velocity = new Vector2(Math.Sign(_scene.Anchor.X - landing.X) * 2f, -3f);
            n.netUpdate = true;
        }
    }

    private int FirstOpenSlot()
    {
        uint occupied = _fallenMask;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsOurNpc(n)) continue;
            byte s = n.GetGlobalNPC<WatchGlobalNpc>().Slot;
            if (s > 0 && s <= 31)
                occupied |= 1u << (s - 1);
        }
        for (int i = 0; i < _scene.Quota && i < 31; i++)
            if ((occupied & (1u << i)) == 0)
                return i;
        return -1;
    }

    private int CountActiveRaiders()
    {
        int count = 0;
        int bombType = ModContent.NPCType<WatchShockBomb>();
        foreach (NPC n in Main.ActiveNPCs)
            if (IsOurNpc(n) && n.type != bombType)
                count++;
        return count;
    }

    private int CountEnemiesNear(Vector2 center, float radius)
    {
        int count = 0;
        float rSq = radius * radius;
        int bombType = ModContent.NPCType<WatchShockBomb>();
        foreach (NPC n in Main.ActiveNPCs)
            if (IsOurNpc(n) && n.type != bombType && n.Center.DistanceSQ(center) <= rSq)
                count++;
        return count;
    }

    private Player NearestArenaPlayer(Vector2 center, out int count)
    {
        Player best = null;
        float bestSq = float.MaxValue;
        count = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!PlayerInArena(p)) continue;
            count++;
            float dSq = p.DistanceSQ(center);
            if (dSq < bestSq) { bestSq = dSq; best = p; }
        }
        return best;
    }

    private Player FindPlayerNear(Vector2 pos, float radius)
    {
        float rSq = radius * radius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!PlayerInArena(p)) continue;
            if (MathF.Min(p.Bottom.DistanceSQ(pos), p.Center.DistanceSQ(pos)) <= rSq)
                return p;
        }
        return null;
    }

    private void GrantArenaResolve(Vector2 center, float radius, int ticks)
    {
        float rSq = radius * radius;
        int buffType = ModContent.BuffType<WatchResolve>();
        foreach (Player p in Main.ActivePlayers)
            if (PlayerInArena(p) && p.Center.DistanceSQ(center) <= rSq)
                p.AddBuff(buffType, ticks);
    }

    private void HealArenaPlayers(Vector2 center, float radius, int amount)
    {
        float rSq = radius * radius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!PlayerInArena(p) || p.Center.DistanceSQ(center) > rSq) continue;
            int heal = Math.Min(amount, p.statLifeMax2 - p.statLife);
            if (heal <= 0) continue;
            p.statLife += heal;
            p.HealEffect(heal, broadcast: true);
        }
    }
}
