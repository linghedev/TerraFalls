using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.UI;

namespace KeyCheck;

// Isolated singleplayer QA probe strictly for keybinding three-state verification.
// Enabled ONLY when KEYCHECK_JOB_DIR / KEYCHECK_RUN_DIR / KEYCHECK_KEY / KEYCHECK_MODE
// match a verified obj/keycheck-* workspace and one-time ticket.
public sealed class KeyCheck : Mod { }

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string status { get; set; }
    public string detail { get; set; }
}

internal static class ProbeReflect
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static object GetMember(object obj, string name)
    {
        if (obj == null) return null;
        var t = obj.GetType();
        var f = t.GetField(name, Any);
        if (f != null) return f.GetValue(obj);
        var p = t.GetProperty(name, Any);
        if (p != null) return p.GetValue(obj);
        return null;
    }

    public static bool SetMember(object obj, string name, object value)
    {
        if (obj == null) return false;
        var t = obj.GetType();
        var f = t.GetField(name, Any);
        if (f != null) { f.SetValue(obj, value); return true; }
        var p = t.GetProperty(name, Any);
        if (p != null && p.CanWrite) { p.SetValue(obj, value); return true; }
        return false;
    }

    public static object GetStatic(Type t, string name)
    {
        if (t == null) return null;
        var f = t.GetField(name, Any);
        if (f != null) return f.GetValue(null);
        var p = t.GetProperty(name, Any);
        if (p != null) return p.GetValue(null);
        return null;
    }

    public static object Call(object obj, string method, params object[] args)
    {
        if (obj == null) return null;
        var m = obj.GetType().GetMethods(Any)
            .FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
        return m?.Invoke(obj, args);
    }

    public static object CallStatic(Type t, string method, params object[] args)
    {
        if (t == null) return null;
        var m = t.GetMethods(Any)
            .FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
        return m?.Invoke(null, args);
    }

    public static int ItemType(string name) => ModContent.Find<ModItem>("Warhammer40kMod/" + name).Type;
}

public sealed class KeyCheckGuard : ModSystem
{
    internal static KeyCheckGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string Mode { get; private set; } // prep_players | clean_tristate | mixed_json
    internal string ExpectedLang { get; private set; }
    internal bool Active => JobDir != null;
    internal bool IsPrep => Mode == "prep_players";

    internal bool Done;
    internal string PendingStill;
    internal readonly List<string> Stills = new();
    internal readonly List<CheckEntry> Checks = new();
    private int _menuTicks;
    private bool _prepDone;

    public override void Load()
    {
        string job = Environment.GetEnvironmentVariable("KEYCHECK_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("KEYCHECK_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("KEYCHECK_KEY");
        string mode = Environment.GetEnvironmentVariable("KEYCHECK_MODE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(mode))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("keycheck-", StringComparison.Ordinal) ||
            jobInfo.Parent?.Name != "obj" ||
            jobInfo.LinkTarget != null)
            return;

        var saveInfo = new DirectoryInfo(Main.SavePath);
        if (saveInfo.LinkTarget != null) return;
        string fullJob = Path.GetFullPath(jobInfo.FullName);
        string fullRun = Path.GetFullPath(run);
        string fullSave = Path.GetFullPath(Main.SavePath);
        if (!fullRun.StartsWith(fullJob + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return;
        if (!fullSave.StartsWith(fullRun + Path.DirectorySeparatorChar, StringComparison.Ordinal) && fullSave != fullRun)
            return;

        string ticketPath = Path.Combine(fullJob, "ticket");
        if (!File.Exists(ticketPath) || File.ReadAllText(ticketPath).Trim() != key) return;

        JobDir = fullJob;
        RunDir = fullRun;
        Mode = mode;
        ExpectedLang = Environment.GetEnvironmentVariable("KEYCHECK_LANG") ?? "zh-Hans";
        Instance = this;
        Directory.CreateDirectory(RunDir);
        Directory.CreateDirectory(Path.Combine(RunDir, "stills"));

        if (!Main.dedServ)
            Main.OnPostDraw += OnPostDraw;

        Log("load", new
        {
            mode = Mode,
            lang = ExpectedLang,
            modVersion = ModLoader.GetMod("Warhammer40kMod").Version.ToString()
        });
    }

    public override void Unload()
    {
        if (JobDir != null && !Main.dedServ)
            Main.OnPostDraw -= OnPostDraw;
        Instance = null;
    }

    internal void Log(string kind, object payload)
    {
        if (RunDir == null) return;
        var row = new
        {
            ts = DateTime.UtcNow.ToString("O"),
            tick = Main.GameUpdateCount,
            mode = Mode,
            kind,
            payload
        };
        File.AppendAllText(Path.Combine(RunDir, "events.jsonl"), JsonSerializer.Serialize(row) + "\n");
    }

    internal void RecordCheck(string id, bool ok, string detail)
    {
        string status = ok ? "pass" : "fail";
        Checks.Add(new CheckEntry { id = id, status = status, detail = detail });
        Log("check", new { id, status, detail });
    }

    internal void RequestStill(string name)
    {
        if (!Main.dedServ && !Done)
            PendingStill = name;
    }

    internal void WriteResult(bool passed, string reason, object extra = null)
    {
        if (Done) return;
        Done = true;
        int failed = Checks.Count(c => c.status == "fail");
        int passedCount = Checks.Count(c => c.status == "pass");
        bool finalPass = passed && failed == 0;
        var doc = new
        {
            mode = Mode,
            lang = ExpectedLang,
            passed = finalPass,
            reason,
            summary = new { passed = passedCount, failed },
            checks = Checks,
            stills = Stills,
            extra
        };
        File.WriteAllText(
            Path.Combine(RunDir, "result.json"),
            JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
        );
        Log("result", new { passed = finalPass, reason, passedCount, failed });
    }

    private void OnPostDraw(GameTime gameTime)
    {
        if (!Active || Done) return;
        try
        {
            if (IsPrep)
            {
                if (Main.gameMenu && !_prepDone && ++_menuTicks >= 8 && Main.menuMode == 0)
                {
                    _prepDone = true;
                    CreateLocalPlayer();
                }
                return;
            }

            KeyCheckLab.Current?.OnMenuTick();

            if (!Main.gameMenu && !Main.instance.IsActive)
                typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance, true);

            if (!Main.gameMenu && PendingStill != null)
            {
                CaptureStill(PendingStill);
                PendingStill = null;
            }
        }
        catch (Exception ex)
        {
            WriteResult(false, "OnPostDraw exception: " + ex);
            if (!Main.dedServ) Main.instance.Exit();
        }
    }

    private void CreateLocalPlayer()
    {
        if (Terraria.Social.SocialAPI.Cloud?.EnabledByDefault == true)
            throw new InvalidOperationException("Cloud saving must be disabled in isolated fixture");

        var player = new Player { name = "KeyTester", difficulty = 0 };
        var starter = PlayerLoader.GetStartingItems(player, new Item[]
        {
            new(ItemID.CopperShortsword),
            new(ItemID.CopperPickaxe),
            new(ItemID.CopperAxe)
        }, false);
        PlayerLoader.SetStartInventory(player, starter);
        PlayerFileData file = PlayerFileData.CreateAndSave(player);
        if (file.IsCloudSave || !file.Path.StartsWith(Main.SavePath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Unexpected player save path: " + file.Path);

        RecordCheck("fixture_player", true, "Created isolated player: " + Path.GetFileName(file.Path));
        WriteResult(true, "Isolated keycheck player prepared");
        Main.instance.Exit();
    }

    private void CaptureStill(string name)
    {
        var device = Main.instance.GraphicsDevice;
        int w = device.PresentationParameters.BackBufferWidth;
        int h = device.PresentationParameters.BackBufferHeight;
        var rgba = new Color[w * h];
        device.GetBackBufferData(rgba);
        using var tex = new Texture2D(device, w, h);
        tex.SetData(rgba);
        string rel = Path.Combine("stills", name + ".png");
        string full = Path.Combine(RunDir, rel);
        using var fs = File.Create(full);
        tex.SaveAsPng(fs, w, h);
        Stills.Add(rel);
        Log("still", new { name, path = rel, width = w, height = h });
    }
}

public sealed class KeyCheckLab : ModSystem
{
    internal static KeyCheckLab Current;
    private static KeyCheckGuard Guard => KeyCheckGuard.Instance;
    private static Player Pilot => Main.LocalPlayer;
    private static DoctrinePlayer Dp => Pilot.GetModPlayer<DoctrinePlayer>();
    private static WalkerPilot Wp => Pilot.GetModPlayer<WalkerPilot>();
    private static DoctrineUISystem DocUi => ModContent.GetInstance<DoctrineUISystem>();
    private static DebugPanelSystem DbgUi => ModContent.GetInstance<DebugPanelSystem>();

    private const string ArtKeyName = "Warhammer40kMod/LegionArt";
    private const string CodexKeyName = "Warhammer40kMod/LegionCodex";
    private const string EjectKeyName = "Warhammer40kMod/Eject";
    private const string DebugKeyName = "Warhammer40kMod/DebugPanel";

    private const string ParryKeyName = "Warhammer40kMod/PowerParry";
    private const string EvadeKeyName = "Warhammer40kMod/VectorEvade";
    private static readonly string[] AllKeys = { ArtKeyName, CodexKeyName, EjectKeyName, DebugKeyName, ParryKeyName, EvadeKeyName };

    private static void CheckCombatLabels(string step, string parry, string evade)
    {
        string p = CounterplaySystem.ParryKeyLabel;
        string e = CounterplaySystem.EvadeKeyLabel;
        Guard.RecordCheck("combat_labels_" + step, p == parry && e == evade,
            $"Parry={p} (expected {parry}), Evade={e} (expected {evade})");
    }

    private bool _selected, _entered;
    private int _menuTicks, _tick, _phaseTick;
    private string _phase = "init";
    private Vector2 _origin;
    private Type _keyLabelsType;
    private string _initialProfilesSnapshot;
    private bool _initialProfilesExisted;

    // Input injection state applied across PreUpdatePlayers (before ProcessTriggers)
    // and end of PostUpdateEverything (before UpdateUI) so Main.keyState is not overwritten.
    private Keys[] _injectKeys = Array.Empty<Keys>();
    private string _injectToken;
    private InputMode _injectTokenMode = InputMode.Keyboard;
    private bool _forceGamepadMode;

    // Observed state across ticks
    private bool _codexOpenedTick1, _codexStayedTick3;
    private bool _debugOpenedTick1, _debugStayedTick3;
    private bool _reboundCodexOpen1, _reboundCodexStay3;
    private bool _reboundDebugOpen1, _reboundDebugStay3;
    private bool _resetCodexOpen1, _resetCodexStay3;

    private string ExpectedUnbound => Guard?.ExpectedLang?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true
        ? "未绑定" : "Unbound";

    private bool Running => Guard?.Active == true && !Guard.IsPrep && !Guard.Done && !Main.gameMenu && _entered;

    public override void Load()
    {
        Current = this;
        _keyLabelsType = typeof(DebugPanelSystem).Assembly.GetType("Warhammer40kMod.Common.UI.KeyLabels");
    }

    public override void Unload() => Current = null;

    internal void OnMenuTick()
    {
        if (Guard?.Active != true || Guard.IsPrep || Guard.Done || !Main.gameMenu || _selected)
            return;
        if (++_menuTicks < 10 || Main.menuMode != 0)
            return;
        _selected = true;

        Main.LoadPlayers();
        var plr = Main.PlayerList.FirstOrDefault(p => p.Name == "KeyTester") ?? Main.PlayerList.FirstOrDefault();
        if (plr == null)
        {
            Guard.WriteResult(false, "No isolated player found");
            Main.instance.Exit();
            return;
        }
        plr.SetAsActive();

        Main.LoadWorlds();
        var wld = Main.WorldList.FirstOrDefault(w => w.Name == "KeyField") ?? Main.WorldList.FirstOrDefault();
        if (wld == null)
        {
            Guard.WriteResult(false, "No isolated world found");
            Main.instance.Exit();
            return;
        }
        Main.ActiveWorldFileData = wld;
        Main.ActiveWorldFileData.SetAsActive();
        WorldGen.playWorld();
    }

    public override void OnWorldLoad()
    {
        if (Guard?.Active != true || Guard.IsPrep) return;
        _entered = true;
        _tick = 0;
        _phaseTick = 0;
        _phase = "setup";
        ClearInjection();
        string profilesPath = Path.Combine(Main.SavePath, "input profiles.json");
        _initialProfilesExisted = File.Exists(profilesPath);
        _initialProfilesSnapshot = _initialProfilesExisted ? File.ReadAllText(profilesPath) : null;
    }

    private void Transition(string next)
    {
        ClearInjection();
        _phase = next;
        _phaseTick = 0;
        Guard.Log("phase", new { next, tick = _tick });
    }

    private void ClearInjection()
    {
        _injectKeys = Array.Empty<Keys>();
        _injectToken = null;
        _injectTokenMode = InputMode.Keyboard;
        _forceGamepadMode = false;
    }

    private void InjectRawKeys(params Keys[] keys)
    {
        _injectKeys = keys ?? Array.Empty<Keys>();
        _injectToken = null;
    }

    private void InjectProfileToken(string token, InputMode mode = InputMode.Keyboard, params Keys[] alsoRawKeys)
    {
        _injectToken = token;
        _injectTokenMode = mode;
        _injectKeys = alsoRawKeys ?? Array.Empty<Keys>();
    }

    private string CallFormat(string fullName, string defaultKey) =>
        ProbeReflect.CallStatic(_keyLabelsType, "Format", fullName, defaultKey)?.ToString() ?? "";

    private bool CallIsDown(string fullName, Keys defaultKey) =>
        ProbeReflect.CallStatic(_keyLabelsType, "IsDown", fullName, defaultKey) is bool b && b;

    private static string ArtLabel() => ProbeReflect.GetStatic(typeof(DoctrineSystem), "ArtKeyLabel")?.ToString() ?? "";
    private static string CodexLabel() => ProbeReflect.GetStatic(typeof(DoctrineSystem), "CodexKeyLabel")?.ToString() ?? "";
    private static string EjectLabel() => ProbeReflect.GetStatic(typeof(WalkerPilot), "ExitBinding")?.ToString() ?? "";
    private static bool DocUiOpen() => ProbeReflect.GetMember(DocUi, "Open") is bool b && b;
    private static bool DbgUiOpen() => ProbeReflect.GetMember(DbgUi, "Open") is bool b && b;
    private static int DpCooldown() => ProbeReflect.GetMember(Dp, "CooldownTicks") is int i ? i : 0;
    private static int DpActive() => ProbeReflect.GetMember(Dp, "ActiveTicks") is int i ? i : 0;
    private static string WpModelName() => ProbeReflect.GetMember(Wp, "Model")?.ToString() ?? "";
    private static bool WpDriving() => ProbeReflect.GetMember(Wp, "Driving") is bool b && b;
    private static int WpDescent() => ProbeReflect.GetMember(Wp, "Descent") is int i ? i : 0;
    private static void DeployDreadnought()
    {
        var orderType = typeof(WalkerPilot).Assembly.GetType("Warhammer40kMod.Common.Systems.Order");
        object dread = Enum.Parse(orderType, "Dreadnought");
        ProbeReflect.Call(Wp, "Deploy", dread, true);
    }

    private static Dictionary<string, List<string>> GetKeyStatus(InputMode mode) =>
        PlayerInput.CurrentProfile?.InputModes != null &&
        PlayerInput.CurrentProfile.InputModes.TryGetValue(mode, out var cfg)
            ? cfg?.KeyStatus
            : null;

    private static void FireOnBindingChange()
    {
        var field = typeof(PlayerInput).GetField("OnBindingChange", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (field?.GetValue(null) is Action act)
            act.Invoke();
    }

    private void SetupArena()
    {
        int x = Main.spawnTileX + 100;
        int y = (int)Main.worldSurface - 28;
        _origin = new Vector2(x * 16 + 8, y * 16);
        for (int i = x - 30; i <= x + 30; i++)
        {
            for (int j = y - 24; j < y; j++)
            {
                var t = Main.tile[i, j];
                t.HasTile = false;
                t.LiquidAmount = 0;
            }
            for (int j = y; j <= y + 4; j++)
            {
                var t = Main.tile[i, j];
                t.HasTile = true;
                t.TileType = j == y ? TileID.Grass : TileID.Dirt;
                t.Slope = SlopeType.Solid;
                t.IsHalfBlock = false;
            }
        }
        for (int dx = -16; dx <= 16; dx += 6)
            WorldGen.PlaceTile(x + dx, y - 1, TileID.Torches, true, true);
        Main.dayTime = true;
        Main.time = 36000;
        Main.raining = false;
        Main.hideUI = false;
        Main.UIScale = 1f;
        Main.mapStyle = 0;

        Pilot.ConsumedLifeCrystals = 15;
        Pilot.statLife = Pilot.statLifeMax = 400;
        Pilot.Bottom = _origin;
        Pilot.velocity = Vector2.Zero;
        Pilot.ChangeDir(1);

        // Equip Astartes Power Armor so Tactical HUD and Legion Arts are active.
        Pilot.armor[0] = new Item(ProbeReflect.ItemType("AstartesHelmet"));
        Pilot.armor[1] = new Item(ProbeReflect.ItemType("AstartesBreastplate"));
        Pilot.armor[2] = new Item(ProbeReflect.ItemType("AstartesGreaves"));
        Pilot.mouseInterface = false;
        Main.playerInventory = false;
    }

    private void ApplyInjectedInput()
    {
        Main.hasFocus = true;
        Main.drawingPlayerChat = false;
        Main.editSign = false;
        Main.editChest = false;
        Main.ingameOptionsWindow = false;
        Main.mapFullscreen = false;
        Main.blockInput = false;
        PlayerInput.WritingText = false;
        if (_forceGamepadMode)
            PlayerInput.CurrentInputMode = InputMode.XBoxGamepad;

        // Clear all mod triggers first so stale ticks never bleed across phases.
        var triggers = PlayerInput.Triggers?.Current?.KeyStatus;
        if (triggers != null)
        {
            foreach (string k in AllKeys)
            {
                if (triggers.ContainsKey(k))
                    triggers[k] = false;
            }
        }

        // Inject raw keyboard state right before ProcessTriggers / UpdateUI.
        Main.keyState = _injectKeys.Length == 0 ? new KeyboardState() : new KeyboardState(_injectKeys);

        // Process keyboard/mouse/gamepad tokens via tML's real KeyConfiguration.Processkey pipeline!
        if (PlayerInput.CurrentProfile?.InputModes != null)
        {
            if (_injectKeys.Length > 0 &&
                PlayerInput.CurrentProfile.InputModes.TryGetValue(InputMode.Keyboard, out var kbCfg))
            {
                foreach (Keys k in _injectKeys)
                    kbCfg.Processkey(PlayerInput.Triggers.Current, k.ToString(), InputMode.Keyboard);
            }

            if (!string.IsNullOrEmpty(_injectToken) &&
                PlayerInput.CurrentProfile.InputModes.TryGetValue(_injectTokenMode, out var tokCfg))
            {
                tokCfg.Processkey(PlayerInput.Triggers.Current, _injectToken, _injectTokenMode);
            }
        }
    }

    public override void PreUpdatePlayers()
    {
        if (!Running) return;
        ApplyInjectedInput();
    }

    public override void PostUpdateEverything()
    {
        if (!Running) return;
        try
        {
            _tick++;
            _phaseTick++;
            if (_tick > 3600)
            {
                Guard.RecordCheck("timeout", false, $"Timed out in mode={Guard.Mode} phase={_phase}");
                Finish(false, "Timed out");
                return;
            }

            // Keep player safe and anchored.
            Pilot.statLife = Pilot.statLifeMax;
            Pilot.immune = true;
            Pilot.immuneTime = 10;
            if (WpModelName() == "None")
            {
                Pilot.Bottom = _origin;
                Pilot.velocity = Vector2.Zero;
            }

            if (Guard.Mode == "clean_tristate")
                StepCleanTristate();
            else if (Guard.Mode == "mixed_json")
                StepMixedJson();

            // Re-apply injected input right before Main.UpdateUIStates() -> DebugPanelSystem.UpdateUI().
            if (!Guard.Done)
                ApplyInjectedInput();
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("unhandled_exception", false, ex.ToString());
            Finish(false, "Exception: " + ex.Message);
        }
    }

    private void StepCleanTristate()
    {
        switch (_phase)
        {
            case "setup":
                if (_phaseTick == 1) SetupArena();
                if (_phaseTick == 15)
                {
                    SnapshotProfilesBaseline();
                    Transition("clean_labels");
                }
                break;

            case "clean_labels":
            {
                var kbStatus = GetKeyStatus(InputMode.Keyboard);
                var counts = AllKeys.ToDictionary(k => k, k => kbStatus != null && kbStatus.TryGetValue(k, out var l) ? (l?.Count ?? -1) : -2);
                bool allEmpty = counts.Values.All(c => c == 0);
                string a = ArtLabel(), c = CodexLabel(), e = EjectLabel(), d = CallFormat(DebugKeyName, "O");
                CheckCombatLabels("fresh", "X", "Z");
                bool labelsOk = a == "G" && c == "K" && e == "V" && d == "O";
                Guard.RecordCheck(
                    "clean_first_launch_labels",
                    allEmpty && labelsOk,
                    $"assignedCounts=[{string.Join(",", counts.Select(kv => kv.Key.Split('/')[1] + ":" + kv.Value))}], labels=Art:{a},Codex:{c},Eject:{e},Debug:{d}"
                );
                Transition("clean_codex_open");
                break;
            }

            case "clean_codex_open":
                // Hold default K for 3 ticks -> must open once and stay open (no double-toggle).
                if (_phaseTick == 1) InjectRawKeys(Keys.K);
                else if (_phaseTick == 2) _codexOpenedTick1 = DocUiOpen();
                else if (_phaseTick == 4)
                {
                    _codexStayedTick3 = DocUiOpen();
                    ClearInjection();
                }
                else if (_phaseTick == 7) Guard.RequestStill("01_clean_codex_zh");
                else if (_phaseTick == 10) InjectRawKeys(Keys.K); // close with second press
                else if (_phaseTick == 12) ClearInjection();
                else if (_phaseTick == 14)
                {
                    bool closed = !DocUiOpen();
                    Guard.RecordCheck(
                        "clean_codex_toggle_K",
                        _codexOpenedTick1 && _codexStayedTick3 && closed,
                        $"openTick1={_codexOpenedTick1}, stayedHeldTick3={_codexStayedTick3}, closedOnSecondPress={closed}"
                    );
                    Transition("clean_hud_and_art");
                }
                break;

            case "clean_hud_and_art":
                if (_phaseTick == 3)
                {
                    ProbeReflect.SetMember(Dp, "CooldownTicks", 0);
                    Guard.RequestStill("02_clean_hud_zh");
                }
                else if (_phaseTick == 7) InjectRawKeys(Keys.G);
                else if (_phaseTick == 9) ClearInjection();
                else if (_phaseTick == 11)
                {
                    int cd = DpCooldown();
                    int active = DpActive();
                    Guard.RecordCheck(
                        "clean_art_cast_G",
                        cd > 0 && active > 0,
                        $"cooldown={cd}, active={active}, artLabel={ArtLabel()}"
                    );
                    ProbeReflect.SetMember(Dp, "CooldownTicks", 0);
                    ProbeReflect.SetMember(Dp, "ActiveTicks", 0);
                    Transition("clean_debug_O");
                }
                break;

            case "clean_debug_O":
                if (_phaseTick == 1) InjectRawKeys(Keys.O);
                else if (_phaseTick == 2) _debugOpenedTick1 = DbgUiOpen();
                else if (_phaseTick == 4)
                {
                    _debugStayedTick3 = DbgUiOpen();
                    ClearInjection();
                }
                else if (_phaseTick == 7) Guard.RequestStill("03_clean_debug_zh");
                else if (_phaseTick == 10) InjectRawKeys(Keys.O);
                else if (_phaseTick == 12) ClearInjection();
                else if (_phaseTick == 14)
                {
                    bool closed = !DbgUiOpen();
                    Guard.RecordCheck(
                        "clean_debug_toggle_O",
                        _debugOpenedTick1 && _debugStayedTick3 && closed,
                        $"openTick1={_debugOpenedTick1}, stayedHeldTick3={_debugStayedTick3}, closedOnSecondPress={closed}"
                    );
                    Transition("clean_eject_V");
                }
                break;

            case "clean_eject_V":
                if (_phaseTick == 1)
                {
                    DeployDreadnought();
                }
                else if (_phaseTick == 62)
                {
                    if (!WpDriving())
                    {
                        Guard.RecordCheck("clean_eject_V", false, $"Dreadnought not driving by tick 62 (Model={WpModelName()}, Descent={WpDescent()})");
                        Transition("rebind_setup");
                        break;
                    }
                    InjectRawKeys(Keys.V);
                }
                else if (_phaseTick == 65) ClearInjection();
                else if (_phaseTick == 68)
                {
                    bool ejected = WpModelName() == "None";
                    Guard.RecordCheck("clean_eject_V", ejected, $"modelAfterV={WpModelName()}, exitLabel={EjectLabel()}");
                    Transition("rebind_setup");
                }
                break;

            case "rebind_setup":
            {
                var kbStatus = GetKeyStatus(InputMode.Keyboard);
                kbStatus[ArtKeyName] = new List<string> { "F" };
                kbStatus[CodexKeyName] = new List<string> { "H" };
                kbStatus[EjectKeyName] = new List<string> { "B" };
                kbStatus[DebugKeyName] = new List<string> { "P" };
                kbStatus[ParryKeyName] = new List<string> { "U" };
                kbStatus[EvadeKeyName] = new List<string> { "N" };
                FireOnBindingChange();

                string a = ArtLabel(), c = CodexLabel(), e = EjectLabel(), d = CallFormat(DebugKeyName, "O");
                CheckCombatLabels("rebound", "U", "N");
                bool ok = a == "F" && c == "H" && e == "B" && d == "P";
                Guard.RecordCheck("rebind_labels", ok, $"labels=Art:{a},Codex:{c},Eject:{e},Debug:{d}");
                Transition("rebind_verify_old_blocked");
                break;
            }

            case "rebind_verify_old_blocked":
                if (_phaseTick == 1)
                {
                    ProbeReflect.SetMember(Dp, "CooldownTicks", 0);
                    ProbeReflect.SetMember(Dp, "ActiveTicks", 0);
                    InjectRawKeys(Keys.G, Keys.K, Keys.O);
                }
                else if (_phaseTick == 4) ClearInjection();
                else if (_phaseTick == 6)
                {
                    bool oldBlocked = !DocUiOpen() && Dp.CooldownTicks == 0 && !DbgUiOpen();
                    Guard.RecordCheck(
                        "rebind_old_defaults_blocked_GKO",
                        oldBlocked,
                        $"codexOpen={DocUiOpen()}, cd={Dp.CooldownTicks}, debugOpen={DbgUiOpen()}"
                    );
                    Transition("rebind_verify_new_keys");
                }
                break;

            case "rebind_verify_new_keys":
                // Open Codex with H (hold 3 ticks -> open once, stay open), capture still, close with H.
                if (_phaseTick == 1) InjectRawKeys(Keys.H);
                else if (_phaseTick == 2) _reboundCodexOpen1 = DocUiOpen();
                else if (_phaseTick == 4)
                {
                    _reboundCodexStay3 = DocUiOpen();
                    ClearInjection();
                }
                else if (_phaseTick == 7) Guard.RequestStill("04_rebound_codex_zh");
                else if (_phaseTick == 10) InjectRawKeys(Keys.H);
                else if (_phaseTick == 12) ClearInjection();
                else if (_phaseTick == 15) Guard.RequestStill("05_rebound_hud_zh");
                else if (_phaseTick == 19) InjectRawKeys(Keys.F); // cast Art with F
                else if (_phaseTick == 21) ClearInjection();
                else if (_phaseTick == 23) InjectRawKeys(Keys.P); // open Debug with P (hold 3 ticks)
                else if (_phaseTick == 24) _reboundDebugOpen1 = DbgUiOpen();
                else if (_phaseTick == 26)
                {
                    _reboundDebugStay3 = DbgUiOpen();
                    ClearInjection();
                }
                else if (_phaseTick == 28) InjectRawKeys(Keys.P); // close Debug with P
                else if (_phaseTick == 30) ClearInjection();
                else if (_phaseTick == 32)
                {
                    bool ok = _reboundCodexOpen1 && _reboundCodexStay3 && !DocUiOpen()
                        && Dp.CooldownTicks > 0
                        && _reboundDebugOpen1 && _reboundDebugStay3 && !DbgUiOpen();
                    Guard.RecordCheck(
                        "rebind_new_keys_FHP_work",
                        ok,
                        $"codexH=({_reboundCodexOpen1},{_reboundCodexStay3},{!DocUiOpen()}), artF_cd={Dp.CooldownTicks}, debugP=({_reboundDebugOpen1},{_reboundDebugStay3},{!DbgUiOpen()})"
                    );
                    ProbeReflect.SetMember(Dp, "CooldownTicks", 0);
                    ProbeReflect.SetMember(Dp, "ActiveTicks", 0);
                    Transition("rebind_walker_B_vs_V");
                }
                break;

            case "rebind_walker_B_vs_V":
                if (_phaseTick == 1)
                {
                    DeployDreadnought();
                }
                else if (_phaseTick == 62) InjectRawKeys(Keys.V); // old V must NOT eject
                else if (_phaseTick == 65) ClearInjection();
                else if (_phaseTick == 67)
                {
                    bool stayedInMech = WpModelName() == "Dreadnought";
                    InjectRawKeys(Keys.B); // new B MUST eject
                    Guard.RecordCheck("rebind_walker_old_V_blocked", stayedInMech, $"modelAfterOldV={WpModelName()}");
                }
                else if (_phaseTick == 70) ClearInjection();
                else if (_phaseTick == 72)
                {
                    Guard.RecordCheck("rebind_walker_new_B_ejects", WpModelName() == "None", $"modelAfterNewB={WpModelName()}");
                    Transition("rebind_mouse_and_gamepad");
                }
                break;

            case "rebind_mouse_and_gamepad":
                if (_phaseTick == 1)
                {
                    var kbStatus = GetKeyStatus(InputMode.Keyboard);
                    var gpStatus = GetKeyStatus(InputMode.XBoxGamepad);
                    kbStatus[ArtKeyName] = new List<string> { "Mouse3" };
                    gpStatus[ArtKeyName] = new List<string> { "RightShoulder" };
                    FireOnBindingChange();
                    InjectProfileToken("Mouse3", InputMode.Keyboard);
                }
                else if (_phaseTick == 2)
                {
                    bool mouseLabelOk = ArtLabel() == "Mouse3";
                    bool mouseDownOk = CallIsDown(ArtKeyName, Keys.G);
                    ClearInjection();
                    InjectRawKeys(Keys.G); // G must still be blocked
                    Guard.RecordCheck("rebind_mouse3", mouseLabelOk && mouseDownOk, $"label={ArtLabel()}, down={mouseDownOk}");
                }
                else if (_phaseTick == 3)
                {
                    bool gBlocked = !CallIsDown(ArtKeyName, Keys.G);
                    ClearInjection();
                    // Switch to Gamepad mode and test RightShoulder!
                    _forceGamepadMode = true;
                    PlayerInput.CurrentInputMode = InputMode.XBoxGamepad;
                    InjectProfileToken("RightShoulder", InputMode.XBoxGamepad);
                    Guard.RecordCheck("rebind_mouse3_blocks_G", gBlocked, $"gDownWhenBoundMouse3={!gBlocked}");
                }
                else if (_phaseTick == 4)
                {
                    string gpLabel = ArtLabel();
                    bool gpDown = CallIsDown(ArtKeyName, Keys.G);
                    _forceGamepadMode = false;
                    PlayerInput.CurrentInputMode = InputMode.Keyboard;
                    ClearInjection();
                    Guard.RecordCheck("rebind_gamepad_RightShoulder", gpLabel == "RightShoulder" && gpDown, $"gpLabel={gpLabel}, gpDown={gpDown}");
                    Transition("clear_all");
                }
                break;

            case "clear_all":
            {
                // Simulate Controls UI Clear (ClearModKeybinds / toggle-unbind) after being bound.
                var kbStatus = GetKeyStatus(InputMode.Keyboard);
                var gpStatus = GetKeyStatus(InputMode.XBoxGamepad);
                foreach (string k in AllKeys)
                {
                    kbStatus[k].Clear();
                    gpStatus[k].Clear();
                }

                string a = ArtLabel(), c = CodexLabel(), e = EjectLabel(), d = CallFormat(DebugKeyName, "O");
                CheckCombatLabels("cleared", ExpectedUnbound, ExpectedUnbound);
                bool labelsOk = a == ExpectedUnbound && c == ExpectedUnbound && e == ExpectedUnbound && d == ExpectedUnbound;
                Guard.RecordCheck(
                    "cleared_labels_unbound",
                    labelsOk,
                    $"expected={ExpectedUnbound}, actual=Art:{a},Codex:{c},Eject:{e},Debug:{d}"
                );
                Transition("cleared_stills_and_blocked");
                break;
            }

            case "cleared_stills_and_blocked":
                if (_phaseTick == 1)
                {
                    DocUi.OpenCodex();
                }
                else if (_phaseTick == 4) Guard.RequestStill("06_cleared_codex_zh");
                else if (_phaseTick == 7) DocUi.Close();
                else if (_phaseTick == 10)
                {
                    ProbeReflect.SetMember(Dp, "CooldownTicks", 0);
                    ProbeReflect.SetMember(Dp, "ActiveTicks", 0);
                    Guard.RequestStill("07_cleared_hud_zh");
                }
                else if (_phaseTick == 14)
                {
                    // Press ALL default keys AND ALL previous custom keys -> NONE may trigger!
                    InjectRawKeys(Keys.G, Keys.K, Keys.O, Keys.V, Keys.F, Keys.H, Keys.P, Keys.B);
                }
                else if (_phaseTick == 17) ClearInjection();
                else if (_phaseTick == 19)
                {
                    bool allBlocked = !DocUiOpen() && Dp.CooldownTicks == 0 && !DbgUiOpen()
                        && !CallIsDown(EjectKeyName, Keys.V);
                    Guard.RecordCheck(
                        "cleared_defaults_and_old_blocked",
                        allBlocked,
                        $"codexOpen={DocUiOpen()}, cd={Dp.CooldownTicks}, debugOpen={DbgUiOpen()}"
                    );
                    Transition("cleared_kb_gamepad_still_works");
                }
                break;

            case "cleared_kb_gamepad_still_works":
                // Keep Keyboard LegionArt CLEARED, bind Gamepad LegionArt -> RightShoulder:
                // Keyboard G stays blocked, while Gamepad RightShoulder triggers!
                if (_phaseTick == 1)
                {
                    GetKeyStatus(InputMode.XBoxGamepad)[ArtKeyName] = new List<string> { "RightShoulder" };
                    FireOnBindingChange();
                    InjectRawKeys(Keys.G);
                }
                else if (_phaseTick == 2)
                {
                    bool kbGStillBlocked = !CallIsDown(ArtKeyName, Keys.G);
                    ClearInjection();
                    InjectProfileToken("RightShoulder", InputMode.XBoxGamepad);
                    Guard.RecordCheck("cleared_kb_blocks_G_with_gamepad_bound", kbGStillBlocked, $"gBlocked={kbGStillBlocked}");
                }
                else if (_phaseTick == 3)
                {
                    bool gpTriggers = CallIsDown(ArtKeyName, Keys.G);
                    ClearInjection();
                    GetKeyStatus(InputMode.XBoxGamepad)[ArtKeyName].Clear();
                    Guard.RecordCheck("cleared_kb_gamepad_still_triggers", gpTriggers, $"gpTriggers={gpTriggers}");
                    Transition("reset_to_default");
                }
                break;

            case "reset_to_default":
                if (_phaseTick == 1)
                {
                    // Exact tML "Reset Mod Keybinds" button action!
                    PlayerInput.CurrentProfile.CopyModKeybindSettingsFrom(
                        PlayerInput.OriginalProfiles["Redigit's Pick"], InputMode.Keyboard);
                    string a = ArtLabel(), c = CodexLabel(), e = EjectLabel(), d = CallFormat(DebugKeyName, "O");
                    CheckCombatLabels("reset", "X", "Z");
                    Guard.RecordCheck(
                        "reset_to_default_labels",
                        a == "G" && c == "K" && e == "V" && d == "O",
                        $"labels=Art:{a},Codex:{c},Eject:{e},Debug:{d}"
                    );
                    InjectRawKeys(Keys.K); // hold K for 3 ticks (now Bound to K -> both Triggers and keyState active!)
                }
                else if (_phaseTick == 2) _resetCodexOpen1 = DocUiOpen();
                else if (_phaseTick == 4)
                {
                    _resetCodexStay3 = DocUiOpen();
                    ClearInjection();
                }
                else if (_phaseTick == 6) InjectRawKeys(Keys.K);
                else if (_phaseTick == 8) ClearInjection();
                else if (_phaseTick == 10)
                {
                    bool ok = _resetCodexOpen1 && _resetCodexStay3 && !DocUiOpen();
                    Guard.RecordCheck(
                        "reset_to_default_single_toggle_K",
                        ok,
                        $"open1={_resetCodexOpen1}, stay3={_resetCodexStay3}, closed={!DocUiOpen()}"
                    );
                    VerifyNoConfigMutation();
                    Finish(true, "Clean first-launch / rebind / clear / reset verification complete");
                }
                break;
        }
    }

    private void StepMixedJson()
    {
        switch (_phase)
        {
            case "setup":
                if (_phaseTick == 1) SetupArena();
                if (_phaseTick == 15)
                {
                    SnapshotProfilesBaseline();
                    Transition("mixed_check_labels");
                }
                break;

            case "mixed_check_labels":
            {
                string a = ArtLabel(), c = CodexLabel(), e = EjectLabel(), d = CallFormat(DebugKeyName, "O");
                CheckCombatLabels("mixed", "U", ExpectedUnbound);
                bool ok = a == ExpectedUnbound && c == "J" && e == ExpectedUnbound && d == "O";
                Guard.RecordCheck(
                    "mixed_json_labels",
                    ok,
                    $"Art={a} (exp {ExpectedUnbound}), Codex={c} (exp J), Eject={e} (exp {ExpectedUnbound}), Debug={d} (exp O)"
                );
                Transition("mixed_hud_and_triggers");
                break;
            }

            case "mixed_hud_and_triggers":
                if (_phaseTick == 3)
                {
                    ProbeReflect.SetMember(Dp, "CooldownTicks", 0);
                    Guard.RequestStill("08_mixed_json_hud_zh");
                }
                else if (_phaseTick == 7)
                {
                    // Press G (explicit [] -> blocked), K (rebound to J -> blocked), V (explicit ["None"] -> blocked), O (omitted -> fallback works!)
                    InjectRawKeys(Keys.G, Keys.K, Keys.V, Keys.O);
                }
                else if (_phaseTick == 10) ClearInjection();
                else if (_phaseTick == 12)
                {
                    bool gBlocked = Dp.CooldownTicks == 0;
                    bool kBlocked = !DocUiOpen();
                    bool vBlocked = !CallIsDown(EjectKeyName, Keys.V);
                    bool oOpened = DbgUiOpen();
                    ProbeReflect.Call(DbgUi, "Close");
                    Guard.RecordCheck(
                        "mixed_json_input_matrix",
                        gBlocked && kBlocked && vBlocked && oOpened,
                        $"gBlocked={gBlocked}, kBlocked={kBlocked}, vBlocked={vBlocked}, oOpened={oOpened}"
                    );
                    InjectRawKeys(Keys.J); // Codex rebound to J must work!
                }
                else if (_phaseTick == 15) ClearInjection();
                else if (_phaseTick == 17)
                {
                    bool jOpened = DocUiOpen();
                    DocUi.Close();
                    Guard.RecordCheck("mixed_json_custom_J_works", jOpened, $"codexOpenedByJ={jOpened}");
                    VerifyNoConfigMutation();
                    Finish(true, "Mixed input profiles.json verification complete");
                }
                break;
        }
    }

    private void SnapshotProfilesBaseline()
    {
        string profilesPath = Path.Combine(Main.SavePath, "input profiles.json");
        _initialProfilesExisted = File.Exists(profilesPath);
        _initialProfilesSnapshot = _initialProfilesExisted ? File.ReadAllText(profilesPath) : null;
    }

    private void VerifyNoConfigMutation()
    {
        string profilesPath = Path.Combine(Main.SavePath, "input profiles.json");
        bool existsNow = File.Exists(profilesPath);
        string snapNow = existsNow ? File.ReadAllText(profilesPath) : null;
        bool cleanHasNoModKeys = Guard.Mode != "clean_tristate" ||
                                 string.IsNullOrEmpty(snapNow) ||
                                 !snapNow.Contains("Warhammer40kMod/", StringComparison.Ordinal);
        bool mixedUnpolluted = Guard.Mode != "mixed_json" ||
                               (!string.IsNullOrEmpty(snapNow) &&
                                snapNow.Contains("Warhammer40kMod/LegionCodex", StringComparison.Ordinal) &&
                                !snapNow.Contains("Warhammer40kMod/DebugPanel", StringComparison.Ordinal));
        Guard.RecordCheck(
            "no_input_profiles_mutation",
            cleanHasNoModKeys && mixedUnpolluted,
            $"existedAtStart={_initialProfilesExisted}, existsNow={existsNow}, cleanHasNoModKeys={cleanHasNoModKeys}, mixedUnpolluted={mixedUnpolluted}"
        );
    }

    private void Finish(bool ok, string reason)
    {
        ClearInjection();
        Guard.WriteResult(ok, reason, new { ticks = _tick });
        Main.instance.Exit();
    }
}
