using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Players;

namespace WrathCheck;

// Local 2-player dedicated server + 2 clients live regression suite for v1.1.0.
// Host spawns authoritative shared targets & audits server sync state (PacketKind 80 Armor Dash,
// PacketKind 83 Legions Select/Cast, Walkers, Support, Combat Damage).
// P1 (Vanguard, Astartes) & P2 (VanguardB, Terminator) verify MP debug guards, network dash,
// network legion arts, arsenal, simultaneous walkers, and support.
public sealed class DuoLab : ModSystem
{
    internal static DuoLab Current;
    private static WrathGuard Guard => WrathGuard.Instance;
    private static Player Me => Main.LocalPlayer;

    private Vector2 _basePos;
    private int _tick, _joinedTick;
    private bool _worldReady, _equipped, _bothJoined, _exiting;
    private bool _hostSpawnedTargets;
    private readonly List<int> _hostTargetSlots = new();

    // Host telemetry
    private bool _hostSeenTwoPlayers, _hostSeenDamage;
    private bool _hostSeenP1Dash, _hostSeenP2Dash;
    private bool _hostSeenP1LegionSel, _hostSeenP2LegionSel, _hostSeenP1LegionCast, _hostSeenP2LegionCast;
    private bool _hostSeenDread, _hostSeenKnight, _hostSeenRefit;
    private bool _hostSeenInbound, _hostSeenRadio;
    private int _hostInitialHpSum, _hostMinHpSum = int.MaxValue;
    private int _hostDisconnectGrace;

    // Client telemetry
    private bool _clientDebugBlocked, _clientWrathBlocked, _clientLegionDebugBlocked, _clientZhOk;
    private bool _clientSawRemotePlayer, _clientJumpJetsOk;
    private bool _clientLocalDashOk, _clientLocalDashCd, _clientSawRemoteDash;
    private int _clientDashWakeProjs, _clientDashWakeHits;
    private bool _clientLegionSelOk, _clientLegionCdOk, _clientSawRemoteLegion;
    private int _clientLegionProjs, _clientLegionHits, _clientLegionDamage;
    private bool _clientLocalDreadOrKnight, _clientSawRemoteWalker;
    private bool _clientEjectedWithRefit, _clientSupportRadioOk, _clientSawInbound;
    private int _clientArsenalHits, _clientWalkerShots, _clientSupportShots;

    // Client controls
    private bool _ctrlUse, _ctrlRight, _ctrlJump, _ctrlMount, _ctrlAlt, _ctrlMoveRight;
    private Vector2 _aimWorld;

    internal bool Active => Guard?.IsDuo == true && !Guard.Done && !_exiting;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    public override void OnWorldLoad()
    {
        if (Guard?.IsDuo != true) return;
        Main.autoSave = false;
        _worldReady = true;
        _tick = 0;
        _joinedTick = 0;
        _bothJoined = false;
        _equipped = false;

        int bx = Main.spawnTileX;
        int by = Main.spawnTileY;
        _basePos = new Vector2(bx * 16 + 8, by * 16);

        if (Guard.IsDuoHost && Main.netMode == NetmodeID.Server)
        {
            Main.dayTime = true;
            Main.time = 36000;
            Main.raining = false;
            Main.rainTime = 0;
            for (int x = bx - 85; x <= bx + 85; x++)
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
            for (int x = bx - 82; x <= bx + 82; x++)
                WorldGen.SquareTileFrame(x, by);
            for (int dx = -16; dx <= 28; dx += 8)
                WorldGen.PlaceTile(bx + dx, by - 1, TileID.Torches, true, true);
            Guard.Log("duo_host_arena", new { bx, by, world = Main.worldName });
        }
    }

    public override void OnWorldUnload()
    {
        if (Guard?.IsDuoHost == true && !Guard.Done)
            FinalizeHost("Server world unload");
    }

    internal void OnServerPlayerDisconnect(int disconnectingWho)
    {
        if (Guard?.IsDuoHost != true || Guard.Done || !_hostSpawnedTargets) return;
        int remaining = Main.player.Count(p => p.active && p.whoAmI != disconnectingWho);
        Guard.Log("duo_host_player_disconnect", new { disconnectingWho, remaining });
        if (remaining == 0)
            FinalizeHost("All clients disconnected cleanly");
    }

    public override void PreUpdatePlayers()
    {
        if (!Active || !_worldReady) return;
        if (!Guard.IsDuoHost && Main.gameMenu) return;

        try
        {
            _tick++;
            if (Guard.IsDuoHost)
                TickHost();
            else
                TickClient();
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("duo_exception", false, ex.ToString());
            Guard.WriteResult(false, ex.ToString());
            if (!Main.dedServ) Main.instance.Exit();
        }
    }

    private void TickHost()
    {
        var activePlayers = Main.player.Where(p => p.active).ToArray();
        if (activePlayers.Length >= 2)
        {
            if (!_hostSeenTwoPlayers)
            {
                _hostSeenTwoPlayers = true;
                _joinedTick = _tick;
                Guard.Log("duo_host_both_joined", new { players = activePlayers.Select(p => new { p.whoAmI, p.name }).ToArray() });
            }
        }

        if (_hostSeenTwoPlayers && !_hostSpawnedTargets && _tick >= _joinedTick + 30)
        {
            _hostSpawnedTargets = true;
            _hostInitialHpSum = 0;
            int type = Reflect.NpcType("PlagueMarine");
            foreach (int dx in new[] { 150, 220, 290 })
            {
                int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)_basePos.X + dx, (int)_basePos.Y, type);
                if (slot < Main.maxNPCs)
                {
                    var n = Main.npc[slot];
                    n.Bottom = _basePos + new Vector2(dx, 0);
                    n.life = n.lifeMax = 35000;
                    n.damage = n.defDamage = 0;
                    n.knockBackResist = 0f;
                    n.velocity = Vector2.Zero;
                    n.netUpdate = true;
                    _hostTargetSlots.Add(slot);
                    _hostInitialHpSum += n.life;
                }
            }
            _hostMinHpSum = _hostInitialHpSum;
            Guard.Log("duo_host_targets", new { count = _hostTargetSlots.Count, hpSum = _hostInitialHpSum });
        }

        if (_hostSpawnedTargets)
        {
            int curHp = _hostTargetSlots.Where(i => Main.npc[i].active).Sum(i => Main.npc[i].life);
            if (curHp < _hostMinHpSum) _hostMinHpSum = curHp;
            if (_hostMinHpSum < _hostInitialHpSum) _hostSeenDamage = true;

            foreach (var p in activePlayers)
            {
                bool isP1 = p.name == "Vanguard";
                var pa = p.GetModPlayer<PowerArmor>();
                if (pa.IsDashing)
                {
                    if (isP1) _hostSeenP1Dash = true;
                    else _hostSeenP2Dash = true;
                }

                var dp = p.GetModPlayer<DoctrinePlayer>();
                int dpActive = Reflect.Get<int>(dp, "ActiveTicks");
                if (isP1)
                {
                    if (dp.SelectedLegion == LegionId.SpaceWolves) _hostSeenP1LegionSel = true;
                    if (dp.CooldownTicks > 0 || dpActive > 0) _hostSeenP1LegionCast = true;
                }
                else
                {
                    if (dp.SelectedLegion == LegionId.Salamanders) _hostSeenP2LegionSel = true;
                    if (dp.CooldownTicks > 0 || dpActive > 0) _hostSeenP2LegionCast = true;
                }

                var wp = Reflect.GetModPlayerByName(p, "WalkerPilot");
                string model = Reflect.GetMember(wp, "Model")?.ToString() ?? "None";
                int refit = Reflect.Get<int>(wp, "Refit");
                int radio = Reflect.Get<int>(wp, "RadioDelay");
                if (model == "Dreadnought") _hostSeenDread = true;
                if (model == "Knight") _hostSeenKnight = true;
                if (refit > 0) _hostSeenRefit = true;
                if (radio > 0) _hostSeenRadio = true;
            }

            if (Main.projectile.Any(pr => pr.active && pr.ModProjectile?.Name == "Inbound"))
                _hostSeenInbound = true;

            if (_tick % 120 == 0)
            {
                Guard.Log("duo_host_state", new
                {
                    players = activePlayers.Length,
                    hpSum = curHp,
                    dash = new { p1 = _hostSeenP1Dash, p2 = _hostSeenP2Dash },
                    legion = new { p1Sel = _hostSeenP1LegionSel, p2Sel = _hostSeenP2LegionSel, p1Cast = _hostSeenP1LegionCast, p2Cast = _hostSeenP2LegionCast },
                    dread = _hostSeenDread,
                    knight = _hostSeenKnight,
                    refit = _hostSeenRefit,
                    inbound = _hostSeenInbound,
                    radio = _hostSeenRadio
                });
            }

            if (activePlayers.Length == 0)
            {
                if (++_hostDisconnectGrace >= 45)
                {
                    FinalizeHost("All clients disconnected cleanly");
                    return;
                }
            }
            else
            {
                _hostDisconnectGrace = 0;
            }
        }

        if (_tick > 7200)
            FinalizeHost("Host safety timeout reached");
    }

    private void FinalizeHost(string reason)
    {
        Guard.RecordCheck("duo_host_players_joined", _hostSeenTwoPlayers, "Server observed both clients active");
        Guard.RecordCheck("duo_host_combat_damage", _hostSeenDamage,
            $"initialHp={_hostInitialHpSum}, minHp={_hostMinHpSum}, dealt={_hostInitialHpSum - _hostMinHpSum}");
        Guard.RecordCheck("duo_host_armor_dash_pkt80", _hostSeenP1Dash && _hostSeenP2Dash,
            $"p1Dash={_hostSeenP1Dash}, p2Dash={_hostSeenP2Dash}");
        Guard.RecordCheck("duo_host_legions_net_pkt83", _hostSeenP1LegionSel && _hostSeenP2LegionSel && _hostSeenP1LegionCast && _hostSeenP2LegionCast,
            $"p1Sel={_hostSeenP1LegionSel}, p2Sel={_hostSeenP2LegionSel}, p1Cast={_hostSeenP1LegionCast}, p2Cast={_hostSeenP2LegionCast}");
        Guard.RecordCheck("duo_host_walkers_sync", _hostSeenDread && _hostSeenKnight && _hostSeenRefit,
            $"dread={_hostSeenDread}, knight={_hostSeenKnight}, refit={_hostSeenRefit}");
        Guard.RecordCheck("duo_host_support_sync", _hostSeenInbound && _hostSeenRadio,
            $"inbound={_hostSeenInbound}, radioDelay={_hostSeenRadio}");
        Guard.WriteResult(true, reason, new { ticks = _tick });
    }

    private void EquipClient()
    {
        _equipped = true;
        bool p1 = Guard.IsDuoP1;
        Me.ConsumedLifeCrystals = 15;
        Me.ConsumedManaCrystals = 9;
        Me.statLife = Me.statLifeMax = 400;
        Me.statMana = Me.statManaMax = 200;

        string armor = p1 ? "Astartes" : "Terminator";
        Me.armor[0] = new Item(Reflect.ItemType(armor + "Helmet"));
        Me.armor[1] = new Item(Reflect.ItemType(armor + "Breastplate"));
        Me.armor[2] = new Item(Reflect.ItemType(armor + "Greaves"));

        if (p1)
        {
            Me.inventory[0] = new Item(Reflect.ItemType("Chainsword"));
            Me.inventory[1] = new Item(Reflect.ItemType("Bolter"));
            Me.inventory[2] = new Item(Reflect.ItemType("DreadnoughtCore"));
            Me.inventory[3] = new Item(Reflect.ItemType("OrbitalTargeter"));
            Me.inventory[54] = new Item(Reflect.ItemType("BoltRound"), 300);
        }
        else
        {
            Me.inventory[0] = new Item(Reflect.ItemType("ThunderHammer"));
            Me.inventory[1] = new Item(Reflect.ItemType("Bolter"));
            Me.inventory[2] = new Item(Reflect.ItemType("KnightCore"));
            Me.inventory[3] = new Item(Reflect.ItemType("AirstrikePod"));
            Me.inventory[54] = new Item(Reflect.ItemType("BoltRound"), 300);
        }

        Me.selectedItem = 0;
        Me.Bottom = _basePos + new Vector2(p1 ? -90 : -15, 0);
        Me.fallStart = (int)(_basePos.Y / 16);
        Me.velocity = Vector2.Zero;
        Me.ChangeDir(1);

        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        for (int i = 0; i < 6; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: i);
        NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: 54);
        for (int i = 0; i < 3; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: PlayerItemSlotID.Armor0 + i);

        // Verify ALL single-player debug surfaces are strictly blocked in multiplayer
        var dbg = Reflect.GetModSystemByName("DebugPanelSystem");
        Reflect.Call(dbg, "Toggle");
        bool afterToggle = Reflect.Get<bool>(dbg, "Open");
        Reflect.Call(dbg, "OpenWrath");
        bool afterWrath = Reflect.Get<bool>(dbg, "Open");
        _clientDebugBlocked = !afterToggle && !afterWrath;

        bool canUseWrath = (bool)Reflect.CallStatic("WrathAccess", "CanUse", Me);
        bool issueWrath = (bool)Reflect.CallStatic("WrathAccess", "IssueLoadout", Me);
        _clientWrathBlocked = !canUseWrath && !issueWrath;

        bool unlockRes = LegionDebugApi.UnlockAll(Me, true);
        bool cdRes = LegionDebugApi.ResetCooldown(Me);
        bool rankRes = LegionDebugApi.SetRank(Me, LegionId.Ultramarines, 3);
        _clientLegionDebugBlocked = !unlockRes && !cdRes && !rankRes;

        string lang = Language.ActiveCulture.Name;
        string bolterName = Language.GetTextValue("Mods.Warhammer40kMod.Items.Bolter.DisplayName");
        bool hasCjk = bolterName.Any(c => c >= '\u4e00' && c <= '\u9fff');
        _clientZhOk = lang == Guard.ExpectedLang && !bolterName.StartsWith("Mods.") &&
                      (lang != "zh-Hans" || hasCjk);

        Guard.Log("duo_client_equipped", new
        {
            p1,
            whoAmI = Me.whoAmI,
            lang,
            bolterName,
            debugBlocked = _clientDebugBlocked,
            wrathBlocked = _clientWrathBlocked,
            legionDebugBlocked = _clientLegionDebugBlocked
        });
    }

    private void TickClient()
    {
        if (!Me.active) return;
        Main.hasFocus = true;
        Me.immune = true;
        Me.immuneTime = 4;
        Me.immuneNoBlink = true;

        if (!_equipped && _tick >= 15)
            EquipClient();
        if (!_equipped) return;

        int activeCount = Main.player.Count(p => p.active);
        if (!_bothJoined)
        {
            if (activeCount >= 2)
            {
                _bothJoined = true;
                _clientSawRemotePlayer = true;
                _joinedTick = _tick;
                Guard.Log("duo_client_both_ready", new { activeCount, whoAmI = Me.whoAmI });
            }
            else if (_tick > 1800)
            {
                FinishClient(false, "Timed out waiting for second player");
            }
            return;
        }

        int t = _tick - _joinedTick;
        bool p1 = Guard.IsDuoP1;
        var pa = Me.GetModPlayer<PowerArmor>();
        var dp = Me.GetModPlayer<DoctrinePlayer>();
        var wp = Reflect.GetModPlayerByName(Me, "WalkerPilot");
        string myModel = Reflect.GetMember(wp, "Model")?.ToString() ?? "None";
        int myRefit = Reflect.Get<int>(wp, "Refit");
        int myRadio = Reflect.Get<int>(wp, "RadioDelay");

        LegionId myTargetLegion = p1 ? LegionId.SpaceWolves : LegionId.Salamanders;
        LegionId remoteTargetLegion = p1 ? LegionId.Salamanders : LegionId.SpaceWolves;

        if (pa.IsDashing) _clientLocalDashOk = true;
        if (pa.DashCooldown > 0) _clientLocalDashCd = true;
        if (dp.SelectedLegion == myTargetLegion) _clientLegionSelOk = true;
        if (dp.CooldownTicks > 0) _clientLegionCdOk = true;

        // Track remote player's synced state (Dash Pkt80, Legions Pkt83, Walkers)
        foreach (var other in Main.player)
        {
            if (!other.active || other.whoAmI == Me.whoAmI) continue;
            var opa = other.GetModPlayer<PowerArmor>();
            if (opa.IsDashing) _clientSawRemoteDash = true;

            var odp = other.GetModPlayer<DoctrinePlayer>();
            int odpActive = Reflect.Get<int>(odp, "ActiveTicks");
            if (odp.SelectedLegion == remoteTargetLegion && (odp.CooldownTicks > 0 || odpActive > 0))
                _clientSawRemoteLegion = true;

            var owp = Reflect.GetModPlayerByName(other, "WalkerPilot");
            string oModel = Reflect.GetMember(owp, "Model")?.ToString() ?? "None";
            if ((p1 && oModel == "Knight") || (!p1 && oModel == "Dreadnought"))
                _clientSawRemoteWalker = true;
        }
        if (Main.projectile.Any(pr => pr.active && pr.ModProjectile?.Name == "Inbound"))
            _clientSawInbound = true;

        _ctrlUse = _ctrlRight = _ctrlJump = _ctrlMount = _ctrlAlt = _ctrlMoveRight = false;
        _aimWorld = _basePos + new Vector2(180, -24);

        // --- Phase A (t 40..195): JumpJets + PacketKind 80 Thruster Dash ---
        if (t >= 45 && t <= 54 && p1) _ctrlJump = true;
        if (t >= 59 && t <= 78 && p1)
        {
            _ctrlJump = true;
            if (Me.GetJumpState<JumpJets>().Active) _clientJumpJetsOk = true;
        }
        if (t == 66 && p1) Guard.RequestStill("duo_p1_armor_pack");

        // P1 Astartes directional dash at t 111..113 (hits target at dx=150)
        if (p1 && t == 100)
        {
            Me.Bottom = _basePos + new Vector2(50, 0);
            Me.velocity = Vector2.Zero;
            Me.ChangeDir(1);
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (p1 && (t == 111 || t == 113)) _ctrlMoveRight = true;
        if (p1 && t == 117) Guard.RequestStill("duo_p1_dash_pkt80");

        // P2 Terminator directional dash at t 146..148 (hits target at dx=150)
        if (!p1 && t == 135)
        {
            Me.Bottom = _basePos + new Vector2(55, 0);
            Me.velocity = Vector2.Zero;
            Me.ChangeDir(1);
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (!p1 && (t == 146 || t == 148)) _ctrlMoveRight = true;
        if (!p1 && t == 152) Guard.RequestStill("duo_p2_dash_pkt80");

        // --- Phase B (t 200..315): PacketKind 83 Legions Select & Art Cast ---
        if (t == 205)
        {
            dp.RequestSelectLegion(myTargetLegion);
            Guard.Log("duo_legion_select_req", new { p1, legion = myTargetLegion.ToString() });
        }
        if (t == 224)
        {
            Me.Bottom = _basePos + new Vector2(p1 ? 15 : 25, 0);
            Me.velocity = Vector2.Zero;
            Me.ChangeDir(1);
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (p1 && t == 232)
        {
            bool sent = dp.RequestCastArt(_basePos + new Vector2(180, -16));
            Guard.Log("duo_legion_cast_req", new { p1 = true, sent, legion = dp.SelectedLegion.ToString() });
        }
        if (!p1 && t == 250)
        {
            bool sent = dp.RequestCastArt(_basePos + new Vector2(190, -16));
            Guard.Log("duo_legion_cast_req", new { p1 = false, sent, legion = dp.SelectedLegion.ToString() });
        }
        if (p1 && t == 244) Guard.RequestStill("duo_p1_legion_pkt83");
        if (!p1 && t == 264) Guard.RequestStill("duo_p2_legion_pkt83");

        // --- Phase C (t 325..435): Arsenal sync (P1 Bolter, P2 ThunderHammer) ---
        if (t == 325)
        {
            Me.Bottom = _basePos + new Vector2(p1 ? -60 : 70, 0);
            Me.velocity = Vector2.Zero;
            Me.selectedItem = p1 ? 1 : 0; // P1 Bolter, P2 ThunderHammer
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (t >= 340 && t <= 415)
        {
            _aimWorld = _basePos + new Vector2(165, -24);
            _ctrlUse = true;
            if (!p1 && t == 360) _ctrlUse = false; // Release ThunderHammer charge!
            if (t == 370 && p1) Guard.RequestStill("duo_p1_arsenal");
        }

        // --- Phase D (t 445..725): Simultaneous Walkers (P1 Dreadnought, P2 Knight) ---
        if (t == 445)
        {
            Me.Bottom = _basePos + new Vector2(p1 ? -95 : -10, 0);
            Me.velocity = Vector2.Zero;
            Me.selectedItem = 2; // DreadnoughtCore / KnightCore
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (t is 455 or 456) _ctrlUse = true;
        if ((p1 && myModel == "Dreadnought") || (!p1 && myModel == "Knight"))
            _clientLocalDreadOrKnight = true;

        if (t >= 540 && t <= 610)
        {
            _aimWorld = _basePos + new Vector2(200, -30);
            _ctrlUse = true;
            if (t == 575) Guard.RequestStill(p1 ? "duo_p1_walkers" : "duo_p2_walkers");
        }
        if (t is >= 620 and <= 624)
        {
            _aimWorld = _basePos + new Vector2(200, -30);
            _ctrlRight = true;
        }
        if (t is 680 or 681) _ctrlMount = true; // Eject
        if (t >= 700 && t <= 720 && myModel == "None" && myRefit > 0)
            _clientEjectedWithRefit = true;

        // --- Phase E (t 735..1015): Simultaneous Support (P1 Orbital 2-step, P2 Airstrike) ---
        if (t == 735)
        {
            Me.Bottom = _basePos + new Vector2(p1 ? -140 : -70, 0);
            Me.velocity = Vector2.Zero;
            Me.selectedItem = 3; // OrbitalTargeter / AirstrikePod
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (t is 750 or 751)
        {
            _aimWorld = _basePos + new Vector2(p1 ? 210 : 180, -4);
            _ctrlUse = true;
        }
        if (p1 && (t is 790 or 791))
        {
            _aimWorld = _basePos + new Vector2(210, -4);
            _ctrlUse = true; // Confirm Orbital strike
        }
        if (myRadio > 0) _clientSupportRadioOk = true;
        if (t == 915) Guard.RequestStill(p1 ? "duo_p1_support" : "duo_p2_support");

        if (t == 1045)
        {
            FinishClient(true, "Multiplayer Emperor’s Wrath client regression finished");
        }
    }

    private void FinishClient(bool passed, string reason)
    {
        if (_exiting) return;
        _exiting = true;
        bool p1 = Guard.IsDuoP1;
        Guard.RecordCheck("duo_client_lang_and_mp_guard",
            _clientZhOk && _clientDebugBlocked && _clientWrathBlocked && _clientLegionDebugBlocked && _clientSawRemotePlayer,
            $"lang={Language.ActiveCulture.Name}, zhOk={_clientZhOk}, dbgBlocked={_clientDebugBlocked}, wrathBlocked={_clientWrathBlocked}, legionDbgBlocked={_clientLegionDebugBlocked}, sawRemote={_clientSawRemotePlayer}");
        if (p1)
            Guard.RecordCheck("duo_p1_jumppack", _clientJumpJetsOk, $"jumpJetsObserved={_clientJumpJetsOk}");
        Guard.RecordCheck("duo_client_armor_dash_pkt80",
            _clientLocalDashOk && _clientLocalDashCd && _clientDashWakeProjs > 0 && _clientDashWakeHits > 0 && _clientSawRemoteDash,
            $"localDash={_clientLocalDashOk}, cd={_clientLocalDashCd}, wakeProjs={_clientDashWakeProjs}, wakeHits={_clientDashWakeHits}, sawRemoteDash={_clientSawRemoteDash}");
        Guard.RecordCheck("duo_client_legions_net_pkt83",
            _clientLegionSelOk && _clientLegionCdOk && _clientLegionProjs > 0 && _clientLegionHits > 0 && _clientLegionDamage > 0 && _clientSawRemoteLegion,
            $"selOk={_clientLegionSelOk}, cdOk={_clientLegionCdOk}, projs={_clientLegionProjs}, hits={_clientLegionHits}, dmg={_clientLegionDamage}, sawRemoteLegion={_clientSawRemoteLegion}");
        Guard.RecordCheck("duo_client_arsenal", _clientArsenalHits > 0, $"arsenalHits={_clientArsenalHits}");
        Guard.RecordCheck("duo_client_walkers_sync", _clientLocalDreadOrKnight && _clientSawRemoteWalker && _clientWalkerShots > 0 && _clientEjectedWithRefit,
            $"localWalker={_clientLocalDreadOrKnight}, sawRemoteWalker={_clientSawRemoteWalker}, walkerShots={_clientWalkerShots}, ejectedRefit={_clientEjectedWithRefit}");
        Guard.RecordCheck("duo_client_support_sync", _clientSupportRadioOk && _clientSawInbound && _clientSupportShots > 0,
            $"radioOk={_clientSupportRadioOk}, sawInbound={_clientSawInbound}, supportShots={_clientSupportShots}");
        Guard.WriteResult(passed, reason, new { ticks = _tick, whoAmI = Me.whoAmI });
        WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() => Main.instance.Exit()));
    }

    internal void ApplyControls(Player player)
    {
        if (!Active || Guard.IsDuoHost || player.whoAmI != Main.myPlayer || !_bothJoined) return;
        var cursor = _aimWorld - Main.screenPosition;
        int mx = Math.Clamp((int)cursor.X, 4, Main.screenWidth - 5);
        int my = Math.Clamp((int)cursor.Y, 4, Main.screenHeight - 5);
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;
        player.controlUseItem = _ctrlUse;
        player.controlUseTile = _ctrlRight;
        Main.mouseLeft = _ctrlUse;
        Main.mouseRight = _ctrlRight;
        player.controlJump = _ctrlJump;
        player.controlMount = _ctrlMount;
        player.controlRight = _ctrlMoveRight;
        if (_ctrlAlt && _ctrlUse && player.itemAnimation == 0) player.altFunctionUse = 1;
        if (!_ctrlUse) player.releaseUseItem = true;
        if (!_ctrlRight) Main.mouseRightRelease = true;
    }

    internal void OnProjSpawn(Projectile p)
    {
        if (!Active || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;
        if (!Guard.IsDuoHost && p.owner == Main.myPlayer)
        {
            int t = _tick - _joinedTick;
            if (name == "ThrusterDashWake") _clientDashWakeProjs++;
            if (name.StartsWith("Doctrine", StringComparison.Ordinal)) _clientLegionProjs++;
            if (name is "CannonShell" or "SupportRocket" or "SeismicWave" or "SupportPulse")
            {
                if (t >= 445 && t < 725) _clientWalkerShots++;
                if (t >= 735) _clientSupportShots++;
            }
        }
    }

    internal void OnProjHitNpc(Projectile p, NPC target, int damage)
    {
        if (!Active || Guard.IsDuoHost || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;
        int t = _tick - _joinedTick;
        if (name == "ThrusterDashWake" && p.owner == Main.myPlayer) _clientDashWakeHits++;
        if (name.StartsWith("Doctrine", StringComparison.Ordinal) && p.owner == Main.myPlayer)
        {
            _clientLegionHits++;
            _clientLegionDamage += damage;
        }
        if (t >= 325 && t < 445 && p.owner == Main.myPlayer) _clientArsenalHits++;
    }

    internal void OnMeleeHitNpc(Item item, NPC target, int damage)
    {
        if (!Active || Guard.IsDuoHost || item.ModItem?.Mod.Name != "Warhammer40kMod") return;
        int t = _tick - _joinedTick;
        if (t >= 325 && t < 445) _clientArsenalHits++;
    }

    internal bool IsPinnedDuoTarget(NPC npc)
    {
        if (!Active) return false;
        return npc.ModNPC?.Name == "PlagueMarine" && npc.lifeMax >= 20000;
    }

    public override void ModifyScreenPosition()
    {
        if (Active && !Guard.IsDuoHost && _bothJoined)
            Main.screenPosition = (_basePos + new Vector2(60, -90)) - new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if (Active && !Guard.IsDuoHost) matrix.Zoom = Vector2.One;
    }
}

public sealed class WrathPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        SingleLab.Current?.ApplyControls(Player);
        DuoLab.Current?.ApplyControls(Player);
        SingleLab.Current?.LogInputLifecycle("setcontrols", Player);
    }

    public override void PostUpdateEquips()
    {
        SingleLab.Current?.LogInputLifecycle("postequips", Player);
    }

    public override void PreUpdateMovement()
    {
        SingleLab.Current?.LogInputLifecycle("premove", Player);
    }

    public override void PlayerDisconnect()
    {
        DuoLab.Current?.OnServerPlayerDisconnect(Player.whoAmI);
    }
}

public sealed class WrathProjHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        SingleLab.Current?.OnProjSpawn(projectile);
        DuoLab.Current?.OnProjSpawn(projectile);
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        SingleLab.Current?.OnProjHitNpc(projectile, target, damageDone);
        DuoLab.Current?.OnProjHitNpc(projectile, target, damageDone);
    }
}

public sealed class WrathNpcHooks : GlobalNPC
{
    public override bool PreAI(NPC npc)
    {
        if (SingleLab.Current?.IsPinnedTarget(npc) == true || DuoLab.Current?.IsPinnedDuoTarget(npc) == true)
        {
            npc.velocity = Vector2.Zero;
            npc.noGravity = true;
            npc.timeLeft = 600;
            npc.direction = npc.spriteDirection = -1;
            return false;
        }
        return true;
    }

    public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        SingleLab.Current?.OnMeleeHitNpc(item, npc, damageDone);
        DuoLab.Current?.OnMeleeHitNpc(item, npc, damageDone);
    }
}
