using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;

namespace OathCheck;

// Isolated local QA diagnostic mod for Three Fronts B-enhancements:
// - Power Armor Counterplay (Evade, Wall Collision, Cooldown, Parry, Riposte, Whiff)
// - Legion Oaths (Progress, Completion, Rewards, Switching, Trial Anti-Farm, K Menu)
// - Three Fronts Trophies (VigilPrism, BroodMortar, OathGlaive LMB/RMB)
// - Optional 2-player dedicated server + 2-client sync verification
//
// Strictly gated by OATH_JOB_DIR + OATH_RUN_DIR + OATH_KEY inside obj/oathcheck-*.
// Never packaged with Warhammer40kMod and never touches user saves.
public sealed class OathCheck : Mod { }

internal static class Reflect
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

    public static T Get<T>(object obj, string name, T fallback = default)
    {
        var v = GetMember(obj, name);
        if (v is T typed) return typed;
        if (v == null) return fallback;
        try { return (T)Convert.ChangeType(v, typeof(T)); }
        catch { return fallback; }
    }

    public static object Call(object obj, string method, params object[] args)
    {
        if (obj == null) return null;
        var t = obj.GetType();
        var m = t.GetMethods(Any).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
        return m?.Invoke(obj, args);
    }

    public static ModSystem GetModSystemByName(string typeName)
    {
        var mod = ModLoader.GetMod("Warhammer40kMod");
        return mod.GetContent<ModSystem>().FirstOrDefault(s => s.GetType().Name == typeName);
    }

    public sealed class KeybindInfo
    {
        public string name { get; set; }
        public string fullName { get; set; }
        public string display { get; set; }
        public string[] keys { get; set; }
    }

    public static List<KeybindInfo> GetWarhammerKeybinds()
    {
        var list = new List<KeybindInfo>();
        var prop = typeof(KeybindLoader).GetProperty("Keybinds", Any);
        var field = typeof(KeybindLoader).GetField("modKeybinds", Any);
        object raw = prop?.GetValue(null) ?? field?.GetValue(null);
        IEnumerable<object> seq = null;
        if (raw is System.Collections.IDictionary dict)
            seq = dict.Values.Cast<object>();
        else if (raw is System.Collections.IEnumerable en)
            seq = en.Cast<object>();
        if (seq == null) return list;

        foreach (var obj in seq)
        {
            if (obj is not ModKeybind kb) continue;
            var mod = GetMember(kb, "Mod") as Mod;
            string full = GetMember(kb, "FullName")?.ToString() ?? "";
            if (mod?.Name != "Warhammer40kMod" && !full.StartsWith("Warhammer40kMod/", StringComparison.Ordinal))
                continue;
            string name = GetMember(kb, "Name")?.ToString() ?? full;
            string disp = kb.DisplayName?.Value ?? "";
            var assigned = kb.GetAssignedKeys()?.ToArray() ?? Array.Empty<string>();
            list.Add(new KeybindInfo { name = name, fullName = full, display = disp, keys = assigned });
        }
        return list;
    }

    public static int ItemType(string name) => ModContent.Find<ModItem>("Warhammer40kMod/" + name).Type;

    public static bool TryItemType(string name, out int type)
    {
        if (ModContent.TryFind<ModItem>("Warhammer40kMod/" + name, out var item))
        {
            type = item.Type;
            return true;
        }
        type = 0;
        return false;
    }

    public static int NpcType(string name) => ModContent.Find<ModNPC>("Warhammer40kMod/" + name).Type;
    public static int BuffType(string name) => ModContent.Find<ModBuff>("Warhammer40kMod/" + name).Type;
}

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string status { get; set; } // "pass" | "fail"
    public string detail { get; set; }
}

internal sealed class PresetEntry
{
    public string id { get; set; }
    public string scope { get; set; }
    public string description { get; set; }
    public object details { get; set; }
}

public sealed class OathGuard : ModSystem
{
    internal static OathGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string Mode { get; private set; } // prep_players | single | single_reload | duo_host | duo_p1 | duo_p2
    internal string ExpectedLang { get; private set; }
    internal bool Active => JobDir != null;
    internal bool IsPrep => Mode == "prep_players";
    internal bool IsSingle => Mode is "single" or "single_reload";
    internal bool IsDuoHost => Mode == "duo_host";
    internal bool IsDuoP1 => Mode == "duo_p1";
    internal bool IsDuoP2 => Mode == "duo_p2";
    internal bool IsDuo => IsDuoHost || IsDuoP1 || IsDuoP2;

    internal bool Done;
    internal string PendingStill;
    internal readonly List<string> Stills = new();
    internal readonly List<CheckEntry> Checks = new();
    internal readonly List<PresetEntry> Presets = new();
    private int _menuTicks;
    private bool _prepDone;

    public override void Load()
    {
        string job = Environment.GetEnvironmentVariable("OATH_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("OATH_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("OATH_KEY");
        string mode = Environment.GetEnvironmentVariable("OATH_MODE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(mode))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("oathcheck-", StringComparison.Ordinal) ||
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
        ExpectedLang = Environment.GetEnvironmentVariable("OATH_LANG") ?? "zh-Hans";
        Instance = this;
        Directory.CreateDirectory(RunDir);
        Directory.CreateDirectory(Path.Combine(RunDir, "stills"));

        if (!Main.dedServ)
            Main.OnPostDraw += OnPostDraw;

        Log("load", new
        {
            mode = Mode,
            netMode = Main.netMode,
            dedServ = Main.dedServ,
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

    internal void RecordPreset(string id, string description, object details = null)
    {
        var entry = new PresetEntry
        {
            id = id,
            scope = "isolated_test_save_only",
            description = description,
            details = details
        };
        Presets.Add(entry);
        Log("preset", entry);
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
        string modVer = ModLoader.GetMod("Warhammer40kMod").Version.ToString();
        bool finalPass = passed && failed == 0 && passedCount > 0;
        var doc = new
        {
            mode = Mode,
            modVersion = modVer,
            passed = finalPass,
            reason,
            summary = new { passed = passedCount, failed, presets = Presets.Count, stills = Stills.Count },
            presets = Presets,
            checks = Checks,
            stills = Stills,
            extra
        };
        File.WriteAllText(
            Path.Combine(RunDir, "result.json"),
            JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
        );
        Log("result", new { passed = finalPass, reason, passedCount, failed, presets = Presets.Count });
    }

    private void OnPostDraw(GameTime gameTime)
    {
        if (!Active || Done) return;
        try
        {
            if (IsPrep)
            {
                if (Main.gameMenu && !_prepDone)
                {
                    if (++_menuTicks >= 8 && Main.menuMode == 0)
                    {
                        _prepDone = true;
                        CreateLocalPlayers();
                    }
                }
                return;
            }

            if (IsSingle)
                SingleOathLab.Current?.OnMenuTick();

            // Keep isolated test window ticking when unfocused without stealing OS focus.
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

    private void CreateLocalPlayers()
    {
        if (Terraria.Social.SocialAPI.Cloud?.EnabledByDefault == true)
            throw new InvalidOperationException("Cloud saving must be disabled in isolated fixture");

        var created = new List<string>();
        foreach (string name in new[] { "Vanguard", "VanguardB" })
        {
            var player = new Player { name = name, difficulty = 0 };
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
            created.Add(Path.GetFileName(file.Path));
        }

        RecordCheck("fixture_players", created.Count == 2, "Created isolated players: " + string.Join(", ", created));
        WriteResult(true, "Isolated local characters prepared", new { players = created });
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
