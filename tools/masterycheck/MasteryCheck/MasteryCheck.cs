using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;

namespace MasteryCheck;

// Isolated local QA probe for multiplayer mastery persistence, cooldown/selection recovery,
// and real client disconnect/reconnect verification.
// Strictly gated by MASTERY_JOB_DIR (obj/masterycheck-*) + 40-hex MASTERY_KEY ticket.
public sealed class MasteryCheck : Mod { }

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

    public static int ItemType(string name) => ModContent.Find<ModItem>("Warhammer40kMod/" + name).Type;
    public static int NpcType(string name) => ModContent.Find<ModNPC>("Warhammer40kMod/" + name).Type;

    public static GlobalNPC GetWarhammerGlobalNpc(NPC npc, string typeName)
    {
        if (npc == null) return null;
        var t = FindWarhammerType(typeName);
        if (t == null) return null;
        foreach (var g in npc.Globals)
        {
            if (g.GetType() == t)
                return g;
        }
        return null;
    }
}

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string status { get; set; } // "pass" | "fail"
    public string detail { get; set; }
}

internal sealed class DoctrineSnap
{
    public string playerName { get; set; }
    public int whoAmI { get; set; }
    public int selectedLegion { get; set; }
    public string selectedName { get; set; }
    public uint unlockedMask { get; set; }
    public int unlockedCount { get; set; }
    public int cooldownTicks { get; set; }
    public int activeTicks { get; set; }
    public bool debugUnlockAll { get; set; }
    public int[] masteryXp { get; set; }
    public int totalXp { get; set; }
    public int selectedXp { get; set; }
    public int selectedRank { get; set; }

    public static DoctrineSnap Capture(Player p)
    {
        var dp = p.GetModPlayer<DoctrinePlayer>();
        var xp = new int[LegionCatalog.Count];
        int total = 0;
        for (int i = 0; i < LegionCatalog.Count; i++)
        {
            xp[i] = dp.GetXp((LegionId)i);
            total += xp[i];
        }
        return new DoctrineSnap
        {
            playerName = p.name,
            whoAmI = p.whoAmI,
            selectedLegion = (int)dp.SelectedLegion,
            selectedName = dp.SelectedLegion.ToString(),
            unlockedMask = dp.UnlockedMask,
            unlockedCount = dp.CountUnlocked(),
            cooldownTicks = dp.CooldownTicks,
            activeTicks = Reflect.Get<int>(dp, "ActiveTicks"),
            debugUnlockAll = Reflect.Get<bool>(dp, "DebugUnlockAll"),
            masteryXp = xp,
            totalXp = total,
            selectedXp = dp.GetXp(dp.SelectedLegion),
            selectedRank = dp.GetRank(dp.SelectedLegion)
        };
    }
}

internal static class SyncBus
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string PathFor(string name)
        => Path.Combine(MasteryGuard.Instance.SyncDir, name + ".json");

    public static bool Exists(string name) => File.Exists(PathFor(name));

    public static void Write(string name, object payload)
    {
        string path = PathFor(name);
        string tmp = path + ".tmp." + Environment.ProcessId;
        File.WriteAllText(tmp, JsonSerializer.Serialize(payload, JsonOpts) + "\n");
        File.Move(tmp, path, overwrite: true);
    }

    public static bool TryRead<T>(string name, out T value)
    {
        value = default;
        string path = PathFor(name);
        if (!File.Exists(path)) return false;
        try
        {
            value = JsonSerializer.Deserialize<T>(File.ReadAllText(path));
            return value != null;
        }
        catch
        {
            return false;
        }
    }

    public static string Sha256File(string path)
    {
        if (!File.Exists(path)) return null;
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
    }
}

public sealed class MasteryGuard : ModSystem
{
    internal static MasteryGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string SyncDir { get; private set; }
    internal string Role { get; private set; } // host_a | host_b | p1_phase1_2 | p2_phase1 | p1_phase3 | p1_phase4 | p2_phase4
    internal int ServerPort { get; private set; }
    internal string ExpectedLang { get; private set; }

    internal bool Active => JobDir != null;
    internal bool IsHost => Role is "host_a" or "host_b";
    internal bool IsHostA => Role == "host_a";
    internal bool IsHostB => Role == "host_b";
    internal bool IsClient => Active && !IsHost;

    internal bool Done;
    internal readonly List<CheckEntry> Checks = new();

    public override void Load()
    {
        string job = Environment.GetEnvironmentVariable("MASTERY_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("MASTERY_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("MASTERY_KEY");
        string role = Environment.GetEnvironmentVariable("MASTERY_ROLE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(role))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("masterycheck-", StringComparison.Ordinal) ||
            jobInfo.Parent?.Name != "obj" ||
            jobInfo.LinkTarget != null)
            return;

        var saveInfo = new DirectoryInfo(Main.SavePath);
        if (saveInfo.LinkTarget != null) return;
        string fullJob = Path.GetFullPath(jobInfo.FullName);
        string fullRun = Path.GetFullPath(run);
        string fullSave = Path.GetFullPath(Main.SavePath);
        if (!fullRun.StartsWith(fullJob + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return;
        if (!fullSave.StartsWith(fullJob + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return;

        string ticketPath = Path.Combine(fullJob, "ticket");
        if (!File.Exists(ticketPath) || File.ReadAllText(ticketPath).Trim() != key) return;

        JobDir = fullJob;
        RunDir = fullRun;
        SyncDir = Path.Combine(fullJob, "sync");
        Role = role;
        ExpectedLang = Environment.GetEnvironmentVariable("MASTERY_LANG") ?? "zh-Hans";
        int.TryParse(Environment.GetEnvironmentVariable("MASTERY_PORT"), out int port);
        ServerPort = port;
        Instance = this;

        Directory.CreateDirectory(RunDir);
        Directory.CreateDirectory(SyncDir);

        if (!Main.dedServ)
            Main.OnPostDraw += OnPostDraw;

        Log("load", new
        {
            role = Role,
            port = ServerPort,
            netMode = Main.netMode,
            dedServ = Main.dedServ,
            lang = ExpectedLang,
            savePath = fullSave,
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
            role = Role,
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

    internal void WriteResult(bool passed, string reason, object extra = null)
    {
        if (Done) return;
        Done = true;
        int failed = Checks.Count(c => c.status == "fail");
        int passedCount = Checks.Count(c => c.status == "pass");
        bool finalPass = passed && failed == 0;
        var doc = new
        {
            role = Role,
            modVersion = ModLoader.GetMod("Warhammer40kMod").Version.ToString(),
            passed = finalPass,
            reason,
            summary = new { passed = passedCount, failed },
            checks = Checks,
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
            // Keep isolated test window ticking when unfocused without stealing OS focus.
            if (!Main.instance.IsActive)
                typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance, true);

            if (IsClient)
                ClientLab.Current?.OnPostDrawTick();
        }
        catch (Exception ex)
        {
            WriteResult(false, "OnPostDraw exception: " + ex);
            if (!Main.dedServ) Main.instance.Exit();
        }
    }
}
