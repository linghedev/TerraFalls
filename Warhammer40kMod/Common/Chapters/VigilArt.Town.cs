using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class VigilArt
{
    private static void DrawFieldCore(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        // Shared landmark coordinates (each structure anchors to its own ground elevation!)
        Vector2 belfryPos = s.Left - new Vector2(0f, 190f);
        float bridgeHitX = MathHelper.Lerp(s.Left.X, s.Center.X, 0.76f);
        Vector2 bridgeHitPos = new(bridgeHitX, SampleGroundY(s, bridgeHitX) - 4f);

        // Layer 1 (Far): Parallax Gothic Frontier Town Skyline — spires, arches, skybridges, chimneys
        DrawFarSkyline(b, s, in tl);

        // Layer 1.5 (Far-Mid): Cohesive Gothic Streetscape bridging Tower, Bridge & Forge
        DrawMidTownStreetscape(b, s, in tl);
        DrawEvacuation(b, s, in tl);

        // Layer 1.5B (Atmosphere): Act.Descent arcane wings & vertical arrival rift behind ruins
        if (tl.DescentVortex > 0.02f)
            DrawDescentField(b, s, in tl);

        // Layer 2 (Mid Hero): Right-side Imperial Forge Workshop Sanctuary (s.Right)
        DrawForgeWorkshop(b, s, in tl);

        // Layer 2 (Mid Hero): Central terrain-following gothic stone bridge & broken parapet (s.Center)
        DrawBridgeAndRuins(b, s, in tl, bridgeHitPos);

        // Layer 2 (Mid Hero): Left gold-trimmed gothic bell tower — 265px tall, waist fracture at 112px (s.Left)
        DrawBellTower(b, s, in tl, belfryPos);

        // Layer 2.5 (Mid Dynamic): Great bronze bell — whips on chain, snaps free, plunges & smashes bridge!
        DrawGreatBellAndChain(b, s, in tl, belfryPos, bridgeHitPos);

        // Layer 3 (Near-Mid Framing & Town Life): Streetlamps (zero square halos!), pennants, crates, bollards
        DrawLivelyTownProps(b, s, in tl);
        DrawFugitives(b, s, in tl);

        // Layer 3.5 (Dynamic Physics): Multi-material rubble (bricks, roof tiles, woodchips), sparks & dust
        DrawRubbleAndEmbers(b, s, in tl, bridgeHitPos);

        // Layer 4 (Key Gameplay & Cinematic Contact VFX — always visible even if ShowBattleSky is false):
        // 4A. First strike contact telegraph & dazzling shatter burst at belfryPos (NO zenith beam!)
        if (tl.FirstLock > 0.02f || tl.FirstStrike > 0.01f)
            DrawFirstStrikeContact(b, s, in tl, belfryPos);

        // Complete the sky-to-mirror connection in front of the rooftops.
        if (s.GazeTick is >= 121 and <= 144 && BattleEffects.Options.ShowBattleSky)
        {
            int w = Main.screenWidth, h = Main.screenHeight;
            var eye = ComputeEyeFrame(s, in tl, w, h, h >= 1350 ? 4f : 2f);
            Vector2 origin = Main.screenPosition + Vector2.Transform(eye.PupilCenter,
                Matrix.Invert(Main.GameViewMatrix.TransformationMatrix));
            float k = (145-s.GazeTick)/24f;
            EngineEffects.PixelBeam(origin,s.Breach > 0 ? ChapterWorld.World.BrokenAt : s.Focus,WarpMid,WarpCore,14*k,k*(.55f+.45f*BattleEffects.Flash));
        }

        // 4B. Combat gaze overhead convergence & ground contact burst (complements ChapterEffects.Gaze)
        if (tl.CombatCharge > 0.01f || tl.CombatBeam > 0.01f)
            DrawCombatGazeWorld(b, s, in tl);

        // 4C. Mirror-breach shatter feedback (s.Breach > 0)
        if (tl.BreachFlinch > 0.02f)
            DrawBreachField(b, s, in tl, bridgeHitPos);

        // 4D. Victory time-rewind chronal seam ribbons (Act.Won)
        if (tl.Rewind > 0.03f)
            DrawRewindField(b, s, in tl, bridgeHitPos);
    }

    // =========================================================================
    // Layer 1 (Far): Parallax Layered Gothic Frontier Skyline (Zero Giant Glow Blocks!)
    // Cathedral Spires, Buttressed Abbeys, Crow-Stepped Gables, Foundry Stacks & Skybridges
    // =========================================================================
    private static void DrawFarSkyline(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        float k = tl.Fade;
        bool reduced = BattleEffects.Reduced;
        float camX = Main.screenPosition.X + Main.screenWidth * 0.5f;
        float parallax = (camX - s.Center.X) * 0.24f;

        Color farDark = Color.Lerp(TownFarShadow, new Color(20, 14, 34), tl.Chaos * 0.65f) * (0.90f * k);
        Color farBody = Color.Lerp(TownFarBody, new Color(32, 22, 50), tl.Chaos * 0.62f) * (0.90f * k);
        Color farLit = Color.Lerp(TownFarLit, FarWarpEdge, tl.Chaos * 0.68f) * (0.82f * k);
        Color farRoof = Color.Lerp(TownFarRoof, new Color(26, 16, 38), tl.Chaos * 0.60f) * (0.92f * k);
        Color fireRim = TownFarFireRim * (SmoothStep(0.38f, 0.92f, tl.Chaos) * 0.58f * k);
        if (tl.IsLost) fireRim *= 0.2f;

        // 11 curated gothic silhouettes:
        // Kind: 0 = steep gothic gable + dormer, 1 = cathedral needle spire + buttress,
        //       2 = crow-stepped merchant hall, 3 = foundry stack + shed, 4 = twin-spired basilica
        ReadOnlySpan<float> offsets = stackalloc float[] { -510f, -412f, -318f, -214f, -120f, -16f, 86f, 184f, 290f, 396f, 496f };
        ReadOnlySpan<float> widths = stackalloc float[]  {   74f,   82f,   70f,   92f,   68f,  84f, 74f,  88f,  76f,  86f,  74f };
        ReadOnlySpan<float> heights = stackalloc float[] {   92f,  136f,  106f,  124f,   88f, 114f, 96f, 134f, 102f, 144f,  98f };
        ReadOnlySpan<int> kinds = stackalloc int[]       {     2,     1,     0,     4,     3,    0,   2,    1,    3,    4,    0 };

        // Elevated gothic arched stone viaducts / skybridges (连桥) linking adjacent far towers!
        ReadOnlySpan<int> bridgePairs = stackalloc int[] { 0, 2, 5, 7, 8 };
        for (int bi = 0; bi < bridgePairs.Length; bi++)
        {
            int aIdx = bridgePairs[bi];
            int bIdx = aIdx + 1;
            float ax = s.Center.X + offsets[aIdx] + parallax;
            float bx = s.Center.X + offsets[bIdx] + parallax;
            float baseA = Math.Min(InterpolateBaselineY(s, s.Center.X + offsets[aIdx]), SampleGroundY(s, ax));
            float baseB = Math.Min(InterpolateBaselineY(s, s.Center.X + offsets[bIdx]), SampleGroundY(s, bx));
            float spanL = ax + widths[aIdx] * 0.36f;
            float spanR = bx - widths[bIdx] * 0.36f;
            if (spanR <= spanL + 10f) continue;

            float deckY = Math.Max(baseA - heights[aIdx] * 0.62f, baseB - heights[bIdx] * 0.62f);
            RectWorld(b, spanL, deckY, spanR - spanL, 6f, farDark);
            RectWorld(b, spanL, deckY, spanR - spanL, 2f, farLit * 0.72f);
            // Gothic viaduct arch haunches under skybridge
            RectWorld(b, spanL, deckY + 6f, 8f, 10f, farDark);
            RectWorld(b, spanR - 8f, deckY + 6f, 8f, 10f, farDark);
            float midX = (spanL + spanR) * 0.5f;
            if (spanR - spanL > 42f)
                RectWorld(b, midX - 4f, deckY + 6f, 8f, 14f, farDark);
        }

        // Draw the 11 far gothic silhouettes
        for (int i = 0; i < offsets.Length; i++)
        {
            float bx = s.Center.X + offsets[i] + parallax;
            float bw = widths[i];
            float bh = heights[i];
            int kind = kinds[i];

            // Follow terrain elevation smoothly and clamp to local surface so far towers never paint over foreground hills!
            float baseY = Math.Min(InterpolateBaselineY(s, s.Center.X + offsets[i]), SampleGroundY(s, bx));

            // Subtle warp fracture uplift/tilt on selected gables after the bell tower breaks
            float uplift = 0f;
            float shearX = 0f;
            if ((i == 1 || i == 5 || i == 8) && tl.BridgeBreak > 0.1f)
            {
                float liftT = SmoothStep(0.1f, 1f, tl.BridgeBreak);
                uplift = (10f + (i % 3) * 5f) * liftT + MathF.Sin(tl.Time * 0.042f + i * 1.9f) * 2.5f * liftT;
                shearX = (i < 5 ? 5f : -5f) * liftT;
            }

            // Main gothic building mass (3-tone cool twilight silhouette — zero heavy black ink!)
            RectWorld(b, bx - bw * 0.5f, baseY - bh, bw, bh, farDark);
            RectWorld(b, bx - bw * 0.42f, baseY - bh + 6f, bw * 0.60f, bh - 6f, farBody);
            // Right edge catches cool moon / warp rim light
            RectWorld(b, bx + bw * 0.38f, baseY - bh + 4f, 4f, bh - 6f, farLit * 0.65f);
            // Lower facade catches warm distant firelight glow during chaos battle (replaces ugly flat box!)
            if (tl.Chaos > 0.42f && !tl.IsLost)
                RectWorld(b, bx - bw * 0.44f, baseY - Math.Min(28f, bh * 0.34f), bw * 0.88f, 4f, fireRim);

            float roofY = baseY - bh - uplift;

            switch (kind)
            {
                case 1: // Cathedral Needle Spire + Side Flying Buttresses (尖顶)
                {
                    // Twin slender flanking buttress shoulders
                    RectWorld(b, bx - bw * 0.5f - 8f, baseY - bh * 0.62f, 8f, bh * 0.62f, farDark);
                    RectWorld(b, bx + bw * 0.5f, baseY - bh * 0.62f, 8f, bh * 0.62f, farDark);
                    // Tapered multi-tier gothic spire
                    for (int t = 0; t < 6; t++)
                    {
                        float frac = t / 5f;
                        float sw = Snap2(MathHelper.Lerp(bw * 0.62f, 6f, frac));
                        float sy = roofY - (t + 1) * 10f;
                        RectWorld(b, bx - sw * 0.5f + shearX, sy, sw, 10f, farRoof);
                        RectWorld(b, bx + sw * 0.14f + shearX, sy, Math.Max(2f, sw * 0.32f), 10f, farLit * 0.8f);
                    }
                    // Needle finial cross
                    RectWorld(b, bx - 1f + shearX, roofY - 72f, 2f, 14f, farLit);
                    RectWorld(b, bx - 4f + shearX, roofY - 66f, 8f, 2f, farLit);
                    break;
                }

                case 2: // Crow-Stepped Imperial/Flemish Gable + Dormer
                {
                    for (int t = 0; t < 4; t++)
                    {
                        float sw = Snap2(bw * (0.94f - t * 0.20f));
                        float sy = roofY - (t + 1) * 7f;
                        RectWorld(b, bx - sw * 0.5f + shearX, sy, sw, 7f, farRoof);
                        RectWorld(b, bx - sw * 0.5f + shearX, sy, sw, 2f, farLit * 0.72f);
                    }
                    // Tiny roof spirelet
                    RectWorld(b, bx - 2f + shearX, roofY - 36f, 4f, 8f, farDark);
                    break;
                }

                case 3: // Industrial Foundry Shed + Tall Brick Smokestack (烟囱)
                {
                    // Pitched foundry sawtooth roof
                    RectWorld(b, bx - bw * 0.48f + shearX, roofY - 8f, bw * 0.96f, 8f, farRoof);
                    RectWorld(b, bx - bw * 0.30f + shearX, roofY - 16f, bw * 0.60f, 8f, farRoof);
                    // Tall slender foundry chimney stack
                    float stX = bx + bw * 0.24f + shearX;
                    RectWorld(b, stX - 6f, roofY - 56f, 12f, 56f, farDark);
                    RectWorld(b, stX - 2f, roofY - 56f, 4f, 56f, farBody);
                    RectWorld(b, stX - 8f, roofY - 58f, 16f, 4f, farLit * 0.8f);
                    if (!reduced)
                        DrawPixelSmokePlume(b, stX, roofY - 60f, 34f, -14f, tl.Time, 2, 310 + i * 17, tl.Chaos, k * 0.55f);
                    break;
                }

                case 4: // Twin-Spired Distant Basilica / Abbey
                {
                    // Central pitched nave roof
                    RectWorld(b, bx - bw * 0.36f + shearX, roofY - 12f, bw * 0.72f, 12f, farRoof);
                    // Twin gothic flanking belfry towers + needle tips
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float tx = bx + side * (bw * 0.36f) + shearX;
                        RectWorld(b, tx - 10f, roofY - 26f, 20f, 28f, farDark);
                        RectWorld(b, tx - 6f, roofY - 40f, 12f, 14f, farRoof);
                        RectWorld(b, tx - 2f, roofY - 54f, 4f, 14f, farRoof);
                        RectWorld(b, tx + 2f, roofY - 40f, 2f, 38f, farLit * 0.78f);
                    }
                    // Subtle gothic rose-window recess in center nave
                    BoxWorld(b, bx + shearX, baseY - bh + 22f, 10f, 10f, VoidBlack * (0.45f * k));
                    break;
                }

                default: // Steep Pitched Gothic Mansard Roof + Chimney
                {
                    for (int t = 0; t < 4; t++)
                    {
                        float sw = Snap2(MathHelper.Lerp(bw + 4f, bw * 0.34f, t / 3f));
                        float sy = roofY - (t + 1) * 6f;
                        RectWorld(b, bx - sw * 0.5f + shearX, sy, sw, 6f, farRoof);
                        RectWorld(b, bx + sw * 0.16f + shearX, sy, Math.Max(2f, sw * 0.30f), 4f, farLit * 0.72f);
                    }
                    // Small offset chimney
                    RectWorld(b, bx - bw * 0.26f + shearX, roofY - 32f, 8f, 18f, farDark);
                    break;
                }
            }

            // Warm arched gothic lancet windows (extinguish sequentially from outer streets inward; ZERO square halos!)
            float distOrder = 1f - MathHelper.Clamp(MathF.Abs(offsets[i]) / 510f, 0f, 1f);
            int winRows = bh >= 118f ? 2 : 1;
            int winCols = bw >= 82f ? 3 : 2;
            for (int r = 0; r < winRows; r++)
            {
                for (int c = 0; c < winCols; c++)
                {
                    float fracC = winCols > 1 ? (c / (float)(winCols - 1)) * 2f - 1f : 0f;
                    float wx = bx + fracC * (bw * 0.28f);
                    float wy = baseY - bh + 26f + r * 26f;
                    float order = MathHelper.Clamp(distOrder * 0.72f + c * 0.08f + r * 0.09f, 0f, 0.96f);
                    float lit = EvaluateLampLight(in tl, order, i * 19 + r * 7 + c * 5);

                    if (lit > 0.05f)
                    {
                        // Pointed 2x2 arched lancet window glow (crisp silhouette, zero big translucent square!)
                        Color wDeep = Color.Lerp(LampAmberDeep, EmberRed, tl.Chaos * 0.2f) * (lit * k);
                        Color wHot = LampAmberHot * (lit * k);
                        RectWorld(b, wx - 2f, wy - 8f, 4f, 2f, wDeep);   // pointed arch apex
                        RectWorld(b, wx - 3f, wy - 6f, 6f, 8f, wDeep);   // lancet body
                        RectWorld(b, wx - 1f, wy - 4f, 2f, 4f, wHot);    // warm inner flame
                    }
                    else
                    {
                        RectWorld(b, wx - 2f, wy - 8f, 4f, 2f, InkDark * (0.58f * k));
                        RectWorld(b, wx - 3f, wy - 6f, 6f, 8f, InkDark * (0.58f * k));
                    }
                }
            }

            // Tiny distant firelight pips flickering behind broken far rooflines during Chaos battle!
            if (!reduced && tl.Chaos > 0.52f && !tl.IsLost && (i % 3 == 0))
            {
                float fInt = SmoothStep(0.52f, 0.92f, tl.Chaos) * 0.62f;
                DrawPixelFireTongue(b, bx + (i < 5 ? 10f : -10f), baseY - bh + 4f, 8f, 10f,
                    tl.Time, 400 + i * 23, fInt, k);
            }
        }
    }

    // =========================================================================
    // Layer 2 (Mid Hero): Gold-Trimmed Gothic Bell Tower at s.Left
    // Height ~265px, Belfry at s.Left - (0, 190), Mid-Waist Fracture at -112px
    // =========================================================================
    private static void DrawBellTower(SpriteBatch b, ChapterScene s, in VigilTimeline tl, Vector2 belfryPos)
    {
        float k = tl.Fade;
        float bx = s.Left.X;
        float by = s.Left.Y;

        Color ink = InkDark * k;
        Color sDark = StoneDark * k;
        Color sMid = StoneMid * k;
        Color sLight = Color.Lerp(StoneLight, WarpBright, tl.Chaos * 0.20f) * k;
        Color sHi = Color.Lerp(StoneHighlight, WarpBright, tl.Chaos * 0.28f) * k;
        Color mortar = MortarDark * (0.86f * k);
        Color iDark = IronDark * k;
        Color iMid = IronMid * k;
        Color bDark = BrassDark * k;
        Color bMid = BrassMid * k;
        Color bLight = BrassLight * k;

        // ---------------------------------------------------------------------
        // A. Lower Standing Base & Shaft (0 .. 112px above s.Left.Y — grounded cleanly)
        // ---------------------------------------------------------------------
        // Chamfered 2-step stone foundation plinth (ends cleanly at by — never covers ground tiles!)
        RectWorld(b, bx - 40f, by - 10f, 80f, 10f, ink);
        RectWorld(b, bx - 38f, by - 8f, 76f, 8f, sDark);
        RectWorld(b, bx - 36f, by - 8f, 72f, 2f, sLight);
        RectWorld(b, bx - 36f, by - 16f, 72f, 8f, ink);
        RectWorld(b, bx - 34f, by - 14f, 68f, 6f, sMid);
        RectWorld(b, bx - 32f, by - 14f, 64f, 2f, sHi);

        // Lower stone tower shaft (height 98px above plinth, waist at by - 112)
        float stumpTopY = by - 112f;
        RectWorld(b, bx - 30f, stumpTopY, 60f, 98f, ink);
        RectWorld(b, bx - 28f, stumpTopY + 2f, 56f, 94f, sDark);
        RectWorld(b, bx - 24f, stumpTopY + 4f, 40f, 92f, sMid);
        // Moonlit / warp-lit right bevel highlight
        RectWorld(b, bx + 16f, stumpTopY + 4f, 10f, 92f, sLight * 0.90f);
        RectWorld(b, bx + 22f, stumpTopY + 4f, 4f, 92f, sHi * 0.72f);

        // Handcrafted ashlar stone masonry courses & alternating corner quoins (石砖层次 & 砖角!)
        DrawAshlarCourses(b, bx - 24f, stumpTopY + 4f, 48f, 90f, 12f, 701, mortar, sLight * 0.55f, sDark * 0.85f);
        DrawQuoinEdge(b, bx - 28f, stumpTopY + 4f, 90f, false, mortar, sDark, sMid);
        DrawQuoinEdge(b, bx + 28f, stumpTopY + 4f, 90f, true, mortar, sMid, sHi);

        // Stepped gothic side buttresses with gilded brass bevel caps
        for (int side = -1; side <= 1; side += 2)
        {
            float fx = side < 0 ? bx - 36f : bx + 26f;
            RectWorld(b, fx, by - 80f, 10f, 66f, ink);
            RectWorld(b, fx + 2f, by - 78f, 6f, 64f, side < 0 ? sMid : sLight);
            // Stepped mid shoulder & gilded cap (金边)
            RectWorld(b, fx + (side < 0 ? -2f : 0f), by - 46f, 12f, 6f, ink);
            RectWorld(b, fx + (side < 0 ? 0f : 2f), by - 44f, 8f, 2f, bMid);
            RectWorld(b, fx, by - 82f, 10f, 4f, ink);
            RectWorld(b, fx + 2f, by - 80f, 6f, 2f, bLight);
        }

        // Ornate Gold-Trimmed String-Course Cornice Belt at by - 58 (金边钟塔!)
        RectWorld(b, bx - 34f, by - 60f, 68f, 8f, ink);
        RectWorld(b, bx - 32f, by - 58f, 64f, 4f, sMid);
        RectWorld(b, bx - 32f, by - 58f, 64f, 2f, bMid);
        RectWorld(b, bx - 16f, by - 58f, 44f, 2f, bLight);
        // Carved corbel brackets along underside of belt
        for (float cx = bx - 26f; cx <= bx + 22f; cx += 12f)
            RectWorld(b, cx, by - 52f, 4f, 4f, sDark);

        // Pointed Gothic Arched Doorway at base (with stone voussoir surround + oak studded door)
        RectWorld(b, bx - 14f, by - 40f, 28f, 38f, ink);
        RectWorld(b, bx - 12f, by - 46f, 24f, 8f, ink);
        RectWorld(b, bx - 8f, by - 50f, 16f, 6f, ink);
        RectWorld(b, bx - 4f, by - 52f, 8f, 4f, bMid); // gilded keystone apex
        RectWorld(b, bx - 10f, by - 38f, 20f, 36f, VoidBlack * k);
        RectWorld(b, bx - 8f, by - 44f, 16f, 8f, VoidBlack * k);
        // Iron-studded recessed gothic oak door leaves
        float doorLit = EvaluateLampLight(in tl, 0.22f, 41);
        if (doorLit > 0.05f)
        {
            DrawPixelGlowOctagon(b, bx, by - 22f, 14f, LampAmberDeep, LampAmberMid, 0.20f * doorLit * k);
            RectWorld(b, bx - 8f, by - 36f, 16f, 32f, LampAmberDeep * (0.68f * doorLit * k));
            RectWorld(b, bx - 4f, by - 30f, 8f, 18f, LampAmberMid * (0.85f * doorLit * k));
            RectWorld(b, bx - 2f, by - 26f, 4f, 8f, LampAmberHot * (0.92f * doorLit * k));
            // Doorway iron grille
            RectWorld(b, bx - 1f, by - 36f, 2f, 32f, ink);
        }
        else
        {
            RectWorld(b, bx - 8f, by - 36f, 16f, 34f, TimberDark * (0.90f * k));
            RectWorld(b, bx - 1f, by - 36f, 2f, 34f, ink);
            RectWorld(b, bx - 6f, by - 26f, 12f, 2f, iMid);
            RectWorld(b, bx - 6f, by - 14f, 12f, 2f, iMid);
        }

        // Pointed Gothic Pendulum Lancet Window (by - 102 .. by - 66)
        RectWorld(b, bx - 8f, by - 98f, 16f, 32f, ink);
        RectWorld(b, bx - 6f, by - 102f, 12f, 6f, ink);
        RectWorld(b, bx - 4f, by - 104f, 8f, 4f, bMid);
        RectWorld(b, bx - 6f, by - 96f, 12f, 28f, VoidBlack * k);
        RectWorld(b, bx - 4f, by - 100f, 8f, 6f, VoidBlack * k);
        if (tl.TowerBreak < 0.08f)
        {
            // Steady swinging brass clock pendulum during calm Omen (freezes taut on lock-on!)
            float swingAmp = tl.FirstLock > 0.1f ? (1f - tl.FirstLock) * 0.45f : 1f;
            float swing = MathF.Sin(tl.Time * 0.052f) * 3.8f * swingAmp;
            RectWorld(b, bx + Snap2(swing * 0.5f) - 1f, by - 96f, 2f, 18f, bMid);
            BoxWorld(b, bx + Snap2(swing), by - 76f, 6f, 6f, bMid);
            BoxWorld(b, bx + Snap2(swing) + 1f, by - 77f, 2f, 2f, bLight);
        }

        // Jagged mid-waist break crown, exposed stairwell, bent rebar & molten fissures when broken!
        if (tl.TowerBreak > 0.02f)
        {
            // Jagged diagonal masonry teeth across stumpTopY
            RectWorld(b, bx - 30f, stumpTopY - 10f, 16f, 12f, ink);
            RectWorld(b, bx - 28f, stumpTopY - 8f, 12f, 10f, sMid);
            RectWorld(b, bx - 14f, stumpTopY - 4f, 16f, 6f, ink);
            RectWorld(b, bx - 12f, stumpTopY - 2f, 12f, 4f, sDark);
            // Exposed dark interior stairwell hollow at broken waist
            RectWorld(b, bx - 6f, stumpTopY + 2f, 12f, 12f, VoidBlack * (0.88f * k));
            RectWorld(b, bx + 6f, stumpTopY - 16f, 22f, 18f, ink);
            RectWorld(b, bx + 8f, stumpTopY - 14f, 18f, 16f, sMid);
            RectWorld(b, bx + 20f, stumpTopY - 14f, 6f, 14f, sHi);

            // Exposed bent iron tie-rods & splintered oak floor joists protruding from broken waist
            SteppedBarWorld(b, new Vector2(bx - 20f, stumpTopY - 6f), new Vector2(bx - 28f, stumpTopY - 20f), 2f, iMid, 6);
            SteppedBarWorld(b, new Vector2(bx + 2f, stumpTopY - 2f), new Vector2(bx + 10f, stumpTopY - 16f), 2f, iMid, 6);
            SteppedBarWorld(b, new Vector2(bx - 8f, stumpTopY), new Vector2(bx - 16f, stumpTopY - 10f), 4f, TimberMid * k, 5);

            // Scorched molten ember glow & compact ruin fire along fracture rim
            float scorch = MathHelper.Clamp(1.20f - tl.RuinPhysicsAge / 300f, 0.25f, 1f) * tl.TowerBreak;
            Color crackCol = Color.Lerp(EmberHot, WarpBright, 0.45f);
            RectWorld(b, bx - 22f, stumpTopY, 18f, 2f, crackCol * (0.90f * scorch * k));
            RectWorld(b, bx + 4f, stumpTopY - 4f, 16f, 2f, EmberHot * (0.88f * scorch * k));

            if (!tl.IsLost && tl.Chaos > 0.35f)
            {
                DrawPixelFireTongue(b, bx - 10f, stumpTopY + 2f, 10f, 14f, tl.Time, 511, 0.78f * scorch, k);
                DrawPixelSmokePlume(b, bx - 4f, stumpTopY - 6f, 44f, -12f, tl.Time,
                    BattleEffects.Reduced ? 2 : 4, 517, tl.Chaos, k * 0.72f * tl.TowerBreak);
            }

            // Sculpted settled stone rubble mound piling at the foot of the broken tower (grows as chunks land!)
            float moundVis = SmoothStep(0.38f, 0.92f, tl.TowerBreak);
            if (moundVis > 0.02f)
                DrawSettledRubbleMound(b, bx, by, 58f, 18f, moundVis, 601, k);
        }

        // Pre-strike waist stress cracks & half-tile uplift telegraph (Omen 412..435)
        float strainLift = 0f;
        if (tl.TowerStrain > 0.02f)
        {
            strainLift = Snap2(tl.TowerStrain * 4f);
            Color crackCol = Color.Lerp(WarpBright, BrassLight, tl.TowerStrain);
            SteppedBarWorld(b, new Vector2(bx - 28f, stumpTopY + 2f), new Vector2(bx + 26f, stumpTopY - 10f), 2f, crackCol * k, 12);
            SteppedBarWorld(b, new Vector2(bx - 16f, stumpTopY - 4f), new Vector2(bx + 8f, stumpTopY + 6f), 2f, WarpCore * (tl.TowerStrain * k), 8);
        }

        // ---------------------------------------------------------------------
        // B. Upper Bell Tower Assembly (Clock Chamber + Open Belfry + Gilded Spire)
        //    Intact at TowerBreak=0; violent heavy-mass 4-piece fracture & slam at 0..1;
        //    smoothly rewinds back into place during Act.Won!
        // ---------------------------------------------------------------------
        // Clock hand angles: creep toward 12:00 right at Omen tick 435; spin backward during Won!
        EvaluateClockHands(s, in tl, out float minAng, out float hrAng);

        if (tl.TowerBreak <= 0.001f)
        {
            DrawUpperTowerSection(b, new Vector2(bx, stumpTopY - strainLift), 1f, in tl, k, minAng, hrAng);
        }
        else
        {
            // Non-linear weighted fracture motion: brief hinge-lurch (0..0.18) -> accelerating drop -> heavy bounce!
            float brk = tl.TowerBreak;

            // Chunk 1: Heavy Clock Chamber — hinges right, slams ground at brk~0.76, rebounds 6px, settles at +52px!
            float tClock = MathHelper.Clamp(brk * 1.24f, 0f, 1f);
            float clockDrop = tClock * tClock;
            float clockGroundY = SampleGroundY(s, bx + 52f) - 24f;
            float clockX = bx + MathHelper.Lerp(0f, 52f, EaseOutCubic(tClock));
            float clockY = MathHelper.Lerp(stumpTopY - 30f, clockGroundY, clockDrop);
            // Impact micro-bounce & landing dust cloud right as Clock Chamber slams down!
            float clockBounce = 0f;
            if (brk > 0.74f && brk < 0.96f)
            {
                float bu = (brk - 0.74f) / 0.22f;
                clockBounce = -MathF.Sin(bu * MathHelper.Pi) * 6f;
                if (!tl.IsRewinding)
                    DrawImpactDustBurst(b, bx + 52f, clockGroundY + 24f, bu, 28f, k);
            }
            DrawClockChamberRuined(b, new Vector2(clockX, clockY + clockBounce), tClock * 0.62f, minAng, hrAng, in tl, k);

            // Chunk 2: Shattered Belfry Arch & Stone Column — kicked violently leftward, bounces & settles at -58px!
            float tBel = MathHelper.Clamp(brk * 1.15f, 0f, 1f);
            float belDrop = tBel * tBel;
            float belGroundY = SampleGroundY(s, bx - 58f) - 16f;
            float belX = bx - MathHelper.Lerp(0f, 58f, EaseOutCubic(tBel));
            float belY = MathHelper.Lerp(by - 190f, belGroundY, belDrop) - 22f * tBel * (1f - tBel);
            float belBounce = 0f;
            if (brk > 0.80f && brk < 1.0f)
            {
                float bu = (brk - 0.80f) / 0.20f;
                belBounce = -MathF.Sin(bu * MathHelper.Pi) * 5f;
                if (!tl.IsRewinding)
                    DrawImpactDustBurst(b, bx - 58f, belGroundY + 16f, bu, 24f, k);
            }
            DrawBrokenBelfryPillar(b, new Vector2(belX, belY + belBounce), -tBel * 0.72f, k);

            // Chunk 3: Steep Shingled Spire Crown — catapulted high-right, drives nose-first into rubble at +96px!
            float tSpire = MathHelper.Clamp(brk * 1.06f, 0f, 1f);
            float spireGroundY = SampleGroundY(s, bx + 96f) - 16f;
            float spireX = bx + MathHelper.Lerp(0f, 96f, tSpire);
            float spireY = MathHelper.Lerp(by - 224f, spireGroundY, tSpire * tSpire) - 38f * tSpire * (1f - tSpire);
            DrawBrokenSpireCrown(b, new Vector2(spireX, spireY), tSpire * 0.92f, k);

            // Chunk 4: Snapped Oak Belfry Yoke Beam & Iron Strapping tumbling into courtyard at +22px!
            float tBeam = MathHelper.Clamp(brk * 1.32f, 0f, 1f);
            float beamGroundY = SampleGroundY(s, bx + 22f) - 6f;
            float beamX = bx + MathHelper.Lerp(-4f, 22f, tBeam);
            float beamY = MathHelper.Lerp(by - 208f, beamGroundY, tBeam * tBeam) - 18f * tBeam * (1f - tBeam);
            DrawBrokenTimberYoke(b, new Vector2(beamX, beamY), tBeam * 1.4f, k);
        }
    }

    private static void EvaluateClockHands(ChapterScene s, in VigilTimeline tl, out float minuteAngle, out float hourAngle)
    {
        if (tl.IsRewinding)
        {
            // Counterclockwise chronal rewind sweep during Act.Won!
            minuteAngle = -tl.RewindProgress * MathHelper.TwoPi * 2.5f;
            hourAngle = -0.35f - tl.RewindProgress * 0.4f;
            return;
        }

        if (s.Phase == Act.Omen)
        {
            // Creeps ominously from 11:48 toward midnight (11:59) at tick 435 while keeping both hands clearly distinct!
            float toMidnight = MathHelper.Clamp(s.Tick / 435f, 0f, 1f);
            minuteAngle = MathHelper.Lerp(-1.26f, -0.06f, toMidnight);
            hourAngle = MathHelper.Lerp(-0.62f, -0.34f, toMidnight);
            if (s.Tick > 435)
            {
                // Frozen slightly askew after shattering
                minuteAngle = 0.28f;
                hourAngle = -0.68f;
            }
            return;
        }

        // Frozen crooked in ruins during Siege / Descent / Duel / Lost
        minuteAngle = 0.30f;
        hourAngle = -0.70f;
    }

    private static void DrawUpperTowerSection(
        SpriteBatch b, Vector2 waistCenter, float alpha, in VigilTimeline tl, float k,
        float minAng, float hrAng)
    {
        float x = waistCenter.X;
        float y = waistCenter.Y; // y = s.Left.Y - 112 when intact
        float a = alpha * k;

        Color ink = InkDark * a;
        Color sDark = StoneDark * a;
        Color sMid = StoneMid * a;
        Color sLight = Color.Lerp(StoneLight, WarpBright, tl.Chaos * 0.20f) * a;
        Color sHi = Color.Lerp(StoneHighlight, WarpBright, tl.Chaos * 0.28f) * a;
        Color mortar = MortarDark * (0.85f * a);
        Color rDark = RoofDark * a;
        Color rMid = RoofMid * a;
        Color rLight = RoofLight * a;
        Color bDark = BrassDark * a;
        Color bMid = BrassMid * a;
        Color bLight = BrassLight * a;

        // 1. Clock Chamber (y - 58 .. y) -> width 58px, rich ashlar masonry + corner quoins
        RectWorld(b, x - 30f, y - 58f, 60f, 58f, ink);
        RectWorld(b, x - 28f, y - 56f, 56f, 54f, sDark);
        RectWorld(b, x - 24f, y - 54f, 40f, 50f, sMid);
        RectWorld(b, x + 16f, y - 54f, 10f, 50f, sLight * 0.90f);
        DrawAshlarCourses(b, x - 24f, y - 54f, 48f, 50f, 12f, 733, mortar, sLight * 0.5f, sDark * 0.8f);
        DrawQuoinEdge(b, x - 28f, y - 54f, 50f, false, mortar, sDark, sMid);
        DrawQuoinEdge(b, x + 28f, y - 54f, 50f, true, mortar, sMid, sHi);

        // Ornate Gilded Cornice & Corbel Gallery separating Clock Chamber from Open Belfry (金边!)
        RectWorld(b, x - 36f, y - 64f, 72f, 10f, ink);
        RectWorld(b, x - 34f, y - 62f, 68f, 6f, sMid);
        RectWorld(b, x - 34f, y - 62f, 68f, 2f, bMid);
        RectWorld(b, x - 18f, y - 62f, 50f, 2f, bLight);
        for (float cx = x - 28f; cx <= x + 24f; cx += 12f)
            RectWorld(b, cx, y - 56f, 4f, 4f, bDark);

        // Handcrafted Readable Gothic Cathedral Clock Face centered at y - 30 (s.Left.Y - 142)
        float clockLit = MathHelper.Clamp(1f - tl.Chaos * 0.65f, 0.25f, 1f);
        DrawGothicClockFace(b, new Vector2(x, y - 30f), 17f, minAng, hrAng, clockLit, cracked: false, a);

        // 2. Open Gothic Belfry (y - 108 .. y - 62) -> surrounds s.Left - (0, 190)!
        // Deep arched dark interior recess behind the hanging bronze bell
        RectWorld(b, x - 24f, y - 104f, 48f, 42f, VoidBlack * (0.82f * a));
        // Pointed stone arch soffit corners framing the belfry opening
        RectWorld(b, x - 24f, y - 104f, 10f, 10f, sDark);
        RectWorld(b, x + 14f, y - 104f, 10f, 10f, sDark);
        RectWorld(b, x - 24f, y - 104f, 6f, 16f, sDark);
        RectWorld(b, x + 18f, y - 104f, 6f, 16f, sMid);

        // Twin chamfered gothic belfry columns with gilded capitals & bases
        RectWorld(b, x - 32f, y - 108f, 10f, 46f, ink);
        RectWorld(b, x - 30f, y - 106f, 6f, 42f, sMid);
        RectWorld(b, x - 30f, y - 106f, 6f, 4f, bMid);
        RectWorld(b, x + 22f, y - 108f, 10f, 46f, ink);
        RectWorld(b, x + 24f, y - 106f, 6f, 42f, sLight);
        RectWorld(b, x + 24f, y - 106f, 6f, 4f, bLight);

        // Heavy oak timber bell-yoke beam & iron cross-straps supporting the bronze bell
        RectWorld(b, x - 22f, y - 102f, 44f, 6f, ink);
        RectWorld(b, x - 20f, y - 100f, 40f, 4f, TimberMid * a);
        RectWorld(b, x - 6f, y - 100f, 12f, 4f, IronMid * a);

        // Belfry Gothic Crown Cornice with Gilded Battlement Trim (金边!)
        RectWorld(b, x - 36f, y - 114f, 72f, 8f, ink);
        RectWorld(b, x - 34f, y - 112f, 68f, 4f, sMid);
        RectWorld(b, x - 34f, y - 112f, 68f, 2f, bLight);

        // Corner gothic spirelet pinnacles flanking the belfry crown (with gold tips!)
        for (int side = -1; side <= 1; side += 2)
        {
            float px = side < 0 ? x - 36f : x + 28f;
            RectWorld(b, px, y - 128f, 8f, 16f, ink);
            RectWorld(b, px + 2f, y - 126f, 4f, 12f, side < 0 ? sMid : sHi);
            RectWorld(b, px + 2f, y - 132f, 4f, 6f, ink);
            RectWorld(b, px + 3f, y - 131f, 2f, 4f, bLight);
        }

        // 3. Steep Slate-Shingled Gothic Spire (y - 153 .. y - 112 -> peaks at s.Left.Y - 265!)
        DrawShingledRoof(b, x, y - 112f, 60f, 8f, 7, 6f, ink, rDark, rMid, rLight, bMid, drawRidgeCrest: false);

        // Small gothic roof dormer lucarne on the steep spire face
        RectWorld(b, x - 6f, y - 132f, 12f, 12f, ink);
        RectWorld(b, x - 4f, y - 130f, 8f, 8f, VoidBlack * (0.85f * a));
        RectWorld(b, x - 6f, y - 134f, 12f, 2f, bMid);

        // Ornate Gilded Imperial Finial Cross right at s.Left.Y - 265
        RectWorld(b, x - 2f, y - 158f, 4f, 16f, ink);
        RectWorld(b, x - 7f, y - 151f, 14f, 4f, ink);
        RectWorld(b, x - 1f, y - 156f, 2f, 14f, bMid);
        RectWorld(b, x - 5f, y - 150f, 10f, 2f, bLight);
        BoxWorld(b, x, y - 150f, 4f, 4f, bLight);
    }

    private static void DrawClockChamberRuined(
        SpriteBatch b, Vector2 pos, float tilt, float minAng, float hrAng, in VigilTimeline tl, float k)
    {
        Color ink = InkDark * k;
        Color sDark = StoneDark * k;
        Color sMid = StoneMid * k;
        Color sLight = StoneLight * k;
        float shear = MathF.Sin(tilt) * 11f;

        // Heavy canted masonry block with corner quoin accents & exposed iron gear teeth
        for (int row = 0; row < 6; row++)
        {
            float sx = pos.X + (row - 2.5f) * (shear * 0.28f);
            float sy = pos.Y - 24f + row * 8f;
            float rw = row == 0 ? 40f : (row == 5 ? 54f : 50f);
            RectWorld(b, sx - rw * 0.5f - 2f, sy, rw + 4f, 8f, ink);
            RectWorld(b, sx - rw * 0.5f, sy, rw, 8f, row % 2 == 0 ? sDark : sMid);
            RectWorld(b, sx + rw * 0.24f, sy, 8f, 6f, sLight * 0.88f);
            if (row == 0) RectWorld(b, sx - rw * 0.45f, sy, rw * 0.9f, 2f, BrassDark * k);
        }

        // Shattered handcrafted Gothic Clock Face still readable inside the fallen stone block!
        DrawGothicClockFace(b, pos + new Vector2(shear * 0.12f, 0f), 14f, minAng, hrAng, 0.12f, cracked: true, k);

        // Exposed snapped brass clockwork gear & pendulum rod protruding from the broken side
        BoxWorld(b, pos.X - 20f, pos.Y + 8f, 8f, 8f, ink);
        BoxWorld(b, pos.X - 20f, pos.Y + 8f, 4f, 4f, BrassMid * k);
        SteppedBarWorld(b, pos + new Vector2(-18f, 10f), pos + new Vector2(-30f, 18f), 2f, BrassDark * k, 5);
    }

    private static void DrawBrokenBelfryPillar(SpriteBatch b, Vector2 pos, float tilt, float k)
    {
        Color ink = InkDark * k;
        Color sDark = StoneDark * k;
        Color sMid = StoneMid * k;
        Color sLight = StoneLight * k;
        float shear = MathF.Sin(tilt) * 9f;

        for (int i = 0; i < 5; i++)
        {
            float sx = pos.X + (i - 2f) * (shear * 0.52f);
            float sy = pos.Y - 14f + i * 6f;
            float w = i == 0 ? 28f : (i == 4 ? 22f : 20f);
            RectWorld(b, sx - w * 0.5f - 2f, sy, w + 4f, 6f, ink);
            RectWorld(b, sx - w * 0.5f, sy, w, 6f, (i & 1) == 0 ? sMid : sDark);
            RectWorld(b, sx + w * 0.2f, sy, 4f, 4f, sLight * 0.90f);
            if (i == 0) RectWorld(b, sx - w * 0.4f, sy, w * 0.8f, 2f, BrassMid * k);
        }
    }

    private static void DrawBrokenSpireCrown(SpriteBatch b, Vector2 pos, float tilt, float k)
    {
        Color ink = InkDark * k;
        Color rDark = RoofDark * k;
        Color rMid = RoofMid * k;
        Color rLight = RoofLight * k;
        float dxPerTier = MathF.Sin(tilt) * 8.5f;

        // Canted stepped shingled gothic spire driven nose-first into the courtyard rubble
        for (int i = 0; i < 7; i++)
        {
            float frac = i / 6f;
            float w = Snap2(MathHelper.Lerp(48f, 6f, frac));
            float tx = pos.X + i * dxPerTier;
            float ty = pos.Y - i * 5f;
            RectWorld(b, tx - w * 0.5f - 2f, ty, w + 4f, 6f, ink);
            RectWorld(b, tx - w * 0.5f, ty, w, 6f, rDark);
            RectWorld(b, tx - w * 0.28f, ty, Math.Max(4f, w * 0.56f), 4f, rMid);
            RectWorld(b, tx + w * 0.14f, ty, Math.Max(2f, w * 0.24f), 4f, rLight);
        }
        // Bent gilded finial cross tip
        float fx = pos.X + 7f * dxPerTier;
        float fy = pos.Y - 34f;
        RectWorld(b, fx - 2f, fy - 6f, 4f, 12f, ink);
        RectWorld(b, fx - 5f, fy - 2f, 10f, 4f, ink);
        RectWorld(b, fx - 1f, fy - 4f, 2f, 10f, BrassMid * k);
        RectWorld(b, fx - 4f, fy - 1f, 8f, 2f, BrassLight * k);
    }

    private static void DrawBrokenTimberYoke(SpriteBatch b, Vector2 pos, float tilt, float k)
    {
        float cos = MathF.Cos(tilt);
        float sin = MathF.Sin(tilt);
        Vector2 half = new Vector2(cos * 16f, sin * 16f);
        SteppedBarWorld(b, pos - half, pos + half, 6f, InkDark * k, 8);
        SteppedBarWorld(b, pos - half, pos + half, 4f, TimberMid * k, 8);
        BoxWorld(b, pos.X, pos.Y, 6f, 6f, IronMid * k);
    }

    private static void DrawSettledRubbleMound(
        SpriteBatch b, float cx, float groundY, float halfSpan, float maxH, float vis, int seed, float k)
    {
        Color ink = InkDark * (vis * k);
        Color sDark = StoneDark * (vis * k);
        Color sMid = StoneMid * (vis * k);
        Color sLight = StoneLight * (vis * k);
        Color rMid = RoofMid * (vis * k);

        // Layered ashlar rubble heap resting cleanly at groundY (never dipping into tiles!)
        const int blocks = 9;
        for (int i = 0; i < blocks; i++)
        {
            float u = (i / (float)(blocks - 1)) * 2f - 1f;
            float env = 1f - u * u;
            float bx = cx + u * halfSpan;
            float bw = Snap2(10f + Hash01(seed + i * 17) * 10f);
            float bh = Snap2(4f + (maxH - 4f) * env * (0.55f + 0.45f * Hash01(seed + i * 29)));
            float by = groundY - bh;

            RectWorld(b, bx - bw * 0.5f - 2f, by - 2f, bw + 4f, bh + 2f, ink);
            Color fill = (i % 4 == 1) ? rMid : ((i & 1) == 0 ? sMid : sDark);
            RectWorld(b, bx - bw * 0.5f, by, bw, bh, fill);
            RectWorld(b, bx - bw * 0.5f + 2f, by, Math.Max(2f, bw - 4f), 2f, sLight);
        }
    }

    // =========================================================================
    // Layer 2.5: Great Bronze Bell — Chain Whip, Heavy Plunge, Impact Rebound & Crater!
    // =========================================================================
    private static void DrawGreatBellAndChain(
        SpriteBatch b, ChapterScene s, in VigilTimeline tl, Vector2 belfryPos, Vector2 bridgeHitPos)
    {
        float k = tl.Fade;
        Vector2 bellPos;
        float tilt;
        bool cracked = tl.BellFlight >= 0.95f;

        if (tl.BellFlight <= 0.001f)
        {
            if (tl.TowerBreak > 0.005f)
            {
                // Omen 436..442: Tower cracks first; bell whips violently on its taut chain right before snapping!
                float whipT = MathHelper.Clamp(tl.RuinPhysicsAge / 6f, 0f, 1f);
                tilt = MathHelper.Lerp(0.12f, 0.68f, whipT);
                bellPos = belfryPos + new Vector2(whipT * 12f, 2f + whipT * 6f);
                SteppedBarWorld(b, belfryPos - new Vector2(0f, 18f), bellPos - new Vector2(2f, 14f), 2f,
                    Color.Lerp(IronMid, EmberHot, whipT) * k, 6);
                // Shearing iron spark right at the snapping chain link
                if (whipT > 0.45f)
                    BoxWorld(b, belfryPos.X + 2f, belfryPos.Y - 14f, 4f, 4f, LampAmberHot * (whipT * k));
            }
            else
            {
                // Intact in belfry: steady pendulum swing in calm Omen; freezes taut during lock-on
                float amp = tl.FirstLock > 0.05f ? (1f - tl.FirstLock) * 0.22f : 0.26f;
                tilt = MathF.Sin(tl.Time * 0.052f) * amp;
                bellPos = belfryPos + new Vector2(MathF.Sin(tilt) * 8f, 2f - tl.TowerStrain * 4f);
                SteppedBarWorld(b, belfryPos - new Vector2(0f, 18f), bellPos - new Vector2(0f, 14f), 2f, IronMid * k, 6);
            }
        }
        else if (tl.BellFlight < 1f)
        {
            // Heavy-mass ballistic trajectory: forceful upward-right whip kick then accelerating gravity drop!
            float u = tl.BellFlight;
            float x = MathHelper.Lerp(belfryPos.X + 12f, bridgeHitPos.X, u);
            float gravCurve = MathF.Pow(u, 2.25f);
            float whipArc = -48f * u * (1f - u) * (1f - u * 0.4f);
            float y = MathHelper.Lerp(belfryPos.Y + 8f, bridgeHitPos.Y - 4f, gravCurve) + whipArc;
            bellPos = new Vector2(x, y);
            // Weighty mid-air tumble rotation
            tilt = MathHelper.Lerp(0.68f, 0.46f, u) + MathF.Sin(u * MathHelper.Pi * 1.6f) * 0.45f;

            // Trailing snapped iron chain links whipping behind the falling bronze bell!
            for (int t = 1; t <= 4; t++)
            {
                float pu = Math.Max(0f, u - t * 0.048f);
                float px = MathHelper.Lerp(belfryPos.X + 12f, bridgeHitPos.X, pu) - t * 3f;
                float py = MathHelper.Lerp(belfryPos.Y + 8f, bridgeHitPos.Y - 4f, MathF.Pow(pu, 2.25f))
                    - 48f * pu * (1f - pu) * (1f - pu * 0.4f) - 10f;
                Color linkCol = tl.IsRewinding ? BreachGold * (0.85f * k) : IronLight * ((1f - t * 0.18f) * k);
                BoxWorld(b, px, py, 6f, 4f, InkDark * (0.75f * k));
                BoxWorld(b, px, py, 4f, 2f, linkCol);
            }
        }
        else
        {
            // Heavy impact compression + 5px solid bronze rebound bounce (BellImpactAge 0..14), then settles deep in crater!
            float bounceOffset = 0f;
            float bounceTilt = 0f;
            if (tl.BellImpactAge < 14f && !tl.IsRewinding)
            {
                float bt = tl.BellImpactAge / 14f;
                // First 2 frames: crunch slightly down (+3px), then heavy rebound (-6px) and settle!
                bounceOffset = bt < 0.16f
                    ? 3f * (bt / 0.16f)
                    : -MathF.Sin(((bt - 0.16f) / 0.84f) * MathHelper.Pi) * 6f * (1f - bt * 0.3f);
                bounceTilt = MathF.Sin(bt * MathHelper.TwoPi) * 0.16f * (1f - bt);
            }

            // During s.Breach > 0, resonates & levitates slightly upward with arcane shards!
            float levitate = tl.BreachFlinch > 0.02f
                ? tl.BreachFlinch * (9f + 3f * MathF.Sin(tl.Time * 0.25f))
                : 0f;

            bellPos = bridgeHitPos - new Vector2(0f, 8f + levitate - bounceOffset);
            tilt = 0.46f + bounceTilt - tl.BreachFlinch * 0.16f;
        }

        // Draw sculpted 2x2 stepped bronze bell (3-tier brass shading + crown cannons + dark rim + warp crack)
        DrawGreatBellSprite(b, bellPos, tilt, cracked, in tl, k);

        // Rolling stepped pixel-art shockwave dust clouds & bronze toll ring right as the bell slams the bridge!
        if (tl.BellFlight >= 0.99f && tl.BellImpactAge < 36f && !tl.IsRewinding)
        {
            float impT = tl.BellImpactAge / 36f;
            DrawImpactDustBurst(b, bridgeHitPos.X, bridgeHitPos.Y + 4f, impT, 76f, k, includeEmbers: true);

            // Crisp bronze acoustic shock arcs radiating outward from the clanging bell (frames 0..18)
            if (tl.BellImpactAge < 18f)
            {
                float ringT = tl.BellImpactAge / 18f;
                float ringFade = (1f - ringT) * k;
                float ringR = Snap2(MathHelper.Lerp(22f, 56f, EaseOutCubic(ringT)));
                Color tollCol = Color.Lerp(BrassLight, LampAmberHot, 0.5f) * (0.86f * ringFade);
                for (int side = -1; side <= 1; side += 2)
                {
                    RectWorld(b, bellPos.X + side * ringR - 1f, bellPos.Y - 8f, 2f, 16f, tollCol);
                    BoxWorld(b, bellPos.X + side * (ringR - 4f), bellPos.Y - 12f, 4f, 2f, tollCol);
                    BoxWorld(b, bellPos.X + side * (ringR - 4f), bellPos.Y + 12f, 4f, 2f, tollCol);
                }
            }
        }
    }

    private static void DrawImpactDustBurst(
        SpriteBatch b, float cx, float groundY, float t, float maxSpread, float k, bool includeEmbers = false)
    {
        float fade = (1f - t) * (1f - t * 0.35f) * k;
        if (fade <= 0.03f) return;

        float spread = MathHelper.Lerp(10f, maxSpread, EaseOutCubic(t));
        // Twin rolling pixel-art stone dust billows shooting outward left & right along groundY!
        for (int side = -1; side <= 1; side += 2)
        {
            float px1 = cx + side * spread;
            float py1 = groundY - 6f - t * 14f;
            float r1 = Snap2(MathHelper.Lerp(10f, 16f, t));
            DrawPixelSmokePuff(b, px1, py1, r1, StoneDark, StoneMid, StoneLight, fade * 0.85f);

            float px2 = cx + side * (spread * 0.56f);
            float py2 = groundY - 12f - t * 22f;
            float r2 = Snap2(MathHelper.Lerp(8f, 13f, t));
            DrawPixelSmokePuff(b, px2, py2, r2, StoneDark, StoneLight, MoonRim, fade * 0.65f);

            if (includeEmbers && t < 0.65f)
            {
                float spX = cx + side * (spread * 1.15f);
                float spY = groundY - 10f - t * 34f;
                BoxWorld(b, spX, spY, 4f, 4f, EmberHot * ((1f - t / 0.65f) * k));
            }
        }
    }

    private static void DrawGreatBellSprite(
        SpriteBatch b, Vector2 center, float tilt, bool cracked, in VigilTimeline tl, float k)
    {
        Color ink = InkDark * k;
        Color bDark = BrassDark * k;
        Color bMid = BrassMid * k;
        Color bLight = BrassLight * k;
        float sinT = MathF.Sin(tilt);

        // Crown cannons (top suspension loop)
        float topDx = 16f * sinT * 0.75f;
        RectWorld(b, center.X + topDx - 6f, center.Y - 20f, 12f, 6f, ink);
        RectWorld(b, center.X + topDx - 4f, center.Y - 18f, 8f, 4f, bMid);

        // 7 stepped horizontal bell-profile rings from shoulder down to flared sound bow
        ReadOnlySpan<float> ringWidths = stackalloc float[] { 12f, 18f, 22f, 24f, 28f, 34f, 40f };
        for (int i = 0; i < ringWidths.Length; i++)
        {
            float dy = -14f + i * 4f;
            float dx = -dy * sinT * 0.75f;
            float w = ringWidths[i];
            float rx = center.X + dx;
            float ry = center.Y + dy;

            RectWorld(b, rx - w * 0.5f - 2f, ry - 2f, w + 4f, 6f, ink);
            RectWorld(b, rx - w * 0.5f, ry, w, 4f, bDark);
            RectWorld(b, rx - w * 0.34f, ry, Math.Max(4f, w * 0.68f), 4f, bMid);
            // Specular highlight & embossed golden inscription bands at shoulder (i=1) & sound bow (i=5)
            bool band = (i == 1 || i == 5);
            RectWorld(b, rx + w * (band ? -0.25f : 0.08f), ry, Math.Max(2f, w * (band ? 0.58f : 0.24f)),
                band ? 2f : 4f, bLight);
        }

        // Deep dark bell underside cavity & heavy iron clapper ball
        float lipDx = -12f * sinT * 0.75f;
        RectWorld(b, center.X + lipDx - 16f, center.Y + 14f, 32f, 4f, ink);
        RectWorld(b, center.X + lipDx - 12f, center.Y + 14f, 24f, 2f, VoidBlack * k);
        BoxWorld(b, center.X + lipDx + sinT * 5f, center.Y + 16f, 6f, 6f, ink);
        BoxWorld(b, center.X + lipDx + sinT * 5f, center.Y + 16f, 4f, 4f, IronLight * k);

        // Glowing fracture fissure along the embedded bronze bell after smashing the bridge
        if (cracked)
        {
            Color crackGlow = tl.BreachFlinch > 0.05f ? BreachCyan : Color.Lerp(EmberHot, WarpBright, 0.55f);
            SteppedBarWorld(b,
                center + new Vector2(-4f, -6f),
                center + new Vector2(4f + lipDx * 0.5f, 12f),
                2f, crackGlow * (0.90f * k), 6);
        }
    }

    // =========================================================================
    // Layer 2 (Mid Hero): Central Terrain-Following Gothic Stone Bridge (s.Center)
    // Never obscures terrain tiles below groundY! Steps naturally over slopes!
    // =========================================================================
    private static void DrawBridgeAndRuins(
        SpriteBatch b, ChapterScene s, in VigilTimeline tl, Vector2 bridgeHitPos)
    {
        float k = tl.Fade;
        float cx = s.Center.X;

        Color ink = InkDark * k;
        Color sDark = StoneDark * k;
        Color sMid = StoneMid * k;
        Color sLight = Color.Lerp(StoneLight, WarpBright, tl.Chaos * 0.18f) * k;
        Color bMid = BrassMid * k;

        // Left & right carved stone bridge end-piers (±146px) anchored to exact local ground!
        for (int side = -1; side <= 1; side += 2)
        {
            float px = cx + side * 146f;
            float py = SampleGroundY(s, px);

            // Chamfered pier plinth (ends cleanly at py!)
            RectWorld(b, px - 16f, py - 8f, 32f, 8f, ink);
            RectWorld(b, px - 14f, py - 6f, 28f, 6f, sDark);
            // Pier shaft with recessed gothic panel & right bevel
            RectWorld(b, px - 14f, py - 40f, 28f, 34f, ink);
            RectWorld(b, px - 12f, py - 38f, 24f, 30f, sDark);
            RectWorld(b, px - 10f, py - 36f, 16f, 28f, sMid);
            RectWorld(b, px + 6f, py - 36f, 4f, 28f, sLight * 0.90f);
            // Recessed gothic arch panel on pier face
            RectWorld(b, px - 4f, py - 30f, 8f, 16f, VoidBlack * (0.45f * k));
            // Molded pier capital with brass trim
            RectWorld(b, px - 16f, py - 44f, 32f, 6f, ink);
            RectWorld(b, px - 14f, py - 42f, 28f, 2f, sLight);
            RectWorld(b, px - 12f, py - 40f, 24f, 2f, bMid);

            // Imperial Aquila Standard grounded behind outer pier
            if (TryGetAsset("Standard", out Texture2D stdTex))
            {
                float stdX = px + side * 22f;
                Vector2 stdPos = new(stdX, SampleGroundY(s, stdX) - 2f);
                Color stdTint = Color.Lerp(Color.White, StoneMid, 0.22f + 0.28f * tl.Chaos) * (0.90f * k);
                b.Draw(stdTex, (stdPos - Main.screenPosition).Floor(), null, stdTint, 0f,
                    new Vector2(stdTex.Width * 0.5f, stdTex.Height), 0.80f,
                    side < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
            }
        }

        // Waist-high (~18px) Gothic Stone Balustrade stepped across local terrain elevation!
        float wallLeft = cx - 132f;
        float wallRight = cx + 132f;
        float breachHalf = 54f * EaseOutCubic(tl.BridgeBreak);
        float gapL = bridgeHitPos.X - breachHalf;
        float gapR = bridgeHitPos.X + breachHalf;

        if (tl.BridgeBreak <= 0.02f)
        {
            DrawTerrainSteppedBridgeWall(b, s, wallLeft, wallRight, ink, sDark, sMid, sLight, k);
        }
        else
        {
            // Left broken parapet wall (断墙)
            if (gapL > wallLeft + 10f)
            {
                DrawTerrainSteppedBridgeWall(b, s, wallLeft, gapL, ink, sDark, sMid, sLight, k);
                DrawBrokenWallEdge(b, gapL, SampleGroundY(s, gapL), +1, in tl, k);
            }
            // Right broken parapet wall (断墙)
            if (wallRight > gapR + 10f)
            {
                DrawTerrainSteppedBridgeWall(b, s, gapR, wallRight, ink, sDark, sMid, sLight, k);
                DrawBrokenWallEdge(b, gapR, SampleGroundY(s, gapR), -1, in tl, k);
            }

            // Smashed masonry crater rubble mound & smoldering embers beneath the fallen bronze bell!
            float hitGroundY = SampleGroundY(s, bridgeHitPos.X);
            DrawSettledRubbleMound(b, bridgeHitPos.X, hitGroundY, breachHalf * 0.92f, 14f, tl.BridgeBreak, 809, k);

            float emberVis = MathHelper.Clamp(1.15f - tl.BellImpactAge / 280f, 0.25f, 1f) * k;
            if (!tl.IsLost)
            {
                RectWorld(b, bridgeHitPos.X - 24f, hitGroundY - 4f, 48f, 2f, EmberHot * (0.78f * emberVis));
                DrawPixelFireTongue(b, bridgeHitPos.X - 22f, hitGroundY - 4f, 8f, 12f, tl.Time, 821, 0.72f * tl.BridgeBreak, k);
                DrawPixelFireTongue(b, bridgeHitPos.X + 24f, hitGroundY - 4f, 8f, 10f, tl.Time, 827, 0.65f * tl.BridgeBreak, k);
                if (!BattleEffects.Reduced && tl.Chaos > 0.4f)
                    DrawPixelSmokePlume(b, bridgeHitPos.X + 8f, hitGroundY - 16f, 36f, -10f, tl.Time, 3, 839, tl.Chaos, k * 0.65f);
            }
        }
    }

    private static void DrawTerrainSteppedBridgeWall(
        SpriteBatch b, ChapterScene s, float x0, float x1,
        Color ink, Color sDark, Color sMid, Color sLight, float k)
    {
        const float bayW = 22f;
        for (float x = x0; x < x1 - 4f; x += bayW)
        {
            float segW = Math.Min(bayW, x1 - x);
            float gy = SampleGroundY(s, x + segW * 0.5f);

            // Crisp 2px grounding contact seam right at gy - 2 (never covers terrain tiles below gy!)
            RectWorld(b, x, gy - 18f, segW, 18f, ink * 0.90f);
            RectWorld(b, x + 2f, gy - 16f, Math.Max(2f, segW - 2f), 14f, sDark * 0.94f);
            RectWorld(b, x + 2f, gy - 14f, Math.Max(2f, segW - 2f), 8f, sMid * 0.90f);
            // Beveled top capstone rail
            RectWorld(b, x, gy - 18f, segW, 2f, sLight * 0.88f);
            // Recessed pointed gothic trefoil cutout inside each balustrade bay
            if (segW >= 16f)
            {
                RectWorld(b, x + segW * 0.5f - 3f, gy - 12f, 6f, 8f, VoidBlack * (0.58f * k));
                RectWorld(b, x + segW * 0.5f - 1f, gy - 14f, 2f, 2f, VoidBlack * (0.58f * k));
            }
        }
    }

    private static void DrawBrokenWallEdge(
        SpriteBatch b, float edgeX, float groundY, int dirIntoGap, in VigilTimeline tl, float k)
    {
        Color ink = InkDark * k;
        Color sDark = StoneDark * k;
        Color sMid = StoneMid * k;
        Color sLight = StoneLight * k;
        float dir = dirIntoGap;

        // Stepped jagged stone teeth framing the shattered bridge breach (断墙)
        RectWorld(b, edgeX - (dir > 0 ? 2f : 12f), groundY - 22f, 14f, 22f, ink);
        RectWorld(b, edgeX - (dir > 0 ? 0f : 10f), groundY - 20f, 10f, 18f, sMid);
        RectWorld(b, edgeX + dir * 4f - 2f, groundY - 14f, 10f, 14f, ink);
        RectWorld(b, edgeX + dir * 4f, groundY - 12f, 6f, 10f, sLight * 0.88f);
        RectWorld(b, edgeX + dir * 10f - 2f, groundY - 8f, 8f, 8f, ink);
        RectWorld(b, edgeX + dir * 10f, groundY - 6f, 4f, 6f, sDark);

        // Exposed snapped iron tie-rod rebar
        SteppedBarWorld(b,
            new Vector2(edgeX, groundY - 14f),
            new Vector2(edgeX + dir * 14f, groundY - 20f),
            2f, IronMid * k, 5);

        // Golden chronal weld seam when rewinding in Act.Won
        if (tl.Rewind > 0.08f)
            RectWorld(b, edgeX - 2f, groundY - 22f, 4f, 22f, BreachGold * (0.88f * tl.Rewind * k));
    }

    // =========================================================================
    // Layer 2 (Mid Hero): Right-Side Imperial Forge Workshop Sanctuary (s.Right)
    // Stone Ashlar, Brick Quoins, Shingled Roof, Dormer, Chimney Smoke,
    // Outdoor Anvil Awning & Stubborn Arched Glowing Sanctuary Window!
    // =========================================================================
    private static void DrawForgeWorkshop(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        float k = tl.Fade;
        bool reduced = BattleEffects.Reduced;
        float rx = s.Right.X;
        float ry = s.Right.Y;

        Color ink = InkDark * k;
        Color sDark = StoneDark * k;
        Color sMid = StoneMid * k;
        Color sLight = Color.Lerp(StoneLight, WarpBright, tl.Chaos * 0.16f) * k;
        Color sHi = StoneHighlight * k;
        Color mortar = MortarDark * (0.85f * k);
        Color rDark = RoofDark * k;
        Color rMid = RoofMid * k;
        Color rLight = RoofLight * k;
        Color bDark = BrickDark * k;
        Color bMid = BrickMid * k;
        Color bLight = BrickLight * k;
        Color tDark = TimberDark * k;
        Color tMid = TimberMid * k;
        Color tLight = TimberLight * k;

        // 1. Tall Brick-and-Iron Forge Chimney on right wing (ry - 142 .. ry - 66)
        float chimX = rx + 42f;
        RectWorld(b, chimX - 11f, ry - 140f, 22f, 76f, ink);
        RectWorld(b, chimX - 9f, ry - 138f, 18f, 72f, bDark);
        RectWorld(b, chimX - 5f, ry - 138f, 10f, 72f, bMid);
        RectWorld(b, chimX + 3f, ry - 138f, 4f, 72f, bLight * 0.85f);
        // Iron chimney reinforcement bands & corbelled stone crown
        RectWorld(b, chimX - 11f, ry - 120f, 22f, 2f, IronMid * k);
        RectWorld(b, chimX - 11f, ry - 98f, 22f, 2f, IronMid * k);
        RectWorld(b, chimX - 14f, ry - 144f, 28f, 6f, ink);
        RectWorld(b, chimX - 12f, ry - 142f, 24f, 2f, sHi);

        // Organic billowing multi-puff pixel chimney smoke (warm hearth -> thick soot + sparks in chaos!)
        DrawPixelSmokePlume(b, chimX, ry - 146f, 62f, -16f, tl.Time, reduced ? 3 : 5, 901, tl.Chaos, k);

        // 2. Main Gothic Stone-and-Timber Forge Hall Body (rx - 64 .. rx + 64, height 80px)
        //    Grounded cleanly at ry with zero overlap into terrain tiles!
        RectWorld(b, rx - 66f, ry - 80f, 132f, 80f, ink);
        RectWorld(b, rx - 64f, ry - 78f, 128f, 78f, sDark);
        RectWorld(b, rx - 60f, ry - 74f, 100f, 74f, sMid);
        RectWorld(b, rx + 40f, ry - 74f, 20f, 74f, sLight * 0.85f);

        // Ashlar stonework & alternating red-brick corner quoins (砖角!)
        DrawAshlarCourses(b, rx - 58f, ry - 72f, 114f, 70f, 14f, 919, mortar, sLight * 0.5f, sDark * 0.8f);
        DrawQuoinEdge(b, rx - 64f, ry - 76f, 74f, false, ink, bDark, bMid);
        DrawQuoinEdge(b, rx + 64f, ry - 76f, 74f, true, ink, bMid, bLight);

        // Heavy timber half-framing beams & wrought-iron anchor tie-plates
        RectWorld(b, rx - 64f, ry - 78f, 128f, 4f, tDark);
        RectWorld(b, rx - 64f, ry - 48f, 128f, 4f, tDark);
        RectWorld(b, rx - 64f, ry - 48f, 128f, 2f, tMid);
        RectWorld(b, rx - 10f, ry - 78f, 6f, 78f, tDark);
        RectWorld(b, rx - 8f, ry - 78f, 2f, 78f, tMid);
        // Decorative X-brace iron tie plate
        BoxWorld(b, rx - 36f, ry - 62f, 8f, 2f, IronLight * k);
        BoxWorld(b, rx - 36f, ry - 62f, 2f, 8f, IronLight * k);

        // 3. Steep Shingled Gothic Workshop Roof (屋瓦) + Roof Dormer + Battle Scorch Notch
        float leftNotch = tl.BridgeBreak > 0.3f ? 10f * tl.BridgeBreak : 0f;
        DrawShingledRoof(b, rx, ry - 78f, 140f, 42f, 7, 6f, ink, rDark, rMid, rLight,
            BrassMid * (0.9f * k), leftNotch: leftNotch, drawRidgeCrest: true);

        // Small gabled roof dormer window facing the plaza
        float dormX = rx - 24f;
        float dormY = ry - 94f;
        RectWorld(b, dormX - 10f, dormY - 16f, 20f, 16f, ink);
        RectWorld(b, dormX - 8f, dormY - 14f, 16f, 14f, sMid);
        RectWorld(b, dormX - 12f, dormY - 18f, 24f, 4f, ink);
        RectWorld(b, dormX - 8f, dormY - 22f, 16f, 4f, rMid);
        float dormLit = tl.SanctuaryLamp * 0.72f;
        DrawGothicArchedWindow(b, dormX, dormY - 2f, 8f, 10f, dormLit, tl.Time, 937, ink, sLight, tl.Chaos, k);

        // 4. Outdoor Left-Wing Timber Forge Awning + Anvil + Glowing Coal Brazier!
        float awX0 = rx - 94f;
        float awX1 = rx - 64f;
        float awGroundY = SampleGroundY(s, rx - 78f);
        // Slanted timber awning roof & support post
        SteppedBarWorld(b, new Vector2(awX0, awGroundY - 34f), new Vector2(awX1, awGroundY - 44f), 6f, ink, 7);
        SteppedBarWorld(b, new Vector2(awX0 + 2f, awGroundY - 34f), new Vector2(awX1, awGroundY - 44f), 4f, rMid, 7);
        RectWorld(b, awX0 + 2f, awGroundY - 34f, 4f, 34f, ink);
        RectWorld(b, awX0 + 3f, awGroundY - 32f, 2f, 32f, tMid);

        // Blacksmith anvil on oak stump under the awning
        float anvX = rx - 76f;
        RectWorld(b, anvX - 5f, awGroundY - 10f, 10f, 10f, ink);
        RectWorld(b, anvX - 3f, awGroundY - 8f, 6f, 8f, tMid);
        RectWorld(b, anvX - 8f, awGroundY - 14f, 16f, 4f, ink);
        RectWorld(b, anvX - 6f, awGroundY - 14f, 12f, 2f, IronLight * k);
        RectWorld(b, anvX + 4f, awGroundY - 14f, 6f, 2f, IronMid * k); // anvil horn

        // Warm outdoor forge coal brazier (glows warmly while sanctuary lives, dims in Lost)
        if (tl.SanctuaryLamp > 0.12f)
        {
            float brazX = rx - 86f;
            RectWorld(b, brazX - 5f, awGroundY - 8f, 10f, 8f, ink);
            RectWorld(b, brazX - 3f, awGroundY - 6f, 6f, 4f, IronMid * k);
            DrawPixelFireTongue(b, brazX, awGroundY - 8f, 8f, 10f, tl.Time, 941, tl.SanctuaryLamp * 0.85f, k);
        }

        // 5. Arched Forge Oak Doorway (left bay of workshop)
        RectWorld(b, rx - 48f, ry - 42f, 26f, 42f, ink);
        RectWorld(b, rx - 44f, ry - 46f, 18f, 6f, ink);
        RectWorld(b, rx - 44f, ry - 40f, 18f, 40f, VoidBlack * k);
        RectWorld(b, rx - 42f, ry - 38f, 14f, 38f, tDark);
        RectWorld(b, rx - 40f, ry - 36f, 10f, 34f, tMid * 0.85f);
        RectWorld(b, rx - 42f, ry - 26f, 14f, 2f, IronMid * k);
        RectWorld(b, rx - 42f, ry - 14f, 14f, 2f, IronMid * k);
        BoxWorld(b, rx - 32f, ry - 20f, 2f, 4f, BrassMid * k); // brass latch

        // 6. Prominent Arched Gothic Sanctuary Window (拱窗灯影 — the stubborn last hearth light!)
        //    ZERO flat translucent square! Uses stepped octagonal pixel glow + leaded muntins + sill bounce!
        bool showCraftsman = (s.Phase == Act.Omen && s.Tick < 115);
        DrawGothicArchedWindow(b, rx + 26f, ry - 22f, 28f, 38f, tl.SanctuaryLamp, tl.Time, 953,
            ink, sHi, tl.Chaos, k, allowSilhouette: showCraftsman);

        // Subtle battle-scorch ember tongue on the damaged left roof notch during chaos
        if (tl.BridgeBreak > 0.45f && tl.Chaos > 0.55f && !tl.IsLost)
            DrawPixelFireTongue(b, rx - 58f, ry - 88f, 10f, 12f, tl.Time, 967, 0.70f * tl.Chaos, k);
    }

    // =========================================================================
    // Layer 3.5: Rich Multi-Material Ballistic Rubble (Bricks, Roof Tiles, Woodchips,
    // Molten Sparks) & Atmospheric Embers / Chronal Restoration Motes
    // =========================================================================
    private static void DrawRubbleAndEmbers(
        SpriteBatch b, ChapterScene s, in VigilTimeline tl, Vector2 bridgeHitPos)
    {
        float k = tl.Fade;
        bool reduced = BattleEffects.Reduced;

        // A. Heavy ballistic debris from Bell Tower mid-waist fracture (bricks, shingles, woodchips, sparks!)
        if (tl.RuinPhysicsAge > 0.5f)
        {
            int towerDebris = reduced ? 12 : 24;
            DrawMultiMaterialDebris(b, s, s.Left - new Vector2(0f, 114f),
                tl.RuinPhysicsAge, towerDebris, 101, biasRight: 1.15f, in tl, k);

            // Waist shatter pixel dust burst right as tower breaks (Omen 436..466)
            if (tl.RuinPhysicsAge < 30f && !tl.IsRewinding)
            {
                float dt = tl.RuinPhysicsAge / 30f;
                DrawImpactDustBurst(b, s.Left.X, s.Left.Y - 108f, dt, 44f, k, includeEmbers: true);
            }
        }

        // B. Heavy ballistic debris from Great Bronze Bell smashing the Central Bridge!
        if (tl.BellImpactAge > 0.5f)
        {
            int bridgeDebris = reduced ? 10 : 18;
            DrawMultiMaterialDebris(b, s, bridgeHitPos - new Vector2(0f, 10f),
                tl.BellImpactAge, bridgeDebris, 307, biasRight: 0f, in tl, k);
        }

        // C. Rising embers (chaos fire), chronal gold sparks (Won), or cold falling ash (Lost)
        if (tl.Chaos > 0.25f || tl.Rewind > 0.05f || tl.IsLost)
        {
            int emberCount = reduced ? 12 : 24;
            float spanW = Math.Max(460f, MathF.Abs(s.Right.X - s.Left.X) + 220f);
            float baseGround = s.Center.Y;

            for (int i = 0; i < emberCount; i++)
            {
                float seedX = HashSigned(i * 73 + 19) * spanW * 0.52f;
                float speed = 0.007f + Hash01(i * 41 + 5) * 0.010f;
                float cyc = (tl.Time * speed + Hash01(i * 97 + 3)) % 1f;
                float vis = MathF.Sin(cyc * MathHelper.Pi) * k;
                if (vis <= 0.04f) continue;

                float drift = MathF.Sin(tl.Time * 0.05f + i * 2.1f) * 16f - cyc * 14f;
                float x = s.Center.X + seedX + drift;
                float y = tl.IsLost
                    ? baseGround - 220f + cyc * 220f   // cold falling ash in Lost
                    : baseGround - 6f - cyc * 210f;    // rising embers / chronal motes

                Color col;
                if (tl.Rewind > 0.2f)
                    col = (i % 2 == 0) ? BreachGold : BreachCyan;
                else if (tl.IsLost)
                    col = (i % 3 == 0) ? SmokeLight : StoneLight * 0.65f;
                else
                    col = (i % 4 == 0) ? WarpBright : ((i % 2 == 0) ? EmberHot : EmberRed);

                float sz = (i % 5 == 0) ? 4f : 2f;
                BoxWorld(b, x, y, sz + 2f, sz + 2f, InkDark * (0.42f * vis));
                BoxWorld(b, x, y, sz, sz, col * (0.92f * vis));
            }
        }
    }

    /// <summary>
    /// Deterministic, rewind-safe multi-material ballistic debris:
    /// 0 = Heavy Ashlar Stone Bricks, 1 = Spinning Roof Slate Tiles (瓦片),
    /// 2 = Splintered Oak Woodchips (木屑), 3 = High-Velocity Molten Sparks (火星).
    /// Settles accurately onto local vanilla terrain via <see cref="SampleGroundY"/>!
    /// </summary>
    private static void DrawMultiMaterialDebris(
        SpriteBatch b, ChapterScene s, Vector2 origin, float elapsedFrames,
        int count, int seedBase, float biasRight, in VigilTimeline tl, float k)
    {
        Color ink = InkDark * k;
        Color sDark = StoneDark * k;
        Color sMid = StoneMid * k;
        Color sLight = StoneLight * k;
        Color rMid = RoofMid * k;
        Color rLight = RoofLight * k;
        Color tMid = TimberMid * k;
        Color tLight = TimberLight * k;

        for (int i = 0; i < count; i++)
        {
            int seed = seedBase + i * 53;
            int slot = i % 5;
            int mat = slot <= 1 ? 0 : (slot == 2 ? 1 : (slot == 3 ? 2 : 3)); // 40% bricks, 20% roof tiles, 20% woodchips, 20% sparks

            float delay = Hash01(seed + 11) * (mat == 3 ? 3f : 8f);
            float t = elapsedFrames - delay;
            if (t <= 0f) continue;

            // Sparks burn out quickly after burst (and re-spark during Won rewind!)
            if (mat == 3 && t > 34f) continue;

            float grav = mat switch
            {
                0 => 0.27f, // heavy stone brick
                1 => 0.16f, // fluttering roof tile (air drag)
                2 => 0.20f, // spinning oak woodchip
                _ => 0.14f  // fast ballistic spark
            };

            float vx = HashSigned(seed + 3) * (mat == 3 ? 4.8f : 3.6f) + biasRight;
            float vy0 = -(mat == 3 ? 3.2f : 2.0f) - Hash01(seed + 7) * (mat == 0 ? 4.8f : 5.6f);

            // Estimate landing X to sample exact terrain elevation for that debris piece!
            float approxLandX = origin.X + vx * 34f;
            float groundY = SampleGroundY(s, approxLandX);

            float hDrop = Math.Max(2f, groundY - origin.Y);
            float disc = vy0 * vy0 + 2f * grav * hDrop;
            float tHit = (-vy0 + MathF.Sqrt(Math.Max(0f, disc))) / grav;

            float x;
            float y;
            bool landed = false;
            if (t < tHit)
            {
                x = origin.X + vx * t;
                y = origin.Y + vy0 * t + 0.5f * grav * t * t;
            }
            else
            {
                float vImp = vy0 + grav * tHit;
                float bounceE = mat == 0 ? 0.30f : (mat == 3 ? 0.45f : 0.24f);
                float vyBounce = -vImp * bounceE;
                float tBounceDur = (-2f * vyBounce) / grav;
                float tb = t - tHit;
                if (tb < tBounceDur)
                {
                    x = origin.X + vx * tHit + vx * 0.55f * tb;
                    y = groundY + vyBounce * tb + 0.5f * grav * tb * tb;
                }
                else
                {
                    landed = true;
                    x = origin.X + vx * tHit + vx * 0.55f * tBounceDur;
                    y = SampleGroundY(s, x) - 2f;
                    // Subtle hover resonance during s.Breach > 0!
                    if (tl.BreachFlinch > 0.04f)
                        y -= tl.BreachFlinch * (4f + 5f * Hash01(seed + 23));
                }
            }

            switch (mat)
            {
                case 0: // Heavy Ashlar Stone Brick (2-tone shaded + ink outline)
                {
                    bool flip = !landed && (((int)(t * 0.35f) + i) & 1) == 0;
                    float w = flip ? 8f : 10f;
                    float h = flip ? 10f : 6f;
                    BoxWorld(b, x, y - h * 0.5f, w + 4f, h + 4f, ink);
                    BoxWorld(b, x, y - h * 0.5f, w, h, (i & 1) == 0 ? sMid : sDark);
                    RectWorld(b, x - w * 0.5f + 2f, y - h, Math.Max(2f, w - 4f), 2f, sLight);
                    break;
                }
                case 1: // Spinning Terracotta/Slate Roof Tile (瓦片)
                {
                    bool flat = landed || (((int)(t * 0.42f) + i) & 1) == 0;
                    float w = flat ? 8f : 4f;
                    float h = flat ? 4f : 6f;
                    BoxWorld(b, x, y - h * 0.5f, w + 2f, h + 2f, ink);
                    BoxWorld(b, x, y - h * 0.5f, w, h, rMid);
                    RectWorld(b, x - w * 0.5f, y - h, Math.Max(2f, w - 2f), 2f, rLight);
                    break;
                }
                case 2: // Splintered Oak Woodchip / Beam Shard (木屑)
                {
                    bool horiz = landed || (((int)(t * 0.50f) + i) & 1) == 0;
                    float w = horiz ? 10f : 4f;
                    float h = horiz ? 4f : 8f;
                    BoxWorld(b, x, y - h * 0.5f, w + 2f, h + 2f, ink);
                    BoxWorld(b, x, y - h * 0.5f, w, h, tMid);
                    BoxWorld(b, x, y - h * 0.5f, Math.Max(2f, w - 4f), 2f, tLight);
                    break;
                }
                default: // High-Velocity Molten Spark (火星)
                {
                    float spFade = MathHelper.Clamp(1f - t / 34f, 0f, 1f) * k;
                    Color spCol = (i % 2 == 0) ? LampAmberHot : EmberHot;
                    if (tl.IsRewinding) spCol = BreachGold;
                    BoxWorld(b, x, y - 2f, 4f, 4f, spCol * spFade);
                    BoxWorld(b, x - vx * 1.2f, y - 2f - (vy0 + grav * t) * 0.8f, 2f, 2f, EmberRed * (spFade * 0.75f));
                    break;
                }
            }

            // Golden chronal glint trailing rewinding debris during Act.Won
            if (tl.IsRewinding && tl.Rewind > 0.08f && !landed)
                BoxWorld(b, x, y - 4f, 4f, 4f, BreachGold * (0.85f * tl.Rewind * k));
        }
    }

    // =========================================================================
    // Layer 4A: First Bell-Tower Strike Contact Telegraph & Shatter Burst (Omen 355..468)
    // NOTE: Second zenith-to-tower beam REMOVED so only the Sky Eye pupil link fires!
    // =========================================================================
    private static void DrawFirstStrikeContact(
        SpriteBatch b, ChapterScene s, in VigilTimeline tl, Vector2 target)
    {
        float k = tl.Fade;
        bool reduced = BattleEffects.Reduced;

        // 1. Pre-strike Contact Lock-On Telegraph & Levitating Pebbles (Omen 355..434)
        if (tl.FirstLock > 0.03f && tl.FirstStrike <= 0.02f)
        {
            float lockT = tl.FirstLock;
            Color sightCol = Color.Lerp(WarpBright, BrassLight, lockT);
            float pulse = 0.85f + 0.15f * MathF.Sin(tl.Time * 0.35f);

            // Crisp tightening 2x2 stepped pixel target brackets around belfryPos
            float br = Snap2(MathHelper.Lerp(46f, 16f, EaseOutCubic(lockT)));
            for (int side = -1; side <= 1; side += 2)
            {
                RectWorld(b, target.X + side * br - 2f, target.Y - 12f, 4f, 24f, InkDark * (0.78f * lockT * k));
                RectWorld(b, target.X + side * br - 1f, target.Y - 10f, 2f, 20f, sightCol * (0.94f * lockT * k));
                RectWorld(b, target.X + side * (br - 6f) - 2f, target.Y - 12f, 8f, 2f, sightCol * (0.90f * lockT * k));
                RectWorld(b, target.X + side * (br - 6f) - 2f, target.Y + 10f, 8f, 2f, sightCol * (0.90f * lockT * k));
            }
            // Top & bottom tightening diamond ticks
            float vr = Snap2(MathHelper.Lerp(32f, 12f, EaseOutCubic(lockT)));
            BoxWorld(b, target.X, target.Y - vr, 6f, 2f, sightCol * (0.85f * lockT * k));
            BoxWorld(b, target.X, target.Y + vr, 6f, 2f, sightCol * (0.85f * lockT * k));

            // Contact ignition pinpoint right inside the belfry arch (grows hot approaching tick 435!)
            if (lockT > 0.35f)
            {
                float hot = SmoothStep(0.35f, 1f, lockT) * pulse;
                DrawPixelGlowOctagon(b, target.X, target.Y, MathHelper.Lerp(8f, 20f, hot),
                    WarpMid, BrassLight, 0.32f * hot * k);
                BoxWorld(b, target.X, target.Y, 6f, 6f, sightCol * (0.90f * hot * k));
                BoxWorld(b, target.X, target.Y, 2f, 2f, WarpCore * (0.95f * hot * k));
            }

            // Levitating stone pebbles & shingle chips peeling upward off the trembling bell tower!
            int pebs = reduced ? 4 : 8;
            for (int i = 0; i < pebs; i++)
            {
                float px = target.X + HashSigned(i * 53 + 11) * 34f;
                float py = target.Y + 30f - lockT * (26f + Hash01(i * 29 + 5) * 42f);
                BoxWorld(b, px, py, 6f, 6f, InkDark * (lockT * k));
                BoxWorld(b, px, py, 2f, 2f, (i % 3 == 0 ? BrassLight : (i % 2 == 0 ? StoneLight : WarpBright)) * (lockT * k));
            }
            return;
        }

        // 2. Contact Shatter Burst at Belfry Impact Point (Omen 435..468 — NO top-down zenith beam!)
        if (tl.FirstStrike > 0.01f)
        {
            float str = tl.FirstStrike;
            float age = Math.Max(0f, tl.FirstStrikeAge);
            float coreFade = str * k;

            // Crisp octagonal starburst contact flash centered directly on belfryPos (zero giant rectangles!)
            float starR = Snap2(MathHelper.Lerp(14f, 44f, str));
            DrawPixelGlowOctagon(b, target.X, target.Y, starR, WarpMid, BrassLight, 0.48f * coreFade);

            // Crisp 4-point cross impact flare arms
            float armLen = Snap2(MathHelper.Lerp(18f, 64f, str));
            RectWorld(b, target.X - armLen, target.Y - 2f, armLen * 2f, 4f, WarpBright * (0.86f * coreFade));
            RectWorld(b, target.X - 2f, target.Y - armLen * 0.72f, 4f, armLen * 1.44f, WarpBright * (0.86f * coreFade));
            BoxWorld(b, target.X, target.Y, 10f, 10f, (reduced ? WarpBright : WarpCore) * (0.96f * coreFade));

            // Expanding stepped shatter diamond ring & radial flying crystal/ember shards
            if (age < 26f)
            {
                float bt = age / 26f;
                float fade = (1f - bt) * k;
                float r = MathHelper.Lerp(12f, 96f, EaseOutCubic(bt));
                int shards = reduced ? 6 : 12;
                for (int i = 0; i < shards; i++)
                {
                    float ang = i * (MathHelper.TwoPi / shards) + 0.18f;
                    float dist = r * (0.78f + 0.34f * Hash01(i * 43 + 7));
                    Vector2 p = target + ang.ToRotationVector2() * dist;
                    float sz = (i % 3 == 0) ? 6f : 4f;
                    BoxWorld(b, p.X, p.Y, sz + 2f, sz + 2f, InkDark * (0.78f * fade));
                    BoxWorld(b, p.X, p.Y, sz, sz,
                        (i % 3 == 0 ? BrassLight : ((i & 1) == 0 ? WarpCore : EmberHot)) * fade);
                }

                // Downward shock fracture lightning snapping from belfry impact straight into the 112px waist!
                if (age < 12f)
                {
                    float snapFade = (1f - age / 12f) * k;
                    Vector2 waist = s.Left - new Vector2(0f, 112f);
                    Vector2 midJag = Vector2.Lerp(target, waist, 0.5f) + new Vector2(10f, 0f);
                    SteppedBarWorld(b, target, midJag, 4f, WarpBright * (0.92f * snapFade), 8);
                    SteppedBarWorld(b, midJag, waist, 4f, BrassLight * (0.92f * snapFade), 8);
                    SteppedBarWorld(b, waist - new Vector2(30f, 0f), waist + new Vector2(30f, -6f), 4f,
                        (reduced ? WarpBright : WarpCore) * (0.95f * snapFade), 10);
                }
            }
        }
    }

    // =========================================================================
    // Layer 4B: Combat Gaze Overhead Convergence & Ground Contact Burst (GazeTick 1..145)
    // Crisp pixel-art accents complementing ChapterEffects.Gaze (zero flat funnel rectangles!)
    // =========================================================================
    private static void DrawCombatGazeWorld(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        float k = tl.Fade;
        bool reduced = BattleEffects.Reduced;
        Vector2 target = s.Focus;
        float groundY = SampleGroundY(s, target.X);

        // 1. Tracking (1..72) & Lock-On (73..120): Overhead converging pixel tendrils & crisp lock reticle
        if (tl.CombatCharge > 0.01f && tl.CombatBeam <= 0.01f)
        {
            float ch = tl.CombatCharge;
            float lk = tl.CombatLock;
            Vector2 overheadNode = target - new Vector2(0f, 185f);
            Color energyCol = lk > 0.05f
                ? Color.Lerp(WarpBright, BrassLight, lk)
                : WarpMid;

            // Converging coarse-pixel energy motes pulling inward toward overheadNode
            int strands = reduced ? 4 : 8;
            for (int i = 0; i < strands; i++)
            {
                float side = (i & 1) == 0 ? 1f : -1f;
                float cyc = (tl.Time * (0.042f + 0.032f * lk) + i / (float)strands) % 1f;
                float rx = MathHelper.Lerp(74f - 28f * lk, 4f, cyc * cyc) * side;
                float ry = MathHelper.Lerp(-82f, 0f, cyc);
                Vector2 p = overheadNode + new Vector2(rx, ry);
                float vis = MathF.Sin(cyc * MathHelper.Pi) * 0.85f * ch * k;
                BoxWorld(b, p.X, p.Y, 4f, 6f, energyCol * vis);
            }

            // Overhead tightening stepped pixel reticle (stays well above player head!)
            if (lk > 0.02f)
            {
                float r = Snap2(MathHelper.Lerp(36f, 10f, lk));
                for (int side = -1; side <= 1; side += 2)
                {
                    RectWorld(b, overheadNode.X + side * r - 2f, overheadNode.Y - 8f, 4f, 16f, energyCol * (0.88f * lk * k));
                    RectWorld(b, overheadNode.X + side * (r - 4f) - 2f, overheadNode.Y - 2f, 8f, 4f, WarpCore * (0.78f * lk * k));
                }
                DrawPixelGlowOctagon(b, overheadNode.X, overheadNode.Y, 10f + 8f * lk, WarpMid, BrassLight, 0.24f * lk * k);
            }
            return;
        }

        // 2. Impact & Fadeout (GazeTick 121..145): Crisp grounded contact shock sparks & pixel dust collar
        //    (ChapterEffects.Gaze already renders the vertical beam column cleanly!)
        if (tl.CombatBeam > 0.01f)
        {
            float bm = tl.CombatBeam;
            float age = Math.Max(0f, tl.CombatBeamAge);
            float impT = MathHelper.Clamp(age / 24f, 0f, 1f);

            // Crisp stepped ground impact flash & rolling pixel dust collar at exact terrain groundY
            DrawPixelGlowOctagon(b, target.X, groundY - 6f, 16f + 14f * bm, WarpMid, BrassLight, 0.34f * bm * k);
            RectWorld(b, target.X - 24f * bm, groundY - 4f, 48f * bm, 4f, (reduced ? WarpBright : WarpCore) * (0.88f * bm * k));
            DrawImpactDustBurst(b, target.X, groundY, impT, 48f, k * 0.85f, includeEmbers: !reduced);
        }
    }

    // =========================================================================
    // Layer 4C / 4D: Act.Descent Wings, Mirror Breach Shatter & Act.Won Rewind FX
    // =========================================================================
    private static void DrawDescentField(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        float v = tl.DescentVortex * tl.Fade;
        Vector2 origin = s.Center - new Vector2(0f, 168f);

        if (TryGetAsset("Wound", out Texture2D wound))
        {
            float pulse = 0.94f + 0.06f * MathF.Sin(tl.Time * 0.07f);
            b.Draw(wound, (origin - Main.screenPosition).Floor(), null,
                Color.Lerp(WarpDeep, BreachCyan, 0.25f) * (0.48f * v), 0f,
                wound.Size() * 0.5f, new Vector2(1.45f * pulse, 1.95f), SpriteEffects.None, 0f);
        }

        // Vast spectral feathered shadow-wing silhouettes behind the gothic skyline
        float wingSpan = MathHelper.Lerp(44f, 156f, v);
        Color wingCol = Color.Lerp(LidDark, new Color(28, 62, 138), 0.55f) * (0.58f * v);
        Color tipCol = Color.Lerp(BreachCyan, BrassLight, 0.35f) * (0.64f * v);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int f = 0; f < 5; f++)
            {
                float frac = f / 4f;
                float flap = MathF.Sin(tl.Time * 0.065f - frac * 0.8f) * 14f;
                Vector2 root = origin + new Vector2(side * 16f, -12f + f * 12f);
                Vector2 tip = origin + new Vector2(side * (wingSpan * (1f - frac * 0.22f)), -44f + f * 22f + flap);
                SteppedBarWorld(b, root, tip, 8f - f, wingCol, 10);
                BoxWorld(b, tip.X, tip.Y, 6f, 6f, tipCol);
            }
        }
    }

    private static void DrawBreachField(SpriteBatch b, ChapterScene s, in VigilTimeline tl, Vector2 bridgeHitPos)
    {
        float br = tl.BreachFlinch * tl.Fade;
        Vector2 burstCenter = s.Focus;
        if ((uint)s.BossIndex < Main.maxNPCs && Main.npc[s.BossIndex].active)
            burstCenter = Main.npc[s.BossIndex].Center;

        int shards = BattleEffects.Reduced ? 5 : 10;
        for (int i = 0; i < shards; i++)
        {
            float ang = i * (MathHelper.TwoPi / shards) + tl.Time * 0.03f;
            float r = MathHelper.Lerp(32f, 118f, 1f - br) + (i % 3) * 14f;
            Vector2 p = burstCenter + ang.ToRotationVector2() * r;
            BoxWorld(b, p.X, p.Y, 8f, 8f, InkDark * (0.72f * br));
            BoxWorld(b, p.X, p.Y, 4f, 4f, ((i & 1) == 0 ? BreachCyan : BreachGold) * (0.94f * br));
        }

        // Cyan-gold resonance sparks lifting off the cracked bronze bell on the bridge
        for (int i = 0; i < 4; i++)
        {
            float cyc = (tl.Time * 0.05f + i * 0.25f) % 1f;
            float x = bridgeHitPos.X + (i - 1.5f) * 16f;
            float y = bridgeHitPos.Y - 12f - cyc * 46f;
            BoxWorld(b, x, y, 4f, 4f, BreachCyan * (MathF.Sin(cyc * MathHelper.Pi) * 0.85f * br));
        }
    }

    private static void DrawRewindField(SpriteBatch b, ChapterScene s, in VigilTimeline tl, Vector2 bridgeHitPos)
    {
        // Golden-cyan chronal restoration ribbons rising around repairing bell tower, bridge & forge during Act.Won
        float r = tl.Rewind * tl.Fade;
        Vector2 towerWaist = s.Left - new Vector2(0f, 112f);
        Vector2 forgeEave = s.Right - new Vector2(30f, 78f);

        for (int site = 0; site < 3; site++)
        {
            Vector2 anchor = site == 0 ? towerWaist : (site == 1 ? bridgeHitPos : forgeEave);
            int ribbons = BattleEffects.Reduced ? 3 : (site == 2 ? 3 : 5);
            for (int i = 0; i < ribbons; i++)
            {
                float frac = ribbons > 1 ? (i / (float)(ribbons - 1)) * 2f - 1f : 0f;
                float rise = ((tl.Time * 2.4f + i * 29f + site * 17f) % 86f) / 86f;
                float a = MathF.Sin(rise * MathHelper.Pi) * r;
                if (a <= 0.04f) continue;
                float x = anchor.X + frac * 42f + MathF.Sin(rise * 6f + i) * 6f;
                float y = anchor.Y + 20f - rise * 92f;
                Color c = (i % 2 == 0) ? BreachGold : BreachCyan;
                RectWorld(b, x - 2f, y, 4f, 12f, AdditiveColor(c, 0.30f * a));
                RectWorld(b, x - 1f, y + 2f, 2f, 8f, c * (0.88f * a));
            }
        }
    }
}
