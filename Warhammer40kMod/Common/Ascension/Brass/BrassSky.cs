using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Registers the Brass Domain CustomSky and battle music cleanly.
/// Never modifies existing shared sky anchors.
/// </summary>
public sealed class BrassScene : ModSceneEffect
{
    internal const string SkyKey = "Warhammer40kMod:BrassDomainSky";
    private int _music;

    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;
    public override int Music => _music;

    public override void Load()
    {
        if (Main.dedServ) return;
        SkyManager.Instance[SkyKey] = new BrassSky();
        _music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/LastLight");
    }

    public override void Unload()
    {
        BrassSky.Clear();
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || Main.gameMenu) return false;
        return BrassExpedition.Instance?.InVisualRange == true;
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || SkyManager.Instance[SkyKey] is not BrassSky sky)
            return;
        bool want = isActive && BattleEffects.Options.ShowBattleSky;
        if (want == sky.Requested) return;
        if (want) SkyManager.Instance.Activate(SkyKey, player.Center);
        else SkyManager.Instance.Deactivate(SkyKey);
    }
}

/// <summary>
/// Modulates ambient world lighting while the Murdered Sun hangs overhead, respecting ShowBattleSky.
/// Also ensures runtime-baked BrassEngraving sky/avatar textures are safely released on client unload.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BrassAtmosphereSystem : ModSystem
{
    public override void Unload()
    {
        BrassEngraving.Release();
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        var exp = BrassExpedition.Instance;
        if (exp == null || !exp.InVisualRange || !BattleEffects.Options.ShowBattleSky) return;
        float k = exp.State.Fade * (BattleEffects.Reduced ? 0.45f : 0.72f);
        Color targetTile = exp.State.Phase == BrassPhase.Restoring && exp.State.VictoryOutcome
            ? new Color(224, 198, 152)
            : new Color(172, 92, 76);
        Color targetBg = exp.State.Phase == BrassPhase.Restoring && exp.State.VictoryOutcome
            ? new Color(142, 114, 88)
            : new Color(82, 22, 24);
        tileColor = Color.Lerp(tileColor, targetTile, k * 0.65f);
        backgroundColor = Color.Lerp(backgroundColor, targetBg, k * 0.85f);
    }
}

/// <summary>
/// Runtime 2-4px virtual-texel sky renderer for the Brass/Blood Domain:
/// - Stepped Murdered-Sun crimson/obsidian sky veil &amp; distant foundry ridges
/// - Parallax distant hanging forge chains
/// - Phase III–IV Original Winged Bronze War-Engine behind the eclipsed red sun:
///   sweeping asymmetrical bronze pinions, huge layered segmented crown, hornlike oxidized
///   verdigris bell spires with animated furnace vents, fluted pauldrons, ornate gold-edged
///   chest grille, articulated linked armored hands, and tapered mighty executioner sword
/// - The Eclipsed Red Sun (bleeding vertical eclipse fissure &amp; jagged broken bronze corona)
/// - Phase IV Descending Annihilation Sword &amp; Allied Horizon Artillery Flares
/// Never calls SpriteBatch.Begin or SpriteBatch.End on the engine batch.
/// </summary>
internal sealed class BrassSky : CustomSky
{
    private bool _active;
    private float _intensity;
    internal bool Requested => _active;

    internal static void Clear()
    {
        BrassEngraving.Release();
    }

    public override void Activate(Vector2 position, params object[] args) => _active = true;
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; _intensity = 0f; }
    public override bool IsActive() => _active || _intensity > 0.002f;
    public override float GetCloudAlpha() => 1f - 0.72f * _intensity;

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu) { Reset(); return; }
        var exp = BrassExpedition.Instance;
        bool live = _active && exp != null && exp.InVisualRange && BattleEffects.Options.ShowBattleSky;
        float target = live ? MathHelper.Clamp(exp.State.Fade, 0f, 1f) : 0f;
        _intensity = MathHelper.Lerp(_intensity, target, live ? 0.08f : 0.12f);
        if (!live && _intensity <= 0.002f) Reset();
    }

    public override Color OnTileColor(Color input)
    {
        return Color.Lerp(input, Color.Lerp(input, new Color(176, 86, 68), 0.42f), _intensity * 0.35f);
    }

    public override void Draw(SpriteBatch sb, float minDepth, float maxDepth)
    {
        if (Main.dedServ || Main.gameMenu || _intensity <= 0.004f) return;
        // Draw cleanly behind tiles and NPCs, in front of distant biome mountains
        const float layerDepth = 0.25f;
        if (minDepth > layerDepth || maxDepth <= layerDepth) return;

        var exp = BrassExpedition.Instance;
        if (exp == null || !exp.Active) return;
        ref readonly var s = ref exp.State;

        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        // Crisp 2-4px integer virtual texel grid scaling cleanly across 720p / 1080p / 1440p+
        float texel = h >= 1350 ? 4f : h >= 940 ? 3f : 2f;
        float k = _intensity;
        float time = (float)(Main.GameUpdateCount % 360000);
        float camScroll = (Main.screenPosition.X + w * 0.5f) - s.Center.X;
        float parallax = MathHelper.Clamp(-camScroll * 0.032f, -w * 0.08f, w * 0.08f);
        bool hasEngraving = BrassEngraving.EnsureLoaded();

        // 1. Stepped Murdered-Sun Crimson/Obsidian Sky Veil + Distant Foundry Silhouette
        DrawSkyBackdrop(sb, w, h, k, parallax, texel, s);

        // 2. Parallax Distant Hanging Forge Chains (3 depth layers)
        DrawParallaxForgeChains(sb, w, h, k, parallax, time, texel, s);

        // Shared eclipse & colossus anchor coordinates
        Vector2 sunCenter = Snap(new Vector2(w * 0.50f + parallax * 0.65f, MathHelper.Clamp(h * 0.24f, 88f, h * 0.30f)), texel);
        float sunRadius = MathHelper.Clamp(MathF.Min(w, h) * 0.115f, 44f, 96f);

        bool showEngine = s.SkyEngineRise > 0.01f && hasEngraving;
        EnginePose pose = showEngine
            ? ComputeEnginePose(sunCenter, sunRadius, h, parallax, time, texel, s)
            : default;

        // 3. Phase III–IV Back Silhouette (BEHIND the Eclipsed Red Sun):
        //    Sweeping asymmetrical bronze wings, huge layered segmented crown, and hornlike oxidized bell spires!
        if (showEngine)
            DrawWarEngineBack(sb, pose, k, time, texel, s);

        // 4. The Eclipsed Red Sun (bleeding scarred disc + asymmetrical jagged bronze corona)
        DrawMurderedSun(sb, sunCenter, sunRadius, k, time, texel, s);

        // 5. Phase III–IV Foreground War-Engine (fluted pauldrons, ornate gold-edged chest grille,
        //    tapered mighty sword, and linked armored hands!)
        if (showEngine)
            DrawWarEngineFront(sb, pose, sunCenter, sunRadius, k, time, texel, s);

        // 6. Phase IV: Descending Tapered Annihilation Sword & Allied Horizon Artillery Flares
        if (s.Phase == BrassPhase.Phase4FinalStand)
            DrawPhase4SkyTheater(sb, sunCenter, sunRadius, pose, showEngine, hasEngraving, w, h, k, time, texel, s);

        // 7. Rising molten forge ash (capped, lightweight, respects ReduceFlashes)
        int embers = BattleEffects.Reduced ? 14 : 32;
        for (int i = 0; i < embers; i++)
        {
            float ex = ((BrassDraw.Hash01(i * 73 + 11) * w) - camScroll * 0.06f + w * 4f) % w;
            float cycle = (BrassDraw.Hash01(i * 41 + 7) + time * (0.0022f + (i % 4) * 0.0005f)) % 1f;
            float ey = h * (0.82f - cycle * 0.76f);
            float ea = MathF.Sin(cycle * MathHelper.Pi) * 0.68f * k;
            Color ec = (i % 4 == 0) ? BrassPalette.ParryGold : BrassPalette.SlagOrange;
            BrassDraw.RectScreen(sb, ex, ey, texel, texel * (i % 3 == 0 ? 2f : 1f), ec * ea, texel);
        }
    }

    private readonly struct EnginePose
    {
        public EnginePose(Vector2 chest, Vector2 crownCenter, float spriteScale, float alpha,
            float recoilNorm, float wingBeat, float swordLift, float swordSlam, float ventPulse)
        {
            Chest = chest;
            CrownCenter = crownCenter;
            SpriteScale = spriteScale;
            Alpha = alpha;
            RecoilNorm = recoilNorm;
            WingBeat = wingBeat;
            SwordLift = swordLift;
            SwordSlam = swordSlam;
            VentPulse = ventPulse;
        }

        public readonly Vector2 Chest;
        public readonly Vector2 CrownCenter;
        public readonly float SpriteScale;
        public readonly float Alpha;
        public readonly float RecoilNorm;
        public readonly float WingBeat;
        public readonly float SwordLift;
        public readonly float SwordSlam;
        public readonly float VentPulse;
    }

    private static EnginePose ComputeEnginePose(
        Vector2 sunCenter, float sunR, int h, float parallax, float time, float texel, in BrassBattleState s)
    {
        float rise = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(s.SkyEngineRise, 0f, 1f));
        float recoilNorm = s.SkyRecoilTicks > 0 ? MathHelper.Clamp(s.SkyRecoilTicks / 56f, 0f, 1f) : 0f;
        float recoilX = recoilNorm > 0f ? MathF.Sin(s.SkyRecoilTicks * 0.72f) * (9f * texel * recoilNorm) : 0f;
        float recoilY = recoilNorm > 0f ? 4f * texel * recoilNorm : 0f;

        float swordLift = 0f;
        float swordSlam = 0f;
        if (s.SkySwordTick is > 0 and <= 110)
            swordLift = MathHelper.SmoothStep(0f, 1f, s.SkySwordTick / 110f);
        else if (s.SkySwordTick is > 110 and <= 145)
            swordSlam = MathHelper.SmoothStep(0f, 1f, (s.SkySwordTick - 110f) / 16f);

        float bob = MathF.Sin(time * 0.028f) * (2.5f * texel);
        float targetChestY = sunCenter.Y + sunR * 1.46f;
        float startChestY = h * 0.88f;
        Vector2 chest = Snap(new Vector2(
            sunCenter.X + parallax * 0.25f + recoilX,
            MathHelper.Lerp(startChestY, targetChestY, rise) + bob + recoilY), texel);

        // Crown stays closely anchored to the eclipsed red sun as the engine rises into alignment
        Vector2 crownCenter = Snap(new Vector2(
            chest.X,
            MathHelper.Lerp(sunCenter.Y + sunR * 1.1f, sunCenter.Y + 4f * texel, rise) + bob * 0.6f + recoilY * 0.7f), texel);

        float wingBeat = MathF.Sin(time * 0.026f) * 0.06f - swordLift * 0.14f + swordSlam * 0.09f + recoilNorm * 0.18f;
        float ventPulse = 0.58f + 0.42f * MathF.Sin(time * 0.11f) + swordLift * 0.35f;

        return new EnginePose(
            chest,
            crownCenter,
            spriteScale: texel * 0.5f,
            alpha: rise,
            recoilNorm: recoilNorm,
            wingBeat: wingBeat,
            swordLift: swordLift,
            swordSlam: swordSlam,
            ventPulse: MathHelper.Clamp(ventPulse, 0.35f, 1.25f));
    }

    private static Vector2 Snap(Vector2 v, float grid) =>
        new(MathF.Floor(v.X / grid) * grid, MathF.Floor(v.Y / grid) * grid);

    private static void DrawPair(
        SpriteBatch sb,
        in BrassEngraving.SpritePair pair,
        Vector2 pos,
        Vector2 logicalPivot,
        float scale,
        float rotation,
        Color albedoTint,
        Color glowTint,
        SpriteEffects fx = SpriteEffects.None)
    {
        if (!pair.Valid) return;
        Vector2 origin = pair.Pivot(logicalPivot.X, logicalPivot.Y);
        sb.Draw(pair.Albedo, pos, null, albedoTint, rotation, origin, scale, fx, 0f);
        if (glowTint.A > 0 || glowTint.R > 0 || glowTint.G > 0 || glowTint.B > 0)
            sb.Draw(pair.Glow, pos, null, glowTint, rotation, origin, scale, fx, 0f);
    }

    private static void DrawSkyBackdrop(SpriteBatch sb, int w, int h, float k, float parallax, float texel, in BrassBattleState s)
    {
        const int bands = 36;
        float maxY = h * 0.78f;
        float bh = maxY / bands;
        bool healing = s.Phase == BrassPhase.Restoring && s.VictoryOutcome;
        Color top = healing ? new Color(44, 34, 38) : new Color(20, 6, 11);
        Color mid = healing ? new Color(118, 76, 48) : new Color(76, 16, 20);

        for (int i = 0; i < bands; i++)
        {
            float v = i / (float)(bands - 1);
            float a = k * (0.84f * MathF.Pow(1f - v, 1.12f));
            Color c = Color.Lerp(top, mid, v) * a;
            int y0 = (int)(i * bh);
            int y1 = (int)((i + 1) * bh) + 1;
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, y0, w, y1 - y0), c);
        }

        // Low-contrast stepped distant foundry buttresses along the horizon so the sky engine feels grounded
        if (!healing)
        {
            float horizonY = h * 0.54f;
            int towers = 12;
            Color ridgeCol = BrassEngraving.Ink * (0.42f * k);
            for (int i = 0; i < towers; i++)
            {
                float bx = ((i + 0.5f) / towers) * w + parallax * 0.20f;
                float tw = (18f + BrassDraw.Hash01(i * 31 + 3) * 28f) * texel;
                float th = (24f + BrassDraw.Hash01(i * 17 + 9) * 38f) * texel;
                BrassDraw.RectScreen(sb, bx - tw * 0.5f, horizonY - th, tw, th + h * 0.24f, ridgeCol, texel);
                if (i % 3 == 0)
                    BrassDraw.RectScreen(sb, bx - tw * 0.2f, horizonY - th - 10f * texel, tw * 0.4f, 10f * texel, ridgeCol, texel);
            }
        }
    }

    private static void DrawParallaxForgeChains(SpriteBatch sb, int w, int h, float k, float parallax, float time, float grid, in BrassBattleState s)
    {
        int chains = BattleEffects.Reduced ? 4 : 8;
        float tension = s.Phase >= BrassPhase.Phase2Shatter ? 1f : 0.65f;
        for (int i = 0; i < chains; i++)
        {
            float depth = 0.35f + (i % 3) * 0.30f;
            float baseX = ((i + 0.5f) / chains) * w + parallax * depth;
            float sway = MathF.Sin(time * (0.012f + depth * 0.008f) + i * 1.9f) * (10f * depth);
            float bottomY = h * (0.58f + 0.16f * (i % 2));
            Color col = Color.Lerp(BrassPalette.Void, BrassPalette.IronDark, depth * 0.65f) * (0.72f * k * tension);

            float stepY = grid * (4f + (i % 2) * 2f);
            for (float y = 0f; y < bottomY; y += stepY)
            {
                float frac = y / MathF.Max(1f, bottomY);
                float cx = baseX + sway * frac;
                bool wide = (((int)(y / stepY)) & 1) == 0;
                float lw = wide ? grid * 3f : grid * 1.5f;
                BrassDraw.RectScreen(sb, cx - lw * 0.5f, y, lw, stepY - grid * 0.5f, col, grid);
            }
        }
    }

    private static void DrawWarEngineBack(
        SpriteBatch sb, in EnginePose p, float k, float time, float texel, in BrassBattleState s)
    {
        float a = p.Alpha * k;
        float flash = BattleEffects.Flash;
        bool recoiling = s.SkyRecoilTicks > 0;

        // Atmospheric crimson-bronze sky tint keeps the distant colossus seated in depth
        Color wingTint = Color.Lerp(new Color(230, 198, 192), new Color(205, 224, 240), p.RecoilNorm * 0.55f) * a;
        Color crownTint = Color.Lerp(new Color(242, 212, 200), new Color(216, 232, 248), p.RecoilNorm * 0.50f) * a;
        Color glowBase = recoiling ? BrassPalette.AllyCyan : Color.White;
        Color glowTint = glowBase * (a * MathHelper.Clamp(p.VentPulse * flash, 0.30f, 1f));

        // 1. Sweeping Asymmetrical Bronze Wings behind the shoulders & eclipsed sun
        Vector2 leftWingRoot = Snap(p.Chest + new Vector2(-42f * texel, -22f * texel), texel);
        Vector2 rightWingRoot = Snap(p.Chest + new Vector2(42f * texel, -22f * texel), texel);
        float leftAngle = -0.10f + p.WingBeat;
        float rightAngle = 0.10f - p.WingBeat * 0.94f; // subtle asymmetrical phase lag

        DrawPair(sb, BrassEngraving.SkyWingLeft, leftWingRoot, new Vector2(134f, 36f), p.SpriteScale, leftAngle, wingTint, glowTint);
        DrawPair(sb, BrassEngraving.SkyWingRight, rightWingRoot, new Vector2(18f, 36f), p.SpriteScale, rightAngle, wingTint, glowTint);

        // 2. Huge Layered Segmented Crown overarching & framing the Eclipsed Red Sun!
        float crownTilt = MathF.Sin(time * 0.018f) * 0.015f + (recoiling ? MathF.Sin(s.SkyRecoilTicks * 0.9f) * 0.05f : 0f);
        DrawPair(sb, BrassEngraving.SkyCrown, p.CrownCenter, new Vector2(76f, 86f), p.SpriteScale, crownTilt, crownTint, glowTint);

        // 3. Twin Hornlike Oxidized Verdigris Bell Spires flanking the eclipsed sun
        Vector2 leftSpireBase = Snap(p.Chest + new Vector2(-54f * texel, -30f * texel), texel);
        Vector2 rightSpireBase = Snap(p.Chest + new Vector2(54f * texel, -30f * texel), texel);
        float spireJitter = recoiling ? MathF.Sin(s.SkyRecoilTicks * 0.8f) * 0.06f : MathF.Sin(time * 0.04f) * 0.015f;

        DrawPair(sb, BrassEngraving.SkySpireLeft, leftSpireBase, new Vector2(34f, 84f), p.SpriteScale, -0.04f - spireJitter, crownTint, glowTint);
        DrawPair(sb, BrassEngraving.SkySpireRight, rightSpireBase, new Vector2(22f, 84f), p.SpriteScale, 0.04f + spireJitter, crownTint, glowTint);

        // Animated stepped furnace-smoke & ember plumes rising from both oxidized bell mouths
        int puffs = BattleEffects.Reduced ? 2 : 5;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 mouth = (side < 0 ? leftSpireBase : rightSpireBase) + new Vector2(side * 20f * texel, -70f * texel);
            for (int i = 0; i < puffs; i++)
            {
                float cyc = (time * 0.016f + i / (float)puffs + (side > 0 ? 0.37f : 0f)) % 1f;
                float py = mouth.Y - cyc * (34f * texel);
                float px = mouth.X + MathF.Sin(cyc * 5f + i) * (5f * texel) + side * cyc * (8f * texel);
                float pa = MathF.Sin(cyc * MathHelper.Pi) * 0.72f * a;
                float sz = (2f + (1f - cyc) * 2.5f) * texel;
                Color pc = cyc < 0.35f
                    ? (recoiling ? BrassPalette.AllyCyan : BrassPalette.SlagOrange)
                    : BrassEngraving.IronMid;
                BrassDraw.RectScreen(sb, px - sz * 0.5f, py - sz * 0.5f, sz, sz, pc * (pa * flash), texel);
            }
        }
    }

    private static void DrawMurderedSun(SpriteBatch sb, Vector2 center, float r, float k, float time, float grid, in BrassBattleState s)
    {
        float flash = BattleEffects.Flash;
        bool healing = s.Phase == BrassPhase.Restoring && s.VictoryOutcome;

        // Outer bleeding eclipse corona halo (additive zero-alpha trick, zero Begin/End)
        if (!BattleEffects.Reduced)
        {
            BrassDraw.DrawDiscScreen(sb, center, r * 1.90f, r * 1.90f, BrassDraw.Additive(BrassPalette.BloodMid, 0.24f * k * flash), grid * 2f);
            BrassDraw.DrawDiscScreen(sb, center, r * 1.38f, r * 1.38f, BrassDraw.Additive(BrassPalette.SlagOrange, 0.22f * k * flash), grid * 2f);
        }

        // Jagged asymmetrical broken bronze solar-crown shards around the eclipsed rim
        int teeth = BattleEffects.Reduced ? 8 : 14;
        float rot = time * 0.0055f;
        for (int i = 0; i < teeth; i++)
        {
            float a = rot + i * (MathHelper.TwoPi / teeth);
            float jitterLen = 1.18f + (i % 3 == 0 ? 0.22f : i % 2 == 0 ? 0.11f : 0.04f);
            Vector2 dir = a.ToRotationVector2();
            Vector2 p0 = center + dir * (r * 1.00f);
            Vector2 p1 = center + dir * (r * jitterLen);
            float thick = (i % 3 == 0 ? 3.5f : 2.2f) * grid;
            BrassDraw.LineScreen(sb, p0, p1, thick + grid, BrassPalette.Ink * (0.90f * k), grid);
            BrassDraw.LineScreen(sb, p0, p1, thick * 0.55f, (healing ? BrassPalette.ParryGold : BrassEngraving.BronzeLight) * k, grid);
        }

        // Eclipsed charred red sun disc body (stepped rim + crimson inner corona + obsidian core)
        BrassDraw.DrawDiscScreen(sb, center, r + grid * 2f, r + grid * 2f, BrassPalette.Ink * k, grid * 2f);
        BrassDraw.DrawDiscScreen(sb, center, r, r, (healing ? BrassEngraving.BronzeMid : BrassPalette.BloodMid) * k, grid * 2f);
        BrassDraw.DrawDiscScreen(sb, center, r * 0.88f, r * 0.88f, (healing ? BrassEngraving.BronzeDeep : BrassPalette.BloodDeep) * k, grid * 2f);
        BrassDraw.DrawDiscScreen(sb, center, r * 0.74f, r * 0.74f, (healing ? BrassEngraving.BronzeMid : BrassPalette.Void) * k, grid * 2f);

        // Bleeding vertical murder-wound slicing down through the eclipsed sun
        float woundScale = healing ? 0.15f : (s.Phase >= BrassPhase.Phase3SkyEngine ? 1.18f : 1f);
        float woundW = MathF.Max(grid * 2f, r * 0.16f * woundScale);
        float woundH = r * (2.15f + 0.10f * MathF.Sin(time * 0.08f));
        BrassDraw.RectScreen(sb, center.X - woundW * 0.90f, center.Y - woundH * 0.48f, woundW * 1.8f, woundH,
            BrassPalette.BloodBright * (0.92f * k), grid);
        BrassDraw.RectScreen(sb, center.X - woundW * 0.36f, center.Y - woundH * 0.44f, woundW * 0.72f, woundH * 0.92f,
            (healing ? BrassPalette.ParryCore : BrassPalette.SlagOrange) * (0.95f * k * flash), grid);

        // Molten blood tears dripping downward from the eclipse wound
        if (!healing)
        {
            for (int d = 0; d < 3; d++)
            {
                float dropT = (time * 0.018f + d * 0.33f) % 1f;
                float dy = center.Y + r * 0.85f + dropT * r * 1.50f;
                float dx = center.X + (d - 1) * woundW * 0.65f;
                float da = (1f - dropT) * k * 0.85f;
                BrassDraw.RectScreen(sb, dx - grid * 0.5f, dy, grid * 1.5f, grid * 4f, BrassPalette.BloodBright * da, grid);
            }
        }
    }

    private static void DrawWarEngineFront(
        SpriteBatch sb, in EnginePose p, Vector2 sunCenter, float sunR, float k, float time, float texel, in BrassBattleState s)
    {
        float a = p.Alpha * k;
        float flash = BattleEffects.Flash;
        bool recoiling = s.SkyRecoilTicks > 0;
        bool phase4 = s.Phase == BrassPhase.Phase4FinalStand;

        Color bodyTint = Color.Lerp(new Color(246, 224, 214), new Color(205, 232, 248), p.RecoilNorm * 0.55f) * a;
        Color glowColor = recoiling ? BrassPalette.AllyCyan : (p.SwordLift > 0.25f ? BrassPalette.ParryGold : Color.White);
        Color glowTint = glowColor * (a * MathHelper.Clamp(p.VentPulse * flash, 0.35f, 1f));

        // 1. Monumental Fluted-Pauldron Torso & Ornate Gold-Edged Chest Grille
        DrawPair(sb, BrassEngraving.SkyTorso, p.Chest, new Vector2(80f, 56f), p.SpriteScale, 0f, bodyTint, glowTint);

        // Animated molten chest furnace pulse glow behind grille bars (respects Reduced)
        if (!BattleEffects.Reduced)
        {
            float heartPulse = 0.22f + 0.16f * MathF.Sin(time * 0.14f) + p.SwordLift * 0.20f;
            Color hCol = recoiling ? BrassPalette.AllyCyan : BrassPalette.SlagOrange;
            BrassDraw.RectScreen(sb, p.Chest.X - 15f * texel, p.Chest.Y - 24f * texel, 30f * texel, 34f * texel,
                BrassDraw.Additive(hCol, heartPulse * a * flash), texel);
        }

        // 2. Phase III Hoisted & Cleaving Tapered Mighty Sword (drawn behind the clasping gauntlets!)
        bool drawSkySword = p.SwordLift > 0.02f || p.SwordSlam > 0.02f;
        float targetBias = MathHelper.Clamp((s.SkySwordTargetX - s.Center.X) * 0.10f, -34f * texel, 34f * texel);
        Vector2 swordHiltPos = new(p.Chest.X + targetBias, p.Chest.Y - 28f * texel);
        if (drawSkySword)
        {
            float swordY;
            float swordRot;
            float swordAlpha = a;
            if (p.SwordSlam > 0.01f)
            {
                swordY = MathHelper.Lerp(sunCenter.Y - sunR * 0.18f, p.Chest.Y + 84f * texel, p.SwordSlam);
                swordRot = 0f;
                swordAlpha = a * (1f - MathHelper.Clamp((p.SwordSlam - 0.72f) / 0.28f, 0f, 1f));
            }
            else
            {
                swordY = MathHelper.Lerp(p.Chest.Y + 20f * texel, sunCenter.Y - sunR * 0.18f, p.SwordLift);
                swordRot = MathHelper.Lerp(-0.07f * MathF.Sign(targetBias == 0f ? 1f : targetBias), 0f, p.SwordLift);
            }

            swordHiltPos = Snap(new Vector2(p.Chest.X + targetBias * MathF.Max(p.SwordLift, p.SwordSlam), swordY), texel);
            Color swordGlow = Color.Lerp(BrassPalette.SlagOrange, BrassPalette.ParryCore, MathF.Max(p.SwordLift, p.SwordSlam))
                * (swordAlpha * flash);

            if (!BattleEffects.Reduced && (p.SwordLift > 0.35f || p.SwordSlam > 0.05f))
            {
                float beamA = (p.SwordSlam > 0.05f ? 0.38f : 0.18f * p.SwordLift) * swordAlpha * flash;
                BrassDraw.RectScreen(sb, swordHiltPos.X - 12f * texel, swordHiltPos.Y + 24f * texel,
                    24f * texel, 128f * texel, BrassDraw.Additive(BrassPalette.ParryGold, beamA), texel);
            }

            DrawPair(sb, BrassEngraving.SkySword, swordHiltPos, new Vector2(28f, 34f), p.SpriteScale * 1.12f, swordRot,
                Color.White * swordAlpha, swordGlow);
        }

        // 3. Linked Armored Hands & Articulated 2-Bone Arms (Upper Arm + Rotating Elbow + Fluted Gauntlet)
        float l1 = 33f * texel;
        float l2 = 44f * texel;
        float phase4Prog = phase4
            ? 1f - MathHelper.Clamp(s.AnnihilationTicks / (float)Math.Max(1, s.AnnihilationMaxTicks), 0f, 1f)
            : 0f;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 shoulder = Snap(p.Chest + new Vector2(side * 58f * texel, -12f * texel), texel);

            // Compute expressive hand target depending on Sky-Sword choreography / Phase IV blade / recoil
            float swayX = MathF.Sin(time * 0.032f + side * 1.2f) * (4f * texel);
            float swayY = MathF.Cos(time * 0.041f + side) * (4f * texel);
            Vector2 hand;

            if (p.RecoilNorm > 0.15f)
            {
                // Flung wide on Parry Crack or Allied Broadside!
                hand = p.Chest + new Vector2(side * (96f + 16f * p.RecoilNorm) * texel, (-8f - 18f * p.RecoilNorm) * texel);
            }
            else if (p.SwordSlam > 0.01f)
            {
                // Driving the giant sword straight down!
                hand = new Vector2(
                    p.Chest.X + side * 14f * texel,
                    MathHelper.Lerp(swordHiltPos.Y, p.Chest.Y + 34f * texel, p.SwordSlam) + side * 4f * texel);
            }
            else if (p.SwordLift > 0.02f)
            {
                // Both linked armored gauntlets converging to clasp the crossguard & hilt!
                Vector2 idleHand = p.Chest + new Vector2(side * 90f * texel, 18f * texel);
                Vector2 gripHand = swordHiltPos + new Vector2(side * 12f * texel, (side > 0 ? 3f : -5f) * texel);
                hand = Vector2.Lerp(idleHand, gripHand, p.SwordLift);
            }
            else if (phase4)
            {
                // Gripping/driving the Descending Annihilation Blade downward in Phase IV!
                float bladeCrossY = MathHelper.Lerp(sunCenter.Y + sunR * 0.05f, p.Chest.Y + 26f * texel, phase4Prog);
                hand = new Vector2(p.Chest.X + side * 22f * texel + swayX * 0.35f, bladeCrossY + swayY * 0.35f);
            }
            else
            {
                // Heavy poised idle flanking the chest grille
                hand = p.Chest + new Vector2(side * 90f * texel + swayX, 18f * texel + swayY);
            }

            hand = Snap(hand, texel);
            // Bend elbows outward away from the chest for a commanding silhouette in every pose
            Vector2 elbow = Snap(SolveElbowOutward(shoulder, hand, l1, l2, side), texel);

            float upperRot = (elbow - shoulder).ToRotation();
            float foreRot = (hand - elbow).ToRotation();
            SpriteEffects upperFx = MathF.Cos(upperRot) < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;
            SpriteEffects foreFx = MathF.Cos(foreRot) < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;

            // Upper hydraulic iron-bronze arm
            DrawPair(sb, BrassEngraving.SkyUpperArm, shoulder, new Vector2(6f, 13f), p.SpriteScale, upperRot, bodyTint, glowTint, upperFx);
            // Animated elbow joint coupling
            DrawPair(sb, BrassEngraving.SkyElbow, elbow, new Vector2(12f, 12f), p.SpriteScale, (upperRot + foreRot) * 0.5f, bodyTint, glowTint);
            // Fluted vambrace + linked armored hand clasping inward
            DrawPair(sb, BrassEngraving.SkyGauntlet, elbow, new Vector2(6f, 16f), p.SpriteScale, foreRot, bodyTint, glowTint, foreFx);
        }
    }

    private static Vector2 SolveElbowOutward(Vector2 root, Vector2 target, float l1, float l2, int outwardSide)
    {
        Vector2 delta = target - root;
        float dist = delta.Length();
        float minDist = MathF.Abs(l1 - l2) + 2f;
        float maxDist = l1 + l2 - 1f;
        float clamped = MathHelper.Clamp(dist, minDist, maxDist);
        Vector2 dir = dist > 0.001f ? delta / dist : Vector2.UnitY;
        float a = (l1 * l1 - l2 * l2 + clamped * clamped) / (2f * clamped);
        float h = MathF.Sqrt(MathF.Max(0f, l1 * l1 - a * a));
        Vector2 perp = new(-dir.Y, dir.X);
        if (perp.X * outwardSide < 0f)
            perp = -perp;
        return root + dir * a + perp * h;
    }

    private static void DrawPhase4SkyTheater(
        SpriteBatch sb,
        Vector2 sunCenter,
        float sunR,
        in EnginePose pose,
        bool showEngine,
        bool hasEngraving,
        int w,
        int h,
        float k,
        float time,
        float texel,
        in BrassBattleState s)
    {
        float flash = BattleEffects.Flash;
        float progress = 1f - MathHelper.Clamp(s.AnnihilationTicks / (float)Math.Max(1, s.AnnihilationMaxTicks), 0f, 1f);

        // 1. Giant Descending Annihilation Execution Greatsword hanging through the Murdered Sun!
        // Visibly lowers as timer runs down, and jolts upward whenever Allied Gunline Broadside pushes it back!
        float tipY = MathHelper.Lerp(sunCenter.Y + sunR * 1.25f, h * 0.72f, progress);
        float swordScale = texel * MathHelper.Lerp(0.56f, 0.74f, progress);
        float bladeLenPx = 130f * (swordScale * 2f); // logical tip is 130 px below crossguard pivot (34 -> 164)
        Vector2 crossPos = Snap(new Vector2(sunCenter.X, tipY - bladeLenPx), texel);

        if (hasEngraving && BrassEngraving.SkySword.Valid)
        {
            if (!BattleEffects.Reduced)
            {
                Color aura = Color.Lerp(BrassPalette.SlagOrange, BrassPalette.BloodBright, progress);
                BrassDraw.RectScreen(sb, sunCenter.X - 10f * texel, MathF.Max(0f, crossPos.Y),
                    20f * texel, MathF.Max(texel, tipY - MathF.Max(0f, crossPos.Y)),
                    BrassDraw.Additive(aura, (0.20f + 0.22f * progress) * k * flash), texel);
            }

            Color bladeGlow = Color.Lerp(BrassPalette.SlagOrange, BrassPalette.ParryCore, 0.45f + 0.55f * progress)
                * (0.95f * k * flash);
            DrawPair(sb, BrassEngraving.SkySword, crossPos, new Vector2(28f, 34f), swordScale, 0f,
                Color.White * (0.96f * k), bladeGlow);
        }
        else
        {
            float topY = sunCenter.Y - sunR * 0.6f;
            float bladeW = texel * MathHelper.Lerp(10f, 20f, progress);
            Color edge = Color.Lerp(BrassPalette.SlagOrange, BrassPalette.BloodBright, progress);
            BrassDraw.RectScreen(sb, sunCenter.X - bladeW * 0.65f, topY, bladeW * 1.3f, tipY - topY, BrassPalette.Ink * (0.88f * k), texel);
            BrassDraw.RectScreen(sb, sunCenter.X - bladeW * 0.45f, topY, bladeW * 0.9f, tipY - topY, edge * (0.90f * k), texel);
        }

        // 2. Allied Imperial Reinforcement Signal Flares & Broadside Beams on both far horizons!
        if (s.GunlineDeploy > 0.05f)
        {
            float dep = s.GunlineDeploy;
            Vector2 strikeTarget = showEngine ? pose.Chest : sunCenter;
            for (int side = -1; side <= 1; side += 2)
            {
                float fx = w * (0.5f + side * 0.38f);
                float fy = h * 0.44f - MathF.Sin(time * 0.04f + side) * 14f;
                BrassDraw.LineScreen(sb, new Vector2(fx, h * 0.78f), new Vector2(fx, fy), texel * 2f,
                    BrassPalette.AllyCyan * (0.45f * dep * k), texel);
                BrassDraw.RectScreen(sb, fx - texel * 5f, fy - texel * 5f, texel * 10f, texel * 10f,
                    BrassPalette.Ink * (0.85f * dep * k), texel);
                BrassDraw.RectScreen(sb, fx - texel * 3.5f, fy - texel * 3.5f, texel * 7f, texel * 7f,
                    BrassPalette.ParryGold * (0.92f * dep * k * flash), texel);
                if (s.BroadsideFlashTick > 0)
                {
                    float bf = s.BroadsideFlashTick / 42f;
                    BrassDraw.LineScreen(sb, new Vector2(fx, h * 0.74f), strikeTarget, texel * 6f,
                        BrassPalette.Ink * (0.50f * bf * k), texel);
                    BrassDraw.LineScreen(sb, new Vector2(fx, h * 0.74f), strikeTarget, texel * 4f,
                        BrassPalette.AllyCyan * (0.78f * bf * k * flash), texel);
                    BrassDraw.LineScreen(sb, new Vector2(fx, h * 0.74f), strikeTarget, texel * 1.5f,
                        BrassPalette.ParryCore * (0.90f * bf * k * flash), texel);
                }
            }
        }
    }
}
