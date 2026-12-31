using System;
using System.ComponentModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Warhammer40kMod.Common.Graphics;

public sealed class BattleOptions : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [Range(0, 100), DefaultValue(65)] public int CameraImpulse = 65;
    [DefaultValue(false)] public bool ReduceFlashes;
    [DefaultValue(true)] public bool ShowBattleSky = true;
    [DefaultValue(true)] public bool ShowCampaignGuide = true;
    [DefaultValue(true)] public bool ShowBossCues = true;
}

public sealed class ImpactCamera : ModPlayer
{
    private float _impulse;
    internal void Add(float strength) => _impulse = Math.Clamp(Math.Max(_impulse, strength), 0, 10);

    public override void ModifyScreenPosition()
    {
        if (_impulse < .3f || Main.gamePaused) return;
        float a = Main.GameUpdateCount * 2.4f;
        Main.screenPosition += new Vector2(MathF.Cos(a), MathF.Sin(a * 1.5f)) * _impulse;
    }

    public override void PostUpdate() => _impulse *= .78f;
    public override void OnEnterWorld() => _impulse = 0;
}

internal static class BattleEffects
{
    internal static BattleOptions Options => ModContent.GetInstance<BattleOptions>();
    internal static bool Reduced => !Main.dedServ && Options.ReduceFlashes;
    internal static float Flash => Reduced ? .43f : 1f;

    internal static void Kick(Vector2 source, float amount, float range = 650)
    {
        if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active || Options.CameraImpulse == 0) return;
        float falloff = 1 - MathHelper.Clamp(Main.LocalPlayer.Distance(source) / range, 0, 1);
        Main.LocalPlayer.GetModPlayer<ImpactCamera>().Add(amount * falloff * Options.CameraImpulse / 100);
    }

    internal static void Play(string cue, Vector2 at, float volume = .7f, float pitch = 0, int limit = 3)
    {
        if (Main.dedServ || Main.gameMenu) return;
        SoundEngine.PlaySound(new SoundStyle("Warhammer40kMod/Assets/Sounds/" + cue) {
            Volume = volume, Pitch = pitch, PitchVariance = .075f, MaxInstances = limit
        }, at);
    }

    internal static void Sparks(Vector2 point, int dust, int count, float speed, float scale = 1,
        Vector2 bias = default, bool gravity = false)
    {
        if (Main.dedServ || Main.LocalPlayer.DistanceSQ(point) > 2200 * 2200) return;
        int n = Reduced ? count / 2 : count;
        for (int i = 0; i < n; i++)
        {
            var d = Dust.NewDustPerfect(point, dust, bias + Main.rand.NextVector2Circular(speed, speed), 40,
                default, scale * Main.rand.NextFloat(.65f, 1.15f));
            d.noGravity = !gravity;
            d.noLight = Reduced;
        }
    }

    internal static void Burst(Vector2 point, Color tint, int count = 12, float speed = 5)
    {
        if (Main.dedServ) return;
        if (Reduced) count /= 2;
        for (int i = 0; i < count; i++)
        {
            var ray = (MathHelper.TwoPi * i / count).ToRotationVector2();
            var d = Dust.NewDustPerfect(point + ray * 3, DustID.TintableDustLighted,
                ray * Main.rand.NextFloat(.7f, 1.1f) * speed, 20, tint, Main.rand.NextFloat(1f, 1.6f));
            d.noGravity = true;
            d.noLight = Reduced;
        }
    }

    // World-space primitives. Terraria draws these with the current world transform.
    internal static void Line(Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        if (length < .1f || thickness <= 0) return;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, from - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), color, delta.ToRotation(), new Vector2(0, .5f),
            new Vector2(length, thickness), SpriteEffects.None);
    }

    internal static void Beam(Vector2 from, Vector2 to, Color color, float width, float opacity = 1)
    {
        if (opacity <= 0) return;
        Line(from, to, new Color(color.R, color.G, color.B, 0) * (.22f * opacity * Flash), width * 2.4f);
        Line(from, to, color * opacity, width);
        if (width > 3) Line(from, to, Color.Lerp(color, Color.White, .78f) * opacity, width * .4f);
    }

    internal static void Ring(Vector2 center, float radius, Color color, float width = 2, int edges = 24,
        float start = 0, float span = MathHelper.TwoPi)
    {
        Vector2 last = center + start.ToRotationVector2() * radius;
        for (int i = 1; i <= edges; i++)
        {
            Vector2 next = center + (start + span * i / edges).ToRotationVector2() * radius;
            Line(last, next, color, width);
            last = next;
        }
    }

    internal static void Trail(Projectile p, Color color, float width)
    {
        var tip = p.Center;
        for (int i = 0; i < p.oldPos.Length; i++)
        {
            if (p.oldPos[i] == Vector2.Zero) break;
            float f = 1 - i / (float)p.oldPos.Length;
            Vector2 tail = p.oldPos[i] + p.Size * .5f;
            Beam(tip, tail, color, width * f, f * .85f);
            tip = tail;
        }
    }

    internal static void Sight(Vector2 point, float r, Color color, float t)
    {
        for (int i = 0; i < 4; i++)
        {
            float a = MathHelper.PiOver2 * i;
            Ring(point, r, color, 2, 7, a + t, .94f);
            Line(point + a.ToRotationVector2() * (r - 4), point + a.ToRotationVector2() * (r + 5), color, 2);
        }
    }

    internal static void Animate(int type, int frames) => Main.projFrames[type] = frames;
    internal static void History(int type, int length = 10)
    {
        ProjectileID.Sets.TrailCacheLength[type] = length;
        ProjectileID.Sets.TrailingMode[type] = 0;
    }
}
