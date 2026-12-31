using System;
using System.ComponentModel;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public enum VistasCompassMode : byte
{
    Auto = 0,
    Always = 1,
    Off = 2
}

/// <summary>
/// Client-side presentation and accessibility configuration for landmark atmospherics,
/// sky silhouettes, world markers, minimalist discovery toasts, and wayfinder readout.
/// Coordinates with BattleOptions (ShowBattleSky / ReduceFlashes) without modifying gameplay.
/// </summary>
public sealed class VistasConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [DefaultValue(true)]
    public bool EnableAtmospherics = true;

    [DefaultValue(true)]
    public bool ShowLandmarkSky = true;

    [DefaultValue(false)]
    public bool LowEffectsMode = false;

    [DefaultValue(true)]
    public bool ShowWorldMarkers = true;

    [DefaultValue(true)]
    public bool ShowDiscoveryToast = true;

    [DefaultValue(VistasCompassMode.Auto)]
    public VistasCompassMode CompassMode = VistasCompassMode.Auto;

    [Range(0, 100), DefaultValue(85)]
    public int AtmosphereIntensity = 85;
}

internal static class VistasOptions
{
    internal static VistasConfig Config => ModContent.GetInstance<VistasConfig>();

    internal static bool AtmosphericsEnabled => !Main.dedServ && (Config?.EnableAtmospherics ?? true);

    internal static bool SkyEnabled => !Main.dedServ
        && (Config?.ShowLandmarkSky ?? true)
        && (BattleEffects.Options?.ShowBattleSky ?? true);

    internal static bool LowEffects => !Main.dedServ
        && ((Config?.LowEffectsMode ?? false) || BattleEffects.Reduced);

    internal static bool MarkersEnabled => !Main.dedServ && (Config?.ShowWorldMarkers ?? true);

    internal static bool ToastEnabled => !Main.dedServ && (Config?.ShowDiscoveryToast ?? true);

    internal static VistasCompassMode Compass => Main.dedServ
        ? VistasCompassMode.Off
        : (Config?.CompassMode ?? VistasCompassMode.Auto);

    internal static float IntensityScale => Math.Clamp((Config?.AtmosphereIntensity ?? 85) / 100f, 0f, 1f);

    internal static float FlashScale => LowEffects ? 0.42f : BattleEffects.Flash;
}
