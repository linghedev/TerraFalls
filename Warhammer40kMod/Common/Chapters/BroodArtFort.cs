using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class BroodArt
{
    // =========================================================================
    // Imperial Fortifications, Sloped-Armor Tracking Wing Turrets & Garrison
    //   - Gothic Aegis Bastion with sloped ferrocrete glacis, arched open
    //     central command alcove (never blocks player torso), sandbag cover,
    //     and integrated user assets (DropPod, Dreadnought, Relay, Standard).
    //   - Multi-pose animated Imperial Garrison silhouettes that track active
    //     threats, brace on shockwaves, fire staggered las-volleys, and salute.
    //   - Heavy sloped-armor Tarantula/Sabre wing turrets at s.Left / s.Right:
    //     pivot strictly at groundPos - (0, 44), dynamically aim twin barrels
    //     at the exact same nearest line-of-sight wave enemy that ChapterSiege
    //     targets, keep top strictly below -76px so controller HUD/repair bars
    //     at -87..-105px never overlap, and omit duplicate turret health bars.
    // =========================================================================

    // Extra cold-iron / ferrocrete / sandbag / auspex shades (harmonized with BroodArt.cs palette)
    private static readonly Color ConcreteShadow = new(56, 48, 56);
    private static readonly Color ConcreteMid = new(96, 86, 88);
    private static readonly Color ConcreteRim = new(146, 134, 124);
    private static readonly Color SandbagDark = new(102, 84, 62);
    private static readonly Color SandbagMid = new(146, 122, 88);
    private static readonly Color SandbagRim = new(184, 158, 114);
    private static readonly Color LasFlashHot = new(255, 118, 92);
    private static readonly Color LasFlashCore = new(255, 232, 184);
    private static readonly Color GuardCoatDark = new(44, 54, 52);
    private static readonly Color GuardCoatMid = new(68, 84, 78);
    private static readonly Color GuardArmorRim = new(112, 130, 122);

    // Compact 2x2 pixel-span descriptors for lively Imperial Garrison defenders.
    // Origin (0,0) = feet center on parapet/ground. Facing +X by default; mirrored for -X.
    // Tone: 0=Ink, 1=ArmorDark, 2=ArmorMid, 3=ArmorBright, 4=IronDark, 5=IronRim,
    //       6=GoldBright, 7=Visor/Laser, 8=CrimsonCloak, 9=CoatMid
    private readonly struct TrooperSpan
    {
        public readonly sbyte X, Y;
        public readonly byte W, H, Tone;
        public TrooperSpan(sbyte x, sbyte y, byte w, byte h, byte tone)
        { X = x; Y = y; W = w; H = h; Tone = tone; }
    }

    // Pose A: Kneeling Cadian / Shock-Trooper rifleman braced behind cover (~28px tall)
    private static readonly TrooperSpan[] KneelingRifleman =
    {
        // Compact silhouette ink outline
        new(-3, -13, 6, 4, 0),   // Flared flak helmet
        new(-6, -10, 9, 5, 0),   // Backpack + hunched armored torso
        new(-5, -5, 8, 5, 0),    // Kneeling knee & grounded boot
        // Interior 3-tier shading
        new(-5, -9, 2, 4, 4),    // Field vox-pack
        new(-2, -12, 4, 2, 2),   // Helmet dome
        new(-2, -12, 2, 1, 3),   // Helmet rim highlight
        new(1, -11, 2, 1, 7),    // Visor / optic glint
        new(-3, -9, 4, 4, 9),    // Tunic / flak cuirass
        new(-2, -9, 3, 2, 3),    // Shoulder pauldron
        new(-1, -7, 2, 1, 6),    // Aquila chest badge
        new(-4, -5, 3, 3, 1),    // Back kneeling leg
        new(-4, -2, 3, 2, 4),    // Back boot
        new(-1, -4, 3, 2, 2),    // Forward bent knee
        new(0, -2, 3, 2, 4),     // Forward boot
    };

    // Pose B: Standing Astartes / Veteran Defender with wide pauldrons & cloak (~34px tall)
    private static readonly TrooperSpan[] StandingVeteran =
    {
        // Silhouette ink backing
        new(-3, -16, 6, 4, 0),   // Mk.VII helmet
        new(-7, -14, 4, 6, 0),   // Power pack
        new(-6, -12, 11, 6, 0),  // Oversized pauldrons + chest
        new(-5, -6, 9, 6, 0),    // Greaves & sabatons
        // Interior 3-tier shading
        new(-6, -13, 2, 4, 4),   // Power pack vents
        new(-6, -13, 1, 1, 5),   // Pack vent rim
        new(-6, -8, 2, 6, 8),    // Crimson tactical tabard / cloak edge
        new(-2, -15, 4, 2, 2),   // Helmet crown
        new(-2, -15, 2, 1, 3),   // Helmet highlight
        new(0, -14, 2, 1, 7),    // Crimson eye lenses
        new(-5, -11, 3, 3, 3),   // Back pauldron
        new(-2, -11, 4, 4, 2),   // Armored breastplate
        new(-1, -10, 2, 1, 6),   // Golden Aquila
        new(1, -11, 3, 3, 3),    // Forward pauldron
        new(-4, -6, 3, 4, 1),    // Back leg greave
        new(-4, -2, 3, 2, 2),    // Back sabaton
        new(0, -6, 3, 4, 1),     // Forward leg greave
        new(0, -2, 3, 2, 2),     // Forward sabaton
    };

    // Pose C: Officer / Banner-Guard Sergeant with raised blade / auspex arm (~34px tall)
    private static readonly TrooperSpan[] OfficerSilhouette =
    {
        new(-3, -16, 6, 4, 0),   // Crested officer helm
        new(-1, -18, 3, 2, 0),   // Helm plume outline
        new(-6, -12, 11, 6, 0),  // Mantle & chest
        new(-5, -6, 9, 6, 0),    // Striding legs
        // Interior
        new(0, -17, 2, 2, 8),    // Crimson helm crest
        new(-2, -15, 4, 2, 2),   // Helmet
        new(0, -14, 2, 1, 6),    // Gold visor trim
        new(-6, -11, 2, 8, 8),   // Flowing crimson officer cape
        new(-4, -11, 3, 3, 6),   // Gold trim pauldron
        new(-1, -11, 4, 4, 2),   // Cuirass
        new(0, -10, 2, 1, 6),    // Aquila
        new(2, -11, 2, 3, 3),    // Raised sword shoulder
        new(-4, -6, 3, 6, 1),    // Back leg
        new(0, -6, 3, 6, 2),     // Forward leg
    };

    // =========================================================================
    // Target Acquisition Helper (100% Read-Only Mirror of ChapterSiege.Gun)
    // =========================================================================

    private static bool TryFindTurretTarget(Vector2 pivot, float maxRange, out Vector2 targetPos, out float distSq)
    {
        targetPos = default;
        distSq = maxRange * maxRange;
        var world = ChapterWorld.World;
        if (world == null || !world.Active)
            return false;

        bool found = false;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!world.Ours(n) || n.friendly || n.immortal || n.dontTakeDamage || n.life <= 0)
                continue;
            float d = n.DistanceSQ(pivot);
            if (d >= distSq || !Collision.CanHitLine(pivot, 2, 2, n.Center, 2, 2))
                continue;
            distSq = d;
            targetPos = n.Center;
            found = true;
        }
        return found;
    }

    private static bool TryFindFlankThreat(Vector2 from, float maxRange, out Vector2 threatPos)
    {
        threatPos = default;
        float best = maxRange * maxRange;
        var world = ChapterWorld.World;
        if (world == null || !world.Active)
            return false;

        bool found = false;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!world.Ours(n) || n.friendly || n.life <= 0)
                continue;
            float d = n.DistanceSQ(from);
            if (d >= best)
                continue;
            best = d;
            threatPos = n.Center;
            found = true;
        }
        return found;
    }

    // =========================================================================
    // 1. Fortified Gothic Imperial Bastion & Garrison (Recessed Behind Play Lane)
    // =========================================================================

    private static void DrawImperialBastion(
        SpriteBatch b, in ChapterScene s, float fade, bool reduced, float flash)
    {
        Vector2 center = s.Center;
        float screenCenterX = center.X - Main.screenPosition.X;
        if (screenCenterX < -540f || screenCenterX > Main.screenWidth + 540f)
            return;

        bool lost = s.Phase == Act.Lost;
        bool won = s.Phase == Act.Won;
        bool combat = s.Phase is Act.Siege or Act.Duel;
        float time = s.Age;

        // Keep bastion slightly recessed in contrast/alpha so foreground player, knight & enemies pop crisply.
        float alpha = fade * (lost ? 0.78f : 0.90f);
        Color lightTint = SampleTint(center - new Vector2(0f, 36f), 0.44f, lost ? HiveAbyss : Color.Transparent, lost ? 0.30f : 0f);

        float baseY = Snap2(center.Y);
        Color ironDeepL = ApplyTint(IronDeep, lightTint);
        Color ironDarkL = ApplyTint(IronDark, lightTint);
        Color ironMidL = ApplyTint(IronMid, lightTint);
        Color ironRimL = ApplyTint(IronRim, lightTint);
        Color concDarkL = ApplyTint(ConcreteShadow, lightTint);
        Color concMidL = ApplyTint(ConcreteMid, lightTint);
        Color concRimL = ApplyTint(ConcreteRim, lightTint);
        Color goldDarkL = ApplyTint(GoldDark, lightTint);
        Color goldMidL = ApplyTint(GoldMid, lightTint);
        Color goldBrightL = ApplyTint(GoldBright, lightTint);

        // --- Layer A: Rear Flanking Heavy Imperial Assets (DropPod left, Dreadnought right) ---
        if (TryGetFieldTexture("DropPod", out Texture2D pod))
        {
            float podX = Snap2(center.X - 166f);
            float podY = Snap2(SurfaceY(in s, podX) + 2f);
            // Scorched armored landing pad plate grounding the DropPod
            SlopedPlinthWorld(b, podX, podY, 56f, 44f, 8f, ironDeepL, ironDarkL, ironMidL, alpha * 0.88f);
            Rectangle podSrc = pod.Frame(1, 5, 0, 4);
            Color podTint = Color.Lerp(ApplyTint(Color.White, lightTint), IronDeep, 0.22f) * (alpha * 0.94f);
            b.Draw(pod, (new Vector2(podX, podY) - Main.screenPosition).Floor(), podSrc, podTint, 0f,
                new Vector2(podSrc.Width * 0.5f, podSrc.Height), 0.92f, SpriteEffects.None, 0f);
        }

        if (TryGetFieldTexture("Dreadnought", out Texture2D dread))
        {
            float dreadX = Snap2(center.X + 162f);
            float dreadY = Snap2(SurfaceY(in s, dreadX) + 2f);
            bool hasThreat = TryFindFlankThreat(new Vector2(dreadX, dreadY - 36f), 580f, out Vector2 dTarget);
            int dFace = hasThreat ? (dTarget.X < dreadX ? -1 : 1) : 1;
            bool dFiring = combat && hasThreat && ((s.Age % 136) < 16);
            int dFrame = dFiring ? 8 : ((s.Age / 34) % 2 == 0 ? 0 : 1);
            Rectangle dSrc = dread.Frame(1, 10, 0, dFrame);
            Color dreadTint = Color.Lerp(ApplyTint(Color.White, lightTint), IronDeep, 0.24f) * (alpha * 0.92f);
            b.Draw(dread, (new Vector2(dreadX, dreadY) - Main.screenPosition).Floor(), dSrc, dreadTint, 0f,
                new Vector2(dSrc.Width * 0.5f, dSrc.Height), 0.82f,
                dFace < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
        }

        // --- Layer B: Sloped-Armor Ferrocrete Wing Ramparts (Left & Right flanking open center!) ---
        // Left wing covers [center - 134 .. center - 38], Right wing covers [center + 38 .. center + 134].
        // Keeping center open as a recessed gothic command arch prevents a solid grey slab behind the player!
        for (int side = -1; side <= 1; side += 2)
        {
            float wingCenterX = Snap2(center.X + side * 86f);
            float wingBaseY = Snap2(SurfaceY(in s, wingCenterX));
            DrawBastionWing(b, wingCenterX, wingBaseY, side, lost, combat, time, alpha, flash, lightTint,
                ironDeepL, ironDarkL, ironMidL, ironRimL,
                concDarkL, concMidL, concRimL, goldDarkL, goldMidL, goldBrightL);
        }

        // --- Layer C: Central Recessed Gothic Command Archway & Vox-Spire ---
        // Two chamfered gothic piers flanking s.Center with an open pointed arch & warm amber altar glow,
        // so the player / Imperial Knight standing at s.Center stands cleanly framed rather than on a grey box!
        float archHalfSpan = 38f;
        float pierW = 18f;
        float pierH = 54f;
        float archTopY = baseY - pierH;

        // Subtle recessed archway shadow backing (low alpha so background sky/terrain breathes through)
        RectWorld(b, center.X - archHalfSpan + 8f, archTopY + 12f, (archHalfSpan - 8f) * 2f, pierH - 12f,
            Ink * (alpha * 0.34f));

        // Stepped gothic lancet arch lintel crowning the open center (overhead at gy - 54..66, above player head!)
        SlopedPlinthWorld(b, center.X, archTopY + 12f, 94f, 66f, 14f, ironDeepL, ironDarkL, ironMidL, alpha);
        // Pointed gothic keystone gable & golden Aquila relief bar
        SlopedPlinthWorld(b, center.X, archTopY - 2f, 52f, 28f, 10f, ironDeepL, ironMidL, ironRimL, alpha);
        RectWorld(b, center.X - 24f, archTopY + 4f, 48f, 4f, goldDarkL * alpha);
        RectWorld(b, center.X - 18f, archTopY + 4f, 36f, 2f, goldBrightL * alpha);

        // Twin chamfered flanking gothic piers with buttress feet
        for (int side = -1; side <= 1; side += 2)
        {
            float px = center.X + side * archHalfSpan;
            // Tapered pier foot
            SlopedPlinthWorld(b, px, baseY, 26f, 18f, 14f, ironDeepL, ironDarkL, ironMidL, alpha);
            // Main armored column
            OutlinedPlateWorld(b, px - pierW * 0.5f, archTopY + 6f, pierW, pierH - 18f,
                concDarkL, concMidL, concRimL, alpha);
            // Gold gothic band + small recessed warm lantern brazier on inner pier face
            RectWorld(b, px - 6f, archTopY + 16f, 12f, 4f, goldDarkL * alpha);
            RectWorld(b, px - 4f, archTopY + 16f, 8f, 2f, goldMidL * alpha);
            if (!lost)
            {
                float flame = 0.72f + 0.28f * MathF.Sin(time * 0.14f + side * 2.1f);
                float lx = px - side * 8f;
                float ly = baseY - 28f;
                BoxWorld(b, lx, ly, 6f, 6f, Ink * (alpha * 0.85f));
                BoxWorld(b, lx, ly, 4f, 4f, GoldMid * (alpha * flame * flash));
                BoxWorld(b, lx, ly - 1f, 2f, 2f, GoldCore * (alpha * flame * flash));
            }
        }

        // Low stepped ground curb stone under arch
        RectWorld(b, center.X - archHalfSpan, baseY - 4f, archHalfSpan * 2f, 6f, Ink * (alpha * 0.85f));
        RectWorld(b, center.X - archHalfSpan + 4f, baseY - 2f, archHalfSpan * 2f - 8f, 4f, concDarkL * (alpha * 0.88f));

        // Central Vox-Relay Spire seated atop the gothic keystone lintel
        if (TryGetFieldTexture("Relay", out Texture2D relay))
        {
            Vector2 relayPos = new(Snap2(center.X), Snap2(archTopY - 10f));
            Color relayTint = Color.Lerp(ApplyTint(Color.White, lightTint), Color.White, 0.22f) * alpha;
            b.Draw(relay, (relayPos - Main.screenPosition).Floor(), null, relayTint, 0f,
                new Vector2(relay.Width * 0.5f, relay.Height), 0.90f, SpriteEffects.None, 0f);

            // Subtle golden vox signal pulse atop the Relay antenna
            if (!lost && !reduced)
            {
                float pulse = 0.55f + 0.45f * MathF.Sin(time * 0.085f);
                BoxWorld(b, relayPos.X, relayPos.Y - 60f, 6f, 6f, GoldBright * (alpha * pulse * 0.72f * flash));
            }
        }

        // Twin Crimson Imperial Standards flanking the arch shoulders
        if (TryGetFieldTexture("Standard", out Texture2D banner))
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float sway = lost
                    ? side * 0.16f
                    : MathF.Sin(time * 0.075f + side * 1.4f) * (won ? 0.065f : 0.04f);
                Vector2 flagPos = new(Snap2(center.X + side * 52f), Snap2(archTopY + 12f));
                Color flagTint = ApplyTint(Color.White, lightTint) * alpha;
                b.Draw(banner, (flagPos - Main.screenPosition).Floor(), null, flagTint, sway,
                    new Vector2(banner.Width * 0.5f, banner.Height), 0.86f,
                    side < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }

        // --- Layer D: Lively Multi-Pose Imperial Garrison Squad (有人有阵型) ---
        DrawGarrisonSquad(b, in s, baseY, alpha, reduced, flash, lightTint);
    }

    // Draws one sloped-armor ferrocrete wing rampart with 45° chamfered outer glacis,
    // cold-iron ribs, glowing firing embrasures, merlons, forward sandbags, and parapet field gun.
    private static void DrawBastionWing(
        SpriteBatch b, float cx, float baseY, int side, bool lost, bool combat, float time, float alpha, float flash,
        Color lightTint,
        Color ironDeepL, Color ironDarkL, Color ironMidL, Color ironRimL,
        Color concDarkL, Color concMidL, Color concRimL,
        Color goldDarkL, Color goldMidL, Color goldBrightL)
    {
        float wallH = 34f;
        float topY = baseY - wallH;

        // 1. Sloped armored outer glacis skirt (trapezoidal profile — never a boxy rectangle!)
        SlopedPlinthWorld(b, cx, baseY, 108f, 88f, 16f, ironDeepL, ironDarkL, ironMidL, alpha);

        // 2. Stepped chamfered ferrocrete upper wall body (tapers inward on outer flank)
        int tiers = 4;
        float tierH = SnapEven((wallH - 12f) / tiers);
        for (int t = 0; t < tiers; t++)
        {
            float insetOuter = t * 4f;
            float w = SnapEven(92f - insetOuter);
            float x = side < 0
                ? cx - 44f + insetOuter
                : cx - 48f;
            float y = baseY - 14f - (t + 1) * tierH;
            RectWorld(b, x - 2f, y - 2f, w + 4f, tierH + 4f, Ink * alpha);
            RectWorld(b, x, y, w, tierH, (t == 0 ? concDarkL : concMidL) * alpha);
            if (t == tiers - 1)
                RectWorld(b, x, y, w, 2f, concRimL * alpha);
        }

        // 3. Riveted sloped steel buttress ribs + dark-gold trim plates
        for (int i = 0; i < 2; i++)
        {
            float bx = cx + (i == 0 ? -22f : 18f);
            SlopedPlinthWorld(b, bx, baseY - 2f, 18f, 10f, wallH - 2f, ironDeepL, ironDarkL, ironMidL, alpha);
            RectWorld(b, bx - 4f, topY + 8f, 8f, 4f, goldDarkL * alpha);
            RectWorld(b, bx - 4f, topY + 8f, 6f, 2f, goldMidL * alpha);
        }

        // 4. Recessed Gothic Firing Embrasure Slit (with warm interior bunker glow)
        float embX = cx - side * 2f;
        float embY = baseY - 22f;
        RectWorld(b, embX - 10f, embY - 6f, 20f, 10f, Ink * alpha);
        RectWorld(b, embX - 8f, embY - 4f, 16f, 6f, ironDeepL * alpha);
        if (!lost)
        {
            float gPulse = 0.65f + 0.35f * MathF.Sin(time * 0.08f + side);
            RectWorld(b, embX - 6f, embY - 2f, 12f, 2f, GoldMid * (alpha * 0.55f * gPulse * flash));
        }

        // 5. Chamfered Gothic Battlement Merlons along parapet crest
        for (int m = 0; m < 3; m++)
        {
            float mx = cx - 34f + m * 28f;
            SlopedPlinthWorld(b, mx + 6f, topY + 2f, 18f, 12f, 8f, concDarkL, concMidL, concRimL, alpha);
        }

        // 6. Forward Stacked Sandbag Barricade hugging the outer base of the wing
        float bagBaseX = cx + side * 34f;
        Color sbDark = ApplyTint(SandbagDark, lightTint);
        Color sbMid = ApplyTint(SandbagMid, lightTint);
        Color sbRim = ApplyTint(SandbagRim, lightTint);
        for (int row = 0; row < 2; row++)
        {
            int count = row == 0 ? 3 : 2;
            for (int k = 0; k < count; k++)
            {
                float sx = bagBaseX + (k - (count - 1) * 0.5f) * 12f;
                float sy = baseY - 4f - row * 6f;
                RectWorld(b, sx - 6f, sy - 4f, 12f, 6f, Ink * (alpha * 0.92f));
                RectWorld(b, sx - 4f, sy - 2f, 8f, 4f, (row == 0 ? sbDark : sbMid) * alpha);
                RectWorld(b, sx - 4f, sy - 2f, 6f, 2f, sbRim * (alpha * 0.85f));
            }
        }

        // 7. Parapet Heavy Perimeter Autocannon (with sloped armored gun shield & threat elevation)
        float gunX = Snap2(cx + side * 14f);
        float gunY = Snap2(topY - 2f);
        bool threat = TryFindFlankThreat(new Vector2(gunX, gunY - 10f), 620f, out Vector2 tPos);
        Vector2 aimDir = threat
            ? (tPos - new Vector2(gunX, gunY - 12f)).SafeNormalize(new Vector2(side * 0.92f, -0.38f))
            : new Vector2(side * 0.92f, -0.38f);
        // Keep parapet gun aiming outward on its assigned flank
        if (MathF.Sign(aimDir.X) != side && MathF.Abs(aimDir.X) > 0.25f)
            aimDir = new Vector2(side * 0.94f, -0.34f);
        aimDir.Y = Math.Clamp(aimDir.Y, -0.78f, 0.12f);
        aimDir = aimDir.SafeNormalize(new Vector2(side, 0f));

        bool firing = !lost && combat && threat && (((int)time + (side < 0 ? 0 : 61)) % 122 < 5);
        float recoil = firing ? 3f : 0f;

        // Sloped gun shield & tripod
        SlopedPlinthWorld(b, gunX, gunY + 2f, 24f, 16f, 12f, ironDeepL, ironDarkL, ironMidL, alpha);
        RectWorld(b, gunX - 6f, gunY - 8f, 12f, 2f, goldBrightL * alpha);

        Vector2 breech = new Vector2(gunX + side * 4f, gunY - 10f) - aimDir * recoil;
        Vector2 muzzle = breech + aimDir * 22f;
        SteppedBarWorld(b, breech, muzzle, 6f, Ink * alpha, 5);
        SteppedBarWorld(b, breech, muzzle, 2f, ironRimL * alpha, 5);
        BoxWorld(b, muzzle.X, muzzle.Y, 6f, 6f, Ink * alpha);
        BoxWorld(b, muzzle.X, muzzle.Y, 2f, 2f, goldMidL * alpha);

        if (firing)
        {
            Vector2 tip = muzzle + aimDir * 5f;
            BoxWorld(b, tip.X, tip.Y, 8f, 8f, LasFlashHot * (alpha * 0.78f * flash));
            BoxWorld(b, tip.X, tip.Y, 4f, 4f, LasFlashCore * (alpha * 0.90f * flash));
        }
    }

    // =========================================================================
    // 2. Animated Multi-Pose Imperial Garrison Squad (Kneeling, Veteran, Officer)
    // =========================================================================

    private static void DrawGarrisonSquad(
        SpriteBatch b, in ChapterScene s, float baseY, float alpha, bool reduced, float flash, Color lightTint)
    {
        float time = s.Age;
        bool lost = s.Phase == Act.Lost;
        bool won = s.Phase == Act.Won;
        bool combat = s.Phase is Act.Siege or Act.Duel;
        bool shockBrace = s.Phase == Act.Descent && s.Tick >= 210 && s.Tick <= 255;

        // 6 defenders: 4 on the parapet ramparts (2 kneeling riflemen, 2 standing veterans),
        // plus 2 forward sandbag flank guards (1 officer, 1 kneeling rifleman).
        ReadOnlySpan<float> xOffsets = stackalloc float[] { -114f, -72f, -54f, 54f, 72f, 114f };
        ReadOnlySpan<byte> poseKinds = stackalloc byte[] { 0, 1, 2, 1, 0, 0 }; // 0=Kneeling, 1=Veteran, 2=Officer
        ReadOnlySpan<byte> onParapet = stackalloc byte[] { 1, 1, 0, 0, 1, 1 };

        for (int i = 0; i < xOffsets.Length; i++)
        {
            int defaultSide = xOffsets[i] < 0f ? -1 : 1;
            float gx = Snap2(s.Center.X + xOffsets[i]);
            float groundY = Snap2(SurfaceY(in s, gx));
            float gy = onParapet[i] == 1 ? Snap2(groundY - 34f) : groundY;

            // Threat-aware facing & weapon elevation!
            bool hasThreat = TryFindFlankThreat(new Vector2(gx, gy - 16f), 640f, out Vector2 threatPos);
            int facing = defaultSide;
            Vector2 aimDir = new(defaultSide, -0.08f);

            if (s.Phase == Act.Descent && s.Tick >= 150)
            {
                // All garrison troopers turn inward & aim at the emerging HiveTyrant at s.Center!
                facing = xOffsets[i] < 0f ? 1 : -1;
                Vector2 bossTarget = s.Center - new Vector2(0f, s.Tick >= 216 ? 120f : 65f);
                aimDir = (bossTarget - new Vector2(gx, gy - 16f)).SafeNormalize(new Vector2(facing, -0.4f));
            }
            else if (hasThreat && combat)
            {
                facing = threatPos.X < gx ? -1 : 1;
                aimDir = (threatPos - new Vector2(gx, gy - 16f)).SafeNormalize(new Vector2(facing, 0f));
                aimDir.Y = Math.Clamp(aimDir.Y, -0.82f, 0.20f);
                aimDir = aimDir.SafeNormalize(new Vector2(facing, 0f));
            }
            else if (s.Phase == Act.Omen && s.Tick < 260)
            {
                // Scanning upward at the arriving bio-mothership
                aimDir = new Vector2(defaultSide * 0.72f, -0.68f).SafeNormalize(new Vector2(defaultSide, -0.5f));
            }
            else if (won)
            {
                // Victory weapon-salute upward!
                aimDir = new Vector2(defaultSide * 0.55f, -0.84f).SafeNormalize(new Vector2(defaultSide, -0.8f));
            }

            // Staggered firing cadence & lively motion bob
            int firePeriod = 74 + i * 17;
            int firePhase = (s.Age + i * 23) % firePeriod;
            bool shooting = !lost && !won && !shockBrace
                && ((combat && hasThreat) || (s.Phase == Act.Descent && s.Tick >= 220 && s.Tick <= 330))
                && firePhase < 6;

            float breathY = won
                ? -MathF.Abs(MathF.Sin(time * 0.13f + i * 0.9f)) * 4f
                : (shockBrace ? 2f : (MathF.Sin(time * 0.06f + i * 1.7f) > 0.65f ? -2f : 0f));
            float recoilX = shooting ? -facing * 2f : 0f;

            byte pose = poseKinds[i];
            ReadOnlySpan<TrooperSpan> body = pose switch
            {
                0 => KneelingRifleman,
                2 => OfficerSilhouette,
                _ => StandingVeteran
            };

            // Draw armored defender silhouette
            DrawTrooperBody(b, gx + recoilX, gy + breathY, facing, pose == 0, body, alpha, lightTint);

            // Draw articulated weapon (aimed rifle/bolter or officer chainsword + bolt pistol)
            float shoulderY = gy + breathY - (pose == 0 ? 16f : 22f);
            Vector2 shoulder = new(gx + recoilX + facing * 2f, shoulderY);

            if (pose == 2)
            {
                // Officer: raised power-sword / chainsword pointing toward threat or skyward on Won
                Vector2 bladeDir = won
                    ? new Vector2(facing * 0.30f, -0.95f)
                    : new Vector2(facing * 0.70f, -0.70f).SafeNormalize(new Vector2(facing, -1f));
                Vector2 hilt = shoulder + new Vector2(facing * 4f, -2f);
                Vector2 tip = hilt + bladeDir * 20f;
                SteppedBarWorld(b, hilt, tip, 6f, Ink * alpha, 5);
                SteppedBarWorld(b, hilt, tip, 2f, ApplyTint(IronRim, lightTint) * alpha, 5);
                BoxWorld(b, hilt.X, hilt.Y, 6f, 4f, ApplyTint(GoldBright, lightTint) * alpha);
                if (!lost && !reduced)
                    BoxWorld(b, tip.X, tip.Y, 2f, 2f, OpticReady * (alpha * 0.85f * flash));
            }
            else
            {
                // Aimed Lasgun / Bolter tracking actual enemy angle!
                float barrelLen = pose == 0 ? 18f : 16f;
                Vector2 stock = shoulder - aimDir * 2f;
                Vector2 muzzle = shoulder + aimDir * barrelLen;
                SteppedBarWorld(b, stock, muzzle, 6f, Ink * alpha, 5);
                SteppedBarWorld(b, stock, muzzle, 2f, ApplyTint(IronMid, lightTint) * alpha, 5);
                BoxWorld(b, muzzle.X, muzzle.Y, 4f, 4f, ApplyTint(IronRim, lightTint) * alpha);

                // Brief crisp las-bolt muzzle flash & short tracer glint on firing ticks
                if (shooting && !reduced)
                {
                    Vector2 flashPos = muzzle + aimDir * 4f;
                    BoxWorld(b, flashPos.X, flashPos.Y, 8f, 6f, LasFlashHot * (alpha * 0.80f * flash));
                    BoxWorld(b, flashPos.X, flashPos.Y, 4f, 4f, LasFlashCore * (alpha * 0.92f * flash));
                    // Short cosmetic bolt streak (only 28px so it never confuses with turret beams!)
                    if (firePhase < 3)
                        SteppedBarWorld(b, flashPos, flashPos + aimDir * 26f, 2f, LasFlashHot * (alpha * 0.55f * flash), 4);
                }
            }
        }
    }

    private static void DrawTrooperBody(
        SpriteBatch b, float footX, float footY, int facing, bool isGuard,
        ReadOnlySpan<TrooperSpan> spans, float alpha, Color lightTint)
    {
        for (int i = 0; i < spans.Length; i++)
        {
            ref readonly TrooperSpan sp = ref spans[i];
            float pw = sp.W * 2f;
            float ph = sp.H * 2f;
            float px = facing >= 0
                ? footX + sp.X * 2f
                : footX - (sp.X + sp.W) * 2f;
            float py = footY + sp.Y * 2f;

            Color c = sp.Tone switch
            {
                0 => Ink,
                1 => ApplyTint(isGuard ? GuardCoatDark : MarineDark, lightTint),
                2 => ApplyTint(isGuard ? GuardCoatMid : MarineMid, lightTint),
                3 => ApplyTint(isGuard ? GuardArmorRim : MarineBright, lightTint),
                4 => ApplyTint(IronDark, lightTint),
                5 => ApplyTint(IronRim, lightTint),
                6 => ApplyTint(GoldBright, lightTint),
                7 => OpticCrit,
                8 => ApplyTint(BannerBright, lightTint),
                _ => ApplyTint(GuardCoatMid, lightTint)
            };
            RectWorld(b, px, py, pw, ph, c * alpha);
        }
    }

    // =========================================================================
    // 3. Heavy Sloped-Armor Tracking Wing Turrets (s.Left & s.Right, Pivot = -44px)
    //    - Tracks exact same nearest wave enemy as ChapterSiege.Gun
    //    - NO duplicate health bar (controller draws bar at -105, repair + at -87)
    //    - Silhouette stays strictly below -76px for clean HUD/repair separation
    // =========================================================================

    private static void DrawWingTurret(
        SpriteBatch b, in ChapterScene s, Vector2 groundPos, int life, int facingSign,
        float deploy, float fade, bool reduced, float flash)
    {
        float sx = groundPos.X - Main.screenPosition.X;
        if (sx < -160f || sx > Main.screenWidth + 160f)
            return;

        float gx = Snap2(groundPos.X);
        float gy = Snap2(groundPos.Y);
        float time = s.Age;

        // Before Omen tick 400: recessed sloped armored subterranean blast-door hatch flush with terrain
        if (deploy <= 0.001f)
        {
            Color hatchDark = Lit(groundPos, IronDeep, 0.45f);
            Color hatchMid = Lit(groundPos, IronDark, 0.48f);
            Color hatchGold = Lit(groundPos, GoldDark, 0.48f);
            SlopedPlinthWorld(b, gx, gy + 2f, 68f, 56f, 8f, hatchDark, hatchMid, Lit(groundPos, IronMid, 0.48f), fade * 0.90f);
            RectWorld(b, gx - 16f, gy - 4f, 32f, 2f, hatchGold * (fade * 0.85f));
            return;
        }

        // Mechanical emergence phases during Omen 400..600:
        //   0.00..0.22: Parting armored blast doors + hydraulic vent steam
        //   0.22..0.86: Sloped-armor turret casemate elevates to pivot gy - 44
        //   0.86..1.00: Recoil stabilizer lock-in & optic power-up
        float hatchOpen = Smooth(Clamp01(deploy / 0.22f));
        float riseT = Smooth(Clamp01((deploy - 0.18f) / 0.68f));
        float lockPulse = deploy > 0.82f && deploy < 0.99f
            ? MathF.Sin(((deploy - 0.82f) / 0.17f) * MathHelper.Pi)
            : 0f;

        bool destroyed = life <= 0 && deploy >= 0.99f;
        bool critical = !destroyed && life <= 30;
        bool damaged = !destroyed && life <= 65;

        Color tLight = SampleTint(groundPos - new Vector2(0f, 36f), 0.50f,
            destroyed ? SmokeDark : Color.Transparent, destroyed ? 0.44f : 0f);
        Color ironDeepT = ApplyTint(IronDeep, tLight);
        Color ironDarkT = ApplyTint(IronDark, tLight);
        Color ironMidT = ApplyTint(IronMid, tLight);
        Color ironRimT = ApplyTint(IronRim, tLight);
        Color goldDarkT = ApplyTint(GoldDark, tLight);
        Color goldMidT = ApplyTint(GoldMid, tLight);
        Color goldBrightT = ApplyTint(GoldBright, tLight);

        // --- Sub-Layer A: Heavy Sloped Silo Collar & Parted Blast Doors ---
        float doorShift = Snap2(hatchOpen * 26f);
        SlopedPlinthWorld(b, gx, gy + 2f, 74f, 60f, 8f, ironDeepT, ironDarkT, ironMidT, fade);

        for (int side = -1; side <= 1; side += 2)
        {
            float dx = gx + side * (16f + doorShift);
            SlopedPlinthWorld(b, dx, gy, 24f, 16f, 10f, ironDeepT, ironDarkT, ironMidT, fade);
            RectWorld(b, dx - 6f, gy - 6f, 12f, 2f, goldDarkT * fade);
        }

        // Hydraulic vent steam clouds during Omen elevation
        if (deploy > 0.12f && deploy < 0.90f && !reduced)
        {
            float ventA = MathF.Sin(Clamp01((deploy - 0.12f) / 0.78f) * MathHelper.Pi) * fade * 0.64f;
            for (int side = -1; side <= 1; side += 2)
            {
                float cyc = Frac(time * 0.085f + (side > 0 ? 0.5f : 0f));
                float px = gx + side * (24f + cyc * 20f);
                float py = gy - 8f - cyc * 24f;
                BoxWorld(b, px, py, 12f, 8f, SmokeMid * (ventA * (1f - cyc)));
                BoxWorld(b, px, py - 2f, 6f, 4f, ConcreteRim * (ventA * (1f - cyc) * 0.65f));
            }
        }

        if (riseT <= 0.02f)
            return;

        // --- Sub-Layer B: Heavy Sloped-Armor Turret Bunker Plinth & Hydraulic Neck ---
        // At full deploy (riseT = 1), gun pivot sits at EXACTLY gy - 44!
        float slump = destroyed ? 10f : 0f;
        float pivotY = Snap2(MathHelper.Lerp(gy - 8f, gy - 44f, riseT) + slump);
        float collarTop = pivotY + 12f;
        float collarH = MathF.Max(4f, gy - 4f - collarTop);

        if (collarH >= 6f)
        {
            // Armored hydraulic elevation core
            OutlinedPlateWorld(b, gx - 12f, collarTop, 24f, collarH,
                ironDeepT, ironMidT, ironRimT, fade);

            // Wide 45° sloped-armor Tarantula/Sabre base glacis (64px wide at ground -> 40px at ring)
            float glacisH = MathF.Min(22f, collarH + 2f);
            SlopedPlinthWorld(b, gx, gy - 2f, 64f, 40f, glacisH,
                ironDeepT, ironDarkT, ironMidT, fade);

            // Sloped armored stabilizer legs anchoring left & right edges into the silo rim
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 p0 = new(gx + side * 20f, gy - glacisH + 4f);
                Vector2 p1 = new(gx + side * 32f, gy - 2f);
                SteppedBarWorld(b, p0, p1, 8f, Ink * fade, 4);
                SteppedBarWorld(b, p0, p1, 4f, ironMidT * fade, 4);
            }

            // Imperial Gold armored chevron band & recessed cooling vent grille (NO health bar!)
            if (glacisH >= 14f)
            {
                RectWorld(b, gx - 18f, gy - glacisH + 4f, 36f, 4f, goldDarkT * fade);
                if (!destroyed)
                    RectWorld(b, gx - 14f, gy - glacisH + 4f, 28f, 2f, goldBrightT * fade);
                // Recessed vertical radiator slats
                for (int v = -1; v <= 1; v++)
                    RectWorld(b, gx + v * 8f - 2f, gy - 10f, 4f, 6f, Ink * (fade * 0.88f));
            }
        }

        if (riseT <= 0.28f)
            return;

        // --- Sub-Layer C: Sloped-Armor Rotating Gun Casemate & Enemy-Tracking Twin Autocannons ---
        float headAlpha = fade * Clamp01((riseT - 0.25f) / 0.35f);
        Vector2 pivot = new(gx, pivotY);

        // Compute true dynamic aim vector matching ChapterSiege.Gun!
        bool hasTarget = false;
        Vector2 aimTarget = default;
        Vector2 aimDir;
        int headFacing = facingSign;

        if (!destroyed && deploy >= 0.96f && s.Phase is Act.Siege or Act.Duel)
            hasTarget = TryFindTurretTarget(pivot, 680f, out aimTarget, out _);

        if (destroyed)
        {
            aimDir = new Vector2(facingSign * 0.85f, 0.52f).SafeNormalize(new Vector2(facingSign, 0.5f));
        }
        else if (hasTarget)
        {
            Vector2 delta = aimTarget - pivot;
            aimDir = delta.SafeNormalize(new Vector2(facingSign, 0f));
            // Clamp downward depression so barrels never clip through the sloped armored plinth
            if (aimDir.Y > 0.34f)
            {
                float sxSign = aimDir.X == 0f ? facingSign : MathF.Sign(aimDir.X);
                aimDir = new Vector2(sxSign * 0.94f, 0.34f).SafeNormalize(new Vector2(facingSign, 0f));
            }
            headFacing = aimDir.X >= 0f ? 1 : -1;
        }
        else if (s.Phase == Act.Descent && s.Tick >= 150)
        {
            // During Boss emergence, both wing turrets swivel inward toward the rising HiveTyrant!
            Vector2 bossAim = s.Center - new Vector2(0f, s.Tick >= 216 ? 128f : 72f);
            aimDir = (bossAim - pivot).SafeNormalize(new Vector2(facingSign, -0.3f));
            headFacing = aimDir.X >= 0f ? 1 : -1;
        }
        else if (s.Phase == Act.Won)
        {
            // Ceremonial elevated victory salute
            aimDir = new Vector2(facingSign * 0.82f, -0.57f).SafeNormalize(new Vector2(facingSign, -0.5f));
        }
        else
        {
            // Vigilant perimeter scan sweep
            float scanPitch = -0.10f + 0.12f * MathF.Sin(time * 0.032f + (facingSign > 0 ? 1.8f : 0f));
            aimDir = new Vector2(facingSign, scanPitch).SafeNormalize(new Vector2(facingSign, 0f));
        }

        // Subtle synchronized recoil pulse when locked on an active wave enemy (~31-tick controller fire cadence)
        bool recoilTick = hasTarget && !destroyed && ((s.Age + (facingSign < 0 ? 0 : 31)) % 62 < 4);
        float barrelRecoil = recoilTick ? 4f : 0f;

        // 1. Sloped Armored Turret Casemate Housing (chamfered rear ammo bustle + sloped glacis roof)
        // Rear overhang leans away from headFacing; sloped front mantlet faces aimDir.
        float backShift = -headFacing * 4f;
        // Main lower armored breech block (44×18)
        SlopedPlinthWorld(b, gx + backShift, pivotY + 10f, 44f, 40f, 18f,
            ironDeepT, ironDarkT, ironMidT, headAlpha);
        // Sloped armored cupola roof (keeps top at pivotY - 18 = gy - 62, well below HUD bar at gy - 105!)
        SlopedPlinthWorld(b, gx + backShift, pivotY - 8f, 36f, 22f, 10f,
            ironDeepT, ironMidT, ironRimT, headAlpha);

        // Rear armored ammunition drum / power cell pack
        float drumX = gx - headFacing * 20f;
        OutlinedPlateWorld(b, drumX - 6f, pivotY - 6f, 12f, 14f,
            ironDeepT, ironDarkT, goldDarkT, headAlpha);
        if (!destroyed)
            RectWorld(b, drumX - 4f, pivotY - 2f, 8f, 2f, goldMidT * headAlpha);

        // Heavy angled front gun-shield mantlet & dark-gold Aquila crest plate
        if (!destroyed)
        {
            RectWorld(b, gx + backShift - 10f, pivotY - 14f, 20f, 2f, goldBrightT * headAlpha);

            Vector2 shieldPos = pivot + aimDir * 10f;
            Vector2 perp = new(-aimDir.Y, aimDir.X);
            SteppedBarWorld(b, shieldPos - perp * 8f, shieldPos + perp * 8f, 8f, Ink * headAlpha, 4);
            SteppedBarWorld(b, shieldPos - perp * 7f, shieldPos + perp * 7f, 4f, goldDarkT * headAlpha, 4);
            SteppedBarWorld(b, shieldPos - perp * 4f, shieldPos + perp * 4f, 2f, goldBrightT * headAlpha, 3);
        }
        else
        {
            // Wrecked jagged armor rupture & blackened breach crater
            RectWorld(b, gx - 8f, pivotY - 12f, 16f, 10f, Ink * headAlpha);
            RectWorld(b, gx - 14f, pivotY, 10f, 8f, Ink * (headAlpha * 0.92f));
        }

        // 2. Twin-Linked Heavy Autocannon Barrels Rotating Directly Along aimDir From Pivot (-44px)!
        if (!destroyed)
        {
            Vector2 perp = new(-aimDir.Y, aimDir.X);
            float barrelStart = 6f - barrelRecoil;
            float barrelEnd = 32f - barrelRecoil;

            // Upper & lower twin barrels straddling exact pivot axis
            for (int lane = -1; lane <= 1; lane += 2)
            {
                Vector2 offset = perp * (lane * 3.5f);
                Vector2 p0 = pivot + aimDir * barrelStart + offset;
                Vector2 p1 = pivot + aimDir * barrelEnd + offset;
                SteppedBarWorld(b, p0, p1, 6f, Ink * headAlpha, 6);
                SteppedBarWorld(b, p0, p1, 2f, (lane < 0 ? ironRimT : ironMidT) * headAlpha, 6);
            }

            // Cooling shroud collar mid-barrel
            Vector2 collar = pivot + aimDir * (18f - barrelRecoil);
            SteppedBarWorld(b, collar - perp * 5f, collar + perp * 5f, 6f, Ink * headAlpha, 3);
            SteppedBarWorld(b, collar - perp * 4f, collar + perp * 4f, 2f, ironMidT * headAlpha, 3);

            // Perforated heavy muzzle brake at exact barrel tip
            Vector2 muzzleTip = pivot + aimDir * barrelEnd;
            SteppedBarWorld(b, muzzleTip - perp * 5f, muzzleTip + perp * 5f, 8f, Ink * headAlpha, 3);
            SteppedBarWorld(b, muzzleTip - perp * 4f, muzzleTip + perp * 4f, 4f, goldDarkT * headAlpha, 3);
            BoxWorld(b, muzzleTip.X, muzzleTip.Y, 2f, 2f, goldBrightT * headAlpha);

            // Automated Auspex Targeter Optic + Subtle Directional Laser Sight Aligned With Real Target!
            Color opticCol = critical ? OpticCrit : (damaged ? OpticWarn : (hasTarget ? GoldBright : OpticReady));
            float opticPulse = critical
                ? (0.35f + 0.65f * MathF.Abs(MathF.Sin(time * 0.24f)))
                : (0.78f + 0.22f * MathF.Sin(time * 0.10f));
            Vector2 opticPos = pivot + new Vector2(headFacing * 4f, -12f);
            BoxWorld(b, opticPos.X, opticPos.Y, 10f, 8f, Ink * headAlpha);
            BoxWorld(b, opticPos.X, opticPos.Y, 6f, 4f, opticCol * (headAlpha * opticPulse * flash));
            if (!reduced)
                BoxWorld(b, opticPos.X, opticPos.Y, 2f, 2f, Color.White * (headAlpha * opticPulse * 0.85f * flash));

            // Crisp, understated auspex laser beam showing true aim alignment toward the locked target
            if (hasTarget && !reduced)
            {
                float targetDist = Vector2.Distance(muzzleTip, aimTarget);
                float sightLen = MathF.Min(MathF.Max(0f, targetDist - 16f), 118f);
                if (sightLen > 12f)
                {
                    Vector2 sightStart = muzzleTip + aimDir * 6f;
                    Vector2 sightMid = sightStart + aimDir * (sightLen * 0.55f);
                    Vector2 sightEnd = sightStart + aimDir * sightLen;
                    Color laserCol = critical ? OpticCrit : GoldBright;
                    SteppedBarWorld(b, sightStart, sightMid, 2f, laserCol * (headAlpha * 0.34f * flash), 8);
                    SteppedBarWorld(b, sightMid, sightEnd, 2f, laserCol * (headAlpha * 0.14f * flash), 6);
                }
            }

            // Hydraulic lock-in golden power ring flash at end of Omen 400..600 deployment
            if (lockPulse > 0.05f)
                RectWorld(b, gx - 24f, pivotY + 10f, 48f, 4f, GoldBright * (lockPulse * 0.78f * flash));
        }
        else
        {
            // Destroyed / Extinguished state (残损熄火): drooping snapped barrels, dead black lens, slow dark soot
            Vector2 d0 = pivot + new Vector2(facingSign * 10f, 2f);
            Vector2 d1 = pivot + new Vector2(facingSign * 26f, 16f);
            SteppedBarWorld(b, d0, d1, 8f, Ink * headAlpha, 5);
            SteppedBarWorld(b, d0, d1, 4f, ironDeepT * headAlpha, 5);

            Vector2 opticPos = pivot + new Vector2(facingSign * 4f, -12f);
            BoxWorld(b, opticPos.X, opticPos.Y, 8f, 6f, Ink * headAlpha);
            BoxWorld(b, opticPos.X, opticPos.Y, 4f, 2f, SmokeDark * headAlpha);

            int smokeCount = reduced ? 2 : 3;
            for (int i = 0; i < smokeCount; i++)
            {
                float cyc = Frac(time * 0.014f + i / (float)smokeCount + (facingSign > 0 ? 0.37f : 0f));
                float smX = Snap2(gx + MathF.Sin(cyc * 5f + i) * 7f);
                float smY = Snap2(pivotY - 16f - cyc * 34f);
                float smW = SnapEven(10f + cyc * 10f);
                float smH = SnapEven(8f + cyc * 6f);
                float smA = MathF.Sin(cyc * MathHelper.Pi) * fade * 0.56f;
                BoxWorld(b, smX, smY, smW, smH, SmokeDark * smA);
                BoxWorld(b, smX - 2f, smY - 2f, MathF.Max(4f, smW - 4f), MathF.Max(4f, smH - 4f), SmokeMid * (smA * 0.72f));
            }
        }

        // Damaged soot wisps & electrical sparks (life 1..65)
        if (damaged && !reduced)
        {
            float smokeRate = critical ? 0.024f : 0.015f;
            float cyc = Frac(time * smokeRate + (facingSign > 0 ? 0.4f : 0f));
            float smX = gx - headFacing * 8f + MathF.Sin(cyc * 6f) * 5f;
            float smY = pivotY - 16f - cyc * 24f;
            BoxWorld(b, smX, smY, 8f, 6f, SmokeDark * (MathF.Sin(cyc * MathHelper.Pi) * fade * 0.48f));

            if ((s.Age + (facingSign > 0 ? 17 : 0)) % (critical ? 16 : 32) < 5)
            {
                float spX = gx + HashSigned(s.Age / 4 + facingSign * 19) * 14f;
                float spY = pivotY - 4f + HashSigned(s.Age / 4 + 7) * 8f;
                BoxWorld(b, spX, spY, 4f, 4f, GoldBright * (fade * flash));
            }
        }
    }

    // =========================================================================
    // Sloped-Armor Geometry Primitive (Zero Subpixel Blur, 2x2 Stepped Bevel)
    // =========================================================================

    private static void SlopedPlinthWorld(
        SpriteBatch b, float cx, float bottomY, float bottomW, float topW, float height,
        Color shadow, Color mid, Color rim, float alpha)
    {
        if (height < 4f || bottomW < 6f || alpha <= 0.01f)
            return;

        int steps = Math.Clamp((int)MathF.Round(height / 4f), 2, 7);
        float sliceH = SnapEven(MathF.Max(2f, height / steps));
        // Pass 1: Continuous dark exterior silhouette (zero internal horizontal stripe artifacts)
        for (int i = 0; i < steps; i++)
        {
            float frac = i / (float)Math.Max(1, steps - 1);
            float w = SnapEven(MathHelper.Lerp(bottomW, topW, frac));
            float y = Snap2(bottomY - (i + 1) * sliceH);
            float x = Snap2(cx - w * 0.5f);
            RectWorld(b, x - 2f, y - 2f, w + 4f, sliceH + 4f, Ink * alpha);
        }
        // Pass 2: Clean 3-tier shaded sloped interior + sunlit bevel & top rim
        for (int i = 0; i < steps; i++)
        {
            float frac = i / (float)Math.Max(1, steps - 1);
            float w = SnapEven(MathHelper.Lerp(bottomW, topW, frac));
            float y = Snap2(bottomY - (i + 1) * sliceH);
            float x = Snap2(cx - w * 0.5f);

            Color body = i == 0 ? shadow : mid;
            RectWorld(b, x, y, w, sliceH, body * alpha);
            if (w >= 10f && i > 0)
                RectWorld(b, x, y, SnapEven(w * 0.36f), sliceH, rim * (alpha * 0.55f));
            if (i == steps - 1)
                RectWorld(b, x, y, w, 2f, rim * alpha);
        }
    }
}
