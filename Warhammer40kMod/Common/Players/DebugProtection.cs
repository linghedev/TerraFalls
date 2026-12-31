using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Players;

public class DebugProtection : ModPlayer
{
    private bool _enabled;
    internal bool Active => _enabled && Main.netMode == NetmodeID.SinglePlayer && Player.whoAmI == Main.myPlayer;

    private bool _testFlight;
    internal bool TestFlight => Main.netMode == NetmodeID.SinglePlayer && _testFlight
        && !Player.dead && Player.mount.Active && Player.mount.Type == MountID.UFO;

    internal void SetTestFlight(bool enabled) => _testFlight = enabled;

    public override void OnEnterWorld() => _enabled = _testFlight = false;

    public override void UpdateDead() => _testFlight = false;

    internal void Toggle()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Player.dead || Player.whoAmI != Main.myPlayer)
            return;

        _enabled = !_enabled;
        if (_enabled)
        {
            Chapters.ChapterWorld.World.MakePractice(Player);
            Player.statLife = Player.statLifeMax2;
        }
        Main.NewText(Language.GetTextValue("Mods.Warhammer40kMod.DebugPanel." +
            (Active ? "GodOn" : "GodOff")), Active ? Color.LightGreen : Color.Gold);
    }

    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) => Active;

    // Damage over time and some instant kills bypass the ordinary hurt path.
    public override void PostUpdate()
    {
        if (_testFlight && !TestFlight) _testFlight = false;
        if (Active && !Player.dead)
            Player.statLife = Player.statLifeMax2;
    }

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound,
        ref bool genDust, ref PlayerDeathReason damageSource)
    {
        if (!Active) return true;
        Player.statLife = Player.statLifeMax2;
        return false;
    }
}
