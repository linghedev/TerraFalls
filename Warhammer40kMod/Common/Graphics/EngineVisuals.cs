using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Graphics;

// Dedicated client-only visual and atmospheric helper for walkers and heavy fire support.
// Uses fixed-size struct pools (zero per-frame heap allocation) and 2x2 Terraria pixel snapping.
internal static class EngineEffects
{
    // Canonical rollback switch: set true to revert to minimal 1.0.0 geometric VFX.
    internal static bool LegacyEffects { get; set; }

    internal static string SafeText(string key, string zhFallback, string enFallback, params object[] args)
    {
        string full = Words.Root + key;
        if (Language.Exists(full)) return Language.GetTextValue(full, args);
        bool zh = Language.ActiveCulture?.Name?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true;
        string raw = zh ? zhFallback : enFallback;
        return args.Length > 0 ? string.Format(raw, args) : raw;
    }

    internal static Vector2 Snap2(Vector2 worldPos) =>
        new(MathF.Floor(worldPos.X * .5f) * 2f, MathF.Floor(worldPos.Y * .5f) * 2f);

    internal static void PixelBox(Vector2 worldCenter, int width, int height, Color color)
    {
        if (width <= 0 || height <= 0 || color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0) return;
        Vector2 p = Snap2(worldCenter) - Main.screenPosition;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, p, new Rectangle(0, 0, 1, 1), color, 0f,
            new Vector2(.5f, .5f), new Vector2(width, height), SpriteEffects.None);
    }

    internal static void PixelBeam(Vector2 from, Vector2 to, Color outer, Color core, float width, float opacity = 1f)
    {
        if (opacity <= .01f || width <= 0f) return;
        float flash = BattleEffects.Flash;
        // Soft outer sheath (additive alpha = 0), scaled by ReduceFlashes.
        BattleEffects.Line(from, to, new Color(outer.R, outer.G, outer.B, 0) * (.26f * opacity * flash), width * 1.9f);
        // Main crisp plasma/energy body.
        BattleEffects.Line(from, to, outer * opacity, width);
        // Inner hot core.
        if (width >= 3f)
            BattleEffects.Line(from, to, Color.Lerp(core, Color.White, .65f) * opacity, Math.Max(2f, width * .42f));
    }

    // Foreshortened elliptical ground ring for stomps, touchdowns, and orbital/airstrike craters.
    internal static void GroundEllipse(Vector2 center, float rx, float ry, Color color, float thickness = 3f, int edges = 24)
    {
        if (rx < 2f || edges < 6) return;
        Vector2 prev = center + new Vector2(rx, 0f);
        for (int i = 1; i <= edges; i++)
        {
            float a = MathHelper.TwoPi * i / edges;
            Vector2 next = center + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
            BattleEffects.Line(prev, next, color, thickness);
            prev = next;
        }
    }

    // Crisp angular muzzle flash + shock collar aligned exactly to firing direction.
    internal static void MuzzleFlash(Vector2 muzzle, Vector2 dir, Color outer, Color core, float length, float width, float intensity)
    {
        if (intensity <= .02f) return;
        float k = intensity * (BattleEffects.Reduced ? .65f : 1f);
        Vector2 perp = new(-dir.Y, dir.X);
        // Forward blast tongue.
        PixelBeam(muzzle, muzzle + dir * length, outer, core, width * .75f, k);
        // Cross-vent side jets (heavy imperial compensator vents).
        float wing = width * 1.35f;
        BattleEffects.Line(muzzle + dir * 4f - perp * wing, muzzle + dir * 4f + perp * wing,
            Color.Lerp(outer, core, .5f) * k, Math.Max(2f, width * .32f));
        // Diagonal flash barbs.
        Vector2 d1 = dir.RotatedBy(.48f);
        Vector2 d2 = dir.RotatedBy(-.48f);
        BattleEffects.Line(muzzle + dir * 2f, muzzle + d1 * (length * .55f), core * (k * .85f), 2f);
        BattleEffects.Line(muzzle + dir * 2f, muzzle + d2 * (length * .55f), core * (k * .85f), 2f);
        // Hot origin block snapped to 2x2 grid.
        PixelBox(muzzle + dir * 3f, (int)Math.Max(4, width), (int)Math.Max(4, width), core * k);
    }

    // Gothic military targeting bracket corners around a horizontal ground zone.
    internal static void GroundBrackets(Vector2 center, float halfWidth, float height, Color color, float thickness = 2f)
    {
        float arm = Math.Min(18f, halfWidth * .32f);
        Vector2 bl = center + new Vector2(-halfWidth, 0f);
        Vector2 br = center + new Vector2(halfWidth, 0f);
        // Left corner bracket.
        BattleEffects.Line(bl, bl + new Vector2(arm, 0f), color, thickness);
        BattleEffects.Line(bl, bl - new Vector2(0f, height), color, thickness);
        BattleEffects.Line(bl - new Vector2(0f, height), bl + new Vector2(arm * .65f, -height), color * .75f, thickness);
        // Right corner bracket.
        BattleEffects.Line(br, br - new Vector2(arm, 0f), color, thickness);
        BattleEffects.Line(br, br - new Vector2(0f, height), color, thickness);
        BattleEffects.Line(br - new Vector2(0f, height), br - new Vector2(arm * .65f, height), color * .75f, thickness);
    }

    // Spawn chunky pixel debris chunks, layered soot smoke plumes, ground scorch scars, and shock ripples.
    internal static void SpawnDebris(Vector2 origin, int count, float minSpeed, float maxSpeed, Color primary, Color hot, float upBias = -4.2f)
    {
        if (Main.dedServ || LegacyEffects || Main.LocalPlayer.DistanceSQ(origin) > 2200f * 2200f) return;
        EngineVisualsSystem.Current?.AddDebris(origin, count, minSpeed, maxSpeed, primary, hot, upBias);
    }

    internal static void SpawnSmoke(Vector2 origin, int count, float spreadX, float riseSpeed, Color dark, Color warm, float baseSize = 8f, int life = 44)
    {
        if (Main.dedServ || LegacyEffects || Main.LocalPlayer.DistanceSQ(origin) > 2200f * 2200f) return;
        EngineVisualsSystem.Current?.AddSmoke(origin, count, spreadX, riseSpeed, dark, warm, baseSize, life);
    }

    internal static void SpawnScorch(Vector2 groundCenter, float halfWidth, Color emberTint, int duration = 220)
    {
        if (Main.dedServ || LegacyEffects || Main.LocalPlayer.DistanceSQ(groundCenter) > 2400f * 2400f) return;
        EngineVisualsSystem.Current?.AddScorch(groundCenter, halfWidth, emberTint, duration);
    }

    internal static void SpawnShockwave(Vector2 center, float startR, float endR, Color outer, Color inner, int duration = 18, bool grounded = true)
    {
        if (Main.dedServ || LegacyEffects || Main.LocalPlayer.DistanceSQ(center) > 2400f * 2400f) return;
        EngineVisualsSystem.Current?.AddShockwave(center, startR, endR, outer, inner, duration, grounded);
    }

    internal static void PulseAmbient(Vector2 source, Color tint, float strength, float range = 1850f, int hold = 6, float decay = .90f)
    {
        if (Main.dedServ || LegacyEffects || Main.gameMenu) return;
        EngineVisualsSystem.Current?.PushAmbient(source, tint, strength, range, hold, decay);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class EngineVisualsSystem : ModSystem
{
    internal static EngineVisualsSystem Current { get; private set; }

    private struct DebrisChunk
    {
        public bool Active;
        public Vector2 Pos, Vel;
        public Color BaseColor, HotColor;
        public byte SizeW, SizeH, Bounces;
        public int Age, MaxAge;
    }

    private struct SmokePlume
    {
        public bool Active;
        public Vector2 Pos, Vel;
        public Color DarkColor, WarmColor;
        public float Size;
        public int Age, MaxAge;
    }

    private struct ScorchMark
    {
        public bool Active;
        public Vector2 Pos;
        public float HalfWidth;
        public Color EmberColor;
        public int Age, MaxAge;
    }

    private struct ShockRipple
    {
        public bool Active;
        public Vector2 Pos;
        public float StartR, EndR;
        public Color OuterColor, InnerColor;
        public int Age, MaxAge;
        public bool Grounded;
    }

    private const int MaxDebris = 96;
    private const int MaxSmoke = 56;
    private const int MaxScorch = 20;
    private const int MaxShock = 20;

    private readonly DebrisChunk[] _debris = new DebrisChunk[MaxDebris];
    private readonly SmokePlume[] _smoke = new SmokePlume[MaxSmoke];
    private readonly ScorchMark[] _scorch = new ScorchMark[MaxScorch];
    private readonly ShockRipple[] _shock = new ShockRipple[MaxShock];
    private int _debrisHead, _smokeHead, _scorchHead, _shockHead;

    private Color _ambientTint;
    private float _ambientStrength;
    private float _ambientDecay = .90f;
    private int _ambientHold;

    public override void Load() => Current = this;
    public override void Unload() { ClearAll(); Current = null; }
    public override void OnWorldUnload() => ClearAll();

    internal void ClearAll()
    {
        Array.Clear(_debris);
        Array.Clear(_smoke);
        Array.Clear(_scorch);
        Array.Clear(_shock);
        _ambientStrength = 0f;
        _ambientHold = 0;
    }

    internal void PushAmbient(Vector2 source, Color tint, float strength, float range, int hold, float decay)
    {
        if (!Main.LocalPlayer.active) return;
        float dist = Main.LocalPlayer.Distance(source);
        if (dist >= range) return;
        float falloff = 1f - dist / range;
        float cap = BattleEffects.Reduced ? .13f : .30f;
        float scaled = MathHelper.Clamp(strength * falloff * (BattleEffects.Reduced ? .48f : 1f), 0f, cap);
        if (scaled >= _ambientStrength * .8f)
        {
            _ambientTint = tint;
            _ambientStrength = Math.Max(_ambientStrength, scaled);
            _ambientHold = Math.Max(_ambientHold, hold);
            _ambientDecay = MathHelper.Clamp(decay, .80f, .97f);
        }
    }

    internal void AddDebris(Vector2 origin, int count, float minSpeed, float maxSpeed, Color primary, Color hot, float upBias)
    {
        int n = BattleEffects.Reduced ? Math.Max(2, count / 2) : count;
        for (int i = 0; i < n; i++)
        {
            float angle = Main.rand.NextFloat(-MathHelper.Pi + .18f, -.18f);
            float speed = Main.rand.NextFloat(minSpeed, maxSpeed);
            Vector2 vel = angle.ToRotationVector2() * speed + new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), upBias * Main.rand.NextFloat(.4f, 1.15f));
            bool wide = Main.rand.NextBool();
            _debris[_debrisHead] = new DebrisChunk
            {
                Active = true,
                Pos = origin + Main.rand.NextVector2Circular(12f, 6f),
                Vel = vel,
                BaseColor = primary,
                HotColor = hot,
                SizeW = (byte)(wide ? 4 : 2),
                SizeH = (byte)(Main.rand.NextBool(3) ? 4 : 2),
                Bounces = 0,
                Age = 0,
                MaxAge = Main.rand.Next(28, 56)
            };
            _debrisHead = (_debrisHead + 1) % MaxDebris;
        }
    }

    internal void AddSmoke(Vector2 origin, int count, float spreadX, float riseSpeed, Color dark, Color warm, float baseSize, int life)
    {
        int n = BattleEffects.Reduced ? Math.Max(1, count / 2) : count;
        for (int i = 0; i < n; i++)
        {
            float s = MathF.Max(4f, MathF.Round((baseSize * Main.rand.NextFloat(.75f, 1.35f)) * .5f) * 2f);
            _smoke[_smokeHead] = new SmokePlume
            {
                Active = true,
                Pos = origin + new Vector2(Main.rand.NextFloat(-spreadX, spreadX), Main.rand.NextFloat(-8f, 4f)),
                Vel = new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), -riseSpeed * Main.rand.NextFloat(.65f, 1.35f)),
                DarkColor = dark,
                WarmColor = warm,
                Size = s,
                Age = 0,
                MaxAge = (int)(life * Main.rand.NextFloat(.8f, 1.25f))
            };
            _smokeHead = (_smokeHead + 1) % MaxSmoke;
        }
    }

    internal void AddScorch(Vector2 groundCenter, float halfWidth, Color emberTint, int duration)
    {
        _scorch[_scorchHead] = new ScorchMark
        {
            Active = true,
            Pos = groundCenter,
            HalfWidth = halfWidth,
            EmberColor = emberTint,
            Age = 0,
            MaxAge = duration
        };
        _scorchHead = (_scorchHead + 1) % MaxScorch;
    }

    internal void AddShockwave(Vector2 center, float startR, float endR, Color outer, Color inner, int duration, bool grounded)
    {
        _shock[_shockHead] = new ShockRipple
        {
            Active = true,
            Pos = center,
            StartR = startR,
            EndR = endR,
            OuterColor = outer,
            InnerColor = inner,
            Age = 0,
            MaxAge = Math.Max(6, duration),
            Grounded = grounded
        };
        _shockHead = (_shockHead + 1) % MaxShock;
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (Main.gameMenu || _ambientStrength <= .004f) return;
        float k = _ambientStrength;
        tileColor = Color.Lerp(tileColor, Color.Lerp(tileColor, _ambientTint, .62f), k);
        backgroundColor = Color.Lerp(backgroundColor, _ambientTint, k * 1.15f);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) { ClearAll(); return; }
        if (Main.gamePaused) return;

        if (_ambientStrength > 0f)
        {
            if (_ambientHold > 0) _ambientHold--;
            else _ambientStrength *= _ambientDecay;
            if (_ambientStrength < .004f) _ambientStrength = 0f;
        }

        for (int i = 0; i < MaxDebris; i++)
        {
            ref var c = ref _debris[i];
            if (!c.Active) continue;
            if (++c.Age >= c.MaxAge) { c.Active = false; continue; }
            c.Vel.Y = Math.Min(11f, c.Vel.Y + .32f);
            Vector2 next = c.Pos + c.Vel;
            // Bounce off solid tiles without ever modifying terrain.
            if (Collision.SolidCollision(next - new Vector2(2f, 2f), 4, 4))
            {
                if (c.Bounces < 2)
                {
                    c.Bounces++;
                    if (Collision.SolidCollision(new Vector2(c.Pos.X, next.Y) - new Vector2(2f, 2f), 4, 4))
                        c.Vel.Y *= -.42f;
                    else
                        c.Vel.X *= -.5f;
                    c.Vel.X *= .72f;
                }
                else
                {
                    c.Vel *= .4f;
                }
            }
            else
            {
                c.Pos = next;
            }
        }

        for (int i = 0; i < MaxSmoke; i++)
        {
            ref var s = ref _smoke[i];
            if (!s.Active) continue;
            if (++s.Age >= s.MaxAge) { s.Active = false; continue; }
            s.Pos += s.Vel;
            s.Vel.X *= .96f;
            s.Vel.Y *= .975f;
            s.Size += .14f;
        }

        for (int i = 0; i < MaxScorch; i++)
        {
            ref var m = ref _scorch[i];
            if (!m.Active) continue;
            if (++m.Age >= m.MaxAge) m.Active = false;
        }

        for (int i = 0; i < MaxShock; i++)
        {
            ref var r = ref _shock[i];
            if (!r.Active) continue;
            if (++r.Age >= r.MaxAge) r.Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.gameMenu || EngineEffects.LegacyEffects) return;
        bool any = false;
        for (int i = 0; i < MaxScorch && !any; i++) if (_scorch[i].Active) any = true;
        for (int i = 0; i < MaxSmoke && !any; i++) if (_smoke[i].Active) any = true;
        for (int i = 0; i < MaxDebris && !any; i++) if (_debris[i].Active) any = true;
        for (int i = 0; i < MaxShock && !any; i++) if (_shock[i].Active) any = true;
        if (!any) return;

        var sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
            RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            // 1. Ground scorch marks & pixel-stepped cooling ember fissures.
            for (int i = 0; i < MaxScorch; i++)
            {
                ref readonly var m = ref _scorch[i];
                if (!m.Active) continue;
                float life = 1f - m.Age / (float)m.MaxAge;
                float sootAlpha = MathHelper.Clamp(life * 1.35f, 0f, .80f);
                float emberAlpha = MathHelper.Clamp((life - .24f) / .76f, 0f, 1f) * BattleEffects.Flash;
                int w = Math.Max(8, ((int)(m.HalfWidth * 2f) / 2) * 2);
                int wMid = Math.Max(6, ((int)(w * .78f) / 2) * 2);
                int wCore = Math.Max(4, ((int)(w * .48f) / 2) * 2);
                EngineEffects.PixelBox(m.Pos - new Vector2(0f, 1f), w, 4, new Color(18, 16, 24) * (sootAlpha * .82f));
                EngineEffects.PixelBox(m.Pos - new Vector2(0f, 2f), wMid, 4, new Color(10, 12, 18) * sootAlpha);
                EngineEffects.PixelBox(m.Pos - new Vector2(0f, 3f), wCore, 2, new Color(8, 10, 16) * (sootAlpha * .9f));
                if (emberAlpha > .04f)
                {
                    float coolShift = MathHelper.Clamp(1f - life, 0f, 1f);
                    Color fissureCol = Color.Lerp(m.EmberColor, new Color(255, 148, 62), coolShift * .45f);
                    int glowW = Math.Max(4, ((int)(w * .62f * (.55f + .45f * emberAlpha)) / 2) * 2);
                    EngineEffects.PixelBox(m.Pos - new Vector2(0f, 2f), glowW, 4,
                        new Color(fissureCol.R, fissureCol.G, fissureCol.B, 0) * (emberAlpha * .32f));
                    // 3 stepped cooling crack segments across the crater floor.
                    for (int seg = -1; seg <= 1; seg++)
                    {
                        float offX = seg * (w * .24f) + ((i * 7 + seg * 5) % 3 - 1) * 2f;
                        int segW = Math.Max(4, ((int)(w * (seg == 0 ? .24f : .16f)) / 2) * 2);
                        EngineEffects.PixelBox(m.Pos + new Vector2(offX, seg == 0 ? -2f : -1f), segW, 2,
                            fissureCol * (emberAlpha * (seg == 0 ? .95f : .72f)));
                    }
                }
            }

            // 2. Layered pixel soot & ash smoke plumes.
            for (int i = 0; i < MaxSmoke; i++)
            {
                ref readonly var s = ref _smoke[i];
                if (!s.Active) continue;
                float t = s.Age / (float)s.MaxAge;
                float fade = MathF.Sin(MathHelper.Clamp(t, 0f, 1f) * MathHelper.Pi);
                float warm = MathHelper.Clamp(1f - t * 2.6f, 0f, 1f);
                Color col = Color.Lerp(s.DarkColor, s.WarmColor, warm * .75f) * (fade * .78f);
                int sz = Math.Max(4, ((int)s.Size / 2) * 2);
                EngineEffects.PixelBox(s.Pos, sz, sz, col);
                // Crisp darker top-left edge for 2x2 pixel volume.
                if (sz >= 8)
                    EngineEffects.PixelBox(s.Pos + new Vector2(2f, 2f), sz - 4, sz - 4, s.DarkColor * (fade * .45f));
            }

            // 3. Expanding shockwave collars.
            for (int i = 0; i < MaxShock; i++)
            {
                ref readonly var r = ref _shock[i];
                if (!r.Active) continue;
                float t = r.Age / (float)r.MaxAge;
                float ease = 1f - MathF.Pow(1f - t, 2.2f);
                float fade = (1f - t) * (BattleEffects.Reduced ? .68f : 1f);
                float radius = MathHelper.Lerp(r.StartR, r.EndR, ease);
                float thick = MathHelper.Lerp(6f, 2f, t);
                if (r.Grounded)
                {
                    EngineEffects.GroundEllipse(r.Pos - Vector2.UnitY * 4f, radius, radius * .26f, r.OuterColor * fade, thick, 24);
                    EngineEffects.GroundEllipse(r.Pos - Vector2.UnitY * 4f, radius * .72f, radius * .19f, r.InnerColor * (fade * .85f), Math.Max(2f, thick * .5f), 20);
                }
                else
                {
                    BattleEffects.Ring(r.Pos, radius, r.OuterColor * fade, thick, 26);
                    BattleEffects.Ring(r.Pos, radius * .7f, r.InnerColor * (fade * .8f), Math.Max(2f, thick * .5f), 20);
                }
            }

            // 4. Bouncing shrapnel / rock / ember debris chunks.
            for (int i = 0; i < MaxDebris; i++)
            {
                ref readonly var c = ref _debris[i];
                if (!c.Active) continue;
                float t = c.Age / (float)c.MaxAge;
                float fade = MathHelper.Clamp((1f - t) * 2.2f, 0f, 1f);
                float glow = MathHelper.Clamp(1f - t * 2.2f, 0f, 1f);
                Color col = Color.Lerp(c.BaseColor, c.HotColor, glow * .85f) * fade;
                EngineEffects.PixelBox(c.Pos, c.SizeW, c.SizeH, col);
            }
        }
        finally
        {
            sb.End();
        }
    }
}
