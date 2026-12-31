using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Persistent tactical fields, barriers, turrets, banners, clouds, ritual circles, flares, pylons, and obelisks.
/// ai[0] = factionId * 10 + variant
/// ai[1] = total duration in ticks
/// ai[2] = delay / overclock / facing / auxiliary synced state
/// </summary>
public sealed class InsigniaFieldProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/Pylon";

    private int Key => (int)Projectile.ai[0];
    private int FactionId => Key / 10;
    private InsigniaSpec Spec => InsigniaCatalog.Get(FactionId);

    private float Radius => Key switch
    {
        10 => 42f,  // White Scars lightning pillar
        30 => 56f,  // Imperial Fists Bastion barrier
        70 => 46f,  // Salamanders magma geyser
        130 => 98f, // Death Guard Miasma Trench
        160 => 118f,// Word Bearers Dark Litany circle
        180 => 150f,// Black Templars Crusade Banner aura
        210 => 136f,// Black Legion Warp Tear
        290 => 90f, // Chaos Eightfold Star
        _ => 36f
    };

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 180;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        // Passive utility/turret/flare/pylon/decoy/obelisk fields deal damage via their shots/pulses, not direct contact
        if (Key is 50 or 170 or 240 or 270 or 310)
            return false;

        // Delayed geyser / lightning pillar waits for stagger tick
        if (Key is 10 or 70 && Projectile.localAI[1] < Projectile.ai[2])
            return false;

        // Black Legion Warp Tear deals its burst on final 4 ticks
        if (Key == 210)
            return Projectile.timeLeft <= 4 ? null : false;

        return null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Key is 10 or 70)
        {
            // Vertical column for lightning pillar / magma geyser
            Rectangle col = new((int)(Projectile.Center.X - 24), (int)(Projectile.Center.Y - 140), 48, 150);
            return col.Intersects(targetHitbox);
        }

        float r = Radius;
        return targetHitbox.ClosestPointInRect(Projectile.Center).DistanceSQ(Projectile.Center) <= r * r;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 2200f * 2200f)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.localAI[1] == 0f)
        {
            var s = Spec;
            Projectile.DamageType = s.DamageClass;
            Projectile.ArmorPenetration = s.ArmorPen;
            Projectile.timeLeft = Math.Max(20, (int)Projectile.ai[1]);
            if (Key == 130) Projectile.localNPCHitCooldown = 26;
            else if (Key is 160 or 180 or 290) Projectile.localNPCHitCooldown = 32;
        }

        Projectile.localAI[1]++;
        bool isOwner = Projectile.owner == Main.myPlayer;
        var spec = Spec;

        switch (Key)
        {
            case 10: // White Scars Storm Lightning Pillar
                if (Projectile.localAI[1] == Projectile.ai[2] + 1f && !Main.dedServ)
                {
                    BattleEffects.Play("Strike", Projectile.Center, 0.45f, 0.22f, 2);
                    BattleEffects.Burst(Projectile.Center, spec.Accent, 8, 4.5f);
                }
                break;

            case 30: // Imperial Fists Bastion Barrier — intercepts regular hostile projectiles & charges owner's maul!
            {
                Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
                Projectile.Center = owner.MountedCenter + aim * 58f;
                if (Projectile.localAI[1] % 2 == 0)
                {
                    float rSq = 54f * 54f;
                    foreach (Projectile hp in Main.ActiveProjectiles)
                    {
                        if (!hp.hostile || hp.damage <= 0 || hp.width > 48 || hp.height > 48) continue;
                        if (hp.Center.DistanceSQ(Projectile.Center) > rSq) continue;
                        hp.Kill();
                        if (isOwner)
                            owner.GetModPlayer<InsigniaPlayer>().AddStack(1, 3, 360);
                        BattleEffects.Play("Shield", hp.Center, 0.50f, 0.16f, 2);
                        if (!Main.dedServ) BattleEffects.Burst(hp.Center, spec.Accent, 8, 4f);
                        break; // At most 1 intercept per check tick for perf & fairness
                    }
                }
                break;
            }

            case 50: // Iron Hands Gorgon Servo-Turret — fires synced laser bolts at Servo Focus / nearest foe
            {
                if (Projectile.ai[2] > 0f) Projectile.ai[2]--; // Overclock timer
                int fireRate = Projectile.ai[2] > 0f ? 15 : 24;
                if (isOwner && (int)Projectile.localAI[1] % fireRate == 0)
                {
                    int target = InsigniaTarget.FindNearest(Projectile.Center, 560f, requireLoS: true,
                        scoreBias: n => n.GetGlobalNPC<InsigniaGlobalNpc>().ServoFocusTicks > 0 ? 0.15f : 1f);
                    if (target >= 0)
                    {
                        Vector2 d = (Main.npc[target].Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, d * 18f,
                            ModContent.ProjectileType<InsigniaBoltProj>(), Projectile.damage, 2f, Projectile.owner, 51, 0f, 0f);
                        BattleEffects.Play("Las", Projectile.Center, 0.35f, 0.18f, 2);
                    }
                }
                break;
            }

            case 70: // Salamanders Magma Geyser
                if (Projectile.localAI[1] == Projectile.ai[2] + 1f && !Main.dedServ)
                {
                    BattleEffects.Play("Melta", Projectile.Center, 0.48f, -0.06f, 2);
                    ArsenalFx.DirectionalSparks(Projectile.Center, -Vector2.UnitY, DustID.Torch, 8, 5.5f, 0.45f, 1.2f);
                }
                break;

            case 130: // Death Guard Plague Miasma Trench — buffs owner inside
                if (owner.Center.DistanceSQ(Projectile.Center) <= Radius * Radius)
                    owner.AddBuff(ModContent.BuffType<InsigniaMiasmaBuff>(), 10);
                break;

            case 160: // Word Bearers Dark Litany Ritual Circle — detonates Hexed foes at climax!
                if (Projectile.timeLeft == 4)
                {
                    BattleEffects.Play("Rift", Projectile.Center, 0.62f, -0.08f, 2);
                    if (!Main.dedServ) BattleEffects.Burst(Projectile.Center, spec.Accent, 14, 5.8f);
                    if (isOwner)
                    {
                        float rSq = (Radius + 24f) * (Radius + 24f);
                        foreach (NPC npc in Main.ActiveNPCs)
                        {
                            if (!InsigniaTarget.CanTarget(npc)) continue;
                            if (npc.Center.DistanceSQ(Projectile.Center) > rSq) continue;
                            var g = npc.GetGlobalNPC<InsigniaGlobalNpc>();
                            int burstDmg = g.HexedTicks > 0 ? (int)(Projectile.damage * 2.15f) : Projectile.damage;
                            if (g.HexedTicks > 0)
                            {
                                g.HexedTicks = 0;
                                if (InsigniaTarget.IsRealEnemyForProcs(npc))
                                {
                                    owner.statMana = Math.Min(owner.statManaMax2, owner.statMana + 15);
                                    owner.ManaEffect(15);
                                }
                            }
                            InsigniaTarget.SyncedStrike(npc, Math.Max(1, burstDmg), npc.Center.X >= Projectile.Center.X ? 1 : -1, 4f, DamageClass.Magic);
                        }
                    }
                }
                break;

            case 170: // Alpha Legion Holo-Sniper Decoy — visual flash decays cleanly
                if (Projectile.localAI[1] > 1f && Projectile.localAI[1] < 20f)
                {
                    // Initial shimmer handled in PreDraw
                }
                break;

            case 180: // Black Templars Crusade Vow Banner — buffs owner inside aura
                if (owner.Center.DistanceSQ(Projectile.Center) <= Radius * Radius)
                    owner.AddBuff(ModContent.BuffType<InsigniaVowBuff>(), 10);
                break;

            case 210: // Black Legion Warp Tear — pulls nearby non-boss enemies inward then implodes!
                if (Projectile.timeLeft > 6)
                {
                    if ((int)Projectile.localAI[1] % 3 == 0)
                    {
                        float pullR = Radius * 1.25f;
                        foreach (NPC npc in Main.ActiveNPCs)
                        {
                            if (!InsigniaTarget.CanTarget(npc, allowDummy: false) || npc.boss || npc.knockBackResist <= 0.05f) continue;
                            Vector2 toTear = Projectile.Center - npc.Center;
                            float d = toTear.Length();
                            if (d > pullR || d < 18f) continue;
                            npc.velocity = Vector2.Lerp(npc.velocity, (toTear / d) * 6.5f, 0.22f);
                        }
                    }
                }
                else if (Projectile.timeLeft == 4)
                {
                    BattleEffects.Play("Strike", Projectile.Center, 0.68f, -0.15f, 2);
                    BattleEffects.Kick(Projectile.Center, 3.2f);
                    if (!Main.dedServ) BattleEffects.Burst(Projectile.Center, spec.Accent, 14, 6f);
                }
                break;

            case 240: // Imperial Guard Artillery Flare — 0.9s telegraph then 3 falling Basilisk shells!
                if (isOwner && Projectile.localAI[1] is 54f or 68f or 82f)
                {
                    int idx = (int)((Projectile.localAI[1] - 54f) / 14f);
                    float offsetX = (idx - 1) * 58f + Main.rand.NextFloat(-16f, 16f);
                    Vector2 sky = Projectile.Center + new Vector2(offsetX - 60f, -540f);
                    Vector2 shellVel = new(2.2f, 13.5f);
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), sky, shellVel,
                        ModContent.ProjectileType<InsigniaBoltProj>(), Projectile.damage, Projectile.knockBack,
                        Projectile.owner, 241, Projectile.Center.Y, 0f);
                    BattleEffects.Play("Missile", sky, 0.50f, -0.2f, 2);
                }
                break;

            case 270: // Mechanists Brass Servo-Coil Pylon — cools down discharge timer
                if (Projectile.ai[2] > 0f) Projectile.ai[2]--;
                break;

            case 290: // Chaos Eightfold Star — fires alternating 4-aspect daemon bolts!
                if (isOwner && (int)Projectile.localAI[1] % 22 == 0)
                {
                    int step = (int)(Projectile.localAI[1] / 22f) % 4;
                    int boltType = ModContent.ProjectileType<InsigniaBoltProj>();
                    for (int k = 0; k < 2; k++)
                    {
                        float ang = Projectile.localAI[1] * 0.08f + k * MathHelper.Pi + step * 0.4f;
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, ang.ToRotationVector2() * 12.5f,
                            boltType, Math.Max(1, (int)(Projectile.damage * 0.65f)), 2f, Projectile.owner, 290 + step, 0f, 0f);
                    }
                    BattleEffects.Play("Warp", Projectile.Center, 0.36f, 0.1f, 2);
                }
                break;

            case 310: // Tomb Dynasty Gauss Tether Obelisk — gentle bobbing visual
                break;
        }

        if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 12 : 5))
        {
            Lighting.AddLight(Projectile.Center, spec.Accent.R / 255f * 0.6f, spec.Accent.G / 255f * 0.6f, spec.Accent.B / 255f * 0.6f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Key == 70) // Salamanders Magma Geyser applies Magma Brand + Hellfire
        {
            target.GetGlobalNPC<InsigniaGlobalNpc>().MagmaBrandTicks = 240;
            target.AddBuff(BuffID.OnFire3, 210);
        }
        else if (Key == 130)
        {
            target.AddBuff(BuffID.CursedInferno, 180);
        }
        else if (Key == 160)
        {
            target.AddBuff(ModContent.BuffType<InsigniaHexBuff>(), 180);
        }
        else if (Key == 180)
        {
            target.AddBuff(BuffID.OnFire3, 150);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var s = Spec;
        float t = Projectile.localAI[1];
        float fade = Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        float pulse = 0.5f + 0.5f * MathF.Sin(t * 0.16f);
        Vector2 c = Projectile.Center;

        switch (Key)
        {
            case 10: // White Scars Lightning Pillar
                if (t < Projectile.ai[2]) return false;
                ArsenalFx.JaggedBolt(c - Vector2.UnitY * 140f, c + Vector2.UnitY * 12f, s.Accent, InsigniaArt.CoreWhite, 6f, 12f, (int)(t / 3) * 13 + Projectile.whoAmI, 7, fade);
                ArsenalFx.ShockRing(c, 22f, s.Secondary, s.Accent, 2f, 10, fade);
                break;

            case 30: // Imperial Fists Bastion Shield Wall
            {
                Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Vector2 perp = new(-aim.Y, aim.X);
                ArsenalFx.PixelLine(c - perp * 44f, c + perp * 44f, InsigniaArt.InkDark * fade, 14f);
                ArsenalFx.PixelLine(c - perp * 42f, c + perp * 42f, s.Primary * fade, 10f);
                ArsenalFx.PixelLine(c - perp * 36f, c + perp * 36f, s.Accent * (fade * (0.7f + 0.3f * pulse)), 4f);
                InsigniaArt.DrawDiamond(c, 12f, s.Secondary, s.Accent, InsigniaArt.CoreWhite, fade);
                break;
            }

            case 50: // Iron Hands Hovering Gorgon Servo-Turret
            {
                Vector2 bob = c + new Vector2(0f, MathF.Sin(t * 0.1f) * 4f);
                bool overclock = Projectile.ai[2] > 0f;
                ArsenalFx.PixelRect(bob, 22f, 14f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(bob, 18f, 10f, 0f, s.Primary);
                ArsenalFx.PixelRect(bob + new Vector2(0f, -6f), 12f, 4f, 0f, s.Secondary);
                InsigniaArt.DrawDiamond(bob, overclock ? 10f : 6f, s.Primary, s.Accent, InsigniaArt.CoreWhite, fade);
                if (overclock) ArsenalFx.ShockRing(bob, 18f + pulse * 4f, s.Secondary, s.Accent, 2f, 10, 0.7f);
                break;
            }

            case 70: // Salamanders Magma Geyser
                if (t < Projectile.ai[2])
                {
                    ArsenalFx.ShockRing(c, 18f, s.Primary, s.Accent, 2f, 10, 0.7f);
                    return false;
                }
                InsigniaArt.DrawTriBeam(c + Vector2.UnitY * 8f, c - Vector2.UnitY * (120f * fade + 16f), s.Primary, s.Accent, InsigniaArt.CoreWhite, 14f * fade + 4f, fade);
                break;

            case 130: // Death Guard Miasma Trench Cloud
                ArsenalFx.ShockRing(c, Radius * (0.9f + 0.06f * pulse), s.Primary, s.Accent, 4f, 20, fade * 0.75f);
                for (int i = 0; i < 4; i++)
                {
                    float a = t * 0.025f + i * MathHelper.PiOver2;
                    Vector2 p = c + a.ToRotationVector2() * (Radius * 0.45f);
                    InsigniaArt.DrawDiamond(p, 16f + pulse * 4f, s.Primary, s.Accent, s.Highlight, fade * 0.52f);
                }
                break;

            case 160: // Word Bearers Dark Litany Ritual Circle
                ArsenalFx.ShockRing(c, Radius, s.Primary, s.Accent, 4f, 24, fade * 0.9f);
                InsigniaArt.DrawStarburst(c, Radius * 0.75f, s.Primary, s.Accent, 6, t * 0.04f, fade * 0.72f);
                InsigniaArt.DrawDiamond(c, 14f + pulse * 6f, s.Primary, s.Accent, InsigniaArt.CoreWhite, fade);
                break;

            case 170: // Alpha Legion Holo-Sniper Decoy Silhouette
            {
                float dir = Projectile.ai[2] < 0f ? -1f : 1f;
                ArsenalFx.PixelRect(c, 18f, 38f, 0f, s.Primary * (0.45f * fade));
                ArsenalFx.PixelRect(c - Vector2.UnitY * 14f, 12f, 10f, 0f, s.Accent * (0.65f * fade));
                InsigniaArt.DrawWorldSilhouette(17, c + new Vector2(dir * 10f, -2f), dir < 0f ? MathHelper.Pi : 0f, 0.9f, dir < 0f, s.Accent * (0.8f * fade), 0.7f);
                break;
            }

            case 180: // Black Templars Crusade Vow Banner
                ArsenalFx.ShockRing(c, Radius, s.Secondary, s.Accent, 2f, 24, fade * 0.55f);
                ArsenalFx.PixelLine(c + Vector2.UnitY * 6f, c - Vector2.UnitY * 56f, InsigniaArt.InkDark, 8f);
                ArsenalFx.PixelLine(c + Vector2.UnitY * 6f, c - Vector2.UnitY * 56f, s.Secondary, 4f);
                ArsenalFx.PixelRect(c + new Vector2(12f, -38f), 22f, 26f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(c + new Vector2(12f, -38f), 18f, 22f, 0f, s.Primary);
                ArsenalFx.PixelRect(c + new Vector2(12f, -38f), 12f, 4f, 0f, s.Accent);
                ArsenalFx.PixelRect(c + new Vector2(12f, -38f), 4f, 14f, 0f, s.Accent);
                break;

            case 210: // Black Legion Diagonal Warp Tear
            {
                Vector2 slash = new Vector2(0.75f, -0.66f);
                float len = 46f + (1f - fade) * 24f;
                InsigniaArt.DrawTriBeam(c - slash * len, c + slash * len, s.Primary, s.Accent, InsigniaArt.CoreWhite, 10f + pulse * 6f, fade);
                ArsenalFx.ShockRing(c, Radius * fade, s.Secondary, s.Accent, 2f, 16, 0.55f);
                break;
            }

            case 240: // Imperial Guard Artillery Signal Flare
                ArsenalFx.PixelRect(c, 10f, 10f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(c, 6f, 6f, 0f, s.Accent);
                InsigniaArt.DrawTriBeam(c, c - Vector2.UnitY * 180f, s.Primary, s.Accent, InsigniaArt.CoreWhite, 4f, 0.55f + 0.35f * pulse);
                ArsenalFx.ShockRing(c, 68f * (0.7f + 0.3f * pulse), s.Primary, s.Accent, 2f, 18, 0.72f);
                break;

            case 270: // Mechanists Brass Servo-Coil Pylon
            {
                Vector2 bob = c + new Vector2(0f, MathF.Sin(t * 0.1f) * 5f);
                ArsenalFx.PixelRect(bob, 16f, 34f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(bob, 12f, 30f, 0f, s.Primary);
                ArsenalFx.PixelRect(bob - Vector2.UnitY * 8f, 18f, 4f, 0f, s.Secondary);
                ArsenalFx.PixelRect(bob + Vector2.UnitY * 4f, 18f, 4f, 0f, s.Secondary);
                InsigniaArt.DrawDiamond(bob - Vector2.UnitY * 18f, 10f + pulse * 4f, s.Secondary, s.Accent, InsigniaArt.CoreWhite, fade);
                ArsenalFx.ShockRing(bob, 95f, s.Secondary, s.Accent, 2f, 18, 0.38f * fade);
                break;
            }

            case 290: // Chaos Eightfold Star Field
                InsigniaArt.DrawStarburst(c, 58f + pulse * 10f, s.Secondary, s.Accent, 8, t * 0.05f, fade * 0.9f);
                ArsenalFx.ShockRing(c, 64f, s.Primary, s.Accent, 3f, 16, fade * 0.7f);
                break;

            case 310: // Tomb Dynasty Gauss Tether Obelisk
            {
                Vector2 bob = c + new Vector2(0f, MathF.Sin(t * 0.09f) * 6f);
                InsigniaArt.DrawDiamond(bob, 24f, s.Primary, s.Secondary, s.Accent, fade);
                InsigniaArt.DrawDiamond(bob, 10f + pulse * 4f, s.Primary, s.Accent, InsigniaArt.CoreWhite, fade);
                ArsenalFx.ShockRing(bob, 28f + pulse * 4f, s.Primary, s.Accent, 2f, 8, 0.68f * fade);
                break;
            }
        }

        return false;
    }
}
