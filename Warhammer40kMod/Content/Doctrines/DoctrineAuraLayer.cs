using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Content.Doctrines;

/// <summary>
/// Back-layer 2x2 coarse-pixel doctrine aura rendered behind the Marine's torso, backpack, and helmet
/// so Blood Angels' armored Sanguinary wings and World Eaters' Butcher's Nails aura frame the character
/// with strong silhouette tension and zero face/armor obstruction.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class DoctrineBackAuraLayer : PlayerDrawLayer
{
    private static readonly Color WingInk = new(26, 9, 14);
    private static readonly Color WingCrimDark = new(136, 18, 28);
    private static readonly Color WingCrimMid = new(212, 38, 48);
    private static readonly Color WingGoldDark = new(148, 96, 22);
    private static readonly Color WingGoldMid = new(232, 182, 68);
    private static readonly Color WingGoldBright = new(255, 232, 134);
    private static readonly Color WingDiveFlame = new(255, 128, 62);

    private static readonly Color RageInk = new(24, 9, 12);
    private static readonly Color RageDark = new(126, 18, 24);
    private static readonly Color RageMid = new(216, 40, 42);
    private static readonly Color RageBrass = new(236, 178, 72);

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p == null || !p.active || p.dead || p.ghost || p.invis)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Driving)
            return false;
        var dp = p.GetModPlayer<DoctrinePlayer>();
        if (dp.DivePhase > 0)
            return true;
        return dp.ActiveTicks > 0 && (dp.ActiveArtLegion == LegionId.BloodAngels || dp.ActiveArtLegion == LegionId.WorldEaters);
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (Main.dedServ) return;

        Player p = drawInfo.drawPlayer;
        var dp = p.GetModPlayer<DoctrinePlayer>();
        float grav = p.gravDir;
        Vector2 center = DoctrineAuraPixel.Snap2(p.MountedCenter - Main.screenPosition);
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float alpha = reduced ? 0.86f : 1f;

        if (dp.DivePhase > 0 || (dp.ActiveTicks > 0 && dp.ActiveArtLegion == LegionId.BloodAngels))
        {
            DrawSanguinaryWings(ref drawInfo, p, dp, center, grav, alpha, reduced, flash);
            return;
        }

        if (dp.ActiveTicks > 0 && dp.ActiveArtLegion == LegionId.WorldEaters)
        {
            DrawWorldEatersRageCrests(ref drawInfo, dp, center, grav, alpha, reduced, flash);
        }
    }

    // Articulated Sanguinary Guard armored wings:
    // - DivePhase == 1 (ascent): wide, dynamic open-wing power beat with layered armored feathers
    // - DivePhase == 2 (descent): sharply swept-upward aerodynamic dive mantle ("降落向上收束的铠羽轮廓")
    // - Post-dive ActiveTicks: compact folded gilded shoulder-pinions fading cleanly near expiry
    private static void DrawSanguinaryWings(
        ref PlayerDrawSet d, Player p, DoctrinePlayer dp,
        Vector2 center, float grav, float alpha, bool reduced, float flash)
    {
        bool diving = dp.DivePhase == 2;
        bool ascending = dp.DivePhase == 1;
        float stanceFade = dp.DivePhase > 0 ? 1f : MathHelper.Clamp(dp.ActiveTicks / 24f, 0f, 1f);
        float a = alpha * stanceFade;
        if (a <= 0.04f) return;

        // Compute smooth wing tuck factor: 0 = full open ascent spread, 1 = sharp upward dive tuck
        float tuck;
        float scale;
        float flap;
        if (diving)
        {
            tuck = 1f;
            scale = 1.0f;
            flap = MathF.Sin(Main.GameUpdateCount * 0.42f) * 0.06f;
        }
        else if (ascending)
        {
            // Begin folding smoothly upward as upward velocity approaches apex
            float apexBlend = MathHelper.Clamp((p.velocity.Y * grav + 6f) / 10f, 0f, 0.42f);
            tuck = apexBlend;
            scale = 1.04f;
            flap = MathF.Sin(Main.GameUpdateCount * 0.34f) * 0.22f;
        }
        else
        {
            // Post-dive Red Thirst buff: proud semi-folded gilded shoulder-pinions
            tuck = 0.62f;
            scale = 0.68f;
            flap = MathF.Sin(Main.GameUpdateCount * 0.12f) * 0.07f;
        }

        Color ink = WingInk * a;
        Color crimDark = WingCrimDark * a;
        Color crimMid = WingCrimMid * a;
        Color goldDark = WingGoldDark * a;
        Color goldMid = WingGoldMid * a;
        Color goldHi = WingGoldBright * (a * MathHelper.Lerp(0.72f, 1f, flash));
        Color slipstream = WingDiveFlame * (a * (reduced ? 0.50f : 0.88f) * flash);

        // Anchor behind backpack/shoulders (offset slightly back from facing direction)
        Vector2 spineRoot = center + new Vector2(-p.direction * 2f, -5f * grav);

        const int primaryCount = 5;
        Span<Vector2> spar = stackalloc Vector2[4];
        Span<Vector2> fBase = stackalloc Vector2[primaryCount];
        Span<Vector2> fMid = stackalloc Vector2[primaryCount];
        Span<Vector2> fTip = stackalloc Vector2[primaryCount];
        Span<float> fThick = stackalloc float[primaryCount];

        for (int side = -1; side <= 1; side += 2)
        {
            // Curved articulated wing-spar from shoulder socket -> armored elbow -> outer pinion crest
            // Open ascent: majestic ~50px span per side; Dive tuck: tight upward-swept falcon/angel V-mantle!
            Vector2 root = spineRoot + new Vector2(side * 6f, 0f);
            Vector2 elbowOpen = root + new Vector2(side * 12f, (-11f + flap * 10f) * grav) * scale;
            Vector2 crestOpen = root + new Vector2(side * 24f, (-15f + flap * 18f) * grav) * scale;
            Vector2 tipOpen = root + new Vector2(side * 34f, (-7f + flap * 24f) * grav) * scale;

            // Upward-swept dive tuck silhouette ("降落向上收束的铠羽轮廓"):
            // anchors cleanly behind shoulders (±8..22px) and sweeps steeply upward without touching face!
            Vector2 elbowTuck = root + new Vector2(side * 7f, (-12f + flap * 4f) * grav) * scale;
            Vector2 crestTuck = root + new Vector2(side * 13f, (-23f + flap * 7f) * grav) * scale;
            Vector2 tipTuck = root + new Vector2(side * 18f, (-33f + flap * 9f) * grav) * scale;

            spar[0] = root;
            spar[1] = Vector2.Lerp(elbowOpen, elbowTuck, tuck);
            spar[2] = Vector2.Lerp(crestOpen, crestTuck, tuck);
            spar[3] = Vector2.Lerp(tipOpen, tipTuck, tuck);

            // 5 sculpted overlapping armored primary feathers fanning cleanly from the wing-spar
            for (int f = 0; f < primaryCount; f++)
            {
                float u = f / (float)(primaryCount - 1); // 0 = outer longest pinion, 1 = inner lower pinion
                Vector2 attach = u < 0.35f
                    ? Vector2.Lerp(spar[3], spar[2], u / 0.35f)
                    : Vector2.Lerp(spar[2], spar[1], (u - 0.35f) / 0.65f);

                // Open pose: thick overlapping downward-swept fan; Tuck pose: sharp upward-swept aerodynamic pinions!
                float openAng = MathHelper.Lerp(0.18f, 1.18f, u) + flap * (0.40f - u * 0.14f);
                float tuckAng = MathHelper.Lerp(-1.18f, -0.82f, u) + flap * 0.12f;
                float localAng = MathHelper.Lerp(openAng, tuckAng, tuck);
                Vector2 dir = new(side * MathF.Cos(localAng), MathF.Sin(localAng) * grav);

                float len = MathHelper.Lerp(21f, 12f, u) * scale * MathHelper.Lerp(1.0f, 0.78f, tuck);
                Vector2 bend = new Vector2(-side * 2f, (tuck > 0.65f ? -2f : 4f) * grav);

                fBase[f] = attach;
                fMid[f] = attach + dir * (len * 0.56f) + bend * 0.4f;
                fTip[f] = attach + dir * len + bend;
                fThick[f] = f <= 1 ? 6f : 4f;
            }

            // Inner covert plumage ridge connecting shoulder to primary roots (ensures solid thickness, zero gap!)
            Vector2 covertA = Vector2.Lerp(spar[0], spar[1], 0.5f) + new Vector2(0f, 4f * grav);
            Vector2 covertB = Vector2.Lerp(spar[1], spar[2], 0.6f) + new Vector2(0f, (tuck > 0.65f ? 2f : 6f) * grav);

            // Pass 0: Unified dark ink outline for entire wing (covert + all 5 armored feathers + spar)
            DoctrineAuraPixel.PlotTapered(ref d, covertA, covertB, 6f, 6f, 2f, ink);
            for (int f = primaryCount - 1; f >= 0; f--)
            {
                DoctrineAuraPixel.PlotTapered(ref d, fBase[f], fMid[f], fThick[f], fThick[f] - 1f, 2f, ink);
                DoctrineAuraPixel.PlotTapered(ref d, fMid[f], fTip[f], fThick[f] - 1f, 2f, 2f, ink);
            }
            for (int s = 0; s < 3; s++)
                DoctrineAuraPixel.PlotTapered(ref d, spar[s], spar[s + 1], 8f - s, 7f - s, 2f, ink);

            // Pass 1: Deep Sanguinary crimson armored feather base + covert plumage + dark gold wing-spar
            DoctrineAuraPixel.PlotTapered(ref d, covertA, covertB, 6f, 6f, 0f, crimDark);
            for (int f = primaryCount - 1; f >= 0; f--)
            {
                DoctrineAuraPixel.PlotTapered(ref d, fBase[f], fMid[f], fThick[f], fThick[f] - 1f, 0f, crimDark);
                DoctrineAuraPixel.PlotTapered(ref d, fMid[f], fTip[f], fThick[f] - 1f, 2f, 0f, crimDark);
            }
            for (int s = 0; s < 3; s++)
                DoctrineAuraPixel.PlotTapered(ref d, spar[s], spar[s + 1], 8f - s, 7f - s, 0f, goldDark);

            // Pass 2: Vivid crimson feather vanes + burnished gold leading-edge quills & upper spar armor
            DoctrineAuraPixel.PlotBar(ref d, covertA, covertB, 2f, 0f, crimMid);
            for (int f = primaryCount - 1; f >= 0; f--)
            {
                Vector2 litShift = new(0f, -2f * grav);
                Color vaneCol = f == 0 ? goldMid : crimMid;
                DoctrineAuraPixel.PlotTapered(ref d, fBase[f] + litShift, fMid[f] + litShift, MathF.Max(2f, fThick[f] - 2f), 2f, 0f, vaneCol);
                DoctrineAuraPixel.PlotTapered(ref d, fMid[f], fTip[f], 2f, 2f, 0f, f <= 1 ? goldMid : crimMid);
            }
            for (int s = 0; s < 3; s++)
                DoctrineAuraPixel.PlotTapered(ref d, spar[s] + new Vector2(0f, -2f * grav), spar[s + 1] + new Vector2(0f, -2f * grav), 4f, 4f, 0f, goldMid);

            // Pass 3: Specular gilded quill tips + dive meteor slipstream lip during DivePhase == 2
            DoctrineAuraPixel.PlotBar(ref d, spar[1] + new Vector2(0f, -2f * grav), spar[3] + new Vector2(0f, -2f * grav), 2f, 0f, goldHi);
            for (int f = 0; f < 3; f++)
                DoctrineAuraPixel.Box(ref d, fTip[f], 2f, 2f, f == 0 ? goldHi : WingGoldMid * a);

            if (diving)
            {
                // Sharp meteor dive slipstream streaks hugging the upward-tucked outer wing crest
                Vector2 streakA = spar[2] + new Vector2(side * 4f, -2f * grav);
                Vector2 streakB = spar[3] + new Vector2(side * 4f, -10f * grav);
                DoctrineAuraPixel.PlotBar(ref d, streakA, streakB, 2f, 0f, slipstream);
                DoctrineAuraPixel.Box(ref d, spar[3] + new Vector2(0f, -4f * grav), 2f, 4f, goldHi);
            }
        }
    }

    // Flanking jagged Butcher's Nails crimson-brass battle-crests behind shoulders (replaces flat vertical sticks)
    private static void DrawWorldEatersRageCrests(
        ref PlayerDrawSet d, DoctrinePlayer dp, Vector2 center, float grav, float alpha, bool reduced, float flash)
    {
        float fade = MathHelper.Clamp(dp.ActiveTicks / 24f, 0f, 1f);
        float a = alpha * fade;
        if (a <= 0.04f) return;

        float pulse = MathF.Sin(Main.GameUpdateCount * 0.24f);
        float flare = 2f * pulse;
        Color ink = RageInk * (a * 0.90f);
        Color dark = RageDark * a;
        Color mid = RageMid * a;
        Color hot = RageBrass * (a * MathHelper.Lerp(0.65f, 1f, flash));

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 lo = center + new Vector2(side * (20f + flare), 14f * grav);
            Vector2 midPt = center + new Vector2(side * (26f + flare), -2f * grav);
            Vector2 hi = center + new Vector2(side * (22f + flare), -22f * grav);
            Vector2 spur = center + new Vector2(side * (32f + flare), -12f * grav);

            // Unified ink outline
            DoctrineAuraPixel.PlotTapered(ref d, lo, midPt, 4f, 6f, 2f, ink);
            DoctrineAuraPixel.PlotTapered(ref d, midPt, hi, 6f, 2f, 2f, ink);
            if (!reduced)
                DoctrineAuraPixel.PlotTapered(ref d, midPt, spur, 4f, 2f, 2f, ink);

            // 3-tier crimson-brass rage blades
            DoctrineAuraPixel.PlotTapered(ref d, lo, midPt, 4f, 6f, 0f, dark);
            DoctrineAuraPixel.PlotTapered(ref d, midPt, hi, 6f, 2f, 0f, mid);
            if (!reduced)
                DoctrineAuraPixel.PlotTapered(ref d, midPt, spur, 4f, 2f, 0f, dark);

            DoctrineAuraPixel.PlotBar(ref d, midPt, hi, 2f, 0f, hot);
            DoctrineAuraPixel.Box(ref d, hi, 2f, 2f, hot);
        }
    }
}

/// <summary>
/// Foreground/flank 2x2 coarse-pixel doctrine aura for Iron Hands Servo-Turret Drones,
/// Black Templars overhead Maltese Iron Halo, Imperial Fists fortified bastion stance pedestal,
/// and subtle non-obstructing tactical flank sigils.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class DoctrineAuraLayer : PlayerDrawLayer
{
    private static readonly Color SteelInk = new(14, 18, 26);
    private static readonly Color SteelDark = new(46, 54, 66);
    private static readonly Color SteelMid = new(118, 130, 148);
    private static readonly Color SteelBright = new(204, 216, 232);
    private static readonly Color OpticCyan = new(96, 214, 255);
    private static readonly Color OpticCore = new(234, 254, 255);

    private static readonly Color TemplarInk = new(14, 15, 24);
    private static readonly Color TemplarIvory = new(236, 240, 248);
    private static readonly Color TemplarGoldDark = new(156, 108, 24);
    private static readonly Color TemplarGoldBright = new(255, 224, 108);

    private static readonly Color FistInk = new(20, 18, 24);
    private static readonly Color FistIron = new(48, 52, 64);
    private static readonly Color FistGoldDark = new(152, 108, 22);
    private static readonly Color FistGoldMid = new(226, 174, 42);
    private static readonly Color FistGoldHot = new(255, 232, 128);

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.FrontAccFront);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p == null || !p.active || p.dead || p.ghost || p.invis)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Driving)
            return false;
        var dp = p.GetModPlayer<DoctrinePlayer>();
        return dp.ActiveTicks > 0 && dp.DivePhase == 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (Main.dedServ) return;

        Player p = drawInfo.drawPlayer;
        var dp = p.GetModPlayer<DoctrinePlayer>();
        if (dp.ActiveTicks <= 0 || dp.DivePhase > 0)
            return;

        LegionId id = dp.ActiveArtLegion;
        // Blood Angels wings and World Eaters flank crests render cleanly on DoctrineBackAuraLayer.
        if (id == LegionId.BloodAngels || id == LegionId.WorldEaters)
            return;

        LegionProfile profile = LegionCatalog.Get(id);
        float grav = p.gravDir;
        Vector2 center = DoctrineAuraPixel.Snap2(p.MountedCenter - Main.screenPosition);
        float t = Main.GameUpdateCount * 0.1f;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float fade = MathHelper.Clamp(dp.ActiveTicks / 24f, 0f, 1f);
        float alpha = (reduced ? 0.80f : 0.96f) * fade;
        if (alpha <= 0.04f) return;

        switch (id)
        {
            case LegionId.IronHands:
                DrawIronHandsServoDrones(ref drawInfo, p, center, grav, t, alpha, reduced, flash);
                break;

            case LegionId.BlackTemplars:
                DrawBlackTemplarsIronHalo(ref drawInfo, center, grav, t, alpha, flash);
                break;

            case LegionId.ImperialFists:
                DrawImperialFistsBastionPedestal(ref drawInfo, center, grav, alpha, flash);
                break;

            default:
                DrawTacticalFlankSigils(ref drawInfo, profile, center, grav, t, alpha, reduced, flash);
                break;
        }
    }

    // Articulated 2x2 Mechanicus Servo-Turret Gun-Drones hovering at exact turret firing offsets (±34, -24)
    private static void DrawIronHandsServoDrones(
        ref PlayerDrawSet d, Player p, Vector2 center, float grav, float t, float alpha, bool reduced, float flash)
    {
        int faceDir = p.direction >= 0 ? 1 : -1;
        Color ink = SteelInk * alpha;
        Color dark = SteelDark * alpha;
        Color mid = SteelMid * alpha;
        Color bright = SteelBright * alpha;
        Color optic = OpticCyan * (alpha * MathHelper.Lerp(0.70f, 1f, flash));
        Color core = OpticCore * (alpha * MathHelper.Lerp(0.60f, 1f, flash));

        for (int side = -1; side <= 1; side += 2)
        {
            float bob = MathF.Round(MathF.Sin(t + side * 1.3f) * 2f) * 2f;
            Vector2 pos = DoctrineAuraPixel.Snap2(center + new Vector2(side * 34f, (-24f + bob) * grav));
            float thrusterPulse = ((Main.GameUpdateCount / 4 + (side > 0 ? 1 : 0)) & 1) == 0 ? 6f : 4f;

            // --- Pass 0: Unified dark ink chassis silhouette (beveled dome + lower mount + gun barrel + dorsal fin) ---
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, -6f * grav), 10f, 4f, ink);               // top antenna/fin cap
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, -2f * grav), 16f, 8f, ink);               // main octagonal hull
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, 4f * grav), 12f, 6f, ink);                // underside thruster collar
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(faceDir * 9f, 2f * grav), 10f, 6f, ink);      // forward autogun barrel

            // --- Pass 1: Dark gunmetal armored hull & lower carriage ---
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, -2f * grav), 12f, 6f, dark);
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, 3f * grav), 8f, 4f, dark);
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(faceDir * 8f, 2f * grav), 8f, 2f, dark);

            // --- Pass 2: Brushed steel armored carapace dome + dorsal sensor mast + gun shroud ---
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(-faceDir * 2f, -3f * grav), 8f, 4f, mid);
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(-faceDir * 2f, -5f * grav), 6f, 2f, bright);  // top specular bevel
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(faceDir * 11f, 2f * grav), 2f, 2f, bright);   // steel muzzle tip

            // --- Pass 3: Glowing cyan Mechanicus optic eye & anti-grav repulsor vent ---
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(faceDir * 3f, -2f * grav), 4f, 4f, optic);
            DoctrineAuraPixel.Box(ref d, pos + new Vector2(faceDir * 4f, -2f * grav), 2f, 2f, core);

            if (!reduced)
            {
                DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, 7f * grav), 4f, thrusterPulse, optic * 0.78f);
                DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, 6f * grav), 2f, 2f, core * 0.9f);
            }
            else
            {
                DoctrineAuraPixel.Box(ref d, pos + new Vector2(0f, 6f * grav), 4f, 2f, optic * 0.65f);
            }
        }
    }

    // Crisp notched 8-point Maltese Cross & Iron Halo floating well clear above the helmet
    private static void DrawBlackTemplarsIronHalo(
        ref PlayerDrawSet d, Vector2 center, float grav, float t, float alpha, float flash)
    {
        float bob = MathF.Round(MathF.Sin(t) * 1.5f) * 2f;
        Vector2 top = DoctrineAuraPixel.Snap2(center + new Vector2(0f, (-40f + bob) * grav));

        Color ink = TemplarInk * alpha;
        Color ivory = TemplarIvory * alpha;
        Color goldDark = TemplarGoldDark * alpha;
        Color goldHi = TemplarGoldBright * (alpha * MathHelper.Lerp(0.72f, 1f, flash));

        // Flanking Iron Halo half-brackets framing the cross
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 b = top + new Vector2(side * 12f, 0f);
            DoctrineAuraPixel.Box(ref d, b, 6f, 10f, ink);
            DoctrineAuraPixel.Box(ref d, b, 2f, 6f, goldDark);
            DoctrineAuraPixel.Box(ref d, b + new Vector2(0f, -2f * grav), 2f, 2f, goldHi);
        }

        // Unified dark ink outline for flared Maltese Cross (8-point notched arm tips)
        DoctrineAuraPixel.Box(ref d, top, 10f, 20f, ink);
        DoctrineAuraPixel.Box(ref d, top, 20f, 10f, ink);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(0f, -8f * grav), 14f, 6f, ink);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(0f, 8f * grav), 14f, 6f, ink);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(-8f, 0f), 6f, 14f, ink);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(8f, 0f), 6f, 14f, ink);

        // Ivory-white flared cross arms with crisp center-edge notches
        DoctrineAuraPixel.Box(ref d, top, 4f, 14f, ivory);
        DoctrineAuraPixel.Box(ref d, top, 14f, 4f, ivory);
        // Flared notched wing-tips on all 4 arms
        DoctrineAuraPixel.Box(ref d, top + new Vector2(-4f, -8f * grav), 4f, 2f, ivory);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(4f, -8f * grav), 4f, 2f, ivory);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(-4f, 8f * grav), 4f, 2f, ivory);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(4f, 8f * grav), 4f, 2f, ivory);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(-8f, -4f * grav), 2f, 4f, ivory);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(-8f, 4f * grav), 2f, 4f, ivory);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(8f, -4f * grav), 2f, 4f, ivory);
        DoctrineAuraPixel.Box(ref d, top + new Vector2(8f, 4f * grav), 2f, 4f, ivory);

        // Golden central vow boss
        DoctrineAuraPixel.Box(ref d, top, 6f, 6f, goldDark);
        DoctrineAuraPixel.Box(ref d, top, 2f, 2f, goldHi);
    }

    // Castellated golden-and-iron fortified stance pedestal hugging the boot line
    private static void DrawImperialFistsBastionPedestal(
        ref PlayerDrawSet d, Vector2 center, float grav, float alpha, float flash)
    {
        Vector2 foot = DoctrineAuraPixel.Snap2(center + new Vector2(0f, 22f * grav));
        Color ink = FistInk * alpha;
        Color iron = FistIron * alpha;
        Color goldDark = FistGoldDark * alpha;
        Color goldMid = FistGoldMid * alpha;
        Color goldHot = FistGoldHot * (alpha * MathHelper.Lerp(0.72f, 1f, flash));

        // Unified ink outline: stepped base slab + twin flank fortress merlons
        DoctrineAuraPixel.Box(ref d, foot, 44f, 8f, ink);
        DoctrineAuraPixel.Box(ref d, foot + new Vector2(-20f, -4f * grav), 10f, 10f, ink);
        DoctrineAuraPixel.Box(ref d, foot + new Vector2(20f, -4f * grav), 10f, 10f, ink);

        // Gunmetal structural foundation
        DoctrineAuraPixel.Box(ref d, foot + new Vector2(0f, 1f * grav), 40f, 4f, iron);

        // Imperial Gold castellated parapet & raised flank merlons
        DoctrineAuraPixel.Box(ref d, foot + new Vector2(0f, -1f * grav), 36f, 2f, goldMid);
        for (int side = -1; side <= 1; side += 2)
        {
            DoctrineAuraPixel.Box(ref d, foot + new Vector2(side * 20f, -4f * grav), 6f, 6f, goldDark);
            DoctrineAuraPixel.Box(ref d, foot + new Vector2(side * 20f, -5f * grav), 4f, 4f, goldMid);
            DoctrineAuraPixel.Box(ref d, foot + new Vector2(side * 20f, -6f * grav), 2f, 2f, goldHot);
        }
        DoctrineAuraPixel.Box(ref d, foot + new Vector2(0f, -1f * grav), 14f, 2f, goldHot);
    }

    // Refined 2x2 ink-outlined diamond relic-wisps orbiting cleanly outside the head/face zone
    private static void DrawTacticalFlankSigils(
        ref PlayerDrawSet d, LegionProfile profile, Vector2 center, float grav, float t, float alpha, bool reduced, float flash)
    {
        Color ink = new Color(14, 14, 22) * (alpha * 0.90f);
        Color body = profile.Secondary * alpha;
        Color core = Color.Lerp(profile.Accent, Color.White, reduced ? 0.15f : 0.45f) * (alpha * MathHelper.Lerp(0.68f, 1f, flash));

        for (int i = 0; i < 2; i++)
        {
            float a = t + i * MathHelper.Pi;
            float ox = MathF.Cos(a) * 26f;
            float oy = (MathF.Sin(a) * 7f - 18f) * grav;

            // Never obscure the helmet/face when passing across center-front
            if (MathF.Abs(ox) < 12f && MathF.Sin(a) > 0f)
                continue;

            Vector2 orb = DoctrineAuraPixel.Snap2(center + new Vector2(ox, oy));
            // Crisp stepped diamond silhouette (ink outline -> body -> bright core)
            DoctrineAuraPixel.Box(ref d, orb, 10f, 6f, ink);
            DoctrineAuraPixel.Box(ref d, orb, 6f, 10f, ink);
            DoctrineAuraPixel.Box(ref d, orb, 6f, 2f, body);
            DoctrineAuraPixel.Box(ref d, orb, 2f, 6f, body);
            DoctrineAuraPixel.Box(ref d, orb, 2f, 2f, core);
        }
    }
}

/// <summary>
/// Shared zero-allocation 2x2 coarse-pixel DrawData helpers for Doctrine player aura layers.
/// </summary>
internal static class DoctrineAuraPixel
{
    internal static Vector2 Snap2(Vector2 p)
        => new(MathF.Floor(p.X * 0.5f) * 2f, MathF.Floor(p.Y * 0.5f) * 2f);

    private static float SnapEven(float v) => MathF.Max(2f, MathF.Round(v * 0.5f) * 2f);

    internal static void Box(ref PlayerDrawSet d, Vector2 screenCenter, float w, float h, Color color)
    {
        if (color.A == 0 || w < 2f || h < 2f) return;
        float sw = SnapEven(w);
        float sh = SnapEven(h);
        Vector2 topLeft = Snap2(screenCenter - new Vector2(sw * 0.5f, sh * 0.5f));
        d.DrawDataCache.Add(new DrawData(
            TextureAssets.MagicPixel.Value,
            topLeft,
            new Rectangle(0, 0, 1, 1),
            color,
            0f,
            Vector2.Zero,
            new Vector2(sw, sh),
            SpriteEffects.None,
            0));
    }

    internal static void PlotBar(ref PlayerDrawSet d, Vector2 a, Vector2 b, float thick, float pad, Color color)
    {
        if (color.A == 0 || thick <= 0f) return;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float size = SnapEven(thick) + pad * 2f;

        if (dist < 2f)
        {
            Box(ref d, a, size, size, color);
            return;
        }

        float stepLen = MathF.Max(2.5f, SnapEven(thick) * 0.62f);
        int steps = Math.Clamp((int)MathF.Ceiling(dist / stepLen), 1, 14);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Box(ref d, new Vector2(a.X + dx * t, a.Y + dy * t), size, size, color);
        }
    }

    internal static void PlotTapered(ref PlayerDrawSet d, Vector2 a, Vector2 b, float thickA, float thickB, float pad, Color color)
    {
        if (color.A == 0) return;
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        float minT = MathF.Max(2f, MathF.Min(thickA, thickB));

        if (dist < 2f)
        {
            float sz = SnapEven(MathF.Max(thickA, thickB)) + pad * 2f;
            Box(ref d, a, sz, sz, color);
            return;
        }

        float stepLen = MathF.Max(2.5f, minT * 0.65f);
        int steps = Math.Clamp((int)MathF.Ceiling(dist / stepLen), 1, 14);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float sz = SnapEven(MathHelper.Lerp(thickA, thickB, t)) + pad * 2f;
            Box(ref d, new Vector2(a.X + dx * t, a.Y + dy * t), sz, sz, color);
        }
    }
}
