using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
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
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace WrathCheck;

public sealed class SingleLab : ModSystem
{
    internal static SingleLab Current;
    private static WrathGuard Guard => WrathGuard.Instance;
    private static Player Pilot => Main.LocalPlayer;

    private bool _selected, _entered;
    private int _menuTicks, _tick;
    private string _phase = "init";
    private int _phaseTick;
    private Vector2 _origin, _camera;
    private NPC _controlNpc;
    private readonly List<NPC> _targets = new();

    // Real control state applied in ModPlayer.SetControls
    private bool _ctrlUse, _ctrlRight, _ctrlJump, _ctrlDown, _ctrlMount, _ctrlAlt;
    private bool _ctrlMoveLeft, _ctrlMoveRight;
    private Vector2 _aimWorld;

    // Armor donning / jumpjets / dash / dive telemetry
    private bool _astartesDonStarted, _astartesDonFinished;
    private float _astartesDonMaxProg;
    private bool _jumpJetsObserved;
    private float _jumpStartY, _jumpMinY;
    private bool _dashTriggered, _dashFinished, _dashCooldownSeen;
    private float _dashFuelBefore, _dashFuelMin;
    private int _dashWakeProjs, _dashWakeHits, _dashWakeDamage;
    private bool _diveTelegraphSeen, _diveDescendSeen, _diveRecoverySeen, _diveCooldownSeen;
    private int _diveSlamProjs, _diveRippleProjs, _diveHits, _diveDamage;
    private bool _termDonStarted, _termDonFinished;

    // Chainsword telemetry
    private readonly HashSet<int> _chainSlashSteps = new();
    private int _chainComboHits, _chainComboDamage;
    private int _sawProjs, _sawHits, _sawDamage;
    private float _chainMaxRev, _chainRevBeforeRipper;
    private bool _chainRipperReadySeen, _chainBleedSeen;
    private int _ripperProjs, _ripperHits, _ripperDamage;

    // Bolter telemetry
    private int _bolterAmmoBefore, _bolterPrimaryShots, _bolterPrimaryHits, _bolterPrimaryDets, _bolterPrimaryDetHits;
    private int _burstAmmoBefore, _burstShots, _burstStandardCount, _burstKrakenCount, _burstKrakenDets, _burstHits, _burstDamage;
    private int _lowAmmoShots, _lowAmmoKrakenCount;
    private int _bolterSubStage; // 0=primary, 1=burst, 2=low_ammo

    // ThunderHammer telemetry
    private int _hammerSubStage; // 0=charge, 1=leap
    private float _hammerMaxChargeSeen;
    private bool _hammerChargeSmashSeen, _hammerLeapPhaseSeen, _hammerLeapSmashSeen, _hammerSurgeCdSeen;
    private int _hammerChargeImpacts, _hammerChargeWaves, _hammerChargeArcs, _hammerChargeHits, _hammerChargeDamage;
    private int _hammerLeapProjs, _hammerLeapImpacts, _hammerLeapWaves, _hammerLeapHits, _hammerLeapDamage;

    // Walkers telemetry
    private bool _dreadMounted, _dreadHealed, _dreadEjected, _dreadTouchdownPulse, _dreadHeRound, _dreadMicroBurst, _dreadHeatSeen;
    private bool _dreadDropSlamSeen, _dreadDropSlamPulse;
    private int _dreadGroundSlamPulse, _dreadGroundSlamHits, _dreadDropSlamHits, _dreadSubStage; // 0=primary, 1=ground_slam, 2=drop_slam
    private bool _knightMounted, _knightEjected, _knightTouchdownPulse, _knightSalvoActiveSeen;
    private int _cannonShots, _cannonHits;
    private readonly HashSet<uint> _knightSalvoSpawnTicks = new();
    private int _knightSalvoRockets, _knightSalvoBlasts, _knightSalvoHits;

    // Support & Multi-stage Orbital telemetry
    private int _inboundCount, _airstrikeRockets, _airstrikeBlasts, _airstrikeHits;
    private bool _supplyCrateSeen;
    private bool _orbitalMarked, _orbitalConfirmed;
    private bool _orbitalSawDesignation, _orbitalSawChargeUp, _orbitalSawBeam, _orbitalSawEmbers;
    private int _orbitalMaxAge, _orbitalLanceProjs, _orbitalCollarProjs, _orbitalColumnHits, _orbitalCollarHits;
    private int _orbitalColumnDamage, _orbitalCollarDamage;
    private NPC _orbitalColumnNpc, _orbitalCollarNpc;

    // Legions sample telemetry
    private int _legionProjs, _legionHits, _legionDamage;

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
        ResetControls();
        Guard.Log("phase", new { next, tick = _tick });
    }

    private void ResetControls()
    {
        _ctrlUse = _ctrlRight = _ctrlJump = _ctrlDown = _ctrlMount = _ctrlAlt = false;
        _ctrlMoveLeft = _ctrlMoveRight = false;
        _aimWorld = _origin + new Vector2(160, -24);
    }

    private void ClearTargetsAndShots()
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
        _targets.Clear();
    }

    private NPC SpawnTarget(float dx, float dy = 0, int hp = 8000)
    {
        int type = Reflect.NpcType("PlagueMarine");
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)(_origin.X + dx), (int)(_origin.Y + dy), type);
        if (slot >= Main.maxNPCs) throw new InvalidOperationException("No NPC slot available");
        var n = Main.npc[slot];
        n.Bottom = _origin + new Vector2(dx, dy);
        n.life = n.lifeMax = hp;
        n.damage = n.defDamage = 0;
        n.knockBackResist = 0f;
        n.velocity = Vector2.Zero;
        n.direction = n.spriteDirection = -1;
        _targets.Add(n);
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

    private void ResetPlayerPosition(float dx = 0)
    {
        Pilot.Bottom = _origin + new Vector2(dx, 0);
        Pilot.fallStart = (int)(_origin.Y / 16);
        Pilot.velocity = Vector2.Zero;
        Pilot.ChangeDir(1);
    }

    private static bool HasCjk(string s) => !string.IsNullOrEmpty(s) && s.Any(c => c >= '\u4e00' && c <= '\u9fff');

    private void SetupArena()
    {
        int x = Main.spawnTileX + 140;
        int y = (int)Main.worldSurface - 32;
        if (!WorldGen.InWorld(x, y, 100)) throw new InvalidOperationException("Arena out of world bounds");
        _origin = new Vector2(x * 16 + 8, y * 16);
        _camera = _origin + new Vector2(120, -100);
        bool night = Environment.GetEnvironmentVariable("WRATH_NIGHT") == "1";
        bool reduced = Environment.GetEnvironmentVariable("WRATH_REDUCED") == "1";
        Main.dayTime = !night;
        Main.time = night ? 16200 : 36000;
        var opts = ModContent.GetInstance<BattleOptions>();
        Guard.RecordCheck("visual_options", opts.ReduceFlashes == reduced && opts.CameraImpulse == (reduced ? 0 : 65),
            $"night={night}, reduced={opts.ReduceFlashes}, shake={opts.CameraImpulse}");
        Main.raining = false;
        Main.rainTime = 0;
        Main.mapStyle = 0;
        Main.GameZoomTarget = 1f;
        Main.hideUI = false;

        for (int i = x - 80; i <= x + 80; i++)
        {
            for (int j = y - 55; j <= y + 4; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                if (j >= y)
                {
                    t.HasTile = true;
                    t.TileType = (ushort)(j == y ? TileID.Grass : TileID.Dirt);
                }
            }
        }
        for (int i = x - 78; i <= x + 78; i++)
            WorldGen.SquareTileFrame(i, y);

        for (int dx = -16; dx <= 28; dx += 8)
            WorldGen.PlaceTile(x + dx, y - 1, TileID.Torches, true, true);

        if (Pilot.mount.Active) Pilot.mount.Dismount(Pilot);
        UnequipArmor();
        Pilot.ConsumedLifeCrystals = 15;
        Pilot.ConsumedManaCrystals = 9;
        Pilot.statLife = Pilot.statLifeMax = 400;
        Pilot.statMana = Pilot.statManaMax = 200;
        ResetPlayerPosition();

        // Control NPC far left to verify cleanup does not delete unrelated world NPCs
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), x * 16 - 480, y * 16, Reflect.NpcType("TzeentchBlueHorror"));
        if (slot < Main.maxNPCs)
        {
            _controlNpc = Main.npc[slot];
            _controlNpc.dontTakeDamage = true;
            _controlNpc.velocity = Vector2.Zero;
        }
        Guard.Log("arena_ready", new { x, y, screenW = Main.screenWidth, screenH = Main.screenHeight, hasFocus = Main.hasFocus });
    }

    private void RunRegistryAndLocalizationCheck()
    {
        var mod = ModLoader.GetMod("Warhammer40kMod");
        var items = mod.GetContent<ModItem>().OrderBy(i => i.Name, StringComparer.Ordinal).ToArray();
        var npcs = mod.GetContent<ModNPC>().OrderBy(n => n.Name, StringComparer.Ordinal).ToArray();
        var buffs = mod.GetContent<ModBuff>().OrderBy(b => b.Name, StringComparer.Ordinal).ToArray();
        var mounts = mod.GetContent<ModMount>().OrderBy(m => m.Name, StringComparer.Ordinal).ToArray();
        var projs = mod.GetContent<ModProjectile>().OrderBy(p => p.Name, StringComparer.Ordinal).ToArray();
        var keybinds = Reflect.GetWarhammerKeybinds().ToArray();
        var recipes = Main.recipe.Take(Recipe.numRecipes)
            .Where(r => r.createItem.ModItem?.Mod == mod && !r.Disabled).ToArray();

        string lang = Language.ActiveCulture.Name;
        var rawKeys = new List<string>();
        foreach (var i in items)
            if (string.IsNullOrWhiteSpace(i.DisplayName.Value) || i.DisplayName.Value.StartsWith("Mods."))
                rawKeys.Add("Item:" + i.Name);
        foreach (var n in npcs)
            if (string.IsNullOrWhiteSpace(n.DisplayName.Value) || n.DisplayName.Value.StartsWith("Mods."))
                rawKeys.Add("NPC:" + n.Name);
        foreach (var b in buffs)
            if (string.IsNullOrWhiteSpace(b.DisplayName.Value) || b.DisplayName.Value.StartsWith("Mods."))
                rawKeys.Add("Buff:" + b.Name);
        foreach (var p in projs)
            if (string.IsNullOrWhiteSpace(p.DisplayName.Value) || p.DisplayName.Value.StartsWith("Mods."))
                rawKeys.Add("Proj:" + p.Name);

        int zhItems = items.Count(i => HasCjk(i.DisplayName.Value));
        int zhNpcs = npcs.Count(n => HasCjk(n.DisplayName.Value));
        bool langOk = lang == Guard.ExpectedLang && rawKeys.Count == 0 &&
                      (lang != "zh-Hans" || (zhItems >= items.Length - 2 && zhNpcs >= npcs.Length - 1));

        string[] coreKeys =
        {
            "Manual.Title", "HUD.Hive", "Support.Marked", "Support.DropSlam", "Support.SalvoFiring",
            "DebugPanel.WrathTab", "DebugPanel.WrathNoSpace",
            "ArmorHud.Thruster", "ArmorHud.Reactor",
            "TacticalHud.ChainRipper", "TacticalHud.HammerSurge",
            "Doctrines.UI.Title", "Doctrines.UI.Trial", "Doctrines.UI.EndTrial", "Doctrines.Msg.Status",
            "Keybinds.LegionArt.DisplayName", "Keybinds.LegionCodex.DisplayName",
            "Items.Bolter.DisplayName", "Items.Chainsword.DisplayName", "Items.ThunderHammer.DisplayName",
            "Items.DreadnoughtCore.DisplayName", "Items.KnightCore.DisplayName", "Items.OrbitalTargeter.DisplayName"
        };
        var missingCore = coreKeys.Where(k =>
        {
            string val = Language.GetTextValue("Mods.Warhammer40kMod." + k);
            return string.IsNullOrWhiteSpace(val) || val.StartsWith("Mods.") || (lang == "zh-Hans" && !HasCjk(val));
        }).ToArray();

        bool verOk = mod.Version.ToString() switch
        {
            "1.1.0" => items.Length == 60 && recipes.Length == 49,
            "1.2.0" => items.Length == 63 && recipes.Length == 50 && npcs.Length == 26 && projs.Length == 39,
            "2.0.0" => items.Length == 291 && recipes.Length == 259 && npcs.Length == 57 && projs.Length == 231
                       && buffs.Length == 68 && mounts.Length == 5 && keybinds.Length == 10
                       && (lang != "zh-Hans" || (zhItems == items.Length && zhNpcs == npcs.Length)),
            _ => false
        };
        Guard.RecordCheck("registry_localization", verOk && langOk && missingCore.Length == 0,
            $"ver={mod.Version}, lang={lang}, items={items.Length} (zh={zhItems}), npcs={npcs.Length} (zh={zhNpcs}), buffs={buffs.Length}, mounts={mounts.Length}, keybinds={keybinds.Length}, projs={projs.Length}, recipes={recipes.Length}, rawKeys={rawKeys.Count} [{string.Join(",", rawKeys.Take(5))}], missingCore={missingCore.Length} [{string.Join(",", missingCore.Take(5))}]");

        var catalog = new
        {
            version = mod.Version.ToString(),
            language = lang,
            counts = new { items = items.Length, npcs = npcs.Length, buffs = buffs.Length, mounts = mounts.Length, projectiles = projs.Length, recipes = recipes.Length, keybinds = keybinds.Length },
            keybinds,
            items = items.Select(i => new { i.Name, display = i.DisplayName.Value }).ToArray(),
            npcs = npcs.Select(n => new { n.Name, display = n.DisplayName.Value, boss = n.NPC.boss }).ToArray(),
            buffs = buffs.Select(b => new { b.Name, display = b.DisplayName.Value }).ToArray(),
            mounts = mounts.Select(m => m.Name).ToArray(),
            projectiles = projs.Select(p => new { p.Name, display = p.DisplayName.Value }).ToArray()
        };
        File.WriteAllText(Path.Combine(Guard.RunDir, "catalog.json"),
            JsonSerializer.Serialize(catalog, new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    public override void PreUpdatePlayers()
    {
        if (!Running) return;
        try
        {
            _tick++;
            _phaseTick++;
            if (_tick > 12000)
            {
                Guard.RecordCheck("timeout", false, $"Timed out in phase {_phase} at tick {_tick}");
                Guard.WriteResult(false, "Singleplayer suite timed out");
                Main.instance.Exit();
                return;
            }

            // Ensure isolated unfocused window stays focused for real input handlers
            Main.hasFocus = true;

            bool testingIronHalo = _phase == "armor_terminator" && _phaseTick >= 80 && _phaseTick <= 105;
            if (!testingIronHalo)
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
                        RunRegistryAndLocalizationCheck();
                        SetPhase("ui_manual");
                    }
                    break;
                case "ui_manual":
                    TickUiManual();
                    break;
                case "ui_debug":
                    TickUiDebug();
                    break;
                case "armor_scout":
                    TickArmorScout();
                    break;
                case "armor_astartes_pack":
                    TickArmorAstartesAndPack();
                    break;
                case "armor_terminator":
                    TickArmorTerminator();
                    break;
                case "arsenal_chainsword":
                    TickChainsword();
                    break;
                case "arsenal_bolter":
                    TickBolter();
                    break;
                case "arsenal_hammer":
                    TickHammer();
                    break;
                case "arsenal_plasma_sanity":
                    TickPlasmaSanity();
                    break;
                case "walker_dreadnought":
                    TickDreadnought();
                    break;
                case "walker_knight":
                    TickKnight();
                    break;
                case "support_supply":
                    TickSupportSupply();
                    break;
                case "support_airstrike":
                    TickSupportAirstrike();
                    break;
                case "support_orbital":
                    TickSupportOrbital();
                    break;
                case "access_safe_loadout":
                    TickAccessSafeLoadout();
                    break;
                case "legions_sample":
                    TickLegionsSample();
                    break;
                case "cleanup":
                    TickCleanup();
                    break;
            }

            // WalkerPilot snapshots clicks before our later SetControls hook runs. Feed the
            // requested controls before both hooks so desktop mouse clicks cannot leak in.
            if (_phase is "walker_dreadnought" or "walker_knight")
            {
                Main.mouseLeft = Pilot.controlUseItem = _ctrlUse;
                Main.mouseRight = Pilot.controlUseTile = _ctrlRight;
                PlayerInput.Triggers.Current.KeyStatus["MouseLeft"] = _ctrlUse;
                PlayerInput.Triggers.Current.KeyStatus["MouseRight"] = _ctrlRight;
            }
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("unhandled_exception", false, $"Phase={_phase}: {ex}");
            Guard.WriteResult(false, ex.ToString());
            Main.instance.Exit();
        }
    }

    private void TickUiManual()
    {
        var manual = Reflect.GetModSystemByName("ManualSystem");
        if (_phaseTick == 2) Reflect.Call(manual, "Toggle");
        else if (_phaseTick == 16)
        {
            if (Reflect.Get<bool>(manual, "Open")) Guard.RequestStill("01_ui_manual_zh");
            Reflect.SetMember(manual, "Page", 3);
        }
        else if (_phaseTick == 32)
        {
            bool openPage3 = Reflect.Get<bool>(manual, "Open");
            Reflect.Call(manual, "Close");
            bool closed = !Reflect.Get<bool>(manual, "Open");
            Guard.RecordCheck("ui_manual_zh", openPage3 && closed, $"open={openPage3}, closed={closed}");
            SetPhase("ui_debug");
        }
    }

    private void TickUiDebug()
    {
        var dbg = Reflect.GetModSystemByName("DebugPanelSystem");
        if (_phaseTick == 2) Reflect.Call(dbg, "OpenWrath");
        else if (_phaseTick == 16)
        {
            if (Reflect.Get<bool>(dbg, "Open")) Guard.RequestStill("02_ui_debug_wrath_zh");
        }
        else if (_phaseTick == 28)
        {
            bool open = Reflect.Get<bool>(dbg, "Open");
            Reflect.Call(dbg, "Close");
            bool closed = !Reflect.Get<bool>(dbg, "Open");
            Guard.RecordCheck("ui_debug_wrath_zh", open && closed, $"openWrath={open}, closed={closed}");
            SetPhase("armor_scout");
        }
    }

    private void TickArmorScout()
    {
        if (_phaseTick == 2)
        {
            ResetPlayerPosition();
            EquipArmor("Scout");
            HoldItem("Lasgun");
        }
        else if (_phaseTick == 16)
        {
            bool ok = Pilot.statDefense >= 16 && Pilot.ammoCost80 && !string.IsNullOrWhiteSpace(Pilot.setBonus) &&
                      (Guard.ExpectedLang != "zh-Hans" || HasCjk(Pilot.setBonus));
            Guard.RecordCheck("armor_scout", ok,
                $"defense={Pilot.statDefense}, ammoCost80={Pilot.ammoCost80}, setBonus='{Pilot.setBonus}'");
            SetPhase("armor_astartes_pack");
        }
    }

    private void TickArmorAstartesAndPack()
    {
        var pa = Pilot.GetModPlayer<PowerArmor>();
        var jetState = Pilot.GetJumpState<JumpJets>();

        // --- Sub-step A: Real Astartes Donning Ceremony (ticks 2..68) ---
        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            EquipArmor("Astartes");
            HoldItem("Bolter");
            _astartesDonStarted = _astartesDonFinished = false;
            _astartesDonMaxProg = 0f;
            _jumpJetsObserved = false;
            _dashTriggered = _dashFinished = _dashCooldownSeen = false;
            _dashWakeProjs = _dashWakeHits = _dashWakeDamage = 0;
            _diveTelegraphSeen = _diveDescendSeen = _diveRecoverySeen = _diveCooldownSeen = false;
            _diveSlamProjs = _diveRippleProjs = _diveHits = _diveDamage = 0;
        }

        if (_phaseTick is >= 3 and <= 68)
        {
            if (pa.IsDonning)
            {
                _astartesDonStarted = true;
                if (pa.DonningProgress > _astartesDonMaxProg) _astartesDonMaxProg = pa.DonningProgress;
            }
            if (_phaseTick == 36) Guard.RequestStill("03_armor_astartes_donning");
        }

        if (_phaseTick == 68)
        {
            _astartesDonFinished = _astartesDonStarted && !pa.IsDonning && _astartesDonMaxProg >= 0.7f;
            bool armorOk = pa.IsAstartes && Pilot.noFallDmg && jetState.Enabled && _astartesDonFinished &&
                           !string.IsNullOrWhiteSpace(Pilot.setBonus) &&
                           (Guard.ExpectedLang != "zh-Hans" || HasCjk(Pilot.setBonus));
            Guard.RecordCheck("armor_astartes_donning", armorOk,
                $"isAstartes={pa.IsAstartes}, def={Pilot.statDefense}, noFall={Pilot.noFallDmg}, jets={jetState.Enabled}, donStarted={_astartesDonStarted}, donMaxProg={_astartesDonMaxProg:0.00}, donDone={_astartesDonFinished}");
            _jumpStartY = Pilot.Bottom.Y;
            _jumpMinY = _jumpStartY;
        }

        // --- Sub-step B: Double Jump (JumpJets, ticks 74..135) ---
        if (_phaseTick is >= 74 and <= 83)
        {
            _ctrlJump = true;
        }
        else if (_phaseTick is >= 84 and <= 87)
        {
            _ctrlJump = false;
        }
        else if (_phaseTick is >= 88 and <= 108)
        {
            _ctrlJump = true;
            if (jetState.Active || pa.IsJumpJetActive) _jumpJetsObserved = true;
            if (_phaseTick == 96) Guard.RequestStill("04_jumppack_boost");
        }
        else if (_phaseTick == 109)
        {
            _ctrlJump = false;
        }

        if (_phaseTick is >= 74 and <= 135 && Pilot.Bottom.Y < _jumpMinY)
            _jumpMinY = Pilot.Bottom.Y;

        if (_phaseTick == 145)
        {
            float heightGain = _jumpStartY - _jumpMinY;
            bool packOk = _jumpJetsObserved && heightGain >= 110f;
            Guard.RecordCheck("backpack_jumpjets", packOk,
                $"jumpJetsActive={_jumpJetsObserved}, heightGainPx={MathF.Round(heightGain, 1)}");

            // Prepare Sub-step C: Directional Thruster Dash (double-tap Right)
            ClearTargetsAndShots();
            ResetPlayerPosition(-20);
            SpawnTarget(95, 0, 8000);
            _dashFuelBefore = pa.ThrusterFuel;
            _dashFuelMin = pa.ThrusterFuel;
        }

        // --- Sub-step C: Directional Thruster Dash (ticks 154..205) ---
        if (_phaseTick == 154) _ctrlMoveRight = false;
        else if (_phaseTick == 155) _ctrlMoveRight = true;  // Tap 1
        else if (_phaseTick == 156) _ctrlMoveRight = false; // Release -> releaseRight=true
        else if (_phaseTick == 157) _ctrlMoveRight = true;  // Tap 2 -> triggers StartDash!
        else if (_phaseTick == 158) _ctrlMoveRight = false;

        if (_phaseTick is >= 157 and <= 205)
        {
            if (pa.IsDashing) _dashTriggered = true;
            if (pa.DashCooldown > 0) _dashCooldownSeen = true;
            if (pa.ThrusterFuel < _dashFuelMin) _dashFuelMin = pa.ThrusterFuel;
            if (_phaseTick == 163) Guard.RequestStill("05_backpack_dash");
        }

        if (_phaseTick == 205)
        {
            _dashFinished = _dashTriggered && !pa.IsDashing;
            bool fuelSpent = _dashFuelBefore - _dashFuelMin >= 35f;
            bool dashOk = _dashTriggered && _dashFinished && _dashCooldownSeen && fuelSpent &&
                          _dashWakeProjs > 0 && _dashWakeHits > 0 && _dashWakeDamage > 0;
            Guard.RecordCheck("backpack_dash", dashOk,
                $"triggered={_dashTriggered}, finished={_dashFinished}, cdSeen={_dashCooldownSeen}, fuel={_dashFuelBefore:0.0}->{_dashFuelMin:0.0}, wakeProjs={_dashWakeProjs}, hits={_dashWakeHits}, dmg={_dashWakeDamage}");
        }

        // --- Sub-step D: Backpack Dive-Slam (ticks 270..355; waited ~65 ticks for full fuel recharge) ---
        if (_phaseTick == 265)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition(0);
            SpawnTarget(16, 0, 8000);   // Direct slam zone
            SpawnTarget(105, 0, 8000);  // Ground ripple zone
        }

        if (_phaseTick is >= 270 and <= 281)
        {
            _ctrlJump = true;
            _ctrlDown = false;
        }
        else if (_phaseTick is >= 282 and <= 284)
        {
            _ctrlJump = false; // Release jump mid-air so releaseJump=true
            _ctrlDown = false;
        }
        else if (_phaseTick is >= 285 and <= 287)
        {
            _ctrlDown = true;
            _ctrlJump = true;  // Real Down+Jump mid-air trigger!
        }
        else if (_phaseTick is >= 288 and <= 315)
        {
            _ctrlDown = true;
            _ctrlJump = false;
        }
        else if (_phaseTick == 316)
        {
            _ctrlDown = false;
            _ctrlJump = false;
        }

        if (_phaseTick is >= 285 and <= 355)
        {
            string stage = Reflect.GetMember(pa, "DiveStage")?.ToString() ?? "None";
            if (stage == "Telegraph") _diveTelegraphSeen = true;
            if (stage == "Descending")
            {
                if (!_diveDescendSeen) Guard.RequestStill("06a_dive_descent");
                _diveDescendSeen = true;
            }
            if (Reflect.Get<int>(pa, "SlamImpactFlash") == 11)
                Guard.RequestStill("06b_dive_impact");
            if (stage == "Recovery")
            {
                if (!_diveRecoverySeen) Guard.RequestStill("06_backpack_dive");
                _diveRecoverySeen = true;
            }
            if (pa.DiveCooldown > 0) _diveCooldownSeen = true;
        }

        if (_phaseTick == 355)
        {
            string endStage = Reflect.GetMember(pa, "DiveStage")?.ToString() ?? "None";
            bool stageReturnedNone = endStage == "None";
            bool diveOk = _diveTelegraphSeen && _diveDescendSeen && _diveRecoverySeen && stageReturnedNone &&
                          _diveCooldownSeen && _diveSlamProjs > 0 && _diveRippleProjs >= 2 &&
                          _diveHits > 0 && _diveDamage > 0;
            Guard.RecordCheck("backpack_dive", diveOk,
                $"stages=T:{_diveTelegraphSeen}/D:{_diveDescendSeen}/R:{_diveRecoverySeen}/EndNone:{stageReturnedNone}, cdSeen={_diveCooldownSeen}, slamProjs={_diveSlamProjs}, ripples={_diveRippleProjs}, hits={_diveHits}, dmg={_diveDamage}");
            SetPhase("armor_terminator");
        }
    }

    private void TickArmorTerminator()
    {
        var pa = Pilot.GetModPlayer<PowerArmor>();
        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            EquipArmor("Terminator");
            HoldItem("StormLance");
            Pilot.ClearBuff(Reflect.BuffType("IronHalo"));
            _termDonStarted = _termDonFinished = false;
        }

        if (_phaseTick is >= 3 and <= 75)
        {
            if (pa.IsDonning && pa.IsTerminator) _termDonStarted = true;
            if (_phaseTick == 40) Guard.RequestStill("07_armor_terminator");
        }

        if (_phaseTick == 75)
        {
            _termDonFinished = _termDonStarted && !pa.IsDonning;
            bool termOk = pa.IsTerminator && Pilot.statLifeMax2 >= 460 && Pilot.noKnockback &&
                          pa.IronHaloReady && _termDonFinished &&
                          (Guard.ExpectedLang != "zh-Hans" || HasCjk(Pilot.setBonus));
            Guard.RecordCheck("armor_terminator_donning", termOk,
                $"isTerm={pa.IsTerminator}, def={Pilot.statDefense}, maxHp={Pilot.statLifeMax2}, noKB={Pilot.noKnockback}, haloReady={pa.IronHaloReady}, donStarted={_termDonStarted}, donDone={_termDonFinished}");
        }
        else if (_phaseTick == 82)
        {
            Pilot.statLife = Pilot.statLifeMax2;
            Pilot.immune = false;
            Pilot.immuneTime = 0;
        }
        else if (_phaseTick == 86)
        {
            int hpBefore = Pilot.statLife;
            Pilot.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral("QA IronHalo check")),
                35, 1, pvp: false, quiet: true, dodgeable: true);
            bool hasHalo = Pilot.HasBuff(Reflect.BuffType("IronHalo"));
            bool shieldNow = pa.IronHaloReady;
            bool dodgeOk = hasHalo && !shieldNow && Pilot.statLife == hpBefore;
            Guard.RecordCheck("armor_terminator_ironhalo", dodgeOk,
                $"hpBefore={hpBefore}, hpAfter={Pilot.statLife}, ironHaloCooldown={hasHalo}, shieldReadyAfter={shieldNow}");
        }
        else if (_phaseTick == 106)
        {
            SetPhase("arsenal_chainsword");
        }
    }

    private void TickChainsword()
    {
        var arsenal = Pilot.GetModPlayer<ArsenalState>();
        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            EquipArmor("Astartes");
            HoldItem("Chainsword");
            arsenal.ChainRev = 0f;
            arsenal.ChainComboStep = 0;
            arsenal.ChainComboWindow = 0;
            arsenal.ChainRipperReady = false;
            _chainSlashSteps.Clear();
            _chainComboHits = _chainComboDamage = 0;
            _sawProjs = _sawHits = _sawDamage = 0;
            _ripperProjs = _ripperHits = _ripperDamage = 0;
            _chainMaxRev = 0f;
            _chainRipperReadySeen = _chainBleedSeen = false;
            SpawnTarget(46, 0, 15000);
            _aimWorld = _origin + new Vector2(46, -20);
        }

        // Part 1: Left-click 3-hit combo (ticks 8..74)
        if (_phaseTick is >= 8 and <= 74)
        {
            _aimWorld = _origin + new Vector2(46, -20);
            _ctrlUse = true;
            _ctrlRight = false;
            _ctrlAlt = false;
        }
        else if (_phaseTick is >= 75 and <= 84)
        {
            ResetControls();
        }
        else if (_phaseTick == 85)
        {
            int bleedType = Reflect.BuffType("ChainsawBleed");
            bool bleedOnTarget = _chainBleedSeen || _targets.Any(n => n.active && n.HasBuff(bleedType));
            bool all3Steps = _chainSlashSteps.Contains(0) && _chainSlashSteps.Contains(1) && _chainSlashSteps.Contains(2);
            bool comboOk = all3Steps && _chainComboHits >= 3 && _chainComboDamage > 0 && bleedOnTarget;
            Guard.RecordCheck("arsenal_chainsword_combo", comboOk,
                $"steps=[{string.Join(",", _chainSlashSteps.OrderBy(x => x))}], hits={_chainComboHits}, dmg={_chainComboDamage}, bleed={bleedOnTarget}, rev={arsenal.ChainRev:0.0}");
        }
        // Part 2: Right-click sustained saw -> heat buildup >= 60 (ticks 88..154)
        else if (_phaseTick is >= 88 and <= 154)
        {
            _aimWorld = _origin + new Vector2(46, -20);
            _ctrlUse = true;
            _ctrlRight = true;
            _ctrlAlt = true;
            if (arsenal.ChainRev > _chainMaxRev) _chainMaxRev = arsenal.ChainRev;
            if (arsenal.ChainRipperReady) _chainRipperReadySeen = true;
            if (_phaseTick == 124) Guard.RequestStill("08_arsenal_chainsword_saw");
        }
        else if (_phaseTick is >= 155 and <= 162)
        {
            ResetControls();
        }
        else if (_phaseTick == 163)
        {
            bool sawOk = _sawProjs > 0 && _sawHits >= 4 && _sawDamage > 0 && _chainMaxRev >= 60f && _chainRipperReadySeen;
            Guard.RecordCheck("arsenal_chainsword_saw", sawOk,
                $"sawProjs={_sawProjs}, sawHits={_sawHits}, sawDmg={_sawDamage}, maxRev={_chainMaxRev:0.0}, ripperReady={_chainRipperReadySeen}");
            _chainRevBeforeRipper = arsenal.ChainRev;
        }
        // Part 3: Release RMB -> LMB triggers Overrev Ripper Finisher (step 3, consumes 35 heat)
        else if (_phaseTick is >= 165 and <= 174)
        {
            _aimWorld = _origin + new Vector2(46, -20);
            if (_phaseTick == 174) Guard.RequestStill("08b_arsenal_ripper");
            _ctrlUse = true;
            _ctrlRight = false;
            _ctrlAlt = false;
        }
        else if (_phaseTick == 175)
        {
            ResetControls();
        }
        else if (_phaseTick == 202)
        {
            float revDrop = _chainRevBeforeRipper - arsenal.ChainRev;
            bool ripperOk = _ripperProjs > 0 && _ripperHits > 0 && _ripperDamage > 0 && revDrop >= 20f;
            Guard.RecordCheck("arsenal_chainsword_ripper", ripperOk,
                $"ripperProjs={_ripperProjs}, hits={_ripperHits}, dmg={_ripperDamage}, revBefore={_chainRevBeforeRipper:0.0}, revAfter={arsenal.ChainRev:0.0}");
            SetPhase("arsenal_bolter");
        }
    }

    private void TickBolter()
    {
        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            EquipArmor("Astartes"); // Ensure no Scout 20% ammo conservation
            HoldItem("Bolter");
            int boltType = Reflect.ItemType("BoltRound");
            for (int i = 1; i < 58; i++)
                if (Pilot.inventory[i].type == boltType) Pilot.inventory[i].TurnToAir();
            Pilot.inventory[54] = new Item(boltType, 200);
            _bolterAmmoBefore = 200;
            _bolterSubStage = 0;
            _bolterPrimaryShots = _bolterPrimaryHits = _bolterPrimaryDets = _bolterPrimaryDetHits = 0;
            _burstShots = _burstStandardCount = _burstKrakenCount = _burstKrakenDets = _burstHits = _burstDamage = 0;
            _lowAmmoShots = _lowAmmoKrakenCount = 0;
            SpawnTarget(185, 0, 15000);
            _aimWorld = _origin + new Vector2(185, -24);
        }

        // Part 1: LMB primary auto-fire (ticks 8..44)
        if (_phaseTick is >= 8 and <= 44)
        {
            _aimWorld = _origin + new Vector2(185, -24);
            _ctrlUse = true;
            if (_phaseTick == 24) Guard.RequestStill("09_arsenal_bolter");
        }
        else if (_phaseTick == 45)
        {
            ResetControls();
        }
        else if (_phaseTick == 72)
        {
            int ammoAfter = Pilot.inventory[54].IsAir ? 0 : Pilot.inventory[54].stack;
            int consumed = _bolterAmmoBefore - ammoAfter;
            bool ok = consumed >= 2 && _bolterPrimaryShots >= 2 && _bolterPrimaryHits >= 2 &&
                      _bolterPrimaryDets >= 2 && _bolterPrimaryDetHits >= 1;
            Guard.RecordCheck("arsenal_bolter_primary", ok,
                $"consumed={consumed}, bolts={_bolterPrimaryShots}, boltHits={_bolterPrimaryHits}, dets={_bolterPrimaryDets}, detHits={_bolterPrimaryDetHits}");

            // Prepare Part 2: RMB 3-round Kraken burst exact 3-ammo consumption
            _bolterSubStage = 1;
            _burstAmmoBefore = ammoAfter;
        }
        // Part 2: Single RMB trigger -> 3-round burst (ticks 76..77)
        else if (_phaseTick is 76 or 77)
        {
            _aimWorld = _origin + new Vector2(185, -24);
            _ctrlUse = true;
            _ctrlRight = true;
            _ctrlAlt = true;
        }
        else if (_phaseTick == 78)
        {
            ResetControls();
        }
        else if (_phaseTick == 124)
        {
            int ammoAfter = Pilot.inventory[54].IsAir ? 0 : Pilot.inventory[54].stack;
            int consumed = _burstAmmoBefore - ammoAfter;
            bool ok = consumed == 3 && _burstShots == 3 && _burstStandardCount == 2 &&
                      _burstKrakenCount == 1 && _burstKrakenDets >= 1 && _burstHits >= 3 && _burstDamage > 0;
            Guard.RecordCheck("arsenal_bolter_rmb_burst", ok,
                $"ammoConsumed={consumed}, burstShots={_burstShots} (std={_burstStandardCount}, kraken={_burstKrakenCount}), krakenDets={_burstKrakenDets}, hits={_burstHits}, dmg={_burstDamage}");

            // Prepare Part 3: Low-ammo (only 2 rounds left) RMB burst must stop at 2 without free 3rd Kraken shot
            _bolterSubStage = 2;
            int boltType = Reflect.ItemType("BoltRound");
            for (int i = 1; i < 58; i++)
                if (Pilot.inventory[i].type == boltType) Pilot.inventory[i].TurnToAir();
            Pilot.inventory[54] = new Item(boltType, 2);
        }
        else if (_phaseTick is 130 or 131)
        {
            _aimWorld = _origin + new Vector2(185, -24);
            _ctrlUse = true;
            _ctrlRight = true;
            _ctrlAlt = true;
        }
        else if (_phaseTick == 132)
        {
            ResetControls();
        }
        else if (_phaseTick == 165)
        {
            int remaining = Pilot.inventory[54].IsAir ? 0 : Pilot.inventory[54].stack;
            bool ok = remaining == 0 && _lowAmmoShots == 2 && _lowAmmoKrakenCount == 0;
            Guard.RecordCheck("arsenal_bolter_low_ammo", ok,
                $"remainingAmmo={remaining}, shotsFired={_lowAmmoShots}, freeKrakenShots={_lowAmmoKrakenCount}");
            SetPhase("arsenal_hammer");
        }

        if (_bolterSubStage == 1 && _burstKrakenDets != 0)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner == Pilot.whoAmI && p.ModProjectile?.Name == "MassDetonation"
                    && p.ai[2] >= 2f && p.timeLeft == 5)
                    Guard.RequestStill("09b_arsenal_kraken");
            }
        }
    }

    private void TickHammer()
    {
        var arsenal = Pilot.GetModPlayer<ArsenalState>();
        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            HoldItem("ThunderHammer");
            arsenal.HammerSurgeCooldown = 0;
            _hammerSubStage = 0;
            _hammerMaxChargeSeen = 0f;
            _hammerChargeSmashSeen = _hammerLeapPhaseSeen = _hammerLeapSmashSeen = _hammerSurgeCdSeen = false;
            _hammerChargeImpacts = _hammerChargeWaves = _hammerChargeArcs = _hammerChargeHits = _hammerChargeDamage = 0;
            _hammerLeapProjs = _hammerLeapImpacts = _hammerLeapWaves = _hammerLeapHits = _hammerLeapDamage = 0;
            SpawnTarget(64, 0, 15000);
            SpawnTarget(155, 0, 15000);
            SpawnTarget(235, 0, 15000);
            _aimWorld = _origin + new Vector2(120, -18);
        }

        // Part 1: LMB hold-charge to 100% (48 ticks) then release to smash (ticks 8..62)
        if (_phaseTick is >= 8 and <= 62)
        {
            _aimWorld = _origin + new Vector2(120, -18);
            _ctrlUse = true;
            _ctrlRight = false;
            _ctrlAlt = false;
            if (_phaseTick == 58) Guard.RequestStill("10_arsenal_hammer_charge");
        }
        else if (_phaseTick == 63)
        {
            ResetControls(); // Release LMB -> triggers full-charge smash!
        }

        // Monitor ThunderHammerSwing lifecycle on every tick
        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.owner == Pilot.whoAmI && p.ModProjectile?.Name == "ThunderImpact" && p.timeLeft == 10)
                Guard.RequestStill(_hammerSubStage == 0 ? "10b_arsenal_impact" : "11b_arsenal_impact");
            if (p.owner != Pilot.whoAmI || p.ModProjectile?.Name != "ThunderHammerSwing") continue;
            if (p.ai[0] < 0.5f)
            {
                if (p.ai[1] > _hammerMaxChargeSeen) _hammerMaxChargeSeen = p.ai[1];
                if (p.ai[2] > 0f) _hammerChargeSmashSeen = true;
            }
            else
            {
                if (p.ai[2] < 0f) _hammerLeapPhaseSeen = true;
                if (p.ai[2] > 0f) _hammerLeapSmashSeen = true;
            }
        }

        if (_phaseTick == 118)
        {
            bool swingEnded = !Main.projectile.Any(p => p.active && p.owner == Pilot.whoAmI && p.ModProjectile?.Name == "ThunderHammerSwing");
            bool chargeOk = _hammerMaxChargeSeen >= 48f && _hammerChargeSmashSeen && swingEnded &&
                            _hammerChargeImpacts >= 1 && _hammerChargeWaves >= 2 && _hammerChargeArcs >= 1 &&
                            _hammerChargeHits > 0 && _hammerChargeDamage > 0;
            Guard.RecordCheck("arsenal_hammer_charge", chargeOk,
                $"maxCharge={_hammerMaxChargeSeen:0}, smash={_hammerChargeSmashSeen}, ended={swingEnded}, impacts={_hammerChargeImpacts}, waves={_hammerChargeWaves}, arcs={_hammerChargeArcs}, hits={_hammerChargeHits}, dmg={_hammerChargeDamage}");

            // Prepare Part 2: RMB Thunder Leap-Slam
            _hammerSubStage = 1;
            ResetPlayerPosition(-20);
            arsenal.HammerSurgeCooldown = 0;
        }
        else if (_phaseTick is 124 or 125)
        {
            _aimWorld = _origin + new Vector2(120, -18);
            _ctrlUse = true;
            _ctrlRight = true;
            _ctrlAlt = true;
        }
        else if (_phaseTick == 126)
        {
            ResetControls();
        }
        else if (_phaseTick == 142)
        {
            Guard.RequestStill("11_arsenal_hammer_leap");
        }

        if (_phaseTick >= 124 && arsenal.HammerSurgeCooldown > 0)
            _hammerSurgeCdSeen = true;

        if (_phaseTick == 195)
        {
            bool swingEnded = !Main.projectile.Any(p => p.active && p.owner == Pilot.whoAmI && p.ModProjectile?.Name == "ThunderHammerSwing");
            bool leapOk = _hammerLeapProjs >= 1 && _hammerSurgeCdSeen && _hammerLeapPhaseSeen && _hammerLeapSmashSeen &&
                          swingEnded && _hammerLeapImpacts >= 1 && _hammerLeapWaves >= 2 &&
                          _hammerLeapHits > 0 && _hammerLeapDamage > 0;
            Guard.RecordCheck("arsenal_hammer_leap", leapOk,
                $"projs={_hammerLeapProjs}, cdSeen={_hammerSurgeCdSeen}, leap={_hammerLeapPhaseSeen}, smash={_hammerLeapSmashSeen}, ended={swingEnded}, impacts={_hammerLeapImpacts}, waves={_hammerLeapWaves}, hits={_hammerLeapHits}, dmg={_hammerLeapDamage}");
            SetPhase("arsenal_plasma_sanity");
        }
    }

    private void TickPlasmaSanity()
    {
        var wp = Pilot.GetModPlayer<WarhammerPlayer>();
        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            HoldItem("PlasmaGun");
            wp.PlasmaHeat = 0;
            wp.HeatDecayDelay = 0;
            _aimWorld = _origin + new Vector2(200, -24);
        }
        else if (_phaseTick == 10) _ctrlUse = true;
        else if (_phaseTick == 12) _ctrlUse = false;
        else if (_phaseTick == 28)
        {
            bool ok = wp.PlasmaHeat >= 13f && wp.PlasmaHeat <= 15f;
            Guard.RecordCheck("arsenal_plasma_heat", ok, $"plasmaHeatAfterPrimary={wp.PlasmaHeat}");
            wp.PlasmaHeat = 0;
            SetPhase("walker_dreadnought");
        }
    }

    private void TickDreadnought()
    {
        var wp = Reflect.GetModPlayerByName(Pilot, "WalkerPilot");
        string model = Reflect.GetMember(wp, "Model")?.ToString() ?? "None";
        bool driving = Reflect.Get<bool>(wp, "Driving");
        int refit = Reflect.Get<int>(wp, "Refit");
        int heat = Reflect.Get<int>(wp, "Heat");
        bool dropSlamming = Reflect.Get<bool>(wp, "DropSlamming");

        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition(-60);
            Reflect.SetMember(wp, "Refit", 0);
            Reflect.SetMember(wp, "RadioDelay", 0);
            HoldItem("DreadnoughtCore");
            Pilot.inventory[1] = new Item(ItemID.HealingPotion, 3);
            _cannonShots = _cannonHits = 0;
            _dreadMounted = _dreadHealed = _dreadEjected = false;
            _dreadTouchdownPulse = _dreadHeRound = _dreadMicroBurst = _dreadHeatSeen = false;
            _dreadDropSlamSeen = _dreadDropSlamPulse = false;
            _dreadGroundSlamPulse = _dreadGroundSlamHits = _dreadDropSlamHits = 0;
            _dreadSubStage = 0;
            SpawnTarget(110, 0, 18000);
            SpawnTarget(200, 0, 18000);
            _aimWorld = _origin + new Vector2(150, -30);
        }
        else if (_phaseTick is 8 or 9) _ctrlUse = true;
        else if (_phaseTick == 10) _ctrlUse = false;

        if (driving && model == "Dreadnought" && Pilot.mount.Active) _dreadMounted = true;
        if (heat > 0) _dreadHeatSeen = true;
        if (dropSlamming) _dreadDropSlamSeen = true;

        // Primary rotary autocannon (ticks 78..122 -> >= 6 rounds incl. 4th-round HE-tracer)
        if (_phaseTick is >= 78 and <= 122)
        {
            _dreadSubStage = 0;
            _aimWorld = _origin + new Vector2(150, -28);
            _ctrlUse = true;
            if (_phaseTick == 104) Guard.RequestStill("12_walker_dreadnought");
        }
        else if (_phaseTick == 123) _ctrlUse = false;
        // Ground Seismic Slam (ticks 132..136)
        else if (_phaseTick is >= 132 and <= 136)
        {
            _dreadSubStage = 1;
            _aimWorld = _origin + new Vector2(150, -28);
            _ctrlRight = true;
        }
        else if (_phaseTick == 137) _ctrlRight = false;
        // Mid-air Drop-Slam (after 86-tick Secondary cooldown -> ticks 235..260)
        else if (_phaseTick is >= 235 and <= 243)
        {
            _dreadSubStage = 2;
            _ctrlJump = true;
            _ctrlRight = false;
        }
        else if (_phaseTick is >= 244 and <= 248)
        {
            _ctrlJump = false;
            _ctrlRight = true; // Airborne RMB -> triggers Drop-Slam!
        }
        else if (_phaseTick == 249)
        {
            _ctrlRight = false;
        }
        // Potion safety & QuickHeal
        else if (_phaseTick == 290)
        {
            Pilot.selectedItem = 1;
            Pilot.statLife = 200;
            Pilot.potionDelay = 0;
            _ctrlUse = true;
        }
        else if (_phaseTick == 305)
        {
            _ctrlUse = false;
            bool potionSafe = Pilot.inventory[1].stack == 3 && Pilot.potionDelay == 0;
            int before = Pilot.statLife;
            Pilot.QuickHeal();
            bool healed = Pilot.statLife > before && Pilot.inventory[1].stack == 2 && Pilot.potionDelay > 0 && driving;
            _dreadHealed = potionSafe && healed;
        }
        else if (_phaseTick is 318 or 319) _ctrlMount = true;
        else if (_phaseTick == 320) _ctrlMount = false;
        else if (_phaseTick == 340)
        {
            _dreadEjected = model == "None" && !Pilot.mount.Active && refit > 0;
            bool ok = _dreadMounted && _dreadTouchdownPulse &&
                      _cannonShots >= 5 && _cannonHits > 0 && _dreadHeRound && _dreadMicroBurst && _dreadHeatSeen &&
                      _dreadGroundSlamPulse > 0 && _dreadGroundSlamHits > 0 &&
                      _dreadDropSlamSeen && _dreadDropSlamPulse && _dreadDropSlamHits > 0 &&
                      _dreadHealed && _dreadEjected;
            Guard.RecordCheck("walker_dreadnought", ok,
                $"mounted={_dreadMounted}, touchdown={_dreadTouchdownPulse}, cannon={_cannonShots}/{_cannonHits} (HE={_dreadHeRound}, micro={_dreadMicroBurst}, heat={_dreadHeatSeen}), groundSlam={_dreadGroundSlamPulse}/{_dreadGroundSlamHits}, dropSlam={_dreadDropSlamSeen}/{_dreadDropSlamPulse}/{_dreadDropSlamHits}, heal={_dreadHealed}, ejected={_dreadEjected}, refit={refit}");
            SetPhase("walker_knight");
        }
    }

    private void TickKnight()
    {
        var wp = Reflect.GetModPlayerByName(Pilot, "WalkerPilot");
        string model = Reflect.GetMember(wp, "Model")?.ToString() ?? "None";
        bool driving = Reflect.Get<bool>(wp, "Driving");
        int refit = Reflect.Get<int>(wp, "Refit");
        bool salvoActive = Reflect.Get<bool>(wp, "SalvoActive");

        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition(-60);
            Reflect.SetMember(wp, "Refit", 0);
            HoldItem("KnightCore");
            _cannonShots = _cannonHits = 0;
            _knightMounted = _knightEjected = _knightTouchdownPulse = _knightSalvoActiveSeen = false;
            _knightSalvoSpawnTicks.Clear();
            _knightSalvoRockets = _knightSalvoBlasts = _knightSalvoHits = 0;
            SpawnTarget(145, 0, 20000);
            SpawnTarget(215, 0, 20000);
            SpawnTarget(280, 0, 20000);
            _aimWorld = _origin + new Vector2(210, -40);
        }
        else if (_phaseTick is 8 or 9) _ctrlUse = true;
        else if (_phaseTick == 10) _ctrlUse = false;

        if (driving && model == "Knight" && Pilot.mount.Active) _knightMounted = true;
        if (salvoActive) _knightSalvoActiveSeen = true;

        if (_phaseTick is >= 80 and <= 132)
        {
            _aimWorld = _origin + new Vector2(210, -35);
            _ctrlUse = true;
            if (_phaseTick == 102) Guard.RequestStill("13_walker_knight");
        }
        else if (_phaseTick == 133) _ctrlUse = false;
        // Single RMB trigger -> staggered 6-pod lock-on salvo
        else if (_phaseTick is >= 145 and <= 148)
        {
            _aimWorld = _origin + new Vector2(210, -35);
            _ctrlRight = true;
        }
        else if (_phaseTick == 149) _ctrlRight = false;
        else if (_phaseTick is 230 or 231) _ctrlMount = true;
        else if (_phaseTick == 232) _ctrlMount = false;
        else if (_phaseTick == 250)
        {
            _knightEjected = model == "None" && !Pilot.mount.Active && refit > 0;
            bool ok = _knightMounted && _knightTouchdownPulse &&
                      _cannonShots >= 1 && _cannonHits > 0 &&
                      _knightSalvoActiveSeen && _knightSalvoRockets == 6 && _knightSalvoSpawnTicks.Count >= 4 &&
                      _knightSalvoBlasts > 0 && _knightSalvoHits > 0 && _knightEjected;
            Guard.RecordCheck("walker_knight", ok,
                $"mounted={_knightMounted}, touchdown={_knightTouchdownPulse}, cannon={_cannonShots}/{_cannonHits}, salvoActive={_knightSalvoActiveSeen}, rockets={_knightSalvoRockets} (staggerTicks={_knightSalvoSpawnTicks.Count}), blasts={_knightSalvoBlasts}, hits={_knightSalvoHits}, ejected={_knightEjected}, refit={refit}");
            SetPhase("support_supply");
        }
    }

    private void TickSupportSupply()
    {
        var wp = Reflect.GetModPlayerByName(Pilot, "WalkerPilot");
        int radio = Reflect.Get<int>(wp, "RadioDelay");

        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition(-80);
            Reflect.SetMember(wp, "RadioDelay", 0);
            HoldItem("DropFlare");
            _inboundCount = 0;
            _supplyCrateSeen = false;
            _aimWorld = _origin + new Vector2(120, -4);
        }
        else if (_phaseTick is 8 or 9)
        {
            _aimWorld = _origin + new Vector2(120, -4);
            _ctrlUse = true;
        }
        else if (_phaseTick == 10) _ctrlUse = false;

        int crateType = Reflect.ItemType("SupplyCrate");
        if (Main.item.Any(i => i.active && i.type == crateType) || Pilot.CountItem(crateType) > 0)
            _supplyCrateSeen = true;

        if (_phaseTick == 75) Guard.RequestStill("14_support_supply");

        if (_phaseTick == 180)
        {
            bool ok = _inboundCount > 0 && radio > 0 && _supplyCrateSeen;
            Guard.RecordCheck("support_supply_drop", ok,
                $"inbound={_inboundCount}, radioDelay={radio}, supplyCrateSeen={_supplyCrateSeen}");
            SetPhase("support_airstrike");
        }
    }

    private void TickSupportAirstrike()
    {
        var wp = Reflect.GetModPlayerByName(Pilot, "WalkerPilot");
        int radio = Reflect.Get<int>(wp, "RadioDelay");

        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition(-120);
            Reflect.SetMember(wp, "RadioDelay", 0);
            HoldItem("AirstrikePod");
            _inboundCount = _airstrikeRockets = _airstrikeBlasts = _airstrikeHits = 0;
            SpawnTarget(100, 0, 12000);
            SpawnTarget(180, 0, 12000);
            SpawnTarget(260, 0, 12000);
            _aimWorld = _origin + new Vector2(180, -4);
        }
        else if (_phaseTick is 8 or 9)
        {
            _aimWorld = _origin + new Vector2(180, -4);
            _ctrlUse = true;
        }
        else if (_phaseTick == 10) _ctrlUse = false;
        else if (_phaseTick == 95) Guard.RequestStill("15_support_airstrike");
        else if (_phaseTick == 210)
        {
            bool ok = _inboundCount > 0 && radio > 0 && _airstrikeRockets == 8 && _airstrikeBlasts > 0 && _airstrikeHits > 0;
            Guard.RecordCheck("support_airstrike", ok,
                $"inbound={_inboundCount}, radioDelay={radio}, rockets={_airstrikeRockets}, blasts={_airstrikeBlasts}, hits={_airstrikeHits}");
            SetPhase("support_orbital");
        }
    }

    private void TickSupportOrbital()
    {
        var wp = Reflect.GetModPlayerByName(Pilot, "WalkerPilot");
        int radio = Reflect.Get<int>(wp, "RadioDelay");
        int markTime = Reflect.Get<int>(wp, "MarkTime");

        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition(-160);
            Reflect.SetMember(wp, "RadioDelay", 0);
            Reflect.SetMember(wp, "MarkTime", 0);
            HoldItem("OrbitalTargeter");
            _inboundCount = _orbitalMaxAge = _orbitalLanceProjs = _orbitalCollarProjs = 0;
            _orbitalColumnHits = _orbitalCollarHits = _orbitalColumnDamage = _orbitalCollarDamage = 0;
            _orbitalMarked = _orbitalConfirmed = false;
            _orbitalSawDesignation = _orbitalSawChargeUp = _orbitalSawBeam = _orbitalSawEmbers = false;
            // Column target at dx=200 (center of ±76px beam), Collar target at dx=340 (140px away: outside ±76px beam, inside 215px shockwave collar!)
            _orbitalColumnNpc = SpawnTarget(200, 0, 20000);
            _orbitalCollarNpc = SpawnTarget(340, 0, 20000);
            _aimWorld = _origin + new Vector2(200, -4);
        }
        else if (_phaseTick is 8 or 9)
        {
            _aimWorld = _origin + new Vector2(200, -4);
            _ctrlUse = true; // Step 1: Mark target zone
        }
        else if (_phaseTick == 10) _ctrlUse = false;
        else if (_phaseTick == 25)
        {
            _orbitalMarked = markTime > 0 && radio == 0;
            Guard.RequestStill("16_support_orbital_mark");
        }
        else if (_phaseTick is 45 or 46)
        {
            _aimWorld = _origin + new Vector2(200, -4);
            _ctrlUse = true; // Step 2: Confirm orbital strike within 8s window
        }
        else if (_phaseTick == 47) _ctrlUse = false;
        else if (_phaseTick == 65)
        {
            _orbitalConfirmed = markTime == 0 && radio > 0 && _inboundCount > 0;
        }

        // Observe all 4 stages of Inbound(Orbital) lifecycle (Age 1..225)
        foreach (var pr in Main.ActiveProjectiles)
        {
            if (pr.ModProjectile?.Name != "Inbound") continue;
            int age = (int)pr.ai[1];
            if (age > _orbitalMaxAge) _orbitalMaxAge = age;
            if (age is >= 1 and <= 84) _orbitalSawDesignation = true;
            if (age is >= 85 and <= 119)
            {
                if (!_orbitalSawChargeUp) { /* entered charge beat */ }
                _orbitalSawChargeUp = true;
                if (age == 105) Guard.RequestStill("17_support_orbital_charge");
            }
            if (age is >= 120 and <= 170)
            {
                _orbitalSawBeam = true;
                if (age == 135) Guard.RequestStill("18_support_orbital_strike");
            }
            if (age is >= 171 and <= 224) _orbitalSawEmbers = true;
        }

        if (_phaseTick == 305)
        {
            bool inboundCleaned = !Main.projectile.Any(p => p.active && p.ModProjectile?.Name == "Inbound");
            bool ok = _orbitalMarked && _orbitalConfirmed &&
                      _orbitalSawDesignation && _orbitalSawChargeUp && _orbitalSawBeam && _orbitalSawEmbers &&
                      inboundCleaned && _orbitalLanceProjs >= 1 && _orbitalCollarProjs >= 1 &&
                      _orbitalColumnHits >= 2 && _orbitalColumnDamage > 0 &&
                      _orbitalCollarHits >= 1 && _orbitalCollarDamage > 0;
            Guard.RecordCheck("support_orbital_multistage", ok,
                $"mark={_orbitalMarked}, confirm={_orbitalConfirmed}, beats=Des:{_orbitalSawDesignation}/Chg:{_orbitalSawChargeUp}/Beam:{_orbitalSawBeam}/Emb:{_orbitalSawEmbers} (maxAge={_orbitalMaxAge}, ended={inboundCleaned}), lance={_orbitalLanceProjs}, collar={_orbitalCollarProjs}, colHits={_orbitalColumnHits}({_orbitalColumnDamage}), collarHits={_orbitalCollarHits}({_orbitalCollarDamage})");
            SetPhase("access_safe_loadout");
        }
    }

    private void TickAccessSafeLoadout()
    {
        if (_phaseTick == 6)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            byte defBefore = Crusade.World.Defended;
            byte defeatBefore = Crusade.World.Defeated;
            bool duskBefore = Crusade.World.DuskArmed;

            // --- Case 1: Full bag atomic refusal (zero overwrite, zero ground drop) ---
            UnequipArmor();
            for (int i = 0; i < 58; i++) Pilot.inventory[i].TurnToAir();
            for (int i = 0; i < 50; i++) Pilot.inventory[i] = new Item(ItemID.DirtBlock, 1);
            for (int i = 54; i < 58; i++) Pilot.inventory[i] = new Item(ItemID.DirtBlock, 1);
            int groundItemsBefore = Main.item.Count(i => i.active);

            bool fullResult = (bool)Reflect.CallStatic("WrathAccess", "IssueLoadout", Pilot);
            bool allDirtIntact = Enumerable.Range(0, 50).All(i => Pilot.inventory[i].type == ItemID.DirtBlock && Pilot.inventory[i].stack == 1) &&
                                 Enumerable.Range(54, 4).All(i => Pilot.inventory[i].type == ItemID.DirtBlock && Pilot.inventory[i].stack == 1);
            bool armorStillEmpty = Pilot.armor[0].IsAir && Pilot.armor[1].IsAir && Pilot.armor[2].IsAir;
            int groundItemsAfter = Main.item.Count(i => i.active);
            bool fullBagOk = !fullResult && allDirtIntact && armorStillEmpty && groundItemsAfter == groundItemsBefore;
            Guard.RecordCheck("access_full_bag_refusal", fullBagOk,
                $"returned={fullResult}, allDirtIntact={allDirtIntact}, armorEmpty={armorStillEmpty}, groundItems={groundItemsBefore}->{groundItemsAfter}");

            // --- Case 2: Equipped Scout armor preserved + safe issue to empty slots + idempotent second call ---
            EquipArmor("Scout");
            for (int i = 0; i < 20; i++) Pilot.inventory[i].TurnToAir();
            for (int i = 54; i < 58; i++) Pilot.inventory[i].TurnToAir();

            bool issued1 = (bool)Reflect.CallStatic("WrathAccess", "IssueLoadout", Pilot);
            bool scoutKept = Pilot.armor[0].type == Reflect.ItemType("ScoutHelmet") &&
                             Pilot.armor[1].type == Reflect.ItemType("ScoutBreastplate") &&
                             Pilot.armor[2].type == Reflect.ItemType("ScoutGreaves");
            bool dirtKept = Enumerable.Range(20, 30).All(i => Pilot.inventory[i].type == ItemID.DirtBlock && Pilot.inventory[i].stack == 1);
            string[] expectedGear =
            {
                "AstartesHelmet", "AstartesBreastplate", "AstartesGreaves",
                "Chainsword", "Bolter", "ThunderHammer",
                "DreadnoughtCore", "KnightCore", "DropFlare", "AirstrikePod", "OrbitalTargeter"
            };
            bool allGearPresent = expectedGear.All(name => Pilot.CountItem(Reflect.ItemType(name)) == 1);
            int boltsAfter1 = Pilot.CountItem(Reflect.ItemType("BoltRound"));

            // Idempotent second call must not duplicate items or alter stacks
            bool issued2 = (bool)Reflect.CallStatic("WrathAccess", "IssueLoadout", Pilot);
            bool noDuplicates = expectedGear.All(name => Pilot.CountItem(Reflect.ItemType(name)) == 1);
            int boltsAfter2 = Pilot.CountItem(Reflect.ItemType("BoltRound"));

            bool equipGuardOk = issued1 && scoutKept && dirtKept && allGearPresent && boltsAfter1 >= 500 &&
                                issued2 && noDuplicates && boltsAfter2 == boltsAfter1;
            Guard.RecordCheck("access_safe_loadout_equip_guard", equipGuardOk,
                $"issued1={issued1}, scoutKept={scoutKept}, dirtKept={dirtKept}, allGear={allGearPresent}, bolts={boltsAfter1}, idempotent={issued2 && noDuplicates && boltsAfter2 == boltsAfter1}");

            // --- Case 3: Empty armor slots auto-equip Astartes & world records untouched ---
            UnequipArmor();
            int aHelm = Reflect.ItemType("AstartesHelmet"), aBody = Reflect.ItemType("AstartesBreastplate"), aLegs = Reflect.ItemType("AstartesGreaves");
            for (int i = 0; i < 58; i++)
                if (Pilot.inventory[i].type == aHelm || Pilot.inventory[i].type == aBody || Pilot.inventory[i].type == aLegs)
                    Pilot.inventory[i].TurnToAir();

            bool issued3 = (bool)Reflect.CallStatic("WrathAccess", "IssueLoadout", Pilot);
            bool autoEquipped = Pilot.armor[0].type == aHelm && Pilot.armor[1].type == aBody && Pilot.armor[2].type == aLegs;
            bool worldUnchanged = Crusade.World.Defended == defBefore && Crusade.World.Defeated == defeatBefore && Crusade.World.DuskArmed == duskBefore;
            Guard.RecordCheck("access_auto_equip_and_world_safe", issued3 && autoEquipped && worldUnchanged,
                $"issued3={issued3}, autoEquipped={autoEquipped}, worldRecordsUnchanged={worldUnchanged}");

            // Restore clean inventory for next phase
            for (int i = 0; i < 58; i++) Pilot.inventory[i].TurnToAir();
            SetPhase("legions_sample");
        }
    }

    private void TickLegionsSample()
    {
        var dp = Pilot.GetModPlayer<DoctrinePlayer>();
        if (_phaseTick == 2)
        {
            ClearTargetsAndShots();
            ResetPlayerPosition();
            _legionProjs = _legionHits = _legionDamage = 0;

            // Keybind safety check (must register LegionArt/LegionCodex and never conflict with O/V/Space)
            var keybinds = Reflect.GetWarhammerKeybinds().ToArray();
            var legionBinds = keybinds.Where(k => k.name is "LegionArt" or "LegionCodex").ToArray();
            var conflicts = legionBinds.Where(k => k.keys.Contains("O") || k.keys.Contains("V") || k.keys.Contains("Space"))
                                       .Select(k => k.name).ToArray();

            LegionDebugApi.OpenUi();
            bool uiOpened = LegionDebugApi.IsUiOpen;
            if (uiOpened) Guard.RequestStill("19_legions_codex_zh");
            Guard.Log("legions_ui_open", new { uiOpened, binds = legionBinds.Select(b => $"{b.name}={string.Join("/", b.keys)}").ToArray() });
            // Defer recording until close at tick 16
            if (legionBinds.Length != 2 || conflicts.Length > 0)
                Guard.RecordCheck("legions_keybind_and_ui", false, $"binds={legionBinds.Length}, conflicts=[{string.Join(",", conflicts)}]");
        }
        else if (_phaseTick == 16)
        {
            bool wasOpen = LegionDebugApi.IsUiOpen;
            LegionDebugApi.CloseUi();
            bool closed = !LegionDebugApi.IsUiOpen;
            var keybinds = Reflect.GetWarhammerKeybinds().Where(k => k.name is "LegionArt" or "LegionCodex").ToArray();
            bool noConflict = keybinds.Length == 2 && keybinds.All(k => !k.keys.Contains("O") && !k.keys.Contains("V") && !k.keys.Contains("Space"));
            string artKey = Reflect.GetStaticMember("DoctrineSystem", "ArtKeyLabel") as string;
            string codexKey = Reflect.GetStaticMember("DoctrineSystem", "CodexKeyLabel") as string;
            if (noConflict)
                Guard.RecordCheck("legions_keybind_and_ui", wasOpen && closed && artKey == "G" && codexKey == "K",
                    $"binds=[{string.Join(",", keybinds.Select(k => k.name + ":" + string.Join("/", k.keys)))}], displayed={artKey}/{codexKey}, uiOpened={wasOpen}, uiClosed={closed}");

            // Step 2: Unarmored cast must be blocked
            UnequipArmor();
            LegionDebugApi.ResetCooldown(Pilot);
        }
        else if (_phaseTick == 24)
        {
            bool blockedCast = !LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(180, -20));
            bool noCdOnBlocked = dp.CooldownTicks == 0 && _legionProjs == 0;
            Guard.RecordCheck("legions_unarmored_guard", blockedCast && noCdOnBlocked,
                $"blocked={blockedCast}, cd={dp.CooldownTicks}, projs={_legionProjs}");

            // Step 3: Equip Astartes and cast Ultramarines active art against real target
            EquipArmor("Astartes");
            LegionDebugApi.SetLegion(Pilot, LegionId.Ultramarines, forceUnlock: false);
            LegionDebugApi.ResetCooldown(Pilot);
            SpawnTarget(165, 0, 12000);
        }
        else if (_phaseTick == 36)
        {
            bool castOk = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(165, -24));
            Guard.Log("legions_cast", new { castOk, legion = dp.SelectedLegion.ToString(), cd = dp.CooldownTicks, active = Reflect.Get<int>(dp, "ActiveTicks") });
        }
        else if (_phaseTick == 44)
        {
            Guard.RequestStill("20_legions_art_cast");
        }
        else if (_phaseTick == 110)
        {
            int activeTicks = Reflect.Get<int>(dp, "ActiveTicks");
            bool castWorked = dp.CooldownTicks > 0 && _legionProjs > 0 && _legionHits > 0 && _legionDamage > 0;
            Guard.RecordCheck("legions_sample_art_cast", castWorked,
                $"legion={dp.SelectedLegion}, cd={dp.CooldownTicks}, active={activeTicks}, projs={_legionProjs}, hits={_legionHits}, dmg={_legionDamage}");
            CheckLegionPreviews(dp);
            SetPhase("cleanup");
        }
    }

    private void CheckLegionPreviews(DoctrinePlayer dp)
    {
        // Simulate a player who already has a cooldown and previews a different *starter*.
        // Merely rejecting locked Legion writes would miss this case.
        var before = new TagCompound();
        dp.SaveData(before);
        var original = dp.SelectedLegion;
        var starter = Enum.GetValues<LegionId>().First(id => id != original && dp.IsPermanentlyUnlocked(id));
        int cd = dp.CooldownTicks;
        int oldRank = dp.GetRank(starter);
        bool savedStateMatches()
        {
            var current = new TagCompound();
            dp.SaveData(current);
            return before.GetInt("selectedLegion") == current.GetInt("selectedLegion")
                && before.GetInt("unlockedMask") == current.GetInt("unlockedMask")
                && before.GetInt("cooldownTicks") == current.GetInt("cooldownTicks")
                && before.GetIntArray("masteryXp").SequenceEqual(current.GetIntArray("masteryXp"));
        }

        bool rankPreview = LegionDebugApi.SetRank(Pilot, starter, 3)
            && LegionDebugApi.GetSnapshot(Pilot).DebugUnlockAll && dp.GetRank(starter) == 3;
        LegionDebugApi.SetLegion(Pilot, starter);
        LegionDebugApi.ResetCooldown(Pilot);
        bool autoSave = dp.SelectedLegion == starter && dp.CooldownTicks == 0 && savedStateMatches();
        LegionDebugApi.UnlockAll(Pilot, false);
        bool restored = dp.SelectedLegion == original && dp.GetRank(starter) == oldRank
            && dp.CooldownTicks == cd && savedStateMatches();
        Guard.RecordCheck("legions_rank_preview_isolated", cd > 0 && oldRank < 3 && rankPreview && autoSave && restored,
            $"starter={starter}, priorRank={oldRank}, trial={rankPreview}, autosave={autoSave}, restored={restored}, cd={cd}");

        // Exercise the same helper as the Codex Test Cast button against a locked selection.
        var testCast = typeof(LegionDebugApi).GetMethod("TestCast", BindingFlags.Static | BindingFlags.NonPublic);
        var locked = LegionId.BlackLegion;
        bool wasLocked = !dp.IsUnlocked(locked);
        bool triggered = testCast?.Invoke(null, new object[] { Pilot, locked }) is true;
        bool correctTarget = dp.SelectedLegion == locked && dp.CooldownTicks > 0 && savedStateMatches();
        LegionDebugApi.UnlockAll(Pilot, false);
        bool clean = !dp.IsUnlocked(locked) && dp.SelectedLegion == original && savedStateMatches();
        Guard.RecordCheck("legions_test_cast_isolated", wasLocked && triggered && correctTarget && clean,
            $"locked={wasLocked}, cast={triggered}, correctTarget={correctTarget}, restored={clean}");
    }

    private void TickCleanup()
    {
        if (_phaseTick == 5)
        {
            ClearTargetsAndShots();
            bool controlAlive = _controlNpc != null && _controlNpc.active;
            Guard.RecordCheck("arena_cleanup_isolation", controlAlive, $"controlNpcAlive={controlAlive}");
            Guard.WriteResult(true, "Singleplayer Emperor's Wrath regression complete", new { ticks = _tick });
            Main.instance.Exit();
        }
    }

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

        player.controlUseItem = _ctrlUse;
        player.controlUseTile = _ctrlRight;
        Main.mouseLeft = _ctrlUse;
        Main.mouseRight = _ctrlRight;
        player.controlJump = _ctrlJump;
        player.controlDown = _ctrlDown;
        player.controlMount = _ctrlMount;
        player.controlLeft = _ctrlMoveLeft;
        player.controlRight = _ctrlMoveRight;

        if (_ctrlAlt && _ctrlUse && player.itemAnimation == 0)
            player.altFunctionUse = 1;
        if (!_ctrlUse) player.releaseUseItem = true;
        if (!_ctrlRight) Main.mouseRightRelease = true;
    }

    internal void LogInputLifecycle(string hook, Player player)
    {
        if (!Running || player.whoAmI != Main.myPlayer || _phase != "armor_astartes_pack") return;
        if (_phaseTick is (>= 154 and <= 158) or (>= 284 and <= 286))
        {
            var pa = player.GetModPlayer<PowerArmor>();
            Guard.Log("diag_" + hook, new
            {
                pt = _phaseTick,
                cR = player.controlRight,
                rR = player.releaseRight,
                cD = player.controlDown,
                cJ = player.controlJump,
                rJ = player.releaseJump,
                focus = Main.hasFocus,
                canThruster = Reflect.Get<bool>(pa, "CanUseThrusterAbilities"),
                air = Reflect.Get<int>(pa, "_airTicks"),
                tapDir = Reflect.Get<int>(pa, "_tapDir"),
                tapWin = Reflect.Get<int>(pa, "_tapWindow"),
                fuel = pa.ThrusterFuel,
                dashing = pa.IsDashing,
                diving = pa.IsDiving,
                velY = MathF.Round(player.velocity.Y, 2)
            });
        }
    }

    internal void OnProjSpawn(Projectile p)
    {
        if (!Running || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;

        if (_phase == "armor_astartes_pack")
        {
            if (name == "ThrusterDashWake") _dashWakeProjs++;
            if (name == "ThrusterSlamWave") _diveSlamProjs++;
            if (name == "ThrusterGroundRipple") _diveRippleProjs++;
        }
        else if (_phase == "arsenal_chainsword")
        {
            if (name == "ChainswordSlash")
            {
                int step = (int)MathF.Round(p.ai[0]);
                if (step == 3) _ripperProjs++;
                else _chainSlashSteps.Add(step);
            }
            if (name == "ChainswordSawProjectile") _sawProjs++;
        }
        else if (_phase == "arsenal_bolter")
        {
            if (name == "BoltProjectile")
            {
                int kind = (int)MathF.Round(p.ai[0]);
                if (_bolterSubStage == 0) _bolterPrimaryShots++;
                else if (_bolterSubStage == 1)
                {
                    _burstShots++;
                    if (kind == 1) _burstStandardCount++;
                    else if (kind == 2) _burstKrakenCount++;
                }
                else if (_bolterSubStage == 2)
                {
                    _lowAmmoShots++;
                    if (kind == 2) _lowAmmoKrakenCount++;
                }
            }
            else if (name == "MassDetonation")
            {
                if (_bolterSubStage == 0) _bolterPrimaryDets++;
                else if (_bolterSubStage == 1 && p.ai[2] >= 2f) _burstKrakenDets++;
            }
        }
        else if (_phase == "arsenal_hammer")
        {
            if (_hammerSubStage == 0)
            {
                if (name == "ThunderImpact") _hammerChargeImpacts++;
                else if (name == "SeismicWave") _hammerChargeWaves++;
                else if (name == "ThunderArc") _hammerChargeArcs++;
            }
            else
            {
                if (name == "ThunderHammerSwing" && p.ai[0] > 0.5f) _hammerLeapProjs++;
                else if (name == "ThunderImpact") _hammerLeapImpacts++;
                else if (name == "SeismicWave") _hammerLeapWaves++;
            }
        }
        else if (_phase == "walker_dreadnought")
        {
            if (name == "CannonShell")
            {
                _cannonShots++;
                if (p.ai[1] > 0f) _dreadHeRound = true;
            }
            else if (name == "SupportPulse")
            {
                int mode = (int)MathF.Round(p.ai[0]);
                if (mode == 3) _dreadTouchdownPulse = true;
                else if (mode == 0 && p.ai[1] >= 1.5f) _dreadMicroBurst = true;
                else if (mode == 2 && p.ai[1] < 0.5f) _dreadGroundSlamPulse++;
                else if (mode == 2 && p.ai[1] >= 0.5f) _dreadDropSlamPulse = true;
            }
        }
        else if (_phase == "walker_knight")
        {
            if (name == "CannonShell") _cannonShots++;
            else if (name == "SupportRocket" && p.ai[2] > 0f)
            {
                _knightSalvoRockets++;
                _knightSalvoSpawnTicks.Add(Main.GameUpdateCount);
            }
            else if (name == "SupportPulse")
            {
                int mode = (int)MathF.Round(p.ai[0]);
                if (mode == 3 && p.ai[1] >= 0.5f) _knightTouchdownPulse = true;
                else if (mode == 0 && p.ai[1] > 0.5f && p.ai[1] < 1.5f) _knightSalvoBlasts++;
            }
        }
        else if (_phase == "support_supply")
        {
            if (name == "Inbound") _inboundCount++;
        }
        else if (_phase == "support_airstrike")
        {
            if (name == "Inbound") _inboundCount++;
            else if (name == "SupportRocket") _airstrikeRockets++;
            else if (name == "SupportPulse" && (int)MathF.Round(p.ai[0]) == 0) _airstrikeBlasts++;
        }
        else if (_phase == "support_orbital")
        {
            if (name == "Inbound") _inboundCount++;
            else if (name == "SupportPulse")
            {
                int mode = (int)MathF.Round(p.ai[0]);
                if (mode == 1) _orbitalLanceProjs++;
                else if (mode == 4) _orbitalCollarProjs++;
            }
        }
        else if (_phase == "legions_sample")
        {
            if (name.StartsWith("Doctrine", StringComparison.Ordinal)) _legionProjs++;
        }
    }

    internal void OnProjHitNpc(Projectile p, NPC target, int damage)
    {
        if (!Running || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;

        if (_phase == "armor_astartes_pack")
        {
            if (name == "ThrusterDashWake") { _dashWakeHits++; _dashWakeDamage += damage; }
            if (name is "ThrusterSlamWave" or "ThrusterGroundRipple") { _diveHits++; _diveDamage += damage; }
        }
        else if (_phase == "arsenal_chainsword")
        {
            if (target.HasBuff(Reflect.BuffType("ChainsawBleed"))) _chainBleedSeen = true;
            if (name == "ChainswordSlash")
            {
                int step = (int)MathF.Round(p.ai[0]);
                if (step == 3) { _ripperHits++; _ripperDamage += damage; }
                else { _chainComboHits++; _chainComboDamage += damage; }
            }
            else if (name == "ChainswordSawProjectile") { _sawHits++; _sawDamage += damage; }
        }
        else if (_phase == "arsenal_bolter")
        {
            if (_bolterSubStage == 0)
            {
                if (name == "BoltProjectile") _bolterPrimaryHits++;
                else if (name == "MassDetonation") _bolterPrimaryDetHits++;
            }
            else if (_bolterSubStage == 1)
            {
                if (name is "BoltProjectile" or "MassDetonation") { _burstHits++; _burstDamage += damage; }
            }
        }
        else if (_phase == "arsenal_hammer")
        {
            if (_hammerSubStage == 0) { _hammerChargeHits++; _hammerChargeDamage += damage; }
            else { _hammerLeapHits++; _hammerLeapDamage += damage; }
        }
        else if (_phase == "walker_dreadnought")
        {
            if (name == "CannonShell") _cannonHits++;
            else if (_dreadSubStage == 1) _dreadGroundSlamHits++;
            else if (_dreadSubStage == 2) _dreadDropSlamHits++;
        }
        else if (_phase == "walker_knight")
        {
            if (name == "CannonShell") _cannonHits++;
            else if (name is "SupportRocket" or "SupportPulse") _knightSalvoHits++;
        }
        else if (_phase == "support_airstrike")
        {
            _airstrikeHits++;
        }
        else if (_phase == "support_orbital")
        {
            if (ReferenceEquals(target, _orbitalColumnNpc)) { _orbitalColumnHits++; _orbitalColumnDamage += damage; }
            if (ReferenceEquals(target, _orbitalCollarNpc)) { _orbitalCollarHits++; _orbitalCollarDamage += damage; }
        }
        else if (_phase == "legions_sample")
        {
            if (name.StartsWith("Doctrine", StringComparison.Ordinal)) { _legionHits++; _legionDamage += damage; }
        }
    }

    internal void OnMeleeHitNpc(Item item, NPC target, int damage)
    {
        if (!Running || item.ModItem?.Mod.Name != "Warhammer40kMod") return;
        if (target.HasBuff(Reflect.BuffType("ChainsawBleed"))) _chainBleedSeen = true;
    }

    internal bool IsPinnedTarget(NPC npc)
    {
        if (!Running) return false;
        if (ReferenceEquals(npc, _controlNpc)) return true;
        return _targets.Contains(npc);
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
