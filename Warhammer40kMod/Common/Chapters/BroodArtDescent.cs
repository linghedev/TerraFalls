using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class BroodArt
{
    // =========================================================================
    // Act.Descent (360 Frames): Colossal HiveTyrant Ground-Shattering Emergence
    //   Reuses the project's authentic HiveTyrant sprite sheet (10 frames,
    //   202x168 each) clipped cleanly at the jagged earth seam so there are
    //   ZERO opaque boxes obscuring the player and 100% visual continuity with
    //   the live Act.Duel Boss (spawned at s.Center - (0, 139), scale 1.5f).
    //
    //   Timeline:
    //     0..95    : Jagged seismic fault fractures, earth upheaval & bio-vents
    //     95..215  : HiveTyrant claws & upper body haul progressively out of the
    //                torn fissure (by Tick 180, >55% of wings, horned skull,
    //                carapace & torso are unmistakably erupted above ground!)
    //     216      : CLIMAX DETONATION — ballistic stone/mud slabs, radial ground
    //                shockwave collar, maw sonic roar rings, whipping chasm
    //                tendrils, and HiveTyrant vaults clear in roaring strike!
    //     275..359 : HiveTyrant transitions to wingbeat hover (frames 1..6) and
    //                settles onto exact Duel spawn pose (spriteBottom = gy - 44,
    //                center ≈ gy - 139, scale = 1.5f) for seamless handoff!
    // =========================================================================

    private static int _cachedHiveTyrantType = -1;

    private static bool TryGetHiveTyrantTexture(out Texture2D tex)
    {
        tex = null;
        if (_cachedHiveTyrantType <= 0)
            _cachedHiveTyrantType = ModContent.NPCType<HiveTyrant>();
        if ((uint)_cachedHiveTyrantType >= TextureAssets.Npc.Length)
            return false;

        var asset = TextureAssets.Npc[_cachedHiveTyrantType];
        if (asset == null)
            return false;
        if (!asset.IsLoaded)
            Main.instance.LoadNPC(_cachedHiveTyrantType);

        tex = asset.Value;
        return tex != null && !tex.IsDisposed && tex.Height >= 100;
    }

    private static void DrawDescentEmergence(
        SpriteBatch b, in ChapterScene s, float fade, bool reduced, float flash)
    {
        int tick = s.Tick;
        if (tick < 0 || tick > 365) return;

        Vector2 center = s.Center;
        float screenX = center.X - Main.screenPosition.X;
        if (screenX < -420f || screenX > Main.screenWidth + 420f)
            return;

        float cx = Snap2(center.X);
        float gy = Snap2(center.Y);

        Color groundLight = SampleTint(center - new Vector2(0f, 12f), 0.48f, Color.Transparent, 0f);
        Color eDark = ApplyTint(EarthDark, groundLight);
        Color eMid = ApplyTint(EarthMid, groundLight);
        Color eLight = ApplyTint(EarthLight, groundLight);

        // ---------------------------------------------------------------------
        // Stage 1: Jagged Organic Ground Fracture & Subterranean Back-Glow (0..360)
        //   Low-profile organic crater lips & jagged stress cracks (NEVER a flat
        //   opaque box!) so player feet/body remain crisp even right at s.Center.
        // ---------------------------------------------------------------------
        float crackExpand = tick < 216
            ? Smooth(Clamp01(tick / 190f))
            : 1f;
        float pitHalfW = SnapEven(MathHelper.Lerp(22f, 114f, crackExpand));
        float tremor = tick < 238
            ? MathF.Sin(tick * 1.40f) * (reduced ? 1.5f : 3.5f)
              * (tick < 216 ? (0.30f + 0.70f * crackExpand) : Clamp01((238f - tick) / 22f))
            : 0f;

        float glowIntensity = tick < 216
            ? 0.35f + 0.65f * MathF.Pow(crackExpand, 1.35f)
            : MathHelper.Lerp(1f, 0.32f, Smooth(Clamp01((tick - 216f) / 135f)));
        float pulse = 0.78f + 0.22f * MathF.Sin(tick * 0.25f);

        // Subterranean pressurized crimson/magenta rim backlight rising behind the fissure
        if (tick >= 70)
        {
            float backGlowT = tick < 216
                ? Smooth(Clamp01((tick - 70f) / 146f))
                : 1f - Smooth(Clamp01((tick - 216f) / 110f));
            if (backGlowT > 0.03f)
            {
                float plumeW = SnapEven(MathHelper.Lerp(54f, 154f, backGlowT));
                float plumeH = SnapEven(MathHelper.Lerp(18f, 52f, backGlowT));
                float pa = fade * backGlowT * (0.28f + 0.14f * pulse) * flash;
                RectWorld(b, cx - plumeW * 0.5f, gy - plumeH, plumeW, plumeH, FleshMid * (pa * 0.75f));
                RectWorld(b, cx - plumeW * 0.30f, gy - plumeH * 0.65f, SnapEven(plumeW * 0.60f), MathF.Max(4f, plumeH * 0.65f),
                    BioPulse * pa);
            }
        }

        // Rear fissure abyssal throat (narrow jagged trough right at the tile surface gy)
        float chasmDepth = SnapEven(MathHelper.Lerp(6f, 14f, crackExpand));
        RectWorld(b, cx - pitHalfW - 2f, gy - 4f, pitHalfW * 2f + 4f, chasmDepth + 4f, Ink * (fade * 0.92f));
        RectWorld(b, cx - pitHalfW, gy - 2f, pitHalfW * 2f, chasmDepth, HiveAbyss * fade);
        float glowW = SnapEven(pitHalfW * 1.44f);
        RectWorld(b, cx - glowW * 0.5f, gy, glowW, MathF.Max(4f, chasmDepth * 0.45f),
            FleshMid * (fade * glowIntensity * 0.88f));
        RectWorld(b, cx - glowW * 0.30f, gy, SnapEven(glowW * 0.60f), 4f,
            BioPulse * (fade * glowIntensity * pulse * flash));

        // Branching seismic fault cracks racing outward ±185px along uneven terrain
        for (int i = 0; i < 6; i++)
        {
            int side = i < 3 ? -1 : 1;
            int idx = i % 3;
            float reach = pitHalfW + (18f + idx * 26f) * crackExpand;
            float rx = cx + side * reach;
            float ry = SurfaceY(in s, rx);
            float segLen = 16f - idx * 2f;
            RectWorld(b, rx - segLen * 0.5f, ry - 2f, segLen, 4f, Ink * (fade * 0.88f));
            if (glowIntensity > 0.40f)
                RectWorld(b, rx - segLen * 0.3f, ry, MathF.Max(4f, segLen * 0.6f), 2f, SporeHot * (fade * glowIntensity * 0.65f * flash));
        }

        // Pre-burst rising pressurized bio-vapor & hopping tremor pebbles (ticks 18..215)
        if (tick >= 18 && tick < 216)
        {
            int pebbles = reduced ? 5 : 10;
            float build = Clamp01((tick - 18f) / 198f);
            for (int i = 0; i < pebbles; i++)
            {
                float cyc = Frac(tick * (0.045f + (i % 3) * 0.014f) + i * 0.17f);
                float px = cx + HashSigned(i * 67 + 13) * (pitHalfW * 0.95f);
                float hop = MathF.Sin(cyc * MathHelper.Pi) * (16f + 54f * build);
                float sz = i % 3 == 0 ? 6f : 4f;
                BoxWorld(b, px, gy - 6f - hop, sz + 4f, sz + 4f, Ink * (fade * 0.85f));
                BoxWorld(b, px, gy - 6f - hop, sz, sz, (i % 2 == 0 ? eMid : eLight) * fade);
            }

            if (tick >= 75)
            {
                float ventT = Clamp01((tick - 75f) / 140f);
                int jets = reduced ? 2 : 4;
                for (int i = 0; i < jets; i++)
                {
                    float cyc = Frac(tick * 0.042f + i * 0.25f);
                    float jx = cx + (i - (jets - 1) * 0.5f) * 48f;
                    float jh = SnapEven(24f + 72f * ventT * cyc);
                    float ja = MathF.Sin(cyc * MathHelper.Pi) * ventT * fade * 0.46f * flash;
                    RectWorld(b, jx - 4f, gy - jh, 8f, jh, SporeHot * ja);
                    RectWorld(b, jx - 2f, gy - jh, 4f, jh * 0.65f, BioPulse * ja);
                }
            }
        }

        // ---------------------------------------------------------------------
        // Stage 2: Authentic HiveTyrant Sprite Sheet Emergence (Ticks 95..360)
        //   - Clipped strictly along the ground seam (gy + 2f) via sourceRect!
        //   - Tick 180..215: >55..72% of the real HiveTyrant (wings, horned skull,
        //     blazing eyes, purple carapace, ribcage) is clearly out of the earth!
        //   - Tick 216..275: Vaults explosively out of the pit roaring (Frames 8->9)
        //   - Tick 275..359: Beats wings (Frames 1..6) and eases onto EXACT
        //     Duel initial position (spriteBottom = gy - 44, center ≈ gy - 139,
        //     scale = 1.5f) for seamless zero-pop handoff!
        // ---------------------------------------------------------------------
        bool bossLive = (uint)s.BossIndex < Main.maxNPCs && Main.npc[s.BossIndex] is { active: true };
        if (tick >= 95 && !bossLive)
        {
            DrawEmergingHiveTyrant(b, in s, cx, gy, tick, tremor, fade, reduced, flash);
        }

        // ---------------------------------------------------------------------
        // Stage 3: Foreground Jagged Crater Earth Lips, Dripping Roots & Claws
        //   Drawn OVER the clipped bottom seam of the HiveTyrant so the beast
        //   looks physically embedded inside torn earth (never a flat cut!).
        // ---------------------------------------------------------------------
        float bankH = SnapEven(MathHelper.Lerp(6f, 20f, crackExpand));
        for (int side = -1; side <= 1; side += 2)
        {
            float bx = cx + side * (pitHalfW + 6f) + tremor;
            float bw = SnapEven(42f + crackExpand * 26f);
            SlopedPlinthWorld(b, bx, gy + 4f, bw, SnapEven(bw * 0.46f), bankH, eDark, eMid, eLight, fade);

            // Secondary jagged foreground dirt chunks right along the crater lip
            float lipX = cx + side * (pitHalfW * 0.52f) + tremor * 0.6f;
            float lipH = SnapEven(MathHelper.Lerp(4f, 12f, crackExpand));
            SlopedPlinthWorld(b, lipX, gy + 4f, 28f, 14f, lipH, eDark, eMid, eLight, fade * 0.94f);
        }

        // Low central torn dirt ridge right along gy (only 8..10px tall, hides ground clip edge cleanly!)
        if (tick >= 95 && tick < 245)
        {
            float ridgeA = fade * (tick < 220 ? 1f : 1f - Smooth(Clamp01((tick - 220f) / 25f)));
            for (int k = -2; k <= 2; k++)
            {
                float rx = cx + k * 24f + HashSigned(k * 37 + 11) * 4f + tremor * 0.5f;
                float rh = SnapEven(6f + (Math.Abs(k) == 1 ? 4f : 2f));
                SlopedPlinthWorld(b, rx, gy + 4f, 22f, 10f, rh, eDark, eMid, eLight, ridgeA * 0.92f);
            }
        }

        // Gripping crater-edge bone talon tips hauling the Tyrant up (Ticks 108..224)
        // Compact, grounded on the crater rim so they frame the real HiveTyrant instead of replacing it!
        if (tick >= 108 && tick <= 230)
        {
            float grip = tick < 165
                ? Smooth(Clamp01((tick - 108f) / 57f))
                : (tick <= 215 ? 1f : 1f - Smooth(Clamp01((tick - 215f) / 15f)));
            float spread = tick < 216
                ? MathHelper.Lerp(62f, 86f, Smooth(Clamp01((tick - 120f) / 96f)))
                : MathHelper.Lerp(86f, 114f, Smooth(Clamp01((tick - 216f) / 14f)));

            for (int side = -1; side <= 1; side += 2)
                DrawCraterGripTalon(b, cx + side * spread, gy + 2f, side, grip, fade);
        }

        // ---------------------------------------------------------------------
        // Stage 4: Frame 216 CLIMAX DETONATION — Radial Shockwave, Whipping
        //          Chasm Tendrils, Ballistic Rock Slabs & Mud Spray
        // ---------------------------------------------------------------------
        if (tick >= 216)
        {
            int burstAge = tick - 216;

            // 4a. Fast expanding radial ground shockwave collar & dust wall plumes (ticks 216..252)
            if (burstAge <= 36)
            {
                float st = burstAge / 36f;
                float ease = 1f - MathF.Pow(1f - st, 2.4f);
                float ringHalf = SnapEven(MathHelper.Lerp(54f, 290f, ease));
                float ringH = SnapEven(MathHelper.Lerp(18f, 4f, st));
                float ringA = (1f - st) * fade * flash;

                RectWorld(b, cx - ringHalf, gy - ringH - 2f, ringHalf * 2f, ringH + 4f, Ink * (ringA * 0.62f));
                RectWorld(b, cx - ringHalf, gy - ringH, ringHalf * 2f, ringH, SporeHot * (ringA * 0.80f));
                RectWorld(b, cx - ringHalf * 0.78f, gy - MathF.Max(4f, ringH * 0.52f),
                    SnapEven(ringHalf * 1.56f), MathF.Max(2f, ringH * 0.45f), BioPulse * ringA);

                // Expanding twin dust-wave crests rolling left & right across the battlefield
                for (int side = -1; side <= 1; side += 2)
                {
                    float tipX = cx + side * ringHalf;
                    float tipY = SurfaceY(in s, tipX);
                    float crestH = SnapEven(28f * (1f - st * 0.45f));
                    BoxWorld(b, tipX, tipY - crestH * 0.5f, 18f, crestH + 4f, Ink * (ringA * 0.70f));
                    BoxWorld(b, tipX, tipY - crestH * 0.5f, 14f, crestH, eLight * (ringA * 0.85f));
                    BoxWorld(b, tipX - side * 4f, tipY - crestH * 0.65f, 8f, MathF.Max(4f, crestH * 0.5f), BoneBright * (ringA * 0.75f));
                }
            }

            // 4b. Concentric Bio-Sonic Roar Shockwave Rings radiating from the HiveTyrant's chest/maw (ticks 218..274)
            if (burstAge >= 2 && burstAge <= 58 && !reduced)
            {
                Vector2 roarOrigin = new(cx, gy - 154f);
                for (int r = 0; r < 2; r++)
                {
                    float cyc = (burstAge - 2f - r * 14f) / 38f;
                    if (cyc <= 0f || cyc >= 1f) continue;
                    float rad = MathHelper.Lerp(36f, 210f, 1f - (1f - cyc) * (1f - cyc));
                    float ra = MathF.Sin(cyc * MathHelper.Pi) * fade * 0.68f * flash;

                    // Stepped shockwave arc brackets left & right (crisp 2x2 pixel style, never obscures Tyrant face!)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 a0 = roarOrigin + new Vector2(side * rad * 0.86f, -rad * 0.48f);
                        Vector2 a1 = roarOrigin + new Vector2(side * rad, -rad * 0.16f);
                        Vector2 a2 = roarOrigin + new Vector2(side * rad, rad * 0.16f);
                        Vector2 a3 = roarOrigin + new Vector2(side * rad * 0.86f, rad * 0.48f);
                        SteppedBarWorld(b, a0, a1, 4f, BioPulse * ra, 6);
                        SteppedBarWorld(b, a1, a2, 4f, BioCore * (ra * 0.90f), 5);
                        SteppedBarWorld(b, a2, a3, 4f, BioPulse * ra, 6);
                    }
                }
            }

            // 4c. Whipping Subterranean Chitin Tendrils tearing loose around the chasm rim (ticks 216..314)
            if (burstAge <= 98)
            {
                float tLife = burstAge < 14
                    ? Smooth(burstAge / 14f)
                    : 1f - Smooth(Clamp01((burstAge - 42f) / 56f));
                if (tLife > 0.03f)
                {
                    int pairs = reduced ? 2 : 3;
                    for (int p = 0; p < pairs; p++)
                    {
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float baseOff = side * (64f + p * 26f);
                            float whipH = (68f + p * 16f) * tLife;
                            float whipOut = side * (38f + p * 22f) * tLife + MathF.Sin(tick * 0.15f + p * 1.5f) * 8f;
                            Vector2 p0 = new(cx + baseOff, gy - 2f);
                            Vector2 p1 = new(cx + baseOff + whipOut * 0.55f, gy - whipH * 0.55f);
                            Vector2 p2 = new(cx + baseOff + whipOut, gy - whipH);

                            SteppedBarWorld(b, p0, p1, 10f, Ink * (fade * tLife), 6);
                            SteppedBarWorld(b, p1, p2, 6f, Ink * (fade * tLife), 5);
                            SteppedBarWorld(b, p0, p1, 6f, ChitinMid * (fade * tLife), 6);
                            SteppedBarWorld(b, p1, p2, 2f, BioPulse * (fade * tLife * flash), 5);
                        }
                    }
                }
            }

            // 4d. Ballistic Coarse-Pixel Stone Slabs, Mud Clods & Chitin Shards (ticks 216..344)
            if (burstAge <= 128)
            {
                int slabCount = reduced ? 12 : 24;
                float dt = burstAge / 60f;
                for (int i = 0; i < slabCount; i++)
                {
                    float dirSpread = HashSigned(i * 97 + 23);
                    // Bias slightly outward so rocks frame the HiveTyrant instead of piling in the exact center
                    if (MathF.Abs(dirSpread) < 0.18f)
                        dirSpread = dirSpread < 0f ? -0.22f : 0.22f;

                    float vx = dirSpread * (105f + Hash01(i * 43 + 5) * 165f);
                    float vy = -(195f + Hash01(i * 71 + 11) * 210f);
                    float gravity = 410f;

                    float px = cx + vx * dt;
                    float groundAtX = SurfaceY(in s, px);
                    float py = gy - 10f + vy * dt + 0.5f * gravity * dt * dt;

                    if (py > groundAtX - 2f)
                    {
                        float tLand = (-vy + MathF.Sqrt(vy * vy + 2f * gravity * 8f)) / gravity;
                        float after = MathF.Max(0f, dt - tLand);
                        float bounceH = MathF.Max(0f, 36f * after - 195f * after * after);
                        px = cx + vx * (tLand + MathF.Min(after, 0.24f) * 0.45f);
                        py = groundAtX - 2f - bounceH;
                    }

                    float slabFade = fade * (1f - Smooth(Clamp01((burstAge - 88f) / 40f)));
                    if (slabFade <= 0.02f) continue;

                    float sw = i % 4 == 0 ? 14f : (i % 2 == 0 ? 10f : 6f);
                    float sh = i % 4 == 0 ? 10f : (i % 2 == 0 ? 8f : 6f);
                    Color bodyCol = i % 5 == 0 ? ChitinMid : eDark;
                    Color topCol = i % 5 == 0 ? BoneMid : (i % 3 == 0 ? eLight : eMid);
                    BoxWorld(b, px, py, sw + 4f, sh + 4f, Ink * (slabFade * 0.90f));
                    BoxWorld(b, px, py, sw, sh, bodyCol * slabFade);
                    BoxWorld(b, px - 2f, py - 2f, MathF.Max(2f, sw - 4f), MathF.Max(2f, sh - 4f), topCol * slabFade);
                }
            }
        }
    }

    // Renders the project's authentic HiveTyrant sprite emerging smoothly from the ground fissure
    // and seamlessly reaching the exact Act.Duel spawn geometry (scale 1.5f, bottom at gy - 44).
    private static void DrawEmergingHiveTyrant(
        SpriteBatch b, in ChapterScene s, float cx, float gy, int tick, float tremor,
        float fade, bool reduced, float flash)
    {
        if (!TryGetHiveTyrantTexture(out Texture2D tex))
            return;

        const int frameCount = 10;
        int frameW = tex.Width;
        int frameH = tex.Height / frameCount;
        if (frameW <= 0 || frameH <= 0)
            return;

        // Match Commander.cs facing convention so the handoff at Tick 360 has ZERO horizontal flip pop!
        int facing = (Main.LocalPlayer is { active: true } lp && lp.Center.X >= cx) ? 1 : -1;
        SpriteEffects flip = facing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        // Exact Duel start target (from ChapterWorld.Summon + ChapterBoss.PreAI):
        //   npc.Center = (s.Center.X, gy - 139f), npc.scale = 1.5f, spriteBottom = gy - 44f
        const float targetScale = 1.5f;
        const float targetBottomOffset = -44f; // relative to gy

        float scale;
        float bottomOffset; // sprite bottom relative to gy (+ = below ground, - = hovering above ground)
        int frameIndex;
        float swayX = 0f;
        float shadowTint = 0f; // darkens slightly while deep in subterranean shadow, brightens as it clears earth

        if (tick < 198)
        {
            // Ticks 95..197: Progressive muscular haul out of the earth!
            // At Tick 180: u ≈ 0.83 -> bottomOffset ≈ +82px, worldTopY ≈ gy - 160px -> >65% of full body clearly visible!
            float u = Smooth(Clamp01((tick - 95f) / 103f));
            scale = MathHelper.Lerp(1.32f, 1.46f, u);
            bottomOffset = MathHelper.Lerp(186f, 64f, u);
            shadowTint = (1f - u) * 0.42f;
            swayX = tremor * 0.65f + MathF.Sin(tick * 0.14f) * (1f - u * 0.5f) * 3f;
            // Coiled straining frames while prying out of the chasm
            frameIndex = tick < 145 ? 7 : ((tick / 14) % 2 == 0 ? 5 : 7);
        }
        else if (tick < 216)
        {
            // Ticks 198..215: Coiled spring-loaded anticipation crouch right before the 216 detonation!
            float u = Smooth(Clamp01((tick - 198f) / 18f));
            scale = MathHelper.Lerp(1.46f, 1.49f, u);
            bottomOffset = MathHelper.Lerp(64f, 76f, u); // coils down 12px before explosive upward vault!
            swayX = tremor * 0.85f;
            frameIndex = 7; // Hunched Warning telegraph pose
        }
        else if (tick < 246)
        {
            // Ticks 216..245: EXPLOSIVE VAULT CLEAR OF THE EARTH & ROARING STRIKE!
            float u = Clamp01((tick - 216f) / 30f);
            float launchEase = 1f - MathF.Pow(1f - u, 2.8f);
            float punch = MathF.Sin(u * MathHelper.Pi);
            scale = MathHelper.Lerp(1.49f, targetScale, launchEase) + punch * 0.08f;
            bottomOffset = MathHelper.Lerp(76f, -62f, launchEase); // vaults past -44 to roaring apex -62!
            swayX = tremor * 0.4f;
            frameIndex = tick < 235 ? 8 : 9; // Frame 8 (lunge strike roar) -> Frame 9 (rearing wings high)
        }
        else if (tick < 284)
        {
            // Ticks 246..283: Towering apex roar crest before settling into combat hover
            float u = Smooth(Clamp01((tick - 246f) / 38f));
            scale = targetScale + (1f - u) * 0.03f;
            bottomOffset = MathHelper.Lerp(-62f, -52f, u) + MathF.Sin(tick * 0.16f) * 3f * (1f - u);
            frameIndex = tick < 272 ? 9 : 2;
        }
        else
        {
            // Ticks 284..360: Combat wingbeat hover settling seamlessly onto exact Duel spawn pose!
            float u = Smooth(Clamp01((tick - 284f) / 68f));
            float damp = 1f - Smooth(Clamp01((tick - 325f) / 32f));
            scale = targetScale;
            bottomOffset = MathHelper.Lerp(-52f, targetBottomOffset, u) + MathF.Sin(tick * 0.14f) * 4f * damp;
            // Wingbeat loop matching Commander.FindFrame (frames 1..6)
            frameIndex = 1 + ((tick - 284) / 7) % 6;
        }

        float worldBottomY = gy + bottomOffset;
        float worldTopY = worldBottomY - frameH * scale;
        float clipLineY = gy + 2f; // Hidden behind the jagged foreground crater dirt ridge!

        float visibleWorldH = MathF.Min(frameH * scale, clipLineY - worldTopY);
        if (visibleWorldH <= 2f)
            return;

        int srcH = Math.Clamp((int)MathF.Ceiling(visibleWorldH / scale), 1, frameH);
        Rectangle src = new(0, frameIndex * frameH, frameW, srcH);

        // Match Commander.DrawEffects lighting lift (+34% toward white so Boss reads vividly day & night!)
        Vector2 sampleAt = new(cx, MathF.Min(gy - 32f, worldTopY + visibleWorldH * 0.5f));
        Color baseLit = SampleTint(sampleAt, 0.36f, HiveAbyss, shadowTint);
        Color drawTint = baseLit * fade;
        Vector2 drawPos = new Vector2(Snap2(cx + swayX), Snap2(worldTopY)) - Main.screenPosition;
        Vector2 origin = new(frameW * 0.5f, 0f);

        // Dramatic bio-crimson rim silhouette echo during the 216 burst & roar (adds massive depth/impact!)
        if (!reduced && tick >= 216 && tick <= 258)
        {
            float echoT = 1f - Smooth(Clamp01((tick - 216f) / 42f));
            float echoA = echoT * 0.34f * fade * flash;
            Color echoCol = new Color(BioPulse.R, BioPulse.G, BioPulse.B, 0) * echoA;
            float spread = 4f + (1f - echoT) * 10f;
            b.Draw(tex, drawPos + new Vector2(-spread, -2f), src, echoCol, 0f, origin, scale * (1f + (1f - echoT) * 0.04f), flip, 0f);
            b.Draw(tex, drawPos + new Vector2(spread, -2f), src, echoCol, 0f, origin, scale * (1f + (1f - echoT) * 0.04f), flip, 0f);
        }

        // Subtle warm subterranean under-glow tint during pre-burst crawl
        if (tick < 224)
        {
            float underHeat = tick < 216
                ? Clamp01((tick - 110f) / 106f) * 0.16f
                : (1f - (tick - 216f) / 8f) * 0.22f;
            drawTint = Color.Lerp(baseLit, Color.Lerp(Color.White, BioPulse, 0.45f), underHeat * flash) * fade;
        }

        // Main authentic HiveTyrant sprite!
        b.Draw(tex, drawPos, src, drawTint, 0f, origin, scale, flip, 0f);

        // Dripping earth clods & severed mycelial strands falling off the rising carapace (ticks 140..255)
        if (!reduced && tick >= 140 && tick <= 258)
        {
            float dripA = fade * (tick < 230 ? 0.88f : 1f - Clamp01((tick - 230f) / 28f));
            for (int i = 0; i < 6; i++)
            {
                float cyc = Frac(tick * 0.045f + i * 0.19f);
                float dx = HashSigned(i * 43 + 7) * 76f;
                float startY = MathF.Max(worldTopY + 56f, gy - 84f + HashSigned(i * 29) * 28f);
                float py = startY + cyc * cyc * 72f;
                if (py >= gy || py < worldTopY + 34f) continue;

                BoxWorld(b, cx + dx, py, 6f, 6f, Ink * (dripA * (1f - cyc) * 0.85f));
                BoxWorld(b, cx + dx, py, 4f, 4f, (i % 3 == 0 ? SporeHot : EarthLight) * (dripA * (1f - cyc)));
            }
        }
    }

    // Compact articulated bone-and-chitin claw gripping the jagged crater lip as the Tyrant hauls up
    private static void DrawCraterGripTalon(
        SpriteBatch b, float rootX, float rootY, int side, float grip, float fade)
    {
        if (grip <= 0.04f) return;
        float h = 42f * grip;
        Vector2 p0 = new(rootX - side * 8f, rootY);
        Vector2 knuckle = new(rootX + side * (12f * grip), rootY - h * 0.85f);
        Vector2 tip = new(rootX + side * (22f * grip), rootY - h * 0.25f);

        SteppedBarWorld(b, p0, knuckle, 12f, Ink * fade, 5);
        SteppedBarWorld(b, knuckle, tip, 10f, Ink * fade, 5);
        SteppedBarWorld(b, p0, knuckle, 6f, ChitinMid * fade, 5);
        SteppedBarWorld(b, knuckle, tip, 6f, BoneMid * fade, 5);
        SteppedBarWorld(b, knuckle, tip, 2f, BoneBright * fade, 5);
        BoxWorld(b, tip.X, tip.Y, 4f, 4f, BoneSpec * fade);
    }

    // Low-profile jagged emergence crater scar kept under s.Center during Duel (heals cleanly in Won)
    private static void DrawDescentAftermathScar(SpriteBatch b, in ChapterScene s, float fade)
    {
        float screenX = s.Center.X - Main.screenPosition.X;
        if (screenX < -220f || screenX > Main.screenWidth + 220f)
            return;

        float scarFade = s.Phase == Act.Won
            ? fade * (1f - Smooth(Clamp01(s.Tick / 200f)))
            : fade;
        if (scarFade <= 0.03f) return;

        float cx = Snap2(s.Center.X);
        float gy = Snap2(s.Center.Y);
        float pulse = s.Phase == Act.Won ? 0f : (0.55f + 0.45f * MathF.Sin(s.Age * 0.07f));
        Color light = SampleTint(s.Center, 0.46f, Color.Transparent, 0f);
        Color eDark = ApplyTint(EarthDark, light);
        Color eMid = ApplyTint(EarthMid, light);
        Color eLight = ApplyTint(EarthLight, light);

        // Low-profile fractured chasm lip (only 8px tall so boss & player feet remain 100% crisp)
        RectWorld(b, cx - 92f, gy - 4f, 184f, 10f, Ink * (scarFade * 0.78f));
        RectWorld(b, cx - 84f, gy - 2f, 168f, 6f, HiveAbyss * (scarFade * 0.76f));
        if (pulse > 0.05f)
        {
            RectWorld(b, cx - 48f, gy, 96f, 2f, FleshMid * (scarFade * 0.62f * pulse));
            RectWorld(b, cx - 24f, gy, 48f, 2f, SporeHot * (scarFade * 0.48f * pulse * BattleEffects.Flash));
        }

        // Sloped settled earth rubble banks framing the crater edges
        for (int side = -1; side <= 1; side += 2)
        {
            float rx = cx + side * 90f;
            SlopedPlinthWorld(b, rx, gy + 2f, 28f, 12f, 10f, eDark, eMid, eLight, scarFade * 0.88f);
        }
    }
}
