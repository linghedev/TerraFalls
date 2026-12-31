using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Trophies;

namespace OathCheck;

// Local 2-player dedicated server + 2 clients sync suite for Three Fronts B enhancements:
// 1) MP guards (trial/debug APIs strictly blocked in MP)
// 2) Power Armor Counterplay PacketKind 91 sync (Evade + Parry observed on Host & remote peer)
// 3) Legion Oaths PacketKind 92 sync (P1 SpaceWolves real kills -> server advances & syncs back to P1)
// 4) Three Fronts Trophies native projectile & damage sync (VigilPrism, BroodMortar, OathGlaive)
public sealed class DuoOathLab : ModSystem
{
    internal static DuoOathLab Current;
    private static OathGuard Guard => OathGuard.Instance;
    private static Player Me => Main.LocalPlayer;

    private Vector2 _basePos;
    private int _tick, _joinedTick;
    private bool _worldReady, _equipped, _bothJoined, _exiting;
    private bool _hostSpawnedTargets;
    private readonly List<int> _hostHeavyTargetSlots = new();
    private readonly List<int> _hostOathMobSlots = new();

    // Host telemetry
    private bool _hostSeenTwoPlayers, _hostSeenDamage;
    private bool _hostSeenP1Evade, _hostSeenP2Evade, _hostSeenP1Parry, _hostSeenP2Parry;
    private bool _hostSeenP1OathProgress;
    private int _hostMaxP1OathProgress;
    private bool _hostSeenVigilProj, _hostSeenBroodProj, _hostSeenGlaiveProj;
    private int _hostInitialHpSum, _hostMinHpSum = int.MaxValue;
    private int _hostDisconnectGrace;

    // Client telemetry
    private bool _clientSawRemotePlayer, _clientMpDebugBlocked;
    private bool _clientLocalEvadeOk, _clientLocalParryOk, _clientSawRemoteCounterplay;
    private bool _clientOathProgressSynced;
    private int _clientMaxOathProgress;
    private int _clientTrophyProjs, _clientTrophyHits, _clientTrophyDamage;
    private bool _clientSawRemoteTrophyProj;

    // Client controls
    private bool _ctrlUse, _ctrlRight, _ctrlAlt;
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

            Guard.RecordPreset("duo_host_arena",
                "Flattened isolated multiplayer spawn arena inside obj/oathcheck-* server save",
                new { bx, by, world = Main.worldName });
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
        if (activePlayers.Length >= 2 && !_hostSeenTwoPlayers)
        {
            _hostSeenTwoPlayers = true;
            _joinedTick = _tick;
            Guard.Log("duo_host_both_joined", new { players = activePlayers.Select(p => new { p.whoAmI, p.name }).ToArray() });
        }

        if (_hostSeenTwoPlayers && !_hostSpawnedTargets && _tick >= _joinedTick + 30)
        {
            _hostSpawnedTargets = true;
            _hostInitialHpSum = 0;
            int type = Reflect.NpcType("PlagueMarine");

            // Authoritative high-HP targets for Trophy weapons sync
            foreach (int dx in new[] { 160, 230 })
            {
                int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)_basePos.X + dx, (int)_basePos.Y, type);
                if (slot < Main.maxNPCs)
                {
                    var n = Main.npc[slot];
                    n.Bottom = _basePos + new Vector2(dx, 0);
                    n.life = n.lifeMax = 35000;
                    n.defense = n.defDefense = 14;
                    n.damage = n.defDamage = 0;
                    n.knockBackResist = 0f;
                    n.velocity = Vector2.Zero;
                    n.netUpdate = true;
                    _hostHeavyTargetSlots.Add(slot);
                    _hostInitialHpSum += n.life;
                }
            }

            // Killable non-test-tag oath mobs for P1 SpaceWolves PacketKind 92 authoritative progression
            foreach (int dx in new[] { 70, 82, 94 })
            {
                int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)_basePos.X + dx, (int)_basePos.Y, type);
                if (slot < Main.maxNPCs)
                {
                    var n = Main.npc[slot];
                    n.Bottom = _basePos + new Vector2(dx, 0);
                    n.life = n.lifeMax = 60;
                    n.defense = n.defDefense = 8;
                    n.damage = n.defDamage = 0;
                    n.knockBackResist = 0f;
                    n.velocity = Vector2.Zero;
                    n.netUpdate = true;
                    _hostOathMobSlots.Add(slot);
                }
            }

            _hostMinHpSum = _hostInitialHpSum;
            Guard.RecordPreset("duo_host_targets",
                "Spawned shared high-HP Trophy targets (35000 HP) and killable Oath targets (60 HP, non-test-tag) on isolated server",
                new { heavyCount = _hostHeavyTargetSlots.Count, oathMobCount = _hostOathMobSlots.Count });
        }

        if (_hostSpawnedTargets)
        {
            int curHp = _hostHeavyTargetSlots.Where(i => Main.npc[i].active).Sum(i => Main.npc[i].life);
            if (curHp < _hostMinHpSum) _hostMinHpSum = curHp;
            if (_hostMinHpSum < _hostInitialHpSum) _hostSeenDamage = true;

            foreach (var p in activePlayers)
            {
                bool isP1 = p.name == "Vanguard";
                var cp = p.GetModPlayer<CounterplayPlayer>();
                if (cp.IsEvading)
                {
                    if (isP1) _hostSeenP1Evade = true;
                    else _hostSeenP2Evade = true;
                }
                if (cp.IsParryActive || cp.IsParryWhiffRecovering)
                {
                    if (isP1) _hostSeenP1Parry = true;
                    else _hostSeenP2Parry = true;
                }

                if (isP1)
                {
                    var op = p.GetModPlayer<OathPlayer>();
                    int prog = op.Progress(LegionId.SpaceWolves);
                    if (prog > _hostMaxP1OathProgress) _hostMaxP1OathProgress = prog;
                    if (prog > 0) _hostSeenP1OathProgress = true;
                }
            }

            foreach (var pr in Main.ActiveProjectiles)
            {
                if (pr.ModProjectile is VigilMirrorProj or VigilBeamProj) _hostSeenVigilProj = true;
                else if (pr.ModProjectile is BroodPodProj or BroodBlastProj or BroodGlobProj) _hostSeenBroodProj = true;
                else if (pr.ModProjectile is OathGlaiveThrowProj or OathGlaiveSwingProj or OathWaveProj) _hostSeenGlaiveProj = true;
            }

            if (_tick % 120 == 0)
            {
                Guard.Log("duo_host_state", new
                {
                    players = activePlayers.Length,
                    hpSum = curHp,
                    counterplay = new { p1Evade = _hostSeenP1Evade, p2Evade = _hostSeenP2Evade, p1Parry = _hostSeenP1Parry, p2Parry = _hostSeenP2Parry },
                    p1OathProgress = _hostMaxP1OathProgress,
                    trophies = new { vigil = _hostSeenVigilProj, brood = _hostSeenBroodProj, glaive = _hostSeenGlaiveProj }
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

        if (_tick > 6000)
            FinalizeHost("Host safety timeout reached");
    }

    private void FinalizeHost(string reason)
    {
        Guard.RecordCheck("duo_host_players_joined", _hostSeenTwoPlayers, "Server observed both P1 and P2 active");
        Guard.RecordCheck("duo_host_counterplay_pkt91",
            _hostSeenP1Evade && _hostSeenP2Evade && _hostSeenP1Parry && _hostSeenP2Parry,
            $"p1Evade={_hostSeenP1Evade}, p2Evade={_hostSeenP2Evade}, p1Parry={_hostSeenP1Parry}, p2Parry={_hostSeenP2Parry} (requires FieldOrders PacketKind 91)");
        Guard.RecordCheck("duo_host_oaths_pkt92",
            _hostSeenP1OathProgress && _hostMaxP1OathProgress >= 1,
            $"p1SpaceWolvesProgress={_hostMaxP1OathProgress} (requires FieldOrders PacketKind 92)");
        Guard.RecordCheck("duo_host_trophies_and_damage_sync",
            _hostSeenDamage && _hostSeenVigilProj && _hostSeenBroodProj && _hostSeenGlaiveProj,
            $"dealt={_hostInitialHpSum - _hostMinHpSum}, vigil={_hostSeenVigilProj}, brood={_hostSeenBroodProj}, glaive={_hostSeenGlaiveProj}");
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
            Me.inventory[1] = new Item(Reflect.ItemType("VigilPrism"));
            Me.inventory[2] = new Item(Reflect.ItemType("OathGlaive"));
        }
        else
        {
            Me.inventory[0] = new Item(Reflect.ItemType("BroodMortar"));
            Me.inventory[1] = new Item(Reflect.ItemType("OathGlaive"));
        }

        Me.selectedItem = 0;
        Me.Bottom = _basePos + new Vector2(p1 ? 26 : -50, 0);
        Me.fallStart = (int)(_basePos.Y / 16f);
        Me.velocity = Vector2.Zero;
        Me.ChangeDir(1);

        NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        for (int i = 0; i < 4; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: i);
        for (int i = 0; i < 3; i++)
            NetMessage.SendData(MessageID.SyncEquipment, number: Me.whoAmI, number2: PlayerItemSlotID.Armor0 + i);

        // Verify Trial/Debug APIs are strictly blocked in Multiplayer
        bool unlockRes = LegionDebugApi.UnlockAll(Me, true);
        var dbg = Reflect.GetModSystemByName("DebugPanelSystem");
        Reflect.Call(dbg, "Toggle");
        bool dbgOpen = Reflect.Get<bool>(dbg, "Open");
        _clientMpDebugBlocked = !unlockRes && !dbgOpen;

        Guard.RecordPreset(p1 ? "duo_p1_loadout" : "duo_p2_loadout",
            "Equipped isolated MP character with Power Armor and Trophy weapons for sync test",
            new { role = p1 ? "P1" : "P2", armor, whoAmI = Me.whoAmI });
    }

    private void TickClient()
    {
        if (!Me.active) return;
        Main.hasFocus = true;
        Me.immune = true;
        Me.immuneTime = 4;
        Me.immuneNoBlink = true;
        Me.statMana = Me.statManaMax2;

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
        var cp = Me.GetModPlayer<CounterplayPlayer>();
        var dp = Me.GetModPlayer<DoctrinePlayer>();
        var op = Me.GetModPlayer<OathPlayer>();

        if (cp.IsEvading) _clientLocalEvadeOk = true;
        if (cp.IsParryActive) _clientLocalParryOk = true;

        if (p1)
        {
            int prog = op.Progress(LegionId.SpaceWolves);
            if (prog > _clientMaxOathProgress) _clientMaxOathProgress = prog;
            if (prog > 0) _clientOathProgressSynced = true;
        }

        // Observe remote peer's Counterplay PacketKind 91 & Trophy projectiles
        foreach (var other in Main.player)
        {
            if (!other.active || other.whoAmI == Me.whoAmI) continue;
            var ocp = other.GetModPlayer<CounterplayPlayer>();
            if (ocp.IsEvading || ocp.IsParryActive || ocp.IsParryWhiffRecovering)
                _clientSawRemoteCounterplay = true;
        }

        foreach (var pr in Main.ActiveProjectiles)
        {
            if (pr.owner == Me.whoAmI) continue;
            if (pr.ModProjectile is VigilMirrorProj or VigilBeamProj or BroodPodProj or BroodBlastProj or OathGlaiveThrowProj or OathGlaiveSwingProj or OathWaveProj)
                _clientSawRemoteTrophyProj = true;
        }

        _ctrlUse = _ctrlRight = _ctrlAlt = false;
        _aimWorld = _basePos + new Vector2(180, -24);

        // --- Phase A (t 50..180): Counterplay Evade + Parry sync (PacketKind 91) ---
        if (t == 55)
        {
            Me.Bottom = _basePos + new Vector2(p1 ? -60 : -110, 0);
            Me.velocity = Vector2.Zero;
            Me.ChangeDir(1);
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (p1 && t == 70) cp.TryTriggerEvade(Vector2.UnitX);
        if (!p1 && t == 85) cp.TryTriggerEvade(Vector2.UnitX);
        if (p1 && t == 110) cp.TryTriggerParry();
        if (!p1 && t == 125) cp.TryTriggerParry();

        // --- Phase B (t 190..310): P1 SpaceWolves real kills -> Server PacketKind 92 sync ---
        if (p1 && t == 195)
        {
            dp.RequestSelectLegion(LegionId.SpaceWolves);
            Me.Bottom = _basePos + new Vector2(30, 0);
            Me.velocity = Vector2.Zero;
            Me.ChangeDir(1);
            Me.selectedItem = 0; // Chainsword
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }
        if (p1 && t is >= 210 and <= 295)
        {
            _aimWorld = _basePos + new Vector2(82, -20);
            _ctrlUse = true;
        }

        // --- Phase C (t 325..530): Three Trophies sync (P1 VigilPrism + OathGlaive, P2 BroodMortar) ---
        if (t == 325)
        {
            Me.Bottom = _basePos + new Vector2(p1 ? -10 : -25, 0);
            Me.velocity = Vector2.Zero;
            Me.ChangeDir(1);
            Me.selectedItem = p1 ? 1 : 0; // P1 VigilPrism, P2 BroodMortar
            NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
        }

        if (p1)
        {
            // VigilPrism RMB mirror then LMB refracted beam
            if (t is >= 340 and <= 346)
            {
                _aimWorld = _basePos + new Vector2(105, -88);
                if (t is 342 or 343) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            }
            else if (t is >= 370 and <= 376)
            {
                _aimWorld = _basePos + new Vector2(105, -88);
                if (t is 372 or 373) _ctrlUse = true;
            }
            // Switch to OathGlaive RMB throw
            else if (t == 400)
            {
                Me.selectedItem = 2; // OathGlaive
                NetMessage.SendData(MessageID.PlayerControls, number: Me.whoAmI);
            }
            else if (t is >= 412 and <= 418)
            {
                _aimWorld = _basePos + new Vector2(200, -24);
                if (t is 414 or 415) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            }
            if (t == 424) Guard.RequestStill("duo_p1_oath_trophies");
        }
        else
        {
            // BroodMortar LMB pods then RMB Synaptic Detonation
            if (t is (>= 340 and <= 344) or (>= 374 and <= 378))
            {
                _aimWorld = _basePos + new Vector2(160, -36);
                if (t is 342 or 343 or 376 or 377) _ctrlUse = true;
            }
            else if (t is >= 430 and <= 436)
            {
                _aimWorld = _basePos + new Vector2(160, -24);
                if (t is 432 or 433) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            }
            if (t == 438) Guard.RequestStill("duo_p2_oath_trophies");
        }

        if (t == 540)
            FinishClient(true, "Multiplayer Three Fronts B client sync suite finished");
    }

    private void FinishClient(bool passed, string reason)
    {
        if (_exiting) return;
        _exiting = true;
        bool p1 = Guard.IsDuoP1;

        Guard.RecordCheck("duo_client_connection_and_mp_guard",
            _clientSawRemotePlayer && _clientMpDebugBlocked,
            $"sawRemote={_clientSawRemotePlayer}, mpDebugBlocked={_clientMpDebugBlocked}, lang={Language.ActiveCulture.Name}");
        Guard.RecordCheck("duo_client_counterplay_pkt91",
            _clientLocalEvadeOk && _clientLocalParryOk && _clientSawRemoteCounterplay,
            $"localEvade={_clientLocalEvadeOk}, localParry={_clientLocalParryOk}, sawRemoteCounterplay={_clientSawRemoteCounterplay} (requires FieldOrders PacketKind 91)");
        if (p1)
        {
            Guard.RecordCheck("duo_p1_oath_pkt92_sync",
                _clientOathProgressSynced && _clientMaxOathProgress >= 1,
                $"p1SpaceWolvesProgress={_clientMaxOathProgress} (requires FieldOrders PacketKind 92)");
        }
        Guard.RecordCheck("duo_client_trophies_sync",
            _clientTrophyProjs > 0 && _clientTrophyHits > 0 && _clientTrophyDamage > 0 && _clientSawRemoteTrophyProj,
            $"projs={_clientTrophyProjs}, hits={_clientTrophyHits}, dmg={_clientTrophyDamage}, sawRemoteTrophy={_clientSawRemoteTrophyProj}");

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
        if (_ctrlAlt && _ctrlUse && player.itemAnimation == 0)
            player.altFunctionUse = 1;
        if (!_ctrlUse) player.releaseUseItem = true;
        if (!_ctrlRight) Main.mouseRightRelease = true;
    }

    internal void OnProjSpawn(Projectile p)
    {
        if (!Active || Guard.IsDuoHost || p.owner != Main.myPlayer) return;
        if (p.ModProjectile is VigilMirrorProj or VigilBeamProj or BroodPodProj or BroodBlastProj or BroodGlobProj or OathGlaiveSwingProj or OathGlaiveThrowProj or OathWaveProj)
            _clientTrophyProjs++;
    }

    internal void OnProjHitNpc(Projectile p, NPC target, int damage)
    {
        if (!Active || Guard.IsDuoHost || p.owner != Main.myPlayer) return;
        if (p.ModProjectile is VigilBeamProj or BroodPodProj or BroodBlastProj or BroodGlobProj or OathGlaiveSwingProj or OathGlaiveThrowProj or OathWaveProj)
        {
            _clientTrophyHits++;
            _clientTrophyDamage += damage;
        }
    }

    internal bool IsPinnedDuoTarget(NPC npc)
    {
        if (!Active) return false;
        return npc.ModNPC?.Name == "PlagueMarine" && npc.lifeMax >= 50;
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

public sealed class OathPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        SingleOathLab.Current?.ApplyControls(Player);
        DuoOathLab.Current?.ApplyControls(Player);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        SingleOathLab.Current?.ObserveModifyHurt(Player, ref modifiers);
    }

    public override void PlayerDisconnect()
    {
        DuoOathLab.Current?.OnServerPlayerDisconnect(Player.whoAmI);
    }
}

public sealed class OathProjHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        SingleOathLab.Current?.OnProjSpawn(projectile);
        DuoOathLab.Current?.OnProjSpawn(projectile);
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        SingleOathLab.Current?.OnProjHitNpc(projectile, target, hit, damageDone);
        DuoOathLab.Current?.OnProjHitNpc(projectile, target, damageDone);
    }
}

public sealed class OathNpcHooks : GlobalNPC
{
    public override bool PreAI(NPC npc)
    {
        if (SingleOathLab.Current?.IsPinnedTarget(npc) == true || DuoOathLab.Current?.IsPinnedDuoTarget(npc) == true)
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
        SingleOathLab.Current?.OnMeleeHitNpc(item, npc, hit, damageDone);
    }
}
