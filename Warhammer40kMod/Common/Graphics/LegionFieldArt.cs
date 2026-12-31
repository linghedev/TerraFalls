using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Content.Doctrines;

namespace Warhammer40kMod.Common.Graphics;

/// <summary>
/// Client-only 2x2 coarse-pixel field renderer for persistent DoctrineZoneProj constructs:
/// Salamanders magma geysers, Death Guard volumetric plague miasma, Imperial Fists segmented
/// bastion shield array, Word Bearers blazing ritual sigil, Alpha Legion holographic Space Marine
/// sniper decoys, and Dark Angels unstable plasma spheres.
///
/// Strict engineering guarantees:
/// - Dedicated-server safe (early return on Main.dedServ).
/// - Zero per-frame heap allocations (static readonly tables + stackalloc / scalar locals only).
/// - Axis-aligned 2x2 pixel grid snapping (zero rotated subpixel blur), dark ink outlines,
///   3-tier stepped shading, and non-occluding interiors so enemies and player armor stay crisp.
/// - Respects BattleEffects.Reduced and BattleEffects.Flash with bounded multi-zone draw budgets.
/// </summary>
internal static class LegionFieldArt
{
    // =========================================================================
    // Palettes: Dark Ink + 3-Tier Stepped Shading per Legion
    // =========================================================================

    // Salamanders: Nocturne obsidian basalt + incandescent volcanic magma
    private static readonly Color SalInk = new(18, 11, 13);
    private static readonly Color SalBasaltDark = new(38, 32, 36);
    private static readonly Color SalBasaltMid = new(68, 56, 58);
    private static readonly Color SalBasaltRim = new(134, 72, 42);
    private static readonly Color SalLavaDeep = new(166, 34, 18);
    private static readonly Color SalLavaMid = new(238, 102, 24);
    private static readonly Color SalLavaBright = new(255, 198, 62);
    private static readonly Color SalLavaCore = new(255, 246, 194);

    // Death Guard: Swamp-rot ink + volumetric olive blight + chartreuse pustule bile
    private static readonly Color DgInk = new(18, 26, 14);
    private static readonly Color DgCloudDark = new(48, 66, 30);
    private static readonly Color DgCloudMid = new(96, 130, 48);
    private static readonly Color DgCloudBright = new(156, 214, 76);
    private static readonly Color DgBileCore = new(218, 248, 128);
    private static readonly Color DgBrassShadow = new(82, 68, 34);

    // Imperial Fists: Heavy gothic ink + gunmetal truss + 3-tier Imperial Gold + Aegis amber
    private static readonly Color IfInk = new(18, 16, 22);
    private static readonly Color IfIronDark = new(38, 40, 48);
    private static readonly Color IfIronMid = new(78, 82, 94);
    private static readonly Color IfGoldDark = new(142, 96, 22);
    private static readonly Color IfGoldMid = new(224, 174, 44);
    private static readonly Color IfGoldBright = new(255, 228, 118);
    private static readonly Color IfAegisCore = new(255, 248, 204);

    // Word Bearers: Charred daemon ink + dried burgundy + Colchisian iron + warp hellfire
    private static readonly Color WbInk = new(18, 8, 16);
    private static readonly Color WbIronDark = new(52, 46, 58);
    private static readonly Color WbBurgundy = new(102, 18, 34);
    private static readonly Color WbCrimson = new(176, 32, 56);
    private static readonly Color WbFlameMid = new(236, 62, 104);
    private static readonly Color WbFlameBright = new(255, 136, 142);
    private static readonly Color WbFlameCore = new(255, 228, 214);

    // Alpha Legion: Deep abyssal teal ink + 3-tier stealth turquoise holo + aqua visor/muzzle
    private static readonly Color AlInk = new(10, 32, 42);
    private static readonly Color AlHoloDark = new(22, 90, 104);
    private static readonly Color AlHoloMid = new(46, 176, 180);
    private static readonly Color AlHoloBright = new(122, 246, 224);
    private static readonly Color AlHoloCore = new(224, 255, 248);
    private static readonly Color AlGunDark = new(18, 56, 68);
    private static readonly Color AlGunMid = new(88, 212, 206);
    private static readonly Color AlVisorOptic = new(255, 128, 102);

    // Dark Angels: Caliban abyssal green ink + bone containment calipers + unstable star-plasma
    private static readonly Color DaInk = new(10, 24, 18);
    private static readonly Color DaPlasmaDark = new(18, 104, 66);
    private static readonly Color DaPlasmaMid = new(54, 218, 142);
    private static readonly Color DaPlasmaBright = new(152, 255, 208);
    private static readonly Color DaPlasmaCore = new(242, 255, 248);
    private static readonly Color DaBoneDark = new(138, 126, 94);
    private static readonly Color DaBoneLight = new(220, 208, 172);

    // =========================================================================
    // Static Lookup Tables (Zero Per-Frame Allocation)
    // =========================================================================

    // Salamanders 8-tier erupting magma column profile (organic tapered volcanic jet)
    private static readonly float[] SalTierWidth = { 34f, 28f, 22f, 26f, 22f, 16f, 12f, 6f };
    private static readonly float[] SalTierHeight = { 14f, 14f, 14f, 14f, 14f, 12f, 12f, 10f };

    // Alpha Legion Space Marine sniper pixel-art sprite spans (2x2 logical cells, facing +X).
    // Origin (0,0) = chest/waist center. Each cell = 2x2 physical pixels.
    // Tone codes: 0=Ink, 1=HoloDark, 2=HoloMid, 3=HoloBright, 4=Core/Visor, 5=GunDark, 6=GunMid, 7=VisorOptic
    private readonly struct HoloSpan
    {
        public readonly sbyte X;
        public readonly sbyte Y;
        public readonly byte W;
        public readonly byte H;
        public readonly byte Tone;

        public HoloSpan(sbyte x, sbyte y, byte w, byte h, byte tone)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
            Tone = tone;
        }
    }

    // Silhouette dark-ink backing pass (compact merged spans covering helmet, pack, pauldrons, torso, legs)
    private static readonly HoloSpan[] AlphaBodyInk =
    {
        new(-3, -11, 7, 5, 0),   // Helmet outline (frames visor cleanly)
        new(-9, -9, 4, 6, 0),    // Dorsal power-pack outline
        new(-6, -8, 10, 6, 0),   // Raised twin Astartes pauldrons + upper chest outline
        new(-5, -2, 7, 3, 0),    // Waist / belt outline
        new(-6, 0, 4, 5, 0),     // Back thigh & greave outline
        new(-7, 5, 5, 2, 0),     // Back boot outline
        new(0, 0, 4, 5, 0),      // Front thigh & greave outline
        new(0, 5, 5, 2, 0),      // Front boot outline
    };

    // Non-overlapping 3-tier armor interior pass (helmet, visor, pack, chunky pauldrons, chest, greaves)
    private static readonly HoloSpan[] AlphaBodyArmor =
    {
        // Dorsal power-pack with lit top vent
        new(-8, -8, 2, 1, 3),
        new(-8, -7, 1, 2, 2),
        new(-7, -7, 1, 2, 1),
        new(-8, -5, 2, 1, 1),

        // Mk.VII Astartes helmet dome + glowing forward visor slit + vox-grille
        new(-2, -10, 3, 1, 3),   // Lit helmet crest
        new(1, -10, 1, 1, 2),
        new(-2, -9, 2, 1, 2),    // Side cheek
        new(0, -9, 3, 1, 7),     // Forward visor lens slit (unmistakable helmet read!)
        new(-2, -8, 4, 1, 1),    // Helmet jaw / vox-grille

        // Iconic oversized Space Marine pauldrons + chest plate
        new(-5, -7, 3, 1, 3),    // Raised back pauldron rim
        new(-5, -6, 3, 2, 2),    // Back pauldron body
        new(-5, -4, 3, 1, 1),    // Back pauldron under-shadow
        new(-2, -6, 2, 2, 2),    // Upper chest plate
        new(-1, -4, 2, 1, 3),    // Chest Hydra V-crest highlight
        new(0, -7, 3, 1, 3),     // Raised forward pauldron dome
        new(0, -6, 3, 2, 2),     // Forward pauldron armor plate

        // Waist / armored belt
        new(-4, -2, 1, 2, 1),
        new(-3, -2, 3, 1, 2),
        new(-3, -1, 3, 1, 1),
        new(0, -2, 1, 2, 1),

        // Back armored thigh, flared greave & sabaton boot
        new(-5, 0, 1, 4, 3),
        new(-4, 0, 1, 2, 2),
        new(-4, 2, 1, 3, 1),
        new(-5, 4, 1, 1, 2),
        new(-6, 5, 3, 1, 2),

        // Front armored thigh, flared greave & sabaton boot
        new(1, 0, 1, 4, 3),
        new(2, 0, 1, 2, 2),
        new(2, 2, 1, 3, 1),
        new(1, 4, 1, 1, 2),
        new(1, 5, 3, 1, 2),
    };

    // Silenced Stalker-Bolter / Sniper Rifle (shifts back on firing recoil!)
    private static readonly HoloSpan[] AlphaRifleSpans =
    {
        // Rifle dark ink silhouette (frames receiver, scope, and elongated barrel top & bottom)
        new(4, -6, 4, 2, 0),     // Sniper optic scope outline
        new(-1, -4, 14, 3, 0),   // Full receiver + extended silenced barrel outline

        // Non-overlapping rifle body, scope & muzzle
        new(5, -5, 2, 1, 6),     // Top tactical optic scope
        new(0, -3, 1, 1, 5),     // Stock / grip
        new(1, -3, 3, 1, 6),     // Upper receiver highlight
        new(4, -3, 4, 1, 5),     // Foregrip & chamber
        new(8, -3, 2, 1, 5),     // Extended barrel
        new(10, -3, 1, 1, 6),    // Suppressor baffle band
        new(11, -3, 1, 1, 5),    // Suppressor tip
        new(12, -3, 1, 1, 4),    // Glowing muzzle crown
    };

    // =========================================================================
    // Public Entry Point (called from DoctrineZoneProj.PreDraw)
    // =========================================================================
    internal static void Draw(Projectile p, LegionProfile profile, int rank, int variant)
    {
        if (Main.dedServ || p == null || !p.active || profile == null)
            return;

        // Lightweight off-screen guard (covers largest ritual/shield radius + fluff)
        Vector2 screenPos = p.Center - Main.screenPosition;
        if (screenPos.X < -240f || screenPos.X > Main.screenWidth + 240f
            || screenPos.Y < -260f || screenPos.Y > Main.screenHeight + 260f)
        {
            return;
        }

        int clampedRank = Math.Clamp(rank, 1, LegionCatalog.MaxRank);

        switch (profile.Id)
        {
            case LegionId.Salamanders:
                DrawSalamanders(p, clampedRank, variant);
                break;

            case LegionId.DeathGuard:
                DrawDeathGuard(p, clampedRank, variant);
                break;

            case LegionId.ImperialFists:
                DrawImperialFists(p, clampedRank, variant);
                break;

            case LegionId.WordBearers:
                DrawWordBearers(p, clampedRank, variant);
                break;

            case LegionId.AlphaLegion:
                DrawAlphaLegion(p, clampedRank, variant);
                break;

            case LegionId.DarkAngels:
                DrawDarkAngels(p, clampedRank, variant);
                break;
        }
    }

    // =========================================================================
    // 1. SALAMANDERS — Erupting Incandescent Magma & Cracked Basalt Fissure
    //    Hitbox: rect [Center.X - 28 .. +28], [Center.Y - 118 .. +16]
    //    Ground line: Center.Y + 10. Delay: p.ai[2] (0..30 ticks).
    // =========================================================================
    private static void DrawSalamanders(Projectile p, int rank, int variant)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float age = p.localAI[0];
        float delay = MathF.Max(0f, p.ai[2]);
        float fade = MathHelper.Clamp(p.timeLeft / 24f, 0f, 1f);
        float time = Main.GameUpdateCount * 0.09f;

        float cx = Snap2(p.Center.X);
        float groundY = Snap2(p.Center.Y + 10f);
        int seed = p.identity * 37 + variant * 73 + 11;

        Color hotCore = reduced ? Color.Lerp(SalLavaBright, SalLavaCore, 0.35f) : SalLavaCore;

        // Beat 1: Pre-eruption ground fracture telegraph (age < delay)
        if (age < delay)
        {
            float t = MathHelper.Clamp(age / MathF.Max(1f, delay), 0f, 1f);
            float crackW = SnapEven(MathHelper.Lerp(16f, 44f, t));
            float lipH = SnapEven(MathHelper.Lerp(4f, 8f, t));

            // Cracked dark basalt crust bulging up
            RawRectWorld(cx - crackW * 0.5f - 2f, groundY - lipH, crackW + 4f, lipH + 4f, SalInk * 0.92f);
            RawRectWorld(cx - crackW * 0.5f, groundY - lipH + 2f, crackW, lipH, SalBasaltDark);
            // Glowing magma fissure seam splitting down the middle
            float seamW = SnapEven(MathHelper.Lerp(8f, 34f, t));
            RawRectWorld(cx - seamW * 0.5f, groundY - 2f, seamW, 4f, SalLavaMid * (0.75f + 0.25f * flash));
            RawRectWorld(cx - seamW * 0.25f, groundY - 2f, MathF.Max(4f, seamW * 0.5f), 2f, hotCore * (0.65f + 0.35f * flash));

            // 2 tiny warning ember sparks popping from the fissure
            int warnSparks = reduced ? 1 : 2;
            for (int i = 0; i < warnSparks; i++)
            {
                float sx = cx + HashSigned(seed + i * 19) * (seamW * 0.42f);
                float sy = groundY - 4f - t * (10f + i * 6f);
                Box(sx, sy, 6f, 6f, SalInk * 0.85f);
                Box(sx, sy, 2f, 2f, SalLavaBright * flash);
            }
            return;
        }

        // Beat 2 & 3: Explosive eruption surge -> sustained organic magma geyser
        float eruptAge = age - delay;
        float surge = eruptAge < 10f ? 1f - MathF.Pow(1f - eruptAge / 10f, 3f) : 1f;
        float burstFlare = eruptAge < 9f ? (1f - eruptAge / 9f) : 0f;
        float rankBoost = rank >= 3 ? 1.07f : 1.0f;
        float totalH = (104f + MathF.Sin(time * 1.9f + variant * 1.7f) * 8f) * surge * rankBoost;

        // Quantized step for crisp pixel-art flame dancing (avoids jittery 60Hz shimmer in Reduced)
        float dancePhase = reduced ? MathF.Floor(time * 2.2f) * 0.45f : time * 2.4f;

        // --- Layer 1: Organic Multi-Tier Erupting Magma Plume (non-occluding center-framed) ---
        float curY = groundY - 6f;
        float heightScale = totalH / 104f;
        float prevCenterX = cx;
        float prevLeft = cx - 17f;
        float prevRight = cx + 17f;

        for (int i = 0; i < SalTierWidth.Length; i++)
        {
            float th = SnapEven(MathF.Max(4f, SalTierHeight[i] * heightScale));
            if (curY - th < groundY - totalH - 6f && i > 0)
                th = SnapEven(MathF.Max(2f, curY - (groundY - totalH)));
            if (th < 2f) break;

            float tierFrac = i / (float)(SalTierWidth.Length - 1);
            float sway = MathF.Sin(dancePhase - i * 0.82f + variant * 1.9f) * (2.5f + tierFrac * 5.5f);
            float asym = HashSigned(seed + i * 17) * 2.5f;
            float tierCx = Snap2(cx + sway + asym);
            float tw = SnapEven(SalTierWidth[i] * (0.92f + 0.14f * MathF.Sin(dancePhase * 1.3f + i * 1.1f + variant)) * (0.88f + 0.12f * fade));
            float topY = curY - th;
            float leftX = tierCx - tw * 0.5f;
            float rightX = leftX + tw;

            // Dark charred smoke/soot outline ONLY on left/right lips, step ledges, and top crown (keeps interior open!)
            float outlineA = (0.76f - tierFrac * 0.18f) * fade;
            RawRectWorld(leftX - 2f, topY, 2f, th, SalInk * outlineA);
            RawRectWorld(rightX, topY, 2f, th, SalInk * outlineA);
            if (i > 0)
            {
                if (leftX > prevLeft + 2f)
                    RawRectWorld(prevLeft, curY - 2f, leftX - prevLeft, 2f, SalInk * outlineA);
                else if (leftX < prevLeft - 2f)
                    RawRectWorld(leftX - 2f, curY, prevLeft - leftX, 2f, SalInk * outlineA);

                if (rightX < prevRight - 2f)
                    RawRectWorld(rightX, curY - 2f, prevRight - rightX, 2f, SalInk * outlineA);
                else if (rightX > prevRight + 2f)
                    RawRectWorld(prevRight, curY, rightX - prevRight + 2f, 2f, SalInk * outlineA);
            }
            if (i == SalTierWidth.Length - 1)
                RawRectWorld(leftX, topY - 2f, tw, 2f, SalInk * outlineA);

            // Outer translucent crimson-red flame jacket (allows enemies behind flame to stay readable!)
            float jacketA = (0.62f - tierFrac * 0.16f) * fade;
            RawRectWorld(leftX, topY, tw, th, SalLavaDeep * jacketA);

            // Mid molten orange magma body (narrower, asymmetric lit left/right licks)
            float midW = SnapEven(MathF.Max(4f, tw - 6f));
            float midOff = (i % 2 == 0 ? -2f : 2f);
            float midA = (0.78f - tierFrac * 0.14f) * fade * (0.82f + 0.18f * flash);
            RawRectWorld(tierCx - midW * 0.5f + midOff * 0.5f, topY, midW, th, SalLavaMid * midA);

            // Inner golden-lava ribbon
            if (tw >= 12f)
            {
                float brightW = SnapEven(MathF.Max(4f, tw * 0.44f));
                RawRectWorld(tierCx - brightW * 0.5f, topY, brightW, th, SalLavaBright * (0.86f * fade * (0.75f + 0.25f * flash)));
            }

            // Narrow meandering white-hot molten spine (core stays slender so armor/enemies stay crisp)
            if (i <= 5)
            {
                float coreW = i <= 1 ? 6f : (i <= 3 ? 4f : 2f);
                float coreX = Snap2((tierCx + prevCenterX) * 0.5f);
                RawRectWorld(coreX - coreW * 0.5f, topY, coreW, th, hotCore * ((0.88f - i * 0.09f) * fade * (0.65f + 0.35f * flash)));
            }

            // Asymmetric forked flame licks breaking off the side of the geyser (anti-rectangle silhouette!)
            if (i == 2 || i == 4)
            {
                int side = ((i + variant) & 1) == 0 ? 1 : -1;
                float lickX = tierCx + side * (tw * 0.5f + 2f);
                float lickY = topY + 2f;
                Box(lickX, lickY, 8f, 10f, SalInk * (0.72f * fade));
                Box(lickX, lickY, 4f, 6f, SalLavaMid * (0.85f * fade));
                Box(lickX - side * 1f, lickY - 2f, 2f, 2f, SalLavaBright * (0.90f * fade));
            }

            prevCenterX = tierCx;
            prevLeft = leftX;
            prevRight = rightX;
            curY = topY;
        }

        // --- Layer 2: Cracked Obsidian / Basalt Fissure Crater (anchored on groundY, width ~56px) ---
        DrawSalamanderBasaltFissure(cx, groundY, seed, fade, burstFlare, flash, hotCore);

        // --- Layer 3: Ejected Molten Lava Droplets & Initial Basalt Shards ---
        int dropCount = reduced ? 2 : 3;
        for (int i = 0; i < dropCount; i++)
        {
            float cycle = ((age * 0.055f + i * 0.37f + variant * 0.23f) % 1f);
            float dirSign = ((i + variant) & 1) == 0 ? 1f : -1f;
            float spread = (10f + Hash01(seed + i * 31) * 18f) * dirSign;
            float dx = spread * cycle;
            float arcY = (44f + totalH * 0.65f) * cycle - 38f * cycle * cycle;
            float px = Snap2(cx + dx);
            float py = Snap2(groundY - 14f - arcY);
            float dAlpha = MathHelper.Clamp((1f - cycle) * 1.4f, 0f, 1f) * fade;
            float sz = cycle < 0.55f ? 4f : 2f;

            Box(px, py, sz + 4f, sz + 4f, SalInk * (dAlpha * 0.85f));
            Box(px, py, sz, sz, (i == 0 ? SalLavaBright : SalLavaMid) * dAlpha);
        }

        // Eruption burst basalt chips flying out of the vent on ticks 0..9
        if (burstFlare > 0.05f)
        {
            float travel = 1f - burstFlare;
            for (int side = -1; side <= 1; side += 2)
            {
                float rx = Snap2(cx + side * (16f + travel * 22f));
                float ry = Snap2(groundY - 8f - travel * 28f + travel * travel * 24f);
                Box(rx, ry, 8f, 8f, SalInk * burstFlare);
                Box(rx, ry, 4f, 4f, SalBasaltMid * burstFlare);
                Box(rx - side * 1f, ry, 2f, 2f, SalLavaBright * (burstFlare * flash));
            }
        }
    }

    private static void DrawSalamanderBasaltFissure(
        float cx, float groundY, int seed, float fade, float burstFlare, float flash, Color hotCore)
    {
        // Variant-seeded asymmetric basalt crags flanking the lava mouth
        float leftH = SnapEven(12f + MathF.Floor(Hash01(seed + 3) * 3f) * 2f);
        float rightH = SnapEven(10f + MathF.Floor(Hash01(seed + 9) * 3f) * 2f);

        // Continuous dark volcanic fissure foundation seated into dirt
        RawRectWorld(cx - 28f, groundY - 4f, 56f, 10f, SalInk * (0.94f * fade));
        RawRectWorld(cx - 26f, groundY - 2f, 52f, 6f, SalBasaltDark * fade);

        // Left jagged obsidian crag (outer slope + high jagged inner lip catching magma light)
        RawRectWorld(cx - 26f, groundY - leftH - 2f, 16f, leftH + 2f, SalInk * (0.95f * fade));
        RawRectWorld(cx - 24f, groundY - leftH, 12f, leftH, SalBasaltDark * fade);
        RawRectWorld(cx - 20f, groundY - leftH + 2f, 6f, leftH - 4f, SalBasaltMid * fade);
        // Inner face lit warmly by erupting magma
        RawRectWorld(cx - 14f, groundY - leftH + 2f, 2f, leftH - 2f, SalBasaltRim * fade);
        RawRectWorld(cx - 12f, groundY - 8f, 2f, 6f, SalLavaMid * (0.90f * fade));

        // Right jagged obsidian crag (asymmetric stepped silhouette)
        RawRectWorld(cx + 10f, groundY - rightH - 2f, 16f, rightH + 2f, SalInk * (0.95f * fade));
        RawRectWorld(cx + 12f, groundY - rightH, 12f, rightH, SalBasaltDark * fade);
        RawRectWorld(cx + 14f, groundY - rightH + 2f, 6f, rightH - 4f, SalBasaltMid * fade);
        RawRectWorld(cx + 12f, groundY - rightH + 2f, 2f, rightH - 2f, SalBasaltRim * fade);
        RawRectWorld(cx + 10f, groundY - 8f, 2f, 6f, SalLavaMid * (0.90f * fade));

        // Central molten lava fissure throat (bubbling seam between the two crags + lava spill lip)
        RawRectWorld(cx - 12f, groundY - 4f, 24f, 6f, SalLavaDeep * fade);
        RawRectWorld(cx - 10f, groundY - 4f, 20f, 4f, SalLavaMid * fade);
        RawRectWorld(cx - 6f, groundY - 2f, 12f, 4f, SalLavaBright * (fade * (0.82f + 0.18f * flash)));
        RawRectWorld(cx - 4f, groundY - 2f, 8f, 2f, hotCore * (fade * MathF.Min(1f, 0.72f + burstFlare * 0.4f) * (0.70f + 0.30f * flash)));

        // Foreground obsidian slag shard & oozing magma tongue right at the lower fissure lip
        float slagX = cx + ((seed & 1) == 0 ? -4f : 2f);
        RawRectWorld(slagX, groundY, 6f, 4f, SalInk * (0.90f * fade));
        RawRectWorld(slagX + 2f, groundY, 2f, 2f, SalBasaltMid * fade);
        RawRectWorld(cx - 8f, groundY + 2f, 14f, 2f, SalLavaMid * (0.72f * fade));
    }

    // =========================================================================
    // 2. DEATH GUARD — Volumetric Rolling Plague Miasma & Bursting Pustules
    //    Hitbox: circular radius 78f (Rank III: 94f) around p.Center.
    //    Ground line: Center.Y + 18.
    // =========================================================================
    private static void DrawDeathGuard(Projectile p, int rank, int variant)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float age = p.localAI[0];
        float fade = MathHelper.Clamp(p.timeLeft / 28f, 0f, 1f) * MathHelper.Clamp(age / 14f, 0.25f, 1f);
        float radius = rank >= 3 ? 94f : 78f;
        float time = Main.GameUpdateCount * 0.045f;

        float cx = Snap2(p.Center.X);
        float cy = Snap2(p.Center.Y);
        float groundY = Snap2(p.Center.Y + 18f);
        int seed = p.identity * 53 + variant * 89 + 7;

        Color bileGlint = reduced ? Color.Lerp(DgCloudBright, DgBileCore, 0.40f) : DgBileCore;

        // --- Layer 1: Organic Broken Boundary Vapor Wisps (reads true 78/94px radius without a circle!) ---
        int wispCount = reduced ? 4 : 6;
        for (int i = 0; i < wispCount; i++)
        {
            float baseAng = MathHelper.TwoPi * i / wispCount + variant * 0.9f + time * 0.14f;
            float r = radius * (0.88f + 0.07f * MathF.Sin(time * 0.9f + i * 1.7f));
            Vector2 p0 = p.Center + baseAng.ToRotationVector2() * r;
            Vector2 p1 = p.Center + (baseAng + 0.28f).ToRotationVector2() * (r + 3f);
            float wa = 0.42f * fade;
            PlotSteppedBar(p0, p1, 4f, 2f, DgInk * (wa * 0.72f));
            PlotSteppedBar(p0, p1, 4f, 0f, DgCloudMid * wa);
            Box(p1.X, p1.Y - 2f, 4f, 2f, DgCloudBright * (wa * 0.95f));
        }

        // --- Layer 2: Ground-Hugging Rolling Toxic Blight Bank (anchors cloud on terrain, leaves torsos clear!) ---
        float bankHalfW = radius * 0.78f;
        for (int i = -1; i <= 1; i++)
        {
            float drift = MathF.Sin(time * 0.85f + i * 2.1f + variant * 1.4f) * 6f;
            float px = Snap2(cx + i * (bankHalfW * 0.56f) + drift);
            float py = Snap2(groundY - 6f - (i == 0 ? 4f : 0f));
            float pw = SnapEven((i == 0 ? 40f : 34f) + MathF.Sin(time + i + variant) * 4f);
            float ph = SnapEven(i == 0 ? 18f : 16f);
            DrawMiasmaPuff(px, py, pw, ph, 0.62f * fade, flash);
        }

        // --- Layer 3: Perimeter Volumetric Rolling Smoke Billows (HOLLOW CENTER so enemies stay crisp!) ---
        int puffCount = reduced ? 3 : 5;
        for (int i = 0; i < puffCount; i++)
        {
            // Arrange billowing clouds along an upper/flank arch (-2.75 rad .. -0.35 rad)
            float frac = i / (float)Math.Max(1, puffCount - 1);
            float ang = MathHelper.Lerp(-2.82f, -0.32f, frac) + MathF.Sin(time * 0.6f + i * 1.9f + variant) * 0.14f;
            float orbitR = radius * (0.64f + 0.14f * MathF.Sin(time * 0.75f + i * 2.3f + variant * 1.1f));
            float px = Snap2(cx + MathF.Cos(ang) * orbitR);
            float py = Snap2(cy + MathF.Sin(ang) * (orbitR * 0.84f));
            float swell = MathF.Sin(time * 0.95f + i * 1.5f + variant * 2.1f);
            float pw = SnapEven(30f + (i % 2 == 0 ? 8f : 2f) + swell * 4f);
            float ph = SnapEven(18f + (i % 2 == 0 ? 4f : 0f) + swell * 2f);

            // Translucent layered alpha so overlapping trenches stay atmospheric and legible
            DrawMiasmaPuff(px, py, pw, ph, (0.48f + 0.08f * (i % 2)) * fade, flash);
        }

        // --- Layer 4: Rising & Bursting Plague Pustule Bubbles ---
        int bubbleCount = reduced ? 2 : 4;
        for (int i = 0; i < bubbleCount; i++)
        {
            float cycle = ((age * 0.019f + i * 0.27f + variant * 0.31f) % 1f);
            float bxBase = cx + HashSigned(seed + i * 23) * (radius * 0.72f);
            float sway = MathF.Sin(cycle * MathHelper.TwoPi + i * 1.4f) * 5f;
            float bx = Snap2(bxBase + sway);
            float by = Snap2(groundY - 8f - cycle * (radius * 0.78f));

            if (cycle < 0.82f)
            {
                // Swelling toxic bubble
                float grow = MathHelper.Clamp(cycle / 0.75f, 0f, 1f);
                float sz = grow < 0.35f ? 6f : (grow < 0.75f ? 8f : 10f);
                float ba = MathHelper.Clamp(cycle * 4f, 0f, 1f) * fade;

                // Stepped rounded-octagon pixel bubble (ink rim + translucent bile body + crisp specular glint)
                Box(bx, by, sz + 2f, sz - 2f, DgInk * (0.85f * ba));
                Box(bx, by, sz - 2f, sz + 2f, DgInk * (0.85f * ba));
                Box(bx, by, sz - 2f, sz - 2f, DgCloudMid * (0.58f * ba));
                Box(bx - 2f, by - 2f, 2f, 2f, bileGlint * (0.95f * ba * (0.72f + 0.28f * flash)));
            }
            else
            {
                // Bursting pustule pop! 4 outward-stepping bile droplets
                float popT = (cycle - 0.82f) / 0.18f;
                float popA = (1f - popT) * fade;
                float spread = SnapEven(4f + popT * 10f);
                Box(bx - spread, by - spread * 0.6f, 4f, 4f, DgInk * (popA * 0.75f));
                Box(bx - spread, by - spread * 0.6f, 2f, 2f, bileGlint * popA);
                Box(bx + spread, by - spread * 0.6f, 4f, 4f, DgInk * (popA * 0.75f));
                Box(bx + spread, by - spread * 0.6f, 2f, 2f, bileGlint * popA);
                Box(bx - spread * 0.7f, by + spread * 0.5f, 2f, 2f, DgCloudBright * popA);
                Box(bx + spread * 0.7f, by + spread * 0.5f, 2f, 2f, DgCloudBright * popA);
            }
        }

        // Subtle rotting brass censer ember flecks near terrain line (grounding detail)
        if (!reduced)
        {
            for (int i = 0; i < 2; i++)
            {
                float fx = Snap2(cx + (i == 0 ? -1f : 1f) * (radius * 0.34f) + HashSigned(seed + i * 41) * 10f);
                float fy = Snap2(groundY - 2f);
                Box(fx, fy, 6f, 4f, DgInk * (0.70f * fade));
                Box(fx, fy, 4f, 2f, DgBrassShadow * (0.78f * fade));
            }
        }
    }

    // Draws a lumpy 3-tier volumetric 2x2 stepped miasma cloud puff with NON-OVERLAPPING slices
    // (zero muddy double-alpha seams so enemies behind the cloud stay sharp and readable!)
    private static void DrawMiasmaPuff(float cx, float cy, float w, float h, float alpha, float flash)
    {
        if (alpha <= 0.02f || w < 10f || h < 8f) return;

        float topW = SnapEven(MathF.Max(6f, w * 0.60f));
        float midW = SnapEven(w);
        float botW = SnapEven(MathF.Max(8f, w * 0.84f));

        float rowH = SnapEven(MathF.Max(4f, h / 3f));
        float yTop = Snap2(cy - rowH * 1.5f);
        float yMid = yTop + rowH;
        float yBot = yMid + rowH;

        float xTop = Snap2(cx - 2f - topW * 0.5f);
        float xMid = Snap2(cx - midW * 0.5f);
        float xBot = Snap2(cx - botW * 0.5f);

        float inkA = alpha * 0.86f;
        Color inkCol = DgInk * inkA;

        // Top sunlit chartreuse crown slice (with top & side dark swamp-ink perimeter)
        RawRectWorld(xTop, yTop - 2f, topW, 2f, inkCol);
        RawRectWorld(xTop - 2f, yTop, 2f, rowH, inkCol);
        RawRectWorld(xTop + topW, yTop, 2f, rowH, inkCol);
        RawRectWorld(xTop, yTop, topW, rowH, DgCloudBright * (alpha * (0.88f + 0.12f * flash)));

        // Mid billowing toxic-olive body slice (side ink caps + shoulder step caps)
        RawRectWorld(xMid - 2f, yMid, 2f, rowH, inkCol);
        RawRectWorld(xMid + midW, yMid, 2f, rowH, inkCol);
        if (xMid < xTop - 2f)
            RawRectWorld(xMid, yMid - 2f, (xTop - 2f) - xMid, 2f, inkCol);
        if (xMid + midW > xTop + topW + 2f)
            RawRectWorld(xTop + topW + 2f, yMid - 2f, (xMid + midW) - (xTop + topW + 2f), 2f, inkCol);
        RawRectWorld(xMid, yMid, midW, rowH, DgCloudMid * alpha);

        // Lower heavy shaded underbelly slice (side ink caps + bottom ink contour)
        RawRectWorld(xBot - 2f, yBot, 2f, rowH, inkCol);
        RawRectWorld(xBot + botW, yBot, 2f, rowH, inkCol);
        RawRectWorld(xBot, yBot + rowH, botW, 2f, inkCol);
        RawRectWorld(xBot, yBot, botW, rowH, DgCloudDark * (alpha * 1.06f));
    }

    // =========================================================================
    // 3. IMPERIAL FISTS — Golden Armored Bastion Shield Array & True Intercept Zone
    //    Real intercept radius: 64f (Rank III: 76f) full sphere around p.Center.
    //    Facing direction: p.ai[2]. Scales visually with DoctrineZoneProj.InterceptCount!
    // =========================================================================
    private static void DrawImperialFists(Projectile p, int rank, int variant)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float age = p.localAI[0];
        float fade = MathHelper.Clamp(p.timeLeft / 20f, 0f, 1f);
        float time = Main.GameUpdateCount * 0.07f;

        float aimAngle = p.ai[2];
        float shieldRadius = rank >= 3 ? 76f : 64f;
        int cap = rank >= 3 ? 16 : 12;
        int intercepted = p.ModProjectile is DoctrineZoneProj zone
            ? Math.Clamp(zone.InterceptCount, 0, cap)
            : 0;
        float charge = intercepted / (float)cap;

        // Deploy lock-in envelope (ticks 1..10) + expiry repulsor compression telegraph (last 18 ticks)
        float deployT = MathHelper.Clamp(age / 10f, 0f, 1f);
        float deployEase = 1f - MathF.Pow(1f - deployT, 3f);
        float deployFlash = age <= 10f ? (1f - age / 10f) : 0f;
        float expiryT = p.timeLeft <= 18 ? (1f - p.timeLeft / 18f) : 0f;
        float expiryPulse = expiryT > 0f ? MathF.Sin(expiryT * MathHelper.Pi) : 0f;

        float r = shieldRadius * MathHelper.Lerp(0.68f, 1.0f, deployEase) - expiryPulse * 5f;
        Vector2 center = p.Center;
        Color aegisHot = reduced ? Color.Lerp(IfGoldBright, IfAegisCore, 0.35f) : IfAegisCore;

        // --- Layer 1: Rear & Flank Interception Boundary Brackets (communicates full 360° 64/76px radius!) ---
        // Leaves player's armor completely unobstructed while clearly marking real interception range!
        float rearStart = aimAngle + 1.48f;
        float rearSpan = MathHelper.TwoPi - 2.96f;
        int bracketCount = 4;
        for (int i = 0; i < bracketCount; i++)
        {
            float frac = (i + 0.5f) / bracketCount;
            float ang = rearStart + frac * rearSpan;
            Vector2 dir = ang.ToRotationVector2();
            Vector2 tan = new(-dir.Y, dir.X);
            Vector2 mid = center + dir * r;
            Vector2 bL = mid - tan * 10f - dir * 2f;
            Vector2 bR = mid + tan * 10f - dir * 2f;

            float bAlpha = (0.58f + 0.24f * charge + 0.18f * expiryPulse) * fade;
            PlotSteppedBar(bL, mid, 2f, 2f, IfInk * (bAlpha * 0.85f));
            PlotSteppedBar(mid, bR, 2f, 2f, IfInk * (bAlpha * 0.85f));
            PlotSteppedBar(bL, mid, 2f, 0f, IfGoldMid * bAlpha);
            PlotSteppedBar(mid, bR, 2f, 0f, IfGoldMid * bAlpha);
            Box(mid.X, mid.Y, 4f, 4f, IfGoldBright * (bAlpha * (0.75f + 0.25f * flash)));
        }

        // --- Layer 2: Inter-Plate Golden Aegis Hard-Light Conduits (connecting front armor segments) ---
        int plateCount = rank >= 3 ? 7 : 5;
        float frontSpan = rank >= 3 ? 2.42f : 2.26f;
        float plateStep = frontSpan / (plateCount - 1);
        float conduitAlpha = (0.62f + 0.30f * charge + 0.25f * deployFlash + 0.25f * expiryPulse) * fade * (0.68f + 0.32f * flash);

        for (int i = 0; i < plateCount - 1; i++)
        {
            float a0 = aimAngle - frontSpan * 0.5f + i * plateStep;
            float a1 = a0 + plateStep;
            float am = (a0 + a1) * 0.5f;
            Vector2 p0 = center + a0.ToRotationVector2() * (r - 2f);
            Vector2 pm = center + am.ToRotationVector2() * (r - 1f);
            Vector2 p1 = center + a1.ToRotationVector2() * (r - 2f);

            PlotSteppedBar(p0, pm, 4f, 0f, IfGoldMid * (conduitAlpha * 0.65f));
            PlotSteppedBar(pm, p1, 4f, 0f, IfGoldMid * (conduitAlpha * 0.65f));
            PlotSteppedBar(p0, p1, 2f, 0f, aegisHot * conduitAlpha);
        }

        // --- Layer 3: Segmented Armored Golden Bastion Shield Plates (crenellated Imperial Fists fortress wall!) ---
        int centerIdx = plateCount / 2;
        for (int i = 0; i < plateCount; i++)
        {
            float ang = aimAngle - frontSpan * 0.5f + i * plateStep;
            bool isKeystone = (i == centerIdx);
            Vector2 normal = ang.ToRotationVector2();
            Vector2 tangent = new(-normal.Y, normal.X);
            Vector2 plateCenter = center + normal * r;

            float halfLen = isKeystone
                ? (rank >= 3 ? 13f : 14f)
                : (i == 0 || i == plateCount - 1 ? 8f : (rank >= 3 ? 10f : 11f));
            float thick = isKeystone ? 8f : 6f;

            Vector2 endA = plateCenter - tangent * halfLen;
            Vector2 endB = plateCenter + tangent * halfLen;
            Vector2 innerA = endA - normal * 4f;
            Vector2 innerB = endB - normal * 4f;
            Vector2 outerA = endA + normal * 2f;
            Vector2 outerB = endB + normal * 2f;

            // Pass 1: Heavy Gothic dark ink armor outline + outer crenellated battlement notches
            PlotSteppedBar(endA, endB, thick, 2f, IfInk * fade);
            Vector2 merlonA = plateCenter - tangent * (halfLen * 0.55f) + normal * (thick * 0.5f + 2f);
            Vector2 merlonB = plateCenter + tangent * (halfLen * 0.55f) + normal * (thick * 0.5f + 2f);
            Box(merlonA.X, merlonA.Y, 8f, 8f, IfInk * fade);
            Box(merlonB.X, merlonB.Y, 8f, 8f, IfInk * fade);

            // Pass 2: Dark iron backing truss (inward face)
            PlotSteppedBar(innerA, innerB, 4f, 0f, IfIronDark * fade);

            // Pass 3: 3-tier Imperial Gold armor slab (Shadow -> Mid -> Sunlit Outer Bevel)
            PlotSteppedBar(endA, endB, thick, 0f, IfGoldDark * fade);
            PlotSteppedBar(endA, endB, MathF.Max(4f, thick - 2f), 0f, IfGoldMid * fade);
            PlotSteppedBar(outerA, outerB, 2f, 0f, IfGoldBright * fade);

            // Crenellated gold battlement teeth (merlons)
            Box(merlonA.X, merlonA.Y, 4f, 4f, IfGoldMid * fade);
            Box(merlonB.X, merlonB.Y, 4f, 4f, IfGoldMid * fade);
            Box(merlonA.X + normal.X, merlonA.Y + normal.Y, 2f, 2f, IfGoldBright * fade);
            Box(merlonB.X + normal.X, merlonB.Y + normal.Y, 2f, 2f, IfGoldBright * fade);

            // Center keystone prow emblem: miniature iron-and-gold fortress tower / charged Aegis core
            if (isKeystone)
            {
                Vector2 prow = plateCenter + normal * 5f;
                Box(prow.X, prow.Y, 12f, 12f, IfInk * fade);
                Box(prow.X, prow.Y, 8f, 8f, IfIronMid * fade);
                Box(prow.X, prow.Y, 4f, 4f, (charge > 0.2f || expiryPulse > 0.2f ? aegisHot : IfGoldBright) * fade);
            }
        }

        // --- Layer 4: Sleek Compact Aegis Relay Beacon at p.Center (replaces clunky black hexagon!) ---
        float beaconPulse = 0.72f + 0.28f * MathF.Sin(time * 2.2f);
        Box(center.X, center.Y, 12f, 12f, IfInk * (0.86f * fade));
        Box(center.X, center.Y, 16f, 6f, IfInk * (0.86f * fade));
        Box(center.X, center.Y, 6f, 16f, IfInk * (0.86f * fade));
        Box(center.X, center.Y, 8f, 8f, IfIronDark * (0.90f * fade));
        Box(center.X, center.Y, 12f, 2f, IfGoldMid * (0.88f * fade));
        Box(center.X, center.Y, 2f, 12f, IfGoldMid * (0.88f * fade));
        Box(center.X, center.Y, 4f, 4f, aegisHot * (fade * beaconPulse * (0.68f + 0.32f * flash)));

        // Brief directional energy tethers toward front wall during deployment, charge-up, or expiry
        float tetherStrength = MathF.Max(deployFlash, MathF.Max(charge * 0.65f, expiryPulse));
        if (tetherStrength > 0.12f)
        {
            float ta = tetherStrength * 0.62f * fade * (0.65f + 0.35f * flash);
            for (int side = -1; side <= 1; side += 2)
            {
                float a = aimAngle + side * 0.65f;
                Vector2 d = a.ToRotationVector2();
                PlotSteppedBar(center + d * 14f, center + d * (r - 12f), 2f, 0f, aegisHot * ta);
            }
        }
    }

    // =========================================================================
    // 4. WORD BEARERS — Blazing Heretic Ritual Sigil (Dark Litany Rite)
    //    Hitbox: circular radius 104f (Rank III: 122f) around p.Center.
    //    Pulse cadence: localNPCHitCooldown = 34 ticks.
    // =========================================================================
    private static void DrawWordBearers(Projectile p, int rank, int variant)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float age = p.localAI[0];
        float fade = MathHelper.Clamp(p.timeLeft / 24f, 0f, 1f);
        float time = Main.GameUpdateCount * 0.055f;

        float baseR = rank >= 3 ? 120f : 102f;
        float openT = MathHelper.Clamp(age / 12f, 0f, 1f);
        float r = baseR * MathHelper.Lerp(0.45f, 1.0f, 1f - (1f - openT) * (1f - openT));

        // Sync ritual ignition pulse to the exact 34-tick DoT cadence
        float litanyPhase = (age % 34f) / 34f;
        float litanyFlash = MathF.Max(0f, 1f - litanyPhase * 3.0f);
        Color searCore = reduced ? Color.Lerp(WbFlameBright, WbFlameCore, 0.35f) : WbFlameCore;

        Vector2 center = p.Center;
        float rot = time * 0.14f;
        float innerRot = -time * 0.22f;

        // --- Layer 1: Subtle Low-Alpha Central Anchor & Litany Pulse Ripple (NON-OCCLUDING interior!) ---
        // Keeps Chaos Marines / bosses inside the ritual circle 100% readable!
        float anchorA = (0.30f + 0.16f * litanyFlash) * fade;
        float anchorR = r * 0.26f;
        for (int i = 0; i < 4; i++)
        {
            float a = innerRot + i * MathHelper.PiOver2;
            Vector2 d = a.ToRotationVector2();
            PlotSteppedBar(center + d * 6f, center + d * anchorR, 2f, 0f, WbBurgundy * anchorA);
            Box(center.X + d.X * anchorR, center.Y + d.Y * anchorR, 4f, 4f, WbFlameMid * (anchorA * 1.15f));
        }

        // Expanding stepped crimson flame wave during the 34-tick Litany beat
        if (litanyPhase < 0.42f)
        {
            float waveT = litanyPhase / 0.42f;
            float waveR = MathHelper.Lerp(r * 0.42f, r * 0.96f, waveT);
            float waveA = (1f - waveT) * 0.65f * fade * (0.65f + 0.35f * flash);
            for (int i = 0; i < 8; i++)
            {
                float a0 = rot + i * MathHelper.PiOver4 + 0.12f;
                float a1 = a0 + 0.32f;
                PlotSteppedBar(center + a0.ToRotationVector2() * waveR, center + a1.ToRotationVector2() * waveR, 2f, 0f, WbFlameBright * waveA);
            }
        }

        // --- Layer 2: Inner Counter-Rotating Colchisian Runic Glyph Band (at 0.62 * r) ---
        float innerR = r * 0.62f;
        for (int i = 0; i < 8; i++)
        {
            float a = innerRot + i * MathHelper.PiOver4;
            Vector2 d = a.ToRotationVector2();
            Vector2 t = new(-d.Y, d.X);
            Vector2 pos = center + d * innerR;
            float gA = (0.68f + 0.22f * litanyFlash) * fade;

            // Crisp 2x2 pixel-art Colchisian rune motif (alternating forked rune & bar-cross rune)
            Box(pos.X, pos.Y, 10f, 10f, WbInk * (gA * 0.72f));
            if ((i & 1) == 0)
            {
                PlotSteppedBar(pos - t * 4f, pos + t * 4f, 2f, 0f, WbFlameMid * gA);
                PlotSteppedBar(pos - d * 4f, pos + d * 4f, 2f, 0f, WbFlameBright * (gA * (0.78f + 0.22f * flash)));
            }
            else
            {
                Box(pos.X, pos.Y, 6f, 6f, WbCrimson * gA);
                Box(pos.X, pos.Y, 2f, 2f, searCore * (gA * (0.70f + 0.30f * flash)));
            }
        }

        // --- Layer 3: Outer Inscribed 8-Arc Gothic Seal Ring + 8 Barbed Chaos Star Arrowheads ---
        Color arcGlow = Color.Lerp(WbFlameMid, WbFlameBright, litanyFlash * 0.65f) * (0.88f * fade);
        Color arcBurgundy = WbBurgundy * fade;
        Color arcInk = WbInk * (0.92f * fade);

        for (int i = 0; i < 8; i++)
        {
            float a0 = rot + i * MathHelper.PiOver4;
            float arcStart = a0 + 0.13f;
            float arcSpan = MathHelper.PiOver4 - 0.26f;

            // Continuous 9-station stepped Gothic seal arc (gap-free at both R1 102px and R3 120px)
            const int arcPts = 9;
            for (int k = 0; k < arcPts; k++)
            {
                float ak = arcStart + arcSpan * (k / (float)(arcPts - 1));
                Vector2 pt = center + ak.ToRotationVector2() * r;
                Box(pt.X, pt.Y, 12f, 12f, arcInk);
            }
            for (int k = 0; k < arcPts; k++)
            {
                float ak = arcStart + arcSpan * (k / (float)(arcPts - 1));
                Vector2 pt = center + ak.ToRotationVector2() * r;
                Box(pt.X, pt.Y, 8f, 8f, arcBurgundy);
                if (k >= 1 && k <= arcPts - 2 && (k & 1) == 1)
                    Box(pt.X, pt.Y, 4f, 4f, arcGlow);
            }

            // Barbed 8-Pointed Chaos Star Arrowhead Spike (continuous 6px-spaced shaft + twin barbs)
            Vector2 dir = a0.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 root = center + dir * (r - 10f);
            Vector2 shaft = center + dir * (r - 4f);
            Vector2 neck = center + dir * (r + 1f);
            Vector2 mid = center + dir * (r + 7f);
            Vector2 tip = center + dir * (r + 13f + litanyFlash * 3f);
            Vector2 barbL = neck + perp * 6f;
            Vector2 barbR = neck - perp * 6f;

            // Pass 1: Heavy daemon ink outline
            Box(root.X, root.Y, 8f, 8f, WbInk * fade);
            Box(shaft.X, shaft.Y, 8f, 8f, WbInk * fade);
            Box(neck.X, neck.Y, 10f, 10f, WbInk * fade);
            Box(mid.X, mid.Y, 8f, 8f, WbInk * fade);
            Box(tip.X, tip.Y, 8f, 8f, WbInk * fade);
            Box(barbL.X, barbL.Y, 8f, 8f, WbInk * fade);
            Box(barbR.X, barbR.Y, 8f, 8f, WbInk * fade);

            // Pass 2: Charred iron shaft + crimson barbs
            Box(root.X, root.Y, 4f, 4f, WbIronDark * fade);
            Box(shaft.X, shaft.Y, 4f, 4f, WbIronDark * fade);
            Box(neck.X, neck.Y, 6f, 6f, WbIronDark * fade);
            Box(mid.X, mid.Y, 4f, 4f, WbCrimson * fade);
            Box(barbL.X, barbL.Y, 4f, 4f, WbCrimson * fade);
            Box(barbR.X, barbR.Y, 4f, 4f, WbCrimson * fade);

            // Pass 3: Glowing heretic flame spine & blazing arrowhead tip
            Box(shaft.X, shaft.Y, 2f, 2f, WbCrimson * fade);
            Box(neck.X, neck.Y, 2f, 2f, WbFlameMid * fade);
            Box(mid.X, mid.Y, 2f, 2f, WbFlameBright * fade);
            Box(tip.X, tip.Y, 4f, 4f, (litanyFlash > 0.35f ? searCore : WbFlameBright) * (fade * (0.78f + 0.22f * flash)));
        }

        // --- Layer 4: Four Cardinal Rising Warp-Flame Tongues around the Ritual Perimeter ---
        int flameCount = reduced ? 2 : 4;
        float flamePhase = reduced ? MathF.Floor(time * 2.5f) * 0.45f : time * 2.8f;
        for (int i = 0; i < flameCount; i++)
        {
            float a = rot + i * (MathHelper.TwoPi / flameCount) + MathHelper.PiOver4 * 0.5f;
            Vector2 basePos = center + a.ToRotationVector2() * (r * 0.88f);
            float fx = Snap2(basePos.X);
            float fy = Snap2(basePos.Y);
            float sway = MathF.Sin(flamePhase + i * 1.9f) * 3f;
            float fh = SnapEven(16f + MathF.Sin(flamePhase * 1.4f + i * 2.3f) * 4f + litanyFlash * 6f);

            // Crisp 3-tier pixel flame tongue rising vertically (authentic thermal lift)
            Box(fx, fy - 4f, 12f, 10f, WbInk * (0.86f * fade));
            Box(fx + sway, fy - fh * 0.65f, 8f, fh * 0.7f, WbInk * (0.80f * fade));
            Box(fx, fy - 4f, 8f, 6f, WbCrimson * (0.90f * fade));
            Box(fx + sway, fy - fh * 0.62f, 4f, MathF.Max(6f, fh * 0.55f), WbFlameMid * (0.92f * fade));
            Box(fx + sway, fy - fh * 0.78f, 2f, 4f, searCore * (0.92f * fade * (0.72f + 0.28f * flash)));
        }
    }

    // =========================================================================
    // 5. ALPHA LEGION — Recognizable Pixel Holographic Space Marine Sniper Decoy
    //    Fires silenced snipe beam every 52 ticks (42 at Rank III) after age > 14.
    //    Clear helmet + visor, chunky pauldrons, backpack, greaves, silenced sniper rifle!
    // =========================================================================
    private static void DrawAlphaLegion(Projectile p, int rank, int variant)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        int age = (int)p.localAI[0];
        float fade = MathHelper.Clamp(p.timeLeft / 18f, 0f, 1f);
        float time = Main.GameUpdateCount * 0.08f;

        int facing = MathF.Cos(p.ai[2]) >= 0f ? 1 : -1;
        int cadence = rank >= 3 ? 42 : 52;
        int mod = age % cadence;
        int ticksUntilShot = age <= 14 ? (cadence - mod) : (mod == 0 ? 0 : cadence - mod);
        int ticksSinceShot = age < cadence ? 99 : mod;

        bool charging = age > 10 && ticksUntilShot > 0 && ticksUntilShot <= 10;
        bool firing = age >= cadence && ticksSinceShot <= 5;
        float chargeT = charging ? (1f - ticksUntilShot / 10f) : 0f;
        float fireT = firing ? (1f - ticksSinceShot / 5f) : 0f;

        // Materialize / De-rez vertical projection curtain
        float reveal = age < 8 ? (age / 8f) : (p.timeLeft < 14 ? p.timeLeft / 14f : 1f);
        float bob = MathF.Sin(time * 0.9f + variant * 2.1f) * 1.5f;
        float originX = Snap2(p.Center.X);
        float originY = Snap2(p.Center.Y + 4f + bob);
        float emitterY = Snap2(p.Center.Y + 22f);

        // Subtle deterministic holo-glitch slice (disabled in Reduced mode, never 60Hz jitter)
        bool glitchActive = !reduced && ((age + variant * 19) % 46) < 3;
        int glitchRow = -7 + ((age / 12 + variant * 5) % 10);

        // Slow rolling horizontal hologram scanline wave
        int scanBandRow = -11 + ((age / 3 + variant * 4) % 19);

        // --- Layer 1: Grounded Holo-Projector Emitter Puck & Upward Projection Ticks ---
        float emitA = 0.88f * fade;
        Box(originX, emitterY, 24f, 6f, AlInk * emitA);
        Box(originX, emitterY, 20f, 2f, AlHoloDark * emitA);
        Box(originX, emitterY - 2f, 10f, 2f, AlHoloMid * emitA);
        Box(originX, emitterY - 2f, 4f, 2f, AlHoloCore * (emitA * (0.72f + 0.28f * flash)));

        // Subtle stepped projection light ticks rising from emitter toward boots
        float coneA = 0.34f * fade * (0.70f + 0.30f * flash);
        Box(originX - 10f, emitterY - 6f, 2f, 4f, AlHoloBright * coneA);
        Box(originX + 10f, emitterY - 6f, 2f, 4f, AlHoloBright * coneA);

        // --- Layer 2: Pixel-Art Holographic Space Marine Silhouette (Ink -> Armor -> Rifle) ---
        // Reveal clips rows bottom-to-top (-11 = helmet top, +7 = boot bottom)
        int minVisibleRow = (int)MathF.Floor(MathHelper.Lerp(7f, -11f, reveal));
        float baseHoloAlpha = (reduced ? 0.72f : 0.80f) * fade;

        // Pass 1: Crisp dark-teal ink outline silhouette
        DrawHoloSpanArray(AlphaBodyInk, originX, originY, facing, 0f, minVisibleRow, scanBandRow, glitchActive, glitchRow, baseHoloAlpha * 0.90f, flash, reduced);

        // Pass 2: 3-tier turquoise armor (helmet, visor, massive pauldrons, backpack, greaves)
        DrawHoloSpanArray(AlphaBodyArmor, originX, originY, facing, 0f, minVisibleRow, scanBandRow, glitchActive, glitchRow, baseHoloAlpha, flash, reduced);

        // Pass 3: Silenced Stalker-Bolter / Sniper Rifle (kicks back 2px on firing!)
        float recoilX = firing ? -facing * 2f : 0f;
        DrawHoloSpanArray(AlphaRifleSpans, originX, originY, facing, recoilX, minVisibleRow, scanBandRow, glitchActive, glitchRow, baseHoloAlpha * 1.06f, flash, reduced);

        // Materialization / De-rez frontier scanline bar
        if (reveal < 0.99f)
        {
            float barY = originY + minVisibleRow * 2f;
            Box(originX, barY, 34f, 2f, AlHoloCore * (0.88f * fade * (0.70f + 0.30f * flash)));
        }

        // --- Layer 3: Tactical Scope Glint, Laser Sight Acquisition & Silenced Muzzle Flash ---
        if (minVisibleRow <= -4)
        {
            float muzzleX = originX + facing * (25f + (firing ? -2f : 0f));
            float muzzleY = originY - 5f;
            float scopeX = originX + facing * (12f + (firing ? -2f : 0f));
            float scopeY = originY - 9f;

            if (charging)
            {
                float cA = (0.45f + 0.55f * chargeT) * fade * (0.68f + 0.32f * flash);
                // Scope optic acquisition flare
                Box(scopeX, scopeY, 4f, 4f, AlVisorOptic * cA);
                // Short segmented laser-targeter tick extending ahead of the silenced barrel
                float laserLen = SnapEven(8f + chargeT * 16f);
                float laserLeft = facing > 0 ? muzzleX + 2f : muzzleX - 2f - laserLen;
                RawRectWorld(laserLeft, muzzleY - 1f, laserLen, 2f, AlHoloBright * (cA * 0.80f));
                Box(muzzleX + facing * 2f, muzzleY, 4f, 4f, AlHoloCore * cA);
            }
            else if (firing)
            {
                float fA = fireT * fade * (0.65f + 0.35f * flash);
                float starLen = SnapEven(10f + fireT * 8f);
                // Crisp 2x2 stepped silenced muzzle flash star
                Box(muzzleX + facing * 4f, muzzleY, starLen + 4f, 4f, AlInk * (fA * 0.72f));
                Box(muzzleX + facing * 4f, muzzleY, 4f, starLen + 2f, AlInk * (fA * 0.72f));
                Box(muzzleX + facing * 4f, muzzleY, starLen, 2f, AlHoloCore * fA);
                Box(muzzleX + facing * 4f, muzzleY, 2f, starLen - 2f, AlHoloBright * fA);
            }
        }
    }

    private static void DrawHoloSpanArray(
        HoloSpan[] spans,
        float originX,
        float originY,
        int facing,
        float offsetX,
        int minVisibleRow,
        int scanBandRow,
        bool glitchActive,
        int glitchRow,
        float alpha,
        float flash,
        bool reduced)
    {
        for (int i = 0; i < spans.Length; i++)
        {
            HoloSpan s = spans[i];
            int rowBottom = s.Y + s.H - 1;
            if (rowBottom < minVisibleRow) continue;

            int clippedTop = Math.Max((int)s.Y, minVisibleRow);
            int clippedH = rowBottom - clippedTop + 1;
            if (clippedH <= 0) continue;

            // Flip X cleanly around originX when facing left (-1)
            float localLeft = facing >= 0 ? s.X * 2f : -(s.X + s.W) * 2f;
            float glitchShift = (glitchActive && Math.Abs(clippedTop - glitchRow) <= 1) ? facing * 2f : 0f;

            float wx = originX + localLeft + offsetX + glitchShift;
            float wy = originY + clippedTop * 2f;
            float pw = s.W * 2f;
            float ph = clippedH * 2f;

            bool onScanBand = clippedTop <= scanBandRow && rowBottom >= scanBandRow;
            Color col = ResolveAlphaTone(s.Tone, onScanBand, reduced, flash);

            // Subtle holographic scanline rhythm on body armor (keeps outline crisp!)
            float rowMod = (s.Tone != 0 && s.Tone != 4 && s.Tone != 7 && ((clippedTop & 1) == 0)) ? 0.88f : 1.0f;
            float finalA = Math.Min(1f, alpha * rowMod);

            RawRectWorld(wx, wy, pw, ph, col * finalA);
        }
    }

    private static Color ResolveAlphaTone(byte tone, bool onScanBand, bool reduced, float flash)
    {
        Color c = tone switch
        {
            0 => AlInk,
            1 => AlHoloDark,
            2 => AlHoloMid,
            3 => AlHoloBright,
            4 => reduced ? Color.Lerp(AlHoloBright, AlHoloCore, 0.40f) : AlHoloCore,
            5 => AlGunDark,
            6 => AlGunMid,
            7 => Color.Lerp(AlVisorOptic, AlHoloCore, 0.25f * flash),
            _ => AlHoloMid
        };

        if (onScanBand && tone is 1 or 2 or 3 or 5 or 6)
            c = Color.Lerp(c, AlHoloCore, reduced ? 0.22f : 0.42f * flash);

        return c;
    }

    // =========================================================================
    // 6. DARK ANGELS — Unstable Overcharged Plasma Sphere (Delayed Detonation)
    //    Fuse: p.ai[2] (29..50 ticks). Spawns DoctrineShockwaveProj at timeLeft == 0!
    // =========================================================================
    private static void DrawDarkAngels(Projectile p, int rank, int variant)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        int age = (int)p.localAI[0];
        float totalFuse = MathF.Max(18f, p.ai[2]);
        float fuse = MathHelper.Clamp(1f - p.timeLeft / totalFuse, 0f, 1f);
        float time = Main.GameUpdateCount * 0.11f;

        // Quantized 20fps pixel-art boil step (crisp volatility without 60Hz noise)
        int qStep = age / 3;
        int seed = p.identity * 43 + variant * 67 + 5;

        // Final-ticks criticality pinch -> explosive swell telegraph!
        float pinchMod = 0f;
        if (p.timeLeft <= 6 && p.timeLeft >= 4)
            pinchMod = -3f;
        else if (p.timeLeft <= 3)
            pinchMod = (4 - p.timeLeft) * 2.2f;

        float baseR = MathHelper.Lerp(11f, 19f, fuse) + (rank >= 3 ? 2f : 0f) + pinchMod;
        float cx = Snap2(p.Center.X);
        float cy = Snap2(p.Center.Y);
        Color starCore = reduced ? Color.Lerp(DaPlasmaBright, DaPlasmaCore, 0.38f) : DaPlasmaCore;

        // --- Layer 1: Fracturing Deathwing-Bone Magnetic Containment Calipers ---
        // Two opposing curved armor brackets orbiting the orb and widening apart as containment fails!
        float caliperR = baseR + 5f + fuse * 6f;
        float caliperRot = time * (0.45f + fuse * 0.55f) + variant * 1.6f;
        for (int side = 0; side < 2; side++)
        {
            float baseAng = caliperRot + side * MathHelper.Pi;
            float span = 0.72f - fuse * 0.16f;
            Vector2 c0 = p.Center + (baseAng - span).ToRotationVector2() * caliperR;
            Vector2 cm = p.Center + baseAng.ToRotationVector2() * (caliperR + 2f);
            Vector2 c1 = p.Center + (baseAng + span).ToRotationVector2() * caliperR;

            PlotSteppedBar(c0, cm, 4f, 2f, DaInk * 0.92f);
            PlotSteppedBar(cm, c1, 4f, 2f, DaInk * 0.92f);
            PlotSteppedBar(c0, cm, 4f, 0f, DaBoneDark);
            PlotSteppedBar(cm, c1, 4f, 0f, DaBoneDark);
            PlotSteppedBar(c0, cm, 2f, 0f, DaBoneLight);
            Box(cm.X, cm.Y, 4f, 4f, DaPlasmaBright * (0.70f + 0.30f * fuse));
        }

        // --- Layer 2: Boiling 2x2 Stepped Plasma Sphere (Non-overlapping horizontal scan slices) ---
        float stepY = 4f;
        int halfSlices = Math.Clamp((int)MathF.Ceiling(baseR / stepY), 2, 6);
        float coreFrac = MathHelper.Lerp(0.32f, 0.72f, fuse);
        float coreShiftX = MathF.Sin(qStep * 1.3f + variant) * 2f;
        float coreShiftY = MathF.Cos(qStep * 1.1f + variant) * 2f;

        for (int s = -halfSlices; s <= halfSlices; s++)
        {
            float dy = s * stepY;
            float normY = MathF.Abs(dy) / MathF.Max(2f, baseR + 2f);
            if (normY >= 1f) continue;

            float circleW = 2f * baseR * MathF.Sqrt(1f - normY * normY);
            // Asymmetric boiling bulge so the orb looks alive & unstable (never a sterile circle!)
            float boil = MathF.Sin(s * 1.85f + qStep * 1.7f + variant * 2.1f) * (2f + fuse * 2.5f);
            float sliceW = SnapEven(MathF.Max(6f, circleW + boil));
            float sliceX = Snap2(cx - sliceW * 0.5f + MathF.Cos(s * 1.4f + qStep) * 1.2f);
            float sliceY = Snap2(cy + dy - stepY * 0.5f);

            // Outer Caliban ink rim
            RawRectWorld(sliceX - 2f, sliceY - (s == -halfSlices ? 2f : 0f), sliceW + 4f,
                stepY + (s == -halfSlices || s == halfSlices ? 2f : 0f), DaInk * 0.94f);

            // Deep Caliban emerald outer shell
            RawRectWorld(sliceX, sliceY, sliceW, stepY, DaPlasmaDark);

            // Mid luminous emerald plasma body
            if (sliceW >= 8f)
            {
                float midW = sliceW - 4f;
                RawRectWorld(sliceX + 2f, sliceY, midW, stepY, DaPlasmaMid);
            }

            // Bright mint-emerald inner plasma & swelling white-hot star core
            float coreDistY = MathF.Abs(dy - coreShiftY) / MathF.Max(2f, baseR * coreFrac);
            if (coreDistY < 1f && sliceW >= 10f)
            {
                float innerW = SnapEven(MathF.Min(sliceW - 6f, 2f * baseR * coreFrac * MathF.Sqrt(1f - coreDistY * coreDistY)));
                if (innerW >= 4f)
                {
                    float ix = Snap2(cx + coreShiftX - innerW * 0.5f);
                    RawRectWorld(ix, sliceY, innerW, stepY, DaPlasmaBright * (0.85f + 0.15f * flash));
                    if (innerW >= 6f && coreDistY < 0.72f)
                    {
                        float hotW = SnapEven(MathF.Max(2f, innerW - 4f));
                        RawRectWorld(Snap2(cx + coreShiftX - hotW * 0.5f), sliceY, hotW, stepY,
                            starCore * (0.72f + 0.28f * flash));
                    }
                }
            }
        }

        // --- Layer 3: Whipping Jagged Stepped Plasma Discharge Arcs ---
        int arcCount = reduced ? 2 : 3;
        for (int i = 0; i < arcCount; i++)
        {
            float a = MathHelper.TwoPi * i / arcCount + qStep * 0.52f + variant * 1.3f;
            Vector2 d = a.ToRotationVector2();
            Vector2 perp = new(-d.Y, d.X);
            float reach = baseR * (1.42f + 0.48f * fuse);

            Vector2 p0 = p.Center + d * (baseR - 2f);
            float zig = HashSigned(seed + i * 29 + qStep * 17) * (6f + fuse * 4f);
            Vector2 p1 = p.Center + d * ((baseR + reach) * 0.52f) + perp * zig;
            Vector2 p2 = p.Center + d * reach + perp * (-zig * 0.45f);

            float arcA = (0.72f + 0.28f * fuse) * (0.68f + 0.32f * flash);
            PlotSteppedBar(p0, p1, 2f, 2f, DaInk * (arcA * 0.80f));
            PlotSteppedBar(p1, p2, 2f, 2f, DaInk * (arcA * 0.72f));
            PlotSteppedBar(p0, p1, 2f, 0f, starCore * arcA);
            PlotSteppedBar(p1, p2, 2f, 0f, DaPlasmaBright * arcA);
        }

        // --- Layer 4: Orbiting Ejected Plasma Sparks & Criticality Star-Flare Cross ---
        int sparkCount = reduced ? 2 : 3;
        for (int i = 0; i < sparkCount; i++)
        {
            float sa = time * (1.4f + i * 0.35f) + i * 2.1f + variant;
            float sr = baseR + 8f + fuse * 10f + MathF.Sin(time * 2f + i) * 3f;
            float sx = Snap2(cx + MathF.Cos(sa) * sr);
            float sy = Snap2(cy + MathF.Sin(sa) * sr);
            Box(sx, sy, 6f, 6f, DaInk * 0.85f);
            Box(sx, sy, 2f, 2f, DaPlasmaBright);
        }

        // Criticality diamond cross-flare in final 40% of fuse (compact local burst, zero screen wash)
        if (fuse > 0.58f)
        {
            float cf = (fuse - 0.58f) / 0.42f;
            float crossSpan = SnapEven(MathHelper.Lerp(14f, 42f, cf * cf));
            float ca = cf * (0.62f + 0.38f * flash);
            Box(cx, cy, crossSpan + 4f, 6f, DaInk * (ca * 0.65f));
            Box(cx, cy, 6f, crossSpan + 4f, DaInk * (ca * 0.65f));
            Box(cx, cy, crossSpan, 2f, starCore * ca);
            Box(cx, cy, 2f, crossSpan, starCore * ca);
        }
    }

    // =========================================================================
    // Low-Level Strict 2x2 Pixel Grid Primitives (Zero Rotation, Zero Allocation)
    // =========================================================================
    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    private static void RawRectWorld(float leftX, float topY, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0) return;
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            new Vector2(leftX - Main.screenPosition.X, topY - Main.screenPosition.Y),
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            Vector2.Zero,
            new Vector2(w, h),
            SpriteEffects.None
        );
    }

    private static void Box(float cx, float cy, float w, float h, Color color)
    {
        if (w < 2f || h < 2f || color.A == 0) return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        float x = Snap2(cx - sw * 0.5f);
        float y = Snap2(cy - sh * 0.5f);
        RawRectWorld(x, y, sw, sh, color);
    }

    // Draws a crisp 2x2 stair-stepped coarse-pixel stroke between two world points (zero rotated rects!)
    private static void PlotSteppedBar(Vector2 a, Vector2 b, float thick, float pad, Color color)
    {
        if (color.A == 0 || thick <= 0f) return;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float size = SnapEven(thick) + pad * 2f;

        if (dist < 2f)
        {
            Box(a.X, a.Y, size, size, color);
            return;
        }

        float stepLen = MathF.Max(3f, SnapEven(thick) * 0.62f);
        int steps = Math.Clamp((int)MathF.Ceiling(dist / stepLen), 1, 16);

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Box(a.X + dx * t, a.Y + dy * t, size, size, color);
        }
    }

    private static float HashSigned(int x)
    {
        unchecked
        {
            uint h = (uint)x;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return ((h & 0xFFFFu) / 32767.5f) - 1f;
        }
    }

    private static float Hash01(int x) => (HashSigned(x) + 1f) * 0.5f;
}
