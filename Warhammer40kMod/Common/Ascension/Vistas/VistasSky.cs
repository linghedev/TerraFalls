using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Low-priority biome-level scene effect binding VistasSky when the local player explores
/// near one of the 5 real landmarks. Always yields to Event/Boss skies and never alters music.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class VistasScene : ModSceneEffect
{
    internal const string SkyKey = "Warhammer40kMod:VistasSky";
    private static VistasSky _sky;

    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeMedium;
    public override int Music => -1;

    internal static void ResetSky() => _sky?.Reset();

    public override void Load()
    {
        if (Main.dedServ) return;
        _sky = new VistasSky();
        SkyManager.Instance[SkyKey] = _sky;
    }

    public override void Unload()
    {
        _sky?.Reset();
        _sky = null;
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || Main.gameMenu || player.whoAmI != Main.myPlayer)
            return false;
        if (!VistasOptions.SkyEnabled)
            return false;
        if (VistasSystem.IsHeavySkyConflict())
            return false;

        return VistasSystem.Runtime.ActiveWeight > 0.02f;
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || _sky == null)
            return;

        bool wanted = isActive && VistasOptions.SkyEnabled;
        if (wanted == _sky.Requested) return;
        if (wanted) SkyManager.Instance.Activate(SkyKey, player.Center);
        else SkyManager.Instance.Deactivate(SkyKey);
    }
}

/// <summary>
/// Softly transitioning 2x2 pixel-stepped landmark sky backdrop and distant parallax architecture.
/// Draws inside Terraria's sky SpriteBatch at depth 6.2f without ever calling Begin/End.
/// </summary>
internal sealed class VistasSky : CustomSky
{
    private bool _active;
    private float _presence;

    internal bool Requested => _active;

    public override void Activate(Vector2 position, params object[] args) => _active = true;
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; _presence = 0f; }
    public override bool IsActive() => _active || _presence > 0.002f;

    public override float GetCloudAlpha()
    {
        float calm = VistasSystem.Runtime.BattleCalm;
        float k = _presence * VistasSystem.Runtime.ActiveWeight * VistasOptions.IntensityScale * calm;
        return 1f - 0.36f * MathHelper.Clamp(k, 0f, 1f);
    }

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu || !VistasOptions.SkyEnabled || VistasSystem.IsHeavySkyConflict())
        {
            _active = false;
            _presence = MathHelper.Clamp(_presence - 0.035f, 0f, 1f);
            if (_presence <= 0.002f) Reset();
            return;
        }

        if (!Main.gamePaused)
            _presence = MathHelper.Clamp(_presence + (_active ? 0.018f : -0.016f), 0f, 1f);

        if (!_active && _presence <= 0.002f)
            Reset();
    }

    public override void Draw(SpriteBatch sb, float minDepth, float maxDepth)
    {
        if (Main.gameMenu || _presence <= 0.002f || !VistasOptions.SkyEnabled)
            return;
        if (VistasSystem.IsHeavySkyConflict())
            return;

        // Draw behind tiles/walls and behind battle skies (0.15f), ahead of far skybox.
        const float depth = 6.2f;
        if (minDepth > depth || maxDepth <= depth)
            return;

        VistasRuntime rt = VistasSystem.Runtime;
        float baseK = _presence * VistasOptions.IntensityScale * rt.BattleCalm;
        if (baseK <= 0.01f)
            return;

        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 64 || h < 64) return;

        bool low = VistasOptions.LowEffects;
        float time = rt.AnimTick * 0.025f;
        float scroll = Main.screenPosition.X * 0.09f;

        for (int s = 0; s < Conquest.Sites; s++)
        {
            float sw = rt.SiteWeights[s];
            if (sw <= 0.015f) continue;

            float k = MathHelper.Clamp(sw * baseK, 0f, 1f);
            DrawLandmarkHorizon(sb, s, w, h, k, scroll, time, low);
        }
    }

    private static void DrawLandmarkHorizon(SpriteBatch sb, int site, int w, int h, float k, float scroll, float time, bool low)
    {
        ref readonly VistasTheme theme = ref VistasPalette.Get(site);
        int horizonY = VistasDraw.Snap2((int)(h * 0.66f));

        // 5 clean stepped atmosphere bands (no noisy 1px gradients)
        int bandH = Math.Max(8, VistasDraw.Snap2(horizonY / 5));
        VistasDraw.ScreenRect(sb, 0, 0, w, bandH, theme.SkyTop * (0.48f * k));
        VistasDraw.ScreenRect(sb, 0, bandH, w, bandH, Color.Lerp(theme.SkyTop, theme.SkyMid, 0.55f) * (0.44f * k));
        VistasDraw.ScreenRect(sb, 0, bandH * 2, w, bandH, theme.SkyMid * (0.42f * k));
        VistasDraw.ScreenRect(sb, 0, bandH * 3, w, bandH, Color.Lerp(theme.SkyMid, theme.SkyHorizon, 0.55f) * (0.36f * k));
        VistasDraw.ScreenRect(sb, 0, bandH * 4, w, Math.Max(12, horizonY - bandH * 4 + 28), theme.SkyHorizon * (0.32f * k));

        // Subtle hot-accent horizon rim strip
        VistasDraw.ScreenRect(sb, 0, horizonY - 4, w, 4, VistasDraw.Additive(theme.Accent, (low ? 0.10f : 0.18f) * k));

        switch (site)
        {
            case 0:
                DrawCitySkyline(sb, in theme, w, h, horizonY, k, scroll, time, low);
                break;
            case 1:
                DrawCathedralSkyline(sb, in theme, w, h, horizonY, k, scroll, time, low);
                break;
            case 2:
                DrawWorksSkyline(sb, in theme, w, h, horizonY, k, scroll, time, low);
                break;
            case 3:
                DrawHiveSkyline(sb, in theme, w, h, horizonY, k, scroll, time, low);
                break;
            default:
                DrawTombSkyline(sb, in theme, w, h, horizonY, k, scroll, time, low);
                break;
        }
    }

    private static void DrawCitySkyline(SpriteBatch sb, in VistasTheme t, int w, int h, int baseY, float k, float scroll, float time, bool low)
    {
        Color dark = t.Ink * (0.78f * k);
        Color body = t.Shadow * (0.82f * k);
        Color rim = t.Lit * (0.48f * k);
        Color lamp = t.Accent * (0.68f * k);

        int spacing = 124;
        int offset = ((int)(scroll * 0.7f) % spacing + spacing) % spacing;
        int count = w / spacing + 3;

        for (int i = -1; i < count; i++)
        {
            int idx = (int)MathF.Floor(scroll * 0.7f / spacing) + i;
            int bx = VistasDraw.Snap2(i * spacing - offset + 40);
            float hRand = VistasDraw.Hash(idx * 37 + 11);
            int bw = VistasDraw.Snap2(54 + (int)(hRand * 34));
            int bh = VistasDraw.Snap2(76 + (int)(VistasDraw.Hash(idx * 53 + 7) * 86));
            int kind = Math.Abs(idx) % 4;

            // Arched viaduct linking adjacent towers
            if ((idx & 1) == 0)
            {
                int vy = baseY - 46;
                VistasDraw.ScreenRect(sb, bx + bw / 2, vy, spacing - bw / 2 + 8, 6, dark);
                VistasDraw.ScreenRect(sb, bx + bw / 2, vy, spacing - bw / 2 + 8, 2, rim * 0.7f);
            }

            // Main gothic tower mass
            VistasDraw.ScreenRect(sb, bx - bw / 2, baseY - bh, bw, bh + h - baseY, dark);
            VistasDraw.ScreenRect(sb, bx - bw / 2 + 4, baseY - bh + 4, bw - 10, bh - 4, body);
            VistasDraw.ScreenRect(sb, bx + bw / 2 - 4, baseY - bh + 4, 2, bh - 6, rim);

            int roofY = baseY - bh;
            if (kind == 0) // Needle cathedral spire
            {
                for (int step = 0; step < 5; step++)
                {
                    int sw = (int)Math.Max(4, VistasDraw.Snap2(bw * (0.66f - step * 0.13f)));
                    VistasDraw.ScreenRect(sb, bx - sw / 2, roofY - (step + 1) * 8, sw, 8, dark);
                }
                VistasDraw.ScreenRect(sb, bx - 1, roofY - 52, 2, 14, rim);
            }
            else if (kind == 1) // Crow-stepped gable
            {
                for (int step = 0; step < 3; step++)
                {
                    int sw = (int)Math.Max(10, VistasDraw.Snap2(bw * (0.9f - step * 0.24f)));
                    VistasDraw.ScreenRect(sb, bx - sw / 2, roofY - (step + 1) * 6, sw, 6, body);
                }
            }
            else if (kind == 2) // Twin belfry turrets
            {
                VistasDraw.ScreenRect(sb, bx - bw / 2, roofY - 22, 14, 22, dark);
                VistasDraw.ScreenRect(sb, bx + bw / 2 - 14, roofY - 22, 14, 22, dark);
                VistasDraw.ScreenRect(sb, bx - bw / 2 + 4, roofY - 32, 6, 10, dark);
                VistasDraw.ScreenRect(sb, bx + bw / 2 - 10, roofY - 32, 6, 10, dark);
            }
            else // Pitched mansard roof
            {
                VistasDraw.ScreenRect(sb, bx - bw / 2 + 6, roofY - 12, bw - 12, 12, body);
                VistasDraw.ScreenRect(sb, bx - bw / 2 + 14, roofY - 20, bw - 28, 8, dark);
            }

            // Lit gothic lancet windows
            int cols = bw >= 72 ? 3 : 2;
            for (int c = 0; c < cols; c++)
            {
                if (VistasDraw.Hash(idx * 91 + c * 17) < 0.32f) continue;
                int wx = VistasDraw.Snap2(bx - bw / 2 + 12 + c * ((bw - 24) / Math.Max(1, cols - 1)));
                int wy = VistasDraw.Snap2(baseY - bh + 22 + (c % 2) * 16);
                float flicker = low ? 0.82f : 0.72f + 0.28f * MathF.Sin(time * 2.1f + idx + c * 3.1f);
                VistasDraw.ScreenRect(sb, wx, wy, 4, 8, lamp * flicker);
            }
        }

        // Distant slanted gothic rain sheets in sky space
        int sheets = low ? 14 : 34;
        Color rainCol = t.Secondary * (0.20f * k);
        for (int i = 0; i < sheets; i++)
        {
            float fx = VistasDraw.Frac(i * 0.61803f - (scroll * 0.22f + time * 18f) / Math.Max(320, w));
            float fy = VistasDraw.Frac(i * 0.3717f + time * (0.55f + (i % 3) * 0.14f));
            Vector2 p = new(fx * w, fy * (baseY + 20));
            VistasDraw.ScreenLine(sb, p, p + new Vector2(-10f, 26f), rainCol, 2f);
        }
    }

    private static void DrawCathedralSkyline(SpriteBatch sb, in VistasTheme t, int w, int h, int baseY, float k, float scroll, float time, bool low)
    {
        Color dark = t.Ink * (0.72f * k);
        Color body = t.Shadow * (0.80f * k);
        Color stone = t.Mid * (0.64f * k);
        Color gold = t.Accent * (0.65f * k);
        Color rose = t.Secondary * (0.52f * k);

        // Soft diagonal cathedral skylight shafts descending behind the distant nave
        int rays = low ? 3 : 5;
        for (int i = 0; i < rays; i++)
        {
            float sway = low ? 0f : MathF.Sin(time * 0.45f + i * 1.3f) * 0.16f;
            float rx = w * (0.14f + i * 0.18f) - (scroll * 0.18f % 160f);
            float alpha = (0.09f + sway * 0.04f) * k;
            int steps = 9;
            for (int st = 0; st < steps; st++)
            {
                float frac = st / (float)steps;
                int sy = VistasDraw.Snap2((int)(frac * (baseY + 30)));
                int sx = VistasDraw.Snap2((int)(rx + frac * 116f));
                int rw = VistasDraw.Snap2((int)(28 + frac * 34));
                VistasDraw.ScreenRect(sb, sx, sy, rw, Math.Max(8, baseY / steps + 6), VistasDraw.Additive(t.Accent, alpha * (1f - frac * 0.42f)));
            }
        }

        // Repeating vaulted basilica silhouette
        int span = 280;
        int off = ((int)(scroll * 0.55f) % span + span) % span;
        int count = w / span + 3;

        for (int i = -1; i < count; i++)
        {
            int cx = VistasDraw.Snap2(i * span - off + 130);
            int naveW = 148;
            int naveH = 114;

            // Main nave & side flying buttresses
            VistasDraw.ScreenRect(sb, cx - naveW / 2, baseY - naveH, naveW, naveH + h - baseY, dark);
            VistasDraw.ScreenRect(sb, cx - naveW / 2 + 6, baseY - naveH + 6, naveW - 12, naveH - 6, body);
            for (int side = -1; side <= 1; side += 2)
            {
                int bx = cx + side * (naveW / 2 + 12);
                VistasDraw.ScreenRect(sb, bx - 8, baseY - 76, 16, 76 + h - baseY, dark);
                VistasDraw.ScreenRect(sb, cx + side * (naveW / 2) - (side < 0 ? 12 : 0), baseY - 68, 12, 6, stone);

                // Twin soaring cathedral spires
                int tx = cx + side * 56;
                VistasDraw.ScreenRect(sb, tx - 14, baseY - 154, 28, 44, dark);
                VistasDraw.ScreenRect(sb, tx - 10, baseY - 178, 20, 24, body);
                VistasDraw.ScreenRect(sb, tx - 4, baseY - 208, 8, 30, dark);
                VistasDraw.ScreenRect(sb, tx - 1, baseY - 224, 2, 16, gold);
                VistasDraw.ScreenRect(sb, tx - 5, baseY - 218, 10, 2, gold);
            }

            // Central peaked pediment & stained-glass rose window
            VistasDraw.ScreenRect(sb, cx - 34, baseY - 130, 68, 16, body);
            VistasDraw.ScreenRect(sb, cx - 20, baseY - 144, 40, 14, dark);
            VistasDraw.ScreenRect(sb, cx - 14, baseY - 98, 28, 28, dark);
            VistasDraw.ScreenRect(sb, cx - 10, baseY - 94, 20, 20, rose * (0.72f + (low ? 0f : 0.16f * MathF.Sin(time + i))));
            VistasDraw.ScreenRect(sb, cx - 2, baseY - 94, 4, 20, gold);
            VistasDraw.ScreenRect(sb, cx - 10, baseY - 86, 20, 4, gold);
            VistasDraw.ScreenRect(sb, cx - 4, baseY - 88, 8, 8, gold);
        }
    }

    private static void DrawWorksSkyline(SpriteBatch sb, in VistasTheme t, int w, int h, int baseY, float k, float scroll, float time, bool low)
    {
        Color dark = t.Ink * (0.82f * k);
        Color iron = t.Shadow * (0.86f * k);
        Color rust = t.Mid * (0.68f * k);
        Color steam = t.Secondary * (0.28f * k);
        Color forge = t.Accent * (0.62f * k);

        int span = 220;
        int off = ((int)(scroll * 0.65f) % span + span) % span;
        int count = w / span + 3;

        for (int i = -1; i < count; i++)
        {
            int idx = (int)MathF.Floor(scroll * 0.65f / span) + i;
            int bx = VistasDraw.Snap2(i * span - off + 90);

            // Sawtooth foundry hall
            VistasDraw.ScreenRect(sb, bx - 72, baseY - 78, 144, 78 + h - baseY, dark);
            VistasDraw.ScreenRect(sb, bx - 68, baseY - 74, 136, 70, iron);
            for (int tooth = 0; tooth < 3; tooth++)
            {
                int tx = bx - 68 + tooth * 44;
                VistasDraw.ScreenRect(sb, tx, baseY - 90, 34, 12, iron);
                VistasDraw.ScreenRect(sb, tx, baseY - 96, 18, 6, rust);
            }

            // Warm furnace slit glow along foundry base
            float pulse = low ? 0.8f : 0.68f + 0.32f * MathF.Sin(time * 1.4f + idx * 1.7f);
            VistasDraw.ScreenRect(sb, bx - 44, baseY - 30, 26, 8, forge * pulse);
            VistasDraw.ScreenRect(sb, bx + 16, baseY - 30, 26, 8, forge * (0.85f * pulse));

            // Tall riveted smokestack + rising stepped steam plume
            int stX = bx - 48;
            VistasDraw.ScreenRect(sb, stX - 8, baseY - 164, 16, 86, dark);
            VistasDraw.ScreenRect(sb, stX - 4, baseY - 164, 6, 86, rust);
            VistasDraw.ScreenRect(sb, stX - 10, baseY - 168, 20, 6, dark);

            int puffs = low ? 2 : 4;
            for (int p = 0; p < puffs; p++)
            {
                float cyc = VistasDraw.Frac(time * 0.14f + p / (float)puffs + VistasDraw.Hash(idx * 29));
                int px = VistasDraw.Snap2((int)(stX + cyc * 58f));
                int py = VistasDraw.Snap2((int)(baseY - 172 - cyc * 66f));
                int pw = VistasDraw.Snap2((int)(14 + cyc * 24));
                int ph = VistasDraw.Snap2((int)(10 + cyc * 14));
                VistasDraw.ScreenRect(sb, px - pw / 2, py - ph / 2, pw, ph, steam * (1f - cyc));
            }

            // Silhouetted overhead industrial gantry crane
            if ((idx & 1) == 0)
            {
                int cx = bx + 44;
                VistasDraw.ScreenRect(sb, cx - 6, baseY - 186, 12, 110, dark);
                VistasDraw.ScreenRect(sb, cx - 54, baseY - 188, 128, 8, dark);
                VistasDraw.ScreenRect(sb, cx - 54, baseY - 188, 128, 2, rust);
                // Counterweight & gently swaying crane hook cable
                VistasDraw.ScreenRect(sb, cx - 52, baseY - 180, 18, 12, iron);
                float sway = low ? 0f : MathF.Sin(time * 0.7f + idx) * 6f;
                int hookX = VistasDraw.Snap2((int)(cx + 52 + sway));
                VistasDraw.ScreenLine(sb, new Vector2(cx + 52, baseY - 180), new Vector2(hookX, baseY - 128), dark, 2f);
                VistasDraw.ScreenRect(sb, hookX - 4, baseY - 128, 8, 8, rust);
            }
        }
    }

    private static void DrawHiveSkyline(SpriteBatch sb, in VistasTheme t, int w, int h, int baseY, float k, float scroll, float time, bool low)
    {
        Color dark = t.Ink * (0.78f * k);
        Color chitin = t.Shadow * (0.84f * k);
        Color ridge = t.Mid * (0.64f * k);
        Color spore = t.Accent * (0.56f * k);
        Color mist = t.Secondary * (0.22f * k);

        int span = 180;
        int off = ((int)(scroll * 0.5f) % span + span) % span;
        int count = w / span + 3;

        for (int i = -1; i < count; i++)
        {
            int idx = (int)MathF.Floor(scroll * 0.5f / span) + i;
            int bx = VistasDraw.Snap2(i * span - off + 80);
            int spireH = VistasDraw.Snap2(96 + (int)(VistasDraw.Hash(idx * 41 + 3) * 76));

            // Stepped tapering chitinous spire-vent
            for (int seg = 0; seg < 6; seg++)
            {
                float frac = seg / 5f;
                int sw = (int)Math.Max(10, VistasDraw.Snap2(54 * (1f - frac * 0.65f)));
                int curve = VistasDraw.Snap2((int)(MathF.Sin(frac * 2.2f + idx) * 10f));
                int sy = baseY - (seg + 1) * (spireH / 6);
                VistasDraw.ScreenRect(sb, bx + curve - sw / 2, sy, sw, spireH / 6 + 4, dark);
                VistasDraw.ScreenRect(sb, bx + curve - sw / 2 + 4, sy + 2, Math.Max(4, sw - 10), spireH / 6, chitin);
                if (seg % 2 == 1)
                    VistasDraw.ScreenRect(sb, bx + curve - sw / 2 - 4, sy + 2, sw + 8, 4, ridge);
            }

            // Bioluminescent spore crown & rising mist
            float pulse = low ? 0.72f : 0.62f + 0.38f * MathF.Sin(time * 1.1f + idx * 1.9f);
            int topX = bx + VistasDraw.Snap2((int)(MathF.Sin(2.2f + idx) * 10f));
            int topY = baseY - spireH;
            VistasDraw.ScreenRect(sb, topX - 8, topY - 6, 16, 6, spore * pulse);
            if (!low)
                VistasDraw.ScreenRect(sb, topX - 18, topY - 18, 36, 12, VistasDraw.Additive(t.Secondary, 0.14f * k * pulse));
            VistasDraw.ScreenRect(sb, bx - 48, baseY - 22, 96, 12, mist * pulse);
        }
    }

    private static void DrawTombSkyline(SpriteBatch sb, in VistasTheme t, int w, int h, int baseY, float k, float scroll, float time, bool low)
    {
        Color dark = t.Ink * (0.82f * k);
        Color obsidian = t.Shadow * (0.86f * k);
        Color edge = t.Mid * (0.68f * k);
        Color emerald = t.Accent * (0.68f * k);

        int span = 210;
        int off = ((int)(scroll * 0.45f) % span + span) % span;
        int count = w / span + 3;

        for (int i = -1; i < count; i++)
        {
            int idx = (int)MathF.Floor(scroll * 0.45f / span) + i;
            int bx = VistasDraw.Snap2(i * span - off + 96);
            int mh = VistasDraw.Snap2(110 + (int)(VistasDraw.Hash(idx * 67 + 5) * 72));
            int mw = VistasDraw.Snap2(46 + (idx & 1) * 18);

            // Stepped obsidian monolith body
            VistasDraw.ScreenRect(sb, bx - mw / 2, baseY - mh, mw, mh + h - baseY, dark);
            VistasDraw.ScreenRect(sb, bx - mw / 2 + 4, baseY - mh + 4, mw - 8, mh - 4, obsidian);
            VistasDraw.ScreenRect(sb, bx - mw / 2, baseY - mh, mw, 2, edge);

            // Floating beveled obelisk capstone bobbing calmly
            int bob = low ? 0 : VistasDraw.Snap2((int)(MathF.Sin(time * 0.9f + idx * 1.4f) * 4f));
            int capY = baseY - mh - 24 + bob;
            VistasDraw.ScreenRect(sb, bx - 14, capY, 28, 12, dark);
            VistasDraw.ScreenRect(sb, bx - 10, capY - 8, 20, 8, obsidian);
            VistasDraw.ScreenRect(sb, bx - 4, capY - 14, 8, 6, edge);

            // Inlaid vertical emerald gauss conduit + geometric circuit notches
            float pulse = low ? 0.78f : 0.66f + 0.34f * MathF.Sin(time * 1.3f + idx * 2.1f);
            VistasDraw.ScreenRect(sb, bx - 2, baseY - mh + 12, 4, mh - 20, emerald * pulse);
            VistasDraw.ScreenRect(sb, bx - 10, baseY - mh + 34, 20, 2, emerald * (0.75f * pulse));
            VistasDraw.ScreenRect(sb, bx - 8, baseY - mh + 66, 16, 2, emerald * (0.65f * pulse));
            if (!low)
                VistasDraw.ScreenRect(sb, bx - 4, capY + 12, 8, 12 - bob, VistasDraw.Additive(t.Accent, 0.22f * k * pulse));
        }
    }
}
