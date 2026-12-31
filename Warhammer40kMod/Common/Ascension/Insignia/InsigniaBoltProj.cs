using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Buffs;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Unified SP/MP projectile for ballistic, plasma, ordnance, sonic, magic, and special-issue bolts.
/// ai[0] = factionId * 10 + variant
/// ai[1], ai[2] = variant-specific synced parameters
/// </summary>
public sealed class InsigniaBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/BoltProjectile";

    private int Key => (int)Projectile.ai[0];
    private int FactionId => Key / 10;
    private int Variant => Key % 10;
    private InsigniaSpec Spec => InsigniaCatalog.Get(FactionId);

    private bool IsDelayedOrb => Key == 1;
    private bool IsThrownAxe => Key == 20;
    private bool IsExpandingNova => Key is 191 or 261;
    private bool IsParabolic => Key is 70 or 100 or 101 or 102 or 130 or 131 or 321;
    private bool IsWaveArc => Key is 10 or 30 or 90 or 91 or 110 or 120 or 180 or 190 or 210 or 251;
    private bool IsFlameStream => Key == 260;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 8);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    private void InitOnce()
    {
        var s = Spec;
        Projectile.DamageType = s.DamageClass;
        Projectile.ArmorPenetration = s.ArmorPen;

        switch (Key)
        {
            case 0: // Dark Angels plasma bolt
                Projectile.penetrate = 2;
                Projectile.extraUpdates = 1;
                Projectile.timeLeft = 110;
                break;
            case 1: // Dark Angels delayed unstable plasma orb
                Projectile.penetrate = -1;
                Projectile.tileCollide = false;
                Projectile.timeLeft = Math.Max(14, (int)Projectile.ai[1]);
                break;
            case 20: // Space Wolves thrown returning frostfang axe
                Projectile.width = 34;
                Projectile.height = 34;
                Projectile.penetrate = -1;
                Projectile.timeLeft = 130;
                break;
            case 10 or 30 or 120 or 180 or 190 or 210 or 251: // Energy wave crescents
                Projectile.width = 28;
                Projectile.height = 28;
                Projectile.penetrate = 4;
                Projectile.tileCollide = false;
                Projectile.timeLeft = 42;
                break;
            case 90 or 91 or 110: // Sonic rings & terror shriek
                Projectile.width = 28;
                Projectile.height = 28;
                Projectile.penetrate = 4;
                Projectile.tileCollide = false;
                Projectile.timeLeft = 48;
                break;
            case 191 or 261: // Expanding sanctic / miracle nova ring
                Projectile.width = 24;
                Projectile.height = 24;
                Projectile.penetrate = -1;
                Projectile.tileCollide = false;
                Projectile.timeLeft = 24 + (int)Projectile.ai[1];
                Projectile.localNPCHitCooldown = -1;
                break;
            case 61 or 100 or 102 or 241 or 280 or 322: // Explosive ordnance shells
                Projectile.width = 20;
                Projectile.height = 20;
                Projectile.penetrate = 1;
                Projectile.timeLeft = 140;
                if (Key == 241) Projectile.tileCollide = false; // Falling Basilisk shell clears roof then explodes at flare Y
                break;
            case 101 or 70 or 131: // Shrapnel / slag / acid sub-droplets
                Projectile.width = 12;
                Projectile.height = 12;
                Projectile.penetrate = 1;
                Projectile.timeLeft = 48;
                break;
            case 140 or 220: // Homing star-shard & scry bolt
                Projectile.penetrate = 1;
                Projectile.timeLeft = 110;
                break;
            case 160: // Word Bearers spiraling sigil bolt
                Projectile.penetrate = 2;
                Projectile.timeLeft = 95;
                break;
            case 170 or 171 or 270: // High-velocity sniper / EMP / galvanic arc slug
                Projectile.penetrate = Key == 170 ? 2 : 1;
                Projectile.extraUpdates = 2;
                Projectile.timeLeft = 120;
                break;
            case 203: // Deathwatch Dragonfire piercing round
                Projectile.penetrate = 4;
                Projectile.extraUpdates = 1;
                Projectile.timeLeft = 95;
                break;
            case 200 or 201 or 202 or 240 or 250 or 330 or 331 or 50 or 51 or 60: // Precision ballistic/energy bolts
                Projectile.extraUpdates = 1;
                Projectile.timeLeft = 95;
                break;
            case 260: // Battle Sisters sanctified flame stream
                Projectile.width = 22;
                Projectile.height = 22;
                Projectile.penetrate = 3;
                Projectile.timeLeft = 36;
                Projectile.localNPCHitCooldown = 10;
                break;
            case 321: // Orc bouncing scrap-nut
                Projectile.penetrate = 3;
                Projectile.timeLeft = 110;
                break;
        }
    }

    public override bool? CanDamage()
    {
        if (IsDelayedOrb)
            return Projectile.timeLeft <= 3 ? null : false;
        if (IsExpandingNova && Projectile.localAI[0] < Projectile.ai[1])
            return false;
        return null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (IsDelayedOrb && Projectile.timeLeft <= 3)
        {
            float r = 74f + Projectile.ai[2] * 12f;
            return targetHitbox.ClosestPointInRect(Projectile.Center).DistanceSQ(Projectile.Center) <= r * r;
        }
        if (IsExpandingNova)
        {
            float activeTick = Projectile.localAI[0] - Projectile.ai[1];
            if (activeTick < 0f) return false;
            float prog = Math.Clamp(activeTick / 22f, 0f, 1f);
            float r = 24f + prog * 175f;
            float d = targetHitbox.ClosestPointInRect(Projectile.Center).Distance(Projectile.Center);
            return d <= r && d >= MathF.Max(0f, r - 48f);
        }
        return null;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
            InitOnce();

        Projectile.localAI[0]++;
        var s = Spec;

        // 1. Delayed Unstable Plasma Orb (Dark Angels)
        if (IsDelayedOrb)
        {
            Projectile.velocity *= 0.9f;
            if (Projectile.timeLeft == 3)
            {
                BattleEffects.Play("Burst", Projectile.Center, 0.58f, 0.08f, 3);
                BattleEffects.Kick(Projectile.Center, 2.2f);
                if (!Main.dedServ) BattleEffects.Burst(Projectile.Center, s.Accent, 12, 5.2f);
            }
            return;
        }

        // 2. Expanding Sanctic / Miracle Nova
        if (IsExpandingNova)
        {
            if (Projectile.localAI[0] == Projectile.ai[1] + 1f && !Main.dedServ)
                BattleEffects.Play("Wave", Projectile.Center, 0.52f, 0.12f, 2);
            return;
        }

        // 3. Space Wolves Returning Frostfang Axe
        if (IsThrownAxe)
        {
            Player owner = Main.player[Projectile.owner];
            Projectile.rotation += 0.45f * (Projectile.velocity.X < 0f ? -1f : 1f);
            if (Projectile.localAI[0] > 18f)
            {
                Projectile.tileCollide = false;
                if (owner.active && !owner.dead)
                {
                    Vector2 toOwner = owner.MountedCenter - Projectile.Center;
                    float dist = toOwner.Length();
                    if (dist <= 36f)
                    {
                        Projectile.Kill();
                        return;
                    }
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, (toOwner / dist) * 20f, 0.22f);
                }
            }
            return;
        }

        // 4. Parabolic gravity shells
        if (IsParabolic)
            Projectile.velocity.Y += Key == 130 ? 0.22f : 0.34f;

        // 5. Falling Basilisk Artillery Shell (explodes once it reaches flare target height)
        if (Key == 241)
        {
            Projectile.velocity.Y += 0.28f;
            if (Projectile.Center.Y >= Projectile.ai[1])
            {
                ExplodeAoE(96f, 0.95f);
                Projectile.Kill();
                return;
            }
        }

        // 6. Spiraling Word Bearers sigil bolt
        if (Key == 160)
        {
            float sign = Projectile.ai[1] >= 0f ? 1f : -1f;
            Vector2 perp = new Vector2(-Projectile.velocity.Y, Projectile.velocity.X).SafeNormalize(Vector2.UnitY);
            Projectile.position += perp * (MathF.Sin(Projectile.localAI[0] * 0.35f) * 3.2f * sign);
        }

        // 7. Wild spiralling Orc Scrap-Rokkit
        if (Key == 322)
        {
            float wobble = MathF.Sin(Projectile.localAI[0] * 0.42f) * 0.09f;
            Projectile.velocity = Projectile.velocity.RotatedBy(wobble) * 1.012f;
        }

        // 8. Homing Thousand Sons Star-Shard & Blood Ravens Scry Bolt
        if (Key is 140 or 220 && Projectile.localAI[0] >= 6f)
        {
            int idx = InsigniaTarget.FindNearest(Projectile.Center, 440f, requireLoS: true);
            if (idx >= 0)
            {
                Vector2 desired = (Main.npc[idx].Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 15.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
            }
        }

        // 9. Ultramarines converging tactical crossfire shell
        if (Key == 61 && Projectile.localAI[0] >= 8f && Projectile.localAI[0] <= 24f)
        {
            float steer = -Projectile.ai[1] * 0.032f;
            Projectile.velocity = Projectile.velocity.RotatedBy(steer);
        }

        // 10. Death Guard Blight Glob super-infection when flying through own Miasma Trench!
        if (Key == 130 && Projectile.ai[1] == 0f && Projectile.localAI[0] % 4 == 0)
        {
            int fieldType = ModContent.ProjectileType<InsigniaFieldProj>();
            foreach (Projectile fp in Main.ActiveProjectiles)
            {
                if (fp.owner == Projectile.owner && fp.type == fieldType && (int)fp.ai[0] == 130 &&
                    fp.Center.DistanceSQ(Projectile.Center) <= 92f * 92f)
                {
                    Projectile.ai[1] = 1f; // Super-infected!
                    Projectile.damage = (int)(Projectile.damage * 1.28f);
                    Projectile.netUpdate = true;
                    break;
                }
            }
        }

        // 11. Mechanists Galvanic Arc-Slug interacting with Servo-Coil Pylon!
        if (Key == 270 && Projectile.ai[1] == 0f && Projectile.owner == Main.myPlayer && Projectile.localAI[0] % 2 == 0)
        {
            int fieldType = ModContent.ProjectileType<InsigniaFieldProj>();
            foreach (Projectile fp in Main.ActiveProjectiles)
            {
                if (fp.owner == Projectile.owner && fp.type == fieldType && (int)fp.ai[0] == 270 &&
                    fp.Center.DistanceSQ(Projectile.Center) <= 95f * 95f && fp.ai[2] <= 0f)
                {
                    Projectile.ai[1] = 1f;
                    fp.ai[2] = 18f; // Brief pylon discharge CD so it never spams
                    fp.netUpdate = true;
                    TriggerPylonArcBurst(fp.Center, Math.Max(1, (int)(Projectile.damage * 0.78f)));
                    break;
                }
            }
        }

        // 12. Battle Sisters Flame Stream slows and lingers gently
        if (IsFlameStream)
            Projectile.velocity *= 0.94f;

        if (Projectile.velocity.LengthSquared() > 0.2f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 5 : 2))
        {
            Lighting.AddLight(Projectile.Center, s.Accent.R / 255f * 0.55f, s.Accent.G / 255f * 0.55f, s.Accent.B / 255f * 0.55f);
            ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, s.PrimaryDust, 1, 2.2f, 0.5f, 0.85f);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (IsThrownAxe)
        {
            Projectile.tileCollide = false;
            Projectile.velocity = -oldVelocity * 0.35f;
            Projectile.localAI[0] = 20f;
            return false;
        }
        if (Key == 321 && Projectile.ai[1] > 0f) // Orc bouncing scrap-nut
        {
            Projectile.ai[1]--;
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.01f) Projectile.velocity.X = -oldVelocity.X * 0.85f;
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.01f) Projectile.velocity.Y = -oldVelocity.Y * 0.85f;
            BattleEffects.Play("Strike", Projectile.Center, 0.35f, 0.25f, 2);
            return false;
        }
        return true;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        var g = target.GetGlobalNPC<InsigniaGlobalNpc>();

        switch (Key)
        {
            case 61: // Ultramarines tactical volley bonus vs 3-stack Tactical Lock
                if (g.TacticalLock >= 3)
                {
                    modifiers.SourceDamage *= 1.32f;
                    modifiers.ArmorPenetration += 18;
                }
                break;
            case 91: // Emperor's Children Crescendo detonates Sonic Echo
                if (g.SonicEchoTicks > 0)
                    modifiers.SourceDamage *= 1.28f;
                break;
            case 190 or 191: // Grey Knights anti-Chaos/Daemon/Boss
                if (DoctrineTargetFilter.IsChaosDaemonOrBoss(target))
                    modifiers.SourceDamage *= 1.25f;
                break;
            case 200 or 201 or 202 or 203: // Deathwatch anti-Xenos/Boss + Kraken extra AP
                if (DoctrineTargetFilter.IsXenosOrBoss(target))
                    modifiers.SourceDamage *= 1.20f;
                if (Key == 201)
                    modifiers.ArmorPenetration += 32;
                break;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        var st = owner.GetModPlayer<InsigniaPlayer>();
        var g = target.GetGlobalNPC<InsigniaGlobalNpc>();
        var s = Spec;

        switch (Key)
        {
            case 0: // Dark Angels plasma bolt builds Capacitor stacks
                target.AddBuff(BuffID.CursedInferno, 150);
                if (Projectile.owner == Main.myPlayer) st.AddStack(1, 4, 300);
                break;
            case 50: // Iron Hands Servo Focus mark
                g.ServoFocusTicks = 240;
                break;
            case 60: // Ultramarines Tactical Lock (0..3)
                g.TacticalLock = Math.Min(3, g.TacticalLock + 1);
                g.TacticalLockTicks = 240;
                break;
            case 90: // Emperor's Children Sonic Echo tag + slow
                g.SonicEchoTicks = 180;
                if (!target.boss) target.AddBuff(BuffID.Slow, 120);
                break;
            case 91: // Crescendo consumes Sonic Echo for burst
                if (g.SonicEchoTicks > 0)
                {
                    g.SonicEchoTicks = 0;
                    if (!Main.dedServ) BattleEffects.Burst(target.Center, s.Accent, 10, 4.8f);
                }
                break;
            case 110: // Night Lords Terror Mark
                g.TerrorMarkTicks = 240;
                target.AddBuff(BuffID.Weak, 180);
                break;
            case 130 or 131: // Death Guard blight poison/venom
                target.AddBuff(BuffID.CursedInferno, 210);
                break;
            case 160: // Word Bearers Hex
                target.AddBuff(ModContent.BuffType<InsigniaHexBuff>(), 240);
                break;
            case 171: // Alpha Legion EMP shock
                target.AddBuff(BuffID.Ichor, 180);
                break;
            case 191: // Grey Knights Aegis mana refund on real hit
                if (Projectile.owner == Main.myPlayer && InsigniaTarget.IsRealEnemyForProcs(target) && Projectile.localAI[1] == 0f)
                {
                    Projectile.localAI[1] = 1f;
                    owner.statMana = Math.Min(owner.statManaMax2, owner.statMana + 18);
                    owner.ManaEffect(18);
                }
                break;
            case 200: target.AddBuff(BuffID.OnFire3, 240); break;       // Hellfire
            case 201: target.AddBuff(BuffID.Ichor, 180); break;         // Kraken
            case 202: ExplodeAoE(68f, 0.55f); break;                    // Vengeance
            case 203: target.AddBuff(BuffID.CursedInferno, 180); break; // Dragonfire
            case 220: // Blood Ravens Foreseen mark
                g.ForeseenTicks = 240;
                break;
            case 260: // Battle Sisters Faith charge
                target.AddBuff(BuffID.OnFire3, 210);
                if (Projectile.owner == Main.myPlayer && Main.rand.NextBool(3))
                    st.AddStack(1, 4, 300);
                break;
            case 270: // Mechanists chain lightning to 2 nearby foes!
                if (Projectile.owner == Main.myPlayer)
                    ChainGalvanic(target, Math.Max(1, (int)(Projectile.damage * 0.52f)), 2);
                break;
            case 290: target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 180); break;
            case 291: target.AddBuff(BuffID.CursedInferno, 180); break;
            case 292: target.AddBuff(BuffID.ShadowFlame, 180); break;
            case 293: target.AddBuff(BuffID.Ichor, 180); break;
            case 300: target.AddBuff(BuffID.Venom, 180); break;
            case 330: // Blue Suits Markerlight tag
                g.MarkerlightTicks = 240;
                owner.MinionAttackTargetNPC = target.whoAmI;
                break;
        }

        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, s.AccentDust, 5, 4.2f, 0.7f, 0.95f);
    }

    public override void OnKill(int timeLeft)
    {
        var s = Spec;

        // Explosive & splitting projectiles (strictly zero tile destruction!)
        if (Key == 100) // Iron Warriors shrapnel mortar splits into 3 downward fragments
        {
            ExplodeAoE(78f, 0.70f);
            if (Projectile.owner == Main.myPlayer)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 fragVel = new Vector2(i * 5.2f + Main.rand.NextFloat(-1f, 1f), -5.5f);
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, fragVel, Type,
                        Math.Max(1, (int)(Projectile.damage * 0.40f)), 2f, Projectile.owner, 101, 0f, 0f);
                }
            }
        }
        else if (Key is 61 or 102 or 280 or 322)
        {
            ExplodeAoE(Key == 280 ? 102f : 80f, Key == 280 ? 0.85f : 0.65f);
        }
        else if (Key == 130) // Death Guard blight glob bursts into clinging acid droplets
        {
            if (Projectile.owner == Main.myPlayer)
            {
                int drops = Projectile.ai[1] > 0f ? 4 : 2;
                for (int i = 0; i < drops; i++)
                {
                    Vector2 v = new Vector2(Main.rand.NextFloat(-4.5f, 4.5f), Main.rand.NextFloat(-5.5f, -2.5f));
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, v, Type,
                        Math.Max(1, (int)(Projectile.damage * 0.35f)), 1f, Projectile.owner, 131, 0f, 0f);
                }
            }
        }

        if (!Main.dedServ && !IsExpandingNova)
            BattleEffects.Burst(Projectile.Center, s.Accent, 6, 3.6f);
    }

    private void ExplodeAoE(float radius, float dmgMult)
    {
        var s = Spec;
        BattleEffects.Play(s.ImpactSound, Projectile.Center, 0.56f, s.Pitch, 3);
        BattleEffects.Kick(Projectile.Center, 2.2f);
        if (!Main.dedServ)
        {
            BattleEffects.Burst(Projectile.Center, s.Accent, 12, 5.2f);
            ImpactRipples.Emit(Projectile.Center, radius * 0.72f, s.Primary, s.Accent, 4f, 14, 0.85f);
        }

        if (Projectile.owner != Main.myPlayer) return;
        int splashDmg = Math.Max(1, (int)(Projectile.damage * dmgMult));
        float rSq = radius * radius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!InsigniaTarget.CanTarget(npc)) continue;
            if (npc.Hitbox.ClosestPointInRect(Projectile.Center).DistanceSQ(Projectile.Center) > rSq) continue;
            int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
            InsigniaTarget.SyncedStrike(npc, splashDmg, hitDir, Projectile.knockBack * 0.65f, Projectile.DamageType);
        }
    }

    private void ChainGalvanic(NPC sourceNpc, int arcDamage, int maxJumps)
    {
        int beamType = ModContent.ProjectileType<InsigniaBeamProj>();
        int jumps = 0;
        Vector2 from = sourceNpc.Center;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == sourceNpc.whoAmI || !InsigniaTarget.CanTarget(npc)) continue;
            float d = from.Distance(npc.Center);
            if (d > 290f || d < 8f) continue;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), from, (npc.Center - from) / d,
                beamType, arcDamage, 2f, Projectile.owner, 270, d, 0f);
            jumps++;
            if (jumps >= maxJumps) break;
        }
    }

    private void TriggerPylonArcBurst(Vector2 pylonPos, int arcDamage)
    {
        int beamType = ModContent.ProjectileType<InsigniaBeamProj>();
        int hit = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!InsigniaTarget.CanTarget(npc)) continue;
            float d = pylonPos.Distance(npc.Center);
            if (d > 380f || d < 8f) continue;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), pylonPos, (npc.Center - pylonPos) / d,
                beamType, arcDamage, 3f, Projectile.owner, 270, d, 1f);
            hit++;
            if (hit >= 5) break;
        }
        if (hit > 0)
            BattleEffects.Play("Gauss", pylonPos, 0.58f, 0.22f, 2);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var s = Spec;
        Color accent = Key is >= 290 and <= 293 ? InsigniaBladeProj.ChaosAspectColor(Key - 290) : s.Accent;
        if (Key is >= 200 and <= 203)
        {
            accent = (Key - 200) switch
            {
                0 => new Color(255, 118, 48),
                1 => new Color(102, 224, 255),
                2 => new Color(242, 74, 128),
                _ => new Color(172, 248, 92)
            };
        }

        // 1. Thrown Frostfang Axe
        if (IsThrownAxe)
        {
            BattleEffects.Trail(Projectile, s.Accent, 8f);
            InsigniaArt.DrawWorldSilhouette(2, Projectile.Center, Projectile.rotation, 1.05f, false, lightColor, 0.6f);
            return false;
        }

        // 2. Delayed Unstable Plasma Orb
        if (IsDelayedOrb)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(Projectile.localAI[0] * 0.45f);
            float sz = 14f + pulse * 8f + Projectile.ai[2] * 2f;
            InsigniaArt.DrawDiamond(Projectile.Center, sz, s.Primary, accent, InsigniaArt.CoreWhite, 0.95f);
            ArsenalFx.ShockRing(Projectile.Center, 22f + pulse * 10f, s.Primary, accent, 2f, 12, 0.72f);
            return false;
        }

        // 3. Expanding Sanctic / Miracle Nova Ring
        if (IsExpandingNova)
        {
            float activeTick = Projectile.localAI[0] - Projectile.ai[1];
            if (activeTick < 0f) return false;
            float prog = Math.Clamp(activeTick / 22f, 0f, 1f);
            float r = 24f + prog * 175f;
            float alpha = 1f - prog * 0.85f;
            ArsenalFx.ShockRing(Projectile.Center, r, s.Primary, accent, 8f * (1f - prog * 0.5f), 24, alpha);
            return false;
        }

        // 4. Energy wave crescents & sonic rings
        if (IsWaveArc)
        {
            float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
            float rot = Projectile.rotation;
            float span = Key is 90 or 91 ? 1.55f : 1.25f;
            float radius = Key is 90 or 91 ? 20f + Projectile.localAI[0] * 0.85f : 26f;
            ArsenalFx.SlashRibbon(Projectile.Center - rot.ToRotationVector2() * (radius * 0.6f),
                radius, 10f, rot - span * 0.5f, rot + span * 0.5f, s.Shadow, accent, InsigniaArt.CoreWhite, 8, fade);
            return false;
        }

        // 5. Sanctified Flame Stream
        if (IsFlameStream)
        {
            float fade = Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
            float sz = 10f + (1f - fade) * 14f;
            InsigniaArt.DrawDiamond(Projectile.Center, sz, s.Primary, accent, InsigniaArt.CoreWhite, fade * 0.9f);
            return false;
        }

        // 6. Crisp 2x2 pixel tracer bolt with bold outline & trailing tail
        BattleEffects.Trail(Projectile, accent, Key is 280 or 100 or 241 ? 8f : 5f);
        Vector2 d = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float len = Key is 170 or 171 or 270 or 330 ? 22f : 14f;
        float thick = Key is 280 or 100 or 102 or 241 or 322 ? 8f : 6f;
        ArsenalFx.PixelLine(Projectile.Center - d * len, Projectile.Center + d * 4f, InsigniaArt.InkDark, thick + 4f);
        ArsenalFx.PixelLine(Projectile.Center - d * len, Projectile.Center + d * 4f, s.Primary, thick + 2f);
        ArsenalFx.PixelLine(Projectile.Center - d * (len * 0.7f), Projectile.Center + d * 4f, accent, thick - 2f);
        ArsenalFx.PixelRect(Projectile.Center + d * 2f, 4f, 4f, Projectile.rotation, InsigniaArt.CoreWhite);
        return false;
    }
}
