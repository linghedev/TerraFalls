using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Warhammer40kMod.Common.Systems;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Content.Projectiles;

public class PlasmaBoltProjectile : ModProjectile
{
    // A charged bolt snapshots the core in ai[1] at fire time. Shards instead
    // store an NPC index (plus one) and a type, and never acquire a new target.
    const int Charged = 1, Shard = 2;
    public bool IsSupercharged => Projectile.ai[0] > .5f;
    private bool _split;
    private bool _initialized;
    private float _distance;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 14);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 10;
    }

    public override void AI()
    {
        if (!_initialized)
        {
            _initialized = true;
            if (Projectile.ai[0] == Charged)
            {
                Projectile.penetrate = 4;
                Projectile.scale = 1.55f;
                Projectile.ArmorPenetration = 20;
                Projectile.usesLocalNPCImmunity = true;
                Projectile.localNPCHitCooldown = 8;
            }
        }

        if (Projectile.ai[0] == Shard)
        {
            int index = (int)Projectile.ai[1] - 1;
            if (index >= 0 && index < Main.maxNPCs)
            {
                NPC n = Main.npc[index];
                if (n.type != (int)Projectile.ai[2] || !n.CanBeChasedBy())
                {
                    Projectile.ai[1] = 0;
                    if (Projectile.owner == Main.myPlayer) Projectile.netUpdate = true;
                }
                else
                {
                    Vector2 delta = n.Center - Projectile.Center;
                    float speed = MathHelper.Lerp(9, 13, MathHelper.Clamp(_distance / 220, 0, 1));
                    float turn = delta.LengthSquared() < 90 * 90 ? .65f : .16f;
                    Vector2 dir = delta.SafeNormalize(Vector2.UnitX);
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity / speed, dir, turn).SafeNormalize(dir) * speed;
                }
            }
        }
        else if (Projectile.ai[0] == Charged && _distance >= 80 && Projectile.localAI[0] == 0)
        {
            Projectile.localAI[0] = 1;
            if (Projectile.owner == Main.myPlayer && TrySplit()) return;
        }

        _distance += Projectile.velocity.Length();
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.dedServ) return;
        Lighting.AddLight(Projectile.Center, new Vector3(.16f, .7f, .98f) * (IsSupercharged ? 1.3f : .83f));
        if (!BattleEffects.Reduced || Projectile.timeLeft % 2 == 0)
            Dust.NewDustPerfect(Projectile.Center, DustID.Electric, -Projectile.velocity * .15f, 80, default, .86f).noGravity = true;
    }

    private bool TrySplit()
    {
        Vector2 forward = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        int trial = Projectile.GetGlobalProjectile<ShotOrigin>().Trial;
        // The local range supplies a temporary core for the split drill only.
        if (trial != 0 ? ProvingGround.Range.Mode != Drill.Split : Projectile.ai[1] != 1f) return false;
        var (a, b) = Targeting.Pair(Projectile.Center, forward, 620, trial);
        if (b < 0) return false;
        Vector2 normal = new(-forward.Y, forward.X);
        if (Vector2.Dot(Main.npc[a].Center - Main.npc[b].Center, normal) > 0)
            (a, b) = (b, a);
        int damage = Math.Max(1, (int)(Projectile.damage * .76f));
        for (int sign = -1; sign <= 1; sign += 2)
        {
            int target = sign < 0 ? a : b;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                forward.RotatedBy(sign * .87f) * 9f, Type, damage, Projectile.knockBack * .65f,
                Projectile.owner, Shard, target + 1, Main.npc[target].type);
        }

        _split = true;
        Projectile.friendly = false;
        Projectile.Kill();
        return true;
    }

    public override bool? CanHitNPC(NPC target)
    {
        int trial = Projectile.GetGlobalProjectile<ShotOrigin>().Trial;
        if (trial!=0 && (target.GetGlobalNPC<BattleOrigin>().Trial!=trial ||
            ProvingGround.Range.Mode==Drill.Pink && target.ModNPC is NPCs.Chaos.TzeentchBlueHorror)) return false;
        return Projectile.ai[0] == Shard && Projectile.ai[1] > 0 && target.whoAmI + 1 != (int)Projectile.ai[1] ? false : null;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        BattleEffects.Trail(Projectile, Color.DeepSkyBlue, IsSupercharged ? 7 : 4);
        lightColor = Color.White;
        return true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => target.AddBuff(BuffID.OnFire3, IsSupercharged ? 240 : 120);

    public override void OnKill(int timeLeft)
    {
        if (_split)
        {
            BattleEffects.Burst(Projectile.Center, Color.Aqua, 16);
            BattleEffects.Play("Split", Projectile.Center, .6f);
            return;
        }
        SoundEngine.PlaySound(SoundID.Item91 with { Volume = .48f, Pitch = IsSupercharged ? -.25f : .1f }, Projectile.Center);
        BattleEffects.Sparks(Projectile.Center, DustID.Electric, IsSupercharged ? 16 : 8, 5.5f);
    }
}
