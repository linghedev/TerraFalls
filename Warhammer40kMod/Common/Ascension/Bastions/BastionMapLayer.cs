using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// World map, overlay map, and minimap landmark layer for the 5 permanent Bastion sites.
/// - Only renders placed sites whose interior has been revealed through map fog.
/// - Respects minimap clipping, offscreen bounds, fullscreen/minimap/overlay scale, and overlay alpha.
/// - Renders beneath vanilla Pylons/Pings and active combat map layers so encounter icons always take priority.
/// - Zero GPU or texture allocations on dedicated servers; cached 2x logical-pixel icons disposed on Unload.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BastionMapLayer : ModMapLayer
{
    public override Position GetDefaultPosition() => BeforeFirstVanillaLayer;

    public override void Unload() => BastionCartography.Release();

    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        if (Main.dedServ || Main.gameMenu || !Main.mapEnabled || Main.Map == null)
            return;
        if (!Main.mapFullscreen && Main.mapStyle == 0)
            return;
        if (Main.LocalPlayer is not { active: true } lp)
            return;

        float alpha = BastionCartography.MapDrawAlpha();
        Color drawColor = alpha >= 0.999f ? Color.White : Color.White * alpha;

        for (int s = 0; s < BastionMap.SiteCount; s++)
        {
            if (!BastionMap.HasSite(s))
                continue;

            Vector2 feet = BastionMap.Site(s);
            if (feet == Vector2.Zero)
                continue;

            if (!BastionCartography.IsBastionRevealed(s, feet))
                continue;

            Vector2 tilePos = feet / 16f;
            if (!BastionCartography.IsOnMapView(in context, tilePos))
                continue;

            bool cleared = Conquest.Won(16 + s);
            CountLocalSeals(lp, s, out int sealsDone, out int sealsTotal);
            bool allSeals = sealsTotal > 0 && sealsDone >= sealsTotal;

            Texture2D icon = BastionCartography.GetSiteIcon(s, cleared, allSeals);
            if (icon == null || icon.IsDisposed)
                continue;

            float scale = BastionCartography.LandmarkScale(icon);
            var res = context.Draw(
                icon,
                tilePos,
                drawColor,
                new SpriteFrame(1, 1),
                scale,
                scale * 1.22f,
                Alignment.Bottom);

            if (res.IsMouseOver)
            {
                string siteName = Words.Text($"Ascension.Bastions.Site{s}");
                string clearLabel = Words.Text(cleared
                    ? "Ascension.Cartography.LandmarkCleared"
                    : "Ascension.Cartography.LandmarkUncleared");
                string hoverKey = BastionMap.IsSkyVariant(s)
                    ? "Ascension.Cartography.BastionHoverSky"
                    : "Ascension.Cartography.BastionHover";
                text = Words.Text(hoverKey, siteName, sealsDone, sealsTotal, clearLabel);
            }
        }
    }

    private static void CountLocalSeals(Player player, int siteId, out int done, out int total)
    {
        int[] factions = BastionMap.SiteFactions[siteId];
        total = factions.Length;
        done = 0;
        for (int i = 0; i < factions.Length; i++)
        {
            if (Conquest.Rank(player, factions[i]) >= 3)
                done++;
        }
    }
}

internal enum BastionDomainIcon : byte
{
    Brass = 0,
    Orchard = 1,
    Velvet = 2,
    Refraction = 3
}

/// <summary>
/// Client-only runtime-baked pixel-art map icon library and visibility/scaling helpers shared by
/// BastionMapLayer and the 4 final domain boss map layers (Brass, Orchard, Velvet, Refraction).
/// All icons are drawn on an 18x18 logical pixel canvas and upsampled 2x (36x36) with crisp
/// dark-ink silhouettes and 3-value palettes. Zero per-frame allocations; zero server resources.
/// </summary>
internal static class BastionCartography
{
    private const int LogicalSize = 18;
    private const int BakeScale = 2;
    private const int SiteStates = 4; // bit0 = landmark cleared, bit1 = all local seals complete
    private const int DomainCount = 4;

    private static readonly Texture2D[] SiteIcons = new Texture2D[BastionMap.SiteCount * SiteStates];
    private static readonly Texture2D[] DomainIcons = new Texture2D[DomainCount];

    private static readonly Color Ink = new(14, 12, 22);
    private static readonly Color FieldDark = new(14, 18, 30);

    // Uncleared iron escutcheon bezel (3-value cluster)
    private static readonly Color FrameDark = new(44, 50, 66);
    private static readonly Color FrameMid = new(82, 94, 118);
    private static readonly Color FrameHi = new(134, 150, 180);

    // Cleared consecrated gold escutcheon bezel (3-value cluster)
    private static readonly Color GoldDark = new(124, 82, 26);
    private static readonly Color GoldMid = new(198, 148, 56);
    private static readonly Color GoldHi = new(252, 224, 126);
    private static readonly Color GoldCore = new(255, 248, 212);

    // Purity wax seal accent for 100% local faction seals
    private static readonly Color SealDeep = new(124, 22, 34);
    private static readonly Color SealBright = new(214, 50, 62);
    private static readonly Color RibbonIvory = new(236, 226, 204);

    // =========================================================================
    // VISIBILITY, FOG-OF-WAR, VIEWPORT CULLING & SCALE CONVENTIONS
    // =========================================================================

    internal static float MapDrawAlpha() =>
        Main.mapFullscreen ? 1f : (Main.mapStyle == 2 ? Math.Clamp(Main.mapOverlayAlpha, 0.35f, 1f) : 1f);

    internal static float LandmarkScale(Texture2D tex)
    {
        float targetPx = Main.mapFullscreen ? 32f : (Main.mapStyle == 2 ? 24f : 21f);
        return targetPx / Math.Max(1, tex.Height);
    }

    internal static float BossIconScale(Texture2D tex)
    {
        float targetPx = Main.mapFullscreen ? 29f : (Main.mapStyle == 2 ? 22f : 20f);
        return targetPx / Math.Max(1, tex.Height);
    }

    internal static bool IsTileRevealed(int tx, int ty)
    {
        WorldMap map = Main.Map;
        if (map == null || tx < 0 || ty < 0 || tx >= map.MaxWidth || ty >= map.MaxHeight)
            return false;
        return map.IsRevealed(tx, ty);
    }

    /// <summary>
    /// Constant-time (max 7 probes) map-fog test strictly inside a placed Bastion's footprint.
    /// Never reveals unexplored or unplaced landmarks.
    /// </summary>
    internal static bool IsBastionRevealed(int siteId, Vector2 siteFeet)
    {
        if (Main.Map == null)
            return false;

        int tx = (int)(siteFeet.X / 16f);
        int ty = (int)(siteFeet.Y / 16f);
        if (IsTileRevealed(tx, ty) || IsTileRevealed(tx, ty - 3))
            return true;

        Rectangle bounds = BastionMap.Bounds(siteId);
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            int cx = bounds.X + bounds.Width / 2;
            int cy = bounds.Y + bounds.Height / 2;
            int dx = Math.Max(2, bounds.Width / 4);
            int dy = Math.Max(2, bounds.Height / 4);

            return IsTileRevealed(cx, cy)
                || IsTileRevealed(cx - dx, cy)
                || IsTileRevealed(cx + dx, cy)
                || IsTileRevealed(cx, cy - dy)
                || IsTileRevealed(cx, cy + dy);
        }

        return IsTileRevealed(tx - 6, ty - 2)
            || IsTileRevealed(tx + 6, ty - 2)
            || IsTileRevealed(tx, ty - 8);
    }

    internal static bool IsOnMapView(in MapOverlayDrawContext context, Vector2 tilePos, float screenMargin = 48f)
    {
        Vector2 screenPos = (tilePos - context.MapPosition) * context.MapScale + context.MapOffset;
        if (context.ClippingRectangle is Rectangle clip)
            return clip.Contains(screenPos.ToPoint());

        return screenPos.X >= -screenMargin
            && screenPos.Y >= -screenMargin
            && screenPos.X <= Main.screenWidth + screenMargin
            && screenPos.Y <= Main.screenHeight + screenMargin;
    }

    internal static bool IsDomainMarkerVisible(Vector2 worldPos, Vector2 arenaCenter, float localRevealRadius)
    {
        if (worldPos == Vector2.Zero || !float.IsFinite(worldPos.X) || !float.IsFinite(worldPos.Y))
            return false;

        int tx = (int)(worldPos.X / 16f);
        int ty = (int)(worldPos.Y / 16f);
        if (!WorldGen.InWorld(tx, ty, 1))
            return false;

        if (IsTileRevealed(tx, ty))
            return true;

        if (arenaCenter != Vector2.Zero && float.IsFinite(arenaCenter.X) && float.IsFinite(arenaCenter.Y))
        {
            int ax = (int)(arenaCenter.X / 16f);
            int ay = (int)(arenaCenter.Y / 16f);
            if (IsTileRevealed(ax, ay))
                return true;
        }

        if (Main.LocalPlayer is { active: true } lp)
        {
            float rSq = localRevealRadius * localRevealRadius;
            if (lp.DistanceSQ(worldPos) <= rSq || (arenaCenter != Vector2.Zero && lp.DistanceSQ(arenaCenter) <= rSq))
                return true;
        }

        return false;
    }

    internal static void DrawDomainMarker(
        ref MapOverlayDrawContext context,
        ref string text,
        BastionDomainIcon iconKind,
        Vector2 worldPos,
        Vector2 arenaCenter,
        float localRevealRadius,
        string titleKey,
        NPC liveBoss)
    {
        if (Main.dedServ || Main.gameMenu || !Main.mapEnabled || Main.Map == null)
            return;
        if (!Main.mapFullscreen && Main.mapStyle == 0)
            return;
        if (!IsDomainMarkerVisible(worldPos, arenaCenter, localRevealRadius))
            return;

        Vector2 tilePos = worldPos / 16f;
        if (!IsOnMapView(in context, tilePos))
            return;

        Texture2D icon = GetDomainIcon(iconKind);
        if (icon == null || icon.IsDisposed)
            return;

        float alpha = MapDrawAlpha();
        Color drawColor = alpha >= 0.999f ? Color.White : Color.White * alpha;
        float scale = BossIconScale(icon);

        var res = context.Draw(
            icon,
            tilePos,
            drawColor,
            new SpriteFrame(1, 1),
            scale,
            scale * 1.22f,
            Alignment.Center);

        if (res.IsMouseOver)
        {
            string title = Words.Text(titleKey);
            if (liveBoss is { active: true })
            {
                string bossName = liveBoss.TypeName;
                text = string.IsNullOrEmpty(bossName) || string.Equals(bossName, title, StringComparison.Ordinal)
                    ? title
                    : Words.Text("Ascension.Cartography.DomainBossHover", title, bossName);
            }
            else
            {
                text = title;
            }
        }
    }

    // =========================================================================
    // LAZY CLIENT-ONLY TEXTURE CACHE & LIFECYCLE
    // =========================================================================

    internal static Texture2D GetSiteIcon(int siteId, bool cleared, bool allSeals)
    {
        if (Main.dedServ || (uint)siteId >= BastionMap.SiteCount)
            return null;

        int state = (cleared ? 1 : 0) | (allSeals ? 2 : 0);
        int slot = siteId * SiteStates + state;
        Texture2D existing = SiteIcons[slot];
        if (existing != null && !existing.IsDisposed)
            return existing;

        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed)
            return null;

        Texture2D built = BuildSiteIcon(gd, siteId, cleared, allSeals);
        SiteIcons[slot] = built;
        return built;
    }

    internal static Texture2D GetDomainIcon(BastionDomainIcon kind)
    {
        int idx = (int)kind;
        if (Main.dedServ || (uint)idx >= DomainCount)
            return null;

        Texture2D existing = DomainIcons[idx];
        if (existing != null && !existing.IsDisposed)
            return existing;

        GraphicsDevice gd = Main.instance?.GraphicsDevice;
        if (gd == null || gd.IsDisposed)
            return null;

        Texture2D built = kind switch
        {
            BastionDomainIcon.Brass => BuildBrassIcon(gd),
            BastionDomainIcon.Orchard => BuildOrchardIcon(gd),
            BastionDomainIcon.Velvet => BuildVelvetIcon(gd),
            _ => BuildRefractionIcon(gd)
        };
        DomainIcons[idx] = built;
        return built;
    }

    internal static void Release()
    {
        Texture2D[] toDispose = new Texture2D[SiteIcons.Length + DomainIcons.Length];
        bool any = false;

        for (int i = 0; i < SiteIcons.Length; i++)
        {
            if (SiteIcons[i] != null)
            {
                toDispose[i] = SiteIcons[i];
                SiteIcons[i] = null;
                any = true;
            }
        }
        for (int i = 0; i < DomainIcons.Length; i++)
        {
            if (DomainIcons[i] != null)
            {
                toDispose[SiteIcons.Length + i] = DomainIcons[i];
                DomainIcons[i] = null;
                any = true;
            }
        }

        if (!any || Main.dedServ)
            return;

        Main.QueueMainThreadAction(() =>
        {
            for (int i = 0; i < toDispose.Length; i++)
            {
                Texture2D t = toDispose[i];
                if (t != null && !t.IsDisposed)
                    t.Dispose();
            }
        });
    }

    // =========================================================================
    // 5 BASTION LANDMARK PIXEL ICONS (18x18 logical -> 36x36 baked 2x)
    // =========================================================================

    private static Texture2D BuildSiteIcon(GraphicsDevice gd, int siteId, bool cleared, bool allSeals)
    {
        var c = new IconCanvas(LogicalSize, LogicalSize);
        Color accent = ReliquaryData.SiteAccent(siteId);
        Color fieldTop = Color.Lerp(FieldDark, accent, cleared ? 0.24f : 0.14f);

        Color rimDark = cleared ? GoldDark : FrameDark;
        Color rimMid = cleared ? GoldMid : FrameMid;
        Color rimHi = cleared ? GoldHi : FrameHi;

        // 1. Gothic escutcheon shield pin silhouette (interior x:2..15, y:2..15)
        c.Rect(3, 2, 12, 1, rimHi);
        c.Rect(2, 3, 14, 9, rimMid);
        c.Rect(3, 12, 12, 1, rimDark);
        c.Rect(4, 13, 10, 1, rimDark);
        c.Rect(6, 14, 6, 1, rimDark);
        c.Rect(8, 15, 2, 1, rimMid);

        // Side bevel shading (left lit, right shaded)
        c.Rect(2, 3, 1, 8, rimHi);
        c.Rect(15, 3, 1, 9, rimDark);
        c.Rect(3, 11, 12, 1, rimMid);

        // Dark recessed cartography interior well
        c.Rect(3, 3, 12, 9, FieldDark);
        c.Rect(4, 3, 10, 3, fieldTop);
        c.Rect(4, 12, 10, 1, FieldDark);
        c.Rect(6, 13, 6, 1, FieldDark);

        // Cleared landmark: golden consecrated crest atop the shield
        if (cleared)
        {
            c.Sym(8, 1, GoldCore);
            c.Sym(7, 2, GoldCore);
            c.Sym(8, 2, GoldHi);
        }

        // 2. Site-specific architectural emblem inside the well
        switch (siteId)
        {
            case 0: // Blackbell Ward: Gothic Belfry & Burnished Watch-Bell
                DrawCityBellEmblem(ref c);
                break;
            case 1: // Ember Cathedral: Pointed Lancet Arch & Sacred Flame
                DrawCathedralFlameEmblem(ref c);
                break;
            case 2: // The Works: 8-Tooth Forge Gearwheel & Voltaic Core
                DrawWorksCogEmblem(ref c);
                break;
            case 3: // Underhive: Bio-Carapace Dome & Synaptic Spores
                DrawHiveBroodEmblem(ref c);
                break;
            default: // Folded Sepulchre: Stepped Obsidian Monolith & Gauss Gate
                DrawTombMonolithEmblem(ref c);
                break;
        }

        // 3. All local faction seals complete: crimson purity wax seal + ivory ribbon at SE corner
        if (allSeals)
        {
            c.Rect(13, 14, 1, 2, RibbonIvory);
            c.Set(15, 14, RibbonIvory);
            c.Rect(12, 11, 4, 3, SealDeep);
            c.Rect(12, 11, 3, 2, SealBright);
            c.Rect(13, 12, 2, 1, GoldHi);
        }

        c.Outline(Ink);
        return c.Bake(gd, BakeScale);
    }

    private static void DrawCityBellEmblem(ref IconCanvas c)
    {
        Color stoneDark = new(56, 64, 84);
        Color stoneLight = new(118, 130, 156);
        Color bellDark = new(156, 104, 34);
        Color bellMid = new(236, 186, 74);
        Color bellHi = new(255, 240, 174);

        // Flanking Gothic watch-parapets & belfry arch
        c.SymRect(4, 5, 2, 7, stoneDark);
        c.Sym(4, 5, stoneLight);
        c.Sym(4, 7, stoneLight);
        c.Rect(6, 4, 6, 1, stoneLight);
        c.Rect(5, 5, 8, 1, stoneDark);

        // Suspended war-bell body
        c.Rect(7, 6, 4, 4, bellMid);
        c.Rect(6, 9, 6, 2, bellMid);
        c.Rect(10, 6, 1, 4, bellDark);
        c.Rect(10, 9, 2, 2, bellDark);
        c.Rect(7, 6, 1, 4, bellHi);
        c.Set(6, 9, bellHi);

        // Bell clapper
        c.Rect(8, 11, 2, 1, stoneLight);
    }

    private static void DrawCathedralFlameEmblem(ref IconCanvas c)
    {
        Color marbleDark = new(126, 114, 108);
        Color marbleMid = new(186, 176, 166);
        Color marbleHi = new(238, 230, 218);
        Color flameDeep = new(212, 72, 42);
        Color flameMid = new(255, 168, 68);
        Color flameCore = new(255, 244, 184);

        // Twin pointed lancet spires & Gothic gable
        c.Sym(4, 5, marbleHi);
        c.SymRect(4, 6, 1, 6, marbleMid);
        c.Sym(5, 11, marbleDark);
        c.Sym(8, 4, marbleHi);
        c.Sym(7, 5, marbleMid);
        c.Sym(6, 6, marbleDark);

        // Sacred amber flame within the arch
        c.Rect(8, 6, 2, 1, flameMid);
        c.Rect(7, 7, 4, 2, flameDeep);
        c.Rect(6, 9, 6, 2, flameDeep);
        c.Rect(7, 8, 4, 3, flameMid);
        c.Rect(8, 8, 2, 3, flameCore);
        c.Rect(7, 11, 4, 1, marbleDark);
    }

    private static void DrawWorksCogEmblem(ref IconCanvas c)
    {
        Color steelDark = new(66, 78, 96);
        Color steelMid = new(126, 142, 166);
        Color steelHi = new(196, 210, 228);
        Color cyanDark = new(26, 116, 148);
        Color cyanBright = new(86, 224, 246);
        Color cyanCore = new(228, 253, 255);

        // 8-tooth industrial forge cogwheel
        c.Rect(8, 4, 2, 9, steelMid);
        c.Rect(4, 7, 10, 3, steelMid);
        c.Sym(5, 5, steelHi);
        c.Sym(5, 11, steelDark);
        c.Rect(6, 5, 6, 7, steelMid);
        c.Rect(5, 6, 8, 5, steelMid);

        // Top-left specular highlight & bottom-right shadow
        c.Rect(8, 4, 2, 1, steelHi);
        c.Rect(4, 7, 1, 2, steelHi);
        c.Rect(6, 5, 3, 1, steelHi);
        c.Rect(13, 8, 1, 2, steelDark);
        c.Rect(8, 12, 2, 1, steelDark);

        // Voltaic forge-cyan dynamo core
        c.Rect(7, 7, 4, 3, cyanDark);
        c.Rect(7, 7, 3, 2, cyanBright);
        c.Rect(8, 8, 2, 1, cyanCore);
    }

    private static void DrawHiveBroodEmblem(ref IconCanvas c)
    {
        Color chitinDark = new(68, 30, 88);
        Color chitinMid = new(126, 58, 148);
        Color chitinHi = new(186, 114, 214);
        Color sporeDark = new(96, 148, 40);
        Color sporeBright = new(188, 244, 88);
        Color sporeCore = new(242, 255, 192);

        // Ribbed organic chitinous brood dome & outer carapace talons
        c.Rect(6, 4, 6, 1, chitinHi);
        c.Rect(5, 5, 8, 6, chitinMid);
        c.SymRect(4, 6, 1, 5, chitinDark);
        c.Sym(4, 11, chitinMid);
        c.Rect(5, 11, 8, 1, chitinDark);
        c.Sym(6, 5, chitinHi);
        c.Sym(5, 8, chitinDark);

        // Triad of glowing synaptic chartreuse spore alveoli
        c.Rect(8, 5, 2, 2, sporeBright);
        c.Set(8, 5, sporeCore);
        c.SymRect(6, 8, 2, 2, sporeDark);
        c.Sym(6, 8, sporeBright);
        c.Set(6, 8, sporeCore);
        c.Rect(8, 9, 2, 2, sporeDark);
        c.Set(8, 9, sporeBright);
    }

    private static void DrawTombMonolithEmblem(ref IconCanvas c)
    {
        Color obsDark = new(26, 36, 44);
        Color obsMid = new(54, 72, 84);
        Color obsHi = new(96, 124, 138);
        Color gaussDark = new(32, 132, 112);
        Color gaussBright = new(86, 248, 154);
        Color gaussCore = new(220, 255, 236);

        // Stepped obsidian obelisk-monolith
        c.Rect(8, 4, 2, 1, obsHi);
        c.Rect(7, 5, 4, 2, obsMid);
        c.Rect(6, 7, 6, 3, obsMid);
        c.Rect(5, 10, 8, 2, obsDark);
        c.Sym(6, 7, obsHi);
        c.Set(7, 5, obsHi);
        c.Rect(11, 7, 1, 5, obsDark);

        // Vertical gauss-emerald phase slit & diamond core
        c.Rect(8, 5, 2, 7, gaussDark);
        c.Rect(8, 6, 2, 4, gaussBright);
        c.Rect(8, 7, 2, 2, gaussCore);

        // Floating phase chevron pips on flanks
        c.Sym(4, 8, gaussBright);
        c.Sym(4, 9, gaussDark);
    }

    // =========================================================================
    // 4 DOMAIN BOSS PIXEL ICONS (18x18 logical -> 36x36 baked 2x)
    // =========================================================================

    /// <summary>
    /// Crucible of Brass: horned bronze war-helm under a murdered-sun crimson crest with blazing molten visor.
    /// </summary>
    private static Texture2D BuildBrassIcon(GraphicsDevice gd)
    {
        var c = new IconCanvas(LogicalSize, LogicalSize);

        // Murdered-sun crimson crown halo behind helm
        c.Rect(6, 2, 6, 3, BrassPalette.BloodDeep);
        c.Rect(7, 2, 4, 2, BrassPalette.BloodBright);
        c.Rect(8, 2, 2, 1, BrassPalette.SlagOrange);

        // Sweeping horned war-crest
        c.Sym(2, 2, BrassPalette.BloodBright);
        c.Sym(2, 3, BrassPalette.BrassLight);
        c.Sym(3, 3, BrassPalette.BrassMid);
        c.Sym(3, 4, BrassPalette.BrassLight);
        c.Sym(4, 4, BrassPalette.BrassMid);
        c.Sym(4, 5, BrassPalette.BrassDark);

        // Armored bronze helm cranium & iron cheek-plates
        c.Rect(5, 5, 8, 8, BrassPalette.BrassMid);
        c.Rect(6, 4, 6, 1, BrassPalette.BrassLight);
        c.Rect(5, 5, 2, 6, BrassPalette.BrassLight);
        c.Rect(11, 5, 2, 7, BrassPalette.BrassDark);
        c.Rect(6, 13, 6, 2, BrassPalette.IronMid);
        c.Rect(7, 15, 4, 1, BrassPalette.IronDark);

        // Iron jaw grille & brow forge-mark
        c.Rect(6, 11, 6, 2, BrassPalette.IronDark);
        c.Sym(7, 11, BrassPalette.IronLight);
        c.Sym(7, 13, BrassPalette.IronLight);
        c.Rect(8, 5, 2, 2, BrassPalette.ParryGold);

        // Blazing horizontal molten furnace visor
        c.Rect(5, 8, 8, 2, BrassPalette.SlagOrange);
        c.Rect(6, 8, 6, 2, BrassPalette.ParryGold);
        c.Sym(6, 8, BrassPalette.ParryCore);
        c.Sym(7, 8, BrassPalette.ParryCore);
        c.Rect(8, 9, 2, 1, BrassPalette.BloodMid);

        c.Outline(BrassPalette.Ink);
        return c.Bake(gd, BakeScale);
    }

    /// <summary>
    /// Orchard Colossus: antlered gnarled-bark botanical skull with verdigris ribs, blight eyes &amp; amber heart-pod core.
    /// </summary>
    private static Texture2D BuildOrchardIcon(GraphicsDevice gd)
    {
        var c = new IconCanvas(LogicalSize, LogicalSize);

        // Branching gnarled-bark antlers & verdigris conservatory rib tips
        c.Sym(2, 2, OrchardPalette.GlassLight);
        c.Sym(3, 3, OrchardPalette.BarkLight);
        c.Sym(4, 4, OrchardPalette.BarkMid);
        c.Sym(5, 2, OrchardPalette.BarkLight);
        c.Sym(5, 3, OrchardPalette.BarkMid);
        c.Sym(2, 5, OrchardPalette.GlassMid);
        c.Sym(3, 6, OrchardPalette.BarkDark);
        c.Sym(4, 6, OrchardPalette.BarkMid);

        // Organic bark-and-glass carapace skull & lower mandibles
        c.Rect(5, 5, 8, 8, OrchardPalette.BarkMid);
        c.Rect(6, 4, 6, 1, OrchardPalette.GlassMid);
        c.Rect(5, 5, 2, 7, OrchardPalette.BarkLight);
        c.Rect(11, 5, 2, 7, OrchardPalette.BarkDark);
        c.SymRect(5, 13, 2, 2, OrchardPalette.BarkDark);
        c.Sym(6, 14, OrchardPalette.BarkLight);
        c.Rect(7, 13, 4, 1, OrchardPalette.GlassDark);

        // Blooming amber-crimson heart-pod brow core
        c.Rect(7, 5, 4, 3, OrchardPalette.DangerCrimson);
        c.Rect(8, 5, 2, 3, OrchardPalette.DangerAmber);
        c.Rect(8, 6, 2, 1, OrchardPalette.DangerCore);

        // Blighted chartreuse eye sockets & maw glow
        c.Sym(6, 9, OrchardPalette.BlightBright);
        c.Sym(7, 9, OrchardPalette.BlightMid);
        c.Sym(6, 10, OrchardPalette.BlightDark);
        c.Rect(8, 11, 2, 2, OrchardPalette.BlightMid);
        c.Rect(8, 11, 2, 1, OrchardPalette.BlightBright);

        c.Outline(OrchardPalette.Ink);
        return c.Bake(gd, BakeScale);
    }

    /// <summary>
    /// Faceless Cantor of the Velvet Nave: alabaster oval mask inside a velvet-violet cowl &amp; brass rose-window halo.
    /// </summary>
    private static Texture2D BuildVelvetIcon(GraphicsDevice gd)
    {
        var c = new IconCanvas(LogicalSize, LogicalSize);

        // Gilded cathedral brass rose-window crown rays
        c.Rect(8, 1, 2, 2, VelvetPalette.BrassLight);
        c.Sym(5, 2, VelvetPalette.BrassMid);
        c.Sym(6, 3, VelvetPalette.BrassLight);
        c.Sym(2, 5, VelvetPalette.BrassMid);
        c.Sym(3, 5, VelvetPalette.BrassLight);

        // High-collared velvet-violet mantle/cowl
        c.Rect(4, 4, 10, 10, VelvetPalette.VelvetMid);
        c.Rect(3, 6, 12, 7, VelvetPalette.VelvetDark);
        c.Sym(4, 5, VelvetPalette.VelvetBright);
        c.Sym(4, 6, VelvetPalette.VelvetBright);
        c.Rect(5, 14, 8, 1, VelvetPalette.VelvetDark);

        // Mint-gold harmonic side chimes
        c.Sym(4, 9, VelvetPalette.SafeMint);
        c.Sym(4, 10, VelvetPalette.BrassMid);

        // Sculpted alabaster faceless oval mask
        c.Rect(7, 4, 4, 11, VelvetPalette.IvoryMid);
        c.Rect(6, 5, 6, 8, VelvetPalette.IvoryMid);
        c.Rect(6, 5, 2, 6, VelvetPalette.IvoryBright);
        c.Rect(10, 6, 2, 7, VelvetPalette.IvoryDark);
        c.Rect(7, 13, 4, 2, VelvetPalette.IvoryDark);

        // Vertical hot magenta-rose harmonic cleft & central jewel
        c.Rect(8, 6, 2, 6, VelvetPalette.RoseDeep);
        c.Rect(8, 7, 2, 3, VelvetPalette.RoseHot);
        c.Set(8, 8, VelvetPalette.IvoryBright);

        c.Outline(VelvetPalette.InkDark);
        return c.Bake(gd, BakeScale);
    }

    /// <summary>
    /// Apex of Refraction: fractured brass/sapphire astrolabe rings framing an ominous downward-gazing fractal eye.
    /// </summary>
    private static Texture2D BuildRefractionIcon(GraphicsDevice gd)
    {
        var c = new IconCanvas(LogicalSize, LogicalSize);

        // Four jutting cardinal prism-spire shards
        c.Rect(8, 1, 2, 3, RefractionPalette.CrystalBright);
        c.Set(8, 1, RefractionPalette.CrystalCore);
        c.Rect(8, 14, 2, 3, RefractionPalette.CrystalMid);
        c.Rect(1, 8, 3, 2, RefractionPalette.CrystalBright);
        c.Set(1, 8, RefractionPalette.CrystalCore);
        c.Rect(14, 8, 3, 2, RefractionPalette.CrystalMid);

        // Fractured brass & sapphire celestial astrolabe ring
        c.Rect(5, 3, 8, 12, RefractionPalette.CrystalDark);
        c.Rect(3, 5, 12, 8, RefractionPalette.CrystalDark);
        c.Rect(6, 3, 6, 1, RefractionPalette.GoldBright);
        c.Rect(6, 14, 6, 1, RefractionPalette.GoldDark);
        c.Rect(3, 6, 1, 6, RefractionPalette.GoldBright);
        c.Rect(14, 6, 1, 6, RefractionPalette.GoldDark);
        c.Sym(4, 4, RefractionPalette.GoldMid);
        c.Sym(5, 4, RefractionPalette.CrystalBright);
        c.Sym(4, 13, RefractionPalette.GoldDark);
        c.Sym(5, 13, RefractionPalette.CrystalMid);
        c.Set(4, 5, RefractionPalette.NegMint);
        c.Set(5, 4, RefractionPalette.NegMint);

        // Deep void-glass diamond iris
        c.Rect(5, 6, 8, 6, RefractionPalette.VoidGlass);
        c.Rect(6, 5, 6, 8, RefractionPalette.VoidGlass);
        c.Sym(6, 7, RefractionPalette.CrystalMid);
        c.Sym(6, 10, RefractionPalette.CrystalDark);

        // Blazing astral white-gold vertical slit pupil
        c.Rect(8, 6, 2, 6, RefractionPalette.GoldBright);
        c.Rect(8, 7, 2, 4, RefractionPalette.GoldHot);
        c.Set(7, 8, RefractionPalette.CrystalBright);
        c.Set(10, 9, RefractionPalette.NegMint);

        c.Outline(RefractionPalette.Ink);
        return c.Bake(gd, BakeScale);
    }

    // =========================================================================
    // TINY LOGICAL PIXEL CANVAS (ONLY ALLOCATED ONCE PER ICON ON FIRST DRAW)
    // =========================================================================

    private struct IconCanvas
    {
        private readonly int _w;
        private readonly int _h;
        private readonly Color[] _px;

        public IconCanvas(int w, int h)
        {
            _w = w;
            _h = h;
            _px = new Color[w * h];
        }

        public void Set(int x, int y, Color c)
        {
            if ((uint)x < (uint)_w && (uint)y < (uint)_h)
                _px[y * _w + x] = c;
        }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(_w, x + w);
            int y1 = Math.Min(_h, y + h);
            for (int py = y0; py < y1; py++)
            {
                int row = py * _w;
                for (int px = x0; px < x1; px++)
                    _px[row + px] = c;
            }
        }

        public void Sym(int x, int y, Color c)
        {
            Set(x, y, c);
            Set(_w - 1 - x, y, c);
        }

        public void SymRect(int x, int y, int w, int h, Color c)
        {
            Rect(x, y, w, h, c);
            Rect(_w - x - w, y, w, h, c);
        }

        public void Outline(Color ink)
        {
            Color[] copy = (Color[])_px.Clone();
            for (int y = 0; y < _h; y++)
            {
                int row = y * _w;
                for (int x = 0; x < _w; x++)
                {
                    if (copy[row + x].A != 0)
                        continue;

                    bool touch = (x > 0 && copy[row + x - 1].A != 0)
                        || (x + 1 < _w && copy[row + x + 1].A != 0)
                        || (y > 0 && copy[row - _w + x].A != 0)
                        || (y + 1 < _h && copy[row + _w + x].A != 0);
                    if (touch)
                        _px[row + x] = ink;
                }
            }
        }

        public Texture2D Bake(GraphicsDevice gd, int scale)
        {
            int bw = _w * scale;
            int bh = _h * scale;
            Color[] up = new Color[bw * bh];
            for (int y = 0; y < bh; y++)
            {
                int sy = (y / scale) * _w;
                int dy = y * bw;
                for (int x = 0; x < bw; x++)
                    up[dy + x] = _px[sy + (x / scale)];
            }

            var tex = new Texture2D(gd, bw, bh);
            tex.SetData(up);
            return tex;
        }
    }
}
