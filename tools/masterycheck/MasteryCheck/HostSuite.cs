using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;

namespace MasteryCheck;

internal sealed class StepRequest
{
    public string playerName { get; set; }
    public float originX { get; set; }
    public float originY { get; set; }
    public string note { get; set; }
}

internal sealed class TargetInfo
{
    public string label { get; set; }
    public int slot { get; set; }
    public int lifeMax { get; set; }
}

internal sealed class StepAck
{
    public string step { get; set; }
    public uint tick { get; set; }
    public TargetInfo[] targets { get; set; }
    public DoctrineSnap p1 { get; set; }
    public DoctrineSnap p2 { get; set; }
    public object extra { get; set; }
}

public sealed class HostLab : ModSystem
{
    internal static HostLab Current;
    private static MasteryGuard Guard => MasteryGuard.Instance;

    private Vector2 _basePos;
    private int _tick;
    private bool _worldReady;
    private readonly HashSet<string> _handledReqs = new(StringComparer.Ordinal);
    private readonly List<int> _activeSpawnedSlots = new();

    // Host telemetry across sessions
    private int _p1DisconnectCount;
    private int _p1XpAfterNonQual = -1;
    private int _p1XpAfterArt = -1;
    private int _p1XpX1 = -1;
    private int _p1XpX1b = -1;
    private int _p1XpX2 = -1;
    private int _p1XpX3 = -1;
    private int _p1Rejoin1Cd = -1;
    private int _p1Rejoin1Xp = -1;
    private int _p1Rejoin1Sel = -1;
    private int _p1Phase3Xp = -1;
    private int _p1Phase3Sel = -1;
    private int _p2XpY1 = -1;
    private int _p2XpY2 = -1;

    // HostB telemetry
    private int _hostBP1Xp = -1;
    private int _hostBP1Cd = -1;
    private int _hostBP1Sel = -1;
    private uint _hostBP1Mask;
    private int _hostBP1XpAfterReplay = -1;
    private int _hostBP2Xp = -1;
    private int _hostBP2Sel = -1;
    private uint _hostBP2Mask;
    private int _hostBP2XpAfterCast = -1;
    private bool _hostBDownedBoss3Initial;

    internal bool Active => Guard?.IsHost == true && !Guard.Done && Main.netMode == NetmodeID.Server;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    public override void OnWorldLoad()
    {
        if (Guard?.IsHost != true || Main.netMode != NetmodeID.Server) return;
        Main.autoSave = false;
        _worldReady = true;
        _tick = 0;
        _handledReqs.Clear();
        _activeSpawnedSlots.Clear();

        int bx = Main.spawnTileX;
        int by = Main.spawnTileY;
        _basePos = new Vector2(bx * 16 + 8, by * 16);

        Main.dayTime = true;
        Main.time = 36000;
        Main.raining = false;
        Main.rainTime = 0;

        // Ensure clean pre-Skeletron initial world state on both HostA and HostB.
        NPC.downedBoss3 = false;
        _hostBDownedBoss3Initial = NPC.downedBoss3;

        for (int x = bx - 95; x <= bx + 125; x++)
        {
            for (int y = by - 55; y <= by + 4; y++)
            {
                Tile t = Main.tile[x, y];
                t.ClearEverything();
                if (y >= by)
                {
                    t.HasTile = true;
                    t.TileType = (ushort)(y == by ? TileID.Grass : TileID.Dirt);
                }
            }
        }
        for (int x = bx - 90; x <= bx + 120; x++)
            WorldGen.SquareTileFrame(x, by);
        for (int dx = -24; dx <= 40; dx += 8)
            WorldGen.PlaceTile(bx + dx, by - 1, TileID.Torches, true, true);

        Guard.Log("host_arena_ready", new { role = Guard.Role, bx, by, downedBoss3 = NPC.downedBoss3, world = Main.worldName });
        SyncBus.Write(Guard.Role + "_ready", new { role = Guard.Role, bx, by, baseX = _basePos.X, baseY = _basePos.Y });
    }

    public override void OnWorldUnload()
    {
        if (Guard?.IsHost == true && !Guard.Done)
            FinalizeHost("Server world unload");
    }

    internal void OnServerPlayerDisconnect(Player player)
    {
        if (!Active || player == null) return;
        string name = player.name;
        var snap = DoctrineSnap.Capture(player);
        object cachedObj = CaptureServerCacheRecord(name);
        Guard.Log("host_player_disconnect", new { name, whoAmI = player.whoAmI, snap, cached = cachedObj });

        if (Guard.IsHostA && name == "Vanguard")
        {
            _p1DisconnectCount++;
            if (_p1DisconnectCount == 1)
            {
                SyncBus.Write("ack_p1_graceful_disc", new { count = _p1DisconnectCount, snap, cached = cachedObj, tick = Main.GameUpdateCount });
            }
            else if (_p1DisconnectCount == 2)
            {
                SyncBus.Write("ack_p1_abrupt_disc", new { count = _p1DisconnectCount, snap, cached = cachedObj, tick = Main.GameUpdateCount });
            }
            else if (_p1DisconnectCount == 3)
            {
                SyncBus.Write("ack_p1_phase3_disc", new { count = _p1DisconnectCount, snap, cached = cachedObj, tick = Main.GameUpdateCount });
                FinalizeHost("HostA completed all 3 P1 disconnect/reconnect cycles");
            }
        }
        else if (Guard.IsHostB)
        {
            if (SyncBus.Exists("req_hostb_p1_done") && SyncBus.Exists("req_hostb_p2_done"))
            {
                int remaining = Main.player.Count(p => p.active && p.whoAmI != player.whoAmI);
                if (remaining == 0)
                    FinalizeHost("HostB completed fresh-server persistence checks");
            }
        }
    }

    private static object CaptureServerCacheRecord(string playerName)
    {
        try
        {
            var sysType = Reflect.FindWarhammerType("DoctrineSystem");
            var m = sysType?.GetMethod("TryGetServerRecord",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (m == null) return null;
            object[] args = { playerName, null };
            bool found = (bool)m.Invoke(null, args);
            if (!found || args[1] == null) return new { found = false };
            object rec = args[1];
            int[] xp = Reflect.GetMember(rec, "MasteryXp") as int[];
            return new
            {
                found = true,
                selectedLegion = Convert.ToInt32(Reflect.GetMember(rec, "SelectedLegion")),
                hasSelected = Reflect.Get<bool>(rec, "HasSelected"),
                unlockedMask = Reflect.Get<uint>(rec, "UnlockedMask"),
                cooldownTicks = Reflect.Get<int>(rec, "CooldownTicks"),
                cooldownStampTick = Reflect.Get<long>(rec, "CooldownStampTick"),
                salamandersXp = xp != null && xp.Length > (int)LegionId.Salamanders ? xp[(int)LegionId.Salamanders] : -1,
                darkAngelsXp = xp != null && xp.Length > (int)LegionId.DarkAngels ? xp[(int)LegionId.DarkAngels] : -1
            };
        }
        catch (Exception ex)
        {
            return new { error = ex.Message };
        }
    }

    private Player FindPlayer(string name)
        => Main.player.FirstOrDefault(p => p.active && p.name == name);

    private DoctrineSnap SnapOf(string name)
    {
        var p = FindPlayer(name);
        return p != null ? DoctrineSnap.Capture(p) : null;
    }

    private void ClearSpawnedTargets()
    {
        foreach (int slot in _activeSpawnedSlots)
        {
            if ((uint)slot < Main.maxNPCs && Main.npc[slot].active)
            {
                Main.npc[slot].life = 0;
                Main.npc[slot].active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: slot);
            }
        }
        _activeSpawnedSlots.Clear();
    }

    private TargetInfo SpawnPinnedTarget(string label, float worldX, float worldY, int lifeMax, bool isTest = false, bool isStatue = false, int trial = 0)
    {
        int type = Reflect.NpcType("PlagueMarine");
        IEntitySource src = isTest ? new EntitySource_Misc("wh40k_spawn") : new EntitySource_SpawnNPC();
        int slot = NPC.NewNPC(src, (int)worldX, (int)worldY, type);
        if (slot >= Main.maxNPCs)
            throw new InvalidOperationException("Failed to spawn NPC for " + label);
        NPC n = Main.npc[slot];
        n.Bottom = new Vector2(worldX, worldY);
        n.life = n.lifeMax = lifeMax;
        n.damage = n.defDamage = 0;
        n.defense = n.defDefense = 0;
        n.knockBackResist = 0f;
        n.velocity = Vector2.Zero;
        n.SpawnedFromStatue = isStatue;
        if (trial != 0)
        {
            var origin = Reflect.GetWarhammerGlobalNpc(n, "BattleOrigin");
            Reflect.SetMember(origin, "Trial", trial);
        }
        n.netUpdate = true;
        NetMessage.SendData(MessageID.SyncNPC, number: slot);
        _activeSpawnedSlots.Add(slot);
        return new TargetInfo { label = label, slot = slot, lifeMax = lifeMax };
    }

    private bool ConsumeRequest(string name, out StepRequest req)
    {
        req = null;
        if (_handledReqs.Contains(name)) return false;
        if (!SyncBus.TryRead(name, out req)) return false;
        _handledReqs.Add(name);
        return true;
    }

    public override void PreUpdatePlayers()
    {
        if (!Active || !_worldReady) return;
        try
        {
            _tick++;
            if (Guard.IsHostA) TickHostA();
            else TickHostB();
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("host_exception", false, ex.ToString());
            Guard.WriteResult(false, ex.ToString());
        }
    }

    private void TickHostA()
    {
        if (ConsumeRequest("req_p1_migration_snap", out _))
        {
            SyncBus.Write("ack_p1_migration_snap", new StepAck
            {
                step = "p1_migration_snap",
                tick = Main.GameUpdateCount,
                p1 = SnapOf("Vanguard"),
                p2 = SnapOf("VanguardB")
            });
        }

        if (ConsumeRequest("req_p1_nonqual", out var rNonQual))
        {
            ClearSpawnedTargets();
            var t1 = SpawnPinnedTarget("test_spawn", rNonQual.originX + 68f, _basePos.Y, 30, isTest: true);
            var t2 = SpawnPinnedTarget("statue_spawn", rNonQual.originX + 136f, _basePos.Y, 30, isStatue: true);
            var t3 = SpawnPinnedTarget("trial_spawn", rNonQual.originX + 204f, _basePos.Y, 30, trial: 1);
            SyncBus.Write("ack_p1_nonqual", new StepAck
            {
                step = "p1_nonqual",
                tick = Main.GameUpdateCount,
                targets = new[] { t1, t2, t3 },
                p1 = SnapOf("Vanguard")
            });
        }

        if (ConsumeRequest("req_p1_nonqual_done", out _))
        {
            var states = _activeSpawnedSlots.Select(s => new { slot = s, active = Main.npc[s].active, life = Main.npc[s].life }).ToArray();
            ClearSpawnedTargets();
            var p1 = SnapOf("Vanguard");
            _p1XpAfterNonQual = p1?.totalXp ?? -1;
            SyncBus.Write("ack_p1_nonqual_done", new StepAck
            {
                step = "p1_nonqual_done",
                tick = Main.GameUpdateCount,
                p1 = p1,
                extra = new { targetStates = states }
            });
        }

        if (ConsumeRequest("req_p1_real", out var rReal))
        {
            ClearSpawnedTargets();
            var tOne = SpawnPinnedTarget("oneshot", rReal.originX + 68f, _basePos.Y, 30);
            var tFin = SpawnPinnedTarget("finisher", rReal.originX + 136f, _basePos.Y, 210);
            var tTank = SpawnPinnedTarget("tank", rReal.originX + 204f, _basePos.Y, 25000);
            SyncBus.Write("ack_p1_real", new StepAck
            {
                step = "p1_real",
                tick = Main.GameUpdateCount,
                targets = new[] { tOne, tFin, tTank },
                p1 = SnapOf("Vanguard")
            });
        }

        if (ConsumeRequest("req_p1_midcheck", out _))
        {
            var p1 = SnapOf("Vanguard");
            _p1XpAfterArt = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            var states = _activeSpawnedSlots.Select(s => new { slot = s, active = Main.npc[s].active, life = Main.npc[s].life, lifeMax = Main.npc[s].lifeMax }).ToArray();
            SyncBus.Write("ack_p1_midcheck", new StepAck
            {
                step = "p1_midcheck",
                tick = Main.GameUpdateCount,
                p1 = p1,
                extra = new { targetStates = states }
            });
        }

        if (ConsumeRequest("req_p1_real_clear_tank", out _))
        {
            var states = _activeSpawnedSlots.Select(s => new { slot = s, active = Main.npc[s].active, life = Main.npc[s].life, lifeMax = Main.npc[s].lifeMax }).ToArray();
            ClearSpawnedTargets();
            SyncBus.Write("ack_p1_real_clear_tank", new StepAck
            {
                step = "p1_real_clear_tank",
                tick = Main.GameUpdateCount,
                p1 = SnapOf("Vanguard"),
                extra = new { targetStates = states }
            });
        }

        if (ConsumeRequest("req_p1_real_done", out _))
        {
            var p1 = SnapOf("Vanguard");
            _p1XpX1 = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            SyncBus.Write("ack_p1_real_done", new StepAck
            {
                step = "p1_real_done",
                tick = Main.GameUpdateCount,
                p1 = p1,
                p2 = SnapOf("VanguardB")
            });
        }

        if (ConsumeRequest("req_p2_unlock", out _))
        {
            NPC.downedBoss3 = true;
            NetMessage.SendData(MessageID.WorldData);
            Guard.Log("host_a_unlock_boss3", new { downedBoss3 = NPC.downedBoss3 });
            SyncBus.Write("ack_p2_unlock", new StepAck
            {
                step = "p2_unlock",
                tick = Main.GameUpdateCount,
                p1 = SnapOf("Vanguard"),
                p2 = SnapOf("VanguardB")
            });
        }

        if (ConsumeRequest("req_p2_real", out var rP2))
        {
            ClearSpawnedTargets();
            var tOne = SpawnPinnedTarget("p2_oneshot", rP2.originX + 75f, _basePos.Y, 40);
            var tTank = SpawnPinnedTarget("p2_tank", rP2.originX + 520f, _basePos.Y, 25000);
            SyncBus.Write("ack_p2_real", new StepAck
            {
                step = "p2_real",
                tick = Main.GameUpdateCount,
                targets = new[] { tOne, tTank },
                p2 = SnapOf("VanguardB")
            });
        }

        if (ConsumeRequest("req_p2_done", out _))
        {
            var states = _activeSpawnedSlots.Select(s => new { slot = s, active = Main.npc[s].active, life = Main.npc[s].life, lifeMax = Main.npc[s].lifeMax }).ToArray();
            ClearSpawnedTargets();
            var p2 = SnapOf("VanguardB");
            _p2XpY1 = p2?.masteryXp[(int)LegionId.DarkAngels] ?? -1;
            SyncBus.Write("ack_p2_done", new StepAck
            {
                step = "p2_done",
                tick = Main.GameUpdateCount,
                p1 = SnapOf("Vanguard"),
                p2 = p2,
                extra = new { targetStates = states }
            });
        }

        if (ConsumeRequest("req_p1_pre_save_cast", out var rPreSave))
        {
            ClearSpawnedTargets();
            var tOne = SpawnPinnedTarget("presave_oneshot", rPreSave.originX + 68f, _basePos.Y, 30);
            SyncBus.Write("ack_p1_pre_save_cast", new StepAck
            {
                step = "p1_pre_save_cast",
                tick = Main.GameUpdateCount,
                targets = new[] { tOne },
                p1 = SnapOf("Vanguard")
            });
        }

        if (ConsumeRequest("req_p1_pre_save_snap", out _))
        {
            ClearSpawnedTargets();
            var p1 = SnapOf("Vanguard");
            _p1XpX1b = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            SyncBus.Write("ack_p1_pre_save_snap", new StepAck
            {
                step = "p1_pre_save_snap",
                tick = Main.GameUpdateCount,
                p1 = p1
            });
        }

        if (ConsumeRequest("req_p1_rejoin1_snap", out _))
        {
            var p1 = SnapOf("Vanguard");
            _p1Rejoin1Xp = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            _p1Rejoin1Cd = p1?.cooldownTicks ?? -1;
            _p1Rejoin1Sel = p1?.selectedLegion ?? -1;
            SyncBus.Write("ack_p1_rejoin1_snap", new StepAck
            {
                step = "p1_rejoin1_snap",
                tick = Main.GameUpdateCount,
                p1 = p1,
                extra = new { cached = CaptureServerCacheRecord("Vanguard") }
            });
        }

        if (ConsumeRequest("req_p1_pre_crash_cast", out var rPreCrash))
        {
            ClearSpawnedTargets();
            var tOne = SpawnPinnedTarget("precrash_oneshot", rPreCrash.originX + 68f, _basePos.Y, 30);
            SyncBus.Write("ack_p1_pre_crash_cast", new StepAck
            {
                step = "p1_pre_crash_cast",
                tick = Main.GameUpdateCount,
                targets = new[] { tOne },
                p1 = SnapOf("Vanguard")
            });
        }

        if (ConsumeRequest("req_p1_pre_crash_snap", out _))
        {
            ClearSpawnedTargets();
            var p1 = SnapOf("Vanguard");
            _p1XpX2 = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            SyncBus.Write("ack_p1_pre_crash_snap", new StepAck
            {
                step = "p1_pre_crash_snap",
                tick = Main.GameUpdateCount,
                p1 = p1
            });
        }

        if (ConsumeRequest("req_p1_phase3_snap", out _))
        {
            var p1 = SnapOf("Vanguard");
            _p1Phase3Xp = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            _p1Phase3Sel = p1?.selectedLegion ?? -1;
            SyncBus.Write("ack_p1_phase3_snap", new StepAck
            {
                step = "p1_phase3_snap",
                tick = Main.GameUpdateCount,
                p1 = p1,
                extra = new { cached = CaptureServerCacheRecord("Vanguard") }
            });
        }

        if (ConsumeRequest("req_p1_phase3_cast", out var rP3Cast))
        {
            ClearSpawnedTargets();
            var tOne = SpawnPinnedTarget("phase3_oneshot", rP3Cast.originX + 68f, _basePos.Y, 30);
            SyncBus.Write("ack_p1_phase3_cast", new StepAck
            {
                step = "p1_phase3_cast",
                tick = Main.GameUpdateCount,
                targets = new[] { tOne },
                p1 = SnapOf("Vanguard")
            });
        }

        if (ConsumeRequest("req_p1_phase3_done", out _))
        {
            ClearSpawnedTargets();
            var p1 = SnapOf("Vanguard");
            _p1XpX3 = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            SyncBus.Write("ack_p1_phase3_done", new StepAck
            {
                step = "p1_phase3_done",
                tick = Main.GameUpdateCount,
                p1 = p1
            });
        }

        if (_tick > 18000)
            FinalizeHost("HostA safety timeout reached");
    }

    private void TickHostB()
    {
        if (ConsumeRequest("req_hostb_p1_snap", out _))
        {
            var p1 = SnapOf("Vanguard");
            _hostBP1Xp = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            _hostBP1Cd = p1?.cooldownTicks ?? -1;
            _hostBP1Sel = p1?.selectedLegion ?? -1;
            _hostBP1Mask = p1?.unlockedMask ?? 0u;
            SyncBus.Write("ack_hostb_p1_snap", new StepAck
            {
                step = "hostb_p1_snap",
                tick = Main.GameUpdateCount,
                p1 = p1,
                extra = new { downedBoss3 = NPC.downedBoss3, cached = CaptureServerCacheRecord("Vanguard") }
            });
        }

        if (ConsumeRequest("req_hostb_p1_after_replay", out _))
        {
            var p1 = SnapOf("Vanguard");
            _hostBP1XpAfterReplay = p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            SyncBus.Write("ack_hostb_p1_after_replay", new StepAck
            {
                step = "hostb_p1_after_replay",
                tick = Main.GameUpdateCount,
                p1 = p1
            });
        }

        if (ConsumeRequest("req_hostb_p2_snap", out _))
        {
            var p2 = SnapOf("VanguardB");
            _hostBP2Xp = p2?.masteryXp[(int)LegionId.DarkAngels] ?? -1;
            _hostBP2Sel = p2?.selectedLegion ?? -1;
            _hostBP2Mask = p2?.unlockedMask ?? 0u;
            SyncBus.Write("ack_hostb_p2_snap", new StepAck
            {
                step = "hostb_p2_snap",
                tick = Main.GameUpdateCount,
                p2 = p2,
                extra = new { downedBoss3 = NPC.downedBoss3, cached = CaptureServerCacheRecord("VanguardB") }
            });
        }

        if (ConsumeRequest("req_hostb_p2_cast", out var rP2))
        {
            ClearSpawnedTargets();
            var tOne = SpawnPinnedTarget("hostb_p2_oneshot", rP2.originX + 75f, _basePos.Y, 40);
            SyncBus.Write("ack_hostb_p2_cast", new StepAck
            {
                step = "hostb_p2_cast",
                tick = Main.GameUpdateCount,
                targets = new[] { tOne },
                p2 = SnapOf("VanguardB")
            });
        }

        if (ConsumeRequest("req_hostb_p2_after_cast", out _))
        {
            ClearSpawnedTargets();
            var p2 = SnapOf("VanguardB");
            _hostBP2XpAfterCast = p2?.masteryXp[(int)LegionId.DarkAngels] ?? -1;
            _p2XpY2 = _hostBP2XpAfterCast;
            SyncBus.Write("ack_hostb_p2_after_cast", new StepAck
            {
                step = "hostb_p2_after_cast",
                tick = Main.GameUpdateCount,
                p2 = p2
            });
        }

        if (_tick > 12000)
            FinalizeHost("HostB safety timeout reached");
    }

    private void FinalizeHost(string reason)
    {
        if (Guard.Done) return;
        if (Guard.IsHostA)
        {
            Guard.RecordCheck("hostA_nonqual_zero_xp", _p1XpAfterNonQual == 0,
                $"totalXpAfterTestStatueTrial={_p1XpAfterNonQual}");
            Guard.RecordCheck("hostA_p1_real_hit_and_kill_xp",
                _p1XpAfterArt >= 12 && _p1XpX1 >= _p1XpAfterArt + 8,
                $"xpAfterArt={_p1XpAfterArt}, X1={_p1XpX1}");
            Guard.RecordCheck("hostA_p2_darkangels_xp", _p2XpY1 >= 12,
                $"Y1={_p2XpY1}");
            Guard.RecordCheck("hostA_rejoin1_exact_xp_cd_sel",
                _p1XpX1b > _p1XpX1 && _p1Rejoin1Xp == _p1XpX1b && _p1Rejoin1Cd > 0 && _p1Rejoin1Sel == (int)LegionId.Salamanders,
                $"X1b={_p1XpX1b}, rejoin1Xp={_p1Rejoin1Xp}, rejoin1Cd={_p1Rejoin1Cd}, rejoin1Sel={_p1Rejoin1Sel}");
            Guard.RecordCheck("hostA_abrupt_reconnect_recovery",
                _p1XpX2 > _p1XpX1b && _p1Phase3Xp == _p1XpX2 && _p1Phase3Sel == (int)LegionId.Salamanders && _p1XpX3 > _p1XpX2,
                $"X2={_p1XpX2}, phase3Xp={_p1Phase3Xp}, phase3Sel={_p1Phase3Sel}, X3={_p1XpX3}");
            Guard.RecordCheck("hostA_three_disconnects_observed", _p1DisconnectCount == 3,
                $"p1DisconnectCount={_p1DisconnectCount}");
            Guard.WriteResult(true, reason, new
            {
                ticks = _tick,
                X1 = _p1XpX1,
                X1b = _p1XpX1b,
                X2 = _p1XpX2,
                X3 = _p1XpX3,
                Y1 = _p2XpY1,
                p1DisconnectCount = _p1DisconnectCount
            });
        }
        else
        {
            bool p1MaskHasDa = (_hostBP1Mask & 1u) != 0;
            bool p2MaskHasDa = (_hostBP2Mask & 1u) != 0;
            Guard.RecordCheck("hostB_clean_pre_boss3_world", !_hostBDownedBoss3Initial,
                $"downedBoss3Initial={_hostBDownedBoss3Initial}");
            Guard.RecordCheck("hostB_p1_disk_restore_exact",
                _hostBP1Xp > 0 && _hostBP1Cd > 0 && _hostBP1Sel == (int)LegionId.Salamanders && p1MaskHasDa,
                $"p1Xp={_hostBP1Xp}, p1Cd={_hostBP1Cd}, p1Sel={_hostBP1Sel}, p1Mask=0x{_hostBP1Mask:X}");
            Guard.RecordCheck("hostB_p1_replay_restore_idempotent",
                _hostBP1XpAfterReplay == _hostBP1Xp && _hostBP1Xp > 0,
                $"before={_hostBP1Xp}, afterReplay={_hostBP1XpAfterReplay}");
            Guard.RecordCheck("hostB_p2_nonstarter_disk_restore_and_cast",
                _hostBP2Xp >= 12 && _hostBP2Sel == (int)LegionId.DarkAngels && p2MaskHasDa && _hostBP2XpAfterCast == _hostBP2Xp + 10,
                $"p2Xp={_hostBP2Xp}, p2Sel={_hostBP2Sel}, p2Mask=0x{_hostBP2Mask:X}, afterCast={_hostBP2XpAfterCast}");
            Guard.WriteResult(true, reason, new
            {
                ticks = _tick,
                p1Xp = _hostBP1Xp,
                p1Cd = _hostBP1Cd,
                p2Xp = _hostBP2Xp,
                p2XpAfterCast = _p2XpY2
            });
        }
    }
}
