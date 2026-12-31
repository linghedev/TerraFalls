using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;

namespace MasteryCheck;

public sealed class ClientLab : ModSystem
{
    internal static ClientLab Current;
    private static MasteryGuard Guard => MasteryGuard.Instance;
    private static Player Me => Main.LocalPlayer;

    private Vector2 _basePos;
    private int _tick;
    private int _stepTick;
    private string _step = "init";
    private bool _worldReady;
    private bool _exiting;

    // Session tracking across in-process SaveAndQuit -> reconnect
    private int _sessionIndex;
    private volatile bool _menuReconnectPending;
    private int _menuWaitTicks;
    private bool _reconnectLaunched;
    private DoctrineSnap _diskSnapBeforeRejoin1;
    private string _tplrShaAfterSave1;

    // Captured values
    private DoctrineSnap _enterWorldSnap;
    private int _p1ProjCount;
    private int _p1HitCount;
    private int _p1NonQualHits;
    private int _p1FinisherSlot = -1;
    private int _p1X1, _p1X1b, _p1X2, _p1X3;
    private int _p1PreSaveCd;
    private int _p2Y1, _p2Y2;
    private int _p2ProjCount, _p2HitCount;

    // Controls for Bolter finisher
    private bool _ctrlUse;
    private Vector2 _aimWorld;

    internal bool Active => Guard?.IsClient == true && !Guard.Done && !_exiting;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal void OnLocalEnterWorld(Player player)
    {
        if (Guard?.IsClient != true || player.whoAmI != Main.myPlayer) return;
        _enterWorldSnap = DoctrineSnap.Capture(player);
        Guard.Log("client_on_enter_world", new
        {
            role = Guard.Role,
            session = _sessionIndex,
            snap = _enterWorldSnap
        });
    }

    public override void OnWorldLoad()
    {
        if (Guard?.IsClient != true) return;
        Main.autoSave = false;
        _worldReady = true;
        _tick = 0;
        _stepTick = 0;
        _ctrlUse = false;

        int bx = Main.spawnTileX;
        int by = Main.spawnTileY;
        _basePos = new Vector2(bx * 16 + 8, by * 16);

        if (Guard.Role == "p1_phase1_2" && _sessionIndex == 1)
            SetStep("rejoin1_settle");
        else
            SetStep("join_settle");

        Guard.Log("client_world_load", new { role = Guard.Role, session = _sessionIndex, bx, by, step = _step });
    }

    private void SetStep(string next)
    {
        _step = next;
        _stepTick = 0;
        _ctrlUse = false;
        Guard.Log("step", new { role = Guard.Role, session = _sessionIndex, next, tick = _tick });
    }

    internal void OnPostDrawTick()
    {
        if (!Active || !_menuReconnectPending || _reconnectLaunched) return;

        _menuWaitTicks++;
        if (_menuWaitTicks % 60 == 0)
        {
            Guard.Log("p1_menu_wait", new
            {
                gameMenu = Main.gameMenu,
                menuMode = Main.menuMode,
                netMode = Main.netMode,
                connActive = Netplay.Connection.IsActive,
                discAck = SyncBus.Exists("ack_p1_graceful_disc"),
                waitTicks = _menuWaitTicks
            });
        }

        // Wait until game returns to main menu (netMode == 0) and HostA logged disconnect.
        if (!Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer) return;
        if (!SyncBus.Exists("ack_p1_graceful_disc")) return;
        if (_menuWaitTicks < 30) return;

        _reconnectLaunched = true;
        _menuReconnectPending = false;

        string plrPath = Path.Combine(Main.SavePath, "Players", "Vanguard.plr");
        string tplrPath = Path.Combine(Main.SavePath, "Players", "Vanguard.tplr");
        _tplrShaAfterSave1 = SyncBus.Sha256File(tplrPath);

        // Reload character fresh from disk (.plr + .tplr -> calls LoadData!)
        var pf = Player.GetFileData(plrPath, false);
        if (pf == null || pf.IsCloudSave)
            throw new InvalidOperationException("Failed to reload isolated Vanguard.plr from disk");

        _diskSnapBeforeRejoin1 = DoctrineSnap.Capture(pf.Player);
        SyncBus.Write("p1_disk_after_save1", new
        {
            tplrSha = _tplrShaAfterSave1,
            diskSnap = _diskSnapBeforeRejoin1
        });
        Guard.Log("p1_inproc_rejoin_start", new
        {
            tplrSha = _tplrShaAfterSave1,
            diskSnap = _diskSnapBeforeRejoin1,
            port = Guard.ServerPort
        });

        _sessionIndex = 1;
        pf.SetAsActive();
        Netplay.Disconnect = false;
        Netplay.SetRemoteIP("127.0.0.1");
        Netplay.ListenPort = Guard.ServerPort;
        Main.menuMode = 10;
        Netplay.StartTcpClient();
    }

    public override void PreUpdatePlayers()
    {
        if (!Active || !_worldReady || Main.gameMenu) return;
        if (!Me.active) return;

        try
        {
            _tick++;
            _stepTick++;
            Main.hasFocus = true;
            Me.immune = true;
            Me.immuneTime = 4;
            Me.immuneNoBlink = true;

            switch (Guard.Role)
            {
                case "p1_phase1_2":
                    TickP1Phase1And2();
                    break;
                case "p2_phase1":
                    TickP2Phase1();
                    break;
                case "p1_phase3":
                    TickP1Phase3();
                    break;
                case "p1_phase4":
                    TickP1Phase4();
                    break;
                case "p2_phase4":
                    TickP2Phase4();
                    break;
            }
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("client_exception", false, ex.ToString());
            Guard.WriteResult(false, ex.ToString());
            Main.instance.Exit();
        }
    }

    private void EquipLoadout(bool terminator, Vector2 pos)
    {
        Me.ConsumedLifeCrystals = 15;
        Me.ConsumedManaCrystals = 9;
        Me.statLife = Me.statLifeMax = 400;
        Me.statMana = Me.statManaMax = 200;

        string prefix = terminator ? "Terminator" : "Astartes";
        Me.armor[0] = new Item(Reflect.ItemType(prefix + "Helmet"));
        Me.armor[1] = new Item(Reflect.ItemType(prefix + "Breastplate"));
        Me.armor[2] = new Item(Reflect.ItemType(prefix + "Greaves"));
        Me.inventory[0] = new Item(Reflect.ItemType("Bolter"));
        Me.inventory[54] = new Item(Reflect.ItemType("BoltRound"), 400);
        Me.selectedItem = 0;

        MoveTo(pos);
        NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: 0);
        NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: 54);
        for (int i = 0; i < 3; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: PlayerItemSlotID.Armor0 + i);
    }

    private void MoveTo(Vector2 bottomPos)
    {
        Me.Bottom = bottomPos;
        Me.fallStart = (int)(bottomPos.Y / 16f);
        Me.velocity = Vector2.Zero;
        Me.ChangeDir(1);
        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
    }

    // ==================== P1 Phase 1 + Phase 2 (In-process SaveAndQuit & Rejoin + Abrupt Crash) ====================

    private void TickP1Phase1And2()
    {
        var dp = Me.GetModPlayer<DoctrinePlayer>();
        Vector2 combatPos = _basePos + new Vector2(-120, 0);
        Vector2 standbyPos = _basePos + new Vector2(-280, 0);

        if (_step == "join_settle")
        {
            if (_stepTick == 5)
                MoveTo(combatPos);
            if (_stepTick < 50) return;

            // Wait for P2 to also be active on server before migration snapshot
            if (Main.player.Count(p => p.active) < 2)
            {
                if (_stepTick > 1800) FailAndExit("Timed out waiting for P2 to join HostA");
                return;
            }

            if (!SyncBus.Exists("req_p1_migration_snap"))
                SyncBus.Write("req_p1_migration_snap", new StepRequest { playerName = Me.name });

            if (!SyncBus.TryRead("ack_p1_migration_snap", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            bool mpDebugBlocked = !LegionDebugApi.UnlockAll(Me, true)
                && !LegionDebugApi.ResetCooldown(Me)
                && !LegionDebugApi.SetRank(Me, LegionId.Ultramarines, 3);
            bool migrOk = cSnap.selectedLegion == (int)LegionId.Ultramarines
                && ack.p1?.selectedLegion == (int)LegionId.Ultramarines
                && cSnap.unlockedMask == LegionCatalog.StarterMask
                && ack.p1?.unlockedMask == LegionCatalog.StarterMask
                && cSnap.totalXp == 0 && ack.p1?.totalXp == 0
                && cSnap.cooldownTicks == 0 && !cSnap.debugUnlockAll && mpDebugBlocked;

            Guard.RecordCheck("p1_100_migration_and_mp_guards", migrOk,
                $"clientSel={cSnap.selectedName}, srvSel={ack.p1?.selectedName}, mask=0x{cSnap.unlockedMask:X}, xp={cSnap.totalXp}, mpDebugBlocked={mpDebugBlocked}");

            EquipLoadout(terminator: false, combatPos);
            dp.RequestSelectLegion(LegionId.Salamanders);
            SetStep("select_salamanders");
            return;
        }

        if (_step == "select_salamanders")
        {
            if (dp.SelectedLegion == LegionId.Salamanders && _stepTick >= 15)
            {
                Guard.RecordCheck("p1_select_salamanders", true, $"selected={dp.SelectedLegion}");
                MoveTo(combatPos);
                _p1NonQualHits = 0;
                SyncBus.Write("req_p1_nonqual", new StepRequest { playerName = Me.name, originX = Me.Center.X, originY = _basePos.Y });
                SetStep("wait_nonqual_ack");
            }
            else if (_stepTick > 180)
                FailAndExit("Timed out waiting for Salamanders selection sync");
            return;
        }

        if (_step == "wait_nonqual_ack")
        {
            if (!SyncBus.Exists("ack_p1_nonqual")) return;
            MoveTo(combatPos);
            bool sent = dp.RequestCastArt(combatPos + new Vector2(180, -16));
            Guard.Log("p1_cast_nonqual", new { sent, cd = dp.CooldownTicks });
            SetStep("wait_nonqual_settle");
            return;
        }

        if (_step == "wait_nonqual_settle")
        {
            if (_stepTick < 75) return;
            if (!SyncBus.Exists("req_p1_nonqual_done"))
                SyncBus.Write("req_p1_nonqual_done", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p1_nonqual_done", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            bool ok = _p1NonQualHits >= 2 && cSnap.totalXp == 0 && ack.p1?.totalXp == 0 && dp.CooldownTicks > 0;
            Guard.RecordCheck("p1_nonqual_test_statue_trial_zero_xp", ok,
                $"nonQualHits={_p1NonQualHits}, clientXp={cSnap.totalXp}, srvXp={ack.p1?.totalXp}, cd={dp.CooldownTicks}");
            SetStep("wait_cd_before_real");
            return;
        }

        if (_step == "wait_cd_before_real")
        {
            if (dp.CooldownTicks > 0)
            {
                if (_stepTick > 900) FailAndExit("Cooldown failed to expire before real combat");
                return;
            }
            if (_stepTick < 15) return; // small buffer after cd==0
            MoveTo(combatPos);
            _p1ProjCount = 0;
            _p1HitCount = 0;
            SyncBus.Write("req_p1_real", new StepRequest { playerName = Me.name, originX = Me.Center.X, originY = _basePos.Y });
            SetStep("wait_real_ack");
            return;
        }

        if (_step == "wait_real_ack")
        {
            if (!SyncBus.TryRead("ack_p1_real", out StepAck ack)) return;
            _p1FinisherSlot = ack.targets?.FirstOrDefault(t => t.label == "finisher")?.slot ?? -1;
            MoveTo(combatPos);
            bool sent = dp.RequestCastArt(combatPos + new Vector2(180, -16));
            Guard.Log("p1_cast_real", new { sent, finisherSlot = _p1FinisherSlot });
            SetStep("real_mid_and_finisher");
            return;
        }

        if (_step == "real_mid_and_finisher")
        {
            // Wait 22 ticks so geyser 0 kills oneshot (+10), geyser 1 hits finisher once (+2 + mark),
            // and geyser 2 hits tank (+2). Then record midcheck BEFORE shooting Bolter!
            if (_stepTick == 22)
                SyncBus.Write("req_p1_midcheck", new StepRequest { playerName = Me.name });

            if (_stepTick < 24 || !SyncBus.Exists("ack_p1_midcheck"))
                return;

            // Fire Bolter at finisher NPC until it dies (within 4s LastArtStampTicks window!)
            if (_p1FinisherSlot >= 0 && Main.npc[_p1FinisherSlot].active && _stepTick <= 160)
            {
                Me.selectedItem = 0; // Bolter
                _aimWorld = Main.npc[_p1FinisherSlot].Center;
                _ctrlUse = true;
                return;
            }

            if (_stepTick < 35) return;
            _ctrlUse = false;

            if (!SyncBus.Exists("req_p1_real_clear_tank"))
                SyncBus.Write("req_p1_real_clear_tank", new StepRequest { playerName = Me.name });

            if (!SyncBus.Exists("ack_p1_real_clear_tank")) return;
            SetStep("wait_real_settle");
            return;
        }

        if (_step == "wait_real_settle")
        {
            // Wait 25 ticks after tank cleared so all in-flight HitReport/MasteryNotify packets settle
            if (_stepTick < 25) return;
            if (!SyncBus.Exists("req_p1_real_done"))
                SyncBus.Write("req_p1_real_done", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p1_real_done", out StepAck ack)) return;
            SyncBus.TryRead("ack_p1_midcheck", out StepAck midAck);

            var cSnap = DoctrineSnap.Capture(Me);
            int midXp = midAck?.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            _p1X1 = cSnap.masteryXp[(int)LegionId.Salamanders];
            int srvX1 = ack.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            bool othersZero = cSnap.totalXp == _p1X1 && ack.p1?.totalXp == srvX1;
            bool ok = _p1ProjCount >= 5 && _p1HitCount >= 3 && midXp >= 12 && _p1X1 >= midXp + 8
                && _p1X1 == srvX1 && othersZero;

            Guard.RecordCheck("p1_real_hit_oneshot_and_finisher_xp", ok,
                $"projs={_p1ProjCount}, hits={_p1HitCount}, midXp={midXp}, clientX1={_p1X1}, srvX1={srvX1}, othersZero={othersZero}");

            // Step aside so P2 can run DarkAngels test cleanly
            MoveTo(standbyPos);
            SetStep("wait_p2_done");
            return;
        }

        if (_step == "wait_p2_done")
        {
            if (!SyncBus.Exists("ack_p2_done"))
            {
                if (_stepTick > 1800) FailAndExit("Timed out waiting for P2 Phase 1 completion");
                return;
            }
            // Wait for P1 cooldown to naturally expire AND DarkAngels unlock bit to arrive
            if (dp.CooldownTicks > 0 || (dp.UnlockedMask & 1u) == 0)
            {
                if (_stepTick > 1800) FailAndExit($"Timed out waiting for cd/unlock: cd={dp.CooldownTicks}, mask=0x{dp.UnlockedMask:X}");
                return;
            }
            MoveTo(combatPos);
            SyncBus.Write("req_p1_pre_save_cast", new StepRequest { playerName = Me.name, originX = Me.Center.X, originY = _basePos.Y });
            SetStep("wait_pre_save_ack");
            return;
        }

        if (_step == "wait_pre_save_ack")
        {
            if (!SyncBus.Exists("ack_p1_pre_save_cast")) return;
            MoveTo(combatPos);
            dp.RequestCastArt(combatPos + new Vector2(180, -16));
            SetStep("wait_pre_save_settle");
            return;
        }

        if (_step == "wait_pre_save_settle")
        {
            if (_stepTick < 40) return;
            if (!SyncBus.Exists("req_p1_pre_save_snap"))
                SyncBus.Write("req_p1_pre_save_snap", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p1_pre_save_snap", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            _p1X1b = cSnap.masteryXp[(int)LegionId.Salamanders];
            int srvX1b = ack.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            _p1PreSaveCd = dp.CooldownTicks;
            bool ok = _p1X1b == _p1X1 + 10 && _p1X1b == srvX1b && _p1PreSaveCd > 400;
            Guard.RecordCheck("p1_pre_save_cast_and_cd", ok,
                $"X1={_p1X1}, clientX1b={_p1X1b}, srvX1b={srvX1b}, preSaveCd={_p1PreSaveCd}, srvCd={ack.p1?.cooldownTicks}");

            // Trigger REAL graceful SaveAndQuit back to main menu -> in-process reload & reconnect!
            SetStep("saving_for_rejoin1");
            _menuWaitTicks = 0;
            _reconnectLaunched = false;
            WorldGen.SaveAndQuit(() => { _menuReconnectPending = true; });
            return;
        }

        if (_step == "rejoin1_settle")
        {
            if (_stepTick < 45) return;
            if (!SyncBus.Exists("req_p1_rejoin1_snap"))
                SyncBus.Write("req_p1_rejoin1_snap", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p1_rejoin1_snap", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            int srvXp = ack.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            int srvCd = ack.p1?.cooldownTicks ?? -1;
            int srvSel = ack.p1?.selectedLegion ?? -1;

            // Verify cast is rejected while cooling down!
            bool castWhileCooling = dp.RequestCastArt(combatPos + new Vector2(180, -16));

            bool diskOk = _diskSnapBeforeRejoin1 != null
                && _diskSnapBeforeRejoin1.selectedLegion == (int)LegionId.Salamanders
                && _diskSnapBeforeRejoin1.masteryXp[(int)LegionId.Salamanders] == _p1X1b
                && _diskSnapBeforeRejoin1.cooldownTicks > 300
                && (_diskSnapBeforeRejoin1.unlockedMask & 1u) != 0;
            Guard.RecordCheck("p1_disk_tplr_after_save1", diskOk,
                $"tplrSha={_tplrShaAfterSave1?[..12]}, diskSel={_diskSnapBeforeRejoin1?.selectedName}, diskXp={_diskSnapBeforeRejoin1?.masteryXp[(int)LegionId.Salamanders]}, diskCd={_diskSnapBeforeRejoin1?.cooldownTicks}, diskMask=0x{_diskSnapBeforeRejoin1?.unlockedMask:X}");

            bool rejoinOk = cSnap.selectedLegion == (int)LegionId.Salamanders && srvSel == (int)LegionId.Salamanders
                && cSnap.masteryXp[(int)LegionId.Salamanders] == _p1X1b && srvXp == _p1X1b
                && cSnap.totalXp == _p1X1b && ack.p1?.totalXp == _p1X1b
                && cSnap.cooldownTicks > 0 && srvCd > 0 && cSnap.cooldownTicks <= _p1PreSaveCd
                && !castWhileCooling
                && (cSnap.unlockedMask & 1u) != 0;
            Guard.RecordCheck("p1_rejoin1_no_double_xp_cd_sel_recovered", rejoinOk,
                $"expectedX1b={_p1X1b}, clientXp={cSnap.masteryXp[(int)LegionId.Salamanders]}, srvXp={srvXp}, clientCd={cSnap.cooldownTicks}, srvCd={srvCd}, preSaveCd={_p1PreSaveCd}, castBlocked={!castWhileCooling}, clientSel={cSnap.selectedName}, srvSel={ack.p1?.selectedName}");

            SetStep("wait_cd_before_crash");
            return;
        }

        if (_step == "wait_cd_before_crash")
        {
            if (dp.CooldownTicks > 0)
            {
                if (_stepTick > 900) FailAndExit("Cooldown failed to expire before abrupt crash test");
                return;
            }
            if (_stepTick < 15) return;
            MoveTo(combatPos);
            SyncBus.Write("req_p1_pre_crash_cast", new StepRequest { playerName = Me.name, originX = Me.Center.X, originY = _basePos.Y });
            SetStep("wait_pre_crash_ack");
            return;
        }

        if (_step == "wait_pre_crash_ack")
        {
            if (!SyncBus.Exists("ack_p1_pre_crash_cast")) return;
            MoveTo(combatPos);
            dp.RequestCastArt(combatPos + new Vector2(180, -16));
            SetStep("wait_pre_crash_settle");
            return;
        }

        if (_step == "wait_pre_crash_settle")
        {
            if (_stepTick < 40) return;
            if (!SyncBus.Exists("req_p1_pre_crash_snap"))
                SyncBus.Write("req_p1_pre_crash_snap", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p1_pre_crash_snap", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            _p1X2 = cSnap.masteryXp[(int)LegionId.Salamanders];
            int srvX2 = ack.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            bool ok = _p1X2 == _p1X1b + 10 && _p1X2 == srvX2 && dp.CooldownTicks > 400;
            Guard.RecordCheck("p1_pre_crash_new_unsaved_xp", ok,
                $"X1b={_p1X1b}, clientX2={_p1X2}, srvX2={srvX2}, cd={dp.CooldownTicks}");

            SyncBus.Write("p1_expected_after_crash", new
            {
                X1 = _p1X1,
                X1b = _p1X1b,
                X2 = _p1X2,
                tplrShaBeforeCrash = _tplrShaAfterSave1,
                cdBeforeCrash = dp.CooldownTicks
            });

            Guard.WriteResult(true, "P1 Phase 1+2 finished; awaiting verified SIGKILL for abrupt unsaved disconnect", new
            {
                X1 = _p1X1,
                X1b = _p1X1b,
                X2 = _p1X2,
                tplrShaAfterSave1 = _tplrShaAfterSave1
            });

            // Stay alive WITHOUT saving so run.py issues a verified SIGKILL (instant OS TCP drop, zero SavePlayer).
            _exiting = true;
            return;
        }
    }

    // ==================== P2 Phase 1 (Non-starter DarkAngels ID 0 unlock + combat + SaveAndQuit) ====================

    private void TickP2Phase1()
    {
        var dp = Me.GetModPlayer<DoctrinePlayer>();
        Vector2 standbyPos = _basePos + new Vector2(-280, 0);
        // Separate combat lane far right of P1's Salamanders geysers (-120..+220) so zero overlap!
        Vector2 combatPos = _basePos + new Vector2(460, 0);

        if (_step == "join_settle")
        {
            if (_stepTick == 5) MoveTo(standbyPos);
            if (_stepTick < 50) return;
            if (!SyncBus.TryRead("ack_p1_migration_snap", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            bool mpDebugBlocked = !LegionDebugApi.UnlockAll(Me, true) && !LegionDebugApi.ResetCooldown(Me);
            bool ok = cSnap.selectedLegion == (int)LegionId.Ultramarines
                && ack.p2?.selectedLegion == (int)LegionId.Ultramarines
                && cSnap.unlockedMask == LegionCatalog.StarterMask
                && cSnap.totalXp == 0 && mpDebugBlocked;
            Guard.RecordCheck("p2_100_migration_and_mp_guards", ok,
                $"clientSel={cSnap.selectedName}, srvSel={ack.p2?.selectedName}, mask=0x{cSnap.unlockedMask:X}, xp={cSnap.totalXp}");

            EquipLoadout(terminator: true, standbyPos);
            SetStep("wait_p1_real_done");
            return;
        }

        if (_step == "wait_p1_real_done")
        {
            if (!SyncBus.Exists("ack_p1_real_done"))
            {
                if (_stepTick > 2400) FailAndExit("Timed out waiting for P1 real combat completion");
                return;
            }
            SyncBus.Write("req_p2_unlock", new StepRequest { playerName = Me.name });
            SetStep("wait_darkangels_unlock");
            return;
        }

        if (_step == "wait_darkangels_unlock")
        {
            if ((dp.UnlockedMask & 1u) == 0)
            {
                if (_stepTick > 300) FailAndExit($"DarkAngels (bit 0) did not unlock via world progress: mask=0x{dp.UnlockedMask:X}");
                return;
            }
            dp.RequestSelectLegion(LegionId.DarkAngels);
            SetStep("wait_darkangels_select");
            return;
        }

        if (_step == "wait_darkangels_select")
        {
            if (dp.SelectedLegion != LegionId.DarkAngels || _stepTick < 15)
            {
                if (_stepTick > 180) FailAndExit("Timed out waiting for DarkAngels selection sync");
                return;
            }
            MoveTo(combatPos);
            _p2ProjCount = 0;
            _p2HitCount = 0;
            SyncBus.Write("req_p2_real", new StepRequest { playerName = Me.name, originX = Me.Center.X, originY = _basePos.Y });
            SetStep("wait_p2_real_ack");
            return;
        }

        if (_step == "wait_p2_real_ack")
        {
            if (!SyncBus.Exists("ack_p2_real")) return;
            MoveTo(combatPos);
            dp.RequestCastArt(combatPos + new Vector2(300, -16));
            SetStep("wait_p2_settle");
            return;
        }

        if (_step == "wait_p2_settle")
        {
            if (_stepTick < 65) return;
            if (!SyncBus.Exists("req_p2_done"))
                SyncBus.Write("req_p2_done", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p2_done", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            _p2Y1 = cSnap.masteryXp[(int)LegionId.DarkAngels];
            int srvY1 = ack.p2?.masteryXp[(int)LegionId.DarkAngels] ?? -1;
            bool noCrossLeak = cSnap.masteryXp[(int)LegionId.Salamanders] == 0
                && ack.p2?.masteryXp[(int)LegionId.Salamanders] == 0
                && ack.p1?.masteryXp[(int)LegionId.DarkAngels] == 0;
            bool ok = _p2ProjCount >= 1 && _p2HitCount >= 2 && _p2Y1 >= 12 && _p2Y1 == srvY1 && noCrossLeak;
            Guard.RecordCheck("p2_darkangels_nonstarter_xp_and_isolation", ok,
                $"projs={_p2ProjCount}, hits={_p2HitCount}, clientY1={_p2Y1}, srvY1={srvY1}, noCrossLeak={noCrossLeak}");

            SyncBus.Write("p2_expected_after_phase1", new { Y1 = _p2Y1, selected = (int)dp.SelectedLegion, mask = dp.UnlockedMask });
            SaveAndExit(true, "P2 Phase 1 completed cleanly", new { Y1 = _p2Y1 });
        }
    }

    // ==================== P1 Phase 3 (Fresh OS Process Reconnect to SAME HostA After Abrupt Crash) ====================

    private sealed class P1CrashExpect
    {
        public int X1 { get; set; }
        public int X1b { get; set; }
        public int X2 { get; set; }
        public string tplrShaBeforeCrash { get; set; }
    }

    private void TickP1Phase3()
    {
        var dp = Me.GetModPlayer<DoctrinePlayer>();
        Vector2 combatPos = _basePos + new Vector2(-120, 0);

        if (_step == "join_settle")
        {
            if (_stepTick == 5) MoveTo(combatPos);
            if (_stepTick < 50) return;

            if (!SyncBus.Exists("req_p1_phase3_snap"))
                SyncBus.Write("req_p1_phase3_snap", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p1_phase3_snap", out StepAck ack)) return;
            SyncBus.TryRead("p1_expected_after_crash", out P1CrashExpect exp);

            var cSnap = DoctrineSnap.Capture(Me);
            int enterXp = _enterWorldSnap?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            int srvXp = ack.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            int cliXp = cSnap.masteryXp[(int)LegionId.Salamanders];

            // Crucial proof: client booted from disk holding X1b (unsaved crash!), yet HostA cache recovered X2!
            bool loadedOldFromDisk = enterXp == exp.X1b;
            bool recoveredX2 = cliXp == exp.X2 && srvXp == exp.X2 && cSnap.totalXp == exp.X2 && ack.p1?.totalXp == exp.X2;
            bool selOk = cSnap.selectedLegion == (int)LegionId.Salamanders && ack.p1?.selectedLegion == (int)LegionId.Salamanders;
            bool maskOk = (cSnap.unlockedMask & 1u) != 0 && ((ack.p1?.unlockedMask ?? 0u) & 1u) != 0;

            Guard.RecordCheck("p1_phase3_unsaved_xp_recovered_no_double",
                loadedOldFromDisk && recoveredX2 && selOk && maskOk,
                $"diskEnterXp={enterXp} (expect X1b={exp.X1b}), recoveredClientXp={cliXp}, srvXp={srvXp} (expect X2={exp.X2}), sel={cSnap.selectedName}, mask=0x{cSnap.unlockedMask:X}");

            _p1X2 = exp.X2;
            SetStep("wait_cd_phase3_cast");
            return;
        }

        if (_step == "wait_cd_phase3_cast")
        {
            if (dp.CooldownTicks > 0)
            {
                if (_stepTick > 900) FailAndExit("Cooldown failed to expire in Phase 3");
                return;
            }
            MoveTo(combatPos);
            SyncBus.Write("req_p1_phase3_cast", new StepRequest { playerName = Me.name, originX = Me.Center.X, originY = _basePos.Y });
            SetStep("wait_phase3_cast_ack");
            return;
        }

        if (_step == "wait_phase3_cast_ack")
        {
            if (!SyncBus.Exists("ack_p1_phase3_cast")) return;
            MoveTo(combatPos);
            dp.RequestCastArt(combatPos + new Vector2(180, -16));
            SetStep("wait_phase3_settle");
            return;
        }

        if (_step == "wait_phase3_settle")
        {
            if (_stepTick < 40) return;
            if (!SyncBus.Exists("req_p1_phase3_done"))
                SyncBus.Write("req_p1_phase3_done", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_p1_phase3_done", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            _p1X3 = cSnap.masteryXp[(int)LegionId.Salamanders];
            int srvX3 = ack.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            bool ok = _p1X3 == _p1X2 + 10 && _p1X3 == srvX3 && dp.CooldownTicks > 400;
            Guard.RecordCheck("p1_phase3_cast_and_save_mid_cd", ok,
                $"X2={_p1X2}, clientX3={_p1X3}, srvX3={srvX3}, exitCd={dp.CooldownTicks}");

            SyncBus.Write("p1_expected_after_phase3", new
            {
                X3 = _p1X3,
                exitCd = dp.CooldownTicks,
                selected = (int)dp.SelectedLegion,
                mask = dp.UnlockedMask
            });
            SaveAndExit(true, "P1 Phase 3 recovered X2, earned X3, and saved mid-cooldown", new { X3 = _p1X3, exitCd = dp.CooldownTicks });
        }
    }

    // ==================== P1 Phase 4 (Fresh Server HostB, EMPTY RAM Cache!) ====================

    private sealed class P1Phase3Expect
    {
        public int X3 { get; set; }
        public int exitCd { get; set; }
        public int selected { get; set; }
        public uint mask { get; set; }
    }

    private void TickP1Phase4()
    {
        var dp = Me.GetModPlayer<DoctrinePlayer>();
        Vector2 standbyPos = _basePos + new Vector2(-280, 0);

        if (_step == "join_settle")
        {
            if (_stepTick == 5) MoveTo(standbyPos);
            if (_stepTick < 50) return;

            if (!SyncBus.Exists("req_hostb_p1_snap"))
                SyncBus.Write("req_hostb_p1_snap", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_hostb_p1_snap", out StepAck ack)) return;
            SyncBus.TryRead("p1_expected_after_phase3", out P1Phase3Expect exp);

            var cSnap = DoctrineSnap.Capture(Me);
            int cliXp = cSnap.masteryXp[(int)LegionId.Salamanders];
            int srvXp = ack.p1?.masteryXp[(int)LegionId.Salamanders] ?? -1;
            bool castBlocked = !dp.RequestCastArt(standbyPos + new Vector2(180, -16));
            bool ok = cSnap.selectedLegion == (int)LegionId.Salamanders
                && ack.p1?.selectedLegion == (int)LegionId.Salamanders
                && cliXp == exp.X3 && srvXp == exp.X3
                && cSnap.totalXp == exp.X3 && ack.p1?.totalXp == exp.X3
                && cSnap.masteryXp[(int)LegionId.DarkAngels] == 0
                && cSnap.cooldownTicks > 0 && (ack.p1?.cooldownTicks ?? 0) > 0 && castBlocked
                && (cSnap.unlockedMask & 1u) != 0 && ((ack.p1?.unlockedMask ?? 0u) & 1u) != 0;

            Guard.RecordCheck("p1_hostB_fresh_server_disk_persistence", ok,
                $"expectX3={exp.X3}, clientXp={cliXp}, srvXp={srvXp}, clientCd={cSnap.cooldownTicks}, srvCd={ack.p1?.cooldownTicks}, castBlocked={castBlocked}, clientSel={cSnap.selectedName}, srvSel={ack.p1?.selectedName}, clientMask=0x{cSnap.unlockedMask:X}, srvMask=0x{ack.p1?.unlockedMask:X}");

            // Replay duplicate RestoreState packet -> server MUST ignore (no double XP!)
            int[] fakeXp = new int[LegionCatalog.Count];
            fakeXp[(int)LegionId.Salamanders] = exp.X3 + 50;
            Reflect.CallStatic("FieldOrders", "SendLegionRestore",
                LegionId.Salamanders, dp.UnlockedMask, (ushort)0, fakeXp);
            SetStep("wait_replay_check");
            return;
        }

        if (_step == "wait_replay_check")
        {
            if (_stepTick < 35) return;
            if (!SyncBus.Exists("req_hostb_p1_after_replay"))
                SyncBus.Write("req_hostb_p1_after_replay", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_hostb_p1_after_replay", out StepAck ack)) return;
            SyncBus.TryRead("p1_expected_after_phase3", out P1Phase3Expect exp);

            var cSnap = DoctrineSnap.Capture(Me);
            bool replayBlocked = cSnap.masteryXp[(int)LegionId.Salamanders] == exp.X3
                && ack.p1?.masteryXp[(int)LegionId.Salamanders] == exp.X3
                && cSnap.cooldownTicks > 0;
            Guard.RecordCheck("p1_hostB_duplicate_restore_rejected", replayBlocked,
                $"expectX3={exp.X3}, clientXp={cSnap.masteryXp[(int)LegionId.Salamanders]}, srvXp={ack.p1?.masteryXp[(int)LegionId.Salamanders]}, cd={cSnap.cooldownTicks}");

            SyncBus.Write("req_hostb_p1_done", new { done = true });
            SaveAndExit(true, "P1 Phase 4 fresh-server persistence verified", new { X3 = exp.X3 });
        }
    }

    // ==================== P2 Phase 4 (Fresh Server HostB, Non-Starter DarkAngels ID 0 Persistence!) ====================

    private sealed class P2Phase1Expect
    {
        public int Y1 { get; set; }
        public int selected { get; set; }
        public uint mask { get; set; }
    }

    private void TickP2Phase4()
    {
        var dp = Me.GetModPlayer<DoctrinePlayer>();
        Vector2 combatPos = _basePos + new Vector2(460, 0);

        if (_step == "join_settle")
        {
            if (_stepTick == 5) MoveTo(combatPos);
            if (_stepTick < 50) return;

            if (!SyncBus.Exists("req_hostb_p2_snap"))
                SyncBus.Write("req_hostb_p2_snap", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_hostb_p2_snap", out StepAck ack)) return;
            SyncBus.TryRead("p2_expected_after_phase1", out P2Phase1Expect exp);

            var cSnap = DoctrineSnap.Capture(Me);
            int cliXp = cSnap.masteryXp[(int)LegionId.DarkAngels];
            int srvXp = ack.p2?.masteryXp[(int)LegionId.DarkAngels] ?? -1;
            bool ok = cSnap.selectedLegion == (int)LegionId.DarkAngels
                && ack.p2?.selectedLegion == (int)LegionId.DarkAngels
                && (cSnap.unlockedMask & 1u) != 0 && ((ack.p2?.unlockedMask ?? 0u) & 1u) != 0
                && cliXp == exp.Y1 && srvXp == exp.Y1
                && cSnap.totalXp == exp.Y1 && ack.p2?.totalXp == exp.Y1
                && cSnap.masteryXp[(int)LegionId.Salamanders] == 0;

            Guard.RecordCheck("p2_hostB_nonstarter_darkangels_persisted", ok && cSnap.cooldownTicks > 0 && (ack.p2?.cooldownTicks ?? 0) > 0,
                $"expectY1={exp.Y1}, clientXp={cliXp}, srvXp={srvXp}, clientCd={cSnap.cooldownTicks}, srvCd={ack.p2?.cooldownTicks}, clientSel={cSnap.selectedName}, srvSel={ack.p2?.selectedName}, clientMask=0x{cSnap.unlockedMask:X}, srvMask=0x{ack.p2?.unlockedMask:X}");

            _p2Y1 = exp.Y1;
            SetStep("wait_p2_hostb_cd");
            return;
        }

        if (_step == "wait_p2_hostb_cd")
        {
            if (dp.CooldownTicks > 0)
            {
                if (_stepTick > 900) FailAndExit("P2 cooldown failed to expire on HostB");
                return;
            }
            MoveTo(combatPos);
            SyncBus.Write("req_hostb_p2_cast", new StepRequest { playerName = Me.name, originX = Me.Center.X, originY = _basePos.Y });
            SetStep("wait_p2_hostb_cast_ack");
            return;
        }

        if (_step == "wait_p2_hostb_cast_ack")
        {
            if (!SyncBus.Exists("ack_hostb_p2_cast")) return;
            MoveTo(combatPos);
            dp.RequestCastArt(combatPos + new Vector2(300, -16));
            SetStep("wait_p2_hostb_settle");
            return;
        }

        if (_step == "wait_p2_hostb_settle")
        {
            if (_stepTick < 50) return;
            if (!SyncBus.Exists("req_hostb_p2_after_cast"))
                SyncBus.Write("req_hostb_p2_after_cast", new StepRequest { playerName = Me.name });
            if (!SyncBus.TryRead("ack_hostb_p2_after_cast", out StepAck ack)) return;

            var cSnap = DoctrineSnap.Capture(Me);
            _p2Y2 = cSnap.masteryXp[(int)LegionId.DarkAngels];
            int srvY2 = ack.p2?.masteryXp[(int)LegionId.DarkAngels] ?? -1;
            bool ok = _p2Y2 == _p2Y1 + 10 && _p2Y2 == srvY2;
            Guard.RecordCheck("p2_hostB_post_rejoin_cast_exact_delta", ok,
                $"Y1={_p2Y1}, clientY2={_p2Y2}, srvY2={srvY2}");

            SyncBus.Write("req_hostb_p2_done", new { done = true });
            SaveAndExit(true, "P2 Phase 4 fresh-server non-starter persistence verified", new { Y1 = _p2Y1, Y2 = _p2Y2 });
        }
    }

    private void SaveAndExit(bool passed, string reason, object extra = null)
    {
        if (_exiting) return;
        _exiting = true;
        Guard.WriteResult(passed, reason, extra);
        WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() => Main.instance.Exit()));
    }

    private void FailAndExit(string reason)
    {
        Guard.RecordCheck("timeout_or_fatal", false, reason);
        SaveAndExit(false, reason);
    }

    internal void ApplyControls(Player player)
    {
        if (!Active || player.whoAmI != Main.myPlayer || !_ctrlUse) return;
        var cursor = _aimWorld - Main.screenPosition;
        int mx = Math.Clamp((int)cursor.X, 4, Main.screenWidth - 5);
        int my = Math.Clamp((int)cursor.Y, 4, Main.screenHeight - 5);
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;
        player.controlUseItem = true;
        Main.mouseLeft = true;
    }

    internal void OnProjSpawn(Projectile p)
    {
        if (!Active || p.owner != Main.myPlayer || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        if (!p.ModProjectile.Name.StartsWith("Doctrine", StringComparison.Ordinal)) return;
        if (Guard.Role == "p1_phase1_2") _p1ProjCount++;
        else if (Guard.Role == "p2_phase1") _p2ProjCount++;
    }

    internal void OnProjHitNpc(Projectile p, NPC target, int damage)
    {
        if (!Active || p.owner != Main.myPlayer || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        if (!p.ModProjectile.Name.StartsWith("Doctrine", StringComparison.Ordinal)) return;
        if (Guard.Role == "p1_phase1_2")
        {
            if (_step == "wait_nonqual_settle") _p1NonQualHits++;
            else _p1HitCount++;
        }
        else if (Guard.Role == "p2_phase1")
        {
            _p2HitCount++;
        }
    }

    public override void ModifyScreenPosition()
    {
        if (Active && _worldReady && !Main.gameMenu)
            Main.screenPosition = (_basePos + new Vector2(40, -60)) - new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f);
    }
}

public sealed class MasteryPlayerHooks : ModPlayer
{
    public override void OnEnterWorld()
    {
        ClientLab.Current?.OnLocalEnterWorld(Player);
    }

    public override void SetControls()
    {
        ClientLab.Current?.ApplyControls(Player);
    }

    public override void PlayerDisconnect()
    {
        HostLab.Current?.OnServerPlayerDisconnect(Player);
    }
}

public sealed class MasteryProjHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        ClientLab.Current?.OnProjSpawn(projectile);
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ClientLab.Current?.OnProjHitNpc(projectile, target, damageDone);
    }
}

public sealed class MasteryNpcHooks : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (MasteryGuard.Instance?.IsHost == true)
            maxSpawns = 0;
    }

    public override bool PreAI(NPC npc)
    {
        if (MasteryGuard.Instance?.Active != true) return true;
        if (npc.ModNPC?.Name == "PlagueMarine" && npc.damage == 0)
        {
            npc.velocity = Vector2.Zero;
            npc.noGravity = true;
            npc.timeLeft = 600;
            npc.direction = npc.spriteDirection = -1;
            return false;
        }
        return true;
    }
}
