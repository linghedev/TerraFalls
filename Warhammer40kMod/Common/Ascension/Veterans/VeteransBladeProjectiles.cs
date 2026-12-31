using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Common.Ascension;

// ---------------------------------------------------------------------------
// 6. POWER SWORD RMB — Disruption Field Guard & Parry Riposte Thrust
// ---------------------------------------------------------------------------
public sealed class VeteransPowerGuardProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/PowerSword";

    private const int GuardDuration = 27;   // 0.45s active guard window
    private const int ThrustDuration = 14;  // Proactive thrust or empowered riposte lunge

    // ai[0]: 0 = Guard Stance, 1 = Riposte Counter (Parry Success), 2 = Proactive Disruption Thrust
    private int Phase => (int)Projectile.ai[0];
    private bool IsGuard => Phase == 0;
    private bool IsRiposte => Phase == 1;
    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;

    private int _lastVisualPhase = -1;
    private bool _riposteFired;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 16;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (IsGuard) return false;
        float t = Projectile.ai[1] / ThrustDuration;
        return t is >= 0.12f and <= 0.80f ? null : false;
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed || p.HeldItem?.ModItem is not PowerSword)
        {
            Projectile.Kill();
            return;
        }

        bool isOwner = Projectile.owner == Main.myPlayer;
        if (Projectile.localAI[0] == 0f)
        {
            _lastVisualPhase = Phase;
            if (!Main.dedServ)
            {
                BattleEffects.Play("Shield", Arm, 0.54f, 0.16f, 2);
                ArsenalFx.DirectionalSparks(Arm + Vector2.UnitX * (Facing * 20f), Vector2.UnitX * Facing, DustID.Electric, 6, 3.2f, 0.8f, 0.95f);
            }
            if (isOwner)
                p.GetModPlayer<VeteransPlayer>().StartPowerGuard(GuardDuration, Facing);
        }

        Projectile.localAI[0]++;
        Projectile.ai[1]++;

        // Detect phase transition on remote clients for audio/visual feedback
        if (!Main.dedServ && !isOwner && _lastVisualPhase != Phase)
        {
            PlayTransitionFx(Phase == 1);
            _lastVisualPhase = Phase;
        }

        if (IsGuard)
        {
            if (isOwner)
            {
                var vp = p.GetModPlayer<VeteransPlayer>();
                if (vp.ConsumePowerParry(out Vector2 riposteDir))
                {
                    // Timed Parry Success!
                    Projectile.ai[0] = 1f;
                    Projectile.ai[1] = 0f;
                    Projectile.velocity = riposteDir;
                    Projectile.netUpdate = true;
                    _lastVisualPhase = 1;

                    // Refund 50% of Guard cooldown on a real enemy parry (never on practice/debug)
                    if (!VeteransUtil.IsPracticeOrDebug(p))
                        vp.PowerGuardCooldown = Math.Min(vp.PowerGuardCooldown, VeteransPlayer.PowerGuardCooldownMax / 2);

                    // Post-parry i-frame cushion so the riposte thrust doesn't immediately trade hits
                    p.SetImmuneTimeForAllTypes(Math.Max(p.immuneTime, 24));
                    vp.BeginStep(riposteDir * 11.2f, 7, fallThrough: false, fallGrace: 24);
                    PlayTransitionFx(true);
                }
                else if (Projectile.ai[1] >= GuardDuration)
                {
                    // Guard window finished without incoming hit -> deliberate Disruption Thrust
                    Vector2 aimDir = (Main.MouseWorld - Arm).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing));
                    Projectile.ai[0] = 2f;
                    Projectile.ai[1] = 0f;
                    Projectile.velocity = aimDir;
                    Projectile.netUpdate = true;
                    _lastVisualPhase = 2;

                    vp.BeginStep(aimDir * 6.8f, 5, fallThrough: false, fallGrace: 18);
                    PlayTransitionFx(false);
                }
            }
        }
        else
        {
            // Fire twin Cross-PowerArcs on Riposte lunge midpoint (owner only)
            if (IsRiposte && isOwner && !_riposteFired && Projectile.ai[1] >= 3f)
            {
                _riposteFired = true;
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
                int arcDmg = Math.Max(1, (int)(Projectile.damage * 1.15f));
                for (int s = -1; s <= 1; s += 2)
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        Arm + dir * 24f,
                        dir.RotatedBy(s * 0.16f) * 14f,
                        ModContent.ProjectileType<VeteransPowerRiposteArcProj>(),
                        arcDmg,
                        Projectile.knockBack * 1.1f,
                        Projectile.owner,
                        s
                    );
                }
            }

            if (Projectile.ai[1] > ThrustDuration)
            {
                Projectile.Kill();
                return;
            }
        }

        Vector2 heading = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
        float angle = IsGuard ? (Facing >= 0 ? -0.45f : MathHelper.Pi + 0.45f) : heading.ToRotation();
        float reach = IsGuard ? 26f : MathHelper.Lerp(24f, IsRiposte ? 92f : 74f, MathF.Sin(Math.Clamp(Projectile.ai[1] / ThrustDuration, 0f, 1f) * MathHelper.Pi));

        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);

        Projectile.Center = Arm + heading * reach;
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.22f * flash, 0.72f * flash, 1.0f * flash);
        }
    }

    private void PlayTransitionFx(bool riposte)
    {
        if (Main.dedServ) return;
        if (riposte)
        {
            BattleEffects.Play("Ready", Arm, 0.62f, 0.22f, 2);
            BattleEffects.Play("Cleave", Arm, 0.68f, 0.08f, 3);
            BattleEffects.Kick(Arm, 3.8f);
            BattleEffects.Burst(Arm + Vector2.UnitX * (Facing * 20f), new Color(180, 248, 255), 14, 5.6f);
        }
        else
        {
            BattleEffects.Play("Rush", Arm, 0.50f, 0.20f, 2);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (IsGuard) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
        float reach = IsRiposte ? 106f : 86f;
        return Targeting.Hits(targetHitbox, Arm + dir * 12f, Arm + dir * reach, IsRiposte ? 26f : 18f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsRiposte ? 2.10f : 1.15f;
        modifiers.ArmorPenetration += IsRiposte ? 16 : 10;
        modifiers.HitDirectionOverride = Facing;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, IsRiposte ? 210 : 120);
        if (!Main.dedServ)
        {
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.Electric, IsRiposte ? 10 : 6, 5.2f, 0.6f, 1.1f);
            BattleEffects.Kick(target.Center, IsRiposte ? 2.8f : 1.4f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer && Pilot is { active: true })
            Pilot.GetModPlayer<VeteransPlayer>().PowerGuardTicks = 0;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        float flash = BattleEffects.Flash;
        Color outline = new(22, 34, 56);
        Color cobalt = new(43, 168, 255);
        Color core = new(230, 251, 255);

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<PowerSword>()].Value;
        SpriteEffects fx = Facing >= 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

        if (IsGuard)
        {
            // Raised diagonal parry stance + hexagonal disruption field arc in front of player
            Vector2 bladePos = ArsenalFx.Snap2(Arm + new Vector2(Facing * 20f, -4f));
            float rot = Facing >= 0 ? -0.35f : 0.35f;
            Main.EntitySpriteDraw(tex, bladePos - Main.screenPosition, null,
                Color.Lerp(lightColor, core, 0.35f), rot, tex.Size() * 0.5f, 1.04f, fx, 0f);

            float arcCenter = Facing >= 0 ? 0f : MathHelper.Pi;
            ArsenalFx.SlashRibbon(Arm, 36f, 8f, arcCenter - 0.95f, arcCenter + 0.95f, outline, cobalt, core, 8, 0.92f);

            // Crisp 2px guard timing pips
            float remain = 1f - Math.Clamp(Projectile.ai[1] / GuardDuration, 0f, 1f);
            ArsenalFx.PixelBar(Pilot.Top - new Vector2(0f, 14f), remain, cobalt, core, true, 14f);
            return false;
        }

        // Thrust / Riposte lunge beam & blade draw
        float prog = Math.Clamp(Projectile.ai[1] / ThrustDuration, 0f, 1f);
        float alpha = MathF.Sin(prog * MathHelper.Pi);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
        float reach = IsRiposte ? 104f : 84f;
        Vector2 tip = Arm + dir * reach;
        Vector2 perp = new(-dir.Y, dir.X);

        ArsenalFx.PixelLine(Arm + dir * 16f, tip, outline * (0.90f * alpha), IsRiposte ? 16f : 10f);
        ArsenalFx.PixelLine(Arm + dir * 20f, tip, cobalt * (0.95f * alpha), IsRiposte ? 10f : 6f);
        ArsenalFx.PixelLine(Arm + dir * 24f, tip + dir * 6f, core * (alpha * flash), IsRiposte ? 4f : 2f);

        if (IsRiposte)
        {
            // Golden-cyan riposte cross-chevrons
            for (int s = -1; s <= 1; s += 2)
                ArsenalFx.PixelLine(tip, tip - dir * 26f + perp * (s * 18f), ArsenalFx.BrightGold * (0.90f * alpha * flash), 4f);
        }

        float drawRot = Facing >= 0 ? dir.ToRotation() + MathHelper.PiOver4 : dir.ToRotation() + MathHelper.PiOver4 * 3f;
        Main.EntitySpriteDraw(tex, ArsenalFx.Snap2(Arm + dir * (reach * 0.58f)) - Main.screenPosition, null,
            Color.Lerp(lightColor, core, 0.45f), drawRot, tex.Size() * 0.5f, IsRiposte ? 1.12f : 1.04f, fx, 0f);
        return false;
    }
}

public sealed class VeteransPowerRiposteArcProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/PowerSword";

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 5;
        Projectile.timeLeft = 24;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 20;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.25f * flash, 0.78f * flash, 1.0f * flash);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 perp = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * 28f;
        return Targeting.Hits(targetHitbox, Projectile.Center - perp, Projectile.Center + perp, 14f)
            && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float rot = dir.ToRotation();
        ArsenalFx.SlashRibbon(Projectile.Center - dir * 22f, 32f, 9f, rot - 0.85f, rot + 0.85f,
            new Color(22, 34, 56), new Color(43, 168, 255), new Color(230, 251, 255), 8, fade * 0.95f);
        return false;
    }
}

// ---------------------------------------------------------------------------
// 7. CHAINAXE RMB — Executioner's Cleave-Lunge (Execute Reset + Reckless Risk)
// ---------------------------------------------------------------------------
public sealed class VeteransChainaxeRushProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/Chainaxe";

    private const int WindupTicks = 7;
    private const int TotalTicks = 24;

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;
    private int Age => (int)Projectile.localAI[0];
    private bool _lungeStarted;
    private bool _killResetGranted;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 21;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age is >= WindupTicks and <= TotalTicks - 4 ? null : false;

    private float SwingAngle(float tick)
    {
        float aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing).ToRotation();
        float sign = Facing * Pilot.gravDir;
        if (tick < WindupTicks)
        {
            float w = tick / WindupTicks;
            return aim + sign * MathHelper.Lerp(-1.85f, -2.35f, w);
        }
        float s = Math.Clamp((tick - WindupTicks) / (float)(TotalTicks - WindupTicks - 2), 0f, 1f);
        float eased = 1f - MathF.Pow(1f - s, 2.6f);
        return aim + sign * MathHelper.Lerp(-2.35f, 1.48f, eased);
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed || p.HeldItem?.ModItem is not Chainaxe)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        int age = Age;

        if (age == 1 && !Main.dedServ)
        {
            BattleEffects.Play("Roar", Arm, 0.46f, 0.14f, 2);
            ArsenalFx.DirectionalSparks(Arm, -Projectile.velocity, DustID.Torch, 6, 3.2f, 0.8f, 1.0f);
        }

        if (age == WindupTicks && !_lungeStarted)
        {
            _lungeStarted = true;
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
                // Tile-safe aggressive forward cleave-lunge + Reckless Momentum risk debuff
                p.GetModPlayer<VeteransPlayer>().BeginStep(dir * 13.0f, 8, fallThrough: false, fallGrace: 28);
                p.AddBuff(ModContent.BuffType<VeteransRecklessDebuff>(), 150);
            }

            if (!Main.dedServ)
            {
                BattleEffects.Play("Saw", Arm, 0.62f, -0.14f, 3);
                BattleEffects.Play("Cleave", Arm, 0.66f, -0.10f, 3);
                BattleEffects.Kick(Arm, 3.6f);
            }
        }

        if (age > TotalTicks)
        {
            Projectile.Kill();
            return;
        }

        float angle = SwingAngle(age);
        Vector2 dirNow = angle.ToRotationVector2();
        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);

        Projectile.Center = Arm + dirNow * 56f;
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        if (!Main.dedServ && age >= WindupTicks && age % (BattleEffects.Reduced ? 4 : 2) == 0)
        {
            Vector2 tip = Arm + dirNow * 96f;
            ArsenalFx.DirectionalSparks(tip, dirNow, DustID.Torch, 2, 4.2f, 0.6f, 1.05f);
            Lighting.AddLight(tip, 0.92f * BattleEffects.Flash, 0.28f * BattleEffects.Flash, 0.14f * BattleEffects.Flash);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age < WindupTicks) return false;
        Vector2 dNow = SwingAngle(Age).ToRotationVector2();
        if (Targeting.Hits(targetHitbox, Arm + dNow * 14f, Arm + dNow * 102f, 28f))
            return true;
        Vector2 dPrev = SwingAngle(Math.Max(WindupTicks, Age - 2)).ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dPrev * 14f, Arm + dPrev * 102f, 28f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.65f;
        // Preserve Chainaxe's iconic <=40% execution bonus!
        if (target.life <= target.lifeMax * 0.40f)
            modifiers.SourceDamage *= 1.55f;
        modifiers.HitDirectionOverride = Facing;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 480);
        bool execute = target.life <= target.lifeMax * 0.40f;

        if (!Main.dedServ)
        {
            BattleEffects.Kick(target.Center, execute ? 4.0f : 2.6f);
            ArsenalFx.DirectionalSparks(target.Center, new Vector2(Facing, -0.3f), DustID.Blood, execute ? 12 : 8, 5.4f, 0.7f, 1.3f, gravity: true);
        }

        // Blood Rush: killing a real non-practice enemy trims 60% cooldown + grants Swiftness
        if (Projectile.owner == Main.myPlayer && !_killResetGranted && target.life <= 0)
        {
            Player owner = Pilot;
            if (VeteransUtil.IsValidRewardTarget(owner, target))
            {
                _killResetGranted = true;
                var vp = owner.GetModPlayer<VeteransPlayer>();
                vp.ChainaxeCooldown = Math.Min(vp.ChainaxeCooldown, (int)(VeteransPlayer.ChainaxeRushCooldownMax * 0.40f));
                owner.AddBuff(BuffID.Swiftness, 240);
                if (!Main.dedServ)
                {
                    BattleEffects.Play("Roar", owner.Center, 0.56f, 0.24f, 2);
                    BattleEffects.Burst(owner.Center, new Color(235, 56, 44), 12, 5.0f);
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        int age = Age;
        float angle = SwingAngle(age);
        Vector2 dir = angle.ToRotationVector2();
        float flash = BattleEffects.Flash;

        Color darkBlood = new(42, 12, 16);
        Color crimson = new(217, 43, 43);
        Color molten = new(255, 138, 56);
        Color core = new(255, 241, 196);

        if (age < WindupTicks)
        {
            // Distinct crimson fang glint on windup telegraph
            Vector2 tip = Arm + dir * 72f;
            float glint = age / (float)WindupTicks;
            ArsenalFx.PixelLine(tip - new Vector2(12f * glint, 0f), tip + new Vector2(12f * glint, 0f), core * flash, 2f);
            ArsenalFx.PixelLine(tip - new Vector2(0f, 12f * glint), tip + new Vector2(0f, 12f * glint), crimson * flash, 2f);
        }
        else
        {
            float fade = age <= TotalTicks - 6 ? 1f : Math.Clamp((TotalTicks - age) / 6f, 0f, 1f);
            float tail = SwingAngle(Math.Max(WindupTicks, age - 6));
            ArsenalFx.SlashRibbon(Arm, 86f, 16f, tail, angle, darkBlood, crimson, molten, 12, fade * 0.95f, serrated: true);
            ArsenalFx.SlashRibbon(Arm, 92f, 6f, MathHelper.Lerp(tail, angle, 0.45f), angle, crimson, molten, core, 8, fade * flash, serrated: true);
        }

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<Chainaxe>()].Value;
        SpriteEffects fx = Facing >= 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        float drawRot = Facing >= 0 ? angle + MathHelper.PiOver4 : angle + MathHelper.PiOver4 * 3f;
        Main.EntitySpriteDraw(tex, ArsenalFx.Snap2(Arm + dir * 48f) - Main.screenPosition, null,
            Color.Lerp(lightColor, molten, age >= WindupTicks ? 0.35f : 0.15f), drawRot, tex.Size() * 0.5f, 1.14f, fx, 0f);
        return false;
    }
}

// ---------------------------------------------------------------------------
// 8. STORM LANCE RMB — Tempest Vault + Planted Storm Conduit Spire + Sky-Bolt
// ---------------------------------------------------------------------------
public sealed class VeteransStormVaultProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/StormLance";

    private const int VaultTicks = 16;

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;
    private int Age => (int)Projectile.localAI[0];
    private bool _spirePlanted;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 32;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age is >= 2 and <= VaultTicks - 2 ? null : false;

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed || p.HeldItem?.ModItem is not StormLance)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        int age = Age;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);

        if (age == 1)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                // Tile-safe tempest vault thrust along aim with generous fall grace
                p.GetModPlayer<VeteransPlayer>().BeginStep(dir * 13.8f, 10, fallThrough: false, fallGrace: 42);
            }
            if (!Main.dedServ)
            {
                BattleEffects.Play("Rush", Arm, 0.62f, 0.12f, 3);
                ArsenalFx.DirectionalSparks(Arm, -dir, DustID.PurpleTorch, 8, 4.6f, 0.7f, 1.15f);
            }
        }

        // Plant the Storm Conduit Spire at vault apex / end
        if (!_spirePlanted && age >= 11 && Projectile.owner == Main.myPlayer)
        {
            PlantSpire(Arm + dir * 72f);
        }

        if (age > VaultTicks)
        {
            Projectile.Kill();
            return;
        }

        float angle = dir.ToRotation();
        float ext = MathF.Sin(Math.Clamp(age / (float)VaultTicks, 0f, 1f) * MathHelper.Pi) * 44f;

        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);

        Projectile.Center = Arm + dir * (48f + ext);
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.45f * flash, 0.68f * flash, 1.0f * flash);
            if (age % (BattleEffects.Reduced ? 4 : 2) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center, -dir, DustID.Electric, 2, 3.8f, 0.6f, 1.0f);
        }
    }

    private void PlantSpire(Vector2 rawSpot)
    {
        _spirePlanted = true;
        Player owner = Pilot;
        var vp = owner.GetModPlayer<VeteransPlayer>();

        // Cap 1 active Storm Conduit Spire per player
        Projectile old = vp.GetActiveStormSpire();
        if (old != null)
        {
            old.Kill();
        }

        Vector2 safeSpot = rawSpot;
        if (!Collision.CanHitLine(owner.MountedCenter, 2, 2, rawSpot, 2, 2))
            safeSpot = Targeting.End(owner.MountedCenter, (rawSpot - owner.MountedCenter).SafeNormalize(Vector2.UnitX * Facing), owner.MountedCenter.Distance(rawSpot));

        int spireDmg = Math.Max(1, (int)(Projectile.damage * 0.58f));
        int idx = Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            safeSpot,
            Vector2.Zero,
            ModContent.ProjectileType<VeteransStormSpireProj>(),
            spireDmg,
            Projectile.knockBack * 0.7f,
            Projectile.owner
        );
        if ((uint)idx < Main.maxProjectiles)
            vp.ActiveStormSpireProj = idx;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
        return Targeting.Hits(targetHitbox, Arm + dir * 10f, Projectile.Center + dir * 48f, 26f);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.45f;
        modifiers.HitDirectionOverride = Facing;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 240);
        if (Projectile.owner == Main.myPlayer && !_spirePlanted)
            PlantSpire(target.Center);

        if (!Main.dedServ)
        {
            BattleEffects.Kick(target.Center, 3.0f);
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.PurpleTorch, 9, 5.2f, 0.8f, 1.15f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        float prog = Math.Clamp(Age / (float)VaultTicks, 0f, 1f);
        float alpha = MathF.Sin(prog * MathHelper.Pi);
        float flash = BattleEffects.Flash;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
        Vector2 tip = Projectile.Center + dir * 44f;
        Vector2 perp = new(-dir.Y, dir.X);

        Color outline = new(30, 18, 59);
        Color violet = new(163, 92, 255);
        Color cyan = new(125, 249, 255);

        // Stepped lightning spear wake
        ArsenalFx.PixelLine(Arm + dir * 10f, tip, outline * (0.90f * alpha), 16f);
        ArsenalFx.PixelLine(Arm + dir * 16f, tip, violet * (0.95f * alpha), 10f);
        ArsenalFx.PixelLine(Arm + dir * 22f, tip + dir * 8f, cyan * (alpha * flash), 4f);
        for (int s = -1; s <= 1; s += 2)
            ArsenalFx.PixelLine(tip, tip - dir * 30f + perp * (s * 18f), cyan * (0.85f * alpha * flash), 4f);

        Texture2D tex = TextureAssets.Item[ModContent.ItemType<StormLance>()].Value;
        SpriteEffects fx = Facing >= 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        float drawRot = Facing >= 0 ? dir.ToRotation() + MathHelper.PiOver4 : dir.ToRotation() + MathHelper.PiOver4 * 3f;
        Main.EntitySpriteDraw(tex, ArsenalFx.Snap2(Projectile.Center) - Main.screenPosition, null,
            Color.Lerp(lightColor, cyan, 0.38f), drawRot, tex.Size() * 0.5f, 1.12f, fx, 0f);
        return false;
    }
}

public sealed class VeteransStormSpireProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/StormLance";

    private const float PulseRadius = 115f;
    private int _skyBoltCooldown;

    public override void SetDefaults()
    {
        Projectile.width = 230;
        Projectile.height = 230;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 210; // 3.5s
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 36;
        Projectile.ArmorPenetration = 28;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.localAI[0] % 40f <= 2f ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return Vector2.DistanceSquared(Projectile.Center, closest) <= PulseRadius * PulseRadius
            && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    /// <summary>
    /// Called on owner peer when an LMB StormNova detonates near this conduit spire.
    /// Calls down a jagged Tempest Sky-Bolt chaining to the nearest valid enemy.
    /// </summary>
    internal void TriggerConduitStrike(Vector2 novaCenter)
    {
        if (Projectile.owner != Main.myPlayer || _skyBoltCooldown > 0)
            return;

        _skyBoltCooldown = 20;
        int targetIdx = VeteransUtil.FindNearestNpc(Projectile.Center, 420f, requireLos: true);
        Vector2 strikePoint = targetIdx >= 0 ? Main.npc[targetIdx].Center : novaCenter;

        int boltDmg = Math.Max(1, (int)(Projectile.damage * 1.45f));
        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            Projectile.Center,
            strikePoint - Projectile.Center,
            ModContent.ProjectileType<VeteransStormBoltProj>(),
            boltDmg,
            Projectile.knockBack,
            Projectile.owner,
            targetIdx
        );
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (_skyBoltCooldown > 0) _skyBoltCooldown--;

        if (Projectile.localAI[0] == 1f && !Main.dedServ)
        {
            BattleEffects.Play("Hammer", Projectile.Center, 0.56f, 0.24f, 2);
            BattleEffects.Burst(Projectile.Center, new Color(125, 249, 255), 12, 5.2f);
            BattleEffects.Kick(Projectile.Center, 3.0f);
        }

        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }
            owner.GetModPlayer<VeteransPlayer>().ActiveStormSpireProj = Projectile.whoAmI;
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.45f * flash, 0.58f * flash, 1.0f * flash);
            if (Projectile.localAI[0] % (BattleEffects.Reduced ? 10 : 5) == 0)
                ArsenalFx.DirectionalSparks(Projectile.Center - Vector2.UnitY * 22f, -Vector2.UnitY, DustID.Electric, 1, 2.4f, 0.8f, 0.95f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        Vector2 c = ArsenalFx.Snap2(Projectile.Center);
        float fade = Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float t = Projectile.localAI[0] * 0.08f;
        float flash = BattleEffects.Flash;

        Color outline = new(30, 18, 59);
        Color violet = new(163, 92, 255);
        Color cyan = new(125, 249, 255);

        // Planted vertical 2px pixel-art Conduit Spire with 6-seal diamond halo
        Vector2 foot = c + new Vector2(0f, 24f);
        Vector2 apex = c - new Vector2(0f, 34f);
        ArsenalFx.PixelLine(foot, apex, outline * fade, 10f);
        ArsenalFx.PixelLine(foot, apex, violet * fade, 6f);
        ArsenalFx.PixelLine(foot - Vector2.UnitY * 6f, apex, cyan * (fade * flash), 2f);

        // Cross-bar & top storm diamond
        ArsenalFx.PixelLine(c + new Vector2(-12f, -12f), c + new Vector2(12f, -12f), outline * fade, 6f);
        ArsenalFx.PixelLine(c + new Vector2(-10f, -12f), c + new Vector2(10f, -12f), cyan * (fade * flash), 2f);
        ArsenalFx.PixelRect(apex, 10f, 10f, MathHelper.PiOver4 + t * 0.4f, outline * fade);
        ArsenalFx.PixelRect(apex, 6f, 6f, MathHelper.PiOver4 + t * 0.4f, cyan * (fade * flash));

        // Ambient field pulse ring
        float pulseR = 26f + (Projectile.localAI[0] % 40f) * 2.2f;
        float pulseFade = Math.Clamp(1f - (Projectile.localAI[0] % 40f) / 40f, 0f, 1f) * fade;
        ArsenalFx.ShockRing(c, pulseR, outline * 0.6f, violet, 2f, 16, pulseFade * 0.85f);

        return false;
    }
}

public sealed class VeteransStormBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/StormLance";

    private Vector2 TargetPoint => Projectile.Center + Projectile.velocity;
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 14;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 30;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age <= 2 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 impact = TargetPoint;
        if (Targeting.Hits(targetHitbox, Projectile.Center, impact, 18f))
            return true;
        Vector2 closest = targetHitbox.ClosestPointInRect(impact);
        return Vector2.DistanceSquared(impact, closest) <= 58f * 58f;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f && !Main.dedServ)
        {
            BattleEffects.Play("Strike", TargetPoint, 0.58f, 0.22f, 3);
            BattleEffects.Burst(TargetPoint, new Color(125, 249, 255), 10, 5.2f);
            BattleEffects.Kick(TargetPoint, 2.4f);
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(TargetPoint, 0.55f * flash, 0.82f * flash, 1.0f * flash);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        Vector2 start = Projectile.Center - new Vector2(0f, 30f);
        Vector2 end = TargetPoint;
        Vector2 skyTop = end - new Vector2(0f, 240f);
        int seed = Projectile.whoAmI * 37 + (Age / 3) * 23;

        Color violet = new(163, 92, 255);
        Color cyan = new(125, 249, 255);

        // Conduit tether arc + vertical tempest sky-bolt
        ArsenalFx.JaggedBolt(start, end, violet, cyan, 4f, 12f, seed, 6, fade);
        ArsenalFx.JaggedBolt(skyTop, end, violet, Color.White, 6f, 14f, seed + 13, 8, fade);
        ArsenalFx.ShockRing(end, 18f + Age * 3.5f, new Color(30, 18, 59), cyan, 4f * fade, 14, fade);
        return false;
    }
}
