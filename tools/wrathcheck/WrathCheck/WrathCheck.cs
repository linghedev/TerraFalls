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

namespace WrathCheck;

// Isolated local QA diagnostic mod for Emperor's Wrath (1.1.0 / B).
// Strictly gated by WRATH_DIR + WRATH_KEY inside obj/wrathcheck-*.
// Never packaged with Warhammer40kMod and never touches user saves.
public sealed class WrathCheck : Mod { }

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

    public static object Call(object obj, string method, params object[] args)
    {
        if (obj == null) return null;
        var t = obj.GetType();
        var m = t.GetMethods(Any).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
        return m?.Invoke(obj, args);
    }

    public static Type FindWarhammerType(string typeName)
    {
        var mod = ModLoader.GetMod("Warhammer40kMod");
        return mod.GetType().Assembly.GetTypes().FirstOrDefault(t => t.Name == typeName);
    }

    public static object CallStatic(string typeName, string method, params object[] args)
    {
        var t = FindWarhammerType(typeName);
        if (t == null) return null;
        var m = t.GetMethods(Any).FirstOrDefault(x => x.IsStatic && x.Name == method && x.GetParameters().Length == args.Length);
        return m?.Invoke(null, args);
    }

    public static object GetStaticMember(string typeName, string memberName)
    {
        var t = FindWarhammerType(typeName);
        if (t == null) return null;
        var f = t.GetField(memberName, Any);
        if (f != null && f.IsStatic) return f.GetValue(null);
        var p = t.GetProperty(memberName, Any);
        if (p != null) return p.GetValue(null);
        return null;
    }

    public static List<ModPlayer> GetWarhammerModPlayers(Player player)
    {
        var list = new List<ModPlayer>();
        if (player == null) return list;
        foreach (var mp in player.ModPlayers)
        {
            if (mp.Mod?.Name == "Warhammer40kMod")
                list.Add(mp);
        }
        return list;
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

    public static ModPlayer GetModPlayerByName(Player player, string typeName)
    {
        if (player == null) return null;
        foreach (var mp in player.ModPlayers)
        {
            if (mp.Mod?.Name == "Warhammer40kMod" && mp.GetType().Name == typeName)
                return mp;
        }
        return null;
    }

    public static ModSystem GetModSystemByName(string typeName)
    {
        var mod = ModLoader.GetMod("Warhammer40kMod");
        return mod.GetContent<ModSystem>().FirstOrDefault(s => s.GetType().Name == typeName);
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

    public static bool TryBuffType(string name, out int type)
    {
        if (ModContent.TryFind<ModBuff>("Warhammer40kMod/" + name, out var buff))
        {
            type = buff.Type;
            return true;
        }
        type = 0;
        return false;
    }
}

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string status { get; set; } // "pass", "fail", "deferred_baseline"
    public string detail { get; set; }
}

public sealed class WrathGuard : ModSystem
{
    internal static WrathGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string Mode { get; private set; } // prep_players | single | duo_host | duo_p1 | duo_p2
    internal string ExpectedLang { get; private set; }
    internal bool Active => JobDir != null;
    internal bool IsPrep => Mode == "prep_players";
    internal bool IsSingle => Mode == "single";
    internal bool IsDuoHost => Mode == "duo_host";
    internal bool IsDuoP1 => Mode == "duo_p1";
    internal bool IsDuoP2 => Mode == "duo_p2";
    internal bool IsDuo => IsDuoHost || IsDuoP1 || IsDuoP2;

    internal bool Done;
    internal string PendingStill;
    internal readonly List<string> Stills = new();
    internal readonly List<CheckEntry> Checks = new();
    private int _menuTicks;
    private bool _prepDone;

    public override void Load()
    {
        string job = Environment.GetEnvironmentVariable("WRATH_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("WRATH_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("WRATH_KEY");
        string mode = Environment.GetEnvironmentVariable("WRATH_MODE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(mode))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("wrathcheck-", StringComparison.Ordinal) ||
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
        ExpectedLang = Environment.GetEnvironmentVariable("WRATH_LANG") ?? "zh-Hans";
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

    internal void RecordCheck(string id, bool ok, string detail)
    {
        string status = ok ? "pass" : "fail";
        Checks.Add(new CheckEntry { id = id, status = status, detail = detail });
        Log("check", new { id, status, detail });
    }

    internal void RecordDeferred(string id, string detail)
    {
        Checks.Add(new CheckEntry { id = id, status = "deferred_baseline", detail = detail });
        Log("check", new { id, status = "deferred_baseline", detail });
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
        int deferredCount = Checks.Count(c => c.status == "deferred_baseline");
        string modVer = ModLoader.GetMod("Warhammer40kMod").Version.ToString();
        bool disallowDeferred = !modVer.StartsWith("1.0.", StringComparison.Ordinal);
        bool finalPass = passed && failed == 0 && (!disallowDeferred || deferredCount == 0);
        var doc = new
        {
            mode = Mode,
            modVersion = modVer,
            passed = finalPass,
            reason = (disallowDeferred && deferredCount > 0) ? $"{reason} (deferred checks disallowed in {modVer})" : reason,
            summary = new { passed = passedCount, failed, deferred = deferredCount },
            checks = Checks,
            stills = Stills,
            extra
        };
        File.WriteAllText(
            Path.Combine(RunDir, "result.json"),
            JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
        );
        Log("result", new { passed = finalPass, reason, passedCount, failed, deferredCount });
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
                SingleLab.Current?.OnMenuTick();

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
