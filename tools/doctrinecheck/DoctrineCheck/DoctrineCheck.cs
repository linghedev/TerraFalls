using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;

namespace DoctrineCheck;

// Isolated local QA probe strictly for 1.1.0 Legion Doctrines singleplayer verification.
// Enabled ONLY when DOCTRINE_JOB_DIR / DOCTRINE_RUN_DIR / DOCTRINE_KEY / DOCTRINE_MODE
// match a verified obj/doctrinecheck-* workspace and one-time ticket.
public sealed class DoctrineCheck : Mod { }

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

    public static object GetStaticMember(Type t, string name)
    {
        if (t == null) return null;
        var f = t.GetField(name, Any);
        if (f != null) return f.GetValue(null);
        var p = t.GetProperty(name, Any);
        if (p != null) return p.GetValue(null);
        return null;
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
    public static int NpcType(string name) => ModContent.Find<ModNPC>("Warhammer40kMod/" + name).Type;
    public static int BuffType(string name) => ModContent.Find<ModBuff>("Warhammer40kMod/" + name).Type;
    public static int ProjType(string name) => ModContent.Find<ModProjectile>("Warhammer40kMod/" + name).Type;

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
            string[] assigned = Array.Empty<string>();
            var profile = PlayerInput.CurrentProfile;
            if (profile?.InputModes != null
                && profile.InputModes.TryGetValue(InputMode.Keyboard, out var cfg)
                && cfg?.KeyStatus != null
                && cfg.KeyStatus.TryGetValue(full, out var assignedList)
                && assignedList != null)
            {
                assigned = assignedList.ToArray();
            }
            list.Add(new KeybindInfo { name = name, fullName = full, display = disp, keys = assigned });
        }
        return list;
    }
}

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string status { get; set; } // pass | fail | finding
    public string detail { get; set; }
}

public sealed class DoctrineGuard : ModSystem
{
    internal static DoctrineGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string Mode { get; private set; } // prep_players | main_zh | switch_beta | reload_alpha | codex_en | night_zh
    internal string ExpectedLang { get; private set; }
    internal string TargetPlayer { get; private set; }
    internal bool Active => JobDir != null;
    internal bool IsPrep => Mode == "prep_players";

    internal bool Done;
    internal string PendingStill;
    internal readonly List<string> Stills = new();
    internal readonly List<CheckEntry> Checks = new();
    private int _menuTicks;
    private bool _prepDone;
    private readonly List<double> _drawIntervals = new(90);
    private long _previousDraw;
    private bool _sampling;

    internal void StartArtSample()
    {
        _drawIntervals.Clear();
        _previousDraw = 0;
        _sampling = true;
    }

    internal void EndArtSample(string key)
    {
        _sampling = false;
        // The event is serialized synchronously, outside the sample window.
        Log("art_frames", new { key, intervalsMs = _drawIntervals });
    }

    public override void Load()
    {
        string job = Environment.GetEnvironmentVariable("DOCTRINE_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("DOCTRINE_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("DOCTRINE_KEY");
        string mode = Environment.GetEnvironmentVariable("DOCTRINE_MODE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(mode))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("doctrinecheck-", StringComparison.Ordinal) ||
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
        ExpectedLang = Environment.GetEnvironmentVariable("DOCTRINE_LANG") ?? "zh-Hans";
        TargetPlayer = Environment.GetEnvironmentVariable("DOCTRINE_PLAYER") ?? "BrotherAlpha";
        Instance = this;
        Directory.CreateDirectory(RunDir);
        Directory.CreateDirectory(Path.Combine(RunDir, "stills"));

        if (!Main.dedServ)
            Main.OnPostDraw += OnPostDraw;

        Log("load", new
        {
            mode = Mode,
            player = TargetPlayer,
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

    internal void RecordFinding(string id, string detail)
    {
        Checks.Add(new CheckEntry { id = id, status = "finding", detail = detail });
        Log("finding", new { id, detail });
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
        int findingCount = Checks.Count(c => c.status == "finding");
        bool finalPass = passed && failed == 0;
        var doc = new
        {
            mode = Mode,
            player = TargetPlayer,
            passed = finalPass,
            reason,
            summary = new { passed = passedCount, failed, findings = findingCount },
            checks = Checks,
            stills = Stills,
            extra
        };
        File.WriteAllText(
            Path.Combine(RunDir, "result.json"),
            JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
        );
        Log("result", new { passed = finalPass, reason, passedCount, failed, findingCount });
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

            DoctrineLab.Current?.OnMenuTick();

            // Keep isolated muted window ticking even when unfocused, without touching OS focus.
            if (!Main.gameMenu && !Main.instance.IsActive)
                typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance, true);

            if (_sampling)
            {
                var now = System.Diagnostics.Stopwatch.GetTimestamp();
                if (_previousDraw != 0 && !Main.gameMenu)
                    _drawIntervals.Add(1000d * (now - _previousDraw) / System.Diagnostics.Stopwatch.Frequency);
                // Don't charge the next frame for GPU readback and PNG encoding.
                _previousDraw = Main.gameMenu || PendingStill != null ? 0 : now;
            }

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
        foreach (string name in new[] { "BrotherAlpha", "BrotherBeta" })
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

public sealed class DoctrineCheckPlayerHooks : ModPlayer
{
    public override void SetControls()
    {
        DoctrineLab.Current?.ApplyControls(Player);
    }
}

public sealed class DoctrineCheckProjHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        DoctrineLab.Current?.OnProjSpawn(projectile);
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        DoctrineLab.Current?.OnProjHitNpc(projectile, target, hit, damageDone);
    }
}

public sealed class DoctrineCheckNpcHooks : GlobalNPC
{
    public override bool PreAI(NPC npc)
    {
        if (DoctrineLab.Current?.IsPinnedTarget(npc) == true)
        {
            npc.velocity = Vector2.Zero;
            return false;
        }
        return true;
    }

    public override void OnKill(NPC npc)
    {
        DoctrineLab.Current?.OnNpcKill(npc);
    }
}
