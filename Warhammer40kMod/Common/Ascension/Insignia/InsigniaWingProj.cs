using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Active homing, orbiting, and terrain-bounding entities for Insignia weapons:
/// 20  = Space Wolves Spectral Frost-Wolf (bounds across terrain & leaps at enemies, shatters Frostburn!)
/// 140 = Thousand Sons Hovering Phantom Khopesh Blade (orbits player -> launches on RMB Aether Volley!)
/// 300 = Hive Seeker Ripper Spore (hounds Synapse-tagged prey & bursts into venom!)
/// 330 = Blue Suits Orbiting Disc Drone (orbits player, fires pulse bolts & synced Rail-Beams!)
/// </summary>
public sealed class InsigniaWingProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/ThunderWing";

    private int Key => (int)Projectile.ai[0];
    private int FactionId => Key / 10;
    private InsigniaSpec Spec => InsigniaCatalog.Get(FactionId);

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.penetrate = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 240;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override bool? CanDamage()
    {
        // Orbiting Thousand Sons blades & Tau Disc Drones don't deal contact damage while passively orbiting
        if (Key == 140 && Projectile.ai[1] == 0f) return false;
        if (Key == 330) return false;
        return null;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 2000f * 2000f)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.localAI[1] == 0f)
        {
            var s = Spec;
            Projectile.DamageType = s.DamageClass;
            Projectile.ArmorPenetration = s.ArmorPen;
            if (Key == 20) { Projectile.tileCollide = true; Projectile.penetrate = 3; Projectile.timeLeft = 140; }
            else if (Key == 140) { Projectile.penetrate = 3; Projectile.timeLeft = 420; }
            else if (Key == 300) { Projectile.penetrate = 1; Projectile.timeLeft = 220; }
            else if (Key == 330) { Projectile.penetrate = -1; Projectile.timeLeft = 600; }
        }

        Projectile.localAI[1]++;
        bool isOwner = Projectile.owner == Main.myPlayer;
        var spec = Spec;

        switch (Key)
        {
            case 20: // Space Wolves Spectral Frost-Wolf — bounds across ground and leaps at prey!
            {
                Projectile.velocity.Y += 0.34f;
                int target = InsigniaTarget.FindNearest(Projectile.Center, 480f, requireLoS: true);
                if (target >= 0)
                {
                    Vector2 delta = Main.npc[target].Center - Projectile.Center;
                    float desiredX = MathF.Sign(delta.X) * 11.5f;
                    Projectile.velocity.X = MathHelper.Lerp(Projectile.velocity.X, desiredX, 0.14f);
                    if (delta.Y < -24f && Projectile.velocity.Y >= 0f && (int)Projectile.localAI[1] % 22 == 0)
                        Projectile.velocity.Y = -8.5f;
                }
                Projectile.spriteDirection = Projectile.velocity.X < 0f ? -1 : 1;
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            }

            case 140: // Thousand Sons Hovering Phantom Khopesh Blade
            {
                if (Projectile.ai[1] == 0f) // Orbiting state around player
                {
                    if (owner.HeldItem?.ModItem is not SealWeapon14)
                    {
                        Projectile.Kill();
                        return;
                    }
                    Projectile.timeLeft = 60;
                    float orbitAng = Main.GameUpdateCount * 0.06f + Projectile.ai[2] * MathHelper.PiOver2;
                    Vector2 desiredPos = owner.MountedCenter + new Vector2(MathF.Cos(orbitAng) * 44f, MathF.Sin(orbitAng) * 26f - 20f);
                    Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, 0.24f);
                    Projectile.velocity = Vector2.Zero;
                    Projectile.rotation = orbitAng + MathHelper.PiOver2;
                }
                else // Launched state — homes crisply into enemies!
                {
                    int target = InsigniaTarget.FindNearest(Projectile.Center, 520f, requireLoS: false);
                    if (target >= 0)
                    {
                        Vector2 desired = (Main.npc[target].Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 21f;
                        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.16f);
                    }
                    Projectile.rotation = Projectile.velocity.ToRotation();
                }
                break;
            }

            case 300: // Hive Seeker Ripper Spore — aggressively hounds Synapse-tagged prey!
            {
                int target = InsigniaTarget.FindNearest(Projectile.Center, 600f, requireLoS: false,
                    scoreBias: n => n.GetGlobalNPC<InsigniaGlobalNpc>().SynapseTagTicks > 0 ? 0.12f : 1f);
                if (target >= 0)
                {
                    Vector2 desired = (Main.npc[target].Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 14.5f;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
                }
                else
                {
                    Vector2 idle = owner.MountedCenter + new Vector2(MathF.Cos(Projectile.localAI[1] * 0.12f + Projectile.ai[2] * 2f) * 52f, -34f);
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, (idle - Projectile.Center) * 0.15f, 0.18f);
                }
                Projectile.rotation = Projectile.velocity.ToRotation();
                break;
            }

            case 330: // Blue Suits Orbiting Disc Drone — stays beside owner & fires periodic pulse support bolts!
            {
                if (owner.HeldItem?.ModItem is not SealWeapon33)
                {
                    // Drones gently disengage after 3 seconds if weapon is holstered
                    if (Projectile.timeLeft > 180) Projectile.timeLeft = 180;
                }
                int slot = (int)Projectile.ai[2];
                float side = slot % 2 == 0 ? -1f : 1f;
                float bob = MathF.Sin(Main.GameUpdateCount * 0.09f + slot * 2.1f) * 7f;
                Vector2 targetPos = owner.MountedCenter + new Vector2(side * 46f, -36f + bob);
                Projectile.Center = Vector2.Lerp(Projectile.Center, targetPos, 0.22f);
                Projectile.velocity = Vector2.Zero;

                if (isOwner && (int)Projectile.localAI[1] % 34 == (slot * 17) % 34)
                {
                    int target = InsigniaTarget.FindNearest(Projectile.Center, 580f, requireLoS: true,
                        scoreBias: n => n.GetGlobalNPC<InsigniaGlobalNpc>().MarkerlightTicks > 0 ? 0.14f : 1f);
                    if (target >= 0)
                    {
                        Vector2 d = (Main.npc[target].Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, d * 18f,
                            ModContent.ProjectileType<InsigniaBoltProj>(), Projectile.damage, 2f, Projectile.owner, 331, 0f, 0f);
                        BattleEffects.Play("Las", Projectile.Center, 0.30f, 0.28f, 2);
                    }
                }
                break;
            }
        }

        if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 6 : 3))
        {
            Lighting.AddLight(Projectile.Center, spec.Accent.R / 255f * 0.55f, spec.Accent.G / 255f * 0.55f, spec.Accent.B / 255f * 0.55f);
            ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, spec.AccentDust, 1, 2.0f, 0.5f, 0.85f);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Key == 20) // Frost-wolf bounds smoothly over terrain!
        {
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.01f)
                Projectile.velocity.Y = -7.2f;
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.01f)
            {
                Projectile.velocity.Y = -8.5f;
                Projectile.velocity.X = oldVelocity.X * 0.85f;
            }
            return false;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Space Wolves Spectral Wolf shatters Frostburn2 for bonus burst damage!
        if (Key == 20 && target.HasBuff(BuffID.Frostburn2))
            modifiers.SourceDamage *= 1.32f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        var s = Spec;
        if (Key == 300)
        {
            target.AddBuff(BuffID.Venom, 240);
            BattleEffects.Play("Spit", target.Center, 0.44f, 0.14f, 2);
        }
        else if (Key == 20)
        {
            target.AddBuff(BuffID.Frostburn2, 180);
        }

        if (!Main.dedServ)
            BattleEffects.Burst(target.Center, s.Accent, 7, 4.2f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var s = Spec;
        Vector2 c = Projectile.Center;
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GameUpdateCount * 0.18f + Projectile.whoAmI);

        switch (Key)
        {
            case 20: // Spectral Frost-Wolf (2x2 pixel bounding wolf silhouette!)
            {
                BattleEffects.Trail(Projectile, s.Accent, 6f);
                int dir = Projectile.spriteDirection < 0 ? -1 : 1;
                ArsenalFx.PixelRect(c, 24f, 12f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(c, 20f, 8f, 0f, s.Primary);
                ArsenalFx.PixelRect(c + new Vector2(dir * 10f, -4f), 10f, 10f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(c + new Vector2(dir * 10f, -4f), 6f, 6f, 0f, s.Accent);
                ArsenalFx.PixelRect(c + new Vector2(dir * 12f, -5f), 2f, 2f, 0f, InsigniaArt.CoreWhite);
                ArsenalFx.PixelLine(c - new Vector2(dir * 10f, 0f), c - new Vector2(dir * 18f, 6f), s.Accent, 4f);
                break;
            }

            case 140: // Hovering Phantom Khopesh Blade
            {
                if (Projectile.ai[1] > 0f)
                    BattleEffects.Trail(Projectile, s.Accent, 6f);
                Vector2 d = Projectile.rotation.ToRotationVector2();
                ArsenalFx.PixelLine(c - d * 12f, c + d * 14f, InsigniaArt.InkDark, 8f);
                ArsenalFx.PixelLine(c - d * 10f, c + d * 12f, s.Secondary, 4f);
                ArsenalFx.PixelLine(c - d * 6f, c + d * 14f, s.Accent, 2f);
                InsigniaArt.DrawDiamond(c + d * 12f, 6f, s.Primary, s.Accent, InsigniaArt.CoreWhite, 0.9f);
                break;
            }

            case 300: // Hive Seeker Ripper Spore
            {
                BattleEffects.Trail(Projectile, s.Accent, 5f);
                Vector2 d = Projectile.rotation.ToRotationVector2();
                ArsenalFx.PixelRect(c, 16f, 12f, Projectile.rotation, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(c, 12f, 8f, Projectile.rotation, s.Primary);
                ArsenalFx.PixelRect(c + d * 4f, 6f, 4f, Projectile.rotation, s.Secondary);
                ArsenalFx.PixelRect(c - d * 4f, 6f, 6f, Projectile.rotation, s.Accent);
                break;
            }

            case 330: // Blue Suits Orbiting Disc Drone
            {
                ArsenalFx.PixelRect(c, 26f, 10f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(c, 22f, 6f, 0f, s.Secondary);
                ArsenalFx.PixelRect(c - Vector2.UnitY * 3f, 16f, 4f, 0f, s.Primary);
                ArsenalFx.PixelRect(c + Vector2.UnitY * 5f, 10f, 6f, 0f, InsigniaArt.InkDark);
                ArsenalFx.PixelRect(c + Vector2.UnitY * 5f, 6f, 2f, 0f, s.Accent);
                InsigniaArt.DrawDiamond(c, 6f + pulse * 2f, s.Primary, s.Accent, InsigniaArt.CoreWhite, 0.95f);
                break;
            }
        }

        return false;
    }
}
