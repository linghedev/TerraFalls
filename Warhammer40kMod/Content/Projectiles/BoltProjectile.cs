using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Content.Projectiles;

public class BoltProjectile : ModProjectile
{
    private int _impact = -1;
    private Vector2 _impactDir = Vector2.UnitX;

    // ai[0]: 0 = standard auto bolt, 1 = burst bolt, 2 = burst 3rd-shot Kraken bolt
    private bool IsKraken => Projectile.ai[0] >= 2f;
    private bool IsBurst => Projectile.ai[0] >= 1f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 240;
        Projectile.extraUpdates = 1;
        Projectile.ArmorPenetration = 8;
    }

    public override void AI()
    {
        // Gyrojet rocket acceleration up to cruising speed
        float maxSpeedSq = IsKraken ? 484f : 361f;
        if (Projectile.velocity.LengthSquared() < maxSpeedSq)
            Projectile.velocity *= IsKraken ? 1.022f : 1.016f;

        if (Projectile.velocity.LengthSquared() > 0.01f)
            _impactDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.dedServ) return;

        float flash = BattleEffects.Flash;
        Lighting.AddLight(Projectile.Center,
            (IsKraken ? 0.92f : 0.7f) * flash,
            (IsKraken ? 0.62f : 0.42f) * flash,
            (IsKraken ? 0.16f : 0.10f) * flash);

        // Tight directional gyrojet exhaust (low dust count for performance)
        int cadence = BattleEffects.Reduced ? 5 : 3;
        if (Projectile.timeLeft % cadence == 0)
        {
            Vector2 tail = Projectile.Center - _impactDir * 8f;
            var exhaust = Dust.NewDustPerfect(tail, IsKraken ? DustID.GoldFlame : DustID.Torch,
                -_impactDir * 1.8f + Main.rand.NextVector2Circular(0.4f, 0.4f), 40, default, IsKraken ? 1.05f : 0.88f);
            exhaust.noGravity = true;
            exhaust.noLight = BattleEffects.Reduced;
        }
        if (Projectile.timeLeft % (cadence * 2) == 0)
        {
            var smoke = Dust.NewDustPerfect(Projectile.Center - _impactDir * 11f, DustID.Smoke,
                -_impactDir * 0.9f, 120, default, 0.72f);
            smoke.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // Layered pixel-snapped gyrojet tracer
        Color outer = IsKraken ? new Color(214, 134, 28) : new Color(196, 62, 22);
        Color core = IsKraken ? new Color(255, 248, 200) : new Color(255, 214, 128);
        float flash = BattleEffects.Flash;

        Vector2 tip = Projectile.Center;
        for (int i = 0; i < Projectile.oldPos.Length; i++)
        {
            if (Projectile.oldPos[i] == Vector2.Zero) break;
            float f = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 next = Projectile.oldPos[i] + Projectile.Size * 0.5f;
            ArsenalFx.PixelLine(tip, next, outer * (f * 0.75f), (IsKraken ? 6f : 4f) * f);
            if (i < 4)
                ArsenalFx.PixelLine(tip, next, core * (f * 0.9f * flash), 2f);
            tip = next;
        }

        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Color tint = IsKraken ? Color.Lerp(lightColor, Color.Gold, 0.45f) : Color.Lerp(lightColor, Color.White, 0.2f);
        Main.EntitySpriteDraw(
            tex,
            Projectile.Center - Main.screenPosition,
            null,
            tint,
            Projectile.rotation,
            tex.Size() * 0.5f,
            IsKraken ? 1.12f : 1f,
            SpriteEffects.None
        );
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsKraken)
            modifiers.ArmorPenetration += 6;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        _impact = target.whoAmI;
        target.AddBuff(BuffID.BrokenArmor, IsKraken ? 210 : 120);
        // Directional armor-chip spark cone kicking back from point of entry
        ArsenalFx.DirectionalSparks(Projectile.Center, -_impactDir, DustID.Torch, IsKraken ? 8 : 5, 4.6f, 0.72f, 1.0f, true);
        if (IsKraken)
            ArsenalFx.DirectionalSparks(Projectile.Center, -_impactDir, DustID.GoldFlame, 4, 5.2f, 0.5f, 1.05f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        _impactDir = oldVelocity.SafeNormalize(Vector2.UnitX);
        ArsenalFx.DirectionalSparks(Projectile.Center, -_impactDir, DustID.Stone, 5, 3.4f, 0.85f, 0.9f, true);
        ArsenalFx.DirectionalSparks(Projectile.Center, -_impactDir, DustID.Torch, 4, 3.8f, 0.7f, 0.85f);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        float blastRatio = IsKraken ? 0.72f : IsBurst ? 0.52f : 0.55f;
        float blastKb = IsKraken ? 4.6f : 3f;
        int blastDamage = Math.Max(1, (int)(Projectile.damage * blastRatio));
        Projectile.NewProjectile(
            Projectile.GetSource_Death(),
            Projectile.Center,
            _impactDir * 0.01f,
            ModContent.ProjectileType<MassDetonation>(),
            blastDamage,
            blastKb,
            Projectile.owner,
            _impact + 1,
            _impact >= 0 ? Main.npc[_impact].type : 0,
            Projectile.ai[0]
        );
    }
}

public sealed class MassDetonation : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    private bool IsKraken => Projectile.ai[2] >= 2f;
    private float BlastRadius => IsKraken ? 74f : 60f;
    private int EmbeddedIndex => (int)Projectile.ai[0] - 1;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 152;
        Projectile.timeLeft = 14;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 12;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.timeLeft == 6 ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsKraken)
            modifiers.ArmorPenetration += 6;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = BlastRadius;
        if (Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) > r * r)
            return false;

        // Embedded target always receives internal detonation; splash respects solid walls.
        int embedded = EmbeddedIndex;
        if (embedded >= 0 && embedded < Main.maxNPCs && Main.npc[embedded].active && Main.npc[embedded].Hitbox == targetHitbox)
            return true;

        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        // Stage 1: Track embedded target during the brief mass-reactive fuse
        int embedded = EmbeddedIndex;
        if (embedded >= 0 && embedded < Main.maxNPCs && Projectile.timeLeft > 6)
        {
            NPC n = Main.npc[embedded];
            if (n.active && n.type == (int)Projectile.ai[1])
                Projectile.Center = n.Center;
            else
                Projectile.ai[0] = 0;
        }

        // Stage 2: Authoritative implosion detonation on tick 6
        if (Projectile.timeLeft == 6)
        {
            Vector2 axis = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            int flameCount = IsKraken ? 14 : 10;
            BattleEffects.Sparks(Projectile.Center, DustID.Torch, flameCount, IsKraken ? 6.8f : 5.6f, IsKraken ? 1.35f : 1.15f);
            ArsenalFx.DirectionalSparks(Projectile.Center, axis, IsKraken ? DustID.GoldFlame : DustID.Torch, IsKraken ? 8 : 5, 6.4f, 0.85f, 1.1f);
            BattleEffects.Sparks(Projectile.Center, DustID.Smoke, IsKraken ? 7 : 5, 3.8f, 1.35f);
            BattleEffects.Play("Burst", Projectile.Center, IsKraken ? 0.64f : 0.50f, IsKraken ? -0.14f : 0f, 3);
            BattleEffects.Kick(Projectile.Center, IsKraken ? 3.2f : 2.2f);
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            float intensity = Projectile.timeLeft > 6 ? 0.45f : Projectile.timeLeft / 6f;
            Lighting.AddLight(Projectile.Center, 1.0f * intensity * flash, 0.48f * intensity * flash, 0.08f * intensity * flash);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        ArsenalImpacts.DrawBoltDetonation(
            Projectile.Center,
            Projectile.velocity,
            Projectile.timeLeft,
            BlastRadius,
            IsKraken,
            Projectile.whoAmI);
        return false;
    }
}
