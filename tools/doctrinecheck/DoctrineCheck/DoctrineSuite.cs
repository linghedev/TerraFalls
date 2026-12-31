using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Doctrines;

namespace DoctrineCheck;

internal sealed class LegionSweepRecord
{
    public int id { get; set; }
    public string key { get; set; }
    public string name { get; set; }
    public string art { get; set; }
    public bool castOk { get; set; }
    public int expectedCooldown { get; set; }
    public int actualCooldownOnCast { get; set; }
    public int cooldownAfterWait { get; set; }
    public bool cooldownTickedDown { get; set; }
    public bool recastBlocked { get; set; }
    public int projectilesSpawned { get; set; }
    public string[] projectileTypes { get; set; }
    public int enemyHits { get; set; }
    public int totalDamage { get; set; }
    public bool critSeen { get; set; }
    public string[] debuffsOnTarget { get; set; }
    public string mechanicNote { get; set; }
    public bool passed { get; set; }
}

internal sealed class ProbeCommandCaller : CommandCaller
{
    public CommandType CommandType => CommandType.Chat;
    public Player Player { get; }
    public List<string> Replies { get; } = new();

    public ProbeCommandCaller(Player player) => Player = player;
    public void Reply(string text, Color color = default) => Replies.Add(text);
}

public sealed class DoctrineLab : ModSystem
{
    internal static DoctrineLab Current;
    private static DoctrineGuard Guard => DoctrineGuard.Instance;
    private static Player Pilot => Main.LocalPlayer;
    private static DoctrinePlayer Dp => Pilot.GetModPlayer<DoctrinePlayer>();

    private bool _selected, _entered;
    private int _menuTicks, _tick;
    private string _phase = "init";
    private int _phaseTick;
    private Vector2 _origin, _camera;
    private int _arenaTileX, _arenaTileY;
    private readonly List<NPC> _targets = new();
    private readonly List<NPC> _protectedNpcs = new();

    private bool _ctrlUse;
    private bool _ctrlRightUse;
    private Vector2 _aimWorld;

    // Per-subtest telemetry
    private readonly List<string> _projSpawned = new();
    private readonly List<string> _weaponProjSpawned = new();
    private int _projHits;
    private int _projDamage;
    private bool _critSeen;
    private int _protectedHits;
    private int _npcKills;
    private int _hostileProjId = -1;
    private bool _hostileIntercepted;
    private int _ifZoneProjId = -1;
    private float _ifInterceptCount;

    // 24-legion sweep state
    private int _sweepIdx;
    private int _sweepExpectedCd;
    private int _sweepActualCd;
    private bool _sweepCastOk;
    private bool _sweepRecastBlocked;
    private float _sweepPreHeat;
    private bool _sweepPreDebuffs;
    private int _sweepPreZeal;
    private int _sweepPostZeal;
    private int[] _xpBeforeSweep;
    private readonly List<LegionSweepRecord> _sweepRecords = new();

    // Trial pollution tracking
    private uint _preTrialMask;
    private int[] _preTrialXp;
    private int _salXpBeforeDelayed;
    private int _delayedProjAfterOff;

    // Keybind test tracking
    private List<string> _origArtKeys;
    private List<string> _origCodexKeys;
    private bool _hadOrigArtKeys;
    private bool _hadOrigCodexKeys;
    private bool _kbDefaultDisplayOk;
    private bool _kbCustomDisplayOk;
    private bool _kbCustomOldBlockedOk;
    private bool _kbCustomNewWorksOk;
    private bool _kbClearedDisplayOk;
    private bool _kbClearedBlockedOk;
    private bool _kbUninitDisplayOk;
    private bool _kbUninitFallbackOk;

    // Black Templars held-weapon tracking
    private bool _btChainLeftOk;
    private bool _btChainRightOk;
    private bool _btHammerChargeNoLeakOk;
    private bool _btHammerReleaseOk;
    private int _btHammerProjId = -1;

    // Blink 3-legion probe tracking
    private static readonly LegionId[] BlinkLegions = { LegionId.RavenGuard, LegionId.NightLords, LegionId.Carcharodons };
    private int _blinkLegionIdx;
    private int _blinkCaseIdx; // 0=flat_y5, 1=flat_y18, 2=wall, 3=lava right, 4=lava left
    private Vector2 _blinkBeforePos;
    private float _blinkDist;
    private float _blinkImmCenterX;
    private Vector2 _blinkImmVel;
    private bool _blinkImmLava;
    private bool _blinkAnyLavaTick;
    private float _blinkObstacleEdgeX;
    private readonly List<string> _blinkY5Details = new();
    private readonly List<string> _blinkY18Details = new();
    private readonly List<string> _blinkWallDetails = new();
    private readonly List<string> _blinkLavaDetails = new();
    private bool _blinkY5AllOk = true;
    private bool _blinkY18AllOk = true;
    private bool _blinkWallAllOk = true;
    private bool _blinkLavaAllOk = true;

    // Armor-removal mid-art tracking
    private int _unequipCdBefore;
    private int _unequipActiveImmediate;
    private int _unequipDefImmediate;
    private int _unequipIfCdBefore;

    // Default ultramarines tracking
    private readonly List<int> _volley = new(3);
    private int _expectedAstartes;
    private int _expectedTerminator;
    private int[] _astartesVolley = Array.Empty<int>();
    private int _umDamageAstartes;
    private int _umCdAstartes;
    private int _umDamageTerm;
    private int _umCdTerm;
    private float _umDmgMultBefore;
    private float _umDmgMultDuring;
    private float _umCritBefore;
    private float _umCritDuring;

    internal bool Running => Guard?.Active == true && !Guard.IsPrep && _entered && !Main.gameMenu && !Guard.Done &&
                             Main.netMode == NetmodeID.SinglePlayer && Main.LocalPlayer.active;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal void OnMenuTick()
    {
        if (_selected || !Main.gameMenu || Guard == null || Guard.IsPrep) return;
        if (++_menuTicks >= 8 && Main.menuMode == 0)
        {
            _selected = true;
            string plrPath = Path.Combine(Main.SavePath, "Players", Guard.TargetPlayer + ".plr");
            string wldPath = Path.Combine(Main.SavePath, "Worlds", "DoctrineField.wld");
            if (!File.Exists(plrPath)) throw new FileNotFoundException("Missing isolated player", plrPath);
            if (!File.Exists(wldPath)) throw new FileNotFoundException("Missing isolated world", wldPath);
            var pf = Player.GetFileData(plrPath, false);
            if (pf == null || pf.IsCloudSave) throw new InvalidOperationException("Invalid isolated player file");
            pf.SetAsActive();
            var wf = WorldFile.GetAllMetadata(wldPath, false);
            if (wf == null || wf.IsCloudSave || wf.Name != "DoctrineField")
                throw new InvalidOperationException("Invalid isolated world file");
            wf.SetAsActive();
            Guard.Log("launch", new { mode = Guard.Mode, player = pf.Name, world = wf.Name });
            Main.menuMode = 10;
            WorldGen.playWorld();
        }
    }

    public override void OnWorldLoad()
    {
        if (Guard?.Active != true || Guard.IsPrep || Main.netMode != NetmodeID.SinglePlayer) return;
        Main.autoSave = false;
        _entered = true;
        _tick = 0;
        _phase = "setup";
        _phaseTick = 0;
        Guard.Log("world_loaded", new
        {
            mode = Guard.Mode,
            player = Pilot.name,
            world = Main.worldName,
            lang = Language.ActiveCulture.Name
        });
    }

    private void SetPhase(string next)
    {
        _phase = next;
        _phaseTick = 0;
        _ctrlUse = false;
        _ctrlRightUse = false;
        Guard.Log("phase", new { next });
    }

    private void ResetTelemetry()
    {
        _volley.Clear();
        _projSpawned.Clear();
        _weaponProjSpawned.Clear();
        _projHits = 0;
        _projDamage = 0;
        _critSeen = false;
        _protectedHits = 0;
        _npcKills = 0;
        _hostileProjId = -1;
        _hostileIntercepted = false;
        _ifZoneProjId = -1;
        _ifInterceptCount = 0f;
        _btHammerProjId = -1;
    }

    private void ClearArenaEntities()
    {
        foreach (var n in Main.ActiveNPCs)
        {
            if (!n.townNPC || _protectedNpcs.Contains(n))
                n.active = false;
        }
        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile?.Mod.Name == "Warhammer40kMod" || p.whoAmI == _hostileProjId)
                p.active = false;
        }
        _targets.Clear();
        _protectedNpcs.Clear();
    }

    private NPC SpawnEnemy(float dx, float dy = 0f, int hp = 8000, string npcName = "PlagueMarine")
    {
        int type = Reflect.NpcType(npcName);
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)(_origin.X + dx), (int)(_origin.Y + dy), type);
        if (slot >= Main.maxNPCs) throw new InvalidOperationException("No NPC slot available");
        var n = Main.npc[slot];
        n.Bottom = _origin + new Vector2(dx, dy);
        n.life = n.lifeMax = hp;
        n.damage = n.defDamage = 0;
        n.knockBackResist = 0f;
        n.velocity = Vector2.Zero;
        n.direction = n.spriteDirection = -1;
        n.SpawnedFromStatue = false;
        _targets.Add(n);
        return n;
    }

    private NPC SpawnProtectedNpc(int npcId, float dx)
    {
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)(_origin.X + dx), (int)_origin.Y, npcId);
        if (slot >= Main.maxNPCs) throw new InvalidOperationException("No NPC slot available");
        var n = Main.npc[slot];
        n.Bottom = _origin + new Vector2(dx, 0f);
        n.velocity = Vector2.Zero;
        _protectedNpcs.Add(n);
        return n;
    }

    private void EquipArmor(string prefix)
    {
        if (string.IsNullOrEmpty(prefix))
        {
            for (int i = 0; i < 3; i++) Pilot.armor[i].TurnToAir();
            return;
        }
        Pilot.armor[0] = new Item(Reflect.ItemType(prefix + "Helmet"));
        Pilot.armor[1] = new Item(Reflect.ItemType(prefix + "Breastplate"));
        Pilot.armor[2] = new Item(Reflect.ItemType(prefix + "Greaves"));
    }

    private void ResetPlayer(float dx = 0f)
    {
        Pilot.Bottom = _origin + new Vector2(dx, 0f);
        Pilot.fallStart = (int)(_origin.Y / 16f);
        Pilot.velocity = Vector2.Zero;
        Pilot.ChangeDir(1);
        Pilot.statLife = Pilot.statLifeMax2;
        Pilot.statMana = Pilot.statManaMax2;
        Pilot.lavaImmune = false;
        Pilot.ClearBuff(BuffID.ObsidianSkin);
        Reflect.Call(Dp, "ResetTransientState");
        LegionDebugApi.ResetCooldown(Pilot);
    }

    private void BuildFlatArenaFloor()
    {
        int x = _arenaTileX;
        int y = _arenaTileY;
        for (int i = x - 80; i <= x + 80; i++)
        {
            for (int j = y - 55; j <= y + 8; j++)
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
    }

    private void SetupArena()
    {
        int x = Main.spawnTileX + 120;
        int y = (int)Main.worldSurface - 32;
        if (!WorldGen.InWorld(x, y, 100)) throw new InvalidOperationException("Arena out of bounds");
        _arenaTileX = x;
        _arenaTileY = y;
        _origin = new Vector2(x * 16 + 8, y * 16);
        _camera = _origin + new Vector2(100f, -80f);
        bool night = Guard.Mode == "night_zh";
        Main.dayTime = !night;
        Main.time = night ? 16200 : 36000;
        if (Guard.Mode is "main_zh" or "night_zh")
        {
            var opts = ModContent.GetInstance<BattleOptions>();
            Guard.RecordCheck(night ? "art_night_reduced" : "art_day_standard",
                opts.ReduceFlashes == night && opts.CameraImpulse == (night ? 0 : 65),
                $"night={night}, reduced={opts.ReduceFlashes}, shake={opts.CameraImpulse}");
        }
        Main.raining = false;
        Main.rainTime = 0;
        Main.mapStyle = 0;
        Main.GameZoomTarget = 1f;
        Main.hideUI = false;
        Main.UIScale = 1f;

        BuildFlatArenaFloor();

        if (Pilot.mount.Active) Pilot.mount.Dismount(Pilot);
        Pilot.ConsumedLifeCrystals = 15;
        Pilot.ConsumedManaCrystals = 9;
        Pilot.statLife = Pilot.statLifeMax = 400;
        Pilot.statMana = Pilot.statManaMax = 200;
        Pilot.Bottom = _origin;
        Pilot.velocity = Vector2.Zero;
        Pilot.ChangeDir(1);
        _aimWorld = _origin + new Vector2(140f, -16f);
    }

    private static int[] SnapshotXp(DoctrinePlayer dp)
    {
        var arr = new int[LegionCatalog.Count];
        for (int i = 0; i < LegionCatalog.Count; i++)
            arr[i] = dp.GetXp((LegionId)i);
        return arr;
    }

    private static bool HasCjk(string s) => !string.IsNullOrEmpty(s) && s.Any(c => c >= '\u4e00' && c <= '\u9fff');

    private static string GetArtKeyLabel() => Reflect.GetStaticMember(typeof(DoctrineSystem), "ArtKeyLabel")?.ToString() ?? "";
    private static string GetCodexKeyLabel() => Reflect.GetStaticMember(typeof(DoctrineSystem), "CodexKeyLabel")?.ToString() ?? "";

    private static Dictionary<string, List<string>> GetKeyboardKeyStatus()
    {
        var profile = PlayerInput.CurrentProfile;
        if (profile?.InputModes != null && profile.InputModes.TryGetValue(InputMode.Keyboard, out var cfg))
            return cfg?.KeyStatus;
        return null;
    }

    private static void FeedKeyboardKey(Keys key)
    {
        Main.hasFocus = true;
        Main.keyState = key == Keys.None ? new KeyboardState() : new KeyboardState(key);

        var profileStatus = GetKeyboardKeyStatus();
        var triggers = PlayerInput.Triggers?.Current?.KeyStatus;
        if (triggers == null) return;

        foreach (string fullName in new[] { "Warhammer40kMod/LegionArt", "Warhammer40kMod/LegionCodex" })
        {
            bool pressed = false;
            if (key != Keys.None && profileStatus != null && profileStatus.TryGetValue(fullName, out var bindings) && bindings != null)
            {
                foreach (string b in bindings)
                {
                    if (!string.IsNullOrWhiteSpace(b) && Enum.TryParse<Keys>(b.Trim(), true, out Keys boundKey) && boundKey == key)
                    {
                        pressed = true;
                        break;
                    }
                }
            }
            if (triggers.ContainsKey(fullName))
                triggers[fullName] = pressed;
        }
    }

    private static Rectangle GetDoctrineHudRectSafe(Player player)
    {
        var modAsm = typeof(DoctrinePlayer).Assembly;
        var dockType = modAsm.GetType("Warhammer40kMod.Common.UI.TacticalDock");
        if (dockType == null) return Rectangle.Empty;
        var m = dockType.GetMethod("GetDoctrineHudRect", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (m == null) return Rectangle.Empty;
        object[] args = { player, 0f };
        object res = m.Invoke(null, args);
        return res is Rectangle r ? r : Rectangle.Empty;
    }

    public override void PreUpdatePlayers()
    {
        if (!Running) return;
        try
        {
            _tick++;
            _phaseTick++;
            if (_tick > 18000)
            {
                Guard.RecordCheck("timeout", false, $"Timed out in mode={Guard.Mode} phase={_phase} tick={_tick}");
                Guard.WriteResult(false, "Suite timed out");
                Main.instance.Exit();
                return;
            }

            Pilot.immune = true;
            Pilot.immuneTime = 4;
            Pilot.immuneNoBlink = true;

            if (Guard.Mode is "main_zh" or "night_zh")
                TickMainZh();
            else if (Guard.Mode == "switch_beta")
                TickSwitchBeta();
            else if (Guard.Mode == "reload_alpha")
                TickReloadAlpha();
            else if (Guard.Mode == "codex_en")
                TickCodexEn();
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("unhandled_exception", false, $"mode={Guard.Mode} phase={_phase}: {ex}");
            Guard.WriteResult(false, ex.ToString());
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // MODE 1: main_zh (BrotherAlpha)
    // =========================================================================
    private void TickMainZh()
    {
        switch (_phase)
        {
            case "setup":
                if (_phaseTick == 8)
                {
                    SetupArena();
                    AuditKeybindsAndLocalization("zh-Hans");
                    SetPhase("armor_gates");
                }
                break;

            case "armor_gates":
                TickArmorGates();
                break;

            case "default_ultramarines":
                TickDefaultUltramarines();
                break;

            case "terminator_boost":
                TickTerminatorBoost();
                break;

            case "codex_ui":
                TickCodexUi();
                break;

            case "keybind_tests":
                TickKeybindTests();
                break;

            case "trial_pollution":
                TickTrialPollution();
                break;

            case "sweep_24":
                TickSweep24();
                break;

            case "black_templars_weapons":
                TickBlackTemplarsWeapons();
                break;

            case "blink_ground_aim_probe":
                TickBlinkGroundAimProbe();
                break;

            case "target_filter_safety":
                TickTargetFilterSafety();
                break;

            case "armor_removal":
                TickArmorRemoval();
                break;

            case "save_and_exit":
                TickSaveAlphaAndExit();
                break;
        }
    }

    private void AuditKeybindsAndLocalization(string expectedLang)
    {
        var keybinds = Reflect.GetWarhammerKeybinds();
        var artKb = keybinds.FirstOrDefault(k => k.name == "LegionArt");
        var codexKb = keybinds.FirstOrDefault(k => k.name == "LegionCodex");
        var conflicts = keybinds.Where(k => k.name is "LegionArt" or "LegionCodex")
            .Where(k => k.keys.Contains("O") || k.keys.Contains("V") || k.keys.Contains("Space"))
            .Select(k => k.name).ToArray();
        bool kbOk = artKb != null && codexKb != null && conflicts.Length == 0;
        Guard.RecordCheck("keybinds_registered_no_conflict", kbOk,
            $"LegionArt=[{string.Join(",", artKb?.keys ?? Array.Empty<string>())}], LegionCodex=[{string.Join(",", codexKb?.keys ?? Array.Empty<string>())}], conflicts=[{string.Join(",", conflicts)}]");

        var missing = new List<string>();
        foreach (var p in LegionCatalog.All)
        {
            foreach (string field in new[] { "Name", "Art", "Summary", "Rank3" })
            {
                string full = $"Mods.Warhammer40kMod.Doctrines.Legions.{p.Key}.{field}";
                if (!Language.Exists(full))
                    missing.Add(full);
                else
                {
                    string v = Language.GetTextValue(full);
                    if (string.IsNullOrWhiteSpace(v) || v.StartsWith("Mods.") || (expectedLang == "zh-Hans" && !HasCjk(v)))
                        missing.Add($"{full}=>{v}");
                }
            }
        }
        foreach (string proj in new[] { "DoctrineShockwaveProj", "DoctrineLanceProj", "DoctrineBladeProj", "DoctrineZoneProj" })
        {
            string full = $"Mods.Warhammer40kMod.Projectiles.{proj}.DisplayName";
            if (!Language.Exists(full)) missing.Add(full);
        }
        Guard.RecordCheck($"localization_{expectedLang}", Language.ActiveCulture.Name == expectedLang && missing.Count == 0,
            $"activeLang={Language.ActiveCulture.Name}, missingOrInvalid={missing.Count}" + (missing.Count > 0 ? $" sample=[{string.Join(", ", missing.Take(6))}]" : ""));
    }

    private void TickArmorGates()
    {
        if (_phaseTick == 1)
        {
            EquipArmor(null);
            ResetPlayer();
        }
        else if (_phaseTick == 6)
        {
            bool freshOk = Dp.SelectedLegion == LegionId.Ultramarines
                && Dp.UnlockedMask == LegionCatalog.StarterMask
                && Dp.CountUnlocked() == 6
                && Dp.CooldownTicks == 0
                && !Reflect.Get<bool>(Dp, "DebugUnlockAll")
                && SnapshotXp(Dp).All(x => x == 0);
            Guard.RecordCheck("fresh_character_baseline", freshOk,
                $"selected={Dp.SelectedLegion}, mask=0x{Dp.UnlockedMask:X6} (starter=0x{LegionCatalog.StarterMask:X6}), unlocked={Dp.CountUnlocked()}, cd={Dp.CooldownTicks}");

            bool unarmoredHas = Dp.HasPowerArmor;
            bool unarmoredCast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(140, -16));
            Guard.RecordCheck("gate_unarmored_blocked", !unarmoredHas && !unarmoredCast && Dp.CooldownTicks == 0,
                $"hasArmor={unarmoredHas}, cast={unarmoredCast}, cd={Dp.CooldownTicks}");

            Pilot.armor[0] = new Item(Reflect.ItemType("AstartesHelmet"));
            Pilot.armor[1] = new Item(Reflect.ItemType("AstartesBreastplate"));
            Pilot.armor[2].TurnToAir();
        }
        else if (_phaseTick == 12)
        {
            bool partialHas = Dp.HasPowerArmor;
            bool partialCast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(140, -16));
            Guard.RecordCheck("gate_partial_armor_blocked", !partialHas && !partialCast && Dp.CooldownTicks == 0,
                $"hasArmor={partialHas}, cast={partialCast}, cd={Dp.CooldownTicks}");

            EquipArmor("Scout");
        }
        else if (_phaseTick == 18)
        {
            bool scoutHas = Dp.HasPowerArmor;
            bool scoutCast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(140, -16));
            Guard.RecordCheck("gate_scout_armor_blocked", !scoutHas && !scoutCast && Dp.CooldownTicks == 0,
                $"hasArmor={scoutHas}, cast={scoutCast}, cd={Dp.CooldownTicks}");

            SetPhase("default_ultramarines");
        }
    }

    // This fresh-world, rank-I fixture has no progression modifiers. Check the
    // emitted projectiles before Terraria applies per-hit variance and crits.
    private int ExpectedVolleyBase(float armorFactor)
    {
        float ranged = MathHelper.Clamp(Pilot.GetTotalDamage(DamageClass.Ranged).ApplyTo(1f), 0.85f, 2.35f);
        return (int)MathF.Round(LegionCatalog.Get(LegionId.Ultramarines).BaseDamage * armorFactor * ranged);
    }

    private static bool VolleyMatches(int[] actual, int power) => actual.Length == 3
        && actual[0] == (int)(power * 1.15f)
        && actual[1] == (int)(power * 0.80f)
        && actual[2] == (int)(power * 0.80f);

    private void TickDefaultUltramarines()
    {
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            ResetTelemetry();
            EquipArmor("Astartes");
            ResetPlayer();
            SpawnEnemy(160f, 0f, 8000);
            // Emit realistic chat lines to verify top-left TacticalDock avoids bottom-left chat area
            for (int i = 1; i <= 5; i++)
                Main.NewText($"[战地通讯 {i}] 检验左上战术HUD与左下聊天区分离无遮挡", Color.Gold);
        }
        else if (_phaseTick == 8)
        {
            _umDmgMultBefore = Pilot.GetDamage(DamageClass.Generic).Additive;
            _umCritBefore = Pilot.GetCritChance(DamageClass.Generic);
            Rectangle hudBox = GetDoctrineHudRectSafe(Pilot);
            Guard.RecordCheck("tactical_hud_top_left_dock",
                !hudBox.IsEmpty && hudBox.X <= 40 && hudBox.Y >= 70 && hudBox.Y <= 260,
                $"hudRect=({hudBox.X},{hudBox.Y},{hudBox.Width}x{hudBox.Height})");
            Guard.RequestStill("01_hud_ready_astartes");
        }
        else if (_phaseTick == 12)
        {
            bool readyOk = Dp.HasPowerArmor && !Dp.IsTerminator && Dp.IsArtReady && Dp.SelectedLegion == LegionId.Ultramarines;
            _expectedAstartes = ExpectedVolleyBase(1f);
            bool cast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(160f, -20f));
            _umCdAstartes = Dp.CooldownTicks;
            int activeTicks = Reflect.Get<int>(Dp, "ActiveTicks");
            bool recast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(160f, -20f));
            Guard.RecordCheck("default_astartes_ultramarines_cast",
                readyOk && cast && _umCdAstartes == 540 && activeTicks == 300 && !recast,
                $"ready={readyOk}, cast={cast}, cd={_umCdAstartes} (exp 540), active={activeTicks} (exp 300), recastBlocked={!recast}");
        }
        else if (_phaseTick == 16)
        {
            _umDmgMultDuring = Pilot.GetDamage(DamageClass.Generic).Additive;
            _umCritDuring = Pilot.GetCritChance(DamageClass.Generic);
            Guard.RequestStill("02_ultramarines_cast_active");
        }
        else if (_phaseTick == 48)
        {
            _umDamageAstartes = _projDamage;
            _astartesVolley = _volley.ToArray();
            int cdNow = Dp.CooldownTicks;
            bool buffOk = (_umDmgMultDuring - _umDmgMultBefore) >= 0.13f && (_umCritDuring - _umCritBefore) >= 9.5f;
            bool cdTicked = cdNow > 0 && cdNow < _umCdAstartes - 25;
            bool hitOk = _projHits >= 1 && _umDamageAstartes > 0;
            Guard.RecordCheck("default_ultramarines_hit_buff_cd",
                hitOk && buffOk && cdTicked,
                $"hits={_projHits}, dmg={_umDamageAstartes}, projs={_projSpawned.Count}, dmgBonus={_umDmgMultDuring - _umDmgMultBefore:0.00}, critBonus={_umCritDuring - _umCritBefore:0.0}, cd={_umCdAstartes}->{cdNow}");
            SetPhase("terminator_boost");
        }
    }

    private void TickTerminatorBoost()
    {
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            ResetTelemetry();
            EquipArmor("Terminator");
            ResetPlayer();
            SpawnEnemy(160f, 0f, 8000);
        }
        else if (_phaseTick == 10)
        {
            bool isTerm = Dp.HasPowerArmor && Dp.IsTerminator;
            _expectedTerminator = ExpectedVolleyBase(1.22f);
            bool cast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(160f, -20f));
            _umCdTerm = Dp.CooldownTicks;
            Guard.RecordCheck("terminator_armor_cd_reduction",
                isTerm && cast && _umCdTerm == 497 && _umCdTerm < _umCdAstartes,
                $"isTerm={isTerm}, cast={cast}, termCd={_umCdTerm} (exp 497) vs astartesCd={_umCdAstartes}");
        }
        else if (_phaseTick == 42)
        {
            _umDamageTerm = _projDamage;
            var termVolley = _volley.ToArray();
            bool exact = VolleyMatches(_astartesVolley, _expectedAstartes)
                && VolleyMatches(termVolley, _expectedTerminator)
                && termVolley[0] > _astartesVolley[0] && termVolley[1] > _astartesVolley[1];
            Guard.RecordCheck("terminator_armor_damage_boost",
                exact && _projHits >= 1 && _umDamageTerm > 0 && _umDamageAstartes > 0,
                $"base {_expectedAstartes}->{_expectedTerminator}, projectiles [{string.Join(",", _astartesVolley)}]->[{string.Join(",", termVolley)}], rolled damage {_umDamageAstartes}->{_umDamageTerm}, hits={_projHits}");
            SetPhase("codex_ui");
        }
    }

    private void TickCodexUi()
    {
        var uiSys = ModContent.GetInstance<DoctrineUISystem>();
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            EquipArmor("Astartes");
            ResetPlayer();
            for (int i = 1; i <= 4; i++)
                Main.NewText($"[典籍遮挡测试 {i}] 验证被动聊天滚动条不再压盖典籍底栏", Color.LightYellow);
            LegionDebugApi.OpenUi();
        }
        else if (_phaseTick == 8)
        {
            Rectangle hudWhileOpen = GetDoctrineHudRectSafe(Pilot);
            Guard.RecordCheck("codex_ui_open_hides_hud",
                LegionDebugApi.IsUiOpen && hudWhileOpen.IsEmpty,
                $"isOpen={LegionDebugApi.IsUiOpen}, hudRectEmpty={hudWhileOpen.IsEmpty}");
            Guard.RequestStill("03_codex_starter_6of24_zh");
        }
        else if (_phaseTick == 16)
        {
            var state = Reflect.GetMember(uiSys, "_state");
            Reflect.SetMember(state, "_previewLegion", LegionId.BlackLegion);
        }
        else if (_phaseTick == 22)
        {
            Guard.RequestStill("04_codex_locked_preview_zh");
        }
        else if (_phaseTick == 28)
        {
            LegionDebugApi.UnlockAll(Pilot, true);
        }
        else if (_phaseTick == 34)
        {
            Guard.RecordCheck("codex_trial_unlock_24", Dp.CountUnlocked() == 24, $"unlockedCount={Dp.CountUnlocked()}");
            Guard.RequestStill("05_codex_trial_24of24_zh");
        }
        else if (_phaseTick == 42)
        {
            Main.UIScale = 1.25f;
        }
        else if (_phaseTick == 48)
        {
            Guard.RequestStill("06_codex_uiscale125_zh");
        }
        else if (_phaseTick == 54)
        {
            // Verify active chat renders on top without closing Codex
            Main.UIScale = 1f;
            Main.drawingPlayerChat = true;
            Main.chatText = "/legion status";
        }
        else if (_phaseTick == 58)
        {
            Guard.RecordCheck("codex_active_chat_stays_open",
                LegionDebugApi.IsUiOpen && Main.drawingPlayerChat,
                $"isOpen={LegionDebugApi.IsUiOpen}, drawingChat={Main.drawingPlayerChat}");
            Guard.RequestStill("06b_codex_active_chat_zh");
        }
        else if (_phaseTick == 62)
        {
            Main.drawingPlayerChat = false;
            Main.chatText = "";
            // Test modal mutual exclusion: opening inventory closes Codex
            Main.playerInventory = true;
        }
        else if (_phaseTick == 66)
        {
            bool invClosedCodex = !LegionDebugApi.IsUiOpen && Main.playerInventory;
            // Now open Codex while inventory is open -> should dismiss inventory
            LegionDebugApi.OpenUi();
            bool codexDismissedInv = LegionDebugApi.IsUiOpen && !Main.playerInventory;
            Guard.RecordCheck("codex_modal_mutual_exclusion",
                invClosedCodex && codexDismissedInv,
                $"invClosedCodex={invClosedCodex}, codexDismissedInv={codexDismissedInv}");
        }
        else if (_phaseTick == 70)
        {
            Main.UIScale = 1f;
            Main.playerInventory = false;
            LegionDebugApi.UnlockAll(Pilot, false);
            LegionDebugApi.CloseUi();
            Guard.RecordCheck("codex_ui_close", !LegionDebugApi.IsUiOpen, $"isOpen={LegionDebugApi.IsUiOpen}");
            SetPhase("keybind_tests");
        }
    }

    private void TickKeybindTests()
    {
        var ks = GetKeyboardKeyStatus();
        const string artFull = "Warhammer40kMod/LegionArt";
        const string codexFull = "Warhammer40kMod/LegionCodex";

        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            EquipArmor("Astartes");
            ResetPlayer();
            LegionDebugApi.UnlockAll(Pilot, false);
            LegionDebugApi.CloseUi();
            Main.playerInventory = false;
            Main.drawingPlayerChat = false;
            Pilot.mouseInterface = false;
            _aimWorld = _origin + new Vector2(180f, -20f);

            if (ks != null)
            {
                _hadOrigArtKeys = ks.TryGetValue(artFull, out var a);
                _origArtKeys = a != null ? new List<string>(a) : null;
                _hadOrigCodexKeys = ks.TryGetValue(codexFull, out var c);
                _origCodexKeys = c != null ? new List<string>(c) : null;
            }

            string defArt = GetArtKeyLabel();
            string defCodex = GetCodexKeyLabel();
            var profileDump = new Dictionary<string, object>();
            if (ks != null)
            {
                foreach (string k in new[] { artFull, codexFull, "Warhammer40kMod/DebugPanel", "Warhammer40kMod/Eject" })
                {
                    bool has = ks.TryGetValue(k, out var list);
                    profileDump[k] = has ? (list == null ? "null" : $"[{string.Join(",", list)}] (count={list.Count})") : "<missing>";
                }
            }
            Guard.Log("keybind_initial_profile_state", new
            {
                profileName = PlayerInput.CurrentProfile?.Name,
                artLabel = defArt,
                codexLabel = defCodex,
                keys = profileDump
            });

            _kbDefaultDisplayOk = defArt == "G" && defCodex == "K";
            Guard.RecordCheck("keybind_default_display_zh", _kbDefaultDisplayOk,
                $"profile={PlayerInput.CurrentProfile?.Name}, art='{defArt}' (exp 'G'), codex='{defCodex}' (exp 'K'), artKeyStatus={profileDump.GetValueOrDefault(artFull)}, codexKeyStatus={profileDump.GetValueOrDefault(codexFull)}");
            FeedKeyboardKey(Keys.None);
        }
        // --- Step A2: Test untouched fresh-default G / K response BEFORE mutating KeyStatus ---
        else if (_phaseTick == 3)
        {
            LegionDebugApi.ResetCooldown(Pilot);
            FeedKeyboardKey(Keys.G);
        }
        else if (_phaseTick == 5)
        {
            bool defaultGWorks = Dp.CooldownTicks > 0;
            FeedKeyboardKey(Keys.None);
            Guard.Log("keybind_default_G_probe", new { cd = Dp.CooldownTicks, defaultGWorks });
            _kbDefaultDisplayOk = defaultGWorks; // temporarily store default G result
        }
        else if (_phaseTick == 7)
        {
            FeedKeyboardKey(Keys.K);
        }
        else if (_phaseTick == 9)
        {
            bool defaultKWorks = LegionDebugApi.IsUiOpen;
            bool defaultBothWork = _kbDefaultDisplayOk && defaultKWorks;
            Guard.RecordCheck("keybind_default_response_G_K_fresh", defaultBothWork,
                $"defaultG_cast={_kbDefaultDisplayOk} (cd={Dp.CooldownTicks}), defaultK_codexOpen={defaultKWorks}");
            LegionDebugApi.CloseUi();
            ResetPlayer();
            FeedKeyboardKey(Keys.None);
        }
        // --- Step B: Customize keys to F / H ---
        else if (_phaseTick == 12)
        {
            if (ks != null)
            {
                ks[artFull] = new List<string> { "F" };
                ks[codexFull] = new List<string> { "H" };
            }
            string art = GetArtKeyLabel();
            string codex = GetCodexKeyLabel();
            _kbCustomDisplayOk = art == "F" && codex == "H";
            Guard.RecordCheck("keybind_custom_display_zh", _kbCustomDisplayOk,
                $"art='{art}' (exp 'F'), codex='{codex}' (exp 'H')");
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 14)
        {
            // Press OLD default G -> must NOT cast
            LegionDebugApi.ResetCooldown(Pilot);
            FeedKeyboardKey(Keys.G);
        }
        else if (_phaseTick == 16)
        {
            bool oldArtIgnored = Dp.CooldownTicks == 0;
            FeedKeyboardKey(Keys.None);
            _kbCustomOldBlockedOk = oldArtIgnored;
        }
        else if (_phaseTick == 18)
        {
            // Press OLD default K -> must NOT open Codex
            FeedKeyboardKey(Keys.K);
        }
        else if (_phaseTick == 20)
        {
            bool oldCodexIgnored = !LegionDebugApi.IsUiOpen;
            _kbCustomOldBlockedOk = _kbCustomOldBlockedOk && oldCodexIgnored;
            Guard.RecordCheck("keybind_custom_old_defaults_ignored", _kbCustomOldBlockedOk,
                $"oldG_cd={Dp.CooldownTicks}, oldK_uiOpen={LegionDebugApi.IsUiOpen}");
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 22)
        {
            // Press NEW custom F -> MUST cast art!
            LegionDebugApi.ResetCooldown(Pilot);
            FeedKeyboardKey(Keys.F);
        }
        else if (_phaseTick == 24)
        {
            bool customArtFired = Dp.CooldownTicks > 0;
            _kbCustomNewWorksOk = customArtFired;
            Guard.Log("keybind_custom_F", new { cd = Dp.CooldownTicks });
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 26)
        {
            // Press NEW custom H -> MUST open Codex!
            FeedKeyboardKey(Keys.H);
        }
        else if (_phaseTick == 28)
        {
            bool customCodexOpened = LegionDebugApi.IsUiOpen;
            _kbCustomNewWorksOk = _kbCustomNewWorksOk && customCodexOpened;
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 32)
        {
            Guard.RequestStill("06c_codex_custom_keys_zh");
        }
        else if (_phaseTick == 36)
        {
            // Press NEW custom H again -> MUST close Codex!
            FeedKeyboardKey(Keys.H);
        }
        else if (_phaseTick == 38)
        {
            bool customCodexClosed = !LegionDebugApi.IsUiOpen;
            _kbCustomNewWorksOk = _kbCustomNewWorksOk && customCodexClosed;
            Guard.RecordCheck("keybind_custom_response_F_H", _kbCustomNewWorksOk,
                $"customF_cast & customH_toggle={_kbCustomNewWorksOk}, uiOpenAfterToggle={LegionDebugApi.IsUiOpen}");
            FeedKeyboardKey(Keys.None);
        }
        // --- Step C: Explicitly clear bindings [] ---
        else if (_phaseTick == 42)
        {
            ResetPlayer();
            LegionDebugApi.CloseUi();
            if (ks != null)
            {
                ks[artFull] = new List<string>();
                ks[codexFull] = new List<string>();
            }
            string art = GetArtKeyLabel();
            string codex = GetCodexKeyLabel();
            _kbClearedDisplayOk = art == "未绑定" && codex == "未绑定";
            Guard.RecordCheck("keybind_cleared_display_zh", _kbClearedDisplayOk,
                $"art='{art}' (exp '未绑定'), codex='{codex}' (exp '未绑定')");
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 46)
        {
            Guard.RequestStill("06d_hud_unbound_zh");
        }
        else if (_phaseTick == 50)
        {
            // Press G while cleared -> must NOT fire!
            FeedKeyboardKey(Keys.G);
        }
        else if (_phaseTick == 52)
        {
            bool clearedArtIgnored = Dp.CooldownTicks == 0;
            _kbClearedBlockedOk = clearedArtIgnored;
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 54)
        {
            // Press K while cleared -> must NOT open Codex!
            FeedKeyboardKey(Keys.K);
        }
        else if (_phaseTick == 56)
        {
            bool clearedCodexIgnored = !LegionDebugApi.IsUiOpen;
            _kbClearedBlockedOk = _kbClearedBlockedOk && clearedCodexIgnored;
            Guard.RecordCheck("keybind_cleared_blocks_defaults", _kbClearedBlockedOk,
                $"clearedG_cd={Dp.CooldownTicks}, clearedK_uiOpen={LegionDebugApi.IsUiOpen}");
            FeedKeyboardKey(Keys.None);
        }
        // --- Step D: Uninitialized dictionary entry (removed from KeyStatus) ---
        else if (_phaseTick == 60)
        {
            LegionDebugApi.ResetCooldown(Pilot);
            if (ks != null)
            {
                ks.Remove(artFull);
                ks.Remove(codexFull);
            }
            string art = GetArtKeyLabel();
            string codex = GetCodexKeyLabel();
            _kbUninitDisplayOk = art == "G" && codex == "K";
            Guard.RecordCheck("keybind_uninitialized_safe_display", _kbUninitDisplayOk,
                $"art='{art}' (exp 'G'), codex='{codex}' (exp 'K')");
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 62)
        {
            // Press G while uninitialized -> should safely fall back to G
            FeedKeyboardKey(Keys.G);
        }
        else if (_phaseTick == 64)
        {
            _kbUninitFallbackOk = Dp.CooldownTicks > 0;
            FeedKeyboardKey(Keys.None);
        }
        else if (_phaseTick == 66)
        {
            // Press K while uninitialized -> should safely fall back to K
            FeedKeyboardKey(Keys.K);
        }
        else if (_phaseTick == 68)
        {
            _kbUninitFallbackOk = _kbUninitFallbackOk && LegionDebugApi.IsUiOpen;
            Guard.RecordCheck("keybind_uninitialized_safe_fallback", _kbUninitFallbackOk,
                $"uninitFallback={_kbUninitFallbackOk}, cd={Dp.CooldownTicks}, uiOpen={LegionDebugApi.IsUiOpen}");
            FeedKeyboardKey(Keys.None);

            // Restore original bindings cleanly
            LegionDebugApi.CloseUi();
            if (ks != null)
            {
                if (_hadOrigArtKeys) ks[artFull] = _origArtKeys ?? new List<string> { "G" };
                else ks[artFull] = new List<string> { "G" };
                if (_hadOrigCodexKeys) ks[codexFull] = _origCodexKeys ?? new List<string> { "K" };
                else ks[codexFull] = new List<string> { "K" };
            }
            ResetPlayer();
            SetPhase("trial_pollution");
        }
    }

    private void TickTrialPollution()
    {
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            ResetTelemetry();
            EquipArmor("Astartes");
            ResetPlayer();

            _preTrialMask = Dp.UnlockedMask;
            _preTrialXp = SnapshotXp(Dp);

            // Sub-test 1: Trial mode ON -> locked BlackLegion + trial Rank 3 + real kill & hits
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(LegionId.BlackLegion);
            LegionDebugApi.SetRank(Pilot, LegionId.BlackLegion, 3);

            SpawnEnemy(140f, 0f, 90);
            SpawnEnemy(170f, 0f, 4000);
        }
        else if (_phaseTick == 8)
        {
            bool selectedOk = Dp.SelectedLegion == LegionId.BlackLegion;
            bool trialRank3 = Dp.GetRank(LegionId.BlackLegion) == 3 && Dp.GetXp(LegionId.BlackLegion) == 0;
            bool cast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(150f, -16f));
            Guard.RecordCheck("trial_locked_legion_rank3_no_xp_write",
                selectedOk && trialRank3 && cast,
                $"selected={Dp.SelectedLegion}, rank={Dp.GetRank(LegionId.BlackLegion)}, xp={Dp.GetXp(LegionId.BlackLegion)}, cast={cast}");
        }
        else if (_phaseTick == 64)
        {
            // Exit trial mode
            LegionDebugApi.UnlockAll(Pilot, false);
            uint postMask = Dp.UnlockedMask;
            int[] postXp = SnapshotXp(Dp);
            bool allXpUnchanged = Enumerable.Range(0, LegionCatalog.Count).All(i => postXp[i] == _preTrialXp[i]);
            bool rankCleared = Dp.GetRank(LegionId.BlackLegion) == 1;
            LegionId selAfter = Dp.SelectedLegion;
            bool selRestored = selAfter == LegionId.Ultramarines && Dp.IsPermanentlyUnlocked(selAfter);

            LegionDebugApi.ResetCooldown(Pilot);
            bool castAfterOff = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(150f, -16f));

            Guard.RecordCheck("trial_exit_mask_and_xp_clean",
                postMask == _preTrialMask && allXpUnchanged && _projHits > 0 && _npcKills >= 1 && rankCleared,
                $"mask=0x{postMask:X6} (exp 0x{_preTrialMask:X6}), allXpUnchanged={allXpUnchanged}, blXp={postXp[(int)LegionId.BlackLegion]}, blRank={Dp.GetRank(LegionId.BlackLegion)}, hits={_projHits}, kills={_npcKills}");

            Guard.RecordCheck("trial_exit_selection_restored_and_castable",
                selRestored && castAfterOff,
                $"selectedAfterOff={selAfter}, permUnlocked={Dp.IsPermanentlyUnlocked(selAfter)}, castAfterOff={castAfterOff}");

            // Sub-test 2: Delayed trial residue on permanently unlocked Salamanders
            ClearArenaEntities();
            ResetTelemetry();
            ResetPlayer();
            _salXpBeforeDelayed = Dp.GetXp(LegionId.Salamanders);
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(LegionId.Salamanders);
            LegionDebugApi.SetRank(Pilot, LegionId.Salamanders, 3);
            SpawnEnemy(95f, 0f, 80);
            SpawnEnemy(140f, 0f, 4000);
        }
        else if (_phaseTick == 70)
        {
            LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(110f, -16f));
        }
        else if (_phaseTick == 74)
        {
            // Immediately end trial while Salamanders fire zones are active on the ground
            LegionDebugApi.UnlockAll(Pilot, false);
            _delayedProjAfterOff = 0;
            foreach (var p in Main.ActiveProjectiles)
            {
                if (p.owner == Pilot.whoAmI && p.ModProjectile?.Mod.Name == "Warhammer40kMod"
                    && p.ModProjectile.Name.StartsWith("Doctrine", StringComparison.Ordinal))
                    _delayedProjAfterOff++;
            }
        }
        else if (_phaseTick == 104)
        {
            int salXpAfter = Dp.GetXp(LegionId.Salamanders);
            int salRankAfter = Dp.GetRank(LegionId.Salamanders);
            int expectedSalRank = LegionCatalog.RankForXp(_salXpBeforeDelayed);
            Guard.RecordCheck("trial_exit_clears_delayed_residue",
                _delayedProjAfterOff == 0 && salXpAfter == _salXpBeforeDelayed && salRankAfter == expectedSalRank,
                $"residualProjsAfterOff={_delayedProjAfterOff}, salXp={_salXpBeforeDelayed}->{salXpAfter}, salRank={salRankAfter} (exp {expectedSalRank})");

            // Sub-test 3: /legion set unauthorized switch to locked legion (both API forceUnlock:true/false and real LegionCommand)
            Dp.RequestSelectLegion(LegionId.Ultramarines);
            uint beforeSetMask = Dp.UnlockedMask;
            bool apiFalseRes = LegionDebugApi.SetLegion(Pilot, LegionId.DarkAngels, forceUnlock: false);
            bool apiTrueRes = LegionDebugApi.SetLegion(Pilot, LegionId.DarkAngels, forceUnlock: true);

            var caller = new ProbeCommandCaller(Pilot);
            var cmd = new LegionCommand();
            cmd.Action(caller, "/legion set DarkAngels", new[] { "set", "DarkAngels" });

            uint afterSetMask = Dp.UnlockedMask;
            bool darkAngelsStillLocked = !Dp.IsUnlocked(LegionId.DarkAngels);
            bool selectionUnchanged = Dp.SelectedLegion == LegionId.Ultramarines;
            bool maskUnchanged = afterSetMask == beforeSetMask;
            bool replied = caller.Replies.Count > 0;

            Guard.RecordCheck("legion_set_locked_rejected",
                !apiFalseRes && !apiTrueRes && darkAngelsStillLocked && selectionUnchanged && maskUnchanged && replied,
                $"apiFalse={apiFalseRes}, apiTrue={apiTrueRes}, stillLocked={darkAngelsStillLocked}, selected={Dp.SelectedLegion}, mask=0x{beforeSetMask:X6}->0x{afterSetMask:X6}, reply='{string.Join(" | ", caller.Replies)}'");

            // Prepare 24-legion sweep
            _xpBeforeSweep = SnapshotXp(Dp);
            _sweepIdx = 0;
            SetPhase("sweep_24");
        }
    }

    private void TickSweep24()
    {
        if (_sweepIdx >= LegionCatalog.Count)
        {
            int passedCount = _sweepRecords.Count(r => r.passed);
            Guard.RecordCheck("sweep_all_24_legions", passedCount == LegionCatalog.Count,
                $"passed={passedCount}/{LegionCatalog.Count}, failed=[{string.Join(",", _sweepRecords.Where(r => !r.passed).Select(r => r.key))}]");

            int[] xpAfterSweep = SnapshotXp(Dp);
            var changed = Enumerable.Range(0, LegionCatalog.Count)
                .Where(i => xpAfterSweep[i] != _xpBeforeSweep[i])
                .Select(i => $"{LegionCatalog.All[i].Key}:{_xpBeforeSweep[i]}->{xpAfterSweep[i]}").ToArray();
            Guard.RecordCheck("sweep24_trial_zero_xp_pollution", changed.Length == 0,
                $"mutatedLegions={changed.Length}, sample=[{string.Join(", ", changed.Take(6))}]");

            File.WriteAllText(
                Path.Combine(Guard.RunDir, "sweep24.json"),
                JsonSerializer.Serialize(_sweepRecords, new JsonSerializerOptions { WriteIndented = true }) + "\n"
            );
            SetPhase("black_templars_weapons");
            return;
        }

        LegionId id = (LegionId)_sweepIdx;
        LegionProfile prof = LegionCatalog.Get(id);

        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            // Start each fixture with the same loadout and an empty field. Do this
            // before spawning targets, so the current encounter's hits stay visible.
            foreach (CombatText number in Main.combatText)
                if (number != null) number.active = false;
            foreach (PopupText line in Main.popupText)
                if (line != null) line.active = false;
            for (int i = 0; i < Main.maxItems; i++)
                if (Main.item[i]?.active == true) Main.item[i].TurnToAir();
            ResetTelemetry();
            EquipArmor("Astartes");
            ResetPlayer();
            Pilot.inventory[0] = new Item(Reflect.ItemType("Chainsword"));
            Pilot.selectedItem = 0;
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(id);
            LegionDebugApi.ResetCooldown(Pilot);

            _sweepExpectedCd = Dp.MaxCooldownForCurrent;
            _sweepActualCd = 0;
            _sweepCastOk = false;
            _sweepRecastBlocked = false;
            _sweepPreHeat = 0f;
            _sweepPreDebuffs = false;
            _sweepPreZeal = 0;
            _sweepPostZeal = 0;

            switch (id)
            {
                case LegionId.DarkAngels:
                {
                    var wp = Reflect.GetModPlayerByName(Pilot, "WarhammerPlayer");
                    Reflect.SetMember(wp, "PlasmaHeat", 60f);
                    _sweepPreHeat = Reflect.Get<float>(wp, "PlasmaHeat");
                    SpawnEnemy(140f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(140f, -16f);
                    break;
                }
                case LegionId.WhiteScars:
                    SpawnEnemy(110f, 0f, 8000);
                    SpawnEnemy(200f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(220f, -16f);
                    break;

                // Leave room to observe the volley converging, the vault and the
                // decoys' first ranged shot before the projectiles reach the target.
                case LegionId.Ultramarines:
                case LegionId.SonsOfHorus:
                case LegionId.AlphaLegion:
                    SpawnEnemy(288f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(288f, -24f);
                    break;

                case LegionId.ImperialFists:
                    SpawnEnemy(110f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(110f, -16f);
                    break;

                case LegionId.GreyKnights:
                    Pilot.AddBuff(BuffID.Poisoned, 300);
                    Pilot.AddBuff(BuffID.ShadowFlame, 300);
                    _sweepPreDebuffs = Pilot.HasBuff(BuffID.Poisoned) && Pilot.HasBuff(BuffID.ShadowFlame);
                    SpawnEnemy(120f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(120f, -24f);
                    break;

                case LegionId.IronHands:
                    SpawnEnemy(100f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(100f, -24f);
                    break;

                case LegionId.BlackTemplars:
                    SpawnEnemy(110f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(110f, -24f);
                    break;

                case LegionId.WordBearers:
                    SpawnEnemy(140f, 0f, 8000);
                    SpawnEnemy(165f, 0f, 55);
                    _aimWorld = _origin + new Vector2(145f, -24f);
                    break;

                case LegionId.Carcharodons:
                {
                    var t = SpawnEnemy(135f, 0f, 8000);
                    t.life = 3000;
                    _aimWorld = _origin + new Vector2(135f, -24f);
                    break;
                }
                default:
                    SpawnEnemy(135f, 0f, 8000);
                    _aimWorld = _origin + new Vector2(135f, -24f);
                    break;
            }
        }
        else if (_phaseTick == 6)
        {
            Guard.StartArtSample();
            _sweepCastOk = LegionDebugApi.TryCastActiveArt(Pilot, _aimWorld);
            _sweepActualCd = Dp.CooldownTicks;
            _sweepPreZeal = Reflect.Get<int>(Dp, "ZealCharges");

            if (id == LegionId.ImperialFists)
            {
                int pid = Projectile.NewProjectile(
                    new EntitySource_Misc("doctrinecheck_hostile"),
                    _origin + new Vector2(105f, -16f),
                    new Vector2(-4f, 0f),
                    ProjectileID.EyeLaser,
                    20,
                    0f,
                    Main.myPlayer);
                if (pid >= 0 && pid < Main.maxProjectiles)
                {
                    Main.projectile[pid].hostile = true;
                    Main.projectile[pid].friendly = false;
                    _hostileProjId = pid;
                }
            }
        }
        else if (_phaseTick == 8)
        {
            _sweepRecastBlocked = !LegionDebugApi.TryCastActiveArt(Pilot, _aimWorld);
            // Discard the harness's own repeated "unlock" and cooldown notices.
            // Real chat/HUD interactions are checked independently in the UI tests.
            Main.chatMonitor?.Clear();
        }
        else if (id == LegionId.BlackTemplars && _phaseTick >= 26 && _phaseTick <= 34)
        {
            _ctrlUse = true;
            Guard.Log("bt_swing_probe", new
            {
                phaseTick = _phaseTick,
                itemAnim = Pilot.itemAnimation,
                itemAnimMax = Pilot.itemAnimationMax,
                zeal = Reflect.Get<int>(Dp, "ZealCharges"),
                zealCd = Reflect.Get<int>(Dp, "_zealCooldown"),
                selected = Pilot.HeldItem?.Name
            });
        }
        else if (id == LegionId.BlackTemplars && _phaseTick == 35)
        {
            _ctrlUse = false;
        }

        // Single in-engine frame per Legion. Fast shots are sampled in flight,
        // delayed effects after their windup. No compositing or gameplay overrides.
        int stillTick = id switch
        {
            LegionId.DarkAngels => 12,
            LegionId.WhiteScars => 15,
            LegionId.SpaceWolves => 14,
            LegionId.ImperialFists => 18,
            LegionId.BloodAngels => 14,
            LegionId.IronHands => 13,
            LegionId.Ultramarines => 12,
            LegionId.Salamanders => 30,
            LegionId.RavenGuard => 10,
            LegionId.EmperorsChildren => 18,
            LegionId.IronWarriors => 30,
            LegionId.NightLords => 13,
            LegionId.WorldEaters => 19,
            LegionId.DeathGuard => 24,
            LegionId.ThousandSons => 24,
            LegionId.SonsOfHorus => 14,
            LegionId.WordBearers => 19,
            LegionId.AlphaLegion => 60,
            LegionId.BlackTemplars => 31,
            LegionId.GreyKnights => 14,
            LegionId.Deathwatch => 15,
            LegionId.BlackLegion => 22,
            LegionId.BloodRavens => 16,
            LegionId.Carcharodons => 11,
            _ => 14
        };
        if (_phaseTick == stillTick)
            Guard.RequestStill($"art_{_sweepIdx:00}_{prof.Key}");
        if (id == LegionId.BlackLegion && _phaseTick == 49)
            Guard.RequestStill("art_BlackLegion_collapse");
        if (id == LegionId.BloodAngels && _phaseTick == 36)
            Guard.RequestStill("art_BloodAngels_impact");

        if (id == LegionId.ImperialFists && _hostileProjId >= 0 && _phaseTick > 8)
        {
            if (!Main.projectile[_hostileProjId].active)
                _hostileIntercepted = true;
            if (_ifZoneProjId >= 0 && Main.projectile[_ifZoneProjId].active)
            {
                int authCount = Reflect.Get<int>(Main.projectile[_ifZoneProjId].ModProjectile, "InterceptCount");
                _ifInterceptCount = Math.Max(_ifInterceptCount, authCount);
            }
        }

        int waitTicks = id switch
        {
            LegionId.AlphaLegion => 78,
            LegionId.ThousandSons => 74,
            LegionId.IronWarriors => 72,
            LegionId.BloodAngels => 68,
            LegionId.BlackLegion => 66,
            LegionId.DarkAngels => 60,
            LegionId.IronHands => 58,
            LegionId.BlackTemplars => 54,
            _ => 50
        };

        if (_phaseTick >= waitTicks)
        {
            Guard.EndArtSample(prof.Key);
            int cdAfter = Dp.CooldownTicks;
            bool cdTicked = _sweepActualCd > 0 && cdAfter < _sweepActualCd && (_sweepActualCd - cdAfter) >= (waitTicks - 12);

            var debuffs = new List<string>();
            string mechNote = "";
            if (_targets.Count > 0)
            {
                var primary = _targets[0];
                var combat = primary.GetGlobalNPC<DoctrineCombatNpc>();
                int prescience = Reflect.Get<int>(combat, "PrescienceTicks");
                int terror = Reflect.Get<int>(combat, "TerrorTicks");
                int litany = Reflect.Get<int>(combat, "LitanyTicks");
                if (prescience > 0) debuffs.Add($"Prescience({prescience})");
                if (terror > 0) debuffs.Add($"Terror({terror})");
                if (litany > 0) debuffs.Add($"Litany({litany})");
                if (primary.active)
                {
                    for (int b = 0; b < primary.buffType.Length; b++)
                    {
                        if (primary.buffTime[b] > 0 && primary.buffType[b] > 0)
                            debuffs.Add(Lang.GetBuffName(primary.buffType[b]));
                    }
                }
            }

            bool extraMechOk = true;
            switch (id)
            {
                case LegionId.DarkAngels:
                {
                    var wp = Reflect.GetModPlayerByName(Pilot, "WarhammerPlayer");
                    float postHeat = Reflect.Get<float>(wp, "PlasmaHeat");
                    extraMechOk = postHeat <= _sweepPreHeat - 34f;
                    mechNote = $"plasmaHeat {_sweepPreHeat:0.0}->{postHeat:0.0}";
                    break;
                }
                case LegionId.ImperialFists:
                    extraMechOk = _hostileIntercepted && _ifInterceptCount >= 1f;
                    mechNote = $"intercepted={_hostileIntercepted}, shieldCounter={_ifInterceptCount}";
                    break;

                case LegionId.GreyKnights:
                {
                    bool cleansed = _sweepPreDebuffs && !Pilot.HasBuff(BuffID.Poisoned) && !Pilot.HasBuff(BuffID.ShadowFlame);
                    extraMechOk = cleansed;
                    mechNote = $"debuffCleanse={cleansed}";
                    break;
                }
                case LegionId.BlackTemplars:
                    _sweepPostZeal = Reflect.Get<int>(Dp, "ZealCharges");
                    extraMechOk = _sweepPreZeal >= 3 && _sweepPostZeal < _sweepPreZeal && _projSpawned.Count >= 2;
                    mechNote = $"zealCharges {_sweepPreZeal}->{_sweepPostZeal}, projs={_projSpawned.Count}";
                    break;

                case LegionId.NightLords:
                    extraMechOk = debuffs.Any(d => d.StartsWith("Terror("));
                    mechNote = string.Join(",", debuffs);
                    break;

                case LegionId.BloodRavens:
                    extraMechOk = debuffs.Any(d => d.StartsWith("Prescience("));
                    mechNote = string.Join(",", debuffs);
                    break;

                case LegionId.WordBearers:
                    extraMechOk = debuffs.Any(d => d.StartsWith("Litany("));
                    mechNote = $"kills={_npcKills}, marks={string.Join(",", debuffs)}";
                    break;

                case LegionId.Carcharodons:
                    extraMechOk = _critSeen;
                    mechNote = $"executeCrit={_critSeen}";
                    break;
            }

            bool passed = _sweepCastOk
                && _sweepActualCd == _sweepExpectedCd
                && cdTicked
                && _sweepRecastBlocked
                && _projSpawned.Count > 0
                && _projHits > 0
                && _projDamage > 0
                && extraMechOk;

            var rec = new LegionSweepRecord
            {
                id = (int)id,
                key = prof.Key,
                name = Language.GetTextValue($"Mods.Warhammer40kMod.Doctrines.Legions.{prof.Key}.Name"),
                art = Language.GetTextValue($"Mods.Warhammer40kMod.Doctrines.Legions.{prof.Key}.Art"),
                castOk = _sweepCastOk,
                expectedCooldown = _sweepExpectedCd,
                actualCooldownOnCast = _sweepActualCd,
                cooldownAfterWait = cdAfter,
                cooldownTickedDown = cdTicked,
                recastBlocked = _sweepRecastBlocked,
                projectilesSpawned = _projSpawned.Count,
                projectileTypes = _projSpawned.Distinct().ToArray(),
                enemyHits = _projHits,
                totalDamage = _projDamage,
                critSeen = _critSeen,
                debuffsOnTarget = debuffs.Distinct().ToArray(),
                mechanicNote = mechNote,
                passed = passed
            };
            _sweepRecords.Add(rec);
            Guard.Log("legion_sweep", rec);

            _sweepIdx++;
            _phaseTick = 0;
        }
    }

    private void TickBlackTemplarsWeapons()
    {
        // Dedicated test for P1-3: Black Templars Crusader's Vow bonus holy wave with
        // real mod held-projectile weapons: Chainsword (LMB + RMB) and ThunderHammer (charge + release).
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            ResetTelemetry();
            EquipArmor("Astartes");
            ResetPlayer();
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(LegionId.BlackTemplars);
            LegionDebugApi.ResetCooldown(Pilot);
            Pilot.inventory[0] = new Item(Reflect.ItemType("Chainsword"));
            Pilot.selectedItem = 0;
            SpawnEnemy(145f, 0f, 12000);
            _aimWorld = _origin + new Vector2(145f, -24f);
        }
        else if (_phaseTick == 6)
        {
            LegionDebugApi.TryCastActiveArt(Pilot, _aimWorld);
        }
        else if (_phaseTick == 28)
        {
            // Reset telemetry after initial cast sweep; zeal cooldown (16 ticks) is now 0
            ResetTelemetry();
            _ctrlUse = true; // Chainsword LMB
        }
        else if (_phaseTick == 36)
        {
            _ctrlUse = false;
        }
        else if (_phaseTick == 48)
        {
            int zealNow = Reflect.Get<int>(Dp, "ZealCharges");
            bool slashSpawned = _weaponProjSpawned.Contains("ChainswordSlash");
            bool waveSpawned = _projSpawned.Contains("DoctrineShockwaveProj");
            _btChainLeftOk = slashSpawned && waveSpawned && zealNow == 2 && _projHits > 0 && _projDamage > 0;
            Guard.RecordCheck("bt_chainsword_lmb_zeal_slash", _btChainLeftOk,
                $"slash={slashSpawned}, bonusWave={waveSpawned}, zeal=3->{zealNow}, bonusHits={_projHits}, bonusDmg={_projDamage}");
        }
        else if (_phaseTick == 62)
        {
            // Wait >24 ticks from LMB trigger so _zealCooldown == 0, then hold RMB for Chainsword saw
            ResetTelemetry();
            _ctrlRightUse = true;
        }
        else if (_phaseTick == 74)
        {
            _ctrlRightUse = false;
        }
        else if (_phaseTick == 88)
        {
            int zealNow = Reflect.Get<int>(Dp, "ZealCharges");
            bool sawSpawned = _weaponProjSpawned.Contains("ChainswordSawProjectile");
            bool waveSpawned = _projSpawned.Contains("DoctrineShockwaveProj");
            _btChainRightOk = sawSpawned && waveSpawned && zealNow == 1 && _projHits > 0 && _projDamage > 0;
            Guard.RecordCheck("bt_chainsword_rmb_zeal_slash", _btChainRightOk,
                $"saw={sawSpawned}, bonusWave={waveSpawned}, zeal=2->{zealNow}, bonusHits={_projHits}, bonusDmg={_projDamage}");

            // Now set up ThunderHammer test
            ClearArenaEntities();
            ResetTelemetry();
            ResetPlayer();
            LegionDebugApi.ResetCooldown(Pilot);
            Pilot.inventory[0] = new Item(Reflect.ItemType("ThunderHammer"));
            Pilot.selectedItem = 0;
            SpawnEnemy(145f, 0f, 12000);
            _aimWorld = _origin + new Vector2(145f, -24f);
        }
        else if (_phaseTick == 94)
        {
            LegionDebugApi.TryCastActiveArt(Pilot, _aimWorld);
        }
        else if (_phaseTick == 118)
        {
            // Initial zeal cooldown expired; begin holding LMB to charge ThunderHammer
            ResetTelemetry();
            _ctrlUse = true;
        }
        else if (_phaseTick == 132)
        {
            // Still charging (14 ticks into charge, MaxCharge=48, ai[2]==0 -> CanDamage()==false)
            int zealDuringCharge = Reflect.Get<int>(Dp, "ZealCharges");
            bool hammerActive = _btHammerProjId >= 0 && Main.projectile[_btHammerProjId].active
                && Main.projectile[_btHammerProjId].ai[2] == 0f;
            _btHammerChargeNoLeakOk = hammerActive && zealDuringCharge == 3 && _projSpawned.Count == 0;
            Guard.RecordCheck("bt_thunderhammer_charge_no_early_zeal", _btHammerChargeNoLeakOk,
                $"hammerCharging={hammerActive}, zealDuringCharge={zealDuringCharge} (exp 3), bonusWaves={_projSpawned.Count}");
            // Release LMB to trigger overhead smash (ai[2] enters 2..13 -> CanDamage()!=false)
            _ctrlUse = false;
        }
        else if (_phaseTick == 162)
        {
            int zealAfterSmash = Reflect.Get<int>(Dp, "ZealCharges");
            bool hammerSpawned = _weaponProjSpawned.Contains("ThunderHammerSwing");
            bool waveSpawned = _projSpawned.Contains("DoctrineShockwaveProj");
            _btHammerReleaseOk = hammerSpawned && waveSpawned && zealAfterSmash == 2 && _projHits > 0 && _projDamage > 0;
            Guard.RecordCheck("bt_thunderhammer_release_zeal_slash", _btHammerReleaseOk,
                $"hammer={hammerSpawned}, bonusWave={waveSpawned}, zeal=3->{zealAfterSmash}, bonusHits={_projHits}, bonusDmg={_projDamage}");

            // Start 3-legion blink probe
            _blinkLegionIdx = 0;
            _blinkCaseIdx = 0;
            SetPhase("blink_ground_aim_probe");
        }
    }

    private void TickBlinkGroundAimProbe()
    {
        if (_blinkLegionIdx >= BlinkLegions.Length)
        {
            BuildFlatArenaFloor();
            Guard.RecordCheck("blink_flat_y5_all3", _blinkY5AllOk, string.Join(" | ", _blinkY5Details));
            Guard.RecordCheck("blink_flat_y18_all3", _blinkY18AllOk, string.Join(" | ", _blinkY18Details));
            Guard.RecordCheck("blink_no_wall_clip_all3", _blinkWallAllOk, string.Join(" | ", _blinkWallDetails));
            Guard.RecordCheck("blink_no_lava_entry_all3", _blinkLavaAllOk, string.Join(" | ", _blinkLavaDetails));
            SetPhase("target_filter_safety");
            return;
        }

        LegionId id = BlinkLegions[_blinkLegionIdx];
        string key = LegionCatalog.Get(id).Key;

        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            ResetTelemetry();
            BuildFlatArenaFloor();
            EquipArmor("Astartes");
            ResetPlayer();
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(id);
            LegionDebugApi.ResetCooldown(Pilot);

            if (_blinkCaseIdx == 0)
            {
                // Flat ground Y+5 below Player.Center.Y
                SpawnEnemy(135f, 0f, 8000);
                _aimWorld = new Vector2(Pilot.Center.X + 135f, Pilot.Center.Y + 5f);
            }
            else if (_blinkCaseIdx == 1)
            {
                // Flat ground Y+18 below Player.Center.Y (near feet)
                SpawnEnemy(135f, 0f, 8000);
                _aimWorld = new Vector2(Pilot.Center.X + 135f, Pilot.Center.Y + 18f);
            }
            else if (_blinkCaseIdx == 2)
            {
                // Solid 2-tile-thick, 7-tile-tall wall at _arenaTileX + 5..6
                int wx = _arenaTileX + 5;
                for (int ix = wx; ix <= wx + 1; ix++)
                {
                    for (int iy = _arenaTileY - 7; iy <= _arenaTileY - 1; iy++)
                    {
                        Tile t = Main.tile[ix, iy];
                        t.ClearEverything();
                        t.HasTile = true;
                        t.TileType = TileID.Stone;
                        WorldGen.SquareTileFrame(ix, iy);
                    }
                }
                _blinkObstacleEdgeX = wx * 16f;
                _aimWorld = new Vector2(Pilot.Center.X + 220f, Pilot.Center.Y + 5f);
            }
            else if (_blinkCaseIdx >= 3)
            {
                // Mirror the same 9 x 4 pit on both sides of the tile-centred player.
                int dir = _blinkCaseIdx == 3 ? 1 : -1;
                int lx0 = _arenaTileX + (dir > 0 ? 4 : -12);
                int lx1 = lx0 + 8;
                for (int ix = lx0; ix <= lx1; ix++)
                {
                    for (int iy = _arenaTileY; iy <= _arenaTileY + 3; iy++)
                    {
                        Tile t = Main.tile[ix, iy];
                        t.ClearEverything();
                        t.LiquidType = LiquidID.Lava;
                        t.LiquidAmount = 255;
                    }
                    // Ensure solid basin floor below lava
                    Tile bottom = Main.tile[ix, _arenaTileY + 4];
                    bottom.HasTile = true;
                    bottom.TileType = TileID.Stone;
                }
                _blinkObstacleEdgeX = (dir > 0 ? lx0 : lx1 + 1) * 16f;
                Pilot.lavaImmune = false;
                _aimWorld = new Vector2(Pilot.Center.X + dir * 140f, Pilot.Center.Y + 5f);
            }
        }
        else if (_phaseTick == 6)
        {
            _blinkBeforePos = Pilot.Center;
            _blinkAnyLavaTick = false;
            LegionDebugApi.TryCastActiveArt(Pilot, _aimWorld);
            _blinkDist = Vector2.Distance(_blinkBeforePos, Pilot.Center);
            _blinkImmCenterX = Pilot.Center.X;
            _blinkImmVel = Pilot.velocity;
            _blinkImmLava = Collision.LavaCollision(Pilot.position, Pilot.width, Pilot.height);
            if (_blinkImmLava) _blinkAnyLavaTick = true;
        }
        else if (_phaseTick > 6 && _phaseTick < 42)
        {
            if (_blinkCaseIdx >= 3 && Collision.LavaCollision(Pilot.position, Pilot.width, Pilot.height))
                _blinkAnyLavaTick = true;
        }
        else if (_phaseTick == 42)
        {
            bool solidOverlap = Collision.SolidCollision(Pilot.position, Pilot.width, Pilot.height);
            bool lavaOverlap = Collision.LavaCollision(Pilot.position, Pilot.width, Pilot.height);
            if (lavaOverlap) _blinkAnyLavaTick = true;

            if (_blinkCaseIdx == 0)
            {
                bool ok = _blinkDist >= 80f && _projHits > 0 && _projDamage > 0 && !solidOverlap;
                if (!ok) _blinkY5AllOk = false;
                _blinkY5Details.Add($"{key}:dist={_blinkDist:0.0}px,hits={_projHits},dmg={_projDamage},solid={solidOverlap}");
                Guard.Log("blink_probe", new { legion = key, scenario = "flat_y5", dist = _blinkDist, hits = _projHits, dmg = _projDamage, solidOverlap, ok });
            }
            else if (_blinkCaseIdx == 1)
            {
                bool ok = _blinkDist >= 80f && _projHits > 0 && _projDamage > 0 && !solidOverlap;
                if (!ok) _blinkY18AllOk = false;
                _blinkY18Details.Add($"{key}:dist={_blinkDist:0.0}px,hits={_projHits},dmg={_projDamage},solid={solidOverlap}");
                Guard.Log("blink_probe", new { legion = key, scenario = "flat_y18", dist = _blinkDist, hits = _projHits, dmg = _projDamage, solidOverlap, ok });
            }
            else if (_blinkCaseIdx == 2)
            {
                float rightEdge = Pilot.position.X + Pilot.width;
                bool stayedBeforeWall = rightEdge <= _blinkObstacleEdgeX + 2f && !solidOverlap;
                if (!stayedBeforeWall) _blinkWallAllOk = false;
                _blinkWallDetails.Add($"{key}:rightX={rightEdge:0.0}<=wallX={_blinkObstacleEdgeX:0.0},dist={_blinkDist:0.0},solid={solidOverlap}");
                Guard.Log("blink_probe", new { legion = key, scenario = "wall", rightEdge, wallX = _blinkObstacleEdgeX, dist = _blinkDist, solidOverlap, ok = stayedBeforeWall });
            }
            else if (_blinkCaseIdx >= 3)
            {
                int dir = _blinkCaseIdx == 3 ? 1 : -1;
                bool safeFromLava = !_blinkAnyLavaTick && !lavaOverlap && !solidOverlap
                    && (_blinkImmCenterX - _blinkBeforePos.X) * dir > 12f
                    && (Pilot.Center.X - _blinkObstacleEdgeX) * dir < 8f;
                if (!safeFromLava) _blinkLavaAllOk = false;
                _blinkLavaDetails.Add($"{key}:immX={_blinkImmCenterX:0.0},immVel=({_blinkImmVel.X:0.0},{_blinkImmVel.Y:0.0}),settledX={Pilot.Center.X:0.0},lavaX={_blinkObstacleEdgeX:0.0},immLava={_blinkImmLava},anyLava={_blinkAnyLavaTick}");
                Guard.Log("blink_probe", new { legion = key, scenario = dir > 0 ? "lava" : "lava_left", immCenterX = _blinkImmCenterX, immVelX = _blinkImmVel.X, immVelY = _blinkImmVel.Y, immLava = _blinkImmLava, settledCenterX = Pilot.Center.X, lavaX = _blinkObstacleEdgeX, dist = _blinkDist, lavaOverlap, anyLava = _blinkAnyLavaTick, ok = safeFromLava });
            }

            _blinkCaseIdx++;
            if (_blinkCaseIdx >= 5)
            {
                _blinkCaseIdx = 0;
                _blinkLegionIdx++;
            }
            _phaseTick = 0;
        }
    }

    private void TickTargetFilterSafety()
    {
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            ResetTelemetry();
            EquipArmor("Astartes");
            ResetPlayer();
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(LegionId.GreyKnights);
            LegionDebugApi.ResetCooldown(Pilot);

            SpawnProtectedNpc(NPCID.Guide, 70f);
            SpawnProtectedNpc(NPCID.Bunny, 110f);
            SpawnEnemy(130f, 0f, 8000);
        }
        else if (_phaseTick == 6)
        {
            LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(130f, -16f));
        }
        else if (_phaseTick == 36)
        {
            bool guideIntact = _protectedNpcs.Count >= 2
                && _protectedNpcs[0].active && _protectedNpcs[0].life == _protectedNpcs[0].lifeMax
                && _protectedNpcs[1].active && _protectedNpcs[1].life == _protectedNpcs[1].lifeMax;
            Guard.RecordCheck("target_filter_town_and_critter_safe",
                _projHits > 0 && _protectedHits == 0 && guideIntact,
                $"enemyHits={_projHits}, protectedHits={_protectedHits}, protectedIntact={guideIntact}");

            var pg = Reflect.GetModSystemByName("ProvingGround");
            var range = Reflect.GetStaticMember(pg?.GetType(), "Range");
            int origTrial = Reflect.Get<int>(range, "Trial");
            bool pgBlocked = false;
            if (range != null)
            {
                LegionDebugApi.ResetCooldown(Pilot);
                Reflect.SetMember(range, "Trial", 1);
                pgBlocked = !LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(130f, -16f));
                Reflect.SetMember(range, "Trial", origTrial);
            }
            Guard.RecordCheck("proving_ground_blocks_cast", pgBlocked, $"blockedDuringTrial={pgBlocked}");
            SetPhase("armor_removal");
        }
    }

    private void TickArmorRemoval()
    {
        // Sub-test 1: Iron Hands mid-combat unequip immediately cancels stance, defense/endurance buffs & turrets, keeps CD
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            ResetTelemetry();
            EquipArmor("Astartes");
            ResetPlayer();
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(LegionId.IronHands);
            LegionDebugApi.ResetCooldown(Pilot);
            SpawnEnemy(160f, 0f, 8000);
        }
        else if (_phaseTick == 8)
        {
            bool cast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(160f, -16f));
            Guard.Log("armor_removal_cast", new { legion = "IronHands", cast, active = Reflect.Get<int>(Dp, "ActiveTicks"), cd = Dp.CooldownTicks });
        }
        else if (_phaseTick == 12)
        {
            _unequipCdBefore = Dp.CooldownTicks;
            EquipArmor(null);
            _projSpawned.Clear();
        }
        else if (_phaseTick == 14)
        {
            // Immediate check (2 ticks after unequip)
            _unequipActiveImmediate = Reflect.Get<int>(Dp, "ActiveTicks");
            _unequipDefImmediate = Pilot.statDefense;
        }
        else if (_phaseTick == 34)
        {
            Guard.RequestStill("11_unarmored_active_hud");
        }
        else if (_phaseTick == 44)
        {
            int activeLater = Reflect.Get<int>(Dp, "ActiveTicks");
            int defLater = Pilot.statDefense;
            int projsAfter = _projSpawned.Count;
            int cdLater = Dp.CooldownTicks;
            bool cdPreserved = cdLater > 600 && cdLater <= _unequipCdBefore && cdLater >= _unequipCdBefore - 40;

            bool hasArmor = Dp.HasPowerArmor;
            LegionDebugApi.ResetCooldown(Pilot);
            bool recastBlocked = !LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(160f, -16f));
            Reflect.SetMember(Dp, "CooldownTicks", cdLater);

            Guard.RecordCheck("armor_removal_blocks_new_cast", !hasArmor && recastBlocked,
                $"hasArmor={hasArmor}, recastBlocked={recastBlocked}");

            Guard.RecordCheck("armor_removal_ironhands_immediate_cancel",
                _unequipActiveImmediate == 0 && activeLater == 0 && _unequipDefImmediate == 0 && defLater == 0 && projsAfter == 0 && cdPreserved,
                $"activeImm={_unequipActiveImmediate}, activeLater={activeLater}, defImm={_unequipDefImmediate}, defLater={defLater}, turretShotsAfter={projsAfter}, cd={_unequipCdBefore}->{cdLater}");

            // Sub-test 2: Imperial Fists shield wall immediately despawns silently on unequip, keeps CD
            ClearArenaEntities();
            ResetTelemetry();
            EquipArmor("Astartes");
            ResetPlayer();
            Dp.RequestSelectLegion(LegionId.ImperialFists);
            LegionDebugApi.ResetCooldown(Pilot);
            SpawnEnemy(110f, 0f, 8000);
        }
        else if (_phaseTick == 50)
        {
            LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(110f, -16f));
        }
        else if (_phaseTick == 56)
        {
            bool shieldActiveBefore = _ifZoneProjId >= 0 && Main.projectile[_ifZoneProjId].active;
            _unequipIfCdBefore = Dp.CooldownTicks;
            Guard.Log("armor_removal_if_before", new { shieldActiveBefore, cd = _unequipIfCdBefore, active = Reflect.Get<int>(Dp, "ActiveTicks") });
            _projHits = 0;
            _projDamage = 0;
            EquipArmor(null);
        }
        else if (_phaseTick == 62)
        {
            bool shieldGone = _ifZoneProjId < 0 || !Main.projectile[_ifZoneProjId].active;
            int activeNow = Reflect.Get<int>(Dp, "ActiveTicks");
            int defNow = Pilot.statDefense;
            int cdNow = Dp.CooldownTicks;
            bool cdPreserved = cdNow > 650 && cdNow <= _unequipIfCdBefore;
            bool noFreeBlast = _projHits == 0 && _projDamage == 0;
            Guard.RecordCheck("armor_removal_imperialfists_shield_cancel",
                shieldGone && activeNow == 0 && defNow == 0 && cdPreserved && noFreeBlast,
                $"shieldGone={shieldGone}, active={activeNow}, def={defNow}, cd={_unequipIfCdBefore}->{cdNow}, hitsAfter={_projHits}");

            SetPhase("save_and_exit");
        }
    }

    private void TickSaveAlphaAndExit()
    {
        if (_phaseTick == 1)
        {
            ClearArenaEntities();
            EquipArmor("Astartes");
            LegionDebugApi.UnlockAll(Pilot, false);
            ResetPlayer();
            Dp.RequestSelectLegion(LegionId.Salamanders);
        }
        else if (_phaseTick == 6)
        {
            // Cast with a non-default starter. The real cooldown must keep ticking during
            // trial, even if the preview has its own cooldown or was manually reset.
            bool cast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(150f, -16f));
            Guard.RecordCheck("pre_trial_real_cast", cast && Dp.SelectedLegion == LegionId.Salamanders
                && !Reflect.Get<bool>(Dp, "DebugUnlockAll") && Dp.CooldownTicks == 660,
                $"selected={Dp.SelectedLegion}, cast={cast}, cd={Dp.CooldownTicks}");
            LegionDebugApi.UnlockAll(Pilot, true);
            Dp.RequestSelectLegion(LegionId.RavenGuard);
            LegionDebugApi.ResetCooldown(Pilot);
            var autoSave = new Terraria.ModLoader.IO.TagCompound();
            Dp.SaveData(autoSave);
            Guard.RecordCheck("trial_other_starter_autosave", Dp.SelectedLegion == LegionId.RavenGuard
                && autoSave.GetInt("selectedLegion") == (int)LegionId.Salamanders
                && autoSave.GetInt("cooldownTicks") == 660 && Dp.CooldownTicks == 0,
                $"preview={Dp.SelectedLegion}, saved={(LegionId)autoSave.GetInt("selectedLegion")}, savedCd={autoSave.GetInt("cooldownTicks")}");
            Dp.RequestSelectLegion(LegionId.IronHands);
            LegionDebugApi.SetRank(Pilot, LegionId.IronHands, 3);
        }
        else if (_phaseTick == 30)
        {
            var checkpoint = new Terraria.ModLoader.IO.TagCompound();
            Dp.SaveData(checkpoint);
            Guard.RecordCheck("trial_real_cooldown_advances", Dp.SelectedLegion == LegionId.IronHands
                && Dp.GetRank(LegionId.IronHands) == 3 && Dp.CooldownTicks == 0
                && checkpoint.GetInt("cooldownTicks") == 636
                && checkpoint.GetInt("selectedLegion") == (int)LegionId.Salamanders,
                $"trialCd={Dp.CooldownTicks}, savedCd={checkpoint.GetInt("cooldownTicks")}, expected 660-24");

            var savedDoc = new
            {
                player = Pilot.name,
                inMemoryBeforeSave = new
                {
                    selectedLegion = Dp.SelectedLegion.ToString(),
                    selectedRank = Dp.GetRank(Dp.SelectedLegion),
                    unlockedMask = Dp.UnlockedMask,
                    unlockedCount = Dp.CountUnlocked(),
                    cooldownTicks = Dp.CooldownTicks,
                    debugUnlockAll = Reflect.Get<bool>(Dp, "DebugUnlockAll"),
                },
                masteryXp = SnapshotXp(Dp),
                nonStarterWithXp = Enumerable.Range(0, LegionCatalog.Count)
                    .Where(i => (LegionCatalog.StarterMask & (1u << i)) == 0 && Dp.GetXp((LegionId)i) > 0)
                    .Select(i => new { id = i, key = LegionCatalog.All[i].Key, xp = Dp.GetXp((LegionId)i) })
                    .ToArray()
            };
            File.WriteAllText(
                Path.Combine(Guard.JobDir, "alpha_saved.json"),
                JsonSerializer.Serialize(savedDoc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
            );

            Player.SavePlayer(Main.ActivePlayerFileData);
            Guard.Log("alpha_saved", savedDoc);
            Guard.WriteResult(true, $"{Guard.Mode} singleplayer Doctrine verification complete", new { ticks = _tick, sweepCount = _sweepRecords.Count });
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // MODE 2: switch_beta (BrotherBeta - clean second character in same world)
    // =========================================================================
    private void TickSwitchBeta()
    {
        if (_phase == "setup" && _phaseTick == 8)
        {
            SetupArena();
            var xp = SnapshotXp(Dp);
            bool isolated = Pilot.name == "BrotherBeta"
                && Dp.SelectedLegion == LegionId.Ultramarines
                && Dp.UnlockedMask == LegionCatalog.StarterMask
                && Dp.CountUnlocked() == 6
                && Dp.CooldownTicks == 0
                && !Reflect.Get<bool>(Dp, "DebugUnlockAll")
                && xp.All(v => v == 0);
            Guard.RecordCheck("character_switch_clean_isolation", isolated,
                $"player={Pilot.name}, selected={Dp.SelectedLegion}, mask=0x{Dp.UnlockedMask:X6}, unlocked={Dp.CountUnlocked()}, cd={Dp.CooldownTicks}, totalXp={xp.Sum()}, debugUnlock={Reflect.Get<bool>(Dp, "DebugUnlockAll")}");

            EquipArmor("Astartes");
            SpawnEnemy(150f, 0f, 8000);
            SetPhase("beta_cast");
        }
        else if (_phase == "beta_cast")
        {
            if (_phaseTick == 8)
            {
                bool cast = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(150f, -16f));
                Guard.RecordCheck("character_switch_beta_can_cast_default", cast && Dp.CooldownTicks == 540,
                    $"cast={cast}, cd={Dp.CooldownTicks}");
            }
            else if (_phaseTick == 40)
            {
                Guard.RecordCheck("character_switch_beta_hits_enemy", _projHits > 0 && _projDamage > 0,
                    $"hits={_projHits}, dmg={_projDamage}");
                Guard.WriteResult(true, "BrotherBeta character switch isolation verified", new { ticks = _tick });
                Main.instance.Exit();
            }
        }
    }

    // =========================================================================
    // MODE 3: reload_alpha (BrotherAlpha reloaded from disk)
    // =========================================================================
    private void TickReloadAlpha()
    {
        if (_phase == "setup" && _phaseTick == 8)
        {
            SetupArena();
            bool debugOffOnReload = !Reflect.Get<bool>(Dp, "DebugUnlockAll");
            bool cdPersisted = Dp.CooldownTicks is >= 620 and <= 636
                && !LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(150f, -16f));
            bool maskClean = Dp.UnlockedMask == LegionCatalog.StarterMask && Dp.CountUnlocked() == 6;
            var xp = SnapshotXp(Dp);
            var lockedWithXp = Enumerable.Range(0, LegionCatalog.Count)
                .Where(i => (LegionCatalog.StarterMask & (1u << i)) == 0 && xp[i] > 0)
                .Select(i => $"{LegionCatalog.All[i].Key}:{xp[i]}").ToArray();
            int ironHandsRank = Dp.GetRank(LegionId.IronHands);

            Guard.RecordCheck("reload_debug_unlock_reset", debugOffOnReload,
                $"debugUnlockAll={Reflect.Get<bool>(Dp, "DebugUnlockAll")}");
            Guard.RecordCheck("reload_cooldown_persisted", cdPersisted,
                $"cooldownTicks={Dp.CooldownTicks} (saved 636, trial cooldown 0)");
            Guard.RecordCheck("reload_unlocked_mask_clean", maskClean,
                $"mask=0x{Dp.UnlockedMask:X6} (exp 0x{LegionCatalog.StarterMask:X6}), unlocked={Dp.CountUnlocked()}");

            bool selUnlocked = Dp.IsPermanentlyUnlocked(Dp.SelectedLegion) && Dp.SelectedLegion == LegionId.Salamanders;
            LegionDebugApi.ResetCooldown(Pilot);
            bool castAfterReload = LegionDebugApi.TryCastActiveArt(Pilot, _origin + new Vector2(150f, -16f));

            Guard.RecordCheck("reload_selected_legion_valid_and_castable", selUnlocked && castAfterReload,
                $"selected={Dp.SelectedLegion}, permUnlocked={Dp.IsPermanentlyUnlocked(Dp.SelectedLegion)}, cast={castAfterReload}");

            Guard.RecordCheck("reload_no_locked_trial_xp_or_rank",
                lockedWithXp.Length == 0 && ironHandsRank == 1,
                $"lockedWithXpCount={lockedWithXp.Length}, ironHandsRank={ironHandsRank}, sample=[{string.Join(", ", lockedWithXp.Take(6))}]");

            Guard.WriteResult(true, "BrotherAlpha reload persistence audit complete", new
            {
                selected = Dp.SelectedLegion.ToString(),
                unlockedMask = Dp.UnlockedMask,
                ironHandsRank,
                lockedWithXpCount = lockedWithXp.Length,
                lockedWithXp
            });
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // MODE 4: codex_en (English Codex UI, 125% scale, keybinds & localization)
    // =========================================================================
    private void TickCodexEn()
    {
        const string artFull = "Warhammer40kMod/LegionArt";
        const string codexFull = "Warhammer40kMod/LegionCodex";

        if (_phase == "setup" && _phaseTick == 8)
        {
            SetupArena();
            AuditKeybindsAndLocalization("en-US");
            EquipArmor("Astartes");
            for (int i = 1; i <= 4; i++)
                Main.NewText($"[EN Chat Overlap Check {i}] Passive chat must stay behind Codex", Color.LightYellow);
            LegionDebugApi.OpenUi();
            SetPhase("capture_en");
        }
        else if (_phase == "capture_en")
        {
            if (_phaseTick == 10)
            {
                Guard.RequestStill("12_codex_en");
            }
            else if (_phaseTick == 16)
            {
                Main.UIScale = 1.25f;
            }
            else if (_phaseTick == 22)
            {
                Guard.RequestStill("13_codex_uiscale125_en");
            }
            else if (_phaseTick == 28)
            {
                Main.UIScale = 1f;
                LegionDebugApi.CloseUi();
                var ks = GetKeyboardKeyStatus();
                string defArt = GetArtKeyLabel();
                string defCodex = GetCodexKeyLabel();

                if (ks != null)
                {
                    ks[artFull] = new List<string> { "F" };
                    ks[codexFull] = new List<string> { "H" };
                }
                string custArt = GetArtKeyLabel();
                string custCodex = GetCodexKeyLabel();

                if (ks != null)
                {
                    ks[artFull] = new List<string>();
                    ks[codexFull] = new List<string>();
                }
                string clrArt = GetArtKeyLabel();
                string clrCodex = GetCodexKeyLabel();

                Guard.RecordCheck("keybind_display_en_all_states",
                    defArt == "G" && defCodex == "K" && custArt == "F" && custCodex == "H" && clrArt == "Unbound" && clrCodex == "Unbound",
                    $"default=({defArt},{defCodex}), custom=({custArt},{custCodex}), cleared=({clrArt},{clrCodex})");
            }
            else if (_phaseTick == 34)
            {
                Guard.RequestStill("14_hud_unbound_en");
            }
            else if (_phaseTick == 38)
            {
                var ks = GetKeyboardKeyStatus();
                if (ks != null)
                {
                    ks[artFull] = new List<string> { "G" };
                    ks[codexFull] = new List<string> { "K" };
                }
                Guard.WriteResult(true, "English Codex UI, 125% scale & keybind verification complete", new { ticks = _tick });
                Main.instance.Exit();
            }
        }
    }

    // =========================================================================
    // Hooks
    // =========================================================================
    internal void ApplyControls(Player player)
    {
        if (!Running || player.whoAmI != Main.myPlayer) return;
        var cursor = _aimWorld - Main.screenPosition;
        Main.mouseX = Math.Clamp((int)cursor.X, 4, Main.screenWidth - 5);
        Main.mouseY = Math.Clamp((int)cursor.Y, 4, Main.screenHeight - 5);
        player.controlUseItem = _ctrlUse;
        Main.mouseLeft = _ctrlUse;
        if (!_ctrlUse) player.releaseUseItem = true;

        player.controlUseTile = _ctrlRightUse;
        Main.mouseRight = _ctrlRightUse;
        if (!_ctrlRightUse)
        {
            player.releaseUseTile = true;
            Main.mouseRightRelease = true;
        }
    }

    internal void OnProjSpawn(Projectile p)
    {
        if (!Running || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;
        if (name.StartsWith("Doctrine", StringComparison.Ordinal))
        {
            _projSpawned.Add(name);
            if (name == "DoctrineLanceProj" && (int)p.ai[0] == (int)LegionId.Ultramarines
                && (_phase == "default_ultramarines" || _phase == "terminator_boost"))
                _volley.Add(p.damage);
            if (name == "DoctrineZoneProj" && (int)MathF.Round(p.ai[0]) == (int)LegionId.ImperialFists)
                _ifZoneProjId = p.whoAmI;
        }
        else if (name is "ChainswordSlash" or "ChainswordSawProjectile" or "ThunderHammerSwing")
        {
            _weaponProjSpawned.Add(name);
            if (name == "ThunderHammerSwing")
                _btHammerProjId = p.whoAmI;
        }
    }

    internal void OnProjHitNpc(Projectile p, NPC target, NPC.HitInfo hit, int damage)
    {
        if (!Running || p.ModProjectile?.Mod.Name != "Warhammer40kMod") return;
        if (_protectedNpcs.Contains(target))
        {
            _protectedHits++;
            return;
        }
        if (p.ModProjectile.Name.StartsWith("Doctrine", StringComparison.Ordinal))
        {
            _projHits++;
            _projDamage += damage;
            if (hit.Crit) _critSeen = true;
        }
    }

    internal void OnNpcKill(NPC npc)
    {
        if (!Running) return;
        if (_targets.Contains(npc))
            _npcKills++;
    }

    internal bool IsPinnedTarget(NPC npc) => Running && (_targets.Contains(npc) || _protectedNpcs.Contains(npc));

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
