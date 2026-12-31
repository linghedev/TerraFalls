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
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Trophies;

namespace OathCheck;

public sealed class SingleOathLab : ModSystem
{
    internal static SingleOathLab Current;
    private static OathGuard Guard => OathGuard.Instance;
    private static Player Pilot => Main.LocalPlayer;

    private bool _selected, _entered;
    private int _menuTicks, _tick;
    private string _phase = "init";
    private int _phaseTick;
    private int _arenaX, _arenaY;
    private Vector2 _origin, _camera;
    private NPC _controlNpc;
    private readonly List<NPC> _pinnedTargets = new();
    private readonly List<NPC> _oathMobs = new();

    // Real control state applied in ModPlayer.SetControls
    private bool _ctrlUse, _ctrlRight, _ctrlJump, _ctrlDown, _ctrlAlt;
    private bool _ctrlMoveLeft, _ctrlMoveRight;
    private Vector2 _aimWorld;

    // Hurt modifier observation (for deterministic +20% whiff penalty check)
    private bool _allowRealHurt;
    private bool _captureNextHurtMod;
    private float _capturedHurtMult;
    private bool _capturedHurtFlag;

    // Counterplay Evade telemetry
    private int _evadeStage;
    private int _evadeStageTick;
    private Vector2 _evadeStartPos;
    private bool _evadeUnarmoredBlocked;
    private bool _evadeOpenStarted, _evadeOpenCdSeen, _evadeOpenCdBlocked, _evadeOpenCdRecovered;
    private float _evadeOpenDx;
    private bool _evadeDiagStarted;
    private Vector2 _evadeDiagDir, _evadeDiagDelta;
    private int _wallTileX;
    private bool _wallFlushBlocked, _wallFlushZeroCd, _wallRunStarted, _wallClipped, _wallStillTaken;
    private float _wallMaxRightX;

    // Counterplay Parry / Riposte / Whiff telemetry
    private int _parryStage;
    private int _parryStageTick;
    private NPC _parryTarget;
    private bool _gotNormalMeleeHit, _normalMeleeCrit;
    private int _normalMeleeDmg;
    private bool _gotRiposteHit, _riposteHitCrit, _riposteStillTaken;
    private int _riposteDmg, _riposteCountBefore, _parryCountBefore, _whiffCountBefore;
    private bool _parrySuccessOk, _parryRiposteOk, _parryNoDuplicateRiposte;
    private float _baselineHurtMult, _whiffHurtMult;
    private bool _whiffWindowSeen, _whiffLockedOut, _whiffHurtBroken;
    private int _whiffHpLost, _whiffCdObserved;
    private bool _termIronHaloPreserved;

    // Oaths telemetry
    private int _oathStage;
    private int _oathStageTick;
    private float _meleeSpeedBaseline, _meleeSpeedHonored;
    private int _oathWavesSpawned;
    private int _oathMidProgress;
    private bool _oathTrialBlockedOk, _oathTaintBlockedOk, _oathMidSwitchPreserved;
    private bool _oathFrostburnApplied, _oathHealObserved, _oathSwitchIsolationOk, _oathArmorGuardOk, _oathSaveRoundTripOk;
    private int _oathHealBeforeHp, _oathHealMaxHp;
    private NPC _oathTrialTaintNpc, _oathFrostTarget;

    // VigilPrism telemetry
    private int _vigilMirrorsSpawned, _vigilDirectBeams, _vigilRefractBeams, _vigilConvergentBeams;
    private int _vigilHits, _vigilDamage;
    private bool _vigilShadowFlameSeen, _vigilStillTaken;

    // BroodMortar telemetry
    private int _broodPodsSpawned, _broodBlastsSpawned, _broodGlobsSpawned;
    private int _broodPodHits, _broodBlastHits, _broodDamage;
    private bool _broodVenomSeen, _broodIchorSeen, _broodStillTaken, _broodEmptyRmbBlocked;

    // OathGlaive telemetry
    private readonly HashSet<int> _glaiveSwingSteps = new();
    private int _glaiveSwingHits, _glaiveSwingDmg;
    private int _glaiveThrowSpawned, _glaiveThrowHits, _glaiveThrowDmg;
    private int _glaiveSeverSpawned, _glaiveWaveSpawned, _glaiveSeverWaveHits, _glaiveSeverWaveDmg;
    private bool _glaiveSnapRecallSeen, _glaiveSurgeGranted, _glaiveSurgeConsumed, _glaiveWaveStillTaken;

    internal bool Running => Guard?.IsSingle == true && _entered && !Main.gameMenu && !Guard.Done &&
                             Main.netMode == NetmodeID.SinglePlayer && Main.LocalPlayer.active;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal void OnMenuTick()
    {
        if (_selected || !Main.gameMenu) return;
        if (++_menuTicks >= 8 && Main.menuMode == 0)
        {
            _selected = true;
            string plrPath = Path.Combine(Main.SavePath, "Players", "Vanguard.plr");
            string wldPath = Path.Combine(Main.SavePath, "Worlds", "WrathField.wld");
            if (!File.Exists(plrPath)) throw new FileNotFoundException("Missing isolated player", plrPath);
            if (!File.Exists(wldPath)) throw new FileNotFoundException("Missing isolated world", wldPath);
            var pf = Player.GetFileData(plrPath, false);
            if (pf == null || pf.IsCloudSave) throw new InvalidOperationException("Invalid isolated player file");
            pf.SetAsActive();
            var wf = WorldFile.GetAllMetadata(wldPath, false);
            if (wf == null || wf.IsCloudSave || wf.Name != "WrathField")
                throw new InvalidOperationException("Invalid isolated world file");
            wf.SetAsActive();
            Guard.Log("single_launch", new { player = pf.Name, world = wf.Name });
            Main.menuMode = 10;
            WorldGen.playWorld();
        }
    }

    public override void OnWorldLoad()
    {
        if (Guard?.IsSingle != true || Main.netMode != NetmodeID.SinglePlayer) return;
        Main.autoSave = false;
        _entered = true;
        _tick = 0;
        _phase = "setup";
        _phaseTick = 0;
        Guard.Log("world_loaded", new { world = Main.worldName, lang = Language.ActiveCulture.Name });
    }

    private void SetPhase(string next)
    {
        _phase = next;
        _phaseTick = 0;
        _allowRealHurt = false;
        ResetControls();
        Guard.Log("phase", new { next, tick = _tick });
    }

    private void ResetControls()
    {
        _ctrlUse = _ctrlRight = _ctrlJump = _ctrlDown = _ctrlAlt = false;
        _ctrlMoveLeft = _ctrlMoveRight = false;
        _aimWorld = _origin + new Vector2(160, -24);
    }

    private void ClearArenaEntities()
    {
        foreach (var n in Main.ActiveNPCs)
        {
            if (ReferenceEquals(n, _controlNpc) || n.townNPC) continue;
            if (!n.friendly) n.active = false;
        }
        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile?.Mod.Name == "Warhammer40kMod")
                p.active = false;
        }
        _pinnedTargets.Clear();
        _oathMobs.Clear();
    }

    private NPC SpawnPinnedTarget(float dx, float dy = 0, int hp = 20000, int defense = -1, string npc = "PlagueMarine")
    {
        int type = Reflect.NpcType(npc);
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)(_origin.X + dx), (int)(_origin.Y + dy), type);
        if (slot >= Main.maxNPCs) throw new InvalidOperationException("No NPC slot available");
        var n = Main.npc[slot];
        n.Bottom = _origin + new Vector2(dx, dy);
        n.life = n.lifeMax = hp;
        if (defense >= 0) n.defense = n.defDefense = defense;
        n.damage = n.defDamage = 0;
        n.knockBackResist = 0f;
        n.velocity = Vector2.Zero;
        n.direction = n.spriteDirection = -1;
        _pinnedTargets.Add(n);
        return n;
    }

    private NPC SpawnOathMob(float dx, int hp = 55, int defense = 8)
    {
        // Spawned with standard EntitySource_SpawnNPC (NOT wh40k_spawn) inside isolated test save so
        // real combat kills pass OathValidator.CanCountNpc without mutating any oath success flag.
        int type = Reflect.NpcType("PlagueMarine");
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)(_origin.X + dx), (int)_origin.Y, type);
        if (slot >= Main.maxNPCs) throw new InvalidOperationException("No NPC slot available");
        var n = Main.npc[slot];
        n.Bottom = _origin + new Vector2(dx, 0);
        n.life = n.lifeMax = hp;
        n.defense = n.defDefense = defense;
        n.damage = n.defDamage = 0;
        n.knockBackResist = 0f;
        n.velocity = Vector2.Zero;
        n.direction = n.spriteDirection = -1;
        _oathMobs.Add(n);
        return n;
    }

    private void EquipArmor(string prefix)
    {
        Pilot.armor[0] = new Item(Reflect.ItemType(prefix + "Helmet"));
        Pilot.armor[1] = new Item(Reflect.ItemType(prefix + "Breastplate"));
        Pilot.armor[2] = new Item(Reflect.ItemType(prefix + "Greaves"));
    }

    private void UnequipArmor()
    {
        for (int i = 0; i < 3; i++)
            Pilot.armor[i].TurnToAir();
    }

    private void HoldItem(string itemName)
    {
        Pilot.inventory[0] = new Item(Reflect.ItemType(itemName));
        Pilot.selectedItem = 0;
        Pilot.altFunctionUse = 0;
        Pilot.itemAnimation = 0;
        Pilot.itemTime = 0;
    }

    private void ResetPlayerPosition(float dx = 0, float dy = 0)
    {
        Pilot.Bottom = _origin + new Vector2(dx, dy);
        Pilot.fallStart = (int)(Pilot.position.Y / 16f);
        Pilot.velocity = Vector2.Zero;
        Pilot.ChangeDir(1);
    }

    private void BuildWall(int tileX, bool place)
    {
        for (int j = _arenaY - 9; j <= _arenaY - 1; j++)
        {
            Tile t = Main.tile[tileX, j];
            t.ClearEverything();
            if (place)
            {
                t.HasTile = true;
                t.TileType = TileID.Stone;
            }
        }
        for (int j = _arenaY - 9; j <= _arenaY; j++)
            WorldGen.SquareTileFrame(tileX, j);
    }

    private void SetupArena()
    {
        _arenaX = Main.spawnTileX + 140;
        _arenaY = (int)Main.worldSurface - 32;
        if (!WorldGen.InWorld(_arenaX, _arenaY, 100))
            throw new InvalidOperationException("Arena out of world bounds");

        _origin = new Vector2(_arenaX * 16 + 8, _arenaY * 16);
        _camera = _origin + new Vector2(110, -90);
        Main.dayTime = true;
        Main.time = 36000;
        Main.raining = false;
        Main.rainTime = 0;
        Main.mapStyle = 0;
        Main.GameZoomTarget = 1f;
        Main.hideUI = false;

        for (int i = _arenaX - 80; i <= _arenaX + 80; i++)
        {
            for (int j = _arenaY - 55; j <= _arenaY + 4; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                if (j >= _arenaY)
                {
                    t.HasTile = true;
                    t.TileType = (ushort)(j == _arenaY ? TileID.Grass : TileID.Dirt);
                }
            }
        }
        for (int i = _arenaX - 78; i <= _arenaX + 78; i++)
            WorldGen.SquareTileFrame(i, _arenaY);
        for (int dx = -16; dx <= 28; dx += 8)
            WorldGen.PlaceTile(_arenaX + dx, _arenaY - 1, TileID.Torches, true, true);

        Guard.RecordPreset("arena_flat_surface",
            "Flattened isolated test arena floor & sky clearance inside obj/oathcheck-* save only",
            new { tileX = _arenaX, tileY = _arenaY, spanX = 160, clearHeight = 55 });

        if (Pilot.mount.Active) Pilot.mount.Dismount(Pilot);
        UnequipArmor();
        Pilot.ConsumedLifeCrystals = 15;
        Pilot.ConsumedManaCrystals = 9;
        Pilot.statLife = Pilot.statLifeMax = 400;
        Pilot.statMana = Pilot.statManaMax = 200;
        ResetPlayerPosition();

        Guard.RecordPreset("pilot_baseline_stats",
            "Set isolated test character Vanguard to 400 HP / 200 Mana on flat arena",
            new { hp = 400, mana = 200 });

        // Control NPC far left to confirm cleanup never removes unrelated NPCs
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), _arenaX * 16 - 480, _arenaY * 16, Reflect.NpcType("TzeentchBlueHorror"));
        if (slot < Main.maxNPCs)
        {
            _controlNpc = Main.npc[slot];
            _controlNpc.dontTakeDamage = true;
            _controlNpc.velocity = Vector2.Zero;
        }
    }

    private void VerifyRegistryAndKeybinds()
    {
        var keybinds = Reflect.GetWarhammerKeybinds();
        var cpBinds = keybinds.Where(k => k.name is "PowerParry" or "VectorEvade").ToArray();
        string parryLbl = CounterplaySystem.ParryKeyLabel;
        string evadeLbl = CounterplaySystem.EvadeKeyLabel;
        bool noConflict = cpBinds.Length == 2
            && cpBinds.All(k => !k.keys.Contains("O") && !k.keys.Contains("K") && !k.keys.Contains("G") && !k.keys.Contains("V") && !k.keys.Contains("Space"))
            && parryLbl == "X" && evadeLbl == "Z";

        bool hasVigil = Reflect.TryItemType("VigilPrism", out _);
        bool hasBrood = Reflect.TryItemType("BroodMortar", out _);
        bool hasGlaive = Reflect.TryItemType("OathGlaive", out _);

        Guard.RecordCheck("registry_counterplay_trophies",
            noConflict && hasVigil && hasBrood && hasGlaive,
            $"cpBinds={cpBinds.Length} (labels={parryLbl}/{evadeLbl}), trophies=VigilPrism:{hasVigil},BroodMortar:{hasBrood},OathGlaive:{hasGlaive}");
    }

    public override void PreUpdatePlayers()
    {
        if (!Running) return;
        try
        {
            _tick++;
            _phaseTick++;
            if (Guard.Mode == "single_reload")
            {
                // Observe the loaded save before the lab can build an arena, issue items or touch progress.
                if (_tick == 15)
                {
                    var op = Pilot.GetModPlayer<OathPlayer>();
                    var sw = LegionId.SpaceWolves;
                    Guard.RecordCheck("reload_only_earned_oath", op.CompletedCount == 1 &&
                        op.Honored(sw) && !op.Honored(LegionId.Ultramarines) &&
                        op.Progress(sw) == op.Target(sw) && op.Target(sw) > 0,
                        $"honored={op.CompletedCount}, Wolves={op.Progress(sw)}/{op.Target(sw)}, Ultramarines={op.Honored(LegionId.Ultramarines)}");
                    Guard.WriteResult(true, "Isolated cold reload complete", new { ticks = _tick });
                    Main.instance.Exit();
                }
                return;
            }
            if (_tick > 10000)
            {
                Guard.RecordCheck("timeout", false, $"Timed out in phase {_phase} at tick {_tick}");
                Guard.WriteResult(false, "Singleplayer oathcheck suite timed out");
                Main.instance.Exit();
                return;
            }

            Main.hasFocus = true;

            if (!_allowRealHurt)
            {
                Pilot.immune = true;
                Pilot.immuneTime = 4;
                Pilot.immuneNoBlink = true;
            }

            switch (_phase)
            {
                case "setup":
                    if (_phaseTick == 8)
                    {
                        SetupArena();
                        VerifyRegistryAndKeybinds();
                        SetPhase("counterplay_evade");
                    }
                    break;
                case "counterplay_evade":
                    TickCounterplayEvade();
                    break;
                case "counterplay_parry":
                    TickCounterplayParry();
                    break;
                case "oaths_lifecycle":
                    TickOathsLifecycle();
                    break;
                case "trophy_vigil_prism":
                    TickVigilPrism();
                    break;
                case "trophy_brood_mortar":
                    TickBroodMortar();
                    break;
                case "trophy_oath_glaive":
                    TickOathGlaive();
                    break;
                case "cleanup":
                    TickCleanup();
                    break;
            }
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("unhandled_exception", false, $"Phase={_phase}: {ex}");
            Guard.WriteResult(false, ex.ToString());
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // PILLAR 1A: Power Armor 8-Way Vector Evade (Displacement, Cooldown, Wall)
    // =========================================================================

    private void TickCounterplayEvade()
    {
        var cp = Pilot.GetModPlayer<CounterplayPlayer>();
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            UnequipArmor();
            ResetPlayerPosition(-80);
            _evadeStage = 0;
            _evadeStageTick = 0;
            _wallTileX = _arenaX + 10;
            _wallClipped = false;
            _wallStillTaken = false;
            _wallMaxRightX = 0f;
        }

        _evadeStageTick++;

        // Stage 0: Unarmored lockout guard
        if (_evadeStage == 0)
        {
            if (_evadeStageTick == 6)
            {
                bool evadeBlocked = !cp.WearingPowerArmor && !cp.CanEvadeNow && !cp.TryTriggerEvade(Vector2.UnitX);
                bool parryBlocked = !cp.CanParryNow && !cp.TryTriggerParry();
                _evadeUnarmoredBlocked = evadeBlocked && parryBlocked;
                Guard.RecordCheck("counterplay_unarmored_guard", _evadeUnarmoredBlocked,
                    $"wearing={cp.WearingPowerArmor}, evadeBlocked={evadeBlocked}, parryBlocked={parryBlocked}");

                EquipArmor("Astartes");
                HoldItem("Chainsword");
                ResetPlayerPosition(-120);
                _evadeStage = 1;
                _evadeStageTick = 0;
            }
            return;
        }

        // Stage 1: Open-space horizontal evade + displacement + cooldown lockout + recovery
        if (_evadeStage == 1)
        {
            if (_evadeStageTick == 10)
            {
                _evadeStartPos = Pilot.position;
                int before = cp.TotalEvadesStarted;
                bool started = cp.TryTriggerEvade(Vector2.UnitX);
                _evadeOpenStarted = started && cp.IsEvading && cp.TotalEvadesStarted == before + 1;
                _evadeOpenCdSeen = cp.EvadeCooldown == CounterplayPlayer.AstartesEvadeCooldown;
                _evadeOpenCdBlocked = !cp.CanEvadeNow && !cp.TryTriggerEvade(Vector2.UnitX);
            }
            else if (_evadeStageTick == 13 && cp.IsEvading)
            {
                Guard.RequestStill("01_counterplay_evade");
            }
            else if (_evadeStageTick == 26)
            {
                _evadeOpenDx = Pilot.position.X - _evadeStartPos.X;
            }
            else if (_evadeStageTick >= 92)
            {
                _evadeOpenCdRecovered = cp.EvadeCooldown == 0 && cp.CanEvadeNow && !cp.IsEvading;
                bool ok = _evadeOpenStarted && _evadeOpenCdSeen && _evadeOpenCdBlocked &&
                          _evadeOpenCdRecovered && _evadeOpenDx >= 55f && _evadeOpenDx <= 165f;
                Guard.RecordCheck("counterplay_evade_displacement_cooldown", ok,
                    $"started={_evadeOpenStarted}, dx={_evadeOpenDx:0.0}px, cdInit72={_evadeOpenCdSeen}, cdBlocked={_evadeOpenCdBlocked}, cdRecovered={_evadeOpenCdRecovered}");

                ResetPlayerPosition(-80);
                _evadeStage = 2;
                _evadeStageTick = 0;
            }
            return;
        }

        // Stage 2: Diagonal 8-way evade (up-right)
        if (_evadeStage == 2)
        {
            if (_evadeStageTick == 6)
            {
                _evadeStartPos = Pilot.position;
                _evadeDiagStarted = cp.TryTriggerEvade(new Vector2(1f, -1f));
                _evadeDiagDir = cp.EvadeDirection;
            }
            else if (_evadeStageTick == 18)
            {
                _evadeDiagDelta = Pilot.position - _evadeStartPos;
            }
            else if (_evadeStageTick >= 86 && cp.EvadeCooldown == 0)
            {
                bool diagDirOk = _evadeDiagDir.X > 0.65f && _evadeDiagDir.Y < -0.65f;
                bool diagMoveOk = _evadeDiagDelta.X >= 30f && _evadeDiagDelta.Y <= -20f;
                Guard.RecordCheck("counterplay_evade_8way_diagonal", _evadeDiagStarted && diagDirOk && diagMoveOk,
                    $"started={_evadeDiagStarted}, dir=({_evadeDiagDir.X:0.00},{_evadeDiagDir.Y:0.00}), delta=({_evadeDiagDelta.X:0.0},{_evadeDiagDelta.Y:0.0})");

                // Build temporary 1-tile thick solid stone wall for collision check
                BuildWall(_wallTileX, place: true);
                Guard.RecordPreset("counterplay_stone_wall",
                    "Temporary 1-tile thick solid StoneBlock barrier in isolated arena to verify zero wall-clipping during Vector Evade",
                    new { tileX = _wallTileX, tileYFrom = _arenaY - 9, tileYTo = _arenaY - 1 });

                _evadeStage = 3;
                _evadeStageTick = 0;
            }
            return;
        }

        // Stage 3: Flush-against-wall guard + run-up wall stop (zero clipping)
        if (_evadeStage == 3)
        {
            float wallLeftX = _wallTileX * 16f;
            if (_evadeStageTick == 4)
            {
                // Flush against solid wall: TryTriggerEvade must refuse without burning cooldown
                Pilot.position = new Vector2(wallLeftX - Pilot.width, _origin.Y - Pilot.height);
                Pilot.velocity = Vector2.Zero;
                Pilot.ChangeDir(1);
                bool trig = cp.TryTriggerEvade(Vector2.UnitX);
                _wallFlushBlocked = !trig;
                _wallFlushZeroCd = cp.EvadeCooldown == 0;
                if (Pilot.Right.X > wallLeftX + 1f) _wallClipped = true;
            }
            else if (_evadeStageTick == 10)
            {
                // 32px (2 tiles) run-up directly toward 1-tile thick stone wall
                Pilot.position = new Vector2(wallLeftX - Pilot.width - 32f, _origin.Y - Pilot.height);
                Pilot.velocity = Vector2.Zero;
                Pilot.ChangeDir(1);
                _wallRunStarted = cp.TryTriggerEvade(Vector2.UnitX);
            }
            else if (_evadeStageTick is > 10 and <= 26)
            {
                if (Pilot.Right.X > _wallMaxRightX) _wallMaxRightX = Pilot.Right.X;
                if (Pilot.Right.X > wallLeftX + 1f) _wallClipped = true;
                if (!_wallStillTaken && Pilot.Right.X >= wallLeftX - 4f)
                {
                    _wallStillTaken = true;
                    Guard.RequestStill("02_counterplay_wall_stop");
                }
            }
            else if (_evadeStageTick == 28)
            {
                BuildWall(_wallTileX, place: false);
                bool wallOk = _wallFlushBlocked && _wallFlushZeroCd && _wallRunStarted &&
                              !_wallClipped && _wallMaxRightX >= wallLeftX - 4f && _wallMaxRightX <= wallLeftX + 1f;
                Guard.RecordCheck("counterplay_evade_wall_collision", wallOk,
                    $"flushBlocked={_wallFlushBlocked}, flushZeroCd={_wallFlushZeroCd}, runStarted={_wallRunStarted}, clipped={_wallClipped}, maxRightX={_wallMaxRightX:0.0} vs wallLeftX={wallLeftX:0.0}");
                SetPhase("counterplay_parry");
            }
        }
    }

    // =========================================================================
    // PILLAR 1B: Precision Parry, Riposte Damage, Whiff Penalty & Iron Halo
    // =========================================================================

    private void TickCounterplayParry()
    {
        var cp = Pilot.GetModPlayer<CounterplayPlayer>();
        var pa = Pilot.GetModPlayer<PowerArmor>();

        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            EquipArmor("Astartes");
            HoldItem("Chainsword");
            ResetPlayerPosition(0);
            _parryTarget = SpawnPinnedTarget(44, 0, 20000, defense: 18);
            Guard.RecordPreset("counterplay_parry_dummy",
                "Pinned PlagueMarine (20000 HP, 18 DEF, 0 contact damage) for baseline vs Riposte damage measurement",
                new { dx = 44, hp = 20000, defense = 18 });
            _parryStage = 0;
            _parryStageTick = 0;
            _gotNormalMeleeHit = _normalMeleeCrit = false;
            _normalMeleeDmg = 0;
            _gotRiposteHit = _riposteHitCrit = _riposteStillTaken = false;
            _riposteDmg = 0;
            _parrySuccessOk = _parryRiposteOk = _parryNoDuplicateRiposte = false;
            _whiffWindowSeen = _whiffLockedOut = _whiffHurtBroken = false;
            _termIronHaloPreserved = false;
        }

        _parryStageTick++;

        // Stage 0: Wait for any evade cooldown, then measure normal baseline Chainsword hit (no Riposte)
        if (_parryStage == 0)
        {
            if (cp.EvadeCooldown > 0 || cp.ParryCooldown > 0) return;

            _aimWorld = _origin + new Vector2(44, -20);
            if (!_gotNormalMeleeHit)
            {
                _ctrlUse = true;
            }
            else
            {
                ResetControls();
                if (Pilot.itemAnimation == 0 && _parryStageTick >= 20)
                {
                    _parryStage = 1;
                    _parryStageTick = 0;
                }
            }
            return;
        }

        // Stage 1: Trigger Active Parry -> intercept real dodgeable hurt -> verify Riposte damage & single consume
        if (_parryStage == 1)
        {
            if (_parryStageTick == 4)
            {
                Pilot.statLife = Pilot.statLifeMax2;
                _parryCountBefore = cp.TotalParriesSucceeded;
                _riposteCountBefore = cp.TotalRipostesLanded;
                _allowRealHurt = true;
                Pilot.immune = false;
                Pilot.immuneTime = 0;
                cp.TryTriggerParry();
            }
            else if (_parryStageTick == 6 && cp.IsParryActive)
            {
                Guard.RequestStill("03_counterplay_parry_arc");
            }
            else if (_parryStageTick == 8)
            {
                int hpBefore = Pilot.statLife;
                Pilot.immune = false;
                Pilot.immuneTime = 0;
                Pilot.Hurt(PlayerDeathReason.ByNPC(_parryTarget.whoAmI), 45, -1, pvp: false, quiet: true, dodgeable: true);

                _parrySuccessOk = Pilot.statLife == hpBefore
                    && cp.TotalParriesSucceeded == _parryCountBefore + 1
                    && !cp.IsParryActive
                    && cp.ParryCooldown == CounterplayPlayer.AstartesParrySuccessCd
                    && cp.RiposteReady
                    && cp.RiposteTicks == CounterplayPlayer.AstartesRiposteDuration;

                Guard.RecordCheck("counterplay_parry_success", _parrySuccessOk,
                    $"hpUnchanged={Pilot.statLife == hpBefore}, parries={_parryCountBefore}->{cp.TotalParriesSucceeded}, cd={cp.ParryCooldown}, riposteReady={cp.RiposteReady}, riposteTicks={cp.RiposteTicks}");
                _allowRealHurt = false;
            }
            else if (_parryStageTick == 10)
            {
                Guard.RequestStill("04_counterplay_parry_success");
            }
            else if (_parryStageTick >= 14 && !_gotRiposteHit)
            {
                _aimWorld = _origin + new Vector2(44, -20);
                _ctrlUse = true;
            }
            else if (_gotRiposteHit)
            {
                if (!_riposteStillTaken && Reflect.Get<int>(cp, "RiposteImpactTicks") > 0)
                {
                    _riposteStillTaken = true;
                    Guard.RequestStill("05_counterplay_riposte_slash");
                }
                // Keep swinging for one more attack cycle to prove Riposte never triggers twice
                if (_parryStageTick < 65)
                {
                    _aimWorld = _origin + new Vector2(44, -20);
                    _ctrlUse = true;
                }
                else
                {
                    ResetControls();
                    float ratio = _normalMeleeDmg > 0 ? _riposteDmg / (float)_normalMeleeDmg : 0f;
                    float minRatio = _normalMeleeCrit ? 1.25f : 2.0f;
                    bool onFire = _parryTarget.active && _parryTarget.HasBuff(BuffID.OnFire3);
                    _parryNoDuplicateRiposte = cp.TotalRipostesLanded == _riposteCountBefore + 1 && !cp.RiposteReady;
                    _parryRiposteOk = _riposteHitCrit && ratio >= minRatio && onFire && _parryNoDuplicateRiposte;
                    Guard.RecordCheck("counterplay_parry_riposte_damage", _parryRiposteOk,
                        $"normalDmg={_normalMeleeDmg} (crit={_normalMeleeCrit}), riposteDmg={_riposteDmg} (crit={_riposteHitCrit}, ratio={ratio:0.00}x >= {minRatio:0.00}x), onFire3={onFire}, landed={cp.TotalRipostesLanded}, noDup={_parryNoDuplicateRiposte}");

                    _parryStage = 2;
                    _parryStageTick = 0;
                }
            }
            return;
        }

        // Stage 2: Parry Whiff Recovery Window + +20% IncomingDamageMultiplier guard-break check
        if (_parryStage == 2)
        {
            if (_parryStageTick == 1 && cp.ParryCooldown > 0)
            {
                _parryStageTick = 0; // Hold until cooldown reaches 0
                return;
            }

            if (_parryStageTick == 4)
            {
                // Baseline normal hurt modifier check
                _allowRealHurt = true;
                Pilot.statLife = Pilot.statLifeMax2;
                Pilot.immune = false;
                Pilot.immuneTime = 0;
                _captureNextHurtMod = true;
                _capturedHurtFlag = false;
                Pilot.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral("OathCheck baseline hurt")),
                    90, -1, pvp: false, quiet: true, dodgeable: true);
                _baselineHurtMult = _capturedHurtFlag ? _capturedHurtMult : -1f;
                _allowRealHurt = false;
            }
            else if (_parryStageTick == 12)
            {
                Pilot.statLife = Pilot.statLifeMax2;
                _whiffCountBefore = cp.TotalParriesWhiffed;
                cp.TryTriggerParry();
            }
            // AstartesParryWindow = 14 ticks -> transitions to WhiffRecovery at tick 12 + 15 = 27
            else if (_parryStageTick == 29)
            {
                _whiffWindowSeen = cp.IsParryWhiffRecovering && cp.ParryStage == CounterplayParryStage.WhiffRecovery
                    && cp.TotalParriesWhiffed == _whiffCountBefore + 1;
                _whiffCdObserved = cp.ParryCooldown;
                _whiffLockedOut = !cp.CanParryNow && !cp.CanEvadeNow;
                Guard.RequestStill("06_counterplay_parry_whiff");
            }
            else if (_parryStageTick == 32)
            {
                _allowRealHurt = true;
                int hpBefore = Pilot.statLife;
                Pilot.immune = false;
                Pilot.immuneTime = 0;
                _captureNextHurtMod = true;
                _capturedHurtFlag = false;
                Pilot.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral("OathCheck whiff hurt")),
                    90, -1, pvp: false, quiet: true, dodgeable: true);
                _whiffHurtMult = _capturedHurtFlag ? _capturedHurtMult : -1f;
                _whiffHpLost = hpBefore - Pilot.statLife;
                _whiffHurtBroken = !cp.IsParryWhiffRecovering;
                _allowRealHurt = false;

                bool multOk = _baselineHurtMult >= 0.99f && _baselineHurtMult <= 1.01f
                    && _whiffHurtMult >= _baselineHurtMult * 1.18f;
                bool cdPenaltyOk = _whiffCdObserved >= CounterplayPlayer.AstartesParryWhiffCd - 4;
                bool whiffOk = _whiffWindowSeen && _whiffLockedOut && cdPenaltyOk && multOk && _whiffHpLost > 0 && _whiffHurtBroken;

                Guard.RecordCheck("counterplay_parry_whiff_window", whiffOk,
                    $"whiffSeen={_whiffWindowSeen}, lockedOut={_whiffLockedOut}, whiffCd={_whiffCdObserved}, mult={_baselineHurtMult:0.00}->{_whiffHurtMult:0.00}, hpLost={_whiffHpLost}, brokenOnHurt={_whiffHurtBroken}");

                // Stage 3: Terminator Iron Halo preservation check
                EquipArmor("Terminator");
                Pilot.ClearBuff(Reflect.BuffType("IronHalo"));
                Pilot.statLife = Pilot.statLifeMax2;
                _parryStage = 3;
                _parryStageTick = 0;
            }
            return;
        }

        // Stage 3: Terminator active parry executes in FreeDodge before Iron Halo ConsumableDodge
        if (_parryStage == 3)
        {
            if (_parryStageTick == 1 && (cp.ParryCooldown > 0 || !pa.IronHaloReady))
            {
                _parryStageTick = 0;
                return;
            }

            if (_parryStageTick == 6)
            {
                _allowRealHurt = true;
                Pilot.immune = false;
                Pilot.immuneTime = 0;
                cp.TryTriggerParry();
            }
            else if (_parryStageTick == 9)
            {
                int hpBefore = Pilot.statLife;
                Pilot.immune = false;
                Pilot.immuneTime = 0;
                Pilot.Hurt(PlayerDeathReason.ByNPC(_parryTarget.whoAmI), 45, -1, pvp: false, quiet: true, dodgeable: true);
                _allowRealHurt = false;
                bool haloStillReady = pa.IronHaloReady && !Pilot.HasBuff(Reflect.BuffType("IronHalo"));
                _termIronHaloPreserved = Pilot.statLife == hpBefore && haloStillReady && cp.RiposteReady;
                Guard.RecordCheck("counterplay_terminator_preserves_ironhalo", _termIronHaloPreserved,
                    $"hpUnchanged={Pilot.statLife == hpBefore}, ironHaloReady={pa.IronHaloReady}, riposteReady={cp.RiposteReady}");
                SetPhase("oaths_lifecycle");
            }
        }
    }

    // =========================================================================
    // PILLAR 2: Legion Oaths (Progress, Completion, Rewards, Switch, Trial, K)
    // =========================================================================

    private void TickOathsLifecycle()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        var op = Pilot.GetModPlayer<OathPlayer>();

        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            EquipArmor("Astartes");
            HoldItem("Chainsword");
            ResetPlayerPosition(0);
            Pilot.statLife = Pilot.statLifeMax2;
            dp.RequestSelectLegion(LegionId.SpaceWolves);
            _oathStage = 0;
            _oathStageTick = 0;
            _oathWavesSpawned = 0;
            _oathMidProgress = 0;
            _oathFrostburnApplied = _oathHealObserved = false;
        }

        _oathStageTick++;
        // The probe owns slot zero. Restore selection if the game routes a
        // hotbar/mouse-wheel input to this isolated background window.
        if (_oathStage < 6 && Pilot.itemAnimation == 0 && Pilot.selectedItem != 0)
        {
            Guard.Log("restore_held_slot", new { Pilot.selectedItem, Pilot.dead, held = Pilot.HeldItem?.Name,
                inventory = Main.playerInventory, slot0 = Pilot.inventory[0].ModItem?.Name });
            Pilot.selectedItem = 0;
        }

        // Stage 0: Initial state & baseline melee speed
        if (_oathStage == 0)
        {
            if (_oathStageTick == 6)
            {
                bool initOk = dp.SelectedLegion == LegionId.SpaceWolves
                    && op.CompletedCount == 0
                    && !op.Honored(LegionId.SpaceWolves)
                    && op.Progress(LegionId.SpaceWolves) == 0
                    && op.Target(LegionId.SpaceWolves) == 14
                    && !string.IsNullOrWhiteSpace(op.Objective(LegionId.SpaceWolves))
                    && !string.IsNullOrWhiteSpace(op.Reward(LegionId.SpaceWolves));
                _meleeSpeedBaseline = Pilot.GetAttackSpeed(DamageClass.Melee);
                Guard.RecordCheck("oath_initial_state", initOk,
                    $"selected={dp.SelectedLegion}, completed={op.CompletedCount}, honored={op.Honored(LegionId.SpaceWolves)}, progress={op.Progress(LegionId.SpaceWolves)}/{op.Target(LegionId.SpaceWolves)}, baseMeleeSpd={_meleeSpeedBaseline:0.00}");

                // Enter Stage 1: Trial mode must NOT grant oath progress
                LegionDebugApi.UnlockAll(Pilot, true);
                SpawnOathMob(46, hp: 55, defense: 8);
                SpawnOathMob(54, hp: 55, defense: 8);
                Guard.RecordPreset("oath_trial_mobs",
                    "Spawned real non-test-tag PlagueMarine targets (55 HP) during Trial mode to prove Trial kills cannot farm oath progress",
                    new { count = 2, hp = 55 });
                _oathStage = 1;
                _oathStageTick = 0;
            }
            return;
        }

        // Stage 1: Kill 2 mobs during Trial mode, then damage 1 mob in Trial -> disable Trial -> finish killing tainted mob
        if (_oathStage == 1)
        {
            _aimWorld = _origin + new Vector2(50, -20);
            bool anyAlive = _oathMobs.Any(n => n.active);
            if (_oathStageTick <= 120 && anyAlive)
            {
                _ctrlUse = true;
                return;
            }

            if (_oathTrialTaintNpc == null)
            {
                ResetControls();
                bool trialZero = !anyAlive && op.Progress(LegionId.SpaceWolves) == 0
                    && op.CompletedCount == 0 && !op.Honored(LegionId.SpaceWolves);
                _oathTrialBlockedOk = trialZero;

                // Now spawn 1 NPC, damage it in Trial mode, disable Trial, then finish killing it
                _oathMobs.Clear();
                _oathTrialTaintNpc = SpawnOathMob(48, hp: 180, defense: 8);
                _oathStage = 2;
                _oathStageTick = 0;
            }
            return;
        }

        // Stage 2: Tainted-by-Trial NPC must remain blocked even after exiting Trial mode
        if (_oathStage == 2)
        {
            _aimWorld = _origin + new Vector2(48, -20);
            if (LegionDebugApi.GetSnapshot(Pilot).DebugUnlockAll)
            {
                _ctrlUse = true;
                if (!_oathTrialTaintNpc.active || _oathTrialTaintNpc.life < _oathTrialTaintNpc.lifeMax)
                {
                    ResetControls();
                    LegionDebugApi.UnlockAll(Pilot, false);
                }
                return;
            }

            if (_oathTrialTaintNpc.active && _oathStageTick < 180)
            {
                _ctrlUse = true;
                return;
            }

            ResetControls();
            _oathTaintBlockedOk = !_oathTrialTaintNpc.active && !LegionDebugApi.GetSnapshot(Pilot).DebugUnlockAll
                && op.Progress(LegionId.SpaceWolves) == 0 && op.CompletedCount == 0;
            Guard.RecordCheck("oath_trial_no_progress_and_taint_guard",
                _oathTrialBlockedOk && _oathTaintBlockedOk,
                $"trialZero={_oathTrialBlockedOk}, taintZero={_oathTaintBlockedOk}, progress={op.Progress(LegionId.SpaceWolves)}, completed={op.CompletedCount}");

            // Stage 3: Wave 1 of real oath progression
            _oathMobs.Clear();
            for (int i = 0; i < 4; i++)
                SpawnOathMob(44 + i * 6, hp: 192, defense: 8);
            _oathWavesSpawned = 1;
            Guard.RecordPreset("oath_real_combat_waves",
                "Spawned real non-test-tag PlagueMarine targets (192 HP, 8 DEF) to survive the opening swing and receive Bleed inside isolated test arena for SpaceWolves close bleeding-kill Oath progression",
                new { perWave = 4, hp = 192, defense = 8, targetKills = 14 });

            _oathStage = 3;
            _oathStageTick = 0;
            return;
        }

        // The same NPC pool slot may immediately be reused by a critter,
        // a natural spawn or a particle NPC after the real target dies.
        if (_oathStage is 3 or 4)
            _oathMobs.RemoveAll(n => !n.active || n.ModNPC?.Name != "PlagueMarine" || n.lifeMax != 192);
        if (_oathStage == 4 && _oathStageTick % 90 == 0)
            Guard.Log("oath_throughput", new {
                _oathWavesSpawned, stageTick = _oathStageTick, progress = op.Progress(LegionId.SpaceWolves),
                pilot = new { x = Pilot.Bottom.X - _origin.X, y = Pilot.Bottom.Y - _origin.Y,
                    Pilot.itemAnimation, Pilot.controlUseItem, held = Pilot.HeldItem?.ModItem?.Name, Pilot.statLife, Pilot.dead,
                    Pilot.selectedItem, slotZero = Pilot.inventory[0].Name, inventoryOpen = Main.playerInventory, Pilot.CCed },
                targets = _oathMobs.Select(n => new { n.whoAmI, n.life, n.active, type = n.ModNPC?.Name,
                    n.dontTakeDamage, x = n.Bottom.X - _origin.X, y = n.Bottom.Y - _origin.Y }).ToArray()
            });

        // Stage 3: Complete Wave 1 -> verify partial progress + switching preserves progress
        if (_oathStage == 3)
        {
            _aimWorld = _origin + new Vector2(52, -20);
            bool anyAlive = _oathMobs.Any(n => n.active);
            if (anyAlive && _oathStageTick < 180)
            {
                _ctrlUse = true;
                return;
            }

            ResetControls();
            _oathMidProgress = op.Progress(LegionId.SpaceWolves);
            dp.RequestSelectLegion(LegionId.Salamanders);
            int progWhileOther = op.Progress(LegionId.SpaceWolves);
            dp.RequestSelectLegion(LegionId.SpaceWolves);
            int progAfterReturn = op.Progress(LegionId.SpaceWolves);
            _oathMidSwitchPreserved = _oathMidProgress > 0 && _oathMidProgress < 14
                && progWhileOther == _oathMidProgress && progAfterReturn == _oathMidProgress;

            Guard.RecordCheck("oath_partial_progress_and_switch_preserve", _oathMidSwitchPreserved,
                $"midProgress={_oathMidProgress}/14, whileSalamanders={progWhileOther}, afterReturn={progAfterReturn}");

            _oathMobs.Clear();
            _oathStage = 4;
            _oathStageTick = 0;
            return;
        }

        // Stage 4: Continue real waves until SpaceWolves Oath is Honored (14/14)
        if (_oathStage == 4)
        {
            if (Vector2.DistanceSquared(Pilot.Bottom, _origin) > 4 * 4)
                ResetPlayerPosition(); // keep the measured strikes within 10 tiles
            _aimWorld = _origin + new Vector2(52, -20);
            if (op.Honored(LegionId.SpaceWolves))
            {
                ResetControls();
                ClearArenaEntities();
                bool doneOk = op.Honored(LegionId.SpaceWolves)
                    && op.CompletedCount == 1
                    && op.Progress(LegionId.SpaceWolves) == op.Target(LegionId.SpaceWolves)
                    && op.IsActiveBonus(LegionId.SpaceWolves)
                    && !op.Honored(LegionId.Ultramarines);
                Guard.RecordCheck("oath_completion_and_public_api", doneOk,
                    $"honoredSW={op.Honored(LegionId.SpaceWolves)}, honoredUM={op.Honored(LegionId.Ultramarines)}, completedCount={op.CompletedCount}, progress={op.Progress(LegionId.SpaceWolves)}/{op.Target(LegionId.SpaceWolves)}, activeBonus={op.IsActiveBonus(LegionId.SpaceWolves)}, waves={_oathWavesSpawned}");
                Guard.RequestStill("07_oath_completed");

                _oathStage = 5;
                _oathStageTick = 0;
                return;
            }

            if (_oathStageTick > 940 || _oathWavesSpawned >= 8 && !_oathMobs.Any(n => n.active))
            {
                ResetControls();
                Guard.RecordCheck("oath_completion_and_public_api", false,
                    $"Failed to reach Honored within cap: progress={op.Progress(LegionId.SpaceWolves)}/{op.Target(LegionId.SpaceWolves)}, waves={_oathWavesSpawned}");
                _oathStage = 5;
                _oathStageTick = 0;
                return;
            }

            bool anyAlive = _oathMobs.Any(n => n.active);
            if (!anyAlive)
            {
                _oathMobs.Clear();
                int needed = Math.Clamp(op.Target(LegionId.SpaceWolves) - op.Progress(LegionId.SpaceWolves), 1, 4);
                for (int i = 0; i < needed; i++)
                    SpawnOathMob(44 + i * 6, hp: 192, defense: 8);
                _oathWavesSpawned++;
            }
            _ctrlUse = true;
            return;
        }

        // Stage 5: Verify SpaceWolves Honored Rewards (+12% melee speed, Frostburn on hit, +4 HP close-kill heal)
        if (_oathStage == 5)
        {
            if (_oathStageTick == 4)
            {
                _meleeSpeedHonored = Pilot.GetAttackSpeed(DamageClass.Melee);
                _oathFrostTarget = SpawnPinnedTarget(46, 0, 8000, defense: 10);
            }
            else if (_oathStageTick is >= 6 and <= 30 && !_oathFrostburnApplied)
            {
                _aimWorld = _origin + new Vector2(46, -20);
                _ctrlUse = true;
                if (_oathFrostTarget != null && _oathFrostTarget.active && _oathFrostTarget.HasBuff(BuffID.Frostburn))
                {
                    _oathFrostburnApplied = true;
                    ResetControls();
                }
            }
            else if (_oathStageTick == 34)
            {
                ResetControls();
                ClearArenaEntities();
                Pilot.statLife = Pilot.statLifeMax2 - 40;
                _oathHealBeforeHp = Pilot.statLife;
                _oathHealMaxHp = Pilot.statLife;
                SpawnOathMob(46, hp: 122, defense: 6);
            }
            else if (_oathStageTick is >= 36 and <= 110)
            {
                _aimWorld = _origin + new Vector2(46, -20);
                if (Pilot.statLife > _oathHealMaxHp) _oathHealMaxHp = Pilot.statLife;
                if (_oathMobs.Any(n => n.active))
                {
                    _ctrlUse = true;
                }
                else
                {
                    ResetControls();
                    if (_oathHealMaxHp - _oathHealBeforeHp >= 4)
                        _oathHealObserved = true;
                    if (_oathStageTick >= 66)
                    {
                        bool speedOk = _meleeSpeedHonored >= _meleeSpeedBaseline + 0.11f;
                        Guard.RecordCheck("oath_reward_effects_active",
                            speedOk && _oathFrostburnApplied && _oathHealObserved,
                            $"meleeSpd={_meleeSpeedBaseline:0.00}->{_meleeSpeedHonored:0.00}, frostburn={_oathFrostburnApplied}, heal={_oathHealBeforeHp}->{_oathHealMaxHp}");

                        // Switch to non-honored Ultramarines to prove reward turns OFF on switch
                        dp.RequestSelectLegion(LegionId.Ultramarines);
                        _oathStage = 6;
                        _oathStageTick = 0;
                    }
                }
            }
            else if (_oathStageTick > 110)
            {
                ResetControls();
                bool speedOk = _meleeSpeedHonored >= _meleeSpeedBaseline + 0.11f;
                Guard.RecordCheck("oath_reward_effects_active",
                    speedOk && _oathFrostburnApplied && _oathHealObserved,
                    $"meleeSpd={_meleeSpeedBaseline:0.00}->{_meleeSpeedHonored:0.00}, frostburn={_oathFrostburnApplied}, heal={_oathHealBeforeHp}->{_oathHealMaxHp}");
                dp.RequestSelectLegion(LegionId.Ultramarines);
                _oathStage = 6;
                _oathStageTick = 0;
            }
            return;
        }

        // Stage 6: Switch isolation + Armor guard + TagCompound persistence + K Codex Menu Screenshot
        if (_oathStage == 6)
        {
            if (_oathStageTick == 4)
            {
                float speedOnUm = Pilot.GetAttackSpeed(DamageClass.Melee);
                bool offOnUm = !op.IsActiveBonus(LegionId.SpaceWolves)
                    && !op.IsActiveBonus(LegionId.Ultramarines)
                    && speedOnUm <= _meleeSpeedHonored - 0.09f
                    && op.Honored(LegionId.SpaceWolves)
                    && op.CompletedCount == 1;

                // Switch back to SpaceWolves
                dp.RequestSelectLegion(LegionId.SpaceWolves);
                _oathSwitchIsolationOk = offOnUm;
            }
            else if (_oathStageTick == 8)
            {
                float speedBackSw = Pilot.GetAttackSpeed(DamageClass.Melee);
                bool backOnSw = op.IsActiveBonus(LegionId.SpaceWolves) && speedBackSw >= _meleeSpeedBaseline + 0.11f;
                _oathSwitchIsolationOk = _oathSwitchIsolationOk && backOnSw;

                // Temporarily unequip armor to verify reward requires Power Armor
                UnequipArmor();
            }
            else if (_oathStageTick == 12)
            {
                _oathArmorGuardOk = !op.IsActiveBonus(LegionId.SpaceWolves);
                EquipArmor("Astartes");

                // Verify SaveData persistence format on in-memory TagCompound
                var tag = new TagCompound();
                op.SaveData(tag);
                int mask = tag.GetInt("oathHonoredMask");
                int[] prog = tag.GetIntArray("oathProgress");
                _oathSaveRoundTripOk = (mask & (1 << (int)LegionId.SpaceWolves)) != 0
                    && prog.Length > (int)LegionId.SpaceWolves
                    && prog[(int)LegionId.SpaceWolves] == 14;

                Guard.RecordCheck("oath_switch_armor_and_save_isolation",
                    _oathSwitchIsolationOk && _oathArmorGuardOk && _oathSaveRoundTripOk,
                    $"switchIsolation={_oathSwitchIsolationOk}, unarmoredInactive={_oathArmorGuardOk}, saveRoundTrip={_oathSaveRoundTripOk}");
            }
            else if (_oathStageTick == 18)
            {
                // Open K Codex menu with SpaceWolves honored & selected
                LegionDebugApi.OpenUi();
            }
            else if (_oathStageTick == 32)
            {
                bool uiOpen = LegionDebugApi.IsUiOpen;
                if (uiOpen) Guard.RequestStill("08_codex_k_menu_oath");
            }
            else if (_oathStageTick == 40)
            {
                bool wasOpen = LegionDebugApi.IsUiOpen;
                LegionDebugApi.CloseUi();
                bool closed = !LegionDebugApi.IsUiOpen;
                Guard.RecordCheck("oath_codex_k_menu_screenshot", wasOpen && closed,
                    $"opened={wasOpen}, closed={closed}, completedCount={op.CompletedCount}, honoredSW={op.Honored(LegionId.SpaceWolves)}");
                SetPhase("trophy_vigil_prism");
            }
        }
    }

    // =========================================================================
    // PILLAR 3A: VigilPrism (LMB Direct + RMB 2 Mirrors + LMB Crossfire)
    // =========================================================================

    private void TickVigilPrism()
    {
        Pilot.statMana = Pilot.statManaMax2;
        Pilot.manaRegenDelay = 0;

        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            EquipArmor("Astartes");
            HoldItem("VigilPrism");
            ResetPlayerPosition(0);
            SpawnPinnedTarget(210, 0, 20000, defense: 14);
            _vigilMirrorsSpawned = _vigilDirectBeams = _vigilRefractBeams = _vigilConvergentBeams = 0;
            _vigilHits = _vigilDamage = 0;
            _vigilShadowFlameSeen = _vigilStillTaken = false;
        }

        // Stage 1: LMB direct beam at target
        if (_phaseTick is >= 6 and <= 11)
        {
            _aimWorld = _origin + new Vector2(210, -24);
            if (_phaseTick is 8 or 9) _ctrlUse = true;
            else _ctrlUse = false;
        }
        // Stage 2A: RMB deploy Mirror 1 at (120, -90)
        else if (_phaseTick is >= 36 and <= 42)
        {
            _aimWorld = _origin + new Vector2(120, -90);
            if (_phaseTick is 38 or 39) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            else ResetControls();
        }
        // Stage 2B: RMB deploy Mirror 2 at (260, -100) after 14t mirror cooldown
        else if (_phaseTick is >= 68 and <= 74)
        {
            _aimWorld = _origin + new Vector2(260, -100);
            if (_phaseTick is 70 or 71) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            else ResetControls();
        }
        // Stage 3: LMB aimed at Mirror 1 -> refracts & relays to Mirror 2 convergent crossfire!
        else if (_phaseTick is >= 100 and <= 106)
        {
            _aimWorld = _origin + new Vector2(120, -90);
            if (_phaseTick is 102 or 103) { _ctrlUse = true; _ctrlRight = false; _ctrlAlt = false; }
            else ResetControls();
        }
        else if (_phaseTick == 109 && !_vigilStillTaken)
        {
            _vigilStillTaken = true;
            Guard.RequestStill("09_trophy_vigil_prism");
        }
        else if (_phaseTick == 132)
        {
            bool ok = _vigilMirrorsSpawned >= 2
                && _vigilDirectBeams >= 1
                && _vigilRefractBeams >= 1
                && _vigilConvergentBeams >= 1
                && _vigilHits >= 2
                && _vigilDamage > 0
                && _vigilShadowFlameSeen;
            Guard.RecordCheck("trophy_vigil_prism_lmb_rmb", ok,
                $"mirrors={_vigilMirrorsSpawned}, beams(d0={_vigilDirectBeams},d1={_vigilRefractBeams},d2={_vigilConvergentBeams}), hits={_vigilHits}, dmg={_vigilDamage}, shadowFlame={_vigilShadowFlameSeen}");
            SetPhase("trophy_brood_mortar");
        }
    }

    // =========================================================================
    // PILLAR 3B: BroodMortar (LMB Spore Pods + Ripen + RMB Synaptic Detonation)
    // =========================================================================

    private void TickBroodMortar()
    {
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            HoldItem("BroodMortar");
            ResetPlayerPosition(0);
            // Plague Marines are explicitly immune to Venom, even if Ichor lands.
            var organic = SpawnPinnedTarget(165, 0, 20000, defense: 14, npc: "Berserker");
            Guard.RecordPreset("brood_organic_target", "Stationary Berserker for the pod and toxin checks",
                new { hp = organic.lifeMax, venomImmune = organic.buffImmune[BuffID.Venom] });
            _broodPodsSpawned = _broodBlastsSpawned = _broodGlobsSpawned = 0;
            _broodPodHits = _broodBlastHits = _broodDamage = 0;
            _broodVenomSeen = _broodIchorSeen = _broodStillTaken = _broodEmptyRmbBlocked = false;
        }

        // Lob 3 spore pods via LMB (useTime = 26)
        if (_phaseTick is (>= 8 and <= 12) or (>= 40 and <= 44) or (>= 72 and <= 76))
        {
            _aimWorld = _origin + new Vector2(165, -36);
            if (_phaseTick is 10 or 11 or 42 or 43 or 74 or 75) _ctrlUse = true;
            else ResetControls();
        }
        // Wait for pods to latch/anchor & ripen (>= 36 ticks) then RMB Synaptic Detonation
        else if (_phaseTick is >= 132 and <= 138)
        {
            _aimWorld = _origin + new Vector2(165, -24);
            if (_phaseTick is 134 or 135) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            else ResetControls();
        }
        else if (_phaseTick == 165)
        {
            // Verify empty-pod RMB guard once all pods have detonated
            Pilot.altFunctionUse = 2;
            bool canUseEmptyRmb = Pilot.HeldItem.ModItem is BroodMortar bm && bm.CanUseItem(Pilot);
            Pilot.altFunctionUse = 0;
            _broodEmptyRmbBlocked = !canUseEmptyRmb;

            bool ok = _broodPodsSpawned >= 3
                && _broodBlastsSpawned >= 3
                && _broodGlobsSpawned >= 1
                && _broodPodHits >= 1
                && _broodBlastHits >= 1
                && _broodDamage > 0
                && _broodVenomSeen
                && _broodEmptyRmbBlocked;
            Guard.RecordCheck("trophy_brood_mortar_lmb_rmb", ok,
                $"pods={_broodPodsSpawned}, blasts={_broodBlastsSpawned}, globs={_broodGlobsSpawned}, podHits={_broodPodHits}, blastHits={_broodBlastHits}, dmg={_broodDamage}, venom={_broodVenomSeen}, ichor={_broodIchorSeen}, emptyRmbBlocked={_broodEmptyRmbBlocked}");
            SetPhase("trophy_oath_glaive");
        }
    }

    // =========================================================================
    // PILLAR 3C: OathGlaive (LMB Combo + RMB Throw/Recall + Catch Oath Sever)
    // =========================================================================

    private void TickOathGlaive()
    {
        var tp = Pilot.GetModPlayer<TrophyPlayer>();

        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            HoldItem("OathGlaive");
            ResetPlayerPosition(0);
            SpawnPinnedTarget(76, 0, 20000, defense: 14);
            SpawnPinnedTarget(220, 0, 20000, defense: 14);
            _glaiveSwingSteps.Clear();
            _glaiveSwingHits = _glaiveSwingDmg = 0;
            _glaiveThrowSpawned = _glaiveThrowHits = _glaiveThrowDmg = 0;
            _glaiveSeverSpawned = _glaiveWaveSpawned = _glaiveSeverWaveHits = _glaiveSeverWaveDmg = 0;
            _glaiveSnapRecallSeen = _glaiveSurgeGranted = _glaiveSurgeConsumed = _glaiveWaveStillTaken = false;
        }

        // Stage 1: LMB twin-tempo melee combo (step 0 Cleave -> step 1 Thrust)
        if (_phaseTick is >= 8 and <= 60)
        {
            _aimWorld = _origin + new Vector2(82, -22);
            _ctrlUse = true;
            _ctrlRight = false;
            _ctrlAlt = false;
        }
        else if (_phaseTick == 61)
        {
            ResetControls();
        }
        // Stage 2: RMB Throw -> mid-flight Snap Recall -> Catch grants Oath Surge
        else if (_phaseTick is >= 84 and <= 90)
        {
            _aimWorld = _origin + new Vector2(220, -24);
            if (_phaseTick is 86 or 87) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            else ResetControls();
        }
        else if (_phaseTick == 96)
        {
            Guard.RequestStill("11_trophy_oath_glaive_throw");
        }
        else if (_phaseTick is >= 98 and <= 104)
        {
            _aimWorld = _origin + new Vector2(220, -24);
            if (_phaseTick is 100 or 101) { _ctrlUse = true; _ctrlRight = true; _ctrlAlt = true; }
            else ResetControls();
        }

        // Monitor active throw for Snap Recall phase (ai[0] == 3) and catch surge
        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.owner == Pilot.whoAmI && p.ModProjectile is OathGlaiveThrowProj && p.ai[0] >= 2.5f)
                _glaiveSnapRecallSeen = true;
        }
        if (tp.HasOathSurge) _glaiveSurgeGranted = true;

        // Stage 3: Once caught and Oath Surge active, LMB triggers Oath Sever (step 2) + OathWaveProj
        if (_phaseTick is >= 140 and <= 148)
        {
            _aimWorld = _origin + new Vector2(140, -22);
            if (_phaseTick is 142 or 143) { _ctrlUse = true; _ctrlRight = false; _ctrlAlt = false; }
            else ResetControls();
        }
        else if (_phaseTick == 175)
        {
            _glaiveSurgeConsumed = _glaiveSurgeGranted && !tp.HasOathSurge;
            bool comboOk = _glaiveSwingSteps.Contains(0) && _glaiveSwingSteps.Contains(1) && _glaiveSwingHits >= 2;
            bool throwOk = _glaiveThrowSpawned >= 1 && _glaiveSnapRecallSeen && _glaiveThrowHits >= 1 && _glaiveSurgeGranted;
            bool severOk = _glaiveSeverSpawned >= 1 && _glaiveWaveSpawned >= 1 && _glaiveSeverWaveHits >= 1 && _glaiveSurgeConsumed;

            Guard.RecordCheck("trophy_oath_glaive_lmb_rmb", comboOk && throwOk && severOk,
                $"steps=[{string.Join(",", _glaiveSwingSteps.OrderBy(x => x))}], swingHits={_glaiveSwingHits}, throw={_glaiveThrowSpawned} (recall={_glaiveSnapRecallSeen}, hits={_glaiveThrowHits}), surge={_glaiveSurgeGranted}->{!tp.HasOathSurge}, sever={_glaiveSeverSpawned}, wave={_glaiveWaveSpawned}, severWaveHits={_glaiveSeverWaveHits}");
            SetPhase("cleanup");
        }
    }

    private void TickCleanup()
    {
        if (_phaseTick == 5)
        {
            ClearArenaEntities();
            bool controlAlive = _controlNpc != null && _controlNpc.active;
            Guard.RecordCheck("arena_cleanup_isolation", controlAlive, $"controlNpcAlive={controlAlive}");
            // Save only the run's private copy. The runner reopens it in a second process.
            _entered = false;
            var final = new { ticks = _tick };
            WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() =>
            {
                Guard.WriteResult(true, "Singleplayer Three Fronts B complete and saved", final);
                Main.instance.Exit();
            }));
        }
    }

    // =========================================================================
    // Input, Damage, Projectile & NPC Observation Hooks
    // =========================================================================

    internal void ApplyControls(Player player)
    {
        if (!Running || player.whoAmI != Main.myPlayer) return;
        var cursor = _aimWorld - Main.screenPosition;
        int mx = Math.Clamp((int)cursor.X, 4, Main.screenWidth - 5);
        int my = Math.Clamp((int)cursor.Y, 4, Main.screenHeight - 5);
        Main.mouseX = mx;
        Main.mouseY = my;
        PlayerInput.MouseX = mx;
        PlayerInput.MouseY = my;

        player.controlThrow = false;
        player.controlUseItem = _ctrlUse;
        player.controlUseTile = _ctrlRight;
        Main.mouseLeft = _ctrlUse;
        Main.mouseRight = _ctrlRight;
        player.controlJump = _ctrlJump;
        player.controlDown = _ctrlDown;
        player.controlLeft = _ctrlMoveLeft;
        player.controlRight = _ctrlMoveRight;

        if (_ctrlAlt && _ctrlUse && player.itemAnimation == 0)
            player.altFunctionUse = 1;
        if (!_ctrlUse) player.releaseUseItem = true;
        if (!_ctrlRight) Main.mouseRightRelease = true;
    }

    internal void ObserveModifyHurt(Player player, ref Player.HurtModifiers modifiers)
    {
        if (!Running || player.whoAmI != Main.myPlayer || !_captureNextHurtMod) return;
        _captureNextHurtMod = false;
        _capturedHurtMult = modifiers.IncomingDamageMultiplier.Value;
        _capturedHurtFlag = true;
    }

    internal void OnProjSpawn(Projectile p)
    {
        if (!Running || p.owner != Pilot.whoAmI || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;

        if (_phase == "trophy_vigil_prism")
        {
            if (p.ModProjectile is VigilMirrorProj) _vigilMirrorsSpawned++;
            else if (p.ModProjectile is VigilBeamProj)
            {
                int depth = (int)MathF.Round(p.ai[1]);
                if (depth == 0) _vigilDirectBeams++;
                else if (depth == 1) _vigilRefractBeams++;
                else if (depth >= 2) _vigilConvergentBeams++;
            }
        }
        else if (_phase == "trophy_brood_mortar")
        {
            if (p.ModProjectile is BroodPodProj) _broodPodsSpawned++;
            else if (p.ModProjectile is BroodBlastProj)
            {
                _broodBlastsSpawned++;
                if (!_broodStillTaken)
                {
                    _broodStillTaken = true;
                    Guard.RequestStill("10_trophy_brood_mortar");
                }
            }
            else if (p.ModProjectile is BroodGlobProj) _broodGlobsSpawned++;
        }
        else if (_phase == "trophy_oath_glaive")
        {
            if (p.ModProjectile is OathGlaiveSwingProj)
            {
                int step = (int)MathF.Round(p.ai[0]);
                if (step == 2) _glaiveSeverSpawned++;
                else _glaiveSwingSteps.Add(step);
            }
            else if (p.ModProjectile is OathGlaiveThrowProj) _glaiveThrowSpawned++;
            else if (p.ModProjectile is OathWaveProj)
            {
                _glaiveWaveSpawned++;
                if (!_glaiveWaveStillTaken)
                {
                    _glaiveWaveStillTaken = true;
                    Guard.RequestStill("12_trophy_oath_glaive_sever");
                }
            }
        }
    }

    internal void OnProjHitNpc(Projectile p, NPC target, NPC.HitInfo hit, int damage)
    {
        if (!Running || p.owner != Pilot.whoAmI || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;

        if (_phase == "counterplay_parry")
        {
            if (_parryStage == 0 && !_gotNormalMeleeHit)
            {
                _gotNormalMeleeHit = true;
                _normalMeleeDmg = damage;
                _normalMeleeCrit = hit.Crit;
            }
            else if (_parryStage == 1 && !_gotRiposteHit && _parryStageTick >= 14)
            {
                _gotRiposteHit = true;
                _riposteDmg = damage;
                _riposteHitCrit = hit.Crit;
            }
        }
        else if (_phase == "trophy_vigil_prism" && p.ModProjectile is VigilBeamProj)
        {
            _vigilHits++;
            _vigilDamage += damage;
            if (target.HasBuff(BuffID.ShadowFlame)) _vigilShadowFlameSeen = true;
        }
        else if (_phase == "trophy_brood_mortar")
        {
            if (p.ModProjectile is BroodPodProj) { _broodPodHits++; _broodDamage += damage; }
            else if (p.ModProjectile is BroodBlastProj or BroodGlobProj) { _broodBlastHits++; _broodDamage += damage; }
            if (target.HasBuff(BuffID.Venom)) _broodVenomSeen = true;
            if (target.HasBuff(BuffID.Ichor)) _broodIchorSeen = true;
        }
        else if (_phase == "trophy_oath_glaive")
        {
            if (p.ModProjectile is OathGlaiveSwingProj)
            {
                int step = (int)MathF.Round(p.ai[0]);
                if (step == 2) { _glaiveSeverWaveHits++; _glaiveSeverWaveDmg += damage; }
                else { _glaiveSwingHits++; _glaiveSwingDmg += damage; }
            }
            else if (p.ModProjectile is OathGlaiveThrowProj) { _glaiveThrowHits++; _glaiveThrowDmg += damage; }
            else if (p.ModProjectile is OathWaveProj) { _glaiveSeverWaveHits++; _glaiveSeverWaveDmg += damage; }
        }
    }

    internal void OnMeleeHitNpc(Item item, NPC target, NPC.HitInfo hit, int damage)
    {
        if (!Running || item.ModItem?.Mod.Name != "Warhammer40kMod") return;

        if (_phase == "counterplay_parry")
        {
            if (_parryStage == 0 && !_gotNormalMeleeHit)
            {
                _gotNormalMeleeHit = true;
                _normalMeleeDmg = damage;
                _normalMeleeCrit = hit.Crit;
            }
            else if (_parryStage == 1 && !_gotRiposteHit && _parryStageTick >= 14)
            {
                _gotRiposteHit = true;
                _riposteDmg = damage;
                _riposteHitCrit = hit.Crit;
            }
        }
    }

    internal bool IsPinnedTarget(NPC npc)
    {
        if (!Running) return false;
        if (ReferenceEquals(npc, _controlNpc)) return true;
        return _pinnedTargets.Contains(npc) || _oathMobs.Contains(npc);
    }

    public override void ModifyScreenPosition()
    {
        if (Running && _tick >= 10)
            Main.screenPosition = _camera - new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if (Running) matrix.Zoom = Vector2.One;
    }
}
