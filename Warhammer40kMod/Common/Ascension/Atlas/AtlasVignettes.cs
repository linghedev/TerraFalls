using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Restrained, 2px-logical-pixel panoramic diorama vignettes rendered into the unused
/// lower region of the War-Table briefing well.
/// Zero per-frame allocations, zero Texture2D creation, zero GPU state switches:
/// draws strictly via software-clipped MagicPixel spans on Terraria's active UI SpriteBatch.
/// </summary>
internal static class AtlasVignettes
{
    internal const int MinWidth = 156;
    internal const int MinHeight = 46;

    // Shared atmospheric slate & obsidian palette harmonized with AtlasChrome
    private static readonly Color Ink = AtlasChrome.Ink;
    private static readonly Color SkyAbyss = new(9, 13, 24);
    private static readonly Color SkyNight = new(14, 20, 36);
    private static readonly Color SkySlate = new(22, 31, 52);
    private static readonly Color FarSlate = new(18, 25, 42);
    private static readonly Color MidDark = new(14, 19, 32);
    private static readonly Color MidPlate = new(26, 35, 56);
    private static readonly Color MidRim = new(48, 62, 92);
    private static readonly Color GroundInk = new(10, 13, 21);

    // Sparse luminous accents (3-value discipline: restrained dark world + crisp focal glint)
    private static readonly Color LanternWarm = new(244, 186, 92);
    private static readonly Color ForgeEmber = new(236, 122, 62);
    private static readonly Color OpticCyan = new(108, 226, 248);
    private static readonly Color HiveViolet = new(206, 122, 232);
    private static readonly Color TombEmerald = new(104, 236, 166);
    private static readonly Color RiftCrimson = new(216, 74, 82);
    private static readonly Color RotLime = new(158, 206, 88);

    /// <summary>
    /// Draws a framed panoramic 2px-grid diorama clipped strictly inside <paramref name="bounds"/>.
    /// </summary>
    internal static void Draw(
        SpriteBatch sb,
        Rectangle bounds,
        int tab,
        int index,
        int badge,
        Color accent,
        bool completed,
        bool reduced)
    {
        if (sb == null || Main.dedServ || TextureAssets.MagicPixel?.IsLoaded != true)
            return;

        // Enforce 2px alignment and minimum safe footprint
        int fx = bounds.X & ~1;
        int fy = bounds.Y & ~1;
        int fw = (bounds.Width - (fx - bounds.X)) & ~1;
        int fh = (bounds.Height - (fy - bounds.Y)) & ~1;
        if (fw < MinWidth || fh < MinHeight)
            return;

        Texture2D px = TextureAssets.MagicPixel.Value;
        Rectangle frame = new(fx, fy, fw, fh);

        // Restrained tactical cartography bezel (2px ink contour + 2px muted gold inner trim)
        Color rimColor = completed
            ? Color.Lerp(AtlasChrome.GoldShadow, AtlasChrome.EmeraldMid, 0.45f)
            : AtlasChrome.GoldShadow;
        Color cornerColor = completed ? AtlasChrome.Emerald : AtlasChrome.GoldMid;

        sb.Draw(px, frame, Ink);
        sb.Draw(px, new Rectangle(fx + 2, fy + 2, fw - 4, 2), rimColor);
        sb.Draw(px, new Rectangle(fx + 2, fy + fh - 4, fw - 4, 2), rimColor * 0.72f);
        sb.Draw(px, new Rectangle(fx + 2, fy + 4, 2, fh - 8), rimColor * 0.85f);
        sb.Draw(px, new Rectangle(fx + fw - 4, fy + 4, 2, fh - 8), rimColor * 0.85f);

        // Inner 2px-grid viewport strictly inside the 4px frame border
        Rectangle clip = new(fx + 4, fy + 4, fw - 8, fh - 8);
        if (clip.Width < 32 || clip.Height < 20)
            return;

        // Subtle safe continuous phase (frozen cleanly when BattleEffects.Reduced is active)
        float time = reduced ? 0f : (Main.GameUpdateCount % 36000UL) / 60f;
        float breath = reduced ? 0.92f : 0.90f + 0.10f * MathF.Sin(time * 0.95f);
        int slowTick = reduced ? 0 : (int)((Main.GameUpdateCount / 56UL) & 0xFFFFUL);

        var c = new Canvas(sb, px, clip);

        switch (tab)
        {
            case 0:
                DrawOverview(in c, index, accent, breath, slowTick, reduced);
                break;
            case 1:
                DrawSite(in c, index, accent, breath, slowTick, reduced);
                break;
            case 2:
                DrawFactionPost(in c, index, badge, accent, completed, breath, slowTick, reduced);
                break;
            case 3:
                DrawWarfront(in c, index, accent, breath, slowTick, reduced);
                break;
            case 4:
                DrawGrowth(in c, index, accent, breath, slowTick, reduced);
                break;
            case 5:
                DrawEndgame(in c, index, accent, breath, slowTick, reduced);
                break;
            default:
                DrawArmory(in c, index, accent, completed, breath);
                break;
        }

        // Crisp subtle corner rivets & center cartographic sight-ticks on the bezel (zero text)
        sb.Draw(px, new Rectangle(fx + 2, fy + 2, 2, 2), cornerColor);
        sb.Draw(px, new Rectangle(fx + fw - 4, fy + 2, 2, 2), cornerColor);
        sb.Draw(px, new Rectangle(fx + 2, fy + fh - 4, 2, 2), cornerColor * 0.8f);
        sb.Draw(px, new Rectangle(fx + fw - 4, fy + fh - 4, 2, 2), cornerColor * 0.8f);

        int midX = (fx + fw / 2) & ~1;
        sb.Draw(px, new Rectangle(midX - 6, fy + 2, 12, 2), cornerColor * 0.85f);
        sb.Draw(px, new Rectangle(midX - 4, fy + fh - 4, 8, 2), rimColor);
    }

    // =========================================================================
    // TAB 0: OVERVIEW (5 Hero First-Impression Panoramic Dioramas)
    // =========================================================================

    private static void DrawOverview(in Canvas c, int index, Color accent, float breath, int slowTick, bool reduced)
    {
        switch (index)
        {
            case 0: DrawOverviewTown(in c, breath, slowTick, reduced); break;
            case 1: DrawOverviewGate(in c, breath, slowTick, reduced); break;
            case 2: DrawOverviewEyeAndFleet(in c, breath, slowTick, reduced); break;
            case 3: DrawOverviewHangarColossus(in c, accent, breath, slowTick, reduced); break;
            default: DrawOverviewFourRealms(in c, breath, slowTick, reduced); break;
        }
    }

    /// <summary>
    /// Overview 0: Gothic Industrial Town & Mechanist Outpost at iron dusk.
    /// Multi-plane skyline: distant cog-foundry & aqueduct, gothic factory town, central relay gatehouse, iron skybridge.
    /// </summary>
    private static void DrawOverviewTown(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 13);

        // 1. Stepped dusk sky + sparse high stars
        c.SkyBands(SkyAbyss, new Color(16, 22, 38), new Color(32, 34, 48), horizonY);
        c.StarField(horizonY - 3, 17, new Color(138, 152, 184, 150), AtlasChrome.GoldText * 0.7f, 6);

        // 2. Far depth plane: distant aqueduct arches, smokestacks, half-risen giant cog
        int farCogX = w * 26 / 100;
        int farCogR = Math.Clamp(h / 4, 5, 11);
        c.CogWheel(farCogX, horizonY + 2, farCogR, FarSlate, new Color(26, 34, 52), new Color(40, 50, 74), null);
        c.Rect(0, horizonY, w, groundY - horizonY, FarSlate);
        for (int ax = 6; ax < w - 10; ax += 18)
            c.Rect(ax, horizonY + 2, 7, Math.Max(2, groundY - horizonY - 2), new Color(13, 18, 30));

        // Distant silhouette towers on far flanks
        int farT1 = Math.Clamp(h * 34 / 100, 6, 18);
        c.Rect(w * 6 / 100, horizonY - farT1, 6, farT1 + 2, FarSlate);
        c.Rect(w * 9 / 100, horizonY - farT1 - 4, 3, 4, FarSlate);
        c.Rect(w * 88 / 100, horizonY - farT1 + 2, 8, farT1, FarSlate);

        // 3. Midground hero: Gothic industrial manufactory left, Mechanist relay gatehouse center, bell-works right
        int leftW = Math.Clamp(w * 24 / 100, 22, 58);
        int leftX = w * 8 / 100;
        int leftH = Math.Clamp(h * 48 / 100, 9, 26);
        c.FactoryBlock(leftX, groundY, leftW, leftH, MidDark, MidPlate, MidRim, LanternWarm * breath, 2);
        c.SmokestackPlume(leftX + 5, groundY - leftH - 5, reduced ? 0 : slowTick, new Color(48, 56, 76, 135));
        c.SmokestackPlume(leftX + leftW - 7, groundY - leftH - 7, reduced ? 0 : slowTick + 2, new Color(44, 52, 72, 120));

        // Midground gothic-industrial town hall filling gap between factory and gatehouse
        int midTownX = leftX + leftW + 3;
        int midTownW = Math.Max(0, (w * 50 / 100 - Math.Clamp(w * 16 / 100, 18, 36) / 2) - midTownX - 6);
        if (midTownW >= 12)
        {
            int midTownH = Math.Clamp(h * 34 / 100, 7, 17);
            c.Rect(midTownX - 1, groundY - midTownH - 1, midTownW + 2, midTownH + 1, Ink);
            c.Rect(midTownX, groundY - midTownH, midTownW, midTownH, MidDark);
            c.StepTriangle(midTownX + midTownW / 2, groundY - midTownH, midTownW / 2, Math.Clamp(midTownH / 3, 2, 5), MidDark, MidRim);
            c.Rect(midTownX + midTownW / 2 - 1, groundY - midTownH + 3, 2, 2, LanternWarm * (0.75f * breath));
        }

        // Central Mechanist Outpost Gatehouse with original 8-tooth cog crest & cyan relay beacon
        int gateX = w * 50 / 100;
        int gateW = Math.Clamp(w * 16 / 100, 18, 36);
        int gateH = Math.Clamp(h * 56 / 100, 11, 30);
        int gateTop = groundY - gateH;
        c.Rect(gateX - gateW / 2 - 1, gateTop - 1, gateW + 2, gateH + 1, Ink);
        c.Rect(gateX - gateW / 2, gateTop, gateW, gateH, MidPlate);
        c.Rect(gateX - gateW / 2, gateTop, gateW, 1, MidRim);
        c.Rect(gateX - gateW / 2 + 2, gateTop - 3, gateW - 4, 3, MidDark);
        c.Rect(gateX - gateW / 2 + 4, gateTop - 4, gateW - 8, 1, AtlasChrome.GoldShadow);

        // Pointed gateway with warm amber interior glow
        int archHalf = Math.Max(4, gateW / 4);
        int archH = Math.Clamp(gateH / 2, 5, 13);
        c.PointedArch(gateX, groundY, archHalf, archH, Ink, AtlasChrome.GoldMid, new Color(76, 44, 24));
        c.Rect(gateX - Math.Max(1, archHalf / 2), groundY - Math.Max(3, archH / 2), Math.Max(2, archHalf), Math.Max(2, archH / 2), LanternWarm * (0.72f * breath));

        // Original miniature cog crest above gate & slender antenna mast
        int crestY = gateTop + Math.Clamp(gateH / 4, 3, 7);
        c.CogWheel(gateX, crestY, 3, Ink, AtlasChrome.GoldMid, AtlasChrome.GoldBright, OpticCyan);
        int mastH = Math.Clamp(h / 5, 4, 11);
        c.Rect(gateX, gateTop - 4 - mastH, 1, mastH, MidRim);
        c.Rect(gateX - 2, gateTop - 4 - mastH / 2, 5, 1, MidRim);
        c.Rect(gateX, gateTop - 5 - mastH, 1, 1, OpticCyan * breath);

        // Right-side gothic bell-works & iron skybridge connecting center to right
        int rightX = w * 76 / 100;
        int spireH = Math.Clamp(h * 62 / 100, 12, 34);
        c.GothicSpire(rightX, groundY, Math.Clamp(w / 24, 5, 10), spireH, MidDark, MidPlate, MidRim, LanternWarm * 0.85f);

        int bridgeY = groundY - Math.Clamp(gateH * 45 / 100, 5, 13);
        int bridgeStart = gateX + gateW / 2;
        int bridgeEnd = rightX - 6;
        if (bridgeEnd > bridgeStart + 4)
        {
            c.Rect(bridgeStart, bridgeY, bridgeEnd - bridgeStart, 2, Ink);
            c.Rect(bridgeStart, bridgeY, bridgeEnd - bridgeStart, 1, MidRim);
            for (int bx = bridgeStart + 3; bx < bridgeEnd - 2; bx += 5)
                c.Rect(bx, bridgeY - 2, 1, 2, MidDark);
        }

        // Industrial crane jib on far right edge
        int craneX = w * 89 / 100;
        int craneH = Math.Clamp(h * 52 / 100, 10, 26);
        c.Rect(craneX, groundY - craneH, 2, craneH, Ink);
        c.Rect(craneX - 10, groundY - craneH, 14, 2, MidDark);
        c.Rect(craneX - 10, groundY - craneH, 14, 1, MidRim);
        c.Rect(craneX - 8, groundY - craneH + 2, 1, Math.Max(3, craneH / 3), AtlasChrome.GoldShadow);

        // 4. Foreground ground plane, warm street-lamp & tiny cloaked envoy silhouette
        c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
        int lampX = gateX - gateW / 2 - 7;
        c.Rect(lampX, groundY - 5, 1, 5, MidRim);
        c.Rect(lampX, groundY - 6, 2, 1, LanternWarm * breath);
        c.Rect(lampX - 1, groundY, 4, 1, LanternWarm * (0.28f * breath));

        // Tiny envoy figure by the gateway
        int figX = gateX + archHalf + 3;
        c.Rect(figX, groundY - 4, 2, 4, Ink);
        c.Rect(figX, groundY - 5, 2, 1, AtlasChrome.GoldMid);
        c.Rect(figX + 2, groundY - 3, 1, 1, ForgeEmber * breath);
    }

    /// <summary>
    /// Overview 1: Fortified Bastion Gate & Three Signal Beacons facing three distant warfronts.
    /// </summary>
    private static void DrawOverviewGate(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 13);

        // 1. Storm-navy night sky with faint far-horizon atmospheric glows for the 3 fronts
        c.SkyBands(SkyAbyss, SkyNight, new Color(24, 28, 44), horizonY);
        c.StarField(horizonY - 4, 41, new Color(142, 158, 192, 135), AtlasChrome.GoldText * 0.6f, 7);

        // Restrained distant horizon washes (crimson left, violet mid-right, emerald far-right)
        int bandH = Math.Clamp(h / 6, 3, 7);
        c.Rect(0, horizonY - bandH, w * 28 / 100, bandH, RiftCrimson * 0.14f);
        c.Rect(w * 64 / 100, horizonY - bandH, w * 18 / 100, bandH, HiveViolet * 0.13f);
        c.Rect(w * 82 / 100, horizonY - bandH, w - w * 82 / 100, bandH, TombEmerald * 0.12f);

        // 2. Far Plane: Three distant threat silhouettes on the horizon ridge
        c.RidgeSilhouette(horizonY, Math.Clamp(h / 5, 4, 10), 13, FarSlate, new Color(34, 44, 66), stepped: true);

        // Left: jagged warp-rift spire (clear of left bastion tower)
        int riftX = w * 12 / 100;
        int riftH = Math.Clamp(h * 36 / 100, 6, 18);
        c.GothicSpire(riftX, horizonY + 2, 4, riftH, new Color(24, 16, 26), new Color(42, 22, 34), RiftCrimson * 0.55f, RiftCrimson * breath);

        // Right-Inner: organic bio-spire mound (clear of right bastion tower)
        int hiveX = w * 81 / 100;
        int hiveH = Math.Clamp(h * 30 / 100, 5, 15);
        c.Rect(hiveX - 5, horizonY - hiveH / 2, 10, hiveH / 2 + 2, new Color(26, 20, 38));
        c.Rect(hiveX - 3, horizonY - hiveH, 6, hiveH, new Color(34, 24, 48));
        c.Rect(hiveX - 1, horizonY - hiveH - 2, 2, 2, HiveViolet * 0.7f);
        c.Rect(hiveX - 4, horizonY - hiveH / 3, 1, 1, HiveViolet * breath);
        c.Rect(hiveX + 3, horizonY - hiveH / 2, 1, 1, HiveViolet * breath);

        // Far-Right: stepped obsidian dynasty monolith
        int tombX = w * 92 / 100;
        int tombH = Math.Clamp(h * 36 / 100, 7, 18);
        c.SteppedZiggurat(tombX, horizonY + 2, 5, tombH, new Color(14, 24, 28), new Color(24, 38, 42), TombEmerald * breath);

        // 3. Midground Hero: Monumental Gothic Bastion Wall + Twin Towers + Central Gate
        int cx = w / 2;
        int wallSpan = Math.Clamp(w * 44 / 100, 56, 118);
        int wallLeft = cx - wallSpan / 2;
        int wallH = Math.Clamp(h * 34 / 100, 7, 17);
        int wallTop = groundY - wallH;

        c.Rect(wallLeft - 1, wallTop - 1, wallSpan + 2, wallH + 1, Ink);
        c.Rect(wallLeft, wallTop, wallSpan, wallH, MidDark);
        c.Rect(wallLeft, wallTop, wallSpan, 2, MidPlate);
        c.Rect(wallLeft, wallTop, wallSpan, 1, MidRim);
        // Crenellations along curtain wall
        for (int bx = wallLeft + 2; bx < wallLeft + wallSpan - 3; bx += 6)
            c.Rect(bx, wallTop - 2, 3, 2, MidPlate);

        // Central pointed gatehouse
        int gateW = Math.Clamp(wallSpan * 30 / 100, 20, 42);
        int gateH = Math.Clamp(h * 58 / 100, 11, 31);
        int gateTop = groundY - gateH;
        c.Rect(cx - gateW / 2 - 1, gateTop - 1, gateW + 2, gateH + 1, Ink);
        c.Rect(cx - gateW / 2, gateTop, gateW, gateH, MidPlate);
        c.Rect(cx - gateW / 2, gateTop, gateW, 1, AtlasChrome.GoldMid);
        c.Rect(cx - gateW / 2 + 2, gateTop + 2, gateW - 4, gateH - 2, MidDark);

        // Pointed gate archway & iron portcullis bars
        int archHalf = Math.Clamp(gateW / 3, 5, 11);
        int archH = Math.Clamp(gateH * 56 / 100, 6, 17);
        c.PointedArch(cx, groundY, archHalf, archH, Ink, AtlasChrome.GoldBright, new Color(46, 30, 22));
        for (int gx = cx - archHalf + 3; gx <= cx + archHalf - 3; gx += 3)
            c.Rect(gx, groundY - archH + 3, 1, Math.Max(2, archH - 3), Ink * 0.85f);
        c.Rect(cx - archHalf + 2, groundY - 4, archHalf * 2 - 4, 4, ForgeEmber * (0.45f * breath));

        // Original anvil-and-flame keystone relief above arch
        int reliefY = gateTop + Math.Clamp(gateH / 5, 2, 6);
        c.Rect(cx - 4, reliefY, 8, 2, AtlasChrome.GoldMid);
        c.Rect(cx - 2, reliefY + 2, 4, 2, AtlasChrome.GoldShadow);
        c.Rect(cx - 1, reliefY - 2, 2, 2, LanternWarm * breath);

        // Twin flanking bastion towers
        int towerOff = wallSpan / 2 - 4;
        int towerW = Math.Clamp(wallSpan / 8, 8, 14);
        int towerH = Math.Clamp(h * 48 / 100, 9, 25);
        int tTop = groundY - towerH;
        for (int side = -1; side <= 1; side += 2)
        {
            int tx = cx + side * towerOff;
            c.Rect(tx - towerW / 2 - 1, tTop - 1, towerW + 2, towerH + 1, Ink);
            c.Rect(tx - towerW / 2, tTop, towerW, towerH, MidPlate);
            c.Rect(tx - towerW / 2, tTop, towerW, 1, MidRim);
            c.Rect(tx - 1, tTop + 4, 2, Math.Max(3, towerH / 3), Ink);
            c.Rect(tx, tTop + 5, 1, 2, LanternWarm * 0.85f);
        }

        // Three lit Signal Braziers (left tower, gatehouse crown, right tower)
        int anim = reduced ? 0 : slowTick;
        c.BrazierFlame(cx - towerOff, tTop, AtlasChrome.GoldShadow, ForgeEmber, LanternWarm * breath, anim);
        c.BrazierFlame(cx, gateTop, AtlasChrome.GoldMid, ForgeEmber, Color.Lerp(LanternWarm, Color.White, 0.25f) * breath, anim + 1);
        c.BrazierFlame(cx + towerOff, tTop, AtlasChrome.GoldShadow, ForgeEmber, LanternWarm * breath, anim + 2);

        // 4. Foreground crenellated parapet
        c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: true);
    }

    /// <summary>
    /// Overview 2: Distant Void Fleet & Tall Staring Eye looming over gothic rooftops and gun batteries.
    /// </summary>
    private static void DrawOverviewEyeAndFleet(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 7, 2, 6);
        int roofBase = groundY - Math.Clamp(h / 5, 4, 11);

        // 1. Cold abyssal vigil sky + crisp high starfield
        c.SkyBands(new Color(7, 10, 19), new Color(12, 17, 30), new Color(21, 26, 44), roofBase);
        c.StarField(roofBase - 2, 73, new Color(156, 174, 210, 165), AtlasChrome.GoldText * 0.72f, 10);

        // 2. Upper-left distant orbital/void fleet (3 staggered wedge warships, glacial drift)
        int drift = reduced ? 0 : (slowTick % 12) - 6;
        int fleetTop = Math.Clamp(h * 16 / 100, 3, 9);
        c.WarCruiser(w * 10 / 100 + drift / 2, fleetTop + 2, 16, new Color(26, 34, 54), new Color(64, 80, 112), LanternWarm * 0.85f);
        c.WarCruiser(w * 24 / 100 + drift, fleetTop + Math.Clamp(h / 8, 3, 7), 22, new Color(22, 30, 48), new Color(78, 96, 130), OpticCyan * 0.8f);
        c.WarCruiser(w * 34 / 100 + drift / 3, fleetTop, 11, new Color(30, 38, 58), new Color(56, 70, 100), LanternWarm * 0.7f);

        // Upper-right distant bio-meteor streaks (restrained thin diagonal pips)
        int sx1 = w * 84 / 100 - (reduced ? 0 : slowTick % 5);
        int sy1 = Math.Clamp(h * 14 / 100, 2, 7) + (reduced ? 0 : (slowTick % 5) / 2);
        c.Rect(sx1, sy1, 2, 1, HiveViolet * 0.85f);
        c.Rect(sx1 + 2, sy1 - 1, 3, 1, HiveViolet * 0.35f);
        c.Rect(w * 91 / 100, sy1 + 3, 2, 1, HiveViolet * 0.7f);
        c.Rect(w * 93 / 100, sy1 + 2, 3, 1, HiveViolet * 0.28f);

        // 3. Hero Monument: Tall Staring Eye looming above the gothic rooftops
        int eyeX = w * 60 / 100;
        int eyeY = Math.Clamp(h * 34 / 100, 7, 20);
        int eyeRx = Math.Clamp(h * 26 / 100, 7, 15);
        int eyeRy = Math.Clamp(h * 18 / 100, 4, 10);

        // Faint restrained downward gaze shaft hitting the rooftop ridge (never flashing)
        int beamH = Math.Max(4, roofBase - (eyeY + eyeRy));
        for (int row = 0; row < beamH; row += 2)
        {
            int spread = 3 + row * 2 / 3;
            c.Rect(eyeX - spread, eyeY + eyeRy + row, spread * 2 + 1, 2, new Color(188, 132, 212, 16));
        }

        c.StaringEye(
            eyeX, eyeY, eyeRx, eyeRy,
            crown: AtlasChrome.GoldMid * 0.85f,
            sclera: new Color(46, 36, 68),
            iris: Color.Lerp(LanternWarm, HiveViolet, 0.35f) * breath,
            pupil: Ink,
            glint: Color.White * 0.92f);

        // 4. Midground & Foreground: Dense serrated gothic rooftops, bell-spire left, gun battery right
        // Distant back-row gables
        for (int gx = 2; gx < w - 6; gx += 16)
        {
            int gh = 4 + ((gx * 7) % 6);
            c.Rect(gx, roofBase - gh, 12, gh + (groundY - roofBase), FarSlate);
            c.StepTriangle(gx + 6, roofBase - gh, 6, 4, FarSlate, null);
        }

        // Tall slender Bell-Tower Spire on left-center counterbalancing the Eye
        int bellX = w * 20 / 100;
        int bellH = Math.Clamp(h * 64 / 100, 12, 36);
        c.GothicSpire(bellX, groundY, Math.Clamp(w / 28, 4, 8), bellH, MidDark, MidPlate, MidRim, LanternWarm * breath);

        // Foreground gothic gables spanning across bottom with tiny warm attic windows
        int x = 0;
        int idx = 0;
        while (x < w)
        {
            int bw = 11 + ((idx * 5) % 9);
            int bh = Math.Clamp(h * 22 / 100, 4, 12) + ((idx * 3) % 5);
            int top = groundY - bh;
            c.Rect(x, top, bw, bh, Ink);
            c.Rect(x + 1, top + 1, Math.Max(1, bw - 2), Math.Max(1, bh - 1), MidDark);
            c.StepTriangle(x + bw / 2, top, bw / 2, Math.Clamp(bw / 3, 2, 5), Ink, MidPlate);

            // Sparse warm lit attic windows
            if (idx % 2 == 0 && bw >= 12)
                c.Rect(x + bw / 2 - 1, top + 2, 2, 2, LanternWarm * (0.78f * breath));
            else if (idx % 3 == 1 && bw >= 14)
            {
                c.Rect(x + 4, top + 3, 1, 2, LanternWarm * 0.65f);
                c.Rect(x + bw - 5, top + 3, 1, 2, LanternWarm * 0.65f);
            }

            x += bw - 1;
            idx++;
        }

        // Compact Rooftop Gun Battery on lower right aimed toward the sky
        int batX = w * 82 / 100;
        int batY = groundY - Math.Clamp(h * 24 / 100, 5, 11);
        c.Rect(batX - 7, batY, 14, groundY - batY, Ink);
        c.Rect(batX - 6, batY + 1, 12, Math.Max(2, groundY - batY - 1), MidPlate);
        c.Rect(batX - 5, batY, 10, 1, AtlasChrome.GoldShadow);
        // Angled twin flak barrels pointing up-left toward the gaze/fleet
        c.Rect(batX - 4, batY - 2, 4, 2, MidRim);
        c.Rect(batX - 7, batY - 4, 4, 2, MidRim);
        c.Rect(batX - 9, batY - 5, 2, 1, OpticCyan * breath);

        c.GroundParapet(groundY, GroundInk, MidDark, crenellated: false);
    }

    /// <summary>
    /// Overview 3: Vaulted Gothic Assembly Hangar housing a towering armored Colossus in steel scaffolding.
    /// </summary>
    private static void DrawOverviewHangarColossus(in Canvas c, Color accent, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 7, 3, 6);

        // 1. Hangar interior dark vaulted backdrop + tall rear lancet bay windows
        c.SkyBands(new Color(8, 11, 20), new Color(13, 18, 30), new Color(18, 24, 38), groundY);

        // Tall rear bay windows with faint pale vertical light shafts
        int winW = Math.Clamp(w / 14, 7, 14);
        int winTop = Math.Clamp(h / 6, 3, 9);
        int winH = Math.Max(6, groundY - winTop - 4);
        int leftWinX = w * 18 / 100;
        int rightWinX = w * 82 / 100 - winW;
        for (int s = 0; s < 2; s++)
        {
            int wx = s == 0 ? leftWinX : rightWinX;
            c.Rect(wx - 1, winTop - 1, winW + 2, winH + 2, Ink);
            c.Rect(wx, winTop, winW, winH, new Color(26, 38, 60));
            c.Rect(wx + winW / 2, winTop, 1, winH, Ink);
            c.Rect(wx, winTop + winH / 3, winW, 1, Ink);
            c.Rect(wx, winTop + winH * 2 / 3, winW, 1, Ink);
        }

        // Overhead ribbed hangar ceiling arches & gantry crane beam
        c.Rect(0, 0, w, 2, Ink);
        c.Rect(0, 2, w, 2, MidDark);
        c.Rect(0, 4, w, 1, MidRim * 0.7f);
        for (int rx = 12; rx < w - 8; rx += 22)
        {
            c.Rect(rx, 0, 2, 6, Ink);
            c.Rect(rx - 2, 2, 6, 1, MidPlate);
        }
        // Overhead crane warning amber pips
        c.Rect(w * 35 / 100, 4, 2, 1, LanternWarm * breath);
        c.Rect(w * 65 / 100, 4, 2, 1, LanternWarm * breath);

        // Hanging heraldic guild/legion war-banners flanking the bay
        int banH = Math.Clamp(h * 44 / 100, 8, 20);
        c.BannerStandard(w * 28 / 100, 5 + banH, banH, MidRim, new Color(68, 22, 30), AtlasChrome.Crimson, AtlasChrome.GoldMid, AtlasChrome.GoldBright);
        c.BannerStandard(w * 72 / 100, 5 + banH, banH, MidRim, new Color(24, 34, 62), AtlasChrome.NavyHover, AtlasChrome.GoldMid, AtlasChrome.GoldBright);

        // 2. Hero Center: Towering Armored Colossus + Flanking Gantry Scaffolding
        int cx = w / 2;
        int colH = Math.Clamp(h * 76 / 100, 14, 44);
        c.ColossusSilhouette(
            cx, groundY, colH,
            Ink, MidPlate, AtlasChrome.GoldMid,
            Color.Lerp(LanternWarm, ForgeEmber, 0.25f) * breath,
            withScaffold: true);

        // Subtle welding arc sparks on scaffolding (static or slow gentle toggle, never rapid flash)
        bool sparkA = reduced || (slowTick % 2 == 0);
        int scafOff = Math.Clamp(colH * 42 / 100, 9, 22);
        int scafMidY = groundY - colH * 45 / 100;
        if (sparkA)
            c.Rect(cx - scafOff, scafMidY, 2, 1, OpticCyan);
        else
            c.Rect(cx + scafOff - 1, scafMidY - 3, 2, 1, OpticCyan);

        // 3. Foreground catwalk railing + lone armored champion figure inspecting the Colossus
        c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
        for (int px = 6; px < w - 6; px += 12)
            c.Rect(px, groundY - 2, 1, 2, MidRim * 0.7f);
        c.Rect(0, groundY - 2, w, 1, MidDark);

        int heroX = cx - scafOff - 8;
        c.Rect(heroX, groundY - 5, 3, 5, Ink);
        c.Rect(heroX + 1, groundY - 5, 1, 2, AtlasChrome.GoldBright);
        c.Rect(heroX, groundY - 3, 1, 2, AtlasChrome.ReadableAccent(accent) * 0.85f);
    }

    /// <summary>
    /// Overview 4: Four Realms framed side-by-side in a unified Gothic 4-bay arcade
    /// (Brass Crucible, Rot Orchard, Shattered Astrolabe, Violet Cathedral).
    /// </summary>
    private static void DrawOverviewFourRealms(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 7, 2, 5);
        int pillarW = 3;
        int bayW = Math.Max(16, (w - pillarW * 3) / 4);

        for (int b = 0; b < 4; b++)
        {
            int bx = b * (bayW + pillarW);
            int bw = b == 3 ? (w - bx) : bayW;
            var bay = c.SubCanvas(bx, 0, bw, groundY);
            int bcx = bay.W / 2;
            int bh = bay.H;
            int bHoriz = bh - Math.Clamp(bh / 3, 4, 12);

            switch (b)
            {
                case 0: // Brass Crucible: molten forge chasm + burning greatsword monolith
                    bay.SkyBands(new Color(18, 10, 14), new Color(34, 16, 18), new Color(56, 26, 20), bHoriz);
                    bay.Rect(0, bh - 3, bay.W, 3, ForgeEmber * 0.55f);
                    bay.Rect(0, bh - 2, bay.W, 1, LanternWarm * (0.7f * breath));
                    // Horned foundry flanks
                    bay.Rect(2, bHoriz - 4, 6, bh - bHoriz + 4, Ink);
                    bay.Rect(bay.W - 8, bHoriz - 4, 6, bh - bHoriz + 4, Ink);
                    // Burning vertical blade monolith
                    int swH = Math.Clamp(bh * 72 / 100, 10, 34);
                    int swTop = bh - 3 - swH;
                    bay.Rect(bcx - 2, swTop, 5, swH, Ink);
                    bay.Rect(bcx - 1, swTop + 1, 3, swH - 2, AtlasChrome.GoldMid);
                    bay.Rect(bcx, swTop + 1, 1, swH - 3, LanternWarm * breath);
                    bay.Rect(bcx - 5, swTop + swH / 3, 11, 2, AtlasChrome.GoldBright * 0.9f);
                    break;

                case 1: // Rot Orchard: toxic mist + gnarled dead tree + hanging spore pods
                    bay.SkyBands(new Color(12, 16, 14), new Color(19, 26, 20), new Color(28, 38, 26), bHoriz);
                    bay.Rect(0, bh - 3, bay.W, 3, new Color(22, 34, 20));
                    bay.Rect(4, bh - 2, bay.W - 8, 1, RotLime * (0.65f * breath));
                    bay.GnarledTree(bcx, bh - 2, Math.Clamp(bay.W * 74 / 100, 14, 44), Math.Clamp(bh * 76 / 100, 10, 34),
                        new Color(18, 22, 18), new Color(30, 38, 26), RotLime * breath);
                    break;

                case 2: // Shattered Astrolabe: starfield + brass rings + cyan crystal prism
                    bay.SkyBands(new Color(8, 13, 28), new Color(13, 22, 44), new Color(20, 34, 62), bHoriz);
                    bay.StarField(bh - 3, 91, new Color(156, 198, 236, 160), OpticCyan * 0.75f, 5);
                    int ar = Math.Clamp(Math.Min(bay.W / 3, bh * 38 / 100), 5, 16);
                    bay.AstrolabeRings(bcx, bh / 2, ar, AtlasChrome.GoldShadow, AtlasChrome.GoldBright, OpticCyan * breath, reduced ? 0 : slowTick);
                    break;

                default: // Violet Cathedral: twin needle spires + radiant rose-oculus
                    bay.SkyBands(new Color(14, 10, 24), new Color(24, 16, 40), new Color(38, 22, 58), bHoriz);
                    int spH = Math.Clamp(bh * 78 / 100, 10, 36);
                    int off = Math.Clamp(bay.W / 4, 6, 14);
                    bay.GothicSpire(bcx - off, bh, 4, spH, Ink, new Color(34, 24, 52), new Color(84, 58, 118), HiveViolet * 0.8f);
                    bay.GothicSpire(bcx + off, bh, 4, spH, Ink, new Color(34, 24, 52), new Color(84, 58, 118), HiveViolet * 0.8f);
                    bay.Rect(bcx - off + 2, bh - spH / 2, off * 2 - 4, spH / 2, Ink);
                    bay.RoseWindow(bcx, bh - Math.Clamp(spH * 52 / 100, 6, 18), Math.Clamp(bh / 8, 3, 6), AtlasChrome.GoldMid, HiveViolet * breath, Color.White * 0.9f);
                    break;
            }

            // Gothic top arch corners inside each bay
            bay.Rect(0, 0, 4, 2, Ink);
            bay.Rect(0, 2, 2, 2, Ink);
            bay.Rect(bay.W - 4, 0, 4, 2, Ink);
            bay.Rect(bay.W - 2, 2, 2, 2, Ink);
            bay.Rect(2, 0, bay.W - 4, 1, AtlasChrome.GoldShadow * 0.75f);

            // Divider pilaster between bays
            if (b < 3)
            {
                int px = bx + bw;
                c.Rect(px, 0, pillarW, groundY, Ink);
                c.Rect(px + 1, 1, 1, groundY - 2, AtlasChrome.GoldShadow);
                c.Rect(px + 1, groundY / 2 - 1, 1, 3, AtlasChrome.GoldMid);
            }
        }

        // Unified dark obsidian gallery floor with 4 inlaid realm pips
        c.GroundParapet(groundY, GroundInk, AtlasChrome.GoldShadow, crenellated: false);
        c.Rect(bayW / 2 - 1, groundY + 1, 3, 1, ForgeEmber * breath);
        c.Rect(bayW + pillarW + bayW / 2 - 1, groundY + 1, 3, 1, RotLime * breath);
        c.Rect((bayW + pillarW) * 2 + bayW / 2 - 1, groundY + 1, 3, 1, OpticCyan * breath);
        c.Rect((bayW + pillarW) * 3 + bayW / 2 - 1, groundY + 1, 3, 1, HiveViolet * breath);
    }

    // =========================================================================
    // TAB 1: SITES (5 Distinctive Site Silhouettes)
    // =========================================================================

    private static void DrawSite(in Canvas c, int index, Color accent, float breath, int slowTick, bool reduced)
    {
        switch (index)
        {
            case 0: DrawSiteBlackbell(in c, breath, slowTick, reduced); break;
            case 1: DrawSiteCathedral(in c, breath, slowTick, reduced); break;
            case 2: DrawSiteWorks(in c, breath, slowTick, reduced); break;
            case 3: DrawSiteUnderhive(in c, breath, slowTick, reduced); break;
            default: DrawSiteSepulchre(in c, breath, slowTick, reduced); break;
        }
    }

    /// <summary>
    /// Site 0 — Blackbell Ward: Tall central belfry with hung bronze bell, multi-tier gothic streets,
    /// overhead walkways, storm-shelter arches and hanging street lanterns.
    /// </summary>
    private static void DrawSiteBlackbell(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 13);

        c.SkyBands(new Color(9, 12, 22), new Color(16, 20, 34), new Color(30, 30, 44), horizonY);
        c.StarField(horizonY - 3, 101, new Color(148, 160, 192, 130), LanternWarm * 0.6f, 6);
        c.RidgeSilhouette(horizonY, Math.Clamp(h / 5, 4, 9), 29, FarSlate, MidPlate * 0.7f, stepped: true);

        // Two-tier street tenements flanking the central Black Belfry symmetrically
        int cx = w / 2;
        int midDeckY = groundY - Math.Clamp(h * 26 / 100, 6, 14);
        int bw = Math.Clamp(w * 24 / 100, 20, 56);
        int leftBx = Math.Max(4, w * 8 / 100);
        int rightBx = Math.Min(w - bw - 4, w - leftBx - bw);

        for (int side = 0; side < 2; side++)
        {
            int bx = side == 0 ? leftBx : rightBx;
            int bh = Math.Clamp(h * 52 / 100, 10, 28);
            int top = groundY - bh;

            c.Rect(bx - 1, top - 1, bw + 2, bh + 1, Ink);
            c.Rect(bx, top, bw, bh, MidDark);
            c.Rect(bx, top, bw, 2, MidPlate);
            c.StepTriangle(bx + bw / 4, top, bw / 4, Math.Clamp(bh / 4, 3, 7), MidDark, MidRim);
            c.StepTriangle(bx + bw * 3 / 4, top, bw / 4, Math.Clamp(bh / 4, 3, 7), MidDark, MidRim);

            // Upper floor walkway balcony & warm lit shelter arches below
            c.Rect(bx - 2, midDeckY, bw + 4, 2, MidRim * 0.85f);
            for (int wx = bx + 4; wx < bx + bw - 5; wx += 9)
            {
                c.Rect(wx, top + 4, 2, 3, LanternWarm * (0.72f * breath));
                c.PointedArch(wx + 1, groundY, 3, Math.Clamp(groundY - midDeckY - 2, 4, 8), Ink, MidPlate, new Color(46, 30, 20));
            }
        }

        // Elevated iron skybridges connecting tenements seamlessly to the Black Belfry
        int belfryW = Math.Clamp(w * 15 / 100, 16, 32);
        int leftBridgeX = leftBx + bw;
        int leftBridgeW = (cx - belfryW / 2) - leftBridgeX;
        if (leftBridgeW > 0)
        {
            c.Rect(leftBridgeX, midDeckY, leftBridgeW, 2, Ink);
            c.Rect(leftBridgeX, midDeckY, leftBridgeW, 1, MidRim);
        }
        int rightBridgeX = cx + belfryW / 2;
        int rightBridgeW = rightBx - rightBridgeX;
        if (rightBridgeW > 0)
        {
            c.Rect(rightBridgeX, midDeckY, rightBridgeW, 2, Ink);
            c.Rect(rightBridgeX, midDeckY, rightBridgeW, 1, MidRim);
        }

        // Hero Central Black Belfry Tower with visible hung bronze bell inside pointed belfry arch
        int belfryH = Math.Clamp(h * 78 / 100, 15, 44);
        int bTop = groundY - belfryH;
        c.Rect(cx - belfryW / 2 - 1, bTop - 1, belfryW + 2, belfryH + 1, Ink);
        c.Rect(cx - belfryW / 2, bTop, belfryW, belfryH, MidPlate);
        c.Rect(cx - belfryW / 2 + 2, bTop + 2, belfryW - 4, belfryH - 2, MidDark);
        c.StepTriangle(cx, bTop, belfryW / 2 + 1, Math.Clamp(belfryH / 4, 4, 10), Ink, AtlasChrome.GoldShadow);
        c.Rect(cx, bTop - Math.Clamp(belfryH / 4, 4, 10) - 3, 1, 3, AtlasChrome.GoldMid);

        // Open belfry chamber with hung bell silhouette
        int chamHalf = Math.Max(4, belfryW / 3);
        int chamH = Math.Clamp(belfryH * 36 / 100, 6, 15);
        int chamBase = bTop + Math.Clamp(belfryH * 46 / 100, 8, 20);
        c.PointedArch(cx, chamBase, chamHalf, chamH, Ink, AtlasChrome.GoldMid, new Color(36, 30, 38));
        int bellShift = reduced ? 0 : (slowTick % 4 == 1 ? 1 : slowTick % 4 == 3 ? -1 : 0);
        c.HangingBell(cx + bellShift, chamBase - chamH + 2, Math.Max(4, chamHalf), Math.Clamp(chamH - 4, 4, 9), Ink, AtlasChrome.GoldBright);

        // Ground shelter doorway + three glowing street-bell lanterns along the road
        c.PointedArch(cx, groundY, Math.Max(3, belfryW / 4), Math.Clamp(groundY - midDeckY, 5, 11), Ink, AtlasChrome.GoldMid, new Color(72, 46, 24));
        c.Rect(cx - 1, groundY - 4, 2, 4, LanternWarm * breath);

        c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
        for (int i = 0; i < 3; i++)
        {
            int lx = w * (24 + i * 26) / 100;
            c.Rect(lx, groundY - 4, 1, 4, MidRim);
            c.Rect(lx, groundY - 5, 2, 2, LanternWarm * breath);
        }
    }

    /// <summary>
    /// Site 1 — Ember Cathedral: Symmetrical vaulted nave, flying buttresses, radiant rose window,
    /// three hanging censers on chains, and stepped sanctuary altar.
    /// </summary>
    private static void DrawSiteCathedral(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 6);
        int cx = w / 2;

        // 1. Warm-gold-on-midnight sacred cathedral interior backdrop
        c.SkyBands(new Color(10, 12, 22), new Color(18, 20, 34), new Color(32, 26, 38), groundY);

        // 2. Flanking vaulted aisles & flying buttresses
        int naveHalf = Math.Clamp(w * 22 / 100, 20, 52);
        int archTop = Math.Clamp(h * 12 / 100, 2, 7);

        // Grand central gothic nave arch framing the rose window
        c.PointedArch(cx, groundY, naveHalf + 4, groundY - archTop, Ink, AtlasChrome.GoldShadow, new Color(16, 18, 30));

        // Flanking pointed aisle arches left & right
        int sideSpan = Math.Clamp(w * 14 / 100, 12, 32);
        for (int side = -1; side <= 1; side += 2)
        {
            int ax = cx + side * (naveHalf + sideSpan / 2 + 6);
            c.PointedArch(ax, groundY, sideSpan / 2, Math.Clamp(h * 66 / 100, 12, 36), Ink, MidRim, new Color(12, 16, 28));
            // Tall slender lancet stained-glass slit inside each aisle
            c.Rect(ax - 1, groundY - Math.Clamp(h * 46 / 100, 8, 24), 2, Math.Clamp(h * 28 / 100, 5, 14), LanternWarm * 0.42f);
            // Stepped buttress pillar dividing nave from aisle
            int pilX = cx + side * (naveHalf + 3);
            c.Rect(pilX - 2, archTop, 4, groundY - archTop, Ink);
            c.Rect(pilX - 1, archTop + 2, 2, groundY - archTop - 2, MidPlate);
            c.Rect(pilX - 1, archTop + 2, 1, groundY - archTop - 2, AtlasChrome.GoldShadow);
        }

        // 3. Radiant pixelated Rose Window high in the central nave
        int roseR = Math.Clamp(Math.Min(naveHalf / 2, h * 22 / 100), 4, 11);
        int roseY = archTop + roseR + Math.Clamp(h / 10, 2, 5);
        c.RoseWindow(cx, roseY, roseR, AtlasChrome.GoldBright, Color.Lerp(LanternWarm, ForgeEmber, 0.3f) * breath, Color.White * 0.9f);

        // 4. Three hanging iron Censers centered inside the nave and flanking vaulted aisles
        int cenOff = naveHalf + sideSpan / 2 + 6;
        int cenY = groundY - Math.Clamp(h * 32 / 100, 6, 16);
        int sway = reduced ? 0 : (slowTick % 4 == 1 ? 1 : 0);
        for (int i = -1; i <= 1; i++)
        {
            int x = cx + i * cenOff + (i == 0 ? 0 : sway * i);
            int y = i == 0 ? cenY + 2 : cenY - 1;
            c.Rect(x, 0, 1, y, AtlasChrome.GoldShadow * 0.85f);
            c.Rect(x - 2, y, 5, 2, Ink);
            c.Rect(x - 1, y, 3, 2, AtlasChrome.GoldMid);
            c.Rect(x - 1, y + 2, 3, 1, AtlasChrome.GoldShadow);
            Color ember = i == 0 ? LanternWarm * breath : ForgeEmber * (0.65f * breath);
            c.Rect(x, y - 1, 1, 1, ember);
            if (i == 0)
            {
                c.Rect(x - 1, y - 2, 3, 1, LanternWarm * (0.45f * breath));
                c.Rect(x, y - 3, 1, 1, Color.White * (0.55f * breath));
            }
        }

        // 5. Stepped sanctuary altar & twin candlesticks at floor center
        int altW = Math.Clamp(naveHalf, 16, 36);
        c.Rect(cx - altW / 2 - 4, groundY - 2, altW + 8, 2, MidPlate);
        c.Rect(cx - altW / 2, groundY - 4, altW, 2, MidRim);
        c.Rect(cx - altW / 3, groundY - 6, altW * 2 / 3, 2, AtlasChrome.GoldShadow);
        c.Rect(cx - altW / 3 + 1, groundY - 6, altW * 2 / 3 - 2, 1, AtlasChrome.GoldBright);
        c.Rect(cx - altW / 3 - 2, groundY - 9, 1, 5, AtlasChrome.GoldMid);
        c.Rect(cx - altW / 3 - 2, groundY - 10, 1, 1, LanternWarm * breath);
        c.Rect(cx + altW / 3 + 2, groundY - 9, 1, 5, AtlasChrome.GoldMid);
        c.Rect(cx + altW / 3 + 2, groundY - 10, 1, 1, LanternWarm * breath);

        c.GroundParapet(groundY, GroundInk, AtlasChrome.GoldShadow, crenellated: false);
    }

    /// <summary>
    /// Site 2 — The Works: Giant half-submerged cogwheel, three circuit-breaker pylons with power arcs,
    /// twin foundry stacks and steel Titan gantry over a molten trench.
    /// </summary>
    private static void DrawSiteWorks(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 13);

        c.SkyBands(new Color(10, 13, 22), new Color(18, 20, 32), new Color(36, 26, 28), horizonY);

        // 1. Far plane: Giant half-submerged 8-tooth industrial cogwheel & twin smokestacks
        int cogX = w * 46 / 100;
        int cogR = Math.Clamp(h * 38 / 100, 8, 20);
        c.CogWheel(cogX, groundY - 2, cogR, new Color(16, 20, 32), new Color(28, 34, 48), new Color(56, 62, 78), ForgeEmber * 0.65f);

        int stk1 = w * 60 / 100;
        int stkH = Math.Clamp(h * 66 / 100, 12, 34);
        c.Rect(stk1, groundY - stkH, 5, stkH, MidDark);
        c.Rect(stk1, groundY - stkH, 1, stkH, MidRim);
        c.Rect(stk1 + 9, groundY - stkH + 5, 4, stkH - 5, FarSlate);
        c.SmokestackPlume(stk1 + 2, groundY - stkH - 1, reduced ? 0 : slowTick, new Color(54, 54, 68, 125));

        // 2. Left-Mid: Three vertical Circuit-Breaker Pylons linked by overhead conduit cables
        int pStart = w * 10 / 100;
        int pStep = Math.Clamp(w * 10 / 100, 10, 24);
        int pH = Math.Clamp(h * 46 / 100, 9, 24);
        int conduitY = groundY - pH + 3;
        c.Rect(pStart, conduitY, pStep * 2 + 4, 1, MidRim);
        for (int i = 0; i < 3; i++)
        {
            int px = pStart + i * pStep;
            c.Rect(px - 1, groundY - pH - 1, 7, pH + 1, Ink);
            c.Rect(px, groundY - pH, 5, pH, MidPlate);
            c.Rect(px + 1, groundY - pH + 2, 3, Math.Max(3, pH - 4), MidDark);
            bool online = i < 2 || (!reduced && slowTick % 2 == 0);
            Color node = i == 0 ? OpticCyan * breath : i == 1 ? LanternWarm * breath : (online ? OpticCyan * 0.85f : ForgeEmber * 0.7f);
            c.Rect(px + 1, groundY - pH + 1, 3, 2, node);
            c.Rect(px + 2, groundY - pH - 2, 1, 2, MidRim);
        }

        // 3. Right Hero: Heavy Steel Titan Gantry Frame hoisting an armored torso chassis
        int gx = w * 78 / 100;
        int gw = Math.Clamp(w * 20 / 100, 22, 48);
        int gh = Math.Clamp(h * 74 / 100, 14, 40);
        int gTop = groundY - gh;

        // Vertical steel gantry legs & cross-beam
        c.Rect(gx - gw / 2, gTop, 3, gh, Ink);
        c.Rect(gx - gw / 2 + 1, gTop + 1, 1, gh - 1, MidRim);
        c.Rect(gx + gw / 2 - 3, gTop, 3, gh, Ink);
        c.Rect(gx + gw / 2 - 2, gTop + 1, 1, gh - 1, MidRim);
        c.Rect(gx - gw / 2 - 2, gTop, gw + 4, 3, Ink);
        c.Rect(gx - gw / 2 - 1, gTop + 1, gw + 2, 1, AtlasChrome.GoldMid);

        // Hoisted armored chassis silhouette suspended on twin chains
        int chW = Math.Clamp(gw / 2, 10, 20);
        int chH = Math.Clamp(gh * 42 / 100, 6, 16);
        int chTop = gTop + Math.Clamp(gh * 22 / 100, 4, 9);
        c.Rect(gx - chW / 3, gTop + 3, 1, chTop - gTop - 3, MidRim);
        c.Rect(gx + chW / 3, gTop + 3, 1, chTop - gTop - 3, MidRim);
        c.Rect(gx - chW / 2 - 1, chTop - 1, chW + 2, chH + 2, Ink);
        c.Rect(gx - chW / 2, chTop, chW, chH, MidPlate);
        c.Rect(gx - chW / 2, chTop, chW, 1, AtlasChrome.GoldShadow);
        c.Rect(gx - 2, chTop + chH / 3, 4, 2, ForgeEmber * breath);

        // 4. Foreground industrial deck with molten slag trench glow
        c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
        c.Rect(gx - gw / 2 + 3, groundY + 1, Math.Max(6, gw - 6), 2, ForgeEmber * (0.7f * breath));
        c.Rect(gx - gw / 4, groundY + 1, Math.Max(4, gw / 2), 1, LanternWarm * breath);
    }

    /// <summary>
    /// Site 3 — Underhive: Ribbed chitin-bone cavern vault, hanging stalactites, shadowy Brood Spire
    /// in the abyss, and terraced egg-sac clutches with one glowing ripe brood clutch.
    /// </summary>
    private static void DrawSiteUnderhive(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 12);

        // 1. Deep subterranean violet-abyssal cavern backdrop
        c.SkyBands(new Color(10, 8, 20), new Color(18, 13, 32), new Color(28, 18, 44), horizonY);

        // 2. Far abyssal Brood Spire / Hive Heart towering in silhouette center-right
        int heartX = w * 66 / 100;
        int heartH = Math.Clamp(h * 72 / 100, 13, 38);
        int heartW = Math.Clamp(w * 14 / 100, 14, 30);
        c.Rect(heartX - heartW / 2, groundY - heartH * 60 / 100, heartW, heartH * 60 / 100, new Color(22, 14, 36));
        c.Rect(heartX - heartW / 3, groundY - heartH, heartW * 2 / 3, heartH, new Color(26, 16, 42));
        c.StepTriangle(heartX, groundY - heartH, heartW / 3, 5, new Color(26, 16, 42), new Color(46, 26, 68));
        // Faint bio-veins inside the distant Brood Spire
        c.Rect(heartX - 1, groundY - heartH * 70 / 100, 2, Math.Max(4, heartH / 3), HiveViolet * (0.55f * breath));
        c.Rect(heartX - 4, groundY - heartH * 42 / 100, 2, 2, HiveViolet * 0.45f);
        c.Rect(heartX + 3, groundY - heartH * 48 / 100, 2, 2, HiveViolet * 0.45f);

        // 3. Curving bone-chitin cavern ribs & hanging roof stalactites
        c.Rect(0, 0, w, 2, Ink);
        for (int sx = 6; sx < w - 4; sx += 15)
        {
            int stH = 3 + ((sx * 5) % Math.Clamp(h / 5, 4, 10));
            c.StepTriangle(sx, 2, 3, -stH, Ink, new Color(34, 24, 48));
        }
        // Flanking organic chitin pillars framing left & right edges
        c.Rect(0, 0, 7, h, Ink);
        c.Rect(7, 2, 3, h - 4, new Color(28, 20, 42));
        c.Rect(w - 7, 0, 7, h, Ink);
        c.Rect(w - 10, 2, 3, h - 4, new Color(28, 20, 42));

        // 4. Midground organic ledges & egg-sac clutches (center-left ripest luminous clutch)
        int ledgeY = groundY - Math.Clamp(h * 16 / 100, 3, 8);
        c.Rect(w * 12 / 100, ledgeY, w * 40 / 100, groundY - ledgeY, Ink);
        c.Rect(w * 13 / 100, ledgeY + 1, w * 38 / 100, 2, new Color(44, 30, 58));

        // Dormant chitin clutches
        c.EggSac(w * 20 / 100, ledgeY + 1, Math.Clamp(h / 11, 3, 5), Ink, new Color(46, 30, 62), HiveViolet * 0.45f, ripe: false);
        c.EggSac(w * 42 / 100, ledgeY + 1, Math.Clamp(h / 12, 3, 4), Ink, new Color(46, 30, 62), HiveViolet * 0.45f, ripe: false);
        c.EggSac(w * 82 / 100, groundY, Math.Clamp(h / 10, 3, 5), Ink, new Color(46, 30, 62), HiveViolet * 0.5f, ripe: false);

        // Hero ripest pulsing egg clutch (focal luminous accent)
        int ripeX = w * 31 / 100;
        int ripeR = Math.Clamp(h / 8, 4, 7);
        c.EggSac(ripeX, ledgeY + 1, ripeR, Ink, new Color(76, 38, 102), Color.Lerp(HiveViolet, Color.White, 0.25f) * breath, ripe: true);

        // Sparse drifting cavern spores (1-logical-pixel motes, slow vertical drift)
        int lift = reduced ? 0 : slowTick % 5;
        c.Rect(ripeX - 5, ledgeY - ripeR - 3 - lift, 1, 1, HiveViolet * 0.75f);
        c.Rect(ripeX + 4, ledgeY - ripeR - 5 - (lift / 2), 1, 1, LanternWarm * 0.65f);
        c.Rect(heartX - 8, groundY - heartH / 2 - lift, 1, 1, HiveViolet * 0.55f);

        c.GroundParapet(groundY, GroundInk, new Color(42, 28, 56), crenellated: false);
    }

    /// <summary>
    /// Site 4 — Folded Sepulchre: Stepped obsidian necropolis, flanking revival obelisk pylons,
    /// floating geometric diamond folding-gate with emerald ribs, and reassembling guardian silhouette.
    /// </summary>
    private static void DrawSiteSepulchre(in Canvas c, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 13);
        int cx = w / 2;

        // 1. Cold obsidian-teal necropolis sky + crisp distant geometry
        c.SkyBands(new Color(7, 13, 18), new Color(11, 21, 28), new Color(16, 32, 38), horizonY);
        c.StarField(horizonY - 3, 149, new Color(110, 186, 168, 130), TombEmerald * 0.65f, 6);

        // 2. Far stepped obsidian ziggurats on flanks
        int zigH = Math.Clamp(h * 48 / 100, 9, 25);
        c.SteppedZiggurat(w * 15 / 100, groundY, Math.Clamp(w * 10 / 100, 10, 24), zigH, Ink, new Color(20, 34, 38), TombEmerald * 0.65f);
        c.SteppedZiggurat(w * 85 / 100, groundY, Math.Clamp(w * 10 / 100, 10, 24), zigH, Ink, new Color(20, 34, 38), TombEmerald * 0.65f);

        // 3. Hero Center & Twin Revival Obelisk Pylons flanking the central Folding Gate
        int gateR = Math.Clamp(h * 30 / 100, 6, 15);
        int gateY = groundY - gateR - Math.Clamp(h / 7, 3, 8);
        int bob = reduced ? 0 : (slowTick % 4 == 1 ? -1 : 0);

        int pyOff = Math.Clamp(w * 20 / 100, 20, 48);
        int pyH = Math.Clamp(h * 66 / 100, 12, 36);
        int pyTop = groundY - pyH;
        for (int side = -1; side <= 1; side += 2)
        {
            int px = cx + side * pyOff;
            c.Rect(px - 3, pyTop, 7, pyH, Ink);
            c.Rect(px - 2, pyTop + 1, 5, pyH - 1, new Color(22, 34, 38));
            c.StepTriangle(px, pyTop, 3, 4, Ink, new Color(36, 56, 58));
            // Vertical glowing emerald revival conduit line
            c.Rect(px, pyTop + 3, 1, Math.Max(4, pyH - 6), TombEmerald * (0.85f * breath));
            c.Rect(px - 1, pyTop + 3, 3, 1, TombEmerald * 0.7f);
            // Horizontal tether beam connecting obelisk cleanly to folding gate corner tips
            int beamY = gateY + bob;
            int bx0 = side < 0 ? px + 3 : cx + gateR + 1;
            int bx1 = side < 0 ? cx - gateR - 1 : px - 3;
            if (bx1 > bx0)
                c.Rect(bx0, beamY, bx1 - bx0, 1, TombEmerald * (0.42f * breath));
        }

        // 4. Hero Center: Hovering Geometric Diamond Folding-Gate Portal + Coalescing Sentinel
        c.FoldingPortal(cx, gateY + bob, gateR, Ink, TombEmerald * breath, Color.White * 0.9f);

        // Angular original tomb glyph etched above portal
        if (gateY - gateR >= 4)
        {
            int gy = Math.Max(2, gateY - gateR - 4);
            c.Rect(cx - 4, gy, 9, 1, TombEmerald * 0.8f);
            c.Rect(cx, gy, 1, 3, TombEmerald * 0.8f);
            c.Rect(cx - 2, gy + 2, 5, 1, TombEmerald * 0.55f);
        }

        // Slender reassembling sentinel silhouette beneath the emerald beam
        c.Rect(cx - 1, gateY + gateR, 3, Math.Max(2, groundY - (gateY + gateR)), TombEmerald * 0.22f);
        c.Rect(cx - 1, groundY - 6, 3, 6, Ink);
        c.Rect(cx, groundY - 6, 1, 1, TombEmerald * breath);
        c.Rect(cx - 2, groundY - 4, 5, 1, new Color(36, 56, 58));

        c.GroundParapet(groundY, GroundInk, new Color(34, 58, 56), crenellated: false);
    }

    // =========================================================================
    // TAB 2: FACTIONS (Home-Site Horizon + Faction Heraldic War-Standard)
    // =========================================================================

    private static void DrawFactionPost(
        in Canvas c, int index, int badge, Color accent, bool completed, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 6);
        int horizonY = groundY - Math.Clamp(h / 4, 4, 11);

        int faction = badge is >= 0 and < Conquest.Factions ? badge : Math.Clamp(index, 0, Conquest.Factions - 1);
        int homeSite = Conquest.Home(faction);
        Color rawTint = Conquest.Tint(faction);
        Color bannerMid = AtlasChrome.ReadableAccent(rawTint);
        Color bannerDark = Color.Lerp(rawTint, Ink, 0.55f);
        Color bannerBright = Color.Lerp(bannerMid, Color.White, 0.35f);

        // Subtle sky tinted toward faction hue
        Color skyLow = Color.Lerp(SkySlate, bannerDark, 0.32f);
        c.SkyBands(SkyAbyss, SkyNight, skyLow, horizonY);
        c.StarField(horizonY - 2, 200 + faction * 13, new Color(150, 166, 198, 120), bannerBright * 0.55f, 5);

        // Home-site architectural silhouette across the horizon (0 city, 1 cathedral, 2 works, 3 hive, 4 tomb)
        int cx = w * 56 / 100;
        switch (homeSite)
        {
            case 0: // Blackbell city spires
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 5, 3, 8), 31, FarSlate, MidPlate, stepped: true);
                c.GothicSpire(cx, groundY, 6, Math.Clamp(h * 64 / 100, 10, 28), MidDark, MidPlate, MidRim, bannerMid * 0.85f);
                c.FactoryBlock(cx + 18, groundY, 22, Math.Clamp(h * 38 / 100, 7, 16), MidDark, MidPlate, MidRim, LanternWarm * 0.7f, 1);
                break;
            case 1: // Ember Cathedral arches
                c.PointedArch(cx, groundY, Math.Clamp(w / 8, 12, 26), Math.Clamp(h * 68 / 100, 12, 30), Ink, AtlasChrome.GoldShadow, new Color(18, 22, 36));
                c.RoseWindow(cx, groundY - Math.Clamp(h * 42 / 100, 7, 17), Math.Clamp(h / 10, 3, 5), AtlasChrome.GoldMid, bannerMid * breath, Color.White * 0.8f);
                break;
            case 2: // The Works forge cog & stacks
                c.CogWheel(cx, groundY - 2, Math.Clamp(h * 36 / 100, 7, 16), FarSlate, MidPlate, MidRim, bannerMid * 0.8f);
                c.FactoryBlock(cx - 28, groundY, 20, Math.Clamp(h * 42 / 100, 7, 18), MidDark, MidPlate, MidRim, ForgeEmber * 0.8f, 2);
                break;
            case 3: // Underhive bio-spires
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 4, 4, 10), 67, new Color(24, 16, 36), new Color(46, 28, 66), stepped: false);
                c.EggSac(cx, groundY, Math.Clamp(h / 8, 4, 7), Ink, new Color(48, 28, 66), bannerMid * breath, ripe: true);
                c.EggSac(cx + 16, groundY, Math.Clamp(h / 11, 3, 5), Ink, new Color(36, 22, 52), HiveViolet * 0.55f, ripe: false);
                break;
            default: // Folded Sepulchre ziggurat & portal
                c.SteppedZiggurat(cx - 16, groundY, 12, Math.Clamp(h * 52 / 100, 9, 22), Ink, new Color(20, 34, 38), TombEmerald * 0.7f);
                c.FoldingPortal(cx + 12, groundY - Math.Clamp(h * 34 / 100, 6, 15), Math.Clamp(h / 8, 4, 7), Ink, bannerMid * breath, Color.White * 0.85f);
                break;
        }

        // Foreground Left: Bold Faction Heraldic War-Standard Banner + Bastion Post Arch
        int banX = w * 18 / 100;
        int banH = Math.Clamp(h * 66 / 100, 11, 28);
        c.BannerStandard(banX, groundY, banH, AtlasChrome.GoldMid, bannerDark, bannerMid, bannerBright, AtlasChrome.GoldBright);

        // Second smaller companion banner on far right
        int banR = w * 86 / 100;
        c.BannerStandard(banR, groundY, Math.Clamp(banH * 78 / 100, 9, 22), AtlasChrome.GoldShadow, bannerDark, bannerMid, bannerBright, AtlasChrome.GoldMid);

        // Consecrated brazier flame if faction trial cleared
        if (completed)
            c.BrazierFlame(banX + 10, groundY, AtlasChrome.GoldMid, AtlasChrome.EmeraldMid, AtlasChrome.Emerald * breath, reduced ? 0 : slowTick);

        c.GroundParapet(groundY, GroundInk, Color.Lerp(MidPlate, bannerMid, 0.25f), crenellated: true);
    }

    // =========================================================================
    // TAB 3: FRONTS / WARFRONTS (13 Tactical Theater Dioramas)
    // =========================================================================

    private static void DrawWarfront(in Canvas c, int index, Color accent, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 13);
        int cx = w / 2;

        switch (index)
        {
            case 0: // Carry the light: Blackbell streetscape with glowing protective dome & beacon
                c.SkyBands(SkyAbyss, SkyNight, new Color(28, 30, 46), horizonY);
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 4, 5, 11), 19, FarSlate, MidPlate, stepped: true);
                c.GothicSpire(w * 20 / 100, groundY, 6, Math.Clamp(h * 66 / 100, 12, 34), MidDark, MidPlate, MidRim, LanternWarm * breath);
                // Protective dome shield over escort silhouettes at center
                int domeR = Math.Clamp(h * 34 / 100, 7, 17);
                c.ArchDome(cx, groundY, domeR, OpticCyan * (0.75f * breath), OpticCyan * 0.14f);
                c.Rect(cx - 4, groundY - 4, 2, 4, Ink);
                c.Rect(cx, groundY - 5, 2, 5, LanternWarm * breath);
                c.Rect(cx + 4, groundY - 4, 2, 4, Ink);
                // Falling shock-bomb trail on right
                c.Rect(w * 78 / 100, Math.Clamp(h / 4, 4, 12), 2, 3, ForgeEmber * breath);
                c.Rect(w * 79 / 100, Math.Clamp(h / 4, 4, 12) - 4, 1, 4, ForgeEmber * 0.4f);
                c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
                break;

            case 1: // Hold the barricade: Twin barricades, crossed searchlights, shelter arch
                c.SkyBands(SkyAbyss, new Color(15, 19, 32), new Color(28, 26, 40), horizonY);
                // Crossed subtle searchlight beams
                for (int s = 0; s < groundY - 4; s += 2)
                {
                    c.Rect(w * 22 / 100 + s, groundY - 4 - s, 3, 2, new Color(180, 196, 224, 18));
                    c.Rect(w * 78 / 100 - s, groundY - 4 - s, 3, 2, new Color(180, 196, 224, 18));
                }
                c.PointedArch(cx, groundY, Math.Clamp(w / 10, 10, 22), Math.Clamp(h * 52 / 100, 10, 26), Ink, AtlasChrome.GoldMid, new Color(56, 36, 22));
                // Left & right iron street barricades
                for (int side = -1; side <= 1; side += 2)
                {
                    int bx = cx + side * Math.Clamp(w * 28 / 100, 24, 66);
                    c.Rect(bx - 8, groundY - 6, 16, 6, Ink);
                    c.Rect(bx - 7, groundY - 5, 14, 4, MidPlate);
                    c.Rect(bx - 6, groundY - 7, 2, 2, MidRim);
                    c.Rect(bx + 4, groundY - 7, 2, 2, MidRim);
                    c.Rect(bx, groundY - 6, 2, 1, ForgeEmber * breath);
                }
                c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: true);
                break;

            case 2: // Broodheart: Deep hive chamber, matriarch tethered to flanking incubators
                c.SkyBands(new Color(10, 7, 19), new Color(19, 12, 32), new Color(32, 18, 48), horizonY);
                int matH = Math.Clamp(h * 64 / 100, 12, 34);
                c.Rect(cx - 10, groundY - matH * 65 / 100, 20, matH * 65 / 100, Ink);
                c.Rect(cx - 8, groundY - matH, 16, matH, new Color(40, 22, 58));
                c.Rect(cx - 4, groundY - matH + 3, 8, 4, HiveViolet * breath);
                c.Rect(cx - 2, groundY - matH + 4, 4, 2, Color.White * 0.85f);
                // Flanking incubators tethered by glowing violet bio-links
                for (int side = -1; side <= 1; side += 2)
                {
                    int ix = cx + side * Math.Clamp(w * 28 / 100, 24, 62);
                    c.EggSac(ix, groundY, Math.Clamp(h / 8, 4, 7), Ink, new Color(58, 28, 78), HiveViolet * breath, ripe: true);
                    int lx0 = side < 0 ? ix + 5 : cx + 8;
                    int lx1 = side < 0 ? cx - 8 : ix - 5;
                    if (lx1 > lx0)
                        c.Rect(lx0, groundY - matH / 3, lx1 - lx0, 1, HiveViolet * (0.75f * breath));
                }
                c.GroundParapet(groundY, GroundInk, new Color(52, 30, 70), crenellated: false);
                break;

            case 3: // Iron Lifeline: Armored convoy rolling across 3-stage bridge horizon
            case 4: // Field orders: Artillery barrage over armored column
            case 5: // Convoy tactics: Fortified armored formation with supply rig
                c.SkyBands(SkyAbyss, SkyNight, new Color(28, 32, 48), horizonY);
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 4, 4, 10), 47 + index * 7, FarSlate, MidPlate, stepped: true);
                // Elevated highway bridge
                c.Rect(0, groundY - 2, w, 2, MidRim);
                for (int px = 14; px < w - 10; px += 26)
                    c.Rect(px, groundY, 4, h - groundY, MidDark);

                // Armored Convoy Tanks & Central Supply Rig
                int shift = reduced ? 0 : (slowTick % 8) - 4;
                DrawArmoredTank(in c, cx - 34 + shift / 2, groundY - 2, 16, MidPlate, AtlasChrome.GoldMid, LanternWarm * breath);
                // Heavy Supply Rig in center
                c.Rect(cx - 12 + shift / 2, groundY - 9, 24, 7, Ink);
                c.Rect(cx - 11 + shift / 2, groundY - 8, 22, 5, MidPlate);
                c.Rect(cx - 9 + shift / 2, groundY - 10, 14, 2, AtlasChrome.GoldShadow);
                c.Rect(cx + 6 + shift / 2, groundY - 7, 3, 2, OpticCyan * breath);
                DrawArmoredTank(in c, cx + 22 + shift / 2, groundY - 2, 16, MidPlate, AtlasChrome.GoldMid, ForgeEmber * breath);

                if (index == 4) // Field orders: artillery arc & target reticle
                {
                    int tx = w * 84 / 100;
                    c.Rect(tx - 4, horizonY - 2, 9, 1, ForgeEmber * breath);
                    c.Rect(tx, horizonY - 6, 1, 9, ForgeEmber * breath);
                    c.Rect(cx + 32, horizonY - 8, 2, 1, LanternWarm * breath);
                    c.Rect(cx + 46, horizonY - 11, 2, 1, LanternWarm * 0.8f);
                    c.Rect(tx - 6, horizonY - 7, 2, 1, ForgeEmber * breath);
                }
                else if (index == 5) // Tactics: defensive shield-arc over rig
                {
                    c.ArchDome(cx + shift / 2, groundY - 2, Math.Clamp(h * 30 / 100, 8, 16), AtlasChrome.GoldBright * 0.65f, AtlasChrome.GoldMid * 0.1f);
                }
                c.GroundParapet(groundY, GroundInk, MidDark, crenellated: false);
                break;

            case 6: // Tainted moon: Giant crimson blood moon rising over gothic watchtowers
                c.SkyBands(new Color(14, 8, 14), new Color(28, 12, 18), new Color(46, 18, 24), horizonY);
                int moonR = Math.Clamp(h * 34 / 100, 7, 18);
                c.FilledDisc(cx, horizonY - moonR / 2, moonR, new Color(118, 28, 38), RiftCrimson * breath);
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 4, 4, 10), 83, Ink, new Color(58, 24, 34), stepped: true);
                c.GothicSpire(w * 24 / 100, groundY, 5, Math.Clamp(h * 56 / 100, 10, 28), Ink, MidDark, RiftCrimson * 0.55f, LanternWarm);
                c.GothicSpire(w * 76 / 100, groundY, 5, Math.Clamp(h * 50 / 100, 9, 25), Ink, MidDark, RiftCrimson * 0.55f, LanternWarm);
                c.GroundParapet(groundY, GroundInk, new Color(64, 24, 32), crenellated: true);
                break;

            case 7: // Dungeon relic: Stone dungeon vaults with emerald spatial rift
                c.SkyBands(new Color(9, 12, 20), new Color(16, 20, 32), new Color(24, 30, 44), groundY);
                for (int ax = w * 16 / 100; ax <= w * 84 / 100; ax += Math.Clamp(w / 4, 26, 62))
                    c.PointedArch(ax, groundY, 10, Math.Clamp(h * 64 / 100, 12, 32), Ink, MidRim, new Color(12, 16, 26));
                c.FoldingPortal(cx, groundY - Math.Clamp(h * 36 / 100, 7, 16), Math.Clamp(h / 6, 5, 11), Ink, TombEmerald * breath, Color.White * 0.9f);
                c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
                break;

            case 8: // Jungle blight: Layered jungle canopy & toxic spore pods
                c.SkyBands(new Color(9, 16, 16), new Color(15, 28, 24), new Color(24, 42, 32), horizonY);
                c.GnarledTree(w * 24 / 100, groundY, 34, Math.Clamp(h * 74 / 100, 13, 36), new Color(16, 28, 22), new Color(24, 46, 32), RotLime * breath);
                c.GnarledTree(w * 74 / 100, groundY, 38, Math.Clamp(h * 78 / 100, 14, 38), new Color(16, 28, 22), new Color(26, 50, 34), HiveViolet * breath);
                c.EggSac(cx, groundY, Math.Clamp(h / 9, 4, 7), Ink, new Color(46, 36, 58), RotLime * breath, ripe: true);
                c.GroundParapet(groundY, GroundInk, new Color(34, 54, 36), crenellated: false);
                break;

            case 9: // Escalation: Descending drop-pods & tactical radar sweep arcs
                c.SkyBands(SkyAbyss, SkyNight, new Color(28, 26, 42), horizonY);
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 4, 4, 10), 113, FarSlate, MidPlate, stepped: true);
                for (int p = 0; p < 3; p++)
                {
                    int px = w * (24 + p * 26) / 100;
                    int py = Math.Clamp(h * (20 + (p % 2) * 14) / 100, 4, 18) + (reduced ? 0 : (slowTick + p) % 4);
                    c.Rect(px - 2, py, 5, 6, Ink);
                    c.Rect(px - 1, py + 1, 3, 4, MidPlate);
                    c.Rect(px, py - 4, 1, 4, ForgeEmber * (0.65f * breath));
                    c.Rect(px, py + 5, 1, 1, LanternWarm * breath);
                }
                c.ArchDome(cx, groundY, Math.Clamp(h * 32 / 100, 7, 16), AtlasChrome.GoldMid * 0.55f, Color.Transparent);
                c.GroundParapet(groundY, GroundInk, AtlasChrome.GoldShadow, crenellated: true);
                break;

            case 10: // Scrap stampede: Spiked iron war-truck charging across scrap mesas
                c.SkyBands(new Color(14, 12, 16), new Color(26, 22, 22), new Color(44, 32, 24), horizonY);
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 4, 4, 10), 137, new Color(30, 24, 22), new Color(56, 42, 34), stepped: true);
                int trX = cx + (reduced ? 0 : (slowTick % 6) - 3);
                // Spiked war-truck silhouette
                c.Rect(trX - 18, groundY - 10, 34, 8, Ink);
                c.Rect(trX - 17, groundY - 9, 32, 6, new Color(58, 52, 46));
                c.Rect(trX + 4, groundY - 14, 10, 5, Ink);
                c.Rect(trX + 5, groundY - 13, 8, 3, new Color(84, 74, 62));
                // Roof turret & front ram spikes
                c.Rect(trX - 8, groundY - 13, 8, 3, MidRim);
                c.Rect(trX + 16, groundY - 8, 4, 2, ForgeEmber * breath);
                c.Rect(trX + 16, groundY - 5, 5, 2, AtlasChrome.GoldMid);
                // Heavy iron wheels & fiery exhaust
                c.Rect(trX - 14, groundY - 3, 6, 3, Ink);
                c.Rect(trX + 6, groundY - 3, 6, 3, Ink);
                c.Rect(trX - 22, groundY - 11, 4, 2, ForgeEmber * (0.8f * breath));
                c.GroundParapet(groundY, GroundInk, new Color(64, 52, 42), crenellated: false);
                break;

            case 11: // Azure convergence: Mobile battle-suit & hovering drones linked by cyan beams
                c.SkyBands(new Color(8, 14, 26), new Color(13, 24, 42), new Color(20, 38, 60), horizonY);
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 5, 4, 9), 163, new Color(16, 28, 44), new Color(34, 58, 84), stepped: true);
                // Angular mobile suit silhouette at center
                int msH = Math.Clamp(h * 58 / 100, 11, 28);
                c.Rect(cx - 5, groundY - msH, 10, msH, Ink);
                c.Rect(cx - 4, groundY - msH + 1, 8, msH - 2, new Color(44, 92, 134));
                c.Rect(cx - 8, groundY - msH + 3, 4, 5, new Color(66, 134, 184));
                c.Rect(cx + 4, groundY - msH + 3, 4, 5, new Color(66, 134, 184));
                c.Rect(cx - 2, groundY - msH + 2, 4, 2, OpticCyan * breath);
                // 3 hovering circular drones connected by razor-thin cyan targeting links
                for (int d = -1; d <= 1; d += 2)
                {
                    int dx = cx + d * Math.Clamp(w * 24 / 100, 22, 54);
                    int dy = groundY - msH + 4 + (reduced ? 0 : (slowTick % 3 == 1 ? -1 : 0));
                    c.Rect(dx - 4, dy, 9, 3, Ink);
                    c.Rect(dx - 3, dy + 1, 7, 1, new Color(196, 214, 230));
                    c.Rect(dx, dy + 2, 1, 1, OpticCyan * breath);
                    int lx0 = d < 0 ? dx + 4 : cx + 6;
                    int lx1 = d < 0 ? cx - 6 : dx - 4;
                    if (lx1 > lx0)
                        c.Rect(lx0, dy + 1, lx1 - lx0, 1, OpticCyan * (0.65f * breath));
                }
                c.GroundParapet(groundY, GroundInk, new Color(46, 86, 122), crenellated: false);
                break;

            default: // Forge battery: Twin anti-air siege cannon inside welding scaffold frame
                c.SkyBands(SkyAbyss, SkyNight, new Color(28, 28, 42), horizonY);
                int fW = Math.Clamp(w * 26 / 100, 26, 56);
                int fH = Math.Clamp(h * 68 / 100, 13, 34);
                int fTop = groundY - fH;
                // Steel rig brackets
                c.Rect(cx - fW / 2, fTop, 3, fH, Ink);
                c.Rect(cx + fW / 2 - 3, fTop, 3, fH, Ink);
                c.Rect(cx - fW / 2, fTop, fW, 2, AtlasChrome.GoldMid);
                // Heavy twin siege cannon silhouette rising at center
                c.Rect(cx - 10, groundY - fH / 2, 20, fH / 2, Ink);
                c.Rect(cx - 9, groundY - fH / 2 + 1, 18, fH / 2 - 1, MidPlate);
                c.Rect(cx - 4, fTop + 4, 3, fH / 2, MidRim);
                c.Rect(cx + 1, fTop + 4, 3, fH / 2, MidRim);
                c.Rect(cx - 4, fTop + 3, 8, 1, LanternWarm * breath);
                // Power cell crates below
                c.Rect(cx - fW / 2 - 10, groundY - 4, 6, 4, OpticCyan * 0.7f);
                c.Rect(cx + fW / 2 + 4, groundY - 4, 6, 4, OpticCyan * 0.7f);
                c.GroundParapet(groundY, GroundInk, AtlasChrome.GoldShadow, crenellated: false);
                break;
        }
    }

    // =========================================================================
    // TAB 4: GROWTH / TRAINING (8 Sanctuary & Foundry Dioramas)
    // =========================================================================

    private static void DrawGrowth(in Canvas c, int index, Color accent, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int cx = w / 2;

        switch (index)
        {
            case 0: // Gene therapy: Illuminated apothecary stasis cylinders & helix motif
                c.SkyBands(new Color(8, 13, 22), new Color(14, 22, 34), new Color(20, 32, 46), groundY);
                int vatH = Math.Clamp(h * 62 / 100, 11, 30);
                for (int i = -1; i <= 1; i++)
                {
                    int vx = cx + i * Math.Clamp(w * 20 / 100, 20, 44);
                    int vw = i == 0 ? 12 : 9;
                    int vh = i == 0 ? vatH : vatH - 4;
                    c.Rect(vx - vw / 2 - 1, groundY - vh - 2, vw + 2, vh + 2, Ink);
                    c.Rect(vx - vw / 2, groundY - vh, vw, vh, new Color(18, 42, 48));
                    c.Rect(vx - vw / 2, groundY - vh - 2, vw, 2, AtlasChrome.GoldMid);
                    c.Rect(vx - vw / 2, groundY - 2, vw, 2, AtlasChrome.GoldShadow);
                    Color glow = i == 0 ? TombEmerald * breath : OpticCyan * (0.75f * breath);
                    for (int y = 2; y < vh - 3; y += 3)
                    {
                        int off = (y / 3) % 2 == 0 ? -2 : 2;
                        c.Rect(vx + off, groundY - vh + y, 2, 1, glow);
                        c.Rect(vx - off, groundY - vh + y + 1, 2, 1, glow * 0.65f);
                    }
                }
                c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
                break;

            case 1: // Melee augments: Forge hearth, anvil & suspended greatsword being tempered
                c.SkyBands(new Color(12, 10, 18), new Color(24, 16, 22), new Color(38, 22, 24), groundY);
                c.PointedArch(cx, groundY, Math.Clamp(w / 6, 16, 36), Math.Clamp(h * 72 / 100, 13, 36), Ink, AtlasChrome.GoldShadow, new Color(36, 18, 16));
                c.Rect(cx - 10, groundY - 5, 20, 5, ForgeEmber * (0.75f * breath));
                // Giant tempered blade silhouette hovering over anvil
                int bH = Math.Clamp(h * 58 / 100, 10, 28);
                c.Rect(cx - 2, groundY - bH - 4, 5, bH, Ink);
                c.Rect(cx - 1, groundY - bH - 3, 3, bH - 2, AtlasChrome.Ivory * 0.9f);
                c.Rect(cx, groundY - bH - 3, 1, bH - 4, LanternWarm * breath);
                c.Rect(cx - 6, groundY - 10, 13, 2, AtlasChrome.GoldBright);
                c.GroundParapet(groundY, GroundInk, ForgeEmber * 0.5f, crenellated: false);
                break;

            case 2: // Implants: Mechanist cog-bench, servo arms & cyan neural core diagram
                c.SkyBands(SkyAbyss, SkyNight, new Color(20, 28, 44), groundY);
                c.CogWheel(cx, groundY - Math.Clamp(h * 38 / 100, 8, 18), Math.Clamp(h * 28 / 100, 6, 14), Ink, MidPlate, AtlasChrome.GoldMid, OpticCyan * breath);
                // Flanking articulated servo-arms from ceiling
                for (int side = -1; side <= 1; side += 2)
                {
                    int sx = cx + side * Math.Clamp(w * 24 / 100, 22, 54);
                    c.Rect(sx, 0, 2, Math.Clamp(h * 44 / 100, 8, 20), MidPlate);
                    c.Rect(side < 0 ? sx : sx - 10, Math.Clamp(h * 44 / 100, 8, 20), 12, 2, MidRim);
                    c.Rect(side < 0 ? sx + 10 : sx - 10, Math.Clamp(h * 44 / 100, 8, 20) + 1, 2, 2, OpticCyan * breath);
                }
                c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
                break;

            case 3: // Psychic circuits: Concentric floating psi rings around a focusing obelisk
                c.SkyBands(new Color(10, 10, 24), new Color(18, 16, 38), new Color(28, 22, 52), groundY);
                int r = Math.Clamp(h * 34 / 100, 7, 17);
                c.AstrolabeRings(cx, groundY - r - 2, r, new Color(74, 48, 112), HiveViolet * breath, OpticCyan * breath, reduced ? 0 : slowTick);
                c.Rect(cx - 2, groundY - r, 5, r, Ink);
                c.Rect(cx - 1, groundY - r + 2, 3, r - 2, AtlasChrome.GoldMid);
                c.GroundParapet(groundY, GroundInk, new Color(62, 42, 92), crenellated: false);
                break;

            case 4: // Awakening: Cathedral nave with golden psychic pulse rings around initiate
                DrawSiteCathedral(in c, breath, slowTick, reduced);
                int pr = Math.Clamp(h * 24 / 100, 6, 13) + (reduced ? 0 : slowTick % 3);
                c.ArchDome(cx, groundY - 4, pr, AtlasChrome.GoldBright * (0.78f * breath), AtlasChrome.GoldMid * 0.12f);
                c.Rect(cx - 1, groundY - 10, 3, 6, Ink);
                c.Rect(cx, groundY - 10, 1, 2, Color.White * breath);
                break;

            case 5: // Titan gantry: Full Colossus assembly bay
                DrawOverviewHangarColossus(in c, accent, breath, slowTick, reduced);
                break;

            case 6: // Titan cockpit: Striding War-Titan on open battlefield firing golden siege beam
                int hor = groundY - Math.Clamp(h / 4, 5, 12);
                c.SkyBands(SkyAbyss, SkyNight, new Color(34, 30, 42), hor);
                c.RidgeSilhouette(hor, Math.Clamp(h / 5, 4, 10), 179, FarSlate, MidPlate, stepped: true);
                int tx = w * 30 / 100;
                int tH = Math.Clamp(h * 76 / 100, 14, 42);
                c.ColossusSilhouette(tx, groundY, tH, Ink, MidPlate, AtlasChrome.GoldBright, LanternWarm * breath, withScaffold: false);
                // Crisp golden siege beam streaking across the horizon to right target ridge
                int beamY = groundY - tH * 56 / 100;
                int beamStart = tx + Math.Clamp(tH / 3, 7, 16);
                c.Rect(beamStart, beamY, Math.Max(10, w - beamStart - 10), 2, LanternWarm * (0.85f * breath));
                c.Rect(beamStart, beamY, Math.Max(10, w - beamStart - 10), 1, Color.White * 0.7f);
                c.Rect(w - 14, beamY - 2, 5, 5, ForgeEmber * breath);
                c.GroundParapet(groundY, GroundInk, MidPlate, crenellated: false);
                break;

            default: // Legion oaths: Colonnade Hall of Oaths hung with heraldic banners
                c.SkyBands(SkyAbyss, new Color(15, 20, 34), new Color(24, 30, 48), groundY);
                c.PointedArch(cx, groundY, Math.Clamp(w / 7, 14, 30), Math.Clamp(h * 72 / 100, 13, 36), Ink, AtlasChrome.GoldMid, new Color(18, 24, 40));
                for (int i = -2; i <= 2; i++)
                {
                    if (i == 0) continue;
                    int bx = cx + i * Math.Clamp(w * 16 / 100, 16, 38);
                    Color col = (i & 1) == 0 ? AtlasChrome.Crimson : new Color(56, 110, 178);
                    c.BannerStandard(bx, groundY - 2, Math.Clamp(h * 56 / 100, 10, 26), AtlasChrome.GoldMid, Color.Lerp(col, Ink, 0.5f), col, AtlasChrome.GoldBright, AtlasChrome.GoldBright);
                }
                // Central illuminated oath pedestal
                c.Rect(cx - 5, groundY - 6, 10, 6, MidPlate);
                c.Rect(cx - 6, groundY - 7, 12, 1, AtlasChrome.GoldBright);
                c.BrazierFlame(cx, groundY - 7, AtlasChrome.GoldMid, ForgeEmber, LanternWarm * breath, reduced ? 0 : slowTick);
                c.GroundParapet(groundY, GroundInk, AtlasChrome.GoldShadow, crenellated: false);
                break;
        }
    }

    // =========================================================================
    // TAB 5: ENDGAME / BOSSES (4 Champion Arenas + 4 Avatar Realms)
    // =========================================================================

    private static void DrawEndgame(in Canvas c, int index, Color accent, float breath, int slowTick, bool reduced)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 7);
        int horizonY = groundY - Math.Clamp(h / 4, 5, 13);
        int cx = w / 2;

        switch (index)
        {
            case 0: // Blood on the bridge: Molten bridge, twin coolant valve towers, armored warlord
                c.SkyBands(new Color(16, 9, 14), new Color(30, 14, 18), new Color(52, 22, 20), horizonY);
                c.Rect(0, groundY - 2, w, 2, MidRim);
                c.Rect(0, groundY, w, h - groundY, ForgeEmber * 0.5f);
                c.Rect(0, groundY + 1, w, 1, LanternWarm * (0.75f * breath));
                for (int side = -1; side <= 1; side += 2)
                {
                    int vx = cx + side * Math.Clamp(w * 28 / 100, 24, 62);
                    int vh = Math.Clamp(h * 58 / 100, 11, 28);
                    c.Rect(vx - 5, groundY - vh, 10, vh, Ink);
                    c.Rect(vx - 4, groundY - vh + 1, 8, vh - 1, new Color(46, 26, 28));
                    c.Rect(vx - 2, groundY - vh + 3, 4, 3, OpticCyan * breath); // Coolant valve glow
                }
                // Central bridge warlord silhouette with raised cleaver
                c.Rect(cx - 4, groundY - 12, 8, 10, Ink);
                c.Rect(cx - 2, groundY - 11, 4, 2, RiftCrimson * breath);
                c.Rect(cx + 4, groundY - 18, 2, 12, ForgeEmber * breath);
                break;

            case 1: // Wells of rot: Sunken toxic wells, corroded aqueduct arches, plague mist
                c.SkyBands(new Color(10, 14, 13), new Color(18, 26, 20), new Color(28, 38, 26), horizonY);
                for (int ax = w * 14 / 100; ax <= w * 86 / 100; ax += Math.Clamp(w / 4, 24, 58))
                    c.PointedArch(ax, groundY, 9, Math.Clamp(h * 54 / 100, 10, 26), Ink, new Color(52, 64, 44), new Color(16, 24, 18));
                c.Rect(w * 22 / 100, groundY - 2, w * 56 / 100, 3, RotLime * (0.7f * breath));
                c.BrazierFlame(cx, groundY - 2, new Color(42, 54, 36), RotLime * 0.7f, RotLime * breath, reduced ? 0 : slowTick);
                c.GroundParapet(groundY, GroundInk, new Color(48, 62, 40), crenellated: false);
                break;

            case 2: // Echo sanctuary: Pillared amphitheater & concentric harmonic wave arcs
                c.SkyBands(new Color(12, 10, 24), new Color(22, 16, 40), new Color(36, 24, 58), horizonY);
                for (int r = 10; r <= Math.Clamp(h * 66 / 100, 14, 34); r += 7)
                    c.ArchDome(cx, groundY, r, HiveViolet * (0.55f * breath), Color.Transparent);
                for (int side = -1; side <= 1; side += 2)
                {
                    int px = cx + side * Math.Clamp(w * 30 / 100, 26, 66);
                    c.GothicSpire(px, groundY, 4, Math.Clamp(h * 64 / 100, 12, 32), Ink, new Color(38, 28, 56), AtlasChrome.GoldMid, HiveViolet);
                }
                c.Rect(cx - 8, groundY - 4, 16, 4, AtlasChrome.GoldShadow);
                c.Rect(cx - 2, groundY - 10, 4, 6, Ink);
                c.Rect(cx - 1, groundY - 9, 2, 2, Color.White * breath);
                c.GroundParapet(groundY, GroundInk, new Color(68, 48, 96), crenellated: false);
                break;

            case 3: // Throne of return: Stepped obsidian sovereign throne & twin revival gates
                DrawSiteSepulchre(in c, breath, slowTick, reduced);
                c.Rect(cx - 7, groundY - 7, 14, 7, Ink);
                c.Rect(cx - 5, groundY - 10, 10, 4, new Color(28, 46, 48));
                c.Rect(cx - 2, groundY - 9, 4, 2, TombEmerald * breath);
                break;

            case 4: // Brass crucible (Full-width Realm): Sky-forge anvil & descending burning sword over gunline
                c.SkyBands(new Color(18, 9, 13), new Color(36, 16, 18), new Color(62, 28, 20), horizonY);
                c.RidgeSilhouette(horizonY, Math.Clamp(h / 4, 5, 11), 211, new Color(28, 14, 16), new Color(76, 36, 26), stepped: true);
                // Colossal descending greatsword from stormy brass sky
                int swH = Math.Clamp(h * 78 / 100, 15, 42);
                c.Rect(cx - 4, 2, 9, swH, Ink);
                c.Rect(cx - 2, 3, 5, swH - 3, AtlasChrome.GoldMid);
                c.Rect(cx, 3, 1, swH - 5, Color.Lerp(LanternWarm, Color.White, 0.3f) * breath);
                c.Rect(cx - 14, 2 + swH / 4, 29, 3, Ink);
                c.Rect(cx - 13, 3 + swH / 4, 27, 1, AtlasChrome.GoldBright);
                // Gunline parapet below firing converging brass-amber traces
                for (int side = -1; side <= 1; side += 2)
                {
                    int gx = cx + side * Math.Clamp(w * 30 / 100, 26, 68);
                    c.Rect(gx - 5, groundY - 5, 10, 5, Ink);
                    c.Rect(gx - 4, groundY - 4, 8, 3, MidPlate);
                    c.Rect(gx - side * 4, groundY - 7, 2, 2, LanternWarm * breath);
                }
                c.GroundParapet(groundY, GroundInk, ForgeEmber * 0.6f, crenellated: true);
                break;

            case 5: // Rot orchard (Full-width Realm): Giant gnarled cathedral-tree & hanging heart-pods
                c.SkyBands(new Color(10, 15, 13), new Color(19, 28, 21), new Color(30, 44, 28), horizonY);
                c.GnarledTree(cx, groundY, Math.Clamp(w * 54 / 100, 48, 128), Math.Clamp(h * 84 / 100, 16, 46),
                    Ink, new Color(28, 42, 28), RotLime * breath);
                // Cleansing beacon clearing at base
                c.ArchDome(w * 20 / 100, groundY, Math.Clamp(h / 5, 5, 11), LanternWarm * (0.75f * breath), LanternWarm * 0.14f);
                c.EggSac(w * 80 / 100, groundY, Math.Clamp(h / 8, 4, 7), Ink, new Color(42, 58, 34), RotLime * breath, ripe: true);
                c.GroundParapet(groundY, GroundInk, new Color(46, 68, 38), crenellated: false);
                break;

            case 6: // Shattered astrolabe (Full-width Realm): Giant brass celestial rings & prism mirrors
                c.SkyBands(new Color(7, 12, 26), new Color(12, 22, 44), new Color(20, 36, 66), groundY);
                c.StarField(groundY - 4, 251, new Color(156, 206, 246, 165), OpticCyan * 0.85f, 12);
                int ar = Math.Clamp(h * 40 / 100, 8, 22);
                c.AstrolabeRings(cx, h / 2, ar, AtlasChrome.GoldShadow, AtlasChrome.GoldBright, OpticCyan * breath, reduced ? 0 : slowTick);
                // Flanking floating diamond prism mirrors & crisp refracted beam
                for (int side = -1; side <= 1; side += 2)
                {
                    int mx = cx + side * Math.Clamp(w * 28 / 100, 26, 68);
                    int my = h / 2 + side * 3;
                    c.Diamond(mx, my, 4, Ink, OpticCyan * breath);
                    int bx0 = side < 0 ? mx + 5 : cx + ar + 2;
                    int bx1 = side < 0 ? cx - ar - 2 : mx - 5;
                    if (bx1 > bx0)
                        c.Rect(bx0, h / 2, bx1 - bx0, 1, OpticCyan * (0.55f * breath));
                }
                c.GroundParapet(groundY, GroundInk, AtlasChrome.GoldShadow, crenellated: false);
                break;

            default: // Violet cathedral (Full-width Realm): Soaring twin spires, 3 seals & silence beacons
                c.SkyBands(new Color(13, 9, 24), new Color(24, 15, 42), new Color(40, 22, 62), horizonY);
                int spH = Math.Clamp(h * 84 / 100, 16, 46);
                int off = Math.Clamp(w * 18 / 100, 18, 46);
                c.GothicSpire(cx - off, groundY, 7, spH, Ink, new Color(38, 24, 58), new Color(96, 66, 134), HiveViolet * breath);
                c.GothicSpire(cx + off, groundY, 7, spH, Ink, new Color(38, 24, 58), new Color(96, 66, 134), HiveViolet * breath);
                c.PointedArch(cx, groundY, off - 4, Math.Clamp(h * 66 / 100, 12, 34), Ink, AtlasChrome.GoldMid, new Color(22, 14, 38));
                c.RoseWindow(cx, groundY - Math.Clamp(h * 46 / 100, 9, 22), Math.Clamp(h / 7, 4, 8), AtlasChrome.GoldBright, HiveViolet * breath, Color.White * 0.92f);
                // Three resonant seal-pips & flanking silence-beacon pillars
                for (int i = -1; i <= 1; i++)
                    c.Diamond(cx + i * 9, groundY - Math.Clamp(h * 18 / 100, 4, 9), 2, Ink, Color.Lerp(HiveViolet, AtlasChrome.GoldBright, 0.4f) * breath);
                for (int side = -1; side <= 1; side += 2)
                {
                    int bx = cx + side * Math.Clamp(w * 36 / 100, 32, 84);
                    c.Rect(bx - 2, groundY - 9, 4, 9, Ink);
                    c.Rect(bx - 1, groundY - 8, 2, 7, OpticCyan * (0.75f * breath));
                }
                c.GroundParapet(groundY, GroundInk, new Color(78, 50, 112), crenellated: false);
                break;
        }
    }

    // =========================================================================
    // TAB 6: ARSENAL / WEAPON COMPENDIUM (Restrained Forged Vault Plinth)
    // =========================================================================

    private static void DrawArmory(in Canvas c, int index, Color accent, bool completed, float breath)
    {
        int w = c.W;
        int h = c.H;
        int groundY = h - Math.Clamp(h / 6, 3, 6);
        int cx = w / 2;
        Color hi = completed ? AtlasChrome.Emerald : AtlasChrome.ReadableAccent(accent);

        c.SkyBands(SkyAbyss, SkyNight, new Color(20, 26, 44), groundY);

        // Symmetrical vaulted Imperial armory gallery bays
        int archW = Math.Clamp(w * 16 / 100, 16, 38);
        c.PointedArch(cx, groundY, archW, Math.Clamp(h * 74 / 100, 13, 34), Ink, AtlasChrome.GoldMid, new Color(15, 20, 34));
        c.PointedArch(cx - archW * 2 - 4, groundY, archW - 4, Math.Clamp(h * 58 / 100, 10, 26), Ink, AtlasChrome.GoldShadow, new Color(12, 16, 28));
        c.PointedArch(cx + archW * 2 + 4, groundY, archW - 4, Math.Clamp(h * 58 / 100, 10, 26), Ink, AtlasChrome.GoldShadow, new Color(12, 16, 28));

        // Category-specific subtle iconic motif inside the central vault arch
        int midY = groundY - Math.Clamp(h * 38 / 100, 7, 16);
        if (index < 34) // Faction trial reliquary
        {
            c.Diamond(cx, midY, Math.Clamp(h / 9, 3, 6), Ink, hi * breath);
            c.Rect(cx - 10, midY, 6, 1, AtlasChrome.GoldMid);
            c.Rect(cx + 5, midY, 6, 1, AtlasChrome.GoldMid);
        }
        else if (index < 46) // Melee: upright forged blade over anvil
        {
            c.Rect(cx - 1, midY - 6, 3, 12, AtlasChrome.Ivory * 0.85f);
            c.Rect(cx - 5, midY + 2, 11, 2, AtlasChrome.GoldBright);
            c.Rect(cx, midY - 5, 1, 7, hi * breath);
        }
        else if (index < 58) // Ranged: ballistics rangefinder & horizon sightline
        {
            c.Rect(cx - 14, midY, 29, 1, hi * 0.65f);
            c.Rect(cx, midY - 5, 1, 11, hi * 0.65f);
            c.Diamond(cx, midY, 3, Ink, AtlasChrome.GoldBright * breath);
        }
        else if (index < 70) // Psy: concentric ward diamond
        {
            c.AstrolabeRings(cx, midY, Math.Clamp(h / 5, 5, 10), AtlasChrome.GoldShadow, hi * breath, OpticCyan * breath, 0);
        }
        else if (index < 82) // Summon: twin muster banners
        {
            c.BannerStandard(cx - 7, groundY - 2, Math.Clamp(h * 52 / 100, 9, 22), AtlasChrome.GoldMid, MidDark, hi, AtlasChrome.GoldBright, AtlasChrome.GoldBright);
            c.BannerStandard(cx + 7, groundY - 2, Math.Clamp(h * 52 / 100, 9, 22), AtlasChrome.GoldMid, MidDark, hi, AtlasChrome.GoldBright, AtlasChrome.GoldBright);
        }
        else // Heavy / Veteran ordnance: armored gantry cradle
        {
            c.CogWheel(cx, midY, Math.Clamp(h / 6, 4, 9), Ink, MidPlate, AtlasChrome.GoldMid, hi * breath);
        }

        // Flanking sanctuary brazier sconces
        c.BrazierFlame(cx - archW - 4, groundY - 2, AtlasChrome.GoldShadow, ForgeEmber, LanternWarm * breath, 0);
        c.BrazierFlame(cx + archW + 4, groundY - 2, AtlasChrome.GoldShadow, ForgeEmber, LanternWarm * breath, 1);

        c.GroundParapet(groundY, GroundInk, AtlasChrome.GoldShadow, crenellated: false);
    }

    // =========================================================================
    // SHARED HELPER FOR CONVOY TANK SILHOUETTE
    // =========================================================================

    private static void DrawArmoredTank(in Canvas c, int x, int baseY, int len, Color hull, Color trim, Color lamp)
    {
        c.Rect(x, baseY - 5, len, 5, Ink);
        c.Rect(x + 1, baseY - 4, len - 2, 3, hull);
        c.Rect(x + 3, baseY - 8, len - 7, 3, Ink);
        c.Rect(x + 4, baseY - 7, len - 9, 2, trim * 0.85f);
        // Forward cannon barrel & headlamp
        c.Rect(x + len - 3, baseY - 7, 6, 1, MidRim);
        c.Rect(x + len - 2, baseY - 4, 2, 1, lamp);
    }

    // =========================================================================
    // SOFTWARE-CLIPPED 2PX-GRID PIXEL CANVAS (ZERO ALLOCATIONS, ZERO STATE SWITCHES)
    // =========================================================================

    private readonly ref struct Canvas
    {
        private readonly SpriteBatch _sb;
        private readonly Texture2D _px;
        private readonly Rectangle _clip;
        public readonly int W;
        public readonly int H;

        public Canvas(SpriteBatch sb, Texture2D px, Rectangle clip)
        {
            _sb = sb;
            _px = px;
            _clip = clip;
            W = clip.Width / 2;
            H = clip.Height / 2;
        }

        public Canvas SubCanvas(int lx, int ly, int lw, int lh)
        {
            int sx = Math.Max(_clip.X, _clip.X + lx * 2);
            int sy = Math.Max(_clip.Y, _clip.Y + ly * 2);
            int sr = Math.Min(_clip.Right, _clip.X + (lx + lw) * 2);
            int sb = Math.Min(_clip.Bottom, _clip.Y + (ly + lh) * 2);
            int sw = Math.Max(0, (sr - sx) & ~1);
            int sh = Math.Max(0, (sb - sy) & ~1);
            return new Canvas(_sb, _px, new Rectangle(sx, sy, sw, sh));
        }

        /// <summary>
        /// Draws a logical 2px-grid rectangle, strictly clipped to <see cref="_clip"/>.
        /// </summary>
        public void Rect(int lx, int ly, int lw, int lh, Color c)
        {
            if (lw <= 0 || lh <= 0 || c.A == 0 || _clip.Width <= 0 || _clip.Height <= 0)
                return;

            int x0 = _clip.X + lx * 2;
            int y0 = _clip.Y + ly * 2;
            int x1 = x0 + lw * 2;
            int y1 = y0 + lh * 2;

            if (x0 < _clip.X) x0 = _clip.X;
            if (y0 < _clip.Y) y0 = _clip.Y;
            if (x1 > _clip.Right) x1 = _clip.Right;
            if (y1 > _clip.Bottom) y1 = _clip.Bottom;

            int rw = x1 - x0;
            int rh = y1 - y0;
            if (rw > 0 && rh > 0)
                _sb.Draw(_px, new Rectangle(x0, y0, rw, rh), c);
        }

        public void SkyBands(Color top, Color mid, Color low, int horizonY)
        {
            int h1 = Math.Max(1, horizonY * 40 / 100);
            int h2 = Math.Max(h1 + 1, horizonY * 74 / 100);
            Rect(0, 0, W, h1, top);
            Rect(0, h1, W, h2 - h1, mid);
            Rect(0, h2, W, H - h2, low);
        }

        public void StarField(int maxY, int seed, Color dim, Color bright, int count)
        {
            if (maxY < 2 || W < 16) return;
            uint state = (uint)(seed * 747796405 + 2891336453);
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                int sx = (int)(state % (uint)(W - 6)) + 3;
                state = state * 1664525u + 1013904223u;
                int sy = (int)(state % (uint)Math.Max(2, maxY - 1)) + 1;
                Rect(sx, sy, 1, 1, (i % 3 == 0) ? bright : dim);
            }
        }

        public void RidgeSilhouette(int baseY, int maxH, int seed, Color fill, Color rim, bool stepped)
        {
            if (W < 8 || maxH < 2) return;
            int segW = Math.Clamp(W / 14, 8, 20);
            uint state = (uint)(seed * 2654435761u);
            for (int x = 0; x < W; x += segW)
            {
                state = state * 1664525u + 1013904223u;
                int rh = 2 + (int)(state % (uint)Math.Max(2, maxH));
                int w = Math.Min(segW + 1, W - x);
                Rect(x, baseY - rh, w, H - (baseY - rh), fill);
                Rect(x, baseY - rh, w, 1, rim * 0.65f);
                if (stepped && rh >= 4 && w >= 8)
                    Rect(x + 2, baseY - rh - 2, w - 4, 2, fill);
            }
        }

        public void StepTriangle(int cx, int baseY, int halfW, int height, Color fill, Color? rim)
        {
            if (halfW <= 0 || height == 0) return;
            int steps = Math.Abs(height);
            int dir = height > 0 ? -1 : 1;
            for (int i = 0; i < steps; i++)
            {
                int hw = halfW * (steps - i) / steps;
                if (hw < 1) hw = 1;
                int y = baseY + dir * (i + 1);
                Rect(cx - hw, y, hw * 2, 1, fill);
                if (rim.HasValue && i < steps - 1)
                    Rect(cx - hw, y, 1, 1, rim.Value);
            }
        }

        public void GothicSpire(int cx, int baseY, int halfW, int height, Color shadow, Color mid, Color rim, Color? slit)
        {
            int bodyH = Math.Max(4, height * 62 / 100);
            int roofH = Math.Max(3, height - bodyH);
            int top = baseY - bodyH;

            Rect(cx - halfW - 1, top - 1, halfW * 2 + 2, bodyH + 1, Ink);
            Rect(cx - halfW, top, halfW * 2, bodyH, shadow);
            Rect(cx - halfW, top, Math.Max(1, halfW - 1), bodyH, mid);
            Rect(cx - halfW, top, 1, bodyH, rim);

            StepTriangle(cx, top, halfW + 1, roofH, Ink, null);
            StepTriangle(cx, top, halfW, Math.Max(2, roofH - 1), mid, rim);
            Rect(cx, top - roofH - 2, 1, 2, rim);

            if (slit.HasValue && bodyH >= 6)
            {
                int sy = top + Math.Max(2, bodyH / 4);
                int sh = Math.Clamp(bodyH / 3, 2, 6);
                Rect(cx - 1, sy, 2, sh, Ink);
                Rect(cx, sy + 1, 1, Math.Max(1, sh - 2), slit.Value);
            }
        }

        public void PointedArch(int cx, int baseY, int halfW, int height, Color frame, Color rim, Color inside)
        {
            if (halfW < 2 || height < 4) return;
            int top = baseY - height;
            int curve = Math.Clamp(halfW, 2, Math.Max(2, height / 2));

            // Stepped pointed outer & inner arch
            Rect(cx - halfW - 1, top + curve, halfW * 2 + 2, Math.Max(1, height - curve), frame);
            Rect(cx - halfW, top + curve, halfW * 2, Math.Max(1, height - curve), inside);

            for (int i = 0; i < curve; i++)
            {
                int inset = (i * halfW) / Math.Max(1, curve);
                int rw = Math.Max(1, halfW - inset);
                int y = top + curve - 1 - i;
                Rect(cx - rw - 1, y, rw * 2 + 2, 1, frame);
                if (rw > 1)
                    Rect(cx - rw + 1, y, Math.Max(1, rw * 2 - 2), 1, inside);
                Rect(cx - rw, y, 1, 1, rim);
                Rect(cx + rw - 1, y, 1, 1, rim * 0.75f);
            }
            Rect(cx - halfW, top + curve, 1, Math.Max(1, height - curve), rim);
            Rect(cx + halfW - 1, top + curve, 1, Math.Max(1, height - curve), rim * 0.75f);
        }

        public void FactoryBlock(int x, int baseY, int w, int h, Color shadow, Color mid, Color rim, Color? win, int chimneys)
        {
            int top = baseY - h;
            Rect(x - 1, top - 1, w + 2, h + 1, Ink);
            Rect(x, top, w, h, shadow);
            Rect(x, top, w, 2, mid);
            Rect(x, top, w, 1, rim);

            // Sawtooth industrial roof ridges
            int toothW = Math.Clamp(w / 3, 6, 14);
            for (int tx = x; tx + toothW <= x + w; tx += toothW)
            {
                Rect(tx, top - 2, toothW - 2, 2, mid);
                Rect(tx, top - 3, Math.Max(2, toothW - 5), 1, rim);
            }

            // Chimneys
            if (chimneys >= 1)
            {
                Rect(x + 4, top - 6, 3, 6, Ink);
                Rect(x + 5, top - 6, 1, 6, rim);
            }
            if (chimneys >= 2 && w >= 18)
            {
                Rect(x + w - 8, top - 8, 3, 8, Ink);
                Rect(x + w - 7, top - 8, 1, 8, rim);
            }

            // Lit vertical manufactory slit windows
            if (win.HasValue && h >= 7)
            {
                int wy = top + Math.Max(3, h / 3);
                int wh = Math.Clamp(h / 4, 2, 4);
                for (int wx = x + 3; wx < x + w - 4; wx += 6)
                {
                    Rect(wx, wy, 2, wh, win.Value);
                }
            }
        }

        public void SmokestackPlume(int x, int topY, int drift, Color c)
        {
            int d1 = drift % 3;
            int d2 = (drift + 1) % 4;
            Rect(x + d1 / 2, topY - 2, 2, 2, c);
            Rect(x + 2 + d2 / 2, topY - 4, 3, 2, c * 0.72f);
            Rect(x + 5 + d2, topY - 6, 3, 1, c * 0.45f);
        }

        public void CogWheel(int cx, int cy, int r, Color dark, Color mid, Color rim, Color? core)
        {
            if (r < 3) return;
            // 8 cardinal & diagonal teeth
            int tooth = Math.Max(1, r / 3);
            Rect(cx - tooth, cy - r - 1, tooth * 2, (r + 1) * 2, dark);
            Rect(cx - r - 1, cy - tooth, (r + 1) * 2, tooth * 2, dark);
            int d = r * 7 / 10;
            Rect(cx - d - 1, cy - d - 1, 3, 3, mid);
            Rect(cx + d - 1, cy - d - 1, 3, 3, mid);
            Rect(cx - d - 1, cy + d - 1, 3, 3, mid);
            Rect(cx + d - 1, cy + d - 1, 3, 3, mid);

            // Octagonal gear body
            Rect(cx - r + 1, cy - r + 1, (r - 1) * 2, (r - 1) * 2, mid);
            Rect(cx - r + 2, cy - r, (r - 2) * 2, r * 2, mid);
            Rect(cx - r, cy - r + 2, r * 2, (r - 2) * 2, mid);
            Rect(cx - r + 2, cy - r, (r - 2) * 2, 1, rim);

            // Hollow hub
            int hole = Math.Max(1, r / 2);
            Rect(cx - hole, cy - hole, hole * 2, hole * 2, Ink);
            if (core.HasValue)
                Rect(cx - Math.Max(1, hole / 2), cy - Math.Max(1, hole / 2), Math.Max(2, hole), Math.Max(2, hole), core.Value);
        }

        public void WarCruiser(int x, int y, int len, Color hull, Color rim, Color engine)
        {
            if (len < 6) return;
            Rect(x, y, len, 2, hull);
            Rect(x + 2, y - 1, Math.Max(2, len - 5), 1, rim);
            // Armored prow ram & gothic bridge spire
            Rect(x + len - 3, y, 4, 1, rim);
            Rect(x + len / 3, y - 3, 3, 2, hull);
            Rect(x + len / 3 + 1, y - 2, 1, 1, engine);
            // Rear thruster glow
            Rect(x - 1, y, 1, 2, engine);
        }

        public void StaringEye(int cx, int cy, int rx, int ry, Color crown, Color sclera, Color iris, Color pupil, Color glint)
        {
            // Tall vertical obsidian crown & lower lash spikes making the eye tower ominously
            int spikeH = Math.Clamp(ry + 3, 5, 11);
            Rect(cx, cy - ry - spikeH, 1, spikeH, crown);
            Rect(cx - 4, cy - ry - spikeH * 65 / 100, 1, spikeH * 65 / 100, crown * 0.72f);
            Rect(cx + 4, cy - ry - spikeH * 65 / 100, 1, spikeH * 65 / 100, crown * 0.72f);
            Rect(cx, cy + ry + 1, 1, Math.Max(3, spikeH / 2), crown * 0.65f);

            // Almond / mandorla silhouette (horizontal ellipse spans)
            for (int dy = -ry; dy <= ry; dy++)
            {
                float t = 1f - (dy * dy) / (float)Math.Max(1, (ry + 1) * (ry + 1));
                int span = (int)MathF.Round(rx * MathF.Sqrt(Math.Max(0f, t)));
                if (span < 1) continue;
                Rect(cx - span - 1, cy + dy, (span + 1) * 2 + 1, 1, Ink);
                if (span > 1)
                    Rect(cx - span + 1, cy + dy, span * 2 - 1, 1, sclera);
            }
            // Gold lid rim
            Rect(cx - rx / 2, cy - ry, rx + 1, 1, crown);

            // Layered 3-value iris disc (outer rim -> mid iris -> pale inner ring)
            int ir = Math.Max(2, ry - 1);
            Color irisOuter = Color.Lerp(iris, sclera, 0.45f);
            Color irisInner = Color.Lerp(iris, glint, 0.35f);
            for (int dy = -ir; dy <= ir; dy++)
            {
                int span = Math.Max(1, ir - Math.Abs(dy) / 2);
                Rect(cx - span, cy + dy, span * 2 + 1, 1, irisOuter);
                if (span > 1)
                    Rect(cx - span + 1, cy + dy, span * 2 - 1, 1, iris);
                if (span > 3 && Math.Abs(dy) <= ir / 2)
                    Rect(cx - span + 3, cy + dy, span * 2 - 5, 1, irisInner);
            }
            // Razor vertical slit pupil + tiny catchlight
            Rect(cx, cy - ir + 1, 1, Math.Max(2, ir * 2 - 1), pupil);
            Rect(cx - 2, cy - Math.Max(1, ir / 2), 1, 1, glint);
        }

        public void ColossusSilhouette(
            int cx, int footY, int h, Color ink, Color plate, Color trim, Color visor, bool withScaffold)
        {
            int top = footY - h;
            int shoulderW = Math.Clamp(h * 34 / 100, 8, 16);
            int legH = Math.Clamp(h * 36 / 100, 5, 16);
            int torsoH = Math.Clamp(h * 42 / 100, 6, 18);
            int shoulderY = footY - legH - torsoH;

            // Flanking Steel Scaffolding Towers + overhead hoist chains (drawn behind shoulders/arms)
            if (withScaffold)
            {
                int scafX = shoulderW + 5;
                int turTop = shoulderY - Math.Clamp(h * 18 / 100, 3, 8);
                if (turTop > 5)
                {
                    Rect(cx - shoulderW + 2, 5, 1, turTop - 5, AtlasChrome.GoldShadow * 0.85f);
                    Rect(cx + shoulderW - 3, 5, 1, turTop - 5, AtlasChrome.GoldShadow * 0.85f);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    int sx = cx + side * scafX;
                    Rect(sx - 2, top + 2, 1, h - 2, MidRim * 0.8f);
                    Rect(sx + 2, top + 2, 1, h - 2, MidDark);
                    for (int sy = top + 6; sy < footY - 2; sy += 6)
                    {
                        int bx0 = side < 0 ? sx - 2 : cx + shoulderW - 1;
                        int bx1 = side < 0 ? cx - shoulderW + 1 : sx + 3;
                        Rect(bx0, sy, Math.Max(2, bx1 - bx0), 1, MidRim * 0.72f);
                    }
                }
            }

            // Heavy Armored Legs & Greaves
            int legW = Math.Max(3, shoulderW * 38 / 100);
            int legGap = Math.Max(2, shoulderW / 4);
            Rect(cx - legGap - legW - 1, footY - legH, legW + 2, legH, ink);
            Rect(cx - legGap - legW, footY - legH + 1, legW, legH - 1, plate);
            Rect(cx + legGap - 1, footY - legH, legW + 2, legH, ink);
            Rect(cx + legGap, footY - legH + 1, legW, legH - 1, plate);
            // Knee guards
            Rect(cx - legGap - legW, footY - legH / 2, legW, 2, trim * 0.85f);
            Rect(cx + legGap, footY - legH / 2, legW, 2, trim * 0.85f);

            // Massive Torso Carapace & Slung Heavy Ordnance Arms
            Rect(cx - shoulderW - 1, shoulderY - 1, shoulderW * 2 + 2, torsoH + 2, ink);
            Rect(cx - shoulderW, shoulderY, shoulderW * 2, torsoH, plate);
            Rect(cx - shoulderW + 2, shoulderY + 2, shoulderW * 2 - 4, torsoH - 3, MidDark);
            Rect(cx - shoulderW, shoulderY, shoulderW * 2, 1, trim);

            // Twin Slung Weapon Pods flanking legs
            int armW = Math.Max(3, shoulderW / 3);
            int armH = Math.Clamp(torsoH + legH / 3, 7, 20);
            Rect(cx - shoulderW - armW, shoulderY + 2, armW, armH, ink);
            Rect(cx - shoulderW - armW + 1, shoulderY + 3, Math.Max(1, armW - 2), armH - 3, MidRim * 0.85f);
            Rect(cx + shoulderW, shoulderY + 2, armW, armH, ink);
            Rect(cx + shoulderW + 1, shoulderY + 3, Math.Max(1, armW - 2), armH - 3, MidRim * 0.85f);

            // Cathedral-Bastion Shoulder Turrets crowning top left & right
            int turH = Math.Clamp(h * 18 / 100, 3, 8);
            int turW = Math.Max(4, shoulderW * 55 / 100);
            Rect(cx - shoulderW, shoulderY - turH, turW, turH, ink);
            Rect(cx - shoulderW + 1, shoulderY - turH + 1, turW - 2, turH - 1, plate);
            Rect(cx - shoulderW + 1, shoulderY - turH - 1, 2, 1, trim);
            Rect(cx + shoulderW - turW, shoulderY - turH, turW, turH, ink);
            Rect(cx + shoulderW - turW + 1, shoulderY - turH + 1, turW - 2, turH - 1, plate);
            Rect(cx + shoulderW - 3, shoulderY - turH - 1, 2, 1, trim);

            // Armored Head Cowl + Glowing Furnace Visor Slit
            int headW = Math.Max(6, shoulderW * 58 / 100);
            int headH = Math.Clamp(torsoH * 42 / 100, 4, 8);
            int headY = shoulderY + 1;
            Rect(cx - headW / 2 - 1, headY - 2, headW + 2, headH + 2, ink);
            Rect(cx - headW / 2, headY - 1, headW, headH, trim * 0.9f);
            Rect(cx - headW / 2 + 1, headY + 1, headW - 2, Math.Max(2, headH - 3), ink);
            Rect(cx - Math.Max(2, headW / 3), headY + 2, Math.Max(4, headW * 2 / 3), 2, visor);
            Rect(cx - 1, headY + 2, 2, 1, Color.White * 0.85f);

            // Chest Reactor Core Grille
            int coreY = shoulderY + torsoH * 56 / 100;
            Rect(cx - 3, coreY, 6, 3, ink);
            Rect(cx - 2, coreY + 1, 4, 1, visor * 0.9f);
        }

        public void BrazierFlame(int cx, int baseY, Color bowl, Color flame, Color core, int animStep)
        {
            Rect(cx - 3, baseY - 2, 6, 2, Ink);
            Rect(cx - 2, baseY - 2, 4, 1, bowl);
            int sway = (animStep % 3) - 1;
            Rect(cx - 2, baseY - 4, 4, 2, flame);
            Rect(cx - 1 + (sway > 0 ? 1 : 0), baseY - 6, 2, 2, core);
            Rect(cx + sway, baseY - 7, 1, 1, core * 0.8f);
        }

        public void HangingBell(int cx, int topY, int w, int h, Color dark, Color rim)
        {
            Rect(cx, topY, 1, 2, rim);
            Rect(cx - w / 3, topY + 2, Math.Max(2, w * 2 / 3), Math.Max(2, h - 4), dark);
            Rect(cx - w / 2, topY + h - 2, w, 2, dark);
            Rect(cx - w / 2, topY + h - 2, w, 1, rim);
            Rect(cx, topY + h, 1, 1, rim);
        }

        public void RoseWindow(int cx, int cy, int r, Color frame, Color glow, Color core)
        {
            if (r < 2) return;
            for (int dy = -r; dy <= r; dy++)
            {
                int span = (int)MathF.Round(MathF.Sqrt(Math.Max(0, r * r - dy * dy)));
                Rect(cx - span - 1, cy + dy, (span + 1) * 2 + 1, 1, Ink);
                if (span > 0)
                    Rect(cx - span, cy + dy, span * 2 + 1, 1, frame * 0.85f);
                if (span > 1)
                    Rect(cx - span + 1, cy + dy, span * 2 - 1, 1, glow);
            }
            // Gothic stone tracery cross inside rose window
            Rect(cx, cy - r + 1, 1, r * 2 - 1, Ink * 0.85f);
            Rect(cx - r + 1, cy, r * 2 - 1, 1, Ink * 0.85f);
            Rect(cx - 1, cy - 1, 3, 3, core);
        }

        public void EggSac(int cx, int baseY, int r, Color dark, Color body, Color glow, bool ripe)
        {
            int h = Math.Max(4, r + 2);
            Rect(cx - r - 1, baseY - h + 1, r * 2 + 2, h - 1, dark);
            Rect(cx - r + 1, baseY - h, r * 2 - 2, h, body);
            Rect(cx - r, baseY - h + 2, r * 2, h - 2, body);
            if (ripe)
            {
                Rect(cx - Math.Max(1, r / 2), baseY - h + 2, Math.Max(2, r), Math.Max(2, h - 4), glow);
                Rect(cx - 1, baseY - h + 3, 2, 1, Color.White * 0.85f);
            }
            else
            {
                Rect(cx - 1, baseY - h + 2, 2, 2, glow);
            }
        }

        public void FoldingPortal(int cx, int cy, int r, Color obsidian, Color glow, Color core)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int span = r - Math.Abs(dy);
                Rect(cx - span - 1, cy + dy, (span + 1) * 2 + 1, 1, obsidian);
                if (span >= 1)
                    Rect(cx - span, cy + dy, span * 2 + 1, 1, glow * 0.85f);
                if (span >= 2)
                    Rect(cx - span + 1, cy + dy, span * 2 - 1, 1, new Color(12, 32, 32));
            }
            // Inner glowing energy ribs
            Rect(cx, cy - r + 2, 1, Math.Max(2, r * 2 - 3), glow);
            Rect(cx - Math.Max(1, r / 2), cy, Math.Max(3, r), 1, glow);
            Rect(cx - 1, cy - 1, 3, 3, core);
        }

        public void SteppedZiggurat(int cx, int baseY, int halfW, int h, Color dark, Color mid, Color rune)
        {
            int tiers = 3;
            int tierH = Math.Max(2, h / tiers);
            for (int t = 0; t < tiers; t++)
            {
                int hw = Math.Max(2, halfW * (tiers - t) / tiers);
                int y = baseY - (t + 1) * tierH;
                Rect(cx - hw - 1, y - 1, hw * 2 + 2, tierH + 1, dark);
                Rect(cx - hw, y, hw * 2, tierH, mid);
                Rect(cx - hw, y, hw * 2, 1, rune * 0.4f);
            }
            Rect(cx, baseY - h + 2, 1, Math.Max(3, h - 4), rune);
        }

        public void GnarledTree(int cx, int baseY, int spanW, int h, Color bark, Color canopy, Color podGlow)
        {
            int trunkH = Math.Clamp(h * 55 / 100, 6, 22);
            Rect(cx - 2, baseY - trunkH, 5, trunkH, bark);
            Rect(cx - 4, baseY - 3, 9, 3, bark);
            // Spreading twisted canopy tiers
            int cTop = baseY - h;
            int cH = Math.Max(4, h - trunkH + 3);
            Rect(cx - spanW / 2, cTop + cH / 3, spanW, Math.Max(3, cH * 2 / 3), bark);
            Rect(cx - spanW * 3 / 8, cTop, spanW * 3 / 4, cH, canopy);
            // Hanging luminous blight spore pods
            int podY = cTop + cH;
            for (int i = -1; i <= 1; i++)
            {
                int px = cx + i * Math.Clamp(spanW / 3, 5, 16);
                Rect(px, podY, 1, 2, bark);
                Rect(px - 1, podY + 2, 3, 2, podGlow);
            }
        }

        public void AstrolabeRings(int cx, int cy, int r, Color brassDark, Color brassBright, Color prism, int drift)
        {
            // Outer ring silhouette (clean segmented octagon)
            Rect(cx - r, cy - r / 2, 1, r, brassDark);
            Rect(cx + r, cy - r / 2, 1, r, brassDark);
            Rect(cx - r / 2, cy - r, r + 1, 1, brassBright);
            Rect(cx - r / 2, cy + r, r + 1, 1, brassDark);
            // Diagonal arcs
            int d = r * 7 / 10;
            Rect(cx - d, cy - d, 2, 2, brassBright);
            Rect(cx + d - 1, cy - d, 2, 2, brassBright);
            Rect(cx - d, cy + d - 1, 2, 2, brassDark);
            Rect(cx + d - 1, cy + d - 1, 2, 2, brassDark);

            // Inner tilted ring + orbital pip
            int ir = Math.Max(3, r * 60 / 100);
            Rect(cx - ir, cy, ir * 2 + 1, 1, brassDark * 0.85f);
            Rect(cx, cy - ir, 1, ir * 2 + 1, brassDark * 0.85f);
            int pipCorner = drift % 4;
            int px = pipCorner is 0 or 3 ? cx + d : cx - d;
            int py = pipCorner is 0 or 1 ? cy - d : cy + d;
            Rect(px, py, 2, 2, prism);

            // Luminous crystal prism core
            Diamond(cx, cy, Math.Max(2, r / 3), Ink, prism);
        }

        public void Diamond(int cx, int cy, int r, Color border, Color fill)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int span = r - Math.Abs(dy);
                Rect(cx - span - 1, cy + dy, (span + 1) * 2 + 1, 1, border);
                if (span >= 0)
                    Rect(cx - span, cy + dy, span * 2 + 1, 1, fill);
            }
            Rect(cx, cy, 1, 1, Color.White * 0.9f);
        }

        public void ArchDome(int cx, int baseY, int r, Color rim, Color fill)
        {
            for (int dy = 0; dy <= r; dy++)
            {
                float t = 1f - (dy * dy) / (float)Math.Max(1, (r + 1) * (r + 1));
                int span = (int)MathF.Round(r * MathF.Sqrt(Math.Max(0f, t)));
                int y = baseY - dy;
                if (fill.A > 0 && span > 1)
                    Rect(cx - span + 1, y, span * 2 - 1, 1, fill);
                Rect(cx - span, y, 1, 1, rim);
                Rect(cx + span, y, 1, 1, rim);
                if (dy == r)
                    Rect(cx - span, y, span * 2 + 1, 1, rim);
            }
        }

        public void FilledDisc(int cx, int cy, int r, Color rim, Color core)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int span = (int)MathF.Round(MathF.Sqrt(Math.Max(0, r * r - dy * dy)));
                Rect(cx - span, cy + dy, span * 2 + 1, 1, rim);
                if (span > 2)
                    Rect(cx - span + 2, cy + dy, span * 2 - 3, 1, core);
            }
        }

        public void BannerStandard(int x, int baseY, int h, Color pole, Color dark, Color mid, Color bright, Color trim)
        {
            int top = baseY - h;
            Rect(x, top, 1, h, pole);
            Rect(x - 4, top + 2, 9, 1, trim);
            Rect(x, top - 1, 1, 2, trim);

            int clothH = Math.Clamp(h * 68 / 100, 6, 18);
            Rect(x - 4, top + 3, 9, clothH, Ink);
            Rect(x - 3, top + 3, 7, clothH - 1, dark);
            Rect(x - 2, top + 4, 5, Math.Max(2, clothH - 3), mid);
            Rect(x - 2, top + 4, 5, 1, bright);
            // Original chevron mark on banner
            Rect(x - 1, top + 6, 3, 1, trim);
            Rect(x, top + 7, 1, 2, trim);
            // Forked swallowtail bottom
            Rect(x - 1, top + 3 + clothH - 2, 3, 2, Ink);
        }

        public void GroundParapet(int groundY, Color fill, Color rim, bool crenellated)
        {
            Rect(0, groundY, W, H - groundY, fill);
            Rect(0, groundY, W, 1, rim);
            if (crenellated)
            {
                for (int x = 3; x < W - 4; x += 9)
                    Rect(x, groundY - 2, 4, 2, fill);
            }
        }
    }
}
