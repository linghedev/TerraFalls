using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// Procedural 2x2 pixel-snapped renderer for the Siege Colossus, Industrial Drydock Gantry,
// Stationed Sentry, and Combat Targeting Overlays.
// Uses PlayerDrawSet.DrawDataCache strictly (zero SpriteBatch.Begin/End calls).
internal static class ColossusMechArt
{
    private readonly struct TitanPalette
    {
        public readonly Color SteelDark;
        public readonly Color SteelMid;
        public readonly Color SteelLight;
        public readonly Color BgSteelDark;
        public readonly Color BgSteelMid;
        public readonly Color BgSteelLight;
        public readonly Color GoldDark;
        public readonly Color GoldMid;
        public readonly Color GoldBright;
        public readonly Color BgGoldDark;
        public readonly Color BgGoldMid;
        public readonly Color CrimDark;
        public readonly Color CrimMid;
        public readonly Color CrimLight;
        public readonly Color BgCrimDark;
        public readonly Color BgCrimMid;
        public readonly Color BgCrimLight;

        public TitanPalette(Color worldLight)
        {
            SteelDark = Shade(ColossusData.SteelDark, worldLight);
            SteelMid = Shade(ColossusData.SteelMid, worldLight);
            SteelLight = Shade(ColossusData.SteelLight, worldLight);

            BgSteelDark = Shade(ColossusData.SteelDark * 0.72f, worldLight);
            BgSteelMid = Shade(ColossusData.SteelMid * 0.72f, worldLight);
            BgSteelLight = Shade(ColossusData.SteelLight * 0.74f, worldLight);

            GoldDark = Shade(ColossusData.GoldDark, worldLight);
            GoldMid = Shade(ColossusData.GoldMid, worldLight);
            GoldBright = Shade(ColossusData.GoldBright, worldLight);
            BgGoldDark = Shade(ColossusData.GoldDark * 0.74f, worldLight);
            BgGoldMid = Shade(ColossusData.GoldMid * 0.74f, worldLight);

            CrimDark = Shade(ColossusData.CrimsonDark, worldLight);
            CrimMid = Shade(ColossusData.CrimsonMid, worldLight);
            CrimLight = Shade(ColossusData.CrimsonLight, worldLight);
            BgCrimDark = Shade(ColossusData.CrimsonDark * 0.72f, worldLight);
            BgCrimMid = Shade(ColossusData.CrimsonMid * 0.72f, worldLight);
            BgCrimLight = Shade(ColossusData.CrimsonLight * 0.74f, worldLight);
        }
    }

    internal static void Box(List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color, float rot = 0f) =>
        ColossusPlating.Box(cache, worldCenter, w, h, color, rot);

    internal static void Segment(List<DrawData> cache, Vector2 from, Vector2 to, float thickness, Color color) =>
        ColossusPlating.Segment(cache, from, to, thickness, color);

    internal static void OutlinedBar(List<DrawData> cache, Vector2 from, Vector2 to, float thickness, Color fill, Color highlight) =>
        ColossusPlating.OutlinedBar(cache, from, to, thickness, fill, highlight);

    internal static void Plate(List<DrawData> cache, Vector2 center, float w, float h, Color dark, Color mid, Color light, float rot = 0f) =>
        ColossusPlating.Plate(cache, center, w, h, dark, mid, light, rot);

    internal static void Ring(List<DrawData> cache, Vector2 center, float radius, Color color, float thickness = 2f, int edges = 16, float start = 0f, float span = MathHelper.TwoPi) =>
        ColossusPlating.Ring(cache, center, radius, color, thickness, edges, start, span);

    internal static void GroundBrackets(List<DrawData> cache, Vector2 groundCenter, float halfW, float height, Color color) =>
        ColossusPlating.GroundBrackets(cache, groundCenter, halfW, height, color);

    private static Color Shade(Color baseCol, Color lightCol)
    {
        float r = MathHelper.Lerp(lightCol.R / 255f, 1f, 0.56f);
        float g = MathHelper.Lerp(lightCol.G / 255f, 1f, 0.56f);
        float b = MathHelper.Lerp(lightCol.B / 255f, 1f, 0.56f);
        return new Color((int)(baseCol.R * r), (int)(baseCol.G * g), (int)(baseCol.B * b), baseCol.A);
    }

    private static Color SampleMechLight(Vector2 footWorld)
    {
        Color footLight = Lighting.GetColor(footWorld.ToTileCoordinates());
        Color torsoLight = Lighting.GetColor((footWorld - new Vector2(0f, 112f)).ToTileCoordinates());
        return new Color(
            Math.Max(footLight.R, torsoLight.R),
            Math.Max(footLight.G, torsoLight.G),
            Math.Max(footLight.B, torsoLight.B),
            255);
    }

    // Draws the complete or partially assembled towering Siege Colossus (~252px tall at Stage 4).
    // builtStage: 0 = blueprint/footings, 1 = legs+pelvis, 2 = +torso/reactor, 3 = +weapons, 4 = complete.
    internal static void DrawTitan(
        List<DrawData> cache,
        Vector2 footWorld,
        int facing,
        Vector2 aimWorld,
        float walkPhase,
        float speedNorm,
        bool airborne,
        float landSquashRatio,
        float armRecoil,
        float shoulderRecoil,
        int heat,
        ColossusSiegePhase siegePhase,
        int siegeTicks,
        bool overheated,
        int builtStage,
        bool descending,
        float descentProgress,
        bool stationed,
        float hullRatio = 1f,
        int ventTicks = 0,
        int muzzleFlash = 0)
    {
        Vector2 footAnchor = ColossusPlating.Snap2(footWorld);
        TitanPalette pal = new(SampleMechLight(footAnchor));

        // Stage 0 blueprint silhouette & industrial footing clamps inside drydock.
        if (builtStage <= 0)
        {
            DrawStageZeroBlueprint(cache, footAnchor, pal);
            return;
        }

        // Procedural body articulation: stride bob, landing squash, siege brace squat, recoil kickback.
        bool bracing = siegePhase is ColossusSiegePhase.Charging or ColossusSiegePhase.Firing;
        float squashY = MathF.Sin(MathHelper.Clamp(landSquashRatio, 0f, 1f) * MathHelper.Pi) * 14f;
        float braceY = bracing ? 10f : 0f;
        float strideBob = (!airborne && MathF.Abs(speedNorm) > 0.08f)
            ? MathF.Abs(MathF.Sin(walkPhase)) * 5.5f * MathF.Min(1f, MathF.Abs(speedNorm))
            : 0f;
        float torsoKickX = -facing * (shoulderRecoil * 14f + armRecoil * 4f);
        float torsoKickY = squashY + braceY - strideBob + shoulderRecoil * 4f;

        Vector2 pelvis = ColossusPlating.Snap2(footAnchor + new Vector2(torsoKickX * 0.45f, -108f + torsoKickY));
        Vector2 torsoCenter = ColossusPlating.Snap2(pelvis + new Vector2(torsoKickX * 0.55f + facing * speedNorm * 5f, -58f));

        // Compute articulated leg joints (reverse-joint heavy industrial war-machine legs).
        ComputeLeg(footAnchor, pelvis, facing, walkPhase + MathHelper.Pi, speedNorm, airborne, bracing, descending, isFront: false,
            out Vector2 backHip, out Vector2 backKnee, out Vector2 backAnkle, out Vector2 backFoot);
        ComputeLeg(footAnchor, pelvis, facing, walkPhase, speedNorm, airborne, bracing, descending, isFront: true,
            out Vector2 frontHip, out Vector2 frontKnee, out Vector2 frontAnkle, out Vector2 frontFoot);

        bool damaged = hullRatio < 0.70f;
        bool critical = hullRatio < 0.35f;

        // 1. REAR LEG (darkened depth cluster: piston-backed knee, thick segmented greaves, stepped-toe heavy foot)
        DrawLeg(cache, backHip, backKnee, backAnkle, backFoot, facing,
            pal.BgSteelDark, pal.BgSteelMid, pal.BgSteelLight,
            pal.BgCrimDark, pal.BgCrimMid, pal.BgCrimLight,
            pal.BgGoldDark, pal.BgGoldMid, damaged: false);

        // 2. REAR SEGMENTED HIP GUARD (over back hip)
        DrawHipGuard(cache, backHip, facing, sway: 0f,
            pal.BgSteelDark, pal.BgSteelMid, pal.BgCrimDark, pal.BgCrimMid, pal.BgCrimLight,
            pal.BgGoldDark, pal.BgGoldMid, damaged: false);

        // 3. HEAVY PELVIS CHASSIS, ARMORED WAIST TURRET COLUMN & CENTRAL CODPIECE BASTION (Stage 1+)
        DrawPelvisAndWaist(cache, pelvis, torsoCenter, facing, builtStage, pal, damaged);

        // 4. FRONT LEG (bright foreground cluster)
        DrawLeg(cache, frontHip, frontKnee, frontAnkle, frontFoot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight,
            pal.CrimDark, pal.CrimMid, pal.CrimLight,
            pal.GoldDark, pal.GoldBright, damaged);

        // 5. FRONT SEGMENTED HIP GUARD / THIGH TASSET (overlaps front hip organically)
        float hipSway = (!airborne && MathF.Abs(speedNorm) > 0.08f)
            ? MathF.Sin(walkPhase) * 2.5f * MathF.Min(1f, MathF.Abs(speedNorm))
            : 0f;
        DrawHipGuard(cache, frontHip, facing, hipSway,
            pal.SteelDark, pal.SteelMid, pal.CrimDark, pal.CrimMid, pal.CrimLight,
            pal.GoldMid, pal.GoldBright, damaged);

        if (builtStage < 2)
            return;

        // 6. REAR MACHINERY BUSTLE, FAR SHOULDER PAULDRON & TWIN VENTING EXHAUST STACKS (Stage 2+)
        DrawRearMachineryAndStacks(cache, footAnchor, torsoCenter, facing, heat, siegePhase, overheated, ventTicks, stationed, critical, pal);

        // 7. CHAMBERED SHOULDER CANNON IN REAL DORSAL MOUNT (Stage 3+, or exposed mount hardpoint at Stage 2)
        if (builtStage >= 3)
        {
            DrawShoulderCannon(cache, footAnchor, torsoCenter, facing, aimWorld, torsoKickX, torsoKickY,
                shoulderRecoil, heat, siegePhase, siegeTicks, overheated, pal);
        }
        else
        {
            // Exposed dorsal ordnance turret ring waiting for Stage 3 cannon installation.
            Vector2 mountSeat = ColossusPlating.Snap2(torsoCenter + new Vector2(-38f * facing, -36f));
            ColossusPlating.BevelPlate(cache, mountSeat, 26f, 12f, pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark);
            ColossusPlating.Box(cache, mountSeat + new Vector2(0f, -6f), 14f, 4f, ColossusData.HazardYellow);
        }

        // 8. MAIN ARMORED TORSO, LAYERED CRIMSON GLACIS, SINGLE BRIGHT POWER CORE & STEPPED ARCH CARAPACE
        DrawTorsoAndSteppedArch(cache, torsoCenter, facing, heat, siegePhase, overheated, builtStage, damaged, critical, pal);

        // 9. DISTINCT AGGRESSIVE COCKPIT / VISOR / HEAD (Stage 4 completes full helm & brow; Stage 2-3 open socket)
        DrawAggressiveHead(cache, torsoCenter, facing, siegePhase, builtStage, stationed, critical, pal);

        // 10. FOREGROUND STEPPED-ARCH SHOULDER PAULDRON & RIGHT-ARM TWIN PLASMA-RAIL DESTRUCTOR
        Vector2 frontShoulder = ColossusPlating.Snap2(torsoCenter + new Vector2(-4f * facing, -18f));
        DrawForegroundPauldron(cache, frontShoulder, facing, builtStage, damaged, critical, pal);

        if (builtStage >= 3)
        {
            DrawRightArmWeapon(cache, footAnchor, frontShoulder, facing, aimWorld, torsoKickX, torsoKickY,
                armRecoil, heat, muzzleFlash, pal);
        }
        else
        {
            // Open foreground shoulder actuator socket before Stage 3 weapon mounting.
            Vector2 armSocket = ColossusPlating.Snap2(frontShoulder + new Vector2(6f * facing, 18f));
            ColossusPlating.BevelPlate(cache, armSocket, 18f, 14f, pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark);
            ColossusPlating.Box(cache, armSocket + new Vector2(4f * facing, 2f), 8f, 6f, ColossusData.Ink);
        }

        // 11. DESCENT RETRO-THRUSTER FLAME TONGUES
        if (descending)
            DrawDescentThrusters(cache, pelvis, torsoCenter, facing, descentProgress);
    }

    private static void DrawStageZeroBlueprint(List<DrawData> cache, Vector2 footAnchor, in TitanPalette pal)
    {
        float pulse = 0.45f + 0.25f * MathF.Sin(Main.GameUpdateCount * 0.08f);
        Color holo = ColossusData.PlasmaCyan * (pulse * BattleEffects.Flash);
        Color holoDim = ColossusData.PlasmaCyan * (pulse * 0.58f * BattleEffects.Flash);

        ColossusPlating.GroundBrackets(cache, footAnchor, 62f, 26f, ColossusData.HazardYellow * 0.85f);

        // Physical ferrocrete footing clamps already bolted into the drydock floor.
        ColossusPlating.BevelPlate(cache, footAnchor + new Vector2(-28f, -8f), 32f, 14f, pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark, cornerCut: 2f);
        ColossusPlating.BevelPlate(cache, footAnchor + new Vector2(28f, -8f), 32f, 14f, pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark, cornerCut: 2f);
        ColossusPlating.Box(cache, footAnchor + new Vector2(-28f, -14f), 10f, 4f, ColossusData.HazardYellow);
        ColossusPlating.Box(cache, footAnchor + new Vector2(28f, -14f), 10f, 4f, ColossusData.HazardYellow);

        // Holographic wireframe silhouette previewing the stepped-arch Colossus.
        ColossusPlating.Segment(cache, footAnchor + new Vector2(-24f, -16f), footAnchor + new Vector2(-14f, -108f), 2f, holo);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(24f, -16f), footAnchor + new Vector2(14f, -108f), 2f, holo);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(-34f, -108f), footAnchor + new Vector2(34f, -108f), 2f, holo);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(-42f, -194f), footAnchor + new Vector2(42f, -194f), 2f, holo);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(-30f, -208f), footAnchor + new Vector2(26f, -208f), 2f, holo);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(-42f, -194f), footAnchor + new Vector2(-30f, -208f), 2f, holoDim);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(42f, -194f), footAnchor + new Vector2(26f, -208f), 2f, holoDim);
        ColossusPlating.Ring(cache, footAnchor + new Vector2(24f, -160f), 16f, holo * 0.85f, 2f, 10);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(-74f, -214f), footAnchor + new Vector2(-34f, -214f), 2f, holoDim);
        ColossusPlating.Segment(cache, footAnchor + new Vector2(48f, -138f), footAnchor + new Vector2(112f, -138f), 2f, holoDim);
    }

    private static void DrawPelvisAndWaist(
        List<DrawData> cache,
        Vector2 pelvis,
        Vector2 torsoCenter,
        int facing,
        int builtStage,
        in TitanPalette pal,
        bool damaged)
    {
        // Solid armored waist turret column bridging torso belly to pelvis (zero skinny floating gap!).
        Vector2 waistMid = ColossusPlating.Snap2(Vector2.Lerp(pelvis, torsoCenter + new Vector2(0f, 26f), 0.5f));
        float waistH = Math.Max(22f, MathF.Abs((torsoCenter.Y + 26f) - pelvis.Y) + 12f);

        // Dark recessed inner actuator core.
        ColossusPlating.BevelPlate(cache, waistMid, 52f, waistH, ColossusData.Ink, pal.SteelDark, pal.SteelMid, cornerCut: 2f);

        // Stepped armored turntable gear-collar rings across the waist.
        for (int r = -1; r <= 1; r++)
        {
            Vector2 ringPos = ColossusPlating.Snap2(waistMid + new Vector2(0f, r * 8f));
            float rw = r == 0 ? 58f : 52f;
            ColossusPlating.Rect(cache, ringPos.X - rw * 0.5f - 2f, ringPos.Y - 4f, rw + 4f, 8f, ColossusData.Ink);
            ColossusPlating.Rect(cache, ringPos.X - rw * 0.5f, ringPos.Y - 2f, rw, 4f, r == 0 ? pal.SteelMid : pal.SteelDark);
            ColossusPlating.Rect(cache, ringPos.X - rw * 0.5f + 2f, ringPos.Y - 2f, rw - 4f, 2f, r == 0 ? pal.SteelLight : pal.SteelMid);
        }

        // Twin heavy angled waist hydraulic stabilizer pistons.
        Vector2 topBridge = ColossusPlating.Snap2(torsoCenter + new Vector2(0f, 28f));
        ColossusPlating.Piston(cache,
            pelvis + new Vector2(-24f * facing, -2f),
            topBridge + new Vector2(-20f * facing, 2f),
            8f, 4f, pal.SteelDark, pal.SteelMid, pal.GoldMid, pal.GoldBright, pal.GoldBright);
        ColossusPlating.Piston(cache,
            pelvis + new Vector2(24f * facing, -2f),
            topBridge + new Vector2(20f * facing, 2f),
            8f, 4f, pal.SteelDark, pal.SteelMid, pal.GoldMid, pal.GoldBright, pal.GoldBright);

        // Stage 1 unfinished mounting flange atop waist drum.
        if (builtStage == 1)
        {
            Vector2 cap = ColossusPlating.Snap2(pelvis + new Vector2(0f, -26f));
            ColossusPlating.BevelPlate(cache, cap, 64f, 10f, pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldMid, cornerCut: 2f);
            ColossusPlating.Box(cache, cap + new Vector2(-20f, -6f), 8f, 4f, ColossusData.HazardYellow);
            ColossusPlating.Box(cache, cap + new Vector2(20f, -6f), 8f, 4f, ColossusData.HazardYellow);
        }

        // Heavy chamfered pelvis armor belt spanning both hip mounts.
        ColossusPlating.BevelPlate(cache, pelvis + new Vector2(0f, 2f), 78f, 22f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, pal.GoldDark, cornerCut: 4f);

        // Central armored codpiece / groin bastion (stepped tapered crimson shield with gold border).
        Vector2 groinTop = ColossusPlating.Snap2(pelvis + new Vector2(facing * 4f, 12f));
        ColossusPlating.BevelPlate(cache, groinTop, 30f, 16f,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldBright, pal.GoldDark, cornerCut: 2f);
        ColossusPlating.BevelPlate(cache, groinTop + new Vector2(facing * 2f, 12f), 20f, 14f,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, null, pal.GoldBright, cornerCut: 4f);
        // Geometric industrial gold spine bar on groin shield.
        ColossusPlating.Rect(cache, groinTop.X + facing * 2f - 2f, groinTop.Y - 4f, 4f, 20f, pal.GoldBright);
        if (damaged)
            ColossusPlating.Rect(cache, groinTop.X - 6f, groinTop.Y + 2f, 6f, 4f, ColossusData.Ink);
    }

    private static void DrawHipGuard(
        List<DrawData> cache,
        Vector2 hip,
        int facing,
        float sway,
        Color sDark, Color sMid,
        Color cDark, Color cMid, Color cLight,
        Color gDark, Color gBright,
        bool damaged)
    {
        Vector2 anchor = ColossusPlating.Snap2(hip + new Vector2(facing * 2f + sway, 4f));

        // Upper hinged mounting bracket with gold pivot boss.
        ColossusPlating.BevelPlate(cache, anchor + new Vector2(0f, -8f), 28f, 10f,
            sDark, sMid, gBright, gBright, sDark, cornerCut: 2f);

        // Layered upper segmented tasset plate.
        ColossusPlating.BevelPlate(cache, anchor + new Vector2(facing * 2f, 4f), 32f, 16f,
            cDark, cMid, cLight, gBright, gDark, cornerCut: 4f);

        // Lower overlapping tasset skirt guarding upper thigh.
        ColossusPlating.BevelPlate(cache, anchor + new Vector2(facing * 4f, 16f), 26f, 12f,
            cDark, cMid, cLight, null, gBright, cornerCut: 4f);

        // Leading gold panel edging strip along the front rim.
        float leadX = facing > 0 ? anchor.X + 12f : anchor.X - 16f;
        ColossusPlating.Rect(cache, leadX, anchor.Y - 2f, 4f, 14f, gBright);

        // Pivot rivet bolt.
        ColossusPlating.Box(cache, anchor + new Vector2(-facing * 6f, -8f), 6f, 6f, ColossusData.Ink);
        ColossusPlating.Box(cache, anchor + new Vector2(-facing * 6f, -8f), 2f, 2f, gBright);

        if (damaged)
            ColossusPlating.Rect(cache, anchor.X - 2f, anchor.Y + 4f, 6f, 4f, ColossusData.Ink);
    }

    private static void DrawRearMachineryAndStacks(
        List<DrawData> cache,
        Vector2 footAnchor,
        Vector2 torsoCenter,
        int facing,
        int heat,
        ColossusSiegePhase siegePhase,
        bool overheated,
        int ventTicks,
        bool stationed,
        bool critical,
        in TitanPalette pal)
    {
        // Exposed dark-steel rear reactor bustle & heavy machinery behind the torso arch.
        Vector2 bustle = ColossusPlating.Snap2(torsoCenter + new Vector2(-34f * facing, 2f));
        ColossusPlating.BevelPlate(cache, bustle, 34f, 54f,
            ColossusData.Ink, pal.BgSteelDark, pal.BgSteelMid, pal.BgGoldDark, cornerCut: 4f);

        // Mechanical vertical radiator fins & heavy coolant pipe on the rear bustle.
        for (int f = 0; f < 3; f++)
        {
            float fx = bustle.X + (-8f + f * 6f) * facing;
            ColossusPlating.Rect(cache, fx - 2f, bustle.Y - 18f, 4f, 34f, ColossusData.Ink);
            ColossusPlating.Rect(cache, fx - 2f, bustle.Y - 16f, 2f, 30f, pal.SteelMid);
        }
        ColossusPlating.OutlinedBar(cache,
            bustle + new Vector2(-10f * facing, 18f),
            torsoCenter + new Vector2(-12f * facing, 28f),
            6f, pal.GoldDark, pal.GoldMid);

        // Lower armored belly pan tying torso solidly into the waist turret ring.
        ColossusPlating.BevelPlate(cache, torsoCenter + new Vector2(0f, 28f), 74f, 16f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, null, pal.GoldDark, cornerCut: 4f);

        // Far-side stepped arched shoulder pauldron (darkened depth cluster).
        Vector2 backShoulder = ColossusPlating.Snap2(torsoCenter + new Vector2(-38f * facing, -10f));
        ColossusPlating.SteppedArch(cache, backShoulder + new Vector2(0f, 16f), 40f, 30f, 3,
            pal.BgCrimDark, pal.BgCrimMid, pal.BgCrimLight, pal.BgGoldDark, pal.BgGoldMid);

        // Twin dorsal industrial exhaust stacks aligned with ColossusSystem.GetDorsalVent (-28 * facing, -236).
        float ventIntensity = overheated ? 1.0f
            : siegePhase is ColossusSiegePhase.Firing or ColossusSiegePhase.Venting ? 0.92f
            : critical ? 0.85f
            : ventTicks > 0 ? MathHelper.Clamp(ventTicks / 36f, 0.35f, 0.85f)
            : heat >= ColossusData.OverclockHeatThreshold ? 0.65f
            : stationed ? 0.16f : 0.28f;

        Color ventHot = (overheated || critical || siegePhase != ColossusSiegePhase.None || heat >= ColossusData.OverclockHeatThreshold)
            ? ColossusData.SiegeAmber
            : ColossusData.PlasmaCyan;
        Color ventSmoke = critical ? pal.SteelDark : pal.SteelLight;

        Vector2 ventTrue = ColossusPlating.Snap2(footAnchor + new Vector2(-28f * facing, -236f));
        Vector2 stackBaseA = ColossusPlating.Snap2(torsoCenter + new Vector2(-28f * facing, -34f));
        Vector2 stackTopA = new(stackBaseA.X, Math.Min(stackBaseA.Y - 28f, ventTrue.Y));
        Vector2 stackBaseB = ColossusPlating.Snap2(torsoCenter + new Vector2(-12f * facing, -36f));
        Vector2 stackTopB = new(stackBaseB.X, stackTopA.Y + 6f);

        DrawExhaustStack(cache, stackBaseA, stackTopA, 14f, facing, ventIntensity, ventHot, ventSmoke, 0f, pal);
        DrawExhaustStack(cache, stackBaseB, stackTopB, 12f, facing, ventIntensity * 0.82f, ventHot, ventSmoke, 0.45f, pal);
    }

    private static void DrawExhaustStack(
        List<DrawData> cache,
        Vector2 basePos,
        Vector2 topPos,
        float width,
        int facing,
        float ventIntensity,
        Color ventHot,
        Color ventSmoke,
        float phaseOffset,
        in TitanPalette pal)
    {
        float h = Math.Max(18f, basePos.Y - topPos.Y);
        Vector2 mid = new(basePos.X, basePos.Y - h * 0.5f);

        // Chimney shaft with dark steel backing and beveled highlight.
        ColossusPlating.BevelPlate(cache, mid, width, h, pal.SteelDark, pal.SteelMid, pal.SteelLight, cornerCut: 2f);
        // Base flange collar.
        ColossusPlating.BevelPlate(cache, basePos + new Vector2(0f, -2f), width + 4f, 6f, pal.GoldDark, pal.GoldMid, pal.GoldBright, cornerCut: 0f);
        // Angled top exhaust hood cowl.
        ColossusPlating.BevelPlate(cache, topPos + new Vector2(-facing * 2f, 2f), width + 4f, 8f, pal.SteelDark, pal.SteelMid, pal.GoldBright, pal.GoldBright, cornerCut: 2f);

        // Recessed louver heat-vent slots along stack flank.
        float slotGlow = MathHelper.Clamp(ventIntensity, 0.15f, 1f) * BattleEffects.Flash;
        for (int i = 0; i < 3; i++)
        {
            float sy = topPos.Y + 8f + i * 6f;
            if (sy >= basePos.Y - 6f) break;
            ColossusPlating.Rect(cache, basePos.X - width * 0.35f, sy, width * 0.7f, 4f, ColossusData.Ink);
            if (ventIntensity > 0.35f)
                ColossusPlating.Rect(cache, basePos.X - width * 0.25f, sy, Math.Max(2f, width * 0.5f), 2f, ventHot * slotGlow);
        }

        // Animated 2x2 stepped venting exhaust plume drifting up and slightly aft.
        ColossusPlating.VentPlume(cache, topPos + new Vector2(-facing * 2f, -2f),
            new Vector2(-facing * 0.38f, -1f), ventIntensity, ventHot, ventSmoke, phaseOffset);
    }

    // Chambered shoulder cannon in a real dorsal turret mount with glowing vent cells, recoil sled, and crowned muzzle.
    // Muzzle aperture locks directly to ColossusSystem.GetSiegeEmitter so Siege beams & charge telegraphs originate cleanly from the bore!
    private static void DrawShoulderCannon(
        List<DrawData> cache,
        Vector2 footAnchor,
        Vector2 torsoCenter,
        int facing,
        Vector2 aimWorld,
        float torsoKickX,
        float torsoKickY,
        float shoulderRecoil,
        int heat,
        ColossusSiegePhase siegePhase,
        int siegeTicks,
        bool overheated,
        in TitanPalette pal)
    {
        Vector2 siegeEmitter = ColossusPlating.Snap2(footAnchor + new Vector2(
            (-38f - shoulderRecoil * 18f) * facing + torsoKickX * 0.4f,
            -214f + torsoKickY + shoulderRecoil * 6f));
        Vector2 siegeDir = (aimWorld - siegeEmitter).SafeNormalize(Vector2.UnitX * facing);
        float siegeRot = ClampWeaponAngle(siegeDir, facing, maxUp: 0.72f, maxDown: 0.54f);
        Vector2 fwd = siegeRot.ToRotationVector2();
        Vector2 up = ColossusPlating.UpPerp(fwd, facing);

        // Fixed dorsal trunnion pedestal bolted directly into the rear carapace deck.
        Vector2 mountBase = ColossusPlating.Snap2(torsoCenter + new Vector2(-42f * facing, -34f));
        Vector2 trunnion = ColossusPlating.Snap2(siegeEmitter - fwd * 18f);

        // Elevation hydraulic piston bracing rear bustle up to the breech cradle.
        ColossusPlating.Piston(cache,
            torsoCenter + new Vector2(-44f * facing, -16f),
            trunnion - fwd * 12f - up * 8f,
            8f, 4f, pal.SteelDark, pal.SteelMid, pal.GoldMid, pal.GoldBright, pal.GoldBright);

        // Heavy armored turret pedestal & trunnion yoke.
        ColossusPlating.OutlinedBar(cache, mountBase, trunnion - up * 4f, 16f, pal.SteelDark, pal.SteelMid);
        ColossusPlating.BevelPlate(cache, mountBase + new Vector2(0f, 2f), 30f, 12f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, pal.GoldDark, cornerCut: 2f);

        // Fixed lower recoil sled guide rails (barrel slides backward along this cradle on recoil!).
        Vector2 sledCenter = trunnion - fwd * 2f - up * 10f;
        ColossusPlating.RotArmorBlock(cache, sledCenter, 40f, 8f, siegeRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark);

        // Purposeful sliding barrel recoil inside the cradle!
        Vector2 slideBack = -fwd * (shoulderRecoil * 10f);
        Vector2 muzzlePos = siegeEmitter + fwd * 4f + slideBack * 0.25f;
        Vector2 chamberCenter = siegeEmitter - fwd * 16f + slideBack;
        Vector2 breechCenter = siegeEmitter - fwd * 34f + slideBack;

        // 1. Rear Armored Breech & Recoil Buffer Block (crimson layered housing with gold edging).
        ColossusPlating.RotArmorBlock(cache, breechCenter, 22f, 24f, siegeRot, facing,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldBright, pal.GoldDark);
        // Rear hydraulic recoil damper cap.
        ColossusPlating.RotArmorBlock(cache, breechCenter - fwd * 12f, 6f, 16f, siegeRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldMid);

        // 2. Chambered Accelerator Core with Vent Glow!
        // Recessed dark chamber spine framed by heavy top and bottom armored shroud rails.
        ColossusPlating.Box(cache, chamberCenter, 24f, 20f, ColossusData.Ink, siegeRot);
        ColossusPlating.RotArmorBlock(cache, chamberCenter + up * 9f, 26f, 6f, siegeRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright);
        ColossusPlating.RotArmorBlock(cache, chamberCenter - up * 9f, 26f, 6f, siegeRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, null, pal.GoldDark);

        float chargeGlow = siegePhase == ColossusSiegePhase.Charging
            ? 1f - siegeTicks / (float)ColossusData.SiegeChargeTicks
            : (siegePhase == ColossusSiegePhase.Firing ? 1f
            : (siegePhase == ColossusSiegePhase.Venting || overheated ? 0.72f
            : 0.28f + MathHelper.Clamp(heat / 100f, 0f, 1f) * 0.35f));

        Color ventCol = siegePhase is ColossusSiegePhase.Charging or ColossusSiegePhase.Firing || overheated
            ? Color.Lerp(ColossusData.SiegeAmber, ColossusData.SiegeCore, chargeGlow)
            : Color.Lerp(ColossusData.PlasmaCyan, ColossusData.SiegeAmber, MathHelper.Clamp(heat / 100f, 0f, 1f));

        // 3 distinct glowing firing chamber vent cells separated by ink ribs.
        for (int v = -1; v <= 1; v++)
        {
            Vector2 cellPos = chamberCenter + fwd * (v * 7f);
            ColossusPlating.Box(cache, cellPos, 4f, 10f, ventCol * (0.65f + 0.35f * chargeGlow), siegeRot);
            if (chargeGlow > 0.55f)
                ColossusPlating.Box(cache, cellPos, 2f, 6f, Color.White * (0.75f * chargeGlow * BattleEffects.Flash), siegeRot);
        }

        // 3. Reinforced Barrel Collar & Split Crowned Muzzle Prongs framing siegeEmitter!
        ColossusPlating.RotArmorBlock(cache, siegeEmitter - fwd * 4f + slideBack * 0.5f, 10f, 18f, siegeRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, pal.GoldDark);
        // Upper & lower muzzle brake prongs extending cleanly to muzzlePos.
        ColossusPlating.RotArmorBlock(cache, muzzlePos + up * 6f, 12f, 6f, siegeRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldMid);
        ColossusPlating.RotArmorBlock(cache, muzzlePos - up * 6f, 12f, 6f, siegeRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight);

        // Glowing bore lens right at true siegeEmitter!
        ColossusPlating.Box(cache, siegeEmitter, 6f, 8f, ColossusData.Ink, siegeRot);
        ColossusPlating.Box(cache, siegeEmitter, 4f, 6f, ventCol * (0.55f + 0.45f * chargeGlow), siegeRot);

        // Outer trunnion cheek armor plate locking cannon firmly into the dorsal mount.
        ColossusPlating.BevelPlate(cache, trunnion, 16f, 16f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, pal.GoldDark, cornerCut: 2f);
        ColossusPlating.Box(cache, trunnion, 6f, 6f, ColossusData.Ink);
        ColossusPlating.Box(cache, trunnion, 2f, 2f, pal.GoldBright);

        // Active Siege charge converging energy ring + venting exhaust off the chamber after firing.
        if (siegePhase == ColossusSiegePhase.Charging)
        {
            float ringR = MathHelper.Lerp(32f, 8f, chargeGlow);
            ColossusPlating.Ring(cache, siegeEmitter, ringR, ColossusData.SiegeAmber * (0.90f * BattleEffects.Flash), 2f, 12, Main.GameUpdateCount * 0.16f);
            ColossusPlating.Box(cache, siegeEmitter, 8f + chargeGlow * 4f, 8f + chargeGlow * 4f, ColossusData.SiegeCore * (chargeGlow * BattleEffects.Flash));
        }
        else if (siegePhase is ColossusSiegePhase.Firing or ColossusSiegePhase.Venting || overheated)
        {
            ColossusPlating.VentPlume(cache, chamberCenter + up * 12f, up - fwd * 0.35f,
                siegePhase == ColossusSiegePhase.Firing ? 0.9f : 0.72f,
                ColossusData.SiegeAmber, pal.SteelLight, 0.27f);
        }
    }

    private static void DrawTorsoAndSteppedArch(
        List<DrawData> cache,
        Vector2 torsoCenter,
        int facing,
        int heat,
        ColossusSiegePhase siegePhase,
        bool overheated,
        int builtStage,
        bool damaged,
        bool critical,
        in TitanPalette pal)
    {
        // 1. Armored Main Hull Core (steel chassis sheathing inner machinery).
        ColossusPlating.BevelPlate(cache, torsoCenter, 82f, 56f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark, pal.GoldDark, cornerCut: 4f);

        // Exposed dark machinery grille recess along the lower-mid flank so arch armor reads OVER machinery.
        Vector2 mechBay = ColossusPlating.Snap2(torsoCenter + new Vector2(-14f * facing, 10f));
        ColossusPlating.Rect(cache, mechBay.X - 14f, mechBay.Y - 12f, 28f, 24f, ColossusData.Ink);
        for (int row = 0; row < 3; row++)
            ColossusPlating.Rect(cache, mechBay.X - 12f, mechBay.Y - 10f + row * 8f, 24f, 4f, pal.SteelDark);
        ColossusPlating.Rect(cache, mechBay.X + (facing > 0 ? -10f : 6f), mechBay.Y - 10f, 4f, 20f, pal.GoldDark);

        // 2. Forward Layered Crimson Chest Glacis with Burnished Gold Panel Edging.
        Vector2 glacisPos = ColossusPlating.Snap2(torsoCenter + new Vector2(20f * facing, 4f));
        ColossusPlating.BevelPlate(cache, glacisPos, 46f, 48f,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldBright, pal.GoldMid, cornerCut: 4f);

        // Second protruding layered chest breastplate panel.
        Vector2 prowPos = ColossusPlating.Snap2(torsoCenter + new Vector2(26f * facing, 6f));
        ColossusPlating.BevelPlate(cache, prowPos, 34f, 34f,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldBright, pal.GoldDark, cornerCut: 4f);

        // Vertical gold panel trim along chest prow edge.
        float prowEdgeX = facing > 0 ? prowPos.X + 12f : prowPos.X - 16f;
        ColossusPlating.Rect(cache, prowEdgeX, prowPos.Y - 12f, 4f, 24f, pal.GoldBright);

        // 3. ONE Bright Power Core Accent (deeply recessed armored reactor furnace on forward chest glacis).
        float pulseSpeed = critical ? 0.08f : 0.14f;
        float reactorPulse = 0.78f + 0.22f * MathF.Sin(Main.GameUpdateCount * pulseSpeed);
        Color coreOuter = siegePhase is ColossusSiegePhase.Charging or ColossusSiegePhase.Firing
            ? ColossusData.SiegeAmber
            : overheated || critical
                ? ColossusData.SiegeAmber
                : heat >= ColossusData.OverclockHeatThreshold
                    ? ColossusData.SiegeAmber
                    : ColossusData.PlasmaCyan;
        Color coreInner = (coreOuter == ColossusData.SiegeAmber ? ColossusData.SiegeCore : ColossusData.PlasmaCore);

        // Chamfered gold bezel + deep ink furnace cavity.
        ColossusPlating.BevelPlate(cache, prowPos, 24f, 20f,
            pal.GoldDark, pal.GoldMid, pal.GoldBright, cornerCut: 2f);
        ColossusPlating.Rect(cache, prowPos.X - 10f, prowPos.Y - 6f, 20f, 12f, ColossusData.Ink);
        ColossusPlating.Rect(cache, prowPos.X - 8f, prowPos.Y - 4f, 16f, 8f, coreOuter);
        ColossusPlating.Rect(cache, prowPos.X - 4f, prowPos.Y - 2f, 8f, 4f,
            Color.Lerp(coreInner, Color.White, 0.55f * reactorPulse) * (0.85f + 0.15f * BattleEffects.Flash));
        // Armored blast-louver bars straddling the core so it reads as recessed machinery.
        ColossusPlating.Rect(cache, prowPos.X - 4f, prowPos.Y - 6f, 2f, 12f, ColossusData.Ink);
        ColossusPlating.Rect(cache, prowPos.X + 2f, prowPos.Y - 6f, 2f, 12f, ColossusData.Ink);

        // 4. Recognizable Stepped Arch Carapace Armor Arching Over the Torso Machinery!
        Vector2 archBase = ColossusPlating.Snap2(torsoCenter + new Vector2(-2f * facing, -22f));
        // Deep overhang shadow under the stepped arch eaves so the carapace visibly vaults over the hull.
        ColossusPlating.Rect(cache, archBase.X - 46f, archBase.Y, 92f, 6f, ColossusData.Ink);
        ColossusPlating.SteppedArch(cache, archBase, 92f, 28f, 4,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldDark, pal.GoldBright);

        // Gold armored arch ribs framing the carapace vault.
        ColossusPlating.Rect(cache, archBase.X - 24f, archBase.Y - 20f, 4f, 16f, pal.GoldMid);
        ColossusPlating.Rect(cache, archBase.X + 20f, archBase.Y - 20f, 4f, 16f, pal.GoldMid);

        // Stage 4 Armored Dorsal Bastion Crest Finial crowning the stepped arch (seated flush on crown).
        if (builtStage >= 4)
        {
            Vector2 crownPos = ColossusPlating.Snap2(archBase + new Vector2(2f * facing, -26f));
            ColossusPlating.BevelPlate(cache, crownPos, 24f, 10f,
                pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, pal.GoldDark, cornerCut: 2f);
            ColossusPlating.Rect(cache, crownPos.X - 2f, crownPos.Y - 10f, 4f, 6f, ColossusData.Ink);
            ColossusPlating.Rect(cache, crownPos.X - 2f, crownPos.Y - 8f, 4f, 4f, pal.GoldBright);
        }

        // Visible Hull Damage on Chest Glacis & Arch (diegetic battle wear, no noisy clutter).
        if (damaged)
        {
            Vector2 scar = ColossusPlating.Snap2(glacisPos + new Vector2(-6f * facing, -14f));
            ColossusPlating.Rect(cache, scar.X - 4f, scar.Y - 2f, 10f, 6f, ColossusData.Ink);
            ColossusPlating.Rect(cache, scar.X - 2f, scar.Y, 6f, 2f, pal.SteelDark);
            if (critical)
            {
                float spark = 0.55f + 0.45f * MathF.Sin(Main.GameUpdateCount * 0.18f);
                ColossusPlating.Rect(cache, scar.X, scar.Y, 4f, 2f, ColossusData.SiegeAmber * (spark * BattleEffects.Flash));
                ColossusPlating.Rect(cache, prowPos.X - 12f, prowPos.Y + 10f, 8f, 4f, ColossusData.Ink);
            }
        }
    }

    private static void DrawAggressiveHead(
        List<DrawData> cache,
        Vector2 torsoCenter,
        int facing,
        ColossusSiegePhase siegePhase,
        int builtStage,
        bool stationed,
        bool critical,
        in TitanPalette pal)
    {
        Vector2 headPos = ColossusPlating.Snap2(torsoCenter + new Vector2(36f * facing, -16f));

        // Heavy armored neck collar / gorget locking head seamlessly into the forward torso prow.
        ColossusPlating.BevelPlate(cache, headPos + new Vector2(-8f * facing, 8f), 26f, 14f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark, cornerCut: 2f);

        if (builtStage < 4)
        {
            // Exposed unfinished cockpit roll-cage socket before Stage 4 commissioning.
            ColossusPlating.BevelPlate(cache, headPos, 30f, 22f,
                ColossusData.Ink, pal.SteelDark, pal.SteelMid, pal.GoldDark, cornerCut: 2f);
            ColossusPlating.Rect(cache, headPos.X - 8f, headPos.Y - 6f, 16f, 12f, ColossusData.Ink);
            // Roll-cage bars & diagnostic amber console pip.
            ColossusPlating.Rect(cache, headPos.X + 4f * facing - 2f, headPos.Y - 6f, 2f, 12f, pal.SteelMid);
            float diagBlink = 0.55f + 0.45f * MathF.Sin(Main.GameUpdateCount * 0.14f);
            ColossusPlating.Rect(cache, headPos.X + 2f * facing - 2f, headPos.Y, 4f, 4f, ColossusData.SiegeAmber * (diagBlink * BattleEffects.Flash));
            return;
        }

        // 1. Armored Helm Core Casing.
        ColossusPlating.BevelPlate(cache, headPos, 32f, 26f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldDark, pal.GoldDark, cornerCut: 4f);

        // 2. Aggressive Forward-Jutting Overhanging Brow Plate (crimson + burnished gold ridge).
        Vector2 browPos = ColossusPlating.Snap2(headPos + new Vector2(4f * facing, -10f));
        ColossusPlating.BevelPlate(cache, browPos, 36f, 10f,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldBright, pal.GoldDark, cornerCut: 2f);

        // Swept-back armored command crest fin atop the helm.
        Vector2 crestPos = ColossusPlating.Snap2(headPos + new Vector2(-4f * facing, -18f));
        ColossusPlating.BevelPlate(cache, crestPos, 20f, 8f,
            pal.GoldDark, pal.GoldMid, pal.GoldBright, pal.GoldBright, cornerCut: 2f);

        // 3. Recessed Deep-Shadow Visor Cavity + Predatory Angled Optic Slit.
        Vector2 visorCenter = ColossusPlating.Snap2(headPos + new Vector2(8f * facing, -2f));
        ColossusPlating.Rect(cache, visorCenter.X - 10f, visorCenter.Y - 4f, 20f, 8f, ColossusData.Ink);

        Color visorCol;
        if (critical && !BattleEffects.Reduced && (Main.GameUpdateCount / 14) % 3 == 0)
            visorCol = ColossusData.SiegeAmber * BattleEffects.Flash;
        else if (critical)
            visorCol = Color.Lerp(ColossusData.PlasmaCyan, ColossusData.SiegeAmber, 0.55f);
        else if (siegePhase != ColossusSiegePhase.None)
            visorCol = ColossusData.SiegeCore;
        else if (stationed)
            visorCol = ColossusData.PlasmaCyan * (0.68f + 0.32f * MathF.Sin(Main.GameUpdateCount * 0.12f));
        else
            visorCol = ColossusData.PlasmaCore;

        // Stepped forward-angled optic slit (sloping down toward prow for aggressive expression, symmetric in both facings).
        float backVisorX = facing > 0 ? visorCenter.X - 6f : visorCenter.X - 2f;
        float frontVisorX = facing > 0 ? visorCenter.X : visorCenter.X - 10f;
        ColossusPlating.Rect(cache, backVisorX, visorCenter.Y - 2f, 8f, 4f, visorCol);
        ColossusPlating.Rect(cache, frontVisorX, visorCenter.Y, 10f, 4f, visorCol);
        // Bright focal glint at leading visor corner.
        float glintX = facing > 0 ? visorCenter.X + 4f : visorCenter.X - 8f;
        ColossusPlating.Rect(cache, glintX, visorCenter.Y, 4f, 2f, Color.White * (0.9f * BattleEffects.Flash));

        // 4. Heavy Forward-Jutting Armored Jaw / Chin Guard & Cheek Respirator Grilles.
        Vector2 jawPos = ColossusPlating.Snap2(headPos + new Vector2(4f * facing, 10f));
        ColossusPlating.BevelPlate(cache, jawPos, 28f, 10f,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, null, pal.GoldBright, cornerCut: 2f);
        // Twin dark cheek vent slits.
        ColossusPlating.Rect(cache, jawPos.X + (facing * 2f) - 2f, jawPos.Y - 2f, 2f, 6f, ColossusData.Ink);
        ColossusPlating.Rect(cache, jawPos.X + (facing * 6f) - 2f, jawPos.Y - 2f, 2f, 6f, ColossusData.Ink);
    }

    private static void DrawForegroundPauldron(
        List<DrawData> cache,
        Vector2 frontShoulder,
        int facing,
        int builtStage,
        bool damaged,
        bool critical,
        in TitanPalette pal)
    {
        // Shadowed steel shoulder joint socket peeking underneath the stepped pauldron arch.
        ColossusPlating.BevelPlate(cache, frontShoulder + new Vector2(0f, 12f), 34f, 16f,
            ColossusData.Ink, pal.SteelDark, pal.SteelMid, cornerCut: 2f);

        // Massive stepped-arch foreground shoulder pauldron (crimson layered plates + burnished gold edging).
        ColossusPlating.SteppedArch(cache, frontShoulder + new Vector2(0f, 14f), 48f, 34f, 4,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldDark, pal.GoldBright);

        // Mid layered armor band + embossed vertical gold rib for strong structural weight.
        ColossusPlating.Rect(cache, frontShoulder.X - 18f, frontShoulder.Y - 2f, 36f, 2f, ColossusData.Ink);
        ColossusPlating.Rect(cache, frontShoulder.X - 2f, frontShoulder.Y - 14f, 4f, 22f, pal.GoldBright);

        // Stage 4 Bastion Shoulder Finial Crest (seated flush on pauldron arch crown).
        if (builtStage >= 4)
        {
            Vector2 crest = ColossusPlating.Snap2(frontShoulder + new Vector2(-4f * facing, -20f));
            ColossusPlating.BevelPlate(cache, crest, 22f, 10f,
                pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, cornerCut: 2f);
            ColossusPlating.Rect(cache, crest.X - 2f, crest.Y - 10f, 4f, 6f, ColossusData.Ink);
            ColossusPlating.Rect(cache, crest.X - 2f, crest.Y - 8f, 4f, 4f, pal.GoldBright);
        }

        // Visible Hull Damage notch on foreground shoulder pauldron.
        if (damaged)
        {
            Vector2 breach = ColossusPlating.Snap2(frontShoulder + new Vector2(8f * facing, -4f));
            ColossusPlating.Rect(cache, breach.X - 4f, breach.Y - 2f, 8f, 6f, ColossusData.Ink);
            ColossusPlating.Rect(cache, breach.X - 2f, breach.Y, 4f, 2f, critical ? ColossusData.SiegeAmber * BattleEffects.Flash : pal.SteelMid);
        }
    }

    // Right-Arm Superheavy Twin Plasma-Rail Destructor (tracks aim, kicks back on fixed forearm cradle rails).
    // Preserves exact ColossusSystem.GetPlasmaMuzzle pivot (+54*facing, -138) and barrel tip (66 - armRecoil*16).
    private static void DrawRightArmWeapon(
        List<DrawData> cache,
        Vector2 footAnchor,
        Vector2 frontShoulder,
        int facing,
        Vector2 aimWorld,
        float torsoKickX,
        float torsoKickY,
        float armRecoil,
        int heat,
        int muzzleFlash,
        in TitanPalette pal)
    {
        Vector2 armPivot = ColossusPlating.Snap2(footAnchor + new Vector2(54f * facing + torsoKickX * 0.65f, -138f + torsoKickY));
        Vector2 aimDir = (aimWorld - armPivot).SafeNormalize(Vector2.UnitX * facing);
        float gunRot = ClampWeaponAngle(aimDir, facing, maxUp: 1.08f, maxDown: 0.96f);
        Vector2 fwd = gunRot.ToRotationVector2();
        Vector2 up = ColossusPlating.UpPerp(fwd, facing);

        // Articulated heavy armored upper arm + hydraulic elbow actuator connecting shoulder hub to gun cradle.
        Vector2 shoulderJoint = ColossusPlating.Snap2(frontShoulder + new Vector2(4f * facing, 14f));
        Vector2 elbow = ColossusPlating.Snap2(Vector2.Lerp(shoulderJoint, armPivot, 0.52f) + new Vector2(-8f * facing, 10f));

        // Rear piston behind elbow + thick armored bicep & forearm beams.
        ColossusPlating.Piston(cache,
            shoulderJoint + new Vector2(-8f * facing, 2f),
            elbow + new Vector2(-6f * facing, 4f),
            6f, 4f, pal.SteelDark, pal.SteelMid, pal.GoldMid, pal.GoldBright, pal.GoldBright);
        ColossusPlating.OutlinedBar(cache, shoulderJoint, elbow, 14f, pal.SteelMid, pal.SteelLight);
        ColossusPlating.OutlinedBar(cache, elbow, armPivot - fwd * 8f, 12f, pal.SteelDark, pal.SteelMid);
        ColossusPlating.BevelPlate(cache, elbow, 18f, 16f, pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, pal.GoldDark, cornerCut: 2f);

        // Sliding recoil offsets (barrel assembly kicks backward cleanly inside fixed forearm gun-cradle).
        float recoilShift = armRecoil * 16f;
        Vector2 breech = armPivot - fwd * (10f + recoilShift);
        Vector2 barrelTip = armPivot + fwd * (66f - recoilShift);

        // 1. Sliding Heavy Twin Rail Barrels (upper & lower rails with dark plasma channel between them).
        Vector2 channelMid = Vector2.Lerp(breech, barrelTip, 0.54f);
        float railLen = Math.Max(20f, Vector2.Distance(breech, barrelTip));
        ColossusPlating.Box(cache, channelMid, railLen, 16f, ColossusData.Ink, gunRot);

        // Upper rail (SteelMid/Light + Gold top rib).
        ColossusPlating.RotArmorBlock(cache, channelMid + up * 7f, railLen, 6f, gunRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldMid);
        // Lower rail (SteelDark/Mid).
        ColossusPlating.RotArmorBlock(cache, channelMid - up * 7f, railLen, 6f, gunRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight);

        // 2. Plasma Accelerator Coils recessed inside the channel (glow hotter with Heat; amber on Overclock!).
        float heatRatio = MathHelper.Clamp(heat / 100f, 0f, 1f);
        bool overclock = heat >= ColossusData.OverclockHeatThreshold;
        Color coilCol = overclock
            ? Color.Lerp(ColossusData.SiegeAmber, ColossusData.SiegeCore, heatRatio)
            : Color.Lerp(ColossusData.PlasmaCyan * 0.72f, ColossusData.PlasmaCore, heatRatio);
        for (int c = 1; c <= 3; c++)
        {
            Vector2 coilPos = Vector2.Lerp(breech + fwd * 12f, barrelTip - fwd * 8f, (c - 0.5f) / 3f);
            ColossusPlating.Box(cache, coilPos, 6f, 8f, coilCol * (0.65f + 0.35f * heatRatio), gunRot);
            if (overclock || muzzleFlash > 0)
                ColossusPlating.Box(cache, coilPos, 2f, 4f, Color.White * (0.8f * BattleEffects.Flash), gunRot);
        }

        // 3. Stepped Armored Muzzle Brake / Prong Shroud at barrelTip.
        ColossusPlating.RotArmorBlock(cache, barrelTip - fwd * 4f, 8f, 20f, gunRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldBright, pal.GoldDark);
        ColossusPlating.RotArmorBlock(cache, barrelTip + fwd * 2f + up * 6f, 8f, 4f, gunRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight);
        ColossusPlating.RotArmorBlock(cache, barrelTip + fwd * 2f - up * 6f, 8f, 4f, gunRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight);

        // Crisp brief muzzle flash core right at barrelTip when firing.
        if (muzzleFlash > 0)
        {
            float flashFrac = MathHelper.Clamp(muzzleFlash / 6f, 0f, 1f) * BattleEffects.Flash;
            Color mCol = overclock ? ColossusData.SiegeCore : ColossusData.PlasmaCore;
            ColossusPlating.Box(cache, barrelTip + fwd * 6f, 10f, 12f, mCol * flashFrac, gunRot);
            ColossusPlating.Box(cache, barrelTip + fwd * 4f, 6f, 6f, Color.White * flashFrac, gunRot);
        }

        // 4. Fixed Outer Armored Forearm Gun-Cradle & Breech Shield (stays anchored at armPivot while barrel kicks!).
        ColossusPlating.RotArmorBlock(cache, armPivot - fwd * 4f, 34f, 24f, gunRot, facing,
            pal.CrimDark, pal.CrimMid, pal.CrimLight, pal.GoldBright, pal.GoldDark);
        ColossusPlating.RotArmorBlock(cache, armPivot - fwd * 4f + up * 2f, 18f, 12f, gunRot, facing,
            pal.SteelDark, pal.SteelMid, pal.SteelLight, pal.GoldMid);
    }

    private static void DrawDescentThrusters(List<DrawData> cache, Vector2 pelvis, Vector2 torsoCenter, int facing, float descentProgress)
    {
        float flicker = 0.80f + 0.20f * MathF.Sin(Main.GameUpdateCount * 1.9f);
        float jetH = ColossusPlating.Size2((44f + 26f * descentProgress) * flicker);
        float flash = BattleEffects.Flash;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 nozzle = ColossusPlating.Snap2(pelvis + new Vector2(side * 42f, 16f));
            // Armored thruster nozzle bell.
            ColossusPlating.BevelPlate(cache, nozzle + new Vector2(0f, -4f), 14f, 10f,
                ColossusData.SteelDark, ColossusData.SteelMid, ColossusData.GoldMid, cornerCut: 2f);
            // Stepped retro-thruster flame tongue.
            ColossusPlating.Box(cache, nozzle + new Vector2(0f, jetH * 0.5f), 16f, jetH,
                new Color(90, 210, 255, 0) * (0.72f * flash));
            ColossusPlating.Box(cache, nozzle + new Vector2(0f, jetH * 0.34f), 8f, jetH * 0.62f,
                ColossusData.PlasmaCore * (0.92f * flash));
        }

        // Subtle stabilizing dorsal jet shimmer.
        ColossusPlating.VentPlume(cache, torsoCenter + new Vector2(-28f * facing, -46f),
            new Vector2(-facing * 0.2f, -1f), 0.7f, ColossusData.PlasmaCyan, ColossusData.SteelLight, 0.1f);
    }

    private static float ClampWeaponAngle(Vector2 dir, int facing, float maxUp, float maxDown)
    {
        float localX = Math.Max(0.25f, dir.X * facing);
        float angle = MathF.Atan2(dir.Y, localX);
        angle = MathHelper.Clamp(angle, -maxUp, maxDown);
        return facing == 1 ? angle : MathHelper.Pi - angle;
    }

    private static void ComputeLeg(
        Vector2 footWorld, Vector2 pelvis, int facing, float phase, float speedNorm,
        bool airborne, bool bracing, bool descending, bool isFront,
        out Vector2 hip, out Vector2 knee, out Vector2 ankle, out Vector2 foot)
    {
        float stanceSpread = bracing ? 34f : 22f;
        float sideSign = isFront ? 1f : -1f;
        hip = ColossusPlating.Snap2(pelvis + new Vector2(sideSign * 14f * facing, 8f));

        if (descending || airborne)
        {
            float tuck = descending ? 18f : 12f;
            foot = ColossusPlating.Snap2(footWorld + new Vector2(sideSign * 20f * facing, -tuck + (isFront ? -4f : 4f)));
            knee = ColossusPlating.Snap2(Vector2.Lerp(hip, foot, 0.48f) + new Vector2(facing * 20f, -6f));
            ankle = ColossusPlating.Snap2(Vector2.Lerp(knee, foot, 0.68f) + new Vector2(-facing * 12f, 2f));
            return;
        }

        float moveScale = MathHelper.Clamp(MathF.Abs(speedNorm), 0f, 1f);
        float swing = MathF.Sin(phase) * 32f * moveScale;
        float lift = MathF.Max(0f, -MathF.Cos(phase)) * 20f * moveScale;
        float baseX = sideSign * stanceSpread * facing;

        foot = ColossusPlating.Snap2(footWorld + new Vector2(baseX + swing * facing, -lift));
        Vector2 mid = Vector2.Lerp(hip, foot, 0.45f);
        knee = ColossusPlating.Snap2(mid + new Vector2(facing * (22f + (bracing ? 6f : 0f)), -6f - lift * 0.25f));
        ankle = ColossusPlating.Snap2(Vector2.Lerp(knee, foot, 0.66f) + new Vector2(-facing * 14f, 0f));
    }

    // Heavily armored reverse-joint leg:
    // - Piston-backed knee (twin rear hydraulic pistons + rear knee drum)
    // - Thick segmented thigh cowl
    // - Sculpted forward knee bastion
    // - Thick flared 3-segment armored greaves & ankle bell cuff
    // - Heavy grounded foot with 3-tier stepped forward toes & rear stabilizing heel spur
    private static void DrawLeg(
        List<DrawData> cache,
        Vector2 hip, Vector2 knee, Vector2 ankle, Vector2 foot, int facing,
        Color sDark, Color sMid, Color sLight,
        Color cDark, Color cMid, Color cLight,
        Color trimDark, Color trimBright,
        bool damaged)
    {
        // 1. PISTON-BACKED KNEE ASSEMBLY (rear hydraulic cylinders & actuator drum behind thigh/knee/shin).
        Vector2 thighRear = ColossusPlating.Snap2(hip + new Vector2(-facing * 14f, 6f));
        Vector2 kneeRear = ColossusPlating.Snap2(knee + new Vector2(-facing * 18f, 4f));
        Vector2 ankleRear = ColossusPlating.Snap2(ankle + new Vector2(-facing * 12f, -4f));

        ColossusPlating.Piston(cache, thighRear, kneeRear, 8f, 4f, sDark, sMid, trimDark, trimBright, trimBright);
        ColossusPlating.Piston(cache, kneeRear, ankleRear, 8f, 4f, sDark, sMid, sMid, sLight, trimBright);

        // Rear knee mechanical pivot drum linking the two pistons into the knee joint.
        ColossusPlating.BevelPlate(cache, kneeRear, 14f, 14f, ColossusData.Ink, sDark, sMid, trimDark, cornerCut: 2f);
        ColossusPlating.Box(cache, kneeRear, 4f, 4f, trimBright);

        // 2. THICK SEGMENTED UPPER THIGH ARMOR (hip -> knee).
        ColossusPlating.SegmentedLimbArmor(cache, hip, knee, 26f, 22f, facing, segments: 2,
            sDark, sMid, sLight, cDark, cMid, cLight, trimDark, trimBright);

        // 3. THICK FLARED SEGMENTED GREAVES (knee -> ankle -> foot ankle collar).
        ColossusPlating.SegmentedLimbArmor(cache, knee, ankle, 24f, 32f, facing, segments: 3,
            sDark, sMid, sLight, cDark, cMid, cLight, trimDark, trimBright);

        // Ankle structural strut + heavy flared lower greave bell cuff sitting atop the foot.
        Vector2 footBridge = ColossusPlating.Snap2(foot + new Vector2(0f, -12f));
        ColossusPlating.OutlinedBar(cache, ankle, footBridge, 16f, sDark, sMid);

        Vector2 cuffPos = ColossusPlating.Snap2(Vector2.Lerp(ankle, footBridge, 0.55f) + new Vector2(facing * 4f, 2f));
        ColossusPlating.BevelPlate(cache, cuffPos, 36f, 16f, sDark, sMid, sLight, trimDark, trimBright, cornerCut: 4f);
        // Crimson layered shin shield on front of the flared ankle cuff.
        ColossusPlating.BevelPlate(cache, cuffPos + new Vector2(facing * 6f, 0f), 18f, 12f,
            cDark, cMid, cLight, null, trimBright, cornerCut: 2f);

        // 4. HEAVY ARMORED KNEE BASTION / POLEYN (drawn over thigh-shin intersection).
        ColossusPlating.BevelPlate(cache, knee + new Vector2(facing * 2f, 0f), 26f, 24f,
            sDark, sMid, sLight, trimBright, trimDark, cornerCut: 4f);
        ColossusPlating.BevelPlate(cache, knee + new Vector2(facing * 6f, 0f), 16f, 16f,
            cDark, cMid, cLight, trimBright, null, cornerCut: 2f);
        // Mechanical knee hinge bolt boss.
        ColossusPlating.Box(cache, knee + new Vector2(-facing * 4f, 2f), 8f, 8f, ColossusData.Ink);
        ColossusPlating.Box(cache, knee + new Vector2(-facing * 4f, 2f), 4f, 4f, trimBright);

        if (damaged)
        {
            Vector2 greaveMid = ColossusPlating.Snap2(Vector2.Lerp(knee, ankle, 0.5f));
            ColossusPlating.Rect(cache, greaveMid.X - 2f, greaveMid.Y - 2f, 6f, 4f, ColossusData.Ink);
        }

        // 5. HEAVY GROUNDED FOOT WITH STEPPED TOES & REAR STABILIZING HEEL SPUR (bottom flush on foot.Y!).
        DrawHeavySteppedFoot(cache, foot, ankle, facing, sDark, sMid, sLight, cDark, cMid, cLight, trimDark, trimBright);
    }

    private static void DrawHeavySteppedFoot(
        List<DrawData> cache,
        Vector2 foot,
        Vector2 ankle,
        int facing,
        Color sDark, Color sMid, Color sLight,
        Color cDark, Color cMid, Color cLight,
        Color trimDark, Color trimBright)
    {
        float fx = ColossusPlating.Snap2(foot.X);
        float fy = ColossusPlating.Snap2(foot.Y);

        // Rear stabilizing heel brace strut connecting ankle down to rear heel spur.
        Vector2 heelAnchor = new(fx - facing * 18f, fy - 6f);
        ColossusPlating.OutlinedBar(cache, ankle + new Vector2(-facing * 4f, 4f), heelAnchor, 8f, sDark, sMid);

        // Unified heavy footpad sole outline sitting strictly flush on ground line (fy).
        float soleLeft = facing > 0 ? fx - 24f : fx - 28f;
        ColossusPlating.Rect(cache, soleLeft - 2f, fy - 6f, 56f, 6f, ColossusData.Ink);
        ColossusPlating.Rect(cache, soleLeft, fy - 4f, 52f, 2f, sDark);

        // Rear armored heel spur claw (2 stepped tiers).
        float heelX = facing > 0 ? fx - 24f : fx + 10f;
        ColossusPlating.Rect(cache, heelX - 2f, fy - 12f, 18f, 10f, ColossusData.Ink);
        ColossusPlating.Rect(cache, heelX, fy - 10f, 14f, 6f, sDark);
        ColossusPlating.Rect(cache, heelX + (facing > 0 ? 4f : 0f), fy - 10f, 10f, 4f, sMid);
        ColossusPlating.Rect(cache, heelX + (facing > 0 ? 2f : 8f), fy - 10f, 4f, 2f, trimDark);

        // Central heavy armored foot block / metatarsal bridge.
        ColossusPlating.BevelPlate(cache, new Vector2(fx, fy - 9f), 26f, 14f,
            sDark, sMid, sLight, trimBright, sDark, cornerCut: 2f);

        // Stepped forward heavy toe claw (3 crisp descending tiers down to floor line!).
        // Tier 1 (upper toe knuckle, crimson armor cap + gold rim).
        float t1X = facing > 0 ? fx + 8f : fx - 20f;
        ColossusPlating.Rect(cache, t1X - 2f, fy - 14f, 16f, 12f, ColossusData.Ink);
        ColossusPlating.Rect(cache, t1X, fy - 12f, 12f, 8f, cDark);
        ColossusPlating.Rect(cache, t1X, fy - 12f, 12f, 6f, cMid);
        ColossusPlating.Rect(cache, t1X + (facing > 0 ? 0f : 2f), fy - 12f, 10f, 2f, cLight);
        ColossusPlating.Rect(cache, t1X + (facing > 0 ? 8f : 0f), fy - 12f, 4f, 6f, trimBright);

        // Tier 2 (mid stepped armored toe).
        float t2X = facing > 0 ? fx + 16f : fx - 26f;
        ColossusPlating.Rect(cache, t2X - 2f, fy - 10f, 14f, 10f, ColossusData.Ink);
        ColossusPlating.Rect(cache, t2X, fy - 8f, 10f, 6f, sDark);
        ColossusPlating.Rect(cache, t2X, fy - 8f, 10f, 4f, sMid);
        ColossusPlating.Rect(cache, t2X + (facing > 0 ? 0f : 2f), fy - 8f, 8f, 2f, sLight);

        // Tier 3 (front heavy toe-claw tip planted on ground).
        float t3X = facing > 0 ? fx + 22f : fx - 30f;
        ColossusPlating.Rect(cache, t3X - 2f, fy - 8f, 12f, 8f, ColossusData.Ink);
        ColossusPlating.Rect(cache, t3X, fy - 6f, 8f, 4f, sMid);
        ColossusPlating.Rect(cache, t3X + (facing > 0 ? 2f : 0f), fy - 6f, 6f, 2f, trimBright);

        // Secondary foreground side toe spur for chunky industrial multi-toe silhouette.
        float sideToeX = facing > 0 ? fx + 6f : fx - 16f;
        ColossusPlating.Rect(cache, sideToeX - 2f, fy - 8f, 14f, 8f, ColossusData.Ink);
        ColossusPlating.Rect(cache, sideToeX, fy - 6f, 10f, 4f, sMid);
        ColossusPlating.Rect(cache, sideToeX + 2f, fy - 6f, 6f, 2f, sLight);
    }

    // Draws the Towering Titan Industrial Production Line (Drydock Gantry) near Conquest.Site(2).
    internal static void DrawFactoryGantry(List<DrawData> cache, Vector2 gantryGround, ColossusSystem sys)
    {
        Vector2 ground = ColossusPlating.Snap2(gantryGround);
        Color worldLight = Lighting.GetColor(ground.ToTileCoordinates());
        Color gDark = Shade(ColossusData.GantryDark, worldLight);
        Color gMid = Shade(ColossusData.GantryMid, worldLight);
        Color gLight = Shade(ColossusData.GantryLight, worldLight);
        Color haz = Shade(ColossusData.HazardYellow, worldLight);

        const float halfSpan = 104f;
        const float towerH = 296f;

        // 1. Concrete & ferrocrete drydock foundation platform with hazard chevrons.
        ColossusPlating.BevelPlate(cache, ground + new Vector2(0f, -6f), halfSpan * 2f + 44f, 12f, gDark, gMid, gLight, cornerCut: 2f);
        for (int i = -4; i <= 4; i++)
        {
            if ((i & 1) == 0)
                ColossusPlating.Box(cache, ground + new Vector2(i * 22f, -6f), 12f, 6f, haz);
        }

        // 2. Twin Vertical Steel Gantry Lattice Towers (left & right).
        for (int side = -1; side <= 1; side += 2)
        {
            float tx = ground.X + side * halfSpan;
            Vector2 tBase = new(tx, ground.Y - 12f);
            Vector2 tTop = new(tx, ground.Y - towerH);

            // Outer & inner vertical steel columns.
            ColossusPlating.OutlinedBar(cache, tBase + new Vector2(-10f, 0f), tTop + new Vector2(-10f, 0f), 8f, gDark, gMid);
            ColossusPlating.OutlinedBar(cache, tBase + new Vector2(10f, 0f), tTop + new Vector2(10f, 0f), 8f, gDark, gMid);

            // Diagonal industrial truss cross-bracing.
            for (int seg = 0; seg < 6; seg++)
            {
                float y0 = tBase.Y - seg * 46f;
                float y1 = y0 - 46f;
                ColossusPlating.Segment(cache, new Vector2(tx - 10f, y0), new Vector2(tx + 10f, y1), 3f, gMid);
                ColossusPlating.Segment(cache, new Vector2(tx + 10f, y0), new Vector2(tx - 10f, y1), 3f, gDark);
                // Side catwalk arms facing inward toward the Titan.
                if (seg is 1 or 3 or 5)
                {
                    float armLen = sys.IsBuilt && sys.State != ColossusState.Docked ? 16f : 34f;
                    Vector2 armStart = new(tx - side * 10f, y1 + 10f);
                    Vector2 armEnd = armStart - new Vector2(side * armLen, 0f);
                    ColossusPlating.OutlinedBar(cache, armStart, armEnd, 6f, gMid, gLight);
                }
            }

            // Tower top beacon lamp.
            Color beaconCol = sys.IsBuilt
                ? (sys.State == ColossusState.Docked ? ColossusData.PlasmaCyan : ColossusData.SiegeAmber)
                : (sys.TaskActive ? ColossusData.SiegeAmber : ColossusData.HazardYellow * 0.7f);
            float blink = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 0.14f + side);
            ColossusPlating.Box(cache, tTop + new Vector2(0f, -8f), 12f, 10f, ColossusData.Ink);
            ColossusPlating.Box(cache, tTop + new Vector2(0f, -8f), 8f, 6f, beaconCol * (blink * BattleEffects.Flash));
        }

        // 3. Overhead Traveling Bridge Crane Beam + Diegetic 4-Stage Status Lamps.
        Vector2 bridgeCenter = ground + new Vector2(0f, -towerH + 10f);
        ColossusPlating.BevelPlate(cache, bridgeCenter, halfSpan * 2f + 36f, 18f, gDark, gMid, gLight, cornerCut: 2f);

        // 4 Stage indicator lamps mounted across the overhead gantry bridge.
        for (int s = 0; s < ColossusData.TotalStages; s++)
        {
            float lx = ground.X + (s - 1.5f) * 34f;
            Vector2 lampPos = new(lx, bridgeCenter.Y);
            Color lCol = s < sys.Stage
                ? ColossusData.PlasmaCyan
                : (s == sys.Stage && sys.IsCurrentStageInvested ? ColossusData.SiegeAmber : ColossusData.SteelDark);
            ColossusPlating.Box(cache, lampPos, 22f, 10f, ColossusData.Ink);
            ColossusPlating.Box(cache, lampPos, 18f, 6f, lCol);
        }

        // Live diegetic fabrication progress bar tucked under the bridge crane.
        if (!sys.IsBuilt)
        {
            Vector2 barCenter = bridgeCenter + new Vector2(0f, 16f);
            ColossusPlating.Box(cache, barCenter, 136f, 8f, ColossusData.Ink);
            float fillW = Math.Clamp(sys.TaskProgress, 0, 100) * 1.32f;
            if (fillW >= 2f)
            {
                Color barCol = sys.TaskActive ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan;
                ColossusPlating.Box(cache, new Vector2(barCenter.X - 66f + fillW * 0.5f, barCenter.Y), fillW, 4f, barCol);
            }
        }

        // 4. Animated Overhead Hoist Trolley & Welding Laser Arcs.
        float trolleyX = sys.TaskActive
            ? MathF.Sin(Main.GameUpdateCount * 0.045f) * 62f
            : (sys.IsBuilt ? -64f : MathF.Sin(Main.GameUpdateCount * 0.015f) * 24f);
        Vector2 trolley = ColossusPlating.Snap2(new Vector2(ground.X + trolleyX, bridgeCenter.Y + 12f));
        ColossusPlating.BevelPlate(cache, trolley, 26f, 14f, gDark, gMid, haz, cornerCut: 2f);

        if (!sys.IsBuilt)
        {
            float hookY = ground.Y - 62f - sys.Stage * 42f;
            Vector2 hook = ColossusPlating.Snap2(new Vector2(trolley.X, Math.Max(trolley.Y + 24f, hookY)));
            ColossusPlating.Segment(cache, trolley + new Vector2(-6f, 6f), hook + new Vector2(-4f, 0f), 2f, gLight);
            ColossusPlating.Segment(cache, trolley + new Vector2(6f, 6f), hook + new Vector2(4f, 0f), 2f, gLight);
            ColossusPlating.BevelPlate(cache, hook, 18f, 10f, gDark, haz, ColossusData.GoldBright, cornerCut: 2f);

            if (sys.TaskActive)
            {
                float arcFlicker = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 1.3f);
                Vector2 weldTarget = hook + new Vector2(MathF.Sin(Main.GameUpdateCount * 0.35f) * 14f, 22f);
                ColossusPlating.Segment(cache, hook + new Vector2(0f, 6f), weldTarget, 4f, ColossusData.SiegeAmber * (arcFlicker * BattleEffects.Flash));
                ColossusPlating.Box(cache, weldTarget, 10f, 10f, Color.White * (arcFlicker * BattleEffects.Flash));
            }
        }

        // 5. The Titan Physically Assembled Inside the Drydock!
        // Visible during construction Stages 0..3 AND when Stage 4 is Docked; empty bay when Deployed/Stationed!
        if (!sys.IsBuilt || sys.State == ColossusState.Docked)
        {
            int renderStage = sys.IsBuilt ? 4 : sys.Stage;
            if (!sys.IsBuilt && sys.Stage == 0 && sys.IsCurrentStageInvested)
                renderStage = 1;

            Vector2 idleAim = ground + new Vector2(280f, -150f);
            float hullRatio = sys.IsBuilt ? MathHelper.Clamp(sys.Hull / (float)ColossusData.MaxHull, 0f, 1f) : 1f;
            DrawTitan(
                cache,
                ground + new Vector2(0f, -12f),
                facing: 1,
                aimWorld: idleAim,
                walkPhase: 0f,
                speedNorm: 0f,
                airborne: false,
                landSquashRatio: 0f,
                armRecoil: sys.TaskActive && sys.Stage == 2 ? MathF.Abs(MathF.Sin(Main.GameUpdateCount * 0.25f)) * 0.45f : 0f,
                shoulderRecoil: 0f,
                heat: sys.TaskActive ? 45 : 0,
                siegePhase: ColossusSiegePhase.None,
                siegeTicks: 0,
                overheated: false,
                builtStage: renderStage,
                descending: false,
                descentProgress: 0f,
                stationed: !sys.IsBuilt || sys.State == ColossusState.Docked,
                hullRatio: hullRatio,
                ventTicks: sys.TaskActive ? 22 : 0,
                muzzleFlash: 0);
        }
        else
        {
            // Bay is empty because the Titan is actively deployed or stationed in the field!
            float blink = 0.55f + 0.45f * MathF.Sin(Main.GameUpdateCount * 0.12f);
            ColossusPlating.GroundBrackets(cache, ground + new Vector2(0f, -12f), 64f, 28f, ColossusData.SiegeAmber * blink);
        }
    }
}

// Draws world-space Factory Drydock Gantry and Stationed Colossus behind players (zero SpriteBatch.Begin/End).
public sealed class ColossusBackdropLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => PlayerDrawLayers.BeforeFirstVanillaLayer;

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        !drawInfo.headOnlyRender && drawInfo.shadow == 0 &&
        drawInfo.drawPlayer.whoAmI == Main.myPlayer &&
        !Main.gameMenu && ColossusSystem.Instance != null;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        var sys = ColossusSystem.Instance;
        if (sys == null) return;
        Player local = drawInfo.drawPlayer;

        // 1. Factory Drydock Production Line near Conquest.Site(2).
        Vector2 gantry = sys.ResolveGantryPos();
        if (gantry != Vector2.Zero && local.DistanceSQ(gantry) <= 2600f * 2600f)
            ColossusMechArt.DrawFactoryGantry(drawInfo.DrawDataCache, gantry, sys);

        // 2. Stationed Autonomous Sentry Colossus in the field.
        if (sys.State == ColossusState.Stationed && sys.StationedPos != Vector2.Zero &&
            local.DistanceSQ(sys.StationedPos) <= 2600f * 2600f)
        {
            Vector2 aim = sys.SentryAim != Vector2.Zero
                ? sys.SentryAim
                : sys.StationedPos + new Vector2(sys.Facing * 280f, -140f);
            float hullRatio = MathHelper.Clamp(sys.Hull / (float)ColossusData.MaxHull, 0f, 1f);
            ColossusMechArt.DrawTitan(
                drawInfo.DrawDataCache,
                sys.StationedPos,
                sys.Facing,
                aim,
                walkPhase: 0f,
                speedNorm: 0f,
                airborne: false,
                landSquashRatio: 0f,
                armRecoil: sys.SentryRecoil,
                shoulderRecoil: 0f,
                heat: sys.Heat,
                siegePhase: ColossusSiegePhase.None,
                siegeTicks: 0,
                overheated: false,
                builtStage: 4,
                descending: false,
                descentProgress: 0f,
                stationed: true,
                hullRatio: hullRatio,
                ventTicks: sys.VentTicks,
                muzzleFlash: sys.SentryRecoil > 0.55f ? 4 : 0);

            // Subtle board-range ground brackets when local player is close to the Stationed Titan.
            if (local.DistanceSQ(sys.StationedPos) <= ColossusData.BoardRange * ColossusData.BoardRange)
            {
                float pulse = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 0.14f);
                ColossusMechArt.GroundBrackets(drawInfo.DrawDataCache, sys.StationedPos, 66f, 24f,
                    ColossusData.PlasmaCyan * pulse);
            }
        }
    }
}

// Draws the Piloted / Descending Siege Colossus & Combat Aim/Siege Targeting Overlays (zero SpriteBatch.Begin/End).
public sealed class ColossusLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => PlayerDrawLayers.AfterLastVanillaLayer;

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.headOnlyRender || drawInfo.shadow > 0 || Main.gameMenu)
            return false;
        var sys = ColossusSystem.Instance;
        return sys != null && sys.IsPilotedBy(drawInfo.drawPlayer);
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        var sys = ColossusSystem.Instance;
        if (sys == null) return;

        Player p = drawInfo.drawPlayer;
        bool descending = sys.State == ColossusState.Descending;
        float descentRatio = descending && sys.DescentTotal > 0
            ? MathHelper.Clamp(1f - sys.Descent / (float)sys.DescentTotal, 0f, 1f)
            : 1f;

        Vector2 foot = drawInfo.Position + new Vector2(p.width * 0.5f, p.height - sys.DescentHeight + p.gfxOffY);
        int facing = p.whoAmI == Main.myPlayer && !descending
            ? (Main.MouseWorld.X >= p.Center.X ? 1 : -1)
            : sys.Facing;
        Vector2 aim = p.whoAmI == Main.myPlayer && !descending ? Main.MouseWorld : sys.Aim;

        // Drop-zone landing brackets while descending.
        if (descending)
        {
            Vector2 pad = drawInfo.Position + new Vector2(p.width * 0.5f, p.height + p.gfxOffY);
            ColossusMechArt.GroundBrackets(drawInfo.DrawDataCache, pad, 76f, 34f, ColossusData.GoldBright * 0.90f);
            ColossusMechArt.Segment(drawInfo.DrawDataCache, foot, pad, 2f, ColossusData.PlasmaCyan * 0.45f);
            ColossusMechArt.Ring(drawInfo.DrawDataCache, pad - Vector2.UnitY * 14f, 62f - 22f * descentRatio,
                ColossusData.GoldBright * 0.85f, 2f, 16, Main.GameUpdateCount * 0.08f);
        }

        // Render the towering articulated Siege Colossus!
        float hullRatio = MathHelper.Clamp(sys.Hull / (float)ColossusData.MaxHull, 0f, 1f);
        ColossusMechArt.DrawTitan(
            drawInfo.DrawDataCache,
            foot,
            facing,
            aim,
            walkPhase: sys.WalkPhase,
            speedNorm: MathHelper.Clamp(p.velocity.X / 5.0f, -1f, 1f),
            airborne: p.velocity.Y != 0f,
            landSquashRatio: sys.LandSquash / 24f,
            armRecoil: sys.ArmRecoil,
            shoulderRecoil: sys.ShoulderRecoil,
            heat: sys.Heat,
            siegePhase: sys.SiegePhase,
            siegeTicks: sys.SiegeTicks,
            overheated: sys.OverheatTicks > 0,
            builtStage: 4,
            descending: descending,
            descentProgress: descentRatio,
            stationed: false,
            hullRatio: hullRatio,
            ventTicks: sys.VentTicks,
            muzzleFlash: sys.MuzzleFlash);

        // Local pilot world-space combat overlays: Siege Strike corridor & Primary firing sightline/reticle.
        if (p.whoAmI != Main.myPlayer || descending || Main.playerInventory || Main.hideUI || p.mouseInterface)
            return;

        if (sys.SiegePhase == ColossusSiegePhase.Charging)
        {
            Vector2 emitter = ColossusSystem.GetSiegeEmitter(foot, facing, sys.ShoulderRecoil);
            Vector2 dir = (sys.SiegeTarget - emitter).SafeNormalize(Vector2.UnitX * facing);
            float len = MathHelper.Clamp(Vector2.Distance(emitter, sys.SiegeTarget), 260f, ColossusData.MaxAimRange);
            Vector2 end = Targeting.End(emitter, dir, Math.Max(len, 720f));
            float chargeFrac = 1f - sys.SiegeTicks / (float)ColossusData.SiegeChargeTicks;
            Vector2 perp = new(-dir.Y, dir.X);
            float halfW = MathHelper.Lerp(54f, 22f, chargeFrac);

            // Converging Siege Corridor warning rails (crystal clear telegraph even at low effects!)
            ColossusMechArt.Segment(drawInfo.DrawDataCache, emitter + perp * halfW, end + perp * halfW, 2f, ColossusData.SiegeAmber * 0.78f);
            ColossusMechArt.Segment(drawInfo.DrawDataCache, emitter - perp * halfW, end - perp * halfW, 2f, ColossusData.SiegeAmber * 0.78f);
            ColossusMechArt.Segment(drawInfo.DrawDataCache, emitter, end, 4f + chargeFrac * 6f, ColossusData.SiegeCore * (0.45f + 0.45f * chargeFrac));
            ColossusMechArt.Ring(drawInfo.DrawDataCache, end, MathHelper.Lerp(96f, 34f, chargeFrac),
                ColossusData.SiegeAmber * 0.92f, 3f, 18, Main.GameUpdateCount * 0.12f);
            return;
        }

        // Primary firing sightline & dynamic reticle.
        Vector2 muzzle = ColossusSystem.GetPlasmaMuzzle(foot, facing, aim, sys.ArmRecoil, out Vector2 mDir);
        float sightLen = Math.Min(Vector2.Distance(muzzle, aim), 520f);
        Vector2 sightEnd = Targeting.End(muzzle, mDir, sightLen);
        Color optic = sys.OverheatTicks > 0 ? Color.OrangeRed
            : (sys.IsOverclocked ? ColossusData.SiegeAmber : ColossusData.PlasmaCyan);
        ColossusMechArt.Segment(drawInfo.DrawDataCache, muzzle + mDir * 12f, sightEnd, 2f, optic * 0.28f);

        float spread = 22f + sys.ArmRecoil * 10f;
        ColossusMechArt.Ring(drawInfo.DrawDataCache, aim, spread, optic * 0.85f, 2f, 12, Main.GameUpdateCount * 0.03f);
        ColossusMechArt.Box(drawInfo.DrawDataCache, aim, 4f, 4f, Color.White * 0.9f);
    }
}
