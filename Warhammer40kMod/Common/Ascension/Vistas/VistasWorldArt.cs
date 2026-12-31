using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// World-space renderer invoked inside VistasSystem.PostDrawTiles (behind players, NPCs, and projectiles).
/// Renders the five real landmarks' atmospheric phenomena (gothic city rain/embers, cathedral window rays,
/// industrial crane steam, alien spores, emerald tomb glyphs), distinctive pixel architectural framing,
/// animated entrance signposts near Conquest.Site, and nearby faction crests near Conquest.Post.
/// Never calls SpriteBatch.Begin or End.
/// </summary>
internal static class VistasWorldArt
{
    private const float ScreenPad = 280f;

    // 6 distinct procedural 5x7 geometric emerald tomb glyph bitmasks (5 bits per row)
    private static readonly byte[,] TombGlyphs =
    {
        { 0b00100, 0b01010, 0b10101, 0b01010, 0b00100, 0b00100, 0b01110 }, // Ankh diamond
        { 0b11111, 0b10001, 0b10101, 0b10001, 0b11011, 0b00100, 0b01110 }, // Monolith gate
        { 0b01110, 0b10001, 0b00100, 0b01110, 0b00100, 0b10001, 0b01110 }, // Phase eye
        { 0b00100, 0b01110, 0b10101, 0b00100, 0b00100, 0b01010, 0b10001 }, // Obelisk spear
        { 0b10001, 0b11011, 0b10101, 0b10001, 0b01110, 0b00100, 0b11111 }, // Crown circuit
        { 0b01110, 0b00100, 0b11111, 0b00100, 0b01010, 0b10001, 0b01110 }  // Spatial node
    };

    internal static void Draw(SpriteBatch sb, VistasRuntime rt)
    {
        Player player = Main.LocalPlayer;
        if (player == null || !player.active) return;

        bool doAtmo = VistasOptions.AtmosphericsEnabled;
        bool doMarkers = VistasOptions.MarkersEnabled;
        if (!doAtmo && !doMarkers) return;

        bool low = VistasOptions.LowEffects;
        float intensity = VistasOptions.IntensityScale;
        float calm = rt.BattleCalm;
        float time = rt.AnimTick * 0.05f;

        Rectangle view = new(
            (int)(Main.screenPosition.X - ScreenPad),
            (int)(Main.screenPosition.Y - ScreenPad),
            Main.screenWidth + (int)(ScreenPad * 2f),
            Main.screenHeight + (int)(ScreenPad * 2f));

        // 1. Landmark architectural atmospherics & animated entrance signposts near Conquest.Site(s)
        for (int s = 0; s < Conquest.Sites; s++)
        {
            Vector2 site = Conquest.Site(s);
            if (site == Vector2.Zero) continue;

            float w = rt.SiteWeights[s];
            bool siteVisible = view.Contains((int)site.X, (int)site.Y);

            if (doAtmo && w > 0.015f)
            {
                float k = MathHelper.Clamp(w * intensity * calm, 0f, 1f);
                if (k > 0.01f)
                    DrawSiteAtmospherics(sb, s, site, k, time, low, siteVisible);
            }

            if (doMarkers && siteVisible)
            {
                float markerAlpha = MathHelper.Clamp((0.45f + 0.55f * Math.Max(w, 0.35f)) * (0.45f + 0.55f * calm), 0.25f, 1f);
                DrawEntranceSignpost(sb, rt, player, s, site, markerAlpha, time, low);
            }
        }

        // 2. Nearby faction crests on world frame near Conquest.Post(f)
        if (doMarkers)
        {
            float postCalm = 0.42f + 0.58f * calm;
            DrawNearbyFactionCrests(sb, rt, player, view, postCalm, time, low);
        }

        // 3. Capped ambient world particles (rain/embers, cathedral motes, crane steam, spores, tomb glyphs)
        if (doAtmo && rt.ActiveWeight > 0.015f && intensity > 0.01f)
            DrawParticles(sb, rt, view, intensity * calm, low);
    }

    // =========================================================================
    // 1. Distinctive World-Space Atmospherics (Works above ground AND underground!)
    // =========================================================================

    private static void DrawSiteAtmospherics(SpriteBatch sb, int site, Vector2 siteFeet, float k, float time, bool low, bool siteVisible)
    {
        ref readonly VistasTheme t = ref VistasPalette.Get(site);
        float flash = VistasOptions.FlashScale;

        switch (site)
        {
            case 0: // Gothic City — wrought-iron eaves framing & warm wet brazier underglow
            {
                if (!siteVisible) break;
                float flick = low ? 0.85f : 0.78f + 0.22f * MathF.Sin(time * 2.3f);
                // Subtle arched wrought-iron gothic lantern cornice flanking the arrival plaza
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = siteFeet.X + side * 124f;
                    float py = siteFeet.Y - 122f;
                    VistasDraw.WorldRect(sb, px - 4f, py, 8f, 122f, t.Ink * (0.42f * k));
                    VistasDraw.WorldRect(sb, px - 2f, py + 4f, 4f, 114f, t.Shadow * (0.46f * k));
                    VistasDraw.WorldRect(sb, px - 8f, py - 4f, 16f, 6f, t.Mid * (0.48f * k));
                    VistasDraw.WorldRect(sb, px - 4f, py + 4f, 8f, 10f, t.Accent * (0.58f * k * flick));
                    if (!low)
                        VistasDraw.WorldBox(sb, new Vector2(px, py + 10f), 26f, 26f, VistasDraw.Additive(t.Accent, 0.16f * k * flick * flash));
                }
                break;
            }

            case 1: // Ornate Cathedral — Volumetric Diagonal Stained-Glass Window Rays
            {
                int rayCount = low ? 3 : 5;
                float spacing = low ? 150f : 118f;
                float startX = siteFeet.X - (rayCount - 1) * spacing * 0.5f;

                for (int i = 0; i < rayCount; i++)
                {
                    float topX = startX + i * spacing;
                    float topY = siteFeet.Y - 252f;
                    float sway = low ? 0f : MathF.Sin(time * 0.55f + i * 1.4f) * 0.18f;
                    float rayAlpha = (0.13f + sway * 0.04f) * k * (0.65f + 0.35f * flash);

                    // Upper lancet window tracery frame silhouette
                    VistasDraw.WorldRect(sb, topX - 12f, topY - 20f, 24f, 24f, t.Ink * (0.34f * k));
                    VistasDraw.WorldRect(sb, topX - 8f, topY - 16f, 16f, 18f, t.Accent * (0.36f * k));
                    VistasDraw.WorldRect(sb, topX - 2f, topY - 16f, 4f, 18f, t.Shadow * (0.40f * k));

                    // Stepped volumetric diagonal light shaft descending into the sanctuary
                    int steps = low ? 7 : 12;
                    Color prism = (i & 1) == 0 ? t.Accent : Color.Lerp(t.Accent, t.Secondary, 0.32f);
                    for (int st = 0; st < steps; st++)
                    {
                        float f = st / (float)steps;
                        float sx = topX - 10f + f * 78f;
                        float sy = topY + f * 246f;
                        float rw = 20f + f * 26f;
                        float segFade = MathF.Sin(MathHelper.Clamp(f, 0.04f, 0.96f) * MathHelper.Pi);
                        VistasDraw.WorldRect(sb, sx, sy, rw, 24f, VistasDraw.Additive(prism, rayAlpha * (0.38f + 0.62f * segFade)));
                        if (!low)
                            VistasDraw.WorldRect(sb, sx + rw * 0.35f, sy, rw * 0.30f, 24f, VistasDraw.Additive(Color.White, rayAlpha * 0.35f * segFade));
                    }
                }
                break;
            }

            case 2: // Factory Works — Overhead Steel Gantry Crane & Steam Exhaust Pipes
            {
                if (!siteVisible) break;
                float beamY = siteFeet.Y - 188f;
                float leftX = siteFeet.X - 176f;
                float spanW = 352f;

                // Overhead steel truss girder & diagonal lattice struts
                VistasDraw.WorldRect(sb, leftX, beamY, spanW, 10f, t.Ink * (0.56f * k));
                VistasDraw.WorldRect(sb, leftX + 2f, beamY + 2f, spanW - 4f, 6f, t.Shadow * (0.58f * k));
                VistasDraw.WorldRect(sb, leftX + 2f, beamY + 2f, spanW - 4f, 2f, t.Lit * (0.45f * k));

                // Subtle yellow-black industrial chevron end-plates
                for (int side = 0; side < 2; side++)
                {
                    float ex = side == 0 ? leftX : leftX + spanW - 18f;
                    VistasDraw.WorldRect(sb, ex, beamY - 2f, 18f, 14f, t.Ink * (0.62f * k));
                    VistasDraw.WorldRect(sb, ex + 4f, beamY + 2f, 4f, 6f, t.Accent * (0.56f * k));
                    VistasDraw.WorldRect(sb, ex + 10f, beamY + 2f, 4f, 6f, t.Accent * (0.56f * k));
                }

                // Slowly traversing overhead crane trolley & gently swaying iron hook
                float trolleyFrac = low ? 0.68f : 0.5f + 0.28f * MathF.Sin(time * 0.22f);
                float trolleyX = VistasDraw.Snap2(leftX + 42f + trolleyFrac * (spanW - 84f));
                VistasDraw.WorldRect(sb, trolleyX - 12f, beamY + 8f, 24f, 10f, t.Ink * (0.64f * k));
                VistasDraw.WorldRect(sb, trolleyX - 8f, beamY + 10f, 16f, 6f, t.Mid * (0.64f * k));

                float hookSway = low ? 0f : MathF.Sin(time * 0.65f) * 5f;
                Vector2 hookTop = new(trolleyX, beamY + 18f);
                Vector2 hookBot = new(trolleyX + hookSway, beamY + 62f);
                VistasDraw.WorldLine(sb, hookTop, hookBot, t.Shadow * (0.58f * k), 2f);
                VistasDraw.WorldBox(sb, hookBot + new Vector2(0f, 4f), 10f, 8f, t.Ink * (0.62f * k));
                VistasDraw.WorldBox(sb, hookBot + new Vector2(0f, 4f), 6f, 4f, t.Lit * (0.58f * k));

                // Side steam manifold vents
                for (int side = -1; side <= 1; side += 2)
                {
                    float vx = siteFeet.X + side * 138f;
                    float vy = siteFeet.Y - 94f;
                    VistasDraw.WorldRect(sb, vx - 6f, vy, 12f, 22f, t.Ink * (0.50f * k));
                    VistasDraw.WorldRect(sb, vx - 4f, vy + 2f, 8f, 18f, t.Mid * (0.48f * k));
                    VistasDraw.WorldRect(sb, vx - 8f, vy - 2f, 16f, 4f, t.Lit * (0.46f * k));
                }
                break;
            }

            case 3: // Organic Underground Hive — Chitinous Rib-Arches & Bioluminescent Spore Tendrils
            {
                if (!siteVisible) break;
                float pulse = low ? 0.78f : 0.65f + 0.35f * MathF.Sin(time * 1.15f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float rx = siteFeet.X + side * 126f;
                    // Curved segmented chitin rib rising & arching inward
                    for (int seg = 0; seg < 7; seg++)
                    {
                        float f = seg / 6f;
                        float curve = -side * (f * f * 34f);
                        float ry = siteFeet.Y - seg * 20f - 12f;
                        float rw = 12f - f * 4f;
                        VistasDraw.WorldBox(sb, new Vector2(rx + curve, ry), rw + 4f, 18f, t.Ink * (0.44f * k));
                        VistasDraw.WorldBox(sb, new Vector2(rx + curve, ry), rw, 14f, t.Mid * (0.48f * k));
                    }

                    // Hanging gently swaying spore filament & bioluminescent sac
                    float sway = low ? 0f : MathF.Sin(time * 0.9f + side) * 4f;
                    Vector2 tip = new(rx - side * 28f, siteFeet.Y - 134f);
                    Vector2 bulb = tip + new Vector2(sway, 28f);
                    VistasDraw.WorldLine(sb, tip, bulb, t.Lit * (0.46f * k), 2f);
                    VistasDraw.WorldBox(sb, bulb, 10f, 10f, t.Ink * (0.50f * k));
                    VistasDraw.WorldBox(sb, bulb, 6f, 6f, t.Accent * (0.68f * k * pulse));
                    if (!low)
                        VistasDraw.WorldBox(sb, bulb, 20f, 20f, VistasDraw.Additive(t.Accent, 0.16f * k * pulse * flash));
                }
                break;
            }

            default: // Spatial Underground Tomb — Obsidian Phase Brackets & Rising Emerald Conduit Columns
            {
                if (!siteVisible) break;
                float pulse = low ? 0.80f : 0.68f + 0.32f * MathF.Sin(time * 1.25f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float ox = siteFeet.X + side * 128f;
                    float topY = siteFeet.Y - 146f;
                    // Beveled obsidian architectural pylon column
                    VistasDraw.WorldRect(sb, ox - 8f, topY, 16f, 146f, t.Ink * (0.52f * k));
                    VistasDraw.WorldRect(sb, ox - 6f, topY + 4f, 12f, 138f, t.Shadow * (0.56f * k));
                    VistasDraw.WorldRect(sb, ox - 2f, topY + 12f, 4f, 122f, t.Accent * (0.58f * k * pulse));

                    // Stepped phase-circuit chevrons
                    for (int n = 0; n < 3; n++)
                    {
                        float ny = topY + 28f + n * 38f;
                        VistasDraw.WorldRect(sb, ox - 10f, ny, 20f, 4f, t.Lit * (0.48f * k));
                        VistasDraw.WorldRect(sb, ox - 6f, ny, 12f, 2f, t.Accent * (0.66f * k * pulse));
                    }

                    // Faint vertical gauss halo along the conduit
                    if (!low)
                        VistasDraw.WorldRect(sb, ox - 6f, topY + 8f, 12f, 130f, VistasDraw.Additive(t.Accent, 0.11f * k * pulse * flash));
                }
                break;
            }
        }
    }

    // =========================================================================
    // 2. Animated Entrance Signpost near Conquest.Site(s)
    // =========================================================================

    private static void DrawEntranceSignpost(
        SpriteBatch sb,
        VistasRuntime rt,
        Player player,
        int site,
        Vector2 siteFeet,
        float alpha,
        float time,
        bool low)
    {
        ref readonly VistasTheme t = ref VistasPalette.Get(site);
        float flash = VistasOptions.FlashScale;

        // Place cleanly to the left flank of the landing pad, grounded at siteFeet.Y
        Vector2 basePos = new(VistasDraw.Snap2(siteFeet.X - 50f), VistasDraw.Snap2(siteFeet.Y));

        // Common carved plinth base (bold ink silhouette + 3-value stone/metal cluster)
        VistasDraw.WorldRect(sb, basePos.X - 18f, basePos.Y - 12f, 36f, 12f, t.Ink * (0.94f * alpha));
        VistasDraw.WorldRect(sb, basePos.X - 16f, basePos.Y - 10f, 32f, 8f, t.Shadow * alpha);
        VistasDraw.WorldRect(sb, basePos.X - 14f, basePos.Y - 10f, 28f, 2f, t.Lit * (0.85f * alpha));

        // Vertical signpost mast (84px tall)
        float topY = basePos.Y - 94f;
        VistasDraw.WorldRect(sb, basePos.X - 5f, topY, 10f, 84f, t.Ink * (0.92f * alpha));
        VistasDraw.WorldRect(sb, basePos.X - 3f, topY + 2f, 6f, 80f, t.Mid * alpha);
        VistasDraw.WorldRect(sb, basePos.X - 3f, topY + 2f, 2f, 80f, t.Lit * (0.78f * alpha));

        // Landmark-specific animated finial & heraldic ornament
        switch (site)
        {
            case 0: // Gothic City — wrought-iron streetlamp arm, flickering amber lantern & swaying storm pennant
            {
                float flick = low ? 0.85f : 0.78f + 0.22f * MathF.Sin(time * 2.8f);
                // Bracket arm pointing right toward entrance
                VistasDraw.WorldRect(sb, basePos.X + 2f, topY + 8f, 22f, 6f, t.Ink * alpha);
                VistasDraw.WorldRect(sb, basePos.X + 4f, topY + 10f, 18f, 2f, t.Lit * alpha);
                // Hanging gothic lantern
                float lx = basePos.X + 20f;
                float ly = topY + 14f;
                VistasDraw.WorldRect(sb, lx - 6f, ly, 12f, 14f, t.Ink * alpha);
                VistasDraw.WorldRect(sb, lx - 4f, ly + 2f, 8f, 10f, t.Accent * (alpha * flick));
                VistasDraw.WorldRect(sb, lx - 2f, ly + 4f, 4f, 6f, Color.White * (0.72f * alpha * flick));
                if (!low)
                    VistasDraw.WorldBox(sb, new Vector2(lx, ly + 7f), 26f, 26f, VistasDraw.Additive(t.Accent, 0.24f * alpha * flick * flash));
                // Animated waving pennant on left side of post
                DrawWavingPennant(sb, basePos.X - 5f, topY + 20f, -1, t.Shadow, t.Accent, t.Ink, alpha, time, low);
                break;
            }

            case 1: // Ornate Cathedral — gilded rose-finial arch & swinging silk banner
            {
                float shimmer = low ? 0.85f : 0.76f + 0.24f * MathF.Sin(time * 1.6f);
                // Pointed golden arch crown
                VistasDraw.WorldRect(sb, basePos.X - 12f, topY - 14f, 24f, 18f, t.Ink * alpha);
                VistasDraw.WorldRect(sb, basePos.X - 10f, topY - 12f, 20f, 14f, t.Shadow * alpha);
                VistasDraw.WorldRect(sb, basePos.X - 6f, topY - 8f, 12f, 8f, t.Secondary * alpha);
                VistasDraw.WorldRect(sb, basePos.X - 2f, topY - 18f, 4f, 20f, t.Accent * (alpha * shimmer));
                VistasDraw.WorldRect(sb, basePos.X - 8f, topY - 12f, 16f, 2f, t.Accent * (alpha * shimmer));
                // Crossbar & hanging sacred banner
                VistasDraw.WorldRect(sb, basePos.X - 14f, topY + 10f, 28f, 6f, t.Ink * alpha);
                VistasDraw.WorldRect(sb, basePos.X - 12f, topY + 12f, 24f, 2f, t.Accent * alpha);
                float sway = low ? 0f : VistasDraw.Snap2(MathF.Sin(time * 1.1f) * 2f);
                VistasDraw.WorldRect(sb, basePos.X - 10f, topY + 16f, 20f, 20f, t.Ink * (0.88f * alpha));
                VistasDraw.WorldRect(sb, basePos.X - 8f, topY + 16f, 16f, 18f, t.Shadow * alpha);
                VistasDraw.WorldRect(sb, basePos.X - 6f + sway, topY + 34f, 12f, 10f, t.Accent * (0.85f * alpha));
                VistasDraw.WorldRect(sb, basePos.X - 2f, topY + 20f, 4f, 12f, t.Accent * alpha);
                if (!low)
                    VistasDraw.WorldBox(sb, new Vector2(basePos.X, topY - 6f), 28f, 28f, VistasDraw.Additive(t.Accent, 0.20f * alpha * shimmer * flash));
                break;
            }

            case 2: // Factory Works — rotating 2x2 pixel cogwheel & steam vent elbow
            {
                int cogFrame = low ? 0 : (rt.AnimTick / 12) & 1;
                Vector2 cogC = new(basePos.X, topY + 4f);
                // Stepped 8-tooth pixel cogwheel alternating cardinal/diagonal teeth
                VistasDraw.WorldBox(sb, cogC, 22f, 22f, t.Ink * alpha);
                VistasDraw.WorldBox(sb, cogC, 16f, 16f, t.Mid * alpha);
                if (cogFrame == 0)
                {
                    VistasDraw.WorldBox(sb, cogC + new Vector2(0f, -12f), 6f, 4f, t.Lit * alpha);
                    VistasDraw.WorldBox(sb, cogC + new Vector2(0f, 12f), 6f, 4f, t.Lit * alpha);
                    VistasDraw.WorldBox(sb, cogC + new Vector2(-12f, 0f), 4f, 6f, t.Lit * alpha);
                    VistasDraw.WorldBox(sb, cogC + new Vector2(12f, 0f), 4f, 6f, t.Lit * alpha);
                }
                else
                {
                    VistasDraw.WorldBox(sb, cogC + new Vector2(-10f, -10f), 6f, 6f, t.Lit * alpha);
                    VistasDraw.WorldBox(sb, cogC + new Vector2(10f, -10f), 6f, 6f, t.Lit * alpha);
                    VistasDraw.WorldBox(sb, cogC + new Vector2(-10f, 10f), 6f, 6f, t.Lit * alpha);
                    VistasDraw.WorldBox(sb, cogC + new Vector2(10f, 10f), 6f, 6f, t.Lit * alpha);
                }
                VistasDraw.WorldBox(sb, cogC, 8f, 8f, t.Ink * alpha);
                VistasDraw.WorldBox(sb, cogC, 4f, 4f, t.Accent * alpha);

                // Side vent elbow + miniature steam puff cycle
                VistasDraw.WorldRect(sb, basePos.X + 4f, topY + 22f, 14f, 6f, t.Ink * alpha);
                VistasDraw.WorldRect(sb, basePos.X + 12f, topY + 16f, 6f, 8f, t.Lit * alpha);
                if (!low)
                {
                    float puff = VistasDraw.Frac(time * 0.35f);
                    float py = topY + 12f - puff * 20f;
                    float px = basePos.X + 15f + puff * 10f;
                    VistasDraw.WorldBox(sb, new Vector2(px, py), 6f + puff * 8f, 4f + puff * 6f, t.Secondary * ((1f - puff) * 0.45f * alpha));
                }
                break;
            }

            case 3: // Organic Underground Hive — curved chitin rib-totem & pulsing suspended spore bulb
            {
                float pulse = low ? 0.80f : 0.62f + 0.38f * MathF.Sin(time * 1.4f);
                // Curved chitinous rib horn crowning the mast
                VistasDraw.WorldRect(sb, basePos.X - 6f, topY - 10f, 16f, 12f, t.Ink * alpha);
                VistasDraw.WorldRect(sb, basePos.X + 2f, topY - 14f, 18f, 8f, t.Mid * alpha);
                VistasDraw.WorldRect(sb, basePos.X + 14f, topY - 8f, 8f, 8f, t.Lit * alpha);

                // Swaying bio-filament + glowing spore sac
                float sway = low ? 0f : MathF.Sin(time * 1.2f) * 3f;
                Vector2 stem = new(basePos.X + 18f, topY);
                Vector2 sac = new(basePos.X + 18f + sway, topY + 18f);
                VistasDraw.WorldLine(sb, stem, sac, t.Lit * alpha, 2f);
                VistasDraw.WorldBox(sb, sac, 14f, 14f, t.Ink * alpha);
                VistasDraw.WorldBox(sb, sac, 10f, 10f, t.Accent * (alpha * pulse));
                VistasDraw.WorldBox(sb, sac, 4f, 4f, t.Secondary * (0.9f * alpha * pulse));
                if (!low)
                    VistasDraw.WorldBox(sb, sac, 26f, 26f, VistasDraw.Additive(t.Accent, 0.22f * alpha * pulse * flash));
                break;
            }

            default: // Spatial Underground Tomb — hovering beveled obsidian obelisk & orbiting emerald chevrons
            {
                float pulse = low ? 0.82f : 0.68f + 0.32f * MathF.Sin(time * 1.5f);
                float bob = low ? 0f : VistasDraw.Snap2(MathF.Sin(time * 1.1f) * 4f);
                Vector2 core = new(basePos.X, topY - 12f + bob);

                // Hovering stepped obelisk crystal above mast
                VistasDraw.WorldBox(sb, core, 16f, 24f, t.Ink * alpha);
                VistasDraw.WorldBox(sb, core, 12f, 20f, t.Shadow * alpha);
                VistasDraw.WorldBox(sb, core + new Vector2(0f, -12f), 8f, 6f, t.Mid * alpha);
                VistasDraw.WorldBox(sb, core, 4f, 14f, t.Accent * (alpha * pulse));

                // Twin orbiting emerald glyph chevrons
                float orbitX = low ? 14f : MathF.Cos(time * 1.3f) * 16f;
                VistasDraw.WorldBox(sb, core + new Vector2(orbitX, -2f), 4f, 6f, t.Accent * (0.85f * alpha));
                VistasDraw.WorldBox(sb, core + new Vector2(-orbitX, 4f), 4f, 6f, t.Secondary * (0.75f * alpha));
                if (!low)
                    VistasDraw.WorldBox(sb, core, 28f, 34f, VistasDraw.Additive(t.Accent, 0.20f * alpha * pulse * flash));
                break;
            }
        }

        // Site seal progress pip strip embedded cleanly on the signpost plinth (live Conquest.Rank data!)
        int[] factions = rt.SiteFactions[site];
        if (factions.Length > 0)
        {
            int pipSpan = factions.Length * 6 - 2;
            float px0 = VistasDraw.Snap2(basePos.X - pipSpan * 0.5f);
            float py = basePos.Y - 8f;
            for (int i = 0; i < factions.Length; i++)
            {
                int rank = Conquest.Rank(player, factions[i]);
                Color pipColor = rank >= 3
                    ? TacticalChrome.GoldBright
                    : rank > 0 ? Color.Lerp(Conquest.Tint(factions[i]), Color.White, 0.25f) : new Color(40, 44, 56);
                VistasDraw.WorldRect(sb, px0 + i * 6f, py, 4f, 4f, pipColor * alpha);
            }
        }
    }

    private static void DrawWavingPennant(SpriteBatch sb, float anchorX, float anchorY, int dir, Color body, Color trim, Color ink, float alpha, float time, bool low)
    {
        for (int seg = 0; seg < 4; seg++)
        {
            int wave = low ? 0 : (int)MathF.Round(MathF.Sin(time * 2.2f - seg * 0.8f)) * 2;
            float sx = anchorX + (dir < 0 ? -(seg + 1) * 6f : seg * 6f);
            float sy = anchorY + wave;
            float sh = 14f - seg * 2f;
            VistasDraw.WorldRect(sb, sx, sy - 2f, 6f, sh + 4f, ink * (0.88f * alpha));
            VistasDraw.WorldRect(sb, sx, sy, 6f, sh, seg == 3 ? trim * alpha : body * alpha);
            VistasDraw.WorldRect(sb, sx, sy, 6f, 2f, trim * (0.85f * alpha));
        }
    }

    // =========================================================================
    // 3. Nearby Faction Crests on World Frame near Conquest.Post(f)
    // =========================================================================

    private static void DrawNearbyFactionCrests(
        SpriteBatch sb,
        VistasRuntime rt,
        Player player,
        Rectangle view,
        float alpha,
        float time,
        bool low)
    {
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float maxRangeSq = 1280f * 1280f;

        for (int f = 0; f < Conquest.Factions; f++)
        {
            Vector2 post = Conquest.Post(f);
            if (post == Vector2.Zero) continue;
            if (Vector2.DistanceSquared(camCenter, post) > maxRangeSq) continue;

            int home = Conquest.Home(f);
            Vector2 crestCenter = new(VistasDraw.Snap2(post.X), VistasDraw.Snap2(post.Y - 72f));
            if (!view.Contains((int)crestCenter.X, (int)crestCenter.Y)) continue;

            ref readonly VistasTheme t = ref VistasPalette.Get(home);
            Color fTint = Conquest.Tint(f);
            int rank = Conquest.Rank(player, f);
            bool atPost = !rt.BattleActive && Conquest.At(player, f, 200f);
            bool cleared = rank >= 3;
            bool trialReady = rank == 2;

            float pulse = low ? 0.85f : 0.72f + 0.28f * MathF.Sin(time * 1.9f + f * 0.7f);
            float crestAlpha = MathHelper.Clamp(alpha * (atPost ? 1f : 0.88f), 0.25f, 1f);

            // Architectural sconce backing behind the crest (28x28 outer + site-themed frame + pennant tail)
            Color rimColor = cleared
                ? TacticalChrome.GoldBright
                : trialReady ? Color.Lerp(fTint, Color.White, 0.35f) * pulse
                : atPost ? TacticalChrome.GoldMid : t.Lit * 0.8f;

            DrawSitePostAccent(sb, home, crestCenter, in t, crestAlpha, time, low);

            // Subtle sway on decorative pennant tail under the crest
            float tailSway = low ? 0f : VistasDraw.Snap2(MathF.Sin(time * 1.5f + f) * 2f);
            VistasDraw.WorldRect(sb, crestCenter.X - 6f + tailSway, crestCenter.Y + 14f, 12f, 10f, t.Ink * (0.78f * crestAlpha));
            VistasDraw.WorldRect(sb, crestCenter.X - 4f + tailSway, crestCenter.Y + 14f, 8f, 8f, Color.Lerp(fTint, t.Shadow, 0.45f) * (0.85f * crestAlpha));

            // Sconce outer ink & architectural brackets
            VistasDraw.WorldBox(sb, crestCenter, 30f, 30f, t.Ink * (0.94f * crestAlpha));
            VistasDraw.WorldBox(sb, crestCenter, 26f, 26f, rimColor * (0.86f * crestAlpha));

            // Cleared crown ornament on top of sconce
            if (cleared)
            {
                VistasDraw.WorldRect(sb, crestCenter.X - 8f, crestCenter.Y - 19f, 16f, 4f, t.Ink * crestAlpha);
                VistasDraw.WorldRect(sb, crestCenter.X - 6f, crestCenter.Y - 19f, 12f, 2f, TacticalChrome.GoldBright * crestAlpha);
                VistasDraw.WorldRect(sb, crestCenter.X - 2f, crestCenter.Y - 21f, 4f, 4f, Color.White * (0.85f * crestAlpha));
            }
            else if (trialReady && !low)
            {
                VistasDraw.WorldBox(sb, crestCenter, 36f, 36f, VistasDraw.Additive(fTint, 0.22f * crestAlpha * pulse * VistasOptions.FlashScale));
            }

            // Crisp 20x20 faction heraldry emblem inside world coordinates
            Vector2 topLeft = crestCenter - new Vector2(10f, 10f) - Main.screenPosition;
            Rectangle emblemRect = new((int)MathF.Round(topLeft.X), (int)MathF.Round(topLeft.Y), 20, 20);
            VistasCrests.DrawFactionCrest(sb, emblemRect, f, dimmed: rank == 0 && !atPost, alpha: crestAlpha);

            // 3 compact rank pips directly beneath the sconce
            for (int r = 0; r < 3; r++)
            {
                float px = crestCenter.X - 8f + r * 6f;
                float py = crestCenter.Y + 16f;
                bool lit = r < rank;
                Color pip = lit ? (cleared ? TacticalChrome.GoldBright : fTint) : new Color(26, 28, 38);
                VistasDraw.WorldRect(sb, px, py, 4f, 4f, pip * crestAlpha);
            }

            // Minimal crisp world-frame nameplate ONLY when standing right at the post out of combat and menus
            if (atPost && !Main.hideUI && !Main.playerInventory && !Main.ingameOptionsWindow
                && !Main.inFancyUI && !Main.mapFullscreen && !Main.drawingPlayerChat && !WarAtlas.Visible)
            {
                string name = Conquest.Faction(f);
                if (!string.IsNullOrEmpty(name))
                {
                    string rankLabel = Words.Text("Ascension.Vistas.Rank" + Math.Clamp(rank, 0, 3));
                    string line = $"{name} · {rankLabel}";
                    Vector2 textScreen = new Vector2(crestCenter.X, crestCenter.Y - 28f) - Main.screenPosition;
                    TacticalChrome.FittedText(
                        sb,
                        line,
                        textScreen,
                        (cleared ? TacticalChrome.GoldText : TacticalChrome.Parchment) * crestAlpha,
                        210f,
                        16f,
                        0.72f,
                        0.50f,
                        0.5f);
                }
            }
        }
    }

    private static void DrawSitePostAccent(
        SpriteBatch sb,
        int home,
        Vector2 center,
        in VistasTheme t,
        float alpha,
        float time,
        bool low)
    {
        switch (home)
        {
            case 0: // Gothic City — wrought-iron pointed arch crown
                VistasDraw.WorldRect(sb, center.X - 18f, center.Y - 12f, 36f, 4f, t.Ink * (0.72f * alpha));
                VistasDraw.WorldRect(sb, center.X - 16f, center.Y - 12f, 32f, 2f, t.Lit * (0.55f * alpha));
                break;

            case 1: // Ornate Cathedral — subtle narrow sunlit ray grazing the crest
                if (!low)
                {
                    for (int st = 0; st < 4; st++)
                        VistasDraw.WorldRect(sb, center.X - 16f + st * 8f, center.Y - 34f + st * 14f, 12f, 16f,
                            VistasDraw.Additive(t.Accent, 0.08f * alpha * VistasOptions.FlashScale));
                }
                break;

            case 2: // Factory Works — riveted steel mounting lugs flanking the sconce
                VistasDraw.WorldRect(sb, center.X - 19f, center.Y - 6f, 4f, 12f, t.Ink * (0.80f * alpha));
                VistasDraw.WorldRect(sb, center.X + 15f, center.Y - 6f, 4f, 12f, t.Ink * (0.80f * alpha));
                VistasDraw.WorldRect(sb, center.X - 18f, center.Y - 4f, 2f, 8f, t.Lit * (0.65f * alpha));
                VistasDraw.WorldRect(sb, center.X + 16f, center.Y - 4f, 2f, 8f, t.Lit * (0.65f * alpha));
                break;

            case 3: // Organic Underground Hive — twin curved chitin cradle horns
                VistasDraw.WorldRect(sb, center.X - 19f, center.Y - 10f, 4f, 16f, t.Mid * (0.75f * alpha));
                VistasDraw.WorldRect(sb, center.X + 15f, center.Y - 10f, 4f, 16f, t.Mid * (0.75f * alpha));
                VistasDraw.WorldRect(sb, center.X - 17f, center.Y - 14f, 4f, 4f, t.Accent * (0.60f * alpha));
                VistasDraw.WorldRect(sb, center.X + 13f, center.Y - 14f, 4f, 4f, t.Accent * (0.60f * alpha));
                break;

            default: // Spatial Underground Tomb — beveled obsidian corner phase-brackets
                float p = low ? 0.8f : 0.65f + 0.35f * MathF.Sin(time * 1.4f);
                VistasDraw.WorldRect(sb, center.X - 19f, center.Y - 17f, 6f, 2f, t.Accent * (0.72f * alpha * p));
                VistasDraw.WorldRect(sb, center.X + 13f, center.Y - 17f, 6f, 2f, t.Accent * (0.72f * alpha * p));
                VistasDraw.WorldRect(sb, center.X - 19f, center.Y + 15f, 6f, 2f, t.Secondary * (0.62f * alpha * p));
                VistasDraw.WorldRect(sb, center.X + 13f, center.Y + 15f, 6f, 2f, t.Secondary * (0.62f * alpha * p));
                break;
        }
    }

    // =========================================================================
    // 4. Capped Ambient World Particles
    // =========================================================================

    private static void DrawParticles(SpriteBatch sb, VistasRuntime rt, Rectangle view, float globalScale, bool low)
    {
        float flash = VistasOptions.FlashScale;
        var pool = rt.Particles;

        for (int i = 0; i < pool.Length; i++)
        {
            ref readonly VistasParticle p = ref pool[i];
            if (!p.Active) continue;
            if (!view.Contains((int)p.Pos.X, (int)p.Pos.Y)) continue;

            float siteW = rt.SiteWeights[p.Site];
            if (siteW <= 0.01f) continue;

            float lifeFrac = MathHelper.Clamp(p.Life / Math.Max(1f, p.MaxLife), 0f, 1f);
            float env = MathF.Sin(lifeFrac * MathHelper.Pi);
            float alpha = MathHelper.Clamp(env * siteW * globalScale, 0f, 1f);
            if (alpha <= 0.015f) continue;

            ref readonly VistasTheme t = ref VistasPalette.Get(p.Site);

            switch (p.Kind)
            {
                case VistasParticleKind.CityRain:
                {
                    // Crisp slanted storm-rain streak + brief ground splash tick near end of life
                    Vector2 tail = p.Pos - p.Vel * (low ? 1.8f : 2.6f);
                    VistasDraw.WorldLine(sb, tail, p.Pos, t.Secondary * (0.42f * alpha), 2f);
                    if (lifeFrac > 0.88f && !low)
                        VistasDraw.WorldBox(sb, p.Pos, 6f, 2f, t.Secondary * (0.36f * alpha));
                    break;
                }

                case VistasParticleKind.CityEmber:
                {
                    Color core = p.Variant == 0 ? t.Accent : new Color(255, 118, 52);
                    if (!low)
                        VistasDraw.WorldBox(sb, p.Pos, 8f, 8f, VistasDraw.Additive(core, 0.24f * alpha * flash));
                    VistasDraw.WorldBox(sb, p.Pos, 2f, 2f, core * (0.90f * alpha));
                    break;
                }

                case VistasParticleKind.CathedralMote:
                {
                    float twinkle = 0.65f + 0.35f * MathF.Sin(p.Phase + p.Life * 0.14f);
                    Color gold = p.Variant == 0 ? t.Accent : Color.Lerp(t.Accent, Color.White, 0.45f);
                    if (!low)
                        VistasDraw.WorldBox(sb, p.Pos, 6f, 6f, VistasDraw.Additive(gold, 0.20f * alpha * twinkle * flash));
                    VistasDraw.WorldBox(sb, p.Pos, 2f, 2f, gold * (0.82f * alpha * twinkle));
                    break;
                }

                case VistasParticleKind.WorksSteam:
                {
                    // Expanding 2x2 pixel-clustered steam puff (3-value crisp silhouette)
                    float expand = 0.6f + lifeFrac * 0.9f;
                    float w = VistasDraw.Snap2(p.Size * expand);
                    float h = VistasDraw.Snap2(p.Size * 0.68f * expand);
                    float steamA = (1f - lifeFrac) * 0.40f * siteW * globalScale;
                    VistasDraw.WorldBox(sb, p.Pos, w, h, t.Shadow * (steamA * 0.65f));
                    VistasDraw.WorldBox(sb, p.Pos + new Vector2(0f, -2f), Math.Max(4f, w - 4f), Math.Max(4f, h - 2f), t.Secondary * steamA);
                    break;
                }

                case VistasParticleKind.WorksSpark:
                {
                    VistasDraw.WorldBox(sb, p.Pos, 2f, 2f, t.Accent * (0.92f * alpha));
                    break;
                }

                case VistasParticleKind.HiveSpore:
                {
                    Color sporeCol = p.Variant == 0 ? t.Accent : t.Secondary;
                    float sz = p.Size >= 3.5f ? 4f : 2f;
                    if (!low)
                    {
                        VistasDraw.WorldBox(sb, p.Pos, sz + 6f, sz + 6f, VistasDraw.Additive(sporeCol, 0.22f * alpha * flash));
                        VistasDraw.WorldBox(sb, p.Pos + new Vector2(0f, sz), 2f, 2f, sporeCol * (0.45f * alpha));
                    }
                    VistasDraw.WorldBox(sb, p.Pos, sz, sz, sporeCol * (0.88f * alpha));
                    break;
                }

                case VistasParticleKind.TombGlyph:
                {
                    DrawTombGlyph(sb, p.Pos, p.Variant % 6, t.Accent, t.Ink, alpha, low, flash);
                    break;
                }
            }
        }
    }

    private static void DrawTombGlyph(SpriteBatch sb, Vector2 center, int glyphIndex, Color emerald, Color ink, float alpha, bool low, float flash)
    {
        float x0 = VistasDraw.Snap2(center.X - 5f);
        float y0 = VistasDraw.Snap2(center.Y - 7f);
        Color glow = VistasDraw.Additive(emerald, 0.16f * alpha * flash);
        Color lit = emerald * (0.82f * alpha);

        if (!low)
            VistasDraw.WorldBox(sb, center, 16f, 20f, glow);

        for (int row = 0; row < 7; row++)
        {
            byte bits = TombGlyphs[glyphIndex, row];
            for (int col = 0; col < 5; col++)
            {
                if ((bits & (1 << (4 - col))) == 0) continue;
                float px = x0 + col * 2f;
                float py = y0 + row * 2f;
                VistasDraw.WorldRect(sb, px, py + 2f, 2f, 2f, ink * (0.42f * alpha));
                VistasDraw.WorldRect(sb, px, py, 2f, 2f, lit);
            }
        }
    }
}
