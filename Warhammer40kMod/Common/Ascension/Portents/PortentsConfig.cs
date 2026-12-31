using System.ComponentModel;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Server-side configuration controlling whether opt-in vanilla-world-linked
/// Portents are enabled and who may arm, disarm, or cancel them on private worlds.
/// </summary>
public sealed class PortentsServerConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ServerSide;

    /// <summary>
    /// Master switch for the Portents system. Turn off on private builder worlds
    /// to prevent any Portent from arming or triggering.
    /// </summary>
    [DefaultValue(true)]
    public bool EnableWorldPortents = true;

    /// <summary>
    /// When false on a multiplayer server, only the local host (localhost client)
    /// may arm, opt out, trigger, or cancel Portents.
    /// </summary>
    [DefaultValue(true)]
    public bool AllowNonHostToggles = true;

    /// <summary>
    /// When true, armed Portents automatically raise an omen once their time,
    /// location, and progression conditions are met. Turn off to require explicit
    /// field engagement (Channel 10 Action 3) after opting in.
    /// </summary>
    [DefaultValue(true)]
    public bool AutoTriggerWhenArmed = true;
}

internal static class PortentsPermissions
{
    internal static PortentsServerConfig Config => ModContent.GetInstance<PortentsServerConfig>();

    internal static bool Enabled => Config is null or { EnableWorldPortents: true };

    internal static bool AutoTrigger => Enabled && (Config is null or { AutoTriggerWhenArmed: true });

    internal static bool CanToggle(Player p, out string denialKey)
    {
        denialKey = null;
        if (!Enabled)
        {
            denialKey = "Ascension.Portents.DisabledByServer";
            return false;
        }

        if (Main.netMode != NetmodeID.Server)
            return true;

        if (Config is null || Config.AllowNonHostToggles)
            return true;

        if (p != null && (uint)p.whoAmI < Netplay.Clients.Length)
        {
            var client = Netplay.Clients[p.whoAmI];
            if (client?.Socket?.GetRemoteAddress()?.IsLocalHost() == true)
                return true;
        }

        denialKey = "Ascension.Portents.HostOnly";
        return false;
    }
}
