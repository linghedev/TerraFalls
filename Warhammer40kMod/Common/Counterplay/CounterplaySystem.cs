using System;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Counterplay;

/// <summary>
/// Registers independent bindable keybinds for Power Armor Counterplay:
/// - PowerParry (default X): Active precision parry opening a melee riposte window.
/// - VectorEvade (default Z): 8-way short-burst vector evade (tile-collision clamped).
/// Avoids all existing 1.1.0 bindings (O/K/G/V, double-tap Dash, Down+Jump Dive).
/// Keyboard &amp; Gamepad rebind/clear tracking is handled uniformly by KeyLabels.TrackedKeys.
/// </summary>
public sealed class CounterplaySystem : ModSystem
{
    internal const string ParryKeyName = nameof(Warhammer40kMod) + "/PowerParry";
    internal const string EvadeKeyName = nameof(Warhammer40kMod) + "/VectorEvade";

    internal static ModKeybind ParryKey { get; private set; }
    internal static ModKeybind EvadeKey { get; private set; }

    public static string ParryKeyLabel => KeyLabels.Format(ParryKeyName, "X");
    public static string EvadeKeyLabel => KeyLabels.Format(EvadeKeyName, "Z");

    public override void Load()
    {
        ParryKey = KeybindLoader.RegisterKeybind(Mod, "PowerParry", "X");
        EvadeKey = KeybindLoader.RegisterKeybind(Mod, "VectorEvade", "Z");
    }

    public override void Unload()
    {
        ParryKey = null;
        EvadeKey = null;
    }
}

/// <summary>
/// Bilingual localization lookup backed by Common.Systems.Words.Text, with safe fallbacks
/// matching production/ThreeFronts/Counterplay.json prior to main-integration HJSON merge.
/// </summary>
internal static class CounterplayText
{
    internal static string Get(string key, string zhFallback, string enFallback, params object[] args)
    {
        if (Language.Exists(Words.Root + key))
            return Words.Text(key, args);

        bool zh = Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;
        string template = zh ? zhFallback : enFallback;
        return args is { Length: > 0 } ? string.Format(template, args) : template;
    }
}
