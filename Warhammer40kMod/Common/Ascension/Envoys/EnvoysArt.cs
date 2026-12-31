using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// 2px-logical-pixel modular character renderer using Terraria/Images/MagicPixel.
// Never calls SpriteBatch.Begin/End. Respects world light floor & BattleEffects.Reduced.
internal static class EnvoysArt
{
    private static readonly Color Ink = new(14, 14, 20);
    private static readonly Color IronDark = new(50, 54, 64);
    private static readonly Color IronMid = new(96, 104, 118);
    private static readonly Color IronBright = new(156, 166, 182);
    private static readonly Color GoldMid = new(216, 174, 62);
    private static readonly Color GoldBright = new(255, 224, 116);
    private static readonly Color ReadyGreen = new(92, 245, 148);
    private static readonly Color TrialRed = new(255, 108, 76);

    public static void DrawEmissary(
        SpriteBatch sb,
        Vector2 screenPos,
        Vector2 feetWorld,
        int faction,
        int dir,
        float time,
        float salute,
        Color lightColor,
        int localRank,
        bool readyToTurnIn,
        float distToLocal)
    {
        if (Main.dedServ) return;
        Texture2D px = TextureAssets.MagicPixel.Value;
        if (px == null) return;

        EnvoysSpec spec = EnvoysCatalog.Get(faction);
        EnvoysPalette pal = EnvoysCatalog.GetPalette(faction);

        // Keep emissary crisp in dimly lit rooms while honoring local lighting tone.
        Color lit = FloorLight(lightColor, 0.44f);
        float alpha = Conquest.Busy && distToLocal > 260f ? 0.62f : 1f;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        Color ink = Ink * alpha;
        Color cDark = Tint(pal.Dark, lit) * alpha;
        Color cMid = Tint(pal.Mid, lit) * alpha;
        Color cBright = Tint(pal.Bright, lit) * alpha;
        Color cTrim = Tint(pal.Trim, lit) * alpha;
        Color cIronD = Tint(IronDark, lit) * alpha;
        Color cIronM = Tint(IronMid, lit) * alpha;
        Color cIronB = Tint(IronBright, lit) * alpha;
        Color cAccent = pal.Accent * (alpha * (0.85f + 0.15f * flash));

        // Idle motion parameters (snapped to 2px logical grid for crisp pixel art!)
        float phase = time * 0.065f + faction * 0.73f;
        int hoverPx = spec.Idle == EnvoysIdleStyle.FloatHover
            ? (int)MathF.Round(MathF.Sin(phase * 1.15f) * 2.2f) - 2
            : spec.Idle == EnvoysIdleStyle.HoverPulse && MathF.Sin(phase) > 0.55f ? -1 : 0;
        int breathPx = spec.Idle switch
        {
            EnvoysIdleStyle.BreatheHeavy => MathF.Sin(phase * 1.4f) > 0.25f ? -1 : 0,
            EnvoysIdleStyle.StalkCrouch => 1,
            EnvoysIdleStyle.Brace => 0,
            _ => MathF.Sin(phase) > 0.65f ? -1 : 0
        };
        int swayPx = spec.Idle is EnvoysIdleStyle.WindSway or EnvoysIdleStyle.HarmonicSway
            ? (MathF.Sin(phase * 1.2f) > 0.35f ? 1 : MathF.Sin(phase * 1.2f) < -0.35f ? -1 : 0)
            : 0;
        int shadowFlicker = spec.Idle == EnvoysIdleStyle.ShadowShift && !reduced && ((int)(time * 0.2f + faction) % 19 == 0)
            ? -dir : 0;

        Vector2 basePos = new(
            MathF.Floor((feetWorld.X - screenPos.X) * 0.5f) * 2f + shadowFlicker * 2f,
            MathF.Floor((feetWorld.Y - screenPos.Y) * 0.5f) * 2f + hoverPx * 2f);

        // Ground shadow disc (stays anchored to floor even when hovering!)
        Vector2 groundPos = new(
            MathF.Floor((feetWorld.X - screenPos.X) * 0.5f) * 2f,
            MathF.Floor((feetWorld.Y - screenPos.Y) * 0.5f) * 2f);
        P(sb, px, groundPos, 1, -8, -1, 16, 2, Ink * (alpha * 0.42f));

        // 1. Back attachment (behind torso)
        DrawBack(sb, px, basePos, dir, spec.Back, phase, breathPx, swayPx, reduced,
            ink, cDark, cMid, cBright, cTrim, cIronD, cIronM, cIronB, cAccent);

        // 2. Chassis body (legs + torso + pauldrons)
        int headY = DrawChassis(sb, px, basePos, dir, spec.Chassis, breathPx,
            ink, cDark, cMid, cBright, cTrim, cIronD, cIronM, cIronB, cAccent);

        // 3. Head + distinctive crest / helmet
        DrawHelm(sb, px, basePos, dir, headY + breathPx, spec.Helm, swayPx,
            ink, cDark, cMid, cBright, cTrim, cIronD, cIronM, cIronB, cAccent);

        // 4. Signature handheld wargear + salute/idle action
        DrawGear(sb, px, basePos, dir, headY, spec.Gear, spec.Idle, phase, breathPx, salute, reduced,
            ink, cDark, cMid, cBright, cTrim, cIronD, cIronM, cIronB, cAccent);

        // 5. Crisp floating overhead rank/status pixel badge when player is within 520px
        if (distToLocal < 520f)
        {
            DrawStatusBadge(sb, px, basePos, headY - 12, localRank, readyToTurnIn, time, alpha, reduced);
        }
    }

    // --- Chassis Layer (returns logical Y of neck/head base) ---
    private static int DrawChassis(
        SpriteBatch sb, Texture2D px, Vector2 o, int d, EnvoysChassis c, int b,
        Color ink, Color dark, Color mid, Color bright, Color trim, Color ironD, Color ironM, Color ironB, Color accent)
    {
        switch (c)
        {
            case EnvoysChassis.Cataphract:
                // Heavy Terminator/Siege hulk: wide dorsal cowl, massive pauldrons
                P(sb, px, o, d, -7, -8, 6, 8, ink);
                P(sb, px, o, d, 1, -8, 6, 8, ink);
                P(sb, px, o, d, -6, -7, 4, 5, dark);
                P(sb, px, o, d, -6, -2, 4, 2, mid);
                P(sb, px, o, d, 2, -7, 4, 5, dark);
                P(sb, px, o, d, 2, -2, 4, 2, mid);
                // Torso & massive pauldrons
                P(sb, px, o, d, -9, -18 + b, 18, 11, ink);
                P(sb, px, o, d, -8, -17 + b, 4, 6, bright);
                P(sb, px, o, d, -8, -16 + b, 3, 2, trim);
                P(sb, px, o, d, 4, -17 + b, 4, 6, bright);
                P(sb, px, o, d, 5, -16 + b, 3, 2, trim);
                P(sb, px, o, d, -4, -16 + b, 8, 8, mid);
                P(sb, px, o, d, -3, -15 + b, 6, 2, bright);
                P(sb, px, o, d, -2, -13 + b, 4, 2, trim); // chest crest
                P(sb, px, o, d, -5, -19 + b, 10, 3, ink); // dorsal carapace arch
                P(sb, px, o, d, -4, -18 + b, 8, 2, dark);
                return -19;

            case EnvoysChassis.Scout:
                // Sleek, agile silhouette with tactical belt & camo rig
                P(sb, px, o, d, -5, -8, 4, 8, ink);
                P(sb, px, o, d, 1, -8, 4, 8, ink);
                P(sb, px, o, d, -4, -7, 2, 5, dark);
                P(sb, px, o, d, -4, -2, 2, 2, ironD);
                P(sb, px, o, d, 2, -7, 2, 5, mid);
                P(sb, px, o, d, 2, -2, 2, 2, ironD);
                P(sb, px, o, d, -6, -16 + b, 12, 9, ink);
                P(sb, px, o, d, -5, -15 + b, 10, 7, dark);
                P(sb, px, o, d, -3, -15 + b, 6, 5, mid);
                P(sb, px, o, d, -5, -15 + b, 3, 3, bright);
                P(sb, px, o, d, 2, -15 + b, 3, 3, bright);
                P(sb, px, o, d, -4, -10 + b, 8, 2, trim);
                return -17;

            case EnvoysChassis.Custodes:
                // Tall, regal golden sentinel with crimson waist tabard
                P(sb, px, o, d, -6, -10, 5, 10, ink);
                P(sb, px, o, d, 1, -10, 5, 10, ink);
                P(sb, px, o, d, -5, -9, 3, 7, dark);
                P(sb, px, o, d, -5, -2, 3, 2, bright);
                P(sb, px, o, d, 2, -9, 3, 7, mid);
                P(sb, px, o, d, 2, -2, 3, 2, bright);
                P(sb, px, o, d, -2, -10, 4, 8, trim); // crimson loin-tabard
                P(sb, px, o, d, -8, -19 + b, 16, 10, ink);
                P(sb, px, o, d, -7, -18 + b, 4, 5, bright);
                P(sb, px, o, d, 3, -18 + b, 4, 5, bright);
                P(sb, px, o, d, -3, -18 + b, 6, 8, mid);
                P(sb, px, o, d, -2, -16 + b, 4, 2, bright);
                P(sb, px, o, d, -1, -14 + b, 2, 2, accent); // chest gem
                return -20;

            case EnvoysChassis.Guard:
                // Infantry greatcoat + flak cuirass + belt pouches
                P(sb, px, o, d, -5, -7, 4, 7, ink);
                P(sb, px, o, d, 1, -7, 4, 7, ink);
                P(sb, px, o, d, -4, -6, 2, 4, ironD);
                P(sb, px, o, d, 2, -6, 2, 4, ironD);
                P(sb, px, o, d, -4, -2, 2, 2, ink);
                P(sb, px, o, d, 2, -2, 2, 2, ink);
                P(sb, px, o, d, -6, -15 + b, 12, 9, ink);
                P(sb, px, o, d, -5, -14 + b, 10, 7, dark);
                P(sb, px, o, d, -3, -14 + b, 6, 5, mid);
                P(sb, px, o, d, -4, -14 + b, 2, 2, bright);
                P(sb, px, o, d, 2, -14 + b, 2, 2, bright);
                P(sb, px, o, d, -4, -9 + b, 8, 2, trim); // sash & belt
                return -16;

            case EnvoysChassis.Sister:
                // Armored corset plate + flowing crimson vestments
                P(sb, px, o, d, -5, -8, 10, 8, ink);
                P(sb, px, o, d, -4, -7, 8, 6, trim); // crimson habit skirt
                P(sb, px, o, d, -2, -7, 4, 6, dark);
                P(sb, px, o, d, -6, -16 + b, 12, 9, ink);
                P(sb, px, o, d, -5, -15 + b, 10, 7, mid);
                P(sb, px, o, d, -5, -15 + b, 3, 3, bright);
                P(sb, px, o, d, 2, -15 + b, 3, 3, bright);
                P(sb, px, o, d, -2, -14 + b, 4, 2, Color.White * (bright.A / 255f)); // fleur-de-lis chest
                return -17;

            case EnvoysChassis.Mechanist:
                // Flowing tech-priest robes + cog-trimmed hem + brass torso
                P(sb, px, o, d, -7, -9, 14, 9, ink);
                P(sb, px, o, d, -6, -8, 12, 7, dark);
                P(sb, px, o, d, -5, -8, 10, 5, mid);
                P(sb, px, o, d, -6, -2, 12, 1, trim); // cog-trim hem
                P(sb, px, o, d, -6, -17 + b, 12, 9, ink);
                P(sb, px, o, d, -5, -16 + b, 10, 7, mid);
                P(sb, px, o, d, -3, -15 + b, 6, 5, ironM);
                P(sb, px, o, d, -2, -14 + b, 4, 2, trim);
                P(sb, px, o, d, 0, -13 + b, 2, 1, accent);
                return -18;

            case EnvoysChassis.WarpHerald:
                // Ethereal tapered daemon robes floating above ground
                P(sb, px, o, d, -4, -7, 8, 6, ink);
                P(sb, px, o, d, -3, -6, 6, 4, dark);
                P(sb, px, o, d, -1, -4, 2, 3, accent);
                P(sb, px, o, d, -7, -17 + b, 14, 11, ink);
                P(sb, px, o, d, -6, -16 + b, 12, 9, dark);
                P(sb, px, o, d, -4, -15 + b, 8, 7, mid);
                P(sb, px, o, d, -2, -14 + b, 4, 3, accent); // glowing rune core
                P(sb, px, o, d, -6, -16 + b, 3, 2, trim);
                P(sb, px, o, d, 3, -16 + b, 3, 2, trim);
                return -18;

            case EnvoysChassis.XenosBio:
                // Hunched chitin bio-form with digitigrade legs & ribbed carapace
                P(sb, px, o, d, -6, -8, 4, 8, ink);
                P(sb, px, o, d, 2, -8, 4, 8, ink);
                P(sb, px, o, d, -5, -7, 2, 6, trim);
                P(sb, px, o, d, 3, -7, 2, 6, trim);
                P(sb, px, o, d, -7, -17 + b, 14, 10, ink);
                P(sb, px, o, d, -6, -16 + b, 12, 8, dark);
                P(sb, px, o, d, -5, -16 + b, 10, 4, mid);
                P(sb, px, o, d, -3, -15 + b, 6, 2, bright);
                P(sb, px, o, d, -2, -12 + b, 5, 3, trim); // ribcage
                return -17;

            case EnvoysChassis.XenosTomb:
                // Tall angular skeletal-metal Cryptek with glowing emerald spine core
                P(sb, px, o, d, -5, -10, 4, 10, ink);
                P(sb, px, o, d, 1, -10, 4, 10, ink);
                P(sb, px, o, d, -4, -9, 2, 8, ironD);
                P(sb, px, o, d, 2, -9, 2, 8, ironM);
                P(sb, px, o, d, -7, -19 + b, 14, 10, ink);
                P(sb, px, o, d, -6, -18 + b, 12, 3, trim); // broad collar
                P(sb, px, o, d, -4, -15 + b, 8, 6, dark);
                P(sb, px, o, d, -1, -15 + b, 2, 5, accent); // glowing ankh/core
                P(sb, px, o, d, -6, -18 + b, 3, 4, ironB);
                P(sb, px, o, d, 3, -18 + b, 3, 4, ironB);
                return -20;

            case EnvoysChassis.XenosOrk:
                // Burly hunched green-skinned scrap boss with asymmetric iron pauldron
                P(sb, px, o, d, -7, -7, 6, 7, ink);
                P(sb, px, o, d, 1, -7, 6, 7, ink);
                P(sb, px, o, d, -6, -6, 4, 5, ironD);
                P(sb, px, o, d, 2, -6, 4, 5, ironD);
                P(sb, px, o, d, -9, -16 + b, 18, 10, ink);
                P(sb, px, o, d, -8, -15 + b, 16, 8, dark);
                P(sb, px, o, d, -6, -14 + b, 12, 6, mid); // muscular torso
                P(sb, px, o, d, -8, -16 + b, 5, 6, trim); // huge rusty scrap shoulder
                P(sb, px, o, d, -7, -15 + b, 3, 2, ironB);
                P(sb, px, o, d, 3, -14 + b, 4, 4, bright); // bare green arm
                return -16;

            case EnvoysChassis.XenosTau:
                // Sleek angled ceramic battlesuit with asymmetric left shield-pauldron
                P(sb, px, o, d, -5, -9, 4, 9, ink);
                P(sb, px, o, d, 1, -9, 4, 9, ink);
                P(sb, px, o, d, -4, -8, 2, 7, dark);
                P(sb, px, o, d, 2, -8, 2, 7, mid);
                P(sb, px, o, d, -4, -5, 2, 2, trim);
                P(sb, px, o, d, 2, -5, 2, 2, trim);
                P(sb, px, o, d, -7, -17 + b, 14, 9, ink);
                P(sb, px, o, d, -6, -16 + b, 12, 7, mid);
                P(sb, px, o, d, -7, -17 + b, 4, 6, bright); // large ceramic pauldron
                P(sb, px, o, d, -6, -16 + b, 2, 4, trim);
                P(sb, px, o, d, -1, -15 + b, 3, 3, trim); // sept disc
                P(sb, px, o, d, 0, -14 + b, 1, 1, accent);
                return -18;

            default: // EnvoysChassis.Astartes
                P(sb, px, o, d, -6, -9, 5, 9, ink);
                P(sb, px, o, d, 1, -9, 5, 9, ink);
                P(sb, px, o, d, -5, -8, 3, 6, dark);
                P(sb, px, o, d, -5, -2, 3, 2, mid);
                P(sb, px, o, d, 2, -8, 3, 6, mid);
                P(sb, px, o, d, 2, -2, 3, 2, bright);
                P(sb, px, o, d, -8, -17 + b, 16, 9, ink);
                P(sb, px, o, d, -7, -16 + b, 4, 5, bright); // back pauldron
                P(sb, px, o, d, -7, -16 + b, 4, 1, trim);
                P(sb, px, o, d, 3, -16 + b, 4, 5, bright);  // front pauldron
                P(sb, px, o, d, 3, -16 + b, 4, 1, trim);
                P(sb, px, o, d, -3, -16 + b, 6, 7, mid);
                P(sb, px, o, d, -2, -14 + b, 4, 2, trim);   // aquila / chest badge
                return -18;
        }
    }

    // --- Head & Crest Layer ---
    private static void DrawHelm(
        SpriteBatch sb, Texture2D px, Vector2 o, int d, int hy, EnvoysHelmStyle style, int sway,
        Color ink, Color dark, Color mid, Color bright, Color trim, Color ironD, Color ironM, Color ironB, Color accent)
    {
        // Base helmet block
        P(sb, px, o, d, -4, hy - 5, 8, 6, ink);
        P(sb, px, o, d, -3, hy - 4, 6, 4, mid);
        P(sb, px, o, d, -3, hy - 4, 3, 2, bright);
        // Eye visor glint (hot accent!)
        P(sb, px, o, d, 1, hy - 3, 2, 1, accent);

        switch (style)
        {
            case EnvoysHelmStyle.Hood:
                P(sb, px, o, d, -5, hy - 6, 10, 7, ink);
                P(sb, px, o, d, -4, hy - 5, 8, 5, dark);
                P(sb, px, o, d, -4, hy - 5, 6, 2, trim);
                P(sb, px, o, d, -1, hy - 3, 4, 3, ink); // shadowed face recess
                P(sb, px, o, d, 1, hy - 3, 2, 1, accent);
                break;

            case EnvoysHelmStyle.Plume:
                P(sb, px, o, d, -3 + sway, hy - 8, 6, 3, ink);
                P(sb, px, o, d, -2 + sway, hy - 7, 5, 2, trim);
                P(sb, px, o, d, -4 + sway, hy - 6, 2, 2, trim);
                break;

            case EnvoysHelmStyle.Topknot:
                P(sb, px, o, d, -2, hy - 9, 4, 4, ink);
                P(sb, px, o, d, -1, hy - 8, 2, 3, trim);
                P(sb, px, o, d, -3 + sway, hy - 9, 3, 2, dark);
                break;

            case EnvoysHelmStyle.WolfPelt:
                P(sb, px, o, d, -5, hy - 6, 10, 3, ink);
                P(sb, px, o, d, -4, hy - 5, 8, 2, ironB);
                P(sb, px, o, d, -3, hy - 6, 2, 2, trim); // wolf ears
                P(sb, px, o, d, 1, hy - 6, 2, 2, trim);
                break;

            case EnvoysHelmStyle.Laurel:
                P(sb, px, o, d, -3, hy - 6, 6, 2, trim);
                P(sb, px, o, d, -1, hy - 7, 2, 2, GoldBright * (trim.A / 255f));
                break;

            case EnvoysHelmStyle.BatWings:
                P(sb, px, o, d, -7, hy - 7, 4, 4, ink);
                P(sb, px, o, d, 3, hy - 7, 4, 4, ink);
                P(sb, px, o, d, -6, hy - 6, 3, 2, trim);
                P(sb, px, o, d, 3, hy - 6, 3, 2, trim);
                break;

            case EnvoysHelmStyle.JaggedHorns:
                P(sb, px, o, d, -6, hy - 9, 3, 5, ink);
                P(sb, px, o, d, 3, hy - 9, 3, 5, ink);
                P(sb, px, o, d, -5, hy - 8, 2, 4, trim);
                P(sb, px, o, d, 3, hy - 8, 2, 4, trim);
                break;

            case EnvoysHelmStyle.HornedCowl:
                P(sb, px, o, d, -1, hy - 9, 3, 4, ink);
                P(sb, px, o, d, 0, hy - 8, 1, 3, trim);
                P(sb, px, o, d, 2, hy - 2, 2, 2, ironM); // respirator tube
                break;

            case EnvoysHelmStyle.PharaohCrest:
                P(sb, px, o, d, -5, hy - 10, 10, 6, ink);
                P(sb, px, o, d, -4, hy - 9, 8, 4, trim);
                P(sb, px, o, d, -4, hy - 8, 8, 1, mid);
                P(sb, px, o, d, -3, hy - 6, 6, 1, mid);
                break;

            case EnvoysHelmStyle.KnightVisor:
                P(sb, px, o, d, -2, hy - 6, 4, 2, trim);
                P(sb, px, o, d, 0, hy - 4, 4, 3, ironB); // pointed knight faceplate
                P(sb, px, o, d, 1, hy - 3, 2, 1, accent);
                break;

            case EnvoysHelmStyle.CranialSensor:
                P(sb, px, o, d, -3, hy - 6, 3, 2, ironB);
                P(sb, px, o, d, 1, hy - 4, 3, 2, ironD);
                P(sb, px, o, d, 2, hy - 4, 2, 2, accent); // bionic optic lens
                break;

            case EnvoysHelmStyle.SharkCrest:
                P(sb, px, o, d, -3, hy - 8, 5, 3, ink);
                P(sb, px, o, d, -2, hy - 7, 3, 2, ironB); // fin crest
                P(sb, px, o, d, 0, hy - 2, 3, 1, ironB);  // jagged jaw markings
                break;

            case EnvoysHelmStyle.FlakCap:
                P(sb, px, o, d, -4, hy - 7, 9, 3, ink);
                P(sb, px, o, d, -3, hy - 6, 7, 2, dark);
                P(sb, px, o, d, 1, hy - 5, 4, 1, ink); // officer visor peak
                P(sb, px, o, d, 0, hy - 6, 2, 1, trim); // skull badge
                break;

            case EnvoysHelmStyle.TallCrest:
                P(sb, px, o, d, -3, hy - 11, 6, 6, ink);
                P(sb, px, o, d, -2, hy - 10, 4, 5, bright);
                P(sb, px, o, d, -5 + sway, hy - 11, 4, 3, trim); // flowing crimson plume
                break;

            case EnvoysHelmStyle.BobVeil:
                P(sb, px, o, d, -4, hy - 5, 8, 5, Color.White * (bright.A / 255f)); // white bob hair
                P(sb, px, o, d, -2, hy - 4, 5, 3, new Color(236, 200, 174) * (bright.A / 255f));
                P(sb, px, o, d, 1, hy - 3, 2, 1, accent);
                break;

            case EnvoysHelmStyle.BioCrest:
                P(sb, px, o, d, -6, hy - 7, 11, 5, ink);
                P(sb, px, o, d, -5, hy - 6, 9, 3, mid);
                P(sb, px, o, d, -5, hy - 6, 5, 1, bright);
                P(sb, px, o, d, 1, hy - 3, 3, 2, accent); // bio-eyes
                break;

            case EnvoysHelmStyle.NecronCrown:
                P(sb, px, o, d, -4, hy - 9, 8, 4, ink);
                P(sb, px, o, d, -3, hy - 8, 6, 3, trim);
                P(sb, px, o, d, -1, hy - 8, 2, 2, accent); // crown emerald
                P(sb, px, o, d, 1, hy - 3, 2, 1, accent);
                break;

            case EnvoysHelmStyle.OrkJaw:
                P(sb, px, o, d, -4, hy - 5, 9, 6, ink);
                P(sb, px, o, d, -3, hy - 4, 7, 4, bright); // green head
                P(sb, px, o, d, 0, hy - 2, 4, 2, ironM);   // iron gob plate
                P(sb, px, o, d, 3, hy - 3, 1, 2, Color.White * (bright.A / 255f)); // tusk
                P(sb, px, o, d, 1, hy - 4, 2, 1, accent);
                break;

            case EnvoysHelmStyle.TauSensor:
                P(sb, px, o, d, -4, hy - 6, 8, 5, ink);
                P(sb, px, o, d, -3, hy - 5, 6, 3, trim); // white sensor head
                P(sb, px, o, d, -4, hy - 10, 2, 5, ink); // antenna vane
                P(sb, px, o, d, -4, hy - 9, 1, 4, mid);
                P(sb, px, o, d, 1, hy - 4, 2, 2, accent); // circular optic
                break;
        }
    }

    // --- Back / Silhouette Attachment Layer ---
    private static void DrawBack(
        SpriteBatch sb, Texture2D px, Vector2 o, int d, EnvoysBackStyle style, float phase, int b, int sway, bool reduced,
        Color ink, Color dark, Color mid, Color bright, Color trim, Color ironD, Color ironM, Color ironB, Color accent)
    {
        switch (style)
        {
            case EnvoysBackStyle.PowerPack:
                P(sb, px, o, d, -10, -18 + b, 4, 8, ink);
                P(sb, px, o, d, -9, -17 + b, 2, 6, ironD);
                P(sb, px, o, d, -10, -19 + b, 3, 2, ironM);
                break;

            case EnvoysBackStyle.Cloak:
                P(sb, px, o, d, -10 + sway, -15 + b, 5, 14, ink);
                P(sb, px, o, d, -9 + sway, -14 + b, 3, 12, trim);
                P(sb, px, o, d, -9 + sway, -14 + b, 2, 6, dark);
                break;

            case EnvoysBackStyle.PeltCloak:
                P(sb, px, o, d, -11, -16 + b, 6, 13, ink);
                P(sb, px, o, d, -10, -15 + b, 4, 11, ironB);
                P(sb, px, o, d, -9, -14 + b, 2, 8, ironM);
                break;

            case EnvoysBackStyle.JumpWings:
            case EnvoysBackStyle.ShadowWings:
                int flap = (int)MathF.Round(MathF.Sin(phase * 1.1f));
                Color wingC = style == EnvoysBackStyle.JumpWings ? trim : dark;
                Color wingHi = style == EnvoysBackStyle.JumpWings ? GoldBright * (trim.A / 255f) : ironB;
                P(sb, px, o, d, -14, -22 + b + flap, 7, 10, ink);
                P(sb, px, o, d, -13, -21 + b + flap, 5, 8, wingC);
                P(sb, px, o, d, -12, -21 + b + flap, 3, 3, wingHi);
                break;

            case EnvoysBackStyle.IronHalo:
                P(sb, px, o, d, -5, -27 + b, 10, 4, ink);
                P(sb, px, o, d, -4, -26 + b, 8, 2, trim);
                P(sb, px, o, d, -1, -28 + b, 2, 3, accent);
                break;

            case EnvoysBackStyle.BrazierHalo:
                P(sb, px, o, d, -10, -24 + b, 5, 6, ink);
                P(sb, px, o, d, -9, -21 + b, 3, 3, ironM);
                int flameH = reduced ? 2 : 2 + ((int)(phase * 2.5f) & 1);
                P(sb, px, o, d, -9, -22 - flameH + b, 3, flameH, accent);
                break;

            case EnvoysBackStyle.Banner:
                P(sb, px, o, d, -9, -30 + b, 2, 16, ironM);
                P(sb, px, o, d, -14 + sway, -29 + b, 7, 9, ink);
                P(sb, px, o, d, -13 + sway, -28 + b, 5, 7, trim);
                P(sb, px, o, d, -12 + sway, -26 + b, 3, 3, mid);
                break;

            case EnvoysBackStyle.ServoArm:
                int click = MathF.Sin(phase * 1.6f) > 0.5f ? -1 : 0;
                P(sb, px, o, d, -12, -24 + b + click, 5, 10, ink);
                P(sb, px, o, d, -11, -23 + b + click, 3, 8, ironM);
                P(sb, px, o, d, -13, -25 + b + click, 5, 3, ironB);
                P(sb, px, o, d, -12, -24 + b + click, 2, 1, accent);
                break;

            case EnvoysBackStyle.SporeChimney:
                P(sb, px, o, d, -11, -23 + b, 5, 9, ink);
                P(sb, px, o, d, -10, -22 + b, 3, 7, dark);
                P(sb, px, o, d, -10, -24 + b, 3, 2, accent * 0.85f);
                break;

            case EnvoysBackStyle.OrbitingOrb:
            case EnvoysBackStyle.OrbitingTome:
                int orbY = -24 + (int)MathF.Round(MathF.Sin(phase * 1.4f) * 2f);
                int orbX = -11 + (int)MathF.Round(MathF.Cos(phase * 0.9f) * 1.5f);
                P(sb, px, o, d, orbX - 2, orbY - 2, 5, 5, ink);
                P(sb, px, o, d, orbX - 1, orbY - 1, 3, 3, style == EnvoysBackStyle.OrbitingTome ? trim : accent);
                if (style == EnvoysBackStyle.OrbitingTome)
                    P(sb, px, o, d, orbX, orbY, 1, 1, accent);
                break;

            case EnvoysBackStyle.OrbitingDrone:
                int drY = -23 + (int)MathF.Round(MathF.Sin(phase * 1.3f) * 2f);
                P(sb, px, o, d, -15, drY - 2, 8, 5, ink);
                P(sb, px, o, d, -14, drY - 1, 6, 2, trim); // saucer cap
                P(sb, px, o, d, -13, drY + 1, 4, 1, mid);
                P(sb, px, o, d, -11, drY, 2, 1, accent);  // sensor lens
                break;

            case EnvoysBackStyle.BossPole:
                P(sb, px, o, d, -9, -29 + b, 2, 15, ironD);
                P(sb, px, o, d, -13, -28 + b, 7, 5, ink);
                P(sb, px, o, d, -12, -27 + b, 5, 3, trim);
                P(sb, px, o, d, -10, -26 + b, 2, 1, accent);
                break;

            case EnvoysBackStyle.WarpAura:
                int wBob = (int)MathF.Round(MathF.Sin(phase * 1.5f) * 2f);
                P(sb, px, o, d, -11, -22 + wBob, 4, 4, ink);
                P(sb, px, o, d, -10, -21 + wBob, 2, 2, accent);
                if (!reduced)
                {
                    P(sb, px, o, d, -8, -27 - wBob, 3, 3, ink);
                    P(sb, px, o, d, -7, -26 - wBob, 1, 1, accent);
                }
                break;
        }
    }

    // --- Signature Handheld Wargear Layer ---
    private static void DrawGear(
        SpriteBatch sb, Texture2D px, Vector2 o, int d, int hy, EnvoysGearStyle gear, EnvoysIdleStyle idle,
        float phase, int b, float salute, bool reduced,
        Color ink, Color dark, Color mid, Color bright, Color trim, Color ironD, Color ironM, Color ironB, Color accent)
    {
        int raise = salute > 0.2f ? -2 : 0;
        int gy = hy + 6 + b + raise;

        switch (gear)
        {
            case EnvoysGearStyle.PlasmaRifle:
                P(sb, px, o, d, 2, gy - 2, 11, 5, ink);
                P(sb, px, o, d, 3, gy - 1, 9, 3, ironD);
                P(sb, px, o, d, 5, gy - 1, 5, 2, accent); // glowing plasma coil
                break;

            case EnvoysGearStyle.StormGlaive:
                P(sb, px, o, d, 6, gy - 14, 3, 20, ink);
                P(sb, px, o, d, 7, gy - 13, 1, 18, trim);
                P(sb, px, o, d, 6, gy - 18, 4, 6, ink);
                P(sb, px, o, d, 7, gy - 17, 2, 4, accent);
                break;

            case EnvoysGearStyle.FrostAxe:
            case EnvoysGearStyle.ChainAxe:
                P(sb, px, o, d, 6, gy - 8, 3, 14, ink);
                P(sb, px, o, d, 7, gy - 7, 1, 12, ironM);
                P(sb, px, o, d, 7, gy - 10, 5, 6, ink);
                P(sb, px, o, d, 8, gy - 9, 3, 4, gear == EnvoysGearStyle.FrostAxe ? accent : trim);
                break;

            case EnvoysGearStyle.TowerShield:
                P(sb, px, o, d, 4, gy - 7, 7, 14, ink);
                P(sb, px, o, d, 5, gy - 6, 5, 12, mid);
                P(sb, px, o, d, 6, gy - 5, 3, 10, trim);
                P(sb, px, o, d, 7, gy - 2, 1, 4, accent);
                break;

            case EnvoysGearStyle.PowerBlade:
                P(sb, px, o, d, 6, gy - 13, 4, 15, ink);
                P(sb, px, o, d, 7, gy - 12, 2, 11, ironB);
                P(sb, px, o, d, 7, gy - 11, 1, 9, accent);
                P(sb, px, o, d, 5, gy - 1, 5, 2, trim);
                break;

            case EnvoysGearStyle.ForgeHammer:
                P(sb, px, o, d, 6, gy - 9, 3, 15, ink);
                P(sb, px, o, d, 7, gy - 8, 1, 13, ironM);
                P(sb, px, o, d, 4, gy - 12, 7, 5, ink);
                P(sb, px, o, d, 5, gy - 11, 5, 3, ironB);
                P(sb, px, o, d, 7, gy - 10, 2, 1, accent);
                break;

            case EnvoysGearStyle.Bolter:
            case EnvoysGearStyle.PulseCarbine:
                P(sb, px, o, d, 2, gy - 2, 10, 5, ink);
                P(sb, px, o, d, 3, gy - 1, 8, 3, gear == EnvoysGearStyle.PulseCarbine ? trim : ironM);
                P(sb, px, o, d, 10, gy - 1, 2, 2, accent);
                break;

            case EnvoysGearStyle.LongRifle:
                P(sb, px, o, d, 1, gy - 2, 14, 4, ink);
                P(sb, px, o, d, 2, gy - 1, 12, 2, ironM);
                P(sb, px, o, d, 6, gy - 3, 4, 1, ironB); // scope
                P(sb, px, o, d, 13, gy - 1, 1, 1, accent);
                break;

            case EnvoysGearStyle.TwinClaws:
                P(sb, px, o, d, 5, gy - 2, 6, 6, ink);
                P(sb, px, o, d, 6, gy - 1, 4, 1, accent);
                P(sb, px, o, d, 6, gy + 1, 4, 1, ironB);
                P(sb, px, o, d, 6, gy + 3, 3, 1, accent);
                break;

            case EnvoysGearStyle.SonicCannon:
                P(sb, px, o, d, 2, gy - 3, 11, 6, ink);
                P(sb, px, o, d, 3, gy - 2, 7, 4, trim);
                P(sb, px, o, d, 10, gy - 3, 3, 6, accent); // flared sonic bell
                break;

            case EnvoysGearStyle.PlagueCenser:
                int swing = (int)MathF.Round(MathF.Sin(phase * 1.4f) * 2f);
                P(sb, px, o, d, 6, gy - 2, 2, 5, ironM);
                P(sb, px, o, d, 5 + swing, gy + 2, 5, 5, ink);
                P(sb, px, o, d, 6 + swing, gy + 3, 3, 3, trim);
                P(sb, px, o, d, 7 + swing, gy + 4, 1, 1, accent);
                break;

            case EnvoysGearStyle.WarpStaff:
            case EnvoysGearStyle.Crozius:
            case EnvoysGearStyle.DataStaff:
                P(sb, px, o, d, 6, gy - 13, 3, 19, ink);
                P(sb, px, o, d, 7, gy - 12, 1, 17, trim);
                P(sb, px, o, d, 4, gy - 16, 7, 5, ink);
                P(sb, px, o, d, 5, gy - 15, 5, 3, gear == EnvoysGearStyle.DataStaff ? ironB : trim);
                P(sb, px, o, d, 6, gy - 15, 3, 2, accent);
                break;

            case EnvoysGearStyle.FlamerBrazier:
                P(sb, px, o, d, 2, gy - 2, 11, 5, ink);
                P(sb, px, o, d, 3, gy - 1, 9, 3, ironM);
                int fTip = reduced ? 1 : 1 + ((int)(phase * 3f) & 1);
                P(sb, px, o, d, 12, gy - 2 - fTip, 2, 2 + fTip, accent);
                break;

            case EnvoysGearStyle.TitanBaton:
                P(sb, px, o, d, 6, gy - 10, 4, 16, ink);
                P(sb, px, o, d, 7, gy - 9, 2, 14, trim);
                P(sb, px, o, d, 6, gy - 11, 4, 3, accent);
                break;

            case EnvoysGearStyle.BioClaws:
                P(sb, px, o, d, 5, gy - 4, 6, 8, ink);
                P(sb, px, o, d, 6, gy - 3, 4, 2, trim);
                P(sb, px, o, d, 7, gy - 1, 4, 2, accent);
                P(sb, px, o, d, 6, gy + 1, 3, 2, trim);
                break;

            case EnvoysGearStyle.ScrapShoota:
                P(sb, px, o, d, 2, gy - 3, 12, 6, ink);
                P(sb, px, o, d, 3, gy - 2, 10, 4, ironM);
                P(sb, px, o, d, 5, gy + 2, 3, 3, trim); // ammo drum
                P(sb, px, o, d, 12, gy - 2, 2, 2, accent);
                break;
        }
    }

    // --- Overhead Status Signifier Badge (2px crisp pixel art) ---
    private static void DrawStatusBadge(
        SpriteBatch sb, Texture2D px, Vector2 o, int by, int rank, bool ready, float time, float alpha, bool reduced)
    {
        int bob = reduced ? 0 : (int)MathF.Round(MathF.Sin(time * 0.09f));
        int y = by + bob;
        Color ink = Ink * alpha;

        if (rank == 0)
        {
            // Amber-gold exclamation "!" (New mission)
            P(sb, px, o, 1, -2, y - 6, 4, 6, ink);
            P(sb, px, o, 1, -1, y - 5, 2, 4, GoldBright * alpha);
            P(sb, px, o, 1, -2, y + 1, 4, 3, ink);
            P(sb, px, o, 1, -1, y + 2, 2, 1, GoldBright * alpha);
        }
        else if (rank == 1)
        {
            if (ready)
            {
                // Bright emerald-gold check/diamond (Ready to turn in!)
                P(sb, px, o, 1, -3, y - 5, 6, 6, ink);
                P(sb, px, o, 1, -2, y - 4, 4, 4, ReadyGreen * alpha);
                P(sb, px, o, 1, -1, y - 3, 2, 2, Color.White * alpha);
            }
            else
            {
                // Muted silver-blue ellipsis "..." (Active mission)
                P(sb, px, o, 1, -5, y - 2, 10, 4, ink);
                Color c = IronBright * (alpha * 0.9f);
                P(sb, px, o, 1, -4, y - 1, 2, 2, c);
                P(sb, px, o, 1, -1, y - 1, 2, 2, c);
                P(sb, px, o, 1, 2, y - 1, 2, 2, c);
            }
        }
        else if (rank == 2)
        {
            // Crimson-gold Trial chevron (Ready for Faction Trial!)
            P(sb, px, o, 1, -4, y - 5, 8, 6, ink);
            P(sb, px, o, 1, -3, y - 4, 6, 2, TrialRed * alpha);
            P(sb, px, o, 1, -2, y - 2, 4, 2, GoldBright * alpha);
        }
        else
        {
            // Subtle golden star (Cleared / Epilogue)
            P(sb, px, o, 1, -2, y - 4, 4, 4, ink * 0.8f);
            P(sb, px, o, 1, -1, y - 3, 2, 2, GoldMid * (alpha * 0.85f));
        }
    }

    // Draws a logical 2x2 pixel rectangle mirrored by facing direction d (+1 / -1)
    private static void P(
        SpriteBatch sb, Texture2D px, Vector2 origin, int dir, int lx, int ly, int lw, int lh, Color color)
    {
        int rx = dir >= 0 ? lx : -(lx + lw);
        Rectangle dst = new(
            (int)origin.X + rx * 2,
            (int)origin.Y + ly * 2,
            lw * 2,
            lh * 2);
        sb.Draw(px, dst, color);
    }

    private static Color FloorLight(Color c, float floor)
    {
        float r = Math.Max(floor, c.R / 255f);
        float g = Math.Max(floor, c.G / 255f);
        float b = Math.Max(floor, c.B / 255f);
        return new Color(r, g, b);
    }

    private static Color Tint(Color baseColor, Color light)
        => new(
            (byte)(baseColor.R * light.R / 255),
            (byte)(baseColor.G * light.G / 255),
            (byte)(baseColor.B * light.B / 255),
            baseColor.A);
}
