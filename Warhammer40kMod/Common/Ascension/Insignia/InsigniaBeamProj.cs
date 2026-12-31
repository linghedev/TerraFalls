using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Unified SP/MP hitscan and telegraphed beam projectile for Insignia precision lances,
/// orbital relic beams, miracle flame pillars, arc-chains, Titan Volcano Lance, Gauss tethers, and Tau Rail-Beams.
/// ai[0] = factionId * 10 + variant
/// ai[1] = beam length in world pixels
/// ai[2] = delay/telegraph ticks (or power stack count for instant beams)
/// </summary>
public sealed class InsigniaBeamProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int Key => (int)Projectile.ai[0];
    private int FactionId => Key / 10;
    private float Length => MathF.Max(20f, Projectile.ai[1]);
    private InsigniaSpec Spec => InsigniaCatalog.Get(FactionId);

    private bool IsTelegraphed => Key is 220 or 280 or 330;
    private float DelayTicks => IsTelegraphed ? MathF.Max(0f, Projectile.ai[2]) : 0f;
    private bool IsActive => Projectile.localAI[0] > DelayTicks;

    private float BeamWidth => Key switch
    {
        280 => 26f, // Titan Volcano Lance
        260 => 32f, // Sisters Miracle Flame Pillar
        0 => 14f + Projectile.ai[2] * 2.5f, // Dark Angels Plasma Annihilator
        330 => 12f, // Tau Rail-Beam
        220 => 12f, // Blood Ravens Relic Beam
        310 => 10f, // Necron Gauss Tether
        _ => 8f     // Mechanicus / Night Lords Arc Chain
    };

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 20;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (!IsActive) return false;
        float activeAge = Projectile.localAI[0] - DelayTicks;
        return activeAge <= (Key is 260 or 280 ? 14f : 7f) ? null : false;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            var s = Spec;
            Projectile.DamageType = s.DamageClass;
            Projectile.ArmorPenetration = s.ArmorPen + (Key == 280 ? 25 : 0);
            int activeDur = Key switch
            {
                280 => 24,
                260 => 28,
                0 => 18,
                _ => 14
            };
            Projectile.timeLeft = (int)DelayTicks + activeDur;
        }

        Projectile.localAI[0]++;

        // Fire sound & impact kick right when a telegraphed beam erupts!
        if (Projectile.localAI[1] == 0f && IsActive)
        {
            Projectile.localAI[1] = 1f;
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 end = Projectile.Center + dir * Length;
            var s = Spec;

            if (Key == 280)
            {
                BattleEffects.Play("Burst", Projectile.Center, 0.78f, -0.26f, 2);
                BattleEffects.Play("Landing", end, 0.62f, -0.18f, 2);
                BattleEffects.Kick(Projectile.Center, 4.8f);
            }
            else if (Key is 220 or 330 or 260)
            {
                BattleEffects.Play(s.ImpactSound, end, 0.52f, s.Pitch, 3);
                BattleEffects.Kick(end, 1.8f);
            }

            if (!Main.dedServ)
                BattleEffects.Burst(end, s.Accent, Key == 280 ? 14 : 7, Key == 280 ? 6f : 4f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsActive) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 end = Projectile.Center + dir * Length;
        return Targeting.Hits(targetHitbox, Projectile.Center, end, BeamWidth + 8f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Key == 220 && target.GetGlobalNPC<InsigniaGlobalNpc>().ForeseenTicks > 0)
            modifiers.ArmorPenetration += 40;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        var s = Spec;
        if (Key == 220 && target.GetGlobalNPC<InsigniaGlobalNpc>().ForeseenTicks > 0 && Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active && InsigniaTarget.IsRealEnemyForProcs(target))
            {
                owner.statMana = Math.Min(owner.statManaMax2, owner.statMana + 8);
                owner.ManaEffect(8);
            }
        }
        else if (Key is 260 or 280)
        {
            target.AddBuff(BuffID.OnFire3, 240);
        }
        else if (Key == 0)
        {
            target.AddBuff(BuffID.CursedInferno, 240);
        }

        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, s.AccentDust, 6, 4.8f, 0.7f, 1.05f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 start = Projectile.Center;
        Vector2 end = start + dir * Length;
        var s = Spec;

        // Telegraph warning laser (for Titans Volcano Lance / Blood Ravens / Drone Rail-Beam)
        if (!IsActive)
        {
            float tProg = Projectile.localAI[0] / MathF.Max(1f, DelayTicks);
            float pulse = 0.5f + 0.5f * MathF.Sin(Projectile.localAI[0] * 0.65f);
            ArsenalFx.PixelLine(start, end, s.Accent * (0.35f + 0.45f * tProg * pulse), Key == 280 ? 4f : 2f);
            if (Key == 280)
                InsigniaArt.DrawDiamond(start, 10f + tProg * 16f, s.Primary, s.Accent, InsigniaArt.CoreWhite, 0.9f);
            return false;
        }

        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        float width = MathF.Max(2f, BeamWidth * (0.35f + 0.65f * fade));

        if (Key is 110 or 270) // Jagged galvanic / terror lightning arc!
        {
            int seed = (int)(Main.GameUpdateCount / 3) * 19 + Projectile.whoAmI * 7;
            ArsenalFx.JaggedBolt(start, end, s.Accent, InsigniaArt.CoreWhite, MathF.Max(4f, width * 0.65f), 14f, seed, 6, fade);
            return false;
        }

        // Crisp 3-tier pixel beam
        InsigniaArt.DrawTriBeam(start, end, s.Primary, s.Accent, InsigniaArt.CoreWhite, width, fade);

        // Endpoint starburst & muzzle diamond
        if (fade > 0.35f)
        {
            InsigniaArt.DrawStarburst(end, width * 1.4f, s.Accent, InsigniaArt.CoreWhite, Key == 280 ? 8 : 4, Projectile.whoAmI * 0.4f, fade);
            InsigniaArt.DrawDiamond(start, width * 0.9f, s.Primary, s.Accent, InsigniaArt.CoreWhite, fade);
        }
        return false;
    }
}
