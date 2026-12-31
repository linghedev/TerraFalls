using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

internal readonly record struct KineticsPose(
    Vector2 Foot,
    int Facing,
    float Scale,
    float Opacity,
    float Time,
    float SpeedFrac,
    bool Airborne,
    float Anticipation,
    float ActionPulse,
    float AimAngle,
    float HitRecoil,
    int HitDir,
    int ArmorStage,
    float BreakFlash,
    int BossPhase,
    int BossMove,
    float PhaseFlash,
    bool Breached,
    bool SpecialFlag,
    float ReanimateFrac);

/// <summary>
/// Pose-aligned runtime original pixel-art parts for all 17 regular enemies and 6 commanders.
/// Back layer draws in GlobalNPC.PreDraw (behind original sprite);
/// Front layer draws in GlobalNPC.PostDraw (in front of original sprite).
/// Zero SpriteBatch Begin/End calls, strict 2px grid, world-lit materials, single hot accent.
/// </summary>
internal static class KineticsParts
{
    private static Vector2 Anchor(in KineticsPose p, Vector2 local, float extraX = 0f, float extraY = 0f)
    {
        float recoilX = p.HitRecoil * p.HitDir * (p.Scale * 3.5f);
        float bobY = MathF.Sin(p.Time * (1.25f + p.SpeedFrac * 1.4f)) * (1.2f + p.SpeedFrac * 1.1f) * p.Scale;
        float droopY = p.Breached ? 4f * p.Scale : 0f;
        return p.Foot + new Vector2(
            (local.X + extraX) * p.Facing * p.Scale + recoilX,
            -(local.Y + extraY) * p.Scale + bobY + droopY);
    }

    internal static void DrawBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        if (p.Opacity <= 0.05f) return;

        switch (spec.Unit)
        {
            // ── 5 Heretic Power-Armor Marines ─────────────────────────────
            case KineticsUnit.ChaosSpaceMarine:
                DrawMarineBackpack(sb, screenPos, light, in spec, in p, vented: p.Anticipation > 0.2f || p.ActionPulse > 0.2f, horned: true);
                break;
            case KineticsUnit.Berserker:
                DrawMarineBackpack(sb, screenPos, light, in spec, in p, vented: p.SpecialFlag || p.Anticipation > 0.2f, horned: true);
                DrawBerserkerTrophyRack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.PlagueMarine:
                DrawPlagueTankBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.RubricMarine:
                DrawRubricPlumeBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.NoiseMarine:
                DrawNoiseSpeakerBack(sb, screenPos, light, in spec, in p);
                break;

            // ── 6 Chaos Daemons ──────────────────────────────────────────
            case KineticsUnit.KhorneBloodletter:
                DrawBloodletterSpines(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.NurglePlaguebearer:
                DrawPlagueTendrilsBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.SlaaneshDaemonette:
                DrawDaemonetteSilksBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.TzeentchPinkHorror:
            case KineticsUnit.TzeentchBlueHorror:
                DrawHorrorTendrilsBack(sb, screenPos, light, in spec, in p, big: spec.Unit == KineticsUnit.TzeentchPinkHorror);
                break;
            case KineticsUnit.Nurgling:
                DrawNurglingStubsBack(sb, screenPos, light, in spec, in p);
                break;

            // ── 3 Tyranid Bio-Forms ──────────────────────────────────────
            case KineticsUnit.TyranidHormagaunt:
            case KineticsUnit.Termagant:
                DrawGauntTailAndRidgeBack(sb, screenPos, light, in spec, in p, shooter: spec.Unit == KineticsUnit.Termagant);
                break;
            case KineticsUnit.TyranidWarrior:
                DrawWarriorChimneysBack(sb, screenPos, light, in spec, in p);
                break;

            // ── 3 Necron Constructs ──────────────────────────────────────
            case KineticsUnit.NecronWarrior:
                DrawNecronSpineBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.Scarab:
                DrawScarabLegsBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.FlayedOne:
                DrawFlayedTattersBack(sb, screenPos, light, in spec, in p);
                break;

            // ── 6 Commanders (Articulated Multi-Part Boss Silhouettes) ──
            case KineticsUnit.Bloodthirster:
                DrawBloodthirsterBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.GreatUncleanOne:
                DrawGreatUncleanBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.LordOfChange:
                DrawLordOfChangeBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.KeeperOfSecrets:
                DrawKeeperOfSecretsBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.NecronOverlord:
                DrawNecronOverlordBack(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.HiveTyrant:
                DrawHiveTyrantBack(sb, screenPos, light, in spec, in p);
                break;
        }
    }

    internal static void DrawFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        if (p.Opacity <= 0.05f) return;

        switch (spec.Unit)
        {
            // ── 5 Heretic Power-Armor Marines ─────────────────────────────
            case KineticsUnit.ChaosSpaceMarine:
                DrawSegmentedPauldron(sb, screenPos, light, in spec, in p, spiked: true);
                DrawMarineBolterFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.Berserker:
                DrawSegmentedPauldron(sb, screenPos, light, in spec, in p, spiked: true);
                DrawBerserkerChainAxeFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.PlagueMarine:
                DrawSegmentedPauldron(sb, screenPos, light, in spec, in p, spiked: false);
                DrawPlagueNozzleFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.RubricMarine:
                DrawSegmentedPauldron(sb, screenPos, light, in spec, in p, spiked: false, gilded: true);
                DrawRubricInfernoFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.NoiseMarine:
                DrawSegmentedPauldron(sb, screenPos, light, in spec, in p, spiked: true);
                DrawNoiseBlasterFront(sb, screenPos, light, in spec, in p);
                break;

            // ── 6 Chaos Daemons ──────────────────────────────────────────
            case KineticsUnit.KhorneBloodletter:
                DrawBloodletterBladeFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.NurglePlaguebearer:
                DrawPlaguebearerFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.SlaaneshDaemonette:
                DrawDaemonetteClawsFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.TzeentchPinkHorror:
            case KineticsUnit.TzeentchBlueHorror:
                DrawHorrorFlamesFront(sb, screenPos, light, in spec, in p, big: spec.Unit == KineticsUnit.TzeentchPinkHorror);
                break;
            case KineticsUnit.Nurgling:
                DrawNurglingFront(sb, screenPos, light, in spec, in p);
                break;

            // ── 3 Tyranid Bio-Forms ──────────────────────────────────────
            case KineticsUnit.TyranidHormagaunt:
                DrawHormagauntTalonsFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.Termagant:
                DrawTermagantBorerFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.TyranidWarrior:
                DrawWarriorChitinAndBladesFront(sb, screenPos, light, in spec, in p);
                break;

            // ── 3 Necron Constructs ──────────────────────────────────────
            case KineticsUnit.NecronWarrior:
                DrawNecronWarriorFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.Scarab:
                DrawScarabFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.FlayedOne:
                DrawFlayedClawsFront(sb, screenPos, light, in spec, in p);
                break;

            // ── 6 Commanders ─────────────────────────────────────────────
            case KineticsUnit.Bloodthirster:
                DrawBloodthirsterFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.GreatUncleanOne:
                DrawGreatUncleanFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.LordOfChange:
                DrawLordOfChangeFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.KeeperOfSecrets:
                DrawKeeperOfSecretsFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.NecronOverlord:
                DrawNecronOverlordFront(sb, screenPos, light, in spec, in p);
                break;
            case KineticsUnit.HiveTyrant:
                DrawHiveTyrantFront(sb, screenPos, light, in spec, in p);
                break;
        }

        // Armor-break glowing seam / crack overlay when damaged beyond threshold
        if (p.ArmorStage > 0)
            DrawArmorDamageSeam(sb, screenPos, light, in spec, in p);

        // Necron Reanimation wireframe lattice (NecronWarrior + NecronOverlord)
        if (p.ReanimateFrac > 0.02f)
            DrawReanimationLattice(sb, screenPos, in spec, in p);
    }

    // =========================================================================
    // HERETIC MARINES (5)
    // =========================================================================

    private static void DrawMarineBackpack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p, bool vented, bool horned)
    {
        var pal = spec.Palette;
        Vector2 pack = Anchor(in p, spec.BackAnchor, extraX: -p.Anticipation * 2f);
        KineticsDraw.Cluster(sb, screenPos, pack, 8f, 12f, in pal, light, p.Facing, p.Scale, p.Opacity);

        // Stabilizer exhaust nozzle projecting diagonally up-back
        Vector2 vent = pack + new Vector2(-p.Facing * 5f, -7f) * p.Scale;
        KineticsDraw.Cluster(sb, screenPos, vent, 6f, 4f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: horned);

        if (vented && !BattleEffects.Reduced)
        {
            float pulse = 0.55f + 0.45f * MathF.Sin(p.Time * 2.4f);
            KineticsDraw.Box(sb, screenPos, vent + new Vector2(-p.Facing * 3f, -3f) * p.Scale,
                4f * p.Scale, 4f * p.Scale, KineticsDraw.Emissive(pal.Accent, p.Opacity * pulse * 0.72f));
        }
    }

    private static void DrawSegmentedPauldron(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p, bool spiked, bool gilded = false)
    {
        var pal = spec.Palette;
        float braceX = -p.Anticipation * 3f + p.ActionPulse * 2f;
        float braceY = p.Anticipation * 2f;
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor, braceX, braceY);

        // Upper rounded pauldron dome (notched when ArmorStage >= 2)
        float domeW = p.ArmorStage >= 2 ? 8f : 12f;
        KineticsDraw.Cluster(sb, screenPos, sh, domeW, 8f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: gilded);

        // Lower articulated trim segment (shifts slightly with stride and hit recoil)
        float segDrop = 6f + p.HitRecoil * 2f;
        KineticsDraw.Cluster(sb, screenPos, sh + new Vector2(0f, segDrop * p.Scale), 10f, 4f,
            in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);

        if (spiked && p.ArmorStage < 2)
        {
            Vector2 spikeRoot = sh + new Vector2(-p.Facing * 2f, -4f) * p.Scale;
            Vector2 spikeTip = spikeRoot + new Vector2(-p.Facing * 4f, -6f) * p.Scale;
            KineticsDraw.OutlinedLimb(sb, screenPos, spikeRoot, spikeTip, 2f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity),
                KineticsDraw.Lit(pal.Trim, light, p.Opacity),
                KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
        }
    }

    private static void DrawMarineBolterFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        float lift = p.Anticipation * 4f;
        float kick = -p.ActionPulse * 4f;
        Vector2 breech = Anchor(in p, spec.WeaponAnchor, extraX: kick - 4f, extraY: lift);
        Vector2 muzzle = breech + new Vector2(p.Facing * 14f, -p.Anticipation * 2f) * p.Scale;

        KineticsDraw.OutlinedLimb(sb, screenPos, breech, muzzle, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);

        if (p.Anticipation > 0.25f)
            KineticsDraw.GlintCross(sb, screenPos, muzzle, 3f + p.Anticipation * 3f, pal.Accent, pal.AccentHot, p.Anticipation, p.Scale);

        if (p.ActionPulse > 0.25f)
            KineticsDraw.Box(sb, screenPos, muzzle + new Vector2(p.Facing * 4f, 0f) * p.Scale,
                8f * p.Scale, 4f * p.Scale, KineticsDraw.Emissive(pal.AccentHot, p.ActionPulse));
    }

    private static void DrawBerserkerTrophyRack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 head = Anchor(in p, spec.HeadAnchor);
        // Twin jagged brass crest-vanes flaring wider in Rage (<45% HP)
        float flare = p.SpecialFlag ? 3f : 0f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 root = head + new Vector2(side * 4f, -2f) * p.Scale;
            Vector2 tip = root + new Vector2(side * (6f + flare), -(10f + flare)) * p.Scale;
            KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 4f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity),
                KineticsDraw.Lit(pal.Trim, light, p.Opacity),
                KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
        }
    }

    private static void DrawBerserkerChainAxeFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Cock axe high overhead during Alert windup, cleave forward during Dash strike
        float angle = p.Anticipation > 0.05f
            ? MathHelper.Lerp(-0.35f, -1.35f, p.Anticipation)
            : (p.ActionPulse > 0.05f ? MathHelper.Lerp(-1.1f, 0.55f, 1f - p.ActionPulse) : -0.25f + MathF.Sin(p.Time * 1.6f) * 0.12f);

        Vector2 grip = Anchor(in p, spec.WeaponAnchor, extraX: -p.Anticipation * 5f, extraY: p.Anticipation * 6f);
        Vector2 dir = new Vector2(MathF.Cos(angle) * p.Facing, MathF.Sin(angle));
        Vector2 head = grip + dir * (16f * p.Scale);

        KineticsDraw.OutlinedLimb(sb, screenPos, grip, head, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);

        // Chain-axe blade head + jittering saw teeth
        float teethJitter = ((int)(p.Time * 4f) % 2) * 2f * p.Scale;
        KineticsDraw.Cluster(sb, screenPos, head + new Vector2(p.Facing * 3f, 2f) * p.Scale,
            8f, 10f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);

        if (p.Anticipation > 0.2f || p.SpecialFlag)
        {
            KineticsDraw.GlintCross(sb, screenPos, head + new Vector2(p.Facing * 5f, teethJitter),
                4f + p.Anticipation * 3f, pal.Accent, pal.AccentHot, Math.Max(p.Anticipation, 0.55f), p.Scale);
        }
    }

    private static void DrawPlagueTankBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 tank = Anchor(in p, spec.BackAnchor);
        KineticsDraw.Cluster(sb, screenPos, tank, 10f, 14f, in pal, light, p.Facing, p.Scale, p.Opacity);
        // Dripping blight tendril hose
        KineticsDraw.ArticulatedTendril(sb, screenPos, tank + new Vector2(0f, 6f * p.Scale),
            new Vector2(-p.Facing * 0.35f, 1f), 3, 4f, 4f, p.Time * 0.9f, 1.5f, in pal, light, p.Scale, p.Opacity, emissiveTip: true);
    }

    private static void DrawPlagueNozzleFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 root = Anchor(in p, spec.WeaponAnchor, extraX: -p.ActionPulse * 4f);
        Vector2 aim = p.Anticipation > 0.05f ? p.AimAngle.ToRotationVector2() : new Vector2(p.Facing, -0.15f);
        Vector2 tip = root + aim * (14f * p.Scale);

        KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 6f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);

        // Swelling acid globule at nozzle during windup
        if (p.Anticipation > 0.1f)
        {
            float sz = (4f + p.Anticipation * 6f) * p.Scale;
            KineticsDraw.Box(sb, screenPos, tip, sz + 2f, sz + 2f, KineticsDraw.Lit(pal.Ink, light, p.Opacity));
            KineticsDraw.Box(sb, screenPos, tip, sz, sz, KineticsDraw.Emissive(pal.Accent, 0.85f));
        }
    }

    private static void DrawRubricPlumeBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 crown = Anchor(in p, spec.HeadAnchor);
        // Crested fan headdress bars (gold + blue stripes)
        KineticsDraw.Cluster(sb, screenPos, crown + new Vector2(0f, -4f * p.Scale), 12f, 8f,
            in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);

        // Warp-blink sand shimmer when Rubric Marine is dematerializing in AfterFire
        if (p.SpecialFlag)
        {
            for (int i = -1; i <= 1; i++)
            {
                float y = -12f - (i + 1) * 12f + MathF.Sin(p.Time * 3f + i) * 3f;
                KineticsDraw.Box(sb, screenPos, p.Foot + new Vector2(i * 7f * p.Scale, y * p.Scale),
                    14f * p.Scale, 2f * p.Scale, KineticsDraw.Emissive(pal.Accent, 0.8f));
            }
        }
    }

    private static void DrawRubricInfernoFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 root = Anchor(in p, spec.WeaponAnchor, extraX: -p.ActionPulse * 3f);
        Vector2 aim = p.Anticipation > 0.05f ? p.AimAngle.ToRotationVector2() : new Vector2(p.Facing, 0f);
        Vector2 tip = root + aim * (15f * p.Scale);

        KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Mid, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);

        if (p.Anticipation > 0.15f)
        {
            // Orbiting dual rune pixels around barrel tip
            float r = (8f - p.Anticipation * 4f) * p.Scale;
            for (int i = 0; i < 2; i++)
            {
                float a = p.Time * 2.2f + i * MathHelper.Pi;
                KineticsDraw.Box(sb, screenPos, tip + a.ToRotationVector2() * r, 4f * p.Scale, 4f * p.Scale,
                    KineticsDraw.Emissive(pal.Accent, p.Anticipation));
            }
        }
    }

    private static void DrawNoiseSpeakerBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 pack = Anchor(in p, spec.BackAnchor);
        // Twin angled acoustic amp horns over backpack
        for (int i = 0; i < 2; i++)
        {
            Vector2 horn = pack + new Vector2(-p.Facing * (4f + i * 3f), -(8f + i * 5f)) * p.Scale;
            KineticsDraw.Cluster(sb, screenPos, horn, 8f, 6f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: i == 0);
            if (p.ActionPulse > 0.1f || p.Anticipation > 0.4f)
                KineticsDraw.Box(sb, screenPos, horn + new Vector2(0f, -4f * p.Scale), 6f * p.Scale, 2f * p.Scale,
                    KineticsDraw.Emissive(pal.Accent, Math.Max(p.ActionPulse, p.Anticipation * 0.7f)));
        }
    }

    private static void DrawNoiseBlasterFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        float vib = (p.Anticipation > 0.2f || p.ActionPulse > 0.1f) ? MathF.Sin(p.Time * 6f) * 1.5f : 0f;
        Vector2 root = Anchor(in p, spec.WeaponAnchor, extraX: -p.ActionPulse * 5f, extraY: vib);
        Vector2 aim = p.Anticipation > 0.05f ? p.AimAngle.ToRotationVector2() : new Vector2(p.Facing, 0f);
        Vector2 tip = root + aim * (16f * p.Scale);

        KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 6f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Mid, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);

        // Flared sonic dish muzzle + vibrating wave brackets
        KineticsDraw.Cluster(sb, screenPos, tip, 6f, 10f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);
        if (p.Anticipation > 0.2f || p.ActionPulse > 0.15f)
        {
            Vector2 perp = new(-aim.Y, aim.X);
            float dist = (5f + p.ActionPulse * 8f) * p.Scale;
            float span = (6f + p.Anticipation * 4f) * p.Scale;
            KineticsDraw.PixelSegment(sb, screenPos, tip + aim * dist - perp * span, tip + aim * dist + perp * span,
                2f * p.Scale, KineticsDraw.Emissive(pal.AccentHot, Math.Max(p.Anticipation, p.ActionPulse)));
        }
    }

    // =========================================================================
    // CHAOS DAEMONS (6)
    // =========================================================================

    private static void DrawBloodletterSpines(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 spine = Anchor(in p, spec.BackAnchor);
        // 3 serrated crimson dorsal spines curving back from crest
        for (int i = 0; i < 3; i++)
        {
            Vector2 root = spine + new Vector2(p.Facing * (2f - i * 2f), (8f - i * 6f)) * p.Scale;
            Vector2 tip = root + new Vector2(-p.Facing * (7f + p.Anticipation * 3f), -(5f - i)) * p.Scale;
            KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 2f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity),
                KineticsDraw.Lit(pal.Mid, light, p.Opacity),
                KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
        }
    }

    private static void DrawBloodletterBladeFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        float cock = p.Airborne ? 0.55f : -p.Anticipation * 0.9f;
        Vector2 grip = Anchor(in p, spec.WeaponAnchor, extraX: -p.Anticipation * 4f, extraY: p.Anticipation * 4f);
        Vector2 dir = new Vector2(MathF.Cos(-0.5f + cock) * p.Facing, MathF.Sin(-0.5f + cock));
        Vector2 tip = grip + dir * (18f * p.Scale);

        Color edge = p.Anticipation > 0.25f || p.Airborne
            ? KineticsDraw.Emissive(pal.Accent, 0.92f)
            : KineticsDraw.Lit(pal.Highlight, light, p.Opacity);

        KineticsDraw.OutlinedLimb(sb, screenPos, grip, tip, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), edge, p.Scale);

        if (p.Anticipation > 0.35f || p.Airborne)
            KineticsDraw.GlintCross(sb, screenPos, tip, 4f, pal.Accent, pal.AccentHot, p.Airborne ? 0.95f : p.Anticipation, p.Scale);
    }

    private static void DrawPlagueTendrilsBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);
        // Trailing wet plague tendrils swaying heavily with lumbering stride
        KineticsDraw.ArticulatedTendril(sb, screenPos, back, new Vector2(-p.Facing * 0.6f, 0.8f),
            4, 4f, 4f, p.Time * 0.85f, 2.2f, in pal, light, p.Scale, p.Opacity, emissiveTip: true);
    }

    private static void DrawPlaguebearerFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Swelling toxic pustule cluster on shoulder + rusted cleaver sway
        float swell = 1f + p.Anticipation * 0.35f + 0.12f * MathF.Sin(p.Time * 1.4f);
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor);
        KineticsDraw.Cluster(sb, screenPos, sh, 8f * swell, 6f * swell, in pal, light, p.Facing, p.Scale, p.Opacity);
        if (p.Anticipation > 0.2f || p.ArmorStage > 0)
            KineticsDraw.Box(sb, screenPos, sh, 4f * p.Scale, 2f * p.Scale, KineticsDraw.Emissive(pal.Accent, 0.85f));

        Vector2 grip = Anchor(in p, spec.WeaponAnchor);
        Vector2 tip = grip + new Vector2(p.Facing * 10f, 6f - p.Anticipation * 10f) * p.Scale;
        KineticsDraw.OutlinedLimb(sb, screenPos, grip, tip, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity),
            KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
    }

    private static void DrawDaemonetteSilksBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 crest = Anchor(in p, spec.BackAnchor);
        // Twin whip-like silken/hair tendrils streaming dramatically behind sprint/leap
        float trailX = -p.Facing * (0.85f + p.SpeedFrac * 0.35f);
        KineticsDraw.ArticulatedTendril(sb, screenPos, crest, new Vector2(trailX, 0.2f),
            4, 5f, 4f, p.Time * 2.1f, 2.6f, in pal, light, p.Scale, p.Opacity, emissiveTip: p.Airborne || p.Anticipation > 0.3f);
        KineticsDraw.ArticulatedTendril(sb, screenPos, crest + new Vector2(0f, 4f * p.Scale), new Vector2(trailX, 0.45f),
            3, 4.5f, 2f, p.Time * 2.1f + 1.4f, 2.0f, in pal, light, p.Scale, p.Opacity, emissiveTip: true);
    }

    private static void DrawDaemonetteClawsFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        float snap = p.Airborne ? 1f : p.Anticipation;
        Vector2 wrist = Anchor(in p, spec.WeaponAnchor, extraX: snap * 4f, extraY: snap * 3f);
        // Twin snapping crab-pincer blades
        for (int jaw = -1; jaw <= 1; jaw += 2)
        {
            float spread = (0.28f + snap * 0.38f) * jaw;
            Vector2 tip = wrist + new Vector2(p.Facing * MathF.Cos(spread), MathF.Sin(spread)) * (12f * p.Scale);
            KineticsDraw.OutlinedLimb(sb, screenPos, wrist, tip, 2f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity),
                KineticsDraw.Lit(pal.Mid, light, p.Opacity),
                snap > 0.4f ? KineticsDraw.Emissive(pal.AccentHot, 0.9f) : KineticsDraw.Lit(pal.Highlight, light, p.Opacity),
                p.Scale);
        }
    }

    private static void DrawHorrorTendrilsBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p, bool big)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);
        int segs = big ? 4 : 3;
        KineticsDraw.ArticulatedTendril(sb, screenPos, back, new Vector2(-p.Facing * 0.7f, -0.45f),
            segs, big ? 4.5f : 3.5f, 4f, p.Time * 1.9f, 2.4f, in pal, light, p.Scale, p.Opacity, emissiveTip: true);
    }

    private static void DrawHorrorFlamesFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p, bool big)
    {
        var pal = spec.Palette;
        float lift = p.Anticipation * (big ? 8f : 5f);
        Vector2 hand = Anchor(in p, spec.WeaponAnchor, extraY: lift);
        float sz = (big ? 6f : 4f) * (1f + p.Anticipation * 0.5f);

        // Flickering geometric warp-flame pip in raised casting palm
        KineticsDraw.Box(sb, screenPos, hand, (sz + 2f) * p.Scale, (sz + 2f) * p.Scale, KineticsDraw.Lit(pal.Ink, light, p.Opacity));
        KineticsDraw.Box(sb, screenPos, hand, sz * p.Scale, sz * p.Scale, KineticsDraw.Emissive(pal.Accent, 0.85f));
        if (p.Anticipation > 0.35f)
            KineticsDraw.GlintCross(sb, screenPos, hand, big ? 6f : 4f, pal.Accent, pal.AccentHot, p.Anticipation, p.Scale);

        // Pink Horror pre-split fracture line when below 35% HP
        if (big && p.ArmorStage > 0)
        {
            Vector2 mid = Anchor(in p, new Vector2(0f, 22f));
            KineticsDraw.PixelSegment(sb, screenPos, mid - new Vector2(0f, 10f * p.Scale), mid + new Vector2(0f, 10f * p.Scale),
                2f * p.Scale, KineticsDraw.Emissive(pal.Trim, 0.75f));
        }
    }

    private static void DrawNurglingStubsBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);
        float wobble = MathF.Sin(p.Time * 2.6f) * 2f;
        KineticsDraw.Cluster(sb, screenPos, back + new Vector2(0f, wobble * p.Scale), 6f, 6f, in pal, light, p.Facing, p.Scale, p.Opacity);
    }

    private static void DrawNurglingFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        if (p.Anticipation > 0.1f)
        {
            // Bubbling toxic belch tell right before leap
            Vector2 mouth = Anchor(in p, spec.WeaponAnchor, extraX: 2f, extraY: 2f);
            float r = (4f + p.Anticipation * 4f) * p.Scale;
            KineticsDraw.Box(sb, screenPos, mouth, r + 2f, r + 2f, KineticsDraw.Lit(pal.Ink, light, p.Opacity));
            KineticsDraw.Box(sb, screenPos, mouth, r, r, KineticsDraw.Emissive(pal.Accent, 0.9f));
        }
    }

    // =========================================================================
    // TYRANID BIO-FORMS (3)
    // =========================================================================

    private static void DrawGauntTailAndRidgeBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p, bool shooter)
    {
        var pal = spec.Palette;
        Vector2 tailRoot = Anchor(in p, spec.BackAnchor);
        // Whipping counter-balance bio-tail
        KineticsDraw.ArticulatedTendril(sb, screenPos, tailRoot, new Vector2(-p.Facing, -0.15f - (p.Airborne ? 0.35f : 0f)),
            4, 5f, 4f, p.Time * 2.0f, 2.2f, in pal, light, p.Scale, p.Opacity, emissiveTip: p.SpecialFlag);

        // Stepped dorsal chitin plates (one plate pops off when ArmorStage > 0)
        int plates = p.ArmorStage > 0 ? 2 : 3;
        for (int i = 0; i < plates; i++)
        {
            Vector2 plate = Anchor(in p, spec.ShoulderAnchor, extraX: (4f - i * 6f), extraY: (4f - i * 1.5f));
            KineticsDraw.Cluster(sb, screenPos, plate, 6f, 4f, in pal, light, p.Facing, p.Scale, p.Opacity);
        }

        // Synapse link dorsal bio-crest glow (compact crisp diamond)
        if (p.SpecialFlag && shooter)
        {
            Vector2 crest = Anchor(in p, spec.HeadAnchor, extraX: -4f, extraY: 3f);
            KineticsDraw.Box(sb, screenPos, crest, 4f * p.Scale, 4f * p.Scale, KineticsDraw.Emissive(Color.Cyan, 0.85f));
        }
    }

    private static void DrawHormagauntTalonsFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Scything talons cock back before pounce, sweep sharply forward in mid-air
        float swing = p.Airborne ? 0.45f : -0.55f - p.Anticipation * 0.55f;
        Vector2 joint = Anchor(in p, spec.WeaponAnchor, extraX: -p.Anticipation * 3f, extraY: p.Anticipation * 3f);
        Vector2 elbow = joint + new Vector2(p.Facing * 6f, -3f) * p.Scale;
        Vector2 tip = elbow + new Vector2(MathF.Cos(swing) * p.Facing, MathF.Sin(swing)) * (13f * p.Scale);

        KineticsDraw.OutlinedLimb(sb, screenPos, joint, elbow, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Mid, light, p.Opacity),
            KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
        KineticsDraw.OutlinedLimb(sb, screenPos, elbow, tip, 2f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Trim, light, p.Opacity),
            p.Airborne ? KineticsDraw.Emissive(pal.AccentHot, 0.9f) : KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
    }

    private static void DrawTermagantBorerFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        float swell = 1f + p.Anticipation * 0.42f;
        Vector2 sac = Anchor(in p, spec.WeaponAnchor, extraX: -p.ActionPulse * 3f);
        // Bio-borer organism swelling with amber spine-charge before spitting
        KineticsDraw.Cluster(sb, screenPos, sac, 10f * swell, 6f * swell, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);
        if (p.Anticipation > 0.2f)
            KineticsDraw.GlintCross(sb, screenPos, sac + new Vector2(p.Facing * 6f, 0f) * p.Scale,
                3f + p.Anticipation * 3f, pal.Accent, pal.AccentHot, p.Anticipation, p.Scale);
    }

    private static void DrawWarriorChitinAndBladesFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Layered heavy chitin shoulder-carapace (2 overlapping ridge plates)
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor, extraX: -p.Anticipation * 3f);
        KineticsDraw.Cluster(sb, screenPos, sh, p.ArmorStage >= 2 ? 10f : 14f, 8f, in pal, light, p.Facing, p.Scale, p.Opacity);
        if (p.ArmorStage < 2)
            KineticsDraw.Cluster(sb, screenPos, sh + new Vector2(-p.Facing * 2f, -6f) * p.Scale, 10f, 4f,
                in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);

        // Dual bone-scythes raising into X-guard during lunge Alert
        float raise = p.Anticipation * 0.95f - p.ActionPulse * 0.7f;
        Vector2 grip = Anchor(in p, spec.WeaponAnchor, extraX: -p.Anticipation * 4f, extraY: p.Anticipation * 6f);
        Vector2 tip = grip + new Vector2(MathF.Cos(-0.3f - raise) * p.Facing, MathF.Sin(-0.3f - raise)) * (20f * p.Scale);
        KineticsDraw.OutlinedLimb(sb, screenPos, grip, tip, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Trim, light, p.Opacity),
            p.Anticipation > 0.35f ? KineticsDraw.Emissive(pal.AccentHot, 0.92f) : KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
    }

    private static void DrawWarriorChimneysBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);
        // Twin dorsal bio-chimneys
        for (int i = 0; i < 2; i++)
        {
            Vector2 root = back + new Vector2(-p.Facing * (2f + i * 4f), (6f - i * 4f)) * p.Scale;
            Vector2 tip = root + new Vector2(-p.Facing * 6f, -8f) * p.Scale;
            KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 4f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
                KineticsDraw.Lit(pal.Mid, light, p.Opacity), p.Scale);
        }
        // Whipping armored tail
        KineticsDraw.ArticulatedTendril(sb, screenPos, back + new Vector2(0f, 20f * p.Scale),
            new Vector2(-p.Facing, 0.25f), 4, 5.5f, 4f, p.Time * 1.4f, 2.0f, in pal, light, p.Scale, p.Opacity);
    }

    // =========================================================================
    // NECRON CONSTRUCTS (3)
    // =========================================================================

    private static void DrawNecronSpineBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);
        // Rigid stepped necrodermis spine vertebrae (3 crisp metallic tabs)
        for (int i = 0; i < 3; i++)
        {
            Vector2 node = back + new Vector2(-p.Facing * 2f, (i * 6f - 4f)) * p.Scale;
            KineticsDraw.Cluster(sb, screenPos, node, 6f, 4f, in pal, light, p.Facing, p.Scale, p.Opacity);
        }
    }

    private static void DrawNecronWarriorFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Articulated dark-steel shoulder blade
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor);
        KineticsDraw.Cluster(sb, screenPos, sh, p.ArmorStage >= 2 ? 6f : 10f, 6f, in pal, light, p.Facing, p.Scale, p.Opacity);

        // Gauss Flayer barrel with sequential charging emerald conduit rod
        Vector2 root = Anchor(in p, spec.WeaponAnchor, extraX: -p.ActionPulse * 3f);
        Vector2 tip = root + new Vector2(p.Facing * 15f, -1f) * p.Scale;
        KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
            KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);

        // Glowing gauss conduit rod along underside
        float rodCharge = Math.Max(0.35f, p.Anticipation);
        KineticsDraw.PixelSegment(sb, screenPos,
            root + new Vector2(p.Facing * 3f, 2f) * p.Scale,
            root + new Vector2(p.Facing * (4f + 10f * rodCharge), 2f) * p.Scale,
            2f * p.Scale, KineticsDraw.Emissive(pal.Accent, rodCharge));

        if (p.Anticipation > 0.55f)
            KineticsDraw.GlintCross(sb, screenPos, tip, 4f, pal.Accent, pal.AccentHot, p.Anticipation, p.Scale);
    }

    private static void DrawScarabLegsBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // 3 articulated skittering legs per side oscillating in mechanical phase
        Vector2 belly = Anchor(in p, new Vector2(0f, 8f));
        for (int i = -1; i <= 1; i++)
        {
            float osc = MathF.Sin(p.Time * 3.8f + i * 1.6f) * 3f;
            Vector2 root = belly + new Vector2(i * 6f, 0f) * p.Scale;
            Vector2 foot = root + new Vector2(i * 4f + osc, 7f) * p.Scale;
            KineticsDraw.PixelSegment(sb, screenPos, root, foot, 2f * p.Scale, KineticsDraw.Lit(pal.Ink, light, p.Opacity));
            KineticsDraw.Box(sb, screenPos, foot, 2f * p.Scale, 2f * p.Scale, KineticsDraw.Lit(pal.Highlight, light, p.Opacity));
        }
    }

    private static void DrawScarabFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Snapping front mandibles + pulsing emerald optic
        Vector2 front = Anchor(in p, spec.WeaponAnchor);
        float spread = 3f + p.Anticipation * 3f;
        for (int jaw = -1; jaw <= 1; jaw += 2)
        {
            KineticsDraw.PixelSegment(sb, screenPos, front, front + new Vector2(p.Facing * 6f, jaw * spread) * p.Scale,
                2f * p.Scale, KineticsDraw.Lit(pal.Highlight, light, p.Opacity));
        }
        Vector2 eye = Anchor(in p, spec.HeadAnchor);
        KineticsDraw.Box(sb, screenPos, eye, 4f * p.Scale, 4f * p.Scale,
            KineticsDraw.Emissive(pal.Accent, 0.72f + p.Anticipation * 0.28f));
    }

    private static void DrawFlayedTattersBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);
        // Shredded draped skin-tendrils fluttering behind necrodermis frame
        KineticsDraw.ArticulatedTendril(sb, screenPos, back, new Vector2(-p.Facing * 0.5f, 0.9f),
            4, 4.5f, 4f, p.Time * 1.5f, 2.2f, in pal, light, p.Scale, p.Opacity);
        // Subtle phase-cloak edge ticks when semi-invisible (Opacity < 0.75)
        if (p.Opacity < 0.75f && !BattleEffects.Reduced)
        {
            Vector2 edge = Anchor(in p, new Vector2(0f, 24f));
            KineticsDraw.Box(sb, screenPos, edge + new Vector2(p.Facing * 10f, MathF.Sin(p.Time * 3f) * 8f) * p.Scale,
                2f * p.Scale, 8f * p.Scale, KineticsDraw.Emissive(pal.Trim, 0.45f));
        }
    }

    private static void DrawFlayedClawsFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Elongated razor necrodermis finger-claws splaying wide on uncloak Alert
        float splay = p.Anticipation * 0.45f + p.ActionPulse * 0.25f;
        Vector2 wrist = Anchor(in p, spec.WeaponAnchor, extraX: p.Anticipation * 3f, extraY: p.Anticipation * 4f);
        for (int c = -1; c <= 1; c++)
        {
            float ang = c * (0.20f + splay * 0.25f) - p.Anticipation * 0.25f;
            Vector2 tip = wrist + new Vector2(MathF.Cos(ang) * p.Facing, MathF.Sin(ang)) * ((12f + (c == 0 ? 4f : 0f)) * p.Scale);
            KineticsDraw.OutlinedLimb(sb, screenPos, wrist, tip, 2f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity),
                KineticsDraw.Lit(pal.Trim, light, p.Opacity),
                p.Anticipation > 0.3f ? KineticsDraw.Emissive(pal.Accent, 0.9f) : KineticsDraw.Lit(pal.Highlight, light, p.Opacity),
                p.Scale);
        }
    }

    // =========================================================================
    // 6 COMMANDERS — ARTICULATED SILHOUETTES & PHASE TRANSFORMATIONS
    // =========================================================================

    private static void DrawBloodthirsterBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 wingRoot = Anchor(in p, spec.BackAnchor);
        bool rushing = p.BossMove is 0 or 2 && (p.Anticipation > 0.2f || p.ActionPulse > 0.1f);
        float flap = p.Breached ? -0.35f : (rushing ? -0.55f : MathF.Sin(p.Time * 1.45f) * 0.28f);
        float span = (p.BossPhase >= 1 ? 38f : 30f) * p.Scale;

        // Articulated twin leathery/iron wing-ribs framing the rear silhouette
        for (int rib = 0; rib < 2; rib++)
        {
            float a = -2.35f + rib * 0.42f + flap;
            Vector2 dir = new(MathF.Cos(a) * p.Facing, MathF.Sin(a));
            Vector2 elbow = wingRoot + dir * (span * 0.55f);
            Vector2 tip = elbow + new Vector2(-p.Facing * span * 0.55f, (rib == 0 ? -8f : 10f) * p.Scale);

            KineticsDraw.OutlinedLimb(sb, screenPos, wingRoot, elbow, 6f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
                KineticsDraw.Lit(pal.Mid, light, p.Opacity), p.Scale);
            KineticsDraw.OutlinedLimb(sb, screenPos, elbow, tip, 4f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Mid, light, p.Opacity),
                p.BossPhase >= 1 ? KineticsDraw.Emissive(pal.Accent, 0.85f) : KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
        }

        // Phase 1+ Silhouette Evolution: jagged brass trophy-spires + Phase 2 blazing ember-crown
        if (p.BossPhase >= 1)
        {
            Vector2 head = Anchor(in p, spec.HeadAnchor);
            float hornLen = (p.BossPhase >= 2 ? 22f : 15f) * p.Scale;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 hRoot = head + new Vector2(side * 10f * p.Scale, -4f * p.Scale);
                Vector2 hTip = hRoot + new Vector2(side * hornLen * 0.7f, -hornLen);
                KineticsDraw.OutlinedLimb(sb, screenPos, hRoot, hTip, 4f,
                    KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Trim, light, p.Opacity),
                    p.BossPhase >= 2 ? KineticsDraw.Emissive(pal.AccentHot, 0.92f) : KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);
            }
        }
    }

    private static void DrawBloodthirsterFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Segmented brass-trimmed officer war-pauldron (notches progressively on ArmorStage 1/2/3)
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor, extraX: -p.Anticipation * 5f, extraY: p.Anticipation * 3f);
        float shW = p.ArmorStage >= 2 ? 14f : 20f;
        KineticsDraw.Cluster(sb, screenPos, sh, shW, 12f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);
        KineticsDraw.Cluster(sb, screenPos, sh + new Vector2(0f, 10f * p.Scale), shW - 2f, 6f, in pal, light, p.Facing, p.Scale, p.Opacity);

        // Articulated double-bitted Great-Axe: hoists overhead on Telegraph, sweeps on Strike
        float axeAng = p.Anticipation > 0.05f
            ? MathHelper.Lerp(-0.45f, -1.65f, p.Anticipation)
            : (p.ActionPulse > 0.05f ? MathHelper.Lerp(-1.35f, 0.65f, 1f - p.ActionPulse) : -0.35f + MathF.Sin(p.Time) * 0.1f);
        Vector2 grip = Anchor(in p, spec.WeaponAnchor, extraX: -p.Anticipation * 8f, extraY: p.Anticipation * 12f);
        Vector2 dir = new(MathF.Cos(axeAng) * p.Facing, MathF.Sin(axeAng));
        Vector2 blade = grip + dir * (30f * p.Scale);

        KineticsDraw.OutlinedLimb(sb, screenPos, grip - dir * (10f * p.Scale), blade, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);
        KineticsDraw.Cluster(sb, screenPos, blade, 14f, 16f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true, rotation: axeAng * p.Facing);

        if (p.Anticipation > 0.25f || p.BossPhase >= 2)
            KineticsDraw.GlintCross(sb, screenPos, blade, 6f + p.Anticipation * 6f, pal.Accent, pal.AccentHot,
                Math.Max(p.Anticipation, p.BossPhase >= 2 ? 0.65f : 0f), p.Scale);

        // Phase 2 Final Silhouette: exposed molten furnace ribcage across chest
        if (p.BossPhase >= 2)
        {
            Vector2 chest = Anchor(in p, new Vector2(2f, 64f));
            for (int r = -1; r <= 1; r++)
            {
                KineticsDraw.Box(sb, screenPos, chest + new Vector2(0f, r * 6f * p.Scale),
                    (14f - Math.Abs(r) * 4f) * p.Scale, 2f * p.Scale, KineticsDraw.Emissive(pal.AccentHot, 0.88f));
            }
        }
    }

    private static void DrawGreatUncleanBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Phase 1+ Silhouette Evolution: erupting dorsal spore-chimneys & heavy antler rack
        if (p.BossPhase >= 1)
        {
            Vector2 back = Anchor(in p, spec.BackAnchor);
            int chimneys = p.BossPhase >= 2 ? 3 : 2;
            for (int i = 0; i < chimneys; i++)
            {
                Vector2 root = back + new Vector2((i * 12f - 8f) * p.Facing, (12f - i * 4f)) * p.Scale;
                Vector2 tip = root + new Vector2(-p.Facing * 6f, -(14f + p.BossPhase * 4f)) * p.Scale;
                KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 6f,
                    KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
                    KineticsDraw.Lit(pal.Mid, light, p.Opacity), p.Scale);
                KineticsDraw.Box(sb, screenPos, tip, 6f * p.Scale, 4f * p.Scale,
                    KineticsDraw.Emissive(pal.Accent, 0.65f + 0.3f * MathF.Sin(p.Time * 2f + i)));
            }
        }

        // Hanging rot tendrils swaying from back flank
        Vector2 flank = Anchor(in p, spec.BackAnchor, extraY: -18f);
        KineticsDraw.ArticulatedTendril(sb, screenPos, flank, new Vector2(-p.Facing * 0.4f, 1f),
            p.BossPhase >= 1 ? 5 : 4, 6f, 6f, p.Time * 0.9f, 2.8f, in pal, light, p.Scale, p.Opacity, emissiveTip: true);
    }

    private static void DrawGreatUncleanFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Swinging rusted plague-bell censer on articulated pixel chain (swings wider on Move == 2 BlightBuds)
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor);
        float swing = MathF.Sin(p.Time * (1.2f + p.Anticipation * 1.4f)) * (0.35f + p.Anticipation * 0.4f);
        Vector2 chainEnd = sh + new Vector2(MathF.Sin(swing) * 18f, MathF.Cos(swing) * 20f) * p.Scale;
        KineticsDraw.PixelSegment(sb, screenPos, sh, chainEnd, 2f * p.Scale, KineticsDraw.Lit(pal.Ink, light, p.Opacity));
        KineticsDraw.Cluster(sb, screenPos, chainEnd, 12f, 14f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);
        if (p.Anticipation > 0.2f || p.BossPhase >= 1)
            KineticsDraw.Box(sb, screenPos, chainEnd + new Vector2(0f, 4f * p.Scale), 6f * p.Scale, 2f * p.Scale,
                KineticsDraw.Emissive(pal.Accent, 0.85f));

        // Colossal cleaver hoisting high on Leap Slam (Move == 1) anticipation
        float hoist = p.BossMove == 1 ? p.Anticipation * 18f : p.Anticipation * 8f;
        Vector2 grip = Anchor(in p, spec.WeaponAnchor, extraX: -p.Anticipation * 4f, extraY: hoist);
        Vector2 tip = grip + new Vector2(p.Facing * 18f, -(14f + hoist * 0.5f)) * p.Scale;
        KineticsDraw.OutlinedLimb(sb, screenPos, grip, tip, 8f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Trim, light, p.Opacity),
            KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);

        // Phase 2 Final Silhouette: split glowing thoracic ribs across belly
        if (p.BossPhase >= 2)
        {
            Vector2 belly = Anchor(in p, new Vector2(6f, 46f));
            for (int r = -1; r <= 1; r++)
            {
                Vector2 row = belly + new Vector2(0f, r * 8f * p.Scale);
                KineticsDraw.Box(sb, screenPos, row, 18f * p.Scale, 2f * p.Scale, KineticsDraw.Emissive(pal.Accent, 0.82f));
                KineticsDraw.Box(sb, screenPos, row + new Vector2(-8f * p.Scale, 0f), 4f * p.Scale, 4f * p.Scale, KineticsDraw.Lit(pal.Highlight, light, p.Opacity));
                KineticsDraw.Box(sb, screenPos, row + new Vector2(8f * p.Scale, 0f), 4f * p.Scale, 4f * p.Scale, KineticsDraw.Lit(pal.Highlight, light, p.Opacity));
            }
        }
    }

    private static void DrawLordOfChangeBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 root = Anchor(in p, spec.BackAnchor);
        // Pinions fold tightly before Move == 1 Blink, fan majestically on cast, evolve to 6-pinion astral array in Phase 2!
        bool blinking = p.BossMove == 1 && p.Anticipation > 0.1f;
        int pinions = p.BossPhase >= 2 ? 4 : (p.BossPhase >= 1 ? 3 : 2);
        float fold = blinking ? (1f - p.Anticipation * 0.65f) : (p.Breached ? 0.55f : 1f + p.Anticipation * 0.25f);

        for (int i = 0; i < pinions; i++)
        {
            float baseAng = -2.55f + i * 0.42f + MathF.Sin(p.Time * 1.15f + i * 0.5f) * 0.12f;
            float len = (36f - i * 4f) * fold * p.Scale;
            Vector2 tip = root + new Vector2(MathF.Cos(baseAng) * p.Facing, MathF.Sin(baseAng)) * len;
            KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 6f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Mid, light, p.Opacity),
                i == 0 ? KineticsDraw.Lit(pal.Trim, light, p.Opacity) : KineticsDraw.Emissive(pal.Accent, 0.85f), p.Scale);
            KineticsDraw.Cluster(sb, screenPos, tip, 8f, 6f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: i % 2 == 0);
        }

        // Phase 2 Final Silhouette: floating astral third-eye halo behind crown
        if (p.BossPhase >= 2 && !p.Breached)
        {
            Vector2 halo = Anchor(in p, spec.HeadAnchor, extraY: 16f);
            for (int k = 0; k < 4; k++)
            {
                float a = p.Time * 0.9f + k * MathHelper.PiOver2;
                Vector2 pt = halo + a.ToRotationVector2() * (14f * p.Scale);
                KineticsDraw.Box(sb, screenPos, pt, 4f * p.Scale, 4f * p.Scale, KineticsDraw.Emissive(pal.Trim, 0.9f));
            }
            KineticsDraw.GlintCross(sb, screenPos, halo, 6f, pal.Accent, pal.AccentHot, 0.9f, p.Scale);
        }
    }

    private static void DrawLordOfChangeFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Gilded segmented gorget/pauldron collar
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor);
        KineticsDraw.Cluster(sb, screenPos, sh, p.ArmorStage >= 2 ? 12f : 16f, 8f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);

        // Crested Astral Staff with orbiting prism crystal that intensifies on Telegraph
        Vector2 staffBase = Anchor(in p, spec.WeaponAnchor, extraY: -12f + p.Anticipation * 8f);
        Vector2 staffTop = staffBase + new Vector2(p.Facing * 8f, -34f) * p.Scale;
        KineticsDraw.OutlinedLimb(sb, screenPos, staffBase, staffTop, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Trim, light, p.Opacity),
            KineticsDraw.Lit(pal.Highlight, light, p.Opacity), p.Scale);

        float orbSpin = MathF.Sin(p.Time * 2.2f) * 3f * p.Scale;
        KineticsDraw.Cluster(sb, screenPos, staffTop + new Vector2(0f, orbSpin - 4f * p.Scale), 8f, 10f,
            in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: false);
        KineticsDraw.GlintCross(sb, screenPos, staffTop + new Vector2(0f, orbSpin - 4f * p.Scale),
            4f + p.Anticipation * 5f, pal.Accent, pal.AccentHot, 0.65f + p.Anticipation * 0.35f, p.Scale);
    }

    private static void DrawKeeperOfSecretsBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);
        // Twin trailing silk-whip ribbons that lash sharply during Dash (Move 0/1/4)
        int whips = p.BossPhase >= 1 ? 3 : 2;
        float lashSpeed = 1.9f + p.Anticipation * 1.8f + p.ActionPulse * 2.4f;
        for (int i = 0; i < whips; i++)
        {
            Vector2 root = back + new Vector2(-p.Facing * 4f, (i * 8f - 6f)) * p.Scale;
            KineticsDraw.ArticulatedTendril(sb, screenPos, root, new Vector2(-p.Facing * 0.9f, -0.2f + i * 0.25f),
                5, 6.5f, 4f, p.Time * lashSpeed + i * 1.1f, 3.6f, in pal, light, p.Scale, p.Opacity,
                emissiveTip: p.BossPhase >= 1 || p.Anticipation > 0.2f);
        }

        // Phase 2 Final Silhouette: shattered crystalline mirror-fin mantle fanning behind shoulders
        if (p.BossPhase >= 2)
        {
            Vector2 crown = Anchor(in p, spec.HeadAnchor, extraX: -6f, extraY: 4f);
            for (int f = -1; f <= 1; f++)
            {
                Vector2 shard = crown + new Vector2(-p.Facing * 14f + f * 6f, -12f + Math.Abs(f) * 8f) * p.Scale;
                KineticsDraw.Cluster(sb, screenPos, shard, 6f, 14f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true, rotation: f * 0.32f);
                KineticsDraw.Box(sb, screenPos, shard, 2f * p.Scale, 10f * p.Scale, KineticsDraw.Emissive(pal.AccentHot, 0.82f), f * 0.32f);
            }
        }
    }

    private static void DrawKeeperOfSecretsFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Asymmetric barbed silver-violet shoulder fin (flares wider in Phase 1+)
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor, extraX: -p.Anticipation * 4f);
        float finH = (p.BossPhase >= 1 ? 14f : 10f);
        KineticsDraw.Cluster(sb, screenPos, sh, p.ArmorStage >= 2 ? 10f : 14f, finH, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);

        // Twin crescent pincer claws that cross before Rush and snap wide on Strike
        float snap = p.Anticipation * 0.65f + p.ActionPulse * 0.55f;
        Vector2 wrist = Anchor(in p, spec.WeaponAnchor, extraX: p.ActionPulse * 8f - p.Anticipation * 4f, extraY: p.Anticipation * 6f);
        for (int jaw = -1; jaw <= 1; jaw += 2)
        {
            float a = jaw * (0.32f + snap * 0.35f);
            Vector2 tip = wrist + new Vector2(MathF.Cos(a) * p.Facing, MathF.Sin(a)) * (22f * p.Scale);
            KineticsDraw.OutlinedLimb(sb, screenPos, wrist, tip, 4f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Mid, light, p.Opacity),
                snap > 0.3f ? KineticsDraw.Emissive(pal.AccentHot, 0.92f) : KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);
        }

        if (p.Anticipation > 0.25f)
            KineticsDraw.GlintCross(sb, screenPos, wrist + new Vector2(p.Facing * 10f, 0f) * p.Scale,
                5f + p.Anticipation * 5f, pal.Accent, pal.AccentHot, p.Anticipation, p.Scale);
    }

    private static void DrawNecronOverlordBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);

        // Articulated metallic tesserae phase-cloak rippling behind torso
        for (int row = 0; row < 4; row++)
        {
            float wave = MathF.Sin(p.Time * 1.4f - row * 0.6f) * 2.5f;
            Vector2 tile = back + new Vector2(-p.Facing * (6f + row * 3f) + wave, (row * 10f - 4f)) * p.Scale;
            KineticsDraw.Cluster(sb, screenPos, tile, 10f, 6f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: row == 0);
        }

        // Phase 1+ Silhouette Evolution: unfolding dorsal gauss-pylon fins + Phase 2 floating dynasty crown
        if (p.BossPhase >= 1)
        {
            int fins = p.BossPhase >= 2 ? 3 : 2;
            for (int i = 0; i < fins; i++)
            {
                Vector2 root = back + new Vector2(-p.Facing * 4f, -(10f + i * 8f)) * p.Scale;
                Vector2 tip = root + new Vector2(-p.Facing * (18f + i * 4f), -(12f + i * 3f)) * p.Scale;
                KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 4f,
                    KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
                    KineticsDraw.Emissive(pal.Accent, p.Breached ? 0.35f : 0.92f), p.Scale);
            }
        }

        if (p.BossPhase >= 2 && !p.Breached)
        {
            Vector2 crown = Anchor(in p, spec.HeadAnchor, extraY: 14f);
            KineticsDraw.Box(sb, screenPos, crown, 22f * p.Scale, 4f * p.Scale, KineticsDraw.Lit(pal.Trim, light, p.Opacity));
            KineticsDraw.Box(sb, screenPos, crown - new Vector2(0f, 4f * p.Scale), 12f * p.Scale, 2f * p.Scale, KineticsDraw.Emissive(pal.AccentHot, 0.92f));
        }
    }

    private static void DrawNecronOverlordFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Royal segmented gold-trimmed necrodermis pauldrons (detach & hover slightly in Phase 2!)
        float hover = p.BossPhase >= 2 ? 4f + MathF.Sin(p.Time * 2f) * 2f : 0f;
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor, extraX: -hover * 0.5f, extraY: hover);
        KineticsDraw.Cluster(sb, screenPos, sh, p.ArmorStage >= 2 ? 12f : 18f, 10f, in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);
        if (p.BossPhase >= 1)
            KineticsDraw.Box(sb, screenPos, sh + new Vector2(0f, 6f * p.Scale), 12f * p.Scale, 2f * p.Scale,
                KineticsDraw.Emissive(pal.Accent, p.Breached ? 0.3f : 0.88f));

        // Phase Warscythe: locks visibly along sweep angle during Move == 0 Telegraph/Sweep
        float scytheAng = (p.BossMove == 0 && (p.Anticipation > 0.05f || p.ActionPulse > 0.05f))
            ? p.AimAngle
            : (p.Facing > 0 ? -0.55f : MathHelper.Pi + 0.55f);
        Vector2 grip = Anchor(in p, spec.WeaponAnchor, extraY: p.Anticipation * 6f);
        Vector2 dir = scytheAng.ToRotationVector2();
        Vector2 head = grip + dir * (32f * p.Scale);
        Vector2 bladeTip = head + dir.RotatedBy(p.Facing * 1.15f) * (18f * p.Scale);

        KineticsDraw.OutlinedLimb(sb, screenPos, grip - dir * (12f * p.Scale), head, 4f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
            KineticsDraw.Lit(pal.Trim, light, p.Opacity), p.Scale);
        KineticsDraw.OutlinedLimb(sb, screenPos, head, bladeTip, 6f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity),
            KineticsDraw.Emissive(pal.Accent, 0.88f),
            KineticsDraw.Emissive(pal.AccentHot, 0.95f), p.Scale);

        if (p.Anticipation > 0.2f)
            KineticsDraw.GlintCross(sb, screenPos, head, 6f + p.Anticipation * 5f, pal.Accent, pal.AccentHot, p.Anticipation, p.Scale);
    }

    private static void DrawHiveTyrantBack(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        Vector2 back = Anchor(in p, spec.BackAnchor);

        // Twin articulated dorsal bio-chimneys (extend into Phase 1/2 venom spires!)
        float spireBonus = p.BossPhase * 8f;
        for (int i = 0; i < 2; i++)
        {
            Vector2 root = back + new Vector2(-p.Facing * (i * 8f), (6f - i * 6f)) * p.Scale;
            Vector2 tip = root + new Vector2(-p.Facing * (12f + spireBonus * 0.5f), -(18f + spireBonus)) * p.Scale;
            KineticsDraw.OutlinedLimb(sb, screenPos, root, tip, 6f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Shadow, light, p.Opacity),
                KineticsDraw.Lit(pal.Mid, light, p.Opacity), p.Scale);
            if (p.Anticipation > 0.25f || p.BossPhase >= 1)
                KineticsDraw.Box(sb, screenPos, tip, 6f * p.Scale, 4f * p.Scale,
                    KineticsDraw.Emissive(pal.Accent, 0.72f + p.Anticipation * 0.28f));
        }

        // Articulated heavy lash-tail whipping back on Move == 1 Rush anticipation
        Vector2 tailRoot = Anchor(in p, new Vector2(-24f, 44f));
        KineticsDraw.ArticulatedTendril(sb, screenPos, tailRoot, new Vector2(-p.Facing, 0.15f - p.Anticipation * 0.35f),
            p.BossPhase >= 2 ? 6 : 5, 7.5f, 6f, p.Time * 1.5f, 3.2f, in pal, light, p.Scale, p.Opacity,
            emissiveTip: p.BossPhase >= 2);
    }

    private static void DrawHiveTyrantFront(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Layered purple-bone shoulder carapace (flares open in Phase 1+, notched on armor break)
        Vector2 sh = Anchor(in p, spec.ShoulderAnchor, extraX: -p.Anticipation * 5f, extraY: p.BossPhase * 2f);
        float shW = p.ArmorStage >= 2 ? 16f : 22f;
        KineticsDraw.Cluster(sb, screenPos, sh, shW, 12f, in pal, light, p.Facing, p.Scale, p.Opacity);
        if (p.BossPhase >= 1)
        {
            KineticsDraw.Cluster(sb, screenPos, sh + new Vector2(-p.Facing * 4f, -10f) * p.Scale, 14f, 6f,
                in pal, light, p.Facing, p.Scale, p.Opacity, useTrim: true);
        }

        // Giant bone-scythe talon raising sharply on Rush/Volley windup
        float swing = p.Anticipation > 0.05f
            ? MathHelper.Lerp(-0.35f, -1.25f, p.Anticipation)
            : (p.ActionPulse > 0.05f ? MathHelper.Lerp(-1.1f, 0.55f, 1f - p.ActionPulse) : -0.3f);
        Vector2 elbow = Anchor(in p, spec.WeaponAnchor, extraX: -p.Anticipation * 6f, extraY: p.Anticipation * 8f);
        Vector2 tip = elbow + new Vector2(MathF.Cos(swing) * p.Facing, MathF.Sin(swing)) * (32f * p.Scale);
        KineticsDraw.OutlinedLimb(sb, screenPos, elbow, tip, 6f,
            KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Trim, light, p.Opacity),
            p.Anticipation > 0.3f || p.BossPhase >= 2 ? KineticsDraw.Emissive(pal.AccentHot, 0.92f) : KineticsDraw.Lit(pal.Highlight, light, p.Opacity),
            p.Scale);

        // Phase 2 Final Silhouette: jagged bone-crest horn + glowing orange synaptic chest vents
        if (p.BossPhase >= 2)
        {
            Vector2 crest = Anchor(in p, spec.HeadAnchor);
            Vector2 hornTip = crest + new Vector2(p.Facing * 14f, -16f) * p.Scale;
            KineticsDraw.OutlinedLimb(sb, screenPos, crest, hornTip, 4f,
                KineticsDraw.Lit(pal.Ink, light, p.Opacity), KineticsDraw.Lit(pal.Trim, light, p.Opacity),
                KineticsDraw.Emissive(pal.AccentHot, 0.92f), p.Scale);

            Vector2 chest = Anchor(in p, new Vector2(8f, 68f));
            KineticsDraw.Box(sb, screenPos, chest, 8f * p.Scale, 4f * p.Scale, KineticsDraw.Emissive(pal.Accent, 0.88f));
        }
    }

    // =========================================================================
    // SHARED ARMOR-BREAK CRACKS & NECRON REANIMATION LATTICE
    // =========================================================================

    private static void DrawArmorDamageSeam(SpriteBatch sb, Vector2 screenPos, Color light, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        // Compact jagged crack seam across torso/pauldron so armor-break is permanently readable on silhouette
        Vector2 center = Anchor(in p, new Vector2(2f, spec.BodyHeight * 0.56f));
        float span = (spec.IsBoss ? 14f : 6f) * (0.7f + p.ArmorStage * 0.25f) * p.Scale;
        Color seamCol = p.BreakFlash > 0.05f
            ? KineticsDraw.Emissive(pal.AccentHot, 0.95f)
            : (spec.Species == KineticsSpecies.Necron || p.BossPhase >= 1
                ? KineticsDraw.Emissive(pal.Accent, 0.72f)
                : KineticsDraw.Lit(pal.Ink, light, p.Opacity * 0.9f));

        Vector2 a = center + new Vector2(-span * 0.6f, -span * 0.4f);
        Vector2 mid = center + new Vector2(span * 0.1f, 0f);
        Vector2 b = center + new Vector2(span * 0.5f, span * 0.5f);
        KineticsDraw.PixelSegment(sb, screenPos, a, mid, 2f * p.Scale, seamCol);
        KineticsDraw.PixelSegment(sb, screenPos, mid, b, 2f * p.Scale, seamCol);

        // Brief silhouette flare when a Boss evolves phase or an armor plate shears off
        float flare = Math.Max(p.BreakFlash, p.PhaseFlash);
        if (flare > 0.08f)
            KineticsDraw.GlintCross(sb, screenPos, center, (spec.IsBoss ? 12f : 6f) * flare, pal.Accent, pal.AccentHot, flare, p.Scale);
    }

    private static void DrawReanimationLattice(SpriteBatch sb, Vector2 screenPos, in KineticsSpec spec, in KineticsPose p)
    {
        var pal = spec.Palette;
        float k = p.ReanimateFrac;
        int bars = spec.IsBoss ? (BattleEffects.Reduced ? 4 : 7) : (BattleEffects.Reduced ? 3 : 5);
        float w = spec.BodyWidth * 0.85f * p.Scale;
        float h = spec.BodyHeight * p.Scale;

        // Rising horizontal emerald reconstruction scan-bars over silhouette
        for (int i = 0; i < bars; i++)
        {
            float cycle = (p.Time * 0.22f + i / (float)bars) % 1f;
            float y = p.Foot.Y - cycle * h;
            float barW = w * (0.65f + 0.35f * MathF.Sin(cycle * MathHelper.Pi));
            KineticsDraw.Box(sb, screenPos, new Vector2(p.Foot.X, y), barW, 2f * p.Scale,
                KineticsDraw.Emissive(i == 0 ? pal.AccentHot : pal.Accent, k * 0.86f));
        }
    }
}
