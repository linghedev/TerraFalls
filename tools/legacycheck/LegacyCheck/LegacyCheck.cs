using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;
using Vector2 = Microsoft.Xna.Framework.Vector2;

namespace LegacyCheck;

// Isolated local QA probe strictly for 1.0.0 -> current singleplayer forward-compatibility verification.
// Enabled ONLY when LEGACYCHECK_JOB_DIR / LEGACYCHECK_RUN_DIR / LEGACYCHECK_KEY / LEGACYCHECK_MODE
// match a verified obj/legacycheck-* workspace and one-time ticket.
// NEVER fakes progress, NEVER mutates unlocks/mastery/cooldowns via reflection or debug APIs,
// NEVER tampers with legacy saves or world tiles.
public sealed class LegacyCheck : Mod { }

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

    public static ModSystem GetModSystemByName(string typeName)
    {
        var mod = ModLoader.GetMod("Warhammer40kMod");
        return mod.GetContent<ModSystem>().FirstOrDefault(s => s.GetType().Name == typeName);
    }

    public static int NpcType(string name) => ModContent.Find<ModNPC>("Warhammer40kMod/" + name).Type;
}

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string status { get; set; } // pass | fail
    public string detail { get; set; }
}

internal sealed class ItemSnapshot
{
    public string container { get; set; }
    public int slot { get; set; }
    public int type { get; set; }
    public string mod { get; set; }
    public string name { get; set; }
    public int stack { get; set; }
    public int prefix { get; set; }
    public bool unloaded { get; set; }
}

internal sealed class PreSaveSnapshot
{
    public string playerName { get; set; }
    public string worldName { get; set; }
    public string suitName { get; set; }
    public int defended { get; set; }
    public int defeated { get; set; }
    public bool complete { get; set; }
    public int wonCount { get; set; }
    public string selectedLegion { get; set; }
    public int selectedLegionId { get; set; }
    public uint unlockedMask { get; set; }
    public int unlockedCount { get; set; }
    public int cooldownTicks { get; set; }
    public int maxCooldownTicks { get; set; }
    public int selectedRank { get; set; }
    public int selectedXp { get; set; }
    public int[] xpByLegion { get; set; }
    public List<ItemSnapshot> items { get; set; }
    public List<string> modItemSummary { get; set; }
}

public sealed class LegacyGuard : ModSystem
{
    internal static LegacyGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string Mode { get; private set; } // legacy_fort | reload_fort | fresh_world | reload_fresh_rank3
    internal string ExpectedLang { get; private set; }
    internal string TargetPlayer { get; private set; }
    internal string TargetWorld { get; private set; }
    internal bool Active => JobDir != null;

    internal bool Done;
    internal string PendingStill;
    internal readonly List<string> Stills = new();
    internal readonly List<CheckEntry> Checks = new();

    public override void Load()
    {
        string job = Environment.GetEnvironmentVariable("LEGACYCHECK_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("LEGACYCHECK_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("LEGACYCHECK_KEY");
        string mode = Environment.GetEnvironmentVariable("LEGACYCHECK_MODE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(mode))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("legacycheck-", StringComparison.Ordinal) ||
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
        ExpectedLang = Environment.GetEnvironmentVariable("LEGACYCHECK_LANG") ?? "zh-Hans";
        TargetPlayer = Environment.GetEnvironmentVariable("LEGACYCHECK_PLAYER") ?? "Ember";
        TargetWorld = Environment.GetEnvironmentVariable("LEGACYCHECK_WORLD") ?? "Fort";
        Instance = this;
        Directory.CreateDirectory(RunDir);
        Directory.CreateDirectory(Path.Combine(RunDir, "stills"));

        if (!Main.dedServ)
            Main.OnPostDraw += OnPostDraw;

        Log("load", new
        {
            mode = Mode,
            player = TargetPlayer,
            world = TargetWorld,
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
            player = TargetPlayer,
            world = TargetWorld,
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
            LegacySuite.Current?.OnMenuTick();

            // Keep isolated muted window ticking even when unfocused, without touching OS focus.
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

public sealed class LegacySuite : ModSystem
{
    // Chosen non-initial chapter: BlackLegion (ID 21, FourBossesOrComplete)
    // Proves highest-tier endgame campaign completion unlocked naturally with zero debug/trial.
    private const LegionId TargetNonStarter = LegionId.BlackLegion;
    // Expected BlackLegion cooldowns with Terminator armor (base 720 * 0.92 * rankMult):
    // Rank I: Round(720 * 0.92 * 1.00) = 662
    // Rank II: Round(720 * 0.92 * 0.92) = 609
    // Rank III: Round(720 * 0.92 * 0.84) = 556
    private const int ExpectedRank1Cd = 662;
    private const int ExpectedRank2Cd = 609;
    private const int ExpectedRank3Cd = 556;
    private const int ExpectedRank1Talons = 5;
    private const int ExpectedRank2Talons = 5;
    private const int ExpectedRank3Talons = 7;

    internal static LegacySuite Current;
    private static LegacyGuard Guard => LegacyGuard.Instance;
    private static Player Pilot => Main.LocalPlayer;
    private static DoctrinePlayer Dp => Pilot.GetModPlayer<DoctrinePlayer>();
    private static PowerArmor Pa => Pilot.GetModPlayer<PowerArmor>();

    private bool _selected, _entered, _savingAndQuitting;
    private int _menuTicks, _tick;
    private string _phase = "init";
    private int _phaseTick;

    private int _currentWaveId;
    private readonly List<string> _doctrineProjs = new();
    private int _talonProjsSpawned;
    private int _zoneProjsSpawned;
    private int _shockProjsSpawned;
    private int _projHits;
    private int _projDamage;
    private int _talonHits;
    private int _talonDamage;
    private int _zoneHits;
    private int _shockHits;
    private int _targetKills;
    private Vector2 _combatAim;
    private bool _castOk;
    private int _castInitCd;
    private int _castMaxCd;
    private int _castRankAtCast;
    private int _xpBeforeCombat;
    private int _cdOnReload;
    private bool _castBlockedOnReload;
    private PreSaveSnapshot _preSave;
    private string _initialSuitName;

    // Multi-wave mastery progression telemetry in fresh_world
    private int _rank1ObservedCd;
    private int _rank1ObservedTalons;
    private int _rank1ObservedDmg;
    private int _rank2PushAttempts;
    private int _rank2TotalKills;
    private int _rank2TotalHits;
    private int _rank2XpReached;
    private int _rank2ObservedCd;
    private int _rank2ObservedMaxCd;
    private int _rank2ObservedTalons;
    private int _rank2ObservedHits;
    private int _rank2ObservedDmg;
    private int _rank2ObservedTalonHits;
    private int _rank2ObservedTalonDmg;
    private bool _rank2VerifyRecorded;
    private int _rank3PushAttempts;
    private int _rank3TotalKills;
    private int _rank3TotalHits;
    private int _rank3XpReached;
    private int _rank3ObservedCd;
    private int _rank3ObservedMaxCd;
    private int _rank3ObservedTalons;
    private int _rank3ObservedHits;
    private int _rank3ObservedDmg;
    private int _rank3ObservedTalonHits;
    private int _rank3ObservedTalonDmg;
    private int _rank3ObservedKills;

    internal bool Running => Guard?.Active == true && _entered && !_savingAndQuitting && !Main.gameMenu && !Guard.Done &&
                             Main.netMode == NetmodeID.SinglePlayer && Main.LocalPlayer.active;

    public override void Load() => Current = this;
    public override void Unload() => Current = null;

    internal void OnMenuTick()
    {
        if (_selected || !Main.gameMenu || Guard == null) return;
        if (++_menuTicks >= 8 && Main.menuMode == 0)
        {
            _selected = true;
            string plrPath = Path.Combine(Main.SavePath, "Players", Guard.TargetPlayer + ".plr");
            string wldPath = Path.Combine(Main.SavePath, "Worlds", Guard.TargetWorld + ".wld");
            if (!File.Exists(plrPath)) throw new FileNotFoundException("Missing isolated player", plrPath);
            if (!File.Exists(wldPath)) throw new FileNotFoundException("Missing isolated world", wldPath);
            var pf = Player.GetFileData(plrPath, false);
            if (pf == null || pf.IsCloudSave) throw new InvalidOperationException("Invalid isolated player file");
            pf.SetAsActive();
            var wf = WorldFile.GetAllMetadata(wldPath, false);
            if (wf == null || wf.IsCloudSave)
                throw new InvalidOperationException("Invalid isolated world file");
            wf.SetAsActive();
            Guard.Log("launch", new { mode = Guard.Mode, player = pf.Name, world = wf.Name });
            Main.menuMode = 10;
            WorldGen.playWorld();
        }
    }

    public override void OnWorldLoad()
    {
        if (Guard?.Active != true || Main.netMode != NetmodeID.SinglePlayer) return;
        Main.autoSave = false;
        _entered = true;
        _tick = 0;
        _phase = "audit";
        _phaseTick = 0;
        Guard.Log("world_loaded", new
        {
            mode = Guard.Mode,
            player = Pilot.name,
            world = Main.worldName,
            lang = Language.ActiveCulture.Name,
            spawnTileX = Main.spawnTileX,
            spawnTileY = Main.spawnTileY,
            playerPos = new { x = Pilot.Center.X, y = Pilot.Center.Y }
        });
    }

    private void SetPhase(string next)
    {
        _phase = next;
        _phaseTick = 0;
        Guard.Log("phase", new { next });
    }

    public override void PostUpdateEverything()
    {
        if (!Running) return;
        _tick++;
        _phaseTick++;

        try
        {
            switch (Guard.Mode)
            {
                case "legacy_fort":
                    TickLegacyFort();
                    break;
                case "reload_fort":
                    TickReloadFort();
                    break;
                case "fresh_world":
                    TickFreshWorld();
                    break;
                case "reload_fresh_rank3":
                    TickReloadFreshRank3();
                    break;
                default:
                    Guard.WriteResult(false, "Unknown mode: " + Guard.Mode);
                    Main.instance.Exit();
                    break;
            }
        }
        catch (Exception ex)
        {
            Guard.RecordCheck("unhandled_exception", false, ex.ToString());
            Guard.WriteResult(false, "Suite exception: " + ex.Message);
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // Helpers: Equipment / World / Doctrine Inspection (Read-only!)
    // =========================================================================

    private static bool IsUnloadedItem(Item item)
    {
        if (item == null || item.IsAir) return false;
        return item.ModItem?.Mod?.Name == "ModLoader" &&
               item.ModItem.Name.Contains("Unloaded", StringComparison.Ordinal);
    }

    private static List<ItemSnapshot> CapturePlayerItems(Player p)
    {
        var list = new List<ItemSnapshot>();
        void Scan(string container, Item[] arr)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                Item it = arr[i];
                if (it == null || it.IsAir) continue;
                list.Add(new ItemSnapshot
                {
                    container = container,
                    slot = i,
                    type = it.type,
                    mod = it.ModItem?.Mod?.Name ?? "Terraria",
                    name = it.ModItem?.Name ?? ItemID.Search.GetName(it.type),
                    stack = it.stack,
                    prefix = it.prefix,
                    unloaded = IsUnloadedItem(it)
                });
            }
        }

        Scan("armor", p.armor);
        Scan("inventory", p.inventory);
        Scan("dye", p.dye);
        Scan("miscEquips", p.miscEquips);
        Scan("miscDyes", p.miscDyes);
        Scan("bank", p.bank?.item);
        Scan("bank2", p.bank2?.item);
        Scan("bank3", p.bank3?.item);
        Scan("bank4", p.bank4?.item);
        if (p.trashItem != null && !p.trashItem.IsAir)
            Scan("trash", new[] { p.trashItem });

        return list;
    }

    private static (int unloadedTiles, int unloadedWalls, int unloadedChestItems, int modTilesFound, int modChestItemsFound) AuditWorldUnloaded()
    {
        int unloadedTiles = 0, unloadedWalls = 0, modTilesFound = 0;
        for (int x = 0; x < Main.maxTilesX; x++)
        {
            for (int y = 0; y < Main.maxTilesY; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile && t.TileType >= TileID.Count)
                {
                    var mt = TileLoader.GetTile(t.TileType);
                    if (mt?.Mod?.Name == "ModLoader" && mt.Name.Contains("Unloaded", StringComparison.Ordinal))
                        unloadedTiles++;
                    else if (mt?.Mod?.Name == "Warhammer40kMod")
                        modTilesFound++;
                }
                if (t.WallType >= WallID.Count)
                {
                    var mw = WallLoader.GetWall(t.WallType);
                    if (mw?.Mod?.Name == "ModLoader" && mw.Name.Contains("Unloaded", StringComparison.Ordinal))
                        unloadedWalls++;
                }
            }
        }

        int unloadedChestItems = 0, modChestItemsFound = 0;
        for (int c = 0; c < Main.maxChests; c++)
        {
            Chest ch = Main.chest[c];
            if (ch?.item == null) continue;
            for (int i = 0; i < ch.item.Length; i++)
            {
                Item it = ch.item[i];
                if (it == null || it.IsAir) continue;
                if (IsUnloadedItem(it)) unloadedChestItems++;
                else if (it.ModItem?.Mod?.Name == "Warhammer40kMod") modChestItemsFound++;
            }
        }
        return (unloadedTiles, unloadedWalls, unloadedChestItems, modTilesFound, modChestItemsFound);
    }

    private static string DetectSuitName()
    {
        if (Pa.IsTerminator) return "Terminator";
        if (Pa.IsAstartes) return "Astartes";
        if (Dp.IsTerminator) return "Terminator";
        if (Dp.HasPowerArmor) return "Astartes";
        return "None";
    }

    private static int[] SnapshotXp(DoctrinePlayer dp)
    {
        var xp = new int[LegionCatalog.Count];
        for (int i = 0; i < LegionCatalog.Count; i++)
            xp[i] = dp.GetXp((LegionId)i);
        return xp;
    }

    private static bool IsDebugUnlockOn(DoctrinePlayer dp) => Reflect.Get<bool>(dp, "DebugUnlockAll");

    private static int GetProvingGroundTrial()
    {
        var pg = Reflect.GetModSystemByName("ProvingGround");
        return Reflect.Get<int>(pg, "Trial", 0);
    }

    private static (bool match, string diffSummary) CompareItems(List<ItemSnapshot> expected, List<ItemSnapshot> actual)
    {
        if (expected == null || actual == null) return (false, "null item list");
        var expMap = expected.ToDictionary(i => $"{i.container}[{i.slot}]");
        var actMap = actual.ToDictionary(i => $"{i.container}[{i.slot}]");
        var diffs = new List<string>();
        foreach (var kv in expMap)
        {
            if (!actMap.TryGetValue(kv.Key, out var a))
            {
                diffs.Add($"missing {kv.Key}:{kv.Value.mod}/{kv.Value.name}x{kv.Value.stack}");
                continue;
            }
            var e = kv.Value;
            if (e.mod != a.mod || e.name != a.name || e.stack != a.stack || e.prefix != a.prefix)
                diffs.Add($"changed {kv.Key}: {e.mod}/{e.name}x{e.stack}(p{e.prefix}) -> {a.mod}/{a.name}x{a.stack}(p{a.prefix})");
        }
        foreach (var kv in actMap)
        {
            if (!expMap.ContainsKey(kv.Key))
                diffs.Add($"added {kv.Key}:{kv.Value.mod}/{kv.Value.name}x{kv.Value.stack}");
        }
        return (diffs.Count == 0, diffs.Count == 0 ? $"exact_match({actual.Count} items)" : string.Join("; ", diffs.Take(8)));
    }

    private Vector2 FindOpenCombatPoint()
    {
        // Search around player without altering a single tile in the legacy world.
        float[] dxList = { 180f, -180f, 150f, -150f, 220f, -220f, 120f, -120f };
        float[] dyList = { -16f, -48f, -80f, -112f, 16f };
        foreach (float dy in dyList)
        {
            foreach (float dx in dxList)
            {
                Vector2 candidate = Pilot.Center + new Vector2(dx, dy);
                if (!WorldGen.InWorld((int)(candidate.X / 16f), (int)(candidate.Y / 16f), 20))
                    continue;
                Vector2 topLeft = candidate - new Vector2(18f, 28f);
                if (Collision.SolidCollision(topLeft, 36, 56))
                    continue;
                if (Collision.CanHitLine(Pilot.Center, 4, 4, candidate, 4, 4))
                    return candidate;
            }
        }
        return Pilot.Center + new Vector2(Pilot.direction * 160f, -32f);
    }

    private Vector2 FindOpenClusterPoint()
    {
        // Prefer an open aerial pocket (96x96 clear box) so multi-enemy waves and all 5/7 talons
        // plus the implosion shockwave have unobstructed line-of-sight without altering terrain.
        float[] dxList = { 190f, -190f, 165f, -165f, 230f, -230f, 140f, -140f };
        float[] dyList = { -64f, -96f, -128f, -40f, -160f };
        foreach (float dy in dyList)
        {
            foreach (float dx in dxList)
            {
                Vector2 candidate = Pilot.Center + new Vector2(dx, dy);
                if (!WorldGen.InWorld((int)(candidate.X / 16f), (int)(candidate.Y / 16f), 24))
                    continue;
                Vector2 boxTopLeft = candidate - new Vector2(48f, 48f);
                if (Collision.SolidCollision(boxTopLeft, 96, 96))
                    continue;
                if (Collision.CanHitLine(Pilot.Center, 4, 4, candidate, 4, 4))
                    return candidate;
            }
        }
        return FindOpenCombatPoint();
    }

    private void ClearNearbyAmbientHostiles()
    {
        foreach (var n in Main.ActiveNPCs)
        {
            if (n.townNPC || n.friendly || IsPinnedTarget(n)) continue;
            if (Vector2.Distance(n.Center, Pilot.Center) < 1000f)
                n.active = false;
        }
    }

    private void ClearCombatAreaDrops(Vector2 center, float radius = 320f)
    {
        float rSq = radius * radius;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it != null && it.active && Vector2.DistanceSquared(it.Center, center) <= rSq)
            {
                it.TurnToAir();
                it.active = false;
            }
        }
    }

    private void ResetWaveTelemetry()
    {
        _doctrineProjs.Clear();
        _talonProjsSpawned = 0;
        _zoneProjsSpawned = 0;
        _shockProjsSpawned = 0;
        _projHits = 0;
        _projDamage = 0;
        _talonHits = 0;
        _talonDamage = 0;
        _zoneHits = 0;
        _shockHits = 0;
        _targetKills = 0;
        _castOk = false;
        _castInitCd = 0;
        _castMaxCd = 0;
        _castRankAtCast = 0;
    }

    private void BeginNewWave()
    {
        DespawnSpawnedTargets();
        ClearCombatAreaDrops(_combatAim);
        _currentWaveId++;
        ResetWaveTelemetry();
    }

    private NPC SpawnRealCombatTarget(Vector2 center, int hp, string npcName = "PlagueMarine")
    {
        int type = Reflect.NpcType(npcName);
        int slot = NPC.NewNPC(new EntitySource_SpawnNPC(), (int)center.X, (int)center.Y, type);
        if (slot >= Main.maxNPCs) throw new InvalidOperationException("No NPC slot available");
        var n = Main.npc[slot];
        n.Center = center;
        n.life = n.lifeMax = hp;
        n.damage = n.defDamage = 0;
        n.knockBackResist = 0f;
        n.velocity = Vector2.Zero;
        n.direction = n.spriteDirection = center.X >= Pilot.Center.X ? -1 : 1;
        n.SpawnedFromStatue = false;
        if (n.TryGetGlobalNPC<LegacyCheckNpcHooks>(out var hook))
            hook.SpawnWaveId = _currentWaveId;
        return n;
    }

    private void SpawnTargetCluster(Vector2 center, int killableCount, int killableHp, int durableHp = 0, string npcName = "PlagueMarine")
    {
        // Place optional durable target at exact center so all 5/7 converging talons pass straight through it.
        if (durableHp > 0)
            SpawnRealCombatTarget(center, durableHp, npcName);

        for (int i = 0; i < killableCount; i++)
        {
            Vector2 pos = center;
            if (killableCount > 1)
            {
                float ring = i < 8 ? 16f : 28f;
                float angle = MathHelper.TwoPi * (i % 8) / 8f + (i / 8) * 0.35f;
                Vector2 candidate = center + angle.ToRotationVector2() * ring;
                if (WorldGen.InWorld((int)(candidate.X / 16f), (int)(candidate.Y / 16f), 20)
                    && !Collision.SolidCollision(candidate - new Vector2(21f, 26f), 42, 52)
                    && Collision.CanHitLine(center, 2, 2, candidate, 2, 2))
                {
                    pos = candidate;
                }
            }
            SpawnRealCombatTarget(pos, killableHp, npcName);
        }
    }

    private void DespawnSpawnedTargets()
    {
        foreach (var n in Main.ActiveNPCs)
        {
            if (n.TryGetGlobalNPC<LegacyCheckNpcHooks>(out var hook) && hook.SpawnWaveId != 0)
            {
                hook.SpawnWaveId = 0;
                n.life = 0;
                n.active = false;
            }
        }
    }

    private bool CastBlackLegionNow()
    {
        _castRankAtCast = Dp.GetRank(TargetNonStarter);
        _castMaxCd = Dp.MaxCooldownForCurrent;
        _castOk = Dp.RequestCastArt(_combatAim);
        _castInitCd = Dp.CooldownTicks;
        Guard.Log("cast_attempt", new
        {
            phase = _phase,
            waveId = _currentWaveId,
            legion = Dp.SelectedLegion.ToString(),
            suit = DetectSuitName(),
            rankAtCast = _castRankAtCast,
            xpAtCast = Dp.GetXp(TargetNonStarter),
            castOk = _castOk,
            initCd = _castInitCd,
            maxCd = _castMaxCd,
            talonsSpawned = _talonProjsSpawned,
            aim = new { x = _combatAim.X, y = _combatAim.Y },
            player = new { x = Pilot.Center.X, y = Pilot.Center.Y }
        });
        return _castOk;
    }

    // =========================================================================
    // MODE 1: legacy_fort (First load of 1.0.0 Ember + Fort -> Combat -> Normal Save)
    // =========================================================================
    private void TickLegacyFort()
    {
        if (_phase == "audit" && _phaseTick == 35)
        {
            ClearNearbyAmbientHostiles();

            // 1. Campaign 3 defenses + 6 bosses = 9/9 preserved
            var crusade = Crusade.World;
            int frontsWon = BitOperations.PopCount((uint)crusade.Defended);
            int bossesWon = BitOperations.PopCount((uint)crusade.Defeated);
            int totalWon = frontsWon + bossesWon;
            bool allFronts = crusade.HasWon(Front.Hive) && crusade.HasWon(Front.Dynasty) && crusade.HasWon(Front.Rift);
            bool allBosses = crusade.HasWon(Order.Blood) && crusade.HasWon(Order.Plague)
                && crusade.HasWon(Order.Change) && crusade.HasWon(Order.Secrets)
                && crusade.HasWon(Order.Tyrant) && crusade.HasWon(Order.Overlord);
            bool campaignOk = crusade.Defended == 7 && crusade.Defeated == 63 && crusade.Complete && allFronts && allBosses && totalWon == 9;
            Guard.RecordCheck("legacy_campaign_9_of_9", campaignOk,
                $"defended=0x{crusade.Defended:X}({frontsWon}/3), defeated=0x{crusade.Defeated:X}({bossesWon}/6), complete={crusade.Complete}, total={totalWon}/9");

            // 2. Legacy equipment & world items/tiles recognized (zero UnloadedItem/UnloadedTile)
            var items = CapturePlayerItems(Pilot);
            var unloadedPlayerItems = items.Where(i => i.unloaded).ToList();
            var modItems = items.Where(i => i.mod == "Warhammer40kMod").ToList();
            var worldAudit = AuditWorldUnloaded();
            bool equipOk = unloadedPlayerItems.Count == 0
                && worldAudit.unloadedTiles == 0
                && worldAudit.unloadedWalls == 0
                && worldAudit.unloadedChestItems == 0
                && modItems.Count > 0;
            Guard.RecordCheck("legacy_equipment_recognized", equipOk,
                $"totalPlayerItems={items.Count}, wh40kItems={modItems.Count}, unloadedPlayer={unloadedPlayerItems.Count}, " +
                $"worldUnloadedTiles={worldAudit.unloadedTiles}, worldUnloadedWalls={worldAudit.unloadedWalls}, " +
                $"worldChestUnloaded={worldAudit.unloadedChestItems}, wh40kWorldTiles={worldAudit.modTilesFound}, wh40kChestItems={worldAudit.modChestItemsFound}");

            Guard.Log("legacy_inventory", new
            {
                armorSlots = items.Where(i => i.container == "armor" && i.slot < 3).Select(i => $"{i.slot}:{i.mod}/{i.name}").ToArray(),
                wh40kItems = modItems.Select(i => $"{i.container}[{i.slot}]:{i.name}x{i.stack}").ToArray()
            });

            // 3. Existing power armor / terminator set recognized (zero tampering)
            _initialSuitName = DetectSuitName();
            bool armorOk = Pa.WearingPowerArmor && Dp.HasPowerArmor && _initialSuitName != "None";
            var equippedHeadBodyLegs = Enumerable.Range(0, 3)
                .Select(s => Pilot.armor[s].IsAir ? "Air" : (Pilot.armor[s].ModItem?.Name ?? ItemID.Search.GetName(Pilot.armor[s].type)))
                .ToArray();
            Guard.RecordCheck("legacy_power_armor_recognized", armorOk,
                $"suit={_initialSuitName}, wearingPowerArmor={Pa.WearingPowerArmor}, dpHasPowerArmor={Dp.HasPowerArmor}, slots=[{string.Join(", ", equippedHeadBodyLegs)}]");

            // 4. Natural 24/24 chapter unlock with zero trial and zero debug
            bool debugOff = !IsDebugUnlockOn(Dp);
            int trialVal = GetProvingGroundTrial();
            int unlockedCount = Dp.CountUnlocked();
            int permUnlockedCount = Enumerable.Range(0, LegionCatalog.Count).Count(i => Dp.IsPermanentlyUnlocked((LegionId)i));
            var initXp = SnapshotXp(Dp);
            bool naturalUnlockOk = debugOff && trialVal == 0
                && Dp.UnlockedMask == LegionCatalog.AllMask
                && unlockedCount == 24 && permUnlockedCount == 24
                && Dp.SelectedLegion == LegionId.Ultramarines
                && Dp.CooldownTicks == 0
                && initXp.All(v => v == 0);
            Guard.RecordCheck("legacy_natural_unlock_24_of_24", naturalUnlockOk,
                $"debugUnlockAll={!debugOff}, trial={trialVal}, mask=0x{Dp.UnlockedMask:X6} (exp 0x{LegionCatalog.AllMask:X6}), " +
                $"unlocked={unlockedCount}/24, perm={permUnlockedCount}/24, migratedSelected={Dp.SelectedLegion}, initCd={Dp.CooldownTicks}, initXpSum={initXp.Sum()}");

            // Open Legion Codex UI to capture visual proof of natural 24/24 unlock (no trial banner)
            ModContent.GetInstance<DoctrineUISystem>()?.OpenCodex();
            SetPhase("still_codex");
        }
        else if (_phase == "still_codex")
        {
            if (_phaseTick == 6)
            {
                bool codexOpen = ModContent.GetInstance<DoctrineUISystem>()?.Open == true;
                Guard.Log("codex_open_state", new { codexOpen, unlocked = Dp.CountUnlocked(), debugUnlockAll = IsDebugUnlockOn(Dp) });
                Guard.RequestStill("01_legacy_codex_natural_24");
            }
            else if (_phaseTick >= 10 && Guard.PendingStill == null)
            {
                ModContent.GetInstance<DoctrineUISystem>()?.Close();
                var manualSys = ModContent.GetInstance<ManualSystem>();
                if (manualSys != null)
                {
                    Reflect.SetMember(manualSys, "Page", 7);
                    Reflect.Call(manualSys, "Toggle");
                }
                SetPhase("still_manual");
            }
        }
        else if (_phase == "still_manual")
        {
            if (_phaseTick == 6)
            {
                Guard.RequestStill("02_legacy_manual_9of9");
            }
            else if (_phaseTick >= 10 && Guard.PendingStill == null)
            {
                var manualSys = ModContent.GetInstance<ManualSystem>();
                if (manualSys != null) Reflect.Call(manualSys, "Close");

                // 5. Select non-initial chapter naturally via RequestSelectLegion
                bool isNonStarter = (LegionCatalog.StarterMask & (1u << (int)TargetNonStarter)) == 0;
                Dp.RequestSelectLegion(TargetNonStarter);
                bool selectOk = isNonStarter
                    && Dp.SelectedLegion == TargetNonStarter
                    && Dp.IsPermanentlyUnlocked(TargetNonStarter)
                    && !IsDebugUnlockOn(Dp);
                Guard.RecordCheck("non_starter_chapter_selected", selectOk,
                    $"target={TargetNonStarter}(id={(int)TargetNonStarter}), isNonStarter={isNonStarter}, actualSelected={Dp.SelectedLegion}, permUnlocked={Dp.IsPermanentlyUnlocked(TargetNonStarter)}");

                // Prepare real combat targets at open point (zero world tile modification)
                ClearNearbyAmbientHostiles();
                _combatAim = FindOpenCombatPoint();
                _xpBeforeCombat = Dp.GetXp(TargetNonStarter);
                BeginNewWave();

                // Spawn 1 killable enemy (120 HP -> kill XP +8) + 1 durable enemy (6000 HP -> multi-hit XP)
                SpawnRealCombatTarget(_combatAim, 120, "PlagueMarine");
                SpawnRealCombatTarget(_combatAim + new Vector2(18f, 0f), 6000, "PlagueMarine");
                SetPhase("combat_cast");
            }
        }
        else if (_phase == "combat_cast")
        {
            if (_phaseTick == 4)
            {
                CastBlackLegionNow();
            }
            else if (_phaseTick == 14)
            {
                Guard.RequestStill("03_legacy_blacklegion_combat");
            }
            else if (_phaseTick == 75)
            {
                DespawnSpawnedTargets();
                ClearCombatAreaDrops(_combatAim);
                int xpAfter = Dp.GetXp(TargetNonStarter);
                var allXp = SnapshotXp(Dp);
                int otherXpSum = allXp.Sum() - xpAfter;
                bool castAndHitOk = _castOk && _doctrineProjs.Count > 0 && _projHits > 0 && _projDamage > 0 && Dp.CooldownTicks > 0;
                bool growthOk = xpAfter > _xpBeforeCombat && otherXpSum == 0 && !IsDebugUnlockOn(Dp);

                Guard.RecordCheck("non_starter_cast_and_combat_hit", castAndHitOk,
                    $"legion={TargetNonStarter}, suit={DetectSuitName()}, castOk={_castOk}, initCd={_castInitCd}, talons={_talonProjsSpawned}, " +
                    $"projs={_doctrineProjs.Count} [{string.Join(",", _doctrineProjs.Distinct())}], " +
                    $"hits={_projHits}, totalDmg={_projDamage}, kills={_targetKills}, cdNow={Dp.CooldownTicks}");

                Guard.RecordCheck("natural_mastery_growth_earned", growthOk,
                    $"xp={_xpBeforeCombat}->{xpAfter} (delta=+{xpAfter - _xpBeforeCombat}), rank={Dp.GetRank(TargetNonStarter)}, otherLegionsXpSum={otherXpSum}, debugUnlockAll={IsDebugUnlockOn(Dp)}");

                SetPhase("save_and_quit");
            }
        }
        else if (_phase == "save_and_quit" && _phaseTick == 4)
        {
            // Capture exact pre-save snapshot right before genuine WorldGen.SaveAndQuit
            var items = CapturePlayerItems(Pilot);
            var crusade = Crusade.World;
            int won = BitOperations.PopCount((uint)crusade.Defended) + BitOperations.PopCount((uint)crusade.Defeated);
            var xp = SnapshotXp(Dp);
            var snap = new PreSaveSnapshot
            {
                playerName = Pilot.name,
                worldName = Main.worldName,
                suitName = DetectSuitName(),
                defended = crusade.Defended,
                defeated = crusade.Defeated,
                complete = crusade.Complete,
                wonCount = won,
                selectedLegion = Dp.SelectedLegion.ToString(),
                selectedLegionId = (int)Dp.SelectedLegion,
                unlockedMask = Dp.UnlockedMask,
                unlockedCount = Dp.CountUnlocked(),
                cooldownTicks = Dp.CooldownTicks,
                maxCooldownTicks = Dp.MaxCooldownForCurrent,
                selectedRank = Dp.GetRank(Dp.SelectedLegion),
                selectedXp = Dp.GetXp(Dp.SelectedLegion),
                xpByLegion = xp,
                items = items,
                modItemSummary = items.Where(i => i.mod == "Warhammer40kMod")
                    .Select(i => $"{i.container}[{i.slot}]:{i.name}x{i.stack}(p{i.prefix})").ToList()
            };

            File.WriteAllText(
                Path.Combine(Guard.JobDir, "pre_save_snapshot.json"),
                JsonSerializer.Serialize(snap, new JsonSerializerOptions { WriteIndented = true }) + "\n"
            );
            Guard.Log("pre_save_snapshot", new
            {
                suit = snap.suitName,
                won = snap.wonCount,
                selected = snap.selectedLegion,
                mask = $"0x{snap.unlockedMask:X6}",
                xp = snap.selectedXp,
                cd = snap.cooldownTicks,
                itemsCount = snap.items.Count
            });

            _savingAndQuitting = true;
            WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() =>
            {
                Guard.WriteResult(true, "Legacy 1.0.0 Fort + Ember verification & normal SaveAndQuit complete", new
                {
                    suit = snap.suitName,
                    wonCount = snap.wonCount,
                    selectedLegion = snap.selectedLegion,
                    unlockedCount = snap.unlockedCount,
                    selectedXp = snap.selectedXp,
                    cooldownTicks = snap.cooldownTicks,
                    totalItems = snap.items.Count,
                    modItems = snap.modItemSummary.Count
                });
                Main.instance.Exit();
            }));
        }
    }

    // =========================================================================
    // MODE 2: reload_fort (Cold OS Process Reload of Saved Ember + Fort)
    // =========================================================================
    private void TickReloadFort()
    {
        if (_phase == "audit" && _phaseTick == 8)
        {
            string snapPath = Path.Combine(Guard.JobDir, "pre_save_snapshot.json");
            _preSave = JsonSerializer.Deserialize<PreSaveSnapshot>(File.ReadAllText(snapPath));

            // 1. Campaign 9/9 preserved after save + cold reload
            var crusade = Crusade.World;
            int frontsWon = BitOperations.PopCount((uint)crusade.Defended);
            int bossesWon = BitOperations.PopCount((uint)crusade.Defeated);
            int totalWon = frontsWon + bossesWon;
            bool campaignOk = crusade.Defended == 7 && crusade.Defeated == 63 && crusade.Complete && totalWon == 9;
            Guard.RecordCheck("reload_campaign_9_of_9_preserved", campaignOk,
                $"defended=0x{crusade.Defended:X}({frontsWon}/3), defeated=0x{crusade.Defeated:X}({bossesWon}/6), complete={crusade.Complete}, total={totalWon}/9");

            // 2. Held equipment preserved byte-for-byte & zero unloaded items/tiles
            var itemsNow = CapturePlayerItems(Pilot);
            var unloadedNow = itemsNow.Where(i => i.unloaded).ToList();
            var (itemsMatch, diffSummary) = CompareItems(_preSave.items, itemsNow);
            var worldAudit = AuditWorldUnloaded();
            string suitNow = DetectSuitName();
            bool equipOk = itemsMatch && unloadedNow.Count == 0
                && worldAudit.unloadedTiles == 0 && worldAudit.unloadedWalls == 0 && worldAudit.unloadedChestItems == 0
                && suitNow == _preSave.suitName && Pa.WearingPowerArmor && Dp.HasPowerArmor;
            Guard.RecordCheck("reload_equipment_preserved", equipOk,
                $"match={itemsMatch} ({diffSummary}), suit={suitNow} (exp {_preSave.suitName}), unloadedPlayer={unloadedNow.Count}, worldUnloaded={worldAudit.unloadedTiles}/{worldAudit.unloadedWalls}/{worldAudit.unloadedChestItems}");

            // 3. Chapter selection & 24/24 natural unlock preserved (zero debug/trial)
            bool debugOff = !IsDebugUnlockOn(Dp);
            bool selOk = debugOff
                && Dp.SelectedLegion == TargetNonStarter
                && Dp.UnlockedMask == LegionCatalog.AllMask
                && Dp.CountUnlocked() == 24
                && Dp.IsPermanentlyUnlocked(TargetNonStarter);
            Guard.RecordCheck("reload_legion_selection_and_unlocks_preserved", selOk,
                $"selected={Dp.SelectedLegion} (exp {TargetNonStarter}), mask=0x{Dp.UnlockedMask:X6}, unlocked={Dp.CountUnlocked()}/24, debugUnlockAll={!debugOff}");

            // 4. Mastery growth (XP & Rank) preserved accurately
            var xpNow = SnapshotXp(Dp);
            int targetXpNow = Dp.GetXp(TargetNonStarter);
            int targetRankNow = Dp.GetRank(TargetNonStarter);
            int otherXpSum = xpNow.Sum() - targetXpNow;
            bool xpOk = targetXpNow == _preSave.selectedXp && targetXpNow > 0
                && targetRankNow == _preSave.selectedRank
                && otherXpSum == 0;
            Guard.RecordCheck("reload_mastery_growth_preserved", xpOk,
                $"xp={targetXpNow} (exp {_preSave.selectedXp}), rank={targetRankNow} (exp {_preSave.selectedRank}), otherLegionsXpSum={otherXpSum}");

            // 5. Cooldown persisted across cold reload & blocks recast while cooling
            _cdOnReload = Dp.CooldownTicks;
            bool recastWhileCooling = Dp.RequestCastArt(Pilot.Center + new Vector2(160f, 0f));
            _castBlockedOnReload = !recastWhileCooling;
            SetPhase("verify_cooldown_tick");
        }
        else if (_phase == "verify_cooldown_tick" && _phaseTick == 15)
        {
            int cdAfter = Dp.CooldownTicks;
            bool cdOk = _cdOnReload > 0 && _cdOnReload <= _preSave.cooldownTicks
                && _castBlockedOnReload
                && cdAfter < _cdOnReload;
            Guard.RecordCheck("reload_cooldown_persisted_and_ticks", cdOk,
                $"savedCd={_preSave.cooldownTicks}, loadCd={_cdOnReload}, after15Ticks={cdAfter}, recastBlocked={_castBlockedOnReload}");

            Guard.WriteResult(true, "Cold-process reload persistence audit complete", new
            {
                selectedLegion = Dp.SelectedLegion.ToString(),
                unlockedCount = Dp.CountUnlocked(),
                masteryXp = Dp.GetXp(TargetNonStarter),
                rank = Dp.GetRank(TargetNonStarter),
                suit = DetectSuitName(),
                loadCooldown = _cdOnReload,
                afterCooldown = cdAfter
            });
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // MODE 3: fresh_world (Saved Ember in blank upgraded world -> real Rank I -> II -> III
    //         mastery progression with Terminator armor, normal casts & cooldowns -> genuine SaveAndQuit)
    // =========================================================================
    private void TickFreshWorld()
    {
        // Safety ceiling so a stalled scene never hangs until external process timeout.
        if (_tick > 9000)
        {
            Guard.RecordCheck("fresh_world_safety_timeout", false,
                $"Exceeded 9000 ticks at phase={_phase}, xp={Dp.GetXp(TargetNonStarter)}, rank={Dp.GetRank(TargetNonStarter)}, cd={Dp.CooldownTicks}");
            Guard.WriteResult(false, "Safety tick timeout in fresh_world");
            Main.instance.Exit();
            return;
        }

        if (_phase != "fresh_save_and_quit")
        {
            ClearNearbyAmbientHostiles();
            if (_combatAim != Vector2.Zero)
                ClearCombatAreaDrops(_combatAim);
        }

        if (_phase == "audit" && _phaseTick == 8)
        {
            string snapPath = Path.Combine(Guard.JobDir, "pre_save_snapshot.json");
            _preSave = JsonSerializer.Deserialize<PreSaveSnapshot>(File.ReadAllText(snapPath));

            // 1. Confirm BlankField is truly a blank 0/9 world
            var crusade = Crusade.World;
            bool isBlank = crusade.Defended == 0 && crusade.Defeated == 0 && !crusade.Complete
                && !Main.hardMode && !NPC.downedBoss1 && !NPC.downedBoss2 && !NPC.downedBoss3;
            Guard.RecordCheck("fresh_world_is_blank", isBlank,
                $"world={Main.worldName}, defended=0x{crusade.Defended:X}, defeated=0x{crusade.Defeated:X}, complete={crusade.Complete}, hardMode={Main.hardMode}, downedBoss123=({NPC.downedBoss1},{NPC.downedBoss2},{NPC.downedBoss3})");

            // 2. Confirm Ember carries 24/24 unlocked state, non-starter selection, mastery XP & equipment into blank world
            var itemsNow = CapturePlayerItems(Pilot);
            var unloadedNow = itemsNow.Where(i => i.unloaded).ToList();
            var (itemsMatch, diffSummary) = CompareItems(_preSave.items, itemsNow);
            string suitNow = DetectSuitName();
            int xpNow = Dp.GetXp(TargetNonStarter);
            bool debugOff = !IsDebugUnlockOn(Dp);
            bool carriedOk = debugOff
                && Dp.UnlockedMask == LegionCatalog.AllMask
                && Dp.CountUnlocked() == 24
                && Dp.SelectedLegion == TargetNonStarter
                && Dp.IsPermanentlyUnlocked(TargetNonStarter)
                && xpNow == _preSave.selectedXp && xpNow > 0
                && itemsMatch && unloadedNow.Count == 0
                && suitNow == _preSave.suitName && Pa.WearingPowerArmor && Dp.HasPowerArmor;
            Guard.RecordCheck("fresh_world_character_state_carried", carriedOk,
                $"mask=0x{Dp.UnlockedMask:X6}, unlocked={Dp.CountUnlocked()}/24, selected={Dp.SelectedLegion}, xp={xpNow} (exp {_preSave.selectedXp}), " +
                $"suit={suitNow}, itemsMatch={itemsMatch} ({diffSummary}), debugUnlockAll={!debugOff}");

            SetPhase("wait_natural_cooldown");
        }
        else if (_phase == "wait_natural_cooldown")
        {
            if (Dp.CooldownTicks == 0)
            {
                _combatAim = FindOpenClusterPoint();
                _xpBeforeCombat = Dp.GetXp(TargetNonStarter);
                BeginNewWave();

                // Baseline Rank I cast in blank world (matches original check: 1 killable + 1 durable)
                SpawnRealCombatTarget(_combatAim, 6000, "PlagueMarine");
                SpawnRealCombatTarget(_combatAim + new Vector2(22f, 0f), 120, "PlagueMarine");
                SetPhase("fresh_combat_cast");
            }
            else if (_phaseTick > 1000)
            {
                Guard.RecordCheck("fresh_world_non_starter_cast_and_growth", false,
                    $"Cooldown failed to reach 0 within 1000 ticks (remaining={Dp.CooldownTicks})");
                Guard.WriteResult(false, "Cooldown timeout in fresh_world");
                Main.instance.Exit();
            }
        }
        else if (_phase == "fresh_combat_cast")
        {
            if (_phaseTick == 4)
            {
                CastBlackLegionNow();
            }
            else if (_phaseTick == 75)
            {
                DespawnSpawnedTargets();
                ClearCombatAreaDrops(_combatAim);
                int xpAfter = Dp.GetXp(TargetNonStarter);
                _rank1ObservedCd = _castInitCd;
                _rank1ObservedTalons = _talonProjsSpawned;
                _rank1ObservedDmg = _projDamage;

                bool castAndGrowthOk = _castOk && _doctrineProjs.Count > 0 && _projHits > 0 && _projDamage > 0
                    && xpAfter > _xpBeforeCombat && _castInitCd == ExpectedRank1Cd && _talonProjsSpawned == ExpectedRank1Talons
                    && !IsDebugUnlockOn(Dp);
                Guard.RecordCheck("fresh_world_non_starter_cast_and_growth", castAndGrowthOk,
                    $"legion={TargetNonStarter}, rank={_castRankAtCast}, initCd={_castInitCd}(exp {ExpectedRank1Cd}), talons={_talonProjsSpawned}(exp {ExpectedRank1Talons}), " +
                    $"projs={_doctrineProjs.Count}, hits={_projHits}, dmg={_projDamage}, kills={_targetKills}, xp={_xpBeforeCombat}->{xpAfter}");

                SetPhase("rank2_wait_cd");
            }
        }
        // --- Stage A: Naturally grind Rank I -> Rank II (>= 120 XP) via real multi-target PlagueMarine kills ---
        else if (_phase == "rank2_wait_cd")
        {
            if (Dp.CooldownTicks == 0)
            {
                _rank2PushAttempts++;
                _combatAim = FindOpenClusterPoint();
                _xpBeforeCombat = Dp.GetXp(TargetNonStarter);
                BeginNewWave();

                // 10 killable (80 HP, +10 XP each = +100 XP) + 1 durable (6000 HP, multi-hit XP) -> cleanly crosses 120 XP without overshooting 360.
                SpawnTargetCluster(_combatAim, killableCount: 10, killableHp: 80, durableHp: 6000, npcName: "PlagueMarine");
                SetPhase("rank2_push_cast");
            }
            else if (_phaseTick > 1000)
            {
                Guard.RecordCheck("mastery_rank2_reached_naturally", false,
                    $"Cooldown timeout before Rank II push (cd={Dp.CooldownTicks}, xp={Dp.GetXp(TargetNonStarter)})");
                Guard.WriteResult(false, "Cooldown timeout waiting for Rank II push");
                Main.instance.Exit();
            }
        }
        else if (_phase == "rank2_push_cast")
        {
            if (_phaseTick == 4)
            {
                CastBlackLegionNow();
            }
            else if (_phaseTick == 75)
            {
                DespawnSpawnedTargets();
                ClearCombatAreaDrops(_combatAim);
                int xpAfter = Dp.GetXp(TargetNonStarter);
                int rankAfter = Dp.GetRank(TargetNonStarter);
                _rank2TotalKills += _targetKills;
                _rank2TotalHits += _projHits;

                Guard.Log("rank2_push_wave", new
                {
                    attempt = _rank2PushAttempts,
                    xpBefore = _xpBeforeCombat,
                    xpAfter,
                    rankAfter,
                    kills = _targetKills,
                    hits = _projHits,
                    dmg = _projDamage,
                    initCd = _castInitCd,
                    talons = _talonProjsSpawned
                });

                if (rankAfter >= 2 || _rank2PushAttempts >= 3)
                {
                    int otherXpSum = SnapshotXp(Dp).Sum() - xpAfter;
                    _rank2XpReached = xpAfter;
                    bool rank2Ok = rankAfter == 2
                        && xpAfter >= LegionCatalog.Rank2Xp && xpAfter < LegionCatalog.Rank3Xp
                        && otherXpSum == 0
                        && _rank2TotalKills > 0 && _rank2TotalHits > 0
                        && !IsDebugUnlockOn(Dp) && GetProvingGroundTrial() == 0;
                    Guard.RecordCheck("mastery_rank2_reached_naturally", rank2Ok,
                        $"xp={xpAfter}(>= {LegionCatalog.Rank2Xp}), rank={rankAfter}(exp 2), waves={_rank2PushAttempts}, " +
                        $"kills={_rank2TotalKills}, hits={_rank2TotalHits}, otherLegionsXpSum={otherXpSum}, debugUnlockAll={IsDebugUnlockOn(Dp)}");

                    if (!rank2Ok)
                    {
                        Guard.WriteResult(false, "Failed to reach Rank II cleanly");
                        Main.instance.Exit();
                        return;
                    }
                    SetPhase("rank2_verify_wait_cd");
                }
                else
                {
                    SetPhase("rank2_wait_cd");
                }
            }
        }
        // --- Stage B: Cast AT Rank II (verify CD=609, talons=5, real hits/dmg) AND push toward Rank III (>= 360 XP) ---
        else if (_phase == "rank2_verify_wait_cd")
        {
            if (Dp.CooldownTicks == 0)
            {
                _rank3PushAttempts++;
                _combatAim = FindOpenClusterPoint();
                _xpBeforeCombat = Dp.GetXp(TargetNonStarter);
                BeginNewWave();

                // Spawn 24 killable (80 HP, +10 XP each = +240 XP) + 1 durable (8000 HP at center for all 5 talons & shockwave).
                // On first Rank II cast, 174 + ~256 = ~430 XP -> verifies Rank II CD=609 & talons=5 AND crosses 360 into Rank III!
                int needXp = Math.Max(0, LegionCatalog.Rank3Xp - _xpBeforeCombat);
                int killCount = Math.Clamp((needXp + 35) / 10, 8, 26);
                SpawnTargetCluster(_combatAim, killableCount: killCount, killableHp: 80, durableHp: 8000, npcName: "PlagueMarine");
                SetPhase("rank2_verify_cast");
            }
            else if (_phaseTick > 1000)
            {
                Guard.RecordCheck("mastery_rank2_cooldown_and_combat", false,
                    $"Cooldown timeout before Rank II verify cast (cd={Dp.CooldownTicks}, xp={Dp.GetXp(TargetNonStarter)})");
                Guard.WriteResult(false, "Cooldown timeout waiting for Rank II verify cast");
                Main.instance.Exit();
            }
        }
        else if (_phase == "rank2_verify_cast")
        {
            if (_phaseTick == 4)
            {
                CastBlackLegionNow();
            }
            else if (_phaseTick == 75)
            {
                DespawnSpawnedTargets();
                ClearCombatAreaDrops(_combatAim);
                int xpAfter = Dp.GetXp(TargetNonStarter);
                int rankAfter = Dp.GetRank(TargetNonStarter);
                _rank3TotalKills += _targetKills;
                _rank3TotalHits += _projHits;

                if (!_rank2VerifyRecorded)
                {
                    _rank2VerifyRecorded = true;
                    _rank2ObservedCd = _castInitCd;
                    _rank2ObservedMaxCd = _castMaxCd;
                    _rank2ObservedTalons = _talonProjsSpawned;
                    _rank2ObservedHits = _projHits;
                    _rank2ObservedDmg = _projDamage;
                    _rank2ObservedTalonHits = _talonHits;
                    _rank2ObservedTalonDmg = _talonDamage;

                    bool rank2CastOk = _castOk
                        && _castRankAtCast == 2
                        && _castInitCd == ExpectedRank2Cd
                        && _castMaxCd == ExpectedRank2Cd
                        && _castInitCd < _rank1ObservedCd
                        && _talonProjsSpawned == ExpectedRank2Talons
                        && _projHits > 0 && _projDamage > 0 && _talonHits > 0 && _talonDamage > 0
                        && DetectSuitName() == "Terminator"
                        && !IsDebugUnlockOn(Dp);
                    Guard.RecordCheck("mastery_rank2_cooldown_and_combat", rank2CastOk,
                        $"rankAtCast={_castRankAtCast}, suit={DetectSuitName()}, initCd={_castInitCd}(exp {ExpectedRank2Cd}=720*0.92*0.92), " +
                        $"maxCd={_castMaxCd}, talons={_talonProjsSpawned}(exp {ExpectedRank2Talons}), talonHits={_talonHits}(dmg={_talonDamage}), " +
                        $"totalHits={_projHits}, totalDmg={_projDamage}, kills={_targetKills}, xp={_xpBeforeCombat}->{xpAfter}");
                }

                Guard.Log("rank3_push_wave", new
                {
                    attempt = _rank3PushAttempts,
                    rankAtCast = _castRankAtCast,
                    xpBefore = _xpBeforeCombat,
                    xpAfter,
                    rankAfter,
                    kills = _targetKills,
                    hits = _projHits,
                    dmg = _projDamage,
                    initCd = _castInitCd,
                    talons = _talonProjsSpawned
                });

                if (rankAfter >= 3 || _rank3PushAttempts >= 4)
                {
                    int otherXpSum = SnapshotXp(Dp).Sum() - xpAfter;
                    _rank3XpReached = xpAfter;
                    bool rank3ReachedOk = rankAfter == 3
                        && xpAfter >= LegionCatalog.Rank3Xp
                        && otherXpSum == 0
                        && _rank3TotalKills > 0 && _rank3TotalHits > 0
                        && !IsDebugUnlockOn(Dp) && GetProvingGroundTrial() == 0;
                    Guard.RecordCheck("mastery_rank3_reached_naturally", rank3ReachedOk,
                        $"xp={xpAfter}(>= {LegionCatalog.Rank3Xp}), rank={rankAfter}(exp 3), waves={_rank3PushAttempts}, " +
                        $"kills={_rank3TotalKills}, hits={_rank3TotalHits}, otherLegionsXpSum={otherXpSum}, debugUnlockAll={IsDebugUnlockOn(Dp)}");

                    if (!rank3ReachedOk)
                    {
                        Guard.WriteResult(false, "Failed to reach Rank III naturally");
                        Main.instance.Exit();
                        return;
                    }
                    SetPhase("rank3_verify_wait_cd");
                }
                else
                {
                    SetPhase("rank2_verify_wait_cd");
                }
            }
        }
        // --- Stage C: Cast AT Rank III -> verify CD=556 (720*0.92*0.84), talons 5->7, real Rank III damage & hits ---
        else if (_phase == "rank3_verify_wait_cd")
        {
            if (Dp.CooldownTicks == 0)
            {
                _combatAim = FindOpenClusterPoint();
                _xpBeforeCombat = Dp.GetXp(TargetNonStarter);
                BeginNewWave();

                // 1 durable (8000 HP) at exact center so all 7 converging talons + zone + shockwave hit cleanly,
                // plus 1 killable (80 HP) nearby to verify Rank III kill & XP continuation.
                SpawnRealCombatTarget(_combatAim, 8000, "PlagueMarine");
                SpawnRealCombatTarget(_combatAim + new Vector2(24f, 0f), 80, "PlagueMarine");
                SetPhase("rank3_verify_cast");
            }
            else if (_phaseTick > 1000)
            {
                Guard.RecordCheck("mastery_rank3_cooldown_talons_and_hit", false,
                    $"Cooldown timeout before Rank III verify cast (cd={Dp.CooldownTicks}, xp={Dp.GetXp(TargetNonStarter)})");
                Guard.WriteResult(false, "Cooldown timeout waiting for Rank III verify cast");
                Main.instance.Exit();
            }
        }
        else if (_phase == "rank3_verify_cast")
        {
            if (_phaseTick == 4)
            {
                CastBlackLegionNow();
            }
            else if (_phaseTick == 10)
            {
                Guard.RequestStill("04_fresh_blacklegion_rank3_combat");
            }
            else if (_phaseTick == 75)
            {
                DespawnSpawnedTargets();
                ClearCombatAreaDrops(_combatAim);
                int xpAfter = Dp.GetXp(TargetNonStarter);
                int otherXpSum = SnapshotXp(Dp).Sum() - xpAfter;

                _rank3ObservedCd = _castInitCd;
                _rank3ObservedMaxCd = _castMaxCd;
                _rank3ObservedTalons = _talonProjsSpawned;
                _rank3ObservedHits = _projHits;
                _rank3ObservedDmg = _projDamage;
                _rank3ObservedTalonHits = _talonHits;
                _rank3ObservedTalonDmg = _talonDamage;
                _rank3ObservedKills = _targetKills;

                bool cdProgressionOk = _rank1ObservedCd == ExpectedRank1Cd
                    && _rank2ObservedCd == ExpectedRank2Cd
                    && _rank3ObservedCd == ExpectedRank3Cd
                    && _rank1ObservedCd > _rank2ObservedCd && _rank2ObservedCd > _rank3ObservedCd;
                bool talonUpgradeOk = _rank1ObservedTalons == ExpectedRank1Talons
                    && _rank2ObservedTalons == ExpectedRank2Talons
                    && _rank3ObservedTalons == ExpectedRank3Talons
                    && _zoneProjsSpawned == 1 && _shockProjsSpawned == 1;
                bool rank3CombatOk = _castOk
                    && _castRankAtCast == 3
                    && _castMaxCd == ExpectedRank3Cd
                    && cdProgressionOk
                    && talonUpgradeOk
                    && _talonHits >= ExpectedRank3Talons && _talonDamage > 0
                    && _projHits > 0 && _projDamage > 0 && _targetKills >= 1
                    && xpAfter > _xpBeforeCombat && otherXpSum == 0
                    && DetectSuitName() == "Terminator"
                    && !IsDebugUnlockOn(Dp);

                Guard.RecordCheck("mastery_rank3_cooldown_talons_and_hit", rank3CombatOk,
                    $"rankAtCast={_castRankAtCast}, suit={DetectSuitName()}, cdProgression=({_rank1ObservedCd}->{_rank2ObservedCd}->{_rank3ObservedCd}, exp {ExpectedRank1Cd}->{ExpectedRank2Cd}->{ExpectedRank3Cd}), " +
                    $"maxCd={_castMaxCd}, talons=({_rank1ObservedTalons}->{_rank2ObservedTalons}->{_rank3ObservedTalons}, exp 5->5->7), " +
                    $"projs={_doctrineProjs.Count}(zone={_zoneProjsSpawned},blade={_talonProjsSpawned},shock={_shockProjsSpawned}), " +
                    $"talonHits={_talonHits}(dmg={_talonDamage}), totalHits={_projHits}(zoneHits={_zoneHits},shockHits={_shockHits}), " +
                    $"totalDmg={_projDamage}, kills={_targetKills}, xp={_xpBeforeCombat}->{xpAfter}, otherXp={otherXpSum}");

                ModContent.GetInstance<DoctrineUISystem>()?.OpenCodex();
                SetPhase("still_codex_rank3");
            }
        }
        else if (_phase == "still_codex_rank3")
        {
            if (_phaseTick == 6)
            {
                Guard.RequestStill("05_fresh_codex_rank3");
            }
            else if (_phaseTick >= 10 && Guard.PendingStill == null)
            {
                ModContent.GetInstance<DoctrineUISystem>()?.Close();
                SetPhase("fresh_save_and_quit");
            }
        }
        else if (_phase == "fresh_save_and_quit" && _phaseTick == 4)
        {
            DespawnSpawnedTargets();
            ClearCombatAreaDrops(_combatAim);

            var items = CapturePlayerItems(Pilot);
            var crusade = Crusade.World;
            int won = BitOperations.PopCount((uint)crusade.Defended) + BitOperations.PopCount((uint)crusade.Defeated);
            var xp = SnapshotXp(Dp);
            var snap = new PreSaveSnapshot
            {
                playerName = Pilot.name,
                worldName = Main.worldName,
                suitName = DetectSuitName(),
                defended = crusade.Defended,
                defeated = crusade.Defeated,
                complete = crusade.Complete,
                wonCount = won,
                selectedLegion = Dp.SelectedLegion.ToString(),
                selectedLegionId = (int)Dp.SelectedLegion,
                unlockedMask = Dp.UnlockedMask,
                unlockedCount = Dp.CountUnlocked(),
                cooldownTicks = Dp.CooldownTicks,
                maxCooldownTicks = Dp.MaxCooldownForCurrent,
                selectedRank = Dp.GetRank(Dp.SelectedLegion),
                selectedXp = Dp.GetXp(Dp.SelectedLegion),
                xpByLegion = xp,
                items = items,
                modItemSummary = items.Where(i => i.mod == "Warhammer40kMod")
                    .Select(i => $"{i.container}[{i.slot}]:{i.name}x{i.stack}(p{i.prefix})").ToList()
            };

            File.WriteAllText(
                Path.Combine(Guard.JobDir, "fresh_pre_save_snapshot.json"),
                JsonSerializer.Serialize(snap, new JsonSerializerOptions { WriteIndented = true }) + "\n"
            );
            Guard.Log("fresh_pre_save_snapshot", new
            {
                world = snap.worldName,
                suit = snap.suitName,
                selected = snap.selectedLegion,
                mask = $"0x{snap.unlockedMask:X6}",
                rank = snap.selectedRank,
                xp = snap.selectedXp,
                cd = snap.cooldownTicks,
                maxCd = snap.maxCooldownTicks,
                itemsCount = snap.items.Count
            });

            _savingAndQuitting = true;
            WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(() =>
            {
                Guard.WriteResult(true, "Blank upgraded world carryover, real Rank I->II->III mastery progression & SaveAndQuit complete", new
                {
                    world = snap.worldName,
                    unlockedCount = snap.unlockedCount,
                    selectedLegion = snap.selectedLegion,
                    suit = snap.suitName,
                    finalRank = snap.selectedRank,
                    finalXp = snap.selectedXp,
                    savedCooldown = snap.cooldownTicks,
                    maxCooldown = snap.maxCooldownTicks,
                    rank1 = new { cd = _rank1ObservedCd, talons = _rank1ObservedTalons, dmg = _rank1ObservedDmg },
                    rank2 = new { xpReached = _rank2XpReached, cd = _rank2ObservedCd, maxCd = _rank2ObservedMaxCd, talons = _rank2ObservedTalons, hits = _rank2ObservedHits, dmg = _rank2ObservedDmg, talonHits = _rank2ObservedTalonHits, talonDmg = _rank2ObservedTalonDmg },
                    rank3 = new { xpReached = _rank3XpReached, cd = _rank3ObservedCd, maxCd = _rank3ObservedMaxCd, talons = _rank3ObservedTalons, hits = _rank3ObservedHits, dmg = _rank3ObservedDmg, talonHits = _rank3ObservedTalonHits, talonDmg = _rank3ObservedTalonDmg, kills = _rank3ObservedKills }
                });
                Main.instance.Exit();
            }));
        }
    }

    // =========================================================================
    // MODE 4: reload_fresh_rank3 (Cold OS Process Reload of Saved Rank III Ember + BlankField)
    // =========================================================================
    private void TickReloadFreshRank3()
    {
        if (_phase == "audit" && _phaseTick == 8)
        {
            string snapPath = Path.Combine(Guard.JobDir, "fresh_pre_save_snapshot.json");
            _preSave = JsonSerializer.Deserialize<PreSaveSnapshot>(File.ReadAllText(snapPath));

            // 1. Rank III & mastery XP persisted on disk across cold client reload
            var xpNow = SnapshotXp(Dp);
            int targetXpNow = Dp.GetXp(TargetNonStarter);
            int targetRankNow = Dp.GetRank(TargetNonStarter);
            int otherXpSum = xpNow.Sum() - targetXpNow;
            bool debugOff = !IsDebugUnlockOn(Dp);
            int trialVal = GetProvingGroundTrial();
            bool masteryOk = debugOff && trialVal == 0
                && Dp.SelectedLegion == TargetNonStarter
                && Dp.UnlockedMask == LegionCatalog.AllMask
                && Dp.CountUnlocked() == 24
                && Dp.IsPermanentlyUnlocked(TargetNonStarter)
                && targetRankNow == 3 && targetRankNow == _preSave.selectedRank
                && targetXpNow == _preSave.selectedXp && targetXpNow >= LegionCatalog.Rank3Xp
                && otherXpSum == 0;
            Guard.RecordCheck("reload_rank3_mastery_persisted", masteryOk,
                $"selected={Dp.SelectedLegion}, rank={targetRankNow}(exp 3), xp={targetXpNow}(exp {_preSave.selectedXp}, >= {LegionCatalog.Rank3Xp}), " +
                $"otherLegionsXpSum={otherXpSum}, unlocked={Dp.CountUnlocked()}/24, debugUnlockAll={!debugOff}, trial={trialVal}");

            // 2. Equipment & blank world preserved cleanly (zero unloaded items/tiles, Terminator suit intact)
            var crusade = Crusade.World;
            bool isBlank = crusade.Defended == 0 && crusade.Defeated == 0 && !crusade.Complete;
            var itemsNow = CapturePlayerItems(Pilot);
            var unloadedNow = itemsNow.Where(i => i.unloaded).ToList();
            var (itemsMatch, diffSummary) = CompareItems(_preSave.items, itemsNow);
            var worldAudit = AuditWorldUnloaded();
            string suitNow = DetectSuitName();
            bool equipWorldOk = isBlank && itemsMatch && unloadedNow.Count == 0
                && worldAudit.unloadedTiles == 0 && worldAudit.unloadedWalls == 0 && worldAudit.unloadedChestItems == 0
                && suitNow == "Terminator" && Pa.WearingPowerArmor && Dp.HasPowerArmor;
            Guard.RecordCheck("reload_rank3_equipment_and_blank_world_preserved", equipWorldOk,
                $"world={Main.worldName}(blank={isBlank}), suit={suitNow}, match={itemsMatch} ({diffSummary}), " +
                $"unloadedPlayer={unloadedNow.Count}, worldUnloaded={worldAudit.unloadedTiles}/{worldAudit.unloadedWalls}/{worldAudit.unloadedChestItems}");

            // 3. Rank III cooldown formula (556) & remaining cooldown persisted and actively ticks down
            _cdOnReload = Dp.CooldownTicks;
            bool recastWhileCooling = Dp.RequestCastArt(Pilot.Center + new Vector2(160f, 0f));
            _castBlockedOnReload = !recastWhileCooling;
            SetPhase("verify_cooldown_tick");
        }
        else if (_phase == "verify_cooldown_tick" && _phaseTick == 15)
        {
            int cdAfter = Dp.CooldownTicks;
            int maxCdNow = Dp.MaxCooldownForCurrent;
            bool cdOk = _cdOnReload > 0 && _cdOnReload <= _preSave.cooldownTicks
                && maxCdNow == ExpectedRank3Cd
                && _castBlockedOnReload
                && cdAfter < _cdOnReload;
            Guard.RecordCheck("reload_rank3_cooldown_and_maxcd_persisted", cdOk,
                $"savedCd={_preSave.cooldownTicks}, loadCd={_cdOnReload}, after15Ticks={cdAfter}, maxCd={maxCdNow}(exp {ExpectedRank3Cd}), recastBlocked={_castBlockedOnReload}");

            Guard.WriteResult(true, "Cold-process reload Rank III mastery persistence audit complete", new
            {
                world = Main.worldName,
                selectedLegion = Dp.SelectedLegion.ToString(),
                unlockedCount = Dp.CountUnlocked(),
                masteryXp = Dp.GetXp(TargetNonStarter),
                rank = Dp.GetRank(TargetNonStarter),
                suit = DetectSuitName(),
                maxCooldown = maxCdNow,
                loadCooldown = _cdOnReload,
                afterCooldown = cdAfter
            });
            Main.instance.Exit();
        }
    }

    // =========================================================================
    // Telemetry Hooks (Read-only observation + pinning spawned test targets)
    // =========================================================================
    internal void OnProjSpawn(Projectile p)
    {
        if (!Running || p.owner != Main.myPlayer || p.ModProjectile?.Mod?.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;
        if (!name.StartsWith("Doctrine", StringComparison.Ordinal)) return;
        if ((int)MathF.Round(p.ai[0]) != (int)TargetNonStarter) return;

        _doctrineProjs.Add(name);
        if (name == "DoctrineBladeProj") _talonProjsSpawned++;
        else if (name == "DoctrineZoneProj") _zoneProjsSpawned++;
        else if (name == "DoctrineShockwaveProj") _shockProjsSpawned++;
    }

    internal void OnProjHitNpc(Projectile p, NPC target, NPC.HitInfo hit, int damage)
    {
        if (!Running || p.owner != Main.myPlayer || p.ModProjectile?.Mod?.Name != "Warhammer40kMod") return;
        string name = p.ModProjectile.Name;
        if (!name.StartsWith("Doctrine", StringComparison.Ordinal)) return;
        if ((int)MathF.Round(p.ai[0]) != (int)TargetNonStarter) return;

        _projHits++;
        _projDamage += damage;
        if (name == "DoctrineBladeProj")
        {
            _talonHits++;
            _talonDamage += damage;
        }
        else if (name == "DoctrineZoneProj")
        {
            _zoneHits++;
        }
        else if (name == "DoctrineShockwaveProj")
        {
            _shockHits++;
        }
    }

    internal void OnNpcKill(NPC npc)
    {
        if (!Running) return;
        if (npc.TryGetGlobalNPC<LegacyCheckNpcHooks>(out var hook) && hook.SpawnWaveId == _currentWaveId && _currentWaveId > 0)
        {
            hook.SpawnWaveId = 0;
            _targetKills++;
        }
    }

    internal bool IsPinnedTarget(NPC npc) => Running && npc != null && npc.active
        && npc.TryGetGlobalNPC<LegacyCheckNpcHooks>(out var hook)
        && hook.SpawnWaveId == _currentWaveId && _currentWaveId > 0;
}

public sealed class LegacyCheckProjHooks : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        LegacySuite.Current?.OnProjSpawn(projectile);
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        LegacySuite.Current?.OnProjHitNpc(projectile, target, hit, damageDone);
    }
}

public sealed class LegacyCheckNpcHooks : GlobalNPC
{
    public override bool InstancePerEntity => true;
    public int SpawnWaveId;

    public override bool PreAI(NPC npc)
    {
        if (LegacySuite.Current?.IsPinnedTarget(npc) == true)
        {
            npc.velocity = Vector2.Zero;
            return false;
        }
        return true;
    }

    public override void OnKill(NPC npc)
    {
        LegacySuite.Current?.OnNpcKill(npc);
    }
}
