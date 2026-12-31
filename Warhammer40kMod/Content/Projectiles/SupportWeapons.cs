using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Content.Projectiles;

public sealed class SupportRocket : ModProjectile
{
    private bool IsKnightSalvo => Projectile.ai[2] > 0f;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 11);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 165;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 22;
    }

    public override void AI()
    {
        // Knight guided missiles can carry a live NPC lock index (ai[2] = whoAmI + 2).
        Vector2 target = new(Projectile.ai[0], Projectile.ai[1]);
        if (Projectile.ai[2] >= 2f)
        {
            int npcIdx = (int)Projectile.ai[2] - 2;
            if ((uint)npcIdx < Main.maxNPCs && Main.npc[npcIdx] is { active: true } locked && locked.CanBeChasedBy())
            {
                target = locked.Center;
                Projectile.ai[0] = target.X;
                Projectile.ai[1] = target.Y;
            }
            else
            {
                Projectile.ai[2] = 1f;
            }
        }

        Vector2 to = target - Projectile.Center;
        if (to.LengthSquared() < 18f * 18f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        if (Projectile.localAI[0] == 1 && IsKnightSalvo && !Main.dedServ && (uint)Projectile.owner < Main.maxPlayers)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active) owner.GetModPlayer<WalkerPilot>().NotifyClientPodLaunch(Projectile.Center);
        }
        if (IsKnightSalvo)
        {
            // Boost steeply out of the shoulder pod, then pitch sharply onto the locked target.
            if (Projectile.localAI[0] > 8)
            {
                float speed = Math.Min(18.5f, 13.5f + (Projectile.localAI[0] - 8) * .35f);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, to.SafeNormalize(Vector2.UnitY) * speed, .25f);
            }
            else
            {
                Projectile.velocity *= .96f;
            }
        }
        else
        {
            // Thunderwing diving rocket accelerates smoothly along its marked strafing line.
            float speed = Math.Min(19.5f, Projectile.velocity.Length() + .28f);
            Projectile.velocity = to.SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitY)) * speed;
        }

        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        if (!Main.dedServ)
        {
            Vector2 exhaust = Projectile.Center - Projectile.velocity * .7f;
            BattleEffects.Sparks(exhaust, DustID.Torch, 3, 1.7f, 1.25f, -Projectile.velocity * .25f);
            if (Main.rand.NextBool()) BattleEffects.Sparks(exhaust, DustID.Smoke, 2, 1.4f, 1.15f);
            if (Projectile.localAI[0] % 3 == 0)
            {
                EngineEffects.SpawnSmoke(exhaust, 1, 3f, .6f,
                    new Color(50, 54, 62), IsKnightSalvo ? new Color(255, 190, 95) : new Color(255, 135, 55), 6f, 18);
            }
            Lighting.AddLight(Projectile.Center, .92f, .46f, .16f);
        }
    }

    public override bool PreDraw(ref Color color)
    {
        BattleEffects.Trail(Projectile, IsKnightSalvo ? Color.Gold : Color.OrangeRed, IsKnightSalvo ? 6f : 7f);
        // Subtle lock-on diamond for Knight guided missiles.
        if (IsKnightSalvo && !EngineEffects.LegacyEffects && Projectile.localAI[0] > 8)
        {
            Vector2 target = new(Projectile.ai[0], Projectile.ai[1]);
            BattleEffects.Ring(target, 12f, Color.Gold * .55f, 2f, 8, Main.GameUpdateCount * .08f);
        }
        color = Color.White;
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        float blastKind = IsKnightSalvo ? 1f : 0f;
        Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<SupportPulse>(), (int)(Projectile.damage * .88f),
            IsKnightSalvo ? 7.5f : 8.5f, Projectile.owner, 0f, blastKind);
    }
}

public sealed class SupportPulse : ModProjectile
{
    // Canonical Orbital Lance dimensions shared with Inbound, SupportView, and self-exposure checks.
    internal const int OrbitalHalfWidth = 76;
    internal const int OrbitalSkyHeight = 1055;
    internal const int OrbitalGroundDepth = 25;
    internal const float OrbitalShockRadius = 215f;

    // Mode map: 0 = Rocket/HE blast (ai1: 0=Airstrike, 1=Knight salvo, 2=HE micro-burst),
    // 1 = Orbital vertical lance column, 2 = Dreadnought Seismic Slam (ai1: 1=Drop-Slam),
    // 3 = Walker Touchdown shockwave (ai1: 1=Knight), 4 = Orbital ground shockwave collar.
    private int Mode => (int)Projectile.ai[0];
    private bool Orbital => Mode == 1;
    private bool Stomp => Mode == 2;
    private bool Touchdown => Mode == 3;
    private bool OrbitalGround => Mode == 4;
    private bool Empowered => Projectile.ai[1] >= 1f;
    private bool MicroBurst => Mode == 0 && Projectile.ai[1] >= 1.5f;
    private bool KnightSalvoBlast => Mode == 0 && Projectile.ai[1] > .5f && Projectile.ai[1] < 1.5f;

    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";
    internal static Rectangle Column(Vector2 site) =>
        new((int)site.X - OrbitalHalfWidth, (int)site.Y - OrbitalSkyHeight, OrbitalHalfWidth * 2, OrbitalSkyHeight + OrbitalGroundDepth);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 240;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 50;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.ArmorPenetration = 32;
    }

    private float CurrentRadius()
    {
        if (OrbitalGround)
        {
            float t = MathHelper.Clamp(1f - Projectile.timeLeft / 22f, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.2f);
            return MathHelper.Lerp(28f, OrbitalShockRadius, ease);
        }
        if (Stomp) return Empowered ? 182f : 148f;
        if (Touchdown) return Empowered ? 140f : 105f;
        if (MicroBurst) return 60f;
        return KnightSalvoBlast ? 106f : 118f;
    }

    public override void AI()
    {
        if (++Projectile.localAI[0] == 1)
        {
            if (Orbital)
            {
                Projectile.timeLeft = 50;
                Projectile.localNPCHitCooldown = 10;
                Projectile.ArmorPenetration = 55;
                return;
            }
            if (OrbitalGround)
            {
                Projectile.timeLeft = 22;
                Projectile.localNPCHitCooldown = -1;
                Projectile.ArmorPenetration = 45;
                return;
            }
            if (Touchdown)
            {
                Projectile.timeLeft = 12;
                Projectile.localNPCHitCooldown = -1;
                Projectile.ArmorPenetration = 24;
                return;
            }
            if (Stomp)
            {
                Projectile.timeLeft = Empowered ? 24 : 22;
                Projectile.localNPCHitCooldown = 10;
                Projectile.ArmorPenetration = Empowered ? 42 : 34;
                if (!Main.dedServ) EmitStompVisuals(aftershock: false);
                return;
            }

            // Rocket / Bomb / HE micro-burst initialization.
            Projectile.timeLeft = MicroBurst ? 10 : (KnightSalvoBlast ? 15 : 16);
            Projectile.localNPCHitCooldown = -1;
            Projectile.ArmorPenetration = MicroBurst ? 20 : 30;
            if (!Main.dedServ) EmitExplosionVisuals();
            return;
        }

        // Dreadnought Seismic Slam delayed aftershock pulse at tick 12.
        if (Stomp && Projectile.timeLeft == 10 && !Main.dedServ)
            EmitStompVisuals(aftershock: true);
    }

    private void EmitStompVisuals(bool aftershock)
    {
        float r = CurrentRadius();
        if (!aftershock)
        {
            BattleEffects.Play("Hammer", Projectile.Center, Empowered ? .94f : .78f, Empowered ? -.26f : -.12f);
            if (Empowered) BattleEffects.Play("Landing", Projectile.Center, .92f, -.22f);
            BattleEffects.Burst(Projectile.Center, Empowered ? Color.LightCyan : Color.Cyan, Empowered ? 30 : 22, Empowered ? 11 : 8.5f);
            BattleEffects.Sparks(Projectile.Center, DustID.Electric, Empowered ? 22 : 16, 8f, 1.65f, -Vector2.UnitY * 3f);
            BattleEffects.Kick(Projectile.Center, Empowered ? 10f : 7.5f, Empowered ? 1250f : 980f);

            EngineEffects.SpawnShockwave(Projectile.Center, 18f, r, Color.DeepSkyBlue, Color.LightCyan, Empowered ? 20 : 17, grounded: true);
            EngineEffects.SpawnDebris(Projectile.Center, Empowered ? 24 : 16, 3.5f, Empowered ? 10.5f : 8.2f,
                new Color(66, 72, 86), Empowered ? Color.LightCyan : Color.Gold, Empowered ? -5.8f : -4.6f);
            EngineEffects.SpawnSmoke(Projectile.Center, Empowered ? 12 : 8, r * .42f, 1.8f,
                new Color(38, 44, 58), new Color(110, 200, 255), Empowered ? 12f : 9f, 40);
            EngineEffects.SpawnScorch(Projectile.Center + Vector2.UnitY * 12f, r * .52f, Color.Cyan, 210);
            EngineEffects.PulseAmbient(Projectile.Center, new Color(105, 195, 255), Empowered ? .16f : .10f, 1100f, 3, .87f);
        }
        else
        {
            BattleEffects.Play("Burst", Projectile.Center, .56f, -.25f);
            BattleEffects.Kick(Projectile.Center, Empowered ? 4.5f : 3.2f, 820f);
            EngineEffects.SpawnShockwave(Projectile.Center, 22f, r * 1.05f, Color.Gold * .9f, Color.LightYellow, 13, grounded: true);
            EngineEffects.SpawnDebris(Projectile.Center, 8, 2.5f, 6.5f, new Color(70, 74, 86), Color.Cyan, -3.5f);
        }
    }

    private void EmitExplosionVisuals()
    {
        float r = CurrentRadius();
        if (MicroBurst)
        {
            BattleEffects.Play("Burst", Projectile.Center, .44f, .22f);
            BattleEffects.Burst(Projectile.Center, Color.Gold, 10, 5.5f);
            BattleEffects.Kick(Projectile.Center, 2.1f, 540f);
            EngineEffects.SpawnShockwave(Projectile.Center, 8f, r, Color.OrangeRed, Color.LightYellow, 10, grounded: false);
            EngineEffects.SpawnDebris(Projectile.Center, 5, 2.4f, 6f, new Color(68, 66, 72), Color.Orange, -3f);
            EngineEffects.SpawnSmoke(Projectile.Center, 3, 12f, 1.1f, new Color(42, 42, 48), new Color(255, 165, 70), 7f, 24);
            return;
        }

        bool airstrike = !KnightSalvoBlast;
        BattleEffects.Play("Burst", Projectile.Center, airstrike ? .86f : .78f, airstrike ? -.18f : -.06f);
        if (airstrike) BattleEffects.Play("Hammer", Projectile.Center, .45f, -.32f);
        BattleEffects.Burst(Projectile.Center, airstrike ? Color.Orange : Color.Gold, airstrike ? 24 : 20, airstrike ? 9.5f : 8.2f);
        BattleEffects.Sparks(Projectile.Center, DustID.Torch, airstrike ? 18 : 14, 7.5f, 1.6f, -Vector2.UnitY * 2.8f);
        BattleEffects.Kick(Projectile.Center, airstrike ? 6.8f : 5.4f, airstrike ? 1150f : 920f);

        EngineEffects.SpawnShockwave(Projectile.Center, 14f, r, Color.OrangeRed, Color.LightYellow, airstrike ? 16 : 14, grounded: false);
        EngineEffects.SpawnShockwave(Projectile.Center + Vector2.UnitY * 6f, 12f, r * .92f, Color.Gold * .9f, Color.White, 15, grounded: true);
        EngineEffects.SpawnDebris(Projectile.Center, airstrike ? 15 : 12, 3.2f, airstrike ? 9.5f : 8.2f,
            new Color(52, 50, 58), Color.OrangeRed, airstrike ? -5.0f : -4.2f);
        EngineEffects.SpawnSmoke(Projectile.Center - Vector2.UnitY * 4f, airstrike ? 10 : 7, r * .35f, airstrike ? 2.1f : 1.7f,
            new Color(32, 32, 38), new Color(255, 145, 55), airstrike ? 11f : 9f, airstrike ? 48 : 38);
        EngineEffects.SpawnScorch(Projectile.Center + Vector2.UnitY * 10f, r * .46f, Color.OrangeRed, 190);
        EngineEffects.PulseAmbient(Projectile.Center, new Color(255, 165, 85), airstrike ? .13f : .09f, 1250f, 3, .86f);
        Lighting.AddLight(Projectile.Center, 1.35f, .72f, .24f);
    }

    public override bool? CanDamage()
    {
        if (Orbital || OrbitalGround) return null;
        if (Stomp) return Projectile.timeLeft >= (Empowered ? 19 : 17) || Projectile.timeLeft is <= 10 and >= 8 ? null : false;
        if (Touchdown) return Projectile.timeLeft >= 8 ? null : false;
        if (MicroBurst) return Projectile.timeLeft >= 7 ? null : false;
        return Projectile.timeLeft >= 11 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Orbital) return Column(Projectile.Center).Intersects(targetHitbox);
        float r = CurrentRadius();
        if (OrbitalGround)
        {
            // Ground shockwave collar sweeps horizontally along the impact plane.
            Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
            Vector2 d = closest - Projectile.Center;
            return Math.Abs(d.Y) <= 78f && d.X * d.X + d.Y * d.Y <= r * r;
        }
        return Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) <= r * r;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Orbital)
        {
            target.AddBuff(BuffID.Electrified, 300);
            target.AddBuff(BuffID.OnFire3, 300);
            target.AddBuff(BuffID.Ichor, 240);
        }
        else if (OrbitalGround)
        {
            target.AddBuff(BuffID.Electrified, 240);
            target.AddBuff(BuffID.OnFire3, 240);
        }
        else if (Stomp)
        {
            target.AddBuff(BuffID.Electrified, 240);
            target.AddBuff(BuffID.BrokenArmor, Empowered ? 240 : 150);
            if (!target.boss && target.knockBackResist > 0f)
                target.velocity.Y = Math.Min(target.velocity.Y, -(Empowered ? 6.8f : 4.8f) * target.knockBackResist);
        }
        else if (Touchdown)
        {
            target.AddBuff(BuffID.OnFire3, 120);
        }
        else
        {
            target.AddBuff(BuffID.OnFire3, MicroBurst ? 120 : 240);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Orbital || OrbitalGround || Touchdown) return false;
        int max = Stomp ? (Empowered ? 24 : 22) : MicroBurst ? 10 : KnightSalvoBlast ? 15 : 16;
        int t = max - Projectile.timeLeft;
        if (t < 0) return false;

        // Crisp 2-tick ignition flash core on initial detonation.
        if (t <= 2 && !EngineEffects.LegacyEffects)
        {
            float coreR = CurrentRadius() * (t == 0 ? .52f : .34f);
            Color coreCol = Stomp ? Color.LightCyan : Color.LightYellow;
            int sz = Math.Max(8, ((int)coreR / 2) * 2);
            EngineEffects.PixelBox(Projectile.Center, sz, sz, coreCol * (BattleEffects.Reduced ? .45f : .85f));
        }

        float ratio = t / (float)max;
        float r = MathHelper.Lerp(10f, CurrentRadius(), 1f - MathF.Pow(1f - ratio, 2f));
        float fade = 1f - ratio;
        Color outer = Stomp ? Color.DeepSkyBlue : Color.OrangeRed;
        BattleEffects.Ring(Projectile.Center, r, outer * fade, Stomp ? 6f : 5f, 22);
        BattleEffects.Ring(Projectile.Center, r * .66f, Color.LightYellow * fade, 3f, 20);
        return false;
    }
}

public sealed class CannonShell : ModProjectile
{
    private bool Heavy => Projectile.ai[0] > 0f;
    private bool Special => Projectile.ai[1] > 0f;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";
    public override void SetStaticDefaults() => BattleEffects.History(Type, 14);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 13;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 160;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 19;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            if (Heavy)
            {
                Projectile.penetrate = 6;
                Projectile.ArmorPenetration = 48;
                Projectile.scale = 1.35f;
                Projectile.extraUpdates = 2;
                Projectile.timeLeft = 210;
            }
            else if (Special)
            {
                Projectile.ArmorPenetration = 28;
                Projectile.scale = 1.15f;
            }
            if (!Main.dedServ)
            {
                if ((uint)Projectile.owner < Main.maxPlayers && Main.player[Projectile.owner] is { active: true } owner)
                    owner.GetModPlayer<WalkerPilot>().NotifyClientShot(Projectile.Center, Projectile.velocity, Heavy, Special);
                BattleEffects.Kick(Projectile.Center, Heavy ? 5.8f : (Special ? 2.1f : 1.5f));
                BattleEffects.Play(Heavy ? "Hammer" : "Bolt", Projectile.Center,
                    Heavy ? .84f : (Special ? .50f : .42f),
                    Heavy ? -.20f : (Special ? -.04f : .12f));
                BattleEffects.Sparks(Projectile.Center, Heavy ? DustID.Electric : DustID.Torch, Heavy ? 11 : 7, Heavy ? 4.8f : 3.5f);
            }
        }

        // Knight rail-shell Mach rings along flight path.
        if (Heavy && !Main.dedServ && !EngineEffects.LegacyEffects && Projectile.localAI[0] % 7 == 0)
        {
            EngineEffects.SpawnShockwave(Projectile.Center, 4f, 18f, Color.DeepSkyBlue * .72f, Color.LightCyan, 7, grounded: false);
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, Heavy
                ? new Vector3(.32f, .78f, 1.15f)
                : Special ? new Vector3(1.05f, .64f, .24f) : new Vector3(.9f, .46f, .16f));
        }
    }

    public override bool PreDraw(ref Color color)
    {
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        if (Heavy)
        {
            BattleEffects.Trail(Projectile, Color.DeepSkyBlue, 13f);
            EngineEffects.PixelBeam(Projectile.Center - dir * 24f, Projectile.Center + dir * 12f,
                Color.DeepSkyBlue, Color.LightCyan, 11f, 1f);
            if (Special && !EngineEffects.LegacyEffects)
                BattleEffects.Ring(Projectile.Center, 10f, Color.Gold * .7f, 2f, 12);
            return false;
        }

        BattleEffects.Trail(Projectile, Special ? Color.Gold : Color.OrangeRed, Special ? 7f : 5f);
        if (!EngineEffects.LegacyEffects)
        {
            EngineEffects.PixelBeam(Projectile.Center - dir * 10f, Projectile.Center + dir * 6f,
                Special ? Color.Gold : Color.OrangeRed, Color.LightYellow, Special ? 6f : 4f, .95f);
        }
        color = Color.White;
        return true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Heavy)
        {
            target.AddBuff(BuffID.Electrified, 240);
            target.AddBuff(BuffID.BrokenArmor, 180);
            if (!Main.dedServ)
            {
                BattleEffects.Burst(target.Center, Color.Cyan, 18, 7.5f);
                BattleEffects.Kick(target.Center, 3.2f, 750f);
                EngineEffects.SpawnShockwave(target.Center, 8f, 44f, Color.Cyan * .9f, Color.White, 10, grounded: false);
                EngineEffects.SpawnDebris(target.Center, 6, 3f, 7.5f, new Color(62, 72, 88), Color.LightCyan, -2.5f);
            }
        }
        else if (!Main.dedServ)
        {
            BattleEffects.Sparks(target.Center, DustID.Torch, Special ? 8 : 4, 3.5f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Sparks(Projectile.Center, Heavy ? DustID.Electric : DustID.Torch, Heavy ? 14 : 9, Heavy ? 5f : 3.5f);
            if (Heavy)
            {
                EngineEffects.SpawnShockwave(Projectile.Center, 10f, 56f, Color.DeepSkyBlue, Color.LightCyan, 12, grounded: false);
                EngineEffects.SpawnDebris(Projectile.Center, 10, 3f, 7.5f, new Color(62, 70, 84), Color.Cyan, -3.5f);
                EngineEffects.SpawnSmoke(Projectile.Center, 4, 14f, 1.3f, new Color(40, 48, 62), Color.Cyan, 9f, 28);
            }
            else if (!EngineEffects.LegacyEffects)
            {
                EngineEffects.SpawnDebris(Projectile.Center, 3, 2f, 4.8f, new Color(70, 68, 72), Color.Orange, -2.2f);
            }
        }

        // Dreadnought 4th-round HE-tracer & Knight final impact trigger an authoritative micro-burst.
        if (Projectile.owner == Main.myPlayer && (Heavy || Special))
        {
            int splash = Heavy ? (int)(Projectile.damage * .52f) : (int)(Projectile.damage * .72f);
            Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<SupportPulse>(), splash, Heavy ? 6.5f : 4f, Projectile.owner, 0f, 2f);
        }
    }
}
