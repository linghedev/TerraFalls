using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Telegraphed hostile hazard & projectile construct for all 34 trials.
/// Every area/beam/zone hazard displays a crisp low-effects-readable telegraph before arming.
/// Zero tile destruction; automatically swept when a trial ends or unloads.
/// </summary>
public sealed class TrialsHazardProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    internal int Packed => (int)Projectile.ai[0];
    internal int Faction => Packed & 0x3F;
    internal TrialsHazardKind Kind => (TrialsHazardKind)((Packed >> 6) & 0x0F);
    internal int Variant => (Packed >> 10) & 0x03;

    internal int TelegraphTicks => Math.Max(4, (int)Projectile.ai[1]);
    internal float Param => Projectile.ai[2];
    internal int Age => (int)Projectile.localAI[0];

    internal static int Pack(int faction, TrialsHazardKind kind, int variant = 0)
        => (faction & 0x3F) | (((int)kind & 0x0F) << 6) | ((variant & 0x03) << 10);

    public override void SetStaticDefaults() => BattleEffects.History(Type, 6);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
    }

    internal bool IsArmed => Kind switch
    {
        TrialsHazardKind.Bolt => Age >= 2,
        TrialsHazardKind.Lance => Age >= TelegraphTicks && Age < TelegraphTicks + 18,
        TrialsHazardKind.ShockRing => Age >= TelegraphTicks && Age < TelegraphTicks + 26,
        TrialsHazardKind.MortarZone => Age >= TelegraphTicks && Age < TelegraphTicks + 14,
        TrialsHazardKind.RiftSlash => Age >= TelegraphTicks && Age < TelegraphTicks + 20,
        TrialsHazardKind.MagmaGeyser => Age >= TelegraphTicks && Age < TelegraphTicks + 34,
        TrialsHazardKind.MirePool => Age >= TelegraphTicks && Projectile.timeLeft > 16,
        TrialsHazardKind.JawLunge => Age >= TelegraphTicks && Age < TelegraphTicks + 16,
        TrialsHazardKind.BladeOrbit => Age >= TelegraphTicks,
        _ => false
    };

    public override void AI()
    {
        var sys = TrialsSystem.Instance;
        if (sys == null || !sys.Active || sys.Faction != Faction)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.localAI[0] == 0)
        {
            switch (Kind)
            {
                case TrialsHazardKind.Bolt:
                    Projectile.tileCollide = true;
                    Projectile.penetrate = 1;
                    Projectile.timeLeft = 140;
                    break;
                case TrialsHazardKind.Lance:
                    Projectile.timeLeft = TelegraphTicks + 28;
                    break;
                case TrialsHazardKind.ShockRing:
                    Projectile.timeLeft = TelegraphTicks + 30;
                    break;
                case TrialsHazardKind.MortarZone:
                    Projectile.timeLeft = TelegraphTicks + 22;
                    break;
                case TrialsHazardKind.RiftSlash:
                    Projectile.timeLeft = TelegraphTicks + 28;
                    break;
                case TrialsHazardKind.MagmaGeyser:
                    Projectile.timeLeft = TelegraphTicks + 42;
                    break;
                case TrialsHazardKind.MirePool:
                    Projectile.timeLeft = TelegraphTicks + 170;
                    break;
                case TrialsHazardKind.JawLunge:
                    Projectile.timeLeft = TelegraphTicks + 24;
                    break;
                case TrialsHazardKind.BladeOrbit:
                    Projectile.penetrate = 1;
                    Projectile.timeLeft = TelegraphTicks + 78;
                    break;
            }
        }

        Projectile.localAI[0]++;
        TrialsProfile prof = TrialsCatalog.Get(Faction);

        // One-shot trigger audio & burst at the exact moment a telegraphed hazard fires
        if (Age == TelegraphTicks && Kind != TrialsHazardKind.Bolt && !Main.dedServ)
        {
            string cue = Kind switch
            {
                TrialsHazardKind.Lance => "Las",
                TrialsHazardKind.ShockRing => "Wave",
                TrialsHazardKind.MortarZone => "Burst",
                TrialsHazardKind.RiftSlash => "Rift",
                TrialsHazardKind.MagmaGeyser => "Melta",
                TrialsHazardKind.MirePool => "Spit",
                TrialsHazardKind.JawLunge => "Saw",
                TrialsHazardKind.BladeOrbit => "Cleave",
                _ => prof.ImpactCue
            };
            BattleEffects.Play(cue, Projectile.Center, 0.52f);
            BattleEffects.Burst(Projectile.Center, prof.Palette.Accent, 8, 3.6f);
        }

        // Behavior per hazard kind
        if (Kind == TrialsHazardKind.Bolt)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
        }
        else if (Kind == TrialsHazardKind.BladeOrbit)
        {
            int targetIdx = (int)Param;
            Vector2 targetPos = (uint)targetIdx < Main.maxPlayers && Main.player[targetIdx].active
                ? Main.player[targetIdx].Center
                : sys.Anchor;
            if (Age < TelegraphTicks)
            {
                Projectile.velocity = Vector2.Zero;
                Projectile.rotation = (targetPos - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();
            }
            else if (Age == TelegraphTicks)
            {
                Projectile.velocity = Projectile.rotation.ToRotationVector2() * 10.6f;
                Projectile.tileCollide = true;
            }
            else
            {
                Projectile.rotation = Projectile.velocity.ToRotation();
            }
        }
        else
        {
            Projectile.velocity = Vector2.Zero;
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, prof.Palette.Accent.ToVector3() * (IsArmed ? 0.56f : 0.24f));
        }
    }

    public override bool? CanDamage() => IsArmed ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsArmed) return false;
        Vector2 c = Projectile.Center;

        switch (Kind)
        {
            case TrialsHazardKind.Lance:
            {
                Vector2 dir = Param.ToRotationVector2();
                Vector2 end = Targeting.End(c, dir, 460f);
                return Targeting.Hits(targetHitbox, c, end, 14f);
            }
            case TrialsHazardKind.ShockRing:
            {
                float progress = MathHelper.Clamp((Age - TelegraphTicks) / 26f, 0f, 1f);
                float maxR = Math.Clamp(Param <= 10f ? 140f : Param, 60f, 220f);
                float r = MathHelper.Lerp(20f, maxR, progress);
                Vector2 pCenter = targetHitbox.Center.ToVector2();
                float d = Vector2.Distance(c, pCenter);
                return Math.Abs(d - r) <= 16f;
            }
            case TrialsHazardKind.MortarZone:
            {
                float r = Math.Clamp(Param <= 10f ? 76f : Param, 40f, 120f);
                return Vector2.Distance(c, targetHitbox.Center.ToVector2()) <= r;
            }
            case TrialsHazardKind.RiftSlash:
            {
                Vector2 dir = Param.ToRotationVector2();
                return Targeting.Hits(targetHitbox, c - dir * 150f, c + dir * 150f, 16f);
            }
            case TrialsHazardKind.MagmaGeyser:
            {
                float h = Math.Clamp(Param <= 10f ? 150f : Param, 80f, 200f);
                Rectangle col = new((int)c.X - 22, (int)(c.Y - h), 44, (int)h);
                return targetHitbox.Intersects(col);
            }
            case TrialsHazardKind.MirePool:
            {
                float r = Math.Clamp(Param <= 10f ? 68f : Param, 36f, 110f);
                Rectangle pool = new((int)(c.X - r), (int)c.Y - 12, (int)(r * 2f), 18);
                return targetHitbox.Intersects(pool);
            }
            case TrialsHazardKind.JawLunge:
            {
                float h = Math.Clamp(Param <= 10f ? 120f : Param, 70f, 160f);
                Rectangle jaws = new((int)c.X - 28, (int)(c.Y - h), 56, (int)h);
                return targetHitbox.Intersects(jaws);
            }
            default:
                return null;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        int buff = Kind switch
        {
            TrialsHazardKind.MagmaGeyser => BuffID.OnFire,
            TrialsHazardKind.MirePool => BuffID.Poisoned,
            TrialsHazardKind.JawLunge => BuffID.Bleeding,
            TrialsHazardKind.ShockRing => BuffID.Slow,
            TrialsHazardKind.RiftSlash => BuffID.ShadowFlame,
            _ => 0
        };
        if (buff != 0) target.AddBuff(buff, 90);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        TrialsArt.DrawHazard(Main.spriteBatch, this);
        return false;
    }
}
