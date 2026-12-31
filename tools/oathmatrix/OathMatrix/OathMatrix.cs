using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;

namespace OathMatrix;

// Isolated singleplayer QA probe for Warhammer40kMod 1.2.0 Legion Oaths:
// - All 24 legions: >= 1 deny sample and >= 1 allow sample through real Oath judgment hooks
// - All 24 legion traits: follows selected legion (no stacking), Astartes & Terminator sets,
//   immediate invalidation on unequip/partial/Scout/mixed armor or switching legion
// - Dark Angels plasma heat overload threshold via WarhammerPlayer.AddPlasmaHeat
// - Anti-farm trial taint & TagCompound save/load round-trip
//
// Strictly gated by OATHMATRIX_JOB_DIR + OATHMATRIX_RUN_DIR + OATHMATRIX_KEY inside obj/oathmatrix-*.
// Never packaged with Warhammer40kMod and never touches user saves.
public sealed class OathMatrix : Mod { }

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

    public static object GetStaticMember(Type type, string name)
    {
        if (type == null) return null;
        var f = type.GetField(name, Any);
        if (f != null) return f.GetValue(null);
        var p = type.GetProperty(name, Any);
        if (p != null) return p.GetValue(null);
        return null;
    }

    public static object CallRequired(object obj, string method, params object[] args)
    {
        if (obj == null)
            throw new InvalidOperationException($"Reflect.CallRequired({method}): target object is null");
        var t = obj.GetType();
        var m = t.GetMethods(Any).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
        if (m == null)
            throw new MissingMethodException(t.FullName, $"{method}/{args.Length}");
        return m.Invoke(obj, args);
    }

    public static int ItemType(string name) => ModContent.Find<ModItem>("Warhammer40kMod/" + name).Type;
    public static int NpcType(string name) => ModContent.Find<ModNPC>("Warhammer40kMod/" + name).Type;
}

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string category { get; set; }
    public string scope { get; set; }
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

internal sealed class SampleOutcome
{
    public string scenario { get; set; }
    public int before { get; set; }
    public int after { get; set; }
    public int delta { get; set; }
    public int expectedDelta { get; set; }
    public bool passed { get; set; }
    public string detail { get; set; }
}

internal sealed class LegionJudgmentRecord
{
    public int id { get; set; }
    public string legion { get; set; }
    public int target { get; set; }
    public string scope { get; set; }
    public string logicOnlyNote { get; set; }
    public bool passed { get; set; }
    public SampleOutcome deny { get; set; }
    public SampleOutcome allow { get; set; }
    public SampleOutcome extra { get; set; }
}

internal sealed class LegionTraitRecord
{
    public int id { get; set; }
    public string legion { get; set; }
    public string scope { get; set; }
    public bool passed { get; set; }
    public bool isActiveBonus { get; set; }
    public int activeBonusCount { get; set; }
    public bool noStackLeak { get; set; }
    public string detail { get; set; }
}

public sealed class OathMatrixGuard : ModSystem
{
    internal static OathMatrixGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string Mode { get; private set; } // prep_players | matrix
    internal string ExpectedLang { get; private set; }
    internal bool Active => JobDir != null;
    internal bool IsPrep => Mode == "prep_players";
    internal bool IsMatrix => Mode == "matrix";

    internal bool Done;
    internal readonly List<CheckEntry> Checks = new();
    internal readonly List<PresetEntry> Presets = new();
    internal readonly List<LegionJudgmentRecord> LegionJudgments = new();
    internal readonly List<LegionTraitRecord> LegionTraits = new();
    private int _menuTicks;
    private bool _prepDone;

    public override void Load()
    {
        string job = Environment.GetEnvironmentVariable("OATHMATRIX_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("OATHMATRIX_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("OATHMATRIX_KEY");
        string mode = Environment.GetEnvironmentVariable("OATHMATRIX_MODE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(mode))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("oathmatrix-", StringComparison.Ordinal) ||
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
        ExpectedLang = Environment.GetEnvironmentVariable("OATHMATRIX_LANG") ?? "zh-Hans";
        Instance = this;
        Directory.CreateDirectory(RunDir);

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

    internal void RecordCheck(string id, string category, string scope, bool ok, string detail)
    {
        string status = ok ? "pass" : "fail";
        Checks.Add(new CheckEntry { id = id, category = category, scope = scope, status = status, detail = detail });
        Log("check", new { id, category, scope, status, detail });
    }

    internal void WriteResult(bool passed, string reason, object extra = null)
    {
        if (Done) return;
        Done = true;
        int failed = Checks.Count(c => c.status == "fail");
        int passedCount = Checks.Count(c => c.status == "pass");
        int judgmentPassed = LegionJudgments.Count(j => j.passed);
        int traitPassed = LegionTraits.Count(t => t.passed);
        string modVer = ModLoader.GetMod("Warhammer40kMod").Version.ToString();
        bool finalPass = passed && failed == 0 && passedCount > 0;
        var doc = new
        {
            mode = Mode,
            modVersion = modVer,
            passed = finalPass,
            reason,
            summary = new
            {
                passed = passedCount,
                failed,
                legionJudgmentsCovered = LegionJudgments.Count,
                legionJudgmentsPassed = judgmentPassed,
                legionTraitsCovered = LegionTraits.Count,
                legionTraitsPassed = traitPassed,
                presets = Presets.Count
            },
            scopeLegend = new
            {
                live_combat_hook = "Real spawned NPC/Projectile in world ticks triggering Terraria Projectile.Damage/OnKill/PostAI -> real OathPlayer/OathCombatNpc/OathProjectileTracker hooks (controlled arena target, not full organic combat).",
                controlled_state_plus_real_judgment = "Controlled player/NPC/time/heat/LoadData preconditions driving real Oath judgment, passive stat, or WarhammerPlayer.AddPlasmaHeat code (logic & hook verification, not full combat playthrough).",
                internal_api_reflection = "Invokes internal Crusade/DoctrineCombatNpc state methods via reflection before real OathSystem/OathCombatNpc hooks evaluate (logic verification, not full multi-wave playthrough)."
            },
            presets = Presets,
            legionJudgments = LegionJudgments,
            legionTraits = LegionTraits,
            checks = Checks,
            extra
        };
        File.WriteAllText(
            Path.Combine(RunDir, "result.json"),
            JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
        );
        Log("result", new { passed = finalPass, reason, passedCount, failed, judgmentPassed, traitPassed });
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
                        CreateLocalPlayer();
                    }
                }
                return;
            }

            if (IsMatrix)
                MatrixLab.Current?.OnMenuTick();

            // Keep isolated muted window ticking when unfocused without stealing OS focus.
            if (!Main.gameMenu && !Main.instance.IsActive)
                typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance, true);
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

        var player = new Player { name = "Vanguard", difficulty = 0 };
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

        string name = Path.GetFileName(file.Path);
        RecordCheck("fixture_player", "fixture", "live_combat_hook", !string.IsNullOrEmpty(name), "Created isolated player: " + name);
        WriteResult(true, "Isolated singleplayer character prepared", new { player = name });
        Main.instance.Exit();
    }
}
