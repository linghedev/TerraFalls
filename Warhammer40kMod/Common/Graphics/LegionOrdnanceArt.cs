using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Doctrines;

namespace Warhammer40kMod.Common.Graphics;

/// <summary>
/// Client-only 2x2 coarse-pixel ordnance renderer for all non-BlackLegion
/// <see cref="Content.Doctrines.DoctrineLanceProj"/> and <see cref="Content.Doctrines.DoctrineBladeProj"/> variants.
/// Enforces strict axis-aligned 2x2 Terraria pixel snapping (zero rotated rects), dark outer ink silhouettes,
/// 3-tier shading, deterministic motion (zero 60Hz random jitter), zero per-frame heap allocations,
/// dedicated-server guards, and full BattleEffects.Reduced / BattleEffects.Flash compliance.
/// </summary>
internal static class LegionOrdnanceArt
{
    // --- Shared Dark Inks & Metals ---
    private static readonly Color InkBlack = new(14, 14, 22);
    private static readonly Color InkNavy = new(12, 18, 36);
    private static readonly Color InkPine = new(10, 24, 18);
    private static readonly Color InkCrimson = new(36, 10, 18);
    private static readonly Color InkPlum = new(26, 10, 38);
    private static readonly Color InkTeal = new(10, 28, 34);

    private static readonly Color SteelDark = new(44, 48, 58);
    private static readonly Color SteelMid = new(102, 112, 126);
    private static readonly Color SteelBright = new(184, 196, 212);
    private static readonly Color SteelHot = new(238, 244, 252);

    private static readonly Color GoldShadow = new(148, 104, 24);
    private static readonly Color GoldMid = new(224, 180, 62);
    private static readonly Color GoldBright = new(255, 236, 144);

    // --- Thousand Sons Palette (Prospero Lapis + Rubric Gold + Heterochromatic Cyan/Magenta Tzeentch Flame) ---
    private static readonly Color TsLapisDark = new(18, 52, 96);
    private static readonly Color TsLapisMid = new(28, 104, 148);
    private static readonly Color TsCyanMid = new(78, 232, 252);
    private static readonly Color TsCyanHot = new(224, 254, 255);
    private static readonly Color TsWarpDeep = new(102, 32, 158);
    private static readonly Color TsWarpMid = new(216, 72, 226);
    private static readonly Color TsWarpHot = new(255, 186, 250);

    // --- Space Wolves Palette (Fenris Slate + Glacier Ice + Amber Eye) ---
    private static readonly Color SwSlateDark = new(42, 68, 98);
    private static readonly Color SwSlateMid = new(96, 134, 166);
    private static readonly Color SwIceDeep = new(48, 132, 198);
    private static readonly Color SwIceMid = new(138, 228, 255);
    private static readonly Color SwIceHot = new(242, 252, 255);
    private static readonly Color SwAmberEye = new(255, 206, 74);

    // --- Iron Warriors Palette (Hazard Yellow + Soot Black + Cold Iron + Mortar Fire/Smoke) ---
    private static readonly Color IwHazardDark = new(156, 114, 20);
    private static readonly Color IwHazardMid = new(228, 182, 36);
    private static readonly Color IwHazardBright = new(255, 226, 102);
    private static readonly Color IwSoot = new(20, 20, 24);
    private static readonly Color IwFireDark = new(184, 62, 22);
    private static readonly Color IwFireMid = new(255, 148, 48);
    private static readonly Color IwFireHot = new(255, 236, 154);
    private static readonly Color IwSmokeDark = new(46, 44, 50);
    private static readonly Color IwSmokeMid = new(86, 82, 90);

    // --- Dark Angels Palette ---
    private static readonly Color DaBoneDark = new(146, 134, 102);
    private static readonly Color DaBoneMid = new(218, 206, 170);
    private static readonly Color DaPlasmaDeep = new(22, 136, 84);
    private static readonly Color DaPlasmaMid = new(76, 245, 168);
    private static readonly Color DaPlasmaHot = new(228, 255, 242);

    // --- White Scars & Night Lords Lightning Palettes ---
    private static readonly Color WsBoltDeep = new(42, 136, 214);
    private static readonly Color WsBoltMid = new(116, 232, 255);
    private static readonly Color WsBoltHot = new(242, 252, 255);
    private static readonly Color WsCrimson = new(196, 38, 44);
    private static readonly Color WsIvory = new(232, 234, 238);

    private static readonly Color NlBoltDeep = new(34, 62, 154);
    private static readonly Color NlBoltMid = new(118, 182, 255);
    private static readonly Color NlBoltHot = new(224, 242, 255);
    private static readonly Color NlTerrorDark = new(148, 26, 46);
    private static readonly Color NlTerrorMid = new(224, 68, 92);

    // --- Raven Guard Palette ---
    private static readonly Color RgShadow = new(32, 36, 52);
    private static readonly Color RgVioletDeep = new(88, 76, 178);
    private static readonly Color RgVioletMid = new(148, 138, 248);

    // --- Blood Ravens Palette ---
    private static readonly Color BrCrimsonDeep = new(112, 22, 32);
    private static readonly Color BrCrimsonMid = new(176, 42, 52);
    private static readonly Color BrAmberMid = new(255, 188, 92);
    private static readonly Color BrAmberHot = new(255, 244, 198);

    // --- Alpha Legion Palette ---
    private static readonly Color AlTealDeep = new(24, 108, 122);
    private static readonly Color AlMintMid = new(96, 246, 212);
    private static readonly Color AlMintHot = new(230, 255, 248);

    // --- Emperor's Children Palette ---
    private static readonly Color EcPurpleDeep = new(112, 30, 136);
    private static readonly Color EcMagentaMid = new(248, 98, 206);
    private static readonly Color EcMagentaHot = new(255, 218, 246);

    // --- Sons of Horus Palette ---
    private static readonly Color SohTealDark = new(28, 76, 68);
    private static readonly Color SohTealMid = new(56, 136, 120);
    private static readonly Color SohJadeBright = new(126, 244, 206);
    private static readonly Color SohJadeHot = new(226, 255, 244);

    // --- Ultramarines Palette ---
    private static readonly Color UmBlueDark = new(22, 56, 124);
    private static readonly Color UmBlueMid = new(42, 98, 192);
    private static readonly Color UmSkyBright = new(126, 208, 255);
    private static readonly Color UmSkyHot = new(232, 248, 255);

    // --- Grey Knights Palette ---
    private static readonly Color GkAzureDeep = new(52, 134, 212);
    private static readonly Color GkAzureMid = new(132, 224, 255);
    private static readonly Color GkAzureHot = new(238, 252, 255);

    // --- Deathwatch Palette ---
    private static readonly Color DwBlackArmor = new(30, 34, 44);
    private static readonly Color DwWatchRed = new(226, 64, 62);

    // =========================================================================
    // Public Entry 1: DoctrineLanceProj (Instant Beams & Travelling Ordnance)
    // =========================================================================
    internal static void DrawLance(
        Projectile p,
        LegionProfile profile,
        int rank,
        int variant,
        Vector2 heading,
        bool instant,
        Vector2 beamEnd,
        Color tint)
    {
        if (Main.dedServ || p == null || !p.active || profile == null || !TextureAssets.MagicPixel.IsLoaded)
            return;

        if (profile.Id == LegionId.BlackLegion)
            return;

        Vector2 dir = heading.LengthSquared() > 0.0001f
            ? Vector2.Normalize(heading)
            : p.velocity.SafeNormalize(Vector2.UnitX);

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        if (instant)
        {
            switch (profile.Id)
            {
                case LegionId.DarkAngels:
                    DrawDarkAngelsPlasmaBeam(p, rank, dir, beamEnd, reduced, flash);
                    return;

                case LegionId.WhiteScars:
                    DrawWhiteScarsLightning(p, rank, dir, beamEnd, reduced, flash);
                    return;

                case LegionId.NightLords:
                    DrawNightLordsChainLightning(p, rank, dir, beamEnd, reduced, flash);
                    return;

                case LegionId.RavenGuard:
                    DrawRavenGuardClawCorridor(p, rank, dir, beamEnd, reduced, flash);
                    return;

                case LegionId.BloodRavens:
                    DrawBloodRavensScryBeam(p, rank, dir, beamEnd, reduced, flash);
                    return;

                case LegionId.AlphaLegion:
                    DrawAlphaLegionSnipeRail(p, rank, dir, beamEnd, reduced, flash);
                    return;

                default:
                    DrawFallbackBeam(p, profile, dir, beamEnd, tint, reduced, flash);
                    return;
            }
        }

        switch (profile.Id)
        {
            case LegionId.EmperorsChildren:
                DrawEmperorsChildrenSonicFan(p, rank, variant, dir, reduced, flash);
                return;

            case LegionId.SonsOfHorus:
                DrawSonsOfHorusSpeartip(p, rank, dir, reduced, flash);
                return;

            case LegionId.Ultramarines:
                DrawUltramarinesCodexBolt(p, rank, variant, dir, reduced, flash);
                return;

            case LegionId.IronHands:
                DrawIronHandsGalvanicSlug(p, rank, dir, reduced, flash);
                return;

            case LegionId.GreyKnights:
                DrawGreyKnightsNemesisLance(p, rank, dir, reduced, flash);
                return;

            case LegionId.Deathwatch:
                DrawDeathwatchSpecialRound(p, rank, variant, dir, tint, reduced, flash);
                return;

            default:
                DrawFallbackBolt(p, profile, dir, tint, reduced, flash);
                return;
        }
    }

    // =========================================================================
    // Public Entry 2: DoctrineBladeProj (Khopesh, Frost Fangs, Siege Mortars)
    // =========================================================================
    internal static void DrawBlade(Projectile p, LegionProfile profile, int rank, int slot)
    {
        if (Main.dedServ || p == null || !p.active || profile == null || !TextureAssets.MagicPixel.IsLoaded)
            return;

        if (profile.Id == LegionId.BlackLegion)
            return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        switch (profile.Id)
        {
            case LegionId.ThousandSons:
                DrawThousandSonsKhopesh(p, rank, slot, reduced, flash);
                return;

            case LegionId.SpaceWolves:
                DrawSpaceWolvesFrostFang(p, rank, slot, reduced, flash);
                return;

            case LegionId.IronWarriors:
                DrawIronWarriorsMortarShell(p, rank, slot, reduced, flash);
                return;

            default:
                DrawFallbackBlade(p, profile, reduced, flash);
                return;
        }
    }

    // =========================================================================
    // BLADE 1: Thousand Sons — Curved Psychic Khopesh Blades
    //   Orbit Windup (age < 18 + slot*3): Lotus halo, gold pommel & crossguard,
    //   curved cobalt-gold-cyan sickle blade, rising cyan/magenta charge flame.
    //   Homing Flight (age >= launchTick): Heterochromatic Tzeentchian cyan +
    //   magenta-violet twin-strand tail flame with trailing gold embers.
    // =========================================================================
    private static void DrawThousandSonsKhopesh(Projectile p, int rank, int slot, bool reduced, float flash)
    {
        int age = Math.Max(0, (int)p.localAI[0]);
        int launchTick = 18 + slot * 3;
        bool orbiting = age < launchTick;
        float chargeT = orbiting ? MathHelper.Clamp(age / (float)Math.Max(1, launchTick), 0f, 1f) : 1f;
        float fade = p.timeLeft < 12 ? MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        Vector2 center = p.Center;
        Vector2 dir = p.rotation.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        // During orbit p.rotation = orbitAngle + Pi/2, so -perp points cleanly outward from the player!
        Vector2 outDir = -perp;

        float scale = (rank >= 3 ? 1.06f : 1.0f) * MathHelper.Lerp(0.76f, 1f, MathF.Min(1f, (age + 1) / 4f));
        float energyAlpha = fade * (0.68f + 0.32f * flash);
        bool preLaunchPulse = orbiting && (launchTick - age <= 5);
        bool launchSnap = !orbiting && (age - launchTick <= 4);

        Color cyanHot = reduced ? Color.Lerp(TsCyanMid, TsCyanHot, 0.45f) : TsCyanHot;
        Color warpHot = reduced ? Color.Lerp(TsWarpMid, TsWarpHot, 0.45f) : TsWarpHot;
        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;

        // 1. Heterochromatic Tzeentchian Flame Tail (both subtle orbital charge wake and rich homing comet tail)
        DrawKhopeshFlameWake(p, dir, outDir, slot, orbiting, chargeT, energyAlpha, reduced, cyanHot, warpHot, goldHot);

        // 2. Curved Khopesh Anatomy (Pommel -> Wrapped Grip -> Ornate Gold Crossguard -> Sickle-Hooked Blade)
        Vector2 pommel = center - dir * (17f * scale);
        Vector2 grip = center - dir * (13f * scale);
        Vector2 guard = center - dir * (9f * scale);
        Vector2 guardL = guard - outDir * (7f * scale);
        Vector2 guardR = guard + outDir * (7f * scale);

        Span<Vector2> blade = stackalloc Vector2[5];
        blade[0] = guard;                                                            // hilt-blade tang
        blade[1] = center - dir * (3f * scale) + outDir * (1f * scale);              // straight ricasso
        blade[2] = center + dir * (5f * scale) + outDir * (7.5f * scale);            // wide forward khopesh belly
        blade[3] = center + dir * (13f * scale) + outDir * (8f * scale);             // curved sickle crest
        blade[4] = center + dir * (21f * scale) + outDir * (2f * scale);             // wicked hooked razor tip

        Span<float> bThick = stackalloc float[4];
        bThick[0] = 6f;
        bThick[1] = 8f;
        bThick[2] = 6f;
        bThick[3] = 4f;

        // Unified 4-pass painter's order -> crisp dark Terraria pixel silhouette with zero internal seam lines!
        for (int pass = 0; pass < 4; pass++)
        {
            if (pass == 0)
            {
                // Pass 0: Continuous dark ink outline across hilt, crossguard & full sickle blade
                PlotSteppedBar(pommel, guard, 4f, 2f, InkNavy * fade);
                PlotSteppedBar(guardL, guardR, 4f, 2f, InkNavy * fade);
                for (int i = 0; i < 4; i++)
                    PlotSteppedBar(blade[i], blade[i + 1], bThick[i], 2f, InkNavy * fade);
                Box(blade[4].X, blade[4].Y, 6f, 6f, InkNavy * fade);
            }
            else if (pass == 1)
            {
                // Pass 1: Deep Prospero lapis hilt + deep cobalt blade spine
                PlotSteppedBar(pommel, guard, 4f, 0f, TsLapisDark * fade);
                for (int i = 0; i < 4; i++)
                    PlotSteppedBar(blade[i], blade[i + 1], bThick[i], 0f, (i == 0 ? TsLapisDark : TsLapisMid) * fade);
            }
            else if (pass == 2)
            {
                // Pass 2: Ornate Rubric Gold pommel, grip wrap band, crossguard & inner spine filigree
                Box(pommel.X, pommel.Y, 4f, 4f, GoldMid * fade);
                Box(pommel.X, pommel.Y, 2f, 2f, goldHot * fade);
                Box(grip.X, grip.Y, 2f, 2f, GoldShadow * fade);

                PlotSteppedBar(guardL, guardR, 4f, 0f, GoldShadow * fade);
                PlotSteppedBar(guardL + dir * 1f, guardR + dir * 1f, 2f, 0f, GoldMid * fade);
                Box(guardL.X, guardL.Y, 2f, 2f, goldHot * fade);
                Box(guardR.X, guardR.Y, 2f, 2f, goldHot * fade);

                // Gold inlay ridge tracing the inner concave spine of the khopesh
                Vector2 innerShift = -outDir * 2f;
                PlotSteppedBar(blade[0] + innerShift * 0.5f, blade[1] + innerShift, 2f, 0f, GoldMid * fade);
                PlotSteppedBar(blade[1] + innerShift, blade[2] + innerShift, 2f, 0f, GoldMid * fade);
            }
            else
            {
                // Pass 3: Gleaming psychic cyan outer cutting edge + iridescent Tzeentch scarab gem at guard
                Vector2 edgeShift = outDir * 2f;
                PlotSteppedBar(blade[1] + edgeShift, blade[2] + edgeShift, 4f, 0f, TsCyanMid * energyAlpha);
                PlotSteppedBar(blade[2] + edgeShift, blade[3] + edgeShift, 4f, 0f, TsCyanMid * energyAlpha);
                PlotSteppedBar(blade[3] + edgeShift * 0.6f, blade[4], 2f, 0f, cyanHot * energyAlpha);

                // Razor highlight along peak belly curve
                PlotSteppedBar(blade[2] + edgeShift, blade[3] + edgeShift, 2f, 0f, cyanHot * energyAlpha);
                Box(blade[4].X, blade[4].Y, 2f, 2f, cyanHot * fade);

                // Alternating/charging heterochromatic scarab jewel right at the crossguard center
                bool shiftMagenta = preLaunchPulse || launchSnap || (((slot + (age / 6)) & 1) == 1);
                Color gemCol = shiftMagenta ? warpHot : cyanHot;
                Box(guard.X, guard.Y, 4f, 4f, (shiftMagenta ? TsWarpMid : TsCyanMid) * energyAlpha);
                Box(guard.X, guard.Y, 2f, 2f, gemCol * energyAlpha);
            }
        }

        // 3. Staggered Pre-Launch Charge Telegraph (last 5 ticks before this slot launches)
        if (preLaunchPulse)
        {
            float pT = 1f - (launchTick - age) / 5f;
            float spread = MathHelper.Lerp(12f, 4f, pT);
            Vector2 c1 = guard + outDir * spread;
            Vector2 c2 = guard - outDir * spread;
            Box(c1.X, c1.Y, 6f, 6f, InkPlum * (0.78f * fade));
            Box(c1.X, c1.Y, 2f, 2f, warpHot * energyAlpha);
            Box(c2.X, c2.Y, 6f, 6f, InkNavy * (0.78f * fade));
            Box(c2.X, c2.Y, 2f, 2f, goldHot * energyAlpha);
        }
        else if (launchSnap)
        {
            // Compact crisp gold-magenta launch cross-spark at hilt (zero fullscreen flash)
            float sFade = (1f - (age - launchTick) / 5f) * energyAlpha;
            float arm = 8f + (age - launchTick) * 1.5f;
            PlotSteppedBar(guard - outDir * arm, guard + outDir * arm, 2f, 0f, warpHot * sFade);
            PlotSteppedBar(guard - dir * (arm * 0.7f), guard + dir * (arm * 0.5f), 2f, 0f, goldHot * sFade);
        }
        else if (orbiting && !reduced)
        {
            // Subtle rising arcane charge spark trailing the blade belly during orbit windup
            float pulse = (age + slot * 5) % 8;
            Vector2 wisp = blade[2] + outDir * (4f + pulse * 0.5f) - dir * (pulse * 0.8f);
            Color wCol = ((slot & 1) == 0 ? TsWarpMid : TsCyanMid) * (0.45f + 0.50f * chargeT) * energyAlpha;
            Box(wisp.X, wisp.Y, 6f, 6f, InkPlum * (0.55f * fade));
            Box(wisp.X, wisp.Y, 2f, 2f, wCol);
        }
    }

    private static void DrawKhopeshFlameWake(
        Projectile p,
        Vector2 dir,
        Vector2 outDir,
        int slot,
        bool orbiting,
        float chargeT,
        float energyAlpha,
        bool reduced,
        Color cyanHot,
        Color warpHot,
        Color goldHot)
    {
        int maxHist = orbiting ? (reduced ? 3 : 5) : (reduced ? 5 : 8);
        maxHist = Math.Min(maxHist, p.oldPos.Length);

        Span<Vector2> pts = stackalloc Vector2[9];
        int count = 0;
        pts[count++] = p.Center - dir * 13f;

        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            pts[count++] = p.oldPos[i] + p.Size * 0.5f;
        }
        if (count < 2) return;

        int age = (int)p.localAI[0];
        float wakeAlpha = orbiting ? (0.45f + 0.45f * chargeT) * energyAlpha : energyAlpha;
        bool invertHues = (slot & 1) == 1;

        // Pass 1: Dark outline on leading half so heterochromatic flame pops cleanly against bright sky
        int outlineSegs = Math.Min(count - 1, orbiting ? 2 : 4);
        for (int i = 0; i < outlineSegs; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            float w = MathF.Max(2f, SnapEven((orbiting ? 4f : 6f) * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 2f, InkPlum * (0.76f * wakeAlpha));
        }

        // Pass 2: Braided heterochromatic twin-tone flame (Tzeentch Magenta-Violet <-> Psychic Cyan)
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            float wave = MathF.Sin((i * 1.15f) - (age * 0.35f) + slot * 1.4f) * (orbiting ? 2.5f : 4.2f) * frac;
            Vector2 offA = outDir * wave;
            Vector2 offB = -outDir * (wave * 0.85f);

            float thickA = MathF.Max(2f, SnapEven((orbiting ? 4f : 6f) * frac));
            Color colA = invertHues
                ? (i < 2 ? TsCyanMid : TsLapisMid)
                : (i < 2 ? TsWarpMid : TsWarpDeep);
            PlotSteppedBar(pts[i] + offA, pts[i + 1] + offA, thickA, 0f, colA * (wakeAlpha * 0.90f));

            if (!reduced || i < 3)
            {
                Color colB = invertHues
                    ? (i == 0 ? warpHot : TsWarpMid)
                    : (i == 0 ? cyanHot : TsCyanMid);
                PlotSteppedBar(pts[i] + offB, pts[i + 1] + offB, 2f, 0f, colB * (wakeAlpha * frac));
            }
        }

        // Detached gold & magenta arcane ember pips flaking off the tail
        if (!reduced && count >= 3)
        {
            int idx = Math.Min(count - 1, 2 + ((age / 3 + slot) % 3));
            Vector2 ePos = pts[idx] + outDir * (HashSigned(p.identity * 19 + idx * 7) * 6f);
            Box(ePos.X, ePos.Y, 6f, 6f, InkPlum * (0.68f * wakeAlpha));
            Box(ePos.X, ePos.Y, 2f, 2f, ((idx + slot) & 1) == 0 ? goldHot * wakeAlpha : warpHot * wakeAlpha);
        }
    }

    // =========================================================================
    // BLADE 2: Space Wolves — Bounding Fenrisian Frost-Wolf Fangs
    //   Sculpted icy wolf-head snout, swept frost-slate ears, glowing amber rune
    //   eye, dynamic snapping glacier twin-fangs, and icy frost-shard wake.
    // =========================================================================
    private static void DrawSpaceWolvesFrostFang(Projectile p, int rank, int slot, bool reduced, float flash)
    {
        float fade = p.timeLeft < 12 ? MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        Vector2 center = p.Center;
        Vector2 dir = p.velocity.LengthSquared() > 0.01f
            ? Vector2.Normalize(p.velocity)
            : p.rotation.ToRotationVector2();
        // Keep wolf brow oriented "upward" relative to horizontal flight direction
        Vector2 up = dir.X >= 0f ? new Vector2(dir.Y, -dir.X) : new Vector2(-dir.Y, dir.X);

        float scale = rank >= 3 ? 1.08f : 1.0f;
        float energyAlpha = fade * (0.72f + 0.28f * flash);
        Color iceHot = reduced ? Color.Lerp(SwIceMid, SwIceHot, 0.48f) : SwIceHot;

        // Jaw opens wider when leaping upward, snaps fierce & tight when diving into prey
        float gape = p.velocity.Y < -1.2f ? 1.24f : (p.velocity.Y > 1.8f ? 0.84f : 1.02f);

        // 1. Stepped frost-mane & crystal wake from oldPos
        DrawFrostFangWake(p, dir, up, slot, energyAlpha, reduced, iceHot);

        // 2. Sculpted Fenrisian Wolf-Fang Geometry
        Vector2 skullBack = center - dir * (11f * scale) + up * (2f * scale);
        Vector2 earUpperTip = center - dir * (17f * scale) + up * (12f * scale);
        Vector2 earLowerTip = center - dir * (16f * scale) - up * (7f * scale);
        Vector2 browMid = center + dir * (1f * scale) + up * (6.5f * scale * gape);
        Vector2 upperSnout = center + dir * (12f * scale) + up * (4.5f * scale * gape);
        Vector2 upperFangTip = center + dir * (18f * scale) - up * (2.5f * scale);

        Vector2 lowerJawBase = center - dir * (6f * scale) - up * (4.5f * scale * gape);
        Vector2 lowerJawFront = center + dir * (9f * scale) - up * (6.5f * scale * gape);
        Vector2 lowerFangTip = center + dir * (15f * scale) + up * (0.5f * scale);

        Vector2 eyePos = center - dir * (1f * scale) + up * (3.5f * scale);

        // Unified 4-pass painter's order
        for (int pass = 0; pass < 4; pass++)
        {
            if (pass == 0)
            {
                // Pass 0: Heavy dark frost-navy ink outline
                PlotSteppedBar(earUpperTip, skullBack, 4f, 2f, InkNavy * fade);
                PlotSteppedBar(earLowerTip, lowerJawBase, 4f, 2f, InkNavy * fade);
                PlotSteppedBar(skullBack, browMid, 8f, 2f, InkNavy * fade);
                PlotSteppedBar(browMid, upperSnout, 6f, 2f, InkNavy * fade);
                PlotSteppedBar(upperSnout, upperFangTip, 4f, 2f, InkNavy * fade);
                PlotSteppedBar(lowerJawBase, lowerJawFront, 6f, 2f, InkNavy * fade);
                PlotSteppedBar(lowerJawFront, lowerFangTip, 4f, 2f, InkNavy * fade);
            }
            else if (pass == 1)
            {
                // Pass 1: Fenrisian slate-blue wolf brow & swept frost-mane ears
                PlotSteppedBar(earUpperTip, skullBack, 4f, 0f, SwSlateDark * fade);
                PlotSteppedBar(earLowerTip, lowerJawBase, 4f, 0f, SwSlateDark * fade);
                PlotSteppedBar(skullBack, browMid, 8f, 0f, SwSlateDark * fade);
                PlotSteppedBar(skullBack + up * 2f, browMid + up * 1f, 4f, 0f, SwSlateMid * fade);
                PlotSteppedBar(lowerJawBase, lowerJawFront, 6f, 0f, SwIceDeep * fade);
            }
            else if (pass == 2)
            {
                // Pass 2: Glacier-ice snout & interlocking fangs
                PlotSteppedBar(browMid, upperSnout, 6f, 0f, SwIceDeep * fade);
                PlotSteppedBar(browMid + up * 1.5f, upperSnout + up * 1f, 4f, 0f, SwIceMid * energyAlpha);
                PlotSteppedBar(upperSnout, upperFangTip, 4f, 0f, SwIceMid * energyAlpha);
                PlotSteppedBar(lowerJawBase + up * 1f, lowerJawFront + up * 1f, 4f, 0f, SwIceMid * energyAlpha);
                PlotSteppedBar(lowerJawFront, lowerFangTip, 4f, 0f, SwIceMid * energyAlpha);
            }
            else
            {
                // Pass 3: Razor snow-white fang tips, molar teeth & fierce Fenrisian amber wolf eye
                PlotSteppedBar(upperSnout, upperFangTip, 2f, 0f, iceHot * energyAlpha);
                PlotSteppedBar(lowerJawFront, lowerFangTip, 2f, 0f, iceHot * energyAlpha);
                Box(upperFangTip.X, upperFangTip.Y, 2f, 2f, iceHot * fade);
                Box(lowerFangTip.X, lowerFangTip.Y, 2f, 2f, iceHot * fade);

                // Small inner frost molar glint
                Vector2 molar = Vector2.Lerp(browMid, upperSnout, 0.5f) - up * 3f;
                Box(molar.X, molar.Y, 2f, 2f, iceHot * energyAlpha);

                // Glowing Norse-gold wolf eye set in dark brow
                Box(eyePos.X, eyePos.Y, 4f, 4f, InkNavy * fade);
                Box(eyePos.X, eyePos.Y, 2f, 2f, SwAmberEye * fade);
            }
        }
    }

    private static void DrawFrostFangWake(
        Projectile p,
        Vector2 dir,
        Vector2 up,
        int slot,
        float energyAlpha,
        bool reduced,
        Color iceHot)
    {
        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : 7);
        Span<Vector2> pts = stackalloc Vector2[8];
        int count = 0;
        pts[count++] = p.Center - dir * 10f;

        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            pts[count++] = p.oldPos[i] + p.Size * 0.5f;
        }
        if (count < 2) return;

        int age = (int)p.localAI[0];

        // Stepped ragged frost-mane wake
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            if (i >= count - 2 && (i & 1) == 1) continue;
            float w = MathF.Max(2f, SnapEven(6f * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 2f, InkNavy * (0.68f * energyAlpha * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 0f, (i < 2 ? SwIceMid : SwIceDeep) * (energyAlpha * 0.85f * frac));
            if (i < 3)
                PlotSteppedBar(pts[i] + up * 1f, pts[i + 1] + up * 1f, 2f, 0f, iceHot * (energyAlpha * frac));
        }

        // Detached tumbling 2x2 glacier crystal splinters
        if (!reduced)
        {
            for (int k = 0; k < 2; k++)
            {
                int idx = Math.Min(count - 1, 1 + ((k * 2 + age / 3 + slot) % Math.Max(1, count - 1)));
                float lat = HashSigned(p.identity * 23 + k * 31 + idx * 5) * 9f;
                Vector2 shard = pts[idx] + up * lat;
                Box(shard.X, shard.Y, 6f, 6f, InkNavy * (0.65f * energyAlpha));
                Box(shard.X, shard.Y, 2f, 2f, k == 0 ? iceHot * energyAlpha : SwIceMid * energyAlpha);
            }
        }
    }

    // =========================================================================
    // BLADE 3: Iron Warriors — Hazard-Striped Siege Mortar Shells
    //   Chunky solid 2x2 iron ordnance body, pointed ogive warhead + contact fuze,
    //   true diagonal black-and-yellow hazard stripes, flared stabilizer fins,
    //   compact rocket exhaust & blocky dark-outlined mortar smoke puffs.
    // =========================================================================
    private static void DrawIronWarriorsMortarShell(Projectile p, int rank, int slot, bool reduced, float flash)
    {
        Vector2 center = p.Center;
        Vector2 dir = p.velocity.LengthSquared() > 0.01f
            ? Vector2.Normalize(p.velocity)
            : p.rotation.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        // Keep lighting highlight on the upper flank relative to screen Y
        Vector2 litSide = perp.Y <= 0f ? perp : -perp;

        int age = (int)p.localAI[0];
        float scale = rank >= 3 ? 1.06f : 1.0f;
        Color fireHot = reduced ? Color.Lerp(IwFireMid, IwFireHot, 0.45f) : IwFireHot;

        // 1. Blocky dark-outlined mortar smoke plume along parabolic oldPos (replaces blurry laser trail!)
        DrawMortarSmokeTrail(p, dir, litSide, slot, reduced, flash);

        // 2. Mortar Shell Geometry along flight axis
        Vector2 nozzle = center - dir * (13.5f * scale);
        Vector2 tailBand = center - dir * (8.5f * scale);
        Vector2 midBack = center - dir * (7f * scale);
        Vector2 midFront = center + dir * (6.5f * scale);
        Vector2 noseMid = center + dir * (11.5f * scale);
        Vector2 fuzeTip = center + dir * (15.5f * scale);

        Vector2 finTop = nozzle + litSide * (8.5f * scale);
        Vector2 finBot = nozzle - litSide * (8.5f * scale);
        Vector2 finRootTop = tailBand + litSide * (4f * scale);
        Vector2 finRootBot = tailBand - litSide * (4f * scale);

        // Compact fiery mortar propellant exhaust jet behind nozzle
        float flameLen = (7f + ((age + slot * 2) % 3) * 2.5f) * (reduced ? 0.78f : 1f);
        Vector2 flameTip = nozzle - dir * flameLen;
        PlotSteppedBar(nozzle - dir * 1f, flameTip, 6f, 2f, InkBlack * 0.85f);
        PlotSteppedBar(nozzle - dir * 1f, flameTip, 6f, 0f, IwFireDark * (0.80f + 0.20f * flash));
        PlotSteppedBar(nozzle - dir * 1f, Vector2.Lerp(nozzle, flameTip, 0.68f), 4f, 0f, IwFireMid);
        Box(nozzle.X - dir.X * 2f, nozzle.Y - dir.Y * 2f, 2f, 2f, fireHot);

        // Unified painter's order for the solid shell casing
        // Pass 0: Heavy dark iron ink outline around fins, cylindrical body & ogive nosecone
        PlotSteppedBar(finRootTop, finTop, 4f, 2f, InkBlack);
        PlotSteppedBar(finRootBot, finBot, 4f, 2f, InkBlack);
        PlotSteppedBar(nozzle, midBack, 8f, 2f, InkBlack);
        PlotSteppedBar(midBack, midFront, 12f, 2f, InkBlack);
        PlotSteppedBar(midFront, noseMid, 8f, 2f, InkBlack);
        PlotSteppedBar(noseMid, fuzeTip, 4f, 2f, InkBlack);

        // Pass 1: Cold dark-iron tail fins, stabilizer collar & heavy ogive nosecone
        PlotSteppedBar(finRootTop, finTop, 4f, 0f, SteelDark);
        PlotSteppedBar(finRootBot, finBot, 4f, 0f, SteelDark);
        Box(finTop.X, finTop.Y, 2f, 2f, SteelMid);
        PlotSteppedBar(nozzle, midBack, 8f, 0f, SteelDark);
        PlotSteppedBar(nozzle + litSide * 2f, midBack + litSide * 2f, 2f, 0f, SteelMid);

        // Ogive iron warhead nosecone (3-tier cold steel shading)
        PlotSteppedBar(midFront, noseMid, 8f, 0f, SteelDark);
        PlotSteppedBar(midFront + litSide * 1.5f, noseMid + litSide * 1f, 4f, 0f, SteelMid);
        PlotSteppedBar(midFront + litSide * 2.5f, noseMid + litSide * 1.5f, 2f, 0f, SteelBright);
        PlotSteppedBar(noseMid, fuzeTip, 4f, 0f, SteelMid);

        // Pass 2: Industrial Hazard-Yellow mid-casing (3-tier shaded cylinder)
        PlotSteppedBar(midBack, midFront, 12f, 0f, IwHazardDark);
        PlotSteppedBar(midBack + litSide * 1f, midFront + litSide * 1f, 8f, 0f, IwHazardMid);
        PlotSteppedBar(midBack + litSide * 3.5f, midFront + litSide * 3.5f, 2f, 0f, IwHazardBright);

        // Pass 3: Iconic Iron Warriors Diagonal Black Hazard Stripes across the yellow mid-casing!
        for (int s = 0; s < 3; s++)
        {
            float uCenter = (-4.2f + s * 4.2f) * scale;
            Vector2 sA = center + dir * (uCenter - 2.1f * scale) - litSide * (4.2f * scale);
            Vector2 sB = center + dir * (uCenter + 2.1f * scale) + litSide * (4.2f * scale);
            PlotSteppedBar(sA, sB, 2f, 0f, IwSoot);
        }

        // Riveted steel band separators framing the hazard-stripe jacket
        PlotSteppedBar(midBack - litSide * 4.5f, midBack + litSide * 4.5f, 2f, 0f, SteelDark);
        PlotSteppedBar(midFront - litSide * 4.5f, midFront + litSide * 4.5f, 2f, 0f, SteelMid);

        // Pass 4: Armed red-orange contact fuze tip (pulses brighter on downward impact plunge)
        bool armedPulse = p.velocity.Y > 0.5f || ((age / 3 + slot) & 1) == 0;
        Box(fuzeTip.X, fuzeTip.Y, 4f, 4f, IwFireDark);
        Box(fuzeTip.X, fuzeTip.Y, 2f, 2f, armedPulse ? fireHot : IwFireMid);
    }

    private static void DrawMortarSmokeTrail(
        Projectile p,
        Vector2 dir,
        Vector2 litSide,
        int slot,
        bool reduced,
        float flash)
    {
        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : 7);
        int age = (int)p.localAI[0];
        int step = reduced ? 2 : 1;

        for (int i = maxHist - 1; i >= 0; i -= step)
        {
            if (p.oldPos[i] == Vector2.Zero) continue;
            float frac = 1f - i / (float)maxHist;
            Vector2 pos = p.oldPos[i] + p.Size * 0.5f - dir * 8f;
            // Subtle deterministic smoke drift upward
            float drift = HashSigned(p.identity * 31 + i * 17 + slot * 7) * 3.5f;
            pos += litSide * drift - new Vector2(0f, i * 0.9f);

            float alpha = (0.36f + 0.44f * frac);
            float sz = i <= 1 ? 6f : (i <= 3 ? 8f : 6f);

            Box(pos.X, pos.Y, sz + 4f, sz + 4f, InkBlack * (alpha * 0.72f));
            Box(pos.X, pos.Y, sz, sz, (i <= 2 ? IwSmokeDark : IwSmokeMid) * alpha);
            if (i <= 1)
            {
                // Hot ember spark inside freshest exhaust puff
                Box(pos.X, pos.Y, 2f, 2f, IwFireMid * (alpha * (0.68f + 0.32f * flash)));
            }
            else if (i <= 3 && ((age / 2 + i) & 1) == 0)
            {
                Box(pos.X + litSide.X * 1.5f, pos.Y + litSide.Y * 1.5f, 2f, 2f, IwSmokeMid * (alpha * 0.9f));
            }
        }
    }

    // =========================================================================
    // LANCE INSTANT 1: Dark Angels — Calibanite Plasma Annihilator Beam
    //   Exact hitbox width 26px during active damage (age <= 3), bone-ivory
    //   containment emitter clamps at origin, periodic magnetic choke-rings
    //   along beam length, and stepped plasma splash at beamEnd.
    // =========================================================================
    private static void DrawDarkAngelsPlasmaBeam(
        Projectile p, int rank, Vector2 dir, Vector2 beamEnd, bool reduced, float flash)
    {
        int age = Math.Max(1, (int)p.localAI[0]);
        float alpha = MathHelper.Clamp(p.timeLeft / 14f, 0f, 1f);
        if (alpha <= 0.04f) return;

        Vector2 start = p.Center;
        Vector2 delta = beamEnd - start;
        float len = delta.Length();
        if (len < 4f) return;

        Vector2 perp = new(-dir.Y, dir.X);
        bool peak = age <= 3;
        float bodyW = peak ? (rank >= 3 ? 24f : 22f) : SnapEven(MathHelper.Lerp(6f, 20f, alpha));
        float midW = MathF.Max(4f, SnapEven(bodyW * 0.62f));
        float coreW = MathF.Max(2f, SnapEven(bodyW * 0.30f));
        float energyAlpha = alpha * (0.70f + 0.30f * flash);
        Color plasmaHot = reduced ? Color.Lerp(DaPlasmaMid, DaPlasmaHot, 0.42f) : DaPlasmaHot;

        // 1. Segmented Plasma Annihilator Column (strict 2x2 stair-stepped runs!)
        PlotSteppedSpan(start, beamEnd, bodyW, 2f, InkPine * (alpha * 0.94f), 80);
        PlotSteppedSpan(start, beamEnd, bodyW, 0f, DaPlasmaDeep * alpha, 80);
        PlotSteppedSpan(start, beamEnd, midW, 0f, DaPlasmaMid * energyAlpha, 80);
        PlotSteppedSpan(start, beamEnd, coreW, 0f, plasmaHot * energyAlpha, 80);

        // 2. Periodic Magnetic Plasma Containment Choke-Rings along the beam
        float spacing = reduced ? 96f : 72f;
        float scroll = (age * 6f) % spacing;
        int maxNodes = Math.Min(10, (int)(len / spacing));
        float ribHalf = bodyW * 0.5f + 5f;

        for (int i = 0; i < maxNodes; i++)
        {
            float d = 32f + i * spacing + scroll * 0.5f;
            if (d >= len - 24f) break;
            Vector2 node = start + dir * d;
            Vector2 rA = node - perp * ribHalf;
            Vector2 rB = node + perp * ribHalf;

            PlotSteppedBar(rA, rB, 4f, 2f, InkPine * (alpha * 0.85f));
            PlotSteppedBar(rA, rB, 4f, 0f, DaBoneDark * alpha);
            PlotSteppedBar(rA, rB, 2f, 0f, DaBoneMid * alpha);
            Box(node.X, node.Y, 4f, 4f, plasmaHot * energyAlpha);
        }

        // 3. Calibanite Bone-Ivory Emitter Focus Clamps at Muzzle Origin
        float clampSpan = bodyW * 0.5f + 8f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 tip = start + dir * 18f + perp * (side * (clampSpan - 4f));
            Vector2 elbow = start + dir * 6f + perp * (side * clampSpan);
            Vector2 root = start - dir * 6f + perp * (side * (clampSpan - 6f));
            PlotSteppedBar(root, elbow, 4f, 2f, InkPine * alpha);
            PlotSteppedBar(elbow, tip, 4f, 2f, InkPine * alpha);
            PlotSteppedBar(root, elbow, 4f, 0f, DaBoneDark * alpha);
            PlotSteppedBar(elbow, tip, 2f, 0f, DaBoneMid * alpha);
        }
        Box(start.X + dir.X * 4f, start.Y + dir.Y * 4f, SnapEven(bodyW * 0.65f), SnapEven(bodyW * 0.65f), plasmaHot * energyAlpha);

        // 4. Compact Stepped Plasma Impact Crown at beamEnd
        float splashLen = MathHelper.Lerp(10f, 24f, alpha);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 sTip = beamEnd - dir * (splashLen * 0.55f) + perp * (side * splashLen);
            PlotSteppedBar(beamEnd, sTip, 4f, 2f, InkPine * alpha);
            PlotSteppedBar(beamEnd, sTip, 4f, 0f, DaPlasmaMid * energyAlpha);
            Box(sTip.X, sTip.Y, 2f, 2f, plasmaHot * energyAlpha);
        }
        Box(beamEnd.X, beamEnd.Y, SnapEven(bodyW * 0.7f), SnapEven(bodyW * 0.7f), plasmaHot * energyAlpha);
    }

    // =========================================================================
    // LANCE INSTANT 2: White Scars — Chogoris Stormseer Forked Sky-Lightning
    //   Dark-outlined jagged electric trunk matching 28px strike corridor,
    //   3-4 asymmetric stepped lightning forks, crimson-white wind-scar impact.
    // =========================================================================
    private static void DrawWhiteScarsLightning(
        Projectile p, int rank, Vector2 dir, Vector2 beamEnd, bool reduced, float flash)
    {
        int age = Math.Max(1, (int)p.localAI[0]);
        float alpha = MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f);
        if (alpha <= 0.04f) return;

        Vector2 start = p.Center;
        float len = Vector2.Distance(start, beamEnd);
        if (len < 8f) return;

        Vector2 perp = new(-dir.Y, dir.X);
        int qTick = age / 2; // quantized every 2 ticks: crisp lightning crackle without 60Hz flicker
        int seed = p.identity * 83 + qTick * 19 + 7;
        bool peak = age <= 3;

        float trunkW = peak ? (rank >= 3 ? 12f : 10f) : SnapEven(MathHelper.Lerp(4f, 10f, alpha));
        float energyAlpha = alpha * (0.72f + 0.28f * flash);
        Color boltHot = reduced ? Color.Lerp(WsBoltMid, WsBoltHot, 0.45f) : WsBoltHot;

        const int segs = 8;
        Span<Vector2> knots = stackalloc Vector2[segs + 1];
        knots[0] = start;
        knots[segs] = beamEnd;

        float jagAmp = peak ? 18f : 13f;
        for (int i = 1; i < segs; i++)
        {
            float frac = i / (float)segs;
            float env = MathF.Sin(frac * MathHelper.Pi);
            float zig = ((i & 1) == 0 ? 1f : -1f) * (0.55f + 0.45f * Hash01(seed + i * 29));
            knots[i] = Vector2.Lerp(start, beamEnd, frac) + perp * (zig * jagAmp * env);
        }

        // Precompute 3-4 stepped downward tributary lightning forks
        int forkCount = reduced ? 2 : 4;
        Span<Vector2> forkRoot = stackalloc Vector2[4];
        Span<Vector2> forkMid = stackalloc Vector2[4];
        Span<Vector2> forkTip = stackalloc Vector2[4];
        for (int f = 0; f < forkCount; f++)
        {
            int kIdx = 1 + ((f * 2 + (p.identity & 1)) % (segs - 2));
            float fSide = ((f & 1) == 0 ? 1f : -1f);
            float fLen = (26f + Hash01(seed + f * 41) * 24f) * MathHelper.Lerp(0.65f, 1f, alpha);
            forkRoot[f] = knots[kIdx];
            forkMid[f] = knots[kIdx] + dir * (fLen * 0.48f) + perp * (fSide * fLen * 0.56f);
            forkTip[f] = forkMid[f] + dir * (fLen * 0.55f) + perp * (fSide * fLen * 0.34f);
        }

        // Unified 3-pass painter's order across trunk + forks
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 0; i < segs; i++)
            {
                if (pass == 0)
                    PlotSteppedSpan(knots[i], knots[i + 1], trunkW, 2f, InkNavy * (alpha * 0.92f), 28);
                else if (pass == 1)
                {
                    PlotSteppedSpan(knots[i], knots[i + 1], trunkW, 0f, WsBoltDeep * alpha, 28);
                    PlotSteppedSpan(knots[i], knots[i + 1], MathF.Max(4f, trunkW - 4f), 0f, WsBoltMid * energyAlpha, 28);
                }
                else
                    PlotSteppedSpan(knots[i], knots[i + 1], MathF.Max(2f, trunkW * 0.35f), 0f, boltHot * energyAlpha, 28);
            }

            for (int f = 0; f < forkCount; f++)
            {
                if (pass == 0)
                {
                    PlotSteppedBar(forkRoot[f], forkMid[f], 4f, 2f, InkNavy * (alpha * 0.85f));
                    PlotSteppedBar(forkMid[f], forkTip[f], 2f, 2f, InkNavy * (alpha * 0.78f));
                }
                else if (pass == 1)
                {
                    PlotSteppedBar(forkRoot[f], forkMid[f], 4f, 0f, WsBoltMid * energyAlpha);
                    PlotSteppedBar(forkMid[f], forkTip[f], 2f, 0f, WsBoltMid * (energyAlpha * 0.85f));
                }
                else
                {
                    PlotSteppedBar(forkRoot[f], forkMid[f], 2f, 0f, boltHot * energyAlpha);
                    Box(forkTip[f].X, forkTip[f].Y, 2f, 2f, boltHot * energyAlpha);
                }
            }
        }

        // Chogoris Crimson & Ivory Storm-Chevron Signature at Ground Strike (distinguishes from Night Lords!)
        float scarSpan = MathHelper.Lerp(12f, 24f, alpha);
        Vector2 scarL = beamEnd - perp * scarSpan - dir * 6f;
        Vector2 scarR = beamEnd + perp * scarSpan - dir * 6f;
        Vector2 scarTip = beamEnd + dir * 4f;
        PlotSteppedBar(scarL, scarTip, 4f, 2f, InkCrimson * alpha);
        PlotSteppedBar(scarR, scarTip, 4f, 2f, InkCrimson * alpha);
        PlotSteppedBar(scarL, scarTip, 4f, 0f, WsCrimson * alpha);
        PlotSteppedBar(scarR, scarTip, 4f, 0f, WsCrimson * alpha);
        PlotSteppedBar(Vector2.Lerp(scarL, scarTip, 0.45f), scarTip, 2f, 0f, WsIvory * alpha);
        PlotSteppedBar(Vector2.Lerp(scarR, scarTip, 0.45f), scarTip, 2f, 0f, WsIvory * alpha);
        Box(beamEnd.X, beamEnd.Y, 6f, 6f, boltHot * energyAlpha);
    }

    // =========================================================================
    // LANCE INSTANT 3: Night Lords — Nostraman Midnight-Crimson Terror Lightning
    //   Distinct from White Scars: pitch-midnight outlined cobalt arc braided
    //   with a jagged flayed-crimson terror vein + bat-fang bite forks at nodes.
    // =========================================================================
    private static void DrawNightLordsChainLightning(
        Projectile p, int rank, Vector2 dir, Vector2 beamEnd, bool reduced, float flash)
    {
        int age = Math.Max(1, (int)p.localAI[0]);
        float alpha = MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f);
        if (alpha <= 0.04f) return;

        Vector2 start = p.Center;
        float len = Vector2.Distance(start, beamEnd);
        if (len < 6f) return;

        Vector2 perp = new(-dir.Y, dir.X);
        int qTick = age / 2;
        int seed = p.identity * 97 + qTick * 23 + 13;
        bool peak = age <= 3;

        float boltW = peak ? 8f : SnapEven(MathHelper.Lerp(4f, 6f, alpha));
        float energyAlpha = alpha * (0.72f + 0.28f * flash);
        Color boltHot = reduced ? Color.Lerp(NlBoltMid, NlBoltHot, 0.42f) : NlBoltHot;

        const int segs = 7;
        Span<Vector2> mainPts = stackalloc Vector2[segs + 1];
        Span<Vector2> veinPts = stackalloc Vector2[segs + 1];
        mainPts[0] = start;
        mainPts[segs] = beamEnd;
        veinPts[0] = start;
        veinPts[segs] = beamEnd;

        float amp = MathF.Min(16f, len * 0.12f + 6f);
        for (int i = 1; i < segs; i++)
        {
            float frac = i / (float)segs;
            float env = MathF.Sin(frac * MathHelper.Pi);
            float zMain = ((i & 1) == 0 ? 1f : -1f) * (0.5f + 0.5f * Hash01(seed + i * 17));
            float zVein = -zMain * (0.65f + 0.35f * Hash01(seed + i * 37));
            Vector2 baseP = Vector2.Lerp(start, beamEnd, frac);
            mainPts[i] = baseP + perp * (zMain * amp * env);
            veinPts[i] = baseP + perp * (zVein * (amp * 0.85f) * env);
        }

        // Pass 0: Pitch-midnight dark outline for both main cobalt bolt and sinister crimson vein
        for (int i = 0; i < segs; i++)
        {
            PlotSteppedSpan(mainPts[i], mainPts[i + 1], boltW, 2f, InkNavy * (alpha * 0.94f), 24);
            if (!reduced || (i & 1) == 0)
                PlotSteppedSpan(veinPts[i], veinPts[i + 1], 4f, 2f, InkCrimson * (alpha * 0.84f), 20);
        }

        // Pass 1: Deep Nostraman cobalt mantle + flayed-crimson terror vein
        for (int i = 0; i < segs; i++)
        {
            PlotSteppedSpan(mainPts[i], mainPts[i + 1], boltW, 0f, NlBoltDeep * alpha, 24);
            PlotSteppedSpan(mainPts[i], mainPts[i + 1], MathF.Max(2f, boltW - 4f), 0f, NlBoltMid * energyAlpha, 24);
            if (!reduced || (i & 1) == 0)
            {
                PlotSteppedSpan(veinPts[i], veinPts[i + 1], 4f, 0f, NlTerrorDark * alpha, 20);
                PlotSteppedSpan(veinPts[i], veinPts[i + 1], 2f, 0f, NlTerrorMid * energyAlpha, 20);
            }
        }

        // Pass 2: Sharp pale-blue lightning filament & barbed micro-forks
        for (int i = 0; i < segs; i++)
        {
            PlotSteppedSpan(mainPts[i], mainPts[i + 1], 2f, 0f, boltHot * energyAlpha, 24);
            if (!reduced && (i == 2 || i == 4))
            {
                float sgn = i == 2 ? 1f : -1f;
                Vector2 barb = mainPts[i] + perp * (sgn * 14f) + dir * 8f;
                PlotSteppedBar(mainPts[i], barb, 2f, 2f, InkNavy * (alpha * 0.8f));
                PlotSteppedBar(mainPts[i], barb, 2f, 0f, NlBoltMid * energyAlpha);
            }
        }

        // Twin swept Nostraman bat-fang bite prongs clamping onto beamEnd
        float fangLen = MathHelper.Lerp(8f, 16f, alpha);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 fTip = beamEnd - dir * (fangLen * 0.45f) + perp * (side * fangLen);
            PlotSteppedBar(beamEnd, fTip, 4f, 2f, InkCrimson * alpha);
            PlotSteppedBar(beamEnd, fTip, 4f, 0f, NlTerrorDark * alpha);
            PlotSteppedBar(beamEnd, fTip, 2f, 0f, NlTerrorMid * energyAlpha);
        }
        Box(beamEnd.X, beamEnd.Y, 4f, 4f, boltHot * energyAlpha);
    }

    // =========================================================================
    // LANCE INSTANT 4: Raven Guard — Corax Triple-Talon Shadow-Claw Corridor
    //   3 parallel/tapered razor claw-rend gouges spanning exact 34px corridor,
    //   pitch-black shadow body, Corax silver blade tracks, violet lightning
    //   cross-sparks, and crisp 2x2 black raven-feather shards.
    // =========================================================================
    private static void DrawRavenGuardClawCorridor(
        Projectile p, int rank, Vector2 dir, Vector2 beamEnd, bool reduced, float flash)
    {
        int age = Math.Max(1, (int)p.localAI[0]);
        float alpha = MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f);
        if (alpha <= 0.04f) return;

        Vector2 start = p.Center;
        float len = Vector2.Distance(start, beamEnd);
        if (len < 12f) return;

        Vector2 perp = new(-dir.Y, dir.X);
        bool peak = age <= 3;
        float energyAlpha = alpha * (0.72f + 0.28f * flash);
        Color silverHot = reduced ? SteelBright : SteelHot;

        // 3 staggered lightning-claw slash tracks spanning exact ~34px corridor (-13px, 0px, +13px)
        float spreadScale = rank >= 3 ? 1.08f : 1.0f;
        for (int claw = -1; claw <= 1; claw++)
        {
            bool centerClaw = claw == 0;
            float lat = claw * 13f * spreadScale;
            // Stagger start/end slightly like a three-bladed lightning-claw gauntlet rake
            float startTrim = centerClaw ? 0f : 12f;
            float endTrim = centerClaw ? 0f : 10f;
            if (startTrim + endTrim >= len - 8f)
            {
                startTrim = 0f;
                endTrim = 0f;
            }

            Vector2 cStart = start + dir * startTrim + perp * (lat * 0.72f);
            Vector2 cMid = Vector2.Lerp(start, beamEnd, 0.56f) + perp * (lat * 1.05f);
            Vector2 cEnd = beamEnd - dir * endTrim + perp * (lat * 0.55f);

            float shadowW = centerClaw ? (peak ? 8f : 6f) : (peak ? 6f : 4f);
            float silverW = centerClaw ? 4f : 2f;

            // Heavy pitch-black raven shadow rend
            PlotSteppedSpan(cStart, cMid, shadowW, 2f, InkBlack * (alpha * 0.94f), 40);
            PlotSteppedSpan(cMid, cEnd, MathF.Max(4f, shadowW - 2f), 2f, InkBlack * (alpha * 0.90f), 40);
            PlotSteppedSpan(cStart, cMid, shadowW, 0f, RgShadow * alpha, 40);
            PlotSteppedSpan(cMid, cEnd, MathF.Max(4f, shadowW - 2f), 0f, RgShadow * alpha, 40);

            // Shadow-violet lightning edge undertone
            PlotSteppedSpan(cStart, cMid, silverW, 0f, RgVioletMid * (energyAlpha * 0.85f), 40);

            // Razor Corax-silver talon track along the cutting core
            Vector2 razorA = Vector2.Lerp(cStart, cMid, 0.14f);
            Vector2 razorB = Vector2.Lerp(cMid, cEnd, 0.92f);
            PlotSteppedSpan(razorA, cMid, silverW, 0f, SteelBright * alpha, 36);
            PlotSteppedSpan(cMid, razorB, 2f, 0f, silverHot * alpha, 36);

            // Sharp claw-tip hook point at exit
            Vector2 hookTip = cEnd + dir * 8f - perp * (claw * 3f);
            PlotSteppedBar(cEnd, hookTip, 2f, 2f, InkBlack * alpha);
            PlotSteppedBar(cEnd, hookTip, 2f, 0f, silverHot * alpha);
        }

        // Cross-corridor shadow-violet lightning spark ribs tying the 3 talons together
        int ribCount = reduced ? 2 : Math.Clamp((int)(len / 74f), 2, 5);
        for (int r = 0; r < ribCount; r++)
        {
            float frac = (r + 0.5f) / ribCount;
            Vector2 node = Vector2.Lerp(start, beamEnd, frac);
            float jag = HashSigned(p.identity * 47 + r * 19 + (age / 2) * 7) * 6f;
            Vector2 rA = node - perp * (14f * spreadScale) + dir * jag;
            Vector2 rB = node + perp * (14f * spreadScale) - dir * jag;
            PlotSteppedBar(rA, rB, 2f, 0f, RgVioletMid * (energyAlpha * 0.78f));
        }

        // Crisp 2x2 black raven-feather shards peeling off the shadow corridor
        int feathers = reduced ? 2 : 5;
        for (int f = 0; f < feathers; f++)
        {
            int fSeed = p.identity * 59 + f * 31;
            float frac = 0.15f + 0.72f * Hash01(fSeed);
            float sideSign = (f & 1) == 0 ? 1f : -1f;
            float drift = (18f + age * 1.6f + Hash01(fSeed + 9) * 10f) * sideSign;
            Vector2 fPos = Vector2.Lerp(start, beamEnd, frac) + perp * drift;
            Vector2 fTip = fPos - dir * 6f + perp * (sideSign * 4f);

            PlotSteppedBar(fPos, fTip, 2f, 2f, InkBlack * (alpha * 0.90f));
            PlotSteppedBar(fPos, fTip, 2f, 0f, RgShadow * alpha);
            Box(fPos.X, fPos.Y, 2f, 2f, RgVioletDeep * energyAlpha);
        }
    }

    // =========================================================================
    // LANCE INSTANT 5: Blood Ravens — Librarius Forewarning Relic Scry-Beam
    //   Deep crimson-outlined parchment-amber psychic column (26px peak width),
    //   descending chevron ticks, and open-center Prescience Target Lock at beamEnd.
    // =========================================================================
    private static void DrawBloodRavensScryBeam(
        Projectile p, int rank, Vector2 dir, Vector2 beamEnd, bool reduced, float flash)
    {
        int age = Math.Max(1, (int)p.localAI[0]);
        float alpha = MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f);
        if (alpha <= 0.04f) return;

        Vector2 start = p.Center;
        float len = Vector2.Distance(start, beamEnd);
        if (len < 12f) return;

        Vector2 perp = new(-dir.Y, dir.X);
        bool peak = age <= 3;
        float bodyW = peak ? (rank >= 3 ? 22f : 20f) : SnapEven(MathHelper.Lerp(6f, 18f, alpha));
        float energyAlpha = alpha * (0.72f + 0.28f * flash);
        Color amberHot = reduced ? Color.Lerp(BrAmberMid, BrAmberHot, 0.45f) : BrAmberHot;

        // 1. Deep-crimson framed psychic amber column (pops strongly in bright daytime sky!)
        PlotSteppedSpan(start, beamEnd, bodyW, 2f, InkCrimson * (alpha * 0.92f), 60);
        PlotSteppedSpan(start, beamEnd, bodyW, 0f, BrCrimsonDeep * alpha, 60);
        PlotSteppedSpan(start, beamEnd, MathF.Max(4f, bodyW - 6f), 0f, BrCrimsonMid * alpha, 60);
        PlotSteppedSpan(start, beamEnd, MathF.Max(4f, bodyW * 0.48f), 0f, BrAmberMid * energyAlpha, 60);
        PlotSteppedSpan(start, beamEnd, MathF.Max(2f, bodyW * 0.24f), 0f, amberHot * energyAlpha, 60);

        // 2. Descending Librarius Psychic Chevron Brackets sliding down the beam
        int chevrons = reduced ? 3 : 5;
        float scroll = (age * 10f) % 72f;
        float cSpan = bodyW * 0.5f + 7f;
        for (int i = 0; i < chevrons; i++)
        {
            float d = 36f + i * 72f + scroll;
            if (d > len - 34f) continue;
            Vector2 apex = start + dir * (d + 8f);
            Vector2 wingL = start + dir * d - perp * cSpan;
            Vector2 wingR = start + dir * d + perp * cSpan;

            PlotSteppedBar(wingL, apex, 2f, 2f, InkCrimson * (alpha * 0.85f));
            PlotSteppedBar(wingR, apex, 2f, 2f, InkCrimson * (alpha * 0.85f));
            PlotSteppedBar(wingL, apex, 2f, 0f, GoldMid * alpha);
            PlotSteppedBar(wingR, apex, 2f, 0f, GoldMid * alpha);
            Box(apex.X, apex.Y, 2f, 2f, amberHot * energyAlpha);
        }

        // 3. Open-Center Prescience Target-Lock Reticle at beamEnd (enemy stays 100% readable!)
        float lockR = MathHelper.Lerp(28f, 18f, MathF.Min(1f, age / 5f));
        float bracket = 8f;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Vector2 corner = beamEnd + new Vector2(sx * lockR, sy * lockR);
                Vector2 hEnd = corner + new Vector2(-sx * bracket, 0f);
                Vector2 vEnd = corner + new Vector2(0f, -sy * bracket);

                PlotSteppedBar(hEnd, corner, 4f, 2f, InkCrimson * alpha);
                PlotSteppedBar(vEnd, corner, 4f, 2f, InkCrimson * alpha);
                PlotSteppedBar(hEnd, corner, 4f, 0f, BrCrimsonMid * alpha);
                PlotSteppedBar(vEnd, corner, 4f, 0f, BrCrimsonMid * alpha);
                PlotSteppedBar(hEnd, corner, 2f, 0f, GoldBright * alpha);
                PlotSteppedBar(vEnd, corner, 2f, 0f, GoldBright * alpha);
            }
        }
    }

    // =========================================================================
    // LANCE INSTANT 6: Alpha Legion — Hydra Silenced Ghost-Rail Snipe
    //   Surgical deep-teal outlined mint-silver sniper trace, baffled silencer
    //   muzzle vents, tactical range-chevron markers, and crisp cross-pin hit.
    // =========================================================================
    private static void DrawAlphaLegionSnipeRail(
        Projectile p, int rank, Vector2 dir, Vector2 beamEnd, bool reduced, float flash)
    {
        int age = Math.Max(1, (int)p.localAI[0]);
        float alpha = MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f);
        if (alpha <= 0.04f) return;

        Vector2 start = p.Center;
        float len = Vector2.Distance(start, beamEnd);
        if (len < 8f) return;

        Vector2 perp = new(-dir.Y, dir.X);
        bool peak = age <= 3;
        float bodyW = peak ? (rank >= 3 ? 10f : 8f) : SnapEven(MathHelper.Lerp(2f, 6f, alpha));
        float energyAlpha = alpha * (0.72f + 0.28f * flash);
        Color mintHot = reduced ? Color.Lerp(AlMintMid, AlMintHot, 0.45f) : AlMintHot;

        // 1. Sleek dark-teal outlined hyper-velocity rail trace
        PlotSteppedSpan(start, beamEnd, bodyW, 2f, InkTeal * (alpha * 0.92f), 80);
        PlotSteppedSpan(start, beamEnd, bodyW, 0f, AlTealDeep * alpha, 80);
        PlotSteppedSpan(start, beamEnd, MathF.Max(2f, bodyW - 4f), 0f, AlMintMid * energyAlpha, 80);
        if (peak || age <= 7)
            PlotSteppedSpan(start, beamEnd, 2f, 0f, mintHot * energyAlpha, 80);

        // 2. Baffled Silencer Muzzle Vents at start (sideways suppressed gas slits, NOT loud bloom!)
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 vA = start + dir * 10f + perp * (side * 5f);
            Vector2 vB = start + dir * 4f + perp * (side * 14f);
            PlotSteppedBar(vA, vB, 2f, 2f, InkTeal * (alpha * 0.8f));
            PlotSteppedBar(vA, vB, 2f, 0f, SteelBright * alpha);
        }

        // 3. Stepped Holographic Range Chevrons (>) along the snipe corridor
        float spacing = reduced ? 128f : 92f;
        int marks = Math.Min(6, (int)(len / spacing));
        for (int i = 1; i <= marks; i++)
        {
            float d = i * spacing;
            if (d >= len - 24f) break;
            Vector2 tip = start + dir * (d + 6f);
            Vector2 wL = start + dir * d - perp * 7f;
            Vector2 wR = start + dir * d + perp * 7f;
            PlotSteppedBar(wL, tip, 2f, 0f, SteelBright * (alpha * 0.85f));
            PlotSteppedBar(wR, tip, 2f, 0f, SteelBright * (alpha * 0.85f));
            Box(tip.X, tip.Y, 2f, 2f, mintHot * energyAlpha);
        }

        // 4. Surgical Cross-Pin Impact Marker at beamEnd
        float pin = MathHelper.Lerp(6f, 12f, alpha);
        PlotSteppedBar(beamEnd - perp * pin, beamEnd + perp * pin, 2f, 2f, InkTeal * alpha);
        PlotSteppedBar(beamEnd - dir * pin, beamEnd + dir * (pin * 0.5f), 2f, 2f, InkTeal * alpha);
        PlotSteppedBar(beamEnd - perp * pin, beamEnd + perp * pin, 2f, 0f, mintHot * energyAlpha);
        PlotSteppedBar(beamEnd - dir * pin, beamEnd + dir * (pin * 0.5f), 2f, 0f, AlMintMid * energyAlpha);
    }

    // =========================================================================
    // LANCE TRAVELLING 1: Emperor's Children — Cacophony Crescendo Sonic Fan
    //   Exact hitbox span (±(22 + age*2.2 + variant*10)), forward-bowed stepped
    //   acoustic waveform crest with harmonic spikes scaling with crescendo stage,
    //   gilded trailing echo-wave, and open rear so enemies stay crisp.
    // =========================================================================
    private static void DrawEmperorsChildrenSonicFan(
        Projectile p, int rank, int variant, Vector2 dir, bool reduced, float flash)
    {
        float alpha = MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f);
        if (alpha <= 0.04f) return;

        Vector2 center = p.Center;
        Vector2 perp = new(-dir.Y, dir.X);
        int age = (int)p.localAI[0];

        // Matches DoctrineLanceProj.Colliding exact half-span!
        float halfSpan = 22f + p.localAI[0] * 2.2f + variant * 10f;
        float bowDepth = MathF.Min(26f, halfSpan * 0.34f);
        float energyAlpha = alpha * (0.72f + 0.28f * flash);
        Color pinkHot = reduced ? Color.Lerp(EcMagentaMid, EcMagentaHot, 0.45f) : EcMagentaHot;
        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;

        const int ptsCount = 9;
        Span<Vector2> wave = stackalloc Vector2[ptsCount];
        Span<Vector2> echo = stackalloc Vector2[ptsCount];

        // Harmonic acoustic ripple amplitude grows with crescendo stage (variant 0 -> 1 -> 2)
        float harmonicAmp = (3.5f + variant * 2.2f) * (rank >= 3 ? 1.12f : 1f);
        float phase = age * 0.55f + variant * 1.7f;

        for (int i = 0; i < ptsCount; i++)
        {
            float s = (i / (float)(ptsCount - 1)) * 2f - 1f; // -1 .. +1
            float arcForward = (1f - s * s) * bowDepth;
            float ripple = MathF.Sin(s * MathHelper.Pi * (2f + variant) + phase) * harmonicAmp * (1f - MathF.Abs(s) * 0.35f);
            wave[i] = center + perp * (s * halfSpan) + dir * (arcForward - bowDepth * 0.55f + ripple);
            echo[i] = center + perp * (s * halfSpan * 0.84f) + dir * (arcForward * 0.78f - bowDepth * 0.55f - 11f);
        }

        // 1. Gilded Slaaneshi Trailing Echo-Wave
        for (int i = 0; i < ptsCount - 1; i++)
        {
            float midS = MathF.Abs(((i + 0.5f) / (ptsCount - 1)) * 2f - 1f);
            float eW = midS < 0.55f ? 4f : 2f;
            PlotSteppedBar(echo[i], echo[i + 1], eW, 2f, InkPlum * (alpha * 0.70f));
            PlotSteppedBar(echo[i], echo[i + 1], eW, 0f, GoldShadow * (alpha * 0.85f));
            PlotSteppedBar(echo[i] + dir * 1f, echo[i + 1] + dir * 1f, 2f, 0f, GoldMid * (alpha * 0.90f));
        }

        // 2. Main Stepped Sonic Shock-Crest (3-pass painter's order)
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 0; i < ptsCount - 1; i++)
            {
                float midS = MathF.Abs(((i + 0.5f) / (ptsCount - 1)) * 2f - 1f);
                float w = midS < 0.45f ? (8f + variant * 2f) : (midS < 0.80f ? 6f : 4f);
                w = SnapEven(w);

                if (pass == 0)
                    PlotSteppedBar(wave[i], wave[i + 1], w, 2f, InkPlum * (alpha * 0.94f));
                else if (pass == 1)
                {
                    PlotSteppedBar(wave[i], wave[i + 1], w, 0f, EcPurpleDeep * alpha);
                    PlotSteppedBar(wave[i] + dir * 1f, wave[i + 1] + dir * 1f, MathF.Max(2f, w - 4f), 0f, EcMagentaMid * energyAlpha);
                }
                else if (midS < 0.75f)
                    PlotSteppedBar(wave[i] + dir * 2f, wave[i + 1] + dir * 2f, 2f, 0f, pinkHot * energyAlpha);
            }
        }

        // 3. Forward Acoustic Equalizer Spikes jutting along the sonic wavefront
        int spikeStep = reduced ? 2 : 1;
        for (int i = 1; i < ptsCount - 1; i += spikeStep)
        {
            bool major = (i & 1) == 0;
            float spikeLen = (major ? 9f : 5f) + variant * 2.5f;
            Vector2 sTip = wave[i] + dir * spikeLen;
            PlotSteppedBar(wave[i], sTip, 2f, 2f, InkPlum * (alpha * 0.85f));
            PlotSteppedBar(wave[i], sTip, 2f, 0f, major ? pinkHot * energyAlpha : goldHot * alpha);
        }

        // Detached vibrating acoustic pixels at the wingtips
        if (!reduced)
        {
            Box(wave[0].X - dir.X * 6f, wave[0].Y - dir.Y * 6f, 6f, 6f, InkPlum * (alpha * 0.7f));
            Box(wave[0].X - dir.X * 6f, wave[0].Y - dir.Y * 6f, 2f, 2f, goldHot * alpha);
            Box(wave[ptsCount - 1].X - dir.X * 6f, wave[ptsCount - 1].Y - dir.Y * 6f, 6f, 6f, InkPlum * (alpha * 0.7f));
            Box(wave[ptsCount - 1].X - dir.X * 6f, wave[ptsCount - 1].Y - dir.Y * 6f, 2f, 2f, goldHot * alpha);
        }
    }

    // =========================================================================
    // LANCE TRAVELLING 2: Sons of Horus — Warmaster Armored Speartip Wedge
    //   Exact ±28px wing-to-wing armored sea-green & Warmaster-gold triangular
    //   prow, central Eye-of-Horus vertical slit crest, and swept slipstream wake.
    // =========================================================================
    private static void DrawSonsOfHorusSpeartip(
        Projectile p, int rank, Vector2 dir, bool reduced, float flash)
    {
        float fade = p.timeLeft < 10 ? MathHelper.Clamp(p.timeLeft / 10f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        Vector2 center = p.Center;
        Vector2 perp = new(-dir.Y, dir.X);
        float scale = rank >= 3 ? 1.07f : 1.0f;
        float energyAlpha = fade * (0.72f + 0.28f * flash);
        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;
        Color jadeHot = reduced ? Color.Lerp(SohJadeBright, SohJadeHot, 0.45f) : SohJadeHot;

        // 1. Stepped sea-green & gold slipstream wake along oldPos
        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : 7);
        Span<Vector2> pts = stackalloc Vector2[8];
        int count = 0;
        pts[count++] = center - dir * 14f;
        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            pts[count++] = p.oldPos[i] + p.Size * 0.5f;
        }
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            float w = MathF.Max(2f, SnapEven(10f * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 2f, InkTeal * (0.72f * fade * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 0f, SohTealDark * (0.85f * fade * frac));
            if (i < 3)
                PlotSteppedBar(pts[i], pts[i + 1], 2f, 0f, SohJadeBright * (energyAlpha * frac));

            // Twin wingtip slipstream ribbons on leading 3 history steps
            if (!reduced && i < 3)
            {
                float wSpread = 22f * frac * scale;
                PlotSteppedBar(pts[i] + perp * wSpread, pts[i + 1] + perp * (wSpread * 0.85f), 2f, 0f, GoldMid * (0.70f * fade * frac));
                PlotSteppedBar(pts[i] - perp * wSpread, pts[i + 1] - perp * (wSpread * 0.85f), 2f, 0f, GoldMid * (0.70f * fade * frac));
            }
        }

        // 2. Armored Speartip Wedge Geometry (matches ±28px Colliding width!)
        Vector2 prowTip = center + dir * (28f * scale);
        Vector2 tailCore = center - dir * (16f * scale);
        Vector2 wingL = center - dir * (22f * scale) + perp * (28f * scale);
        Vector2 wingR = center - dir * (22f * scale) - perp * (28f * scale);
        Vector2 midL = Vector2.Lerp(prowTip, wingL, 0.52f);
        Vector2 midR = Vector2.Lerp(prowTip, wingR, 0.52f);
        Vector2 innerL = center - dir * (12f * scale) + perp * (14f * scale);
        Vector2 innerR = center - dir * (12f * scale) - perp * (14f * scale);

        // Pass 0: Heavy dark teal-ink outer silhouette
        PlotSteppedBar(prowTip, wingL, 10f, 2f, InkTeal * fade);
        PlotSteppedBar(prowTip, wingR, 10f, 2f, InkTeal * fade);
        PlotSteppedBar(tailCore, prowTip, 12f, 2f, InkTeal * fade);
        PlotSteppedBar(tailCore, innerL, 6f, 2f, InkTeal * fade);
        PlotSteppedBar(tailCore, innerR, 6f, 2f, InkTeal * fade);

        // Pass 1: Solid Cthonian Sea-Green ceramite armor plating
        PlotSteppedBar(tailCore, innerL, 6f, 0f, SohTealDark * fade);
        PlotSteppedBar(tailCore, innerR, 6f, 0f, SohTealDark * fade);
        PlotSteppedBar(midL, wingL, 8f, 0f, SohTealDark * fade);
        PlotSteppedBar(midR, wingR, 8f, 0f, SohTealDark * fade);
        PlotSteppedBar(prowTip, midL, 10f, 0f, SohTealMid * fade);
        PlotSteppedBar(prowTip, midR, 10f, 0f, SohTealMid * fade);
        PlotSteppedBar(tailCore, prowTip, 10f, 0f, SohTealMid * fade);

        // Inner armored deck chevron fill
        PlotSteppedBar(innerL, center + dir * (10f * scale), 6f, 0f, SohTealMid * fade);
        PlotSteppedBar(innerR, center + dir * (10f * scale), 6f, 0f, SohTealMid * fade);

        // Pass 2: Warmaster Burnished Gold armored leading edges & central keel
        Vector2 leadL = (perp * 0.5f + dir * 0.5f) * 3f;
        Vector2 leadR = (-perp * 0.5f + dir * 0.5f) * 3f;
        PlotSteppedBar(prowTip, wingL + leadL * 0.4f, 4f, 0f, GoldShadow * fade);
        PlotSteppedBar(prowTip, wingR + leadR * 0.4f, 4f, 0f, GoldShadow * fade);
        PlotSteppedBar(prowTip, midL + leadL * 0.5f, 4f, 0f, GoldMid * fade);
        PlotSteppedBar(prowTip, midR + leadR * 0.5f, 4f, 0f, GoldMid * fade);
        PlotSteppedBar(center - dir * (6f * scale), prowTip, 4f, 0f, GoldMid * fade);

        // Pass 3: Luna-Jade plasma cutting edge + Eye-of-Horus emblem on the armored brow!
        PlotSteppedBar(prowTip - dir * (10f * scale), prowTip, 2f, 0f, goldHot * fade);
        Box(prowTip.X, prowTip.Y, 4f, 4f, jadeHot * energyAlpha);
        Box(wingL.X, wingL.Y, 2f, 2f, goldHot * fade);
        Box(wingR.X, wingR.Y, 2f, 2f, goldHot * fade);

        // Eye-of-Horus iconic golden socket with dark slit right at center
        Vector2 eye = center + dir * (2f * scale);
        Box(eye.X, eye.Y, 8f, 8f, InkTeal * fade);
        Box(eye.X, eye.Y, 6f, 6f, GoldBright * fade);
        PlotSteppedBar(eye - perp * 2f, eye + perp * 2f, 2f, 0f, InkBlack * fade);
    }

    // =========================================================================
    // LANCE TRAVELLING 3: Ultramarines — Codex Tactical Volley
    //   variant == 0: Masterwork Macragge Kraken Bolt-Spear with gold laurel fin.
    //   variant >= 1: Disciplined flanking cobalt-and-gold converging gyrojets.
    // =========================================================================
    private static void DrawUltramarinesCodexBolt(
        Projectile p, int rank, int variant, Vector2 dir, bool reduced, float flash)
    {
        float fade = p.timeLeft < 8 ? MathHelper.Clamp(p.timeLeft / 8f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        bool isCenterSpear = variant == 0;
        Vector2 center = p.Center;
        Vector2 perp = new(-dir.Y, dir.X);
        float energyAlpha = fade * (0.72f + 0.28f * flash);
        Color skyHot = reduced ? Color.Lerp(UmSkyBright, UmSkyHot, 0.45f) : UmSkyHot;
        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;

        // 1. Disciplined Stepped Codex Tracer Wake
        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : (isCenterSpear ? 7 : 5));
        Span<Vector2> pts = stackalloc Vector2[8];
        int count = 0;
        pts[count++] = center - dir * (isCenterSpear ? 12f : 8f);
        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            pts[count++] = p.oldPos[i] + p.Size * 0.5f;
        }
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            float w = MathF.Max(2f, SnapEven((isCenterSpear ? 6f : 4f) * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 2f, InkNavy * (0.72f * fade * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 0f, (i < 2 ? UmBlueMid : UmBlueDark) * (fade * 0.90f * frac));
            if (i < 3)
                PlotSteppedBar(pts[i], pts[i + 1], 2f, 0f, (isCenterSpear && i == 0 ? goldHot : UmSkyBright) * (energyAlpha * frac));
        }

        if (isCenterSpear)
        {
            // Masterwork Macragge Kraken Bolt-Spear (~34px long, cobalt body + gold laurel collar + piercing tip)
            Vector2 tail = center - dir * 16f;
            Vector2 collar = center - dir * 4f;
            Vector2 nose = center + dir * 10f;
            Vector2 tip = center + dir * 18f;
            Vector2 finL = collar - dir * 6f + perp * 7f;
            Vector2 finR = collar - dir * 6f - perp * 7f;

            // Outline
            PlotSteppedBar(tail, nose, 8f, 2f, InkNavy * fade);
            PlotSteppedBar(nose, tip, 4f, 2f, InkNavy * fade);
            PlotSteppedBar(collar, finL, 4f, 2f, InkNavy * fade);
            PlotSteppedBar(collar, finR, 4f, 2f, InkNavy * fade);

            // Macragge Blue armored casing
            PlotSteppedBar(tail, nose, 8f, 0f, UmBlueDark * fade);
            PlotSteppedBar(tail + perp * 1f, nose + perp * 1f, 4f, 0f, UmBlueMid * fade);

            // Codex Gold laurel wing-collar
            PlotSteppedBar(collar, finL, 4f, 0f, GoldMid * fade);
            PlotSteppedBar(collar, finR, 4f, 0f, GoldMid * fade);
            Box(collar.X, collar.Y, 6f, 6f, GoldShadow * fade);
            Box(collar.X + dir.X * 1f, collar.Y + dir.Y * 1f, 4f, 4f, goldHot * fade);

            // Piercing sapphire-white spear tip
            PlotSteppedBar(nose, tip, 4f, 0f, UmSkyBright * energyAlpha);
            Box(tip.X, tip.Y, 2f, 2f, skyHot * energyAlpha);
        }
        else
        {
            // Flanking Converging Gyrojet Bolter Round (~22px long, crisp cobalt casing + gold nosecap)
            Vector2 tail = center - dir * 10f;
            Vector2 mid = center + dir * 2f;
            Vector2 tip = center + dir * 12f;

            PlotSteppedBar(tail, mid, 6f, 2f, InkNavy * fade);
            PlotSteppedBar(mid, tip, 4f, 2f, InkNavy * fade);

            PlotSteppedBar(tail, mid, 6f, 0f, UmBlueDark * fade);
            PlotSteppedBar(tail + perp * 1f, mid + perp * 1f, 2f, 0f, UmBlueMid * fade);
            PlotSteppedBar(mid, tip, 4f, 0f, GoldMid * fade);
            Box(tip.X, tip.Y, 2f, 2f, skyHot * energyAlpha);
        }
    }

    // =========================================================================
    // LANCE TRAVELLING 4: Iron Hands — Gorgon Galvanic Servo-Autocannon Slug
    //   Brutalist riveted gunmetal-and-steel shell with crackling arc-blue
    //   electromagnetic tip and clipped mechanical galvanic tracer.
    // =========================================================================
    private static void DrawIronHandsGalvanicSlug(
        Projectile p, int rank, Vector2 dir, bool reduced, float flash)
    {
        float fade = p.timeLeft < 8 ? MathHelper.Clamp(p.timeLeft / 8f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        Vector2 center = p.Center;
        Vector2 perp = new(-dir.Y, dir.X);
        int age = (int)p.localAI[0];
        float energyAlpha = fade * (0.72f + 0.28f * flash);
        Color arcHot = reduced ? Color.Lerp(GkAzureMid, GkAzureHot, 0.45f) : GkAzureHot;

        // 1. Industrial clipped steel-and-galvanic tracer dashes
        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : 6);
        Vector2 prev = center - dir * 10f;
        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            Vector2 next = p.oldPos[i] + p.Size * 0.5f;
            float frac = 1f - i / (float)maxHist;
            float zig = (i & 1) == 0 ? 2f : -2f;
            Vector2 zNext = next + perp * zig;

            PlotSteppedBar(prev, next, MathF.Max(2f, SnapEven(4f * frac)), 2f, InkBlack * (0.68f * fade * frac));
            PlotSteppedBar(prev, next, MathF.Max(2f, SnapEven(4f * frac)), 0f, SteelDark * (0.85f * fade * frac));
            if (i < 3)
                PlotSteppedBar(prev, zNext, 2f, 0f, GkAzureMid * (energyAlpha * frac));
            prev = next;
        }

        // 2. Heavy Riveted Cybernetic Autocannon Slug (~24px long)
        Vector2 tail = center - dir * 11f;
        Vector2 mid = center + dir * 3f;
        Vector2 tip = center + dir * 13f;

        PlotSteppedBar(tail, mid, 8f, 2f, InkBlack * fade);
        PlotSteppedBar(mid, tip, 4f, 2f, InkNavy * fade);

        // Cold gunmetal casing with twin silver cybernetic clamp bands
        PlotSteppedBar(tail, mid, 8f, 0f, SteelDark * fade);
        PlotSteppedBar(tail + perp * 1.5f, mid + perp * 1.5f, 2f, 0f, SteelMid * fade);
        Vector2 band1 = center - dir * 6f;
        Vector2 band2 = center + dir * 0f;
        PlotSteppedBar(band1 - perp * 3f, band1 + perp * 3f, 2f, 0f, SteelBright * fade);
        PlotSteppedBar(band2 - perp * 3f, band2 + perp * 3f, 2f, 0f, SteelBright * fade);

        // Crackling galvanic electromagnetic coil nose
        PlotSteppedBar(mid, tip, 4f, 0f, GkAzureDeep * fade);
        PlotSteppedBar(mid + dir * 2f, tip, 2f, 0f, arcHot * energyAlpha);

        // Crisp muzzle propellant spark during initial 3 ticks out of the servo-turret
        if (age <= 3)
        {
            Vector2 mPos = tail - dir * 3f;
            Box(mPos.X, mPos.Y, 6f, 6f, IwFireMid * energyAlpha);
            Box(mPos.X, mPos.Y, 2f, 2f, IwFireHot * energyAlpha);
        }
    }

    // =========================================================================
    // LANCE TRAVELLING 5: Grey Knights — Titan Nemesis Force Lances
    //   Sculpted polished Nemesis silver-steel force-spearhead, sanctified gold
    //   inquisitorial cross-hilt, and radiant azure holy force-flame wake.
    // =========================================================================
    private static void DrawGreyKnightsNemesisLance(
        Projectile p, int rank, Vector2 dir, bool reduced, float flash)
    {
        float fade = p.timeLeft < 10 ? MathHelper.Clamp(p.timeLeft / 10f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        Vector2 center = p.Center;
        Vector2 perp = new(-dir.Y, dir.X);
        float scale = rank >= 3 ? 1.08f : 1.0f;
        float energyAlpha = fade * (0.72f + 0.28f * flash);
        Color azureHot = reduced ? Color.Lerp(GkAzureMid, GkAzureHot, 0.45f) : GkAzureHot;
        Color goldHot = reduced ? Color.Lerp(GoldMid, GoldBright, 0.45f) : GoldBright;

        // 1. Stepped Sanctic Azure Force-Flame Wake
        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : 7);
        Span<Vector2> pts = stackalloc Vector2[8];
        int count = 0;
        pts[count++] = center - dir * 14f;
        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            pts[count++] = p.oldPos[i] + p.Size * 0.5f;
        }
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            float w = MathF.Max(2f, SnapEven(8f * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 2f, InkNavy * (0.76f * fade * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 0f, (i < 2 ? GkAzureMid : GkAzureDeep) * (energyAlpha * frac));
            if (i < 3)
                PlotSteppedBar(pts[i], pts[i + 1], 2f, 0f, azureHot * (energyAlpha * frac));
        }

        // 2. Sculpted Nemesis Force Halberd-Spearhead (~38px long)
        Vector2 pommel = center - dir * (16f * scale);
        Vector2 hilt = center - dir * (7f * scale);
        Vector2 crossL = hilt + perp * (9.5f * scale);
        Vector2 crossR = hilt - perp * (9.5f * scale);
        Vector2 bladeMid = center + dir * (7f * scale);
        Vector2 bladeTip = center + dir * (22f * scale);

        // Pass 0: Unified dark steel-navy outline
        PlotSteppedBar(pommel, hilt, 4f, 2f, InkNavy * fade);
        PlotSteppedBar(crossL, crossR, 4f, 2f, InkNavy * fade);
        PlotSteppedBar(hilt, bladeMid, 10f, 2f, InkNavy * fade);
        PlotSteppedBar(bladeMid, bladeTip, 6f, 2f, InkNavy * fade);
        Box(bladeTip.X, bladeTip.Y, 6f, 6f, InkNavy * fade);

        // Pass 1: Nemesis silver-steel shaft & diamond spear-blade
        PlotSteppedBar(pommel, hilt, 4f, 0f, SteelDark * fade);
        PlotSteppedBar(hilt, bladeMid, 10f, 0f, SteelMid * fade);
        PlotSteppedBar(bladeMid, bladeTip, 6f, 0f, SteelBright * fade);

        // Pass 2: Sanctified Gold Inquisitorial cross-hilt & pommel seal
        PlotSteppedBar(crossL, crossR, 4f, 0f, GoldShadow * fade);
        PlotSteppedBar(crossL + dir * 1f, crossR + dir * 1f, 2f, 0f, GoldMid * fade);
        Box(crossL.X, crossL.Y, 2f, 2f, goldHot * fade);
        Box(crossR.X, crossR.Y, 2f, 2f, goldHot * fade);
        Box(pommel.X, pommel.Y, 4f, 4f, GoldMid * fade);
        Box(hilt.X, hilt.Y, 4f, 4f, goldHot * fade);

        // Pass 3: Radiant Psychic Azure fuller groove & razor force-edge gleam
        PlotSteppedBar(hilt + dir * 3f, bladeMid + dir * 2f, 4f, 0f, GkAzureMid * energyAlpha);
        PlotSteppedBar(bladeMid, bladeTip, 2f, 0f, azureHot * energyAlpha);
        Box(bladeTip.X, bladeTip.Y, 2f, 2f, azureHot * fade);

        // Subtle gold sanctification spark trailing the hilt
        if (!reduced && count >= 3)
        {
            Vector2 sp = pts[2] + perp * (HashSigned(p.identity * 29 + (int)p.localAI[0] / 3) * 6f);
            Box(sp.X, sp.Y, 4f, 4f, InkNavy * (0.7f * fade));
            Box(sp.X, sp.Y, 2f, 2f, goldHot * fade);
        }
    }

    // =========================================================================
    // LANCE TRAVELLING 6: Deathwatch — Special-Issue Kill-Team Rounds
    //   Shared matte-black & silver Watch casing + red Watch seal, paired with
    //   4 unmistakable silhouettes:
    //     0 = Hellfire Bio-Acid Vial   1 = Kraken Long Sabot Needle
    //     2 = Dragonfire Thermal Drum  3 = Vengeance Caged Flux Core
    // =========================================================================
    private static void DrawDeathwatchSpecialRound(
        Projectile p, int rank, int variant, Vector2 dir, Color tint, bool reduced, float flash)
    {
        float fade = p.timeLeft < 8 ? MathHelper.Clamp(p.timeLeft / 8f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        Vector2 center = p.Center;
        Vector2 perp = new(-dir.Y, dir.X);
        int age = (int)p.localAI[0];
        float energyAlpha = fade * (0.72f + 0.28f * flash);

        Color deepTint = Color.Lerp(InkBlack, tint, 0.56f);
        Color hotTint = Color.Lerp(tint, Color.White, reduced ? 0.35f : 0.72f);

        // 1. Variant-specific Special-Issue Wake
        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : (variant == 1 ? 8 : 6));
        Span<Vector2> pts = stackalloc Vector2[9];
        int count = 0;
        pts[count++] = center - dir * 10f;
        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            pts[count++] = p.oldPos[i] + p.Size * 0.5f;
        }
        for (int i = 0; i < count - 1; i++)
        {
            float frac = 1f - i / (float)(count - 1);
            float w = variant == 1
                ? MathF.Max(2f, SnapEven(4f * frac))
                : MathF.Max(2f, SnapEven(6f * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 2f, InkBlack * (0.72f * fade * frac));
            PlotSteppedBar(pts[i], pts[i + 1], w, 0f, (i < 2 ? tint : deepTint) * (energyAlpha * frac));
            if (i < 2)
                PlotSteppedBar(pts[i], pts[i + 1], 2f, 0f, hotTint * (energyAlpha * frac));

            // Variant-specific wake particles (acid droplets, fire embers, flux zigs)
            if (!reduced && i == 2)
            {
                float lat = HashSigned(p.identity * 41 + age / 2 + variant * 13) * 6f;
                Vector2 pip = pts[i] + perp * lat;
                if (variant == 0 || variant == 2 || variant == 3)
                {
                    Box(pip.X, pip.Y, 6f, 6f, InkBlack * (0.70f * fade));
                    Box(pip.X, pip.Y, 2f, 2f, hotTint * energyAlpha);
                }
            }
        }

        // 2. Shared Deathwatch Matte-Black & Silver Rear Casing + Variant Warhead
        if (variant == 1)
        {
            // KRAKEN PENETRATOR: Long sleek armor-piercing sabot needle (~32px long)
            Vector2 tail = center - dir * 14f;
            Vector2 collar = center - dir * 4f;
            Vector2 nose = center + dir * 10f;
            Vector2 tip = center + dir * 18f;
            Vector2 sabL = collar - dir * 6f + perp * 6f;
            Vector2 sabR = collar - dir * 6f - perp * 6f;

            PlotSteppedBar(tail, nose, 6f, 2f, InkBlack * fade);
            PlotSteppedBar(nose, tip, 4f, 2f, InkNavy * fade);
            PlotSteppedBar(collar, sabL, 2f, 2f, InkBlack * fade);
            PlotSteppedBar(collar, sabR, 2f, 2f, InkBlack * fade);

            PlotSteppedBar(tail, collar, 6f, 0f, DwBlackArmor * fade);
            PlotSteppedBar(collar, sabL, 2f, 0f, SteelBright * fade);
            PlotSteppedBar(collar, sabR, 2f, 0f, SteelBright * fade);
            PlotSteppedBar(collar, nose, 6f, 0f, SteelMid * fade);
            PlotSteppedBar(nose, tip, 4f, 0f, tint * energyAlpha);
            Box(tip.X, tip.Y, 2f, 2f, hotTint * energyAlpha);
            Box(collar.X, collar.Y, 2f, 2f, DwWatchRed * fade);
        }
        else if (variant == 0)
        {
            // HELLFIRE ACID: Black-silver casing + bulbous glowing mutagenic bio-vial head
            Vector2 tail = center - dir * 11f;
            Vector2 collar = center - dir * 1f;
            Vector2 vial = center + dir * 7f;
            Vector2 tip = center + dir * 13f;

            PlotSteppedBar(tail, collar, 6f, 2f, InkBlack * fade);
            PlotSteppedBar(collar, vial, 10f, 2f, InkPine * fade);
            PlotSteppedBar(vial, tip, 6f, 2f, InkPine * fade);

            PlotSteppedBar(tail, collar, 6f, 0f, DwBlackArmor * fade);
            PlotSteppedBar(collar - perp * 3f, collar + perp * 3f, 2f, 0f, SteelBright * fade);
            PlotSteppedBar(collar + dir * 2f, vial, 10f, 0f, deepTint * fade);
            PlotSteppedBar(collar + dir * 3f, tip, 6f, 0f, tint * energyAlpha);
            Box(vial.X + perp.X * 1.5f, vial.Y + perp.Y * 1.5f, 4f, 4f, hotTint * energyAlpha);
            Box(tail.X + dir.X * 3f, tail.Y + dir.Y * 3f, 2f, 2f, DwWatchRed * fade);
        }
        else if (variant == 2)
        {
            // DRAGONFIRE INCENDIARY: Heavy blunt copper-banded thermal warhead canister
            Vector2 tail = center - dir * 11f;
            Vector2 collar = center - dir * 2f;
            Vector2 face = center + dir * 10f;

            PlotSteppedBar(tail, face, 10f, 2f, InkBlack * fade);
            PlotSteppedBar(tail, collar, 8f, 0f, DwBlackArmor * fade);
            PlotSteppedBar(collar, face, 10f, 0f, deepTint * fade);
            PlotSteppedBar(collar + dir * 2f, face, 6f, 0f, tint * energyAlpha);
            PlotSteppedBar(collar - perp * 4f, collar + perp * 4f, 2f, 0f, SteelBright * fade);
            // Blazing flat thermal face
            PlotSteppedBar(face - perp * 3f, face + perp * 3f, 4f, 0f, hotTint * energyAlpha);
            Box(tail.X + dir.X * 3f, tail.Y + dir.Y * 3f, 2f, 2f, DwWatchRed * fade);
        }
        else
        {
            // VENGEANCE FLUX: Twin silver containment prongs clamping a volatile gold-white plasma core
            Vector2 tail = center - dir * 12f;
            Vector2 collar = center - dir * 2f;
            Vector2 core = center + dir * 7f;
            Vector2 prongL = center + dir * 12f + perp * 5.5f;
            Vector2 prongR = center + dir * 12f - perp * 5.5f;

            PlotSteppedBar(tail, collar, 8f, 2f, InkBlack * fade);
            PlotSteppedBar(collar + perp * 4f, prongL, 4f, 2f, InkBlack * fade);
            PlotSteppedBar(collar - perp * 4f, prongR, 4f, 2f, InkBlack * fade);
            Box(core.X, core.Y, 12f, 12f, InkBlack * fade);

            PlotSteppedBar(tail, collar, 8f, 0f, DwBlackArmor * fade);
            PlotSteppedBar(collar + perp * 4f, prongL, 2f, 0f, SteelBright * fade);
            PlotSteppedBar(collar - perp * 4f, prongR, 2f, 0f, SteelBright * fade);
            Box(core.X, core.Y, 8f, 8f, tint * energyAlpha);
            Box(core.X, core.Y, 4f, 4f, hotTint * energyAlpha);
            Box(collar.X, collar.Y, 2f, 2f, DwWatchRed * fade);
        }
    }

    // =========================================================================
    // Crisp 2x2 Fallbacks (Guarantees every non-BlackLegion branch has outlines)
    // =========================================================================
    private static void DrawFallbackBeam(
        Projectile p, LegionProfile profile, Vector2 dir, Vector2 beamEnd, Color tint, bool reduced, float flash)
    {
        float alpha = MathHelper.Clamp(p.timeLeft / 12f, 0f, 1f);
        if (alpha <= 0.04f) return;

        float w = MathF.Max(4f, SnapEven(10f * alpha));
        float energyAlpha = alpha * (0.72f + 0.28f * flash);
        Color hot = Color.Lerp(tint, Color.White, reduced ? 0.35f : 0.72f);

        PlotSteppedSpan(p.Center, beamEnd, w, 2f, InkBlack * (alpha * 0.90f), 64);
        PlotSteppedSpan(p.Center, beamEnd, w, 0f, Color.Lerp(InkBlack, profile.Primary, 0.8f) * alpha, 64);
        PlotSteppedSpan(p.Center, beamEnd, MathF.Max(2f, w - 4f), 0f, tint * energyAlpha, 64);
        PlotSteppedSpan(p.Center, beamEnd, 2f, 0f, hot * energyAlpha, 64);
    }

    private static void DrawFallbackBolt(
        Projectile p, LegionProfile profile, Vector2 dir, Color tint, bool reduced, float flash)
    {
        float fade = p.timeLeft < 8 ? MathHelper.Clamp(p.timeLeft / 8f, 0f, 1f) : 1f;
        if (fade <= 0.04f) return;

        int maxHist = Math.Min(p.oldPos.Length, reduced ? 4 : 6);
        Vector2 prev = p.Center - dir * 8f;
        for (int i = 0; i < maxHist; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            Vector2 next = p.oldPos[i] + p.Size * 0.5f;
            float frac = 1f - i / (float)maxHist;
            float w = MathF.Max(2f, SnapEven(6f * frac));
            PlotSteppedBar(prev, next, w, 2f, InkBlack * (0.70f * fade * frac));
            PlotSteppedBar(prev, next, w, 0f, tint * (fade * (0.70f + 0.30f * flash) * frac));
            prev = next;
        }

        Vector2 tail = p.Center - dir * 12f;
        Vector2 tip = p.Center + dir * 12f;
        PlotSteppedBar(tail, tip, 6f, 2f, InkBlack * fade);
        PlotSteppedBar(tail, tip, 6f, 0f, profile.Primary * fade);
        PlotSteppedBar(p.Center, tip, 4f, 0f, tint * fade);
        Box(tip.X, tip.Y, 2f, 2f, Color.Lerp(tint, Color.White, reduced ? 0.35f : 0.7f) * fade);
    }

    private static void DrawFallbackBlade(Projectile p, LegionProfile profile, bool reduced, float flash)
    {
        Vector2 dir = p.rotation.ToRotationVector2();
        DrawFallbackBolt(p, profile, dir, profile.Accent, reduced, flash);
    }

    // =========================================================================
    // Low-Level Strict 2x2 Pixel Grid Primitives (Zero Rotation, Zero Heap Alloc)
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

    /// <summary>
    /// Crisp 2x2 stair-stepped stroke for short/medium sculpted silhouettes (blades, fangs, mortar shells, crests).
    /// </summary>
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

        float stepLen = MathF.Max(3f, SnapEven(thick) * 0.60f);
        int steps = Math.Clamp((int)MathF.Ceiling(dist / stepLen), 1, 20);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Box(a.X + dx * t, a.Y + dy * t, size, size, color);
        }
    }

    /// <summary>
    /// Run-length merged 2x2 stair-stepped span for long beams and lightning segments.
    /// Emits a single axis-aligned rect for pure horizontal/vertical beams and gap-free
    /// 2x2 pixel staircases for any diagonal angle with very low draw-call count.
    /// </summary>
    private static void PlotSteppedSpan(Vector2 a, Vector2 b, float thick, float pad, Color color, int maxRuns)
    {
        if (color.A == 0 || thick <= 0f) return;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float absDx = MathF.Abs(dx);
        float absDy = MathF.Abs(dy);
        float size = SnapEven(thick) + pad * 2f;
        float half = Snap2(size * 0.5f);

        if (absDx < 2f && absDy < 2f)
        {
            Box(a.X, a.Y, size, size, color);
            return;
        }

        if (absDx >= absDy)
        {
            float stepY = MathF.Max(2f, Snap2(size * 0.72f));
            int runs = Math.Clamp((int)MathF.Ceiling(absDy / stepY), 1, Math.Max(1, maxRuns));
            float stepPerRun = absDy / runs;
            float runH = stepPerRun > size ? SnapEven(stepPerRun) + 2f : size;

            for (int i = 0; i < runs; i++)
            {
                float t0 = i / (float)runs;
                float t1 = (i + 1) / (float)runs;
                float x0 = a.X + dx * t0;
                float x1 = a.X + dx * t1;
                float yMid = a.Y + dy * ((t0 + t1) * 0.5f);

                float left = Snap2(MathF.Min(x0, x1) - half);
                float right = Snap2(MathF.Max(x0, x1) + half + 1f);
                float top = Snap2(yMid - runH * 0.5f);
                RawRectWorld(left, top, MathF.Max(size, right - left), runH, color);
            }
        }
        else
        {
            float stepX = MathF.Max(2f, Snap2(size * 0.72f));
            int runs = Math.Clamp((int)MathF.Ceiling(absDx / stepX), 1, Math.Max(1, maxRuns));
            float stepPerRun = absDx / runs;
            float runW = stepPerRun > size ? SnapEven(stepPerRun) + 2f : size;

            for (int i = 0; i < runs; i++)
            {
                float t0 = i / (float)runs;
                float t1 = (i + 1) / (float)runs;
                float y0 = a.Y + dy * t0;
                float y1 = a.Y + dy * t1;
                float xMid = a.X + dx * ((t0 + t1) * 0.5f);

                float top = Snap2(MathF.Min(y0, y1) - half);
                float bottom = Snap2(MathF.Max(y0, y1) + half + 1f);
                float left = Snap2(xMid - runW * 0.5f);
                RawRectWorld(left, top, runW, MathF.Max(size, bottom - top), color);
            }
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
