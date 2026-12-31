using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public enum OutridersPhase : byte
{
    Idle = 0,
    Rally = 1,
    Combat = 2,
    Finale = 3,
    Won = 4,
    Lost = 5
}

public struct OutridersCell
{
    public bool Active;
    public Vector2 Pos;
    public int Life;
}

/// <summary>
/// Channel 11 Expedition system managing three optional, replayable faction warfare events:
///   0 (bit 23): Orc Scrap Horde — scrap trucks, rush packs, salvage vehicle loot craft.
///   1 (bit 24): Azure Convergence — tactical drone swarms, ranged linkage, jet combat suit.
///   2 (bit 25): Forge-Battery Protocol — machine legion minions and 3-stage artillery assembly.
/// Strictly server-authoritative; zero destructive tile edits; full cleanup on end/fail/unload.
/// </summary>
public sealed class OutridersSystem : Expedition
{
    public const int ChannelId = 11;
    public const int WinBitOrc = 23;
    public const int WinBitAzure = 24;
    public const int WinBitMachine = 25;

    internal const float ArenaRadius = 1650f;
    internal const int WithdrawLimit = 420; // 7s out-of-bounds / all-down fail-safe
    internal const int WaveTimeLimit = 4 * 60 * 60; // 4 min per wave
    internal const int AssemblyTimeLimit = 6 * 60 * 60; // 6 min for artillery assembly
    internal const int MaxCells = 8;

    public static OutridersSystem Instance => ModContent.GetInstance<OutridersSystem>();

    public override int Channel => ChannelId;
    public override bool IsBattle => Active;

    public bool Active => EventId >= 0 && Phase != OutridersPhase.Idle;
    public bool Ending => Phase is OutridersPhase.Won or OutridersPhase.Lost;

    public int EventId { get; private set; } = -1;
    public OutridersPhase Phase { get; private set; }
    public ushort Serial { get; private set; }
    public int Wave { get; private set; }
    public int Kills { get; private set; }
    public int Quota { get; private set; }
    public int Timer { get; private set; }
    public int AwayTicks { get; private set; }
    public int Cooldown { get; private set; }
    public Vector2 ArenaCenter { get; private set; }
    public Vector2 LeftFlank { get; private set; }
    public Vector2 RightFlank { get; private set; }

    // Event 2 (Artillery Assembly) state
    public int AssemblyPct { get; private set; }
    public int RigIntegrity { get; private set; }
    public int SalvoCooldown { get; private set; }
    public int RigFireTicks { get; private set; }
    public float RigAimAngle { get; private set; } = -0.55f;
    public bool WeldingActive { get; private set; }

    internal readonly OutridersCell[] Cells = new OutridersCell[MaxCells];

    private int _spawnTimer;
    private int _spawnedInWave;
    private int _waveQuota;
    private int _weldAccum;
    private int _weldBoostCooldown;
    private int _rigAutoFireTimer;
    private int _rigHurtCooldown;
    private int _lastStageReached;
    private int _finaleBarrageTicks;
    private int _syncThrottle;
    private bool _dirty;
    private bool _bossSpawned;

    internal Color EventAccent => EventId switch
    {
        0 => OutridersArt.ScrapHot,
        1 => OutridersArt.AzureHot,
        2 => OutridersArt.ForgeHot,
        _ => Color.Gold
    };

    private void ResetAll()
    {
        EventId = -1;
        Phase = OutridersPhase.Idle;
        Wave = Kills = Quota = Timer = AwayTicks = 0;
        AssemblyPct = RigIntegrity = SalvoCooldown = RigFireTicks = 0;
        RigAimAngle = -0.55f;
        WeldingActive = false;
        ArenaCenter = LeftFlank = RightFlank = Vector2.Zero;
        _spawnTimer = _spawnedInWave = _waveQuota = _weldAccum = _weldBoostCooldown = 0;
        _rigAutoFireTimer = _rigHurtCooldown = _lastStageReached = _finaleBarrageTicks = _syncThrottle = 0;
        _dirty = false;
        _bossSpawned = false;
        Array.Clear(Cells);
        if (!Main.dedServ) OutridersArt.ClearDeaths();
    }

    public override void ClearWorld()
    {
        ResetAll();
        Serial = 0;
        Cooldown = 0;
    }

    public override void OnWorldUnload()
    {
        ResetAll();
        Serial = 0;
        Cooldown = 0;
    }

    public override string Status(Player p, int value)
    {
        if (Active)
        {
            return EventId switch
            {
                0 => Words.Text("Ascension.Outriders.StatusOrcActive", Wave, Kills, Quota),
                1 => Words.Text("Ascension.Outriders.StatusAzureActive", Wave, Kills, Quota),
                2 => Phase == OutridersPhase.Finale
                    ? Words.Text("Ascension.Outriders.StatusMachineFinale", RigIntegrity)
                    : Words.Text("Ascension.Outriders.StatusMachineActive", AssemblyPct, RigIntegrity),
                _ => Words.Text("Ascension.Outriders.StatusReady")
            };
        }

        return value switch
        {
            0 => Words.Text(Conquest.Won(WinBitOrc) ? "Ascension.Outriders.StatusOrcCleared" : "Ascension.Outriders.StatusOrcReady"),
            1 => Words.Text(Conquest.Won(WinBitAzure) ? "Ascension.Outriders.StatusAzureCleared" : "Ascension.Outriders.StatusAzureReady"),
            2 => Words.Text(Conquest.Won(WinBitMachine) ? "Ascension.Outriders.StatusMachineCleared" : "Ascension.Outriders.StatusMachineReady"),
            _ => Words.Text("Ascension.Outriders.StatusReady")
        };
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active) return;

        if (action == 0)
        {
            if (value < 0 || value > 2) return;
            TryStart(p, value);
            return;
        }

        if (action == 1)
        {
            HandleFieldAction(p, aim);
            return;
        }

        if (action == 2)
        {
            if (Active && !Ending && p.DistanceSQ(ArenaCenter) <= (ArenaRadius + 200f) * (ArenaRadius + 200f))
            {
                Words.Announce("Ascension.Outriders.Aborted", Color.Orange);
                Finish(won: false, aborted: true);
            }
            return;
        }
    }

    private void TryStart(Player p, int eventId)
    {
        if (Active || Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Outriders.Busy", Color.Orange);
            return;
        }
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Outriders.NotEligible", Color.Orange);
            return;
        }
        if (Cooldown > 0)
        {
            Words.Tell(p, "Ascension.Outriders.Cooling", Color.Orange, (Cooldown + 59) / 60);
            return;
        }

        if (!p.ZoneOverworldHeight || !WorldGen.InWorld((int)(p.Center.X / 16f), (int)(p.Center.Y / 16f), 64))
        {
            Words.Tell(p, "Ascension.Outriders.NeedSurface", Color.Orange);
            return;
        }

        if (!Crusade.Ground(p.Bottom, out Vector2 center, 44, 68, 8, 22))
        {
            Words.Tell(p, "Ascension.Outriders.NeedOpenGround", Color.Orange);
            return;
        }

        bool hasLeft = FindFlank(center, -1, out Vector2 left);
        bool hasRight = FindFlank(center, 1, out Vector2 right);
        if (!hasLeft && !hasRight)
        {
            Words.Tell(p, "Ascension.Outriders.NeedOpenGround", Color.Orange);
            return;
        }
        if (!hasLeft) left = center + new Vector2(-340f, 0f);
        if (!hasRight) right = center + new Vector2(340f, 0f);

        // Initialize battle state cleanly
        ResetAll();
        EventId = eventId;
        Phase = OutridersPhase.Rally;
        if (++Serial == 0) Serial = 1;
        ArenaCenter = center;
        LeftFlank = left;
        RightFlank = right;
        Wave = 1;
        Timer = 150; // 2.5s rally countdown
        AssemblyPct = 0;
        RigIntegrity = 100;
        _lastStageReached = 0;

        string startKey = eventId switch
        {
            0 => "Ascension.Outriders.StartOrc",
            1 => "Ascension.Outriders.StartAzure",
            _ => "Ascension.Outriders.StartMachine"
        };
        Words.Announce(startKey, EventAccent);
        SyncState(immediate: true);
    }

    private void HandleFieldAction(Player p, Vector2 aim)
    {
        if (!Active || Ending)
        {
            Words.Tell(p, "Ascension.Outriders.NoActiveEvent", Color.LightGray);
            return;
        }
        if (!Conquest.Clean(p) || p.DistanceSQ(ArenaCenter) > ArenaRadius * ArenaRadius)
        {
            Words.Tell(p, "Ascension.Outriders.TooFar", Color.Orange);
            return;
        }

        if (EventId == 2)
        {
            // Fire-for-Effect Artillery Salvo if stage 1+ is built and ready
            if (AssemblyPct >= 34 && SalvoCooldown <= 0 && float.IsFinite(aim.X) && float.IsFinite(aim.Y))
            {
                Vector2 delta = aim - ArenaCenter;
                if (delta.LengthSquared() > 1150f * 1150f)
                    aim = ArenaCenter + delta.SafeNormalize(Vector2.UnitX) * 1150f;
                FireRigSalvo(p, aim, shells: AssemblyPct >= 67 ? 3 : 2);
                SalvoCooldown = 270;
                Words.Tell(p, "Ascension.Outriders.SalvoFired", OutridersArt.ForgeCore);
                SyncState(immediate: true);
                return;
            }

            // Otherwise emergency manual weld boost if standing near the Rig
            if (p.DistanceSQ(ArenaCenter) <= 175f * 175f && _weldBoostCooldown <= 0 && AssemblyPct < 100)
            {
                _weldBoostCooldown = 240;
                AdvanceAssembly(6, repair: 8);
                Words.Tell(p, "Ascension.Outriders.ManualWeld", new Color(116, 244, 152), AssemblyPct);
                SyncState(immediate: true);
                return;
            }

            if (AssemblyPct < 34)
                Words.Tell(p, "Ascension.Outriders.NeedStageOne", Color.Orange, AssemblyPct);
            else
                Words.Tell(p, "Ascension.Outriders.SalvoCooling", Color.Orange, (SalvoCooldown + 59) / 60);
            return;
        }

        Words.Tell(p, "Ascension.Outriders.StatusReport", EventAccent, Status(p, EventId));
    }

    private static bool FindFlank(Vector2 center, int side, out Vector2 floor)
    {
        ReadOnlySpan<int> distances = [360, 420, 300, 480, 260, 540];
        for (int i = 0; i < distances.Length; i++)
        {
            Vector2 probe = center + new Vector2(side * distances[i], 0f);
            if (Crusade.Ground(probe, out floor, 48, 72, 14, 24))
                return true;
        }
        floor = center + new Vector2(side * 340f, 0f);
        return false;
    }

    public override void PostUpdateWorld()
    {
        if (RigFireTicks > 0) RigFireTicks--;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (Cooldown > 0) Cooldown--;
        if (SalvoCooldown > 0) SalvoCooldown--;
        if (_weldBoostCooldown > 0) _weldBoostCooldown--;
        if (_rigHurtCooldown > 0) _rigHurtCooldown--;

        if (!Active) return;

        if (Ending)
        {
            if (--Timer <= 0)
            {
                ResetAll();
                SyncState(immediate: true);
            }
            return;
        }

        // Check living participants within safe arena perimeter
        int participants = CountParticipants(out Player nearest);
        if (participants == 0)
        {
            AwayTicks++;
            _dirty = true;
            if (AwayTicks >= WithdrawLimit)
            {
                Words.Announce("Ascension.Outriders.Withdrawn", Color.OrangeRed);
                Finish(won: false, aborted: false);
                return;
            }
        }
        else if (AwayTicks > 0)
        {
            AwayTicks = Math.Max(0, AwayTicks - 3);
            _dirty = true;
        }

        // Keep event enemies inside the arena perimeter (anti-stuck flank leash)
        if (Main.GameUpdateCount % 60 == 0)
            EnforceArenaBounds();

        if (Phase == OutridersPhase.Rally)
        {
            if (--Timer <= 0)
            {
                BeginCombatWave(1);
                SyncState(immediate: true);
            }
            else if (Timer % 30 == 0)
            {
                _dirty = true;
            }
            FlushSync();
            return;
        }

        if (--Timer <= 0)
        {
            Words.Announce("Ascension.Outriders.TimeExpired", Color.OrangeRed);
            Finish(won: false, aborted: false);
            return;
        }

        if (EventId == 0)
            UpdateOrcEvent(participants);
        else if (EventId == 1)
            UpdateAzureEvent(participants);
        else
            UpdateMachineEvent(participants, nearest);

        FlushSync();
    }

    private void BeginCombatWave(int wave)
    {
        Phase = OutridersPhase.Combat;
        Wave = wave;
        Kills = 0;
        _spawnedInWave = 0;
        _spawnTimer = 24;
        _bossSpawned = false;

        int party = Math.Clamp(CountParticipants(out _), 1, 4);
        if (EventId == 0)
        {
            _waveQuota = Quota = (wave switch { 1 => 9, 2 => 12, _ => 14 }) + (party - 1) * 2;
            Timer = WaveTimeLimit;
            Words.Announce("Ascension.Outriders.WaveOrc", EventAccent, wave, Quota);
        }
        else if (EventId == 1)
        {
            _waveQuota = Quota = (wave switch { 1 => 9, 2 => 12, _ => 14 }) + (party - 1) * 2;
            Timer = WaveTimeLimit;
            Words.Announce("Ascension.Outriders.WaveAzure", EventAccent, wave, Quota);
        }
        else
        {
            _waveQuota = Quota = 100;
            Timer = AssemblyTimeLimit;
            Words.Announce("Ascension.Outriders.BeginAssembly", EventAccent);
        }
        _dirty = true;
    }

    private void UpdateOrcEvent(int participants)
    {
        if (Kills >= Quota)
        {
            if (Wave < 3)
            {
                ClearEventUnits(keepParticles: false);
                BeginCombatWave(Wave + 1);
                SyncState(immediate: true);
            }
            else
            {
                Finish(won: true, aborted: false);
            }
            return;
        }

        int alive = CountEventNpcs();
        int cap = 8 + Math.Min(4, participants);
        if (_spawnTimer > 0) _spawnTimer--;
        if (_spawnTimer <= 0 && alive < cap && _spawnedInWave < _waveQuota)
        {
            // Spawn coordinated convoy pack: Heavy Truck + flanking Runners & Skirmisher
            int side = (_spawnedInWave + Wave) % 2 == 0 ? -1 : 1;
            Vector2 flank = side < 0 ? LeftFlank : RightFlank;
            int face = -side;

            bool spawnTruck = (_spawnedInWave == 0) || (Wave >= 2 && _spawnedInWave == _waveQuota / 2) || (Wave == 3 && !_bossSpawned && _spawnedInWave >= _waveQuota - 4);
            if (spawnTruck)
            {
                bool heavyWarRig = Wave == 3 && !_bossSpawned && _spawnedInWave >= _waveQuota / 2;
                if (heavyWarRig) _bossSpawned = true;
                SpawnEventNpc(ModContent.NPCType<OutridersScrapTruck>(), flank, face, extra: false, formationSlot: _spawnedInWave, heavyVariant: heavyWarRig);
                _spawnedInWave++;
                // Accompany truck with 2 fast escort runners
                for (int r = 0; r < 2 && _spawnedInWave < _waveQuota; r++)
                {
                    Vector2 off = flank + new Vector2(face * (44f + r * 36f), -6f);
                    SpawnEventNpc(ModContent.NPCType<OutridersScrapRunner>(), off, face, extra: false, formationSlot: _spawnedInWave);
                    _spawnedInWave++;
                }
                _spawnTimer = 155;
            }
            else
            {
                int type = (_spawnedInWave % 3 == 2)
                    ? ModContent.NPCType<OutridersScrapSkirmisher>()
                    : ModContent.NPCType<OutridersScrapRunner>();
                SpawnEventNpc(type, flank + new Vector2(Main.rand.NextFloat(-36f, 36f), -4f), face, extra: false, formationSlot: _spawnedInWave);
                _spawnedInWave++;
                _spawnTimer = 58;
            }
            _dirty = true;
        }
    }

    private void UpdateAzureEvent(int participants)
    {
        if (Kills >= Quota)
        {
            if (Wave < 3)
            {
                ClearEventUnits(keepParticles: false);
                BeginCombatWave(Wave + 1);
                SyncState(immediate: true);
            }
            else
            {
                Finish(won: true, aborted: false);
            }
            return;
        }

        int alive = CountEventNpcs();
        int cap = 8 + Math.Min(4, participants);
        if (_spawnTimer > 0) _spawnTimer--;
        if (_spawnTimer <= 0 && alive < cap && _spawnedInWave < _waveQuota)
        {
            int side = (_spawnedInWave + Wave) % 2 == 0 ? -1 : 1;
            Vector2 flank = side < 0 ? LeftFlank : RightFlank;
            int face = -side;

            bool spawnSuit = (Wave >= 2 && _spawnedInWave == 0) || (Wave == 3 && !_bossSpawned && _spawnedInWave >= _waveQuota / 2);
            if (spawnSuit)
            {
                bool commander = Wave == 3 && !_bossSpawned;
                if (commander) _bossSpawned = true;
                Vector2 airSpawn = flank + new Vector2(0f, -150f);
                int suitIdx = SpawnEventNpc(ModContent.NPCType<OutridersAzureSuit>(), airSpawn, face, extra: false, formationSlot: _spawnedInWave, heavyVariant: commander);
                _spawnedInWave++;
                // Immediately deploy 2 linked tactical escort drones orbiting this Suit
                for (int d = 0; d < 2 && _spawnedInWave < _waveQuota; d++)
                {
                    Vector2 dPos = airSpawn + new Vector2((d == 0 ? -64f : 64f), -34f);
                    int dIdx = SpawnEventNpc(ModContent.NPCType<OutridersAzureDrone>(), dPos, face, extra: false, formationSlot: d + 1);
                    if (dIdx >= 0 && suitIdx >= 0)
                    {
                        Main.npc[dIdx].ai[3] = suitIdx + 1;
                        Main.npc[dIdx].netUpdate = true;
                    }
                    _spawnedInWave++;
                }
                _spawnTimer = 150;
            }
            else
            {
                bool drone = (_spawnedInWave % 3 != 1);
                int type = drone ? ModContent.NPCType<OutridersAzureDrone>() : ModContent.NPCType<OutridersAzureMarksman>();
                Vector2 pos = drone ? flank + new Vector2(Main.rand.NextFloat(-50f, 50f), -120f) : flank;
                SpawnEventNpc(type, pos, face, extra: false, formationSlot: _spawnedInWave);
                _spawnedInWave++;
                _spawnTimer = 54;
            }
            _dirty = true;
        }
    }

    private void UpdateMachineEvent(int participants, Player nearest)
    {
        // Update floating Ordnance Cells (auto-collect on player contact within 78px)
        for (int i = 0; i < MaxCells; i++)
        {
            if (!Cells[i].Active) continue;
            Cells[i].Life--;
            if (Cells[i].Life <= 0)
            {
                Cells[i].Active = false;
                _dirty = true;
                continue;
            }
            foreach (Player p in Main.ActivePlayers)
            {
                if (!Conquest.Clean(p) || p.DistanceSQ(Cells[i].Pos) > 78f * 78f) continue;
                Cells[i].Active = false;
                AdvanceAssembly(10, repair: 10);
                Words.Tell(p, "Ascension.Outriders.CellLoaded", OutridersArt.ForgeCore, AssemblyPct);
                _dirty = true;
                break;
            }
        }

        // Check active welding by any clean player standing within the Assembly Zone (138px)
        bool anyWelding = false;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p) || p.DistanceSQ(ArenaCenter) > 138f * 138f) continue;
            anyWelding = true;
            break;
        }
        if (WeldingActive != anyWelding)
        {
            WeldingActive = anyWelding;
            _dirty = true;
        }

        if (Phase == OutridersPhase.Combat)
        {
            if (anyWelding && AssemblyPct < 100)
            {
                _weldAccum++;
                if (_weldAccum >= 18) // ~3.3% per second
                {
                    _weldAccum = 0;
                    AdvanceAssembly(1, repair: 1);
                }
            }

            // Stage 1+ automated defensive fire every 4.2s against nearest Machine Legion enemy
            if (AssemblyPct >= 34 && ++_rigAutoFireTimer >= 250)
            {
                _rigAutoFireTimer = 0;
                NPC target = FindNearestEventEnemy(ArenaCenter, 960f);
                if (target != null && nearest != null)
                {
                    FireRigSalvo(nearest, target.Center, shells: AssemblyPct >= 67 ? 2 : 1);
                    _dirty = true;
                }
            }

            // Spawn Machine Legion waves disrupting the Assembly Rig
            int alive = CountEventNpcs();
            int cap = 7 + Math.Min(4, participants);
            if (_spawnTimer > 0) _spawnTimer--;
            if (_spawnTimer <= 0 && alive < cap)
            {
                int side = (_spawnedInWave & 1) == 0 ? -1 : 1;
                Vector2 flank = side < 0 ? LeftFlank : RightFlank;
                int face = -side;

                if (AssemblyPct >= 40 && _spawnedInWave % 6 == 4)
                {
                    SpawnEventNpc(ModContent.NPCType<OutridersSiegeAutomaton>(), flank, face, extra: false, formationSlot: _spawnedInWave);
                    _spawnTimer = 150;
                }
                else if (_spawnedInWave % 3 == 1)
                {
                    SpawnEventNpc(ModContent.NPCType<OutridersCoilWalker>(), flank, face, extra: false, formationSlot: _spawnedInWave);
                    _spawnTimer = 76;
                }
                else
                {
                    // Synchronized 2-unit Servo-Skitter rush pair
                    for (int k = 0; k < 2 && alive + k < cap; k++)
                        SpawnEventNpc(ModContent.NPCType<OutridersServoSkitter>(), flank + new Vector2(face * k * 28f, -2f), face, extra: false, formationSlot: k);
                    _spawnTimer = 88;
                }
                _spawnedInWave++;
            }

            if (AssemblyPct >= 100)
            {
                // Enter Finale: Artillery fully armed! Defeat the Machine Legion Heavy Commander!
                Phase = OutridersPhase.Finale;
                Wave = 3;
                _bossSpawned = true;
                _finaleBarrageTicks = 120;
                Words.Announce("Ascension.Outriders.ArtilleryComplete", OutridersArt.ForgeCore);
                SpawnEventNpc(ModContent.NPCType<OutridersSiegeAutomaton>(), RightFlank, -1, extra: false, formationSlot: 99, heavyVariant: true);
                SpawnEventNpc(ModContent.NPCType<OutridersCoilWalker>(), LeftFlank, 1, extra: true, formationSlot: 1);
                SpawnEventNpc(ModContent.NPCType<OutridersServoSkitter>(), LeftFlank + new Vector2(36f, 0f), 1, extra: true, formationSlot: 2);
                if (nearest != null)
                    FireRigSalvo(nearest, RightFlank, shells: 3);
                SyncState(immediate: true);
            }
        }
        else if (Phase == OutridersPhase.Finale)
        {
            // Periodic supporting artillery fire against remaining Machine Legion Commander
            if (--_finaleBarrageTicks <= 0)
            {
                _finaleBarrageTicks = 195;
                NPC cmd = FindNearestEventEnemy(ArenaCenter, 1200f);
                if (cmd != null && nearest != null)
                {
                    FireRigSalvo(nearest, cmd.Center, shells: 2);
                    _dirty = true;
                }
            }

            if (!HasHeavyCommanderAlive())
            {
                Finish(won: true, aborted: false);
                return;
            }
        }

        if (RigIntegrity <= 0)
        {
            Words.Announce("Ascension.Outriders.RigDestroyed", Color.OrangeRed);
            Finish(won: false, aborted: false);
        }
    }

    private void AdvanceAssembly(int pctGain, int repair)
    {
        if (EventId != 2 || Ending) return;
        AssemblyPct = Math.Min(100, AssemblyPct + pctGain);
        RigIntegrity = Math.Min(100, RigIntegrity + repair);
        _dirty = true;

        int stage = AssemblyPct >= 67 ? 2 : AssemblyPct >= 34 ? 1 : 0;
        if (stage > _lastStageReached)
        {
            _lastStageReached = stage;
            Wave = stage + 1;
            Words.Announce(stage == 1 ? "Ascension.Outriders.StageOneDone" : "Ascension.Outriders.StageTwoDone", OutridersArt.ForgeCore);
            // Defensive test-fire shockwave pushes crowding enemies away from the Rig
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!IsOurs(n) || n.DistanceSQ(ArenaCenter) > 280f * 280f) continue;
                int push = n.Center.X >= ArenaCenter.X ? 1 : -1;
                n.velocity = new Vector2(push * 7.5f, -4.5f);
                n.netUpdate = true;
            }
            RigFireTicks = 18;
            SyncState(immediate: true);
        }
    }

    internal void DamageRig(int amount, Vector2 sourcePos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || EventId != 2 || Ending || _rigHurtCooldown > 0)
            return;
        _rigHurtCooldown = 48;
        RigIntegrity = Math.Max(0, RigIntegrity - amount);
        _dirty = true;
    }

    private void FireRigSalvo(Player owner, Vector2 targetPos, int shells)
    {
        Vector2 origin = ArenaCenter + new Vector2(0f, -44f);
        Vector2 delta = targetPos - origin;
        RigAimAngle = Math.Clamp(MathF.Atan2(Math.Min(-90f, delta.Y - 140f), delta.X), -MathHelper.Pi + 0.35f, -0.35f);
        RigFireTicks = 18;

        for (int i = 0; i < shells; i++)
        {
            Vector2 aimSpot = targetPos + new Vector2((i - (shells - 1) * 0.5f) * 62f, 0f);
            Vector2 vel = SolveBallisticArc(origin, aimSpot, gravity: 0.24f, flightTicks: 46 + i * 7);
            Projectile.NewProjectile(
                new EntitySource_WorldEvent("wh40k_outriders_rig"),
                origin,
                vel,
                ModContent.ProjectileType<OutridersArtilleryShellProj>(),
                125,
                6.5f,
                owner.whoAmI,
                ai0: 1f);
        }
    }

    internal static Vector2 SolveBallisticArc(Vector2 from, Vector2 to, float gravity, float flightTicks)
    {
        float t = MathF.Max(20f, flightTicks);
        float vx = Math.Clamp((to.X - from.X) / t, -16f, 16f);
        float vy = Math.Clamp((to.Y - from.Y - 0.5f * gravity * t * t) / t, -18f, -4f);
        return new Vector2(vx, vy);
    }

    internal void NotifyKill(NPC npc, OutridersNpcTag tag)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || Ending || tag.Serial != Serial)
            return;

        if (EventId is 0 or 1)
        {
            if (!tag.Extra)
            {
                Kills = Math.Min(Quota, Kills + 1);
                _dirty = true;
            }
        }
        else if (EventId == 2 && Phase == OutridersPhase.Combat)
        {
            // Spawn collectible Ordnance Cell at defeated Machine Legion unit
            int slot = -1;
            for (int i = 0; i < MaxCells; i++)
            {
                if (!Cells[i].Active) { slot = i; break; }
            }
            if (slot >= 0)
            {
                Cells[slot] = new OutridersCell { Active = true, Pos = npc.Bottom, Life = 22 * 60 };
                _dirty = true;
            }
            else
            {
                AdvanceAssembly(6, repair: 4);
            }
        }
    }

    internal bool CanSpawnSupportUnit() => Active && !Ending && CountEventNpcs() < 13;

    internal int SpawnSupportUnit(int npcType, Vector2 pos, int facing, int formationSlot = 0)
    {
        if (!CanSpawnSupportUnit()) return -1;
        return SpawnEventNpc(npcType, pos, facing, extra: true, formationSlot: formationSlot);
    }

    private int SpawnEventNpc(int npcType, Vector2 bottomPos, int facing, bool extra, int formationSlot, bool heavyVariant = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return -1;
        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_outriders"), (int)bottomPos.X, (int)bottomPos.Y, npcType);
        if ((uint)id >= Main.maxNPCs) return -1;
        NPC n = Main.npc[id];
        n.Bottom = bottomPos;
        n.direction = n.spriteDirection = facing >= 0 ? 1 : -1;
        n.TargetClosest(false);
        var tag = n.GetGlobalNPC<OutridersNpcTag>();
        tag.Serial = Serial;
        tag.Extra = extra;
        tag.FormationSlot = formationSlot;
        tag.HeavyVariant = heavyVariant;
        if (heavyVariant)
        {
            n.lifeMax = (int)(n.lifeMax * 1.65f);
            n.life = n.lifeMax;
            n.damage = (int)(n.damage * 1.2f);
            n.defense += 6;
            n.ai[3] = 1f;
        }
        n.netUpdate = true;
        return id;
    }

    private void Finish(bool won, bool aborted)
    {
        won &= !Conquest.Assisted;
        int finishedEvent = EventId;
        Vector2 where = ArenaCenter;

        ClearEventUnits(keepParticles: won);
        ClearEventProjectiles();
        Array.Clear(Cells);

        if (won)
        {
            Phase = OutridersPhase.Won;
            Timer = 180;
            Cooldown = 600; // 10s replay cooldown

            int winBit = finishedEvent switch
            {
                0 => WinBitOrc,
                1 => WinBitAzure,
                _ => WinBitMachine
            };
            Conquest.Win(winBit, where);
            GrantVictoryRewards(finishedEvent, where);

            string winKey = finishedEvent switch
            {
                0 => "Ascension.Outriders.WinOrc",
                1 => "Ascension.Outriders.WinAzure",
                _ => "Ascension.Outriders.WinMachine"
            };
            Words.Announce(winKey, Color.Gold);
        }
        else
        {
            Phase = OutridersPhase.Lost;
            Timer = aborted ? 60 : 140;
            Cooldown = 360;
        }

        SyncState(immediate: true);
    }

    private static void GrantVictoryRewards(int eventId, Vector2 where)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int alloyType = eventId switch
        {
            0 => ModContent.ItemType<OutridersScrapAlloy>(),
            1 => ModContent.ItemType<OutridersAzureOptic>(),
            _ => ModContent.ItemType<OutridersCogPlate>()
        };
        int coreType = eventId switch
        {
            0 => ModContent.ItemType<OutridersRigCore>(),
            1 => ModContent.ItemType<OutridersJetHarnessCore>(),
            _ => ModContent.ItemType<OutridersArtilleryCore>()
        };

        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p) || p.DistanceSQ(where) > ArenaRadius * ArenaRadius) continue;
            Conquest.Give(p, alloyType, 8);
            Conquest.Give(p, coreType, 1);
            Words.Tell(p, "Ascension.Outriders.RewardGranted", Color.LightGoldenrodYellow);
        }
    }

    internal bool IsOurs(NPC n) => Active && n != null && n.active && n.GetGlobalNPC<OutridersNpcTag>().Serial == Serial;

    private int CountEventNpcs()
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (IsOurs(n)) count++;
        return count;
    }

    private bool HasHeavyCommanderAlive()
    {
        foreach (NPC n in Main.ActiveNPCs)
            if (IsOurs(n) && n.GetGlobalNPC<OutridersNpcTag>().HeavyVariant)
                return true;
        return false;
    }

    private NPC FindNearestEventEnemy(Vector2 from, float maxRange)
    {
        NPC best = null;
        float bestSq = maxRange * maxRange;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsOurs(n) || n.life <= 0) continue;
            float d = n.DistanceSQ(from);
            if (d < bestSq) { bestSq = d; best = n; }
        }
        return best;
    }

    private int CountParticipants(out Player nearest)
    {
        int count = 0;
        nearest = null;
        float best = ArenaRadius * ArenaRadius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p)) continue;
            float d = p.DistanceSQ(ArenaCenter);
            if (d > ArenaRadius * ArenaRadius) continue;
            count++;
            if (d < best) { best = d; nearest = p; }
        }
        return count;
    }

    private void EnforceArenaBounds()
    {
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!IsOurs(n)) continue;
            if (n.DistanceSQ(ArenaCenter) <= 1520f * 1520f && MathF.Abs(n.Center.Y - ArenaCenter.Y) < 520f)
                continue;
            Vector2 rejoin = n.Center.X < ArenaCenter.X ? LeftFlank : RightFlank;
            if (n.noGravity) rejoin.Y -= 120f;
            n.Bottom = rejoin;
            n.velocity = new Vector2(MathF.Sign(ArenaCenter.X - rejoin.X) * 2.5f, n.noGravity ? 0f : -2.5f);
            n.netUpdate = true;
        }
    }

    private void ClearEventUnits(bool keepParticles)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.GetGlobalNPC<OutridersNpcTag>().Serial != Serial || Serial == 0) continue;
            n.life = 0;
            n.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
        }
    }

    private void ClearEventProjectiles()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int enemyShot = ModContent.ProjectileType<OutridersEnemyShotProj>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type != enemyShot) continue;
            proj.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: proj.identity, number2: proj.owner);
        }
    }

    // =========================================================================
    // Networking: Initial Sync (NetSend/NetReceive) + Throttled Live Sync
    // =========================================================================

    private void FlushSync()
    {
        if (!_dirty) return;
        if (++_syncThrottle < 10) return;
        SyncState(immediate: false);
    }

    private void SyncState(bool immediate)
    {
        _dirty = false;
        _syncThrottle = 0;
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(ChannelId);
        WritePayload(packet);
        packet.Send();
    }

    private void WritePayload(BinaryWriter w)
    {
        w.Write((sbyte)EventId);
        w.Write((byte)Phase);
        w.Write(Serial);
        w.Write((byte)Wave);
        w.Write((short)Kills);
        w.Write((short)Quota);
        w.Write(Timer);
        w.Write((short)AwayTicks);
        w.Write((short)Cooldown);
        w.Write(ArenaCenter.X);
        w.Write(ArenaCenter.Y);
        w.Write(LeftFlank.X);
        w.Write(LeftFlank.Y);
        w.Write(RightFlank.X);
        w.Write(RightFlank.Y);
        w.Write((byte)AssemblyPct);
        w.Write((byte)RigIntegrity);
        w.Write((short)SalvoCooldown);
        w.Write((byte)RigFireTicks);
        w.Write(RigAimAngle);
        w.Write(WeldingActive);
        byte cellMask = 0;
        for (int i = 0; i < MaxCells; i++)
            if (Cells[i].Active) cellMask |= (byte)(1 << i);
        w.Write(cellMask);
        for (int i = 0; i < MaxCells; i++)
        {
            if (!Cells[i].Active) continue;
            w.Write(Cells[i].Pos.X);
            w.Write(Cells[i].Pos.Y);
            w.Write((short)Cells[i].Life);
        }
    }

    private void ReadPayload(BinaryReader r)
    {
        OutridersPhase prevPhase = Phase;
        EventId = r.ReadSByte();
        Phase = (OutridersPhase)r.ReadByte();
        Serial = r.ReadUInt16();
        Wave = r.ReadByte();
        Kills = r.ReadInt16();
        Quota = r.ReadInt16();
        Timer = r.ReadInt32();
        AwayTicks = r.ReadInt16();
        Cooldown = r.ReadInt16();
        ArenaCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
        LeftFlank = new Vector2(r.ReadSingle(), r.ReadSingle());
        RightFlank = new Vector2(r.ReadSingle(), r.ReadSingle());
        AssemblyPct = r.ReadByte();
        RigIntegrity = r.ReadByte();
        SalvoCooldown = r.ReadInt16();
        RigFireTicks = r.ReadByte();
        RigAimAngle = r.ReadSingle();
        WeldingActive = r.ReadBoolean();
        byte cellMask = r.ReadByte();
        for (int i = 0; i < MaxCells; i++)
        {
            if ((cellMask & (1 << i)) != 0)
            {
                Cells[i] = new OutridersCell
                {
                    Active = true,
                    Pos = new Vector2(r.ReadSingle(), r.ReadSingle()),
                    Life = r.ReadInt16()
                };
            }
            else
            {
                Cells[i].Active = false;
            }
        }

        if (!Main.dedServ && !Main.gameMenu && Phase != prevPhase)
            PlayPhaseCue(Phase);
    }

    private void PlayPhaseCue(OutridersPhase phase)
    {
        if (ArenaCenter == Vector2.Zero || Main.LocalPlayer.DistanceSQ(ArenaCenter) > 2200f * 2200f) return;
        string cue = phase switch
        {
            OutridersPhase.Rally => "Alarm",
            OutridersPhase.Combat => "Wave",
            OutridersPhase.Finale => "Overload",
            OutridersPhase.Won => "Victory",
            OutridersPhase.Lost => "Defeat",
            _ => null
        };
        if (cue != null) BattleEffects.Play(cue, ArenaCenter, 0.72f);
        if (phase is OutridersPhase.Finale or OutridersPhase.Won)
            BattleEffects.Kick(ArenaCenter, 5.5f, 1500f);
    }

    public override void Read(BinaryReader r) => ReadPayload(r);
    public override void NetSend(BinaryWriter writer) => WritePayload(writer);
    public override void NetReceive(BinaryReader reader) => ReadPayload(reader);
}
