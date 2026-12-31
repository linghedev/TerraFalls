using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Graphics;

// A player can log back in at a bed far outside the rally radius. The
// waypoint remains useful even while that wave is waiting for a defender.
[Autoload(Side=ModSide.Client)]
public sealed class DefenceMap : ModMapLayer
{
    private static Vector2 Site(Crusade w) => w.Active || w.Ending ? w.Beacon : w.DuskSite;

    internal static string Bearing(Crusade w)
    {
        Vector2 d = Site(w) - Main.LocalPlayer.Center;
        if (d.LengthSquared() < 96 * 96) return Words.Text("HUD.Here");
        string compass = Math.Abs(d.X) > Math.Abs(d.Y) ?
            (d.X < 0 ? "West" : "East") : (d.Y < 0 ? "Above" : "Below");
        return Words.Text("HUD." + compass, (int)Math.Ceiling(d.Length() / 16));
    }

    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var w = Crusade.World;
        if (Main.gameMenu || !w.Active && !w.Ending && !w.DuskArmed) return;
        bool armed = !w.Active && !w.Ending;
        // Keep the local minimap legible when the player is standing on the marker.
        if (!Main.mapFullscreen && Main.LocalPlayer.DistanceSQ(Site(w)) < 80 * 80) return;
        var icon = FieldArt.Get(armed ? "Clock" : "Relay");
        float scale = (Main.mapFullscreen ? 30f : 21f) / icon.Height;
        var result = context.Draw(icon, Site(w) / 16f - Vector2.UnitY, Color.White,
            new SpriteFrame(1,1), scale, scale*1.25f, Alignment.Bottom);
        if (result.IsMouseOver)
            text = Words.Text(armed ? "HUD.Appointment" : "HUD." + w.Theatre) + "   " + Bearing(w);
    }
}
