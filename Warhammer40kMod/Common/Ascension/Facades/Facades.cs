using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Original runtime pixel-art architectural facade layer enhancing the Gothic City (site 0)
/// and Ornate Cathedral (site 1) landmarks in world space (behind actors, aligned to Conquest.Site).
/// Uses cached procedural Texture2D assets built on Terraria's 2x2 logical pixel grid (scale 2f)
/// to keep draw calls low and silhouettes razor-sharp without ever obscuring actors or faking collision.
/// </summary>
internal static class Facades
{
    private const float PixelScale = 2f;
    private const float FrustumPad = 240f;

    // Shared procedural additive light textures
    private static Texture2D _glowDiscTex;
    private static Texture2D _lightShaftTex;

    // Site 0: Gothic City textures
    private static Texture2D _cityTowerTex;
    private static Texture2D _gearLargeTex;
    private static Texture2D _gearMedTex;
    private static Texture2D _gearSmallTex;
    private static Texture2D _handHourTex;
    private static Texture2D _handMinTex;
    private static Texture2D _bannerCityTex;
    private static Texture2D _cityBridgeTrussTex;
    private static Texture2D _lampTex;
    private static Texture2D _cityVaultArchTex;
    private static Texture2D _cityPierTrimTex;

    // Site 1: Ornate Cathedral textures
    private static Texture2D _roseWindowTex;
    private static Texture2D _roseGlowTex;
    private static Texture2D _cathedralLancetWarmTex;
    private static Texture2D _cathedralLancetCoolTex;
    private static Texture2D _cathedralColumnTex;
    private static Texture2D _cathedralVaultRibTex;
    private static Texture2D _cathedralSanctuaryTex;
    private static Texture2D _cathedralBalconyTex;
    private static Texture2D _cathedralCryptArchTex;
    private static Texture2D _bannerCathedralTex;

    private static bool _initialized;

    // Curated Gothic City palette (3-value storm slate + imperial antique gold + warm lantern amber)
    private static readonly Color CityInk = new(11, 12, 19);
    private static readonly Color CityRecess = new(18, 22, 34);
    private static readonly Color CityStoneDark = new(38, 44, 60);
    private static readonly Color CityStoneMid = new(68, 77, 98);
    private static readonly Color CityStoneLit = new(116, 128, 152);
    private static readonly Color IronDark = new(24, 28, 38);
    private static readonly Color IronMid = new(48, 56, 72);
    private static readonly Color IronLit = new(94, 106, 128);
    private static readonly Color GoldShadow = new(112, 72, 26);
    private static readonly Color GoldMid = new(194, 142, 52);
    private static readonly Color GoldLit = new(246, 204, 96);
    private static readonly Color GoldSpec = new(255, 244, 188);
    private static readonly Color AmberDeep = new(168, 86, 28);
    private static readonly Color AmberMid = new(238, 154, 52);
    private static readonly Color AmberHot = new(255, 224, 132);
    private static readonly Color CrimsonDark = new(86, 20, 34);
    private static readonly Color CrimsonMid = new(146, 34, 50);
    private static readonly Color CrimsonLit = new(198, 58, 70);

    // Curated Ornate Cathedral palette (warm cream marble + sunlit gilt + jewel stained glass)
    private static readonly Color CathInk = new(18, 12, 24);
    private static readonly Color CathPlumDark = new(38, 26, 46);
    private static readonly Color MarbleDark = new(92, 80, 92);
    private static readonly Color MarbleMid = new(158, 144, 142);
    private static readonly Color MarbleLit = new(218, 206, 190);
    private static readonly Color MarbleSpec = new(246, 238, 222);
    private static readonly Color RubyDark = new(108, 22, 44);
    private static readonly Color RubyMid = new(196, 46, 74);
    private static readonly Color RubyLit = new(250, 114, 128);
    private static readonly Color SapphireDark = new(26, 48, 108);
    private static readonly Color SapphireMid = new(54, 112, 206);
    private static readonly Color SapphireLit = new(126, 200, 255);
    private static readonly Color AmethystDark = new(66, 30, 102);
    private static readonly Color AmethystMid = new(132, 66, 184);
    private static readonly Color AmethystLit = new(210, 138, 255);

    /// <summary>
    /// Releases all cached procedural Texture2D instances. Must be called on the main thread during unload.
    /// </summary>
    public static void Unload()
    {
        DisposeTex(ref _glowDiscTex);
        DisposeTex(ref _lightShaftTex);

        DisposeTex(ref _cityTowerTex);
        DisposeTex(ref _gearLargeTex);
        DisposeTex(ref _gearMedTex);
        DisposeTex(ref _gearSmallTex);
        DisposeTex(ref _handHourTex);
        DisposeTex(ref _handMinTex);
        DisposeTex(ref _bannerCityTex);
        DisposeTex(ref _cityBridgeTrussTex);
        DisposeTex(ref _lampTex);
        DisposeTex(ref _cityVaultArchTex);
        DisposeTex(ref _cityPierTrimTex);

        DisposeTex(ref _roseWindowTex);
        DisposeTex(ref _roseGlowTex);
        DisposeTex(ref _cathedralLancetWarmTex);
        DisposeTex(ref _cathedralLancetCoolTex);
        DisposeTex(ref _cathedralColumnTex);
        DisposeTex(ref _cathedralVaultRibTex);
        DisposeTex(ref _cathedralSanctuaryTex);
        DisposeTex(ref _cathedralBalconyTex);
        DisposeTex(ref _cathedralCryptArchTex);
        DisposeTex(ref _bannerCathedralTex);

        _initialized = false;
    }

    private static void DisposeTex(ref Texture2D tex)
    {
        Texture2D local = tex;
        tex = null;
        if (!Main.dedServ && local != null && !local.IsDisposed)
            local.Dispose();
    }

    /// <summary>
    /// Draws the Gothic City (site 0) or Ornate Cathedral (site 1) architectural facade layer
    /// in world coordinates using an already-begun game-zoom PointClamp SpriteBatch (before actors).
    /// </summary>
    internal static void Draw(SpriteBatch sb, int site, Vector2 worldFeet, float opacity)
    {
        if (Main.dedServ || Main.gameMenu || sb == null)
            return;
        if (site != 0 && site != 1)
            return;
        if (worldFeet == Vector2.Zero || !float.IsFinite(worldFeet.X) || !float.IsFinite(worldFeet.Y))
            return;
        if (!VistasOptions.AtmosphericsEnabled || VistasOptions.IntensityScale <= 0.01f)
            return;

        float alpha = MathHelper.Clamp(opacity, 0f, 1f);
        if (alpha <= 0.005f)
            return;

        // Frustum cull the entire landmark facade envelope before touching textures.
        float viewLeft = Main.screenPosition.X - FrustumPad;
        float viewRight = Main.screenPosition.X + Main.screenWidth + FrustumPad;
        float viewTop = Main.screenPosition.Y - FrustumPad;
        float viewBottom = Main.screenPosition.Y + Main.screenHeight + FrustumPad;

        if (worldFeet.X + 760f < viewLeft || worldFeet.X - 760f > viewRight ||
            worldFeet.Y + 240f < viewTop || worldFeet.Y - 600f > viewBottom)
            return;

        if (!EnsureTextures())
            return;

        bool low = VistasOptions.LowEffects;
        float intensity = MathHelper.Clamp(VistasOptions.IntensityScale, 0.35f, 1f);
        float glowScale = VistasOptions.FlashScale * intensity * (low ? 0.48f : 1f);
        float time = Main.GameUpdateCount / 60f;

        Vector2 feet = new(Snap2(worldFeet.X), Snap2(worldFeet.Y));

        if (site == 0)
            DrawGothicCity(sb, feet, alpha, time, low, glowScale, viewLeft, viewRight, viewTop, viewBottom);
        else
            DrawOrnateCathedral(sb, feet, alpha, time, low, glowScale, viewLeft, viewRight, viewTop, viewBottom);
    }

    // =========================================================================
    // SITE 0: GOTHIC CITY — CLOCK TOWER, TRACERY, TRUSSES, BANNERS & LAMPS
    // =========================================================================

    private static void DrawGothicCity(
        SpriteBatch sb,
        Vector2 feet,
        float alpha,
        float time,
        bool low,
        float glowScale,
        float viewLeft,
        float viewRight,
        float viewTop,
        float viewBottom)
    {
        Color tint = Color.White * alpha;

        // 1. Sub-street vaulted stone viaduct arches framing each underpass torch bay
        // Underpass torches sit at dx = 50, 62, 74, 86, 98, 110, 122 relative to arrival dx = 84:
        // pixel X offsets = -544, -352, -160, +32, +224, +416, +608; Y = +32..+184.
        if (feet.Y + 190f >= viewTop && feet.Y + 24f <= viewBottom)
        {
            Color vaultTint = Color.White * (alpha * 0.72f);
            for (int bay = -3; bay <= 3; bay++)
            {
                float bx = feet.X + 32f + bay * 192f - 96f;
                if (bx + 192f < viewLeft || bx > viewRight)
                    continue;
                DrawTex(sb, _cityVaultArchTex, bx, feet.Y + 32f, vaultTint);
            }
        }

        // 2. Flanking West & East stairwell plaza-facing carved stone edge trims (non-blocking!)
        // Left stair tower right face is at dx = 57 right edge (-424); right stair tower left face is at dx = 110 left edge (+408).
        if (feet.X - 420f >= viewLeft && feet.X - 456f <= viewRight)
        {
            DrawTex(sb, _cityPierTrimTex, feet.X - 454f, feet.Y - 304f, tint);
            DrawWavingBanner(sb, _bannerCityTex, feet.X - 442f, feet.Y - 216f, alpha * 0.94f, time, 0.4f, low);
            DrawGlowingLamp(sb, feet.X - 434f, feet.Y - 118f, alpha, time, 1.1f, low, glowScale);
        }
        if (feet.X + 444f >= viewLeft && feet.X + 404f <= viewRight)
        {
            DrawTexFlipped(sb, _cityPierTrimTex, feet.X + 410f, feet.Y - 304f, tint);
            DrawWavingBanner(sb, _bannerCityTex, feet.X + 428f, feet.Y - 216f, alpha * 0.94f, time, 1.9f, low);
            DrawGlowingLamp(sb, feet.X + 422f, feet.Y - 118f, alpha, time, 2.7f, low, glowScale);
        }

        // 3. Central Gothic Clock Belfry Tower Facade (X = -136..+136, Y = -528..0)
        if (feet.X + 160f >= viewLeft && feet.X - 160f <= viewRight &&
            feet.Y + 16f >= viewTop && feet.Y - 540f <= viewBottom)
        {
            // Back glow softly illuminating the upper stained glass & clockwork heart
            if (!low)
            {
                float pulse = 0.84f + 0.16f * MathF.Sin(time * 1.4f);
                DrawAdditiveGlow(sb, feet.X, feet.Y - 418f, 184f, 128f, AmberMid, 0.14f * alpha * glowScale * pulse);
                DrawAdditiveGlow(sb, feet.X, feet.Y - 294f, 164f, 164f, GoldMid, 0.16f * alpha * glowScale * pulse);
                DrawAdditiveGlow(sb, feet.X, feet.Y - 160f, 92f, 96f, AmberMid, 0.14f * alpha * glowScale * pulse);
                // Warm interior glow behind left & right Gothic lancet windows
                DrawAdditiveGlow(sb, feet.X - 76f, feet.Y - 164f, 68f, 92f, AmberMid, 0.16f * alpha * glowScale * pulse);
                DrawAdditiveGlow(sb, feet.X + 76f, feet.Y - 164f, 68f, 92f, AmberMid, 0.16f * alpha * glowScale * pulse);
            }

            // Main sculpted Gothic stone tower facade (portal, lancets, pilasters, clock surround, belfry crown)
            DrawTex(sb, _cityTowerTex, feet.X - 136f, feet.Y - 528f, tint);

            // Animated interlocking golden clockwork gears!
            float gearSpeed = low ? 0.14f : 0.36f;
            float baseAngle = time * gearSpeed;

            // A. Exposed escapement clockwork niche (cleanly inside arched cavity X = [-34..+34], Y = [-196..-120])
            DrawRotatedTex(sb, _gearMedTex, feet.X - 6f, feet.Y - 154f, baseAngle * 1.25f, tint);
            DrawRotatedTex(sb, _gearSmallTex, feet.X + 18f, feet.Y - 138f, -baseAngle * 2.0f + 0.45f, tint);
            DrawRotatedTex(sb, _gearSmallTex, feet.X + 14f, feet.Y - 170f, -baseAngle * 2.0f + 0.15f, tint);

            // B. Skeletonized Great Clock Face (centered at X = 0, Y = -294, outer bezel radius 70px, inner cavity 46px)
            Vector2 clockCenter = new(feet.X, feet.Y - 294f);
            Color innerGearTint = new Color(224, 206, 178) * (alpha * 0.90f);
            // Flanking secondary meshing brass pinions cleanly inside the midnight skeleton cavity (never covering numerals)
            DrawRotatedTex(sb, _gearSmallTex, clockCenter.X - 18f, clockCenter.Y - 16f, -baseAngle * 1.15f + 0.3f, innerGearTint);
            DrawRotatedTex(sb, _gearSmallTex, clockCenter.X + 18f, clockCenter.Y + 16f, -baseAngle * 1.15f + 1.1f, innerGearTint);
            // Grand central golden drive cogwheel
            DrawRotatedTex(sb, _gearLargeTex, clockCenter.X, clockCenter.Y, baseAngle * 0.55f, tint);

            // C. Ornate Gothic Clock Hands (starting at a stately ~10:10 angle, advancing smoothly)
            float hourAngle = -0.96f + time * (low ? 0.008f : 0.022f);
            float minAngle = 0.88f + time * (low ? 0.045f : 0.16f);
            DrawClockHand(sb, _handHourTex, clockCenter, hourAngle, 23f, tint);
            DrawClockHand(sb, _handMinTex, clockCenter, minAngle, 31f, tint);
            // Central gilded axle pinion cap
            DrawRotatedTex(sb, _gearSmallTex, clockCenter.X, clockCenter.Y, -baseAngle * 1.1f, tint, 0.58f);

            // D. Royal Crimson & Gold Imperial Gothic Banners centered cleanly along the outer stone pilasters
            DrawWavingBanner(sb, _bannerCityTex, feet.X - 122f, feet.Y - 210f, alpha, time, 0.0f, low);
            DrawWavingBanner(sb, _bannerCityTex, feet.X + 122f, feet.Y - 210f, alpha, time, 1.4f, low);
            DrawWavingBanner(sb, _bannerCityTex, feet.X - 122f, feet.Y - 364f, alpha, time, 2.2f, low);
            DrawWavingBanner(sb, _bannerCityTex, feet.X + 122f, feet.Y - 364f, alpha, time, 3.1f, low);

            // E. Warm glowing Gothic wall lanterns flanking the portal arch & upper clock piers
            DrawGlowingLamp(sb, feet.X - 104f, feet.Y - 96f, alpha, time, 0.3f, low, glowScale);
            DrawGlowingLamp(sb, feet.X + 104f, feet.Y - 96f, alpha, time, 1.8f, low, glowScale);
            DrawGlowingLamp(sb, feet.X - 122f, feet.Y - 270f, alpha, time, 2.5f, low, glowScale);
            DrawGlowingLamp(sb, feet.X + 122f, feet.Y - 270f, alpha, time, 3.6f, low, glowScale);
        }

        // 4. Wrought-Iron Gothic Under-Trusses & Hanging Lanterns curing the "floating line" bridges!
        // Lower-left bridge: dx = 60..77 -> X = -392..-104, Y = -112 (underside at Y = -104)
        DrawCityBridgeTruss(sb, feet.X - 392f, feet.X - 104f, feet.Y - 104f, alpha, time, low, glowScale, viewLeft, viewRight, 0.5f);
        // Lower-right bridge: dx = 90..107 -> X = +88..+376, Y = -112 (underside at Y = -104)
        DrawCityBridgeTruss(sb, feet.X + 88f, feet.X + 376f, feet.Y - 104f, alpha, time, low, glowScale, viewLeft, viewRight, 2.1f);
        // Middle bridge: dx = 68..99 -> X = -264..+248, Y = -224 (underside at Y = -216)
        DrawCityBridgeTruss(sb, feet.X - 264f, feet.X + 248f, feet.Y - 216f, alpha, time, low, glowScale, viewLeft, viewRight, 3.4f);
    }

    private static void DrawCityBridgeTruss(
        SpriteBatch sb,
        float startX,
        float endX,
        float underY,
        float alpha,
        float time,
        bool low,
        float glowScale,
        float viewLeft,
        float viewRight,
        float phase)
    {
        if (endX < viewLeft || startX > viewRight)
            return;

        Color tint = Color.White * (alpha * 0.94f);
        const float modW = 64f;
        float x = startX;
        while (x < endX - 1f)
        {
            float rem = endX - x;
            int srcW = Math.Clamp((int)MathF.Round(MathF.Min(modW, rem) / PixelScale), 1, _cityBridgeTrussTex.Width);
            Rectangle src = new(0, 0, srcW, _cityBridgeTrussTex.Height);
            sb.Draw(_cityBridgeTrussTex, new Vector2(Snap2(x), Snap2(underY)) - Main.screenPosition,
                src, tint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
            x += modW;
        }

        // Hanging warm glowing gothic iron lamps suspended cleanly beneath the outer bridge spans
        float span = endX - startX;
        if (span >= 240f)
        {
            DrawGlowingLamp(sb, startX + 76f, underY + 12f, alpha, time, phase, low, glowScale);
            DrawGlowingLamp(sb, endX - 76f, underY + 12f, alpha, time, phase + 1.5f, low, glowScale);
        }
    }

    // =========================================================================
    // SITE 1: ORNATE CATHEDRAL — ROSE WINDOW, LANCETS, LIGHT SHAFTS & COLUMNS
    // =========================================================================

    private static void DrawOrnateCathedral(
        SpriteBatch sb,
        Vector2 feet,
        float alpha,
        float time,
        bool low,
        float glowScale,
        float viewLeft,
        float viewRight,
        float viewTop,
        float viewBottom)
    {
        Color tint = Color.White * alpha;

        // 1. Sub-nave vaulted marble crypt arches framing the 7 crypt torches
        // Crypt torches at dx = 56, 66, 76, 86, 96, 106, 116 relative to arrival dx = 86:
        // X offsets = -480, -320, -160, 0, +160, +320, +480; Y = +32..+188.
        if (feet.Y + 196f >= viewTop && feet.Y + 24f <= viewBottom)
        {
            Color cryptTint = Color.White * (alpha * 0.70f);
            for (int bay = -3; bay <= 3; bay++)
            {
                float bx = feet.X + bay * 160f - 80f;
                if (bx + 160f < viewLeft || bx > viewRight)
                    continue;
                DrawTex(sb, _cathedralCryptArchTex, bx, feet.Y + 32f, cryptTint);
            }
        }

        // 2. Four Tall Pointed Gothic Stained-Glass Lancet Windows in the Nave Bays
        // Bays centered at X = -320, -192, +192, +320 (cleanly between GoldBrick columns at +-384, +-256, +-128).
        float[] lancetOffsets = [-320f, -192f, 192f, 320f];
        for (int i = 0; i < lancetOffsets.Length; i++)
        {
            float lx = feet.X + lancetOffsets[i];
            if (lx + 60f < viewLeft || lx - 60f > viewRight)
                continue;

            bool inner = i == 1 || i == 2;
            Texture2D lancetTex = inner ? _cathedralLancetWarmTex : _cathedralLancetCoolTex;
            DrawTex(sb, lancetTex, lx - 44f, feet.Y - 404f, tint);

            if (!low)
            {
                float shimmer = 0.85f + 0.15f * MathF.Sin(time * 0.9f + i * 1.3f);
                Color glowCol = inner ? RubyMid : SapphireMid;
                DrawAdditiveGlow(sb, lx, feet.Y - 264f, 108f, 224f, glowCol, 0.11f * alpha * glowScale * shimmer);
                DrawAdditiveGlow(sb, lx, feet.Y - 350f, 76f, 76f, GoldLit, 0.13f * alpha * glowScale * shimmer);
            }
        }

        // 3. Six Carved Fluted Marble & Gold Gothic Columns (aligned to exact GoldBrick pillars!)
        // Drawn BEFORE the Rose Window so the grand carved marble oculus crowns the inner piers (X = +-128) cleanly
        // without columns slicing across the stained-glass rose petals!
        float[] colOffsets = [-384f, -256f, -128f, 128f, 256f, 384f];
        for (int i = 0; i < colOffsets.Length; i++)
        {
            float cx = feet.X + colOffsets[i];
            if (cx + 28f < viewLeft || cx - 28f > viewRight)
                continue;
            DrawTex(sb, _cathedralColumnTex, cx - 20f, feet.Y - 416f, tint);
        }

        // 4. Ground-Level Carved Sanctuary Reredos Alcove (X = -112..+112, Y = -96..0)
        // Calm dark recessed plum-marble arches behind the player and entrance signpost for high contrast.
        if (feet.X + 120f >= viewLeft && feet.X - 120f <= viewRight)
            DrawTex(sb, _cathedralSanctuaryTex, feet.X - 112f, feet.Y - 96f, tint);

        // 5. GRAND CATHEDRAL ROSE WINDOW (centered at X = 0, Y = -216, diameter 300px matching tile rose radius!)
        if (feet.X + 170f >= viewLeft && feet.X - 170f <= viewRight &&
            feet.Y - 56f >= viewTop && feet.Y - 376f <= viewBottom)
        {
            Vector2 roseTopLeft = new(feet.X - 150f, feet.Y - 366f);
            DrawTex(sb, _roseWindowTex, roseTopLeft.X, roseTopLeft.Y, tint);

            // Soft breathing stained-glass sunlight bloom through the jewel petals
            float breath = low ? 0.72f : 0.78f + 0.22f * MathF.Sin(time * 0.85f);
            float roseBloom = (low ? 0.12f : 0.24f) * alpha * glowScale * breath;
            if (roseBloom > 0.005f)
                DrawTex(sb, _roseGlowTex, roseTopLeft.X, roseTopLeft.Y, new Color(255, 255, 255, 0) * roseBloom);
        }

        // 6. Pointed Gothic Ceiling Vault Ribs springing cleanly between every pair of columns (Y = -416..-360)
        if (feet.Y - 352f >= viewTop && feet.Y - 420f <= viewBottom)
        {
            for (int bay = -3; bay < 3; bay++)
            {
                float vx = feet.X + bay * 128f;
                if (vx + 128f < viewLeft || vx > viewRight)
                    continue;
                DrawTex(sb, _cathedralVaultRibTex, vx, feet.Y - 416f, tint);
            }
        }

        // 7. Delicate Gilded Choir Balcony Rail & Under-Brackets along walkable platforms
        // Keeps every walkable platform unmistakably readable in front of the Rose Window and lancets!
        // Lower left: X = -424..-136, Y = -112; Lower right: X = +120..+408, Y = -112
        // Middle: X = -328..+312, Y = -224; Upper: X = -456..+440, Y = -336
        DrawCathedralBalcony(sb, feet.X - 424f, feet.X - 136f, feet.Y - 104f, alpha, viewLeft, viewRight);
        DrawCathedralBalcony(sb, feet.X + 120f, feet.X + 408f, feet.Y - 104f, alpha, viewLeft, viewRight);
        DrawCathedralBalcony(sb, feet.X - 328f, feet.X + 312f, feet.Y - 216f, alpha, viewLeft, viewRight);
        DrawCathedralBalcony(sb, feet.X - 456f, feet.X + 440f, feet.Y - 328f, alpha, viewLeft, viewRight);

        // 8. Sacred Cathedral Banners draped symmetrically from the outer mid-columns (clear of torches & candelabras)
        DrawWavingBanner(sb, _bannerCathedralTex, feet.X - 256f, feet.Y - 206f, alpha * 0.94f, time, 0.7f, low);
        DrawWavingBanner(sb, _bannerCathedralTex, feet.X + 256f, feet.Y - 206f, alpha * 0.94f, time, 2.3f, low);

        // 9. Prismatic Volumetric Stained-Glass Light Shafts streaming diagonally across the Nave
        DrawCathedralLightShafts(sb, feet, alpha, time, low, glowScale, viewLeft, viewRight);
    }

    private static void DrawCathedralBalcony(
        SpriteBatch sb,
        float startX,
        float endX,
        float underY,
        float alpha,
        float viewLeft,
        float viewRight)
    {
        if (endX < viewLeft || startX > viewRight)
            return;

        Color tint = Color.White * (alpha * 0.92f);
        const float modW = 64f;
        float x = startX;
        while (x < endX - 1f)
        {
            float rem = endX - x;
            int srcW = Math.Clamp((int)MathF.Round(MathF.Min(modW, rem) / PixelScale), 1, _cathedralBalconyTex.Width);
            Rectangle src = new(0, 0, srcW, _cathedralBalconyTex.Height);
            sb.Draw(_cathedralBalconyTex, new Vector2(Snap2(x), Snap2(underY)) - Main.screenPosition,
                src, tint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
            x += modW;
        }
    }

    private static void DrawCathedralLightShafts(
        SpriteBatch sb,
        Vector2 feet,
        float alpha,
        float time,
        bool low,
        float glowScale,
        float viewLeft,
        float viewRight)
    {
        float baseRayAlpha = (low ? 0.08f : 0.16f) * alpha * glowScale;
        if (baseRayAlpha <= 0.004f)
            return;

        // Grand sunlit golden beam streaming diagonally from the Rose Window core into the sanctuary
        float centerSway = low ? 0f : MathF.Sin(time * 0.45f) * 0.025f;
        if (feet.X + 240f >= viewLeft && feet.X - 180f <= viewRight)
        {
            DrawLightShaft(sb, feet.X - 14f, feet.Y - 266f, 1.55f, 1.05f, GoldLit, baseRayAlpha * (1.18f + centerSway));
            if (!low)
            {
                DrawLightShaft(sb, feet.X - 56f, feet.Y - 242f, 0.82f, 0.96f, RubyLit, baseRayAlpha * 0.62f);
                DrawLightShaft(sb, feet.X + 44f, feet.Y - 248f, 0.82f, 0.96f, SapphireLit, baseRayAlpha * 0.56f);
            }
        }

        // Flanking lancet stained-glass shafts
        if (!low)
        {
            float[] xs = [-320f, -192f, 192f, 320f];
            Color[] cols = [SapphireLit, AmberHot, RubyLit, AmethystLit];
            for (int i = 0; i < xs.Length; i++)
            {
                float sx = feet.X + xs[i];
                if (sx + 160f < viewLeft || sx - 120f > viewRight)
                    continue;
                float shimmer = 0.82f + 0.18f * MathF.Sin(time * 0.62f + i * 1.5f);
                DrawLightShaft(sb, sx - 12f, feet.Y - 344f, 0.74f, 1.06f, cols[i], baseRayAlpha * 0.72f * shimmer);
            }
        }
        else
        {
            // Low-effects mode: two calm flanking shafts for unmistakable cathedral atmosphere
            DrawLightShaft(sb, feet.X - 204f, feet.Y - 344f, 0.72f, 1.04f, AmberHot, baseRayAlpha * 0.85f);
            DrawLightShaft(sb, feet.X + 180f, feet.Y - 344f, 0.72f, 1.04f, GoldLit, baseRayAlpha * 0.85f);
        }
    }

    // =========================================================================
    // SHARED DRAW HELPERS (ZERO PER-FRAME ALLOCATIONS, POINT-SNAPPED 2X PIXELS)
    // =========================================================================

    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static void DrawTex(SpriteBatch sb, Texture2D tex, float wx, float wy, Color color)
    {
        sb.Draw(tex, new Vector2(Snap2(wx), Snap2(wy)) - Main.screenPosition, null,
            color, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
    }

    private static void DrawTexFlipped(SpriteBatch sb, Texture2D tex, float wx, float wy, Color color)
    {
        sb.Draw(tex, new Vector2(Snap2(wx), Snap2(wy)) - Main.screenPosition, null,
            color, 0f, Vector2.Zero, PixelScale, SpriteEffects.FlipHorizontally, 0f);
    }

    private static void DrawRotatedTex(SpriteBatch sb, Texture2D tex, float centerX, float centerY, float rotation, Color color, float scaleMul = 1f)
    {
        Vector2 origin = new(tex.Width * 0.5f, tex.Height * 0.5f);
        sb.Draw(tex, new Vector2(Snap2(centerX), Snap2(centerY)) - Main.screenPosition, null,
            color, rotation, origin, PixelScale * scaleMul, SpriteEffects.None, 0f);
    }

    private static void DrawClockHand(SpriteBatch sb, Texture2D handTex, Vector2 pivotWorld, float angle, float pivotFromTopLogical, Color color)
    {
        Vector2 origin = new(handTex.Width * 0.5f, pivotFromTopLogical);
        sb.Draw(handTex, new Vector2(Snap2(pivotWorld.X), Snap2(pivotWorld.Y)) - Main.screenPosition, null,
            color, angle, origin, PixelScale, SpriteEffects.None, 0f);
    }

    private static void DrawWavingBanner(SpriteBatch sb, Texture2D bannerTex, float centerX, float topY, float alpha, float time, float phase, bool low)
    {
        Color tint = Color.White * alpha;
        float leftX = Snap2(centerX - bannerTex.Width);
        float sy = Snap2(topY);

        if (low)
        {
            sb.Draw(bannerTex, new Vector2(leftX, sy) - Main.screenPosition, null,
                tint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
            return;
        }

        // 3 horizontal pixel slices for subtle, crisp Gothic tapestry breeze motion
        int h = bannerTex.Height;
        int s0 = 14;
        int s1 = 14;
        int s2 = h - s0 - s1;
        float w1 = MathF.Round(MathF.Sin(time * 1.9f + phase)) * 2f;
        float w2 = MathF.Round(MathF.Sin(time * 1.9f + phase - 0.85f) * 1.4f) * 2f;

        sb.Draw(bannerTex, new Vector2(leftX, sy) - Main.screenPosition,
            new Rectangle(0, 0, bannerTex.Width, s0), tint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
        sb.Draw(bannerTex, new Vector2(leftX + w1, sy + s0 * PixelScale) - Main.screenPosition,
            new Rectangle(0, s0, bannerTex.Width, s1), tint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
        sb.Draw(bannerTex, new Vector2(leftX + w2, sy + (s0 + s1) * PixelScale) - Main.screenPosition,
            new Rectangle(0, s0 + s1, bannerTex.Width, s2), tint, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);
    }

    private static void DrawGlowingLamp(SpriteBatch sb, float centerX, float topY, float alpha, float time, float phase, bool low, float glowScale)
    {
        float flick = low ? 0.86f : 0.82f + 0.18f * MathF.Sin(time * 3.1f + phase) * MathF.Cos(time * 1.7f + phase * 0.7f);
        float sx = Snap2(centerX - _lampTex.Width);
        float sy = Snap2(topY);
        sb.Draw(_lampTex, new Vector2(sx, sy) - Main.screenPosition, null,
            Color.White * alpha, 0f, Vector2.Zero, PixelScale, SpriteEffects.None, 0f);

        float glowA = (low ? 0.16f : 0.30f) * alpha * glowScale * flick;
        if (glowA > 0.005f)
        {
            Vector2 flameCenter = new(centerX, topY + 22f);
            DrawAdditiveGlow(sb, flameCenter.X, flameCenter.Y, 60f, 60f, AmberMid, glowA);
            if (!low)
                DrawAdditiveGlow(sb, flameCenter.X, flameCenter.Y, 26f, 26f, AmberHot, glowA * 0.85f);
        }
    }

    private static void DrawAdditiveGlow(SpriteBatch sb, float centerX, float centerY, float worldW, float worldH, Color tint, float alpha)
    {
        if (alpha <= 0.003f)
            return;
        Color add = new Color(tint.R, tint.G, tint.B, 0) * alpha;
        Vector2 origin = new(_glowDiscTex.Width * 0.5f, _glowDiscTex.Height * 0.5f);
        Vector2 scale = new(worldW / _glowDiscTex.Width, worldH / _glowDiscTex.Height);
        sb.Draw(_glowDiscTex, new Vector2(Snap2(centerX), Snap2(centerY)) - Main.screenPosition, null,
            add, 0f, origin, scale, SpriteEffects.None, 0f);
    }

    private static void DrawLightShaft(SpriteBatch sb, float topX, float topY, float scaleX, float scaleY, Color tint, float alpha)
    {
        if (alpha <= 0.003f)
            return;
        Color add = new Color(tint.R, tint.G, tint.B, 0) * alpha;
        sb.Draw(_lightShaftTex, new Vector2(Snap2(topX), Snap2(topY)) - Main.screenPosition, null,
            add, 0f, Vector2.Zero, new Vector2(PixelScale * scaleX, PixelScale * scaleY), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // PROCEDURAL PIXEL-ART TEXTURE CACHE INITIALIZATION
    // =========================================================================

    private static bool EnsureTextures()
    {
        if (_initialized &&
            _cityTowerTex != null && !_cityTowerTex.IsDisposed &&
            _roseWindowTex != null && !_roseWindowTex.IsDisposed &&
            _glowDiscTex != null && !_glowDiscTex.IsDisposed)
            return true;

        if (Main.dedServ)
            return false;

        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed)
            return false;

        Unload();

        _glowDiscTex = BuildGlowDiscTexture(gd);
        _lightShaftTex = BuildLightShaftTexture(gd);

        _cityTowerTex = BuildCityTowerTexture(gd);
        _gearLargeTex = BuildGearTexture(gd, 41, 12, 16.5f, 19.5f, 11.5f, 4);
        _gearMedTex = BuildGearTexture(gd, 27, 8, 10.2f, 12.6f, 6.8f, 4);
        _gearSmallTex = BuildGearTexture(gd, 17, 6, 5.8f, 7.8f, 3.2f, 0);
        _handHourTex = BuildClockHandTexture(gd, 11, 28, 23, isMinute: false);
        _handMinTex = BuildClockHandTexture(gd, 9, 36, 31, isMinute: true);
        _bannerCityTex = BuildBannerTexture(gd, CrimsonDark, CrimsonMid, CrimsonLit, GoldMid, GoldLit, CityInk, cathedralEmblem: false);
        _cityBridgeTrussTex = BuildCityBridgeTrussTexture(gd);
        _lampTex = BuildLampTexture(gd);
        _cityVaultArchTex = BuildCityVaultArchTexture(gd);
        _cityPierTrimTex = BuildCityPierTrimTexture(gd);

        _roseWindowTex = BuildRoseWindowTexture(gd);
        _roseGlowTex = BuildRoseGlowTexture(gd);
        _cathedralLancetWarmTex = BuildCathedralLancetTexture(gd, warmPalette: true);
        _cathedralLancetCoolTex = BuildCathedralLancetTexture(gd, warmPalette: false);
        _cathedralColumnTex = BuildCathedralColumnTexture(gd);
        _cathedralVaultRibTex = BuildCathedralVaultRibTexture(gd);
        _cathedralSanctuaryTex = BuildCathedralSanctuaryTexture(gd);
        _cathedralBalconyTex = BuildCathedralBalconyTexture(gd);
        _cathedralCryptArchTex = BuildCathedralCryptArchTexture(gd);
        _bannerCathedralTex = BuildBannerTexture(gd, CathPlumDark, RubyDark, RubyMid, GoldMid, GoldLit, CathInk, cathedralEmblem: true);

        _initialized = true;
        return true;
    }

    // =========================================================================
    // PIXEL ART PAINTERS — SHARED LIGHTING TEXTURES
    // =========================================================================

    private static Texture2D BuildGlowDiscTexture(GraphicsDevice gd)
    {
        const int sz = 32;
        PixelCanvas c = new(sz, sz);
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                if (d >= 1f) continue;
                float falloff = MathF.Pow(1f - d, 1.9f);
                // Stepped 6-band pixel bloom for cohesive Terraria feel
                float stepped = MathF.Floor(falloff * 6f + 0.5f) / 6f;
                byte v = (byte)Math.Clamp((int)(stepped * 255f), 0, 255);
                c.SetRaw(x, y, new Color(v, v, v, (byte)255));
            }
        }
        return c.ToTexture(gd);
    }

    private static Texture2D BuildLightShaftTexture(GraphicsDevice gd)
    {
        const int w = 64, h = 168;
        PixelCanvas c = new(w, h);
        for (int y = 0; y < h; y++)
        {
            float fy = y / (float)(h - 1);
            // Smooth entrance near window + gentle taper toward marble floor
            float yEnv = MathF.Sin(MathHelper.Clamp(fy, 0.02f, 0.98f) * MathHelper.Pi);
            yEnv = MathF.Pow(yEnv, 0.65f) * (1f - fy * 0.25f);

            // Slanted cathedral sunbeam drifting rightward as it descends
            float centerX = 14f + fy * 34f;
            float halfW = 10f + fy * 11f;

            for (int x = 0; x < w; x++)
            {
                float dist = MathF.Abs(x - centerX) / halfW;
                if (dist >= 1f) continue;

                float xEnv = MathF.Pow(1f - dist * dist, 1.35f);
                // Subtle leaded-window mullion ray striations running parallel along the beam
                float local = (x - centerX) / halfW;
                float rib = 0.78f + 0.22f * MathF.Cos(local * MathHelper.Pi * 3.0f);
                float lum = yEnv * xEnv * rib;
                byte v = (byte)Math.Clamp((int)(lum * 255f), 0, 255);
                if (v > 3)
                    c.SetRaw(x, y, new Color(v, v, v, (byte)255));
            }
        }
        return c.ToTexture(gd);
    }

    // =========================================================================
    // PIXEL ART PAINTERS — SITE 0: GOTHIC CITY
    // =========================================================================

    private static Texture2D BuildCityTowerTexture(GraphicsDevice gd)
    {
        // 136 x 264 logical px -> 272 x 528 world px covering X = [-136..+136], Y = [-528..0].
        const int W = 136, H = 264;
        const int CX = 68;
        PixelCanvas c = new(W, H);

        // 1. Subtle architectural stone ashlar veneer across the tower face (leaves edges crisp!)
        DrawAshlarField(c, 2, 4, W - 4, H - 4, CityStoneDark, CityStoneMid, CityStoneLit, CityInk, 12, 8, alpha: 0.76f);

        // 2. Heavy vertical Gothic corner buttress pilasters (left lx = 0..14, right lx = 122..136)
        DrawCityButtressPilaster(c, 0, 4, 15, H - 4, leftSide: true);
        DrawCityButtressPilaster(c, W - 15, 4, 15, H - 4, leftSide: false);

        // Horizontal carved stone string-courses dividing architectural tiers
        DrawStoneCornice(c, 0, 2, W, 6, gilded: true);
        DrawStoneCornice(c, 0, 76, W, 5, gilded: true);
        DrawStoneCornice(c, 0, 148, W, 4, gilded: true);
        DrawStoneCornice(c, 0, 206, W, 4, gilded: false);

        // 3. UPPER BELFRY TRIPLE-LANCET CROWN (ly = 8..72, framing the golden stained glass)
        // Outer stone gable hood framing the bell-chamber lancets
        c.FillRect(16, 10, W - 32, 62, Premul(CityRecess, 0.44f));
        DrawPointedLancetWindow(c, CX, 66, 20, 48, CityInk, CityStoneDark, CityStoneMid, CityStoneLit,
            AmberDeep, AmberMid, AmberHot, mullions: true, glassAlpha: 0.54f);
        DrawPointedLancetWindow(c, CX - 34, 66, 12, 38, CityInk, CityStoneDark, CityStoneMid, CityStoneLit,
            AmberDeep, AmberMid, AmberHot, mullions: false, glassAlpha: 0.50f);
        DrawPointedLancetWindow(c, CX + 34, 66, 12, 38, CityInk, CityStoneDark, CityStoneMid, CityStoneLit,
            AmberDeep, AmberMid, AmberHot, mullions: false, glassAlpha: 0.50f);

        // Gilded spire finial medallions flanking the upper belfry
        DrawGothicFinial(c, 7, 10, GoldShadow, GoldMid, GoldLit, CityInk);
        DrawGothicFinial(c, W - 8, 10, GoldShadow, GoldMid, GoldLit, CityInk);

        // 4. GRAND GOTHIC CLOCK TOWER DIAL HOUSING (centered at (68, 117), outer radius 35)
        const int clockY = 117;

        // Carved Gothic square-to-circle spandrel frame with corner quatrefoils
        c.FillRect(CX - 41, clockY - 35, 82, 70, Premul(CityStoneDark, 0.88f));
        c.StrokeRect(CX - 41, clockY - 35, 82, 70, CityInk);
        c.StrokeRect(CX - 40, clockY - 34, 80, 68, CityStoneMid);
        c.FillRect(CX - 40, clockY - 34, 80, 1, CityStoneLit);
        DrawCornerQuatrefoil(c, CX - 33, clockY - 27, CityInk, GoldShadow, GoldMid);
        DrawCornerQuatrefoil(c, CX + 33, clockY - 27, CityInk, GoldShadow, GoldMid);
        DrawCornerQuatrefoil(c, CX - 33, clockY + 27, CityInk, GoldShadow, GoldMid);
        DrawCornerQuatrefoil(c, CX + 33, clockY + 27, CityInk, GoldShadow, GoldMid);

        // Clock bezel & deep recessed midnight skeletonized dial
        c.FillCircle(CX, clockY, 35.6f, CityInk);
        c.FillCircle(CX, clockY, 34.0f, GoldShadow);
        c.DrawBeveledRing(CX, clockY, 30.2f, 33.8f, GoldShadow, GoldMid, GoldLit, GoldSpec);
        c.FillCircle(CX, clockY, 30.0f, CityInk);
        // Chapter ring (subtle dark bronze band holding golden hour markers)
        c.FillCircle(CX, clockY, 28.8f, new Color(24, 24, 34));
        c.DrawRing(CX, clockY, 22.8f, 24.0f, GoldShadow);
        c.DrawRing(CX, clockY, 23.4f, 24.2f, GoldMid);
        // Deep skeletonized center cavity so animated golden gears pop vividly!
        c.FillCircle(CX, clockY, 22.6f, new Color(11, 13, 21));
        c.DrawRing(CX, clockY, 13.0f, 14.0f, new Color(34, 32, 42));

        // 12 precision golden clock-face hour markers & outer bezel rivets
        for (int h = 0; h < 12; h++)
        {
            float ang = h * (MathHelper.TwoPi / 12f) - MathHelper.PiOver2;
            float cos = MathF.Cos(ang);
            float sin = MathF.Sin(ang);
            bool cardinal = (h % 3) == 0;

            // Hour tick mark inside chapter ring
            float r0 = cardinal ? 24.2f : 25.0f;
            float r1 = 28.2f;
            int steps = cardinal ? 6 : 4;
            for (int s = 0; s <= steps; s++)
            {
                float r = MathHelper.Lerp(r0, r1, s / (float)steps);
                int px = (int)MathF.Round(CX + cos * r);
                int py = (int)MathF.Round(clockY + sin * r);
                c.Set(px, py, cardinal ? GoldSpec : GoldLit);
                if (cardinal)
                {
                    c.Set(px + (int)MathF.Round(-sin), py + (int)MathF.Round(cos), GoldMid);
                    c.Set(px + (int)MathF.Round(sin), py + (int)MathF.Round(-cos), GoldMid);
                }
            }

            // Outer bezel brass stud / gothic boss
            int bx = (int)MathF.Round(CX + cos * 32.2f);
            int by = (int)MathF.Round(clockY + sin * 32.2f);
            if (cardinal)
            {
                c.FillRect(bx - 1, by - 1, 3, 3, CityInk);
                c.Set(bx, by, GoldSpec);
            }
            else
            {
                c.Set(bx, by, GoldLit);
            }
        }

        // Pointed gothic crest finial crowning 12 o'clock on the clock frame (cleanly below skybridge cutout ly=72..75)
        DrawGothicFinial(c, CX, clockY - 35, GoldShadow, GoldMid, GoldLit, CityInk);

        // 5. MIDDLE GALLERY: CARVED GOTHIC STONE LANCET WINDOWS & CLOCKWORK ESCAPEMENT (ly = 158..205)
        // Left & right carved pointed Gothic windows with glowing warm amber leaded glass & stone tracery
        DrawPointedLancetWindow(c, 30, 203, 12, 41, CityInk, CityStoneDark, CityStoneMid, CityStoneLit,
            AmberDeep, AmberMid, AmberHot, mullions: true, glassAlpha: 0.90f);
        DrawPointedLancetWindow(c, W - 30, 203, 12, 41, CityInk, CityStoneDark, CityStoneMid, CityStoneLit,
            AmberDeep, AmberMid, AmberHot, mullions: true, glassAlpha: 0.90f);

        // Central pointed Gothic escapement arch (wide deep recessed cavity for 3 turning golden gears!)
        DrawPointedStoneArchFrame(c, CX, 204, 20, 46, 3, CityInk, CityStoneDark, CityStoneMid, CityStoneLit, GoldMid);
        c.FillPointedArch(CX, 204, 17, 42, new Color(11, 13, 21));
        // Subtle recessed inner vertical stone grooves inside escapement bay
        for (int gx = CX - 12; gx <= CX + 12; gx += 6)
            c.FillRect(gx, 172, 1, 31, new Color(20, 24, 36));
        // Carved golden keystone at escapement apex
        c.FillRect(CX - 2, 157, 5, 5, CityInk);
        c.FillRect(CX - 1, 158, 3, 3, GoldLit);

        // 6. GROUND LEVEL: MONUMENTAL RECESSED GOTHIC PORTAL ARCH (ly = 212..264)
        // Calm dark recessed doorway behind player & entrance signpost so foreground actors stay crisp!
        DrawPointedStoneArchFrame(c, CX, H, 42, 49, 6, CityInk, CityStoneDark, CityStoneMid, CityStoneLit, GoldMid);
        c.FillPointedArch(CX, H, 36, 42, new Color(14, 17, 26));
        // Subtle recessed dark-stone inner ribs inside portal depth (very low contrast so actors read cleanly)
        for (int rx = CX - 24; rx <= CX + 24; rx += 12)
            c.FillRect(rx, 232, 2, H - 232, new Color(22, 26, 38));
        // Ornamental iron portcullis teeth tucked high inside the arch crown (well above player head!)
        c.FillRect(CX - 28, 224, 56, 2, IronDark);
        c.FillRect(CX - 28, 224, 56, 1, IronMid);
        for (int px = CX - 24; px <= CX + 24; px += 8)
        {
            c.FillRect(px, 218, 2, 12, CityInk);
            c.FillRect(px, 218, 1, 11, IronMid);
            c.Set(px, 230, IronLit);
        }
        // Imperial gilded keystone crest at the portal apex
        c.FillRect(CX - 4, 211, 9, 8, CityInk);
        c.FillRect(CX - 3, 212, 7, 6, GoldShadow);
        c.FillRect(CX - 2, 213, 5, 4, GoldLit);
        c.Set(CX, 214, GoldSpec);

        // Carved stone stepped plinth bases grounding the outer pilasters on StreetY
        DrawPlinthBase(c, 0, H - 14, 24, 14, CityInk, CityStoneDark, CityStoneMid, CityStoneLit);
        DrawPlinthBase(c, W - 24, H - 14, 24, 14, CityInk, CityStoneDark, CityStoneMid, CityStoneLit);

        // 7. Respect walkable platform strips cleanly so Terraria platforms stay 100% unobstructed!
        // High skybridge at worldY = -384..-376 (ly = 72..76)
        c.ClearRect(0, 72, W, 4);
        // Middle bridge at worldY = -224..-216 (ly = 152..156)
        c.ClearRect(0, 152, W, 4);
        // Outer inner tips of lower bridges at worldY = -112..-104 (ly = 208..212, lx = 0..17 and lx = 111..136)
        c.ClearRect(0, 208, 18, 4);
        c.ClearRect(111, 208, W - 111, 4);

        return c.ToTexture(gd);
    }

    private static void DrawCityButtressPilaster(PixelCanvas c, int x, int y, int w, int h, bool leftSide)
    {
        c.FillRect(x, y, w, h, CityStoneDark);
        // Vertical 3-value beveled stone column bands
        int litX = leftSide ? x + 2 : x + w - 5;
        int midX = leftSide ? x + 4 : x + 3;
        c.FillRect(midX, y, w - 7, h, CityStoneMid);
        c.FillRect(litX, y, 2, h, CityStoneLit);
        // Bold outer & inner dark ink lines
        c.FillRect(x, y, 1, h, CityInk);
        c.FillRect(x + w - 1, y, 1, h, CityInk);

        // Horizontal carved stone block joints & decorative arrow-slit reliefs
        for (int cy = y + 8; cy < y + h - 8; cy += 12)
        {
            c.FillRect(x + 1, cy, w - 2, 1, CityInk);
            c.FillRect(x + 2, cy + 1, w - 4, 1, CityStoneLit);
        }
        // Subtle recessed vertical gothic moldings
        int grooveX = x + w / 2;
        for (int cy = y + 18; cy < y + h - 22; cy += 36)
        {
            c.FillRect(grooveX - 1, cy, 3, 18, CityInk);
            c.FillRect(grooveX, cy + 1, 1, 16, CityRecess);
            c.Set(grooveX, cy + 2, GoldMid);
        }
    }

    private static void DrawStoneCornice(PixelCanvas c, int x, int y, int w, int h, bool gilded)
    {
        c.FillRect(x, y, w, h, CityInk);
        if (h >= 3)
        {
            c.FillRect(x + 1, y + 1, w - 2, h - 2, CityStoneMid);
            c.FillRect(x + 1, y + 1, w - 2, 1, gilded ? GoldLit : CityStoneLit);
            if (gilded && h >= 4)
            {
                for (int dx = x + 3; dx < x + w - 3; dx += 4)
                    c.FillRect(dx, y + 2, 2, 1, GoldMid);
            }
        }
    }

    private static void DrawPlinthBase(PixelCanvas c, int x, int y, int w, int h, Color ink, Color dark, Color mid, Color lit)
    {
        c.FillRect(x, y, w, h, ink);
        c.FillRect(x + 1, y + 1, w - 2, h - 2, dark);
        c.FillRect(x + 2, y + 2, w - 4, 2, lit);
        c.FillRect(x + 2, y + 4, w - 4, h - 6, mid);
        c.FillRect(x + 1, y + h - 3, w - 2, 2, dark);
    }

    private static void DrawGothicFinial(PixelCanvas c, int cx, int baseY, Color shadow, Color mid, Color lit, Color ink)
    {
        for (int dy = 0; dy < 7; dy++)
        {
            int hw = dy < 2 ? 2 : dy < 5 ? 1 : 0;
            c.FillRect(cx - hw - 1, baseY - dy, hw * 2 + 3, 1, ink);
            c.FillRect(cx - hw, baseY - dy, hw * 2 + 1, 1, dy >= 4 ? lit : dy >= 2 ? mid : shadow);
        }
        c.Set(cx, baseY - 6, GoldSpec);
    }

    private static void DrawCornerQuatrefoil(PixelCanvas c, int cx, int cy, Color ink, Color shadow, Color gold)
    {
        c.FillCircle(cx, cy, 4.2f, ink);
        c.FillCircle(cx, cy, 2.8f, shadow);
        c.Set(cx, cy - 2, gold);
        c.Set(cx, cy + 2, gold);
        c.Set(cx - 2, cy, gold);
        c.Set(cx + 2, cy, gold);
        c.Set(cx, cy, GoldLit);
    }

    private static void DrawPointedLancetWindow(
        PixelCanvas c,
        int cx,
        int bottomY,
        int halfW,
        int totalH,
        Color ink,
        Color stoneDark,
        Color stoneMid,
        Color stoneLit,
        Color glassDark,
        Color glassMid,
        Color glassLit,
        bool mullions,
        float glassAlpha)
    {
        // Carved stone frame around pointed arch
        DrawPointedStoneArchFrame(c, cx, bottomY, halfW + 3, totalH + 3, 3, ink, stoneDark, stoneMid, stoneLit, GoldMid);

        // Glowing warm leaded stained-glass interior
        int archRise = Math.Max(8, (int)(halfW * 1.15f));
        int springY = bottomY - (totalH - archRise);
        for (int y = bottomY - totalH; y < bottomY; y++)
        {
            int span = y < springY ? GothicArchHalfSpan(springY - y, archRise, halfW) : halfW;
            if (span <= 0) continue;

            float fy = (y - (bottomY - totalH)) / (float)Math.Max(1, totalH);
            for (int x = cx - span; x <= cx + span; x++)
            {
                float fx = MathF.Abs(x - cx) / MathF.Max(1f, span);
                // Crisp 3-value leaded glass diamond pattern (no noisy gradients)
                int dia = Math.Abs((x - cx) + (y - bottomY)) % 5;
                int dia2 = Math.Abs((x - cx) - (y - bottomY)) % 5;
                bool lead = dia == 0 || dia2 == 0;

                Color col;
                if (lead)
                    col = Premul(ink, glassAlpha * 0.72f);
                else if (fy < 0.36f && fx < 0.62f)
                    col = Premul(glassLit, glassAlpha);
                else if (fx < 0.78f && fy < 0.78f)
                    col = Premul(glassMid, glassAlpha);
                else
                    col = Premul(glassDark, glassAlpha);

                c.Blend(x, y, col);
            }
        }

        // Carved stone Gothic tracery mullions & trefoil arch head
        if (mullions && halfW >= 10)
        {
            // Central vertical stone mullion
            c.FillRect(cx - 1, springY - 2, 3, bottomY - springY + 2, ink);
            c.FillRect(cx, springY - 2, 1, bottomY - springY + 2, stoneLit);
            // Horizontal stone transom
            int transY = bottomY - (totalH - archRise) / 2;
            c.FillRect(cx - halfW, transY - 1, halfW * 2 + 1, 3, ink);
            c.FillRect(cx - halfW + 1, transY, halfW * 2 - 1, 1, stoneLit);
            // Trefoil rose oculus in the pointed arch apex
            int oculusY = springY - archRise / 2 + 1;
            int oculusR = Math.Max(3, halfW / 3);
            c.DrawRing(cx, oculusY, oculusR - 1.2f, oculusR + 1.0f, ink);
            c.DrawRing(cx, oculusY, oculusR - 0.5f, oculusR + 0.4f, stoneLit);
            c.FillCircle(cx, oculusY, Math.Max(1.2f, oculusR - 1.4f), Premul(AmberHot, glassAlpha));
        }

        // Stone window sill
        c.FillRect(cx - halfW - 4, bottomY, (halfW + 4) * 2 + 1, 3, ink);
        c.FillRect(cx - halfW - 3, bottomY + 1, (halfW + 3) * 2 + 1, 1, stoneLit);
    }

    private static Texture2D BuildGearTexture(GraphicsDevice gd, int size, int teeth, float rRim, float rOuter, float rInner, int spokes)
    {
        PixelCanvas c = new(size, size);
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                if (r > rOuter + 1.2f) continue;

                float ang = MathF.Atan2(dy, dx);
                float toothPhase = ((ang + MathHelper.Pi) / MathHelper.TwoPi) * teeth;
                float frac = toothPhase - MathF.Floor(toothPhase);
                bool inTooth = frac < 0.48f;
                float maxR = inTooth ? rOuter : rRim;

                bool inBody = false;
                bool isRim = r <= maxR && r >= rInner;
                bool isHub = r <= (spokes > 0 ? 4.4f : 3.2f);
                bool isAxleHole = r <= (spokes > 0 ? 1.6f : 1.1f);
                bool isSpoke = false;

                if (spokes > 0 && r < rInner && r > 3.5f)
                {
                    float sp = ((ang + MathHelper.Pi) / MathHelper.TwoPi) * spokes;
                    float spFrac = MathF.Abs(sp - MathF.Round(sp));
                    float halfSpokeAng = 1.65f / MathF.Max(4f, r) * (spokes / MathHelper.TwoPi);
                    if (spFrac <= halfSpokeAng)
                        isSpoke = true;
                }

                if ((isRim || isHub || isSpoke) && !isAxleHole)
                    inBody = true;

                if (!inBody)
                    continue;

                // Crisp 3-value metallic gold directional lighting (top-left bright, bottom-right shadow)
                float bevel = (-dx - dy) / MathF.Max(1f, r);
                bool outerEdge = r > maxR - 1.15f;
                bool innerEdge = (isRim && r < rInner + 1.15f) || (isHub && r > 3.3f);

                Color col;
                if (outerEdge && bevel < -0.15f)
                    col = GoldShadow;
                else if (outerEdge && bevel > 0.25f)
                    col = GoldSpec;
                else if (innerEdge)
                    col = GoldShadow;
                else if (bevel > 0.30f)
                    col = GoldLit;
                else if (bevel < -0.35f)
                    col = GoldShadow;
                else
                    col = GoldMid;

                c.Set(x, y, col);
            }
        }

        c.ApplyOutline(CityInk);
        return c.ToTexture(gd);
    }

    private static Texture2D BuildClockHandTexture(GraphicsDevice gd, int w, int h, int pivotY, bool isMinute)
    {
        PixelCanvas c = new(w, h);
        int cx = w / 2;

        // Shaft extending upward from pivotY to tip
        for (int y = 2; y <= pivotY + 3; y++)
        {
            int hw = 1;
            if (!isMinute && y >= 7 && y <= 12)
                hw = y == 9 || y == 10 ? 3 : 2; // Gothic spade head on hour hand
            else if (isMinute && y >= 5 && y <= 10)
                hw = y == 7 || y == 8 ? 2 : 1;  // Slender gothic spearhead on minute hand
            else if (y <= 4)
                hw = 0;

            for (int x = cx - hw; x <= cx + hw; x++)
            {
                bool center = x == cx;
                c.Set(x, y, center ? GoldSpec : (x < cx ? GoldLit : GoldMid));
            }
        }

        // Ornate Gothic ring around pivot boss
        c.FillCircle(cx, pivotY, 2.4f, GoldLit);
        c.Set(cx, pivotY, GoldSpec);

        c.ApplyOutline(CityInk);
        return c.ToTexture(gd);
    }

    private static Texture2D BuildBannerTexture(
        GraphicsDevice gd,
        Color clothDark,
        Color clothMid,
        Color clothLit,
        Color trimMid,
        Color trimLit,
        Color ink,
        bool cathedralEmblem)
    {
        const int W = 14, H = 42;
        PixelCanvas c = new(W, H);

        // Gilded hanging iron crossbar & finial knobs
        c.FillRect(0, 1, W, 3, ink);
        c.FillRect(1, 2, W - 2, 1, trimLit);
        c.FillRect(0, 1, 2, 3, trimMid);
        c.FillRect(W - 2, 1, 2, 3, trimMid);
        c.Set(0, 1, GoldSpec);
        c.Set(W - 1, 1, GoldSpec);

        // Main tapestry body with swallowtail V-notch at bottom
        for (int y = 4; y < H - 1; y++)
        {
            int inset = 2;
            int notch = y > H - 10 ? (y - (H - 10)) / 2 : 0;
            for (int x = inset; x < W - inset; x++)
            {
                int distCenter = Math.Abs(x - (W / 2));
                if (notch > 0 && distCenter < notch)
                    continue;

                bool border = x == inset || x == W - inset - 1 || y == 4 || y == H - 2;
                bool goldTrim = x == inset + 1 || x == W - inset - 2 || y == 5 || (notch > 0 && distCenter == notch);

                if (border)
                    c.Set(x, y, ink);
                else if (goldTrim)
                    c.Set(x, y, x < W / 2 ? trimLit : trimMid);
                else
                {
                    // Vertical draped fabric fold shading
                    Color cloth = (x == 4 || x == 5) ? clothLit : (x == 8 || x == 9) ? clothDark : clothMid;
                    c.Set(x, y, cloth);
                }
            }
        }

        // Woven central heraldic emblem (Gothic Imperial Cross/Eagle vs Cathedral Sunburst Rose)
        int cx = W / 2;
        if (!cathedralEmblem)
        {
            // Sharp Imperial Gothic winged chevron & cross
            c.FillRect(cx - 1, 11, 2, 13, trimLit);
            c.FillRect(cx - 3, 14, 6, 2, trimLit);
            c.Set(cx - 3, 13, GoldSpec);
            c.Set(cx + 2, 13, trimMid);
            c.FillRect(cx - 2, 18, 4, 1, trimMid);
            c.FillRect(cx - 1, 26, 2, 3, trimMid);
        }
        else
        {
            // Sacred Cathedral gilded rose & chalice cross
            c.FillRect(cx - 1, 10, 2, 15, trimLit);
            c.FillRect(cx - 3, 14, 6, 2, trimLit);
            c.FillRect(cx - 2, 13, 4, 4, GoldSpec);
            c.Set(cx - 1, 14, RubyLit);
            c.Set(cx, 15, RubyMid);
            c.FillRect(cx - 2, 24, 4, 2, trimMid);
        }

        return c.ToTexture(gd);
    }

    private static Texture2D BuildCityBridgeTrussTexture(GraphicsDevice gd)
    {
        // 32 x 14 logical px -> 64 x 28 world px openwork wrought-iron Gothic arch bridge truss
        const int W = 32, H = 14;
        PixelCanvas c = new(W, H);

        // Top iron flange rail hugging platform underside
        c.FillRect(0, 0, W, 3, CityInk);
        c.FillRect(0, 1, W, 1, IronLit);

        // Vertical iron drop-posts & pointed gothic arch spandrel
        c.FillRect(0, 2, 3, H - 2, CityInk);
        c.FillRect(1, 2, 1, H - 3, IronMid);
        c.FillRect(W - 3, 2, 3, H - 2, CityInk);
        c.FillRect(W - 2, 2, 1, H - 3, IronMid);

        // Lower ornamental iron finial drop on post
        c.Set(1, H - 1, GoldMid);
        c.Set(W - 2, H - 1, GoldMid);

        // Pointed Gothic iron arch rib spanning x = 2..29
        int archCx = W / 2;
        for (int x = 2; x < W - 2; x++)
        {
            float nx = MathF.Abs(x - archCx) / 14f;
            // Pointed arch curve rising toward center y = 3, dropping to corners y = 11
            int archY = 3 + (int)MathF.Round(nx * nx * 8.5f);
            c.Set(x, archY - 1, CityInk);
            c.Set(x, archY, IronLit);
            c.Set(x, archY + 1, CityInk);

            // Delicate vertical spandrel bars connecting arch to top flange
            if ((x % 4 == 0) && archY > 4)
            {
                for (int y = 3; y < archY; y++)
                    c.Set(x, y, IronMid);
            }
        }

        // Small gilded quatrefoil boss tucked into each corner spandrel
        c.Set(5, 5, GoldMid);
        c.Set(W - 6, 5, GoldMid);

        return c.ToTexture(gd);
    }

    private static Texture2D BuildLampTexture(GraphicsDevice gd)
    {
        // 12 x 18 logical px -> 24 x 36 world px ornate wrought-iron Gothic hanging lantern
        const int W = 12, H = 18;
        PixelCanvas c = new(W, H);
        int cx = W / 2;

        // Iron hanging ring & chain link
        c.FillRect(cx - 1, 0, 2, 4, CityInk);
        c.Set(cx - 1, 1, IronLit);

        // Pointed Gothic lantern hood
        c.FillRect(cx - 2, 4, 4, 2, CityInk);
        c.FillRect(cx - 4, 6, 8, 2, CityInk);
        c.FillRect(cx - 3, 6, 6, 1, IronLit);
        c.Set(cx - 1, 4, GoldMid);

        // Glowing amber glass lantern chamber framed by wrought-iron mullions
        c.FillRect(cx - 4, 8, 8, 7, CityInk);
        c.FillRect(cx - 3, 8, 6, 6, AmberDeep);
        c.FillRect(cx - 2, 9, 4, 5, AmberMid);
        c.FillRect(cx - 1, 10, 2, 3, AmberHot);
        c.Set(cx - 1, 10, Color.White);
        // Thin iron corner cages
        c.FillRect(cx - 3, 8, 1, 6, IronDark);
        c.FillRect(cx + 2, 8, 1, 6, IronDark);

        // Tapered bottom iron finial
        c.FillRect(cx - 3, 15, 6, 1, CityInk);
        c.FillRect(cx - 2, 15, 4, 1, IronMid);
        c.FillRect(cx - 1, 16, 2, 2, CityInk);
        c.Set(cx - 1, 16, GoldMid);

        return c.ToTexture(gd);
    }

    private static Texture2D BuildCityVaultArchTexture(GraphicsDevice gd)
    {
        // 96 x 76 logical px -> 192 x 152 world px sub-street viaduct stone arcade bay
        const int W = 96, H = 76;
        const int CX = W / 2;
        PixelCanvas c = new(W, H);

        // Left & right carved stone viaduct piers
        DrawStonePierStrip(c, 0, 0, 10, H, CityInk, CityStoneDark, CityStoneMid, CityStoneLit);
        DrawStonePierStrip(c, W - 10, 0, 10, H, CityInk, CityStoneDark, CityStoneMid, CityStoneLit);

        // Upper stone spandrel wall above the pointed viaduct arch
        const int archHalfW = 38;
        const int archRise = 26;
        const int springY = 30;
        for (int y = 0; y < springY; y++)
        {
            int span = GothicArchHalfSpan(springY - y, archRise, archHalfW);
            for (int x = 10; x < W - 10; x++)
            {
                int dx = Math.Abs(x - CX);
                if (dx <= span)
                    continue;
                bool edge = dx <= span + 3;
                bool outerBevel = dx == span + 1;
                Color col = outerBevel ? CityStoneLit : edge ? CityStoneMid : CityStoneDark;
                c.Set(x, y, Premul(col, 0.85f));
            }
        }

        // Top stone string-course & central keystone boss
        c.FillRect(0, 0, W, 3, CityInk);
        c.FillRect(0, 1, W, 1, CityStoneLit);
        c.FillRect(CX - 3, 2, 7, 7, CityInk);
        c.FillRect(CX - 2, 3, 5, 5, CityStoneMid);
        c.FillRect(CX - 1, 4, 3, 2, GoldMid);

        return c.ToTexture(gd);
    }

    private static Texture2D BuildCityPierTrimTexture(GraphicsDevice gd)
    {
        // 16 x 96 logical px -> 32 x 192 world px carved stone buttress trim for flanking stairwell edges
        const int W = 16, H = 96;
        PixelCanvas c = new(W, H);
        DrawCityButtressPilaster(c, 0, 0, 14, H, leftSide: false);
        // Carved corbel shelves & iron bracket finials
        DrawStoneCornice(c, 0, 0, W, 5, gilded: true);
        DrawStoneCornice(c, 0, 44, W, 4, gilded: true);
        DrawStoneCornice(c, 0, H - 5, W, 5, gilded: false);
        return c.ToTexture(gd);
    }

    // =========================================================================
    // PIXEL ART PAINTERS — SITE 1: ORNATE CATHEDRAL
    // =========================================================================

    private static Texture2D BuildRoseWindowTexture(GraphicsDevice gd)
    {
        // 150 x 150 logical px -> 300 x 300 world px Rayonnant Gothic Cathedral Rose Window!
        const int S = 150;
        const float C = (S - 1) * 0.5f;
        PixelCanvas c = new(S, S);

        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float dx = x - C;
                float dy = y - C;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                if (r > 74.2f) continue;

                float ang = MathF.Atan2(dy, dx);
                float normAng = (ang + MathHelper.Pi) / MathHelper.TwoPi; // 0..1
                float lightDir = (-dx - dy) / MathF.Max(1f, r);

                // 1. Outer carved marble & gilded Gothic oculus frame (r = 66..74)
                if (r >= 66.0f)
                {
                    if (r >= 72.8f)
                    {
                        c.Set(x, y, CathInk);
                    }
                    else if (r >= 67.8f)
                    {
                        // 24 carved stone cusps along outer marble ring
                        float cusp = MathF.Sin(normAng * MathHelper.TwoPi * 24f);
                        bool ridge = cusp > 0.35f;
                        Color stone = lightDir > 0.2f
                            ? (ridge ? MarbleSpec : MarbleLit)
                            : lightDir < -0.25f ? MarbleDark : (ridge ? MarbleLit : MarbleMid);
                        c.Set(x, y, stone);
                    }
                    else
                    {
                        // Inner gilded bezel fillet framing the stained glass
                        c.Set(x, y, lightDir > 0.1f ? GoldLit : GoldMid);
                    }
                    continue;
                }

                // 2. Stained-Glass Tracery & 12-Fold Rayonnant Petals (r < 66.0)
                float sector12 = normAng * 12f;
                float local12 = MathF.Abs((sector12 - MathF.Floor(sector12)) - 0.5f) * 2f;
                float sector24 = normAng * 24f;
                float local24 = MathF.Abs((sector24 - MathF.Floor(sector24)) - 0.5f) * 2f;

                float spokeHalf = (r < 20f ? 0.9f : 1.30f) / MathF.Max(6f, r) * (12f / MathHelper.Pi);
                float fineSpokeHalf = 1.00f / MathF.Max(12f, r) * (24f / MathHelper.Pi);

                bool isStoneTracery = false;
                bool isStoneLit = lightDir > 0.15f;

                // Concentric carved stone tracery rings
                if (MathF.Abs(r - 15.0f) < 1.30f || MathF.Abs(r - 34.2f) < 1.40f || MathF.Abs(r - 51.8f) < 1.35f)
                    isStoneTracery = true;

                // 12 primary radial stone mullions
                if (r > 15.0f && local12 > 1f - spokeHalf)
                    isStoneTracery = true;

                // 24 secondary outer lancet stone mullions
                if (r > 51.8f && local24 > 1f - fineSpokeHalf)
                    isStoneTracery = true;

                // Pointed Gothic petal arch ribs at the top of each ring!
                float innerArchR = 33.8f - (local12 * local12) * 5.2f;
                if (r > 25f && MathF.Abs(r - innerArchR) < 1.15f)
                    isStoneTracery = true;

                float midArchR = 51.4f - (local12 * local12) * 6.4f;
                if (r > 42f && MathF.Abs(r - midArchR) < 1.15f)
                    isStoneTracery = true;

                float outerArchR = 65.6f - (local24 * local24) * 4.6f;
                if (r > 58f && MathF.Abs(r - outerArchR) < 1.05f)
                    isStoneTracery = true;

                // Tiny circular golden jewel bosses nestled in the mid-ring spandrels!
                float spandrelAng = (MathF.Floor(sector12) + 0.5f) / 12f * MathHelper.TwoPi - MathHelper.Pi;
                float bx = MathF.Cos(spandrelAng) * 49.0f;
                float by = MathF.Sin(spandrelAng) * 49.0f;
                float distBoss = MathF.Sqrt((dx - bx) * (dx - bx) + (dy - by) * (dy - by));
                if (distBoss < 3.2f)
                {
                    c.Set(x, y, distBoss > 2.2f ? CathInk : distBoss < 1.3f ? GoldSpec : GoldLit);
                    continue;
                }

                if (isStoneTracery)
                {
                    bool ringHighlight = MathF.Abs(r - 15.0f) < 0.7f || MathF.Abs(r - 34.2f) < 0.7f;
                    Color rib = ringHighlight
                        ? (isStoneLit ? GoldLit : GoldMid)
                        : (isStoneLit ? MarbleLit : MarbleDark);
                    bool inkEdge = (r > 15.0f && local12 > 1f - spokeHalf * 0.45f) || (MathF.Abs(r - 51.8f) > 0.85f && MathF.Abs(r - 51.8f) < 1.35f);
                    c.Set(x, y, inkEdge ? CathInk : rib);
                    continue;
                }

                // 3. Jewel-Toned Leaded Stained Glass Zones
                bool leadCame = ((x + y) & 7) == 0 || ((x - y) & 7) == 0;
                Color glass;

                if (r < 15.0f)
                {
                    float ray8 = MathF.Abs(MathF.Sin(ang * 4f));
                    bool crossRay = ray8 < 0.16f && r > 3.2f;
                    if (r < 4.2f || crossRay)
                        glass = GoldSpec;
                    else if (r < 9.5f)
                        glass = GoldLit;
                    else
                        glass = AmberMid;
                }
                else if (r < 34.2f)
                {
                    bool insideArch = r < innerArchR;
                    if (!insideArch)
                        glass = GoldMid;
                    else if (local12 < 0.34f && r < 27f)
                        glass = RubyLit;
                    else if (local12 < 0.72f)
                        glass = RubyMid;
                    else
                        glass = RubyDark;
                }
                else if (r < 51.8f)
                {
                    bool insideArch = r < midArchR;
                    if (!insideArch)
                        glass = AmethystMid;
                    else if (local12 < 0.36f && r < 45f)
                        glass = SapphireLit;
                    else if (local12 < 0.74f)
                        glass = SapphireMid;
                    else
                        glass = SapphireDark;
                }
                else
                {
                    int idx24 = (int)MathF.Floor(sector24);
                    bool alt = (idx24 & 1) == 0;
                    if (alt)
                        glass = local24 < 0.38f ? AmethystLit : local24 < 0.74f ? AmethystMid : AmethystDark;
                    else
                        glass = local24 < 0.38f ? RubyLit : local24 < 0.74f ? RubyMid : RubyDark;
                }

                if (leadCame && r > 15.0f)
                    glass = Color.Lerp(glass, CathInk, 0.55f);

                c.Set(x, y, Premul(glass, 0.90f));
            }
        }

        // Gilded Gothic finial fleuron crowning the top of the outer marble ring
        DrawGothicFinial(c, (int)C, 7, GoldShadow, GoldMid, GoldLit, CathInk);

        return c.ToTexture(gd);
    }

    private static Texture2D BuildRoseGlowTexture(GraphicsDevice gd)
    {
        // Premultiplied additive bloom matching the Rose Window's stained glass rings (A = 0)
        const int S = 150;
        const float C = (S - 1) * 0.5f;
        PixelCanvas c = new(S, S);

        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float dx = x - C;
                float dy = y - C;
                float r = MathF.Sqrt(dx * dx + dy * dy);
                if (r > 70f) continue;

                float falloff = MathF.Pow(1f - r / 70f, 0.75f);
                Color zone = r < 16f ? GoldSpec
                    : r < 36f ? RubyLit
                    : r < 54f ? SapphireLit
                    : AmethystLit;

                byte rr = (byte)Math.Clamp((int)(zone.R * falloff), 0, 255);
                byte gg = (byte)Math.Clamp((int)(zone.G * falloff), 0, 255);
                byte bb = (byte)Math.Clamp((int)(zone.B * falloff), 0, 255);
                c.SetRaw(x, y, new Color(rr, gg, bb, (byte)0));
            }
        }
        return c.ToTexture(gd);
    }

    private static Texture2D BuildCathedralLancetTexture(GraphicsDevice gd, bool warmPalette)
    {
        // 44 x 140 logical px -> 88 x 280 world px tall Gothic pointed stained-glass lancet window
        const int W = 44, H = 140;
        const int CX = W / 2;
        PixelCanvas c = new(W, H);

        Color gDark = warmPalette ? RubyDark : SapphireDark;
        Color gMid = warmPalette ? RubyMid : SapphireMid;
        Color gLit = warmPalette ? AmberHot : SapphireLit;
        Color gAlt = warmPalette ? GoldLit : AmethystLit;

        // Carved marble pointed arch outer hood-mold (outerHalfW 18, thickness 4 -> innerHalfW 14)
        DrawPointedStoneArchFrame(c, CX, H - 8, 18, H - 14, 4, CathInk, MarbleDark, MarbleMid, MarbleLit, GoldLit);

        // Stained glass mosaic interior (halfW 13 stays strictly inside the dark ink inner frame)
        const int halfW = 13;
        const int archRise = 26;
        const int topY = 8;
        const int bottomY = H - 8;
        const int springY = topY + archRise;

        for (int y = topY; y < bottomY; y++)
        {
            int span = y < springY ? GothicArchHalfSpan(springY - y, archRise, halfW) : halfW;
            if (span <= 0) continue;

            for (int x = CX - span; x <= CX + span; x++)
            {
                int localX = Math.Abs(x - CX);
                int panelY = (y - springY) % 24;
                if (panelY < 0) panelY += 24;

                bool lead = ((x + y) % 6 == 0) || ((x - y) % 6 == 0);
                // Diamond jewel medallions repeating down each lancet pane
                int subCx = x < CX ? CX - 7 : CX + 7;
                int mdx = Math.Abs(x - subCx);
                int mdy = Math.Abs(panelY - 12);
                int manhattan = mdx + mdy;

                Color col;
                if (y < springY)
                {
                    col = localX < 5 ? GoldSpec : gAlt;
                }
                else if (manhattan <= 2)
                    col = GoldSpec;
                else if (manhattan <= 4)
                    col = gAlt;
                else if (manhattan <= 6)
                    col = gLit;
                else if (localX >= span - 2)
                    col = gDark;
                else
                    col = gMid;

                if (lead)
                    col = Color.Lerp(col, CathInk, 0.50f);

                c.Set(x, y, Premul(col, 0.86f));
            }
        }

        // Carved marble Gothic tracery: central stone mullion, 3 gilded transoms, and upper quatrefoil rose
        c.FillRect(CX - 1, springY - 2, 3, bottomY - springY + 2, CathInk);
        c.FillRect(CX, springY - 2, 1, bottomY - springY + 2, MarbleLit);

        int[] transoms = [springY + 24, springY + 54, springY + 84];
        for (int i = 0; i < transoms.Length; i++)
        {
            int ty = transoms[i];
            c.FillRect(CX - halfW, ty - 1, halfW * 2 + 1, 3, CathInk);
            c.FillRect(CX - halfW + 1, ty, halfW * 2 - 1, 1, GoldLit);
        }

        // Upper Gothic quatrefoil rose inside pointed arch head
        int oculusY = topY + 15;
        c.DrawRing(CX, oculusY, 5.2f, 7.2f, CathInk);
        c.DrawRing(CX, oculusY, 5.8f, 6.6f, MarbleLit);
        c.FillCircle(CX, oculusY, 5.0f, Premul(warmPalette ? GoldLit : SapphireLit, 0.92f));
        c.FillCircle(CX, oculusY, 2.2f, GoldSpec);

        // Twin pointed sub-arch cusps directly under the quatrefoil
        DrawSmallSubArch(c, CX - 7, springY + 4, 6, 8, CathInk, MarbleLit);
        DrawSmallSubArch(c, CX + 7, springY + 4, 6, 8, CathInk, MarbleLit);

        // Gilded Gothic finial crowning apex & carved marble sill apron at bottom
        DrawGothicFinial(c, CX, topY - 1, GoldShadow, GoldMid, GoldLit, CathInk);
        c.FillRect(2, bottomY, W - 4, 6, CathInk);
        c.FillRect(3, bottomY + 1, W - 6, 4, MarbleMid);
        c.FillRect(3, bottomY + 1, W - 6, 1, MarbleSpec);
        c.FillRect(5, bottomY + 3, W - 10, 1, GoldMid);

        return c.ToTexture(gd);
    }

    private static void DrawSmallSubArch(PixelCanvas c, int cx, int springY, int halfW, int rise, Color ink, Color lit)
    {
        for (int dy = 0; dy <= rise; dy++)
        {
            int span = GothicArchHalfSpan(dy, rise, halfW);
            int y = springY - dy;
            c.Set(cx - span, y, ink);
            c.Set(cx - span + 1, y, lit);
            c.Set(cx + span, y, ink);
            c.Set(cx + span - 1, y, lit);
        }
    }

    private static Texture2D BuildCathedralColumnTexture(GraphicsDevice gd)
    {
        // 20 x 208 logical px -> 40 x 416 world px carved fluted Gothic marble & gold cluster column
        const int W = 20, H = 208;
        PixelCanvas c = new(W, H);

        // 1. Fluted cluster-pier shaft (x = 4..15, full vertical height)
        for (int y = 14; y < H - 14; y++)
        {
            c.Set(3, y, CathInk);
            c.Set(4, y, MarbleLit);
            c.Set(5, y, MarbleSpec);
            c.Set(6, y, MarbleMid);
            c.Set(7, y, MarbleDark);   // Flute shadow groove
            c.Set(8, y, GoldLit);      // Slender gilded vertical astragal rib
            c.Set(9, y, MarbleSpec);
            c.Set(10, y, MarbleLit);
            c.Set(11, y, GoldMid);     // Twin gilded vertical astragal rib
            c.Set(12, y, MarbleDark);  // Flute shadow groove
            c.Set(13, y, MarbleMid);
            c.Set(14, y, MarbleDark);
            c.Set(15, y, MarbleDark);
            c.Set(16, y, CathInk);

            // Subtle carved masonry block courses every 16 logical px
            if ((y % 16) == 0)
            {
                for (int x = 4; x <= 15; x++)
                    c.Blend(x, y, Premul(CathInk, 0.38f));
            }
        }

        // 2. Ornate gilded shaft-collar rings aligned with the 3 choir balcony heights!
        // worldY = -336 (ly = 40), -224 (ly = 96), -112 (ly = 152)
        int[] ringYs = [40, 96, 152];
        for (int i = 0; i < ringYs.Length; i++)
        {
            int ry = ringYs[i];
            c.FillRect(1, ry - 2, W - 2, 7, CathInk);
            c.FillRect(2, ry - 1, W - 4, 5, GoldShadow);
            c.FillRect(2, ry - 1, W - 4, 1, GoldSpec);
            c.FillRect(3, ry, W - 6, 2, GoldLit);
            c.FillRect(2, ry + 3, W - 4, 1, GoldMid);
        }

        // 3. Carved Gothic Foliate Capital at top (ly = 0..15)
        c.FillRect(0, 0, W, 6, CathInk);
        c.FillRect(1, 1, W - 2, 4, MarbleMid);
        c.FillRect(1, 1, W - 2, 1, MarbleSpec);
        c.FillRect(1, 3, W - 2, 1, GoldLit);
        c.FillRect(1, 6, W - 2, 5, CathInk);
        c.FillRect(2, 6, W - 4, 4, GoldShadow);
        for (int fx = 3; fx <= W - 4; fx += 3)
        {
            c.FillRect(fx, 6, 2, 3, GoldLit);
            c.Set(fx, 6, GoldSpec);
        }
        c.FillRect(2, 11, W - 4, 4, CathInk);
        c.FillRect(3, 11, W - 6, 3, MarbleMid);
        c.FillRect(3, 11, W - 6, 1, GoldLit);

        // 4. Stepped Carved Marble & Gilt Plinth Base grounded cleanly at NaveY (ly = H - 14..H)
        c.FillRect(2, H - 14, W - 4, 4, CathInk);
        c.FillRect(3, H - 13, W - 6, 2, GoldLit);
        c.FillRect(1, H - 10, W - 2, 5, CathInk);
        c.FillRect(2, H - 9, W - 4, 3, MarbleMid);
        c.FillRect(2, H - 9, W - 4, 1, MarbleSpec);
        c.FillRect(0, H - 5, W, 5, CathInk);
        c.FillRect(1, H - 4, W - 2, 3, MarbleDark);
        c.FillRect(1, H - 4, W - 2, 1, MarbleLit);

        return c.ToTexture(gd);
    }

    private static Texture2D BuildCathedralVaultRibTexture(GraphicsDevice gd)
    {
        // 64 x 28 logical px -> 128 x 56 world px pointed Gothic ceiling vault rib arch
        const int W = 64, H = 28;
        const int CX = W / 2;
        PixelCanvas c = new(W, H);

        // Carved ceiling frieze band along top
        c.FillRect(0, 0, W, 4, CathInk);
        c.FillRect(0, 1, W, 2, MarbleMid);
        c.FillRect(0, 1, W, 1, MarbleSpec);
        c.FillRect(0, 3, W, 1, GoldMid);

        // Pointed Gothic vault arch rib springing from column capitals (x = 0, y = 26) up to apex (x = 32, y = 4)
        for (int x = 0; x < W; x++)
        {
            float nx = MathF.Abs(x - CX) / (float)CX;
            int archY = 4 + (int)MathF.Round(MathF.Pow(nx, 1.55f) * (H - 6));

            // Subtle dark vaulted spandrel recess above the rib
            for (int y = 4; y < archY - 2; y++)
                c.Set(x, y, Premul(CathPlumDark, 0.56f));

            // Sculpted marble & gold vault rib profile
            c.Set(x, archY - 2, CathInk);
            c.Set(x, archY - 1, MarbleLit);
            c.Set(x, archY, GoldLit);
            c.Set(x, archY + 1, MarbleDark);
            c.Set(x, archY + 2, CathInk);
        }

        // Gilded carved floral vault boss medallion at apex
        c.FillCircle(CX, 6, 4.2f, CathInk);
        c.FillCircle(CX, 6, 3.0f, GoldMid);
        c.FillCircle(CX, 6, 1.6f, GoldSpec);

        return c.ToTexture(gd);
    }

    private static Texture2D BuildCathedralSanctuaryTexture(GraphicsDevice gd)
    {
        // 112 x 48 logical px -> 224 x 96 world px calm dark Gothic triple-arcade sanctuary backdrop
        const int W = 112, H = 48;
        PixelCanvas c = new(W, H);

        // Subtle carved marble cornice header at top
        c.FillRect(0, 0, W, 5, CathInk);
        c.FillRect(1, 1, W - 2, 3, MarbleMid);
        c.FillRect(1, 1, W - 2, 1, MarbleSpec);
        c.FillRect(1, 3, W - 2, 1, GoldLit);

        // Three recessed Gothic blind pointed arches (center wider for arrival sanctuary!)
        int[] archCenters = [20, 56, 92];
        int[] archHalfWs = [13, 19, 13];
        int[] archHeights = [32, 38, 32];

        // Backing marble dado wall (semi-transparent dark plum-marble so it integrates cleanly)
        c.FillRect(2, 5, W - 4, H - 5, Premul(CathPlumDark, 0.72f));

        for (int i = 0; i < 3; i++)
        {
            int ax = archCenters[i];
            int hw = archHalfWs[i];
            int ah = archHeights[i];
            DrawPointedStoneArchFrame(c, ax, H, hw + 2, ah + 2, 2, CathInk, MarbleDark, MarbleMid, MarbleLit, GoldLit);
            c.FillPointedArch(ax, H, hw, ah, Premul(new Color(22, 16, 30), 0.76f));
            // Subtle gilded finial above each niche arch
            DrawGothicFinial(c, ax, H - ah - 2, GoldShadow, GoldMid, GoldLit, CathInk);
        }

        // Low gilded altar wainscot plinth along the floor
        c.FillRect(0, H - 6, W, 6, Premul(CathInk, 0.85f));
        c.FillRect(1, H - 5, W - 2, 4, Premul(MarbleDark, 0.85f));
        c.FillRect(1, H - 5, W - 2, 1, GoldMid);

        return c.ToTexture(gd);
    }

    private static Texture2D BuildCathedralBalconyTexture(GraphicsDevice gd)
    {
        // 32 x 10 logical px -> 64 x 20 world px gilded Gothic choir balcony under-fretwork
        const int W = 32, H = 10;
        PixelCanvas c = new(W, H);

        // Top gilded flange hugging the platform edge
        c.FillRect(0, 0, W, 3, CathInk);
        c.FillRect(0, 1, W, 1, GoldLit);

        // Repeating miniature gilded trefoil Gothic arches (4 per 32px module)
        for (int i = 0; i < 4; i++)
        {
            int x0 = i * 8;
            int mx = x0 + 4;
            c.FillRect(x0, 2, 2, H - 2, CathInk);
            c.FillRect(x0, 2, 1, H - 3, GoldMid);
            c.Set(x0, H - 1, GoldSpec);

            // Pointed miniature gilded arch
            c.Set(mx, 3, GoldSpec);
            c.Set(mx - 1, 4, GoldLit);
            c.Set(mx + 1, 4, GoldLit);
            c.Set(mx - 2, 5, GoldMid);
            c.Set(mx + 2, 5, GoldMid);
            c.Set(mx - 3, 6, GoldShadow);
            c.Set(mx + 3, 6, GoldShadow);
            c.Set(mx, 2, CathInk);
            c.Set(mx - 2, 4, CathInk);
            c.Set(mx + 2, 4, CathInk);
        }

        return c.ToTexture(gd);
    }

    private static Texture2D BuildCathedralCryptArchTexture(GraphicsDevice gd)
    {
        // 80 x 78 logical px -> 160 x 156 world px vaulted marble crypt arch framing each crypt torch
        const int W = 80, H = 78;
        const int CX = W / 2;
        PixelCanvas c = new(W, H);

        DrawStonePierStrip(c, 0, 0, 8, H, CathInk, MarbleDark, MarbleMid, MarbleLit);
        DrawStonePierStrip(c, W - 8, 0, 8, H, CathInk, MarbleDark, MarbleMid, MarbleLit);

        const int archHalfW = 32;
        const int archRise = 26;
        const int springY = 30;
        for (int y = 0; y < springY; y++)
        {
            int span = GothicArchHalfSpan(springY - y, archRise, archHalfW);
            for (int x = 8; x < W - 8; x++)
            {
                int dx = Math.Abs(x - CX);
                if (dx <= span)
                    continue;
                bool edge = dx <= span + 3;
                bool gilt = dx == span + 1;
                Color col = gilt ? GoldLit : edge ? MarbleLit : MarbleDark;
                c.Set(x, y, Premul(col, 0.80f));
            }
        }

        // Gilded reliquary keystone above each crypt torch
        c.FillRect(0, 0, W, 3, CathInk);
        c.FillRect(0, 1, W, 1, MarbleSpec);
        c.FillRect(CX - 3, 2, 7, 7, CathInk);
        c.FillRect(CX - 2, 3, 5, 5, GoldMid);
        c.Set(CX, 5, GoldSpec);

        return c.ToTexture(gd);
    }

    // =========================================================================
    // SHARED PROCEDURAL GEOMETRY HELPERS
    // =========================================================================

    private static void DrawPointedStoneArchFrame(
        PixelCanvas c,
        int cx,
        int bottomY,
        int outerHalfW,
        int totalH,
        int thickness,
        Color ink,
        Color dark,
        Color mid,
        Color lit,
        Color goldAccent)
    {
        int innerHalfW = Math.Max(2, outerHalfW - thickness);
        int archRise = Math.Max(8, (int)(outerHalfW * 1.12f));
        int innerRise = Math.Max(6, archRise - thickness);
        int springY = bottomY - (totalH - archRise);

        for (int y = bottomY - totalH; y < bottomY; y++)
        {
            int outSpan = y < springY ? GothicArchHalfSpan(springY - y, archRise, outerHalfW) : outerHalfW;
            int inSpan = y < springY ? GothicArchHalfSpan(springY - y, innerRise, innerHalfW) : innerHalfW;
            if (outSpan <= 0) continue;

            for (int x = cx - outSpan; x <= cx + outSpan; x++)
            {
                int dx = Math.Abs(x - cx);
                if (dx < inSpan) continue;

                bool outerRim = dx == outSpan || y == bottomY - totalH;
                bool innerRim = dx == inSpan;
                bool innerBevel = dx == inSpan + 1;
                // Subtle alternating stone voussoir blocks along the arch
                bool joint = y >= springY ? ((y % 7) == 0) : (((dx + (springY - y)) % 6) == 0);

                Color col;
                if (outerRim || innerRim)
                    col = ink;
                else if (innerBevel)
                    col = y < springY ? goldAccent : lit;
                else if (joint)
                    col = dark;
                else
                    col = x < cx ? lit : mid;

                c.Set(x, y, col);
            }
        }
    }

    private static void DrawStonePierStrip(PixelCanvas c, int x, int y, int w, int h, Color ink, Color dark, Color mid, Color lit)
    {
        c.FillRect(x, y, w, h, dark);
        c.FillRect(x + 1, y, Math.Max(1, w - 3), h, mid);
        c.FillRect(x + 1, y, 1, h, lit);
        c.FillRect(x, y, 1, h, ink);
        c.FillRect(x + w - 1, y, 1, h, ink);
        for (int cy = y + 10; cy < y + h - 4; cy += 12)
            c.FillRect(x + 1, cy, w - 2, 1, ink);
    }

    private static void DrawAshlarField(
        PixelCanvas c,
        int x0,
        int y0,
        int w,
        int h,
        Color dark,
        Color mid,
        Color lit,
        Color mortar,
        int blockW,
        int blockH,
        float alpha)
    {
        Color pDark = Premul(dark, alpha);
        Color pMid = Premul(mid, alpha);
        Color pLit = Premul(lit, alpha);
        Color pMortar = Premul(mortar, alpha * 0.72f);

        for (int y = y0; y < y0 + h; y++)
        {
            int row = (y - y0) / blockH;
            int ry = (y - y0) % blockH;
            int offset = (row & 1) * (blockW / 2);

            for (int x = x0; x < x0 + w; x++)
            {
                int colIdx = (x - x0 + offset) / blockW;
                int rx = (x - x0 + offset) % blockW;

                if (ry == 0 || rx == 0)
                {
                    c.Set(x, y, pMortar);
                }
                else if (ry == 1 && rx < blockW - 1)
                {
                    c.Set(x, y, pLit);
                }
                else if (ry == blockH - 1 || rx == blockW - 1)
                {
                    c.Set(x, y, pDark);
                }
                else
                {
                    // Deterministic subtle 2-tone ashlar block variation (clean clusters, zero noise!)
                    uint hash = (uint)(colIdx * 73856093 ^ row * 19349663);
                    hash ^= hash >> 13;
                    c.Set(x, y, (hash & 3) == 0 ? pDark : pMid);
                }
            }
        }
    }

    /// <summary>
    /// Computes half-width of an authentic two-center pointed Gothic ogive arch at vertical rise dy (0..archH).
    /// </summary>
    private static int GothicArchHalfSpan(int dy, int archH, int halfW)
    {
        if (dy < 0 || dy >= archH || halfW <= 0)
            return 0;
        const float k = 0.65f;
        float offset = k * halfW;
        float radius = halfW + offset;
        float fullH = halfW * MathF.Sqrt(1f + 2f * k);
        float yNorm = (dy / (float)Math.Max(1, archH)) * fullH;
        float under = radius * radius - yNorm * yNorm;
        if (under <= 0f)
            return 0;
        return Math.Max(0, (int)MathF.Round(MathF.Sqrt(under) - offset));
    }

    private static Color Premul(Color c, float alpha)
    {
        float a = MathHelper.Clamp(alpha, 0f, 1f);
        return new Color(
            (int)MathF.Round(c.R * a),
            (int)MathF.Round(c.G * a),
            (int)MathF.Round(c.B * a),
            (int)MathF.Round(c.A * a));
    }

    // =========================================================================
    // SELF-CONTAINED BOUNDED LOGICAL PIXEL CANVAS
    // =========================================================================

    private sealed class PixelCanvas
    {
        public readonly int Width;
        public readonly int Height;
        private readonly Color[] _pixels;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _pixels = new Color[width * height];
        }

        public void Set(int x, int y, Color c)
        {
            if ((uint)x < (uint)Width && (uint)y < (uint)Height)
                _pixels[y * Width + x] = c;
        }

        public void SetRaw(int x, int y, Color c) => Set(x, y, c);

        public void Blend(int x, int y, Color srcPremul)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
                return;
            int idx = y * Width + x;
            Color dst = _pixels[idx];
            if (srcPremul.A == 255 || dst.A == 0)
            {
                _pixels[idx] = srcPremul;
                return;
            }
            float invA = 1f - srcPremul.A / 255f;
            _pixels[idx] = new Color(
                Math.Min(255, srcPremul.R + (int)(dst.R * invA)),
                Math.Min(255, srcPremul.G + (int)(dst.G * invA)),
                Math.Min(255, srcPremul.B + (int)(dst.B * invA)),
                Math.Min(255, srcPremul.A + (int)(dst.A * invA)));
        }

        public void FillRect(int x, int y, int w, int h, Color c)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(Width, x + w);
            int y1 = Math.Min(Height, y + h);
            for (int py = y0; py < y1; py++)
            {
                int row = py * Width;
                for (int px = x0; px < x1; px++)
                    _pixels[row + px] = c;
            }
        }

        public void ClearRect(int x, int y, int w, int h) => FillRect(x, y, w, h, Color.Transparent);

        public void StrokeRect(int x, int y, int w, int h, Color c)
        {
            FillRect(x, y, w, 1, c);
            FillRect(x, y + h - 1, w, 1, c);
            FillRect(x, y, 1, h, c);
            FillRect(x + w - 1, y, 1, h, c);
        }

        public void FillCircle(float cx, float cy, float r, Color c)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(cx - r));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + r));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - r));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + r));
            float r2 = r * r;
            for (int py = y0; py <= y1; py++)
            {
                float dy = py - cy;
                int row = py * Width;
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px - cx;
                    if (dx * dx + dy * dy <= r2)
                        _pixels[row + px] = c;
                }
            }
        }

        public void DrawRing(float cx, float cy, float rInner, float rOuter, Color c)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(cx - rOuter));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + rOuter));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - rOuter));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + rOuter));
            float rIn2 = rInner * rInner;
            float rOut2 = rOuter * rOuter;
            for (int py = y0; py <= y1; py++)
            {
                float dy = py - cy;
                int row = py * Width;
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px - cx;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= rIn2 && d2 <= rOut2)
                        _pixels[row + px] = c;
                }
            }
        }

        public void DrawBeveledRing(float cx, float cy, float rInner, float rOuter, Color dark, Color mid, Color lit, Color spec)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(cx - rOuter));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + rOuter));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - rOuter));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + rOuter));
            float rIn2 = rInner * rInner;
            float rOut2 = rOuter * rOuter;
            for (int py = y0; py <= y1; py++)
            {
                float dy = py - cy;
                int row = py * Width;
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px - cx;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < rIn2 || d2 > rOut2) continue;
                    float r = MathF.Sqrt(d2);
                    float bevel = (-dx - dy) / MathF.Max(1f, r);
                    Color col = bevel > 0.55f ? spec : bevel > 0.10f ? lit : bevel < -0.35f ? dark : mid;
                    _pixels[row + px] = col;
                }
            }
        }

        public void FillPointedArch(int cx, int bottomY, int halfW, int totalH, Color c)
        {
            int archRise = Math.Max(6, (int)(halfW * 1.12f));
            int springY = bottomY - (totalH - archRise);
            for (int y = bottomY - totalH; y < bottomY; y++)
            {
                int span = y < springY ? GothicArchHalfSpan(springY - y, archRise, halfW) : halfW;
                if (span <= 0) continue;
                FillRect(cx - span, y, span * 2 + 1, 1, c);
            }
        }

        public void ApplyOutline(Color ink)
        {
            Color[] copy = (Color[])_pixels.Clone();
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int idx = y * Width + x;
                    if (copy[idx].A != 0)
                        continue;

                    bool adj =
                        (x > 0 && copy[idx - 1].A != 0) ||
                        (x + 1 < Width && copy[idx + 1].A != 0) ||
                        (y > 0 && copy[idx - Width].A != 0) ||
                        (y + 1 < Height && copy[idx + Width].A != 0);

                    if (adj)
                        _pixels[idx] = ink;
                }
            }
        }

        public Texture2D ToTexture(GraphicsDevice gd)
        {
            Texture2D tex = new(gd, Width, Height);
            tex.SetData(_pixels);
            return tex;
        }
    }
}
