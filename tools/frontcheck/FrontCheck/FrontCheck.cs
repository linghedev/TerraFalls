using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Chat;
using Terraria.GameContent.UI.Chat;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Commands;

namespace FrontCheck;

// Standalone isolated QA probe mod for Three Fronts (1.2.0: Chapter A Vigil & Chapter C Brood).
// Strictly gated by FRONTCHECK_JOB_DIR + FRONTCHECK_RUN_DIR + FRONTCHECK_KEY inside obj/frontcheck-*.
// Never packaged into Warhammer40kMod, never modifies user saves or legacy test fixtures,
// and never reads or writes private/internal state of Warhammer40kMod.
public sealed class FrontCheck : Mod { }

internal static class PublicLookup
{
    public static Type FindWarhammerType(string fullOrShortName)
    {
        var mod = ModLoader.GetMod("Warhammer40kMod");
        var types = mod.GetType().Assembly.GetExportedTypes();
        return types.FirstOrDefault(t => t.FullName == fullOrShortName)
            ?? types.FirstOrDefault(t => t.Name == fullOrShortName);
    }

    public static bool TryItemType(string name, out int type)
    {
        if (ModContent.TryFind<ModItem>("Warhammer40kMod/" + name, out var item))
        {
            type = item.Type;
            return true;
        }
        type = ItemID.None;
        return false;
    }

    public static bool TryNpcType(string name, out int type)
    {
        if (ModContent.TryFind<ModNPC>("Warhammer40kMod/" + name, out var npc))
        {
            type = npc.Type;
            return true;
        }
        type = NPCID.None;
        return false;
    }

    public static bool TryMountType(string name, out int type)
    {
        if (ModContent.TryFind<ModMount>("Warhammer40kMod/" + name, out var mount))
        {
            type = mount.Type;
            return true;
        }
        type = -1;
        return false;
    }
}

// Public contract adapter for Warhammer40kMod.Common.Chapters.ChapterWorld : ModSystem
//   public static ChapterWorld World
//   public ChapterScene Scene { get; }
//   public byte Victories { get; } (bit 0 = A/Vigil, bit 1 = C/Brood)
//   public int GazeTarget { get; } (tracked player whoAmI during GazeTick 1..120, -1 otherwise)
internal static class ChapterApi
{
    private const string FullTypeName = "Warhammer40kMod.Common.Chapters.ChapterWorld";
    private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;
    private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

    private static bool _resolved;
    private static Type _worldType;
    private static PropertyInfo _worldProp;
    private static FieldInfo _worldField;
    private static PropertyInfo _sceneProp;
    private static PropertyInfo _victoriesProp;
    private static PropertyInfo _gazeTargetProp;
    private static string _resolveError;

    private static void EnsureResolved()
    {
        if (_resolved) return;
        _resolved = true;

        _worldType = PublicLookup.FindWarhammerType(FullTypeName);
        if (_worldType == null)
        {
            _resolveError = $"Public type not found: {FullTypeName}";
            return;
        }
        if (!typeof(ModSystem).IsAssignableFrom(_worldType))
        {
            _resolveError = $"{FullTypeName} does not inherit ModSystem";
            return;
        }

        _worldProp = _worldType.GetProperty("World", PublicStatic);
        _worldField = _worldType.GetField("World", PublicStatic);
        if (_worldProp == null && _worldField == null)
        {
            _resolveError = $"Missing public static member {FullTypeName}.World";
            return;
        }

        _sceneProp = _worldType.GetProperty("Scene", PublicInstance);
        if (_sceneProp == null || _sceneProp.GetGetMethod(false) == null || _sceneProp.PropertyType != typeof(ChapterScene))
        {
            _resolveError = $"Missing public ChapterScene {FullTypeName}.Scene {{ get; }}";
            return;
        }

        _victoriesProp = _worldType.GetProperty("Victories", PublicInstance);
        if (_victoriesProp == null || _victoriesProp.GetGetMethod(false) == null || _victoriesProp.PropertyType != typeof(byte))
        {
            _resolveError = $"Missing public byte {FullTypeName}.Victories {{ get; }}";
            return;
        }

        _gazeTargetProp = _worldType.GetProperty("GazeTarget", PublicInstance);
        if (_gazeTargetProp == null || _gazeTargetProp.GetGetMethod(false) == null || _gazeTargetProp.PropertyType != typeof(int))
        {
            _resolveError = $"Missing public int {FullTypeName}.GazeTarget {{ get; }}";
            return;
        }
    }

    public static void ResetCache()
    {
        _resolved = false;
        _worldType = null;
        _worldProp = null;
        _worldField = null;
        _sceneProp = null;
        _victoriesProp = null;
        _gazeTargetProp = null;
        _resolveError = null;
    }

    public static bool VerifyContract(out string detail)
    {
        EnsureResolved();
        if (_resolveError != null)
        {
            detail = _resolveError;
            return false;
        }
        object inst = GetWorldInstance();
        if (inst == null)
        {
            detail = $"{FullTypeName}.World returned null";
            return false;
        }
        ChapterScene s = (ChapterScene)_sceneProp.GetValue(inst);
        byte v = (byte)_victoriesProp.GetValue(inst);
        int g = (int)_gazeTargetProp.GetValue(inst);
        string worldKind = _worldProp != null ? "property" : "field";
        detail = $"type={_worldType.FullName}, World=public static {worldKind}, Scene={s.Story}/{s.Phase}, Victories=0x{v:X2}, GazeTarget={g}";
        return true;
    }

    public static object GetWorldInstance()
    {
        EnsureResolved();
        if (_resolveError != null) return null;
        return _worldProp != null ? _worldProp.GetValue(null) : _worldField?.GetValue(null);
    }

    public static ChapterScene Scene
    {
        get
        {
            object inst = GetWorldInstance();
            if (inst == null || _sceneProp == null)
                throw new InvalidOperationException(_resolveError ?? "ChapterWorld.World is null");
            return (ChapterScene)_sceneProp.GetValue(inst);
        }
    }

    public static byte Victories
    {
        get
        {
            object inst = GetWorldInstance();
            if (inst == null || _victoriesProp == null)
                throw new InvalidOperationException(_resolveError ?? "ChapterWorld.World is null");
            return (byte)_victoriesProp.GetValue(inst);
        }
    }

    public static int GazeTarget
    {
        get
        {
            object inst = GetWorldInstance();
            if (inst == null || _gazeTargetProp == null)
                throw new InvalidOperationException(_resolveError ?? "ChapterWorld.World is null");
            return (int)_gazeTargetProp.GetValue(inst);
        }
    }

    public static bool HasVictoryA(byte v) => (v & 1) != 0;
    public static bool HasVictoryC(byte v) => (v & 2) != 0;

    public static object Describe(ChapterScene s)
    {
        int gazeTarget = -1;
        try { gazeTarget = GazeTarget; } catch { }
        return new
        {
            story = s.Story.ToString(),
            phase = s.Phase.ToString(),
            tick = s.Tick,
            age = s.Age,
            phaseStartAge = s.Age - s.Tick,
            center = new[] { MathF.Round(s.Center.X, 1), MathF.Round(s.Center.Y, 1) },
            left = new[] { MathF.Round(s.Left.X, 1), MathF.Round(s.Left.Y, 1) },
            right = new[] { MathF.Round(s.Right.X, 1), MathF.Round(s.Right.Y, 1) },
            leftLife = s.LeftLife,
            rightLife = s.RightLife,
            quota = s.Quota,
            kills = s.Kills,
            bossIndex = s.BossIndex,
            threat = s.Threat,
            focus = new[] { MathF.Round(s.Focus.X, 1), MathF.Round(s.Focus.Y, 1) },
            gazeTick = s.GazeTick,
            gazeTarget,
            breach = s.Breach,
            eruption = new[] { MathF.Round(s.Eruption.X, 1), MathF.Round(s.Eruption.Y, 1) },
            eruptionTick = s.EruptionTick,
            fade = MathF.Round(s.Fade, 3),
            practice = s.Practice
        };
    }
}

internal sealed class ProbeCommandCaller : CommandCaller
{
    public CommandType CommandType => CommandType.Chat;
    public Player Player { get; }
    public List<string> Replies { get; } = new();

    public ProbeCommandCaller(Player player) => Player = player;
    public void Reply(string text, Color color = default) => Replies.Add(text);
}

internal readonly record struct TrophyBaseline(int ItemType, int PreGroundStacks, int PreInventoryStacks)
{
    public int PreTotal => PreGroundStacks + PreInventoryStacks;
}

internal readonly record struct TrophyAudit(
    int PreGroundStacks,
    int PreInventoryStacks,
    int GroundStacks,
    int InventoryStacks,
    int GroundDelta,
    int PickedUpDelta,
    int TotalNew,
    float NearestGroundDist)
{
    public int PreTotal => PreGroundStacks + PreInventoryStacks;
    public bool ExactOneNew => PreTotal == 0 && TotalNew == 1;
    public bool ExactOneOnGround => PreTotal == 0 && GroundDelta == 1 && PickedUpDelta == 0 && TotalNew == 1;
    public string Location => GroundDelta > 0 ? "ground" : PickedUpDelta > 0 ? "inventory" : "none";

    public string Format()
        => $"pre={PreTotal}(g:{PreGroundStacks}/inv:{PreInventoryStacks}), now=(g:{GroundStacks}/inv:{InventoryStacks}), delta=(g:{GroundDelta}/pick:{PickedUpDelta}/total:{TotalNew}), groundDist={MathF.Round(NearestGroundDist, 1)}";
}

internal readonly record struct TileCellState(
    bool HasTile,
    ushort TileType,
    ushort WallType,
    byte LiquidAmount,
    int Slope,
    bool IsHalfBlock,
    bool IsActuated)
{
    public static TileCellState Capture(int x, int y)
    {
        Tile t = Main.tile[x, y];
        return new TileCellState(
            t.HasTile,
            t.TileType,
            t.WallType,
            t.LiquidAmount,
            (int)t.Slope,
            t.IsHalfBlock,
            t.IsActuated);
    }

    public override string ToString()
        => $"tile={(HasTile ? TileType.ToString() : "air")},wall={WallType},liq={LiquidAmount},slope={Slope},half={IsHalfBlock},act={IsActuated}";
}

internal sealed class TileSnapshot
{
    private readonly List<(int X, int Y, TileCellState State)> _samples = new();
    public int SampleCount => _samples.Count;

    public static TileSnapshot CaptureArena(int centerX, int surfaceY)
    {
        var snap = new TileSnapshot();
        var seen = new HashSet<(int, int)>();

        void Add(int x, int y)
        {
            if (!WorldGen.InWorld(x, y, 10)) return;
            if (seen.Add((x, y)))
                snap._samples.Add((x, y, TileCellState.Capture(x, y)));
        }

        // Broad horizontal sweep covering Left (-280px ~ -18t), Center, Right (+280px ~ +18t) and wings
        int[] rows = { surfaceY - 26, surfaceY - 14, surfaceY - 6, surfaceY - 1, surfaceY, surfaceY + 1, surfaceY + 2 };
        for (int dx = -44; dx <= 44; dx += 2)
        {
            foreach (int y in rows)
                Add(centerX + dx, y);
        }

        // Dense 1-tile check around Center, Left tower/turret zone, and Right turret zone
        int[] keyCenters = { centerX, centerX - 18, centerX + 18 };
        foreach (int kx in keyCenters)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                for (int dy = -3; dy <= 2; dy++)
                    Add(kx + dx, surfaceY + dy);
            }
        }

        return snap;
    }

    public bool VerifyUnchanged(out int diffCount, out List<string> diffs, int maxReport = 12)
    {
        diffs = new List<string>();
        diffCount = 0;
        foreach (var (x, y, before) in _samples)
        {
            var after = TileCellState.Capture(x, y);
            if (!before.Equals(after))
            {
                diffCount++;
                if (diffs.Count < maxReport)
                    diffs.Add($"({x},{y}): [{before}] -> [{after}]");
            }
        }
        return diffCount == 0;
    }
}

internal static class FrontHelpers
{
    // Flattens a wide isolated arena using GrayBrick (inert: never grows grass/weeds/vines)
    // so terrain integrity checks have zero vanilla flora noise.
    public static void FlattenArena(int centerX, int surfaceY, int halfW = 105, int skyH = 68, int depth = 6)
    {
        if (!WorldGen.InWorld(centerX, surfaceY, halfW + 15))
            throw new InvalidOperationException($"Arena ({centerX},{surfaceY}) out of world bounds");

        for (int i = centerX - halfW; i <= centerX + halfW; i++)
        {
            for (int j = surfaceY - skyH; j <= surfaceY + depth; j++)
            {
                Tile t = Main.tile[i, j];
                t.ClearEverything();
                if (j >= surfaceY)
                {
                    t.HasTile = true;
                    t.TileType = TileID.GrayBrick;
                }
            }
        }
        for (int i = centerX - halfW + 2; i <= centerX + halfW - 2; i++)
            WorldGen.SquareTileFrame(i, surfaceY);

        for (int dx = -24; dx <= 24; dx += 8)
            WorldGen.PlaceTile(centerX + dx, surfaceY - 1, TileID.Torches, true, true);
    }

    public static void SetDaytime()
    {
        Main.dayTime = true;
        Main.time = 27000;
        Main.raining = false;
        Main.rainTime = 0;
    }

    public static void ClearChatHistory()
    {
        if (!Main.dedServ)
            Main.chatMonitor?.Clear();
    }

    public static bool MatchesLoanSpentMessage(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string expected = Language.GetTextValue("Mods.Warhammer40kMod.Chapters.Spent");
        return !string.IsNullOrEmpty(expected) &&
               expected != "Mods.Warhammer40kMod.Chapters.Spent" &&
               text.Contains(expected, StringComparison.Ordinal);
    }

    public static bool MatchesRefitMessage(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string template = Language.GetTextValue("Mods.Warhammer40kMod.Support.Refit");
        if (string.IsNullOrEmpty(template) || template == "Mods.Warhammer40kMod.Support.Refit")
            return false;
        int brace = template.IndexOf('{');
        string prefix = brace > 0 ? template[..brace] : template;
        return !string.IsNullOrEmpty(prefix) && text.Contains(prefix, StringComparison.Ordinal);
    }

    public static bool MatchesCooldownMessage(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string template = Language.GetTextValue("Mods.Warhammer40kMod.Campaign.Cooldown");
        if (string.IsNullOrEmpty(template) || template == "Mods.Warhammer40kMod.Campaign.Cooldown")
            return false;
        int brace = template.IndexOf('{');
        string prefix = brace > 0 ? template[..brace] : template;
        return !string.IsNullOrEmpty(prefix) && text.Contains(prefix, StringComparison.Ordinal);
    }

    public static bool VerifyLocalizedCulture(string expectedLang, int broodFangType, out string detail)
    {
        string actual = Language.ActiveCulture.Name;
        string fangName = broodFangType > ItemID.None ? Lang.GetItemNameValue(broodFangType) : "";
        string broodTitle = Language.GetTextValue("Mods.Warhammer40kMod.Chapters.Brood");
        bool cultureMatch = string.Equals(actual, expectedLang, StringComparison.OrdinalIgnoreCase);
        bool textMatch = expectedLang switch
        {
            "en-US" => string.Equals(fangName, "Brood Fang", StringComparison.Ordinal) &&
                       !string.IsNullOrWhiteSpace(broodTitle) &&
                       broodTitle != "Mods.Warhammer40kMod.Chapters.Brood" &&
                       broodTitle.All(c => c < 128),
            "zh-Hans" => !string.IsNullOrWhiteSpace(fangName) &&
                         fangName.Any(c => c >= 0x4E00 && c <= 0x9FFF) &&
                         !string.IsNullOrWhiteSpace(broodTitle) &&
                         broodTitle.Any(c => c >= 0x4E00 && c <= 0x9FFF),
            _ => !string.IsNullOrWhiteSpace(fangName)
        };
        detail = $"expected={expectedLang}, actual={actual}, broodFang='{fangName}', broodTitle='{broodTitle}'";
        return cultureMatch && textMatch;
    }

    public static bool TriggerTokenRightClick(Player player, int slot, string expectedItemName, out string detail)
    {
        player.selectedItem = slot;
        Item held = player.HeldItem;
        if (held == null || held.IsAir || held.ModItem?.Name != expectedItemName)
        {
            detail = $"Slot {slot} held='{held?.ModItem?.Name ?? held?.Name ?? "air"}', expected='{expectedItemName}'";
            return false;
        }
        player.itemAnimation = 0;
        player.itemTime = 0;
        player.altFunctionUse = 2;
        bool? used;
        try
        {
            used = held.ModItem.UseItem(player);
        }
        finally
        {
            player.altFunctionUse = 0;
        }
        detail = $"slot={slot}, item={expectedItemName}, useItem={used}";
        return true;
    }

    // Use the same FNA key state and tML keyboard bindings the local player
    // reads. Never invoke a private deploy, eject or network handler.
    public static void KnightKey(bool down)
    {
        Main.keyState = down ? new Microsoft.Xna.Framework.Input.KeyboardState(Microsoft.Xna.Framework.Input.Keys.V)
            : new Microsoft.Xna.Framework.Input.KeyboardState();
        var status = Terraria.GameInput.PlayerInput.Triggers.Current.KeyStatus;
        if (status.ContainsKey("Warhammer40kMod/Eject")) status["Warhammer40kMod/Eject"] = false;
        if (down && Terraria.GameInput.PlayerInput.CurrentProfile.InputModes.TryGetValue(Terraria.GameInput.InputMode.Keyboard, out var kb))
            kb.Processkey(Terraria.GameInput.PlayerInput.Triggers.Current, "V", Terraria.GameInput.InputMode.Keyboard);
    }

    public static bool RunWh40kCommand(Player player, string verb, out List<string> replies)
    {
        replies = new List<string>();
        var cmd = ModLoader.GetMod("Warhammer40kMod").GetContent<WarhammerCommand>().FirstOrDefault();
        if (cmd == null)
        {
            replies.Add("WarhammerCommand not found");
            return false;
        }
        var caller = new ProbeCommandCaller(player);
        string[] args = verb.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        cmd.Action(caller, "/wh40k " + verb, args);
        replies = caller.Replies;
        return true;
    }

    // Legal lethal hit via vanilla Player.ApplyDamageToNPC (handles HitInfo, StrikeNPC,
    // playerInteraction, OnKill, NPCLoot, and multiplayer SendStrikeNPC synchronization).
    public static bool LegalStrikeNpc(Player attacker, NPC npc, int minDamage = 30000)
    {
        if (attacker == null || !attacker.active || npc == null || !npc.active || npc.life <= 0)
            return false;
        if (npc.dontTakeDamage || npc.immortal)
            return false;
        int damage = Math.Max(minDamage, npc.life + npc.defense * 3 + 1000);
        attacker.ApplyDamageToNPC(npc, damage, 0f, 1, crit: false, damageType: DamageClass.Generic, damageVariation: false);
        return true;
    }

    public static NPC FindBossNpc(ChapterScene s, string expectedName, out bool bossIndexMatched)
    {
        bossIndexMatched = false;
        if (s.BossIndex >= 0 && s.BossIndex < Main.maxNPCs)
        {
            NPC byIndex = Main.npc[s.BossIndex];
            if (byIndex.active && byIndex.ModNPC?.Name == expectedName)
            {
                bossIndexMatched = true;
                return byIndex;
            }
        }
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC?.Name == expectedName)
                return n;
        }
        return null;
    }

    public static List<NPC> FindSiegeFormationNpcs(Vector2 center, float maxDist = 2800f)
    {
        var list = new List<NPC>();
        float maxSq = maxDist * maxDist;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.friendly || n.townNPC || n.life <= 0) continue;
            if (n.ModNPC?.Mod?.Name != "Warhammer40kMod") continue;
            string name = n.ModNPC.Name;
            if (name is "LordOfChange" or "HiveTyrant" or "MirrorShard") continue;
            if (n.DistanceSQ(center) > maxSq) continue;
            list.Add(n);
        }
        return list;
    }

    public static int CountInventoryItem(Player player, int itemType)
    {
        if (player == null || !player.active || itemType <= ItemID.None) return 0;
        int total = 0;
        for (int i = 0; i < 58; i++)
        {
            Item it = player.inventory[i];
            if (!it.IsAir && it.type == itemType)
                total += it.stack;
        }
        return total;
    }

    public static int CountGroundItemStacks(int itemType, Vector2 center, out float nearestDist)
    {
        nearestDist = -1f;
        if (itemType <= ItemID.None) return 0;
        int total = 0;
        float best = float.MaxValue;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item item = Main.item[i];
            if (item != null && item.active && item.type == itemType && item.stack > 0)
            {
                total += item.stack;
                float d = Vector2.Distance(item.Center, center);
                if (d < best) best = d;
            }
        }
        if (best < float.MaxValue) nearestDist = best;
        return total;
    }

    public static TrophyBaseline CaptureTrophyBaseline(int itemType, Player localPlayer, bool checkAllPlayers)
    {
        int ground = CountGroundItemStacks(itemType, Vector2.Zero, out _);
        int inv = 0;
        if (checkAllPlayers)
        {
            foreach (Player p in Main.ActivePlayers)
                inv += CountInventoryItem(p, itemType);
        }
        else if (localPlayer != null)
        {
            inv = CountInventoryItem(localPlayer, itemType);
        }
        return new TrophyBaseline(itemType, ground, inv);
    }

    public static TrophyAudit AuditTrophy(
        TrophyBaseline baseline,
        Player localPlayer,
        Vector2 center,
        bool checkAllPlayers)
    {
        int ground = CountGroundItemStacks(baseline.ItemType, center, out float nearestDist);
        int inv = 0;
        if (checkAllPlayers)
        {
            foreach (Player p in Main.ActivePlayers)
                inv += CountInventoryItem(p, baseline.ItemType);
        }
        else if (localPlayer != null)
        {
            inv = CountInventoryItem(localPlayer, baseline.ItemType);
        }
        int groundDelta = ground - baseline.PreGroundStacks;
        int pickedUpDelta = inv - baseline.PreInventoryStacks;
        return new TrophyAudit(
            baseline.PreGroundStacks,
            baseline.PreInventoryStacks,
            ground,
            inv,
            groundDelta,
            pickedUpDelta,
            groundDelta + pickedUpDelta,
            nearestDist);
    }

    // Public-only ImperialKnight detection via vanilla Player.mount + public ModMount type.
    public static bool IsKnightMounted(Player player, int imperialKnightMountType)
    {
        return player != null &&
               player.active &&
               imperialKnightMountType >= 0 &&
               player.mount != null &&
               player.mount.Active &&
               player.mount.Type == imperialKnightMountType;
    }

    public static object[] SummarizeActiveWarhammerNpcs(int maxCount = 12)
    {
        var list = new List<object>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC?.Mod?.Name != "Warhammer40kMod") continue;
            list.Add(new
            {
                who = n.whoAmI,
                name = n.ModNPC.Name,
                life = n.life,
                lifeMax = n.lifeMax,
                dontTakeDamage = n.dontTakeDamage,
                x = MathF.Round(n.Center.X, 1),
                y = MathF.Round(n.Center.Y, 1),
                boss = n.boss
            });
            if (list.Count >= maxCount) break;
        }
        return list.ToArray();
    }
}

internal sealed class CheckEntry
{
    public string id { get; set; }
    public string status { get; set; } // "pass" | "fail"
    public string detail { get; set; }
}

public sealed class FrontGuard : ModSystem
{
    internal static FrontGuard Instance;
    internal string JobDir { get; private set; }
    internal string RunDir { get; private set; }
    internal string Mode { get; private set; } // prep_players | single | single_reload | outdoors | combat_a/c | sustained | duo_host | duo_p1 | duo_p2
    internal string ExpectedLang { get; private set; }
    internal bool Active => JobDir != null;
    internal bool IsPrep => Mode == "prep_players";
    internal bool IsSingle => Mode is "single" or "single_reload" or "outdoors" || IsCombat;
    internal bool IsCombat => Mode is "combat_a" or "combat_c" or "sustained";
    internal bool IsDuoHost => Mode == "duo_host";
    internal bool IsDuoP1 => Mode == "duo_p1";
    internal bool IsDuoP2 => Mode == "duo_p2";
    internal bool IsDuo => IsDuoHost || IsDuoP1 || IsDuoP2;

    internal bool Done;
    internal readonly List<string> Stills = new();
    internal readonly List<CheckEntry> Checks = new();
    internal readonly List<string> TestAids = new();
    private readonly Queue<string> _stillQueue = new();
    private readonly HashSet<string> _stillNamesQueued = new(StringComparer.Ordinal);
    private int _menuTicks;
    private bool _prepDone;

    private On_RemadeChatMonitor.hook_AddNewMessage _clientChatHook;
    private On_ChatHelper.hook_SendChatMessageToClient _serverChatHook;

    public override void Load()
    {
        ChapterApi.ResetCache();

        string job = Environment.GetEnvironmentVariable("FRONTCHECK_JOB_DIR");
        string run = Environment.GetEnvironmentVariable("FRONTCHECK_RUN_DIR");
        string key = Environment.GetEnvironmentVariable("FRONTCHECK_KEY");
        string mode = Environment.GetEnvironmentVariable("FRONTCHECK_MODE");
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(run) || key?.Length != 40 || string.IsNullOrEmpty(mode))
            return;

        var jobInfo = new DirectoryInfo(job);
        if (!jobInfo.Name.StartsWith("frontcheck-", StringComparison.Ordinal) ||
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
        ExpectedLang = Environment.GetEnvironmentVariable("FRONTCHECK_LANG") ?? "zh-Hans";
        Instance = this;
        Directory.CreateDirectory(RunDir);
        Directory.CreateDirectory(Path.Combine(RunDir, "stills"));

        if (!Main.dedServ)
        {
            Main.OnPostDraw += OnPostDraw;
            _clientChatHook = OnClientChatMessage;
            On_RemadeChatMonitor.AddNewMessage += _clientChatHook;
        }
        else
        {
            _serverChatHook = OnServerChatMessageToClient;
            On_ChatHelper.SendChatMessageToClient += _serverChatHook;
        }

        Log("load", new
        {
            mode = Mode,
            netMode = Main.netMode,
            dedServ = Main.dedServ,
            lang = ExpectedLang,
            activeCulture = Language.ActiveCulture.Name,
            modVersion = ModLoader.GetMod("Warhammer40kMod").Version.ToString()
        });
    }

    public override void Unload()
    {
        if (JobDir != null)
        {
            if (!Main.dedServ)
            {
                Main.OnPostDraw -= OnPostDraw;
                if (_clientChatHook != null)
                    On_RemadeChatMonitor.AddNewMessage -= _clientChatHook;
            }
            else if (_serverChatHook != null)
            {
                On_ChatHelper.SendChatMessageToClient -= _serverChatHook;
            }
        }
        _clientChatHook = null;
        _serverChatHook = null;
        ChapterApi.ResetCache();
        Instance = null;
    }

    private void OnClientChatMessage(
        On_RemadeChatMonitor.orig_AddNewMessage orig,
        RemadeChatMonitor self,
        string text,
        Color color,
        int widthLimitInPixels)
    {
        orig(self, text, color, widthLimitInPixels);
        if (!Active || Done || string.IsNullOrEmpty(text)) return;
        SingleFrontLab.Current?.OnChatMessage(text);
        DuoFrontLab.Current?.OnChatMessage(Main.myPlayer, text);
        AtlasDuoLab.Current?.OnChatMessage(Main.myPlayer, text);
    }

    private void OnServerChatMessageToClient(
        On_ChatHelper.orig_SendChatMessageToClient orig,
        NetworkText text,
        Color color,
        int playerId)
    {
        if (Active && !Done && text != null)
        {
            string rendered = text.ToString();
            if (!string.IsNullOrEmpty(rendered))
            {
                Log("server_tell", new { playerId, rendered, spent = FrontHelpers.MatchesLoanSpentMessage(rendered) });
                DuoFrontLab.Current?.OnChatMessage(playerId, rendered);
                AtlasDuoLab.Current?.OnChatMessage(playerId, rendered);
            }
        }
        orig(text, color, playerId);
    }

    public override void PostUpdateEverything()
    {
        // Clear accumulated vanilla chat lines right before a queued still is rendered,
        // without ever hiding ChapterHud, boss bars, or any gameplay UI.
        if (Active && !Done && !Main.dedServ && !Main.gameMenu && _stillQueue.Count > 0)
            FrontHelpers.ClearChatHistory();
    }

    internal void RegisterTestAid(string description)
    {
        if (!TestAids.Contains(description))
            TestAids.Add(description);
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

    internal void WriteHeartbeat(string stage, int tick, object detail)
    {
        if (RunDir == null) return;
        try
        {
            var doc = new
            {
                ts = DateTime.UtcNow.ToString("O"),
                mode = Mode,
                stage,
                tick,
                checksPassed = Checks.Count(c => c.status == "pass"),
                checksFailed = Checks.Count(c => c.status == "fail"),
                stillsCaptured = Stills.Count,
                detail
            };
            File.WriteAllText(
                Path.Combine(RunDir, "last_state.json"),
                JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
            );
        }
        catch { /* Diagnostic heartbeat must never disrupt test execution. */ }
    }

    internal void RecordCheck(string id, bool ok, string detail)
    {
        string status = ok ? "pass" : "fail";
        Checks.Add(new CheckEntry { id = id, status = status, detail = detail });
        Log("check", new { id, status, detail });
    }

    internal void RequestStill(string name, bool allowDuplicate = false)
    {
        if (Main.dedServ || Done || string.IsNullOrWhiteSpace(name)) return;
        if (!allowDuplicate && !_stillNamesQueued.Add(name)) return;
        FrontHelpers.ClearChatHistory();
        _stillQueue.Enqueue(name);
    }

    internal bool HasPendingStills => _stillQueue.Count > 0;

    internal void WriteResult(bool passed, string reason, object extra = null)
    {
        if (Done) return;
        Done = true;
        int failed = Checks.Count(c => c.status == "fail");
        int passedCount = Checks.Count(c => c.status == "pass");
        string modVer = ModLoader.GetMod("Warhammer40kMod").Version.ToString();
        bool finalPass = passed && failed == 0;
        var doc = new
        {
            mode = Mode,
            modVersion = modVer,
            passed = finalPass,
            reason,
            summary = new { passed = passedCount, failed },
            testAids = TestAids,
            checks = Checks,
            stills = Stills,
            extra
        };
        File.WriteAllText(
            Path.Combine(RunDir, "result.json"),
            JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }) + "\n"
        );
        Log("result", new { passed = finalPass, reason, passedCount, failed, stills = Stills.Count });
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
                SingleFrontLab.Current?.OnMenuTick();

            // Keep isolated test window ticking when unfocused without stealing OS focus.
            if (!Main.gameMenu && !Main.instance.IsActive)
                typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance, true);

            if (!Main.gameMenu && _stillQueue.Count > 0)
            {
                string next = _stillQueue.Dequeue();
                CaptureStill(next);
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
