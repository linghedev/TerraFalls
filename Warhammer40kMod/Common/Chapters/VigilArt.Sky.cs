using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

internal static partial class VigilArt
{
    private readonly struct SkyEyeFrame
    {
        public readonly Vector2 Center;
        public readonly Vector2 PupilCenter;
        public readonly float HalfW;
        public readonly float MaxHalfH;
        public readonly float OpenHalfH;
        public readonly float IrisR;
        public readonly float Step;

        public SkyEyeFrame(
            Vector2 center, Vector2 pupilCenter, float halfW,
            float maxHalfH, float openHalfH, float irisR, float step)
        {
            Center = center;
            PupilCenter = pupilCenter;
            HalfW = halfW;
            MaxHalfH = maxHalfH;
            OpenHalfH = openHalfH;
            IrisR = irisR;
            Step = step;
        }
    }

    private static void DrawSkyCore(SpriteBatch b, ChapterScene s, in VigilTimeline tl)
    {
        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        float step = h >= 1350 ? 4f : 2f;
        SkyEyeFrame eye = ComputeEyeFrame(s, in tl, w, h, step);

        // 1. Midnight sky gradient veil & quiet upper stars (leaves ground band crisp)
        DrawSkyVeilAndStars(b, in tl, w, h, step, in eye);

        // 2. Parting storm clouds, cosmic rift backdrop & faint far Citadels
        DrawPartingCloudsAndRiftBackdrop(b, s, in tl, w, h, in eye);

        DrawWildfireSky(b, s, in tl, w, h);
        DrawCrown(b, in tl, in eye);

        // 3. Peaceful crescent moon -> vertical slit cut -> transitions into eye catchlight
        DrawCrescentMoonAndSlit(b, in tl, in eye);

        // 4. Giant organic warp-rift eye (sclera, layered iris, stardust, constricting pupil, eyelids)
        if (tl.EyeOpen > 0.01f || tl.SlitCut > 0.05f)
            DrawGiantWarpEye(b, s, in tl, in eye);

        // 5. Sky-space gaze convergence & firing throat linked smoothly toward projected s.Focus
        DrawSkyGazeLink(b, s, in tl, in eye);

        // 6. Act.Descent upper rift cascade & Act.Won golden chronal sealing
        if (tl.DescentVortex > 0.02f)
            DrawSkyDescentCascade(b, s, in tl, in eye);
        if (tl.Rewind > 0.02f)
            DrawSkyRewindSeal(b, in tl, in eye);
    }

    private static SkyEyeFrame ComputeEyeFrame(ChapterScene s, in VigilTimeline tl, int w, int h, float step)
    {
        // The opening advances out of the horizon before the first lock.
        float approach = SmoothStep(0f, 1f, tl.EyeOpen);
        float halfW = Math.Min(w * (.19f + .18f * approach), h * .69f);
        float maxHalfH = Math.Min(halfW * .36f, h * .204f);

        // Subtle horizontal parallax anchored around s.Center so the sky feels colossal & grounded.
        float camOffset = (Main.screenPosition.X + w * 0.5f) - s.Center.X;
        float parallaxX = MathHelper.Clamp(-camOffset * 0.024f, -w * 0.055f, w * 0.055f);

        // Center slightly right-of-center & safely below top HUD (~78px at 720p) and above ground/player band.
        float cx = w * 0.512f + parallaxX;
        float minCy = Math.Max(78f, h * 0.105f) + maxHalfH;
        float maxCy = h * 0.335f;
        float cy = MathHelper.Clamp(h * 0.262f, minCy, Math.Max(minCy, maxCy));
        Vector2 center = new(SnapGrid(cx, step), SnapGrid(cy, step));

        // Organic breathing & mirror-breach flinch
        float breath = MathF.Sin(tl.Time * 0.038f) * 0.032f * tl.EyeOpen;
        float lidOpen = MathHelper.Clamp(tl.EyeOpen + breath - tl.BreachFlinch * 0.24f, 0f, 1.04f);
        // Hover at a hairline aperture, then snap open in a few simulation ticks.
        if (s.Phase == Act.Omen && !BattleEffects.Reduced) {
            float snap=SmoothStep(191,201,s.Tick);
            lidOpen=MathHelper.Lerp(.20f*lidOpen,lidOpen,snap)+.21f*snap*(1-SmoothStep(201,222,s.Tick));
        }
        float openHalfH = maxHalfH * lidOpen;
        float irisR = MathHelper.Clamp(maxHalfH * 1.05f, 44f, halfW * 0.42f);

        // Project s.Focus into sky screen coordinates so the pupil visibly tracks player / bell tower / target
        Vector2 focusSky = ProjectWorldToSky(s.GazeTick >= 121 && s.Breach > 0 ? ChapterWorld.World.BrokenAt : s.Focus);
        Vector2 toFocus = focusSky - center;
        float dist = toFocus.Length();
        Vector2 dir = dist > 1f ? toFocus / dist : Vector2.UnitY;

        float reach = MathHelper.Clamp(dist / Math.Max(180f, w * 0.36f), 0f, 1f);
        float maxOffX = halfW * 0.34f;
        float maxOffY = maxHalfH * 0.28f * Math.Max(0.35f, tl.EyeOpen);
        Vector2 pupilOff = new(dir.X * maxOffX * reach, dir.Y * maxOffY * reach);

        // Recoil jitter when a mirror shatters (s.Breach > 0), quantized every 3 frames
        if (tl.BreachFlinch > 0.05f)
        {
            int q = (int)(tl.Time / 3f);
            pupilOff.X += HashSigned(q * 37 + 11) * 14f * tl.BreachFlinch;
            pupilOff.Y += HashSigned(q * 53 + 29) * 8f * tl.BreachFlinch;
        }

        // Clamp strictly inside elliptical eyeball socket
        float normX = pupilOff.X / Math.Max(1f, maxOffX);
        float normY = pupilOff.Y / Math.Max(1f, maxOffY);
        float mag = MathF.Sqrt(normX * normX + normY * normY);
        if (mag > 1f)
        {
            pupilOff.X /= mag;
            pupilOff.Y /= mag;
        }

        Vector2 pupilCenter = new(
            SnapGrid(center.X + pupilOff.X, step),
            SnapGrid(center.Y + pupilOff.Y, step));

        return new SkyEyeFrame(center, pupilCenter, halfW, maxHalfH, openHalfH, irisR, step);
    }

    private static void DrawSkyVeilAndStars(
        SpriteBatch b, in VigilTimeline tl, int w, int h, float step, in SkyEyeFrame eye)
    {
        // Fade to the real horizon above the player.
        const int bands = 64;
        float maxSkyY = h * 0.72f;
        float bandH = maxSkyY / bands;
        Color topCol = Color.Lerp(SkyMidnight, SkyWarpDeep, tl.Chaos * 0.85f);
        Color lowCol = Color.Lerp(SkyIndigo, SkyWarpMist, tl.Chaos * 0.52f);
        if (tl.Rewind > 0.05f)
            lowCol = Color.Lerp(lowCol, new Color(76, 68, 108), tl.Rewind * 0.45f);

        float veilStrength = MathHelper.Lerp(0.56f, 0.78f, tl.Chaos) * tl.Fade;
        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float alpha = veilStrength * MathF.Pow(1f - v, 1.25f);
            if (alpha <= 0.01f) continue;
            Color c = Color.Lerp(topCol, lowCol, v * 0.72f) * alpha;
            int y0 = (int)(i * bandH);
            int y1 = (int)((i + 1) * bandH);
            b.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, y0, w, y1 - y0), c);
        }

        // Crisp 2x2 midnight stars across upper sky (muted inside open rift area)
        int starCount = BattleEffects.Reduced ? 16 : 30;
        float starFade = tl.Fade * MathHelper.Lerp(0.88f, 0.42f, tl.Chaos * 0.7f);
        for (int i = 0; i < starCount; i++)
        {
            float sx = Hash01(i * 97 + 13) * w;
            float sy = (0.04f + Hash01(i * 151 + 7) * 0.46f) * h;

            // Keep stars out of the open eye cavity (the eye has its own orbiting stardust)
            float dx = (sx - eye.Center.X) / (eye.HalfW * 1.15f);
            float dy = (sy - eye.Center.Y) / Math.Max(20f, eye.MaxHalfH * 1.25f);
            if (tl.EyeOpen > 0.1f && dx * dx + dy * dy < 1f) continue;

            float twinkle = 0.55f + 0.45f * MathF.Sin(tl.Time * (0.03f + (i % 5) * 0.01f) + i * 2.1f);
            float sz = (i % 6 == 0) ? step * 2f : step;
            Color starCol = (i % 4 == 0)
                ? Color.Lerp(MoonBody, WarpBright, tl.Chaos * 0.65f)
                : Color.Lerp(MoonRim, LampAmberHot, (i % 7 == 0) ? 0.45f : 0f);
            RectScreen(b, sx, sy, sz, sz, starCol * (starFade * twinkle), step);
        }
    }

    private static void DrawPartingCloudsAndRiftBackdrop(
        SpriteBatch b, ChapterScene s, in VigilTimeline tl, int w, int h, in SkyEyeFrame eye)
    {
        float step = eye.Step;
        float k = tl.Fade;

        // A. Subtle torn cosmic aura behind the giant eye (no fullscreen glare)
        if (tl.EyeOpen > 0.03f || tl.SlitCut > 0.08f)
        {
            float riftStrength = Math.Max(tl.EyeOpen, tl.SlitCut * 0.45f) * k;
            float auraW = eye.HalfW * (2.35f + 0.25f * tl.Chaos);
            float auraH = Math.Max(step * 6f, eye.OpenHalfH * 2.5f + 30f);
            Color outerMist = AdditiveColor(WarpDeep, 0.22f * riftStrength);
            Color innerMist = AdditiveColor(WarpMid, 0.14f * riftStrength * (0.7f + 0.3f * tl.Constrict));
            SkyHalo(b, eye.Center, auraW * .56f, auraH * .60f, outerMist, step * 2);
            SkyHalo(b, eye.Center, auraW * .41f, auraH * .44f, innerMist, step * 2);

            // Blend existing transparent Wound asset at the far outer canthus flanks once invasion begins
            if (tl.Chaos > 0.32f && TryGetAsset("Wound", out Texture2D wound))
            {
                float flankVis = SmoothStep(0.32f, 0.78f, tl.Chaos) * tl.EyeOpen * k;
                float woundScale = MathHelper.Clamp(eye.HalfW / 245f, 0.55f, 1.35f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 pos = eye.Center + new Vector2(side * (eye.HalfW * 1.12f), side * 6f);
                    float bossClear = BossSkyClearance(s, pos, 64f * woundScale);
                    float pulse = 0.94f + 0.06f * MathF.Sin(tl.Time * 0.045f + side);
                    Vector2 sc = new(woundScale * 0.72f * pulse, woundScale * 0.56f);
                    SpriteEffects fx = side < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
                    float rot = side * 1.18f; // angled horizontally like torn eye-corner rifts
                    b.Draw(wound, pos, null, Color.Lerp(WarpDeep, WarpMid, 0.45f) * (0.42f * flankVis * bossClear),
                        rot, wound.Size() * 0.5f, sc, fx, 0f);
                }
            }

            // Distant muted Citadel silhouettes drifting in upper warp haze during Siege/Descent/Duel
            if (tl.Chaos > 0.68f && TryGetAsset("Citadel", out Texture2D citadel))
            {
                float shipVis = SmoothStep(0.68f, 0.96f, tl.Chaos) * k * (BattleEffects.Reduced ? 0.6f : 1f);
                float shipScale = MathHelper.Clamp(w / 2400f, 0.34f, 0.68f);
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    float drift = MathF.Sin(tl.Time * 0.004f + i * 2.5f) * w * 0.025f;
                    Vector2 pos = new(
                        eye.Center.X + side * (eye.HalfW * 1.28f) + drift,
                        Math.Max(74f, eye.Center.Y - eye.MaxHalfH * (i == 0 ? 0.42f : 0.15f)));
                    if (pos.X < -80f || pos.X > w + 80f) continue;
                    float bossClear = BossSkyClearance(s, pos, 76f * shipScale);
                    Color shipTint = Color.Lerp(FarDark, WarpMid, 0.28f) * (0.34f * shipVis * bossClear);
                    b.Draw(citadel, pos, null, shipTint, 0f, citadel.Size() * 0.5f, shipScale,
                        i == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
                }
            }
        }

        // B. Stepped parting midnight storm clouds (recede outward from the eye as it opens)
        float partShift = eye.HalfW * 0.62f * tl.CloudPart;
        Color cloudRim = Color.Lerp(CloudRimCalm, CloudRimWarp, tl.Chaos);
        int shelvesPerSide = BattleEffects.Reduced ? 3 : 5;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < shelvesPerSide; i++)
            {
                float frac = i / (float)Math.Max(1, shelvesPerSide - 1);
                float baseW = eye.HalfW * (0.72f + 0.44f * Hash01(i * 31 + side * 7 + 19));
                float baseH = step * (5f + (i % 3) * 3f);
                float sway = MathF.Sin(tl.Time * 0.009f + i * 1.7f + side) * 10f;
                float cx = eye.Center.X + side * (eye.HalfW * (0.32f + frac * 0.65f) + partShift) + sway;
                float cy = eye.Center.Y + (frac - 0.46f) * eye.MaxHalfH * 2.05f;
                float alpha = (0.58f - frac * 0.16f) * k;

                // Three lobes with a swept trailing edge. The rim opens
                // towards the iris and separates from the darker bank.
                for (int lobe = 0; lobe < 3; lobe++)
                {
                    float x = cx + side * (lobe - 1) * baseW * .23f;
                    float hh = baseH * (lobe == 1 ? 1.16f : .64f);
                    float hw = baseW * (lobe == 1 ? .24f : .32f);
                    float bottom = cy + baseH + step * (lobe - 1);
                    for (float y = 0; y < hh; y += step)
                    {
                        float t = y / hh;
                        float run = hw * MathF.Sqrt(1 - t * t);
                        float start = x - run + side * t * hw * .49f;
                        RectScreen(b, start, bottom - y, run * 2, step,
                            (t > .45f ? CloudMid : CloudShadow) * (alpha * .55f), step);
                        if (lobe == 0 && t < .75f)
                            RectScreen(b, start + (side < 0 ? 1.77f * run : 0), bottom - y,
                                run * .23f, step, cloudRim * (.46f * alpha * tl.EyeOpen), step);
                    }
                }
            }
        }
    }

    private static void SkyHalo(SpriteBatch b, Vector2 center, float rx, float ry, Color light, float step)
    {
        // Add nested, very low-alpha ellipses. Draw scan lines with exact
        // heights so translucent bands do not accumulate along their edges.
        int layers = BattleEffects.Reduced ? 2 : 4;
        for (int k = 0; k < layers; k++)
        {
            float size = 1f - .46f * k / layers;
            int span = (int)Math.Ceiling(ry * size / step);
            if (span <= 0) continue;
            Color tint = light * (1f / layers);
            for (int i = -span; i < span; i++)
            {
                float t = (i + .5f) / span;
                int radius = (int)SnapGrid(rx * size * MathF.Sqrt(1 - t * t), step);
                if (radius > 0)
                    b.Draw(TextureAssets.MagicPixel.Value,
                        new Rectangle((int)center.X - radius, (int)center.Y + i * (int)step, radius * 2, (int)step), tint);
            }
        }
    }

    private static void DrawCrescentMoonAndSlit(SpriteBatch b, in VigilTimeline tl, in SkyEyeFrame eye)
    {
        // Before the eye opens, the serene crescent moon rests right where its catchlight will live!
        if (tl.EyeOpen >= 0.72f) return;

        float step = eye.Step;
        float moonVis = (1f - SmoothStep(0.18f, 0.72f, tl.EyeOpen)) * tl.Fade;
        if (moonVis <= 0.02f) return;

        Vector2 moonPos = eye.Center + new Vector2(eye.HalfW * 0.14f, -eye.MaxHalfH * 0.18f);
        float r = MathHelper.Clamp(eye.MaxHalfH * 0.24f, 16f, 28f);

        // Soft lunar halo
        SkyHalo(b, moonPos, r * 2.6f, r * 2.6f, AdditiveColor(MoonRim, .16f * moonVis), step);

        // Coarse-pixel crescent moon via horizontal scanlines (outer lit circle minus shifted shadow disc)
        float cutOffset = r * 0.48f;
        float slitHalfW = tl.SlitCut > 0.01f ? Math.Max(step, r * 0.18f * tl.SlitCut) : 0f;
        for (float dy = -r; dy <= r; dy += step)
        {
            float discSq = r * r - dy * dy;
            if (discSq <= 0f) continue;
            float dx = MathF.Sqrt(discSq);

            // Shadow cutout shifted up-left so right crescent arc shines warmly
            float shadDy = dy + r * 0.12f;
            float shadSq = (r * 0.90f) * (r * 0.90f) - shadDy * shadDy;
            float leftEdge = moonPos.X - dx;
            float rightEdge = moonPos.X + dx;
            float litStart = shadSq > 0f ? Math.Max(leftEdge, moonPos.X - cutOffset + MathF.Sqrt(shadSq)) : leftEdge;

            // Faint dark side of moon
            if (litStart > leftEdge + step)
                RectScreen(b, leftEdge, moonPos.Y + dy, litStart - leftEdge, step,
                    SkyIndigo * (0.55f * moonVis), step);

            // Bright crescent arc
            if (rightEdge > litStart)
            {
                Color c = MathF.Abs(dy) < r * 0.55f ? MoonCore : MoonBody;
                RectScreen(b, litStart, moonPos.Y + dy, rightEdge - litStart, step, c * moonVis, step);
            }
        }

        // Omen 100..150: Vertical dark-violet & gold slit slices straight through the crescent moon!
        if (tl.SlitCut > 0.01f)
        {
            float slitH = r * MathHelper.Lerp(0.6f, 2.75f, tl.SlitCut);
            RectScreen(b, moonPos.X - slitHalfW - step * 2f, moonPos.Y - slitH * 0.5f,
                slitHalfW * 2f + step * 4f, slitH, AdditiveColor(WarpMid, 0.42f * tl.SlitCut * moonVis), step);
            RectScreen(b, moonPos.X - slitHalfW - step, moonPos.Y - slitH * 0.5f,
                slitHalfW * 2f + step * 2f, slitH, BrassLight * (0.85f * tl.SlitCut * moonVis), step);
            RectScreen(b, moonPos.X - slitHalfW, moonPos.Y - slitH * 0.5f,
                slitHalfW * 2f, slitH, VoidBlack * (0.96f * moonVis), step);
        }
    }

    // Evaluates the organic upper & lower eyelid Y offsets (relative to eye.Center.Y) for u in [-1, 1].
    private static void EvaluateLidProfile(
        float u, in SkyEyeFrame eye, in VigilTimeline tl, out float yTop, out float yBot)
    {
        float absU = MathF.Abs(u);
        if (absU >= 1f)
        {
            yTop = yBot = 0f;
            return;
        }

        // Organic almond aperture: sharp inner/outer corners, fuller upper brow arch, slight temple tilt
        float almond = MathF.Pow(1f - u * u, 0.74f);
        float cornerTilt = -u * eye.MaxHalfH * 0.10f;
        float browArch = MathF.Sin((u + 0.18f) * 2.4f) * eye.MaxHalfH * 0.055f;
        float ripple = (MathF.Sin(u*15 + tl.Time*.023f)*.031f + MathF.Sin(u*37 - tl.Time*.04f)*.011f) * eye.OpenHalfH;

        // Predatory glare narrows upper lid slightly during lock-on; breach causes asymmetric wince!
        float glareDrop = tl.Constrict * eye.MaxHalfH * 0.14f * almond;
        float breachAsym = tl.BreachFlinch > 0.01f
            ? (u > 0f ? 1f : 0.35f) * tl.BreachFlinch * eye.MaxHalfH * 0.28f * almond
            : 0f;

        float halfH = Math.Max(eye.Step, eye.OpenHalfH);
        yTop = cornerTilt - halfH * almond + browArch + glareDrop + breachAsym + ripple;
        yBot = cornerTilt + halfH * 0.88f * almond - glareDrop * 0.35f - ripple * 0.7f;
        if (yBot < yTop)
        {
            float mid = (yTop + yBot) * 0.5f;
            yTop = mid;
            yBot = mid;
        }
    }

    // Pixel-scale bands, broken highlights and a single catchlight. The world-space
    // gaze continues to use the same pupil origin as the attack telegraph.
    private static void DrawGiantWarpEye(SpriteBatch b, ChapterScene s, in VigilTimeline tl, in SkyEyeFrame eye)
    {
        float alpha=tl.Fade*Math.Min(1,tl.EyeOpen*3)*MathHelper.Lerp(.78f,1f,BossSkyClearance(s,eye.Center,eye.HalfW*.5f));
        if(alpha<=.01f)return;
        int px=Math.Max(4,2*(int)(eye.HalfW/178));
        float r=eye.IrisR*.89f;
        float span=eye.HalfW;
        float shock=tl.FirstStrike;
        float width=.34f-.255f*tl.Constrict+.15f*shock;
        float offset=eye.PupilCenter.X-eye.Center.X;
        int columns=(int)(span/px);
        for(int j=-columns;j<=columns;j++){
            float x=j*px;
            float u=x/span;
            EvaluateLidProfile(u,in eye,in tl,out float upper,out float lower);
            int X=(int)eye.Center.X+j*px;
            int Y=(int)eye.Center.Y;
            int top=(int)MathF.Floor(upper/px), bot=(int)MathF.Ceiling(lower/px);
            int ridge=(int)(Math.Abs(u)*4);
            int last=top-4;
            Color prev=default;
            for(int k=last;k<=bot+4;k++){
                float v=(k*px+Y-eye.PupilCenter.Y)/r, d=(x-offset)/r;
                float rad=v*v+d*d;
                int edge=Math.Min(k-top,bot-k);
                Color c;
                if(k==bot+4)c=default;
                else if(edge< -2)c=InkDark;
                else if(edge<0)c=k<top?new Color(85,30,85):new Color(52,12,58);
                else if(edge==0)c=new Color(195,63,103);
                else if(edge==1)c=InkDark;
                else if(rad>1.08f){
                    c=(edge<4+ridge||k<top+(bot-top)*.32f)?new Color(34,12,48):new Color(77,29,79);
                    int fork=(int)(5*Math.Sin(j*.19f)+3*Math.Sin(j*.42f));
                    if(Math.Abs(k-fork-3)==0||Math.Abs(k+fork+7)==0)c=new Color(137,42,77);
                }
                else if(rad>.91f)c=InkDark;
                else {
                    float half=width*MathF.Pow(Math.Max(0,1-Math.Abs(v)),.65f);
                    float m=Math.Abs(d)-half;
                    float notch=.075f*MathF.Sin(23*MathF.Atan2(v,d));
                    if(m<=0)c=VoidBlack;
                    else if(m<.054f)c=LampAmberHot;
                    else if(rad<.31f+notch)c=tl.BreachFlinch>.2f?BreachCyan:new Color(253,158,57);
                    else if(rad<.52f+notch)c=new Color(207,94,235);
                    else c=v<-.42f?new Color(72,23,120):new Color(137,51,190);
                    if((d+.32f)*(d+.32f)+(v+.39f)*(v+.39f)<.012f)c=MoonCore;
                }
                if(c!=prev){
                    if(k>last)b.Draw(TextureAssets.MagicPixel.Value,new Rectangle(X,Y+px*last,px,(k-last)*px),prev*alpha);
                    prev=c;last=k;
                }
            }
        }
    }


    private static bool IsInsideEye(Vector2 pt, in SkyEyeFrame eye, in VigilTimeline tl, float margin)
    {
        float u = (pt.X - eye.Center.X) / Math.Max(1f, eye.HalfW);
        if (MathF.Abs(u) >= 0.96f) return false;
        EvaluateLidProfile(u, in eye, in tl, out float yT, out float yB);
        float relY = pt.Y - eye.Center.Y;
        return relY >= yT + margin && relY <= yB - margin;
    }

    private static void DrawSkyGazeLink(SpriteBatch b, ChapterScene s, in VigilTimeline tl, in SkyEyeFrame eye)
    {
        float charge = Math.Max(tl.FirstLock, tl.CombatCharge);
        float lockStr = Math.Max(tl.FirstLock, tl.CombatLock);
        float beam = Math.Max(tl.FirstStrike, tl.CombatBeam);
        if (charge <= 0.04f && beam <= 0.02f) return;

        float step = eye.Step;
        float k = tl.Fade;
        Vector2 focusSky = ProjectWorldToSky(s.GazeTick >= 121 && s.Breach > 0 ? ChapterWorld.World.BrokenAt : s.Focus);
        Vector2 origin = eye.PupilCenter;
        Vector2 toTarget = focusSky - origin;
        float dist = toTarget.Length();
        if (dist < 12f) return;
        Vector2 dir = toTarget / dist;

        // 1. Inward-pulling rift convergence filaments feeding the pupil during lock-on
        if (charge > 0.08f)
        {
            int strands = BattleEffects.Reduced ? 3 : 6;
            for (int i = 0; i < strands; i++)
            {
                float cycle = (tl.Time * 0.045f + i / (float)strands) % 1f;
                float ang = i * (MathHelper.TwoPi / strands) + tl.Time * 0.025f;
                float outerR = eye.HalfW * MathHelper.Lerp(0.85f, 0.12f, cycle * cycle);
                float innerR = eye.HalfW * MathHelper.Lerp(0.55f, 0.04f, cycle * cycle);
                Vector2 a = origin + new Vector2(MathF.Cos(ang) * outerR, MathF.Sin(ang) * outerR * 0.42f);
                Vector2 c = origin + new Vector2(MathF.Cos(ang) * innerR, MathF.Sin(ang) * innerR * 0.42f);
                float fade = MathF.Sin(cycle * MathHelper.Pi) * charge * k;
                Color col = lockStr > 0.3f ? Color.Lerp(WarpBright, BrassLight, lockStr * 0.7f) : WarpMid;
                SteppedBarScreen(b, a, c, step, col * (0.72f * fade), step, 6);
            }

            // Sightline filament extending partway down from the pupil toward s.Focus (keeps player clear!)
            float raySpan = Math.Min(dist * 0.72f, Main.screenHeight * 0.42f);
            Vector2 rayEnd = origin + dir * raySpan;
            Color sightCol = lockStr > 0.2f
                ? Color.Lerp(WarpBright, BrassLight, lockStr)
                : WarpMid;
            float sightAlpha = (0.28f + 0.48f * lockStr) * charge * k * (BattleEffects.Reduced ? 0.65f : 1f);
            SteppedBarScreen(b, origin, rayEnd, step * (lockStr > 0.5f ? 2f : 1f), sightCol * sightAlpha, step, 18);
        }

        // 2. Sky-space upper beam eruption from pupil toward world strike target
        if (beam > 0.02f && s.Phase == Act.Omen)
        {
            float beamW = MathHelper.Lerp(step * 2f, step * 11f, beam);
            Vector2 end = origin + dir * Math.Min(dist, Main.screenHeight * 0.85f);
            SteppedBarScreen(b, origin, end, beamW + step * 6f, AdditiveColor(WarpMid, 0.36f * beam * k), step, 22);
            SteppedBarScreen(b, origin, end, beamW + step * 2f, InkDark * (0.72f * beam * k), step, 22);
            SteppedBarScreen(b, origin, end, beamW, WarpMid * (0.90f * beam * k), step, 22);
            SteppedBarScreen(b, origin, end, Math.Max(step, beamW * 0.42f),
                (BattleEffects.Reduced ? WarpBright : WarpCore) * (0.94f * beam * k), step, 22);
        }
    }

    private static void DrawSkyDescentCascade(SpriteBatch b, ChapterScene s, in VigilTimeline tl, in SkyEyeFrame eye)
    {
        float step = eye.Step;
        float v = tl.DescentVortex * tl.Fade;
        Vector2 centerSky = ProjectWorldToSky(s.Center - new Vector2(0f, 180f));
        Vector2 top = new(MathHelper.Lerp(eye.Center.X, centerSky.X, 0.5f), eye.Center.Y + eye.OpenHalfH * 0.65f);

        // Cascading arcane violet-blue warp streaks descending behind the town during Boss entrance
        int count = BattleEffects.Reduced ? 4 : 8;
        for (int i = 0; i < count; i++)
        {
            float frac = (i / (float)(count - 1)) * 2f - 1f;
            float fall = ((tl.Time * 4.5f + i * 37f) % 160f) / 160f;
            float alpha = MathF.Sin(fall * MathHelper.Pi) * v * 0.65f;
            if (alpha <= 0.03f) continue;
            float x = top.X + frac * eye.HalfW * 0.52f + MathF.Sin(tl.Time * 0.08f + i) * 10f;
            float y = top.Y + fall * (Main.screenHeight * 0.32f);
            Color c = (i % 2 == 0) ? BreachCyan : WarpBright;
            RectScreen(b, x, y, step, step * (6f + (i % 3) * 3f), c * alpha, step);
        }
    }

    private static void DrawSkyRewindSeal(SpriteBatch b, in VigilTimeline tl, in SkyEyeFrame eye)
    {
        // Golden chronal threads stitching the closing cosmic rift shut during Act.Won
        float step = eye.Step;
        float r = tl.Rewind * tl.Fade;
        int stitches = BattleEffects.Reduced ? 5 : 9;
        for (int i = 0; i < stitches; i++)
        {
            float u = -0.82f + 1.64f * (i / (float)(stitches - 1));
            float x = eye.Center.X + u * eye.HalfW;
            float span = Math.Max(step * 4f, eye.OpenHalfH * 1.4f + step * 10f);
            float pulse = 0.6f + 0.4f * MathF.Sin(tl.Time * 0.18f + i * 1.3f);
            RectScreen(b, x - step * 0.5f, eye.Center.Y - span * 0.5f, step, span,
                AdditiveColor(BreachGold, 0.35f * r * pulse), step);
            RectScreen(b, x, eye.Center.Y - span * 0.35f, step, span * 0.7f,
                Color.Lerp(BreachGold, BreachCyan, (i & 1) * 0.5f) * (0.72f * r * pulse), step);
        }
    }
}
