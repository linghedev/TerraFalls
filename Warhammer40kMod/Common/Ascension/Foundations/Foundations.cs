using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Cached original runtime pixel-art architectural backdrops for landmarks 2 (Factory),
/// 3 (Alien Hive), and 4 (Spatial Tomb). Drawn in world space behind actors on an already-begun
/// PointClamp SpriteBatch without modifying batch state, tiles, or gameplay.
/// </summary>
internal static class Foundations
{
    private const float PixelScale = 2f;
    private const float CullPad = 180f;

    // Site 2: Industrial Factory (928x352 world px -> 464x176 logical px)
    private const int FactoryW = 464;
    private const int FactoryH = 176;
    private const float FactoryOffsetX = -472f;
    private const float FactoryOffsetY = -352f;

    // Site 3: Alien Hive (896x336 world px -> 448x168 logical px)
    private const int HiveW = 448;
    private const int HiveH = 168;
    private const float HiveOffsetX = -456f;
    private const float HiveOffsetY = -336f;
    private const int OrgW = 160;
    private const int OrgH = 126;
    private const int CocoonW = 28;
    private const int CocoonH = 44;

    // Site 4: Spatial Tomb (928x368 world px -> 464x184 logical px)
    private const int TombW = 464;
    private const int TombH = 184;
    private const float TombOffsetX = -472f;
    private const float TombOffsetY = -368f;
    private const int GrandObW = 34;
    private const int GrandObH = 82;
    private const int SentObW = 22;
    private const int SentObH = 50;

    // Cached runtime pixel textures (lazily built on render thread, disposed via Unload)
    private static Texture2D _factoryBase;
    private static Texture2D _factoryGlow;
    private static Texture2D _gearLarge;
    private static Texture2D _gearMed;
    private static Texture2D _gearSmall;

    private static Texture2D _hiveBase;
    private static Texture2D _hiveGlow;
    private static Texture2D _orgBase;
    private static Texture2D _orgGlow;
    private static Texture2D _cocoonBase;
    private static Texture2D _cocoonGlow;

    private static Texture2D _tombBase;
    private static Texture2D _tombGlow;
    private static Texture2D _grandObBase;
    private static Texture2D _grandObGlow;
    private static Texture2D _sentObBase;
    private static Texture2D _sentObGlow;

    /// <summary>
    /// Draws the cached original pixel backdrop for landmark site 2 (Factory), 3 (Alien Hive),
    /// or 4 (Spatial Tomb). Expects <paramref name="sb"/> to already be begun at game zoom before actors.
    /// </summary>
    internal static void Draw(SpriteBatch sb, int site, Vector2 worldFeet, float opacity)
    {
        if (Main.dedServ || sb == null || opacity <= 0.004f)
            return;
        if (site is < 2 or > 4)
            return;
        if (worldFeet == Vector2.Zero || !float.IsFinite(worldFeet.X) || !float.IsFinite(worldFeet.Y))
            return;

        // Fast frustum cull before any texture baking or lighting queries
        float left = worldFeet.X - 480f;
        float right = worldFeet.X + 464f;
        float top = worldFeet.Y - 376f;
        float bottom = worldFeet.Y + 12f;
        if (right < Main.screenPosition.X - CullPad
            || left > Main.screenPosition.X + Main.screenWidth + CullPad
            || bottom < Main.screenPosition.Y - CullPad
            || top > Main.screenPosition.Y + Main.screenHeight + CullPad)
            return;

        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed)
            return;

        float alpha = MathHelper.Clamp(opacity, 0f, 1f);
        bool low = VistasOptions.LowEffects;
        float flash = VistasOptions.FlashScale;
        float time = Main.GameUpdateCount / 60f;

        switch (site)
        {
            case 2:
                EnsureFactory(gd);
                DrawFactory(sb, worldFeet, alpha, time, low, flash);
                break;

            case 3:
                EnsureHive(gd);
                DrawHive(sb, worldFeet, alpha, time, low, flash);
                break;

            case 4:
                EnsureTomb(gd);
                DrawTomb(sb, worldFeet, alpha, time, low, flash);
                break;
        }
    }

    /// <summary>
    /// Disposes all cached runtime pixel textures. Called by parent on the main thread.
    /// </summary>
    public static void Unload()
    {
        DisposeTex(ref _factoryBase);
        DisposeTex(ref _factoryGlow);
        DisposeTex(ref _gearLarge);
        DisposeTex(ref _gearMed);
        DisposeTex(ref _gearSmall);

        DisposeTex(ref _hiveBase);
        DisposeTex(ref _hiveGlow);
        DisposeTex(ref _orgBase);
        DisposeTex(ref _orgGlow);
        DisposeTex(ref _cocoonBase);
        DisposeTex(ref _cocoonGlow);

        DisposeTex(ref _tombBase);
        DisposeTex(ref _tombGlow);
        DisposeTex(ref _grandObBase);
        DisposeTex(ref _grandObGlow);
        DisposeTex(ref _sentObBase);
        DisposeTex(ref _sentObGlow);
    }

    private static void DisposeTex(ref Texture2D tex)
    {
        Texture2D current = tex;
        tex = null;
        if (current != null && !current.IsDisposed)
            current.Dispose();
    }

    private static bool Alive(Texture2D tex) => tex != null && !tex.IsDisposed;

    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static Color Additive(Color c, float a)
    {
        if (a <= 0.002f) return default;
        return new Color(c.R, c.G, c.B, 0) * a;
    }

    private static readonly Vector2[] LightSampleOffsets =
    {
        new(-300f, -150f),
        new(-120f, -90f),
        new(0f, -180f),
        new(140f, -90f),
        new(300f, -150f)
    };

    private static readonly Vector2[] HiveCocoonAnchors =
    {
        new(-352f, -212f),
        new(-242f, -206f),
        new(226f, -206f),
        new(336f, -212f)
    };

    /// <summary>
    /// Samples chamber lighting at 5 points (O(1), zero tile scans) with a soft interior floor
    /// that preserves 3-value silhouette readability when lit while naturally darkening in unlit voids.
    /// </summary>
    private static Color SampleChamberLight(Vector2 worldFeet, Vector3 ambientFloor)
    {
        Vector3 sum = Vector3.Zero;
        Vector3 peak = Vector3.Zero;
        int valid = 0;

        for (int i = 0; i < LightSampleOffsets.Length; i++)
        {
            int tx = (int)((worldFeet.X + LightSampleOffsets[i].X) * (1f / 16f));
            int ty = (int)((worldFeet.Y + LightSampleOffsets[i].Y) * (1f / 16f));
            if (tx < 2 || tx >= Main.maxTilesX - 2 || ty < 2 || ty >= Main.maxTilesY - 2)
                continue;

            Vector3 v = Lighting.GetColor(tx, ty).ToVector3();
            sum += v;
            peak = Vector3.Max(peak, v);
            valid++;
        }

        if (valid == 0)
            return Color.White;

        Vector3 avg = sum / valid;
        float maxChan = MathF.Max(peak.X, MathF.Max(peak.Y, peak.Z));
        float litPresence = MathHelper.Clamp(maxChan * 2.4f, 0f, 1f);

        Vector3 lifted = new(
            MathF.Sqrt(MathHelper.Clamp(avg.X, 0f, 1f)),
            MathF.Sqrt(MathHelper.Clamp(avg.Y, 0f, 1f)),
            MathF.Sqrt(MathHelper.Clamp(avg.Z, 0f, 1f)));

        Vector3 blended = Vector3.Lerp(avg, lifted, 0.68f);
        Vector3 floor = ambientFloor * litPresence;
        return new Color(
            MathHelper.Clamp(MathF.Max(blended.X, floor.X), 0f, 1f),
            MathHelper.Clamp(MathF.Max(blended.Y, floor.Y), 0f, 1f),
            MathHelper.Clamp(MathF.Max(blended.Z, floor.Z), 0f, 1f));
    }

    // =========================================================================
    // SITE 2: INDUSTRIAL FACTORY
    // Twin glowing furnace windows, interlocking rotating mechanical gears,
    // heavy cooling pipes & manifolds, calm center Titan crane bay.
    // =========================================================================

    private static void DrawFactory(SpriteBatch sb, Vector2 worldFeet, float alpha, float time, bool low, float flash)
    {
        if (!Alive(_factoryBase))
            return;

        Vector2 origin = new(Snap2(worldFeet.X + FactoryOffsetX), Snap2(worldFeet.Y + FactoryOffsetY));
        Vector2 screenPos = origin - Main.screenPosition;

        Color roomLight = SampleChamberLight(worldFeet, new Vector3(0.42f, 0.36f, 0.31f));
        Color baseTint = roomLight * alpha;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        // 1. Recessed dark iron gear-well chambers behind the rotating gears
        Color wellCol = new Color(11, 10, 13) * (0.94f * alpha);
        sb.Draw(pixel, new Vector2(Snap2(worldFeet.X - 274f), Snap2(worldFeet.Y - 338f)) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), wellCol, 0f, Vector2.Zero, new Vector2(198f, 110f), SpriteEffects.None, 0f);
        sb.Draw(pixel, new Vector2(Snap2(worldFeet.X - 266f), Snap2(worldFeet.Y - 212f)) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), wellCol, 0f, Vector2.Zero, new Vector2(166f, 98f), SpriteEffects.None, 0f);

        // 2. Interlocking rotating mechanical gears (drawn behind architectural housing frame)
        float drive = low ? 0.35f : time * 0.42f;
        Color gearTint = Color.Lerp(roomLight, new Color(196, 178, 156), 0.22f) * alpha;
        Color gearDeep = Color.Lerp(roomLight, new Color(138, 126, 118), 0.16f) * (0.92f * alpha);

        // Upper mechanical clerestory triad (16T -> 12T -> 8T meshed at exact pitch radii above upper platform y=-224)
        DrawGear(sb, _gearLarge, new Vector2(worldFeet.X - 204f, worldFeet.Y - 282f), drive, gearTint);
        DrawGear(sb, _gearMed, new Vector2(worldFeet.X - 132f, worldFeet.Y - 270f), -drive * (16f / 12f) + 0.14f, gearTint);
        DrawGear(sb, _gearSmall, new Vector2(worldFeet.X - 96f, worldFeet.Y - 306f), drive * (16f / 8f) + 0.22f, gearDeep);

        // Mid mechanical bay pair (12T -> 8T meshed cleanly between platforms y=-224 and y=-112)
        DrawGear(sb, _gearMed, new Vector2(worldFeet.X - 202f, worldFeet.Y - 166f), -drive * 0.9f, gearTint);
        DrawGear(sb, _gearSmall, new Vector2(worldFeet.X - 154f, worldFeet.Y - 150f), drive * 0.9f * (12f / 8f) + 0.18f, gearDeep);

        // 3. Main Factory masonry, recessed crane bay, furnace frames, mullions & cooling pipes
        sb.Draw(_factoryBase, screenPos, null, baseTint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);

        // 4. Warm self-lit twin blast-furnace cores, slag hearths & glowing pressure gauges
        if (Alive(_factoryGlow))
        {
            float flicker = low ? 0.90f : 0.86f + 0.10f * MathF.Sin(time * 2.8f) + 0.04f * MathF.Sin(time * 6.3f);
            float glowStrength = MathHelper.Clamp(flicker * (0.72f + 0.28f * flash), 0.55f, 1f);
            sb.Draw(_factoryGlow, screenPos, null, Color.White * (alpha * glowStrength), 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);

            // Subtle warm atmospheric heat bloom & rising slag shimmer inside both furnace windows
            if (!low)
            {
                Color bloom = Additive(new Color(255, 134, 42), 0.14f * alpha * flicker * flash);
                Color shimmer = Additive(new Color(255, 214, 120), 0.16f * alpha * flicker * flash);
                for (int side = -1; side <= 1; side += 2)
                {
                    float fx = worldFeet.X + side * 356f;
                    // Soft furnace arch radiance (above lower platform)
                    sb.Draw(pixel, new Vector2(Snap2(fx - 56f), Snap2(worldFeet.Y - 294f)) - Main.screenPosition,
                        new Rectangle(0, 0, 1, 1), bloom, 0f, Vector2.Zero, new Vector2(112f, 174f), SpriteEffects.None, 0f);

                    // Rising molten convection waves strictly between upper (-214) and lower (-112) platforms
                    for (int w = 0; w < 2; w++)
                    {
                        float cyc = (time * 0.28f + w * 0.5f + (side > 0 ? 0.23f : 0f)) % 1f;
                        float wy = Snap2(worldFeet.Y - 122f - cyc * 82f);
                        float fade = MathF.Sin(cyc * MathHelper.Pi);
                        sb.Draw(pixel, new Vector2(Snap2(fx - 40f), wy) - Main.screenPosition,
                            new Rectangle(0, 0, 1, 1), shimmer * fade, 0f, Vector2.Zero, new Vector2(80f, 4f), SpriteEffects.None, 0f);
                    }
                }
            }
        }
    }

    private static void DrawGear(SpriteBatch sb, Texture2D tex, Vector2 worldCenter, float rot, Color tint)
    {
        if (!Alive(tex)) return;
        Vector2 pos = new Vector2(Snap2(worldCenter.X), Snap2(worldCenter.Y)) - Main.screenPosition;
        Vector2 origin = new(tex.Width * 0.5f, tex.Height * 0.5f);
        sb.Draw(tex, pos, null, tint, rot, origin, PixelScale, SpriteEffects.None, 0f);
    }

    private static void EnsureFactory(GraphicsDevice gd)
    {
        if (Alive(_factoryBase) && Alive(_factoryGlow) && Alive(_gearLarge) && Alive(_gearMed) && Alive(_gearSmall))
            return;

        DisposeTex(ref _factoryBase);
        DisposeTex(ref _factoryGlow);
        DisposeTex(ref _gearLarge);
        DisposeTex(ref _gearMed);
        DisposeTex(ref _gearSmall);

        // Bake 3 interlocking pixel-art gears
        _gearLarge = BakeGearTexture(gd, size: 52, teeth: 16, outerR: 23f, rootR: 19f, innerRimR: 14f, hubR: 6f, spokes: 6, brassAccent: true);
        _gearMed = BakeGearTexture(gd, size: 38, teeth: 12, outerR: 17f, rootR: 13.5f, innerRimR: 9.5f, hubR: 4.5f, spokes: 4, brassAccent: false);
        _gearSmall = BakeGearTexture(gd, size: 26, teeth: 8, outerR: 11.5f, rootR: 8.5f, innerRimR: 5.5f, hubR: 3f, spokes: 0, brassAccent: true);

        var c = new PixelCanvas(FactoryW, FactoryH);

        // Palette: 3-value industrial gunmetal/soot-iron + weathered copper + warm molten forge accent
        Color ink = new(13, 12, 16);
        Color wallDeep = new(24, 22, 27);
        Color wallMid = new(36, 33, 39);
        Color wallRim = new(52, 48, 54);

        Color ironDark = new(34, 34, 40);
        Color ironMid = new(62, 62, 68);
        Color ironLit = new(102, 98, 96);
        Color ironSpec = new(136, 128, 118);

        Color pipeDark = new(38, 44, 50);
        Color pipeMid = new(68, 78, 86);
        Color pipeLit = new(116, 128, 134);

        Color copDark = new(74, 38, 22);
        Color copMid = new(126, 68, 38);
        Color copLit = new(184, 116, 68);

        Color hazard = new(186, 136, 44);
        Color valveRed = new(142, 42, 34);
        Color valveLit = new(186, 70, 52);

        // 1. Subtle recessed industrial bulkhead backdrop across the hall (keeps Center Crane bay calm & readable!)
        // Left Furnace & Gear Wing + Right Furnace Wing get deeper steel casing; Center Crane bay gets subtle dark ribs
        for (int gx = 200; gx <= 368; gx += 28)
        {
            c.Rect(gx, 18, 4, 144, ink * 0.72f);
            c.Rect(gx + 1, 18, 2, 144, wallMid * 0.72f);
        }
        // Subtle recessed arched crane-bay vault headers (quiet low-contrast framing behind Titan Gantry)
        c.Rect(194, 18, 180, 5, ink * 0.85f);
        c.Rect(194, 19, 180, 2, wallRim * 0.75f);
        c.Rect(194, 23, 180, 1, wallDeep * 0.65f);

        // Recessed iron backing panels for Left Wing (x=0..198) and Right Wing (x=370..464)
        c.Rect(0, 14, 198, 152, wallDeep * 0.84f);
        c.Rect(370, 14, 94, 152, wallDeep * 0.84f);

        // Subtle riveted industrial panel seams on Left & Right wings
        for (int y = 26; y < 160; y += 22)
        {
            c.Rect(2, y, 194, 1, ink * 0.65f);
            c.Rect(2, y + 1, 194, 1, wallRim * 0.35f);
            c.Rect(372, y, 90, 1, ink * 0.65f);
            c.Rect(372, y + 1, 90, 1, wallRim * 0.35f);
        }

        // 2. Mechanical Gear Engine Bay Housing (x=96..196) — punch transparent windows so rotating gears show recessed inside!
        // Upper gear well window (world x=-274..-76, y=-336..-230 -> logical x=99..198, y=8..61)
        c.FramedPanel(98, 14, 98, 50, ink, ironDark, ironMid, ironLit);
        c.PunchClearRect(102, 18, 90, 42);
        // Beveled corner gussets framing the upper gear well
        c.Poly(ironDark, 102, 18, 114, 18, 102, 30);
        c.Poly(ironDark, 192, 18, 180, 18, 192, 30);
        c.Poly(ironDark, 102, 60, 114, 60, 102, 48);
        c.Poly(ironDark, 192, 60, 180, 60, 192, 48);
        c.Line(102, 30, 114, 18, ironLit, 1);
        c.Line(180, 18, 192, 30, ironLit, 1);

        // Mid gear well window (world x=-266..-102, y=-212..-116 -> logical x=103..185, y=70..118)
        c.FramedPanel(102, 70, 84, 50, ink, ironDark, ironMid, ironLit);
        c.PunchClearRect(106, 74, 76, 42);
        // Industrial cross-brace strapping passing IN FRONT of the recessed mid gear window!
        c.Rect(106, 93, 76, 4, ink);
        c.Rect(106, 94, 76, 2, ironMid);
        c.Rect(106, 94, 76, 1, ironLit);
        for (int rx = 110; rx <= 176; rx += 11)
            c.Set(rx, 95, ironSpec);

        // Lower mechanical manifold & copper pressure console below lower left platform (x=104..186, y=126..162)
        c.FramedPanel(104, 128, 82, 34, ink, wallDeep, ironDark, ironMid);
        // Three industrial boiler gauges with glowing warm amber dials
        for (int g = 0; g < 3; g++)
        {
            int gcx = 119 + g * 25;
            int gcy = 143;
            c.Ellipse(gcx, gcy, 7, 7, ink);
            c.Ellipse(gcx, gcy, 6, 6, copMid);
            c.Ellipse(gcx, gcy, 5, 5, copLit);
            c.Ellipse(gcx, gcy, 4, 4, new Color(34, 24, 18));
            c.EllipseGlow(gcx, gcy, 3, 3, new Color(245, 168, 64));
            c.SetGlow(gcx + (g == 1 ? 1 : -1), gcy - 1, new Color(255, 238, 184));
            c.Line(gcx, gcy, gcx + (g - 1) * 2, gcy - 2, ink, 1);
        }
        // Copper valve pipe linking gauges
        DrawHorizPipe(c, 108, 154, 74, 4, ink, copDark, copMid, copLit);

        // 3. Twin Glowing Blast-Furnace Arch Windows (Left cx=58, Right cx=414)
        DrawFactoryFurnaceWindow(c, cx: 58, ink, ironDark, ironMid, ironLit, ironSpec, copDark, copMid, copLit);
        DrawFactoryFurnaceWindow(c, cx: 414, ink, ironDark, ironMid, ironLit, ironSpec, copDark, copMid, copLit);

        // 4. Heavy Overhead Cooling Pipes & Radiator Heat-Exchanger Fins (full hall width along top y=2..16)
        DrawHorizPipe(c, 2, 3, FactoryW - 4, 6, ink, pipeDark, pipeMid, pipeLit);
        DrawHorizPipe(c, 2, 11, FactoryW - 4, 5, ink, copDark, copMid, copLit);

        // Bolted flange collars & radiator cooling fin banks along the overhead pipes
        for (int px = 22; px < FactoryW - 18; px += 28)
        {
            // Steel flange clamp on upper coolant main
            c.Rect(px, 2, 4, 8, ink);
            c.Rect(px + 1, 3, 2, 6, ironLit);
            // Copper heat-sink fins on lower coolant pipe
            for (int f = 0; f < 3; f++)
            {
                c.Rect(px + 8 + f * 3, 10, 2, 7, ink);
                c.Rect(px + 8 + f * 3, 11, 1, 5, copLit);
            }
        }

        // Vertical heavy cooling pipe risers framing the bays
        // Far-left stack (x=6..18), mid-left stack (x=90..98), mid-right stack (x=372..380), far-right stack (x=448..458)
        DrawVertPipe(c, 7, 8, 158, 8, ink, pipeDark, pipeMid, pipeLit);
        DrawVertPipe(c, 17, 14, 152, 5, ink, copDark, copMid, copLit);
        DrawVertPipe(c, 90, 14, 152, 6, ink, pipeDark, pipeMid, pipeLit);
        DrawVertPipe(c, 372, 14, 152, 6, ink, pipeDark, pipeMid, pipeLit);
        DrawVertPipe(c, 449, 8, 158, 8, ink, pipeDark, pipeMid, pipeLit);

        // Horizontal radiator fin cuffs & red iron handwheel valves on the vertical pipes
        int[] stackXs = [11, 93, 375, 453];
        for (int s = 0; s < stackXs.Length; s++)
        {
            int sx = stackXs[s];
            for (int ry = 32; ry <= 144; ry += 36)
            {
                c.Rect(sx - 5, ry, 10, 4, ink);
                c.Rect(sx - 4, ry + 1, 8, 2, ironLit);
            }
            // Iconic industrial red handwheel valve at waist/mid height
            int vy = (s is 0 or 3) ? 88 : 104;
            c.Ellipse(sx, vy, 5, 5, ink);
            c.Ellipse(sx, vy, 4, 4, valveRed);
            c.Ellipse(sx, vy, 2, 2, ink);
            c.Rect(sx - 3, vy, 7, 1, valveLit);
            c.Rect(sx, vy - 3, 1, 7, valveLit);
            c.Set(sx, vy, ironSpec);
        }

        // 5. Lower Riveted Iron Dado Skirting & Recessed Floor Drainage Grates (y=162..176)
        c.Rect(0, 162, FactoryW, 14, ink);
        c.Rect(0, 163, FactoryW, 2, ironLit);
        c.Rect(0, 165, FactoryW, 11, ironDark);
        // Subtle hazard stripe accents only at bay dividers (clean, never cluttered)
        for (int hx = 90; hx <= 104; hx += 4)
            c.Rect(hx, 166, 2, 4, hazard * 0.75f);
        for (int hx = 368; hx <= 382; hx += 4)
            c.Rect(hx, 166, 2, 4, hazard * 0.75f);
        // Floor vents
        for (int vx = 112; vx <= 176; vx += 16)
        {
            c.Rect(vx, 167, 10, 7, ink);
            for (int bar = 1; bar < 10; bar += 2)
                c.Rect(vx + bar, 168, 1, 5, wallMid);
        }

        // 6. Exact transparent cutouts respecting platforms, torches, Imperial Forges, LivingFire & chains!
        // Lower left platform (dx=60..77 -> world -440..-152, y=-112..-102 -> logical x=16..160, y=120..125)
        c.PunchClearRect(16, 120, 144, 6);
        // Lower right platform (dx=96..113 -> world +136..+424, y=-112..-102 -> logical x=304..448, y=120..125)
        c.PunchClearRect(304, 120, 144, 6);
        // Upper platform (dx=66..107 -> world -344..+328, y=-224..-214 -> logical x=64..400, y=64..69)
        c.PunchClearRect(64, 64, 336, 6);
        // LivingFire tiles (dx=62..63 & 111..112, y=-112..-96)
        c.PunchClearRect(32, 120, 16, 8);
        c.PunchClearRect(424, 120, 16, 8);
        // Imperial Forges on floor (dx=65 & 109, y=-34..0)
        c.PunchClearRect(48, 158, 24, 18);
        c.PunchClearRect(400, 158, 24, 18);
        // Torches (dx=74 & 100, y=-80..-64)
        c.PunchClearRect(127, 135, 10, 10);
        c.PunchClearRect(335, 135, 10, 10);
        // Hanging iron chains near ceiling (dx=66,70,85,89,104,108 -> logical x=68,100,220,252,372,404)
        int[] chainXs = [68, 100, 220, 252, 372, 404];
        for (int i = 0; i < chainXs.Length; i++)
            c.PunchClearRect(chainXs[i] - 2, 0, 4, 40);

        c.Bake(gd, out _factoryBase, out _factoryGlow);
    }

    private static void DrawFactoryFurnaceWindow(
        PixelCanvas c,
        int cx,
        Color ink,
        Color ironDark,
        Color ironMid,
        Color ironLit,
        Color ironSpec,
        Color copDark,
        Color copMid,
        Color copLit)
    {
        const int halfW = 30;
        const int archTopY = 20;
        const int archH = 22;
        const int botY = 119;

        // Heavy riveted chimney flue hood connecting arch crown to ceiling pipe
        c.FramedPanel(cx - 22, 12, 44, 16, ink, ironDark, ironMid, ironLit);
        c.Rect(cx - 16, 15, 32, 3, copMid);
        c.Rect(cx - 16, 15, 32, 1, copLit);

        // Outer pointed-Gothic industrial steel arch housing
        c.PointedArch(cx, archTopY - 4, halfW + 4, botY - archTopY + 6, archH + 4, ink);
        c.PointedArch(cx, archTopY - 2, halfW + 2, botY - archTopY + 3, archH + 2, ironMid);
        c.PointedArch(cx, archTopY - 1, halfW + 1, botY - archTopY + 2, archH + 1, ironDark);

        // Glowing blast-furnace molten interior (painted into both dark backing + rich emissive Glow)
        int innerHalfW = halfW - 3;
        int innerTopY = archTopY + 2;
        int innerH = botY - innerTopY - 2;
        for (int y = innerTopY; y < botY - 2; y++)
        {
            float t = (y - innerTopY) / (float)Math.Max(1, innerH); // 0 top (smoky crimson) -> 1 bottom (white-gold hearth)
            int span = c.PointedArchHalfSpan(y, innerTopY, innerHalfW, archH - 2);
            if (span <= 0) continue;

            for (int dx = -span; dx <= span; dx++)
            {
                int x = cx + dx;
                float edge = MathF.Abs(dx) / (float)Math.Max(1, span);
                // 3-4 crisp stepped heat bands with subtle 2x2 Bayer dither at seams (no noisy gradients)
                float heat = MathHelper.Clamp(t * 1.15f - edge * 0.28f + 0.08f * MathF.Sin(dx * 0.25f), 0f, 1f);
                float dither = (((x & 1) + ((y & 1) << 1)) - 1.5f) * 0.045f;
                float h = heat + dither;

                Color fireCol;
                if (h > 0.80f)
                    fireCol = new Color(255, 240, 178); // White-gold molten hearth
                else if (h > 0.56f)
                    fireCol = new Color(252, 174, 58);  // Vivid forge amber
                else if (h > 0.30f)
                    fireCol = new Color(224, 92, 26);   // Deep blast orange
                else
                    fireCol = new Color(116, 30, 18);   // Smoky furnace vault crimson

                c.Set(x, y, new Color(36, 14, 12));
                c.SetGlow(x, y, fireCol);
            }
        }

        // Bold dark iron window mullions & gothic tracery in front of the furnace fire (clears glow behind bars!)
        // 2 main vertical mullions
        int[] mulXs = [cx - 10, cx + 9];
        for (int i = 0; i < mulXs.Length; i++)
        {
            int mx = mulXs[i];
            int mTop = archTopY + 8;
            c.RectClearGlow(mx - 1, mTop, 4, botY - mTop);
            c.Rect(mx - 1, mTop, 4, botY - mTop, ink);
            c.Rect(mx, mTop + 1, 2, botY - mTop - 2, ironMid);
            c.Rect(mx, mTop + 1, 1, botY - mTop - 2, ironLit);
        }
        // Center upper rose-ring tracery inside pointed arch
        c.EllipseRingClearGlow(cx, archTopY + 18, 9, 9, 2, ink);
        c.EllipseRing(cx, archTopY + 18, 8, 8, 1, ironLit);

        // 3 horizontal transom girders with rivets
        int[] transYs = [archTopY + 26, archTopY + 52, archTopY + 76];
        for (int i = 0; i < transYs.Length; i++)
        {
            int ty = transYs[i];
            c.RectClearGlow(cx - innerHalfW, ty, innerHalfW * 2 + 1, 4);
            c.Rect(cx - innerHalfW, ty, innerHalfW * 2 + 1, 4, ink);
            c.Rect(cx - innerHalfW + 1, ty + 1, innerHalfW * 2 - 1, 2, ironMid);
            c.Rect(cx - innerHalfW + 1, ty + 1, innerHalfW * 2 - 1, 1, ironLit);
            for (int rx = cx - innerHalfW + 4; rx <= cx + innerHalfW - 4; rx += 8)
                c.Set(rx, ty + 2, ironSpec);
        }

        // Heavy riveted outer frame bezel & rivets
        c.Rect(cx - halfW - 4, botY - 2, (halfW + 4) * 2 + 1, 5, ink);
        c.Rect(cx - halfW - 3, botY - 1, (halfW + 3) * 2 + 1, 3, ironMid);
        c.Rect(cx - halfW - 3, botY - 1, (halfW + 3) * 2 + 1, 1, ironSpec);
        for (int ry = archTopY + 24; ry < botY - 4; ry += 12)
        {
            c.Set(cx - halfW - 1, ry, ironSpec);
            c.Set(cx + halfW + 1, ry, ironSpec);
        }

        // Lower ash-pit & glowing molten slag grate beneath the lower catwalk (behind each Imperial Forge)
        c.FramedPanel(cx - 24, 128, 48, 30, ink, ironDark, ironMid, ironLit);
        c.Rect(cx - 18, 134, 36, 18, ink);
        for (int gx = cx - 16; gx <= cx + 14; gx += 4)
        {
            c.RectGlow(gx, 136, 2, 14, new Color(214, 86, 24));
            c.RectGlow(gx, 144, 2, 6, new Color(248, 166, 54));
        }
        // Copper coolant collar flanking the lower hearth
        c.Rect(cx - 26, 136, 4, 14, copDark);
        c.Rect(cx - 25, 137, 2, 12, copLit);
        c.Rect(cx + 22, 136, 4, 14, copDark);
        c.Rect(cx + 23, 137, 2, 12, copLit);
    }

    private static void DrawHorizPipe(PixelCanvas c, int x, int y, int w, int h, Color ink, Color dark, Color mid, Color lit)
    {
        c.Rect(x, y, w, h, ink);
        if (h >= 4)
        {
            c.Rect(x + 1, y + 1, w - 2, h - 2, mid);
            c.Rect(x + 1, y + 1, w - 2, 1, lit);
            c.Rect(x + 1, y + h - 2, w - 2, 1, dark);
        }
    }

    private static void DrawVertPipe(PixelCanvas c, int x, int y, int h, int w, Color ink, Color dark, Color mid, Color lit)
    {
        c.Rect(x, y, w, h, ink);
        if (w >= 4)
        {
            c.Rect(x + 1, y + 1, w - 2, h - 2, mid);
            c.Rect(x + 1, y + 1, 1, h - 2, lit);
            c.Rect(x + w - 2, y + 1, 1, h - 2, dark);
        }
    }

    private static Texture2D BakeGearTexture(
        GraphicsDevice gd,
        int size,
        int teeth,
        float outerR,
        float rootR,
        float innerRimR,
        float hubR,
        int spokes,
        bool brassAccent)
    {
        Color[] data = new Color[size * size];
        float half = size * 0.5f;

        Color ink = new(14, 13, 18);
        Color dark = brassAccent ? new Color(68, 52, 34) : new Color(40, 42, 48);
        Color mid = brassAccent ? new Color(116, 90, 54) : new Color(74, 78, 86);
        Color lit = brassAccent ? new Color(172, 138, 84) : new Color(118, 122, 128);
        Color bolt = new(196, 166, 108);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                float ang = MathF.Atan2(dy, dx);

                // Crisp square-trapezoid tooth profile
                float toothPhase = (ang / MathHelper.TwoPi * teeth) % 1f;
                if (toothPhase < 0f) toothPhase += 1f;
                bool inTooth = toothPhase < 0.46f;
                float maxR = inTooth ? outerR : rootR;

                if (r > maxR)
                    continue;

                // Axle bore hole
                if (r < hubR * 0.42f)
                    continue;

                bool onSpoke = false;
                bool spokeEdge = false;
                if (spokes > 0 && r > hubR && r < innerRimR)
                {
                    float spPhase = (ang / MathHelper.TwoPi * spokes) % 1f;
                    if (spPhase < 0f) spPhase += 1f;
                    onSpoke = spPhase < 0.24f || spPhase > 0.92f;
                    if (!onSpoke)
                        continue;
                    spokeEdge = (spPhase > 0.19f && spPhase < 0.24f) || (spPhase > 0.92f && spPhase < 0.97f);
                }

                // Bold dark ink silhouette on outer/inner rims and spoke edges
                bool border = r > maxR - 1.25f
                    || (r < hubR * 0.42f + 1.1f)
                    || spokeEdge
                    || (spokes > 0 && !onSpoke && MathF.Abs(r - innerRimR) < 1.1f)
                    || (spokes > 0 && !onSpoke && MathF.Abs(r - hubR) < 1.1f);

                Color col;
                if (border)
                    col = ink;
                else
                {
                    // Top-left directional metallic bevel + stepped rim shading
                    float bevel = (-dx * 0.65f - dy * 0.75f) / MathF.Max(1f, maxR);
                    if (r > rootR - 0.5f)
                        col = bevel > 0.1f ? lit : mid;
                    else if (r > innerRimR)
                        col = bevel > 0.2f ? lit : (bevel < -0.25f ? dark : mid);
                    else if (r <= hubR)
                        col = bevel > 0f ? bolt : mid;
                    else
                        col = bevel > 0.15f ? mid : dark;
                }

                data[y * size + x] = col;
            }
        }

        var tex = new Texture2D(gd, size, size);
        tex.SetData(data);
        return tex;
    }

    // =========================================================================
    // SITE 3: ALIEN HIVE
    // Gigantic pulsating organism, monumental ivory rib vault, hanging cocoons & tendrils.
    // =========================================================================

    private static void DrawHive(SpriteBatch sb, Vector2 worldFeet, float alpha, float time, bool low, float flash)
    {
        if (!Alive(_hiveBase))
            return;

        Vector2 origin = new(Snap2(worldFeet.X + HiveOffsetX), Snap2(worldFeet.Y + HiveOffsetY));
        Vector2 screenPos = origin - Main.screenPosition;

        Color roomLight = SampleChamberLight(worldFeet, new Vector3(0.36f, 0.26f, 0.40f));
        Color baseTint = roomLight * alpha;

        // 1. Monumental Ivory Rib Vault, deep bio-membrane & static tendrils
        sb.Draw(_hiveBase, screenPos, null, baseTint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);

        // Organic double-beat heartbeat rhythm ("lub-dub" systolic wave)
        float cycle = (time * 0.52f) % 1f;
        float beat1 = MathF.Exp(-MathF.Pow((cycle - 0.16f) / 0.08f, 2f));
        float beat2 = 0.68f * MathF.Exp(-MathF.Pow((cycle - 0.34f) / 0.09f, 2f));
        float pulse = low ? 0.32f : MathHelper.Clamp(beat1 + beat2, 0f, 1f);
        float breath = low ? 0f : MathF.Sin(time * 0.9f);

        if (Alive(_hiveGlow))
        {
            float veinA = (0.58f + 0.36f * pulse) * (0.65f + 0.35f * flash) * alpha;
            sb.Draw(_hiveGlow, screenPos, null, Color.White * veinA, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
        }

        // 2. Gigantic Pulsating Organism in the central ribcage (sliced cleanly around upper platform y=-224..-214!)
        if (Alive(_orgBase))
        {
            float sx = PixelScale * (low ? 1f : 1f + pulse * 0.036f + breath * 0.008f);
            float sy = PixelScale * (low ? 1f : 1f - pulse * 0.014f + breath * 0.016f);

            float orgCenterX = Snap2(worldFeet.X - 8f);
            float orgCenterY = Snap2(worldFeet.Y - 184f);
            float drawLeft = orgCenterX - OrgW * 0.5f * sx;
            float drawTop = orgCenterY - OrgH * 0.5f * sy;

            float platTop = worldFeet.Y - 224f;
            float platBot = worldFeet.Y - 214f;
            int srcCutTop = Math.Clamp((int)MathF.Floor((platTop - drawTop) / sy), 0, OrgH);
            int srcCutBot = Math.Clamp((int)MathF.Ceiling((platBot - drawTop) / sy), srcCutTop, OrgH);

            Color orgBaseTint = Color.Lerp(roomLight, new Color(216, 178, 224), 0.18f) * alpha;
            DrawSliced(sb, _orgBase, drawLeft, drawTop, sx, sy, OrgW, OrgH, srcCutTop, srcCutBot, orgBaseTint);

            if (Alive(_orgGlow))
            {
                float coreGlowA = MathHelper.Clamp((0.56f + 0.44f * pulse) * (0.62f + 0.38f * flash), 0.42f, 1f) * alpha;
                DrawSliced(sb, _orgGlow, drawLeft, drawTop, sx, sy, OrgW, OrgH, srcCutTop, srcCutBot, Color.White * coreGlowA);
            }

            // Soft bioluminescent heart-core aura behind upper ribs (clamped below platform bar, skipped in low effects)
            if (!low)
            {
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                Color aura = Additive(new Color(224, 92, 238), (0.10f + 0.12f * pulse) * alpha * flash);
                sb.Draw(pixel, new Vector2(Snap2(orgCenterX - 58f), Snap2(worldFeet.Y - 210f)) - Main.screenPosition,
                    new Rectangle(0, 0, 1, 1), aura, 0f, Vector2.Zero, new Vector2(116f, 94f), SpriteEffects.None, 0f);
            }
        }

        // 3. Four Hanging Bioluminescent Gestation Cocoons swaying gently in the outer rib bays (zero platform overlap!)
        if (Alive(_cocoonBase))
        {
            Vector2 pivot = new(CocoonW * 0.5f, 2f);
            for (int i = 0; i < HiveCocoonAnchors.Length; i++)
            {
                float phase = i * 1.45f;
                float sway = low ? 0f : MathF.Sin(time * 0.95f + phase) * 0.042f;
                float cPulse = low ? 0.72f : 0.62f + 0.38f * MathF.Sin(time * 1.35f + phase);
                float cScale = (i is 0 or 3) ? PixelScale * 0.94f : PixelScale;
                SpriteEffects fx = (i >= 2) ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                Vector2 pos = new Vector2(Snap2(worldFeet.X + HiveCocoonAnchors[i].X), Snap2(worldFeet.Y + HiveCocoonAnchors[i].Y)) - Main.screenPosition;
                sb.Draw(_cocoonBase, pos, null, baseTint, sway, pivot, cScale, fx, 0f);

                if (Alive(_cocoonGlow))
                {
                    float cGlowA = MathHelper.Clamp(cPulse * (0.64f + 0.36f * flash), 0.38f, 1f) * alpha;
                    sb.Draw(_cocoonGlow, pos, null, Color.White * cGlowA, sway, pivot, cScale, fx, 0f);
                }
            }
        }
    }

    private static void DrawSliced(
        SpriteBatch sb,
        Texture2D tex,
        float worldLeft,
        float worldTop,
        float sx,
        float sy,
        int w,
        int h,
        int srcCutTop,
        int srcCutBot,
        Color tint)
    {
        if (srcCutTop > 0)
        {
            Rectangle topRect = new(0, 0, w, srcCutTop);
            Vector2 pTop = new Vector2(worldLeft, worldTop) - Main.screenPosition;
            sb.Draw(tex, pTop, topRect, tint, 0f, Vector2.Zero, new Vector2(sx, sy), SpriteEffects.None, 0f);
        }

        if (srcCutBot < h)
        {
            Rectangle botRect = new(0, srcCutBot, w, h - srcCutBot);
            Vector2 pBot = new Vector2(worldLeft, worldTop + srcCutBot * sy) - Main.screenPosition;
            sb.Draw(tex, pBot, botRect, tint, 0f, Vector2.Zero, new Vector2(sx, sy), SpriteEffects.None, 0f);
        }
    }

    private static void EnsureHive(GraphicsDevice gd)
    {
        if (Alive(_hiveBase) && Alive(_hiveGlow) && Alive(_orgBase) && Alive(_orgGlow) && Alive(_cocoonBase) && Alive(_cocoonGlow))
            return;

        DisposeTex(ref _hiveBase);
        DisposeTex(ref _hiveGlow);
        DisposeTex(ref _orgBase);
        DisposeTex(ref _orgGlow);
        DisposeTex(ref _cocoonBase);
        DisposeTex(ref _cocoonGlow);

        BakeHiveVault(gd);
        BakeHiveOrganism(gd);
        BakeHiveCocoon(gd);
    }

    private static void BakeHiveVault(GraphicsDevice gd)
    {
        var c = new PixelCanvas(HiveW, HiveH);

        // Curated alien hive palette: abyssal plum chitin, aged ivory bone, arterial magenta + bio-lime accents
        Color ink = new(14, 7, 20);
        Color fleshDeep = new(30, 12, 34);
        Color fleshMid = new(56, 20, 52);
        Color fleshLit = new(94, 34, 74);

        Color backBoneDark = new(44, 24, 48);
        Color backBoneMid = new(78, 48, 72);

        Color ivoryShade = new(74, 44, 68);
        Color ivoryMid = new(156, 126, 128);
        Color ivoryLit = new(226, 208, 186);
        Color ivorySpec = new(246, 236, 218);

        Color veinMag = new(218, 76, 224);
        Color veinHot = new(252, 162, 244);
        Color sporeLime = new(152, 232, 92);

        int cx = 224;

        // 1. Recessed organic bio-membrane wall lining (darker near floor so player/enemy silhouettes pop!)
        for (int y = 6; y < HiveH; y++)
        {
            float vy = y / (float)HiveH;
            float alphaMem = vy > 0.72f ? 0.56f : 0.78f;
            for (int x = 2; x < HiveW - 2; x++)
            {
                float wave = MathF.Sin(x * 0.08f + y * 0.05f) * MathF.Cos(y * 0.11f - x * 0.03f);
                Color col = wave > 0.35f ? fleshMid : fleshDeep;
                if (vy > 0.78f) col = fleshDeep;
                c.Set(x, y, col * alphaMem);
            }
        }

        // Subtle organic alveolar tissue pores recessed in upper flanks
        int[] poreXs = [44, 86, 134, 178, 270, 314, 362, 404];
        for (int i = 0; i < poreXs.Length; i++)
        {
            int px = poreXs[i];
            int py = 46 + (i % 3) * 26;
            c.Ellipse(px, py, 10, 7, ink * 0.75f);
            c.Ellipse(px, py, 7, 5, fleshDeep * 0.85f);
            c.Ellipse(px, py - 1, 4, 2, fleshLit * 0.45f);
        }

        // 2. Deep shadow secondary back-ribs (for cavernous depth behind the main ivory ribcage)
        for (int side = -1; side <= 1; side += 2)
        {
            DrawCurvedRib(c, cx + side * 192, 166, cx + side * 158, 72, cx + side * 88, 12, 9, 4, ink, backBoneDark, backBoneMid, backBoneMid);
            DrawCurvedRib(c, cx + side * 144, 166, cx + side * 116, 78, cx + side * 50, 14, 8, 4, ink, backBoneDark, backBoneMid, backBoneMid);
        }

        // 3. Vaulted Dorsal Spine Keystone arching across the top of the cavern (y=8..24)
        for (int seg = -9; seg <= 9; seg++)
        {
            int sx = cx + seg * 18;
            int archDrop = (int)(seg * seg * 0.24f);
            int sy = 10 + archDrop;
            // Fleshy spinal socket
            c.Ellipse(sx, sy + 2, 12, 8, ink);
            c.Ellipse(sx, sy + 2, 10, 6, fleshMid);
            // Segmented ivory vertebra crest
            c.Poly(ink, sx - 8, sy + 5, sx - 6, sy - 5, sx + 6, sy - 5, sx + 8, sy + 5, sx, sy + 8);
            c.Poly(ivoryShade, sx - 6, sy + 4, sx - 5, sy - 4, sx + 5, sy - 4, sx + 6, sy + 4, sx, sy + 6);
            c.Poly(ivoryMid, sx - 5, sy + 2, sx - 4, sy - 4, sx + 4, sy - 4, sx + 5, sy + 2);
            c.Rect(sx - 3, sy - 3, 6, 2, ivoryLit);
            if ((Math.Abs(seg) & 1) == 1)
                c.EllipseGlow(sx, sy + 5, 2, 2, sporeLime);
        }

        // 4. Sweeping Catenary Muscular Bio-Tendrils draped between the ribs & anchoring the cocoon bays
        for (int side = -1; side <= 1; side += 2)
        {
            DrawTendrilArc(c, cx + side * 214, 52, cx + side * 146, 86, cx + side * 78, 34, 4, ink, fleshDeep, fleshMid, fleshLit, veinMag);
            DrawTendrilArc(c, cx + side * 204, 106, cx + side * 140, 128, cx + side * 96, 94, 3, ink, fleshDeep, fleshMid, fleshLit, veinMag);
            DrawTendrilArc(c, cx + side * 168, 28, cx + side * 124, 62, cx + side * 66, 48, 3, ink, fleshDeep, fleshMid, fleshLit, veinHot);
            // Hanging organic vine filaments at far flanks
            DrawTendrilArc(c, cx + side * 212, 74, cx + side * 200, 118, cx + side * 210, 158, 3, ink, fleshDeep, fleshMid, fleshLit, sporeLime);
        }

        // 5. Monumental Foreground Ivory Rib Vault (3 grand paired ivory arches springing from fleshy plinth sockets!)
        for (int side = -1; side <= 1; side += 2)
        {
            // Outer Great Rib hugging the cavern perimeter
            DrawCurvedRib(c,
                cx + side * 208, 166,
                cx + side * 198, 76,
                cx + side * 128, 16,
                baseHalfW: 11, tipHalfW: 5,
                ink, ivoryShade, ivoryMid, ivoryLit);

            // Mid Vault Rib sweeping cleanly over the cocoon gallery
            DrawCurvedRib(c,
                cx + side * 162, 166,
                cx + side * 150, 82,
                cx + side * 80, 12,
                baseHalfW: 10, tipHalfW: 4,
                ink, ivoryShade, ivoryMid, ivoryLit);

            // Inner Cradle Rib curving around the gigantic central pulsating organism!
            DrawCurvedRib(c,
                cx + side * 106, 166,
                cx + side * 96, 88,
                cx + side * 36, 14,
                baseHalfW: 9, tipHalfW: 4,
                ink, ivoryShade, ivoryMid, ivoryLit);

            // Specular osteo-ridge highlights & fleshy floor socket roots anchoring each rib
            int[] rootXs = [cx + side * 208, cx + side * 162, cx + side * 106];
            for (int r = 0; r < rootXs.Length; r++)
            {
                int rx = rootXs[r];
                c.Ellipse(rx, 166, 18, 9, ink);
                c.Ellipse(rx, 166, 15, 7, fleshMid);
                c.Ellipse(rx, 165, 11, 4, fleshLit);
                c.Set(rx - side * 2, 162, ivorySpec);
                c.EllipseGlow(rx, 164, 3, 2, veinMag);
            }
        }

        // 6. Thick Umbilical Anchor Tendons radiating from the central organism to the ribcage & floor
        for (int side = -1; side <= 1; side += 2)
        {
            DrawTendrilArc(c, cx + side * 42, 108, cx + side * 78, 134, cx + side * 104, 162, 5, ink, fleshDeep, fleshMid, fleshLit, veinMag);
            DrawTendrilArc(c, cx + side * 52, 68, cx + side * 92, 54, cx + side * 136, 36, 4, ink, fleshDeep, fleshMid, fleshLit, veinHot);
        }

        // 7. Exact transparent cutouts respecting solid dome corners, ceiling green fire, platforms & torches!
        // Sculpted curved ceiling dome corner tiles (dx=56..61 & 106..111, i=0..5 -> 8 logical px per tile!)
        for (int i = 0; i < 6; i++)
        {
            int wLog = (6 - i) * 8;
            int yLog = i * 8;
            c.PunchClearRect(0, yLog, wLog, 8);
            c.PunchClearRect(HiveW - wLog, yLog, wLog, 8);
        }
        // Ceiling LivingCursedFire pockets (dx=64,70,76,82,88,94,100 -> logical x=64,112,160,208,256,304,352)
        for (int fx = 64; fx <= 352; fx += 48)
            c.PunchClearRect(fx - 2, 0, 12, 10);

        // Platforms (lower left -424..-152, lower right +136..+408, upper -296..+280)
        c.PunchClearRect(16, 112, 136, 6);
        c.PunchClearRect(296, 112, 136, 6);
        c.PunchClearRect(80, 56, 288, 6);

        // Torches (dx=70 & 98 -> logical x=112..120 & 336..344, y=128..136)
        c.PunchClearRect(111, 127, 10, 10);
        c.PunchClearRect(335, 127, 10, 10);

        c.Bake(gd, out _hiveBase, out _hiveGlow);
    }

    private static void BakeHiveOrganism(GraphicsDevice gd)
    {
        var c = new PixelCanvas(OrgW, OrgH);
        int cx = OrgW / 2; // 80
        int cy = OrgH / 2; // 63

        Color ink = new(14, 7, 20);
        Color shellDark = new(40, 15, 50);
        Color shellMid = new(78, 28, 86);
        Color shellLit = new(126, 54, 124);
        Color boneRim = new(210, 184, 174);

        Color heartDeep = new(74, 14, 46);
        Color heartMid = new(128, 26, 74);
        Color heartLit = new(184, 54, 114);
        Color heartSpec = new(232, 108, 166);

        Color glowMag = new(236, 86, 238);
        Color glowPink = new(255, 172, 246);
        Color glowLime = new(166, 246, 104);

        // 1. Massive lower & lateral fleshy anchor lobes (gives the organism colossal organic weight)
        c.Ellipse(cx, cy + 4, 58, 46, ink);
        c.Ellipse(cx, cy + 4, 55, 43, heartDeep);
        c.Ellipse(cx - 26, cy + 8, 30, 34, ink);
        c.Ellipse(cx + 26, cy + 8, 30, 34, ink);
        c.Ellipse(cx - 25, cy + 7, 27, 31, heartDeep);
        c.Ellipse(cx + 25, cy + 7, 27, 31, heartDeep);
        c.Ellipse(cx - 24, cy + 4, 21, 24, heartMid);
        c.Ellipse(cx + 24, cy + 4, 21, 24, heartMid);
        c.Ellipse(cx - 22, cy - 2, 12, 14, heartLit);
        c.Ellipse(cx + 22, cy - 2, 12, 14, heartLit);

        // Central bulbous muscular brood-heart chamber
        c.Ellipse(cx, cy + 2, 34, 42, ink);
        c.Ellipse(cx, cy + 2, 31, 39, heartDeep);
        c.Ellipse(cx, cy, 26, 33, heartMid);
        c.Ellipse(cx, cy - 4, 19, 24, heartLit);
        c.Ellipse(cx - 4, cy - 10, 9, 12, heartSpec);

        // Muscular organ suture ridges dividing the brood-heart chambers
        for (int side = -1; side <= 1; side += 2)
        {
            c.Line(cx + side * 14, cy - 28, cx + side * 26, cy + 22, ink, 3);
            c.Line(cx + side * 15, cy - 26, cx + side * 25, cy + 20, heartDeep, 1);
            c.Line(cx + side * 34, cy - 12, cx + side * 48, cy + 24, ink, 3);
        }

        // 2. Overlapping Armored Chitin Carapace Crown & Curved Cranial-Horns cupping the top!
        // Dorsal tiered carapace plates (3 overlapping organic shields)
        for (int tier = 0; tier < 3; tier++)
        {
            int ty = 12 + tier * 10;
            int tw = 34 + tier * 14;
            c.Poly(ink, cx - tw, ty + 14, cx - tw + 12, ty - 4, cx, ty - 8, cx + tw - 12, ty - 4, cx + tw, ty + 14, cx, ty + 6);
            c.Poly(shellDark, cx - tw + 3, ty + 12, cx - tw + 13, ty - 2, cx, ty - 6, cx + tw - 13, ty - 2, cx + tw - 3, ty + 12, cx, ty + 4);
            c.Poly(shellMid, cx - tw + 7, ty + 8, cx - tw + 15, ty - 1, cx, ty - 5, cx + tw - 15, ty - 1, cx + tw - 7, ty + 8, cx, ty + 1);
            c.Line(cx - tw + 14, ty - 2, cx, ty - 5, shellLit, 2);
            c.Line(cx, ty - 5, cx + tw - 14, ty - 2, shellLit, 2);
            c.Rect(cx - 6, ty - 5, 12, 2, boneRim);
        }

        // Twin curved ivory-chitin mandible horns framing the sides of the organism
        for (int side = -1; side <= 1; side += 2)
        {
            DrawCurvedRib(c,
                cx + side * 52, cy - 24,
                cx + side * 72, cy + 4,
                cx + side * 50, cy + 44,
                baseHalfW: 7, tipHalfW: 3,
                ink, shellDark, shellLit, boneRim);

            // Lower dangling ventral sensory tentacles
            DrawTendrilArc(c, cx + side * 22, cy + 36, cx + side * 28, cy + 48, cx + side * 16, cy + 59, 3, ink, heartDeep, heartMid, heartLit, glowMag);
            DrawTendrilArc(c, cx + side * 40, cy + 28, cx + side * 48, cy + 42, cx + side * 38, cy + 55, 2, ink, heartDeep, heartMid, heartLit, glowLime);
        }

        // 3. Central Bioluminescent Nucleus Fissure & Radiating Arterial Bio-Veins!
        // Recessed vertical glowing synaptic core in the center of the heart
        c.Ellipse(cx, cy + 2, 11, 20, ink);
        c.Ellipse(cx, cy + 2, 9, 17, heartDeep);
        c.EllipseGlow(cx, cy + 2, 7, 14, glowMag);
        c.EllipseGlow(cx, cy + 1, 4, 10, glowPink);
        c.EllipseGlow(cx, cy, 2, 5, glowLime);

        // Branching luminous bio-arteries pulsing outward across the lobes
        for (int side = -1; side <= 1; side += 2)
        {
            c.LineGlow(cx + side * 6, cy - 4, cx + side * 24, cy - 14, glowMag, 2);
            c.LineGlow(cx + side * 24, cy - 14, cx + side * 42, cy - 6, glowPink, 1);
            c.LineGlow(cx + side * 7, cy + 6, cx + side * 28, cy + 12, glowMag, 2);
            c.LineGlow(cx + side * 28, cy + 12, cx + side * 44, cy + 24, glowLime, 1);
            c.LineGlow(cx + side * 5, cy + 14, cx + side * 18, cy + 32, glowMag, 1);

            // Bioluminescent synaptic ganglion pods clustered along the carapace seam
            c.Ellipse(cx + side * 30, cy - 18, 5, 4, ink);
            c.EllipseGlow(cx + side * 30, cy - 18, 3, 2, glowLime);
            c.Ellipse(cx + side * 42, cy + 6, 4, 4, ink);
            c.EllipseGlow(cx + side * 42, cy + 6, 2, 2, glowPink);
        }

        c.Bake(gd, out _orgBase, out _orgGlow);
    }

    private static void BakeHiveCocoon(GraphicsDevice gd)
    {
        var c = new PixelCanvas(CocoonW, CocoonH);
        int cx = CocoonW / 2; // 14

        Color ink = new(14, 7, 20);
        Color cordDark = new(54, 22, 52);
        Color cordLit = new(106, 44, 88);
        Color sacDark = new(74, 24, 62);
        Color sacMid = new(126, 44, 96);
        Color sacRim = new(184, 82, 134);
        Color boneCap = new(192, 166, 156);

        Color glowBio = new(176, 238, 96);
        Color glowWarm = new(238, 120, 214);
        Color embryo = new(44, 16, 46);

        // Top fleshy tether stalk
        c.Rect(cx - 2, 0, 4, 10, ink);
        c.Rect(cx - 1, 0, 2, 10, cordDark);
        c.Set(cx - 1, 3, cordLit);
        c.Set(cx - 1, 6, cordLit);

        // Chitin calyx cap crowning the pod
        c.Poly(ink, cx - 7, 13, cx - 4, 8, cx + 4, 8, cx + 7, 13, cx, 16);
        c.Poly(cordLit, cx - 5, 12, cx - 3, 9, cx + 3, 9, cx + 5, 12);
        c.Rect(cx - 2, 9, 4, 2, boneCap);

        // Plump ovoid gestation sac
        c.Ellipse(cx, 25, 10, 14, ink);
        c.Ellipse(cx, 25, 8, 12, sacDark);
        c.Ellipse(cx, 24, 6, 10, sacMid);
        c.Ellipse(cx - 2, 21, 3, 6, sacRim);

        // Translucent glowing fluid interior + curled dark embryonic silhouette
        c.EllipseGlow(cx, 25, 6, 9, glowWarm * 0.85f);
        c.EllipseGlow(cx, 24, 4, 6, glowBio * 0.90f);
        // Dark curled bio-form inside cocoon
        c.Ellipse(cx + 1, 24, 3, 4, embryo);
        c.EllipseClearGlow(cx + 1, 24, 2, 3);
        c.Ellipse(cx - 1, 27, 2, 2, embryo);

        // Criss-crossing dark chitin web ribs wrapping the cocoon
        c.Line(cx - 7, 18, cx + 6, 24, ink, 1);
        c.Line(cx + 7, 20, cx - 6, 28, ink, 1);
        c.Line(cx - 6, 30, cx + 5, 34, ink, 1);
        c.LineClearGlow(cx - 7, 18, cx + 6, 24);
        c.LineClearGlow(cx + 7, 20, cx - 6, 28);

        // Lower dripping bio-filament tip
        c.Poly(ink, cx - 3, 37, cx + 3, 37, cx, 43);
        c.Rect(cx, 38, 1, 4, cordLit);
        c.SetGlow(cx, 42, glowBio);

        c.Bake(gd, out _cocoonBase, out _cocoonGlow);
    }

    private static void DrawCurvedRib(
        PixelCanvas c,
        int x0, int y0,
        int cx, int cy,
        int x1, int y1,
        int baseHalfW, int tipHalfW,
        Color ink, Color shade, Color mid, Color lit)
    {
        const int steps = 28;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float inv = 1f - t;
            float px = inv * inv * x0 + 2f * inv * t * cx + t * t * x1;
            float py = inv * inv * y0 + 2f * inv * t * cy + t * t * y1;

            float hw = MathHelper.Lerp(baseHalfW, tipHalfW, t);
            int ix = (int)MathF.Round(px);
            int iy = (int)MathF.Round(py);
            int r = (int)MathF.Ceiling(hw);

            // Bold dark ink contour
            c.Ellipse(ix, iy, r + 1, r + 1, ink);
        }

        // Second pass paints clean 3-value bone clusters + perpendicular osteo-notches inside the ink contour
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float inv = 1f - t;
            float px = inv * inv * x0 + 2f * inv * t * cx + t * t * x1;
            float py = inv * inv * y0 + 2f * inv * t * cy + t * t * y1;

            float tx = 2f * inv * (cx - x0) + 2f * t * (x1 - cx);
            float ty = 2f * inv * (cy - y0) + 2f * t * (y1 - cy);
            float len = MathF.Max(0.001f, MathF.Sqrt(tx * tx + ty * ty));
            float nx = -ty / len;
            float ny = tx / len;

            float hw = MathHelper.Lerp(baseHalfW, tipHalfW, t);
            int ix = (int)MathF.Round(px);
            int iy = (int)MathF.Round(py);
            int r = Math.Max(1, (int)MathF.Round(hw) - 1);

            c.Ellipse(ix, iy, r, r, shade);
            c.Ellipse(ix, iy - 1, Math.Max(1, r - 1), Math.Max(1, r - 1), mid);
            if (r >= 3)
                c.Ellipse(ix, iy - 2, Math.Max(1, r - 3), Math.Max(1, r - 3), lit);

            // Subtle perpendicular osteo-segmentation joint notch every 6 steps
            if (i > 2 && i < steps - 2 && i % 6 == 0)
            {
                int dx = (int)MathF.Round(nx * r);
                int dy = (int)MathF.Round(ny * r);
                c.Line(ix - dx, iy - dy, ix + dx, iy + dy, ink, 1);
            }
        }
    }

    private static void DrawTendrilArc(
        PixelCanvas c,
        int x0, int y0,
        int cx, int cy,
        int x1, int y1,
        int radius,
        Color ink, Color dark, Color mid, Color lit, Color veinGlow)
    {
        const int steps = 22;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float inv = 1f - t;
            int ix = (int)MathF.Round(inv * inv * x0 + 2f * inv * t * cx + t * t * x1);
            int iy = (int)MathF.Round(inv * inv * y0 + 2f * inv * t * cy + t * t * y1);
            c.Ellipse(ix, iy, radius + 1, radius + 1, ink);
        }
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float inv = 1f - t;
            int ix = (int)MathF.Round(inv * inv * x0 + 2f * inv * t * cx + t * t * x1);
            int iy = (int)MathF.Round(inv * inv * y0 + 2f * inv * t * cy + t * t * y1);
            c.Ellipse(ix, iy, radius, radius, dark);
            if (radius >= 2)
                c.Ellipse(ix, iy - 1, radius - 1, radius - 1, mid);
            c.Set(ix, iy - Math.Max(1, radius - 1), lit);
            if ((i & 1) == 0 && i > 2 && i < steps - 2)
                c.SetGlow(ix, iy, veinGlow * 0.72f);
        }
    }

    // =========================================================================
    // SITE 4: SPATIAL UNDERGROUND TOMB
    // Fabulous jade stepped portal, opulent gold inlay, 4 hovering obelisks.
    // =========================================================================

    private static void DrawTomb(SpriteBatch sb, Vector2 worldFeet, float alpha, float time, bool low, float flash)
    {
        if (!Alive(_tombBase))
            return;

        Vector2 origin = new(Snap2(worldFeet.X + TombOffsetX), Snap2(worldFeet.Y + TombOffsetY));
        Vector2 screenPos = origin - Main.screenPosition;

        Color roomLight = SampleChamberLight(worldFeet, new Vector3(0.32f, 0.40f, 0.36f));
        Color baseTint = roomLight * alpha;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        // 1. Monumental Jade Stepped Portal, Gold Inlay & Flanking Obsidian Sanctum Colonnade
        sb.Draw(_tombBase, screenPos, null, baseTint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);

        float pulse = low ? 0.80f : 0.70f + 0.30f * MathF.Sin(time * 1.35f);
        float glowStrength = MathHelper.Clamp(pulse * (0.68f + 0.32f * flash), 0.45f, 1f);

        if (Alive(_tombGlow))
            sb.Draw(_tombGlow, screenPos, null, Color.White * (alpha * glowStrength), 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);

        // 2. Serene Animated Dimensional Shimmer inside the Stepped Jade Portal Aperture
        // Strictly bounded inside portal opening (x=-60..+44, y=-242..-26) and skipping upper platform (-224..-214)!
        float portalCx = Snap2(worldFeet.X - 8f);
        Color phaseCol = Additive(new Color(88, 248, 174), (0.18f + 0.14f * pulse) * alpha * flash);
        Color goldGlint = Additive(new Color(255, 224, 124), (0.14f + 0.10f * pulse) * alpha * flash);

        // Central fine vertical gauss thread inside portal (split cleanly around upper platform)
        sb.Draw(pixel, new Vector2(portalCx - 1f, Snap2(worldFeet.Y - 242f)) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), phaseCol, 0f, Vector2.Zero, new Vector2(2f, 16f), SpriteEffects.None, 0f);
        sb.Draw(pixel, new Vector2(portalCx - 1f, Snap2(worldFeet.Y - 210f)) - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), phaseCol, 0f, Vector2.Zero, new Vector2(2f, 174f), SpriteEffects.None, 0f);

        // Three rising stepped emerald portal resonance chevrons (calm in LowEffects)
        if (!low)
        {
            for (int r = 0; r < 3; r++)
            {
                float cyc = (time * 0.18f + r / 3f) % 1f;
                float ry = Snap2(worldFeet.Y - 36f - cyc * 170f);
                // Skip exact upper platform band (-226..-212) so platform stays crystal clear
                if (ry > worldFeet.Y - 226f && ry < worldFeet.Y - 210f)
                    continue;

                float fade = MathF.Sin(cyc * MathHelper.Pi);
                float halfW = Snap2(16f + (1f - MathF.Abs(cyc - 0.5f) * 2f) * 28f);
                Color barCol = phaseCol * fade;
                sb.Draw(pixel, new Vector2(portalCx - halfW, ry) - Main.screenPosition,
                    new Rectangle(0, 0, 1, 1), barCol, 0f, Vector2.Zero, new Vector2(halfW * 2f, 2f), SpriteEffects.None, 0f);
                // Gold-jade corner ticks
                sb.Draw(pixel, new Vector2(portalCx - halfW, ry - 4f) - Main.screenPosition,
                    new Rectangle(0, 0, 1, 1), goldGlint * fade, 0f, Vector2.Zero, new Vector2(2f, 6f), SpriteEffects.None, 0f);
                sb.Draw(pixel, new Vector2(portalCx + halfW - 2f, ry - 4f) - Main.screenPosition,
                    new Rectangle(0, 0, 1, 1), goldGlint * fade, 0f, Vector2.Zero, new Vector2(2f, 6f), SpriteEffects.None, 0f);
            }
        }

        // 3. Four Hovering Obelisks (2 Grand + 2 Sentinel, 100% clear of all platforms & torches!)
        DrawHoveringObelisk(sb, _grandObBase, _grandObGlow, worldFeet, -308f, -214f, 0.0f, 6f, baseTint, alpha, time, low, flash, pixel);
        DrawHoveringObelisk(sb, _grandObBase, _grandObGlow, worldFeet, +292f, -214f, 1.8f, 6f, baseTint, alpha, time, low, flash, pixel);
        DrawHoveringObelisk(sb, _sentObBase, _sentObGlow, worldFeet, -404f, -228f, 3.1f, 5f, baseTint, alpha, time, low, flash, pixel);
        DrawHoveringObelisk(sb, _sentObBase, _sentObGlow, worldFeet, +388f, -228f, 4.7f, 5f, baseTint, alpha, time, low, flash, pixel);
    }

    private static void DrawHoveringObelisk(
        SpriteBatch sb,
        Texture2D baseTex,
        Texture2D glowTex,
        Vector2 worldFeet,
        float offsetX,
        float offsetY,
        float phase,
        float bobAmp,
        Color baseTint,
        float alpha,
        float time,
        bool low,
        float flash,
        Texture2D pixel)
    {
        if (!Alive(baseTex)) return;

        float bob = low ? 0f : Snap2(MathF.Sin(time * 1.15f + phase) * bobAmp);
        float obPulse = low ? 0.78f : 0.65f + 0.35f * MathF.Sin(time * 1.6f + phase);

        float cx = Snap2(worldFeet.X + offsetX);
        float cy = Snap2(worldFeet.Y + offsetY + bob);
        float drawLeft = cx - baseTex.Width * PixelScale * 0.5f;
        float drawTop = cy - baseTex.Height * PixelScale * 0.5f;
        float obBottom = cy + baseTex.Height * PixelScale * 0.5f;

        // Delicate emerald levitation energy tether below obelisk (stopping cleanly above lower platform at y=-114!)
        float tetherEnd = worldFeet.Y - 116f;
        if (tetherEnd > obBottom + 2f)
        {
            Color tetherCol = Additive(new Color(72, 246, 162), (0.18f + 0.14f * obPulse) * alpha * flash);
            sb.Draw(pixel, new Vector2(cx - 1f, obBottom) - Main.screenPosition,
                new Rectangle(0, 0, 1, 1), tetherCol, 0f, Vector2.Zero, new Vector2(2f, tetherEnd - obBottom), SpriteEffects.None, 0f);
            if (!low)
            {
                sb.Draw(pixel, new Vector2(cx - 7f, obBottom + 2f) - Main.screenPosition,
                    new Rectangle(0, 0, 1, 1), tetherCol * 0.65f, 0f, Vector2.Zero, new Vector2(14f, 2f), SpriteEffects.None, 0f);
            }
        }

        Vector2 pos = new Vector2(drawLeft, drawTop) - Main.screenPosition;
        sb.Draw(baseTex, pos, null, baseTint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);

        if (Alive(glowTex))
        {
            float gA = MathHelper.Clamp(obPulse * (0.68f + 0.32f * flash), 0.45f, 1f) * alpha;
            sb.Draw(glowTex, pos, null, Color.White * gA, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
        }
    }

    private static void EnsureTomb(GraphicsDevice gd)
    {
        if (Alive(_tombBase) && Alive(_tombGlow) && Alive(_grandObBase) && Alive(_grandObGlow) && Alive(_sentObBase) && Alive(_sentObGlow))
            return;

        DisposeTex(ref _tombBase);
        DisposeTex(ref _tombGlow);
        DisposeTex(ref _grandObBase);
        DisposeTex(ref _grandObGlow);
        DisposeTex(ref _sentObBase);
        DisposeTex(ref _sentObGlow);

        BakeTombPortal(gd);
        BakeObelisk(gd, GrandObW, GrandObH, isGrand: true, out _grandObBase, out _grandObGlow);
        BakeObelisk(gd, SentObW, SentObH, isGrand: false, out _sentObBase, out _sentObGlow);
    }

    private static void BakeTombPortal(GraphicsDevice gd)
    {
        var c = new PixelCanvas(TombW, TombH);
        int cx = 232; // Hall center (worldFeet.X - 8)

        // Curated Tomb palette: volcanic obsidian, imperial carved jade, rich chased gold inlay, gauss emerald accent
        Color ink = new(5, 10, 11);
        Color obsDark = new(13, 24, 26);
        Color obsMid = new(24, 44, 46);
        Color obsLit = new(44, 76, 76);

        Color jadeDeep = new(12, 50, 39);
        Color jadeMid = new(24, 96, 72);
        Color jadeLit = new(52, 162, 114);
        Color jadeRim = new(112, 224, 162);

        Color goldDark = new(106, 76, 22);
        Color goldMid = new(184, 138, 44);
        Color goldLit = new(242, 202, 94);
        Color goldSpec = new(255, 244, 186);

        Color voidDeep = new(5, 18, 16);
        Color voidMid = new(9, 34, 28);
        Color voidInner = new(16, 54, 42);

        Color emGlow = new(74, 246, 164);
        Color emHot = new(184, 255, 220);

        // 1. Flanking Recessed Obsidian Sanctum Colonnade (transforms empty pitch-black sides into a royal tomb hall!)
        // Upper gold-and-jade cornice frieze running across entire chamber beneath ceiling emerald line (y=10..24)
        c.Rect(2, 10, TombW - 4, 14, ink);
        c.Rect(3, 11, TombW - 6, 12, obsDark);
        c.Rect(3, 12, TombW - 6, 2, goldMid);
        c.Rect(3, 12, TombW - 6, 1, goldLit);
        c.Rect(3, 21, TombW - 6, 2, jadeMid);
        // Repeating stepped gold key-fret dentils along the upper cornice
        for (int kx = 10; kx < TombW - 14; kx += 12)
        {
            c.Rect(kx, 15, 8, 5, obsMid);
            c.Rect(kx + 1, 16, 6, 1, goldLit);
            c.Rect(kx + 1, 16, 1, 3, goldMid);
            c.Rect(kx + 6, 16, 1, 3, goldMid);
            c.Rect(kx + 3, 18, 2, 1, jadeLit);
        }

        // Far-left and far-right monumental obsidian boundary pilasters
        for (int side = 0; side < 2; side++)
        {
            int px = side == 0 ? 3 : TombW - 17;
            c.FramedPanel(px, 22, 14, 160, ink, obsDark, obsMid, obsLit);
            c.Rect(px + 3, 28, 2, 148, goldDark);
            c.Rect(px + 4, 28, 1, 148, goldLit);
            c.Rect(px + 9, 28, 2, 148, jadeDeep);
            c.Rect(px + 10, 28, 1, 148, jadeMid);
            for (int ny = 40; ny <= 156; ny += 28)
            {
                c.Rect(px + 2, ny, 10, 4, goldMid);
                c.Rect(px + 3, ny + 1, 8, 1, goldSpec);
                c.RectGlow(px + 6, ny + 6, 2, 10, emGlow * 0.72f);
            }
        }

        // Mid-height obsidian & gold circuit frieze across left/right flanks (aligns with blueprint MartianConduit at y=92..98)
        for (int side = 0; side < 2; side++)
        {
            int fx = side == 0 ? 17 : 326;
            int fw = 122;
            c.Rect(fx, 90, fw, 10, ink);
            c.Rect(fx, 91, fw, 8, obsDark);
            c.Rect(fx, 92, fw, 1, goldMid);
            c.Rect(fx, 97, fw, 1, goldDark);
            for (int gx = fx + 8; gx < fx + fw - 8; gx += 16)
            {
                c.Rect(gx, 94, 8, 2, jadeMid);
                c.RectGlow(gx + 2, 94, 4, 2, emGlow * 0.55f);
            }
        }

        // Recessed stepped alcoves & floor levitation plinths directly beneath the 4 hovering obelisks!
        int[] obXs = [82, 382, 34, 430]; // Grand (-308,+292) & Sentinel (-404,+388) in logical X
        for (int i = 0; i < obXs.Length; i++)
        {
            int ox = obXs[i];
            int halfAlc = i < 2 ? 26 : 16;
            // Subtle dark carved stepped backdrop alcove behind each obelisk
            c.Rect(ox - halfAlc, 26, halfAlc * 2, 144, obsDark * 0.58f);
            c.Rect(ox - halfAlc, 26, 2, 144, obsMid * 0.75f);
            c.Rect(ox + halfAlc - 2, 26, 2, 144, obsMid * 0.75f);
            c.Rect(ox - halfAlc + 2, 26, 1, 144, goldDark * 0.65f);
            c.Rect(ox + halfAlc - 3, 26, 1, 144, goldDark * 0.65f);

            // Stepped obsidian & gold levitation cradle plinth on the floor
            int pw = i < 2 ? 24 : 16;
            c.FramedPanel(ox - pw, 174, pw * 2, 10, ink, obsDark, obsMid, obsLit);
            c.FramedPanel(ox - pw + 5, 168, (pw - 5) * 2, 7, ink, jadeDeep, jadeMid, jadeLit);
            c.Rect(ox - pw + 6, 169, (pw - 6) * 2, 1, goldLit);
            c.RectGlow(ox - 6, 166, 12, 2, emGlow * 0.85f);
            c.RectGlow(ox - 3, 165, 6, 1, emHot);
        }

        // 2. FABULOUS JADE STEPPED PORTAL (Monumental 4-Tier Terraced Ziggurat Centerpiece, x=142..322, y=6..184!)
        // Tier 1: Wide Stepped Obsidian & Jade Plinth Stairs (y=162..184, halfW=92)
        DrawSteppedTier(c, cx, 164, 90, 20, ink, obsDark, obsMid, obsLit, goldDark, goldMid, goldLit);
        DrawSteppedTier(c, cx, 156, 82, 10, ink, jadeDeep, jadeMid, jadeLit, goldDark, goldMid, goldLit);

        // Tier 2: Lower Terraced Imperial Jade Gateway Pylons (y=110..158, halfW=76)
        DrawSteppedTier(c, cx, 110, 76, 48, ink, jadeDeep, jadeMid, jadeLit, goldDark, goldMid, goldLit);

        // Tier 3: Mid Setback Carved Jade & Obsidian Pylons (y=58..112, halfW=64)
        DrawSteppedTier(c, cx, 58, 64, 54, ink, obsDark, jadeDeep, jadeMid, goldDark, goldMid, goldLit);

        // Tier 4: Grand Stepped Ziggurat Lintel & Crowned Tri-Finial Apex (y=6..60)
        DrawSteppedTier(c, cx, 38, 54, 22, ink, jadeDeep, jadeMid, jadeLit, goldDark, goldMid, goldLit);
        DrawSteppedTier(c, cx, 24, 40, 16, ink, obsDark, jadeMid, jadeLit, goldDark, goldMid, goldSpec);
        DrawSteppedTier(c, cx, 14, 26, 12, ink, jadeDeep, jadeLit, jadeRim, goldDark, goldMid, goldSpec);
        // Crown tri-spire gold-and-jade apex crest
        c.Poly(ink, cx - 14, 15, cx - 8, 6, cx + 8, 6, cx + 14, 15);
        c.Poly(goldMid, cx - 11, 14, cx - 6, 7, cx + 6, 7, cx + 11, 14);
        c.Poly(goldSpec, cx - 7, 12, cx - 4, 8, cx + 4, 8, cx + 7, 12);
        c.Ellipse(cx, 12, 4, 4, ink);
        c.EllipseGlow(cx, 12, 3, 3, emGlow);
        c.SetGlow(cx, 11, emHot);

        // 3. Opulent Gold Inlay Filigree, Stepped Cartouches & Emerald Energy Channels on the Portal Pylons!
        for (int side = -1; side <= 1; side += 2)
        {
            // Outer stepped gold meander inlaid on Tier 2 lower pylons
            int p2x = side < 0 ? cx - 71 : cx + 45;
            c.Rect(p2x, 116, 26, 36, ink);
            c.Rect(p2x + 1, 117, 24, 34, obsDark);
            // Gold-inlaid recessed dynastic cartouche border
            DrawGoldCartouche(c, p2x + 3, 119, 20, 30, goldDark, goldMid, goldLit, goldSpec, jadeMid, emGlow);

            // Mid-tier gold geometric wing filigree & vertical emerald phase conduit on Tier 3
            int p3x = side < 0 ? cx - 58 : cx + 38;
            c.Rect(p3x, 64, 20, 42, ink);
            c.Rect(p3x + 1, 65, 18, 40, obsDark);
            DrawGoldCartouche(c, p3x + 3, 67, 14, 36, goldDark, goldMid, goldLit, goldSpec, jadeLit, emGlow);

            // Vertical stepped emerald conduit channel tracing the inner jamb edge from lintel to floor
            int jx = side < 0 ? cx - 40 : cx + 37;
            c.Rect(jx, 46, 3, 122, ink);
            c.Rect(jx + 1, 47, 1, 120, jadeDeep);
            c.RectGlow(jx + 1, 48, 1, 118, emGlow * 0.85f);

            // Gilded stepped shoulder wings crowning the Tier 3->4 setback
            int wx = side < 0 ? cx - 64 : cx + 52;
            c.Rect(wx, 54, 12, 4, ink);
            c.Rect(wx + 1, 55, 10, 2, goldLit);
            c.Rect(wx + (side < 0 ? 4 : 2), 51, 6, 4, ink);
            c.Rect(wx + (side < 0 ? 5 : 3), 52, 4, 2, goldSpec);
        }

        // Grand Lintel Gold Sunburst & Emerald Keystone Medallion (y=26..56)
        c.Rect(cx - 34, 42, 68, 12, ink);
        c.Rect(cx - 33, 43, 66, 10, obsDark);
        // Radiating inlaid gold chevron lines flanking the central keystone
        for (int k = 1; k <= 3; k++)
        {
            int ox = k * 9;
            c.Line(cx - ox, 44, cx - ox - 4, 48, goldLit, 1);
            c.Line(cx - ox - 4, 48, cx - ox, 52, goldMid, 1);
            c.Line(cx + ox, 44, cx + ox + 4, 48, goldLit, 1);
            c.Line(cx + ox + 4, 48, cx + ox, 52, goldMid, 1);
        }
        // Central gold-bezel emerald diamond keystone
        c.Poly(ink, cx, 36, cx + 11, 48, cx, 58, cx - 11, 48);
        c.Poly(goldMid, cx, 38, cx + 9, 48, cx, 56, cx - 9, 48);
        c.Poly(goldSpec, cx, 39, cx + 7, 48, cx, 55, cx - 7, 48);
        c.Poly(ink, cx, 41, cx + 6, 48, cx, 53, cx - 6, 48);
        c.PolyGlow(emGlow, cx, 42, cx + 5, 48, cx, 52, cx - 5, 48);
        c.PolyGlow(emHot, cx, 45, cx + 2, 48, cx, 50, cx - 2, 48);

        // 4. Stepped Dimensional Portal Aperture (x=196..268, y=60..176 -> velvety dark emerald-obsidian core!)
        // Outer chamfered gold-and-jade jamb frame
        c.Poly(ink, cx - 36, 176, cx - 36, 72, cx - 24, 60, cx + 24, 60, cx + 36, 72, cx + 36, 176);
        c.Poly(goldMid, cx - 35, 176, cx - 35, 73, cx - 23, 61, cx + 23, 61, cx + 35, 73, cx + 35, 176);
        c.Poly(ink, cx - 33, 176, cx - 33, 74, cx - 22, 63, cx + 22, 63, cx + 33, 74, cx + 33, 176);

        // Deep abyssal-emerald dimensional aperture (velvety dark behind player so foreground fights stay crystal clear!)
        c.Poly(voidDeep, cx - 31, 176, cx - 31, 75, cx - 21, 65, cx + 21, 65, cx + 31, 75, cx + 31, 176);
        c.Poly(voidMid, cx - 24, 168, cx - 24, 80, cx - 16, 72, cx + 16, 72, cx + 24, 80, cx + 24, 168);
        c.Poly(voidInner, cx - 15, 154, cx - 15, 88, cx - 9, 82, cx + 9, 82, cx + 15, 88, cx + 15, 154);

        // Crisp recessed geometric phase-circuit frame lines etched inside the portal void
        c.LineGlow(cx - 28, 76, cx - 20, 68, emGlow * 0.60f, 1);
        c.LineGlow(cx - 20, 68, cx + 20, 68, emGlow * 0.60f, 1);
        c.LineGlow(cx + 20, 68, cx + 28, 76, emGlow * 0.60f, 1);
        c.LineGlow(cx - 28, 76, cx - 28, 168, emGlow * 0.42f, 1);
        c.LineGlow(cx + 28, 76, cx + 28, 168, emGlow * 0.42f, 1);

        // Concentric stepped diamond phase-sigil glowing serenely in upper-mid portal heart
        c.LineGlow(cx, 88, cx + 16, 114, emGlow * 0.45f, 1);
        c.LineGlow(cx + 16, 114, cx, 140, emGlow * 0.45f, 1);
        c.LineGlow(cx, 140, cx - 16, 114, emGlow * 0.45f, 1);
        c.LineGlow(cx - 16, 114, cx, 88, emGlow * 0.45f, 1);
        c.PolyGlow(emGlow * 0.35f, cx, 100, cx + 8, 114, cx, 128, cx - 8, 114);

        // Stepped threshold altar floor stairs at base of portal (y=172..184)
        c.Rect(cx - 42, 174, 84, 10, ink);
        c.Rect(cx - 40, 175, 80, 4, obsMid);
        c.Rect(cx - 40, 175, 80, 1, goldMid);
        c.Rect(cx - 46, 179, 92, 5, obsDark);
        c.Rect(cx - 46, 179, 92, 1, jadeMid);

        // 5. Exact transparent cutouts respecting platforms & torches!
        // Lower left platform (world -408..-152, y=-112..-102 -> logical x=32..160, y=128..133)
        c.PunchClearRect(32, 128, 128, 6);
        // Lower right platform (world +136..+392, y=-112..-102 -> logical x=304..432, y=128..133)
        c.PunchClearRect(304, 128, 128, 6);
        // Upper center platform (world -248..+232, y=-224..-214 -> logical x=112..352, y=72..77)
        c.PunchClearRect(112, 72, 240, 6);
        // Torches (dx=70 & 100 -> logical x=112..120 & 352..360, y=144..152)
        c.PunchClearRect(111, 143, 10, 10);
        c.PunchClearRect(351, 143, 10, 10);

        c.Bake(gd, out _tombBase, out _tombGlow);
    }

    private static void DrawSteppedTier(
        PixelCanvas c,
        int cx,
        int topY,
        int halfW,
        int h,
        Color ink,
        Color dark,
        Color mid,
        Color lit,
        Color goldDark,
        Color goldMid,
        Color goldLit)
    {
        c.Rect(cx - halfW, topY, halfW * 2, h, ink);
        c.Rect(cx - halfW + 2, topY + 2, halfW * 2 - 4, h - 3, dark);
        c.Rect(cx - halfW + 4, topY + 2, halfW * 2 - 8, h - 5, mid);
        // Crisp chiseled jade top bevel & gold inlay cornice trim
        c.Rect(cx - halfW + 2, topY + 2, halfW * 2 - 4, 2, lit);
        c.Rect(cx - halfW + 1, topY + 4, halfW * 2 - 2, 2, goldMid);
        c.Rect(cx - halfW + 2, topY + 4, halfW * 2 - 4, 1, goldLit);
        c.Rect(cx - halfW + 2, topY + h - 2, halfW * 2 - 4, 1, goldDark);
        // Corner gold cap bosses
        c.Rect(cx - halfW + 1, topY + 1, 4, 4, goldLit);
        c.Rect(cx + halfW - 5, topY + 1, 4, 4, goldLit);
    }

    private static void DrawGoldCartouche(
        PixelCanvas c,
        int x, int y, int w, int h,
        Color goldDark, Color goldMid, Color goldLit, Color goldSpec,
        Color jadeFill, Color emGlow)
    {
        // Outer gold inlay border
        c.Rect(x, y, w, 1, goldLit);
        c.Rect(x, y + h - 1, w, 1, goldDark);
        c.Rect(x, y, 1, h, goldMid);
        c.Rect(x + w - 1, y, 1, h, goldMid);
        c.Set(x, y, goldSpec);
        c.Set(x + w - 1, y, goldSpec);

        // Recessed jade tablet inside gold frame
        c.Rect(x + 2, y + 2, w - 4, h - 4, jadeFill);
        // Stepped inner gold dynastic glyph motif
        int mx = x + w / 2;
        int my = y + h / 2;
        c.Rect(mx - 1, y + 5, 2, h - 10, goldDark);
        c.RectGlow(mx - 1, y + 6, 2, h - 12, emGlow * 0.78f);
        c.Rect(x + 4, my - 1, w - 8, 2, goldMid);
        c.Rect(x + 5, my - 1, w - 10, 1, goldSpec);
        c.Rect(x + 4, y + 5, w - 8, 1, goldLit);
        c.Rect(x + 4, y + h - 6, w - 8, 1, goldMid);
    }

    private static void BakeObelisk(GraphicsDevice gd, int w, int h, bool isGrand, out Texture2D baseTex, out Texture2D glowTex)
    {
        var c = new PixelCanvas(w, h);
        int cx = w / 2;

        Color ink = new(5, 10, 11);
        Color obsDark = new(14, 26, 28);
        Color obsMid = new(26, 50, 50);
        Color obsLit = new(48, 86, 82);

        Color jadeDeep = new(16, 66, 50);
        Color jadeLit = new(46, 148, 104);

        Color goldDark = new(112, 80, 22);
        Color goldMid = new(192, 146, 48);
        Color goldLit = new(246, 208, 98);
        Color goldSpec = new(255, 246, 192);

        Color emGlow = new(76, 248, 166);
        Color emHot = new(196, 255, 226);

        int pyrTop = 2;
        int pyrBot = isGrand ? 16 : 11;
        int shaftBot = isGrand ? 60 : 35;
        int tailTop = isGrand ? 64 : 38;
        int tailBot = h - 3;

        int topHalfW = isGrand ? 6 : 4;
        int botHalfW = isGrand ? 12 : 8;

        // 1. Gleaming Gold-Capped Pyramidion Apex
        c.Poly(ink, cx, pyrTop, cx + topHalfW + 2, pyrBot + 1, cx - topHalfW - 2, pyrBot + 1);
        c.Poly(goldDark, cx, pyrTop + 2, cx + topHalfW, pyrBot, cx - topHalfW, pyrBot);
        c.Poly(goldLit, cx, pyrTop + 2, cx + 1, pyrBot, cx - topHalfW + 1, pyrBot);
        c.Line(cx, pyrTop + 2, cx - topHalfW + 1, pyrBot - 1, goldSpec, 1);

        // 2. Tapered Beveled Obsidian & Jade Monolith Shaft
        c.Poly(ink,
            cx - topHalfW - 1, pyrBot,
            cx + topHalfW + 1, pyrBot,
            cx + botHalfW + 1, shaftBot,
            cx, shaftBot + (isGrand ? 9 : 6),
            cx - botHalfW - 1, shaftBot);

        c.Poly(obsDark,
            cx - topHalfW, pyrBot + 1,
            cx + topHalfW, pyrBot + 1,
            cx + botHalfW, shaftBot - 1,
            cx, shaftBot + (isGrand ? 7 : 4),
            cx - botHalfW, shaftBot - 1);

        // Left chiseled light facet + right shadow facet for crisp 3D monolithic bevel
        c.Poly(obsMid,
            cx - topHalfW + 1, pyrBot + 1,
            cx, pyrBot + 1,
            cx, shaftBot + (isGrand ? 5 : 3),
            cx - botHalfW + 1, shaftBot - 1);
        c.Line(cx - topHalfW + 1, pyrBot + 2, cx - botHalfW + 2, shaftBot - 2, obsLit, 1);

        // Recessed jade central channel
        int fluteW = isGrand ? 3 : 2;
        c.Rect(cx - fluteW, pyrBot + 3, fluteW * 2 + 1, shaftBot - pyrBot - 4, jadeDeep);
        c.Rect(cx - fluteW + 1, pyrBot + 4, Math.Max(1, fluteW * 2 - 1), shaftBot - pyrBot - 6, jadeLit);

        // Opulent Gold Inlay Collar Rings & Shoulder Brackets
        int[] collarYs = isGrand
            ? new[] { pyrBot, pyrBot + 12, pyrBot + 28, shaftBot - 4 }
            : new[] { pyrBot, pyrBot + 11, shaftBot - 3 };
        for (int i = 0; i < collarYs.Length; i++)
        {
            int cy = collarYs[i];
            float f = MathHelper.Clamp((cy - pyrBot) / (float)Math.Max(1, shaftBot - pyrBot), 0f, 1f);
            int hw = (int)MathF.Round(MathHelper.Lerp(topHalfW, botHalfW, f)) + 1;
            c.Rect(cx - hw, cy, hw * 2 + 1, 3, ink);
            c.Rect(cx - hw + 1, cy + 1, hw * 2 - 1, 1, goldLit);
            c.Set(cx - hw + 1, cy + 1, goldSpec);
            c.Set(cx + hw - 1, cy + 1, goldMid);
        }

        // Glowing Emerald Spine Conduit & Stepped Dynastic Glyphs
        c.RectGlow(cx - 1, pyrBot + 5, 2, shaftBot - pyrBot - 7, emGlow);
        c.RectGlow(cx, pyrBot + 7, 1, shaftBot - pyrBot - 11, emHot);
        if (isGrand)
        {
            for (int gy = pyrBot + 16; gy <= shaftBot - 10; gy += 12)
            {
                c.RectGlow(cx - 4, gy, 9, 2, emGlow * 0.9f);
                c.SetGlow(cx, gy, emHot);
            }
        }

        // 3. Detached Hovering Obsidian & Gold Tail-Crystal suspended beneath the main monolith!
        int tw = isGrand ? 6 : 4;
        c.Poly(ink, cx - tw, tailTop + 3, cx, tailTop, cx + tw, tailTop + 3, cx, tailBot);
        c.Poly(obsMid, cx - tw + 1, tailTop + 3, cx, tailTop + 1, cx + tw - 1, tailTop + 3, cx, tailBot - 2);
        c.Rect(cx - tw + 1, tailTop + 3, tw * 2 - 1, 1, goldLit);
        c.PolyGlow(emGlow, cx - 2, tailTop + 4, cx + 2, tailTop + 4, cx, tailBot - 3);
        c.SetGlow(cx, tailTop + 5, emHot);

        c.Bake(gd, out baseTex, out glowTex);
    }

    // =========================================================================
    // Compact Logical-Pixel Canvas Helper (1 logical pixel = 2x2 screen pixels)
    // =========================================================================

    private sealed class PixelCanvas
    {
        public readonly int W;
        public readonly int H;
        private readonly Color[] _base;
        private readonly Color[] _glow;
        private bool _hasGlow;

        public PixelCanvas(int w, int h)
        {
            W = w;
            H = h;
            _base = new Color[w * h];
            _glow = new Color[w * h];
        }

        public void Set(int x, int y, Color col)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            _base[y * W + x] = col;
        }

        public void SetGlow(int x, int y, Color col)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            _glow[y * W + x] = col;
            _hasGlow = true;
        }

        public void Rect(int x, int y, int w, int h, Color col)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(W, x + w);
            int y1 = Math.Min(H, y + h);
            for (int yy = y0; yy < y1; yy++)
            {
                int row = yy * W;
                for (int xx = x0; xx < x1; xx++)
                    _base[row + xx] = col;
            }
        }

        public void RectGlow(int x, int y, int w, int h, Color col)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(W, x + w);
            int y1 = Math.Min(H, y + h);
            for (int yy = y0; yy < y1; yy++)
            {
                int row = yy * W;
                for (int xx = x0; xx < x1; xx++)
                    _glow[row + xx] = col;
            }
            if (x0 < x1 && y0 < y1)
                _hasGlow = true;
        }

        public void RectClearGlow(int x, int y, int w, int h)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(W, x + w);
            int y1 = Math.Min(H, y + h);
            for (int yy = y0; yy < y1; yy++)
            {
                int row = yy * W;
                for (int xx = x0; xx < x1; xx++)
                    _glow[row + xx] = Color.Transparent;
            }
        }

        public void PunchClearRect(int x, int y, int w, int h)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(W, x + w);
            int y1 = Math.Min(H, y + h);
            for (int yy = y0; yy < y1; yy++)
            {
                int row = yy * W;
                for (int xx = x0; xx < x1; xx++)
                {
                    _base[row + xx] = Color.Transparent;
                    _glow[row + xx] = Color.Transparent;
                }
            }
        }

        public void FramedPanel(int x, int y, int w, int h, Color ink, Color dark, Color mid, Color lit)
        {
            Rect(x, y, w, h, ink);
            if (w <= 2 || h <= 2) return;
            Rect(x + 1, y + 1, w - 2, h - 2, mid);
            Rect(x + 1, y + 1, w - 2, 1, lit);
            Rect(x + 1, y + 1, 1, h - 2, lit);
            Rect(x + 1, y + h - 2, w - 2, 1, dark);
            Rect(x + w - 2, y + 1, 1, h - 2, dark);
        }

        public void Ellipse(int cx, int cy, int rx, int ry, Color col)
        {
            if (rx <= 0 || ry <= 0) return;
            float invRx2 = 1f / (rx * rx);
            float invRy2 = 1f / (ry * ry);
            int y0 = Math.Max(0, cy - ry);
            int y1 = Math.Min(H - 1, cy + ry);
            int x0 = Math.Max(0, cx - rx);
            int x1 = Math.Min(W - 1, cx + rx);
            for (int y = y0; y <= y1; y++)
            {
                float dy2 = (y - cy) * (y - cy) * invRy2;
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    if ((x - cx) * (x - cx) * invRx2 + dy2 <= 1f)
                        _base[row + x] = col;
                }
            }
        }

        public void EllipseGlow(int cx, int cy, int rx, int ry, Color col)
        {
            if (rx <= 0 || ry <= 0) return;
            float invRx2 = 1f / (rx * rx);
            float invRy2 = 1f / (ry * ry);
            int y0 = Math.Max(0, cy - ry);
            int y1 = Math.Min(H - 1, cy + ry);
            int x0 = Math.Max(0, cx - rx);
            int x1 = Math.Min(W - 1, cx + rx);
            for (int y = y0; y <= y1; y++)
            {
                float dy2 = (y - cy) * (y - cy) * invRy2;
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    if ((x - cx) * (x - cx) * invRx2 + dy2 <= 1f)
                        _glow[row + x] = col;
                }
            }
            _hasGlow = true;
        }

        public void EllipseClearGlow(int cx, int cy, int rx, int ry)
        {
            if (rx <= 0 || ry <= 0) return;
            float invRx2 = 1f / (rx * rx);
            float invRy2 = 1f / (ry * ry);
            int y0 = Math.Max(0, cy - ry);
            int y1 = Math.Min(H - 1, cy + ry);
            int x0 = Math.Max(0, cx - rx);
            int x1 = Math.Min(W - 1, cx + rx);
            for (int y = y0; y <= y1; y++)
            {
                float dy2 = (y - cy) * (y - cy) * invRy2;
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    if ((x - cx) * (x - cx) * invRx2 + dy2 <= 1f)
                        _glow[row + x] = Color.Transparent;
                }
            }
        }

        public void EllipseRing(int cx, int cy, int rx, int ry, int thickness, Color col)
        {
            int irx = Math.Max(1, rx - thickness);
            int iry = Math.Max(1, ry - thickness);
            float oRx2 = 1f / (rx * rx);
            float oRy2 = 1f / (ry * ry);
            float iRx2 = 1f / (irx * irx);
            float iRy2 = 1f / (iry * iry);
            int y0 = Math.Max(0, cy - ry);
            int y1 = Math.Min(H - 1, cy + ry);
            int x0 = Math.Max(0, cx - rx);
            int x1 = Math.Min(W - 1, cx + rx);
            for (int y = y0; y <= y1; y++)
            {
                int dy = y - cy;
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    int dx = x - cx;
                    if (dx * dx * oRx2 + dy * dy * oRy2 <= 1f && dx * dx * iRx2 + dy * dy * iRy2 >= 0.92f)
                        _base[row + x] = col;
                }
            }
        }

        public void EllipseRingClearGlow(int cx, int cy, int rx, int ry, int thickness, Color col)
        {
            int irx = Math.Max(1, rx - thickness);
            int iry = Math.Max(1, ry - thickness);
            float oRx2 = 1f / (rx * rx);
            float oRy2 = 1f / (ry * ry);
            float iRx2 = 1f / (irx * irx);
            float iRy2 = 1f / (iry * iry);
            int y0 = Math.Max(0, cy - ry);
            int y1 = Math.Min(H - 1, cy + ry);
            int x0 = Math.Max(0, cx - rx);
            int x1 = Math.Min(W - 1, cx + rx);
            for (int y = y0; y <= y1; y++)
            {
                int dy = y - cy;
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    int dx = x - cx;
                    if (dx * dx * oRx2 + dy * dy * oRy2 <= 1f && dx * dx * iRx2 + dy * dy * iRy2 >= 0.92f)
                    {
                        _base[row + x] = col;
                        _glow[row + x] = Color.Transparent;
                    }
                }
            }
        }

        public int PointedArchHalfSpan(int y, int archTopY, int halfW, int archH)
        {
            if (y < archTopY) return 0;
            if (y >= archTopY + archH) return halfW;
            float t = (y - archTopY) / (float)Math.Max(1, archH);
            // Smooth Gothic pointed ogive profile
            float s = MathF.Sqrt(MathHelper.Clamp(t * (2f - t), 0f, 1f));
            return (int)MathF.Round(halfW * (0.25f * t + 0.75f * s));
        }

        public void PointedArch(int cx, int topY, int halfW, int totalH, int archH, Color col)
        {
            int y0 = Math.Max(0, topY);
            int y1 = Math.Min(H, topY + totalH);
            for (int y = y0; y < y1; y++)
            {
                int span = PointedArchHalfSpan(y, topY, halfW, archH);
                if (span <= 0) continue;
                int x0 = Math.Max(0, cx - span);
                int x1 = Math.Min(W - 1, cx + span);
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                    _base[row + x] = col;
            }
        }

        public void Line(int x0, int y0, int x1, int y1, Color col, int thickness)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int steps = Math.Max(1, Math.Max(dx, dy));
            int half = thickness / 2;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(MathHelper.Lerp(x0, x1, t));
                int y = (int)MathF.Round(MathHelper.Lerp(y0, y1, t));
                if (thickness <= 1)
                    Set(x, y, col);
                else
                    Rect(x - half, y - half, thickness, thickness, col);
            }
        }

        public void LineGlow(int x0, int y0, int x1, int y1, Color col, int thickness)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int steps = Math.Max(1, Math.Max(dx, dy));
            int half = thickness / 2;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(MathHelper.Lerp(x0, x1, t));
                int y = (int)MathF.Round(MathHelper.Lerp(y0, y1, t));
                if (thickness <= 1)
                    SetGlow(x, y, col);
                else
                    RectGlow(x - half, y - half, thickness, thickness, col);
            }
        }

        public void LineClearGlow(int x0, int y0, int x1, int y1)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int steps = Math.Max(1, Math.Max(dx, dy));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(MathHelper.Lerp(x0, x1, t));
                int y = (int)MathF.Round(MathHelper.Lerp(y0, y1, t));
                if ((uint)x < (uint)W && (uint)y < (uint)H)
                    _glow[y * W + x] = Color.Transparent;
            }
        }

        public void Poly(Color col, params int[] xy) => FillPoly(_base, col, xy);

        public void PolyGlow(Color col, params int[] xy)
        {
            FillPoly(_glow, col, xy);
            _hasGlow = true;
        }

        private void FillPoly(Color[] buffer, Color col, int[] xy)
        {
            if (xy.Length < 6) return;
            int top = H;
            int bot = -1;
            for (int i = 1; i < xy.Length; i += 2)
            {
                if (xy[i] < top) top = xy[i];
                if (xy[i] > bot) bot = xy[i];
            }
            top = Math.Max(0, top);
            bot = Math.Min(H, bot);

            Span<float> hits = stackalloc float[xy.Length / 2];
            for (int y = top; y < bot; y++)
            {
                int count = 0;
                for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                {
                    int ay = xy[i + 1];
                    int zy = xy[j + 1];
                    if ((ay <= y) == (zy <= y)) continue;
                    float x = xy[i] + (xy[j] - xy[i]) * ((y + 0.5f - ay) / (zy - ay));
                    int at = count++;
                    while (at > 0 && hits[at - 1] > x)
                    {
                        hits[at] = hits[at - 1];
                        at--;
                    }
                    hits[at] = x;
                }
                int row = y * W;
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int x0 = Math.Max(0, (int)MathF.Round(hits[i]));
                    int x1 = Math.Min(W, (int)MathF.Round(hits[i + 1]));
                    for (int x = x0; x < x1; x++)
                        buffer[row + x] = col;
                }
            }
        }

        public void Bake(GraphicsDevice gd, out Texture2D baseTex, out Texture2D glowTex)
        {
            baseTex = new Texture2D(gd, W, H);
            baseTex.SetData(_base);

            if (_hasGlow)
            {
                glowTex = new Texture2D(gd, W, H);
                glowTex.SetData(_glow);
            }
            else
            {
                glowTex = null;
            }
        }
    }
}
