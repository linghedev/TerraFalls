using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent.UI.States;
using Terraria.GameInput;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.UI;

/// <summary>
/// Safe, zero-exception, zero-reflection lookup for ModKeybind display labels and live binding state.
///
/// In tModLoader 1.4.4, KeyConfiguration.SetupKeys() initializes every registered ModKeybind with
/// an empty List&lt;string&gt;() and does not auto-populate ModKeybind.DefaultBinding on first launch,
/// while KeyConfiguration.WritePreferences() omits empty lists when writing input profiles.json.
///
/// KeyLabels distinguishes:
/// - Uninitialized: profile/mode/key not yet hydrated by PlayerInput.ReInitialize().
/// - DefaultFallback: KeyStatus[fullName] is [] on an untouched profile (falls back to defaultKey).
/// - Bound: KeyStatus[fullName] contains a valid assigned key (uses tML Triggers only; defaultKey
///   will not falsely trigger when rebound).
/// - Cleared: binding was explicitly cleared in-session (Bound -> []), explicitly set to empty/"None",
///   or explicitly present as [] in Main.InputProfiles in memory (displays "未绑定"/"Unbound" and
///   suppresses defaultKey fallback).
/// </summary>
internal static class KeyLabels
{
    internal enum BindingState
    {
        /// <summary>Keybind or current input profile entry has not been initialized yet.</summary>
        Uninitialized,

        /// <summary>KeyStatus entry exists as [] from tML SetupKeys and has not been bound or cleared.</summary>
        DefaultFallback,

        /// <summary>Input profile entry exists and has at least one assigned key.</summary>
        Bound,

        /// <summary>Input profile entry was explicitly cleared by the player.</summary>
        Cleared
    }

    private sealed class ProfileState
    {
        public readonly HashSet<string> SeenBoundKeyboard = new(StringComparer.Ordinal);
        public readonly HashSet<string> ClearedKeyboard = new(StringComparer.Ordinal);
        public readonly HashSet<string> SeenBoundGamepad = new(StringComparer.Ordinal);
        public readonly HashSet<string> ClearedGamepad = new(StringComparer.Ordinal);

        public HashSet<string> SeenSet(InputMode mode) =>
            mode == InputMode.XBoxGamepad ? SeenBoundGamepad : SeenBoundKeyboard;

        public HashSet<string> ClearedSet(InputMode mode) =>
            mode == InputMode.XBoxGamepad ? ClearedGamepad : ClearedKeyboard;
    }

    private const string ModKeyPrefix = nameof(Warhammer40kMod) + "/";

    private static readonly string[] TrackedKeys =
    {
        ModKeyPrefix + "LegionArt",
        ModKeyPrefix + "LegionCodex",
        ModKeyPrefix + "Eject",
        ModKeyPrefix + "DebugPanel",
        ModKeyPrefix + "PowerParry",
        ModKeyPrefix + "VectorEvade",
        ModKeyPrefix + "WarAtlas",
        ModKeyPrefix + "BattleAction",
        ModKeyPrefix + "ApothecarySkill",
        ModKeyPrefix + "ApothecaryPanel",
    };

    private static ConditionalWeakTable<PlayerInputProfile, ProfileState> _profiles = new();
    private static readonly Dictionary<string, ProfileState> _loadedSeeds = new(StringComparer.Ordinal);
    private static PlayerInputProfile _lastProfile;
    private static ProfileState _lastState;

    private static bool IsValidKeyToken(string raw) =>
        !string.IsNullOrWhiteSpace(raw) && !string.Equals(raw.Trim(), "None", StringComparison.OrdinalIgnoreCase);

    private static ProfileState GetProfileState(PlayerInputProfile profile)
    {
        if (profile == null)
            return null;

        if (ReferenceEquals(profile, _lastProfile) && _lastState != null)
            return _lastState;

        if (!_profiles.TryGetValue(profile, out ProfileState state))
        {
            state = new ProfileState();
            SeedProfileState(profile, state);
            _profiles.Add(profile, state);
        }

        _lastProfile = profile;
        _lastState = state;
        return state;
    }

    /// <summary>
    /// Captures explicit empty ("key": []) and non-empty mod entries from Main.InputProfiles
    /// right when tML loads input profiles.json (before any later PlayerInput.Save() strips empty lists).
    /// Zero disk I/O; never modifies or saves player input profiles.
    /// </summary>
    internal static void OnProfilesLoaded(Preferences prefs)
    {
        if (prefs == null)
            return;

        List<string> keys = prefs.GetAllKeys();
        if (keys == null)
            return;

        for (int i = 0; i < keys.Count; i++)
        {
            string profileName = keys[i];
            if (string.IsNullOrEmpty(profileName) || string.Equals(profileName, "Selected Profile", StringComparison.Ordinal))
                continue;

            object rawProfile = prefs.Get<object>(profileName, null);
            if (rawProfile == null)
                continue;

            if (!_loadedSeeds.TryGetValue(profileName, out ProfileState seed))
            {
                seed = new ProfileState();
                SeedFromPreferences(rawProfile, seed);
                if (seed.SeenBoundKeyboard.Count > 0 || seed.ClearedKeyboard.Count > 0
                    || seed.SeenBoundGamepad.Count > 0 || seed.ClearedGamepad.Count > 0)
                {
                    _loadedSeeds[profileName] = seed;
                }
            }
            else
            {
                SeedFromPreferences(rawProfile, seed);
            }
        }
    }

    /// <summary>
    /// Seeds a newly observed PlayerInputProfile once from cached OnLoad seeds / Main.InputProfiles
    /// (already in RAM, zero disk I/O) and current KeyStatus. Never modifies or saves player input profiles.
    /// </summary>
    private static void SeedProfileState(PlayerInputProfile profile, ProfileState state)
    {
        if (!string.IsNullOrEmpty(profile.Name) && _loadedSeeds.TryGetValue(profile.Name, out ProfileState loadedSeed))
        {
            state.SeenBoundKeyboard.UnionWith(loadedSeed.SeenBoundKeyboard);
            state.ClearedKeyboard.UnionWith(loadedSeed.ClearedKeyboard);
            state.SeenBoundGamepad.UnionWith(loadedSeed.SeenBoundGamepad);
            state.ClearedGamepad.UnionWith(loadedSeed.ClearedGamepad);
        }

        if (Main.InputProfiles != null && !string.IsNullOrEmpty(profile.Name))
        {
            object rawProfile = Main.InputProfiles.Get<object>(profile.Name, null);
            SeedFromPreferences(rawProfile, state);
        }

        SeedFromKeyConfig(profile, InputMode.Keyboard, state);
        SeedFromKeyConfig(profile, InputMode.XBoxGamepad, state);
    }

    private static void SeedFromPreferences(object rawProfile, ProfileState state)
    {
        if (rawProfile == null)
            return;

        if (rawProfile is IDictionary<string, object> dict)
        {
            SeedFromPreferencesDict(dict, "Mouse And Keyboard", InputMode.Keyboard, state);
            SeedFromPreferencesDict(dict, "Gamepad", InputMode.XBoxGamepad, state);
            return;
        }

        string json = rawProfile.ToString();
        if (string.IsNullOrWhiteSpace(json) || json[0] != '{')
            return;

        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            return;

        SeedFromJsonSection(doc.RootElement, "Mouse And Keyboard", InputMode.Keyboard, state);
        SeedFromJsonSection(doc.RootElement, "Gamepad", InputMode.XBoxGamepad, state);
    }

    private static void SeedFromPreferencesDict(
        IDictionary<string, object> dict, string sectionName, InputMode mode, ProfileState state)
    {
        if (!dict.TryGetValue(sectionName, out object section) || section == null)
            return;

        if (section is IDictionary<string, List<string>> secDict)
        {
            foreach (var kv in secDict)
            {
                if (!kv.Key.StartsWith(ModKeyPrefix, StringComparison.Ordinal))
                    continue;
                RecordSeededList(kv.Key, kv.Value, mode, state);
            }
            return;
        }

        string json = section.ToString();
        if (string.IsNullOrWhiteSpace(json) || json[0] != '{')
            return;

        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind == JsonValueKind.Object)
            SeedFromJsonObject(doc.RootElement, mode, state);
    }

    private static void SeedFromJsonSection(
        JsonElement root, string sectionName, InputMode mode, ProfileState state)
    {
        if (root.TryGetProperty(sectionName, out JsonElement section) && section.ValueKind == JsonValueKind.Object)
            SeedFromJsonObject(section, mode, state);
    }

    private static void SeedFromJsonObject(JsonElement section, InputMode mode, ProfileState state)
    {
        foreach (JsonProperty prop in section.EnumerateObject())
        {
            if (!prop.Name.StartsWith(ModKeyPrefix, StringComparison.Ordinal))
                continue;
            if (prop.Value.ValueKind != JsonValueKind.Array)
                continue;

            bool hasValid = false;
            foreach (JsonElement item in prop.Value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && IsValidKeyToken(item.GetString()))
                {
                    hasValid = true;
                    break;
                }
            }

            if (hasValid)
            {
                state.SeenSet(mode).Add(prop.Name);
                state.ClearedSet(mode).Remove(prop.Name);
            }
            else
            {
                // Explicitly listed as [] or ["None"] in input profiles.json.
                state.ClearedSet(mode).Add(prop.Name);
            }
        }
    }

    private static void RecordSeededList(string key, List<string> list, InputMode mode, ProfileState state)
    {
        if (list == null)
            return;

        bool hasValid = false;
        for (int i = 0; i < list.Count; i++)
        {
            if (IsValidKeyToken(list[i]))
            {
                hasValid = true;
                break;
            }
        }

        if (hasValid)
        {
            state.SeenSet(mode).Add(key);
            state.ClearedSet(mode).Remove(key);
        }
        else
        {
            state.ClearedSet(mode).Add(key);
        }
    }

    private static void SeedFromKeyConfig(PlayerInputProfile profile, InputMode mode, ProfileState state)
    {
        if (profile?.InputModes == null
            || !profile.InputModes.TryGetValue(mode, out KeyConfiguration config)
            || config?.KeyStatus == null)
        {
            return;
        }

        for (int i = 0; i < TrackedKeys.Length; i++)
        {
            string key = TrackedKeys[i];
            if (!config.KeyStatus.TryGetValue(key, out List<string> bindings) || bindings == null || bindings.Count == 0)
                continue;

            bool hasValid = false;
            for (int j = 0; j < bindings.Count; j++)
            {
                if (IsValidKeyToken(bindings[j]))
                {
                    hasValid = true;
                    break;
                }
            }

            if (hasValid)
            {
                state.SeenSet(mode).Add(key);
                state.ClearedSet(mode).Remove(key);
            }
            else
            {
                state.ClearedSet(mode).Add(key);
            }
        }
    }

    internal static void SyncTrackedKeys()
    {
        for (int i = 0; i < TrackedKeys.Length; i++)
        {
            string key = TrackedKeys[i];
            TryGetAssignedKey(key, InputMode.Keyboard, out _);
            TryGetAssignedKey(key, InputMode.XBoxGamepad, out _);
        }
    }

    internal static void ResetCache()
    {
        _profiles = new ConditionalWeakTable<PlayerInputProfile, ProfileState>();
        _loadedSeeds.Clear();
        _lastProfile = null;
        _lastState = null;
    }

    private static BindingState TryGetAssignedKey(string fullName, InputMode mode, out string assignedKey)
    {
        assignedKey = null;
        if (string.IsNullOrEmpty(fullName))
            return BindingState.Uninitialized;

        PlayerInputProfile profile = PlayerInput.CurrentProfile;
        if (profile?.InputModes == null
            || !profile.InputModes.TryGetValue(mode, out KeyConfiguration config)
            || config?.KeyStatus == null)
        {
            return BindingState.Uninitialized;
        }

        if (!config.KeyStatus.TryGetValue(fullName, out List<string> bindings) || bindings == null)
            return BindingState.Uninitialized;

        ProfileState state = GetProfileState(profile);
        var seen = state.SeenSet(mode);
        var cleared = state.ClearedSet(mode);

        if (bindings.Count > 0)
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                string raw = bindings[i];
                if (IsValidKeyToken(raw))
                {
                    assignedKey = raw.Trim();
                    seen.Add(fullName);
                    cleared.Remove(fullName);
                    return BindingState.Bound;
                }
            }

            cleared.Add(fullName);
            return BindingState.Cleared;
        }

        if (cleared.Contains(fullName) || seen.Contains(fullName))
        {
            cleared.Add(fullName);
            return BindingState.Cleared;
        }

        return BindingState.DefaultFallback;
    }

    /// <summary>
    /// Formats a ModKeybind for HUD, UI, and chat prompts without throwing:
    /// - Bound: returns the active assigned key name (e.g. "G", "Mouse3", "RightShoulder").
    /// - Untouched clean profile (Uninitialized or DefaultFallback): returns <paramref name="defaultKey"/>.
    /// - Explicitly cleared binding: returns localized "未绑定" / "Unbound".
    /// </summary>
    internal static string Format(string fullName, string defaultKey)
    {
        if (PlayerInput.UsingGamepad)
        {
            BindingState gpState = TryGetAssignedKey(fullName, InputMode.XBoxGamepad, out string gpAssigned);
            if (gpState == BindingState.Bound)
                return gpAssigned;
            if (gpState == BindingState.Cleared)
                return UnboundLabel();
        }

        BindingState kbState = TryGetAssignedKey(fullName, InputMode.Keyboard, out string kbAssigned);
        if (kbState == BindingState.Bound)
            return kbAssigned;

        if (kbState == BindingState.Cleared)
            return UnboundLabel();

        return string.IsNullOrWhiteSpace(defaultKey) ? UnboundLabel() : defaultKey;
    }

    /// <summary>
    /// Safe key-down helper for ModKeybind that avoids KeyNotFoundException on uninitialized profiles,
    /// supports keyboard, mouse buttons, and gamepad triggers via PlayerInput.Triggers,
    /// falls back to <paramref name="defaultKey"/> only when untouched (Uninitialized/DefaultFallback),
    /// and respects explicit rebinding and clearing.
    /// </summary>
    internal static bool IsDown(string fullName, Keys defaultKey)
    {
        if (string.IsNullOrEmpty(fullName))
            return false;

        var triggers = PlayerInput.Triggers?.Current?.KeyStatus;
        if (triggers != null && triggers.TryGetValue(fullName, out bool down) && down)
        {
            TryGetAssignedKey(fullName, InputMode.Keyboard, out _);
            TryGetAssignedKey(fullName, InputMode.XBoxGamepad, out _);
            return true;
        }

        BindingState kbState = TryGetAssignedKey(fullName, InputMode.Keyboard, out _);
        if (kbState != BindingState.Uninitialized && kbState != BindingState.DefaultFallback)
            return false;

        if (defaultKey == Keys.None || PlayerInput.CurrentlyRebinding)
            return false;

        return Main.keyState.IsKeyDown(defaultKey);
    }

    internal static string UnboundLabel()
    {
        bool zh = Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;
        return zh ? "未绑定" : "Unbound";
    }
}

[Autoload(Side = ModSide.Client)]
internal sealed class KeyLabelsSystem : ModSystem
{
    public override void Load()
    {
        KeyLabels.ResetCache();
        PlayerInput.OnBindingChange += KeyLabels.SyncTrackedKeys;
        if (Main.InputProfiles != null)
        {
            KeyLabels.OnProfilesLoaded(Main.InputProfiles);
            Main.InputProfiles.OnLoad += KeyLabels.OnProfilesLoaded;
        }
    }

    public override void Unload()
    {
        PlayerInput.OnBindingChange -= KeyLabels.SyncTrackedKeys;
        if (Main.InputProfiles != null)
            Main.InputProfiles.OnLoad -= KeyLabels.OnProfilesLoaded;
        KeyLabels.ResetCache();
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        bool inControls = Main.gameMenu
            ? Main.MenuUI?.CurrentState is UIManageControls
            : Main.inFancyUI && Main.InGameUI?.CurrentState is UIManageControls;
        if (inControls)
            KeyLabels.SyncTrackedKeys();
    }
}
